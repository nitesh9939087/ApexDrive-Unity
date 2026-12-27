using System;

namespace ApexDrive
{
    /// <summary>
    /// What a turn of the wheel means for a thumb on a glass. The wheel says how fast the car goes to the side of the road;
    /// let go, and it runs along with the road again, without the counter-steering that needs a real wheel in real hands.
    /// Bends still pull the car out, a full turn is always all that the tyres can do, and the speed is left alone.
    /// </summary>
    public sealed class WheelHelp
    {
        public float aside = 9.5f, quick = 5.2f, share = .72f;     // metres per second to the side at full turn; how quickly the way follows; part of the bend that needs no hand

        public float Steer(CarSim me, float hand, float help)
        {
            float v = me.forward; if (help <= 0 || v < 3) return hand; var c = me.circuit; help *= Math.Min(1, (v - 3) / 5);
            // The way of the car against the way of the road, a moment ahead because wheels and tyres need a moment too.
            float at = c.Wrap(me.s + v * .10f); var h = c.Heading(at); float off = Turn(me.heading + me.slide + me.yawRate * .06f - MathF.Atan2(h.X, h.Z)), bend = c.Bend(at);
            // Near a wall the wheel moves the car only as far as there is room.
            float side = hand * aside, soon = me.x + v * MathF.Sin(off) * .22f, room = (side > 0 ? c.WallRight(at) - soon : c.WallLeft(at) + soon) - 1.15f, most = Math.Max(.25f, room * 2.4f); if (Math.Abs(side) > most) side = Math.Sign(side) * most;
            float want = bend * share + (Math.Clamp(side / v, -.5f, .5f) - off) * quick / v, steer = want / me.TightestBend(v);
            return Math.Clamp(hand + (steer - hand) * help, -1, 1);
        }
        static float Turn(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }
    }
}
