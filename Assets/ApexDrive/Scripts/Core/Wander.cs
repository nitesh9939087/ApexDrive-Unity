using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Drives the player's car through the city by itself, for tests: along its streets, round corners, past what stands in the way.</summary>
    public sealed class Wander
    {
        readonly City city; readonly Random dice; int i, j, d; bool ready; float stuck, back; public float pace = 24, slideAt = 9; int next = -1;
        static readonly int[] DX = { 0, 1, 0, -1 }, DZ = { 1, 0, -1, 0 };
        public Wander(City city, int seed = 1) { this.city = city; dice = new Random(seed); }
        bool Road(int a, int b, int w) { if (a < 1 || b < 1 || a > city.X.Length - 2 || b > city.Z.Length - 2) return false; int p = a + DX[w], q = b + DZ[w]; if (p < 1 || q < 1 || p > city.X.Length - 2 || q > city.Z.Length - 2) return false; return w == 0 ? city.Avenue(a, b) : w == 2 ? city.Avenue(a, b - 1) : w == 1 ? city.Street(a, b) : city.Street(a - 1, b); }
        float Side() => Math.Min(((d & 1) == 0 ? city.WideX[i] : city.WideZ[j]) * .5f, 3.6f);

        public Controls Drive(CarSim m, Vector3 at, Vector3 ahead, float dt)
        {
            float h = MathF.Atan2(ahead.X, ahead.Z), v = m.forward; if (!ready) { ready = true; i = Math.Clamp(city.CellX(at.X + 50), 1, city.X.Length - 2); j = Math.Clamp(city.CellZ(at.Z + 40), 1, city.Z.Length - 2); d = ((int)MathF.Round(h / (MathF.PI / 2)) + 8) % 4; if ((d & 1) == 0) j = d == 0 ? city.CellZ(at.Z) + 1 : city.CellZ(at.Z); else i = d == 1 ? city.CellX(at.X) + 1 : city.CellX(at.X); }
            // At the node ahead it goes on, or turns: then slowly, and into its own lane.
            float left = (d & 1) == 0 ? (city.Z[j] - at.Z) * DZ[d] : (city.X[i] - at.X) * DX[d]; if (next < 0 || !Road(i, j, next)) { for (int q = 0; q < 12; q++) { next = (d + (dice.NextDouble() < .5 ? 0 : dice.NextDouble() < .5 ? 1 : 3)) & 3; if (Road(i, j, next)) break; } if (!Road(i, j, next)) for (next = 0; next < 3 && !Road(i, j, next); next++) { } }
            int turn = (next - d + 4) & 3; float lane = Math.Min(((next & 1) == 0 ? city.WideX[i] : city.WideZ[j]) * .5f, 3.6f), at_ = turn == 1 ? lane + 6.5f : turn == 3 ? 6.5f - lane : 1; if (left < at_) { d = next; next = -1; i += DX[d]; j += DZ[d]; left = 60; turn = 0; at_ = 0; }
            float s = Side(), see = Math.Clamp(5 + v * .5f, 7, 22); Vector2 goal = (d & 1) == 0 ? new Vector2(city.X[i] + DZ[d] * s, at.Z + DZ[d] * see) : new Vector2(at.X + DX[d] * see, city.Z[j] - DX[d] * s); float e = MathF.Atan2(goal.X - at.X, goal.Y - at.Z) - h; while (e > MathF.PI) e -= 2 * MathF.PI; while (e < -MathF.PI) e += 2 * MathF.PI;
            var c = new Controls { steer = Math.Clamp(e * 2.2f, -1, 1) }; float want = Math.Abs(e) > .3f ? Math.Min(pace, 9.5f) : pace; if (turn != 0) want = Math.Min(want, MathF.Sqrt(81 + 2 * 5f * Math.Max(0, left - at_ - 3))); c.throttle = v < want ? Math.Clamp((want - v) * .5f, .2f, 1) : 0; c.brake = v > want + 1 ? Math.Clamp((v - want) * .25f, .1f, 1) : 0; c.hand = Math.Abs(e) > 1f && v > slideAt;
            stuck = Math.Abs(v) < 1.2f && back <= 0 ? stuck + dt : Math.Max(0, stuck - dt); if (stuck > 1.6f) { back = 1.7f; stuck = 0; } if (back > 0) { back -= dt; c.back = true; c.throttle = c.brake = 0; c.steer = -c.steer; c.hand = false; } return c;
        }
    }
}
