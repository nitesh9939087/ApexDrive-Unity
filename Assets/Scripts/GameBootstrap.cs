using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    public class GameBootstrap : MonoBehaviour
    {
        private void Start()
        {
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Light sun = SetupLightingAndPostFX(out ChromaticAberration ca, out MotionBlur mb);
            Material roadMat = CreateRoadMaterial();
            ApexCarController car = CreatePlayerCar(out CarVisualLoader carLoader);

            var skyMgr = gameObject.AddComponent<SkyManager>();
            skyMgr.sunLight = sun;
            skyMgr.playerCar = car;
            skyMgr.ApplySky(SaveSystem.SelectedSky);

            var trackGo = new GameObject("HighwayTrack");
            var track = trackGo.AddComponent<HighwayEndlessTrack>();
            track.player = car.transform;
            track.roadMaterial = roadMat;
            track.BuildTrack();

            var trafficGo = new GameObject("TrafficManager");
            var traffic = trafficGo.AddComponent<TrafficManager>();
            traffic.player = car;
            traffic.InitTraffic();

            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                mainCam = new GameObject("Main Camera").AddComponent<Camera>();
                mainCam.tag = "MainCamera";
            }
            var rig = mainCam.gameObject.AddComponent<ChaseCameraRig>();
            rig.target = car;
            rig.chromaticAberration = ca;
            rig.motionBlur = mb;

            var hud = gameObject.AddComponent<MobileHUDController>();
            hud.car = car;
            hud.traffic = traffic;
            hud.track = track;
            hud.camRig = rig;
            hud.carLoader = carLoader;
            hud.skyMgr = skyMgr;

            carLoader.LoadCarByIndex(SaveSystem.SelectedCar);
            car.EnterGaragePose();
        }

        private Light SetupLightingAndPostFX(out ChromaticAberration ca, out MotionBlur mb)
        {
            var sunGo = new GameObject("SunLight");
            var light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.80f, 0.56f);
            light.intensity = 1.75f;
            light.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 135f;
            RenderSettings.fogEndDistance = 460f;

            var volGo = new GameObject("GlobalPostFX");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.55f);
            bloom.scatter.Override(0.65f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(15f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.20f);
            vig.smoothness.Override(0.45f);

            ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0f);

            mb = profile.Add<MotionBlur>(true);
            mb.intensity.Override(0f);

            vol.profile = profile;
            return light;
        }

        private Material CreateRoadMaterial()
        {
            Material mat = ModelUtils.MakeLitMaterial(new Color(0.22f, 0.23f, 0.25f), 0.08f, 0.48f);
            Texture2D diff = Resources.Load<Texture2D>("Textures/asphalt_02_diff");
            Texture2D norm = Resources.Load<Texture2D>("Textures/asphalt_02_normal");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", new Vector2(2.5f, 6.5f));
                mat.color = Color.white;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            }
            if (norm != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", new Vector2(2.5f, 6.5f));
            }
            return mat;
        }

        private ApexCarController CreatePlayerCar(out CarVisualLoader loader)
        {
            GameObject root = new GameObject("PlayerCar");
            root.transform.position = new Vector3(0f, 0.02f, 0f);

            var visualRig = new GameObject("VisualRig");
            visualRig.transform.SetParent(root.transform, false);

            var fallback = new GameObject("FallbackVisual");
            fallback.transform.SetParent(visualRig.transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(fallback.transform, false);
            body.transform.localScale = new Vector3(1.92f, 0.68f, 4.45f);
            body.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = ModelUtils.MakeLitMaterial(new Color(1f, 0.24f, 0.12f), 0.72f, 0.92f);

            var tailMat = ModelUtils.MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 2.2f);
            var tailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(tailBar.GetComponent<Collider>());
            tailBar.transform.SetParent(visualRig.transform, false);
            tailBar.transform.localScale = new Vector3(1.55f, 0.10f, 0.06f);
            tailBar.transform.localPosition = new Vector3(0f, 0.56f, -2.26f);
            tailBar.GetComponent<Renderer>().sharedMaterial = tailMat;

            var glowGo = new GameObject("Underglow");
            glowGo.transform.SetParent(visualRig.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var underglow = glowGo.AddComponent<Light>();
            underglow.type = LightType.Point;
            underglow.range = 5.5f;
            underglow.intensity = 3.2f;

            var modelHolder = new GameObject("CarModelHolder");
            modelHolder.transform.SetParent(visualRig.transform, false);

            loader = root.AddComponent<CarVisualLoader>();
            loader.fallbackVisualRoot = fallback;
            loader.modelContainer = modelHolder.transform;
            loader.underglowLight = underglow;

            var ctrl = root.AddComponent<ApexCarController>();
            ctrl.visualRig = visualRig.transform;
            ctrl.visualLoader = loader;
            ctrl.tailLightMat = tailMat;

            ctrl.headLightL = MakeHeadlight(visualRig.transform, new Vector3(-0.68f, 0.65f, 2.15f));
            ctrl.headLightR = MakeHeadlight(visualRig.transform, new Vector3(0.68f, 0.65f, 2.15f));

            ctrl.driftSmokeL = CreateParticle(visualRig.transform, "SmokeL", new Vector3(-0.85f, 0.14f, -1.6f), new Color(0.88f, 0.90f, 0.94f, 0.48f), 0.65f, 26f, 2.0f);
            ctrl.driftSmokeR = CreateParticle(visualRig.transform, "SmokeR", new Vector3(0.85f, 0.14f, -1.6f), new Color(0.88f, 0.90f, 0.94f, 0.48f), 0.65f, 26f, 2.0f);
            ctrl.nitroFlameL = CreateParticle(visualRig.transform, "NitroL", new Vector3(-0.38f, 0.34f, -2.32f), new Color(0.18f, 0.88f, 1f, 0.92f), 0.22f, 48f, 9.5f);
            ctrl.nitroFlameR = CreateParticle(visualRig.transform, "NitroR", new Vector3(0.38f, 0.34f, -2.32f), new Color(0.68f, 0.30f, 1f, 0.92f), 0.22f, 48f, 9.5f);
            ctrl.shockBurst = CreateParticle(visualRig.transform, "ShockBurst", new Vector3(0f, 0.6f, 0f), new Color(0.82f, 0.25f, 1f, 0.95f), 0.45f, 0f, 16f);
            ctrl.crashSparks = CreateParticle(visualRig.transform, "Sparks", new Vector3(0f, 0.5f, 1.5f), new Color(1f, 0.78f, 0.22f, 1f), 0.32f, 0f, 11f);

            Material skidMat = ModelUtils.MakeLitMaterial(new Color(0.05f, 0.05f, 0.06f), 0f, 0.1f);
            ctrl.skidTrailL = CreateSkidTrail(visualRig.transform, "SkidL", new Vector3(-0.85f, 0.05f, -1.55f), skidMat);
            ctrl.skidTrailR = CreateSkidTrail(visualRig.transform, "SkidR", new Vector3(0.85f, 0.05f, -1.55f), skidMat);

            return ctrl;
        }

        private Light MakeHeadlight(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Headlight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 42f;
            l.spotAngle = 55f;
            l.color = new Color(0.95f, 0.97f, 1f);
            l.intensity = 0f;
            return l;
        }

        private TrailRenderer CreateSkidTrail(Transform parent, string name, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 1.6f;
            tr.startWidth = 0.28f;
            tr.endWidth = 0.28f;
            tr.emitting = false;
            tr.sharedMaterial = mat;
            tr.startColor = new Color(0.05f, 0.05f, 0.06f, 0.85f);
            tr.endColor = new Color(0.05f, 0.05f, 0.06f, 0f);
            return tr;
        }

        private ParticleSystem CreateParticle(Transform parent, string name, Vector3 pos, Color col, float lifetime, float rate, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = rate > 30f ? 0.26f : 0.62f;
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;
            em.enabled = false;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Material tpl = Resources.Load<Material>("Materials/URPParticleTemplate");
            if (tpl != null) rend.sharedMaterial = new Material(tpl) { color = col };
            return ps;
        }
    }
}
