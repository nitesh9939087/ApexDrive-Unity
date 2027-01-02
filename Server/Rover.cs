using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>A make-believe phone in the open world: the network code of the game, and a car that goes along a way that somebody gives it. For tests and pictures, and to see how much a server can carry.</summary>
public sealed class Rover
{
    public sealed class Seen { public Roamer who; public RoverFollower car; public int news, dots; public Vector2 dot; public double firstAt, lastAt; }
    public readonly NetClient net = new(); public readonly Dictionary<byte, Seen> others = new(); public byte slot; public int called = -1, calledBy = -1; public bool inside; public Profile who; public ushort show; readonly byte[] token; readonly OpenMap map; readonly Func<double, RoverState> way; double nextSend; public RoverState now; public long told; public double say = 6000;

    /// <summary>way: where the car is at a time of the server.</summary>
    public Rover(string name, int car, Func<double, RoverState> way, OpenMap map = null, byte[] token = null)
    {
        this.way = way; this.map = map; this.token = token ?? RandomNumberGenerator.GetBytes(16); who = new Profile { name = name, car = (byte)car, paint = (byte)(car % 8) };
        net.RoamersCame += (what, own, list) =>
        {
            slot = own; if (what == RoamersNews.All) { inside = true; foreach (var k in others.Keys.Where(k => list.All(o => o.slot != k)).ToArray()) others.Remove(k); }
            foreach (var o in list) { if (what == RoamersNews.Gone) { others.Remove(o.slot); if (o.slot == own) inside = asked = false; continue; } if (o.slot == own) continue; if (!others.TryGetValue(o.slot, out var s) || s.who.id != o.id) others[o.slot] = s = new Seen { car = new RoverFollower(map) }; s.who = o; }
        };
        net.RoverMoved += (k, s) => { if (!others.TryGetValue(k, out var o)) return; o.car.Take(s, net.ServerNow); if (o.news++ == 0) o.firstAt = net.ServerNow; o.lastAt = net.ServerNow; }; net.DotMoved += (k, x, z) => { if (others.TryGetValue(k, out var o)) { o.dots++; o.dot = new Vector2(x, z); } }; net.CalledOut += (k, p) => { calledBy = k; called = p; };
        net.Changed += () => { if (net.link == Link.Lost) inside = false; if (net.link != Link.On) toldRole = default; };
        net.Talked += (where, k, text) => heard.Add((where, k, text)); net.RoleCame += (k, r_) => { if (k == slot) badge = r_.badge; else roles[k] = r_; }; net.Holding += (a, b, much) => held = Math.Max(held, much); net.Arrested += (a, b, stars, pay) => { arrests.Add((a, b, stars, pay)); if (b == slot) role.stars = toldRole.stars = 0; };
        net.DashCame += n => { dashes.Add(n); if (n.step == DashStep.Asked && races) { answerAt = net.ServerNow + 1500; asker = n.who; } else if (n.step == DashStep.Route) Race(n.goAt); else if (n.step == DashStep.Over) run = null; }; net.LiftCame += (step, guest, host) => { lifts.Add((step, guest, host)); if (step == LiftStep.Asked && takes) net.AskLift(LiftAsk.Yes, guest); };
    }

    // --- What people do with each other -------------------------------------------------------------------------------------
    /// <summary>What this one is for the others; the server hears of it when it changes. badge: it takes him for an officer.</summary>
    public Role role; Role toldRole; public bool badge; public readonly Dictionary<byte, Role> roles = new(); public readonly List<(Talk where, byte who, string text)> heard = new(); public float held; public readonly List<(byte officer, byte other, int stars, int pay)> arrests = new(); public readonly List<DashNews> dashes = new(); public readonly List<(LiftStep step, byte guest, byte host)> lifts = new();
    /// <summary>He says yes to a race, drives it at this speed, and takes along who asks for a lift.</summary>
    public bool races = true, takes = true; public float pace = 17; double answerAt; byte asker; List<Vector3> run; double runFrom; public double runAhead;
    /// <summary>He writes one of these lines now and then, and is wanted or has his siren on now and then, so that there is something to see.</summary>
    public string[] lines; public bool lively; double lineAt, moodAt; int line;
    void Race(double goAt)
    {
        run = new List<Vector3> { now.place }; if (map != null) { var way_ = new Route(map); var at = now.place; foreach (var g in net.gates) { way_.Find(at, g.place); run.AddRange(way_.line); at = g.place; } } else foreach (var g in net.gates) run.Add(g.place); runFrom = goAt;
    }
    // Along the gates of a street race, on the ground of the map.
    RoverState Running(double t)
    {
        double left = Math.Max(0, t - runFrom) / 1000 * pace + (t > runFrom ? runAhead : 0); var p = run[0]; var h = now.Ahead; for (int i = 1; i < run.Count; i++) { float l = (run[i] - run[i - 1]).Length(); if (l < .01f) continue; h = (run[i] - run[i - 1]) / l; if (left <= l) { p = run[i - 1] + h * (float)left; break; } left -= l; p = run[i]; } h.Y = 0; if (h.LengthSquared() < .01f) h = Vector3.UnitZ;
        h = Vector3.Normalize(h); if (map != null) p.Y = map.Height(p.X, p.Z, p.Y + 1.5f) + .02f; return new RoverState { place = p, turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(h.X, h.Z)), speed = t > runFrom ? h * pace : default, gear = 3, throttle = .6f };
    }
    void Lives(double t)
    {
        if (answerAt > 0 && t > answerAt) { answerAt = 0; net.AskDash(DashAsk.Yes, asker); } if (!role.Equals(toldRole)) { toldRole = role; net.Be(role); }
        if (lines is { Length: > 0 } && t > lineAt) { if (lineAt > 0) net.Write(line % 3 == 2 ? Talk.World : Talk.Near, lines[line++ % lines.Length]); lineAt = t + 9000 + slot * 1300; }
        if (lively && t > moodAt) { moodAt = t + 12000 + slot * 900; if (role.job == (byte)Job.Police) role.siren = !role.siren; else if (slot % 3 == 0) role.stars = (byte)((role.stars + 1 + slot % 2) % 6); }
    }

    public void Connect(string address, uint mark) => net.Connect(address, token, who, mark);
    /// <summary>Another car on the same spot, as from the drawer in the map.</summary>
    public void Swap(int car, int paint) { who.car = (byte)car; who.paint = (byte)paint; net.SetProfile(who); }
    bool asked;
    public void Tick()
    {
        net.Poll(); if (net.link != Link.On || !net.ClockGood) { asked = false; return; } if (!inside) { if (!asked) { asked = true; net.Roam(true); } return; } double t = net.ServerNow; Lives(t); if (t < nextSend) return; now = run != null ? Running(t) : way(t); now.time = Plains.Stamp(t); if (!now.Walks) now.show = show; float near = 1e9f; foreach (var o in others.Values) if (o.car.Has && t - o.lastAt < 3000) near = Math.Min(near, (o.car.Last.place - now.place).Length()); nextSend = Math.Max(nextSend + Plains.Tell(near, now.Still) * .98, t - 20); net.Rove(now); told++;
    }

    /// <summary>A car that follows a road of the open world, there and back again on roads with an end.</summary>
    public static Func<double, RoverState> Along(OpenMap map, OpenMap.Road road, float start, float speed, float side)
    {
        float length = road.n * 2 - 2; return t =>
        {
            double way = start + speed * t / 1000; bool back = false; float s; if (road.closed) s = (float)(((way % (road.n * 2)) + road.n * 2) % (road.n * 2)); else { double k = way % (2 * length); if (k < 0) k += 2 * length; back = k > length; s = (float)(back ? 2 * length - k : k); }
            Vector3 At(float a) { int i = (int)MathF.Floor(a / 2); float f = a / 2 - i; float x = back ? -side : side; var p = Vector3.Lerp(road.At(i, x), road.At(i + 1, x), f); return p; }
            var p = At(s); var q = At(s + (back ? -.5f : .5f)); var h = Vector3.Normalize(q - p); float y = map.Height(p.X, p.Z, p.Y + 1.2f); map.Ground(p.X, p.Z, p.Y + 1.2f, out _, out var up); var f2 = Vector3.Normalize(h - up * Vector3.Dot(h, up)); var r = Vector3.Cross(up, f2);
            var m = new Matrix4x4(r.X, r.Y, r.Z, 0, up.X, up.Y, up.Z, 0, f2.X, f2.Y, f2.Z, 0, 0, 0, 0, 1); p.Y = y + .02f; return new RoverState { place = p, turned = Quaternion.CreateFromRotationMatrix(m), speed = f2 * speed, gear = 4, throttle = .4f };
        };
    }
    /// <summary>A car that stands somewhere, its doors and lamps as it likes.</summary>
    public static Func<double, RoverState> Stands(OpenMap map, float x, float z, float way) { float y = map?.Height(x, z) ?? 0; return t => new RoverState { place = new Vector3(x, y + .02f, z), turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, way), gear = 1 }; }

    /// <summary>Somebody who has got out of his car and walks in a ring, or with speed 0 stands there and shows something.</summary>
    public static Func<double, RoverState> Walks(OpenMap map, float x, float z, float ring, float speed, int who, Act act) => t =>
    {
        float a = (float)(speed * t / 1000 / Math.Max(.1f, ring) % (Math.PI * 2)), px = x + MathF.Sin(a) * ring, pz = z + MathF.Cos(a) * ring, way = a + MathF.PI / 2; return new RoverState { place = new Vector3(px, map.Height(px, pz), pz), speed = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)) * speed, turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, way), gear = RoverState.OnFoot, show = (ushort)(who & 15 | (int)act << 4) };
    };

    static readonly string[] Lines = { "HELLO SABKO!", "koi race karega?", "nice car bhai", "chalo airport chalte hain", "police aa rahi hai, bhago!", "who wants a lift?", "traffic bahut hai aaj", "see you at the beach", "petrol khatam ho gaya", "good driving!" };
    /// <summary>Gives this one a work, a level and something to say. i: a different one for each.</summary>
    public void Wakes(int i) { Job[] jobs = { Job.Taxi, Job.Police, Job.None, Job.Medic, Job.Bus, Job.None, Job.Truck, Job.Courier }; role = new Role { job = (byte)jobs[i % jobs.Length], level = (byte)(1 + i * 7 % 19), stars = (byte)(jobs[i % jobs.Length] == Job.None ? 1 + i % 4 : 0) }; lively = true; lines = new[] { Lines[i % Lines.Length], Lines[(i * 3 + 1) % Lines.Length], Lines[(i * 7 + 4) % Lines.Length] }; }

    /// <summary>N make-believe phones drive on the roads of the open world of a server. file: open.bytes of the game.</summary>
    public static int Run(int n, string address, string file)
    {
        var map = new OpenMap(System.IO.File.ReadAllBytes(file)); uint mark = Wire.Mark(Program.Circuits()); var dice = new Random(4); var all = Enumerable.Range(0, n).Select(i => { var road = map.roads[i % map.roads.Count]; var o = new Rover("ROVER " + (i + 1), i % Cars.All.Length, Along(map, road, dice.Next(4000), 8 + dice.Next(30), road.half * .45f), null); o.Wakes(i); return o; }).ToArray(); foreach (var r in all) r.Connect(address, mark); bool stop = false; Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; }; double next = 0;
        while (!stop) { foreach (var r in all) r.Tick(); if (Clock.Now > next) { next = Clock.Now + 5000; var r = all[0]; Console.WriteLine($"{all.Count(o => o.inside)} inside, ping {r.net.ping} ms, the first one sees {r.others.Values.Count(o => Clock.Now - 0 > 0 && r.net.ServerNow - o.lastAt < 1500)} near and {r.others.Count} in all"); } Thread.Sleep(4); }
        foreach (var r in all) r.net.Close(); return 0;
    }
}
