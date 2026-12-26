using System;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

namespace ApexDrive
{
    public class CarVisualLoader : MonoBehaviour
    {
        public GameObject fallbackVisualRoot;
        public Transform modelContainer;

        public readonly string[] carFiles =
        {
            "cars/2021_redbull_rb16b.glb",
            "cars/city_muscle.glb",
            "cars/city_coupe.glb",
            "cars/police_car.glb",
            "cars/city_suv.glb",
            "cars/city_sedan.glb"
        };

        public readonly string[] carNames =
        {
            "RB16B FORMULA",
            "APEX MUSCLE",
            "KURO COUPE",
            "INTERCEPTOR",
            "TITAN SUV",
            "STREET SEDAN"
        };

        public int CurrentIndex { get; private set; }
        public string CurrentName => carNames[CurrentIndex];

        private GameObject activeModel;
        private bool isLoading;

        public async void LoadCarByIndex(int index)
        {
            if (isLoading) return;
            CurrentIndex = (index % carFiles.Length + carFiles.Length) % carFiles.Length;
            await LoadGlbAsync(carFiles[CurrentIndex]);
        }

        public void NextCar()
        {
            LoadCarByIndex(CurrentIndex + 1);
        }

        private async Task LoadGlbAsync(string relativePath)
        {
            isLoading = true;
            try
            {
                string fullPath = Path.Combine(Application.streamingAssetsPath, "Models", relativePath);
                string uri = fullPath.Contains("://") ? fullPath : "file://" + fullPath;

                var gltf = new GltfImport();
                bool ok = await gltf.Load(uri);
                if (!ok)
                {
                    if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(true);
                    isLoading = false;
                    return;
                }

                if (activeModel != null) Destroy(activeModel);
                activeModel = new GameObject("LoadedCarGLB");
                activeModel.transform.SetParent(modelContainer != null ? modelContainer : transform, false);

                bool instantiated = await gltf.InstantiateMainSceneAsync(activeModel.transform);
                if (instantiated)
                {
                    NormalizeBounds(activeModel, 4.55f);
                    if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(false);
                }
                else
                {
                    Destroy(activeModel);
                    if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(true);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("GLB load fallback: " + ex.Message);
                if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(true);
            }
            finally
            {
                isLoading = false;
            }
        }

        private void NormalizeBounds(GameObject root, float targetLength)
        {
            var renderers = root.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            // Auto-rotate 90 deg if car faces sideways
            if (b.size.x > b.size.z * 1.15f)
            {
                root.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            }

            float maxLen = Mathf.Max(0.1f, b.size.z);
            float scale = targetLength / maxLen;
            root.transform.localScale = Vector3.one * scale;

            // Recompute bounds and sit flush on wheel contact plane
            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            Vector3 localCenter = root.transform.parent.InverseTransformPoint(b.center);
            Vector3 localMin = root.transform.parent.InverseTransformPoint(b.min);
            root.transform.localPosition -= new Vector3(localCenter.x, localMin.y - 0.05f, localCenter.z);
        }
    }
}
