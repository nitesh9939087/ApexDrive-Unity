using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using ApexDrive;
using Xunit;

// Every piece of the open world that the phone may have to draw: all its corners are real places, and the box round it is a real box. Unity throws away what is not.
public class LandTests
{
    static OpenMap map; static OpenMap Map() { if (map != null) return map; var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Assets/ApexDrive/World/open.bytes"))) d = Path.GetDirectoryName(d)!; return map = new OpenMap(File.ReadAllBytes(Path.Combine(d, "Assets/ApexDrive/World/open.bytes"))); }
    static void Real(Shape<LandV> s, string what, List<string> bad)
    {
        if (s.m == 0) return; int lost = 0; for (int i = 0; i < s.n; i++) { var p = s.v[i].at; if (!float.IsFinite(p.X + p.Y + p.Z) || p.Length() > 20000 || !float.IsFinite(s.v[i].uv.X + s.v[i].uv.Y)) lost++; } var b = s.hi - s.lo; if (lost > 0 || !float.IsFinite(b.Length()) || b.X < 0 || b.Y < 0 || b.Z < 0) bad.Add($"{what}: {lost} of {s.n} corners, box {s.lo} to {s.hi}"); Assert.True(s.n <= 65535, what);
    }

    [Fact] public void Every_piece_of_the_open_world_has_real_places()
    {
        var m = Map(); var s = new Stretch(); var bad = new List<string>(); void All(string what) { Real(s.ground, what + " ground", bad); Real(s.side, what + " side", bad); Real(s.signs, what + " signs", bad); Real(s.neon, what + " neon", bad); Real(s.town, what + " town", bad); }
        foreach (var r in m.roads) if (r.Paved) for (int i = 0; i < (r.closed ? r.n : r.n - 1); i += 64) { s.BuildOpen(m, r, i); All($"road {r.name} {i}"); }
        foreach (var p in m.pads) { s.Place(m, p); All("pad " + p.name); } for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) { s.Stand(m, i, j); All($"stand {i} {j}"); }
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }
}
