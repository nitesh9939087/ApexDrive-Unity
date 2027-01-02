using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// What one sees of a vehicle of the work (Cars.cs, work), of the own one and of those of others: one shape with its wheels and its words in it, one material. The wheels turn and steer in the shader,
    /// and there the body leans on its springs. It has no cabin: the view from the seat looks over the bonnet instead, or out of the front of the bus.
    /// </summary>
    public sealed class WorkLook : CarLook
    {
        bool mine; GameAssets a; CarModel model; Material coat; MeshRenderer near, mid, far, cast; Transform rest, shade; Lamps lamps; Sway sway; RouteBoard board; AudioSource wail; readonly float[] sag = new float[4];
        float turned, lamp, loud; int level = -1; Vector4 rim; float beaconY, beaconZ, beaconX;

        internal static WorkLook On(GameObject o, bool mine) { var l = o.AddComponent<WorkLook>(); l.mine = mine; return l; }

        public override Vector3 Eye => new Vector3(0, model.eyeY, model.eyeZ);
        public override Vector3 Roof => new Vector3(0, model.roof + .13f, model.large > 0 ? model.half * .4f : -.30f);
        public override Vector3 Nose => new Vector3(0, model.large > .5f ? .8f : .55f, model.half + .05f);

        public override void Build(GameAssets assets, F1Car c, int s)
        {
            a = assets; car = c; model = Cars.Of(c.model); var shape = a.Work(model.id); var off = ShadowCastingMode.Off; a.livery.SetPass(0); coat = new Material(a.livery) { name = "Work " + model.id }; RacerLook.Shapes(coat, model); rim = new Vector4(model.rim, model.rim, model.rim * 1.02f, 0);
            // hull: where the body is, for cameras and for what hangs on it; rest: where the wheels stand, that is where the shape hangs.
            hull = new GameObject("Hull").transform; hull.SetParent(transform, false); rest = new GameObject("Wheels").transform; rest.SetParent(transform, false); near = Part(rest, "Near", shape.near, coat, off).GetComponent<MeshRenderer>();
            if (!mine) { mid = Part(rest, "Middle", shape.mid, coat, off).GetComponent<MeshRenderer>(); far = Part(rest, "Far", shape.far, coat, off).GetComponent<MeshRenderer>(); } cast = Part(rest, "Shadow", shape.mid, coat, ShadowCastingMode.ShadowsOnly).GetComponent<MeshRenderer>();
            shade = Shade(transform, a.shade, model.wide * 2 + .30f, model.half * 2 + .45f, .82f); lamps = Lamps.Make(transform, a, model, c.model, mine); beaconY = model.roof - .10f; beaconZ = model.id == "medic" ? 1.0f : -.22f; beaconX = model.id == "medic" ? .46f : .36f; Level(0);
        }
        void OnDestroy() { if (coat) Destroy(coat); }
        void Level(int l) { if (l == level) return; level = l; near.enabled = l == 0; if (mid) { mid.enabled = l == 1; far.enabled = l == 2; } cast.enabled = l < 2; }

        void LateUpdate()
        {
            if (!car || car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime, d = 0; if (!mine) { var cam = Camera.main; d = cam ? (cam.transform.position - transform.position).magnitude * (cam.fieldOfView / 60) : 50; Level(d < 24 + (level == 0 ? 4 : 0) ? 0 : d < 95 + (level == 1 ? 8 : 0) ? 1 : 2); }
            turned = Mathf.Repeat(turned + sim.forward / model.radiusRear * dt, Mathf.PI * 2); lamp = Mathf.Lerp(lamp, sim.brake > (mine ? .05f : .1f) || !car.go && Game.I && Game.I.stage != Stage.Menu ? 1 : 0, 1 - Mathf.Exp(-26 * dt));
            coat.SetVector(RacerLook.Motion, new Vector4(turned, sim.steerAngle, lamp * 2.4f, 0)); rim.w = Mathf.Clamp01((car.KmH - 40) / 60); coat.SetVector(RacerLook.Rim, rim); coat.SetVector(Sway.Id, mine ? Stand(sim, dt) : sway.Step(sim, dt, car.model)); coat.SetVector(RacerLook.Signals, lamps.Step(car, dt)); coat.SetVector(Livery.BeaconId, Beacon(d)); PlayerLook.Ground(sim, shade, transform);
            if (mine) WorldLight.Beam(transform, true, car.show.Lights); Wail(d, dt);
        }

        // The own body really leans on its springs, and the whole object leans with it. The wheels stay on the road: so the shape is set down on them, and its body is leant back to where it is.
        Vector4 Stand(CarSim sim, float dt)
        {
            float k = 1 - Mathf.Exp(-dt * 40); for (int i = 0; i < 4; i++) sag[i] = Mathf.Lerp(sag[i], Mathf.Clamp(sim.Up(i), -.16f, .18f), k);
            float front = (sag[0] + sag[1]) * .5f, rear = (sag[2] + sag[3]) * .5f, nod = (front - rear) / (model.frontZ - model.rearZ), lean = (sag[1] - sag[0] + sag[3] - sag[2]) / (2 * (model.frontX + model.rearX)), high = rear - model.rearZ * nod, lift = Low.Lift(car.model, sim.spec, sag);
            rest.localPosition = new Vector3(0, high, 0); rest.localRotation = Quaternion.Euler(-nod * Mathf.Rad2Deg, 0, lean * Mathf.Rad2Deg); hull.localPosition = new Vector3(0, lift, 0); return new Vector4(-lean, nod, lift - high, 0);
        }

        // What shines on its roof: the light bar with the siren, the sign of a taxi that is free, the boards of a bus always.
        Vector4 Beacon(float d)
        {
            if (model.siren) { if (!car.show.Siren) return Vector4.zero; var b = Livery.Blink(Time.time + car.number * .13f); if (d < 300) Livery.Shine(a, mine ? hull : rest, .05f, beaconY, beaconZ, beaconX, b); return b; }
            float night = WorldLight.Gloom; return model.id == "cab" ? new Vector4(car.show.Free ? 1.3f + night * .9f : .03f, 0, 0, 0) : new Vector4(1.5f + night, 0, 0, 0);
        }

        // The siren: everybody near hears it, from where it is. Without the sound it only blinks.
        void Wail(float d, float dt)
        {
            bool on = model.siren && car.show.Siren && d < 220 && Time.timeScale > 0; if (!on && !wail) return; if (!wail) { var clip = a.Sound("siren_0"); if (!clip) return; var o = new GameObject("Siren"); o.transform.SetParent(transform, false); o.transform.localPosition = Vector3.up * model.roof; wail = o.AddComponent<AudioSource>(); wail.clip = clip; wail.loop = true; wail.playOnAwake = false; wail.spatialBlend = mine ? 0 : 1; wail.minDistance = 9; wail.maxDistance = 240; wail.rolloffMode = AudioRolloffMode.Logarithmic; wail.dopplerLevel = mine ? 0 : .6f; wail.priority = 50; wail.volume = 0; }
            loud = Mathf.MoveTowards(loud, on ? 1 : 0, dt * 5); wail.volume = loud * (mine ? .34f : .8f) * (Game.I && Game.I.save != null ? Game.I.save.world : 1); if (on && !wail.isPlaying) wail.Play(); else if (loud <= 0 && wail.isPlaying) wail.Stop();
        }

        /// <summary>What stands on the boards of the own bus: its number and where it goes. The buses of others wear the words of the picture.</summary>
        public void Board(string number, string goal) { if (!mine || model.id != "citybus") return; if (!board) board = RouteBoard.Make(hull); board.Say(number, goal); }
    }

    /// <summary>The two boards of a city bus, above the windscreen and above the rear window, with letters that can change.</summary>
    public sealed class RouteBoard : MonoBehaviour
    {
        readonly UnityEngine.UI.Text[] number = new UnityEngine.UI.Text[2], goal = new UnityEngine.UI.Text[2]; string was;
        // Letters of light bulbs on black.
        static readonly Color Bulb = new Color(1, .70f, .16f), Back = new Color(.012f, .012f, .014f); const float Scale = .004f;

        public static RouteBoard Make(Transform hull)
        {
            var o = new GameObject("Boards", typeof(Canvas)); var b = o.AddComponent<RouteBoard>(); o.transform.SetParent(hull, false); var c = o.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace; var r = (RectTransform)o.transform; r.sizeDelta = new Vector2(480, 74); r.localScale = Vector3.one * Scale; var m = new Vector2(.5f, .5f);
            for (int i = 0; i < 2; i++)
            {
                bool front = i == 0; var t = Ui.Box(r, front ? "Front" : "Rear", m, m, 0, 0, 480, 74); t.localPosition = new Vector3(0, (front ? 2.82f : 2.83f) / Scale, (front ? 5.428f : -5.424f) / Scale); t.localRotation = Quaternion.Euler(0, front ? 180 : 0, 0);
                Ui.Panel(t, Back, 4); b.number[i] = Ui.Label(t, "", 66, Bulb, m, -232, 0, 104, 74, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); b.goal[i] = Ui.Label(t, "", 50, Bulb, m, 232, 0, 356, 74, TextAnchor.MiddleRight, Ui.Face.Bold, new Vector2(1, .5f)); b.goal[i].resizeTextForBestFit = true; b.goal[i].resizeTextMinSize = 24; b.goal[i].resizeTextMaxSize = 50;
            }
            return b;
        }
        public void Say(string line, string to) { if (was == to && number[0].text == line) return; was = to; for (int i = 0; i < 2; i++) { number[i].text = line; goal[i].text = to; } }
    }
}
