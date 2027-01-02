using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// The burning lamps of all traffic lights: one shape for the discs and one for the soft light round them at night. Masts and boxes are part of the town (Core/TownShapes.cs).
    /// Only the corners of a crossing that has changed go to the graphics chip again, about once a second.
    /// </summary>
    public sealed class SignalView : MonoBehaviour
    {
        /// <summary>Who is further away than this sees no lamp, metres.</summary>
        const float Seen = 430;
        static readonly VertexAttributeDescriptor[] As = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4) };
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        Signals signals; List<Signals.Head> heads; readonly Shape<LandV> discs = new Shape<LandV>(), halos = new Shape<LandV>(); Mesh disc, halo; MeshRenderer discOn, haloOn; Lamp[] shown;

        public static SignalView Make(GameAssets a, Transform to, OpenMap map)
        {
            var o = new GameObject("Traffic lights"); o.transform.SetParent(to, false); var v = o.AddComponent<SignalView>(); v.signals = map.Signals; v.heads = v.signals.Heads(); v.shown = new Lamp[v.heads.Count]; Stretch.LampShapes(v.heads, v.discs, v.halos);
            for (int i = 0; i < v.shown.Length; i++) { v.shown[i] = Lamp.Red; Stretch.LampTones(v.heads, v.discs.v, v.halos.v, i, Lamp.Red); } v.disc = v.Hang("Lamps", v.discs, a.highway, out v.discOn); v.halo = v.Hang("Light round the lamps", v.halos, a.neon, out v.haloOn); return v;
        }
        Mesh Hang(string name, Shape<LandV> s, Material m, out MeshRenderer on)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave }; mesh.SetVertexBufferParams(s.n, As); mesh.SetVertexBufferData(s.v, 0, 0, s.n, 0, Quiet); mesh.SetIndexBufferParams(s.m, IndexFormat.UInt16); mesh.SetIndexBufferData(s.t, 0, 0, s.m, Quiet); mesh.subMeshCount = 1; mesh.SetSubMesh(0, new SubMeshDescriptor(0, s.m), Quiet);
            var b = new Bounds(); b.SetMinMax(F1Car.V(s.lo), F1Car.V(s.hi)); mesh.bounds = b; on = CarLook.Part(transform, name, mesh, m, ShadowCastingMode.Off).GetComponent<MeshRenderer>(); on.receiveShadows = false; return mesh;
        }

        /// <summary>A few times each second. time: the clock of the lights, eye: where one looks from.</summary>
        public void Show(double time, Vector3 eye)
        {
            float near = 1e9f; foreach (var c in signals.all) { float x = c.x - eye.x, z = c.z - eye.z; near = Mathf.Min(near, x * x + z * z); } bool on = near < Seen * Seen, dark = on && WorldLight.Gloom > .05f; if (discOn.enabled != on) discOn.enabled = on; if (haloOn.enabled != dark) haloOn.enabled = dark; if (!on) return;
            // The heads of one crossing stand together in the list, so a change is one piece of it.
            int from = -1, to = 0; for (int i = 0; i < heads.Count; i++) { var h = heads[i]; var l = Signals.Look(h.crossing, h.road, time); if (l == shown[i]) { if (from >= 0 && heads[from].crossing != h.crossing) Send(ref from, to); continue; } if (from >= 0 && heads[from].crossing != h.crossing) Send(ref from, to); shown[i] = l; Stretch.LampTones(heads, discs.v, halos.v, i, l); if (from < 0) from = i; to = i; }
            if (from >= 0) Send(ref from, to);
        }
        void Send(ref int from, int to)
        {
            int n = to - from + 1, a = Stretch.LampCorners, b = Stretch.HaloCorners; disc.SetVertexBufferData(discs.v, from * a, from * a, n * a, 0, Quiet); halo.SetVertexBufferData(halos.v, from * b, from * b, n * b, 0, Quiet); from = -1;
        }
        void OnDestroy() { if (disc) Destroy(disc); if (halo) Destroy(halo); }
    }
}
