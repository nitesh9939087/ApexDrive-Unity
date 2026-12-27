using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

namespace ApexDrive
{
    /// <summary>
    /// The free city as numbers (World/city.bytes, made by Tools/sanfrancisco): downtown San Francisco, 1.7 by 1.7 km. x is east, z is north.
    /// Three fields say for each square metre how far the next kerb, wall and shore are; lanes with their followers lead the traffic.
    /// </summary>
    public sealed class City
    {
        public struct Thing { public Vector3 at; public float turn, size, own; }
        /// <summary>A lane from one junction to the next, or a way across a junction (inside: its number).</summary>
        public struct Path { public int first, count, inside, stop, phase, turn; public float length; public int[] next; }
        public struct Junction { public Vector2 at; public bool light; }
        public struct Ramp { public Vector2 at, way; public float length, half, high; }

        public readonly float X0, Z0, Kerb, Sea, MapSpan; public readonly Vector2 MapMid; public readonly int W, D; readonly sbyte[] kerb, land; readonly short[] wall; readonly float[] post;
        public readonly Path[] Paths; public readonly Vector2[] Points; public readonly float[] Along; public readonly Junction[] Junctions; public readonly Ramp[] Ramps; public readonly Dictionary<string, Thing[]> Things = new Dictionary<string, Thing[]>();
        const float Bucket = 24f, Block = 48f; readonly Dictionary<long, List<int>> posts = new Dictionary<long, List<int>>(), jumps = new Dictionary<long, List<int>>(), spots = new Dictionary<long, List<int>>();
        /// <summary>Places on the lanes, one every few metres: lane and way along it.</summary>
        public struct Spot { public int path; public float t; public Vector2 at, way; } public readonly Spot[] Spots;

        public City(byte[] file)
        {
            if (Encoding.ASCII.GetString(file, 0, 4) != "CTY2") throw new ArgumentException("not a city"); int at = 4;
            float[] Next() { int n = BitConverter.ToInt32(file, at); var v = new float[n]; Buffer.BlockCopy(file, at + 4, v, 0, n * 4); at += 4 + n * 4; return v; }
            var a = Next(); X0 = a[0]; Z0 = a[1]; W = (int)a[2]; D = (int)a[3]; Kerb = a[4]; MapMid = new Vector2(a[5], a[6]); MapSpan = a[7]; Sea = a[8]; int all = W * D;
            kerb = new sbyte[all]; Buffer.BlockCopy(file, at, kerb, 0, all); at += all; wall = new short[all]; Buffer.BlockCopy(file, at, wall, 0, all * 2); at += all * 2; land = new sbyte[all]; Buffer.BlockCopy(file, at, land, 0, all); at += all;
            var first = Next(); var p = Next(); Points = new Vector2[p.Length / 2]; for (int k = 0; k < Points.Length; k++) Points[k] = new Vector2(p[k * 2], p[k * 2 + 1]); var own = Next(); var nf = Next(); var next = Next(); Paths = new Path[first.Length - 1]; Along = new float[Points.Length]; var many = new List<Spot>();
            for (int k = 0; k < Paths.Length; k++)
            {
                ref var l = ref Paths[k]; l.first = (int)first[k]; l.count = (int)first[k + 1] - l.first; l.inside = (int)own[k * 4]; l.stop = (int)own[k * 4 + 1]; l.phase = (int)own[k * 4 + 2]; l.turn = (int)own[k * 4 + 3]; l.next = new int[(int)nf[k + 1] - (int)nf[k]]; for (int q = 0; q < l.next.Length; q++) l.next[q] = (int)next[(int)nf[k] + q];
                float s = 0; for (int q = 1; q < l.count; q++) { s += Vector2.Distance(Points[l.first + q - 1], Points[l.first + q]); Along[l.first + q] = s; } l.length = s;
                for (float t = 2; t < s - 1; t += 6) { At(k, t, out var o, out var w); long key = Key(o.X, o.Y, Block); if (!spots.TryGetValue(key, out var f)) spots[key] = f = new List<int>(16); f.Add(many.Count); many.Add(new Spot { path = k, t = t, at = o, way = w }); }
            }
            Spots = many.ToArray(); var j = Next(); Junctions = new Junction[j.Length / 3]; for (int k = 0; k < Junctions.Length; k++) Junctions[k] = new Junction { at = new Vector2(j[k * 3], j[k * 3 + 1]), light = j[k * 3 + 2] > 0 };
            post = Next(); for (int k = 0; k < post.Length / 3; k++) Put(posts, post[k * 3], post[k * 3 + 1], k);
            int kinds = BitConverter.ToInt32(file, at); at += 4;
            for (int k = 0; k < kinds; k++) { int n = BitConverter.ToInt32(file, at); string name = Encoding.ASCII.GetString(file, at + 4, n); at += 4 + n; var t = Next(); var l = new Thing[t.Length / 6]; for (int i = 0; i < l.Length; i++) { int o = i * 6; l[i] = new Thing { at = new Vector3(t[o], t[o + 1], t[o + 2]), turn = t[o + 3], size = t[o + 4], own = t[o + 5] }; } Things[name] = l; }
            var r = Things.TryGetValue("ramp", out var rs) ? rs : Array.Empty<Thing>(); Ramps = new Ramp[r.Length]; for (int k = 0; k < r.Length; k++) { Ramps[k] = new Ramp { at = new Vector2(r[k].at.X, r[k].at.Z), way = new Vector2(MathF.Sin(r[k].turn), MathF.Cos(r[k].turn)), length = 9 * r[k].size, half = 3 * r[k].size, high = 1.75f * r[k].size }; Put(jumps, Ramps[k].at.X, Ramps[k].at.Y, k); }
        }
        static long Key(float x, float z, float size = Bucket) => ((long)Math.Floor(x / size) << 32) ^ (uint)(int)Math.Floor(z / size);
        static void Put(Dictionary<long, List<int>> to, float x, float z, int k) { long key = Key(x, z); if (!to.TryGetValue(key, out var l)) to[key] = l = new List<int>(4); l.Add(k); }

        // --- The fields: a number for the middle of each square metre, in between even ---------------------------------------------
        int Cell(float x, float z, out float u, out float v) { x = Math.Clamp(x - X0 - .5f, 0, W - 1.01f); z = Math.Clamp(z - Z0 - .5f, 0, D - 1.01f); int i = (int)x, j = (int)z; u = x - i; v = z - j; return j * W + i; }
        /// <summary>How far a place lies on the pavement, seen from the kerb; below 0 on a road. Exact within 3 m.</summary>
        public float Inside(float x, float z) { int k = Cell(x, z, out float u, out float v); return ((kerb[k] * (1 - u) + kerb[k + 1] * u) * (1 - v) + (kerb[k + W] * (1 - u) + kerb[k + W + 1] * u) * v) * .025f; }
        /// <summary>How deep a place lies in a wall, below 0 outside. Exact within 8 m.</summary>
        public float Wall(float x, float z) { int k = Cell(x, z, out float u, out float v); return ((wall[k] * (1 - u) + wall[k + 1] * u) * (1 - v) + (wall[k + W] * (1 - u) + wall[k + W + 1] * u) * v) * .001f; }
        /// <summary>Metres to the shore, below 0 on land. Exact within 8 m.</summary>
        public float Outside(float x, float z) { int k = Cell(x, z, out float u, out float v); return -((land[k] * (1 - u) + land[k + 1] * u) * (1 - v) + (land[k + W] * (1 - u) + land[k + W + 1] * u) * v) / 15; }

        /// <summary>Height of the ground without kerbs: the city is flat but for its ramps.</summary>
        public float Level(float x, float z)
        {
            float h = 0; if (Ramps.Length > 0) for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) if (jumps.TryGetValue(Key(x + a * 7, z + b * 7), out var l)) foreach (int k in l) { ref var r = ref Ramps[k]; float dx = x - r.at.X, dz = z - r.at.Y, f = dx * r.way.X + dz * r.way.Y + r.length * .5f, s = Math.Abs(dx * r.way.Y - dz * r.way.X); if (f <= 0 || f > r.length || s > r.half) continue; f /= r.length; h = Math.Max(h, r.high * f * (.45f + .55f * f) * Math.Min(1, (r.half - s) / .5f)); }
            return h;
        }
        public float Height(float x, float z) { if (Outside(x, z) > .6f) return -9; float e = Inside(x, z), l = Level(x, z); return l > 0 ? Math.Max(l, e <= 0 ? 0 : Kerb) : e <= 0 ? 0 : Kerb * Math.Min(1, e / .34f); }
        public Surface On(float x, float z) => Inside(x, z) > .1f ? Surface.Paint : Surface.Road;
        public void Ground(float x, float z, out float height, out Vector3 normal, out Surface surface)
        {
            float e = Inside(x, z); height = Height(x, z); surface = e > .1f ? Surface.Paint : Surface.Road; if (height > -1) height += .0016f * MathF.Sin(x * .83f + z * .9f) + .0012f * MathF.Sin(z * 1.91f - x * 1.7f + 1) + .002f * MathF.Sin(z * .237f + x * .31f + 2);
            const float d = .3f; normal = Ramps.Length == 0 ? Vector3.UnitY : Vector3.Normalize(new Vector3(Level(x - d, z) - Level(x + d, z), 2 * d, Level(x, z - d) - Level(x, z + d))); if (normal.Y < .7f) normal = Vector3.UnitY;
        }
        /// <summary>Is this place in a house, or closer to it than margin?</summary>
        public bool Solid(Vector3 p, float margin) => p.Y < 6 && Wall(p.X, p.Z) > -margin;

        // Corners, the sides between them, and the middle: a narrow piece of wall must not get in between.
        static readonly Vector2[] Rim = { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, .36f), new Vector2(1, .36f), new Vector2(-1, -.36f), new Vector2(1, -.36f), new Vector2(0, 1), new Vector2(0, -1), new Vector2(-1, .68f), new Vector2(1, .68f), new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, .5f), new Vector2(0, 0), new Vector2(0, -.5f) };
        /// <summary>What a car's outline touches: up to a few places with the way out and how deep it is in.</summary>
        public int Touch(Vector3 middle, Vector3 right, Vector3 ahead, float halfWidth, float nose, float tail, Span<Vector3> at, Span<Vector3> way, Span<float> deep)
        {
            int n = 0; float reach = Math.Max(nose, -tail) + 1.2f; var r = Vector3.Normalize(new Vector3(right.X, 0, right.Z)); var f = new Vector3(-r.Z, 0, r.X); if (Vector3.Dot(f, ahead) < 0) f = -f;
            if (middle.Y < 7 && Wall(middle.X, middle.Z) > -reach - 1)
            {
                // Corners first, then the sides between them, so a house's corner cannot slip in.
                float mid = (nose + tail) * .5f, half = (nose - tail) * .5f; for (int k = 0; k < Rim.Length && n < at.Length; k++)
                {
                    float a = Rim[k].X, b = Rim[k].Y; var p = middle + r * (a * halfWidth) + f * (mid + b * half); float d = Wall(p.X, p.Z); if (d <= 0) continue;
                    const float e = .7f; var g = new Vector3(Wall(p.X - e, p.Z) - Wall(p.X + e, p.Z), 0, Wall(p.X, p.Z - e) - Wall(p.X, p.Z + e)); float l = g.Length(); if (l < .05f) { g = middle - p; g.Y = 0; l = g.Length(); if (l < .01f) continue; } at[n] = p; way[n] = g / l; deep[n++] = d;
                }
            }
            // The high end of a ramp, met from behind.
            if (Ramps.Length > 0) for (int k = 0; k < 4 && n < at.Length; k++) { var p = middle + r * ((k & 1) == 0 ? -halfWidth : halfWidth) + f * (k < 2 ? nose : tail); float up = Level(p.X, p.Z) - p.Y; if (up < .5f || Level(middle.X, middle.Z) > .3f) continue; const float e = .6f; var g = new Vector3(Level(p.X - e, p.Z) - Level(p.X + e, p.Z), 0, Level(p.X, p.Z - e) - Level(p.X, p.Z + e)); float l = g.Length(); if (l < .1f) continue; at[n] = p; way[n] = g / l; deep[n++] = .12f; }
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    if (posts.TryGetValue(Key(middle.X + a * Bucket * .5f, middle.Z + b * Bucket * .5f), out var l)) for (int k = 0; k < l.Count && n < at.Length; k++) { int o = l[k] * 3; float dx = post[o] - middle.X, dz = post[o + 1] - middle.Z; if (dx * dx + dz * dz < reach * reach && !Seen(at, n, post[o], post[o + 1])) n = Point(post[o], post[o + 1], post[o + 2], middle, r, f, halfWidth, nose, tail, at, way, deep, n); }
            return n;
        }
        static bool Seen(Span<Vector3> at, int n, float x, float z) { for (int k = 0; k < n; k++) if (Math.Abs(at[k].X - x) < .1f && Math.Abs(at[k].Z - z) < .1f) return true; return false; }
        static int Point(float x, float z, float radius, Vector3 middle, Vector3 r, Vector3 f, float half, float nose, float tail, Span<Vector3> at, Span<Vector3> way, Span<float> deep, int n)
        {
            var d = new Vector3(x - middle.X, 0, z - middle.Z); float a = Vector3.Dot(d, r), b = Vector3.Dot(d, f), ca = Math.Clamp(a, -half, half), cb = Math.Clamp(b, tail, nose), ga = a - ca, gb = b - cb, g2 = ga * ga + gb * gb; if (g2 > radius * radius) return n;
            Vector3 w; float o;
            if (g2 > 1e-8f) { float g = MathF.Sqrt(g2); w = -(r * ga + f * gb) / g; o = radius - g; }
            else { float side = half - Math.Abs(a), front = nose - b, back = b - tail; if (side < front && side < back) { w = r * -Math.Sign(a); o = side + radius; } else if (front < back) { w = -f; o = front + radius; } else { w = f; o = back + radius; } }
            at[n] = new Vector3(x, middle.Y + .4f, z); way[n] = w; deep[n] = o; return n + 1;
        }

        // --- Lanes -------------------------------------------------------------------------------------------------------------------
        /// <summary>The place t metres along a lane and the way it runs there.</summary>
        public void At(int path, float t, out Vector2 at, out Vector2 way)
        {
            ref var l = ref Paths[path]; int k = l.first, end = l.first + l.count - 2; while (k < end && Along[k + 1] < t) k++; var a = Points[k]; var b = Points[k + 1]; float len = Along[k + 1] - Along[k]; way = len > 1e-4f ? (b - a) / len : new Vector2(0, 1); at = a + way * (t - Along[k]);
        }
        public IEnumerable<int> Near(float x, float z, int rings) { for (int a = -rings; a <= rings; a++) for (int b = -rings; b <= rings; b++) if (spots.TryGetValue(Key(x + a * Block, z + b * Block, Block), out var l)) foreach (int k in l) yield return k; }
        /// <summary>The nearest place on a lane that leads about where heading points; -1: none near.</summary>
        public int Nearest(float x, float z, float heading, float care = 6)
        {
            float best = 1e9f; int found = -1; var h = new Vector2(MathF.Sin(heading), MathF.Cos(heading)); for (int rings = 1; rings < 9 && found < 0; rings = rings * 2 + 1) foreach (int k in Near(x, z, rings)) { ref var s = ref Spots[k]; float d = Vector2.Distance(s.at, new Vector2(x, z)) + (1 - Vector2.Dot(s.way, h)) * care + (Paths[s.path].inside >= 0 ? 9 : 0); if (d < best) { best = d; found = k; } } return found;
        }
        /// <summary>The nearest place in a lane, and the way the traffic goes there.</summary>
        public void Lane(float x, float z, float heading, out Vector3 at, out float turn)
        {
            int k = Nearest(x, z, heading); if (k < 0) k = 0; ref var s = ref Spots[k]; float t = Math.Clamp(s.t + Vector2.Dot(new Vector2(x, z) - s.at, s.way), 1, Paths[s.path].length - 1); At(s.path, t, out var p, out var w); at = new Vector3(p.X, Height(p.X, p.Y), p.Y); turn = MathF.Atan2(w.X, w.Y);
        }
    }
}
