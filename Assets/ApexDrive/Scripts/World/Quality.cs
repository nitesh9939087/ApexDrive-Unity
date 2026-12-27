using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    /// <summary>Four steps of graphics, 30 or 60 pictures a second, and a resolution that finds out what the phone can do and then stays there.</summary>
    public sealed class Quality : MonoBehaviour
    {
        public static readonly string[] Names = { "LOW", "MEDIUM", "HIGH", "ULTRA" };
        public WorldView view; public CityView city; public Effects effects; public bool measure; public int Now { get; private set; } = -1; public float Scale { get; private set; } = 1; public int Frames { get; private set; } = 60;
        /// <summary>For the meter on the screen: pictures a second, milliseconds of the processor and of the graphics chip.</summary>
        public float Fps { get; private set; } public float Chip { get; private set; } public float Work { get; private set; }
        float top = 1, low = .6f, most = 1, sum, longest, calm, rest, raisedAt = -99, cut = 1, chipSum, workSum; int n, chipN, raises; UniversalRenderPipelineAsset urp; readonly FrameTiming[] timing = new FrameTiming[1]; static readonly int Sharp = Shader.PropertyToID("_ApexSharp");

        public static int Guess()
        {
            var g = SystemInfo.graphicsDeviceName.ToLowerInvariant(); int n = 0; for (int i = 0; i < g.Length; i++) if (char.IsDigit(g[i])) { int j = i; while (j < g.Length && char.IsDigit(g[j])) n = n * 10 + g[j++] - '0'; if (n >= 10) break; n = 0; i = j; } int ram = SystemInfo.systemMemorySize;
            if (!Application.isMobilePlatform) return 3; if (g.Contains("adreno")) return n >= 740 && ram > 7000 ? 3 : n >= 640 && n < 700 || n >= 710 ? 2 : n >= 610 ? 1 : 0; if (g.Contains("immortalis")) return 3; if (g.Contains("mali")) return g.Contains("-g") ? n >= 710 || n == 77 || n == 78 ? 2 : n >= 57 && n < 100 || n >= 610 ? 1 : 0 : 0; if (g.Contains("xclipse")) return 2; return ram > 5500 ? 1 : 0;
        }

        string Key => "apex-size-" + Now + "-" + Frames;

        public void Set(int q, int frames = 60)
        {
            Keep(); if (q < 0) q = Guess(); q = Mathf.Clamp(q, 0, 3); Now = q; Frames = frames <= 30 ? 30 : 60; Application.targetFrameRate = Frames; QualitySettings.vSyncCount = 0; urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!urp) return; float lines = Mathf.Min(Screen.width, Screen.height);
            // The picture is worked out with so many lines; a phone with a very fine screen does not need all of them.
            float want = q == 0 ? 600 : q == 1 ? 780 : q == 2 ? 960 : 1260; top = Mathf.Clamp(want / Mathf.Max(1, lines), .4f, 1); low = Mathf.Max(top * .6f, Mathf.Min(top, 430 / Mathf.Max(1, lines))); most = top; raises = 0; cut = 1;
            // What was found out in the last race holds in this one: nothing has to change while driving.
            Size(Mathf.Clamp(PlayerPrefs.GetFloat(Key, top), low, top)); urp.msaaSampleCount = q == 0 ? 2 : 4; urp.shadowDistance = q == 0 ? 50 : q == 1 ? 75 : q == 2 ? 105 : 150; urp.shadowCascadeCount = q < 3 ? 2 : 3; if (q < 3) urp.cascade2Split = q < 2 ? .22f : .2f; urp.mainLightShadowmapResolution = q == 0 ? 1024 : q == 3 ? 4096 : 2048;
            FilmFeature.Glow = q > 0; Reach(); if (effects) effects.amount = q == 0 ? .5f : q == 1 ? .8f : 1; QualitySettings.globalTextureMipmapLimit = q == 0 && SystemInfo.systemMemorySize < 3500 ? 1 : 0; Again(1.5f);
        }
        void Reach() { float r = (Now == 0 ? .6f : Now == 1 ? .8f : Now == 2 ? 1 : 1.3f) * cut; if (view) view.reach = r; if (city) city.reach = r; }
        void Size(float s) { Scale = Mathf.Round(s * 100) / 100; if (urp) urp.renderScale = Scale; Shader.SetGlobalFloat(Sharp, Mathf.Clamp01((.95f - Scale) * 2.2f) * .55f); }
        void Again(float wait) { sum = longest = chipSum = workSum = 0; n = chipN = 0; rest = wait; }
        /// <summary>Remembers the size for the next race.</summary>
        public void Keep() { if (Now >= 0 && urp) PlayerPrefs.SetFloat(Key, Scale); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; if (dt > .25f) return; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { if (timing[0].gpuFrameTime > 0) { chipSum += (float)timing[0].gpuFrameTime; chipN++; } workSum += (float)(timing[0].cpuMainThreadFrameTime + 0); }
            sum += dt; n++; longest = Mathf.Max(longest, dt); if (sum < 1) return;
            // Once a second.
            float mean = sum / n, goal = 1f / Frames, chip = chipN > n / 2 ? chipSum / chipN * .001f : 0; Fps = 1 / mean; Chip = chip * 1000; Work = workSum / n; bool wait = rest > 0; float past = sum; sum = longest = chipSum = workSum = 0; n = chipN = 0; if (wait) { rest -= past; return; } if (!measure || !urp || Now < 0) return;
            if (mean > goal * 1.09f)
            {
                calm = 0; bool tooMuchWork = chip > 0 && chip < goal * .82f;
                // Fewer things to draw if the processor is behind, fewer dots if the graphics chip is.
                if (tooMuchWork && cut > .56f) { cut -= .15f; Reach(); rest = 1; }
                else if (Scale > low + .005f) { if (Time.unscaledTime - raisedAt < 25) most = Mathf.Max(low, Scale - .04f); float over = Mathf.Max(mean, chip) / goal; Size(Mathf.Max(low, Mathf.Min(Scale - .04f, Scale * Mathf.Sqrt(1 / Mathf.Min(over, 1.7f)) * .98f))); rest = 1.6f; }
                else if (cut > .56f) { cut -= .15f; Reach(); rest = 1; }
            }
            else if (chip > 0 && chip < goal * .62f && Scale < most - .02f && raises < 2) { calm += 1; if (calm > 10) { calm = 0; raises++; raisedAt = Time.unscaledTime; Size(Mathf.Min(most, Scale + .08f)); rest = 1.6f; } } else calm = 0;
        }
    }
}
