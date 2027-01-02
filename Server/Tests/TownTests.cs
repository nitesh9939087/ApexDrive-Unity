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

/// <summary>The one town that all people of a world share: the same cars at the same places on every phone, and not more news than a phone can take.</summary>
public class TownTests(ITestOutputHelper say)
{
    static Func<double, RoverState> Stands(float x, float z, float way = 0) => Rover.Stands(World.Land, x, z, way);
    static OpenMap.Zone City => World.Land.zones.First(q => q.name == "CITY CENTER");
    static (float x, float z) Street(string road, int row) { var r = World.Land.roads.First(q => q.name == road); return (r.x[row], r.z[row]); }

    [Fact] public void Two_phones_see_the_same_cars_at_the_same_places()
    {
        using var w = new World(null, true); var c = City; var line = w.Line(50, 30, .03); var a = w.Roams("ANNA", Stands(c.x, c.z)); var b = w.Roams("BEN", Stands(c.x + 40, c.z + 10), 5, line);
        w.Until(() => a.inside && b.inside && a.net.town.Count > 6 && b.net.town.Count > 6, 8, "a town"); Assert.True(a.net.HasTown); w.Run(.6); var off = new List<float>(); var real = new List<float>(); int both = 0, moving = 0; double end = a.net.ServerNow + 20000;
        w.Until(() =>
        {
            double t = a.net.ServerNow; lock (w.lobby) foreach (var m in w.lobby.Worlds[0].Town.Streets.cars)
            {
                if (!m.on || !a.net.town.At((byte)m.number, t, out var p) || p.life != (m.born & 7)) continue; float d = Flat(p.place, m.place); real.Add(d); if (m.speed > 3) moving++; if (!b.net.town.At((byte)m.number, t, out var q) || q.life != p.life) continue; both++; off.Add(Flat(p.place, q.place));
            }
            return t > end;
        }, 8, "some time"); off.Sort(); real.Sort(); say.WriteLine($"{both} looks, {moving} at moving cars: the two phones see a car {off[off.Count / 2]:0.00} m apart, {off[(int)(off.Count * .99)]:0.00} m at most but for one of a hundred; from the real place {real[real.Count / 2]:0.00} and {real[(int)(real.Count * .99)]:0.00} m");
        Assert.True(both > 500); Assert.InRange(off[(int)(off.Count * .97)], 0, 1); Assert.InRange(real[(int)(real.Count * .97)], 0, 1.5f);
    }
    static float Flat(Vector3 a, Vector3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

    [Fact] public void Cars_live_where_people_are_and_nowhere_else()
    {
        using var w = new World(null, true); var c = City; var a = w.Roams("ANNA", Stands(c.x, c.z)); w.Until(() => a.net.town.Count > 8, 6, "cars round one"); w.Run(1); lock (w.lobby) { var on = w.lobby.Worlds[0].Town.Streets.cars.Where(m => m.on).ToList(); say.WriteLine($"{on.Count} cars for one"); Assert.InRange(on.Count, 9, 26); Assert.All(on, m => Assert.InRange(Flat(m.place, new Vector3(c.x, 0, c.z)), 0, 360)); }
        // A second one far away has his own; and when he is carried to the first one, the cars there are for both, and his old ones go.
        var (x, z) = Street("ring", 900); bool there = true; var home = Stands(x, z); var city = Stands(c.x + 12, c.z); var b = w.Roams("BEN", t => there ? home(t) : city(t), 3); w.Until(() => b.net.town.Count > 4, 8, "cars round the other"); there = false; w.Until(() => b.net.town.Count > 8, 6, "he is in the town"); w.Run(1.2); lock (w.lobby) Assert.InRange(w.lobby.Worlds[0].Town.Streets.cars.Count(m => m.on), 9, 32);
        a.net.Roam(false); b.net.Roam(false); w.Until(() => w.lobby.Worlds.Count == 0, 4, "nobody, no town");
    }

    [Fact] public void Who_runs_into_a_car_moves_it_for_everybody()
    {
        using var w = new World(null, true); var c = City; var at = new Vector3(c.x, 0, c.z); Func<double, RoverState> go = t => { var s = Stands(at.X, at.Z)(t); s.speed = new Vector3(0, 0, 16); return s; }; var a = w.Roams("ANNA", go); var b = w.Roams("BEN", Stands(c.x + 30, c.z), 5); w.Until(() => b.net.town.Count > 8 && a.net.town.Count > 8, 8, "a town");
        // Beside a car that both see.
        TownCar car = default; w.Until(() => { double t = a.net.ServerNow; for (byte i = 0; i < Streets.TownCars; i++) if (a.net.town.At(i, t, out var p) && b.net.town.At(i, t, out _) && p.speed > 2 && Flat(p.place, new Vector3(c.x + 30, 0, c.z)) < 150) { car = p; at = p.place with { X = p.place.X - 3 }; return true; } return false; }, 8, "one that both see"); w.Run(.06);
        a.net.town.At(car.number, a.net.ServerNow, out car); var hit = new TownHit { number = car.number, life = car.life, x = car.place.X, z = car.place.Z, way = car.way, speedX = 9, speedZ = 0, spin = 1.5f }; a.net.Hit(hit);
        w.Until(() => b.net.town.At(car.number, b.net.ServerNow, out var q) && q.loose, 2, "it slides for the other one"); w.Until(() => b.net.town.At(car.number, b.net.ServerNow, out var q) && q.speed < .4f && q.loose, 3, "it stands"); b.net.town.At(car.number, b.net.ServerNow, out var end); a.net.town.At(car.number, a.net.ServerNow, out var mine); say.WriteLine($"pushed {end.place.X - car.place.X:0.0} m aside"); Assert.InRange(end.place.X - car.place.X, 1.5f, 5); Assert.InRange(Flat(end.place, mine.place), 0, 1);
        // From afar, or faster than he drives: that cannot be, and nothing happens.
        int no = w.lobby.Worlds[0].refused; w.Run(.2); hit.speedX = 60; a.net.Hit(hit); w.Until(() => w.lobby.Worlds[0].refused > no, 2, "not believed"); hit.speedX = 5; no = w.lobby.Worlds[0].refused; var far = w.Roams("CARA", Stands(c.x - 400, c.z)); w.Until(() => far.inside && far.now.place != default, 5, "one far away"); w.Run(.1); far.net.Hit(hit); w.Until(() => w.lobby.Worlds[0].refused > no, 2, "not believed from there");
        // After a while it finds back to its lane, or is towed away.
        at = new Vector3(c.x, 0, c.z - 30); w.Until(() => !b.net.town.At(car.number, b.net.ServerNow, out var q) || q.life != car.life || !q.loose && q.speed > 1, 9, "it goes on");
    }

    // Fifty who drive through the town and over the land. crowd: all of them round one corner.
    [Theory, InlineData(false), InlineData(true)] public void Fifty_drive_and_the_line_carries_it(bool crowd)
    {
        using var w = new World(null, true); var map = World.Land; var dice = new Random(5); var streets = map.roads.Where(r => r.Paved).ToArray(); var main = map.roads.First(r => r.name == "main");
        var all = Enumerable.Range(0, 50).Select(i => { var road = crowd ? main : i < 20 ? streets[i % streets.Length] : map.roads[i % map.roads.Count]; float length = road.n * 2; Func<double, RoverState> way; if (crowd) { int row = 40 + i * 2; var round = Rover.Along(map, road, row * 2, .1f, 0); var c = City; float r = 18 + i % 5 * 9, v = 8 + i % 7, from = i * .9f; way = t => { float a = from + (float)(t / 1000 * v / r % (Math.PI * 2)), sn = MathF.Sin(a), cs = MathF.Cos(a); return new RoverState { place = new Vector3(c.x + r * sn, 1, c.z + r * cs), speed = new Vector3(cs, 0, -sn) * v, turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, a + MathF.PI / 2), spin = v / r, gear = 3, throttle = .5f }; }; } else way = Rover.Along(map, road, dice.Next((int)length), 8 + dice.Next(18), road.half * .45f); return w.Roams("R" + i, way, i % 21); }).ToArray();
        w.Until(() => all.All(r => r.inside && r.others.Count == 49 && r.net.ClockGood), 15, "fifty"); w.Run(crowd ? .6 : 1.2); long B(Rover r) => r.net.Traffic.BytesReceived + 28 * r.net.Traffic.PacketsReceived; long S(Rover r) => r.net.Traffic.BytesSent + 28 * r.net.Traffic.PacketsSent; var had = all.Select(B).ToArray(); var sent = all.Select(S).ToArray(); double from = all[0].net.ServerNow; double work, town; lock (w.lobby) { work = w.worked; town = w.lobby.Worlds[0].Town.spent; } long townNews = w.lobby.Worlds[0].Town.news;
        w.Run(3); double s = (all[0].net.ServerNow - from) / 1000; lock (w.lobby) { work = w.worked - work; town = w.lobby.Worlds[0].Town.spent - town; } var kb = all.Select((r, i) => (B(r) - had[i]) / 1024.0 / s).Order().ToArray(); double up = all.Select((r, i) => (S(r) - sent[i]) / 1024.0 / s).Average(); int cars; lock (w.lobby) cars = w.lobby.Worlds[0].Town.Streets.cars.Count(c => c.on);
        say.WriteLine($"{s:0} s with {cars} cars of the town: each phone hears {kb[25]:0.0} KB a second, the busiest {kb[49]:0.0}, and says {up:0.0}; {(w.lobby.Worlds[0].Town.news - townNews) / s / 50:0} news of cars of the town a second for each");
        say.WriteLine($"the server works {work / s:0.0} ms in each second for this world, {town / s:0.0} of them for the town ({town / s / 20:0.000} ms a step): four full worlds take {work / s / 10 * 4:0} % of one core of this machine");
        Assert.InRange(kb[49], 1, 12); Assert.True(cars > (crowd ? 7 : 60), "cars " + cars); Assert.True(town / s < 30, "the town is cheap");
    }

    [Fact] public void A_car_of_the_town_comes_out_as_it_went_in()
    {
        var dice = new Random(2); float F(float a, float b) => a + (float)dice.NextDouble() * (b - a); for (int i = 0; i < 3000; i++)
        {
            var c = new TownCar { number = (byte)dice.Next(90), ride = (byte)dice.Next(11), coat = (byte)dice.Next(32), life = (byte)dice.Next(8), place = new Vector3(F(-1000, 1000), F(-5, 150), F(-1000, 1000)), way = F(-3.1f, 3.1f), turn = F(-1.5f, 1.5f), speed = F(0, 30), loose = i % 9 == 0, brakes = i % 2 == 0, hoots = i % 5 == 0, slide = F(-3, 3) }; var w = new NetDataWriter(); c.Write(w); Assert.Equal(TownCar.Bytes, w.Length); Assert.True(TownCar.Read(new NetDataReader(w.CopyData()), out var o));
            Assert.InRange(Flat(o.place, c.place), 0, .04f); Assert.InRange(Math.Abs(o.place.Y - c.place.Y), 0, .41f); Assert.InRange(Math.Abs(Walker.Turn(o.way - c.way)), 0, .0035f); Assert.InRange(Math.Abs(o.speed - c.speed), 0, .09f); Assert.Equal((c.number, c.ride, c.coat, c.life, c.loose, c.brakes, c.hoots), (o.number, o.ride, o.coat, o.life, o.loose, o.brakes, o.hoots)); if (c.loose) Assert.InRange(Math.Abs(Walker.Turn(o.slide - c.slide)), 0, .06f); else Assert.InRange(Math.Abs(o.turn - c.turn), 0, .03f);
        }
        var g = new NetDataWriter(); TownCar.WriteGone(g, 7); Assert.Equal(TownCar.GoneBytes, g.Length); Assert.False(TownCar.Read(new NetDataReader(g.CopyData()), out var gone)); Assert.Equal(7, gone.number); Assert.True(Rides.All.Length <= 31, "more kinds of cars than five bits can say"); Assert.True(Rides.Paints.Length <= 32, "more paints than five bits can say"); Assert.True(World.Land.roads.Where(r => r.Paved).Max(r => r.y.Max()) < 175 && World.Land.roads.Where(r => r.Paved).Min(r => r.y.Min()) > -20, "roads higher than the news can say");
    }
}
