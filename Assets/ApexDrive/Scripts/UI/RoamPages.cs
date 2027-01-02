using System;
using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    // What opens from the buttons of the open world: CARS, SHOW and CHAT come in from the right and leave the car to be seen; the map covers the picture.
    public sealed partial class RoamHud
    {
        enum Page { None, Cars, Show, Chat, Map, Life }
        Page open; RectTransform drawer, carsPage, showPage, chatPage, mapPage, lifePage; Text drawerTitle, drawerNote; float drawn; const float DrawerWide = 540;

        void Pages(Transform canvas)
        {
            var room = Ui.Fill(canvas, "Open world pages"); room.gameObject.AddComponent<SafeArea>(); drawer = Ui.Box(room, "Drawer", TR, TR, 0, 0, DrawerWide, 0); drawer.anchorMin = new Vector2(1, 0); drawer.offsetMin = new Vector2(-DrawerWide, 0); drawer.offsetMax = Vector2.zero; Ui.Alone(drawer, true); var face = Ui.Panel(Ui.Fill(drawer, "Face", 0, 0, -400, 0), new Color(.028f, .034f, .044f, .93f), 0, 0, 0, true); face.round = 0; Ui.Panel(Ui.Box(drawer, "Edge", L, L, 0, 0, 4, 720), Ui.Accent, 0);
            drawerTitle = Ui.Label(drawer, "", 46, Ui.Text, TL, 28, -18, 300, 56, TextAnchor.MiddleLeft, Ui.Face.Title, TL); drawerNote = Ui.Label(drawer, "", 19, Ui.Accent, TR, -96, -34, 260, 26, TextAnchor.MiddleRight, Ui.Face.Bold, TR); Shut(drawer);
            carsPage = Ui.Fill(drawer, "Cars", 16, 0, 12, 84); showPage = Ui.Fill(drawer, "Show", 28, 16, 24, 88); chatPage = Ui.Fill(drawer, "Chat", 28, 16, 24, 88); lifePage = Ui.Fill(drawer, "Life", 28, 16, 24, 88); LifeBuild(); CarsBuild(); ShowBuild(); ChatBuild(); MapBuild(room); drawer.gameObject.SetActive(false);
        }
        void Shut(Transform on) { var b = Ui.Box(on, "Close", TR, M, -46, -46, 64, 64); var s = Ui.Ring(b, Ui.Raised, 64); s.raycastTarget = true; Ui.Ring(Ui.Fill(b, "Edge"), new Color(1, 1, 1, .3f), 2); Cross(b, 12, Ui.Text); var t = b.gameObject.AddComponent<Tap>(); t.sound = "back_0"; t.click = () => Close(true); }

        void Drawer(Page p)
        {
            if (g.stage != Stage.Racing || g.Moving) return; if (open == p) { Close(true); return; } open = p; g.busyHands = true; g.input.Free(); bool map = p == Page.Map; drawer.gameObject.SetActive(!map); mapPage.gameObject.SetActive(map); carsPage.gameObject.SetActive(p == Page.Cars); showPage.gameObject.SetActive(p == Page.Show); chatPage.gameObject.SetActive(p == Page.Chat); lifePage.gameObject.SetActive(p == Page.Life); drawerTitle.text = p == Page.Life ? "MY LIFE" : p == Page.Cars ? "CARS" : p == Page.Show ? "MY CAR" : "SAY"; drawerNote.text = "";
            if (p == Page.Life) LifeFresh(); else if (p == Page.Cars) CarsFresh(); else if (p == Page.Show) ShowFresh(); else if (map) { MapFresh(); g.Hold(true); }
        }
        /// <summary>Closes what is open and gives the car back to the hands.</summary>
        void Close(bool say) { quizOpen = false; if (quizPage) quizPage.gameObject.SetActive(false); if (open == Page.None) { if (drawer) drawer.gameObject.SetActive(false); if (mapPage) mapPage.gameObject.SetActive(false); g.busyHands = false; return; } bool map = open == Page.Map; open = Page.None; drawer.gameObject.SetActive(false); mapPage.gameObject.SetActive(false); g.busyHands = false; if (map) g.Hold(false); }
        public bool MapIsOpen => open == Page.Map;
        /// <summary>The back key: true when it has closed something here.</summary>
        public bool Back() { if (g.photo) { g.Photo(false); return true; } if (open == Page.None) return QuizLeave(); Close(true); return true; }
        /// <summary>For tests: opens a page by its name.</summary>
        public void Open(string name) { Close(false); if (Enum.TryParse<Page>(name, out var p) && p != Page.None) Drawer(p); }

        // --- All cars ---------------------------------------------------------------------------------------------------
        sealed class Cell { public int car; public Shape edge, plate; public Text word; public Photo photo; public GameObject lockSign; } readonly List<Cell> cells = new List<Cell>(); int asked = -1; float askedEnd; RectTransform carsAll;
        const int Row = 5, Sheets = 5;
        public static Rect Picture(int car) => new Rect(car % Row / (float)Row, 1 - (car / Row + 1) / (float)Sheets, 1f / Row, 1f / Sheets);
        void CarsBuild()
        {
            var window = Ui.Fill(carsPage, "Window"); window.gameObject.AddComponent<RectMask2D>(); var hit = window.gameObject.AddComponent<Image>(); hit.color = Color.clear; var roll = window.gameObject.AddComponent<ScrollRect>(); const float w = 248, h = 158, gap = 10; int n = Cars.Shelf.Length, rows = (n + 1) / 2; carsAll = Ui.Box(window, "All", TL, TL, 0, 0, w * 2 + gap, rows * (h + gap) + 16); roll.content = carsAll; roll.viewport = window; roll.horizontal = false; roll.movementType = ScrollRect.MovementType.Elastic; roll.elasticity = .08f; roll.decelerationRate = .12f; roll.scrollSensitivity = 30;
            for (int i = 0; i < n; i++)
            {
                int k = Cars.Shelf[n - 1 - i]; var m = Cars.Of(k); var r = Ui.Box(carsAll, m.name, TL, TL, i % 2 * (w + gap), -(i / 2) * (h + gap) - 2, w, h); var c = new Cell { car = k, photo = r.gameObject.AddComponent<Photo>() }; c.photo.picture = Ui.assets.openCars; c.photo.part = Picture(k); c.photo.raycastTarget = true; c.photo.round = 11; var foot = Ui.Box(r, "Foot", BL, BL, 0, 0, w, 46); Ui.Panel(foot, new Color(.02f, .025f, .035f, .86f), 11); Ui.Label(foot, m.name, 21, Ui.Text, L, 12, 8, 190, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, L); c.word = Ui.Label(foot, "", 16, Ui.Muted, L, 12, -12, 226, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, L);
                var plate = Ui.Box(r, "Class", TR, TR, -8, -8, 32, 30); c.plate = Ui.Panel(plate, m.Class == "S" ? Ui.Violet : m.Class == "A" ? Ui.Red : m.Class == "B" ? Ui.Accent : m.Class == "C" ? Ui.Green : Ui.Muted, 7, 4); Ui.Label(Ui.Fill(plate, "Letter"), m.Class, 22, Ui.OnAccent, TextAnchor.MiddleCenter, Ui.Face.Title); if (m.rough > 0) { var four = Ui.Box(r, "Four", TL, TL, 8, -8, 92, 26); Ui.Panel(four, new Color(.05f, .30f, .14f, .92f), 7, 4); Ui.Label(Ui.Fill(four, "Word"), "4X4 OFFROAD", 13, Color.white, TextAnchor.MiddleCenter, Ui.Face.Bold); } c.edge = Ui.Panel(Ui.Fill(r, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .28f), 12, 0, 3); r.gameObject.AddComponent<Tap>().click = () => Take(k); cells.Add(c);
            }
        }
        void Take(int k)
        {
            var s = g.save; if (s.Has(k)) { asked = -1; if (g.Car != k) g.Swap(k); CarsFresh(); return; } int price = Cars.Of(k).price; if (s.credits < price) { asked = k; askedEnd = Time.unscaledTime + 2.5f; g.sounds.Play("back_0", .6f); CarsFresh(); return; }
            if (asked != k || Time.unscaledTime > askedEnd) { asked = k; askedEnd = Time.unscaledTime + 4; CarsFresh(); return; } s.credits -= price; s.bought[k] = true; s.Keep(); g.sounds.Play("cash_0", .8f); asked = -1; g.Swap(k); CarsFresh();
        }
        void CarsFresh()
        {
            var s = g.save; drawerNote.text = s.credits.ToString("N0", C) + " COINS"; foreach (var c in cells) { bool mine = g.Car == c.car, has = s.Has(c.car); int price = Cars.Of(c.car).price; bool ask = asked == c.car; c.edge.Tone(mine ? Ui.Accent : ask ? Ui.Green : new Color(1, 1, 1, .28f)); c.photo.color = has ? Color.white : new Color(.55f, .57f, .6f); c.word.text = mine ? "YOU DRIVE THIS" : has ? "TAP TO DRIVE" : ask ? s.credits >= price ? "TAP AGAIN TO BUY" : (price - s.credits).ToString("N0", C) + " COINS MISSING" : price.ToString("N0", C) + " COINS"; c.word.color = mine ? Ui.Accent : has ? Ui.Green : ask ? s.credits >= price ? Ui.Green : Ui.Red : Ui.Muted; }
        }

        // --- Doors, lamps and what else one can show ------------------------------------------------------------------------
        readonly List<Action> showFresh = new List<Action>(); RectTransform partsRow, skyRow; Text partsNote;
        RectTransform Choice(Transform to, string title, string[] names, float y, Func<int> get, Action<int> set, int size = 21, float h = 50)
        {
            const float w = DrawerWide - 52, gap = 7; var r = Ui.Box(to, title, TL, TL, 0, y, w, h + 26); Ui.Label(r, title, 17, Ui.Muted, TL, 2, 0, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); float each = (w - gap * (names.Length - 1)) / names.Length; var all = new Tap[names.Length]; for (int i = 0; i < names.Length; i++) { int k = i; all[i] = Ui.Button(r, names[i], TL, TL, i * (each + gap), -24, each, h, () => { set(k); ShowFresh(); }, false, size); } showFresh.Add(() => { int k = get(); for (int i = 0; i < all.Length; i++) all[i].Strong(i == k); }); return r;
        }
        void ShowBuild()
        {
            // Each of the three opens and closes by itself; ALL does it for all of them.
            var p = showPage; const float w = DrawerWide - 52; partsRow = Ui.Box(p, "Parts", TL, TL, 0, 0, w, 84); Ui.Label(partsRow, "OPEN", 17, Ui.Muted, TL, 2, 0, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); string[] n = { "DOORS", "HOOD", "TAILGATE", "ALL" }; for (int i = 0; i < 4; i++)
            {
                int k = i; float each = (w - 21) / 4; var t = Ui.Button(partsRow, n[i], TL, TL, i * (each + 7), -24, each, 58, null, false, 21); t.click = () => { ref var s = ref g.me.show; if (k == 0) s.Doors = !s.Doors; else if (k == 1) s.Bonnet = !s.Bonnet; else if (k == 2) s.Tail = !s.Tail; else { bool on = !(s.Doors && s.Bonnet && s.Tail); s.Doors = s.Bonnet = s.Tail = on; } g.sounds.Play("door_0", .6f, k == 0 ? 1 : .9f); ShowFresh(); }; showFresh.Add(() => { var s = g.me.show; t.Strong(k == 0 ? s.Doors : k == 1 ? s.Bonnet : k == 2 ? s.Tail : s.Doors && s.Bonnet && s.Tail); });
            }
            partsNote = Ui.Label(p, "The doors of this car do not open.\nUrus and G 65 can open doors, hood and tailgate.", 18, Ui.Muted, TL, 2, -4, w, 60, TextAnchor.UpperLeft, Ui.Face.Text, TL);
            Choice(p, "HEADLIGHTS", new[] { "AUTO", "OFF", "LOW", "HIGH" }, -94, () => g.me.show.Lights, i => { g.me.show.Lights = i; g.sounds.Play("click_0", .6f); }); Choice(p, "HAZARDS", new[] { "OFF", "ON" }, -180, () => g.me.show.Hazards ? 1 : 0, i => g.me.show.Hazards = i == 1).sizeDelta = new Vector2(240, 76); 
            var glow = Ui.Box(p, "Glow", TL, TL, 0, -266, w, 80); Ui.Label(glow, "NEON UNDER THE CAR", 17, Ui.Muted, TL, 2, 0, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); for (int i = 0; i < Lamps.Glows.Length; i++)
            {
                int k = i; float each = (w - 7 * 7) / 8; var r = Ui.Box(glow, "Glow " + i, TL, TL, i * (each + 7), -24, each, 50); var edge = Ui.Panel(r, Ui.Line, 9, 4, 0, true); var c = Lamps.Glows[i]; Ui.Panel(Ui.Fill(r, "Tone", 4, 4, 4, 4), i == 0 ? new Color(.1f, .11f, .13f) : new Color(Mathf.Max(c.r, .12f), Mathf.Max(c.g, .12f), Mathf.Max(c.b, .12f)), 7, 3); if (i == 0) Ui.Label(Ui.Fill(r, "Word"), "OFF", 17, Ui.Muted); r.gameObject.AddComponent<Tap>().click = () => { g.me.show.Glow = k; ShowFresh(); }; showFresh.Add(() => edge.Tone(g.me.show.Glow == k ? Ui.Accent : Ui.Line));
            }
            Choice(p, "ENGINE", new[] { "ON", "OFF" }, -352, () => g.me.show.EngineOff ? 1 : 0, i => { g.me.show.EngineOff = i == 1; g.sounds.Play(i == 1 ? "back_0" : "door_0", .4f); }); skyRow = Choice(p, "SKY", new[] { "DAY", "SUNSET", "SUNRISE", "NIGHT", "RAIN" }, -438, () => g.save.openSky, i => g.OpenSky(i), 18); Ui.Button(p, "PHOTO MODE", BL, BL, 0, 0, w, 64, () => { Close(false); g.Photo(true); }, true, 30);
        }
        void ShowFresh() { bool parts = CarParts.Has(Cars.Of(g.Car).id); partsRow.gameObject.SetActive(parts); partsNote.gameObject.SetActive(!parts); skyRow.gameObject.SetActive(!g.OpenRoom); foreach (var f in showFresh) f(); }
        bool wasOff; void ShowStep() { if (wasOff != g.me.show.EngineOff) { wasOff = g.me.show.EngineOff; ShowFresh(); } }

        // --- A few words -----------------------------------------------------------------------------------------------------
        void ChatBuild() { const float w = DrawerWide - 52; for (int i = 0; i < Plains.Phrases.Length; i++) { int k = i; Ui.Button(chatPage, Plains.Phrases[i], TL, TL, 0, -i * 78, w, 68, () => { g.openOnline.Say(k); Close(false); }, i == 0, 28); } Ui.Label(chatPage, "Everybody in this world can read it.", 18, Ui.Muted, TL, 2, -Plains.Phrases.Length * 78 - 4, w, 26, TextAnchor.UpperLeft, Ui.Face.Text, TL); }

        // --- The large map -----------------------------------------------------------------------------------------------------
        const float Large = 672; RectTransform sheet, marks, bigOwn, pin; Text pinName, goWord, mapState; Tap go; Vector2 picked; string pickedName; bool isPicked; readonly GameObject[] tabs = new GameObject[4]; readonly Tap[] tabTaps = new Tap[4]; readonly List<Blip> people = new List<Blip>(); RectTransform recordRows, peopleRows; Tap soloTap, withTap; int tab; float turnPin;
        static readonly string[] Tabs = { "PLACES", "MODES", "RECORDS", "PLAYERS" };

        void MapBuild(Transform room)
        {
            mapPage = Ui.Fill(room, "Map"); Ui.Alone(mapPage, true); var back = Ui.Panel(Ui.Fill(mapPage, "Dark", -400, -60, -400, -60), new Color(.02f, .026f, .036f, .97f), 0, 0, 0, true); back.round = 0; sheet = Ui.Box(mapPage, "Sheet", L, L, 24, 0, Large, Large); var photo = sheet.gameObject.AddComponent<Photo>(); photo.picture = Ui.assets.openMap; photo.round = 20; photo.raycastTarget = true; sheet.gameObject.AddComponent<MapTouch>().at = Touched; Ui.Panel(Ui.Fill(sheet, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .35f), 21, 0, 2.5f); marks = Ui.Box(sheet, "Marks", M, M, 0, 0, 10, 10);
            pin = Ui.Box(sheet, "Pin", M, M, 0, 0, 44, 44); Ui.Ring(Ui.Box(pin, "Edge", M, M, 0, 0, 46, 46), new Color(0, 0, 0, .7f), 9); Ui.Ring(Ui.Box(pin, "Ring", M, M, 0, 0, 42, 42), Ui.Accent, 5); Ui.Ring(Ui.Box(pin, "Point", M, M, 0, 0, 10, 10), Ui.Accent, 10); pin.gameObject.SetActive(false); bigOwn = Nose(sheet, 1.35f);
            var right = Ui.Fill(mapPage, "Right", 24 + Large + 28, 24, 28, 24); var title = Ui.Label(right, "OPEN WORLD", 44, Ui.Text, TL, 0, 2, 340, 52, TextAnchor.MiddleLeft, Ui.Face.Title, TL); mapState = Ui.Label(right, "", 19, Ui.Muted, TL, 2, -50, 340, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); Shut(mapPage);
            var bar = Ui.Box(right, "Tabs", TL, TL, 0, -88, 0, 52); bar.anchorMax = new Vector2(1, 1); bar.offsetMax = new Vector2(0, bar.offsetMax.y); for (int i = 0; i < 4; i++) { int k = i; var t = tabTaps[i] = Ui.Button(bar, Tabs[i], BL, BL, 0, 0, 10, 52, () => Tab(k), false, 19); var r = (RectTransform)t.transform; r.anchorMin = new Vector2(i / 4f, 0); r.anchorMax = new Vector2((i + 1) / 4f, 1); r.offsetMin = new Vector2(i == 0 ? 0 : 3, 0); r.offsetMax = new Vector2(i == 3 ? 0 : -3, 0); var b = Ui.Fill(right, Tabs[i], 0, 100, 0, 152); tabs[i] = b.gameObject; }
            // MODES: straight from here into everything else.
            var m = tabs[1].transform; Ui.Label(m, "OPEN WORLD", 17, Ui.Muted, TL, 2, 0, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); soloTap = Half(m, "SOLO", 0, -24, 58, () => { g.OpenWith(false); MapFresh(); }); withTap = Half(m, "ONLINE  50 PLAYERS", 1, -24, 58, () => { g.OpenWith(true); MapFresh(); }); Ui.Label(m, "GO STRAIGHT TO", 17, Ui.Muted, TL, 2, -98, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL);
            Mode_(m, 0, "HARBOUR CIRCUIT", "A race against rivals", Ui.assets.tracks[0].photo, () => Leave(() => g.Go(Mode.Race, 0))); Mode_(m, 1, "VALLEY CIRCUIT", "A race against rivals", Ui.assets.tracks[Mathf.Min(1, Ui.assets.tracks.Length - 1)].photo, () => Leave(() => g.Go(Mode.Race, 1))); Mode_(m, 2, "ENDLESS ROAD", "Traffic, near misses, records", Ui.assets.endless, () => Leave(() => g.Go(Mode.Endless))); Mode_(m, 3, "ONLINE QUICK RACE", "Real people, up to 12", null, () => Leave(g.GoQuick));
            PlacesPage(); recordRows = Ui.Fill(tabs[2].transform, "Rows"); peopleRows = Ui.Fill(tabs[3].transform, "Rows");
            go = Ui.Button(right, "", BL, BL, 0, 0, 0, 84, Depart, true, 30); var gr = (RectTransform)go.transform; gr.anchorMax = new Vector2(.64f, 0); gr.offsetMin = Vector2.zero; gr.offsetMax = new Vector2(-5, 84); lead = Ui.Button(right, "SHOW THE WAY", BL, BL, 0, 0, 0, 84, Led, false, 22); gr = (RectTransform)lead.transform; gr.anchorMin = new Vector2(.64f, 0); gr.anchorMax = new Vector2(1, 0); gr.offsetMin = new Vector2(5, 0); gr.offsetMax = new Vector2(0, 84); mapPage.gameObject.SetActive(false);
        }
        static Tap Half(Transform to, string word, int col, float y, float h, Action click, int size = 22) { var t = Ui.Button(to, word, TL, TL, 0, y, 10, h, click, false, size); var r = (RectTransform)t.transform; r.anchorMin = new Vector2(col * .5f, 1); r.anchorMax = new Vector2(col * .5f + .5f, 1); r.offsetMin = new Vector2(col == 0 ? 0 : 5, y - h); r.offsetMax = new Vector2(col == 0 ? -5 : 0, y); return t; }
        void Mode_(Transform to, int i, string name, string note, Texture photo, Action click)
        {
            float y = -122 - i / 2 * 146; const float h = 136; var r = Ui.Box(to, name, TL, TL, 0, y, 10, h); r.anchorMin = new Vector2(i % 2 * .5f, 1); r.anchorMax = new Vector2(i % 2 * .5f + .5f, 1); r.offsetMin = new Vector2(i % 2 == 0 ? 0 : 5, y - h); r.offsetMax = new Vector2(i % 2 == 0 ? -5 : 0, y); if (photo) { var p = r.gameObject.AddComponent<Photo>(); p.picture = photo; p.raycastTarget = true; p.round = 12; } else { Ui.Panel(r, new Color(.10f, .16f, .30f, 1), 12, 0, 0, true).low = new Color(.4f, .35f, .55f); var a = Ui.Label(r, "2-12", 56, new Color(1, 1, 1, .9f), T, 0, -46, 200, 60, TextAnchor.MiddleCenter, Ui.Face.Title); }
            var foot = Ui.Fill(r, "Foot"); foot.anchorMax = new Vector2(1, 0); foot.offsetMax = new Vector2(0, 50); Ui.Panel(foot, new Color(.02f, .025f, .035f, .86f), 12); Ui.Label(foot, name, 22, Ui.Accent, L, 12, 9, 230, 26, TextAnchor.MiddleLeft, Ui.Face.Title, L); Ui.Label(foot, note, 15, Ui.Text, L, 12, -12, 230, 20, TextAnchor.MiddleLeft, Ui.Face.Text, L); Ui.Panel(Ui.Fill(r, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .3f), 13, 0, 2); r.gameObject.AddComponent<Tap>().click = click;
        }
        void Leave(Action where_) { Close(false); where_(); }

        /// <summary>Places and names on the large map and the buttons for them, once for each visit.</summary>
        void Marks()
        {
            foreach (Transform t in marks) Destroy(t.gameObject); foreach (Transform t in zoneRows) Destroy(t.gameObject); people.Clear(); var m = g.map; if (m == null) return; void Put(int kind, Color c, float x, float z, float k) { var r = Ui.Box(marks, "Mark", M, M, x / Wide * Large * .5f, z / Wide * Large * .5f, 4, 4); Mark(r, kind, c, k); }
            foreach (var t in m.traps) Put(0, Trap, t.x, t.z, 8); foreach (var t in m.ramps) Put(1, Ramp, t.x, t.z, 10); foreach (var d in m.drifts) { var c = Middle(d); Put(2, Slide, c.x, c.y, 11); }
            for (int i = 0; i < m.zones.Count; i++)
            {
                var z = m.zones[i]; int k = i; var r = Ui.Box(marks, z.name, M, B, z.x / Wide * Large * .5f, z.z / Wide * Large * .5f + 7, 100, 22); var name = Ui.Label(Ui.Fill(r, "Word"), z.name, 14, Ui.Text); r.sizeDelta = new Vector2(name.preferredWidth + 16, 22); var back = Ui.Fill(r, "Back"); back.SetAsFirstSibling(); Ui.Panel(back, new Color(.02f, .04f, .07f, .82f), 6, 3); Mark(Ui.Box(r, "Point", B, M, 0, -7, 4, 4), 3, Place, 9);
                Half(zoneRows, z.name, i % 2, -(i / 2) * 51, 45, () => Pick(new Vector2(z.x, z.z), z.name), 20);
            }
            float y = -((m.zones.Count + 1) / 2) * 51 - 4; int j = 0; foreach (var (kind, tone, word) in new[] { (0, Trap, "SPEED TRAP"), (1, Ramp, "JUMP"), (2, Slide, "DRIFT ZONE") }) { var r = Ui.Box(zoneRows, word, TL, L, 12 + j++ * 150, y - 12, 4, 4); Mark(r, kind, tone, 10); Ui.Label(r, word, 16, Ui.Muted, M, 14, 0, 120, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L); } Ui.Label(zoneRows, "Or tap any spot on the map and go there.", 17, Ui.Muted, TL, 2, y - 26, 400, 24, TextAnchor.UpperLeft, Ui.Face.Text, TL);
        }
        void Touched(Vector2 at) { var w = at / (Large * .5f) * Wide; if (Mathf.Abs(w.x) > OpenMap.Half - 24 || Mathf.Abs(w.y) > OpenMap.Half - 24) return; if (SpotAt(w, out var spot, out var called)) { Pick(spot, called); return; } foreach (var z in g.map.zones) if ((new Vector2(z.x, z.z) - w).sqrMagnitude < 42 * 42) { Pick(new Vector2(z.x, z.z), z.name); return; } if (g.OpenRoom) foreach (var o in g.openOnline.others.Values) if (o.Known && (o.At - w).sqrMagnitude < 34 * 34) { Pick(o.At, o.who.who.name); return; } Pick(w, null); }
        void Pick(Vector2 at, string name) { picked = at; pickedName = name; isPicked = true; pin.anchoredPosition = at / Wide * Large * .5f; pin.gameObject.SetActive(true); if (Ui.sound != null) Ui.sound("click_0"); Way(); }
        void Way() { go.Say(isPicked ? "GO TO " + (pickedName ?? "THIS SPOT") : "TAP A PLACE"); go.Strong(isPicked); go.off = !isPicked; lead.Say(isPicked ? "SHOW THE WAY" : g.guide != null ? "END THE WAY" : "SHOW THE WAY"); lead.off = !isPicked && g.guide == null; }
        /// <summary>A line on the road to the picked place, to drive there oneself.</summary>
        void Led() { if (!isPicked) { g.Guide(null, null); Way(); return; } var at = picked; string name = pickedName; Close(false); isPicked = false; if (g.life != null && g.life.job != Job.None) g.life.Stop(); g.Guide(new Vector3(at.x, g.map.Height(at.x, at.y), at.y), name ?? "MARKED SPOT"); }
        Tap lead;
        void Depart() { if (!isPicked) return; var at = picked; float? way = null; foreach (var z in g.map.zones) if (z.name == pickedName) way = z.way; Close(false); isPicked = false; g.Travel(new Vector3(at.x, g.map.Height(at.x, at.y), at.y), way); }
        void Tab(int k) { tab = k; for (int i = 0; i < 4; i++) { tabs[i].SetActive(i == k); tabTaps[i].Strong(i == k); } if (k == 2) Records(); if (k == 3) PeopleList(); }

        void MapFresh() { SpotsFresh(); isPicked = false; pin.gameObject.SetActive(false); Way(); Tab(tab == 3 && !g.OpenRoom ? 0 : tab); soloTap.Strong(!g.OpenRoom); withTap.Strong(g.OpenRoom); MapStep(); }
        float mapSlow;
        void MapStep()
        {
            var p = g.Here; WayOnLarge(); bigOwn.anchoredPosition = new Vector2(p.x, p.z) / Wide * Large * .5f; bigOwn.localRotation = Quaternion.Euler(0, 0, -g.HereWay * Mathf.Rad2Deg); turnPin += Time.unscaledDeltaTime; pin.localScale = Vector3.one * (1 + .1f * Mathf.Sin(turnPin * 6)); int n = 0; if (g.OpenRoom) foreach (var o in g.openOnline.others.Values) { if (!o.Known) continue; while (people.Count <= n) { var r = Ui.Box(marks, "Person", M, M, 0, 0, 4, 4); var b = new Blip { r = r }; Mark(r, 3, People, 10); b.name = Ui.Label(r, "", 13, People, M, 9, 0, 100, 18, TextAnchor.MiddleLeft, Ui.Face.Bold, L); people.Add(b); } var q = people[n++]; q.r.gameObject.SetActive(true); q.r.anchoredPosition = o.At / Wide * Large * .5f; if (q.name.text != o.who.who.name) q.name.text = o.who.who.name; } for (int i = n; i < people.Count; i++) people[i].r.gameObject.SetActive(false);
            mapSlow -= Time.unscaledDeltaTime; if (mapSlow > 0) return; mapSlow = .5f; var s = g.openOnline.State(out var tone); mapState.text = s == "SOLO" ? "SOLO    " + g.save.credits.ToString("N0", C) + " COINS" : s; mapState.color = tone; if (tab == 3) PeopleList();
        }
        void Table(RectTransform on, List<(string head, string a, string b, Color tone, Action click)> rows, float h)
        {
            foreach (Transform t in on) Destroy(t.gameObject); float y = 0; foreach (var (head, a, b, tone, click) in rows) { if (head != null) { Ui.Label(on, head, 17, Ui.Muted, TL, 2, y, 300, 24, TextAnchor.UpperLeft, Ui.Face.Bold, TL); y -= 26; continue; } var r = Ui.Box(on, a, TL, TL, 0, y, 0, h - 4); r.anchorMax = new Vector2(1, 1); r.offsetMax = new Vector2(0, r.offsetMax.y); Ui.Panel(r, Ui.Glass, 7, 4, 0, click != null); Ui.Panel(Ui.Box(r, "Tag", L, L, 8, 0, 4, h - 14), tone, 2, 2); Ui.Label(r, a, 18, Ui.Text, L, 22, 0, 240, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, L); Ui.Label(r, b, 18, b == "-" ? Ui.Muted : Ui.Accent, R, -14, 0, 180, 24, TextAnchor.MiddleRight, Ui.Face.Bold, R); if (click != null) r.gameObject.AddComponent<Tap>().click = click; y -= h; }
        }
        void Records()
        {
            var s = g.save; var m = g.map; var rows = new List<(string, string, string, Color, Action)> { ("SPEED TRAPS", null, null, default, null) }; float u = s.km ? 1 : .62137f, f = s.km ? 1 : 3.28084f; for (int i = 0; i < m.traps.Count; i++) { var t = m.traps[i]; rows.Add((null, t.name, s.openFast[i] > 0 ? Mathf.RoundToInt(s.openFast[i] * u) + (s.km ? " KM/H" : " MPH") : "-", Trap, () => Pick(new Vector2(t.x, t.z), t.name))); } rows.Add(("BEST JUMP", null, null, default, null)); int best = -1; for (int i = 0; i < m.ramps.Count; i++) if (s.openFar[i] > 0 && (best < 0 || s.openFar[i] > s.openFar[best])) best = i; rows.Add((null, best < 0 ? "NO JUMP YET" : "RAMP " + (best + 1), best < 0 ? "-" : (s.openFar[best] * f).ToString("0.0", C) + (s.km ? " M" : " FT"), Ramp, best < 0 ? null : (Action)(() => Pick(new Vector2(m.ramps[best].x, m.ramps[best].z), "RAMP " + (best + 1)))));
            rows.Add(("DRIFT ZONES", null, null, default, null)); for (int i = 0; i < m.drifts.Count; i++) { var d = m.drifts[i]; var c = Middle(d); rows.Add((null, d.name, s.openSlide[i] > 0 ? Mathf.RoundToInt(s.openSlide[i]).ToString("N0", C) : "-", Slide, () => Pick(c, d.name))); } Table(recordRows, rows, 32);
        }
        void PeopleList()
        {
            var rows = new List<(string, string, string, Color, Action)>(); if (!g.OpenRoom) rows.Add(("PRESS MODES, THEN ONLINE, TO MEET REAL PEOPLE HERE", null, null, default, null)); else if (g.openOnline.others.Count == 0) rows.Add((g.openOnline.inside ? "NOBODY ELSE IS HERE JUST NOW" : g.openOnline.State(out _), null, null, default, null));
            else { var me = new Vector2(g.Here.x, g.Here.z); var all = new List<OpenOnline.Other>(g.openOnline.others.Values); all.Sort((a, b) => (a.At - me).sqrMagnitude.CompareTo((b.At - me).sqrMagnitude)); rows.Add(("TAP A NAME TO GO THERE", null, null, default, null)); for (int i = 0; i < all.Count && i < 11; i++) { var o = all[i]; float d = (o.At - me).magnitude * (g.save.km ? 1 : 3.28084f); rows.Add((null, o.who.who.name + "   " + Cars.Of(o.who.who.car < Cars.All.Length ? o.who.who.car : 0).name, o.Known ? Mathf.RoundToInt(d) + (g.save.km ? " M" : " FT") : "-", People, () => Pick(o.At, o.who.who.name))); } if (all.Count > 11) rows.Add(("AND " + (all.Count - 11) + " MORE", null, null, default, null)); } Table(peopleRows, rows, 34);
        }
    }

    /// <summary>A tap on the large map: where, in units from its middle.</summary>
    public sealed class MapTouch : MonoBehaviour, IPointerClickHandler { public Action<Vector2> at; public void OnPointerClick(PointerEventData e) { var r = (RectTransform)transform; if (RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out var p)) at?.Invoke(p - r.rect.center); } }
}
