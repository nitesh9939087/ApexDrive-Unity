using System;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>
    /// The way the player's car drives unless SIM is chosen: made for thumbs. Springs, engine, gears, brakes and wheels are those of CarSim,
    /// but what the tyres do to the side comes from here. The nose turns first, the car follows it at once, and it never spins.
    /// On the circuit the wheel says how fast the car goes to the side of the road, the road itself is followed: the feel of the first web version.
    /// In the city the wheel says how fast the car turns. Who comes too fast for a bend goes wide, along the wall if need be, but goes on.
    /// </summary>
    public sealed partial class CarSim
    {
        public float easy { get; private set; }     // 0 to 1: how much of the sideways force comes from here now
        public float load { get; private set; }     // part of the grip in use, above 1 the car goes wide
        public float nose { get; private set; }     // radians that the wheel turns the car against the road
        float noseV, tail, tailV, jolt, joltV, hang, touchRest, press; int driftSide = 1;

        void EasyFresh() { nose = noseV = tail = tailV = jolt = joltV = hang = touchRest = press = load = 0; }
        static float Mix(float a, float b, float t) => a + (b - a) * t;
        static float Turned(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }
        // The pull of a tyre against what is asked of it, both as a part of its grip: it grows, bends over and falls again.
        static float Pull(float ask) { if (ask > 2) return 1; if (ask < -2) return -1; float q = ask / 1.7f; return MathF.Sin(1.7f * MathF.Atan(1.5f * q - .5f * MathF.Atan(q))); }

        /// <summary>Hardest pull of the tyres to the side at this speed, m/s².</summary>
        public float EasyGrip(float v) => Mix(spec.easySlow, spec.easyFast, Math.Clamp((v - 28) / 68, 0, 1)) * spec.easyMore * (1 - .2f * wet);

        void EasySide(Controls c, Vector3 com, Vector3 up, Vector3 ahead, Vector3 velocity, Vector3 spin, float dt)
        {
            float v = Math.Max(speed, 6), steer = Math.Clamp(c.steer, -1, 1), high = Math.Clamp((v - 28) / 68, 0, 1), most = EasyGrip(v), grip = 0; int down = 0; for (int i = 0; i < 4; i++) if (wheels[i].grounded) { down++; grip += wheels[i].surface == Surface.Paint && city == null ? .95f : 1; }
            if (down == 0) return; most *= grip / 4; var flat = new Vector3(velocity.X, 0, velocity.Z); float going = flat.Length(); var way = going > 1 ? flat / going : new Vector3(MathF.Sin(heading), 0, MathF.Cos(heading)); var side = new Vector3(way.Z, 0, -way.X);
            if (drift < .1f && Math.Abs(steer) > .12f) driftSide = Math.Sign(steer); bool sliding = drift > .3f; float pull, wantYaw, wantRate;
            joltV += (-jolt * 100 - 8 * joltV) * dt; jolt = Math.Clamp(jolt + joltV * dt, -.35f, .35f);
            hang += (drift * Mix(.30f, .52f, Math.Abs(steer)) * Mix(1, .62f, high) * driftSide - hang) * Math.Min(1, dt * 11);
            float road = 0, off = 0; if (city == null) { var h = circuit.Heading(s); road = MathF.Atan2(h.X, h.Z); off = Turned(heading - road); }
            if (city == null && Math.Abs(off) < .95f)
            {
                float bend = circuit.Bend(s); bend /= Math.Max(.4f, 1 - bend * x); var h = circuit.Heading(s); float vx = flat.X * h.Z - flat.Z * h.X, vs = Vector3.Dot(flat, h);
                // 1. The nose. Near a wall it goes only as far as there is room.
                float aside = steer * Mix(spec.asideSlow, spec.asideFast, high), room = (aside > 0 ? circuit.WallRight(s) - x : circuit.WallLeft(s) + x) - spec.halfWidth - .25f, may = Math.Max(0, room) * 4.2f; if (Math.Abs(aside) > may) aside = Math.Sign(aside) * may;
                // Who runs along a wall comes away from it by himself.
                float roomR = circuit.WallRight(s) - x - spec.halfWidth, roomL = circuit.WallLeft(s) + x - spec.halfWidth; if (roomR < .9f) aside = Math.Min(aside, (roomR - .9f) * 3.2f); if (roomL < .9f) aside = Math.Max(aside, (.9f - roomL) * 3.2f);
                float aim = Math.Clamp(aside / v, -.24f, .24f), quick = Mix(15, 11.5f, high) * (Math.Abs(aim) < Math.Abs(nose) || aim * nose < 0 ? 1.35f : 1); noseV += ((aim - nose) * quick * quick - 2 * .78f * quick * noseV) * dt; nose += noseV * dt;
                // 2. The tyres pull the car after it, as hard as they can. 3. A bend pushes to the outside, a fifth of it is given.
                float ask = (v * nose + driftSide * drift * 1.6f - vx) * (sliding ? 6 : 15), hold = sliding ? most * .8f : most; load += (Math.Abs(ask) / hold - load) * Math.Min(1, dt * 20); pull = (sliding ? Math.Clamp(ask, -hold, hold) : hold * Pull(ask / hold)) + .2f * vs * vs * bend;
                wantYaw = road + nose * 1.15f + Math.Clamp(vs * vs * bend / 50, -1, 1) * .05f + hang - jolt; wantRate = vs * bend + noseV * 1.15f;
                float a = 210 * Turned(wantYaw - heading) + 27 * (wantRate - yawRate); torque += up * (Math.Clamp(a, -130, 130) * spec.inertiaYaw * easy);
            }
            else
            {
                // The wheel turns the car; without a hand on it, it runs along the street.
                float hold = sliding ? most * .62f : most, full = Math.Min(v / spec.easyRound, hold * .95f / v), rate = steer * full * (sliding ? 1.25f : 1);
                if (city == null) { nose = noseV = 0; rate += Math.Clamp(-off * 1.8f, -1, 1) * (v < 18 ? 2.4f : 1.4f) * (1 - .5f * Math.Abs(steer)); }
                else if (Math.Abs(steer) < .04f && v > 9 && !sliding) { city.Lane(position0.X, position0.Z, heading, out _, out float along); float e = Turned(along - heading); if (Math.Abs(e) < .16f) rate += Math.Clamp(e * 1.5f, -.16f, .16f); }
                press += (rate - press) * Math.Min(1, dt * (Math.Abs(rate) < Math.Abs(press) || rate * press < 0 ? 15 : 11)); float beta = Math.Abs(forward) > 2 ? MathF.Atan2(sideways, Math.Abs(forward)) : 0;
                if (drift < .4f && Math.Abs(beta) > .17f) press += Math.Clamp((beta - Math.Sign(beta) * .15f) * 7, -2.4f, 2.4f) * (1 - drift * 2) * dt * 11;
                if (drift > .02f) press += ((beta + driftSide * Math.Abs(hang)) * 4.5f * drift + Math.Clamp(accelSide * 9.81f / v, -1.6f, 1.6f) * drift - press * drift) * Math.Min(1, dt * 9);
                float ask = (-sideways + (sliding ? hang * v * .75f : 0)) * (sliding ? 5 : 15); load += (Math.Abs(ask) / hold - load) * Math.Min(1, dt * 20); pull = sliding ? Math.Clamp(-sideways * 5, -hold, hold) : hold * Pull(ask / hold); if (forward < 0) pull = -pull; wantRate = press + joltV * -.5f;
                torque += up * (Math.Clamp(19 * (wantRate - yawRate), -70, 70) * spec.inertiaYaw * easy);
            }
            // Pushes across its way, so it costs no speed; low enough for the body to lean.
            var at = new Vector3(com.X, com.Y - spec.massY * .55f, com.Z); AddAt(side * (pull * spec.mass * easy), at, com);
            // Brakes that a person expects from this car.
            if (brake > .02f && forward > 3) force -= way * (spec.mass * spec.easyBrake * brake * easy * (1 - .2f * wet));
            // For smoke, marks and the sound of the tyres.
            for (int i = 0; i < 4; i++) { ref var w = ref wheels[i]; w.use = Mix(w.use, Math.Max(Math.Min(load, 2.2f) * .92f, Math.Abs(hang) * 4), easy); w.slipAngle = Mix(w.slipAngle, Math.Clamp(load - .1f, 0, 1.6f) * .11f + (i > 1 ? Math.Abs(hang) * .55f : 0), easy); }
            slide = Mix(slide, city == null ? -hang - jolt * .5f - Math.Clamp(load - 1, 0, 1) * .05f * Math.Sign(accelSide) : slide, easy);
        }

        // Almost standing: with gas it turns its nose to where the road goes, out of any corner of the wall.
        void EasyIdle(Vector3 up, float dt)
        {
            EasyFresh(); if (city != null || throttle < .2f || reversing) return; var h = circuit.Heading(s); float off = Turned(heading - MathF.Atan2(h.X, h.Z)); if (Math.Abs(off) < .08f) return; torque += up * (Math.Clamp(14 * (Math.Clamp(-off * 3, -1.5f, 1.5f) - yawRate), -30, 30) * spec.inertiaYaw);
        }

        // Walls of the circuit: the car is turned along them, loses a little, and goes on.
        void EasyWalls(Vector3 position, Vector3 com, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            wallHit = wallScrape = 0; touchRest -= dt; if (!walls || Math.Abs(x) < Math.Min(circuit.WallLeft(s), circuit.WallRight(s)) - 3.4f) return; float over = 0; bool r = false; float ws = s;
            for (int i = 0; i < 4; i++) { var p = position + right * ((i & 1) == 0 ? -spec.halfWidth : spec.halfWidth) + ahead * (i < 2 ? spec.noseZ : spec.tailZ); float ps = s; circuit.Locate(p, ref ps, out float px); bool q = px > 0; float o = Math.Abs(px) - (q ? circuit.WallRight(ps) : circuit.WallLeft(ps)); if (o > over) { over = o; r = q; ws = ps; } }
            if (over <= 0) return; var h = circuit.Heading(ws); var inward = new Vector3(h.Z, 0, -h.X) * (r ? -1 : 1); float into = -Vector3.Dot(velocity, inward), along = Vector3.Dot(velocity, h);
            float push = Math.Max(0, into * 1.12f + Math.Min(3, over * 12)); force += inward * (spec.mass * Math.Min(push / dt * .5f, 900));
            if (touchRest <= 0 && into > 1.5f) { float lost = Math.Clamp(.014f * (into - 1.5f), 0, .36f); force -= h * (along * lost * spec.mass / dt); joltV += (r ? 1 : -1) * Math.Min(1.7f, into * .2f); touchRest = .45f; noseV = 0; nose *= .3f; }
            if (Math.Abs(along) > 8) force -= h * (Math.Sign(along) * spec.mass * Math.Clamp((Math.Abs(along) - 8) * .4f, 0, 11));
            if (into > .6f) { wallHit = into; wallSide = r ? 1 : -1; } wallScrape = Math.Abs(along);
        }
    }
}
