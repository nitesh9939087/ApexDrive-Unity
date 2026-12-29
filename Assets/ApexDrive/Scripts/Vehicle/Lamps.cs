using UnityEngine;

namespace ApexDrive
{
    /// <summary>The light under a car and the beat of its turn lamps. Gives the material what Racer.shader wants to know (_Signals).</summary>
    public sealed class Lamps : MonoBehaviour
    {
        public static readonly Color[] Glows = { Color.black, new Color(.10f, .80f, 1), new Color(1, .12f, .55f), new Color(.15f, 1, .45f), new Color(1, .45f, .06f), new Color(.45f, .20f, 1), new Color(1, .08f, .06f), new Color(.9f, .95f, 1) };
        public static readonly string[] GlowNames = { "OFF", "ICE", "PINK", "GREEN", "AMBER", "VIOLET", "RED", "WHITE" };
        MeshRenderer under; Material light_; float power, beat; int colour; F1Car car; float back; static readonly int Tint = Shader.PropertyToID("_Colour");

        public static Lamps Make(Transform to, GameAssets a, CarModel m, int model, bool mine)
        {
            var o = new GameObject("Lamps").AddComponent<Lamps>(); o.transform.SetParent(to, false); if (!a.under) return o; o.light_ = new Material(a.under) { name = "Light under a car" }; var t = CarLook.Shade(o.transform, o.light_, m.wide * 2 + 2.3f, m.half * 2 + 2.0f, 1); t.localPosition = new Vector3(0, .03f, 0); o.under = t.GetComponent<MeshRenderer>(); o.under.enabled = false; return o;
        }
        void OnDestroy() { if (light_) Destroy(light_); }

        /// <summary>Turn lamps left and right, reverse lamps, and how the front lamps shine.</summary>
        public Vector4 Step(F1Car c, float dt)
        {
            var s = c.show; if (s.Glow > 0) colour = s.Glow; power = Mathf.MoveTowards(power, s.Glow > 0 ? 1 : 0, dt * 4); if (under) { bool on = power > .01f; if (under.enabled != on) under.enabled = on; if (on) { var g = Glows[colour % Glows.Length] * (power * (1.0f + 1.7f * WorldLight.Gloom)); light_.SetVector(Tint, g); c.Sim.circuit.Ground(c.Sim.s, c.Sim.x, out float y, out var n); var up = F1Car.V(n); var p = c.transform.position; under.transform.SetPositionAndRotation(new Vector3(p.x, y + .03f, p.z), Quaternion.LookRotation(Vector3.ProjectOnPlane(c.transform.forward, up).normalized, up)); } }
            beat = s.Hazards ? Mathf.Repeat(beat + dt * 1.5f, 1) : 0; float turn = s.Hazards && beat < .5f ? 1 : 0; bool rear = c.Sim.forward < -.4f; back = Mathf.MoveTowards(back, rear ? 1 : 0, dt * 8); return new Vector4(turn, turn, back, s.Lights);
        }
    }
}
