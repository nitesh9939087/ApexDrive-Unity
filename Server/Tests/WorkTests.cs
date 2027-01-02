using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>All work of the open world and the days round it: a bot drives the bus, the truck and the ambulance for a quarter of an hour each and is paid as the plan says.</summary>
public class WorkTests(ITestOutputHelper say)
{
    static readonly Lazy<OpenMap> land = new(() =>
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))) d = d.Parent!;
        var m = new OpenMap(File.ReadAllBytes(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))); m.Stand(); return m;
    });

    /// <summary>Drives along the line, slower before a corner, stops, gets out where he has to, walks there and back, presses what the button offers.</summary>
    sealed class Bot
    {
        public Life life; public Streets streets; public LifeSave save; public Route way; public Vector3 car, on = new(0, 0, 1), feet; public float speed, top = 15, knock, grip = 5.5f; public bool walks, lazy; public int coins, gifts, day = 2500; public double time; public readonly List<string> news = new(); readonly OpenMap map; int goals = -1; float wait, wasSpeed;
        public Bot(OpenMap map, LifeSave save, int seed, int level = 1)
        {
            this.map = map; this.save = save; save.xp = Math.Max(save.xp, Life.Needs(level)); streets = new Streets(map, seed) { wantCars = 0, wantSouls = 0 }; way = new Route(map); car = new Vector3(0, map.Height(0, -40), -40);
            life = new Life(map, streets, save, seed) { Paid = c => coins += c, Coins = () => coins, Said = (a, b, _) => news.Add($"{time:0}s {a} | {b}"), Today = () => day };
            life.Done = r => { if (r.gift) gifts += r.coins; news.Add($"{time:0}s {(r.gift ? "* " : "")}{r.title} | {r.note} +{r.coins} xp {r.xp} row {r.row} +{r.streak} %{(r.level > 0 ? " LEVEL " + r.level : "")}"); };
        }
        public static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);
        public float Half => life.vehicle switch { "citybus" => 5.4f, "hauler" => 4.9f, "medic" => 2.7f, _ => 2.3f };
        // What a button offers besides the work.
        static readonly string[] Errands = { "BUY", "SURE", "EAT", "NEW CLOTHES", "BANK", "LOOK", "REST", "FILL UP", "REPAIR ", "WORK" };
        float Most => life.vehicle switch { "citybus" => 12.5f, "hauler" => Math.Min(top + 1, 16), "medic" => top + 3, _ => top };

        public void Step(float dt)
        {
            time += dt; bool press = false; wait -= dt; if (life.quiz != null && wait <= 0) { wait = 1.5f; if (life.quiz.told) life.Further(); else life.Answer(life.quiz.now.right); }
            if (life.choice != null && wait <= 0) { if (!lazy) life.Pick((int)(time * 7) % life.choice.n); wait = 1; }
            if (life.hasGoal)
            {
                if (goals != life.goals) { goals = life.goals; way.Find(walks ? feet : car, life.goal); wait = .6f; }
                float d = Flat(life.goal - car), stop = life.onFoot ? life.title == "FLAT BATTERY" ? 6.5f : 9 : Math.Min(life.reach * .55f, 5);
                if (walks && (!life.onFoot || Flat(life.goal - feet) > 30)) { speed = 0; var to = car - feet; to.Y = 0; if (to.Length() > 1.6f) feet += Vector3.Normalize(to) * 3.4f * dt; else { walks = false; wait = .8f; } }
                else if (!walks)
                {
                    bool there = d < stop; float want = there ? 0 : Math.Min(Most, MathF.Sqrt(2 * 3 * Math.Max(.3f, d - stop + 1))); way.Follow(car); Vector3 a = way.Point(7) - car, b = way.Point(20) - way.Point(9); a.Y = b.Y = 0;
                    if (a.LengthSquared() > 1 && b.LengthSquared() > 1) { float turn = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(b)), -1, 1)); if (turn > .25f) want = Math.Min(want, 5 + 3 / turn); }
                    if (wait > 0 || life.button != null && life.button.StartsWith("TAKE EMPTY")) want = 0;
                    { var e = (d < 14 || way.At > way.line.Count - 3 ? life.goal : way.Point(9)) - car; if (Math.Abs(Walker.Turn(MathF.Atan2(e.X, e.Z) - MathF.Atan2(on.X, on.Z))) > .7f) want = Math.Min(want, 2.5f); }
                    speed += Math.Clamp(want - speed, -5.5f * dt, 3.2f * dt); speed = Math.Max(0, speed); var to = way.Point(9) - car; to.Y = 0; if (d < 14 || way.At > way.line.Count - 3) { to = life.goal - car; to.Y = 0; }
                    if (to.Length() > .1f && speed > 0)
                    {
                        // The nose turns as quickly as the grip lets it.
                        float have = MathF.Atan2(on.X, on.Z), need = Walker.Turn(MathF.Atan2(to.X, to.Z) - have), may = Math.Max(1.2f, grip * 1.6f / Math.Max(1, speed)) * dt; have += Math.Clamp(need, -may, may); on = new Vector3(MathF.Sin(have), 0, MathF.Cos(have)); car += (Math.Abs(need) > .5f ? Vector3.Normalize(to) * .7f + on * .3f : on) * speed * dt; car.Y = map.Height(car.X, car.Z, car.Y + 2);
                    }
                    if (there && speed < .1f) { speed = 0; if (life.onFoot && wait <= 0) { walks = true; wait = .8f; feet = car + new Vector3(-on.Z, 0, on.X) * 1.6f; } }
                }
                else { speed = 0; var to = life.goal - feet; to.Y = 0; if (!life.busy && wait <= 0 && to.Length() > life.reach * .6f) feet += Vector3.Normalize(to) * 3.4f * dt; }
                press = life.button is { Length: > 0 } && !life.busy && wait <= 0 && life.choice == null && !Errands.Any(life.button.StartsWith);
            }
            else speed = Math.Max(0, speed - 6 * dt);
            var n = new Life.Now { car = car, carAhead = on, half = Half, wide = life.vehicle is "citybus" or "hauler" ? 1.27f : 1, walks = walks, speed = walks ? life.busy ? 0 : 1 : speed, place = walks ? feet : car, press = press, slow = (wasSpeed - speed) / dt, knock = knock };
            wasSpeed = speed; knock = 0; streets.Begin(); streets.Step(car, on, dt); life.Step(n, dt);
        }
        public void Run(float seconds, Func<bool> until = null) { for (double end = time + seconds; time < end && !(until?.Invoke() ?? false);) Step(.05f); }
        /// <summary>He is put somewhere, and stands or walks there.</summary>
        public void Put(Vector3 at, bool feet_) { if (feet_) { walks = true; feet = at; } else { walks = false; car = at; } speed = 0; }
        public void Still(float seconds, bool press = false) { for (float t = 0; t < seconds; t += .05f) Once(press); }
        public void Once(bool press, float pace = 0, float crash = 0) => life.Step(new Life.Now { car = car, carAhead = on, half = Half, wide = 1, walks = walks, speed = pace, place = walks ? feet : car, press = press, knock = crash }, .05f);
    }

    public static LifeSave Licensed(int level) => new() { licence = true, known = true, first = 255, xp = Life.Needs(level) };

    [Theory, InlineData(Job.Taxi), InlineData(Job.Courier), InlineData(Job.Service), InlineData(Job.Bus), InlineData(Job.Truck), InlineData(Job.Medic)]
    public void Each_job_brings_what_the_plan_says(Job job)
    {
        var rates = new List<double>(); foreach (int seed in new[] { 1, 2, 3 })
        {
            var b = new Bot(land.Value, Licensed(Life.From[(int)job]), seed); Assert.True(b.life.Begin(job)); b.Run(240, () => b.life.step > 0); Assert.True(b.life.step > 0, "never began: " + b.life.note); int from = b.save.earned; double t = b.time; int last = 0; double lastAt = t, longest = 0;
            for (double end = b.time + 900; b.time < end;) { b.Step(.05f); if (b.save.earned != last) { longest = Math.Max(longest, b.time - lastAt); last = b.save.earned; lastAt = b.time; } Assert.Equal(job, b.life.job); Assert.False(float.IsNaN(b.car.X + b.feet.X)); }
            double rate = (b.save.earned - from) / 15.0; rates.Add(rate); say.WriteLine($"{job} seed {seed}: {rate:0} a minute, level {b.life.Level}, longest pause {longest:0} s, fuel {b.save.fuel:0.00}"); if (seed == 1) say.WriteLine(string.Join("\n", b.news.Take(26))); Assert.True(longest < 260, $"{longest:0} s without pay\n" + string.Join("\n", b.news.TakeLast(12)));
        }
        double mean = rates.Average(), want = Life.Minute[(int)job]; say.WriteLine($"{job}: {mean:0} coins a minute, the plan says {want}"); Assert.InRange(mean, want * .65, want * 1.35);
    }

    [Fact] public void The_bus_line_is_the_same_for_all_and_lies_at_kerbs()
    {
        var map = land.Value; var l = BusLine.Of(map); Assert.InRange(l.Count, 8, 10); float round = 0; var near = new OpenMap.Solid[16]; var route = new Route(map); for (int i = 0; i < l.Count; i++)
        {
            var s = l[i]; var r = map.roads[s.road]; round += s.far; say.WriteLine($"{s.name}: {OpenMap.Street(r.name)} {s.mark:0} looks {s.way * 57.3f:0}, {s.far:0} m from the last one"); Assert.True((r.flags[s.row] & OpenMap.Pave) != 0); Assert.True(Bot.Flat(s.mark - s.stand) < 6); Assert.Equal(Surface.Road, map.On(s.mark.X, s.mark.Z, s.mark.Y + .5f));
            int n = map.Around(s.stand.X, s.stand.Z, .4f, near); for (int k = 0; k < n; k++) Assert.False(near[k].Away(s.stand.X, s.stand.Z, s.stand.X, s.stand.Z, out float d, out _, out _) && d < .1f, s.name + " stands in something");
            // On the right side of the road for who comes from the stop before.
            route.Find(l[(i + l.Count - 1) % l.Count].mark, r.At(s.row, 0)); Assert.Equal(s.hand, BusLine.Side(r, s.row, route));
        }
        say.WriteLine($"round {round:0} m"); Assert.InRange(round, 1500, 5000);
    }

    [Fact] public void Trucks_find_their_bays()
    {
        var b = new Bot(land.Value, Licensed(4), 1); Assert.True(b.life.Bays.Count >= 9); foreach (var q in b.life.Bays) { say.WriteLine($"{q.name} {q.at:0} {q.far:0} m"); Assert.InRange(q.far, 100, 3500); Assert.True(land.Value.Deep(q.at.X, q.at.Z, q.at.Y) < .1f); }
    }
}
