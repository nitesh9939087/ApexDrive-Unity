using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>
/// For the test of the real game on a slow computer (Editor/CI.cs): a server and some make-believe phones whose clock is
/// the time of the game. Unity tells it for each picture, so that a second lasts as long here as there.
/// </summary>
public static class Stage
{
    static double time; static long heard;
    public static int Run(int port, int clockPort, int n)
    {
        using var ear = new UdpClient(new IPEndPoint(IPAddress.Loopback, clockPort)); new Thread(() => { var from = new IPEndPoint(IPAddress.Any, 0); try { while (true) { var b = ear.Receive(ref from); if (b.Length == 8) { Volatile.Write(ref time, Math.Max(Volatile.Read(ref time), BitConverter.ToDouble(b))); Interlocked.Increment(ref heard); } } } catch (Exception) { } }) { IsBackground = true }.Start();
        NetClient.Source = () => Volatile.Read(ref time); var files = Program.Circuits(); var lobby = new Lobby(files, new Store(null)); if (!lobby.Open(port)) { Console.Error.WriteLine("Could not open the port"); return 1; } lobby.telegram = Telegram.Pretend("ApexTestBot"); var c = lobby.circuits; uint mark = Wire.Mark(files);
        string[] names = { "RAVI", "AISHA", "KABIR", "MEERA", "ZOYA", "ARJUN", "DEV", "SARA", "OMAR", "LEELA", "VIK" }; var all = Enumerable.Range(0, n).Select(i => new Robot(c, names[i % names.Length], i + 1, .9f + .07f * i / Math.Max(1, n), null, i % 3 == 1 ? 0 : 1 + i % (Cars.All.Length - 1))).ToArray(); var calm = new double[n]; var word = new double[n]; string seen = ""; double since = 0; byte[] face = System.IO.File.Exists("ci/face.jpg") ? System.IO.File.ReadAllBytes("ci/face.jpg") : null; foreach (var r in all) r.Connect("127.0.0.1:" + port, mark); Console.WriteLine($"Stage on {port}, clock on {clockPort}, {n} robots"); double next = 0;
        while (true)
        {
            lobby.Tick(); lobby.telegram.SayYes("NITESH", 25, face); double now = Clock.Now;
            for (int i = 0; i < n; i++)
            {
                // They go where the person is, and leave a room the person has left. The second one loses its network for a while in each race.
                var r = all[i]; r.silent = i == 1 && r.net.race != null && r.net.RaceNow > 22000 && r.net.RaceNow < 31000; if (i == 1 && !r.silent && r.net.race != null && r.net.RaceNow is > 31000 and < 31400) r.net.Back(); r.Tick(); if (r.net.link != Link.On || now < calm[i]) continue;
                // The person waits alone in a quick race for a while. The third robot gives each race up.
                if (i == 2 && r.net.race != null && r.net.room?.phase == Phase.Racing && r.net.RaceNow > 33000) { r.net.Leave(); calm[i] = now + 20000; continue; }
                if (r.net.room == null) { var room = lobby.Rooms.FirstOrDefault(o => o.phase == Phase.Waiting && o.players.Any(p => all.All(q => q.net.id != p.id))); if (room != null && room.code != seen) { seen = room.code; since = now; } if (room != null && room.players.Count <= n && (!room.open || now - since > 11000)) { r.net.Join(room.code); calm[i] = now + 900 + i * 350; } continue; }
                if (r.net.room.phase != Phase.Waiting) { word[i] = 0; continue; } if (r.net.room.members.All(m => all.Any(q => q.net.id == m.id))) { r.net.Leave(); word[i] = 0; calm[i] = now + 500; continue; } if (r.net.room.members.Find(o => o.id == r.net.id) is { ready: false }) { r.net.Ready(true); calm[i] = now + 1200; } else if (word[i] == 0 && i % 3 == 0) { word[i] = 1; r.net.Say((byte)(i / 3 % Wire.Phrases.Length)); }
            }
            if (now > next) { next = now + 10000; Console.WriteLine($"{now / 1000:0} s, {Interlocked.Read(ref heard)} beats, {lobby.People} people: " + string.Join("  ", lobby.Rooms.Select(o => $"{o.code} {o.phase} {o.players.Count} at {o.RaceNow / 1000:0.0}"))); } Thread.Sleep(1);
        }
    }
}
