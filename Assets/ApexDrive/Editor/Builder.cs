using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive.Build
{
    /// <summary>Puts the whole game together out of Assets/ApexDrive: settings, materials, scene. Menu "Apex Drive".</summary>
    public static class Builder
    {
        public const string Home = "Assets/ApexDrive/", Made = Home + "Made/", ScenePath = Home + "ApexDrive.unity";

        [MenuItem("Apex Drive/Build the scene")]
        public static void All()
        {
            Directory.CreateDirectory(Made); AssetDatabase.Refresh(); var film = Shader.Find("Hidden/Apex/Film"); Pipeline(film); Player(); var a = Assets(film); Scene(a); AssetDatabase.SaveAssets(); Debug.Log("Apex Drive: scene is ready");
        }

        static T Get<T>(string path) where T : UnityEngine.Object { var o = AssetDatabase.LoadAssetAtPath<T>(Home + path); if (!o) throw new FileNotFoundException(typeof(T).Name + " " + path); return o; }
        static T Keep<T>(string file, Func<T> make) where T : UnityEngine.Object { var o = AssetDatabase.LoadAssetAtPath<T>(Made + file); if (!o) { o = make(); AssetDatabase.CreateAsset(o, Made + file); } return o; }
        static void Set(SerializedObject o, string name, object v)
        {
            var p = o.FindProperty(name); if (p == null) { Debug.LogWarning("No setting " + name + " in " + o.targetObject.name); return; }
            switch (v) { case bool b: p.boolValue = b; break; case int i: if (p.propertyType == SerializedPropertyType.Enum) p.intValue = i; else p.intValue = i; break; case float f: p.floatValue = f; break; case Vector2 q: p.vector2Value = q; break; case UnityEngine.Object u: p.objectReferenceValue = u; break; }
        }

        // --- Graphics settings ------------------------------------------------------------------------
        static void Pipeline(Shader film)
        {
            var renderer = Keep("Renderer.asset", () => ScriptableObject.CreateInstance<UniversalRendererData>()); ResourceReloader.TryReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            var old = renderer.rendererFeatures.OfType<FilmFeature>().FirstOrDefault();
            if (!old)
            {
                old = ScriptableObject.CreateInstance<FilmFeature>(); old.name = "Film"; old.shader = film; AssetDatabase.AddObjectToAsset(old, renderer); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old, out string _, out long id); var so = new SerializedObject(renderer);
                var list = so.FindProperty("m_RendererFeatures"); list.arraySize = 1; list.GetArrayElementAtIndex(0).objectReferenceValue = old; var map = so.FindProperty("m_RendererFeatureMap"); map.arraySize = 1; map.GetArrayElementAtIndex(0).longValue = id; so.ApplyModifiedPropertiesWithoutUndo();
            }
            old.shader = film; EditorUtility.SetDirty(old); { var so = new SerializedObject(renderer); Set(so, "m_RenderingMode", 0); Set(so, "m_DepthPrimingMode", 0); Set(so, "m_IntermediateTextureMode", 0); so.ApplyModifiedPropertiesWithoutUndo(); }
            var urp = Keep("URP.asset", () => UniversalRenderPipelineAsset.Create(renderer)); var s = new SerializedObject(urp);
            Set(s, "m_RequireDepthTexture", false); Set(s, "m_RequireOpaqueTexture", false); Set(s, "m_SupportsHDR", true); Set(s, "m_HDRColorBufferPrecision", 0); Set(s, "m_MSAA", 4); Set(s, "m_RenderScale", 1f); Set(s, "m_UpscalingFilter", 1);
            Set(s, "m_MainLightRenderingMode", 1); Set(s, "m_MainLightShadowsSupported", true); Set(s, "m_MainLightShadowmapResolution", 2048); Set(s, "m_AdditionalLightsRenderingMode", 0); Set(s, "m_AdditionalLightShadowsSupported", false); Set(s, "m_ReflectionProbeBlending", false); Set(s, "m_ReflectionProbeAtlas", false);
            Set(s, "m_ShadowDistance", 110f); Set(s, "m_ShadowCascadeCount", 3); Set(s, "m_Cascade3Split", new Vector2(.11f, .36f)); Set(s, "m_CascadeBorder", .15f); Set(s, "m_ShadowDepthBias", 1f); Set(s, "m_ShadowNormalBias", .6f); Set(s, "m_SoftShadowsSupported", true); Set(s, "m_SoftShadowQuality", 1);
            Set(s, "m_UseSRPBatcher", true); Set(s, "m_MixedLightingSupported", false); Set(s, "m_SupportsLightCookies", false); Set(s, "m_SupportDataDrivenLensFlare", false); Set(s, "m_SupportScreenSpaceLensFlare", false); Set(s, "m_UseAdaptivePerformance", false); Set(s, "m_EnableLODCrossFade", false); Set(s, "m_VolumeFrameworkUpdateMode", 1); s.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = urp; int now = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = urp; QualitySettings.vSyncCount = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; QualitySettings.globalTextureMipmapLimit = 0; QualitySettings.lodBias = 1; } QualitySettings.SetQualityLevel(now, false);
        }

        static void Player()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.companyName = "Apex"; PlayerSettings.productName = "Apex Drive"; PlayerSettings.bundleVersion = "1.2"; PlayerSettings.Android.bundleVersionCode = Math.Max(1, Version()); PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.apexdrive.game");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP); PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release); PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26; PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation; PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true; PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false; PlayerSettings.statusBarHidden = true; PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.gcIncremental = true; PlayerSettings.enableFrameTimingStats = true; PlayerSettings.MTRendering = true; PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true); PlayerSettings.runInBackground = false; PlayerSettings.Android.optimizedFramePacing = true; PlayerSettings.SplashScreen.showUnityLogo = false; PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.backgroundColor = new Color(.02f, .025f, .035f);
            var t = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]); var step = t.FindProperty("Fixed Timestep"); if (step != null) { if (step.propertyType == SerializedPropertyType.Float) step.floatValue = .01f; else { var c = step.FindPropertyRelative("m_Count"); if (c != null) c.longValue = (long)(.01 * 141120000); } } Set(t, "Maximum Allowed Timestep", .06f); t.ApplyModifiedPropertiesWithoutUndo();
            Texture2D Look(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Home + "Icon/" + n + ".png"); var icon = Look("icon"); var back = Look("icon_back"); var front = Look("icon_front");
            if (icon)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                // Two layers for launchers that cut icons round, one picture for all others.
                if (back && front) foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android)) { var all = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind); foreach (var one in all) if (one.maxLayerCount > 1) one.SetTextures(back, front); else one.SetTextures(icon); PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, all); }
            }
        }
        static int Version() { var n = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER"); return int.TryParse(n, out int v) ? v : 1; }

        // --- Materials and the list of everything -------------------------------------------------------
        static Texture Pic(string n) { foreach (var e in new[] { ".jpg", ".png" }) { var t = AssetDatabase.LoadAssetAtPath<Texture>(Home + "Textures/" + n + e); if (t) return t; } throw new FileNotFoundException(n); }
        static Material Mat(string name, string shader, params (string, object)[] set)
        {
            var s = Shader.Find("Apex/" + shader); if (!s) throw new Exception("No shader " + shader); var m = Keep(name + ".mat", () => new Material(s)); m.shader = s; m.shaderKeywords = Array.Empty<string>();
            foreach (var (k, v) in set) switch (v) { case Texture t: m.SetTexture(k, t); break; case float f: m.SetFloat(k, f); break; case int i: m.SetFloat(k, i); break; case Color c: m.SetColor(k, c); break; case Vector4 q: m.SetVector(k, q); break; case true: m.EnableKeyword(k); break; default: throw new Exception(name + " " + k); }
            EditorUtility.SetDirty(m); return m;
        }
        static Dictionary<string, Mesh> Shapes(string file) => AssetDatabase.LoadAllAssetsAtPath(Home + "World/" + file + ".apx").OfType<Mesh>().ToDictionary(m => m.name);
        static T[] Files<T>(string folder, string start) where T : UnityEngine.Object => AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { Home + folder }).Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileName(p).StartsWith(start)).OrderBy(p => p, StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<T>).ToArray();

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static GameAssets Assets(Shader film)
        {
            var a = Keep("Game.asset", () => ScriptableObject.CreateInstance<GameAssets>()); a.circuit = Get<TextAsset>("World/circuit.bytes"); a.skies = Get<TextAsset>("World/skies.bytes"); a.lane = Get<TextAsset>("World/lane.bytes"); a.plants = Get<TextAsset>("World/plants.json"); a.skyPictures = new[] { "golden", "night", "rain", "sunrise", "day" }.Select(n => (Texture2D)Pic("sky_" + n)).ToArray(); mats.Clear();
            a.sky = Mat("Sky", "Sky", ("_Main", Pic("sky_day"))); a.side = mats["side"] = Mat("Side", "Side", ("_Main", Pic("trackside"))); a.town = mats["town"] = Mat("Town", "Town", ("_Day", Pic("town_day")), ("_Lit", Pic("town_night"))); a.road = mats["road"] = Mat("Road", "Road", ("_Grain", Pic("asphalt_grain")), ("_Streaks", Pic("asphalt_streaks")), ("_Wide", Pic("asphalt_wide")), ("_Marks", Pic("asphalt_marks")));
            var marks = mats["marks"] = Mat("Marks", "Road", ("_Grain", Pic("asphalt_grain")), ("_Streaks", Pic("asphalt_streaks")), ("_Wide", Pic("asphalt_wide")), ("_Marks", Pic("asphalt_marks")), ("_IsMarks", 1), ("_Src", (int)BlendMode.SrcAlpha), ("_Dst", (int)BlendMode.OneMinusSrcAlpha), ("_Write", 0), ("APEX_MARKS", true)); marks.renderQueue = 2025;
            mats["sea"] = Mat("Sea", "Sea", ("_Waves", Pic("waves"))); mats["ground"] = Mat("Ground", "Ground", ("_Tiles", Pic("ground"))); mats["coast"] = Mat("Coast", "Coast", ("_Main", Pic("things"))); mats["stands"] = Mat("Stands", "Stands", ("_Main", Pic("stands"))); mats["lawn"] = Mat("Lawn", "Stands", ("_Main", Pic("lawn")), ("_Cull", 0)); mats["people"] = Mat("People", "Stands", ("_Main", Pic("crowd")), ("_Cut", .4f), ("_People", 1), ("_Cull", 0));
            mats["tunnel"] = Mat("Tunnel", "Tunnel", ("_Main", Pic("tunnel"))); mats["plants"] = Mat("Plants", "Plants", ("_Main", Pic("plants"))); a.palm = Mat("Palm", "Plants", ("_Main", Pic("plants")), ("_IsPalm", 1), ("APEX_PALM", true)); a.palm.enableInstancing = true;
            mats["net"] = Mat("Net", "Veil", ("_Main", Pic("net")), ("_Kind", 0), ("_Tint", new Color(.36f, .38f, .4f)), ("_KIND_NET", true)); mats["lace"] = Mat("Lace", "Veil", ("_Main", Pic("lace")), ("_Kind", 1), ("_KIND_LACE", true)); a.far = Mat("Far", "Veil", ("_Main", Pic("far_land")), ("_Edge", Pic("far_edge")), ("_Kind", 2), ("_KIND_FAR", true)); a.far.renderQueue = 2600;
            var car = new (string, object)[] { ("_Skin", Pic("car_skin_1")), ("_SkinInfo", Pic("car_skin_info")), ("_Parts", Pic("car_parts")), ("_PartsInfo", Pic("car_parts_info")), ("_Weave", Pic("weave")) };
            a.carBody = Mat("Car body", "Car", car); a.carWheel = Mat("Car wheel", "Car", car.Append(("_IsWheel", 1)).Append(("APEX_WHEEL", true)).ToArray()); a.carBodyClose = Mat("Car body close", "Car", car.Append(("_IsClose", 1)).Append(("APEX_CLOSE", true)).ToArray()); a.carWheelClose = Mat("Car wheel close", "Car", car.Append(("_IsWheel", 1)).Append(("APEX_WHEEL", true)).Append(("_IsClose", 1)).Append(("APEX_CLOSE", true)).ToArray());
            a.carGlass = Mat("Glass", "Glass"); a.shade = Mat("Shade", "Mark", ("_IsShade", 1), ("APEX_SHADE", true)); a.shade.renderQueue = 2028; a.skid = Mat("Skid", "Mark"); a.smoke = Mat("Smoke", "Fx", ("_Main", Pic("fx"))); a.glow = Mat("Glow", "Fx", ("_Main", Pic("fx")), ("_IsGlow", 1), ("_Dst", (int)BlendMode.One), ("APEX_GLOW", true)); a.ghost = Mat("Ghost", "Ghost"); a.film = film;
            a.skins = Enumerable.Range(1, 5).Select(i => (Texture2D)Pic("car_skin_" + i)).ToArray(); var c = Shapes("Car"); a.body = c["body"]; a.glass = c["glass"]; a.shadow = c["shadow"]; a.wheelFront = c["wheelFront"]; a.wheelRear = c["wheelRear"]; c = Shapes("CarFine"); a.fineBody = c["body"]; a.fineWheelFront = c["wheelFront"]; a.fineWheelRear = c["wheelRear"];
            c = Shapes("Rivals"); a.rivals = new[] { c["near"], c["mid"], c["far"] }; a.rival = Mat("Rival", "Rival", ("_Paint", Pic("rivals")), ("_Shape", Pic("rivals_n"))); c = Shapes("Plants"); a.palms = new[] { c["palm0"], c["palm1"] };
            a.city = Get<TextAsset>("World/city.bytes"); a.cityMap = (Texture2D)Pic("city_map"); var field = new Vector4(-1280, -960, 1f / 2592, 1f / 2176); var light = Pic("sf_light");
            a.cityHouse = Mat("City house", "Block", ("_Day", Pic("sf_day")), ("_Shape", Pic("sf_shape")), ("_Place", light), ("_Field", field), ("_Uv", new Vector4(128, -64)), ("_HOUSE", true)); a.cityHouse.enableInstancing = false; a.cityGround = Mat("City ground", "Street", ("_Main", Pic("sf_ground")), ("_Grain", Pic("asphalt_grain")), ("_Wide", Pic("asphalt_wide")), ("_Place", light), ("_Field", field), ("_Tone", new Vector4(1.7f, 1.65f, 1.6f, 1.05f)));
            a.cityThing = Mat("City thing", "Block", ("_Day", Pic("sf_things")), ("_Shape", Pic("sf_shape")), ("_Place", light), ("_Field", field), ("_Cull", 0)); a.cityThing.enableInstancing = true; a.cityLeaf = Mat("City leaf", "Block", ("_Day", Pic("sf_trees")), ("_Shape", Pic("sf_shape")), ("_Place", light), ("_Field", field), ("_Cull", 0), ("_Mask", 1), ("_Dim", 1.5f), ("_LEAVES", true)); a.cityLeaf.enableInstancing = true; a.cityLeaf.renderQueue = 2450; a.beacon = Mat("Beacon", "Beacon"); a.cityThings = Shapes("CityThings").Values.Where(m => !m.name.StartsWith("still")).ToArray();
            a.thing = Mat("Thing", "Thing", ("_Main", Pic("road_cars"))); a.thing.enableInstancing = true; c = Shapes("RoadCars"); a.roadBody = c["player"]; a.roadBodyFar = c["player_lo"]; a.roadWheel = c["wheel"]; a.traffic = Enumerable.Range(0, 12).Select(i => c["car " + i.ToString("00")]).ToArray(); a.trafficFar = Enumerable.Range(0, 12).Select(i => c["low " + i.ToString("00")]).ToArray(); a.street = Shapes("Street").Values.ToArray(); a.roadCar = Mat("Road car", "Thing", ("_Main", Pic("road_cars"))); a.roadCar.EnableKeyword("_ONE"); a.person = Mat("Person", "Thing", ("_Main", Pic("road_cars"))); a.person.enableInstancing = true; a.person.EnableKeyword("_PEOPLE"); a.people = Shapes("People").Values.ToArray();
            a.text = Get<Font>("Fonts/BarlowCondensed-Medium.ttf"); a.bold = Get<Font>("Fonts/BarlowCondensed-SemiBold.ttf"); a.title = Get<Font>("Fonts/BarlowCondensed-BoldItalic.ttf"); a.engineOn = Files<AudioClip>("Audio", "engine_on_"); a.engineOff = Files<AudioClip>("Audio", "engine_off_"); a.sounds = Files<AudioClip>("Audio", "").Where(s => !s.name.StartsWith("engine_")).ToArray();
            EditorUtility.SetDirty(a); return a;
        }

        // --- The scene ------------------------------------------------------------------------------------
        static readonly float[] RingSide = { -180, -170, -160, -150, -140, -130, -120, -110, -100, -90, -80, -70, -65, -60, -55, -50, -45, -40, -35, -30, -25, -20, -15, -10, -5, 0 };
        static readonly float[] RingU = { 0, .01556f, .03112f, .04668f, .06225f, .07781f, .09337f, .10893f, .12449f, .14005f, .15561f, .17117f, .17896f, .19604f, .21313f, .23022f, .24731f, .27539f, .30347f, .33154f, .35962f, .3877f, .41577f, .44385f, .47192f, .5f };
        static readonly float[] RingUp = { -1, -.02f, 0, .035f, .07f, .14f, .2126f, .32f, .44f, .57f, .7f, .96f, 1.28f, 2.2f, 6, 60 }, RingV = { 0, 0, .02535f, .0697f, .11395f, .20169f, .29092f, .41797f, .55084f, .68212f, .79959f, .88399f, .9619f, .98f, 1, 1 };

        static Mesh SkyRing() => Shape("Sky ring.asset", (v, u, t) =>
        {
            int n = RingSide.Length * 2 - 1; for (int j = 0; j < RingUp.Length; j++) for (int i = 0; i < n; i++) { bool right = i >= RingSide.Length; int k = right ? 2 * RingSide.Length - 2 - i : i; float a = (right ? -RingSide[k] : RingSide[k]) * Mathf.Deg2Rad; v.Add(new Vector3(Mathf.Sin(a), RingUp[j], Mathf.Cos(a))); u.Add(new Vector2(right ? 1 - RingU[k] : RingU[k], RingV[j])); if (i > 0 && j > 0) { int q = j * n + i, l = q - n; t.AddRange(new[] { l - 1, l, q, l - 1, q, q - 1 }); } }
        });
        // The picture shows one half of the horizon: mountains at the left, islands at the right. The other half is its mirror.
        static Mesh FarLand() => Shape("Far land.asset", (v, u, t) =>
        {
            const int cols = 128; const float r = 2600, line = 224f / 512; for (int j = 0; j < 2; j++) for (int i = 0; i <= cols; i++) { float a = (i / (float)cols * 360 - 150) * Mathf.Deg2Rad, high = j == 0 ? .04f : 14.3f; v.Add(new Vector3(Mathf.Sin(a) * r, Mathf.Tan(high * Mathf.Deg2Rad) * r, Mathf.Cos(a) * r)); u.Add(new Vector2(i / (float)cols * 2, line + high * 20 / 512)); if (i > 0 && j > 0) { int q = cols + 1 + i, l = i; t.AddRange(new[] { l - 1, q, l, l - 1, q - 1, q }); } }
        });
        static Mesh Shape(string file, Action<List<Vector3>, List<Vector2>, List<int>> fill)
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); fill(v, u, t); var m = Keep(file, () => new Mesh()); m.Clear(); m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); var n = new Vector3[v.Count]; for (int i = 0; i < n.Length; i++) n[i] = Vector3.up; m.SetNormals(n); m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000); EditorUtility.SetDirty(m); return m;
        }

        static Renderer Put(Transform to, Mesh m, Material mat, bool shadow)
        {
            var o = new GameObject(m.name, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(to, false); o.GetComponent<MeshFilter>().sharedMesh = m; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.allowOcclusionWhenDynamic = false; return r;
        }

        static void Scene(GameAssets a)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black; RenderSettings.fog = false; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.reflectionIntensity = 0; Lightmapping.lightingSettings = Keep("Light.lighting", () => new LightingSettings { bakedGI = false, realtimeGI = false });
            var world = new GameObject("World"); world.SetActive(false); var view = world.AddComponent<WorldView>(); view.assets = a; var light = world.AddComponent<WorldLight>(); light.assets = a;
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>(); sun.transform.SetParent(world.transform); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1; sun.shadowBias = 1; light.sun = sun; RenderSettings.sun = sun; sun.gameObject.AddComponent<UniversalAdditionalLightData>().usePipelineSettings = true;
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(world.transform, false); return g; }
            var near = new List<Renderer>(); var mid = new List<Renderer>(); var net = new List<Renderer>(); var people = new List<Renderer>(); var plants = new List<Renderer>(); var big = new List<Renderer>(); var fine = new SortedDictionary<int, Renderer>(); var plain = new SortedDictionary<int, Renderer>();
            foreach (var file in new[] { "Road", "Ground", "Roadside", "Stands", "Town", "Coast", "Plants" })
            {
                var g = Group(file); foreach (var kv in Shapes(file).OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    string n = kv.Key; var m = kv.Value; if (n.StartsWith("palm")) continue; var w = n.Split(' '); string kind = w[0];
                    if (kind.StartsWith("nearSide")) near.Add(Put(g, m, mats["side"], true)); else if (kind.StartsWith("midSide")) mid.Add(Put(g, m, mats["side"], true)); else if (kind.StartsWith("farSide")) big.Add(Put(g, m, mats["side"], true)); else if (kind == "net") net.Add(Put(g, m, mats["net"], false)); else if (kind == "lace") net.Add(Put(g, m, mats["lace"], false));
                    else if (kind.StartsWith("people")) people.Add(Put(g, m, mats["people"], false)); else if (kind.StartsWith("stands")) big.Add(Put(g, m, mats["stands"], true)); else if (kind.StartsWith("lawn")) big.Add(Put(g, m, mats["lawn"], false)); else if (kind.StartsWith("tunnel")) big.Add(Put(g, m, mats["tunnel"], true));
                    else if (kind == "coast_hi") fine[int.Parse(w[1])] = Put(g, m, mats["coast"], true); else if (kind == "coast_lo") plain[int.Parse(w[1])] = Put(g, m, mats["coast"], false); else if (kind == "plants") plants.Add(Put(g, m, mats["plants"], true)); else if (kind == "marks") big.Add(Put(g, m, mats["marks"], false)); else if (kind == "sea") big.Add(Put(g, m, mats["sea"], false)); else if (kind == "road") big.Add(Put(g, m, mats["road"], false)); else if (kind == "ground") big.Add(Put(g, m, mats["ground"], false)); else if (kind == "town") big.Add(Put(g, m, mats["town"], true)); else throw new Exception("What is " + n + "?");
                }
            }
            // San Francisco, asleep until FREE DRIVE. Every house stands there twice: with deep windows and flat.
            var town = new GameObject("City"); town.SetActive(false); town.transform.SetParent(world.transform, false); var streets = town.AddComponent<CityView>(); streets.assets = a; var list = Get<TextAsset>("World/houses.bytes").bytes; int many = BitConverter.ToInt32(list, 0); var houses = Shapes("Houses"); var deep = new Renderer[many]; var flat = new Renderer[many];
            for (int i = 0; i < many; i++)
            {
                int o = 4 + i * 52, kind = BitConverter.ToInt32(list, o); float V(int k) => BitConverter.ToSingle(list, o + 4 + k * 4); var m = Matrix4x4.identity; for (int r = 0; r < 3; r++) { for (int c = 0; c < 3; c++) m[r, c] = V(r * 3 + c); m[r, 3] = V(9 + r); }
                Renderer House(string name, bool dark) { var r = Put(town.transform, houses[name + " " + kind.ToString("000")], a.cityHouse, dark); r.transform.SetPositionAndRotation(m.GetPosition(), m.rotation); r.transform.localScale = m.lossyScale; return r; } deep[i] = House("fine", false); flat[i] = House("flat", true);
            }
            streets.fine = deep; streets.flat = flat; streets.ground = Shapes("CityGround").OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => Put(town.transform, k.Value, a.cityGround, false)).ToArray(); streets.still = Shapes("CityThings").Where(k => k.Key.StartsWith("still")).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => Put(town.transform, k.Value, a.cityThing, true)).ToArray();
            var bay = Put(town.transform, Shapes("CitySea")["sea"], mats["sea"], false); streets.sea = new[] { bay }; view.parts = new[] { "Road", "Ground", "Roadside", "Stands", "Town", "Coast", "Plants" }.Select(n => world.transform.Find(n)).ToArray();
            view.near = near.ToArray(); view.mid = mid.ToArray(); view.net = net.ToArray(); view.people = people.ToArray(); view.plants = plants.ToArray(); view.large = big.ToArray(); view.coastFine = fine.Values.ToArray(); view.coastPlain = fine.Keys.Select(k => plain.TryGetValue(k, out var r) ? r : null).ToArray(); foreach (var k in plain.Keys.Where(k => !fine.ContainsKey(k))) Debug.Log("Coast only plain: " + k);
            view.sky = light.skyRing = Put(world.transform, SkyRing(), a.sky, false).transform; view.sky.name = "Sky"; view.farLand = Put(world.transform, FarLand(), a.far, false).transform; view.farLand.name = "Far land"; view.sky.GetComponent<Renderer>().allowOcclusionWhenDynamic = false;
            var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>(); cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = .12f; cam.farClipPlane = 4200; cam.fieldOfView = 54; cam.allowMSAA = true; cam.allowHDR = true; cam.useOcclusionCulling = false; var extra = cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); extra.renderPostProcessing = false; extra.antialiasing = AntialiasingMode.None; extra.requiresColorOption = CameraOverrideOption.Off; extra.requiresDepthOption = CameraOverrideOption.Off; extra.allowHDROutput = false; cam.transform.position = new Vector3(0, 2.4f, 180);
            world.SetActive(true); var game = new GameObject("Game"); game.SetActive(false); var g2 = game.AddComponent<Game>(); g2.assets = a; g2.light_ = light; g2.view = view; g2.cityView = streets; g2.cam = cam; game.SetActive(true);
            EditorSceneManager.SaveScene(scene, ScenePath); streets.hides = Hide(town, flat); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>Works out what the houses hide, so that the phone does not draw the streets behind them.</summary>
        static bool Hide(GameObject town, Renderer[] houses)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); var own = new Mesh[houses.Length]; var plain = new Dictionary<Mesh, Mesh>(); town.SetActive(true); bool good = false; string baked = ScenePath.Substring(0, ScenePath.Length - 6) + "/OcclusionCullingData.asset";
            try
            {
                // The baker wants ordinary points; ours are packed.
                for (int i = 0; i < houses.Length; i++) { var f = houses[i].GetComponent<MeshFilter>(); var m = own[i] = f.sharedMesh; if (!plain.TryGetValue(m, out var q)) { plain[m] = q = new Mesh { name = m.name, indexFormat = m.indexFormat }; q.vertices = m.vertices; q.triangles = m.triangles; q.RecalculateBounds(); } f.sharedMesh = q; GameObjectUtility.SetStaticEditorFlags(houses[i].gameObject, StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic); }
                StaticOcclusionCulling.smallestOccluder = 9; StaticOcclusionCulling.smallestHole = .6f; StaticOcclusionCulling.backfaceThreshold = 100; StaticOcclusionCulling.Compute(); good = File.Exists(baked);
            }
            catch (Exception e) { Debug.Log("No hiding: " + e.Message); }
            for (int i = 0; i < houses.Length; i++) if (own[i]) houses[i].GetComponent<MeshFilter>().sharedMesh = own[i]; foreach (var q in plain.Values) UnityEngine.Object.DestroyImmediate(q); town.SetActive(false); Debug.Log("Houses hide what is behind them: " + good + ", " + (good ? new FileInfo(baked).Length / 1024 : 0) + " kB, " + clock.Elapsed.TotalSeconds.ToString("0") + " s"); return good;
        }
    }
}
