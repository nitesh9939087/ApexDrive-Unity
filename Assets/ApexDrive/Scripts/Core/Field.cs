using System;

namespace ApexDrive
{
    /// <summary>
    /// How hard the others make it for the person. The game learns how fast the person drives, lap by lap, and the level says how fast the others are against that:
    /// in ROOKIE a clean race wins, in RACER and EXPERT it takes a good one, CHAMPION does not come down to anybody. And they stay near, so that there is always somebody to fight with:
    /// who is far ahead waits, who is far behind hurries a little, but not so much that he drives past without a mistake of the person.
    /// The hand of the person is measured in the same way as the skill of a Pilot: the share of the speed in the bends that he drives.
    /// </summary>
    public static class Field
    {
        /// <summary>Somebody who has never driven: from the laps of drivers with arrow buttons in the test bench.</summary>
        public const float Fresh = .68f;
        // By level. The pace of the best and of the last of the others against that of the person; the slowest and the fastest hand that they drive with; how much who is ahead waits, how much one of the best hurries when he is behind, and how much the rest of them; metres that the first of them keeps ahead in the first half.
        static readonly float[] First = { .99f, 1.015f, 1.035f, 1.06f }, Last = { .93f, .955f, .975f, .99f }, Slowest = { .45f, .5f, .6f, .78f }, Fastest = { .8f, .88f, .95f, 1f }, Wait = { .2f, .17f, .14f, .12f }, Chase = { .2f, .2f, .2f, .15f }, Tail = { .06f, .07f, .08f, .06f }, Lead = { 45, 50, 50, 40 };
        // Pace of a lap by skill in the bends, .7 is 1. It is the same for all cars and tracks.
        static readonly float[] Paces = { .72f, .821f, .917f, 1, 1.071f, 1.136f, 1.196f, 1.25f }; const float From = .4f, Step = .1f;
        // For each car: the lap of the others with a skill of .7 against the ideal lap of the person's car.
        static readonly float[] Usual = { .720f, .689f, .681f, .696f, .694f, .708f, .696f, .702f, .677f, .688f, .704f, .683f, .707f, .685f, .697f, .697f, .721f, .704f, .720f };

        static float Pace(float skill) { float f = Math.Clamp((skill - From) / Step, 0, Paces.Length - 1.001f); int i = (int)f; return Paces[i] + (Paces[i + 1] - Paces[i]) * (f - i); }
        static float Skill(float pace) { int i = 0; while (i < Paces.Length - 2 && Paces[i + 1] < pace) i++; return From + Step * Math.Clamp(i + (pace - Paces[i]) / (Paces[i + 1] - Paces[i]), 0, Paces.Length - 1); }

        /// <summary>The skill of one of the others. place: on the grid, 0 is the first; hand: how the person drives, see Hand.</summary>
        public static float Skill(int level, int place, int cars, float hand)
        {
            level = Math.Clamp(level, 0, 3); float k = Math.Clamp(place / Math.Max(1f, cars - 1), 0, 1), best = Math.Clamp(Skill(Pace(hand) * First[level]), Slowest[level], Fastest[level]); return Skill(Pace(best) * (1 + (Last[level] / First[level] - 1) * k));
        }

        /// <summary>So many of the best fight with the person all race long.</summary>
        public const int Close = 3;
        /// <summary>How much harder or less hard he drives now. place: on the grid, 0 is the first; behind: metres that this driver is behind the person, below 0 ahead; left: share of the race that is still to go.</summary>
        public static float Push(int level, int place, float behind, float left)
        {
            level = Math.Clamp(level, 0, 3); bool close = place < Close;
            // The best stay in sight in front until the person is past the middle of the race, one after the other comes within reach. After that everybody drives his own pace, and the better one wins.
            if (close) behind += Lead[level] * (1 - .3f * place) * Math.Clamp((left - .2f - .12f * place) / .3f, 0, 1);
            if (behind < 0) return 1 - Math.Clamp((-behind - 25) / 180, 0, 1) * Wait[level];
            // Close behind he drives his own pace too: he passes when the person makes a mistake, not because he is allowed to be faster. In ROOKIE nobody comes flying in the last bends.
            return 1 + (close ? Math.Clamp((behind - 20) / 60, 0, 1) * Chase[level] * (level == 0 ? Math.Clamp(.3f + left * 2, 0, 1) : 1) : Math.Clamp((behind - 60) / 250, 0, 1) * Tail[level]);
        }

        /// <summary>Seconds of a lap at which the tyres of this car always hold as much as they can.</summary>
        public static float Ideal(CarSim car) { float t = 0; for (float d = 0; d < car.circuit.Length; d += 4) t += 4 / Math.Max(5, car.Allowed(d)); return t; }

        /// <summary>What a lap of the person says about his hand.</summary>
        public static float Hand(int car, float ideal, float lap) => Skill(ideal / Math.Max(1, lap) / (car >= 0 && car < Usual.Length ? Usual[car] : .7f));
        /// <summary>What a race already shows of a hand that is faster or slower than the others were told: they go along with it from the next lap on.</summary>
        public static float Fit(int level, float now, float before) => Math.Clamp(Pace(now) / Pace(before), level >= 3 ? .97f : .88f, 1.08f);
        /// <summary>The game learns quickly at first and never forgets all of it. laps: how many it has seen.</summary>
        public static float Learn(float hand, float lap, int laps) => hand + (Math.Clamp(lap, .45f, 1) - hand) * (laps < 1 ? .6f : laps < 4 ? .4f : .2f);
    }
}
