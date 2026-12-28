using System;
namespace ApexDrive { static partial class T {
    static void Firsts() { foreach (bool one in new[] { false, true }) { Console.Write(one ? "one way: " : "both ways: "); for (int s = 1; s < 12; s++) Console.Write(s + " " + new EndlessMissions(s, one).goal + "  "); Console.WriteLine(); } }
    // The missions: each can be done, what must break them breaks them, they come round again and ask for more.
    static void Tasks()
    {
        int bad = 0; void Must(bool ok, string what) { if (!ok) { bad++; Console.WriteLine("  WRONG: " + what); } }
        foreach (bool one in new[] { false, true }) for (int seed = 0; seed < 200; seed++)
        {
            var m = new EndlessMissions(seed, one); int told = 0, paid = 0; m.Done += q => { told++; paid += q.prize; }; Must(m.goal != Goal.Drift && m.goal != Goal.Fast, "the first one is hard: " + m.goal); var seen = new System.Collections.Generic.HashSet<Goal>(); Goal last = (Goal)99;
            for (int k = 0; k < 14; k++)
            {
                Must(m.goal != last, "twice the same"); last = m.goal; if (k < 4) seen.Add(m.goal); Must(!one || m.goal != Goal.Oncoming, "nobody comes towards one here"); int done = m.done; if (seed == 3 && !one) Console.WriteLine($"  {m.Words(true),-26} {m.Words(false),-28} +{m.prize}");
                var near = new Happened { what = Feat.Near }; var pass = new Happened { what = Feat.Overtake }; var crash = new Happened { what = Feat.Crash }; var facing = new Happened { what = Feat.Near, oncoming = true };
                switch (m.goal)
                {
                    case Goal.Nears: for (int i = 0; i < m.need - 1; i++) m.Count(near); m.Count(crash); Must(m.done == done, "too early"); m.Count(near); break;
                    case Goal.Clean: for (int i = 0; i < m.need - 1; i++) m.Count(pass); m.Count(crash); Must(m.have == 0, "a crash must start it anew"); for (int i = 0; i < m.need - 1; i++) m.Count(i % 2 == 0 ? pass : near); m.Count(new Happened { what = Feat.Overtake, oncoming = true }); Must(m.done == done, "who comes towards you is not overtaken"); m.Count(pass); break;
                    case Goal.Fast: for (int i = 0; i < 1000; i++) m.Step(.02f, .9f, 45, 0, false, 0); Must(m.have == 0, "45 m/s is too slow"); for (int i = 0; i < m.need - 1; i++) m.Step(.02f, 1, 51, 0, false, 0); Must(m.done == done, "too early"); m.Step(.02f, 1.5f, 51, 0, false, 0); break;
                    case Goal.Drift: for (int i = 1; i < 150; i++) m.Step(.02f, 1, 40, i, false, 0); m.Step(.02f, 1, 40, 0, true, 0); Must(m.have == 0, "a slide into the rail counts nothing"); for (int i = 1; i <= 120; i++) m.Step(.02f, 1, 40, i, false, 0); m.Step(.02f, 1, 40, 0, false, 0); Must(Math.Abs(m.have - 120) < .01f, "a clean slide stays"); for (int i = 1; m.done == done && i < 900; i++) m.Step(.02f, 1, 40, i, false, 0); break;
                    case Goal.Oncoming: m.Count(near); Must(m.have == 0, "only those who come towards one"); for (int i = 0; i < m.need; i++) m.Count(facing); break;
                    default: for (int i = 1; i < m.need; i++) { Must(m.done == done, "too early"); m.Step(.02f, 1, 40, 0, false, i); } break;
                }
                Must(m.done == done + 1 && told == m.done, "not done: " + m.goal + " " + m.have + "/" + m.need); Must(m.resting, "no pause"); m.Count(near); for (int i = 0; i < 130; i++) m.Step(.02f, 1, 40, 0, false, 0); Must(!m.resting, "the next one does not come"); Must(m.goal == Goal.Chain || m.have == 0, "it begins with something: " + m.goal + " " + m.have);
            }
            Must(seen.Contains(Goal.Nears) && seen.Contains(Goal.Clean) && seen.Contains(Goal.Fast) && seen.Contains(Goal.Drift), "the four main ones come first"); Must(m.round >= 2 && paid > 9000, "it does not grow");
        }
        Console.WriteLine("Tasks: " + (bad == 0 ? "all right, 400 rides of 14 missions" : bad + " wrong"));
    }
} }
