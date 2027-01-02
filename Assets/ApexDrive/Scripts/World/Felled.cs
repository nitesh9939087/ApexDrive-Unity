using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// Lamps and signs that were run over (Core/Posts.cs) lie down. They are a part of the large shapes of the world, so the corners of this one post are looked up there once, put on a small shape of their own
    /// that can fall, and pulled together in the large one until nothing is left to see. Nobody near for a while: it stands again. Costs one look through a shape for each post that falls, and nothing in between.
    /// </summary>
    public sealed class Felled
    {
        const int Most = 8; const uint Lit = 255u << 8;   // EndlessSide.cs: the glass of a lamp
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        static readonly VertexAttributeDescriptor[] As = { new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4) };
        // A post that lies there. was: its corners as they were in the large shape, which begins with "first" there. turn: how far it has fallen, degrees.
        sealed class One { public int number, slot, first, count; public Mesh from, own; public GameObject on; public LandV[] was; public Vector3 foot, slide; public Quaternion stand; public Vector3 axis; public float turn, speed, rest, age, slid; public bool lies; }
        readonly One[] ones = new One[Most]; readonly Transform world; readonly OpenMap map; readonly Posts posts; readonly Transform to; int seen, next; static readonly string[] Where = { "Signs", "Side", "Town" };
        readonly List<int> tri = new List<int>(512); LandV[] work = new LandV[512];

        public Felled(OpenWorld land, Posts posts) { world = land.transform; map = land.map; this.posts = posts; to = new GameObject("Posts that lie").transform; to.SetParent(world, false); seen = posts.count; }

        /// <summary>Every picture. car: who may have hit one; from there it falls away.</summary>
        public void Step(Vector3 car, Vector3 eye, float dt)
        {
            if (seen != posts.count) { for (int i = 0; i < Posts.Most; i++) if (posts.down[i].number > seen) Lay(i, car); seen = posts.count; }
            foreach (var o in ones)
            {
                if (o == null || o.number == 0) continue; if (!o.lies) Fall(o, dt); o.age += dt; float d = (o.foot - eye).sqrMagnitude; if (o.age > 60 && d > 170 * 170 || d > 500 * 500) Raise(o);
            }
        }

        void Fall(One o, float dt)
        {
            dt = Mathf.Min(dt, .04f); o.speed += dt * 150 * Mathf.Sin(Mathf.Max(6, o.turn) * Mathf.Deg2Rad); o.turn += o.speed * dt; o.slid = Mathf.MoveTowards(o.slid, 1, dt * 1.7f * (1.15f - o.slid));
            if (o.turn >= o.rest) { o.turn = o.rest; if (o.speed > 45) o.speed *= -.22f; else { o.lies = true; o.slid = 1; } } var at = o.foot + o.slide * o.slid; if (o.slid > .05f) at.y = map.Height(at.x, at.z, o.foot.y + 1.5f) + .1f; o.on.transform.SetPositionAndRotation(at, Quaternion.AngleAxis(o.turn, o.axis));
        }

        void Lay(int slot, Vector3 car)
        {
            ref var p = ref posts.down[slot]; if (!Find(p, out var mesh, out var look, out int first, out int count)) return; var o = ones[next] ??= new One(); next = (next + 1) % Most; if (o.number > 0) Raise(o);
            o.number = p.number; o.slot = slot; o.first = first; o.count = count; o.from = mesh; if (o.was == null || o.was.Length < count) o.was = new LandV[Mathf.Max(256, count)]; var foot = o.foot = new Vector3(p.x, map.Height(p.x, p.z, p.low + 1), p.z);
            using (var all = Mesh.AcquireReadOnlyMeshData(mesh))
            {
                var v = all[0].GetVertexData<LandV>(); if (work.Length < count) work = new LandV[count * 2]; for (int i = 0; i < count; i++) { var a = o.was[i] = v[first + i]; a.at = new System.Numerics.Vector3(a.at.X - foot.x, a.at.Y - foot.y, a.at.Z - foot.z); if (look == 0) a.own = a.own == Lit ? 0 : a.own; work[i] = a; }
                // The triangles between these corners. They come one after the other, as the corners do.
                tri.Clear(); var t = all[0].GetIndexData<ushort>(); for (int i = 0; i + 2 < t.Length; i += 3) { int a = t[i] - first, b = t[i + 1] - first, c = t[i + 2] - first; if (a >= 0 && a < count && b >= 0 && b < count && c >= 0 && c < count) { tri.Add(a); tri.Add(b); tri.Add(c); } else if (tri.Count > 0) break; }
            }
            if (!o.on) { o.on = new GameObject("Post", typeof(MeshFilter), typeof(MeshRenderer)); o.on.transform.SetParent(to, false); o.own = new Mesh { name = "Post that fell", hideFlags = HideFlags.DontSave }; o.on.GetComponent<MeshFilter>().sharedMesh = o.own; }
            var r = o.on.GetComponent<MeshRenderer>(); r.sharedMaterial = shown; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; o.own.Clear(false); o.own.SetVertexBufferParams(count, As); o.own.SetVertexBufferData(work, 0, 0, count, 0, Quiet); o.own.SetTriangles(tri, 0, false); o.own.bounds = new Bounds(Vector3.zero, Vector3.one * 26); o.on.SetActive(true);
            // In the large shape all its corners lie on one point below the ground: triangles without any area.
            for (int i = 0; i < count; i++) { work[i] = o.was[i]; work[i].at = new System.Numerics.Vector3(foot.x, foot.y - 3, foot.z); } mesh.SetVertexBufferData(work, 0, first, count, 0, Quiet);
            // It falls the way the car went, and a little away from it. Light posts fly a few steps before they lie.
            var way = new Vector3(p.way.X, 0, p.way.Z); var off = new Vector3(way.z, 0, -way.x); float side = Vector3.Dot(off, foot - car) >= 0 ? 1 : -1; way = (way + off * (side * .55f)).normalized; o.axis = Vector3.Cross(Vector3.up, way); float high = Mathf.Max(1, p.high - p.low); o.turn = 4; o.speed = Mathf.Clamp(p.speed * 55 / high, 30, 260); o.slide = way * Mathf.Min(high > 4 ? 1.6f : 5, p.speed * (high > 4 ? .05f : .2f)); o.slid = 0; o.age = 0; o.lies = false;
            var end = foot + o.slide + way * (high * .9f); float rise = map.Height(end.x, end.z, foot.y + 2) - map.Height(foot.x + o.slide.x, foot.z + o.slide.z, foot.y + 1.5f); o.rest = Mathf.Clamp(89 - Mathf.Atan2(rise, high * .9f) * Mathf.Rad2Deg, 55, 118);
        }

        Material shown;
        // The shape that this post is a part of, and which of its corners belong to it.
        bool Find(in Posts.Down p, out Mesh mesh, out int look, out int first, out int count)
        {
            for (look = 0; look < Where.Length; look++) for (int i = 0; i < world.childCount; i++)
            {
                var piece = world.GetChild(i); if (!piece.gameObject.activeSelf || piece == to) continue; var part = piece.Find(Where[look]); if (!part || !part.TryGetComponent(out MeshRenderer r) || !r.enabled && look > 0) continue; mesh = part.GetComponent<MeshFilter>().sharedMesh; if (!mesh || mesh.vertexCount == 0 || mesh.GetVertexBufferStride(0) != 32) continue; var b = mesh.bounds; if (p.x < b.min.x - .1f || p.x > b.max.x + .1f || p.z < b.min.z - .1f || p.z > b.max.z + .1f) continue; shown = r.sharedMaterial;
                using var all = Mesh.AcquireReadOnlyMeshData(mesh); var v = all[0].GetVertexData<LandV>(); if (look == 0 && PostShape.Lamp(new Corners { v = v }, v.Length, p.x, p.z, out first, out count) || PostShape.Any(new Corners { v = v }, v.Length, p.x, p.z, p.low, p.high, out first, out count)) return true;
            }
            mesh = null; first = count = 0; return false;
        }
        struct Corners : PostShape.ICorners { public Unity.Collections.NativeArray<LandV> v; public System.Numerics.Vector3 this[int i] => v[i].at; }

        // It stands again, if the large shape has not been made anew in the meantime.
        void Raise(One o)
        {
            o.number = 0; if (o.on) o.on.SetActive(false); if (posts.down[o.slot].x == o.foot.x && posts.down[o.slot].z == o.foot.z) posts.Raise(o.slot); if (!o.from || o.from.vertexCount < o.first + o.count) return;
            bool still; using (var all = Mesh.AcquireReadOnlyMeshData(o.from)) { var a = all[0].GetVertexData<LandV>()[o.first].at; still = a.X == o.foot.x && a.Z == o.foot.z && a.Y == o.foot.y - 3; } if (still) o.from.SetVertexBufferData(o.was, 0, o.first, o.count, 0, Quiet);
        }

        /// <summary>The person leaves the world: all stand again.</summary>
        public void Close() { foreach (var o in ones) { if (o == null) continue; if (o.number > 0) Raise(o); if (o.own) Object.Destroy(o.own); } posts.Clear(); if (to) Object.Destroy(to.gameObject); }
    }
}
