using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ApexDrive.Net;
using ApexDrive.Server;
using LiteNetLib.Utils;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

public class WireTests(ITestOutputHelper say)
{
    [Fact] public void A_car_survives_the_way()
    {
        var a = new CarState { time = -1234, s = 4799.98f, x = -7.31f, high = .043f, yaw = -.3f, along = 92.4f, aside = -3.2f, spin = 1.2f, steer = -.21f, throttle = 1, brake = .4f, gear = 7, flags = CarFlags.Boost | CarFlags.Drift }; var w = new NetDataWriter(); a.Write(w); Assert.Equal(24, w.Length); var b = CarState.Read(new NetDataReader(w));
        Assert.Equal(a.time, b.time); Assert.Equal(a.s, b.s); Assert.Equal(a.x, b.x, .002); Assert.Equal(a.high, b.high, .001); Assert.Equal(a.yaw, b.yaw, .0002); Assert.Equal(a.along, b.along, .006); Assert.Equal(a.aside, b.aside, .006); Assert.Equal(a.spin, b.spin, .001); Assert.Equal(a.steer, b.steer, .006); Assert.Equal(1, b.throttle); Assert.Equal(.4f, b.brake, .04); Assert.Equal(7, b.gear); Assert.Equal(a.flags, b.flags);
    }

    [Fact] public void All_cars_fit_into_one_packet() { var w = new NetDataWriter(); for (byte i = 0; i < Wire.MostCars; i++) new CarNews { car = i }.Write(w, 0); Assert.InRange(w.Length + 8, 100, 1000); }

    [Theory, InlineData("nitesh", "NITESH"), InlineData("  <b>x</b> ", "BXB"), InlineData("", "RACER"), InlineData(null, "RACER"), InlineData("नितेश", "RACER"), InlineData("ABCDEFGHIJKLMNOP", "ABCDEFGHIJKL"), InlineData("a b_c-1", "A B_C-1")]
    public void Names_are_plain(string raw, string clean) => Assert.Equal(clean, Wire.CleanName(raw));

    [Theory, InlineData("1.2.3.4", true, "1.2.3.4", 7777), InlineData(" race.example.com:9000 ", true, "race.example.com", 9000), InlineData("", false, "", 7777), InlineData("1.2.3.4:x", false, "", 0), InlineData("a b", false, "", 0)]
    public void Addresses(string t, bool good, string host, int port) { Assert.Equal(good, NetClient.Split(t, out var h, out var p)); if (good) { Assert.Equal(host, h); Assert.Equal(port, p); } }

    [Fact] public void Lights_go_on_one_after_the_other()
    {
        var r = new RaceInfo { hold = 500 }; Assert.Equal(0, r.Lights(-500 - 5 * RaceInfo.LightEvery - 1)); for (int i = 1; i <= 5; i++) Assert.Equal(i, r.Lights(-500 - (6 - i) * RaceInfo.LightEvery + 10)); Assert.Equal(5, r.Lights(-1)); Assert.Equal(0, r.Lights(0));
    }

    [Fact] public void Ranks() { Assert.Equal("BRONZE", Rank.Name(1000)); Assert.Equal("SILVER", Rank.Name(1050)); Assert.Equal("ACE", Rank.Name(5000)); }

    /// <summary>What the others see of a car on a phone network, against where it really is.</summary>
    [Theory, InlineData(60, 15, 0), InlineData(110, 40, .03), InlineData(180, 80, .08)]
    public void Other_cars_are_shown_where_they_are(int delay, int shake, double loss)
    {
        var c = World.Circuit; var d = new Driver(c, 0, 3, 2, 1, 0, .5f); d.body.Place(100, 0, 50); var all = new[] { d.sim }; var f = new Follower(c); var dice = new Random(3); var way = new List<(double at, CarState s)>(); var off = new List<float>(); var side = new List<float>(); var jolt = new List<float>(); Vector3 last = default, lastV = default; int jumps = 0;
        for (int i = 0; i < 10000; i++)
        {
            double t = i * 10; d.Step(all, .01f, true); if (i % 5 == 0 && dice.NextDouble() >= loss) way.Add((t + delay + dice.NextDouble() * shake, CarState.Of(d.sim, d.body.Position, d.body.Velocity, (int)t)));
            foreach (var w in way.Where(w => w.at <= t).OrderBy(w => w.at).ToArray()) { if (f.Take(w.s, t)) jumps++; way.Remove(w); } if (!f.Has) continue;
            var a = f.At(t); a.Pose(c, out var p, out _, out _); if (i > 100) { off.Add(Math.Abs(c.Ahead(a.s, d.sim.s))); side.Add(Math.Abs(a.x - d.sim.x)); var v = (p - last) / .01f; if (i > 110) jolt.Add((v - lastV).Length()); lastV = v; } last = p;
        }
        float P(List<float> l, double q) => l.OrderBy(x => x).ElementAt((int)(l.Count * q)); say.WriteLine($"late {delay}+{shake} ms, lost {loss:P0}: along {P(off, .5):0.00} / {P(off, .95):0.00} / {off.Max():0.00} m, side {P(side, .5):0.00} / {P(side, .95):0.00} / {side.Max():0.00} m, jolt {P(jolt, .5):0.00} / {P(jolt, .99):0.00} / {jolt.Max():0.00} m/s, jumps {jumps}");
        Assert.Equal(1, jumps); Assert.True(P(off, .95) < .1 + delay * .006, "along"); Assert.True(P(side, .95) < .05 + delay * .003, "side"); Assert.True(P(jolt, .99) < 5, "jolt");
    }
}
