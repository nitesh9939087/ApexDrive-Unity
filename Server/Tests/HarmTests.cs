using System;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>The condition of a car in the open world (Core/Harm.cs): what blows take, what the driver feels of it, and what the workshop asks.</summary>
public class HarmTests
{
    readonly ITestOutputHelper say; public HarmTests(ITestOutputHelper o) => say = o;
    static Harm New(float health = 1, int coins = 4000, float weight = 1500, float rough = 0) { var h = new Harm(); h.Take(health, coins, weight, rough); return h; }

    [Fact] public void A_harder_blow_takes_more_and_one_alone_never_everything()
    {
        float last = -1; for (float kmh = 0; kmh <= 300; kmh += 5) { float took = Harm.Of(kmh / 3.6f); Assert.True(took >= last); last = took; if (kmh % 25 == 0) say.WriteLine($"{kmh} km/h: {took * 100:0} %"); }
        Assert.Equal(0, Harm.Of(Harm.Free)); Assert.InRange(Harm.Of(30 / 3.6f), .04f, .10f); Assert.InRange(Harm.Of(50 / 3.6f), .12f, .22f); Assert.InRange(Harm.Of(100 / 3.6f), .4f, .6f); Assert.InRange(last, .7f, .85f);
        var h = New(); h.Blow(new Vector3(0, 0, 1), 90); Assert.InRange(h.whole, .1f, .3f);
    }

    [Fact] public void The_part_that_was_hit_suffers_most()
    {
        (Vector3 from, int zone)[] blows = { (new(.3f, 0, 1), Harm.Front), (new(0, 0, -1), Harm.Rear), (new(-1, 0, .2f), Harm.Left), (new(1, 0, -.4f), Harm.Right) }; foreach (var (from, zone) in blows)
        {
            var h = New(); h.Blow(from, 14); Assert.Equal(1, h.blows); for (int i = 0; i < 4; i++) { Assert.InRange(h.zone[i], 0, 1); if (i != zone) Assert.True(h.zone[zone] < h.zone[i] - .05f); } Assert.True(h.zone[Harm.Engine] < 1);
        }
        // In front sits the engine.
        var a = New(); a.Blow(new(0, 0, 1), 14); var b = New(); b.Blow(new(0, 0, -1), 14); Assert.True(a.zone[Harm.Engine] < b.zone[Harm.Engine]);
        // An SUV of two tons stands more than a light car.
        var heavy = New(1, 0, 2200); var light = New(1, 0, 950); heavy.Blow(new(0, 0, 1), 14); light.Blow(new(0, 0, 1), 14); Assert.True(heavy.whole > light.whole + .02f);
    }

    [Fact] public void What_one_feels_of_it_comes_softly()
    {
        float power = 2, fastest = 2000; for (float w = 1; w >= 0; w -= .01f) { var h = New(w); Assert.True(h.Power <= power + 1e-4f && (power > 1 || power - h.Power < .012f)); Assert.True(h.Fastest <= fastest + 1e-3f); if (fastest < 900) Assert.True(fastest - h.Fastest < 3.5f); power = h.Power; fastest = h.Fastest; }
        var good = New(.61f); Assert.Equal(1, good.Power); Assert.Equal(0, good.Smoke); Assert.Equal(0, good.Pull); var tired = New(.45f); Assert.InRange(tired.Power, .85f, .95f); Assert.Equal(0, tired.Smoke); var bad = New(.29f); Assert.True(bad.Smoke > 0 && bad.Fastest * 3.6f is > 190 and < 215); Assert.Equal(Harm.Crawl, New(0).Fastest, 3);
    }

    [Fact] public void It_pulls_to_the_side_that_was_hit()
    {
        var h = New(.5f); h.Blow(new(1, 0, .1f), 10); float gas = 1, steer = 0; bool boost = true; h.Hands(ref gas, ref steer, ref boost, 30); Assert.InRange(steer, .001f, .05f); Assert.True(boost && gas is > .8f and < 1);
        h = New(.5f); h.Blow(new(-1, 0, .1f), 10); gas = 1; steer = 0; h.Hands(ref gas, ref steer, ref boost, 30); Assert.InRange(steer, -.05f, -.001f); steer = 0; h.Hands(ref gas, ref steer, ref boost, 0); Assert.Equal(0, steer);
        // A whole car does what the hands say, to the last bit.
        gas = .7f; steer = -.3f; boost = true; New().Hands(ref gas, ref steer, ref boost, 50); Assert.Equal(.7f, gas); Assert.Equal(-.3f, steer); Assert.True(boost);
    }

    /// <summary>Quite broken: it still drives, up a hill too, as fast as a bicycle.</summary>
    [Theory, InlineData(2), InlineData(13), InlineData(19)] public void A_broken_car_crawls_home(int car)
    {
        foreach (var (slope, low, high) in new[] { (0f, 26f, 36f), (.12f, 20f, 36f) })
        {
            var h = New(0); var r = new OpenRig(OpenRig.Field(OpenMap.Cover.Tar, slope), car); r.Put(0, slope > 0 ? -60 : 0, 0, 0); for (float t = 0; t < 12; t += OpenRig.Dt) { var c = new Controls { throttle = 1, boost = true }; h.Hands(ref c.throttle, ref c.steer, ref c.boost, r.sim.forward); r.Step(c); }
            say.WriteLine($"car {car}, slope {slope}: {r.KmH:0.0} km/h"); Assert.InRange(r.KmH, low, high);
        }
    }

    [Fact] public void Jumping_is_free_and_only_hard_landings_cost()
    {
        var h = New(); Assert.Equal(0, h.Land(5)); Assert.Equal(0, h.Land(6.4f)); Assert.Equal(1, h.whole); Assert.InRange(h.Land(11), .02f, .12f); var suv = New(1, 0, 2000, 1); Assert.True(suv.Land(11) < 1 - h.whole); Assert.Equal(0, suv.Land(8));
        var p = New(); Assert.InRange(p.Post(60 / 3.6f), .005f, .03f); Assert.InRange(p.Post(80), .03f, .05f);
    }

    [Fact] public void The_workshop_asks_twenty_to_two_hundred_and_fifty()
    {
        Assert.Equal(0, Harm.Price(1, 1, 4000)); Assert.Equal(0, Harm.Price(.5f, .4f, 4000)); int before = 0; for (float w = .97f; w >= 0; w -= .05f) { int p = Harm.Price(w, 1, 4000); Assert.InRange(p, 20, 250); Assert.True(p >= before && p % 5 == 0); before = p; } Assert.Equal(250, Harm.Price(0, 1, 12000)); Assert.True(Harm.Price(.5f, 1, 0) < Harm.Price(.5f, 1, 12000)); Assert.InRange(Harm.Price(.8f, 1, 0), 20, 35);
        foreach (var c in Cars.All) say.WriteLine($"{c.name}: half broken {Harm.Price(.5f, 1, c.price)}, quite broken {Harm.Price(0, 1, c.price)}");
    }

    [Fact] public void The_part_for_the_jobs_works_without_a_car_too()
    {
        var was = Harm.Now; try
        {
            Harm.Now = null; Assert.Equal(1, Harm.Health); Assert.Equal(0, Harm.RepairPrice()); Harm.Repair();
            var h = Harm.Now = New(.3f); Assert.Equal(.3f, Harm.Health, 3); int all = Harm.RepairPrice(), some = Harm.RepairPrice(Harm.Basic); Assert.True(all > some && some > 0); Harm.Repair(Harm.Basic); Assert.Equal(Harm.Basic, Harm.Health, 3); Assert.Equal(1, h.repairs); Harm.Repair(.2f); Assert.Equal(Harm.Basic, Harm.Health, 3); Harm.Repair(); Assert.Equal(1, Harm.Health); foreach (var z in h.zone) Assert.Equal(1, z); Assert.Equal(0, Harm.RepairPrice());
            h.Take(float.NaN, 0, 1500, 0); Assert.Equal(1, h.whole);
        }
        finally { Harm.Now = was; }
    }
}
