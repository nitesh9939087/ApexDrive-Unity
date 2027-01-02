using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace ApexDrive
{
    public enum Surface { Road, Kerb, Paint, Gutter, Grass, Gravel, Dirt, Mud, Sand, Rock }

    /// <summary>
    /// The circuit as numbers (World/circuit.bytes, made by Tools/road.py): its middle line, height, lean,
    /// walls, kerbs and the ideal line with its speeds, one entry every two metres.
    /// A place on it is (s, x): metres since the start line and metres to the right of the middle.
    /// </summary>
    public sealed class Circuit
    {
        public struct Corner { public float at, degrees, radius; public string name; }

        const int X = 0, Z = 1, UP = 2, HX = 3, HZ = 4, BANK = 5, WALL_L = 6, WALL_R = 7, LINE = 8, SPEED = 9, BEND = 10, KERB_L = 11, KERB_R = 12, ZONE = 13, BRAKE = 14, SOFT_L = 15, SOFT_R = 16;   // the last two only where there is grass

        public const float KerbFrom = 7.24f, KerbTo = 8.1f, KerbHigh = .075f;

        readonly float[] v; readonly int rows, cols; readonly float step; readonly bool ring;
        public readonly float Length;
        public readonly List<Corner> Corners = new List<Corner>();

        public Circuit(byte[] file)
        {
            if (Encoding.ASCII.GetString(file, 0, 4) != "CIR1") throw new ArgumentException("not a circuit");
            rows = BitConverter.ToInt32(file, 4); cols = BitConverter.ToInt32(file, 8); step = BitConverter.ToSingle(file, 12); int names = BitConverter.ToInt32(file, 16);
            v = new float[rows * cols]; Buffer.BlockCopy(file, 20, v, 0, v.Length * 4); Length = rows * step;
            foreach (var b in Before) if (b.rows == rows) Pile(b.right, b.from / 2, b.to / 2, b.deep);
            foreach (var line in Encoding.UTF8.GetString(file, 20 + v.Length * 4, names).Split('\n'))
            {
                var p = line.Split(','); if (p.Length < 4) continue; var c = System.Globalization.CultureInfo.InvariantCulture;
                Corners.Add(new Corner { at = float.Parse(p[0], c), degrees = float.Parse(p[1], c), radius = float.Parse(p[2], c), name = p[3] });
            }
        }

        // What stands in front of the line of the wall: piles of tyres, rails that stand out. A car ends there and not at the wall behind it.
        // By the number of rows, because the file itself is what a game and its server compare. From, to: metres of the lap; deep: metres, 0 for the tyres of the valley, which are the deeper the wider the road is.
        static readonly (int rows, bool right, int from, int to, float deep)[] Before =
        {
            (1680, false, 1072, 1136, 0), (1680, false, 1904, 2040, 0), (1680, false, 2904, 2960, 0), (1680, false, 3048, 3144, 0), (1680, false, 3240, 3304, 0), (1680, true, 2376, 2456, 0), (1680, true, 2544, 2648, 0), (1680, true, 2848, 2888, 0),
            (2400, false, 2054, 2192, .13f), (2400, true, 3046, 3136, .13f), (2400, true, 4400, 4486, .13f), (2400, true, 1088, 1232, .14f), (2400, true, 2520, 2584, .14f), (2400, false, 3486, 3632, .15f),
            (2400, false, 1922, 1956, .2f), (2400, true, 1442, 1476, .2f), (2400, true, 1788, 1820, .2f), (2400, true, 3770, 3812, .2f), (2400, true, 4488, 4520, .2f),
        };
        void Pile(bool right, int from, int to, float deep)
        {
            // It begins and ends over three rows, so that nobody runs into its end.
            for (int r = from - 3; r <= to + 3; r++) { ref float w = ref v[(r + rows) % rows * cols + (right ? WALL_R : WALL_L)]; w -= Math.Max(deep > 0 ? deep : .142f * w - .93f, 0) * Math.Clamp(Math.Min(r - from, to - r) / 4f + 1, 0, 1); }
        }

        /// <summary>The open world, where nobody drives along anything: s counts metres from south to north, x metres to the east. eye: about how high whoever asked last is, for bridges and the tunnel.</summary>
        public Circuit(OpenMap map) { open = map; rows = 4; cols = SOFT_R + 1; step = 512; v = new float[rows * cols]; Length = OpenMap.Half * 2; }
        public readonly OpenMap open; public float eye = float.MaxValue; public readonly Posts posts = new Posts();   // posts: thin ones that somebody has knocked over

        /// <summary>An empty ring for the endless road: its rows are written again and again ahead of the car, see EndlessRoad.cs.</summary>
        public Circuit(int rows) { this.rows = rows; cols = SOFT_R + 1; step = 2; v = new float[rows * cols]; Length = rows * step; ring = true; }

        public void Put(int row, Vector3 at, Vector3 heading, float bank, float left, float right, float line, float bend, int zone, float softLeft, float softRight)
        {
            int i = row % rows * cols; v[i + X] = at.X; v[i + UP] = at.Y; v[i + Z] = at.Z; v[i + HX] = heading.X; v[i + HZ] = heading.Z; v[i + BANK] = bank; v[i + WALL_L] = left; v[i + WALL_R] = right; v[i + LINE] = line; v[i + BEND] = bend; v[i + ZONE] = zone; v[i + SOFT_L] = softLeft; v[i + SOFT_R] = softRight; v[i + KERB_L] = v[i + KERB_R] = 0;
        }
        /// <summary>Grows whenever rows were written: what was worked out from the old ones has to be worked out again.</summary>
        public int Age;
        /// <summary>The speed of the ideal line comes after the rows: it needs the road that follows.</summary>
        public void Pace(int row, float speed, float brake) { int i = row % rows * cols; v[i + SPEED] = speed; v[i + BRAKE] = brake; }
        // Bumps and waves go by the metres of the lap, which jump where a ring begins again: there the road is smooth.
        float Calm(float s) { if (!ring) return 1; s = Wrap(s); return Math.Clamp(Math.Min(s, Length - s) / 25, 0, 1); }

        public float Wrap(float s) { if (open != null) return Math.Clamp(s, 0, Length); s %= Length; return s < 0 ? s + Length : s; }

        /// <summary>From a to b along the lap, the short way: -half a lap to half a lap.</summary>
        public float Ahead(float a, float b) { if (open != null) return b - a; float d = Wrap(b - a); return d > Length * .5f ? d - Length : d; }

        float At(int col, float s)
        {
            s = Wrap(s) / step; int i = (int)s; float f = s - i; i = i >= rows ? 0 : i; int j = i + 1 >= rows ? 0 : i + 1;
            return v[i * cols + col] * (1 - f) + v[j * cols + col] * f;
        }

        // Through four entries without a corner in between, for what the springs feel.
        float Soft(int col, float s, out float slope)
        {
            s = Wrap(s) / step; int i = (int)s; float f = s - i; i = i >= rows ? 0 : i;
            float a = v[(i + rows - 1) % rows * cols + col], b = v[i * cols + col], c = v[(i + 1) % rows * cols + col], d = v[(i + 2) % rows * cols + col];
            float k0 = c - a, k1 = 2 * a - 5 * b + 4 * c - d, k2 = -a + 3 * b - 3 * c + d;
            slope = .5f * (k0 + f * (2 * k1 + f * 3 * k2)) / step;
            return b + .5f * f * (k0 + f * (k1 + f * k2));
        }

        public Vector3 Heading(float s) { if (open != null) return Vector3.UnitZ; var h = new Vector3(At(HX, s), 0, At(HZ, s)); return Vector3.Normalize(h); }

        public Vector3 Point(float s, float x)
        {
            if (open != null) return new Vector3(x, open.Height(x, s - OpenMap.Half, eye), s - OpenMap.Half);
            float cx = Soft(X, s, out _), cz = Soft(Z, s, out _); var h = Heading(s);
            return new Vector3(cx + h.Z * x, Height(s, x), cz - h.X * x);
        }

        public float WallLeft(float s) => open != null ? 1e5f : At(WALL_L, s);
        public float WallRight(float s) => open != null ? 1e5f : At(WALL_R, s);
        public float Line(float s) => At(LINE, s);
        /// <summary>What lies between kerb and wall: 0 tarmac, 1 grass, 2 gravel.</summary>
        public int Beside(float s, bool right) { if (cols <= SOFT_L) return 0; int i = (int)(Wrap(s) / step); return (int)v[(i >= rows ? 0 : i) * cols + (right ? SOFT_R : SOFT_L)]; }
        /// <summary>How far a driver wants to go to this side: to the wall, or a little over the kerb where grass begins.</summary>
        public float Edge(float s, bool right) { float wall = right ? WallRight(s) : WallLeft(s); return Beside(s, right) > 0 ? Math.Min(wall, KerbTo + 1) : wall; }
        public float LineSpeed(float s) => open != null ? 95 : At(SPEED, s);
        public float LineBend(float s) => At(BEND, s);
        public float Kerb(float s, bool right) => At(right ? KERB_R : KERB_L, s);
        public float BrakeZone(float s) => At(BRAKE, s);
        public int Zone(float s) { int i = (int)(Wrap(s) / step); return (int)v[(i >= rows ? 0 : i) * cols + ZONE]; }
        public bool InTunnel(float s) => Zone(s) == 3;

        /// <summary>How hard the middle of the road bends, 1/metres, + to the right.</summary>
        public float Bend(float s) { var a = Heading(s - 3); var b = Heading(s + 3); return (a.Z * b.X - a.X * b.Z) / 6f; }

        /// <summary>Finds the place of a point. s is where it was a moment ago; far jumps need Search.</summary>
        public void Locate(Vector3 p, ref float s, out float x)
        {
            x = 0; if (open != null) { s = p.Z + OpenMap.Half; x = p.X; eye = p.Y + .6f; return; }
            for (int k = 0; k < 4; k++)
            {
                float cx = Soft(X, s, out _), cz = Soft(Z, s, out _); var h = Heading(s); float dx = p.X - cx, dz = p.Z - cz;
                float along = dx * h.X + dz * h.Z; x = dx * h.Z - dz * h.X;
                float way = Math.Clamp(along / Math.Max(.25f, 1 - Bend(s) * x), -40f, 40f);
                s = Wrap(s + way); if (Math.Abs(way) < .002f) break;
            }
        }

        public float Search(Vector3 p)
        {
            if (open != null) return p.Z + OpenMap.Half;
            int best = 0; float least = float.MaxValue;
            for (int i = 0; i < rows; i++) { float dx = p.X - v[i * cols + X], dz = p.Z - v[i * cols + Z], d = dx * dx + dz * dz; if (d < least) { least = d; best = i; } }
            return best * step;
        }

        public float Height(float s, float x)
        {
            if (open != null) return open.Height(x, s - OpenMap.Half, eye);
            float y = Soft(UP, s, out _) - At(BANK, s) * Math.Clamp(x, -11, 11);
            return y + KerbLift(s, x);
        }

        float KerbLift(float s, float x)
        {
            float ax = Math.Abs(x); if (ax < KerbFrom) return 0;
            float k = Kerb(s, x > 0); if (k <= 0) return 0;
            // Up over a hand's breadth, a flat back with ribs, down again.
            float up = ax < 7.95f ? (ax - KerbFrom) / .71f * KerbHigh : Math.Max(0, 1 - (ax - 7.95f) / .15f) * KerbHigh;
            return k * (up + .006f * MathF.Sin(s * 12.566f) * MathF.Min(1, (ax - KerbFrom) * 4));
        }

        public Surface On(float s, float x)
        {
            if (open != null) return open.On(x, s - OpenMap.Half, eye);
            float ax = Math.Abs(x); float wall = x > 0 ? WallRight(s) : WallLeft(s);
            if (ax > KerbFrom && ax < KerbTo && Kerb(s, x > 0) > .3f) return Surface.Kerb;
            if (ax > KerbTo && wall > KerbTo + .4f) { int soft = Beside(s, x > 0); return soft == 0 ? Surface.Paint : soft > 1 && ax > KerbTo + 2.5f ? Surface.Gravel : Surface.Grass; }
            return ax > wall - .3f ? Surface.Gutter : Surface.Road;
        }

        /// <summary>How much of the small bumps is there.</summary>
        public float Rough = .5f;
        /// <summary>No road is even: long, low waves that nobody sees, and that a car on soft springs rides over. Some stretches have more of them, the last metres before a bend most, where everybody brakes. Metres.</summary>
        float Waves(float s, float x)
        {
            if (Wavy <= 0) return 0; float much = .55f + .3f * MathF.Sin(s * .0131f + 1) + .35f * Math.Clamp(At(BRAKE, s), 0, 1);
            return Wavy * Calm(s) * much * (.010f * MathF.Sin(s * .148f + .22f * x + 1.4f * MathF.Sin(s * .0173f)) + .007f * MathF.Sin(s * .271f - .33f * x + MathF.Sin(s * .031f)) + .004f * MathF.Sin(s * .447f + .52f * x));
        }
        /// <summary>How much of the long waves is there.</summary>
        public float Wavy = 1f;
        /// <summary>The ground under a wheel: height, direction, and the small bumps that a tyre feels.</summary>
        public void Ground(float s, float x, out float height, out Vector3 normal)
        {
            if (open != null) { open.Ground(x, s - OpenMap.Half, eye, out height, out normal); return; }
            float up = Soft(UP, s, out float slope), bank = At(BANK, s); var h = Heading(s);
            float bumps = Rough * Calm(s) * (.0022f * MathF.Sin(s * .83f + x * .9f) + .0016f * MathF.Sin(s * 1.91f - x * 1.7f + 1) + .003f * MathF.Sin(s * .237f + x * .31f + 2)) + Waves(s, x);
            height = up - bank * Math.Clamp(x, -11, 11) + bumps + KerbLift(s, x);
            float side = Math.Abs(x) < 11 ? -bank : 0;                  // rise for each metre to the right
            var right = new Vector3(h.Z, 0, -h.X);
            normal = Vector3.Normalize(new Vector3(0, 1, 0) - h * slope - right * side);
        }
    }
}
