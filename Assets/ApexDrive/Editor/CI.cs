using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ApexDrive.Build
{
    public static class CI
    {
        const string ScenePath = "Assets/ApexDrive/Main.unity";

        static void Prepare()
        {
            Directory.CreateDirectory("Assets/ApexDrive/Settings");
            const string rp = "Assets/ApexDrive/Settings/URP.asset", rr = "Assets/ApexDrive/Settings/Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rp);
            if (urp == null)
            {
                var data = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(data, rr);
                ResourceReloader.ReloadAllNullIn(data, UniversalRenderPipelineAsset.packagePath);
                urp = UniversalRenderPipelineAsset.Create(data);
                AssetDatabase.CreateAsset(urp, rp);
            }
            GraphicsSettings.defaultRenderPipeline = urp;
            QualitySettings.renderPipeline = urp;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Apex";
            PlayerSettings.productName = "Apex Drive";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.apexdrive.game");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera", typeof(Camera)); cam.tag = "MainCamera"; cam.transform.position = new Vector3(0, 2, -6); cam.transform.LookAt(Vector3.up * .5f);
            cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var sun = new GameObject("Sun", typeof(Light)); var l = sun.GetComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft; l.intensity = 2; sun.transform.rotation = Quaternion.Euler(40, 30, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.transform.position = Vector3.up;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.red }; AssetDatabase.CreateAsset(mat, "Assets/ApexDrive/Settings/Test.mat");
            box.GetComponent<Renderer>().sharedMaterial = mat; floor.GetComponent<Renderer>().sharedMaterial = new Material(mat) { color = Color.gray };
            new GameObject("Smoke", typeof(Smoke));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void Pictures()
        {
            Prepare();
            Debug.Log("CI graphics: " + SystemInfo.graphicsDeviceName + " | " + SystemInfo.graphicsDeviceType + " | " + SystemInfo.graphicsDeviceVersion);
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Smoke.Out = Path.GetFullPath("ci-out");
            EditorApplication.EnterPlaymode();
        }

        public static void Apk()
        {
            Prepare();
            Directory.CreateDirectory("build/Android");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "build/Android/ApexDrive.apk", target = BuildTarget.Android });
            Debug.Log("CI build: " + report.summary.result + " " + report.summary.totalSize);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
