using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>How the law stands to somebody: it leaves him alone, wants him to stop for a ticket, hunts him in sight, looks for him, has him.</summary>
    public enum Wanted : byte { Free, Halt, Chase, Search, Held }
    public enum Offence : byte { None, Speed, Camera, Light, Crash, Scare, Police, Fled }
    /// <summary>What has just happened, for the screen and the ear. The number that comes with it: coins, stars or km/h.</summary>
    public enum Word : byte { SlowDown, Camera, PullOver, Ticket, Called, Star, Hidden, Seen, Escaped, Busted, Block, Spikes, Spiked, Heli }

    /// <summary>
    /// What the law knows about one person: what he has done and who saw it, how badly he is wanted, where he was seen last, whether he gets away or is caught, and what that costs.
    /// Who drives carefully never hears of it. Nobody is blamed for what others do to him, and nobody gets stars for a first small thing: he is asked to stop and pays a ticket.
    /// The police cars themselves are in Patrol.cs. Plain C#, one Law for each person, so a server can hold many.
    /// </summary>
    public sealed class Law
    {
        /// <summary>The person in this moment. duty: he is an officer at work himself.</summary>
        public struct Now
        {
            public Vector3 place;
            public float vx, vz, way, half, wide;
            public bool walks, duty;
            public float Speed => MathF.Sqrt(vx * vx + vz * vz);
        }

        // By the number of stars: police cars, metres of the circle where they look for him, seconds out of sight until they give up, fine.
        public static readonly int[] Cars = { 0, 2, 3, 4, 5, 6 };
        public static readonly float[] Circle = { 0, 120, 170, 230, 300, 380 };
        public static readonly float[] Hide = { 0, 20, 26, 33, 40, 48 };
        public static readonly int[] Fines = { 0, 80, 180, 300, 450, 600 };
        /// <summary>Police see so far ahead, in a third of the circle; and so far all round.</summary>
        public const float Far = 110, Near = 26;
        /// <summary>Seconds to come to a stop when a siren is behind him, seconds until he is out of sight, seconds beside a police car until he is caught.</summary>
        public const float HaltTime = 9, LoseTime = 4, BustTime = 5, FootTime = 3;

        public readonly OpenMap map;
        public readonly LifeSave save;
        public Action<Word, int> Told;
        public Action<int> Paid;
        public Func<int> Coins;

        public Wanted state { get; private set; }
        public int stars { get; private set; }
        /// <summary>Stars with what is missing to the next one behind the point.</summary>
        public float heat { get; private set; }
        /// <summary>For what he is to stop, and the seconds that he still has for it.</summary>
        public Offence reason { get; private set; }
        public float halt { get; private set; }
        /// <summary>Where he was seen last; seconds since then; seconds of hiding that are left, 0 to 1 of all.</summary>
        public Vector3 last { get; private set; }
        /// <summary>Which way he went when he was seen last, metres a second.</summary>
        public Vector3 went { get; private set; }
        public float unseen { get; private set; }
        public float hidden { get; private set; }
        public float HideLeft => stars == 0 ? 0 : Math.Max(0, Hide[stars] * (1 - hidden));
        /// <summary>How nearly he is caught, 0 to 1.</summary>
        public float busted { get; private set; }
        /// <summary>Seconds that his tyres still suffer from a spike strip.</summary>
        public float spiked { get; private set; }
        /// <summary>How long this chase has lasted, and the nearest police car, metres.</summary>
        public float chased { get; private set; }
        public float nearest { get; private set; } = 999;
        /// <summary>Somebody of the police sees him in this moment.</summary>
        public bool sees { get; private set; }
        public int lastFine { get; private set; }
        /// <summary>After a ticket, an arrest or an escape nobody looks at small things for a while.</summary>
        public float quiet { get; private set; }

        float fast, standing, warned, limitIn, limit, crashes, crashAt, scares, scareAt, lightAt, time, hitAt = -9;
        int cameraWas = -1;
        float cameraAt = -99;
        Vector3 was, anchor;
        float stays;
        bool began;

        public Law(OpenMap map, LifeSave save) { this.map = map; this.save = save; last = default; }

        /// <summary>As if nothing had happened.</summary>
        public void Clear()
        {
            state = Wanted.Free;
            stars = 0;
            heat = halt = unseen = hidden = busted = spiked = chased = fast = standing = warned = crashes = scares = 0;
            reason = Offence.None;
            quiet = 6;
            nearest = 999;
            sees = began = false;
        }
        public bool Wants => state == Wanted.Chase || state == Wanted.Search;
        /// <summary>He cannot be carried away or hide in his garage now.</summary>
        public bool Holds => state != Wanted.Free;

        // --- What one may drive ------------------------------------------------------------------------------
        /// <summary>km/h that are allowed here: 60 where pavements are, 90 on other streets, 130 on the highway; 0: nobody minds.</summary>
        public static int Limit(OpenMap map, Vector3 p)
        {
            if (!map.Along(p.X, p.Z, p.Y, out _, out var s, .5f)) return 0;
            if (!s.Paved) return 0;
            return s.kind == RoadKind.Highway ? 130 : (s.flags & OpenMap.Pave) != 0 ? 60 : 90;
        }
        /// <summary>Is this place on the pavement beside a street?</summary>
        public static bool Pavement(OpenMap map, Vector3 p)
        {
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6];
            int k = map.Near(p.X, p.Z, s);
            bool on = false;
            for (int i = 0; i < k; i++)
            {
                if (!s[i].Paved) continue;
                if (s[i].away < s[i].half + .3f) return false;
                if ((s[i].flags & OpenMap.Pave) != 0 && s[i].away < s[i].half + OpenMap.Pavement) on = true;
            }
            return on;
        }

        // --- Who sees whom -------------------------------------------------------------------------------------
        static readonly OpenMap.Solid[] none = new OpenMap.Solid[0];
        readonly OpenMap.Solid[] near = new OpenMap.Solid[16];
        int look;
        readonly float[] seenAt = new float[16];
        /// <summary>Nothing high stands between two places: no house, no wall of the tunnel, no hill.</summary>
        public static bool Open(OpenMap map, Vector3 a, Vector3 b, OpenMap.Solid[] near)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, l = MathF.Sqrt(dx * dx + dz * dz);
            int n = (int)(l / 7);
            for (int i = 1; i < n; i++)
            {
                float t = i / (float)n, x = a.X + dx * t, z = a.Z + dz * t, y = a.Y + (b.Y - a.Y) * t + 1.3f;
                if ((i & 1) == 0 && map.Land(x, z) > y + .8f && map.Inside(x, z, y) <= 0) return false;
                int k = map.Around(x, z, 3.6f, near);
                for (int q = 0; q < k; q++)
                {
                    ref var o = ref near[q];
                    bool wall = !o.box && o.high - o.low > 5 && (o.ax != o.bx || o.az != o.bz);
                    if (!o.box && !wall || y > o.high || y < o.low || o.high - o.low < 3) continue;
                    if (o.Away(x, z, a.X, a.Z, out float d, out _, out _) && d < .3f) return false;
                }
            }
            return true;
        }
        /// <summary>Does this car see him? Ahead far, beside and behind only what is near, and nothing through houses.</summary>
        public bool Sees(Wheelman w, Vector3 p, OpenMap.Solid[] near)
        {
            float dx = p.X - w.place.X, dz = p.Z - w.place.Z, d = MathF.Sqrt(dx * dx + dz * dz), far = Wants ? Far * 1.25f : Far;
            if (d > far || Math.Abs(p.Y - w.place.Y) > 30) return false;
            bool ahead = dx * MathF.Sin(w.way) + dz * MathF.Cos(w.way) > d * .5f;
            if (d > Near && !ahead) return false;
            return d < 9 || Open(map, w.place, p, near);
        }

        // --- One step ------------------------------------------------------------------------------------------
        /// <summary>cars: the police cars that are out now; above: somebody in the air has him in his light.</summary>
        public void Step(in Now n, Wheelman[] cars, int count, bool above, float dt)
        {
            time += dt;
            quiet = Math.Max(0, quiet - dt);
            spiked = Math.Max(0, spiked - dt);
            if (state == Wanted.Held) return;
            if (save.calm) { if (state != Wanted.Free || stars > 0) Clear(); return; }
            float v = n.Speed;
            Eyes(n, cars, count, above);
            switch (state)
            {
                case Wanted.Free: Small(n, v, dt); break;
                case Wanted.Halt: Stopping(v, n.walks, dt); break;
                default: Hunted(n, v, dt); break;
            }
            was = n.place;
            began = true;
        }

        // One car looks in each step, one after the other. What one of them has seen counts for half a second.
        void Eyes(in Now n, Wheelman[] cars, int count, bool above)
        {
            nearest = 999;
            for (int i = 0; i < count; i++)
            {
                if (!cars[i].on) continue;
                float dx = cars[i].place.X - n.place.X, dz = cars[i].place.Z - n.place.Z;
                if (Math.Abs(cars[i].place.Y - n.place.Y) < 6) nearest = Math.Min(nearest, MathF.Sqrt(dx * dx + dz * dz));
            }
            if (count > 0)
            {
                look = (look + 1) % count;
                seenAt[look] = cars[look].on && Sees(cars[look], n.place, near) ? time : -9;
            }
            sees = above;
            for (int i = 0; i < count; i++) if (cars[i].on && time - seenAt[i] < .5f) sees = true;
            if (sees) { unseen = 0; last = n.place; went = new Vector3(n.vx, 0, n.vz); }
        }

        // Nobody wants him yet: small things, and somebody has to see them.
        void Small(in Now n, float v, float dt)
        {
            warned = Math.Max(0, warned - dt);
            if (n.walks || n.duty) { fast = 0; return; }
            if ((limitIn -= dt) <= 0) { limitIn = .15f; limit = Limit(map, n.place); }
            Cameras(n, v);
            float over = limit > 0 ? v * 3.6f - limit : 0;
            if (!sees || quiet > 0 || over < 22) { fast = Math.Max(0, fast - dt * (over < 10 ? 2 : .3f)); return; }
            fast += dt;
            // First a flash of the lamps. Who goes slower then hears nothing more.
            if (fast > .5f && warned <= 0) { warned = 12; Told?.Invoke(Word.SlowDown, (int)limit); }
            if (fast > (over > 60 ? 1.6f : 2.6f)) Stop(Offence.Speed, (int)over);
        }
        // The speed traps of the map are cameras too: who is far too fast gets a letter.
        void Cameras(in Now n, float v)
        {
            if (!began || quiet > 0) return;
            for (int i = 0; i < map.traps.Count; i++)
            {
                var t = map.traps[i];
                float hx = MathF.Sin(t.way), hz = MathF.Cos(t.way), a = (was.X - t.x) * hx + (was.Z - t.z) * hz, b = (n.place.X - t.x) * hx + (n.place.Z - t.z) * hz;
                if (a * b > 0 || a == b || Math.Abs(b) > 12 || Math.Abs((n.place.X - t.x) * hz - (n.place.Z - t.z) * hx) > t.wide * .5f + .8f) continue;
                int may = Limit(map, n.place), over = (int)(v * 3.6f) - may;
                if (may == 0 || over <= 30 || cameraWas == i && time - cameraAt < 120) return;
                cameraWas = i;
                cameraAt = time;
                lastFine = Pay(Math.Min(150, 60 + (over - 30) / 2));
                Told?.Invoke(Word.Camera, lastFine);
                return;
            }
        }

        int over_;
        void Stop(Offence why, int over = 0)
        {
            if (state != Wanted.Free) return;
            state = Wanted.Halt;
            reason = why;
            over_ = over;
            halt = HaltTime;
            standing = fast = 0;
            Told?.Invoke(Word.PullOver, (int)HaltTime);
        }
        // He is asked to stop. Standing still with the police behind him he gets his ticket; who drives on is wanted.
        void Stopping(float v, bool walks, float dt)
        {
            if (v < 1.6f || walks) { standing += dt; if (standing > (nearest < 24 ? 1.6f : 5)) Ticket(); return; }
            standing = 0;
            // Who brakes has time, who speeds up has not.
            halt -= dt * (v < 7 ? .5f : v > 30 ? 1.3f : 1);
            if (halt <= 0) { reason = Offence.Fled; More(1); }
        }
        void Ticket()
        {
            int due = reason == Offence.Speed ? Math.Min(180, 60 + over_) : reason == Offence.Light ? 80 : reason == Offence.Crash ? 130 : reason == Offence.Scare ? 110 : 100;
            lastFine = Pay(due);
            Told?.Invoke(Word.Ticket, lastFine);
            Free_(14);
        }
        void Free_(float quietFor)
        {
            state = Wanted.Free;
            stars = 0;
            heat = halt = hidden = busted = unseen = chased = fast = crashes = scares = 0;
            quiet = quietFor;
        }

        // He is wanted: out of sight the time runs for him, beside a police car against him.
        void Hunted(in Now n, float v, float dt)
        {
            chased += dt;
            if (sees)
            {
                if (state == Wanted.Search) { state = Wanted.Chase; Told?.Invoke(Word.Seen, stars); }
                hidden = Math.Max(0, hidden - dt / 2);
                // The longer it takes the more of them come, but the last two stars one has to earn.
                float grow = stars < 3 ? 1 / 65f : stars < 4 ? 1 / 110f : 0;
                if (grow > 0) Add(grow * dt);
            }
            else
            {
                unseen += dt;
                if (state == Wanted.Chase && unseen > LoseTime) { state = Wanted.Search; hidden = 0; Told?.Invoke(Word.Hidden, (int)Hide[stars]); }
                if (state == Wanted.Search)
                {
                    float dx = n.place.X - last.X, dz = n.place.Z - last.Z;
                    bool outside = dx * dx + dz * dz > Circle[stars] * Circle[stars];
                    hidden += dt * (outside ? 1.2f : .8f) / Hide[stars];
                    if (hidden >= 1) { Away(); return; }
                }
            }
            // Who goes to and fro in a box of police cars gets nowhere, however fast his wheels turn.
            float ax = n.place.X - anchor.X, az = n.place.Z - anchor.Z;
            stays += dt;
            if (ax * ax + az * az > 7.5f * 7.5f) { anchor = n.place; stays = 0; }
            if (n.walks) busted += nearest < 8 ? dt / FootTime : -dt / 2;
            else if ((v < 2.3f || stays > 3 && v < 6) && nearest < 10) busted += dt / BustTime;
            else busted -= v > 4.2f || nearest > 15 ? dt / 1.6f : dt / 5;
            busted = Math.Max(0, busted);
            if (busted >= 1) Caught();
        }
        void Away()
        {
            int had = stars;
            save.escapes++;
            int bonus = 12 * had;
            Paid?.Invoke(bonus);
            Told?.Invoke(Word.Escaped, bonus);
            Free_(15);
        }
        void Caught()
        {
            busted = 1;
            state = Wanted.Held;
            save.arrests++;
            lastFine = Pay(Fines[stars]);
            Told?.Invoke(Word.Busted, lastFine);
        }
        /// <summary>He stands before the police station again: everything is settled.</summary>
        public void Release() { Free_(20); spiked = 0; began = false; }

        // --- What he does to others -------------------------------------------------------------------------------
        void Add(float much)
        {
            heat = Math.Min(5.99f, heat + much);
            if ((int)heat > stars) More((int)heat);
        }
        /// <summary>At least so many stars from now on.</summary>
        public void More(int least)
        {
            if (state == Wanted.Held || save.calm) return;
            least = Math.Clamp(least, 1, 5);
            if (state == Wanted.Free || state == Wanted.Halt) { state = Wanted.Chase; chased = busted = hidden = 0; unseen = 0; }
            if (least <= stars) return;
            stars = least;
            heat = Math.Max(heat, least);
            Told?.Invoke(Word.Star, stars);
        }

        /// <summary>
        /// His car and another one have met. mine, his: how both drove just before it; to: the way from him to the other. Only who drove into the other has done something.
        /// </summary>
        public void Crash(Vector3 to, float mineX, float mineZ, float hisX, float hisZ, bool police, bool duty = false)
        {
            if (state == Wanted.Held || save.calm) return;
            float l = MathF.Sqrt(to.X * to.X + to.Z * to.Z);
            if (l < .01f) return;
            float mine = (mineX * to.X + mineZ * to.Z) / l, his = -(hisX * to.X + hisZ * to.Z) / l, hard = mine + his;
            // Who was hit, or was hardly faster than the other, is not to blame.
            if (mine < 3.5f || mine < his + 1.5f || hard < 4.5f) return;
            if (time - hitAt < 1.2f) return;
            hitAt = time;
            if (police)
            {
                if (Wants) Add(hard > 12 ? .4f : .22f);
                else if (hard > 9) { reason = Offence.Police; More(1); }
                else if (state == Wanted.Free && !duty) Stop(Offence.Police);
                return;
            }
            if (Wants) { Add(hard > 12 ? .2f : .1f); return; }
            if (hard < 8) return;
            crashes = time - crashAt < 90 ? crashes + 1 : 1;
            crashAt = time;
            if (state != Wanted.Free) return;
            if (duty) { if (crashes >= 4) { crashes = 0; reason = Offence.Crash; More(1); } return; }
            if (quiet > 0) return;
            if (sees) Stop(Offence.Crash);
            else if (crashes >= 3) { crashes = 0; reason = Offence.Crash; Told?.Invoke(Word.Called, 1); last = was; More(1); }
        }
        /// <summary>People had to jump out of his way, and he was on the pavement.</summary>
        public void Scared(bool duty = false)
        {
            if (state == Wanted.Held || save.calm || duty || time - scareAt < 1) return;
            scares = time - scareAt < 75 ? scares + 1 : 1;
            scareAt = time;
            if (Wants) { Add(.12f); return; }
            if (state != Wanted.Free || quiet > 0) return;
            if (sees) Stop(Offence.Scare);
            else if (scares >= 4) { scares = 0; reason = Offence.Scare; Told?.Invoke(Word.Called, 1); last = was; More(1); }
        }
        /// <summary>He has driven over a crossing at red. Only counts when a police car sees it.</summary>
        public void RedLight(bool duty = false)
        {
            if (state != Wanted.Free || save.calm || duty || quiet > 0 || !sees || time - lightAt < 20) return;
            lightAt = time;
            Stop(Offence.Light);
        }
        /// <summary>He is over a spike strip.</summary>
        public void Spike() { if (spiked <= 0) Told?.Invoke(Word.Spiked, 20); spiked = 20; }
        public void Say(Word what, int number = 0) => Told?.Invoke(what, number);

        // --- Money ---------------------------------------------------------------------------------------------------
        /// <summary>What a fine costs somebody with so many coins: never more than a tenth of them, but sixty at least.</summary>
        public static int Fine(int due, int coins) => Math.Max(5, Math.Min(due, Math.Max(60, coins / 10)) / 5 * 5);
        // What he cannot pay now waits until he earns something.
        int Pay(int due)
        {
            int coins = Coins?.Invoke() ?? 0, fine = Fine(due, coins), now = Math.Min(fine, coins);
            save.debt = Math.Min(2000, save.debt + fine - now);
            if (now > 0) Paid?.Invoke(-now);
            return fine;
        }
        /// <summary>What of this pay goes to an old fine: at most three tenths of it.</summary>
        public static int Owes(LifeSave save, int pay)
        {
            if (pay <= 0 || save.debt <= 0) return 0;
            int part = Math.Min(save.debt, pay * 3 / 10);
            save.debt -= part;
            return part;
        }
    }
}
