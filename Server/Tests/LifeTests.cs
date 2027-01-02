using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>Somebody who works for hours: a bot follows the line to each goal, stops there, gets out where he has to, presses the button, and the coins come.</summary>
public class LifeTests(ITestOutputHelper say)
{
    static readonly Lazy<OpenMap> land = new(() => { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))) d = d.Parent!; var m = new OpenMap(File.ReadAllBytes(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))); m.Stand(); return m; });

    [Fact] public void The_line_leads_everywhere_over_roads()
    {
        var map = land.Value; var r = new Route(map); var bad = new List<string>(); float most = 0; var all = map.zones.Select(z => (z.name, at: new Vector3(z.x, map.Height(z.x, z.z), z.z))).ToArray(); foreach (var a in all) foreach (var b in all)
        {
            if (a.name == b.name) continue; if (!r.Find(a.at, b.at)) bad.Add($"{a.name} {b.name} none"); float straight = (a.at - b.at).Length(); most = Math.Max(most, r.Long / straight); for (int i = 2; i < r.line.Count - 1; i++) { float gap = (r.line[i] - r.line[i - 1]).Length(); if (gap > 26) bad.Add($"{a.name} {b.name}: {gap:0} m between {r.line[i - 1]:0} and {r.line[i]:0}"); }
            if (!r.Follow(a.at)) bad.Add(a.name + " off the line at once");
        }
        say.WriteLine($"longest way {most:0.0} times the straight one; {bad.Count} bad\n" + string.Join("\n", bad.Take(20))); Assert.Empty(bad);
    }

    sealed class Bot
    {
        public Life life; public Streets streets; public Route way; public Vector3 car, on = new(0, 0, 1), feet; public float speed; public bool walks; public int coins; public double time; public List<string> news = new(); int goals = -1; readonly OpenMap map; public float slowest = 1e9f;
        public Bot(OpenMap map, LifeSave save, int seed) { this.map = map; streets = new Streets(map, seed) { wantCars = 6, wantSouls = 6 }; life = new Life(map, streets, save, seed); way = new Route(map); car = new Vector3(0, map.Height(0, -40), -40); life.Paid = c => coins += c; life.Coins = () => coins; life.Said = (a, b, g) => news.Add($"{time:0}s {a} | {b}"); }
        public void Step(float dt)
        {
            if (life.quiz != null) { if (life.quiz.told) life.Further(); else life.Answer(life.quiz.now.right); }
            time += dt; bool press = false; var n = new Life.Now { car = car, carAhead = on, half = 2.3f, wide = 1, walks = walks, speed = walks ? 1 : speed, place = walks ? feet : car };
            if (life.hasGoal)
            {
                if (goals != life.goals) { goals = life.goals; way.Find(walks ? feet : car, life.goal); if (walks) walks = false; } float d = Flat(life.goal - car), stop = life.onFoot ? 7 : life.reach * .6f; if (!walks)
                {
                    bool there = d < stop; float want = there ? 0 : Math.Min(15, MathF.Sqrt(2 * 3 * Math.Max(.3f, d - stop + 2))); speed += Math.Clamp(want - speed, -6 * dt, 4 * dt); way.Follow(car); var to = way.Point(9) - car; to.Y = 0; if (d < 25) { to = life.goal - car; to.Y = 0; } if (to.Length() > .1f && speed > 0) { on = Vector3.Normalize(to); car += on * speed * dt; car.Y = map.Height(car.X, car.Z, car.Y + 2); } if (there && speed < .1f) { speed = 0; if (life.onFoot) { walks = true; feet = car; } }
                }
                else { var to = life.goal - feet; to.Y = 0; if (!life.busy && to.Length() > life.reach * .6f) feet += Vector3.Normalize(to) * 3 * dt; press = life.button is { Length: > 0 } && !life.busy && !life.button.StartsWith("REST"); }
            }
            else speed = Math.Max(0, speed - 6 * dt); n.press = press; n.place = walks ? feet : car; n.car = car; n.speed = walks ? 1 : speed; streets.Begin(); streets.Step(car, on, dt); life.Step(n, dt);
        }
        static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
    }

    [Theory, InlineData(1), InlineData(2), InlineData(3)] public void Every_job_can_be_done_again_and_again(int seed)
    {
        var map = land.Value; var save = new LifeSave(); var b = new Bot(map, save, seed); Assert.False(b.life.Begin(Job.Taxi)); Assert.Equal(Job.None, b.life.job); Assert.True(b.life.Begin(Job.School)); for (int i = 0; i < 20000 && !save.licence; i++) b.Step(.05f); say.WriteLine($"licence after {b.time:0} s, {b.coins} coins"); Assert.True(save.licence, string.Join("\n", b.news));
        foreach (var (job, count) in new (Job, Func<int>)[] { (Job.Taxi, () => save.trips), (Job.Courier, () => save.parcels), (Job.Service, () => save.fixes) })
        {
            int from = b.coins; double t = b.time; Assert.True(b.life.Begin(job)); int last = 0; double lastAt = b.time, longest = 0; while (b.time - t < 1800) { b.Step(.05f); if (b.time - lastAt > 200 && b.time - lastAt < 200.05) say.WriteLine($"{b.time:0.0} {job} step {b.life.step} {b.life.title} {b.life.note} car {b.car:0.0} {b.speed:0.0} goal {b.life.goal:0.0} walks {b.walks} {b.feet:0.0} long {b.way.Long:0} at {b.way.At}/{b.way.line.Count} point {b.way.Point(9):0.0} soul {b.streets.souls[30].on} {b.streets.souls[30].place:0.0} to {b.streets.souls[30].goal:0.0} {b.streets.souls[30].scared:0.0}"); if (count() != last) { longest = Math.Max(longest, b.time - lastAt); last = count(); lastAt = b.time; } Assert.Equal(job, b.life.job); Assert.False(float.IsNaN(b.car.X + b.feet.X)); } longest = Math.Max(longest, b.time - lastAt);
             say.WriteLine($"{job}: {count()} done in 30 minutes, {b.coins - from} coins, longest {longest:0} s, level {b.life.Level}, fuel {save.fuel:0.00}"); Assert.True(count() >= 8, string.Join("\n", b.news.TakeLast(15))); b.life.Stop();
        }
        Assert.True(save.paydays >= 8); say.WriteLine(string.Join("\n", b.news.Take(14)));
    }

    [Fact] public void Houses_can_be_bought_and_pay_back()
    {
        var map = land.Value; var save = new LifeSave(); var b = new Bot(map, save, 4); Assert.Equal(6, b.life.estates.Count); foreach (var e in b.life.estates) { b.walks = true; b.feet = e.door; b.coins = e.price - 1; Press(b); Assert.False(save.owned[e.number]); b.coins = e.price; Press(b); Press(b); Assert.True(save.owned[e.number], e.name); Assert.Equal(0, b.coins); var near = new OpenMap.Solid[16]; int n = map.Around(e.door.X, e.door.Z, .4f, near); for (int i = 0; i < n; i++) Assert.False(near[i].Away(e.door.X, e.door.Z, e.door.X, e.door.Z, out float d, out _, out _) && d < .1f, e.name + " door in a wall"); say.WriteLine($"{e.name} {e.door:0} {e.price} +{e.income}"); }
        Assert.Equal(100 + b.life.estates.Sum(e => e.income), b.life.Income); foreach (Job j in Enum.GetValues(typeof(Job))) if (j != Job.None) Assert.NotNull(b.life.Yard(j).name);
        void Press(Bot q) { q.life.Step(new Life.Now { place = q.feet, walks = true, press = true, car = q.car, carAhead = q.on }, .05f); }
    }

    [Fact] public void Driving_badly_costs_the_test_and_the_customer()
    {
        var map = land.Value; var save = new LifeSave { theory = true }; var b = new Bot(map, save, 5); b.life.Begin(Job.School); var yard = b.life.YardSpot(Job.School); var n = new Life.Now { place = yard, car = yard, carAhead = new Vector3(0, 0, 1) }; b.life.Step(n, .02f); Assert.Equal(1, b.life.step); for (int k = 0; k < 3; k++) { n.speed = 12; n.knock = 5; b.life.Step(n, .02f); n.knock = 0; for (int i = 0; i < 200; i++) b.life.Step(n, .02f); } Assert.Equal(Job.None, b.life.job); Assert.False(save.licence);
    }

    [Fact] public void Who_walks_goes_round_houses_and_cars_and_over_kerbs()
    {
        var map = land.Value; var dice = new Random(7); var near = new OpenMap.Solid[32]; int inWall = 0; var z = map.zones.First(q => q.name == "CITY CENTER"); for (int k = 0; k < 40; k++)
        {
            var w = new Walker(map); float a = (float)dice.NextDouble() * 6.28f; w.Put(new Vector3(z.x, 0, z.z), a); for (int i = 0; i < 2500; i++) { if (i % 150 == 0) a += (float)(dice.NextDouble() - .5) * 3; w.Go(MathF.Sin(a), MathF.Cos(a), 2, i % 90 == 0, ReadOnlySpan<Block>.Empty, .02f); Assert.False(float.IsNaN(w.place.X + w.place.Y)); float ground = map.Height(w.place.X, w.place.Z, w.place.Y + 1); Assert.True(w.place.Y > ground - .6f, $"{w.place} below {ground}"); int c = map.Around(w.place.X, w.place.Z, .3f, near); for (int e = 0; e < c; e++) if (w.place.Y + .4f < near[e].high && near[e].Away(w.place.X, w.place.Z, w.place.X, w.place.Z, out float d, out _, out _) && d < .05f) inWall++; }
        }
        say.WriteLine($"in a wall {inWall} of 100000"); Assert.True(inWall < 100);
        var car = new Block { x = 0, y = map.Height(0, -40), z = -40, way = 0, wide = 1, half = 2.3f, high = 1.4f }; var p = new Walker(map); p.Put(new Vector3(-4, 0, -40), 0); for (int i = 0; i < 300; i++) p.Go(1, 0, 1, false, new[] { car }, .02f); Assert.True(p.place.X < -1.2f, "through the car: " + p.place);
    }

    [Fact] public void Others_see_him_walk_where_he_walks()
    {
        var map = land.Value; var w = new Walker(map); var z = map.zones.First(q => q.name == "CITY CENTER"); w.Put(new Vector3(z.x, 0, z.z), 0); var f = new ApexDrive.Net.RoverFollower(map); float most = 0, turned = 0; for (int i = 0; i < 1500; i++)
        {
            float a = i * .004f; w.Go(MathF.Sin(a), MathF.Cos(a), 1, i % 300 == 0, ReadOnlySpan<Block>.Empty, .02f); double now = i * 20; if (i % 3 == 0) { var s = ApexDrive.Net.RoverState.Foot(w, 7, w.Doing(w.Pace), ApexDrive.Net.Plains.Stamp(now)); var d = new LiteNetLib.Utils.NetDataWriter(); s.Write(d); var r = ApexDrive.Net.RoverState.Read(new LiteNetLib.Utils.NetDataReader(d.CopyData())); Assert.True(r.Walks); Assert.Equal(7, r.Who); Assert.Equal(w.Doing(w.Pace), r.Does); Assert.True(r.Sound); f.Take(r, now); }
            var at = f.At(now); if (i > 60) { most = Math.Max(most, (at.place - w.place).Length()); var h = Vector3.Transform(Vector3.UnitZ, at.turned); turned = Math.Max(turned, MathF.Abs(Walker.Turn(MathF.Atan2(h.X, h.Z) - w.way))); }
        }
        say.WriteLine($"at most {most:0.00} m and {turned:0.00} radians away"); Assert.True(most < .6f); Assert.True(turned < .5f);
    }
}
