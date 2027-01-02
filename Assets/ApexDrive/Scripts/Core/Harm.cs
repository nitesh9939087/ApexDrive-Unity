using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The condition of a car of the open world: whole when it comes from the workshop, worse after each hard blow. A tired car is a little weaker, pulls to one side, smokes and at last only crawls,
    /// but it always drives: to the workshop everybody comes by himself. Plain numbers; Race/Harm.cs brings the blows, Vehicle/Dents.cs shows them.
    /// </summary>
    public sealed class Harm
    {
        public const int Front = 0, Rear = 1, Left = 2, Right = 3, Engine = 4, Zones = 5;
        /// <summary>From here on one feels it, and from here on it smokes.</summary>
        public const float Felt = .6f, Smokes = .3f;
        /// <summary>As whole as this a car can be made by anybody, with a hammer and some tape: it does not smoke any more and drives well enough. For who has no coins.</summary>
        public const float Basic = .5f;
        /// <summary>A car that is quite broken still goes as fast as this, metres per second.</summary>
        public const float Crawl = 30 / 3.6f;
        /// <summary>Blows up to this strength (metres per second that the car loses or gains by it) leave nothing behind.</summary>
        public const float Free = 3.5f;

        /// <summary>The car of the person in the open world; null where nothing breaks.</summary>
        public static Harm Now;
        /// <summary>How whole his car is, 0 to 1; 1 where there is none.</summary>
        public static float Health => Now == null ? 1 : Now.whole;
        /// <summary>What the workshop takes to make it as whole as that: 20 to 250 coins by the damage and by what the car costs, 0 when there is nothing to do.</summary>
        public static int RepairPrice(float upTo = 1) => Now == null ? 0 : Price(Now.whole, upTo, Now.coins);
        /// <summary>The workshop: as whole as that, at once. Dents go with it when it is made quite whole.</summary>
        public static void Repair(float upTo = 1) => Now?.Mend(upTo);

        /// <summary>The whole car, and each of its parts, 0 to 1.</summary>
        public float whole = 1; public readonly float[] zone = { 1, 1, 1, 1, 1 };
        /// <summary>What the car costs in the shop, how many kilograms it weighs, and how well it stands rough ground (CarSpec.rough).</summary>
        public int coins; public float weight = 1500, rough;
        /// <summary>Goes up with each blow that left something behind, and with each repair: for who shows or keeps it.</summary>
        public int blows, repairs;

        /// <summary>Another car, or the same one on another day. What is kept of it is one number, so all its parts are as good as the whole.</summary>
        public void Take(float health, int coins, float weight, float rough)
        {
            whole = Clean(health); for (int i = 0; i < Zones; i++) zone[i] = whole; this.coins = coins; this.weight = weight; this.rough = rough; blows = repairs = 0;
        }
        static float Clean(float v) => float.IsNaN(v) ? 1 : Math.Clamp(v, 0, 1);

        /// <summary>How much of a car a blow takes that changes its speed by so many metres per second: 30 km/h about 7 %, 50 about 17 %, 100 nearly a half. One blow alone never finishes a car.</summary>
        public static float Of(float power) => power <= Free ? 0 : Math.Min(.8f, .62f * MathF.Pow((power - Free) / 30, 1.2f));

        /// <summary>A blow. from: where it came from, seen from the car (right, up, ahead), of any length; power: metres per second that the car lost or gained. What it took is given back.</summary>
        public float Blow(Vector3 from, float power)
        {
            // Heavy cars have more metal in front of the people.
            float took = Of(power) * Math.Clamp(MathF.Pow(1500 / Math.Max(600, weight), .35f), .8f, 1.15f); if (took <= 0) return 0;
            float side = Math.Abs(from.X), along = Math.Abs(from.Z); int where = along >= side ? from.Z >= 0 ? Front : Rear : from.X >= 0 ? Right : Left; Lose(where, took, where == Front ? 1.15f : where == Rear ? .7f : .85f); return took;
        }
        /// <summary>The belly came down on the ground with so many metres per second. Jumping is what the ramps are for: only hard landings cost something, and cars for rough ground stand more.</summary>
        public float Land(float power)
        {
            float took = .4f * Of((power - 3) * (1 - .35f * rough)); if (took <= 0) return 0; Lose(Front, took * .5f, .5f); Lose(Rear, took * .5f, .5f); return took;
        }
        /// <summary>A lamp or a sign was run over, so many metres per second fast.</summary>
        public float Post(float speed) { float took = Math.Min(.045f, .0012f * Math.Max(0, speed - 3)); if (took > 0) Lose(Front, took, .6f); return took; }

        void Lose(int where, float took, float engine)
        {
            whole = Math.Max(0, whole - took); for (int i = 0; i < 4; i++) zone[i] = Math.Max(0, zone[i] - took * (i == where ? 1.7f : .6f)); zone[Engine] = Math.Max(0, zone[Engine] - took * engine); blows++;
        }

        /// <summary>As whole as that, or as it is if it is better.</summary>
        public void Mend(float upTo = 1)
        {
            upTo = Clean(upTo); if (whole >= upTo && upTo < 1) return; whole = Math.Max(whole, upTo); for (int i = 0; i < Zones; i++) zone[i] = Math.Max(zone[i], upTo); repairs++;
        }

        public static int Price(float whole, float upTo, int coins)
        {
            float gone = Math.Clamp(upTo, 0, 1) - whole; if (gone < .012f) return 0; float all = 90 + 160 * Math.Clamp(coins / 10000f, 0, 1); return Math.Clamp((int)MathF.Round(all * MathF.Pow(gone, .85f) / 5) * 5, 20, 250);
        }

        // --- What the driver feels of it ------------------------------------------------------------------------------
        /// <summary>How much of its power the engine still has. Never so little that the car could not climb out of somewhere.</summary>
        public float Power => whole >= Felt ? 1 : whole >= Smokes ? Mix(.82f, 1, (whole - Smokes) / (Felt - Smokes)) : Mix(.6f, .82f, whole / Smokes);
        /// <summary>It goes no faster than this, metres per second. Falls evenly from a pace that hardly any road allows down to a crawl.</summary>
        public float Fastest => whole >= Smokes ? 999 : Mix(Crawl, 210 / 3.6f, MathF.Pow(whole / Smokes, .8f));
        /// <summary>How far the steering wheel stands aside by itself, -1 to 1: towards the side that was hit, so little that one thumb holds it.</summary>
        public float Pull
        {
            get { if (whole >= Felt) return 0; float bad = 1 - whole / Felt, aside = zone[Left] - zone[Right]; return Math.Clamp(Math.Clamp(aside * 4, -1, 1) * .045f * bad, -.045f, .045f); }
        }
        /// <summary>White smoke from the bonnet, 0 to 1.</summary>
        public float Smoke => Math.Clamp(1 - Math.Min(whole, zone[Engine]) / Smokes, 0, 1) is var s && s > 0 ? .25f + .75f * s : 0;
        static float Mix(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0, 1);

        /// <summary>What the car makes of gas and steering in this condition. speed: metres per second over the ground, forwards.</summary>
        public void Hands(ref float gas, ref float steer, ref bool boost, float speed)
        {
            if (whole >= Felt) return; gas *= Power; if (whole < Smokes) { boost = false; gas *= Math.Clamp((Fastest - speed) / 2.5f + .15f, 0, 1); } steer = Math.Clamp(steer + Pull * Math.Clamp((speed - 4) / 10, 0, 1), -1, 1);
        }
    }
}
