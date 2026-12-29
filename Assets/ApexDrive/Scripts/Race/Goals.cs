using System;
using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Three small aims for each race, so that every one of them has something to win, also for who does not come first. Each gives a star and credits.</summary>
    public sealed class Goals
    {
        public sealed class Goal { public string word; public Func<Game, bool> done; public bool early, won; }   // early: counts as soon as it is reached, not only at the flag
        public readonly List<Goal> all = new List<Goal>(3); public int won, prize, from; float look;
        const string Key = "apex-stars"; public static int Stars { get => PlayerPrefs.GetInt(Key, 0); set { Save.Touched++; PlayerPrefs.SetInt(Key, value); } }
        /// <summary>What the stars make of a driver.</summary>
        static readonly string[] Ranks = { "NEWCOMER", "TALENT", "PRO", "STAR", "MASTER", "LEGEND" }; static readonly int[] From = { 0, 6, 18, 36, 60, 100 };
        static int Step_ { get { int i = From.Length - 1; while (i > 0 && Stars < From[i]) i--; return i; } }
        public static string Rank => Ranks[Step_];
        /// <summary>How far it is to the next rank: 0 to 1, and the stars it takes. 0 stars at the last one.</summary>
        public static float Way(out int next) { int i = Step_; next = i < From.Length - 1 ? From[i + 1] : 0; return next == 0 ? 1 : (Stars - From[i]) / (float)(next - From[i]); }

        public void Fresh(Game g)
        {
            all.Clear(); won = prize = 0; look = 0; from = g.order.IndexOf(g.me) + 1; var s = g.save; int level = Mathf.Clamp(s.level, 0, 3), laps = Mathf.Max(1, g.laps), cars = Mathf.Max(2, g.order.Count), turn = s.races; bool heavy = s.handling == 0;
            void Add(string word, Func<Game, bool> done, bool early) => all.Add(new Goal { word = word, done = done, early = early });
            // A place: easier for beginners, and every third race for a real win.
            int place = Mathf.Clamp(turn % 3 == 2 ? 1 : turn % 3 == 1 ? 2 + level / 2 : 3 + level, 1, Mathf.Max(1, cars - 1)); Add(place == 1 ? "WIN THE RACE" : "FINISH IN THE TOP " + place, x => x.me.place <= place, false);
            if (heavy)
            {
                int passes = Mathf.Min(3 + laps, cars - 2 + laps), bends = 4 * laps + 2, boosts = 2 * laps + 1;
                switch (turn % 3) { case 0: Add("OVERTAKE " + passes + " CARS", x => x.rewards.passes >= passes, true); break; case 1: Add(bends + " FAST CORNERS", x => x.rewards.bends >= bends, true); break; default: Add("USE BOOST " + boosts + " TIMES", x => x.rewards.boosts >= boosts, true); break; }
                var track = Tracks.Of(g.Track); float lap = track.goals[level] + (g.light_.Look.wet > .5f ? track.rain : 0) + Mathf.Ceil(Cars.Of(g.Car).later * track.goals[level] / Tracks.All[0].goals[level]); int hits = laps;
                switch (turn % 4) { case 0: case 2: Add(hits == 1 ? "AT MOST 1 HARD HIT" : "AT MOST " + hits + " HARD HITS", x => x.rewards.hits <= hits, false); break; case 1: Add("A LAP UNDER " + Ui.Clock(lap).Substring(0, 6), x => x.me.bestLap > 0 && x.me.bestLap < lap, true); break; default: Add("OVERTAKE VERY CLOSELY " + (1 + laps) + " TIMES", x => x.rewards.close >= 1 + laps, true); break; }
            }
        }

        public void Step(Game g, float dt)
        {
            look -= dt; if (look > 0 || g.me.finished) return; look = .3f; foreach (var a in all) if (a.early && !a.won && a.done(g)) { a.won = true; g.sounds.Play("win_0", .35f); g.hud.Toast("GOAL: " + a.word, Ui.Accent, false); return; }
        }

        /// <summary>At the flag: counts what was reached and keeps the stars.</summary>
        public int Finish(Game g)
        {
            won = 0; foreach (var a in all) { a.won |= a.done(g); if (a.won) won++; } prize = won * (80 + 40 * Mathf.Clamp(g.save.level, 0, 3)); if (won > 0) { Stars += won; PlayerPrefs.Save(); } return prize;
        }

        /// <summary>A star, full or empty.</summary>
        public static RectTransform Star(Transform to, Vector2 anchor, float x, float y, float size, bool full)
        {
            var all = Ui.Box(to, "Star", anchor, new Vector2(.5f, .5f), x, y, size, size); Vector2 mid = new Vector2(.5f, .5f); Shape One(float r, float thick, Color tone) { var b = Ui.Box(all, "Line", mid, mid, 0, 0, size, size); var s = b.gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.closed = true; s.thick = thick; s.color = tone; s.raycastTarget = false; var p = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5, q = i % 2 == 0 ? r : r * .46f; p[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * q; } s.path = p; return s; }
            float h = size * .5f; if (!full) { One(h * .9f, 2, new Color(1, 1, 1, .4f)); return all; } One(h * .86f, size * .16f, Ui.Accent); One(h * .52f, size * .26f, Ui.Accent); One(h * .2f, size * .2f, Ui.Accent); return all;
        }
    }
}
