using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ApexDrive
{
    /// <summary>
    /// BACK of the phone (Esc on a keyboard). With gestures Android says "down" and "up" in one breath, and Unity makes its keyboard
    /// only when the first key comes: wasPressedThisFrame then missed the very first BACK. So the news themselves are read here.
    /// </summary>
    public static class BackKey
    {
        static int at = -1; static bool down;
        public static bool Pressed => at == Time.frameCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() { at = -1; down = false; InputSystem.onEvent -= Heard; InputSystem.onEvent += Heard; }

        static void Heard(InputEventPtr e, InputDevice from)
        {
            if (from is not Keyboard k || !e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>() || !k.escapeKey.ReadValueFromEvent(e, out float v)) return;
            if (v > .5f && !down) at = Time.frameCount; down = v > .5f;
        }
    }
}
