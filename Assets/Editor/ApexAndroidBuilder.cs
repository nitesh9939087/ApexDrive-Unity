using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ApexAndroidBuilder
{
    public static void BuildAndroid()
    {
        Directory.CreateDirectory("Assets/Settings");
        Directory.CreateDirectory("Assets/Scenes");
        Directory.CreateDirectory("Assets/Resources/Materials");

        // 1. Create and assign a real URP Render Pipeline Asset (HDR + MSAA 4x + Soft Shadows + PostProcessData)
        string urpPath = "Assets/Settings/ApexURPAsset.asset";
        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
        if (urpAsset == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            var postData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (postData != null)
            {
                var so = new SerializedObject(rendererData);
                var prop = so.FindProperty("postProcessData");
                if (prop != null)
                {
                    prop.objectReferenceValue = postData;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            AssetDatabase.CreateAsset(rendererData, "Assets/Settings/ApexURPRenderer.asset");

            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = 4;
            urpAsset.shadowDistance = 95f;
            urpAsset.renderScale = 1.0f;
            AssetDatabase.CreateAsset(urpAsset, urpPath);
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(urpAsset);
        }
        GraphicsSettings.defaultRenderPipeline = urpAsset;
        QualitySettings.renderPipeline = urpAsset;

        // 2. Save template Materials in Resources/Materials so Android NEVER strips URP/Lit, Particles, or Skybox/Panoramic shaders
        SaveTemplateMaterial("Assets/Resources/Materials/URPLitTemplate.mat", "Universal Render Pipeline/Lit", "Standard");
        SaveTemplateMaterial("Assets/Resources/Materials/URPParticleTemplate.mat", "Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit");
        SaveTemplateMaterial("Assets/Resources/Materials/SkyPanoramic.mat", "Skybox/Panoramic", "Skybox/Procedural");

        // 3. Ensure Traffic tag exists safely
        var tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (tagAssets != null && tagAssets.Length > 0)
        {
            SerializedObject tagManager = new SerializedObject(tagAssets[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");
            bool hasTraffic = false;
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue == "Traffic") { hasTraffic = true; break; }
            }
            if (!hasTraffic)
            {
                tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = "Traffic";
                tagManager.ApplyModifiedProperties();
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 4. Create MainScene with GameBootstrap
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var boot = new GameObject("ApexDriveBootstrap");
        boot.AddComponent<ApexDrive.GameBootstrap>();
        string scenePath = "Assets/Scenes/MainScene.unity";
        EditorSceneManager.SaveScene(scene, scenePath);

        // 5. Configure Android PlayerSettings (Unity 6 NamedBuildTarget + ARM64 IL2CPP + Linear ColorSpace + Debug Keystore)
        PlayerSettings.companyName = "Novelxplin";
        PlayerSettings.productName = "Apex Drive Pro";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.novelxplin.apexdrive");
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.useCustomKeystore = false;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

        Directory.CreateDirectory("build/Android");
        string apkPath = "build/Android/ApexDrive-Pro.apk";

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("Android APK build failed: " + report.summary.result);
            EditorApplication.Exit(1);
        }
        Debug.Log("Android APK built successfully: " + apkPath);
    }

    private static void SaveTemplateMaterial(string assetPath, string primaryShader, string fallbackShader)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null) return;
        Shader s = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader);
        if (s == null) return;
        var mat = new Material(s);
        AssetDatabase.CreateAsset(mat, assetPath);
    }
}
