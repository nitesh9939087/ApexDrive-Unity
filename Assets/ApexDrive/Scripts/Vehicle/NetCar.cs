using ApexDrive.Net;
using ParozuDev.PacejkaPhysics.Core;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>The car of somebody else, in a race or in the open world: whoever knows where it is moves it. number: its place on the grid, or in the open world.</summary>
    public abstract class OtherCar { public readonly F1Car car; public readonly byte number; protected OtherCar(F1Car car, byte number) { this.car = car; this.number = number; car.net = this; car.Body.useGravity = false; } /// <summary>One step of the physics.</summary>
        public abstract void Step(float dt); /// <summary>Somebody has touched this car here. For a moment it may be pushed aside.</summary>
        public abstract void Bumped(); }

    /// <summary>
    /// Drives the car of somebody else. The news from the server say where it was a moment ago; Follower guesses where it is
    /// now. The Rigidbody is pulled there by its speed and is never set down hard, so that cars can still touch each other.
    /// </summary>
    public sealed class NetCar : OtherCar
    {
        public CarMarks marks { get; private set; } readonly Follower follow; readonly Circuit circuit; float from, laps, soft; bool there;

        public NetCar(F1Car car, byte number, Circuit circuit) : base(car, number) { this.circuit = circuit; follow = new Follower(circuit); }

        /// <summary>now: ms of the race.</summary>
        public void News(in CarNews n, double now)
        {
            if (!n.state.Sound || follow.Has && n.state.time <= follow.Last.time) return; bool jump = follow.Take(n.state, now); marks = n.marks; laps = n.laps * circuit.Length + circuit.Wrap(n.state.s - F1Car.Line); from = n.state.s; if (jump) there = false;
        }
        public override void Bumped() => soft = .35f;
        public override void Step(float dt)
        {
            double now = Game.I.online.FixedNow; if (!follow.Has) { car.Velocity = Vector3.zero; return; }
            var a = follow.At(now + dt * 1000); a.Pose(circuit, out var p, out var ahead, out var up); var goal = F1Car.V(p); var turned = Quaternion.LookRotation(F1Car.V(ahead), F1Car.V(up)); var h = circuit.Heading(a.s); var way = new Vector3(h.X * a.along + h.Z * a.aside, 0, h.Z * a.along - h.X * a.aside); var body = car.Body; var gap = goal - body.position;
            if (!there || gap.sqrMagnitude > 60) { there = true; car.transform.SetPositionAndRotation(goal, turned); body.position = goal; body.rotation = turned; car.Velocity = way; body.angularVelocity = Vector3.zero; }
            else
            {
                soft = Mathf.Max(0, soft - dt); float pull = soft > 0 ? .06f : 1; car.Velocity = soft > 0 ? way + gap * (pull / dt) : gap / dt;
                (turned * Quaternion.Inverse(body.rotation)).ToAngleAxis(out float angle, out var axis); if (angle > 180) angle -= 360; body.angularVelocity = Mathf.Abs(angle) < .01f || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad * pull / dt);
            }
            Tell(a, now); car.progress = laps + circuit.Ahead(from, a.s);
        }

        // Paint, wheels, sounds, map and the other drivers all look at CarSim: it gets what the news say.
        void Tell(in CarState a, double now)
        {
            var s = car.Sim; float cs = Mathf.Cos(a.yaw), sn = Mathf.Sin(a.yaw); s.s = a.s; s.x = a.x; s.forward = a.along * cs + a.aside * sn; s.sideways = a.aside * cs - a.along * sn; s.speed = Mathf.Sqrt(a.along * a.along + a.aside * a.aside); s.slide = Mathf.Abs(s.forward) > 3 ? Mathf.Atan2(s.sideways, Mathf.Abs(s.forward)) : 0; s.yawRate = a.spin; var h = circuit.Heading(a.s); s.heading = Mathf.Atan2(h.X, h.Z) + a.yaw;
            s.throttle = a.throttle; s.brake = a.brake; s.steerAngle = a.steer; s.boosting = (a.flags & CarFlags.Boost) != 0; s.flapOpen = (a.flags & CarFlags.Flap) != 0; s.reversing = (a.flags & CarFlags.Back) != 0; s.drive.gear = Mathf.Max(1, a.gear); s.drive.engineRpm = Mathf.Clamp(Mathf.Abs(s.forward) / s.spec.radiusRear * Transmission.TotalRatio(s.spec.gearbox, Mathf.Clamp(a.gear, 1, s.spec.gearbox.gears.Length)) * Transmission.RadPerSecToRpm, s.spec.engine.idleRpm, s.spec.engine.limiterRpm * 1.015f);
            bool drift = (a.flags & CarFlags.Drift) != 0, ground = (a.flags & CarFlags.Air) == 0; for (int i = 0; i < 4; i++) { ref var w = ref s.wheels[i]; w.s = circuit.Wrap(a.s + w.mount.Z); w.x = a.x + w.mount.X; w.grounded = ground; w.slipAngle = drift && i > 1 ? s.slide : 0; }
        }
        /// <summary>Seconds since the last news were true.</summary>
        public float Age(double now) => follow.Age(now);
    }
}
