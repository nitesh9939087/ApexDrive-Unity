using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    public static class ModelUtils
    {
        private static readonly Dictionary<Material, Material> ConvertedCache = new Dictionary<Material, Material>();
        private static Material cachedLitTemplate;

        public static readonly string[] PaintNames =
        {
            "STOCK", "CRIMSON", "CYBER CYAN", "GOLD CHROME", "NEON PURPLE", "EMERALD", "STEALTH"
        };

        public static readonly Color[] PaintColors =
        {
            Color.white,
            new Color(0.95f, 0.12f, 0.16f, 1f),
            new Color(0.08f, 0.86f, 1.00f, 1f),
            new Color(1.00f, 0.78f, 0.22f, 1f),
            new Color(0.76f, 0.18f, 1.00f, 1f),
            new Color(0.10f, 0.88f, 0.42f, 1f),
            new Color(0.12f, 0.13f, 0.16f, 1f)
        };

        private static Material GetLitTemplate()
        {
            if (cachedLitTemplate == null)
                cachedLitTemplate = Resources.Load<Material>("Materials/URPLitTemplate");
            return cachedLitTemplate;
        }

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
            Material tpl = GetLitTemplate();
            Material mat = tpl != null
                ? new Material(tpl)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            color.a = 1f;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        public static Material MakeEmissiveMaterial(Color baseColor, Color emissionColor)
        {
            Material mat = MakeLitMaterial(baseColor, 0.1f, 0.88f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            return mat;
        }

        private static Texture FindTexture(Material m, params string[] names)
        {
            if (m == null) return null;
            foreach (var n in names)
            {
                if (m.HasProperty(n))
                {
                    Texture t = m.GetTexture(n);
                    if (t != null) return t;
                }
            }
            return m.mainTexture;
        }

        private static Color FindColor(Material m, Color fallback, params string[] names)
        {
            if (m == null) return fallback;
            foreach (var n in names)
            {
                if (m.HasProperty(n))
                {
                    Color c = m.GetColor(n);
                    c.a = 1f;
                    return c;
                }
            }
            return fallback;
        }

        private static float FindFloat(Material m, float fallback, params string[] names)
        {
            if (m == null) return fallback;
            foreach (var n in names)
            {
                if (m.HasProperty(n)) return m.GetFloat(n);
            }
            return fallback;
        }

        private static Material ConvertToURPLit(Material src)
        {
            if (src != null && src.shader != null && src.shader.name == "Universal Render Pipeline/Lit")
                return src;

            if (src != null && ConvertedCache.TryGetValue(src, out Material cached) && cached != null)
                return cached;

            string matName = src != null && !string.IsNullOrEmpty(src.name) ? src.name.ToLowerInvariant() : "";
            Texture baseTex = FindTexture(src, "baseColorTexture", "_BaseMap", "_MainTex");
            Texture normTex = FindTexture(src, "normalTexture", "_BumpMap");
            Color baseCol = FindColor(src, baseTex != null ? Color.white : new Color(0.82f, 0.22f, 0.15f),
                "baseColorFactor", "_BaseColor", "_Color");

            if (baseTex != null && (baseCol.r + baseCol.g + baseCol.b) < 0.05f)
                baseCol = Color.white;

            float metallic = FindFloat(src, 0.15f, "metallicFactor", "_Metallic");
            float roughness = FindFloat(src, 0.45f, "roughnessFactor", "_Roughness");
            float smoothness = Mathf.Clamp01(1f - roughness);

            if (matName.Contains("window") || matName.Contains("glass"))
            {
                metallic = 0.40f;
                smoothness = 0.96f;
                if (matName == "windows") baseCol = new Color(0.05f, 0.08f, 0.14f, 1f);
            }
            else if (matName == "color" || matName.Contains("paint") || matName.Contains("body"))
            {
                metallic = Mathf.Max(metallic, 0.35f);
                smoothness = Mathf.Max(smoothness, 0.84f);
            }
            else if (matName.Contains("brick") || matName.Contains("concrete") || matName.Contains("sandstone"))
            {
                metallic = 0.05f;
                smoothness = Mathf.Min(smoothness, 0.24f);
            }
            else
            {
                smoothness = Mathf.Clamp(smoothness, 0.24f, 0.88f);
            }

            Material dst = MakeLitMaterial(baseCol, metallic, smoothness);
            dst.name = src != null ? (src.name + "_URP") : "Fallback_URP";

            if (baseTex != null)
            {
                if (dst.HasProperty("_BaseMap")) dst.SetTexture("_BaseMap", baseTex);
                dst.mainTexture = baseTex;
            }
            if (normTex != null && dst.HasProperty("_BumpMap"))
            {
                dst.SetTexture("_BumpMap", normTex);
                dst.EnableKeyword("_NORMALMAP");
            }

            if (matName.Contains("headlight"))
            {
                dst.EnableKeyword("_EMISSION");
                dst.SetColor("_EmissionColor", new Color(1f, 0.96f, 0.84f) * 3.4f);
            }
            else if (matName.Contains("taillight") || matName.Contains("rear_light"))
            {
                dst.EnableKeyword("_EMISSION");
                dst.SetColor("_EmissionColor", new Color(1f, 0.08f, 0.04f) * 3.6f);
            }
            else if (src != null && src.HasProperty("emissiveFactor"))
            {
                Color em = src.GetColor("emissiveFactor");
                if (em.maxColorComponent > 0.05f)
                {
                    dst.EnableKeyword("_EMISSION");
                    dst.SetColor("_EmissionColor", em * 2.0f);
                }
            }

            if (src != null) ConvertedCache[src] = dst;
            return dst;
        }

        public static void EnsureVisibleMaterials(GameObject root)
        {
            if (root == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material converted = ConvertToURPLit(mats[i]);
                    if (converted != mats[i])
                    {
                        mats[i] = converted;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        public static void ApplyCustomPaint(GameObject root, int paintIndex)
        {
            if (root == null || paintIndex <= 0) return;
            Color tint = PaintColors[paintIndex % PaintColors.Length];
            bool isChrome = paintIndex == 3;
            bool isStealth = paintIndex == 6;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string gn = r.gameObject.name.ToLowerInvariant();
                if (gn.Contains("wheel") || gn.Contains("glass") || gn.Contains("light")) continue;

                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string mn = mats[i].name.ToLowerInvariant();
                    if (mn.Contains("window") || mn.Contains("glass") || mn.Contains("light") || mn.Contains("black")) continue;

                    mats[i].color = tint;
                    if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", tint);
                    if (mats[i].HasProperty("_Metallic")) mats[i].SetFloat("_Metallic", isChrome ? 0.92f : (isStealth ? 0.25f : 0.62f));
                    if (mats[i].HasProperty("_Smoothness")) mats[i].SetFloat("_Smoothness", isStealth ? 0.32f : 0.92f);
                }
                r.materials = mats;
            }
        }

        public static void ApplyRB16BLivery(GameObject root)
        {
            Texture2D skinTex = Resources.Load<Texture2D>("Models/cars/rb16b_skin");
            Texture2D partsTex = Resources.Load<Texture2D>("Models/cars/rb16b_parts");

            Material skinMat = MakeLitMaterial(Color.white, 0.38f, 0.90f);
            if (skinTex != null) skinMat.SetTexture("_BaseMap", skinTex);

            Material partsMat = MakeLitMaterial(Color.white, 0.58f, 0.76f);
            if (partsTex != null) partsMat.SetTexture("_BaseMap", partsTex);

            Material lightMat = MakeEmissiveMaterial(Color.red, new Color(1f, 0.08f, 0.04f) * 4.8f);
            Material glassMat = MakeLitMaterial(new Color(0.04f, 0.06f, 0.10f), 0.3f, 0.96f);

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
