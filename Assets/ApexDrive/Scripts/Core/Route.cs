using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>The shortest way along the roads of the open world, from where somebody is to where he wants to go. Trails count as longer than they are, so the line keeps to the tar where it can.</summary>
    public sealed class Route
    {
        readonly OpenMap map; readonly List<int>[] stops; readonly float[] cost; readonly int[] from; readonly bool[] done; readonly int joints;
        /// <summary>The way as points, about eight metres from one to the next; metres still to go, and where it leads.</summary>
        public readonly List<Vector3> line = new List<Vector3>(); public float Long { get; private set; } public Vector3 goal { get; private set; } public bool Has => line.Count > 1; int at;

        // Each meeting place of two roads is a node, and so are the two ends.
        struct End { public int road, row; public float away; }
        public Route(OpenMap map) { this.map = map; joints = map.joints.Count; stops = new List<int>[map.roads.Count]; for (int i = 0; i < stops.Length; i++) stops[i] = new List<int>(); for (int i = 0; i < joints; i++) { stops[map.joints[i].a].Add(i); stops[map.joints[i].b].Add(i); } cost = new float[joints + 2]; from = new int[joints + 2]; done = new bool[joints + 2]; }
        int RowOn(int node, int road) { var j = map.joints[node]; return j.a == road ? j.rowA : j.rowB; }
        static float Dear(OpenMap.Road r) => r.kind == RoadKind.Highway ? .85f : r.kind == RoadKind.Street ? 1 : r.kind == RoadKind.Gravel ? 1.5f : 2.2f;
        static int Steps(OpenMap.Road r, int a, int b) { int d = b - a; if (r.closed) { d = ((d % r.n) + r.n) % r.n; if (d > r.n / 2) d -= r.n; } return d; }

        End Nearest(Vector3 p, bool driving)
        {
            var best = new End { road = -1 }; float least = 1e12f; foreach (var r in map.roads) { float extra = r.Paved ? 0 : driving ? 30 : 12; for (int i = 0; i < r.n; i += 2) { float dx = r.x[i] - p.X, dz = r.z[i] - p.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (Math.Abs(r.y[i] - p.Y) > 9) d += 60; if (d + extra < least) { least = d + extra; best = new End { road = r.number, row = i, away = d }; } } } return best;
        }
        public void Clear() { line.Clear(); Long = 0; }

        /// <summary>Looks for the way. False when there is none: then the line goes straight there.</summary>
        public bool Find(Vector3 here, Vector3 to)
        {
            line.Clear(); at = 0; goal = to; var a = Nearest(here, true); var b = Nearest(to, false); int S = joints, E = joints + 1; for (int i = 0; i < cost.Length; i++) { cost[i] = 1e12f; from[i] = -1; done[i] = false; } cost[S] = 0; bool near = (here - to).LengthSquared() < 30 * 30; if (near) { line.Add(here); line.Add(to); Long = (to - here).Length(); return true; }
            while (true)
            {
                int k = -1; for (int i = 0; i < cost.Length; i++) if (!done[i] && cost[i] < 1e11f && (k < 0 || cost[i] < cost[k])) k = i; if (k < 0 || k == E) break; done[k] = true; if (k == S) Spread(k, a.road, a.row, b); else { var j = map.joints[k]; Spread(k, j.a, j.rowA, b); Spread(k, j.b, j.rowB, b); }
            }
            if (cost[E] > 1e11f) { line.Add(here); line.Add(to); Long = (to - here).Length(); return false; }
            var nodes = new List<int>(); for (int n = E; n >= 0; n = from[n]) nodes.Add(n); nodes.Reverse(); line.Add(here); for (int i = 1; i < nodes.Count; i++) { int p = nodes[i - 1], q = nodes[i], road = Shared(p, q, a, b); var r = map.roads[road]; int ra = p == S ? a.row : RowOn(p, road), rb = q == E ? b.row : RowOn(q, road), d = Steps(r, ra, rb), step = d < 0 ? -4 : 4; for (int e = 0; e != d && Math.Abs(e) < Math.Abs(d); e += step) Put(r.At(ra + e, 0)); Put(r.At(rb, 0)); }
            Put(to); Count(0); return true;
        }
        // Across a yard or a meadow, where there is no road, the line has points as close as on the road: who follows it must get on from one to the next.
        void Put(Vector3 p) { if (line.Count == 0) { line.Add(p); return; } var a = line[line.Count - 1]; var gap = p - a; float l = gap.Length(); if (l <= 2.3f) return; if (l > 14) for (float s = 9; s < l - 4; s += 9) line.Add(a + gap * (s / l)); line.Add(p); }
        void Count(int i) { at = i; float l = 0; for (int k = i + 1; k < line.Count; k++) l += (line[k] - line[k - 1]).Length(); Long = l; }
        void Spread(int k, int road, int row, End b) { var r = map.roads[road]; float dear = Dear(r) * 2; foreach (int n in stops[road]) Give(k, n, Math.Abs(Steps(r, row, RowOn(n, road))) * dear); if (road == b.road) Give(k, joints + 1, Math.Abs(Steps(r, row, b.row)) * dear); }
        void Give(int k, int n, float more) { if (n == k || done[n]) return; float c = cost[k] + more; if (c < cost[n]) { cost[n] = c; from[n] = k; } }
        // The road that leads from one node to the next: of two that both do it is the shorter one.
        int Shared(int p, int q, End a, End b)
        {
            int best = -1; float least = 1e12f; void Try(int road) { bool On(int n) => n == joints ? a.road == road : n == joints + 1 ? b.road == road : map.joints[n].a == road || map.joints[n].b == road; if (!On(p) || !On(q)) return; int ra = p == joints ? a.row : RowOn(p, road), rb = q == joints + 1 ? b.row : RowOn(q, road); float l = Math.Abs(Steps(map.roads[road], ra, rb)) * Dear(map.roads[road]); if (l < least) { least = l; best = road; } }
            if (p == joints) Try(a.road); else { Try(map.joints[p].a); Try(map.joints[p].b); } return best;
        }

        /// <summary>Where he is now: what lies behind him is off the line. False when he has left it, and the way must be looked for anew.</summary>
        public bool Follow(Vector3 here)
        {
            if (line.Count < 2) return true; float best = 1e9f; int k = at; for (int i = at; i < Math.Min(line.Count, at + 30); i++) { float dx = line[i].X - here.X, dz = line[i].Z - here.Z, d = dx * dx + dz * dz; if (d < best + (i < k + 3 ? 7 : 0)) { best = Math.Min(best, d); k = i; } } if (k != at) Count(k); return best < 45 * 45 || (here - goal).LengthSquared() < 60 * 60;
        }
        public int At => at;
        /// <summary>The point so many metres further on, for the arrow that points the way.</summary>
        public Vector3 Point(float ahead) { for (int i = at + 1; i < line.Count; i++) { float l = (line[i] - line[i - 1]).Length(); if (ahead <= l) return Vector3.Lerp(line[i - 1], line[i], l > 0 ? ahead / l : 0); ahead -= l; } return line.Count > 0 ? line[line.Count - 1] : goal; }
    }
}
