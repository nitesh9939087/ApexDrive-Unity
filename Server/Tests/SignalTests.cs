using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>The traffic lights of the town: what they show, that everybody keeps to them, and that the streets stay open.</summary>
public class SignalTests(ITestOutputHelper say)
{
    static readonly Lazy<OpenMap> land = new(() => { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))) d = d.Parent!; var m = new OpenMap(File.ReadAllBytes(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))); m.Stand(); return m; });

    [Fact] public void Never_green_for_both_and_always_yellow_before_red()
    {
        var all = land.Value.Signals.all; Assert.InRange(all.Count, 5, 8); foreach (var c in all)
        {
            Assert.InRange(c.arms.Count, 3, 4); var was = Signals.Look(c, c.a, 1e9); for (double t = 1e9; t < 1e9 + 200; t += .05)
            {
                var a = Signals.Look(c, c.a, t); var b = Signals.Look(c, c.b, t); Assert.True(a >= Lamp.Red || b >= Lamp.Red, "one of both is red"); if (a == Lamp.Red && was != Lamp.Red) Assert.Equal(Lamp.Yellow, was); if (a == Lamp.Green && was != Lamp.Green) Assert.Equal(Lamp.Ready, was);
                // Who may walk over a road has time to get over it before its cars get green.
                if (Signals.Walks(c, c.a, t)) { Assert.True(a == Lamp.Red && Signals.Until(c, c.a, t) >= Signals.Walk - .01f); } was = a;
            }
        }
        // The same for everybody who knows the time, whatever he has seen before.
        Assert.Equal(Signals.Look(all[3], all[3].a, 123456.7), Signals.Look(new Signals(land.Value).all[3], all[3].a, 123456.7));
    }

    [Fact] public void Who_drives_over_the_line_at_red_is_noticed_and_nobody_else()
    {
        var map = land.Value; var s = map.Signals; int seen = 0; foreach (var c in s.all) foreach (var arm in c.arms)
        {
            double red = 1000; while (Signals.Look(c, arm.road, red) != Lamp.Red || Signals.Look(c, arm.road, red - 1) != Lamp.Red) red += .25; double green = red; while (Signals.Look(c, arm.road, green) != Lamp.Green) green += .25; Vector3 before = arm.line - arm.into * .4f, after = arm.line + arm.into * .3f;
            Assert.True(s.CrossedRed(before, after, arm.into, red), "over the line at red"); Assert.False(s.CrossedRed(before, after, arm.into, green), "at green"); Assert.False(s.CrossedRed(after, before, -arm.into, red), "the other way");
            Assert.False(s.CrossedRed(before - arm.into * 9, before, arm.into, red), "before the line"); Assert.False(s.CrossedRed(after, after + arm.into, arm.into, red), "on the crossing");
            Assert.True(s.RedFor(arm.line - arm.into * 20, arm.into, red), "red before him");
            Assert.False(s.RedFor(arm.line - arm.into * 20, arm.into, green), "green before him");
            Assert.False(s.RedFor(arm.line - arm.into * 20, -arm.into, red) && Signals.Look(c, arm.road, red) == Lamp.Red && s.Coming(arm.line - arm.into * 20, -arm.into, 60, out var other, out _, out _) && other == c, "away from it"); seen++;
            // The mast stands beside the road and not in a house.
            Assert.True(map.Along(arm.post.X, arm.post.Z, arm.post.Y, out _, out var spot) && spot.away > spot.half + .5f, "post " + arm.post);
        }
        say.WriteLine(seen + " arms");
    }

    [Theory, InlineData(-40, -230, 20), InlineData(-130, -120, 20), InlineData(8, -300, 24)] public void Half_an_hour_of_traffic_without_a_jam_and_nobody_goes_at_red(float x, float z, int cars)
    {
        var map = land.Value; var t = new Streets(map, 5) { wantCars = cars, wantSouls = 24 }; var eye = new Vector3(x, map.Height(x, z), z); const float dt = .02f; int red = 0, passed = 0, touching = 0, walkers = 0, wrong = 0; double metres = 0, on = 0; float longest = 0; var was = new Dictionary<int, Vector3>(); var still = new Dictionary<int, float>(); var bad = new List<string>(); var where = new List<string>();
        var souls = new Dictionary<int, bool>(); for (int step = 0; step < 90000; step++)
        {
            t.Begin(); t.Step(eye, new Vector3(0, 0, 1), dt); foreach (var c in t.cars)
            {
                if (!c.on) continue; var nose = c.place + c.ahead * c.ride.half; on += dt; metres += c.speed * dt; if (was.TryGetValue(c.born, out var p) && (p - nose).Length() < 3) { if (map.Signals.Coming(nose, c.ahead, .01f, out _, out var arm, out float line) && line <= 0) { float before = Vector3.Dot(arm.line - p, arm.into); if (before > 0) { passed++; if (map.Signals.CrossedRed(p, nose, c.ahead, t.clock)) { red++; if (bad.Count < 9) bad.Add($"{step * dt:0.0}s {c.ride.id} {c.place:0.0} {c.speed:0.0} m/s"); } } } } was[c.born] = nose;
                float s = c.speed < .4f ? still.GetValueOrDefault(c.born) + dt : 0; still[c.born] = s; if (s > longest) { longest = s; if (s > 60 && where.Count < 6 && step % 50 == 0) where.Add($"{step * dt:0}s {c.ride.id} stands {s:0} s at {c.place:0.0}"); }
            }
            if (step % 10 == 0) for (int i = 0; i < t.cars.Length; i++) for (int k = 0; k < i; k++) if (t.cars[i].on && t.cars[k].on && Touch(t.cars[i], t.cars[k])) { touching++; if (bad.Count < 9) bad.Add($"{step * dt:0.0}s touch {t.cars[i].ride.id} {t.cars[i].place:0.0} {t.cars[k].ride.id} {t.cars[k].place:0.0}"); }
            // People step onto a street with lights only when they may.
            foreach (var s in t.souls) { if (!s.on || s.scared > 0) { continue; } bool had = souls.GetValueOrDefault(s.born); if (s.crossing && !had) { walkers++; foreach (var q in map.Signals.all) { float dx = s.place.X - q.x, dz = s.place.Z - q.z; if (dx * dx + dz * dz > 14 * 14) continue; if (!Signals.Walks(q, q.a, t.clock) && !Signals.Walks(q, q.b, t.clock)) wrong++; } } souls[s.born] = s.crossing; }
        }
        say.WriteLine($"{passed} over the lines, {red} at red, {metres / on * 3.6:0} km/h in the middle, stood at most {longest:0} s, touching {touching}, people crossed {walkers}, {wrong} against the light\n" + string.Join("\n", bad.Concat(where)));
        Assert.Equal(0, red); Assert.True(passed > 400, "they get over the crossings"); Assert.True(longest < 90, "jam"); Assert.True(touching < 90, "touch"); Assert.True(metres / on > 4, "pace"); Assert.Equal(0, wrong);
    }
    static bool Touch(Mover a, Mover b) { bool Apart(Mover p, Mover q) { foreach (var h in new[] { p.ahead, new Vector3(p.ahead.Z, 0, -p.ahead.X) }) { float R(Mover m) => MathF.Abs(Vector3.Dot(m.ahead, h)) * m.ride.half * .94f + MathF.Abs(m.ahead.Z * h.X - m.ahead.X * h.Z) * m.ride.wide * .9f; if (MathF.Abs(Vector3.Dot(p.place - q.place, h)) > R(p) + R(q)) return true; } return false; } return (a.place - b.place).LengthSquared() < 150 && !Apart(a, b) && !Apart(b, a) && MathF.Abs(a.place.Y - b.place.Y) < 3; }
}
