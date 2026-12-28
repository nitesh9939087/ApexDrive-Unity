using System;

namespace ApexDrive
{
    public enum Goal { Nears, Clean, Fast, Drift, Oncoming, Chain }

    /// <summary>Small tasks on the endless road, one after the other and without an end: pass closely, overtake without a crash, drive fast, slide cleanly. Without Unity, for the tests.</summary>
    public sealed class EndlessMissions
    {
        public const float Quick = 180 / 3.6f;                                               // m/s for the fast ones
        const float Pause = 2.5f;                                                            // seconds between two
        /// <summary>What is asked for now, how much of it is needed and how much is there: a number, or metres.</summary>
        public Goal goal { get; private set; } public int need { get; private set; } public float have { get; private set; } public int prize { get; private set; }
        /// <summary>Done in this ride. round: how often all of them have come; each time they ask for more.</summary>
        public int done { get; private set; } public int round { get; private set; } public bool resting => rest > 0; public float Share => Math.Clamp(have / need, 0, 1);
        public event Action<EndlessMissions> Done;
        readonly Goal[] order; int at; float rest, slid, before; bool twoWay;

        public EndlessMissions(int seed, bool oneWay)
        {
            twoWay = !oneWay; order = oneWay ? new[] { Goal.Nears, Goal.Clean, Goal.Fast, Goal.Drift, Goal.Chain } : new[] { Goal.Nears, Goal.Clean, Goal.Fast, Goal.Drift, Goal.Oncoming, Goal.Chain };
            // The four main ones come first, in another order for each ride; the first is always an easy one.
            var dice = new Random(seed); for (int i = 3; i > 1; i--) { int j = 1 + dice.Next(i); (order[i], order[j]) = (order[j], order[i]); } if (dice.Next(2) == 0) (order[0], order[1]) = (order[1], order[0]); if (order[0] == Goal.Drift || order[0] == Goal.Fast) { int j = Array.IndexOf(order, Goal.Nears); (order[0], order[j]) = (order[j], order[0]); } Next();
        }

        void Next()
        {
            goal = order[at % order.Length]; round = at / order.Length; at++; have = slid = 0; int more = Math.Min(round, 4);
            need = goal switch { Goal.Nears => 5 + 2 * more, Goal.Clean => 10 + 5 * more, Goal.Fast => 1000 + 500 * more, Goal.Drift => 200 + 100 * more, Goal.Oncoming => 3 + more, _ => 4 + more };
            prize = (goal switch { Goal.Nears => 600, Goal.Clean => 600, Goal.Fast => 700, Goal.Drift => 800, Goal.Oncoming => 900, _ => 800 }) + 300 * more;
        }

        /// <summary>gone: metres since the last step. drift: metres of the slide that runs now, 0 when none does. spoiled: that slide ended by touching something.</summary>
        public void Step(float dt, float gone, float speed, float drift, bool spoiled, int chain)
        {
            if (rest > 0) { before = drift; if ((rest -= dt) <= 0) Next(); return; }
            if (goal == Goal.Fast && speed >= Quick) have += Math.Max(0, gone);
            if (goal == Goal.Chain) have = Math.Max(0, chain + 1 > 1 ? chain + 1 : 0);
            if (goal == Goal.Drift) { if (drift < before && !spoiled) slid += before; have = slid + drift; } before = drift;
            Look();
        }
        public void Count(in Happened h)
        {
            if (rest > 0) return; switch (goal)
            {
                case Goal.Nears: if (h.what == Feat.Near) have++; break;
                case Goal.Oncoming: if (h.what == Feat.Near && h.oncoming) have++; break;
                case Goal.Clean: if (h.what == Feat.Crash) have = 0; else if (h.what == Feat.Near || h.what == Feat.Overtake && !h.oncoming) have++; break;
                case Goal.Fast: if (h.what == Feat.Crash) have = 0; break;
            }
            Look();
        }
        void Look() { if (have < need) return; have = need; done++; rest = Pause; Done?.Invoke(this); }

        /// <summary>As the person reads it. km: false for miles.</summary>
        public string Words(bool km)
        {
            string Far(float m) => km ? m < 1000 ? m.ToString("0") + " M" : (m / 1000).ToString(m % 1000 == 0 ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture) + " KM" : m < 1000 ? (m * 3.28084f / 50 + .5f < 1 ? 0 : (int)(m * 3.28084f / 50 + .5f) * 50) + " FT" : (m / 1609.34f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " MI";
            return goal switch { Goal.Nears => need + " NEAR MISSES", Goal.Clean => need + " OVERTAKES, NO CRASH", Goal.Fast => Far(need) + (km ? " AT 180+ KM/H" : " AT 112+ MPH"), Goal.Drift => Far(need) + " CLEAN DRIFT", Goal.Oncoming => need + " ONCOMING NEAR MISSES", _ => "MAKE AN x" + need + " CHAIN" };
        }
        /// <summary>How far it is: "3/5", "640 M".</summary>
        public string Count(bool km) => goal == Goal.Fast || goal == Goal.Drift ? km ? (int)have + " M" : (int)(have * 3.28084f) + " FT" : (int)have + "/" + need;
    }
}
