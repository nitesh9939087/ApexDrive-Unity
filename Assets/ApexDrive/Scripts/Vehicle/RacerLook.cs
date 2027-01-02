using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>The shapes of one car (Cars.apx, made by Tools/cars.py). driver: helmet, helm: steering wheel with hands around its hub, both only in open cars. coat, others: materials of a car that wears a picture (Tools/painted.py).</summary>
    [Serializable]
    public sealed class RacerShapes { public string id; public Mesh body, wheelFront, wheelRear, holdFront, holdRear, near, mid, far, driver, helm, glass, inside, steer; public Mesh[] parts = Array.Empty<Mesh>(), windows = Array.Empty<Mesh>(); public Material coat, others; }

    /// <summary>The paints of the closed cars: two colours, and how metallic each of them is.</summary>
    public static class Coats
    {
        public static readonly string[] Names = { "EMBER", "POLAR", "CHERRY", "SUNBEAM", "COBALT", "MIDNIGHT", "LAGOON", "VIOLET",
            "SILVER", "GRAPHITE", "MATT BLACK", "MATT GREY", "PEARL", "CHAMPAGNE", "COPPER", "FOREST",
            "LIME", "MINT", "SKY", "MATT NAVY", "ROSE", "MAGENTA", "BURGUNDY", "MATT SAND" };
        // Linear colour and how metallic it is; 2 and more: matt, see Racer.shader. New ones go to the end: saves and the net keep the numbers.
        public static readonly Vector4[] First = { new Vector4(.84f, .165f, .012f, .42f), new Vector4(.70f, .70f, .69f, .25f), new Vector4(.50f, .008f, .012f, .50f), new Vector4(.84f, .47f, .015f, .32f), new Vector4(.012f, .072f, .46f, .55f), new Vector4(.012f, .013f, .017f, .45f), new Vector4(.004f, .23f, .26f, .55f), new Vector4(.14f, .02f, .37f, .55f),
            new Vector4(.5f, .51f, .53f, .78f), new Vector4(.055f, .058f, .064f, .72f), new Vector4(.014f, .014f, .016f, 2.1f), new Vector4(.12f, .125f, .13f, 2.25f),
            new Vector4(.8f, .78f, .72f, .52f), new Vector4(.52f, .39f, .23f, .72f), new Vector4(.48f, .15f, .045f, .8f), new Vector4(.008f, .085f, .035f, .5f),
            new Vector4(.3f, .62f, .012f, .3f), new Vector4(.27f, .66f, .46f, .28f), new Vector4(.1f, .42f, .78f, .42f), new Vector4(.01f, .022f, .075f, 2.3f),
            new Vector4(.8f, .25f, .3f, .45f), new Vector4(.6f, .01f, .2f, .52f), new Vector4(.115f, .004f, .014f, .55f), new Vector4(.42f, .31f, .18f, 2.05f) };
        public static readonly Vector4[] Second = { new Vector4(.018f, .018f, .020f, .2f), new Vector4(.52f, .015f, .012f, 0), new Vector4(.05f, .05f, .056f, .5f), new Vector4(.018f, .018f, .020f, .2f), new Vector4(.68f, .68f, .67f, 0), new Vector4(.60f, .60f, .60f, .2f), new Vector4(.80f, .20f, .012f, 0), new Vector4(.55f, .55f, .57f, .5f),
            new Vector4(.02f, .02f, .022f, .3f), new Vector4(.6f, .15f, .012f, .2f), new Vector4(.5f, .008f, .012f, .2f), new Vector4(.018f, .018f, .02f, .2f),
            new Vector4(.45f, .33f, .17f, .6f), new Vector4(.05f, .028f, .016f, .3f), new Vector4(.018f, .018f, .02f, .2f), new Vector4(.6f, .45f, .2f, .5f),
            new Vector4(.018f, .018f, .02f, .2f), new Vector4(.68f, .68f, .67f, 0), new Vector4(.68f, .68f, .67f, 0), new Vector4(.55f, .55f, .57f, .5f),
            new Vector4(.68f, .68f, .67f, 0), new Vector4(.018f, .018f, .02f, .2f), new Vector4(.6f, .45f, .2f, .5f), new Vector4(.018f, .018f, .02f, .2f) };
        /// <summary>The paint that a car wears when it is new.</summary>
        public static readonly int[] New = { 0, 6, 4, 3, 2, 0, 1, 1, 6, 4, 0, 1, 2, 7, 5, 3, 3, 3, 0, 3, 5 };
        static readonly int PaintId = Shader.PropertyToID("_Paint"), SecondId = Shader.PropertyToID("_Second");
        public static void Put(Material m, int i) { i = Mathf.Clamp(i, 0, First.Length - 1); m.SetVector(PaintId, First[i]); m.SetVector(SecondId, Second[i]); }
        /// <summary>As it is seen on the screen, for the buttons.</summary>
        public static Color Seen(Vector4 v) => new Color(Mathf.LinearToGammaSpace(v.x), Mathf.LinearToGammaSpace(v.y), Mathf.LinearToGammaSpace(v.z));
    }

    /// <summary>The player's car with a shape of Cars.apx: body, four wheels on springs, brakes that do not turn; in an open car also the driver and his steering wheel.</summary>
    public sealed class RacerLook : CarLook
    {
        public static readonly int Front = Shader.PropertyToID("_Front"), Rear = Shader.PropertyToID("_Rear"), Rim = Shader.PropertyToID("_Rim"), Motion = Shader.PropertyToID("_Motion"), Alone = Shader.PropertyToID("_Alone"), Signals = Shader.PropertyToID("_Signals");
        readonly Transform[] hubs = new Transform[4], wheels = new Transform[4]; readonly float[] turned = new float[4], sag = new float[4]; Material coat, front, rear; Transform shade, helm; GameObject driver; WheelScreen screen; CarModel model; float lamp; CarParts parts; Lamps lamps;

        public override Vector3 Eye => new Vector3(0, model.eyeY, model.eyeZ);
        public override Vector3 Roof => new Vector3(0, model.roof + .13f, -.30f);
        public override Vector3 Nose => model.open ? new Vector3(0, .67f, 1.95f) : new Vector3(0, .52f, model.half + .04f);

        public override void Build(GameAssets a, F1Car c, int s)
        {
            car = c; model = Cars.Of(c.model); var shape = a.racers[c.model - 1]; var paint = shape.coat ? shape.coat : a.racer; paint.SetPass(0);   // the shader has to be there first: else the first picture of the first car wears the colours that stand in the shader
            hull = new GameObject("Hull").transform; hull.SetParent(transform, false); var on = UnityEngine.Rendering.ShadowCastingMode.On; coat = new Material(paint) { name = "Coat" }; front = new Material(paint) { name = "Wheel" }; rear = new Material(paint) { name = "Wheel" };
            Part(hull, "Body", shape.body, coat, on); if (shape.driver) driver = Part(hull, "Driver", shape.driver, coat, on).gameObject; if (shape.helm) { helm = Part(hull, "Helm", shape.helm, coat, UnityEngine.Rendering.ShadowCastingMode.Off); helm.localPosition = Hub; }
            if (CarParts.Has(model.id)) parts = new CarParts(hull, shape, coat, a.window, Part); lamps = Lamps.Make(transform, a, model, c.model, true);
            for (int i = 0; i < 4; i++)
            {
                bool f = i < 2; hubs[i] = new GameObject("Hub " + i).transform; hubs[i].SetParent(transform, false); wheels[i] = Part(hubs[i], "Wheel", f ? shape.wheelFront : shape.wheelRear, f ? front : rear, on);
                var hold = f ? shape.holdFront : shape.holdRear; if (hold) Part(hubs[i], "Brake", hold, coat, UnityEngine.Rendering.ShadowCastingMode.Off).localRotation = Side(i);
            }
            shade = Shade(transform, a.shade, model.wide * 2 + .30f, model.half * 2 + .45f, .82f); Paint(s);
        }
        void OnDestroy() { Destroy(coat); Destroy(front); Destroy(rear); }

        public static void Shapes(Material m, CarModel c) { m.SetVector(Front, new Vector4(c.frontX, c.radiusFront, c.frontZ, c.radiusFront)); m.SetVector(Rear, new Vector4(c.rearX, c.radiusRear, c.rearZ, c.radiusRear)); m.SetFloat(Alone, 0); }
        static void Wheel(Material m, float radius, float rim) { m.SetVector(Front, new Vector4(0, 0, 0, radius)); m.SetVector(Rim, new Vector4(rim, rim, rim * 1.02f, 0)); m.SetFloat(Alone, 1); }
        // The outer side of the wheels in the file looks to the right.
        static Quaternion Side(int i) => Quaternion.Euler(0, (i & 1) == 1 ? 0 : 180, 0);

        public override void Paint(int s) { Shapes(coat, model); Wheel(front, model.radiusFront, model.rim); Wheel(rear, model.radiusRear, model.rim); Coats.Put(coat, s); Coats.Put(front, s); Coats.Put(rear, s); }

        void LateUpdate()
        {
            if (car == null || car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime, v = car.KmH;
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref sim.wheels[i]; bool f = i < 2, r = (i & 1) == 1; sag[i] = Mathf.Lerp(sag[i], sim.Up(i), 1 - Mathf.Exp(-dt * 40)); turned[i] = Mathf.Repeat(turned[i] + w.tyre.omega * Mathf.Rad2Deg * dt, 360);
                hubs[i].localPosition = new Vector3(w.mount.X, w.radius - .006f + Mathf.Clamp(sag[i], -.08f, .1f), w.mount.Z); hubs[i].localRotation = Quaternion.Euler(0, f ? sim.steerAngle * Mathf.Rad2Deg : 0, (model.open && f ? 3 : 1) * (r ? 1 : -1)); wheels[i].localRotation = Quaternion.Euler(turned[i], 0, 0) * Side(i);
            }
            // The body really leans on its springs, with everything on it: see ArcadeDrive. Nothing of it may dip into the road.
            hull.localPosition = new Vector3(0, Low.Lift(car.model, sim.spec, sag), 0);
            if (helm) { helm.localRotation = Quaternion.Euler(0, 0, -sim.steerAngle * Mathf.Rad2Deg * 5.2f); if (inside && screen) screen.Show(car, Matrix4x4.TRS(Hub, helm.localRotation, Vector3.one)); }
            lamp = Mathf.Lerp(lamp, sim.brake > .05f || !car.go && Game.I && Game.I.stage != Stage.Menu ? 1 : 0, 1 - Mathf.Exp(-26 * dt)); coat.SetVector(Motion, new Vector4(0, 0, lamp * 2.4f, 0)); float blur = Mathf.Clamp01((v - 40) / 60); var rim = front.GetVector(Rim); rim.w = blur; front.SetVector(Rim, rim); rear.SetVector(Rim, rim); PlayerLook.Ground(sim, shade, transform);
            parts?.Step(car.show, sim.steerAngle, dt); coat.SetVector(Signals, lamps.Step(car, dt)); WorldLight.Beam(transform, !model.open, car.show.Lights);
        }

        /// <summary>The driver sees his own hands and the display on his wheel, not his own helmet.</summary>
        public override void Inside(bool on) { inside = on; if (driver) driver.SetActive(!on); if (helm && on && !screen) screen = WheelScreen.Make(hull, Display); if (screen) screen.gameObject.SetActive(on); }
        bool inside; static readonly Vector3 Hub = new Vector3(0, .5967f, .4331f), Display = new Vector3(0, .027f, -.0385f);   // of the W17: its steering wheel, and the display seen from there
    }

    /// <summary>A car of the others with a shape of Cars.apx: three steps of detail, one material and one piece for each car.</summary>
    public sealed class RacerRival : CarLook
    {
        /// <summary>In a crowd only the nearest cars show everything: 0 all of it, 1 at most the middle step, 2 only the simple one.</summary>
        public int least; Material mine; Transform shade; MeshRenderer near, mid, far, cast; float turned, lamp; int level = -1; Vector4 rim; Sway sway; Lamps lamps; GameAssets a; CarParts parts; GameObject taken; readonly Transform[] wheels = new Transform[4];

        // Doors open: the car in one piece makes room for the one made of pieces.
        void Apart(bool on)
        {
            if (on && !taken)
            {
                var m = Cars.Of(car.model); var s = a.racers[car.model - 1]; var up = UnityEngine.Rendering.ShadowCastingMode.On; taken = new GameObject("Pieces"); taken.transform.SetParent(hull, false); Part(taken.transform, "Body", s.body, mine, up); parts = new CarParts(taken.transform, s, mine, a.window, Part);
                for (int i = 0; i < 4; i++) { bool f = i < 2, r = (i & 1) == 1; wheels[i] = Part(taken.transform, "Wheel", f ? s.wheelFront : s.wheelRear, mine, up); wheels[i].localPosition = new Vector3((r ? 1 : -1) * (f ? m.frontX : m.rearX), f ? m.radiusFront : m.radiusRear, f ? m.frontZ : m.rearZ); }
            }
            if (taken && taken.activeSelf != on) taken.SetActive(on); if (on) near.enabled = false; else near.enabled = level == 0;
        }

        public override void Build(GameAssets assets, F1Car c, int s)
        {
            a = assets; car = c; var model = Cars.Of(c.model); var shape = a.racers[c.model - 1]; var paint = shape.others ? shape.others : a.racer; paint.SetPass(0); mine = new Material(paint) { name = "Rival " + s }; RacerLook.Shapes(mine, model); rim = new Vector4(model.rim, model.rim, model.rim * 1.02f, 0); hull = new GameObject("Hull").transform; hull.SetParent(transform, false); var off = UnityEngine.Rendering.ShadowCastingMode.Off;
            near = Part(hull, "Near", shape.near, mine, off).GetComponent<MeshRenderer>(); mid = Part(hull, "Middle", shape.mid, mine, off).GetComponent<MeshRenderer>(); far = Part(hull, "Far", shape.far, mine, off).GetComponent<MeshRenderer>(); cast = Part(hull, "Shadow", shape.mid, mine, UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).GetComponent<MeshRenderer>(); shade = Shade(transform, a.shade, model.wide * 2 + .30f, model.half * 2 + .45f, .82f); lamps = Lamps.Make(transform, a, model, c.model, false); Paint(s); Level(0);
        }
        void OnDestroy() { if (mine) Destroy(mine); }
        public override void Paint(int s) => Coats.Put(mine, s);
        void Level(int l) { if (l == level) return; level = l; near.enabled = l == 0; mid.enabled = l == 1; far.enabled = l == 2; cast.enabled = l < 2; }

        void LateUpdate()
        {
            if (car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime; var cam = Camera.main; float d = cam ? (cam.transform.position - transform.position).magnitude * (cam.fieldOfView / 60) : 50; Level(Mathf.Max(least, d < 24 + (level == 0 ? 4 : 0) ? 0 : d < 95 + (level == 1 ? 8 : 0) ? 1 : 2));
            turned = Mathf.Repeat(turned + sim.forward / sim.spec.radiusRear * dt, Mathf.PI * 2); lamp = Mathf.Lerp(lamp, sim.brake > .1f || !car.go ? 1 : 0, 1 - Mathf.Exp(-26 * dt)); mine.SetVector(RacerLook.Motion, new Vector4(turned, sim.steerAngle, lamp * 2.4f, 0)); rim.w = Mathf.Clamp01((car.KmH - 40) / 60); mine.SetVector(RacerLook.Rim, rim); mine.SetVector(Sway.Id, sway.Step(sim, dt, car.model)); mine.SetVector(RacerLook.Signals, lamps.Step(car, dt));
            if (CarParts.Has(Cars.Of(car.model).id) && (car.show.Open || parts != null && parts.Moving) && level == 0) { Apart(true); parts.Step(car.show, sim.steerAngle, dt); for (int i = 0; i < 4; i++) wheels[i].localRotation = Quaternion.Euler(0, i < 2 ? sim.steerAngle * Mathf.Rad2Deg : 0, 0) * Quaternion.Euler(turned * Mathf.Rad2Deg, 0, 0) * Quaternion.Euler(0, (i & 1) == 1 ? 0 : 180, 0); } else if (taken && taken.activeSelf) Apart(false);
            PlayerLook.Ground(sim, shade, transform);
        }
    }
}
