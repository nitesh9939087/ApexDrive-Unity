using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>
/// The login with Telegram. The game opens the bot with a code that is good once and for five minutes; the bot asks its
/// owner whether it was them; then the phone drives for that person. The server asks Telegram for news by itself (getUpdates),
/// so no door has to be opened for it. The token of the bot stands in a file that only the server can read.
/// </summary>
public sealed class Telegram : IDisposable
{
    public sealed class Asked { public string code, phone, called; public byte number; public DateTime until; public long by; }
    /// <summary>What the owner of a phone has said. account: the key for Store.In. who: the name in Telegram.</summary>
    public record struct Answer(string phone, bool yes, string account, string who, string called);

    public const string File = "telegram.txt"; const int Minutes = 5, MostOpen = 5000;
    readonly HttpClient http; readonly string root, files; readonly CancellationTokenSource end = new(); readonly ConcurrentDictionary<string, Asked> open = new(); readonly ConcurrentQueue<Answer> answers = new(); readonly ConcurrentQueue<(string account, byte[] jpg)> photos = new(); long offset; string trouble = ""; readonly Task work;
    /// <summary>The name of the bot, empty until Telegram has told it.</summary>
    public string Bot { get; private set; } = "";
    /// <summary>For the test of the game (Stage): a bot that says yes to everybody after some seconds, without Telegram.</summary>
    public static Telegram Pretend(string bot) => new("", null, false) { Bot = bot };
    public void SayYes(string who, double after, byte[] photo = null) { foreach (var o in open.Values) if (o.until < DateTime.UtcNow.AddMinutes(Minutes).AddSeconds(-after) && open.TryRemove(o.code, out _)) { answers.Enqueue(new Answer(o.phone, true, Store.KeyOf(1), who, o.called)); if (photo != null) photos.Enqueue((Store.KeyOf(1), photo)); } }

    public Telegram(string token, string site = null, bool run = true)
    {
        root = (site ?? "https://api.telegram.org") + "/bot" + token + "/"; files = (site ?? "https://api.telegram.org") + "/file/bot" + token + "/"; http = new HttpClient { Timeout = TimeSpan.FromSeconds(75) }; work = run ? Task.Run(Work) : Task.CompletedTask;
    }
    /// <summary>The bot of this server: null when nobody has given it one.</summary>
    public static Telegram Find(string folder)
    {
        var file = Path.Combine(folder, File); string token = Environment.GetEnvironmentVariable("APEX_TELEGRAM_TOKEN"); if (string.IsNullOrWhiteSpace(token) && System.IO.File.Exists(file)) token = System.IO.File.ReadAllText(file); return string.IsNullOrWhiteSpace(token) ? null : new Telegram(token.Trim(), Environment.GetEnvironmentVariable("APEX_TELEGRAM_API"));
    }
    public void Dispose() { end.Cancel(); try { work.Wait(3000); } catch (AggregateException) { } http.Dispose(); }

    // --- For the lobby ----------------------------------------------------------------------------------------
    /// <summary>A phone wants to log in. An older code of it is no longer good.</summary>
    public Asked Ask(string phone, string called)
    {
        foreach (var o in open.Values) if (o.phone == phone || o.until < DateTime.UtcNow || open.Count > MostOpen) open.TryRemove(o.code, out _);
        var a = new Asked { code = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_'), phone = phone, called = called, number = (byte)RandomNumberGenerator.GetInt32(10, 100), until = DateTime.UtcNow.AddMinutes(Minutes) }; open[a.code] = a; return a;
    }
    public bool Said(out Answer a) => answers.TryDequeue(out a);
    /// <summary>The photo of somebody who has just logged in, null when there is none to be seen.</summary>
    public bool Seen(out (string account, byte[] jpg) p) => photos.TryDequeue(out p);

    // --- The talk with Telegram -------------------------------------------------------------------------------
    async Task<JsonElement> Call(string what, object with = null)
    {
        using var r = await http.PostAsJsonAsync(root + what, with ?? new { }, end.Token); using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync(end.Token));
        if (!d.RootElement.TryGetProperty("ok", out var ok) || !ok.GetBoolean()) throw new Refused((int)r.StatusCode, d.RootElement.TryGetProperty("description", out var t) ? t.GetString() : ""); return d.RootElement.GetProperty("result").Clone();
    }
    sealed class Refused(int code, string text) : Exception(text) { public readonly int code = code; }

    async Task Work()
    {
        int failed = 0;   // in a row: a hiccup of the network costs a second, a long hole is asked about less and less often
        while (!end.IsCancellationRequested)
        {
            int wait;
            try
            {
                if (Bot == "") { var me = await Call("getMe"); Bot = me.GetProperty("username").GetString(); Log.Say($"Telegram: players log in with @{Bot}"); }
                var news = await Call("getUpdates", new { offset, timeout = 50, allowed_updates = new[] { "message", "callback_query" } }); if (trouble != "") Log.Say("Telegram: it works again"); trouble = ""; failed = 0;
                foreach (var u in news.EnumerateArray()) { offset = Math.Max(offset, u.GetProperty("update_id").GetInt64() + 1); try { await Hear(u); } catch (Exception e) when (e is Refused or HttpRequestException or KeyNotFoundException or InvalidOperationException) { Log.Say("Telegram: an answer did not get through (" + e.GetType().Name + ")"); } } continue;
            }
            catch (OperationCanceledException) when (end.IsCancellationRequested) { return; }
            // The address of a call holds the token: it never goes into the log.
            catch (Refused e) { Trouble(e.code switch { 401 or 404 => "the token of the bot is not right, give it a new one with: sudo /opt/apex-server/apex-server telegram", 409 => "another program uses this bot. It can only work for one", _ => "refused, " + e.code }); wait = e.code == 409 ? 5 : 30; }
            catch (Exception e) { Trouble("no answer (" + ((e as HttpRequestException)?.HttpRequestError.ToString() ?? e.GetType().Name) + (e.InnerException is { } why ? ", " + why.GetType().Name : "") + ")"); wait = Math.Min(30, 1 << Math.Min(5, failed++)); }
            try { await Task.Delay(TimeSpan.FromSeconds(wait), end.Token); } catch (OperationCanceledException) { return; }
        }
    }
    void Trouble(string t) { if (t != trouble) Log.Say("Telegram: " + t); trouble = t; }

    static string Name(JsonElement from)
    {
        // First and last name when both fit, else the first that can be written with the letters that every phone has.
        string Of(string k) { var n = from.TryGetProperty(k, out var t) ? Wire.CleanName(t.GetString()) : "RACER"; return n == "RACER" ? null : n; }
        string first = Of("first_name"), last = Of("last_name"); if (first != null && last != null && first.Length + last.Length < Wire.NameMost) return first + " " + last; return first ?? last ?? Of("username") ?? "DRIVER";
    }

    /// <summary>The newest photo that this person shows to a bot, as small as Telegram has it. A photo that cannot be fetched leaves the old one where it is.</summary>
    async Task Look(long id, string account)
    {
        try
        {
            var all = (await Call("getUserProfilePhotos", new { user_id = id, limit = 1 })).GetProperty("photos"); if (all.GetArrayLength() == 0) { photos.Enqueue((account, null)); return; }
            var size = all[0].EnumerateArray().OrderBy(s => s.GetProperty("width").GetInt32()).ToList(); var take = size.Find(s => s.GetProperty("width").GetInt32() >= 100); if (take.ValueKind != JsonValueKind.Object) take = size[^1];
            var path = (await Call("getFile", new { file_id = take.GetProperty("file_id").GetString() })).GetProperty("file_path").GetString(); using var time = CancellationTokenSource.CreateLinkedTokenSource(end.Token); time.CancelAfter(15000);
            using var r = await http.GetAsync(files + path, HttpCompletionOption.ResponseHeadersRead, time.Token); if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > Photo.MostBytes) return; using var from = await r.Content.ReadAsStreamAsync(time.Token); var b = new byte[Photo.MostBytes + 1]; int n = await from.ReadAtLeastAsync(b, b.Length, false, time.Token); var jpg = b[..n]; if (Photo.Good(jpg)) photos.Enqueue((account, jpg));
        }
        // The address of a photo holds the token as well: only the kind of the trouble goes into the log.
        catch (Exception e) when (!end.IsCancellationRequested) { Log.Say("Telegram: a photo could not be fetched (" + e.GetType().Name + ")"); }
    }

    // Somebody who writes all the time gets no more answers for the rest of the minute, so that the others get theirs.
    const int MostWords = 15; readonly Dictionary<long, int> words = new(); DateTime wordsFrom;
    bool Enough(long who) { if (DateTime.UtcNow > wordsFrom.AddMinutes(1)) { wordsFrom = DateTime.UtcNow; words.Clear(); } return (words[who] = words.GetValueOrDefault(who) + 1) > MostWords; }

    async Task Hear(JsonElement u)
    {
        if (u.TryGetProperty("message", out var m))
        {
            // Only alone with somebody, and nothing from the time when nobody listened.
            if (m.GetProperty("chat").GetProperty("type").GetString() != "private" || !m.TryGetProperty("from", out var from) || !m.TryGetProperty("text", out var said) || DateTimeOffset.FromUnixTimeSeconds(m.GetProperty("date").GetInt64()) < DateTimeOffset.UtcNow.AddMinutes(-Minutes)) return;
            long chat = m.GetProperty("chat").GetProperty("id").GetInt64(); var parts = said.GetString().Split(' ', StringSplitOptions.RemoveEmptyEntries); if (parts.Length == 0 || parts[0] != "/start" || Enough(from.GetProperty("id").GetInt64())) return;
            if (parts.Length < 2) { await Call("sendMessage", new { chat_id = chat, text = "Hello! I log you in to the game Apex Drive.\n\nIn the game open ONLINE and press TELEGRAM LOGIN." }); return; }
            if (!open.TryGetValue(parts[1], out var a) || a.until < DateTime.UtcNow || a.by != 0 && a.by != from.GetProperty("id").GetInt64()) { await Call("sendMessage", new { chat_id = chat, text = Late }); return; }
            // Somebody may have sent this link to somebody else: so the number is asked for, and nothing happens by /start alone.
            a.by = from.GetProperty("id").GetInt64(); await Call("sendMessage", new { chat_id = chat, text = $"Log in to Apex Drive?\n\nDriver in the game: {a.called}\nNumber in the game: {a.number}\n\nPress YES only if you have just pressed TELEGRAM LOGIN yourself and the game shows the same number. Other players then see your Telegram name and photo.", reply_markup = new { inline_keyboard = new[] { new[] { new { text = "YES, LOG IN", callback_data = "y" + a.code }, new { text = "NO", callback_data = "n" + a.code } } } } }); return;
        }
        if (!u.TryGetProperty("callback_query", out var q)) return; bool fine = false; string data = q.TryGetProperty("data", out var t) ? t.GetString() : "", text = Late; var who = q.GetProperty("from"); long id = who.GetProperty("id").GetInt64(); if (Enough(id)) return;
        if (data.Length > 1 && open.TryGetValue(data[1..], out var b) && b.by == id && open.TryRemove(b.code, out _) && b.until > DateTime.UtcNow)
        {
            bool yes = fine = data[0] == 'y'; var name = Name(who); answers.Enqueue(new Answer(b.phone, yes, Store.KeyOf(id), name, b.called)); text = yes ? $"Done, {name}! You are logged in.\n\nYour coins, cars and records are kept in this account from now on. Go back to the game." : "All right, nobody was logged in.";
        }
        await Call("answerCallbackQuery", new { callback_query_id = q.GetProperty("id").GetString() });
        if (q.TryGetProperty("message", out var old)) await Call("editMessageText", new { chat_id = old.GetProperty("chat").GetProperty("id").GetInt64(), message_id = old.GetProperty("message_id").GetInt64(), text });
        if (fine) await Look(id, Store.KeyOf(id));
    }
    const string Late = "This login is too old. In the game press TELEGRAM LOGIN once more.";

    // --- Setting up -------------------------------------------------------------------------------------------
    /// <summary>"apex-server telegram": asks for the token on the machine itself, tries it, and puts it where only the server reads it.</summary>
    public static int SetUp(string folder, TextReader from = null)
    {
        Console.WriteLine("Paste the token of your bot here (from @BotFather) and press Enter. It is not shown. Give it to nobody else."); Console.Write("> "); var typed = new StringBuilder();
        if (from != null || Console.IsInputRedirected) typed.Append((from ?? Console.In).ReadLine()); else while (true) { var k = Console.ReadKey(true); if (k.Key == ConsoleKey.Enter) break; if (k.Key == ConsoleKey.Backspace) { if (typed.Length > 0) typed.Length--; } else if (!char.IsControl(k.KeyChar)) typed.Append(k.KeyChar); }
        Console.WriteLine(); var token = typed.ToString().Trim(); if (token.Length < 20 || !token.Contains(':') || token.Any(c => char.IsWhiteSpace(c) || c == '/')) { Console.WriteLine("This is not a token. It looks like 1234567890:letters and numbers."); return 1; }
        var bot = new Telegram(token, Environment.GetEnvironmentVariable("APEX_TELEGRAM_API"), false); string name;
        try
        {
            name = bot.Call("getMe").GetAwaiter().GetResult().GetProperty("username").GetString(); var hook = bot.Call("getWebhookInfo").GetAwaiter().GetResult(); if (hook.TryGetProperty("url", out var url) && url.GetString() != "") { Console.WriteLine($"@{name} already works for another program (it has a webhook), so the game cannot use it. Take another bot, or remove the webhook first."); return 1; }
        }
        catch (Refused e) { Console.WriteLine(e.code is 401 or 404 ? "Telegram does not know this token. Copy it once more from @BotFather." : "Telegram refused: " + e.code); return 1; }
        catch (Exception e) { Console.WriteLine("Telegram does not answer (" + e.GetType().Name + "). Try again in a moment."); return 1; }
        finally { bot.Dispose(); }
        Directory.CreateDirectory(folder); var file = Path.Combine(folder, File); System.IO.File.Delete(file); using (var s = new FileStream(file, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite })) s.Write(Encoding.ASCII.GetBytes(token + "\n"));
        bool Do(string what, params string[] with) { try { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(what, with) { RedirectStandardError = true }); p.WaitForExit(); return p.ExitCode == 0; } catch (System.ComponentModel.Win32Exception) { return false; } }
        if (Environment.IsPrivilegedProcess && Do("id", "apex")) { Do("chown", "apex:", file); if (Do("systemctl", "restart", "apex-server")) { Console.WriteLine($"Done. Players log in with @{name} from now on."); return 0; } }
        Console.WriteLine($"@{name} is written down. Start the server again, then players log in with it."); return 0;
    }
}
