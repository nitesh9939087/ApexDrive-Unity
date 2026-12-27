using UnityEngine;

namespace ApexDrive
{
    public enum View { Chase, Far, Cockpit, Onboard, Nose }

    /// <summary>The camera: behind the car on springs, on the car, in the driver's eyes, or around the car in the garage.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class CameraRig : MonoBehaviour
    {
        public static readonly string[] Names = { "CHASE", "FAR", "COCKPIT", "ONBOARD", "NOSE" }; float room = 1;
        public Camera cam; public F1Car car; public View view; public bool show;        // show: turn around the standing car
        public Vector2 peek; Vector2 peeked;   // degrees that the person looks to the side and up
        public float turn = 215, high = 11, away = 7.2f, side; public bool turning = true; public Vector3 look = new Vector3(0, .55f, 0); public float showFov = 36;
        float camX, camV, yaw, slope, back, backV, seenY, hitTime = 9, hitPower, fov = 54, camS, clock, lean, kerb, showTurn, showHigh, showAway; Vector3 showLook; bool fresh = true;

        // height, distance, degrees down, field of view
        static readonly Vector4[] Shots = { new Vector4(2.3f, 6.5f, 7.2f, 54), new Vector4(3.7f, 9.6f, 10.2f, 54) }, Town = { new Vector4(2.0f, 6.0f, 4.6f, 56), new Vector4(3.1f, 9.0f, 8.2f, 56) };

        public void Fresh() { fresh = true; }
        public void Hit(float power) { if (power < 1.2f) return; hitTime = 0; hitPower = Mathf.Clamp01(power / 11); }
        /// <summary>A gear goes in: the head nods.</summary>
        public void Nod(float power) { backV += power; }
        static float Ease(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-rate * dt));

        void LateUpdate()
        {
            if (!car || !cam) return; float dt = Mathf.Min(Time.deltaTime, .05f); if (show) { Around(Time.unscaledDeltaTime); return; } if (dt <= 0 && !fresh) return; clock += dt; hitTime += dt;
            var sim = car.Sim; var t = car.transform; float v = sim.forward, fast = Mathf.Clamp01((v * 3.6f - 90) / 230); float push = hitTime < .7f ? Mathf.Exp(-7 * hitTime) * Mathf.Sin(hitTime * 31) * hitPower : 0; bool onKerb = false; for (int i = 0; i < 4; i++) onKerb |= sim.wheels[i].surface == Surface.Kerb; kerb = Ease(kerb, onKerb && v > 8 ? 1 : 0, 14, dt);
            float want; if (view <= View.Far) Behind(sim, t, v, fast, push, dt, out want); else On(sim, t, v, fast, push, dt, out want); want += sim.boosting ? view <= View.Far ? 5 : 3 : 0; fov = fresh ? want : Ease(fov, want, 5, dt); cam.fieldOfView = Mathf.Clamp(fov, 20, 100); fresh = false;
        }

        void Behind(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            bool town = sim.city != null; var shot = (town ? Town : Shots)[(int)view]; if (town) fast = Mathf.Clamp01((v * 3.6f - 40) / 150); var c = sim.circuit; var vel = car.Velocity; float head = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, way = vel.sqrMagnitude > 16 && v > 0 ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg : head, goal = head + Mathf.Clamp(Mathf.DeltaAngle(head, way), -40, 40) * (sim.Arcade ? .55f : .4f); float swift = sim.Arcade ? 4.6f + 2.6f * fast : 5.5f + 3 * fast;
            // On the circuit the camera looks along the road, and the car moves in the picture: first it, then the eye.
            float beside = 0; if (sim.easy > .1f && sim.city == null) { var way_ = c.Heading(c.Wrap(sim.s + 7 + v * .12f)); float road = Mathf.Atan2(way_.X, way_.Z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(road, head); if (Mathf.Abs(off) < 55) { goal = road + off * .16f; swift = 9; if (fresh || Mathf.Abs(sim.x - camX) > 3) { camX = sim.x; camV = 0; } camV += (sim.x - camX) * 78 * dt; camV *= Mathf.Exp(-15 * dt); camX += camV * dt; beside = Mathf.Clamp(camX - sim.x, -2.2f, 2.2f); } else camX = sim.x; } else camX = sim.x;
            yaw = fresh ? goal : Mathf.LerpAngle(yaw, goal, 1 - Mathf.Exp(-swift * dt));
            float up = Rise(sim, t, 9); slope = fresh ? up : Ease(slope, up, 5, dt);
            // The camera is thrown back when the car pulls away and comes close when it brakes.
            float g = Mathf.Clamp(-sim.accelForward * .16f, -.42f, .7f) * -1; backV += ((g - back) * 42 - backV * 9.5f) * dt; back = fresh ? 0 : back + backV * dt; if (fresh) backV = 0;
            float rough = fast * fast * .0065f + kerb * .017f; peeked = fresh ? Vector2.zero : Vector2.Lerp(peeked, peek, 1 - Mathf.Exp(-14 * dt)); var turnQ = Quaternion.Euler(-slope + peeked.y, yaw + peeked.x, 0); var from = t.position; seenY = fresh ? from.y : Ease(seenY, from.y, 22, dt); from.y = seenY;
            var at = from + turnQ * new Vector3(beside + push * .17f + Mathf.Sin(clock * 71) * rough, shot.x - fast * .16f + push * .12f + Mathf.Sin(clock * 89 + 2) * rough, -(shot.y + fast * .35f + back + sim.drift * .4f));
            // Never inside a wall, never below the road.
            if (sim.city != null)
            {
                // The eye comes closer when a house stands behind the car.
                var head_ = from + Vector3.up * (shot.x * .7f); float free = 1; for (int i = 3; i <= 12; i++) { var q = Vector3.Lerp(head_, at, i / 12f); if (sim.city.Solid(new System.Numerics.Vector3(q.x, q.y, q.z), .35f)) { free = (i - 1) / 12f; break; } } room = fresh ? free : free < room ? free : Ease(room, free, 3, dt); at = Vector3.Lerp(head_, at, room); at.y = Mathf.Max(at.y, sim.city.Height(at.x, at.z) + .7f);
            }
            else
            {
            var n = new System.Numerics.Vector3(at.x, at.y, at.z); if (fresh) camS = sim.s; c.Locate(n, ref camS, out float x); float l = -c.WallLeft(camS) + .5f, r = c.WallRight(camS) - .5f, inside = Mathf.Clamp(x, l, r); if (inside != x) { var h = F1Car.V(c.Heading(camS)); at += new Vector3(h.z, 0, -h.x) * (inside - x); } float ground = c.Height(camS, Mathf.Clamp(inside, -9, 9)); at.y = Mathf.Max(at.y, ground + .8f);
            }
            lean = Ease(lean, Mathf.Clamp(-sim.accelSide * .55f, -2.4f, 2.4f), 5, dt); cam.nearClipPlane = .3f; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(shot.z - slope - fast * .7f + peeked.y, yaw + peeked.x + sim.steerAngle * Mathf.Rad2Deg * (sim.easy > .1f ? .10f : .22f), lean + push * .7f)); want = shot.w + (town ? fast * (1.6f - .6f * fast) * 15 : fast * fast * 12);
        }

        // Degrees by which the road climbs.
        static float Rise(CarSim sim, Transform t, float d)
        {
            if (sim.city != null) { var p = t.position; var f = t.forward; return Mathf.Atan2(sim.city.Level(p.x + f.x * d, p.z + f.z * d) - sim.city.Level(p.x - f.x * d, p.z - f.z * d), 2 * d) * Mathf.Rad2Deg; } var c = sim.circuit; return Mathf.Atan2(c.Height(c.Wrap(sim.s + d), 0) - c.Height(c.Wrap(sim.s - d), 0), 2 * d) * Mathf.Rad2Deg;
        }

        void On(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            Vector3 at; float down, steady; cam.nearClipPlane = .06f; peeked = fresh ? Vector2.zero : Vector2.Lerp(peeked, peek, 1 - Mathf.Exp(-14 * dt));
            if (view == View.Cockpit) { at = PlayerLook.Eye + new Vector3(-Mathf.Clamp(sim.accelSide * .006f, -.03f, .03f), (Mathf.Sin(clock * 83) * .0012f + Mathf.Sin(clock * 57 + 1) * .0011f) * fast + kerb * Mathf.Sin(clock * 96) * .004f, Mathf.Clamp(-sim.accelForward * .012f, -.03f, .06f)); down = 5; want = 60 + fast * fast * 4; steady = .65f; }
            else if (view == View.Onboard) { at = new Vector3(0, 1.17f + push * .03f, -.34f); down = 9; want = 58 + fast * fast * 11; steady = .4f; } else { at = car.street ? new Vector3(0, 1.03f + push * .03f, .95f) : new Vector3(0, .56f + push * .03f, 1.95f); down = car.street ? 3 : 1; want = 60 + fast * fast * 11; steady = .5f; }
            var flat = Quaternion.Euler(-slope, Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, 0); float up = Rise(sim, t, 6); slope = fresh ? up : Ease(slope, up, 7, dt); yaw = t.eulerAngles.y; back = backV = 0; seenY = t.position.y;
            float into = view == View.Cockpit ? sim.steerAngle * Mathf.Rad2Deg * .5f : sim.steerAngle * Mathf.Rad2Deg * .2f; side = Ease(side, into, 7, dt); cam.transform.SetPositionAndRotation(t.TransformPoint(at), Quaternion.Slerp(t.rotation, flat, steady) * Quaternion.Euler(down + peeked.y * .5f, side + Mathf.Clamp(peeked.x, -75, 75), push * .8f));
        }

        void Around(float dt)
        {
            dt = Mathf.Min(dt, .05f); if (turning) turn += dt * 5; showTurn = fresh ? turn : showTurn + Mathf.DeltaAngle(showTurn, turn) * (1 - Mathf.Exp(-6 * dt)); showHigh = fresh ? high : Ease(showHigh, high, 6, dt); showAway = fresh ? away : Ease(showAway, away, 5, dt); showLook = fresh ? look : Vector3.Lerp(showLook, look, 1 - Mathf.Exp(-5 * dt)); fov = fresh ? showFov : Ease(fov, showFov, 5, dt); fresh = false;
            var t = car.transform; var q = Quaternion.Euler(showHigh, t.eulerAngles.y + showTurn, 0); var to = t.TransformPoint(showLook); cam.nearClipPlane = .1f; var at = to + q * Vector3.back * showAway; at.y = Mathf.Max(at.y, t.position.y + .22f); cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); cam.fieldOfView = fov;
            // The picture leaves room at one side for the menu.
            if (side != 0) cam.transform.position += cam.transform.right * side * showAway;
        }
    }
}
