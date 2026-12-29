using System;

namespace ApexDrive
{
    /// <summary>
    /// The driving of Arcade Car Physics by Sergey Makeev (github.com/SergeyMakeev/ArcadeCarPhysics, MIT licence), made for games like GTA, with the numbers of the car in his own scene:
    /// how far the front wheels turn at each speed, how they come back by themselves, and tyres that take away a fixed part of what the car goes to the side in every step.
    /// So the car goes where its wheels point, a tap moves it a little and an arrow that is held turns it hard, and a bend takes no speed away. How quickly an arrow turns the wheels is made for thumbs, see Hand.
    /// </summary>
    public static class ArcadeCar
    {
        // Unity's curves: time, value, slope.
        public readonly struct Key { public readonly float t, v, s; public Key(float t, float v, float s) { this.t = t; this.v = v; this.s = s; } }
        static float At(Key[] k, float x)
        {
            if (x <= k[0].t) return k[0].v; if (x >= k[k.Length - 1].t) return k[k.Length - 1].v; int i = 0; while (x > k[i + 1].t) i++;
            float d = k[i + 1].t - k[i].t, u = (x - k[i].t) / d, u2 = u * u, u3 = u2 * u; return (2 * u3 - 3 * u2 + 1) * k[i].v + (u3 - 2 * u2 + u) * d * k[i].s + (3 * u2 - 2 * u3) * k[i + 1].v + (u3 - u2) * d * k[i + 1].s;
        }
        // Over the speed in km/h. Furthest turn of the front wheels, degrees; how fast an arrow turns them, degrees in each of his 50 steps a second; how fast they come back, degrees a second.
        static readonly Key[] limit = { new Key(0, 40.08618f, -.3749111f), new Key(197.41309f, 4.065192f, -.01809133f) };
        static readonly Key[] turn = { new Key(0, 6, -.4193606f), new Key(6.8692474f, 2.9183295f, -.111321695f), new Key(35.626457f, 1.3433164f, -.028252108f), new Key(99.76825f, .38061523f, -.0060552335f) };
        static readonly Key[] back = { new Key(.8945923f, 50.282104f, .039620772f), new Key(99.79596f, 54.96643f, -.01015079f) };

        const float Degree = MathF.PI / 180;
        /// <summary>How far the front wheels turn at this speed (m/s), radians.</summary>
        public static float Limit(float v) => At(limit, Math.Abs(v) * 3.6f) * Degree;
        /// <summary>What his tyres take away of the speed to the side, share in a second: friction .6, half of it in each of 50 steps.</summary>
        public const float Hold = .6f * .5f * 50;
        // For a thumb on a glass, which is later than a finger on a key and cannot press half: the first part of the way at once, so that the car answers a tap and a longer press turns it further in the same measure;
        // the rest little by little, and home at once. Shares of the furthest turn at this speed, in a second.
        const float First = .42f, Leap = 14, Grow = 2.4f, Home = 9;

        /// <summary>
        /// From an arrow that is pressed or not to the front wheels. button: how far the arrow counts as pressed, -1 to 1; wheel: share of the furthest turn at this speed, -1 to 1.
        /// His keys turn the wheels by so many degrees in a second, which is slow at 50 to 130 km/h; here they never take longer than a thumb needs.
        /// </summary>
        public static float Hand(ref float button, ref float wheel, float side, float v, float dt)
        {
            float kmh = Math.Abs(v) * 3.6f, most = At(limit, kmh), home = Math.Max(Home, At(back, kmh) / most) * Math.Clamp(kmh / 2, 0, 1) * dt, far = Math.Abs(side);
            if (side == 0 || side * wheel < 0) { wheel = Math.Sign(wheel) * Math.Max(0, Math.Abs(wheel) - home); if (side == 0) { button = 0; return wheel; } }
            button = side; if (Math.Abs(wheel) > far) return wheel = Math.Sign(wheel) * Math.Max(far, Math.Abs(wheel) - home);
            float now = Math.Abs(wheel), first = First * far; if (now < first) now = Math.Min(first, now + Leap * dt); else now = Math.Min(far, now + Math.Max(Grow, At(turn, kmh) * 50 / most) * dt); return wheel = Math.Sign(side) * now;
        }
    }
}
