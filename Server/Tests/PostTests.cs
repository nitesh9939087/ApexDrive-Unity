using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>Lamps and thin posts that a car runs over: which ones break, what it costs, and whether the post is found again in the shapes of the world, so that it can lie down (World/Felled.cs).</summary>
public class PostTests
{
    readonly ITestOutputHelper say; public PostTests(ITestOutputHelper o) => say = o;
    readonly struct Of : PostShape.ICorners { readonly LandV[] v; public Of(LandV[] v) => this.v = v; public Vector3 this[int i] => v[i].at; }

    [Fact] public void Every_lamp_is_found_in_the_shapes()
    {
        var map = OpenRig.Real(); map.Stand(); var st = new Stretch(); var lamps = ((OpenMap.Solid[])typeof(OpenMap).GetField("solids", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(map)).Where(o => Posts.Breaks(o)).ToList(); int found = 0, n = 0; var left = new HashSet<(float, float)>(lamps.Select(o => (o.ax, o.az))); Assert.True(lamps.Count > 300, lamps.Count + " lamps");
        foreach (var r in map.roads) if (r.Paved) for (int i = 0; i < (r.closed ? r.n : r.n - 1); i += 64)
        {
            st.BuildOpen(map, r, i); var v = new Of(st.signs.v); n++; foreach (var o in lamps) if (o.ax >= st.signs.lo.X && o.ax <= st.signs.hi.X && o.az >= st.signs.lo.Z && o.az <= st.signs.hi.Z && left.Contains((o.ax, o.az)) && PostShape.Lamp(v, st.signs.n, o.ax, o.az, out int first, out int count))
            {
                left.Remove((o.ax, o.az)); found++; Assert.Equal(RoadArchitect.LampOne.at.Length, count); float foot = 1e9f; for (int k = first; k < first + count; k++) foot = Math.Min(foot, st.signs.v[k].at.Y); Assert.InRange(foot, o.low - .2f, o.low + 1.5f);
                // No triangle goes from these corners to others.
                var t = st.signs.t; for (int k = 0; k < st.signs.m; k += 3) { bool a = t[k] >= first && t[k] < first + count, b = t[k + 1] >= first && t[k + 1] < first + count, c = t[k + 2] >= first && t[k + 2] < first + count; Assert.True(a == b && b == c); }
            }
        }
        say.WriteLine($"{lamps.Count} lamps that break, {found} found in {n} pieces of road"); Assert.InRange(left.Count, 0, lamps.Count / 100);
    }

    /// <summary>A sign on one post among other things that belong to somebody else.</summary>
    [Fact] public void A_sign_of_somebody_else_is_found_too()
    {
        var v = new List<LandV>(); void Box(Vector3 mid, Vector3 half) { for (int i = 0; i < 24; i++) v.Add(new LandV { at = mid + new Vector3((i & 1) == 0 ? -half.X : half.X, (i & 2) == 0 ? -half.Y : half.Y, (i & 4) == 0 ? -half.Z : half.Z) }); }
        Box(new(-6, 2, 0), new(3, 2, 3)); int from = v.Count; Box(new(10, 1.2f, 5), new(.05f, 1.3f, .05f)); Box(new(10, 2.2f, 5), new(.4f, .4f, .02f)); Box(new(14, 1, 5), new(1, 1, 1)); Assert.True(PostShape.Any(new Of(v.ToArray()), v.Count, 10, 5, 0, 2.5f, out int first, out int count)); Assert.Equal((from, 48), (first, count)); Assert.False(PostShape.Any(new Of(v.ToArray()), v.Count, 20, 5, 0, 2.5f, out _, out _));
    }

    [Theory, InlineData(2), InlineData(13), InlineData(19)] public void A_lamp_gives_way_and_a_tree_does_not(int car)
    {
        foreach (float kmh in new[] { 35f, 60, 100 })
        {
            var (after, _, _, down, before) = OpenBench.Pole(car, kmh, 0, true); say.WriteLine($"car {car}, lamp at {before:0}: {after:0} km/h left"); Assert.Equal(1, down); Assert.InRange(after / before, .76f, .95f);
            var tree = OpenBench.Pole(car, kmh, 0, false); Assert.Equal(0, tree.down); Assert.True(tree.after < kmh * .35f); Assert.True(tree.deep < .25f, tree.deep + " m in the trunk");
        }
        Assert.Equal(0, OpenBench.Pole(car, 24, 0, true, 0).down);
    }

    [Fact] public void The_list_of_what_lies_there()
    {
        var p = new Posts(); var o = new OpenMap.Solid { ax = 5, bx = 5, az = 7, bz = 7, r = .13f, low = 0, high = 7 }; Assert.True(Posts.Breaks(o)); Assert.False(p.Lies(5, 7)); p.Fell(o, new Vector3(0, -1, 20)); Assert.True(p.Lies(5, 7)); p.Fell(o, new Vector3(0, 0, 20)); Assert.Equal(1, p.count); Assert.Equal(1, p.down[0].way.Length(), 3);
        for (int i = 0; i < 40; i++) { o.ax = o.bx = 100 + i; p.Fell(o, new Vector3(3, 0, 0)); } Assert.Equal(41, p.count); Assert.True(p.Lies(139, 7)); Assert.False(p.Lies(5, 7)); p.Clear(); Assert.False(p.Lies(139, 7)); o.r = .3f; Assert.False(Posts.Breaks(o)); for (float v = 7; v < 90; v += 3) Assert.InRange(Posts.Costs(v), .1f, .2f);
    }
}
