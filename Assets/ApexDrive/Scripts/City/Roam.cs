using System.Collections;
using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>FREE DRIVE: the city, its traffic, the way there and back. A part of the game.</summary>
    public sealed partial class Game
    {
        public CityView cityView; public City city { get; private set; } public Traffic traffic { get; private set; } public People people { get; private set; } public Debris debris { get; private set; } public Rush rush { get; private set; } public bool roaming { get; private set; } public Wander wander; public float top { get; private set; } public float metres { get; private set; } public int drift { get; private set; } bool cityReady; float driftTime, driftSum, driftRest, closeTime, unhurt; int closeRow; Vector3 lastAt;
        public static readonly string[] Traffics = { "NONE", "LITTLE", "NORMAL", "MUCH" }; static readonly float[] TrafficShare = { 0, .45f, 1, 1.5f }; static readonly int[] Many = { 10, 16, 22, 28 }, Walkers = { 12, 20, 30, 44 };
        static N.Vector3 V(Vector3 v) => new N.Vector3(v.x, v.y, v.z);

        void Town(bool on)
        {
            if (on && city == null) { city = new City(assets.city.bytes); if (!Application.isEditor) Resources.UnloadAsset(assets.city); var sizes = new N.Vector3[assets.traffic.Length]; for (int i = 0; i < sizes.Length; i++) { var b = assets.traffic[i].bounds; sizes[i] = new N.Vector3(Mathf.Min(.86f, b.extents.x - .1f), b.max.z - .1f, b.min.z + .1f); } traffic = new Traffic(city, sizes, 42) { onHit = Bang, onHorn = Horn, onPolice = Cops, Patroller = 2 }; cityView.assets = assets; cityView.debris = debris = new Debris(city) { onBreak = Broken }; rush = new Rush(city); cityView.Begin(city); cityView.traffic = traffic; cityView.people = people = new People(city, 44); Beacons(); }
            roaming = on; cam.useOcclusionCulling = on && cityView && cityView.hides; if (cityView) cityView.gameObject.SetActive(on); view.Show(on ? city : null); light_.town = on;
        }
        void Bang(N.Vector3 at, float power) { var p = F1Car.V(at); float d = (p - me.transform.position).magnitude; if (d < 4) { if (power > me.hit) { me.hit = power; me.hitAt = p; me.hitSide = Vector3.Dot(p - me.transform.position, me.transform.right) > 0 ? 1 : -1; } } else if (d < 60) sounds.Play("wall_0", Mathf.Clamp01(power / 12) * (1 - d / 60), .8f); }
        void Horn(N.Vector3 at, float power) { var o = F1Car.V(at) - cam.transform.position; float d = o.magnitude; if (d < 60) sounds.Play("horn_0", .55f * (1 - d / 70), .92f + Random.value * .2f, Mathf.Clamp(Vector3.Dot(o, cam.transform.right) / 20, -.8f, .8f)); }

        /// <summary>Puts the player into the city.</summary>
        void SetFree()
        {
            Pause(false); mode = Mode.Free; laps = 0; ClearRivals(); Town(true); MakeMine(); order.Clear(); order.Add(me); stage = Stage.Lights; lights = light_.startLights = 0; light_.yellow = false; hasBest = false; delta = 0; lost = wrong = 0; drs = false; wander = null; metres = top = 0; drift = 0; driftSum = driftTime = driftRest = closeTime = 0; closeRow = 0; unhurt = 9; Sky(save.weather);
            traffic.Clear(); debris.Clear(); rush.Stop(); rush.level = 0; jumpAir = 0; smashRow = 0; Count(); Down(Home.x, Home.y, -.82f, 0); traffic.Fill(V(me.transform.position), V(me.transform.forward)); traffic.Free(V(me.transform.position), 14); people.Clear(); people.Fill(V(me.transform.position));
            rig.show = false; rig.view = save.view == 1 ? View.Far : View.Chase; rig.turning = false; rig.Fresh(); ViewSet(); effects.Clear(); effects.line = false; effects.racing = true; sounds.racing = true; input.Free(); input.Level(); brakeHint = 0; ghost.Stop(); menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); hud.Fresh(); quality.measure = true; AudioDuck(1); driven = 0;
        }
        void Count() { people.wanted = Walkers[Mathf.Clamp(quality.Now, 0, 3)]; traffic.wanted = Mathf.Min(traffic.cars.Length, Mathf.RoundToInt(Many[Mathf.Clamp(quality.Now, 0, 3)] * TrafficShare[Mathf.Clamp(save.traffic, 0, 3)])); }
        // Market Street, towards the towers.
        static readonly Vector2 Home = new Vector2(122, -384);
        /// <summary>Sets the car down in the nearest lane.</summary>
        public void Down(float x, float z, float heading, float speed) { city.Lane(x, z, heading, out var at, out float turn); me.go = true; debris.Free(at, 7); me.Put(at.X, at.Z, turn, speed); me.StartRace(); lastAt = me.transform.position; cityView.All(lastAt); }

        // The first time every piece is drawn once behind the black cover: no jolt later, when it comes into sight.
        IEnumerator WarmTown()
        {
            if (cityReady) yield break; cityReady = true; var word = Ui.Label(coverCanvas.transform, "FREE <color=#ffd21e>DRIVE</color>", 90, Ui.Text, new Vector2(.5f, .5f), 0, 20, 700, 120, TextAnchor.MiddleCenter, Ui.Face.Title); var line = Ui.Box(coverCanvas.transform, "Line", new Vector2(.5f, .5f), new Vector2(.5f, .5f), 0, -58, 320, 5); Ui.Panel(line, Ui.Line, 2); var full = Ui.Box(line, "Full", new Vector2(0, .5f), new Vector2(0, .5f), 0, 0, 2, 5); Ui.Panel(full, Ui.Accent, 2); rig.enabled = false; float loud = AudioListener.volume; AudioListener.volume = 0; yield return null; yield return null;
            const int Stops = 24; for (int i = 0; i < Stops; i++) { var j = city.Junctions[i * 37 % city.Junctions.Length].at; var at = new Vector3(j.X, 5 + i % 3 * 4, j.Y); cam.fieldOfView = 70; cam.transform.SetPositionAndRotation(at, Quaternion.Euler(4, i * 100, 0)); cityView.All(at); full.sizeDelta = new Vector2(320f * (i + 1) / Stops, 5); yield return null; }
            Destroy(word.gameObject); Destroy(line.gameObject); rig.enabled = true; rig.Fresh(); AudioListener.volume = loud; cityView.All(me.transform.position);
        }

        void Leave() { if (!roaming) return; traffic.Peace(); Town(false); MakeMine(); Sky(save.weather); }

        Traffic.You You() { var b = me.Body; var s = me.Sim.spec; var f = b.rotation * Vector3.forward; return new Traffic.You { at = V(b.position), velocity = V(me.Velocity), heading = Mathf.Atan2(f.x, f.z), spin = b.angularVelocity.y, mass = s.mass, inertia = s.inertiaYaw, half = me.street ? s.halfWidth : .95f, nose = s.noseZ, tail = s.tailZ }; }

        // Each step of the physics: the traffic moves and meets the player's car.
        void RoamStep()
        {
            var b = me.Body; var v = me.Velocity; var w = b.angularVelocity; var p = b.position; var you = You();
            traffic.Step(ref you, V(cam.transform.position), V(cam.transform.forward), Time.fixedDeltaTime); debris.Step(ref you, Time.fixedDeltaTime); people.Step(you, V(cam.transform.position), V(cam.transform.forward), Time.fixedDeltaTime); if (you.change != N.Vector3.Zero || you.spinChange != 0) { me.Velocity = v + F1Car.V(you.change); b.angularVelocity = w + Vector3.up * you.spinChange; } if (you.push != N.Vector3.Zero) b.position = p + F1Car.V(you.push);
        }

        void Roam(float dt)
        {
            var m = me.Sim; var at = me.transform.position; float step = (at - lastAt).magnitude; if (step < 20) metres += step; lastAt = at; top = Mathf.Max(top, me.KmH);
            // On its side, in the water, or pushing against something for long: back to the street.
            bool over = me.transform.up.y < .35f, still = me.controls.throttle > .3f && me.KmH < 3; lost = over || still ? lost + dt : Mathf.Max(0, lost - dt * 2); if (over && lost > 1.6f || lost > 5 || at.y < -3) { if (at.y < -3) rush.Stop(); PutBack(); } Fun(dt); Cops(dt);
            // Points for a slide, as long as it lasts.
            float angle = Mathf.Abs(m.slide); if (m.forward > 8 && angle > .22f && me.hit < 2) { driftTime += dt; driftSum += dt * m.speed * Mathf.Min(angle, .8f) * 14; driftRest = .7f; if (driftTime > .6f) hud.Say("DRIFT " + Mathf.RoundToInt(driftSum), null, .4f, true, Ui.Accent); }
            else if (driftRest > 0) { driftRest -= dt; if (me.hit > 2) { driftRest = driftSum = driftTime = 0; } else if (driftRest <= 0) { if (driftTime > .6f) { int won = Mathf.RoundToInt(driftSum); drift += won; int coins = won / 10; save.credits += coins; if (coins > 0) hud.Say("DRIFT " + won, "+" + coins + " credits", 1.4f, false, Ui.Accent); } driftSum = driftTime = 0; } }
            // Points for passing a car closely and fast. Several in a row count more.
            unhurt = me.hit > .8f ? 0 : unhurt + dt; closeTime -= dt; if (closeTime < 0 || unhurt == 0) closeRow = 0; int close = traffic.Close(You(), out float gap);
            if (close > 0 && unhurt > .6f) { closeRow = Mathf.Min(closeRow + close, 9); closeTime = 5; int won = Mathf.RoundToInt((60 + 90 * (1.15f - gap)) / 10) * 10 * closeRow; drift += won; save.credits += won / 10; hud.Say("NEAR MISS " + won, closeRow > 1 ? closeRow + " IN A ROW" : null, 1.1f, true, Ui.Accent); sounds.Play("near_0", .6f, 1.0f); }
            if (me.street && Look2) Look2.lamps = light_.Dark; WorldLight.Beam(me.street ? Look2.Lamp : me.transform.position, me.transform.forward + Vector3.down * .05f, me.street && light_.Dark ? light_.Now == 1 ? 7 : 2.5f : 0); cityView.night = light_.Dark;
        }
        RoadLook Look2 => me.Look as RoadLook;
        void BackToStreet() { lost = 0; var p = me.transform.position; var f = me.transform.forward; fade = 1; fadeTo = 0; city.Lane(p.x, p.z, Mathf.Atan2(f.x, f.z), out var at, out float turn); traffic.Free(at, 11); me.Put(at.X, at.Z, turn, 0); lastAt = me.transform.position; rig.Fresh(); }
    }
}
