using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What a police car is doing.</summary>
    public enum Duty : byte { Off, Cruise, Watch, Pull, Hunt, Look, Block, Leave }

    /// <summary>
    /// The police cars round one person. While he is left alone one or two of them drive about like everybody or stand beside the road and look at the speed.
    /// When he is wanted more come, out of his sight and by road, and hunt him the harder the more stars he has: first they follow, then they push and box him in, then they close the road ahead,
    /// lay spikes, bring a light from above and heavy cars. They drive with the limits of real cars, a little better or worse than his own, and never appear or vanish where he looks.
    /// Plain C#, all in this object: a server can hold one for each person who is wanted.
    /// </summary>
    public sealed class Patrol
    {
        public const int Most = 6, Suspect = 1000;
        public readonly Law law;
        public readonly Ways ways;
        public readonly OpenMap map;
        /// <summary>The traffic of the town, if there is any: police cars go round it, and it makes room for them.</summary>
        public Streets streets;
        public readonly Wheelman[] cars = new Wheelman[Most];
        public readonly Duty[] duty = new Duty[Most];
        /// <summary>Everybody who is on the road, filled anew in each step; who drives with the police (a suspect of the computer) may use it too.</summary>
        public readonly Crowd crowd = new Crowd();
        public readonly Trail trail = new Trail();
        /// <summary>The eye of the one who looks, and where it looks: nothing comes or goes there.</summary>
        public Vector3 eye, gaze = new Vector3(0, 0, 1);
        /// <summary>How many cars drive about while nobody is wanted, 0 to 2.</summary>
        public int calmCars = 2;
        /// <summary>A police car has just come into being, or went: for tests.</summary>
        public Action<Wheelman> Came, Went;

        /// <summary>A road that is closed by cars, with a gap. left: seconds until it is given up.</summary>
        public struct Barrier { public bool on, passed; public Vector3 at, ahead, gap; public float age; public int road, row, dir; }
        public Barrier block;
        /// <summary>A strip of spikes across one half of a road.</summary>
        public struct Strip { public bool on; public Vector3 at, ahead, a, b; public float age; }
        public Strip spikes;
        /// <summary>The light from above: where it flies and what it shines on.</summary>
        public struct Flyer { public bool on, has; public Vector3 at, light; public float way, stays, comes, vx, vz; }
        public Flyer flyer;

        // What the cars can do: as good as his own, as far as a person gets that out of it.
        float top = 62, pull = 7, stop = 11, hold = 1;
        EndlessRoad.Dice dice;
        float time, spawnIn, planIn, blockIn = 25, spikeIn = 30, calmIn = 3;
        readonly float[] until = new float[Most], attack = new float[Most], far = new float[Most];
        readonly int[] byDistance = new int[Most];
        readonly OpenMap.Solid[] near = new OpenMap.Solid[16];
        readonly Ride sedan, heavy;
        int born, puller = -1;
        Law.Now him;

        public Patrol(Law law, Ways ways, Streets streets = null, int seed = 3)
        {
            this.law = law;
            this.ways = ways;
            this.streets = streets;
            map = ways.map;
            dice = new EndlessRoad.Dice(seed * 311 + 17);
            foreach (var r in Rides.All) { if (r.id == "sedan") sedan = r; if (r.id == "suv") heavy = r; }
            sedan ??= Rides.All[0];
            heavy ??= sedan;
            for (int i = 0; i < Most; i++) cars[i] = new Wheelman(ways, i + 1, seed) { crowd = crowd, trail = trail };
        }

        /// <summary>
        /// The police drive cars that fit his own. top: m/s, pull: how his car speeds up at low speed, stop: its brakes, grip: what its tyres hold to the side, all in m/s².
        /// </summary>
        public void Tie(float top, float pull, float stop, float grip)
        {
            this.top = Math.Clamp(top, 40, 92);
            this.pull = Math.Clamp(pull, 5, 13);
            this.stop = Math.Clamp(stop * .8f, 10, 17);
            hold = Math.Clamp(MathF.Sqrt(grip / 40), .8f, 1.2f);
        }
        static readonly float[] TopBy = { .8f, .92f, .93f, .95f, .97f, 1 }, PullBy = { .8f, .95f, .98f, 1.02f, 1.08f, 1.15f }, HoldBy = { 12, 15.5f, 15.5f, 16.5f, 18, 20 };

        public void Clear()
        {
            for (int i = 0; i < Most; i++) { if (cars[i].on) Gone(i); duty[i] = Duty.Off; }
            block.on = spikes.on = flyer.on = false;
            trail.Clear();
            spawnIn = 0;
            calmIn = 2;
            blockIn = 25;
            spikeIn = 30;
            puller = -1;
        }
        public int Count { get { int n = 0; foreach (var c in cars) if (c.on) n++; return n; } }

        // --- One step ------------------------------------------------------------------------------------------------
        /// <summary>him: the person. The law is asked and told here too.</summary>
        public void Step(in Law.Now him, float dt)
        {
            this.him = him;
            time += dt;
            law.Step(him, cars, Most, flyer.on && flyer.has, dt);
            Meet();
            bool off = law.save.calm || him.duty && !law.Wants;
            if (law.Wants) trail.Note(him.place); else if (trail.count > 0) trail.Clear();
            if (off) { Quiet(0, dt); }
            else if (law.Wants) Hunt(dt);
            else if (law.state == Wanted.Halt) Pull(dt);
            else if (law.state == Wanted.Free) Quiet(calmCars, dt);
            Fly(dt);
            for (int i = 0; i < Most; i++)
            {
                var c = cars[i];
                if (!c.on) continue;
                c.seen = Visible(c.place, 70);
                c.Step(dt);
                Far_(i, dt);
            }
            for (int i = 0; i < Most; i++) for (int k = i + 1; k < Most; k++) if (cars[i].on && cars[k].on && !(cars[i].held && cars[k].held)) Wheelman.Touch(cars[i], cars[k]);
        }

        void Meet()
        {
            crowd.Clear();
            crowd.Add(him.place, him.vx, him.vz, him.half, him.wide, Suspect);
            for (int i = 0; i < Most; i++) crowd.Add(cars[i]);
            if (streets == null) return;
            foreach (var m in streets.cars) crowd.Add(m);
            if (streets.broken != null) crowd.Add(streets.broken);
        }
        Prey Target => new Prey { place = him.place, vx = him.vx, vz = him.vz, way = him.way, half = him.half, wide = him.wide, id = Suspect };

        // --- What he can see -------------------------------------------------------------------------------------------
        /// <summary>Would he see something that comes or goes here? within: so near he notices it also behind him.</summary>
        public bool Visible(Vector3 p, float within = 90)
        {
            float dx = p.X - eye.X, dz = p.Z - eye.Z, d = MathF.Sqrt(dx * dx + dz * dz);
            if (d < within) return true;
            if (d > 300) return false;
            float l = MathF.Sqrt(gaze.X * gaze.X + gaze.Z * gaze.Z);
            if (l > .01f && (dx * gaze.X + dz * gaze.Z) / (d * l) < .45f) return false;
            return Law.Open(map, eye, p, near);
        }
        void Gone(int i)
        {
            var c = cars[i];
            c.on = c.siren = c.lights = false;
            duty[i] = Duty.Off;
            if (puller == i) puller = -1;
            Went?.Invoke(c);
        }
        // Who is left far behind goes, when nobody looks, and comes again nearer.
        void Far_(int i, float dt)
        {
            var c = cars[i];
            float d = Flat(c.place, him.place), limit = duty[i] == Duty.Block ? 460 : law.state == Wanted.Chase ? 300 - 10 * law.stars : 420;
            far[i] = d > limit || c.lost ? far[i] + dt : 0;
            if ((far[i] > (law.Wants ? 3 : 6) || d > limit + 220) && !Visible(c.place)) { far[i] = 0; Gone(i); }
        }
        static float Flat(Vector3 a, Vector3 b) { float x = a.X - b.X, z = a.Z - b.Z; return MathF.Sqrt(x * x + z * z); }

        // --- New cars ---------------------------------------------------------------------------------------------------
        int Free_() { for (int i = 0; i < Most; i++) if (!cars[i].on) return i; return -1; }
        /// <summary>Puts a car on a road where he does not see it. least, most: how far from him. moving: with how much speed.</summary>
        bool Spawn(Duty what, float least, float most, float moving, out int which)
        {
            which = Free_();
            if (which < 0) return false;
            var aim = ways.Target(him.place);
            float best = 1e9f;
            int road = -1, row = 0, dir = 1;
            float v = him.Speed;
            for (int k = 0; k < 40; k++)
            {
                float pick = dice.Next() * ways.rows;
                int r = ways.paved[0];
                foreach (int q in ways.paved) { r = q; if ((pick -= map.roads[q].n) < 0) break; }
                var o = map.roads[r];
                int at = dice.Of(o.n);
                float dx = o.x[at] - him.place.X, dz = o.z[at] - him.place.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d < least || d > most || !Ways.Inside(o, at, 8)) continue;
                int way = ways.Left(r, at, 1, aim) < ways.Left(r, at, -1, aim) ? 1 : -1;
                float road_ = ways.Left(r, at, way, aim), ahead = v > 8 ? (dx * him.vx + dz * him.vz) / (d * v) : 0;
                if (road_ > 750 && what == Duty.Hunt) continue;
                // Rather before him than behind him: from there one meets him.
                float cost = road_ - ahead * 130 + dice.Next() * 60;
                if (cost >= best) continue;
                var p = o.At(at, way * Side(o));
                if (Visible(p) || Crowded(p)) continue;
                best = cost;
                road = r;
                row = at;
                dir = way;
            }
            if (road < 0) return false;
            var t = map.roads[road];
            if (what == Duty.Cruise && dice.Next() < .5f) dir = -dir;
            var h = t.Ahead(row) * dir;
            Make(which, t.At(row, dir * Side(t)), MathF.Atan2(h.X, h.Z), moving, what, false);
            return true;
        }
        static float Side(OpenMap.Road r) => r.kind == RoadKind.Highway ? 5.4f : Math.Min(2.05f, r.half * .5f);
        bool Crowded(Vector3 p)
        {
            for (int i = 0; i < crowd.n; i++) if (MathF.Abs(crowd.all[i].x - p.X) < 11 && MathF.Abs(crowd.all[i].z - p.Z) < 11) return true;
            return !cars[0].Empty(p);
        }
        void Make(int i, Vector3 at, float way, float speed, Duty what, bool big)
        {
            var c = cars[i];
            c.on = true;
            c.born = ++born;
            c.ride = big ? heavy : sedan;
            c.Put(at, way, speed);
            c.Park();
            c.siren = c.lights = false;
            duty[i] = what;
            until[i] = time + dice.In(40, 90);
            attack[i] = time + dice.In(1, 3);
            far[i] = 0;
            Fit(i);
            Came?.Invoke(c);
        }
        /// <summary>Puts a police car to a place, for a story or a test; nobody looks whether it is seen. Null: all of them are out already.</summary>
        public Wheelman Place(Vector3 at, float way, float speed = 0)
        {
            int i = Free_();
            if (i < 0) return null;
            Make(i, at, way, speed, Duty.Cruise, false);
            return cars[i];
        }
        // What this car can do just now. Who has fallen back gets a little more, who is right behind him a little less: the chase stays one.
        void Fit(int i)
        {
            var c = cars[i];
            int s = law.stars;
            float gap = Flat(c.place, him.place), more = Math.Clamp((gap - 30) / 160, 0, 1), less = gap < 16 && s < 4 ? .97f : 1;
            bool big = c.ride == heavy;
            c.car = Wheelman.Nature.Of(c.ride, top * TopBy[s] * (1 + .15f * more) * less * (big ? .97f : 1), pull * PullBy[s] * (1 + .35f * more) * (big ? .95f : 1), stop, HoldBy[s] * hold * (1 + .14f * more) * (big ? .95f : 1));
            c.car.mass = big ? 2100 : 1450;
        }

        // --- Nobody is wanted -----------------------------------------------------------------------------------------------
        void Quiet(int want, float dt)
        {
            block.on = spikes.on = false;
            int have = 0;
            for (int i = 0; i < Most; i++)
            {
                var c = cars[i];
                if (!c.on) continue;
                have++;
                c.siren = c.lights = false;
                if (duty[i] == Duty.Cruise || duty[i] == Duty.Watch)
                {
                    if (have > want && !Visible(c.place)) { Gone(i); have--; continue; }
                    if (time > until[i]) Change(i);
                }
                else { duty[i] = Duty.Cruise; until[i] = time + dice.In(30, 60); }
                c.polite = true;
                if (duty[i] == Duty.Cruise)
                {
                    Fit(i);
                    int limit = Law.Limit(map, c.place);
                    c.Roam(limit >= 130 ? 24 : limit >= 90 ? 17 : 12);
                }
                else c.Park();
            }
            if (have >= want || (calmIn -= dt) > 0) return;
            calmIn = Spawn(Duty.Cruise, 150, 320, 11, out int made) ? dice.In(6, 18) : .5f;
            if (made >= 0 && cars[made].on && dice.Next() < .45f && cars[made].seen == false) Stand(made);
        }
        // From driving to standing beside the road and back. Where somebody looks it only drives on.
        void Change(int i)
        {
            until[i] = time + dice.In(45, 100);
            if (duty[i] == Duty.Watch) { duty[i] = Duty.Cruise; return; }
            if (dice.Next() < .5f && !Visible(cars[i].place)) Stand(i);
        }
        // Beside a straight piece of road, looking towards those who come.
        void Stand(int i)
        {
            var c = cars[i];
            if (!ways.Locate(c.place, out int road, out int row, true, false)) return;
            var r = map.roads[road];
            for (int k = 0; k < 14; k++)
            {
                int at = row + (k % 2 == 0 ? 3 : -3) * (k + 1);
                if (!Ways.Inside(r, at, 10)) continue;
                at = r.Wrap(at);
                if ((r.flags[at] & (OpenMap.Bridge | OpenMap.RailLeft | OpenMap.RailRight)) != 0 || Math.Abs(r.den[at]) < 190) continue;
                int side = (k & 2) == 0 ? 1 : -1;
                var p = r.At(at, side * (r.half + 1.5f));
                if (Visible(p) || Crowded(p) || map.Taken(p.X, p.Z, road)) continue;
                var h = r.Ahead(at) * -side;
                c.Put(p, MathF.Atan2(h.X, h.Z) + side * .35f);
                c.Park();
                duty[i] = Duty.Watch;
                return;
            }
        }

        // --- He shall stop -----------------------------------------------------------------------------------------------
        void Pull(float dt)
        {
            if (puller < 0 || !cars[puller].on)
            {
                float best = 1e9f;
                for (int i = 0; i < Most; i++) if (cars[i].on) { float d = Flat(cars[i].place, him.place); if (d < best) { best = d; puller = i; } }
                if (puller < 0) { if (Spawn(Duty.Pull, 150, 260, 20, out int made)) puller = made; return; }
            }
            for (int i = 0; i < Most; i++)
            {
                var c = cars[i];
                if (!c.on) continue;
                if (i != puller) { if (duty[i] == Duty.Cruise) c.Roam(12); continue; }
                duty[i] = Duty.Pull;
                c.siren = c.lights = true;
                c.polite = false;
                Fit(i);
                c.Chase(Target, 60, 0, him.Speed < 5 ? -(him.half + c.car.half + 2.6f) : -12, false);
            }
        }

        // --- He is wanted --------------------------------------------------------------------------------------------------
        void Hunt(float dt)
        {
            int s = law.stars, want = Law.Cars[s], have = 0;
            puller = -1;
            for (int i = 0; i < Most; i++)
            {
                if (!cars[i].on) continue;
                have++;
                cars[i].siren = cars[i].lights = true;
                cars[i].polite = false;
                if (duty[i] != Duty.Hunt && duty[i] != Duty.Look && duty[i] != Duty.Block) duty[i] = Duty.Hunt;
            }
            if (have < want && (spawnIn -= dt) <= 0)
            {
                bool big = s >= 5 && Heavies() < 3;
                if (Spawn(Duty.Hunt, 150, him.Speed > 40 ? 420 : 300, 20, out int made)) { spawnIn = law.state == Wanted.Search ? 4 : 1.5f; if (big) { cars[made].ride = heavy; Fit(made); } }
                else spawnIn = .3f;
            }
            if ((planIn -= dt) <= 0) { planIn = .4f; Plan(s); }
            for (int i = 0; i < Most; i++) if (cars[i].on && duty[i] == Duty.Hunt) Order(i, s);
            Blocks(s, dt);
            Strips(s, dt);
        }
        int Heavies() { int n = 0; foreach (var c in cars) if (c.on && c.ride == heavy) n++; return n; }

        // Who is where: the nearest one pushes, the next ones go beside and before him.
        readonly int[] rank = new int[Most];
        void Plan(int s)
        {
            int n = 0;
            for (int i = 0; i < Most; i++)
            {
                if (!cars[i].on || duty[i] == Duty.Block) continue;
                Fit(i);
                int k = n++;
                float d = Flat(cars[i].place, him.place);
                while (k > 0 && Flat(cars[byDistance[k - 1]].place, him.place) > d) { byDistance[k] = byDistance[k - 1]; k--; }
                byDistance[k] = i;
            }
            bool search = law.state == Wanted.Search;
            for (int k = 0; k < n; k++)
            {
                int i = byDistance[k];
                rank[i] = k;
                if (!search) { duty[i] = Duty.Hunt; continue; }
                // Nobody sees him: the first one goes to where he was last, the others look through the streets round there.
                var c = cars[i];
                if (duty[i] == Duty.Look && !c.arrived && time < until[i]) continue;
                bool first = duty[i] != Duty.Look;
                duty[i] = Duty.Look;
                until[i] = time + 9;
                c.Drive(first && k == 0 ? law.last : Somewhere(Guess(first ? 60 + 90 * k : 40 + 14 * law.unseen, s), Law.Circle[s] * (first ? .3f : .6f)), first ? 50 : 24 + 2 * s, true);
            }
        }
        // He went on the way that he was going, so much they think.
        Vector3 Guess(float ahead, int s) { float l = law.went.Length(); return l < 3 ? law.last : law.last + law.went / l * Math.Min(ahead, Law.Circle[s] * .7f); }
        Vector3 Somewhere(Vector3 mid, float within)
        {
            for (int k = 0; k < 24; k++)
            {
                float a = dice.Next() * 6.283f, d = MathF.Sqrt(dice.Next()) * within;
                var p = new Vector3(mid.X + MathF.Sin(a) * d, mid.Y, mid.Z + MathF.Cos(a) * d);
                if (!ways.Locate(new Vector3(p.X, map.Height(p.X, p.Z), p.Z), out int road, out int row, true, k > 20)) continue;
                return map.roads[road].At(row, 0);
            }
            return mid;
        }

        // Where beside him each of them wants to be. The fifth part of a second decides nothing here, so it may change in every step.
        void Order(int i, int s)
        {
            var c = cars[i];
            int k = rank[i];
            float v = him.Speed, mine = him.half + c.car.half, beside = him.wide + c.car.wide;
            bool slow = v < 5;
            float x, z;
            bool ram = false;
            if (slow)
            {
                // He stands or crawls: all round him, so that he does not get away.
                z = k == 0 ? -(mine + .9f) : k == 1 ? mine + 1.1f : k == 2 ? .3f : k == 3 ? .3f : k == 4 ? -(mine + 6.5f) : mine + 6.5f;
                x = k == 2 ? beside + .9f : k == 3 ? -beside - .9f : k == 1 ? .8f : 0;
                if (s < 2 && k > 0) { z = -(mine + .9f) - 6.5f * k; x = 1.2f; }
            }
            else if (s < 2) { z = -(mine + 5 + 8 * k); x = k == 1 ? 1.5f : 0; }
            else if (s > 2 && v < 24)
            {
                // He is slow: two go before him side by side and brake together, one goes on each side, one stays behind. That is the end if he does not find a hole.
                bool front = k == 1 || k == 2;
                float hand = (k & 1) == 0 ? 1 : -1, along = Before(c, v, out float off);
                x = front ? hand * 1.2f : k > 2 ? hand * (beside + .45f) : 0;
                z = front ? mine + 2.5f : k == 3 || k == 4 ? .6f : -(mine + 1.2f);
                if (front && along > mine - 1 && along < mine + 12 && off < 3.2f) z = mine - 1.5f - .5f * s;
            }
            else
            {
                // Now and then the nearest ones drive into his rear corner, then they fall back a moment.
                bool may = time > attack[i] && k < (s < 4 ? 1 : s < 5 ? 2 : 3);
                if (may) { ram = true; if (time > attack[i] + 2.6f) attack[i] = time + dice.In(5.5f, 8) / (.6f + .25f * s); }
                int hand = (i & 1) == 0 ? 1 : -1;
                if (ram) { x = hand * him.wide * .8f; z = -him.half * .8f - c.car.half * .4f; }
                else if (k == 0) { x = 0; z = -(mine + 2.5f); }
                else if (k == 1) { x = hand * (beside + .55f); z = .8f; }
                else if (k == 2)
                {
                    // In front of him: once he is there he brakes, and with the others beside him that is a box.
                    float along = Before(c, v, out float off);
                    x = 0;
                    z = along > mine - 1 && along < mine + 14 && off < 2.6f ? mine - 4 - s : mine + 4;
                }
                else if (k == 3) { x = -hand * (beside + .55f); z = -.5f; }
                else { x = (k & 1) == 0 ? 1.6f : -1.6f; z = -(mine + 4 + 7 * (k - 3)); }
            }
            c.Chase(Target, c.car.top, x, z, ram);
        }
        // How far before him a car is on his way, and how far beside it.
        float Before(Wheelman c, float v, out float off)
        {
            float fx = c.place.X - him.place.X, fz = c.place.Z - him.place.Z;
            off = MathF.Abs(fx * him.vz - fz * him.vx) / v;
            return (fx * him.vx + fz * him.vz) / v;
        }
        /// <summary>This car has touched him: for a moment it has had enough.</summary>
        public void Bumped(Wheelman w) { int i = Array.IndexOf(cars, w); if (i >= 0) attack[i] = Math.Max(attack[i], time + dice.In(2.2f, 4) - .3f * law.stars); }

        // --- The road ahead is closed ----------------------------------------------------------------------------------------
        void Blocks(int s, float dt)
        {
            if (block.on)
            {
                block.age += dt;
                float along = (him.place.X - block.at.X) * block.ahead.X + (him.place.Z - block.at.Z) * block.ahead.Z, d = Flat(him.place, block.at);
                if (along > 4 && d < 60) block.passed = true;
                // He is through, or went another way.
                if (block.passed && along > 25 || d > 520 || block.age > 45 || along > 30) { block.on = false; for (int i = 0; i < Most; i++) if (duty[i] == Duty.Block) { duty[i] = Duty.Hunt; cars[i].polite = false; } }
                return;
            }
            blockIn -= dt * (him.Speed > 14 ? 1 : .25f);
            if (s < 3 || blockIn > 0 || !law.sees || him.Speed < 14 || him.walks) return;
            blockIn = Close(s) ? 34 - 2 * s : 1.5f;
        }
        /// <summary>The place on his road so many metres ahead, as if he went straight on everywhere.</summary>
        bool Ahead(float metres, float clear, out OpenMap.Road r, out int row, out int dir)
        {
            r = null;
            row = dir = 0;
            if (!ways.Locate(him.place, out int road, out int at, true, false)) return false;
            r = map.roads[road];
            var h = r.Ahead(at);
            float goes = him.vx * h.X + him.vz * h.Z;
            if (Math.Abs(goes) < him.Speed * .7f) return false;
            dir = goes < 0 ? -1 : 1;
            row = at + dir * (int)(metres / 2);
            if (!Ways.Inside(r, row, 12)) return false;
            row = r.Wrap(row);
            if (Math.Abs(r.den[row]) < 185 || Math.Abs(r.bend[row]) > .012f) return false;
            return !(ways.Next(road, row, 1, 0, out _, out float m) && m < clear || ways.Next(road, row, -1, 0, out _, out m) && m < clear);
        }
        /// <summary>So wide is the gap that every closed road has.</summary>
        public const float Gap = 4.2f;
        // Two cars across the road with a gap of four metres between them or beside them: who keeps his head gets through.
        bool Close(int s)
        {
            float v = him.Speed, far_ = Math.Clamp(v * 6.5f, 235, 420);
            if (!Ahead(far_, 26, out var r, out int row, out int dir)) return false;
            bool wide = r.half > 6;
            var h = r.Ahead(row) * dir;
            var right = new Vector3(h.Z, 0, -h.X);
            var mid = r.At(row, 0);
            float half = r.half, side, sa, sb, long_ = sedan.half;
            if (wide)
            {
                // Each car closes one side, the gap is somewhere near the middle.
                side = dice.In(-1.6f, 1.6f);
                sa = side - Gap / 2 - long_;
                sb = side + Gap / 2 + long_;
            }
            else
            {
                // A narrow street: one car closes one half, the second one stands behind it on the same side.
                int hand = dice.Next() < .5f ? 1 : -1;
                side = hand * (half - Gap / 2 + .3f);
                sa = side - hand * (Gap / 2 + long_);
                sb = sa - hand * .6f;
            }
            float across = MathF.Atan2(right.X, right.Z);
            var pa = mid + right * sa;
            var pb = mid + right * sb + (wide ? Vector3.Zero : h * 5.4f);
            if (Flat(pa, eye) < 230 && Visible(pa)) return false;
            int a = Pick();
            if (a < 0) return false;
            Across(a, pa, across + .15f);
            int b = wide || s > 3 ? Pick() : -1;
            if (b >= 0) Across(b, pb, across + MathF.PI - .15f);
            block = new Barrier { on = true, at = mid, ahead = h, gap = mid + right * side, road = r.number, row = row, dir = dir };
            law.Say(Word.Block, (int)far_);
            return true;
        }
        // A car that is not there yet, else one that is far behind him and that he does not see.
        int Pick()
        {
            if (Count < Math.Min(Most, Law.Cars[law.stars] + 1)) { int i = Free_(); if (i >= 0) return i; }
            int best = -1;
            float far_ = 130;
            for (int i = 0; i < Most; i++)
            {
                if (!cars[i].on || duty[i] != Duty.Hunt || rank[i] == 0) continue;
                float d = Flat(cars[i].place, him.place);
                if (d > far_ && !Visible(cars[i].place)) { far_ = d; best = i; }
            }
            if (best >= 0) Gone(best);
            return best;
        }
        void Across(int i, Vector3 at, float way)
        {
            at.Y = map.Height(at.X, at.Z, at.Y + 1);
            Make(i, at, way, 0, Duty.Block, law.stars > 4 && Heavies() < 3);
            cars[i].siren = false;
            cars[i].lights = true;
        }

        // --- Spikes ------------------------------------------------------------------------------------------------------------
        void Strips(int s, float dt)
        {
            if (spikes.on)
            {
                spikes.age += dt;
                var d = him.place - spikes.at;
                float along = d.X * spikes.ahead.X + d.Z * spikes.ahead.Z, across = MathF.Abs(d.X * spikes.ahead.Z - d.Z * spikes.ahead.X), half = Flat(spikes.a, spikes.b) / 2;
                if (MathF.Abs(along) < 1.6f && across < half + him.wide * .8f && !him.walks && him.Speed > 2) { law.Spike(); spikes.on = false; }
                else if (along > 40 || d.Length() > 480 || spikes.age > 40) spikes.on = false;
                return;
            }
            spikeIn -= dt * (him.Speed > 14 ? 1 : .25f);
            if (s < 4 || spikeIn > 0 || !law.sees || him.Speed < 16 || him.walks || law.spiked > 0 || block.on && block.age < 6) return;
            if (!Ahead(Math.Clamp(him.Speed * 5.5f, 190, 360), 20, out var r, out int row, out int dir)) { spikeIn = 1; return; }
            // Over one half of the road; the other half stays free.
            int hand = dice.Next() < .5f ? 1 : -1;
            float from = -.3f * hand, to = hand * (r.half - .2f);
            var h = r.Ahead(row) * dir;
            spikes = new Strip { on = true, ahead = h, a = r.At(row, from), b = r.At(row, to) };
            spikes.at = (spikes.a + spikes.b) / 2;
            spikeIn = 42 - 3 * s;
            law.Say(Word.Spikes, (int)Flat(spikes.at, him.place));
        }

        // --- The light from above -------------------------------------------------------------------------------------------------
        void Fly(float dt)
        {
            bool want = law.Wants && law.stars >= 4;
            if (!flyer.on)
            {
                flyer.comes -= dt;
                if (!want) { flyer.comes = Math.Min(flyer.comes, 4); return; }
                if (flyer.comes > 0) return;
                float a = dice.Next() * 6.283f;
                flyer = new Flyer { on = true, at = new Vector3(him.place.X + MathF.Sin(a) * 380, him.place.Y + 75, him.place.Z + MathF.Cos(a) * 380), light = him.place, stays = 48 };
                law.Say(Word.Heli);
                return;
            }
            flyer.stays -= dt;
            bool leaves = !want || flyer.stays < 0;
            // It follows what it sees; else its light goes round where he was last.
            float dx = him.place.X - flyer.at.X, dz = him.place.Z - flyer.at.Z, d = MathF.Sqrt(dx * dx + dz * dz), off = Flat(him.place, flyer.light);
            bool open = map.Wood(him.place.X, him.place.Z) < .45f && map.Inside(him.place.X, him.place.Z, him.place.Y) <= 0;
            flyer.has = !leaves && open && d < 150 && off < 17;
            var mark = law.sees || flyer.has ? him.place : law.last + new Vector3(MathF.Sin(time * .7f), 0, MathF.Cos(time * .9f)) * (18 + Math.Min(70, law.unseen * 6));
            float lx = mark.X - flyer.light.X, lz = mark.Z - flyer.light.Z, l = MathF.Sqrt(lx * lx + lz * lz), go = Math.Min(l, (law.sees ? 90 : 34) * dt);
            if (l > .01f) { flyer.light.X += lx / l * go; flyer.light.Z += lz / l * go; }
            flyer.light.Y = map.Height(flyer.light.X, flyer.light.Z);
            // Behind and beside him, never straight above.
            float a_ = time * .12f, tx = mark.X + MathF.Sin(a_) * 38, tz = mark.Z + MathF.Cos(a_) * 38, ty = map.Land(flyer.at.X, flyer.at.Z) + 44;
            if (leaves) { tx = flyer.at.X + flyer.vx * 3 + 40; tz = flyer.at.Z + flyer.vz * 3; ty += 60; }
            float wx = tx - flyer.at.X, wz = tz - flyer.at.Z, w = MathF.Sqrt(wx * wx + wz * wz), most = Math.Min(w * .8f, 74);
            if (w > .01f) { flyer.vx += (wx / w * most - flyer.vx) * Math.Min(1, 1.3f * dt); flyer.vz += (wz / w * most - flyer.vz) * Math.Min(1, 1.3f * dt); }
            flyer.at.X += flyer.vx * dt;
            flyer.at.Z += flyer.vz * dt;
            flyer.at.Y += (ty - flyer.at.Y) * Math.Min(1, .7f * dt);
            float face = flyer.vx * flyer.vx + flyer.vz * flyer.vz > 9 ? MathF.Atan2(flyer.vx, flyer.vz) : MathF.Atan2(dx, dz);
            flyer.way = Walker.Turn(flyer.way + Walker.Turn(face - flyer.way) * Math.Min(1, 1.6f * dt));
            if (leaves && (d > 420 || flyer.stays < -14)) { flyer.on = flyer.has = false; flyer.comes = 38; }
        }
    }
}
