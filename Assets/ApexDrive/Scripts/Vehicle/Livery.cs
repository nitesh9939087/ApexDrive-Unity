using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>The shapes of a dressed vehicle, near, in the middle and far away. Its wheels are in it and turn in the shader (Tools/livery.py).</summary>
    [Serializable]
    public sealed class WorkShapes { public string id; public Mesh near, mid, far; }

    /// <summary>
    /// Lights and signs for a body that is not dressed in one piece: a light bar on its roof and the word on its doors. The vehicles of the work wear all that in their own picture (WorkLook);
    /// Dress is for everybody who puts a police car together himself. The shapes are shared by all, and so are the two materials of each kind: lights on, lights off.
    /// </summary>
    public sealed class Livery
    {
        /// <summary>How bright the lamps of a light bar are, left and right: two short flashes on one side, then two on the other.</summary>
        public static Vector4 Blink(float time)
        {
            float u = Mathf.Repeat(time * 1.55f, 1), half = Mathf.Repeat(u * 2, 1); bool on = half < .22f || half > .36f && half < .58f; float bright = on ? 7 : .05f; return u < .5f ? new Vector4(bright, .05f, 0, 0) : new Vector4(.05f, bright, 0, 0);
        }
        public static readonly int BeaconId = Shader.PropertyToID("_Beacon");
        static readonly Color Left = new Color(1, .05f, .03f), Right = new Color(.06f, .18f, 1);

        // One pair of materials for each kind, for all cars of the game.
        sealed class Coat { public string kind; public Material on, off; public float at = -1; }
        static readonly Coat[] coats = new Coat[4];
        static Coat Of(string kind, GameAssets a)
        {
            for (int i = 0; i < coats.Length; i++)
            {
                if (coats[i] != null && coats[i].kind != kind) continue;
                if (coats[i] == null || !coats[i].on) coats[i] = new Coat { kind = kind, on = new Material(a.livery) { name = "Livery " + kind + " lit" }, off = new Material(a.livery) { name = "Livery " + kind } };
                return coats[i];
            }
            return coats[0];
        }

        WorkLook look; F1Car car; Coat coat; MeshRenderer[] parts; Transform top; float half; bool lit, blinks; GameAssets a;

        /// <summary>
        /// Puts lights and words onto a body. kind: police, medic, cab, bus. wide, half, high: half its width, half its length and its height, as in CarModel; frontZ: place of its front wheels.
        /// A vehicle of the work has all that already: then only its own lights are switched.
        /// </summary>
        public static Livery Dress(Transform hull, string kind, float wide, float half, float high, float frontZ, GameAssets a)
        {
            var l = new Livery { a = a }; l.look = hull ? hull.GetComponentInParent<WorkLook>(true) : null; if (l.look) { l.car = l.look.GetComponent<F1Car>(); return l; }
            var bar = a.Work("bar-" + kind); var side = a.Work("side-" + kind); l.coat = Of(kind, a); l.blinks = kind == "police" || kind == "medic"; l.parts = new MeshRenderer[2]; if (!hull) return l;
            float middle = frontZ - 1.5f; if (bar != null) { l.top = CarLook.Part(hull, "Lights", bar.near, l.coat.off, ShadowCastingMode.Off); l.top.localPosition = new Vector3(0, high - .02f, middle - .1f); l.top.localScale = new Vector3(Mathf.Min(1, wide), 1, 1); l.parts[0] = l.top.GetComponent<MeshRenderer>(); l.half = .36f * Mathf.Min(1, wide); }
            if (side != null) { var t = CarLook.Part(hull, "Words", side.near, l.coat.off, ShadowCastingMode.Off); t.localPosition = new Vector3(0, high * .37f, kind == "bus" ? 0 : middle + .1f); t.localScale = new Vector3(wide + .012f, 1, 1); l.parts[1] = t.GetComponent<MeshRenderer>(); }
            // A taxi is free and a bus has its number until somebody says something else.
            if (!l.blinks) l.Step(0, true); return l;
        }

        /// <summary>Every picture. lights: the light bar blinks; for a taxi: it is free.</summary>
        public void Step(float time, bool lights)
        {
            if (look) { if (car) { car.show.Siren = lights; } return; }
            if (lights != lit) { lit = lights; foreach (var p in parts) if (p) p.sharedMaterial = lit ? coat.on : coat.off; }
            if (!lit) return; var b = blinks ? Blink(time) : new Vector4(1.6f + WorldLight.Gloom, 1, 0, 0); if (coat.at != time) { coat.at = time; coat.on.SetVector(BeaconId, b); } if (blinks && top) Shine(a, top, 0, .09f, 0, half, b);
        }

        /// <summary>The glow round the lamps of a light bar, and their colours on the road when it is dark. x is half the way between the lamps, in the space of the vehicle.</summary>
        internal static void Shine(GameAssets a, Transform on, float ground, float y, float z, float x, Vector4 b)
        {
            bool left = b.x > 1; if (!left && b.y <= 1) return; var tone = left ? Left : Right; var at = on.TransformPoint(new Vector3(left ? -x : x, y, z)); var all = Beacons.On(a); float gloom = WorldLight.Gloom;
            all.Light(at, .9f + gloom * .9f, tone * (.55f + .5f * gloom)); all.Light(at, .34f, Color.Lerp(tone, Color.white, .35f) * 1.1f); if (gloom > .15f) all.Wash(on.TransformPoint(new Vector3(left ? -x * 3 : x * 3, ground, z)), 11, tone * (.34f * gloom));
        }
    }

    /// <summary>All soft lights of beacons in one shape: whoever has one says it in each picture, and it is gone in the next. One draw for a whole street of them.</summary>
    [DefaultExecutionOrder(90)]
    public sealed class Beacons : MonoBehaviour
    {
        struct Spot { public Vector3 at; public float wide; public Color tone; public bool flat; }
        const int Most = 72; static Beacons one; readonly Spot[] all = new Spot[Most]; readonly Vector3[] v = new Vector3[Most * 4]; readonly Color[] c = new Color[Most * 4]; Mesh shape; int n, before;

        public static Beacons On(GameAssets a)
        {
            if (one) return one; one = new GameObject("Beacons").AddComponent<Beacons>(); var m = one.shape = new Mesh { name = "Beacons", hideFlags = HideFlags.DontSave }; m.MarkDynamic(); var u = new Vector2[Most * 4]; var t = new int[Most * 6];
            for (int i = 0; i < Most; i++) { int q = i * 4, k = i * 6; u[q + 1] = new Vector2(1, 0); u[q + 2] = new Vector2(0, 1); u[q + 3] = new Vector2(1, 1); t[k] = q; t[k + 1] = q + 2; t[k + 2] = q + 3; t[k + 3] = q; t[k + 4] = q + 3; t[k + 5] = q + 1; }
            m.vertices = one.v; m.uv = u; m.colors = one.c; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); CarLook.Part(one.transform, "Lights", m, a.glow, ShadowCastingMode.Off); return one;
        }
        /// <summary>A light that looks at the eye. wide: metres.</summary>
        public void Light(Vector3 at, float wide, Color tone) { if (n < Most) all[n++] = new Spot { at = at, wide = wide, tone = tone }; }
        /// <summary>Light that lies on the ground.</summary>
        public void Wash(Vector3 at, float wide, Color tone) { if (n < Most) all[n++] = new Spot { at = at, wide = wide, tone = tone, flat = true }; }

        void LateUpdate()
        {
            if (n == 0 && before == 0) return; var cam = Camera.main; if (!cam) { n = 0; return; } var eye = cam.transform.position;
            for (int i = 0; i < n; i++)
            {
                ref var s = ref all[i]; var to = eye - s.at; float d = to.magnitude; Vector3 right, up; if (s.flat) { right = Vector3.right; up = Vector3.forward; } else { var w = to / Mathf.Max(d, .01f); right = Vector3.Cross(Vector3.up, w).normalized; up = Vector3.Cross(w, right); s.at += w * .25f; }
                // Far away it stays as large on the screen as a lamp does that one looks into.
                float half = (s.flat ? s.wide : s.wide + d * .006f) * .5f, far = Mathf.Clamp01(1.15f - d / 420); int q = i * 4; v[q] = s.at - (right + up) * half; v[q + 1] = s.at + (right - up) * half; v[q + 2] = s.at + (up - right) * half; v[q + 3] = s.at + (right + up) * half; var tone = s.tone * far; tone.a = 1; c[q] = c[q + 1] = c[q + 2] = c[q + 3] = tone;
            }
            for (int i = n * 4; i < before * 4; i++) v[i] = Vector3.zero; before = n; n = 0; shape.vertices = v; shape.colors = c;
        }
        void OnDestroy() { if (shape) Destroy(shape); if (one == this) one = null; }
    }
}
