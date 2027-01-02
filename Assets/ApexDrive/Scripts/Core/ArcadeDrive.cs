using System;
using System.Numerics;
using ParozuDev.PacejkaPhysics.Core;

namespace ApexDrive
{
    /// <summary>
    /// ARCADE, the handling that the game starts with: a heavy car, driven by the person alone. How it steers and how its tyres hold while it drives comes from Arcade Car Physics
    /// by Sergey Makeev (github.com/SergeyMakeev/ArcadeCarPhysics, MIT licence), see ArcadeCar.cs, and so does the car in the air. Around that stand the weight of the car on its springs,
    /// pedals that take their part of the grip, slides that begin and end little by little, and walls. Nothing follows the road: with the wheel let go the car goes straight on, and a wall stops it.
    /// </summary>
    public sealed partial class CarSim
    {
        const float Degree = MathF.PI / 180; float slipFlight, kicked, kickSide, hands, looseGround; bool wild; public bool airborne { get; private set; } public bool pulling { get; private set; }   // pulling: the hand brake is held; wild: DRIFT is switched on
        public bool Arcade => helpers.arcade > 0;
        void ArcadeFresh() { shaken = slipFlight = kicked = looseGround = hands = held = eased = hangs = hangPace = footAge = apart = spun = 0; touched = 9; airborne = noseIn = pulling = wild = false; pinned = freeing = shove = 0; }

        // The rear steps out in two ways: the brake held in a fast bend, and DRIFT switched on with gas or brake. Both let the rear tyres go the same way:
        // little by little, the longer it is held and the further the wheel is turned, never further than Widest, and only at speed. Below Slow the rear holds as always, also with DRIFT on.
        // A tap on the brake only brakes. When the foot or the wheel comes back the tyres take hold again just as softly. The car never turns round.
        // The hand brake is something else: held with the wheel turned it throws the car round, see Whirl.
        public const float Slow = 65 / 3.6f, Widest = 35.5f * Degree;
        // eased: 0 to 1, how free the rear is; hangs: how far it hangs out, radians, + when the wheel points to the right; touched: seconds since the car last touched a wall.
        float eased, hangs, hangPace, footAge, apart, touched; public float Eased => eased; public float Touched => touched; float Loose => Math.Min(1, eased * 5);
        static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        void Slides(ref Controls c, float dt)
        {
            if (!Arcade) { pulling = wild = false; c.hand |= c.lever || c.drift && forward > 9 && Math.Abs(c.steer) > .25f; return; }
            c.hand = false; wild = c.drift; pulling = c.lever && !c.back && speed > .5f; touched += dt; float turned = Math.Abs(c.steer); Whirl(turned, dt);
            bool may = !airborne && !c.back && forward > 4 && stunned <= 0, foot = spun <= 0 && !pulling && (c.ease && c.brake > .2f || wild && Math.Max(c.throttle, c.brake) > .2f), both = may && foot && turned > .18f && touched > .35f;
            // The thumb may cross the middle on its way to the other side without the slide being over.
            apart = both ? 0 : apart + dt; footAge = both ? footAge + dt : !foot || apart > .35f || !may ? 0 : footAge;
            float tap = wild ? .06f : spec.arcEaseTap, grow = wild ? .4f : spec.arcEaseGrow, press = Math.Max(c.brake, wild ? c.throttle : 0);
            float fast = Smooth((speed - spec.slideFrom) / 4.5f), want = both ? Smooth((footAge - tap) / grow) * Smooth((turned - .15f) / .5f) * Smooth((press - .15f) / .6f) * fast : 0;
            if (may && foot && !both && apart < .25f && touched > .35f) want = Math.Min(eased, fast); eased += Math.Clamp(want - eased, -spec.arcEaseOut * (touched < .35f ? 4 : 1) * dt, spec.arcEaseIn * dt); if (eased < .001f) { eased = 0; hangs = hangPace = 0; return; }
            float at = Math.Clamp((speed - spec.slideFrom) / 38, 0, 1), most = wild ? Mix(spec.arcHangSlow, spec.arcHangFast, at) : Mix(spec.arcEaseSlow, spec.arcEaseFast, at);
            float ask = Math.Sign(c.steer) * Smooth((turned - .1f) / .8f) * Math.Min(most, Widest) * Math.Min(1, want * 1.5f) * Guard(c.steer), quickest = wild ? spec.arcHangTurn : spec.arcEaseTurn;
            // Like a weight on a soft spring: it starts softly, and arrives without swinging over.
            float pace = Math.Clamp((ask - hangs) * 4.5f, -quickest, quickest), jerk = 7 * quickest; hangPace += Math.Clamp(pace - hangPace, -jerk * dt, jerk * dt); hangs += hangPace * dt;
        }

        // The hand brake held with the wheel turned: the nose comes round at once, until the car stands across its way, and the car slides on and loses its pace. Let go, it keeps turning with the wheel and not without it,
        // and with gas it pulls itself out to where its nose points, in smoke when it is slow. As soon as it goes there it is an ordinary car again. spun: 0 to 1, how far the tyres have let go for that.
        float spun; public float Spun => spun; const float Across = 100 * Degree;
        void Whirl(float turned, float dt)
        {
            if (pulling && turned > .18f && !airborne && stunned <= 0 && (speed > 6 || spun > 0)) { spun = Math.Min(1, spun + spec.arcSpinIn * dt); return; }
            if (spun <= 0) return; float keeps = airborne || speed < 1.5f && throttle < .1f ? 0 : Smooth((Math.Abs(slide) - 5 * Degree) / (13 * Degree)); spun = keeps < spun ? Math.Max(keeps, spun - 5 * dt) : spun; if (spun < .02f) spun = 0;
        }
        void Whirling(float gas, float on, float low, Vector3 com, Vector3 right, Vector3 up, Vector3 ahead)
        {
            // The tyres stand across the way and only rub: to the side as hard as they can, along it only while the hand brake holds the rear wheels.
            float holds = 0; for (int i = 0; i < 4; i++) holds += wheels[i].surface == Surface.Grass ? .18f : wheels[i].surface == Surface.Gravel ? .16f : .25f; holds *= on * spun * spec.mass * (1 - .3f * wet);
            AddAt(right * (-Math.Sign(sideways) * Math.Min(spec.arcSpinSide, Math.Abs(sideways) * 7) * holds) - ahead * (Math.Sign(forward) * Math.Min(pulling ? spec.arcSpinAlong : 0, Math.Abs(forward) * 5) * holds), com - up * low, com);
            // The rear wheels spin and pull the car out.
            if (!pulling && gas > 0) force += ahead * (spec.mass * spec.arcSpinOut * gas * on * spun);
            float over = -slide * Math.Sign(steerWant), room = Math.Clamp((Across - over) / (25 * Degree), 0, 1), rate = steerWant * (pulling ? spec.arcSpinTurn : Mix(.6f, 1, gas) * spec.arcSpinHeld * Math.Clamp(speed / 4 + gas, 0, 1)) * room;
            torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * 11, -24, 24) * spun);
        }

        // The springs of the heavy car: soft, so that the body moves with every push, and the eye sees the weight. They follow from how often the body shall swing.
        SuspensionParams softFront, softRear; float soft, softSag, stiffRoll, stiffNod, frontShare;   // soft: 1 with these springs, 0 with those of the racing car
        void ArcadeSprings()
        {
            float w = 2 * MathF.PI * spec.arcFloat, g = 9.81f; frontShare = (spec.massZ - spec.rearAxle) / spec.Wheelbase; softSag = g / (w * w);
            SuspensionParams One(float m) { float k = m * w * w, c = 2 * spec.arcDamp * m * w; return new SuspensionParams { stiffness = k, bumpDamping = c * .85f, reboundDamping = c * 1.15f, travel = softSag + spec.arcTravel }; }
            softFront = One(spec.mass * frontShare * .5f); softRear = One(spec.mass * (1 - frontShare) * .5f); float a = spec.frontAxle - spec.massZ, b = spec.rearAxle - spec.massZ;
            stiffRoll = 2 * (softFront.stiffness * spec.frontTrack * spec.frontTrack + softRear.stiffness * spec.rearTrack * spec.rearTrack); stiffNod = 2 * (softFront.stiffness * a * a + softRear.stiffness * b * b);
        }
        /// <summary>How far a spring is pressed when the car stands, metres.</summary>
        public float Sag(int wheel) => Mix(wheel < 2 ? spec.sagFront : spec.sagRear, softSag, soft);
        /// <summary>How much higher a wheel stands in the car than when the car just stands, metres.</summary>
        public float Up(int wheel) => wheels[wheel].spring.compression - Sag(wheel);
        /// <summary>How hard the body came down on its springs, metres per second; whoever has heard it sets it back to 0.</summary>
        public float thud;
        SuspensionParams Springs(bool front)
        {
            var q = front ? softFront : softRear; if (soft >= 1) return q; var h = front ? spec.front : spec.rear; if (soft <= 0) return h;
            return new SuspensionParams { stiffness = h.stiffness * MathF.Pow(q.stiffness / h.stiffness, soft), preload = Mix(h.preload, q.preload, soft), bumpDamping = Mix(h.bumpDamping, q.bumpDamping, soft), reboundDamping = Mix(h.reboundDamping, q.reboundDamping, soft), travel = Mix(h.travel, q.travel, soft) };
        }

        /// <summary>Hardest pull to the side at this speed, m/s². The air presses a fast car down, so it grows.</summary>
        public float ArcadeGrip(float v) => Mix(spec.arcSlow, spec.arcFast, Math.Clamp((v - 15) / 65, 0, 1)) * spec.easyMore * (1 - .22f * wet) * (1 + spec.arcTown * Math.Clamp((21 - v) / 10, 0, 1));
        /// <summary>How hard the brakes hold at this speed, m/s².</summary>
        public float ArcadeStop(float v) => Mix(spec.arcBrakeSlow, spec.arcBrakeFast, Math.Clamp((v - 15) / 65, 0, 1)) * (1 + (spec.easyBrake - 15) * .012f) * (1 - .22f * wet);
        /// <summary>How far the front wheels turn for a share of the wheel at this speed, radians: his curve, at high speed no further than what the tyres hold there, and never so far that the car whirls round (arcRound).</summary>
        public float ArcadeLock(float v, float share = 1)
        {
            v = Math.Max(Math.Abs(v), 1); return Math.Min(Math.Min(spec.mechanicalLock, ArcadeCar.Limit(v) * spec.Wheelbase / 2.8f), MathF.Atan(spec.Wheelbase * Math.Min(spec.arcRound / v, ArcadeGrip(v) * spec.arcReach / (v * v)))) * Math.Clamp(share, 0, 1);
        }

        // How fast this car can be along the ideal line: what its own tyres hold in the bends, and before them what its own brakes can take away.
        // A weaker driver is slower in the bends, but he brakes as late as the others.
        // Of the grip of the person, who also needs some of it to correct with a thumb: slow and fast.
        const float LineSlow = .714f, LineFast = .63f;
        float[] line; float lineWet, lineOf; int lineAge; const float LineStep = 4; public float bendShare = 1, brakeShare = .8f;
        public float ArcadePace(float at)
        {
            if (line == null || lineWet != wet || lineOf != bendShare || lineAge != circuit.Age)
            {
                int n = (int)(circuit.Length / LineStep); var q = line ?? new float[n]; lineAge = circuit.Age; lineWet = wet; lineOf = bendShare;
                for (int i = 0; i < n; i++) { float k = Math.Max(1e-5f, Math.Abs(circuit.LineBend(i * LineStep))), v = 95; for (int j = 0; j < 12; j++) v = .5f * (v + Math.Min(200, MathF.Sqrt(ArcadeGrip(v) * Mix(LineSlow, LineFast, Math.Clamp((v - 15) / 65, 0, 1)) / k))); q[i] = Math.Min(95, v * bendShare); }
                for (int i = 2 * n - 1; i >= 0; i--) { float next = q[(i + 1) % n]; q[i % n] = Math.Min(q[i % n], MathF.Sqrt(next * next + 2 * ArcadeStop(next) * brakeShare * LineStep)); }
                line = q;
            }
            float f = circuit.Wrap(at) / LineStep; int a = (int)f % line.Length; return Mix(line[a], line[(a + 1) % line.Length], f - MathF.Floor(f));
        }

        // A thumb on a glass turns the wheel to its end and leaves it there too long. When the car already goes to the side as fast as the room there allows, the wheel turns it no further.
        // It only ever takes away from what the hand does, softly and never all of it: an arrow that is held keeps turning the car. Without a hand on the wheel nothing steers, and nothing turns the car back.
        float Guard(float hand)
        {
            if (helpers.guard <= 0 || !walls || forward < 12 || Math.Abs(hand) < .05f) return 1; float side = Math.Sign(hand), at = circuit.Wrap(s + forward * spec.arcSee); var h = circuit.Heading(at);
            float go = forward * MathF.Sin(Turned(heading + slide - MathF.Atan2(h.X, h.Z))) * side, room = circuit.Edge(s, side > 0) - x * side - 1.3f, most = MathF.Sqrt(2 * helpers.room * Mix(spec.arcRoom, spec.arcRoomLoose, Loose) * Math.Max(room, .05f));
            return 1 - helpers.guard * spec.arcGuard * Smooth((go - most) / 6 + .5f);
        }

        // How far the wheel is held to one side. Quick corrections to the left and right cost no speed, a wheel that stays at its end does.
        float held; float Held => held * steerWant > 0 ? Math.Min(Math.Abs(held), Math.Abs(steerWant)) : 0;

        // One tap back puts the car straight. Somebody who turns with an arrow sees the nose come round late and lets go late, so he goes a few degrees too far and has to tap back again, and the car goes from one side to the other.
        // When an arrow brings a nose that pointed aside back to the way of the road, and it ends at most arcLine beside it and nearer to it than before, it ends exactly there. That is all: it belongs to that one tap and is over a moment later.
        // Who turns away from the road, or past it further than he came from, goes where he wants, and without a tap nothing steers, in no bend.
        int tapSide; float lineUp, lineMost;
        float LineUp(ref Controls c, float dt)
        {
            if (!c.tap || helpers.guard <= 0 || !walls && circuit.open == null || forward < 8 || spun > 0 || eased > .02f || airborne) { tapSide = 0; lineUp = 0; return 0; }
            var h = circuit.open != null ? RoadWay() : circuit.Heading(circuit.Wrap(s + forward * .12f)); if (h == Vector3.Zero) { tapSide = 0; lineUp = 0; return 0; } float off = Turned(heading + slide - MathF.Atan2(h.X, h.Z)); int side = Math.Abs(c.steer) > .3f ? Math.Sign(c.steer) : 0;
            if (side != 0) { if (side != tapSide) { tapSide = side; lineMost = Math.Min(spec.arcLine * Degree, -off * side * spec.arcLineShare); } lineUp = lineMost > .5f * Degree ? spec.arcLineTime : 0; return 0; }
            tapSide = 0; if (lineUp <= 0) return 0; lineUp -= dt; float near = Smooth((lineMost - Math.Abs(off)) / (.35f * lineMost)); return MathF.Atan(spec.Wheelbase * Math.Clamp(-off * spec.arcLineFirm, -.6f, .6f) / Math.Max(forward, 8)) * near;
        }

        void ArcadeSteer(Controls c, float dt)
        {
            float most = ArcadeLock(forward), want = Math.Clamp(c.steer, -1, 1); steerWant = want; held += (want - held) * Math.Min(1, dt / spec.arcHeld); hands = Math.Clamp(hands + (Math.Abs(want) > .15f ? 5 : -.8f) * dt, 0, 1); want *= Guard(want); want = Math.Sign(want) * ArcadeLock(forward, Math.Abs(want));
            want += LineUp(ref c, dt) * helpers.guard;
            // The driver's hands steer against a slide, further the more it is meant. That needs a slide: on a straight road nothing steers.
            if (forward > 7) want += Math.Sign(slide) * Math.Clamp(Math.Abs(slide) - spec.arcCatchFrom, 0, .35f) * spec.arcCatch * (1 - Loose) + Math.Clamp(slide, -.65f, .65f) * spec.arcCounter * Loose;
            // The wheel takes its time: a heavy car is not thrown from one side to the other.
            float full = Math.Max(most, .03f), rate = (Math.Abs(want) < Math.Abs(steerAngle) || want * steerAngle < 0 ? spec.arcBack : spec.arcTurn) * quick * full + .03f; steerAngle += Math.Clamp(want - steerAngle, -rate * dt, rate * dt);
        }

        // How much of its limit a tyre gives at this part of the angle where it holds best: it grows, and falls a little when the tyre slides.
        float Hold(float x) => x < 1 ? x * (1.5f - .5f * x * x) : Mix(1, spec.arcFall, Math.Min(1, (x - 1) / 2.5f));

        void ArcadeWheels(Controls c, Vector3 com, Vector3 right, Vector3 up, Vector3 ahead, Vector3 velocity, Vector3 spin, ReadOnlySpan<Vector3> hub, ReadOnlySpan<Vector3> normal, float engine, float dt)
        {
            int down = 0; for (int i = 0; i < 4; i++) if (wheels[i].grounded) down++; float v = Math.Abs(forward), gas = stunned > 0 ? 0 : throttle;
            handbrake = pulling; drift += (Math.Max(eased, spun) - drift) * Math.Min(1, dt * 8);
            airborne = down == 0;
            if (down == 0)
            {
                // Level in the air (his way comes from SuperTuxKart).
                slipFlight = 1; var axis = Vector3.Cross(up, Vector3.UnitY); var flat = new Vector3(spin.X, 0, spin.Z); torque += axis * (spec.inertiaPitch * 14f) - flat * (spec.inertiaPitch * 3.2f); if (spec.open) torque += Vector3.UnitY * (spec.inertiaYaw * (steerWant * .5f - yawRate * 2.2f)); for (int i = 0; i < 4; i++) { ref var w = ref wheels[i]; w.tyre.omega += ((gas > .1f ? Math.Max(v, 45) : v) / w.radius - w.tyre.omega) * Math.Min(1, dt * 3); w.side = w.along = w.use = 0; }
                return;
            }
            if (slipFlight > 0 && velocity.Y > 0 && up.Y > .8f) force -= Vector3.UnitY * (spec.mass * Math.Min(velocity.Y, 6) * 11 * Math.Min(1, slipFlight * 1.5f)); slipFlight = Math.Max(0, slipFlight - dt * 1.6f);

            // Full gas with the wheel turned far, in a slow bend: the rear steps out a little, and comes back when the driver lifts or straightens the wheel.
            // Who turns the wheel the other way first gets the rear back; it is not thrown over to the other side.
            // On soft ground it does so sooner and further.
            float soft_ = spec.arcSoft * looseGround, kick = pulling || eased > 0 || spun > 0 || brake > .05f || v < 6 ? 0 : Math.Clamp((gas - .7f + .3f * Math.Min(1, soft_)) * 5, 0, 1) * Math.Clamp((Math.Abs(steerWant) - .6f) * 3.3f, 0, 1) * Math.Clamp((spec.arcTailFast - v) * .1f, 0, 1) * spec.arcTailMost * Smooth(Guard(steerWant) * 2.5f - 1.5f); if (kicked < .02f) kickSide = Math.Sign(steerWant); else if (kickSide != Math.Sign(steerWant)) kick = 0; kicked += Math.Clamp(kick - kicked, (kickSide != Math.Sign(steerWant) ? -9 : -5) * dt, 1.6f * dt);

            // What the engine asks of a rear wheel, and what the brakes ask of all of them.
            float push = Math.Min(engine / spec.radiusRear * spec.arcPull, spec.mass * (spec.arcStart + (boosting ? 2.5f : 0)) * (spec.open ? .06f + .94f * gas : 1)) * .5f; if (engine < 0) push = engine / spec.radiusRear * .5f * (reversing ? 1 : spec.arcHoldBack); if (pulling) push = 0;
            // With the wheel at its end the engine gives only what the tyres have to spare: so the car stays in the bend, and pulls away as soon as the wheel opens.
            if (push > 0) push *= 1 - (1 - Loose) * spec.arcSpare * Math.Clamp((Held - .7f) * 4, 0, 1) * Math.Clamp((v - 9) / 8, 0, 1); float stop = brake > .02f && speed > .3f ? spec.mass * ArcadeStop(v) * brake * Math.Clamp(speed / 1.2f, 0, 1) * Mix(1, spec.arcEaseStop, Math.Min(1, eased * 1.6f)) * (1 - .6f * spun) : 0;
            // The weight that lies on the wheels. The springs get only a part of what the air presses. How far below the middle of the weight the tyres pull: so far that the springs lean and nod as much as they shall. A bend never lifts the inner wheels.
            float grip = ArcadeGrip(v), weight = spec.mass * 9.81f, air = spec.down * spec.aero * v * v, whole = weight + air * spec.arcSink, press = 1, used = 0, sideDrag = 0; for (int i = 0; i < 4; i++) press += wheels[i].press;
            float hard = Math.Clamp(Math.Abs(accelSide) * 9.81f, Math.Min(12, grip), grip), lowRoll = Math.Min(stiffRoll * spec.arcRoll * Degree / grip, .72f * whole * spec.rearTrack / hard) / spec.mass, lowNod = stiffNod * spec.arcNod * Degree / (spec.mass * ArcadeStop(v)), lowRise = stiffNod * spec.arcRise * Degree / (spec.mass * spec.arcStart);
            // Which part of it lies in front: brakes bring it there and gas takes it away, a little more or less while the body still swings. And how much there is at all: over a crest the whole car gets light.
            float onFront = wheels[0].press + wheels[1].press, swing = onFront / press - (weight * frontShare + air * spec.arcSink * .5f + (stop * lowNod - 2 * push * lowRise) / spec.Wheelbase) / whole, light = Math.Clamp(1 + spec.arcLight * (press / whole - 1), 0, 1.25f);
            float front = Math.Clamp((weight * frontShare + air * .5f + (stop - 2 * push) * spec.massY * .7f / spec.Wheelbase) / (weight + air) + spec.arcShift * swing, .1f, .9f);
            float softNow = 0, brakes = brake * spec.arcTrail, lift = pulling ? 0 : (1 - Loose) * spec.arcLift * Math.Clamp(1 - gas * 2.5f, 0, 1) * Math.Clamp((v - 6) / 12, 0, 1) * Mix(1, .45f, Math.Clamp((v - 35) / 25, 0, 1)) * Math.Clamp(1.4f - Math.Abs(slide) * 9, 0, 1); var way = speed > 1 ? velocity / speed : ahead;
            // Lift: the engine holds the rear wheels back, so they have less left for the bend and the nose tucks in; it fades as the rear steps out. Gas does the same in slow bends, in fast ones the air presses the rear down.
            float power = spec.arcPower * Mix(1, spec.arcPowerFast, Math.Clamp((v - 22) / 34, 0, 1));
            // A sliding car slides on where it was going, for its tyres hold less. With the wheel let go it straightens along its way, and its way does not bend after its nose.
            float slips = Mix(1, (wild ? spec.arcHangGrip : spec.arcEaseGrip) * Mix(spec.arcFreeGrip, 1, Smooth(Math.Abs(steerWant) * 2.2f)) * Mix(.665f, .79f, Math.Clamp((v - 15) / 65, 0, 1)), Loose);   // the last: in a slide it is the heavy car, which holds less than one that drives
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; bool f = i < 2; w.steer = f ? Ackermann(steerAngle, i == 1) : 0; if (!w.grounded) { w.side = w.along = 0; w.use = 0; continue; }
                float cs = MathF.Cos(w.steer), sn = MathF.Sin(w.steer); var n = normal[i]; var fw = ahead * cs + right * sn; fw = Vector3.Normalize(fw - n * Vector3.Dot(fw, n)); var rt = Vector3.Cross(n, fw); var at = hub[i] - n * w.radius; var pv = velocity + Vector3.Cross(spin, at - com); float vf = Vector3.Dot(pv, fw), vr = Vector3.Dot(pv, rt);
                // How much it can hold: its share of the weight, now. Less after a jump, on paint and in the gutter, and at the rear with the handbrake.
                float share = Math.Min((f ? front : 1 - front) * w.press / Math.Max(1, f ? onFront : press - onFront), .6f) * light, bites = 1.25f, hold = circuit.open != null ? Bite(ref w, out bites) : w.surface == Surface.Kerb ? .96f : w.surface == Surface.Paint ? .94f : w.surface == Surface.Gutter ? .8f : w.surface == Surface.Grass ? .72f : w.surface == Surface.Gravel ? .64f : 1; if (slipFlight > 0) hold *= Mix(1, .3f, slipFlight); hold *= slips * (1 - .5f * shaken); if (!f) hold *= Mix(1, spec.arcEaseHold, eased) * (1 - .12f * kicked);
                float most = spec.mass * grip * share * hold * (f ? spec.arcFront : 2 - spec.arcFront) + 1; if (!f) softNow += .5f * (1 - Math.Min(1, hold));
                // Along: gas never spins the wheels away, but it takes from what is left for the side. So do the brakes.
                float drive_ = circuit.open == null ? f ? 0 : push : push > 0 ? push * (f ? spec.awd : 1 - spec.awd) : f ? 0 : push, most2 = circuit.open == null ? spec.mass * grip * share * 1.25f : bites, along = drive_ > 0 ? Math.Min(drive_, most2) : drive_, wants = drive_ - along, part = Math.Clamp(Math.Max(Math.Max(brakes, f ? 0 : lift), along / Math.Max(1, spec.mass * grip * share * 1.25f) * power * (1 - .6f * Loose)), 0, .95f), side = MathF.Sqrt(1 - part * part); if (!f) side = Math.Max(side, spec.arcGrab);
                if (along != 0) AddAt(fw * along, at + up * (Vector3.Dot(com - at, up) - lowRise), com); if (stop > 0) AddAt(way * (-stop * share * Math.Min(1, spec.open ? .2f + .8f * hold : hold * 1.1f)), at + up * (Vector3.Dot(com - at, up) - lowNod) - right * (mine ? spec.arcEven * Vector3.Dot(at - com, right) : 0), com);
                // To the side: as far as the tyre is turned against its way. In a car that nearly stands it only holds.
                float peak = f ? spec.arcPeakFront : spec.arcPeakRear, angle = MathF.Atan2(vr, Math.Max(5, Math.Abs(vf))), x = Math.Abs(angle) / peak, pull = -Math.Sign(vr) * Math.Min(most * side * Hold(x), Math.Abs(vr) * spec.mass * .25f * 30f);
                // His tyres while the car drives and does not slide: every wheel takes away its part of what the car goes to the side, up to what the tyre holds.
                if (Loose < 1) { float his = Math.Min(most * side, Math.Abs(vr) * spec.mass * share * hold * ArcadeCar.Hold), y = his / Math.Max(1, most * side); pull = Mix(-Math.Sign(vr) * his, pull, Loose); x = Mix(y, x, Loose); } used = Math.Max(used, x); pull *= 1 - spun; if (spun > 0) { x = Mix(x, 2, spun); used = Math.Max(used, 1.6f * spun); } w.side = pull; w.along = along; w.slipAngle = Math.Sign(angle) * x * .135f; w.use = Math.Min(2.4f, MathF.Sqrt(x * x + part * part * .4f));
                AddAt(rt * pull, at + up * (Vector3.Dot(com - at, up) - lowRoll), com); sideDrag += Vector3.Dot(rt, way) * pull;
                // Turning speed of the wheel, for the eye: it spins a little with gas in a slide, and stands with the hand brake.
                float roll = f ? brake > .8f ? vf * .8f : vf : pulling ? 0 : brake > .9f && !helpers.antiLock ? vf * .3f : vf + (gas > .3f ? 5 * eased : 0) + (part > .8f && gas > .5f ? 2.5f : 0); if (!f && !pulling && spun > 0) roll = Math.Max(roll, gas * spun * 15); if (wants > 300 && circuit.open != null) roll = Math.Max(roll, vf + Math.Min(11, wants * .0016f)); w.tyre.omega += (roll / w.radius - w.tyre.omega) * Math.Min(1, dt * 18); w.slipRatio = (w.tyre.omega * w.radius - vf) / Math.Max(4, Math.Abs(vf)); w.locked = !f && pulling && v > 3; if (Math.Abs(w.slipRatio) > .2f && !f) w.use = Math.Max(w.use, 1.5f);
                w.temperature += (Math.Clamp(Math.Abs(pull * vr), 0, 90000) / 90000f * 2.2f - w.temperature * .35f) * dt;
            }
            looseGround += (Math.Min(1, softNow * 2.4f) - looseGround) * Math.Min(1, dt * 6);
            // The boost pushes the whole car, at any speed but the very highest.
            if (boosting) force += ahead * (spec.mass * spec.arcBoost * down * .25f * Math.Clamp((spec.arcBoostTop - v) / 12, 0, 1));
            // Off the grid at the right moment: a push that fades away.
            if (shove > 0) { if (gas > .3f) force += ahead * (spec.mass * shove * down * .25f); shove = Math.Max(0, shove - dt * 2.4f); }
            // It leans, but it does not fall over, whatever hits it.
            { var n = normal[0] + normal[1] + normal[2] + normal[3]; n /= n.Length(); var back = Vector3.Cross(up, n); float off = back.Length(), much = MathF.Atan2(off, Vector3.Dot(up, n)) - .14f; if (much > 0 && off > .01f) torque += back * (spec.inertiaRoll * Math.Min(much, .5f) * 900 / off) - (spin - n * Vector3.Dot(spin, n)) * (spec.inertiaRoll * 14 * Math.Min(1, much * 8)); }
            load += (used - load) * Math.Min(1, dt * 20); float on = down * .25f; var low = com - up * (spec.massY * .5f);
            // In a slide the tyres hold the car back, for they stand across its way. The slide keeps most of its pace: more with gas, less with the hand brake.
            if (eased > 0 && sideDrag < 0) force -= way * (sideDrag * Mix(spec.arcEaseGlide, spec.arcGlide, wild ? gas : 0) * eased);
            if (spun > 0) Whirling(gas, on, lowRoll, com, right, up, ahead);
            // The hand brake locks the rear wheels.
            if (circuit.open != null) OpenIdle(gas, down, up, ahead, right, velocity); if (pulling && spun <= 0 && speed > .5f) AddAt(way * (-spec.mass * spec.arcLever * on * Math.Clamp(speed / 2, 0, 1)), low, com);
            // Off the gas a turned wheel takes speed away, and the bend gets tighter. With gas it takes none: how fast a bend is taken is up to the driver.
            float bite = eased > .1f || spun > 0 ? 0 : Math.Clamp((Held - .5f) * 2.4f, 0, 1) * Math.Clamp((v - 4) / 16, 0, 1) * Math.Clamp(1 - gas * 3, 0, 1) * (1 - brake); if (bite > 0) force -= way * (spec.mass * spec.arcBite * bite * on);
            if (gas < .05f && !reversing && brake < .05f) force -= way * (spec.mass * (.6f + speed * .02f) * on * Math.Clamp(speed / 1.5f, 0, 1));
            if (v > 5 && eased < .2f && spun < 1)
            {
                float still = (1 - Loose) * (1 - spun) * (1 - .85f * shaken);
                // The body does not swing: what it turns faster than the tyres can bend its way is taken out softly.
                float can = Math.Min(grip * 1.12f / v, spec.arcRound * 1.1f), more = Math.Abs(yawRate) - can; if (more > 0) torque -= Vector3.UnitY * (spec.inertiaYaw * Math.Sign(yawRate) * Math.Min(more * 20, 40) * (1 - kicked) * still);
                torque -= Vector3.UnitY * (spec.inertiaYaw * (yawRate * spec.arcSteady + (yawRate - Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -2.5f, 2.5f)) * spec.arcCalm) * (1 - kicked) * still);
                // The nose turns as the front wheels point, without waiting for the tyres to swing the body round.
                { float ask = Math.Clamp(forward * MathF.Tan(steerAngle) / spec.Wheelbase, -can, can); torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((ask - yawRate) * spec.arcNose, -40, 40) * on * (1 - kicked) * still); }
                if (kicked > .01f) { float turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.6f, 1.6f), rate = turnWay + (slide + kickSide * spec.arcTail * (1 + soft_) * kicked) * spec.arcTailHand; torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * spec.arcTailFirm, -30, 30) * kicked); }
                // The rear may step out, but the car does not turn round.
                float over = Math.Abs(slide) - spec.arcLoose - .12f * soft_; if (over > 0) torque += Vector3.UnitY * (spec.inertiaYaw * (Math.Sign(slide) * Math.Min(over, .7f) * 20 - yawRate * 2.2f * Math.Min(1, over * 5)) * still);
            }
            // In a slide the body follows the angle that the hands and the pedals ask for, see Slides.
            if (eased > 0 && v > 4) { float turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.6f, 1.6f), rate = turnWay + hangPace + (slide + hangs) * spec.arcEaseHand; torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * spec.arcEaseFirm, -30, 30) * Loose); }
            // Whatever has pushed it, the car does not turn round: beyond the widest slide its nose is pulled back to where it goes.
            float wide = spun > 0 ? 0 : Math.Abs(slide) - Widest - .03f; if (wide > 0 && speed > 5) torque += Vector3.UnitY * (spec.inertiaYaw * (Math.Sign(slide) * Math.Min(wide, .7f) * 75 - yawRate * 7 * Math.Min(1, wide * 8)) * Math.Min(1, (speed - 5) / 5));
        }

        // The boost: a store that is empty after a few seconds and fills by driving well: in the slipstream, in a slide, a little on the brakes. The race adds more for places won.
        void ArcadeStore(float dt)
        {
            if (boosting) { charge = Math.Max(0, charge - dt / spec.arcBoostTime); return; }
            float fill = 1 / 45f; if (forward > 20) fill += .10f * Math.Clamp(slipstream * 1.5f, 0, 1) + .05f * brake; if (Drifts) fill += .09f + .28f * Math.Min(.5f, Math.Abs(slide)); charge = Math.Min(1, charge + fill * dt);
        }
        /// <summary>A real slide: faster than 60 km/h, the tyres more than 12 degrees across their way, the car behind its nose, and no wall. Only then tyres smoke and points count.</summary>
        public bool Drifts => Whirls || speed > (spec.open ? spec.slideFrom + 1 : 60 / 3.6f) && Math.Abs(slide) > 12 * Degree && Math.Abs(slide) < 50 * Degree && forward > 0 && !airborne && (!Arcade || touched > .3f);
        /// <summary>Thrown round with the hand brake, at any speed but the slowest.</summary>
        public bool Whirls => spun > .4f && speed > 2.5f && Math.Abs(slide) > 12 * Degree && !airborne && touched > .3f;
        /// <summary>Fills the store of the boost, share of a full one.</summary>
        public void Fill(float share) => charge = Math.Clamp(charge + share, 0, 1);

        // The automatic gearbox of the heavy car. One gear at a time, and a pause after each; every gear has its own stretch of road speed, with room between going up and going down, so it never hunts.
        // Up: near the end of the revs with full gas, sooner with less, the short first gear soonest. Down: when the lower gear has room for this speed, sooner on the brakes and with full gas; into first only when the car nearly stands.
        // Returns how fast the shaft turns behind the gearbox, rad/s.
        float Gears(float omega, float dt)
        {
            int most = spec.gearbox.gears.Length; float road = Math.Max(0, Math.Max(forward, spun > 0 ? pulling ? 0 : throttle * spun * 15 : eased > 0 || pulling ? speed * .97f : 0)), foot = Math.Clamp(throttle, 0, 1); drive.gear = Math.Clamp(drive.gear, 1, most);
            if (reversing || road < 1.5f) { if (drive.gear != 1) { drive.gear = 1; shiftWait = ShiftPause; } }
            else if (shiftWait <= 0)
            {
                float top = spec.upshift, now = Rpm(road, drive.gear), lower = drive.gear > 1 ? Rpm(road, drive.gear - 1) : 0, end = top * Mix(.86f, .985f, foot) * (drive.gear == 1 && most > 3 ? .84f : 1);
                float fits = drive.gear == 2 ? most > 3 ? .5f : .6f : Mix(.70f, .80f, Math.Max(brake, Math.Clamp((foot - .85f) * 7, 0, 1)));
                if (drive.gear < most && now > end && (foot > .1f || now > top)) { drive.gear++; drive.shiftTimer = spec.gearbox.shiftTime + spec.arcChange; shiftWait = ShiftPause * 1.4f; }
                else if (drive.gear > 1 && lower < top * fits) { drive.gear--; drive.shiftTimer = spec.gearbox.shiftTime * .6f; shiftWait = ShiftPause * (lower < top * .45f ? .55f : 1); }
            }
            // In a slide the engine sings a little higher than the road asks for, and never at its limit.
            float shaft = road / spec.radiusRear; return pulling ? shaft : Math.Clamp(omega, shaft, Math.Max(shaft, Math.Min(shaft * 1.12f, spec.upshift * .97f / Math.Max(1, Rpm(1, drive.gear) * spec.radiusRear))));
        }
        const float ShiftPause = .3f;

        // The walls of the circuit. A light touch costs a little, a hard one nearly everything; nothing turns the car along a wall for the driver.
        void ArcadeWalls(Vector3 com, Vector3 position, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            wallHit = wallScrape = 0; touchRest -= dt; if (!Touches(position, com, right, ahead, velocity, dt)) return; ref var c = ref corners[first]; bool r = c.right;
            touched = 0; var h = c.way; var inward = c.inward; float into = -Vector3.Dot(velocity, inward), along = Vector3.Dot(velocity, h);
            // The rail takes the way into it and gives nothing back: the car slides on along it (Hold).
            if (into > .3f) Jolt(inward, into, right, ahead, dt, 2.4f);
            if (touchRest <= 0 && into > 1) { float hard = Math.Max(0, into - spec.arcTouch), lost = Math.Min(spec.arcCrashMost, spec.arcCrash * hard * MathF.Sqrt(hard)); force -= h * (along * lost * spec.mass / dt); Jolt(-h, along * lost, right, ahead, dt); if (into > spec.arcStunFrom) stunned = Math.Max(stunned, Math.Min(Mix(1.4f, spec.arcStun, hands), (into - spec.arcStunFrom) * .06f)); touchRest = .35f; }
            // It rubs, and much less for him who steers away from it.
            bool off = steerWant * (r ? -1 : 1) > .15f; if (Math.Abs(along) > .5f) force -= h * (Math.Sign(along) * spec.mass * Math.Min(Math.Abs(along) * 2, Mix(spec.arcRubFree, spec.arcRub, hands)) * (off ? .25f : 1));
            // The body comes round to the way of the rail, softly and without swinging, however it has met it. Nearly square on the rail it stays as it is: then only backing out helps.
            float nose = -(ahead.X * inward.X + ahead.Z * inward.Z); if (nose > .3f) noseIn = true; float sg = Vector3.Dot(ahead, h) < 0 ? -1 : 1, turn = Turned(MathF.Atan2(h.X * sg, h.Z * sg) - heading) + (off ? .06f : throttle > .3f && steerWant * (r ? 1 : -1) < .15f ? spec.arcPeel : 0) * (r ? -1 : 1) * sg;
            if (Math.Abs(turn) < 1.35f && speed > 2) { float rate = Math.Clamp(turn * spec.arcAlign, -2.2f, 2.2f); torque += new Vector3(0, spec.inertiaYaw * Math.Clamp((rate - yawRate) * 16, -45, 45) * Math.Min(1, speed / 8), 0); }
            if (into > .6f) { wallHit = into; wallSide = r ? 1 : -1; } wallScrape = Math.Abs(along);
        }

        // A push at the height of the bumper rocks the body on its springs: way: where it goes, by: metres per second that it takes or gives. It leans towards what it has hit.
        void Jolt(Vector3 way, float by, Vector3 right, Vector3 ahead, float dt, float most = .9f)
        {
            float side = Vector3.Dot(way, right) * by, along = Vector3.Dot(way, ahead) * by;
            torque += ahead * (spec.inertiaRoll * spec.arcJolt * Math.Clamp(side * .35f, -most, most) / dt) - right * (spec.inertiaPitch * spec.arcJolt * Math.Clamp(along * .05f, -.6f, .6f) / dt);
        }

        // The nose against a wall, the foot on the gas and the wheel turned: the car backs out and turns to where the road goes. Gas alone does nothing.
        float pinned, freeing; int freeSide; bool noseIn;
        void Unpin(Vector3 ahead, float dt)
        {
            bool gas = throttle > .3f && Math.Abs(steerWant) > .2f && !reversing && brake < .1f; var h = circuit.open != null ? RoadWay() : circuit.Heading(s);
            // Where there is no road it turns to the side that the wheel points to.
            float off = h == Vector3.Zero ? Math.Sign(steerWant) * 1.5f : Turned(MathF.Atan2(h.X, h.Z) - heading);
            if (freeing <= 0)
            {
                pinned = noseIn && gas && Math.Abs(forward) < 2.5f ? pinned + dt : Math.Max(0, pinned - dt * 3); if (pinned < .25f) return; pinned = 0; freeing = 1.6f;
                freeSide = off > 0 ? 1 : -1;
            }
            freeing -= dt; if (!gas || freeing < 1.35f && Math.Abs(off) < .4f) { freeing = 0; return; }
            stunned = Math.Max(stunned, .03f); force -= ahead * (spec.mass * Math.Clamp((forward + 3.4f) * 8, -6, 17)); torque += new Vector3(0, spec.inertiaYaw * Math.Clamp((freeSide * 1.8f - yawRate) * 22, -40, 40), 0);
        }
    }
}
