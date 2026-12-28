using System;
using System.Linq;
using ApexDrive.Net;
using ApexDrive.Server;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

public class CarTests
{
    readonly ITestOutputHelper say; public CarTests(ITestOutputHelper o) => say = o;

    /// <summary>One lap after half a lap to get going, in ms. hand: driven like the car of a person, with the handling of ARCADE.</summary>
    static double Lap(Circuit c, int car, bool hand, float skill = .9f)
    {
        var d = new Driver(c, car, 3, 1, 1, 0, .5f); if (hand) { d.sim.helpers = Helpers.Arcade; d.sim.gripScale = 1; } d.pilot.skill = skill; d.body.Place(c.Length * .5f, c.Line(c.Length * .5f), 30); var all = new[] { d.sim }; double way = 0, from = -1;
        for (int i = 1; i < 40000; i++) { float s = d.sim.s; d.Step(all, .01f, true); double was = way; way += c.Ahead(s, d.sim.s); if (from < 0 && way >= c.Length * .5) from = i; if (way >= c.Length * 1.5) return (i - from) * 10; }
        return double.PositiveInfinity;
    }

    /// <summary>On soft springs the body goes up and down. The others see car and wheels as one piece, so on the road they get 0, and only a real jump arrives.</summary>
    [Theory, InlineData(0), InlineData(1)] public void Others_see_the_wheels_on_the_road(int track)
    {
        var c = World.Circuits[track]; float most = 0, told = 0; foreach (int car in new[] { 0, 2, 18 })
        {
            var d = new Driver(c, car, 3, 1, 1, 0, .5f); d.sim.helpers = Helpers.Arcade; d.sim.gripScale = 1; d.pilot.skill = .9f; d.body.Place(c.Length * .5f, c.Line(c.Length * .5f), 30); var all = new[] { d.sim };
            for (int i = 0; i < 7000; i++) { d.Step(all, .01f, true); most = Math.Max(most, Math.Abs(d.body.Position.Y - c.Height(d.sim.s, d.sim.x))); var a = CarState.Of(d.sim, d.body.Position, d.body.Velocity, i); told = Math.Max(told, Math.Abs(a.high)); Assert.False(a.flags.HasFlag(CarFlags.Air)); }
            var up = d.body.Position; up.Y += 1; var j = CarState.Of(d.sim, up, d.body.Velocity, 0); Assert.InRange(j.high, .8f, 1); Assert.True(j.flags.HasFlag(CarFlags.Air));
        }
        say.WriteLine($"swings {most * 100:0.0} cm, told {told * 100:0.0} cm"); Assert.InRange(most, .01f, .1f); Assert.Equal(0, told);
    }

    [Fact] public void Everybody_shows_the_own_car_and_computers_drive_what_people_drive()
    {
        using var w = new World(); var a = w.Phone("ANNA", car: 3); var b = w.Phone("BEN"); a.net.Create(new Rules { laps = 1, cars = 12, level = 0, bots = true }); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null, 4, "race"); var g = b.net.race.grid;
        Assert.Equal(3, g.Single(x => x.who.name == "ANNA").who.car); Assert.Equal(0, g.Single(x => x.who.name == "BEN").who.car); var bots = g.Where(x => x.bot).Select(x => (int)x.who.car).ToArray(); Assert.Equal(10, bots.Length); Assert.Equal(5, bots.Count(k => k == 0)); Assert.All(bots, k => Assert.InRange(k, 0, Cars.All.Length - 1)); Assert.True(bots.Where(k => k > 0).Distinct().Count() > 3);
        // Later the same phone comes with another car.
        a.net.SetProfile(new Profile { name = "ANNA", car = 250, paint = 9 }); w.Until(() => b.net.room.members.Any(m => m.who.car == 250), 3, "the room hears of it"); w.Run(.5);
    }

    [Theory, InlineData(0), InlineData(1)] public void Online_every_car_is_as_quick(int track)
    {
        foreach (bool hand in new[] { false, true })
        {
            var t = Enumerable.Range(0, Cars.All.Length).Select(i => Lap(World.Circuits[track], i, hand)).ToArray(); say.WriteLine((hand ? "By hand: " : "Computer: ") + string.Join("  ", t.Select((x, i) => Cars.All[i].id + " " + (x / 1000).ToString("0.00"))));
            foreach (var x in t) Assert.InRange(x, t[0] * .985, t[0] * 1.015);
        }
    }
}
