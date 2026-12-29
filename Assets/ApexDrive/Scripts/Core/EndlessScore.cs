using System;

namespace ApexDrive
{
    /// <summary>The rules of a ride on the endless road: metres, points for overtaking and for passing closely, and three lives. Without Unity, for the tests.</summary>
    public sealed class EndlessScore
    {
        public const int Lives = 3; public const float Repair = 10000;                       // a life comes back every ten kilometres
        public double metres; public float points; public int lives = Lives, overtakes, nears, chain, bestChain, crashes; public float left, fastest, safe, seconds, wrong; double repaired = Repair;
        /// <summary>What was won last, for the picture: points, and a number that grows with every gain.</summary>
        public int won, wins;
        /// <summary>By how much each gain counts: grows with every vehicle that was passed closely.</summary>
        public int Times => 1 + Math.Min(chain, 9);
        /// <summary>Seconds that a chain lasts without a new one.</summary>
        public float Lasts => Math.Max(3.2f, 6f - chain * .28f);
        public bool Over => lives <= 0;
        /// <summary>Credits for this ride.</summary>
        public int Credits => (int)(metres / 14 + points / 90);

        public void Drive(double at, float speed, bool wrongSide, float dt)
        {
            seconds += dt; double gone = Math.Max(0, at - metres); metres = Math.Max(metres, at); points += (float)gone * (speed > 55 ? 1.5f : 1); fastest = Math.Max(fastest, speed); safe = Math.Max(0, safe - dt);
            // On the side of those who come towards you: more points, and the chain does not run out.
            if (wrongSide && speed > 25) { wrong += dt; points += speed * dt * 1.5f; } else wrong = 0;
            if (chain > 0) { left -= dt * (speed < 17 ? 2.5f : wrong > 0 ? .4f : 1); if (left <= 0) { chain = 0; left = 0; } }
            if (metres > repaired) { repaired += Repair; if (lives < Lives) { lives++; Mended?.Invoke(); } }
        }
        public event Action Mended;

        /// <summary>Points for this, 0 for none.</summary>
        public int Count(in Happened h)
        {
            switch (h.what)
            {
                case Feat.Near: nears++; overtakes++; chain++; bestChain = Math.Max(bestChain, chain); left = Lasts; return Win((h.oncoming ? 250 : 120) * (h.gap < .4f ? 2 : 1) * Times);
                case Feat.Overtake: if (h.oncoming) return 0; overtakes++; if (chain > 0) left = Math.Min(Lasts, left + 1.2f); return Win(40 * Times);
                case Feat.Knock: if (h.power > 2) chain = 0; return 0;
                default: chain = 0; if (safe > 0) return 0; lives--; crashes++; safe = 3.4f; return 0;
            }
        }
        /// <summary>A clean slide has ended: its points count here too.</summary>
        public void Drift(int got) => Win(got);
        /// <summary>A mission is done.</summary>
        public void Bonus(int prize) => Win(prize);
        int Win(int n) { points += n; won = n; wins++; return n; }
    }
}
