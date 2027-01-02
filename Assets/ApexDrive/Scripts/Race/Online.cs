using System;
using System.Collections;
using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// Races against other people. The own car is driven here, as in the race alone, and is told to the server thirty times
    /// a second; the others are shown by NetCar. Lights, laps, places and times are the server's.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class Online : MonoBehaviour
    {
        public Game g; public readonly NetClient net = new NetClient(); public readonly Dictionary<byte, NetCar> others = new Dictionary<byte, NetCar>();
        /// <summary>The race on the screen is one with other people.</summary>
        public bool racing;
        /// <summary>A race has been called and the picture is just going dark for it.</summary>
        public bool called; public RaceInfo race { get; private set; } public string note = ""; public Action Fresh; public readonly List<(ushort who, byte phrase, float until)> words = new List<(ushort, byte, float)>();
        double lag; bool lagGood, askPlace; float nextSend, away; int homeSky = -1, leftEarly; DateTime left; uint mark; bool rewarded; public int reward { get; private set; }

        public static Online Make(Game g)
        {
            var o = new GameObject("Online").AddComponent<Online>(); o.g = g; o.mark = Wire.Mark(Array.ConvertAll(g.assets.tracks, t => t.circuit.bytes)); NameTags.Make(g); WaitSign.Make(g); var n = o.net;
            n.Changed += () => { if (o.racing && n.link == Link.Off) o.Broken(); else if (o.racing && n.link == Link.On && n.race == null) { o.Broken(); o.note = Why(Refusal.Away); } o.Fresh?.Invoke(); }; n.RoomChanged += r => { if (r == null && o.racing) o.Broken(); o.Fresh?.Invoke(); }; n.Refused += why => { o.note = Why(why); o.Fresh?.Invoke(); };
            n.RaceStarts += r => { o.race = r; o.note = ""; o.reward = 0; o.rewarded = false; o.others.Clear(); o.called = true; o.Fresh?.Invoke(); g.BeginOnline(r); }; n.CarMoved += o.Moved; n.Resumed += o.PutWhere; n.CarFinished += o.Through; n.ResultReady += o.Results; n.Said += (who, p) => { o.words.RemoveAll(w => w.who == who); o.words.Add((who, p, Time.unscaledTime + 4)); g.sounds.Play("pop_0", .4f); o.Fresh?.Invoke(); }; n.LoginCame += o.LoggedIn; n.Changed += o.Look; o.cloud = new Cloud(o, g); Faces.Begin(o); return o;
        }

        // --- Who one is ------------------------------------------------------------------------------------------
        const string TokenKey = "apex-online-token", NameKey = "apex-online-name";
        /// <summary>A secret that this phone makes up once. The server knows its driver by it.</summary>
        static byte[] Token() { try { var t = Convert.FromBase64String(PlayerPrefs.GetString(TokenKey, "")); if (t.Length == 16) return t; } catch (FormatException) { } var n = new byte[16]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(n); PlayerPrefs.SetString(TokenKey, Convert.ToBase64String(n)); PlayerPrefs.Save(); return n; }
        public string Name { get { var s = PlayerPrefs.GetString(NameKey, ""); return s != "" ? Wire.CleanName(s) : "RACER " + (100 + Wire.Mark(Token()) % 900); } set { PlayerPrefs.SetString(NameKey, Wire.CleanName(value)); PlayerPrefs.Save(); net.SetProfile(Who); Fresh?.Invoke(); } }
        Profile Who => new Profile { name = Name, car = (byte)g.Driven, paint = (byte)g.save.Coat(g.Driven) };   // in the open world the others see the car of his work
        /// <summary>Somebody may have come back from the show room with another car.</summary>
        public void Tell() => net.SetProfile(Who);
        /// <summary>The server that everybody meets on. It comes with the game (Resources/server.txt); nobody has to type it.</summary>
        public string Address => Other ?? (address ??= Built()); string address;
        /// <summary>Only for the tests: the server that runs beside them.</summary>
        public static string Other;
        static string Built() {
#if APEX_PHONE_TEST
            return "10.0.2.2";   // the computer that the emulator runs on
#else
            var t = Resources.Load<TextAsset>("server"); if (t) foreach (var l in t.text.Split('\n')) { var s = l.Trim(); if (s != "" && s[0] != '#') return s; } return "";
#endif
        }
        static string Why(Refusal r) => r switch { Refusal.OldGame => "PLEASE UPDATE THE GAME", Refusal.OldServer => "THE SERVER IS TOO OLD FOR THIS GAME", Refusal.OtherCircuit => "GAME AND SERVER ARE NOT THE SAME VERSION", Refusal.Full => "THE SERVER IS FULL", Refusal.NoSuchRoom => "NO ROOM WITH THIS CODE", Refusal.RoomFull => "THIS ROOM IS FULL", Refusal.TooFast => "WAIT A MOMENT, THEN TRY AGAIN", Refusal.ReplacedByOtherPhone => "PLAYING ON ANOTHER PHONE NOW", Refusal.Idle => "YOU DID NOT DRIVE, SO YOUR PLACE WENT TO SOMEBODY ELSE", Refusal.Closing => "THE SERVER IS CLOSING", Refusal.Away => "YOU WERE AWAY FOR TOO LONG", _ => "" };

        // --- Login with Telegram ---------------------------------------------------------------------------------
        const string WhoKey = "apex-online-who", PhotoKey = "apex-online-photo"; public Cloud cloud { get; private set; }
        /// <summary>The name in Telegram of who is logged in on this phone, also without a line to the server. Empty: nobody.</summary>
        public string Who_ => PlayerPrefs.GetString(WhoKey, ""); public bool Known => Who_ != "";
        /// <summary>The number of the own photo, 0: none.</summary>
        public uint Photo => uint.TryParse(PlayerPrefs.GetString(PhotoKey, ""), out var n) ? n : 0;
        void Remember(string who, uint photo) { if (Who_ == who && Photo == photo) return; PlayerPrefs.SetString(WhoKey, who); PlayerPrefs.SetString(PhotoKey, photo.ToString()); PlayerPrefs.Save(); if (photo == 0) Faces.Forget(); else Faces.Of(photo); }
        // The server says in a message of its own whose photo is which.
        void Look() { if (net.link == Link.On && net.login.state == LoginState.In && net.photos.ContainsKey(net.id)) Remember(net.login.who, net.PhotoOf(net.id)); }
        /// <summary>The last code that the server gave out, and when it gets too old. It stays good while the game sleeps behind Telegram.</summary>
        public LoginNews asked { get; private set; } float askedEnd, openAt; bool wantsCode; public bool Asking => asked.Link != null && Time.unscaledTime < askedEnd;
        public bool LoggedInAs(out string who) { who = net.login.who; return net.link == Link.On && net.login.state == LoginState.In; }
        /// <summary>Asks for a new code. As soon as it is here, the bot opens in Telegram.</summary>
        public void LogIn() { asked = default; wantsCode = true; net.Login(LoginWish.Begin); }
        public void LogOut() { asked = default; cloud.Last(); net.Login(LoginWish.Out); }
        public void OpenBot() { openAt = 0; if (!Asking) LogIn(); else if (Other == null) Application.OpenURL(asked.Link); }
        void LoggedIn(LoginNews n)
        {
            if (n.state == LoginState.Code) { asked = n; askedEnd = Time.unscaledTime + 290; if (wantsCode) openAt = Time.unscaledTime + 1.6f; wantsCode = false; }
            else if (n.state != LoginState.Out) { if (n.state == LoginState.In && Asking) g.sounds.Play("pop_0", .6f); asked = default; wantsCode = false; openAt = 0; }
            if (n.state == LoginState.Out && Known) Remember("", 0); if (n.state == LoginState.In && !string.IsNullOrEmpty(n.who) && Who_ != n.who) { Remember(n.who, 0); cloud.Again(); }
            // The driver has a name already, from another phone or from Telegram.
            if (n.state == LoginState.In && !string.IsNullOrEmpty(n.name)) Name = n.name; Fresh?.Invoke();
        }

        public void Connect() { if (net.link != Link.Off || Address == "") return; note = ""; net.Connect(Address, Token(), Who, mark); }
        /// <summary>Which page the menu opens with when a race is left.</summary>
        public string Page => net.room != null ? "Lobby" : wanted ? "Online" : "Home"; public bool wanted;
        /// <summary>A quick race is being looked for, or its clock already runs. Meanwhile one may drive alone.</summary>
        public bool Waiting => !racing && net.room != null && net.room.open;
        /// <summary>How long one has been looking for others, as a clock.</summary>
        public string Since { get { int s = looking < 0 ? 0 : (int)(Time.unscaledTime - looking); return s / 60 + ":" + (s % 60).ToString("00"); } } float looking = -1;
        /// <summary>Everybody else has given up this race.</summary>
        public bool Alone => race != null && race.grid.Count > 1 && leftEarly == race.grid.Count - 1;
        public void Leave() { net.Leave(); racing = called = false; }
        /// <summary>The race is no longer on the screen. Who has not driven it to the end leaves the room; the others wait there for the next one.</summary>
        public void Off() { if (!racing) return; racing = false; others.Clear(); Home(); if (net.room != null && net.room.phase == Phase.Racing && !g.me.finished) net.Leave(); }
        void Broken() { note = net.trouble != "" ? net.trouble.ToUpperInvariant() : note; racing = false; others.Clear(); Home(); g.ToMenu(); }
        void Home() { if (homeSky >= 0) { LastBoard = Wire.Board(race.rules.track, g.save.weather); g.Sky(homeSky); } homeSky = -1; }
        /// <summary>The list of best laps that the last race here belongs to (Wire.Board), -1 before the first. The leaderboard opens with it.</summary>
        public int LastBoard { get; private set; } = -1;

        // --- Time ------------------------------------------------------------------------------------------------
        // The physics may do two steps in one picture and none in the next. They count in the time of the game, which is tied softly to that of the server.
        public double Now => Time.timeAsDouble * 1000 + lag; public double FixedNow => Time.fixedTimeAsDouble * 1000 + lag;

        void Update()
        {
            // Two games in two windows of one phone, or a message that has slid over the picture: Android stops a game that is seen but not touched, and
            // the others would wait for it. While there is a line to the server it goes on; who drives alone still finds the game stopped.
            if (Application.isMobilePlatform && Application.runInBackground != (net.link != Link.Off)) Application.runInBackground = net.link != Link.Off;
            net.Poll(); cloud.Step(Time.unscaledDeltaTime); if (openAt > 0 && Time.unscaledTime > openAt) OpenBot(); if (!Waiting || net.room.startsAt > 0 || net.room.phase != Phase.Waiting) looking = -1; else if (looking < 0) looking = Time.unscaledTime; if (words.Count > 0 && words.RemoveAll(w => w.until < Time.unscaledTime) > 0) Fresh?.Invoke(); if (!racing || net.race == null) return;
            double off = net.RaceNow - Now; if (!lagGood || Math.Abs(off) > 150) { lag += off; lagGood = true; } else lag += off * (1 - Math.Exp(-2 * Time.unscaledDeltaTime)); var me = g.me; if (g.stage == Stage.Racing && !me.finished) { float t = (float)(Now / 1000); me.lapTime += t - me.raceTime; me.raceTime = t; }
            Still(); if (askPlace && net.link == Link.On && net.ClockGood) { askPlace = false; net.Back(); } if (net.link != Link.On) { away += Time.unscaledDeltaTime; if (away > .5f && g.stage != Stage.Over) g.hud.Say("NO NETWORK", "Looking for the server", .4f, true, Ui.Red); } else away = 0;
        }

        /// <summary>In a quick race the server gives the place of somebody who does not drive at all to others. Before that the phone says so.</summary>
        void Still()
        {
            if (g.stage != Stage.Racing || g.me.finished || drove || net.room == null || !net.room.open) return; double t = net.RaceNow; if (t > 0 && Math.Abs(g.me.Sim.forward) > 5) { drove = true; return; }
            if (t > Wire.IdleWarn && t < Wire.IdleMost && net.link == Link.On) g.hud.Say("PRESS GAS", "Or you leave this race in " + (int)Math.Ceiling((Wire.IdleMost - t) / 1000) + " seconds", .4f, true, Ui.Red);
        }
        bool drove;

        void FixedUpdate()
        {
            if (!racing || net.race == null || !lagGood) return; nextSend -= Time.fixedDeltaTime; if (nextSend > .0001f) return; var me = g.me; float gap = Often(me) / (float)Wire.Beat; nextSend += gap; if (nextSend < 0) nextSend = gap; if (askPlace) return; var p = me.Body.position; var v = me.Velocity; var s = me.Sim; float at = s.s; s.circuit.Locate(new System.Numerics.Vector3(p.x, p.y, p.z), ref at, out float x); var st = CarState.Of(s, new System.Numerics.Vector3(p.x, p.y, p.z), new System.Numerics.Vector3(v.x, v.y, v.z), (int)Math.Round(FixedNow)); st.s = at; st.x = x; net.Send(st);
        }

        // With nobody near the own car is told less often, and at the lights and near others with each beat.
        int Often(F1Car me) { if (g.stage != Stage.Racing || net.RaceNow < 5000) return 1; int least = 3; foreach (var c in others.Values) if (c.car) least = Mathf.Min(least, Wire.Every(me.Sim.circuit.Ahead(me.Sim.s, c.car.Sim.s))); return least; }

        // --- News ------------------------------------------------------------------------------------------------
        public void Begin() { racing = true; called = false; lagGood = false; nextSend = 0; away = 0; askPlace = false; if (homeSky < 0) homeSky = g.save.weather; others.Clear(); leftEarly = 0; drove = false; }
        public void AskPlace() => askPlace = true;
        void Moved(CarNews n)
        {
            if (!racing || !others.TryGetValue(n.car, out var c)) return; if ((n.marks & CarMarks.Gone) == 0) { c.News(n, Now); return; } others.Remove(n.car); if (!c.car.finished) leftEarly++; g.HasLeft(c.car);
        }
        void PutWhere(CarState s, int laps)
        {
            if (!racing || g.me.finished) return; var me = g.me; me.Place(s.s, Mathf.Clamp(s.x, -6, 6), Mathf.Clamp(s.along, 0, 90)); me.progress = laps * g.circuit.Length + g.circuit.Wrap(s.s - F1Car.Line); me.lap = laps + 1; g.rig.Fresh();
        }
        void Through(byte car, int time, int best)
        {
            if (!racing || race == null) return; if (car == race.mine) { g.me.raceTime = time / 1000f; if (best > 0) g.me.bestLap = best / 1000f; return; } if (!others.TryGetValue(car, out var c)) return; c.car.finished = true; c.car.raceTime = time / 1000f; c.car.bestLap = best / 1000f; if (g.stage == Stage.Racing) g.hud.Toast(c.car.driver + " IS THROUGH", Ui.Text, false);
        }
        void Results()
        {
            if (net.resultFinal && !rewarded && race != null)
            {
                rewarded = true; int at = net.result.FindIndex(r => r.car == race.mine); if (at >= 0 && net.result[at].time > 0) { bool alone = race.grid.Count < 2; reward = Mathf.RoundToInt((at < 10 && !alone ? new[] { 900, 700, 580, 480, 400, 330, 270, 220, 180, 150 }[at] : 100) * (.6f + .25f * race.rules.laps) * 1.3f / 10) * 10; g.save.credits += reward; g.save.races++; if (at == 0 && !alone) g.save.wins++; g.save.Keep(); }
            }
            if (racing && net.resultFinal && g.stage == Stage.Racing) g.OverOnline(); Fresh?.Invoke();
        }

        void OnApplicationPause(bool pause)
        {
            // While the phone does something else, the computer drives. Then the car is where it has brought it.
            if (pause) { left = DateTime.UtcNow; return; } if (left == default) return; double gone = (DateTime.UtcNow - left).TotalSeconds; left = default; if (gone < 1.5) return; net.Resync(); lagGood = false; if (racing && !g.me.finished) askPlace = true;
        }
        void OnDestroy() => net.Close();
    }

    public sealed partial class Game
    {
        public Online online { get; private set; }
        /// <summary>The race that is on the screen is one with other people: cars that go equally well, same handling, no pause.</summary>
        public bool OnlineRace => online && online.racing;
        /// <summary>Online everybody drives ARCADE, so that the race is fair.</summary>
        public int Handling => OnlineRace || OnOpen ? 0 : save.handling;

        public void BeginOnline(RaceInfo r) { StopAllCoroutines(); Brought(); StartCoroutine(StartingOnline(r)); }
        IEnumerator StartingOnline(RaceInfo r)
        {
            fadeTo = 1; while (fade < 1) yield return null; if (online.race != r) yield break; LeaveRoad(); var b = Bring(r.rules.track); while (b.MoveNext()) yield return b.Current; if (online.race != r) yield break; online.Begin();
            SetOnline(r); fadeTo = 0; yield return null; yield return null;
            bool late = online.Now > 400; if (late) { online.AskPlace(); hud.Say("YOU ARE BACK", "The race is running", 2); }
            else { var scene = OpeningOnline(r); while (scene.MoveNext()) yield return scene.Current; hud.Say(r.rules.laps == 1 ? "1 LAP" : r.rules.laps + " LAPS", r.grid.Count < 2 ? "You are alone on the road" : "Place " + me.place + " of " + order.Count + " on the grid", 2.4f); while (online.Now < 0) { int l = r.Lights(online.Now); if (l != lights) { lights = light_.startLights = l; if (l > 0) sounds.Play("light_0", .8f); } yield return null; } }
            Go();
        }

        // The scene before the lights, as long as the server leaves time for it.
        IEnumerator OpeningOnline(RaceInfo r)
        {
            double first = -r.hold - 5 * RaceInfo.LightEvery - 250; float free = (float)(first - online.Now) / 1000; if (quick || free < 1.5f) yield break; float all = Mathf.Min(6.5f, free);
            hudCanvas.enabled = false; card = CardOnline(r); Look(me)?.Close(true); Look(me)?.Inside(false); rig.Opening(all); float end = Time.time + all; while (Time.time < end && online.Now < first) { if (Tapped() && Time.time > end - all + .4f) break; yield return null; } rig.Opening(0); EndOpening(); ViewSet();
        }
        RectTransform CardOnline(RaceInfo r)
        {
            Vector2 bl = Vector2.zero, left = new Vector2(0, 1); var o = new GameObject("Opening", typeof(RectTransform), typeof(CanvasGroup)); var all = (RectTransform)o.transform; all.SetParent(coverCanvas.transform, false); all.SetAsFirstSibling(); all.anchorMin = Vector2.zero; all.anchorMax = Vector2.one; all.offsetMin = all.offsetMax = Vector2.zero;
            var people = new List<Starter>(); for (int i = 0; i < r.grid.Count; i++) if (i != r.mine) people.Add(r.grid[i]); int rows = Mathf.Min(4, people.Count); var box = Ui.Box(all, "Box", bl, bl, 48, 44, 560, 104 + rows * 32); Ui.Panel(box, new Color(.03f, .035f, .045f, .8f), 12, 16); Ui.Panel(Ui.Box(box, "Bar", left, left, 22, -24, 6, 62), Ui.Accent, 2, 4);
            Ui.Label(box, "ONLINE RACE  " + Tracks.Of(r.rules.track).short_, 40, Ui.Text, left, 44, -38, 480, 44, TextAnchor.MiddleLeft, Ui.Face.Title, new Vector2(0, .5f)); Ui.Label(box, r.rules.laps + (r.rules.laps == 1 ? " LAP" : " LAPS") + "     " + r.grid.Count + (r.grid.Count == 1 ? " DRIVER" : " DRIVERS") + "     START FROM " + Ui.Place(me.place), 20, Ui.Muted, left, 44, -72, 480, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f));
            for (int i = 0; i < rows; i++) { bool more = i == 3 && people.Count > 4; Ui.Label(box, more ? "AND " + (people.Count - 3) + " MORE" : people[i].who.name, 22, more ? Ui.Muted : Ui.Text, left, 44, -112 - i * 32, 204, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f)); if (!more) Ui.Label(box, Cars.Of(people[i].who.car < Cars.All.Length ? people[i].who.car : 0).name, 18, Ui.Muted, left, 252, -112 - i * 32, 180, 30, TextAnchor.MiddleLeft, Ui.Face.Text, new Vector2(0, .5f)); if (!more) Ui.Label(box, Rank.Name(people[i].rating) + "  " + people[i].rating, 20, Ui.Muted, new Vector2(1, 1), -30, -112 - i * 32, 200, 30, TextAnchor.MiddleRight, Ui.Face.Text, new Vector2(1, .5f)); }
            return all;
        }

        /// <summary>Puts everybody on the grid that the server has drawn up. Each car has on every phone the paint that its owner has chosen.</summary>
        void SetOnline(RaceInfo r)
        {
            Pause(false); EndOpening(); mode = Mode.Race; laps = r.rules.laps; ClearRivals(); pick = -1; MakeMine(); stage = Stage.Lights; lights = light_.startLights = 0; light_.yellow = false; hasBest = false; delta = 0; lost = wrong = 0; drs = false; order.Clear();
            for (int i = 0; i < r.grid.Count; i++)
            {
                Wire.GridPlace(Tracks.Of(r.rules.track), i, out float s, out float x); var who = r.grid[i].who; int kind = Cars.Raced(who.car), coat = who.paint % Coats.Names.Length; if (i == r.mine) { me.driver = r.grid[i].who.name; me.go = false; me.Place(s, x); me.StartRace(); order.Add(me); continue; }
                var c = F1Car.Make(assets, circuit, Cars.Online(kind), kind > 0 ? 10 + coat : RivalLook.Own + who.paint, who.name, false, coat, kind); c.go = false; c.Place(s, x); c.StartRace(); order.Add(c); online.others[(byte)i] = new NetCar(c, (byte)i, circuit); if (online.net.cars.TryGetValue((byte)i, out var news)) online.others[(byte)i].News(news, online.net.RaceNow);
            }
            for (int i = 0; i < order.Count; i++) order[i].place = i + 1; Sky(r.rules.sky); input.drift = false; rig.show = false; rig.view = (View)Mathf.Clamp(save.view, 0, 4); rig.turning = false; rig.Fresh(); ViewSet(); effects.Clear(); effects.line = save.racingLine; effects.racing = true; sounds.racing = true; input.Free(); input.Level(); brakeHint = 0; ghost.Stop(); menuCanvas.gameObject.SetActive(false); hudCanvas.gameObject.SetActive(true); hud.Fresh(); rewards.Fresh(); quality.measure = true; quality.Fresh(); AudioDuck(1); driven = 0;
        }

        /// <summary>Somebody has left the race, and their car the road. Who was through already keeps the place.</summary>
        public void HasLeft(F1Car c)
        {
            if (!c.finished) { order.Remove(c); for (int i = 0; i < order.Count; i++) order[i].place = i + 1; hud.Fewer(); if (stage == Stage.Racing) hud.Toast(c.driver + " HAS LEFT", Ui.Text, false); } c.gameObject.SetActive(false); Destroy(c.gameObject);
        }

        /// <summary>Through the line, or the server has closed the race: the computer drives on, the result stands in front.</summary>
        public void OverOnline() { if (stage == Stage.Over) return; StartCoroutine(FinishOnline()); }
        IEnumerator FinishOnline()
        {
            Pause(false); Racing(0); int p = me.place; bool done = me.finished || online.Alone, won = done && p == 1 && online.race.grid.Count > 1; me.finished = true; me.pilot = new Pilot(99) { skill = .8f }; me.Sim.helpers = Helpers.Easy; stage = Stage.Over; Look(me)?.Inside(false);
            hud.Say(won ? "WINNER" : !done ? "TIME IS UP" : online.race.grid.Count < 2 ? "FINISH" : Ui.Place(p), online.Alone ? "The others have left" : won ? "What a race" : null, 3, false, won ? Ui.Accent : Ui.Text); sounds.Play(won ? "win_0" : "over_0", .9f); sounds.crowd = won ? 1 : .6f; if (won) sounds.Play("cheer_0", .8f); input.Free(); Look(me)?.Close(true); rig.Finish(); yield return new WaitForSeconds(3.4f); if (!OnlineRace) yield break;
            hudCanvas.gameObject.SetActive(false); rig.show = true; rig.turning = false; rig.sway = 16; rig.turn = 186; rig.high = 15; rig.away = 9; rig.showFov = 42; rig.side = 0; rig.look = new Vector3(0, .5f, 0); effects.racing = false; menuCanvas.gameObject.SetActive(true); menus.Open("OnlineResult"); AudioDuck(.5f);
        }
    }
}
