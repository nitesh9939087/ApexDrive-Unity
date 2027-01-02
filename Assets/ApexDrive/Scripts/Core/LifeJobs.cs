using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>A stop of the bus: where the middle of the bus stands for it, where people wait, which way the bus looks, and how far it is from the one before, in metres on the road.</summary>
    public sealed class BusStop { public string name; public Vector3 mark, stand; public float way, far; public int road, row, hand; }

    /// <summary>
    /// The bus line: nine stops at the kerbs of the town, always the same ones for everybody. It goes round so that the bus only turns right and never has to turn back.
    /// Signs and shelters may be put at <see cref="BusStop.stand"/>.
    /// </summary>
    public static partial class BusLine
    {
        // Whoever puts stops into the town (signs, shelters, marks on the road) gives them here, in the order in which the bus comes to them; then those are the line.
        static partial void Given(OpenMap map, List<BusStop> to);
        static OpenMap of; static List<BusStop> stops;
        // About where: the street, and the metres from which the nearest good piece of kerb is taken.
        static readonly (string road, string name, float x, float z)[] Plan =
        {
            ("lime", "HOSPITAL", -90, -310), ("lime", "LIME AVENUE", -90, -125), ("main", "MEET PLAZA", -40, -40), ("port", "PORT ROAD", 128, -200), ("park", "PARK STREET", 62, -355),
            ("park", "GARAGE", -140, -350), ("oak", "OAK AVENUE", -190, -225), ("elm", "ELM STREET", -40, -181), ("rose", "ROSE AVENUE", 8, -310),
        };
        public static List<BusStop> Of(OpenMap map) { if (of == map) return stops; var l = Work(map); stops = l; of = map; return l; }
        static List<BusStop> Work(OpenMap map)
        {
            var all = new List<BusStop>(); var route = new Route(map); Given(map, all); if (all.Count > 1) { for (int i = 0; i < all.Count; i++) { var a = all[(i + all.Count - 1) % all.Count]; route.Find(a.mark, all[i].mark); all[i].far = route.Long; } return all; }
            foreach (var (road, name, x, z) in Plan) { var r = map.roads.Find(q => q.name == road); int row = Kerb(map, r, x, z); if (row >= 0) all.Add(new BusStop { name = name, road = r.number, row = row, hand = 1 }); }
            // Twice round: only then does the first one know from where the bus comes.
            for (int again = 0; again < 2; again++) for (int i = 0; i < all.Count; i++)
            {
                var a = all[(i + all.Count - 1) % all.Count]; var s = all[i]; var r = map.roads[s.road]; var from = map.roads[a.road].At(a.row, a.hand * 2); var to = r.At(s.row, 0); route.Find(from, to);
                s.hand = Side(r, s.row, route); s.far = route.Long; s.mark = r.At(s.row, s.hand * (r.half - 1.62f)); s.mark.Y = map.Height(s.mark.X, s.mark.Z, s.mark.Y + 1);
                s.stand = r.At(s.row, s.hand * (r.half + 2.1f)); s.stand.Y = map.Height(s.stand.X, s.stand.Z, s.stand.Y + 1); var h = r.Ahead(s.row) * s.hand; s.way = MathF.Atan2(h.X, h.Z);
            }
            return all;
        }
        /// <summary>1 when the line comes along this road in the order of its rows, else -1: on that side of it one drives.</summary>
        public static int Side(OpenMap.Road r, int row, Route route)
        {
            var l = route.line; if (l.Count < 2) return 1; var h = r.Ahead(row); var end = l[l.Count - 1]; for (int i = l.Count - 2; i >= 0; i--) { var d = end - l[i]; d.Y = 0; if (d.LengthSquared() > 36 || i == 0) return Vector3.Dot(d, h) < 0 ? -1 : 1; }
            return 1;
        }
        // The nearest row with a straight kerb, a pavement on both sides and no corner near it.
        static int Kerb(OpenMap map, OpenMap.Road r, float x, float z)
        {
            int best = -1; float least = 1e9f; for (int i = 10; i < r.n - 10; i++)
            {
                bool good = Math.Abs(r.bend[i]) < .012f; for (int k = -8; k < 9; k += 4) good &= (r.flags[r.Wrap(i + k)] & OpenMap.Pave) != 0; if (!good) continue;
                float dx = r.x[i] - x, dz = r.z[i] - z, d = dx * dx + dz * dz; if (d >= least) continue;
                foreach (var j in map.joints) if ((j.x - r.x[i]) * (j.x - r.x[i]) + (j.z - r.z[i]) * (j.z - r.z[i]) < 24 * 24) good = false;
                if (good) { least = d; best = i; }
            }
            return best;
        }
    }

    // Work with a vehicle of the company: bus driver, truck driver, paramedic.
    public sealed partial class Life
    {
        partial void JobWork(in Now n, float dt) { switch (job) { case Job.Bus: Bus(n, dt); break; case Job.Truck: Truck(n, dt); break; case Job.Medic: Medic(n, dt); break; } }

        // --- Bus driver -----------------------------------------------------------------------------------------------
        /// <summary>So many people of Streets.souls, from number MostSouls on, belong to the work: those who wait, and behind them who has just got off.</summary>
        public const int Waiting = 5; const int Seats = 24;
        /// <summary>People in the bus; the stop where it is or that comes next.</summary>
        public int aboard { get; private set; } public int stop { get; private set; } public List<BusStop> Line => BusLine.Of(map);
        int queue, off, got, left_; float close, doors; bool exact;
        Soul Sent(int i) => streets.souls[Streets.MostSouls + i];

        void Bus(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Bus), n.place)) { vehicle = "citybus"; aboard = 0; stop = 0; mood = 1; Said?.Invoke("LINE 1", Line.Count + " stops, round and round", true); Halt(20); } return; }
            if (!n.walks) { if (n.knock > 1.5f) mood -= Math.Min(.4f, .08f + n.knock * .02f); if (n.slow > 7) mood -= dt * .09f; if (swing > 10) mood -= dt * .04f; mood = Math.Clamp(mood, 0, 1); }
            if (step == 1)
            {
                hurry -= dt; left = Math.Max(0, hurry); float d = Far(n.place); close = Math.Min(close, d); var s = Line[stop];
                note = n.walks ? "Get back into the bus" : d < 30 ? "Stop at the kerb" : hurry > 0 ? which : "You are late"; if (n.walks) return;
                // Past it: they take the next bus, and nobody has to turn round.
                if (close < 14 && d > 55) { Lost("STOP MISSED", "On to the next one"); stop = After(stop); Halt(0); return; }
                if (n.speed >= .5f || d > 9) return; exact = d < 3; if (!exact && !Press(n, "OPEN THE DOORS")) return;
                Start("DOORS ARE OPEN", Act.Idle); step = 2; doors = 0; got = 0; off = Math.Min(aboard, aboard > 0 ? 1 + dice.Of(Math.Max(1, aboard * 2 / 3)) : 0); left_ = off; aboard -= off; return;
            }
            // The doors are open: some get off, then those who wait get on, one after the other.
            doors += dt; button = ""; var door = Doorway(n, 1, n.half * .62f); bool all = true; for (int i = 0; i < queue; i++)
            {
                var q = Sent(i); if (!q.on) continue; all = false; if (doors < .5f + i * .55f) continue; q.goal = door; q.pace = 2.2f; if (Flat(q.place, door) > .9f) continue;
                q.on = false; got++; aboard++;
            }
            if (left_ > 0 && doors > .3f) { left_ = 0; var o = streets.Send(Waiting - 1, Somebody(), Doorway(n, 1, -n.half * .15f), n.carAhead.X); var away = Line[stop].stand - Line[stop].mark; o.goal = o.place + Vector3.Normalize(away) * 1.6f - n.carAhead * 9; o.goal.Y = map.Height(o.goal.X, o.goal.Z, o.goal.Y + 1); }
            doing = Math.Clamp(Math.Max(doors / 9, queue == 0 ? doors / 2 : got / (float)queue), .01f, .99f); if (!all && doors < 9 && n.speed < 1.5f || doors < 1.8f && n.speed < 1.5f) return;
            Rest(); int early = hurry > 0 ? 1 : 0; save.riders += got; Did(Deed.Rider, got); bool fine = mood > .85f && early > 0 && exact;
            float pay = got * 3.5f + off * 3.5f * mood + early * 4 + (exact ? 2 : 0) + Line[stop].far * .024f; if (mood < .5f) row = 0; Earn(pay, 8, fine ? "PERFECT STOP" : mood > .5f ? "GOOD STOP" : "ROUGH RIDE", got + " ON, " + off + " OFF" + (early > 0 ? ", IN TIME" : ", LATE"));
            mood = Math.Min(1, mood + .25f); for (int i = 0; i < queue; i++) Sent(i).on = false;
            stop = After(stop);
            if (stop == 0) { save.rounds++; Earn(50, 20, "WHOLE ROUND", "The boss adds something"); }
            Halt(0);
        }
        int After(int stop) => (stop + 1) % Line.Count;
        // The next stop, and who waits there.
        void Halt(float more)
        {
            var s = Line[stop]; step = 1; close = 1e9f; hurry = 13 + more + (more > 0 ? 60 : s.far / 8); queue = Math.Min(1 + dice.Of(4), Math.Min(Waiting - 1, Seats - aboard)); var along = new Vector3(MathF.Sin(s.way), 0, MathF.Cos(s.way));
            for (int i = 0; i < queue; i++) { var at = s.stand + along * (2.5f - i * 1.15f); var q = streets.Send(i, Somebody(), at, s.way - MathF.PI / 2); q.then = q.act = i % 2 == 0 ? Act.Idle : Act.Talk; }
            which = "Stop " + (stop + 1) + " of " + Line.Count; Goal(s.mark, 3, s.name, which);
        }

        // --- Truck driver ---------------------------------------------------------------------------------------------
        /// <summary>What can lie on the truck: tonnes, how easily it breaks, what it pays for each metre, and whether the clock runs.</summary>
        sealed class Load { public string name, back; public float tonnes, frail, pay; public bool clock; public Load(string name, float tonnes, float frail, float pay, bool clock = false) { this.name = name; this.tonnes = tonnes; this.frail = frail; this.pay = pay; this.clock = clock; } }
        static readonly Load[] Loads = { new Load("FURNITURE", 6, .8f, 1), new Load("MACHINES", 14, .55f, 1.06f), new Load("GLASS", 5, 1.7f, 1.28f), new Load("FRESH FRUIT", 7, .7f, 1.16f, true), new Load("PIANOS", 4, 1.5f, 1.22f), new Load("TIMBER", 16, .4f, .98f), new Load("ICE CREAM", 5, .5f, 1.2f, true), new Load("PLANTS", 3, 1, 1.05f) };
        static readonly Load Empties = new Load("EMPTY BOXES", 2, .5f, .8f);
        /// <summary>A bay where a truck unloads: a piece of road edge outside or in the town.</summary>
        public sealed class Bay { public string name; public Vector3 at; public float far, way; }
        // Where a truck can go: names, and the metres near which the bay is looked for. A bay lies on tar or gravel, never on a trail.
        static readonly (string name, float x, float z)[] Goods = { ("QUARRY", 560, -240), ("BEACH", -800, -120), ("HILL HOTEL", 640, 330), ("AIRPORT", -300, -400), ("MAIN STREET SHOPS", -240, -80), ("PORT ROAD STORE", 210, -300), ("COAST CAFE", -430, -92), ("EAST FARM", 640, -60), ("DRIFT PAD", 440, -560), ("ROSE FASHION", 8, -130), ("NORTH VIEW", 300, 260) };
        List<Bay> bays; struct Trip { public Load load; public Bay bay; } readonly Trip[] trips = new Trip[3]; Trip trip; bool back; float due;
        public List<Bay> Bays { get { if (bays != null) return bays; bays = new List<Bay>(); var route = new Route(map); var home = YardSpot(Job.Truck); foreach (var (name, x, z) in Goods) { var b = MakeBay(name, x, z, route, home); if (b != null) bays.Add(b); } return bays; } }
        Bay MakeBay(string name, float x, float z, Route route, Vector3 home)
        {
            OpenMap.Road best = null; int at = -1; float least = 150 * 150; foreach (var r in map.roads)
            {
                if (r.kind == RoadKind.Trail || r.kind == RoadKind.Highway) continue; for (int i = 12; i < r.n - 12; i++)
                {
                    float dx = r.x[i] - x, dz = r.z[i] - z, d = dx * dx + dz * dz; if (d >= least || Math.Abs(r.bend[i]) > .014f || (r.flags[i] & OpenMap.Bridge) != 0 || Math.Abs(r.den[i]) < 180) continue;
                    if (Math.Abs(r.y[i + 6] - r.y[i - 6]) > 2 || Corner(r.At(i, 0), 26)) continue; least = d; at = i; best = r;
                }
            }
            if (best == null) return null; route.Find(home, best.At(at, 0)); int hand = BusLine.Side(best, at, route); var p = best.At(at, hand * (best.half - 1.55f)); p.Y = map.Height(p.X, p.Z, p.Y + 1); var h = best.Ahead(at) * hand; return new Bay { name = name, at = p, far = route.Long, way = MathF.Atan2(h.X, h.Z) };
        }
        static float Worth(in Trip t) => (46 + t.bay.far * .148f) * t.load.pay;

        void Truck(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Truck), n.place)) { vehicle = "hauler"; Freight(); } return; }
            if (step == 1) { if (!Chosen(n, dt, "TAKE: ")) return; trip = trips[cards.pick]; back = false; Start("LOADING", Act.Idle); step = 2; return; }
            if (step == 2)
            {
                // Loading takes a moment, and only while he stands in the yard.
                if (n.speed > 1.5f || !In(Yard(Job.Truck), n.place)) { note = "Stand still in the yard"; if (!hasGoal) Goal(YardSpot(Job.Truck), 12, "LOADING", note); doing = .001f; button = null; return; }
                doing += dt / 3; button = ""; if (doing < 1) return; Rest(); Carry(trip.bay.far * 1.05f); Said?.Invoke(trip.load.name, "To: " + trip.bay.name + (trip.load.frail > 1.2f ? ". Careful, it breaks" : trip.load.clock ? ". It must be there in time" : ""), true); Goal(trip.bay.at, 5, trip.bay.name, trip.load.name); return;
            }
            if (step == 3)
            {
                due -= dt; if (trip.load.clock) left = Math.Max(0, due); float f = trip.load.frail; if (!n.walks) { if (n.knock > 1.5f) mood -= Math.Min(.4f, .05f + n.knock * .018f) * f; if (n.slow > 8) mood -= dt * .05f * f; if (swing > 10) mood -= dt * .03f * f; }
                if (trip.load.clock && due < 0) mood -= dt * .006f; mood = Math.Clamp(mood, 0, 1); if (mood <= .03f) { cargo = 0; mood = left = -1; Lost("ALL BROKEN", "The yard has more"); step = 0; Goal(YardSpot(Job.Truck), 12, YardName(Job.Truck), "Fetch another load"); return; }
                note = n.walks ? "Get back into the truck" : back ? "Bring the boxes home" : Far(n.place) < 30 ? "Stop in the bay" : trip.load.name; bool there = back ? In(Yard(Job.Truck), n.place) : Far(n.place) < reach; if (n.walks || !there || n.speed > .6f) return;
                Start("UNLOADING", Act.Idle); step = 4; return;
            }
            if (step == 4)
            {
                bool there = back ? In(Yard(Job.Truck), n.place) : Far(n.place) < reach + 2; if (!there || n.speed > 1.5f) { Rest(); step = 3; return; } doing += dt / 3; button = ""; if (doing < 1) return;
                Rest(); save.loads++; Did(Deed.Load); float whole = mood > .9f ? 1 : Math.Max(.5f, mood); bool intime = trip.load.clock && due > 0; float pay = back ? 24 + trip.bay.far * .07f : Worth(trip); Earn(pay * whole * (intime ? 1.08f : 1), (int)((34 + trip.bay.far * .022f) * (back ? .5f : 1)), mood > .9f ? intime ? "FRESH AND IN TIME" : "NOT A SCRATCH" : mood > .6f ? "DELIVERED" : "A FEW PIECES LEFT", (int)MathF.Round(mood * 100) + " % WHOLE");
                cargo = 0; mood = left = -1; if (back) { Freight(); return; }
                // On the way home he may take something along.
                step = 5; hurry = 0; Goal(YardSpot(Job.Truck), 12, YardName(Job.Truck), "Fetch the next load"); return;
            }
            if (step == 5)
            {
                // The empty boxes wait in the bay as long as he stands there.
                if (Flat(n.place, trip.bay.at) < 9) { if (n.speed < 1 && Press(n, "TAKE EMPTY BOXES BACK")) { Start("LOADING", Act.Idle); step = 6; hasGoal = false; } return; }
                if (n.speed < 1.5f && In(Yard(Job.Truck), n.place)) Freight(); return;
            }
            if (Flat(n.place, trip.bay.at) > 9 || n.speed > 1.5f) { Rest(); step = 5; Goal(YardSpot(Job.Truck), 12, YardName(Job.Truck), "Fetch the next load"); return; } doing += dt / 2; button = ""; if (doing < 1) return;
            Rest(); back = true; trip.load = Empties; Carry(trip.bay.far); Goal(YardSpot(Job.Truck), 12, YardName(Job.Truck), "Bring the boxes home");
        }
        void Carry(float far) { mood = 1; cargo = trip.load.tonnes; due = 30 + far / 9.5f; left = -1; step = 3; }
        // Three loads to choose from: near and easy, farther, far or frail.
        void Freight()
        {
            step = 1; hasGoal = false; mood = left = -1; cargo = 0; var all = Bays; int k = 0; for (int tries = 0; tries < 60 && k < 3; tries++)
            {
                var b = all[dice.Of(all.Count)]; var l = Loads[dice.Of(Loads.Length)]; bool had = false; for (int i = 0; i < k; i++) had |= trips[i].bay == b || trips[i].load == l; if (had || tries < 40 && (k == 0 ? b.far > 900 : k == 1 ? b.far < 500 || b.far > 1500 : b.far < 900)) continue;
                trips[k] = new Trip { load = l, bay = b }; cards.head[k] = l.name; cards.small[k] = "TO " + b.name + "\n" + (b.far / 1000).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " KM, " + l.tonnes.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " T" + (l.frail > 1.2f ? "\nBREAKS EASILY" : l.clock ? "\nAGAINST THE CLOCK" : "");
                cards.pay[k] = "~" + Five(Worth(trips[k]) * More * (1 + Streak)); k++;
            }
            if (k == 0) { Stop(); return; } Offer("WHICH LOAD?", k, 0);
        }

        // --- Paramedic -----------------------------------------------------------------------------------------------
        static readonly (string what, string help, bool sits)[] Ills = { ("FELL OFF A BIKE", "BANDAGE THE KNEE", true), ("FEELS DIZZY", "GIVE WATER", true), ("STUNG BY A BEE", "COOL THE STING", false), ("TWISTED ANKLE", "BANDAGE THE ANKLE", true), ("ATE SOMETHING BAD", "GIVE MEDICINE", true), ("TOO MUCH SUN", "GIVE SHADE AND WATER", true), ("HAND IN THE CAR DOOR", "COOL THE HAND", false) };
        int ill; float there_, road_;
        void Medic(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && (In(Yard(Job.Medic), n.place) || n.walks && map.Places.Of("hospital").AtDoor(n.place))) { vehicle = "medic"; Emergency(n); } return; }
            if (step == 5) { hurry += dt; if (hurry > 2.5f) Emergency(n); return; }
            if (soul == null) { Emergency(n); return; }
            // He gets a little worse all the time, and nobody is ever lost: at the end another ambulance comes.
            mood -= dt * (step == 4 ? .0030f : .0038f); if (step == 4 && !n.walks) { if (n.knock > 1.5f) mood -= Math.Min(.35f, .07f + n.knock * .02f); if (n.slow > 9) mood -= dt * .05f; if (swing > 12) mood -= dt * .03f; }
            mood = Math.Clamp(mood, 0, 1); if (mood <= .04f) { siren = false; soul.on = false; soul = null; mood = left = -1; Lost("ANOTHER AMBULANCE CAME", who + " is fine. Be quicker next time"); hasGoal = false; step = 5; hurry = 0; return; }
            if (step == 1)
            {
                note = n.walks ? Far(n.place) > 50 ? "Take the van, it is far" : Word("Help ", who) : Far(n.place) < 35 ? "Get out and help" : which; if (!n.walks || Far(n.place) > reach) return; if (!Press(n, Ills[ill].help)) return;
                siren = false; Start("HELPING", Act.Fix); step = 2; return;
            }
            if (step == 2)
            {
                if (!n.walks || Far(n.place) > reach + 1.5f) { Rest(); step = 1; return; } doing += dt / 4; button = ""; if (doing < 1) return; Rest(); mood = Math.Min(1, mood + .25f); soul.then = Act.Idle; step = 3; Goal(Doorway(n, 1, 0), 7, "TO THE VAN", who + " comes along"); return;
            }
            if (step == 3)
            {
                // To the door of the van, wherever it stands; he waits for who is in it already.
                var door = Doorway(n, Vector3.Dot(soul.place - n.car, new Vector3(n.carAhead.Z, 0, -n.carAhead.X)) < 0 ? -1 : 1, -n.half * .3f); soul.goal = door; if (Flat(goal, door) > 1.5f) { door.Y = map.Height(door.X, door.Z, door.Y + 2); goal = door; } note = n.walks ? "Get in, somebody comes along" : Word(who, " gets in"); if (Flat(soul.place, door) > 1.1f || n.speed > 1.5f) return;
                soul.on = false; siren = true; step = 4; var h = map.Places.Of("hospital"); road_ = Flat(h.spot, n.place); Said?.Invoke("TO THE HOSPITAL", "Quickly, but without bumps", true); which = "Bring " + who + " there"; Goal(h.spot, h.a, h.name, which); return;
            }
            if (step == 4)
            {
                note = n.walks ? "Get back into the van" : which; if (n.walks || Far(n.place) > reach || n.speed > .7f) return; siren = false; save.patients++; Did(Deed.Patient); float m = mood; soul = streets.Send(0, mate, Door_(n, map.Places.Of("hospital").door), 0); soul.goal = map.Places.Of("hospital").door;
                Earn((52 + (there_ + road_) * .092f) * (m > .75f ? 1 : Math.Max(.5f, m + .2f)) + (m > .9f ? 14 : 0), 26, m > .9f ? "AS GOOD AS NEW" : m > .5f ? "IN GOOD HANDS" : "JUST IN TIME", who + " says thank you"); mood = -1; hasGoal = false; step = 5; hurry = 0;
            }
        }
        void Emergency(in Now n)
        {
            if (!Pavement(n.place, 170, 560, out spot, out var kerb, out way, out var street) && !Pavement(n.place, 120, 2500, out spot, out kerb, out way, out street)) { Stop(); return; }
            mood = 1; step = 1; ill = dice.Of(Ills.Length); mate = Somebody(); who = Name(mate); spot.Y = map.Height(spot.X, spot.Z, spot.Y + 1); there_ = Flat(spot, n.place); soul = streets.Send(0, mate, spot, way); soul.then = soul.act = Ills[ill].sits ? Act.Sit : Act.Talk; siren = true;
            Said?.Invoke("EMERGENCY", who + " " + Ills[ill].what.ToLowerInvariant() + ", " + street, true); which = who + ": " + Ills[ill].what.ToLowerInvariant(); Goal(spot, 2.2f, street, which, true);
        }
    }
}
