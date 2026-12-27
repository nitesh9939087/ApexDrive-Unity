using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The police of the free city, a part of the traffic. Who rams cars or knocks down too much is wanted: up to three patrol cars come, follow the
    /// track of the player round every corner, and push. Standing still beside them ends it, and so does losing them for a while.
    /// </summary>
    public sealed partial class Traffic
    {
        public readonly List<Car> chase = new List<Car>(); public float heat { get; private set; } public int stars => heat >= 2.6f ? 3 : heat >= 1.8f ? 2 : heat >= 1 ? 1 : 0; public float caught { get; private set; } public float away { get; private set; } public bool police = true;
        /// <summary>1: they begin to follow, 2: one more star, 3: lost them, 4: caught.</summary>
        public Action<int> onPolice; readonly List<Vector2> track = new List<Vector2>(); float callRest; const float Lost = 9, Hold = 2.8f;

        public void Crime(float much) { if (!police || much <= 0) return; int was = stars; heat = Math.Min(3, heat + much * (stars == 0 ? 1 : .6f)); if (stars > was) onPolice?.Invoke(was == 0 ? 1 : 2); }
        public void Peace() { heat = 0; caught = away = 0; chase.Clear(); track.Clear(); }

        void Patrol(ref You you, Vector3 eye, Vector3 ahead, float dt)
        {
            var me = new Vector2(you.at.X, you.at.Z); if (track.Count == 0 || Vector2.DistanceSquared(track[track.Count - 1], me) > 16) { track.Add(me); if (track.Count > 90) track.RemoveAt(0); }
            if (stars == 0) { heat = Math.Max(0, heat - dt * .03f); if (chase.Count == 0) return; }
            // More of them, from behind, out of sight.
            callRest -= dt; if (chase.Count < stars && callRest <= 0)
            {
                callRest = 1.2f; float a = MathF.Atan2(ahead.X, ahead.Z) + MathF.PI + (Rnd - .5f) * 1.6f, r = 75 + Rnd * 45; var at = new Vector2(me.X + MathF.Sin(a) * r, me.Y + MathF.Cos(a) * r); int k = city.Nearest(at.X, at.Y, MathF.Atan2(me.X - at.X, me.Y - at.Y), 12);
                if (k >= 0 && Vector2.Distance(city.Spots[k].at, me) is > 45 and < 170) { ref var s = ref city.Spots[k]; float v = Math.Max(12, you.velocity.Length() * .8f), h = MathF.Atan2(s.way.X, s.way.Y); var c = new Car { own = 900 + chase.Count, model = Patroller, tone = -1, way = Way.Chase, heading = h, vx = s.way.X * v, vz = s.way.Y * v }; Shape(c); Lay(c, s.at.X, s.at.Y, h); chase.Add(c); callRest = 3; }
            }
            float near = 1e9f; for (int k = chase.Count - 1; k >= 0; k--) { var c = chase[k]; float d = Vector3.Distance(c.at, you.at); near = Math.Min(near, d); if (d > 260) { chase.RemoveAt(k); callRest = 2; continue; } Follow(c, you, d, dt); }
            if (stars == 0) return; float going = you.velocity.Length(); caught = near < 8 && going < 3 ? caught + dt : Math.Max(0, caught - dt * 2); away = near > 95 || chase.Count == 0 ? away + dt : Math.Max(0, away - dt * 3);
            if (caught > Hold) { Peace(); onPolice?.Invoke(4); } else if (away > Lost) { Peace(); onPolice?.Invoke(3); }
        }
        /// <summary>The model that the police drives.</summary>
        public int Patroller = 0;

        bool Clear(Vector2 a, Vector2 b) { float l = Vector2.Distance(a, b); int n = Math.Min(24, (int)(l / 4) + 1); for (int i = 1; i <= n; i++) { var p = a + (b - a) * (i / (float)n); if (city.Wall(p.X, p.Y) > -1.3f) return false; } return true; }

        void Follow(Car c, in You you, float d, float dt)
        {
            var at = new Vector2(c.at.X, c.at.Z); var me = new Vector2(you.at.X, you.at.Z); var fly = new Vector2(you.velocity.X, you.velocity.Z); var to = me + fly * Math.Clamp(d / 40, .1f, .7f); c.look -= dt;
            // Two come up beside the player, one on each side, and then push; the third stays behind.
            int own = chase.IndexOf(c); if (own < 2 && d < 45 && fly.LengthSquared() > 30) { var f = Vector2.Normalize(fly); var q = new Vector2(f.Y, -f.X) * (own == 0 ? -1 : 1); var off = at - me; float ahead = Vector2.Dot(off, f), beside = Vector2.Dot(off, q); if (ahead > -.5f && ahead < 5 && beside > 0 && beside < 5) to = me + fly * .45f; else to = me + q * 3.6f + f * 4 + fly * Math.Clamp(d / 40, .15f, .6f); }
            // Straight at the player where the way is free, else after his track.
            if (c.look <= 0) { c.look = .12f; c.sees = d < 80 && Clear(at, me); if (!c.sees) { c.goal = me; for (int k = track.Count - 1; k >= 0; k -= 2) if (Vector2.DistanceSquared(track[k], at) < 60 * 60 && Clear(at, track[k])) { c.goal = track[Math.Min(track.Count - 1, k)]; break; } } } var goal = c.sees ? to : c.goal;
            float s = MathF.Sin(c.heading), k_ = MathF.Cos(c.heading), along = c.vx * s + c.vz * k_, side = c.vx * k_ - c.vz * s, turn = Turned(MathF.Atan2(goal.X - at.X, goal.Y - at.Y) - c.heading), v = Math.Abs(along);
            // Never both at the same place: they come from two sides.
            foreach (var o in chase) if (o != c) { float ox = o.at.X - c.at.X, oz = o.at.Z - c.at.Z, l = ox * ox + oz * oz; if (l < 30) turn -= Math.Sign(ox * k_ - oz * s) * .5f; }
            var probe_ = at + new Vector2(s, k_) * (4 + v * .35f); if (city.Wall(probe_.X, probe_.Y) > -1.4f) { const float e = .8f; var g = new Vector2(city.Wall(probe_.X - e, probe_.Y) - city.Wall(probe_.X + e, probe_.Y), city.Wall(probe_.X, probe_.Y - e) - city.Wall(probe_.X, probe_.Y + e)); turn += Math.Sign(g.X * k_ - g.Y * s) * .7f; }
            float theirs = you.velocity.Length(), want = c.sees && d < 14 ? theirs + (Vector2.Dot(at - me, fly) > 3.5f * theirs ? -2.5f : 5.5f) : Math.Min(58, Math.Max(16, theirs + 3 + Math.Min(9, d * .10f))); want *= Math.Clamp(1.25f - Math.Abs(turn) * .75f, .28f, 1); if (d < 9 && theirs < 3) want = 0;
            if (v < 1.5f && want > 5) c.stuck += dt; else c.stuck = Math.Max(0, c.stuck - dt); if (c.stuck > 1.6f) { want = -6; if (c.stuck > 2.9f) c.stuck = 0; }
            float a = Math.Clamp((want - along) * 3, -13, 8.5f - v * .07f); along += a * dt; c.brake += ((a < -2 ? 1 : 0) - c.brake) * Math.Min(1, dt * 12); side -= Math.Clamp(side, -17 * dt, 17 * dt);
            float most = Math.Min(2.3f, 21 / Math.Max(v, 4)) * Math.Min(1, v / 5), rate = Math.Clamp(turn * 4.2f, -most, most) * (along < 0 ? -1 : 1); c.steering += (rate - c.steering) * Math.Min(1, dt * 7); c.spin -= Math.Clamp(c.spin, -5 * dt, 5 * dt); float h = c.heading + (c.steering + c.spin) * dt; s = MathF.Sin(h); k_ = MathF.Cos(h); c.vx = along * s + side * k_; c.vz = along * k_ - side * s; c.speed = along; c.wheel = (c.wheel + along * dt / .29f) % 6.28318f;
            float x = c.at.X + c.vx * dt, z = c.at.Z + c.vz * dt; Span<Vector3> hit = stackalloc Vector3[8], way = stackalloc Vector3[8]; Span<float> deep = stackalloc float[8]; int n = city.Touch(c.at, new Vector3(k_, 0, -s), new Vector3(s, 0, k_), c.half, c.nose, c.tail, hit, way, deep);
            for (int q = 0; q < n; q++) { float into = -(c.vx * way[q].X + c.vz * way[q].Z); if (into > 0) { c.vx += way[q].X * into * 1.1f; c.vz += way[q].Z * into * 1.1f; } x += way[q].X * Math.Min(.3f, deep[q]) * .5f; z += way[q].Z * Math.Min(.3f, deep[q]) * .5f; } Lay(c, x, z, h); Take(c);
        }
        static float Turned(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }
    }
}
