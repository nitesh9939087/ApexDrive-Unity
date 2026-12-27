using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What stands on the pavements and flies off when the car runs into it: cones, meters, letter boxes, bins, tables, lamps.</summary>
    public sealed class Debris
    {
        public struct Kind { public string name; public float mass, radius, high; public int points; public Kind(string n, float m, float r, float h, int p) { name = n; mass = m; radius = r; high = h; points = p; } }
        public static readonly Kind[] Kinds = { new Kind("cone", 3, .24f, .5f, 5), new Kind("meter", 26, .12f, 1.35f, 10), new Kind("mailbox", 70, .45f, 1.5f, 20), new Kind("news", 45, .6f, 1.5f, 20), new Kind("bin", 40, .36f, 1.3f, 15), new Kind("hydrant", 60, .2f, .73f, 40), new Kind("fence", 35, .7f, 1.3f, 10), new Kind("barrier", 60, 1.3f, 1.05f, 15), new Kind("chair", 8, .35f, 1.2f, 5), new Kind("table", 24, .9f, .9f, 10), new Kind("table2", 16, .6f, .9f, 10), new Kind("john", 110, .8f, 2.24f, 60), new Kind("lamp", 110, .13f, 6.4f, 25), new Kind("lamp2", 160, .13f, 8.8f, 30), new Kind("light", 170, .13f, 6, 40) };
        /// <summary>One that lies or flies. at: its middle.</summary>
        public sealed class Piece { public int kind, index; public Vector3 at, v, w; public Quaternion turn; public float age, size; public bool still; }
        public readonly List<Piece> pieces = new List<Piece>(); public readonly bool[][] gone = new bool[Kinds.Length][]; public readonly City.Thing[][] all = new City.Thing[Kinds.Length][];
        /// <summary>Something was hit: kind, place, speed.</summary>
        public Action<int, Vector3, float> onBreak; const float Cell = 16; const int Most = 40; readonly City city; readonly Dictionary<long, List<int>> near = new Dictionary<long, List<int>>(); readonly Random dice = new Random(3); float look;

        public Debris(City city)
        {
            this.city = city; for (int k = 0; k < Kinds.Length; k++) { all[k] = city.Things.TryGetValue(Kinds[k].name, out var l) ? l : Array.Empty<City.Thing>(); gone[k] = new bool[all[k].Length]; for (int i = 0; i < all[k].Length; i++) { long key = Key(all[k][i].at.X, all[k][i].at.Z); if (!near.TryGetValue(key, out var n)) near[key] = n = new List<int>(6); n.Add(k * 4096 + i); } }
        }
        static long Key(float x, float z) => ((long)Math.Floor(x / Cell) << 32) ^ (uint)(int)Math.Floor(z / Cell);
        float Rnd => (float)dice.NextDouble() * 2 - 1;
        public void Clear() { pieces.Clear(); foreach (var g in gone) Array.Clear(g, 0, g.Length); }
        /// <summary>Makes room where the car is put down.</summary>
        public void Free(Vector3 at, float far) { for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (near.TryGetValue(Key(at.X + a * Cell, at.Z + b * Cell), out var l)) foreach (int q in l) { var o = all[q / 4096][q % 4096].at - at; if (o.X * o.X + o.Z * o.Z < far * far) gone[q / 4096][q % 4096] = true; } }

        public void Step(ref Traffic.You you, float dt)
        {
            float s = MathF.Sin(you.heading), c = MathF.Cos(you.heading), speed = MathF.Sqrt(you.velocity.X * you.velocity.X + you.velocity.Z * you.velocity.Z); int x = (int)MathF.Floor(you.at.X / Cell), z = (int)MathF.Floor(you.at.Z / Cell);
            if (speed > .8f) for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    {
                        if (!near.TryGetValue(((long)(x + a) << 32) ^ (uint)(z + b), out var l)) continue; foreach (int q in l)
                        {
                            int k = q / 4096, i = q % 4096; if (gone[k][i]) continue; ref var t = ref all[k][i]; ref var kind = ref Kinds[k]; float dx = t.at.X - you.at.X, dz = t.at.Z - you.at.Z, side = dx * c - dz * s, along = dx * s + dz * c, r = kind.radius; if (Math.Abs(side) > you.half + r || along > you.nose + r || along < you.tail - r || you.at.Y > t.at.Y + kind.high || you.at.Y < t.at.Y - 1.2f) continue;
                            gone[k][i] = true; float going = Math.Max(speed, 2), up = Math.Min(5.5f, 1.1f + going * .13f) * (kind.mass > 90 ? .45f : 1), took = kind.mass / (kind.mass + you.mass); var way = new Vector3(you.velocity.X, 0, you.velocity.Z) / Math.Max(speed, .1f); var across = new Vector3(way.Z, 0, -way.X);
                            if (pieces.Count >= Most) pieces.RemoveAt(0); var p = new Piece { kind = k, index = i, size = t.size, turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, t.turn), at = t.at + new Vector3(0, kind.high * t.size * .5f, 0) }; p.v = way * (going * (1.02f - took * 1.6f)) + across * (side / Math.Max(.5f, you.half) * going * .16f + Rnd * .8f) + new Vector3(0, up, 0); p.w = Vector3.Cross(Vector3.UnitY, way) * -Math.Min(11, going / Math.Max(.6f, kind.high) * (kind.high > 4 ? 1.1f : .75f)) + new Vector3(Rnd, Rnd, Rnd) * (kind.high > 4 ? .3f : 1.6f); pieces.Add(p);
                            you.change -= you.velocity * Math.Min(.32f, took * (kind.mass > 90 ? 1.5f : 1.1f)); onBreak?.Invoke(k, t.at, speed);
                        }
                    }
            for (int k = pieces.Count - 1; k >= 0; k--) { var p = pieces[k]; p.age += dt; if ((p.at - you.at).LengthSquared() > 190 * 190) { pieces.RemoveAt(k); continue; } if (!p.still) Fly(p, dt); }
            // Far away everything stands again.
            look -= dt; if (look < 0) { look = 2; for (int k = 0; k < all.Length; k++) for (int i = 0; i < all[k].Length; i++) if (gone[k][i]) { var o = all[k][i].at - you.at; if (o.X * o.X + o.Z * o.Z > 230 * 230) gone[k][i] = false; } }
        }

        // A stick with two ends that bounce on the ground.
        void Fly(Piece p, float dt)
        {
            ref var kind = ref Kinds[p.kind]; float h = kind.high * p.size; p.v.Y -= 9.81f * dt; p.at += p.v * dt; float a = p.w.Length(); if (a > 1e-4f) p.turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(p.w / a, a * dt) * p.turn); var up = Vector3.Transform(Vector3.UnitY, p.turn); float thick = Math.Min(kind.radius, .4f) * .8f, spin = 12 / (h * h + thick * thick * 6); bool ground = false;
            for (int e = -1; e <= 1; e += 2)
            {
                var arm = up * (h * .5f * e) - Vector3.UnitY * thick; var q = p.at + arm; float low = city.Height(q.X, q.Z) - q.Y; if (low <= 0) continue; ground = true; p.at.Y += low * .5f; var v = p.v + Vector3.Cross(p.w, arm); if (v.Y > 0) continue; var n = Vector3.Cross(arm, Vector3.UnitY); float j = -(v.Y < -1.2f ? 1.32f : 1) * v.Y / (1 + n.LengthSquared() * spin); p.v.Y += j; p.w += n * (j * spin);
                var slip = new Vector3(v.X, 0, v.Z); float s = slip.Length(); if (s < .02f) continue; float f = Math.Min(j * .55f, s * .5f); var d = slip * (-f / s); p.v += d; p.w += Vector3.Cross(arm, d) * spin;
            }
            if (ground) { p.w *= 1 - Math.Min(1, 2.2f * dt); if (p.v.LengthSquared() < .06f && p.w.LengthSquared() < .12f) p.still = true; }
            // Walls stop it.
            if (city.Wall(p.at.X, p.at.Z) > -.15f && p.at.Y < 12) { const float e = .6f; var g = new Vector3(city.Wall(p.at.X - e, p.at.Z) - city.Wall(p.at.X + e, p.at.Z), 0, city.Wall(p.at.X, p.at.Z - e) - city.Wall(p.at.X, p.at.Z + e)); float l = g.Length(); if (l > .05f) { g /= l; float into = -(p.v.X * g.X + p.v.Z * g.Z); if (into > 0) p.v += g * (into * 1.3f); p.at += g * .03f; } }
            if (p.age > 14) p.still = true;
        }
    }

    /// <summary>A run through the city against the clock: gates along the lanes, one after the other.</summary>
    public sealed class Rush
    {
        public readonly City city; readonly Random dice; public readonly Vector2[] starts; public readonly List<Vector2> gates = new List<Vector2>(); public int next = -1, level; public float left, length; public bool on => next >= 0;
        public Rush(City city, int seed = 5)
        {
            this.city = city; dice = new Random(seed); var l = new List<Vector2>(); for (int q = 0; q < 4000 && l.Count < 14; q++) { ref var s = ref city.Spots[dice.Next(city.Spots.Length)]; if (city.Paths[s.path].inside >= 0 || city.Paths[s.path].length < 50) continue; bool far = true; foreach (var o in l) if (Vector2.Distance(o, s.at) < 260) far = false; if (far) l.Add(s.at); }
            starts = l.ToArray();
        }
        /// <summary>Lays the gates from the place of the car, along the lanes it can take.</summary>
        public void Begin(Vector3 at, float heading)
        {
            gates.Clear(); int k = city.Nearest(at.X, at.Z, heading, 14); if (k < 0) return; int path = city.Spots[k].path; float t = city.Spots[k].t, step = 0; length = 0; int many = 7 + Math.Min(5, level); float gap = 150; int guard = 0; int straight = 0;
            while (gates.Count < many && guard++ < 400)
            {
                float room = city.Paths[path].length - t; if (step + room >= gap) { t += gap - step; length += gap - step; step = 0; city.At(path, t, out var p, out _); gates.Add(p); gap = 120 + (float)dice.NextDouble() * 110; continue; }
                step += room; length += room; var n = city.Paths[path].next; if (n.Length == 0) break; int pick = n[dice.Next(n.Length)]; if (straight > 1) foreach (int o in n) if (city.Paths[o].turn != 1) pick = o; straight = city.Paths[pick].turn == 1 ? city.Paths[path].inside < 0 ? straight + 1 : straight : 0; path = pick; t = 0;
            }
            if (gates.Count < 3) { gates.Clear(); next = -1; return; } next = 0; left = 9 + length / (19 + Math.Min(6, level) * 1.6f);
        }
        /// <summary>0 nothing, 1 a gate, 2 the last one, -1 too late.</summary>
        public int Step(Vector3 at, float dt)
        {
            if (!on) return 0; left -= dt; if (left <= 0) { next = -1; return -1; } var g = gates[next]; float dx = at.X - g.X, dz = at.Z - g.Y; if (dx * dx + dz * dz > 8.5f * 8.5f) return 0; next++; left += 1.2f; if (next < gates.Count) return 1; next = -1; level++; return 2;
        }
        public void Stop() { next = -1; }
    }
}
