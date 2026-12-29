using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The map that tells the shaders where the road is (see ApexSpot in Apex.hlsl): for every place metres beside the road, its height,
    /// the turn of the lamps and the metres from the middle of a tunnel. It covers 2 km and repeats: what the car left behind is
    /// written over by what comes, and the road never comes near itself within that distance.
    /// </summary>
    public sealed class LaneMap
    {
        public const int Size = 256; public const float Cell = 8, Wide = Size * Cell; const float Reach = 128;
        /// <summary>Four numbers of 16 bits for each place, row by row.</summary>
        public readonly ushort[] half = new ushort[Size * Size * 4]; readonly float[] near = new float[Size * Size]; readonly int[] owner = new int[Size * Size];
        static readonly ushort Far = Half(200), Zero = Half(0), One = Half(1), None = Half(400);
        public LaneMap() { for (int i = 0; i < near.Length; i++) Clear(i); }
        void Clear(int i) { near[i] = 1e9f; owner[i] = -1; half[i * 4] = Far; half[i * 4 + 1] = Zero; half[i * 4 + 2] = One; half[i * 4 + 3] = None; }

        /// <summary>Forgets all rows before this one.</summary>
        public void Drop(int before) { for (int i = 0; i < owner.Length; i++) if (owner[i] >= 0 && owner[i] < before) Clear(i); }

        /// <summary>Writes the 64 rows from here on.</summary>
        public void Put(EndlessRoad r, int first)
        {
            const int Rows = EndlessRoad.Rows; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; for (int k = 0; k <= Stretch.Long; k += 4) { int i = Math.Min(first + k, r.made - 1) % Rows; x0 = Math.Min(x0, r.x[i]); x1 = Math.Max(x1, r.x[i]); z0 = Math.Min(z0, r.z[i]); z1 = Math.Max(z1, r.z[i]); }
            int a = (int)MathF.Floor((x0 - Reach) / Cell), b = (int)MathF.Ceiling((x1 + Reach) / Cell), c = (int)MathF.Floor((z0 - Reach) / Cell), d = (int)MathF.Ceiling((z1 + Reach) / Cell);
            for (int v = c; v <= d; v++) for (int u = a; u <= b; u++)
            {
                float px = (u + .5f) * Cell, pz = (v + .5f) * Cell, best = 1e9f; int at = 0; for (int k = 0; k < Stretch.Long; k += 4) { int i = (first + k) % Rows; float dx = px - r.x[i], dz = pz - r.z[i], q = dx * dx + dz * dz; if (q < best) { best = q; at = k; } }
                float side = 0, off = 0; int row = first + at; for (int turn = 0; turn < 3; turn++) { int i = Math.Min(row, r.made - 1) % Rows; float dx = px - r.x[i], dz = pz - r.z[i]; off = dx * r.hx[i] + dz * r.hz[i]; side = dx * r.hz[i] - dz * r.hx[i]; int step = (int)MathF.Round(off / 2); if (step == 0) break; row = Math.Clamp(row + step, first, first + Stretch.Long); }
                float far = MathF.Sqrt(side * side + off * off); if (far > Reach + 8) continue; int cell = (v & Size - 1) * Size + (u & Size - 1); bool same = owner[cell] >= first - 128 && owner[cell] <= first + 128; if (same && near[cell] <= far) continue; near[cell] = far; owner[cell] = first; int j = Math.Min(row, r.made - 1) % Rows; float s = row * 2 + off, den = r.den[j];
                half[cell * 4] = Half(Math.Clamp(Math.Sign(side) * far, -200, 200)); half[cell * 4 + 1] = Half(r.y[j]); half[cell * 4 + 2] = Half(MathF.Cos((s % 120 - 30) * MathF.PI / 60)); half[cell * 4 + 3] = Half(Math.Clamp(den + off, -400, 400));
            }
        }

        /// <summary>A number in 16 bits, as graphics chips read them.</summary>
        public static ushort Half(float f)
        {
            int i = BitConverter.SingleToInt32Bits(f), sign = i >> 16 & 0x8000, e = (i >> 23 & 255) - 112, m = i & 0x7FFFFF; if (e <= 0) return (ushort)sign; if (e >= 31) return (ushort)(sign | 0x7BFF); int h = sign | e << 10 | m >> 13; return (ushort)(h + (m >> 12 & 1));
        }
    }
}
