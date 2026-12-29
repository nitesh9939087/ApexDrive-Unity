using ApexDrive.Net;
using ParozuDev.PacejkaPhysics.Core;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The car of somebody else in the open world. The news say where it was a moment ago; RoverFollower guesses where it is now, on the ground of the map.
    /// The Rigidbody is pulled there by its speed, so that cars still touch each other. A car that comes out of nothing on top of the own one can be driven through until both are apart.
    /// </summary>
    public sealed class OpenCar : OtherCar
    {
        public readonly RoverFollower follow; readonly OpenMap map; readonly OpenOnline on; readonly Collider[] boxes; float soft; bool there, solid = true; int beat;

        public OpenCar(F1Car car, byte number, RoverFollower follow, OpenMap map, OpenOnline on) : base(car, number) { this.follow = follow; this.map = map; this.on = on; boxes = car.GetComponents<Collider>(); Ghost(); }
        public override void Bumped() => soft = .35f;
        /// <summary>It has jumped to another place, or the own car has.</summary>
        public void Ghost() { if (!solid) return; solid = false; foreach (var b in boxes) b.enabled = false; }
        public void Jumped() { there = false; Ghost(); }

        public override void Step(float dt)
        {
            if (!follow.Has) { car.Velocity = Vector3.zero; return; } double now = on.FixedNow; var a = follow.At(now + dt * 1000); var goal = F1Car.V(a.place); var q = a.turned; var turned = new Quaternion(q.X, q.Y, q.Z, q.W); var way = F1Car.V(a.speed); var body = car.Body; var gap = goal - body.position; var me = F1Car.Player; float d = me ? (me.Body.position - goal).sqrMagnitude : 1e9f;
            if (!solid && d > 6.5f * 6.5f) { solid = true; foreach (var b in boxes) b.enabled = true; }
            if (!there || gap.sqrMagnitude > 90) { there = true; car.transform.SetPositionAndRotation(goal, turned); body.position = goal; body.rotation = turned; car.Velocity = way; body.angularVelocity = Vector3.zero; }
            else
            {
                soft = Mathf.Max(0, soft - dt); float pull = soft > 0 ? .06f : 1; car.Velocity = soft > 0 ? way + gap * (pull / dt) : gap / dt;
                (turned * Quaternion.Inverse(body.rotation)).ToAngleAxis(out float angle, out var axis); if (angle > 180) angle -= 360; body.angularVelocity = Mathf.Abs(angle) < .01f || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad * pull / dt);
            }
            Tell(a, d);
        }

        // Paint, wheels, dust and voices look at CarSim: it gets what the news say.
        void Tell(in RoverState a, float d)
        {
            var s = car.Sim; var f = car.transform.forward; var r = car.transform.right; s.s = a.place.Z + OpenMap.Half; s.x = a.place.X; s.forward = a.speed.X * f.x + a.speed.Y * f.y + a.speed.Z * f.z; s.sideways = a.speed.X * r.x + a.speed.Y * r.y + a.speed.Z * r.z; s.speed = a.speed.Length(); s.slide = Mathf.Abs(s.forward) > 3 ? Mathf.Atan2(s.sideways, Mathf.Abs(s.forward)) : 0; s.yawRate = a.spin; s.heading = Mathf.Atan2(f.x, f.z);
            s.throttle = a.throttle; s.brake = a.brake; s.steerAngle = a.steer; s.boosting = (a.flags & CarFlags.Boost) != 0; s.reversing = (a.flags & CarFlags.Back) != 0; s.drive.gear = Mathf.Max(1, a.gear); s.drive.engineRpm = Mathf.Clamp(Mathf.Abs(s.forward) / s.spec.radiusRear * Transmission.TotalRatio(s.spec.gearbox, Mathf.Clamp(a.gear, 1, s.spec.gearbox.gears.Length)) * Transmission.RadPerSecToRpm, s.spec.engine.idleRpm, s.spec.engine.limiterRpm * 1.015f);
            car.show = new CarShow(a.show); bool drift = (a.flags & CarFlags.Drift) != 0, down = a.OnGround, look = (beat++ + number) % 12 == 0 && d < 90 * 90; for (int i = 0; i < 4; i++) { ref var w = ref s.wheels[i]; var at = car.transform.position + r * w.mount.X + f * w.mount.Z; w.s = at.z + OpenMap.Half; w.x = at.x; w.grounded = down; w.slipAngle = drift && i > 1 ? s.slide : 0; if (look) { w.surface = map.On(at.x, at.z, at.y + .5f); s.wade[i] = map.Deep(at.x, at.z, at.y - .05f); } }
        }
    }
}
