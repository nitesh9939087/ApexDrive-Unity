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
    /// <summary>The name in Telegram of who has logged in, and the phones of this driver. Null: only one phone, no login.</summary>
    public string Telegram { get; set; } public List<string> Phones { get; set; }
    /// <summary>The number of the photo from Telegram, 0: none. The photo itself lies in the folder photos, under the key of the account.</summary>
    public uint Photo { get; set; }
    /// <summary>How often the progress of this driver was kept, 0: never. It lies in the folder progress, see Progress.</summary>
    public int Kept { get; set; }
}

/// <summary>Drivers, points and best laps in one file. It is written beside the old one and then takes its place, so that a crash never leaves half a file.</summary>
public sealed class Store
{
    /// <summary>Best laps of a driver: one for each sky, circuit after circuit.</summary>
    public static readonly int Places = Wire.Skies * Tracks.All.Length;
    readonly string file; long next; readonly Dictionary<string, Account> all = new(); readonly Dictionary<string, string> phones = new(), names = new(); bool dirty; Task writing = Task.CompletedTask; readonly List<Account>[] boards = new List<Account>[Places + 1];   // the last one: by points
    public int Count => all.Count;

    public Store(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return; Directory.CreateDirectory(folder); file = Path.Combine(folder, "drivers.json"); if (!File.Exists(file)) return;
        try { foreach (var a in JsonSerializer.Deserialize<List<Account>>(File.ReadAllText(file))) { if (a.Best == null || a.Best.Length != Places) { var b = new int[Places]; if (a.Best != null) Array.Copy(a.Best, b, Math.Min(b.Length, a.Best.Length)); a.Best = b; } all[a.Key] = a; foreach (var p in a.Phones ?? new()) phones[p] = a.Key; } }
        catch (Exception e) { string aside = file + ".broken-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"); File.Copy(file, aside, true); Log.Say("Could not read " + file + " (" + e.Message + "), kept as " + aside); }
    }

    public static string KeyOf(ReadOnlySpan<byte> token) => Convert.ToHexString(SHA256.HashData(token)).Substring(0, 24);
    public Account Get(string key, string name) { key = phones.GetValueOrDefault(key, key); if (!all.TryGetValue(key, out var a)) all[key] = a = new Account { Key = key }; a.Name = name; a.Seen = DateTime.UtcNow; dirty = true; return a; }

    // --- Login --------------------------------------------------------------------------------------------------
    /// <summary>Of the number in Telegram, too, only a fingerprint is kept. The T tells it from the one of a phone.</summary>
    public static string KeyOf(long telegram) => "T" + KeyOf(System.Text.Encoding.ASCII.GetBytes("telegram " + telegram));
    /// <summary>From now on this phone drives for the account of its owner in Telegram, and is called like there. What it had without one goes along: points and races when the account is new, else the better laps.</summary>
    public void In(string phone, string key, string who, string called)
    {
        var had = all.GetValueOrDefault(phones.GetValueOrDefault(phone, phone)); bool loose = had != null && had.Telegram == null, there = all.TryGetValue(key, out var a);
        if (!there) { if (loose) { all.Remove(had.Key); a = had; } else a = new Account(); a.Key = key; all[key] = a; }
        else if (loose) { all.Remove(had.Key); a.Races += had.Races; a.Wins += had.Wins; for (int i = 0; i < Places; i++) if (had.Best[i] > 0 && (a.Best[i] == 0 || had.Best[i] < a.Best[i])) a.Best[i] = had.Best[i]; }
        if (had != null && had != a) had.Phones?.Remove(phone); a.Telegram = a.Name = who; a.Phones ??= new(); a.Phones.Remove(phone); a.Phones.Add(phone); if (a.Phones.Count > 20) { phones.Remove(a.Phones[0]); a.Phones.RemoveAt(0); } phones[phone] = key; if (a.Name != called) names[phone] = a.Name; Array.Clear(boards); dirty = true;
    }
    /// <summary>The phone drives for nobody again. The account stays for the next login, its photo does not: it comes again with it.</summary>
    public void Out(string phone) { names.Remove(phone); if (!phones.Remove(phone, out var key)) return; var a = all[key]; a.Phones.Remove(phone); if (a.Phones.Count == 0) SetPhoto(key, null); dirty = true; }
    /// <summary>What this phone has to call its driver since the login, null when it knows it already.</summary>
    public string NameFor(string phone) => names.GetValueOrDefault(phone);
    public void NameTaken(string phone) => names.Remove(phone);

    // --- Photos -------------------------------------------------------------------------------------------------
    readonly Dictionary<uint, (string key, byte[] jpg)> photos = new(); string Place(string key) => Path.Combine(Path.GetDirectoryName(file), "photos", key + ".jpg");
    /// <summary>Another photo for an account, null: none any more.</summary>
    public void SetPhoto(string key, byte[] jpg)
    {
        if (!all.TryGetValue(key, out var a)) return; if (jpg != null && !Photo.Good(jpg)) jpg = null; uint now = Photo.Number(jpg); if (now == a.Photo && (now == 0 || PhotoOf(now) != null)) return; a.Photo = now; dirty = true; if (jpg != null) photos[now] = (key, jpg); if (file == null) return;
        try { var at = Place(key); if (jpg == null) { if (File.Exists(at)) File.Delete(at); return; } Directory.CreateDirectory(Path.GetDirectoryName(at)); File.WriteAllBytes(at + ".new", jpg); File.Move(at + ".new", at, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Say("Could not keep a photo: " + e.Message); }
    }
    /// <summary>The photo with this number, null when nobody has it any more.</summary>
    public byte[] PhotoOf(uint number)
    {
        if (number == 0) return null; if (photos.TryGetValue(number, out var p) && all.TryGetValue(p.key, out var a) && a.Photo == number) return p.jpg; photos.Remove(number); if (file == null) return null; a = all.Values.FirstOrDefault(o => o.Photo == number); if (a == null) return null;
        try { var b = File.ReadAllBytes(Place(a.Key)); if (Photo.Number(b) != number) return null; if (photos.Count > 2000) photos.Clear(); photos[number] = (a.Key, b); return b; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    // --- Progress -----------------------------------------------------------------------------------------------
    readonly Dictionary<string, byte[]> progress = new(); string Bag(string key) => Path.Combine(Path.GetDirectoryName(file), "progress", key + ".json");
    /// <summary>Tells one account from the other for a phone, and says nothing about it.</summary>
    public static string TagOf(Account a) => KeyOf(System.Text.Encoding.ASCII.GetBytes("tag " + a.Key))[..10];
    /// <summary>The next progress of an account. The one before stays beside it, in case a phone has sent nonsense.</summary>
    public bool SetProgress(Account a, byte[] b)
    {
        if (!Progress.Good(b)) return false; if (file == null) progress[a.Key] = b;
        else try { var at = Bag(a.Key); Directory.CreateDirectory(Path.GetDirectoryName(at)); File.WriteAllBytes(at + ".new", b); if (File.Exists(at)) File.Move(at, at + ".old", true); File.Move(at + ".new", at, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Say("Could not keep the progress of a driver: " + e.Message); return false; }
        a.Kept++; dirty = true; return true;
    }
    public byte[] ProgressOf(Account a)
    {
        if (a.Kept == 0) return null; if (file == null) return progress.GetValueOrDefault(a.Key); foreach (var at in new[] { Bag(a.Key), Bag(a.Key) + ".old" }) try { var b = File.ReadAllBytes(at); if (Progress.Good(b)) return b; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return null;
    }

    public void Changed() { dirty = true; boards[Places] = null; }

    public void Lap(Account a, int track, int sky, int ms) { int at = track * Wire.Skies + sky; if (a.Best[at] > 0 && a.Best[at] <= ms) return; a.Best[at] = ms; dirty = true; boards[at] = null; }
    List<Account> Sorted(int at) => boards[at] ??= at == Places ? all.Values.Where(a => a.Races > 0).OrderByDescending(a => a.Rating).ThenByDescending(a => a.Wins).ToList() : all.Values.Where(a => a.Best[at] > 0).OrderBy(a => a.Best[at]).ToList();
    /// <summary>The ten quickest on a circuit under a sky, or the ten with the most points, and the one who asks. which: see Wire.Board.</summary>
    public List<BoardRow> Board(int which, Account me)
    {
        int sky = which & 15, track = which >> 4, place = sky >= Wire.Skies ? Places : track * Wire.Skies + sky; var rows = new List<BoardRow>(); if (sky < Wire.Skies && track >= Tracks.All.Length) return rows; var s = Sorted(place); BoardRow Row(int i) => new BoardRow { name = s[i].Name, ms = place == Places ? s[i].Wins : s[i].Best[place], rating = (ushort)s[i].Rating, mine = s[i] == me, place = (ushort)Math.Min(65535, i + 1), photo = s[i].Photo };
        for (int i = 0; i < s.Count && i < 10; i++) rows.Add(Row(i)); int mine = s.IndexOf(me); if (mine >= 10) rows.Add(Row(mine)); return rows;
    }

    /// <summary>Writes in the background, at most one file at a time and not more often than each five seconds. Who has never driven to the end is not worth a line.</summary>
    public void Keep(bool wait = false)
    {
        if (file == null || !wait && (!dirty || Environment.TickCount64 < next)) return; if (!writing.IsCompleted) { if (!wait) return; writing.Wait(); } if (!dirty) return; dirty = false; next = Environment.TickCount64 + 5000; var json = JsonSerializer.SerializeToUtf8Bytes(all.Values.Where(a => a.Races > 0 || a.Telegram != null || a.Best.Any(b => b > 0)).ToList()); writing = Task.Run(() => { try { File.WriteAllBytes(file + ".new", json); File.Move(file + ".new", file, true); } catch (Exception e) { dirty = true; Log.Say("Could not write " + file + ": " + e.Message); } }); if (wait) writing.Wait();
    }
}

public static class Log { public static bool Quiet; public static void Say(string t) { if (!Quiet) Console.WriteLine(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "  " + t); } }
