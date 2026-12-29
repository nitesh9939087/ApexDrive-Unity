using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using ApexDrive.Net;
using ApexDrive.Server;
using Xunit;

namespace ApexDrive.Tests;

/// <summary>Plays Telegram for a bot called "ApexTestBot": hands it what people write and press, and notes what it answers.</summary>
sealed class FakeTelegram : IDisposable
{
    public const string Token = "123456:FAKE-token_for_the_tests"; readonly HttpListener web = new(); readonly BlockingCollection<string> news = new(); public readonly ConcurrentQueue<(string what, JsonElement with)> said = new(); int id = 100; public volatile bool taken; public string hook = "";
    /// <summary>The photos of people, smallest first. Nobody else has one. broken: they are listed, but cannot be fetched.</summary>
    public readonly ConcurrentDictionary<long, byte[][]> photos = new(); public volatile bool broken;
    public string Site { get; }
    public FakeTelegram()
    {
        var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); Site = "http://127.0.0.1:" + port; web.Prefixes.Add(Site + "/"); web.Start(); new Thread(Work) { IsBackground = true }.Start();
    }
    void Work() { while (true) { HttpListenerContext c; try { c = web.GetContext(); } catch (Exception) { return; } ThreadPool.QueueUserWorkItem(_ => { try { Answer(c); } catch (Exception) { } }); } }
    void Answer(HttpListenerContext c)
    {
        var path = c.Request.Url!.AbsolutePath; string text = new StreamReader(c.Request.InputStream).ReadToEnd(), what = path[(path.LastIndexOf('/') + 1)..], back; int code = 200;
        if (!path.StartsWith("/bot" + Token + "/")) { code = 401; back = "{\"ok\":false,\"error_code\":401,\"description\":\"Unauthorized\"}"; }
        else if (what == "getMe") back = "{\"ok\":true,\"result\":{\"id\":1,\"is_bot\":true,\"first_name\":\"Apex\",\"username\":\"ApexTestBot\"}}";
        else if (what == "getWebhookInfo") back = "{\"ok\":true,\"result\":{\"url\":\"" + hook + "\"}}";
        else if (what == "getUpdates" && taken) { code = 409; back = "{\"ok\":false,\"error_code\":409,\"description\":\"Conflict\"}"; }
        else if (what == "getUpdates") back = "{\"ok\":true,\"result\":[" + Waiting() + "]}";
        else if (what == "getUserProfilePhotos") { var e = JsonDocument.Parse(text).RootElement; long of = e.GetProperty("user_id").GetInt64(); var has = photos.GetValueOrDefault(of); back = "{\"ok\":true,\"result\":{\"total_count\":" + (has == null ? 0 : 1) + ",\"photos\":[" + (has == null ? "" : "[" + string.Join(",", has.Select((_, i) => $"{{\"file_id\":\"{of}_{i}\",\"width\":{160 << i},\"height\":{160 << i}}}").Reverse()) + "]") + "]}}"; }
        else if (what == "getFile") back = "{\"ok\":true,\"result\":{\"file_path\":\"photos/" + JsonDocument.Parse(text).RootElement.GetProperty("file_id").GetString() + "\"}}";
        else { said.Enqueue((what, JsonDocument.Parse(text).RootElement.Clone())); back = "{\"ok\":true,\"result\":true}"; }
        if (path.StartsWith("/file/bot" + Token + "/photos/") && !broken) { var p = what.Split('_'); var jpg = photos[long.Parse(p[0])][int.Parse(p[1])]; c.Response.StatusCode = 200; c.Response.ContentLength64 = jpg.Length; c.Response.OutputStream.Write(jpg); c.Response.Close(); return; }
        c.Response.StatusCode = code; c.Response.ContentType = "application/json"; var b = Encoding.UTF8.GetBytes(back); c.Response.OutputStream.Write(b); c.Response.Close();
    }
    /// <summary>All that has come meanwhile, as the real one hands it out.</summary>
    string Waiting() { var all = new List<string>(); if (news.TryTake(out var n, 300)) do all.Add(n); while (all.Count < 100 && news.TryTake(out n)); return string.Join(",", all); }
    /// <summary>name: first name, or "first|last|username".</summary>
    static object From(long who, string name) { var n = (name + "||").Split('|'); return new { id = who, is_bot = false, first_name = n[0], last_name = n[1], username = n[2] }; }
    public void Write(long who, string name, string text, int late = 0, string where = "private") => news.Add(JsonSerializer.Serialize(new { update_id = Interlocked.Increment(ref id), message = new { message_id = 5, date = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - late, chat = new { id = who, type = where }, from = From(who, name), text } }));
    public void Press(long who, string name, string data) => news.Add(JsonSerializer.Serialize(new { update_id = Interlocked.Increment(ref id), callback_query = new { id = "77", from = From(who, name), data, message = new { message_id = 6, date = 1, chat = new { id = who, type = "private" } } } }));
    public void Dispose() => web.Close();
}

public class TelegramTests
{
    /// <summary>What the bot has written or changed last, once it has.</summary>
    static JsonElement Next(World w, FakeTelegram t, string what) { JsonElement r = default; w.Until(() => { while (t.said.TryDequeue(out var s)) if (s.what == what) { r = s.with; return true; } return false; }, 5, what); return r; }
    static string Text(JsonElement e) => e.GetProperty("text").GetString();
    static World Start(FakeTelegram t, string folder = null) { var w = new World(folder); w.lobby.telegram = new Telegram(FakeTelegram.Token, t.Site); w.Until(() => w.lobby.telegram.Bot != "", 5, "the bot is there"); return w; }
    /// <summary>The whole way: pressed in the game, opened in Telegram, YES.</summary>
    static void LogIn(World w, FakeTelegram t, Robot p, long who, string name)
    {
        Thread.Sleep(250); var old = p.net.login.code; p.net.Login(LoginWish.Begin); w.Until(() => p.net.login.state == LoginState.Code && p.net.login.code != old, 3, "a code"); var n = p.net.login; Assert.Equal("https://t.me/ApexTestBot?start=" + n.code, n.Link); t.Write(who, name, "/start " + n.code);
        var ask = Next(w, t, "sendMessage"); Assert.Contains(n.number.ToString(), Text(ask)); t.Press(who, name, ask.GetProperty("reply_markup").GetProperty("inline_keyboard")[0][0].GetProperty("callback_data").GetString()); w.Until(() => p.net.login.state == LoginState.In, 5, "logged in"); Assert.Contains("logged in", Text(Next(w, t, "editMessageText")));
    }

    [Fact] public void One_driver_on_two_phones()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid()); byte[] one = Guid.NewGuid().ToByteArray(), two = Guid.NewGuid().ToByteArray();
        try
        {
            using var t = new FakeTelegram(); using (var w = Start(t, folder))
            {
                var a = w.Phone("RACER 123", token: one); w.Until(() => a.net.login.state == LoginState.Out && a.net.login.bot != null, 3, "it hears that there is a login"); var had = w.lobby.AccountOf(a.net.id); had.Races = 4; had.Wins = 2; had.Rating = 1111; had.Best[2] = 90000;
                LogIn(w, t, a, 42, "Nitesh"); Assert.Equal("NITESH", a.net.login.who); Assert.Equal("NITESH", a.net.login.name); Assert.Equal((1111, 4, 2), (a.net.rating, a.net.races, a.net.wins));
                // The other phone has a faster lap and a name of its own: both become one driver.
                var b = w.Phone("FAST", token: two); had = w.lobby.AccountOf(b.net.id); had.Races = 1; had.Rating = 900; had.Best[2] = 80000; LogIn(w, t, b, 42, "Nitesh"); Assert.Equal((1111, 5, 2), (b.net.rating, b.net.races, b.net.wins)); Assert.Same(w.lobby.AccountOf(a.net.id), w.lobby.AccountOf(b.net.id)); Assert.Equal(80000, w.lobby.AccountOf(a.net.id).Best[2]);
                List<BoardRow> rows = null; b.net.BoardCame += (_, r) => rows = r; b.net.AskBoard(Wire.ByPoints); w.Until(() => rows != null, 3, "board"); Assert.Single(rows); Assert.True(rows[0].mine); lock (w.lobby) { w.store.Changed(); w.store.Keep(true); }
            }
            var file = File.ReadAllText(Path.Combine(folder, "drivers.json")); Assert.DoesNotContain("\"42\"", file); Assert.DoesNotContain(Convert.ToHexString(two), file, StringComparison.OrdinalIgnoreCase);
            using (var w = Start(t, folder))
            {
                var b = w.Phone("FAST", token: two); w.Until(() => b.net.login.state == LoginState.In, 3, "still logged in after a new start"); Assert.Equal(1111, b.net.rating); b.net.Login(LoginWish.Out); w.Until(() => b.net.login.state == LoginState.Out, 3, "logged out"); Assert.Equal((1000, 0), (b.net.rating, b.net.races)); var a = w.Phone("NITESH", token: one); Assert.Equal((1111, 5), (a.net.rating, a.net.races));
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    /// <summary>The head of a JPEG and some bytes that make it another one.</summary>
    static byte[] Jpeg(byte kind, int side = 160, int length = 3000) { var b = new byte[length]; new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 2, 0xFF, 0xC0, 0, 17, 8, (byte)(side >> 8), (byte)side, (byte)(side >> 8), (byte)side, 3 }.CopyTo(b, 0); b[^1] = kind; return b; }

    [Fact] public void Name_and_photo_come_from_Telegram()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid()); byte[] one = Guid.NewGuid().ToByteArray();
        try
        {
            using var t = new FakeTelegram(); byte[] first = Jpeg(1), second = Jpeg(2); t.photos[42] = new[] { first, Jpeg(9, 320, 20000), Jpeg(9, 640, 39000) }; uint number = Photo.Number(first);
            using (var w = Start(t, folder))
            {
                var a = w.Phone("SPEEDY", token: one); var b = w.Phone("BEA"); byte[] got = null; b.net.PhotoCame += (n, j) => { if (n == number) got = j; }; LogIn(w, t, a, 42, "Nitesh|Kumar Sharma Verma|nitesh_k"); Assert.Equal("NITESH", a.net.login.name); w.Until(() => a.net.PhotoOf(a.net.id) == number, 5, "the own photo");
                // Who comes into the room hears whose photo is which, fetches it once, and finds it in the list of drivers.
                a.net.Create(Rules.Default); w.Until(() => a.net.room != null, 3, "a room"); b.net.Join(a.net.room.code); w.Until(() => b.net.PhotoOf(a.net.id) == number, 5, "the photo of the other one"); Assert.Equal(0u, b.net.PhotoOf(b.net.id)); b.net.AskPhoto(number); w.Until(() => got != null, 3, "the photo itself"); Assert.Equal(first, got); b.net.AskPhoto(12345); b.net.AskPhoto(0);
                w.lobby.AccountOf(a.net.id).Races = 1; w.store.Changed(); List<BoardRow> rows = null; b.net.BoardCame += (_, r) => rows = r; b.net.AskBoard(Wire.ByPoints); w.Until(() => rows != null, 3, "board"); Assert.Equal(("NITESH", number), (rows[0].name, rows[0].photo));
                // Another photo at the next login, one that cannot be fetched, one that is none, and none at all.
                t.photos[42] = new[] { second }; LogIn(w, t, a, 42, "Nitesh"); w.Until(() => b.net.PhotoOf(a.net.id) == Photo.Number(second), 5, "the new one"); t.broken = true; t.photos[42] = new[] { first }; LogIn(w, t, a, 42, "Nitesh"); t.broken = false; t.photos[42] = new[] { new byte[500] }; LogIn(w, t, a, 42, "Nitesh"); w.Run(.5); Assert.Equal(Photo.Number(second), a.net.PhotoOf(a.net.id)); lock (w.lobby) w.store.Keep(true);
            }
            using (var w = Start(t, folder))
            {
                var a = w.Phone("NITESH", token: one); w.Until(() => a.net.PhotoOf(a.net.id) == Photo.Number(second), 3, "still there after a new start"); byte[] got = null; a.net.PhotoCame += (_, j) => got = j; a.net.AskPhoto(Photo.Number(second)); w.Until(() => got != null, 3, "read from the disk"); Assert.Equal(second, got);
                t.photos.TryRemove(42, out _); LogIn(w, t, a, 42, "Nitesh"); w.Until(() => a.net.PhotoOf(a.net.id) == 0, 5, "taken away in Telegram, taken away here"); Assert.Empty(Directory.GetFiles(Path.Combine(folder, "photos")));
                t.photos[42] = new[] { first }; LogIn(w, t, a, 42, "Nitesh"); w.Until(() => a.net.PhotoOf(a.net.id) == number, 5, "there again"); a.net.Login(LoginWish.Out); w.Until(() => a.net.PhotoOf(a.net.id) == 0, 5, "gone with the login"); Assert.Empty(Directory.GetFiles(Path.Combine(folder, "photos")));
                foreach (var (raw, name) in new[] { ("Asha|Rao|x", "ASHA RAO"), ("नितेश||nitesh_99", "NITESH_99"), ("नितेश|Rao|", "RAO"), ("नितेश||", "DRIVER"), ("Al 🔥||", "AL") }) { LogIn(w, t, a, 43, raw); Assert.Equal(name, a.net.login.who); }
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact] public void What_is_a_photo()
    {
        Assert.True(Photo.Good(Jpeg(1))); Assert.True(Photo.Good(Jpeg(1, 640))); Assert.False(Photo.Good(Jpeg(1, 641))); Assert.False(Photo.Good(Jpeg(1, 8))); Assert.False(Photo.Good(Jpeg(1, 160, Photo.MostBytes + 1))); Assert.False(Photo.Good(null)); Assert.False(Photo.Good(new byte[2000])); var cut = Jpeg(1)[..150]; cut[4] = 200; Assert.False(Photo.Good(cut)); var d = new Random(3); for (int i = 0; i < 20000; i++) { var b = new byte[d.Next(100, 400)]; d.NextBytes(b); b[0] = 0xFF; b[1] = 0xD8; b[2] = 0xFF; Photo.Good(b); }
        var own = Path.Combine(AppContext.BaseDirectory, "../../../../ci/face.jpg"); if (File.Exists(own)) Assert.True(Photo.Good(File.ReadAllBytes(own)));
    }

    [Fact] public void Progress_comes_back_with_the_login()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid()); byte[] B(string s) => Encoding.UTF8.GetBytes("{\"coins\":" + s + "}"); byte[] two = Guid.NewGuid().ToByteArray();
        try
        {
            using var t = new FakeTelegram(); (string of, int number, byte[] b)? Ask(World w, Robot p, string of, int number, byte[] b, double wait = 4) { (string, int, byte[])? r = null; void Came(string o, int n, byte[] x) => r = (o, n, x); p.net.KeptCame += Came; Thread.Sleep(120); p.net.Keep(of, number, b); if (wait > 1) w.Until(() => r != null, wait, "an answer"); else w.Run(wait); p.net.KeptCame -= Came; return r; }
            string tag; using (var w = Start(t, folder))
            {
                var a = w.Phone("ANNA"); Assert.Null(Ask(w, a, "", 0, B("5"), .5)); LogIn(w, t, a, 42, "Anna"); var r = Ask(w, a, "", 0, null); Assert.Equal(0, r.Value.number); Assert.Null(r.Value.b); tag = r.Value.of; Assert.Equal(10, tag.Length);
                Assert.Equal(1, Ask(w, a, tag, 0, B("5")).Value.number); r = Ask(w, a, tag, 1, B("6")); Assert.Equal(2, r.Value.number); Assert.Null(r.Value.b); Assert.Null(Ask(w, a, tag, 2, Encoding.UTF8.GetBytes("rubbish"), .5));
                // A new phone, or the game installed once more: it gets everything, and may go on from there.
                var b = w.Phone("RACER 1", token: two); LogIn(w, t, b, 42, "Anna"); r = Ask(w, b, "", 0, B("1000")); Assert.Equal((tag, 2), (r.Value.of, r.Value.number)); Assert.Equal(B("6"), r.Value.b); Assert.Equal(3, Ask(w, b, tag, 2, B("7")).Value.number);
                // The first one has not heard of it: its news are not taken before it has seen the newer ones.
                r = Ask(w, a, tag, 2, B("8")); Assert.Equal(3, r.Value.number); Assert.Equal(B("7"), r.Value.b); Assert.Equal(4, Ask(w, a, tag, 3, B("9")).Value.number);
                // Somebody else has progress of his own, also on the phone of the first one.
                var c = w.Phone("CARL"); LogIn(w, t, c, 43, "Carl"); r = Ask(w, c, tag, 4, null); Assert.NotEqual(tag, r.Value.of); Assert.Equal(0, r.Value.number); Assert.Null(r.Value.b); a.net.Login(LoginWish.Out); w.Until(() => a.net.login.state == LoginState.Out, 3, "out"); Assert.Null(Ask(w, a, tag, 4, B("1"), .5)); lock (w.lobby) w.store.Keep(true);
            }
            using (var w = Start(t, folder)) { var b = w.Phone("ANNA", token: two); w.Until(() => b.net.login.state == LoginState.In, 3, "logged in"); var r = Ask(w, b, "", 0, null); Assert.Equal((tag, 4), (r.Value.of, r.Value.number)); Assert.Equal(B("9"), r.Value.b); }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact] public void Nobody_wins_against_themselves()
    {
        using var t = new FakeTelegram(); using var w = Start(t); var a = w.Phone("A", 1.1f); var b = w.Phone("B", .9f); LogIn(w, t, a, 7, "Tia"); LogIn(w, t, b, 7, "Tia"); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); b.net.Quick(); w.Until(() => a.net.resultFinal && b.net.resultFinal, 60, "a race"); Assert.Equal((1000, 1, 0), (a.net.rating, a.net.races, a.net.wins)); Assert.All(a.net.result, r => Assert.Equal(0, r.change));
    }

    [Fact] public void Only_who_has_pressed_it_and_only_once()
    {
        using var t = new FakeTelegram(); using var w = Start(t); var a = w.Phone("ANNA");
        t.Write(9, "Eve", "/start"); Assert.Contains("TELEGRAM LOGIN", Text(Next(w, t, "sendMessage"))); t.Write(9, "Eve", "/start made_up"); Assert.Contains("too old", Text(Next(w, t, "sendMessage")));
        a.net.Login(LoginWish.Begin); w.Until(() => a.net.login.state == LoginState.Code, 3, "a code"); var code = a.net.login.code;
        // In a group, or from the time when the server slept: nothing happens.
        t.Write(5, "Anna", "/start " + code, 0, "group"); t.Write(5, "Anna", "/start " + code, 4000); t.Write(5, "Anna", "/start " + code); Next(w, t, "sendMessage"); Assert.Empty(t.said);
        // Somebody else can neither open it now nor press the button.
        t.Write(9, "Eve", "/start " + code); Assert.Contains("too old", Text(Next(w, t, "sendMessage"))); t.Press(9, "Eve", "y" + code); Next(w, t, "editMessageText"); Assert.Equal(LoginState.Code, a.net.login.state);
        t.Press(5, "Anna", "n" + code); w.Until(() => a.net.login.state == LoginState.Stopped, 4, "no is no"); Next(w, t, "editMessageText"); t.Press(5, "Anna", "y" + code); Assert.Contains("too old", Text(Next(w, t, "editMessageText"))); w.Run(.3); Assert.Equal(LoginState.Stopped, a.net.login.state); LogIn(w, t, a, 5, "Anna");
    }

    [Fact] public void The_game_sleeps_behind_Telegram()
    {
        using var t = new FakeTelegram(); using var w = Start(t); var key = Guid.NewGuid().ToByteArray(); var a = w.Phone("RACER 7", token: key); a.net.Login(LoginWish.Begin); w.Until(() => a.net.login.state == LoginState.Code, 3, "a code"); var code = a.net.login.code; a.net.Close(); w.robots.Remove(a);
        t.Write(3, "Mia", "/start " + code); Next(w, t, "sendMessage"); t.Press(3, "Mia", "y" + code); Next(w, t, "editMessageText"); w.Run(.2); var b = w.Phone("RACER 7", token: key); w.Until(() => b.net.login.state == LoginState.In, 3, "it hears it when it is back"); Assert.Equal("MIA", b.net.login.name);
    }

    [Fact] public void Who_writes_all_the_time_gets_no_more_answers()
    {
        using var t = new FakeTelegram(); using var w = Start(t); for (int i = 0; i < 40; i++) t.Write(9, "Eve", "/start"); t.Write(5, "Anna", "/start"); int eve = 0; w.Until(() => { while (t.said.TryDequeue(out var s)) if (s.with.GetProperty("chat_id").GetInt64() == 9) eve++; else return true; return false; }, 20, "an answer for Anna"); Assert.InRange(eve, 1, 30);
    }

    [Fact] public void A_server_without_a_bot_says_so() { using var w = new World(); var a = w.Phone("ANNA"); w.Until(() => a.net.login.state == LoginState.NoBot, 3, "it says so by itself"); a.net.Login(LoginWish.Begin); w.Until(() => a.net.login.state == LoginState.NoBot, 3, "no bot"); }

    [Fact] public void Setting_up()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid()); using var t = new FakeTelegram(); var o = Console.Out; Environment.SetEnvironmentVariable("APEX_TELEGRAM_API", t.Site);
        try
        {
            (int, string) Try(string typed) { var text = new StringWriter(); Console.SetOut(text); int r = Telegram.SetUp(folder, new StringReader(typed + "\n")); Console.SetOut(o); return (r, text.ToString()); }
            Assert.Equal(1, Try("hello").Item1); Assert.Equal(1, Try("123456:not-the-right-token-at-all").Item1); t.hook = "https://example.org/x"; Assert.Contains("another program", Try(FakeTelegram.Token).Item2); t.hook = ""; Assert.False(Directory.Exists(folder)); Assert.Null(Telegram.Find(folder));
            var (done, words) = Try(FakeTelegram.Token); Assert.Equal(0, done); Assert.Contains("@ApexTestBot", words); Assert.DoesNotContain(FakeTelegram.Token, words); Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder, Telegram.File))); using var bot = Telegram.Find(folder); Assert.True(SpinWait.SpinUntil(() => bot.Bot == "ApexTestBot", 5000));
        }
        finally { Console.SetOut(o); Environment.SetEnvironmentVariable("APEX_TELEGRAM_API", null); if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
