using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ApexDrive.Net;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

/// <summary>
/// One open world with up to fifty people. The server drives nothing here: it passes on where the cars are, to each phone only what it can see of them.
/// Close by thirty times a second, up to 180 metres twenty times, up to 400 metres six or seven times, and everybody else as a dot on the map.
/// What it does run is the town (TownLife.cs), and what people do with each other in it: talk, roles and the police (PlainLife.cs), street races (PlainDash.cs), lifts (PlainLift.cs).
/// </summary>
public sealed partial class Plain
{
    sealed partial class Rover
    {
        public Player p; public byte slot; public RoverState s; public bool has; public int version; public double heard, lostAt = -1, nextDots, dueBeat;
        /// <summary>For each other slot: which state this phone has got last, and from when on it may get the next one.</summary>
        public readonly int[] told = new int[Plains.Most]; public readonly double[] next = new double[Plains.Most]; public double quietUntil;
        public byte able => p.able;
        /// <summary>His car where he got out of it, while he walks.</summary>
        public RoverState car; public bool hasCar;
        /// <summary>How fast he was in the last second, and when he was suddenly somewhere else: nobody gets a reward right after that.</summary>
        public float fast; public double jumpedAt = -1e9, cameAt, freshTill;
        public Vector3 Place(double now) { float t = Math.Clamp(Plains.Since(s.time, Plains.Stamp(now)) / 1000f, 0, .4f); return s.place + s.speed * t; }
        public Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, s.turned);
    }
    readonly Lobby lobby; readonly Rover[] slots = new Rover[Plains.Most]; readonly NetDataWriter w = new(), body = new(); readonly List<(float far, Rover o, int every)> seen = new(); double nextBeat;
    /// <summary>So many news of cars and dots have been told, for the tests and the log.</summary>
    public long news, dots; public readonly int number;
    public Plain(Lobby lobby, int number) { this.lobby = lobby; this.number = number; if (lobby.land != null) town = new TownLife(this, lobby.land, number); }
    readonly TownLife town; /// <summary>The cars of the town in this world, null on a server without the map.</summary>
    public TownLife Town => town;

    public int People { get { int n = 0; foreach (var r in slots) if (r != null) n++; return n; } }
    public bool Empty => People == 0; public bool Takes => People < Plains.Most;
    public IEnumerable<Player> Players => slots.Where(r => r != null).Select(r => r.p);
    Rover Of(Player p) { foreach (var r in slots) if (r != null && r.p == p) return r; return null; }
    /// <summary>For tests: where the server sees a car.</summary>
    public Vector3? Where(Player p) => Of(p) is { has: true } r ? r.s.place : null; public byte Slot(Player p) => Of(p).slot;

    // --- Who is here ----------------------------------------------------------------------------------------------
    public void Enter(Player p)
    {
        var r = Of(p); if (r == null) { int at = Array.IndexOf(slots, null); if (at < 0) return; r = slots[at] = new Rover { p = p, slot = (byte)at, cameAt = Clock.Now }; p.world = this; foreach (var o in slots) if (o != null) { o.told[at] = 0; o.next[at] = 0; } One(r, RoamersNews.One); Log.Say($"{p.who.name} drives into world {number}, {People} there"); }
        // Also for a phone that has found the server again: it gets the whole list anew.
        r.lostAt = -1; Array.Clear(r.told); Array.Clear(r.next); r.nextDots = 0; w.Reset(); w.Put((byte)FromServer.Roamers); w.Put((byte)RoamersNews.All); w.Put(r.slot); w.Put((byte)People); foreach (var o in slots) if (o != null) Card(o).Write(w); p.Send(w); Faces(); Tells(r);
    }
    public void Leave(Player p) { var r = Of(p); if (r == null) return; Parts(r); slots[r.slot] = null; p.world = null; One(r, RoamersNews.Gone); Log.Say($"{p.who.name} leaves world {number}, {People} there"); }
    public void Lost(Player p) { if (Of(p) is { } r) { r.lostAt = Clock.Now; EndLift(r, true); } }
    /// <summary>Another name, car or paint: everybody hears of it at once, near or far.</summary>
    public void Changed(Player p) { if (Of(p) is { } r) { One(r, RoamersNews.One); Faces(); } }
    static Roamer Card(Rover r) => new() { slot = r.slot, id = r.p.id, who = r.p.who };
    void One(Rover r, RoamersNews what) { foreach (var o in slots) if (o != null && (o != r || what == RoamersNews.One)) { w.Reset(); w.Put((byte)FromServer.Roamers); w.Put((byte)what); w.Put(o.slot); w.Put((byte)1); Card(r).Write(w); o.p.Send(w); } }
    void Faces() { var all = Players.ToList(); foreach (var p in all) lobby.Photos(p, all); }

    // --- What the phones say --------------------------------------------------------------------------------------
    public void Heard(Player p, RoverState s)
    {
        var r = Of(p); if (r == null || !s.Sound || Math.Abs(s.place.X) > 1190 || Math.Abs(s.place.Z) > 1190) return; double now = Clock.Now; int age = Plains.Since(s.time, Plains.Stamp(now)); if (age < -500 || age > 5000 || r.has && Plains.Since(r.s.time, s.time) <= 0) return; if (r.has) Moved(r, s, now); else r.freshTill = now + 300; r.s = s; r.has = true; r.heard = now; r.version++;
    }
    public void Call(Player p, byte phrase)
    {
        var r = Of(p); if (r == null || phrase >= Plains.Phrases.Length || Clock.Now < r.quietUntil) return; r.quietUntil = Clock.Now + 900; w.Reset(); w.Put((byte)FromServer.Called); w.Put(r.slot); w.Put(phrase); foreach (var o in slots) o?.p.Send(w); if (phrase == Plains.RaceWord) Called(r);
    }

    // --- What each phone hears ------------------------------------------------------------------------------------
    public void Tick()
    {
        double now = Clock.Now; if (now < nextBeat) return; const double beat = 1000.0 / 60; nextBeat = Math.Max(nextBeat + beat, now - beat);
        town?.Tick(now); Life(now);
        for (int i = 0; i < slots.Length; i++) { var r = slots[i]; if (r == null) continue; if (r.lostAt >= 0 && now - Math.Max(r.heard, r.lostAt - Plains.Silent + 1000) > Plains.Silent || r.has && now - r.heard > Plains.Asleep) { var p = r.p; Leave(p); w.Reset(); w.Put((byte)FromServer.Roamers); w.Put((byte)RoamersNews.Gone); w.Put(r.slot); w.Put((byte)1); Card(r).Write(w); p.Send(w); continue; } if (r.p.Online && now >= r.dueBeat) { r.dueBeat = Math.Max(r.dueBeat + Plains.CloseEvery, now - Plains.CloseEvery); Tell(r, now); } }
    }

    void Tell(Rover r, double now)
    {
        if (!r.has) return; seen.Clear(); int moving = 0; var at = r.s.place; bool slim = r.able > 0; float load = 0, first = 0;
        foreach (var o in slots)
        {
            // Who sits in the car of somebody else is seen in that car and not told a second time. Older games do not know that, so he is gone for them until he gets out.
            if (o == null || o == r || !o.has || o.host != null) continue; float dx = o.s.place.X - at.X, dz = o.s.place.Z - at.Z, far = MathF.Sqrt(dx * dx + dz * dz); if (far > Plains.Middle) continue; seen.Add((far, o, 0)); if (far < Plains.Near && !o.s.Still) moving++;
        }
        // In a crowd each car is told a little less often, the nearest ones as often as ever.
        if (moving > Plains.Crowded || seen.Count > 8) seen.Sort(Nearer); int now_ = Plains.Stamp(now), n = 0, rank = 0;
        for (int i = 0; i < seen.Count; i++)
        {
            var (far, o, _) = seen[i]; rank++; int every = far < Plains.Close ? moving > Plains.Crowded && rank > Plains.Crowded ? 50 : Plains.CloseEvery : far < Plains.Near ? moving > Plains.Crowded ? 66 : Plains.NearEvery : Plains.MiddleEvery;
            seen[i] = (far, o, every); float costs = (slim && far > Plains.FullNear ? Plains.Slim : Plains.Full) * 1000f / (o.s.Still ? Math.Max(every, Plains.StillEvery) : every); if (rank > 3) load += costs; else first += costs;
        }
        // And never more than a telephone line carries well: what is too much is taken from all but the three nearest.
        float less = Math.Max(1, load / Math.Max(1000, Plains.Budget - first));
        body.Reset(); thin.Reset(); int thins = 0; for (int i = 0; i < seen.Count; i++)
        {
            var (far, o, every) = seen[i]; if (o.version == r.told[o.slot] || now < r.next[o.slot] - 1) continue; if (i > 2) every = (int)(every * less);
            r.told[o.slot] = o.version; r.next[o.slot] = Math.Max(r.next[o.slot] + every, now - every); news++; int age = Plains.Since(o.s.time, now_);
            if (slim && far > Plains.FullNear && age < 1000) { thin.Put(o.slot); thin.Put((byte)Math.Clamp((age + 2) / 4, 0, 255)); o.s.WriteSlim(thin); if (++thins == Plains.CarsInPacket) { Off(r, FromServer.Near, thin, now_, thins); thins = 0; } continue; }
            body.Put(o.slot); body.Put((ushort)Math.Clamp(age, 0, 65535)); o.s.WriteBody(body); if (++n == Plains.CarsInPacket) { Off(r, FromServer.Rovers, body, now_, n); n = 0; }
        }
        if (n > 0) Off(r, FromServer.Rovers, body, now_, n); if (thins > 0) Off(r, FromServer.Near, thin, now_, thins); if (slim) town?.Tell(r.p, r.slot, r.s.place, now);
        if (now < r.nextDots) return; r.nextDots = now + Plains.DotsEvery; n = 0; body.Reset(); foreach (var o in slots) { if (o == null || o == r || !o.has) continue; float dx = o.s.place.X - at.X, dz = o.s.place.Z - at.Z; if (dx * dx + dz * dz <= Plains.Middle * Plains.Middle) continue; body.Put(o.slot); body.Put((short)(o.s.place.X * 16)); body.Put((short)(o.s.place.Z * 16)); n++; dots++; } if (n == 0) return; w.Reset(); w.Put((byte)FromServer.Dots); w.Put((byte)n); w.Put(body.Data, 0, body.Length); r.p.Send(w, DeliveryMethod.Unreliable);
    }
    static readonly Comparison<(float far, Rover o, int every)> Nearer = (a, b) => a.far.CompareTo(b.far); readonly NetDataWriter thin = new();
    void Off(Rover r, FromServer what, NetDataWriter news, int now, int n) { w.Reset(); w.Put((byte)what); w.Put(now); w.Put((byte)n); w.Put(news.Data, 0, news.Length); news.Reset(); r.p.Send(w, DeliveryMethod.Unreliable); }

    /// <summary>What the town has to know of everybody: who looks at it, and what stands or drives there.</summary>
    internal void Look(List<Viewer> eyes, Streets streets, double now)
    {
        foreach (var r in slots)
        {
            if (r == null || !r.has) continue; var at = r.Place(now); var f = r.Ahead; f.Y = 0; if (f.LengthSquared() > .01f) f = Vector3.Normalize(f);
            // Older games do not see the town, so nothing comes into being for them; but it knows of their cars.
            if (r.able > 0) eyes.Add(new Viewer { place = at, ahead = f, fresh = now < r.freshTill ? 1 : 0 });
            if (r.host != null) continue;
            if (r.s.Walks) streets.Add(new Streets.Thing { x = at.X, z = at.Z, speedX = r.s.speed.X, speedZ = r.s.speed.Z, half = .4f, wide = .4f, person = true }); else Car(r.s, at, r.p.who.car); if (r.s.Walks && r.hasCar) Car(r.car, r.car.place, r.p.who.car);
        }
        void Car(in RoverState s, Vector3 at, int kind) { var c = Cars.Of(kind < Cars.All.Length ? kind : 0); streets.Add(new Streets.Thing { x = at.X, z = at.Z, speedX = s.speed.X, speedZ = s.speed.Z, half = c.half, wide = c.wide }); }
    }
}
