using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public static class ModelUtils
    {
        public static Bounds ComputeLocalBounds(Transform root, MeshFilter[] filters)
        {
            Bounds total = new Bounds();
            bool hasAny = false;
            Matrix4x4 rootInv = root.worldToLocalMatrix;

            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;

                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 pt = toRoot.MultiplyPoint3x4(c + new Vector3(e.x * ix, e.y * iy, e.z * iz));
                    if (!hasAny) { total = new Bounds(pt, Vector3.zero); hasAny = true; }
                    else total.Encapsulate(pt);
                }
            }
            return total;
        }

        public static void NormalizeModel(GameObject instance, float targetSize, bool isBuilding = false, float extraYaw = 0f)
        {
            if (instance == null) return;
            var filters = instance.GetComponentsInChildren<MeshFilter>(false);
            if (filters.Length == 0) return;

            Transform t = instance.transform;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.Euler(0f, extraYaw, 0f);
            t.localScale = Vector3.one;

            Transform space = t.parent != null ? t.parent : t;
            Bounds b = ComputeLocalBounds(space, filters);
            if (b.size.sqrMagnitude < 0.0001f) return;

            if (!isBuilding && b.size.x > b.size.z * 1.12f)
            {
                t.localRotation = Quaternion.Euler(0f, extraYaw + 90f, 0f);
                b = ComputeLocalBounds(space, filters);
            }

            float refDim = isBuilding ? Mathf.Max(0.1f, b.size.y) : Mathf.Max(0.1f, b.size.z);
            float scale = targetSize / refDim;
            t.localScale = Vector3.one * scale;

            b = ComputeLocalBounds(space, filters);
            t.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        public static Material MakeLitMaterial(Color color, float metallic = 0.25f, float smoothness = 0.55f)
        {
            Material tpl = Resources.Load<Material>("Materials/URPLitTemplate");
            Material mat = tpl != null
                ? new Material(tpl)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        public static Material MakeEmissiveMaterial(Color baseColor, Color emissionColor)
        {
            Material mat = MakeLitMaterial(baseColor, 0.1f, 0.85f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            return mat;
        }

        public static void EnsureVisibleMaterials(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Material litTpl = Resources.Load<Material>("Materials/URPLitTemplate");
            Shader fallbackShader = litTpl != null ? litTpl.shader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].shader == null || mats[i].shader.name.Contains("Error"))
                    {
                        var fixedMat = new Material(fallbackShader);
                        fixedMat.color = new Color(0.85f, 0.22f, 0.14f);
                        mats[i] = fixedMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static void ApplyRB16BLivery(GameObject root)
        {
            Texture2D skinTex = Resources.Load<Texture2D>("Models/cars/rb16b_skin");
            Texture2D partsTex = Resources.Load<Texture2D>("Models/cars/rb16b_parts");

            Material skinMat = MakeLitMaterial(Color.white, 0.35f, 0.88f);
            if (skinTex != null) skinMat.SetTexture("_BaseMap", skinTex);

            Material partsMat = MakeLitMaterial(Color.white, 0.55f, 0.72f);
            if (partsTex != null) partsMat.SetTexture("_BaseMap", partsTex);

            Material lightMat = MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 4.5f);
            Material glassMat = MakeLitMaterial(new Color(0.04f, 0.06f, 0.10f), 0.2f, 0.96f);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("shadow")) { r.enabled = false; continue; }

                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string mn = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    if (mn.Contains("skin") || n.Contains("skin")) mats[i] = skinMat;
                    else if (mn.Contains("rear_light") || n.Contains("light")) mats[i] = lightMat;
                    else if (mn.Contains("glass") || n.Contains("glass")) mats[i] = glassMat;
                    else mats[i] = partsMat;
                }
                r.sharedMaterials = mats;
            }
        }

        public static void FindWheels(GameObject root, List<Transform> outWheels)
        {
            outWheels.Clear();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (n == "wheel_fl" || n == "wheel_fr" || n == "wheel_rl" || n == "wheel_rr")
                    outWheels.Add(t);
            }
        }
    }
}
