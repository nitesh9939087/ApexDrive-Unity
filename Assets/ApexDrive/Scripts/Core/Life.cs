using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What one can work as. New jobs go to the end: the numbers are kept in saves.</summary>
    public enum Job : byte { None, School, Taxi, Courier, Service, Bus, Truck, Medic, Police }

    /// <summary>What a person has made of his life in the open world. Lies in the save of the game. What came later stands in LifeSave.cs.</summary>
    [Serializable]
    public sealed partial class LifeSave
    {
        public const int Room = 16; public int who, xp, trips, parcels, fixes, paydays; public bool licence, met; public float fuel = 1, worked; public bool[] owned = new bool[Room];
        /// <summary>Police (Core/Law.cs): a fine that could not be paid yet, how often he got away and was caught, people he has stopped as an officer; calm: no police at all.</summary>
        public int debt, escapes, arrests, caught; public bool calm;
        public void Mend()
        {
            debt = Math.Clamp(debt, 0, 5000); escapes = Math.Max(0, escapes); arrests = Math.Max(0, arrests); caught = Math.Max(0, caught); if (owned == null || owned.Length != Room) owned = new bool[Room];
            if (float.IsNaN(fuel)) fuel = 1;
            fuel = Math.Clamp(fuel, 0, 1); who = Math.Clamp(who, 0, 15); xp = Math.Max(0, xp); if (float.IsNaN(worked) || worked < 0) worked = 0;
            MendMore();
        }
        /// <summary>Of two lives of the same person the better one in everything.</summary>
        public void Join(LifeSave o)
        {
            if (o == null) return;
            o.Mend(); xp = Math.Max(xp, o.xp); trips = Math.Max(trips, o.trips); parcels = Math.Max(parcels, o.parcels); fixes = Math.Max(fixes, o.fixes); paydays = Math.Max(paydays, o.paydays); licence |= o.licence; debt = Math.Min(debt, o.debt); escapes = Math.Max(escapes, o.escapes); arrests = Math.Max(arrests, o.arrests); caught = Math.Max(caught, o.caught); calm |= o.calm; met |= o.met;
            for (int i = 0; i < Room; i++) owned[i] |= o.owned[i];
            JoinMore(o);
        }
        public LifeSave Copy() { var c = (LifeSave)MemberwiseClone(); c.owned = (bool[])owned.Clone(); CopyMore(c); return c; }
        partial void MendMore(); partial void JoinMore(LifeSave o); partial void CopyMore(LifeSave c);
    }

    /// <summary>
    /// The life of the person in the open world: jobs, pay day, fuel, houses and shops to buy.
    /// Everything that can be done says by a goal where to go and by a button what to do there. Plain C#, so the tests work whole days through it.
    /// This file holds what all of it shares. The jobs: LifeWork.cs (test, taxi, courier, road service), LifeJobs.cs (bus, truck, paramedic), LifePolice.cs.
    /// The day round the work (shops, tasks, savings): LifeDay.cs and LifeTasks.cs.
    /// </summary>
    public sealed partial class Life
    {
        public sealed class Estate { public string name; public bool shop; public Vector3 door, kerb; public float way; public int price, income, number; }
        /// <summary>What the person is doing in this moment. knock: how hard the car has hit something in this step; press: he has just pressed the button.</summary>
        public struct Now { public Vector3 place, car, carAhead; public float speed, slow, knock, half, wide; public bool walks, press; }

        public readonly OpenMap map; public readonly Streets streets; public readonly LifeSave save; public readonly List<Estate> estates = new List<Estate>();
        public Job job { get; private set; } public int step { get; private set; }
        /// <summary>Where to go now, what is written there, and whether one has to go there on foot.</summary>
        public bool hasGoal { get; private set; } public Vector3 goal { get; private set; } public float reach { get; private set; } public string title { get; private set; } = ""; public string note { get; private set; } = "";
        public bool onFoot { get; private set; } public int goals { get; private set; }
        /// <summary>What the large button says now; null when there is nothing to do here. doing: 0 to 1 while something takes its time; working: what is said meanwhile.</summary>
        public string button { get; private set; } public float doing { get; private set; } public Act does { get; private set; } = Act.Idle; public bool busy => doing > 0; public string working { get; private set; }
        /// <summary>How the customer feels, the patient, or what is left of the load, 0 to 1; below zero when nothing of the kind is going on. left: seconds, or the faults that are left in the test.</summary>
        public float mood { get; private set; } = -1; public float left { get; private set; } = -1;
        /// <summary>News for the screen: a large word, a small one, whether it is good; coins that have been earned or spent; a soul was given something.</summary>
        public Action<string, string, bool> Said; public Action<int> Paid; public Func<int> Coins; public Action Kept;
        /// <summary>The vehicle of the job (an id of Cars.All that only work has), null: he drives his own car. The game gives it to him in the yard and takes it back when the work is over (Race/Work.cs).</summary>
        public string vehicle { get; private set; }
        /// <summary>Tonnes that lie on the truck now.</summary>
        public float cargo { get; private set; }
        /// <summary>The blue lights are on: on the way to a patient, and with him to the hospital.</summary>
        public bool siren { get; private set; }

        EndlessRoad.Dice dice; float way, fast, hurry, ride; int faults, ask = -1, stops; Soul soul; public Mover broken { get; private set; } Vector3 spot; float askEnd; int mate; string who;
        readonly List<Vector3> test = new List<Vector3>();

        public Life(OpenMap map, Streets streets, LifeSave save, int seed = 5)
        {
            this.map = map; this.streets = streets; this.save = save; save.Mend(); dice = new EndlessRoad.Dice(seed * 131 + 9);
            foreach (var (a, b) in new[] { ("king", "lime"), ("king", "oak"), ("elm", "oak"), ("main", "oak"), ("main", "lime") }) if (Meet(a, b, out var p)) test.Add(p);
            Add("PARK STREET FLAT", false, -120, -330, 2500, 60); Add("KING STREET LOFT", false, 30, -250, 7000, 150); Add("LIME AVENUE HOUSE", false, -70, -230, 16000, 320);
            Add("CORNER CAFE", true, -170, -160, 5000, 140); Add("ROSE FASHION", true, 30, -160, 12000, 320); Add("KING STREET HOTEL", true, -210, -250, 30000, 800);
        }
        // The house nearest to these metres, whose door no other one has.
        void Add(string name, bool shop, float x, float z, int price, int income)
        {
            int best = -1; float least = 70 * 70; for (int i = 0; i < map.houses.Count; i++)
            {
                var h = map.houses[i]; if (h.kind > 4 || h.floors < 1) continue; float d = (h.x - x) * (h.x - x) + (h.z - z) * (h.z - z);
                if (d < least && !estates.Exists(e => e.name != name && Math.Abs(e.door.X - Door(h).X) + Math.Abs(e.door.Z - Door(h).Z) < 9)) { least = d; best = i; }
            }
            if (best < 0) return; var q = map.houses[best]; var at = Door(q); estates.Add(new Estate { name = name, shop = shop, door = at, kerb = Kerb(at, 2), way = q.way, price = price, income = income, number = estates.Count });
        }
        // Three metres before the front of a house.
        Vector3 Door(in OpenMap.House h) => Places.Door(map, h);
        bool Meet(string a, string b, out Vector3 at)
        {
            foreach (var j in map.joints) { string p = map.roads[j.a].name, q = map.roads[j.b].name; if (p == a && q == b || p == b && q == a) { at = new Vector3(j.x, map.Height(j.x, j.z), j.z); return true; } }
            at = default; return false;
        }

        // --- Level and money ------------------------------------------------------------------------------------
        public static int LevelOf(int xp) => (int)((1 + MathF.Sqrt(1 + 8 * xp / 150f)) / 2); public static int Needs(int level) => 75 * level * (level - 1); public int Level => LevelOf(save.xp);
        /// <summary>How far on the way to the next level, 0 to 1.</summary>
        public float Share { get { int l = Level, a = Needs(l), b = Needs(l + 1); return (save.xp - a) / (float)Math.Max(1, b - a); } }
        /// <summary>What the level adds to each pay: 1 to 1.5.</summary>
        public float More => 1 + Math.Min(.5f, .04f * (Level - 1));
        static int Five(float coins) => (int)MathF.Round(coins / 5) * 5;

        /// <summary>A piece of work that is done, for the card on the screen: what it was, the coins, what part of them came on top, the experience.</summary>
        public sealed class Result { public string title, note; public int coins, xp, row, streak, debt, level; public bool fed, gift; }
        public readonly Result result = new Result();
        /// <summary>A piece of work is done. Without anybody who listens it is said as news.</summary>
        public Action<Result> Done;
        /// <summary>How many pieces of work in a row went well; each one after the first adds 5 % to the pay, 25 % at most.</summary>
        public int row { get; private set; } public float Streak => Math.Min(.25f, .05f * Math.Max(0, row - 1));
        /// <summary>What a meal adds to the pay.</summary>
        public const float FedMore = .10f, FedFor = 600;

        /// <summary>The pay for a piece of work. Level, row and a meal come on top, and a part of it goes to what he owes.</summary>
        void Earn(float coins, int xp, string big, string small)
        {
            int was = Level; bool work = job != Job.School; if (work) row++; float own = coins * More, on = work ? Streak : 0, meal = work && save.fed > 0 ? FedMore : 0; int c = Five(own * (1 + on + meal));
            save.xp += xp; save.earned += c; int owed = Give(c);
            Tell(big, small, c, xp, owed, was, false, (int)MathF.Round(on * 100), meal > 0); Did(Deed.Coins, c); if (work) Did(Deed.Row, row, true); Kept?.Invoke();
        }
        /// <summary>Coins that are no pay: a present for a task that is done. All of them are his.</summary>
        void Gift(int coins, string big, string small) { Paid?.Invoke(coins); Tell(big, small, coins, 0, 0, Level, true); Kept?.Invoke(); }
        void Tell(string big, string small, int c, int xp, int owed, int was, bool gift, int streak = 0, bool fed = false)
        {
            var r = result; r.title = big; r.note = small; r.coins = c; r.xp = xp; r.debt = owed; r.gift = gift; r.streak = streak; r.fed = fed; r.row = gift ? 0 : row; r.level = Level > was ? Level : 0;
            if (Done != null) { Done(r); return; }
            Said?.Invoke(big, (small == null ? "" : small + "   ") + "+" + c + " COINS", true); if (Level > was) Said?.Invoke("LEVEL " + Level, "Every job pays more now", true);
        }
        // Coins that come in; three of ten go to the debt as long as there is one. Gives what went there.
        int Give(int c) { int owed = Math.Min(save.debt, c * 3 / 10); save.debt -= owed; Paid?.Invoke(c - owed); return owed; }
        /// <summary>Something went wrong: the row begins anew.</summary>
        void Lost(string big, string small) { row = 0; Said?.Invoke(big, small, false); }
        /// <summary>A fine: what he has is taken, the rest he owes and pays from his next jobs. Nobody is stopped by it. Gives what was taken now.</summary>
        public int Fine(int coins, string big, string small = null)
        {
            coins = Math.Max(0, coins); int now = Math.Min(coins, Math.Max(0, Coins?.Invoke() ?? 0)); save.debt += coins - now; save.fines += coins; if (now > 0) Paid?.Invoke(-now);
            Said?.Invoke(big, (small == null ? "" : small + "   ") + (now > 0 || coins == 0 ? "-" + now + " COINS" : "") + (now < coins ? (now > 0 ? ", " : "") + (coins - now) + " ARE LEFT TO PAY" : ""), false); Kept?.Invoke(); return now;
        }

        public const float PayEvery = 600; public int Income { get { int n = 80 + 20 * Level; foreach (var e in estates) if (save.owned[e.number]) n += e.income; return n; } }
        public bool Owns(Estate e) => save.owned[e.number]; public Estate Home { get { Estate h = null; foreach (var e in estates) if (!e.shop && Owns(e)) h = e; return h; } }
        public const int FuelPrice = 120;

        // --- Places where work begins ----------------------------------------------------------------------------
        public static readonly string[] YardOf = { "", "school", "taxi", "post", "works", "bus", "cargo", "hospital", "police" };
        public static readonly string[] JobNames = { "", "DRIVING TEST", "TAXI DRIVER", "COURIER", "ROAD SERVICE", "BUS DRIVER", "TRUCK DRIVER", "PARAMEDIC", "POLICE OFFICER" };
        /// <summary>From which level on somebody is taken for it, and what it brings in a minute of work, without what the level adds.</summary>
        public static readonly int[] From = { 1, 1, 1, 1, 1, 2, 4, 3, 3 }, Minute = { 0, 0, 90, 70, 120, 90, 150, 120, 120 };
        /// <summary>About so many coins does a job bring this person in a minute.</summary>
        public int PerMinute(Job j) => Five(Minute[(int)j] * More);
        readonly OpenMap.Pad[] yards = new OpenMap.Pad[YardOf.Length]; readonly bool[] yardSeen = new bool[YardOf.Length];
        public OpenMap.Pad Yard(Job j) { int i = (int)j; if (!yardSeen[i]) { yardSeen[i] = true; yards[i] = FindYard(j); } return yards[i]; }
        OpenMap.Pad FindYard(Job j)
        {
            foreach (var p in map.pads) if (p.name == YardOf[(int)j]) return p;
            var q = map.Places.Of(YardOf[(int)j]); return q == null ? default : new OpenMap.Pad { name = q.id, x = q.spot.X, z = q.spot.Z, y = q.spot.Y, a = q.a, b = q.b };
        }
        /// <summary>What the yard of a job is called.</summary>
        public string YardName(Job j) => OpenMap.Yards.TryGetValue(YardOf[(int)j], out var yard) ? yard + " YARD" : map.Places.Of(YardOf[(int)j])?.name ?? "";
        /// <summary>A place in the yard where a car can stand; its way out is to the south or north, whichever street is there.</summary>
        public Vector3 YardSpot(Job j) { var p = Yard(j); return new Vector3(p.x, p.y, p.z); }
        public bool May(Job j) => (j == Job.School || j == Job.Courier || save.licence) && Level >= From[(int)j];
        /// <summary>What he has to have first for this job, null when he can begin.</summary>
        public string Needs(Job j) => May(j) ? null : j != Job.School && j != Job.Courier && !save.licence ? "NEEDS THE LICENCE" : "FROM LEVEL " + From[(int)j];
        static bool In(OpenMap.Pad p, Vector3 v) => Math.Abs(v.X - p.x) < p.a + 1 && Math.Abs(v.Z - p.z) < p.b + 1;

        /// <summary>Takes a job. It begins in its yard.</summary>
        public bool Begin(Job j)
        {
            Stop(false); if (j == Job.None) return false;
            if (!May(j)) { bool test = j != Job.Courier && !save.licence; Said?.Invoke(test ? "LICENCE NEEDED" : "LEVEL " + From[(int)j] + " NEEDED", test ? "Pass the driving test first" : "You are at level " + Level + ". Every job brings you closer", false); return false; }
            job = j; step = 0; stops = 0; Goal(YardSpot(j), 12, j == Job.School ? "DRIVING SCHOOL" : JobNames[(int)j], j == Job.School ? "Stop in the yard" : "Start: " + YardName(j)); return true;
        }
        public void Stop(bool say = true)
        {
            if (job != Job.None && say) Said?.Invoke("WORK IS OVER", JobNames[(int)job], true);
            job = Job.None; vehicle = null; step = 0; hasGoal = false; mood = left = -1; doing = 0; does = Act.Idle; working = null; choice = null; quiz = null; siren = false; cargo = 0; row = 0; aboard = 0; Away();
        }
        void Away() { if (soul != null) soul.on = false; soul = null; broken = null; streets.broken = null; for (int i = 0; i < Waiting; i++) streets.souls[Streets.MostSouls + i].on = false; }
        void Goal(Vector3 at, float reach, string title, string note, bool foot = false) { at.Y = map.Height(at.X, at.Z, at.Y + 2); goal = at; this.reach = reach; this.title = title; this.note = note; onFoot = foot; hasGoal = true; goals++; }
        // Something that takes its time begins: what the button says meanwhile, and what his body does.
        void Start(string word, Act act) { doing = .001f; does = act; working = word; }
        void Rest() { doing = 0; does = Act.Idle; working = null; }

        static readonly string[] Men = { "RAHUL", "ARJUN", "VIKRAM", "SAM", "LEO", "KABIR", "MARCO", "ADAM" }, Women = { "PRIYA", "ANANYA", "MEERA", "SARA", "NINA", "ZOYA", "LENA", "ISHA" };
        static readonly bool[] Woman = { false, false, true, true, false, false, false, true, false };
        int Somebody() { int w = dice.Of(8); return w == 5 ? 0 : w; } string Name(int w) => (Woman[w] ? Women : Men)[dice.Of(8)];

        // A place on a pavement of the town so many metres from here; kerb: the point on the road beside it.
        bool Pavement(Vector3 from, float least, float most, out Vector3 at, out Vector3 kerb, out float face, out string street)
        {
            for (int i = 0; i < 400; i++)
            {
                var r = map.roads[dice.Of(map.roads.Count)]; if (!r.Paved) continue; int row = dice.Of(r.n); if ((r.flags[row] & OpenMap.Pave) == 0 || (r.flags[r.Wrap(row + 7)] & OpenMap.Pave) == 0 || (r.flags[r.Wrap(row - 7)] & OpenMap.Pave) == 0) continue;
                int hand = dice.Next() < .5f ? 1 : -1; at = r.At(row, hand * (r.half + 2.1f)); float d = (at - from).Length(); if (d < least || d > most || map.Taken(at.X, at.Z, r.number) || Corner(at, 22)) continue;
                kerb = r.At(row, hand * (r.half - 2)); var h = r.Ahead(row); face = MathF.Atan2(-h.Z * hand, h.X * hand); street = OpenMap.Street(r.name); return true;
            }
            at = kerb = default; face = 0; street = ""; return false;
        }
        bool Corner(Vector3 at, float close) { foreach (var j in map.joints) if ((j.x - at.X) * (j.x - at.X) + (j.z - at.Z) * (j.z - at.Z) < close * close) return true; return false; }

        // --- One step --------------------------------------------------------------------------------------------
        public void Step(in Now n, float dt)
        {
            button = null; still = n.speed < 1 ? still + dt : 0; Swings(n, dt); save.worked += dt; if (save.worked >= PayEvery) { save.worked -= PayEvery; PayDay(1); }
            // The boss pays for the petrol of a vehicle of the job. Whoever stands on the gas needs more.
            if (!n.walks && vehicle == null) save.fuel = Math.Max(0, save.fuel - n.speed * dt / 60000 * (1 + .006f * n.speed) * (1 + .5f * Math.Clamp(-n.slow / 5, 0, 1)));
            askEnd -= dt; if (askEnd < 0) ask = -1;
            switch (job) { case Job.School: School(n, dt); break; case Job.Taxi: Taxi(n, dt); break; case Job.Courier: Courier(n, dt); break; case Job.Service: Service(n, dt); break; default: Later(n, dt); break; }
            Every(n, dt); if (button == null && doing <= 0) Around(n);
        }
        // How long he has been standing, and how hard the car goes round a bend, metres each second each second.
        float still, swing, wasWay;
        void Swings(in Now n, float dt) { float to = MathF.Atan2(n.carAhead.X, n.carAhead.Z), d = Math.Abs(Walker.Turn(to - wasWay)); wasWay = to; if (dt > 0) swing += ((n.walks || d > .5f ? 0 : d / dt * n.speed) - swing) * (1 - MathF.Exp(-4 * dt)); }
        float Far(Vector3 a) { float dx = a.X - goal.X, dz = a.Z - goal.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        static float Flat(Vector3 a, Vector3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
        bool Press(in Now n, string word) { button = word; return n.press; }
        // The same words are asked for in every step: they are put together anew only when they change.
        string wordA, wordB, wordC, wordIs; int wordN = int.MinValue;
        string Word(string a, int n) { if (wordA != a || wordN != n) { wordA = a; wordN = n; wordIs = a + n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); } return wordIs; }
        string Word(string a, string b) { if (!ReferenceEquals(wordB, a) || !ReferenceEquals(wordC, b)) { wordB = a; wordC = b; wordsAre = a + b; } return wordsAre; } string wordsAre;

        // --- Where other files join in (each of these is written in one file of its own) ---------------------------
        /// <summary>The jobs that came later, each in a file of its own: BUS, TRUCK, PARAMEDIC (LifeJobs.cs), POLICE OFFICER (LifePolice.cs).</summary>
        void Later(in Now n, float dt) { if (job == Job.Police) PoliceWork(n, dt); else JobWork(n, dt); }
        partial void PoliceWork(in Now n, float dt); partial void JobWork(in Now n, float dt);
        /// <summary>Runs in every step, whatever he works as: fuel stations, repair, food, tasks of the day (LifeDay.cs).</summary>
        void Every(in Now n, float dt) { DayStep(n, dt); } partial void DayStep(in Now n, float dt);

        // What one can do here without a job: fill up, repair, begin to work, buy.
        void Around(in Now n)
        {
            if (Errand(n) || Bed(n)) return;
            if (n.speed < 2.5f && job == Job.None) for (var j = Job.School; j <= Job.Police; j++)
            {
                if (j == Job.School && save.licence || !In(Yard(j), n.place) || !May(j) && j != Job.Taxi && j != Job.Service && j != Job.Bus && j != Job.Truck) continue;
                // A place that lies at the kerb of a street is meant only by somebody who stands there for a moment.
                if ((j == Job.Medic || j == Job.Police) && !(n.walks ? map.Places.Of(YardOf[(int)j])?.AtDoor(n.place) ?? false : still > 1)) continue;
                bool may = May(j); if (Press(n, j == Job.School || !save.licence && j != Job.Courier ? "TAKE THE DRIVING TEST" : may ? Word("WORK AS ", JobNames[(int)j]) : Word("FROM LEVEL ", From[(int)j]))) Begin(save.licence || j == Job.Courier ? j : Job.School);
                return;
            }
            if (n.walks) foreach (var e in estates)
            {
                float dx = e.door.X - n.place.X, dz = e.door.Z - n.place.Z; if (dx * dx + dz * dz > 9 || Owns(e)) continue;
                if (Press(n, Word(ask == e.number ? "SURE?   " : "BUY   ", e.price)))
                {
                    if ((Coins?.Invoke() ?? 0) < e.price) Said?.Invoke("TOO EXPENSIVE", "Work a little more", false); else if (ask != e.number) { ask = e.number; askEnd = 4; }
                    else { save.owned[e.number] = true; ask = -1; Paid?.Invoke(-e.price); Said?.Invoke(e.name, "It is yours: +" + e.income + " coins each pay day", true); Kept?.Invoke(); }
                }
                return;
            }
        }

        // --- What the jobs share ----------------------------------------------------------------------------------
        // The pavement beside a point near the edge of the road.
        Vector3 Curb(Vector3 p) => Beside(p, 3); Vector3 Kerb(Vector3 p, float inside) => Beside(p, -inside);
        // So far beyond the edge of the next paved road, on the side of this point.
        Vector3 Beside(Vector3 p, float beyond)
        {
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(p.X, p.Z, s), best = -1; for (int i = 0; i < k; i++) if (s[i].Paved && (best < 0 || beyond < 0 && s[i].away < s[best].away)) best = i;
            if (best < 0) return p; var r = map.roads[s[best].road]; var at = r.At(s[best].row, (s[best].side < 0 ? -1 : 1) * (r.half + beyond)); at.Y = map.Height(at.X, at.Z, at.Y + 1); return at;
        }
        // Beside the car, at the door that is nearer to this point.
        Vector3 Door_(in Now n, Vector3 to) { var right = new Vector3(n.carAhead.Z, 0, -n.carAhead.X); float e = Vector3.Dot(to - n.car, right) < 0 ? -1 : 1; return Doorway(n, e, -.25f); }
        // Beside the car: side 1 is the right one, along so many metres before its middle.
        Vector3 Doorway(in Now n, float side, float along) { var right = new Vector3(n.carAhead.Z, 0, -n.carAhead.X); var p = n.car + right * (side * (n.wide + .75f)) + n.carAhead * along; p.Y = map.Height(p.X, p.Z, n.car.Y + 1); return p; }
        readonly OpenMap.Solid[] near = new OpenMap.Solid[16];
        bool Blocked(Vector3 p) { int k = map.Around(p.X, p.Z, 3.2f, near); for (int i = 0; i < k; i++) if (near[i].Away(p.X, p.Z, p.X, p.Z, out float d, out _, out _) && d < 3) return true; return false; }
    }
}
