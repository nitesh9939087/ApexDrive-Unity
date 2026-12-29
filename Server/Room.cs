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
    // Only people race here. Open rooms (QUICK RACE) start by themselves as soon as two are there; a moment is left for more of them to come.
    const int TogetherWait = 15000, LateWait = 8000, HurryWait = 4000, ResultStay = 8000, Prepare = 5500, NewTrack = 3000;   // NewTrack: a phone needs longer for a circuit that it has not shown yet
    /// <summary>So long the others may still drive when the first person is through.</summary>
    const int LastCall = 60000;
    /// <summary>So long the computer keeps the car of somebody going whose phone is silent. After that the car is out of the race.</summary>
    public const int AwayMost = 30000;
    /// <summary>So long the last one drives on whom all others have left. (Who does not drive at all: Wire.IdleMost.)</summary>
    const int LastOneStay = 3500;

    public readonly string code; public readonly bool open; public Phase phase { get; private set; } = Phase.Waiting; public Rules rules; public readonly List<Player> players = new(); public Player host;
    readonly Lobby lobby; Circuit circuit; readonly NetDataWriter w = new(); readonly Random dice = new();
    double startsAt, overAt, nextNews, simulated, nextRoom, lastCall, lastOne; byte number; RaceInfo race; Racer[] racers = Array.Empty<Racer>(); readonly List<CarSim> looks = new(), road = new(); bool changed; List<ushort> lastOrder = new();
    static readonly float[] Wet = { 0, 0, 0, 0, 1 };   // the skies of the game: day, sunset, sunrise, night, rain

    public Room(Lobby lobby, string code, bool open, Rules rules) { this.lobby = lobby; this.code = code; this.open = open; this.rules = rules.Checked(); circuit = lobby.circuits[this.rules.track]; }

    public bool Empty => players.Count == 0;
    /// <summary>So many circuits are known to everybody here.</summary>
    int Known => players.Count == 0 ? lobby.circuits.Length : players.Min(p => p.tracks);
    public bool Takes => phase == Phase.Waiting && players.Count < Wire.MostPlayers && (startsAt == 0 || startsAt - Clock.Now > 1500);
    /// <summary>People in this race who still drive or look at its result.</summary>
    public int Racing => phase == Phase.Waiting ? 0 : racers.Count(r => r.player != null);
    public double RaceNow => race == null ? 0 : Clock.Now - race.goAt;
    public IReadOnlyList<Racer> Racers => racers;

    // --- Who is here ------------------------------------------------------------------------------------------
    public void Enter(Player p)
    {
        players.Add(p); p.room = this; p.ready = false; p.idle = false; host ??= p; Hurry(true); Tell(); Log.Say($"{p.who.name} enters {code}, {players.Count} here");
    }

    public void Leave(Player p, Refusal why = Refusal.None)
    {
        if (!players.Remove(p)) return; p.room = null; p.ready = false; foreach (var r in racers) if (r.player == p) { r.player = null; r.TakeAway(RaceNow); } if (host == p) host = players.FirstOrDefault(); Hurry(); if (players.Count == 0) startsAt = 0;
        w.Reset(); w.Put((byte)FromServer.NoRoom); w.Put((byte)why); p.Send(w); Tell(); Log.Say($"{p.who.name} leaves {code}, {players.Count} here");
    }

    /// <summary>All who wait here go over to another open room and race there.</summary>
    public void MoveTo(Room other)
    {
        foreach (var p in players.ToArray()) { bool ready = p.ready; players.Remove(p); other.Enter(p); p.ready = ready; } host = null; startsAt = 0; other.Hurry();
    }

    /// <summary>The clock of an open room. Nobody races alone, so it runs from the second person on: longer when somebody has just come, short when all are ready or the room is full.</summary>
    public void Hurry(bool came = false)
    {
        if (!open || phase != Phase.Waiting) return; double now = Clock.Now; int here = players.Count(p => p.Online); if (here < 2) { startsAt = 0; return; }
        if (here >= Wire.MostPlayers || players.All(p => p.ready || !p.Online)) startsAt = startsAt == 0 ? now + HurryWait : Math.Min(startsAt, now + HurryWait); else if (startsAt == 0) startsAt = now + TogetherWait; else if (came) startsAt = Math.Max(startsAt, now + LateWait);
    }
    /// <summary>The phone of somebody here is silent.</summary>
    public void Lost() { Hurry(); Tell(); }

    /// <summary>Tells everybody in the room how it stands, soon.</summary>
    public void Tell() => changed = true;
    void TellNow()
    {
        changed = false; nextRoom = Clock.Now + 2000; var o = new RoomInfo { code = code, open = open, phase = phase, host = host?.id ?? 0, rules = rules, startsAt = (long)startsAt }; foreach (var p in players) o.members.Add(p.Member); w.Reset(); w.Put((byte)FromServer.Room); o.Write(w); All(); foreach (var p in players) lobby.Photos(p, players);
    }
    void All(DeliveryMethod how = DeliveryMethod.ReliableOrdered) { foreach (var p in players) p.Send(w, how); }

    public void Ready(Player p, bool on) { if (phase != Phase.Waiting) return; p.ready = on; Hurry(); Tell(); }
    public void Change(Player p, Rules r) { if (p != host || open || phase != Phase.Waiting) return; rules = r.Checked(); if (rules.track >= Known) rules.track = 0; Tell(); }
    public Refusal Start(Player p) { if (p != host || open || phase == Phase.Racing) return Refusal.None; Begin(); return Refusal.None; }
    public void Say(Player p, byte phrase) { if (phrase >= Wire.Phrases.Length || Clock.Now < p.quietUntil) return; p.quietUntil = Clock.Now + 900; w.Reset(); w.Put((byte)FromServer.Say); w.Put(p.id); w.Put(phrase); All(); }

    // --- Race -------------------------------------------------------------------------------------------------
    void Begin()
    {
        var here = players.Where(p => p.Online).ToList(); if (here.Count < (open ? 2 : 1)) return; int known = Known; if (open) rules = new Rules { laps = 2, sky = (byte)dice.Next(Wire.Skies), track = Next(known) };
        if (rules.track >= known) rules.track = 0; var track = Tracks.Of(rules.track); circuit = lobby.circuits[rules.track]; number++; if (number == 0) number = 1;
        race = new RaceInfo { race = number, rules = rules, hold = (ushort)dice.Next(350, 1250) }; race.goAt = (long)Clock.Now + Prepare + (here.All(p => (p.driven >> rules.track & 1) == 1) ? 0 : NewTrack) + 5 * RaceInfo.LightEvery + race.hold; foreach (var p in here) p.driven |= 1 << rules.track;
        // Who won last time starts last.
        var grid = here.OrderByDescending(p => { int at = lastOrder.IndexOf(p.id); return at < 0 ? dice.NextDouble() * 6 : at == 0 ? -1 : (double)at; }).ToList(); foreach (var p in grid) race.grid.Add(new Starter { id = p.id, who = p.who, rating = (ushort)p.account.Rating });
        racers = grid.Select((p, i) => new Racer((byte)i, race.grid[i], p, track, circuit, rules.laps) { LapDone = LapDone }).ToArray();
        phase = Phase.Racing; startsAt = 0; simulated = RaceNow; nextNews = 0; lastCall = lastOne = 0; foreach (var p in players) p.ready = false; TellNow(); foreach (var r in racers) if (r.player != null) SendRace(r); Log.Say($"{code} race {number}: {here.Count} people, {rules.laps} laps, {track.id}, sky {rules.sky}");
    }
    // The circuit of a quick race: any at first, then never the same twice in a row.
    bool drivenYet; byte Next(int known) { int t = known < 2 ? 0 : drivenYet ? (rules.track + 1 + dice.Next(known - 1)) % known : dice.Next(known); drivenYet = true; return (byte)t; }
    void SendRace(Racer r) { race.mine = r.car; w.Reset(); w.Put((byte)FromServer.Race); race.Write(w); r.player.Send(w); }
    void SendResume(Racer r) { var s = r.HandBack(RaceNow); w.Reset(); w.Put((byte)FromServer.Resume); w.Put(number); s.Write(w); w.Put((sbyte)Math.Clamp(r.Laps, -1, 100)); r.player.Send(w); }
    Racer Of(Player p) { foreach (var r in racers) if (r.player == p) return r; return null; }

    public void State(Player p, byte which, CarState s) { if (phase == Phase.Waiting || which != number) return; var r = Of(p); if (r == null || r.gone) return; if (!r.Take(s, RaceNow)) SendResume(r); }
    public void Back(Player p, byte which) { var r = Of(p); if (r != null && which == number && phase == Phase.Racing) SendResume(r); }

    /// <summary>The phone of a driver has found the server again.</summary>
    public void Return(Player p) { TellNow(); var r = Of(p); if (r == null || phase == Phase.Waiting) { Hurry(); return; } SendRace(r); if (phase == Phase.Over) SendResult(true); }
    /// <summary>Is this player in a race that still runs?</summary>
    public bool Holds(Player p) => phase != Phase.Waiting && Of(p) != null;

    void TakeWheel(Racer r) { var d = new Driver(circuit, r.info.who.car, 40 + r.car, 1, .93f, Wet[rules.sky], .3f); r.Take(d, RaceNow); }

    void LapDone(Racer r)
    {
        if (r.player != null && r.LastClean && r.LastLap > circuit.Length * 11.4f) lobby.store.Lap(r.player.account, rules.track, rules.sky, r.LastLap); if (r.finish == 0) return;
        w.Reset(); w.Put((byte)FromServer.Finished); w.Put(number); w.Put(r.car); w.Put(r.finish); w.Put(r.best); All(); if (lastCall == 0) lastCall = RaceNow + LastCall * Math.Max(1, rules.laps * .5);
    }

    /// <summary>Called some hundred times a second.</summary>
    public void Tick()
    {
        double now = Clock.Now; if (changed || players.Count > 0 && now > nextRoom && phase == Phase.Waiting) TellNow();
        if (phase == Phase.Waiting) { if (startsAt > 0 && now >= startsAt) { startsAt = 0; Begin(); } return; }
        double t = RaceNow; if (phase == Phase.Racing || now < overAt)
        {
            foreach (var r in racers)
            {
                double silent = t - Math.Max(r.heard, 0); if (r.gone || t <= 0 || silent <= Racer.AwayAfter) continue;
                // A hole in the network: the computer keeps the car going until its driver is back, but not for the whole race. Who is through already and gone back to the room needs no car.
                if (r.finish > 0) r.TakeAway(t); else if (silent > AwayMost) { Log.Say($"{code}: {r.info.who.name} is away for too long"); Leave(r.player, Refusal.Away); } else if (r.driver == null) { TakeWheel(r); Log.Say($"{code}: the computer drives for {r.info.who.name}"); }
            }
            if (open && phase == Phase.Racing && t > Wire.IdleMost) foreach (var r in racers) if (r.player != null && !r.moved && r.finish == 0) Leave(r.player, Refusal.Idle);
            // The computer drives in steps of a hundredth of a second, like the game.
            if (t - simulated > 400) simulated = t - 400; if (t - simulated >= 10) { looks.Clear(); road.Clear(); foreach (var r in racers) { var look = r.Look(t); looks.Add(look); if (!r.gone) road.Add(look); } while (t - simulated >= 10) { simulated += 10; foreach (var r in racers) { if (r.driver == null) continue; r.Drive(road, .01f, simulated > 0, simulated); } Apart(); } }
            if (t >= nextNews) { nextNews = Math.Max(nextNews + 1000.0 / Wire.Beat, t); News(t); }
        }
        if (phase == Phase.Racing)
        {
            bool waits = false; foreach (var r in racers) if (r.player != null && r.finish == 0) waits = true;
            // All others have given up a quick race: the last one has won it and need not drive alone.
            if (open && t > 0 && waits && racers.Length > 1 && racers.Count(r => !r.left) == 1) { if (lastOne == 0) lastOne = t; else if (t > lastOne + LastOneStay) { foreach (var r in racers) if (!r.left) r.finish = (int)t; waits = false; } }
            if (!waits || lastCall > 0 && t > lastCall || t > rules.laps * 260000.0 + 60000) End();
        }
        else if (now >= overAt) { foreach (var p in players.ToArray()) if (open && p.idle) Leave(p, Refusal.Idle); racers = Array.Empty<Racer>(); phase = Phase.Waiting; race = null; startsAt = 0; Hurry(); Tell(); }
    }

    // Every phone hears of the cars near it with each beat, of those far away less often, and never of its own.
    int beat; CarNews[] news = Array.Empty<CarNews>();
    void News(double t)
    {
        beat++; if (news.Length != racers.Length) news = new CarNews[racers.Length]; for (int i = 0; i < racers.Length; i++) news[i] = racers[i].News(t);
        foreach (var to in racers)
        {
            if (to.player == null || !to.player.Online) continue; int n = 0; w.Reset(); w.Put((byte)FromServer.Cars); w.Put(number); w.Put((int)t); int at = w.Length; w.Put((byte)0);
            for (int i = 0; i < racers.Length; i++) { if (racers[i] == to) continue; int every = (news[i].marks & CarMarks.Gone) != 0 ? 15 : Wire.Every(circuit.Ahead(news[to.car].state.s, news[i].state.s)); if ((beat + i) % every != 0) continue; news[i].Write(w, (int)t); n++; }
            if (n == 0) continue; w.Data[at] = (byte)n; to.player.Send(w, DeliveryMethod.Sequenced);
        }
    }

    // Cars that would stand in each other: a computer gives way to the side, and who drives into the back of another loses speed.
    void Apart()
    {
        for (int i = 0; i < racers.Length; i++) for (int j = i + 1; j < racers.Length; j++)
        {
            var a = racers[i]; var b = racers[j]; if (a.gone || b.gone || a.driver == null && b.driver == null) continue; var p = looks[i]; var q = looks[j]; float ds = circuit.Ahead(p.s, q.s), dx = q.x - p.x; if (Math.Abs(ds) > 5.3f || Math.Abs(dx) > 1.95f) continue; float over = 1.95f - Math.Abs(dx), side = dx >= 0 ? 1 : -1;
            var h = circuit.Heading(p.s); var right = new System.Numerics.Vector3(h.Z, 0, -h.X); float push = over * 14 * .01f * 9; if (a.driver != null) a.driver.body.Velocity -= right * (side * push); if (b.driver != null) b.driver.body.Velocity += right * (side * push); if (Math.Abs(dx) > 1.3f || Math.Abs(ds) < 3.6f) continue;
            var back = ds > 0 ? a : b; float quick = (ds > 0 ? p.forward - q.forward : q.forward - p.forward); if (quick > 0 && back.driver != null) back.driver.body.Velocity -= h * Math.Min(quick, 1.2f); 
        }
    }

    // --- Result -----------------------------------------------------------------------------------------------
    void End()
    {
        phase = Phase.Over; overAt = Clock.Now + ResultStay; startsAt = overAt; double t = RaceNow; foreach (var r in racers) if (r.player != null && !r.moved) r.player.idle = true;
        // Who gave up comes last, and pays for it like for a lost race.
        order = racers.OrderBy(r => r.finish > 0 ? 0 : r.left ? 2 : 1).ThenBy(r => r.finish).ThenByDescending(r => r.progress).ToArray(); change = Points(order); lastOrder = order.Select(r => r.info.id).ToList();
        // Somebody can be in it with two phones: nobody wins against themselves.
        foreach (var a in order.Select(r => r.person.account).Distinct()) a.Races++;
        for (int i = 0; i < order.Length; i++) { var r = order[i]; var a = r.person.account; if (i == 0 && r.finish > 0 && order.Any(o => o.person.account != a)) a.Wins++; a.Rating = Math.Clamp(a.Rating + change[i], 100, 9000); }
        lobby.store.Changed(); TellNow(); SendResult(true); foreach (var r in order) if (r.player == null) { w.Reset(); w.Put((byte)FromServer.Score); Score(r.person); r.person.Send(w); }
        Log.Say($"{code} race {number} over: " + string.Join(", ", order.Select((r, i) => $"{r.info.who.name} P{i + 1} {r.finish / 1000.0:0.000}")));
    }
    Racer[] order; int[] change; void Score(Player p) { w.Put((ushort)p.account.Rating); w.Put(p.account.Races); w.Put(p.account.Wins); }

    // Everybody is compared with everybody, as in chess. Rooms with friends give no points, so that nobody collects them there.
    int[] Points(Racer[] o)
    {
        var c = new int[o.Length]; int others = o.Length - 1; if (!open || others == 0) return c; for (int i = 0; i < o.Length; i++)
        {
            double sum = 0; for (int j = 0; j < o.Length; j++) if (o[i].person.account != o[j].person.account) sum += (i < j ? 1 : 0) - 1 / (1 + Math.Pow(10, (o[j].info.rating - o[i].info.rating) / 400.0));
            c[i] = (int)Math.Round(44 * sum / others * Math.Min(1, (others + 1) / 3.0));      // a duel says less than a full grid
        } return c;
    }

    void SendResult(bool last)
    {
        foreach (var p in players)
        {
            w.Reset(); w.Put((byte)FromServer.Result); w.Put(number); w.Put(last); Score(p); w.Put((byte)order.Length);
            for (int i = 0; i < order.Length; i++) { var r = order[i]; new ResultRow { car = r.car, time = r.finish, best = r.best, change = (short)change[i], rating = (ushort)Math.Clamp(r.info.rating + change[i], 0, 65535) }.Write(w); } p.Send(w);
        }
    }
}
