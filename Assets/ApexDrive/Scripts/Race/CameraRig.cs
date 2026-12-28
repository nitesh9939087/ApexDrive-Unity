using UnityEngine;

namespace ApexDrive
{
    public enum View { Chase, Far, Cockpit, Onboard, Nose }

    /// <summary>The camera: behind the car on springs, on the car, in the driver's eyes, or around the car in the garage.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class CameraRig : MonoBehaviour
    {
        public static readonly string[] Names = { "CHASE", "FAR", "COCKPIT", "ONBOARD", "NOSE" };
        public Camera cam; public F1Car car; public View view; public bool show;        // show: turn around the standing car
        public Vector2 peek; Vector2 peeked;   // degrees that the person looks to the side and up: all the way round, and from the road to nearly straight above
        float outside; bool leaves;   // outside: 0 to 1, the eye has left its place on the car to look at it from all sides
        /// <summary>The eye sits in the car.</summary>
        public bool Inside => view == View.Cockpit && outside < .35f;
        /// <summary>The eye goes round the car, close to it.</summary>
        public bool Round => outside > .35f || view <= View.Far && Mathf.Abs(peeked.x) + Mathf.Abs(peeked.y) > 20;
        public float turn = 215, high = 11, away = 7.2f, side; public bool turning = true; public float sway; public Vector3 look = new Vector3(0, .55f, 0); public float showFov = 36;
        float camX, camV, yaw, slope, back, backV, seenY, hitTime = 9, hitPower, fov = 54, camS, carS, dip, dipV, clock, lean, kerb, swing, swingV, yawV, eyeTurn, thrust, punch, punchV, showTurn, showHigh, showAway; Vector3 showLook; bool fresh = true, pushed;

        // height, distance, degrees down, field of view
        static readonly Vector4[] Shots = { new Vector4(2.3f, 6.5f, 7.2f, 54), new Vector4(3.7f, 9.6f, 10.2f, 54) };

        public void Fresh() { fresh = true; finish = false; scene = 0; }
        // With the heavy car walls and cars are touched often: only a real hit shakes the picture, and a small one does not cut off a big one.
        public void Hit(float power) { bool heavy = car && car.Sim != null && car.Sim.Arcade; if (power < (heavy ? 3.5f : 1.2f)) return; float p = Mathf.Clamp01(power / (heavy ? 16 : 11)); if (hitTime < .5f && p < hitPower * Mathf.Exp(-7 * hitTime)) return; hitTime = 0; hitPower = p; }
        /// <summary>A quiver between -1 and 1 without hard turns, about so many times a second.</summary>
        float Quiver(float often, float line) => Mathf.PerlinNoise(clock * often * 1.6f, line) * 2 - 1;
        /// <summary>The body comes down hard on its springs: the eye goes down with it. power: metres per second.</summary>
        public void Thud(float power) { dipV -= Mathf.Min(power, 4) * .28f; }
        /// <summary>A gear goes in: the head nods.</summary>
        public void Nod(float power) { backV += power; }
        static float Ease(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-rate * dt));
        /// <summary>A weight on a spring with a damper goes to its place. off: how far away that is; quick: how stiff the spring is, 1/s; damp: 1 without swinging over. The same at every frame rate.</summary>
        static float Spring(float off, ref float speed, float quick, float damp, float dt)
        {
            int n = Mathf.CeilToInt(dt / .006f); float h = dt / Mathf.Max(1, n), gone = 0; for (int i = 0; i < n; i++) { speed += ((off - gone) * quick * quick - speed * 2 * damp * quick) * h; gone += speed * h; } return gone;
        }

        // --- Scenes ----------------------------------------------------------------------------------------------
        float scene, sceneLong; bool finish; float finishTurn;
        /// <summary>Before the lights: along the grid, then round the own car to the place behind it. 0 ends it.</summary>
        public void Opening(float seconds) { scene = sceneLong = seconds; if (seconds <= 0) fresh = true; }
        /// <summary>After the flag: from behind round to the front of the car.</summary>
        public void Finish() { finish = true; finishTurn = 0; }

        void Scene(float dt)
        {
            scene -= dt; float at = 1 - Mathf.Max(0, scene) / sceneLong; const float First = .42f; var t = car.transform; var c = car.Sim.circuit; Vector3 p, to; float fov_;
            if (at < First)
            {
                // Low beside the cars, from the first row towards the own one.
                float k = at / First, s = car.Sim.s + Mathf.Lerp(66, 30, k); var q = c.Point(c.Wrap(s), 5.6f); var w = c.Point(c.Wrap(s - 13), -1.2f); p = new Vector3(q.X, c.Height(c.Wrap(s), 5.6f) + 1.05f + k * .5f, q.Z); to = new Vector3(w.X, c.Height(c.Wrap(s - 13), 0) + .7f, w.Z); fov_ = 46;
            }
            else
            {
                float k = Mathf.SmoothStep(0, 1, (at - First) / (1 - First)), turnTo = Mathf.Lerp(152, 0, k); var shot = Shots[view == View.Far ? 1 : 0]; float far = Mathf.Lerp(4.7f, shot.y, k), up = Mathf.Lerp(.85f, shot.x, k); var q = Quaternion.Euler(0, t.eulerAngles.y + turnTo, 0); p = t.position + q * new Vector3(0, up, -far); to = Vector3.Lerp(t.position + Vector3.up * .55f, p + Quaternion.Euler(shot.z, t.eulerAngles.y, 0) * Vector3.forward * far, k * k); fov_ = Mathf.Lerp(44, shot.w, k);
            }
            cam.nearClipPlane = .1f; cam.fieldOfView = fov_; fov = fov_; cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(to - p));
        }
        void Flag(float dt)
        {
            finishTurn = Mathf.Min(1, finishTurn + dt / 2.6f); float k = Mathf.SmoothStep(0, 1, finishTurn); var t = car.transform; var c = car.Sim.circuit; var q = Quaternion.Euler(0, t.eulerAngles.y + Mathf.Lerp(0, 158, k), 0); var p = t.position + q * new Vector3(0, Mathf.Lerp(2.1f, .9f, k), -Mathf.Lerp(6.4f, 5.4f, k)); var n = new System.Numerics.Vector3(p.x, p.y, p.z); float at = car.Sim.s; c.Locate(n, ref at, out float x); float inside = Mathf.Clamp(x, -c.WallLeft(at) + .6f, c.WallRight(at) - .6f); if (inside != x) { var h = F1Car.V(c.Heading(at)); p += new Vector3(h.z, 0, -h.x) * (inside - x); } p.y = Mathf.Max(p.y, c.Height(at, Mathf.Clamp(inside, -9, 9)) + .5f);
            fov = Ease(fov, 46, 3, dt); cam.nearClipPlane = .1f; cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(t.position + Vector3.up * .6f - p));
        }

        void LateUpdate()
        {
            if (!car || !cam) return; float dt = Mathf.Min(Time.deltaTime, .05f); if (show) { finish = false; scene = 0; Around(Time.unscaledDeltaTime); return; } if (scene > 0) { Scene(dt); return; } if (finish) { Flag(dt); return; } if (dt <= 0 && !fresh) return; clock += dt; hitTime += dt;
            var sim = car.Sim; var t = car.transform; float v = sim.Arcade && sim.forward > -1 ? sim.speed : sim.forward, fast = Mathf.Clamp01((v * 3.6f - 90) / 230); float push = hitTime < .7f ? Mathf.Exp(-7 * hitTime) * Mathf.Sin(hitTime * 31) * hitPower : 0; float onKerb = 0; for (int i = 0; i < 4; i++) { var on = sim.wheels[i].surface; onKerb = Mathf.Max(onKerb, on == Surface.Kerb ? 1 : on == Surface.Gravel ? .9f : on == Surface.Grass ? .45f : 0); } kerb = Ease(kerb, v > 8 ? onKerb : 0, 14, dt);
            float want; if (view <= View.Far) Behind(sim, t, v, fast, push, dt, out want); else On(sim, t, v, fast, push, dt, out want); fov = fresh ? want : Ease(fov, want, 5, dt);
            // BOOST: a short jolt of the lens, then it opens and the eye falls back behind the car.
            if (fresh) thrust = punch = punchV = 0; else { if (sim.boosting && !pushed && sim.Arcade) punchV -= 95; thrust = Ease(thrust, sim.boosting ? 1 : 0, sim.boosting ? 5 : 2.6f, dt); punch += Spring(-punch, ref punchV, 15, .42f, dt); } pushed = sim.boosting;
            bool behind = view <= View.Far; cam.fieldOfView = Mathf.Clamp(fov + thrust * (sim.Arcade ? behind ? 7 : 5 : behind ? 5 : 3) + punch * (behind ? 1 : .5f), 20, 100); fresh = false;
        }

        void Behind(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            var shot = Shots[(int)view]; var c = sim.circuit; var vel = car.Velocity; float head = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, way = vel.sqrMagnitude > 16 && sim.forward > -1 ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg : head, goal = head + Mathf.Clamp(Mathf.DeltaAngle(head, way), -92, 92) * (sim.Arcade ? .92f * Mathf.Clamp01((v - 4) / 9) : .4f);
            // The eye hangs on a loose spring behind the way that the car takes, not behind its nose. So the car turns in the picture first and the eye swings round after it, and in a slide one sees the car from the side.
            float swift = sim.Arcade ? 5.2f + 3.4f * fast : 8 + 4 * fast;
            // The camera looks along the road, and the car moves in the picture: first it, then the eye.
            float beside = 0; if (sim.easy > .1f) { var way_ = c.Heading(c.Wrap(sim.s + 7 + v * .12f)); float road = Mathf.Atan2(way_.X, way_.Z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(road, head); if (Mathf.Abs(off) < 55) { goal = road + off * .16f; swift = 13; if (fresh || Mathf.Abs(sim.x - camX) > 3) { camX = sim.x; camV = 0; } camV += (sim.x - camX) * 78 * dt; camV *= Mathf.Exp(-15 * dt); camX += camV * dt; beside = Mathf.Clamp(camX - sim.x, -2.2f, 2.2f); } else camX = sim.x; } else camX = sim.x;
            if (fresh) { yaw = goal; yawV = 0; } else yaw = Mathf.Repeat(yaw + Spring(Mathf.DeltaAngle(yaw, goal), ref yawV, swift, sim.Arcade ? .8f : 1, dt), 360);
            // The lens opens with speed; the eye of the heavy car comes closer and lower meanwhile, so that the car stays as big and the world rushes past it.
            float open = Mathf.Tan(shot.w * .5f * Mathf.Deg2Rad) / Mathf.Tan(Mathf.Max(shot.w, fov) * .5f * Mathf.Deg2Rad), far = sim.Arcade ? shot.y * Mathf.Lerp(1, open, .7f) : shot.y + fast * .35f, high = shot.x - fast * (sim.Arcade ? .38f : .16f);
            float up = Rise(sim, 9); slope = fresh ? up : Ease(slope, up, 5, dt);
            // The camera is thrown back when the car pulls away or gets BOOST, and comes close when it brakes; in a bend it is carried outwards.
            float g = Mathf.Clamp(-sim.accelForward * (sim.Arcade ? .33f : .16f), sim.Arcade ? -.52f : -.42f, sim.Arcade ? .6f : .7f) * -1 + (sim.Arcade ? thrust * .75f : 0); if (fresh) back = backV = swing = swingV = 0; else { back += Spring(g - back, ref backV, 6.5f, .73f, dt); swing += Spring((sim.Arcade ? Mathf.Clamp(sim.accelSide * .23f, -.65f, .65f) : 0) - swing, ref swingV, 5, .75f, dt); }
            float rough = sim.Arcade ? fast * fast * .006f + kerb * .012f + thrust * .008f : fast * fast * .0065f + kerb * .017f; eyeTurn = fresh ? 0 : Ease(eyeTurn, sim.steerAngle * Mathf.Rad2Deg * (sim.easy > .1f ? .10f : .22f), sim.Arcade ? 4 : 30, dt); float sx = sim.Arcade ? Quiver(7, 3) : Mathf.Sin(clock * 71), sy = sim.Arcade ? Quiver(8, 17) : Mathf.Sin(clock * 89 + 2); Peek(dt); var turnQ = Quaternion.Euler(-slope + peeked.y, yaw + peeked.x, 0); float tremble = Tremble(sim, v), tx = Quiver(19, 31) * tremble, ty = Quiver(23, 43) * tremble; var from = t.position; if (fresh) { carS = sim.s; dip = dipV = 0; }
            // The eye follows the road, not the body: so one sees the car dive, squat, hop over a kerb and fall back on its springs.
            c.Locate(new System.Numerics.Vector3(from.x, from.y, from.z), ref carS, out float beside_); float road_ = c.Height(carS, Mathf.Clamp(beside_, -7.2f, 7.2f)); if (sim.Arcade) from.y = road_ + (from.y - road_) * .35f; seenY = fresh ? from.y : Ease(seenY, from.y, 22, dt); dipV += (-dip * 190 - dipV * 15) * dt; dip += dipV * dt; from.y = seenY + dip;
            var at = from + turnQ * new Vector3(beside + swing + push * .17f + sx * rough, high + push * .12f + sy * rough, -(far + back + sim.drift * .4f));
            // Never inside a wall, never below the road.
            var n = new System.Numerics.Vector3(at.x, at.y, at.z); if (fresh) camS = sim.s; c.Locate(n, ref camS, out float x); float l = -c.WallLeft(camS) + .5f, r = c.WallRight(camS) - .5f, inside = Mathf.Clamp(x, l, r); if (inside != x) { var h = F1Car.V(c.Heading(camS)); at += new Vector3(h.z, 0, -h.x) * (inside - x); } float ground = c.Height(camS, Mathf.Clamp(inside, -9, 9)); at.y = Mathf.Max(at.y, ground + .8f);
            lean = Ease(lean, Mathf.Clamp(-sim.accelSide * (sim.Arcade ? 1.05f : .55f), -2.9f, 2.9f), 5, dt); cam.nearClipPlane = .3f; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(shot.z - slope - fast * (sim.Arcade ? 1.3f : .7f) + peeked.y - (sim.Arcade ? Mathf.Min(back, .6f) * 1.4f : 0) + ty, yaw + peeked.x + eyeTurn + tx, lean + push * .7f));
            // Who looks around goes round the car, and the car stays in the middle of the picture.
            float all = Mathf.SmoothStep(0, 1, (Mathf.Abs(peeked.x) + Mathf.Abs(peeked.y) - 4) / 26); if (all > 0) { Orbit(sim, from, yaw, Mathf.Atan2(shot.x - .75f, shot.y) * Mathf.Rad2Deg, far + back, out var p, out var q); cam.transform.SetPositionAndRotation(Vector3.Lerp(at, p, all), Quaternion.Slerp(cam.transform.rotation, q, all)); }
            want = shot.w + (sim.Arcade ? 14 * Opened(v) : fast * fast * 12);
        }

        void Peek(float dt) { float k = 1 - Mathf.Exp(-14 * dt); if (fresh) { peeked = Vector2.zero; outside = 0; leaves = false; } else peeked = new Vector2(Mathf.DeltaAngle(0, peeked.x + Mathf.DeltaAngle(peeked.x, peek.x) * k), Mathf.Lerp(peeked.y, peek.y, k)); }

        // The eye anywhere on a ball around the car. Where a wall, the road or the roof of a tunnel is in the way it comes closer, it never stops.
        void Orbit(CarSim sim, Vector3 car_, float behind, float high, float far, out Vector3 at, out Quaternion rot)
        {
            var c = sim.circuit; var mid = car_ + Vector3.up * .75f; float up = Mathf.Clamp(high + peeked.y, -14, 86); var way = Quaternion.Euler(up, behind + peeked.x, 0) * Vector3.back; float arm = far; if (fresh) camS = sim.s;
            for (int i = 0; i < 2; i++)
            {
                at = mid + way * arm; var n = new System.Numerics.Vector3(at.x, at.y, at.z); float s = camS; c.Locate(n, ref s, out float x); float from = Mathf.Clamp(sim.x, -c.WallLeft(s) + .6f, c.WallRight(s) - .6f), end = Mathf.Clamp(x, -c.WallLeft(s) + .45f, c.WallRight(s) - .45f); if (end == x) { camS = s; break; }
                arm *= Mathf.Clamp01((end - from) / (x - from));
            }
            // Between the car and a wall there is little room: then it looks from above.
            at = mid + way * arm; float near = Mathf.Min(far, 3.2f); if (arm < near) at += Vector3.up * Mathf.Sqrt(near * near - arm * arm); { var n = new System.Numerics.Vector3(at.x, at.y, at.z); c.Locate(n, ref camS, out float x); float ground = c.Height(camS, Mathf.Clamp(x, -9, 9)); if (c.InTunnel(camS)) at.y = Mathf.Min(at.y, ground + 4); at.y = Mathf.Max(at.y, ground + .35f); }
            rot = Quaternion.LookRotation(mid + Vector3.up * .15f - at);
        }

        /// <summary>How far speed opens the lens, 0 to 1: all of it at 270 km/h.</summary>
        static float Opened(float v) => Mathf.Pow(Mathf.Clamp01((v * 3.6f - 60) / 210), 1.3f);
        /// <summary>Above 230 km/h the picture trembles a little, degrees: a pixel or two on a phone.</summary>
        static float Tremble(CarSim sim, float v) => sim.Arcade ? .075f * Mathf.Clamp01((v * 3.6f - 230) / 50) : 0;

        // Degrees by which the road climbs.
        static float Rise(CarSim sim, float d)
        {
            var c = sim.circuit; return Mathf.Atan2(c.Height(c.Wrap(sim.s + d), 0) - c.Height(c.Wrap(sim.s - d), 0), 2 * d) * Mathf.Rad2Deg;
        }

        void On(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            Vector3 at; float down, steady; cam.nearClipPlane = .06f; Peek(dt);
            if (view == View.Cockpit) { at = car.Look.Eye + new Vector3(-Mathf.Clamp(sim.accelSide * .006f, -.03f, .03f), (Mathf.Sin(clock * 83) * .0012f + Mathf.Sin(clock * 57 + 1) * .0011f) * fast + kerb * Mathf.Sin(clock * 96) * .004f, Mathf.Clamp(-sim.accelForward * .012f, -.03f, .06f)); down = 5; want = 60 + fast * fast * 4; steady = .65f; }
            else if (view == View.Onboard) { at = car.Look.Roof + Vector3.up * (push * .03f); down = 9; want = 58 + fast * fast * 11; steady = .4f; } else { at = car.Look.Nose + Vector3.up * (push * .03f); down = 1; want = 60 + fast * fast * 11; steady = .5f; }
            // The heavy car moves the eye that sits on it: the nose goes down on the brakes and up on the gas, the road leans in the bends.
            if (sim.Arcade) steady *= .4f; if (car.Look) at.y += car.Look.hull.localPosition.y;
            var flat = Quaternion.Euler(-slope, Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, 0); float up = Rise(sim, 6); slope = fresh ? up : Ease(slope, up, 7, dt); yaw = t.eulerAngles.y; back = backV = yawV = swing = swingV = 0; float tremble = Tremble(sim, v); seenY = t.position.y;
            float into = view == View.Cockpit ? sim.steerAngle * Mathf.Rad2Deg * .5f : sim.steerAngle * Mathf.Rad2Deg * .2f; side = Ease(side, into, 7, dt); cam.transform.SetPositionAndRotation(t.TransformPoint(at), Quaternion.Slerp(t.rotation, flat, steady) * Quaternion.Euler(down + peeked.y * .5f + Quiver(23, 43) * tremble, side + Mathf.Clamp(peeked.x, -75, 75) + Quiver(19, 31) * tremble, push * .8f));
            // Looking further round than a head turns, the eye leaves the car and goes round it. Back in front it takes its place again.
            float wide = Mathf.Abs(peeked.x); if (wide > 62 || peeked.y > 26 || peeked.y < -16) leaves = true; else if (wide < 46 && peeked.y < 16 && peeked.y > -9) leaves = false; outside = Mathf.MoveTowards(outside, leaves ? 1 : 0, dt * 3.2f);
            if (outside > 0) { float k = Mathf.SmoothStep(0, 1, outside); Orbit(sim, t.position, yaw, 12, 6.2f, out var p, out var q); cam.nearClipPlane = .06f + .2f * k; cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, p, k), Quaternion.Slerp(cam.transform.rotation, q, k)); want = Mathf.Lerp(want, 54, k); }
        }

        void Around(float dt)
        {
            dt = Mathf.Min(dt, .05f); if (turning) turn += dt * 5; float aim = turn + Mathf.Sin(Time.unscaledTime * .3f) * sway; showTurn = fresh ? aim : showTurn + Mathf.DeltaAngle(showTurn, aim) * (1 - Mathf.Exp(-6 * dt)); showHigh = fresh ? high : Ease(showHigh, high, 6, dt); showAway = fresh ? away : Ease(showAway, away, 5, dt); showLook = fresh ? look : Vector3.Lerp(showLook, look, 1 - Mathf.Exp(-5 * dt)); fov = fresh ? showFov : Ease(fov, showFov, 5, dt); fresh = false;
            var t = car.transform; var q = Quaternion.Euler(showHigh, t.eulerAngles.y + showTurn, 0); var to = t.TransformPoint(showLook); cam.nearClipPlane = .1f; var at = to + q * Vector3.back * showAway; at.y = Mathf.Max(at.y, t.position.y + .22f); cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); cam.fieldOfView = fov;
            // sway: in front of a car that rolls on after its race. The camera stays over the road, not in the fence beside it.
            if (sway > 0) { var sim = car.Sim; var r = Vector3.Cross(Vector3.up, F1Car.V(sim.circuit.Heading(sim.s))); float x = sim.x + Vector3.Dot(at - t.position, r); at -= r * (x - Mathf.Clamp(x, -4.6f, 4.6f)); cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); }
            // The picture leaves room at one side for the menu.
            if (side != 0) cam.transform.position += cam.transform.right * side * showAway;
        }
    }
}
