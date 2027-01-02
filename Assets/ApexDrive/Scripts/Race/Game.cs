using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ApexDrive
{
    public enum Mode { Race, TimeAttack, Endless, Open }
    public enum Stage { Menu, Lights, Racing, Over }

    /// <summary>Starts everything and leads through menu, start, race and result.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class Game : MonoBehaviour
    {
        public GameAssets assets; public WorldLight light_; [Tooltip("The worlds, in the order of Tracks.cs")] public WorldView[] views; public Camera cam; public WorldView view { get; private set; }
        public static Game I { get; private set; }
        public Save save { get; private set; } public Circuit circuit { get; private set; } public F1Car me { get; private set; } public Stage stage { get; private set; } public Mode mode { get; private set; } public bool paused { get; private set; } public int laps { get; private set; }
        public readonly List<F1Car> order = new List<F1Car>(); public readonly DriverInput input = new DriverInput(); public readonly Rewards rewards = new Rewards(); public readonly Goals goals = new Goals(); public readonly Season season = new Season(); public static bool quick;   // quick: no opening scene, for tests
        public CameraRig rig { get; private set; } public Sounds sounds { get; private set; } public Quality quality { get; private set; } public Effects effects { get; private set; } public Hud hud { get; private set; } public Menus menus { get; private set; }
        EngineVoice engine; RivalVoices voices; float lost, wrong, fade = 1, fadeTo = 0, driven, drsWait; Image black; bool drs, showNew; float told, fit = 1, lineAt; public float delta { get; private set; } public bool drsOpen => me && me.Sim.flapOpen; public bool drsReady => drs; public int lights { get; private set; } public string mapDrive; public Canvas hudCanvas, menuCanvas, coverCanvas;
        readonly WheelHelp help = new WheelHelp(); static readonly float[] HelpShare = { 0, .5f, 1 }; public float brakeHint { get; private set; } readonly float[] pace = new float[256], best = new float[256]; bool hasBest;

        public static readonly string[] Drivers = { "VARMA", "MOREAU", "OKADA", "BRANDT", "SILVA", "NOVAK", "LINDQVIST", "COSTA", "PETROV", "TANAKA", "KELLER", "ADEYEMI", "OZTURK", "MCKAY", "REYES" };
        public static readonly string[] Levels = { "ROOKIE", "RACER", "EXPERT", "CHAMPION" }; static readonly float[] Skill = { .84f, .91f, .97f, 1.03f }, RivalGrip = { 1.3f, 1.35f, 1.4f, 1.5f };   // for EASY, REAL and PRO; against the heavy car of ARCADE see Field.cs

        void Awake()
        {
            I = this; Time.timeScale = 1; Screen.sleepTimeout = SleepTimeout.NeverSleep; Time.fixedDeltaTime = .01f; Time.maximumDeltaTime = .06f; F1Car.All.Clear(); F1Car.Sims.Clear(); F1Car.LapDone = LapDone; Physics.reuseCollisionCallbacks = true; Physics.gravity = new Vector3(0, -9.81f, 0);
            save = Save.Load(); Ui.assets = assets; var o = new GameObject("Everything else").transform; rig = cam.gameObject.AddComponent<CameraRig>(); rig.cam = cam; quality = o.gameObject.AddComponent<Quality>(); effects = new GameObject("Effects").AddComponent<Effects>(); effects.assets = assets; effects.cam = cam; effects.Begin(); quality.effects = effects; Show(save.track);
            ghost = new GameObject("Ghost").AddComponent<Ghost>(); ghost.assets = assets; sounds = new GameObject("Sounds").AddComponent<Sounds>(); sounds.assets = assets; sounds.save = save; sounds.Begin(cam.GetComponent<AudioListener>()); voices = new GameObject("Rival voices").AddComponent<RivalVoices>(); voices.save = save; voices.Begin(assets);
            var events = new GameObject("Events", typeof(EventSystem), typeof(InputSystemUIInputModule)); events.GetComponent<EventSystem>().sendNavigationEvents = false; hudCanvas = Screen_("Hud", 1); menuCanvas = Screen_("Menus", 5); coverCanvas = Screen_("Cover", 9); black = coverCanvas.gameObject.AddComponent<Image>(); black.color = Color.black; black.raycastTarget = false;
            season.Load(save);
            online = Online.Make(this); openOnline = OpenOnline.Make(this); MakeMine(); hud = hudCanvas.gameObject.AddComponent<Hud>(); hud.Build(this); menus = menuCanvas.gameObject.AddComponent<Menus>(); menus.Build(this); quality.Set(save.quality, save.frames); Sky(save.weather); StartCoroutine(Warm());
        }

        Canvas Screen_(string name, int layer)
        {
            var o = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); o.layer = 5; var c = o.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = layer; c.pixelPerfect = false; c.additionalShaderChannels = AdditionalCanvasShaderChannels.None; var s = o.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1280, 720); s.matchWidthOrHeight = 1; return c;
        }

        /// <summary>Which car the person drives, see Cars.cs. pick: the one that is looked at in the show room or tried out, -1: the own one.</summary>
        public int Car => pick >= 0 ? pick : Driven; public int pick = -1;
        /// <summary>The car under him, without a look at others: that of his work, as long as he works with one (Race/Work.cs), else his own.</summary>
        public int Driven => OnOpen && workCar > 0 ? workCar : save.car;
        public ref float Best => ref save.Best(Track, Car, save.weather);

        // --- Circuits -------------------------------------------------------------------------------------------
        /// <summary>The circuit that is on the screen, its number in Tracks.cs. The one that the person has chosen is save.track.</summary>
        public int Track { get; private set; } = -1;
        Circuit[] circuits; bool[] driven_; RectTransform bringing;

        /// <summary>The numbers of a circuit, also of one that is not on the screen.</summary>
        public Circuit Way(int track) { if (circuits == null) { circuits = new Circuit[assets.tracks.Length]; driven_ = new bool[circuits.Length]; } return circuits[track] ??= new Circuit(assets.tracks[track].circuit.bytes); }

        /// <summary>Puts another circuit there: its world, its numbers, its map. Cars of the old one are gone afterwards, the own one stands on the grid.</summary>
        public void Show(int track)
        {
            track = track >= 0 && track < assets.tracks.Length ? track : 0; if (track == Track) return; Track = track;
            circuit = Way(track); for (int i = 0; i < views.Length; i++) if (i != track) views[i].gameObject.SetActive(false); view = views[track]; view.gameObject.SetActive(true); quality.view = view; quality.Reach(); light_.Show(track);
            if (!me) return; ClearRivals(); ghost.Stop(); effects.Clear(); MakeMine(); order.Clear(); order.Add(me); me.go = false; me.Place(Tracks.Of(Track).stage, 2); me.StartRace(); rig.Fresh(); if (hud) hud.NewMap();
        }

        /// <summary>From the menu: brings the circuit that has just been chosen, behind a dark picture.</summary>
        public void Change() { if (stage != Stage.Menu || save.track == Track) return; StartCoroutine(Changing()); }
        IEnumerator Changing() { black.raycastTarget = true; fadeTo = 1; while (fade < 1) yield return null; var b = Bring(save.track); while (b.MoveNext()) yield return b.Current; ToMenu(menus.Here); }

        // The picture is dark. A circuit that was not there yet since the game began is drawn once all round, see Warm.
        IEnumerator Bring(int track)
        {
            if (track == Track) yield break; Brought(); var mid = new Vector2(.5f, .5f); var word = Ui.Label(coverCanvas.transform, Tracks.Of(track).name, 64, Ui.Text, mid, 0, 20, 900, 90, TextAnchor.MiddleCenter, Ui.Face.Title); bringing = word.rectTransform; yield return null; Show(track); yield return null;
            if (!driven_[track]) { rig.enabled = false; var r = Round(null); while (r.MoveNext()) yield return r.Current; } Brought();
        }
        void Brought() { if (bringing) Destroy(bringing.gameObject); bringing = null; rig.enabled = true; black.raycastTarget = false; }

        void MakeMine()
        {
            if (me) { me.gameObject.SetActive(false); Destroy(me.gameObject); } me = F1Car.Make(assets, circuit, OnlineRace ? Cars.Online(Car) : Garage.Spec(save, Car), 0, "YOU", true, save.Coat(Car), Car); F1Car.Player = me; me.Sim.helpers = Mine; rig.car = me; effects.car = me; sounds.car = me; voices.player = me; engine = EngineVoice.Make(assets, me, save); me.Sim.wet = light_ && light_.Now >= 0 ? light_.Look.wet : 0;
        }
        public Helpers Mine => Handling == 3 ? Helpers.Pro : Handling == 2 ? Helpers.Mine : Handling == 1 ? Helpers.Thumbs : Heavy;
        Helpers Heavy { get { var h = Helpers.Arcade; h.guard = HelpShare[Mathf.Clamp(save.steerHelp, 0, 2)]; h.room = mode == Mode.Endless ? 5.5f : 1; return h; } }
        public void Renew() { var p = me.transform.position; float s = me.Sim.s, x = me.Sim.x; if (OnOpen) { float way = Turned; MakeMine(); me.go = true; me.PlaceOpen(p, way); order.Clear(); order.Add(me); return; } MakeMine(); me.go = false; me.Place(s, x); rig.car = me; Look(me)?.Close(stage == Stage.Menu); order.Clear(); order.Add(me); if (stage == Stage.Menu) AudioDuck(.35f); }
        /// <summary>The save has become another one, with the login: car, circuit and championship follow it.</summary>
        public void Restored() { save.Keep(); season.Load(save); Renew(); Sky(save.weather); menus.Again(); Change(); }
        public static CarLook Look(F1Car c) => c.Look;

        public void Sky(int i) { save.weather = i; light_.Set(Weather.Order[Mathf.Clamp(i, 0, 4)]); float wet = light_.Look.wet > .5f ? 1 : light_.Look.wet * .4f; foreach (var c in F1Car.All) c.Sim.wet = wet; }

        // --- Before the menu ------------------------------------------------------------------------------------
        /// <summary>True when everything has been drawn once.</summary>
        public bool Ready { get; private set; }

        // Drives the camera once around the circuit behind a black cover. The graphics chip gets to know all shapes,
        // pictures and shaders now, and not in the middle of the race, where each of them would be a jolt.
        IEnumerator Warm()
        {
            stage = Stage.Menu; fade = fadeTo = 1; black.color = Color.black; black.enabled = true; float loud = AudioListener.volume; AudioListener.volume = 0; menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); rig.enabled = false; me.go = false; me.Place(20, 0); me.StartRace(); effects.racing = true;
            var word = Ui.Label(coverCanvas.transform, "APEX <color=#ffd21e>DRIVE</color>", 96, Ui.Text, new Vector2(.5f, .5f), 0, 20, 700, 120, TextAnchor.MiddleCenter, Ui.Face.Title); var line = Ui.Box(coverCanvas.transform, "Line", new Vector2(.5f, .5f), new Vector2(.5f, .5f), 0, -58, 320, 5); Ui.Panel(line, Ui.Line, 2); var full = Ui.Box(line, "Full", new Vector2(0, .5f), new Vector2(0, .5f), 0, 0, 2, 5); Ui.Panel(full, Ui.Accent, 2); yield return null; yield return null;
            var r = Round(full); while (r.MoveNext()) yield return r.Current; Destroy(word.gameObject); Destroy(line.gameObject); rig.enabled = true; AudioListener.volume = loud; Ready = true; Sky(save.weather); ToMenu();
        }

        IEnumerator Round(RectTransform full)
        {
            int against = Cars.Against(Car, 0); var other = F1Car.Make(assets, circuit, Cars.Rival(against, Car), 3, "WARM", false, 3, against); other.go = false; const int Stops = 16; for (int i = 0; i < Stops; i++)
            {
                float s = 30 + circuit.Length * i / Stops; Look(me)?.Close(i % 4 == 3); me.Place(s + 8, -2); other.Place(s + (i % 3 == 0 ? 14 : i % 3 == 1 ? 60 : 150), 2); var p = circuit.Point(circuit.Wrap(s), 0); var h = circuit.Heading(circuit.Wrap(s)); var at = new Vector3(p.X, circuit.Height(circuit.Wrap(s), 0) + 2.3f, p.Z); cam.fieldOfView = 60; cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(h.X, -.05f, h.Z))); view.All(at); effects.Try(at + new Vector3(h.X, 0, h.Z) * 9); if (full) full.sizeDelta = new Vector2(320f * (i + 1) / Stops, 5); yield return null;
            }
            other.gameObject.SetActive(false); Destroy(other.gameObject); effects.Clear(); Look(me)?.Close(true); driven_[Track] = true;
        }

        // --- Menu -----------------------------------------------------------------------------------------------
        public void ToMenu(string page = null)
        {
            season.Leave(this); rig.sway = 0;
            StopAllCoroutines(); Brought(); online.Off(); LeaveRoad(); LeaveOpen(); Show(save.track); Pause(false); EndOpening(); stage = Stage.Menu; quality.Keep(); ClearRivals(); ghost.Stop(); me.pilot = null; me.go = false; me.controls = default; me.Place(Tracks.Of(Track).stage, 2); me.StartRace(); light_.startLights = 0; light_.yellow = false; rig.show = true; rig.side = 0; rig.Fresh(); effects.Clear(); effects.racing = false; sounds.racing = false; Look(me)?.Close(true); Look(me)?.Inside(false); input.Free(); hudCanvas.gameObject.SetActive(false); menuCanvas.gameObject.SetActive(true); menus.Open(page ?? (pick >= 0 ? "Cars" : online.Page)); fade = 1; fadeTo = 0; quality.measure = false; AudioDuck(.35f);
        }
        void ClearRivals() { foreach (var c in F1Car.All.ToArray()) if (c != me) { c.gameObject.SetActive(false); Destroy(c.gameObject); } order.Clear(); order.Add(me); }
        void AudioDuck(float v) { engine.duck = v; voices.duck = v; sounds.duck = Mathf.Max(.5f, v); }

        // --- Start -----------------------------------------------------------------------------------------------
        public void Begin(Mode m) { StopAllCoroutines(); StartCoroutine(Starting(m)); }
        IEnumerator Starting(Mode m)
        {
            fadeTo = 1; while (fade < 1) yield return null; if (m == Mode.Endless) { var road = StartRide(); while (road.MoveNext()) yield return road.Current; yield break; } if (m == Mode.Open) { var world = StartOpen(); while (world.MoveNext()) yield return world.Current; yield break; } LeaveRoad(); LeaveOpen(); var b = Bring(save.track); while (b.MoveNext()) yield return b.Current;
            Set(m); fadeTo = 0; yield return null;
            if (m == Mode.TimeAttack) { stage = Stage.Racing; hud.Say("OUT LAP", "The clock starts at the line", 2.6f); yield break; }
            stage = Stage.Lights; if (!quick) { var scene = Opening(); while (scene.MoveNext()) yield return scene.Current; } if (save.races == 0) hud.Say(save.autoGas ? "YOU BRAKE" : "BRAKE BEFORE THE BEND", "Red line on the road: brake there. Tap BOOST on a straight", 5.2f); else if (save.races < 6 && save.handling == 0 && !save.autoGas) hud.Say("GAS WHEN THE LIGHTS GO OUT", "Not before: the right moment gives a perfect start", 4.2f); yield return new WaitForSeconds(quick ? 1.5f : .7f); for (int i = 1; i <= 5; i++) { lights = light_.startLights = i; sounds.Play("light_0", .8f); yield return new WaitForSeconds(quick ? .85f : .7f); }
            yield return new WaitForSeconds(Random.Range(.35f, 1.25f)); Go();
        }

        // Before the lights: the camera goes along the grid and round the own car, and a card says what there is to win. A tap ends it.
        IEnumerator Opening()
        {
            hudCanvas.enabled = false; card = Card(); Look(me)?.Close(true); Look(me)?.Inside(false); rig.Opening(4.6f); float end = Time.time + 4.6f; while (Time.time < end) { if (Tapped() && Time.time > end - 4.2f) break; yield return null; }
            rig.Opening(0); EndOpening(); ViewSet();
        }
        RectTransform card; void EndOpening() { if (card) Destroy(card.gameObject); card = null; hudCanvas.enabled = true; }
        static bool Tapped() { var t = UnityEngine.InputSystem.Touchscreen.current; var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current; return t != null && t.primaryTouch.press.wasPressedThisFrame || m != null && m.leftButton.wasPressedThisFrame || k != null && k.anyKey.wasPressedThisFrame; }
        RectTransform Card()
        {
            Vector2 bl = Vector2.zero; var o = new GameObject("Opening", typeof(RectTransform), typeof(CanvasGroup)); var all = (RectTransform)o.transform; all.SetParent(coverCanvas.transform, false); all.SetAsFirstSibling(); all.anchorMin = Vector2.zero; all.anchorMax = Vector2.one; all.offsetMin = all.offsetMax = Vector2.zero;
            var box = Ui.Box(all, "Box", bl, bl, 48, 44, 560, 206); Ui.Panel(box, new Color(.03f, .035f, .045f, .8f), 12, 16); var left = new Vector2(0, 1); Ui.Panel(Ui.Box(box, "Bar", left, left, 22, -24, 6, 62), Ui.Accent, 2, 4);
            Ui.Label(box, season.on ? season.Name + "  " + Tracks.Of(Track).short_ : Tracks.Of(Track).name, 40, Ui.Text, left, 44, -38, 480, 44, TextAnchor.MiddleLeft, Ui.Face.Title, new Vector2(0, .5f)); Ui.Label(box, laps + (laps == 1 ? " LAP" : " LAPS") + "     " + Levels[Mathf.Clamp(save.level, 0, 3)] + "     START FROM " + Ui.Place(me.place), 20, new Color(.8f, .83f, .85f), left, 44, -72, 480, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f));
            for (int i = 0; i < goals.all.Count; i++) { Goals.Star(box, left, 40, -112 - i * 32, 24, false); Ui.Label(box, goals.all[i].word, 22, Ui.Text, left, 64, -112 - i * 32, 460, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); }
            return all;
        }

        /// <summary>Puts all cars on their places.</summary>
        public void Set(Mode m)
        {
            Pause(false); mode = m; told = save.hand; fit = 1; lineAt = 0; laps = m == Mode.Race ? save.laps : 0; ClearRivals(); MakeMine(); stage = Stage.Lights; lights = light_.startLights = 0; light_.yellow = false; hasBest = false; delta = 0; lost = wrong = 0; drs = false; int n = m == Mode.Race ? Mathf.Clamp(save.cars, 2, 14) : 1, mine = m == Mode.Race ? Mathf.Clamp(season.on ? season.Start - 1 : n * 2 / 3, 0, n - 1) : 0; order.Clear();
            if (m == Mode.Race) for (int p = 0, r = 0; p < n; p++)
            {
                int slot = 21 - p; float s = 20 + slot * 8 - 2.75f, x = slot % 2 == 1 ? 2 : -2; if (p == mine) { me.go = false; me.Place(s, x); me.StartRace(); order.Add(me); continue; }
                int kind = Cars.Against(Car, r), coat = (save.Coat(Car) + 1 + (r * 5 + 2) % (Coats.Names.Length - 1)) % Coats.Names.Length; var c = F1Car.Make(assets, circuit, Cars.Rival(kind, Car), kind > 0 ? 10 + coat : r % 10, Drivers[r % Drivers.Length], false, coat, kind); c.pilot = new Pilot(r + 1) { heavy = me.Sim.Arcade, grid = p, skill = (me.Sim.Arcade ? Field.Skill(save.level, p, n, save.hand) : Skill[save.level] * (1.022f - .042f * p / n) * Mathf.Sqrt(Cars.Of(Car).slow)) + Random.Range(-.004f, .004f), nerve = Random.value }; c.Sim.helpers = Helpers.Easy; c.Sim.gripScale = RivalGrip[save.level]; c.go = false; c.Place(s, x); c.StartRace(); order.Add(c); r++;
            }
            else { me.go = true; var way = Tracks.Of(Track); float from = circuit.Length - way.roll; me.Place(from, circuit.Line(from), way.rollSpeed * Cars.Of(Car).Roll); me.StartRace(); me.rolling = true; order.Add(me); }
            for (int i = 0; i < order.Count; i++) order[i].place = i + 1; Sky(save.weather); input.drift = false; rig.show = false; rig.view = (View)Mathf.Clamp(save.view, 0, 4); rig.turning = false; rig.Fresh(); ViewSet(); effects.Clear(); effects.line = save.racingLine; effects.racing = true; sounds.racing = true; input.Free(); input.Level(); brakeHint = 0; if (m == Mode.TimeAttack) ghost.Begin(Track, save.weather, Car); else ghost.Stop(); menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); hud.Fresh(); rewards.Fresh(); goals.Fresh(this); EndOpening(); quality.measure = true; quality.Fresh(); AudioDuck(1); driven = 0;
        }

        public void Go()
        {
            stage = Stage.Racing; lights = light_.startLights = 0; foreach (var c in F1Car.All) c.go = true; sounds.Play("go_0", .9f); sounds.crowd = .6f; hud.Say("GO!", null, 1.1f);
        }

        void ViewSet() { var look = Look(me); if (!look) return; seenIn = rig.Inside; seenRound = rig.Round; look.Close(rig.view >= View.Cockpit || seenRound || walks); look.Inside(seenIn && !walks); } bool seenIn, seenRound;
        public void NextView() { rig.view = (View)(((int)rig.view + 1) % 5); save.view = (int)rig.view; input.look = Vector2.zero; rig.Fresh(); ViewSet(); hud.Say(CameraRig.Names[(int)rig.view], null, .9f); }

        public void Pause(bool on)
        {
            paused = on; Time.timeScale = on && !Together ? 0 : 1; AudioListener.pause = on && !Together; if (hudCanvas) { if (on) { menuCanvas.gameObject.SetActive(true); menus.Open(OnlineRace ? "OnlinePause" : "Pause"); input.Free(); } else if (stage != Stage.Menu && stage != Stage.Over) menuCanvas.gameObject.SetActive(false); }
        }
        void OnApplicationPause(bool away) { if (away && (stage == Stage.Racing || stage == Stage.Lights) && !paused && !Together) Pause(true); if (away) { KeepFar(); KeepPlace(); save?.Keep(); } }
        // With a line to the server Android does not stop the game when another window is touched (see Online.Update). A race alone stops by itself then.
        void OnApplicationFocus(bool has) { if (!has && Application.isMobilePlatform && Application.runInBackground) OnApplicationPause(true); }

        // --- Every picture ---------------------------------------------------------------------------------------
        void Update()
        {
            float dt = Time.deltaTime, real = Mathf.Min(.05f, Time.unscaledDeltaTime); if (fade != fadeTo) { fade = Mathf.MoveTowards(fade, fadeTo, real * 3.6f); black.color = new Color(0, 0, 0, fade); black.enabled = fade > .001f; }
            if (stage == Stage.Racing || stage == Stage.Lights)
            {
                if (input.pauseTap) { input.pauseTap = false; if (!OnOpen || paused || !hud.roam.Back()) Pause(!paused); } if (!paused)
                {
                    if (input.cameraTap) { input.cameraTap = false; if (!walks) NextView(); } if (input.resetTap) { input.resetTap = false; PutBack(); }
                    if (me.pilot == null) { var c = input.Read(save, me.Sim, dt); if (thumb != null) { var h = circuit.Heading(me.Sim.s); var q = me.Velocity; c = thumb.Drive(me.Sim, q.x * h.Z - q.z * h.X, dt); } if (stage != Stage.Racing) c.back = false; else if (Handling == 2) c.steer = help.Steer(me.Sim, c.steer, HelpShare[Mathf.Clamp(save.steerHelp, 0, 2)]); if (OnOpen) c = Hands(c); float need = stage == Stage.Racing && !OnOpen ? BrakeHelp.Need(me.Sim, 1) : 0; brakeHint = c.brake > .05f ? 0 : Mathf.Clamp01(need * 6); if (save.autoBrake && stage == Stage.Racing && !OnOpen) { need = BrakeHelp.Need(me.Sim); if (need > .02f) { if (need > .3f) input.BoostOff(); c.brake = Mathf.Max(c.brake, need); c.throttle *= 1 - Mathf.Clamp01(need * 5); } } Flap(ref c); me.controls = c; if (stage == Stage.Lights) rewards.Lights(c.throttle > .3f); }
                }
            }
            if (paused && Together && me.pilot == null) me.controls = OnOpen ? new Controls { brake = 1 } : default; rig.peek = input.look; rig.held = input.lookHeld; if (stage == Stage.Racing && (seenIn != rig.Inside || seenRound != rig.Round)) ViewSet(); if (stage == Stage.Racing && (!paused || Together)) { if (OnRoad) Riding(dt); else if (OnOpen) Roaming(dt); else Racing(dt); if (stage == Stage.Racing) { rewards.Step(this, dt); if (mode == Mode.Race && !OnlineRace) goals.Step(this, dt); } Feel(dt); if (mode == Mode.TimeAttack) ghost.Drive(me); }
            var s = me.Sim; driven += s.forward * dt; float inside = Tunnel(s); light_.Clocks(dt, driven, s.speed, save.blur && !rig.show && rig.view != View.Cockpit ? .034f : 0); light_.CarSees(me.transform.forward, driven, inside); light_.Along(me.transform.position, F1Car.V(circuit.Heading(s.s)), s.s, circuit.Length); if (Look(me)) Look(me).hall = inside; if (me.hit > 1.2f) { rig.Hit(me.hit); }
        }
        // What the eye and ear feel of the body: gears and hard landings.
        void Feel(float dt)
        {
            // The body comes down on its springs: after a jump, a crest or a kerb taken hard.
            if (me.thud > .8f && thudRest <= 0) { thudRest = .25f; float p = Mathf.Clamp01((me.thud - .6f) / 2); rig.Thud(me.thud); sounds.Play("thump_0", .3f + .7f * p, 1.12f - .3f * p); } thudRest -= dt;
            var s = me.Sim; int g = s.drive.gear; if (g != feltGear) { if (g > feltGear && feltGear > 0 && s.forward > 10) rig.Nod(.55f); feltGear = g; }
        }
        int feltGear; float thudRest; Ghost ghost;
        void LateUpdate() { showNew = true; if (OnOpen) FootEye(Mathf.Min(Time.deltaTime, .05f)); }
        void FixedUpdate() { if (showNew) { showNew = false; foreach (var c in F1Car.All) c.hit = c.thud = c.rub = 0; } if (OnRoad) RoadStep(Time.fixedDeltaTime); if (OnOpen) StreetStep(); if (stage == Stage.Racing || stage == Stage.Over) Air(); }

        float Tunnel(CarSim s) { if (OnOpen) { var q = me.transform.position; return tunnel = Mathf.MoveTowards(tunnel, map.Inside(q.x, q.z, q.y), Time.deltaTime * 5); } float a = circuit.InTunnel(circuit.Wrap(s.s - 14)) ? 1 : 0, b = circuit.InTunnel(circuit.Wrap(s.s + 14)) ? 1 : 0; tunnel = Mathf.MoveTowards(tunnel, (a + b) * .5f, Time.deltaTime * 5); return tunnel; } float tunnel;

        // Less air behind another car.
        void Air() { if (OnRoad) { me.Sim.slipstream = traffic != null ? RoadAir() : 0; return; } if (OnOpen) { me.Sim.slipstream = 0; return; } float best = 0; foreach (var c in F1Car.Sims) { if (c == me.Sim) continue; float gap = circuit.Ahead(me.Sim.s, c.s); if (gap > 2 && gap < 45 && Mathf.Abs(c.x - me.Sim.x) < 1.6f) best = Mathf.Max(best, 1 - gap / 45); } me.Sim.slipstream = best; }

        void Flap(ref Controls c)
        {
            if (OnRoad || OnOpen) { c.flap = drs = false; return; }
            float s = me.Sim.s; foreach (var at in Tracks.Of(Track).drs) if (Mathf.Abs(circuit.Ahead(at, s)) < 6 && drsWait <= 0) { drsWait = 4; bool close = mode == Mode.TimeAttack; foreach (var o in F1Car.Sims) if (o != me.Sim) { float g = circuit.Ahead(s, o.s); if (g > 0 && g < 75) close = true; } if (me.lap < (mode == Mode.Race ? 2 : 1)) close = false; if (close) { drs = true; sounds.Play("checkpoint_0", .5f); } }
            drsWait -= Time.deltaTime; if (drs && (c.brake > .05f || Mathf.Abs(circuit.LineBend(circuit.Wrap(s + me.Sim.forward * .5f))) > .006f)) drs = false; c.flap = drs;
        }

        /// <summary>The time for the whole race. Who is still on the way gets what follows from the distance that is left.</summary>
        public float Total(F1Car c) => c.finished ? c.raceTime : c.raceTime + Mathf.Max(0, laps * circuit.Length - c.progress) / Mathf.Clamp(c.KmH / 3.6f, 45, 80);
        static bool Before(F1Car a, F1Car b) => a.finished != b.finished ? a.finished : a.finished ? a.raceTime < b.raceTime : a.progress > b.progress;
        void Racing(float dt)
        {
            // Places.
            if (mode == Mode.Race) { for (int i = 1; i < order.Count; i++) { var c = order[i]; int j = i - 1; while (j >= 0 && Before(c, order[j])) { order[j + 1] = order[j]; j--; } order[j + 1] = c; } for (int i = 0; i < order.Count; i++) { int was = order[i].place; order[i].place = i + 1; if (order[i] == me && was != 0 && was != i + 1 && me.raceTime > 4) { if (i + 1 < was) sounds.Play("near_0", .5f); hud.PlaceChanged(i + 1 < was); } } }
            // The field stays together. Against the heavy car the others go by the pace of the person, see Field.cs; otherwise who is far behind drives a little harder, who is far ahead a little less hard.
            float strong = save.level < 3 ? 1 : .35f, left = laps > 0 ? Mathf.Clamp01(1 - me.progress / (laps * circuit.Length)) : 1; if (lineAt == 0 && me.lap == 1) lineAt = me.raceTime; bool danger = false; foreach (var c in order) { if (c == me || c.pilot == null) continue; c.pilot.push = c.pilot.heavy ? Field.Push(save.level, c.pilot.grid, me.progress - c.progress, left) * fit : 1 + Mathf.Clamp((me.progress - c.progress) / 260, -.10f, .17f) * strong; if (c.KmH < 25 && circuit.Ahead(me.Sim.s, c.Sim.s) is > 0 and < 300 && me.raceTime > 8) danger = true; } light_.yellow = danger;
            // Time against the best lap.
            int cell = Mathf.Clamp((int)(circuit.Ahead0(F1Car.Line, me.Sim.s) / circuit.Length * 256), 0, 255); pace[cell] = me.lapTime; if (hasBest && best[cell] > 0) delta = me.lapTime - best[cell];
            Lost(dt);
        }
        // Turned around or stuck. The hand brake turns the car round on purpose: whoever did that has a moment to come back by himself.
        void Lost(float dt)
        {
            float along = Vector3.Dot(me.transform.forward, F1Car.V(circuit.Heading(me.Sim.s))); bool over = me.transform.up.y < .35f; bool away = along < -.25f && !me.Sim.reversing && me.Sim.Spun <= 0, still = over || me.raceTime > 3 && !me.Sim.Stunned && me.Sim.Spun <= 0 && me.controls.throttle > .2f && (me.KmH < 7 || me.KmH < 45 && along < .35f); wrong = away ? wrong + dt : 0; lost = away || still ? lost + dt : Mathf.Max(0, lost - dt * 1.5f); if (wrong > (OnRoad ? 1.8f : .7f)) hud.Say("WRONG WAY", "Turning you round", .3f, true); else if (me.Sim.Arcade && still && lost > .7f) hud.Say("STUCK", "Steer away from the wall", .3f, true); if (lost > (over ? 1.9f : away ? OnRoad ? 3.6f : 2.4f : me.Sim.Arcade ? 3.2f : 1.9f) || me.transform.position.y < -20) PutBack();
        }
        public void PutBack() { if (stage != Stage.Racing || me.finished) return; if (OnRoad) { BackOnRoad(); return; } if (OnOpen) { Unstuck(); return; } lost = wrong = 0; float s = me.Sim.s; for (int i = 0; i < 8; i++) { bool free = true; foreach (var o in F1Car.Sims) if (o != me.Sim && Mathf.Abs(circuit.Ahead(s, o.s)) < 9) free = false; if (free) break; s = circuit.Wrap(s - 6); } fade = 1; fadeTo = 0; me.Place(s, circuit.Line(s), me.Sim.Arcade ? 6 : 20); rig.Fresh(); }

        void LapDone(F1Car c, float t)
        {
            if (OnRoad || OnOpen) return;
            if (c == me && stage == Stage.Racing)
            {
                if (mode == Mode.Race && !OnlineRace && me.Sim.Arcade) Learn(me.lap == 2 ? t - lineAt : t);
                if (mode == Mode.TimeAttack) ghost.Lap(me.lap > 1 && (Best <= 0 || t < Best), Track, save.weather, Car);
                bool record = Handling == save.handling && !(OnlineRace && Car > 0) && (Best <= 0 || t < Best); if (record) { Best = t; save.Keep(); } if (me.bestLap == t) { System.Array.Copy(pace, best, 256); hasBest = true; } System.Array.Clear(pace, 0, 256); if (mode == Mode.TimeAttack && me.lap == 1) { me.bestLap = 0; hasBest = false; }
                if (mode == Mode.TimeAttack) { hud.Say(Ui.Clock(t), record ? "NEW BEST LAP" : "BEST " + Ui.Clock(Best), 3, false, record ? Ui.Violet : Ui.Text); sounds.Play(record ? "win_0" : "checkpoint_0", .6f); if (record) save.credits += 150; }
                else if (me.lap <= laps) { hud.Say(me.lap == laps ? "LAST LAP" : "LAP " + me.lap, Ui.Clock(t), 2.2f, false, record ? Ui.Violet : Ui.Text); sounds.Play("checkpoint_0", .7f); }
            }
            if (mode == Mode.Race && c.lap > laps && !c.finished) { c.finished = true; if (c == me) StartCoroutine(OnlineRace ? FinishOnline() : Finish()); }
        }

        /// <summary>A lap of the person in a race: the others learn from it how fast they have to be. A lap that went quite wrong says little.</summary>
        void Learn(float lap) { float hand = Mathf.Max(Field.Hand(Car, Field.Ideal(me.Sim), lap), save.hand - .1f); save.hand = Field.Learn(save.hand, hand, save.seen); save.seen++; fit = Field.Fit(save.level, save.hand, told); }

        IEnumerator Finish()
        {
            Racing(0); int p = me.place; me.pilot = new Pilot(99) { skill = .8f }; me.Sim.helpers = Helpers.Easy; stage = Stage.Over; Look(me)?.Inside(false); bool won = p == 1; hud.Say(won ? "WINNER" : Ui.Place(p), won ? "What a race" : null, 3, false, won ? Ui.Accent : Ui.Text); sounds.Play(won ? "win_0" : "over_0", .9f); sounds.crowd = won ? 1 : .6f; if (won) sounds.Play("cheer_0", .8f);
            // The own car from the front while it rolls out, the first moment slowly.
            input.Free(); Look(me)?.Close(true); rig.Finish(); Time.timeScale = .45f; yield return new WaitForSecondsRealtime(1.1f); if (!paused) Time.timeScale = 1; yield return new WaitForSeconds(2.3f);
            order.Sort((a, b) => { int k = Total(a).CompareTo(Total(b)); return k != 0 ? k : a.place.CompareTo(b.place); }); if (season.on) season.Count(this);
            int reward = Mathf.RoundToInt((p <= 10 ? new[] { 0, 900, 700, 580, 480, 400, 330, 270, 220, 180, 150 }[p] : 100) * (.6f + .25f * laps) * (1 + .25f * save.level) / 10) * 10 + rewards.passes * 15 + rewards.bends * 5 + goals.Finish(this); save.credits += reward; save.races++; if (won) save.wins++; save.Keep(); hudCanvas.gameObject.SetActive(false); rig.show = true; rig.turning = false; rig.sway = 16; rig.turn = 186; rig.high = 15; rig.away = 9; rig.showFov = 42; rig.side = 0; rig.look = new Vector3(0, .5f, 0); effects.racing = false; menuCanvas.gameObject.SetActive(true); menus.Result(reward); AudioDuck(.5f);
        }

        /// <summary>For tests without fingers: the computer drives the person's car.</summary>
        public void Ghost(float skill) { me.pilot = new Pilot(50) { skill = skill }; me.Sim.helpers = Helpers.Easy; }
        public Novice thumb;   // for tests
    }

    static class CircuitMore { public static float Ahead0(this Circuit c, float from, float to) => c.Wrap(to - from); }
}
