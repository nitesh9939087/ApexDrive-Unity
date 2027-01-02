using ApexDrive.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>
    /// The person in the open world outside of his car: gets out, walks, runs, jumps, swims, shows a dance, gets in again. And what goes with a life there:
    /// the streets with their people, the jobs, the line on the road to where he wants to go.
    /// </summary>
    public sealed partial class Game
    {
        public TownView town { get; private set; } public Life life { get; private set; } public Route route { get; private set; } public Walker walker { get; private set; } public Human body { get; private set; }
        /// <summary>He is out of the car.</summary>
        public bool walks { get; private set; } Folk folk; System.Threading.Tasks.Task<Folk> reading; readonly Block[] blocks = new Block[16]; readonly Life.Now[] moment = new Life.Now[1]; bool pressed, jump; float eyeYaw, eyePitch = 12, eyeFar = 4.2f, eyeRest, eyeHigh, routeIn, doorsShut, wasSpeed, bodyWay, knocked; Act pose = Act.Idle; bool poses; int goalSeen = -1; Transform beam;
        /// <summary>A place on the map that he wants to be led to, when no job leads him.</summary>
        public Vector3? guide { get; private set; } public string guideName { get; private set; }
        /// <summary>He runs as fast as he can until he stands still.</summary>
        public bool sprint; public bool Busy => walks && life != null && life.busy;

        /// <summary>Where the person is, in the car or on his feet, and which way he looks, radians from north.</summary>
        public Vector3 Here => walks ? F1Car.V(walker.place) : me.transform.position; public float HereWay => walks ? walker.way : Turned;
        static N.Vector3 Num(Vector3 v) => new N.Vector3(v.x, v.y, v.z);

        // --- In and out of this world --------------------------------------------------------------------------------
        /// <summary>The people are read while the land is: that takes a moment, and nobody waits for it on the main thread.</summary>
        void ReadFolk() { if (folk != null || reading != null || !assets.people) return; var bytes = assets.people.bytes; reading = System.Threading.Tasks.Task.Run(() => new Folk(bytes)); }
        bool FolkRead() { if (folk != null || !assets.people) return true; if (reading == null) ReadFolk(); if (!reading.IsCompleted) return false; if (reading.IsFaulted) Debug.LogException(reading.Exception); else folk = reading.Result; return true; }
        void Arrive()
        {
            if (folk == null) return; if (!town) { town = TownView.Make(assets, land.transform.parent, map, folk); route = new Route(map); walker = new Walker(map); beam = Beam(); } save.life ??= new LifeSave(); life = new Life(map, town.streets, save.life, System.Environment.TickCount & 4095) { Said = Said, Paid = c => { save.credits = Mathf.Max(0, save.credits + c); if (c != 0) sounds.Play("cash_0", .7f); }, Coins = () => save.credits, Kept = save.Keep };
            walks = poses = sprint = false; guide = null; goalSeen = -1; knocked = 0; route.Clear(); town.Begin(); HowMuch(); PartsArrive();
        }
        // Behind the dark cover: his shape and shader are on the graphics chip before he is seen for the first time.
        void Warmed(bool on) { if (!town) return; if (!body) body = Human.Make(town.clothes, land.transform.parent, "You", save.life.who); body.gameObject.SetActive(on); if (on) { var t = cam.transform; body.transform.SetPositionAndRotation(t.position + t.forward * 5 - t.up, Quaternion.identity); } }
        void HowMuch() { if (town) town.Much(quality.Now, OpenRoom); }
        void Said(string big, string small, bool good) { hud.Say(big, small, good ? 1.9f : 2.2f, false, good ? Ui.Text : Ui.Red); sounds.Play(good ? "pop_0" : "back_0", .6f); }
        void DepartLife() { if (life != null) { PartsLeave(); life.Stop(false); } walks = false; rig.enabled = true; if (body) body.gameObject.SetActive(false); if (beam) beam.gameObject.SetActive(false); if (town) town.Close(); hud?.Walk(false); life = null; }

        // --- Getting out and in ----------------------------------------------------------------------------------------
        public bool MayLeave => OnOpen && town && !walks && !moving && stage == Stage.Racing && me.Sim.speed < 2.6f && me.transform.up.y > .5f && me.Sim.Water < .9f;
        public bool MayEnter => walks && !IsGuest && !moving && !Busy && (me.transform.position - Here).sqrMagnitude < 4.2f * 4.2f;
        /// <summary>Out of the car at its left door; where a wall is, at the right one, else behind it.</summary>
        public void GetOut()
        {
            if (!MayLeave) return; var t = me.transform; var s = me.Sim.spec; Vector3 best = default; bool found = false; foreach (var off in new[] { new Vector3(-s.halfWidth - .6f, 0, 0), new Vector3(s.halfWidth + .6f, 0, 0), new Vector3(0, 0, -s.halfLength - .7f), new Vector3(0, 0, s.halfLength + .7f) }) { var p = t.TransformPoint(off); float y = map.Height(p.x, p.z, t.position.y + 1); if (Mathf.Abs(y - t.position.y) > 1.3f || map.Around(p.x, p.z, .4f, beside) > 0 && Wall(p)) continue; best = p; best.y = y; found = true; break; }
            if (!found) { hud.Toast("NO ROOM TO GET OUT", Ui.Accent, false); return; } input.Free(); walks = true; poses = sprint = false; walker.Put(Num(best), Turned); bodyWay = Turned; eyeYaw = Turned * Mathf.Rad2Deg; eyePitch = 12; eyeFar = 4.2f; eyeRest = 0; eyeHigh = best.y; fade = Mathf.Max(fade, .55f);
            if (!body) body = Human.Make(town.clothes, land.transform.parent, "You", save.life.who); body.Dress(save.life.who); body.gameObject.SetActive(true); body.mime.Play(Act.Idle, 0); if (CarParts.Has(Cars.Of(me.model).id) && !me.show.Doors) { me.show.Doors = true; doorsShut = .9f; } me.show.EngineOff = true; sounds.Play("door_0", .7f); rig.enabled = false; ViewSet(); hud.Walk(true); goalSeen = -1; openOnline?.Stepped(); save.Keep();
        }
        bool Wall(Vector3 p) { int n = map.Around(p.x, p.z, .4f, beside); for (int i = 0; i < n; i++) if (p.y + .4f < beside[i].high && beside[i].Away(p.x, p.z, p.x, p.z, out float d, out _, out _) && d < .36f) return true; return false; }
        public void GetIn(bool say = true)
        {
            if (!walks) return; walks = false; input.Free(); if (body) body.gameObject.SetActive(false); rig.enabled = true; rig.Fresh(); ViewSet(); hud.Walk(false); if (CarParts.Has(Cars.Of(me.model).id) && say) { me.show.Doors = true; doorsShut = .7f; } me.show.EngineOff = false; if (say) { sounds.Play("door_0", .8f, .92f); fade = Mathf.Max(fade, .55f); } goalSeen = -1; openOnline?.Stepped();
        }
        /// <summary>Another person: face, clothes, everything.</summary>
        public void Become(int who) { if (town == null || who < 0 || who >= folk.people.Count) return; save.life.who = who; if (body) body.Dress(who); save.Keep(); openOnline?.Stepped(); }
        /// <summary>Something that he shows with his body until he walks on.</summary>
        public void Show(Act a) { if (!walks) return; poses = pose != a || !poses; pose = a; }
        public void Jump() => jump = true; public void Press() => pressed = true;
        public void Guide(Vector3? to, string name) { guide = to; guideName = name; goalSeen = -1; }

        // --- Every picture ------------------------------------------------------------------------------------------------
        void Living(float dt)
        {
            if (life == null || !town) return; HowMuch(); if (doorsShut > 0 && (doorsShut -= dt) <= 0) me.show.Doors = false; Keys(); if (walks) Walking(dt); input.turned = walks ? input.turned : Vector2.zero; var t = me.transform; float v = me.Sim.speed, slow = dt > 0 ? (wasSpeed - v) / dt : 0; wasSpeed = v;
            bool open = busyHands || photo; var s = me.Sim.spec; life.Step(new Life.Now { place = Num(Here), car = Num(t.position), carAhead = N.Vector3.Normalize(new N.Vector3(Mathf.Sin(Turned), 0, Mathf.Cos(Turned))), speed = walks ? walker.Pace : v, slow = slow, knock = Mathf.Max(knocked, me.hit), half = s.halfLength, wide = s.halfWidth, walks = walks, press = pressed && !open }, dt); pressed = false; knocked = 0;
            PartsStep(dt); Lead(dt); Welcome(dt, open);
        }
        // The first time: three things that one would not find by oneself, one after the other.
        float tipIn = 7; int tip; static readonly string[,] Tips = { { "THIS IS YOUR TOWN", "Stop and tap GET OUT to walk" }, { "WORK FOR COINS", "Tap LIFE: jobs, houses, who you are" }, { "START WITH THE TEST", "The driving test opens taxi and road service" } };
        void Welcome(float dt, bool open) { if (life.save.met || open || moving || life.job != Job.None || (tipIn -= dt) > 0) return; hud.Say(Tips[tip, 0], Tips[tip, 1], 3.4f); tipIn = 6; if (++tip < 3) return; tip = 0; life.save.met = true; save.Keep(); }
        void Keys()
        {
            var k = Keyboard.current; var p = Gamepad.current; if (k != null && !busyHands) { if (k.gKey.wasPressedThisFrame) { if (walks) { if (MayEnter) GetIn(); } else GetOut(); } if (k.hKey.wasPressedThisFrame) Press(); if (walks && k.spaceKey.wasPressedThisFrame) Jump(); }
            if (p != null && !busyHands) { if (p.dpad.up.wasPressedThisFrame) { if (walks) { if (MayEnter) GetIn(); } else GetOut(); } if (p.dpad.down.wasPressedThisFrame) Press(); if (walks && p.buttonSouth.wasPressedThisFrame) Jump(); }
        }
        // The line leads to the goal of the job, else to where he has asked for on the map.
        void Lead(float dt)
        {
            bool has = life.hasGoal || guide != null; int seen = life.hasGoal ? life.goals : guide != null ? -2 - guide.Value.GetHashCode() % 100000 : -1; if (!has) { if (route.Has) route.Clear(); Beacon(false, default); return; } var goal = life.hasGoal ? F1Car.V(life.goal) : guide.Value; routeIn -= dt; var here = Num(Here);
            if (seen != goalSeen) { goalSeen = seen; route.Find(here, Num(goal)); routeIn = 2; } else if (routeIn <= 0) { routeIn = .25f; if (!route.Follow(here)) { route.Find(here, Num(goal)); routeIn = 2.5f; } }
            if (!life.hasGoal && (goal - Here).sqrMagnitude < 14 * 14) { hud.Toast("YOU ARE THERE", Ui.Green, false); guide = null; } Beacon(true, goal);
        }
        /// <summary>The goal, in metres from here as the crow flies.</summary>
        public Vector3? Goal => life != null && life.hasGoal ? F1Car.V(life.goal) : guide;

        // A soft column of light where he has to go.
        Transform Beam()
        {
            const int S = 20; var v = new Vector3[(S + 1) * 2]; var u = new Vector2[v.Length]; var c = new Color[v.Length]; var t = new int[S * 6]; for (int i = 0; i <= S; i++) { float a = i * Mathf.PI * 2 / S; v[i * 2] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v[i * 2 + 1] = v[i * 2] + Vector3.up; u[i * 2] = new Vector2(.5f, .55f); u[i * 2 + 1] = new Vector2(.5f, 1); c[i * 2] = c[i * 2 + 1] = new Color(.42f, .28f, .035f, 1); if (i == S) break; int q = i * 6, w = i * 2; t[q] = w; t[q + 1] = w + 1; t[q + 2] = w + 3; t[q + 3] = w; t[q + 4] = w + 3; t[q + 5] = w + 2; } var m = new Mesh { name = "Goal", vertices = v, uv = u, colors = c, triangles = t, hideFlags = HideFlags.DontSave }; m.RecalculateBounds(); var r = CarLook.Part(land.transform.parent, "Goal", m, assets.glow, UnityEngine.Rendering.ShadowCastingMode.Off); r.gameObject.SetActive(false); return r;
        }
        void Beacon(bool on, Vector3 at) { bool near = on && (at - Here).sqrMagnitude < 260 * 260; if (beam.gameObject.activeSelf != near) beam.gameObject.SetActive(near); if (!near) return; float w = Mathf.Min(life.hasGoal ? life.reach : 6, 7), pulse = 1 + .05f * Mathf.Sin(Time.time * 4); beam.position = at - Vector3.up * .15f; beam.localScale = new Vector3(w * .8f * pulse, life.hasGoal && life.onFoot ? 2 : 3.6f, w * .8f * pulse); }

        // --- On his feet -----------------------------------------------------------------------------------------------------
        void Walking(float dt)
        {
            if (IsGuest) { Carried(dt); return; }
            var k = Keyboard.current; var p = Gamepad.current; var s = input.stick; if (k != null && !busyHands) { s.x += (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0); s.y += (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0); if (k.leftShiftKey.wasPressedThisFrame) sprint = !sprint; } if (p != null && !busyHands) { var q = p.leftStick.ReadValue(); if (q.magnitude > .15f) s += q; var r = p.rightStick.ReadValue(); if (r.magnitude > .15f) input.turned += r * dt * .9f; if (p.leftStickButton.wasPressedThisFrame) sprint = !sprint; }
            if (busyHands || moving || Busy) s = Vector2.zero; s = Vector2.ClampMagnitude(s, 1); float much = s.magnitude; if (much < .1f) { s = Vector2.zero; sprint = false; } else poses = false;
            // The thumb on the right half turns the eye; without it the eye slowly comes round behind him.
            var turn = input.turned; input.turned = Vector2.zero; if (turn.sqrMagnitude > 0) { eyeRest = 1.6f; eyeYaw += turn.x * 210; eyePitch = Mathf.Clamp(eyePitch - turn.y * 130, -28, 62); } else if ((eyeRest -= dt) < 0 && much > .3f) { float d = Mathf.DeltaAngle(eyeYaw, walker.way * Mathf.Rad2Deg); if (Mathf.Abs(d) < 140) eyeYaw += d * (1 - Mathf.Exp(-1.1f * dt)); eyePitch = Mathf.Lerp(eyePitch, 12, 1 - Mathf.Exp(-.8f * dt)); }
            float a = eyeYaw * Mathf.Deg2Rad; var way = new Vector2(s.y * Mathf.Sin(a) + s.x * Mathf.Cos(a), s.y * Mathf.Cos(a) - s.x * Mathf.Sin(a)); if (much > 0) way *= Mathf.Clamp01(much / .9f) / Mathf.Max(way.magnitude, .01f); int run = sprint ? 2 : much > .72f ? 1 : 0; if (run > 0 && way.sqrMagnitude > 0) way.Normalize(); else if (much > 0) way.Normalize(); int n = 0; if (me) { var t = me.transform; var c = me.Sim.spec; blocks[n++] = Block_(t, c.halfWidth, c.halfLength, me.Look.Roof.y, me.Velocity); } if (OpenRoom) foreach (var o in openOnline.Near) if (o.car != null && n < 8 && (o.car.car.transform.position - Here).sqrMagnitude < 100) { var c = o.car.car; blocks[n++] = Block_(c.transform, c.Sim.spec.halfWidth, c.Sim.spec.halfLength, c.Look.Roof.y, c.Velocity); } n = town.Blocks(Here, blocks, n);
            walker.Go(way.x, way.y, run, jump, new System.ReadOnlySpan<Block>(blocks, 0, n), dt); if (jump && walker.speed.Y > 3) sounds.Play("click_0", .25f, .7f); jump = false; if (walker.landed > 3) sounds.Play("thump_0", Mathf.Clamp01(walker.landed * .07f), 1.3f); float pace = walker.Pace; if (Busy) { var to = F1Car.V(life.goal) - Here; if (life.broken != null) to = F1Car.V(life.broken.place) - Here; if (to.x * to.x + to.z * to.z > .05f) walker.way = Mathf.LerpAngle(walker.way * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-9 * dt)) * Mathf.Deg2Rad; }
            // His body: what the work asks for, else what he shows, else what his feet do.
            var act = Busy ? life.does : poses && pace < .3f ? pose : walker.Doing(pace); body.mime.Play(act, act == Act.Jump ? .1f : .2f); bodyWay += Mathf.DeltaAngle(bodyWay * Mathf.Rad2Deg, walker.way * Mathf.Rad2Deg) * Mathf.Deg2Rad * (1 - Mathf.Exp(-16 * dt)); body.transform.SetPositionAndRotation(Here, Quaternion.Euler(0, bodyWay * Mathf.Rad2Deg, 0)); body.Step(dt, pace, 3); doing = act; Steps(pace, dt);
        }
        /// <summary>What he does with his body now, for the others.</summary>
        public Act doing { get; private set; } float stepped;
        static Block Block_(Transform t, float wide, float half, float high, Vector3 v) { var f = t.forward; return new Block { x = t.position.x, y = t.position.y, z = t.position.z, way = Mathf.Atan2(f.x, f.z), wide = wide, half = half, high = high, speedX = v.x, speedZ = v.z }; }
        void Steps(float pace, float dt) { if (pace < .6f || !walker.ground || walker.swims) { stepped = .3f; return; } stepped += pace * dt / (pace < 2.3f ? .74f : pace < 5.4f ? 1.25f : 1.7f); if (stepped < 1) return; stepped %= 1; var on = map.On(walker.place.X, walker.place.Z, walker.place.Y + .5f); sounds.Play("step_0", on == Surface.Road ? .32f : .2f, (on == Surface.Road ? 1.1f : .8f) * Random.Range(.92f, 1.08f)); }

        /// <summary>The eye behind him: over his right shoulder, never in a wall and never under the ground.</summary>
        void FootEye(float dt)
        {
            if (!walks || moving) return; if (IsGuest) { CarriedEye(dt); return; } var p = Here; bool near = Mathf.Abs(p.y - eyeHigh) > 3; eyeHigh = near ? p.y : Mathf.Lerp(eyeHigh, p.y, 1 - Mathf.Exp(-12 * dt)); p.y = eyeHigh; var q = Quaternion.Euler(eyePitch, eyeYaw, 0); var head = p + Vector3.up * (walker.swims ? 1.9f : 1.55f) + q * Vector3.right * .34f; float want = 3.1f + Mathf.Clamp01(eyePitch / 40) * 1.6f + (sprint ? .5f : 0); var back = q * Vector3.back; float far = want; for (float d = .4f; d <= want; d += .3f) { var e = head + back * d; if (e.y < map.Height(e.x, e.z, e.y + .6f) + .22f || InWall(e)) { far = Mathf.Max(.5f, d - .35f); break; } }
            eyeFar = far < eyeFar ? Mathf.Lerp(eyeFar, far, 1 - Mathf.Exp(-22 * dt)) : Mathf.Lerp(eyeFar, far, 1 - Mathf.Exp(-3.5f * dt)); var at = head + back * eyeFar; at.y = Mathf.Max(at.y, map.Height(at.x, at.z, at.y + .6f) + .2f); cam.nearClipPlane = .1f; cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, sprint && walker.Pace > 5 ? 64 : 58, 1 - Mathf.Exp(-5 * dt)); cam.transform.SetPositionAndRotation(at, q);
        }
        readonly OpenMap.Solid[] walls = new OpenMap.Solid[12]; bool InWall(Vector3 e) { int n = map.Around(e.x, e.z, .3f, walls); for (int i = 0; i < n; i++) if (walls[i].box && e.y < walls[i].high && e.y > walls[i].low && walls[i].Away(e.x, e.z, e.x, e.z, out float d, out _, out _) && d < .22f) return true; return false; }

        // --- Every step of the physics -------------------------------------------------------------------------------------------
        void StreetStep()
        {
            if (life == null || !town || stage != Stage.Racing) return; PartsPhysics(Time.fixedDeltaTime); if (me.hit > knocked) knocked = me.hit; var st = town.streets; st.Begin(); var v = me.Velocity; var p = me.Body.position; var c = me.Sim.spec; st.Add(new Streets.Thing { x = p.x, z = p.z, speedX = v.x, speedZ = v.z, half = c.halfLength, wide = c.halfWidth, way = Turned }); if (walks && !IsGuest) st.Add(new Streets.Thing { x = walker.place.X, z = walker.place.Z, speedX = walker.speed.X, speedZ = walker.speed.Z, half = .4f, wide = .4f, person = true }); if (OpenRoom) foreach (var o in openOnline.Near) if (o.car != null) { var q = o.car.car; var w = q.Velocity; var at = q.transform.position; st.Add(new Streets.Thing { x = at.x, z = at.z, speedX = w.x, speedZ = w.z, half = q.Sim.spec.halfLength, wide = q.Sim.spec.halfWidth }); }
            var eye = cam.transform; town.Tick(Here, eye.forward, p); if (st.hoot != null && Time.time > hootAt) { hootAt = Time.time + 3; float d = (F1Car.V(st.hoot.place) - Here).magnitude; sounds.Play("horn_car_0", .5f * Mathf.Clamp01(1 - d / 60), .95f); }
        }
        float hootAt;
    }
}
