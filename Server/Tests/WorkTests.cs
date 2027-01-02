using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>The vehicles of the work: taxi, police car, ambulance, bus and truck. They drive as what they are, come round every corner of the town, and nobody can own or race one.</summary>
public class WorkTests(ITestOutputHelper say)
{
    static readonly string[] Ids = { "cab", "patrol", "medic", "citybus", "hauler" };
    static readonly Lazy<OpenMap> land = new(() => { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))) d = d.Parent!; var m = new OpenMap(File.ReadAllBytes(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))); m.Stand(); return m; });

    /// <summary>A car that is moved as Unity's Rigidbody moves it.</summary>
    sealed class Moved
    {
        public readonly CarSim sim; readonly CarSpec spec; public Vector3 at, speed, spin; public Quaternion turned; public float hit, lean, time;
        public Moved(int car, Circuit on, bool walls) { spec = Cars.Spec(car); sim = new CarSim(spec, on) { helpers = Helpers.Arcade, walls = walls, mine = true, quick = 1.2f }; }
        public void Put(float s, float x, float v) { sim.Place(s, x, out at, out turned, v); speed = Ahead * v; spin = Vector3.Zero; }
        public void PutOpen(Vector3 p, float way, float v = 0) { sim.PlaceOpen(p.X, p.Z, p.Y, way, out at, out turned, v); speed = Ahead * v; spin = Vector3.Zero; }
        public Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, turned); public Vector3 Up => Vector3.Transform(Vector3.UnitY, turned);
        public Vector3 Place(float x, float z) => at + Vector3.Transform(new Vector3(x, 0, z), turned);
        public void Step(Controls c, float dt = .01f)
        {
            sim.Step(c, at, turned, speed, spin, dt); var middle = at + Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned); speed += (sim.force / spec.mass - new Vector3(0, 9.81f, 0)) * dt; time += dt;
            var t = Vector3.Transform(sim.torque, Quaternion.Conjugate(turned)); spin += Vector3.Transform(new Vector3(t.X / spec.inertiaPitch, t.Y / spec.inertiaYaw, t.Z / spec.inertiaRoll), turned) * dt; spin *= 1 - .02f * dt; float w = spin.Length(); if (w > 12) { spin *= 12 / w; w = 12; }
            middle += speed * dt; if (w > 1e-6f) turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(spin / w, w * dt) * turned); at = middle - Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned);
            hit = Math.Max(hit, sim.wallHit); lean = Math.Max(lean, Math.Abs(sim.Up(0) - sim.Up(1)) / (2 * spec.frontTrack) * 57.3f); if (float.IsNaN(at.X + at.Y + at.Z + speed.X + turned.X)) throw new Exception("no number any more");
        }
    }
    // A flat field without end, two kilometres wide.
    static readonly Lazy<Circuit> field = new(() => { const int n = 30000; var c = new Circuit(n) { Rough = 0 }; float r = n * 2 / (2 * MathF.PI); for (int i = 0; i < n; i++) { float a = i * 2 / r; c.Put(i, new Vector3(r - r * MathF.Cos(a), 0, r * MathF.Sin(a)), new Vector3(MathF.Sin(a), 0, MathF.Cos(a)), 0, 1000, 1000, 0, 0, 0, 0, 0); } c.Age++; return c; });

    [Fact] public void Their_numbers_are_for_ever()
    {
        for (int i = 0; i < Ids.Length; i++) { Assert.Equal(Ids[i], Cars.All[21 + i].id); Assert.Equal(21 + i, Cars.Find(Ids[i])); Assert.True(Cars.All[21 + i].work && Cars.Work(21 + i)); } for (int i = 0; i < 21; i++) Assert.False(Cars.Work(i)); Assert.False(Cars.Work(-1) || Cars.Work(99)); Assert.Equal(-1, Cars.Find("nothing")); Assert.True(Cars.All.Length <= 32, "the save has room for 32 cars"); Assert.Equal(Cars.All.Length, Cars.All.Select(c => c.id).Distinct().Count());
        // The same size as the shapes that they are made of: then the wheels stand where the picture shows them.
        void Same(string id, float wide, float half, float fx, float fz, float rx, float rz, float r) { var m = Cars.All[Cars.Find(id)]; foreach (var (a, b) in new[] { (m.wide, wide), (m.half, half), (m.frontX, fx), (m.frontZ, fz), (m.rearX, rx), (m.rearZ, rz), (m.radiusFront, r) }) Assert.InRange(a - b, -.001f, .001f); }
        foreach (var (id, of) in new[] { ("cab", "volta"), ("patrol", "muscle") }) { var q = Cars.All[Cars.Find(of)]; Same(id, q.wide, q.half, q.frontX, q.frontZ, q.rearX, q.rearZ, q.radiusFront); } foreach (var (id, of) in new[] { ("medic", "mover"), ("citybus", "bus"), ("hauler", "box") }) { var q = Rides.All.First(k => k.id == of); Same(id, q.wide, q.half, q.frontX, q.frontZ, q.rearX, q.rearZ, q.radius); }
    }

    [Fact] public void Nobody_can_buy_or_race_one()
    {
        Assert.Equal(Cars.All.Count(c => !c.work), Cars.Shelf.Length); Assert.DoesNotContain(Cars.Shelf, k => Cars.Work(k)); Assert.Equal(Cars.Shelf.Length, Cars.Shelf.Distinct().Count());
        for (int mine = 0; mine < Cars.All.Length; mine++) for (int r = 0; r < 24; r++) { int other = Cars.Against(mine, r); Assert.False(Cars.Work(other), Cars.All[mine].id + " meets " + Cars.All[other].id); }
        for (int i = 0; i < 256; i++) { int k = Cars.Raced(i); Assert.False(Cars.Work(k)); Assert.Equal(i < Cars.All.Length && !Cars.Work(i) ? i : 0, k); Assert.True(Cars.Online(i).halfLength > 1); Assert.True(Cars.Spec(i).halfLength > 1); }
        // In a race such a number drives as the Formula car, whatever a phone says.
        var c = World.Circuit; var d = new ApexDrive.Server.Driver(c, Cars.Find("citybus"), 1, 1, 1, 0, .5f); Assert.Equal(Cars.Spec(0).halfLength, d.sim.spec.halfLength);
    }

    [Fact] public void They_drive_as_what_they_are()
    {
        foreach (var id in Ids)
        {
            int k = Cars.Find(id); var m = Cars.All[k]; var c = new Moved(k, field.Value, false); c.Put(1000, 0, 0); float to60 = 0, to100 = 0, most = 0; while (c.time < 90) { c.Step(new Controls { throttle = 1 }); float v = c.sim.forward * 3.6f; most = Math.Max(most, v); if (to60 == 0 && v > 60) to60 = c.time; if (to100 == 0 && v > 100) to100 = c.time; }
            // Brakes from 60 km/h.
            c.Put(1000, 0, 60 / 3.6f); var from = c.at; while (c.sim.forward > .3f && c.time < 200) c.Step(new Controls { brake = 1 }); float stop = (c.at - from).Length();
            // The wheel at its end: how tight a circle, slowly and at 50 km/h, and how far it leans.
            (float round, float lean, float slide) Circle(float kmh) { c.Put(1000, 0, kmh / 3.6f); c.lean = 0; float slide = 0, yaw = 0, v = 0; int n = 0; for (int i = 0; i < 700; i++) { float now = c.sim.forward * 3.6f; c.Step(new Controls { steer = 1, throttle = now < kmh ? .5f : 0, brake = now > kmh + 3 ? .1f : 0 }); if (i < 300) continue; slide = Math.Max(slide, Math.Abs(c.sim.slide) * 57.3f); yaw += Math.Abs(c.sim.yawRate); v += c.sim.speed; n++; } return (v / Math.Max(.001f, yaw), c.lean, slide); }
            var slow = Circle(10); var fast = Circle(50); say.WriteLine($"{id,-8} 0-60 {to60:0.0} s, 0-100 {to100:0.0} s, top {most:0} km/h, stops from 60 in {stop:0} m, circle {slow.round:0.0} m at 10 km/h, {fast.round:0.0} m at 50 km/h, leans {fast.lean:0.0} degrees, slides {fast.slide:0.0}");
            float Least(float a, float b) => id == "citybus" ? a : b; bool heavy = id == "citybus" || id == "hauler"; if (heavy) { Assert.InRange(to60, 11.5f, 16); Assert.InRange(most, 88, 101); Assert.InRange(stop, 24, 40); Assert.InRange(slow.round, 4, Least(7.5f, 5.6f)); Assert.True(fast.round > 16, "it turns like a car"); Assert.InRange(fast.lean, 3, 8); } else { Assert.InRange(to100, 2.8f, 8); Assert.InRange(most, 170, 300); Assert.InRange(stop, 7, 17); } Assert.True(slow.slide < 15 && fast.slide < 15, "it slides");
            // Whatever one does with the pedals, a bus or a truck does not slide, and nothing is boosted.
            if (!heavy) continue; c.Put(1000, 0, 80 / 3.6f); float side = 0, quickest = 0; for (int i = 0; i < 1200; i++) { float t = i * .01f; c.Step(new Controls { steer = MathF.Sin(t * 2.2f), throttle = t % 3 < 2 ? 1 : 0, brake = t % 3 < 2 ? 0 : 1, boost = true, drift = t > 6, lever = t % 4 > 3.3f, ease = true }); if (c.sim.forward > 9) side = Math.Max(side, Math.Abs(c.sim.slide) * 57.3f); quickest = Math.Max(quickest, c.sim.forward * 3.6f); Assert.True(c.Up.Y > .9f, id + " falls over"); } say.WriteLine($"         wild hands: slides {side:0.0} degrees, {quickest:0} km/h"); Assert.True(side < 14); Assert.True(quickest < 101);
        }
    }

    /// <summary>A person at the wheel who knows his vehicle: he leads the front wheels along a line through the corner, slowly, and swings out before it when it is long.</summary>
    static (bool through, float hit, float over, float time, string why) Corner(OpenMap map, Circuit ground, int car, OpenMap.Road a, int rowA, int dirA, OpenMap.Road b, int rowB, int dirB)
    {
        var m = Cars.All[car]; var line = new List<Vector3>(); bool right = Vector3.Cross(a.Ahead(rowA) * dirA, b.Ahead(rowB) * dirB).Y > 0; float long_ = Math.Max(0, m.half - 2.6f) / 2.8f;
        // Lanes lie 2.05 m right of the middle. Before a turn to the right a long vehicle keeps to the middle, and takes the whole new street for a moment.
        float in_ = 2.05f - (right ? 2.3f : .6f) * long_, out_ = 2.05f - (right ? 2.9f : .4f) * long_; for (int k = 26; k > 0; k--) { float e = Math.Clamp((k - 9) / 9f, 0, 1); int q = rowA - dirA * k; if (q < 0 || q >= a.n) return (false, 0, 0, 0, "short"); line.Add(a.At(q, dirA * (in_ + (2.05f - in_) * e))); }
        // Where both lines meet, then out along the other street.
        Vector3 p0 = line[^1], h0 = a.Ahead(rowA) * dirA, p1 = b.At(rowB, dirB * out_), h1 = b.Ahead(rowB) * dirB; float det = h0.X * h1.Z - h0.Z * h1.X; if (Math.Abs(det) < .5f) return (false, 0, 0, 0, "no corner"); float u = ((p1.X - p0.X) * h1.Z - (p1.Z - p0.Z) * h1.X) / det; var meet = p0 + h0 * u; line.RemoveAll(p => Vector3.Dot(p - meet, h0) > -5); var s0 = meet - h0 * 5; var s1 = meet + h1 * 5; for (float t = 0; t <= 1; t += .2f) line.Add(Vector3.Lerp(Vector3.Lerp(s0, meet, t), Vector3.Lerp(meet, s1, t), t));
        for (int k = 1; k < 26; k++) { int q = rowB + dirB * k; if (q < 0 || q >= b.n) break; var p = b.At(q, dirB * (out_ + (2.05f - out_) * Math.Clamp((k - 6) / 8f, 0, 1))); if (Vector3.Dot(p - meet, h1) > 6) line.Add(p); }
        var c = new Moved(car, ground, true); var start = line[2]; c.PutOpen(start, MathF.Atan2(h0.X, h0.Z), 5); int at = 0; float over = 0, button = 0, smooth = 0; var spec = c.sim.spec;
        while (c.time < 60)
        {
            var front = c.Place(0, spec.frontAxle); for (int k = at + 1; k < at + 5 && k < line.Count; k++) if (Flat(line[k] - front) < Flat(line[at] - front)) at = k; if (at >= line.Count - 5) return (true, c.hit, over, c.time, ""); if (Flat(line[at] - front) > 7) return (false, c.hit, over, c.time, $"lost at {c.at:0}");
            int aim = at; while (aim < line.Count - 1 && Flat(line[aim] - front) < 2.2f + c.sim.forward * .12f) aim++; var to = line[aim] - front; float want = MathF.Atan2(to.X, to.Z) - c.sim.heading; want = MathF.Atan2(MathF.Sin(want), MathF.Cos(want)); float steer = Math.Clamp(want * 1.25f / spec.mechanicalLock, -1, 1), near = (front - meet).Length(), pace = near < 24 ? 3.6f + 2.4f * (1 - Math.Min(1, long_)) : 9, v = c.sim.forward;
            c.Step(new Controls { steer = steer, throttle = v < pace ? .7f : 0, brake = v > pace + .6f ? .5f : 0 });
            // How far its corners leave the tar of both streets.
            if (near < 22) foreach (var (x, z) in new[] { (-m.wide, m.half), (m.wide, m.half), (-m.wide, -m.half), (m.wide, -m.half) }) { var p = c.Place(x, z); map.Along(p.X, p.Z, p.Y, out _, out var spot, 30); over = Math.Max(over, spot.away - spot.half); }
        }
        return (false, c.hit, over, c.time, $"stuck at {c.at:0}");
    }
    static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);

    [Theory, InlineData("cab"), InlineData("patrol"), InlineData("medic"), InlineData("citybus"), InlineData("hauler")] public void They_come_round_the_corners_of_the_town(string id)
    {
        var map = land.Value; var ground = new Circuit(map); int car = Cars.Find(id), good = 0, all = 0; float hit = 0, over = 0; var bad = new List<string>(); foreach (var j in map.joints)
        {
            var a = map.roads[j.a]; var b = map.roads[j.b]; if (a.kind != RoadKind.Street || b.kind != RoadKind.Street || j.x < -260 || j.x > 60 || j.z > 0) continue;
            for (int k = 0; k < 8; k++)
            {
                var (p, rp, q, rq) = (k & 1) == 0 ? (a, j.rowA, b, j.rowB) : (b, j.rowB, a, j.rowA); int dp = (k & 2) == 0 ? 1 : -1, dq = (k & 4) == 0 ? 1 : -1; if (rp - dp * 26 < 0 || rp - dp * 26 >= p.n || rq + dq * 26 < 0 || rq + dq * 26 >= q.n) continue;
                var r = Corner(map, ground, car, p, rp, dp, q, rq, dq); if (r.why == "short" || r.why == "no corner") continue; all++; hit = Math.Max(hit, r.hit); over = Math.Max(over, r.over); if (r.through && r.hit < 1) good++; else bad.Add($"{p.name} {dp} to {q.name} {dq}: {r.why} hit {r.hit:0.0} over {r.over:0.0} in {r.time:0.0} s");
            }
        }
        say.WriteLine($"{id}: {good} of {all} corners, hardest touch {hit:0.0} m/s, at most {over:0.0} m over the kerb\n" + string.Join("\n", bad.Take(24))); Assert.True(all > 20); Assert.Equal(all, good);
    }

    [Fact] public void A_bus_finds_a_place_to_stand()
    {
        var map = land.Value; var near = new OpenMap.Solid[48]; var dice = new Random(3); float most = 0, mean = 0; int n = 0; var from = map.Places.all.Select(p => (p.id, p.spot)).Concat(map.pads.Select(p => (p.name, new Vector3(p.x, p.y, p.z)))).ToList(); for (int i = 0; i < 120; i++) { var r = map.roads[dice.Next(map.roads.Count)]; int row = dice.Next(10, r.n - 10); from.Add((r.name + " " + row, r.At(row, (float)(dice.NextDouble() - .5) * 12))); }
        foreach (var id in new[] { "citybus", "hauler" }) foreach (var (name, p) in from)
        {
            var spec = Cars.Spec(Cars.Find(id)); float way = (float)dice.NextDouble() * 6.28f; var q = Berth.Safe(map, p, ref way, spec); float d = Flat(q - p); most = Math.Max(most, d); mean += d; n++; Assert.True(Berth.Fits(map, q, way, spec.halfLength, spec.halfWidth, spec.roof, near), id + " at " + name); Assert.True(d < 45, $"{id} at {name}: {d:0} m away");
            var c = new Moved(Cars.Find(id), new Circuit(map), true); c.PutOpen(q, way); for (int i = 0; i < 150; i++) c.Step(new Controls { brake = 1 }); Assert.True(c.Up.Y > .9f, name); Assert.True(Flat(c.at - q) < .6f, $"{id} rolls away from {name}: {Flat(c.at - q):0.0} m"); Assert.InRange(c.at.Y - map.Height(c.at.X, c.at.Z, c.at.Y + 1), -.45f, .45f);
        }
        say.WriteLine($"{mean / n:0.0} m away in the mean, {most:0} m at most"); var car = Cars.Spec(1); float w1 = 1, w2 = 1; Assert.Equal(map.Safe(from[0].Item2, ref w1), Berth.Safe(map, from[0].Item2, ref w2, car));
    }

    /// <summary>Taxis, vans and a bus with a board drive in the town; what is too long for its corners stays on the highway, and a bus touches no wall and no lamp post.</summary>
    [Fact] public void The_town_has_taxis_and_a_bus()
    {
        var map = land.Value; var seen = new Dictionary<string, int>(); var near = new OpenMap.Solid[48]; int bus = 0, hits = 0, turns = 0; var where = new List<string>(); foreach (var (x, z) in new[] { (8f, -200f), (-90f, -290f), (200f, -20f) })
        {
            var t = new Streets(map, 11) { wantCars = 20, wantSouls = 0 }; var eye = new Vector3(x, map.Height(x, z), z); var born = new HashSet<int>(); for (int i = 0; i < 300 * 20; i++)
            {
                t.Begin(); t.Step(eye, Vector3.UnitZ, .05f); if (i % 5 != 0) continue; foreach (var c in t.cars)
                {
                    if (!c.on) continue; if (born.Add(c.born)) seen[c.ride.id] = seen.GetValueOrDefault(c.ride.id) + 1; if (!c.ride.Long) continue; var on = map.roads.Where(r => Enumerable.Range(0, r.n).Any(k => (r.At(k, 0) - c.place).LengthSquared() < 9 * 9)).ToArray(); bool highway = on.Any(r => r.kind == RoadKind.Highway) || on.Length == 0;
                    if (!highway) Assert.True(c.ride.id == "citybus", c.ride.id + " in the town"); if (c.ride.id != "citybus" || highway) continue; bus++; if (MathF.Abs(c.sideways) > 1.2f) turns++; var side = new Vector3(c.ahead.Z, 0, -c.ahead.X); int n = map.Around(c.place.X, c.place.Z, 6, near); bool hit = false; for (int a = -5; a < 6 && !hit; a++) for (int b = -1; b < 2 && !hit; b += 2) { var q = c.place + c.ahead * (a * 1.07f) + side * (b * 1.2f); for (int k = 0; k < n; k++) if (near[k].high > c.place.Y + .5f && near[k].low < c.place.Y + 3 && near[k].Away(q.X, q.Z, c.place.X, c.place.Z, out float d, out _, out _) && d < .02f) hit = true; } if (hit) { hits++; if (where.Count < 12) where.Add($"{c.place:0} {c.ahead:0.0} {c.sideways:0.0}"); }
                }
            }
        }
        say.WriteLine(string.Join("  ", seen.OrderByDescending(k => k.Value).Select(k => k.Key + " " + k.Value)) + $"\nbus in the town {bus}, in a corner {turns}, touches {hits}\n" + string.Join("\n", where));
        Assert.True(seen.GetValueOrDefault("cab") > 3, "taxis"); Assert.True(seen.GetValueOrDefault("citybus") > 1, "buses"); Assert.True(seen.Count > 14, "looks"); Assert.True(hits < bus * .03f, "walls");
    }

    /// <summary>In the yard of every job there is room for its vehicle, near the place where the job begins, and it can drive away from there.</summary>
    [Theory, InlineData(Job.Taxi, "cab"), InlineData(Job.Police, "patrol"), InlineData(Job.Medic, "medic"), InlineData(Job.Bus, "citybus"), InlineData(Job.Truck, "hauler")] public void It_stands_ready_in_the_yard(Job job, string id)
    {
        var map = land.Value; var spec = Cars.Spec(Cars.Find(id)); var place = map.Places.Of(Life.YardOf[(int)job]); var pad = map.pads.FirstOrDefault(p => p.name == Life.YardOf[(int)job]); var at = place?.spot ?? new Vector3(pad.x, pad.y, pad.z); float way = place?.spotWay ?? 0, was = way; var to = Berth.Safe(map, at, ref way, spec);
        var near = new OpenMap.Solid[48]; say.WriteLine($"{job}: {at:0.0} -> {to:0.0}, way {was * 57.3f:0} -> {way * 57.3f:0}, on {map.On(to.X, to.Z, to.Y + .5f)}"); Assert.True((to - at).Length() < 14, "near the yard"); Assert.True(Berth.Fits(map, to, way, spec.halfLength, spec.halfWidth, spec.roof, near), "it fits");
        // Ahead or back: one of them is free for eight metres, else it would be locked in.
        bool Free(float sign) { for (float d = 1; d <= 8; d += 1) if (!Berth.Fits(map, to + new Vector3(MathF.Sin(way), 0, MathF.Cos(way)) * (d * sign), way, spec.halfLength, spec.halfWidth, spec.roof, near)) return false; return true; }
        Assert.True(Free(1) || Free(-1), "locked in");
    }
}
