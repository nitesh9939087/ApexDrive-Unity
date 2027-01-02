using System;
using System.Linq;

namespace ApexDrive
{
    /// <summary>
    /// One car of the garage: its shape in metres and how it drives. The pace is told as a share of the Formula car, whose numbers stand in CarSpec.
    /// </summary>
    public sealed class CarModel
    {
        public bool open;       // wheels and driver in the open, like the Formula car
        public string livery;   // name of the only paint it has, for cars in the colours of a team
        public string id, name, note, by, licence = "CC BY 4.0"; public int price;   // by: who made the 3D model; the licences ask for the name
        // Shape (Tools/cars.py writes these numbers): half width over the tyres, height, half length; place of the right wheels; height and place of the eye above the bonnet; height of the roof.
        public float wide = .97f, high = .95f, half = 2.63f, frontX = .777f, frontZ = 1.416f, rearX = .746f, rearZ = -2.070f, radiusFront = .3123f, radiusRear = .3124f, eyeY = .765f, eyeZ = .06f, roof = 1.0f, rim = .2f;
        // Grip in slow and in fast bends, brakes, push of the engine, push that the wheels bring to the road off the line, km/h at the end of the last gear, how quickly it answers the wheel, how far the rear comes out, how far the body leans.
        public float slow = 1, fast = 1, stop = 1, pull = 1, start = 1, top = Cars.Top, turn = 1, tail = 1, lean = 1;
        // The gears and the seconds without pull while they change; what kind of engine it is (its torque and its sound) and what the card says about it.
        public int gears = 8; public float shift = .055f; public Motor motor = Motor.Race; public string engine = "V6 hybrid";
        // What the bench measured (Tools: handling bench, "sheet"): seconds from 0 to 100 km/h.
        public float sprint = 2.9f;
        // Highest revs, and how deep the recordings of the engine sound (only Motor.Race, the other kinds have sounds of their own).
        public float revs = 13200, voice = 1;
        // Seconds that a lap takes longer than with the Formula car (measured with the same driver).
        public float later;
        // How well it goes where there is no road, 0 to 1: four driven wheels, long springs, high above the ground, tyres with deep lugs.
        public float rough;
        /// <summary>A vehicle of the work (taxi, police, ambulance, bus, truck): it stands in the yard of its job, and nobody can buy it, race it or keep it. Its shape is in Livery.apx, see Vehicle/WorkLook.cs.</summary>
        public bool work;
        /// <summary>It has blue lights and a siren.</summary>
        public bool siren;
        /// <summary>How large and heavy it is to drive: 0 like a car, 1 a city bus. See Cars.Heavy.</summary>
        public float large;
        /// <summary>Share of the speed at which the Formula car rolls into a time attack.</summary>
        public float Roll => Math.Min(1, top / Cars.Top);
        /// <summary>S to D: how quick it is, all in all.</summary>
        public string Class => later < 3 ? "S" : later < 8 ? "A" : later < 13.5f ? "B" : later < 20.5f ? "C" : "D";
    }

    public enum Motor { Race, V8, V10, V12, Flat, Turbo, Electric, V8Turbo, V12Turbo }

    /// <summary>All cars that one can drive. The number of a car is its place in this list and is kept in the save: new cars go to the end.</summary>
    public static class Cars
    {
        public const float Top = 352;   // km/h of the Formula car
        public static readonly CarModel[] All =
        {
            new CarModel { id = "formula", name = "FORMULA APEX", note = "Open wheels, wings and more grip than anything else", by = "Dave Love SketchFab" },
            new CarModel { id = "coupe", name = "HALCYON GT", note = "Front engine, calm and easy to place", by = "MMC Works", wide = 1.0f, high = 1.35f, half = 2.35f, frontX = .829f, frontZ = 1.424f, rearX = .8365f, rearZ = -1.501f, radiusFront = .379f, radiusRear = .379f, eyeY = 1.24f, eyeZ = .72f, roof = 1.36f, rim = .34f, slow = 0.72f, fast = 0.62f, stop = 0.78f, pull = 0.45f, start = 0.53f, top = 272, gears = 6, shift = 0.17f, motor = Motor.V8, engine = "V8, front", turn = .92f, tail = 1.2f, lean = 1.25f, revs = 6900, later = 14.3f, sprint = 3.9f },
            new CarModel { id = "vanguard", name = "VANGUARD 67", note = "Big V8, soft springs, made for the DRIFT pedal", by = "SimonStrikesBack", wide = 1.0f, high = 1.49f, half = 2.40f, frontX = .8485f, frontZ = 1.430f, rearX = .8485f, rearZ = -1.469f, radiusFront = .3486f, radiusRear = .3486f, eyeY = 1.33f, eyeZ = .78f, roof = 1.50f, rim = .38f, slow = 0.6f, fast = 0.5f, stop = 0.62f, pull = 0.32f, start = 0.4f, top = 228, gears = 4, shift = 0.32f, motor = Motor.V8, engine = "V8 of 1967, front", turn = .84f, tail = 1.45f, lean = 1.7f, revs = 6600, later = 23.2f, sprint = 4.6f },
            new CarModel { id = "cheetah", name = "CHEETAH V12", note = "A wedge from the eighties with a huge wing", by = "mk2design", price = 1500, wide = 1.03f, high = 1.08f, half = 2.20f, frontX = .837f, frontZ = 1.1865f, rearX = .880f, rearZ = -1.2405f, radiusFront = .3106f, radiusRear = .3107f, eyeY = 1.06f, eyeZ = .82f, roof = 1.06f, rim = .36f, slow = 0.76f, fast = 0.68f, stop = 0.78f, pull = 0.45f, start = 0.53f, top = 300, gears = 5, shift = 0.26f, motor = Motor.V12, engine = "V12, middle", turn = .96f, tail = 1.5f, lean = 1.2f, revs = 8600, later = 12.7f, sprint = 4.0f },
            new CarModel { id = "concept", name = "NOVA CONCEPT", note = "Leaps off the line and out of slow bends", by = "Eric Chadwick, Darmstadt Graphics Group, Unity Fan", price = 3000, wide = 1.05f, high = 1.11f, half = 2.11f, frontX = .9525f, frontZ = 1.208f, rearX = .9523f, rearZ = -1.506f, radiusFront = .3725f, radiusRear = .3725f, eyeY = 1.05f, eyeZ = 1.1f, roof = 1.13f, rim = .10f, slow = 0.84f, fast = 0.72f, stop = 0.86f, pull = 0.7f, start = 0.8f, top = 300, gears = 6, shift = 0.08f, motor = Motor.Turbo, engine = "V6 turbo, middle", turn = 1.0f, tail = 1.1f, lean = .9f, revs = 9200, later = 6.8f, sprint = 3.2f },
            new CarModel { id = "goblin", name = "GOBLIN V12", note = "Low, wild and very fast on the straights", by = "ollitei", price = 5000, wide = 1.05f, high = 1.20f, half = 2.27f, frontX = .820f, frontZ = 1.198f, rearX = .906f, rearZ = -1.405f, radiusFront = .3389f, radiusRear = .3623f, eyeY = 1.05f, eyeZ = 1.15f, roof = 1.21f, rim = .09f, slow = 0.84f, fast = 0.8f, stop = 0.88f, pull = 0.66f, start = 0.74f, top = 345, gears = 7, shift = 0.08f, motor = Motor.V12, engine = "V12, middle", turn = 1.0f, tail = 1.35f, lean = .9f, revs = 9400, later = 5.2f, sprint = 3.3f },
            new CarModel { id = "abyss", name = "ABYSS GT", note = "Long tail and fins: glued to the road in fast bends", by = "Glas'kavin", price = 7500, wide = 1.05f, high = 1.23f, half = 2.51f, frontX = .837f, frontZ = 1.346f, rearX = .882f, rearZ = -1.318f, radiusFront = .3269f, radiusRear = .3514f, eyeY = 1.08f, eyeZ = 1.42f, roof = 1.26f, rim = .32f, slow = 0.9f, fast = 0.95f, stop = 0.95f, pull = 0.7f, start = 0.77f, top = 332, gears = 7, shift = 0.06f, motor = Motor.V10, engine = "V10, middle", turn = 1.04f, tail = 1.1f, lean = .75f, revs = 9000, later = 3.5f, sprint = 3.2f },
            new CarModel { id = "proto", name = "KA01 PROTOTYPE", note = "Built for long races, nearly a Formula car with a roof", by = "mosigana", price = 10000, wide = .95f, high = 1.12f, half = 2.37f, frontX = .787f, frontZ = 1.337f, rearX = .773f, rearZ = -1.619f, radiusFront = .3692f, radiusRear = .3617f, eyeY = 1.09f, eyeZ = 1.0f, roof = 1.16f, rim = .16f, slow = 0.96f, fast = 1.0f, stop = 0.98f, pull = 0.8f, start = 0.87f, top = 344, gears = 7, shift = 0.05f, motor = Motor.Turbo, engine = "V6 turbo, middle", turn = 1.08f, tail = .85f, lean = .6f, revs = 9800, later = 0.7f, sprint = 3.1f },
            new CarModel { id = "azura", name = "AZURA TUNER", note = "Light on its feet, loves quick lefts and rights", by = "mk2design", price = 500, wide = .91f, high = 1.31f, half = 2.20f, frontX = .740f, frontZ = 1.2555f, rearX = .740f, rearZ = -1.3195f, radiusFront = .3523f, radiusRear = .3525f, eyeY = 1.22f, eyeZ = .78f, roof = 1.32f, rim = .42f, slow = 0.68f, fast = 0.56f, stop = 0.72f, pull = 0.36f, start = 0.45f, top = 242, gears = 5, shift = 0.22f, motor = Motor.Turbo, engine = "4 cylinders, turbo", turn = 1.06f, tail = 1.0f, lean = 1.1f, revs = 8900, later = 18.6f, sprint = 4.3f },
            new CarModel { id = "kiri", name = "KIRI DRIFT 94", note = "Built to go sideways: the longest slides of all", by = "Daniel Zhabotinsky", price = 1000, wide = .91f, high = 1.32f, half = 2.20f, frontX = .7582f, frontZ = 1.255f, rearX = .7582f, rearZ = -1.2374f, radiusFront = .3017f, radiusRear = .3017f, eyeY = 1.22f, eyeZ = .80f, roof = 1.33f, rim = .36f, slow = 0.66f, fast = 0.54f, stop = 0.7f, pull = 0.39f, start = 0.48f, top = 250, gears = 5, shift = 0.24f, motor = Motor.Turbo, engine = "6 cylinders, turbo", turn = 1.0f, tail = 2.2f, lean = 1.2f, revs = 9000, later = 18.1f, sprint = 4.2f },
            new CarModel { id = "muscle", name = "HAMMER V8", note = "Pushes hard out of every bend, and swings its tail", by = "vinish.dev", price = 2000, wide = .98f, high = 1.37f, half = 2.435f, frontX = .795f, frontZ = 1.4745f, rearX = .800f, rearZ = -1.3155f, radiusFront = .350f, radiusRear = .360f, eyeY = 1.30f, eyeZ = .66f, roof = 1.39f, rim = .12f, slow = 0.72f, fast = 0.6f, stop = 0.76f, pull = 0.52f, start = 0.6f, top = 285, gears = 6, shift = 0.2f, motor = Motor.V8, engine = "V8, supercharged", turn = .90f, tail = 1.5f, lean = 1.45f, revs = 6800, later = 12.8f, sprint = 3.7f },
            new CarModel { id = "volta", name = "VOLTA HYBRID", note = "Quiet saloon, electric kick off the line", by = "vinish.dev", price = 2500, wide = .97f, high = 1.40f, half = 2.298f, frontX = .800f, frontZ = 1.5282f, rearX = .805f, rearZ = -1.3918f, radiusFront = .345f, radiusRear = .345f, eyeY = 1.28f, eyeZ = .86f, roof = 1.41f, rim = .22f, slow = 0.74f, fast = 0.62f, stop = 0.78f, pull = 0.42f, start = 0.72f, top = 250, gears = 1, shift = 0.05f, motor = Motor.Electric, engine = "Electric, 1 gear", turn = .92f, tail = .8f, lean = 1.1f, revs = 9800, later = 13.0f, sprint = 3.3f },
            new CarModel { id = "regent", name = "REGENT V12", note = "Grand tourer: long legs and good manners", by = "vinish.dev", price = 3500, wide = .98f, high = 1.33f, half = 2.39f, frontX = .790f, frontZ = 1.4939f, rearX = .800f, rearZ = -1.3061f, radiusFront = .355f, radiusRear = .360f, eyeY = 1.22f, eyeZ = .66f, roof = 1.34f, rim = .24f, slow = 0.78f, fast = 0.7f, stop = 0.84f, pull = 0.57f, start = 0.65f, top = 322, gears = 7, shift = 0.12f, motor = Motor.V12, engine = "V12, front", turn = .94f, tail = 1.2f, lean = 1.3f, revs = 8400, later = 9.0f, sprint = 3.5f },
            new CarModel { id = "kestrel", name = "KESTREL RS", note = "Engine behind the axle: late brakes, early gas", by = "vinish.dev", price = 4000, wide = .96f, high = 1.26f, half = 2.166f, frontX = .772f, frontZ = 1.2611f, rearX = .785f, rearZ = -1.1989f, radiusFront = .335f, radiusRear = .350f, eyeY = 1.17f, eyeZ = .74f, roof = 1.27f, rim = .34f, slow = 0.86f, fast = 0.74f, stop = 0.94f, pull = 0.58f, start = 0.69f, top = 305, gears = 7, shift = 0.07f, motor = Motor.Flat, engine = "Flat six, rear", turn = 1.04f, tail = 1.3f, lean = .95f, revs = 9200, later = 6.9f, sprint = 3.4f },
            new CarModel { id = "comet", name = "COMET LM", note = "Flat and slippery, made for long fast bends", by = "Han66st", price = 6000, wide = .99f, high = 1.15f, half = 2.25f, frontX = .802f, frontZ = 1.1162f, rearX = .802f, rearZ = -1.4835f, radiusFront = .3317f, radiusRear = .3317f, eyeY = 1.10f, eyeZ = .85f, roof = 1.16f, rim = .26f, slow = 0.86f, fast = 0.92f, stop = 0.92f, pull = 0.66f, start = 0.71f, top = 338, gears = 6, shift = 0.08f, motor = Motor.V8, engine = "V8, middle", turn = 1.0f, tail = 1.0f, lean = .8f, revs = 8800, later = 3.8f, sprint = 3.4f },
            new CarModel { id = "talon", name = "TALON V10", note = "Sharp as a knife: turns the moment you do", by = "vinish.dev", price = 6500, wide = 1.02f, high = 1.16f, half = 2.228f, frontX = .830f, frontZ = 1.3067f, rearX = .825f, rearZ = -1.3333f, radiusFront = .330f, radiusRear = .355f, eyeY = 1.08f, eyeZ = .80f, roof = 1.12f, rim = .10f, slow = 0.9f, fast = 0.82f, stop = 0.92f, pull = 0.68f, start = 0.77f, top = 328, gears = 7, shift = 0.06f, motor = Motor.V10, engine = "V10, middle", turn = 1.12f, tail = 1.4f, lean = .8f, revs = 9600, later = 4.6f, sprint = 3.3f },
            new CarModel { id = "zero", name = "ZERO 50", note = "From the day after tomorrow, quick everywhere", by = "Unity Fan", licence = "CC0", price = 12000, wide = 1.08f, high = 1.17f, half = 2.09f, frontX = .9785f, frontZ = 1.2868f, rearX = .9785f, rearZ = -1.4492f, radiusFront = .3634f, radiusRear = .3634f, eyeY = 1.12f, eyeZ = .85f, roof = 1.18f, rim = .08f, slow = 0.99f, fast = 1.0f, stop = 1.0f, pull = 1.0f, start = 1.05f, top = 362, gears = 2, shift = 0.04f, motor = Motor.Electric, engine = "Electric, 2 gears", turn = 1.06f, tail = .9f, lean = .6f, revs = 10800, later = -0.8f, sprint = 2.6f },
            // The licence of this model forbids to earn money with it.
            new CarModel { id = "aventador", name = "LAMBORGHINI AVENTADOR", note = "Roof off, V12 behind your ears, all four wheels push", by = "vecarz", licence = "CC BY-NC 4.0", wide = 1.137f, high = 1.12f, half = 2.385f, frontX = .861f, frontZ = 1.2548f, rearX = .854f, rearZ = -1.4477f, radiusFront = .3253f, radiusRear = .3459f, eyeY = 1.0f, eyeZ = 1.2f, roof = 1.12f, rim = .07f, slow = 0.87f, fast = 0.82f, stop = 0.92f, pull = 0.67f, start = 0.74f, top = 340, gears = 7, shift = 0.1f, motor = Motor.V12, engine = "V12, middle", turn = 1.0f, tail = 1.25f, lean = .85f, revs = 8700, later = 5.1f, sprint = 3.3f },
            new CarModel { id = "w17", name = "MERCEDES W17", note = "The silver arrow of 2026: light, sharp, brutal brakes", by = "Dave Love SketchFab", open = true, livery = "TEAM COLOURS", wide = .959f, high = .95f, half = 2.695f, frontX = .7789f, frontZ = 1.4464f, rearX = .7367f, rearZ = -1.9538f, radiusFront = .3544f, radiusRear = .3543f, eyeY = .847f, eyeZ = -.05f, roof = 1.12f, rim = .035f, pull = 1.02f, top = 356, later = 0.1f, sprint = 2.9f },
            // The two four by fours for the open world (Tools/suv.py). The licence of the first one forbids to earn money with it.
            new CarModel { id = "urus", name = "LAMBORGHINI URUS", note = "Super SUV: four driven wheels, long springs, V8 biturbo", by = "SDC PERFORMANCE", licence = "CC BY-NC 4.0", wide = 1.091f, high = 1.603f, half = 2.474f, frontX = .8194f, frontZ = 1.4426f, rearX = .8364f, rearZ = -1.4813f, radiusFront = .3694f, radiusRear = .3694f, eyeY = 1.44f, eyeZ = .80f, roof = 1.62f, rim = .10f, slow = 0.76f, fast = 0.66f, stop = 0.84f, pull = 0.60f, start = 0.72f, top = 305, gears = 8, shift = 0.09f, motor = Motor.V8Turbo, engine = "V8 biturbo, 4x4", turn = .93f, tail = .95f, lean = 1.5f, revs = 6900, later = 10.6f, sprint = 3.4f, rough = .9f },
            new CarModel { id = "g65", name = "MERCEDES-AMG G 65", note = "The box that climbs everything: V12 biturbo, three locks", by = "Mona x Supercars", wide = 1.003f, high = 1.862f, half = 2.301f, frontX = .8403f, frontZ = 1.5306f, rearX = .8199f, rearZ = -1.2699f, radiusFront = .392f, radiusRear = .392f, eyeY = 1.60f, eyeZ = .62f, roof = 1.88f, rim = .08f, slow = 0.66f, fast = 0.50f, stop = 0.74f, pull = 0.50f, start = 0.62f, top = 235, gears = 7, shift = 0.14f, motor = Motor.V12Turbo, engine = "V12 biturbo, 4x4", turn = .84f, tail = .85f, lean = 1.85f, revs = 6200, later = 20.0f, sprint = 3.9f, rough = 1 },
            // The vehicles of the work, numbers 21 to 25. Their shapes come from cars of the garage and of the traffic (Tools/livery.py), so their sizes are those of VOLTA, HAMMER and of "mover", "bus" and "box" in Rides.
            new CarModel { id = "cab", name = "CITY CAB", note = "Soft, easy and always clean: the customer pays for the ride", by = "vinish.dev", work = true, wide = .97f, high = 1.40f, half = 2.298f, frontX = .800f, frontZ = 1.5282f, rearX = .805f, rearZ = -1.3918f, radiusFront = .345f, radiusRear = .345f, eyeY = 1.20f, eyeZ = 1.02f, roof = 1.58f, rim = .22f, slow = 0.64f, fast = 0.52f, stop = 0.66f, pull = 0.22f, start = 0.24f, top = 190, gears = 6, shift = 0.24f, motor = Motor.Turbo, engine = "4 cylinders, turbo", turn = .88f, tail = .7f, lean = 1.75f, revs = 6400, later = 26, sprint = 5.2f },
            new CarModel { id = "patrol", name = "PATROL V8", note = "Pulls hard, holds well, and everybody makes room", by = "vinish.dev", work = true, siren = true, wide = .98f, high = 1.37f, half = 2.435f, frontX = .795f, frontZ = 1.4745f, rearX = .800f, rearZ = -1.3155f, radiusFront = .350f, radiusRear = .360f, eyeY = 1.24f, eyeZ = .92f, roof = 1.56f, rim = .12f, slow = 0.78f, fast = 0.66f, stop = 0.84f, pull = 0.55f, start = 0.68f, top = 282, gears = 6, shift = 0.14f, motor = Motor.V8, engine = "V8, police tune", turn = .98f, tail = 1.1f, lean = 1.15f, revs = 7000, later = 10.5f, sprint = 3.6f },
            new CarModel { id = "medic", name = "RESCUE VAN", note = "Tall and heavy, but it has to be there first", by = "unitycoder.com", licence = "VibeLicense 1.0", work = true, siren = true, large = .25f, wide = 1.0f, high = 2.10f, half = 2.50f, frontX = .87f, frontZ = 1.58f, rearX = .87f, rearZ = -1.58f, radiusFront = .36f, radiusRear = .36f, eyeY = 1.52f, eyeZ = 1.62f, roof = 2.28f, rim = .30f, slow = 0.60f, fast = 0.46f, stop = 0.58f, pull = 0.22f, start = 0.22f, top = 178, gears = 6, shift = 0.2f, motor = Motor.V8Turbo, engine = "Diesel, turbo", turn = .80f, tail = .5f, lean = 2.1f, revs = 5200, later = 30, sprint = 5.0f },
            new CarModel { id = "citybus", name = "CITY BUS", note = "Eleven metres: turn in late, and mind the tail", by = "Apex Drive", licence = "made for this game", work = true, large = 1, wide = 1.27f, high = 3.20f, half = 5.40f, frontX = 1.05f, frontZ = 3.35f, rearX = 1.05f, rearZ = -2.75f, radiusFront = .50f, radiusRear = .50f, eyeY = 2.25f, eyeZ = 5.50f, roof = 3.24f, rim = .5f, slow = 0.30f, fast = 0.20f, stop = 0.29f, pull = 0.05f, start = 0.0185f, top = 92, gears = 5, shift = 0.45f, motor = Motor.V8Turbo, engine = "Diesel, rear", turn = .5f, tail = 0, lean = 2.4f, revs = 3800, later = 99, sprint = 30 },
            new CarModel { id = "hauler", name = "HAULER", note = "Box truck: slow away, slow to stop, honest work", by = "unitycoder.com", licence = "VibeLicense 1.0", work = true, large = .7f, wide = 1.15f, high = 3.10f, half = 3.25f, frontX = 1.0f, frontZ = 1.95f, rearX = 1.0f, rearZ = -1.95f, radiusFront = .46f, radiusRear = .46f, eyeY = 1.92f, eyeZ = 2.06f, roof = 3.16f, rim = .30f, slow = 0.36f, fast = 0.24f, stop = 0.33f, pull = 0.062f, start = 0.022f, top = 98, gears = 6, shift = 0.4f, motor = Motor.V8Turbo, engine = "Diesel, front", turn = .6f, tail = 0, lean = 2.3f, revs = 4200, later = 99, sprint = 30 },
        };
        /// <summary>The numbers of the cars in the order of the show room: from cheap to dear.</summary>
        public static readonly int[] Shelf = All.Select((c, i) => i).Where(i => !All[i].work).OrderBy(i => All[i].price).ThenBy(i => i).ToArray();
        public static CarModel Of(int i) => All[Math.Clamp(i, 0, All.Length - 1)];
        /// <summary>Its number, or -1 when there is no such car.</summary>
        public static int Find(string id) { for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i; return -1; }
        /// <summary>Is this the number of a vehicle of the work? Nobody owns one of them, whatever a save or the net says.</summary>
        public static bool Work(int i) => i >= 0 && i < All.Length && All[i].work;
        /// <summary>The car that somebody brings to a race: a number that this game does not know, or a vehicle of the work, is the Formula car.</summary>
        public static int Raced(int i) => i > 0 && i < All.Length && !All[i].work ? i : 0;

        /// <summary>What car number i is made of, without the upgrades of the garage.</summary>
        public static CarSpec Spec(int i) { var c = new CarSpec(); if (i <= 0 || i >= All.Length) return Front(c); var m = All[i]; Shape(c, m); Pace(c, m); Tyres(c, m); Body(c, m); Rough(c, m); if (m.large > 0) Heavy(c, m); return Front(c); }
        static void Rough(CarSpec c, CarModel m) { c.rough = m.rough; c.awd = m.rough > 0 ? .5f : m.id == "aventador" || m.motor == Motor.Electric ? .4f : 0; c.clear = m.rough > 0 ? .27f : .115f; c.roof = m.high; if (m.rough <= 0) return; c.arcTravel = .15f + .03f * m.rough; c.arcFloat = 1.42f; c.arcDamp = .36f; c.massY = .42f; }

        /// <summary>
        /// A van, a truck, a bus: the further it goes, the more weight one feels. They lean far out and turn in slowly, they never slide, their front wheels turn further than those of a car, or eleven metres would not come round a corner of the town.
        /// </summary>
        static void Heavy(CarSpec c, CarModel m)
        {
            float w = m.large; float Mix(float a, float b) => a + (b - a) * w;
            // How hard it goes round a bend: not by the grip of the tyres, which has to stay, but by how far the driver can turn the wheels at this speed.
            c.arcSlow = Math.Max(c.arcSlow, 17); c.arcFast = Math.Max(c.arcFast, 17); c.arcReach = Mix(.78f, .44f); c.arcRound = Mix(1.3f, .62f); c.arcNose = Mix(12, 7); c.arcSteady = Mix(3, 1.5f); c.mechanicalLock = Mix(.56f, .82f);
            // Nothing slides: the brake in a bend, the hand brake and DRIFT only slow it down.
            if (w > .5f) { c.arcEaseIn = c.arcSpinIn = c.arcTailMost = c.arcBoost = 0; c.arcLever = 5; } c.arcTail = 0; c.arcLift *= 1 - .7f * w;
            // The body: tall, soft across, long along. A bend that asks for all of arcReach leans it by that share of arcRoll.
            c.arcRoll = Mix(8.5f, 12); c.arcNod = Mix(3.4f, 1.5f); c.arcRise = Mix(3.0f, 1.0f); c.arcFloat = Mix(1.15f, 1.0f); c.arcTravel = Mix(.13f, .15f); c.arcDamp = .36f; c.arcShift = .04f; c.clear = Mix(.18f, .28f);
            c.reverse = Mix(6, 3.5f); c.roof = m.high;
        }
        // The weight of the car that a person drives lies further in front than in the cars of the computers, which drive with the real tyre model.
        static CarSpec Front(CarSpec c) { c.massZ = c.rearAxle + CarSpec.FrontShare * c.Wheelbase; return c; }

        /// <summary>
        /// A car of the others in the race of somebody who drives car number mine. All together they are as quick as that car, so a race stays a race with every car,
        /// but each keeps a good part of what it does better or worse than the field: one runs away on the straight, one brakes later, one comes out of the bend first.
        /// </summary>
        public static CarSpec Rival(int i, int mine)
        {
            var c = new CarSpec(); if (Raced(i) == 0) return c; CarModel m = All[i], o = Of(mine); Shape(c, m); var f = Field(mine); float Mix(Func<CarModel, float> v, float own = .4f) { float sum = 0; foreach (int k in f) sum += v(All[k]); return v(o) * MathF.Pow(v(m) * f.Length / sum, own); }
            // Its tyres are those of the Formula car, which hold more than it asks of them: computers drive with the real tyre model, and must not slip off the line.
            Pace(c, new CarModel { slow = Mix(k => k.slow), fast = Mix(k => k.fast), stop = Mix(k => k.stop), pull = Mix(k => k.pull), start = Mix(k => k.start), top = Mix(k => k.top), radiusRear = m.radiusRear, gears = m.gears, shift = m.shift, motor = m.motor, revs = m.revs, voice = m.voice }); Body(c, m); return c;
        }
        /// <summary>Races against other people: every car keeps its shape and its sound and goes like the Formula car, so that only the driver counts. A number that this game does not know yet is a Formula car.</summary>
        public static CarSpec Online(int i) { var c = new CarSpec(); if (i <= 0 || i >= All.Length) return Front(c); var m = All[i]; if (m.work) return Spec(i); Shape(c, m); Pace(c, new CarModel { radiusRear = m.radiusRear, revs = m.revs }); Sound(c, m); return Front(c); }
        /// <summary>Who drives against car number mine: Formula cars against a car with open wheels, against a closed one the eleven that come nearest to it, so slow cars meet slow ones and quick ones quick ones.</summary>
        public static int Against(int mine, int r) { if (Of(mine).open || mine <= 0) return 0; var f = Field(mine); return f[r * Apart(f.Length) % f.Length]; }
        const int Others = 11;
        static int[] Field(int mine) { if (fields[Math.Max(0, mine)] == null) { var o = Of(mine); fields[Math.Max(0, mine)] = All.Select((c, i) => i).Where(i => i > 0 && i != mine && !All[i].open && !All[i].work && (All[i].rough <= 0 || o.rough > 0)).OrderBy(i => Math.Abs(All[i].later - o.later)).ThenBy(i => i).Take(Others).ToArray(); } return fields[Math.Max(0, mine)]; }
        static readonly int[][] fields = new int[All.Length][];
        // Steps through the list, so that neighbours in it do not always meet. Without a common divisor nobody comes twice before all were there.
        static int Apart(int n) { int s = 5; while (Shared(s, n) > 1) s++; return s; }
        static int Shared(int a, int b) => b == 0 ? a : Shared(b, a % b);

        // The mass stays that of the Formula car for all: springs, dampers and helpers are made for it, and cars that touch push each other evenly.
        static void Shape(CarSpec c, CarModel m)
        {
            float old = c.Wheelbase, share = (c.massZ - c.rearAxle) / old, oldTrack = c.frontTrack; c.frontAxle = m.frontZ; c.rearAxle = m.rearZ; c.frontTrack = m.frontX; c.rearTrack = m.rearX; c.radiusFront = m.radiusFront; c.radiusRear = m.radiusRear;
            c.halfWidth = m.wide; c.halfLength = c.noseZ = m.half; c.tailZ = -m.half; c.massZ = c.rearAxle + share * c.Wheelbase; c.ride = 0; if (!m.open) { c.massY = .31f; c.mechanicalLock = .42f; c.tightest = .19f; }
            // A shorter car with the same mass turns and nods as before when its inertia shrinks with it.
            float k = c.Wheelbase / old, w = m.rearX / oldTrack; c.inertiaYaw *= k * k; c.inertiaPitch *= k * k; c.inertiaRoll *= w * w;
        }

        // The springs: a closed car leans, dives and squats more than the flat Formula car and swings slower, an old heavy one most of all. It hardly changes how the car drives (see ArcadeDrive), only how it feels.
        static void Body(CarSpec c, CarModel m) { if (m.open) return; float l = m.lean; c.arcRoll = 4.1f * l; c.arcNod = 2.6f * l; c.arcRise = 2.6f * l; c.arcFloat = 1.55f / MathF.Pow(l, .45f); c.arcTravel = .085f * MathF.Pow(l, .4f); c.arcDamp = .3f; c.arcShift /= MathF.Max(1, MathF.Pow(l, 1.2f)); }   // arcShift: a soft body that still swings must not throw the car off its line

        static void Pace(CarSpec c, CarModel m)
        {
            // The engine in other numbers: q for the revs, t for the torque. The last gear ends at its top speed, and there the air holds it.
            float q = m.revs / 13200, faster = m.top / Top, pull = Pulls(m.pull), t = pull * faster / q; ref var e = ref c.engine; e.idleRpm = m.motor == Motor.Race ? e.idleRpm * q : m.motor == Motor.Electric ? 120 : m.revs * .14f; e.limiterRpm *= q; e.inertia /= q * q; e.frictionBase *= t; e.frictionPerRpm *= t / q;
            var torque = Torque(m.motor); for (int i = 0; i < e.curveRpm.Length; i++) { e.curveRpm[i] *= q; e.curveTorque[i] = (torque == null ? e.curveTorque[i] : 560 * torque[i]) * t; }
            c.gearbox.primaryRatio *= q / faster * (m.radiusRear / .3124f); c.gearbox.launchRpm = m.motor == Motor.Race ? c.gearbox.launchRpm * q : m.motor == Motor.Electric ? 240 : m.revs * .5f; c.gearbox.shiftTime = .03f + .4f * m.shift; c.upshift *= q; c.downshift *= q; if (m.gears != 8) Gears(c, m.gears);
            Sound(c, m); c.drag *= pull / (faster * faster);
            c.arcSlow *= Holds(m.slow); c.arcFast *= Holds(m.fast); c.arcBrakeSlow *= m.stop; c.arcBrakeFast *= m.stop; c.arcStart *= Starts(m.start); if (m.start < .95f) c.launch = c.mass * c.arcStart * m.radiusRear; c.arcBoost *= .35f + .65f * m.pull; c.arcBoostTop *= faster * .98f + .02f;
            c.arcTurn *= m.turn; c.arcBack *= m.turn; c.arcTail *= m.tail; c.arcHangSlow *= .75f + .25f * m.tail; c.arcHangFast *= .75f + .25f * m.tail; 
            // With less grip the rear answers later: a smaller angle at its best grip and less pull from the gas keep the slides short enough to catch.
            float g = (Holds(m.slow) + Holds(m.fast)) * .5f; c.arcPeakRear *= (.8f + .2f * m.tail) * g; c.arcPower *= g;
        }
        // Grip of the heavy car: a road car holds clearly less than a Formula car, but it must bite into a bend. So only a part of the difference counts there; the engine, the brakes and the top speed keep the cars apart.
        // And pickup: every car leaps off as soon as the foot is down. What the lists say still ranks them, but the slow ones lie closer to the quick ones.
        static float Pulls(float share) => share < 1 ? MathF.Pow(share, .62f) : share; static float Starts(float share) => share < 1 ? MathF.Pow(share, .5f) : share;
        static float Holds(float share) => 1 - (1 - share) * .62f;
        static void Sound(CarSpec c, CarModel m) { c.motor = m.motor; c.voiceLow = c.engine.idleRpm; c.voiceHigh = c.engine.limiterRpm; c.voicePitch = m.motor == Motor.Race ? m.voice : m.revs / Loops(m.motor); }
        // Highest revs that the sounds of the kinds were made for (Tools/audio/engines.py).
        static float Loops(Motor m) => m switch { Motor.V8 => 6800, Motor.V10 => 9800, Motor.V12 => 8900, Motor.Flat => 9200, Motor.Turbo => 8200, Motor.V8Turbo => 6900, Motor.V12Turbo => 6200, _ => 10500 };
        // Torque of the kinds of engines at the revs of CarSpec.curveRpm, 1 near the end of a gear: a V8 pulls from below, a turbo wakes up in the middle, an electric one gives everything at once.
        static float[] Torque(Motor m) => m switch { Motor.V8 or Motor.V8Turbo => new[] { 1.35f, 1.5f, 1.55f, 1.48f, 1.34f, 1.2f, 1, .7f }, Motor.Turbo => new[] { .55f, .92f, 1.45f, 1.42f, 1.3f, 1.18f, 1, .75f }, Motor.Electric => new[] { 2.6f, 2.5f, 1.79f, 1.39f, 1.19f, 1.09f, 1, .92f }, Motor.Race => null, _ => new[] { .75f, .92f, 1.05f, 1.12f, 1.13f, 1.08f, 1, .82f } };
        // Another number of gears between the same last one and a first one that is long when there are few. The gearbox must not jump back after it went up, so it goes down later when the steps are wide.
        static void Gears(CarSpec c, int n)
        {
            float last = c.gearbox.gears[^1], spread = n == 2 ? 1.9f : 2.3f + .17f * n, step = 1; var g = new float[n]; for (int i = 0; i < n; i++) { g[i] = last * (n == 1 ? 1 : MathF.Pow(spread, MathF.Pow((n - 1 - i) / (float)(n - 1), 1.15f))); if (i > 0) step = Math.Max(step, g[i - 1] / g[i]); }
            c.gearbox.gears = g; c.downshift = Math.Min(c.downshift, c.upshift / step * .82f);
        }
        // For the handlings with the real tyre model and for EASY.
        static void Tyres(CarSpec c, CarModel m) { c.gripFront *= m.slow; c.gripRear *= m.slow; c.gripAlong *= .5f + .5f * m.slow; c.down *= m.fast; c.brakeTorque *= m.stop; c.easySlow *= m.slow; c.easyFast *= m.fast; c.easyBrake *= m.stop; }
    }
}
