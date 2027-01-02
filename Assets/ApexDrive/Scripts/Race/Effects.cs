using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Smoke of tyres, sparks, fire from the exhausts, the light of brake lamps, spray, falling rain, rubber on the road, and the coloured line that shows where to brake.</summary>
    [DefaultExecutionOrder(70)]
    public sealed class Effects : MonoBehaviour
    {
        public GameAssets assets; public Camera cam; public F1Car car; public bool line = true, racing; public float amount = 1; ParticleSystem smoke, sparks, spray, rain, clods; /// <summary>Tyre tracks in soft ground, only in the open world.</summary>
        public Prints prints; Mesh marks, guide; Transform guideAt; Material guideMat; float spark; static readonly ParticleSystem.EmitParams none;

        const int Marks = 700; readonly Vector3[] mv = new Vector3[Marks * 4]; readonly Color32[] mc = new Color32[Marks * 4]; readonly Vector2[] mu = new Vector2[Marks * 4]; int markAt; bool marksNew; readonly Vector3[] lastL = new Vector3[4], lastR = new Vector3[4]; readonly bool[] was = new bool[4]; readonly float[] run = new float[4], lastA = new float[4];
        const int Dashes = 46; readonly Vector3[] gv = new Vector3[Dashes * 4]; readonly Color[] gc = new Color[Dashes * 4];

        // Fire and light: pieces that face the eye, all in one mesh with light of its own.
        const int Lights = 132; readonly Vector3[] lv = new Vector3[Lights * 4]; readonly Color[] lc = new Color[Lights * 4]; Mesh lights; int lit, litBefore; Vector3 eyeAt;
        sealed class Rear { public int gear; public float boost, pop, popped, lamp, wait; } readonly Dictionary<F1Car, Rear> rears = new Dictionary<F1Car, Rear>();

        public void Begin()
        {
            smoke = Make("Smoke", assets.smoke, 170, ParticleSystemRenderMode.Billboard, 0, .9f, 0, 34); sparks = Make("Sparks", assets.glow, 320, ParticleSystemRenderMode.Stretch, 1.1f, 0); spray = Make("Spray", assets.smoke, 420, ParticleSystemRenderMode.Billboard, 0, 1.6f, 40, 55); rain = Make("Rain", assets.glow, 900, ParticleSystemRenderMode.Stretch, 0, 0); clods = Make("Mud and earth", assets.smoke, 260, ParticleSystemRenderMode.Billboard, 1.5f, 0, 0, 6); var rr = rain.GetComponent<ParticleSystemRenderer>(); rr.velocityScale = .022f; rr.lengthScale = 1;
            marks = Quads("Rubber", assets.skid, mv, mu, Marks, out _); var mr = guideMat = new Material(assets.glow) { name = "Line" }; mr.renderQueue = 2990; guide = Quads("Braking line", mr, gv, new Vector2[Dashes * 4], Dashes, out guideAt); lights = Quads("Fire and lamps", assets.glow, lv, new Vector2[Lights * 4], Lights, out _);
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
        public void Try(Vector3 at) { var e = none; e.position = at; e.startLifetime = .2f; e.startSize = 1; e.startColor = Color.white; foreach (var p in new[] { smoke, sparks, spray, rain, clods }) p.Emit(e, 1); }
        public void Clear() { smoke.Clear(); sparks.Clear(); spray.Clear(); rain.Clear(); clods.Clear(); rolls.Clear(); System.Array.Clear(mc, 0, mc.Length); marksNew = true; for (int i = 0; i < 4; i++) was[i] = false; rears.Clear(); lit = 0; Shown(); }

        /// <summary>0 to 1: how much white smoke comes from under the bonnet of the own car (Race/Harm.cs).</summary>
        [System.NonSerialized] public float tired; float steam;
        void Steam(float dt)
        {
            steam += dt * (7 + 17 * tired) * amount; var t = car.transform; var v = car.Velocity; float fast = Mathf.Clamp01(car.Sim.speed / 22), gloom = 1 - .5f * WorldLight.Gloom; var m = car.Sim.spec;
            for (; steam >= 1; steam--)
            {
                // Out of the gap all round the lid. Standing it goes straight up; driving the wind lays it low over the car and takes it away sooner, so that the road stays in sight.
                var e = none; float big = Random.Range(.55f, 1.05f) * (1 + .5f * tired) * (1 - .35f * fast); e.position = t.TransformPoint(new Vector3(Random.Range(-.62f, .62f) * m.halfWidth, Mathf.Max(.62f, m.roof * .60f), m.halfLength * Random.Range(.48f, .80f))) + v * (Random.value * dt);
                e.velocity = v * Random.Range(.62f, .80f) + Vector3.up * Random.Range(.7f, 1.5f) + Random.insideUnitSphere * .3f; e.startLifetime = Random.Range(.8f, 1.5f) * (1 - .5f * fast); e.startSize = big; e.rotation = Random.value * 360; float light = Random.Range(.80f, .92f) * gloom; e.startColor = new Color(light, light, light * 1.02f, Mathf.Lerp(.16f, .34f, tired) * (1 - .45f * fast)); smoke.Emit(e, 1);
            }
        }

        static Vector3 V(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        void LateUpdate()
        {
            if (!car || car.Sim == null || !cam || smoke == null) return; float dt = Mathf.Min(.05f, Time.deltaTime); var look = cam.transform; Rain(dt, look); Guide(); if (dt <= 0) return; Push(dt, look); Rears(dt, look); if (tired > 0) Steam(dt);
            bool wild = car.Sim.circuit.open != null; if (wild && prints) prints.Follow(car.transform.position); foreach (var c in F1Car.All) { float d = (c.transform.position - look.position).sqrMagnitude; if (d < (c == car ? 1e9f : 90 * 90)) { Tyres(c, dt, c == car); if (wild) Soil(c, dt, c == car, d); } } if (wild && prints) prints.Done(); if (marksNew) { marks.vertices = mv; marks.colors32 = mc; marksNew = false; }
            // Walls and hits.
            float power = car.hit; if (power > 1.2f) Sparks(car.hitAt, car.Velocity, Mathf.Min(54, 10 + power * 4), -car.hitSide); if (car.scrape > 4) { spark += dt * Mathf.Min(190, car.scrape * 9); if (spark > 1) { int n = (int)spark; spark -= n; Sparks(car.transform.position + car.transform.right * (car.Sim.wallSide * car.Sim.spec.halfWidth) + car.transform.forward * Random.Range(-1.6f, 2.2f) + Vector3.up * .25f, car.Velocity, n, -car.Sim.wallSide); } }
            // Cars that slide along each other throw sparks where they touch, also two of the others.
            foreach (var c in F1Car.All) if (c.rub > 3 && (c == car || (c.rubAt - look.position).sqrMagnitude < 60 * 60) && Random.value < dt * 40) Sparks(c.rubAt, c.Velocity, Mathf.Min(9, 2 + c.rub * .5f), 0);
            // The plank below the floor touches the road at speed.
            var s = car.Sim; if (s.forward > 62 && Mathf.Abs(s.accelForward) < 3) { float press = Mathf.Max(s.wheels[2].spring.compression, s.wheels[3].spring.compression); if (press > (s.Arcade ? s.Sag(2) + s.spec.arcTravel * .6f : .058f) && Random.value < dt * 26) Sparks(car.transform.TransformPoint(new Vector3(Random.Range(-.3f, .3f), .04f, -1.2f)), car.Velocity * .82f, 5, 0); }
        }

        // The boost: fire from the exhaust, and streaks of air that rush past.
        void Push(float dt, Transform eye)
        {
            var s = car.Sim; if (!racing || !s.Arcade) return; var v = car.Velocity; float hot = s.boosting ? 1 : 0; fire += dt * 70 * hot * amount; var back = -car.transform.forward;
            while (fire > 1) { fire--; var e = none; var tail = car.transform.TransformPoint(Tail.Pipe(car.model, Random.value < .5f ? 0 : 1)); e.position = tail + Random.insideUnitSphere * .05f + v * (Random.value * dt); e.velocity = v + back * Random.Range(5f, 13f) + Random.insideUnitSphere * .7f; e.startLifetime = Random.Range(.05f, .13f); e.startSize = Random.Range(.08f, .18f); e.startColor = Color.Lerp(new Color(.25f, .5f, 1, .9f), new Color(.7f, .55f, 1, .9f), Random.value); sparks.Emit(e, 1); }
            float rush = Mathf.Max(hot, Mathf.Clamp01((s.speed * 3.6f - 130) / 110) * .7f); streak += dt * 84 * rush * amount; while (streak > 1) { streak--; float a = Random.value * Mathf.PI * 2, far = Random.Range(3.1f, 6.8f); var e = none; e.position = eye.position + eye.forward * Random.Range(12f, 34f) + eye.right * (Mathf.Cos(a) * far * 1.5f) + eye.up * (Mathf.Abs(Mathf.Sin(a)) * far + .2f); e.velocity = v * .25f; e.startLifetime = .3f; e.startSize = .024f; e.startColor = new Color(.9f, .95f, 1, .15f + .15f * hot); rain.Emit(e, 1); }
        }
        float fire, streak;

        /// <summary>One soft light. way, len: it is drawn out along this way, as a flame is; seen from its end it stays round.</summary>
        void Light(Vector3 at, Vector3 way, float len, float wide, Color c)
        {
            if (lit >= Lights) return; var mid = at + way * (len * .5f); var d = (mid - eyeAt).normalized; var seen = way - d * Vector3.Dot(way, d); float l = seen.magnitude; var up = l > .01f ? seen / l : Vector3.Cross(d, Vector3.right).normalized; var right = Vector3.Cross(d, up) * (wide * .5f); up *= Mathf.Max(l * len, wide) * .5f; Piece(mid - right - up, mid + right - up, mid - right + up, mid + right + up, c);
        }
        void Piece(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tone) { if (lit >= Lights) return; int k = lit++ * 4; lv[k] = a; lv[k + 1] = b; lv[k + 2] = c; lv[k + 3] = d; lc[k] = lc[k + 1] = lc[k + 2] = lc[k + 3] = tone; }
        static Color Tone(float r, float g, float b, float much) => new Color(r * much, g * much, b * much, 1);
        void Shown() { if (!lights || lit == 0 && litBefore == 0) return; for (int i = lit * 4; i < litBefore * 4; i++) lv[i] = Vector3.zero; litBefore = lit; lights.vertices = lv; lights.colors = lc; }

        // Behind every car that is near: two flames with BOOST, a pop of orange fire when a gear goes in, and brake lamps that shine, also on the road.
        void Rears(float dt, Transform eye)
        {
            lit = 0; eyeAt = eye.position; bool aboard = false; if (Game.I && Game.I.rig) aboard = Game.I.rig.view > View.Far && !Game.I.rig.show && !Game.I.rig.Round; One(car, dt, 0, aboard); foreach (var c in F1Car.All) if (c != car && c.Sim != null) { float d = (c.transform.position - eyeAt).sqrMagnitude; if (d < 85 * 85) One(c, dt, d, false); } Shown();
        }
        void One(F1Car c, float dt, float d, bool aboard)
        {
            if (!rears.TryGetValue(c, out var r)) rears[c] = r = new Rear { gear = c.Sim.drive.gear }; var s = c.Sim; var t = c.transform; bool burns = s.spec.motor != Motor.Electric; int gear = s.drive.gear; r.wait -= dt;
            if (gear != r.gear) { if (burns && s.forward > 9 && r.wait <= 0 && (gear > r.gear && s.throttle > .45f || gear < r.gear && s.brake > .2f && Random.value < .5f)) { r.pop = 1; r.popped = Random.value; r.wait = .16f; if (c == car && !aboard) for (int i = 0; i < 4; i++) Ember(c, i & 1); } r.gear = gear; }
            r.pop = Mathf.Max(0, r.pop - dt / .17f); r.boost = Mathf.MoveTowards(r.boost, s.boosting && s.Arcade ? 1 : 0, dt * (s.boosting ? 9 : 5)); r.lamp = Mathf.Lerp(r.lamp, s.brake > .06f || s.pulling || !c.go && racing ? 1 : 0, 1 - Mathf.Exp(-(s.brake > .06f || s.pulling ? 30 : 16) * dt)); if (aboard) return;
            var hull = c.Look && c.Look.hull ? c.Look.hull.localPosition.y : 0; var back = -t.forward; var up = t.up;
            if (r.boost > .02f || r.pop > .02f) for (int i = 0; i < 2; i++)
            {
                var at = t.TransformPoint(Tail.Pipe(c.model, i) + Vector3.up * hull);
                if (r.boost > .02f) { float f = r.boost * (.86f + .28f * Mathf.PerlinNoise(Time.time * 34, i * 7.3f + c.number)); Light(at, back, .95f * f, .30f, Tone(.05f, .22f, 1, 1.5f * f)); Light(at, back, .62f * f, .19f, Tone(.16f, .55f, 1, 2.2f * f)); Light(at, back, .30f * f, .12f, Tone(.85f, .95f, 1, 2.8f * f)); if (d < 900) Light(at + back * .15f, back, .1f, 1.15f, Tone(.05f, .2f, 1, .20f * f)); }
                if (r.pop > .02f) { float f = r.pop * r.pop * (i == 0 ? 1 - r.popped * .5f : .5f + r.popped * .5f), out_ = 1 - r.pop; Light(at + back * (.05f + out_ * .22f), back, .42f + .3f * out_, .20f + .16f * out_, Tone(1, .34f, .05f, 2.6f * f)); Light(at, back, .24f, .13f, Tone(1, .8f, .45f, 2.6f * f)); if (d < 900) Light(at + back * .2f, back, .1f, 1.0f, Tone(1, .32f, .05f, .22f * f)); }
            }
            // At night: neon under the player's own car, and rear lamps that always glow a little.
            float night = Mathf.Clamp01((WorldLight.Gloom - .3f) / .5f); if (c == car && night > .01f) Under(s, t, Neons[(c.model + 4) % Neons.Length], night * .26f);
            float shine = Mathf.Max(r.lamp, night * .34f); if (shine > .03f)
            {
                int n = Tail.Lamps(c.model); float far = Mathf.Clamp01(1 - d / (85 * 85)), much = shine * far; for (int i = 0; i < n; i++) { var at = t.TransformPoint(Tail.Lamp(c.model, i) + Vector3.up * hull) + back * .05f; Light(at, back, .02f, .66f, Tone(1, .035f, .02f, .34f * much)); Light(at, back, .02f, .24f, Tone(1, .16f, .10f, .62f * much)); }
                // Red light on the road behind the car, stronger where it is wet or dark.
                if (d < 45 * 45) { s.circuit.Ground(s.s, s.x, out float y, out var u); var g = F1Car.V(u); var p = t.position; p.y = y + .03f; var ahead = Vector3.ProjectOnPlane(t.forward, g).normalized; var right = Vector3.Cross(g, ahead) * 1.75f; var a = p + ahead * (s.spec.tailZ + .5f); var z = p + ahead * (s.spec.tailZ - 3.0f); Piece(z - right, z + right, a - right, a + right, Tone(1, .03f, .015f, (s.wet > .5f ? .34f : .17f) * much)); }
            }
        }
        static readonly Vector3[] Neons = { new Vector3(.05f, .65f, 1), new Vector3(1, .08f, .5f), new Vector3(.35f, .12f, 1), new Vector3(.08f, 1, .42f), new Vector3(1, .42f, .06f) };
        void Under(CarSim s, Transform t, Vector3 hue, float much)
        {
            s.circuit.Ground(s.s, s.x, out float y, out var u); var g = F1Car.V(u); var p = t.position; if (p.y - y > .6f) return; p.y = y + .025f; var ahead = Vector3.ProjectOnPlane(t.forward, g).normalized; var right = Vector3.Cross(g, ahead) * (s.spec.halfWidth + .85f); var a = ahead * (s.spec.noseZ + .55f); var z = ahead * (s.spec.tailZ - .75f); Piece(p + z - right, p + z + right, p + a - right, p + a + right, Tone(hue.x, hue.y, hue.z, much));
        }
        void Ember(F1Car c, int pipe) { var e = none; e.position = c.transform.TransformPoint(Tail.Pipe(c.model, pipe)); e.velocity = c.Velocity * .93f - c.transform.forward * Random.Range(2f, 6f) + Random.insideUnitSphere * 1.4f + Vector3.up * .6f; e.startLifetime = Random.Range(.12f, .3f); e.startSize = Random.Range(.02f, .04f); e.startColor = new Color(1, .6f, .2f); sparks.Emit(e, 1); }

        void Sparks(Vector3 at, Vector3 v, float n, int side)
        {
            var e = none; var right = car.transform.right; for (int i = 0; i < n * amount; i++) { e.position = at + Random.insideUnitSphere * .08f; e.velocity = v * Random.Range(.45f, .92f) + right * (side * Random.Range(.5f, 5f)) + Vector3.up * Random.Range(.4f, 4.6f) + Random.insideUnitSphere * 1.6f; e.startLifetime = Random.Range(.2f, .7f); e.startSize = Random.Range(.028f, .06f); e.startColor = Color.Lerp(new Color(1, .62f, .2f), new Color(1, .93f, .68f), Random.value); sparks.Emit(e, 1); }
        }

        void Tyres(F1Car c, float dt, bool mine)
        {
            var s = c.Sim; var t = c.transform; float v = s.speed, smokes = s.Drifts ? Mathf.Clamp01((Mathf.Abs(s.slide) * Mathf.Rad2Deg - 12) / 16) * Mathf.Max(s.Whirls ? 1 : 0, Mathf.Clamp01((v * 3.6f - 60) / 15)) : 0; bool burns = s.Whirls && s.throttle > .3f && !s.pulling, wet = s.wet > .5f; var up = Vector3.up;
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref s.wheels[i]; float slip = Mathf.Max((Mathf.Abs(w.slipAngle) - .13f) * 5, (Mathf.Abs(w.slipRatio) - .17f) * 3.2f); slip = w.grounded && v > 4 ? Mathf.Clamp01(slip) : 0; var at = t.TransformPoint(new Vector3(w.mount.X, 0, w.mount.Z)); s.circuit.Ground(w.s, w.x, out float y, out _); at.y = y + .014f; var right = t.right * (i < 2 ? .17f : .2f);
                if (mine)
                {
                    float a = wet || w.surface == Surface.Grass || w.surface == Surface.Gravel ? 0 : Mathf.Min(.92f, slip * 1.15f); run[i] += v * dt; if (a > .04f || was[i] && a > .02f) { var l = at - right; var r = at + right; if (was[i] && (l - lastL[i]).sqrMagnitude < 25) { if (run[i] > .35f) { int k = markAt * 4; mv[k] = lastL[i]; mv[k + 1] = lastR[i]; mv[k + 2] = l; mv[k + 3] = r; mc[k] = mc[k + 1] = new Color32(0, 0, 0, (byte)(lastA[i] * 255)); mc[k + 2] = mc[k + 3] = new Color32(0, 0, 0, (byte)(a * 255)); markAt = (markAt + 1) % Marks; marksNew = true; lastL[i] = l; lastR[i] = r; lastA[i] = a; run[i] = 0; } } else { lastL[i] = l; lastR[i] = r; lastA[i] = a; run[i] = 0; } was[i] = true; } else was[i] = false;
                }
                if (s.circuit.open != null && w.surface != Surface.Road && w.surface != Surface.Kerb) continue;   // the open world: see Soil
                // Wheels beside the road throw up dust, bits of grass or, in the rain, mud.
                bool sand = w.surface == Surface.Gravel; if (w.grounded && (sand || w.surface == Surface.Grass)) { if (v > 5 && Random.value < dt * Mathf.Min(sand ? 34 : 15, v * (sand ? 1.3f : .5f)) * amount) { var e = none; e.position = at + up * .15f + Random.insideUnitSphere * .2f; e.velocity = c.Velocity * Random.Range(.25f, .5f) + up * Random.Range(.6f, sand ? 3.2f : 1.8f) + Random.insideUnitSphere * .9f; e.startLifetime = Random.Range(.5f, sand ? 1.3f : .8f); e.startSize = Random.Range(.8f, sand ? 2.4f : 1.4f) * (.6f + v / 80); e.rotation = Random.value * 360; float lit = wet ? .55f : 1; e.startColor = sand ? new Color(.76f * lit, .66f * lit, .48f * lit, .34f) : new Color(.42f * lit, .44f * lit, .26f * lit, .24f); smoke.Emit(e, 1); } continue; }
                // Smoke only in a real slide: more than 12 degrees across the way, and faster than 60 km/h or thrown round with the hand brake. Thin veils from the rear tyres that stay low behind the car, and clouds where the rear wheels spin on the spot.
                if (i > 1 && smokes > 0 && !wet && w.grounded) { float much = 20 + (burns ? 34 : 16) * smokes; for (float n = dt * much * amount + Random.value; n >= 1; n--) { var e = none; float big = Random.Range(.65f, 1.25f) * (burns ? 1.35f : 1); e.position = at + up * (.06f + .2f * big) + Random.insideUnitSphere * .08f - c.Velocity * (Random.value * dt); e.velocity = c.Velocity * Random.Range(.3f, .5f) + up * (big * Random.Range(.35f, .7f)) + Vector3.ProjectOnPlane(Random.insideUnitSphere, up) * .5f; e.startLifetime = Random.Range(.45f, .95f); e.startSize = big; // A cloud rises as it grows, or the road cuts it off in a straight line.
                    e.rotation = Random.value * 360; e.startColor = new Color(.80f, .82f, .86f, Mathf.Lerp(.07f, burns ? .24f : .17f, smokes)); smoke.Emit(e, 1); } }
                if (wet && w.grounded && v > 14 && i > 1 && Random.value < dt * Mathf.Min(44, v * .8f) * amount * (mine ? 1 : .6f)) { var e = none; e.position = at + up * .2f - t.forward * .4f + Random.insideUnitSphere * .2f; e.velocity = c.Velocity * Random.Range(.35f, .6f) + up * Random.Range(1.2f, 3.4f) + t.right * Random.Range(-1f, 1f); e.startLifetime = Random.Range(.5f, 1.15f); e.startSize = Random.Range(1.2f, 3f) * (.6f + v / 90); e.rotation = Random.value * 360; e.startColor = new Color(.82f, .87f, .92f, .13f); spray.Emit(e, 1); }
            }
        }

        // --- Soft ground of the open world: tracks, dust, clods, water ----------------------------------------------------
        sealed class Rolls { public readonly Vector3[] last = new Vector3[4]; public readonly bool[] on = new bool[4]; public readonly float[] power = new float[4], along = new float[4], mud = new float[4]; } readonly Dictionary<F1Car, Rolls> rolls = new Dictionary<F1Car, Rolls>();
        // How deep a tyre goes in, and what it throws up: colour, how much, how thick.
        static float Sinks(Surface s) => s == Surface.Mud ? 1 : s == Surface.Sand ? .8f : s == Surface.Dirt ? .62f : s == Surface.Grass ? .42f : s == Surface.Gravel ? .3f : 0;
        void Soil(F1Car c, float dt, bool mine, float far)
        {
            if (!rolls.TryGetValue(c, out var r)) rolls[c] = r = new Rolls(); var s = c.Sim; var t = c.transform; var map = s.circuit.open; float v = s.speed, wide = (s.spec.rough > 0 ? .19f : .16f) * 1.75f; bool wet = s.wet > .5f; var up = Vector3.up; float gloom = 1 - .55f * WorldLight.Gloom;
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref s.wheels[i]; var at = t.TransformPoint(new Vector3(w.mount.X, .02f, w.mount.Z)); if (!w.grounded) { r.on[i] = false; continue; } float sinks = Sinks(w.surface), spin = mine ? Mathf.Clamp01(Mathf.Abs(w.slipRatio) * 1.4f - .1f) : 0, side = Mathf.Clamp01(Mathf.Abs(w.slipAngle) * 1.6f - .1f), wade = s.wade[i];
                // The way of the wheel, drawn every quarter of a metre. Mud sticks to the tyre and marks the road for a while.
                if (w.surface == Surface.Mud) r.mud[i] = Mathf.Min(1, r.mud[i] + v * dt * .25f); else if (w.surface == Surface.Road && v > .5f) r.mud[i] = Mathf.Max(0, r.mud[i] - v * dt / 45);
                if (prints && far < 60 * 60) { float power = sinks * (.62f + .38f * Mathf.Max(spin, side)) * (wade > .25f ? 0 : 1); if (!r.on[i] || (at - r.last[i]).sqrMagnitude > 9) { r.on[i] = true; r.last[i] = at; r.power[i] = power; } else if ((at - r.last[i]).sqrMagnitude > .0625f) { float l = (at - r.last[i]).magnitude; if (power > .02f || r.power[i] > .02f) prints.Roll(r.last[i], at, wide, r.along[i], r.power[i], power); r.along[i] = (r.along[i] + l) % 64; r.last[i] = at; r.power[i] = power; } }
                if (w.surface == Surface.Road && r.mud[i] > .06f && mine) Smear(i, at, t.right * .17f, r.mud[i] * .5f); else if (mine) smeared[i] = false;
                float push = Mathf.Max(v * .9f, spin * 16); if (wade > .04f && v > 1.5f)
                {
                    // A bow wave beside each wheel in the river.
                    for (float n = dt * Mathf.Min(60, v * 7) * Mathf.Clamp01(wade * 4) * amount * (mine ? 1 : .5f) + Random.value; n >= 1; n--) { var e = none; float big = Random.Range(.5f, 1.5f) * (.55f + v / 22); e.position = new Vector3(at.x, at.y + wade, at.z) + Random.insideUnitSphere * .22f; e.velocity = c.Velocity * Random.Range(.2f, .5f) + t.right * ((i & 1) == 0 ? -1 : 1) * Random.Range(.6f, 2.2f + v * .12f) + up * Random.Range(.8f, 2.2f + v * .10f); e.startLifetime = Random.Range(.35f, .85f); e.startSize = big; e.rotation = Random.value * 360; e.startColor = new Color(.80f * gloom, .88f * gloom, .93f * gloom, .24f); spray.Emit(e, 1); } continue;
                }
                if (sinks <= 0 || push < 2.5f) continue; bool mud = w.surface == Surface.Mud || wet && w.surface != Surface.Sand && w.surface != Surface.Gravel; if (mud)
                {
                    for (float n = dt * Mathf.Min(46, push * 2.4f + spin * 26) * amount * (mine ? 1 : .4f) + Random.value; n >= 1; n--) { var e = none; float dark = Random.Range(.7f, 1.1f) * gloom; e.position = at + up * .12f - t.forward * .25f + Random.insideUnitSphere * .14f; e.velocity = c.Velocity * Random.Range(.35f, .8f) + up * Random.Range(1.2f, 2.6f + push * .16f) - t.forward * (spin * Random.Range(1f, 7f)) + t.right * (((i & 1) == 0 ? -1 : 1) * Random.Range(-.3f, 1.6f + push * .05f)); e.startLifetime = Random.Range(.45f, .95f); e.startSize = Random.Range(.05f, .19f) * (1 + push * .012f); e.rotation = Random.value * 360; e.startColor = new Color(.155f * dark, .108f * dark, .068f * dark, .96f); clods.Emit(e, 1); }
                    if (Random.value < dt * Mathf.Min(9, push * .5f) * amount) { var e = none; e.position = at + up * .2f; e.velocity = c.Velocity * .4f + up * Random.Range(.5f, 1.6f); e.startLifetime = Random.Range(.3f, .6f); e.startSize = Random.Range(.7f, 1.4f); e.rotation = Random.value * 360; e.startColor = new Color(.30f * gloom, .23f * gloom, .16f * gloom, .26f); smoke.Emit(e, 1); } continue;
                }
                bool grass = w.surface == Surface.Grass, sand = w.surface == Surface.Sand; if (i > 1 || side > .2f || spin > .2f) for (float n = dt * Mathf.Min(grass ? 9 : 26, push * (grass ? .4f : 1.1f) + (side + spin) * 14) * amount * (mine ? 1 : .55f) + Random.value; n >= 1; n--)
                {
                    var e = none; float big = Random.Range(.7f, grass ? 1.2f : 2.1f) * (.55f + push / 45); e.position = at + up * (.1f + .2f * big) + Random.insideUnitSphere * .2f - c.Velocity * (Random.value * dt); e.velocity = c.Velocity * Random.Range(.18f, .42f) + up * (big * Random.Range(.25f, .8f)) + Random.insideUnitSphere * .7f - t.forward * (spin * Random.Range(0f, 3f)); e.startLifetime = Random.Range(.6f, grass ? .9f : 1.7f); e.startSize = big; e.rotation = Random.value * 360;
                    var tone = grass ? new Color(.46f, .44f, .30f, .13f) : sand ? new Color(.80f, .69f, .50f, .30f) : w.surface == Surface.Gravel ? new Color(.62f, .58f, .52f, .26f) : new Color(.60f, .46f, .31f, .28f); tone.r *= gloom; tone.g *= gloom; tone.b *= gloom; e.startColor = tone; smoke.Emit(e, 1);
                }
                // Small stones and earth fly where a wheel spins or slides.
                if (!grass && (spin > .25f || side > .35f) && Random.value < dt * 26 * amount) { var e = none; e.position = at + up * .08f; e.velocity = c.Velocity * Random.Range(.3f, .7f) + up * Random.Range(1f, 4f) - t.forward * (spin * 5) + Random.insideUnitSphere * 1.6f; e.startLifetime = Random.Range(.4f, .8f); e.startSize = Random.Range(.04f, .09f); e.startColor = new Color(.34f * gloom, .27f * gloom, .19f * gloom, 1); clods.Emit(e, 1); }
            }
        }
        // Muddy tyres on the road: the marks of the rubber, in brown.
        readonly Vector3[] smearL = new Vector3[4], smearR = new Vector3[4]; readonly bool[] smeared = new bool[4]; readonly float[] smearA = new float[4];
        void Smear(int i, Vector3 at, Vector3 right, float a) { at.y = car.Sim.circuit.open.Height(at.x, at.z, at.y + .6f) + .014f; var l = at - right; var r = at + right; if (smeared[i] && (l - smearL[i]).sqrMagnitude < .16f) return; if (smeared[i] && (l - smearL[i]).sqrMagnitude < 25) { int k = markAt * 4; mv[k] = smearL[i]; mv[k + 1] = smearR[i]; mv[k + 2] = l; mv[k + 3] = r; mc[k] = mc[k + 1] = new Color32(58, 40, 24, (byte)(smearA[i] * 255)); mc[k + 2] = mc[k + 3] = new Color32(58, 40, 24, (byte)(a * 255)); markAt = (markAt + 1) % Marks; marksNew = true; } smeared[i] = true; smearL[i] = l; smearR[i] = r; smearA[i] = a; }
        /// <summary>Another car stands there now: a short puff hides the change.</summary>
        public void Swapped(Vector3 at) { for (int i = 0; i < 16; i++) { var e = none; float a = i / 16f * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); e.position = at + d * Random.Range(.9f, 2.1f) + Vector3.up * Random.Range(.2f, 1.1f); e.velocity = d * Random.Range(.8f, 2.4f) + Vector3.up * Random.Range(.2f, .9f); e.startLifetime = Random.Range(.35f, .7f); e.startSize = Random.Range(1.1f, 2.1f); e.rotation = Random.value * 360; e.startColor = new Color(.82f, .85f, .9f, .26f); smoke.Emit(e, 1); } }

        void Rain(float dt, Transform eye)
        {
            if (car.Sim.wet < .5f || (car.Sim.circuit.open != null ? car.Sim.circuit.open.Inside(eye.position.x, eye.position.z, eye.position.y) > .5f : car.Sim.circuit.InTunnel(car.Sim.s))) return; var v = car.Velocity; float n = dt * 780 * amount; int k = (int)n + (Random.value < n % 1 ? 1 : 0); for (int i = 0; i < k; i++) { var e = none; var p = eye.position + eye.forward * Random.Range(2f, 22f) + eye.right * Random.Range(-11f, 11f) + Vector3.up * Random.Range(1f, 9f); e.position = p + v * .1f; e.velocity = new Vector3(1.2f, -15, .5f) + v * .02f; e.startLifetime = .55f; e.startSize = .014f; e.startColor = new Color(.62f, .7f, .8f, .33f); rain.Emit(e, 1); }
        }

        void Guide()
        {
            bool on = line && racing && car.pilot == null && !(Game.I && (Game.I.OnRoad || Game.I.OnOpen)); if (guideAt.gameObject.activeSelf != on) guideAt.gameObject.SetActive(on); if (!on) return; var s = car.Sim; var c = s.circuit; float v = s.forward, first = Mathf.Ceil((s.s + 9) / 5) * 5;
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
