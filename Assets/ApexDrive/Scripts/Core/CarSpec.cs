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
        public Motor motor;                         // kind of its sound

        // Driving for thumbs (EasyDrive.cs): pull of the tyres to the side in m/s², slow and fast; metres per second to the side of the road; tightest circle; more brake, m/s².
        public float easySlow = 42f, easyFast = 58f, easyMore = 1f, asideSlow = 9.4f, asideFast = 7.2f, easyRound = 6.5f, easyBrake = 15f;

        // The heavy car that the person drives alone (ArcadeDrive.cs). Pull of the tyres to the side and of the brakes, m/s², slow and fast; most push of the engine, m/s², and how much better the wheels bring it to the road than those of the others; radians at which front and rear tyres hold best;
        // what is left of the grip in a slide; how much further a full wheel turns the front than they need, radians, and how fast the car turns round itself at the most, radians a second; share of the front tyres; how much brakes and gas take from the side; full turns of the wheel in a second, in and back.
        public float arcSlow = 50f, arcFast = 62f, arcBrakeSlow = 16f, arcBrakeFast = 26.5f, arcStart = 10.5f, arcPull = 1.3f, arcPeakFront = .15f, arcPeakRear = .11f, arcFall = .86f, arcReach = 1.02f, arcRound = 1.95f, arcFront = .98f, arcTrail = .4f, arcPower = 1f, arcTurn = 12f, arcBack = 16f;
        // How softly the body stops turning, 1/s; the slide that the driver has to catch himself, radians. DRIFT switched on: how far the rear hangs out with a full wheel, slow and fast, radians, how fast it goes there, radians a second, what is left meanwhile of the side of all tyres, so that a heavy car slides on where it was going instead of being thrown to the other rail, and what the slide keeps of its pace with full gas. What a hit takes for each m/s into the wall
        // and what rubbing along it takes, m/s²; how far full gas throws the rear out in a slow bend, radians, and the speed from which it does not any more, m/s.
        public float arcSteady = 3f, arcLoose = .2f, arcHangSlow = .62f, arcHangFast = .46f, arcHangTurn = .95f, arcHangGrip = .62f, arcGlide = .9f, arcCrash = .003f, arcRub = 3.5f, arcTail = .14f, arcTailFast = 80f;

        // With the wheel at its end: share of the gas that the engine keeps back, and what the scrubbing tyres take, m/s², seconds until a turned wheel counts as held there. Walls: most that one takes, metres per second into the wall that cost nothing, from where the engine is away for a moment and for how long, how quickly the car comes to lie along the wall, 1/s.
        // Boost: push, m/s², seconds that a full store lasts, highest speed, m/s. Guard: how far ahead it looks, seconds, and how hard the car can be stopped on its way to the side, m/s², also in a slide.
        public float arcSpare = .1f, arcHeld = .12f, arcBite = 14f, arcCrashMost = .8f, arcBoost = 8f, arcBoostTime = 4.5f, arcBoostTop = 101f, arcSee = .18f, arcGuard = .9f, arcRoom = 1f, arcRoomLoose = 3f, arcTouch = 2f, arcStunFrom = 17f, arcStun = .7f, arcAlign = 4.5f;
        // A corner on a wall: how much harder than in truth the body is turned by it, and the fastest that it turns it, radians a second.
        public float wallTurn = 4f, wallSpin = 1.6f;

        // How firmly the body goes to the angle that full gas asks for in a bend that is held (arcTail), 1/s and 1/s², and how much of the steering that may take, 0 to 1. Near a wall it stays away. It grows while the arrow is held, so a tap stays clean.
        public float arcTailHand = 7f, arcTailFirm = 14f, arcTailMost = .7f;
        // How far the nose points away from a wall that the car has touched, radians: with gas it comes off by itself, slowly, and does not stick to it. What the hand does counts more.
        public float arcPeel = .035f;

        // How firmly the nose turns as the front wheels point, 1/s: it answers an arrow at once and stops turning at once. One tap back that ends up to so many degrees beside the way of the road ends on it: degrees, seconds, 1/s; see LineUp in ArcadeDrive.cs.
        public float arcNose = 16f, arcLine = 12f, arcLineTime = .5f, arcLineFirm = 7f, arcLineShare = 1f;

        // The pedals in a bend: how much of the rear tyres the engine takes when the driver lifts, so that the nose tucks in; what is left at speed of arcPower.
        public float arcLift = .65f, arcPowerFast = .7f;
        // The hand brake: what it takes from the speed on a straight road, m/s². With the wheel turned it throws the car round: how soon the tyres let go, 1/s; how quickly the nose comes round, radians a second, and how quickly it goes on turning with the wheel and gas after the hand brake was let go; how hard the sliding tyres hold to the side, m/s², and along while the hand brake is held; how much more the spinning rear wheels push then with gas, m/s².
        public float arcLever = 9f, arcSpinIn = 8f, arcSpinTurn = 2.5f, arcSpinHeld = .9f, arcSpinSide = 26f, arcSpinAlong = 9f, arcSpinOut = 4f;
        // What is left of that while a slide ends because the wheel was let go.
        public float arcFreeGrip = .4f;
        // The brake held in a bend: seconds of a tap that never slides, and until the rear is as free as it gets; how fast that goes there and back, 1/s; how far the rear hangs out then, slow and fast, radians, and how fast it goes there, radians a second; what is left then of the side of the rear tyres, of the side of all of them and of the brakes, and what the slide keeps of its pace.
        public float arcEaseTap = .17f, arcEaseGrow = .55f, arcEaseIn = 2.6f, arcEaseOut = 1.5f, arcEaseSlow = .60f, arcEaseFast = .42f, arcEaseTurn = .62f, arcEaseHold = .85f, arcEaseGrip = .85f, arcEaseStop = .16f, arcEaseGlide = .7f;
        // How firmly the body follows that angle, 1/s and 1/s². How evenly the brakes hold left and right for a person, so that a tap in a bend does not stop the nose from turning.
        public float arcEaseHand = 7f, arcEaseFirm = 14f, arcEven = .3f;
        // While DRIFT is not held the car stays behind its nose: what is left at least of the side of a rear tyre whatever the pedals ask; how softly the body stops turning faster than its way does, 1/s; how much the front wheels steer against a slide that nobody asked for, and from which slide on, radians, and how much in one that is meant.
        public float arcGrab = .93f, arcCalm = 4f, arcCatch = .75f, arcCatchFrom = .15f, arcCounter = .7f;
        // Share of the weight on the front axle of the car that a person drives: more than a real Formula car has, so the nose pulls the car straight as soon as the wheel is let go.
        public const float FrontShare = .57f;

        // Most torque that both rear wheels get in the other handlings and in the cars of the others, Nm: slow cars leave the line slowly.
        public float launch = 1e6f;

        // The body of the heavy car on its springs. How often it swings in a second when somebody pushes it down and lets go, and how soon that ends (1: it does not swing at all); how far the wheels can still go up from where they stand, metres.
        // How far it leans in the hardest bend, how far the nose goes down on the brakes and up on the gas, degrees. How much of the air's pressure goes into the springs. How much the swinging body counts for the tyres, and how much it counts that the whole car gets light over a crest. How far a hit rocks the body.
        public float arcFloat = 1.8f, arcDamp = .34f, arcTravel = .08f, arcRoll = 3.1f, arcNod = 1.9f, arcRise = 1.6f, arcSink = .15f, arcShift = .15f, arcLight = .8f, arcJolt = 1f;

        // The weight that is felt in the speed: what the heavy car and those who race against it get of their engine, and of the air that holds them, so the top speed stays and only takes longer. And how long a gear takes, seconds more than the gearbox needs: for a moment nobody pushes, then the next gear does.
        public float arcWork = .66f, arcChange = .07f;

        // Where there is no road (OpenDrive.cs): how well it goes there, 0 to 1; share of the engine that the front wheels get; how high the body hangs above the ground, metres, and how high the roof is.
        public float rough, awd, clear = .11f, roof = 1.3f;

        // The open world (OpenTune.cs): have these numbers been made for it; how much more the tyres hold at the pace of a town, share; from which speed on the rear may step out, m/s; how much looser the rear is on soft ground; how much of the engine holds the car back when the foot is off the gas, share; what a wall takes from a car along it while nobody steers, m/s² (arcRub: while he steers).
        public float weight = 800;   // what the car weighs in truth, kg, for knocks between cars (Bump.cs)
        public bool open; public float arcTown, slideFrom = CarSim.Slow, arcSoft, arcHoldBack = 1, arcRubFree = 8;

        public float power = 1f, aero = 1f;         // upgrades of the garage

        public float Wheelbase => frontAxle - rearAxle;
    }
}
