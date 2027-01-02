using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What one can work as. New jobs go to the end: the numbers are kept in saves.</summary>
    public enum Job : byte { None, School, Taxi, Courier, Service, Bus, Truck, Medic, Police }

    /// <summary>What a person has made of his life in the open world. Lies in the save of the game.</summary>
    [Serializable]
    public sealed class LifeSave
    {
        public const int Room = 16; public int who, xp, trips, parcels, fixes, paydays; public bool licence, met; public float fuel = 1, worked; public bool[] owned = new bool[Room];
        /// <summary>Police (Core/Law.cs): a fine that could not be paid yet, how often he got away and was caught, people he has stopped as an officer; calm: no police at all.</summary>
        public int debt, escapes, arrests, caught; public bool calm;
        public void Mend() { debt = Math.Clamp(debt, 0, 5000); escapes = Math.Max(0, escapes); arrests = Math.Max(0, arrests); caught = Math.Max(0, caught); if (owned == null || owned.Length != Room) owned = new bool[Room]; if (float.IsNaN(fuel)) fuel = 1; fuel = Math.Clamp(fuel, 0, 1); who = Math.Clamp(who, 0, 15); xp = Math.Max(0, xp); if (float.IsNaN(worked) || worked < 0) worked = 0; }
        /// <summary>Of two lives of the same person the better one in everything.</summary>
        public void Join(LifeSave o) { if (o == null) return; o.Mend(); xp = Math.Max(xp, o.xp); trips = Math.Max(trips, o.trips); parcels = Math.Max(parcels, o.parcels); fixes = Math.Max(fixes, o.fixes); paydays = Math.Max(paydays, o.paydays); debt = Math.Min(debt, o.debt); escapes = Math.Max(escapes, o.escapes); arrests = Math.Max(arrests, o.arrests); caught = Math.Max(caught, o.caught); calm |= o.calm; licence |= o.licence; met |= o.met; for (int i = 0; i < Room; i++) owned[i] |= o.owned[i]; }
        public LifeSave Copy() { var c = (LifeSave)MemberwiseClone(); c.owned = (bool[])owned.Clone(); return c; }
    }

    /// <summary>
    /// The life of the person in the open world: the driving test, work as a taxi driver, courier and helper on the road, pay day, fuel, houses and shops to buy.
    /// Everything that can be done says by a goal where to go and by a button what to do there. Plain C#, so the tests work whole days through it.
    /// </summary>
    public sealed partial class Life
    {
        public sealed class Estate { public string name; public bool shop; public Vector3 door; public float way; public int price, income, number; }
        /// <summary>What the person is doing in this moment. knock: how hard the car has hit something in this step; press: he has just pressed the button.</summary>
        public struct Now { public Vector3 place, car, carAhead; public float speed, slow, knock, half, wide; public bool walks, press; }

        public readonly OpenMap map; public readonly Streets streets; public readonly LifeSave save; public readonly List<Estate> estates = new List<Estate>();
        public Job job { get; private set; } public int step { get; private set; }
        /// <summary>Where to go now, what is written there, and whether one has to go there on foot.</summary>
        public bool hasGoal { get; private set; } public Vector3 goal { get; private set; } public float reach { get; private set; } public string title { get; private set; } = ""; public string note { get; private set; } = ""; public bool onFoot { get; private set; } public int goals { get; private set; }
        /// <summary>What the large button says now; null when there is nothing to do here. doing: 0 to 1 while something takes its time.</summary>
        public string button { get; private set; } public float doing { get; private set; } public Act does { get; private set; } = Act.Idle; public bool busy => doing > 0;
        /// <summary>How the customer feels, 0 to 1, or the faults that are left in the test; below zero when nothing of the kind is going on.</summary>
        public float mood { get; private set; } = -1; public float left { get; private set; } = -1;
        /// <summary>News for the screen: a large word, a small one, whether it is good; coins that have been earned or spent; a soul was given something.</summary>
        public Action<string, string, bool> Said; public Action<int> Paid; public Func<int> Coins; public Action Kept;
        /// <summary>The vehicle of the job (an id of Cars.All that only work has), null: he drives his own car. The game gives it to him in the yard and takes it back when the work is over (Race/Work.cs).</summary>
        public string vehicle { get; private set; }
        EndlessRoad.Dice dice; float way, fast, hurry, ride; int faults, ask = -1, stops; Soul soul; public Mover broken { get; private set; } Vector3 spot; float askEnd; int mate; string who; readonly List<Vector3> test = new List<Vector3>();

        public Life(OpenMap map, Streets streets, LifeSave save, int seed = 5)
        {
            this.map = map; this.streets = streets; this.save = save; save.Mend(); dice = new EndlessRoad.Dice(seed * 131 + 9); foreach (var (a, b) in new[] { ("king", "lime"), ("king", "oak"), ("elm", "oak"), ("main", "oak"), ("main", "lime") }) if (Meet(a, b, out var p)) test.Add(p);
            void Add(string name, bool shop, float x, float z, int price, int income) { int best = -1; float least = 70 * 70; for (int i = 0; i < map.houses.Count; i++) { var h = map.houses[i]; if (h.kind > 4 || h.floors < 1) continue; float d = (h.x - x) * (h.x - x) + (h.z - z) * (h.z - z); if (d < least && !estates.Exists(e => e.name != name && Math.Abs(e.door.X - Door(h).X) + Math.Abs(e.door.Z - Door(h).Z) < 9)) { least = d; best = i; } } if (best < 0) return; var q = map.houses[best]; var at = Door(q); estates.Add(new Estate { name = name, shop = shop, door = at, way = q.way, price = price, income = income, number = estates.Count }); }
            Add("PARK STREET FLAT", false, -120, -330, 2500, 60); Add("KING STREET LOFT", false, 30, -250, 7000, 150); Add("LIME AVENUE HOUSE", false, -70, -230, 16000, 320); Add("CORNER CAFE", true, -170, -160, 5000, 140); Add("ROSE FASHION", true, 30, -160, 12000, 320); Add("KING STREET HOTEL", true, -210, -250, 30000, 800);
        }
        // Three metres before the front of a house.
        Vector3 Door(in OpenMap.House h) { float x = h.x - MathF.Sin(h.way) * (h.deep + 1.3f), z = h.z - MathF.Cos(h.way) * (h.deep + 1.3f); return new Vector3(x, map.Height(x, z), z); }
        bool Meet(string a, string b, out Vector3 at) { foreach (var j in map.joints) { string p = map.roads[j.a].name, q = map.roads[j.b].name; if (p == a && q == b || p == b && q == a) { at = new Vector3(j.x, map.Height(j.x, j.z), j.z); return true; } } at = default; return false; }

        // --- Level and money ------------------------------------------------------------------------------------
        public static int LevelOf(int xp) => (int)((1 + MathF.Sqrt(1 + 8 * xp / 150f)) / 2); public static int Needs(int level) => 75 * level * (level - 1); public int Level => LevelOf(save.xp);
        /// <summary>How far on the way to the next level, 0 to 1.</summary>
        public float Share { get { int l = Level, a = Needs(l), b = Needs(l + 1); return (save.xp - a) / (float)Math.Max(1, b - a); } }
        float More => 1 + Math.Min(.5f, .04f * (Level - 1)); void Earn(float coins, int xp, string big, string small) { int c = (int)MathF.Round(coins * More / 5) * 5, was = Level; save.xp += xp; Paid?.Invoke(c); Said?.Invoke(big, (small == null ? "" : small + "   ") + "+" + c + " COINS", true); if (Level > was) Said?.Invoke("LEVEL " + Level, "Every job pays more now", true); Kept?.Invoke(); }
        public const float PayEvery = 600; public int Income { get { int n = 80 + 20 * Level; foreach (var e in estates) if (save.owned[e.number]) n += e.income; return n; } }
        public bool Owns(Estate e) => save.owned[e.number]; public Estate Home { get { Estate h = null; foreach (var e in estates) if (!e.shop && Owns(e)) h = e; return h; } }
        public const int FuelPrice = 120; public static readonly Vector3 Pumps = new Vector3(34, 0, -74);

        // --- Places where work begins ----------------------------------------------------------------------------
        public static readonly string[] YardOf = { "", "school", "taxi", "post", "works", "bus", "cargo", "hospital", "police" }; public static readonly string[] JobNames = { "", "DRIVING TEST", "TAXI DRIVER", "COURIER", "ROAD SERVICE", "BUS DRIVER", "TRUCK DRIVER", "PARAMEDIC", "POLICE OFFICER" };
        public OpenMap.Pad Yard(Job j) { foreach (var p in map.pads) if (p.name == YardOf[(int)j]) return p; var q = map.Places.Of(YardOf[(int)j]); return q == null ? default : new OpenMap.Pad { name = q.id, x = q.spot.X, z = q.spot.Z, y = q.spot.Y, a = q.a, b = q.b }; }
        /// <summary>A place in the yard where a car can stand; its way out is to the south or north, whichever street is there.</summary>
        public Vector3 YardSpot(Job j) { var p = Yard(j); return new Vector3(p.x, p.y, p.z); }
        public bool May(Job j) => j != Job.Taxi && j != Job.Service || save.licence;
        static bool In(OpenMap.Pad p, Vector3 v) => Math.Abs(v.X - p.x) < p.a + 1 && Math.Abs(v.Z - p.z) < p.b + 1;

        /// <summary>Takes a job. It begins in its yard.</summary>
        public bool Begin(Job j) { Stop(false); if (j == Job.None) return false; if (!May(j)) { Said?.Invoke("LICENCE NEEDED", "Pass the driving test first", false); return false; } job = j; step = 0; stops = 0; Goal(YardSpot(j), 12, j == Job.School ? "DRIVING SCHOOL" : JobNames[(int)j], j == Job.School ? "Stop in the yard" : OpenMap.Yards.TryGetValue(YardOf[(int)j], out var yard) ? "Start in the " + yard + " yard" : "Start at the " + map.Places.Of(YardOf[(int)j]).name); return true; }
        public void Stop(bool say = true) { if (job != Job.None && say) Said?.Invoke("WORK IS OVER", JobNames[(int)job], true); job = Job.None; vehicle = null; step = 0; hasGoal = false; mood = left = -1; doing = 0; does = Act.Idle; Away(); } void Away() { if (soul != null) soul.on = false; soul = null; broken = null; streets.broken = null; }
        void Goal(Vector3 at, float reach, string title, string note, bool foot = false) { at.Y = map.Height(at.X, at.Z, at.Y + 2); goal = at; this.reach = reach; this.title = title; this.note = note; onFoot = foot; hasGoal = true; goals++; }

        static readonly string[] Men = { "RAHUL", "ARJUN", "VIKRAM", "SAM", "LEO", "KABIR", "MARCO", "ADAM" }, Women = { "PRIYA", "ANANYA", "MEERA", "SARA", "NINA", "ZOYA", "LENA", "ISHA" }; static readonly bool[] Woman = { false, false, true, true, false, false, false, true, false };
        int Somebody() { int w = dice.Of(8); return w == 5 ? 0 : w; } string Name(int w) => (Woman[w] ? Women : Men)[dice.Of(8)];

        // A place on a pavement of the town so many metres from here; kerb: the point on the road beside it.
        bool Pavement(Vector3 from, float least, float most, out Vector3 at, out Vector3 kerb, out float face, out string street)
        {
            for (int i = 0; i < 400; i++)
            {
                var r = map.roads[dice.Of(map.roads.Count)]; if (!r.Paved) continue; int row = dice.Of(r.n); if ((r.flags[row] & OpenMap.Pave) == 0 || (r.flags[r.Wrap(row + 7)] & OpenMap.Pave) == 0 || (r.flags[r.Wrap(row - 7)] & OpenMap.Pave) == 0) continue; int hand = dice.Next() < .5f ? 1 : -1; at = r.At(row, hand * (r.half + 2.1f)); float d = (at - from).Length(); if (d < least || d > most || map.Taken(at.X, at.Z, r.number)) continue; bool close = false; foreach (var j in map.joints) if ((j.x - at.X) * (j.x - at.X) + (j.z - at.Z) * (j.z - at.Z) < 22 * 22) close = true; if (close) continue; kerb = r.At(row, hand * (r.half - 2)); var h = r.Ahead(row); face = MathF.Atan2(-h.Z * hand, h.X * hand); street = OpenMap.Street(r.name); return true;
            }
            at = kerb = default; face = 0; street = ""; return false;
        }

        // --- One step --------------------------------------------------------------------------------------------
        public void Step(in Now n, float dt)
        {
            button = null; save.worked += dt; if (save.worked >= PayEvery) { save.worked -= PayEvery; save.paydays++; Paid?.Invoke(Income); Said?.Invoke("PAY DAY", "+" + Income + " COINS", true); Kept?.Invoke(); }
            if (!n.walks) save.fuel = Math.Max(0, save.fuel - n.speed * dt / 60000 * (1 + .006f * n.speed)); askEnd -= dt; if (askEnd < 0) ask = -1;
            switch (job) { case Job.School: School(n, dt); break; case Job.Taxi: Taxi(n, dt); break; case Job.Courier: Courier(n, dt); break; case Job.Service: Service(n, dt); break; default: Later(n, dt); break; } Every(n, dt);
            if (button == null && doing <= 0) Around(n);
        }
        float Far(Vector3 a) { float dx = a.X - goal.X, dz = a.Z - goal.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        bool Press(in Now n, string word) { button = word; return n.press; }

        // --- Where other files join in (each of these is written in one file of its own) ---------------------------
        /// <summary>The jobs that came later, each in a file of its own: BUS, TRUCK, PARAMEDIC (LifeJobs.cs), POLICE OFFICER (LifePolice.cs).</summary>
        void Later(in Now n, float dt) { if (job == Job.Police) PoliceWork(n, dt); else JobWork(n, dt); }
        partial void PoliceWork(in Now n, float dt); partial void JobWork(in Now n, float dt);
        /// <summary>Runs in every step, whatever he works as: fuel stations, repair, food, tasks of the day (LifeDay.cs).</summary>
        void Every(in Now n, float dt) { DayStep(n, dt); } partial void DayStep(in Now n, float dt);

        // What one can do here without a job: begin one, fill up, buy.
        void Around(in Now n)
        {
            if (!n.walks && n.speed < 1.5f && save.fuel < .97f && MathF.Abs(n.place.X - Pumps.X) < 12 && MathF.Abs(n.place.Z - Pumps.Z) < 9) { int cost = Math.Max(5, (int)MathF.Round((1 - save.fuel) * FuelPrice / 5) * 5), has = Coins?.Invoke() ?? 0; if (Press(n, "FILL UP   " + cost)) { float much = has >= cost ? 1 : has / (float)cost; save.fuel += (1 - save.fuel) * much; Paid?.Invoke(-(int)(cost * much)); Said?.Invoke(much > .01f ? "TANK FILLED" : "NO COINS", null, much > .01f); Kept?.Invoke(); } return; }
            if (n.speed < 2.5f && job == Job.None) for (var j = Job.School; j <= Job.Service; j++) if ((j != Job.School || !save.licence) && In(Yard(j), n.place)) { if (Press(n, j == Job.School ? "TAKE THE DRIVING TEST" : "WORK AS " + JobNames[(int)j])) Begin(May(j) ? j : Job.School); return; }
            if (n.walks) foreach (var e in estates) { float dx = e.door.X - n.place.X, dz = e.door.Z - n.place.Z; if (dx * dx + dz * dz > 9 || Owns(e)) continue; if (Press(n, (ask == e.number ? "SURE?   " : "BUY   ") + e.price.ToString("N0", System.Globalization.CultureInfo.InvariantCulture))) { if ((Coins?.Invoke() ?? 0) < e.price) Said?.Invoke("TOO EXPENSIVE", "Work a little more", false); else if (ask != e.number) { ask = e.number; askEnd = 4; } else { save.owned[e.number] = true; ask = -1; Paid?.Invoke(-e.price); Said?.Invoke(e.name, "It is yours: +" + e.income + " coins each pay day", true); Kept?.Invoke(); } } return; }
        }

        void School(in Now n, float dt)
        {
            if (step == 0) { if (!n.walks && n.speed < 1.2f && In(Yard(Job.School), n.place)) { step = 1; faults = 0; fast = 0; Said?.Invoke("DRIVING TEST", "Not over 60 km/h, touch nothing", true); Goal(test[0], 13, "TEST  1/" + (test.Count + 1), "Follow the line"); } return; }
            left = 3 - faults; if (!n.walks) { fast = n.speed * 3.6f > 66 ? fast + dt : Math.Max(0, fast - dt * 2); string why = n.knock > 2.2f ? "You hit something" : fast > 1.2f ? "Too fast" : null; if (why != null && ride <= 0) { faults++; fast = 0; ride = 2.5f; if (faults >= 3) { Said?.Invoke("NOT PASSED", why + ". Try again", false); Stop(false); return; } Said?.Invoke("FAULT " + faults + " OF 3", why, false); } ride -= dt; }
            if (step <= test.Count) { if (!n.walks && Far(n.place) < reach) { step++; if (step <= test.Count) Goal(test[step - 1], 13, "TEST  " + step + "/" + (test.Count + 1), "Follow the line"); else Goal(YardSpot(Job.School), 12, "TEST  " + step + "/" + (test.Count + 1), "Park in the yard of the school"); } return; }
            if (!n.walks && n.speed < .8f && In(Yard(Job.School), n.place)) { bool first = !save.licence; save.licence = true; Stop(false); Earn(first ? 600 : 50, first ? 150 : 10, "LICENCE!", "Taxi and road service are open"); }
        }

        void Taxi(in Now n, float dt)
        {
            if (step == 0) { if (!n.walks && n.speed < 1.5f && In(Yard(Job.Taxi), n.place)) Call(n); return; }
            if (step == 1)
            {
                // The customer waits. Close enough and standing: he walks to the door.
                if (soul == null || !soul.on) { Call(n); return; } if (n.walks || Far(n.place) > 11 || n.speed > .7f) { soul.goal = spot; note = who + " waits"; soul.then = Far(n.place) < 60 ? Act.Talk : Act.Idle; return; } var door = Door_(n, soul.place); soul.goal = door; note = who + " gets in"; if ((soul.place - door).LengthSquared() > .9f * .9f) return;
                soul.on = false; var here = n.place; if (!Pavement(here, 260, 1000, out _, out var kerb, out way, out var street) && !Pavement(here, 120, 2000, out _, out kerb, out way, out street)) { Stop(); return; } ride = (kerb - here).Length(); mood = 1; hurry = 0; step = 2; Said?.Invoke(who, "To " + street + ", please", true); Goal(kerb, 9, street, "Bring " + who + " there"); return;
            }
            if (step == 2)
            {
                // Blows and hard braking spoil the ride, and dawdling does a little.
                hurry += dt; if (!n.walks) { if (n.knock > 1.5f) mood -= Math.Min(.35f, .06f + n.knock * .02f); if (n.slow > 9) mood -= dt * .05f; } mood = Math.Clamp(mood - dt * .0012f, 0, 1); if (mood <= .02f) { Said?.Invoke("CUSTOMER LEFT", who + " had enough", false); Call(n); return; } if (n.walks || Far(n.place) > reach || n.speed > .7f) return;
                var out_ = Door_(n, goal + (goal - n.place)); soul = streets.Send(0, mate, out_, MathF.Atan2(n.carAhead.X, n.carAhead.Z)); var to = Curb(goal); soul.goal = to; soul.then = Act.Idle; save.trips++; float pay = 45 + ride * .22f; float tip = pay * .4f * Math.Max(0, mood - .5f) * 2; Earn(pay * (.6f + .4f * mood) + tip, 18 + (int)(ride * .02f), mood > .9f ? "PERFECT RIDE" : mood > .6f ? "GOOD RIDE" : "RIDE DONE", tip > 8 ? "With a tip" : null); mood = -1; step = 3; hasGoal = false; hurry = 0; return;
            }
            hurry += dt; if (hurry > 3.5f) Call(n);
        }
        // The pavement beside a point near the edge of the road.
        Vector3 Curb(Vector3 p) { Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(p.X, p.Z, s); for (int i = 0; i < k; i++) if (s[i].Paved) { var r = map.roads[s[i].road]; var at = r.At(s[i].row, (s[i].side < 0 ? -1 : 1) * (r.half + 3)); at.Y = map.Height(at.X, at.Z, at.Y + 1); return at; } return p; }
        void Call(in Now n)
        {
            mood = -1; step = 1; if (!Pavement(n.place, 60, 380, out spot, out var kerb, out way, out var street) && !Pavement(n.place, 60, 2500, out spot, out kerb, out way, out street)) { Stop(); return; } mate = Somebody(); who = Name(mate); spot.Y = map.Height(spot.X, spot.Z, spot.Y + 1); soul = streets.Send(0, mate, spot, way); Goal(kerb, 9, street, who + " waits");
        }
        // Beside the car, at the door that is nearer to this point.
        Vector3 Door_(in Now n, Vector3 to) { var right = new Vector3(n.carAhead.Z, 0, -n.carAhead.X); float e = Vector3.Dot(to - n.car, right) < 0 ? -1 : 1; var p = n.car + right * (e * (n.wide + .75f)) - n.carAhead * .25f; p.Y = map.Height(p.X, p.Z, n.car.Y + 1); return p; }

        void Courier(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Courier), n.place)) { stops = 4; Said?.Invoke("4 PARCELS", "Bring them to the doors", true); Door(n); } return; }
            if (step == 1)
            {
                hurry -= dt; left = Math.Max(0, hurry); note = n.walks ? "Ring at the door" : Far(n.place) < 45 ? "Get out and bring it" : "Parcel " + (5 - stops) + " of 4"; if (!n.walks || Far(n.place) > reach) return; if (!Press(n, "HAND OVER")) return; doing = .001f; does = Act.Use; step = 2; return;
            }
            if (step == 2)
            {
                if (!n.walks) { doing = 0; step = 1; return; } doing += dt / 1.4f; button = ""; if (doing < 1) return; doing = 0; does = Act.Idle; save.parcels++; bool quick = hurry > 0; Earn(60 + ride * .2f + (quick ? 40 : 0), 16, quick ? "RIGHT ON TIME" : "DELIVERED", stops > 1 ? stops - 1 + " left" : "All of them"); if (--stops > 0) Door(n); else { left = -1; Goal(YardSpot(Job.Courier), 12, "POST", "Fetch more parcels"); step = 0; }
            }
        }
        void Door(in Now n)
        {
            step = 1; int best = -1; for (int i = 0; i < 300; i++) { int k = dice.Of(map.houses.Count); var h = map.houses[k]; if (h.kind > 4 || h.floors < 1) continue; var d = Door(h); float l = (d - n.place).Length(); if (l < 90 || l > 420 || map.OnPad(d.X, d.Z, out _) > .5f) continue; var close = Curb(d); if ((close - d).LengthSquared() > 16 * 16 || close == d) continue; best = k; break; }
            if (best < 0) { Stop(); return; } var to = Door(map.houses[best]); ride = (to - n.place).Length(); hurry = 45 + ride / 7; Goal(to, 2.4f, "PARCEL", "Parcel " + (5 - stops) + " of 4", true);
        }

        void Service(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Service), n.place)) Breakdown(n); return; }
            if (step == 1)
            {
                if (broken == null) { Breakdown(n); return; } note = n.walks ? "Look under the hood" : Far(n.place) < 40 ? "Get out and help" : who + " needs help"; if (!n.walks || Far(n.place) > reach) return; if (!Press(n, "REPAIR")) return; doing = .001f; does = Act.Fix; step = 2; return;
            }
            if (step == 2)
            {
                if (!n.walks || Far(n.place) > reach + 1.5f) { doing = 0; does = Act.Idle; step = 1; return; } doing += dt / 5.5f; button = ""; if (doing < 1) return; doing = 0; does = Act.Idle; save.fixes++; if (soul != null) soul.then = Act.Dance; broken.loose = false; Earn(110 + ride * .2f, 26, "IT RUNS AGAIN", who + " says thank you"); hasGoal = false; step = 3; hurry = 0; return;
            }
            hurry += dt; if (hurry > 4.5f) Breakdown(n);
        }
        void Breakdown(in Now n)
        {
            Away(); step = 1; for (int i = 0; i < 500; i++)
            {
                var r = map.roads[dice.Of(map.roads.Count)]; if (!r.Paved) continue; int row = dice.Of(r.n); if ((r.flags[row] & (OpenMap.Bridge | OpenMap.RailLeft | OpenMap.RailRight)) != 0 || Math.Abs(r.den[row]) < 170 || Math.Abs(r.bend[row]) > .01f || !r.closed && (row < 12 || row > r.n - 12)) continue; int hand = dice.Next() < .5f ? 1 : -1; var at = r.At(row, hand * (r.half + 1.3f)); float d = (at - n.place).Length(); if (d < 140 || d > (i < 250 ? 650 : 2500) || map.Taken(at.X, at.Z, r.number)) continue; bool close = false; foreach (var j in map.joints) if ((j.x - at.X) * (j.x - at.X) + (j.z - at.Z) * (j.z - at.Z) < 26 * 26) close = true; if (close || Blocked(at)) continue;
                var ahead = r.Ahead(row) * hand; at.Y = map.Height(at.X, at.Z, at.Y + 1); broken = streets.Park(at, ahead); var front = at + ahead * (broken.ride.half + .75f); ride = d; mate = Somebody(); who = Name(mate); var right = new Vector3(ahead.Z, 0, -ahead.X); var stand = at + right * (broken.ride.wide + .9f) + ahead * (broken.ride.half * .6f); soul = streets.Send(0, mate, stand, MathF.Atan2(-right.X, -right.Z)); soul.then = soul.act = Act.Talk; Goal(front, 1.9f, "BREAKDOWN", who + " needs help", true); return;
            }
            Stop();
        }
        readonly OpenMap.Solid[] near = new OpenMap.Solid[16]; bool Blocked(Vector3 p) { int k = map.Around(p.X, p.Z, 3.2f, near); for (int i = 0; i < k; i++) if (near[i].Away(p.X, p.Z, p.X, p.Z, out float d, out _, out _) && d < 3) return true; return false; }
    }
}
