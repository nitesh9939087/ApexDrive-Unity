using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

namespace ApexDrive
{
    /// <summary>
    /// Draws the open world without Unity and without a graphics chip: the shapes come from the C# of the game, a small drawer of triangles lays them on a picture.
    /// Light is only roughly that of the game, but shapes, places, pictures and the side that a triangle faces are exactly those that the phone gets. See look.py.
    /// </summary>
    static class Look
    {
        // --- Pictures -------------------------------------------------------------------------------------------
        sealed class Tex
        {
            public int w, h; public readonly List<byte[]> mips = new List<byte[]>();
            public Tex(string file)
            {
                var b = File.ReadAllBytes(file); w = BitConverter.ToInt32(b, 0); h = BitConverter.ToInt32(b, 4); var a = new byte[w * h * 4]; Buffer.BlockCopy(b, 8, a, 0, a.Length); Chain(a);
            }
            public Tex(Tex all, int part, int parts) { w = all.w; h = all.h / parts; var a = new byte[w * h * 4]; Buffer.BlockCopy(all.mips[0], part * a.Length, a, 0, a.Length); Chain(a); }
            void Chain(byte[] a)
            {
                mips.Add(a); int x = w, y = h; while (x > 4 && y > 4)
                {
                    int p = x / 2, q = y / 2; var n = new byte[p * q * 4]; for (int j = 0; j < q; j++) for (int i = 0; i < p; i++) for (int k = 0; k < 4; k++) n[(j * p + i) * 4 + k] = (byte)((a[(j * 2 * x + i * 2) * 4 + k] + a[(j * 2 * x + i * 2 + 1) * 4 + k] + a[((j * 2 + 1) * x + i * 2) * 4 + k] + a[((j * 2 + 1) * x + i * 2 + 1) * 4 + k] + 2) / 4);
                    mips.Add(n); a = n; x = p; y = q;
                }
            }
            public Vector4 At(float u, float v, float lod)
            {
                int m = Math.Clamp((int)(lod + .5f), 0, mips.Count - 1), x = w >> m, y = h >> m; var a = mips[m]; u = (u - MathF.Floor(u)) * x - .5f; v = (1 - (v - MathF.Floor(v))) * y - .5f; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float f = u - i, g = v - j;
                Vector4 T(int p, int q) { p = (p % x + x) % x; q = (q % y + y) % y; int o = (q * x + p) * 4; return new Vector4(Lin[a[o]], Lin[a[o + 1]], Lin[a[o + 2]], a[o + 3] / 255f); }
                return Vector4.Lerp(Vector4.Lerp(T(i, j), T(i + 1, j), f), Vector4.Lerp(T(i, j + 1), T(i + 1, j + 1), f), g);
            }
        }
        static readonly float[] Lin = Make(); static float[] Make() { var l = new float[256]; for (int i = 0; i < 256; i++) { float c = i / 255f; l[i] = c < .04045f ? c / 12.92f : MathF.Pow((c + .055f) / 1.055f, 2.4f); } return l; }

        // --- Triangles ------------------------------------------------------------------------------------------
        enum Mat : byte { Road, Mark, Ground, Side, Signs, Town, Plant, Water, Folk }
        struct Corner { public Vector3 at, n; public Vector4 c; public Vector2 uv; public Vector4 own; }
        struct Tri { public Corner a, b, c; public Mat mat; public int tile, two; }
        static readonly List<Tri> tris = new List<Tri>(); struct Glow { public Vector3 a, b, hue; public float reach; } static readonly List<Glow> glows = new List<Glow>(); static readonly Dictionary<string, int> sums = new Dictionary<string, int>();
        static Vector3 N(uint n) => new Vector3((sbyte)n, (sbyte)(n >> 8), (sbyte)(n >> 16)) / 127f; static Vector4 C(uint c) => new Vector4(c & 255, c >> 8 & 255, c >> 16 & 255, c >> 24) / 255f;
        static void Count(string k, int n) { sums[k] = (sums.TryGetValue(k, out int q) ? q : 0) + n; }
        static void Land(Shape<LandV> s, Mat mat, string name)
        {
            Count(name, s.m / 3); for (int i = 0; i < s.m; i += 3)
            {
                Corner K(int k) { ref var v = ref s.v[s.t[k]]; return new Corner { at = v.at, n = N(v.n), c = C(v.c), uv = v.uv, own = C(v.own) }; } var t = new Tri { a = K(i), b = K(i + 1), c = K(i + 2), mat = mat };
                if (mat == Mat.Town) { t.tile = (int)(t.a.own.X * 255 + .5f); } else if (mat == Mat.Ground) { t.tile = (int)(t.a.c.Z * 15 + .5f); t.two = (int)(t.a.c.W * 15 + .5f); } tris.Add(t);
            }
        }
        static void All(Stretch st)
        {
            Count("road", st.road.m / 3); for (int i = 0; i < st.road.m; i += 3) { Corner K(int k) { ref var v = ref st.road.v[st.road.t[k]]; return new Corner { at = v.at, n = N(v.n), uv = v.uv }; } tris.Add(new Tri { a = K(i), b = K(i + 1), c = K(i + 2), mat = Mat.Road }); }
            Count("marks", st.marks.m / 3); for (int i = 0; i < st.marks.m; i += 3) { Corner K(int k) { ref var v = ref st.marks.v[st.marks.t[k]]; return new Corner { at = v.at + new Vector3(0, .01f, 0), n = N(v.n), c = C(v.c), own = v.a }; } tris.Add(new Tri { a = K(i), b = K(i + 1), c = K(i + 2), mat = Mat.Mark }); }
            Land(st.ground, Mat.Ground, "verge"); Land(st.side, Mat.Side, "side"); Land(st.signs, Mat.Signs, "signs"); Land(st.town, Mat.Town, "town");
            Count("neon", st.neon.m / 3); for (int q = 0; q + 3 < st.neon.n; q += 4) { ref var a = ref st.neon.v[q]; ref var b = ref st.neon.v[q + 1]; var c = C(a.c); glows.Add(new Glow { a = a.at, b = b.at, hue = new Vector3(c.X, c.Y, c.Z), reach = C(a.own).X * 2 }); }
            Count("plants", st.plants.m / 3); for (int q = 0; q + 3 < st.plants.n; q += 4) plants.Add(q < 0 ? default : (st.plants.v[q], st.plants.v[q + 2]));
        }
        static readonly List<(PlantV, PlantV)> plants = new List<(PlantV, PlantV)>();

        // --- The drawer -----------------------------------------------------------------------------------------
        struct Dot { public float x, y, w; public Corner k; }                       // w: 1 / depth
        static Tex side, signs, plant; static readonly Tex[] day = new Tex[16], night = new Tex[16], ground = new Tex[10];
        static readonly float[] Size = { .33333f, .26667f, .20833f, .25f, .2f, .078125f, .033333f, .25f, .22f, .17f };

        sealed class View
        {
            public Vector3 eye, f, r, u; public float zoom; public int wide, high; public bool ortho; public float[] depth;
            public bool Place(in Vector3 p, out Dot d) { var q = p - eye; float z = Vector3.Dot(q, f); d = default; if (ortho) { d.x = wide / 2f + Vector3.Dot(q, r) * zoom; d.y = high / 2f - Vector3.Dot(q, u) * zoom; d.w = z; return true; } if (z < .12f) return false; d.w = 1 / z; d.x = wide / 2f + Vector3.Dot(q, r) * zoom * d.w; d.y = high / 2f - Vector3.Dot(q, u) * zoom * d.w; return true; }
        }
        static Corner Mix(in Corner a, in Corner b, float t) => new Corner { at = Vector3.Lerp(a.at, b.at, t), n = Vector3.Lerp(a.n, b.n, t), c = Vector4.Lerp(a.c, b.c, t), uv = Vector2.Lerp(a.uv, b.uv, t), own = Vector4.Lerp(a.own, b.own, t) };

        static void Shade(View sun)
        {
            sun.depth = new float[sun.wide * sun.high]; Array.Fill(sun.depth, 1e9f); foreach (var t in tris)
            {
                if (t.mat == Mat.Mark || t.mat == Mat.Ground || t.mat == Mat.Road) continue; sun.Place(t.a.at, out var a); sun.Place(t.b.at, out var b); sun.Place(t.c.at, out var c); float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Math.Abs(area) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Min(a.x, Math.Min(b.x, c.x))), x1 = Math.Min(sun.wide - 1, (int)Math.Max(a.x, Math.Max(b.x, c.x)) + 1), y0 = Math.Max(0, (int)Math.Min(a.y, Math.Min(b.y, c.y))), y1 = Math.Min(sun.high - 1, (int)Math.Max(a.y, Math.Max(b.y, c.y)) + 1);
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float px = x + .5f, py = y + .5f, w0 = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area, w1 = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area, w2 = 1 - w0 - w1; if (w0 < 0 || w1 < 0 || w2 < 0) continue; float z = w0 * a.w + w1 * b.w + w2 * c.w; ref float q = ref sun.depth[y * sun.wide + x]; if (z < q) q = z; }
            }
        }

        static byte[] Draw(View v, View sun, Vector3 way, bool dark, bool back)
        {
            int W = v.wide, H = v.high; v.depth = new float[W * H]; var who = new int[W * H]; Array.Fill(who, -1); var colour = new Vector3[W * H]; var list = new List<(Dot a, Dot b, Dot c, int t)>();
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i]; bool ia = v.Place(t.a.at, out var a), ib = v.Place(t.b.at, out var b), ic = v.Place(t.c.at, out var c); a.k = t.a; b.k = t.b; c.k = t.c; int n = (ia ? 1 : 0) + (ib ? 1 : 0) + (ic ? 1 : 0); if (n == 0) continue; if (n == 3) { list.Add((a, b, c, i)); continue; }
                // Cut at the near plane.
                var p = new[] { t.a, t.b, t.c }; var o = new List<Corner>(); for (int k = 0; k < 3; k++) { var s = p[k]; var e = p[(k + 1) % 3]; float zs = Vector3.Dot(s.at - v.eye, v.f) - .13f, ze = Vector3.Dot(e.at - v.eye, v.f) - .13f; if (zs > 0) o.Add(s); if (zs > 0 != ze > 0) o.Add(Mix(s, e, zs / (zs - ze))); } for (int k = 2; k < o.Count; k++) { v.Place(o[0].at, out a); v.Place(o[k - 1].at, out b); v.Place(o[k].at, out c); a.k = o[0]; b.k = o[k - 1]; c.k = o[k]; list.Add((a, b, c, i)); }
            }
            const int Bands = 24; Parallel.For(0, Bands, band =>
            {
                int top = band * H / Bands, end = (band + 1) * H / Bands; foreach (var (a, b, c, i) in list)
                {
                    float lo = Math.Min(a.y, Math.Min(b.y, c.y)), hi = Math.Max(a.y, Math.Max(b.y, c.y)); if (hi < top || lo > end) continue; float area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Math.Abs(area) < 1e-7f) continue; var t = tris[i]; bool front = area > 0;
                    // Only the side that faces outwards is there: Unity leaves the other one out. back: paint it red instead, to find wrong triangles.
                    if (!front && !back && t.mat != Mat.Plant) continue;
                    int x0 = Math.Max(0, (int)Math.Min(a.x, Math.Min(b.x, c.x))), x1 = Math.Min(W - 1, (int)Math.Max(a.x, Math.Max(b.x, c.x)) + 1), y0 = Math.Max(top, (int)lo), y1 = Math.Min(end - 1, (int)hi + 1);
                    var e1 = b.k.at - a.k.at; var e2 = c.k.at - a.k.at; float metres = Vector3.Cross(e1, e2).Length(), texels = Math.Abs((b.k.uv.X - a.k.uv.X) * (c.k.uv.Y - a.k.uv.Y) - (b.k.uv.Y - a.k.uv.Y) * (c.k.uv.X - a.k.uv.X)), dense = MathF.Sqrt(texels / Math.Max(metres, 1e-9f));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                    {
                        float px = x + .5f, py = y + .5f, w0 = ((b.x - px) * (c.y - py) - (b.y - py) * (c.x - px)) / area, w1 = ((c.x - px) * (a.y - py) - (c.y - py) * (a.x - px)) / area, w2 = 1 - w0 - w1; if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        float w = w0 * a.w + w1 * b.w + w2 * c.w, z = w * (t.mat == Mat.Mark ? 1.0012f : 1); int o = y * W + x; if (z <= v.depth[o]) continue; float q0 = w0 * a.w / w, q1 = w1 * b.w / w, q2 = w2 * c.w / w; var k = new Corner { at = a.k.at * q0 + b.k.at * q1 + c.k.at * q2, n = Vector3.Normalize(a.k.n * q0 + b.k.n * q1 + c.k.n * q2), c = a.k.c * q0 + b.k.c * q1 + c.k.c * q2, uv = a.k.uv * q0 + b.k.uv * q1 + c.k.uv * q2, own = a.k.own * q0 + b.k.own * q1 + c.k.own * q2 };
                        if (Paint(t, k, dense / (w * v.zoom), v, sun, way, dark, front, out var col)) { v.depth[o] = z; colour[o] = col; }
                    }
                }
                for (int y = top; y < end; y++) for (int x = 0; x < W; x++) { int o = y * W + x; if (v.depth[o] > 0) continue; var d = Vector3.Normalize(v.f * v.zoom + v.r * (x - W / 2f) + v.u * (H / 2f - y)); float t = Math.Clamp(d.Y * 2, 0, 1); colour[o] = dark ? new Vector3(.004f, .008f, .02f) * (1.3f - t) : Vector3.Lerp(new Vector3(.34f, .44f, .55f), new Vector3(.05f, .14f, .38f), MathF.Sqrt(t)); }
            });
            // Neon and lamps: light that is added.
            foreach (var g in glows)
            {
                if (!v.Place(g.a, out var a) || !v.Place(g.b, out var b)) continue; float reach = Math.Max(1.2f, g.reach * v.zoom * (a.w + b.w) / 2), power = dark ? 2.6f : .5f; int x0 = Math.Max(0, (int)(Math.Min(a.x, b.x) - reach)), x1 = Math.Min(W - 1, (int)(Math.Max(a.x, b.x) + reach)), y0 = Math.Max(0, (int)(Math.Min(a.y, b.y) - reach)), y1 = Math.Min(H - 1, (int)(Math.Max(a.y, b.y) + reach)); float dx = b.x - a.x, dy = b.y - a.y, l = Math.Max(1e-5f, dx * dx + dy * dy); var h2 = g.hue * g.hue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float t = Math.Clamp(((x - a.x) * dx + (y - a.y) * dy) / l, 0, 1), ex = x - a.x - dx * t, ey = y - a.y - dy * t, d = MathF.Sqrt(ex * ex + ey * ey) / reach; if (d > 1) continue; float z = a.w + (b.w - a.w) * t; if (z * 1.004f < v.depth[y * W + x]) continue; float soft = (1 - d) * (1 - d), core = Math.Clamp((.3f - d) / .13f, 0, 1); colour[y * W + x] += h2 * (power * (soft * .42f + core)) + new Vector3(core * power * .2f); }
            }
            var file = new byte[W * H * 3]; float exposure = dark ? 1.35f : 1.1f; for (int i = 0; i < W * H; i++) { float F(float c) { c = Math.Max(0, c * exposure); return Math.Min(1.12f * c * (5.35f * c + .186f) / (c * (5.35f * c + 1.59f) + .0243f), 1); } file[i * 3] = (byte)(F(colour[i].X) * 255); file[i * 3 + 1] = (byte)(F(colour[i].Y) * 255); file[i * 3 + 2] = (byte)(F(colour[i].Z) * 255); }
            return file;
        }
        static bool Paint(in Tri t, in Corner k, float step, View v, View sun, Vector3 way, bool dark, bool front, out Vector3 col)
        {
            col = default; if (!front && t.mat != Mat.Plant) { col = new Vector3(2, 0, 0); return true; } Vector3 c; float glow = 0; Vector4 p; float Lod(Tex x) => MathF.Log2(Math.Max(1e-3f, step * MathF.Sqrt((float)x.w * x.h))); var lit = Vector3.Zero;
            switch (t.mat)
            {
                case Mat.Road: c = new Vector3(.028f) * (1 + .25f * OpenMap.Bumps(k.at.X, k.at.Z, .7f, 3)); break;
                case Mat.Mark: if (Math.Abs(k.own.X) > k.own.Z || Math.Abs(k.own.Y) > k.own.W) return false; c = new Vector3(k.c.X, k.c.Y, k.c.Z) * .62f; c *= c; break;
                case Mat.Ground: { float a = Size[t.tile], b = Size[t.two]; var one = ground[t.tile].At(k.uv.X * a, k.uv.Y * a, MathF.Log2(Math.Max(1e-3f, step * a * 512))); var two = ground[t.two].At(k.uv.X * b, k.uv.Y * b, MathF.Log2(Math.Max(1e-3f, step * b * 512))); float m = Math.Clamp((k.c.Y + (two.Y - one.Y) * .55f - .32f) / .36f, 0, 1); var q = Vector4.Lerp(one, two, m); c = new Vector3(q.X, q.Y, q.Z) * (k.c.X / .7f); break; }
                case Mat.Town: p = day[t.tile].At(k.uv.X, k.uv.Y, Lod(day[t.tile])); c = new Vector3(p.X, p.Y, p.Z) * new Vector3(k.c.X, k.c.Y, k.c.Z); c = Vector3.Lerp(c, new Vector3(.10f, .16f, .24f) * (dark ? .05f : 2), p.W * .25f); if (dark) { var q = night[t.tile].At(k.uv.X, k.uv.Y, Lod(night[t.tile])); lit = new Vector3(q.X, q.Y, q.Z) * (t.tile == 10 ? 1.6f : .8f); } break;
                case Mat.Plant: p = plant.At(k.uv.X, k.uv.Y, Lod(plant) - .5f); if (p.W < .45f) return false; c = new Vector3(.03f, .07f, .012f) * (1.2f + 2 * p.Y); break;
                case Mat.Water: c = new Vector3(.03f, .10f, .14f); break;
                case Mat.Folk: c = new Vector3(k.c.X, k.c.Y, k.c.Z); break;
                default: { var x = t.mat == Mat.Side ? side : signs; p = x.At(k.uv.X, k.uv.Y, Lod(x) - .4f); c = new Vector3(p.X, p.Y, p.Z) * new Vector3(k.c.X, k.c.Y, k.c.Z); glow = k.own.X * (dark ? .4f : .1f) + k.own.Y * (dark ? 1.53f : .12f); break; }
            }
            var n = k.n; float shadow = 1; { sun.Place(k.at + n * .09f, out var s); int sx = (int)s.x, sy = (int)s.y; if (sx > 0 && sy > 0 && sx < sun.wide - 1 && sy < sun.high - 1) { float open = 0; for (int e = 0; e < 4; e++) if (s.w < sun.depth[(sy + (e >> 1)) * sun.wide + sx + (e & 1)] + .12f) open += .25f; shadow = open; } }
            float nl = t.mat == Mat.Plant ? .6f : Math.Max(0, Vector3.Dot(n, way)), up = n.Y * .5f + .5f; Vector3 light;
            if (dark) { float pool = .10f; light = new Vector3(.055f, .06f, .075f) * (.5f + up) + new Vector3(1, .85f, .62f) * (pool * (.4f + .6f * Math.Max(0, n.Y)) * 1.4f) + new Vector3(.10f, .11f, .14f) * nl * shadow; } else light = Vector3.Lerp(new Vector3(.155f, .145f, .13f), new Vector3(.27f, .31f, .40f), up) + new Vector3(1.95f, 1.80f, 1.55f) * (nl * shadow);
            col = c * light + c * glow + lit; float far = (k.at - v.eye).Length(), thick = 1 - MathF.Exp(-far * far * 1.44e-6f); if (!v.ortho) col = Vector3.Lerp(col, dark ? new Vector3(.012f, .018f, .03f) : new Vector3(.34f, .44f, .55f), thick); return true;
        }

        // --- What is there --------------------------------------------------------------------------------------
        static void Main(string[] a)
        {
            // look MAP PICTURES VIEWS OUT: each line of VIEWS is NAME NIGHT X Z HIGH TURN TILT FOV REACH WIDE HIGH_ BACK [Y]; straight down: TILT 90.
            var map = new OpenMap(File.ReadAllBytes(a[0])); map.Stand(); string dir = a[1]; side = new Tex(dir + "/trackside.raw"); signs = new Tex(dir + "/highway.raw"); plant = new Tex(dir + "/plants.raw"); var d0 = new Tex(dir + "/town_day.raw"); var n0 = new Tex(dir + "/town_night.raw"); var g0 = new Tex(dir + "/ground.raw"); for (int i = 0; i < 16; i++) { day[i] = new Tex(d0, i, 16); night[i] = new Tex(n0, i, 16); } for (int i = 0; i < 10; i++) ground[i] = new Tex(g0, i, 10);
            var st = new Stretch(); var land = new OpenLand(map); var g = new Shape<LandV>(); foreach (var line in File.ReadAllLines(a[2]))
            {
                var w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length < 9 || w[0][0] == '#') continue; float F(int i, float d = 0) => i < w.Length ? float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture) : d; bool dark = F(1) > 0; float x = F(2), z = F(3), turn = F(5) * MathF.PI / 180, tilt = F(6) * MathF.PI / 180, reach = F(8); tris.Clear(); glows.Clear(); plants.Clear(); sums.Clear(); var clock = System.Diagnostics.Stopwatch.StartNew();
                float Far(float mx, float mz, float half) { if (F(6) > 80) half += 130; float dx = Math.Max(0, Math.Abs(mx - x) - half), dz = Math.Max(0, Math.Abs(mz - z) - half); return MathF.Sqrt(dx * dx + dz * dz); }
                for (int cz = 0; cz < 16; cz++) for (int cx = 0; cx < 16; cx++) { float d = Far(cx * 128 - 960, cz * 128 - 960, 64); if (d > reach) continue; land.Square(cx, cz, d < 96 ? 2 : d < 260 ? 4 : 8, g); Land(g, Mat.Ground, "land"); st.Grow(map, cx, cz); All(st); }
                foreach (var r in map.roads) for (int i = 0; i < r.n - 1; i += 64) { int q = r.Wrap(i + 32); if (!r.closed) q = Math.Min(i + 32, r.n - 1); if (Far(r.x[q], r.z[q], 64) > reach) continue; if (r.Paved) { st.BuildOpen(map, r, i); All(st); } else { land.Trail(r, i, 2, g); Land(g, Mat.Ground, "trail"); } }
                foreach (var p in map.pads) if (Far(p.x, p.z, Math.Max(p.a, p.b)) < reach) { st.Place(map, p); All(st); } for (int cz = 0; cz < 8; cz++) for (int cx = 0; cx < 8; cx++) if (Far(cx * 256 - 896, cz * 256 - 896, 128) < reach) { st.Stand(map, cx, cz); All(st); }
                var eye = new Vector3(x, F(12, map.Height(x, z)) + F(4), z); var f = new Vector3(MathF.Sin(turn) * MathF.Cos(tilt), -MathF.Sin(tilt), MathF.Cos(turn) * MathF.Cos(tilt)); var flat = new Vector3(MathF.Sin(turn), 0, MathF.Cos(turn)); var right = new Vector3(flat.Z, 0, -flat.X); var v = new View { eye = eye, f = f, r = right, u = Vector3.Cross(f, right), wide = (int)F(9, 1280), high = (int)F(10, 720) }; v.zoom = v.high / 2f / MathF.Tan(F(7) * MathF.PI / 360);
                foreach (var (p0, p1) in plants) { var at = p0.at; if ((at - eye).Length() > reach) continue; var o = right; var up = new Vector3(0, 1, 0); Corner K(float ox, float oy, float u, float vv) => new Corner { at = at + o * ox + up * oy, n = up, uv = new Vector2(u, vv) }; var A = K(p0.own.X, p0.own.Y, p0.uv.X, p0.uv.Y); var B = K(p0.own.X, p1.own.Y, p0.uv.X, p1.uv.Y); var D = K(p1.own.X, p0.own.Y, p1.uv.X, p0.uv.Y); var E = K(p1.own.X, p1.own.Y, p1.uv.X, p1.uv.Y); tris.Add(new Tri { a = A, b = B, c = E, mat = Mat.Plant }); tris.Add(new Tri { a = A, b = E, c = D, mat = Mat.Plant }); }
                float sa = (dark ? 20 : 50) * MathF.PI / 180, se = (dark ? 62 : 41) * MathF.PI / 180; var way = new Vector3(MathF.Sin(sa) * MathF.Cos(se), MathF.Sin(se), MathF.Cos(sa) * MathF.Cos(se)); var mid = eye + flat * (F(6) > 60 ? 0 : 50); var sf = -way; var sr = Vector3.Normalize(new Vector3(sf.Z, 0, -sf.X)); var sun = new View { ortho = true, eye = mid - sf * 300, f = sf, r = sr, u = Vector3.Cross(sf, sr), wide = 4096, high = 4096, zoom = 4096 / Math.Min(360, reach * 1.6f) }; long built = clock.ElapsedMilliseconds;
                Shade(sun); var image = Draw(v, sun, way, dark, F(11) > 0); using (var o = File.Create($"{a[3]}/{w[0]}.ppm")) { o.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{v.wide} {v.high}\n255\n")); o.Write(image); } var say = new List<string>(); foreach (var q in sums) say.Add(q.Key + " " + q.Value); Console.WriteLine($"{w[0]}: built {built} ms, drawn {clock.ElapsedMilliseconds} ms, {string.Join(", ", say)}");
            }
        }
    }
}
