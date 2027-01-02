using System;
using System.Collections.Generic;
using System.Globalization;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>
    /// What one sees in the open world in place of laps and places. In the corners: where one is and with how many people, the small map, three buttons.
    /// From them everything opens that would else need the menu: the drawer with all cars, doors and lamps, words to the others, and the large map with places, modes and records.
    /// </summary>
    public sealed partial class RoamHud : MonoBehaviour
    {
        /// <summary>The picture of the map shows so many metres from its middle to its edge, see Tools/open/map.py.</summary>
        public const float Wide = 1100; const float Around = 230, Small = 196;
        Game g; RectTransform area, own, corner, side, feed, sign, slip; Text where, state, coins, big, under; Shape dot, signBack; CanvasGroup signVeil; Photo small; RectTransform smallAt, horn; Image flash; GameObject back; int shownCoins = -1; float slow, signIn; string shownSign; Tap chat;
        readonly List<Blip> blips = new List<Blip>(); readonly List<(Text t, float until)> lines = new List<(Text, float)>(); static readonly CultureInfo C = CultureInfo.InvariantCulture;
        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = Vector2.zero, BR = new Vector2(1, 0), T = new Vector2(.5f, 1), B = new Vector2(.5f, 0), M = new Vector2(.5f, .5f), L = new Vector2(0, .5f), R = new Vector2(1, .5f);
        public static readonly Color Trap = new Color(1, .824f, .118f), Ramp = new Color(1, .45f, .16f), Slide = new Color(.72f, .5f, 1), People = new Color(.25f, .9f, .45f), Place = new Color(.35f, .78f, 1);

        public static RoamHud Make(Game g, Transform canvas, RectTransform area)
        {
            var r = Ui.Fill(area, "Roam"); var h = r.gameObject.AddComponent<RoamHud>(); h.g = g; h.area = r; h.Build(canvas); r.gameObject.SetActive(false); return h;
        }

        void Build(Transform canvas)
        {
            // Where one is, and with whom.
            corner = Ui.Box(area, "Here", TL, TL, 22, -18, 300, 66); Ui.Alone(corner); Ui.Panel(corner, Ui.Glass, 10, 8); Ui.Panel(Ui.Box(corner, "Tag", L, L, 8, 0, 5, 44), Ui.Accent, 2, 6); where = Ui.Label(corner, "", 28, Ui.Text, L, 26, 11, 200, 32, TextAnchor.MiddleLeft, Ui.Face.Title, L); state = Ui.Label(corner, "", 17, Ui.Muted, L, 42, -15, 200, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L); dot = Ui.Ring(Ui.Box(corner, "Dot", L, M, 32, -15, 10, 10), Ui.Muted, 10);
            coins = Ui.Label(corner, "", 20, Ui.Accent, R, -16, -15, 90, 24, TextAnchor.MiddleRight, Ui.Face.Bold, R);
            // Three round buttons below it: cars, the own car, words to the others.
            side = Ui.Box(area, "Buttons", TL, TL, 0, 0, 10, 10); Ui.Alone(side, true); Icon(side, "CARS", 60, -132, () => Drawer(Page.Cars), CarSign); Icon(side, "SHOW", 60, -218, () => Drawer(Page.Show), StarSign); Icon(side, "LIFE", 60, -304, () => Drawer(Page.Life), LifeSign); chat = Icon(side, "CHAT", 60, -390, () => Drawer(Page.Chat), ChatSign);
            feed = Ui.Box(area, "News", TL, TL, 118, -104, 420, 120); Ui.Alone(feed);
            // The small map: a tap opens the large one.
            smallAt = Ui.Box(area, "Small map", TR, TR, -16, -82, Small, Small); Ui.Alone(smallAt, true); small = smallAt.gameObject.AddComponent<Photo>(); small.picture = Ui.assets.openMap; small.round = 18; small.raycastTarget = true; smallAt.gameObject.AddComponent<Tap>().click = () => Drawer(Page.Map); slip = Ui.Box(smallAt, "Blips", M, M, 0, 0, 10, 10); own = Nose(smallAt, 1); Ui.Panel(Ui.Fill(smallAt, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .5f), 19, 0, 2.5f); var tag = Ui.Box(smallAt, "Map", B, B, 0, 7, 62, 24); Ui.Panel(tag, new Color(.03f, .04f, .055f, .8f), 7, 4); Ui.Label(Ui.Fill(tag, "Word"), "MAP", 17, Ui.Accent, TextAnchor.MiddleCenter, Ui.Face.Title);
            // Speed traps, jumps, slides: a sign at the top for a moment.
            sign = Ui.Box(area, "Sign", T, T, 0, -16, 320, 82); Ui.Alone(sign); signVeil = sign.gameObject.AddComponent<CanvasGroup>(); signVeil.blocksRaycasts = false; signBack = Ui.Panel(sign, Ui.Glass, 12, 10); big = Ui.Label(sign, "", 44, Ui.Text, M, 0, 11, 320, 50, TextAnchor.MiddleCenter, Ui.Face.Title); under = Ui.Label(sign, "", 18, Ui.Muted, M, 0, -24, 320, 24); sign.gameObject.SetActive(false);
            var f = Ui.Fill(canvas, "Flash"); flash = f.gameObject.AddComponent<Image>(); flash.color = Color.clear; flash.raycastTarget = false; flash.enabled = false;
            // The way back from a picture without buttons.
            var b = Ui.Box(canvas, "Back from photo", TR, M, -58, -56, 64, 64); var ring = Ui.Ring(b, new Color(.05f, .06f, .07f, .35f), 64); ring.raycastTarget = true; Ui.Ring(Ui.Fill(b, "Edge"), new Color(1, 1, 1, .4f), 2); Cross(b, 13, new Color(1, 1, 1, .85f)); b.gameObject.AddComponent<Tap>().click = () => g.Photo(false); back = b.gameObject; back.SetActive(false);
            Pages(canvas); LifeHud(canvas); PartsHud(canvas);
        }
        static void Line(Transform on, string name, float thick, Color c, params Vector2[] at) { var s = Ui.Fill(on, name).gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.path = at; s.thick = thick; s.color = c; s.raycastTarget = false; }
        static void Cross(Transform on, float k, Color c) { Line(on, "One", 5, c, new Vector2(-k, -k), new Vector2(k, k)); Line(on, "Two", 5, c, new Vector2(-k, k), new Vector2(k, -k)); }
        static Tap Icon(Transform to, string word, float x, float y, Action click, Action<Transform> draw)
        {
            var r = Ui.Box(to, "Round " + word, TL, M, x, y, 76, 76); var s = Ui.Ring(r, new Color(.05f, .06f, .07f, .74f), 76); s.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .3f), 2); draw(r); Ui.Label(r, word, 16, Ui.Text, M, 0, -20, 70, 20, TextAnchor.MiddleCenter, Ui.Face.Title); var t = r.gameObject.AddComponent<Tap>(); t.click = click; t.face = s; return t;
        }
        // A car from the side, a car with its door open, a bubble.
        static void CarSign(Transform r) { Line(r, "Body", 4, Ui.Text, new Vector2(-22, 3), new Vector2(-21, 10), new Vector2(-11, 12), new Vector2(-4, 20), new Vector2(9, 20), new Vector2(15, 12), new Vector2(22, 10), new Vector2(22, 3), new Vector2(-22, 3)); foreach (float x in new[] { -12f, 12f }) Ui.Ring(Ui.Box(r, "Wheel", M, M, x, 2, 11, 11), Ui.Accent, 11); }
        static void StarSign(Transform r) { Line(r, "Car", 4, Ui.Text, new Vector2(-8, 22), new Vector2(8, 22), new Vector2(9, -6), new Vector2(-9, -6), new Vector2(-8, 22)); Line(r, "Door left", 4, Ui.Accent, new Vector2(-9, 13), new Vector2(-22, 6)); Line(r, "Door right", 4, Ui.Accent, new Vector2(9, 13), new Vector2(22, 6)); Line(r, "Glass", 3, Ui.Text, new Vector2(-6, 13), new Vector2(6, 13)); }
        static void ChatSign(Transform r) { Line(r, "Bubble", 4, Ui.Text, new Vector2(-18, 22), new Vector2(18, 22), new Vector2(18, 2), new Vector2(-4, 2), new Vector2(-12, -6), new Vector2(-12, 2), new Vector2(-18, 2), new Vector2(-18, 22)); foreach (float x in new[] { -9f, 0f, 9f }) Ui.Ring(Ui.Box(r, "Dot", M, M, x, 12, 5, 5), Ui.Accent, 5); }
        static readonly Vector2[] Arrow = { new Vector2(0, 11), new Vector2(-8, -8), new Vector2(0, -4), new Vector2(8, -8) };
        static RectTransform Nose(Transform on, float big) { var r = Ui.Box(on, "Own car", M, M, 0, 0, 24, 24); var a = Array.ConvertAll(Arrow, v => v * big); Maps.Draw(r, "Edge", a, 9 * big, new Color(0, 0, 0, .9f)); Maps.Draw(r, "Tone", a, 5 * big, Ui.Accent); return r; }

        // --- Points on a map -----------------------------------------------------------------------------------------
        /// <summary>A sign on the small or on the large map: a diamond, a triangle, a ring or a dot.</summary>
        sealed class Blip { public RectTransform r; public Vector2 at; public int kind; public OpenOnline.Other other; public Shape tone; public Text name; }
        static Shape Mark(RectTransform r, int kind, Color c, float k)
        {
            var dark = new Color(0, 0, 0, .8f); if (kind == 0) { foreach (var (s, t) in new[] { (k * 1.45f, dark), (k, c) }) { var a = Ui.Panel(Ui.Box(r, "Part", M, M, 0, 0, s, s), t, 1.5f); a.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); if (t == c) return a; } }
            if (kind == 1) { var a = new[] { new Vector2(0, k * .5f), new Vector2(-k * .55f, -k * .4f), new Vector2(k * .55f, -k * .4f) }; Maps.Draw(r, "Edge", a, k * .75f, dark); return Maps.Draw(r, "Tone", a, k * .42f, c); }
            if (kind == 2) { Ui.Ring(Ui.Box(r, "Edge", M, M, 0, 0, k * 1.6f, k * 1.6f), dark, k * .5f); return Ui.Ring(Ui.Box(r, "Tone", M, M, 0, 0, k * 1.4f, k * 1.4f), c, k * .3f); }
            Ui.Ring(Ui.Box(r, "Edge", M, M, 0, 0, k * 1.4f, k * 1.4f), dark, k); return Ui.Ring(Ui.Box(r, "Tone", M, M, 0, 0, k, k), c, k);
        }
        void Blips()
        {
            foreach (var b in blips) if (b.r) Destroy(b.r.gameObject); blips.Clear(); var m = g.map; if (m == null) return; void Add(int kind, Color c, float x, float z, float k) { var r = Ui.Box(slip, "Blip", M, M, 0, 0, 4, 4); Mark(r, kind, c, k); r.gameObject.SetActive(false); blips.Add(new Blip { r = r, at = new Vector2(x, z), kind = kind }); }
            foreach (var t in m.traps) Add(0, Trap, t.x, t.z, 9); foreach (var t in m.ramps) Add(1, Ramp, t.x, t.z, 11); foreach (var d in m.drifts) { var c = Middle(d); Add(2, Slide, c.x, c.y, 11); }
        }
        /// <summary>The middle of a place to drift.</summary>
        Vector2 Middle(OpenMap.Drift d) { if (d.road < 0) return new Vector2(d.x, d.z); var r = g.map.roads[d.road]; int i = r.Wrap((d.from + d.to) / 2); return new Vector2(r.x[i], r.z[i]); }
        readonly List<Blip> dots = new List<Blip>();
        void SmallMap()
        {
            var p = g.Here; float k = Small * .5f / Around, u = Around / Wide * .5f; small.Show(new Rect((p.x / Wide + 1) * .5f - u, (p.z / Wide + 1) * .5f - u, 2 * u, 2 * u)); own.localRotation = Quaternion.Euler(0, 0, -g.HereWay * Mathf.Rad2Deg); WayOnSmall(p, k); PartsMaps(p, k); const float Edge = Small * .5f - 12;
            foreach (var b in blips) { var d = (b.at - new Vector2(p.x, p.z)) * k; bool on = Mathf.Abs(d.x) < Edge && Mathf.Abs(d.y) < Edge; if (b.r.gameObject.activeSelf != on) b.r.gameObject.SetActive(on); if (on) b.r.anchoredPosition = d; }
            int n = 0; if (g.OpenRoom) foreach (var o in g.openOnline.others.Values) { if (!o.Known) continue; var d = (o.At - new Vector2(p.x, p.z)) * k; bool far = Mathf.Abs(d.x) > Edge || Mathf.Abs(d.y) > Edge; if (far) d *= Edge / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)); while (dots.Count <= n) { var r = Ui.Box(slip, "Person", M, M, 0, 0, 4, 4); dots.Add(new Blip { r = r, tone = Mark(r, 3, People, 9) }); } var q = dots[n++]; if (!q.r.gameObject.activeSelf) q.r.gameObject.SetActive(true); q.r.anchoredPosition = d; q.r.localScale = Vector3.one * (far ? .62f : 1); q.tone.Tone(Roles.Dot(o.role, People)); }
            for (int i = n; i < dots.Count; i++) if (dots[i].r.gameObject.activeSelf) dots[i].r.gameObject.SetActive(false);
        }

        // --- While driving --------------------------------------------------------------------------------------------
        /// <summary>For a new visit, and after the settings have been changed.</summary>
        public void Fresh(bool on)
        {
            Close(false); back.SetActive(false); flash.enabled = false; if (gameObject.activeSelf != on) gameObject.SetActive(on); if (!on) return; shownCoins = -1; shownSign = null; signIn = 0; sign.gameObject.SetActive(false); foreach (var l in lines) Destroy(l.t.gameObject); lines.Clear(); Blips(); Marks(); if (horn) Destroy(horn.gameObject); horn = RideHud.HornOn(area, g); Walk(g.walks); PartsHudFresh(); Slow();
        }
        /// <summary>One line at the left for some seconds: who has come, who says what.</summary>
        public void Feed(string word, Color? tone = null)
        {
            if (!gameObject.activeInHierarchy) return; if (lines.Count >= 4) { Destroy(lines[0].t.gameObject); lines.RemoveAt(0); } var t = Ui.Label(feed, word, 20, tone ?? Ui.Text, TL, 0, 0, 400, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .85f); s.effectDistance = new Vector2(1.5f, -1.5f); lines.Add((t, Time.unscaledTime + 5)); Lines();
        }
        void Lines() { for (int i = 0; i < lines.Count; i++) lines[i].t.rectTransform.anchoredPosition = new Vector2(0, -i * 27); }
        public void Photo(bool on) { back.SetActive(on); if (on) Close(false); }
        public void CarChanged() { if (open == Page.Cars) CarsFresh(); else if (open == Page.Show) ShowFresh(); }

        void Slow()
        {
            where.text = g.roam.Where; var s = g.openOnline.State(out var tone); if (state.text != s) state.text = s; dot.Tone(tone); state.color = tone == Ui.Muted ? Ui.Muted : Ui.Text; if (g.save.credits != shownCoins) { shownCoins = g.save.credits; coins.text = shownCoins.ToString("N0", C); } float w = Mathf.Max(where.preferredWidth + 48, state.preferredWidth + coins.preferredWidth + 84); w = Mathf.Max(236, Mathf.Ceil(w / 12) * 12); if (Mathf.Abs(corner.sizeDelta.x - w) > 1) corner.sizeDelta = new Vector2(w, 66);
            bool talk = g.OpenRoom && g.openOnline.inside; if (chat.gameObject.activeSelf != talk) chat.gameObject.SetActive(talk);
        }

        void LateUpdate()
        {
            if (!g.OnOpen || !g.me || g.me.Sim == null) return; float real = Time.unscaledDeltaTime; slow -= real; if (slow < 0) { slow = .2f; Slow(); if (lines.Count > 0 && Time.unscaledTime > lines[0].until) { Destroy(lines[0].t.gameObject); lines.RemoveAt(0); Lines(); } }
            bool hold = !g.busyHands, drives = hold && !g.walks; LifeStep(real); PartsHudStep(real); if (horn && horn.gameObject.activeSelf != drives) horn.gameObject.SetActive(drives); if (side.gameObject.activeSelf != hold) side.gameObject.SetActive(hold); SmallMap(); Signs(real); if (open == Page.Map) MapStep(); else if (open == Page.Show) ShowStep(); else if (open == Page.Life) LifePageStep();
            float f = g.Flashes * .30f; if (flash.enabled != f > .004f) flash.enabled = f > .004f; if (f > .004f) flash.color = new Color(1, 1, 1, f);
        }

        // A sign of its own for each: the trap that has flashed, the metres of a jump, what a slide has brought in this place.
        void Signs(float real)
        {
            var r = g.roam; string a = null, b = null; bool best = false; if (r.Jump > 0) { a = (g.save.km ? r.Jump : r.Jump * 3.28084f).ToString("0", C) + (g.save.km ? " M" : " FT"); b = "IN THE AIR"; } else if (r.Shows > 0) { a = r.Sign; b = r.Under; best = r.Best; } else if (r.Slide >= 0 && r.Slid + g.rewards.score > 40) { a = Mathf.RoundToInt((r.Slid + g.rewards.score) / 10).ToString("0", C) + "0"; b = g.map.drifts[r.Slide].name; }
            bool on = a != null && !g.busyHands; signIn = Mathf.MoveTowards(signIn, on ? 1 : 0, real * (on ? 9 : 5)); if (sign.gameObject.activeSelf != signIn > 0) sign.gameObject.SetActive(signIn > 0); if (signIn <= 0) { shownSign = null; return; } signVeil.alpha = signIn; if (!on) return;
            if (a != shownSign && (Time.frameCount % 3 == 0 || shownSign == null)) { if (shownSign == null || best) sign.localScale = Vector3.one * 1.18f; shownSign = a; big.text = a; under.text = b; big.color = best ? Ui.Violet : Ui.Text; under.color = best ? Ui.Violet : Ui.Muted; signBack.Tone(best ? new Color(.12f, .06f, .2f, .86f) : Ui.Glass); sign.sizeDelta = new Vector2(Mathf.Max(220, Mathf.Ceil(Mathf.Max(big.preferredWidth, under.preferredWidth) / 20) * 20 + 60), 82); } sign.localScale = Vector3.Lerp(sign.localScale, Vector3.one, 1 - Mathf.Exp(-10 * real));
        }
    }
}
