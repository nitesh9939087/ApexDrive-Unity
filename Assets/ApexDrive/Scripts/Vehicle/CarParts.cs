using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// Doors, bonnet and tailgate of the cars that have them as pieces of their own (Suv.apx, made by Tools/suv.py): where their hinges are and how far they open,
    /// and the glass, cabin and steering wheel of such a car. One object of this class turns them for one car.
    /// </summary>
    public sealed class CarParts
    {
        public static readonly string[] Names = { "door0", "door1", "door2", "door3", "bonnet", "tail" };          // front left, front right, rear left, rear right
        struct Hinge { public Vector3 at, axis; public float turn; public Hinge(float x, float y, float z, Vector3 a, float t) { at = new Vector3(x, y, z); axis = a; turn = t; } }
        static readonly Hinge[] Urus = { new Hinge(-.9f, .789f, .88f, Vector3.up, 62), new Hinge(.9f, .789f, .88f, Vector3.up, -62), new Hinge(-.9f, .789f, -.2f, Vector3.up, 60), new Hinge(.9f, .789f, -.2f, Vector3.up, -60), new Hinge(0, 1.134f, .995f, Vector3.right, -50), new Hinge(0, 1.417f, -1.52f, Vector3.right, 66) };
        static readonly Hinge[] G65 = { new Hinge(-.8032f, .8779f, .8559f, Vector3.up, 64), new Hinge(.8032f, .8779f, .8559f, Vector3.up, -64), new Hinge(-.8032f, .8779f, -.1427f, Vector3.up, 66), new Hinge(.8032f, .8779f, -.1427f, Vector3.up, -66), new Hinge(0, 1.1632f, .9437f, Vector3.right, -52), new Hinge(-.5114f, .8779f, -1.9598f, Vector3.up, 98) };
        static readonly Vector3 Column = new Vector3(0, .4202f, -.9074f);
        static Hinge[] Of(string id) => id == "urus" ? Urus : id == "g65" ? G65 : null;
        static Vector3 Hub(string id) => id == "urus" ? new Vector3(-.3783f, 1.0449f, .3304f) : new Vector3(-.3709f, 1.1895f, .3797f);
        /// <summary>Can this car open its doors?</summary>
        public static bool Has(string id) => Of(id) != null;

        readonly Transform[] turn = new Transform[6]; readonly float[] open = new float[6], speed = new float[6]; readonly Hinge[] hinge; Transform helm; readonly Quaternion column;
        /// <summary>Is anything not quite closed?</summary>
        public bool Moving { get; private set; }

        public CarParts(Transform hull, RacerShapes s, Material coat, Material window, System.Func<Transform, string, Mesh, Material, UnityEngine.Rendering.ShadowCastingMode, Transform> part)
        {
            var on = UnityEngine.Rendering.ShadowCastingMode.On; var off = UnityEngine.Rendering.ShadowCastingMode.Off; hinge = Of(s.id); if (s.glass) part(hull, "Glass", s.glass, window, on); if (s.inside) part(hull, "Inside", s.inside, coat, off);
            // The wheel is made round its hub; it turns about the column, which leans to the driver.
            if (s.steer) { helm = part(hull, "Steering wheel", s.steer, coat, off); helm.localPosition = Hub(s.id); }
            for (int i = 0; i < 6; i++) { if (!s.parts[i]) continue; var t = turn[i] = part(hull, Names[i], s.parts[i], coat, on); t.localPosition = hinge[i].at; if (s.windows[i]) part(t, "Glass", s.windows[i], window, off); }
        }

        /// <summary>steer: radians of the front wheels, right positive.</summary>
        public void Step(CarShow show, float steer, float dt)
        {
            Moving = false; for (int i = 0; i < 6; i++)
            {
                if (!turn[i]) continue; bool want = i < 4 ? show.Doors : i == 4 ? show.Bonnet : show.Tail; float to = want ? 1 : 0, stiff = i < 4 ? 26 : 17;
                // A spring with a little less damping than it needs: it swings to its stop and settles. The rear doors come a moment later.
                float late = i == 2 || i == 3 ? Mathf.Clamp01(open[i - 2] * 2.2f) : 1; if (want) to *= late; dt = Mathf.Min(dt, .033f); speed[i] += ((to - open[i]) * stiff - speed[i] * 7.6f) * dt; open[i] += speed[i] * dt; if (open[i] < 0) { open[i] = 0; speed[i] = Mathf.Abs(speed[i]) * .15f; } if (!want && open[i] < .004f && speed[i] < .01f) open[i] = speed[i] = 0;
                if (open[i] > 0) Moving = true; turn[i].localRotation = Quaternion.AngleAxis(hinge[i].turn * open[i], hinge[i].axis);
            }
            if (helm) helm.localRotation = Quaternion.AngleAxis(steer * Mathf.Rad2Deg * 7, Column);
        }
        public float Open(int i) => open[i];
    }
}
