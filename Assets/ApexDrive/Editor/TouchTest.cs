using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ApexDrive.Build
{
    /// <summary>
    /// Fingers on the buttons of the race. The other test drives set the gas and the wheel by themselves and would not notice
    /// a pedal that is dead for a thumb; these press what is on the screen, and "must" says what the game has to make of it.
    /// </summary>
    public static partial class CI
    {
        sealed class Finger { public Vector2 at; public GameObject down, drag; public PointerEventData e; }
        static readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>(); static Touchscreen glass;

        /// <summary>finger ID down|move|up NAME Y X: a finger as the pages hear of it. glass ID ...: a touch on a make-believe touchscreen, through everything that lies between. NAME: a box of the race, Y and X: where in it, 0 to 1. "up" needs no place.</summary>
        static IEnumerator FingerStep(Game g, string[] w)
        {
            int id = int.Parse(w[1]); string what = w[2]; bool real = w[0] == "glass"; if (!fingers.TryGetValue(id, out var f)) fingers[id] = f = new Finger(); var was = f.at;
            if (w.Length > 3)
            {
                var o = (g.stage == Stage.Menu || g.paused ? g.menuCanvas : g.hudCanvas).GetComponentsInChildren<RectTransform>().LastOrDefault(r => r.name == w[3].Replace('_', ' ') || r.name == "Round " + w[3] || r.name == "Button " + w[3].Replace('_', ' ')); if (!o) { failed = true; Note("PROBLEM: no " + w[3] + " on the screen"); yield break; }
                float P(int i) => i < w.Length ? float.Parse(w[i], CultureInfo.InvariantCulture) : .5f; f.at = RectTransformUtility.WorldToScreenPoint(letters, o.TransformPoint(new Vector3(Mathf.Lerp(o.rect.xMin, o.rect.xMax, P(5)), Mathf.Lerp(o.rect.yMin, o.rect.yMax, P(4)))));
            }
            if (real)
            {
                if (glass == null) { InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; glass = InputSystem.AddDevice<Touchscreen>(); for (int i = 0; i < 3; i++) yield return null; }
                InputSystem.QueueStateEvent(glass, new TouchState { touchId = id, position = f.at, delta = what == "down" ? Vector2.zero : f.at - was, pressure = 1, phase = what == "down" ? UnityEngine.InputSystem.TouchPhase.Began : what == "up" ? UnityEngine.InputSystem.TouchPhase.Ended : UnityEngine.InputSystem.TouchPhase.Moved });
            }
            else if (what == "down")
            {
                f.e = new PointerEventData(EventSystem.current) { pointerId = id, position = f.at, pressPosition = f.at }; var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(f.e, hits); if (hits.Count == 0) { failed = true; Note("PROBLEM: nothing under the finger on " + w[3]); yield break; }
                f.e.pointerPressRaycast = f.e.pointerCurrentRaycast = hits[0]; f.down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject); f.drag = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject); if (f.down) ExecuteEvents.Execute(f.down, f.e, ExecuteEvents.pointerDownHandler);
            }
            else if (f.e != null)
            {
                f.e.delta = f.at - was; f.e.position = f.at; if (what == "move") { if (f.drag) ExecuteEvents.Execute(f.drag, f.e, ExecuteEvents.dragHandler); }
                else { if (f.down) { ExecuteEvents.Execute(f.down, f.e, ExecuteEvents.pointerUpHandler); ExecuteEvents.Execute(f.down, f.e, ExecuteEvents.pointerClickHandler); } fingers.Remove(id); }
            }
            for (int i = 0; i < 9; i++) yield return null;   // a third of a second in the game; paused, it is only so many pictures
            Note(string.Join(" ", w) + ": " + (real ? "" : (f.down ? f.down.name : "nobody") + ", ") + Hands(g));
        }

        static string Hands(Game g) { var i = g.input; return "gas " + Two(i.gas) + " brake " + Two(i.brake) + (i.lever ? " LEVER" : "") + (i.drift ? " DRIFT" : "") + (i.boost ? " BOOST" : "") + (i.left ? " LEFT" : "") + (i.right ? " RIGHT" : "") + " wheel " + Two(i.Steer) + ", " + g.me.KmH.ToString("0") + " km/h"; }
        static string Two(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>must WHAT LOW HIGH: otherwise the run has a problem.</summary>
        static void Must(Game g, string[] w)
        {
            var i = g.input; float v = w[1] switch { "gas" => i.gas, "brake" => i.brake, "lever" => i.lever ? 1 : 0, "drift" => i.drift ? 1 : 0, "boost" => i.boost ? 1 : 0, "horn" => i.horn ? 1 : 0, "left" => i.left ? 1 : 0, "right" => i.right ? 1 : 0, "wheel" => i.Steer, "kmh" => g.me.KmH, "paused" => g.paused ? 1 : 0, _ => float.NaN };
            float low = float.Parse(w[2], CultureInfo.InvariantCulture), high = float.Parse(w[3], CultureInfo.InvariantCulture); if (v >= low && v <= high) { Note("  good: " + w[1] + " " + Two(v)); return; } failed = true; Note("PROBLEM: " + w[1] + " is " + Two(v) + " and must be " + w[2] + " to " + w[3] + " (" + Hands(g) + ")");
        }
    }
}
