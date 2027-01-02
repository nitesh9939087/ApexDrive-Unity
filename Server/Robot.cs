using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>A make-believe phone: the network code of the game with a computer at the wheel. For tests, and to see how much a server can carry.</summary>
public sealed class Robot
{
    public readonly NetClient net = new(); readonly Circuit[] circuits; Circuit circuit; readonly byte[] token; readonly Profile who; Driver car; double simulated, nextSend; readonly Dictionary<byte, Follower> others = new(); readonly List<CarSim> looks = new(); readonly float share; readonly int seed;
    public double crossed; double progress; public Action<Robot> Drove; public bool silent; public Driver Car => car; public double Progress => progress;

    public Robot(Circuit[] circuits, string name, int seed, float share = 1, byte[] token = null, int model = 0)
    {
        this.circuits = circuits; circuit = circuits[0]; this.seed = seed; this.share = share; this.token = token ?? RandomNumberGenerator.GetBytes(16); who = new Profile { name = name, car = (byte)model, paint = (byte)(seed % 5) };
        net.RaceStarts += r => { var track = Tracks.Of(r.rules.track); circuit = circuits[r.rules.track]; car = new Driver(circuit, who.car, 100 + seed, 1, share, 0, .5f); Wire.GridPlace(track, r.mine, out float s, out float x); car.body.Place(s, x, 0); simulated = Math.Min(0, net.RaceNow); nextSend = -5000; others.Clear(); crossed = 0; progress = circuit.Ahead(track.line, s); if (net.RaceNow > 500) net.Back(); };
        net.CarMoved += c => { if (net.race == null || c.car == net.race.mine) return; if (c.marks.HasFlag(CarMarks.Gone)) { others.Remove(c.car); return; } if (!others.TryGetValue(c.car, out var f)) others[c.car] = f = new Follower(circuit); f.Take(c.state, net.RaceNow); };
        net.Resumed += (s, laps) => { car.body.Place(s.s, s.x, Math.Max(0, s.along)); progress = laps * (double)circuit.Length + circuit.Wrap(s.s - Tracks.Of(net.race.rules.track).line); simulated = net.RaceNow; };
    }
    public void Connect(string address, uint mark) => net.Connect(address, token, who, mark);
    public Follower Other(byte car) => others.TryGetValue(car, out var f) ? f : null;

    public void Tick()
    {
        net.Poll(); if (net.race == null || car == null || net.room == null || net.room.phase == Phase.Waiting) return; double t = net.RaceNow; if (silent) { simulated = t; return; } if (t - simulated > 300) simulated = t - 300;
        if (t - simulated >= 10)
        {
            looks.Clear(); looks.Add(car.sim); foreach (var f in others.Values) { var a = f.At(t); looks.Add(new CarSim(car.sim.spec, circuit) { s = a.s, x = a.x, forward = a.along }); }
            while (t - simulated >= 10) { simulated += 10; float s = car.sim.s; car.Step(looks, .01f, simulated > 0); double was = progress; progress += circuit.Ahead(s, car.sim.s); double goal = net.race.rules.laps * (double)circuit.Length; if (was < goal && progress >= goal) crossed = simulated - 10 + 10 * (goal - was) / (progress - was); }
        }
        if (t >= nextSend) { int often = t < 5000 ? 1 : 3; foreach (var f in others.Values) often = Math.Min(often, Wire.Every(circuit.Ahead(car.sim.s, f.At(t).s))); nextSend = Math.Max(nextSend + often * 1000.0 / Wire.Beat, t); net.Send(CarState.Of(car.sim, car.body.Position, car.body.Velocity, (int)Math.Round(simulated))); } Drove?.Invoke(this);
    }

    public static int Ping(string address)
    {
        var files = Program.Circuits(); var r = new Robot(new[] { new Circuit(files[0]) }, "PING", 1); r.Connect(address, Wire.Mark(files)); var end = DateTime.UtcNow.AddSeconds(14); while (DateTime.UtcNow < end) { r.net.Poll(); if (r.net.refused != Refusal.None) { Console.WriteLine("The server answers, but refuses: " + r.net.refused); return 1; } if (r.net.link == Link.On && r.net.ClockGood) { Thread.Sleep(300); for (int i = 0; i < 40; i++) { r.net.Poll(); Thread.Sleep(20); } Console.WriteLine($"The server answers in {r.net.ping} ms. {Math.Max(0, r.net.crowd - 1)} people are there.\n" + (r.net.able == 0 ? "Its version is from before 3.0: races work, but the open world has no traffic, talk or police. The command that put it there brings the newest one." : $"Version {r.net.word}{(r.net.able < Able.Level ? ", older than this program" : "")}{(r.net.HasTown ? "" : ", without a town")}")); r.net.Close(); return 0; } if (r.net.link == Link.Off) break; Thread.Sleep(10); }
        Console.WriteLine("No answer. " + r.net.trouble + "\nIs the server running, and is its UDP port open in both firewalls (the machine's own and the one of the cloud)?"); return 1;
    }

    public static int Run(int n, string address, string code)
    {
        var files = Program.Circuits(); var c = Array.ConvertAll(files, f => new Circuit(f)); uint mark = Wire.Mark(files); var all = Enumerable.Range(0, n).Select(i => new Robot(c, "ROBOT " + (i + 1), i, .97f + .06f * i / Math.Max(1, n), null, i % Cars.All.Length)).ToArray(); var asked = new bool[n]; double next = 0; bool stop = false; Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
        for (int i = 0; i < n; i++) all[i].Connect(address, mark);
        while (!stop)
        {
            for (int i = 0; i < n; i++) { var r = all[i]; r.Tick(); if (r.net.link == Link.On && r.net.room == null && !asked[i]) { asked[i] = true; if (code != null) r.net.Join(code); else r.net.Quick(); } if (r.net.link == Link.Off) { Console.WriteLine($"Robot {i + 1} is out: {r.net.refused} {r.net.trouble}"); return 1; } if (r.net.room is { phase: Phase.Waiting } m) { asked[i] = false; if (m.members.Find(o => o.id == r.net.id) is { ready: false } && r.net.ClockGood) { r.net.Ready(true); } } }
            if (Clock.Now > next) { next = Clock.Now + 5000; var r = all[0]; Console.WriteLine($"{all.Count(o => o.net.link == Link.On)} on, room {r.net.room?.code} {r.net.room?.phase}, race {r.net.RaceNow / 1000:0.0} s, ping {r.net.ping} ms, " + string.Join(" ", all.Take(8).Select(o => o.Progress.ToString("0")))); } Thread.Sleep(4);
        }
        foreach (var r in all) r.net.Close(); return 0;
    }
}
