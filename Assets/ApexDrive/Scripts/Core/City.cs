using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace ApexDrive
{
    /// <summary>
    /// The free city as numbers (World/city.bytes, made by Tools/city.py with the sums of Tools/plan.py): its avenues and streets,
    /// hills, houses and posts. x is east, z is north. Everything that a wheel, a car body or the traffic asks about the ground.
    /// </summary>
    public sealed class City
    {
        public struct Thing { public Vector3 at; public float turn, size, own; }
        /// <summary>Where an avenue and a street meet. arms: north, south, east, west.</summary>
        public struct Crossing { public int i, j; public bool light, north, south, east, west; public Vector3 at; }

        public readonly float HalfX, HalfZ, Round, Loop, Walk, Kerb, Corner, Ramp, Quay, Sea;
        public readonly float[] X, Z, WideX, WideZ; readonly float[] node, avenue, street, cell, first, box, post; public readonly Crossing[] Crossings;
        public readonly Vector2[] Shore; public readonly float[] ShoreAt; public readonly Dictionary<string, Thing[]> Things = new Dictionary<string, Thing[]>();
        static readonly string[] Names = { "lamp", "lamp2", "light", "tree", "tree2", "palm", "hydrant", "bin", "bench", "stop", "parked", "planter" };
        const float Bucket = 24f; readonly Dictionary<long, List<int>> near = new Dictionary<long, List<int>>(); readonly int NX, NZ;

        public City(byte[] file)
        {
            if (Encoding.ASCII.GetString(file, 0, 4) != "CTY1") throw new ArgumentException("not a city"); int at = 4;
            float[] Next() { int n = BitConverter.ToInt32(file, at); var v = new float[n]; Buffer.BlockCopy(file, at + 4, v, 0, n * 4); at += 4 + n * 4; return v; }
            var a = Next(); HalfX = a[0]; HalfZ = a[1]; Round = a[2]; Loop = a[3]; Walk = a[4]; Kerb = a[5]; Corner = a[6]; Ramp = a[7]; Quay = a[8]; Sea = a[9];
            X = Next(); Z = Next(); WideX = Next(); WideZ = Next(); NX = X.Length; NZ = Z.Length; node = Next(); avenue = Next(); street = Next(); cell = Next(); first = Next(); box = Next(); post = Next();
            var c = Next(); Crossings = new Crossing[c.Length / 7]; for (int k = 0; k < Crossings.Length; k++) { int o = k * 7; int i = (int)c[o], j = (int)c[o + 1]; Crossings[k] = new Crossing { i = i, j = j, light = c[o + 2] > 0, north = c[o + 3] > 0, south = c[o + 4] > 0, east = c[o + 5] > 0, west = c[o + 6] > 0, at = new Vector3(X[i], node[i * NZ + j], Z[j]) }; }
            var s = Next(); Shore = new Vector2[s.Length / 2]; for (int k = 0; k < Shore.Length; k++) Shore[k] = new Vector2(s[k * 2], s[k * 2 + 1]); ShoreAt = Next();
            int kinds = BitConverter.ToInt32(file, at); at += 4;
            for (int k = 0; k < kinds; k++) { var t = Next(); var all = new Thing[t.Length / 6]; for (int i = 0; i < all.Length; i++) { int o = i * 6; all[i] = new Thing { at = new Vector3(t[o], t[o + 1], t[o + 2]), turn = t[o + 3], size = t[o + 4], own = t[o + 5] }; } Things[Names[k]] = all; }
            for (int k = 0; k < post.Length / 3; k++) { long key = Key(post[k * 3], post[k * 3 + 1]); if (!near.TryGetValue(key, out var l)) near[key] = l = new List<int>(4); l.Add(k); }
        }
        static long Key(float x, float z) => ((long)Math.Floor(x / Bucket) << 32) ^ (uint)(int)Math.Floor(z / Bucket);

        public bool Avenue(int i, int j) => i <= 0 || i >= NX - 1 || j >= 0 && j < NZ - 1 && avenue[i * (NZ - 1) + j] > 0;
        public bool Street(int i, int j) => j <= 0 || j >= NZ - 1 || i >= 0 && i < NX - 1 && street[i * NZ + j] > 0;
        public float Node(int i, int j) => node[i * NZ + j];
        public int CellX(float x) => Find(X, x); public int CellZ(float z) => Find(Z, z);
        static int Find(float[] a, float v) { int lo = 0, hi = a.Length - 1; while (hi - lo > 1) { int m = (lo + hi) / 2; if (a[m] <= v) lo = m; else hi = m; } return lo; }

        float Climb(float d, float L, float a, float b)
        {
            float M = L - a - b, u = Math.Clamp(d - a, 0, M), r = Math.Min(Ramp, M * .45f), s = 1 / (M - r); return u < r ? s * u * u / (2 * r) : u > M - r ? 1 - s * (M - u) * (M - u) / (2 * r) : s * (u - r / 2);
        }
        /// <summary>Height of the ground without kerbs.</summary>
        public float Level(float x, float z)
        {
            int i = Find(X, x), j = Find(Z, z); float p = Climb(x - X[i], X[i + 1] - X[i], WideX[i] + Corner, WideX[i + 1] + Corner), q = Climb(z - Z[j], Z[j + 1] - Z[j], WideZ[j] + Corner, WideZ[j + 1] + Corner);
            float a = Node(i, j) + (Node(i + 1, j) - Node(i, j)) * p, b = Node(i, j + 1) + (Node(i + 1, j + 1) - Node(i, j + 1)) * p; return a + (b - a) * q;
        }
        /// <summary>Distance to the middle line of Harbour Drive, below 0 on the city's side.</summary>
        public float Outside(float x, float z)
        {
            float qx = Math.Abs(x) - (HalfX - Round), qz = Math.Abs(z) - (HalfZ - Round), a = Math.Max(qx, 0), b = Math.Max(qz, 0); return MathF.Sqrt(a * a + b * b) + Math.Min(Math.Max(qx, qz), 0) - Round;
        }
        /// <summary>How far a place lies inside a block, seen from the kerb; below 0 on a road.</summary>
        public float Inside(float x, float z)
        {
            float d = Outside(x, z); if (d > -Loop) return d - Loop; int i = Find(X, x), j = Find(Z, z); const float Far = 999;
            float ex = Math.Min(i > 0 && Avenue(i, j) ? x - X[i] - WideX[i] : Far, i + 1 < NX - 1 && Avenue(i + 1, j) ? X[i + 1] - WideX[i + 1] - x : Far), ez = Math.Min(j > 0 && Street(i, j) ? z - Z[j] - WideZ[j] : Far, j + 1 < NZ - 1 && Street(i, j + 1) ? Z[j + 1] - WideZ[j + 1] - z : Far), el = -d - Loop;
            float a = Math.Min(Math.Min(ex, ez), el), b = ex + ez + el - a - Math.Max(Math.Max(ex, ez), el);   // the nearest two edges make the corner
            if (a < Corner && b < Corner) { float u = Corner - a, w = Corner - b; return Corner - MathF.Sqrt(u * u + w * w); } return a;
        }
        public Surface On(float x, float z) => Inside(x, z) > .1f ? Surface.Paint : Surface.Road;
        public float Height(float x, float z) { float e = Inside(x, z); return Level(x, z) + (e <= 0 ? 0 : Kerb * Math.Min(1, e / .34f)); }
        public void Ground(float x, float z, out float height, out Vector3 normal, out Surface surface)
        {
            float e = Inside(x, z); height = Level(x, z) + (e <= 0 ? 0 : Kerb * Math.Min(1, e / .34f)); surface = e > .1f ? Surface.Paint : Surface.Road; const float d = .3f;
            height += .0016f * MathF.Sin(x * .83f + z * .9f) + .0012f * MathF.Sin(z * 1.91f - x * 1.7f + 1) + .002f * MathF.Sin(z * .237f + x * .31f + 2);
            normal = Vector3.Normalize(new Vector3(Level(x - d, z) - Level(x + d, z), 2 * d, Level(x, z - d) - Level(x, z + d)));
        }

        /// <summary>Is this place in a house, or closer to it than margin?</summary>
        public bool Solid(Vector3 p, float margin)
        {
            int b = (int)cell[Find(X, p.X) * (NZ - 1) + Find(Z, p.Z)]; if (b < 0) return false; for (int k = (int)first[b] * 5; k < (int)first[b + 1] * 5; k += 5) if (p.X > box[k] - margin && p.X < box[k + 2] + margin && p.Z > box[k + 1] - margin && p.Z < box[k + 3] + margin && p.Y < box[k + 4] + margin) return true; return false;
        }

        /// <summary>What a car's outline touches: up to a few places with the way out and how deep it is in.</summary>
        public int Touch(Vector3 middle, Vector3 right, Vector3 ahead, float halfWidth, float nose, float tail, Span<Vector3> at, Span<Vector3> way, Span<float> deep)
        {
            int n = 0; float reach = Math.Max(nose, -tail) + 1.2f; var r = Vector3.Normalize(new Vector3(right.X, 0, right.Z)); var f = new Vector3(-r.Z, 0, r.X); if (Vector3.Dot(f, ahead) < 0) f = -f;
            // The railing at the sea.
            for (int k = 0; k < 4 && Outside(middle.X, middle.Z) > Loop + Quay - reach - 2; k++)
            {
                var p = middle + r * ((k & 1) == 0 ? -halfWidth : halfWidth) + f * (k < 2 ? nose : tail); float over = Outside(p.X, p.Z) - (Loop + Quay - .05f); if (over <= 0 || n >= at.Length) continue;
                const float e = .5f; var g = new Vector3(Outside(p.X + e, p.Z) - Outside(p.X - e, p.Z), 0, Outside(p.X, p.Z + e) - Outside(p.X, p.Z - e)); at[n] = p; way[n] = -Vector3.Normalize(g); deep[n++] = over;
            }
            int i0 = Find(X, middle.X - reach), i1 = Find(X, middle.X + reach), j0 = Find(Z, middle.Z - reach), j1 = Find(Z, middle.Z + reach); int last = -1, before = -1, third = -1;
            for (int i = i0; i <= i1; i++) for (int j = j0; j <= j1; j++)
                {
                    int b = (int)cell[i * (NZ - 1) + j]; if (b < 0 || b == last || b == before || b == third) continue; third = before; before = last; last = b;
                    for (int k = (int)first[b]; k < (int)first[b + 1]; k++)
                    {
                        float x0 = box[k * 5], z0 = box[k * 5 + 1], x1 = box[k * 5 + 2], z1 = box[k * 5 + 3]; if (middle.X < x0 - reach || middle.X > x1 + reach || middle.Z < z0 - reach || middle.Z > z1 + reach || middle.Y > box[k * 5 + 4]) continue;
                        // Corners of the car in the house.
                        for (int c = 0; c < 4 && n < at.Length; c++)
                        {
                            var p = middle + r * ((c & 1) == 0 ? -halfWidth : halfWidth) + f * (c < 2 ? nose : tail); float a = p.X - x0, d = x1 - p.X, q = p.Z - z0, t = z1 - p.Z; if (a <= 0 || d <= 0 || q <= 0 || t <= 0) continue;
                            // Out through the wall that lies nearest to the middle of the car.
                            Vector3 w; float o; float mx = middle.X < x0 ? a : middle.X > x1 ? d : 1e9f, mz = middle.Z < z0 ? q : middle.Z > z1 ? t : 1e9f; if (mx > 1e8f && mz > 1e8f) { mx = Math.Min(a, d); mz = Math.Min(q, t); }
                            if (mx < mz) { o = mx; w = new Vector3(a < d ? -1 : 1, 0, 0); if (middle.X < x0) w.X = -1; else if (middle.X > x1) w.X = 1; } else { o = mz; w = new Vector3(0, 0, q < t ? -1 : 1); if (middle.Z < z0) w.Z = -1; else if (middle.Z > z1) w.Z = 1; }
                            at[n] = p; way[n] = w; deep[n++] = o;
                        }
                        // Corners of the house in the car.
                        for (int c = 0; c < 4 && n < at.Length; c++) n = Point((c & 1) == 0 ? x0 : x1, c < 2 ? z0 : z1, .02f, middle, r, f, halfWidth, nose, tail, at, way, deep, n);
                    }
                }
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    if (near.TryGetValue(Key(middle.X + a * Bucket * .5f, middle.Z + b * Bucket * .5f), out var l)) for (int k = 0; k < l.Count && n < at.Length; k++) { int o = l[k] * 3; float dx = post[o] - middle.X, dz = post[o + 1] - middle.Z; if (dx * dx + dz * dz < reach * reach && !Seen(at, n, post[o], post[o + 1])) n = Point(post[o], post[o + 1], post[o + 2], middle, r, f, halfWidth, nose, tail, at, way, deep, n); }
            return n;
        }
        static bool Seen(Span<Vector3> at, int n, float x, float z) { for (int k = 0; k < n; k++) if (Math.Abs(at[k].X - x) < .5f && Math.Abs(at[k].Z - z) < .5f) return true; return false; }
        static int Point(float x, float z, float radius, Vector3 middle, Vector3 r, Vector3 f, float half, float nose, float tail, Span<Vector3> at, Span<Vector3> way, Span<float> deep, int n)
        {
            var d = new Vector3(x - middle.X, 0, z - middle.Z); float a = Vector3.Dot(d, r), b = Vector3.Dot(d, f), ca = Math.Clamp(a, -half, half), cb = Math.Clamp(b, tail, nose), ga = a - ca, gb = b - cb, g2 = ga * ga + gb * gb; if (g2 > radius * radius) return n;
            Vector3 w; float o;
            if (g2 > 1e-8f) { float g = MathF.Sqrt(g2); w = -(r * ga + f * gb) / g; o = radius - g; }
            else { float side = half - Math.Abs(a), front = nose - b, back = b - tail; if (side < front && side < back) { w = r * -Math.Sign(a); o = side + radius; } else if (front < back) { w = -f; o = front + radius; } else { w = f; o = back + radius; } }
            at[n] = new Vector3(x, middle.Y + .4f, z); way[n] = w; deep[n] = o; return n + 1;
        }

        /// <summary>The nearest place in a lane, and the way the traffic goes there.</summary>
        public void Lane(float x, float z, float heading, out Vector3 at, out float turn)
        {
            float d = Outside(x, z); int i = Find(X, x), j = Find(Z, z); float best = 1e9f; at = new Vector3(x, 0, z); turn = heading;
            if (d > -40)
            {
                int k = 0; for (int q = 0; q < Shore.Length; q++) { float a = (Shore[q].X - x) * (Shore[q].X - x) + (Shore[q].Y - z) * (Shore[q].Y - z); if (a < best) { best = a; k = q; } } var p = Shore[k]; var o = Shore[(k + 1) % Shore.Length]; var h = Vector2.Normalize(o - p); float way = MathF.Atan2(h.X, h.Y);
                if (MathF.Cos(way - heading) < 0) { h = -h; way += MathF.PI; } var side = new Vector2(h.Y, -h.X) * (Loop * .5f); best = MathF.Sqrt(best); at = new Vector3(p.X + side.X, 0, p.Y + side.Y); turn = way;
            }
            for (int a = i; a <= i + 1; a++) { if (a <= 0 || a >= NX - 1 || !Avenue(a, j)) continue; float o = Math.Abs(x - X[a]); if (o >= best) continue; best = o; bool north = MathF.Cos(heading) >= 0; at = new Vector3(X[a] + (north ? 1 : -1) * Math.Min(WideX[a] * .5f, 3.6f), 0, z); turn = north ? 0 : MathF.PI; }
            for (int a = j; a <= j + 1; a++) { if (a <= 0 || a >= NZ - 1 || !Street(i, a)) continue; float o = Math.Abs(z - Z[a]); if (o >= best) continue; best = o; bool east = MathF.Sin(heading) >= 0; at = new Vector3(x, 0, Z[a] + (east ? -1 : 1) * Math.Min(WideZ[a] * .5f, 3.6f)); turn = east ? MathF.PI / 2 : -MathF.PI / 2; }
            at.Y = Height(at.X, at.Z);
        }
    }
}
