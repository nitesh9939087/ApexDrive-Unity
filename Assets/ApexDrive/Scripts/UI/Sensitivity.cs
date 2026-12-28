using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>A bar to pull with a thumb, from 50 to 200 %, with a small step at each end.</summary>
    public sealed class Slide : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        public const float Low = .5f, High = 2, Step = .05f;
        Func<float> get; Action<float> set; RectTransform done, knob; Shape ball; Text word; float wide, shown = -1; int finger = int.MinValue;

        /// <summary>usual: where the small mark stands. big: for a page of its own, with a note below the title.</summary>
        public static Slide Make(Transform to, string title, string note, float x, float y, float w, float usual, Func<float> get, Action<float> set)
        {
            bool big = note != null; float top = big ? 34 : 26, h = big ? 48 : 46; var tl = new Vector2(0, 1); var tr = Vector2.one; var l = new Vector2(0, .5f); var m = new Vector2(.5f, .5f); var row = Ui.Box(to, title, tl, tl, x, y, w, top + h);
            var name = Ui.Label(row, title, big ? 25 : 18, big ? Ui.Text : Ui.Muted, tl, 3, 0, 300, 28, TextAnchor.UpperLeft, Ui.Face.Bold, tl); if (big) Ui.Label(row, note, 18, Ui.Muted, tl, name.preferredWidth + 18, -5, 400, 26, TextAnchor.UpperLeft, Ui.Face.Text, tl);
            var pull = Ui.Box(row, "Pull", tl, tl, h + 24, -top, w - 2 * (h + 24), h); Ui.Panel(pull, Color.clear, 0, 0, 0, true); var s = pull.gameObject.AddComponent<Slide>(); s.get = get; s.set = set; s.wide = w - 2 * (h + 24);
            s.word = Ui.Label(row, "", big ? 28 : 20, Ui.Accent, tr, -2, big ? 2 : 1, 120, 30, TextAnchor.UpperRight, Ui.Face.Bold, tr); Ui.Button(row, "-", tl, tl, 0, -top, h + 6, h, () => s.Take(get() - Step), false, 34); Ui.Button(row, "+", tr, tr, 0, -top, h + 6, h, () => s.Take(get() + Step), false, 34);
            Ui.Panel(Ui.Box(pull, "Way", l, l, 0, 0, s.wide, 12), Ui.Line, 6); s.done = Ui.Box(pull, "Done", l, l, 0, 0, 12, 12); Ui.Panel(s.done, Ui.Accent, 6); Ui.Panel(Ui.Box(pull, "Usual", l, m, At(usual) * s.wide, 0, 4, 28), new Color(1, 1, 1, .4f), 2); s.knob = Ui.Box(pull, "Knob", l, m, 0, 0, 32, 32); s.ball = Ui.Ring(s.knob, Ui.Text, 32); s.Show(); return s;
        }

        static float At(float v) => Mathf.InverseLerp(Low, High, v);
        /// <summary>Shows what is set now.</summary>
        public void Show() { float v = get(); if (Mathf.Abs(v - shown) < .001f) return; shown = v; float x = At(v) * wide; done.sizeDelta = new Vector2(Mathf.Max(12, x), 12); knob.anchoredPosition = new Vector2(x, 0); word.text = Mathf.RoundToInt(v * 100) + " %"; }
        void Take(float v) { v = Mathf.Clamp(Mathf.Round(v / Step) * Step, Low, High); if (Mathf.Abs(v - get()) > .001f) set(v); Show(); }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue) return; finger = e.pointerId; ball.Tone(Ui.Accent); knob.localScale = Vector3.one * 1.2f; Move(e); }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Move(e); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Free(); }
        void Move(PointerEventData e) { var r = (RectTransform)transform; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out var at)) Take(Mathf.Lerp(Low, High, (at.x - r.rect.xMin) / r.rect.width)); }
        void Free() { finger = int.MinValue; if (ball) { ball.Tone(Ui.Text); knob.localScale = Vector3.one; } }
        void OnDisable() => Free();
    }

    /// <summary>The page of the sensitivity: a bar for each thing at the left, the steering to try out at the right.</summary>
    public sealed partial class Menus
    {
        string fineFrom;

        void Pull(Transform to, string title, string note, float x, float y, float w, float usual, Func<float> get, Action<float> set) { var s = Slide.Make(to, title, note, x, y, w, usual, get, set); refresh.Add(s.Show); }

        void FineOpen() { fineFrom = now; Open("Sensitivity"); dim.color = new Color(.01f, .015f, .02f, .87f); }
        void FineDone() { g.save.Keep(); if (fineFrom == "Pause" || fineFrom == "OnlinePause") { g.hud.Fresh(); Open(fineFrom); } else if (fineFrom == "Settings") { now = "Settings"; Open("Settings"); } else Open("Home"); }

        void FinePage()
        {
            var p = Page("Sensitivity"); Title(p, "SENSITIVITY", null); var s = g.save; const float W = 620;
            void Row(int i, string t, string note, float usual, Func<float> get, Action<float> set) => Pull(p, t, note, 48, -124 - i * 94, W, usual, get, set);
            Row(0, "STEERING", "how far the car turns for your thumb", Save.Usual, () => s.feel, v => s.feel = v); Row(1, "STEERING SPEED", "how fast the front wheels follow", Save.Usual, () => s.quick, v => s.quick = v);
            Row(2, "GAS", "how soon the pedal is at its end", 1, () => s.gasFeel, v => s.gasFeel = v); Row(3, "BRAKE", "how soon the pedal is at its end", 1, () => s.brakeFeel, v => s.brakeFeel = v); Row(4, "CAMERA", "looking around with a finger", 1, () => s.lookFeel, v => s.lookFeel = v);
            Ui.Button(p, "DONE", BL, BL, 48, 30, 220, 66, FineDone, true, 32); Ui.Button(p, "RESET", BL, BL, 282, 30, 150, 66, () => { s.Plain(); Fresh(); }, false, 26); Choice(p, "TAP ON THE BRAKE STARTS DRIFT", new[] { "OFF", "ON" }, 446, -602, 222, () => s.brakeDrift ? 1 : 0, i => s.brakeDrift = i == 1, TL, 46, 21);

            // The same controls as in the race, and the front wheels as they answer.
            var box = Ui.Box(p, "Try", TR, TR, -48, -124, 470, 470); Ui.Panel(box, new Color(.05f, .06f, .07f, .9f), 14); Ui.Label(box, "TRY IT HERE", 22, Ui.Muted, T, 0, -26, 300, 30); var axle = Ui.Box(box, "Axle", T, M, 0, -88, 150, 8); Ui.Panel(axle, new Color(1, 1, 1, .3f), 3); var t = box.gameObject.AddComponent<TryOut>(); t.g = g;
            for (int i = 0; i < 2; i++) { var w = Ui.Box(box, "Front wheel", T, M, i == 0 ? -88 : 88, -88, 26, 66); Ui.Panel(w, Ui.Text, 7); t.fronts[i] = w; }
            var round = Ui.Fill(box, "Round"); var touch = Ui.Box(round, "Touch", B, B, 0, 0, 470, 330); Ui.Panel(touch, Color.clear, 0, 0, 0, true); var rim = Ui.Box(round, "Wheel", B, M, 0, 168, 268, 268); Hud.Wheel(rim); var pad = touch.gameObject.AddComponent<WheelPad>(); pad.input = g.input; pad.wheel = rim;
            var arrows = Ui.Fill(box, "Arrows"); var a = Ui.Button(arrows, "<", B, M, -96, 160, 150, 150, null, false, 70); a.down = () => g.input.left = true; a.up = () => g.input.left = false; var b = Ui.Button(arrows, ">", B, M, 96, 160, 150, 150, null, false, 70); b.down = () => g.input.right = true; b.up = () => g.input.right = false;
            var tilt = Ui.Label(box, "Tilt the phone to the side", 24, Ui.Text, B, 0, 160, 400, 40); refresh.Add(() => { round.gameObject.SetActive(s.steering == 0); arrows.gameObject.SetActive(s.steering == 1); tilt.gameObject.SetActive(s.steering == 2); });
        }
    }

    /// <summary>Turns two front wheels as those of the car would turn.</summary>
    public sealed class TryOut : MonoBehaviour
    {
        public Game g; public readonly RectTransform[] fronts = new RectTransform[2]; float turned;
        void Update() { float dt = Mathf.Min(.033f, Time.unscaledDeltaTime), want = g.input.Try(g.save, dt); turned = Mathf.MoveTowards(turned, want, dt * 5.5f * g.save.quick); foreach (var f in fronts) f.localRotation = Quaternion.Euler(0, 0, -32 * turned); }
        void OnDisable() { turned = 0; if (g != null && g.input != null) g.input.Free(); }
    }
}
