using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Cars that touch each other in the open world, seen from above: how heavy they are, who gives way how far, and how a car that was hit slides until it stands. Unity finds the places where they touch; here stands what it means.</summary>
    public static class Bump
    {
        /// <summary>One car as a box: where it is, which way it looks (length 1), half its length and width, kilograms, how fast it goes and turns (to the right positive, radians a second).</summary>
        public struct Box { public Vector2 at, ahead, v; public float half, wide, mass, spin; public float Turning => mass * (half * half + wide * wide) / 3; public Vector2 Right => new Vector2(ahead.Y, -ahead.X); }

        /// <summary>What a car weighs in truth, kg, by its size: 1.3 t for a small one, 2 t for an SUV, 8 t for a bus. In the physics all cars of CarSim have the same mass, because their springs and tyres are made for it.</summary>
        public static float Weight(float half, float wide, float high, bool openWheels = false) => openWheels ? 800 : 350 + 95 * 4 * half * wide * high;

        // Turning to the right moves a place at l by spin * (l.Y, -l.X).
        static Vector2 Turn(Vector2 l) => new Vector2(l.Y, -l.X);
        const float Back = .1f;   // how much of the speed into each other comes back: bodies crumple, they do not bounce

        /// <summary>Two cars run into each other: both speeds and turnings change by the weight of each. power: metres a second into each other; way: from a to b; where: the place. False: they do not touch.</summary>
        public static bool Hit(ref Box a, ref Box b, out float power, out Vector2 way, out Vector2 where, out float deep)
        {
            power = 0; where = default; deep = 1e9f; way = default; Vector2 d = b.at - a.at, ra = a.Right, rb = b.Right;
            for (int k = 0; k < 4; k++)
            {
                var w = k == 0 ? a.ahead : k == 1 ? ra : k == 2 ? b.ahead : rb; float away = Vector2.Dot(d, w), reach = Math.Abs(Vector2.Dot(a.ahead, w)) * a.half + Math.Abs(Vector2.Dot(ra, w)) * a.wide + Math.Abs(Vector2.Dot(b.ahead, w)) * b.half + Math.Abs(Vector2.Dot(rb, w)) * b.wide, over = reach - Math.Abs(away);
                if (over <= 0) return false; if (over < deep) { deep = over; way = away < 0 ? -w : w; }
            }
            int many = 0; for (int e = 0; e < 4; e++)
            {
                float sx = (e & 1) * 2 - 1, sy = (e >> 1) * 2 - 1; var p = a.at + ra * (sx * a.wide) + a.ahead * (sy * a.half); if (Math.Abs(Vector2.Dot(p - b.at, rb)) < b.wide + .02f && Math.Abs(Vector2.Dot(p - b.at, b.ahead)) < b.half + .02f) { where += p; many++; }
                p = b.at + rb * (sx * b.wide) + b.ahead * (sy * b.half); if (Math.Abs(Vector2.Dot(p - a.at, ra)) < a.wide + .02f && Math.Abs(Vector2.Dot(p - a.at, a.ahead)) < a.half + .02f) { where += p; many++; }
            }
            where = many > 0 ? where / many : (a.at + b.at) / 2; Vector2 la = where - a.at, lb = where - b.at, rel = b.v + Turn(lb) * b.spin - a.v - Turn(la) * a.spin; power = -Vector2.Dot(rel, way); if (power <= 0) { power = 0; return true; }
            float ta = Vector2.Dot(Turn(la), way), tb = Vector2.Dot(Turn(lb), way), push = power * (1 + Back) / (1 / a.mass + 1 / b.mass + ta * ta / a.Turning + tb * tb / b.Turning);
            a.v -= way * (push / a.mass); a.spin -= ta * push / a.Turning; b.v += way * (push / b.mass); b.spin += tb * push / b.Turning; return true;
        }

        /// <summary>A car that was hit and has nobody at the wheel for a moment: its tyres let it roll on, hold it hard against sliding to the side, and stop its turning.</summary>
        public static void Slide(ref Vector3 v, ref float spin, Vector3 ahead, bool heavy, float dt)
        {
            var right = new Vector3(ahead.Z, 0, -ahead.X); float along = v.X * ahead.X + v.Z * ahead.Z, side = v.X * right.X + v.Z * right.Z, rolls = 3.2f * dt, holds = (heavy ? 5.5f : 7.5f) * dt;
            along -= Math.Clamp(along, -rolls, rolls); side -= Math.Clamp(side, -holds, holds); float slow = Math.Abs(along) + Math.Abs(side); spin *= MathF.Exp(-dt * (1.3f + 4 * MathF.Exp(-slow * .35f))); v = ahead * along + right * side + Vector3.UnitY * v.Y;
        }
    }
}
