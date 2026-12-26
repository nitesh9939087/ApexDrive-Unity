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

            Light sun = SetupLightingAndPostFX();
            var skyMgr = gameObject.AddComponent<SkyManager>();
            skyMgr.sunLight = sun;
            skyMgr.ApplySky(0);

            Material roadMat = CreateRoadMaterial();
            ApexCarController car = CreatePlayerCar(out CarVisualLoader carLoader);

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

            var hud = gameObject.AddComponent<MobileHUDController>();
            hud.car = car;
            hud.traffic = traffic;
            hud.camRig = rig;
            hud.carLoader = carLoader;
            hud.skyMgr = skyMgr;

            // Load real GLB car automatically!
            carLoader.LoadCarByIndex(0);
        }

        private Light SetupLightingAndPostFX()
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
            RenderSettings.fogStartDistance = 125f;
            RenderSettings.fogEndDistance = 450f;

            // Global URP Post-Processing Volume (ACES Tonemapping + Bloom + Color Grade + Vignette)
            var volGo = new GameObject("GlobalPostFX");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.60f);
            bloom.scatter.Override(0.68f);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(14f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);

            vol.profile = profile;
            return light;
        }

        private Material CreateRoadMaterial()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(lit);
            mat.color = new Color(0.22f, 0.23f, 0.25f);
            mat.SetFloat("_Smoothness", 0.42f);

            Texture2D diff = Resources.Load<Texture2D>("Textures/asphalt_02_diff");
            Texture2D norm = Resources.Load<Texture2D>("Textures/asphalt_02_normal");
            if (diff != null)
            {
                mat.SetTexture("_BaseMap", diff);
                mat.SetTextureScale("_BaseMap", new Vector2(2.5f, 6.5f));
                mat.color = Color.white;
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
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            GameObject root = new GameObject("PlayerCar");
            root.transform.position = new Vector3(1.9f, 0.9f, 0f);

            // Physics chassis box collider
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(1.92f, 0.85f, 4.48f);

            // Fallback visual container (hidden automatically once real GLB loads)
            var fallback = new GameObject("FallbackVisual");
            fallback.transform.SetParent(root.transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(fallback.transform, false);
            body.transform.localScale = new Vector3(1.92f, 0.68f, 4.45f);
            body.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            var paint = new Material(lit) { color = new Color(1f, 0.24f, 0.12f) };
            paint.SetFloat("_Metallic", 0.72f);
            paint.SetFloat("_Smoothness", 0.92f);
            body.GetComponent<Renderer>().sharedMaterial = paint;

            var cabin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cabin.GetComponent<Collider>());
            cabin.transform.SetParent(fallback.transform, false);
            cabin.transform.localScale = new Vector3(1.56f, 0.50f, 2.05f);
            cabin.transform.localPosition = new Vector3(0f, 0.94f, -0.15f);
            var glass = new Material(lit) { color = new Color(0.06f, 0.10f, 0.18f) };
            glass.SetFloat("_Smoothness", 0.96f);
            cabin.GetComponent<Renderer>().sharedMaterial = glass;

            // Glowing tail-light strip
            var tailMat = new Material(lit) { color = Color.red };
            tailMat.EnableKeyword("_EMISSION");
            tailMat.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * 2.2f);
            var tailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(tailBar.GetComponent<Collider>());
            tailBar.transform.SetParent(root.transform, false);
            tailBar.transform.localScale = new Vector3(1.75f, 0.12f, 0.06f);
            tailBar.transform.localPosition = new Vector3(0f, 0.56f, -2.24f);
            tailBar.GetComponent<Renderer>().sharedMaterial = tailMat;

            // Real GLB model container
            var modelHolder = new GameObject("GLBModelHolder");
            modelHolder.transform.SetParent(root.transform, false);

            loader = root.AddComponent<CarVisualLoader>();
            loader.fallbackVisualRoot = fallback;
            loader.modelContainer = modelHolder.transform;

            var ctrl = root.AddComponent<ApexCarController>();
            ctrl.tailLightMat = tailMat;

            ctrl.wheelFL = MakeWheel(root.transform, fallback.transform, "FL", new Vector3(-0.92f, 0.36f, 1.42f), out ctrl.meshFL);
            ctrl.wheelFR = MakeWheel(root.transform, fallback.transform, "FR", new Vector3(0.92f, 0.36f, 1.42f), out ctrl.meshFR);
            ctrl.wheelRL = MakeWheel(root.transform, fallback.transform, "RL", new Vector3(-0.92f, 0.36f, -1.42f), out ctrl.meshRL);
            ctrl.wheelRR = MakeWheel(root.transform, fallback.transform, "RR", new Vector3(0.92f, 0.36f, -1.42f), out ctrl.meshRR);

            // Particle VFX: Drift Smoke, Nitro Flames, Crash Sparks
            ctrl.driftSmokeL = CreateParticle(root.transform, "SmokeL", new Vector3(-0.88f, 0.15f, -1.55f), new Color(0.85f, 0.88f, 0.92f, 0.45f), 0.7f, 24f, 1.8f);
            ctrl.driftSmokeR = CreateParticle(root.transform, "SmokeR", new Vector3(0.88f, 0.15f, -1.55f), new Color(0.85f, 0.88f, 0.92f, 0.45f), 0.7f, 24f, 1.8f);
            ctrl.nitroFlameL = CreateParticle(root.transform, "NitroL", new Vector3(-0.42f, 0.34f, -2.28f), new Color(0.20f, 0.85f, 1f, 0.9f), 0.25f, 45f, 8.5f);
            ctrl.nitroFlameR = CreateParticle(root.transform, "NitroR", new Vector3(0.42f, 0.34f, -2.28f), new Color(0.68f, 0.30f, 1f, 0.9f), 0.25f, 45f, 8.5f);
            ctrl.crashSparks = CreateParticle(root.transform, "Sparks", new Vector3(0f, 0.5f, 1.5f), new Color(1f, 0.78f, 0.22f, 1f), 0.35f, 0f, 11f);

            return ctrl;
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
            main.startSize = rate > 30f ? 0.28f : 0.65f;
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = rate;
            em.enabled = false;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (pShader != null)
            {
                var pMat = new Material(pShader) { color = col };
                rend.sharedMaterial = pMat;
            }
            return ps;
        }

        private WheelCollider MakeWheel(Transform physicsParent, Transform visualParent, string id, Vector3 pos, out Transform visual)
        {
            var colGo = new GameObject("WheelCol_" + id);
            colGo.transform.SetParent(physicsParent, false);
            colGo.transform.localPosition = pos;
            var wc = colGo.AddComponent<WheelCollider>();
            wc.radius = 0.36f;
            wc.suspensionDistance = 0.18f;
            wc.mass = 22f;

            var spring = wc.suspensionSpring;
            spring.spring = 40000f;
            spring.damper = 4800f;
            spring.targetPosition = 0.5f;
            wc.suspensionSpring = spring;

            var fwd = wc.forwardFriction;
            fwd.stiffness = 2.2f;
            wc.forwardFriction = fwd;

            var side = wc.sidewaysFriction;
            side.stiffness = 2.35f;
            wc.sidewaysFriction = side;

            var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(meshGo.GetComponent<Collider>());
            meshGo.transform.localScale = new Vector3(0.72f, 0.16f, 0.72f);
            meshGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            meshGo.GetComponent<Renderer>().sharedMaterial = new Material(lit) { color = new Color(0.09f, 0.09f, 0.11f) };

            var holder = new GameObject("WheelVisual_" + id).transform;
            holder.SetParent(visualParent, false);
            meshGo.transform.SetParent(holder, false);
            visual = holder;

            return wc;
        }
    }
}
