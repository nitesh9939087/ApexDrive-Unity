using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public class CarVisualLoader : MonoBehaviour
    {
        public GameObject fallbackVisualRoot;
        public Transform modelContainer;
        public Light underglowLight;

        public int CurrentIndex { get; private set; }
        public CarSpec CurrentSpec => CarCatalog.Cars[CurrentIndex];

        private GameObject activeModel;
        private readonly List<Transform> wheels = new List<Transform>();

        public void LoadCarByIndex(int index)
        {
            int count = CarCatalog.Cars.Length;
            CurrentIndex = (index % count + count) % count;
            if (activeModel != null) Destroy(activeModel);
            wheels.Clear();

            CarSpec spec = CarCatalog.Cars[CurrentIndex];
            int paintIdx = SaveSystem.SelectedPaint;
            if (underglowLight != null)
                underglowLight.color = paintIdx > 0 ? ModelUtils.PaintColors[paintIdx % ModelUtils.PaintColors.Length] : spec.color;

            Transform parent = modelContainer != null ? modelContainer : transform;

            if (spec.rallyIndex < 0)
            {
                GameObject fPrefab = Resources.Load<GameObject>("Models/cars/2021_redbull_rb16b");
                if (fPrefab == null) fPrefab = Resources.Load<GameObject>("Models/cars/2021_redbull_rb16b_plain");
                if (fPrefab != null)
                {
                    activeModel = Instantiate(fPrefab, parent);
                    StripColliders(activeModel);
                    ModelUtils.ApplyRB16BLivery(activeModel);
                    if (paintIdx > 0) ModelUtils.ApplyCustomPaint(activeModel, paintIdx);
                    ModelUtils.NormalizeModel(activeModel, spec.length, false, 0f);
                    ModelUtils.FindWheels(activeModel, wheels);
                    if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(false);
                    return;
                }
            }
            else
            {
                GameObject rPrefab = Resources.Load<GameObject>("Models/cars/rally_cars_arcade");
                if (rPrefab != null)
                {
                    activeModel = Instantiate(rPrefab, parent);
                    StripColliders(activeModel);

                    Transform rallyGroup = FindChildRecursive(activeModel.transform, "Rally_Cars");
                    if (rallyGroup != null && rallyGroup.childCount > 0)
                    {
                        int pick = Mathf.Clamp(spec.rallyIndex, 0, rallyGroup.childCount - 1);
                        for (int i = 0; i < rallyGroup.childCount; i++)
                            rallyGroup.GetChild(i).gameObject.SetActive(i == pick);

                        Transform chosen = rallyGroup.GetChild(pick);
                        ModelUtils.EnsureVisibleMaterials(chosen.gameObject);
                        if (paintIdx > 0) ModelUtils.ApplyCustomPaint(chosen.gameObject, paintIdx);
                        ModelUtils.NormalizeModel(activeModel, spec.length, false, 0f);
                        ModelUtils.FindWheels(chosen.gameObject, wheels);
                        if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(false);
                        return;
                    }
                    Destroy(activeModel);
                }
            }

            GameObject fb = Resources.Load<GameObject>("Models/cars/city_muscle");
            if (fb != null)
            {
                activeModel = Instantiate(fb, parent);
                StripColliders(activeModel);
                ModelUtils.EnsureVisibleMaterials(activeModel);
                if (paintIdx > 0) ModelUtils.ApplyCustomPaint(activeModel, paintIdx);
                ModelUtils.NormalizeModel(activeModel, spec.length, false, 0f);
                if (fallbackVisualRoot != null) fallbackVisualRoot.SetActive(false);
            }
            else if (fallbackVisualRoot != null)
            {
                fallbackVisualRoot.SetActive(true);
            }
        }

        public void CyclePaint()
        {
            SaveSystem.SelectedPaint = (SaveSystem.SelectedPaint + 1) % ModelUtils.PaintNames.Length;
            LoadCarByIndex(CurrentIndex);
        }

        public void SpinWheels(float speedKmh, float dt)
        {
            if (wheels.Count == 0) return;
            float degPerSec = (speedKmh / 3.6f) * 200f;
            foreach (var w in wheels)
            {
                if (w != null) w.Rotate(degPerSec * dt, 0f, 0f, Space.Self);
            }
        }

        private void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        }

        private Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        public void NextCar() => LoadCarByIndex(CurrentIndex + 1);
        public void PrevCar() => LoadCarByIndex(CurrentIndex - 1);
    }
}
