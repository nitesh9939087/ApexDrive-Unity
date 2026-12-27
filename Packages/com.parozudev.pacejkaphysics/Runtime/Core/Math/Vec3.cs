// ============================================================================
//  Vec3.cs
//  Vector 3D propio del Core (el Core no puede usar UnityEngine.Vector3).
//
//  Qué hace:
//    Lo mínimo para la geometría del contacto: suma, resta, escala, producto
//    escalar (Dot), producto vectorial (Cross), longitud y normalizar.
//
//  Ojo con la "mano" de los ejes:
//    Cross usa la fórmula de siempre, la misma que Vector3.Cross de Unity.
//    El Core no decide si el mundo es de mano izquierda o derecha: recibe
//    vectores del mundo (de Unity) y devuelve vectores del mismo mundo.
//    La conversión de MOMENTOS a Unity (que sí depende de la mano) se hace
//    en la capa Unity (paso 3.2).
// ============================================================================

using System;

namespace ParozuDev.PacejkaPhysics.Core
{
    /// <summary>Vector 3D de floats, sin dependencias de Unity.</summary>
    [Serializable]
    public struct Vec3
    {
        public float x, y, z;

        public Vec3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }

        public static Vec3 Zero => new Vec3(0f, 0f, 0f);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.x, -a.y, -a.z);
        public static Vec3 operator *(Vec3 a, float k) => new Vec3(a.x * k, a.y * k, a.z * k);
        public static Vec3 operator *(float k, Vec3 a) => new Vec3(a.x * k, a.y * k, a.z * k);
        public static Vec3 operator /(Vec3 a, float k) => new Vec3(a.x / k, a.y / k, a.z / k);

        /// <summary>Producto escalar a·b.</summary>
        public static float Dot(Vec3 a, Vec3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

        /// <summary>Producto vectorial a×b (misma fórmula que Vector3.Cross de Unity).</summary>
        public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);

        /// <summary>Longitud del vector.</summary>
        public float Length => MathF.Sqrt(x * x + y * y + z * z);

        /// <summary>
        /// Vector unitario en la misma dirección. Si el vector es casi cero devuelve cero
        /// (no NaN), así que comprueba la longitud antes si te importa.
        /// </summary>
        public Vec3 Normalized
        {
            get
            {
                float len = Length;
                return len > 1e-9f ? this / len : Zero;
            }
        }

        public override string ToString() => $"({x:F4}, {y:F4}, {z:F4})";
    }
}