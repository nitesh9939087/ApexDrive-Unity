using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>The player's road car: body, four wheels on springs, lamps.</summary>
    public sealed class RoadLook : CarLook
    {
        public static readonly string[] Names = { "RED", "BLUE", "WHITE", "BLACK", "ORANGE", "GREEN" };
        static readonly Color[] Paints = { new Color(.52f, .012f, .01f), new Color(.012f, .06f, .30f), new Color(.78f, .78f, .76f), new Color(.012f, .012f, .014f), new Color(.74f, .19f, .01f), new Color(.02f, .17f, .07f) };
        static readonly int Paint_ = Shader.PropertyToID("_OwnPaint"), State = Shader.PropertyToID("_OwnState");
        readonly Transform[] hubs = new Transform[4], wheels = new Transform[4]; readonly float[] turned = new float[4], sag = new float[4]; Material mine; Transform shade; public bool lamps; float brake; public Vector3 Lamp => transform.TransformPoint(new Vector3(0, .66f, 2.2f));

        public override void Build(GameAssets a, F1Car c, int skin)
        {
            car = c; mine = new Material(a.roadCar) { name = "Road car", enableInstancing = false }; hull = new GameObject("Hull").transform; hull.SetParent(transform, false); Part(hull, "Body", a.roadBody, mine, ShadowCastingMode.Off); Part(hull, "Shadow", a.roadBodyFar, mine, ShadowCastingMode.ShadowsOnly);
            for (int i = 0; i < 4; i++) { hubs[i] = new GameObject("Hub " + i).transform; hubs[i].SetParent(transform, false); wheels[i] = Part(hubs[i], "Wheel", a.roadWheel, mine, ShadowCastingMode.On); } shade = Shade(transform, a.shade, 2.5f, 5.0f, .82f); Paint(skin);
        }
        public void Paint(int i) => mine.SetVector(Paint_, Paints[Mathf.Clamp(i, 0, Paints.Length - 1)]);
        void OnDestroy() { if (mine) Destroy(mine); }

        void LateUpdate()
        {
            if (car == null || car.Sim == null) return; var sim = car.Sim; float dt = Time.deltaTime; bool slow = sim.brake > .05f || sim.reversing; brake = Mathf.MoveTowards(brake, slow ? 1 : 0, dt * 12); mine.SetVector(State, new Vector4(lamps ? 7 : .25f, (lamps ? .7f : .12f) + brake * 4.5f, 0, 0));
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref sim.wheels[i]; bool f = i < 2, r = (i & 1) == 1; float rest = f ? sim.spec.sagFront : sim.spec.sagRear; sag[i] = Mathf.Lerp(sag[i], w.spring.compression - rest, 1 - Mathf.Exp(-dt * 30)); turned[i] = Mathf.Repeat(turned[i] + w.tyre.omega * Mathf.Rad2Deg * dt, 360);
                hubs[i].localPosition = new Vector3(w.mount.X, w.radius + Mathf.Clamp(sag[i], -.07f, .09f), w.mount.Z); hubs[i].localRotation = Quaternion.Euler(0, f ? sim.steerAngle * Mathf.Rad2Deg : 0, 0); wheels[i].localRotation = Quaternion.Euler(turned[i], 0, 0) * Quaternion.Euler(0, r ? 0 : 180, 0);
            }
            PlayerLook.Ground(sim, shade, transform);
        }
    }
}
