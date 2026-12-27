using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// People on the pavements of the free city: a few dozen, always near the player. They walk round their block, some stand and wait, and they
    /// run out of the way of a car in good time. A car never knocks anyone down: who is still too close steps aside.
    /// </summary>
    public sealed class People
    {
        public enum Way { Off, Walk, Stand, Run }
        public sealed class One { public Way way; public bool woman; public Vector3 at; public float heading, size, beat, own; public int shirt, trousers; internal float edge, rest, fear, stuck; internal int round; internal Vector2 flee; }
        public readonly One[] all; public int wanted; readonly City city; readonly Random dice; float look; int turn;
        /// <summary>Metres that one round of the steps covers: walking, running.</summary>
        public const float Pace = 1.34f, Dash = 5.2f;
        public People(City city, int most, int seed = 11) { this.city = city; dice = new Random(seed); all = new One[most]; wanted = most; for (int k = 0; k < most; k++) all[k] = new One(); }
        float Rnd => (float)dice.NextDouble();
        public void Clear() { foreach (var o in all) o.way = Way.Off; look = 0; }

        // Which way the pavement gets deeper, away from the kerb.
        Vector2 In(float x, float z) { const float d = .25f; var g = new Vector2(city.Inside(x + d, z) - city.Inside(x - d, z), city.Inside(x, z + d) - city.Inside(x, z - d)); float l = g.Length(); return l < .05f ? new Vector2(1, 0) : g / l; }

        bool Set(One o, Vector3 eye, Vector3 ahead, float from, float to)
        {
            for (int q = 0; q < 8; q++)
            {
                float a = ahead == Vector3.Zero || Rnd < .25f ? Rnd * 6.2832f : MathF.Atan2(ahead.X, ahead.Z) + (Rnd - Rnd) * 1.1f, r = from + (to - from) * Rnd, x = eye.X + MathF.Sin(a) * r, z = eye.Z + MathF.Cos(a) * r, edge = 1.65f + Rnd * .95f; for (int k = 0; k < 7; k++) { var g = In(x, z); float e = Math.Clamp(edge - city.Inside(x, z), -40, 40); x += g.X * e; z += g.Y * e; }
                if (Math.Abs(city.Inside(x, z) - edge) > .1f) continue; var p = new Vector3(x, city.Height(x, z), z); if (city.Solid(p, .2f)) continue; var off = p - eye; float gap = off.Length(); if (gap < from * .7f || gap < 66 && Vector3.Dot(off, ahead) > gap * .4f) continue;
                bool free = true; foreach (var b in all) if (b != o && b.way != Way.Off && (b.at - p).LengthSquared() < 1.4f) { free = false; break; } if (!free) continue;
                o.at = p; o.edge = edge; o.round = Rnd < .5f ? 1 : -1; o.woman = Rnd < .5f; o.size = (o.woman ? .93f : .98f) + Rnd * .07f; o.own = Rnd; o.beat = dice.Next(4) / 4f; o.shirt = dice.Next(64); o.trousers = dice.Next(64); o.fear = o.stuck = 0; o.way = Rnd < .2f ? Way.Stand : Way.Walk; o.rest = 6 + Rnd * 20; var way = In(x, z); o.heading = o.way == Way.Stand ? MathF.Atan2(-way.X, -way.Y) + (Rnd - .5f) * 1.6f : MathF.Atan2(-way.Y * o.round, way.X * o.round); return true;
            }
            o.way = Way.Off; return false;
        }
        public void Fill(Vector3 at) { for (int k = 0; k < wanted && k < all.Length; k++) Set(all[k], at, Vector3.Zero, 10, 110); }

        /// <summary>One step. you: the player's car, which nobody lets come too close.</summary>
        public void Step(in Traffic.You you, Vector3 eye, Vector3 ahead, float dt)
        {
            look -= dt; if (look < 0) { look = .3f; int set = 0; for (int k = 0; k < all.Length; k++) { var o = all[k]; if (o.way != Way.Off) { var d = o.at - you.at; float l = d.Length(); bool unseen = Vector3.Dot(o.at - eye, ahead) < 0; if (k < wanted ? l > 150 || l > 40 && unseen : unseen || l > 90) o.way = Way.Off; else continue; } if (k < wanted && set++ < 3) Set(o, you.at, ahead, 45, 130); } }
            var v = new Vector2(you.velocity.X, you.velocity.Z); float speed = v.Length(); var dir = speed > .5f ? v / speed : new Vector2(MathF.Sin(you.heading), MathF.Cos(you.heading)); var nose = new Vector2(MathF.Sin(you.heading), MathF.Cos(you.heading)); var right = new Vector2(nose.Y, -nose.X); turn++;
            for (int k = 0; k < all.Length; k++)
            {
                var o = all[k]; if (o.way == Way.Off) continue; var p = new Vector2(o.at.X, o.at.Z); var d = p - new Vector2(you.at.X, you.at.Z); float far = d.LengthSquared(); if (far > 3600 && ((turn + k) & 3) != 0) continue; float step = far > 3600 ? dt * 4 : dt;
                // Does the car come here within a second and a half?
                float along = Vector2.Dot(d, dir), side = d.X * dir.Y - d.Y * dir.X; if (speed > 2.5f && along > -2 && along < speed * 1.5f + 4 && Math.Abs(side) < 2.3f + along * .05f) { if (o.way != Way.Run) o.flee = new Vector2(dir.Y, -dir.X) * (Math.Abs(side) < .3f ? o.round : Math.Sign(side)); o.way = Way.Run; o.fear = 1.1f; }
                Vector2 go; float pace;
                if (o.way == Way.Run)
                {
                    o.fear -= step; pace = Dash; go = o.flee; if (city.Solid(new Vector3(p.X + go.X * .7f, o.at.Y, p.Y + go.Y * .7f), .25f)) { var w = Math.Abs(go.X) > Math.Abs(go.Y) ? new Vector2(0, dir.Y < 0 ? 1 : -1) : new Vector2(dir.X < 0 ? 1 : -1, 0); go = Vector2.Dot(w, dir) > 0 && Vector2.Dot(d, dir) < 1 ? -w : Vector2.Dot(d, dir) > 1 && speed > .5f && Vector2.Dot(w, dir) < 0 ? -w : w; } if (o.fear <= 0) { o.way = Way.Walk; o.stuck = 0; }
                }
                else if (o.way == Way.Stand) { o.rest -= step; if (o.rest < 0) { o.way = Way.Walk; o.rest = 20 + Rnd * 60; } o.beat = 0; if (far < 9) Aside(o, you, right, nose); continue; }
                else
                {
                    var g = In(p.X, p.Y); float e = o.edge - city.Inside(p.X, p.Y); var t = new Vector2(-g.Y, g.X) * o.round; go = Vector2.Normalize(t + g * Math.Clamp(e * 1.4f, -2.2f, 2.2f)); pace = Pace * (Math.Abs(e) > 2.5f ? 1.6f : 1); o.rest -= step; if (o.rest < 0) { o.rest = 5 + Rnd * 14; if (Math.Abs(e) < .4f && Rnd < .4f) { o.way = Way.Stand; o.heading = MathF.Atan2(-g.X, -g.Y); continue; } }
                }
                float want = MathF.Atan2(go.X, go.Y), off = MathF.IEEERemainder(want - o.heading, MathF.PI * 2); o.heading += Math.Clamp(off, -step * (o.way == Way.Run ? 14 : 5), step * (o.way == Way.Run ? 14 : 5)); float move = pace * step * o.size * Math.Clamp(1.4f - Math.Abs(off), .15f, 1); var next = new Vector2(p.X + MathF.Sin(o.heading) * move, p.Y + MathF.Cos(o.heading) * move);
                var to = new Vector3(next.X, 0, next.Y); to.Y = city.Height(next.X, next.Y); if (city.Solid(new Vector3(to.X, to.Y + .5f, to.Z), .22f)) { o.stuck += step; if (o.stuck > .8f) { o.round = -o.round; o.edge = 1.65f + Rnd * .5f; o.stuck = 0; } } else { o.at = to; o.stuck = Math.Max(0, o.stuck - step); }
                o.beat = (o.beat + step * (o.way == Way.Run ? 1.4f : 1.0f)) % 1; if (far < 36) Aside(o, you, right, nose);
            }
        }
        // Out of the outline of the car, by the shortest way.
        void Aside(One o, in Traffic.You you, Vector2 right, Vector2 nose)
        {
            var d = new Vector2(o.at.X - you.at.X, o.at.Z - you.at.Z); if (Math.Abs(o.at.Y - you.at.Y) > 2.2f) return; float a = Vector2.Dot(d, right), b = Vector2.Dot(d, nose); const float room = .42f; float side = you.half + room - Math.Abs(a), front = you.nose + room - b, back = b - you.tail + room; if (side <= 0 || front <= 0 || back <= 0) return;
            Vector2 w = side < front && side < back || side < 1.2f ? right * (a < 0 ? -side : side) : front < back ? nose * front : nose * -back; o.at.X += w.X; o.at.Z += w.Y; if (city.Solid(o.at + new Vector3(0, .5f, 0), .05f)) { o.way = Way.Off; return; } if (o.way != Way.Run) { o.way = Way.Run; o.flee = Vector2.Normalize(w); } o.fear = Math.Max(o.fear, .7f);
        }
    }
}
