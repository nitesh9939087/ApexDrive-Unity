using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// Where a long vehicle can stand. OpenMap.Safe looks for a round place, and for eleven metres of bus a street of the town would never be wide enough:
    /// here the whole box of the vehicle has to fit, along the road when there is one.
    /// </summary>
    public static class Berth
    {
        const float Lane = 2.05f, Step = 1.5f;

        /// <summary>The nearest place beside this one where a vehicle of this size stands upright on dry, even ground and touches nothing. way: radians from north.</summary>
        public static Vector3 Safe(OpenMap map, Vector3 p, ref float way, CarSpec car)
        {
            float half = car.halfLength, wide = car.halfWidth; if (half <= 3) return map.Safe(p, ref way); var near = new OpenMap.Solid[48]; var best = p; float bestWay = way, least = 1e9f;
            for (int ring = 0; ring < 46; ring++)
            {
                float r = ring * Step; if (r > least + 1) break; int n = ring == 0 ? 1 : Math.Min(36, 8 + ring * 2); for (int k = 0; k < n; k++)
                {
                    float a = way + k * 6.2832f / n, x = p.X + MathF.Sin(a) * r, z = p.Z + MathF.Cos(a) * r, y = map.Height(x, z, p.Y + 3); var at = new Vector3(x, y, z); float to = way; bool road = false;
                    // On a street it stands in the lane on the right, and looks along it.
                    if (map.Along(x, z, y, out var h, out var spot, 0) && map.roads[spot.road].Paved)
                    {
                        if (Vector3.Dot(h, new Vector3(MathF.Sin(way), 0, MathF.Cos(way))) < 0) h = -h; var line = map.roads[spot.road]; float hand = Vector3.Dot(h, line.Ahead(spot.row)) < 0 ? -1 : 1; if (spot.half < 6) at = line.At(spot.row, hand * Lane); to = MathF.Atan2(h.X, h.Z); road = true;
                    }
                    for (int turn = 0; turn < (road ? 1 : 4); turn++)
                    {
                        float w = to + turn * 1.5708f, cost = (at - p).Length() + turn * .8f; if (cost >= least || !Fits(map, at, w, half, wide, car.roof, near)) continue; least = cost; best = at; bestWay = w;
                    }
                }
            }
            if (least > 1e8f) return map.Safe(p, ref way); way = bestWay; best.Y = map.Height(best.X, best.Z, best.Y + 1.5f); return best;
        }

        /// <summary>Does a box of this size touch nothing here, and is the ground below it even and dry?</summary>
        public static bool Fits(OpenMap map, Vector3 at, float way, float half, float wide, float high, OpenMap.Solid[] near)
        {
            if (Math.Abs(at.X) > OpenMap.Half - 24 || Math.Abs(at.Z) > OpenMap.Half - 24) return false; var f = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)); var r = new Vector3(f.Z, 0, -f.X);
            // The ground under nose, middle and tail: a slope is no harm, a hump is.
            float Ground(float x, float z) { var q = at + r * x + f * z; float y = map.Height(q.X, q.Z, at.Y + 1.5f); return map.Deep(q.X, q.Z, y) > .12f ? 1e6f : y; }
            float mid = (Ground(-wide, 0) + Ground(wide, 0)) / 2, nl = Ground(-wide, half), nr = Ground(wide, half), tl = Ground(-wide, -half), tr = Ground(wide, -half); if (nl + nr + tl + tr + mid > 1e5f) return false;
            if (Math.Abs((nl + nr + tl + tr) / 4 - mid) > .35f || Math.Abs(nl - nr) > .45f || Math.Abs(tl - tr) > .45f || Math.Abs(nl + nr - tl - tr) / 2 > half * .5f) return false;
            int n = map.Around(at.X, at.Z, half + 1, near), rows = (int)MathF.Ceiling(half * 2 / 1.2f); for (int i = 0; i <= rows; i++) for (int j = -1; j < 2; j++)
            {
                float z = half * (2f * i / rows - 1); var q = at + f * z + r * (wide * j); for (int k = 0; k < n; k++) { ref var o = ref near[k]; if (o.high < at.Y + .3f || o.low > at.Y + high) continue; if (o.Away(q.X, q.Z, at.X, at.Z, out float d, out _, out _) && d < .35f) return false; }
            }
            return true;
        }
    }
}
