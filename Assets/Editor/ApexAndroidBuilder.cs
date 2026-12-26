using System.IO;
using UnityEditor;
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

        // 1. Create and assign a real URP Render Pipeline Asset (HDR + MSAA 4x + Soft Shadows)
        string urpPath = "Assets/Settings/ApexURPAsset.asset";
        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
        if (urpAsset == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, "Assets/Settings/ApexURPRenderer.asset");
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = 4;
            urpAsset.shadowDistance = 95f;
            urpAsset.renderScale = 1.0f;
            AssetDatabase.CreateAsset(urpAsset, urpPath);
            AssetDatabase.SaveAssets();
        }
        GraphicsSettings.defaultRenderPipeline = urpAsset;
        QualitySettings.renderPipeline = urpAsset;

        // 2. Ensure Traffic tag exists
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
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

        // 3. Create MainScene with GameBootstrap
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var boot = new GameObject("ApexDriveBootstrap");
        boot.AddComponent<ApexDrive.GameBootstrap>();
        string scenePath = "Assets/Scenes/MainScene.unity";
        EditorSceneManager.SaveScene(scene, scenePath);

        // 4. Configure Android PlayerSettings (ARM64 IL2CPP + Vulkan/GLES3)
        PlayerSettings.companyName = "Novelxplin";
        PlayerSettings.productName = "Apex Drive Pro";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.novelxplin.apexdrive");
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;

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
}
