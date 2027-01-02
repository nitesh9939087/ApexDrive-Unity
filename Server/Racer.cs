using System;
using System.Collections.Generic;
using System.Numerics;
using ApexDrive.Net;

namespace ApexDrive.Server;

/// <summary>What Unity's Rigidbody does in the game: moves a car by the forces of CarSim.</summary>
public sealed class Body
{
    public readonly CarSim sim; readonly CarSpec spec; Vector3 position, velocity, spin; Quaternion turned;
    public Vector3 Position => position; public Vector3 Velocity { get => velocity; set => velocity = value; }
    public Body(CarSim sim) { this.sim = sim; spec = sim.spec; }

    public void Place(float s, float x, float speed) { sim.Place(s, x, out position, out turned, speed); velocity = Vector3.Transform(Vector3.UnitZ, turned) * speed; spin = Vector3.Zero; }

    public void Step(Controls c, float dt)
    {
        sim.Step(c, position, turned, velocity, spin, dt);
        var middle = position + Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned);
        velocity += (sim.force / spec.mass + new Vector3(0, -9.81f, 0)) * dt;
        var t = Vector3.Transform(sim.torque, Quaternion.Conjugate(turned)); spin += Vector3.Transform(new Vector3(t.X / spec.inertiaPitch, t.Y / spec.inertiaYaw, t.Z / spec.inertiaRoll), turned) * dt; spin *= 1 - .02f * dt;
        float w = spin.Length(); if (w > 12) { spin *= 12 / w; w = 12; }
        middle += velocity * dt; if (w > 1e-6f) turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(spin / w, w * dt) * turned);
        position = middle - Vector3.Transform(new Vector3(0, spec.massY, spec.massZ), turned);
    }
    public bool Broken => float.IsNaN(position.X + position.Y + position.Z + velocity.X) || Math.Abs(position.Y) > 500;
}

/// <summary>The computer at the wheel: keeps the car of a driver going whose phone is away for a moment.</summary>
public sealed class Driver
{
    // The same numbers as in Game.cs, for the heavy car of ARCADE.
    static readonly float[] Skill = { .83f, .89f, .94f, .99f }, Grip = { 1.3f, 1.35f, 1.4f, 1.5f };
    public readonly Body body; public readonly Pilot pilot; public CarSim sim => body.sim; float wait;

    public Driver(Circuit circuit, int car, int number, int level, float share, float wet, float nerve)
    {
        var s = new CarSim(Cars.Online(Cars.Raced(car)), circuit) { helpers = Helpers.Easy, gripScale = Grip[level], wet = wet }; body = new Body(s); pilot = new Pilot(number + 1) { heavy = true, skill = Skill[level] * share, nerve = nerve };
    }

    public void Step(IReadOnlyList<CarSim> all, float dt, bool go)
    {
        var c = pilot.Drive(sim, all, dt, go); if (!go) { c.throttle = 0; c.brake = 1; }
        body.Step(c, dt); if (!go && body.Velocity.LengthSquared() < .3f) body.Velocity = new Vector3(0, body.Velocity.Y, 0);
        if (body.Broken) { float s = float.IsNaN(sim.s) ? 0 : sim.s; body.Place(s, sim.circuit.Line(s), 12); return; }
        // Stuck or turned round: put back on the line, when there is room.
        var h = sim.circuit.Heading(sim.s); float along = MathF.Cos(sim.heading - MathF.Atan2(h.X, h.Z)); wait = go && (pilot.Stuck || along < .2f && sim.forward < 11 || body.Position.Y < sim.circuit.Height(sim.s, 0) - 3) ? wait + dt : 0; if (wait < 1.6f) return;
        foreach (var o in all) if (o != sim && Math.Abs(sim.circuit.Ahead(sim.s, o.s)) < 16) return; body.Place(sim.s, sim.circuit.Line(sim.s), 12); pilot.Free(); wait = 0;
    }
}

/// <summary>One car of a race as the server sees it: who drives it, where it is, its laps and times.</summary>
public sealed class Racer
{
    public const int AwayAfter = 2500;                  // ms without news, then the computer takes the wheel
    /// <summary>person: who started with it; player: the same one, until they leave the race.</summary>
    public readonly byte car; public readonly Starter info; public readonly Player person; public Player player; public Driver driver; public readonly CarSim shadow; readonly Circuit circuit; readonly int laps;
    public CarState state; public double progress; public int done = -1, best, finish; public double lapFrom, heard = double.MinValue; /// <summary>left: given up before the end; gone: the car is no longer on the road.</summary>
    public bool left, gone, moved; bool clean = true; int bad;
    CarState human; double humanProgress; bool hasHuman; readonly Follower seen;

    public Racer(byte car, Starter info, Player player, Track track, Circuit circuit, int laps)
    {
        this.car = car; this.info = info; this.player = person = player; this.circuit = circuit; this.laps = laps; Wire.GridPlace(track, car, out float s, out float x); state = new CarState { time = -60000, s = s, x = x, gear = 1 }; progress = circuit.Ahead(track.line, s); shadow = new CarSim(Cars.Online(Cars.Raced(info.who.car)), circuit) { s = s, x = x }; seen = new Follower(circuit); human = state; humanProgress = progress;
    }

    public int Laps => (int)Math.Floor(progress / circuit.Length);
    public bool Driven => driver == null;

    /// <summary>News from the phone of the driver. False: they cannot be true, and the phone should ask where its car is.</summary>
    public bool Take(CarState n, double now)
    {
        if (!n.Sound || float.IsNaN(n.along + n.aside + n.x) || n.time > now + 400 || n.time < now - 4000) return true; if (hasHuman && n.time <= human.time) return true;
        // Compared with the last true place of this driver, not with where the computer has taken the car since.
        double dt = hasHuman ? (n.time - human.time) / 1000.0 : Math.Max(.05, (n.time - state.time) / 1000.0); float step = circuit.Ahead(human.s, n.s); bool can = n.time < 0 ? Math.Abs(step) < 4 : dt < 20 && step < 12 + 118 * Math.Min(dt, n.time / 1000.0 + .1) && step > -70 - 60 * dt; can &= Math.Abs(n.x) < 32 && Math.Abs(n.along) < 128 && Math.Abs(n.aside) < 90;
        if (!can) { bad++; if (bad < 30) return true; bad = 0; return false; }
        bad = Math.Max(0, bad - 1);
        if (driver != null && n.time >= 0) { driver = null; clean = false; state = human; progress = humanProgress; }
        if (n.time > 0 && n.along > 5) moved = true;
        Move(n, step); human = n; humanProgress = progress; hasHuman = true; heard = now; seen.Take(n, now); return true;
    }

    /// <summary>The next place of the car; a line that was crossed in between gets its exact time.</summary>
    void Move(CarState n, float step)
    {
        double was = progress, from = state.time; progress = was + step; state = n; double L = circuit.Length;
        for (int k = (int)Math.Floor(was / L) + 1; k <= (int)Math.Floor(progress / L); k++) { if (k <= done) continue; double t = from + (k * L - was) / (progress - was) * (n.time - from); Cross(k, t); }
    }
    void Cross(int k, double t)
    {
        done = k; if (k <= 0) { lapFrom = 0; clean = driver == null; return; } int lap = (int)Math.Round(t - lapFrom); lapFrom = t; if (finish > 0) return; LastLap = lap; LastClean = clean && driver == null; if (best == 0 || lap < best) best = lap; if (k >= laps) finish = Math.Max(1, (int)Math.Round(t)); LapDone?.Invoke(this); clean = driver == null;
    }
    public int LastLap; public bool LastClean; public Action<Racer> LapDone;

    /// <summary>The computer takes the wheel where the car is now.</summary>
    public void Take(Driver d, double now) { var at = seen.Has ? seen.At(now) : state; d.body.Place(at.s, Math.Clamp(at.x, -6, 6), now < 0 ? 0 : Math.Max(0, at.along)); driver = d; clean = false; }

    /// <summary>Its driver has left: the car goes off the road, far behind the fence for games that do not know this mark yet.</summary>
    public void TakeAway(double now) { if (gone) return; gone = true; left = finish == 0; driver = null; state = new CarState { time = Math.Max(state.time + 1, (int)now), s = state.s, x = 60, gear = 1 }; }

    public void Drive(IReadOnlyList<CarSim> all, float dt, bool go, double time) { if (driver == null) return; driver.Step(all, dt, go); float step = circuit.Ahead(state.s, driver.sim.s); Move(CarState.Of(driver.sim, driver.body.Position, driver.body.Velocity, (int)time), step); }

    /// <summary>Where the others' computers look for this car.</summary>
    public CarSim Look(double now)
    {
        if (driver != null) return driver.sim; var a = seen.Has ? seen.At(now) : state; shadow.s = a.s; shadow.x = a.x; shadow.forward = a.along; shadow.speed = Math.Abs(a.along); return shadow;
    }
    /// <summary>The driver is back and takes the car from where the computer has brought it.</summary>
    public CarState HandBack(double now) { var s = state; s.time = (int)now; human = s; humanProgress = progress; hasHuman = true; heard = now; bad = 0; seen.Take(s, now); return s; }

    public CarNews News(double now)
    {
        if (!hasHuman && driver == null) state.time = (int)now;
        var m = CarMarks.None; if (finish > 0) m |= CarMarks.Finished; if (gone || driver != null) m |= CarMarks.Away; if (gone) m |= CarMarks.Gone; return new CarNews { car = car, laps = (sbyte)Math.Clamp(Laps, -1, 100), marks = m, state = state };
    }
}
