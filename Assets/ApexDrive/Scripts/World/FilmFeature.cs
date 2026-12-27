using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    /// <summary>Glow of bright things and the film curve (Shaders/Film.shader), as the last step of a picture.</summary>
    public sealed class FilmFeature : ScriptableRendererFeature
    {
        public Shader shader;
        public static bool Glow = true;
        /// <summary>Cameras with this name keep plain colours: they draw letters and buttons.</summary>
        public const string Plain = "Plain camera";
        Material material; Pass pass;

        public override void Create() { pass = new Pass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing }; }
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var kind = data.cameraData.cameraType; if (!shader || kind != CameraType.Game && kind != CameraType.SceneView || data.cameraData.camera.name == Plain) return;
            if (!material) material = CoreUtils.CreateEngineMaterial(shader); pass.material = material; pass.requiresIntermediateTexture = true; renderer.EnqueuePass(pass);
        }
        protected override void Dispose(bool all) { CoreUtils.Destroy(material); material = null; }

        sealed class Pass : ScriptableRenderPass
        {
            public Material material; const int Steps = 5; static readonly int GlowAt = Shader.PropertyToID("_ApexGlow"); readonly TextureHandle[] small = new TextureHandle[Steps];
            static readonly string[] Names = { "Glow 1", "Glow 2", "Glow 3", "Glow 4", "Glow 5" };
            sealed class Data { public TextureHandle from; public Material material; public int pass; }

            void Draw(RenderGraph graph, string name, TextureHandle from, TextureHandle to, int which, bool add, TextureHandle glow, bool publish)
            {
                using var b = graph.AddRasterRenderPass<Data>(name, out var d); d.from = from; d.material = material; d.pass = which; b.UseTexture(from); if (glow.IsValid()) b.UseTexture(glow);
                b.SetRenderAttachment(to, 0, add ? AccessFlags.ReadWrite : AccessFlags.WriteAll); if (publish) b.SetGlobalTextureAfterPass(to, GlowAt); b.AllowPassCulling(false);
                b.SetRenderFunc(static (Data x, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, x.from, new Vector4(1, 1, 0, 0), x.material, x.pass));
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) return; var from = res.activeColorTexture; var full = graph.GetTextureDesc(from);
                var d = new TextureDesc(full.width, full.height) { colorFormat = GraphicsFormat.R8G8B8A8_SRGB, name = "Film", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, clearBuffer = false, msaaSamples = MSAASamples.None, depthBufferBits = DepthBits.None }; var film = graph.CreateTexture(d);
                var glow = TextureHandle.nullHandle;
                if (Glow)
                {
                    var g = d; g.colorFormat = GraphicsFormat.B10G11R11_UFloatPack32; int w = full.width / 2, h = full.height / 2;
                    for (int i = 0; i < Steps; i++) { w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2); g.width = w; g.height = h; g.name = Names[i]; small[i] = graph.CreateTexture(g); Draw(graph, "Film glow down", i == 0 ? from : small[i - 1], small[i], i == 0 ? 0 : 1, false, default, false); }
                    for (int i = Steps - 1; i > 0; i--) Draw(graph, "Film glow up", small[i], small[i - 1], 2, true, default, i == 1); glow = small[0];
                }
                else { var g = d; g.width = g.height = 1; g.name = "No glow"; g.clearBuffer = true; g.clearColor = Color.black; glow = graph.CreateTexture(g); Draw(graph, "Film no glow", graph.defaultResources.blackTexture, glow, 1, false, default, true); }
                Draw(graph, "Film", from, film, 3, false, glow, false); res.cameraColor = film;
            }
        }
    }
}
