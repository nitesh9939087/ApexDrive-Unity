using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// Lamps, signs and other thin posts of the open world that a car has knocked over. Who hits one fast enough breaks it off and drives on, a little slower; who only leans on it is held by it as by a tree.
    /// All cars of a world share one list (Circuit.posts). Who shows the world looks at it and lays the post down (World/Felled.cs); far from everybody they stand up again.
    /// </summary>
    public sealed class Posts
    {
        /// <summary>Thicker than this it is a trunk or a pillar, and stays.</summary>
        public const float Thin = .165f;
        /// <summary>Slower than this nothing breaks, metres a second: 25 km/h.</summary>
        public const float Least = 25 / 3.6f;
        /// <summary>One that lies down: where it stood, from where to where it reached, which way it fell and how fast it was hit, m/s. number: counts up, so that whoever shows it knows a new one; 0: it stands again.</summary>
        public struct Down { public float x, z, low, high; public Vector3 way; public float speed; public int number; }
        public const int Most = 24; public readonly Down[] down = new Down[Most]; public int count { get; private set; } int next;

        public static bool Breaks(in OpenMap.Solid o) => !o.box && o.r <= Thin && o.ax == o.bx && o.az == o.bz && o.high - o.low < 12;
        public bool Lies(float x, float z) { if (count == 0) return false; for (int i = 0; i < Most; i++) if (down[i].number > 0 && down[i].x == x && down[i].z == z) return true; return false; }
        public void Fell(in OpenMap.Solid o, Vector3 velocity)
        {
            if (Lies(o.ax, o.az)) return; var way = new Vector3(velocity.X, 0, velocity.Z); float v = way.Length();
            down[next] = new Down { x = o.ax, z = o.az, low = o.low, high = o.high, way = v > .1f ? way / v : Vector3.UnitZ, speed = v, number = ++count }; next = (next + 1) % Most;
        }
        /// <summary>It stands again.</summary>
        public void Raise(int i) => down[i].number = 0;
        public void Clear() { for (int i = 0; i < Most; i++) down[i].number = 0; }
        /// <summary>What a post takes of the speed of a car that breaks it, share: a fifth in town, a tenth on the highway.</summary>
        public static float Costs(float v) => Math.Clamp(1.55f / Math.Max(v, 1), .1f, .2f);
    }
}
