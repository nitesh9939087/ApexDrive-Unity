using System;
using System.Collections.Generic;

namespace ApexDrive
{
    /// <summary>Drives like a person with two arrows on a phone, for tests: sees everything late, holds the gas, brakes too late.</summary>
    public sealed class Novice
    {
        public float bold = 1.45f, late = .22f; public int presses { get; private set; } int press; float button, steer; readonly Queue<(int side, bool brake, float t)> seen = new Queue<(int, bool, float)>(); float clock; int side; bool brakes;

        public Controls Drive(CarSim m, float aside, float dt)
        {
            var c = m.circuit; float v = Math.Max(0, m.forward), bend = c.Bend(c.Wrap(m.s + v * .42f + 4)), goal = Math.Abs(bend) > .004f ? Math.Sign(bend) * 3.6f : 0, off = goal - (m.x + aside * .35f); int want = press;
            if (press == 0 && Math.Abs(off) > 1.9f) want = Math.Sign(off); else if (press != 0 && off * press < .4f) want = 0; if (want != press) presses++; press = want; clock += dt; seen.Enqueue((press, v > c.LineSpeed(c.Wrap(m.s + v * .3f)) * bold, clock)); while (seen.Count > 0 && seen.Peek().t < clock - late) { var q = seen.Dequeue(); side = q.side; brakes = q.brake; }
            return new Controls { steer = Hand(ref button, ref steer, side, v, dt), throttle = brakes ? 0 : 1, brake = brakes ? 1 : 0 };
        }

        /// <summary>From an arrow that is pressed or not to a smooth wheel.</summary>
        public static float Hand(ref float button, ref float steer, float side, float v, float dt)
        {
            float high = Math.Clamp((v - 28) / 68, 0, 1); button += (side - button) * (1 - MathF.Exp(-dt * (side == 0 ? 18 : side * button < 0 ? 25 : 9.5f))); float raw = button * (.53f + .47f * Math.Abs(button)); steer += (raw - steer) * (1 - MathF.Exp(-dt * (raw * steer < 0 ? 34 : 18 - 5 * high))); if (side == 0 && Math.Abs(steer) < .002f) steer = 0; return steer;
        }
    }
}
