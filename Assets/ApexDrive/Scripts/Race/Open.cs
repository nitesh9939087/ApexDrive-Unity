using System.Collections;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The open world: drive where you like. Everything can be done from inside it: another car on the same spot, another place, another circuit or mode, doors and lamps, the sky.
    /// The land comes from Core/OpenMap and World/OpenWorld, what there is to do from Roam, the others from OpenOnline. Here they come together with the car of the person.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>The open world is on the screen, and not a circuit or the endless road.</summary>
        public bool OnOpen { get; private set; }
        public OpenWorld land { get; private set; } public OpenMap map => land ? land.map : null; public readonly Roam roam = new Roam(); public Prints prints { get; private set; } bool triedOpen, moving; float keepIn, drowned, flippedFor, hintIn, flash; RectTransform bar;
        /// <summary>The picture without any button on it, and whether one of the drawers or the map is open: then the car rolls to a stop by itself.</summary>
        public bool photo; public bool busyHands; public bool Moving => moving;
        /// <summary>For tests: begin here (x, z, degrees), not where it was left.</summary>
        public static Vector3? openFrom;

        // --- Start ------------------------------------------------------------------------------------------------
        IEnumerator StartOpen()
        {
            Pause(false); Solid(); stage = Stage.Lights; Brought(); photo = busyHands = moving = false; black.raycastTarget = true; var mid = new Vector2(.5f, .5f); bringing = Ui.Label(coverCanvas.transform, "OPEN WORLD", 64, Ui.Text, mid, 0, 20, 900, 90, TextAnchor.MiddleCenter, Ui.Face.Title).rectTransform; var line = Ui.Box(bringing, "Line", mid, mid, 0, -70, 320, 5); Ui.Panel(line, Ui.Line, 2); bar = Ui.Box(line, "Full", new Vector2(0, .5f), new Vector2(0, .5f), 0, 0, 2, 5); Ui.Panel(bar, Ui.Accent, 2); yield return null;
            LeaveRoad(); ReadFolk(); if (!land) land = OpenWorld.Make(assets, views[0].transform.parent, views[0].sky, views[0].farLand); while (!land.Read() || !FolkRead()) yield return null; if (!prints && quality.Now > 0) prints = Prints.Make(assets.print, quality.Now > 1 ? 2048 : 1024);
            ClearRivals(); ghost.Stop(); view.gameObject.SetActive(false); OnOpen = true; circuit = land.ground; light_.Show(Borrowed, land.Own); quality.open = land; quality.Reach(); mode = Mode.Open; laps = 0; workCar = -1; float way; var at = openFrom != null ? Spelled(openFrom.Value, out way) : Left(out way); land.Begin(at); int most = 0; while (!land.Fill()) { int left = land.Left; most = Mathf.Max(most, left); bar.sizeDelta = new Vector2(Mathf.Max(2, 320f * (1 - left / Mathf.Max(1f, most))), 5); yield return null; }
            told = save.hand; fit = 1; lights = light_.startLights = 0; light_.yellow = false; hasBest = false; delta = 0; drs = false; lost = wrong = drowned = flippedFor = 0; hintIn = 6; MakeMine(); order.Clear(); order.Add(me); me.place = 1; me.go = true; at = Spot(at, ref way); me.PlaceOpen(at, way); me.StartRace(); SkyOver(Mathf.Clamp(save.openSky, 0, 4)); roam.Fresh(); Arrive();
            input.drift = false; rig.show = false; rig.view = (View)Mathf.Clamp(save.view, 0, 4); rig.turning = false; rig.sway = 0; rig.Fresh(); effects.Clear(); effects.line = false; effects.racing = true; effects.prints = prints; prints?.Clear(); sounds.racing = true; input.Free(); input.Level(); brakeHint = 0; menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); hud.Fresh(); rewards.Fresh(); EndOpening(); ViewSet();
            if (!triedOpen)
            {
                triedOpen = true; rig.enabled = false; for (int i = 0; i < 8; i++) { var z = map.zones[i % map.zones.Count]; float y = map.Height(z.x, z.z); cam.fieldOfView = 60; cam.transform.SetPositionAndRotation(new Vector3(z.x, y + 2.3f, z.z), Quaternion.Euler(3, z.way * Mathf.Rad2Deg, 0)); land.Try(i < 2, cam.transform); Warmed(true); yield return null; } land.Try(false, null); Warmed(false); rig.enabled = true; rig.Fresh();
            }
            me.PlaceOpen(at, way); rig.Fresh(); yield return null; Brought(); quality.measure = true; quality.Fresh(); AudioDuck(1); driven = 0; stage = Stage.Racing; fadeTo = 0; save.openVisits++; keepIn = 5; openOnline?.Entered();
            hud.Say(OpenRoom ? "OPEN WORLD ONLINE" : "OPEN WORLD", save.openVisits < 3 ? "Tap the small map: places, modes, records" : roam.Where, save.openVisits < 3 ? 2.4f : 1.5f);
        }

        // Where the person left it; the first time on the plaza.
        Vector3 Left(out float way)
        {
            var p = save.openAt; if (p != null && p.Length == 4 && save.openVisits > 0 && Mathf.Abs(p[0]) < OpenMap.Half - 20 && Mathf.Abs(p[2]) < OpenMap.Half - 20) { way = p[3]; return new Vector3(p[0], p[1], p[2]); } var z = map.zones[0]; way = z.way; return new Vector3(z.x, map.Height(z.x, z.z), z.z);
        }
        Vector3 Spelled(Vector3 v, out float way) { way = v.z * Mathf.Deg2Rad; return new Vector3(v.x, map.Height(v.x, v.y), v.y); }
        void KeepPlace() { if (!OnOpen || !me || stage != Stage.Racing) return; var p = me.transform.position; if (save.openAt == null || save.openAt.Length != 4) save.openAt = new float[4]; save.openAt[0] = p.x; save.openAt[1] = p.y; save.openAt[2] = p.z; save.openAt[3] = Turned; }
        /// <summary>Which way the car looks, radians from north.</summary>
        public float Turned { get { var f = me.transform.forward; if (f.x * f.x + f.z * f.z < .02f) f = -me.transform.up * Mathf.Sign(me.transform.forward.y); return Mathf.Atan2(f.x, f.z); } }

        // A place to stand near here, where nobody else stands.
        Vector3 Spot(Vector3 p, ref float way)
        {
            for (int i = 0; i < 9; i++) { float w = way; var q = F1Car.V(Berth.Safe(map, new System.Numerics.Vector3(p.x, p.y, p.z), ref w, me.Sim.spec)); float room = Mathf.Max(5, me.Sim.spec.halfLength + 2.6f); bool free = true; foreach (var c in F1Car.All) if (c != me && c.isActiveAndEnabled && (c.transform.position - q).sqrMagnitude < room * room) free = false; if (free || i == 8) { way = w; return q; } float a = i * 2.4f; p += new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (5 + i * 1.5f); } return p;
        }

        /// <summary>Leaves the open world for a circuit, the endless road or the menu.</summary>
        void LeaveOpen() { if (!OnOpen) return; KeepPlace(); save.Keep(); openOnline?.Left(); DepartLife(); OnOpen = false; photo = busyHands = moving = false; land.Close(); prints?.Close(); effects.prints = null; quality.open = null; input.horn = false; if (hudCanvas) hudCanvas.enabled = true; circuit = null; Track = -1; Sky(save.weather); }

        // --- While driving ------------------------------------------------------------------------------------------
        void Roaming(float dt)
        {
            var sim = me.Sim; land.Follow(cam.transform.position); roam.Step(this, dt); Living(dt); me.show.Horn = input.horn; if ((keepIn -= dt) <= 0) { keepIn = 5; KeepPlace(); }
            // Upside down, stuck in the mud or in deep water: a word says what helps, and who does nothing is helped after a while.
            if (walks) { flippedFor = drowned = 0; if (walker.place.Y < -30) Unstuck(); return; } bool over = me.transform.up.y < .3f && sim.speed < 3; flippedFor = over ? flippedFor + dt : 0; drowned = sim.Water > .95f + .35f * sim.spec.rough ? drowned + dt : 0; hintIn -= dt; if ((flippedFor > .8f || sim.Stuck) && hintIn <= 0) { hintIn = 7; hud.Toast("TAP RESET", Ui.Accent, false); } if (flippedFor > 6 || drowned > 1.6f || me.transform.position.y < -30) PutBack();
            flash = Mathf.MoveTowards(flash, 0, dt * 4); if (flash > 0) fade = Mathf.Max(fade, 0);
        }
        /// <summary>The camera of a speed trap flashes.</summary>
        public void Flash() => flash = 1; public float Flashes => flash;
        // What the person does with gas and brake while a drawer is open.
        Controls Hands(Controls c) { if (moving || walks) return new Controls { brake = 1 }; if (life != null && life.save.fuel <= 0 && workCar <= 0 && c.throttle > .42f) { c.throttle = .42f; c.boost = false; if (hintIn <= 0) { hintIn = 12; hud.Toast("NO FUEL: GO TO THE PUMPS", Ui.Accent, false); } } if (busyHands) { c.throttle = 0; c.steer = 0; c.boost = c.lever = c.back = false; c.brake = Mathf.Max(c.brake, .55f); } if (me.show.EngineOff && c.throttle > .3f) me.show.EngineOff = false; return PartsHands(c); }

        /// <summary>RESET: upright on the nearest even, dry ground beside where it stands.</summary>
        void Unstuck()
        {
            if (moving) return; if (walks) { float to = walker.way; var at = Spot(Here, ref to); fade = .8f; fadeTo = 0; walker.Put(Num(at), to); sounds.Play("reset_0", .6f); return; } lost = wrong = drowned = flippedFor = 0; hintIn = 4; fade = .8f; fadeTo = 0; float way = Turned; var p = me.transform.position; me.PlaceOpen(Spot(p, ref way), way); roam.Moved(); rig.Fresh(); input.BoostOff(); sounds.Play("reset_0", .6f); openOnline?.Jumped();
        }

        /// <summary>To another place of the world, behind a dark picture for as long as the land there takes.</summary>
        public void Travel(Vector3 to, float? way = null) { if (!OnOpen || moving || stage != Stage.Racing) return; Pause(false); var no = NoTravel; if (no != null) { hud.Toast(no, Ui.Red, false); return; } if (life != null && life.job != Job.None && life.step > 0) life.Stop(); StartCoroutine(Travelling(to, way)); }   // a customer wants to be driven, not carried through the air
        IEnumerator Travelling(Vector3 to, float? way)
        {
            moving = true; input.Free(); fadeTo = 1; if (walks) { while (fade < 1) yield return null; GetIn(false); } sounds.Play("travel_0", .6f); while (fade < 1) yield return null; float w = way ?? Turned; if (way == null && map.Along(to.x, to.z, to.y, out var h, out _, 12)) w = Mathf.Atan2(h.X, h.Z); var at = Spot(to, ref w); me.PlaceOpen(at, w); prints?.Clear(); effects.Clear(); roam.Moved(); rig.Fresh(); yield return null; float most = Time.unscaledTime + 6; do { land.Follow(at); yield return null; } while (!land.Fill(330) && Time.unscaledTime < most);
            me.PlaceOpen(at, w); rig.Fresh(); yield return null; yield return null; moving = false; openOnline?.Jumped(); KeepPlace(); save.Keep(); fadeTo = 0; hud.Say(Near(at), null, 1.3f);
        }
        string Near(Vector3 p) { roam.Look(map, p); return roam.Where; }

        /// <summary>Another car on the same spot, looking the same way and as fast as the old one; doors and lamps stay as they are.</summary>
        public void Swap(int car)
        {
            if (!OnOpen || moving || car == Car && pick < 0 || car < 0 || car >= Cars.All.Length || !save.Has(car)) return; QuitWork(); var p = me.transform.position; float way = Turned, v = Mathf.Clamp(me.Sim.forward, 0, 50); if (walks) { way = walker.way; p = Here + Quaternion.Euler(0, way * Mathf.Rad2Deg, 0) * new Vector3(2.6f, 0, 1); v = 0; } var show = me.show; bool drift = input.drift; pick = -1; save.car = car; save.Keep(); MakeMine(); me.show = show; if (!CarParts.Has(Cars.Of(car).id)) me.show.Doors = me.show.Bonnet = me.show.Tail = false; me.go = true; order.Clear(); order.Add(me); me.place = 1;
            // Two cars never are the same size: on the ground where the old one stood, and beside a wall a little away from it.
            var at = p; if (walks || map.Around(p.x, p.z, 1.4f, beside) > 0 || me.transform.up.y < .4f) at = Spot(p, ref way); me.PlaceOpen(at, way, v); me.StartRace(); rig.Fresh(); ViewSet(); effects.Swapped(at); sounds.Play("swap_0", .7f); hud.CarChanged(); openOnline?.Changed(); if (me.Sim != null) me.Sim.helpers = Mine;
        }
        readonly OpenMap.Solid[] beside = new OpenMap.Solid[8];

        /// <summary>The sky over the open world, 0 to 4: day, sunset, sunrise, night, rain.</summary>
        public void OpenSky(int i) { if (OpenRoom) return; save.openSky = (i + 5) % 5; save.Keep(); SkyOver(save.openSky); fade = Mathf.Max(fade, .55f); }

        /// <summary>From inside the map straight into another mode. track: the circuit, -1 for what has none.</summary>
        public void Go(Mode m, int track = -1) { if (track >= 0) save.track = track; save.Keep(); Pause(false); Begin(m); }

        /// <summary>Hides every button for a picture, or brings them back.</summary>
        public void Photo(bool on) { photo = on; hud.Photo(on); rig.photo = on; input.look = Vector2.zero; if (on) { me.show.Horn = false; input.Free(); } }
    }
}
