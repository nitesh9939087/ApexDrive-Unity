using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// 128 metres of the endless road with all that stands beside it, as shapes for the shaders of the circuits. The country decides
    /// what the land looks like; near a tunnel each country rises to the ridge that the tunnel goes through, so nobody sees them change.
    /// Made on another thread (World/EndlessWorld.cs), so nothing here may touch Unity.
    /// </summary>
    public sealed partial class Stretch
    {
        public const int Long = 64, Ahead = 240;                     // rows; and so many rows behind the end have to be laid already, for the land far away goes by the road as a whole
        public const float Metres = Long * EndlessRoad.Step;
        public readonly Shape<RoadV> road = new Shape<RoadV>(); public readonly Shape<MarkV> marks = new Shape<MarkV>(); public readonly Shape<LandV> ground = new Shape<LandV>(), side = new Shape<LandV>(), signs = new Shape<LandV>(), town = new Shape<LandV>();
        public readonly Shape<PlantV> plants = new Shape<PlantV>(); public readonly Shape<SeaV> sea = new Shape<SeaV>(); public readonly Shape<DenV> den = new Shape<DenV>();
        /// <summary>The first row, and how many metres before the zero of the picture's road that is.</summary>
        public int first; public Country country; public bool oneWay;
        /// <summary>Is any of it in a tunnel, or on its way through the ridge?</summary>
        public bool dark;

        EndlessRoad r; EndlessRoad.Dice dice; int seed;
        const int Rows = EndlessRoad.Rows;

        public void Build(EndlessRoad road_, int first_, bool oneWay_)
        {
            r = road_; first = first_; oneWay = oneWay_; dice = new EndlessRoad.Dice(r.seed * 977 + first); int i = I(first + Long / 2); country = (Country)r.country[i]; seed = r.seed * 31 + r.leg[i] * 7;
            road.Clear(); marks.Clear(); ground.Clear(); side.Clear(); signs.Clear(); town.Clear(); plants.Clear(); sea.Clear(); den.Clear(); neon.Clear(); said = (first / Long * 7 + seed) % 12; if (said < 0) said += 12; dark = Math.Abs(r.den[I(first)]) < 152 || Math.Abs(r.den[I(first + Long)]) < 152;
            Sums(); Road(); Marks(); Ground(); Sea(); Tunnel(); Walls(); Furniture(); Grow(); Houses();
        }

        // --- Places on the road ----------------------------------------------------------------------------
        int I(int row) => Math.Clamp(row, Math.Max(0, r.made - Rows), r.made - 1) % Rows;

        /// <summary>u: metres from the beginning of the stretch, x: metres right of the middle, up: metres above the road.</summary>
        Vector3 At(float u, float x, float up)
        {
            float q = u * .5f; int a = (int)MathF.Floor(q); float f = q - a; int i = I(first + a), j = I(first + a + 1); float g = 1 - f;
            float hx = r.hx[i] * g + r.hx[j] * f, hz = r.hz[i] * g + r.hz[j] * f, bank = r.bank[i] * g + r.bank[j] * f;
            return new Vector3(r.x[i] * g + r.x[j] * f + hz * x, r.y[i] * g + r.y[j] * f - bank * Math.Clamp(x, -11, 11) + up, r.z[i] * g + r.z[j] * f - hx * x);
        }
        Vector3 Way(float u) { int i = I(first + (int)MathF.Round(u * .5f)); return new Vector3(r.hx[i], 0, r.hz[i]); }
        float Den(float u) { int i = I(first + (int)MathF.Floor(u * .5f)); float d = r.den[i]; return Math.Abs(d) > 9000 ? d : d + (u - 2 * MathF.Floor(u * .5f)); }
        float Wall(float u, int hand) { int i = I(first + (int)MathF.Round(u * .5f)); return hand < 0 ? r.left[i] : r.right[i]; }
        float Bend(float u) => r.bend[I(first + (int)MathF.Round(u * .5f))];
        static float Smooth(float a, float b, float t) { t = Math.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Soft hills, -1 to 1.</summary>
        static float Hill(float x, float z, float size, int seed)
        {
            float sum = 0; var d = new EndlessRoad.Dice(seed * 131 + 17); for (int k = 0; k < 4; k++) { float a = d.In(0, 6.283f), w = 6.283f / size * d.In(.6f, 1.5f), o = d.In(0, 6.283f), h = d.In(.6f, 1.2f); sum += MathF.Sin((x * MathF.Cos(a) + z * MathF.Sin(a)) * w + o) * h; } return sum / 2.3f;
        }

        // --- The road --------------------------------------------------------------------------------------
        static readonly float[] Lanes = { -8.1f, -7.1f, -5.325f, -3.55f, -1.775f, 0, 1.775f, 3.55f, 5.325f, 7.1f, 8.1f };
        static readonly float[] Aside = { 3.2f, 2.5f, 1.55f, 2.4f, 1.55f, 2.4f, 1.55f, 2.4f, 1.55f, 2.5f, 3.2f };             // how far from where the wheels run
        void Road()
        {
            for (int j = 0; j <= Long; j++)
            {
                int i = I(first + j); float s = (first % Rows + j) * EndlessRoad.Step, wl = r.left[i], wr = r.right[i], bank = r.bank[i]; var h = new Vector3(r.hx[i], 0, r.hz[i]); var right = new Vector3(h.Z, 0, -h.X); float rise = (r.y[I(first + j + 1)] - r.y[I(first + j - 1)]) / 4; uint n = Pack.Way(Vector3.Normalize(new Vector3(0, 1, 0) - h * rise + right * bank));
                float age = .5f + .035f * MathF.Sin(s * 6.283f / 400 + 1) + .025f * MathF.Sin(s * 6.283f / 128); uint tone = Pack.Tone(0, 0, 0, age); var edge = new Vector3(0, wl, wr);
                for (int c = -2; c < Lanes.Length + 2; c++)
                {
                    float x = c == -2 ? -wl - .28f : c == -1 ? -wl : c < Lanes.Length ? Lanes[c] : c == Lanes.Length ? wr : wr + .28f, aside = c < 0 || c >= Lanes.Length ? 3.4f : Aside[c]; float down = c == -2 || c > Lanes.Length ? -.25f : 0;
                    var p = At(j * 2, x, down); road.Add(new RoadV { at = p, n = n, c = tone, uv = new Vector2(x, s), e = new Vector4(aside, wl, wr, 0) }, p);
                }
                if (j == 0) continue; const int M = 15; int a = (j - 1) * M; bool pl = Paved(first + j - 1, -1), pr = Paved(first + j - 1, 1);
                for (int c = 0; c < M - 1; c++) { if (c < 2 && !pl || c > M - 4 && !pr) continue; road.Quad(a + c, a + M + c, a + M + c + 1, a + c + 1); }
            }
        }
        /// <summary>Does the tarmac reach the wall on this side? Elsewhere grass or gravel begins behind the edge of the road.</summary>
        bool Paved(int row, int hand) => map != null || r.ring.Beside(I(row) * EndlessRoad.Step + .5f, hand > 0) == 0;

        void Marks()
        {
            uint up = Pack.Way(new Vector3(0, 1, 0)), white = Pack.Tone(1, 1, 1, 0), yellow = Pack.Tone(.98f, .80f, .22f, 0); int from = first * 2;
            void Line(float u0, float u1, float x, float wide, uint tone, bool ends)
            {
                int parts = Math.Max(1, (int)MathF.Ceiling((u1 - u0) / 4)), last = -1; float mid = (u0 + u1) / 2, half = ends ? (u1 - u0) / 2 : 1000, over = ends ? .06f : 0;
                for (int k = 0; k <= parts; k++)
                {
                    float u = Mix(u0 - over, u1 + over, k / (float)parts); int a = marks.n; for (int e = -1; e < 2; e += 2) { var p = At(u, x + e * (wide / 2 + .03f), .014f); marks.Add(new MarkV { at = p, n = up, c = tone, uv = new Vector2(x + e * (wide / 2 + .03f), (first % Rows) * 2 + u), a = new Vector4(e * (wide / 2 + .03f), ends ? u - mid : 0, wide / 2, half) }, p); }
                    if (last >= 0) marks.Quad(last, a, a + 1, last + 1); last = a;
                }
            }
            // Dashes between the lanes, 4.5 metres every 12.5. In the middle a double line where cars come towards you.
            for (int k = (int)MathF.Ceiling(from / 12.5f); k * 12.5f < from + Metres; k++) { float u = k * 12.5f - from; Line(u, u + 4.5f, -3.55f, .15f, white, true); Line(u, u + 4.5f, 3.55f, .15f, white, true); if (oneWay) Line(u, u + 4.5f, 0, .15f, white, true); }
            if (!oneWay) { Line(0, Metres, -.14f, .12f, yellow, false); Line(0, Metres, .14f, .12f, yellow, false); }
            // Arrows: the right half goes your way, the left half comes towards you. Their shape is in asphalt_marks.png.
            void Arrow(float mid, float x, float way)
            {
                const float W = .62f, L = 2.7f; int q = marks.n; for (int k = 0; k < 4; k++) { float a = k == 1 || k == 2 ? L : -L, e = k > 1 ? W : -W; var p = At(mid + a, x + e, .014f); marks.Add(new MarkV { at = p, n = up, c = Pack.Tone(1, 1, 1, .25f), uv = new Vector2(x + e, (first % Rows) * 2 + mid + a), a = new Vector4(e * way, a * way, W, L), b = new Vector4(.252f, .01f, .373f, .49f) }, p); } marks.Quad(q, q + 1, q + 2, q + 3);
            }
            for (int j = 0; j < Long; j++)
            {
                if ((first + j) % 180 != 90 || Math.Abs(Den(j * 2)) < 170) continue; for (int lane = 0; lane < 4; lane++) { float x = (lane - 1.5f) * 3.55f, way = oneWay || lane > 1 ? 1 : -1, u = j * 2 + 2; Arrow(u, x, way); }
            }
        }

        // --- The land --------------------------------------------------------------------------------------
        static readonly float[] Out = { 0, .3f, 2.6f, 6, 12, 21, 34, 54, 84, 124, 180, 260, 370 };                       // metres behind the wall
        const int Cols = 13, Lines = 35;                                                                        // Lines: every 4 metres, one more on each end for the light
        readonly Vector3[] A = new Vector3[2 * Lines * Cols], B = new Vector3[2 * Lines * Cols]; readonly Vector3[] NA = new Vector3[2 * Lines * Cols], NB = new Vector3[2 * Lines * Cols]; readonly double[] sx = new double[Long + 2 * Ahead + 2], sz = new double[Long + 2 * Ahead + 2], sy = new double[Long + 2 * Ahead + 2];
        static int G(int hand, int line, int col) => (hand * Lines + line) * Cols + col;

        // Sums along the road: with them the mean of any piece of it costs nothing.
        void Sums() { double a = 0, b = 0, c = 0; for (int k = 0; k < sx.Length; k++) { sx[k] = a; sz[k] = b; sy[k] = c; Raw(first - Ahead + k, out float x, out float y, out float z); a += x; b += z; c += y; } }
        void Raw(int row, out float x, out float y, out float z)
        {
            int low = Math.Max(0, r.made - Rows); if (row >= low) { int i = I(row); x = r.x[i]; y = r.y[i]; z = r.z[i]; return; }
            int q = low % Rows; float back = (row - low) * EndlessRoad.Step; x = r.x[q] + r.hx[q] * back; z = r.z[q] + r.hz[q] * back; y = r.y[q];     // before the beginning it goes on straight
        }
        void Mean(int row, int half, out float x, out float z, out float y) { int a = row - half - first + Ahead, b = row + half + 1 - first + Ahead; a = Math.Clamp(a, 0, sx.Length - 1); b = Math.Clamp(b, a + 1, sx.Length - 1); double n = b - a; x = (float)((sx[b] - sx[a]) / n); z = (float)((sz[b] - sz[a]) / n); y = (float)((sy[b] - sy[a]) / n); }

        /// <summary>A place beside the road: near by it goes exactly along it, far away only by its broad way, so that the land never folds in a bend.</summary>
        void Beside(int row, float x, out float px, out float pz)
        {
            float far = Math.Abs(x); int half = (int)(Math.Max(0, far - 20) * Mix(.25f, .45f, Smooth(60, 250, far))); half = Math.Min(half, Ahead - 34); int i = I(row); if (half == 0) { px = r.x[i] + r.hz[i] * x; pz = r.z[i] - r.hx[i] * x; return; }
            Mean(row, half, out px, out pz, out _); Raw(row - half, out float ax, out _, out float az); Raw(row + half, out float bx, out _, out float bz); float hx = bx - ax, hz = bz - az, l = MathF.Sqrt(hx * hx + hz * hz); px += hz / l * x; pz -= hx / l * x;
        }

        /// <summary>Height of the land as it would be without a road. low: height of the road around here.</summary>
        float Nature(Country c, float x, float z, float away, float low, int hand, int shore)
        {
            switch (c)
            {
                case Country.Coast: if (hand == shore) return -5; return low + Smooth(16, 110, away) * (11 + 8 * Hill(x, z, 210, seed)) + Smooth(110, 360, away) * (44 + 34 * Hill(x, z, 480, seed + 1));
                case Country.Fields: return low + 3.6f * Hill(x, z, 230, seed) + 1.1f * Hill(x, z, 75, seed + 1) + Smooth(110, 360, away) * (20 + 17 * Hill(x, z, 620, seed + 2));
                case Country.Forest: return low + 15 * Hill(x, z, 270, seed) + 4.5f * Hill(x, z, 85, seed + 1) + Smooth(50, 350, away) * (46 + 38 * Hill(x, z, 640, seed + 2));
                case Country.Desert: { float table = Hill(x, z, 330, seed + 2) + .35f * Smooth(60, 260, away); return low + 2.6f * Hill(x, z, 120, seed) + 1.2f * Hill(x, z, 46, seed + 1) + Smooth(30, 90, away) * Smooth(.42f, .62f, table) * (24 + 12 * Hill(x, z, 700, seed + 3)); }
                default: return low - .3f + Smooth(150, 370, away) * (22 + 18 * Hill(x, z, 520, seed));
            }
        }
        /// <summary>How wide the strip is in which the land comes up or down to the road.</summary>
        static float Bank(Country c, bool sea) => c == Country.Forest ? 17 : c == Country.Desert ? 46 : c == Country.City ? 60 : sea ? 24 : c == Country.Coast ? 34 : 44;

        void Heights()
        {
            for (int h = 0; h < 2; h++) for (int l = 0; l < Lines; l++)
            {
                int hand = h * 2 - 1, row = first + (l - 1) * 2, i = I(row); float mid = Math.Abs(r.den[i]), wall = hand < 0 ? r.left[i] : r.right[i], y0 = r.y[i], bank = r.bank[i]; var c = (Country)r.country[i]; bool sea_ = c == Country.Coast && r.shore[i] == hand; float start = Paved(row, hand) && Paved(row - 1, hand) ? wall : 8.06f;
                float ridge = 1 - Smooth(150, 390, mid), own = Smooth(60, 330, mid), wide = Mix(14, Bank(c, sea_), Smooth(150, 360, mid)); Mean(row, 70, out _, out _, out float low);
                for (int k = 0; k < Cols; k++)
                {
                    float u = Out[k], d = k == 0 ? start : wall + u; Beside(row, hand * d, out float x, out float z); float edge = y0 - bank * hand * Math.Min(d, 11), y;
                    if (k == 0) y = edge - .03f; else if (k == 1) y = edge - (start < wall ? .10f : .16f);
                    else
                    {
                        float wild = Mix(low, Nature(c, x, z, u, low, hand, r.shore[i]), own) + ridge * (40 + 9 * Hill(x, z, 170, r.seed + 5)) * (.55f + .45f * Smooth(0, 60, u)); float t = Smooth(0, wide, u); y = Mix(edge - .16f - Math.Min(u, 8) * .03f, wild, t);
                        if (sea_) { float beach = u < 3 ? edge - .2f : Mix(edge - .3f, .5f + .6f * Hill(x, z, 60, seed), Smooth(3, 13, u)) - Math.Max(0, u - 13) * .115f; y = Mix(beach, wild, ridge); }
                    }
                    A[G(h, l, k)] = new Vector3(x, y, z);
                }
                if (mid < 151) for (int k = 0; k < Cols; k++)      // over the tunnel
                {
                    var p = A[G(h, l, k)]; if (k < 4) { float d = k == 0 ? 0 : k == 1 ? 6.5f : k == 2 ? wall + 1 : wall + Out[3]; p = new Vector3(r.x[i] + r.hz[i] * d * hand, 0, r.z[i] - r.hx[i] * d * hand); p.Y = k == 3 ? Math.Max(A[G(h, l, 3)].Y, y0 + 8.7f) : y0 + 8.7f + (1 - k / 3f) * .4f; }
                    B[G(h, l, k)] = p;
                }
            }
            Away();
            for (int h = 0; h < 2; h++) for (int l = 0; l < Lines; l++) for (int k = 0; k < Cols; k++) { NA[G(h, l, k)] = Lean(A, h, l, k); NB[G(h, l, k)] = Lean(B, h, l, k); }
        }
        Vector3 Lean(Vector3[] g, int h, int l, int k)
        {
            var a = g[G(h, Math.Min(l + 1, Lines - 1), k)] - g[G(h, Math.Max(l - 1, 0), k)]; var b = g[G(h, l, Math.Min(k + 1, Cols - 1))] - g[G(h, l, Math.Max(k - 1, 0))]; var n = Vector3.Cross(a, b); if (n.Y < 0) n = -n; float s = n.Length(); return s < 1e-6f ? new Vector3(0, 1, 0) : n / s;
        }

        // Where another part of the road comes near, the land far from this one keeps below it.
        readonly List<Vector3> other = new List<Vector3>();
        void Away()
        {
            other.Clear(); int low = Math.Max(0, r.made - Rows); for (int q = first - 560; q < first + Long + 560; q += 12) { if (q < low || q >= r.made || q > first - 60 && q < first + Long + 60) continue; int i = I(q); other.Add(new Vector3(r.x[i], r.y[i], r.z[i])); }
            for (int g = 0; g < A.Length; g++) { int k = g % Cols; if (k < 8) continue; var p = A[g]; float d = Other(p, out float y); if (d < 120) { float most = y - 1.2f + Math.Max(0, d - 22) * .32f; if (p.Y > most) { p.Y = most; A[g] = p; if (k > 3) B[g] = p; } } }
        }
        float Other(Vector3 p, out float y) { float best = 1e9f; y = 0; foreach (var o in other) { float dx = o.X - p.X, dz = o.Z - p.Z, d = dx * dx + dz * dz; if (d < best) { best = d; y = o.Y; } } return MathF.Sqrt(best); }

        const int PAVING = 0, SLABS = 1, CONCRETE = 2, SAND = 3, GRASS = 4, ROCK = 5, SCRUB = 6, TARMAC = 7, SOIL = 8, VERGE = 9;              // the pictures of Ground.shader
        void Ground()
        {
            Heights();
            for (int h = 0; h < 2; h++) for (int k = 0; k < Cols - 1; k++) { int a = -1, b = -1, was = -1; for (int l = 1; l < Lines - 1; l++)
            {
                if (l == Lines - 2) { a = -1; continue; }
                int row = first + (l - 1) * 2, i = I(row); bool in_ = Math.Abs(r.den[i]) < 150 && Math.Abs(r.den[I(row + 2)]) < 151; var g = in_ ? B : A; var n = in_ ? NB : NA; int p0 = G(h, l, k), p1 = G(h, l, k + 1), q0 = G(h, l + 1, k), q1 = G(h, l + 1, k + 1);
                var flat = Vector3.Cross(g[q0] - g[p0], g[p1] - g[p0]); if (flat.Y < 0) flat = -flat; float up = flat.Y / Math.Max(flat.Length(), 1e-6f); var c = (Country)r.country[i]; int hand = h * 2 - 1; bool sea_ = c == Country.Coast && r.shore[i] == hand, steep = up < .74f && k > 0;
                Tiles(c, sea_, k, Math.Abs(r.den[i]), out int one, out int two, out float much); if (steep) { one = ROCK; two = c == Country.Desert ? SAND : GRASS; much = c == Country.Desert ? .3f : .2f; } int pair = one | two << 4 | (steep ? 256 : 0) | (in_ ? 512 : 0);
                if (pair != was) a = b = -1; was = pair; if (!ground.Room(4)) return;
                int Put(int at) { var p = g[at]; float m = much + (steep ? .12f : .34f) * Hill(p.X, p.Z, 34, seed + 9), shade = .92f + .10f * Hill(p.X, p.Z, 90, seed + 8); var uv = steep ? new Vector2(Math.Abs(flat.X) > Math.Abs(flat.Z) ? p.Z : p.X, p.Y * 1.3f) : new Vector2(p.X, p.Z); return ground.Add(new LandV { at = p, n = Pack.Way(n[at]), c = Pack.Tone(.7f * shade, m, one / 15f, two / 15f), uv = uv }, p); }
                if (a < 0) { a = Put(p0); b = Put(p1); } int c0 = Put(q0), c1 = Put(q1); if (hand > 0) ground.Quad(a, c0, c1, b); else ground.Quad(b, c1, c0, a); a = c0; b = c1;
            } }
        }
        static void Tiles(Country c, bool sea, int k, float den, out int one, out int two, out float much)
        {
            // Next to the road: the hard shoulder up to the kerb, then wild grass with earth in it.
            if (k == 0 && c != Country.City && !(sea && c == Country.Coast)) { one = TARMAC; two = c == Country.Desert ? SAND : SOIL; much = c == Country.Desert ? .22f : .06f; return; }
            if (sea && den < 390 && k > 2) { one = GRASS; two = ROCK; much = .28f; return; }                       // the ridge at the shore
            switch (c)
            {
                case Country.Coast: if (sea) { if (k < 2) { one = SLABS; two = PAVING; much = 0; } else { one = SAND; two = k < 4 ? GRASS : ROCK; much = k < 4 ? .22f : .05f; } } else { one = k < 6 ? VERGE : GRASS; two = k < 6 ? SOIL : SCRUB; much = k < 2 ? .22f : k < 6 ? .08f : .5f; } break;
                case Country.Fields: one = k < 6 ? VERGE : GRASS; two = k < 6 ? SOIL : SCRUB; much = k < 2 ? .2f : k < 6 ? .04f : .34f; break;
                case Country.Forest: one = k < 5 ? VERGE : GRASS; two = k < 5 ? SOIL : k < 7 ? ROCK : SCRUB; much = k < 5 ? .18f : k < 7 ? .2f : .6f; break;
                case Country.Desert: one = SAND; two = k < 5 ? SOIL : ROCK; much = k < 5 ? .26f : .22f; break;
                default: if (k < 3) { one = SLABS; two = PAVING; much = 0; } else if (k < 8) { one = k < 5 ? PAVING : CONCRETE; two = GRASS; much = k < 5 ? .1f : .32f; } else { one = GRASS; two = SCRUB; much = .5f; } break;
            }
        }
        /// <summary>A place on the ground that was made: u metres along, c columns out (3.5 is between the third and the fourth).</summary>
        Vector3 On(int hand, float u, float c)
        {
            if (map != null) { int k = Math.Clamp((int)c, 0, Cols - 2); float d = Out[k] + (Out[k + 1] - Out[k]) * (c - k); var p = At(u, hand * (Wall(u, hand) + d), 0); p.Y = map.Height(p.X, p.Z, p.Y + 1); return p; }
            float l = Math.Clamp(u / 4 + 1, 1, Lines - 2.001f); int a = (int)l, b = Math.Clamp((int)c, 0, Cols - 2); float f = l - a, g = c - b; int h = hand > 0 ? 1 : 0; int row = first + (a - 1) * 2; var q = Math.Abs(r.den[I(row)]) < 150 && Math.Abs(r.den[I(row + 2)]) < 151 ? B : A;
            return (q[G(h, a, b)] * (1 - g) + q[G(h, a, b + 1)] * g) * (1 - f) + (q[G(h, a + 1, b)] * (1 - g) + q[G(h, a + 1, b + 1)] * g) * f;
        }
        static float Col(float metres) { for (int k = 1; k < Cols; k++) if (metres < Out[k]) return k - 1 + (metres - Out[k - 1]) / (Out[k] - Out[k - 1]); return Cols - 1.01f; }

        // --- The sea ---------------------------------------------------------------------------------------
        static readonly float[] Deep = { 18, 26, 34, 44, 60, 90, 150, 270, 500, 1000, 2200, 4600 };
        void Sea()
        {
            if (country != Country.Coast) return; int hand = r.shore[I(first + Long / 2)], last = -1;
            for (int j = 0; j <= Long; j += 8)
            {
                int row = first + j; float wall = hand < 0 ? r.left[I(row)] : r.right[I(row)], s = (row % 100000) * 2; int a = sea.n; if (r.country[I(row)] != (byte)Country.Coast) { last = -1; continue; }
                for (int k = 0; k < Deep.Length; k++)
                {
                    float x, z, d = Deep[k]; Beside(row, hand * (wall + Math.Min(d, 370)), out x, out z); if (d > 370) { Raw(row - 200, out float ax, out _, out float az); Raw(row + 200, out float bx, out _, out float bz); float hx = bx - ax, hz = bz - az, l = MathF.Sqrt(hx * hx + hz * hz); x += hz / l * hand * (d - 370); z -= hx / l * hand * (d - 370); }
                    float shore = d - 31 - 5 * Hill(x, z, 60, seed); var p = new Vector3(x, -1.6f, z); sea.Add(new SeaV { at = p, sea = new Vector4(shore, 0, 1 - Smooth(4, 60, shore) * .92f, s) }, p);
                }
                if (last >= 0) for (int k = 0; k < Deep.Length - 1; k++) if (hand > 0) sea.Quad(last + k, a + k, a + k + 1, last + k + 1); else sea.Quad(last + k + 1, a + k + 1, a + k, last + k); last = a;
            }
        }
    }
}
