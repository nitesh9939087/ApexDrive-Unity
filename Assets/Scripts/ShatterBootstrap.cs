using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShatterPulse
{
    public class ShatterBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<ShatterBootstrap>() != null) return;
            new GameObject("ShatterPulseBootstrap").AddComponent<ShatterBootstrap>();
        }

        private void Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 120;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.015f;
            RenderSettings.fogColor = new Color(0.03f, 0.06f, 0.14f);
            RenderSettings.ambientLight = new Color(0.18f, 0.24f, 0.36f);

            // Clean Directional Key Light
            Light sun = FindAnyObjectByType<Light>();
            if (sun == null)
            {
                var lo = new GameObject("KeyLight");
                sun = lo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.color = new Color(0.88f, 0.94f, 1.0f);
            sun.intensity = 1.45f;
            sun.transform.rotation = Quaternion.Euler(42f, -25f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;

            // Cinematic URP Post-Processing (HDR Neon Bloom + ACES Tonemapping + Vignette!)
            var volObj = new GameObject("GlobalPostFX");
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.15f);
            bloom.scatter.Override(0.72f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.45f);
            vol.profile = profile;

            // Camera + Player Headlamp
            Camera cam = Camera.main;
            if (cam == null)
            {
                var co = new GameObject("Main Camera");
                co.tag = "MainCamera";
                cam = co.AddComponent<Camera>();
                co.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 160f;
            cam.transform.position = new Vector3(0f, 3.0f, 0f);
            cam.transform.rotation = Quaternion.identity;

            var urpCam = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var headLightObj = new GameObject("CamPointLight");
            headLightObj.transform.SetParent(cam.transform, false);
            headLightObj.transform.localPosition = new Vector3(0f, 0.5f, 2.5f);
            var pl = headLightObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.range = 36f;
            pl.intensity = 4.5f;
            pl.color = new Color(0.65f, 0.88f, 1.0f);

            // Audio
            new GameObject("ShatterAudio").AddComponent<ShatterAudio>();

            // Endless Corridor
            var corObj = new GameObject("CorridorGenerator");
            var cor = corObj.AddComponent<CorridorGenerator>();
            cor.player = cam.transform;
            cor.InitCorridor();

            // Game Manager
            var gmObj = new GameObject("ShatterGameManager");
            var gm = gmObj.AddComponent<ShatterGameManager>();
            gm.corridor = cor;
            gm.camTransform = cam.transform;
            gm.mainCam = cam;

            // Portrait HUD
            var hudObj = new GameObject("ShatterHUD");
            var hud = hudObj.AddComponent<ShatterHUD>();
            hud.gm = gm;
        }
    }
}
