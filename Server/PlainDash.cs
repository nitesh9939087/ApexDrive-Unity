using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ApexDrive.Net;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

// Street races between two people who have met: one says RACE?, the other one says yes, the server draws up a way over the roads, counts down and says who was first.
public sealed partial class Plain
{
    sealed partial class Rover { public Race dash; public Rover askedBy; public double askedTill; public int gate; public double through; public Vector3 dashAt; public int dashTime; }
    sealed class Race { public Rover a, b; public Dash way; public double goAt, closeAt; public Rover Other(Rover r) => r == a ? b : a; }
    readonly List<Race> dashes = new(); readonly Random dice = new();
    /// <summary>For the tests: the races that are running, as the gates that both have behind them.</summary>
    public IEnumerable<(int a, int b)> Running => dashes.Select(d => (d.a.gate, d.b.gate));

    void Send(Rover r, in DashNews n, List<Dash.Gate> gates = null) { if (r.able == 0) return; w.Reset(); w.Put((byte)FromServer.Dash); n.Write(w, gates); r.p.Send(w); }
    void No(Rover r, Rover other, DashWhy why) => Send(r, new DashNews { step = DashStep.No, who = r.slot, other = other?.slot ?? 255, why = why });
    static bool Drives(Rover r) => r.has && !r.s.Walks && r.host == null;

    /// <summary>The word RACE? is a question to the nearest one who could race too.</summary>
    void Called(Rover r)
    {
        if (r.able == 0 || r.dash != null || !Drives(r)) return; Rover best = null; float least = DashNews.Meet; foreach (var o in slots) { if (o == null || o == r || o.able == 0 || o.dash != null || !Drives(o) || !o.p.Online) continue; float d = Flat(o.s.place, r.s.place); if (d < least) { least = d; best = o; } } if (best != null) Ask(r, best);
    }
    void Ask(Rover r, Rover o) { double now = Clock.Now; if (o.askedBy != null && now < o.askedTill && o.askedBy != r) { No(r, o, DashWhy.Busy); return; } o.askedBy = r; o.askedTill = now + DashNews.Answer; Send(o, new DashNews { step = DashStep.Asked, who = r.slot, other = o.slot }); }

    public void Dash(Player p, DashAsk what, byte slot)
    {
        var r = Of(p); if (r == null) return; var o = slot < slots.Length ? slots[slot] : null; double now = Clock.Now; switch (what)
        {
            case DashAsk.Ask:
                if (o == null || o == r) break; if (o.able == 0 || o.dash != null || r.dash != null) { No(r, o, DashWhy.Busy); break; } if (!Drives(r) || !Drives(o)) { No(r, o, DashWhy.NoCar); break; } if (Flat(o.s.place, r.s.place) > DashNews.Meet) { No(r, o, DashWhy.TooFar); break; } Ask(r, o); break;
            case DashAsk.No: if (r.askedBy != null && now < r.askedTill) No(r.askedBy, r, DashWhy.SaidNo); r.askedBy = null; break;
            case DashAsk.Yes:
            {
                o = r.askedBy; r.askedBy = null; if (o == null || now > r.askedTill || slots[o.slot] != o) { No(r, o, DashWhy.Left); break; } if (o.dash != null || r.dash != null) { No(r, o, DashWhy.Busy); break; } if (!Drives(r) || !Drives(o)) { No(r, o, DashWhy.NoCar); No(o, r, DashWhy.NoCar); break; } if (Flat(o.s.place, r.s.place) > DashNews.Meet * 2) { No(r, o, DashWhy.TooFar); No(o, r, DashWhy.TooFar); break; }
                var way = lobby.land == null ? null : ApexDrive.Dash.Make(lobby.land, (o.s.place + r.s.place) / 2, o.Ahead, dice.Next(100000)); if (way == null) { No(r, o, DashWhy.NoRoad); No(o, r, DashWhy.NoRoad); break; }
                var race = new Race { a = o, b = r, way = way, goAt = now + DashNews.Countdown }; dashes.Add(race); foreach (var q in new[] { o, r }) { q.dash = race; q.gate = 0; q.through = 0; q.askedBy = null; q.dashAt = q.s.place; q.dashTime = q.s.time; SendRoute(q); } Log.Say($"{o.p.who.name} and {r.p.who.name} race over {way.Long:0} m, world {number}"); break;
            }
            case DashAsk.Leave: EndDash(r, DashWhy.Left); break;
        }
    }
    void SendRoute(Rover r) { var d = r.dash; Send(r, new DashNews { step = DashStep.Route, who = d.a.slot, other = d.b.slot, goAt = d.goAt }, d.way.gates); foreach (var q in new[] { d.a, d.b }) if (q.gate > 0) Send(r, new DashNews { step = DashStep.Gate, who = q.slot, other = d.Other(q).slot, gate = (byte)q.gate, ms = (int)q.through }); }

    // Somebody gives up, goes away or was suddenly somewhere else: the other one has won.
    void EndDash(Rover r, DashWhy why) { if (r.askedBy != null) r.askedBy = null; foreach (var o in slots) if (o != null && o.askedBy == r) o.askedBy = null; if (r.dash is { } d) Over(d, d.Other(r), why, Clock.Now); }
    void Over(Race d, Rover won, DashWhy why, double now)
    {
        dashes.Remove(d); int ms = won == null ? 0 : won.through > 0 && why == DashWhy.None ? (int)won.through : 0, prize = 0; var pair = Pair(d.a, d.b);
        // The prize is a small one, it comes from the game and not from the other one, and two friends cannot collect it over and over.
        if (won != null && (why == DashWhy.None || won.gate * 2 >= d.way.gates.Count) && now - won.jumpedAt > now - d.goAt && d.a.p.account != d.b.p.account && !(prizes.TryGetValue(pair, out double last) && now - last < Force.PairRest)) { prize = DashNews.Prize; prizes[pair] = now; }
        foreach (var q in new[] { d.a, d.b }) { q.dash = null; if (slots[q.slot] == q) Send(q, new DashNews { step = DashStep.Over, who = won?.slot ?? 255, other = won == null ? (byte)255 : d.Other(won).slot, why = why, ms = ms, prize = (ushort)(q == won ? prize : 0) }); }
    }

    void Dashes(double now)
    {
        for (int i = dashes.Count - 1; i >= 0; i--)
        {
            var d = dashes[i]; foreach (var r in new[] { d.a, d.b })
            {
                if (r.dash == null || !r.has || r.s.time == r.dashTime) continue; var was = r.dashAt; int wasTime = r.dashTime; r.dashAt = r.s.place; r.dashTime = r.s.time; if (now < d.goAt) continue; if (r.jumpedAt > d.goAt) { Over(d, d.Other(r), DashWhy.Jumped, now); break; } if (r.s.Walks) { if (now - r.heard < 1000 && now > d.goAt + 3000) { Over(d, d.Other(r), DashWhy.NoCar, now); break; } continue; }
                while (r.gate < d.way.gates.Count && ApexDrive.Dash.Through(d.way.gates[r.gate], was, r.s.place, out float part))
                {
                    // The time comes from the phone's own news: who has the slower line does not lose by it.
                    r.gate++; double at = now - Plains.Since(wasTime, Plains.Stamp(now)) + (double)Plains.Since(wasTime, r.s.time) * part; r.through = Math.Max(1, at - d.goAt); foreach (var q in new[] { d.a, d.b }) Send(q, new DashNews { step = DashStep.Gate, who = r.slot, other = d.Other(r).slot, gate = (byte)r.gate, ms = (int)r.through }); if (r.gate == d.way.gates.Count && d.closeAt == 0) d.closeAt = now + 700;
                }
            }
            if (!dashes.Contains(d)) continue; int last = d.way.gates.Count; bool a = d.a.gate == last, b = d.b.gate == last; if (a && b) Over(d, d.a.through <= d.b.through ? d.a : d.b, DashWhy.None, now); else if (d.closeAt > 0 && now > d.closeAt) Over(d, a ? d.a : d.b, DashWhy.None, now); else if (now > d.goAt + DashNews.Longest) Over(d, null, DashWhy.TimeUp, now);
        }
    }
}
