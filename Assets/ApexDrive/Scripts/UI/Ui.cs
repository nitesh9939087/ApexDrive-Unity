using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>Colours, letters and building blocks of all screens.</summary>
    public static class Ui
    {
        public static readonly Color Accent = new Color(1, .824f, .118f), OnAccent = new Color(.09f, .08f, .04f), Red = new Color(1, .33f, .27f), Green = new Color(.25f, .9f, .45f), Violet = new Color(.72f, .5f, 1), Text = new Color(.957f, .961f, .953f), Muted = new Color(.68f, .72f, .75f), Glass = new Color(.04f, .05f, .06f, .74f), Raised = new Color(.16f, .185f, .205f, .94f), Line = new Color(1, 1, 1, .13f);
        public static GameAssets assets; public static Action<string> sound;

        public static RectTransform Box(Transform to, string name, Vector2 anchor, Vector2 pivot, float x, float y, float w, float h)
        {
            var o = new GameObject(name, typeof(RectTransform)); o.layer = 5; var r = (RectTransform)o.transform; r.SetParent(to, false); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r;
        }
        public static RectTransform Fill(Transform to, string name, float l = 0, float b = 0, float r = 0, float t = 0) { var o = Box(to, name, Vector2.zero, new Vector2(.5f, .5f), 0, 0, 0, 0); o.anchorMax = Vector2.one; o.offsetMin = new Vector2(l, b); o.offsetMax = new Vector2(-r, -t); return o; }

        public static Shape Panel(RectTransform on, Color c, float round = 10, float lean = 0, float edge = 0, bool touch = false) { var s = on.gameObject.AddComponent<Shape>(); s.color = c; s.round = round; s.lean = lean; s.edge = edge; s.raycastTarget = touch; if (c.a <= 0) s.canvasRenderer.cullTransparentMesh = true; return s; }
        /// <summary>A part that changes often gets a canvas of its own: then the rest need not be put together again for each picture.</summary>
        public static void Alone(RectTransform on, bool touch = false) { on.gameObject.AddComponent<Canvas>(); if (touch) on.gameObject.AddComponent<GraphicRaycaster>(); }
        public static Shape Ring(RectTransform on, Color c, float thick, float from = 0, float to = 1) { var s = on.gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Ring; s.color = c; s.thick = thick; s.from = from; s.to = to; s.raycastTarget = false; return s; }

        public enum Face { Text, Bold, Title }
        public static UnityEngine.UI.Text Label(RectTransform on, string text, int size, Color c, TextAnchor at = TextAnchor.MiddleCenter, Face face = Face.Bold)
        {
            var t = on.gameObject.AddComponent<UnityEngine.UI.Text>(); t.font = face == Face.Text ? assets.text : face == Face.Bold ? assets.bold : assets.title; t.fontSize = size; t.color = c; t.alignment = at; t.text = text; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; return t;
        }
        public static UnityEngine.UI.Text Label(Transform to, string text, int size, Color c, Vector2 anchor, float x, float y, float w = 200, float h = 40, TextAnchor at = TextAnchor.MiddleCenter, Face face = Face.Bold, Vector2? pivot = null) => Label(Box(to, "Label " + text, anchor, pivot ?? new Vector2(.5f, .5f), x, y, w, h), text, size, c, at, face);

        /// <summary>A button with a word. Strong ones carry the colour of the game.</summary>
        public static Tap Button(Transform to, string text, Vector2 anchor, Vector2 pivot, float x, float y, float w, float h, Action click, bool strong = false, int size = 26)
        {
            var r = Box(to, "Button " + text, anchor, pivot, x, y, w, h); var s = Panel(r, strong ? Accent : Raised, 9, h * .16f, 0, true); var t = Label(Fill(r, "Word"), text, size, strong ? OnAccent : Text, TextAnchor.MiddleCenter, strong ? Face.Title : Face.Bold); var b = r.gameObject.AddComponent<Tap>(); b.click = click; b.face = s; b.word = t; return b;
        }
        public static string Clock(float t) { if (t <= 0 || float.IsInfinity(t)) return "-:--.---"; int m = (int)(t / 60); float s = t - m * 60; return m + ":" + s.ToString("00.000", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Short(float t) => t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        public static readonly string[] Places = { "", "1ST", "2ND", "3RD" }; public static string Place(int p) => p < 4 ? Places[Mathf.Max(0, p)] : p + "TH";
    }

    /// <summary>A place to press: once, or held down.</summary>
    public sealed class Tap : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerExitHandler, IInitializePotentialDragHandler
    {
        public Action click, down, up; public Shape face; public UnityEngine.UI.Text word; public string sound = "click_0"; public bool Held { get; private set; } int finger = int.MinValue; float press; public bool off;
        public void OnInitializePotentialDrag(PointerEventData e) { e.useDragThreshold = true; }
        public void OnPointerDown(PointerEventData e) { if (off || finger != int.MinValue) return; finger = e.pointerId; Held = true; down?.Invoke(); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId != finger) return; Release(); }
        public void OnPointerExit(PointerEventData e) { }
        public void OnPointerClick(PointerEventData e) { if (off) return; if (click != null) { if (sound != null) Ui.sound?.Invoke(sound); click(); } }
        void Release() { finger = int.MinValue; if (Held) { Held = false; up?.Invoke(); } }
        void OnDisable() { Release(); press = 0; transform.localScale = Vector3.one; }
        void OnApplicationFocus(bool on) { if (!on) Release(); }
        void Update() { float want = Held ? 1 : 0; if (press == want) return; press = Mathf.MoveTowards(press, want, Time.unscaledDeltaTime * 14); transform.localScale = Vector3.one * (1 - .06f * press); }
        public void Say(string t) { if (word && word.text != t) word.text = t; }
        public void Strong(bool on) { if (face) face.Tone(on ? Ui.Accent : Ui.Raised); if (word) word.color = on ? Ui.OnAccent : Ui.Text; }
    }

    /// <summary>The round steering wheel: put a thumb anywhere on it and pull to the side.</summary>
    public sealed class WheelPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public DriverInput input; public RectTransform wheel; public float range = 128;  // in units of the canvas from the middle to full lock
        int finger = int.MinValue; float start, value, angle, spin; Canvas canvas;
        void Awake() => canvas = GetComponentInParent<Canvas>().rootCanvas;
        float X(PointerEventData e) => e.position.x / (canvas ? canvas.scaleFactor : 1);
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue) return; finger = e.pointerId; start = X(e); value = 0; input.wheelHeld = true; input.wheel = 0; }
        public void OnDrag(PointerEventData e) { if (e.pointerId != finger) return; float x = X(e); start = Mathf.Clamp(start, x - range, x + range); value = (x - start) / range; input.wheel = value; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Free(); }
        public void Free() { finger = int.MinValue; value = 0; if (input != null) { input.wheel = 0; input.wheelHeld = false; } }
        void OnDisable() { Free(); angle = spin = 0; if (wheel) wheel.localRotation = Quaternion.identity; }
        void OnApplicationFocus(bool on) { if (!on) Free(); }
        void Update()
        {
            const float Lock = 110; float dt = Mathf.Min(.033f, Time.unscaledDeltaTime); if (finger != int.MinValue) { angle = Mathf.Clamp(DriverInput.Curve(value) * input.feel, -1, 1) * Lock; spin = 0; } else if (Mathf.Abs(input.Steer) > .02f && input.Touched) { angle = Mathf.Lerp(angle, input.Steer * Lock, 1 - Mathf.Exp(-30 * dt)); spin = 0; } else { spin += (-angle * 210 - spin * 19) * dt; angle += spin * dt; if (Mathf.Abs(angle) < .3f && Mathf.Abs(spin) < 9) angle = spin = 0; }
            wheel.localRotation = Quaternion.Euler(0, 0, -angle);
        }
    }

    /// <summary>The free part of the screen: a finger on it turns the camera around the car, all the way round, and a little up and down. A thumb that only rests or slips there turns nothing.</summary>
    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public DriverInput input; int finger = int.MinValue; float rest; Vector2 begun; bool turns, tilts;
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue) return; finger = e.pointerId; begun = e.position; turns = tilts = false; }
        public void OnDrag(PointerEventData e) { if (e.pointerId != finger) return; float k = 1f / Mathf.Max(1, Screen.height); var way = (e.position - begun) * k; if (!turns && way.magnitude < .025f) return; turns = true; tilts |= Mathf.Abs(way.y) > .09f; input.looking = input.lookHeld = true; rest = 1.1f; k *= input.lookFeel; input.look = new Vector2(Mathf.DeltaAngle(0, input.look.x + e.delta.x * k * 300), Mathf.Clamp(input.look.y - (tilts ? e.delta.y * k * 80 : 0), OrbitLook.Low, OrbitLook.High)); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) { finger = int.MinValue; if (input != null) input.lookHeld = false; } }
        void OnDisable() { finger = int.MinValue; if (input != null) { input.look = Vector2.zero; input.looking = input.lookHeld = false; } }
        void OnApplicationFocus(bool on) { if (!on) OnDisable(); }
        // Let go, and it comes back behind the car, the short way: soon while it drives, a little later while it stands, and also when the finger only rests on the glass. The camera moves there on its damper, see OrbitLook.
        void Update() { if (!input.looking) return; bool on = finger != int.MinValue; rest -= Time.unscaledDeltaTime * (input.standing ? .4f : on ? .5f : 1); if (rest > 0 || on && input.standing) return; input.look = Vector2.zero; input.looking = input.lookHeld = false; if (on) finger = int.MinValue; }
    }

    /// <summary>Gas, brake and hand brake for a thumb: near the lower edge of a pedal a little, from the middle on all of it. A thumb may slide from one to the other.</summary>
    public sealed class PedalPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public DriverInput input; public RectTransform gas, brake, lever; public Shape gasFill, brakeFill; public Action<bool> pull; readonly System.Collections.Generic.Dictionary<int, Vector2> thumbs = new System.Collections.Generic.Dictionary<int, Vector2>(); readonly System.Collections.Generic.HashSet<int> pulls = new System.Collections.Generic.HashSet<int>(); float shownGas, shownBrake; bool pulled; Camera eye;
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) { eye = e.pressEventCamera; thumbs[e.pointerId] = e.position; if (lever && RectTransformUtility.RectangleContainsScreenPoint(lever, e.position, eye)) pulls.Add(e.pointerId); Press(); }
        public void OnDrag(PointerEventData e) { if (thumbs.ContainsKey(e.pointerId)) { thumbs[e.pointerId] = e.position; Press(); } }
        public void OnPointerUp(PointerEventData e) { thumbs.Remove(e.pointerId); pulls.Remove(e.pointerId); Press(); }
        void Press()
        {
            float g = 0, b = 0; bool hand = false; foreach (var thumb in thumbs)
            {
                var p = thumb.Value;
                float far = 1e9f; var on = brake; float much = 0; foreach (var pedal in new[] { brake, gas, lever })
                {
                    if (!pedal || !RectTransformUtility.ScreenPointToLocalPointInRectangle(pedal, p, eye, out var at)) continue; var r = pedal.rect; float off = Mathf.Abs(at.x - r.center.x) / r.width; if (lever) off = Mathf.Max(off, Mathf.Abs(at.y - r.center.y) / r.height); if (off >= far) continue; if (pedal == lever && !pulls.Contains(thumb.Key) && (at - r.center).magnitude > r.width * .36f) continue;   // a thumb that slips up from the gas pulls it only well inside its ring far = off; on = pedal; float k = on == brake ? input.brakeFeel : input.gasFeel; much = Mathf.Lerp(Mathf.Min(.8f, .3f * k), 1, ((at.y - r.yMin) / r.height - .06f) / (.40f / k));
                }
                if (on == lever) hand = true; else if (on == brake) b = Mathf.Max(b, much); else g = Mathf.Max(g, much);
            }
            input.gas = g; input.brake = b; Pull(hand);
        }
        void Pull(bool on) { input.lever = on; if (on != pulled) { pulled = on; pull?.Invoke(on); } }
        void Free() { thumbs.Clear(); pulls.Clear(); if (input != null) { input.gas = input.brake = 0; Pull(false); } }
        void OnDisable() { Free(); shownGas = shownBrake = 0; Fill(gasFill, 0); Fill(brakeFill, 0); }
        void OnApplicationFocus(bool on) { if (!on) Free(); }
        void Update() { float k = 1 - Mathf.Exp(-22 * Time.unscaledDeltaTime); if (Mathf.Abs(input.gas - shownGas) > .004f) Fill(gasFill, shownGas = Mathf.Lerp(shownGas, input.gas, k)); if (Mathf.Abs(input.brake - shownBrake) > .004f) Fill(brakeFill, shownBrake = Mathf.Lerp(shownBrake, input.brake, k)); }
        static void Fill(Shape s, float v) { if (!s) return; var r = s.rectTransform; var whole = ((RectTransform)r.parent).rect.height - 10; bool on = v > .02f; if (s.enabled != on) s.enabled = on; r.sizeDelta = new Vector2(r.sizeDelta.x, whole * v); }
    }

    /// <summary>Keeps a screen inside the part of the display without holes and round corners.</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect last; Vector2Int size; void OnEnable() => last = default; void Update()
        {
            var s = Screen.safeArea; var z = new Vector2Int(Screen.width, Screen.height); if (s == last && z == size || z.x == 0 || z.y == 0) return; last = s; size = z; var r = (RectTransform)transform; float side = Mathf.Max(s.xMin, z.x - s.xMax) / z.x; r.anchorMin = new Vector2(side, s.yMin / z.y); r.anchorMax = new Vector2(1 - side, s.yMax / z.y); r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
