using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>What the server remembers of a driver. The secret of the phone itself is never kept, only its fingerprint.</summary>
public sealed class Account
{
    public string Key { get; set; } public string Name { get; set; } = "RACER"; public int Rating { get; set; } = Rank.Start; public int Races { get; set; } public int Wins { get; set; } public int[] Best { get; set; } = new int[Store.Places]; public DateTime Seen { get; set; }
}

/// <summary>Drivers, points and best laps in one file. It is written beside the old one and then takes its place, so that a crash never leaves half a file.</summary>
public sealed class Store
{
    /// <summary>Best laps of a driver: one for each sky, circuit after circuit.</summary>
    public static readonly int Places = Wire.Skies * Tracks.All.Length;
    readonly string file; long next; readonly Dictionary<string, Account> all = new(); bool dirty; Task writing = Task.CompletedTask; readonly List<Account>[] boards = new List<Account>[Places + 1];   // the last one: by points
    public int Count => all.Count;

    public Store(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return; Directory.CreateDirectory(folder); file = Path.Combine(folder, "drivers.json"); if (!File.Exists(file)) return;
        try { foreach (var a in JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(file))) { if (a.Best == null || a.Best.Length != Places) { var b = new int[Places]; if (a.Best != null) Array.Copy(a.Best, b, Math.Min(b.Length, a.Best.Length)); a.Best = b; } all[a.Key] = a; } }
        catch (Exception e) { string aside = file + ".broken-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"); File.Copy(file, aside, true); Log.Say("Could not read " + file + " (" + e.Message + "), kept as " + aside); }
    }

    public static string KeyOf(ReadOnlySpan<byte> token) => Convert.ToHexString(SHA256.HashData(token)).Substring(0, 24);
    public Account Get(string key, string name) { if (!all.TryGetValue(key, out var a)) all[key] = a = new Account { Key = key }; a.Name = name; a.Seen = DateTime.UtcNow; dirty = true; return a; }
    public void Changed() { dirty = true; boards[Places] = null; }

    public void Lap(Account a, int track, int sky, int ms) { int at = track * Wire.Skies + sky; if (a.Best[at] > 0 && a.Best[at] <= ms) return; a.Best[at] = ms; dirty = true; boards[at] = null; }
    List<Account> Sorted(int at) => boards[at] ??= at == Places ? all.Values.Where(a => a.Races > 0).OrderByDescending(a => a.Rating).ThenByDescending(a => a.Wins).ToList() : all.Values.Where(a => a.Best[at] > 0).OrderBy(a => a.Best[at]).ToList();
    /// <summary>The ten quickest on a circuit under a sky, or the ten with the most points, and the one who asks. which: see Wire.Board.</summary>
    public List<BoardRow> Board(int which, Account me)
    {
        int sky = which & 15, track = which >> 4, place = sky >= Wire.Skies ? Places : track * Wire.Skies + sky; var rows = new List<BoardRow>(); if (sky < Wire.Skies && track >= Tracks.All.Length) return rows; var s = Sorted(place); BoardRow Row(int i) => new BoardRow { name = s[i].Name, ms = place == Places ? s[i].Wins : s[i].Best[place], rating = (ushort)s[i].Rating, mine = s[i] == me, place = (ushort)Math.Min(65535, i + 1) };
        for (int i = 0; i < s.Count && i < 10; i++) rows.Add(Row(i)); int mine = s.IndexOf(me); if (mine >= 10) rows.Add(Row(mine)); return rows;
    }

    /// <summary>Writes in the background, at most one file at a time and not more often than each five seconds. Who has never driven to the end is not worth a line.</summary>
    public void Keep(bool wait = false)
    {
        if (file == null || !wait && (!dirty || Environment.TickCount64 < next)) return; if (!writing.IsCompleted) { if (!wait) return; writing.Wait(); } if (!dirty) return; dirty = false; next = Environment.TickCount64 + 5000; var json = JsonSerializer.SerializeToUtf8Bytes(all.Values.Where(a => a.Races > 0 || a.Best.Any(b => b > 0)).ToList()); writing = Task.Run(() => { try { File.WriteAllBytes(file + ".new", json); File.Move(file + ".new", file, true); } catch (Exception e) { dirty = true; Log.Say("Could not write " + file + ": " + e.Message); } }); if (wait) writing.Wait();
    }
}

public static class Log { public static bool Quiet; public static void Say(string t) { if (!Quiet) Console.WriteLine(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "  " + t); } }
