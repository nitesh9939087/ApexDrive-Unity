using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace ApexDrive
{
    /// <summary>What a road of the open world is.</summary>
    public enum RoadKind { Highway, Street, Trail, Gravel }

    /// <summary>
    /// The open world as numbers (World/open.bytes, made by Tools/open/world.py): the land as a grid of heights, all roads as rows every two metres,
    /// the river, and what stands where. One function tells how high the ground is at a place, <see cref="Ground"/>: the wheels drive on it and all shapes are
    /// made from it, so that a wheel stands exactly in the hole that one sees. Metres: x east, z north, y up.
    /// Only plain C#: tests and tools run it without Unity.
    /// </summary>
    public sealed class OpenMap
    {
        public const float Half = 1024, Sea = -1.6f; public const int Bridge = 1, Lamps = 2, RailLeft = 4, RailRight = 8, Pave = 32;   // Pave: a pavement on both sides, so many metres wide
        public const float Pavement = 4.9f;

        public sealed class Road
        {
            public string name; public RoadKind kind; public bool closed; public int n; public float half; public int number;
            public float[] x, y, z, hx, hz, bank, bend, den; public byte[] flags;
            public bool Paved => kind == RoadKind.Highway || kind == RoadKind.Street;
            public int Wrap(int i) => closed ? ((i % n) + n) % n : Math.Clamp(i, 0, n - 1);
            public Vector3 At(int i, float side, float up = 0) { i = Wrap(i); return new Vector3(x[i] + hz[i] * side, y[i] - bank[i] * Math.Clamp(side, -11, 11) + up, z[i] - hx[i] * side); }
            public Vector3 Ahead(int i) { i = Wrap(i); return new Vector3(hx[i], 0, hz[i]); }
        }
        public struct Pad { public string name; public float x, z, a, b, y; }
        /// <summary>A pit of mud: half sizes, turn in radians, how deep.</summary>
        public struct Pit { public float x, z, a, b, turn, deep; }
        /// <summary>A ramp: where it begins, the way one jumps, how long, wide and high it is.</summary>
        public struct Ramp { public float x, z, way, length, wide, high, foot; }
        public struct Trap { public string name; public float x, z, way, wide; }
        public struct Zone { public string name; public float x, z, way; }
        public struct House { public float x, z, way, wide, deep; public int floors, kind; }
        /// <summary>Where drifting counts: a pad, or a piece of a road.</summary>
        public struct Drift { public string name; public int road, from, to; public float x, z, a, b; }

        public readonly List<Road> roads = new List<Road>(); public readonly List<Pad> pads = new List<Pad>(); public readonly List<Pit> pits = new List<Pit>(); public readonly List<Ramp> ramps = new List<Ramp>(); public readonly List<Trap> traps = new List<Trap>(); public readonly List<Zone> zones = new List<Zone>(); public readonly List<House> houses = new List<House>(); public readonly List<Drift> drifts = new List<Drift>();
        public readonly float[] rx, ry, rz, rw;                    // the river: its middle, the height of its water, half its width
        Places places; Fittings fittings; Signals signals; /// <summary>Where something can be done: pumps, garage, police and so on.</summary>
        public Places Places => places ??= new Places(this);
        /// <summary>What stands in the streets: parked cars, benches, bus stops, boards.</summary>
        public Fittings Fittings => fittings ??= new Fittings(this);
        /// <summary>The traffic lights of the town.</summary>
        public Signals Signals => signals ??= new Signals(this);
        readonly ushort[] high; readonly byte[] kind, wood; readonly int n, m; readonly float cell, low, step;

        public OpenMap(byte[] file)
        {
            var r = new BinaryReader(new MemoryStream(file)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "OPN1") throw new ArgumentException("not an open world");
            string S() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); float F() => r.ReadSingle(); int I() => r.ReadInt32();
            n = I(); cell = F(); low = F(); step = F(); high = new ushort[n * n]; Buffer.BlockCopy(r.ReadBytes(n * n * 2), 0, high, 0, n * n * 2); kind = r.ReadBytes(n * n); m = n / 2 + 1; wood = r.ReadBytes(m * m);
            for (int k = I(); k > 0; k--)
            {
                var o = new Road { name = S(), kind = (RoadKind)I(), closed = I() == 1, n = I(), half = F(), number = roads.Count }; var v = new float[o.n * 8]; Buffer.BlockCopy(r.ReadBytes(v.Length * 4), 0, v, 0, v.Length * 4); float[] Col(int c) { var q = new float[o.n]; for (int i = 0; i < o.n; i++) q[i] = v[i * 8 + c]; return q; }
                o.x = Col(0); o.y = Col(1); o.z = Col(2); o.hx = Col(3); o.hz = Col(4); o.bank = Col(5); o.bend = Col(6); o.den = Col(7); o.flags = r.ReadBytes(o.n); roads.Add(o);
            }
            { int k = I(); var v = new float[k * 4]; Buffer.BlockCopy(r.ReadBytes(k * 16), 0, v, 0, k * 16); rx = new float[k]; ry = new float[k]; rz = new float[k]; rw = new float[k]; for (int i = 0; i < k; i++) { rx[i] = v[i * 4]; ry[i] = v[i * 4 + 1]; rz[i] = v[i * 4 + 2]; rw[i] = v[i * 4 + 3]; } }
            for (int k = I(); k > 0; k--) pads.Add(new Pad { name = S(), x = F(), z = F(), a = F(), b = F(), y = F() });
            for (int k = I(); k > 0; k--) pits.Add(new Pit { x = F(), z = F(), a = F(), b = F(), turn = F() * MathF.PI / 180, deep = F() });
            for (int k = I(); k > 0; k--) ramps.Add(new Ramp { x = F(), z = F(), way = F() * MathF.PI / 180, length = F(), wide = F(), high = F() });
            for (int k = I(); k > 0; k--) traps.Add(new Trap { name = S(), x = F(), z = F(), way = F() * MathF.PI / 180, wide = F() });
            for (int k = I(); k > 0; k--) zones.Add(new Zone { name = S(), x = F(), z = F(), way = F() * MathF.PI / 180 });
            for (int k = I(); k > 0; k--) houses.Add(new House { x = F(), z = F(), way = F() * MathF.PI / 180, wide = F(), deep = F(), floors = (int)F(), kind = (int)F() });
            for (int k = I(); k > 0; k--) drifts.Add(new Drift { name = S(), road = I(), from = (int)F(), to = (int)F(), a = F(), b = F() });
            for (int k = 0; k < drifts.Count; k++) { var d = drifts[k]; if (d.road < 0) { d.x = d.from; d.z = d.to; drifts[k] = d; } }
            Places.Lay(this); Index(); Join(); for (int k = 0; k < ramps.Count; k++) { var q = ramps[k]; q.foot = Bare(q.x, q.z, float.MaxValue); ramps[k] = q; }
        }

        // --- Where roads meet -----------------------------------------------------------------------------
        /// <summary>A place where two roads meet: the row of each.</summary>
        public struct Joint { public int a, b, rowA, rowB; public float x, z; }
        /// <summary>The yards of the town and what stands on their signs.</summary>
        public static readonly Dictionary<string, string> Yards = new Dictionary<string, string> { { "taxi", "TAXI" }, { "school", "SCHOOL" }, { "post", "POST" }, { "works", "GARAGE" } };
        static readonly Dictionary<string, string> streets = new Dictionary<string, string> { { "ring", "HIGHWAY RING" }, { "main", "MAIN STREET" }, { "port", "PORT ROAD" }, { "air", "AIRPORT ROAD" }, { "hill", "HILL PASS" }, { "woods", "FOREST TRAIL" }, { "mud", "MUD TRAIL" }, { "ford", "RIVER TRAIL" }, { "top", "SUMMIT TRAIL" }, { "quarry", "QUARRY ROAD" }, { "beach", "BEACH ROAD" }, { "back", "BACK TRAIL" }, { "oak", "OAK AVENUE" }, { "lime", "LIME AVENUE" }, { "rose", "ROSE AVENUE" }, { "elm", "ELM STREET" }, { "king", "KING STREET" }, { "park", "PARK STREET" } };
        /// <summary>What a road is called on signs and on the screen.</summary>
        public static string Street(string road) => streets.TryGetValue(road, out var s) ? s : road.ToUpperInvariant();
        public readonly List<Joint> joints = new List<Joint>();
        void Join()
        {
            for (int a = 0; a < roads.Count; a++) for (int b = a + 1; b < roads.Count; b++)
            {
                var p = roads[a]; var q = roads[b]; float lx = -1e9f, lz = -1e9f; bool had = false; for (int i = 0; i < p.n; i++)
                {
                    // The nearest pair of rows in each stretch where both are close to each other.
                    float best = 36; int at = -1; for (int j = 0; j < q.n; j++) { float dx = p.x[i] - q.x[j], dz = p.z[i] - q.z[j], d = dx * dx + dz * dz; if (d < best) { best = d; at = j; } if (d > 3600) j += (int)(MathF.Sqrt(d) / 2) - 24; } if (at < 0) { had = false; continue; }
                    var o = new Joint { a = a, b = b, rowA = i, rowB = at, x = (p.x[i] + q.x[at]) / 2, z = (p.z[i] + q.z[at]) / 2 }; if (!had) { joints.Add(o); had = true; lx = best; } else if (best < lx) { lx = best; joints[joints.Count - 1] = o; }
                }
            }
        }

        // --- Which rows are near: a list for every 16 metres of the world ---------------------------------
        const int Cells = 128; const float Wide = 16; int[] first; int[] near; int[] firstRiver, nearRiver;       // near: road << 16 | row
        void Index()
        {
            var lists = new List<int>[Cells * Cells]; void Put(float x, float z, float reach, int what) { int a = C(x - reach), b = C(x + reach), c = C(z - reach), d = C(z + reach); for (int v = c; v <= d; v++) for (int u = a; u <= b; u++) (lists[v * Cells + u] ??= new List<int>()).Add(what); }
            foreach (var r in roads) for (int i = 0; i < r.n; i++) Put(r.x[i], r.z[i], r.half + 6, r.number << 16 | i); Flat(lists, out first, out near); Array.Clear(lists, 0, lists.Length);
            for (int i = 0; i < rx.Length; i++) Put(rx[i], rz[i], rw[i] * 1.7f + 3, i); Flat(lists, out firstRiver, out nearRiver);
        }
        static int C(float v) => Math.Clamp((int)((v + Half) / Wide), 0, Cells - 1);
        static void Flat(List<int>[] l, out int[] first, out int[] all) { first = new int[l.Length + 1]; int k = 0; for (int i = 0; i < l.Length; i++) { first[i] = k; k += l[i]?.Count ?? 0; } first[l.Length] = k; all = new int[k]; for (int i = 0; i < l.Length; i++) l[i]?.CopyTo(all, first[i]); }

        /// <summary>A place on a road: its row and how far beyond it, metres to the right of the middle.</summary>
        public struct Spot { public int road, row; public float off, side, away, y, half, den; public RoadKind kind; public int flags; public bool Paved => kind == RoadKind.Highway || kind == RoadKind.Street; public float S => row * 2 + off; }
        /// <summary>The nearest place of each road that comes near here. Gives how many.</summary>
        public int Near(float x, float z, Span<Spot> to)
        {
            int c = C(z) * Cells + C(x), k = 0; int last = -1, best = -1; float least = 1e9f;
            for (int i = first[c]; i <= first[c + 1]; i++)
            {
                int q = i < first[c + 1] ? near[i] : -1, r = q < 0 ? -1 : q >> 16; if (r != last) { if (last >= 0 && k < to.Length && Exact(roads[last], best, x, z, out to[k])) k++; last = r; least = 1e9f; } if (r < 0) break;
                var o = roads[r]; int j = q & 65535; float dx = o.x[j] - x, dz = o.z[j] - z, d = dx * dx + dz * dz; if (d < least) { least = d; best = j; }
            }
            return k;
        }
        static bool Exact(Road r, int i, float x, float z, out Spot s)
        {
            float dx = x - r.x[i], dz = z - r.z[i], off = dx * r.hx[i] + dz * r.hz[i], side = dx * r.hz[i] - dz * r.hx[i]; s = default; if (!r.closed && (i == 0 && off < -1.2f || i == r.n - 1 && off > 1.2f)) return false;
            int j = r.Wrap(off < 0 ? i - 1 : i + 1), h = r.Wrap(off < 0 ? i + 1 : i - 1); float f = Math.Min(1, Math.Abs(off) / 2), a = r.y[i], b = r.y[j], c = r.y[h];
            // Through three rows without a corner.
            float y = a + f * ((b - c) * .5f + f * ((b + c) * .5f - a)), bank = r.bank[i] + (r.bank[j] - r.bank[i]) * f; s = new Spot { road = r.number, half = r.half, kind = r.kind, flags = r.flags[i], den = r.den[i] > 9000 ? 9999 : r.den[i] + off, row = i, off = off, side = side, away = Math.Abs(side), y = y - bank * Math.Clamp(side, -11, 11) }; return true;
        }

        // --- Heights --------------------------------------------------------------------------------------
        static float Smooth(float a, float b, float t) { t = Math.Clamp((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        float Raw(int i, int j) => high[Math.Clamp(j, 0, n - 1) * n + Math.Clamp(i, 0, n - 1)];
        /// <summary>The land as the grid has it: soft, twice smooth.</summary>
        public float Land(float x, float z)
        {
            float u = (x + Half) / cell, v = (z + Half) / cell; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float f = u - i, g = v - j; Weights(f, out float a0, out float a1, out float a2, out float a3); Weights(g, out float b0, out float b1, out float b2, out float b3);
            float R(int q) => Raw(i - 1, q) * a0 + Raw(i, q) * a1 + Raw(i + 1, q) * a2 + Raw(i + 2, q) * a3; return low + step * (R(j - 1) * b0 + R(j) * b1 + R(j + 1) * b2 + R(j + 2) * b3);
        }
        static void Weights(float f, out float a, out float b, out float c, out float d) { float g = 1 - f, f2 = f * f, f3 = f2 * f; a = g * g * g / 6; d = f3 / 6; b = (3 * f3 - 6 * f2 + 4) / 6; c = 1 - a - b - d; }

        static float Hash(int i, int j, int k) { uint h = (uint)(i * 374761393 + j * 668265263 + k * 1274126177); h = (h ^ h >> 13) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f; }
        /// <summary>Soft bumps between -1 and 1, one every size metres.</summary>
        public static float Bumps(float x, float z, float size, int seed)
        {
            float u = x / size, v = z / size; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float f = u - i, g = v - j; f = f * f * f * (f * (f * 6 - 15) + 10); g = g * g * g * (g * (g * 6 - 15) + 10);
            float a = Hash(i, j, seed), b = Hash(i + 1, j, seed), c = Hash(i, j + 1, seed), d = Hash(i + 1, j + 1, seed); return ((a + (b - a) * f) * (1 - g) + (c + (d - c) * f) * g) * 2 - 1;
        }

        /// <summary>How muddy a trail is here, 0 to 1.</summary>
        public static float Muddy(Road r, float s) => r.kind == RoadKind.Trail ? Smooth(.05f, .5f, Bumps(s, r.number * 37, 46, 3)) : 0;
        /// <summary>Ruts, holes and bumps of a trail. s: metres along, side: metres right of its middle.</summary>
        public static float Track(Road r, float s, float side)
        {
            bool gravel = r.kind == RoadKind.Gravel; float mud = Muddy(r, s), y = gravel ? 0 : -.02f; float wander = .25f * Bumps(s, 5, 19, r.number + 50), a = side - wander, rut = gravel ? .03f : .075f + .13f * mud, w = .26f + .10f * mud;
            float l = (a - .82f) / w, q = (a + .82f) / w; y -= rut * (MathF.Exp(-l * l) + MathF.Exp(-q * q)) * (.75f + .5f * Bumps(s, 9, 7, r.number + 60)); if (!gravel) y += .05f * MathF.Exp(-a * a * 5);
            // Holes: about one every six metres, on one side or the other.
            float every = gravel ? 7.5f : 5; int k = (int)MathF.Floor(s / every); for (int e = k - 1; e <= k + 1; e++)
            {
                float p = Hash(e, r.number, 7); if (p > (gravel ? .62f : .5f)) continue; float at = (e + .2f + .6f * Hash(e, r.number, 8)) * every, x = (Hash(e, r.number, 9) * 2 - 1) * (r.half - 1.1f), big = .5f + .65f * Hash(e, r.number, 10), deep = (.08f + .13f * Hash(e, r.number, 11)) * (gravel ? .8f : 1); float dx = side - x, dz = (s - at) * .85f, d = (dx * dx + dz * dz) / (big * big); if (d < 2.6f) { float t = d < 1 ? 1 - d * d * .5f : 0; y -= deep * (d < 1 ? t : .5f * Math.Max(0, 1 - (d - 1) * 1.6f)); if (d > .8f) y += deep * .16f * Math.Max(0, 1 - Math.Abs(d - 1.7f) / .9f); }
            }
            y += (gravel ? .012f : .022f) * Bumps(s, side, 1.5f, r.number + 70) + (gravel ? .02f : .045f) * Bumps(s, side * .6f, 5.5f, r.number + 71); return y * Smooth(r.half + .5f, r.half - .7f, Math.Abs(side));
        }
        /// <summary>Bumps of the land away from the roads.</summary>
        float Wild(float x, float z, Cover c)
        {
            switch (c)
            {
                case Cover.Mud: return .10f * Bumps(x, z, 3.1f, 21) + .035f * Bumps(x, z, 1.1f, 22);
                case Cover.Rock: return .10f * Bumps(x, z, 4.2f, 23) + .03f * Bumps(x, z, 1.4f, 24);
                case Cover.Stones: return .05f * Bumps(x, z, 1.5f, 25) + .05f * Bumps(x, z, 5, 26);
                case Cover.Sand: return .055f * Bumps(x, z * .6f, 3.4f, 27) + .012f * Bumps(x, z, 1.2f, 28);
                case Cover.Dirt: return .05f * Bumps(x, z, 4.5f, 29) + .02f * Bumps(x, z, 1.3f, 30);
                default: return .045f * Bumps(x, z, 5.2f, 31) + .012f * Bumps(x, z, 1.6f, 32);
            }
        }

        /// <summary>Is this a flat place (0: far from one, 1: on it)?</summary>
        public float OnPad(float x, float z, out Pad pad) { float best = 0; pad = default; foreach (var p in pads) { float d = Math.Max(Math.Abs(x - p.x) - p.a, Math.Abs(z - p.z) - p.b); if (d < 1.5f) { float w = Smooth(1.5f, 0, d); if (w > best) { best = w; pad = p; } } } return best; }

        /// <summary>Height of the land itself, as if no bridge stood on it and no tunnel went through it. sink: 1 where a road, a trail or a flat place has a shape of its own that covers it.</summary>
        public float Under(float x, float z, out float sink) => Bare(x, z, 0, true, out sink);
        /// <summary>Height of the ground without the ramps. y: about how high the one who asks is, for bridges and the tunnel; float.MaxValue: from above.</summary>
        float Bare(float x, float z, float y) => Bare(x, z, y, false, out _);
        float Bare(float x, float z, float y, bool land, out float sink)
        {
            Span<Spot> s = stackalloc Spot[6]; int k = Near(x, z, s); float h = Land(x, z), free = 1, road = 0, sum = 0; sink = 0;
            for (int i = 0; i < k; i++)
            {
                ref var q = ref s[i]; float den = Math.Abs(q.den), a = q.away, half = q.half; bool paved = q.Paved; if (land) { if (den < 151 || (q.flags & Bridge) != 0 && Land(x, z) < q.y - .6f) continue; sink = Math.Max(sink, paved ? (q.flags & Pave) != 0 ? Smooth(half + Pavement, half + Pavement - .9f, a) : Smooth(half + 2.6f, half + 1.6f, a) : Smooth(half + 1.1f, half + .3f, a)); }
                else if (den < 151) { if (y > q.y + 7.2f) continue; return q.y; }                                                         // in the tunnel
                if (!land && (q.flags & Bridge) != 0) { if (y > q.y - 1.4f && a < half + .45f && Land(x, z) < q.y - .25f) { return q.y; } if (Land(x, z) < q.y - .6f) continue; }      // on the bridge, or below it
                float w = paved ? (q.flags & Pave) != 0 ? Smooth(half + Pavement + 1, half + Pavement, a) : Smooth(half + 3.2f, half + .5f, a) : Smooth(half + 1.6f, half - .4f, a); if (w <= 0) continue; float surface = q.y + (paved ? 0 : Track(roads[q.road], q.S, q.side)); float much = w * (paved ? q.kind == RoadKind.Highway ? 60 : 12 : 1); road += surface * much; sum += much; free = Math.Min(free, 1 - w);
            }
            if (free > 0) { float pad = OnPad(x, z, out var p); if (pad > 0) { h += (p.y - h) * pad; if (land) sink = Math.Max(sink, Math.Max(Math.Abs(x - p.x) - p.a, Math.Abs(z - p.z) - p.b) < -.8f ? 1 : 0); } if (pad < 1) h += Wild(x, z, At(x, z)) * (1 - pad) * Math.Min(1, free * 1.5f); }
            return sum > 0 ? h * free + road / sum * (1 - free) : h;
        }

        /// <summary>How high a ramp stands here, 0 where there is none.</summary>
        public float OnRamp(float x, float z, float ground, out int which)
        {
            which = -1; for (int i = 0; i < ramps.Count; i++)
            {
                var r = ramps[i]; float dx = x - r.x, dz = z - r.z; if (dx * dx + dz * dz > (r.length + r.wide) * (r.length + r.wide)) continue; float hx = MathF.Sin(r.way), hz = MathF.Cos(r.way), along = dx * hx + dz * hz, side = dx * hz - dz * hx; if (along < 0 || along > r.length || Math.Abs(side) > r.wide / 2) continue;
                float t = along / r.length; which = i; return Math.Max(0, r.foot + r.high * t * t * (1.35f - .35f * t) - ground);                          // it gets steeper towards its end
            }
            return 0;
        }

        /// <summary>Height of the ground at a place, for one who is about as high as y.</summary>
        public float Height(float x, float z, float y = float.MaxValue) { float h = Bare(x, z, y); return h + OnRamp(x, z, h, out _); }
        /// <summary>The ground that a wheel feels: the mean under the tyre, and its direction.</summary>
        public void Ground(float x, float z, float y, out float height, out Vector3 normal)
        {
            const float E = .24f; float c = Height(x, z, y), a = Height(x - E, z, y), b = Height(x + E, z, y), d = Height(x, z - E, y), e = Height(x, z + E, y);
            // At the end of a ramp or a bridge the ground is suddenly gone: no soft slope down there.
            float dx = Math.Abs(b - a) > .55f ? 0 : (b - a) / (2 * E), dz = Math.Abs(e - d) > .55f ? 0 : (e - d) / (2 * E); height = Math.Abs(b - a) + Math.Abs(e - d) > .55f ? c : c * .5f + (a + b + d + e) * .125f; normal = Vector3.Normalize(new Vector3(-dx, 1, -dz));
        }

        // --- What the ground is made of -------------------------------------------------------------------
        public enum Cover : byte { Grass, Dirt, Mud, Sand, Rock, Stones, Tar, Leaves }
        public Cover At(float x, float z)
        {
            // Its borders are torn, not square.
            x += .8f * Bumps(x, z, 2.3f, 41); z += .8f * Bumps(z, x, 2.3f, 42); int i = Math.Clamp((int)MathF.Round((x + Half) / cell), 0, n - 1), j = Math.Clamp((int)MathF.Round((z + Half) / cell), 0, n - 1); return (Cover)kind[j * n + i];
        }
        /// <summary>How dense the wood is, 0 to 1.</summary>
        public float Wood(float x, float z) { int i = Math.Clamp((int)MathF.Round((x + Half) / cell / 2), 0, m - 1), j = Math.Clamp((int)MathF.Round((z + Half) / cell / 2), 0, m - 1); return wood[j * m + i] / 255f; }

        public Surface On(float x, float z, float y)
        {
            Span<Spot> s = stackalloc Spot[6]; int k = Near(x, z, s); Surface trail = Surface.Road; bool on = false;
            for (int i = 0; i < k; i++)
            {
                ref var q = ref s[i]; float a = q.away; if (Math.Abs(q.den) < 151 && y > q.y + 7.2f) continue; if ((q.flags & Bridge) != 0 && y < q.y - 1.4f) continue;
                if (q.Paved) { if (a < q.half + ((q.flags & Pave) != 0 ? Pavement : .25f)) return Surface.Road; continue; } if (a > q.half - .2f) continue; on = true; trail = q.kind == RoadKind.Gravel ? Surface.Gravel : Muddy(roads[q.road], q.S) > .5f ? Surface.Mud : Surface.Dirt;
            }
            if (OnRamp(x, z, -100, out int r) > 0 && r >= 0) return Surface.Road; if (OnPad(x, z, out _) > .5f) return Surface.Road; if (on) return trail;
            switch (At(x, z)) { case Cover.Mud: return Surface.Mud; case Cover.Dirt: return Surface.Dirt; case Cover.Sand: return Surface.Sand; case Cover.Rock: return Surface.Rock; case Cover.Stones: return Surface.Gravel; default: return Surface.Grass; }
        }

        /// <summary>Height of the water at a place: of the sea, or of the river. float.MinValue: there is none.</summary>
        public float Water(float x, float z)
        {
            float w = x < -780 ? Sea : float.MinValue; int c = C(z) * Cells + C(x), best = -1; float least = 1e9f; for (int i = firstRiver[c]; i < firstRiver[c + 1]; i++) { int j = nearRiver[i]; float dx = rx[j] - x, dz = rz[j] - z, d = dx * dx + dz * dz; if (d < least) { least = d; best = j; } }
            if (best >= 0 && least < rw[best] * rw[best] * 2.6f) w = Math.Max(w, ry[best]); return w;
        }
        /// <summary>How deep the water is here, 0 on dry land. y: height of the ground.</summary>
        public float Deep(float x, float z, float y) { float w = Water(x, z); return w < y ? 0 : w - y; }

        // --- What stands in the way -----------------------------------------------------------------------
        /// <summary>A straight piece with round ends (a rail, a post, a trunk) or a box. low, high: from where to where it stands.</summary>
        public struct Solid
        {
            public float ax, az, bx, bz, r, low, high; public bool box;                        // box: a is its middle, (bx, bz) its way, r half its width, long_ half its depth
            public float long_;
            /// <summary>How far a point is from it, and the way out. False: it does not matter to this point. mx, mz: the middle of the car, which tells on which side of a rail it belongs.</summary>
            public bool Away(float x, float z, float mx, float mz, out float d, out float nx, out float nz)
            {
                if (box)
                {
                    float dx = x - ax, dz = z - az, u = dx * bz - dz * bx, v = dx * bx + dz * bz, ou = Math.Abs(u) - r, ov = Math.Abs(v) - long_; float su = u < 0 ? -1 : 1, sv = v < 0 ? -1 : 1, lu, lv; if (ou > 0 && ov > 0) { d = MathF.Sqrt(ou * ou + ov * ov); lu = su * ou / d; lv = sv * ov / d; } else if (ou > ov) { d = ou; lu = su; lv = 0; } else { d = ov; lu = 0; lv = sv; }
                    nx = lu * bz + lv * bx; nz = -lu * bx + lv * bz; return true;
                }
                float ex = bx - ax, ez = bz - az, l2 = ex * ex + ez * ez; if (l2 < 1e-4f) { float px = x - ax, pz = z - az; d = MathF.Sqrt(px * px + pz * pz); if (d < 1e-4f) { nx = 1; nz = 0; } else { nx = px / d; nz = pz / d; } d -= r; return true; }
                float t = ((x - ax) * ex + (z - az) * ez) / l2; if (t < -.02f || t > 1.02f) { nx = nz = d = 0; return false; } float l = MathF.Sqrt(l2); nx = ez / l; nz = -ex / l; if ((mx - ax) * nx + (mz - az) * nz < 0) { nx = -nx; nz = -nz; } d = (x - ax) * nx + (z - az) * nz - r; return d > -1.6f;
            }
        }
        /// <summary>A tree: what it looks like is up to Stretch.Grow. kind: 0 pine, 1 oak, 2 palm.</summary>
        public struct Tree { public float x, y, z, size; public int kind, look; }
        Solid[] solids; int[] firstSolid, nearSolid;
        public int Around(float x, float z, float reach, Solid[] to)
        {
            if (solids == null) Stand(); int k = 0, a = C(x - reach), b = C(x + reach), c = C(z - reach), d = C(z + reach); for (int v = c; v <= d; v++) for (int u = a; u <= b; u++) { int q = v * Cells + u; for (int i = firstSolid[q]; i < firstSolid[q + 1]; i++) { ref var o = ref solids[nearSolid[i]]; if (Reach(o, x, z) > reach) continue; bool there = false; for (int e = 0; e < k; e++) if (to[e].ax == o.ax && to[e].az == o.az && to[e].bx == o.bx && to[e].bz == o.bz) { there = true; break; } if (!there && k < to.Length) to[k++] = o; } } return k;
        }
        static float Reach(in Solid o, float x, float z) { if (o.box) { float dx = x - o.ax, dz = z - o.az; return MathF.Sqrt(dx * dx + dz * dz) - MathF.Sqrt(o.r * o.r + o.long_ * o.long_); } float ex = o.bx - o.ax, ez = o.bz - o.az, l = ex * ex + ez * ez, t = l < 1e-4f ? 0 : Math.Clamp(((x - o.ax) * ex + (z - o.az) * ez) / l, 0, 1), px = o.ax + ex * t - x, pz = o.az + ez * t - z; return MathF.Sqrt(px * px + pz * pz) - o.r; }
        /// <summary>Works out all that a car can run into. Once, on any thread, before somebody drives.</summary>
        public void Stand()
        {
            if (solids != null) return; var all = new List<Solid>(); void Line(Vector3 a, Vector3 b, float r, float low, float high) => all.Add(new Solid { ax = a.X, az = a.Z, bx = b.X, bz = b.Z, r = r, low = Math.Min(a.Y, b.Y) + low, high = Math.Max(a.Y, b.Y) + high }); void Post(float x, float y, float z, float r, float high) => all.Add(new Solid { ax = x, az = z, bx = x, bz = z, r = r, low = y - 1, high = y + high }); void Box(float x, float y, float z, float hx, float hz, float half, float deep, float high) => all.Add(new Solid { box = true, ax = x, az = z, bx = hx, bz = hz, r = half, long_ = deep, low = y - 3, high = y + high });
            foreach (var r in roads)
            {
                float at = Stretch.RailAt(r.kind); if (r.Paved) for (int i = 0; i + 2 <= (r.closed ? r.n : r.n - 1); i += 2) for (int hand = -1; hand < 2; hand += 2)
                {
                    int bit = hand < 0 ? RailLeft : RailRight, j = r.Wrap(i + 2); bool deck = (r.flags[i] & Bridge) != 0 && Land(r.x[i], r.z[i]) < r.y[i] - .5f || (r.flags[j] & Bridge) != 0 && Land(r.x[j], r.z[j]) < r.y[j] - .5f, on = (r.flags[i] & bit) != 0 && (r.flags[j] & bit) != 0; float den = Math.Abs(r.den[i] + 2);
                    if (den < 150) Line(r.At(i, hand * 9.1f), r.At(j, hand * 9.1f), .12f, -.6f, 5.5f); else if (on || deck) Line(r.At(i, hand * (at + .16f)), r.At(j, hand * (at + .16f)), .16f, -.6f, deck || den < 178 ? 1.0f : .85f);
                }
                if (r.closed) for (int i = 0; i < r.n; i++) if (Math.Abs(Math.Abs(r.den[i]) - 150) < 1) for (int hand = -1; hand < 2; hand += 2) Line(r.At(i, hand * 9.2f), r.At(i, hand * 17), .35f, -2, 10);
                // Lamps beside the streets, where no rail keeps the cars away: the same places as in Stretch.OpenFurniture.
                if (r.Paved) for (int i = 0; i < r.n; i++) if ((r.flags[i] & Lamps) != 0) for (int hand = -1; hand < 2; hand += 2) if ((r.closed ? i : i + 320) % 60 == (hand < 0 ? 15 : 45) && Math.Abs(r.den[i]) > 156) { var p = r.At(i, hand * (at + .62f)); if (!Taken(p.X, p.Z, r.number)) Post(p.X, Math.Min(p.Y, Land(p.X, p.Z) + .3f), p.Z, .13f, 7); }
            }
            foreach (var h in houses)
            {
                float hx = MathF.Sin(h.way), hz = MathF.Cos(h.way), y = Land(h.x, h.z); if (h.kind < 5) Box(h.x, y, h.z, hx, hz, h.wide + .1f, h.deep + .1f, 9); else if (h.kind == 6) Box(h.x, y, h.z, hx, hz, 2.7f, 2.7f, 18); else if (h.kind == 8) Box(h.x, y, h.z, hx, hz, h.wide + .1f, h.deep + .1f, 6);
                else if (h.kind == 5) { for (int e = -1; e < 2; e += 2) Box(h.x + hz * e * h.wide * .97f, y, h.z - hx * e * h.wide * .97f, hx, hz, .4f, h.deep, 6); Box(h.x + hx * h.deep, y, h.z + hz * h.deep, hx, hz, h.wide, .35f, 7); }
                else for (int e = -1; e < 2; e += 2)
                {
                    // Two islands with two pumps each, and a pillar at each end: the same numbers as in Stretch.Fuel.
                    float ix = h.x + hz * e * Stretch.Island, iz = h.z - hx * e * Stretch.Island; Box(ix, y, iz, hx, hz, .5f, 1.75f, 1.8f); for (int g = -1; g < 2; g += 2) Post(ix + hx * g * 2.7f, y, iz + hz * g * 2.7f, .3f, 5);
                }
            }
            foreach (var f in Fittings.all) { if (f.high <= 0) continue; if (f.half > 0) Box(f.at.X, f.at.Y, f.at.Z, MathF.Sin(f.way), MathF.Cos(f.way), f.wide, f.half, f.high); else Post(f.at.X, f.at.Y, f.at.Z, f.wide, f.high); }
            // The sides and the back of a ramp, as high as it stands there: who comes from above drives over them.
            foreach (var q in ramps)
            {
                var a = new Vector3(MathF.Sin(q.way), 0, MathF.Cos(q.way)); var o = new Vector3(a.Z, 0, -a.X); var foot = new Vector3(q.x, q.foot, q.z); for (int k = 3; k < 10; k++) { float t0 = k / 10f, t1 = (k + 1) / 10f, y = q.high * t0 * t0 * (1.35f - .35f * t0); if (y < .45f) continue; for (int e = -1; e < 2; e += 2) Line(foot + a * (t0 * q.length) + o * (e * q.wide * .485f), foot + a * (t1 * q.length) + o * (e * q.wide * .485f), .05f, -2, y - .12f); } Line(foot + a * (q.length - .1f) - o * (q.wide * .5f), foot + a * (q.length - .1f) + o * (q.wide * .5f), .05f, -2, q.high - .35f);
            }
            foreach (var t in traps) { float hx = MathF.Sin(t.way), hz = MathF.Cos(t.way), w = t.wide / 2 + .6f; for (int e = -1; e < 2; e += 2) { float x = t.x + hz * e * w, z = t.z - hx * e * w; Post(x, Land(x, z), z, .22f, 7); } }
            foreach (var p in pads) if (p.name == "plaza") { for (int k = 0; k < 4; k++) { float a = (k + .5f) * 1.5708f; Post(p.x + MathF.Cos(a) * 15, p.y, p.z + MathF.Sin(a) * 15, .26f, 8); } for (int e = -1; e < 2; e += 2) Post(p.x + e * 8.2f, p.y, p.z + 30.15f, .24f, 9); } else if (p.name == "drift") Box(p.x, p.y, p.z, 0, 1, 1.15f, 1.15f, 1);
            var trees = new List<Tree>(); for (int cz = 0; cz < 16; cz++) for (int cx = 0; cx < 16; cx++) { trees.Clear(); Trees(cx, cz, trees); foreach (var t in trees) Post(t.x, t.y, t.z, (t.kind == 2 ? .20f : .26f) * t.size, 9); }
            // The end of the world.
            { float e = Half - 14; var c = new[] { new Vector3(-e, 0, -e), new Vector3(e, 0, -e), new Vector3(e, 0, e), new Vector3(-e, 0, e) }; for (int k = 0; k < 4; k++) for (int i = 0; i < 64; i++) Line(Vector3.Lerp(c[k], c[(k + 1) % 4], i / 64f), Vector3.Lerp(c[k], c[(k + 1) % 4], (i + 1) / 64f), .5f, -300, 900); }
            var lists = new List<int>[Cells * Cells]; for (int i = 0; i < all.Count; i++) { var o = all[i]; float far = o.box ? MathF.Sqrt(o.r * o.r + o.long_ * o.long_) : o.r, x0 = o.box ? o.ax - far : Math.Min(o.ax, o.bx) - far, x1 = o.box ? o.ax + far : Math.Max(o.ax, o.bx) + far, z0 = o.box ? o.az - far : Math.Min(o.az, o.bz) - far, z1 = o.box ? o.az + far : Math.Max(o.az, o.bz) + far; for (int v = C(z0); v <= C(z1); v++) for (int u = C(x0); u <= C(x1); u++) (lists[v * Cells + u] ??= new List<int>()).Add(i); }
            Flat(lists, out firstSolid, out nearSolid); solids = all.ToArray();
        }
        /// <summary>Does something stand within so many metres of this place: a wall, a post, a parked car?</summary>
        public bool Blocked(float x, float z, float reach) { if (solids == null) Stand(); int q = C(z) * Cells + C(x); for (int i = firstSolid[q]; i < firstSolid[q + 1]; i++) { ref var o = ref solids[nearSolid[i]]; if (o.Away(x, z, x, z, out float d, out _, out _) && d < reach) return true; } return false; }
        /// <summary>Does another road, or a flat place, cover this place?</summary>
        public bool Taken(float x, float z, int but) { Span<Spot> s = stackalloc Spot[6]; int k = Near(x, z, s); for (int e = 0; e < k; e++) if (s[e].road != but && Math.Abs(s[e].den) > 151 && s[e].away < s[e].half + (s[e].Paved ? 1.2f : -.6f)) return true; return OnPad(x, z, out _) >= 1; }

        /// <summary>How far it is from here to the next road, flat place, house or ramp, metres: nothing grows on them.</summary>
        public float Free(float x, float z)
        {
            Span<Spot> s = stackalloc Spot[6]; float best = 40; int k = Near(x, z, s); for (int e = 0; e < k; e++) best = Math.Min(best, Math.Abs(s[e].den) < 151 ? 40 : s[e].away - s[e].half); foreach (var p in pads) best = Math.Min(best, Math.Max(Math.Abs(x - p.x) - p.a, Math.Abs(z - p.z) - p.b)); foreach (var h in houses) { float dx = x - h.x, dz = z - h.z; best = Math.Min(best, MathF.Sqrt(dx * dx + dz * dz) - Math.Max(h.wide, h.deep) - 2); } foreach (var h in ramps) { float dx = x - h.x, dz = z - h.z; best = Math.Min(best, MathF.Sqrt(dx * dx + dz * dz) - h.length - 14); } return best;
        }
        /// <summary>The trees of one square of 128 metres, always the same ones.</summary>
        public void Trees(int cx, int cz, List<Tree> to)
        {
            float x0 = cx * 128 - Half, z0 = cz * 128 - Half; int n_ = 0; for (int j = 0; j < 21; j++) for (int i = 0; i < 21; i++)
            {
                int q = cx * 64 + i, w_ = cz * 64 + j; float px = x0 + 4 + i * 6 + (Hash(q, w_, 101) * 2 - 1) * 2.7f, pz = z0 + 4 + j * 6 + (Hash(q, w_, 102) * 2 - 1) * 2.7f, w = Wood(px, pz), luck = Hash(q, w_, 103); if (luck > .05f + .72f * w * w && !(w > .02f && luck < .1f)) continue; float free = Free(px, pz); if (free < 2.2f) continue; var c = At(px, pz); if (c == Cover.Mud || c == Cover.Stones) continue; float high = Under(px, pz, out _); if (Water(px, pz) > high - .15f) continue; float pick = Hash(q, w_, 104), size = .75f + .55f * Hash(q, w_, 105); int look = (int)(Hash(q, w_, 106) * 2) & 1;
                if (c == Cover.Sand) { if (luck < .012f && free > 4 && high < 5) to.Add(new Tree { x = px, y = high, z = pz, size = size, kind = 2, look = 2 + look }); continue; } if (c == Cover.Rock && luck > .2f * w) continue; int kind = high > 34 ? pick < .8f ? 0 : 3 : pick < .30f ? 0 : pick < .85f ? 1 : 3; if (kind == 3) continue; to.Add(new Tree { x = px, y = high, z = pz, size = size, kind = kind, look = look }); n_++;
            }
            // Trees in the pavements of the town, each in front of the gap between two houses or beside the kerb.
            foreach (var o in roads) { if (o.kind != RoadKind.Street || o.number < 12 && o.number > 2) continue; for (int i = 9; i < o.n - 9; i += 13) { if ((o.flags[i] & Pave) == 0) continue; for (int hand = -1; hand < 2; hand += 2) { var p = o.At(i + (hand > 0 ? 6 : 0), hand * (o.half + 1.55f)); if (p.X < x0 || p.Z < z0 || p.X >= x0 + 128 || p.Z >= z0 + 128 || Taken(p.X, p.Z, o.number) || Places.Kept(p.X, p.Z)) continue; bool meets = false; foreach (var q in joints) { float dx = q.x - p.X, dz = q.z - p.Z; if (dx * dx + dz * dz < 17 * 17) meets = true; } if (meets) continue; int kind = o.number % 2; to.Add(new Tree { x = p.X, y = p.Y, z = p.Z, size = kind == 0 ? .82f : .5f + .1f * Hash(i, hand, 109), kind = kind == 0 ? 2 : 1, look = (int)(Hash(i, hand, 110) * (kind == 0 ? 4 : 2)) }); } } }
            // Palms along the coast road and in the middle of the town.
            foreach (var o in roads) { if (o.number > 1) break; for (int i = 0; i < o.n; i += 11) { if (o.x[i] > -690 && !(o.number == 1 && o.x[i] > -200 && o.x[i] < 260)) continue; for (int hand = -1; hand < 2; hand += 2) { var p = o.At(i, hand * (Stretch.RailAt(o.kind) + 2.4f)); if (p.X < x0 || p.Z < z0 || p.X >= x0 + 128 || p.Z >= z0 + 128 || Math.Abs(Land(p.X, p.Z) - p.Y) > 2 || Free(p.X, p.Z) < 1.8f) continue; float y = Under(p.X, p.Z, out _); if (Water(p.X, p.Z) > y - .15f) continue; to.Add(new Tree { x = p.X, y = y, z = p.Z, size = .85f + .25f * Hash(i, hand, 107), kind = 2, look = (int)(Hash(i, hand, 108) * 4) & 3 }); } } }
        }

        /// <summary>The nearest place where a car can stand upright on dry, even ground beside this one. way: radians; it is turned along the road when there is one.</summary>
        public Vector3 Safe(Vector3 p, ref float way, float half = 2.4f)
        {
            if (solids == null) Stand(); var near = new Solid[24]; float bestCost = 1e9f; var best = p; float level = p.Y; for (int ring = 0; ring < 34; ring++)
            {
                float r = ring * 1.4f; int n_ = ring == 0 ? 1 : Math.Min(28, 6 + ring * 2); for (int k = 0; k < n_; k++)
                {
                    float a = way + k * 6.2832f / n_, x = p.X + MathF.Sin(a) * r, z = p.Z + MathF.Cos(a) * r; if (Math.Abs(x) > Half - 24 || Math.Abs(z) > Half - 24) continue; float y = Height(x, z, level + 3); if (Deep(x, z, y) > .12f) continue; var on = On(x, z, y + .5f); float lo = 1e9f, hi = -1e9f; for (int e = 0; e < 8; e++) { float b = e * .7854f, h = Height(x + MathF.Sin(b) * 2.1f, z + MathF.Cos(b) * 2.1f, y + 1.2f); lo = Math.Min(lo, h); hi = Math.Max(hi, h); }
                    if (hi - lo > .85f) continue; int m_ = Around(x, z, half, near); bool hit = false; for (int e = 0; e < m_; e++) if (near[e].high > y + .3f && near[e].low < y + 1.5f) hit = true; if (hit) continue; OnRamp(x, z, -100, out int ramp); float cost = r + (hi - lo) * 9 + (on == Surface.Mud ? 9 : on == Surface.Sand ? 1 : 0) + (ramp >= 0 ? 12 : 0); if (cost < bestCost) { bestCost = cost; best = new Vector3(x, y, z); }
                }
                if (bestCost < ring * 1.4f) break;
            }
            if (Along(best.X, best.Z, best.Y, out var h_, out _, 0)) { var f = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)); if (Vector3.Dot(f, h_) < 0) h_ = -h_; way = MathF.Atan2(h_.X, h_.Z); } return best;
        }

        /// <summary>Is this place in the tunnel? 0 outside, 1 a few metres in.</summary>
        public float Inside(float x, float z, float y) { Span<Spot> s = stackalloc Spot[6]; int k = Near(x, z, s); for (int i = 0; i < k; i++) if (Math.Abs(s[i].den) < 151 && s[i].away < 9.4f && Math.Abs(y - s[i].y) < 8) return Smooth(151, 141, Math.Abs(s[i].den)); return 0; }

        /// <summary>Does something high stand between two places: a house, a hangar, the wall of the tunnel? Gives how far one can see, 0 to 1. For the camera.</summary>
        public float Sight(Vector3 from, Vector3 to, Solid[] near)
        {
            var mid = (from + to) / 2; int n_ = Around(mid.X, mid.Z, (to - from).Length() / 2 + 1, near); if (n_ == 0) return 1; for (int i = 2; i <= 12; i++) { var p = Vector3.Lerp(from, to, i / 12f); for (int k = 0; k < n_; k++) { ref var o = ref near[k]; if (o.high - o.low < 5 && !o.box || !o.box && o.r < .1f || o.r < .5f && !o.box && o.ax == o.bx && o.az == o.bz) continue; if (p.Y > o.high || p.Y < o.low) continue; if (o.Away(p.X, p.Z, from.X, from.Z, out float d, out _, out _) && d < .35f) return (i - 1) / 12f; } } return 1;
        }

        /// <summary>The road that somebody here most likely drives along: its way, and how far he is from its middle. False: there is none near.</summary>
        public bool Along(float x, float z, float y, out Vector3 ahead, out Spot spot, float reach = 4)
        {
            Span<Spot> s = stackalloc Spot[6]; int k = Near(x, z, s); spot = default; spot.road = -1; ahead = default; float best = 1e9f; for (int i = 0; i < k; i++) { ref var q = ref s[i]; float a = q.away - q.half; if (a > reach || Math.Abs(q.y - y) > 5) continue; if (a < best) { best = a; spot = q; } } if (spot.road < 0) return false; ahead = roads[spot.road].Ahead(spot.row); return true;
        }
    }
}
