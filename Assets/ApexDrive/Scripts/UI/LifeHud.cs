using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    // What belongs to the life in the open world: the stick and the buttons for who walks, the large button for what can be done here, where to go next, the line on the maps.
    // The drawer MY LIFE is in LifePages.cs; cards, signs on the maps and everything round the work in WorkHud.cs.
    public sealed partial class RoamHud
    {
        RectTransform foot, stickBox, knob, actBox, point, smallWay; Shape runFace, actFill; Text actWord, pointFar, doorWord; Tap door, act_; Vector2[] wayPath; Shape way, wayEdge, bigWay, bigWayEdge; float wayIn; RectTransform goalSmall, goalBig, fuelBox; Shape fuelBar; int lineStep = -1; StickPad stick; int wayAt = -1; float wayLong;

        static void LifeSign(Transform r) { Ui.Ring(Ui.Box(r, "Head", M, M, 0, 18, 13, 13), Ui.Accent, 13); Line(r, "Body", 4, Ui.Text, new Vector2(-13, -5), new Vector2(-11, 5), new Vector2(0, 8), new Vector2(11, 5), new Vector2(13, -5), new Vector2(-13, -5)); }

        void LifeHud(Transform canvas)
        {
            // Where to go and what is next: to the left of the small map.
            TaskBox();
            // What can be done here and now.
            actBox = Ui.Box(area, "Act", B, B, 0, 92, 320, 64); Ui.Alone(actBox, true); var face = Ui.Panel(actBox, Ui.Accent, 14, 8, 0, true); actFill = Ui.Panel(Ui.Box(actBox, "Done", L, L, 0, 0, 320, 64), new Color(1, 1, 1, .45f), 14, 8); actWord = Ui.Label(Ui.Fill(actBox, "Word"), "", 30, Ui.OnAccent, TextAnchor.MiddleCenter, Ui.Face.Title); act_ = actBox.gameObject.AddComponent<Tap>(); act_.click = () => g.Press(); act_.face = face; actBox.gameObject.SetActive(false);
            // Out of the car and into it.
            var d = Ui.Box(area, "Door", TR, M, -16 - Small - 54, -228, 84, 84); Ui.Alone(d, true); var s = Ui.Ring(d, new Color(.05f, .06f, .07f, .74f), 84); s.raycastTarget = true; Ui.Ring(Ui.Fill(d, "Edge"), Ui.Accent, 3); Line(d, "Frame", 4, Ui.Text, new Vector2(-2, 24), new Vector2(14, 24), new Vector2(14, -2), new Vector2(-2, -2)); Line(d, "Way", 4, Ui.Accent, new Vector2(4, 11), new Vector2(-20, 11)); Line(d, "Head", 4, Ui.Accent, new Vector2(-13, 18), new Vector2(-20, 11), new Vector2(-13, 4)); doorWord = Ui.Label(d, "GET OUT", 15, Ui.Text, M, 0, -19, 80, 20, TextAnchor.MiddleCenter, Ui.Face.Title); door = d.gameObject.AddComponent<Tap>(); door.sound = null; door.click = () => { if (g.walks) g.GetIn(); else g.GetOut(); }; door.face = s; door.gameObject.SetActive(false);
            // The stick: the thumb may land anywhere in the lower left, the ring comes to it. On the right run and jump.
            foot = Ui.Fill(area, "Foot"); var reach = Ui.Box(foot, "Reach", BL, BL, 0, 0, 520, 420); Ui.Alone(reach, true); Ui.Panel(reach, Color.clear, 0, 0, 0, true); stick = reach.gameObject.AddComponent<StickPad>(); stick.input = g.input; stickBox = Ui.Box(reach, "Ring", BL, M, 176, 168, 212, 212); Ui.Ring(stickBox, new Color(.05f, .06f, .07f, .45f), 212); Ui.Ring(Ui.Fill(stickBox, "Edge"), new Color(1, 1, 1, .34f), 3); knob = Ui.Box(stickBox, "Knob", M, M, 0, 0, 92, 92); Ui.Ring(knob, new Color(1, 1, 1, .78f), 92); Ui.Ring(Ui.Fill(knob, "Edge"), Ui.Accent, 4); stick.ring = stickBox; stick.knob = knob;
            var hands = Ui.Box(foot, "Hands", BR, BR, 0, 0, 10, 10); Ui.Alone(hands, true); Tap Big(string word, float x, float y, float size, Action click, out Shape f) { var r = Ui.Box(hands, word, BR, M, x, y, size, size); f = Ui.Ring(r, new Color(.05f, .06f, .07f, .6f), size); f.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .4f), 3); Ui.Label(r, word, 26, Ui.Text, M, 0, 0, size, 34, TextAnchor.MiddleCenter, Ui.Face.Title); var t = r.gameObject.AddComponent<Tap>(); t.click = click; t.face = f; return t; }
            Big("RUN", -118, 124, 142, () => g.sprint = !g.sprint, out runFace); var j = Big("JUMP", -268, 96, 112, null, out _); j.sound = null; j.down = g.Jump; Big("DANCE", -226, 222, 92, () => g.Show(Act.Dance), out _).transform.GetComponentInChildren<Text>().fontSize = 20; foot.gameObject.SetActive(false);
            // The goal on the picture, with the metres to it.
            point = Ui.Box(canvas, "Goal", BL, M, 0, 0, 10, 10); Ui.Alone(point); var dia = Ui.Panel(Ui.Box(point, "Edge", M, M, 0, 0, 30, 30), new Color(0, 0, 0, .75f), 4); dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); dia = Ui.Panel(Ui.Box(point, "Tone", M, M, 0, 0, 20, 20), Ui.Accent, 3); dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); pointFar = Ui.Label(point, "", 19, Ui.Text, M, 0, -28, 120, 24); pointFar.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); point.SetAsFirstSibling(); point.gameObject.SetActive(false);
            // The line on both maps, below all signs.
            smallWay = Ui.Box(smallAt, "Way", M, M, 0, 0, 10, 10); smallWay.SetSiblingIndex(0); wayEdge = WayLine(smallWay, 9, new Color(0, 0, 0, .7f)); way = WayLine(smallWay, 5, Ui.Accent); goalSmall = Ui.Box(slip, "Goal", M, M, 0, 0, 4, 4); Mark(goalSmall, 2, Ui.Accent, 15); goalSmall.gameObject.SetActive(false);
            var large = Ui.Box(sheet, "Way", M, M, 0, 0, 10, 10); large.SetSiblingIndex(0); bigWayEdge = WayLine(large, 9, new Color(0, 0, 0, .7f)); bigWay = WayLine(large, 5, Ui.Accent); goalBig = Ui.Box(sheet, "Goal", M, M, 0, 0, 4, 4); Mark(goalBig, 2, Ui.Accent, 19); goalBig.gameObject.SetActive(false);
            fuelBox = Ui.Box(area, "Fuel", B, M, -212, 43, 14, 62); Ui.Alone(fuelBox); Ui.Panel(fuelBox, Ui.Glass, 6); fuelBar = Ui.Panel(Ui.Box(fuelBox, "Full", B, B, 0, 4, 7, 54), Ui.Green, 3); Ui.Label(fuelBox, "F", 14, Ui.Muted, T, 0, 9, 20, 16); fuelBox.gameObject.SetActive(false);
        }
        static Shape WayLine(Transform on, float thick, Color c) { var s = Ui.Fill(on, "Line").gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.path = new Vector2[0]; s.thick = thick; s.color = c; s.raycastTarget = false; s.enabled = false; return s; }
        public void Walk(bool on) { if (!foot) return; foot.gameObject.SetActive(on && !g.busyHands); doorWord.text = on ? "GET IN" : "GET OUT"; g.input.stick = Vector2.zero; }

        // The part of the way that lies within the window of the small map, and all of it on the large one.
        readonly List<Vector2> cut = new List<Vector2>();
        static void Lay(Shape a, Shape b, List<Vector2> at) { bool on = at.Count > 1; if (a.enabled != on) a.enabled = b.enabled = on; if (!on) return; a.path = b.path = at.ToArray(); a.SetVerticesDirty(); b.SetVerticesDirty(); }
        static bool Clip(ref Vector2 a, ref Vector2 b, float e) { float t0 = 0, t1 = 1; var d = b - a; for (int i = 0; i < 4; i++) { float p = i == 0 ? -d.x : i == 1 ? d.x : i == 2 ? -d.y : d.y, q = i == 0 ? a.x + e : i == 1 ? e - a.x : i == 2 ? a.y + e : e - a.y; if (Mathf.Abs(p) < 1e-5f) { if (q < 0) return false; continue; } float r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } } b = a + d * t1; a += d * t0; return true; }
        void WayOnSmall(Vector3 p, float k)
        {
            if (!goalSmall) return; var r = g.route; var goal = g.Goal; bool on = goal != null && r != null; if (goalSmall.gameObject.activeSelf != on) goalSmall.gameObject.SetActive(on); if (!on) { if (way.enabled) way.enabled = wayEdge.enabled = false; return; } const float E = Small * .5f - 5; var to = (new Vector2(goal.Value.x, goal.Value.z) - new Vector2(p.x, p.z)) * k; float far = Mathf.Max(Mathf.Abs(to.x), Mathf.Abs(to.y)); if (far > E - 7) to *= (E - 7) / far; goalSmall.anchoredPosition = to;
            // The line is laid anew a few times a second; in between it only moves with the map.
            wayIn -= Time.unscaledDeltaTime; if (wayIn > 0) return; wayIn = .05f; cut.Clear(); var l = r.line; var last = Vector2.zero; for (int i = r.At; i < l.Count; i++) { var q = i == r.At ? Vector2.zero : (new Vector2(l[i].X, l[i].Z) - new Vector2(p.x, p.z)) * k; if (i > r.At) { Vector2 a = last, b = q; if (Clip(ref a, ref b, E)) { if (cut.Count == 0) cut.Add(a); if ((cut[cut.Count - 1] - b).sqrMagnitude > .6f) cut.Add(b); if ((b - q).sqrMagnitude > .01f) break; } } last = q; } Lay(wayEdge, way, cut);
        }
        void WayOnLarge()
        {
            var r = g.route; var goal = g.Goal; bool on = goal != null && r != null; if (goalBig.gameObject.activeSelf != on) goalBig.gameObject.SetActive(on); if (!on) { if (bigWay.enabled) bigWay.enabled = bigWayEdge.enabled = false; return; } const float K = Large * .5f / Wide; goalBig.anchoredPosition = new Vector2(goal.Value.x, goal.Value.z) * K; if (bigWay.enabled && wayAt == r.At && wayLong == r.Long) return; wayAt = r.At; wayLong = r.Long; cut.Clear(); for (int i = r.At; i < r.line.Count; i++) { var q = new Vector2(r.line[i].X, r.line[i].Z) * K; if (cut.Count == 0 || (cut[cut.Count - 1] - q).sqrMagnitude > 2 || i == r.line.Count - 1) cut.Add(q); } Lay(bigWayEdge, bigWay, cut);
        }
        string Metres(float m) { if (g.save.km) return m >= 1000 ? (m / 1000).ToString("0.0", C) + " KM" : Mathf.RoundToInt(m / 5) * 5 + " M"; m *= 3.28084f; return m >= 2640 ? (m / 5280).ToString("0.0", C) + " MI" : Mathf.RoundToInt(m / 20) * 20 + " FT"; }

        void LifeStep(float real)
        {
            var l = g.life; bool hands = !g.busyHands && l != null; if (foot.gameObject.activeSelf != (hands && g.walks)) foot.gameObject.SetActive(hands && g.walks); bool dr = hands && (g.walks ? g.MayEnter : g.MayLeave && !l.busy); if (door.gameObject.activeSelf != dr) door.gameObject.SetActive(dr); if (g.walks) runFace.Tone(g.sprint ? new Color(.45f, .36f, .05f, .85f) : new Color(.05f, .06f, .07f, .6f));
            // The large button.
            string word = hands ? l.button : null; bool a = word != null; if (actBox.gameObject.activeSelf != a) actBox.gameObject.SetActive(a); if (a) { var low = new Vector2(0, g.walks ? 18 : 92); if (actBox.anchoredPosition != low) actBox.anchoredPosition = low; string say = l.busy ? l.working ?? (l.does == Act.Fix ? "REPAIRING" : "HANDING OVER") : word; if (actWord.text != say) { actWord.text = say; actBox.sizeDelta = new Vector2(Mathf.Max(220, actWord.preferredWidth + 70), 64); } actFill.rectTransform.sizeDelta = new Vector2(actBox.sizeDelta.x * (l.busy ? Mathf.Clamp01(l.doing) : 0), 64); if (actFill.enabled != l.busy) actFill.enabled = l.busy; }
            // Fuel beside the speed.
            bool f = hands && !g.walks && l.vehicle == null; if (fuelBox.gameObject.activeSelf != f) fuelBox.gameObject.SetActive(f); if (f) { float u = l.save.fuel; fuelBar.rectTransform.sizeDelta = new Vector2(7, Mathf.Round(Mathf.Max(3, 54 * u))); fuelBar.Tone(u < .15f ? Ui.Red : u < .35f ? Ui.Accent : Ui.Green); }
            // The goal, and its sign on the picture.
            var goal = g.Goal; TaskStep(l, hands, goal); bool seen = false; if (goal != null && hands)
            {
                float line = (goal.Value - g.Here).magnitude;
                // The sign on the picture: where the goal is, or at the edge on that side.
                var cam = g.cam; var v = cam.WorldToViewportPoint(goal.Value + Vector3.up * (l.onFoot && l.hasGoal ? 2.3f : 4)); if (v.z < 0) { v.x = 1 - v.x; v.y = 0; v.x = v.x > .5f ? 1 : 0; } var size = ((RectTransform)point.parent).rect.size; v.x = Mathf.Clamp(v.x, .2f, .73f); v.y = Mathf.Clamp(v.y, .34f, .80f);   // clear of the buttons on both sides
 seen = line > 9 && !g.photo; point.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); int step = Mathf.RoundToInt(line / 5); if (seen && step != lineStep) { lineStep = step; pointFar.text = Metres(line); }
            }
            if (point.gameObject.activeSelf != seen) point.gameObject.SetActive(seen);
        }
    }

    /// <summary>The stick for who walks: it comes to where the thumb lands. All the way out he jogs, half the way he walks.</summary>
    public sealed class StickPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public DriverInput input; public RectTransform ring, knob; int finger = int.MinValue; Vector2 rest, from; const float Far = 84;
        void Awake() { rest = new Vector2(176, 168); }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        bool At(PointerEventData e, out Vector2 p) { var r = (RectTransform)transform; if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return false; p -= r.rect.min; return true; }
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue || !At(e, out var p)) return; finger = e.pointerId; from = new Vector2(Mathf.Max(112, p.x), Mathf.Max(112, p.y)); ring.anchoredPosition = from; Move(p); }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger && At(e, out var p)) Move(p); }
        void Move(Vector2 p) { var d = p - from; var k = Vector2.ClampMagnitude(d, Far); knob.anchoredPosition = k; input.stick = k / Far; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Free(); }
        void Free() { finger = int.MinValue; if (input != null) input.stick = Vector2.zero; if (knob) { knob.anchoredPosition = Vector2.zero; ring.anchoredPosition = rest; } }
        void OnDisable() => Free(); void OnApplicationFocus(bool on) { if (!on) Free(); }
    }
}
