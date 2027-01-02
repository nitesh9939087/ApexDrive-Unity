using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Somebody of the town: walks along the pavement, stands and talks, or waits for the person.</summary>
    public sealed class Soul
    {
        public bool on, told, crossing; public int who, born, road, hand = 1, dir = 1, mate = -1; public float row, aside, pace, way, speed, wait, scared, fleeX, fleeZ, stuck; public Vector3 place; public Act act;
        /// <summary>A soul that belongs to a job goes where the job says: to this place, and stands there then.</summary>
        public Vector3 goal; public bool arrived; public float face; public Act then = Act.Idle;
    }

    /// <summary>
    /// The life of the streets round the viewer: cars that keep their lane, slow down for bends, wait where somebody else turns and choose their way at every
    /// corner, and people who walk round the blocks, cross where the bars are and jump out of the way of a car. Nothing exists far away. Plain C#, no Unity.
    /// </summary>
    public sealed class Streets
    {
        public const int MostCars = 24, MostSouls = 30; public const float Sight = 300, Walks = 150;
        public readonly OpenMap map; public readonly Mover[] cars = new Mover[MostCars]; public readonly Soul[] souls = new Soul[MostSouls + 6]; public int wantCars = 14, wantSouls = 16; public int looks = 9; EndlessRoad.Dice dice; readonly List<OpenMap.Road> paved = new List<OpenMap.Road>(); float rows, shares; int born;
        /// <summary>A car that hoots at the person because he stands in its way, or null.</summary>
        public Mover hoot;

        // Where the roads meet, for each road in the order of its rows.
        struct Corner { public int joint, other, row, rowThere; } readonly List<Corner>[] corners; sealed class Claim { public int by = -1, road = -1, many; public float until; } readonly Claim[] claims;
        // What a car is about to do: the corner that it has decided about, where to turn, and the curve that it is on.
        sealed class Plan { public int road, dir, corner = -1, next = -1, nextDir, nextLane, holds = -1, lane; public float row, curve, curveLong, still, patience; public bool turns; public Vector3 a, b, c, d; } readonly Plan[] plans = new Plan[MostCars];
        /// <summary>What else moves or stands there: the car of the person, the person himself, the cars of other people.</summary>
        public struct Thing { public float x, z, speedX, speedZ, half, wide, way; public bool person, siren; } readonly List<Thing> things = new List<Thing>(); float time; int beat;

        public Streets(OpenMap map, int seed = 11)
        {
            this.map = map; dice = new EndlessRoad.Dice(seed * 77 + 5); for (int i = 0; i < cars.Length; i++) { cars[i] = new Mover { number = i }; plans[i] = new Plan(); } for (int i = 0; i < souls.Length; i++) souls[i] = new Soul(); foreach (var r in Rides.All) shares += r.share; corners = new List<Corner>[map.roads.Count]; for (int i = 0; i < corners.Length; i++) corners[i] = new List<Corner>();
            for (int i = 0; i < map.joints.Count; i++) { var j = map.joints[i]; if (!map.roads[j.a].Paved || !map.roads[j.b].Paved) continue; corners[j.a].Add(new Corner { joint = i, other = j.b, row = j.rowA, rowThere = j.rowB }); corners[j.b].Add(new Corner { joint = i, other = j.a, row = j.rowB, rowThere = j.rowA }); } foreach (var l in corners) l.Sort((a, b) => a.row.CompareTo(b.row)); claims = new Claim[map.joints.Count]; for (int i = 0; i < claims.Length; i++) claims[i] = new Claim(); foreach (var r in map.roads) if (r.Paved) { paved.Add(r); rows += r.n; }
        }

        /// <summary>A car that has broken down and stands at the side of a road, for the road service.</summary>
        public Mover broken; public Mover Park(Vector3 at, Vector3 ahead) { var all = Array.FindAll(Rides.All, r => r.painted && !r.heavy); return broken = new Mover { number = MostCars, on = true, born = ++born, ride = all[dice.Of(all.Length)], coat = dice.Of(Rides.Paints.Length), place = at, ahead = ahead, loose = true }; }
        public void Clear() { broken = null; for (int i = MostSouls; i < souls.Length; i++) souls[i].on = false; foreach (var c in cars) c.on = false; for (int i = 0; i < MostSouls; i++) souls[i].on = false; foreach (var c in claims) { c.by = c.road = -1; c.many = 0; } things.Clear(); hoot = null; fresh = true; } bool fresh = true; Vector3 eyeWas;
        /// <summary>Who wants to add things of his own in each step (the police) is asked here.</summary>
        public Action<Streets> Joins; public void Begin() { things.Clear(); Joins?.Invoke(this); } public void Add(in Thing t) => things.Add(t);

        static float LaneAt(OpenMap.Road r, int lane) => r.kind == RoadKind.Highway ? lane == 0 ? 5.55f : 1.95f : 2.05f;
        // The middle of a lane between two rows.
        Vector3 On(OpenMap.Road r, float row, float side, out Vector3 ahead)
        {
            if (r.closed) { row %= r.n; if (row < 0) row += r.n; } else row = Math.Clamp(row, 0, r.n - 1.001f); int i = (int)row; float f = row - i; var a = r.At(i, side); var b = r.At(i + 1, side); ahead = Vector3.Normalize(Vector3.Lerp(r.Ahead(i), r.Ahead(i + 1), f)); return Vector3.Lerp(a, b, f);
        }
        static bool Inside(OpenMap.Road r, float row, int margin = 0) => r.closed || row >= margin && row <= r.n - 1 - margin;

        /// <summary>One step. eye: where the viewer is; ahead: where he looks.</summary>
        public void Step(Vector3 eye, Vector3 ahead, float dt)
        {
            time += dt; beat++; hoot = null;
            // Who was carried to another place finds it full of life already, and not only what comes from afar.
            if (!fresh && (eye - eyeWas).LengthSquared() > 80 * 80) { fresh = true; for (int i = 0; i < cars.Length; i++) if (cars[i].on && (cars[i].place - eye).LengthSquared() > 130 * 130) Gone(i); for (int i = 0; i < MostSouls; i++) if (souls[i].on && (souls[i].place - eye).LengthSquared() > 80 * 80) souls[i].on = false; } eyeWas = eye;
            if (fresh) { fresh = false; for (int i = 0; i < 900; i++) { Hire(eye, ahead, 45); Meet(eye, ahead, 14); } } else if (beat % 7 == 0) { Hire(eye, ahead, 150); Meet(eye, ahead, 62); }
            for (int i = 0; i < cars.Length; i++) { var m = cars[i]; if (!m.on) continue; float dx = m.place.X - eye.X, dz = m.place.Z - eye.Z, d2 = dx * dx + dz * dz; if (d2 > (Sight + 50) * (Sight + 50) || plans[i].patience > 14 && d2 > 70 * 70) { Gone(i); continue; } Drive(i, dt); }
            for (int i = 0; i < souls.Length; i++) { var s = souls[i]; if (!s.on) continue; if (i >= MostSouls) { Sent(s, dt); continue; } float dx = s.place.X - eye.X, dz = s.place.Z - eye.Z; if (dx * dx + dz * dz > (Walks + 25) * (Walks + 25)) { s.on = false; continue; } Stroll(s, dt); }
        }
        int CarsNow { get { int n = 0; foreach (var c in cars) if (c.on) n++; return n; } } int SoulsNow { get { int n = 0; for (int i = 0; i < MostSouls; i++) if (souls[i].on) n++; return n; } }

        // --- Cars ---------------------------------------------------------------------------------------------
        void Gone(int i) { cars[i].on = false; Free(i); } void Free(int i) { var p = plans[i]; if (p.holds < 0) return; var c = claims[p.holds]; if (--c.many <= 0) { c.by = c.road = -1; c.many = 0; } p.holds = -1; }
        void Hire(Vector3 eye, Vector3 ahead, float least)
        {
            if (CarsNow >= Math.Min(wantCars, MostCars)) return; float pick = dice.Next() * rows; OpenMap.Road r = paved[0]; foreach (var q in paved) { r = q; if ((pick -= q.n) < 0) break; } float row = dice.Next() * (r.n - 1); int dir = dice.Next() < .5f ? 1 : -1, lane = r.kind == RoadKind.Highway && dice.Next() < .35f ? 1 : 0; var at = On(r, row, dir * LaneAt(r, lane), out var h); float dx = at.X - eye.X, dz = at.Z - eye.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < least || d > Sight || dice.Next() < d / Sight * .65f) return;
            // Nobody sees it come into being: far away, or behind the viewer.
            if (least > 100 && d < 230 && (dx * ahead.X + dz * ahead.Z) / d > .35f) return; if (!Inside(r, row, 14)) return; foreach (var c in corners[r.number]) if (Math.Abs(c.row - row) < 12) return; foreach (var o in cars) if (o.on && (o.place - at).LengthSquared() < 26 * 26) return; foreach (var t in things) if ((t.x - at.X) * (t.x - at.X) + (t.z - at.Z) * (t.z - at.Z) < 30 * 30) return;
            int k = 0; while (k < cars.Length && cars[k].on) k++; if (k == cars.Length) return; var m = cars[k]; var p = plans[k]; float luck = dice.Next() * shares; Ride ride = Rides.All[0]; foreach (var q in Rides.All) { ride = q; if ((luck -= q.share) < 0) break; } if (ride.heavy && r.kind != RoadKind.Highway && ride.half > 5) return;
            m.on = true; m.born = ++born; m.ride = ride; m.coat = dice.Of(Math.Max(ride.painted || ride.model > 0 ? Rides.Paints.Length : ride.coats, 1)); m.place = at; m.ahead = h * dir; m.roll = 0; m.brake = m.sideways = m.give = 0; m.loose = false; m.want = dice.In(.86f, 1.1f); p.road = r.number; p.dir = dir; p.row = row; p.lane = lane; p.corner = p.next = p.holds = -1; p.turns = false; p.still = p.patience = 0; m.speed = Pace(m, p, r) * .8f;
        }
        float Pace(Mover m, Plan p, OpenMap.Road r) { float bend = 0; for (int k = 0; k < 9; k++) bend = Math.Max(bend, Math.Abs(r.bend[r.Wrap((int)p.row + k * 2 * p.dir)])); float v = r.kind == RoadKind.Highway ? p.lane == 1 ? 27 : 22 : 12.5f; if (m.ride.heavy) v *= .82f; return Math.Min(v * m.want, MathF.Sqrt(3.6f / Math.Max(bend, .004f))); }

        void Drive(int i, float dt)
        {
            var m = cars[i]; var p = plans[i]; var r = map.roads[p.road]; if (m.loose) { Loose(m, p, dt); return; } float want = Pace(m, p, r), stop = 1e9f;
            if (!p.turns)
            {
                int at = Next(p, r, out float far); if (at >= 0)
                {
                    var c = corners[p.road][at]; var o = map.roads[c.other]; if (far < 60 && p.corner != c.joint) Choose(m, p, r, c, o); float before = o.half + 2.6f, line = far - before; if (p.corner == c.joint)
                    {
                        bool turn = p.next >= 0, high = r.kind == RoadKind.Highway && !turn; if (turn) want = Math.Min(want, MathF.Sqrt(5.5f * 5.5f + 2 * 2.6f * Math.Max(0, line)));
                        if (p.holds != c.joint && line < (high ? 40 : 16)) { var q = claims[c.joint]; bool free = q.many == 0 || q.until < time || !turn && q.road == p.road; if (free && !high && o.kind == RoadKind.Highway && Comes(map.joints[c.joint], o)) free = false; if (high) free = true; if (free) { Free(i); if (q.until < time) q.many = 0; q.many++; q.by = i; q.road = turn ? -2 : p.road; q.until = time + 9; p.holds = c.joint; } else if (line > -1) stop = Math.Max(0, line - m.ride.half - .5f); }
                        if (turn && line <= 0) Turn(m, p, r, c, o);
                    }
                }
                else if (!r.closed && (p.dir > 0 ? r.n - 1 - p.row : p.row) * 2 < 8) { Gone(i); return; }
            }
            // A siren behind it: to the kerb, and slowly, until it is past.
            float aside = 0; foreach (var t in things) { if (!t.siren) continue; float dx = t.x - m.place.X, dz = t.z - m.place.Z, f = dx * m.ahead.X + dz * m.ahead.Z; if (f < 9 && f > -65 && dx * dx + dz * dz - f * f < 64) aside = 1.1f; } m.give += Math.Clamp(aside - m.give, -.8f * dt, 1.6f * dt); if (aside > 0) want = Math.Min(want, r.kind == RoadKind.Highway ? 15 : 6);
            // Who is before it: another car of the town, the person, somebody who crosses.
            var h = m.ahead; var right = new Vector3(h.Z, 0, -h.X); float reach = 9 + m.speed * 2.2f; bool person = false; void See(float x, float z, float vx, float vz, float half, float wide, bool who)
            {
                float dx = x - m.place.X, dz = z - m.place.Z, f = dx * h.X + dz * h.Z; if (f < 0 || f > reach + half) return; float s = Math.Abs(dx * right.X + dz * right.Z), v = vx * h.X + vz * h.Z; if (s > m.ride.wide + wide + .25f || !who && v < -2) return; float gap = f - m.ride.half - half - 1.9f; v = Math.Max(0, v); gap += v * v / 9; if (gap < stop) { stop = Math.Max(0, gap); person = who; }
            }
            if (broken != null) See(broken.place.X, broken.place.Z, 0, 0, broken.ride.half, broken.ride.wide - .3f, false); for (int k = 0; k < cars.Length; k++) { var o = cars[k]; if (k != i && o.on && Math.Abs(o.place.Y - m.place.Y) < 4) See(o.place.X, o.place.Z, o.ahead.X * o.speed, o.ahead.Z * o.speed, o.ride.half, o.ride.wide, false); } foreach (var t in things) See(t.x, t.z, t.speedX, t.speedZ, t.half, t.wide, true); foreach (var s in souls) if (s.on && (s.crossing || s.scared > 0)) See(s.place.X, s.place.Z, 0, 0, .4f, .5f, false);
            if (stop < 1e8f) want = Math.Min(want, MathF.Sqrt(2 * 3.4f * stop)); float d = want - m.speed, gain = Math.Clamp(d * 2.4f, -8.5f, m.ride.heavy ? 1.2f : 2.3f); m.speed = Math.Max(0, m.speed + gain * dt); m.brake = gain < -1.2f || m.speed < .3f ? 1 : 0; p.still = m.speed < .4f ? p.still + dt : 0; p.patience = m.speed < .4f ? p.patience + dt : Math.Max(0, p.patience - dt * 3); if (person && p.still > 2.5f && p.still % 5 < dt) hoot = m;
            float go = m.speed * dt; m.roll += go / m.ride.radius; var was = m.ahead; if (p.turns)
            {
                p.curve += go / Math.Max(1, p.curveLong); float u = Math.Min(1, p.curve), w = 1 - u; m.place = p.a * (w * w * w) + p.b * (3 * w * w * u) + p.c * (3 * w * u * u) + p.d * (u * u * u); var t = (p.b - p.a) * (3 * w * w) + (p.c - p.b) * (6 * w * u) + (p.d - p.c) * (3 * u * u); t.Y = 0; if (t.LengthSquared() > 1e-4f) m.ahead = Vector3.Normalize(t); if (u >= 1) { p.turns = false; Free(i); p.corner = -1; }
            }
            else
            {
                p.row += go * p.dir / 2; if (r.closed) { if (p.row >= r.n) p.row -= r.n; else if (p.row < 0) p.row += r.n; } var to = On(r, p.row, p.dir * (LaneAt(r, p.lane) + m.give), out var a); a *= p.dir; float pull = 1 - MathF.Exp(-6 * dt); m.place = new Vector3(to.X, to.Y, to.Z); m.ahead = Vector3.Normalize(Vector3.Lerp(m.ahead, a, pull)); if (p.holds >= 0) { var j = map.joints[p.holds]; float dx = m.place.X - j.x, dz = m.place.Z - j.z; if (dx * m.ahead.X + dz * m.ahead.Z > 9 + m.ride.half) Free(i); }
            }
            float turned = was.X * m.ahead.Z - was.Z * m.ahead.X; m.sideways += (turned / Math.Max(dt, 1e-3f) * m.speed - m.sideways) * (1 - MathF.Exp(-5 * dt));
        }
        // Is somebody fast on the highway just before this corner? Then whoever wants to get onto it waits.
        bool Comes(OpenMap.Joint j, OpenMap.Road o) { foreach (var c in cars) { if (!c.on || plans[c.number].road != o.number || plans[c.number].turns) continue; float dx = j.x - c.place.X, dz = j.z - c.place.Z, f = dx * c.ahead.X + dz * c.ahead.Z; if (f > -6 && f < 14 + c.speed * 2.4f) return true; } foreach (var t in things) { float dx = j.x - t.x, dz = j.z - t.z, v = MathF.Sqrt(t.speedX * t.speedX + t.speedZ * t.speedZ); if (v < 4) continue; float f = (dx * t.speedX + dz * t.speedZ) / v; if (f > 0 && f < 10 + v * 2.4f && dx * dx + dz * dz < (20 + v * 2.4f) * (20 + v * 2.4f)) return true; } return false; }

        // The next corner on its way: which one, and how many metres.
        int Next(Plan p, OpenMap.Road r, out float far)
        {
            int best = -1; far = 1e9f; var l = corners[r.number]; for (int k = 0; k < l.Count; k++) { float d = (l[k].row - p.row) * p.dir; if (r.closed) { d %= r.n; if (d < 0) d += r.n; } d *= 2; if (d < 0 || d >= far) continue; far = d; best = k; } return best;
        }
        void Choose(Mover m, Plan p, OpenMap.Road r, Corner c, OpenMap.Road o)
        {
            p.corner = c.joint; p.next = -1; bool on = Inside(r, c.row + p.dir * 12, 6), plus = Inside(o, c.rowThere + 12, 6), minus = Inside(o, c.rowThere - 12, 6); if (m.ride.heavy && m.ride.half > 5 && on) return; float a = on ? r.kind == RoadKind.Highway ? 3 : 1.3f : 0, b = plus ? 1 : 0, d = minus ? 1 : 0, luck = dice.Next() * (a + b + d); if (a + b + d <= 0 || luck < a) return; p.next = o.number; p.nextDir = luck < a + b ? 1 : -1; p.nextLane = 0; if (!on && !plus && !minus) p.next = -1;
        }
        void Turn(Mover m, Plan p, OpenMap.Road r, Corner c, OpenMap.Road o)
        {
            p.nextLane = 0; float row = c.rowThere + p.nextDir * (r.half + 3.4f) / 2; p.a = m.place; p.d = On(o, row, p.nextDir * LaneAt(o, 0), out var h); h *= p.nextDir; var gap = p.d - p.a; float l = gap.Length(); p.b = p.a + m.ahead * (l * .42f); p.c = p.d - h * (l * .42f); p.b.Y = p.a.Y + gap.Y / 3; p.c.Y = p.d.Y - gap.Y / 3; p.curveLong = l * 1.12f; p.curve = 0; p.turns = true; p.road = o.number; p.dir = p.nextDir; p.row = o.closed ? (row % o.n + o.n) % o.n : row; p.lane = 0; p.next = -1;
        }
        // Somebody has run into it: the body (World/StreetView.cs) goes where the knock sends it, then it finds its lane again.
        void Loose(Mover m, Plan p, float dt) { m.looseFor -= dt; m.brake = 1; m.speed = 0; if (m.looseFor > 0) return; if (Back(m, p)) { m.loose = false; p.patience = 0; } else { m.looseFor = 3; p.patience += 6; } }
        bool Back(Mover m, Plan p)
        {
            if (p.turns) { p.turns = false; } var r = map.roads[p.road]; float best = 1e9f, row = p.row; for (int k = -14; k < 15; k++) { int q = r.Wrap((int)p.row + k); var a = r.At(q, p.dir * LaneAt(r, p.lane)); float dx = a.X - m.place.X, dz = a.Z - m.place.Z, d = dx * dx + dz * dz; if (d < best) { best = d; row = q; } } if (best > 7 * 7) return false; p.row = row; Free(m.number); p.corner = -1; p.next = -1; var to = On(r, p.row, p.dir * LaneAt(r, p.lane), out var h); h *= p.dir; if (Vector3.Dot(h, m.ahead) < .2f) return false; var gap = to + h * 9 - m.place; p.a = m.place; p.d = m.place + gap; p.b = p.a + m.ahead * 3; p.c = p.d - h * 3; p.curveLong = Math.Max(6, gap.Length()); p.curve = 0; p.turns = true; p.row = r.Wrap((int)(p.row + p.dir * 4.5f)); return true;
        }

        // --- People ---------------------------------------------------------------------------------------------
        bool Paved(OpenMap.Road r, int row) => Inside(r, row) && (r.flags[r.Wrap(row)] & OpenMap.Pave) != 0;
        void Meet(Vector3 eye, Vector3 ahead, float least)
        {
            if (SoulsNow >= Math.Min(wantSouls, MostSouls)) return; var r = paved[dice.Of(paved.Count)]; int row = dice.Of(r.n); if (!Paved(r, row) || !Paved(r, row + 5) || !Paved(r, row - 5)) return; int hand = dice.Next() < .5f ? 1 : -1; float aside = dice.In(3.45f, 4.45f); var at = r.At(row, hand * (r.half + aside)); float dx = at.X - eye.X, dz = at.Z - eye.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < least || d > Walks) return; if (least > 30 && d < 105 && (dx * ahead.X + dz * ahead.Z) / d > .4f) return; foreach (var c in corners[r.number]) if (Math.Abs(c.row - row) < 9) return; foreach (var o in souls) if (o.on && (o.place - at).LengthSquared() < 25) return; if (map.Taken(at.X, at.Z, r.number)) return;
            int k = 0; while (k < MostSouls && souls[k].on) k++; if (k == MostSouls) return; var s = souls[k]; New(s, r, row, hand, aside); if (dice.Next() > .24f) return; int e = k + 1; while (e < MostSouls && souls[e].on) e++; if (e >= MostSouls) return;
            // Two who stand there and talk.
            var t = souls[e]; New(t, r, row, hand, aside); var h = r.Ahead(row); t.place += h * 1.05f; t.place.Y = map.Height(t.place.X, t.place.Z, t.place.Y + 1); s.mate = e; t.mate = k; s.wait = t.wait = dice.In(20, 70); s.way = MathF.Atan2(h.X, h.Z); t.way = Walker.Turn(s.way + MathF.PI); s.act = Act.Talk; t.act = Act.Idle; if (t.who == s.who) t.who = (s.who + 1 + dice.Of(6)) % looks;
        }
        void New(Soul s, OpenMap.Road r, int row, int hand, float aside) { s.on = true; s.born = ++born; s.who = dice.Of(8) is var w && w < looks ? w : 0; s.road = r.number; s.row = row; s.hand = hand; s.dir = dice.Next() < .5f ? 1 : -1; s.aside = aside; s.pace = dice.In(1.05f, 1.45f); s.place = r.At(row, hand * (r.half + aside)); s.place.Y = map.Height(s.place.X, s.place.Z, s.place.Y + 1); var h = r.Ahead(row) * s.dir; s.way = MathF.Atan2(h.X, h.Z); s.speed = s.pace; s.act = Act.Walk; s.wait = s.scared = s.stuck = 0; s.crossing = false; s.mate = -1; }

        void Stroll(Soul s, float dt)
        {
            if (Afraid(s, dt)) return; if (s.mate >= 0)
            {
                var t = souls[s.mate]; s.wait -= dt; s.speed = 0; if (!t.on || t.mate < 0 || s.wait <= 0) { s.mate = -1; s.wait = 0; s.act = Act.Walk; return; } int turn = (int)(time / 4.2f + s.born / 2) & 1; s.act = turn == (s.born & 1) ? Act.Talk : Act.Idle; return;
            }
            if (s.wait > 0) { s.wait -= dt; s.speed = 0; s.act = Act.Idle; if (s.wait > 0) return; }
            var r = map.roads[s.road]; Corners(s, r); if (s.wait > 0) return; r = map.roads[s.road]; var to = On(r, s.row, s.hand * (r.half + s.aside), out _); float dx = to.X - s.place.X, dz = to.Z - s.place.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < .9f) s.row += s.dir * s.pace * dt / 2; if (r.closed) s.row = (s.row % r.n + r.n) % r.n; if (!s.crossing && Kerb(s, r, dx, dz, d)) return; float go = Math.Min(d, s.pace * 1.12f * dt); if (d > 1e-4f) { s.place.X += dx / d * go; s.place.Z += dz / d * go; s.way = Walker.Turn(s.way + Walker.Turn(MathF.Atan2(dx, dz) - s.way) * (1 - MathF.Exp(-6 * dt))); } s.speed = go / Math.Max(dt, 1e-4f); s.act = s.speed > .3f ? Act.Walk : Act.Idle; Foot(s, dt);
        }
        // The next step would be onto the tar of another street: where the own one goes on he waits for a gap and crosses, else he turns back.
        bool Kerb(Soul s, OpenMap.Road r, float dx, float dz, float d)
        {
            if (d < 1e-3f) return false; float x = s.place.X + dx / d * .7f, z = s.place.Z + dz / d * .7f; Span<OpenMap.Spot> near = stackalloc OpenMap.Spot[6]; int n = map.Near(x, z, near); for (int i = 0; i < n; i++) { if (near[i].road == s.road || !near[i].Paved || near[i].away > near[i].half + .1f) continue; if (Paved(r, (int)s.row + s.dir * 17) && Paved(r, (int)s.row + s.dir * 9)) { if (Coming(s)) { s.wait = .6f; s.speed = 0; s.act = Act.Idle; return true; } s.crossing = s.told = true; return false; } s.dir = -s.dir; s.row += s.dir * 1.5f; s.told = true; return true; } return false;
        }
        void Foot(Soul s, float dt) { float y = map.Height(s.place.X, s.place.Z, s.place.Y + 1); s.place.Y += (y - s.place.Y) * (1 - MathF.Exp(-14 * dt)); }
        // At a corner he goes round it, or straight on over the bars when no car comes.
        void Corners(Soul s, OpenMap.Road r)
        {
            bool near = false; foreach (var c in corners[s.road])
            {
                float d = (c.row - s.row) * s.dir * 2; var o = map.roads[c.other]; if (d < -(o.half + 6) || d > o.half + 7) continue; near = true; if (s.told) { if (!s.crossing && d < o.half + 1.1f && d > 0 && Arm(s, r, c, o) != 0) { if (Coming(s)) { s.wait = .6f; return; } s.crossing = true; } if (d < -o.half - 1) s.crossing = false; break; }
                // Decides once for each corner, on the way to it.
                if (d < o.half + .8f) { s.told = true; break; } s.told = true; int arm = Arm(s, r, c, o); bool on = Paved(r, c.row + s.dir * 8) && Paved(r, c.row + s.dir * 4 + 0 * o.n); if (arm != 0 && (!on || dice.Next() < .45f) && Paved(o, c.rowThere + arm * 8))
                {
                    var h = r.Ahead((int)s.row) * s.dir; var q = o.Ahead(c.rowThere); int hand = q.Z * h.X - q.X * h.Z < 0 ? 1 : -1; s.road = o.number; s.row = o.Wrap(c.rowThere + (int)MathF.Round(arm * (r.half + s.aside) / 2)); s.dir = arm; s.hand = hand; s.crossing = false; return;
                }
                if (!on) s.dir = -s.dir; break;
            }
            if (!near) { s.told = s.crossing = false; if (!Paved(r, (int)s.row + s.dir * 2)) s.dir = -s.dir; }
        }
        // The arm of the other road that begins on his side of the street: 1, -1, or 0 when there is none.
        static int Arm(Soul s, OpenMap.Road r, Corner c, OpenMap.Road o) { var h = r.Ahead((int)s.row); float rx = h.Z * s.hand, rz = -h.X * s.hand; var q = o.Ahead(c.rowThere); int arm = q.X * rx + q.Z * rz > 0 ? 1 : -1; return Inside(o, c.rowThere + arm * 8) ? arm : 0; }
        bool Coming(Soul s) { foreach (var c in cars) if (c.on && Near(s, c.place.X, c.place.Z, c.ahead.X * c.speed, c.ahead.Z * c.speed)) return true; foreach (var t in things) if (!t.person && Near(s, t.x, t.z, t.speedX, t.speedZ)) return true; return false; }
        static bool Near(Soul s, float x, float z, float vx, float vz) { float dx = s.place.X - x, dz = s.place.Z - z, v = MathF.Sqrt(vx * vx + vz * vz); if (v < 1 || dx * dx + dz * dz > (12 + v * 3) * (12 + v * 3)) return false; return dx * vx + dz * vz > 0; }

        // A car that comes straight at him: he jumps aside and looks after it.
        bool Afraid(Soul s, float dt)
        {
            if (s.scared <= 0)
            {
                foreach (var t in things)
                {
                    if (t.person) continue; float v = MathF.Sqrt(t.speedX * t.speedX + t.speedZ * t.speedZ), dx = s.place.X - t.x, dz = s.place.Z - t.z, d2 = dx * dx + dz * dz; if (d2 > 900 || v < 2.2f) continue; float f = (dx * t.speedX + dz * t.speedZ) / v, x = (dx * t.speedZ - dz * t.speedX) / v; if (f < -1 || f > t.half + 2 + v * 1.05f || Math.Abs(x) > t.wide + 1.0f) continue; int side = x >= 0 ? 1 : -1; s.fleeX = t.speedZ / v * side; s.fleeZ = -t.speedX / v * side; s.scared = 1.1f; s.mate = -1; s.wait = 0; break;
                }
                if (s.scared <= 0) return false;
            }
            s.scared -= dt; float go = s.scared > .35f ? 5.4f : 0; var at = new Vector3(s.place.X + s.fleeX * go * dt, s.place.Y, s.place.Z + s.fleeZ * go * dt); if (!Wall(at)) { s.place.X = at.X; s.place.Z = at.Z; } s.speed = go; s.act = go > 0 ? Act.Sprint : Act.Idle; float to = MathF.Atan2(s.fleeX, s.fleeZ); s.way = Walker.Turn(s.way + Walker.Turn((go > 0 ? to : to + MathF.PI) - s.way) * (1 - MathF.Exp(-12 * dt))); Foot(s, dt); if (s.scared <= 0) { s.wait = 1.2f; s.crossing = false; } return true;
        }
        readonly OpenMap.Solid[] near_ = new OpenMap.Solid[12]; bool Wall(Vector3 p) { int n = map.Around(p.X, p.Z, .5f, near_); for (int i = 0; i < n; i++) if (p.Y + .4f < near_[i].high && near_[i].Away(p.X, p.Z, p.X, p.Z, out float d, out _, out _) && d < .3f) return true; return false; }

        // --- Somebody of a job: goes to his goal and stands there ---------------------------------------------
        public Soul Send(int k, int who, Vector3 at, float way) { var s = souls[MostSouls + k]; s.on = true; s.born = ++born; s.who = who; s.place = at; s.place.Y = map.Height(at.X, at.Z, at.Y + 1); s.goal = s.place; s.way = s.face = way; s.speed = s.scared = s.wait = 0; s.pace = 1.5f; s.act = s.then = Act.Idle; s.arrived = true; s.mate = -1; s.crossing = false; return s; }
        void Sent(Soul s, float dt)
        {
            if (Afraid(s, dt)) { s.arrived = false; return; } float dx = s.goal.X - s.place.X, dz = s.goal.Z - s.place.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < .25f) { s.arrived = true; s.speed = 0; s.act = s.then; s.way = Walker.Turn(s.way + Walker.Turn(s.face - s.way) * (1 - MathF.Exp(-7 * dt))); return; } s.arrived = false; float v = d > 6 ? 3.4f : s.pace, go = Math.Min(d, v * dt); s.place.X += dx / d * go; s.place.Z += dz / d * go; s.speed = v; s.act = v > 2.4f ? Act.Jog : Act.Walk; s.way = Walker.Turn(s.way + Walker.Turn(MathF.Atan2(dx, dz) - s.way) * (1 - MathF.Exp(-9 * dt))); Foot(s, dt);
        }
    }
}
