using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>The life of the streets: four minutes of traffic and people in the middle of the town, and everybody keeps to what one may expect of him.</summary>
public class StreetTests(ITestOutputHelper say)
{
    static readonly Lazy<OpenMap> land = new(() => { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))) d = d.Parent!; var m = new OpenMap(File.ReadAllBytes(Path.Combine(d.FullName, "Assets/ApexDrive/World/open.bytes"))); m.Stand(); return m; });
    static bool Touch(Mover a, Mover b)
    {
        // Two boxes seen from above, a little smaller than the cars are.
        bool Apart(Mover p, Mover q) { foreach (var h in new[] { p.ahead, new Vector3(p.ahead.Z, 0, -p.ahead.X) }) { float R(Mover m) => MathF.Abs(Vector3.Dot(m.ahead, h)) * m.ride.half * .94f + MathF.Abs(m.ahead.Z * h.X - m.ahead.X * h.Z) * m.ride.wide * .9f; if (MathF.Abs(Vector3.Dot(p.place - q.place, h)) > R(p) + R(q)) return true; } return false; } return !Apart(a, b) && !Apart(b, a) && MathF.Abs(a.place.Y - b.place.Y) < 3;
    }

    [Theory, InlineData(8, -200), InlineData(-90, -290), InlineData(200, -20), InlineData(-500, 760)] public void Traffic_and_people_keep_to_their_ways(float x, float z)
    {
        var map = land.Value; var t = new Streets(map, 3) { wantCars = 20, wantSouls = 24 }; var eye = new Vector3(x, map.Height(x, z), z); var look = new Vector3(0, 0, 1); int touch = 0, off = 0, inHouse = 0, onRoad = 0, steps = 0, most = 0, mostSouls = 0, jumps = 0; double moving = 0, all = 0; float stood = 0; var was = new Dictionary<int, Vector3>(); var still = new Dictionary<int, float>(); var near = new OpenMap.Solid[16]; var where = new List<string>(); const float dt = .02f;
        for (float s = 0; s < 240; s += dt)
        {
            t.Begin(); t.Step(eye, look, dt); steps++; var on = t.cars.Where(c => c.on).ToArray(); most = Math.Max(most, on.Length); mostSouls = Math.Max(mostSouls, t.souls.Count(q => q.on));
            foreach (var c in on) { if (was.TryGetValue(c.born, out var p) && (p - c.place).Length() > 1.2f) { jumps++; if (jumps < 4) where.Add($"jump {p} {c.place}"); } was[c.born] = c.place; all++; if (c.speed > .5f) moving++; still[c.born] = c.speed < .4f ? still.GetValueOrDefault(c.born) + dt : 0; stood = Math.Max(stood, still[c.born]); Assert.False(float.IsNaN(c.place.X + c.ahead.X + c.speed)); }
            if (steps % 10 != 0) continue; for (int i = 0; i < on.Length; i++) { var c = on[i]; for (int k = 0; k < i; k++) if (Touch(c, on[k])) { touch++; if (where.Count < 14) where.Add($"{s:0.0}s {c.ride.id} {c.place:0} {c.speed:0.0} and {on[k].ride.id} {on[k].place:0} {on[k].speed:0.0}"); } if (map.On(c.place.X, c.place.Z, c.place.Y + .5f) != Surface.Road) off++; }
            foreach (var q in t.souls.Where(q => q.on)) { int n = map.Around(q.place.X, q.place.Z, .5f, near); for (int i = 0; i < n; i++) if (near[i].Away(q.place.X, q.place.Z, q.place.X, q.place.Z, out float d, out _, out _) && d < .05f) { inHouse++; if (inHouse < 9) where.Add($"{s:0.0}s soul {q.place} in {(near[i].box ? "box" : "post")} {near[i].ax:0} {near[i].az:0} on {map.roads[q.road].name} h{q.hand} aside {q.aside:0.0}"); } if (q.scared <= 0 && !q.crossing && map.Along(q.place.X, q.place.Z, q.place.Y, out _, out var spot, 0) && spot.away < spot.half - .6f && map.OnPad(q.place.X, q.place.Z, out _) < .5f) { onRoad++; if (where.Count < 14) where.Add($"{s:0.0}s soul {q.place:0} on {map.roads[q.road].name} d{q.dir} h{q.hand} beside {map.roads[spot.road].name}, row {q.row:0.0} of {map.roads[q.road].n}, told {q.told}, wait {q.wait:0.0}, scared {q.scared:0.0}, act {q.act}, {q.speed:0.0} m/s"); } }
        }
        say.WriteLine($"{most} cars, {mostSouls} people, moving {moving / Math.Max(1, all) * 100:0} %, stood at most {stood:0} s, touching {touch}, off the road {off}, jumps {jumps}, in a wall {inHouse}, on the road {onRoad} of {steps / 10}\n" + string.Join("\n", where));
        Assert.True(most > 8, "cars"); Assert.True(touch < 60, "touch"); Assert.True(off < 20, "off"); Assert.True(jumps == 0, "jump"); Assert.True(inHouse < 40, "walls"); Assert.True(onRoad < 60, "road"); Assert.True(moving / all > .55, "they move");
    }
}
