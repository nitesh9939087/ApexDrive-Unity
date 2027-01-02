using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>What one sees on the endless road in place of laps and places: metres and record, lives, points with the chain, and the horn.</summary>
    public sealed class RideHud : MonoBehaviour
    {
        Game g; Text far, unit, best, points, times; Shape way, chain, plate; readonly Shape[] cars = new Shape[EndlessScore.Lives], roofs = new Shape[EndlessScore.Lives]; RectTransform pointsAt, chainAt, wayAt, horn; int shownFar = -1, shownPoints = -1, shownTimes = -1, shownLives = -1, wins; float rolling, pop, slow; bool? broken;
        Text task, count, won; RectTransform taskAt, taskWay, wonAt; Shape taskEdge, taskBar, wonGlow, wonEdge; CanvasGroup taskVeil, wonVeil; int shownTask = -1; string shownCount; float shownShare = -1, taskFresh, wonFor; static readonly Color Neon = new Color(.15f, .88f, 1), Pink = new Color(1, .22f, .68f);
        static readonly Vector2 TL = new Vector2(0, 1), T = new Vector2(.5f, 1), M = new Vector2(.5f, .5f), L = new Vector2(0, .5f), BL = Vector2.zero, BR = new Vector2(1, 0);

        public static RideHud Make(Game g, RectTransform area)
        {
            var r = Ui.Fill(area, "Ride"); var h = r.gameObject.AddComponent<RideHud>(); h.g = g; h.Build(r); r.gameObject.SetActive(false); return h;
        }

        void Build(RectTransform area)
        {
            // How far, and how far it was at best.
            var a = Ui.Box(area, "Distance", TL, TL, 22, -18, 204, 88); Ui.Alone(a); Ui.Panel(a, Ui.Glass, 9, 12); Ui.Panel(Ui.Box(a, "Tag", L, L, 7, 0, 5, 62), Ui.Accent, 2, 9); far = Ui.Label(a, "0.0", 54, Ui.Text, TL, 28, -31, 120, 60, TextAnchor.MiddleLeft, Ui.Face.Title, L); unit = Ui.Label(a, "KM", 22, Ui.Muted, TL, 110, -39, 60, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); best = Ui.Label(a, "", 17, Ui.Muted, TL, 29, -63, 170, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var back = Ui.Box(a, "Way", BL, BL, 24, 6, 160, 4); Ui.Panel(back, Ui.Line, 2); wayAt = Ui.Box(back, "Done", L, L, 0, 0, 4, 4); way = Ui.Panel(wayAt, Ui.Accent, 2);
            // Lives: one small car seen from above for each.
            var b = Ui.Box(area, "Lives", TL, TL, 26, -114, 118, 40); Ui.Alone(b); for (int i = 0; i < cars.Length; i++) { var c = Ui.Box(b, "Car " + i, TL, TL, i * 34, 0, 21, 38); cars[i] = Ui.Panel(c, Ui.Green, 7); roofs[i] = Ui.Panel(Ui.Box(c, "Roof", M, M, 0, -2, 15, 17), new Color(.03f, .04f, .05f, .82f), 4); }
            // The mission: small, under the lives.
            taskAt = Ui.Box(area, "Mission", TL, TL, 22, -164, 236, 46); Ui.Alone(taskAt); taskVeil = taskAt.gameObject.AddComponent<CanvasGroup>(); taskVeil.blocksRaycasts = taskVeil.interactable = false; Ui.Panel(taskAt, Ui.Glass, 8, 7); taskEdge = Ui.Panel(Ui.Box(taskAt, "Tag", L, L, 6, 0, 4, 30), Neon, 2, 5); task = Ui.Label(taskAt, "", 17, Ui.Text, L, 20, 6, 150, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, L); count = Ui.Label(taskAt, "", 19, Neon, new Vector2(1, .5f), -14, 6, 70, 24, TextAnchor.MiddleRight, Ui.Face.Title, new Vector2(1, .5f)); var bar = Ui.Box(taskAt, "Way", BL, BL, 20, 7, 198, 4); Ui.Panel(bar, Ui.Line, 2); taskWay = Ui.Box(bar, "Done", L, L, 0, 0, 4, 4); taskBar = Ui.Panel(taskWay, Neon, 2);
            // A mission is done: a neon sign for a moment.
            wonAt = Ui.Box(area, "Mission done", T, T, 0, -142, 330, 58); Ui.Alone(wonAt); wonVeil = wonAt.gameObject.AddComponent<CanvasGroup>(); wonVeil.blocksRaycasts = wonVeil.interactable = false; wonGlow = Ui.Panel(Ui.Fill(wonAt, "Glow", -9, -9, -9, -9), new Color(Pink.r, Pink.g, Pink.b, .22f), 18, 10); wonEdge = Ui.Panel(Ui.Fill(wonAt, "Edge", -2.5f, -2.5f, -2.5f, -2.5f), Pink, 12, 10); Ui.Panel(Ui.Fill(wonAt, "Face"), new Color(.05f, .04f, .09f, .94f), 10, 10); won = Ui.Label(wonAt, "", 30, Ui.Text, M, 0, 0, 320, 50, TextAnchor.MiddleCenter, Ui.Face.Title); wonAt.gameObject.SetActive(false);
            // Points, and by how much each gain counts while the chain lasts.
            var p = Ui.Box(area, "Score", T, T, 0, -16, 250, 64); Ui.Alone(p); plate = Ui.Panel(p, Ui.Glass, 9, 10); pointsAt = Ui.Box(p, "Points", M, M, 0, 5, 240, 50); points = Ui.Label(pointsAt, "0", 40, Ui.Text, TextAnchor.MiddleCenter, Ui.Face.Title); var t = Ui.Box(p, "Times", new Vector2(1, .5f), L, 12, 0, 70, 50); times = Ui.Label(t, "", 38, Ui.Accent, TextAnchor.MiddleLeft, Ui.Face.Title); var line = Ui.Box(p, "Chain", new Vector2(.5f, 0), new Vector2(.5f, 0), 0, 7, 206, 5); Ui.Panel(line, Ui.Line, 2); chainAt = Ui.Box(line, "Left", L, L, 0, 0, 206, 5); chain = Ui.Panel(chainAt, Ui.Accent, 2);
        }

        /// <summary>For a new ride, and after the settings have been changed.</summary>
        public void Fresh(bool on)
        {
            if (gameObject.activeSelf != on) gameObject.SetActive(on); if (!on) return; shownFar = shownPoints = shownTimes = shownLives = shownTask = -1; shownCount = null; wonFor = 0; wonAt.gameObject.SetActive(false); wins = 0; rolling = g.ride != null ? g.ride.points : 0; broken = null; unit.text = g.save.km ? "KM" : "MI"; best.text = g.FarBefore > 0 ? "BEST  " + g.Km(g.FarBefore) : "NO RECORD YET"; Horn();
        }

        /// <summary>A mission is done: says so for a moment, with the points for it.</summary>
        public void Won(int prize) { won.text = "MISSION DONE  <color=#26e0ff>+" + prize + "</color>"; wonAt.sizeDelta = new Vector2(won.preferredWidth + 56, 58); wonFor = Lasts; wonAt.gameObject.SetActive(true); }
        const float Lasts = 1.8f;
        void Missions(EndlessMissions m, float real)
        {
            if (wonFor > 0) { wonFor -= real; float gone = Lasts - wonFor, on = Mathf.Clamp01(gone / .14f), off = Mathf.Clamp01(wonFor / .3f); wonVeil.alpha = on * off; wonAt.localScale = Vector3.one * (1 + .16f * (1 - on) * (1 - on)); float beat = .75f + .25f * Mathf.Sin(gone * 16); wonGlow.Tone(new Color(Pink.r, Pink.g, Pink.b, .24f * beat)); if (wonFor <= 0) wonAt.gameObject.SetActive(false); }
            if (m == null) return; taskFresh = Mathf.MoveTowards(taskFresh, 0, real / .35f); if (m.done * 2 + (m.resting ? 1 : 0) != shownTask) { shownTask = m.done * 2 + (m.resting ? 1 : 0); if (!m.resting) { task.text = m.Words(g.save.km); taskFresh = 1; } task.color = m.resting ? Ui.Green : Ui.Text; taskEdge.Tone(m.resting ? Ui.Green : Neon); taskBar.Tone(m.resting ? Ui.Green : Neon); count.color = m.resting ? Ui.Green : Neon; taskAt.sizeDelta = new Vector2(Mathf.Max(200, task.preferredWidth + 96), 46); ((RectTransform)taskWay.parent).sizeDelta = new Vector2(taskAt.sizeDelta.x - 38, 4); task.rectTransform.sizeDelta = new Vector2(task.preferredWidth + 4, 24); shownShare = -1; }
            taskVeil.alpha = 1 - .7f * taskFresh; if (Time.frameCount % 5 == 0) { string c = m.resting ? "DONE" : m.Count(g.save.km); if (c != shownCount) count.text = shownCount = c; float s = m.Share; if (Mathf.Abs(s - shownShare) > .004f) { shownShare = s; taskWay.sizeDelta = new Vector2(Mathf.Max(4, (taskAt.sizeDelta.x - 38) * s), 4); } }
        }

        // The horn lies above the hand that steers.
        void Horn()
        {
            if (horn) Destroy(horn.gameObject); horn = HornOn(transform, g);
        }
        /// <summary>The button of the horn, also for the open world.</summary>
        public static RectTransform HornOn(Transform to_, Game g)
        {
            RectTransform horn; bool swap = g.save.leftHanded; var at = swap ? BR : BL; float way_ = swap ? -1 : 1, x = g.save.steering == 0 ? 72 : g.save.steering == 1 ? 182 : 110, y = g.save.steering == 0 ? 356 : g.save.steering == 1 ? 262 : 120; horn = Ui.Box(to_, "Horn", at, M, way_ * x, y, 96, 96); Ui.Alone(horn, true);
            var dark = new Color(.05f, .06f, .07f, .6f); var face = Ui.Ring(horn, dark, 96); face.raycastTarget = true; Ui.Ring(Ui.Fill(horn, "Edge", 4, 4, 4, 4), new Color(1, 1, 1, .5f), 4);
            void Line(string name, float thick, params Vector2[] to) { var s = Ui.Fill(horn, name).gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.path = to; s.thick = thick; s.color = Ui.Text; s.raycastTarget = false; }
            // A horn from the side, and what comes out of it.
            Line("Tube", 8, new Vector2(-24, 7), new Vector2(-6, 7)); Line("Bell 1", 5, new Vector2(-8, 9), new Vector2(8, 20), new Vector2(8, -6), new Vector2(-8, 5)); Line("Wave 1", 4, new Vector2(17, 14), new Vector2(21, 7), new Vector2(17, 0)); Line("Wave 2", 4, new Vector2(25, 20), new Vector2(31, 7), new Vector2(25, -6)); Ui.Label(horn, "HORN", 17, Ui.Text, M, 0, -24, 90, 24, TextAnchor.MiddleCenter, Ui.Face.Title);
            var tap = horn.gameObject.AddComponent<Tap>(); tap.sound = null; tap.down = () => { g.input.horn = true; if (face) face.color = new Color(Ui.Accent.r * .7f, Ui.Accent.g * .7f, Ui.Accent.b * .4f, .9f); }; tap.up = () => { g.input.horn = false; if (face) face.color = dark; }; return horn;
        }

        void Update()
        {
            var r = g.ride; if (r == null) return; float real = Time.unscaledDeltaTime; Missions(g.missions, real); bool hold = g.stage != Stage.Over; if (horn && horn.gameObject.activeSelf != hold) horn.gameObject.SetActive(hold);
            slow -= real; if (slow < 0)
            {
                slow = .08f; float metres = (float)r.metres; int tenth = Mathf.FloorToInt(metres / (g.save.km ? 100 : 160.934f)); if (tenth != shownFar) { shownFar = tenth; far.text = tenth < 1000 ? tenth / 10 + "." + tenth % 10 : (tenth / 10).ToString(); unit.rectTransform.anchoredPosition = new Vector2(34 + far.preferredWidth, -39); float to = g.FarBefore > 0 ? Mathf.Clamp01(metres / g.FarBefore) : 0; wayAt.sizeDelta = new Vector2(Mathf.Max(4, 160 * to), 4); }
                bool over = g.FarBefore > 0 && metres > g.FarBefore; if (broken != over) { broken = over; way.Tone(over ? Ui.Violet : Ui.Accent); far.color = over ? Ui.Violet : Ui.Text; if (over) best.text = "NEW RECORD"; }
            }
            if (r.lives != shownLives) { for (int i = 0; i < cars.Length; i++) { bool has = i < r.lives; cars[i].Tone(has ? r.lives == 1 ? Ui.Red : r.lives == 2 ? Ui.Accent : Ui.Green : Ui.Line); roofs[i].enabled = has; } shownLives = r.lives; }
            // The points run up to what was won.
            if (r.wins != wins) { wins = r.wins; pop = 1; } rolling = r.points - rolling > 4000 ? r.points : Mathf.Lerp(rolling, r.points, 1 - Mathf.Exp(-9 * real)); int now = Mathf.RoundToInt(rolling / 5) * 5; if (now != shownPoints && Time.frameCount % 3 == 0) { shownPoints = now; points.text = now.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); } pop = Mathf.MoveTowards(pop, 0, real * 4); pointsAt.localScale = Vector3.one * (1 + .16f * pop * pop);
            int k = r.Times; if (k != shownTimes) { shownTimes = k; times.text = k > 1 ? "x" + k : ""; } float left = r.chain > 0 ? Mathf.Clamp01(r.left / r.Lasts) : 0; chain.enabled = left > 0; if (left > 0) { chainAt.sizeDelta = new Vector2(Mathf.Round(206 * left), 5); chain.Tone(left < .3f ? Ui.Red : Ui.Accent); } plate.Tone(r.wrong > .3f ? new Color(.05f, .16f, .3f, .82f) : Ui.Glass);
        }
    }
}
