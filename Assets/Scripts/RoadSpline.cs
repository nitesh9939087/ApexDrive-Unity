using UnityEngine;

namespace ApexDrive
{
    public static class RoadSpline
    {
        // Continuous smooth S-curves + sweeping coastal bends
        public static float GetCenterX(float z)
        {
            if (z < 60f) return 0f; // Straight start / garage showcase zone
            float blend = Mathf.Clamp01((z - 60f) / 140f);
            float curve = Mathf.Sin(z * 0.0052f) * 26f + Mathf.Sin(z * 0.0021f) * 42f;
            return curve * blend;
        }

        // Smooth rolling hills & coastal elevation changes
        public static float GetHeightY(float z)
        {
            if (z < 80f) return 0f;
            float blend = Mathf.Clamp01((z - 80f) / 140f);
            float h = Mathf.Sin(z * 0.0068f) * 4.2f + Mathf.Sin(z * 0.0027f + 1.1f) * 3.4f;
            return h * blend;
        }

        public static Vector3 GetPoint(float z, float laneOffset = 0f, float heightOffset = 0f)
        {
            Vector3 tangent = GetTangent(z);
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            return new Vector3(GetCenterX(z), GetHeightY(z) + heightOffset, z) + right * laneOffset;
        }

        public static Vector3 GetTangent(float z)
        {
            float dz = 2.0f;
            Vector3 p0 = new Vector3(GetCenterX(z - dz), GetHeightY(z - dz), z - dz);
            Vector3 p1 = new Vector3(GetCenterX(z + dz), GetHeightY(z + dz), z + dz);
            return (p1 - p0).normalized;
        }

        public static float GetCurvature(float z)
        {
            float x0 = GetCenterX(z - 4f);
            float x1 = GetCenterX(z);
            float x2 = GetCenterX(z + 4f);
            return (x2 - 2f * x1 + x0) / 16f;
        }

        public static Quaternion GetRotation(float z)
        {
            Vector3 fwd = GetTangent(z);
            float bank = Mathf.Clamp(-GetCurvature(z) * 260f, -7.5f, 7.5f);
            return Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
        }
    }
}
