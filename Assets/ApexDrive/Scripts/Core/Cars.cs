using System;

namespace ApexDrive
{
    /// <summary>
    /// One car of the garage: its shape in metres and how it drives. The pace is told as a share of the Formula car, whose numbers stand in CarSpec.
    /// </summary>
    public sealed class CarModel
    {
        public string id, name, note, by; public int price;   // by: who made the 3D model; the licences ask for the name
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
            new CarModel { id = "vanguard", name = "VANGUARD 67", note = "Big V8, soft springs, always a little sideways", by = "SimonStrikesBack", wide = 1.0f, high = 1.49f, half = 2.40f, frontX = .8485f, frontZ = 1.430f, rearX = .8485f, rearZ = -1.469f, radiusFront = .3486f, radiusRear = .3486f, eyeY = 1.33f, eyeZ = .78f, roof = 1.50f, rim = .38f, slow = .74f, fast = .68f, stop = .78f, pull = .88f, top = 288, turn = .84f, tail = 1.9f, lean = 1.7f, revs = 6600, voice = .50f, later = 14f },
            new CarModel { id = "cheetah", name = "CHEETAH V12", note = "A wedge from the eighties with a huge wing", by = "mk2design", price = 1500, wide = 1.03f, high = 1.08f, half = 2.20f, frontX = .837f, frontZ = 1.1865f, rearX = .880f, rearZ = -1.2405f, radiusFront = .3106f, radiusRear = .3107f, eyeY = 1.06f, eyeZ = .82f, roof = 1.06f, rim = .36f, slow = .81f, fast = .78f, stop = .82f, pull = .88f, top = 312, turn = .96f, tail = 1.5f, lean = 1.2f, revs = 8600, voice = .74f, later = 9f },
            new CarModel { id = "concept", name = "NOVA CONCEPT", note = "Leaps off the line and out of slow bends", by = "Eric Chadwick, Darmstadt Graphics Group, Unity Fan", price = 3000, wide = 1.05f, high = 1.11f, half = 2.11f, frontX = .9525f, frontZ = 1.208f, rearX = .9523f, rearZ = -1.506f, radiusFront = .3725f, radiusRear = .3725f, eyeY = 1.12f, eyeZ = .82f, roof = 1.13f, rim = .10f, slow = .88f, fast = .78f, stop = .88f, pull = 1.08f, top = 300, turn = 1.0f, tail = 1.1f, lean = .9f, revs = 9200, voice = .86f, later = 6f },
            new CarModel { id = "goblin", name = "GOBLIN V12", note = "Low, wild and very fast on the straights", by = "ollitei", price = 5000, wide = 1.05f, high = 1.20f, half = 2.27f, frontX = .820f, frontZ = 1.198f, rearX = .906f, rearZ = -1.405f, radiusFront = .3389f, radiusRear = .3623f, eyeY = 1.17f, eyeZ = .88f, roof = 1.21f, rim = .09f, slow = .87f, fast = .84f, stop = .90f, pull = .98f, top = 336, turn = 1.0f, tail = 1.35f, lean = .9f, revs = 9400, voice = .82f, later = 5f },
            new CarModel { id = "abyss", name = "ABYSS GT", note = "Long tail and fins: glued to the road in fast bends", by = "Glas'kavin", price = 7500, wide = 1.05f, high = 1.23f, half = 2.51f, frontX = .837f, frontZ = 1.346f, rearX = .882f, rearZ = -1.318f, radiusFront = .3269f, radiusRear = .3514f, eyeY = 1.17f, eyeZ = 1.08f, roof = 1.26f, rim = .32f, slow = .90f, fast = .94f, stop = .94f, pull = .98f, top = 326, turn = 1.04f, tail = 1.1f, lean = .75f, revs = 9000, voice = .78f, later = 3.5f },
            new CarModel { id = "proto", name = "KA01 PROTOTYPE", note = "Built for long races, nearly a Formula car with a roof", by = "mosigana", price = 10000, wide = .95f, high = 1.12f, half = 2.37f, frontX = .787f, frontZ = 1.337f, rearX = .773f, rearZ = -1.619f, radiusFront = .3692f, radiusRear = .3617f, eyeY = 1.09f, eyeZ = 1.0f, roof = 1.16f, rim = .16f, slow = .95f, fast = 1.0f, stop = .98f, pull = 1.0f, top = 338, turn = 1.08f, tail = .85f, lean = .6f, revs = 9800, voice = .92f, later = 1f },
        };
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
        /// <summary>Who drives against car number mine: Formula cars against a Formula car, all others in a mixed field.</summary>
        public static int Against(int mine, int r) => mine <= 0 || mine >= All.Length ? 0 : (mine - 1 + 1 + r) % (All.Length - 1) + 1;

        // The mass stays that of the Formula car for all: springs, dampers and helpers are made for it, and cars that touch push each other evenly.
        static void Shape(CarSpec c, CarModel m)
        {
            float old = c.Wheelbase, share = (c.massZ - c.rearAxle) / old, oldTrack = c.frontTrack; c.frontAxle = m.frontZ; c.rearAxle = m.rearZ; c.frontTrack = m.frontX; c.rearTrack = m.rearX; c.radiusFront = m.radiusFront; c.radiusRear = m.radiusRear;
            c.halfWidth = m.wide; c.halfLength = c.noseZ = m.half; c.tailZ = -m.half; c.massZ = c.rearAxle + share * c.Wheelbase; c.massY = .31f; c.ride = 0; c.mechanicalLock = .42f; c.tightest = .19f;
            // A shorter car with the same mass turns and nods as before when its inertia shrinks with it.
            float k = c.Wheelbase / old, w = m.rearX / oldTrack; c.inertiaYaw *= k * k; c.inertiaPitch *= k * k; c.inertiaRoll *= w * w;
        }

        static void Pace(CarSpec c, CarModel m)
        {
            // The same engine in other numbers: q for the revs, t for the torque. The last gear ends at its top speed, and there the air holds it.
            float q = m.revs / 13200, faster = m.top / Top, t = m.pull * faster / q; ref var e = ref c.engine; e.idleRpm *= q; e.limiterRpm *= q; e.inertia /= q * q; e.frictionBase *= t; e.frictionPerRpm *= t / q; for (int i = 0; i < e.curveRpm.Length; i++) { e.curveRpm[i] *= q; e.curveTorque[i] *= t; }
            c.gearbox.primaryRatio *= q / faster * (m.radiusRear / .3124f); c.gearbox.launchRpm *= q; c.upshift *= q; c.downshift *= q; c.voiceLow *= q; c.voiceHigh *= q; c.voicePitch = m.voice; c.drag *= m.pull / (faster * faster);
            c.arcSlow *= m.slow; c.arcFast *= m.fast; c.arcBrakeSlow *= m.stop; c.arcBrakeFast *= m.stop; c.arcStart *= m.pull; c.arcBoostTop *= faster * .98f + .02f;
            c.arcTurn *= m.turn; c.arcBack *= m.turn; c.arcTail *= m.tail; c.arcHangSlow *= .75f + .25f * m.tail; c.arcHangFast *= .75f + .25f * m.tail; c.arcPeakRear *= .8f + .2f * m.tail;
        }
        // For the handlings with the real tyre model and for EASY.
        static void Tyres(CarSpec c, CarModel m) { c.gripFront *= m.slow; c.gripRear *= m.slow; c.gripAlong *= .5f + .5f * m.slow; c.down *= m.fast; c.brakeTorque *= m.stop; c.easySlow *= m.slow; c.easyFast *= m.fast; c.easyBrake *= m.stop; }
    }
}
