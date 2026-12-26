using UnityEngine;

namespace ShatterPulse
{
    public static class CrystalMaterials
    {
        private static Material cachedLitTemplate;
        private static Mesh pyramidMesh;
        private static Mesh octaMesh;
        private static Mesh shardMesh;

        private static Material GetTemplate()
        {
            if (cachedLitTemplate == null)
                cachedLitTemplate = Resources.Load<Material>("Materials/URPLitTemplate");
            return cachedLitTemplate;
        }

        public static Material MakeLit(Color color, float metallic = 0.35f, float smoothness = 0.85f)
        {
            Material tpl = GetTemplate();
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

        public static Material MakeGlow(Color baseCol, Color emissionCol, float metallic = 0.25f, float smoothness = 0.92f)
        {
            Material mat = MakeLit(baseCol, metallic, smoothness);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionCol);
            return mat;
        }

        public static Mesh GetPyramidMesh()
        {
            if (pyramidMesh != null) return pyramidMesh;
            Mesh m = new Mesh { name = "CrystalPyramid" };
            Vector3 apex = new Vector3(0f, 1.0f, 0f);
            Vector3 b0 = new Vector3(-0.5f, 0f, -0.5f);
            Vector3 b1 = new Vector3( 0.5f, 0f, -0.5f);
            Vector3 b2 = new Vector3( 0.5f, 0f,  0.5f);
            Vector3 b3 = new Vector3(-0.5f, 0f,  0.5f);

            // Flat-shaded faceted vertices for crisp crystal reflections!
            m.vertices = new[]
            {
                b0, apex, b1,
                b1, apex, b2,
                b2, apex, b3,
                b3, apex, b0,
                b0, b1, b2,
                b0, b2, b3
            };
            m.triangles = new[]
            {
                0,1,2,  3,4,5,  6,7,8,  9,10,11,  12,13,14,  15,16,17
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            pyramidMesh = m;
            return pyramidMesh;
        }

        public static Mesh GetOctahedronMesh()
        {
            if (octaMesh != null) return octaMesh;
            Mesh m = new Mesh { name = "CrystalOctahedron" };
            Vector3 top = new Vector3(0f, 0.85f, 0f);
            Vector3 bot = new Vector3(0f, -0.85f, 0f);
            Vector3 a = new Vector3(-0.55f, 0f, -0.55f);
            Vector3 b = new Vector3( 0.55f, 0f, -0.55f);
            Vector3 c = new Vector3( 0.55f, 0f,  0.55f);
            Vector3 d = new Vector3(-0.55f, 0f,  0.55f);

            m.vertices = new[]
            {
                a, top, b,   b, top, c,   c, top, d,   d, top, a,
                b, bot, a,   c, bot, b,   d, bot, c,   a, bot, d
            };
            int[] tris = new int[24];
            for (int i = 0; i < 24; i++) tris[i] = i;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            octaMesh = m;
            return octaMesh;
        }

        public static Mesh GetShardMesh()
        {
            if (shardMesh != null) return shardMesh;
            Mesh m = new Mesh { name = "GlassShard" };
            Vector3 v0 = new Vector3( 0.0f,  0.45f,  0.0f);
            Vector3 v1 = new Vector3(-0.28f, -0.25f,  0.12f);
            Vector3 v2 = new Vector3( 0.30f, -0.18f,  0.08f);
            Vector3 v3 = new Vector3( 0.02f, -0.22f, -0.18f);

            m.vertices = new[]
            {
                v0, v1, v2,
                v0, v2, v3,
                v0, v3, v1,
                v1, v3, v2
            };
            m.triangles = new[] { 0,1,2, 3,4,5, 6,7,8, 9,10,11 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            shardMesh = m;
            return shardMesh;
        }
    }
}
