using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The handling of Arcade Car Physics by Sergey Makeev (github.com/SergeyMakeev/ArcadeCarPhysics, MIT licence), made for games like GTA:
    /// every wheel takes away a part of its slip to the side in each step, the front wheels turn less the faster the car goes, the handbrake
    /// and hard braking make the tyres slippery for a while, and in the air the car keeps itself level. Ported to this car: his numbers
    /// per step became numbers per second, the pull has a limit, springs, engine and gears are those of CarSim, and a finger moves the wheel.
    /// </summary>
    public sealed partial class CarSim
    {
        float slipFlight, slipBrake, slipHand, coast, arcLean; bool wasBrake; public bool airborne { get; private set; } public float airTime { get; private set; }
        public bool Arcade => helpers.arcade > 0;
        void ArcadeFresh() { slipFlight = slipBrake = slipHand = coast = 0; wasBrake = airborne = noseIn = false; airTime = pinned = freeing = 0; }

        // His smoother step of how much of the handbrake still acts.
        float HandLeft() { float x = Math.Clamp(slipHand / spec.arcHandTime, 0, 1); return x * x * x * (x * (x * 6 - 15) + 10); }

        /// <summary>Hardest pull to the side at this speed, m/s².</summary>
        public float ArcadeGrip(float v) => Mix(spec.arcSlow, spec.arcFast, Math.Clamp((v - 20) / 60, 0, 1)) * spec.easyMore * (1 - .2f * wet);
        /// <summary>Most that the front wheels turn at this speed, radians.</summary>
        public float ArcadeLock(float v)
        {
            v = Math.Max(Math.Abs(v), 1) * Math.Clamp(.4f + (1 - HandLeft()) * .6f, 0, 1); float his = Mix(spec.mechanicalLock, spec.arcLockFast, MathF.Pow(Math.Clamp(v / 55, 0, 1), .55f)), grip = MathF.Atan(spec.Wheelbase * ArcadeGrip(v) * .93f / (v * v)); return Math.Min(his, grip);
        }

        /// <summary>
        /// What the wheel asks for on the circuit, 1/metres, for a car that goes this way now: so many metres per second to the side of the road for every place of the thumb,
        /// half the wheel is half of it at any speed, and let go, the car runs along with the road again.
        /// </summary>
        float RoadBend(float way, float v, out float off)
        {
            float at = circuit.Wrap(s + v * .06f); var h = circuit.Heading(s); off = Turned(way - MathF.Atan2(h.X, h.Z)); v = Math.Max(v, 5);
            // Near a wall only as much as there is room; a car that hangs across the road needs more of it.
            float aside = steerWant * Mix(spec.arcAsideSlow, spec.arcAsideFast, Math.Clamp((v - 25) / 55, 0, 1)), room = (aside > 0 ? circuit.WallRight(at) - x : circuit.WallLeft(at) + x) - spec.halfWidth - .2f - Math.Min(1.3f, Math.Abs(slide) * 2.4f), may = Math.Max(.6f, room * spec.arcRoom); aside = Math.Clamp(aside, -may, may);
            return circuit.Bend(at) * spec.arcShare + (Math.Clamp(aside / v, -.5f, .5f) - off) * spec.arcQuick / v;
        }

        void ArcadeSteer(Controls c, float dt)
        {
            float v = Math.Abs(forward), most = ArcadeLock(forward), want = Math.Clamp(c.steer, -1, 1); steerWant = want; want *= most;
            // On the circuit the wheel says how far the nose stands against the road. The road is worth a part of the bend; a car that stands across it is steered as anywhere else.
            bool road = city == null && v > 8; if (road)
            {
                float bend = RoadBend(heading, v, out float off), with = helpers.arcade * Math.Clamp((.95f - Math.Abs(off)) * 2.8f, 0, 1) * Math.Clamp((v - 8) * .25f, 0, 1) * (1 - HandLeft()); want += (Math.Clamp(MathF.Atan(spec.Wheelbase * bend), -most, most) - want) * with;
            }
            else if (city != null && Math.Abs(steerWant) < .04f && v > 9 && slipHand <= 0) { city.Lane(position0.X, position0.Z, heading, out _, out float along); float e = Turned(along - heading); if (Math.Abs(e) < .14f) want += Math.Clamp(e * .5f, -.02f, .02f); }
            // He who slides holds against it a little by himself.
            if (v > 7 && slipHand > 0) want += Math.Clamp(slide, -.5f, .5f) * .55f * HandLeft();
            float full = Math.Max(most, .03f), rate = (Math.Abs(want) < Math.Abs(steerAngle) || want * steerAngle < 0 ? spec.arcBack : spec.arcTurn) * (road ? spec.arcSwift : 1) * full + .05f; steerAngle += Math.Clamp(want - steerAngle, -rate * dt, rate * dt);
        }

        void ArcadeWheels(Controls c, Vector3 com, Vector3 right, Vector3 up, Vector3 ahead, Vector3 velocity, Vector3 spin, ReadOnlySpan<Vector3> hub, ReadOnlySpan<Vector3> normal, float engine, float dt)
        {
            int down = 0; for (int i = 0; i < 4; i++) if (wheels[i].grounded) down++; float v = Math.Abs(forward), k = Math.Clamp((v - .4f) / 1.6f, 0, 1), gas = stunned > 0 ? 0 : throttle;
            bool brakes = brake > .12f && forward > .5f, hand = c.hand; handbrake = hand; if (brakes && !wasBrake) slipBrake = 1; wasBrake = brakes; if (hand) slipHand = spec.arcHandTime; float left = HandLeft(); drift += ((hand && v > 6 ? 1 : left > .25f && Math.Abs(slide) > .12f ? .6f : 0) - drift) * Math.Min(1, dt * 8);
            airborne = down == 0;
            if (down == 0)
            {
                // Level in the air (his way comes from SuperTuxKart).
                slipFlight = 1; airTime += dt; var axis = Vector3.Cross(up, Vector3.UnitY); var flat = new Vector3(spin.X, 0, spin.Z); torque += axis * (spec.inertiaPitch * 14f) - flat * (spec.inertiaPitch * 3.2f); for (int i = 0; i < 4; i++) wheels[i].tyre.omega += ((gas > .1f ? Math.Max(v, 45) : v) / wheels[i].radius - wheels[i].tyre.omega) * Math.Min(1, dt * 3);
            }
            else { if (slipFlight > 0 && velocity.Y > 0 && up.Y > .8f) force -= Vector3.UnitY * (spec.mass * Math.Min(velocity.Y, 6) * 11 * Math.Min(1, slipFlight * 1.5f)); airTime = 0; slipFlight = Math.Max(0, slipFlight - dt * 1.6f); }
            slipBrake = Math.Max(0, slipBrake - dt); if (!hand) slipHand = Math.Max(0, slipHand - dt * (gas > .3f ? .8f : 1.4f));

            // DRIFT on the circuit: the nose hangs into the bend, the car itself goes on where the wheel sends it.
            float sweep = city == null ? helpers.arcade * left * Math.Clamp((v - 6) * .25f, 0, 1) : 0, grip = ArcadeGrip(v), used = 0; for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; bool f = i < 2; w.steer = f ? Ackermann(steerAngle, i == 1) : 0; if (!w.grounded) { w.side = w.along = 0; w.use = 0; continue; }
                float cs = MathF.Cos(w.steer), sn = MathF.Sin(w.steer); var n = normal[i]; var fw = ahead * cs + right * sn; fw = Vector3.Normalize(fw - n * Vector3.Dot(fw, n)); var rt = Vector3.Cross(n, fw); var at = hub[i] - n * w.radius; var pv = velocity + Vector3.Cross(spin, at - com); float vf = Vector3.Dot(pv, fw), vr = Vector3.Dot(pv, rt);
                // How slippery the tyre is now: after a jump, after hitting the brake, with the handbrake.
                float hold = 1; if (slipFlight > 0) hold = Math.Min(hold, Mix(1, .12f, slipFlight)); if (slipBrake > 0) hold = Math.Min(hold, Mix(1, f ? .85f : .72f, slipBrake)); if (left > 0) hold = Math.Min(hold, Mix(1, f ? .80f : .34f, left)); if (w.surface == Surface.Paint && city == null) hold *= .93f;
                float quarter = spec.mass * .25f, ask = -vr * quarter * 15f * Mix(1, hold, .75f) * k, most = quarter * grip * hold * (f ? 1.0f : 1.10f), pull = Math.Clamp(ask, -most, most) * (1 - sweep); used = Math.Max(used, Math.Abs(ask) / Math.Max(1, most)); w.side = pull; w.use = Math.Min(2.4f, Math.Abs(ask) / Math.Max(1, most * 1.05f)); w.slipAngle = MathF.Atan2(vr, Math.Max(3, Math.Abs(vf)));
                // Low enough to lean, too low to fall over: the push acts between the road and the middle of the car.
                var low = at + up * (Vector3.Dot(com - at, up) * spec.arcCalm); AddAt(rt * pull, low, com);
                // Turning speed of the wheel, for the eye: it spins with the handbrake and gas, stands with the handbrake alone.
                float roll = hand && !f ? gas > .3f ? vf + 14 : 0 : brakes && brake > .9f && !helpers.antiLock ? vf * .3f : vf; w.tyre.omega += (roll / w.radius - w.tyre.omega) * Math.Min(1, dt * 18); w.slipRatio = (w.tyre.omega * w.radius - vf) / Math.Max(4, Math.Abs(vf)); w.locked = hand && !f && gas < .3f && v > 3; if (Math.Abs(w.slipRatio) > .2f && !f) w.use = Math.Max(w.use, 1.5f);
                w.temperature += (Math.Clamp(Math.Abs(pull * vr), 0, 90000) / 90000f * 2.2f - w.temperature * .35f) * dt;
            }
            load += (used - load) * Math.Min(1, dt * 20); if (down == 0) return; float on = down * .25f; var way = speed > 1 ? new Vector3(velocity.X, 0, velocity.Z) / Math.Max(1, MathF.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z)) : ahead; var level = Vector3.Normalize(new Vector3(ahead.X, 0, ahead.Z)); if (ahead.Y > .05f) level = ahead;
            var low_ = com - up * (spec.massY * spec.arcDive);
            if (sweep > 0) { float to_ = Math.Clamp(RoadBend(MathF.Atan2(way.X, way.Z), v, out _) * speed * speed, -grip * .8f, grip * .8f); AddAt(new Vector3(way.Z, 0, -way.X) * (spec.mass * to_ * sweep * on) - way * (spec.mass * spec.arcScrub * Math.Min(1, Math.Abs(slide) * 2) * sweep * on), low_, com); }
            // Along: the engine through its gears, never more than the car can start with. Less while the handbrake holds. A wide slide still pushes on.
            float push = Math.Min(engine / spec.radiusRear, spec.mass * spec.arcStart) * (1 - .22f * left); if (engine < 0) push = engine / spec.radiusRear; var to = left > .05f && gas > .3f && speed > 8 ? Vector3.Normalize(level * .75f + way * .25f) : level; AddAt(to * (push * on), low_, com);
            // Brakes, straight against the way. The handbrake alone holds too, a little.
            if (brake > .02f && speed > .3f) AddAt(way * (-spec.mass * spec.arcBrake * brake * on * (1 - .2f * wet) * Math.Clamp(speed / 1.2f, 0, 1)), low_, com); if (hand && gas < .3f && speed > .5f) AddAt(way * (-spec.mass * 5.5f * on), low_, com);
            // Without gas the car rolls on for long.
            if (gas < .05f && !reversing && brake < .05f) force -= way * (spec.mass * (.35f + speed * .012f) * on * Math.Clamp(speed / 1.5f, 0, 1));
            // His downforce. And what a turned car needs to come back by itself, once the handbrake is let go.
            force -= up * (spec.mass * 10 * Math.Clamp(v / 55, 0, 1) * .35f);
            // Its nose never turns faster than the front wheels say: no swing of the tail when a finger pulls the wheel round.
            if (v > 5 && left < .5f) { float say = MathF.Tan(steerAngle) / spec.Wheelbase * forward, more = yawRate - say * 1.06f; if (say * yawRate >= 0 ? more * Math.Sign(yawRate) > 0 : Math.Abs(yawRate) > .1f) torque -= Vector3.UnitY * (spec.inertiaYaw * Math.Clamp(more * 16, -40, 40) * (1 - left * 2)); }
            if (v > 5 && left < .35f) { float over = Math.Abs(slide) - .16f; if (over > 0) torque += Vector3.UnitY * (spec.inertiaYaw * (Math.Sign(slide) * Math.Min(over, .7f) * 26 - yawRate * 2.2f * Math.Min(1, over * 5)) * (1 - left)); }
            // With the handbrake the wheel says how far the rear hangs out; it never turns round.
            if (left > .3f && v > 6) { float hang = Math.Sign(steerWant) * Math.Clamp((Math.Abs(steerWant) - .1f) * 1.4f, 0, 1) * Mix(spec.arcHangSlow, spec.arcHangFast, Math.Clamp((speed - 12) / 45, 0, 1)), turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.8f, 1.8f), rate = turnWay + (slide + hang) * 5; torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * 9, -38, 38) * left); }
        }

        // The walls of the circuit: they turn the car along, take a little speed, and let it go on.
        void ArcadeWalls(Vector3 com, Vector3 position, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            wallHit = wallScrape = 0; touchRest -= dt; if (!walls || Math.Abs(x) < Math.Min(circuit.WallLeft(s), circuit.WallRight(s)) - 3.4f) return; float over = 0; bool r = false; float ws = s;
            for (int i = 0; i < 4; i++) { var p = position + right * ((i & 1) == 0 ? -spec.halfWidth : spec.halfWidth) + ahead * (i < 2 ? spec.noseZ : spec.tailZ); float ps = s; circuit.Locate(p, ref ps, out float px); bool q = px > 0; float o = Math.Abs(px) - (q ? circuit.WallRight(ps) : circuit.WallLeft(ps)); if (o > over) { over = o; r = q; ws = ps; } }
            if (over <= 0) return; var h = circuit.Heading(ws); var inward = new Vector3(h.Z, 0, -h.X) * (r ? -1 : 1); float into = -Vector3.Dot(velocity, inward), along = Vector3.Dot(velocity, h); float push = Math.Max(0, into * 1.12f + Math.Min(3, over * 12)); force += inward * (spec.mass * Math.Min(push / dt * .5f, 900));
            if (touchRest <= 0 && into > 1.5f) { float lost = Math.Clamp(.014f * (into - 1.5f), 0, .36f); force -= h * (along * lost * spec.mass / dt); touchRest = .45f; }
            if (Math.Abs(along) > 8) force -= h * (Math.Sign(along) * spec.mass * Math.Clamp((Math.Abs(along) - 8) * .25f, 0, 7));
            if (ahead.X * inward.X + ahead.Z * inward.Z < -.45f) noseIn = true; float sg = along < 0 ? -1 : 1, turn = Turned(MathF.Atan2(h.X * sg, h.Z * sg) - heading) + (r ? -.05f : .05f) * sg; if (Math.Abs(turn) < 1.2f && forward > 0) torque += new Vector3(0, spec.inertiaYaw * Math.Clamp(turn * 60 - yawRate * 9, -40, 40), 0);
            if (into > .6f) { wallHit = into; wallSide = r ? 1 : -1; } wallScrape = Math.Abs(along);
        }

        // The nose against a wall and the foot on the gas: the car backs out by itself and turns to where there is room.
        float pinned, freeing; int freeSide; bool noseIn;
        void Unpin(Vector3 at, Vector3 right, Vector3 ahead, float dt)
        {
            bool gas = throttle > .3f && !reversing && brake < .1f; float off = 0; if (city == null) { var h = circuit.Heading(s); off = Turned(MathF.Atan2(h.X, h.Z) - heading); }
            if (freeing <= 0)
            {
                pinned = noseIn && gas && Math.Abs(forward) < 2.5f ? pinned + dt : Math.Max(0, pinned - dt * 3); if (pinned < .25f) return; pinned = 0; freeing = 1.6f;
                if (city == null) freeSide = off > 0 ? 1 : -1; else { float Room(float side) { float least = 9; for (int k = 0; k < 3; k++) { var p = at + right * (side * (3 + k * 2.5f)) + ahead * (1.5f - k * .6f); least = Math.Min(least, -city.Wall(p.X, p.Z)); } return least; } float l = Room(-1), q = Room(1); freeSide = Math.Abs(steerWant) > .25f ? Math.Sign(steerWant) : q > l ? 1 : -1; }
            }
            freeing -= dt; var to = at + ahead * (spec.noseZ + 3.5f); if (!gas || freeing < 1.35f && (city == null ? Math.Abs(off) < .4f : city.Wall(to.X, to.Z) < -1.5f)) { freeing = 0; return; }
            stunned = Math.Max(stunned, .03f); force -= ahead * (spec.mass * Math.Clamp((forward + 3.4f) * 8, -6, 17)); torque += new Vector3(0, spec.inertiaYaw * Math.Clamp((freeSide * 1.8f - yawRate) * 22, -40, 40), 0);
        }
    }
}
