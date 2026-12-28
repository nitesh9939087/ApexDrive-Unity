// Just as much of UnityEngine as the shapes of Car Studio need, so that they can be made without Unity.
using System; using System.Collections.Generic;
namespace UnityEngine
{
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } }
    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180; public static float Abs(float a) => MathF.Abs(a); public static float Clamp(float a, float b, float c) => a < b ? b : a > c ? c : a; public static int Clamp(int a, int b, int c) => a < b ? b : a > c ? c : a; public static float Clamp01(float a) => Clamp(a, 0, 1);
        public static float Cos(float a) => MathF.Cos(a); public static float Sin(float a) => MathF.Sin(a); public static float Sqrt(float a) => MathF.Sqrt(a); public static float Pow(float a, float b) => MathF.Pow(a, b); public static float Sign(float a) => a >= 0 ? 1 : -1; public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float Max(float a, float b) => a > b ? a : b; public static float Min(float a, float b) => a < b ? a : b; public static int Max(int a, int b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b; public static float Max(params float[] a) { float m = a[0]; foreach (var b in a) m = Max(m, b); return m; } public static float Min(params float[] a) { float m = a[0]; foreach (var b in a) m = Min(m, b); return m; }
        public static int RoundToInt(float a) => (int)MathF.Round(a);
    }
    public struct Vector2
    {
        public float x, y; public Vector2(float a, float b) { x = a; y = b; } public static Vector2 zero => new Vector2(0, 0); public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y); public static Vector2 operator *(Vector2 a, float b) => new Vector2(a.x * b, a.y * b); public static Vector2 operator *(float b, Vector2 a) => a * b; public static Vector2 operator /(Vector2 a, float b) => new Vector2(a.x / b, a.y / b);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a + (b - a) * Mathf.Clamp01(t); public float magnitude => MathF.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y; public Vector2 normalized => magnitude > 1e-5f ? this / magnitude : zero; public static implicit operator Vector2(Vector3 a) => new Vector2(a.x, a.y); public static implicit operator Vector3(Vector2 a) => new Vector3(a.x, a.y, 0);
    }
    public struct Vector3
    {
        public float x, y, z; public Vector3(float a, float b, float c = 0) { x = a; y = b; z = c; } public static Vector3 zero => new Vector3(0, 0, 0); public static Vector3 one => new Vector3(1, 1, 1); public static Vector3 up => new Vector3(0, 1, 0); public static Vector3 down => new Vector3(0, -1, 0); public static Vector3 right => new Vector3(1, 0, 0); public static Vector3 left => new Vector3(-1, 0, 0); public static Vector3 forward => new Vector3(0, 0, 1); public static Vector3 back => new Vector3(0, 0, -1);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z); public static Vector3 operator *(Vector3 a, float b) => new Vector3(a.x * b, a.y * b, a.z * b); public static Vector3 operator *(float b, Vector3 a) => a * b; public static Vector3 operator /(Vector3 a, float b) => a * (1 / b);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t); public static Vector3 ProjectOnPlane(Vector3 a, Vector3 n) => a - n * (Dot(a, n) / Dot(n, n)); public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude; public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public float magnitude => MathF.Sqrt(Dot(this, this)); public float sqrMagnitude => Dot(this, this); public Vector3 normalized => magnitude > 1e-5f ? this / magnitude : zero;
    }
    public struct Quaternion
    {
        public float x, y, z, w; public Quaternion(float a, float b, float c, float d) { x = a; y = b; z = c; w = d; } public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion AngleAxis(float deg, Vector3 axis) { axis = axis.normalized; float h = deg * Mathf.Deg2Rad / 2, s = MathF.Sin(h); return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h)); }
        public static Quaternion Euler(float a, float b, float c) => AngleAxis(b, Vector3.up) * AngleAxis(a, Vector3.right) * AngleAxis(c, Vector3.forward);
        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized; var r = Vector3.Cross(up, f); r = r.sqrMagnitude < 1e-10f ? Vector3.right : r.normalized; var u = Vector3.Cross(f, r); float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z, t = m00 + m11 + m22, s;
            if (t > 0) { s = MathF.Sqrt(t + 1) * 2; return new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, s / 4); } if (m00 > m11 && m00 > m22) { s = MathF.Sqrt(1 + m00 - m11 - m22) * 2; return new Quaternion(s / 4, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
            if (m11 > m22) { s = MathF.Sqrt(1 + m11 - m00 - m22) * 2; return new Quaternion((m01 + m10) / s, s / 4, (m12 + m21) / s, (m02 - m20) / s); } s = MathF.Sqrt(1 + m22 - m00 - m11) * 2; return new Quaternion((m02 + m20) / s, (m12 + m21) / s, s / 4, (m10 - m01) / s);
        }
    }
    public struct Matrix4x4
    {
        Vector3 a, b, c, d; public static Matrix4x4 identity => TRS(Vector3.zero, Quaternion.identity, Vector3.one); public static Matrix4x4 Translate(Vector3 p) => TRS(p, Quaternion.identity, Vector3.one);
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s) => new Matrix4x4 { a = q * (Vector3.right * s.x), b = q * (Vector3.up * s.y), c = q * (Vector3.forward * s.z), d = p };
        public Vector3 MultiplyVector(Vector3 v) => a * v.x + b * v.y + c * v.z; public Vector3 MultiplyPoint3x4(Vector3 v) => MultiplyVector(v) + d; public static Matrix4x4 operator *(Matrix4x4 m, Matrix4x4 n) => new Matrix4x4 { a = m.MultiplyVector(n.a), b = m.MultiplyVector(n.b), c = m.MultiplyVector(n.c), d = m.MultiplyPoint3x4(n.d) };
        public Matrix4x4 inverse { get { float det = Vector3.Dot(a, Vector3.Cross(b, c)); Vector3 r0 = Vector3.Cross(b, c) / det, r1 = Vector3.Cross(c, a) / det, r2 = Vector3.Cross(a, b) / det; var m = new Matrix4x4 { a = new Vector3(r0.x, r1.x, r2.x), b = new Vector3(r0.y, r1.y, r2.y), c = new Vector3(r0.z, r1.z, r2.z) }; m.d = -m.MultiplyVector(d); return m; } }
    }
    public struct Color { public float r, g, b, a; public Color(float x, float y, float z, float w = 1) { r = x; g = y; b = z; a = w; } }
    public struct Bounds { public Vector3 center, size; public Bounds(Vector3 c, Vector3 s) { center = c; size = s; } public void Encapsulate(Vector3 v) { } }
    public class Mesh
    {
        public string name; public Rendering.IndexFormat indexFormat; public int subMeshCount; public List<Vector3> v; public Vector3[] n; public readonly List<List<int>> t = new List<List<int>>(); public void SetVertices(List<Vector3> a) => v = a; public void SetUVs(int c, List<Vector2> a) { } public void SetTriangles(List<int> a, int s, bool b) => t.Add(a); public void RecalculateBounds() { } public void RecalculateTangents() { }
        public void RecalculateNormals() { n = new Vector3[v.Count]; foreach (var l in t) for (int i = 0; i < l.Count; i += 3) { var c = Vector3.Cross(v[l[i + 1]] - v[l[i]], v[l[i + 2]] - v[l[i]]); for (int k = 0; k < 3; k++) n[l[i + k]] = n[l[i + k]] + c; } for (int i = 0; i < n.Length; i++) n[i] = n[i].magnitude > 1e-9f ? n[i] / n[i].magnitude : Vector3.up; }
    }
}
namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }
