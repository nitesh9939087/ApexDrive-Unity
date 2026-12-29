using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The land of the open world as shapes: squares of 128 metres in four steps of detail, trails that show every rut, water, plants. Made on other threads,
    /// so nothing here may touch Unity. All heights come from OpenMap, the same that the wheels feel.
    /// </summary>
    public sealed class OpenLand
    {
        public const int Squares = 16; public const float Wide = 128; readonly OpenMap map; public OpenLand(OpenMap m) { map = m; }
        const int PAVING = 0, SLABS = 1, CONCRETE = 2, SAND = 3, GRASS = 4, ROCK = 5, SCRUB = 6, TARMAC = 7, SOIL = 8, VERGE = 9;              // the pictures of Ground.shader
        static readonly int[] Look = { VERGE, SOIL, SOIL, SAND, ROCK, SOIL, TARMAC, SOIL }, Second = { SCRUB, ROCK, ROCK, SOIL, SCRUB, ROCK, TARMAC, VERGE };                       // by OpenMap.Cover
        static readonly float[] Much = { .16f, .16f, .05f, .10f, .16f, .52f, 0, .34f }, Soft = { .45f, .8f, 1, .7f, .05f, .2f, 0, .6f }, Shade = { .84f, .78f, .50f, .93f, .82f, .90f, 1, .66f };
        static float Smooth(float a, float b, float t) { t = Math.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }

        // --- One square -----------------------------------------------------------------------------------
        float[] h = new float[0]; readonly Dictionary<long, int> at = new Dictionary<long, int>();
        /// <summary>cx, cz: 0 to 15; step: 2, 4, 8 or 16 metres.</summary>
        public void Square(int cx, int cz, int step, Shape<LandV> to)
        {
            to.Clear(); at.Clear(); int n = (int)Wide / step, w = n + 3; float x0 = cx * Wide - OpenMap.Half, z0 = cz * Wide - OpenMap.Half, deep = step == 2 ? .34f : step == 4 ? .75f : step == 8 ? 1.7f : 3; if (h.Length < w * w) h = new float[w * w]; Span<OpenMap.Spot> spots = stackalloc OpenMap.Spot[6];
            for (int j = 0; j < w; j++) for (int i = 0; i < w; i++) { float x = x0 + (i - 1) * step, z = z0 + (j - 1) * step, y = map.Under(x, z, out float sink); h[j * w + i] = y - sink * deep; }
            Vector3 P(int i, int j) => new Vector3(x0 + i * step, h[(j + 1) * w + i + 1], z0 + j * step);
            Vector3 N(int i, int j) { int q = (j + 1) * w + i + 1; return Vector3.Normalize(new Vector3(h[q - 1] - h[q + 1], 2 * step, h[q - w] - h[q + w])); }
            int Put(int i, int j, int a, int b, bool steep, bool sideX, float skirt, OpenMap.Cover main)
            {
                long key = (i + 2) | (long)(j + 2) << 9 | (long)a << 18 | (long)b << 22 | (steep ? 1L : 0) << 26 | (sideX ? 1L : 0) << 27 | (skirt > 0 ? 1L : 0) << 28 | (long)main << 29; if (at.TryGetValue(key, out int v)) return v; var p = P(i, j); var c = map.At(p.X, p.Z); int l = Look[(int)c]; float mix;
                if (steep) mix = .14f + .12f * OpenMap.Bumps(p.X, p.Z, 13, 61); else if (l == a && b == Second[(int)c]) mix = Much[(int)c]; else mix = l == b ? .92f : l == a ? .06f : .5f; mix += (steep ? .1f : .16f) * OpenMap.Bumps(p.X, p.Z, 27, 62); float shade = Shade[(int)(steep ? OpenMap.Cover.Rock : c)] * (1 + .10f * OpenMap.Bumps(p.X, p.Z, 70, 63) + .05f * OpenMap.Bumps(p.X, p.Z, 9, 64)), wet = c == OpenMap.Cover.Mud ? 1 : 0; float water = map.Water(p.X, p.Z); if (water > p.Y - .5f) shade *= .62f + .38f * Smooth(.1f, .5f, p.Y - water);
                var uv = steep ? new Vector2((sideX ? p.Z : p.X) * 1.7f, p.Y * 1.3f) : new Vector2(p.X, p.Z); var n_ = N(i, j); p.Y -= skirt; v = to.Add(new LandV { at = p, n = Pack.Way(n_), c = Pack.Tone(.7f * shade, mix, a / 15f, b / 15f), uv = uv, own = Pack.Tone(wet, steep ? 0 : Soft[(int)c], 0, 0) }, p); at[key] = v; return v;
            }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                if (!to.Room(8)) return; var mid = (P(i, j) + P(i + 1, j + 1)) / 2; bool hole = false; int k = map.Near(mid.X, mid.Z, spots); for (int q = 0; q < k; q++) { float d = Math.Abs(spots[q].den); if (d > 149 - step && d < 151.5f + step && spots[q].away < 9.8f) hole = true; } if (hole) continue;
                var c = map.At(mid.X, mid.Z); int a = Look[(int)c], b = Second[(int)c]; for (int e = 0; e < 4; e++) { var p = P(i + (e & 1), j + (e >> 1)); int l = Look[(int)map.At(p.X, p.Z)]; if (l != a) { b = l; break; } }
                Vector3 f = Vector3.Cross(P(i, j + 1) - P(i + 1, j), P(i + 1, j + 1) - P(i, j)); float up = MathF.Abs(f.Y) / Math.Max(f.Length(), 1e-6f); bool steep = up < .76f, sideX = Math.Abs(f.X) > Math.Abs(f.Z); if (steep) { a = ROCK; b = c == OpenMap.Cover.Sand ? SAND : SCRUB; }
                int A = Put(i, j, a, b, steep, sideX, 0, c), B = Put(i, j + 1, a, b, steep, sideX, 0, c), C = Put(i + 1, j + 1, a, b, steep, sideX, 0, c), D = Put(i + 1, j, a, b, steep, sideX, 0, c); if ((i + j & 1) == 0) to.Quad(A, B, C, D); else to.Quad(B, C, D, A);
                // A skirt at the border, so that no gap shows where the next square has fewer triangles.
                float s = step * .5f + .3f; if (i == 0) to.Quad(Put(i, j + 1, a, b, steep, sideX, 0, c), Put(i, j, a, b, steep, sideX, 0, c), Put(i, j, a, b, steep, sideX, s, c), Put(i, j + 1, a, b, steep, sideX, s, c)); if (i == n - 1) to.Quad(D, C, Put(n, j + 1, a, b, steep, sideX, s, c), Put(n, j, a, b, steep, sideX, s, c)); if (j == 0) to.Quad(A, D, Put(i + 1, 0, a, b, steep, sideX, s, c), Put(i, 0, a, b, steep, sideX, s, c)); if (j == n - 1) to.Quad(C, B, Put(i, n, a, b, steep, sideX, s, c), Put(i + 1, n, a, b, steep, sideX, s, c));
            }
        }

        // --- Trails ---------------------------------------------------------------------------------------
        /// <summary>64 rows of a trail with its ruts and holes. step: metres between two lines across it.</summary>
        public void Trail(OpenMap.Road r, int from, float step, Shape<LandV> to)
        {
            to.Clear(); int last = Math.Min(from + 64, r.n - 1), lines = (int)MathF.Round((last - from) * 2 / step); if (lines < 1) return; bool gravel = r.kind == RoadKind.Gravel; float edge = r.half + 1.5f; int m = step < 1 ? 19 : 9; Span<OpenMap.Spot> spots = stackalloc OpenMap.Spot[6]; bool dry = r.name == "beach" || r.name == "quarry"; int one = dry ? SAND : SOIL, two = dry ? SOIL : ROCK;
            for (int j = 0; j <= lines; j++)
            {
                float s = from * 2 + j * step; int i = Math.Min((int)(s / 2), r.n - 2); float f = s / 2 - i; Vector3 A = r.At(i, 0), B = r.At(i + 1, 0), mid = A + (B - A) * f, h0 = Vector3.Normalize(r.Ahead(i) * (1 - f) + r.Ahead(i + 1) * f); var right = new Vector3(h0.Z, 0, -h0.X); float mud = OpenMap.Muddy(r, s);
                for (int c = 0; c < m; c++)
                {
                    float x = -edge + 2 * edge * c / (m - 1); var p = mid + right * x; float E = Math.Max(.22f, step * .4f); p.Y = map.Height(p.X, p.Z, mid.Y + 1); float dx = map.Height(p.X + E, p.Z, mid.Y + 1) - map.Height(p.X - E, p.Z, mid.Y + 1), dz = map.Height(p.X, p.Z + E, mid.Y + 1) - map.Height(p.X, p.Z - E, mid.Y + 1); float a = Math.Abs(x), out_ = Smooth(r.half - .7f, r.half + 1.1f, a + .5f * OpenMap.Bumps(p.X, p.Z, 1.7f, 71)); bool rim = c == 0 || c == m - 1; if (rim) p.Y -= .05f + .1f * step;
                    var cover = map.At(p.X, p.Z); int t = Look[(int)cover]; float mix, shade; mix = c < 1 || c > m - 2 ? .95f : out_ * .95f + (1 - out_) * (.04f + .10f * OpenMap.Bumps(p.X, p.Z, 2.6f, 72)); if (dry) mix = Math.Min(mix, .12f + .3f * OpenMap.Bumps(p.X, p.Z, 3.1f, 77)); float wet = mud * (1 - out_); float dark = gravel ? .95f : .86f - .34f * mud; shade = dark * (1 - out_) + Shade[(int)cover] * out_; shade *= 1 + .08f * OpenMap.Bumps(p.X, p.Z, 5, 73);
                    // The bottom of a hole and of the ruts is darker.
                    float low = OpenMap.Track(r, s, x); shade *= 1 - .42f * Smooth(.015f, .12f, -low) * (1 - out_); wet = Math.Max(wet, .85f * Smooth(.09f, .17f, -low) * (1 - out_)) * (dry ? 0 : 1); to.Add(new LandV { at = p, n = Pack.Way(Vector3.Normalize(new Vector3(-dx, 2 * E, -dz))), c = Pack.Tone(.7f * shade, mix, one / 15f, (dry ? two : VERGE) / 15f), uv = new Vector2(p.X, p.Z), own = Pack.Tone(wet, (gravel ? .35f : .7f + .3f * mud) * (1 - out_) + Soft[(int)cover] * out_, 0, 0) }, p);
                }
                if (j == 0) continue; for (int c = 0; c < m - 1; c++)
                {
                    int a = (j - 1) * m + c, b = j * m + c; var q = (to.v[a].at + to.v[b + 1].at) / 2; int k = map.Near(q.X, q.Z, spots); bool gone = map.OnPad(q.X, q.Z, out _) > .9f; for (int e = 0; e < k; e++) if (spots[e].road != r.number && (spots[e].Paved && spots[e].away < spots[e].half + .1f || !spots[e].Paved && spots[e].road < r.number && spots[e].away < spots[e].half - .9f)) gone = true; if (!gone) to.Quad(a, b, b + 1, a + 1);
                }
            }
        }

        // --- Mud: the pits in fine steps -------------------------------------------------------------------
        public void Pit(OpenMap.Pit p, Shape<LandV> to)
        {
            to.Clear(); const float S = .6f; int n = (int)MathF.Ceiling((Math.Max(p.a, p.b) * 1.18f) / S); int w = 2 * n + 1; var id = new int[w * w];
            float cs = MathF.Cos(p.turn), sn = MathF.Sin(p.turn); float Far(float x, float z) { float u = (x - p.x) * cs + (z - p.z) * sn, v = -(x - p.x) * sn + (z - p.z) * cs; return MathF.Sqrt(u * u / (p.a * p.a) + v * v / (p.b * p.b)); }
            for (int j = 0; j < w; j++) for (int i = 0; i < w; i++)
            {
                float x = p.x + (i - n) * S, z = p.z + (j - n) * S, q = Far(x, z); id[j * w + i] = -1; if (q > 1.24f || !to.Room(4)) continue; float y = map.Height(x, z), out_ = Smooth(.9f, 1.12f, q + .06f * OpenMap.Bumps(x, z, 2.2f, 74)); const float E = .3f; float dx = map.Height(x + E, z) - map.Height(x - E, z), dz = map.Height(x, z + E) - map.Height(x, z - E); float low = Smooth(.95f, .3f, q), shade = (.62f - .16f * low) * (1 - out_) + Shade[0] * out_; var at_ = new Vector3(x, y + .035f - .10f * Smooth(1.12f, 1.22f, q), z);
                id[j * w + i] = to.Add(new LandV { at = at_, n = Pack.Way(Vector3.Normalize(new Vector3(-dx, 2 * E, -dz))), c = Pack.Tone(.7f * shade, out_ * .95f + .05f, SOIL / 15f, VERGE / 15f), uv = new Vector2(x, z), own = Pack.Tone((1 - out_) * (.55f + .45f * low), 1, 0, 0) }, at_);
            }
            for (int j = 0; j < w - 1; j++) for (int i = 0; i < w - 1; i++) { int a = id[j * w + i], b = id[(j + 1) * w + i], c = id[(j + 1) * w + i + 1], d = id[j * w + i + 1]; if (a >= 0 && b >= 0 && c >= 0 && d >= 0) to.Quad(a, b, c, d); }
        }

        // --- Beyond the border ------------------------------------------------------------------------------
        /// <summary>Hills all round, so that the world does not end where one may drive.</summary>
        public void Beyond(Shape<LandV> to)
        {
            to.Clear(); float[] out_ = { 0, 60, 150, 300, 520, 850, 1400, 2300 }; const int S = 64; float H = OpenMap.Half - 1; int Rim(int side, int k, int c) { float t = -1 + 2f * k / S, d = out_[c], e = H + d, l = t * (H + d); var p = side == 0 ? new Vector3(l, 0, e) : side == 1 ? new Vector3(e, 0, -l) : new Vector3(-l, 0, -e); float x = Math.Clamp(p.X, -H, H), z = Math.Clamp(p.Z, -H, H), y0 = map.Land(x, z), y = y0 + Smooth(0, 700, d) * (34 + 46 * OpenMap.Bumps(p.X, p.Z, 640, 81)) + Smooth(0, 200, d) * 14 * OpenMap.Bumps(p.X, p.Z, 210, 82); if (c == 0) y -= .8f; float sea = Smooth(-900, -1000, p.X); y = y * (1 - sea) + sea * -9; p.Y = y; float mix = .5f + .4f * OpenMap.Bumps(p.X, p.Z, 300, 83); return to.Add(new LandV { at = p, n = Pack.Way(Vector3.Normalize(new Vector3(.12f * OpenMap.Bumps(p.X, p.Z, 200, 84), 1, .12f * OpenMap.Bumps(p.X, p.Z, 220, 85)))), c = Pack.Tone(.6f, mix, GRASS / 15f, SCRUB / 15f), uv = new Vector2(p.X, p.Z), own = 0 }, p); }
            for (int side = 0; side < 3; side++) { int last = -1; for (int k = 0; k <= S; k++) { int q = to.n; for (int c = 0; c < out_.Length; c++) Rim(side, k, c); if (last >= 0) for (int c = 0; c < out_.Length - 1; c++) to.Quad(last + c, last + c + 1, q + c + 1, q + c); last = q; } }
        }

        // --- Water ------------------------------------------------------------------------------------------
        public void Sea(Shape<SeaV> to)
        {
            to.Clear(); float[] d = { -26, -8, 0, 8, 18, 32, 54, 90, 170, 340, 800, 1900, 5000 }; int last = -1; for (int k = -8; k <= 72; k++)
            {
                float z = (k - 32) * 32, z_ = k < 0 ? -1024 - (float)Math.Pow(-k, 2.2) * 40 : k > 64 ? 1024 + (float)Math.Pow(k - 64, 2.2) * 40 : z, zz = Math.Clamp(z_, -1020, 1020); float shore = -800; while (shore > -1020 && map.Land(shore, zz) > OpenMap.Sea) shore -= 3; int q = to.n;
                foreach (float e in d) { var p = new Vector3(shore - e, OpenMap.Sea, z_); to.Add(new SeaV { at = p, sea = new Vector4(e, 0, 1 - Smooth(2, 70, e) * .92f, z_ + 9000) }, p); } if (last >= 0) for (int c = 0; c < d.Length - 1; c++) to.Quad(last + c + 1, q + c + 1, q + c, last + c); last = q;
            }
        }
        public void River(int from, int to_, Shape<SeaV> to)
        {
            to.Clear(); int n = map.rx.Length, last = -1; for (int i = from; i <= Math.Min(to_, n - 1); i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1); var h_ = Vector3.Normalize(new Vector3(map.rx[b] - map.rx[a], 0, map.rz[b] - map.rz[a])); var right = new Vector3(h_.Z, 0, -h_.X); int q = to.n; float w = map.rw[i] * 1.55f; float steep = Math.Clamp((map.ry[a] - map.ry[b]) / 4 * 9, 0, .5f);
                for (int c = 0; c < 7; c++) { float t = (c - 3) / 3f; var p = new Vector3(map.rx[i], map.ry[i], map.rz[i]) + right * (t * w); to.Add(new SeaV { at = p, sea = new Vector4((1 - Math.Abs(t)) * w - 1.2f, steep * (.4f + .6f * Math.Abs(OpenMap.Bumps(i * .5f, c, 1.7f, 91))), 2.32f, i * 2) }, p); } if (last >= 0) for (int c = 0; c < 6; c++) to.Quad(last + c, q + c, q + c + 1, last + c + 1); last = q;
            }
        }
    }
}
