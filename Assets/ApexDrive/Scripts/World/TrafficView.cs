using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>Shows the vehicles of the everyday traffic (Core/Traffic.cs). Each place of the traffic has one body that is dressed anew for the next vehicle, so nothing is made or thrown away while one drives.</summary>
    [DefaultExecutionOrder(65)]
    public sealed class TrafficView : MonoBehaviour
    {
        sealed class Slot { public GameObject on; public Transform at, shade; public MeshFilter shape, dark; public MeshRenderer body, cast; public Material coat, skin, dress, mine; public int born = -1, level = -1; public Mesh near, mid, far; public Vector3 p0, p1, a0, a1; public float r0, r1, lamp, lean; public Vector4 rim; public Ride ride; }
        readonly List<Slot> all = new List<Slot>(); readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>(); GameAssets assets; Mover[] traffic; Circuit road; OpenMap map; float stepAt, stepLong; GameObject trial; static readonly int Body = Shader.PropertyToID("_Body");

        public static TrafficView Make(GameAssets a, Transform to)
        {
            var o = new GameObject("Traffic"); o.transform.SetParent(to, false); var t = o.AddComponent<TrafficView>(); t.assets = a; foreach (var m in a.rides) t.shapes[m.name] = m; t.Lamps(); return t;
        }

        public void Show(Traffic t, Circuit ring)
        {
            Show(t.all, ring, null, Time.fixedDeltaTime);
        }
        /// <summary>The cars of the town, on the ground of the open world. seconds: from one of their steps to the next.</summary>
        public void Show(Mover[] movers, OpenMap map, float seconds) => Show(movers, null, map, seconds);
        void Show(Mover[] movers, Circuit ring, OpenMap map, float seconds)
        {
            traffic = movers; road = ring; this.map = map; stepLong = seconds; while (all.Count < movers.Length) all.Add(New(all.Count)); foreach (var s in all) { s.born = -1; s.on.SetActive(false); } gameObject.SetActive(true); Before(); After();
        }
        public void Close() { traffic = null; foreach (var s in all) s.on.SetActive(false); Try(false, null); gameObject.SetActive(false); }

        Slot New(int i)
        {
            var s = new Slot { on = new GameObject("Vehicle " + i) }; s.on.SetActive(false); s.at = s.on.transform; s.at.SetParent(transform, false); s.coat = new Material(assets.racer) { name = "Vehicle" }; s.skin = new Material(assets.traffic) { name = "Vehicle with a picture" };
            var body = CarLook.Part(s.at, "Body", shapes["van 0 near"], s.coat, ShadowCastingMode.Off); s.shape = body.GetComponent<MeshFilter>(); s.body = body.GetComponent<MeshRenderer>(); var cast = CarLook.Part(s.at, "Shadow", shapes["van 0 far"], s.coat, ShadowCastingMode.ShadowsOnly); s.dark = cast.GetComponent<MeshFilter>(); s.cast = cast.GetComponent<MeshRenderer>(); s.shade = CarLook.Shade(s.at, assets.shade, 2, 4, .82f); return s;
        }

        // Another vehicle has come to this place.
        void Dress(Slot s, Mover m)
        {
            s.born = m.born; s.ride = m.ride; s.level = -1; var r = m.ride; if (r.model > 0)
            {
                var k = assets.racers[r.model - 1]; var c = Cars.Of(r.model); s.near = k.near; s.mid = k.mid; s.far = k.far; s.mine = s.coat; RacerLook.Shapes(s.mine, c); Coats.Put(s.mine, Rides.Paints[m.coat % Rides.Paints.Length]); s.rim = new Vector4(c.rim, c.rim, c.rim * 1.02f, 0);
            }
            else
            {
                if (r.dressed && assets.Work(r.id) is WorkShapes w) Company(s, m, w); else Everyday(s, m);
                s.mine.SetVector(RacerLook.Front, new Vector4(r.frontX, r.radius, r.frontZ, r.radius)); s.mine.SetVector(RacerLook.Rear, new Vector4(r.rearX, r.radius, r.rearZ, r.radius)); s.mine.SetFloat(RacerLook.Alone, 0); s.rim = new Vector4(.3f, .3f, .31f, 0);
            }
            s.body.sharedMaterial = s.cast.sharedMaterial = s.mine; s.dark.sharedMesh = r.model > 0 ? s.mid : s.far; s.shade.localScale = new Vector3(r.wide * 2 + .3f, 1, r.half * 2 + .45f); s.lamp = s.lean = 0;
        }
        void Everyday(Slot s, Mover m)
        {
            var r = m.ride; string name = r.dressed ? "van 0" : r.id + " " + (r.painted ? 0 : m.coat); s.near = shapes[name + " near"]; s.mid = r.painted ? shapes[name + " mid"] : s.near; s.far = shapes[name + " far"]; s.mine = r.painted ? s.coat : s.skin; if (r.painted) Coats.Put(s.mine, Rides.Paints[m.coat % Rides.Paints.Length]); if (!r.painted) { s.mine.SetVector(PaintId, new Vector4(1, 1, 1, 0)); s.mine.SetVector(SecondId, new Vector4(1, 1, 1, 0)); }
        }
        // In the colours of a company. Its material is made when the first one comes to this place. What shines on it: three taxis of four are free, and the board of a bus always says where it goes.
        void Company(Slot s, Mover m, WorkShapes w)
        {
            s.near = w.near; s.mid = w.mid ? w.mid : w.near; s.far = w.far ? w.far : s.mid; if (!s.dress) s.dress = new Material(assets.livery) { name = "Vehicle of a company" }; s.mine = s.dress; float sign = m.ride.id == "cab" ? m.coat > 0 ? 1.6f : .03f : m.ride.id == "citybus" ? 1.8f : 0; s.mine.SetVector(Livery.BeaconId, new Vector4(sign, 0, 0, 0));
        }
        static readonly int PaintId = Shader.PropertyToID("_Paint"), SecondId = Shader.PropertyToID("_Second");

        /// <summary>Around each step of the traffic: where everything was, and where it is now. The pictures lie in between.</summary>
        public void Before() { if (traffic == null) return; for (int i = 0; i < all.Count && i < traffic.Length; i++) { var s = all[i]; var m = traffic[i]; if (!m.on) continue; s.p0 = F1Car.V(m.place); s.a0 = F1Car.V(m.ahead); s.r0 = m.roll; } }
        public void After() { if (traffic == null) return; for (int i = 0; i < all.Count && i < traffic.Length; i++) { var s = all[i]; var m = traffic[i]; if (!m.on) continue; s.p1 = F1Car.V(m.place); s.a1 = F1Car.V(m.ahead); s.r1 = m.roll; if (m.born != s.born) { Dress(s, m); s.p0 = s.p1; s.a0 = s.a1; s.r0 = s.r1; } } stepAt = Time.fixedTime; }

        void LateUpdate()
        {
            if (traffic == null) return; var cam = Camera.main; if (!cam) return; float dt = Time.deltaTime, k = Mathf.Clamp01((Time.time - stepAt) / stepLong), zoom = cam.fieldOfView / 60, gloom = WorldLight.Gloom; eye = cam.transform.position; lit = 0;
            for (int i = 0; i < all.Count && i < traffic.Length; i++)
            {
                var s = all[i]; var m = traffic[i]; bool on = m.on && m.born == s.born; if (s.on.activeSelf != on) s.on.SetActive(on); if (!on) continue; var p = Vector3.Lerp(s.p0, s.p1, k); var way = Vector3.Slerp(s.a0, s.a1, k); float d = (p - eye).magnitude * zoom;
                // Near by it lies on the road as the road lies, far away nobody sees that.
                var up = Vector3.up; if (d < 260) { float y; System.Numerics.Vector3 n; if (map != null) map.Ground(p.x, p.z, p.y + 1, out y, out n); else road.Ground(road.Wrap((float)(m.at % road.Length)), m.x, out y, out n); up = F1Car.V(n); p.y = y; } way = Vector3.ProjectOnPlane(way, up).normalized; if (way.sqrMagnitude < .5f) way = Vector3.forward; s.at.SetPositionAndRotation(p, Quaternion.LookRotation(way, up));
                int level = d < 26 + (s.level == 0 ? 4 : 0) ? 0 : d < (s.ride.model > 0 ? 90 : 52) + (s.level == 1 ? 8 : 0) ? 1 : 2; if (level != s.level) { s.level = level; s.shape.sharedMesh = level == 0 ? s.near : level == 1 ? s.mid : s.far; }
                bool dark = d < 80, shade = d < 170; if (s.cast.enabled != dark) s.cast.enabled = dark; if (s.shade.gameObject.activeSelf != shade) s.shade.gameObject.SetActive(shade); s.lamp = Mathf.Lerp(s.lamp, m.brake > .15f ? 1 : 0, 1 - Mathf.Exp(-22 * dt)); s.lean = Mathf.Lerp(s.lean, Mathf.Clamp(-m.sideways * (s.ride.heavy ? .014f : .02f), -.05f, .05f), 1 - Mathf.Exp(-5 * dt));
                if (d < 220) { s.rim.w = Mathf.Clamp01((m.speed * 3.6f - 40) / 60); s.mine.SetVector(RacerLook.Rim, s.rim); s.mine.SetVector(Body, new Vector4(s.lean, 0, 0, 0)); s.mine.SetVector(RacerLook.Motion, new Vector4(Mathf.Lerp(s.r0, s.r1, k) % (Mathf.PI * 2), 0, s.lamp * 2.4f, 0)); }
                Shine(s, way, d, gloom);
            }
            Shown();
        }

        // --- Lamps: soft lights that turn to the eye, so that one sees at night from afar who comes and who brakes -------
        const int Lights = 160; readonly Vector3[] lv = new Vector3[Lights * 4]; readonly Color[] lc = new Color[Lights * 4]; Mesh lights; int lit, before; Vector3 eye;
        void Lamps()
        {
            lights = new Mesh { name = "Lamps of the traffic", hideFlags = HideFlags.DontSave }; lights.MarkDynamic(); var u = new Vector2[Lights * 4]; var t = new int[Lights * 6]; for (int i = 0; i < Lights; i++) { int a = i * 4, b = i * 6; u[a + 1] = new Vector2(1, 0); u[a + 2] = new Vector2(0, 1); u[a + 3] = new Vector2(1, 1); t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 3; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 1; }
            lights.vertices = lv; lights.uv = u; lights.colors = lc; lights.triangles = t; lights.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); CarLook.Part(transform, "Lamps", lights, assets.glow, ShadowCastingMode.Off);
        }
        void Shine(Slot s, Vector3 way, float d, float gloom)
        {
            if (d > 620 || gloom < .12f && (s.lamp < .1f || d > 130)) return; var r = s.ride; var to = eye - s.at.position; bool front = Vector3.Dot(to, way) > 0; if (front && gloom < .12f) return; float far = Mathf.Clamp01(1 - d / 620), wide = front ? .5f + d * .0052f : .34f + d * .003f; var up = Vector3.up; var right = Vector3.Cross(up, -to.normalized); float x = front ? r.lampX : r.tailX;
            // Lamps that look straight at the eye are brighter than those seen from the side.
            float face = Mathf.Clamp01(Mathf.Abs(Vector3.Dot(to.normalized, way)) * 1.6f - .5f), much = front ? gloom * (.35f + .65f * face) * (.5f + .5f * far) * 1.5f : (gloom * .5f + s.lamp * .8f) * far; var tone = front ? new Color(1 * much, .93f * much, .78f * much, 1) : new Color(1 * much, .05f * much, .03f * much, 1);
            for (int e = -1; e < 2; e += 2) { if (x == 0 && e > 0 || lit >= Lights) break; var at = s.at.TransformPoint(new Vector3(e * x, front ? r.lampY : r.tailY, front ? r.half + .04f : -r.half - .04f)); var h = right * wide; var v = up * wide; int q = lit++ * 4; lv[q] = at - h - v; lv[q + 1] = at + h - v; lv[q + 2] = at - h + v; lv[q + 3] = at + h + v; lc[q] = lc[q + 1] = lc[q + 2] = lc[q + 3] = tone; }
        }
        void Shown() { if (lit == 0 && before == 0) return; for (int i = lit * 4; i < before * 4; i++) lv[i] = Vector3.zero; before = lit; lights.vertices = lv; lights.colors = lc; }

        /// <summary>Hangs one of each shape before the camera behind the dark cover, so that the graphics chip knows them all before the ride. false takes them away.</summary>
        public void Try(bool on, Transform cam)
        {
            if (trial) Destroy(trial); trial = null; if (!on) return; trial = new GameObject("Trial"); trial.transform.SetParent(transform, false); int i = 0; void Hang(Mesh m, Material mat) { var t = CarLook.Part(trial.transform, m.name, m, mat, ShadowCastingMode.On); t.SetPositionAndRotation(cam.position + cam.forward * 30 + cam.right * (i % 9 - 4) * 3 + cam.up * (i / 9 - 2) * 2, Quaternion.identity); t.localScale = Vector3.one * .4f; i++; }
            var painted = new HashSet<string>(); foreach (var r in Rides.All) if (r.painted) painted.Add(r.id); foreach (var m in assets.rides) Hang(m, painted.Contains(m.name.Split(' ')[0]) ? assets.racer : assets.traffic); foreach (var r in Rides.All) if (r.model > 0) { var k = assets.racers[r.model - 1]; Hang(k.near, assets.racer); Hang(k.mid, assets.racer); Hang(k.far, assets.racer); } if (assets.works != null) foreach (var w in assets.works) if (w.mid) { Hang(w.near, assets.livery); Hang(w.mid, assets.livery); Hang(w.far, assets.livery); }
        }

        /// <summary>Where the vehicle with this number stands on the screen.</summary>
        public Transform At(int i) => i < all.Count ? all[i].at : null;

        void OnDestroy() { foreach (var s in all) { Destroy(s.coat); Destroy(s.skin); if (s.dress) Destroy(s.dress); } if (lights) Destroy(lights); }
    }
}
