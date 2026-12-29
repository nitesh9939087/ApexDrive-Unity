using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace ApexDrive
{
    // Corners of the shapes, packed as the shaders read them. Numbers of 8 bits: r | g << 8 | b << 16 | a << 24.
    [StructLayout(LayoutKind.Sequential)] public struct RoadV { public Vector3 at; public uint n, c; public Vector2 uv; public Vector4 e; public uint k; }
    [StructLayout(LayoutKind.Sequential)] public struct MarkV { public Vector3 at; public uint n, c; public Vector2 uv; public Vector4 a, b; }
    /// <summary>Ground, what stands beside the road, and houses: the same layout, each shader reads it in its own way.</summary>
    [StructLayout(LayoutKind.Sequential)] public struct LandV { public Vector3 at; public uint n, c; public Vector2 uv; public uint own; }
    [StructLayout(LayoutKind.Sequential)] public struct PlantV { public Vector3 at; public uint c; public Vector2 uv; public Vector4 own; }
    [StructLayout(LayoutKind.Sequential)] public struct SeaV { public Vector3 at; public Vector4 sea; }
    [StructLayout(LayoutKind.Sequential)] public struct DenV { public Vector3 at; public uint n; public Vector2 uv; public uint den; public Vector2 raw; }

    /// <summary>A shape that is being made: corners, triangles (clockwise as seen from outside) and the box round it. Its arrays stay and are used again.</summary>
    public sealed class Shape<T> where T : struct
    {
        public T[] v = new T[512]; public ushort[] t = new ushort[1024]; public int n, m; public Vector3 lo, hi;
        public void Clear() { n = m = 0; lo = new Vector3(1e9f); hi = new Vector3(-1e9f); }
        public int Add(in T one, Vector3 at) { if (n == v.Length) Array.Resize(ref v, n * 2); v[n] = one; lo = Vector3.Min(lo, at); hi = Vector3.Max(hi, at); return n++; }
        public void Tri(int a, int b, int c) { if (m + 3 > t.Length) Array.Resize(ref t, t.Length * 2); t[m++] = (ushort)a; t[m++] = (ushort)b; t[m++] = (ushort)c; }
        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
        /// <summary>Is there room for so many more corners? A shape can count only 65535.</summary>
        public bool Room(int more) => n + more < 65000;
    }

    public static class Pack
    {
        static uint U(float a) => (uint)(Math.Clamp(a, 0, 1) * 255 + .5f);
        static uint S(float a) => (byte)(sbyte)MathF.Round(Math.Clamp(a, -1, 1) * 127);
        public static uint Tone(float r, float g, float b, float a = 1) => U(r) | U(g) << 8 | U(b) << 16 | U(a) << 24;
        public static uint Tone(Vector3 c, float a = 1) => Tone(c.X, c.Y, c.Z, a);
        public static uint Way(Vector3 n, float w = 0) => S(n.X) | S(n.Y) << 8 | S(n.Z) << 16 | S(w) << 24;
    }
}
