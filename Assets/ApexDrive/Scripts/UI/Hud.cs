using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>What one sees while driving.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public RideHud ride { get; private set; } /// <summary>What belongs to the open world: small and large map, cars, doors and lamps, records, others.</summary>
        public RoamHud roam { get; private set; } RectTransform clock; Game g; CanvasGroup veil; RectTransform area, wheelSide, pedalSide, drive; Text place, placeOf, lap, time, sub, gear, speed, unit, big, small, assist; Shape revs, ers, ersBack, drs, placeBar, message, gasBar, brakeBar; readonly Shape[] leds = new Shape[12], lamps = new Shape[5]; RectTransform lampBox, map; readonly List<RectTransform> dots = new List<RectTransform>(); Shape mapLine; readonly Text[] rowName = new Text[5], rowGap = new Text[5], rowPlace = new Text[5]; readonly Shape[] rowBack = new Shape[5]; Text drsWord, meter; RectTransform dotBox;
        WheelPad wheel; PedalPad pedals; Shape brakeEdge, boostRing, slideEdge; bool? slideOn; Text toast, points; RectTransform toastBox, pointsBox; int shownPoints; float toastEnd, toastShown; Tap boost, slide, reset; float messageEnd, messageShown, placeFlash, slowLook; int shownSpeed = -1, shownGear = -1, shownPlace = -1, shownLap = -1, shownLit = -1, shownFps = -1; float shownErs = -1; Vector2 mapMid; float mapScale; GameObject rows;
        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = Vector2.zero, BR = new Vector2(1, 0), T = new Vector2(.5f, 1), B = new Vector2(.5f, 0), M = new Vector2(.5f, .5f);

        public void Build(Game game)
        {
            g = game; var free = Ui.Fill(transform, "Look"); Ui.Panel(free, Color.clear, 0, 0, 0, true); free.gameObject.AddComponent<LookPad>().input = g.input; area = Ui.Fill(transform, "Area"); area.gameObject.AddComponent<SafeArea>(); veil = area.gameObject.AddComponent<CanvasGroup>();
            // Place and laps.
            var p = Ui.Box(area, "Place", TL, TL, 22, -18, 178, 74); Ui.Alone(p); placeBar = Ui.Panel(p, Ui.Glass, 9, 12); var tag = Ui.Box(p, "Tag", new Vector2(0, .5f), new Vector2(0, .5f), 7, 0, 5, 50); Ui.Panel(tag, Ui.Accent, 2, 8); place = Ui.Label(p, "1", 58, Ui.Text, new Vector2(0, .5f), 26, 0, 70, 70, TextAnchor.MiddleLeft, Ui.Face.Title, new Vector2(0, .5f)); placeOf = Ui.Label(p, "/12", 24, Ui.Muted, new Vector2(0, .5f), 84, -10, 50, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); lap = Ui.Label(p, "LAP\n1/3", 21, Ui.Text, new Vector2(1, .5f), -16, 0, 60, 60, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); lap.lineSpacing = .85f;
            rows = Ui.Box(area, "Order", TL, TL, 22, -100, 178, 170).gameObject; Ui.Alone((RectTransform)rows.transform); for (int i = 0; i < 5; i++) { var r = Ui.Box(rows.transform, "Row " + i, TL, TL, 0, -i * 29, 178, 27); rowBack[i] = Ui.Panel(r, Ui.Glass, 5, 4); rowPlace[i] = Ui.Label(r, "1", 18, Ui.Muted, new Vector2(0, .5f), 22, 0, 30, 26); rowName[i] = Ui.Label(r, "YOU", 19, Ui.Text, new Vector2(0, .5f), 42, 0, 90, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); rowGap[i] = Ui.Label(r, "", 17, Ui.Muted, new Vector2(1, .5f), -10, 0, 60, 26, TextAnchor.MiddleRight, Ui.Face.Text, new Vector2(1, .5f)); }
            // Time.
            var c = clock = Ui.Box(area, "Time", T, T, 0, -16, 216, 60); Ui.Alone(c); var side = Ui.Box(area, "Meter", T, T, 0, -16, 10, 60); Ui.Alone(side); meter = Ui.Label(side, "", 17, Ui.Text, M, 126, 0, 300, 24, TextAnchor.MiddleLeft, Ui.Face.Text, new Vector2(0, .5f)); Ui.Panel(c, Ui.Glass, 9, 10); time = Ui.Label(c, "0:00.0", 33, Ui.Text, M, 0, 10, 200, 40); sub = Ui.Label(c, "BEST", 17, Ui.Muted, M, 0, -17, 200, 24, TextAnchor.MiddleCenter, Ui.Face.Text);
            // Buttons at the top right, map below.
            var pause = Round(area, "II", TR, -46, -44, 58, () => g.input.pauseTap = true, 24); pause.word.fontStyle = FontStyle.Bold; Round(area, "CAM", TR, -114, -44, 58, () => g.input.cameraTap = true, 18); Map();
            // Speed: a low strip below the car.
            drive = Ui.Box(area, "Drive", B, B, 0, 10, 392, 66); Ui.Alone(drive); Ui.Panel(drive, Ui.Glass, 12, 0); gear = Ui.Label(drive, "1", 50, Ui.Accent, new Vector2(0, .5f), 40, -1, 60, 60, TextAnchor.MiddleCenter, Ui.Face.Title); speed = Ui.Label(drive, "0", 44, Ui.Text, new Vector2(0, .5f), 158, -1, 100, 50, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); unit = Ui.Label(drive, "KM/H", 15, Ui.Muted, new Vector2(0, .5f), 164, -10, 60, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f));
            for (int i = 0; i < leds.Length; i++) leds[i] = Ui.Panel(Ui.Box(drive, "Led " + i, TL, M, 21 + i * 31.8f, 5, 27, 7), Ui.Line, 3); ersBack = Ui.Panel(Ui.Box(drive, "Energy back", new Vector2(1, .5f), new Vector2(1, .5f), -16, -15, 104, 10), Ui.Line, 4); ers = Ui.Panel(Ui.Box(ersBack.transform, "Energy", new Vector2(0, .5f), new Vector2(0, .5f), 0, 0, 104, 10), Ui.Green, 4); boostWord = Ui.Label(drive, "BOOST", 15, Ui.Muted, new Vector2(1, .5f), -120, 9, 40, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); var d = drsBox = Ui.Box(drive, "Drs", new Vector2(1, .5f), new Vector2(1, .5f), -16, 10, 48, 22); drs = Ui.Panel(d, Ui.Line, 5, 4); drsWord = Ui.Label(Ui.Fill(d, "Word"), "DRS", 16, Ui.Muted);
            gasBar = Ui.Panel(Ui.Box(drive, "Gas", new Vector2(0, .5f), new Vector2(0, .5f), 224, 0, 7, 50), Ui.Green, 2); brakeBar = Ui.Panel(Ui.Box(drive, "Brake", new Vector2(0, .5f), new Vector2(0, .5f), 235, 0, 7, 50), Ui.Red, 2); foreach (var s in new[] { gasBar, brakeBar }) { s.rectTransform.pivot = new Vector2(.5f, 0); s.rectTransform.anchoredPosition = new Vector2(s.rectTransform.anchoredPosition.x, -24); }
            // Big words.
            var mb = Ui.Box(area, "Message", M, M, 0, 150, 460, 100); Ui.Alone(mb); mb.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true; message = Ui.Panel(mb, Ui.Glass, 12, 18); big = Ui.Label(mb, "", 56, Ui.Text, M, 0, 10, 460, 60, TextAnchor.MiddleCenter, Ui.Face.Title); small = Ui.Label(mb, "", 22, Ui.Muted, M, 0, -31, 460, 30); message.gameObject.SetActive(false);
            lampBox = Ui.Box(area, "Lamps", T, T, 0, -92, 352, 78); Ui.Panel(lampBox, new Color(.03f, .035f, .04f, .92f), 12); for (int i = 0; i < 5; i++) { var l = Ui.Box(lampBox, "Lamp " + i, M, M, (i - 2) * 66, 0, 52, 52); lamps[i] = Ui.Ring(l, Dark, 60); } lampBox.gameObject.SetActive(false);
            // Small words for what was done well.
            toastBox = Ui.Box(area, "Toast", T, T, 0, -88, 300, 46); Ui.Alone(toastBox); toastPanel = Ui.Panel(toastBox, Ui.Glass, 9, 10); toast = Ui.Label(toastBox, "", 28, Ui.Text, M, 0, 0, 300, 44, TextAnchor.MiddleCenter, Ui.Face.Title); toastBox.gameObject.SetActive(false);
            pointsBox = Ui.Box(area, "Points", T, T, 0, -140, 300, 60); Ui.Alone(pointsBox); points = Ui.Label(pointsBox, "", 46, new Color(1, .6f, .25f), M, 0, 0, 460, 60, TextAnchor.MiddleCenter, Ui.Face.Title); pointsBox.gameObject.SetActive(false);
            ride = RideHud.Make(g, area); roam = RoamHud.Make(g, transform, area); Hands(); Fresh();
        }
        Shape toastPanel; Text boostWord; RectTransform drsBox; float ersHigh = 10;
        // Where nobody races there is no wing that opens: the sign goes away and the speed, which is what one looks at there, takes the room.
        void Box(bool open)
        {
            if (drsBox.gameObject.activeSelf == open) drsBox.gameObject.SetActive(!open); speed.fontSize = open ? 60 : 44; var at = speed.rectTransform; at.sizeDelta = open ? new Vector2(132, 66) : new Vector2(100, 50); at.anchoredPosition = new Vector2(open ? 186 : 158, -1); unit.rectTransform.anchoredPosition = new Vector2(open ? 192 : 164, open ? -15 : -10);
            gasBar.rectTransform.anchoredPosition = new Vector2(open ? 246 : 224, -24); brakeBar.rectTransform.anchoredPosition = new Vector2(open ? 257 : 235, -24); boostWord.fontSize = open ? 17 : 15; boostWord.rectTransform.anchoredPosition = new Vector2(-120, open ? 11 : 9); ersHigh = open ? 14 : 10; ersBack.rectTransform.sizeDelta = new Vector2(104, ersHigh); ersBack.rectTransform.anchoredPosition = new Vector2(-16, open ? -11 : -15); shownErs = -1;
        }
        // Numbers that change all the time, written once.
        static readonly string[] Written = new string[640]; static string Number(int v) => v < 0 || v >= Written.Length ? v.ToString() : Written[v] ??= v.ToString();
        /// <summary>For a picture: every button and number goes away, only a small way back stays.</summary>
        public void Photo(bool on) { area.gameObject.SetActive(!on); roam.Photo(on); }
        /// <summary>The person walks: wheel, pedals and the speed go away, the stick for the feet comes.</summary>
        public void Walk(bool on) { afoot = on; if (!drive) return; wheelSide.gameObject.SetActive(!on); pedalSide.gameObject.SetActive(!on); drive.gameObject.SetActive(!on); roam.Walk(on); } bool afoot;
        public void CarChanged() { shownGear = -9; shownErs = -1; shownLit = -1; roam.CarChanged(); }
        /// <summary>A small word under the clock: what was done well and fills the boost.</summary>
        public void Toast(string word, Color tone, bool fills = true)
        {
            toast.text = fills ? word + "  <color=#ffd21e><size=20>+BOOST</size></color>" : word; toast.color = tone; toastBox.sizeDelta = new Vector2(toast.preferredWidth + 56, 46); toastBox.gameObject.SetActive(true); toastShown = Time.unscaledTime; toastEnd = toastShown + (fills ? 1.5f : 2.6f);
        }
        static readonly Color Dark = new Color(.13f, .14f, .15f);
        /// <summary>A few small words beside the boost button, out of the way: they fade in and are gone after a second and a half.</summary>
        public void Hint(string word) { if (!hint) return; hint.text = word; hintAt = Time.unscaledTime; hintBox.gameObject.SetActive(true); hintVeil.alpha = 0; }
        Text hint; RectTransform hintBox; CanvasGroup hintVeil; float hintAt; const float HintLasts = 1.5f;

        Tap Round(Transform to, string word, Vector2 anchor, float x, float y, float size, System.Action click, int letters, float alpha = .74f)
        {
            var r = Ui.Box(to, "Round " + word, anchor, M, x, y, size, size); var s = Ui.Ring(r, new Color(.05f, .06f, .07f, alpha), size); s.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .28f), 2); var w = Ui.Label(Ui.Fill(r, "Word"), word, letters, Ui.Text); var t = r.gameObject.AddComponent<Tap>(); t.click = click; t.face = s; t.word = w; return t;
        }

        // The controls, for the right or the left hand.
        void Hands()
        {
            if (wheelSide) { Destroy(wheelSide.gameObject); Destroy(pedalSide.gameObject); } bool swap = g.save.leftHanded; var a = swap ? BR : BL; float way = swap ? -1 : 1; wheelSide = Ui.Box(area, "Steering", a, a, 0, 0, 10, 10); pedalSide = Ui.Box(area, "Pedals", swap ? BL : BR, swap ? BL : BR, 0, 0, 10, 10); Ui.Alone(wheelSide, true); Ui.Alone(pedalSide, true); wheel = null; boost = slide = null; boostRing = null; var input = g.input; float px = -way;
            if (g.save.steering == 0)
            {
                // The thumb may land anywhere in the lower corner, not only on the wheel.
                var touch = Ui.Box(wheelSide, "Touch", a, a, 0, 0, 500, 470); var hit = Ui.Panel(touch, new Color(0, 0, 0, 0), 0, 0, 0, true); hit.color = Color.clear; var w = Ui.Box(wheelSide, "Wheel", a, M, way * 178, 168, 268, 268); Wheel(w); wheel = touch.gameObject.AddComponent<WheelPad>(); wheel.input = input; wheel.wheel = w;
            }
            else if (g.save.steering == 1) Arrows(wheelSide, a, 420, 212, swap ? -272 : 98, swap ? -98 : 272, 124, input);
            // Pedals: the higher the thumb on them, the more. It may slide from one to the other.
            var b = swap ? BL : BR; bool auto = g.save.autoGas; var reach = Ui.Box(pedalSide, "Pedals reach", b, b, 0, 0, auto ? 250 : 400, 330); Ui.Panel(reach, Color.clear, 0, 0, 0, true); pedals = reach.gameObject.AddComponent<PedalPad>(); pedals.input = input;
            if (!auto) pedals.gas = Foot(b, px * 98, 142, 138, 236, "GAS", Ui.Green, out pedals.gasFill); pedals.brake = Foot(b, px * (auto ? 112 : 262), auto ? 126 : 112, auto ? 160 : 140, auto ? 204 : 176, "BRAKE", Ui.Red, out pedals.brakeFill); brakeEdge = pedals.brake.Find("Edge").GetComponent<Shape>();
            boost = Pedal(b, px * 262, auto ? 84 : 276, auto ? 116 : 130, "BOOST", Ui.Accent, () => { input.boost = true; input.BoostTap(); }, () => input.boost = false); boost.word.fontSize = 26; boost.transform.Find("Tone").GetComponent<Shape>().Tone(new Color(1, 1, 1, .16f)); boostRing = Ui.Ring(Ui.Fill(boost.transform, "Charge", 5, 5, 5, 5), Ui.Accent, 11);
            hintBox = Ui.Box(pedalSide, "Hint", b, M, px * (auto ? 262 : 404), auto ? 160 : 276, 134, 34); Ui.Alone(hintBox); hintVeil = hintBox.gameObject.AddComponent<CanvasGroup>(); hintVeil.blocksRaycasts = false; Ui.Panel(hintBox, new Color(.05f, .06f, .07f, .6f), 9); hint = Ui.Label(Ui.Fill(hintBox, "Word"), "", 20, Ui.Accent, TextAnchor.MiddleCenter, Ui.Face.Title); hintBox.gameObject.SetActive(false);
            // The hand brake stands above the gas. It belongs to the pedals, so the thumb may slide up to it from the gas and back.
            pedals.lever = Lever(reach, b, px * (auto ? 112 : 98), auto ? 300 : 330, auto ? 126 : 124);
            // DRIFT is a switch: one tap on, one tap off. It shines while it is on.
            slide = Round(pedalSide, "DRIFT", b, px * (auto ? 262 : 396), auto ? 216 : 78, auto ? 110 : 108, null, 23, .6f); slide.sound = null; slide.down = () => { input.DriftTap(); g.sounds.Play("click_0", .8f, input.drift ? 1.15f : .85f); }; slideEdge = Ui.Ring(Ui.Fill(slide.transform, "Tone", 5, 5, 5, 5), new Color(1, 1, 1, .85f), 5); slideOn = null;
            if (reset) Destroy(reset.gameObject); reset = Round(area, "RESET", TR, -182, -44, 58, () => g.input.resetTap = true, 15);
        }

        // A round button with the sign of a hand brake lever.
        RectTransform Lever(RectTransform reach, Vector2 anchor, float x, float y, float size)
        {
            var r = Ui.Box(reach, "LEVER", anchor, M, x, y, size, size); var dark = new Color(.05f, .06f, .07f, .6f); var face = Ui.Ring(r, dark, size); face.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Tone", 5, 5, 5, 5), new Color(Ui.Red.r, Ui.Red.g, Ui.Red.b, .9f), 5);
            void Line(string name, float thick, params Vector2[] at) { var s = Ui.Fill(r, name).gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.path = at; s.thick = thick; s.color = Ui.Text; s.raycastTarget = false; }
            Line("Rod", 6, new Vector2(-24, 2), new Vector2(4, 18)); Line("Grip", 13, new Vector2(-2, 14.5f), new Vector2(25, 30)); Line("Foot", 6, new Vector2(-34, -5), new Vector2(-12, -5)); Line("Joint", 6, new Vector2(-24, 3), new Vector2(-24, -5));
            Ui.Label(r, "HAND BRAKE", 18, Ui.Text, M, 0, -25, size, 26, TextAnchor.MiddleCenter, Ui.Face.Title);
            pedals.pull = on => { if (!face) return; face.color = on ? new Color(Ui.Red.r * .75f, Ui.Red.g * .75f, Ui.Red.b * .75f, .9f) : dark; r.localScale = Vector3.one * (on ? .94f : 1); }; return r;
        }

        RectTransform Foot(Vector2 anchor, float x, float y, float w, float h, string word, Color tone, out Shape fill)
        {
            var r = Ui.Box(pedalSide, word, anchor, M, x, y, w, h); Ui.Panel(r, new Color(.05f, .06f, .07f, .6f), 22); var f = Ui.Box(r, "Fill", B, B, 0, 5, w - 10, 0); fill = Ui.Panel(f, new Color(tone.r * .8f, tone.g * .8f, tone.b * .8f, .72f), 18); fill.low = new Color(.55f, .55f, .55f, 1);
            for (int i = 0; i < 4; i++) Ui.Panel(Ui.Box(r, "Rib " + i, B, M, 0, h * (.60f + i * .09f), w * (.5f - i * .02f), 5), new Color(1, 1, 1, .16f), 2.5f); Ui.Panel(Ui.Fill(r, "Edge"), new Color(tone.r, tone.g, tone.b, .85f), 22, 0, 4); Ui.Label(r, word, 27, Ui.Text, B, 0, h * .3f, w, 40, TextAnchor.MiddleCenter, Ui.Face.Title); return r;
        }
        Tap Pedal(Vector2 anchor, float x, float y, float size, string word, Color tone, System.Action down, System.Action up)
        {
            var t = Round(pedalSide, word, anchor, x, y, size, null, size > 130 ? 27 : 24, .6f); t.sound = null; var ring = Ui.Ring(Ui.Fill(t.transform, "Tone", 5, 5, 5, 5), new Color(tone.r, tone.g, tone.b, .85f), 5); var face = t.face; t.down = () => { down(); face.color = new Color(tone.r * .55f, tone.g * .55f, tone.b * .55f, .85f); }; t.up = () => { up(); face.color = new Color(.05f, .06f, .07f, .6f); }; return t;
        }
        /// <summary>The two arrows, and around them the place where a thumb may land. x and y are those of the middle of an arrow, from the edge that they hang on.</summary>
        public static void Arrows(Transform to, Vector2 edge, float w, float h, float leftX, float rightX, float y, DriverInput input)
        {
            var reach = Ui.Box(to, "Arrows reach", edge, edge, 0, 0, w, h); Ui.Panel(reach, Color.clear, 0, 0, 0, true); var pad = reach.gameObject.AddComponent<ArrowPad>(); pad.enabled = false; pad.input = input; pad.left = Arrow(reach, "LEFT", edge, leftX, y, 1, out pad.leftFace, out pad.leftTurn); pad.right = Arrow(reach, "RIGHT", edge, rightX, y, -1, out pad.rightFace, out pad.rightTurn); pad.enabled = true;
        }
        static RectTransform Arrow(Transform to, string name, Vector2 edge, float x, float y, float k, out Shape face, out Shape turn)
        {
            var r = Ui.Box(to, name, edge, M, x, y, 156, 156); face = Ui.Ring(r, new Color(.05f, .06f, .07f, .6f), 156); Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .28f), 2); turn = Ui.Ring(Ui.Fill(r, "Turn", 4, 4, 4, 4), Ui.Accent, 8, 0, .002f);
            var s = Ui.Fill(r, "Sign").gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.thick = 10; s.color = Ui.Text; s.raycastTarget = false; s.path = new[] { new Vector2(14 * k, 31), new Vector2(-17 * k, 0), new Vector2(14 * k, -31) }; return r;
        }

        // A round wheel with a mark at the top, as it was before.
        public static void Wheel(RectTransform w)
        {
            Ui.Ring(w, new Color(.05f, .055f, .06f, .5f), 200); Ui.Ring(Ui.Fill(w, "Rim"), new Color(.10f, .11f, .12f, .92f), 34); Ui.Ring(Ui.Fill(w, "Rim light", 2, 2, 2, 2), new Color(1, 1, 1, .2f), 2.5f); Ui.Ring(Ui.Fill(w, "Rim inner", 32, 32, 32, 32), new Color(1, 1, 1, .1f), 2); foreach (var (from, to) in new[] { (.19f, .31f), (.69f, .81f) }) Ui.Ring(Ui.Fill(w, "Grip", 3, 3, 3, 3), new Color(.22f, .235f, .25f, .95f), 28, from, to); Ui.Ring(Ui.Fill(w, "Mark", 1, 1, 1, 1), Ui.Accent, 33, -.022f, .022f);
            Ui.Panel(Ui.Box(w, "Spoke", M, M, 0, 4, 206, 34), new Color(.12f, .13f, .14f, .95f), 8); Ui.Panel(Ui.Box(w, "Spoke low", M, M, 0, -58, 34, 92), new Color(.12f, .13f, .14f, .95f), 8); Ui.Panel(Ui.Box(w, "Hub", M, M, 0, 2, 104, 78), new Color(.17f, .185f, .2f, 1), 16); Ui.Panel(Ui.Box(w, "Hub edge", M, M, 0, 2, 104, 78), new Color(1, 1, 1, .16f), 16, 0, 2); Ui.Label(Ui.Box(w, "Name", M, M, 0, 3, 90, 40), "APEX", 26, Ui.Accent, TextAnchor.MiddleCenter, Ui.Face.Title); foreach (var (x, tone) in new[] { (-78f, Ui.Red), (78f, Ui.Green) }) Ui.Ring(Ui.Box(w, "Knob", M, M, x, 4, 17, 17), tone, 20);
        }

        /// <summary>Draws the map anew, for another circuit.</summary>
        public void NewMap() { int at = map.GetSiblingIndex(); map.gameObject.SetActive(false); Destroy(map.gameObject); dots.Clear(); dotCars.Clear(); Map(); map.SetSiblingIndex(at); }

        void Map()
        {
            // On a dark panel, so that it is seen before clouds and buildings too.
            var c = g.circuit; var at = Maps.Way(c, 190, 192, out mapMid, out mapScale); float w = 0, h = 0; foreach (var a in at) { w = Mathf.Max(w, Mathf.Abs(a.x) * 2); h = Mathf.Max(h, Mathf.Abs(a.y) * 2); }
            map = Ui.Box(area, "Map", TR, TR, -16, -82, w + 40, h + 40); Ui.Panel(map, new Color(.03f, .04f, .055f, .62f), 14); Maps.Draw(map, "Edge", at, 12, new Color(0, 0, 0, .75f)); mapLine = Maps.Draw(map, "Way", at, 6, new Color(.95f, .96f, .97f)); var st = c.Point(F1Car.Line, 0); var sl = Ui.Box(map, "Line", M, M, (st.X - mapMid.x) * mapScale, (st.Z - mapMid.y) * mapScale, 13, 4); Ui.Panel(sl, Ui.Accent, 1); dotBox = Ui.Box(map, "Cars", M, M, 0, 0, 10, 10); Ui.Alone(dotBox);
        }

        public void Fresh()
        {
            if (!g.walks) afoot = false; drive.gameObject.SetActive(!afoot); Hands(); shownSpeed = shownPlace = shownLap = shownLit = -1; shownGear = -9; shownErs = -1; shownTenth = -1; shownDelta = -1; rowTurn = -1; for (int i = 0; i < 5; i++) rowCar[i] = null; messageEnd = 0; unit.text = g.save.km ? "KM/H" : "MPH"; message.gameObject.SetActive(false); toastBox.gameObject.SetActive(false); bool race = g.mode == Mode.Race, road = g.OnRoad || g.OnOpen; Box(road); ride.Fresh(g.OnRoad); roam.Fresh(g.OnOpen); area.gameObject.SetActive(true); clock.gameObject.SetActive(!road); map.gameObject.SetActive(!road); meter.rectTransform.anchoredPosition = new Vector2(road ? 210 : 126, 0); placeBar.gameObject.SetActive(race); rows.SetActive(race && g.order.Count > 1); foreach (var d in dots) Destroy(d.gameObject); dots.Clear(); dotCars.Clear(); dotCars.AddRange(g.order);
            foreach (var c in g.order) { bool mine = c == g.me; var r = Ui.Box(dotBox, "Car", M, M, 0, 0, mine ? 24 : 13, mine ? 24 : 13); if (mine) { Maps.Draw(r, "Edge", Nose, 9, new Color(0, 0, 0, .9f)); Maps.Draw(r, "Tone", Nose, 5.5f, Ui.Accent); own = r; } else { Ui.Ring(r, new Color(0, 0, 0, .8f), 20); Ui.Ring(Ui.Fill(r, "Tone", 2, 2, 2, 2), TeamColor(c.team), 20); } dots.Add(r); } if (own) own.SetAsLastSibling(); placeOf.text = "/" + g.order.Count;
        }
        /// <summary>A car has left the race: one place less, and no dot on the map.</summary>
        public void Fewer() { placeOf.text = "/" + g.order.Count; for (int i = 0; i < dots.Count && i < dotCars.Count; i++) if (dots[i] && !g.order.Contains(dotCars[i])) dots[i].gameObject.SetActive(false); if (g.order.Count < 2) rows.SetActive(false); }
        static readonly Color[] Teams = { new Color(1, .32f, .05f), new Color(.2f, .75f, .95f), new Color(.98f, .80f, .10f), new Color(.35f, .42f, .5f), new Color(.85f, .1f, .12f), new Color(.95f, .45f, .08f), new Color(.92f, .92f, .92f), new Color(.2f, .35f, .85f), new Color(.2f, .75f, .4f), new Color(.85f, .62f, .20f) };
        static readonly Color[] Own = { new Color(.1f, .8f, .75f), new Color(1, .5f, .05f), new Color(.92f, .1f, .1f), new Color(.1f, .68f, .36f), new Color(.85f, .62f, .2f) };
        public static Color TeamColor(int t) => t >= RivalLook.Own ? Own[(t - RivalLook.Own) % Own.Length] : t >= 10 ? Coats.Seen(Coats.First[(t - 10) % Coats.First.Length]) : Teams[t];   // from 10 on: the paint of a closed car

        public void Say(string word, string more = null, float seconds = 1.5f, bool quiet = false, Color? tone = null)
        {
            if (quiet && messageEnd > Time.unscaledTime && big.text == word) { messageEnd = Time.unscaledTime + seconds; return; } big.text = word; small.text = more ?? ""; big.color = tone ?? Ui.Text; big.rectTransform.anchoredPosition = new Vector2(0, more == null ? 0 : 12); message.gameObject.SetActive(true); messageEnd = Time.unscaledTime + seconds; messageShown = Time.unscaledTime; message.rectTransform.anchoredPosition = new Vector2(0, g.stage == Stage.Lights ? 92 : 150); message.rectTransform.sizeDelta = new Vector2(Mathf.Max(big.preferredWidth, more == null ? 0 : small.preferredWidth) + 90, more == null ? 78 : 102);
        }
        public void PlaceChanged(bool better) { placeFlash = better ? 1 : -1; }

        void Update()
        {
            if (!g || !g.me) return; var s = g.me.Sim; float real = Time.unscaledDeltaTime; float clear = g.stage == Stage.Over ? 0 : 1; if (veil.alpha != clear) veil.alpha = clear > 0 ? 1 : Mathf.MoveTowards(veil.alpha, 0, real * 3); int v = Mathf.RoundToInt(g.me.Shown * (g.save.km ? 1 : .6214f)); if (v != shownSpeed) { shownSpeed = v; speed.text = Number(v); } int gr = g.stage == Stage.Lights ? 0 : s.reversing ? -1 : s.drive.gear; if (gr != shownGear) { shownGear = gr; gear.text = gr < 0 ? "R" : gr == 0 ? "N" : s.spec.gearbox.gears.Length < 2 ? "D" : gr.ToString(); }
            float rev = Mathf.InverseLerp(s.spec.upshift * .70f, s.spec.upshift * 1.02f, s.drive.engineRpm); int lit = Mathf.Clamp(Mathf.CeilToInt(rev * 12), 0, 12); if (lit == 12 && Mathf.Repeat(Time.time * 14, 1) > .5f) lit = 13; if (lit != shownLit) { shownLit = lit; for (int i = 0; i < 12; i++) leds[i].Tone(lit == 13 ? Ui.Violet : i < lit ? i < 5 ? Ui.Green : i < 9 ? Ui.Red : Ui.Violet : Ui.Line); }
            if (Mathf.Abs(shownErs - s.charge) > .004f) { shownErs = s.charge; ers.rectTransform.sizeDelta = new Vector2(Mathf.Max(4, 104 * s.charge), ersHigh); } ers.Tone(s.boosting ? Ui.Accent : s.charge < .12f ? Ui.Red : Ui.Green); bool open = s.flapOpen, ready = g.drsReady; drs.Tone(open ? Ui.Green : ready ? Ui.Accent : Ui.Line); drsWord.color = open || ready ? Ui.OnAccent : Ui.Muted; gasBar.rectTransform.sizeDelta = new Vector2(7, 2 + 46 * s.throttle); brakeBar.rectTransform.sizeDelta = new Vector2(7, 2 + 46 * s.brake);
            slowLook -= real; if (slowLook < 0) { slowLook = .05f; if (g.save.meter) { var q = g.quality; int f = Mathf.RoundToInt(q.Fps * 10); if (f != shownFps) { shownFps = f; meter.text = Mathf.RoundToInt(q.Fps) + " FPS   " + Quality.Names[Mathf.Clamp(q.Now, 0, 3)] + " " + Mathf.RoundToInt(q.Scale * 100) + "%   CPU " + q.Work.ToString("0") + (q.Chip > 0 ? "   GPU " + q.Chip.ToString("0") : ""); } } else if (shownFps >= 0) { shownFps = -1; meter.text = ""; } float now = g.mode == Mode.TimeAttack && g.me.lap < 1 ? 0 : g.me.lapTime; int tenth = (int)(now * 10); if (tenth != shownTenth) { shownTenth = tenth; int m = tenth / 600; time.text = m + ":" + (tenth / 10 % 60).ToString("00") + "." + tenth % 10; } if (g.me.bestLap > 0 && Mathf.Abs(g.delta) > .001f && g.me.lap > 1) { int d = Mathf.RoundToInt(g.delta * 20); if (d != shownDelta) { shownDelta = d; sub.text = (g.delta < 0 ? "-" : "+") + Mathf.Abs(d * .05f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); sub.color = g.delta < 0 ? Ui.Green : Ui.Red; } } else if (shownDelta != -99999) { shownDelta = -99999; float b = g.Best; sub.text = b > 0 ? "BEST  " + Ui.Clock(b) : "NO BEST LAP YET"; sub.color = Ui.Muted; } Order(); }
            if (g.me.place != shownPlace) { shownPlace = g.me.place; place.text = Mathf.Max(1, shownPlace).ToString(); placeOf.rectTransform.anchoredPosition = new Vector2(shownPlace > 9 ? 86 : 62, -10); } int l = Mathf.Clamp(g.me.lap, 1, Mathf.Max(1, g.laps)); if (l != shownLap) { shownLap = l; lap.text = "LAP\n" + l + "/" + g.laps; }
            placeFlash = Mathf.MoveTowards(placeFlash, 0, real * 1.4f); placeBar.Tone(Color.Lerp(Ui.Glass, placeFlash > 0 ? new Color(.05f, .45f, .2f, .85f) : new Color(.5f, .1f, .08f, .85f), Mathf.Abs(placeFlash)));
            // The brake pedal lights up when it is time. Pressing it stays with the driver.
            if (slide && slideOn != g.input.drift) { bool on = g.input.drift; slideOn = on; slide.face.color = on ? Ui.Accent : new Color(.05f, .06f, .07f, .6f); slide.word.color = on ? Ui.OnAccent : Ui.Text; slide.Say(on ? "DRIFT\nON" : "DRIFT"); slideEdge.Tone(on ? new Color(1, 1, 1, .95f) : new Color(1, 1, 1, .6f)); }
            if (brakeEdge) { float hint = g.brakeHint * (.65f + .35f * Mathf.Sin(Time.unscaledTime * 26)); brakeEdge.Tone(Color.Lerp(new Color(Ui.Red.r, Ui.Red.g, Ui.Red.b, .85f), new Color(1, .95f, .9f, 1), hint)); pedals.brake.localScale = Vector3.one * (1 + .05f * hint); }
            if (!g.OnRoad && !g.OnOpen) Dots(); bool lights = g.stage == Stage.Lights; if (lampBox.gameObject.activeSelf != lights) lampBox.gameObject.SetActive(lights); if (lights) for (int i = 0; i < 5; i++) lamps[i].Tone(i < g.lights ? new Color(1, .1f, .06f) : Dark);
            if (message.gameObject.activeSelf) { float left = messageEnd - Time.unscaledTime, age = Time.unscaledTime - messageShown; if (left <= 0) message.gameObject.SetActive(false); else { float a = Mathf.Clamp01(left * 6), z = 1 + .22f * Mathf.Exp(-age * 16); message.transform.localScale = Vector3.one * (z * Mathf.Lerp(.94f, 1, a)); } }
            if (hintBox && hintBox.gameObject.activeSelf) { float age = Time.unscaledTime - hintAt; if (age > HintLasts) hintBox.gameObject.SetActive(false); else hintVeil.alpha = Mathf.Clamp01(age * 6) * Mathf.Clamp01((HintLasts - age) * 2.5f); }
            bool hold = g.stage != Stage.Over && !(g.OnOpen && g.busyHands) && !afoot; if (wheelSide.gameObject.activeSelf != hold) { wheelSide.gameObject.SetActive(hold); pedalSide.gameObject.SetActive(hold); reset.gameObject.SetActive(hold); } if (boost)
            {
                // Full: the button glows until it is used.
                bool full = s.charge > .5f && !s.boosting && g.stage == Stage.Racing; float beat = full ? Mathf.Round((.5f + .5f * Mathf.Sin(Time.unscaledTime * 6)) * 8) / 8 : 0; boostRing.Set(0, Mathf.Max(.002f, Mathf.Round(s.charge * 72) / 72)); boostRing.Tone(s.boosting ? new Color(1, .55f, .15f) : s.charge < .12f ? Ui.Red : Ui.Accent); boost.face.Tone(s.boosting ? new Color(.62f, .3f, .04f, .85f) : Color.Lerp(new Color(.05f, .06f, .07f, .6f), new Color(.5f, .4f, .05f, .8f), beat)); boost.word.transform.localScale = Vector3.one * (1 + .06f * beat);
            }
            // The points of a slide count up under the clock.
            float score = g.stage == Stage.Racing ? g.rewards.score : 0; bool slides = score > 40; if (pointsBox.gameObject.activeSelf != slides) { pointsBox.gameObject.SetActive(slides); shownPoints = -1; } if (slides) { int q = Mathf.RoundToInt(score / 10) * 10 + g.rewards.times; if (q != shownPoints && Time.frameCount % 4 == 0) { if (shownPoints >= 0 && q % 10 != shownPoints % 10) pointsBox.localScale = Vector3.one * 1.3f; shownPoints = q; points.text = g.rewards.times > 1 ? (q / 10 * 10) + "  <size=30>x" + g.rewards.times + "</size>" : (q / 10 * 10).ToString(); } pointsBox.localScale = Vector3.Lerp(pointsBox.localScale, Vector3.one, 1 - Mathf.Exp(-9 * real)); }
            if (toastBox.gameObject.activeSelf) { float left = toastEnd - Time.unscaledTime, age = Time.unscaledTime - toastShown; if (left <= 0 || g.stage != Stage.Racing) toastBox.gameObject.SetActive(false); else toastBox.localScale = Vector3.one * ((1 + .35f * Mathf.Exp(-age * 14)) * Mathf.Clamp01(left * 8)); }
        }
        readonly List<F1Car> dotCars = new List<F1Car>(); RectTransform own; static readonly Vector2[] Nose = { new Vector2(0, 9), new Vector2(-3.4f, .5f), new Vector2(-6, -7), new Vector2(0, -4), new Vector2(6, -7), new Vector2(3.4f, .5f) };

        void Dots()
        {
            for (int i = 0; i < dots.Count && i < dotCars.Count; i++) { var c = dotCars[i]; if (!c) continue; var p = c.transform.position; dots[i].anchoredPosition = new Vector2((p.x - mapMid.x) * mapScale, (p.z - mapMid.y) * mapScale); if (dots[i] == own) own.localRotation = Quaternion.Euler(0, 0, -c.transform.eulerAngles.y); }
        }

        // The five rows around the person. New names show at once; the gaps are written one row at a time, so that no picture has to wait for all of them.
        readonly F1Car[] rowCar = new F1Car[5]; readonly int[] rowGapShown = new int[5], rowFirst = new int[5]; int rowTurn, shownTenth, shownDelta;
        void Order()
        {
            if (g.mode != Mode.Race || g.order.Count < 2) return; int n = g.order.Count, mine = Mathf.Max(0, g.order.IndexOf(g.me)), first = Mathf.Clamp(mine - 2, 0, Mathf.Max(0, n - 5)); float v = Mathf.Max(20, g.me.Sim.speed); rowTurn = (rowTurn + 1) % 5;
            for (int i = 0; i < 5; i++)
            {
                bool on = first + i < n; if (rowBack[i].gameObject.activeSelf != on) rowBack[i].gameObject.SetActive(on); if (!on) continue; var c = g.order[first + i]; bool me = c == g.me, fresh = rowCar[i] != c;
                if (rowFirst[i] != first + i + 1) { rowFirst[i] = first + i + 1; rowPlace[i].text = rowFirst[i].ToString(); }
                if (fresh) { rowCar[i] = c; rowName[i].text = c.driver; rowBack[i].Tone(me ? Ui.Accent : Ui.Glass); rowName[i].color = me ? Ui.OnAccent : Ui.Text; rowPlace[i].color = me ? Ui.OnAccent : Ui.Muted; rowGapShown[i] = int.MinValue; }
                if (!fresh && i != rowTurn) continue; float gap = (g.me.progress - c.progress) / v; int q = me ? int.MaxValue : Mathf.RoundToInt(Mathf.Clamp(gap, -99, 99) * 10); if (q == rowGapShown[i]) continue; rowGapShown[i] = q; rowGap[i].text = me ? "" : (gap > 0 ? "+" : "-") + Ui.Short(Mathf.Abs(q) * .1f);
            }
        }
    }
}
