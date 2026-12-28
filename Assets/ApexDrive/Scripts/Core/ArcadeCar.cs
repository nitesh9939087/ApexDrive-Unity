using System;

namespace ApexDrive
{
    /// <summary>
    /// The driving of Arcade Car Physics by Sergey Makeev (github.com/SergeyMakeev/ArcadeCarPhysics, MIT licence), made for games like GTA, with the numbers of the car in his own scene:
    /// how far and how quickly the front wheels turn at each speed, how they come back by themselves, and tyres that take away a fixed part of what the car goes to the side in every step.
    /// So the car goes where its wheels point, a tap moves it a little and an arrow that is held turns it hard, and a bend takes no speed away.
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
        const float First = .3f, Press = 5, Quicker = 1.3f;   // his keys: 3 a second, and his turn as it is; a thumb on glass is later than a finger on a key, so here both are quicker

        /// <summary>
        /// From an arrow that is pressed or not to the front wheels. button: how far the arrow counts as pressed, -1 to 1; wheel: share of the furthest turn at this speed, -1 to 1.
        /// One thing is easier than in his car: the other arrow first brings the wheels back as fast as letting go does.
        /// </summary>
        public static float Hand(ref float button, ref float wheel, float side, float v, float dt)
        {
            float kmh = Math.Abs(v) * 3.6f, most = At(limit, kmh), home = At(back, kmh) / most * Math.Clamp(kmh / 2, 0, 1) * dt;
            if (side * button <= 0) button = 0; if (side == 0 || side * wheel < 0) wheel = Math.Sign(wheel) * Math.Max(0, Math.Abs(wheel) - home);
            if (side == 0) return wheel; button = Math.Sign(side) * Math.Min(Math.Abs(side), Math.Max(Math.Abs(button), First) + Press * dt); float far = Math.Abs(side);
            float to = wheel + button * At(turn, kmh) * 50 * Quicker / most * dt; return wheel = Math.Abs(wheel) > far ? Math.Sign(wheel) * Math.Max(far, Math.Abs(wheel) - home) : Math.Clamp(to, -far, far);
        }
    }
}
