using System;
using System.Numerics;
using ParozuDev.PacejkaPhysics.Core;

namespace ApexDrive
{
    /// <summary>What the driver does. steer -1 (left) to 1, pedals 0 to 1.</summary>
    public struct Controls
    {
        public float steer, throttle, brake; public bool boost, flap, back, hand, lever, drift, ease; public int shift;   // back: roll backwards; hand: hold the rear out in a slide, now; lever: the hand brake, that throws the car round; drift: the DRIFT switch is on, the car slides whenever it turns; ease: the brake held in a fast bend lets the rear go little by little
    }

    /// <summary>Which helpers are on.</summary>
    [Serializable]
    public struct Helpers
    {
        public bool traction, antiLock, automatic; public float stability, steering, keep, even, easy, arcade, guard;   // keep: with gas a bend takes no speed away; even: half the wheel gives half the bend; easy: see EasyDrive.cs; arcade: see ArcadeDrive.cs; guard: a turned wheel does not throw the heavy car into the wall on that side
        public static Helpers Easy => new Helpers { traction = true, antiLock = true, automatic = true, stability = 1f, steering = 1f };
        public static Helpers Mine => new Helpers { traction = true, antiLock = true, automatic = true, stability = 1f, steering = 1f, keep = 1f, even = 1f };
        public static Helpers Thumbs => new Helpers { traction = true, antiLock = true, automatic = true, stability = 1f, steering = 1f, keep = 1f, even = 1f, easy = 1f };
        public static Helpers Arcade => new Helpers { traction = true, antiLock = true, automatic = true, stability = 1f, arcade = 1f, guard = 1f };
        public static Helpers Pro => new Helpers { traction = false, antiLock = true, automatic = true, stability = .25f, steering = .5f };
    }

    /// <summary>
    /// A Formula car: four Pacejka tyres with relaxation and their own turning speed, springs with roll bars,
    /// downforce that grows with the speed, an engine with eight gears, a store of electric power.
    /// Unity's Rigidbody moves the body; this class works out the forces on it, one step at a time.
    /// Tyres, springs, gearbox and air come from the library Pacejka Physics (Packages/com.parozudev.pacejkaphysics).
    /// </summary>
    public sealed partial class CarSim
    {
        public struct Wheel
        {
            public TireState tyre; public SuspensionState spring;
            public Vector3 mount;                    // where it hangs on the car when its spring is long
            public float radius, load, press, side, along;  // newtons; press: the load without the trembling of the road, what the rubber feels
            public float slipAngle, slipRatio, s, x, height, steer, temperature;
            public Surface surface; public bool grounded, locked;
            /// <summary>How far beyond its best the tyre is asked, 1 is the limit.</summary>
            public float use;
        }

        public readonly Wheel[] wheels = new Wheel[4];           // front left, front right, rear left, rear right
        public readonly CarSpec spec; public readonly Circuit circuit;
        public Helpers helpers = Helpers.Easy;

        public DrivetrainState drive;
        public float s, x;                                        // place on the circuit
        public float charge = 1f, wet, shove;                            // store of the electric power 0 to 1, water on the road 0 to 1
        public float speed, forward, sideways, yawRate, slide, heading; // metres per second, radians
        public float throttle, brake, steerAngle, engineLoad;
        public bool boosting, flapOpen, reversing, handbrake;
        public float wallHit, wallScrape; public int wallSide;    // of this step: metres per second into the wall, along it
        public float accelForward, accelSide;                     // felt by the driver, in g
        public float slipstream;                                  // 0 to 1, less air behind another car
        public float gripScale = 1f, launch, leap; public bool walls = true; public bool mine; public float quick = 1f;   // quick: how fast the front wheels follow the hand, share of what the car has; mine: a person drives, and the brakes hold left and right alike, so that they never turn the car out of a bend
        public float drift;                                       // 0 to 1: the driver asks the rear to step out

        // The answer of a step, for the Rigidbody.
        public Vector3 force, torque;

        public float PressTime = .07f; Vector3 lastVelocity; TireModelParams front, rear; float shiftWait, calmYaw, stunned, wounded, loose, steerWant;   // stunned: seconds without engine after a hard knock

        public CarSim(CarSpec spec, Circuit circuit)
        {
            this.spec = spec; this.circuit = circuit;
            for (int i = 0; i < 4; i++)
            {
                bool f = i < 2; float side = i % 2 == 0 ? -1 : 1;
                wheels[i].radius = f ? spec.radiusFront : spec.radiusRear;
                wheels[i].mount = new Vector3(side * (f ? spec.frontTrack : spec.rearTrack), 0, f ? spec.frontAxle : spec.rearAxle);
            }
            front = Tyre(spec.gripFront, spec.peakAngleFront); rear = Tyre(spec.gripRear, spec.peakAngleRear);
            float g = 9.81f, wf = spec.mass * g * (spec.massZ - spec.rearAxle) / spec.Wheelbase / 2, wr = spec.mass * g / 2 - wf;
            spec.front.preload = Suspension.PreloadFor(wf, 1, spec.front.stiffness, spec.sagFront);
            spec.rear.preload = Suspension.PreloadFor(wr, 1, spec.rear.stiffness, spec.sagRear);
            drive.gear = 1; drive.engineRpm = spec.engine.idleRpm; ArcadeSprings();
        }

        TireModelParams Tyre(float grip, float peakAngle)
        {
            const float C = 1.45f, load = 2400f; float stiff = MathF.Tan(MathF.PI / (2 * C)) * C * grip / peakAngle;
            var lat = SimplifiedMotoTireParams.PacejkaRear;
            lat.Fz0 = load; lat.d1 = stiff; lat.d2 = stiff * .82f; lat.d3 = 0; lat.d4 = grip; lat.d5 = lat.d6 = lat.d7 = 0; lat.d8 = C; lat.f1 = .00012f; lat.f2 = .00004f;
            var lon = LongitudinalMFParams.SharpRear180_55; lon.Fz0 = load; lon.pDx1 = spec.gripAlong; lon.pDx2 = 0; lon.pKx1 = 36f; lon.pKx2 = -1.5f; lon.pKx3 = 0;
            var tr = TransientParams.Default; tr.longitudinalCarcassStiffness = 420000f; tr.lowSpeedThreshold = 2.5f; tr.lowSpeedDampingLongitudinal = 9000f; tr.lowSpeedDampingLateral = 9000f; tr.carcassDampingLateral = 1800f;
            return new TireModelParams { longitudinal = lon, lateral = lat, lateralModel = LateralTireModel.Simplified, transient = tr, wheelInertia = spec.wheelInertia };
        }

        /// <summary>Puts the car on the road, standing.</summary>
        public void Place(float at, float side, out Vector3 position, out Quaternion rotation, float speed = 0)
        {
            s = circuit.Wrap(at); x = side; soft = Arcade ? 1 : 0; { var hh = circuit.Heading(s); heading = MathF.Atan2(hh.X, hh.Z); } circuit.Ground(s, x, out _, out var up); position = circuit.Point(s, x); var h = circuit.Heading(s);
            var right = Vector3.Normalize(Vector3.Cross(up, h)); h = Vector3.Cross(right, up); rotation = Look(right, up, h);
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; w.tyre = TireState.Rolling(speed, w.radius); w.spring = new SuspensionState { compression = Sag(i) }; w.s = s; w.x = x; w.load = w.press = spec.mass * 2.375f;
            }
            drive = new DrivetrainState { gear = 1, engineRpm = spec.engine.idleRpm }; lastVelocity = h * speed; steerAngle = 0; throttle = brake = 0; boosting = flapOpen = false; wallHit = wallScrape = 0; stunned = wounded = calmYaw = partTime = partRest = 0; EasyFresh(); ArcadeFresh();
            if (speed > 5) { drive.gear = spec.gearbox.gears.Length; while (drive.gear > 1 && Rpm(speed, drive.gear) < spec.downshift * 1.14f) drive.gear--; drive.clutch = ClutchState.Locked; drive.engineRpm = Rpm(speed, drive.gear); }
        }

        float Rpm(float speed, int gear) => speed / spec.radiusRear * Transmission.TotalRatio(spec.gearbox, gear) * Transmission.RadPerSecToRpm;

        static Quaternion Look(Vector3 r, Vector3 u, Vector3 f) => Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(new Matrix4x4(r.X, r.Y, r.Z, 0, u.X, u.Y, u.Z, 0, f.X, f.Y, f.Z, 0, 0, 0, 0, 1)));

        /// <summary>Hardest bend that the tyres can follow at this speed, 1/metres.</summary>
        public float TightestBend(float v)
        {
            float g = 9.81f + spec.down * spec.aero * v * v / spec.mass; return Math.Min(spec.tightest, GripNow * spec.gripFront * .93f * g / Math.Max(v * v, 9f));
        }
        /// <summary>The bend that a full turn of the wheel gives at this speed, 1/metres.</summary>
        public float FullBend(float v) { if (Arcade) { v = Math.Max(Math.Abs(v), 1); return Math.Min(MathF.Tan(spec.mechanicalLock) / spec.Wheelbase, ArcadeGrip(v) * .95f / (v * v)); } if (helpers.easy <= 0) return TightestBend(v); v = Math.Max(v, 3); return Math.Min(1 / spec.easyRound, EasyGrip(v) * .95f / (v * v)); }
        /// <summary>How fast this car can be at a place of the circuit when it wants to stay on the road.</summary>
        public float Allowed(float at) { if (Arcade) return ArcadePace(at); float v = circuit.LineSpeed(at) * MathF.Sqrt(Math.Max(.4f, 1 - .27f * wet)); return helpers.easy <= 0 ? v : v * Mix(1.42f, 1.12f, Math.Clamp((v - 22) / 48, 0, 1)); }
        /// <summary>The engine is away for a moment after a hard knock.</summary>
        public bool Stunned => stunned > 0;
        float GripNow => gripScale * (1 - .27f * wet);

        /// <summary>One step. position: middle of the car on the ground.</summary>
        public void Step(Controls c, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 spin, float dt)
        {
            Vector3 right = Vector3.Transform(Vector3.UnitX, rotation), up = Vector3.Transform(Vector3.UnitY, rotation), ahead = Vector3.Transform(Vector3.UnitZ, rotation);
            Vector3 com = position + up * spec.massY + ahead * spec.massZ; force = torque = Vector3.Zero;
            circuit.Locate(position, ref s, out x);
            speed = velocity.Length(); forward = Vector3.Dot(velocity, ahead); sideways = Vector3.Dot(velocity, right); yawRate = Vector3.Dot(spin, up);
            heading = MathF.Atan2(ahead.X, ahead.Z);
            slide = across > 0 && speed > 3 ? MathF.Atan2(sideways, forward) : Math.Abs(forward) > 3 ? MathF.Atan2(sideways, Math.Abs(forward)) : 0; Slides(ref c, dt);
            var a = (velocity - lastVelocity) / dt; lastVelocity = velocity; accelForward += (Vector3.Dot(a, ahead) / 9.81f - accelForward) * .2f; accelSide += (Vector3.Dot(a, right) / 9.81f - accelSide) * .2f;

            easy = helpers.easy <= 0 ? 0 : Math.Clamp((forward - 1.5f) / 3.5f, 0, 1); if (Arcade) { ArcadeSteer(c, dt); Pedals(c, dt); } else { Steer(c, dt); Pedals(c, dt); } reversing = c.back && forward < 1.5f; if (reversing) { brake = throttle = 0; }
            // Brake and wheel together let the rear come round a little: the nose bites into the bend.
            if (helpers.keep > 0) { float ask = c.hand && forward > 7 ? 1 : forward > 16 ? .42f * Math.Clamp((brake - .3f) * 2.5f, 0, 1) * Math.Clamp((Math.Abs(c.steer) - .45f) * 2.5f, 0, 1) * Math.Clamp(1.9f - Math.Abs(slide) * 9f, 0, 1) : 0; drift += Math.Clamp(ask - drift, -3.4f * dt, 6 * dt); handbrake = c.hand && forward > 1; }

            // --- Springs. Both sides of an axle hold each other through the roll bar.
            soft += Math.Clamp((Arcade ? 1 : 0) - soft, -1.2f * dt, 4 * dt);
            Span<Vector3> hub = stackalloc Vector3[4], normal = stackalloc Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; bool f = i < 2; var sp = Springs(f); var ty = f ? spec.tyreFront : spec.tyreRear;
                // The spring is pressed by its sag when the car stands: then the wheel touches the ground.
                float sag = Sag(i), rest = spec.mass * 2.375f / ty.stiffness;
                hub[i] = position + right * w.mount.X + ahead * w.mount.Z + up * (w.radius - sag - rest - spec.ride);
                circuit.Locate(hub[i], ref w.s, out w.x); circuit.Ground(w.s, w.x, out float ground, out normal[i]); w.surface = circuit.On(w.s, w.x);
                float cos = Math.Max(.4f, Vector3.Dot(up, normal[i])), high = (hub[i].Y - ground) * normal[i].Y;
                float pen = w.radius - high - w.spring.compression * cos, rate = -Vector3.Dot(velocity + Vector3.Cross(spin, hub[i] - com), normal[i]);
                var o = Suspension.Step(ref w.spring, sp, ty, dt, pen > 0, pen, rate, cos, 0); w.load = o.Fz; w.grounded = o.Fz > 0; w.height = w.spring.compression;
                float push = o.springForce;
                // Hard rubber at the end of the way.
                float over = w.spring.compression - Mix(sp.travel * .86f, softSag + spec.arcTravel * .8f, soft); if (over > 0) { float hard = over * (500000f - 250000f * soft) + soft * 4000f * Math.Max(0, w.spring.velocity); push += hard; if (w.grounded) w.load += hard * soft; if (soft > .5f) thud = Math.Max(thud, w.spring.velocity); }
                // At the very end of the way the tyre alone carries what lies on it.
                if (soft > 0 && o.bottomedOut) push = Math.Max(push, o.Fz * soft);
                if (!w.grounded) push = 0;
                AddAt(normal[i] * Math.Min(push, 42000f), hub[i], com);
            }
            for (int axle = 0; axle < 2; axle++)
            {
                int l = axle * 2, r = l + 1; float k = (axle == 0 ? spec.rollBarFront : spec.rollBarRear) * (1 - soft), d = (wheels[l].spring.compression - wheels[r].spring.compression) * k;
                d = Math.Clamp(d, -Math.Min(9000, wheels[r].load), Math.Min(9000, wheels[l].load + 1)); // a bar cannot lift a wheel that carries nothing
                AddAt(up * d, hub[l], com); AddAt(up * -d, hub[r], com);
                wheels[l].load = Math.Max(0, wheels[l].load + d); wheels[r].load = Math.Max(0, wheels[r].load - d);
            }

            // A wheel that has been in the air for a second presses with nothing: ever smaller numbers would end as no number at all in the tyre model.
            for (int i = 0; i < 4; i++) { ref var w = ref wheels[i]; w.press = w.grounded ? w.press + (w.load - w.press) * Math.Min(1, dt / PressTime) : w.press * (1 - Math.Min(1, dt / PressTime) * .5f); if (w.press < 1) w.press = 0; }

            // --- Engine and gearbox. The two rear wheels share one shaft, with a differential.
            float omega = Math.Max(0, (wheels[2].tyre.omega + wheels[3].tyre.omega) * .5f); if (stunned > 0) stunned -= dt; else wounded = 0; float gas = stunned > 0 ? 0 : throttle * (1 - loose); var e = spec.engine; int before = drive.gear;
            if (c.shift != 0 && !helpers.automatic && drive.shiftTimer <= 0) { drive.gear = Math.Clamp(drive.gear + c.shift, 1, spec.gearbox.gears.Length); drive.shiftTimer = spec.gearbox.shiftTime; }
            if (shiftWait > 0) shiftWait -= dt;
            // A knock can take most of the speed at once. The clutch then keeps the engine turning, and the gearbox alone would stay in a high gear without pull.
            float pace = across > 0 ? Math.Max(forward, speed * .8f) : forward; if (helpers.automatic) while (drive.gear > 1 && Rpm(Math.Max(pace, omega * spec.radiusRear), drive.gear) < spec.downshift * .62f) drive.gear--;
            // Two gears down in one bend, but not at once.
            float down = shiftWait > 0 ? 0 : spec.downshift * (1 + .1325f * brake);
            // With DRIFT and the hand brake the rear wheels spin faster than the car goes, or stand still. The gearbox stays in its gear and the engine sings near its top, it does not hunt up and down.
            float shaft = omega; if (Arcade && (c.hand || across > 0) && helpers.automatic && pace > 4) { float road = pace / spec.radiusRear; shaft = Math.Clamp(omega, road, Math.Max(spec.upshift * .94f / (Rpm(1, drive.gear) * spec.radiusRear), road)); }
            var d2 = Drivetrain.Step(ref drive, e, spec.gearbox, gas, shaft, helpers.automatic, spec.upshift, down, false, dt); if (drive.gear != before) shiftWait = drive.gear < before ? .13f : .3f;
            float engine = d2.wheelTorque * (d2.wheelTorque > 0 ? spec.power : 1); if (!Arcade) engine = Math.Min(engine, spec.launch * spec.power); engineLoad = d2.engineTorque > 0 ? gas : 0;
            boosting = c.boost && charge > .002f && forward > (Arcade ? 4 : 12) && gas > .5f; flapOpen = c.flap && brake < .05f;
            if (Arcade) ArcadeStore(dt);
            else if (boosting) { engine += Math.Min(spec.boostPower * spec.power / Math.Max(Math.Abs(omega), 60f), spec.boostPush); charge = Math.Max(0, charge - spec.boostPower / spec.boostStore * dt); }
            else if (brake > .1f && forward > 12) charge = Math.Min(1, charge + spec.boostHarvest * brake / spec.boostStore * dt);
            else charge = Math.Min(1, charge + spec.boostHarvest * .09f / spec.boostStore * dt);
            if (reversing) engine = -spec.mass * 3.2f * spec.radiusRear * Math.Clamp(1 + forward / spec.reverse, 0, 1);
            float hold = Math.Clamp((wheels[2].tyre.omega - wheels[3].tyre.omega) * spec.differential * (gas > .1f ? 1f : .45f), -1400, 1400);

            if (Arcade) { ArcadeWheels(c, com, right, up, ahead, velocity, spin, hub, normal, engine, dt); goto air; }

            // --- Tyres.
            for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; bool f = i < 2; w.steer = f ? Ackermann(steerAngle, i == 1) : 0; float cs = MathF.Cos(w.steer), sn = MathF.Sin(w.steer);
                var n = normal[i]; var fw = ahead * cs + right * sn; fw = Vector3.Normalize(fw - n * Vector3.Dot(fw, n)); var rt = Vector3.Cross(n, fw);
                var at = hub[i] - n * w.radius; var v = velocity + Vector3.Cross(spin, at - com); float vf = Vector3.Dot(v, fw), vr = Vector3.Dot(v, rt);
                float grip = GripNow * Fade(w.press) * (w.surface == Surface.Kerb ? .93f : w.surface == Surface.Paint ? .9f : w.surface == Surface.Gutter ? .72f : w.surface == Surface.Grass ? .6f : w.surface == Surface.Gravel ? .54f : 1f);
                if (!f) grip *= 1 - .24f * drift;
                float stop = (f || !handbrake ? 0 : 260f) + brake * spec.brakeTorque * (f ? spec.brakeFront / .575f : (1 - spec.brakeFront) / .575f) * 1f, pull = f ? 0 : engine * .5f + (i == 2 ? -hold : hold);
                if (helpers.antiLock && brake > .02f && vf > 4)
                {
                    float k = (w.tyre.omega * w.radius - vf) / vf; if (k < -.085f) stop *= Math.Clamp(1 - (-.085f - k) * 14f, .05f, 1f);
                    // Never more than the tyre can take: no lock, no waiting.
                    float side = Math.Abs(w.side) / Math.Max(1f, w.press * spec.gripFront * grip); stop = Math.Min(stop, w.press * spec.gripAlong * grip * w.radius * MathF.Sqrt(Math.Max(.08f, 1 - side * side * .8f)) * 1.02f);
                }
                if (helpers.traction && !f && gas > .05f && pull > 0)
                {
                    float k = (w.tyre.omega * w.radius - vf) / Math.Max(vf, 6f), most = .075f + .1f * drift; if (k > most) pull *= Math.Clamp(1 - (k - most) * 9f, .08f, 1f);
                    float side = Math.Abs(w.side) / Math.Max(1f, w.press * spec.gripRear * grip); pull = Math.Min(pull, w.press * spec.gripAlong * grip * w.radius * MathF.Sqrt(Math.Max(.05f, 1 - side * side * (1 - .5f * drift))) * 1.06f);
                }
                var q = f ? front : rear; q.wheelInertia = spec.wheelInertia + (f || drive.clutch != ClutchState.Locked ? 0 : d2.reflectedInertia * .5f * .35f);
                var input = new TireInput(vf, -vr, w.press, 0, w.radius, pull, stop, spec.rolling, grip) { contactMassX = spec.mass * .25f, contactMassY = spec.mass * .25f };
                var o = TireModel.Simulate(ref w.tyre, input, q, dt, 4);
                w.side = -o.Fy; w.along = o.Fx; w.slipAngle = -o.alpha; w.slipRatio = o.kappa; w.locked = o.wheelStopped && vf > 3;
                float ka = o.kappa / .11f, kb = o.alpha / (f ? spec.peakAngleFront : spec.peakAngleRear); w.use = MathF.Sqrt(ka * ka + kb * kb);
                w.temperature += (Math.Clamp(Math.Abs(w.side) * Math.Abs(vr) + Math.Abs(w.along) * Math.Abs(w.tyre.omega * w.radius - vf), 0, 90000) / 90000f * 2.2f - w.temperature * .35f) * dt;
                if (easy > 0) { var straight = velocity / Math.Max(speed, 1); AddAt((fw * (1 - easy) + straight * easy) * w.along + rt * (w.side * (1 - easy)), at, com); } else AddAt(fw * w.along + rt * w.side, at, com);
                // Turning wheels push the body back against its pitch.
            }

            // --- Air.
            air:
            // Grass and gravel hold the wheels back: who leaves the road loses speed before he meets the wall.
            float mud = 0; for (int i = 0; i < 4; i++) if (wheels[i].grounded) mud += wheels[i].surface == Surface.Gravel ? .25f * (4.5f + .07f * speed) : wheels[i].surface == Surface.Grass ? .25f * (1.2f + .035f * speed) : 0; if (mud > 0 && speed > .5f) force -= velocity / speed * (spec.mass * mud * Math.Min(1, speed / 4));
            float v2 = forward * Math.Abs(forward), air = 1 - .28f * slipstream; float dn = spec.down * spec.aero * v2 * (flapOpen ? spec.downFlap : 1) * (1 - .12f * slipstream) * Mix(1, spec.arcSink, soft), dr = spec.drag * v2 * (flapOpen ? spec.dragFlap : 1) * air;
            float bal = Arcade ? .5f : flapOpen ? spec.balance + .05f : spec.balance; bal += Math.Clamp(-slide * slide * .3f, -.05f, 0);
            AddAt(up * -(dn * bal), position + ahead * spec.frontAxle, com); AddAt(up * -(dn * (1 - bal)), position + ahead * spec.rearAxle, com);
            AddAt(ahead * -dr, com + up * .1f, com); force += right * -(sideways * Math.Abs(sideways) * 1.6f);

            // The speed belongs to the driver: a car with gas does not get slower because its wheels are turned. Going wide is the price of too much of it.
            if (helpers.keep > 0 && gas > .05f && brake < .03f && speed > 6)
            {
                var way = velocity / speed; way.Y = 0; float net = Vector3.Dot(force, way), bent = Math.Clamp(Math.Abs(accelSide) * 1.6f - .15f, 0, 1);
                if (net < 0) force -= way * (net * bent * helpers.keep * Math.Min(1, gas * 1.1f) * Math.Clamp(1.6f - Math.Abs(slide) * 2.2f, 0, 1));
            }

            if (launch > 0 && gas > .5f && !Arcade) force += ahead * (spec.mass * launch * Math.Clamp((24 - forward) / 10, 0, 1));   // the others come out of slow bends like the heavy car
            // And from the grid: what their tyres do not hold is added until they pull like the heavy car, or the person has passed half of the field before the first bend.
            if (leap > 0 && gas > .5f && !Arcade && engine > 0) force += ahead * Math.Clamp(Math.Min(engine / spec.radiusRear * spec.arcPull, spec.mass * spec.arcStart) * leap * gas - Vector3.Dot(force, ahead), 0, spec.mass * 20);

            if (wounded > 0) force -= new Vector3(velocity.X, 0, velocity.Z) * (spec.mass * 2.2f * wounded);
            Parting(right, dt);

            if (Arcade) { noseIn = false; ArcadeWalls(com, position, right, ahead, velocity, dt); if (walls) Unpin(ahead, dt); return; }
            if (easy > 0) EasySide(c, com, up, ahead, velocity, spin, dt); else if (helpers.easy > 0) EasyIdle(up, dt);
            if (easy < 1) { var t = torque; Steady(right, up, spin, dt); torque = t + (torque - t) * (1 - easy); } if (helpers.easy > 0) EasyWalls(position, com, right, ahead, velocity, dt); else Walls(position, com, right, ahead, velocity, spin, dt);
        }

        float Fade(float load) => Math.Clamp(1 - spec.gripFade * (load / 2400f - 1), .72f, 1.06f);

        float Ackermann(float a, bool rightWheel)
        {
            if (Math.Abs(a) < 1e-4f) return a; float r = spec.Wheelbase / MathF.Tan(Math.Abs(a)), t = spec.frontTrack; bool inner = a > 0 == rightWheel;
            float full = MathF.Atan(spec.Wheelbase / (inner ? r - t : r + t)) * MathF.Sign(a); return a + (full - a) * .45f;
        }

        // Cars that touch side by side come free of each other at once, and do not grind along together: a short push to the side, and the nose turns a little away.
        float partTime, partRest, partHard; int partSide; const float PartLong = .14f, PartTurn = .1f;
        /// <summary>side: where this car goes, 1 to the right, -1 to the left; hard: metres per second. False while the last push is still fresh.</summary>
        public bool Part(int side, float hard) { if (partRest > 0) return false; partSide = side; partHard = hard; partTime = PartLong; partRest = .4f; return true; }
        void Parting(Vector3 right, float dt)
        {
            partRest = Math.Max(0, partRest - dt); if (partTime <= 0) return; partTime -= dt; force += right * (partSide * spec.mass * partHard / PartLong); torque += new Vector3(0, spec.inertiaYaw * partSide * partHard * PartTurn / PartLong, 0);
        }

        // Full lock is the hardest bend that the tyres can hold: a thumb on a glass cannot feel where they let go.
        void Steer(Controls c, float dt)
        {
            float v = Math.Max(Math.Abs(forward), 2f), want = steerWant = Math.Clamp(c.steer, -1, 1);
            float bend = TightestBend(v) * (1 + .1f * drift), free = MathF.Atan(spec.Wheelbase * bend) + spec.peakAngleFront * 1.02f * Math.Clamp(v / 12f, 0, 1);
            float most = spec.mechanicalLock + (Math.Min(free, spec.mechanicalLock) - spec.mechanicalLock) * helpers.steering;
            float target = want * most;
            if (helpers.even > 0) { float w = Math.Abs(want), slip = spec.peakAngleFront * 1.02f * Math.Clamp(v / 12f, 0, 1), exact = MathF.Atan(spec.Wheelbase * bend * w) + slip * (.10f * w + .90f * w * w * w * w); target += (Math.Sign(want) * Math.Min(exact, spec.mechanicalLock) - target) * helpers.even; }
            // The front wheels keep pointing where the car goes when the rear steps out.
            if (v > 8) target += Math.Clamp(slide, -.45f, .45f) * (.55f + .4f * drift) * helpers.stability * Math.Clamp((Math.Abs(slide) - .05f) * 9f, 0, 1);
            target = Math.Clamp(target, -spec.mechanicalLock, spec.mechanicalLock);
            float rate = (2.6f + 34f / (v + 9f)) * dt; steerAngle += Math.Clamp(target - steerAngle, -rate, rate);
        }

        void Pedals(Controls c, float dt)
        {
            throttle += Math.Clamp(Math.Clamp(c.throttle, 0, 1) - throttle, -14f * dt, 7f * dt);
            brake += Math.Clamp(Math.Clamp(c.brake, 0, 1) - brake, -16f * dt, 11f * dt); if (brake > .05f && helpers.automatic) throttle = Math.Min(throttle, c.throttle > .9f && c.brake < .3f ? 1 : 1 - brake);
        }

        // Helps the car to turn as fast as its front wheels ask, no faster and no slower.
        void Steady(Vector3 right, Vector3 up, Vector3 spin, float dt)
        {
            // Long cars with stiff tyres swing about their course when the wheel is turned at once: this takes the swing out.
            // A car that turns round is no fun on a phone: from a certain angle on, the nose is pulled back to where the car goes.
            loose = 0; if (helpers.keep > 0 && speed > 4 && forward > -2)
            {
                // DRIFT: the wheel says how far the rear hangs out, less of it at speed; the car follows that angle and comes back from it by itself.
                if (drift > .02f && forward > 5)
                {
                    float hang = drift * Math.Clamp(.70f - speed * .0080f, .14f, .56f) * Math.Clamp((Math.Abs(steerWant) - .12f) * 1.7f, 0, 1), way = Math.Clamp(accelSide / Math.Max(speed, 5), -2.5f, 2.5f);
                    float turn = way + (slide + Math.Sign(steerWant) * hang) * 5.5f; torque += up * Math.Clamp((turn - yawRate) * 9000f, -14000f, 14000f) * Math.Min(1, drift * 2);
                }
                float most_ = (.17f + .42f * drift) * (2 - helpers.stability), over = Math.Abs(slide) - most_; if (over > 0) { loose = Math.Min(.8f, over * 3); float back = Math.Sign(slide) * Math.Min(over, .8f) * 30000f - yawRate * 5200f * Math.Min(1, over * 6); torque += up * Math.Clamp(back, -15000f, 15000f) * Math.Min(1, speed / 9); }
            }
            calmYaw += (yawRate - calmYaw) * Math.Min(1, dt / .16f); if (forward > 6) torque += up * Math.Clamp((calmYaw - yawRate) * 9000f, -4200f, 4200f);
            if (helpers.stability <= 0 || forward < 6) return; float want = steerAngle / spec.Wheelbase * forward, most = TightestBend(forward) * forward * (1.04f + .5f * drift); want = Math.Clamp(want, -most, most);
            float off = want - yawRate; bool spinning = Math.Abs(yawRate) > Math.Abs(want) || want * yawRate < 0; float strength = (spinning ? 5200f : 2100f) * (1 - .7f * drift);
            torque += up * Math.Clamp(off * strength * helpers.stability, -5200f, 5200f);
        }

        // Walls stand along the road. A car that touches one slides along it and loses speed.
        void Walls(Vector3 position, Vector3 com, Vector3 right, Vector3 ahead, Vector3 velocity, Vector3 spin, float dt)
        {
            wallHit = wallScrape = 0; if (!walls || Math.Abs(x) < Math.Min(circuit.WallLeft(s), circuit.WallRight(s)) - 3.4f) return;
            for (int i = 0; i < 4; i++)
            {
                var p = position + right * ((i & 1) == 0 ? -spec.halfWidth : spec.halfWidth) + ahead * (i < 2 ? spec.noseZ : spec.tailZ); float ps = s; circuit.Locate(p, ref ps, out float px);
                bool r = px > 0; float over = Math.Abs(px) - (r ? circuit.WallRight(ps) : circuit.WallLeft(ps)); if (over <= 0) continue;
                var h = circuit.Heading(ps); var inward = new Vector3(h.Z, 0, -h.X) * (r ? -1 : 1); var arm = p - com; var v = velocity + Vector3.Cross(spin, arm); float into = -Vector3.Dot(v, inward), along = Vector3.Dot(v, h);
                float ry = arm.Z * inward.X - arm.X * inward.Z, share = 1 / (1 / spec.mass + ry * ry / spec.inertiaYaw);
                float push = Math.Clamp(into * share * 1.12f / dt * .55f + over * share * 260f, 0, spec.mass * 520f); if (push <= 0) continue;
                // A knock and every metre along the wall cost speed: the wall is never the quick way round.
                float rub = helpers.keep > 0 ? push * (.45f + 1.9f * Math.Clamp((into - 4) / 22, 0, 1)) + spec.mass * 14 : push * .17f; var f = inward * push; force += f - h * (Math.Sign(along) * Math.Min(rub, Math.Abs(along) * share / dt * .3f));
                float yaw = arm.Z * f.X - arm.X * f.Z; torque += new Vector3(0, yaw * .8f, 0);
                if (helpers.keep > 0 && into > 6) { stunned = Math.Max(stunned, Math.Min(1.1f, into * .045f)); wounded = Math.Max(wounded, Math.Clamp((into - 9) / 20, 0, 1)); } if (into > wallHit) { wallHit = into; wallSide = r ? 1 : -1; } wallScrape = Math.Max(wallScrape, Math.Abs(along));
            }
        }

        void AddAt(Vector3 f, Vector3 at, Vector3 com) { force += f; torque += Vector3.Cross(at - com, f); }
    }
}
