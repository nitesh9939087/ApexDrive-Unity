using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The page of the championship: the five races at the left, the points of everybody at the right.</summary>
    public sealed partial class Menus
    {
        Text seasonTitle, seasonNote; RectTransform seasonRaces, seasonRows; Tap seasonGo, seasonNew; GameObject seasonLevel; float sure = -9; int against;

        void SeasonPage()
        {
            Ui.Button(pages["Home"].transform, "CHAMPIONSHIP", BL, BL, 390, 186, 214, 62, () => Open("Season"), false, 25);
            var p = Page("Season"); Side(p, 760); seasonTitle = Ui.Label(p, "CHAMPIONSHIP", 74, Ui.Text, TL, 44, -26, 640, 80, TextAnchor.UpperLeft, Ui.Face.Title, TL); seasonNote = Ui.Label(p, "", 22, new Color(.8f, .83f, .85f), TL, 47, -106, 600, 30, TextAnchor.UpperLeft, Ui.Face.Text, TL); seasonRaces = Ui.Box(p, "Races", TL, TL, 48, -148, 560, 290); seasonRows = Ui.Box(p, "Rows", TR, TR, -48, -84, 520, 600);
            seasonLevel = Choice(p, "OTHER DRIVERS", Game.Levels, 48, -446, 560, () => against, i => against = i).gameObject;
            seasonGo = Ui.Button(p, "START", BL, BL, 168, 38, 300, 84, () => { var s = g.season; if (!s.Running) s.New(against); s.Begin(g); }, true, 42); Ui.Button(p, "BACK", BL, BL, 48, 38, 108, 84, () => Open("Home"), false, 24);
            seasonNew = Ui.Button(p, "START\nOVER", BL, BL, 480, 38, 128, 84, () => { if (Time.unscaledTime - sure > 3) { sure = Time.unscaledTime; seasonNew.Say("SURE?"); return; } g.season.Clear(); Open("Season"); }, false, 24);
        }

        void SeasonOpens()
        {
            var s = g.season; var table = s.Table(); int rank = s.Rank; dim.color = new Color(.01f, .015f, .02f, .66f); wallet.SetActive(true); parts.Clear(); age = 0; sure = -9; against = s.Running || s.Over ? s.Level : g.save.level;
            bool first = s.Over && rank == 1; seasonTitle.text = first ? "CHAMPION" : s.Over ? Ui.Place(rank) + " OVERALL" : "CHAMPIONSHIP"; seasonTitle.color = first ? Ui.Accent : Ui.Text;
            // How it stands, in one line.
            int other = table[rank == 1 ? 1 : 0], far = Mathf.Abs(s.Of(0) - s.Of(other)); string gap = far == 0 ? "level with " + Season.Who(other) : far + (far == 1 ? " point " : " points ") + (rank == 1 ? "ahead of " : "behind ") + Season.Who(other);
            seasonNote.text = s.Over ? "Prize  <color=#ffd21e>" + s.Prize.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + "</color>     Titles  " + s.Titles : s.Running && s.Race > 0 ? "You are " + Ui.Place(rank).ToLowerInvariant() + ", " + gap + "     " + Game.Levels[s.Level] : "Five races, the same eleven drivers, points for the first ten" + (s.Titles > 0 ? "     Titles  " + s.Titles : "");
            seasonLevel.SetActive(!s.Running); seasonGo.Say(s.Running ? "RACE " + (s.Race + 1) : s.Over ? "PLAY AGAIN" : "START"); seasonNew.gameObject.SetActive(s.Running && s.Race > 0); seasonNew.Say("START\nOVER");
            foreach (Transform t in seasonRaces) Destroy(t.gameObject); foreach (Transform t in seasonRows) Destroy(t.gameObject);
            for (int i = 0; i < Season.Races; i++)
            {
                bool next = i == s.Race && !s.Over; int place = s.Placed(i); var r = Ui.Box(seasonRaces, "Race", TL, TL, 0, -i * 57, 560, 51); Ui.Panel(r, next ? Ui.Accent : Ui.Glass, 7, 6); var ink = next ? Ui.OnAccent : Ui.Text; var soft = next ? Ui.OnAccent : Ui.Muted;
                Ui.Label(r, (i + 1).ToString(), 25, soft, L, 30, 0, 40, 30); Ui.Label(r, Skies[Season.Sky(i)], 25, ink, L, 66, 0, 200, 32, TextAnchor.MiddleLeft, Ui.Face.Bold, L); Ui.Label(r, Season.Where(i).short_ + "  " + Season.Laps(i) + " LAPS", 20, soft, L, 200, 0, 190, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L);
                if (place > 0) { Ui.Label(r, Ui.Place(place), 25, place <= 3 ? Ui.Accent : Ui.Text, R, -100, 0, 120, 32, TextAnchor.MiddleRight, Ui.Face.Bold, R); Ui.Label(r, "+" + Season.PointsFor(place), 22, Ui.Muted, R, -22, 0, 70, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R); } else if (next) Ui.Label(r, "START FROM " + Ui.Place(s.Start), 20, ink, R, -22, 0, 260, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R);
            }
            float h = Mathf.Min(48, 560f / table.Length); for (int i = 0; i < table.Length; i++)
            {
                int who = table[i]; bool mine = who == 0; var r = Ui.Box(seasonRows, "Row", TL, TL, 0, -i * h, 520, h - 5); Later(r, .1f + i * .04f); Ui.Panel(r, mine ? Ui.Accent : Ui.Glass, 7, 6); var ink = mine ? Ui.OnAccent : Ui.Text; Ui.Label(r, (i + 1).ToString(), 23, mine ? ink : Ui.Muted, L, 30, 0, 40, 30); var tone = Ui.Box(r, "Team", L, M, 58, 0, 6, h - 20); Ui.Panel(tone, mine ? Ui.OnAccent : Hud.TeamColor(s.Team(who)), 2, 3);
                Ui.Label(r, Season.Who(who), 24, ink, L, 76, 0, 200, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); int got = s.Got(who); if (got > 0) Ui.Label(r, "+" + got, 20, mine ? ink : Ui.Green, R, -110, 0, 100, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R); Ui.Label(r, s.Of(who).ToString(), 25, ink, R, -26, 0, 80, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R);
            }
            if (s.on && s.Over && rank <= 3) { g.sounds.Play("win_0", .9f); if (first) g.sounds.Play("cheer_0", .8f); }
        }
    }
}
