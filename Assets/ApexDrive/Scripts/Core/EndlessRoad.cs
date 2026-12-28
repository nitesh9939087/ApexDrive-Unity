using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What lies beside the endless road. One tunnel leads from each of them into the next.</summary>
    public enum Country { Coast, Fields, Forest, Desert, City }

    /// <summary>
    /// The line of a road that never ends. It is laid ahead of the car, two metres for each row, into a circuit that is a ring
    /// (see Circuit.Put): the row 1600 lies where the row 0 lay. So cars, camera and traffic drive on it as on any other circuit.
    /// The road wanders along a wide circle round the middle of the world, so that no place is ever far from it.
    /// Only plain C#: the tests run it without Unity.
    /// </summary>
    public sealed class EndlessRoad
    {
        public const int Rows = 1600; public const float Step = 2, Lap = Rows * Step, Half = 7.1f;
        /// <summary>Half of a tunnel in rows: the light of the tunnel in Apex.hlsl knows only tunnels of 300 metres.</summary>
        public const int Den = 75;
        /// <summary>The ride begins at this row: there is road behind it too.</summary>
        public const int First = 230;
        const float Circle = 1350, Fast = 98;

        public readonly Circuit ring = new Circuit(Rows); public readonly int seed;
        /// <summary>So many rows are laid. Those before made - Rows are gone.</summary>
        public int made;

        // The same rows for those who build the land: middle of the road, its way, and what is there.
        public readonly float[] x = new float[Rows], y = new float[Rows], z = new float[Rows], hx = new float[Rows], hz = new float[Rows], bank = new float[Rows], bend = new float[Rows], left = new float[Rows], right = new float[Rows];
        /// <summary>Metres from the middle of the nearest tunnel, minus before it.</summary>
        public readonly float[] den = new float[Rows];
        public readonly byte[] country = new byte[Rows];
        /// <summary>1: the sea lies on the right of a coast, -1 on the left.</summary>
        public readonly sbyte[] shore = new sbyte[Rows];
        /// <summary>Number of the stretch between two tunnels.</summary>
        public readonly int[] leg = new int[Rows];
        readonly float[] speed = new float[Rows], brake = new float[Rows];

        /// <summary>One stretch between the middles of two tunnels, in rows.</summary>
        public struct Leg { public int number, from, to; public Country country; public sbyte shore; }
        public readonly List<Leg> legs = new List<Leg>();

        Dice dice; Vector3 at; float way, slope, sag, k; readonly int turn;              // where the line has come to; turn: which way round the world
        float level; int levelTo;                                                         // the height that it looks for, and until which row
        int segFrom, segTo; float segBend, segEase;                                       // the bend that is laid now
        int lastBend; readonly List<Country> bag = new List<Country>();

        /// <summary>Small and quick, and the same on every phone.</summary>
        public struct Dice
        {
            uint z; public Dice(int seed) { z = (uint)seed * 2654435761u ^ 0x9E3779B9u; if (z == 0) z = 1; for (int i = 0; i < 4; i++) Next(); }
            public float Next() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return (z >> 8) / 16777216f; }
            public float In(float a, float b) => a + (b - a) * Next();
            public int Of(int n) => Math.Min(n - 1, (int)(Next() * n));
        }

        public EndlessRoad(int seed, Country? first = null)
        {
            this.seed = seed; dice = new Dice(seed); turn = dice.Next() < .5f ? -1 : 1; at = new Vector3(Circle, 6, 0); way = turn > 0 ? MathF.PI : 0;
            NewLeg(first ?? Country.Coast); segFrom = 0; segTo = 110; segBend = 0; segEase = 1; level = 6; levelTo = 150;
        }

        public Leg LegAt(int row) { foreach (var l in legs) if (row >= l.from && row < l.to) return l; return legs[legs.Count - 1]; }

        void NewLeg(Country? c = null)
        {
            var last = legs.Count > 0 ? legs[legs.Count - 1] : new Leg { number = -1, to = 0 };
            if (bag.Count == 0) { bag.AddRange((Country[])Enum.GetValues(typeof(Country))); for (int i = bag.Count - 1; i > 0; i--) { int j = dice.Of(i + 1); var q = bag[i]; bag[i] = bag[j]; bag[j] = q; } if (legs.Count > 0 && bag[bag.Count - 1] == last.country) { bag.Insert(0, last.country); bag.RemoveAt(bag.Count - 1); } }
            Country now = c ?? bag[bag.Count - 1]; bag.Remove(now);
            int long_ = (int)dice.In(1250, 1750); int to = last.to + long_; to += (to & 1) == 0 ? 1 : 0;             // the ends of a tunnel are even rows
            legs.Add(new Leg { number = last.number + 1, from = last.to, to = to, country = now, shore = (sbyte)(dice.Next() < .5f ? -1 : 1) }); if (legs.Count > 6) legs.RemoveAt(0);
        }

        /// <summary>Lays rows until so many are there.</summary>
        public void Lay(int until)
        {
            int from = made; if (until <= made) return; while (made < until) Row();
            // How fast a car goes here: what the bend allows, and what the brakes allow before it.
            for (int r = made - 1; r >= Math.Max(0, made - Rows + 1); r--)
            {
                int i = r % Rows; float v = r < from ? speed[i] : Bent(bend[i]); if (r < made - 1) { int j = (r + 1) % Rows; float n = speed[j], a = 1.62f * (9.81f + 3.55f * n * n / 800), side = n * n * Math.Abs(bend[j]); a = MathF.Sqrt(Math.Max(a * a - side * side, 1)) * .82f + .92f * n * n / 800; v = Math.Min(v, MathF.Sqrt(n * n + 2 * a * Step)); }
                if (r < from && v > speed[i] - .01f && r < from - 2) break; speed[i] = v;
            }
            for (int r = Math.Max(1, Math.Max(from - 300, made - Rows + 2)); r < made; r++) { int i = r % Rows, j = Math.Min(r + 2, made - 1) % Rows; float slow = (speed[i] * speed[i] - speed[j] * speed[j]) / (4 * Step); brake[i] = Math.Clamp(slow / 34, 0, 1); ring.Pace(r, speed[i], brake[i]); }
            if (from == 0) ring.Pace(0, speed[0], 0); ring.Age++;
        }

        static float Bent(float bend) { float v = Fast, k = Math.Max(Math.Abs(bend), 1e-5f); for (int i = 0; i < 12; i++) v = .5f * v + .5f * Math.Min(Fast, MathF.Sqrt(1.62f * (9.81f + 3.55f * v * v / 800) / k)); return v; }

        static float Smooth(float a, float b, float t) { t = Math.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

        void Row()
        {
            var l = legs[legs.Count - 1]; if (made + 700 > l.to) { NewLeg(); } l = LegAt(made); float mid = Mid(made);
            if (made >= segTo) Bend(l, mid);
            // The bend grows and goes again softly, like the wheel in the hands of a driver.
            float into = made - segFrom, rest = segTo - made, want = segBend * Smooth(0, segEase, into) * Smooth(0, segEase, rest); k = want;
            // Up and down: looks for a height, slowly enough that no car takes off.
            if (made >= levelTo) Level(l, mid);
            float steep = Steep(l.country), wish = Math.Clamp((level - at.Y) / 170, -steep, steep), turnUp = Math.Clamp((wish - slope) / 60, -1 / 3400f, 1 / 2700f); sag += (turnUp - sag) * .06f; slope += sag * Step;
            int i = made % Rows; var h = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)); float lean = Math.Clamp(k * 14, -.055f, .055f);
            x[i] = at.X; y[i] = at.Y; z[i] = at.Z; hx[i] = h.X; hz[i] = h.Z; bank[i] = lean; bend[i] = k; den[i] = mid; country[i] = (byte)l.country; shore[i] = l.shore; leg[i] = l.number;
            Walls(l, mid, out float a, out float b, out float softA, out float softB); left[i] = a; right[i] = b;
            ring.Put(made, at, h, lean, a, b, -3.55f, k, Math.Abs(mid) < 150 ? 3 : 6, softA, softB); ring.Pace(made, Fast, 0);
            float turned = way + k * Step * .5f; at += new Vector3(MathF.Sin(turned), 0, MathF.Cos(turned)) * Step + new Vector3(0, slope * Step, 0); way += k * Step; made++;
        }

        /// <summary>Metres from the middle of the nearest tunnel.</summary>
        float Mid(int row) { float best = 9999; foreach (var l in legs) { float d = (row - l.to) * Step; if (Math.Abs(d) < Math.Abs(best)) best = d; } return best; }

        static float Steep(Country c) => c == Country.Forest ? .062f : c == Country.Desert ? .042f : c == Country.Fields ? .038f : .026f;

        void Level(Leg l, float mid)
        {
            switch (l.country)
            {
                case Country.Coast: level = dice.In(3.2f, 9); break; case Country.City: level = dice.In(6, 12); break; case Country.Fields: level = dice.In(7, 26); break;
                case Country.Forest: level = dice.In(18, 74); break; default: level = dice.In(9, 40); break;
            }
            levelTo = made + (int)dice.In(130, 300);
            // Through a tunnel it goes nearly level, and out of it into the height of what comes next.
            int into = l.to - made; if (into < 420) { level = Math.Clamp(at.Y, 6, 40); levelTo = l.to + 60; }
        }

        /// <summary>How far the walls stand from the middle, and what lies before them: 0 tarmac, 1 grass, 2 gravel.</summary>
        static void Walls(Leg l, float mid, out float a, out float b, out float softA, out float softB)
        {
            float far = Math.Abs(mid), open = Smooth(150, 230, far), wide = l.country == Country.City ? 9.2f : l.country == Country.Forest ? 9.8f : l.country == Country.Coast ? 9.9f : 11.4f;
            a = b = 8.9f + (wide - 8.9f) * open; float soft = far < 151 || l.country == Country.City ? 0 : l.country == Country.Desert ? 2 : 1; softA = softB = soft;
            if (l.country == Country.Coast) { if (l.shore < 0) softA = 0; else softB = 0; }                       // along the sea a pavement
        }

        // --- The next bend: some are thought of, and the one that leads best along the circle is laid.
        void Bend(Leg l, float mid)
        {
            segFrom = made; float toDen = (l.to - made) * Step; bool bent = segBend != 0; Country c = l.country;
            float r0 = c == Country.Forest ? 190 : c == Country.Coast ? 300 : c == Country.City ? 420 : c == Country.Fields ? 380 : 520, r1 = c == Country.Forest ? 520 : c == Country.Coast ? 850 : c == Country.City ? 1100 : c == Country.Fields ? 1300 : 1900;
            // Before, in and behind a tunnel the road is nearly straight.
            if (toDen < 420 || mid > 0 && mid < 210) { Lead(out float off, out float out_); float want = Math.Clamp(turn / Circle + (-off * .9f - out_ / 700) / 700, -1 / 700f, 1 / 700f); segTo = made + 60; if (toDen < 420) segTo = Math.Min(l.to + 105, made + 90); segEase = 22; segBend = want; lastBend = 0; return; }
            float best = 1e9f; float bestK = 0; int bestN = 100;
            for (int i = 0; i < 9; i++)
            {
                bool straight = bent && c != Country.Forest ? i < 4 : i < 2; float q, metres;
                if (straight) { q = 0; metres = dice.In(c == Country.Forest ? 50 : 110, c == Country.Desert ? 520 : c == Country.Forest ? 160 : 330); }
                else { float r = r0 * MathF.Pow(r1 / r0, dice.Next()); float angle = dice.In(16, c == Country.Forest ? 74 : 50) / 57.3f; metres = Math.Clamp(angle * r * 1.25f, 90, 620); q = (dice.Next() < .5f ? -1 : 1) / r; }
                int n = (int)(metres / Step); if (toDen < 420 + n * Step) { n = Math.Max(30, (int)((toDen - 400) / Step)); }
                float cost = After(q, n) + dice.Next() * .9f + (Math.Sign(q) == lastBend && q != 0 ? .22f : 0); if (cost < best) { best = cost; bestK = q; bestN = n; }
            }
            segBend = bestK; segTo = made + bestN; segEase = Math.Min(bestN * .42f, bestK == 0 ? 1 : Math.Clamp(Math.Abs(bestK) * 9000, 14, 40)); if (bestK != 0) lastBend = Math.Sign(bestK);
        }

        /// <summary>off: how far the way turns away from the circle, + to the right; out_: metres beside it, minus where a turn to the right leads back.</summary>
        void Lead(out float off, out float out_) => Lead(at, way, out off, out out_);
        void Lead(Vector3 p, float w, out float off, out float out_)
        {
            float far = MathF.Sqrt(p.X * p.X + p.Z * p.Z), along = MathF.Atan2(p.X, p.Z) + turn * MathF.PI * .5f; off = Turned(w - along); out_ = -(far - Circle) * turn;
        }
        float After(float q, int n)
        {
            var p = at; float w = way, worst = 0; for (int i = 0; i < n; i += 5) { float f = i < n * .3f ? i / (n * .3f) : i > n * .7f ? (n - i) / (n * .3f) : 1; w += q * f * 10; p += new Vector3(MathF.Sin(w), 0, MathF.Cos(w)) * 10; if (i % 25 == 0) { Lead(p, w, out float o, out _); worst = Math.Max(worst, Math.Abs(o)); } }
            Lead(p, w, out float off, out float out_); float miss = off + Math.Clamp(out_ / 420, -.7f, .7f); float soon = out_ + MathF.Sin(off) * 520, lost = Math.Max(0, Math.Abs(soon) - 210) / 130; return miss * miss * .9f + (worst > 1.05f ? (worst - 1.05f) * 40 : 0) + lost * lost;
        }
        static float Turned(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }
    }
}
