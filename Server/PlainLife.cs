using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ApexDrive.Net;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

// What people are to each other in the open world: they talk, everybody sees who works as what and whom the police want, and officers who are people arrest people.
public sealed partial class Plain
{
    /// <summary>Metres that one hears somebody who only speaks to those around him.</summary>
    public const float Hears = 35;
    sealed partial class Rover
    {
        public Role role; public double dutyAt = -1e9, calmTill; public float held; public Rover by; public double heldTold; public readonly Queue<string> wrote = new();
        public bool Officer => role.badge; /// <summary>How fast he goes, also as a guest in the car of somebody else.</summary>
        public float Speed => host != null ? host.Speed : MathF.Sqrt(s.speed.X * s.speed.X + s.speed.Z * s.speed.Z);
    }
    readonly Dictionary<(string, string), double> arrests = new(), prizes = new(); double nextLaw, nextCare;

    // --- Everybody who knows more than the oldest games --------------------------------------------------------------
    void Knowing(DeliveryMethod how = DeliveryMethod.ReliableOrdered) { foreach (var o in slots) if (o != null && o.able > 0) o.p.Send(w, how); }
    void Word(Rover r, string text) { if (r.able == 0) return; w.Reset(); w.Put((byte)FromServer.Talked); w.Put((byte)Talk.Word); w.Put((byte)255); w.Put(text, Manners.Most + 20); r.p.Send(w); }

    /// <summary>A phone has said what it understands, perhaps only after it has come in.</summary>
    public void Understands(Player p) { if (Of(p) is { } r) Tells(r); }
    // Everything that somebody has to know who comes in, or comes back after a hole in the network.
    void Tells(Rover r)
    {
        town?.Fresh(r.slot); if (r.able == 0) return; w.Reset(); w.Put((byte)FromServer.Duties); int n = slots.Count(o => o != null && !o.role.Equals(default)); w.Put((byte)n); foreach (var o in slots) if (o != null && !o.role.Equals(default)) { w.Put(o.slot); o.role.Write(w); } if (n > 0) r.p.Send(w);
        foreach (var o in slots) if (o?.host != null) { Lifted(LiftStep.In, o.slot, o.host.slot); r.p.Send(w); } if (r.dash != null) SendRoute(r);
    }
    /// <summary>Somebody leaves this world: nothing may hang on him any more.</summary>
    void Parts(Rover r) { EndLift(r, true); EndDash(r, DashWhy.Left); foreach (var o in slots) if (o != null && o.by == r) { o.by = null; o.held = 0; } }

    // Each piece of news of a car: how fast it was, and whether it can have come here from where it was before. Nobody is stopped for that, but he gets no rewards for a while.
    void Moved(Rover r, in RoverState s, double now)
    {
        float dt = Math.Clamp(Plains.Since(r.s.time, s.time) / 1000f, .001f, 10), dx = s.place.X - r.s.place.X, dz = s.place.Z - r.s.place.Z, d = MathF.Sqrt(dx * dx + dz * dz), v = MathF.Sqrt(s.speed.X * s.speed.X + s.speed.Z * s.speed.Z);
        // From the car to his feet he makes a step, and with a lift he goes as fast as the car does.
        float most = s.Walks && r.host == null ? 14 : 125; if (d > 12 + most * dt && d > 3 || v > 130) { r.jumpedAt = now; r.held = 0; if (d > 80) r.freshTill = now + 300; }
        r.fast = Math.Max(Math.Min(v, 110), r.fast * MathF.Exp(-dt * 1.2f)); if (s.Walks && !r.s.Walks) { r.car = r.s; r.car.speed = default; r.car.spin = 0; r.hasCar = true; } else if (!s.Walks) { r.hasCar = false; if (r.host != null) EndLift(r, false); }
    }
    /// <summary>Somebody has run into a car of the town. Six times a second are enough for that.</summary>
    public void Hit(Player p, in TownHit h)
    {
        var r = Of(p); if (r == null || town == null || !r.has) return; double now = Clock.Now; if (now - p.hitsFrom > 1000) { p.hitsFrom = now; p.hits = 0; } if (++p.hits > 8) return; var at = r.s.Walks && r.hasCar ? r.car.place : r.Place(now); if (!town.Hit(h, at, r.fast, now)) refused++;
    }
    /// <summary>For the tests: so many knocks were not believed.</summary>
    public int refused;

    // --- Talk -----------------------------------------------------------------------------------------------------------
    /// <summary>A line that somebody writes, to those around him or to all. It is made fit to be read first, see Manners.</summary>
    public void Write(Player p, Talk where, string raw)
    {
        var r = Of(p); if (r == null || where > Talk.World) return; var t = Manners.Clean(raw); if (t.Length == 0) return; if (!p.lines.Take(Clock.Now)) { Word(r, "NOT SO FAST"); return; }
        r.wrote.Enqueue((where == Talk.Near ? "near: " : "world: ") + t); while (r.wrote.Count > 8) r.wrote.Dequeue(); var at = r.Place(Clock.Now);
        w.Reset(); w.Put((byte)FromServer.Talked); w.Put((byte)where); w.Put(r.slot); w.Put(t, Manners.Most + 20); foreach (var o in slots) { if (o == null || o.able == 0 || where == Talk.Near && o != r && (!o.has || !r.has || Flat(o.s.place, at) > Hears)) continue; o.p.Send(w); }
    }
    static float Flat(Vector3 a, Vector3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }
    /// <summary>Somebody tells the server of somebody else who behaves badly. It is written down with what he wrote last; what follows from that is for the one who keeps the server.</summary>
    public void Report(Player p, byte slot)
    {
        var r = Of(p); if (r == null || slot >= slots.Length || slots[slot] is not { } bad || bad == r) return; double now = Clock.Now; if (now - p.reportsFrom > 600000) { p.reportsFrom = now; p.reports = 0; } if (++p.reports > 5) return; reports++;
        Log.Say($"REPORT world {number}: {p.who.name} ({p.account.Key[..8]}) about {bad.p.who.name} ({bad.p.account.Key[..8]}). {(bad.wrote.Count == 0 ? "Nothing written" : "Last lines: " + string.Join(" | ", bad.wrote))}");
    }
    public int reports;

    // --- Who is what ----------------------------------------------------------------------------------------------------
    /// <summary>A phone says what its person is now: work, stars, siren, level.</summary>
    public void Be(Player p, Role n)
    {
        var r = Of(p); if (r == null) return; var was = r.role; if (n.job != was.job) r.dutyAt = Clock.Now; bool police = n.job == (byte)Job.Police;
        // An officer who is wanted himself is none, and there are only so many of them.
        n.badge = police && n.stars == 0 && (was.badge || slots.Count(o => o != null && o.role.badge) < Force.MostOfficers); if (police && !n.badge && n.stars == 0 && was.job != n.job) Word(r, "ALL PLACES OF THE POLICE ARE TAKEN");
        if (n.stars == 0) { r.held = 0; r.by = null; } if (n.Equals(was)) return; r.role = n; Duties(r);
    }
    void Duties(Rover r) { w.Reset(); w.Put((byte)FromServer.Duties); w.Put((byte)1); w.Put(r.slot); r.role.Write(w); Knowing(); }
    /// <summary>For the tests: what the server takes somebody for.</summary>
    public Role RoleOf(Player p) => Of(p)?.role ?? default;

    /// <summary>What goes on by itself: arrests, races, lifts. Called with every beat.</summary>
    void Life(double now)
    {
        Dashes(now); if (now < nextLaw) return; const int beat = 200; nextLaw = Math.Max(nextLaw + beat, now - beat); foreach (var r in slots) if (r != null && r.role.stars > 0) Law(r, beat, now); Lifts_(now);
        if (now < nextCare) return; nextCare = now + 60000; Forget(arrests, now); Forget(prizes, now);
    }
    static void Forget(Dictionary<(string, string), double> of, double now) { List<(string, string)> old = null; foreach (var (k, at) in of) if (now - at > Force.PairRest) (old ??= new()).Add(k); if (old != null) foreach (var k in old) of.Remove(k); }
    static (string, string) Pair(Rover a, Rover b) { string x = a.p.account.Key, y = b.p.account.Key; return string.CompareOrdinal(x, y) < 0 ? (x, y) : (y, x); }

    // Somebody who is wanted stands still, and an officer is beside him: after four seconds he is arrested. Who drives on is free again twice as quickly.
    void Law(Rover r, float ms, double now)
    {
        Rover best = null; float least = Force.Reach; bool loses = true; if (r.has && now >= r.calmTill && now - r.jumpedAt > Force.JumpRest && r.p.Online) foreach (var o in slots)
        {
            if (o == null || o == r || !o.Officer || !o.has || !o.p.Online || now - o.heard > 3000 || now - o.dutyAt < Force.Settled || now - o.jumpedAt < Force.JumpRest || o.p.account == r.p.account || arrests.TryGetValue(Pair(r, o), out double last) && now - last < Force.PairRest) continue;
            float d = Flat(o.s.place, r.s.place); if (d < Force.Loses) loses = false; if (d < least) { least = d; best = o; }
        }
        float had = r.held; if (best != null && r.Speed < Force.Stands) { r.held += ms / Force.Takes; r.by = best; } else if (loses || r.Speed > Force.Flees) r.held -= 2 * ms / Force.Takes; r.held = Math.Clamp(r.held, 0, 1);
        if (r.held >= 1) { Arrest(r.by, r, now); return; } if (r.by == null || r.held == had && (r.held == 0 || now - r.heldTold < 900)) return; r.heldTold = now;
        // Both see how long it still takes. Lost news are made good by the next ones.
        w.Reset(); w.Put((byte)FromServer.Hold); w.Put(r.by.slot); w.Put(r.slot); w.Put((byte)(r.held * 255)); r.p.Send(w, DeliveryMethod.Sequenced); r.by.p.Send(w, DeliveryMethod.Sequenced); if (r.held == 0) r.by = null;
    }
    void Arrest(Rover officer, Rover r, double now)
    {
        int stars = r.role.stars; arrests[Pair(r, officer)] = now; r.held = 0; r.by = null; r.calmTill = now + Force.Peace; r.role.stars = 0;
        w.Reset(); w.Put((byte)FromServer.Arrest); w.Put(officer.slot); w.Put(r.slot); w.Put((byte)stars); w.Put((ushort)Force.Pay(stars)); Knowing(); Duties(r); Log.Say($"{officer.p.who.name} arrests {r.p.who.name}, {stars} stars, world {number}");
    }
}
