using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexDrive
{
    /// <summary>What the person wants: round wheel or buttons on the screen, keys, gamepad.</summary>
    public sealed class DriverInput
    {
        public float wheel, gas, brake; public bool wheelHeld, left, right, boost, flap, hand; public Vector2 look; public bool looking;       // set by the wheel, pedals and buttons on the screen
        public bool cameraTap, pauseTap, resetTap, startTap; public int shift;
        public float Steer { get; private set; } public bool Touched { get; private set; }
        public float feel { get; private set; } = 1; public float gasFeel { get; private set; } = 1; public float brakeFeel { get; private set; } = 1; public float lookFeel { get; private set; } = 1;   // sensitivity, from the settings
        float tiltBase, still, boostAge; bool tiltOn, boostOn; float raw, button, smooth;

        /// <summary>The curve of the wheel: fine near the middle, full at the end.</summary>
        public static float Curve(float v) => v * (.55f + .45f * Mathf.Abs(v));

        public Controls Read(Save s, CarSim sim, float dt)
        {
            var c = new Controls(); var k = Keyboard.current; var g = Gamepad.current; float side = 0; bool stick = false; float gas01 = 0, brake01 = 0; boolean(ref c); Feels(s); sim.quick = s.quick;
            if (k != null)
            {
                side += (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0); if (k.upArrowKey.isPressed || k.wKey.isPressed) gas01 = 1; if (k.downArrowKey.isPressed || k.sKey.isPressed) brake01 = 1; c.boost |= k.leftShiftKey.isPressed; c.hand |= k.spaceKey.isPressed; c.flap |= k.fKey.isPressed;
                cameraTap |= k.cKey.wasPressedThisFrame; pauseTap |= k.escapeKey.wasPressedThisFrame || k.pKey.wasPressedThisFrame; resetTap |= k.rKey.wasPressedThisFrame; if (k.eKey.wasPressedThisFrame) shift = 1; if (k.qKey.wasPressedThisFrame) shift = -1;
            }
            if (g != null) { float x = g.leftStick.x.ReadValue(); if (Mathf.Abs(x) > .06f) { raw = Curve(x); stick = true; } gas01 = Mathf.Max(gas01, Mathf.Pow(g.rightTrigger.ReadValue(), 1 / gasFeel)); brake01 = Mathf.Max(brake01, Mathf.Pow(g.leftTrigger.ReadValue(), 1 / brakeFeel)); c.boost |= g.buttonSouth.isPressed; c.flap |= g.buttonNorth.isPressed; c.hand |= g.buttonEast.isPressed; cameraTap |= g.selectButton.wasPressedThisFrame; pauseTap |= g.startButton.wasPressedThisFrame; if (g.rightShoulder.wasPressedThisFrame) shift = 1; if (g.leftShoulder.wasPressedThisFrame) shift = -1; }
            side += (right ? 1 : 0) - (left ? 1 : 0); side = Mathf.Clamp(side, -1, 1);
            c.steer = Turn(s, side, stick, sim.forward, dt); Touched = wheelHeld || side != 0;
            gas01 = Mathf.Max(gas01, gas); brake01 = Mathf.Max(brake01, brake); c.brake = brake01; c.throttle = s.autoGas && brake01 < .05f ? 1 : gas01; c.shift = shift; shift = 0; Boost(ref c, sim, dt); Drift(ref c, s, sim, dt);
            // The brake held in a standing car rolls it backwards.
            still = brake01 > .2f && gas01 < .05f && sim.forward < .8f ? still + dt : sim.reversing && brake01 > .2f ? still : 0; c.back = still > .3f; return c;
            void boolean(ref Controls o) { o.boost = boost; o.flap = flap; o.hand = hand; }
        }

        void Feels(Save s) { feel = Mathf.Clamp(s.feel, Slide.Low, Slide.High); gasFeel = Mathf.Clamp(s.gasFeel, Slide.Low, Slide.High); brakeFeel = Mathf.Clamp(s.brakeFeel, Slide.Low, Slide.High); lookFeel = Mathf.Clamp(s.lookFeel, Slide.Low, Slide.High); }
        // Buttons turn the wheel step by step, a thumb on the wheel turns it at once. side: a button to the left or right; hand: raw comes from a stick.
        float Turn(Save s, float side, bool hand, float speed, float dt)
        {
            if (wheelHeld) { raw = Curve(wheel); hand = true; }
            else if (!hand)
            {
                if (s.steering == 2) { raw = Tilt(); hand = true; }
                // A button is pressed or not: less sensitive turns the wheel less far, more sensitive turns it sooner.
                else return Steer = raw = Novice.Hand(ref button, ref smooth, side * Mathf.Min(1, .4f + .6f * feel), speed, dt * Mathf.Max(1, feel));
            }
            button = smooth = 0; float want = Mathf.Clamp(raw * feel, -1, 1); Steer = Mathf.Lerp(Steer, want, 1 - Mathf.Exp(-dt * (hand ? Mathf.Lerp(30, 22, speed / 80) : 15))); if (Mathf.Abs(Steer) < .002f && want == 0) Steer = 0; return Steer;
        }
        /// <summary>To try the steering out on the page of the settings, without a car.</summary>
        public float Try(Save s, float dt) { Feels(s); Touched = wheelHeld || left || right; return Turn(s, (right ? 1 : 0) - (left ? 1 : 0), false, 40, dt); }

        float Tilt()
        {
            var a = Accelerometer.current; if (a == null) return 0; if (!a.enabled) InputSystem.EnableDevice(a); var v = a.acceleration.ReadValue(); float now = Mathf.Atan2(v.x, Mathf.Sqrt(v.y * v.y + v.z * v.z)) * Mathf.Rad2Deg; if (!tiltOn) { tiltOn = true; tiltBase = Mathf.Clamp(now, -8, 8); } float t = (now - tiltBase) / 26; return Mathf.Clamp(t * (.6f + .4f * Mathf.Abs(t)), -1, 1);
        }
        // The boost of the heavy car: one tap, and it runs until the store is empty, the driver brakes or lifts, or taps again. The thumb has a second to get back to the gas.
        public void BoostTap() { boostOn = !boostOn; boostAge = 0; }
        public void BoostOff() { boostOn = false; }
        void Boost(ref Controls c, CarSim sim, float dt)
        {
            if (!sim.Arcade) { boostOn = false; return; } c.boost &= !boost; if (!boostOn) return; boostAge += dt; if (boostAge < 1 && c.brake < .05f) c.throttle = 1; if (c.brake > .2f || boostAge > 1 && c.throttle < .2f || boostAge > .1f && sim.charge < .01f) boostOn = false; c.boost |= boostOn;
        }
        // DRIFT with one thumb: it leaves the gas to press DRIFT, so the gas stays on meanwhile, and for a moment after it, until the thumb is back. With a second finger on the gas that finger decides.
        // BRAKE TAP, if the person has switched it on: gas, an arrow held, a short tap on the brake, and the car slides until the wheel is straight, the brake is pressed again or the gas is let go.
        float gasAge = 9, driftEnd, tapAge, straightAge; bool keepGas, handWas, tapReady, braked, tapped, back;
        void Drift(ref Controls c, Save s, CarSim sim, float dt)
        {
            if (!sim.Arcade) { keepGas = handWas = tapped = false; return; } bool foot = c.throttle > .4f, stop = c.brake > .3f; gasAge = foot ? 0 : gasAge + dt; tapAge += dt;
            if (s.brakeDrift)
            {
                if (stop && !braked) { if (tapped) { tapped = false; tapReady = false; } else tapReady = gasAge < .5f; tapAge = 0; } if (!stop && braked && tapReady && tapAge < .28f && Mathf.Abs(c.steer) > .4f && sim.forward > 14) { tapped = keepGas = true; back = false; gasAge = straightAge = 0; }
                straightAge = Mathf.Abs(c.steer) < .15f ? straightAge + dt : 0; back |= foot; if (tapped && (straightAge > .2f || sim.forward < 8 || (back ? !foot : gasAge > .7f))) tapped = keepGas = false; c.hand |= tapped;
            }
            else tapped = false;
            braked = stop; if (c.hand && !handWas && !tapped) keepGas = gasAge < .5f; if (c.hand && foot && !tapped) keepGas = false; if (!c.hand && handWas) driftEnd = keepGas ? .6f : 0; handWas = c.hand; driftEnd -= dt; if (keepGas && !stop && (c.hand || driftEnd > 0)) c.throttle = 1;
        }
        public void Level() { tiltOn = false; }
        public void Free() { wheel = gas = brake = still = 0; wheelHeld = left = right = boost = flap = hand = looking = boostOn = keepGas = handWas = tapReady = braked = tapped = false; gasAge = 9; driftEnd = 0; look = Vector2.zero; raw = button = smooth = 0; Steer = 0; cameraTap = pauseTap = resetTap = startTap = false; shift = 0; }
    }

    /// <summary>Brakes for the person where the bend ahead asks for it, if they want this help.</summary>
    public static class BrakeHelp
    {
        /// <summary>So much too fast one may be before the little help brakes. Who brakes himself is quicker.</summary>
        public const float Little = 1.16f;
        /// <summary>0 no need, above 0 how hard.</summary>
        public static float Need(CarSim sim, float pace = .96f)
        {
            float v = sim.forward; if (v < 14) return 0; var c = sim.circuit; if (!sim.Arcade) pace *= Mathf.Sqrt(sim.spec.gripFront / 1.74f); float allow = Mathf.Min(sim.Allowed(c.Wrap(sim.s + v * .05f)), sim.Allowed(c.Wrap(sim.s + v * .17f))) * pace * (1 - .008f * Mathf.Min(6, Mathf.Abs(sim.x - c.Line(sim.s)))); return Mathf.Clamp01((v - allow) * .2f);
        }
    }
}
