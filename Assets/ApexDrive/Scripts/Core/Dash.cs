using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The way of a short street race between two people who have met in the open world: one to two kilometres over the paved roads, with a gate every two hundred metres or so.
    /// The server draws it up and sends the gates; both phones show them, and the server says who was through the last one first.
    /// </summary>
    public sealed class Dash
    {
        /// <summary>A gate lies across the road: its middle, the way one drives through it, radians from north, and half its width.</summary>
        public struct Gate { public Vector3 place; public float way, half; }
        public const int Fewest = 5, MostGates = 8; public const float Shortest = 1000, Longest = 2000, First = 150;
        public readonly List<Gate> gates = new List<Gate>();
        /// <summary>Metres along the road from where they stand to the last gate.</summary>
        public float Long { get; private set; }

        /// <summary>A way that begins where they are. ahead: where they look; they need not turn round if the road allows it. Null: there is no road near.</summary>
        public static Dash Make(OpenMap map, Vector3 from, Vector3 ahead, int seed)
        {
            int road = -1, row = 0; float least = 130 * 130; foreach (var r in map.roads) { if (!r.Paved) continue; for (int i = 0; i < r.n; i++) { float dx = r.x[i] - from.X, dz = r.z[i] - from.Z, d = dx * dx + dz * dz; if (d < least) { least = d; road = r.number; row = i; } } }
            if (road < 0) return null; var h = map.roads[road].Ahead(row); int dir = h.X * ahead.X + h.Z * ahead.Z < 0 ? -1 : 1; Dash best = null;
            for (int k = 0; k < 40; k++) { var d = new Dash(); if (d.Lay(map, road, row, k % 4 == 3 ? -dir : dir, new EndlessRoad.Dice(seed * 41 + k * 7 + 3))) { best = d; break; } } return best;
        }

        bool Lay(OpenMap map, int road, int row, int dir, EndlessRoad.Dice dice)
        {
            float want = dice.In(Shortest + 150, Longest - 250); int count = Math.Clamp((int)MathF.Round(want / 235), Fewest, MostGates); float each = want / count, gone = 0, next = Math.Max(First, each), since = 99; var used = new HashSet<int>(); int guard = 0;
            while (guard++ < 2000)
            {
                var r = map.roads[road]; if (!r.closed && (row + dir < 2 || row + dir > r.n - 3)) return false; row = r.Wrap(row + dir); gone += 2; since += 2; if (!used.Add(road << 16 | row)) return false;      // never twice over the same piece of road
                // At a corner: on, or into the other road. Who cannot go on has to turn.
                int at = -1; for (int i = 0; i < map.joints.Count; i++) { var j = map.joints[i]; if ((j.a == road && j.rowA == row || j.b == road && j.rowB == row) && map.roads[j.a].Paved && map.roads[j.b].Paved) { at = i; break; } }
                if (at >= 0 && since > 30)
                {
                    var j = map.joints[at]; int other = j.a == road ? j.b : j.a, there = j.a == road ? j.rowB : j.rowA; var o = map.roads[other]; bool on = Room(r, row, dir, 60), plus = Room(o, there, 1, 60), minus = Room(o, there, -1, 60); if (!on && !plus && !minus) return false;
                    if (!on || (plus || minus) && dice.Next() < .5f) { if (plus && minus) { plus = dice.Next() < .5f; minus = !plus; } road = other; row = there; dir = plus ? 1 : -1; } since = 0; continue;
                }
                if (gone < next || since < 26) continue;
                // Not right before a corner either: nobody knows then which way the gate belongs to.
                bool near = false; foreach (var j in map.joints) { int q = j.a == road ? j.rowA : j.b == road ? j.rowB : -99; if (q < -50 || !map.roads[j.a].Paved || !map.roads[j.b].Paved) continue; int d = (q - row) * dir; if (r.closed) d = ((d % r.n) + r.n) % r.n; if (d >= 0 && d < 12) near = true; } if (near) continue;
                var h = r.Ahead(row) * dir; gates.Add(new Gate { place = r.At(row, 0), way = MathF.Atan2(h.X, h.Z), half = r.half + 2 }); next = gone + each; Long = gone; if (gates.Count == count) return Long >= Shortest && Long <= Longest;
            }
            return false;
        }
        static bool Room(OpenMap.Road r, int row, int dir, int rows) => r.closed || row + dir * rows > 3 && row + dir * rows < r.n - 4;

        /// <summary>Has somebody gone through the gate, or close by it, on his way from one place to the next?</summary>
        public static bool Through(in Gate g, Vector3 was, Vector3 now, out float when)
        {
            float ex = now.X - was.X, ez = now.Z - was.Z, l = ex * ex + ez * ez, t = l < 1e-4f ? 0 : Math.Clamp(((g.place.X - was.X) * ex + (g.place.Z - was.Z) * ez) / l, 0, 1), dx = was.X + ex * t - g.place.X, dz = was.Z + ez * t - g.place.Z; when = t; return dx * dx + dz * dz < (g.half + 3) * (g.half + 3);
        }
    }
}
