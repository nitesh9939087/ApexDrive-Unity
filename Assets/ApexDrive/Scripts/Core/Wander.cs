using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Drives the player's car through the free city by itself, for the tests: along the lanes, now fast, now slow, turning where it likes.</summary>
    public sealed class Wander
    {
        readonly City city; readonly Random dice; int path = -1, next = -1; float t; public float pace = 24; float stuck, back; public int turns;
        public Wander(City city, int seed) { this.city = city; dice = new Random(seed); }
        int Pick(int p) { var n = city.Paths[p].next; return n.Length == 0 ? -1 : n[dice.Next(n.Length)]; }
        public Controls Drive(CarSim m, Vector3 at, Vector3 ahead, float dt)
        {
            float h = MathF.Atan2(ahead.X, ahead.Z), v = m.forward; var here = new Vector2(at.X, at.Z);
            if (path >= 0) { city.At(path, t, out var p, out _); if (Vector2.Distance(p, here) > 16) path = -1; }
            if (path < 0) { int k = city.Nearest(at.X, at.Z, h); if (k < 0) return default; path = city.Spots[k].path; t = city.Spots[k].t; next = Pick(path); }
            // The place in the lane beside the car, then a point further on.
            for (int q = 0; q < 6; q++) { city.At(path, t, out var p, out var w); float f = Vector2.Dot(here - p, w); if (f <= 0) break; t += Math.Min(f, 3); if (t >= city.Paths[path].length) { if (next < 0) { path = -1; return default; } t -= city.Paths[path].length; path = next; next = Pick(path); turns++; } }
            Vector2 Far(float s) { int p = path; float u = t + s; if (u > city.Paths[p].length && next >= 0) { u -= city.Paths[p].length; p = next; if (u > city.Paths[p].length) u = city.Paths[p].length; } city.At(p, Math.Min(u, city.Paths[p].length), out var a, out _); return a; }
            float see = Math.Clamp(5 + v * .42f, 6, 20); var goal = Far(see); float e = Turn(MathF.Atan2(goal.X - at.X, goal.Y - at.Z) - h); var far = Far(Math.Clamp(v * 1.5f, 10, 45)); var mid = Far(Math.Clamp(v * .75f, 5, 22)); float bend = Math.Abs(Turn(MathF.Atan2(far.X - mid.X, far.Y - mid.Y) - MathF.Atan2(mid.X - at.X, mid.Y - at.Z)));
            float want = Math.Min(pace, Math.Max(7.5f, pace - bend * 26)), steer = Math.Clamp(2 * MathF.Sin(e) / see / m.FullBend(v), -1, 1);
            if (back > 0) { back -= dt; return new Controls { back = true, steer = -Math.Sign(steer) }; } stuck = v < 1 ? stuck + dt : 0; if (stuck > 2.5f) { stuck = 0; back = 1.2f; }
            return new Controls { steer = steer, throttle = Math.Clamp((want - v) * .5f, 0, 1), brake = Math.Clamp((v - want - 1) * .2f, 0, 1) };
        }
        static float Turn(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }
    }
}
