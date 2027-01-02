using UnityEngine;

namespace ApexDrive
{
    public enum View { Chase, Far, Cockpit, Onboard, Nose }

    /// <summary>The camera: behind the car on springs, on the car, in the driver's eyes, or around the car in the garage.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class CameraRig : MonoBehaviour
    {
        public static readonly string[] Names = { "CHASE", "FAR", "COCKPIT", "ONBOARD", "NOSE" };
        public Camera cam; public F1Car car; public View view; public bool show, photo;        // photo: for a picture, the eye stays where the finger left it; show: turn around the standing car
        public Vector2 peek; public bool held; OrbitLook orbit; SpringFollow follow; Vector2 peeked => orbit.Now;   // peek: degrees that the person looks to the side and up, all the way round and a little up and down; held: the finger is on the screen
        float outside; bool leaves;   // outside: 0 to 1, the eye has left its place on the car to look at it from all sides
        /// <summary>The eye sits in the car.</summary>
        public bool Inside => view == View.Cockpit && outside < .35f;
        /// <summary>The eye goes round the car, close to it.</summary>
        public bool Round => outside > .35f || view <= View.Far && Mathf.Abs(peeked.x) + Mathf.Abs(peeked.y) > 20;
        public float turn = 215, high = 11, away = 7.2f, side; public bool turning = true; public float sway; public Vector3 look = new Vector3(0, .55f, 0); public float showFov = 36;
        float camX, camV, yaw, slope, back, nod, nodV, seenY, hitTime = 9, hitPower, fov = 54, camS, carS, dip, dipV, clock, lean, kerb, yawV, eyeTurn, thrust, punch, punchV, showTurn, showHigh, showAway; Vector3 showLook; bool fresh = true, pushed;

        // height, distance, degrees down, field of view
        static readonly Vector4[] Shots = { new Vector4(2.3f, 6.5f, 7.2f, 54), new Vector4(3.7f, 9.6f, 10.2f, 54) };
        // The same for the heavy car, but above its roof and behind its tail.
        static readonly Vector4[] Ties = { new Vector4(1f, 2.85f, 9.5f, 60), new Vector4(2.3f, 5.8f, 12.5f, 60) };

        // Where the eye is behind the standing car.
        Vector4 Rest(CarSim sim) { if (!sim.Arcade) return Shots[view == View.Far ? 1 : 0]; var tie = Ties[view == View.Far ? 1 : 0]; tie.x += car.Look.Roof.y; tie.y += sim.spec.halfLength; return tie; }

        public void Fresh() { fresh = true; finish = false; scene = 0; }
        // With the heavy car walls and cars are touched often: only a real hit shakes the picture, and a small one does not cut off a big one.
        public void Hit(float power) { bool heavy = car && car.Sim != null && car.Sim.Arcade; if (power < (heavy ? 3.5f : 1.2f)) return; float p = Mathf.Clamp01(power / (heavy ? 16 : 11)); if (hitTime < .5f && p < hitPower * Mathf.Exp(-7 * hitTime)) return; hitTime = 0; hitPower = p; }
        /// <summary>A quiver between -1 and 1 without hard turns, about so many times a second.</summary>
        float Quiver(float often, float line) => Mathf.PerlinNoise(clock * often * 1.6f, line) * 2 - 1;
        /// <summary>The body comes down hard on its springs: the eye goes down with it. power: metres per second.</summary>
        public void Thud(float power) { dipV -= Mathf.Min(power, 4) * .28f; }
        /// <summary>A gear goes in: the head nods.</summary>
        public void Nod(float power) { nodV += power; }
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
                float k = Mathf.SmoothStep(0, 1, (at - First) / (1 - First)), turnTo = Mathf.Lerp(152, 0, k); var shot = Rest(car.Sim); float far = Mathf.Lerp(4.7f, shot.y, k), up = Mathf.Lerp(.85f, shot.x, k); var q = Quaternion.Euler(0, t.eulerAngles.y + turnTo, 0); p = t.position + q * new Vector3(0, up, -far); to = Vector3.Lerp(t.position + Vector3.up * .55f, p + Quaternion.Euler(shot.z, t.eulerAngles.y, 0) * Vector3.forward * far, k * k); fov_ = Mathf.Lerp(44, shot.w, k);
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
            var sim = car.Sim; var t = car.transform; float v = sim.Arcade && sim.forward > -1 ? sim.speed : sim.forward, fast = Mathf.Clamp01((v * 3.6f - 90) / 230); float push = hitTime < .7f ? Mathf.Exp(-7 * hitTime) * Mathf.Sin(hitTime * 31) * hitPower : 0; float onKerb = 0; for (int i = 0; i < 4; i++) { var on = sim.wheels[i].surface; onKerb = Mathf.Max(onKerb, on == Surface.Kerb ? 1 : on == Surface.Gravel ? .9f : on == Surface.Grass ? .45f : on > Surface.Gravel ? .6f : 0); } kerb = Ease(kerb, v > 8 ? onKerb : 0, 14, dt);
            float want; if (view <= View.Far && sim.Arcade) Tied(sim, t, push, dt, out want); else if (view <= View.Far) Behind(sim, t, v, fast, push, dt, out want); else On(sim, t, v, fast, push, dt, out want); fov = fresh ? want : Ease(fov, want, 5, dt);
            // BOOST: a short jolt of the lens, then it opens and the eye falls back behind the car.
            if (fresh) thrust = punch = punchV = 0; else { if (sim.boosting && !pushed && sim.Arcade) punchV -= 45; thrust = Ease(thrust, sim.boosting ? 1 : 0, sim.boosting ? 5 : 2.6f, dt); punch += Spring(-punch, ref punchV, 15, .42f, dt); } pushed = sim.boosting;
            bool behind = view <= View.Far; cam.fieldOfView = Mathf.Clamp(fov + thrust * (behind ? 5 : sim.Arcade ? 5 : 3) + punch * (behind ? 1 : .5f), 20, 100); fresh = false;
        }

        // --- The open world: hills, holes and houses instead of a road with walls --------------------------------
        readonly OpenMap.Solid[] near = new OpenMap.Solid[24]; float lift, lifts, rough, roughWas, near01 = 1; readonly float[] springs = new float[4];
        static System.Numerics.Vector3 N3(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        // A place for the eye from which it sees the car: above the ground, not in a house, not under a crest.
        Vector3 Clear(OpenMap map, Vector3 mid, Vector3 at, float least, float dt)
        {
            float share = map.Sight(N3(mid), N3(at), near); near01 = fresh || share < near01 ? share : Ease(near01, share, 2.5f, dt); at = Vector3.Lerp(mid, at, Mathf.Max(.18f, near01)); float up = 0; for (int i = 1; i <= 4; i++) { float k = i / 4f; var p = Vector3.Lerp(mid, at, k); float g = map.Height(p.x, p.z, mid.y + .8f) + (i == 4 ? least : .35f); up = Mathf.Max(up, (g - p.y) / k); }
            lift = fresh ? up : Ease(lift, up, up > lift ? 14 : 3, dt); at.y += lift; at.y = Mathf.Max(at.y, map.Height(at.x, at.z, mid.y + .8f) + least * .7f); return at;
        }
        // Degrees by which the ground climbs along the way that the eye looks.
        float Climb(OpenMap map, Vector3 p, float way, float d) { var f = Quaternion.Euler(0, way, 0) * Vector3.forward * d; return Mathf.Clamp(Mathf.Atan2(map.Height(p.x + f.x, p.z + f.z, p.y + 1.5f) - map.Height(p.x - f.x, p.z - f.z, p.y + 1.5f), 2 * d) * Mathf.Rad2Deg, -24, 24); }
        // How much the ground shakes the wheels: the picture trembles with it a little, never more.
        void Rough(CarSim sim, float dt) { float sum = 0; for (int i = 0; i < 4; i++) { float c = sim.wheels[i].spring.compression; sum += Mathf.Abs(c - springs[i]); springs[i] = c; } if (fresh) { rough = 0; return; } rough = Ease(rough, Mathf.Clamp01(sum / 4 / Mathf.Max(dt, .001f) * 1.1f - .12f), 9, dt); }

        // Behind the heavy car the eye is tied to it, close behind its tail and a little above its roof. It looks where the car goes and comes round a moment after it, without swinging over, so that one sees the car turn first.
        // It does not nod or sway. In a slide it goes on looking where the car slides to, and one sees the car from the side.
        // Speed is seen: the faster, the wider the lens opens, and the eye comes closer and lower, so that the car stays as large while the road rushes past. It leans a degree or two into a hard bend, and from 150 km/h on it trembles a little.
        // So is the pull: with gas the car runs away from the eye and the lens opens, most in the low gears; for the moment of a shift both let go, then the next gear pulls again. On the brakes the car comes back to the eye.
        void Tied(CarSim sim, Transform t, float push, float dt, out float want)
        {
            var shot = Rest(sim); var c = sim.circuit; var vel = car.Velocity; vel.y = 0; float v = vel.magnitude, head = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, goal = head, whirl = sim.Spun;
            if (sim.forward > -1 || whirl > 0) goal += Mathf.DeltaAngle(head, Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg) * Mathf.Clamp01((v - 2) / 4);
            if (fresh) { yaw = goal; yawV = back = 0; follow.Fresh(); carS = camS = sim.s; } else { yaw = Mathf.Repeat(yaw + Spring(Mathf.DeltaAngle(yaw, goal), ref yawV, Mathf.Lerp(11, 7, whirl), 1, dt), 360); back = Ease(back, Mathf.Clamp(sim.accelForward * (sim.accelForward > 0 ? 1.1f : .3f), -.6f, 1f) * (1 - whirl), 4.5f, dt); }
            float open = Opened(v), far = shot.y + 1.2f * (1 - Mathf.Exp(-v / 16)) - 1.1f * open + back + thrust * .45f, high = shot.x - .32f * open, up = c.open == null ? Rise(sim, 9) : sim.airborne ? slope : Climb(c.open, t.position, yaw, 7), shiver = .13f * Mathf.Clamp01((v * 3.6f - 150) / 130); lean = fresh ? 0 : Ease(lean, Mathf.Clamp(-sim.accelSide * .45f, -1.8f, 1.8f) * (1 - whirl), 4, dt); slope = fresh ? up : Ease(slope, up, c.open != null ? 2.6f : 5, dt); Peek(dt); if (c.open != null) { TiedOpen(sim, t, c.open, shot, high, far, push, dt); want = shot.w + 14 * open + 4 * Mathf.Clamp(back, -.4f, 1); return; }
            // It follows the road and not the body, which moves on its springs.
            var from = t.position; c.Locate(new System.Numerics.Vector3(from.x, from.y, from.z), ref carS, out float beside); float road = c.Height(carS, Mathf.Clamp(beside, -7.2f, 7.2f)); from.y = road + (from.y - road) * .35f; seenY = fresh ? from.y : Ease(seenY, from.y, 16, dt); from.y = seenY;
            var at = from + Quaternion.Euler(-slope + peeked.y, yaw + peeked.x, 0) * new Vector3(push * .1f, high + push * .08f + Quiver(8, 17) * kerb * .02f, -far); at = Kept(c, at);
            cam.nearClipPlane = .3f; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(shot.z - slope + peeked.y + Quiver(21, 43) * shiver, yaw + peeked.x + Quiver(17, 31) * shiver, lean + push * .5f)); LookRound(sim, from, high, far, at); want = shot.w + 14 * open + 4 * Mathf.Clamp(back, -.4f, 1);
        }
        // The same behind a car that drives where it likes: here it follows the car up and down, softly over holes and at once in a jump.
        void TiedOpen(CarSim sim, Transform t, OpenMap map, Vector4 shot, float high, float far, float push, float dt)
        {
            Rough(sim, dt); var from = t.position; seenY = fresh ? from.y : Ease(seenY, from.y, 11, dt); from.y = Mathf.Clamp(seenY, from.y - .5f, from.y + .5f); seenY = from.y; var mid = from + Vector3.up * 1.0f; float shake = rough * .035f; var at = from + Quaternion.Euler(-slope + peeked.y, yaw + peeked.x, 0) * new Vector3(push * .1f + Quiver(6, 11) * shake * .6f, high + push * .08f + Quiver(8, 17) * shake, -far); at = Clear(map, mid, at, .75f, dt);
            cam.nearClipPlane = .3f; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(shot.z - slope + peeked.y + Mathf.Min(9, lift * 5) + Quiver(7, 23) * rough * .22f, yaw + peeked.x, lean + push * .5f + Quiver(5, 29) * rough * .3f)); LookRound(sim, from, high, far, at);
        }
        // Never inside a wall, never below the road.
        Vector3 Kept(Circuit c, Vector3 at)
        {
            if (c.open != null) return Clear(c.open, car.transform.position + Vector3.up, at, .75f, Time.deltaTime);
            c.Locate(new System.Numerics.Vector3(at.x, at.y, at.z), ref camS, out float x); float inside = Mathf.Clamp(x, -c.WallLeft(camS) + .5f, c.WallRight(camS) - .5f); if (inside != x) { var h = F1Car.V(c.Heading(camS)); at += new Vector3(h.z, 0, -h.x) * (inside - x); } at.y = Mathf.Max(at.y, c.Height(camS, Mathf.Clamp(inside, -9, 9)) + .8f); return at;
        }
        // Who looks around goes round the car, and the car stays in the middle of the picture.
        void LookRound(CarSim sim, Vector3 from, float high, float far, Vector3 at)
        {
            float all = Mathf.SmoothStep(0, 1, (Mathf.Abs(peeked.x) + Mathf.Abs(peeked.y) - 4) / 26); if (all <= 0) return; Orbit(sim, from, yaw, Mathf.Atan2(high - .75f, far) * Mathf.Rad2Deg, far, out var p, out var q); cam.transform.SetPositionAndRotation(Vector3.Lerp(at, p, all), Quaternion.Slerp(cam.transform.rotation, q, all));
        }

        void Behind(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            var shot = Shots[(int)view]; var c = sim.circuit; var vel = car.Velocity; float head = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, way = vel.sqrMagnitude > 16 && sim.forward > -1 ? Mathf.Atan2(vel.x, vel.z) * Mathf.Rad2Deg : head, goal = head + Mathf.Clamp(Mathf.DeltaAngle(head, way), -92, 92) * .4f, swift = 8 + 4 * fast;
            // The camera looks along the road, and the car moves in the picture: first it, then the eye.
            float beside = 0; if (sim.easy > .1f) { var way_ = c.Heading(c.Wrap(sim.s + 7 + v * .12f)); float road = Mathf.Atan2(way_.X, way_.Z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(road, head); if (Mathf.Abs(off) < 55) { goal = road + off * .16f; swift = 13; if (fresh || Mathf.Abs(sim.x - camX) > 3) { camX = sim.x; camV = 0; } camV += (sim.x - camX) * 78 * dt; camV *= Mathf.Exp(-15 * dt); camX += camV * dt; beside = Mathf.Clamp(camX - sim.x, -2.2f, 2.2f); } else camX = sim.x; } else camX = sim.x;
            if (fresh) { yaw = goal; yawV = 0; camS = sim.s; } else yaw = Mathf.Repeat(yaw + Spring(Mathf.DeltaAngle(yaw, goal), ref yawV, swift, 1, dt), 360);
            float far = shot.y + fast * .35f, high = shot.x - fast * .16f, up = Rise(sim, 9); slope = fresh ? up : Ease(slope, up, 5, dt);
            // The camera is thrown back when the car pulls away, and comes close when it brakes.
            if (fresh) { follow.Fresh(); back = nod = nodV = 0; } else { nod += Spring(-nod, ref nodV, 6.5f, .73f, dt); var off = Quaternion.Euler(0, -yaw, 0) * follow.Step(vel, 6.2f, .78f, .6f, dt); back = Mathf.Clamp(-off.z, -.5f, .75f) + nod; }
            float rough = fast * fast * .0065f + kerb * .017f; eyeTurn = fresh ? 0 : Ease(eyeTurn, sim.steerAngle * Mathf.Rad2Deg * (sim.easy > .1f ? .10f : .22f), 30, dt); Peek(dt); var from = t.position; if (fresh) dip = dipV = 0; seenY = fresh ? from.y : Ease(seenY, from.y, 22, dt); dipV += (-dip * 190 - dipV * 15) * dt; dip += dipV * dt; from.y = seenY + dip;
            var at = Kept(c, from + Quaternion.Euler(-slope + peeked.y, yaw + peeked.x, 0) * new Vector3(beside + push * .17f + Mathf.Sin(clock * 71) * rough, high + push * .12f + Mathf.Sin(clock * 89 + 2) * rough, -(far + back + sim.drift * .4f)));
            lean = Ease(lean, Mathf.Clamp(-sim.accelSide * .55f, -2.9f, 2.9f), 5, dt); cam.nearClipPlane = .3f; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(shot.z - slope - fast * .7f + peeked.y, yaw + peeked.x + eyeTurn, lean + push * .7f)); LookRound(sim, from, shot.x, far + back, at); want = shot.w + fast * fast * 12;
        }

        void Peek(float dt) { if (fresh) { orbit.Fresh(); outside = 0; leaves = false; } else orbit.Step(peek, held, dt); }

        // The eye anywhere on a ball around the car. Where a wall, the road or the roof of a tunnel is in the way it comes closer, it never stops.
        void Orbit(CarSim sim, Vector3 car_, float behind, float high, float far, out Vector3 at, out Quaternion rot)
        {
            var c = sim.circuit; var mid = car_ + Vector3.up * .75f; float up = Mathf.Clamp(high + peeked.y, 1.5f, 42); var way = Quaternion.Euler(up, behind + peeked.x, 0) * Vector3.back; float arm = far; if (fresh) camS = sim.s; if (c.open != null) { at = Clear(c.open, mid, mid + way * arm, .32f, Time.deltaTime); if ((at - mid).sqrMagnitude < .01f) at = mid + way; rot = Quaternion.LookRotation(mid + Vector3.up * .15f - at); return; }
            for (int i = 0; i < 2; i++)
            {
                at = mid + way * arm; var n = new System.Numerics.Vector3(at.x, at.y, at.z); float s = camS; c.Locate(n, ref s, out float x); float from = Mathf.Clamp(sim.x, -c.WallLeft(s) + .6f, c.WallRight(s) - .6f), end = Mathf.Clamp(x, -c.WallLeft(s) + .45f, c.WallRight(s) - .45f); if (end == x) { camS = s; break; }
                arm *= Mathf.Clamp01((end - from) / (x - from));
            }
            // Between the car and a wall there is little room: then it looks from above.
            at = mid + way * arm; float near = Mathf.Min(far, 3.2f); if (arm < near) at += Vector3.up * Mathf.Sqrt(near * near - arm * arm); { var n = new System.Numerics.Vector3(at.x, at.y, at.z); c.Locate(n, ref camS, out float x); float ground = c.Height(camS, Mathf.Clamp(x, -9, 9)); if (c.InTunnel(camS)) at.y = Mathf.Min(at.y, ground + 4); at.y = Mathf.Max(at.y, ground + .35f); }
            rot = Quaternion.LookRotation(mid + Vector3.up * .15f - at);
        }

        /// <summary>How far speed opens the lens, 0 to 1: all of it at 240 km/h.</summary>
        static float Opened(float v) => Mathf.Pow(Mathf.Clamp01((v * 3.6f - 50) / 190), 1.2f);
        /// <summary>Above 230 km/h the picture trembles a little, degrees: a pixel or two on a phone.</summary>
        static float Tremble(CarSim sim, float v) => sim.Arcade ? .075f * Mathf.Clamp01((v * 3.6f - 230) / 50) : 0;

        // Degrees by which the road climbs.
        static float Rise(CarSim sim, float d)
        {
            var c = sim.circuit; if (c.open != null) return 0; return Mathf.Atan2(c.Height(c.Wrap(sim.s + d), 0) - c.Height(c.Wrap(sim.s - d), 0), 2 * d) * Mathf.Rad2Deg;
        }

        void On(CarSim sim, Transform t, float v, float fast, float push, float dt, out float want)
        {
            Vector3 at; float down, steady; cam.nearClipPlane = .06f; Peek(dt);
            if (view == View.Cockpit) { at = car.Look.Eye + new Vector3(-Mathf.Clamp(sim.accelSide * .006f, -.03f, .03f), (Mathf.Sin(clock * 83) * .0012f + Mathf.Sin(clock * 57 + 1) * .0011f) * fast + kerb * Mathf.Sin(clock * 96) * .004f, Mathf.Clamp(-sim.accelForward * .012f, -.03f, .06f)); down = 5; want = 60 + fast * fast * 4; steady = .65f; }
            else if (view == View.Onboard) { at = car.Look.Roof + Vector3.up * (push * .03f); down = 9; want = 58 + fast * fast * 11; steady = .4f; } else { at = car.Look.Nose + Vector3.up * (push * .03f); down = 1; want = 60 + fast * fast * 11; steady = .5f; }
            // The heavy car moves the eye that sits on it: the nose goes down on the brakes and up on the gas, the road leans in the bends.
            if (sim.Arcade) steady *= .4f; if (car.Look) at.y += car.Look.hull.localPosition.y;
            var flat = Quaternion.Euler(-slope, Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg, 0); float up = sim.circuit.open != null ? Climb(sim.circuit.open, t.position, t.eulerAngles.y, 5) : Rise(sim, 6); slope = fresh ? up : Ease(slope, up, 7, dt); yaw = t.eulerAngles.y; back = nod = nodV = yawV = 0; follow.Fresh(); float tremble = Tremble(sim, v); seenY = t.position.y;
            float into = view == View.Cockpit ? sim.steerAngle * Mathf.Rad2Deg * .5f : sim.steerAngle * Mathf.Rad2Deg * .2f; side = Ease(side, into, 7, dt); cam.transform.SetPositionAndRotation(t.TransformPoint(at), Quaternion.Slerp(t.rotation, flat, steady) * Quaternion.Euler(down + peeked.y * .5f + Quiver(23, 43) * tremble, side + Mathf.Clamp(peeked.x, -75, 75) + Quiver(19, 31) * tremble, push * .8f));
            // Looking further round than a head turns, the eye leaves the car and goes round it. Back in front it takes its place again.
            float wide = Mathf.Abs(peeked.x); if (wide > 62 || peeked.y > 20) leaves = true; else if (wide < 46 && peeked.y < 13) leaves = false; outside = Mathf.MoveTowards(outside, leaves ? 1 : 0, dt * 3.2f);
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
