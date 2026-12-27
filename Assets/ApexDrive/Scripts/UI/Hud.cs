using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>What one sees while driving.</summary>
    public sealed class Hud : MonoBehaviour
    {
        Game g; RectTransform area, wheelSide, pedalSide, drive; Text ersWord, place, placeOf, lap, time, sub, gear, speed, unit, big, small, assist; Shape revs, ers, ersBack, drs, placeBar, message, gasBar, brakeBar; readonly Shape[] leds = new Shape[12], lamps = new Shape[5]; RectTransform lampBox, map; readonly List<RectTransform> dots = new List<RectTransform>(); Shape mapLine; readonly Text[] rowName = new Text[5], rowGap = new Text[5], rowPlace = new Text[5]; readonly Shape[] rowBack = new Shape[5]; Text drsWord, meter; RectTransform dotBox;
        WheelPad wheel; PedalPad pedals; Shape brakeEdge; Tap left, right, boost, slide, reset; float messageEnd, messageShown, placeFlash, slowLook; int shownSpeed = -1, shownGear = -1, shownPlace = -1, shownLap = -1, shownLit = -1, shownFps = -1; float shownErs = -1; Vector2 mapMid; float mapScale; GameObject rows;
        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = Vector2.zero, BR = new Vector2(1, 0), T = new Vector2(.5f, 1), B = new Vector2(.5f, 0), M = new Vector2(.5f, .5f);

        public void Build(Game game)
        {
            g = game; var free = Ui.Fill(transform, "Look around"); Ui.Panel(free, Color.clear, 0, 0, 0, true); free.gameObject.AddComponent<LookPad>().input = g.input; area = Ui.Fill(transform, "Area"); area.gameObject.AddComponent<SafeArea>();
            // Place and laps.
            var p = Ui.Box(area, "Place", TL, TL, 22, -18, 178, 74); Ui.Alone(p); placeBar = Ui.Panel(p, Ui.Glass, 9, 12); var tag = Ui.Box(p, "Tag", new Vector2(0, .5f), new Vector2(0, .5f), 7, 0, 5, 50); Ui.Panel(tag, Ui.Accent, 2, 8); place = Ui.Label(p, "1", 58, Ui.Text, new Vector2(0, .5f), 26, 0, 70, 70, TextAnchor.MiddleLeft, Ui.Face.Title, new Vector2(0, .5f)); placeOf = Ui.Label(p, "/12", 24, Ui.Muted, new Vector2(0, .5f), 84, -10, 50, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); lap = Ui.Label(p, "LAP\n1/3", 21, Ui.Text, new Vector2(1, .5f), -16, 0, 60, 60, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); lap.lineSpacing = .85f;
            rows = Ui.Box(area, "Order", TL, TL, 22, -100, 178, 170).gameObject; Ui.Alone((RectTransform)rows.transform); for (int i = 0; i < 5; i++) { var r = Ui.Box(rows.transform, "Row " + i, TL, TL, 0, -i * 29, 178, 27); rowBack[i] = Ui.Panel(r, Ui.Glass, 5, 4); rowPlace[i] = Ui.Label(r, "1", 18, Ui.Muted, new Vector2(0, .5f), 22, 0, 30, 26); rowName[i] = Ui.Label(r, "YOU", 19, Ui.Text, new Vector2(0, .5f), 42, 0, 90, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); rowGap[i] = Ui.Label(r, "", 17, Ui.Muted, new Vector2(1, .5f), -10, 0, 60, 26, TextAnchor.MiddleRight, Ui.Face.Text, new Vector2(1, .5f)); }
            // Time.
            var c = Ui.Box(area, "Time", T, T, 0, -16, 216, 60); Ui.Alone(c); meter = Ui.Label(c, "", 17, Ui.Text, M, 126, 0, 300, 24, TextAnchor.MiddleLeft, Ui.Face.Text, new Vector2(0, .5f)); Ui.Panel(c, Ui.Glass, 9, 10); time = Ui.Label(c, "0:00.0", 33, Ui.Text, M, 0, 10, 200, 40); sub = Ui.Label(c, "BEST", 17, Ui.Muted, M, 0, -17, 200, 24, TextAnchor.MiddleCenter, Ui.Face.Text);
            // Buttons at the top right, map below.
            var pause = Round(area, "II", TR, -46, -44, 58, () => g.input.pauseTap = true, 24); pause.word.fontStyle = FontStyle.Bold; Round(area, "CAM", TR, -114, -44, 58, () => g.input.cameraTap = true, 18); Map();
            // Speed: a low strip below the car.
            drive = Ui.Box(area, "Drive", B, B, 0, 10, 392, 66); Ui.Alone(drive); Ui.Panel(drive, Ui.Glass, 12, 0); gear = Ui.Label(drive, "1", 50, Ui.Accent, new Vector2(0, .5f), 40, -1, 60, 60, TextAnchor.MiddleCenter, Ui.Face.Title); speed = Ui.Label(drive, "0", 44, Ui.Text, new Vector2(0, .5f), 158, -1, 100, 50, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); unit = Ui.Label(drive, "KM/H", 15, Ui.Muted, new Vector2(0, .5f), 164, -10, 60, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f));
            for (int i = 0; i < leds.Length; i++) leds[i] = Ui.Panel(Ui.Box(drive, "Led " + i, TL, M, 21 + i * 31.8f, 5, 27, 7), Ui.Line, 3); ersBack = Ui.Panel(Ui.Box(drive, "Energy back", new Vector2(1, .5f), new Vector2(1, .5f), -16, -15, 104, 10), Ui.Line, 4); ers = Ui.Panel(Ui.Box(ersBack.transform, "Energy", new Vector2(0, .5f), new Vector2(0, .5f), 0, 0, 104, 10), Ui.Green, 4); ersWord = Ui.Label(drive, "ERS", 15, Ui.Muted, new Vector2(1, .5f), -120, 9, 40, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); var d = Ui.Box(drive, "Drs", new Vector2(1, .5f), new Vector2(1, .5f), -16, 10, 48, 22); drs = Ui.Panel(d, Ui.Line, 5, 4); drsWord = Ui.Label(Ui.Fill(d, "Word"), "DRS", 16, Ui.Muted);
            gasBar = Ui.Panel(Ui.Box(drive, "Gas", new Vector2(0, .5f), new Vector2(0, .5f), 224, 0, 7, 50), Ui.Green, 2); brakeBar = Ui.Panel(Ui.Box(drive, "Brake", new Vector2(0, .5f), new Vector2(0, .5f), 235, 0, 7, 50), Ui.Red, 2); foreach (var s in new[] { gasBar, brakeBar }) { s.rectTransform.pivot = new Vector2(.5f, 0); s.rectTransform.anchoredPosition = new Vector2(s.rectTransform.anchoredPosition.x, -24); }
            // Big words.
            var mb = Ui.Box(area, "Message", M, M, 0, 150, 460, 100); Ui.Alone(mb); message = Ui.Panel(mb, Ui.Glass, 12, 18); big = Ui.Label(mb, "", 56, Ui.Text, M, 0, 10, 460, 60, TextAnchor.MiddleCenter, Ui.Face.Title); small = Ui.Label(mb, "", 22, Ui.Muted, M, 0, -31, 460, 30); message.gameObject.SetActive(false);
            lampBox = Ui.Box(area, "Lamps", T, T, 0, -92, 352, 78); Ui.Panel(lampBox, new Color(.03f, .035f, .04f, .92f), 12); for (int i = 0; i < 5; i++) { var l = Ui.Box(lampBox, "Lamp " + i, M, M, (i - 2) * 66, 0, 52, 52); lamps[i] = Ui.Ring(l, Dark, 60); } lampBox.gameObject.SetActive(false);
            Hands(); Fresh();
        }
        static readonly Color Dark = new Color(.13f, .14f, .15f);

        Tap Round(Transform to, string word, Vector2 anchor, float x, float y, float size, System.Action click, int letters, float alpha = .74f)
        {
            var r = Ui.Box(to, "Round " + word, anchor, M, x, y, size, size); var s = Ui.Ring(r, new Color(.05f, .06f, .07f, alpha), size); s.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .28f), 2); var w = Ui.Label(Ui.Fill(r, "Word"), word, letters, Ui.Text); var t = r.gameObject.AddComponent<Tap>(); t.click = click; t.face = s; t.word = w; return t;
        }

        // The controls, for the right or the left hand.
        void Hands()
        {
            if (wheelSide) { Destroy(wheelSide.gameObject); Destroy(pedalSide.gameObject); } bool swap = g.save.leftHanded; var a = swap ? BR : BL; float way = swap ? -1 : 1; wheelSide = Ui.Box(area, "Steering", a, a, 0, 0, 10, 10); pedalSide = Ui.Box(area, "Pedals", swap ? BL : BR, swap ? BL : BR, 0, 0, 10, 10); Ui.Alone(wheelSide, true); Ui.Alone(pedalSide, true); wheel = null; left = right = boost = slide = null; var input = g.input; float px = -way;
            if (g.save.steering == 0)
            {
                // The thumb may land anywhere in the lower corner, not only on the wheel.
                var touch = Ui.Box(wheelSide, "Touch", a, a, 0, 0, 500, 470); var hit = Ui.Panel(touch, new Color(0, 0, 0, 0), 0, 0, 0, true); hit.color = Color.clear; var w = Ui.Box(wheelSide, "Wheel", a, M, way * 178, 168, 268, 268); Wheel(w); wheel = touch.gameObject.AddComponent<WheelPad>(); wheel.input = input; wheel.wheel = w;
            }
            else if (g.save.steering == 1) { left = Arrow(wheelSide, a, swap ? -268 : 96, 122, true); right = Arrow(wheelSide, a, swap ? -96 : 268, 122, false); left.down = () => input.left = true; left.up = () => input.left = false; right.down = () => input.right = true; right.up = () => input.right = false; }
            // Pedals: the higher the thumb on them, the more. It may slide from one to the other.
            var b = swap ? BL : BR; bool auto = g.save.autoGas; var reach = Ui.Box(pedalSide, "Pedals reach", b, b, 0, 0, auto ? 250 : 400, 330); Ui.Panel(reach, Color.clear, 0, 0, 0, true); pedals = reach.gameObject.AddComponent<PedalPad>(); pedals.input = input; pedals.buzz = () => g.Buzz(8);
            if (!auto) pedals.gas = Foot(b, px * 98, 142, 138, 236, "GAS", Ui.Green, out pedals.gasFill); pedals.brake = Foot(b, px * (auto ? 112 : 262), auto ? 126 : 112, auto ? 160 : 140, auto ? 204 : 176, "BRAKE", Ui.Red, out pedals.brakeFill); brakeEdge = pedals.brake.Find("Edge").GetComponent<Shape>();
            string power = g.mode == Mode.Free && g.save.cityCar == 0 ? "NITRO" : "ERS"; ersWord.text = power; boost = Pedal(b, px * (auto ? 262 : 262), auto ? 84 : 262, 104, power, Ui.Accent, () => input.boost = true, () => input.boost = false);
            slide = Pedal(b, px * (auto ? 262 : 392), auto ? 206 : 74, auto ? 104 : 94, "DRIFT", Ui.Text, () => input.hand = true, () => input.hand = false); slide.word.fontSize = 21;
            if (reset) Destroy(reset.gameObject); reset = Round(area, "RESET", TR, -182, -44, 58, () => g.input.resetTap = true, 15);
        }

        RectTransform Foot(Vector2 anchor, float x, float y, float w, float h, string word, Color tone, out Shape fill)
        {
            var r = Ui.Box(pedalSide, word, anchor, M, x, y, w, h); Ui.Panel(r, new Color(.05f, .06f, .07f, .6f), 22); var f = Ui.Box(r, "Fill", B, B, 0, 5, w - 10, 0); fill = Ui.Panel(f, new Color(tone.r * .8f, tone.g * .8f, tone.b * .8f, .72f), 18); fill.low = new Color(.55f, .55f, .55f, 1);
            for (int i = 0; i < 4; i++) Ui.Panel(Ui.Box(r, "Rib " + i, B, M, 0, h * (.60f + i * .09f), w * (.5f - i * .02f), 5), new Color(1, 1, 1, .16f), 2.5f); Ui.Panel(Ui.Fill(r, "Edge"), new Color(tone.r, tone.g, tone.b, .85f), 22, 0, 4); Ui.Label(r, word, 27, Ui.Text, B, 0, h * .3f, w, 40, TextAnchor.MiddleCenter, Ui.Face.Title); return r;
        }
        Tap Pedal(Vector2 anchor, float x, float y, float size, string word, Color tone, System.Action down, System.Action up)
        {
            var t = Round(pedalSide, word, anchor, x, y, size, null, size > 130 ? 27 : 24, .6f); t.sound = null; var ring = Ui.Ring(Ui.Fill(t.transform, "Tone", 5, 5, 5, 5), new Color(tone.r, tone.g, tone.b, .85f), 5); var face = t.face; t.down = () => { down(); face.color = new Color(tone.r * .55f, tone.g * .55f, tone.b * .55f, .85f); g.Buzz(8); }; t.up = () => { up(); face.color = new Color(.05f, .06f, .07f, .6f); }; return t;
        }
        Tap Arrow(Transform to, Vector2 a, float x, float y, bool l) { var t = Round(to, "", a, x, y, 150, null, 10, .6f); t.sound = null; var s = Ui.Fill(t.transform, "Arrow").gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.thick = 9; s.color = Ui.Text; s.raycastTarget = false; float k = l ? 1 : -1; s.path = new[] { new Vector2(14 * k, 30), new Vector2(-16 * k, 0), new Vector2(14 * k, -30) }; return t; }

        // A round wheel with a mark at the top, as it was before.
        static void Wheel(RectTransform w)
        {
            Ui.Ring(w, new Color(.05f, .055f, .06f, .5f), 200); Ui.Ring(Ui.Fill(w, "Rim"), new Color(.10f, .11f, .12f, .92f), 34); Ui.Ring(Ui.Fill(w, "Rim light", 2, 2, 2, 2), new Color(1, 1, 1, .2f), 2.5f); Ui.Ring(Ui.Fill(w, "Rim inner", 32, 32, 32, 32), new Color(1, 1, 1, .1f), 2); foreach (var (from, to) in new[] { (.19f, .31f), (.69f, .81f) }) Ui.Ring(Ui.Fill(w, "Grip", 3, 3, 3, 3), new Color(.22f, .235f, .25f, .95f), 28, from, to); Ui.Ring(Ui.Fill(w, "Mark", 1, 1, 1, 1), Ui.Accent, 33, -.022f, .022f);
            Ui.Panel(Ui.Box(w, "Spoke", M, M, 0, 4, 206, 34), new Color(.12f, .13f, .14f, .95f), 8); Ui.Panel(Ui.Box(w, "Spoke low", M, M, 0, -58, 34, 92), new Color(.12f, .13f, .14f, .95f), 8); Ui.Panel(Ui.Box(w, "Hub", M, M, 0, 2, 104, 78), new Color(.17f, .185f, .2f, 1), 16); Ui.Panel(Ui.Box(w, "Hub edge", M, M, 0, 2, 104, 78), new Color(1, 1, 1, .16f), 16, 0, 2); Ui.Label(Ui.Box(w, "Name", M, M, 0, 3, 90, 40), "APEX", 26, Ui.Accent, TextAnchor.MiddleCenter, Ui.Face.Title); foreach (var (x, tone) in new[] { (-78f, Ui.Red), (78f, Ui.Green) }) Ui.Ring(Ui.Box(w, "Knob", M, M, x, 4, 17, 17), tone, 20);
        }

        void Map()
        {
            map = Ui.Box(area, "Map", TR, TR, -18, -84, 200, 178); var c = g.circuit; const int n = 220; var at = new Vector2[n]; Vector2 lo = Vector2.one * 1e9f, hi = -lo; for (int i = 0; i < n; i++) { var p = c.Point(c.Length * i / n, 0); at[i] = new Vector2(p.X, p.Z); lo = Vector2.Min(lo, at[i]); hi = Vector2.Max(hi, at[i]); } mapMid = (lo + hi) * .5f; var size = hi - lo; mapScale = Mathf.Min(182 / size.x, 160 / size.y); for (int i = 0; i < n; i++) at[i] = (at[i] - mapMid) * mapScale;
            Shape Way(string name, float thick, Color tone) { var s = Ui.Fill(map, name).gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.closed = true; s.path = at; s.thick = thick; s.color = tone; s.raycastTarget = false; return s; } Way("Edge", 9, new Color(0, 0, 0, .55f)); mapLine = Way("Way", 4.5f, new Color(.92f, .94f, .95f, .95f)); track = map.gameObject; var st = c.Point(F1Car.Line, 0); var sl = Ui.Box(map, "Line", M, M, (st.X - mapMid.x) * mapScale, (st.Z - mapMid.y) * mapScale, 13, 4); Ui.Panel(sl, Ui.Accent, 1); dotBox = Ui.Box(map, "Cars", M, M, 0, 0, 10, 10); Ui.Alone(dotBox);
        }

        // The city on the map turns with the car, so that ahead is always up.
        GameObject track, townMap; RectTransform spin, sheet, arrow; float townScale; int shownFar = -1;
        void TownMap()
        {
            if (townMap) return; const float show = 190, across = 460; var r = Ui.Box(area, "City map", TR, TR, -18, -84, show, 168); townMap = r.gameObject; Ui.Panel(Ui.Fill(r, "Edge", -4, -4, -4, -4), new Color(.03f, .04f, .05f, .8f), 12); var clip = Ui.Fill(r, "Clip"); clip.gameObject.AddComponent<RectMask2D>();
            townScale = show / across; float size = g.city.MapSpan * townScale; spin = Ui.Box(clip, "Turn", M, M, 0, -26, 10, 10); sheet = Ui.Box(spin, "Sheet", M, M, 0, 0, size, size); var i = sheet.gameObject.AddComponent<RawImage>(); i.texture = Ui.assets.cityMap; i.raycastTarget = false; i.color = new Color(1, 1, 1, .95f);
            RectTransform Spot_(string n, Color c, float w) { var o = Ui.Box(sheet, n, M, M, 0, 0, w, w); Ui.Ring(o, new Color(0, 0, 0, .75f), 20); Ui.Ring(Ui.Fill(o, "Tone", 2, 2, 2, 2), c, 20); return o; } starts = new RectTransform[g.rush.starts.Length]; for (int k = 0; k < starts.Length; k++) { starts[k] = Spot_("Start", Ui.Accent, 15); starts[k].anchoredPosition = OnMap(g.rush.starts[k]); } gate = Spot_("Gate", Ui.Green, 18); for (int k = 0; k < 3; k++) { cops[k] = Spot_("Police", new Color(.25f, .5f, 1), 15); copTone[k] = cops[k].GetChild(0).GetComponent<Shape>(); var s = Ui.Box(r, "Star", TR, M, -22 - k * 27, -190, 26, 26); stars[k] = s.gameObject.AddComponent<Shape>(); stars[k].kind = Shape.Kind.Path; stars[k].closed = true; stars[k].thick = 4.5f; stars[k].raycastTarget = false; stars[k].path = new Vector2[10]; for (int q = 0; q < 10; q++) { float turn = q * Mathf.PI / 5, l = q % 2 == 0 ? 10 : 4.6f; stars[k].path[q] = new Vector2(Mathf.Sin(turn) * l, Mathf.Cos(turn) * l); } }
            arrow = Ui.Box(clip, "You", M, M, 0, -26, 22, 22); var a = arrow.gameObject.AddComponent<Shape>(); a.kind = Shape.Kind.Path; a.closed = true; a.thick = 6; a.color = Ui.Accent; a.raycastTarget = false; a.path = new[] { new Vector2(0, 8), new Vector2(5, -5), new Vector2(0, -2), new Vector2(-5, -5) };
        }
        RectTransform[] starts; RectTransform gate; Vector2 OnMap(System.Numerics.Vector2 p) => new Vector2(p.X - g.city.MapMid.X, p.Y - g.city.MapMid.Y) * townScale;
        readonly RectTransform[] cops = new RectTransform[3]; readonly Shape[] copTone = new Shape[3], stars = new Shape[3];
        void TownInfo()
        {
            var town = g.traffic; bool red = Mathf.Repeat(Time.time * 2.2f, 1) < .5f; for (int j = 0; j < 3; j++) { bool there = j < town.chase.Count; if (cops[j].gameObject.activeSelf != there) cops[j].gameObject.SetActive(there); if (there) { var c = town.chase[j].at; cops[j].anchoredPosition = OnMap(new System.Numerics.Vector2(c.X, c.Z)); copTone[j].Tone(red ? Ui.Red : new Color(.25f, .5f, 1)); } bool any = town.stars > 0; if (stars[j].gameObject.activeSelf != any) stars[j].gameObject.SetActive(any); if (any) stars[j].Tone(j < town.stars ? town.away > 0 && !red ? Ui.Muted : Ui.Accent : new Color(1, 1, 1, .22f)); }
            var run = g.rush; foreach (var o in starts) if (o.gameObject.activeSelf == run.on) o.gameObject.SetActive(!run.on); if (gate.gameObject.activeSelf != run.on) gate.gameObject.SetActive(run.on);
            if (run.on) { gate.anchoredPosition = OnMap(run.gates[run.next]); time.text = run.left.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); time.color = run.left < 5 ? Ui.Red : Ui.Text; sub.text = "GATE " + (run.next + 1) + " / " + run.gates.Count; sub.color = Ui.Green; shownFar = -1; return; } time.color = Ui.Text;
            int far = Mathf.RoundToInt(g.metres / 100) * 100000 + Mathf.RoundToInt(g.top); if (far == shownFar) return; shownFar = far; float k = g.save.km ? 1 : .6214f; time.text = (g.metres * .001f * k).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (g.save.km ? " KM" : " MI"); sub.text = "FASTEST  " + Mathf.RoundToInt(g.top * k) + (g.drift > 0 ? "    POINTS  " + g.drift : ""); sub.color = Ui.Muted;
        }
        void TownNow() { var t = g.me.transform; var p = t.position; spin.localRotation = Quaternion.Euler(0, 0, t.eulerAngles.y); sheet.anchoredPosition = new Vector2(g.city.MapMid.X - p.x, g.city.MapMid.Y - p.z) * townScale; }

        public void Fresh()
        {
            Hands(); bool free = g.mode == Mode.Free; if (free) TownMap(); if (townMap) townMap.SetActive(free); track.SetActive(!free); drs.gameObject.SetActive(!free); shownSpeed = shownPlace = shownLap = shownLit = shownFar = -1; shownGear = -9; shownErs = -1; messageEnd = 0; unit.text = g.save.km ? "KM/H" : "MPH"; message.gameObject.SetActive(false); bool race = g.mode == Mode.Race; placeBar.gameObject.SetActive(race); rows.SetActive(race); foreach (var d in dots) Destroy(d.gameObject); dots.Clear(); dotCars.Clear(); dotCars.AddRange(g.order);
            foreach (var c in g.order) { bool mine = c == g.me; var r = Ui.Box(dotBox, "Car", M, M, 0, 0, mine ? 17 : 11, mine ? 17 : 11); Ui.Ring(r, new Color(0, 0, 0, .8f), 20); Ui.Ring(Ui.Fill(r, "Tone", 2, 2, 2, 2), mine ? Ui.Accent : TeamColor(c.team), 20); if (mine) r.SetAsLastSibling(); dots.Add(r); } placeOf.text = "/" + g.order.Count;
        }
        static readonly Color[] Teams = { new Color(1, .32f, .05f), new Color(.2f, .75f, .95f), new Color(.98f, .80f, .10f), new Color(.35f, .42f, .5f), new Color(.85f, .1f, .12f), new Color(.95f, .45f, .08f), new Color(.92f, .92f, .92f), new Color(.2f, .35f, .85f), new Color(.2f, .75f, .4f), new Color(.85f, .62f, .20f) };
        public static Color TeamColor(int t) => Teams[t % 10];

        public void Say(string word, string more = null, float seconds = 1.5f, bool quiet = false, Color? tone = null)
        {
            if (quiet && messageEnd > Time.unscaledTime && big.text == word) { messageEnd = Time.unscaledTime + seconds; return; } big.text = word; small.text = more ?? ""; big.color = tone ?? Ui.Text; big.rectTransform.anchoredPosition = new Vector2(0, more == null ? 0 : 12); message.gameObject.SetActive(true); messageEnd = Time.unscaledTime + seconds; messageShown = Time.unscaledTime; message.rectTransform.anchoredPosition = new Vector2(0, g.stage == Stage.Lights ? 92 : 150); message.rectTransform.sizeDelta = new Vector2(Mathf.Max(big.preferredWidth, more == null ? 0 : small.preferredWidth) + 90, more == null ? 78 : 102);
        }
        public void PlaceChanged(bool better) { placeFlash = better ? 1 : -1; }

        void Update()
        {
            if (!g || !g.me) return; var s = g.me.Sim; float real = Time.unscaledDeltaTime; int v = Mathf.RoundToInt(g.me.KmH * (g.save.km ? 1 : .6214f)); if (v != shownSpeed) { shownSpeed = v; speed.text = v.ToString(); } int gr = g.stage == Stage.Lights ? 0 : s.reversing ? -1 : s.drive.gear; if (gr != shownGear) { shownGear = gr; gear.text = gr < 0 ? "R" : gr == 0 ? "N" : gr.ToString(); }
            float rev = Mathf.InverseLerp(s.spec.upshift * .70f, s.spec.upshift * 1.02f, s.drive.engineRpm); if (g.mode == Mode.Free) TownNow(); int lit = Mathf.Clamp(Mathf.CeilToInt(rev * 12), 0, 12); if (lit == 12 && Mathf.Repeat(Time.time * 14, 1) > .5f) lit = 13; if (lit != shownLit) { shownLit = lit; for (int i = 0; i < 12; i++) leds[i].Tone(lit == 13 ? Ui.Violet : i < lit ? i < 5 ? Ui.Green : i < 9 ? Ui.Red : Ui.Violet : Ui.Line); }
            if (Mathf.Abs(shownErs - s.charge) > .004f) { shownErs = s.charge; ers.rectTransform.sizeDelta = new Vector2(Mathf.Max(4, 104 * s.charge), 10); } ers.Tone(s.boosting ? Ui.Accent : s.charge < .12f ? Ui.Red : Ui.Green); bool open = s.flapOpen, ready = g.drsReady; drs.Tone(open ? Ui.Green : ready ? Ui.Accent : Ui.Line); drsWord.color = open || ready ? Ui.OnAccent : Ui.Muted; gasBar.rectTransform.sizeDelta = new Vector2(7, 2 + 46 * s.throttle); brakeBar.rectTransform.sizeDelta = new Vector2(7, 2 + 46 * s.brake);
            slowLook -= real; if (slowLook < 0) { slowLook = .05f; if (g.save.meter) { var q = g.quality; int f = Mathf.RoundToInt(q.Fps * 10); if (f != shownFps) { shownFps = f; meter.text = Mathf.RoundToInt(q.Fps) + " FPS   " + Quality.Names[Mathf.Clamp(q.Now, 0, 3)] + " " + Mathf.RoundToInt(q.Scale * 100) + "%   CPU " + q.Work.ToString("0") + (q.Chip > 0 ? "   GPU " + q.Chip.ToString("0") : ""); } } else if (shownFps >= 0) { shownFps = -1; meter.text = ""; } if (g.mode == Mode.Free) TownInfo(); else { float now = g.mode == Mode.TimeAttack && g.me.lap < 1 ? 0 : g.me.lapTime; int m = (int)(now / 60); time.text = m + ":" + (now - m * 60).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture); if (g.me.bestLap > 0 && Mathf.Abs(g.delta) > .001f && g.me.lap > 1) { sub.text = (g.delta < 0 ? "-" : "+") + Mathf.Abs(g.delta).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); sub.color = g.delta < 0 ? Ui.Green : Ui.Red; } else { float b = g.save.best[g.save.weather]; sub.text = b > 0 ? "BEST  " + Ui.Clock(b) : "NO BEST LAP YET"; sub.color = Ui.Muted; } Order(); } }
            if (g.me.place != shownPlace) { shownPlace = g.me.place; place.text = Mathf.Max(1, shownPlace).ToString(); placeOf.rectTransform.anchoredPosition = new Vector2(shownPlace > 9 ? 86 : 62, -10); } int l = Mathf.Clamp(g.me.lap, 1, Mathf.Max(1, g.laps)); if (l != shownLap) { shownLap = l; lap.text = "LAP\n" + l + "/" + g.laps; }
            placeFlash = Mathf.MoveTowards(placeFlash, 0, real * 1.4f); placeBar.Tone(Color.Lerp(Ui.Glass, placeFlash > 0 ? new Color(.05f, .45f, .2f, .85f) : new Color(.5f, .1f, .08f, .85f), Mathf.Abs(placeFlash)));
            // The brake pedal lights up when it is time. Pressing it stays with the driver.
            if (brakeEdge) { float hint = g.brakeHint * (.65f + .35f * Mathf.Sin(Time.unscaledTime * 26)); brakeEdge.Tone(Color.Lerp(new Color(Ui.Red.r, Ui.Red.g, Ui.Red.b, .85f), new Color(1, .95f, .9f, 1), hint)); pedals.brake.localScale = Vector3.one * (1 + .05f * hint); }
            Dots(); bool lights = g.stage == Stage.Lights; if (lampBox.gameObject.activeSelf != lights) lampBox.gameObject.SetActive(lights); if (lights) for (int i = 0; i < 5; i++) lamps[i].Tone(i < g.lights ? new Color(1, .1f, .06f) : Dark);
            if (message.gameObject.activeSelf) { float left = messageEnd - Time.unscaledTime, age = Time.unscaledTime - messageShown; if (left <= 0) message.gameObject.SetActive(false); else { float a = Mathf.Clamp01(left * 6), z = 1 + .22f * Mathf.Exp(-age * 16); message.transform.localScale = Vector3.one * (z * Mathf.Lerp(.94f, 1, a)); } }
            bool hold = g.stage != Stage.Over; if (wheelSide.gameObject.activeSelf != hold) { wheelSide.gameObject.SetActive(hold); pedalSide.gameObject.SetActive(hold); reset.gameObject.SetActive(hold); } if (boost) boost.face.Tone(boost.Held ? boost.face.color : s.charge > .12f ? new Color(.05f, .06f, .07f, .6f) : new Color(.12f, .05f, .05f, .6f));
        }
        readonly List<F1Car> dotCars = new List<F1Car>();

        void Dots()
        {
            for (int i = 0; i < dots.Count && i < dotCars.Count; i++) { var c = dotCars[i]; if (!c) continue; var p = c.transform.position; dots[i].anchoredPosition = new Vector2((p.x - mapMid.x) * mapScale, (p.z - mapMid.y) * mapScale); }
        }

        void Order()
        {
            if (g.mode != Mode.Race || g.order.Count < 2) return; int n = g.order.Count, mine = Mathf.Max(0, g.order.IndexOf(g.me)), first = Mathf.Clamp(mine - 2, 0, Mathf.Max(0, n - 5)); float v = Mathf.Max(20, g.me.Sim.speed);
            for (int i = 0; i < 5; i++) { bool on = first + i < n; if (rowBack[i].gameObject.activeSelf != on) rowBack[i].gameObject.SetActive(on); if (!on) continue; var c = g.order[first + i]; rowPlace[i].text = (first + i + 1).ToString(); rowName[i].text = c.driver; bool me = c == g.me; rowBack[i].Tone(me ? Ui.Accent : Ui.Glass); rowName[i].color = me ? Ui.OnAccent : Ui.Text; rowPlace[i].color = me ? Ui.OnAccent : Ui.Muted; float gap = (g.me.progress - c.progress) / v; rowGap[i].text = me ? "" : (gap > 0 ? "+" : "-") + Ui.Short(Mathf.Min(99, Mathf.Abs(gap))); }
        }
    }
}
