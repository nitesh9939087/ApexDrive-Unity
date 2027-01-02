using System;
using System.Linq;
using ApexDrive.Net;

namespace ApexDrive.Server;

// Lifts: somebody on his feet gets into the car of somebody else, when that one says yes, and out again at any stop.
public sealed partial class Plain
{
    sealed partial class Rover { public Rover host, wants; public double wantsTill; }

    void Lifted(LiftStep step, byte guest, byte host) { w.Reset(); w.Put((byte)FromServer.Lift); w.Put((byte)step); w.Put(guest); w.Put(host); }
    int Guests(Rover host) { int n = 0; foreach (var o in slots) if (o != null && o.host == host) n++; return n; }
    /// <summary>Who stands beside a car that stands, and there is room in it.</summary>
    bool MayLift(Rover guest, Rover host) => guest.has && host.has && guest.s.Walks && guest.host == null && !host.s.Walks && host.host == null && host.able > 0 && host.dash == null && host.Speed < Lifts.Slow && Flat(guest.s.place, host.s.place) < Lifts.Reach && Guests(host) < Lifts.Seats;

    public void Lift(Player p, LiftAsk what, byte slot)
    {
        var r = Of(p); if (r == null) return; var o = slot < slots.Length ? slots[slot] : null; double now = Clock.Now; switch (what)
        {
            case LiftAsk.Ask: if (o == null || o == r || !MayLift(r, o)) { Lifted(LiftStep.No, r.slot, slot); r.p.Send(w); break; } r.wants = o; r.wantsTill = now + Lifts.Answer; Lifted(LiftStep.Asked, r.slot, o.slot); o.p.Send(w); break;
            case LiftAsk.No: if (o == null || o.wants != r) break; o.wants = null; Lifted(LiftStep.No, o.slot, r.slot); o.p.Send(w); break;
            case LiftAsk.Yes: if (o == null || o.wants != r) break; o.wants = null; if (now > o.wantsTill || !MayLift(o, r)) { Lifted(LiftStep.No, o.slot, r.slot); o.p.Send(w); r.p.Send(w); break; } o.host = r; Lifted(LiftStep.In, o.slot, r.slot); Knowing(); Log.Say($"{o.p.who.name} drives with {r.p.who.name}, world {number}"); break;
            case LiftAsk.Out: if (r.host != null && r.host.Speed < Lifts.Slow) EndLift(r, false); break;
        }
    }
    /// <summary>He gets out. host: also those who sit in his own car have to.</summary>
    void EndLift(Rover r, bool host) { r.wants = null; if (r.host != null) { byte with = r.host.slot; r.host = null; Lifted(LiftStep.Out, r.slot, with); Knowing(); } if (host) foreach (var o in slots) if (o != null && o.host == r) EndLift(o, false); }
    // A car without its driver takes nobody along.
    void Lifts_(double now) { foreach (var r in slots) if (r != null && r.host != null && (r.host.s.Walks || slots[r.host.slot] != r.host || !r.host.p.Online)) EndLift(r, false); }
}
