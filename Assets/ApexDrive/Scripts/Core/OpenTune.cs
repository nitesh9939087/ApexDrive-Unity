using System;

namespace ApexDrive
{
    /// <summary>
    /// The same cars in the open world. On the circuits every car holds the road with two to four times its weight, as racing games want it. In streets with houses, traffic and trails that makes all cars the same:
    /// none of them ever comes to its limit. Here they drive nearer to real ones, still on the friendly side: who is too fast goes wide, weight is seen and felt, heavy cars need room and small ones are quick round a corner.
    /// The circuits and the endless road keep their numbers, for their best laps are kept. CarSim does this by itself as soon as it stands on an OpenMap.
    /// </summary>
    public static class OpenTune
    {
        static float Mix(float a, float b, float k) => a + (b - a) * Math.Clamp(k, 0, 1);
        const float G = 9.81f;

        public static void Put(CarSpec c)
        {
            if (c.open) return; c.open = true;
            // What the list of cars says (Cars.cs), read back from the numbers that it made: grip in slow and in fast bends, brakes, push off the line; 1 is the Formula car. heavy: 0 a light low car, 1 a tall heavy one; tail: how willingly its rear comes round.
            float slow = 1 - (1 - c.arcSlow / 50) / .62f, fast = 1 - (1 - c.arcFast / 62) / .62f, stop = c.arcBrakeSlow / 16, start = Math.Min(1, c.arcStart / 10.5f * (c.arcStart / 10.5f)), heavy = Math.Clamp((c.arcRoll / 4.1f - .8f) / .9f, 0, 1), tail = c.arcTail / .14f;

            c.weight = Bump.Weight(c.halfLength, c.halfWidth, c.roof, c.mechanicalLock < .4f);

            // Tyres: from 1.3 g for an old saloon to 2.2 g for a racing car, and more at the pace of a town, where a street is eight metres wide.
            c.arcSlow = G * (1.38f + 1.55f * (slow - .6f)); c.arcFast = G * (1.30f + 1.95f * (fast - .5f)); c.arcTown = .55f;
            // Brakes: from 100 km/h in 30 metres for a sports car, in 43 for an old one.
            c.arcBrakeSlow = 1.9f + 10.2f * stop; c.arcBrakeFast = 2.9f + 12.4f * stop;
            // The engine gets less to do with slow cars than with quick ones, so they lie further apart than on the circuits; the top speed stays.
            float work = Math.Min(1, .47f + .53f * start); c.arcWork *= work; c.arcStart *= .55f + .45f * work; c.arcBoost *= .72f;

            // Steering: a tight circle for car parks, and a wheel that a heavy car follows a moment later.
            c.mechanicalLock = Math.Max(c.mechanicalLock, .53f); c.arcTurn *= Mix(.82f, .62f, heavy); c.arcBack *= .72f; c.arcNose = Mix(15, 9.5f, heavy); c.arcBite = 5; c.arcReach = 1.16f; c.arcLift = .5f;
            c.arcCalm = 3.4f; c.arcRoll *= .82f; c.arcNod *= .86f; c.arcRise *= .8f; c.reverse = 8.3f; c.arcHoldBack = .42f;

            // Slides go further out at lower speed, and the car glides on instead of stopping across its way.
            c.slideFrom = 34 / 3.6f; c.arcHangGrip = 1.16f; c.arcEaseGrip = 1.2f; c.arcSpinSide = .8f * c.arcSlow; c.arcSpinAlong = 4.2f; c.arcSpinTurn = 2.55f - .55f * heavy + .2f * (tail - 1); c.arcSpinOut = 3.2f; c.arcLever = 6.5f; c.arcSoft = 1;

            // A wall that is only brushed lets the car go on.
            c.arcRub = 2; c.arcRubFree = 3;
        }
    }
}
