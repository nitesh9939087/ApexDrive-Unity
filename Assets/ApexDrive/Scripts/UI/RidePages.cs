using System;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The pages of the endless road: its card on the first page, what one chooses before a ride, and what came of it.</summary>
    public sealed partial class Menus
    {
        static readonly string[] RideSkies = { "DAY", "SUNSET", "SUNRISE", "NIGHT", "RAIN", "ALL" }, RideStarts = { "ANYWHERE", "COAST", "FIELDS", "FOREST", "DESERT", "CITY" };
        Text rideTitle, rideFar, rideSub, rideWon; RectTransform rideRows;

        void RidePages()
        {
            // The card: under the other modes, with a picture of the road.
            var home = pages["Home"].transform; var card = Ui.Box(home, "Endless road", BL, BL, 390, 38, 214, 136); var photo = card.gameObject.AddComponent<Photo>(); photo.picture = Ui.assets.endless; photo.raycastTarget = true; card.gameObject.AddComponent<Tap>().click = () => Open("Endless"); var foot = Ui.Box(card, "Foot", BL, BL, 0, 0, 214, 52); Ui.Panel(foot, new Color(.02f, .025f, .035f, .84f), 12); Ui.Label(foot, "ENDLESS ROAD", 27, Ui.Accent, L, 12, 9, 200, 30, TextAnchor.MiddleLeft, Ui.Face.Title, L); var say = Ui.Label(foot, "", 15, Ui.Text, L, 13, -13, 200, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L);
            var fresh = Ui.Box(card, "New", TL, TL, 8, -8, 54, 26); Ui.Panel(fresh, Ui.Red, 7, 5); Ui.Label(Ui.Fill(fresh, "Word"), "NEW", 17, Color.white, TextAnchor.MiddleCenter, Ui.Face.Title); Ui.Panel(Ui.Fill(card, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .4f), 13, 0, 2); refresh.Add(() => { float b = Mathf.Max(g.save.far[0], g.save.far[1]); say.text = b > 0 ? "RECORD  " + g.Km(b) : "TRAFFIC, NEAR MISSES, RECORDS"; fresh.gameObject.SetActive(g.save.rides == 0); });

            var p = Page("Endless"); Side(p, 760); Title(p, "ENDLESS ROAD", null); var note = Ui.Label(p, "", 22, Ui.Text, TL, 47, -110, 640, 30, TextAnchor.UpperLeft, Ui.Face.Text, TL); refresh.Add(() => { int i = g.save.oneWay ? 1 : 0; note.text = Cars.Of(g.save.car).name + ".  " + (g.save.far[i] > 0 ? "Record  " + g.Km(g.save.far[i]) + "     Most points  " + g.save.points[i].ToString("N0", System.Globalization.CultureInfo.InvariantCulture) : "Pass them closely for points. Three crashes end the ride"); });
            Choice(p, "ROAD", new[] { "TWO WAYS", "ONE WAY" }, 48, -148, 330, () => g.save.oneWay ? 1 : 0, i => g.save.oneWay = i == 1); Choice(p, "TRAFFIC", new[] { "LIGHT", "NORMAL", "HEAVY" }, 48, -242, 460, () => g.save.dense, i => g.save.dense = i); Choice(p, "SKY", RideSkies, 48, -336, 620, () => g.save.rideSky, i => g.save.rideSky = i, null, 52, 21); Choice(p, "BEGINS IN", RideStarts, 48, -430, 620, () => g.save.rideFrom, i => g.save.rideFrom = i, null, 52, 21);
            Ui.Button(p, "START", BL, BL, 168, 38, 300, 84, () => { g.save.Keep(); g.Begin(Mode.Endless); }, true, 42); Ui.Button(p, "BACK", BL, BL, 48, 38, 108, 84, () => { g.save.Keep(); Open("Home"); }, false, 24);

            var q = Page("Ride"); Side(q, 700); rideTitle = Ui.Label(q, "RIDE OVER", 74, Ui.Text, TL, 48, -26, 600, 84, TextAnchor.UpperLeft, Ui.Face.Title, TL); rideFar = Ui.Label(q, "", 118, Ui.Accent, TL, 46, -106, 600, 124, TextAnchor.UpperLeft, Ui.Face.Title, TL); rideSub = Ui.Label(q, "", 25, Ui.Text, TL, 52, -238, 560, 34, TextAnchor.UpperLeft, Ui.Face.Text, TL); rideWon = Ui.Label(q, "", 28, Ui.Text, TL, 52, -276, 560, 38, TextAnchor.UpperLeft, Ui.Face.Bold, TL); rideRows = Ui.Box(q, "Rows", TR, TR, -48, -120, 440, 420);
            Ui.Button(q, "DRIVE AGAIN", BL, BL, 48, 116, 330, 84, () => g.Begin(Mode.Endless), true, 38); Ui.Button(q, "MENU", BL, BL, 48, 40, 159, 62, () => g.ToMenu(), false, 27); Ui.Button(q, "CHANGE", BL, BL, 219, 40, 159, 62, () => g.ToMenu("Endless"), false, 27);
        }

        /// <summary>The open world on the first page: a picture, and two ways in. It goes on where the person left it.</summary>
        void OpenCard()
        {
            var home = pages["Home"].transform; var card = Ui.Box(home, "Open world", TL, TL, 390, -34, 330, 204); var photo = card.gameObject.AddComponent<Photo>(); photo.picture = Ui.assets.openCard; photo.raycastTarget = true; card.gameObject.AddComponent<Tap>().click = () => g.BeginOpen(g.save.openWith); Ui.Panel(Ui.Fill(card, "Edge", -1.5f, -1.5f, -1.5f, -1.5f), Ui.Accent, 13, 0, 3);
            var head = Ui.Box(card, "Head", TL, TL, 0, 0, 330, 58); Ui.Panel(head, new Color(.02f, .025f, .035f, .66f), 12); Ui.Label(head, "OPEN WORLD", 36, Ui.Accent, L, 14, 7, 240, 40, TextAnchor.MiddleLeft, Ui.Face.Title, L); var say = Ui.Label(head, "", 16, Ui.Text, L, 15, -17, 290, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var fresh = Ui.Box(head, "New", R, R, -10, 6, 54, 26); Ui.Panel(fresh, Ui.Red, 7, 5); Ui.Label(Ui.Fill(fresh, "Word"), "NEW", 17, Color.white, TextAnchor.MiddleCenter, Ui.Face.Title);
            Ui.Button(card, "DRIVE", BL, BL, 10, 10, 142, 56, () => g.BeginOpen(false), true, 30); Ui.Button(card, "ONLINE  50", BR, BR, -10, 10, 160, 56, () => g.BeginOpen(true), false, 26); refresh.Add(() => { say.text = g.save.openVisits > 0 ? "Go on where you left it" : "Highway, hills, mud, river, airport"; fresh.gameObject.SetActive(g.save.openVisits == 0); });
        }

        /// <summary>After a ride.</summary>
        public void Ride()
        {
            Open("Ride"); var r = g.ride; parts.Clear(); age = 0; var c = System.Globalization.CultureInfo.InvariantCulture; rideTitle.text = g.Farther ? "NEW RECORD" : "RIDE OVER"; rideTitle.color = g.Farther ? Ui.Violet : Ui.Text; rideFar.text = g.Km((float)r.metres); rideSub.text = g.Farther && g.FarBefore > 0 ? "Before  " + g.Km(g.FarBefore) : g.FarBefore > 0 ? "Record  " + g.Km(g.FarBefore) : "Your first ride here"; rideWon.text = "Prize  <color=#ffd21e>" + g.Earned.ToString("N0", c) + "</color>";
            foreach (Transform t in rideRows) Destroy(t.gameObject); int n = 0; void Row(string word, string value, bool strong = false) { var a = Ui.Box(rideRows, "Row", TL, TL, 0, -n * 54, 440, 48); Later(a, .15f + n * .06f); Ui.Panel(a, strong ? Ui.Accent : Ui.Glass, 7, 6); Ui.Label(a, word, 23, strong ? Ui.OnAccent : Ui.Muted, L, 24, 0, 240, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); Ui.Label(a, value, 27, strong ? Ui.OnAccent : Ui.Text, R, -24, 0, 200, 34, TextAnchor.MiddleRight, Ui.Face.Bold, R); n++; }
            Row("POINTS", Mathf.RoundToInt(r.points).ToString("N0", c), true); Row("MISSIONS DONE", g.missions != null ? g.missions.done.ToString() : "0"); Row("NEAR MISSES", r.nears.ToString()); Row("OVERTAKES", r.overtakes.ToString()); Row("BEST CHAIN", "x" + (1 + Mathf.Min(r.bestChain, 9))); Row("TOP SPEED", Mathf.RoundToInt(r.fastest * (g.save.km ? 3.6f : 2.23694f)) + (g.save.km ? " KM/H" : " MPH")); Row("TIME", (int)(r.seconds / 60) + ":" + ((int)r.seconds % 60).ToString("00"));
        }
    }
}
