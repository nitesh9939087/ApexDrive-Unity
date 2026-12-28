using System;
using System.Collections.Generic;
using System.Linq;
using ApexDrive.Net;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

/// <summary>Up to twelve drivers who race against each other: waiting, race, result, and again.</summary>
public sealed class Room
{
    // Open rooms (QUICK RACE) start by themselves. Nobody waits long: free places are taken by computers.
    const int AloneWait = 20000, TogetherWait = 15000, HurryWait = 4000, ResultStay = 8000, Prepare = 5500, NewTrack = 3000;   // NewTrack: a phone needs longer for a circuit that it has not shown yet
    /// <summary>So long the others may still drive when the first person is through.</summary>
    const int LastCall = 60000;

    public readonly string code; public readonly bool open; public Phase phase { get; private set; } = Phase.Waiting; public Rules rules; public readonly List<Player> players = new(); public Player host;
    readonly Lobby lobby; Circuit circuit; readonly NetDataWriter w = new(); readonly Random dice = new();
    double startsAt, overAt, nextNews, simulated, nextRoom, lastCall; byte number; RaceInfo race; Racer[] racers = Array.Empty<Racer>(); readonly List<CarSim> looks = new(); bool changed; List<ushort> lastOrder = new();
    static readonly float[] Wet = { 0, 0, 0, 0, 1 };   // the skies of the game: day, sunset, sunrise, night, rain
    static readonly string[] Names = { "VARMA", "MOREAU", "OKADA", "BRANDT", "SILVA", "NOVAK", "LINDQVIST", "COSTA", "PETROV", "TANAKA", "KELLER", "ADEYEMI", "OZTURK", "MCKAY", "REYES" };
    static readonly int[] BotRating = { 850, 1000, 1200, 1400 };

    public Room(Lobby lobby, string code, bool open, Rules rules) { this.lobby = lobby; this.code = code; this.open = open; this.rules = rules.Checked(); circuit = lobby.circuits[this.rules.track]; }

    public bool Empty => players.Count == 0;
    /// <summary>So many circuits are known to everybody here.</summary>
    int Known => players.Count == 0 ? lobby.circuits.Length : players.Min(p => p.tracks);
    public bool Takes => phase == Phase.Waiting && players.Count < Wire.MostPlayers && (startsAt == 0 || startsAt - Clock.Now > 1500);
    public double RaceNow => race == null ? 0 : Clock.Now - race.goAt;
    public IReadOnlyList<Racer> Racers => racers;

    // --- Who is here ------------------------------------------------------------------------------------------
    public void Enter(Player p)
    {
        players.Add(p); p.room = this; p.ready = false; p.idle = false; host ??= p; if (open && phase == Phase.Waiting) Hurry(); Tell(); Log.Say($"{p.who.name} enters {code}, {players.Count} here");
    }

    public void Leave(Player p, Refusal why = Refusal.None)
    {
        if (!players.Remove(p)) return; p.room = null; p.ready = false; foreach (var r in racers) if (r.player == p) { r.left = true; r.player = null; if (phase == Phase.Racing && r.finish == 0 && r.driver == null) TakeWheel(r); } if (host == p) host = players.FirstOrDefault(); if (open && phase == Phase.Waiting) { if (players.Count == 0) startsAt = 0; } else if (players.Count == 0) startsAt = 0;
        w.Reset(); w.Put((byte)FromServer.NoRoom); w.Put((byte)why); p.Send(w); Tell(); Log.Say($"{p.who.name} leaves {code}, {players.Count} here");
    }

    // The clock of an open room: longer when somebody has just come, short when all are ready or the room is full.
    void Hurry()
    {
        double now = Clock.Now, wait = players.Count >= Wire.MostPlayers || players.Count > 1 && players.All(p => p.ready) ? HurryWait : players.Count > 1 ? TogetherWait : AloneWait; if (players.Count == 1 && players[0].ready) wait = HurryWait;
        if (startsAt == 0) startsAt = now + wait; else if (wait == HurryWait) startsAt = Math.Min(startsAt, now + wait); else if (players.Count > 1) startsAt = Math.Max(startsAt, now + 8000);
    }

    /// <summary>Tells everybody in the room how it stands, soon.</summary>
    public void Tell() => changed = true;
    void TellNow()
    {
        changed = false; nextRoom = Clock.Now + 2000; var o = new RoomInfo { code = code, open = open, phase = phase, host = host?.id ?? 0, rules = rules, startsAt = (long)startsAt }; foreach (var p in players) o.members.Add(p.Member); w.Reset(); w.Put((byte)FromServer.Room); o.Write(w); All();
    }
    void All(DeliveryMethod how = DeliveryMethod.ReliableOrdered) { foreach (var p in players) p.Send(w, how); }

    public void Ready(Player p, bool on) { if (phase != Phase.Waiting) return; p.ready = on; if (open) Hurry(); Tell(); }
    public void Change(Player p, Rules r) { if (p != host || open || phase != Phase.Waiting) return; rules = r.Checked(); if (rules.track >= Known) rules.track = 0; if (rules.cars < players.Count) rules.cars = (byte)players.Count; Tell(); }
    public Refusal Start(Player p) { if (p != host || open || phase == Phase.Racing) return Refusal.None; Begin(); return Refusal.None; }
    public void Say(Player p, byte phrase) { if (phrase >= Wire.Phrases.Length || Clock.Now < p.quietUntil) return; p.quietUntil = Clock.Now + 900; w.Reset(); w.Put((byte)FromServer.Say); w.Put(p.id); w.Put(phrase); All(); }

    // --- Race -------------------------------------------------------------------------------------------------
    void Begin()
    {
        var here = players.Where(p => p.Online).ToList(); if (here.Count == 0) return; int known = Known; if (open) rules = new Rules { laps = 2, sky = (byte)dice.Next(Wire.Skies), track = Next(known), cars = (byte)Math.Max(8, here.Count), level = Level(here), bots = true };
        if (rules.track >= known) rules.track = 0; var track = Tracks.Of(rules.track); circuit = lobby.circuits[rules.track]; number++; if (number == 0) number = 1; int cars = rules.bots ? Math.Max(rules.cars, here.Count) : here.Count; cars = Math.Min(cars, Wire.MostCars); int bots = cars - here.Count;
        race = new RaceInfo { race = number, rules = rules, hold = (ushort)dice.Next(350, 1250) }; race.goAt = (long)Clock.Now + Prepare + (here.All(p => (p.driven >> rules.track & 1) == 1) ? 0 : NewTrack) + 5 * RaceInfo.LightEvery + race.hold; foreach (var p in here) p.driven |= 1 << rules.track; var names = Names.OrderBy(_ => dice.Next()).ToArray();
        // Computers in front, people behind them. Who won last time starts last.
        // They drive what the people drive: Formula cars, or a mixed field of closed ones.
        for (int i = 0; i < bots; i++) race.grid.Add(new Starter { bot = true, who = new Profile { name = names[i % names.Length], car = (byte)Cars.Against(here[i % here.Count].who.car, i), paint = (byte)(i * 5 + 3) }, rating = (ushort)BotRating[rules.level] });
        var order = here.OrderByDescending(p => { int at = lastOrder.IndexOf(p.id); return at < 0 ? dice.NextDouble() * 6 : at == 0 ? -1 : (double)at; }).ToList(); foreach (var p in order) race.grid.Add(new Starter { id = p.id, who = p.who, rating = (ushort)p.account.Rating });
        racers = new Racer[cars]; for (int i = 0; i < cars; i++)
        {
            var g = race.grid[i]; var r = racers[i] = new Racer((byte)i, g, g.bot ? null : order[i - bots], track, circuit, rules.laps) { LapDone = LapDone }; if (!g.bot) continue;
            r.driver = new Driver(circuit, g.who.car, i, rules.level, 1.03f - .06f * i / cars + (dice.NextSingle() - .5f) * .008f, Wet[rules.sky], dice.NextSingle()); Wire.GridPlace(track, i, out float s, out float x); r.driver.body.Place(s, x, 0);
        }
        phase = Phase.Racing; startsAt = 0; simulated = RaceNow; nextNews = 0; lastCall = 0; foreach (var p in players) p.ready = false; TellNow(); foreach (var r in racers) if (r.player != null) SendRace(r); Log.Say($"{code} race {number}: {here.Count} people, {bots} computers, {rules.laps} laps, {track.id}, sky {rules.sky}");
    }
    // The circuit of a quick race: any at first, then never the same twice in a row.
    bool drivenYet; byte Next(int known) { int t = known < 2 ? 0 : drivenYet ? (rules.track + 1 + dice.Next(known - 1)) % known : dice.Next(known); drivenYet = true; return (byte)t; }
    static byte Level(List<Player> here) { double r = here.Average(p => p.account.Rating); return (byte)(r < 1060 ? 0 : r < 1300 ? 1 : r < 1600 ? 2 : 3); }
    void SendRace(Racer r) { race.mine = r.car; w.Reset(); w.Put((byte)FromServer.Race); race.Write(w); r.player.Send(w); }
    void SendResume(Racer r) { var s = r.HandBack(RaceNow); w.Reset(); w.Put((byte)FromServer.Resume); w.Put(number); s.Write(w); w.Put((sbyte)Math.Clamp(r.Laps, -1, 100)); r.player.Send(w); }
    Racer Of(Player p) { foreach (var r in racers) if (r.player == p) return r; return null; }

    public void State(Player p, byte which, CarState s) { if (phase == Phase.Waiting || which != number) return; var r = Of(p); if (r == null) return; if (!r.Take(s, RaceNow)) SendResume(r); }
    public void Back(Player p, byte which) { var r = Of(p); if (r != null && which == number && phase == Phase.Racing) SendResume(r); }

    /// <summary>The phone of a driver has found the server again.</summary>
    public void Return(Player p) { TellNow(); var r = Of(p); if (r == null || phase == Phase.Waiting) return; SendRace(r); if (phase == Phase.Over) SendResult(true); }
    /// <summary>Is this player in a race that still runs?</summary>
    public bool Holds(Player p) => phase != Phase.Waiting && Of(p) != null;

    void TakeWheel(Racer r) { var d = new Driver(circuit, r.info.who.car, 40 + r.car, 1, .93f, Wet[rules.sky], .3f); r.Take(d, RaceNow); }

    void LapDone(Racer r)
    {
        if (r.player != null && r.LastClean && r.LastLap > circuit.Length * 11.4f) lobby.store.Lap(r.player.account, rules.track, rules.sky, r.LastLap); if (r.finish == 0) return;
        w.Reset(); w.Put((byte)FromServer.Finished); w.Put(number); w.Put(r.car); w.Put(r.finish); w.Put(r.best); All(); if (!r.info.bot && lastCall == 0) lastCall = RaceNow + LastCall * Math.Max(1, rules.laps * .5);
    }

    /// <summary>Called some hundred times a second.</summary>
    public void Tick()
    {
        double now = Clock.Now; if (changed || players.Count > 0 && now > nextRoom && phase == Phase.Waiting) TellNow();
        if (phase == Phase.Waiting) { if (startsAt > 0 && now >= startsAt) { startsAt = 0; Begin(); } return; }
        double t = RaceNow; if (phase == Phase.Racing || now < overAt)
        {
            foreach (var r in racers) if (r.driver == null && t > 0 && t - Math.Max(r.heard, 0) > Racer.AwayAfter && r.finish == 0) { TakeWheel(r); Log.Say($"{code}: the computer drives for {r.info.who.name}"); }
            // The computers drive in steps of a hundredth of a second, like the game.
            if (t - simulated > 400) simulated = t - 400; if (t - simulated >= 10) { looks.Clear(); foreach (var r in racers) looks.Add(r.Look(t)); double ahead = Ahead(); while (t - simulated >= 10) { simulated += 10; foreach (var r in racers) { if (r.driver == null) continue; if (simulated > 0) r.driver.pilot.push = Pilot.Band((float)(ahead - r.progress), rules.level < 3 ? 1 : .35f); r.Drive(looks, .01f, simulated > 0, simulated); } Apart(); } }
            if (t >= nextNews) { nextNews = Math.Max(nextNews + 1000.0 / Wire.Beat, t); w.Reset(); w.Put((byte)FromServer.Cars); w.Put(number); w.Put((int)t); w.Put((byte)racers.Length); foreach (var r in racers) r.News(t).Write(w, (int)t); All(DeliveryMethod.Sequenced); }
        }
        if (phase == Phase.Racing) { bool people = false, waits = false; foreach (var r in racers) if (r.player != null) { people = true; if (r.finish == 0) waits = true; } if (!people || !waits || lastCall > 0 && t > lastCall || t > rules.laps * 260000.0 + 60000) End(); }
        else if (now >= overAt) { foreach (var p in players.ToArray()) if (open && p.idle) Leave(p, Refusal.Idle); racers = Array.Empty<Racer>(); phase = Phase.Waiting; race = null; startsAt = 0; if (open && players.Count > 0) Hurry(); Tell(); }
    }

    // The computers stay near the people, as in the race alone.
    double Ahead() { double sum = 0; int n = 0; foreach (var r in racers) if (!r.info.bot && !r.left) { sum += r.progress; n++; } return n == 0 ? 0 : sum / n; }

    // Cars that would stand in each other: a computer gives way to the side, and who drives into the back of another loses speed.
    void Apart()
    {
        for (int i = 0; i < racers.Length; i++) for (int j = i + 1; j < racers.Length; j++)
        {
            var a = racers[i]; var b = racers[j]; if (a.driver == null && b.driver == null) continue; var p = looks[i]; var q = looks[j]; float ds = circuit.Ahead(p.s, q.s), dx = q.x - p.x; if (Math.Abs(ds) > 5.3f || Math.Abs(dx) > 1.95f) continue; float over = 1.95f - Math.Abs(dx), side = dx >= 0 ? 1 : -1;
            var h = circuit.Heading(p.s); var right = new System.Numerics.Vector3(h.Z, 0, -h.X); float push = over * 14 * .01f * 9; if (a.driver != null) a.driver.body.Velocity -= right * (side * push); if (b.driver != null) b.driver.body.Velocity += right * (side * push); if (Math.Abs(dx) > 1.3f || Math.Abs(ds) < 3.6f) continue;
            var back = ds > 0 ? a : b; float quick = (ds > 0 ? p.forward - q.forward : q.forward - p.forward); if (quick > 0 && back.driver != null) back.driver.body.Velocity -= h * Math.Min(quick, 1.2f); 
        }
    }

    // --- Result -----------------------------------------------------------------------------------------------
    void End()
    {
        phase = Phase.Over; overAt = Clock.Now + ResultStay; startsAt = overAt; double t = RaceNow; foreach (var r in racers) if (r.player != null && !r.moved) r.player.idle = true;
        // Computers that are still on the way get the time that follows from their distance.
        foreach (var r in racers) if (r.info.bot && r.finish == 0) r.finish = (int)(t + Math.Max(.2, rules.laps * circuit.Length - r.progress) / 54 * 1000);
        order = racers.OrderBy(r => r.finish > 0 && !r.left ? 0 : r.left ? 2 : 1).ThenBy(r => r.finish > 0 ? r.finish : 0).ThenByDescending(r => r.progress).ToArray(); change = Points(order); lastOrder = order.Where(r => !r.info.bot).Select(r => r.info.id).ToList();
        for (int i = 0; i < order.Length; i++) { var r = order[i]; var a = r.player?.account; if (a == null) continue; a.Races++; if (i == 0 && r.finish > 0) a.Wins++; a.Rating = Math.Clamp(a.Rating + change[i], 100, 9000); lobby.store.Changed(); }
        TellNow(); SendResult(true); Log.Say($"{code} race {number} over: " + string.Join(", ", order.Where(r => !r.info.bot).Select(r => $"{r.info.who.name} P{Array.IndexOf(order, r) + 1} {r.finish / 1000.0:0.000}")));
    }
    Racer[] order; int[] change;

    // Everybody is compared with everybody, as in chess. Rooms with friends give no points, so that nobody collects them there.
    int[] Points(Racer[] o)
    {
        var c = new int[o.Length]; if (!open) return c; for (int i = 0; i < o.Length; i++)
        {
            if (o[i].info.bot) continue; double sum = 0, all = 0; for (int j = 0; j < o.Length; j++) { if (i == j) continue; double weight = o[j].info.bot ? .35 : 1, hope = 1 / (1 + Math.Pow(10, (o[j].info.rating - o[i].info.rating) / 400.0)); sum += weight * ((i < j ? 1 : 0) - hope); all += weight; }
            c[i] = all == 0 ? 0 : (int)Math.Round(44 * sum / all * Math.Min(1, all / 2.4));
        } return c;
    }

    void SendResult(bool last)
    {
        foreach (var p in players)
        {
            w.Reset(); w.Put((byte)FromServer.Result); w.Put(number); w.Put(last); w.Put((ushort)p.account.Rating); w.Put(p.account.Races); w.Put(p.account.Wins); w.Put((byte)order.Length);
            for (int i = 0; i < order.Length; i++) { var r = order[i]; new ResultRow { car = r.car, time = r.left ? 0 : r.finish, best = r.best, change = (short)change[i], rating = (ushort)Math.Clamp(r.info.rating + change[i], 0, 65535), bot = r.info.bot }.Write(w); } p.Send(w);
        }
    }
}
