using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// Tyre tracks in soft ground. A picture of 102 by 102 metres goes with the player; every wheel that rolls over mud, sand, soil or grass draws its way into it
    /// (Shaders/Print.shader), and the ground reads it (Shaders/Ground.shader): darker, pressed down, with a rim on each side, wet in the mud. The picture does not move when the
    /// player does: its edges join, and what comes in on one side is wiped where the other side went out.
    /// The idea comes from two open projects, SnowShaderGraph (Mert Kirimgeri, MIT) and GenshinSandprints (NoiRC256, MIT).
    /// </summary>
    [DefaultExecutionOrder(72)]
    public sealed class Prints : MonoBehaviour
    {
        public const float Wide = 102.4f; const int Most = 512; const float Step = 6.4f; RenderTexture map; Material pen; Mesh mesh; readonly Vector3[] at = new Vector3[Most * 4]; readonly Color32[] deep = new Color32[Most * 4]; readonly Vector2[] uv = new Vector2[Most * 4]; int n; CommandBuffer list; Vector2 mid; bool begun; float strongest;
        static readonly int Map = Shader.PropertyToID("_ApexTracks"), Where = Shader.PropertyToID("_ApexTracksAt");

        public static Prints Make(Material pen, int size)
        {
            if (!pen || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RG16)) return null; var o = new GameObject("Tyre tracks").AddComponent<Prints>(); o.pen = pen; o.map = new RenderTexture(size, size, 0, RenderTextureFormat.RG16, RenderTextureReadWrite.Linear) { name = "Tyre tracks", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, useMipMap = false, antiAliasing = 1, hideFlags = HideFlags.DontSave }; o.map.Create(); o.list = new CommandBuffer { name = "Tyre tracks" };
            o.mesh = new Mesh { name = "Tyre tracks", hideFlags = HideFlags.DontSave }; o.mesh.MarkDynamic(); var t = new int[Most * 6]; for (int i = 0; i < Most; i++) { int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 3; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 1; } o.mesh.vertices = o.at; o.mesh.colors32 = o.deep; o.mesh.uv = o.uv; o.mesh.triangles = t; o.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); o.Clear(); return o;
        }

        /// <summary>No tracks any more.</summary>
        public void Clear() { begun = false; n = 0; if (map) { Again(); list.SetRenderTarget(map, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); list.ClearRenderTarget(false, true, Color.clear); Graphics.ExecuteCommandBuffer(list); } Shader.SetGlobalVector(Where, Vector4.zero); }
        void Again() { list.Clear(); }

        /// <summary>A piece of the way of one wheel, from a to b. half: half the width of the tyre with its rims, metres; along: metres that it has rolled; power: how deep, 0 to 1.</summary>
        public void Roll(Vector3 a, Vector3 b, float half, float along, float powerA, float powerB)
        {
            if (!begun || n >= Most - 4) return; var d = new Vector2(b.x - a.x, b.z - a.z); float l = d.magnitude; if (l < .01f || l > 4) return; if (Mathf.Abs(b.x - mid.x) > Wide * .5f - Step || Mathf.Abs(b.z - mid.y) > Wide * .5f - Step) return; var r = new Vector2(d.y, -d.x) * (half / l); var from = new Vector2(a.x, a.z); var to = new Vector2(b.x, b.z);
            // The picture joins at its edges: a piece that lies across one is drawn on both sides.
            var home = new Vector2(Mathf.Floor(b.x / Wide), Mathf.Floor(b.z / Wide)) * Wide; from -= home; to -= home; float x0 = Mathf.Min(from.x, to.x) - half, x1 = Mathf.Max(from.x, to.x) + half, z0 = Mathf.Min(from.y, to.y) - half, z1 = Mathf.Max(from.y, to.y) + half; int xa = x1 > Wide ? -1 : 0, xb = x0 < 0 ? 1 : 0, za = z1 > Wide ? -1 : 0, zb = z0 < 0 ? 1 : 0;
            for (int i = xa; i <= xb; i++) for (int j = za; j <= zb; j++) { var s = new Vector2(i, j) * Wide; Quad(from - r + s, from + r + s, to - r + s, to + r + s, powerA, powerB, along, along + l); }
        }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float from, float to, float u, float v)
        {
            if (n >= Most) return; int k = n++ * 4; at[k] = a / Wide; at[k + 1] = b / Wide; at[k + 2] = c / Wide; at[k + 3] = d / Wide; deep[k] = deep[k + 1] = new Color32((byte)(Mathf.Clamp01(from) * 255), 0, 0, 255); deep[k + 2] = deep[k + 3] = new Color32((byte)(Mathf.Clamp01(to) * 255), 0, 0, 255); u %= 64; v = u + (v - u) % 64; uv[k] = new Vector2(0, u); uv[k + 1] = new Vector2(1, u); uv[k + 2] = new Vector2(0, v); uv[k + 3] = new Vector2(1, v); strongest = Mathf.Max(strongest, from, to);
        }

        /// <summary>Before the wheels draw: the picture goes on with the player.</summary>
        public void Follow(Vector3 p)
        {
            var now = new Vector2(Mathf.Round(p.x / Step) * Step, Mathf.Round(p.z / Step) * Step); if (!begun || (now - mid).sqrMagnitude > 50 * 50) { Clear(); begun = true; mid = now; Tell(); return; } if (now == mid) return;
            // What comes in on one side is wiped.
            int first = n; float h = Wide * .5f; if (now.x != mid.x) { float a = now.x > mid.x ? mid.x + h : now.x - h, b = now.x > mid.x ? now.x + h : mid.x - h; Strip(a, b, true); } if (now.y != mid.y) { float a = now.y > mid.y ? mid.y + h : now.y - h, b = now.y > mid.y ? now.y + h : mid.y - h; Strip(a, b, false); } mid = now; if (n > first) { Draw(1); } Tell();
        }
        void Strip(float a, float b, bool x) { float home = Mathf.Floor(a / Wide) * Wide; a -= home; b -= home; for (int i = 0; i < 2; i++) { float lo = Mathf.Clamp(a - i * Wide, 0, Wide), hi = Mathf.Clamp(b - i * Wide, 0, Wide); if (hi - lo < .001f) continue; if (x) Quad(new Vector2(lo, 0), new Vector2(hi, 0), new Vector2(lo, Wide), new Vector2(hi, Wide), 0, 0, 0, 1); else Quad(new Vector2(0, lo), new Vector2(Wide, lo), new Vector2(0, hi), new Vector2(Wide, hi), 0, 0, 0, 1); } }
        void Tell() { Shader.SetGlobalTexture(Map, map); Shader.SetGlobalVector(Where, new Vector4(mid.x, mid.y, 1 / Wide, Wide / map.width)); }

        /// <summary>After the wheels: draws what they did into the picture.</summary>
        public void Done() { if (n > 0) Draw(0); }
        void Draw(int pass)
        {
            for (int i = n * 4; i < was * 4; i++) at[i] = Vector3.zero; was = n; mesh.SetVertices(at, 0, at.Length, MeshUpdateFlags.DontRecalculateBounds); mesh.SetColors(deep); mesh.SetUVs(0, uv); mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); Again(); list.SetRenderTarget(map, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store); list.DrawMesh(mesh, Matrix4x4.identity, pen, 0, pass); Graphics.ExecuteCommandBuffer(list); n = 0;
        }
        int was;
        public void Close() { Clear(); }
        void OnDestroy() { if (map) { map.Release(); Destroy(map); } if (mesh) Destroy(mesh); list?.Dispose(); Shader.SetGlobalVector(Where, Vector4.zero); }
    }
}
