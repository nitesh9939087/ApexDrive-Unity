using ParozuDev.PacejkaPhysics.Core;

namespace ApexDrive
{
    /// <summary>What a car is made of. Metres, kilograms, newtons, seconds.</summary>
    public sealed class CarSpec
    {
        public float mass = 800f;
        public float inertiaPitch = 1050f, inertiaYaw = 1180f, inertiaRoll = 230f;

        // Places relative to the middle of the car on the ground, z to the front.
        public float frontAxle = 1.416f, rearAxle = -2.070f, frontTrack = .777f, rearTrack = .746f, radiusFront = .3123f, radiusRear = .3124f;
        public float massZ = -.482f, massY = .29f;
        public float halfLength = 2.63f, halfWidth = .97f, noseZ = 2.63f, tailZ = -2.63f;

        // Springs: soft for a Formula car, so that one sees the weight move.
        public SuspensionParams front = new SuspensionParams { stiffness = 168000f, bumpDamping = 6200f, reboundDamping = 9200f, travel = .125f };
        public SuspensionParams rear = new SuspensionParams { stiffness = 158000f, bumpDamping = 6200f, reboundDamping = 9400f, travel = .13f };
        public float sagFront = .028f, sagRear = .030f;
        public float ride = .012f;                   // the floor hangs this much higher
        public float rollBarFront = 90000f, rollBarRear = 48000f;
        public RadialParams tyreFront = new RadialParams { stiffness = 240000f, damping = 900f }, tyreRear = new RadialParams { stiffness = 250000f, damping = 900f };

        // Tyres: grip at the load of the standing car, and how much of it is lost when the load doubles.
        public float gripFront = 1.74f, gripRear = 1.84f, gripAlong = 1.66f, gripFade = .045f;
        public float peakAngleFront = .115f, peakAngleRear = .105f;
        public float wheelInertia = .95f;
        public float rolling = .012f;

        // Air: newtons at one metre per second, front share of the downforce.
        public float down = 3.55f, drag = .90f, balance = .435f, dragFlap = .70f, downFlap = .86f;

        public EngineParams engine = new EngineParams
        {
            idleRpm = 4200f, limiterRpm = 13200f, inertia = .035f, frictionBase = 38f, frictionPerRpm = .0062f,
            curveRpm = new[] { 3000f, 5000f, 7000f, 9000f, 10500f, 11500f, 12500f, 13500f },
            curveTorque = new[] { 330f, 455f, 560f, 615f, 632f, 608f, 560f, 470f }
        };

        // Eight gears. The chain of the library stands for the last pair of wheels.
        public GearboxParams gearbox = new GearboxParams
        {
            primaryRatio = 1.866f, gears = new[] { 2.92f, 2.27f, 1.84f, 1.53f, 1.30f, 1.13f, 1.0f, .895f },
            frontSprocketTeeth = 20, rearSprocketTeeth = 50, chainPitch = .0159f, efficiency = .95f, launchRpm = 9800f, shiftTime = .055f,
            primaryShaftInertia = .006f, secondaryShaftInertia = .01f
        };
        public float upshift = 12300f, downshift = 8300f;

        public float brakeTorque = 5650f;           // of one front wheel at full pressure
        public float brakeFront = .575f;
        public float mechanicalLock = .34f;         // radians
        public float differential = 900f;           // how hard the rear wheels hold each other, Nm for 1 rad/s

        public float boostPower = 120000f;          // electric power, watts
        public float boostStore = 4.0e6f, boostHarvest = 2.4e5f;

        public float tightest = .16f;               // hardest bend at walking speed, 1/metres
        public float boostPush = 2200f;             // most torque of the electric power, Nm
        public float reverse = 7f;                  // metres per second backwards
        public float voiceLow = 4200f, voiceHigh = 13200f; public float voicePitch = 1f; // the engine sounds like the recordings between these revs

        // Driving for thumbs (EasyDrive.cs): pull of the tyres to the side in m/s², slow and fast; metres per second to the side of the road; tightest circle; more brake, m/s².
        public float easySlow = 42f, easyFast = 58f, easyMore = 1f, asideSlow = 9.4f, asideFast = 7.2f, easyRound = 6.5f, easyBrake = 15f;

        // Driving like in a game of Arcade Car Physics (ArcadeDrive.cs): pull to the side in m/s², slow and fast; wheels at speed, radians; how quickly they turn and come back, full turns a second;
        // seconds that the handbrake acts; most pull at the start and of the brakes, m/s²; how much of the lean and of the nodding is taken away.
        public float arcSlow = 56f, arcFast = 86f, arcLockFast = .085f, arcTurn = 5.2f, arcBack = 8f, arcHandTime = .7f, arcStart = 15f, arcBrake = 42f, arcCalm = .55f, arcDive = .5f;
        // The same on the circuit: metres per second to the side at a full turn of the wheel, slow and fast; how quickly the nose follows, 1/s; part of a bend that needs no hand; metres per second for each metre of room
        // before a wall; how much sooner the wheels turn. DRIFT: how far the rear hangs out, slow and fast, radians; what a wide slide takes away, m/s².
        public float arcAsideSlow = 10f, arcAsideFast = 11f, arcQuick = 7f, arcShare = .3f, arcRoom = 3.2f, arcSwift = 1.7f, arcHangSlow = .55f, arcHangFast = .32f, arcScrub = 9f;

        public float power = 1f, aero = 1f;         // upgrades of the garage

        /// <summary>A sports car for the street: 460 hp behind the seats, seven gears, soft springs, road tyres.</summary>
        public static CarSpec Street() => new CarSpec
        {
            mass = 1380f, inertiaPitch = 1950f, inertiaYaw = 2050f, inertiaRoll = 520f, frontAxle = 1.4835f, rearAxle = -1.3145f, frontTrack = .982f, rearTrack = .982f, radiusFront = .3835f, radiusRear = .3835f, massZ = -.08f, massY = .40f, halfLength = 2.2f, halfWidth = 1.08f, noseZ = 2.36f, tailZ = -1.92f,
            front = new SuspensionParams { stiffness = 31000f, bumpDamping = 2700f, reboundDamping = 3700f, travel = .17f }, rear = new SuspensionParams { stiffness = 36000f, bumpDamping = 3000f, reboundDamping = 4100f, travel = .17f }, sagFront = .062f, sagRear = .066f, ride = .0f, rollBarFront = 9000f, rollBarRear = 5000f,
            gripFront = 1.16f, gripRear = 1.26f, gripAlong = 1.42f, gripFade = .04f, peakAngleFront = .125f, peakAngleRear = .120f, wheelInertia = 1.5f, rolling = .013f, down = .55f, drag = .43f, balance = .42f,
            engine = new EngineParams { idleRpm = 950f, limiterRpm = 8400f, inertia = .12f, frictionBase = 22f, frictionPerRpm = .0052f, curveRpm = new[] { 900f, 2000f, 3200f, 4500f, 5600f, 6600f, 7600f, 8500f }, curveTorque = new[] { 330f, 470f, 560f, 610f, 620f, 600f, 545f, 430f } },
            gearbox = new GearboxParams { primaryRatio = 1.866f, gears = new[] { 3.05f, 2.12f, 1.60f, 1.27f, 1.04f, .87f, .74f }, frontSprocketTeeth = 20, rearSprocketTeeth = 50, chainPitch = .0159f, efficiency = .93f, launchRpm = 5200f, shiftTime = .09f, primaryShaftInertia = .01f, secondaryShaftInertia = .015f },
            upshift = 7700f, downshift = 3900f, brakeTorque = 2900f, brakeFront = .575f, mechanicalLock = .56f, differential = 700f, tightest = .205f, boostPower = 110000f, boostStore = 1.5e6f, boostHarvest = 1.2e5f, boostPush = 2600f, reverse = 11f, easySlow = 21f, easyFast = 23f, easyRound = 5.6f, easyBrake = 6f, arcSlow = 25f, arcFast = 30f, arcLockFast = .075f, arcTurn = 4.4f, arcBack = 7f, arcHandTime = 1.6f, arcStart = 11f, arcBrake = 15f, arcCalm = .42f, arcDive = 1.2f, voiceLow = 950f, voiceHigh = 8400f, voicePitch = .56f
        };

        public float Wheelbase => frontAxle - rearAxle;
    }
}
