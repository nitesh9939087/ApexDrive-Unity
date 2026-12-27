using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    /// <summary>Four steps of graphics, and a resolution that follows how fast the phone is.</summary>
    public sealed class Quality : MonoBehaviour
    {
        public static readonly string[] Names = { "LOW", "MEDIUM", "HIGH", "ULTRA" };
        public WorldView view; public Effects effects; public bool measure; public int Now { get; private set; } = -1; public float Scale { get; private set; } = 1; float top = 1, low = .6f, slow, quick, mean = 1 / 60f, rest; UniversalRenderPipelineAsset urp; readonly FrameTiming[] timing = new FrameTiming[1];

        public static int Guess()
        {
            var g = SystemInfo.graphicsDeviceName.ToLowerInvariant(); int n = 0; for (int i = 0; i < g.Length; i++) if (char.IsDigit(g[i])) { int j = i; while (j < g.Length && char.IsDigit(g[j])) n = n * 10 + g[j++] - '0'; if (n >= 10) break; n = 0; i = j; } int ram = SystemInfo.systemMemorySize;
            if (!Application.isMobilePlatform) return 3; if (g.Contains("adreno")) return n >= 740 && ram > 7000 ? 3 : n >= 640 && n < 700 || n >= 710 ? 2 : n >= 610 ? 1 : 0; if (g.Contains("immortalis")) return 3; if (g.Contains("mali")) return g.Contains("-g") ? n >= 710 || n == 77 || n == 78 ? 2 : n >= 57 && n < 100 || n >= 610 ? 1 : 0 : 0; if (g.Contains("xclipse")) return 2; return ram > 5500 ? 1 : 0;
        }

        public void Set(int q)
        {
            if (q < 0) q = Guess(); q = Mathf.Clamp(q, 0, 3); Now = q; urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!urp) return; float lines = Mathf.Min(Screen.width, Screen.height);
            // The picture is worked out with so many lines; a phone with a very fine screen does not need all of them.
            float want = q == 0 ? 600 : q == 1 ? 760 : q == 2 ? 960 : 1260; top = Mathf.Clamp(want / Mathf.Max(1, lines), .4f, 1); low = top * .62f; Scale = top; urp.renderScale = Scale; urp.msaaSampleCount = q == 0 ? 2 : 4; urp.shadowDistance = q == 0 ? 55 : q == 1 ? 80 : q == 2 ? 110 : 150; urp.shadowCascadeCount = q < 2 ? 2 : 3; if (q < 2) urp.cascade2Split = .22f; urp.mainLightShadowmapResolution = q == 0 ? 1024 : q == 3 ? 4096 : 2048;
            FilmFeature.Glow = q > 0; if (view) view.reach = q == 0 ? .6f : q == 1 ? .8f : q == 2 ? 1 : 1.3f; if (effects) effects.amount = q == 0 ? .5f : q == 1 ? .8f : 1; QualitySettings.globalTextureMipmapLimit = q == 0 && SystemInfo.systemMemorySize < 3500 ? 1 : 0;
        }

        void Update()
        {
            if (!measure || !urp || Now < 0) return; float dt = Time.unscaledDeltaTime; if (dt > .12f) return; mean = Mathf.Lerp(mean, dt, .06f); float goal = 1f / Mathf.Max(30, Application.targetFrameRate), load = mean; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) load = Mathf.Max((float)timing[0].gpuFrameTime * .001f, mean > goal * 1.15f ? mean : 0);
            rest -= dt; slow = load > goal * 1.12f ? slow + dt : 0; quick = load < goal * .78f ? quick + dt : 0; if (rest > 0) return;
            if (slow > .9f && Scale > low + .01f) Step(-.08f); else if (quick > 5 && Scale < top - .01f) Step(.05f);
        }
        void Step(float d) { Scale = Mathf.Clamp(Scale + d, low, top); urp.renderScale = Scale; slow = quick = 0; rest = 1.4f; }
    }
}
