using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using ApexDrive.Net;
using ApexDrive.Server;
using Xunit;

namespace ApexDrive.Tests;

static class Setup { [ModuleInitializer] public static void Begin() { NetClient.Pace = 8; Log.Quiet = Environment.GetEnvironmentVariable("LOUD") == null; } }

/// <summary>A real server on a free port with make-believe phones, all on real UDP. The clock runs eight times as fast as life.</summary>
public sealed class World : IDisposable
{
    public static readonly byte[][] Files = Program.Circuits(); public static readonly Circuit[] Circuits = Array.ConvertAll(Files, f => new Circuit(f)); public static readonly Circuit Circuit = Circuits[0]; public static readonly uint Mark = Wire.Mark(Files);
    public Lobby lobby; public readonly Store store; public readonly List<Robot> robots = new(); public readonly List<Rover> rovers = new(); readonly List<BadLine> lines = new(); readonly Thread thread; volatile bool stop; public readonly List<string> troubles = new(); readonly string folder;

    /// <summary>ms that the server has worked since the beginning.</summary>
    public double worked; static readonly Lazy<byte[]> open = new(Program.Land); static readonly Lazy<OpenMap> land = new(() => { var m = new OpenMap(open.Value); m.Stand(); return m; });
    /// <summary>The land of the open world.</summary>
    public static OpenMap Land => land.Value;
    public World(string folder = null, bool town = false)
    {
        this.folder = folder; store = new Store(folder); lobby = new Lobby(Files, store, town ? open.Value : null); Assert.True(lobby.Open(0));
        thread = new Thread(() => { while (!stop) { try { lock (lobby) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); lobby.Tick(); worked += System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds; } } catch (Exception e) { lock (troubles) troubles.Add(e.ToString()); } Thread.Sleep(1); } }) { IsBackground = true }; thread.Start();
    }
    public string Address(BadLine line = null) => "127.0.0.1:" + (line?.Port ?? lobby.Port);
    public BadLine Line(int delay, int shake, double loss) { var l = new BadLine(lobby.Port, delay, shake, loss); lines.Add(l); return l; }

    public Robot Phone(string name, float share = 1, BadLine line = null, byte[] token = null, bool wait = true, int car = 0, int knows = 99)
    {
        var r = new Robot(Circuits, name, robots.Count, share, token, car); robots.Add(r); r.Connect(Address(line), Wire.Mark(Files.Take(knows).ToArray())); if (wait) Until(() => r.net.link == Link.On && r.net.ClockGood, 8, name + " connects"); return r;
    }

    /// <summary>A phone in the open world whose car goes that way.</summary>
    public Rover Roams(string name, Func<double, RoverState> way, int car = 0, BadLine line = null, byte[] token = null) { var r = new Rover(name, car, way, null, token); rovers.Add(r); r.Connect(Address(line), Mark); return r; }

    /// <summary>Lets everything run until something is so. seconds: of real time.</summary>
    public void Until(Func<bool> done, double seconds, string what)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds); while (true) { foreach (var r in robots) r.Tick(); foreach (var r in rovers) r.Tick(); if (done()) break; if (DateTime.UtcNow > end) { lock (troubles) Assert.Fail($"Not in {seconds} s: {what}. " + string.Join("\n", troubles)); } Thread.Sleep(1); }
        lock (troubles) Assert.True(troubles.Count == 0, string.Join("\n", troubles));
    }
    public void Run(double seconds) { var end = DateTime.UtcNow.AddSeconds(seconds); Until(() => DateTime.UtcNow > end, seconds + 5, "time goes by"); }

    public void Dispose() { stop = true; thread.Join(); foreach (var r in robots) r.net.Close(); foreach (var r in rovers) r.net.Close(); lobby.telegram?.Dispose(); lobby.Close(); foreach (var l in lines) l.Dispose(); }
}

/// <summary>A phone network: packets come late, in another order, or never. Times are ms of the race clock, one way.</summary>
public sealed class BadLine : IDisposable
{
    readonly Socket front; readonly IPEndPoint server; readonly Dictionary<EndPoint, Socket> backs = new(); readonly PriorityQueue<(Socket from, EndPoint to, byte[] data), double> late = new(); readonly int delay, shake; readonly double loss; readonly Random dice = new(5); readonly Thread thread; volatile bool stop; public volatile bool cut;
    public int Port { get; }
    public BadLine(int port, int delay, int shake, double loss)
    {
        this.delay = delay; this.shake = shake; this.loss = loss; server = new IPEndPoint(IPAddress.Loopback, port); front = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); front.Bind(new IPEndPoint(IPAddress.Loopback, 0)); front.Blocking = false; Port = ((IPEndPoint)front.LocalEndPoint).Port; thread = new Thread(Work) { IsBackground = true }; thread.Start();
    }
    void Work()
    {
        var b = new byte[2048]; while (!stop)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0); while (front.Available > 0) { int n = front.ReceiveFrom(b, ref from); if (!backs.TryGetValue(from, out var s)) { s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false }; s.Bind(new IPEndPoint(IPAddress.Loopback, 0)); backs[from] = s; } Later(s, server, b, n); }
            foreach (var (phone, s) in backs) while (s.Available > 0) { EndPoint x = new IPEndPoint(IPAddress.Any, 0); int n = s.ReceiveFrom(b, ref x); Later(front, phone, b, n); }
            while (late.TryPeek(out var p, out double at) && at <= Clock.Now) { late.Dequeue(); try { p.from.SendTo(p.data, p.to); } catch (SocketException) { } } Thread.Sleep(0);
        }
    }
    void Later(Socket from, EndPoint to, byte[] b, int n) { if (cut || dice.NextDouble() < loss) return; late.Enqueue((from, to, b.AsSpan(0, n).ToArray()), Clock.Now + delay + dice.NextDouble() * shake); }
    public void Dispose() { stop = true; thread.Join(); front.Dispose(); foreach (var s in backs.Values) s.Dispose(); }
}
