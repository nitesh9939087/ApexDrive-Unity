using UnityEngine;

namespace ApexDrive
{
    /// <summary>What one sees of a car.</summary>
    public abstract class CarLook : MonoBehaviour
    {
        protected F1Car car; public Transform hull { get; protected set; }
        public abstract void Build(GameAssets a, F1Car car, int skin);
        // What only the player's car can do. Eye, Roof, Nose: places of the cameras on the car.
        public virtual void Paint(int s) { } public virtual void Close(bool on) { } public virtual void Inside(bool on) { } [System.NonSerialized] public float hall;
        public virtual Vector3 Eye => new Vector3(0, .765f, .06f); public virtual Vector3 Roof => new Vector3(0, 1.17f, -.34f); public virtual Vector3 Nose => new Vector3(0, .56f, 1.95f);

        internal static Transform Part(Transform to, string name, Mesh m, Material mat, UnityEngine.Rendering.ShadowCastingMode shadow)
        {
            var o = new GameObject(name); o.transform.SetParent(to, false); if (m) { o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; } return o.transform;
        }

        static Mesh quad;
        /// <summary>The soft shade right below a car, where the sky does not reach.</summary>
        internal static Transform Shade(Transform to, Material m, float wide, float len, float solid)
        {
            if (!quad) { quad = new Mesh { name = "Shade" }; quad.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f) }; quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) }; quad.colors = new[] { new Color(0, 0, 0, solid), new Color(0, 0, 0, solid), new Color(0, 0, 0, solid), new Color(0, 0, 0, solid) }; quad.triangles = new[] { 0, 2, 3, 0, 3, 1 }; }
            var t = Part(to, "Shade", quad, m, UnityEngine.Rendering.ShadowCastingMode.Off); t.localScale = new Vector3(wide, 1, len); return t;
        }
    }

    /// <summary>
    /// The cars of the others drive on hard springs or come over the net. This is how their body leans and nods all the same, read from how they move: every car carries its weight.
    /// </summary>
    public struct Sway
    {
        public static readonly int Id = Shader.PropertyToID("_Body"); float lean, leanV, nod, nodV, speed, pull; bool known;
        /// <summary>Lean and nod in radians, and how much the body is lifted, metres: for ApexLean in the shaders.</summary>
        public Vector4 Step(CarSim s, float dt, int car = 0)
        {
            if (dt > 0)
            {
                dt = Mathf.Min(dt, .03f); if (!known || Mathf.Abs(s.forward - speed) > 6) { known = true; speed = s.forward; } pull += ((s.forward - speed) / dt - pull) * (1 - Mathf.Exp(-9 * dt)); speed = s.forward;
                var c = s.spec; float side = Mathf.Clamp(s.yawRate * s.forward / s.ArcadeGrip(s.forward), -1.1f, 1.1f), goal = pull < 0 ? Mathf.Min(1, -pull / s.ArcadeStop(s.forward)) * c.arcNod : -Mathf.Min(1, pull / c.arcStart) * c.arcRise, w = 2 * Mathf.PI * c.arcFloat * 1.3f;
                leanV += ((side * c.arcRoll - lean) * w * w - leanV * w * .9f) * dt; lean += leanV * dt; nodV += ((goal - nod) * w * w - nodV * w * .9f) * dt; nod += nodV * dt;
            }
            // On hard springs the air presses the body down by about a centimetre.
            float l = lean * Mathf.Deg2Rad, n = nod * Mathf.Deg2Rad; return new Vector4(l, n, Low.Lift(car, .01f, l, n), 0);
        }
    }

    /// <summary>The player's car: body with moving flap, helmet and steering wheel, four wheels on springs.</summary>
    public sealed class PlayerLook : CarLook
    {
        static readonly Vector3[] Pivots = { Vector3.zero, new Vector3(0, 1.048f, -2.366f), new Vector3(-.7769f, .3123f, 1.4162f), new Vector3(.7769f, .3123f, 1.4162f), new Vector3(0, .625f, -.075f), new Vector3(0, .595f, .43f) };
        readonly Matrix4x4[] bones = new Matrix4x4[6]; readonly Transform[] hubs = new Transform[4], wheels = new Transform[4]; readonly float[] turned = new float[4], sag = new float[4];
        MeshFilter[] shapes; MeshRenderer[] coats; GameAssets a; Transform shade; bool close, wantClose; float flap, heat, clock, look, tilt; public float hall; MaterialPropertyBlock block; Texture2D skin; Color band = Color.white; GameObject bodyPart, glassPart;
        static readonly Color[] Bands = { new Color(1, .8f, .05f), new Color(.9f, .03f, .03f), new Color(.9f, .03f, .03f), new Color(1, .8f, .05f), new Color(.95f, .95f, .95f) };

        public override void Build(GameAssets assets, F1Car c, int s)
        {
            a = assets; car = c; block = new MaterialPropertyBlock(); hull = new GameObject("Hull").transform; hull.SetParent(transform, false); var on = UnityEngine.Rendering.ShadowCastingMode.On; var off = UnityEngine.Rendering.ShadowCastingMode.Off;
            var body = Part(hull, "Body", a.body, a.carBody, off); bodyPart = body.gameObject; glassPart = Part(hull, "Glass", a.glass, a.carGlass, off).gameObject; Part(hull, "Shadow", a.shadow, a.carBody, UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
            for (int i = 0; i < 4; i++) { hubs[i] = new GameObject("Hub " + i).transform; hubs[i].SetParent(transform, false); wheels[i] = Part(hubs[i], "Wheel", i < 2 ? a.wheelFront : a.wheelRear, a.carWheel, on); }
            shapes = new[] { body.GetComponent<MeshFilter>(), wheels[0].GetComponent<MeshFilter>(), wheels[1].GetComponent<MeshFilter>(), wheels[2].GetComponent<MeshFilter>(), wheels[3].GetComponent<MeshFilter>() }; coats = new MeshRenderer[5]; for (int i = 0; i < 5; i++) coats[i] = shapes[i].GetComponent<MeshRenderer>();
            shade = Shade(transform, a.shade, 2.3f, 5.6f, .78f); Paint(s);
        }

        static readonly int Skin = Shader.PropertyToID("_Skin"), Band = Shader.PropertyToID("_Band");
        public override void Paint(int s) { s = Mathf.Clamp(s, 0, a.skins.Length - 1); skin = a.skins[s]; band = Bands[s % Bands.Length]; foreach (var m in new[] { a.carBody, a.carWheel, a.carBodyClose, a.carWheelClose }) { m.SetPass(0); m.SetTexture(Skin, skin); m.SetColor(Band, band); } }

        /// <summary>The finest shape and fibres of the carbon, for the garage and for cameras on the car.</summary>
        public override void Close(bool on) { wantClose = on; }

        void LateUpdate()
        {
            if (car == null || car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime; clock += dt; float v = car.KmH;
            if (close != wantClose) { close = wantClose; shapes[0].sharedMesh = close ? a.fineBody : a.body; for (int i = 0; i < 4; i++) shapes[i + 1].sharedMesh = i < 2 ? close ? a.fineWheelFront : a.wheelFront : close ? a.fineWheelRear : a.wheelRear; coats[0].sharedMaterial = close ? a.carBodyClose : a.carBody; for (int i = 1; i < 5; i++) coats[i].sharedMaterial = close ? a.carWheelClose : a.carWheel; }
            // Wheels go up and down with the ground, steer and turn. Racing wheels lean inwards at the top.
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref sim.wheels[i]; bool f = i < 2, r = (i & 1) == 1; sag[i] = Mathf.Lerp(sag[i], sim.Up(i) + (sim.Arcade ? 0 : .017f), 1 - Mathf.Exp(-dt * 40)); turned[i] = Mathf.Repeat(turned[i] + w.tyre.omega * Mathf.Rad2Deg * dt, 360);
                hubs[i].localPosition = new Vector3(w.mount.X, w.radius - .012f + Mathf.Clamp(sag[i], -.07f, .1f), w.mount.Z); hubs[i].localRotation = Quaternion.Euler(0, f ? sim.steerAngle * Mathf.Rad2Deg : 0, (f ? 3.5f : 1.7f) * (r ? 1 : -1)); wheels[i].localRotation = Quaternion.Euler(turned[i], 0, 0) * Quaternion.Euler(0, r ? 180 : 0, 0);
            }
            // The whole car leans and nods on its springs (CarSim), and nothing of it may dip into the road.
            hull.localPosition = new Vector3(0, Low.Lift(0, sim.spec, sag), 0);
            float turn = sim.steerAngle * Mathf.Rad2Deg; flap = Mathf.MoveTowards(flap, sim.flapOpen ? 1 : 0, dt * (sim.flapOpen ? 6 : 9)); look = Mathf.Lerp(look, sim.steerAngle * 1.3f * Mathf.Rad2Deg, 1 - Mathf.Exp(-7 * dt)); tilt = Mathf.Lerp(tilt, Mathf.Clamp(-sim.accelSide * 2.2f, -9, 9), 1 - Mathf.Exp(-7 * dt)); float fast = Mathf.Clamp01((v - 190) / 150);
            bones[0] = Matrix4x4.identity; Bone(1, Quaternion.Euler(-41 * flap, 0, 0)); Bone(2, Quaternion.Euler(0, turn, 0)); Bone(3, Quaternion.Euler(0, turn, 0)); Bone(4, Quaternion.Euler(-Mathf.Clamp(sim.accelForward * 1.3f, -6, 4) + Mathf.Sin(clock * 83) * .25f * fast, look, tilt)); Bone(5, Quaternion.Euler(0, 0, -turn * 5.2f)); if (inside) bones[4] = Matrix4x4.Scale(Vector3.zero); WorldLight.CarBones(bones); if (inside && screen) screen.Show(car, bones[5]);
            bool hard = sim.brake > .3f && v > 90; heat = Mathf.Lerp(heat, hard ? 1 : 0, 1 - Mathf.Exp(-(hard ? 2.6f : .75f) * dt)); bool rain = sim.wet > .5f;
            // One lamp for all: it shines while the car brakes and blinks in the rain.
            float lamp = sim.brake > .06f || !car.go && Game.I && Game.I.stage != Stage.Menu ? 2.2f : rain ? Mathf.Repeat(clock * 3.6f, 1) < .55f ? 1.3f : .06f : 0; WorldLight.CarLamps(lamp, heat < .02f ? 0 : heat, Mathf.Clamp01((v - 45) / 70), hall); Ground(sim, shade, transform);
        }
        void Bone(int i, Quaternion q) => bones[i] = Matrix4x4.Translate(Pivots[i]) * Matrix4x4.Rotate(q) * Matrix4x4.Translate(-Pivots[i]);

        public static void Ground(CarSim sim, Transform shade, Transform car)
        {
            sim.circuit.Ground(sim.s, sim.x, out float y, out var n); var p = car.position; var up = F1Car.V(n); shade.SetPositionAndRotation(new Vector3(p.x, y + .012f, p.z), Quaternion.LookRotation(Vector3.ProjectOnPlane(car.forward, up).normalized, up));
        }

        /// <summary>The driver sees his own hands, not his own helmet.</summary>
        public override void Inside(bool on) { inside = on; if (glassPart) glassPart.SetActive(!on); if (on && !screen) screen = WheelScreen.Make(hull, new Vector3(0, .629f, .4085f)); if (screen) screen.gameObject.SetActive(on); }
        bool inside; WheelScreen screen; public Matrix4x4 WheelBone => bones[5];
    }

    /// <summary>The display on the steering wheel: gear, speed, shift lights, battery.</summary>
    public sealed class WheelScreen : MonoBehaviour
    {
        Vector3 at; UnityEngine.UI.Text gear, speed; readonly Shape[] lamps = new Shape[15]; Shape charge; int shownGear = -1, shownSpeed = -1, shownLit = -1;
        /// <summary>at: its place, in the space of the matrix that Show gets.</summary>
        public static WheelScreen Make(Transform car, Vector3 at)
        {
            var o = new GameObject("Wheel screen", typeof(Canvas)); var s = o.AddComponent<WheelScreen>(); s.at = at; o.transform.SetParent(car, false); var c = o.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace; var r = (RectTransform)o.transform; r.sizeDelta = new Vector2(460, 280); r.localScale = Vector3.one * .0002f; var m = new Vector2(.5f, .5f);
            Ui.Panel(Ui.Fill(r, "Back"), new Color(.012f, .015f, .02f), 12); for (int i = 0; i < 15; i++) s.lamps[i] = Ui.Panel(Ui.Box(r, "Lamp", m, m, (i - 7) * 28.5f, 112, 21, 26), Ui.Line, 5); s.gear = Ui.Label(r, "N", 190, Ui.Text, m, 70, -4, 140, 200, TextAnchor.MiddleCenter, Ui.Face.Bold); s.speed = Ui.Label(r, "0", 92, Ui.Text, m, -40, 20, 200, 100, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); Ui.Panel(Ui.Box(r, "Energy back", m, m, 0, -118, 424, 20), Ui.Line, 5); s.charge = Ui.Panel(Ui.Box(r, "Energy", m, new Vector2(0, .5f), -212, -118, 424, 20), Ui.Accent, 5); return s;
        }
        public void Show(F1Car car, Matrix4x4 bone)
        {
            transform.localPosition = bone.MultiplyPoint3x4(at); transform.localRotation = bone.rotation; var s = car.Sim; int g = s.drive.gear, v = Mathf.RoundToInt(car.Shown), lit = Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(8400, 12700, s.drive.engineRpm) * 15), 0, 15); if (g != shownGear) { shownGear = g; gear.text = g.ToString(); } if (v != shownSpeed) { shownSpeed = v; speed.text = v.ToString(); }
            if (lit != shownLit) { shownLit = lit; for (int i = 0; i < 15; i++) lamps[i].Tone(i >= lit ? Ui.Line : i < 5 ? Ui.Green : i < 10 ? Ui.Red : new Color(.2f, .4f, 1)); } charge.rectTransform.sizeDelta = new Vector2(424 * s.charge, 20);
        }
    }

    /// <summary>A car of the others: three steps of detail, one material for each car. From team Own on it wears one of the paints that a player can choose.</summary>
    public sealed class RivalLook : CarLook
    {
        static readonly Color[] Helmets = { new Color(1, .32f, .05f), new Color(.95f, .95f, .95f), new Color(.98f, .80f, .10f), new Color(.10f, .12f, .16f), new Color(.90f, .92f, .95f), new Color(.95f, .45f, .08f), new Color(.95f, .95f, .90f), new Color(.12f, .22f, .60f), new Color(.95f, .85f, .10f), new Color(.85f, .62f, .20f), new Color(.16f, .17f, .20f) };
        public const int Own = 100; static readonly Color[] OwnHelmets = { new Color(0, .67f, .63f), new Color(0, .41f, .79f), new Color(.96f, .95f, .92f), new Color(0, .46f, .30f), new Color(.79f, .60f, .23f) }; static readonly int[] OwnTyres = { 1, 0, 0, 1, 2 };   // as on the car of its owner
        static readonly int Paint_ = Shader.PropertyToID("_Paint"), SkinAt = Shader.PropertyToID("_SkinAt"), Motion = Shader.PropertyToID("_Motion"), Helmet = Shader.PropertyToID("_Helmet");
        Material mine; Transform shade; MeshRenderer near, mid, far, cast; float turned, clock; int level = -1; GameAssets a; int team, tyres; bool fast; Sway sway;

        public override void Build(GameAssets assets, F1Car c, int t)
        {
            // SetPass: without it the first cars wear the grey that stands in the shader until they have been drawn once.
            a = assets; car = c; bool own = t >= Own; team = own ? (t - Own) % OwnTyres.Length : t % 10; tyres = own ? OwnTyres[team] : c.number % 3; a.rival.SetPass(0); mine = new Material(a.rival) { name = "Rival " + t }; if (own) mine.SetTexture(Paint_, a.rivalsOwn); hull = new GameObject("Hull").transform; hull.SetParent(transform, false); hull.localPosition = new Vector3(0, 0, .14f);
            var off = UnityEngine.Rendering.ShadowCastingMode.Off; near = Part(hull, "Near", a.rivals[0], mine, off).GetComponent<MeshRenderer>(); mid = Part(hull, "Middle", a.rivals[1], mine, off).GetComponent<MeshRenderer>(); far = Part(hull, "Far", a.rivals[2], mine, off).GetComponent<MeshRenderer>(); cast = Part(hull, "Shadow", a.rivals[1], mine, UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).GetComponent<MeshRenderer>(); mine.SetColor(Helmet, (own ? OwnHelmets : Helmets)[team]); shade = Shade(transform, a.shade, 2.35f, 5.8f, .78f); Level(0);
        }
        void OnDestroy() { if (mine) Destroy(mine); }

        void Level(int l) { if (l == level) return; level = l; near.enabled = l == 0; mid.enabled = l == 1; far.enabled = l == 2; cast.enabled = l < 2; Skin(); }
        void Skin()
        {
            // Three sizes of paint in one picture, counted from its upper edge.
            float w = level == 0 ? 512 : level == 1 ? 256 : 96; int cols = level == 0 ? 4 : 8; mine.SetVector(SkinAt, new Vector4(team % cols * w / 2048, -(team / cols) * w / 2048, tyres * 170f / 2048, fast ? -170f / 2048 : 0));
        }

        void LateUpdate()
        {
            if (car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime; clock += dt; var cam = Camera.main; float d = cam ? (cam.transform.position - transform.position).magnitude * (cam.fieldOfView / 60) : 50; Level(d < 30 + (level == 0 ? 4 : 0) ? 0 : d < 110 + (level == 1 ? 8 : 0) ? 1 : 2);
            bool f = car.KmH > 75; if (f != fast) { fast = f; Skin(); } turned = Mathf.Repeat(turned + sim.forward / .35f * dt, Mathf.PI * 2); bool loads = sim.brake > .1f || !car.go, rain = sim.wet > .5f; float lamp = loads ? 3 : rain ? Mathf.Repeat(clock * 3.6f, 1) < .55f ? 2.5f : .1f : .1f;
            mine.SetVector(Motion, new Vector4(-turned, -sim.steerAngle, lamp, 0)); mine.SetVector(Sway.Id, sway.Step(sim, dt)); PlayerLook.Ground(sim, shade, transform);
        }
    }
}
