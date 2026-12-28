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
        // Grip in slow and in fast bends, brakes, push of the engine, km/h at the end of the last gear, how quickly it answers the wheel, how far the rear comes out, how far the body leans.
        public float slow = 1, fast = 1, stop = 1, pull = 1, top = Cars.Top, turn = 1, tail = 1, lean = 1;
        // Highest revs, and how deep the recordings of the engine sound.
        public float revs = 13200, voice = 1;
        // Seconds that a lap takes longer than with the Formula car (measured with the same driver).
        public float later;
    }

    /// <summary>All cars that one can drive. The number of a car is its place in this list and is kept in the save: new cars go to the end.</summary>
    public static class Cars
    {
        public const float Top = 352;   // km/h of the Formula car
        public static readonly CarModel[] All =
        {
            new CarModel { id = "formula", name = "FORMULA APEX", note = "Open wheels, wings and more grip than anything else", by = "Dave Love SketchFab" },
            new CarModel { id = "coupe", name = "HALCYON GT", note = "Front engine, calm and easy to place", by = "MMC Works", wide = 1.0f, high = 1.35f, half = 2.35f, frontX = .829f, frontZ = 1.424f, rearX = .8365f, rearZ = -1.501f, radiusFront = .379f, radiusRear = .379f, eyeY = 1.24f, eyeZ = .72f, roof = 1.36f, rim = .34f, slow = .80f, fast = .74f, stop = .84f, pull = .80f, top = 296, turn = .92f, tail = 1.2f, lean = 1.25f, revs = 8200, voice = .66f, later = 11.5f },
            new CarModel { id = "vanguard", name = "VANGUARD 67", note = "Big V8, soft springs, always a little sideways", by = "SimonStrikesBack", wide = 1.0f, high = 1.49f, half = 2.40f, frontX = .8485f, frontZ = 1.430f, rearX = .8485f, rearZ = -1.469f, radiusFront = .3486f, radiusRear = .3486f, eyeY = 1.33f, eyeZ = .78f, roof = 1.50f, rim = .38f, slow = .74f, fast = .68f, stop = .78f, pull = .88f, top = 288, turn = .84f, tail = 1.9f, lean = 1.7f, revs = 6600, voice = .50f, later = 13f },
            new CarModel { id = "cheetah", name = "CHEETAH V12", note = "A wedge from the eighties with a huge wing", by = "mk2design", price = 1500, wide = 1.03f, high = 1.08f, half = 2.20f, frontX = .837f, frontZ = 1.1865f, rearX = .880f, rearZ = -1.2405f, radiusFront = .3106f, radiusRear = .3107f, eyeY = 1.06f, eyeZ = .82f, roof = 1.06f, rim = .36f, slow = .81f, fast = .78f, stop = .82f, pull = .88f, top = 312, turn = .96f, tail = 1.5f, lean = 1.2f, revs = 8600, voice = .74f, later = 8.5f },
            new CarModel { id = "concept", name = "NOVA CONCEPT", note = "Leaps off the line and out of slow bends", by = "Eric Chadwick, Darmstadt Graphics Group, Unity Fan", price = 3000, wide = 1.05f, high = 1.11f, half = 2.11f, frontX = .9525f, frontZ = 1.208f, rearX = .9523f, rearZ = -1.506f, radiusFront = .3725f, radiusRear = .3725f, eyeY = 1.12f, eyeZ = .82f, roof = 1.13f, rim = .10f, slow = .88f, fast = .78f, stop = .88f, pull = 1.08f, top = 300, turn = 1.0f, tail = 1.1f, lean = .9f, revs = 9200, voice = .86f, later = 5.5f },
            new CarModel { id = "goblin", name = "GOBLIN V12", note = "Low, wild and very fast on the straights", by = "ollitei", price = 5000, wide = 1.05f, high = 1.20f, half = 2.27f, frontX = .820f, frontZ = 1.198f, rearX = .906f, rearZ = -1.405f, radiusFront = .3389f, radiusRear = .3623f, eyeY = 1.17f, eyeZ = .88f, roof = 1.21f, rim = .09f, slow = .87f, fast = .84f, stop = .90f, pull = .98f, top = 336, turn = 1.0f, tail = 1.35f, lean = .9f, revs = 9400, voice = .82f, later = 5f },
            new CarModel { id = "abyss", name = "ABYSS GT", note = "Long tail and fins: glued to the road in fast bends", by = "Glas'kavin", price = 7500, wide = 1.05f, high = 1.23f, half = 2.51f, frontX = .837f, frontZ = 1.346f, rearX = .882f, rearZ = -1.318f, radiusFront = .3269f, radiusRear = .3514f, eyeY = 1.17f, eyeZ = 1.08f, roof = 1.26f, rim = .32f, slow = .90f, fast = .94f, stop = .94f, pull = .98f, top = 326, turn = 1.04f, tail = 1.1f, lean = .75f, revs = 9000, voice = .78f, later = 3f },
            new CarModel { id = "proto", name = "KA01 PROTOTYPE", note = "Built for long races, nearly a Formula car with a roof", by = "mosigana", price = 10000, wide = .95f, high = 1.12f, half = 2.37f, frontX = .787f, frontZ = 1.337f, rearX = .773f, rearZ = -1.619f, radiusFront = .3692f, radiusRear = .3617f, eyeY = 1.09f, eyeZ = 1.0f, roof = 1.16f, rim = .16f, slow = .95f, fast = 1.0f, stop = .98f, pull = 1.0f, top = 338, turn = 1.08f, tail = .85f, lean = .6f, revs = 9800, voice = .92f, later = 1f },
            new CarModel { id = "azura", name = "AZURA TUNER", note = "Light on its feet, loves quick lefts and rights", by = "mk2design", price = 500, wide = .91f, high = 1.31f, half = 2.20f, frontX = .740f, frontZ = 1.2555f, rearX = .740f, rearZ = -1.3195f, radiusFront = .3523f, radiusRear = .3525f, eyeY = 1.22f, eyeZ = .78f, roof = 1.32f, rim = .42f, slow = .82f, fast = .73f, stop = .84f, pull = .78f, top = 286, turn = 1.06f, tail = 1.0f, lean = 1.1f, revs = 8900, voice = .80f, later = 12f },
            new CarModel { id = "kiri", name = "KIRI DRIFT 94", note = "Built to go sideways: the longest slides of all", by = "Daniel Zhabotinsky", price = 1000, wide = .91f, high = 1.32f, half = 2.20f, frontX = .7582f, frontZ = 1.255f, rearX = .7582f, rearZ = -1.2374f, radiusFront = .3017f, radiusRear = .3017f, eyeY = 1.22f, eyeZ = .80f, roof = 1.33f, rim = .36f, slow = .79f, fast = .72f, stop = .82f, pull = .88f, top = 288, turn = 1.0f, tail = 2.2f, lean = 1.2f, revs = 9000, voice = .84f, later = 11.5f },
            new CarModel { id = "muscle", name = "HAMMER V8", note = "Pushes hard out of every bend, and swings its tail", by = "vinish.dev", price = 2000, wide = .98f, high = 1.37f, half = 2.435f, frontX = .795f, frontZ = 1.4745f, rearX = .800f, rearZ = -1.3155f, radiusFront = .350f, radiusRear = .360f, eyeY = 1.30f, eyeZ = .66f, roof = 1.39f, rim = .12f, slow = .80f, fast = .72f, stop = .82f, pull = 1.04f, top = 302, turn = .90f, tail = 1.7f, lean = 1.45f, revs = 6800, voice = .52f, later = 9f },
            new CarModel { id = "volta", name = "VOLTA HYBRID", note = "Quiet saloon, electric kick off the line", by = "vinish.dev", price = 2500, wide = .97f, high = 1.40f, half = 2.298f, frontX = .800f, frontZ = 1.5282f, rearX = .805f, rearZ = -1.3918f, radiusFront = .345f, radiusRear = .345f, eyeY = 1.28f, eyeZ = .86f, roof = 1.41f, rim = .22f, slow = .83f, fast = .76f, stop = .88f, pull = 1.12f, top = 284, turn = .92f, tail = .8f, lean = 1.0f, revs = 9800, voice = .96f, later = 7.5f },
            new CarModel { id = "regent", name = "REGENT V12", note = "Grand tourer: long legs and good manners", by = "vinish.dev", price = 3500, wide = .98f, high = 1.33f, half = 2.39f, frontX = .790f, frontZ = 1.4939f, rearX = .800f, rearZ = -1.3061f, radiusFront = .355f, radiusRear = .360f, eyeY = 1.22f, eyeZ = .66f, roof = 1.34f, rim = .24f, slow = .83f, fast = .80f, stop = .88f, pull = .94f, top = 330, turn = .94f, tail = 1.2f, lean = 1.15f, revs = 8400, voice = .70f, later = 6.5f },
            new CarModel { id = "kestrel", name = "KESTREL RS", note = "Engine behind the axle: late brakes, early gas", by = "vinish.dev", price = 4000, wide = .96f, high = 1.26f, half = 2.166f, frontX = .772f, frontZ = 1.2611f, rearX = .785f, rearZ = -1.1989f, radiusFront = .335f, radiusRear = .350f, eyeY = 1.17f, eyeZ = .74f, roof = 1.27f, rim = .34f, slow = .90f, fast = .83f, stop = .97f, pull = .94f, top = 310, turn = 1.04f, tail = 1.3f, lean = .95f, revs = 9200, voice = .78f, later = 6f },
            new CarModel { id = "comet", name = "COMET LM", note = "Flat and slippery, made for long fast bends", by = "Han66st", price = 6000, wide = .99f, high = 1.15f, half = 2.25f, frontX = .802f, frontZ = 1.1162f, rearX = .802f, rearZ = -1.4835f, radiusFront = .3317f, radiusRear = .3317f, eyeY = 1.10f, eyeZ = .85f, roof = 1.16f, rim = .26f, slow = .87f, fast = .92f, stop = .92f, pull = .94f, top = 334, turn = 1.0f, tail = 1.0f, lean = .8f, revs = 8800, voice = .76f, later = 4f },
            new CarModel { id = "talon", name = "TALON V10", note = "Sharp as a knife: turns the moment you do", by = "vinish.dev", price = 6500, wide = 1.02f, high = 1.16f, half = 2.228f, frontX = .830f, frontZ = 1.3067f, rearX = .825f, rearZ = -1.3333f, radiusFront = .330f, radiusRear = .355f, eyeY = 1.08f, eyeZ = .80f, roof = 1.12f, rim = .10f, slow = .92f, fast = .87f, stop = .94f, pull = 1.0f, top = 322, turn = 1.12f, tail = 1.4f, lean = .8f, revs = 9600, voice = .86f, later = 4f },
            new CarModel { id = "zero", name = "ZERO 50", note = "From the day after tomorrow, quick everywhere", by = "Unity Fan", licence = "CC0", price = 12000, wide = 1.08f, high = 1.17f, half = 2.09f, frontX = .9785f, frontZ = 1.2868f, rearX = .9785f, rearZ = -1.4492f, radiusFront = .3634f, radiusRear = .3634f, eyeY = 1.12f, eyeZ = .85f, roof = 1.18f, rim = .08f, slow = .97f, fast = 1.0f, stop = 1.0f, pull = 1.03f, top = 342, turn = 1.06f, tail = .9f, lean = .6f, revs = 10800, voice = .98f, later = 1f },
            // The licence of this model forbids to earn money with it.
            new CarModel { id = "aventador", name = "LAMBORGHINI AVENTADOR", note = "Roof off, V12 behind your ears, all four wheels push", by = "vecarz", licence = "CC BY-NC 4.0", wide = 1.137f, high = 1.12f, half = 2.385f, frontX = .861f, frontZ = 1.2548f, rearX = .854f, rearZ = -1.4477f, radiusFront = .3253f, radiusRear = .3459f, eyeY = 1.07f, eyeZ = .62f, roof = 1.12f, rim = .07f, slow = .91f, fast = .88f, stop = .94f, pull = 1.05f, top = 338, turn = 1.0f, tail = 1.25f, lean = .85f, revs = 8700, voice = .72f, later = 3f },
            new CarModel { id = "w17", name = "MERCEDES W17", note = "The silver arrow of 2026: light, sharp, brutal brakes", by = "Dave Love SketchFab", open = true, livery = "TEAM COLOURS", wide = .959f, high = .95f, half = 2.695f, frontX = .7789f, frontZ = 1.4464f, rearX = .7367f, rearZ = -1.9538f, radiusFront = .3544f, radiusRear = .3543f, eyeY = .847f, eyeZ = -.05f, roof = 1.12f, rim = .035f, pull = 1.02f, top = 356 },
        };
        /// <summary>The numbers of the cars in the order of the show room: from cheap to dear.</summary>
        public static readonly int[] Shelf = All.Select((c, i) => i).OrderBy(i => All[i].price).ThenBy(i => i).ToArray();
        public static CarModel Of(int i) => All[Math.Clamp(i, 0, All.Length - 1)];

        /// <summary>What car number i is made of, without the upgrades of the garage.</summary>
        public static CarSpec Spec(int i) { var c = new CarSpec(); if (i <= 0 || i >= All.Length) return c; var m = All[i]; Shape(c, m); Pace(c, m); Tyres(c, m); return c; }

        /// <summary>A car of the others in the race of somebody who drives car number mine: its own shape, and the pace of that car with a little of its own character. So a race stays a race with every car.</summary>
        public static CarSpec Rival(int i, int mine, float own = .12f)
        {
            var c = new CarSpec(); if (i <= 0 || i >= All.Length) return c; CarModel m = All[i], o = Of(mine); float Mix(float a, float b) => a + (b - a) * own; Shape(c, m);
            // Its tyres are those of the Formula car, which hold more than it asks of them: computers drive with the real tyre model, and must not slip off the line.
            Pace(c, new CarModel { slow = Mix(o.slow, m.slow), fast = Mix(o.fast, m.fast), stop = Mix(o.stop, m.stop), pull = Mix(o.pull, m.pull), top = Mix(o.top, m.top), radiusRear = m.radiusRear, revs = m.revs, voice = m.voice }); return c;
        }
        /// <summary>Races against other people: every car keeps its shape and its sound and goes like the Formula car, so that only the driver counts. A number that this game does not know yet is a Formula car.</summary>
        public static CarSpec Online(int i) => Rival(i, 0, 0);
        /// <summary>Who drives against car number mine: Formula cars against a car with open wheels, all others in a mixed field without a second one of the own kind.</summary>
        public static int Against(int mine, int r) { int n = Closed.Length, at = Array.IndexOf(Closed, mine); return at < 0 ? 0 : Closed[(at + (r + 1) * Apart(n)) % n]; }
        static readonly int[] Closed = All.Select((c, i) => i).Where(i => i > 0 && !All[i].open).ToArray();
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

        static void Pace(CarSpec c, CarModel m)
        {
            // The same engine in other numbers: q for the revs, t for the torque. The last gear ends at its top speed, and there the air holds it.
            float q = m.revs / 13200, faster = m.top / Top, t = m.pull * faster / q; ref var e = ref c.engine; e.idleRpm *= q; e.limiterRpm *= q; e.inertia /= q * q; e.frictionBase *= t; e.frictionPerRpm *= t / q; for (int i = 0; i < e.curveRpm.Length; i++) { e.curveRpm[i] *= q; e.curveTorque[i] *= t; }
            c.gearbox.primaryRatio *= q / faster * (m.radiusRear / .3124f); c.gearbox.launchRpm *= q; c.upshift *= q; c.downshift *= q; c.voiceLow *= q; c.voiceHigh *= q; c.voicePitch = m.voice; c.drag *= m.pull / (faster * faster);
            c.arcSlow *= m.slow; c.arcFast *= m.fast; c.arcBrakeSlow *= m.stop; c.arcBrakeFast *= m.stop; c.arcStart *= m.pull; c.arcBoostTop *= faster * .98f + .02f;
            c.arcTurn *= m.turn; c.arcBack *= m.turn; c.arcTail *= m.tail; c.arcHangSlow *= .75f + .25f * m.tail; c.arcHangFast *= .75f + .25f * m.tail; 
            // With less grip the rear answers later: a smaller angle at its best grip and less pull from the gas keep the slides short enough to catch.
            float g = (m.slow + m.fast) * .5f; c.arcPeakRear *= (.8f + .2f * m.tail) * g; c.arcPower *= g;
        }
        // For the handlings with the real tyre model and for EASY.
        static void Tyres(CarSpec c, CarModel m) { c.gripFront *= m.slow; c.gripRear *= m.slow; c.gripAlong *= .5f + .5f * m.slow; c.down *= m.fast; c.brakeTorque *= m.stop; c.easySlow *= m.slow; c.easyFast *= m.fast; c.easyBrake *= m.stop; }
    }
}
