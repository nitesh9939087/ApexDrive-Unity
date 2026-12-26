using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive
{
    public class GameBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (FindAnyObjectByType<GameBootstrap>() != null) return;
            new GameObject("ApexDriveBootstrap").AddComponent<GameBootstrap>();
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0020f;

            // Sun Light
            Light sun = FindAnyObjectByType<Light>();
            if (sun == null)
            {
                var sunObj = new GameObject("SunLight");
                sun = sunObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;

            // URP Post-Processing (Bloom + ACES Tonemapping + ChromaticAberration + MotionBlur)
            var volObj = new GameObject("GlobalPostFX");
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.88f);
            bloom.intensity.Override(0.82f);
            bloom.scatter.Override(0.68f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(16f);

            var chrom = profile.Add<ChromaticAberration>(true);
            chrom.intensity.Override(0f);

            var mblur = profile.Add<MotionBlur>(true);
            mblur.intensity.Override(0f);

            vol.profile = profile;

            // PBR Asphalt Road Material
            Material roadMat = CreateRoadMaterial();

            // Build Player Car Rig
            var playerObj = new GameObject("PlayerCar");
            var car = playerObj.AddComponent<ApexCarController>();
            var loader = playerObj.AddComponent<CarVisualLoader>();
            car.visualLoader = loader;

            var visualRig = new GameObject("VisualRig");
            visualRig.transform.SetParent(playerObj.transform, false);
            car.visualRig = visualRig.transform;

            var modelContainer = new GameObject("ModelContainer");
            modelContainer.transform.SetParent(visualRig.transform, false);
            loader.modelContainer = modelContainer.transform;

            // Underglow Neon Light
            var ugObj = new GameObject("UnderglowLight");
            ugObj.transform.SetParent(visualRig.transform, false);
            ugObj.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var ug = ugObj.AddComponent<Light>();
            ug.type = LightType.Point;
            ug.range = 7.5f;
            ug.intensity = 3.2f;
            loader.underglowLight = ug;

            // Night Headlights
            car.headLightL = CreateHeadlight(visualRig.transform, new Vector3(-0.72f, 0.65f, 2.0f));
            car.headLightR = CreateHeadlight(visualRig.transform, new Vector3(0.72f, 0.65f, 2.0f));

            // Dual 3D Glowing Exhaust Flame Cones
            Material flameMat = ModelUtils.MakeEmissiveMaterial(new Color(0.1f, 0.88f, 1f), new Color(0.1f, 0.88f, 1f) * 6f);
            car.exhaustFlameMat = flameMat;
            car.exhaustConeL = CreateExhaustCone(visualRig.transform, new Vector3(-0.55f, 0.36f, -2.35f), flameMat);
            car.exhaustConeR = CreateExhaustCone(visualRig.transform, new Vector3(0.55f, 0.36f, -2.35f), flameMat);

            // Fallback Visual (only shown if GLB missing)
            var fallback = new GameObject("FallbackVisual");
            fallback.transform.SetParent(visualRig.transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(fallback.transform, false);
            body.transform.localScale = new Vector3(1.95f, 0.85f, 4.4f);
            body.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = ModelUtils.MakeLitMaterial(new Color(1f, 0.24f, 0.12f), 0.72f, 0.92f);
            loader.fallbackVisualRoot = fallback;

            // Rear Taillight Glow Bar
            var tailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(tailBar.GetComponent<Collider>());
            tailBar.transform.SetParent(visualRig.transform, false);
            tailBar.transform.localScale = new Vector3(1.55f, 0.12f, 0.08f);
            tailBar.transform.localPosition = new Vector3(0f, 0.65f, -2.18f);
            var tailMat = ModelUtils.MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 2.4f);
            tailBar.GetComponent<Renderer>().sharedMaterial = tailMat;
            car.tailLightMat = tailMat;

            // Particles & Skid Trails
            car.driftSmokeL = CreateParticle(visualRig.transform, "SmokeL", new Vector3(-0.85f, 0.18f, -1.65f), new Color(0.88f, 0.88f, 0.92f, 0.45f), 0.65f, 22f);
            car.driftSmokeR = CreateParticle(visualRig.transform, "SmokeR", new Vector3(0.85f, 0.18f, -1.65f), new Color(0.88f, 0.88f, 0.92f, 0.45f), 0.65f, 22f);
            car.nitroFlameL = CreateParticle(visualRig.transform, "FlameL", new Vector3(-0.55f, 0.34f, -2.28f), new Color(0.12f, 0.85f, 1f, 0.9f), 0.36f, 45f);
            car.nitroFlameR = CreateParticle(visualRig.transform, "FlameR", new Vector3(0.55f, 0.34f, -2.28f), new Color(0.12f, 0.85f, 1f, 0.9f), 0.36f, 45f);
            car.shockBurst = CreateBurstParticle(visualRig.transform, "ShockBurst", new Color(0.95f, 0.18f, 1f), 42);
            car.crashSparks = CreateBurstParticle(visualRig.transform, "CrashSparks", new Color(1f, 0.68f, 0.12f), 38);
            car.speedStreaks = CreateSpeedStreaks(playerObj.transform);

            car.skidTrailL = CreateSkidTrail(visualRig.transform, new Vector3(-0.85f, 0.05f, -1.55f));
            car.skidTrailR = CreateSkidTrail(visualRig.transform, new Vector3(0.85f, 0.05f, -1.55f));

            // Endless Highway Track
            var trackObj = new GameObject("EndlessHighway");
            var track = trackObj.AddComponent<HighwayEndlessTrack>();
            track.player = playerObj.transform;
            track.roadMaterial = roadMat;
            track.BuildTrack();

            // Traffic, Stunts, Checkpoints & Police
            var trafficObj = new GameObject("TrafficManager");
            var traffic = trafficObj.AddComponent<TrafficManager>();
            traffic.player = car;
            traffic.track = track;
            traffic.InitTraffic();
            traffic.SetEntitiesVisible(false);

            // Camera Rig
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }
            var camRig = mainCam.gameObject.AddComponent<ChaseCameraRig>();
            camRig.target = car;
            camRig.chromaticAberration = chrom;
            camRig.motionBlur = mblur;

            // HDRI Sky Manager
            var skyObj = new GameObject("SkyManager");
            var sky = skyObj.AddComponent<SkyManager>();
            sky.sunLight = sun;
            sky.playerCar = car;
            sky.ApplySky(SaveSystem.SelectedSky);

            // Load saved car & enter Garage turntable
            loader.LoadCarByIndex(SaveSystem.SelectedCar);
            car.EnterGaragePose();

            // Pro Mobile HUD
            var hudObj = new GameObject("MobileHUD");
            var hud = hudObj.AddComponent<MobileHUDController>();
            hud.car = car;
            hud.loader = loader;
            hud.traffic = traffic;
            hud.track = track;
            hud.camRig = camRig;
            hud.sky = sky;
        }

        private Transform CreateExhaustCone(Transform parent, Vector3 localPos, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "ExhaustFlameCone";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(0.24f, 1.2f, 0.24f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.SetActive(false);
            return go.transform;
        }

        private Material CreateRoadMaterial()
        {
            Material mat = ModelUtils.MakeLitMaterial(new Color(0.22f, 0.23f, 0.26f), 0.10f, 0.54f);
            Texture2D diff = Resources.Load<Texture2D>("Textures/asphalt_02_diff");
            Texture2D norm = Resources.Load<Texture2D>("Textures/asphalt_02_normal");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", new Vector2(2f, 6f));
                mat.color = Color.white;
            }
            if (norm != null)
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", new Vector2(2f, 6f));
                mat.EnableKeyword("_NORMALMAP");
            }
            return mat;
        }

        private Light CreateHeadlight(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("Headlight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 60f;
            l.spotAngle = 62f;
            l.intensity = 9f;
            l.color = new Color(1f, 0.96f, 0.86f);
            l.enabled = false;
            return l;
        }

        private TrailRenderer CreateSkidTrail(Transform parent, Vector3 localPos)
        {
            var go = new GameObject("SkidTrail");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.85f;
            tr.startWidth = 0.28f;
            tr.endWidth = 0.24f;
            tr.emitting = false;
            tr.sharedMaterial = ModelUtils.MakeLitMaterial(new Color(0.05f, 0.05f, 0.06f), 0f, 0.1f);
            return tr;
        }

        private ParticleSystem CreateParticle(Transform parent, string name, Vector3 localPos, Color col, float size, float rate)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = col;
            main.startSize = size;
            main.startLifetime = 0.35f;
            main.startSpeed = 4.5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            em.enabled = false;
            AssignParticleMat(ps);
            return ps;
        }

        private ParticleSystem CreateBurstParticle(Transform parent, string name, Color col, int count)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = col;
            main.startSize = 0.28f;
            main.startLifetime = 0.48f;
            main.startSpeed = 14f;
            main.loop = false;
            main.playOnAwake = false;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.65f;
            AssignParticleMat(ps);
            return ps;
        }

        private ParticleSystem CreateSpeedStreaks(Transform parent)
        {
            var go = new GameObject("SpeedStreaks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.5f, 22f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = new Color(0.85f, 0.96f, 1f, 0.42f);
            main.startSize = 0.14f;
            main.startLifetime = 0.32f;
            main.startSpeed = 75f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(11f, 3.8f, 1f);
            var em = ps.emission;
            em.rateOverTime = 38f;
            em.enabled = false;
            AssignParticleMat(ps);
            return ps;
        }

        private void AssignParticleMat(ParticleSystem ps)
        {
            var r = ps.GetComponent<ParticleSystemRenderer>();
            Material tpl = Resources.Load<Material>("Materials/URPParticleTemplate");
            if (tpl != null) r.sharedMaterial = tpl;
        }
    }
}
