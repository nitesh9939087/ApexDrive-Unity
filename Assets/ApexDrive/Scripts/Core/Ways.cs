using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The roads of the open world as a net: where roads meet, which arms lead away from there, and how far it is from everywhere to everywhere for a car that cannot turn on the spot.
    /// Worked out once for a map, in a few milliseconds. After that it says at every crossing which arm is the right one, without searching and without new memory,
    /// so many cars can ask it in every step. Plain C#, nothing but the map in it: one Ways serves everybody.
    /// </summary>
    public sealed class Ways
    {
        /// <summary>A place where roads meet, and the roads that go through it or end there.</summary>
        public sealed class Node
        {
            public int number;
            public float x, z;
            public readonly List<Arm> arms = new List<Arm>();
        }
        public struct Arm { public int road, row; }
        /// <summary>A crossing seen from a road: its row there, and which place it is.</summary>
        public struct Stop { public int row, node; }
        /// <summary>A place to go to: a row of a road, the piece of road it lies on, and the metres to both ends of that piece.</summary>
        public struct Aim
        {
            public int road, row, piece;
            public float toUp, toDown;
            public bool Has => road >= 0;
        }
        public static readonly Aim Nowhere = new Aim { road = -1 };

        public readonly OpenMap map;
        public readonly List<Node> nodes = new List<Node>();
        public readonly Stop[][] stops;
        /// <summary>The numbers of all roads with tar on them, and how many rows they have together.</summary>
        public readonly int[] paved;
        public readonly int rows;

        // A piece of road between two crossings, or from the last crossing to the end of the road. Driven upwards it is the way 2 * piece, downwards 2 * piece + 1.
        struct Piece { public int road, down, up; public float length, dear; }
        readonly List<Piece> pieces = new List<Piece>();
        readonly int[] firstPiece;
        readonly float[] far;                                   // from the end of one way to the end of another
        readonly int ways;
        const float None = 1e8f, TurnRound = 45, Short = 30;

        public Ways(OpenMap map)
        {
            this.map = map;
            foreach (var j in map.joints)
            {
                // Two roads that lie at different heights where they come near each other do not meet: no car gets up there.
                if (Math.Abs(map.roads[j.a].y[j.rowA] - map.roads[j.b].y[j.rowB]) > 1.2f) continue;
                var q = At(j.x, j.z);
                Put(q, j.a, j.rowA);
                Put(q, j.b, j.rowB);
            }
            stops = new Stop[map.roads.Count][];
            firstPiece = new int[map.roads.Count];
            var tar = new List<int>();
            for (int r = 0; r < stops.Length; r++)
            {
                var l = new List<Stop>();
                foreach (var q in nodes) foreach (var a in q.arms) if (a.road == r) l.Add(new Stop { row = a.row, node = q.number });
                l.Sort((a, b) => a.row.CompareTo(b.row));
                stops[r] = l.ToArray();
                Cut(map.roads[r]);
                if (!map.roads[r].Paved) continue;
                tar.Add(r);
                rows += map.roads[r].n;
            }
            paved = tar.ToArray();
            ways = pieces.Count * 2;
            far = new float[ways * ways];
            Array.Fill(far, None);
            Measure();
        }

        // Three roads that meet in one place are three pairs in the map, and one place here.
        Node At(float x, float z)
        {
            foreach (var q in nodes) if ((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < 15 * 15) return q;
            var made = new Node { number = nodes.Count, x = x, z = z };
            nodes.Add(made);
            return made;
        }
        static void Put(Node q, int road, int row)
        {
            foreach (var a in q.arms) if (a.road == road) return;
            q.arms.Add(new Arm { road = road, row = row });
        }

        // The pieces of one road. Piece i lies before its crossing i; on a ring the first one is the same as the last one.
        void Cut(OpenMap.Road r)
        {
            firstPiece[r.number] = pieces.Count;
            var l = stops[r.number];
            for (int i = 0; i <= l.Length; i++)
            {
                if (r.closed && l.Length > 0)
                {
                    if (i == l.Length) break;
                    var a = l[(i + l.Length - 1) % l.Length];
                    int d = l[i].row - a.row;
                    if (d <= 0) d += r.n;
                    pieces.Add(new Piece { road = r.number, down = a.node, up = l[i].node, length = d * 2, dear = Dear(r) });
                    continue;
                }
                int from = i == 0 ? 0 : l[i - 1].row, to = i == l.Length ? r.n - 1 : l[i].row;
                pieces.Add(new Piece { road = r.number, down = i == 0 ? -1 : l[i - 1].node, up = i == l.Length ? -1 : l[i].node, length = (to - from) * 2, dear = Dear(r) });
            }
        }
        /// <summary>How much dearer a metre of this road is than one of a street.</summary>
        static float Dear(OpenMap.Road r) => r.kind == RoadKind.Highway ? .8f : r.kind == RoadKind.Street ? 1 : r.kind == RoadKind.Gravel ? 1.5f : 2;
        /// <summary>A bend sharper than this (the cosine between both directions) is none that a car drives.</summary>
        public const float Sharpest = -.93f;
        // The direction of a way at one of its ends.
        Vector3 Heads(int way, bool atEnd)
        {
            var p = pieces[way / 2];
            var r = map.roads[p.road];
            bool up = (way & 1) == 0;
            int node = up == atEnd ? p.up : p.down, row = up == atEnd ? r.n - 1 : 0;
            foreach (var s in stops[p.road]) if (s.node == node) row = s.row;
            return r.Ahead(row) * (up ? 1 : -1);
        }
        int End(int way) => (way & 1) == 0 ? pieces[way / 2].up : pieces[way / 2].down;

        // From the end of each way to the end of all others. Nobody turns round at a crossing; at the end of a road he has to.
        void Measure()
        {
            var next = new List<int>[ways];
            for (int w = 0; w < ways; w++)
            {
                next[w] = new List<int>();
                int node = End(w);
                if (node < 0) { next[w].Add(w ^ 1); continue; }
                var h = Heads(w, true);
                for (int o = 0; o < ways; o++)
                {
                    if (End(o ^ 1) != node || o == (w ^ 1) || Vector3.Dot(h, Heads(o, false)) < Sharpest) continue;
                    // A few metres of road behind the last crossing lead nowhere.
                    if (End(o) >= 0 || pieces[o / 2].length >= Short) next[w].Add(o);
                }
                if (next[w].Count == 0) next[w].Add(w ^ 1);
            }
            var open = new Queue<int>();
            var waits = new bool[ways];
            for (int w = 0; w < ways; w++)
            {
                int row = w * ways;
                far[row + w] = 0;
                open.Enqueue(w);
                while (open.Count > 0)
                {
                    int a = open.Dequeue();
                    waits[a] = false;
                    foreach (int b in next[a])
                    {
                        var p = pieces[b / 2];
                        float c = far[row + a] + p.length * p.dear + (b == (a ^ 1) ? TurnRound : 0);
                        if (c >= far[row + b]) continue;
                        far[row + b] = c;
                        if (!waits[b]) { waits[b] = true; open.Enqueue(b); }
                    }
                }
            }
        }

        // --- Along one road -----------------------------------------------------------------------------------
        /// <summary>Metres from one row to another when one drives in this direction; below zero: it lies behind (on a ring nothing does).</summary>
        public static float Along(OpenMap.Road r, float from, float to, int dir)
        {
            float d = (to - from) * dir;
            if (r.closed) { d %= r.n; if (d < 0) d += r.n; }
            return d * 2;
        }
        /// <summary>Is this row on the road, so many rows away from its ends?</summary>
        public static bool Inside(OpenMap.Road r, float row, float margin = 0) => r.closed || row >= margin && row <= r.n - 1 - margin;
        /// <summary>The next crossing in this direction that is at least so many metres away. False: the road ends before one comes.</summary>
        public bool Next(int road, float row, int dir, float least, out Stop stop, out float metres) => Next(road, row, dir, least, out stop, out metres, out _);
        bool Next(int road, float row, int dir, float least, out Stop stop, out float metres, out int which)
        {
            var r = map.roads[road];
            var l = stops[road];
            stop = default;
            metres = 1e9f;
            which = -1;
            for (int i = 0; i < l.Length; i++)
            {
                float d = Along(r, row, l[i].row, dir);
                if (d < least || d >= metres) continue;
                metres = d;
                stop = l[i];
                which = i;
            }
            return which >= 0;
        }

        // --- Places on the net ----------------------------------------------------------------------------------
        /// <summary>The road that somebody here is on or beside; tar counts more than a trail. Looks near by first, and only when nothing is there through the whole land.</summary>
        public bool Locate(Vector3 p, out int road, out int row, bool pavedOnly = false, bool anywhere = true)
        {
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6];
            int k = map.Near(p.X, p.Z, s);
            road = row = -1;
            float best = 1e9f;
            for (int i = 0; i < k; i++)
            {
                if (pavedOnly && !s[i].Paved || Math.Abs(s[i].y - p.Y) > 7) continue;
                float d = Math.Max(0, s[i].away - s[i].half) + (s[i].Paved ? 0 : 3) + s[i].away * .1f;
                if (d < best) { best = d; road = s[i].road; row = s[i].row; }
            }
            if (road >= 0 || !anywhere) return road >= 0;
            foreach (var r in map.roads)
            {
                if (pavedOnly && !r.Paved) continue;
                float more = r.Paved ? 0 : 25;
                for (int i = 0; i < r.n; i += 4)
                {
                    float dx = r.x[i] - p.X, dz = r.z[i] - p.Z, d = MathF.Sqrt(dx * dx + dz * dz) + more;
                    if (d < best) { best = d; road = r.number; row = i; }
                }
            }
            return road >= 0;
        }
        /// <summary>A place to go to, with what is needed to ask for the way there again and again.</summary>
        public Aim Target(int road, int row)
        {
            var r = map.roads[road];
            var l = stops[road];
            if (!r.closed && l.Length > 1)
            {
                if (row < l[0].row && l[0].row * 2 < Short) row = l[0].row;
                int last = l[l.Length - 1].row;
                if (row > last && (r.n - 1 - last) * 2 < Short) row = last;
            }
            var a = new Aim { road = road, row = row };
            bool up = Next(road, row, 1, 0, out _, out a.toUp, out int i), down = Next(road, row, -1, .1f, out _, out a.toDown, out _);
            a.piece = firstPiece[road] + (up ? i : l.Length);
            if (!up) a.toUp = (r.n - 1 - row) * 2;
            if (!down) a.toDown = row * 2;
            return a;
        }
        public Aim Target(Vector3 p) => Locate(p, out int road, out int row) ? Target(road, row) : Nowhere;

        /// <summary>How far it is from a row of a road to that place, when one sets off in this direction. least: crossings nearer than that do not count, for somebody who leaves one.</summary>
        public float Left(int road, float row, int dir, in Aim to, float least = 0)
        {
            var r = map.roads[road];
            float dear = Dear(r), best = None;
            bool comes = Next(road, row, dir, least, out _, out float m, out int i);
            if (road == to.road)
            {
                float d = Along(r, row, to.row, dir);
                if (d >= 0 && (!comes || d <= m)) return d * dear;
            }
            if (!comes) m = (dir > 0 ? r.n - 1 - row : row) * 2;
            // The piece that he is on: the one before the crossing that comes, or behind it when he drives downwards.
            int l = stops[road].Length, piece = dir > 0 ? comes ? i : l : comes ? r.closed ? (i + 1) % l : i + 1 : 0, way = (firstPiece[road] + piece) * 2 + (dir > 0 ? 0 : 1);
            float there = Dear(map.roads[to.road]), up = far[way * ways + to.piece * 2] - to.toUp * there, down = far[way * ways + to.piece * 2 + 1] - to.toDown * there;
            // On his own piece, but behind him: far says nothing about a way round that ends where it began.
            if (to.piece * 2 == way) up = None;
            if (to.piece * 2 + 1 == way) down = None;
            best = Math.Min(up, down);
            return best > None / 2 ? None : m * dear + best;
        }
    }
}
