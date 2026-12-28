using System;
using System.Numerics;
using ParozuDev.PacejkaPhysics.Core;

namespace ApexDrive
{
    /// <summary>
    /// ARCADE, the handling that the game starts with: a heavy car, driven by the person alone. The tyres hold up to a limit and
    /// then slip; the weight of the car presses them, so that braking loads the front and gas the rear; who brakes or gives gas has less left for the bend.
    /// Nothing follows the road: with the wheel let go the car goes straight on, and a wall stops it. The handbrake, the car in the air and the wheels
    /// that turn less at speed come from Arcade Car Physics by Sergey Makeev (github.com/SergeyMakeev/ArcadeCarPhysics, MIT licence).
    /// </summary>
    public sealed partial class CarSim
    {
        const float Degree = MathF.PI / 180; float slipFlight, slipHand, kicked, kickSide, hands, tailOut, across, outAge; bool pulled, wild; public bool airborne { get; private set; } public bool pulling { get; private set; }   // pulling: the hand brake is held; across: 0 to 1, it has thrown the car round and the car still slides across its way; wild: DRIFT is switched on
        public bool Arcade => helpers.arcade > 0;
        void ArcadeFresh() { slipFlight = slipHand = kicked = hands = held = tailOut = across = outAge = eased = hangs = hangPace = footAge = apart = reined = 0; sliding = false; airborne = noseIn = pulled = pulling = wild = false; pinned = freeing = shove = 0; }

        // What the hand brake and the DRIFT switch ask of the car.
        void Slides(ref Controls c, float dt)
        {
            if (!Arcade) { pulling = wild = false; across = outAge = 0; c.hand |= c.lever || c.drift && forward > 9 && Math.Abs(c.steer) > .25f; return; }
            // DRIFT is on: the rear steps out as soon as the wheel is turned at speed, and stays out while the wheel goes from one side to the other. Straight on the car drives as always.
            wild = c.drift; if (wild && forward > 8 && Math.Abs(c.steer) > (outAge > 0 ? .12f : .3f) && (outAge > 0 || c.throttle > .2f || c.brake > .2f && !c.ease)) outAge = .3f; else outAge = wild ? Math.Max(0, outAge - dt) : 0; c.hand |= outAge > 0;
            // The hand brake throws the car round. It lies across its way until the tyres have caught it again, also after the hand brake is let go.
            pulling = c.lever && speed > 2; if (pulling) { slipHand = 0; c.hand = false; }
            across = pulling && speed > 5 ? Math.Min(1, across + dt * 12) : speed < 4 || Math.Abs(slide) < (c.hand ? spec.arcHangSlow * spec.arcWild : .28f) ? Math.Max(0, across - dt * 6) : across; if (across > 0) c.hand = false; Ease(c, dt);
        }

        // The brake held in a fast bend: the rear tyres let go little by little, the longer it is held, the faster the car is and the further the wheel is turned. A tap only brakes. When the foot or the wheel comes back the tyres take hold again just as softly.
        // eased: 0 to 1, how free the rear is; hangs: how far it hangs out, radians, + when the wheel points to the right.
        float eased, hangs, hangPace, footAge, apart, reined; bool sliding; public float Eased => eased; float Loose => Math.Min(1, eased * 5);
        static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        void Ease(Controls c, float dt)
        {
            bool may = c.ease && !pulling && across <= 0 && !airborne && !c.back && speed > 4, both = may && c.brake > .2f && Math.Abs(c.steer) > .18f; float turned = Math.Abs(c.steer);
            // The thumb may cross the middle on its way to the other side without the slide being over.
            apart = both ? 0 : apart + dt; footAge = both ? footAge + dt : c.brake < .1f || apart > .35f || !may ? 0 : footAge;
            float fast = eased > .25f ? Smooth((forward - 8) / 8) : Smooth((forward - 15) / 12), want = sliding || !both ? 0 : Smooth((footAge - spec.arcEaseTap * (wild ? .6f : 1)) / (spec.arcEaseGrow * (wild ? .75f : 1))) * Smooth((turned - .15f) / .5f) * Smooth((c.brake - .15f) / .6f) * fast;
            if (may && !both && apart < .25f && c.brake > .2f) want = eased; eased += Math.Clamp(want - eased, -spec.arcEaseOut * dt, spec.arcEaseIn * dt); if (eased < .001f) { eased = 0; hangs = hangPace = 0; return; }
            // DRIFT and gas take over a slide where it is; at its end it comes back here, see ArcadeWheels.
            if (sliding) { hangs = tailOut; hangPace = 0; return; }
            float most = Mix(spec.arcEaseSlow, spec.arcEaseFast, Math.Clamp((speed - 14) / 42, 0, 1)) * (wild ? spec.arcWild : 1), ask = Math.Sign(c.steer) * Smooth((turned - .1f) / .8f) * most * Math.Min(1, want * 1.5f);
            // Like a weight on a soft spring: it starts softly, and arrives without swinging over.
            float pace = Math.Clamp((ask - hangs) * 4.5f, -spec.arcEaseTurn, spec.arcEaseTurn); hangPace += Math.Clamp(pace - hangPace, -4.5f * dt, 4.5f * dt); hangs += hangPace * dt;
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

        // His smoother step of how much of the handbrake still acts.
        float HandLeft() { float x = Math.Clamp(slipHand / spec.arcHandTime, 0, 1); return x * x * x * (x * (x * 6 - 15) + 10); }

        /// <summary>Hardest pull to the side at this speed, m/s². The air presses a fast car down, so it grows.</summary>
        public float ArcadeGrip(float v) => Mix(spec.arcSlow, spec.arcFast, Math.Clamp((v - 15) / 65, 0, 1)) * spec.easyMore * (1 - .22f * wet);
        /// <summary>How hard the brakes hold at this speed, m/s².</summary>
        public float ArcadeStop(float v) => Mix(spec.arcBrakeSlow, spec.arcBrakeFast, Math.Clamp((v - 15) / 65, 0, 1)) * (1 + (spec.easyBrake - 15) * .012f) * (1 - .22f * wet);
        /// <summary>How far the front wheels turn for a share of the hardest bend that the tyres hold at this speed, radians. So half a turn of the wheel is half of that bend; a full one is a little too much.</summary>
        public float ArcadeLock(float v, float share = 1)
        {
            v = Math.Max(Math.Abs(v), 1); share = Math.Clamp(share, 0, 1); float bite = 2 * MathF.Sin(MathF.Asin(share) / 3), kept = share * share; kept *= kept;
            return Math.Min(spec.mechanicalLock * MathF.Sqrt(share), MathF.Atan(spec.Wheelbase * ArcadeGrip(v) * share / (v * v)) + ((spec.arcPeakFront - spec.arcPeakRear) * bite + spec.arcOver * kept) * Math.Clamp(v / 12, 0, 1));
        }

        // How fast this car can be along the ideal line: what its own tyres hold in the bends, and before them what its own brakes can take away.
        // A weaker driver is slower in the bends, but he brakes as late as the others.
        float[] line; float lineWet, lineOf; int lineAge; const float LineStep = 4; public float bendShare = 1, brakeShare = .8f;
        public float ArcadePace(float at)
        {
            if (line == null || lineWet != wet || lineOf != bendShare || lineAge != circuit.Age)
            {
                int n = (int)(circuit.Length / LineStep); var q = line ?? new float[n]; lineAge = circuit.Age; lineWet = wet; lineOf = bendShare;
                for (int i = 0; i < n; i++) { float k = Math.Max(1e-5f, Math.Abs(circuit.LineBend(i * LineStep))), v = 95; for (int j = 0; j < 12; j++) v = .5f * (v + Math.Min(200, MathF.Sqrt(ArcadeGrip(v) * .97f / k))); q[i] = Math.Min(95, v * bendShare); }
                for (int i = 2 * n - 1; i >= 0; i--) { float next = q[(i + 1) % n]; q[i % n] = Math.Min(q[i % n], MathF.Sqrt(next * next + 2 * ArcadeStop(next) * brakeShare * LineStep)); }
                line = q;
            }
            float f = circuit.Wrap(at) / LineStep; int a = (int)f % line.Length; return Mix(line[a], line[(a + 1) % line.Length], f - MathF.Floor(f));
        }

        // A thumb on a glass turns the wheel to its end and leaves it there too long. When the car already goes to the side as fast as the room there allows, the wheel turns it no further.
        // It only ever takes away from what the hand does: without a hand on the wheel nothing steers, and nothing turns the car back.
        float Guard(float hand)
        {
            if (helpers.guard <= 0 || eased > .4f || !walls || forward < 12 || slipHand > 0 || across > 0 || Math.Abs(hand) < .05f) return 1; float side = Math.Sign(hand), at = circuit.Wrap(s + forward * spec.arcSee); var h = circuit.Heading(at);
            float go = forward * MathF.Sin(Turned(heading + slide - MathF.Atan2(h.X, h.Z))) * side, room = circuit.Edge(s, side > 0) - x * side - 1.3f, most = MathF.Sqrt(2 * spec.arcRoom * Math.Max(room, .05f));
            return 1 - helpers.guard * Math.Clamp((go - most) / 3 + .5f, 0, 1);
        }

        // How far the wheel is held to one side. Quick corrections to the left and right cost no speed, a wheel that stays at its end does.
        float held; float Held => held * steerWant > 0 ? Math.Min(Math.Abs(held), Math.Abs(steerWant)) : 0;

        void ArcadeSteer(Controls c, float dt)
        {
            float most = ArcadeLock(forward), want = Math.Clamp(c.steer, -1, 1); steerWant = want; held += (want - held) * Math.Min(1, dt / spec.arcHeld); hands = Math.Clamp(hands + (Math.Abs(want) > .15f ? 5 : -.8f) * dt, 0, 1); want *= Guard(want); want = Math.Sign(want) * ArcadeLock(forward, Math.Abs(want));
            // Only in a slide of the handbrake the driver's hands hold against it a little.
            if (forward > 7 && slipHand > 0) want += Math.Clamp(slide, -.5f, .5f) * .45f * HandLeft();
            // Without it they catch a rear that steps out by itself. That needs a slide: on a straight road nothing steers.
            if (forward > 7) want += Math.Sign(slide) * Math.Clamp(Math.Abs(slide) - spec.arcCatchFrom, 0, .35f) * spec.arcCatch * (1 - HandLeft()) * (1 - across) * (1 - Loose) + Math.Clamp(slide, -.6f, .6f) * .55f * Loose * (1 - HandLeft());
            // The wheel takes its time: a heavy car is not thrown from one side to the other.
            float full = Math.Max(most, .03f), rate = (Math.Abs(want) < Math.Abs(steerAngle) || want * steerAngle < 0 ? spec.arcBack : spec.arcTurn) * quick * full + .03f; steerAngle += Math.Clamp(want - steerAngle, -rate * dt, rate * dt);
        }

        // How much of its limit a tyre gives at this part of the angle where it holds best: it grows, and falls a little when the tyre slides.
        float Hold(float x) => x < 1 ? x * (1.5f - .5f * x * x) : Mix(1, spec.arcFall, Math.Min(1, (x - 1) / 2.5f));

        void ArcadeWheels(Controls c, Vector3 com, Vector3 right, Vector3 up, Vector3 ahead, Vector3 velocity, Vector3 spin, ReadOnlySpan<Vector3> hub, ReadOnlySpan<Vector3> normal, float engine, float dt)
        {
            int down = 0; for (int i = 0; i < 4; i++) if (wheels[i].grounded) down++; float v = Math.Abs(forward), gas = stunned > 0 ? 0 : throttle;
            bool hand = c.hand; handbrake = hand || pulling;
            // Who pulled out of the slide with gas ends it by letting go of the gas, also with DRIFT still held. The handbrake alone, without any gas, turns the car round a tight corner.
            if (hand && gas > .5f) pulled = true; else if (!hand && slipHand <= 0) pulled = false; if (hand && pulled && gas < .15f && !(wild && brake > .2f)) hand = false; if (hand) slipHand = spec.arcHandTime;
            // A person's slide ends softly, whatever ended it: the tyres take hold little by little from the angle that the car has just now. The brake in a slide of DRIFT makes it calmer, not wilder.
            if (c.ease) { if (hand && !sliding && eased > 0) tailOut = hangs; else if (!hand && sliding && across <= 0 && !pulling && v > 4) { eased = 1; hangs = Math.Clamp(-slide, -.9f, .9f); hangPace = Math.Clamp(yawRate - accelSide * 9.81f / Math.Max(speed, 6), -1.2f, 1.2f); slipHand = 0; } sliding = hand; } else sliding = false;
            reined += Math.Clamp((c.ease && hand ? Math.Min(1, brake * 1.2f) : 0) - reined, -4 * dt, 4 * dt); float left = HandLeft(); drift += ((hand && v > 6 ? 1 : left > .25f && Math.Abs(slide) > .12f ? .6f : eased * .9f) - drift) * Math.Min(1, dt * 8);
            airborne = down == 0;
            if (down == 0)
            {
                // Level in the air (his way comes from SuperTuxKart).
                slipFlight = 1; var axis = Vector3.Cross(up, Vector3.UnitY); var flat = new Vector3(spin.X, 0, spin.Z); torque += axis * (spec.inertiaPitch * 14f) - flat * (spec.inertiaPitch * 3.2f); for (int i = 0; i < 4; i++) { ref var w = ref wheels[i]; w.tyre.omega += ((gas > .1f ? Math.Max(v, 45) : v) / w.radius - w.tyre.omega) * Math.Min(1, dt * 3); w.side = w.along = w.use = 0; }
                return;
            }
            if (slipFlight > 0 && velocity.Y > 0 && up.Y > .8f) force -= Vector3.UnitY * (spec.mass * Math.Min(velocity.Y, 6) * 11 * Math.Min(1, slipFlight * 1.5f)); slipFlight = Math.Max(0, slipFlight - dt * 1.6f);
            if (!hand) slipHand = Math.Max(0, slipHand - dt * 1.1f);

            // Full gas with the wheel turned far, in a slow bend: the rear steps out a little, and comes back when the driver lifts or straightens the wheel.
            // Who turns the wheel the other way first gets the rear back; it is not thrown over to the other side.
            float kick = hand || left > 0 || across > 0 || eased > 0 || brake > .05f || v < 6 ? 0 : Math.Clamp((gas - .7f) * 5, 0, 1) * Math.Clamp((Math.Abs(steerWant) - .6f) * 3.3f, 0, 1) * Math.Clamp((spec.arcTailFast - v) * .1f, 0, 1); if (kicked < .02f) kickSide = Math.Sign(steerWant); else if (kickSide != Math.Sign(steerWant)) kick = 0; kicked += Math.Clamp(kick - kicked, (kickSide != Math.Sign(steerWant) ? -9 : -5) * dt, 2.4f * dt);

            // What the engine asks of a rear wheel, and what the brakes ask of all of them.
            float push = Math.Min(engine / spec.radiusRear * spec.arcPull, spec.mass * (spec.arcStart + (boosting ? 2.5f : 0))) * .5f; if (engine < 0) push = engine / spec.radiusRear * .5f; if (pulling) push = 0;
            // With the wheel at its end the engine gives only what the tyres have to spare: so the car stays in the bend, and pulls away as soon as the wheel opens.
            if (push > 0 && !hand && left <= 0 && across <= 0) push *= 1 - spec.arcSpare * Math.Clamp((Held - .7f) * 4, 0, 1) * Math.Clamp((v - 9) / 8, 0, 1); float stop = brake > .02f && speed > .3f ? spec.mass * ArcadeStop(v) * brake * Math.Clamp(speed / 1.2f, 0, 1) * Mix(1, spec.arcEaseStop, Math.Min(1, Math.Max(reined, eased * 1.6f))) : 0;
            // The weight that lies on the wheels. The springs get only a part of what the air presses. How far below the middle of the weight the tyres pull: so far that the springs lean and nod as much as they shall. A bend never lifts the inner wheels.
            float grip = ArcadeGrip(v), weight = spec.mass * 9.81f, air = spec.down * spec.aero * v * v, whole = weight + air * spec.arcSink, press = 1, used = 0, sideDrag = 0; for (int i = 0; i < 4; i++) press += wheels[i].press;
            float lowRoll = Math.Min(stiffRoll * spec.arcRoll * Degree, .72f * whole * spec.rearTrack) / (spec.mass * grip), lowNod = stiffNod * spec.arcNod * Degree / (spec.mass * ArcadeStop(v)), lowRise = stiffNod * spec.arcRise * Degree / (spec.mass * spec.arcStart);
            // Which part of it lies in front: brakes bring it there and gas takes it away, a little more or less while the body still swings. And how much there is at all: over a crest the whole car gets light.
            float onFront = wheels[0].press + wheels[1].press, swing = onFront / press - (weight * frontShare + air * spec.arcSink * .5f + (stop * lowNod - 2 * push * lowRise) / spec.Wheelbase) / whole, light = Math.Clamp(1 + spec.arcLight * (press / whole - 1), 0, 1.25f);
            float front = Math.Clamp((weight * frontShare + air * .5f + (stop - 2 * push) * spec.massY * .7f / spec.Wheelbase) / (weight + air) + spec.arcShift * swing, .1f, .9f);
            float brakes = brake * spec.arcTrail, lift = hand || left > 0 || across > 0 ? 0 : (1 - Loose) * spec.arcLift * Math.Clamp(1 - gas * 2.5f, 0, 1) * Math.Clamp((v - 6) / 12, 0, 1) * Mix(1, .45f, Math.Clamp((v - 35) / 25, 0, 1)) * Math.Clamp(1.4f - Math.Abs(slide) * 9, 0, 1); var way = speed > 1 ? velocity / speed : ahead;
            // Lift: the engine holds the rear wheels back, so they have less left for the bend and the nose tucks in; it fades as the rear steps out. Gas does the same in slow bends, in fast ones the air presses the rear down.
            float power = spec.arcPower * Mix(1, spec.arcPowerFast, Math.Clamp((v - 22) / 34, 0, 1));
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; bool f = i < 2; w.steer = f ? Ackermann(steerAngle, i == 1) : 0; if (!w.grounded) { w.side = w.along = 0; w.use = 0; continue; }
                float cs = MathF.Cos(w.steer), sn = MathF.Sin(w.steer); var n = normal[i]; var fw = ahead * cs + right * sn; fw = Vector3.Normalize(fw - n * Vector3.Dot(fw, n)); var rt = Vector3.Cross(n, fw); var at = hub[i] - n * w.radius; var pv = velocity + Vector3.Cross(spin, at - com); float vf = Vector3.Dot(pv, fw), vr = Vector3.Dot(pv, rt);
                // How much it can hold: its share of the weight, now. Less after a jump, on paint and in the gutter, and at the rear with the handbrake.
                float share = Math.Min((f ? front : 1 - front) * w.press / Math.Max(1, f ? onFront : press - onFront), .6f) * light, hold = w.surface == Surface.Kerb ? .96f : w.surface == Surface.Paint ? .94f : w.surface == Surface.Gutter ? .8f : w.surface == Surface.Grass ? .72f : w.surface == Surface.Gravel ? .64f : 1; if (slipFlight > 0) hold *= Mix(1, .3f, slipFlight); if (left > 0) hold *= Mix(1, f ? 1 : Mix(spec.arcHandHold, spec.arcEaseHold, reined), left); if (!f) hold *= Mix(1, spec.arcEaseHold, eased * (1 - left)); if (!f) hold *= (1 - .12f * kicked) * (pulling ? spec.arcLeverHold : 1); if (!pulling) hold *= 1 + across * spec.arcAcrossMore;
                float most = spec.mass * grip * share * hold * (f ? spec.arcFront : 2 - spec.arcFront) + 1;
                // Along: gas never spins the wheels away, but it takes from what is left for the side. So do the brakes.
                float along = f ? 0 : push > 0 ? Math.Min(push * (1 - spec.arcHandGas * left), spec.mass * grip * share * 1.25f) : push, part = Math.Clamp(Math.Max(Math.Max(brakes, f ? 0 : lift), along / Math.Max(1, spec.mass * grip * share * 1.25f) * power * (1 - .6f * left)), 0, .95f), side = MathF.Sqrt(1 - part * part); if (!f) side = Math.Max(side, spec.arcGrab * (1 - left));
                if (along != 0) AddAt(fw * along, at + up * (Vector3.Dot(com - at, up) - lowRise), com); if (stop > 0) AddAt(way * (-stop * share * Math.Min(1, hold * 1.1f)), at + up * (Vector3.Dot(com - at, up) - lowNod) - right * (mine ? spec.arcEven * Vector3.Dot(at - com, right) : 0), com);
                // To the side: as far as the tyre is turned against its way. In a car that nearly stands it only holds.
                float peak = f ? spec.arcPeakFront : spec.arcPeakRear, angle = MathF.Atan2(vr, Math.Max(5, Math.Abs(vf))), x = Math.Abs(angle) / peak, pull = -Math.Sign(vr) * Math.Min(most * side * Hold(x), Math.Abs(vr) * spec.mass * .25f * 30f); used = Math.Max(used, x); w.side = pull; w.along = along; w.slipAngle = Math.Sign(angle) * x * .135f; w.use = Math.Min(2.4f, MathF.Sqrt(x * x + part * part * .4f));
                AddAt(rt * pull, at + up * (Vector3.Dot(com - at, up) - lowRoll), com); sideDrag += Vector3.Dot(rt, way) * pull;
                // Turning speed of the wheel, for the eye: it spins with the handbrake and gas, stands with the handbrake alone.
                float roll = pulling && !f ? 0 : across > .3f && !f && gas > .3f ? Math.Max(vf, 0) + 9 : hand && !f ? gas > .3f ? vf + 14 : 0 : brake > .9f && !helpers.antiLock ? vf * .3f : f && brake > .8f ? vf * .8f : vf + (part > .8f && !f && gas > .5f ? 2.5f : 0); w.tyre.omega += (roll / w.radius - w.tyre.omega) * Math.Min(1, dt * 18); w.slipRatio = (w.tyre.omega * w.radius - vf) / Math.Max(4, Math.Abs(vf)); w.locked = !f && (pulling || hand && gas < .3f && v > 3); if (Math.Abs(w.slipRatio) > .2f && !f) w.use = Math.Max(w.use, 1.5f);
                w.temperature += (Math.Clamp(Math.Abs(pull * vr), 0, 90000) / 90000f * 2.2f - w.temperature * .35f) * dt;
            }
            // The boost pushes the whole car, at any speed but the very highest.
            if (boosting) force += ahead * (spec.mass * spec.arcBoost * down * .25f * Math.Clamp((spec.arcBoostTop - v) / 12, 0, 1));
            // Off the grid at the right moment: a push that fades away.
            if (shove > 0) { if (gas > .3f) force += ahead * (spec.mass * shove * down * .25f); shove = Math.Max(0, shove - dt * 2.4f); }
            // It leans, but it does not fall over, whatever hits it.
            { var n = normal[0] + normal[1] + normal[2] + normal[3]; n /= n.Length(); var back = Vector3.Cross(up, n); float off = back.Length(), much = MathF.Atan2(off, Vector3.Dot(up, n)) - .14f; if (much > 0 && off > .01f) torque += back * (spec.inertiaRoll * Math.Min(much, .5f) * 900 / off) - (spin - n * Vector3.Dot(spin, n)) * (spec.inertiaRoll * 14 * Math.Min(1, much * 8)); }
            load += (used - load) * Math.Min(1, dt * 20); // In a slide the tyres hold the car back, for they stand across its way. With gas the engine makes up for most of it: the car goes round the bend sideways and keeps its pace.
            if (left > 0 && gas > .1f && sideDrag < 0) force -= way * (sideDrag * spec.arcGlide * left * gas); float on = down * .25f; var low = com - up * (spec.massY * .5f);
            if (eased > 0 && left <= 0 && sideDrag < 0) force -= way * (sideDrag * spec.arcEaseGlide * eased);
            // A wide slide takes speed away.
            if (left > 0 && speed > 6) force -= way * (spec.mass * spec.arcScrub * Math.Min(1, Math.Abs(slide) * 1.8f) * left * on);
            // The handbrake alone holds too, a little. Without gas the engine holds the car back.
            if (hand && gas < .3f && speed > .5f) AddAt(way * (-spec.mass * 6f * on), low, com);
            // After it, with gas, the tyres that slide pull the way of the car round to its nose, and it keeps a part of its pace.
            if (across > 0 && !pulling && gas > .1f && speed > 4) { if (sideDrag < 0) force -= way * (sideDrag * spec.arcAcrossKeep * across * gas); var to = ahead - way * Vector3.Dot(ahead, way); float wide = to.Length(); if (wide > .05f) force += to * (spec.mass * spec.arcAcrossPull * Math.Min(1, wide * 2) / wide * across * gas * on); }
            // The hand brake locks the rear wheels.
            if (pulling && speed > .5f) AddAt(way * (-spec.mass * spec.arcLever * on * Math.Clamp(speed / 2, 0, 1)), low, com);
            // The front tyres scrub when the wheel is at its end at speed: the car gets slower until it can take the bend.
            float bite = left > 0 || across > 0 || eased > .1f ? 0 : Math.Clamp((Held - .75f) * 5, 0, 1) * Math.Clamp((v - 26) / 20, 0, 1); if (bite > 0) force -= way * (spec.mass * spec.arcBite * bite * on);
            if (gas < .05f && !reversing && brake < .05f) force -= way * (spec.mass * (.6f + speed * .02f) * on * Math.Clamp(speed / 1.5f, 0, 1));
            if (v > 5 && left < .5f && across < .5f && eased < .2f)
            {
                float still = 1 - Loose;
                // The body does not swing: what it turns faster than the tyres can bend its way is taken out softly.
                float can = grip * 1.12f / v, more = Math.Abs(yawRate) - can; if (more > 0) torque -= Vector3.UnitY * (spec.inertiaYaw * Math.Sign(yawRate) * Math.Min(more * 9, 22) * (1 - left * 2) * (1 - kicked) * still);
                torque -= Vector3.UnitY * (spec.inertiaYaw * (yawRate * spec.arcSteady + (yawRate - Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -2.5f, 2.5f)) * spec.arcCalm) * (1 - left * 2) * (1 - kicked) * still);
                if (kicked > .01f) { float turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.6f, 1.6f), rate = turnWay + (slide + kickSide * spec.arcTail * kicked) * 5; torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * 7, -18, 18) * kicked); }
                // The rear may step out, but the car does not turn round.
                float over = Math.Abs(slide) - spec.arcLoose; if (over > 0) torque += Vector3.UnitY * (spec.inertiaYaw * (Math.Sign(slide) * Math.Min(over, .7f) * 20 - yawRate * 2.2f * Math.Min(1, over * 5)) * (1 - left) * still);
            }
            // DRIFT: the wheel says how far the rear hangs out. It goes there softly, stays there, follows the wheel to the other side, and comes back behind the nose when DRIFT or the gas is let go. It never turns round.
            float ask = hand && v > 6 ? Math.Sign(steerWant) * Math.Clamp((Math.Abs(steerWant) - .1f) * 1.4f, 0, 1) * Mix(spec.arcHangSlow, spec.arcHangFast, Math.Clamp((speed - 12) / 45, 0, 1)) * (wild ? spec.arcWild : 1) * (1 - .15f * reined) * Math.Clamp((v - 6) / 6, 0, 1) : 0; tailOut += (ask - tailOut) * Math.Min(1, dt * (c.ease && Math.Abs(ask) < .05f ? 5.5f : 9));
            if (left > .02f && v > 4) { float turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.6f, 1.6f), rate = turnWay + (slide + tailOut) * (5 + 2.5f * reined); torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * 9, -26, 26) * Math.Min(1, left * 2)); }
            // The brake held in a bend: the same, but softer, and it follows a rear that takes its time.
            if (eased > 0 && v > 4 && left < 1 && across <= 0) { float turnWay = Math.Clamp(accelSide * 9.81f / Math.Max(speed, 6), -1.6f, 1.6f), rate = turnWay + hangPace + (slide + hangs) * spec.arcEaseHand; torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * spec.arcEaseFirm, -30, 30) * Loose * (1 - Math.Min(1, left * 2))); }
            // The hand brake: the wheel says how far the car comes round, up to right across its way. Let go, the nose stays where it points, the hands turn it a little, and the tyres bend the way of the car towards it.
            if (across > .02f && speed > 3)
            {
                float turnWay = Math.Clamp((accelSide * forward - accelForward * sideways) * 9.81f / Math.Max(speed * speed, 36), -1.6f, 1.6f), most = Mix(spec.arcLeverSlow, spec.arcLeverFast, Math.Clamp((speed - 42) / 36, 0, 1)), turned = Math.Abs(steerWant), rate;
                if (pulling) rate = turnWay + (turned < .15f && Math.Abs(slide) > .25f ? 0 : Math.Clamp((slide + Math.Sign(steerWant) * Math.Clamp((turned - .08f) * 2, 0, 1) * most) * 5, -spec.arcLeverTurn, spec.arcLeverTurn));
                else { rate = steerWant * Mix(1, .35f, Math.Clamp((Math.Abs(slide) - .3f) * 2, 0, 1)); if (Math.Abs(slide) > most && rate * slide < 0) rate = turnWay; }
                torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp((rate - yawRate) * 12, -42, 42) * across);
            }
        }

        // The boost: a store that is empty after a few seconds and fills by driving well: in the slipstream, in a slide, a little on the brakes. The race adds more for places won.
        void ArcadeStore(float dt)
        {
            if (boosting) { charge = Math.Max(0, charge - dt / spec.arcBoostTime); return; }
            float fill = 1 / 45f; if (forward > 20) fill += .10f * Math.Clamp(slipstream * 1.5f, 0, 1) + .05f * brake; if (speed > 10 && (slipHand > 0 || across > 0)) fill += Math.Clamp((Math.Abs(slide) - .1f) * 6, 0, 1) * (.09f + .28f * Math.Min(.5f, Math.Abs(slide))); charge = Math.Min(1, charge + fill * dt);
        }
        /// <summary>Fills the store of the boost, share of a full one.</summary>
        public void Fill(float share) => charge = Math.Clamp(charge + share, 0, 1);

        // The walls of the circuit. A light touch costs a little, a hard one nearly everything; nothing turns the car along a wall for the driver.
        void ArcadeWalls(Vector3 com, Vector3 position, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            wallHit = wallScrape = 0; touchRest -= dt; if (!walls || Math.Abs(x) < Math.Min(circuit.WallLeft(s), circuit.WallRight(s)) - 3.4f) return; float over = 0; bool r = false; float ws = s;
            for (int i = 0; i < 4; i++) { var p = position + right * ((i & 1) == 0 ? -spec.halfWidth : spec.halfWidth) + ahead * (i < 2 ? spec.noseZ : spec.tailZ); float ps = s; circuit.Locate(p, ref ps, out float px); bool q = px > 0; float o = Math.Abs(px) - (q ? circuit.WallRight(ps) : circuit.WallLeft(ps)); if (o > over) { over = o; r = q; ws = ps; } }
            if (over <= 0) return; var h = circuit.Heading(ws); var inward = new Vector3(h.Z, 0, -h.X) * (r ? -1 : 1); float into = -Vector3.Dot(velocity, inward), along = Vector3.Dot(velocity, h); float push = Math.Max(0, into * (1.12f + spec.arcBounce) + Math.Min(2.5f, over * 10)); force += inward * (spec.mass * Math.Min(push / dt * .5f, 900)); Jolt(inward, Math.Min(push, 900 * dt) * .5f, right, ahead, dt);
            if (touchRest <= 0 && into > 1) { float hard = Math.Max(0, into - spec.arcTouch * hands), lost = Math.Min(Mix(.92f, spec.arcCrashMost, hands), Mix(.035f * hard, spec.arcCrash * hard * MathF.Sqrt(hard), hands)); force -= h * (along * lost * spec.mass / dt); Jolt(-h, along * lost, right, ahead, dt); float from = Mix(5, spec.arcStunFrom, hands); if (into > from) stunned = Math.Max(stunned, Math.Min(Mix(2.2f, spec.arcStun, hands), (into - from) * .06f)); touchRest = .35f; }
            // It rubs, and much less for him who steers away from it.
            bool off = steerWant * (r ? -1 : 1) > .15f; if (Math.Abs(along) > .5f) force -= h * (Math.Sign(along) * spec.mass * Math.Min(Math.Abs(along) * 2, Mix(11, spec.arcRub, hands)) * (off ? .25f : 1));
            float nose = -(ahead.X * inward.X + ahead.Z * inward.Z); if (nose > .3f) noseIn = true; float sg = along < 0 ? -1 : 1, turn = Turned(MathF.Atan2(h.X * sg, h.Z * sg) - heading) + (off ? (r ? -.06f : .06f) * sg : 0), light = off ? 1 : Math.Clamp(1.7f - Math.Abs(turn) * Mix(5, spec.arcAlign, hands), 0, 1);
            if (Math.Abs(turn) < 1.2f && forward > 0) torque += new Vector3(0, spec.inertiaYaw * (Math.Clamp(turn * 45, -30, 30) * light - yawRate * 9), 0);
            if (into > .6f) { wallHit = into; wallSide = r ? 1 : -1; } wallScrape = Math.Abs(along);
        }

        // A push at the height of the bumper rocks the body on its springs: way: where it goes, by: metres per second that it takes or gives. It leans towards what it has hit.
        void Jolt(Vector3 way, float by, Vector3 right, Vector3 ahead, float dt)
        {
            float side = Vector3.Dot(way, right) * by, along = Vector3.Dot(way, ahead) * by;
            torque += ahead * (spec.inertiaRoll * spec.arcJolt * Math.Clamp(side * .35f, -.9f, .9f) / dt) - right * (spec.inertiaPitch * spec.arcJolt * Math.Clamp(along * .05f, -.6f, .6f) / dt);
        }

        // The nose against a wall, the foot on the gas and the wheel turned: the car backs out and turns to where the road goes. Gas alone does nothing.
        float pinned, freeing; int freeSide; bool noseIn;
        void Unpin(Vector3 ahead, float dt)
        {
            bool gas = throttle > .3f && Math.Abs(steerWant) > .2f && !reversing && brake < .1f; var h = circuit.Heading(s); float off = Turned(MathF.Atan2(h.X, h.Z) - heading);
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
