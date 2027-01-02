using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using ApexDrive.Net;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

/// <summary>ms since the start. Tests let it run faster.</summary>
public static class Clock { static readonly Stopwatch watch = Stopwatch.StartNew(); public static double Now => NetClient.Source != null ? NetClient.Source() : watch.Elapsed.TotalMilliseconds * NetClient.Pace; }

public sealed class Player
{
    public ushort id; public string key; public NetPeer peer; public Profile who; public Account account; public Room room; public Plain world; public bool ready, idle; public double goneAt, quietUntil, windowFrom; public int inWindow, tries, toldRacing; public double triesFrom;
    /// <summary>So many circuits this phone knows: a game that was not updated has only the first ones.</summary>
    public int tracks = 1;
    /// <summary>The circuits that it has raced on since it came, one bit for each.</summary>
    public int driven = 1;
    /// <summary>What this phone understands beyond the oldest games (see Able), and how many cars of the town it can show.</summary>
    public byte able, townCars = 20;
    /// <summary>How often somebody may write, report others, and run into cars of the town.</summary>
    public Manners.Purse lines; public double reportsFrom, hitsFrom; public int reports, hits; double asksFrom; int asks;
    /// <summary>What goes on to many people may come ten times a second from one phone, not more.</summary>
    public bool Asks(double now) { if (now - asksFrom > 1000) { asksFrom = now; asks = 0; } return ++asks <= 10; }
    public bool Online => peer != null;
    public Member Member => new() { id = id, who = who, rating = (ushort)Math.Clamp(account.Rating, 0, 65535), ping = (ushort)Math.Clamp(peer?.RoundTripTime ?? 999, 0, 999), ready = ready };
    /// <summary>Something is on its way to a phone: the lobby sends it off at the end of its round.</summary>
    public Action Sent; public double loginAt, photosFrom, keepAt; public int photos;
    /// <summary>The photos of other drivers that this phone has been told of, by their ids.</summary>
    public readonly Dictionary<ushort, uint> knows = new();
    public void Send(NetDataWriter w, DeliveryMethod how = DeliveryMethod.ReliableOrdered) { if (peer == null) return; peer.Send(w, how); Sent?.Invoke(); }
}

/// <summary>Strangers send rubbish to every open port. It is thrown away without a word, so that the log stays readable.</summary>
sealed class Silent : INetLogger { public void WriteNet(NetLogLevel level, string text, params object[] more) { if (level == NetLogLevel.Error && !text.Contains("bad")) Log.Say("Network: " + text); } }

/// <summary>Everybody who is on the server, and all rooms.</summary>
public sealed class Lobby
{
    const int MostPeople = 600, MostFromOne = 60, MostNews = 160;    // a phone company often puts many people behind one number
    public readonly Circuit[] circuits; public readonly Store store; readonly uint[] marks; readonly NetManager net; readonly EventBasedNetListener ears = new(); readonly NetDataWriter w = new(); readonly Dictionary<string, Player> players = new(); readonly Dictionary<string, Room> rooms = new(); readonly List<Plain> worlds = new(); ushort lastId; double nextCare, nextWords, nextCrowd; int told = -1; bool sent;
    /// <summary>The map of the open world, for the town in it. Null: then the worlds have none. And its number, which the phones compare.</summary>
    public readonly OpenMap land; readonly uint landMark;
    /// <summary>The login with Telegram, null on a server without a bot.</summary>
    public Telegram telegram;
    public int Port => net.LocalPort; public int People => net.ConnectedPeersCount; public IEnumerable<Room> Rooms => rooms.Values; public IReadOnlyList<Plain> Worlds => worlds; public Player Of(ushort id) => players.Values.First(p => p.id == id); public NetStatistics Traffic => net.Statistics; public Account AccountOf(ushort id) => players.Values.First(p => p.id == id).account;

    public Lobby(byte[][] files, Store store, byte[] open = null)
    {
        if (open != null) { land = new OpenMap(open); land.Stand(); landMark = Wire.Mark(open); }
        circuits = Array.ConvertAll(files, f => new Circuit(f)); marks = files.Select((_, i) => Wire.Mark(files.Take(i + 1).ToArray())).ToArray(); this.store = store;
        NetDebug.Logger = new Silent(); net = new NetManager(ears) { UpdateTime = 5, PingInterval = 2000, DisconnectTimeout = 8000, AllowPeerAddressChange = true, EnableStatistics = true, IPv6Enabled = true };
        ears.ConnectionRequestEvent += Knock; ears.PeerDisconnectedEvent += (p, i) => Gone(p); ears.NetworkReceiveEvent += (p, r, ch, m) => { try { Hear(p, r); } catch (Exception) { Strange(p); } finally { r.Recycle(); } };
    }

    public bool Open(int port) => net.Start(port);
    public void Close() { foreach (var p in players.Values) p.peer?.Disconnect(new[] { (byte)Refusal.Closing }); net.PollEvents(); System.Threading.Thread.Sleep(60); net.Stop(); store.Keep(true); }

    /// <summary>So many ms the server may sleep until the next round: hardly at all while a race runs, long while nobody is there.</summary>
    public int Rest { get { bool races = false; foreach (var r in rooms.Values) races |= r.phase != Phase.Waiting; races |= worlds.Count > 0; net.UpdateTime = races ? 5 : 15; return races ? 2 : People > 0 ? 8 : 40; } }
    /// <summary>Called some hundred times a second.</summary>
    public void Tick()
    {
        net.PollEvents(); double now = Clock.Now; foreach (var r in rooms.Values) r.Tick(); for (int i = 0; i < worlds.Count; i++) worlds[i].Tick(); while (telegram != null && telegram.Said(out var a)) LoggedIn(a); while (telegram != null && telegram.Seen(out var s)) Pictured(s.account, s.jpg);
        if (now >= nextCare) { nextCare = now + 1000; Care(now); } if (sent) { sent = false; net.TriggerUpdate(); }
    }
    void Care(double now)
    {
        foreach (var p in players.Values.ToArray())
        {
            // A hole in the network is forgiven: in a race until its end, else for some seconds.
            if (p.Online) continue; bool holds = p.room != null && p.room.Holds(p); if (!holds && now - p.goneAt > 15000) { p.room?.Leave(p); p.world?.Leave(p); players.Remove(p.key); }
        }
        Gather(); worlds.RemoveAll(o => o.Empty); foreach (var r in rooms.Values.Where(r => r.Empty).ToArray()) rooms.Remove(r.code); Around(); store.Keep(); if (People != told && now > nextCrowd) { told = People; nextCrowd = now + 4000; w.Reset(); w.Put((byte)FromServer.Crowd); w.Put(People); net.SendToAll(w, DeliveryMethod.ReliableOrdered); }
        if (now > nextWords) { nextWords = now + 600000; Log.Say($"{People} people, {rooms.Count} rooms, {worlds.Sum(o => o.People)} in the open world, {store.Count} drivers known, sent {Traffic.BytesSent / 1048576} MB, heard {Traffic.BytesReceived / 1048576} MB"); }
    }

    // People who wait in two open rooms race sooner in one: after a race, or when somebody came while all others were driving.
    void Gather()
    {
        var wait = rooms.Values.Where(r => r.open && !r.Empty && r.Takes).OrderByDescending(r => r.players.Count).ToList();
        for (int i = 0; i < wait.Count; i++) for (int j = wait.Count - 1; j > i; j--) if (wait[i].players.Count + wait[j].players.Count <= Wire.MostPlayers) { wait[j].MoveTo(wait[i]); wait.RemoveAt(j); }
    }
    // Who waits hears how many are driving a quick race just now: they meet them after it.
    void Around()
    {
        int racing = rooms.Values.Where(r => r.open).Sum(r => r.Racing); foreach (var p in players.Values) { int say = p.room is { open: true, phase: Phase.Waiting } ? racing : 0; if (p.toldRacing == say || !p.Online) continue; p.toldRacing = say; w.Reset(); w.Put((byte)FromServer.Around); w.Put((ushort)say); p.Send(w); }
    }

    // --- Doors ------------------------------------------------------------------------------------------------
    void Knock(ConnectionRequest q)
    {
        void No(Refusal why) { w.Reset(); w.Put((byte)why); q.Reject(w); }
        try
        {
            var r = q.Data; if (r.GetString(32) != Wire.Hello) { q.RejectForce(); return; } ushort version = r.GetUShort(); if (version != Wire.Version) { No(version < Wire.Version ? Refusal.OldGame : Refusal.OldServer); return; } int tracks = Array.IndexOf(marks, r.GetUInt()) + 1; if (tracks == 0) { No(Refusal.OtherCircuit); return; }
            int n = r.GetByte(); if (n < 16 || n > 32) { q.RejectForce(); return; } var token = new byte[n]; r.GetBytes(token, n); var who = Profile.Read(r); if (People >= MostPeople) { No(Refusal.Full); return; } int same = 0; foreach (var o in players.Values) if (o.peer != null && o.peer.Address.Equals(q.RemoteEndPoint.Address)) same++; if (same >= MostFromOne && !System.Net.IPAddress.IsLoopback(q.RemoteEndPoint.Address)) { No(Refusal.Full); return; }
            Welcome(q.Accept(), Store.KeyOf(token), who, tracks);
        }
        catch (Exception) { q.RejectForce(); }
    }

    void Welcome(NetPeer peer, string key, Profile who, int tracks)
    {
        if (players.TryGetValue(key, out var p)) { var old = p.peer; p.peer = null; if (old != null && old != peer) { old.Tag = null; old.Disconnect(new[] { (byte)Refusal.ReplacedByOtherPhone }); } }
        else { do lastId++; while (lastId == 0 || players.Values.Any(o => o.id == lastId)); players[key] = p = new Player { id = lastId, key = key, Sent = () => sent = true }; }
        p.peer = peer; peer.Tag = p; p.toldRacing = 0; p.knows.Clear(); if (store.NameFor(key) is { } called) who.name = called; p.who = who; p.tracks = tracks; p.able = 0; p.account = store.Get(key, who.name); bool still = p.room != null;
        w.Reset(); w.Put((byte)FromServer.Welcome); w.Put(p.id); w.Put((ushort)p.account.Rating); w.Put(p.account.Races); w.Put(p.account.Wins); w.Put(People); w.Put(Clock.Now); w.Put(still); p.Send(w); w.Reset(); w.Put((byte)FromServer.Able); w.Put(Able.Level); w.Put(Able.Word, 16); w.Put(landMark); p.Send(w); TellLogin(p); if (still) p.room.Return(p);
    }

    void Gone(NetPeer peer) { if (peer.Tag is not Player p || p.peer != peer) return; p.peer = null; p.goneAt = Clock.Now; p.room?.Lost(); p.world?.Lost(p); }
    static void Strange(NetPeer peer) { if (peer.Tag is Player p) p.inWindow += 20; else peer.Disconnect(); }

    // --- What the phones say ----------------------------------------------------------------------------------
    void Hear(NetPeer peer, NetPacketReader r)
    {
        if (peer.Tag is not Player p) return; double now = Clock.Now; if (now - p.windowFrom > 1000 * NetClient.Pace) { p.windowFrom = now; p.inWindow = 0; } if (++p.inWindow > MostNews * NetClient.Pace) { peer.Disconnect(); return; }
        switch ((FromPhone)r.GetByte())
        {
            case FromPhone.Time: { double sent = r.GetDouble(); w.Reset(); w.Put((byte)FromServer.Time); w.Put(sent); w.Put(Clock.Now); p.Send(w, DeliveryMethod.Unreliable); break; }
            case FromPhone.State: { byte which = r.GetByte(); var s = CarState.Read(r); p.room?.State(p, which, s); break; }
            case FromPhone.Profile: { p.who = Profile.Read(r); store.NameTaken(p.key); p.account = store.Get(p.key, p.who.name); p.room?.Tell(); p.world?.Changed(p); break; }
            case FromPhone.Quick: { p.world?.Leave(p); p.room?.Leave(p); var best = rooms.Values.Where(o => o.open && o.Takes).OrderByDescending(o => o.players.Count).ThenBy(o => Math.Abs(o.players.Count == 0 ? 0 : o.players.Average(q => q.account.Rating) - p.account.Rating)).FirstOrDefault(); (best ?? Make(true, Rules.Default)).Enter(p); break; }
            case FromPhone.Create: { var rules = Rules.Read(r); p.world?.Leave(p); p.room?.Leave(p); if (rooms.Count >= 300) { No(p, Refusal.Full); break; } Make(false, rules).Enter(p); break; }
            case FromPhone.Join:
            {
                // Five tries in ten seconds: nobody finds a room by counting.
                if (now - p.triesFrom > 10000) { p.triesFrom = now; p.tries = 0; } if (++p.tries > 5) { No(p, Refusal.TooFast); break; } var code = r.GetString(8); if (p.room != null && p.room.code == code) { p.room.Tell(); break; } if (!rooms.TryGetValue(code, out var room)) { No(p, Refusal.NoSuchRoom); break; } if (room.players.Count >= Wire.MostPlayers) { No(p, Refusal.RoomFull); break; } if (!room.open && room.rules.track >= p.tracks) { No(p, Refusal.OldGame); break; } p.world?.Leave(p); p.room?.Leave(p); room.Enter(p); break;
            }
            case FromPhone.Leave: p.room?.Leave(p); break;
            case FromPhone.Ready: { bool on = r.GetBool(); p.room?.Ready(p, on); break; }
            case FromPhone.Rules: { var rules = Rules.Read(r); p.room?.Change(p, rules); break; }
            case FromPhone.Start: p.room?.Start(p); break;
            case FromPhone.Back: { byte which = r.GetByte(); p.room?.Back(p, which); break; }
            case FromPhone.Login: { Login(p, (LoginWish)r.GetByte()); break; }
            // The open world: the fullest one that still has a place, so that people meet.
            case FromPhone.Roam: { if (!r.GetBool()) { p.world?.Leave(p); break; } p.room?.Leave(p); if (p.world == null) { var into = worlds.Where(o => o.Takes).OrderByDescending(o => o.People).FirstOrDefault(); if (into == null) { int n = 1; while (worlds.Any(o => o.number == n)) n++; worlds.Add(into = new Plain(this, n)); } into.Enter(p); } else p.world.Enter(p); break; }
            case FromPhone.Rove: { var s = RoverState.Read(r); p.world?.Heard(p, s); break; }
            case FromPhone.Call: { byte phrase = r.GetByte(); p.world?.Call(p, phrase); break; }
            case FromPhone.Able: { bool first = p.able == 0; p.able = Math.Min(r.GetByte(), Able.Level); p.townCars = Math.Min(r.GetByte(), (byte)24); if (first) p.world?.Understands(p); break; }
            case FromPhone.Hit: { var h = TownHit.Read(r); p.world?.Hit(p, h); break; }
            case FromPhone.Talk: { var where = (Talk)r.GetByte(); var t = r.GetString(Manners.Most * 2); p.world?.Write(p, where, t); break; }
            case FromPhone.Report: { byte slot = r.GetByte(); p.world?.Report(p, slot); break; }
            case FromPhone.Duty: { var role = Role.Read(r); if (p.Asks(now)) p.world?.Be(p, role); break; }
            case FromPhone.Dash: { var what = (DashAsk)r.GetByte(); byte slot = r.GetByte(); if (p.Asks(now)) p.world?.Dash(p, what, slot); break; }
            case FromPhone.Lift: { var what = (LiftAsk)r.GetByte(); byte slot = r.GetByte(); if (p.Asks(now)) p.world?.Lift(p, what, slot); break; }
            case FromPhone.Say: { byte phrase = r.GetByte(); p.room?.Say(p, phrase); break; }
            case FromPhone.Keep: { string of = r.GetString(16); int number = r.GetInt(), n = r.GetUShort(); if (n > r.AvailableBytes) break; byte[] b = null; if (n > 0) { b = new byte[n]; r.GetBytes(b, n); } Keep(p, of, number, b); break; }
            case FromPhone.Face:
            {
                // At most sixty photos in ten seconds: a room and a list of drivers.
                uint number = r.GetUInt(); if (now - p.photosFrom > 10000) { p.photosFrom = now; p.photos = 0; } if (++p.photos > 60 || store.PhotoOf(number) is not { } b) break; w.Reset(); w.Put((byte)FromServer.Face); w.Put(number); w.Put((ushort)b.Length); w.Put(b); p.Send(w); break;
            }
            case FromPhone.Board: { byte which = r.GetByte(); var rows = store.Board(which, p.account); w.Reset(); w.Put((byte)FromServer.BoardFaces); w.Put(which); w.Put((byte)rows.Count); foreach (var o in rows) w.Put(o.photo); p.Send(w); w.Reset(); w.Put((byte)FromServer.Board); w.Put(which); w.Put((byte)rows.Count); foreach (var o in rows) o.Write(w); p.Send(w); break; }
        }
    }
    // --- Login ------------------------------------------------------------------------------------------------
    void Login(Player p, LoginWish wish)
    {
        if (wish == LoginWish.Out) { store.Out(p.key); p.account = store.Get(p.key, p.who.name); Score(p); p.room?.Tell(); Log.Say($"{p.who.name} logs out"); }
        if (wish != LoginWish.Begin) { TellLogin(p); return; }
        if (telegram == null || telegram.Bot == "") { Tell(p, new LoginNews { state = LoginState.NoBot }); return; } if (Clock.Now < p.loginAt) return; p.loginAt = Clock.Now + 1500;
        var a = telegram.Ask(p.key, p.who.name); Tell(p, new LoginNews { state = LoginState.Code, bot = telegram.Bot, code = a.code, number = a.number });
    }
    // Also without a bot: an old server says nothing at all, and so the phones know the one from the other.
    void TellLogin(Player p) { bool on = p.account.Telegram != null; Tell(p, new LoginNews { state = on ? LoginState.In : telegram != null ? LoginState.Out : LoginState.NoBot, who = p.account.Telegram, name = store.NameFor(p.key) }); Photos(p, new[] { p }); }
    /// <summary>Tells a phone whose photo is which. Only what is new to it.</summary>
    public void Photos(Player to, IEnumerable<Player> of)
    {
        var news = of.Where(o => to.knows.TryGetValue(o.id, out var k) ? k != o.account.Photo : o.account.Photo != 0 || o == to && o.account.Telegram != null).ToList(); if (news.Count == 0 || !to.Online) return; w.Reset(); w.Put((byte)FromServer.Faces); w.Put((byte)news.Count); foreach (var o in news) { w.Put(o.id); w.Put(o.account.Photo); to.knows[o.id] = o.account.Photo; } to.Send(w);
    }
    // What the driver has reached. It is taken when it was made from the newest one, or is the first. Else the phone gets the newest, and puts both together.
    void Keep(Player p, string of, int number, byte[] b)
    {
        var a = p.account; if (a.Telegram == null || Clock.Now < p.keepAt) return; p.keepAt = Clock.Now + 700; string tag = Store.TagOf(a); var there = store.ProgressOf(a); bool newest = there == null || of == tag && number == a.Kept; if (newest && b != null) { if (!store.SetProgress(a, b)) return; }
        w.Reset(); w.Put((byte)FromServer.Kept); w.Put(tag, 16); w.Put(a.Kept); w.Put((ushort)(newest ? 0 : there.Length)); if (!newest) w.Put(there); p.Send(w);
    }
    void Pictured(string account, byte[] jpg) { store.SetPhoto(account, jpg); foreach (var p in players.Values) if (p.account.Key == account) { Photos(p, new[] { p }); p.room?.Tell(); p.world?.Changed(p); } }
    void Tell(Player p, LoginNews n) { w.Reset(); w.Put((byte)FromServer.Login); n.Write(w); p.Send(w); }
    void Score(Player p) { w.Reset(); w.Put((byte)FromServer.Score); w.Put((ushort)Math.Clamp(p.account.Rating, 0, 65535)); w.Put(p.account.Races); w.Put(p.account.Wins); p.Send(w); }
    // Somebody has said yes or no to the bot. The game may be asleep behind Telegram just then: it hears it when it comes back.
    void LoggedIn(Telegram.Answer a)
    {
        players.TryGetValue(a.phone, out var p); if (!a.yes) { if (p != null) Tell(p, new LoginNews { state = LoginState.Stopped }); return; }
        store.In(a.phone, a.account, a.who, p?.who.name ?? a.called); if (p == null) return; if (store.NameFor(p.key) is { } name) p.who.name = name; p.account = store.Get(p.key, p.who.name); Score(p); TellLogin(p); p.room?.Tell(); p.world?.Changed(p); Log.Say($"{p.who.name} logs in");
    }
    void No(Player p, Refusal why) { w.Reset(); w.Put((byte)FromServer.Refused); w.Put((byte)why); p.Send(w); }

    Room Make(bool open, Rules rules) { string code; do code = RandomNumberGenerator.GetInt32(10000, 100000).ToString(); while (rooms.ContainsKey(code)); return rooms[code] = new Room(this, code, open, rules); }
}
