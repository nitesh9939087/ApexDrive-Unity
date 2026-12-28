using UnityEngine;

namespace ApexDrive
{
    /// <summary>Smoke of tyres, sparks, spray, falling rain, rubber on the road, and the coloured line that shows where to brake.</summary>
    [DefaultExecutionOrder(70)]
    public sealed class Effects : MonoBehaviour
    {
        public GameAssets assets; public Camera cam; public F1Car car; public bool line = true, racing; public float amount = 1; ParticleSystem smoke, sparks, spray, rain; Mesh marks, guide; Transform guideAt; Material guideMat; float spark; static readonly ParticleSystem.EmitParams none;

        const int Marks = 700; readonly Vector3[] mv = new Vector3[Marks * 4]; readonly Color32[] mc = new Color32[Marks * 4]; readonly Vector2[] mu = new Vector2[Marks * 4]; int markAt; bool marksNew; readonly Vector3[] lastL = new Vector3[4], lastR = new Vector3[4]; readonly bool[] was = new bool[4]; readonly float[] run = new float[4], lastA = new float[4];
        const int Dashes = 46; readonly Vector3[] gv = new Vector3[Dashes * 4]; readonly Color[] gc = new Color[Dashes * 4];

        public void Begin()
        {
            smoke = Make("Smoke", assets.smoke, 130, ParticleSystemRenderMode.Billboard, 0, .9f, 0, 34); sparks = Make("Sparks", assets.glow, 240, ParticleSystemRenderMode.Stretch, 1.1f, 0); spray = Make("Spray", assets.smoke, 420, ParticleSystemRenderMode.Billboard, 0, 1.6f, 40, 55); rain = Make("Rain", assets.glow, 900, ParticleSystemRenderMode.Stretch, 0, 0); var rr = rain.GetComponent<ParticleSystemRenderer>(); rr.velocityScale = .022f; rr.lengthScale = 1;
            marks = Quads("Rubber", assets.skid, mv, mu, Marks, out _); var mr = guideMat = new Material(assets.glow) { name = "Line" }; mr.renderQueue = 2990; guide = Quads("Braking line", mr, gv, new Vector2[Dashes * 4], Dashes, out guideAt);
        }

        Mesh Quads(string name, Material m, Vector3[] v, Vector2[] u, int n, out Transform at)
        {
            var mesh = new Mesh { name = name }; mesh.MarkDynamic(); var t = new int[n * 6]; for (int i = 0; i < n; i++) { u[i * 4] = new Vector2(0, 0); u[i * 4 + 1] = new Vector2(1, 0); u[i * 4 + 2] = new Vector2(0, 1); u[i * 4 + 3] = new Vector2(1, 1); int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 3; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 1; }
            mesh.vertices = v; mesh.uv = u; mesh.colors = new Color[n * 4]; mesh.triangles = t; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 6000); var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(transform, false); at = o.transform; o.GetComponent<MeshFilter>().sharedMesh = mesh; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return mesh;
        }

        ParticleSystem Make(string name, Material mat, int most, ParticleSystemRenderMode mode, float gravity, float grow, int first = 0, int last = 0)
        {
            var o = new GameObject(name); o.SetActive(false); o.transform.SetParent(transform, false); var p = o.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var m = p.main; m.playOnAwake = true; m.loop = true; m.maxParticles = most; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = gravity; m.startSpeed = 0; m.startLifetime = 1; var e = p.emission; e.enabled = false; var s = p.shape; s.enabled = false;
            if (grow > 0) { var z = p.sizeOverLifetime; z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f, 0, 2.2f), new Keyframe(1, 1, .3f, 0))); var c = p.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .08f), new GradientAlphaKey(.55f, .45f), new GradientAlphaKey(0, 1) }); c.color = g; var d = p.limitVelocityOverLifetime; d.enabled = true; d.dampen = .06f; d.limit = 1.5f; }
            if (last > first) { var a = p.textureSheetAnimation; a.enabled = true; a.numTilesX = a.numTilesY = 8; a.animation = ParticleSystemAnimationType.WholeSheet; a.cycleCount = 1; a.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, (first + .1f) / 64, 1, (last + .9f) / 64)); }
            var r = o.GetComponent<ParticleSystemRenderer>(); r.renderMode = mode; r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.velocityScale = .035f; r.lengthScale = 1; r.sortMode = mode == ParticleSystemRenderMode.Billboard ? ParticleSystemSortMode.OldestInFront : ParticleSystemSortMode.None; r.minParticleSize = 0; r.maxParticleSize = .6f; o.SetActive(true); p.Play(); return p;
        }

        /// <summary>One of each, so that their shaders are ready.</summary>
        public void Try(Vector3 at) { var e = none; e.position = at; e.startLifetime = .2f; e.startSize = 1; e.startColor = Color.white; foreach (var p in new[] { smoke, sparks, spray, rain }) p.Emit(e, 1); }
        public void Clear() { smoke.Clear(); sparks.Clear(); spray.Clear(); rain.Clear(); System.Array.Clear(mc, 0, mc.Length); marksNew = true; for (int i = 0; i < 4; i++) was[i] = false; }

        static Vector3 V(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        void LateUpdate()
        {
            if (!car || car.Sim == null || !cam || smoke == null) return; float dt = Mathf.Min(.05f, Time.deltaTime); var look = cam.transform; Rain(dt, look); Guide(); if (dt <= 0) return; Push(dt, look);
            foreach (var c in F1Car.All) { float d = (c.transform.position - look.position).sqrMagnitude; if (d < (c == car ? 1e9f : 90 * 90)) Tyres(c, dt, c == car); } if (marksNew) { marks.vertices = mv; marks.colors32 = mc; marksNew = false; }
            // Walls and hits.
            float power = car.hit; if (power > 1.2f) Sparks(car.hitAt, car.Velocity, Mathf.Min(40, 6 + power * 3), -car.hitSide); if (car.scrape > 4) { spark += dt * Mathf.Min(120, car.scrape * 6); if (spark > 1) { int n = (int)spark; spark -= n; Sparks(car.transform.position + car.transform.right * (car.Sim.wallSide * car.Sim.spec.halfWidth) + car.transform.forward * Random.Range(-1.6f, 2.2f) + Vector3.up * .25f, car.Velocity, n, -car.Sim.wallSide); } }
            // The plank below the floor touches the road at speed.
            var s = car.Sim; if (s.forward > 62 && Mathf.Abs(s.accelForward) < 3) { float press = Mathf.Max(s.wheels[2].spring.compression, s.wheels[3].spring.compression); if (press > (s.Arcade ? s.Sag(2) + s.spec.arcTravel * .6f : .058f) && Random.value < dt * 26) Sparks(car.transform.TransformPoint(new Vector3(Random.Range(-.3f, .3f), .04f, -1.2f)), car.Velocity * .82f, 5, 0); }
        }

        // The boost: fire from the exhaust, and streaks of air that rush past.
        void Push(float dt, Transform eye)
        {
            var s = car.Sim; if (!racing || !s.Arcade) return; var v = car.Velocity; float hot = s.boosting ? 1 : 0; fire += dt * 90 * hot * amount; var tail = car.transform.TransformPoint(new Vector3(0, car.model > 0 ? .34f : .42f, car.Sim.spec.tailZ + (car.model > 0 ? .06f : .28f))); var back = -car.transform.forward;
            while (fire > 1) { fire--; var e = none; e.position = tail + Random.insideUnitSphere * .07f + v * (Random.value * dt); e.velocity = v + back * Random.Range(5f, 13f) + Random.insideUnitSphere * .7f; e.startLifetime = Random.Range(.05f, .13f); e.startSize = Random.Range(.12f, .24f); e.startColor = Color.Lerp(new Color(.35f, .6f, 1, .9f), new Color(1, .55f, .15f, .9f), Random.value); sparks.Emit(e, 1); }
            float rush = Mathf.Max(hot, Mathf.Clamp01((s.speed - 72) / 22) * .5f); streak += dt * 60 * rush * amount; while (streak > 1) { streak--; float a = Random.value * Mathf.PI * 2, far = Random.Range(2.6f, 6.5f); var e = none; e.position = eye.position + eye.forward * Random.Range(12f, 34f) + eye.right * (Mathf.Cos(a) * far * 1.5f) + eye.up * (Mathf.Abs(Mathf.Sin(a)) * far + .2f); e.velocity = v * .25f; e.startLifetime = .3f; e.startSize = .022f; e.startColor = new Color(.9f, .95f, 1, .16f + .16f * hot); rain.Emit(e, 1); }
        }
        float fire, streak;

        void Sparks(Vector3 at, Vector3 v, float n, int side)
        {
            var e = none; var right = car.transform.right; for (int i = 0; i < n * amount; i++) { e.position = at + Random.insideUnitSphere * .08f; e.velocity = v * Random.Range(.45f, .92f) + right * (side * Random.Range(.5f, 5f)) + Vector3.up * Random.Range(.4f, 4.6f) + Random.insideUnitSphere * 1.6f; e.startLifetime = Random.Range(.18f, .62f); e.startSize = Random.Range(.02f, .045f); e.startColor = Color.Lerp(new Color(1, .55f, .16f), new Color(1, .86f, .5f), Random.value); sparks.Emit(e, 1); }
        }

        void Tyres(F1Car c, float dt, bool mine)
        {
            var s = c.Sim; var t = c.transform; float v = s.speed; bool wet = s.wet > .5f, heavy = car.Sim.Arcade; var up = Vector3.up;
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref s.wheels[i]; float slip = Mathf.Max((Mathf.Abs(w.slipAngle) - .13f) * 5, (Mathf.Abs(w.slipRatio) - .17f) * 3.2f); slip = w.grounded && v > 4 ? Mathf.Clamp01(slip) : 0; var at = t.TransformPoint(new Vector3(w.mount.X, 0, w.mount.Z)); s.circuit.Ground(w.s, w.x, out float y, out _); at.y = y + .014f; var right = t.right * (i < 2 ? .17f : .2f);
                if (mine)
                {
                    float a = wet || w.surface == Surface.Grass || w.surface == Surface.Gravel ? 0 : slip * .8f; run[i] += v * dt; if (a > .04f || was[i] && a > .02f) { var l = at - right; var r = at + right; if (was[i] && (l - lastL[i]).sqrMagnitude < 25) { if (run[i] > .35f) { int k = markAt * 4; mv[k] = lastL[i]; mv[k + 1] = lastR[i]; mv[k + 2] = l; mv[k + 3] = r; mc[k] = mc[k + 1] = new Color32(0, 0, 0, (byte)(lastA[i] * 255)); mc[k + 2] = mc[k + 3] = new Color32(0, 0, 0, (byte)(a * 255)); markAt = (markAt + 1) % Marks; marksNew = true; lastL[i] = l; lastR[i] = r; lastA[i] = a; run[i] = 0; } } else { lastL[i] = l; lastR[i] = r; lastA[i] = a; run[i] = 0; } was[i] = true; } else was[i] = false;
                }
                // Wheels beside the road throw up dust, bits of grass or, in the rain, mud.
                bool sand = w.surface == Surface.Gravel; if (w.grounded && (sand || w.surface == Surface.Grass)) { if (v > 5 && Random.value < dt * Mathf.Min(sand ? 34 : 15, v * (sand ? 1.3f : .5f)) * amount) { var e = none; e.position = at + up * .15f + Random.insideUnitSphere * .2f; e.velocity = c.Velocity * Random.Range(.25f, .5f) + up * Random.Range(.6f, sand ? 3.2f : 1.8f) + Random.insideUnitSphere * .9f; e.startLifetime = Random.Range(.5f, sand ? 1.3f : .8f); e.startSize = Random.Range(.8f, sand ? 2.4f : 1.4f) * (.6f + v / 80); e.rotation = Random.value * 360; float lit = wet ? .55f : 1; e.startColor = sand ? new Color(.76f * lit, .66f * lit, .48f * lit, .34f) : new Color(.42f * lit, .44f * lit, .26f * lit, .24f); smoke.Emit(e, 1); } continue; }
                if (slip > (heavy ? .55f : .3f) && !wet && Random.value < dt * (heavy ? 18 : 34) * slip * amount) { var e = none; e.position = at + up * .12f + Random.insideUnitSphere * .1f; e.velocity = c.Velocity * .22f + up * Random.Range(.4f, 1.3f) + Random.insideUnitSphere * .5f; e.startLifetime = Random.Range(.55f, 1.15f); e.startSize = Random.Range(.9f, 1.8f); e.rotation = Random.value * 360; e.startColor = new Color(.8f, .8f, .82f, .32f * slip); smoke.Emit(e, 1); }
                if (wet && w.grounded && v > 14 && i > 1 && Random.value < dt * Mathf.Min(44, v * .8f) * amount * (mine ? 1 : .6f)) { var e = none; e.position = at + up * .2f - t.forward * .4f + Random.insideUnitSphere * .2f; e.velocity = c.Velocity * Random.Range(.35f, .6f) + up * Random.Range(1.2f, 3.4f) + t.right * Random.Range(-1f, 1f); e.startLifetime = Random.Range(.5f, 1.15f); e.startSize = Random.Range(1.2f, 3f) * (.6f + v / 90); e.rotation = Random.value * 360; e.startColor = new Color(.82f, .87f, .92f, .13f); spray.Emit(e, 1); }
            }
        }

        void Rain(float dt, Transform eye)
        {
            if (car.Sim.wet < .5f || car.Sim.circuit.InTunnel(car.Sim.s)) return; var v = car.Velocity; float n = dt * 780 * amount; int k = (int)n + (Random.value < n % 1 ? 1 : 0); for (int i = 0; i < k; i++) { var e = none; var p = eye.position + eye.forward * Random.Range(2f, 22f) + eye.right * Random.Range(-11f, 11f) + Vector3.up * Random.Range(1f, 9f); e.position = p + v * .1f; e.velocity = new Vector3(1.2f, -15, .5f) + v * .02f; e.startLifetime = .55f; e.startSize = .014f; e.startColor = new Color(.62f, .7f, .8f, .33f); rain.Emit(e, 1); }
        }

        void Guide()
        {
            bool on = line && racing && car.pilot == null; if (guideAt.gameObject.activeSelf != on) guideAt.gameObject.SetActive(on); if (!on) return; var s = car.Sim; var c = s.circuit; float v = s.forward, first = Mathf.Ceil((s.s + 9) / 5) * 5;
            for (int i = 0; i < Dashes; i++)
            {
                float a = first + i * 5, z = a + 2.6f, gap = a - s.s; float x0 = c.Line(c.Wrap(a)), x1 = c.Line(c.Wrap(z)); var p = V(c.Point(c.Wrap(a), x0)); var q = V(c.Point(c.Wrap(z), x1)); p.y = c.Height(c.Wrap(a), x0) + .035f; q.y = c.Height(c.Wrap(z), x1) + .035f; var r = Vector3.Cross(Vector3.up, (q - p).normalized) * .3f; int k = i * 4; gv[k] = p - r; gv[k + 1] = p + r; gv[k + 2] = q - r; gv[k + 3] = q + r;
                // Green: full power. Red: here the car is still too fast for what follows.
                float allow = s.Allowed(c.Wrap(a)), can = Mathf.Sqrt(Mathf.Max(0, v * v - 2 * (s.Arcade ? s.ArcadeStop(v) * .85f : s.helpers.easy > 0 ? 46 : 34) * gap)), late = Mathf.Clamp01((Mathf.Max(can, 0) - allow + 6) / 9), slow = Mathf.Clamp01((v - allow) / 14); var tone = Color.Lerp(new Color(.1f, .85f, .35f), new Color(1, .75f, .08f), slow); tone = Color.Lerp(tone, new Color(1, .12f, .06f), late); float fade = Mathf.Clamp01(gap / 14) * Mathf.Clamp01((Dashes * 5 - gap) / 60); tone.a = fade * .7f; gc[k] = gc[k + 1] = gc[k + 2] = gc[k + 3] = tone;
            }
            guide.vertices = gv; guide.colors = gc;
        }
        void OnDestroy() { if (guideMat) Destroy(guideMat); }
    }
}
