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
public class JobTests(ITestOutputHelper say)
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
        var map = land.Value; var l = BusLine.Of(map); Assert.InRange(l.Count, 8, 12); float round = 0; int paved = 0, wrong = 0; var near = new OpenMap.Solid[16]; var route = new Route(map); for (int i = 0; i < l.Count; i++)
        {
            var s = l[i]; var r = map.roads[s.road]; round += s.far; say.WriteLine($"{s.name}: {OpenMap.Street(r.name)} {s.mark:0} looks {s.way * 57.3f:0}, {s.far:0} m from the last one"); if ((r.flags[s.row] & OpenMap.Pave) != 0) paved++; Assert.True(Bot.Flat(s.mark - s.stand) < 6); Assert.Equal(Surface.Road, map.On(s.mark.X, s.mark.Z, s.mark.Y + .5f));
            int n = map.Around(s.stand.X, s.stand.Z, .4f, near); for (int k = 0; k < n; k++) Assert.False(near[k].Away(s.stand.X, s.stand.Z, s.stand.X, s.stand.Z, out float d, out _, out _) && d < .1f, s.name + " stands in something");
            // On the right side of the road for who comes from the stop before.
            route.Find(l[(i + l.Count - 1) % l.Count].mark, r.At(s.row, 0)); if (s.hand != BusLine.Side(r, s.row, route)) { wrong++; say.WriteLine(s.name + ": the line comes from the other side"); }
        }
        say.WriteLine($"round {round:0} m"); Assert.True(paved >= l.Count - 3); Assert.True(wrong <= 1); Assert.InRange(round, 1500, 9000);
    }

    [Fact] public void Trucks_find_their_bays()
    {
        var b = new Bot(land.Value, Licensed(4), 1); Assert.True(b.life.Bays.Count >= 9); foreach (var q in b.life.Bays) { say.WriteLine($"{q.name} {q.at:0} {q.far:0} m"); Assert.InRange(q.far, 100, 3500); Assert.True(land.Value.Deep(q.at.X, q.at.Z, q.at.Y) < .1f); }
    }

    // --- No dead ends -------------------------------------------------------------------------------------------------
    [Theory, InlineData(Job.Taxi), InlineData(Job.Courier), InlineData(Job.Service), InlineData(Job.Bus), InlineData(Job.Truck), InlineData(Job.Medic)]
    public void Who_leaves_in_the_middle_can_go_on(Job job)
    {
        // At every step of the job he gets out and walks away, or drives somewhere else, for a while; then he goes on and is paid all the same.
        foreach (int after in new[] { 3, 12, 25, 40, 60 })
        {
            var b = new Bot(land.Value, Licensed(5), 7 + after); Assert.True(b.life.Begin(job)); b.Run(240, () => b.life.step > 0); b.Run(after); int step = b.life.step; var car = b.car; bool walked = b.walks; var feet = b.feet;
            if (after % 2 == 0) { b.Put(car + new Vector3(4, 0, 0), true); for (int i = 0; i < 600; i++) { b.feet += new Vector3(.12f, 0, 0); b.Once(false, 2.4f); } } else { for (int i = 0; i < 600; i++) { b.car += new Vector3(.3f, 0, 0); b.walks = false; b.Once(false, 6); } }
            Assert.Equal(job, b.life.job); Assert.True(b.life.hasGoal || b.life.choice != null || b.life.busy || b.life.step > 0);
            b.Put(car, false); int had = b.save.earned; b.Run(420, () => b.save.earned > had); Assert.True(b.save.earned > had, $"{job} left at step {step} after {after} s: now step {b.life.step}, {b.life.title} | {b.life.note}, button {b.life.button}\n" + string.Join("\n", b.news.TakeLast(8)));
        }
    }

    [Fact] public void Nobody_without_coins_or_level_is_stuck()
    {
        var map = land.Value; var b = new Bot(map, new LifeSave(), 3); b.Still(.5f); foreach (Job j in Enum.GetValues(typeof(Job))) if (j != Job.None) Assert.Equal(j is Job.School or Job.Courier, b.life.Begin(j));
        b.life.Stop(false); b.save.licence = true; Assert.False(b.life.Begin(Job.Bus)); Assert.False(b.life.Begin(Job.Truck)); Assert.False(b.life.Begin(Job.Medic)); Assert.Equal("FROM LEVEL 4", b.life.Needs(Job.Truck)); Assert.Null(b.life.Needs(Job.Taxi));
        // Run dry with empty pockets: a can for nothing, once a day; then the pumps give a little.
        b.coins = 0; b.save.fuel = 0; b.Put(new Vector3(-90, map.Height(-90, -100), -100), false); b.Still(2); Assert.Equal("OPEN THE SPARE CAN", b.life.button); b.Once(true); Assert.Equal(.1f, b.save.fuel, 2); b.save.fuel = 0; b.Still(1); Assert.Null(b.life.button);
        b.coins = 60; b.Still(.2f); Assert.StartsWith("CALL PETROL HELP", b.life.button); b.Once(true); Assert.Equal(20, b.coins); Assert.Equal(.25f, b.save.fuel, 2); b.day++; b.save.fuel = 0; b.Still(.2f); Assert.Equal("OPEN THE SPARE CAN", b.life.button);
        foreach (var p in map.Places.all.Where(p => p.kind == PlaceKind.Fuel))
        {
            b.coins = 0; b.save.fuel = 0; b.Put(p.spot, false); b.Still(1); Assert.StartsWith("FILL UP", b.life.button); b.Once(true); Assert.Equal(.1f, b.save.fuel, 2); b.coins = 30; b.Still(.3f); b.Once(true); Assert.Equal(0, b.coins); Assert.InRange(b.save.fuel, .25f, .4f); b.coins = 500; b.Still(.3f); int cost = b.life.FillCost(); b.Once(true); Assert.Equal(1, b.save.fuel, 2); Assert.Equal(500 - cost, b.coins); b.Still(.3f); Assert.True(b.life.button == null || !b.life.button.StartsWith("FILL"));
        }
        // A fine without coins is a debt; the next pay gives up three tenths of it at most, and then it is gone.
        b.coins = 40; Assert.Equal(40, b.life.Fine(100, "TOO FAST")); Assert.Equal(0, b.coins); Assert.Equal(60, b.save.debt); b.Put(new Vector3(0, map.Height(0, -40), -40), false); Assert.True(b.life.Begin(Job.Courier)); b.Run(900, () => b.save.debt == 0); Assert.Equal(0, b.save.debt); Assert.True(b.coins > 100);
        b.coins = 10; b.save.debt = 25; Assert.Equal(10, b.life.PayDebt()); Assert.Equal(15, b.save.debt); b.coins = 50; Assert.Equal(15, b.life.PayDebt()); Assert.Equal(35, b.coins);
    }

    [Fact] public void Places_give_what_they_promise()
    {
        var map = land.Value; var b = new Bot(map, Licensed(1), 3) { coins = 300 }; b.Still(.3f); b.save.paid = 15; Place P(string id) => map.Places.Of(id);
        b.Put(P("cafe").door, true); b.Still(1); Assert.StartsWith("EAT", b.life.button); b.Once(true); Assert.True(b.life.busy); b.Still(3); Assert.Equal(275, b.coins); Assert.InRange(b.save.fed, 590, 600); Assert.Equal(1, b.save.meals);
        string page = null; b.life.Opens = p => page = p; b.Put(P("bank").door, true); b.Still(1); Assert.Equal("BANK", b.life.button); b.Once(true); Assert.Equal("bank", page); Assert.Equal(200, b.life.Bring(200)); Assert.Equal(75, b.life.Bring(1000)); Assert.Equal(275, b.save.bank); Assert.Equal(-100, b.life.Bring(-100)); Assert.Equal(100, b.coins); Assert.Equal(3, b.life.Grown);
        b.save.worked = Life.PayEvery - .01f; b.Still(.1f); Assert.Equal(178, b.save.bank); Assert.Equal(200, b.coins); b.save.bank = 1000000; Assert.Equal(Life.GrowMost, b.life.Grown);
        // The first clothes cost nothing anywhere, then only at home; in the shop they cost 50.
        b.Put(P("police").door, true); b.Still(.5f); Assert.True(b.life.Dress(3)); Assert.Equal(200, b.coins); Assert.False(b.life.Dress(4)); Assert.Equal(3, b.save.who); b.Put(P("clothes").door, true); b.Still(.5f); Assert.True(b.life.Dress(4)); Assert.Equal(150, b.coins);
        var flat = b.life.estates.First(e => !e.shop); b.save.owned[flat.number] = true; b.Put(flat.door, true); b.save.worked = 300; b.Still(.5f); Assert.True(b.life.Dress(5)); Assert.Equal(150, b.coins); Assert.Equal("REST AT HOME", b.life.button); b.Once(true); b.Still(3); Assert.InRange(b.coins, 150 + b.life.Income / 2 - 5, 150 + b.life.Income / 2 + 5); Assert.True(b.save.worked < 5); b.Still(1); Assert.NotEqual("REST AT HOME", b.life.button);
        // The garage: only when something is broken, for what the body of the car says, and a rough repair for who has nothing.
        float whole = 1; int mended = 0, patched = 0; b.life.body = new Life.Body { health = () => whole, price = () => 80, repair = () => { whole = 1; mended++; }, patch = () => { whole = .6f; patched++; } }; b.Put(P("garage").spot, false); b.coins = 200; b.Still(1); Assert.True(b.life.button == null || !b.life.button.StartsWith("REPAIR"));
        whole = .4f; b.Still(.5f); Assert.Equal("REPAIR   80", b.life.button); b.Once(true); Assert.Equal(1, mended); Assert.Equal(120, b.coins); whole = .2f; b.coins = 0; b.Still(.5f); b.Once(true); Assert.Equal(1, patched); Assert.Equal(0, b.coins);
    }

    [Fact] public void Ten_percent_more_for_who_has_eaten_and_for_each_in_a_row()
    {
        float Pays(Action<LifeSave> how) { var s = Licensed(1); how(s); var b = new Bot(land.Value, s, 11); b.life.Begin(Job.Service); b.Run(600, () => s.fixes >= 1); return s.earned; }
        float plain = Pays(_ => { }), fed = Pays(s => s.fed = 600); Assert.InRange(fed / plain, 1.05, 1.15);
        var c = new Bot(land.Value, Licensed(1), 4); c.life.Begin(Job.Courier); int rows = 0; c.life.Done = r => { if (!r.gift) { rows = r.row; Assert.Equal(Math.Min(25, 5 * (r.row - 1)), r.streak); } }; c.Run(700); Assert.True(rows > 6);
    }

    // --- Theory --------------------------------------------------------------------------------------------------------
    [Fact] public void The_theory_asks_five_and_lets_him_try_again()
    {
        var map = land.Value; foreach (var q in Life.Questions) { Assert.InRange(q.right, 0, q.answers.Length - 1); Assert.Equal(3, q.answers.Length); Assert.True(q.ask.Length < 60, q.ask); Assert.True(q.why.Length < 80, q.why); Assert.All(q.answers, a => Assert.True(a.Length < 27, a)); }
        var b = new Bot(map, new LifeSave(), 5); b.life.Begin(Job.School); b.Put(b.life.YardSpot(Job.School), false); b.Still(.2f); var l = b.life; Assert.NotNull(l.quiz); Assert.Equal(5, l.quiz.order.Distinct().Count());
        for (int i = 0; i < 5; i++) { l.Answer((l.quiz.now.right + 1) % 3); Assert.True(l.quiz.told); Assert.False(l.quiz.right); l.Answer(l.quiz.now.right); Assert.False(l.quiz.right); l.Further(); } Assert.NotNull(l.quiz); Assert.Equal(0, l.quiz.bad); Assert.False(b.save.theory);
        for (int i = 0; i < 5; i++) { l.Answer(i == 2 ? (l.quiz.now.right + 1) % 3 : l.quiz.now.right); b.Once(true); } Assert.Null(l.quiz); Assert.True(b.save.theory); b.Still(.2f); Assert.Equal(1, l.step);
        // Not passed on the road: the theory counts still.
        l.Begin(Job.School); b.Still(.2f); Assert.Null(l.quiz); Assert.Equal(1, l.step);
    }

    // --- First steps and tasks of the day --------------------------------------------------------------------------------
    [Fact] public void Somebody_new_is_led_through_eight_steps()
    {
        var map = land.Value; var s = new LifeSave(); var b = new Bot(map, s, 2) { coins = 1000 }; int bought = 0; b.life.Bought = () => bought; b.Still(.5f); Assert.True(s.known); Assert.Equal(0, b.life.NextFirst); Assert.InRange(s.fuel, .5f, .6f); var got = new List<int>();
        void Check(int k) { b.Still(.5f); Assert.Equal(k, b.life.NextFirst); got.Add(b.gifts); } b.day = 1; s.day = 1; s.paid = 15;
        b.walks = true; b.feet = new Vector3(5, map.Height(5, -40), -40); for (int i = 0; i < 400; i++) b.Once(false, 1.5f); Check(1); Assert.Equal(1, b.life.Hint(out int which)); Assert.Equal(1, which); Assert.Equal(Job.School, Life.Firsts[1].job);
        b.walks = false; b.life.Begin(Job.School); b.Run(400, () => s.licence); Check(2); b.life.Begin(Job.Taxi); b.Run(400, () => s.trips > 0); b.life.Stop(); Check(3);
        b.Put(map.Places.Nearest(PlaceKind.Fuel, b.car).spot, false); b.Still(1); b.Once(true); Check(4); b.life.Begin(Job.Courier); b.Run(600, () => s.parcels > 1); b.life.Stop(); Check(5); bought = 1; Check(6); b.Put(map.Places.Of("garage").spot, false); b.Still(1); Check(7);
        s.xp = Math.Max(s.xp, Life.Needs(3)); b.Still(1); Assert.Equal(-1, b.life.NextFirst); Assert.Equal(Life.Firsts.Sum(f => f.coins), b.gifts); int all = b.gifts; b.Still(3); Assert.Equal(all, b.gifts);
    }

    [Fact] public void Who_was_here_before_is_not_paid_for_old_steps()
    {
        var s = new LifeSave { licence = true, met = true, xp = Life.Needs(5), trips = 30, parcels = 12, fixes = 4 }; var b = new Bot(land.Value, s, 2); b.life.Bought = () => 3; s.day = b.day; s.paid = 15; b.Still(1); Assert.Equal(0, b.gifts); Assert.Equal(3, b.life.NextFirst); Assert.Equal(1, s.fuel, 2); b.save.fills = 1; b.Still(1); Assert.Equal(150, b.gifts); Assert.Equal(6, b.life.NextFirst);
    }

    [Fact] public void Tasks_of_sixty_days_can_all_be_done()
    {
        var map = land.Value; var seen = new HashSet<int>(); var sets = new HashSet<string>(); foreach (int level in new[] { 1, 2, 3, 5 }) foreach (bool licence in new[] { false, true }) for (int day = 2600; day < 2660; day++)
        {
            var s = Licensed(level); s.licence = licence; var b = new Bot(map, s, 1) { day = day }; b.Still(.3f); Assert.Equal(day, s.day); Assert.Equal(new[] { 0, 1, 2 }, s.task.Select(t => Life.Chores[t].group)); foreach (int t in s.task) { seen.Add(t); var c = Life.Chores[t]; Assert.True(c.job == Job.None || b.life.May(c.job), $"{c.text} at level {level}"); Assert.True(c.text.Length < 32); } sets.Add(string.Join(",", s.task));
            // The same day has the same tasks for the same person.
            var again = new Bot(map, Same(level, licence), 5) { day = day }; again.Still(.3f); Assert.Equal(s.task, again.save.task);
        }
        LifeSave Same(int level, bool licence) { var q = Licensed(level); q.licence = licence; return q; }
        say.WriteLine($"{seen.Count} of {Life.Chores.Length} tasks came, {sets.Count} different sets"); Assert.Equal(Life.Chores.Length, seen.Count);
        // What no job does: enough of it is there.
        Assert.True(map.traps.Count >= 1 && map.ramps.Count >= 3 && map.drifts.Count >= 1 && map.Places.all.Count(p => p.kind != PlaceKind.Home) >= 6 && map.Places.First(PlaceKind.Cafe) != null && map.Places.First(PlaceKind.Fuel) != null);
    }

    [Theory, InlineData(6, Job.Taxi), InlineData(7, Job.Taxi), InlineData(8, Job.Courier), InlineData(9, Job.Courier), InlineData(10, Job.Service), InlineData(11, Job.Bus), InlineData(12, Job.Truck), InlineData(13, Job.Medic), InlineData(14, Job.Service), InlineData(15, Job.Courier), InlineData(0, Job.Taxi), InlineData(2, Job.Service), InlineData(20, Job.Bus)]
    public void Work_fulfils_the_tasks(int task, Job job)
    {
        var s = Licensed(5); var b = new Bot(land.Value, s, 3); b.Still(.3f); s.task[0] = s.task[1] = s.task[2] = task; Array.Clear(s.did); s.paid = 6; b.life.Begin(job); b.Run(1300, () => (s.paid & 1) != 0); say.WriteLine($"{Life.Chores[task].text}: after {b.time / 60:0.0} minutes as {job}"); Assert.True((s.paid & 1) != 0, $"{s.did[0]} of {Life.Chores[task].much}"); Assert.Equal(Life.Chores[task].coins + Life.AllThree, b.gifts);
    }

    [Fact] public void What_the_game_reports_fulfils_the_other_tasks()
    {
        var map = land.Value; for (int t = 0; t < Life.Chores.Length; t++)
        {
            var c = Life.Chores[t]; if (c.deed is not (Deed.Drift or Deed.Jump or Deed.Trap or Deed.Walk or Deed.Meal or Deed.Fill or Deed.Visit or Deed.Fast or Deed.Rough or Deed.Clean)) continue; var s = Licensed(5); var b = new Bot(map, s, 3) { coins = 500 }; b.Still(.3f); s.task[0] = s.task[1] = s.task[2] = t; Array.Clear(s.did); s.paid = 6;
            void Go(float pace, float seconds, bool wild = false) { b.car = wild ? new Vector3(300, 0, 300) : new Vector3(-90, 0, -200); b.car.Y = map.Height(b.car.X, b.car.Z); for (float q = 0; q < seconds; q += .05f) b.Once(false, pace); }
            switch (c.deed)
            {
                case Deed.Drift: for (int i = 0; i < 6; i++) b.life.Did(Deed.Drift, 600); break; case Deed.Jump: case Deed.Trap: for (int i = 0; i < 4; i++) b.life.Did(c.deed); break; case Deed.Walk: b.walks = true; Go(3, 180); break; case Deed.Fast: Go(25, 60); Assert.False(b.life.Paid_(0)); Go(35, 60); break; case Deed.Rough: Go(12, 90); Assert.False(b.life.Paid_(0)); Go(12, 90, true); break;
                case Deed.Clean: Go(12, 180); b.Once(false, 12, 4); Assert.Equal(0, s.did[0], 1); Go(12, 215); break; case Deed.Meal: b.Put(map.Places.Of("cafe2").spot, false); b.Still(1.2f); b.Once(true); b.Still(3); break; case Deed.Fill: s.fuel = .5f; b.Put(map.Places.Of("fuel3").spot, false); b.Still(1); b.Once(true); break; case Deed.Visit: foreach (var p in map.Places.all) { b.Put(p.spot, false); b.Still(1); } break;
            }
            b.Still(.5f); Assert.True(b.life.Paid_(0), $"{c.text}: {s.did[0]} of {c.much}");
        }
    }

    [Fact] public void Days_and_clocks_do_no_harm()
    {
        var s = Licensed(3); var b = new Bot(land.Value, s, 3) { day = 2700 }; b.Still(.3f); void All(int day) { b.day = day; b.Still(.5f); for (int i = 0; i < 3; i++) { var c = Life.Chores[s.task[i]]; b.life.Did(c.deed, c.much); b.Still(.5f); } Assert.Equal(15, s.paid); }
        int start = b.gifts; All(2700); int one = b.gifts - start; Assert.Equal(s.task.Sum(t => Life.Chores[t].coins) + Life.AllThree, one); Assert.Equal(1, s.days); b.Still(2); Assert.Equal(start + one, b.gifts);
        // A day back: the tasks stay done. Far ahead, and back again: no reward is lost, no day is stuck.
        b.day = 2699; b.Still(.5f); Assert.Equal(15, s.paid); Assert.Equal(2700, s.day); All(2703); Assert.Equal(2, s.days); All(9000); Assert.Equal(3, s.days); b.day = 2704; b.Still(.5f); Assert.Equal(2704, s.day); Assert.Equal(0, s.paid); All(2704); Assert.Equal(4, s.days); for (int d = 2705; d < 2708; d++) All(d); Assert.Equal(7, s.days); Assert.Equal(1, s.weeks); Assert.Contains(b.news, n => n.Contains("A WEEK OF TASKS"));
    }

    [Fact] public void Milestones_pay_once()
    {
        var s = Licensed(10); var b = new Bot(land.Value, s, 3); b.Still(.3f); s.paid = 15; s.km = 60; s.trips = 25; s.parcels = 50; Assert.Equal(4, b.life.Ripes); Assert.False(b.life.Claim(1)); for (int again = 0; again < 2; again++) for (int i = 0; i < Life.Medals.Length; i++) b.life.Claim(i); Assert.Equal(0, b.life.Ripes); Assert.Equal(300 + 400 + 400 + 1000, b.gifts); Assert.Equal(12, Life.Medals.Length);
    }

    // --- Saves ----------------------------------------------------------------------------------------------------------
    static readonly JsonSerializerOptions fields = new() { IncludeFields = true };
    static string Text(LifeSave s) => JsonSerializer.Serialize(s, fields);
    static LifeSave Any(Random r)
    {
        int I(int n) => r.Next(n); var s = new LifeSave { who = I(9), xp = I(5000), trips = I(90), parcels = I(90), fixes = I(90), paydays = I(40), licence = I(2) == 0, met = I(2) == 0, fuel = (float)r.NextDouble(), worked = I(600), riders = I(300), rounds = I(20), loads = I(30), patients = I(30), meals = I(9), fills = I(9), perfect = I(30), quick = I(30), earned = I(20000), fines = I(900), debt = I(3) == 0 ? I(300) : 0, bank = I(5000), km = I(900), walked = I(9000), hours = I(50), rated = I(60), theory = I(2) == 0, can = 2700 + I(4), first = I(256), known = true, medals = I(4096), day = 2700 + I(3), paid = I(8), places = I(4096), tasks = I(90), days = I(30), lastDay = 2698 + I(5), weeks = I(4) };
        s.rating = 1 + 4 * (float)r.NextDouble(); for (int i = 0; i < 6; i++) s.owned[i] = I(4) == 0; for (int g = 0; g < 3; g++) { s.task[g] = (g * 6 + I(5)) % Life.Chores.Length; s.did[g] = I(900); } s.Mend(); return s;
    }
    [Fact] public void Two_phones_lose_nothing_and_pay_nothing_twice()
    {
        var r = new Random(4); for (int i = 0; i < 400; i++)
        {
            var a = Any(r); var b = Any(r); if (i % 3 == 0) { b.day = a.day; Array.Copy(a.task, b.task, 3); } var ab = a.Copy(); ab.Join(b.Copy()); var ba = b.Copy(); ba.Join(a.Copy());
            // Joined with itself it stays the same; joined once more with either it stays the same; both ways it is the same life (but for who one is, and the tank).
            var aa = a.Copy(); aa.Join(a.Copy()); Assert.Equal(Text(a), Text(aa)); var abb = ab.Copy(); abb.Join(b.Copy()); abb.Join(a.Copy()); Assert.Equal(Text(ab), Text(abb)); ba.who = ab.who; ba.fuel = ab.fuel; ba.worked = ab.worked; Assert.Equal(Text(ab), Text(ba));
            Assert.Equal(a.first | b.first, ab.first); Assert.Equal(a.medals | b.medals, ab.medals); Assert.True(ab.days >= Math.Max(a.days, b.days)); Assert.True(ab.bank >= Math.Max(a.bank, b.bank)); Assert.True(ab.earned >= a.earned && ab.km >= b.km && ab.weeks >= a.weeks); if (a.day == b.day) { int both = a.task.SequenceEqual(b.task) ? a.paid | b.paid : 0; Assert.Equal(both, ab.paid & both); }
            // A copy is a life of its own.
            var c = a.Copy(); c.did[0] += 5; c.task[1]++; c.owned[3] = !c.owned[3]; Assert.NotEqual(Text(a), Text(c)); Assert.NotEqual(c.did[0], a.did[0]); Assert.NotEqual(c.owned[3], a.owned[3]);
        }
    }

    [Fact] public void A_save_from_before_opens()
    {
        const string old = "{\"who\":4,\"xp\":612,\"trips\":7,\"parcels\":9,\"fixes\":3,\"paydays\":5,\"licence\":true,\"met\":true,\"fuel\":0.4,\"worked\":212.5,\"owned\":[true,false,false,false,false,false,false,false,false,false,false,false,false,false,false,false]}"; var s = JsonSerializer.Deserialize<LifeSave>(old, fields)!; s.Mend();
        Assert.Equal(612, s.xp); Assert.True(s.licence && s.owned[0]); Assert.Equal(0, s.debt); Assert.Equal(3, s.task.Length); var b = new Bot(land.Value, s, 3); b.Still(1); Assert.True(s.known); Assert.Equal(4, s.who); Assert.InRange(s.fuel, .39f, .41f); Assert.True((s.first & 0b10000111) == 0b10000111); Assert.True(b.life.Begin(Job.Bus)); var t = JsonSerializer.Deserialize<LifeSave>(Text(s), fields)!; t.Mend(); Assert.Equal(Text(s), Text(t));
        // And what is broken is made right.
        var bad = new LifeSave { task = null, did = new float[1], rating = float.NaN, km = -4, debt = -9, owned = null }; bad.Mend(); Assert.Equal(3, bad.did.Length); Assert.Equal(0, bad.debt); Assert.Equal(0, bad.rating); var far = new LifeSave { task = new[] { 1, 999, 2 }, day = 5, paid = 3 }; far.Mend(); Assert.Equal(0, far.paid);
    }

    /// <summary>Nothing is thrown away in an ordinary picture: that would make the phone stutter.</summary>
    [Theory, InlineData(Job.None), InlineData(Job.Taxi), InlineData(Job.Courier), InlineData(Job.Service), InlineData(Job.Bus), InlineData(Job.Truck), InlineData(Job.Medic)]
    public void A_step_makes_no_garbage(Job job)
    {
        var b = new Bot(land.Value, Licensed(5), 2); if (job != Job.None) { b.life.Begin(job); b.Run(200, () => b.life.step > 0); } b.Run(20); long most = 0, all = 0; int steps = 0, dear = 0;
        for (int i = 0; i < 6000; i++) { b.Step(.05f); var n = new Life.Now { place = b.walks ? b.feet : b.car, car = b.car, carAhead = b.on, half = 2.3f, wide = 1, walks = b.walks, speed = b.walks ? 1 : b.speed }; long was = GC.GetAllocatedBytesForCurrentThread(); b.life.Step(n, 0); long got = GC.GetAllocatedBytesForCurrentThread() - was; most = Math.Max(most, got); all += got; steps++; if (got > 0) dear++; }
        say.WriteLine($"{job}: {all / (double)steps:0.0} bytes a step, {dear} of {steps} steps with something, at most {most}"); Assert.True(dear < steps * .02, $"{dear} of {steps} steps");
    }
}
