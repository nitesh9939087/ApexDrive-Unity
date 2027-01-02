using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive.Tests;

/// <summary>What a car does in the open world, in numbers: how it gets going, stops, turns, slides, climbs, lands and hits. Each measurement is one short drive of an OpenRig.</summary>
public static class OpenBench
{
    public const float Deg = 180 / MathF.PI;
    static OpenMap Tar => OpenRig.Field(OpenMap.Cover.Tar);
    static OpenRig On(OpenMap m, int car, float kmh, float x = 0, float z = -600, float way = 0, float wet = 0) => new OpenRig(m, car, wet).Put(x, z, way, kmh / 3.6f);
    static float Turned(float a) { a %= 2 * MathF.PI; return a > MathF.PI ? a - 2 * MathF.PI : a < -MathF.PI ? a + 2 * MathF.PI : a; }
    static float Cruise(OpenRig r, float kmh) => Math.Clamp((kmh - r.KmH) * .12f + .18f, 0, 1);

    /// <summary>Seconds from standing to each of these speeds, NaN where it does not get there.</summary>
    public static float[] Pull(int car, OpenMap.Cover on, float[] to, float slope = 0, float most = 30)
    {
        var r = On(OpenRig.Field(on, slope), car, 0); var got = new float[to.Length]; Array.Fill(got, float.NaN); int k = 0;
        for (float t = 0; t < most && k < to.Length; t += OpenRig.Dt) { r.Step(0, 1, 0); while (k < to.Length && r.KmH >= to[k]) got[k++] = t; } return got;
    }

    /// <summary>Metres from this speed to a stand with the brake held.</summary>
    public static float Stop(int car, OpenMap.Cover on, float kmh, float wet = 0)
    {
        var r = On(OpenRig.Field(on), car, kmh, wet: wet); var from = r.place; for (float t = 0; t < 15 && r.KmH > .5f; t += OpenRig.Dt) r.Step(0, 0, 1); return Flat(r.place - from);
    }
    static float Flat(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);

    /// <summary>The circle with an arrow held: its radius in metres at this speed, how hard it pulls to the side (g), the slide (degrees) and how unevenly it turns (degrees a second, up and down).</summary>
    public static (float radius, float g, float slide, float shake) Circle(int car, float kmh, OpenMap.Cover on = OpenMap.Cover.Tar, float wet = 0)
    {
        var r = On(OpenRig.Field(on), car, kmh, wet: wet); float turned = 0, way = 0, last = r.sim.heading, slide = 0, lo = 9, hi = -9; int n = 0;
        for (float t = 0; t < 5; t += OpenRig.Dt)
        {
            r.Step(1, t < .2f ? .3f : Cruise(r, kmh), 0); float h = r.sim.heading, d = Turned(h - last); last = h; if (t < 2.5f) continue;
            turned += d; way += r.sim.speed * OpenRig.Dt; slide += MathF.Abs(r.sim.slide); n++; lo = Math.Min(lo, r.sim.yawRate); hi = Math.Max(hi, r.sim.yawRate);
        }
        float radius = way / Math.Max(.01f, MathF.Abs(turned)), v = way / (n * OpenRig.Dt); return (radius, v * v / radius / 9.81f, slide / n * Deg, (hi - lo) * Deg);
    }

    /// <summary>How soon the car turns once an arrow goes down: seconds to 50 and 90 % of the turning that a held arrow brings, and how far the nose still swings after the arrow is let go (degrees).</summary>
    public static (float half, float nearly, float after, float over) Answer(int car, float kmh)
    {
        var r = On(Tar, car, kmh); var yaw = new List<float>(); for (float t = 0; t < 1.2f; t += OpenRig.Dt) { r.Step(1, Cruise(r, kmh), 0); yaw.Add(MathF.Abs(r.sim.yawRate)); }
        float top = 0; foreach (var y in yaw) top = Math.Max(top, y); float At(float k) => yaw.FindIndex(y => y >= k * top) * OpenRig.Dt; float from = r.sim.heading, over = 0;
        for (float t = 0; t < 1.5f; t += OpenRig.Dt) { r.Step(0, .25f, 0); over = Math.Max(over, -r.sim.yawRate); } return (At(.5f), At(.9f), Turned(r.sim.heading - from) * Deg, over * Deg);
    }

    /// <summary>A tap to the side and one back: metres to the side, seconds until the car is straight again within a degree and stays so, and the largest slide in it.</summary>
    public static (float side, float calm, float slide) Lane(int car, float kmh, float hold)
    {
        var r = On(Tar, car, kmh); float x = r.place.X, calm = 0, slide = 0; for (float t = 0; t < 4; t += OpenRig.Dt)
        {
            r.Step(t < hold ? 1 : t > hold + .05f && t < hold * 2 + .05f ? -1 : 0, .3f, 0); slide = Math.Max(slide, MathF.Abs(r.sim.slide)); if (MathF.Abs(MathF.Atan2(r.speed.X, r.speed.Z)) * Deg > 1 || MathF.Abs(r.sim.yawRate) > .03f) calm = t;
        }
        return (r.place.X - x, calm, slide * Deg);
    }

    /// <summary>Hand brake and arrow: degrees turned after half a second, one second and when it was let go; km/h then and metres that it took.</summary>
    public static (float half, float one, float end, float kmh, float way) Lever(int car, float kmh, float hold, OpenMap.Cover on = OpenMap.Cover.Tar)
    {
        var r = On(OpenRig.Field(on), car, kmh); var from = r.place; float turned = 0, last = r.sim.heading, half = 0, one = 0; for (float t = 0; t < hold; t += OpenRig.Dt) { r.Step(1, 0, 0, lever: true); turned += Turned(r.sim.heading - last); last = r.sim.heading; if (t < .5f) half = turned; if (t < 1) one = turned; }
        return (half * Deg, one * Deg, turned * Deg, r.KmH, Flat(r.place - from));
    }

    /// <summary>After a hand brake turn the gas: seconds until the car goes where its nose points (within 8 degrees), and how far it swings to the other side.</summary>
    public static (float straight, float over, float kmh) Out(int car, float kmh, float hold)
    {
        var r = On(Tar, car, kmh); for (float t = 0; t < hold; t += OpenRig.Dt) r.Step(1, 0, 0, lever: true); float side = MathF.Sign(r.sim.slide), straight = 0, over = 0;
        for (float t = 0; t < 4; t += OpenRig.Dt) { r.Step(0, 1, 0); float s = r.sim.slide * Deg; if (MathF.Abs(s) > 8) straight = t; if (s * side < 0) over = Math.Max(over, MathF.Abs(s)); } return (straight, over, r.KmH);
    }

    /// <summary>DRIFT switched on, gas and an arrow held for some seconds: the slide that it settles at, how much of it is real drift (seconds), and km/h at the end.</summary>
    public static (float slide, float drifts, float kmh, float back) Drift(int car, float kmh, float secs = 3)
    {
        var r = On(Tar, car, kmh); float sum = 0, drifts = 0; int n = 0; for (float t = 0; t < secs; t += OpenRig.Dt) { r.Step(1, 1, 0, drift: true); if (r.sim.Drifts) drifts += OpenRig.Dt; if (t > secs * .5f) { sum += MathF.Abs(r.sim.slide); n++; } }
        float end = r.KmH, back = 0; for (float t = 0; t < 3; t += OpenRig.Dt) { r.Step(0, 1, 0, drift: true); if (MathF.Abs(r.sim.slide) * Deg > 4) back = t; } return (sum / n * Deg, drifts, end, back);
    }

    /// <summary>A car shaken loose at speed (its nose is put aside by so many degrees): seconds until it drives straight again by itself, and how far it goes over to the other side.</summary>
    public static (float straight, float over) Catch(int car, float kmh, float aside)
    {
        var r = On(Tar, car, kmh); r.turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, aside / Deg) * r.turned); float side = -1, straight = 0, over = 0;
        for (float t = 0; t < 4; t += OpenRig.Dt) { r.Step(0, .4f, 0); float s = r.sim.slide * Deg; if (MathF.Abs(s) > 3) straight = t; if (s * side < 0) over = Math.Max(over, MathF.Abs(s)); } return (straight, over);
    }

    /// <summary>Gas off at this speed: km/h after so many seconds.</summary>
    public static float Coast(int car, OpenMap.Cover on, float kmh, float secs) { var r = On(OpenRig.Field(on), car, kmh); for (float t = 0; t < secs; t += OpenRig.Dt) r.Step(0, 0, 0); return r.KmH; }

    /// <summary>Across uneven ground with a steady foot: how hard the body is shaken up and down (m/s², mean of squares), the share of the time in which a wheel hangs in the air, and the widest lean (degrees).</summary>
    public static (float shake, float air, float lean) Rough(int car, OpenMap.Cover on, float kmh)
    {
        var r = On(OpenRig.Field(on), car, kmh); float sum = 0, lean = 0; int n = 0, air = 0; for (float t = 0; t < 6; t += OpenRig.Dt) { r.Step(0, Cruise(r, kmh), 0); sum += r.lastPush.Y * r.lastPush.Y; n++; for (int i = 0; i < 4; i++) if (!r.sim.wheels[i].grounded) air++; lean = Math.Max(lean, MathF.Acos(Math.Clamp(r.Up.Y, -1, 1))); }
        return (MathF.Sqrt(sum / n), air / (4f * n), lean * Deg);
    }

    /// <summary>On a slope: metres that the car creeps in ten seconds with no foot on anything, and with the brake; way 0: it looks up the slope, 90: along it.</summary>
    public static (float free, float held) Creep(int car, float slope, float way, OpenMap.Cover on = OpenMap.Cover.Tar)
    {
        float One(float brake) { var r = On(OpenRig.Field(on, slope), car, 0, z: 0, way: way); var from = r.place; for (float t = 0; t < 10; t += OpenRig.Dt) r.Step(0, 0, brake); return Flat(r.place - from); } return (One(0), One(1));
    }
    /// <summary>Full gas up a slope from standing: metres after four seconds and the speed after eight; how far it rolls back before it goes.</summary>
    public static (float way, float kmh, float back) Climb(int car, float slope, OpenMap.Cover on = OpenMap.Cover.Tar)
    {
        var r = On(OpenRig.Field(on, slope), car, 0, z: -300); var from = r.place; float way = 0, back = 0; for (float t = 0; t < 8; t += OpenRig.Dt) { r.Step(0, 1, 0); float d = r.place.Z - from.Z; back = Math.Max(back, -d); if (t < 4) way = d; } return (way, r.KmH * MathF.Sign(r.sim.forward), back);
    }
    /// <summary>Down a slope without gas: km/h after five seconds, and metres to a stand from 60 km/h with the brake held.</summary>
    public static (float rolls, float stop) Down(int car, float slope)
    {
        var r = On(OpenRig.Field(OpenMap.Cover.Tar, slope), car, 30, z: 200, way: 180); for (float t = 0; t < 5; t += OpenRig.Dt) r.Step(0, 0, 0); float rolls = r.KmH; r = On(OpenRig.Field(OpenMap.Cover.Tar, slope), car, 60, z: 200, way: 180); var from = r.place; for (float t = 0; t < 15 && r.KmH > .5f; t += OpenRig.Dt) r.Step(0, 0, 1); return (rolls, Flat(r.place - from));
    }

    /// <summary>Standing with no foot on anything: how fast it still moves (mm/s, the largest after a second), how fast it turns and nods (degrees a second).</summary>
    public static (float creep, float turn) Still(int car, OpenMap.Cover on, float way = 0, float slope = 0)
    {
        var r = new OpenRig(OpenRig.Field(on, slope), car).Put(3, 3, way); float creep = 0, turn = 0; for (float t = 0; t < 6; t += OpenRig.Dt) { r.Step(0, 0, 0); if (t > 2) { creep = Math.Max(creep, r.speed.Length()); turn = Math.Max(turn, r.spin.Length()); } } return (creep * 1000, turn * Deg);
    }

    /// <summary>The weight that is seen, degrees: how far the body leans in a bend with an arrow held, dives on the brakes, and squats when it pulls away.</summary>
    public static (float lean, float dive, float squat) Weight(int car)
    {
        float Nod(OpenRig q) => MathF.Asin(Math.Clamp(q.Ahead.Y, -1, 1)) * Deg; float Side(OpenRig q) => MathF.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitX, q.turned).Y, -1, 1)) * Deg; float lean = 0, dive = 0, squat = 0; OpenRig r;
        r = On(Tar, car, 50); float lean0 = Side(r); for (float t = 0; t < 2; t += OpenRig.Dt) { r.Step(1, Cruise(r, 50), 0); lean = Math.Max(lean, MathF.Abs(Side(r) - lean0)); }
        r = On(Tar, car, 80); float nod0 = Nod(r); for (float t = 0; t < 1.5f; t += OpenRig.Dt) { r.Step(0, 0, 1); dive = Math.Max(dive, nod0 - Nod(r)); }
        r = On(Tar, car, 0); nod0 = Nod(r); for (float t = 0; t < 1.5f; t += OpenRig.Dt) { r.Step(0, 1, 0); squat = Math.Max(squat, Nod(r) - nod0); } return (lean, dive, squat);
    }

    /// <summary>Backwards with the right arrow held: km/h, the radius, and whether the tail goes to the right, as in every car.</summary>
    public static (float kmh, float radius, bool right) Back(int car)
    {
        var r = On(Tar, car, 0); for (float t = 0; t < 2; t += OpenRig.Dt) r.Step(0, 0, 0, back: true); float kmh = r.KmH, last = r.sim.heading, turned = 0, way = 0; for (float t = 0; t < 2; t += OpenRig.Dt) { r.Step(1, 0, 0, back: true); turned += Turned(r.sim.heading - last); last = r.sim.heading; way += r.sim.speed * OpenRig.Dt; } return (kmh, way / Math.Max(.01f, MathF.Abs(turned)), turned < 0);
    }

    /// <summary>Into a long wall at an angle with the gas held: km/h just after it and a second later, the angle to the wall then, and how far the car flies off it (metres a second).</summary>
    public static (float after, float later, float angle, float off, float hit) Wall(int car, float kmh, float angle, bool gas = true)
    {
        var map = OpenRig.Field(OpenMap.Cover.Tar, 0, true); float v = kmh / 3.6f, d = 1.2f * v * MathF.Sin(angle / Deg); var r = On(map, car, kmh, x: 10 - d - 1.2f - MathF.Sin(angle / Deg) * 2.2f, z: -300, way: angle); float hit = 0, at = -1, after = 0, off = 0;
        for (float t = 0; t < 6; t += OpenRig.Dt) { r.Step(0, gas ? 1 : 0, 0); if (r.sim.wallHit > hit) { hit = r.sim.wallHit; } if (hit > 0 && at < 0) at = t; if (at >= 0) { off = Math.Max(off, -r.speed.X); if (t < at + .15f) after = r.KmH; if (t > at + 1) break; } }
        return (after, r.KmH, MathF.Atan2(r.Ahead.X, r.Ahead.Z) * Deg, off, hit);
    }

    /// <summary>Straight at a trunk (thin: at a lamp), so many metres beside the middle of the car: km/h a moment after it and a second later, how deep it got into the body, how many posts lie, and the km/h just before.</summary>
    public static (float after, float later, float deep, int down, float before) Pole(int car, float kmh, float aside, bool thin, float gas = .4f)
    {
        var map = OpenRig.Field(OpenMap.Cover.Tar, 0, false, true); var near = new OpenMap.Solid[64]; int n = map.Around(thin ? 0 : 50, 0, thin ? 200 : 20, near); OpenMap.Solid post = default; float least = 1e9f;
        for (int i = 0; i < n; i++) if (!near[i].box && near[i].ax == near[i].bx && near[i].az == near[i].bz && Posts.Breaks(near[i]) == thin && MathF.Abs(near[i].az) < least) { least = MathF.Abs(near[i].az); post = near[i]; }
        var r = On(map, car, kmh, x: post.ax - aside, z: post.az - 25); float after = 0, deep = 0, at = -1, before = kmh; for (float t = 0; t < 6; t += OpenRig.Dt)
        {
            r.Step(0, gas, 0); var d = new Vector3(post.ax, r.place.Y, post.az) - r.place; var q = Vector3.Transform(d, Quaternion.Conjugate(r.turned)); if (at < 0 && q.Z < r.spec.noseZ + .3f) at = t; if (at < 0) before = r.KmH;
            if (r.sim.circuit.posts.count == 0) deep = Math.Max(deep, Math.Min(r.spec.halfWidth - MathF.Abs(q.X), Math.Min(r.spec.noseZ - q.Z, q.Z - r.spec.tailZ)) + post.r); if (at >= 0 && t < at + .15f) after = r.KmH; if (at >= 0 && t > at + 1) break;
        }
        return (after, r.KmH, deep, r.sim.circuit.posts.count, before);
    }

    /// <summary>
    /// Into another car with the gas held. other: its number in the traffic (Rides.All); how: 0 from behind, it drives at 30 km/h; 1 into its side, it stands across; 2 head on, both drive; 3 along its side at ten degrees; 4 the other one runs into our side at this speed while we drive at 50.
    /// Tells our km/h before, just after and a second later, the other one's just after, how far it was turned and moved after 1.5 seconds, and how far we were.
    /// </summary>
    public static (float before, float after, float later, float its, float itsTurn, float itsWay, float turn) Ram(int car, int other, float kmh, int how)
    {
        var ride = Rides.All[other]; float v = kmh / 3.6f; var r = On(Tar, car, how == 4 ? 50 : kmh, z: -300); float gap = .25f; Bump.Box b = new() { half = ride.half, wide = ride.wide, mass = ride.mass, ahead = Vector2.UnitY }; float front = r.place.Z + r.spec.noseZ;
        if (how == 0) { b.at = new(.3f, front + ride.half + gap); b.v = new(0, 30 / 3.6f); } else if (how == 1) { b.ahead = Vector2.UnitX; b.at = new(1.0f, front + ride.wide + gap); } else if (how == 2) { b.ahead = -Vector2.UnitY; b.at = new(.5f, front + ride.half + gap + .2f); b.v = new(0, -40 / 3.6f); }
        else if (how == 3) { b.at = new(r.spec.halfWidth + ride.wide + .3f, r.place.Z + 1); b.v = new(0, v * .9f); r.Put(0, -300, 10, v); } else { b.ahead = -Vector2.UnitX; b.at = new(r.spec.halfWidth + ride.half + gap, r.place.Z + .8f); b.v = new(-v, r.speed.Z); }
        var from = b.at; var looked = b.ahead; float before = r.KmH, after = 0, its = 0, at = -1, own = r.sim.heading, turn = 0; bool touching = false; var had = b.v.Length();
        for (float t = 0; t < 4; t += OpenRig.Dt)
        {
            r.Step(0, .5f, 0); var f = Vector3.Normalize(new Vector3(r.Ahead.X, 0, r.Ahead.Z)); var a = new Bump.Box { at = new(r.place.X, r.place.Z), ahead = new(f.X, f.Z), v = new(r.speed.X, r.speed.Z), half = r.spec.halfLength, wide = r.spec.halfWidth, mass = r.spec.weight, spin = r.spin.Y }; var was = r.speed;
            if (Bump.Hit(ref a, ref b, out float power, out var way, out _, out float deep))
            {
                var now = new Vector3(a.v.X, r.speed.Y, a.v.Y); var spin = new Vector3(r.spin.X, a.spin, r.spin.Z); r.sim.Struck(new Vector3(-way.X, 0, -way.Y), power, !touching, was, ref now, ref spin); r.speed = now; r.spin = spin; touching = true; float share = b.mass / (a.mass + b.mass); r.place -= new Vector3(way.X, 0, way.Y) * (deep * share); b.at += way * (deep * (1 - share)); if (at < 0) at = t;
            }
            else touching = false;
            if (at >= 0) { var w = new Vector3(b.v.X, 0, b.v.Y); float s = b.spin; Bump.Slide(ref w, ref s, new Vector3(b.ahead.X, 0, b.ahead.Y), ride.heavy, OpenRig.Dt); b.v = new(w.X, w.Z); b.spin = s; }
            b.at += b.v * OpenRig.Dt; float c = MathF.Cos(b.spin * OpenRig.Dt), n = MathF.Sin(b.spin * OpenRig.Dt); b.ahead = Vector2.Normalize(new(b.ahead.X * c + b.ahead.Y * n, b.ahead.Y * c - b.ahead.X * n));
            turn = Math.Max(turn, MathF.Abs(Turned(r.sim.heading - own))); if (at >= 0 && t < at + .08f) { after = r.KmH; its = b.v.Length() * 3.6f; } if (at >= 0 && t > at + 1.5f) break;
        }
        return (before, after, r.KmH, its, MathF.Acos(Math.Clamp(Vector2.Dot(looked, b.ahead), -1, 1)) * Deg, (b.at - from).Length(), turn * Deg);
    }

    /// <summary>For a look at a single drive: what happens every tenth of a second.</summary>
    public static Action<OpenRig> Watch;

    /// <summary>Over one of the ramps of the real map at this speed: metres in the air, how hard it comes down, how often the wheels leave the ground again, how far the nose points aside after it, and km/h two seconds later.</summary>
    public static (float far, float thud, int hops, float aside, float kmh, float nod) Jump(int car, float kmh, int ramp = 0)
    {
        var map = OpenRig.Real(); var q = map.ramps[ramp]; float hx = MathF.Sin(q.way), hz = MathF.Cos(q.way); var r = new OpenRig(map, car); float run = 60; r.Put(q.x - hx * run, q.z - hz * run, q.way * Deg, kmh / 3.6f); float thud = 0, far = 0, aside = 0, nod = 0; int hops = 0; bool air = false, landed = false; Vector3 from = default; float land = 0, kept = 0;
        for (float t = 0; t < 9; t += OpenRig.Dt)
        {
            r.Step(0, landed ? 1 : Cruise(r, kmh), 0); Watch?.Invoke(r); bool now = r.sim.airborne; if (now && !air) { if (!landed) from = r.place; else hops++; } if (!now && air && !landed && Flat(r.place - from) > 2) { landed = true; far = Flat(r.place - from); land = t; } if (landed) { thud = Math.Max(thud, Math.Max(r.sim.thud, r.sim.bellyHit)); aside = Math.Max(aside, MathF.Abs(Turned(r.sim.heading - q.way))); nod = Math.Max(nod, MathF.Abs(MathF.Asin(Math.Clamp(r.Ahead.Y, -1, 1)))); if (t > land + 2) { kept = r.KmH; break; } } air = now;
        }
        return (far, thud, hops, aside * Deg, kept, nod * Deg);
    }

    /// <summary>
    /// A corner of the town, 90 degrees from one street into the next, taken by two thumbs: the gas is held so that the speed stays, the arrow goes down at some moment and up when the new street lies ahead.
    /// Tells for how many seconds of moments to turn in the car stays between the houses' pavements (edge: metres from the middle of the street that its sides may reach).
    /// </summary>
    public static (float window, float best, float slide) Corner(int car, float kmh, float edge, bool lift = false)
    {
        // Middle streets of the town: from OAK AVENUE going south into ELM STREET to the east. Worked on a made-up even field, so that only the car counts: a street 8.6 m wide from south to north, another one to the east.
        float window = 0, best = 9, slide = 0; for (float turn = -12; turn < 6; turn += .25f)
        {
            // The own side of the street: 2.1 m right of its middle. To the left, across the other side, is the wide corner; to the right the tight one. Here: the tight one.
            var r = On(Tar, car, kmh, x: 2.1f, z: -40); float worst = -9, most = 0; bool pressed = false, done = false; for (float t = 0; t < 7; t += OpenRig.Dt)
            {
                if (r.place.Z > turn && !pressed) pressed = true; float off = Turned(MathF.PI / 2 - r.sim.heading) * Deg; if (pressed && off < 7) done = true; int side = pressed && !done ? 1 : 0; r.Step(side, pressed && !done && lift ? 0 : Cruise(r, kmh), 0); most = Math.Max(most, MathF.Abs(r.sim.slide) * Deg);
                // Each corner of the body has to be in one of the two streets.
                for (int i = 0; i < 4; i++) { var p = r.place + Vector3.Transform(new Vector3((i & 1) == 0 ? -r.spec.halfWidth : r.spec.halfWidth, 0, i < 2 ? r.spec.noseZ : r.spec.tailZ), r.turned); float a = MathF.Abs(p.X) - edge, b = p.X > -edge ? MathF.Abs(p.Z) - edge : 9; worst = Math.Max(worst, Math.Min(p.Z < edge ? a : 9, b)); } if (r.place.X > 30) break;
            }
            if (worst < 0) { window += .25f / (kmh / 3.6f); if (worst < best) { best = worst; slide = most; } } else if (worst < best) { best = worst; slide = most; }
        }
        return (window, -best, slide);
    }

    /// <summary>
    /// A person with two arrows drives through the real world, from place to place along the roads: he sees everything a fifth of a second late, taps and holds, goes as fast as the next bend allows (push: 1 is somebody who knows the car), brakes before it and gives gas behind it.
    /// Tells the mean speed, for how much of the time a wheel was beside the road, how often he hit something, how often a minute he presses an arrow, and the largest slide.
    /// </summary>
    public static (float kmh, float beside, int hits, float presses, float slide) Drive(int car, Vector2[] through, float push = 1, float most = 400, float late = .2f)
    {
        var map = OpenRig.Real(); var route = new Route(map); var from = through[0]; var r = new OpenRig(map, car); var first = new Vector3(from.X, map.Height(from.X, from.Y), from.Y);
        float way = 0, secs = 0, beside = 0, slide = 0, owed = 0, wait = 0; int presses = 0, hits = 0, side = 0; var seen = new Queue<(Vector3 p, float way, float v, float yaw)>();
        for (int leg = 1; leg < through.Length; leg++)
        {
            var to = new Vector3(through[leg].X, map.Height(through[leg].X, through[leg].Y), through[leg].Y); route.Find(leg == 1 ? first : r.place, to); if (leg == 1) { var d = route.Point(6) - first; r.Put(from.X, from.Y, MathF.Atan2(d.X, d.Z) * Deg); }
            for (float began = secs; secs - began < most; )
            {
                secs += OpenRig.Dt; seen.Enqueue((r.place, r.sim.heading, r.sim.speed, r.sim.yawRate)); if (seen.Count > late / OpenRig.Dt) seen.Dequeue(); var e = seen.Peek(); route.Follow(r.place); if (route.Long < 12) break;
                // The own lane is 2 m right of the line on the map.
                float v = MathF.Max(e.v, 3), see = 5 + v * .5f; Vector3 Lane(float a) { var p = route.Point(a); var q = route.Point(a + 3); var d = q - p; d.Y = 0; if (d.LengthSquared() < .01f) return p; d = Vector3.Normalize(d); return p + new Vector3(d.Z, 0, -d.X) * 2; }
                var goal = Lane(see) - r.place; float off = Turned(MathF.Atan2(goal.X, goal.Z) - r.sim.heading), need = 2 * v * MathF.Sin(Math.Clamp(off, -1.5f, 1.5f)) / see, full = Math.Min(r.spec.arcRound, r.sim.ArcadeGrip(v) * .85f / v); owed = Math.Clamp(owed + (need / full - side) * OpenRig.Dt, -.12f, .12f); wait -= OpenRig.Dt;
                int want = owed > .03f || need > full * .9f ? 1 : owed < -.03f || need < -full * .9f ? -1 : side * (need * side > full * .5f ? 1 : 0); if (want != side && wait <= 0) { if (want != 0) presses++; side = want; wait = .07f; }
                // How fast may he be: he looks at the bends ahead, and how far he can still brake.
                float may = 70, stop = r.sim.ArcadeStop(v) * .55f, far = 30 + v * v / (2 * stop); for (float a = 4; a < far; a += 4)
                {
                    var p = route.Point(a - 4); var q = route.Point(a + 5); var z = route.Point(a + 14); var d0 = q - p; var d1 = z - q; float bend = MathF.Max(1e-3f, MathF.Abs(Turned(MathF.Atan2(d1.X, d1.Z) - MathF.Atan2(d0.X, d0.Z))) / 10), here = 14;
                    for (int k = 0; k < 3; k++) here = MathF.Sqrt(r.sim.ArcadeGrip(here) * .62f * push / bend); may = Math.Min(may, MathF.Sqrt(here * here + 2 * stop * MathF.Max(0, a - 6)));
                }
                float gas = r.sim.speed < may - 1 ? 1 : r.sim.speed < may ? .35f : 0, brake = r.sim.speed > may + 1.5f ? Math.Min(1, (r.sim.speed - may) * .25f) : 0; var was = r.place; float hit = r.sim.wallHit; r.Step(side, gas, brake); Watch?.Invoke(r); way += Flat(r.place - was); if (r.sim.wallHit > 1 && hit <= 1) hits++; slide = Math.Max(slide, MathF.Abs(r.sim.slide) * (r.sim.speed > 6 ? 1 : 0));
                int out_ = 0; for (int i = 0; i < 4; i++) { if (r.sim.wheels[i].surface != Surface.Road) out_++; } if (out_ > 0) beside += OpenRig.Dt;
                if (r.sim.Stuck) return (way / secs * 3.6f, beside / secs, 99, 0, 0);
            }
        }
        return (way / secs * 3.6f, beside / secs, hits, presses / secs * 60, slide * Deg);
    }
    /// <summary>Round the blocks of the town, and out over the pass, along the highway and back on the port road: never back the way one came.</summary>
    public static readonly Vector2[] Town = { new(-190, -100), new(-190, -300), new(-140, -350), new(-91, -310), new(-40, -268), new(8, -230), new(-40, -181), new(-90, -120), new(-150, -52), new(-190, -120), new(-190, -240), new(-140, -271), new(-91, -320), new(-40, -352), new(8, -300), new(8, -120) };
    public static Vector2[] Country { get { var m = OpenRig.Real(); Vector2 P(int road, int row) => new(m.roads[road].x[row], m.roads[road].z[row]); return new[] { P(4, 20), P(4, 400), P(4, 780), new(840, -136), P(2, 30), P(2, 200), P(2, 400) }; } }
}
