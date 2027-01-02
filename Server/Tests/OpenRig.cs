using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace ApexDrive.Tests;

/// <summary>
/// One car in the open world, moved as Unity's Rigidbody moves it, with the thumbs of a person on the arrows. The tests use it, and the bench in Tools/handling prints its numbers.
/// It drives on the real map, or on a made-up one: a wide even field of one kind of ground, level or on a slope, with a wall on it.
/// </summary>
public sealed class OpenRig
{
    public const float Dt = .01f;
    public readonly CarSim sim; public readonly CarSpec spec; public readonly OpenMap map;
    public Vector3 place, speed, spin; public Quaternion turned = Quaternion.Identity; public float time;
    float button, wheel; public Vector3 lastPush;

    public OpenRig(OpenMap map, int car, float wet = 0)
    {
        this.map = map; map.Stand(); spec = Cars.Spec(car); var helpers = Helpers.Arcade;
        sim = new CarSim(spec, new Circuit(map)) { helpers = helpers, mine = true, quick = 1.2f, wet = wet };
    }

    /// <summary>way: degrees from north; v: metres a second.</summary>
    public OpenRig Put(float x, float z, float way, float v = 0, float settle = .6f)
    {
        float y = map.Height(x, z); sim.PlaceOpen(x, z, y, way * MathF.PI / 180, out place, out turned, v); speed = Ahead * v; spin = Vector3.Zero; button = wheel = 0;
        // The springs find their place before anything is measured.
        float foot = v > 1 ? .25f : 0; for (float t = 0; t < settle; t += Dt)
        {
            Step(0, foot, 0); if (v > 1) speed = new Vector3(Ahead.X * v, speed.Y, Ahead.Z * v);
        }
        time = 0; return this;
    }

    public Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, turned);
    public Vector3 Up => Vector3.Transform(Vector3.UnitY, turned);
    public float KmH => sim.speed * 3.6f;

    /// <summary>side: -1, 0 or 1, the arrow that is held.</summary>
    public void Step(int side, float gas, float brake, bool lever = false, bool drift = false, bool back = false)
    {
        float steer = ArcadeCar.Hand(ref button, ref wheel, side, sim.forward, Dt * 1.2f);
        Step(new Controls { ease = true, tap = true, steer = steer, throttle = gas, brake = brake, lever = lever, drift = drift, back = back });
    }
    public void Step(Controls c)
    {
        sim.Step(c, place, turned, speed, spin, Dt); time += Dt;
        var middle = place + Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned); var was = speed;
        speed += (sim.force / spec.mass + new Vector3(0, -9.81f, 0)) * Dt; lastPush = (speed - was) / Dt;
        var t = Vector3.Transform(sim.torque, Quaternion.Conjugate(turned));
        spin += Vector3.Transform(new Vector3(t.X / spec.inertiaPitch, t.Y / spec.inertiaYaw, t.Z / spec.inertiaRoll), turned) * Dt; spin *= 1 - .02f * Dt;
        float w = spin.Length(); if (w > 12) { spin *= 12 / w; w = 12; }
        middle += speed * Dt; if (w > 1e-6f) turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(spin / w, w * Dt) * turned);
        place = middle - Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned);
    }

    // --- Maps -------------------------------------------------------------------------------------------------
    static OpenMap real;
    public static OpenMap Real()
    {
        if (real != null) return real;
        foreach (var from in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() }) for (var d = from; d != null; d = Path.GetDirectoryName(d)) if (File.Exists(Path.Combine(d, At))) return real = new OpenMap(File.ReadAllBytes(Path.Combine(d, At)));
        throw new FileNotFoundException(At);
    }
    const string At = "Assets/ApexDrive/World/open.bytes";

    static readonly Dictionary<(OpenMap.Cover, float, bool, bool), OpenMap> fields = new();
    /// <summary>A field of one kind of ground. Tar: it is as even as a car park. slope: metres up for each metre to the north. wall: a long wall from south to north, its face 10 m east of the middle. posts: two trunks as thick as a tree at x 50.6 and -50.6, and on tar lamps beside the middle.</summary>
    public static OpenMap Field(OpenMap.Cover cover, float slope = 0, bool wall = false, bool posts = false)
    {
        var key = (cover, slope, wall, posts); lock (fields) if (fields.TryGetValue(key, out var had)) return had;
        const int n = 257; const float cell = 8, low = -800, step = .03f; var s = new MemoryStream(); var w = new BinaryWriter(s); void S(string t) { var b = Encoding.UTF8.GetBytes(t); w.Write(b.Length); w.Write(b); }
        w.Write(Encoding.ASCII.GetBytes("OPN1")); w.Write(n); w.Write(cell); w.Write(low); w.Write(step);
        float High(int j) => slope * (j * cell - OpenMap.Half) + 20; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) w.Write((ushort)Math.Clamp((High(j) - low) / step, 0, 65535));
        for (int i = 0; i < n * n; i++) w.Write((byte)cover); int m = n / 2 + 1; w.Write(new byte[m * m]);
        // Tar on a slope is a very wide road, because only roads may climb.
        bool road = cover == OpenMap.Cover.Tar && (slope != 0 || posts); w.Write(road ? 1 : 0); if (road)
        {
            const int rows = 900; S("slope"); w.Write((int)RoadKind.Street); w.Write(0); w.Write(rows); w.Write(40f); const float f = 1;
            for (int i = 0; i < rows; i++) { float z = i * 2 - 900; w.Write(0f); w.Write(slope * z + 20); w.Write(z); w.Write(0f); w.Write(f); w.Write(0f); w.Write(0f); w.Write(99999f); } var flags = new byte[rows]; if (posts) Array.Fill(flags, (byte)OpenMap.Lamps); w.Write(flags);
        }
        w.Write(0);                                                                                                                                       // no river
        bool pad = cover == OpenMap.Cover.Tar && !road; w.Write(pad ? 1 : 0); if (pad) { S("field"); w.Write(0f); w.Write(0f); w.Write(900f); w.Write(900f); w.Write(20f); }
        w.Write(0); w.Write(0); w.Write(posts ? 1 : 0); if (posts) { S("trunks"); w.Write(0f); w.Write(0f); w.Write(0f); w.Write(100f); } w.Write(0); w.Write(wall ? 1 : 0); if (wall) { w.Write(20f); w.Write(0f); w.Write(0f); w.Write(10f); w.Write(700f); w.Write(3f); w.Write(0f); } w.Write(0);
        w.Flush(); var map = new OpenMap(s.ToArray()); map.Stand(); lock (fields) fields[key] = map; return map;
    }
}
