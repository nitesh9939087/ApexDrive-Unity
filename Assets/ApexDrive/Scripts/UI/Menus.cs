using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>Home, race set-up, garage, settings, pause and result. The car stands on the real grid behind them.</summary>
    public sealed partial class Menus : MonoBehaviour
    {
        Game g; RectTransform area, turnPad, resultGoals; readonly Dictionary<string, GameObject> pages = new Dictionary<string, GameObject>(); string now, back = "Home"; Text credits; GameObject wallet; readonly List<Action> refresh = new List<Action>(); Image dim; RectTransform resultRows; Text resultTitle, resultSub; float shown; CanvasGroup group; Text machine; Tap again; readonly List<Part> parts = new List<Part>(); float age; int prize; string before, after;
        /// <summary>Something on the result page that comes in after a moment: it slides in from the side or drops into its place.</summary>
        sealed class Part { public RectTransform r; public CanvasGroup g; public Vector2 home; public float at; public bool drop, sound, said; }
        void Later(RectTransform r, float at, bool drop = false, bool sound = false) { var c = r.gameObject.AddComponent<CanvasGroup>(); c.alpha = 0; parts.Add(new Part { r = r, g = c, home = r.anchoredPosition, at = at, drop = drop, sound = sound }); }
        void Moving(float dt)
        {
            if (now != "Result" && now != "Season") return; age += dt; foreach (var p in parts)
            {
                if (!p.r || p.g.alpha >= 1 && p.said) continue; float k = Mathf.Clamp01((age - p.at) / (p.drop ? .24f : .3f)), e = 1 - (1 - k) * (1 - k) * (1 - k); p.g.alpha = k; if (p.drop) p.r.localScale = Vector3.one * (2.2f - 1.2f * e + .16f * Mathf.Sin(k * Mathf.PI)); else p.r.anchoredPosition = p.home + new Vector2(70 * (1 - e), 0);
                if (k >= 1) { p.said = true; if (p.sound) { g.sounds.Play("pickup_0", .6f); g.Buzz(15); } }
            }
            if (now == "Season") return; float full = Mathf.Clamp01((age - .5f) / .9f); int count = Mathf.RoundToInt(prize * (1 - (1 - full) * (1 - full))); if (count != counted) { counted = count; resultSub.text = before + count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + after; }
        }
        int counted;
        static readonly Vector2 TL = new Vector2(0, 1), TR = new Vector2(1, 1), BL = Vector2.zero, BR = new Vector2(1, 0), T = new Vector2(.5f, 1), B = new Vector2(.5f, 0), M = new Vector2(.5f, .5f), L = new Vector2(0, .5f), R = new Vector2(1, .5f);
        static readonly string[] Skies = { "DAY", "SUNSET", "SUNRISE", "NIGHT", "RAIN" };

        public void Build(Game game)
        {
            g = game; dim = Ui.Fill(transform, "Dim").gameObject.AddComponent<Image>(); dim.color = Color.clear; dim.raycastTarget = false; turnPad = Ui.Fill(transform, "Turn the car"); var clear = turnPad.gameObject.AddComponent<Image>(); clear.color = Color.clear; turnPad.gameObject.AddComponent<TurnPad>().rig = g.rig; area = Ui.Fill(transform, "Area"); area.gameObject.AddComponent<SafeArea>(); group = area.gameObject.AddComponent<CanvasGroup>();
            Home(); Setup(); GaragePage(); Settings(); PausePage(); ResultPage(); var w = Ui.Box(area, "Credits", TR, TR, -26, -20, 170, 46); wallet = w.gameObject; Ui.Panel(w, Ui.Glass, 9, 8); credits = Ui.Label(w, "0", 27, Ui.Text, M, 10, 0, 140, 40); var coin = Ui.Box(w, "Coin", L, M, 26, 0, 20, 20); Ui.Ring(coin, Ui.Accent, 6);
            SeasonPage();
            FinePage();
        }
        RectTransform Page(string name) { var p = Ui.Fill(area, name); pages[name] = p.gameObject; p.gameObject.SetActive(false); return p; }

        public void Open(string name)
        {
            if (name == "Home" && g.stage == Stage.Over) { g.ToMenu(); return; }
            foreach (var p in pages) p.Value.SetActive(p.Key == name); if (name == "Settings" && now != "Settings") back = now ?? "Home"; now = name; shown = 0; bool world = name == "Home" || name == "Garage" || name == "Setup"; dim.color = world ? Color.clear : new Color(.01f, .015f, .02f, name == "Result" ? .5f : name == "Settings" ? .87f : .72f); turnPad.gameObject.SetActive(world); wallet.SetActive(world || name == "Result"); var r = g.rig; if (g.stage == Stage.Menu) { r.side = name == "Setup" ? -.24f : name == "Garage" ? -.2f : -.21f; r.away = name == "Garage" ? 8.2f : 8.4f; r.high = name == "Garage" ? 12 : 8; r.look = new Vector3(0, .52f, name == "Garage" ? 0 : .2f); r.showFov = 36; r.turning = name == "Home"; if (name == "Home") r.turn = 212; if (name == "Setup") r.turn = 158; }
            if (name == "Season") SeasonOpens();
            Fresh();
        }
        void Fresh() { foreach (var f in refresh) f(); credits.text = g.save.credits.ToString("N0", System.Globalization.CultureInfo.InvariantCulture); }
        void Update() { shown = Mathf.MoveTowards(shown, 1, Time.unscaledDeltaTime * 5); group.alpha = shown; Moving(Time.unscaledDeltaTime); var k = UnityEngine.InputSystem.Keyboard.current; if (shown > .5f && k != null && k.escapeKey.wasPressedThisFrame) { if (now == "Sensitivity") FineDone(); else Back(); } }
        // The back key of the phone.
        void Back() { if (now == "Pause") g.Pause(false); else if (now == "Settings") { g.save.Keep(); if (back == "Pause") g.hud.Fresh(); Open(back); } else if (now == "Result") g.ToMenu(); else if (now == "Home") { if (Time.unscaledTime - asked < 2.5f) Application.Quit(); asked = Time.unscaledTime; leave.gameObject.SetActive(true); } else { g.save.Keep(); Open("Home"); } }
        float asked = -9; Text leave;

        // A soft dark side, so that letters can be read before the bright world.
        static void Side(Transform to, float w) { var s = Ui.Box(to, "Shade", BL, BL, -60, 0, w + 60, 0); s.anchorMax = new Vector2(0, 1); var i = s.gameObject.AddComponent<RawImage>(); i.texture = Fade(); i.color = new Color(.012f, .018f, .025f, .9f); i.raycastTarget = false; }
        static Texture2D fade; static Texture2D Fade() { if (fade) return fade; fade = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int x = 0; x < 64; x++) { float t = x / 63f, a = 1 - t * t * (3 - 2 * t); fade.SetPixel(x, 0, new Color(1, 1, 1, a)); } fade.Apply(false, true); return fade; }
        static void Title(Transform to, string big, string small) { Ui.Label(to, big, 74, Ui.Text, TL, 44, -30, 500, 80, TextAnchor.UpperLeft, Ui.Face.Title, TL); if (small != null) Ui.Label(to, small, 22, Ui.Muted, TL, 47, -108, 460, 30, TextAnchor.UpperLeft, Ui.Face.Text, TL); }

        void Home()
        {
            var p = Page("Home"); Side(p, 620); Ui.Label(p, "APEX", 112, Ui.Text, TL, 44, -26, 400, 120, TextAnchor.UpperLeft, Ui.Face.Title, TL); Ui.Label(p, "DRIVE", 112, Ui.Accent, TL, 44, -118, 400, 120, TextAnchor.UpperLeft, Ui.Face.Title, TL);
            // Who drives here: rank, the way to the next one, best lap and wins.
            var who = Ui.Box(p, "Driver", TL, TL, 48, -250, 330, 92); Ui.Panel(who, new Color(.03f, .035f, .045f, .78f), 10, 10); Goals.Star(who, TL, 28, -26, 28, true); var rank = Ui.Label(who, "", 25, Ui.Text, TL, 52, -26, 170, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var count = Ui.Label(who, "", 20, Ui.Accent, TR, -18, -26, 120, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R); var way = Ui.Box(who, "Way", TL, L, 18, -50, 294, 6); Ui.Panel(way, Ui.Line, 3); var done = Ui.Box(way, "Done", L, L, 0, 0, 6, 6); Ui.Panel(done, Ui.Accent, 3);
            var sub = Ui.Label(who, "", 19, Ui.Muted, TL, 18, -72, 300, 28, TextAnchor.MiddleLeft, Ui.Face.Text, L); refresh.Add(() => { float b = g.save.best[g.save.weather], to = Goals.Way(out int next); rank.text = Goals.Rank; count.text = next > 0 ? Goals.Stars + " / " + next : Goals.Stars.ToString(); done.sizeDelta = new Vector2(Mathf.Max(6, 294 * to), 6); sub.text = "Best lap  " + (b > 0 ? Ui.Clock(b) : "none yet") + "      Wins  " + g.save.wins; });
            Ui.Button(p, "RACE", BL, BL, 48, 262, 330, 88, () => { mode = Mode.Race; Open("Setup"); }, true, 44); Ui.Button(p, "TIME ATTACK", BL, BL, 48, 186, 330, 62, () => { mode = Mode.TimeAttack; Open("Setup"); }, false, 29); Ui.Button(p, "GARAGE", BL, BL, 48, 112, 159, 62, () => Open("Garage"), false, 27); Ui.Button(p, "SETTINGS", BL, BL, 219, 112, 159, 62, () => Open("Settings"), false, 27); leave = Ui.Label(p, "Press back once more to leave", 20, Ui.Text, BL, 50, 66, 400, 30, TextAnchor.MiddleLeft, Ui.Face.Text, BL); refresh.Add(() => leave.gameObject.SetActive(false));
        }
        Mode mode;

        /// <summary>A row of choices, one of them taken.</summary>
        RectTransform Choice(Transform to, string title, string[] names, float x, float y, float w, Func<int> get, Action<int> set, Vector2? at = null, float h = 52, int size = 23)
        {
            var r = Ui.Box(to, title, at ?? TL, TL, x, y, w, h + 30); if (title != "") Ui.Label(r, title, 18, Ui.Muted, TL, 3, 0, 300, 24, TextAnchor.UpperLeft, Ui.Face.Bold, TL); float gap = 8, each = (w - gap * (names.Length - 1)) / names.Length; var all = new Tap[names.Length];
            for (int i = 0; i < names.Length; i++) { int k = i; all[i] = Ui.Button(r, names[i], TL, TL, i * (each + gap), title == "" ? 0 : -26, each, h, () => { set(k); Fresh(); }, false, size); } refresh.Add(() => { int k = get(); for (int i = 0; i < all.Length; i++) all[i].Strong(i == k); }); return r;
        }

        void Setup()
        {
            var p = Page("Setup"); Side(p, 760); var title = Ui.Label(p, "RACE", 74, Ui.Text, TL, 44, -26, 500, 80, TextAnchor.UpperLeft, Ui.Face.Title, TL); var note = Ui.Label(p, "", 22, Ui.Muted, TL, 47, -106, 460, 30, TextAnchor.UpperLeft, Ui.Face.Text, TL); int[] laps = { 1, 2, 3, 5, 8 }, cars = { 4, 8, 12 };
            Choice(p, "SKY", Skies, 48, -150, 560, () => g.save.weather, i => g.Sky(i)); var a = Choice(p, "LAPS", new[] { "1", "2", "3", "5", "8" }, 48, -242, 560, () => Mathf.Max(0, Array.IndexOf(laps, g.save.laps)), i => g.save.laps = laps[i]); var b = Choice(p, "OTHER DRIVERS", Game.Levels, 48, -334, 560, () => g.save.level, i => g.save.level = i); var c = Choice(p, "CARS", new[] { "4", "8", "12" }, 48, -426, 270, () => Mathf.Max(0, Array.IndexOf(cars, g.save.cars)), i => g.save.cars = cars[i]);
            refresh.Add(() => { bool race = mode == Mode.Race; title.text = race ? "RACE" : "TIME ATTACK"; a.gameObject.SetActive(race); b.gameObject.SetActive(race); c.gameObject.SetActive(race); float t = g.save.best[g.save.weather]; note.text = race ? "Harbour circuit, 4.8 km, 21 corners" : "Alone on the circuit.  Best lap  " + (t > 0 ? Ui.Clock(t) : "none yet"); });
            Ui.Button(p, "START", BL, BL, 168, 38, 300, 84, () => { g.save.Keep(); g.Begin(mode); }, true, 42); Ui.Button(p, "BACK", BL, BL, 48, 38, 108, 84, () => { g.save.Keep(); Open("Home"); }, false, 24);
        }

        void GaragePage()
        {
            var p = Page("Garage"); Side(p, 640); Title(p, "GARAGE", null); var s = Garage.Names;
            for (int i = 0; i < s.Length; i++)
            {
                int k = i; var r = Ui.Box(p, s[i], TL, TL, 48, -122 - i * 68, 470, 60); Ui.Panel(r, Ui.Glass, 9, 6, 0); Ui.Label(r, s[i], 24, Ui.Text, L, 20, 11, 120, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); Ui.Label(r, Garage.Notes[i], 16, Ui.Muted, L, 20, -14, 240, 24, TextAnchor.MiddleLeft, Ui.Face.Text, L); var bars = new Shape[Garage.Most]; for (int j = 0; j < Garage.Most; j++) bars[j] = Ui.Panel(Ui.Box(r, "Bar", L, L, 232 + j * 20, 11, 15, 11), Ui.Line, 2, 3); var buy = Ui.Button(r, "", R, R, -8, 0, 112, 44, null, false, 22);
                buy.click = () => { int lv = g.save.upgrades[k]; if (lv >= Garage.Most) return; int price = Garage.Price(k, lv); if (g.save.credits < price) { g.sounds.Play("back_0", .6f); return; } g.save.credits -= price; g.save.upgrades[k]++; g.save.Keep(); g.sounds.Play("cash_0", .8f); g.Renew(); Fresh(); }; refresh.Add(() => { int lv = g.save.upgrades[k]; for (int j = 0; j < Garage.Most; j++) bars[j].Tone(j < lv ? Ui.Accent : Ui.Line); bool full = lv >= Garage.Most; int price = full ? 0 : Garage.Price(k, lv); buy.Say(full ? "MAX" : price.ToString()); buy.Strong(!full && g.save.credits >= price); buy.off = full; });
            }
            var paint = Ui.Box(p, "Paint", TL, TL, 48, -470, 470, 100); Ui.Label(paint, "PAINT", 18, Ui.Muted, TL, 3, 0, 300, 24, TextAnchor.UpperLeft, Ui.Face.Bold, TL); var name = Ui.Label(paint, "", 18, Ui.Text, TR, 0, 0, 300, 24, TextAnchor.UpperRight, Ui.Face.Bold, TR); Color[] low = { new Color(.05f, .12f, .32f), new Color(1, .45f, .02f), new Color(.8f, .02f, .04f), new Color(.02f, .3f, .2f), new Color(.05f, .05f, .05f) }, high = { new Color(.35f, .8f, .95f), new Color(.1f, .12f, .14f), new Color(.95f, .95f, .95f), new Color(.95f, .95f, .93f), new Color(.85f, .66f, .25f) };
            for (int i = 0; i < 5; i++)
            {
                int k = i; var r = Ui.Box(paint, "Paint " + i, TL, TL, i * 95, -28, 86, 58); var edge = Ui.Panel(r, Ui.Line, 9, 6, 0, true); var a = Ui.Panel(Ui.Fill(r, "Low", 4, 4, 4, 4), low[i], 7, 5); var b = Ui.Panel(Ui.Box(a.transform, "High", R, R, -8, 0, 22, 50), high[i], 3, 5); var price = Ui.Label(Ui.Fill(r, "Price"), "", 20, Color.white); var t = r.gameObject.AddComponent<Tap>();
                t.click = () => { if (!g.save.owned[k]) { if (g.save.credits < Garage.LiveryPrice[k]) { g.sounds.Play("back_0", .6f); return; } g.save.credits -= Garage.LiveryPrice[k]; g.save.owned[k] = true; g.sounds.Play("cash_0", .8f); } g.save.livery = k; g.save.Keep(); Game.Look(g.me).Paint(k); Fresh(); }; refresh.Add(() => { edge.Tone(g.save.livery == k ? Ui.Accent : Ui.Line); price.text = g.save.owned[k] ? "" : Garage.LiveryPrice[k].ToString(); if (g.save.livery == k) name.text = Garage.Liveries[k]; });
            }
            Ui.Button(p, "BACK", BL, BL, 48, 34, 150, 62, () => Open("Home"), false, 26); Ui.Label(p, "Drag to turn the car", 18, Ui.Muted, BR, -40, 30, 300, 30, TextAnchor.LowerRight, Ui.Face.Text, BR);
        }

        void Settings()
        {
            var p = Page("Settings"); Title(p, "SETTINGS", null); var s = g.save; string[] onOff = { "OFF", "ON" }; float x1 = 48, x2 = 0; var right = Ui.Box(p, "Right", TR, TL, -588, 0, 10, 10); float[] loud = { 0, .35f, .7f, 1 };
            void Left(int row, string t, string[] n, Func<int> get, Action<int> set, float wide = 540, float x = 0) => Choice(p, t, n, x1 + x, -112 - row * 86, wide, get, set, TL, 46, 21); void Right_(int row, string t, string[] n, Func<int> get, Action<int> set, float wide = 540, float x = 0) => Choice(right, t, n, x2 + x, -112 - row * 86, wide, get, set, TL, 46, 21);
            Left(0, "STEERING", new[] { "ROUND WHEEL", "BUTTONS", "TILT" }, () => s.steering, i => { s.steering = i; g.input.Level(); }); Pull(p, "STEERING SENSITIVITY", null, x1, -198, 400, Save.Usual, () => s.feel, v => s.feel = v); Ui.Button(p, "MORE", TL, TL, x1 + 416, -224, 124, 46, FineOpen, false, 21); Left(2, "GAS BY ITSELF", onOff, () => s.autoGas ? 1 : 0, i => s.autoGas = i == 1, 262); Left(2, "HELP WITH BRAKING", new[] { "OFF", "LITTLE", "FULL" }, () => s.brakeHelp, i => s.brakeHelp = i, 262, 278); Left(3, "HELP WITH STEERING", new[] { "OFF", "LITTLE", "FULL" }, () => s.steerHelp, i => { s.steerHelp = i; g.me.Sim.helpers = g.Mine; }, 262); Left(3, "LINE ON THE ROAD", onOff, () => s.racingLine ? 1 : 0, i => { s.racingLine = i == 1; g.effects.line = s.racingLine; }, 262, 278); Left(4, "WHEEL AT THE", new[] { "LEFT", "RIGHT" }, () => s.leftHanded ? 1 : 0, i => s.leftHanded = i == 1, 262); Left(4, "SPEED IN", new[] { "KM/H", "MPH" }, () => s.km ? 0 : 1, i => s.km = i == 0, 262, 278); Left(5, "MUSIC", new[] { "OFF", "LOW", "MEDIUM", "LOUD" }, () => Near(loud, s.music), i => s.music = loud[i]);
            Right_(0, "GRAPHICS", new[] { "AUTO", "LOW", "MEDIUM", "HIGH", "ULTRA" }, () => s.quality + 1, i => { s.quality = i - 1; g.quality.Set(s.quality, s.frames); }); Right_(1, "ENGINE", new[] { "OFF", "LOW", "MEDIUM", "LOUD" }, () => Near(loud, s.engine), i => s.engine = loud[i]); Right_(2, "OTHER SOUNDS", new[] { "OFF", "LOW", "MEDIUM", "LOUD" }, () => Near(loud, s.world), i => s.world = loud[i]); Right_(3, "SPEED BLUR", onOff, () => s.blur ? 1 : 0, i => s.blur = i == 1, 262); Right_(4, "HANDLING", new[] { "ARCADE", "EASY", "REAL", "PRO" }, () => s.handling, i => { s.handling = i; g.me.Sim.helpers = g.Mine; }); var rates = new List<int> { 30, 60 }; int best = Quality.Best; if (best >= 85) rates.Add(90); if (best >= 110) rates.Add(best); Right_(5, "PICTURES A SECOND", rates.ConvertAll(r => r.ToString()).ToArray(), () => { int at = 1; for (int i = 0; i < rates.Count; i++) if (rates[i] <= s.frames) at = i; return at; }, i => { s.frames = rates[i]; g.quality.Set(s.quality, s.frames); }, 262); Right_(5, "FPS METER", onOff, () => s.meter ? 1 : 0, i => s.meter = i == 1, 262, 278); Right_(3, "VIBRATION", onOff, () => s.vibration ? 1 : 0, i => { s.vibration = i == 1; g.Buzz(30); }, 262, 278);
            Ui.Button(p, "DONE", BL, BL, 48, 30, 220, 66, () => { s.Keep(); if (back == "Pause") g.hud.Fresh(); Open(back); }, true, 32); Ui.Label(p, "Apex Drive " + Application.version + "    Credits and licences: README of the project", 16, Ui.Muted, BR, -48, 34, 600, 30, TextAnchor.LowerRight, Ui.Face.Text, BR);
        }
        static int Near(float[] all, float v) { int b = 0; for (int i = 1; i < all.Length; i++) if (Mathf.Abs(all[i] - v) < Mathf.Abs(all[b] - v)) b = i; return b; }

        void PausePage()
        {
            var p = Page("Pause"); Ui.Label(p, "PAUSED", 84, Ui.Text, M, 0, 190, 500, 90, TextAnchor.MiddleCenter, Ui.Face.Title); Ui.Button(p, "GO ON", M, M, 0, 82, 360, 82, () => g.Pause(false), true, 40); Ui.Button(p, "START AGAIN", M, M, 0, 0, 360, 62, () => { g.Pause(false); g.Begin(g.mode); }, false, 27); Ui.Button(p, "SETTINGS", M, M, -92, -72, 176, 62, () => Open("Settings"), false, 25); Ui.Button(p, "SENSITIVITY", M, M, 92, -72, 176, 62, FineOpen, false, 25); var stop = Ui.Button(p, "END RACE", M, M, 0, -144, 360, 62, () => { g.Pause(false); g.ToMenu(); }, false, 27); refresh.Add(() => stop.Say(g.mode == Mode.Race ? "END RACE" : "MENU"));
        }

        void ResultPage()
        {
            var p = Page("Result"); Side(p, 700); resultTitle = Ui.Label(p, "WINNER", 92, Ui.Accent, TL, 48, -26, 500, 100, TextAnchor.UpperLeft, Ui.Face.Title, TL); resultSub = Ui.Label(p, "", 25, Ui.Text, TL, 52, -132, 480, 120, TextAnchor.UpperLeft, Ui.Face.Text, TL); resultSub.lineSpacing = 1.15f; resultGoals = Ui.Box(p, "Goals", TL, TL, 52, -282, 440, 120); resultRows = Ui.Box(p, "Rows", TR, TR, -48, -84, 520, 600); again = Ui.Button(p, "RACE AGAIN", BL, BL, 48, 116, 330, 84, () => { if (g.season.on) Open("Season"); else g.Begin(Mode.Race); }, true, 38); Ui.Button(p, "MENU", BL, BL, 48, 40, 330, 62, () => g.ToMenu(), false, 27); machine = Ui.Label(p, "", 17, Ui.Muted, BR, -48, 14, 760, 48, TextAnchor.LowerRight, Ui.Face.Text, BR);
        }

        public void Result(int reward)
        {
            Open("Result"); again.Say(g.season.on ? "POINTS" : "RACE AGAIN"); var me = g.me; int place = me.place; resultTitle.text = place == 1 ? "WINNER" : Ui.Place(place); resultTitle.color = place == 1 ? Ui.Accent : Ui.Text; machine.text = g.save.meter ? g.quality.Race : ""; parts.Clear(); age = 0; counted = -1; prize = reward; int from = g.goals.from; before = (from > place ? "Started " + Ui.Place(from) + ", won " + (from - place) + (from - place == 1 ? " place" : " places") : "Started " + Ui.Place(from)) + "\nRace time  " + Ui.Clock(me.raceTime) + "     Best lap  " + Ui.Clock(me.bestLap) + "\nPrize  <color=#ffd21e>"; after = "</color>\nOvertakes  " + g.rewards.passes + "     Fast corners  " + g.rewards.bends; foreach (Transform t in resultGoals) Destroy(t.gameObject); int won = 0; for (int i = 0; i < g.goals.all.Count; i++) { var a = g.goals.all[i]; Goals.Star(resultGoals, TL, 14, -18 - i * 38, 30, false); if (a.won) Later(Goals.Star(resultGoals, TL, 14, -18 - i * 38, 30, true), .7f + won++ * .32f, true, true); Ui.Label(resultGoals, a.word, 23, a.won ? Ui.Text : new Color(.8f, .83f, .85f), TL, 40, -18 - i * 38, 400, 34, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); } foreach (Transform t in resultRows) Destroy(t.gameObject); int n = g.order.Count; float h = Mathf.Min(48, 560f / n);
            for (int i = 0; i < n; i++)
            {
                var c = g.order[i]; bool mine = c == me; var r = Ui.Box(resultRows, "Row", TL, TL, 0, -i * h, 520, h - 5); Later(r, .15f + i * .045f); Ui.Panel(r, mine ? Ui.Accent : Ui.Glass, 7, 6); var ink = mine ? Ui.OnAccent : Ui.Text; Ui.Label(r, (i + 1).ToString(), 23, mine ? ink : Ui.Muted, L, 30, 0, 40, 30); var tone = Ui.Box(r, "Team", L, M, 58, 0, 6, h - 20); Ui.Panel(tone, mine ? Ui.OnAccent : Hud.TeamColor(c.team), 2, 3); Ui.Label(r, c.driver, 24, ink, L, 76, 0, 200, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L);
                float time = g.Total(c); Ui.Label(r, i == 0 ? Ui.Clock(time) : "+" + (time - g.Total(g.order[0])).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), 22, ink, R, -22, 0, 200, 30, TextAnchor.MiddleRight, Ui.Face.Text, R);
            }
        }
    }

    /// <summary>Turns the car in the menu with a finger.</summary>
    public sealed class TurnPad : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public CameraRig rig; public void OnPointerDown(PointerEventData e) { } public void OnDrag(PointerEventData e) { float k = 220f / Mathf.Max(1, Screen.height); rig.turning = false; rig.turn += e.delta.x * k; rig.high = Mathf.Clamp(rig.high - e.delta.y * k * .4f, 2, 48); }
    }
}
