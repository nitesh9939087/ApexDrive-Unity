using System;
using System.Collections.Generic;
using System.Numerics;
using ApexDrive.Net;
using LiteNetLib;
using LiteNetLib.Utils;

namespace ApexDrive.Server;

/// <summary>
/// The traffic of one open world: the same cars at the same places for everybody in it. The rules of the streets are those of the game (Core/Streets.cs, Core/Town.cs). They are
/// stepped twenty times a second, and each phone is told of the cars that it can see, up to ten times a second of the near ones and less often of the others.
/// </summary>
public sealed class TownLife
{
    /// <summary>ms between two steps; metres up to which a phone hears of a car, and up to which it keeps one that it has.</summary>
    public const int Step = 50; public const float Sees = 260, Keeps = 290;
    readonly Plain plain; readonly Streets streets; public Streets Streets => streets; readonly List<Viewer> eyes = new(); double nextStep, steppedAt; readonly NetDataWriter w = new(), body = new();
    readonly float[] way = new float[Streets.TownCars], turn = new float[Streets.TownCars]; readonly double[] hoots = new double[Streets.TownCars]; readonly int[] born = new int[Streets.TownCars];

    // What one phone has been told: of each car when it was, which vehicle it is, and whether it braked or slid then.
    sealed class Ear { public readonly double[] at = new double[Streets.TownCars]; public readonly int[] has = new int[Streets.TownCars]; public readonly byte[] marks = new byte[Streets.TownCars], bye = new byte[Streets.TownCars]; public double next; }
    readonly Ear[] ears = new Ear[Plains.Most]; readonly List<(float far, int car)> near = new(); static readonly Comparison<(float far, int car)> Nearer = (a, b) => a.far.CompareTo(b.far);

    /// <summary>For the tests and the log: ms of work in all, steps, news of cars.</summary>
    public double spent; public long steps, news;

    public TownLife(Plain plain, OpenMap map, int seed) { this.plain = plain; streets = new Streets(map, seed * 31 + 7, Streets.TownCars) { wantCars = Streets.TownCars, wantSouls = 0 }; for (int i = 0; i < ears.Length; i++) ears[i] = new Ear(); }

    public void Tick(double now)
    {
        if (now < nextStep) return; if (nextStep < now - 400) nextStep = now; long from = System.Diagnostics.Stopwatch.GetTimestamp();
        // At most a few steps at once: after a hole the town goes on from where it was.
        for (int i = 0; i < 4 && now >= nextStep; i++) { nextStep += Step; One(now); }
        steppedAt = now; spent += System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
    }

    void One(double now)
    {
        const float dt = Step / 1000f; eyes.Clear(); streets.Begin(); plain.Look(eyes, streets, now); streets.clock = now / 1000; streets.Step(eyes, dt); steps++; if (streets.hoot != null) hoots[streets.hoot.number] = now + 600;
        foreach (var c in streets.cars)
        {
            if (!c.on) continue; int i = c.number; float a = MathF.Atan2(c.ahead.X, c.ahead.Z); if (born[i] != c.born) { born[i] = c.born; hoots[i] = 0; turn[i] = 0; way[i] = a; continue; }
            float t = Math.Clamp(Walker.Turn(a - way[i]) / dt, -1.5f, 1.5f); way[i] = a; turn[i] = c.loose ? 0 : turn[i] + (t - turn[i]) * .7f;
        }
    }

    /// <summary>The phone in this place has come anew: it knows nothing.</summary>
    public void Fresh(int slot) { var e = ears[slot]; Array.Clear(e.has); Array.Clear(e.bye); Array.Clear(e.at); e.next = 0; }

    TownCar Of(Mover c, double now)
    {
        int i = c.number; var o = new TownCar { number = (byte)i, ride = (byte)Array.IndexOf(Rides.All, c.ride), coat = (byte)c.coat, life = (byte)(c.born & 7), place = c.place, way = way[i], turn = turn[i], speed = c.speed, brakes = c.brake > .5f, loose = c.loose, hoots = now < hoots[i] }; if (!c.loose) return o;
        var v = streets.Slip(i); o.speed = v.Length(); o.slide = o.speed > .05f ? MathF.Atan2(v.X, v.Z) : 0; return o;
    }

    /// <summary>Tells a phone of the cars round it.</summary>
    public void Tell(Player p, int slot, Vector3 at, double now)
    {
        var e = ears[slot]; if (now < e.next) return; e.next = Math.Max(e.next + 95, now - 95); near.Clear(); foreach (var c in streets.cars)
        {
            if (!c.on) continue; float dx = c.place.X - at.X, dz = c.place.Z - at.Z, d = MathF.Sqrt(dx * dx + dz * dz); if (d < (e.has[c.number] == c.born ? Keeps : Sees)) near.Add((e.has[c.number] == c.born ? d - 12 : d, c.number));
        }
        if (near.Count > p.townCars) near.Sort(Nearer); int n = 0, most = Math.Min(near.Count, p.townCars); body.Reset(); for (int k = 0; k < most; k++)
        {
            int i = near[k].car; float d = near[k].far; var c = streets.cars[i]; bool isNew = e.has[i] != c.born; byte marks = (byte)((c.brake > .5f ? 1 : 0) | (c.loose ? 2 : 0) | (c.speed > .3f ? 4 : 0) | (now < hoots[i] ? 8 : 0)); double since = now - e.at[i];
            // At once when it is new or does something else than it did; often while it is near or goes round a corner, hardly ever while it stands.
            int every = d < 60 || c.loose ? 90 : d < 140 && Math.Abs(turn[i]) > .08f ? 90 : d < 120 ? 190 : 390; if (c.speed < .1f && !c.loose) every = 900; e.bye[i] = 0; if (!isNew && marks == e.marks[i] && since < every) continue;
            e.has[i] = c.born; e.marks[i] = marks; e.at[i] = now; Of(c, now).Write(body); n++; news++;
        }
        // What it no longer needs to show is said three times, because one packet may get lost.
        for (int i = 0; i < streets.cars.Length; i++)
        {
            if (e.has[i] != 0 && !Keeping(i, most)) { e.has[i] = 0; e.bye[i] = 3; } if (e.bye[i] == 0) continue; e.bye[i]--; TownCar.WriteGone(body, (byte)i); n++;
        }
        if (n == 0) return; w.Reset(); w.Put((byte)FromServer.Town); w.Put(Plains.Stamp(steppedAt)); w.Put((byte)n); w.Put(body.Data, 0, body.Length); p.Send(w, DeliveryMethod.Unreliable);
    }
    bool Keeping(int car, int most) { for (int k = 0; k < most; k++) if (near[k].car == car) return true; return false; }

    /// <summary>Somebody has run into a car. His phone says how it slides away; it is believed when he was there and fast enough for it. False: that cannot be.</summary>
    public bool Hit(in TownHit h, Vector3 from, float fast, double now)
    {
        if (h.number >= streets.cars.Length) return false; var c = streets.cars[h.number]; if (!c.on || (c.born & 7) != h.life || float.IsNaN(h.x + h.z + h.way + h.speedX + h.speedZ + h.spin)) return false;
        float dx = c.place.X - from.X, dz = c.place.Z - from.Z, ex = h.x - c.place.X, ez = h.z - c.place.Z, v = MathF.Sqrt(h.speedX * h.speedX + h.speedZ * h.speedZ); if (dx * dx + dz * dz > 16 * 16 || v > 3 + fast * 1.25f + c.speed + streets.Slip(h.number).Length()) return false;
        // It stood where he saw it, as long as that is not far from where it is.
        if (ex * ex + ez * ez < 4 * 4) { c.place = new Vector3(h.x, streets.map.Height(h.x, h.z, c.place.Y + 1), h.z); var a = new Vector3(MathF.Sin(h.way), 0, MathF.Cos(h.way)); if (Vector3.Dot(a, c.ahead) > .5f || c.loose) c.ahead = a; }
        streets.Hit(h.number, new Vector3(h.speedX, 0, h.speedZ), h.spin); return true;
    }
}
