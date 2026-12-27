using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The other cars of the free city: a small number of them, always near the player. They keep their lane, their distance, stop at red
    /// lights and stop signs, turn at crossings, and slide away when they are hit. The cars that stand at the kerb belong here, too.
    /// </summary>
    public sealed class Traffic
    {
        public enum Way { Off, Lane, Cross, Loose }
        public sealed class Car
        {
            public Way way; public int model, tone, own; public Vector3 at; public float heading, pitch, roll, speed, wheel, brake, blink, half, nose, tail; public bool parked, alarm; public float along = -99;
            internal int i, j, d, lane, turn; internal float t, len, wait, stuck, angry, vx, vz, spin, rest; internal bool stopped; internal Vector2 p0, p1, p2, p3;   // node it drives to, way 0 north 1 east 2 south 3 west
        }
        public readonly Car[] cars; public readonly List<Car> loose = new List<Car>(); public float clock; readonly City city; readonly Random dice; readonly int NX, NZ; readonly int[] crossing; public readonly bool[] gone; readonly City.Thing[] parked; readonly Dictionary<int, List<int>> stand = new Dictionary<int, List<int>>(); readonly List<int> near = new List<int>(); float look; public int wanted;
        /// <summary>Half lengths and widths of the models.</summary>
        public readonly Vector3[] sizes; public const int Tones = 12;
        /// <summary>A hit: place, how hard. Someone sounds the horn.</summary>
        public Action<Vector3, float> onHit, onHorn;
        const float Wall = 48f; const int LooseMost = 14;

        public Traffic(City city, Vector3[] sizes, int most, int seed = 7)
        {
            this.city = city; this.sizes = sizes; dice = new Random(seed); NX = city.X.Length; NZ = city.Z.Length; cars = new Car[most]; wanted = most; for (int k = 0; k < most; k++) cars[k] = new Car { own = k }; crossing = new int[NX * NZ]; Array.Fill(crossing, -1);
            for (int k = 0; k < city.Crossings.Length; k++) { ref var c = ref city.Crossings[k]; crossing[c.i * NZ + c.j] = k; } parked = city.Things["parked"]; gone = new bool[parked.Length]; for (int k = 0; k < parked.Length; k++) { int key = Key(parked[k].at.X, parked[k].at.Z); if (!stand.TryGetValue(key, out var l)) stand[key] = l = new List<int>(); l.Add(k); }
        }
        static int Key(float x, float z) => ((int)MathF.Floor(x / Wall) + 512) * 1024 + (int)MathF.Floor(z / Wall) + 512;
        float Rnd => (float)dice.NextDouble();
        public static int ModelOf(float own, int models) => Math.Min(models - 1, (int)(own * 7.13f % 1 * models)); public static int ToneOf(float own) => (int)(own * 31.7f % 1 * Tones);

        // --- The net of streets ---------------------------------------------------------------------------------------------
        static readonly int[] DX = { 0, 1, 0, -1 }, DZ = { 1, 0, -1, 0 };
        bool Road(int i, int j, int d)
        {
            if (i < 1 || j < 1 || i > NX - 2 || j > NZ - 2) return false; int a = i + DX[d], b = j + DZ[d]; if (a < 1 || b < 1 || a > NX - 2 || b > NZ - 2) return false;
            return d == 0 ? city.Avenue(i, j) : d == 2 ? city.Avenue(i, j - 1) : d == 1 ? city.Street(i, j) : city.Street(i - 1, j);
        }
        float Half(int i, int j, int d) => (d & 1) == 0 ? city.WideX[i] : city.WideZ[j];
        static int Lanes(float half) => half > 10 ? 3 : half > 7 ? 2 : 1;
        float Side(int i, int j, int d, int lane) { float h = Half(i, j, d); int n = Lanes(h); return n == 1 ? 1.75f : (Math.Min(lane, n - 1) + .5f) * h / n; }
        // Where a lane meets a crossing: far from its middle by the width of the other road and the round corner.
        float Mouth(int i, int j, int d) => ((d & 1) == 0 ? city.WideZ[j] : city.WideX[i]) + city.Corner;
        Vector2 Spot(int i, int j, int d, int lane, float ahead) { float s = Side(i, j, d, lane); return new Vector2(city.X[i] + DX[d] * ahead + DZ[d] * s, city.Z[j] + DZ[d] * ahead - DX[d] * s); }

        /// <summary>0 red, 1 amber, 2 green for who comes along the avenue (false) or the street (true).</summary>
        public int Light(int k, bool street)
        {
            float t = (clock + k * 7.7f) % 26; if (street) t = (t + 13) % 26; return t < 9.8f ? 2 : t < 12f ? 1 : 0;
        }

        // --- Setting out ----------------------------------------------------------------------------------------------------
        public void Clear() { foreach (var c in cars) c.way = Way.Off; loose.Clear(); Array.Clear(gone, 0, gone.Length); near.Clear(); look = 0; }
        /// <summary>Makes room where the player is put down.</summary>
        public void Free(Vector3 at, float far) { foreach (var c in cars) if (c.way != Way.Off && (c.at - at).LengthSquared() < far * far) c.way = Way.Off; loose.RemoveAll(c => (c.at - at).LengthSquared() < far * far); foreach (int k in Around(at, 1)) if ((parked[k].at - at).LengthSquared() < 25) gone[k] = true; }

        bool Set(Car c, Vector3 eye, Vector3 ahead, float from, float to)
        {
            for (int q = 0; q < 6; q++)
            {
                float a = Rnd * 6.2832f, r = from + (to - from) * Rnd; float x = eye.X + MathF.Sin(a) * r, z = eye.Z + MathF.Cos(a) * r; int i = city.CellX(x) + (Rnd < .5f ? 1 : 0), j = city.CellZ(z) + (Rnd < .5f ? 1 : 0), d = dice.Next(4); int bi = i - DX[d], bj = j - DZ[d]; if (!Road(bi, bj, d)) continue;
                int lane = dice.Next(Lanes(Half(i, j, d))); Leave(c, bi, bj, d, lane); c.t = Rnd * MathF.Max(0, c.len - 6); var p = c.p0 + (c.p1 - c.p0) * (c.t / c.len); var off = new Vector3(p.X - eye.X, 0, p.Y - eye.Z); float gap = off.Length(); if (gap < from * .8f || gap < 130 && Vector3.Dot(off, ahead) > gap * .35f) continue;
                bool free = true; foreach (var o in cars) if (o != c && o.way != Way.Off && (o.at.X - p.X) * (o.at.X - p.X) + (o.at.Z - p.Y) * (o.at.Z - p.Y) < 196) { free = false; break; } if (!free) continue;
                c.model = dice.Next(sizes.Length); c.tone = dice.Next(Tones); Shape(c); c.speed = 8 + Rnd * 4; c.stuck = c.wait = c.angry = 0; c.parked = c.alarm = false; Move(c, 0); return true;
            }
            c.way = Way.Off; return false;
        }
        void Shape(Car c) { var s = sizes[c.model]; c.half = s.X; c.nose = s.Y; c.tail = s.Z; }
        // Starts along the road from node (i, j) in direction d.
        void Leave(Car c, int i, int j, int d, int lane)
        {
            c.way = Way.Lane; c.i = i + DX[d]; c.j = j + DZ[d]; c.d = d; c.lane = lane; c.p0 = Spot(i, j, d, lane, Mouth(i, j, d)); c.p1 = Spot(c.i, c.j, d, lane, -Mouth(c.i, c.j, d)); c.len = Vector2.Distance(c.p0, c.p1); c.t = 0; c.stopped = false; Choose(c);
        }
        // Which way at the next crossing: mostly straight on, right from the right lane, left from the left one.
        void Choose(Car c)
        {
            bool s = Road(c.i, c.j, c.d), r = Road(c.i, c.j, (c.d + 1) & 3), l = Road(c.i, c.j, (c.d + 3) & 3); int n = Lanes(Half(c.i, c.j, c.d)); float a = Rnd; bool right = c.lane == n - 1, left = c.lane == 0;
            c.turn = s && (a < .62f || !(r && right) && !(l && left)) ? 0 : r && (right || !l) && (a < .82f || !(l && left)) ? 1 : l ? 3 : r ? 1 : s ? 0 : 2; c.blink = c.turn == 1 ? 1 : c.turn == 3 ? -1 : 0;
        }
        void Enter(Car c)
        {
            int d = (c.d + c.turn) & 3, i = c.i, j = c.j; if (c.turn == 2 || !Road(i, j, d)) { c.way = Way.Off; return; } int n = Lanes(Half(i, j, d)), lane = c.turn == 1 ? n - 1 : c.turn == 3 ? 0 : Math.Min(c.lane, n - 1);
            var a = c.p1; var b = Spot(i, j, d, lane, Mouth(i, j, d)); float far = Vector2.Distance(a, b), k = c.turn == 0 ? .33f : .38f; c.p0 = a; c.p3 = b; c.p1 = a + new Vector2(DX[c.d], DZ[c.d]) * (far * k); c.p2 = b - new Vector2(DX[d], DZ[d]) * (far * k); c.len = c.turn == 0 ? far : far * 1.09f; c.d = d; c.lane = lane; c.t = Math.Max(0, c.t - 0); c.way = Way.Cross; c.wait = 0;
        }
        static Vector2 Curve(Car c, float u) { float w = 1 - u; return c.p0 * (w * w * w) + c.p1 * (3 * w * w * u) + c.p2 * (3 * w * u * u) + c.p3 * (u * u * u); }

        // --- Each step --------------------------------------------------------------------------------------------------------
        /// <summary>How many cars did the player just pass by a hand's breadth, fast? Asked once a picture.</summary>
        public int Close(in You you, out float gap)
        {
            int n = 0; gap = 9; var f = new Vector3(MathF.Sin(you.heading), 0, MathF.Cos(you.heading)); foreach (var c in cars)
            {
                if (c.way == Way.Off) { c.along = -99; continue; } var d = c.at - you.at; float along = Vector3.Dot(d, f), before = c.along; c.along = along; if (before <= 0 || along > 0 || before - along > 6 || c.way == Way.Loose) continue; float side = MathF.Abs(d.X * f.Z - d.Z * f.X), room = side - you.half - c.half; var v = you.velocity - new Vector3(MathF.Sin(c.heading), 0, MathF.Cos(c.heading)) * c.speed;
                if (room > 0 && room < 1.15f && MathF.Abs(MathF.Sin(c.heading - you.heading)) < .5f && v.Length() > 9 && you.velocity.Length() > 15) { n++; gap = Math.Min(gap, room); }
            }
            return n;
        }

        /// <summary>A body that the player's car is, for the others: place, heading, speed, size.</summary>
        public struct You { public Vector3 at, velocity, change; public float heading, spin, mass, inertia, half, nose, tail, spinChange; public Vector3 push; }

        public void Step(ref You you, Vector3 eye, Vector3 ahead, float dt)
        {
            clock += dt; look -= dt; if (look < 0) { look = .22f; near.Clear(); near.AddRange(Around(you.at, 1)); Settle(you.at, eye, ahead); }
            for (int k = 0; k < cars.Length; k++) { var c = cars[k]; if (c.way == Way.Lane || c.way == Way.Cross) Think(c, you, dt); else if (c.way == Way.Loose) Slip(c, dt); }
            for (int k = loose.Count - 1; k >= 0; k--) Slip(loose[k], dt); you.change = you.push = Vector3.Zero; you.spinChange = 0; Meet(ref you, dt);
        }
        List<int> Around(Vector3 p, int r)
        {
            var l = new List<int>(); int x = (int)MathF.Floor(p.X / Wall), z = (int)MathF.Floor(p.Z / Wall); for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++) if (stand.TryGetValue((x + a + 512) * 1024 + z + b + 512, out var s)) l.AddRange(s); return l;
        }
        /// <summary>The numbers of the cars that stand near a place.</summary>
        public List<int> Standing(Vector3 p, int rings) => Around(p, rings);

        // Who is far behind disappears and comes again further ahead.
        void Settle(Vector3 at, Vector3 eye, Vector3 ahead)
        {
            int set = 0; for (int k = 0; k < cars.Length; k++)
            {
                var c = cars[k]; if (k >= wanted) { if (c.way != Way.Off && Hidden(c, eye, ahead, 60)) c.way = Way.Off; continue; } if (c.way != Way.Off) { var o = c.at - at; float d = o.Length(); if (d > 250 || d > 110 && Vector3.Dot(o, ahead) < -d * .3f || c.stuck > 22 && Hidden(c, eye, ahead, 45) || c.way == Way.Loose && c.rest > 7 && Hidden(c, eye, ahead, 45)) c.way = Way.Off; else continue; }
                if (set++ < 2) Set(c, at, ahead, 95, 215);
            }
            for (int k = loose.Count - 1; k >= 0; k--) if ((loose[k].at - at).LengthSquared() > 260 * 260) loose.RemoveAt(k);
        }
        static bool Hidden(Car c, Vector3 eye, Vector3 ahead, float least) { var o = c.at - eye; float d = o.Length(); return d > least && Vector3.Dot(o, ahead) < d * .2f || d > 190; }
        /// <summary>Fills the streets at once, before the first picture.</summary>
        public void Fill(Vector3 at, Vector3 ahead) { for (int k = 0; k < wanted && k < cars.Length; k++) Set(cars[k], at, new Vector3(0, 0, 0), 26, 200); }

        void Think(Car c, in You you, float dt)
        {
            float half = Half(c.i, c.j, c.d), top = (half > 10 ? 17f : half > 7 ? 15f : 11.5f) * (.88f + .24f * (c.own * 37 % 10) / 10f), want = top; bool cross = c.way == Way.Cross; float left = c.len - c.t;
            if (cross) want = c.turn == 0 ? Math.Min(top, 13) : 6.2f + (c.turn == 3 ? 1.2f : 0);
            else
            {
                float turn = c.turn == 0 ? 13 : 6.4f; want = Math.Min(want, MathF.Sqrt(turn * turn + 2 * 2.6f * Math.Max(0, left - 1)));
                int k = crossing[c.i * NZ + c.j]; float line = left - 5.4f - c.nose; bool go = true;
                if (k >= 0)
                {
                    bool street = (c.d & 1) == 1; if (city.Crossings[k].light) { int l = Light(k, street); go = l == 2 || l == 1 && (line < c.speed * c.speed / 8f - 1 || line < -.5f) || line < -1.5f; if (go && line < 4 && line > -1.5f && (c.turn == 3 && Oncoming(c) || Athwart(c) || Full(c))) go = false; }
                    else { if (line < 1.2f && c.speed < .7f && !c.stopped) { c.stopped = true; c.wait = 0; } if (c.stopped) c.wait += dt; go = c.stopped && c.wait > .5f && !Busy(c, you) && !Full(c) || line < -2; }
                }
                if (!go) want = Math.Min(want, line < .3f ? 0 : MathF.Sqrt(2 * 2.8f * Math.Max(0, line - .2f)));
            }
            // Room to whoever is in front.
            float s = MathF.Sin(c.heading), z = MathF.Cos(c.heading), reach = 7 + c.speed * 2.1f; float gap = 1e9f, their = 0;
            foreach (var o in cars) if (o != c && o.way != Way.Off && !(c.stuck > 3 && o.way != Way.Loose && (c.own < o.own || c.stuck > 6) && MathF.Cos(o.heading - c.heading) < .6f)) Ahead(o.at, o.heading, o.speed, o.nose, o.tail, o.half); foreach (var o in loose) Ahead(o.at, o.heading, 0, o.nose, o.tail, o.half + .3f); float cars_ = gap; Ahead(you.at, you.heading, Vector3.Dot(you.velocity, new Vector3(s, 0, z)), you.nose, you.tail, you.half); bool person = gap < cars_;
            void Ahead(Vector3 p, float h, float v, float nose, float tail, float wide)
            {
                float dx = p.X - c.at.X, dz = p.Z - c.at.Z, f = dx * s + dz * z; if (f < 0 || f > reach + 6) return; float r = Math.Abs(dx * z - dz * s), way = MathF.Cos(h - c.heading), across = Math.Abs(MathF.Sin(h - c.heading)); float room = c.half + wide * Math.Abs(way) + 2 * across + .35f; if (r > room) return;
                float g = f - c.nose - (way > 0 ? -tail : nose) * Math.Abs(way) - wide * across; if (g < gap) { gap = g; their = Math.Max(0, v * way); }
            }
            if (gap < 1e8f) { float allow = gap < 1.6f ? 0 : their + (gap - 1.6f) * .55f; want = Math.Min(want, allow); } float a = Math.Clamp((want - c.speed) * 2.2f, -7.5f, 2.3f); c.speed = Math.Max(0, c.speed + a * dt); c.brake += ((a < -.7f || c.speed < .3f ? 1 : 0) - c.brake) * Math.Min(1, dt * 14);
            if (c.speed < .4f) c.stuck += dt; else c.stuck = 0; if (person && c.speed < .4f && their < .5f) { c.angry += dt; if (c.angry > 2.6f) { c.angry = -3 - Rnd * 4; onHorn?.Invoke(c.at, 1); } } else if (!person) c.angry = 0; Move(c, dt);
        }
        // Someone from the other side while turning left.
        bool Oncoming(Car c)
        {
            int d = (c.d + 2) & 3; foreach (var o in cars) { if (o == c || o.i != c.i || o.j != c.j) continue; if (o.way == Way.Lane && o.d == d && o.turn != 3 && o.speed > 1.5f && o.len - o.t < 30) return true; } return CrossedBy(c, d);
        }
        // Someone of the other road is still on the crossing.
        bool Athwart(Car c) { foreach (var o in cars) if (o != c && o.way == Way.Cross && o.i == c.i && o.j == c.j && Math.Abs(MathF.Sin(o.heading - c.heading)) > .3f && o.len - o.t > 3) return true; return false; }
        // No room on the other side: who drives in now would block the crossing.
        bool Full(Car c)
        {
            int d = (c.d + c.turn) & 3, n = Lanes(Half(c.i, c.j, d)), lane = c.turn == 1 ? n - 1 : c.turn == 3 ? 0 : Math.Min(c.lane, n - 1); var p = Spot(c.i, c.j, d, lane, Mouth(c.i, c.j, d) + 4.5f); foreach (var o in cars) if (o != c && o.way != Way.Off && o.speed < 3 && Math.Abs(o.at.X - p.X) < (DX[d] != 0 ? 6 : 1.8f) && Math.Abs(o.at.Z - p.Y) < (DZ[d] != 0 ? 6 : 1.8f)) return true; return false;
        }
        bool CrossedBy(Car c, int d) { foreach (var o in cars) if (o != c && o.way == Way.Cross && o.i == c.i && o.j == c.j && o.turn == 0 && o.d == d) return true; return false; }
        bool Busy(Car c, in You you)
        {
            float x = city.X[c.i], z = city.Z[c.j], w = city.WideX[c.i] + 1, h = city.WideZ[c.j] + 1; foreach (var o in cars) if (o != c && o.way != Way.Off && o.way != Way.Lane && Math.Abs(o.at.X - x) < w && Math.Abs(o.at.Z - z) < h) return true; return Math.Abs(you.at.X - x) < w && Math.Abs(you.at.Z - z) < h;
        }

        void Move(Car c, float dt)
        {
            float go = c.speed * dt; c.t += go; if (c.t >= c.len) { float over = c.t - c.len; if (c.way == Way.Lane) { Enter(c); if (c.way == Way.Off) return; c.t = over; } else { Leave(c, c.i, c.j, c.d, c.lane); c.t = over; } }
            Vector2 p, h; if (c.way == Way.Lane) { h = (c.p1 - c.p0) / c.len; p = c.p0 + h * c.t; } else { float u = Math.Min(1, c.t / c.len); p = Curve(c, u); h = Curve(c, Math.Min(1, u + .02f)) - Curve(c, Math.Max(0, u - .02f)); }
            Lay(c, p.X, p.Y, MathF.Atan2(h.X, h.Y)); c.wheel = (c.wheel + go / .29f) % 6.28318f;
        }
        void Lay(Car c, float x, float z, float heading)
        {
            float s = MathF.Sin(heading), k = MathF.Cos(heading), a = city.Height(x + s * 1.3f, z + k * 1.3f), b = city.Height(x - s * 1.3f, z - k * 1.3f), l = city.Height(x - k * .7f, z + s * .7f), r = city.Height(x + k * .7f, z - s * .7f); c.at = new Vector3(x, (a + b) * .5f, z); c.heading = heading; c.pitch = MathF.Atan2(b - a, 2.6f); c.roll = MathF.Atan2(r - l, 1.4f);
        }

        // --- Cars that were hit -------------------------------------------------------------------------------------------------
        void Slip(Car c, float dt)
        {
            float v = MathF.Sqrt(c.vx * c.vx + c.vz * c.vz); if (v < .25f && Math.Abs(c.spin) < .15f) { c.vx = c.vz = c.spin = c.speed = 0; c.rest += dt; return; } c.rest = 0;
            // It rolls along its length and scrapes sideways.
            float s = MathF.Sin(c.heading), k = MathF.Cos(c.heading), along = c.vx * s + c.vz * k, side = c.vx * k - c.vz * s; along -= Math.Clamp(along, -2.4f * dt, 2.4f * dt); side -= Math.Clamp(side, -7.5f * dt, 7.5f * dt); c.spin -= Math.Clamp(c.spin, -3.2f * dt, 3.2f * dt); c.vx = along * s + side * k; c.vz = along * k - side * s; c.speed = along; c.wheel = (c.wheel + along * dt / .29f) % 6.28318f;
            float x = c.at.X + c.vx * dt, z = c.at.Z + c.vz * dt, h = c.heading + c.spin * dt; Lay(c, x, z, h);
            Span<Vector3> at = stackalloc Vector3[8], way = stackalloc Vector3[8]; Span<float> deep = stackalloc float[8]; int n = city.Touch(c.at, new Vector3(k, 0, -s), new Vector3(s, 0, k), c.half, c.nose, c.tail, at, way, deep);
            for (int q = 0; q < n; q++) { float into = -(c.vx * way[q].X + c.vz * way[q].Z); if (into > 0) { c.vx += way[q].X * into * 1.25f; c.vz += way[q].Z * into * 1.25f; c.spin *= .6f; } x += way[q].X * Math.Min(.3f, deep[q]) * .5f; z += way[q].Z * Math.Min(.3f, deep[q]) * .5f; } if (n > 0) Lay(c, x, z, h);
            // It may take others with it.
            if (v > 2) foreach (var o in cars) if (o != c && o.way != Way.Off && o.way != Way.Loose && (o.at - c.at).LengthSquared() < 9) { Vector3 d = o.at - c.at; d.Y = 0; d = Vector3.Normalize(d); float into = c.vx * d.X + c.vz * d.Z; if (into < 1.5f) continue; Let(o); o.vx += d.X * into * .6f; o.vz += d.Z * into * .6f; o.spin += (Rnd - .5f) * 2; c.vx -= d.X * into * .6f; c.vz -= d.Z * into * .6f; onHit?.Invoke((o.at + c.at) * .5f, into * .6f); }
        }
        void Let(Car c) { if (c.way == Way.Loose) return; float v = c.parked ? 0 : c.speed; c.way = Way.Loose; c.alarm = true; c.vx = MathF.Sin(c.heading) * v; c.vz = MathF.Cos(c.heading) * v; c.spin = 0; c.rest = 0; c.brake = 1; c.blink = 0; }

        // --- The player's car against all others -----------------------------------------------------------------------------------
        void Meet(ref You you, float dt)
        {
            foreach (var c in cars) if (c.way != Way.Off) Hit(ref you, c, dt); for (int k = loose.Count - 1; k >= 0; k--) Hit(ref you, loose[k], dt);
            foreach (int k in near)
            {
                if (gone[k]) continue; ref var p = ref parked[k]; float dx = p.at.X - you.at.X, dz = p.at.Z - you.at.Z; if (dx * dx + dz * dz > 27) continue; probe.model = ModelOf(p.own, sizes.Length); probe.tone = ToneOf(p.own); probe.at = p.at; probe.heading = p.turn; Shape(probe); probe.way = Way.Lane; probe.parked = true; probe.speed = 0; if (!Overlap(you, probe, out _, out _, out _)) continue;
                gone[k] = true; if (loose.Count >= LooseMost) { int far = 0; for (int q = 1; q < loose.Count; q++) if ((loose[q].at - you.at).LengthSquared() > (loose[far].at - you.at).LengthSquared()) far = q; loose.RemoveAt(far); } var c = new Car { own = k, model = probe.model, tone = probe.tone, at = p.at, heading = p.turn, parked = true, way = Way.Lane }; Shape(c); Lay(c, p.at.X, p.at.Z, p.turn); loose.Add(c); Hit(ref you, c, dt);
            }
        }
        readonly Car probe = new Car();

        static bool Overlap(in You a, Car b, out Vector2 normal, out float deep, out Vector2 where)
        {
            // Two turned boxes: the side on which they overlap least shows the way out.
            normal = default; deep = 1e9f; where = default; float as_ = MathF.Sin(a.heading), ac = MathF.Cos(a.heading), bs = MathF.Sin(b.heading), bc = MathF.Cos(b.heading); var af = new Vector2(as_, ac); var ar = new Vector2(ac, -as_); var bf = new Vector2(bs, bc); var br = new Vector2(bc, -bs);
            float al = (a.nose - a.tail) / 2, bl = (b.nose - b.tail) / 2; var am = new Vector2(a.at.X, a.at.Z) + af * ((a.nose + a.tail) / 2); var bm = new Vector2(b.at.X, b.at.Z) + bf * ((b.nose + b.tail) / 2); var d = bm - am;
            Span<Vector2> axes = stackalloc Vector2[4]; axes[0] = af; axes[1] = ar; axes[2] = bf; axes[3] = br;
            for (int k = 0; k < 4; k++) { var x = axes[k]; float gap = Vector2.Dot(d, x), ra = al * Math.Abs(Vector2.Dot(af, x)) + a.half * Math.Abs(Vector2.Dot(ar, x)), rb = bl * Math.Abs(Vector2.Dot(bf, x)) + b.half * Math.Abs(Vector2.Dot(br, x)), over = ra + rb - Math.Abs(gap); if (over <= 0) return false; if (over < deep) { deep = over; normal = gap < 0 ? -x : x; } }
            // Where: the middle of all corners of one that lie in the other.
            Vector2 sum = default; int n = 0; for (int k = 0; k < 4; k++) { float u = (k & 1) == 0 ? 1 : -1, w = k < 2 ? 1 : -1; var p = am + af * (al * w) + ar * (a.half * u); var q = p - bm; if (Math.Abs(Vector2.Dot(q, bf)) < bl + .05f && Math.Abs(Vector2.Dot(q, br)) < b.half + .05f) { sum += p; n++; } p = bm + bf * (bl * w) + br * (b.half * u); q = p - am; if (Math.Abs(Vector2.Dot(q, af)) < al + .05f && Math.Abs(Vector2.Dot(q, ar)) < a.half + .05f) { sum += p; n++; } } where = n > 0 ? sum / n : am + d * .5f; return true;
        }

        void Hit(ref You you, Car c, float dt)
        {
            float dx = c.at.X - you.at.X, dz = c.at.Z - you.at.Z; if (dx * dx + dz * dz > 36 || Math.Abs(c.at.Y - you.at.Y) > 2.2f || !Overlap(you, c, out var n, out float deep, out var p)) return;
            const float M = 1180, I = 1750; if (c.way != Way.Loose) { c.vx = MathF.Sin(c.heading) * (c.parked ? 0 : c.speed); c.vz = MathF.Cos(c.heading) * (c.parked ? 0 : c.speed); c.spin = 0; } var a = p - new Vector2(you.at.X, you.at.Z); var b = p - new Vector2(c.at.X, c.at.Z);
            // Turning to the right is positive, seen from above.
            Vector2 At(Vector2 v, float w, Vector2 r) => v + new Vector2(r.Y, -r.X) * w; var va = At(new Vector2(you.velocity.X + you.change.X, you.velocity.Z + you.change.Z), you.spin + you.spinChange, a); var vb = At(new Vector2(c.vx, c.vz), c.spin, b); float into = Vector2.Dot(va - vb, n);
            float ca = a.Y * n.X - a.X * n.Y, cb = b.Y * n.X - b.X * n.Y, share = 1 / (1 / you.mass + 1 / M + ca * ca / you.inertia + cb * cb / I); c.at.X += n.X * deep * .5f; c.at.Z += n.Y * deep * .5f; you.push -= new Vector3(n.X, 0, n.Y) * Math.Min(deep * .35f, .08f); if (into <= .02f) return;
            float push = into * share * 1.18f; var slip = va - vb - n * into; float sl = slip.Length(); var f = sl > .1f ? slip / sl * Math.Min(push * .22f, sl * share * .3f) : Vector2.Zero; var j = n * push + f; you.change -= new Vector3(j.X, 0, j.Y) / you.mass; you.spinChange -= Math.Clamp((a.Y * j.X - a.X * j.Y) / you.inertia, -1.6f, 1.6f) * .7f;
            if (into > 1.2f || c.way == Way.Loose) { if (c.way != Way.Loose) { bool was = c.parked; Let(c); if (was) c.speed = 0; } c.vx += j.X / M; c.vz += j.Y / M; c.spin += Math.Clamp((b.Y * j.X - b.X * j.Y) / I, -4, 4); c.rest = 0; } else if (!c.parked) c.speed = Math.Max(0, c.speed + (n.X * MathF.Sin(c.heading) + n.Y * MathF.Cos(c.heading)) * push / M);
            if (into > .8f) onHit?.Invoke(new Vector3(p.X, you.at.Y + .5f, p.Y), into);
        }
    }
}
