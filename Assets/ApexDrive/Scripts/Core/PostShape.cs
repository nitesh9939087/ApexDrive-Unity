using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Finds the corners of one post among all those of a large shape of the world. What belongs together was put in one after the other, so it is always one run of corners.</summary>
    public static class PostShape
    {
        public interface ICorners { Vector3 this[int i] { get; } }

        /// <summary>A street lamp (RoadArchitect.LampOne) whose foot is there: each of its corners has to be as far from the post, and as high above the first one, as in the drawing.</summary>
        public static bool Lamp<T>(T v, int n, float x, float z, out int first, out int count) where T : struct, ICorners
        {
            var at = RoadArchitect.LampOne.at; count = at.Length; float far0 = MathF.Sqrt(at[0].X * at[0].X + at[0].Y * at[0].Y); for (first = 0; first + count <= n; first++)
            {
                var a = v[first]; float dx = a.X - x, dz = a.Z - z, far = dx * dx + dz * dz; if (far > 1.2f * (far0 + .05f) * (far0 + .05f)) continue; for (int k = 0; k < 2; k++)
                {
                    float size = k == 0 ? 1.02f : .84f; bool all = true; for (int i = 0; i < count && all; i++) { var b = v[first + i]; var q = at[i]; float ex = b.X - x, ez = b.Z - z; all = MathF.Abs(MathF.Sqrt(ex * ex + ez * ez) - size * MathF.Sqrt(q.X * q.X + q.Y * q.Y)) < .03f && MathF.Abs(b.Y - a.Y - size * (q.Z - at[0].Z)) < .03f; }
                    if (all) return true;
                }
            }
            first = count = 0; return false;
        }

        /// <summary>Any other thin post: the run of corners around it that touches the ground there and reaches no further aside than a board does. False when what stands there is part of something larger.</summary>
        public static bool Any<T>(T v, int n, float x, float z, float low, float high, out int first, out int count, float wide = 1.3f) where T : struct, ICorners
        {
            bool Near(Vector3 a, float r) { float dx = a.X - x, dz = a.Z - z; return dx * dx + dz * dz < r * r && a.Y > low - 3 && a.Y < high + 2.5f; }
            for (int i = 0; i < n; i++)
            {
                if (!Near(v[i], .3f)) continue; first = i; int end = i + 1; while (first > 0 && Near(v[first - 1], wide)) first--; while (end < n && Near(v[end], wide)) end++; count = end - first; float top = -1e9f, foot = 1e9f; for (int k = first; k < end; k++) { top = MathF.Max(top, v[k].Y); foot = MathF.Min(foot, v[k].Y); }
                if (count is >= 8 and <= 400 && foot < low + .6f && top > low + .5f * (high - low)) return true; i = end;
            }
            first = count = 0; return false;
        }
    }
}
