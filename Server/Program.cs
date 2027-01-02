using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using ApexDrive.Net;

namespace ApexDrive.Server;

public static class Program
{
    const string Help = @"Apex Drive race server

  apex-server [--port 7777] [--data FOLDER]     runs the server
  apex-server telegram [--data FOLDER]          gives the server a Telegram bot that players log in with
  apex-server ping ADDRESS[:PORT]               asks a server whether it answers
  apex-server robots N ADDRESS[:PORT] [CODE]    lets N make-believe phones race there (in the room CODE, or QUICK RACE)
  apex-server rovers N ADDRESS[:PORT] FILE      lets N make-believe phones drive in the open world there (FILE: open.bytes of the game)";

    /// <summary>The numbers of all circuits, in the order of Tracks.cs.</summary>
    public static byte[][] Circuits() => Array.ConvertAll(Tracks.All, t => { using var s = typeof(Program).Assembly.GetManifestResourceStream(t.file); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); });
    /// <summary>The map of the open world (open.bytes), null when this program was built without it.</summary>
    public static byte[] Land() { using var s = typeof(Program).Assembly.GetManifestResourceStream("open.bytes"); if (s == null) return null; using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    static string Option(string[] a, string name, string other) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : other; }

    public static int Main(string[] a)
    {
        if (a.Length > 0 && a[0] is "-h" or "--help" or "help") { Console.WriteLine(Help); return 0; }
        if (a.Length > 0 && a[0] == "telegram") return Telegram.SetUp(Option(a, "--data", Environment.GetEnvironmentVariable("APEX_DATA") ?? "/var/lib/apex-server"));
        if (a.Length > 1 && a[0] == "ping") return Robot.Ping(a[1]);
        if (a.Length > 3 && a[0] == "stage") return Stage.Run(int.Parse(a[1]), int.Parse(a[2]), int.Parse(a[3]));
        if (a.Length > 2 && a[0] == "robots") return Robot.Run(int.Parse(a[1]), a[2], a.Length > 3 ? a[3] : null);
        if (a.Length > 3 && a[0] == "rovers") return Rover.Run(int.Parse(a[1]), a[2], a[3]);
        if (!int.TryParse(Option(a, "--port", Environment.GetEnvironmentVariable("APEX_PORT") ?? Wire.Port.ToString()), out int port)) { Console.Error.WriteLine("The port has to be a number."); return 2; } var data = Option(a, "--data", Environment.GetEnvironmentVariable("APEX_DATA") ?? "data");
        var lobby = new Lobby(Circuits(), new Store(data), Land()); if (!lobby.Open(port)) { Console.Error.WriteLine($"Could not open UDP port {port}. Is another server running?"); return 1; }
        lobby.telegram = Telegram.Find(data); if (lobby.telegram == null) Log.Say("No login with Telegram: nobody has given this server a bot (apex-server telegram)");
        using var stop = new ManualResetEventSlim(); using var gone = new ManualResetEventSlim(); using var t = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; stop.Set(); }); using var i = PosixSignalRegistration.Create(PosixSignal.SIGINT, c => { c.Cancel = true; stop.Set(); });
        Log.Say($"Apex Drive server {Able.Word}, protocol {Wire.Version}, UDP port {port}, data in {Path.GetFullPath(data)}");
        while (!stop.Wait(lobby.Rest)) { try { lobby.Tick(); } catch (Exception e) { Log.Say("Trouble: " + e); Thread.Sleep(50); } }
        Log.Say($"Closing. Sent {lobby.Traffic.BytesSent / 1024} KB in {lobby.Traffic.PacketsSent} packets, heard {lobby.Traffic.BytesReceived / 1024} KB in {lobby.Traffic.PacketsReceived}"); lobby.telegram?.Dispose(); lobby.Close(); return 0;
    }
}
