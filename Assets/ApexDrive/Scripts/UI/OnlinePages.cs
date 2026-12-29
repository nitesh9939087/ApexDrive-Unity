using System;
using System.Collections.Generic;
using System.Globalization;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The pages for races with other people: ONLINE, the room, the leaderboard, pause and result.</summary>
    public sealed partial class Menus
    {
        sealed class Row { public GameObject box; public Shape back; public Text a, b, c, d; public Face face; }
        Online on => g.online; NetClient line => g.online.net;
        Text status, rankLine, roomTitle, roomState, resultHead, resultLines, resultPhone, boardNote, openNote; InputField nameField, codeField; Tap start, toRoom, meanwhile; readonly List<Row> people = new List<Row>(), results = new List<Row>(), laps = new List<Row>(); GameObject ruleBox, openBox; readonly List<Tap> phrases = new List<Tap>(); int boardShown = -1, boardTrack, boardSky; List<BoardRow> board;

        void OnlinePages()
        {
            var home = pages["Home"].transform; Ui.Button(home, "ONLINE", BL, BL, 390, 262, 214, 88, () => { on.wanted = true; wish = null; trouble = ""; on.Connect(); Open("Online"); }, false, 40).word.font = Ui.assets.title;
            Account(home); OnlineHome(); LoginPage(); LobbyPage(); BoardPage(); OnlinePausePage(); OnlineResultPage(); on.Fresh += OnlineFresh; line.BoardCame += (which, rows) => { if (which == boardShown) { board = rows; OnlineFresh(); } }; area.gameObject.AddComponent<Every>().call = OnlineTick;
        }

        /// <summary>The back key on the pages of this file. False: it is another page.</summary>
        bool OnlineBack()
        {
            switch (now) { case "OnlinePause": g.Pause(false); return true; case "OnlineResult": g.ToMenu(); return true; case "Lobby": on.Leave(); Open("Online"); return true; case "Login": if (loginFrom == "Home") { on.wanted = false; wish = null; on.note = ""; on.cloud.Leave(); } Open(loginFrom); return true; case "Board": Open("Online"); return true; case "Cars": if (!on.wanted) return false; g.save.Keep(); Open("Online"); return true; case "Online": on.wanted = false; wish = null; line.Close(); on.note = ""; Open("Home"); return true; default: return false; }
        }
        // Settings may have moved the wheel and the pedals.
        void OnlineOpens(string name)
        {
            if (name == "OnlinePause" && now == "Settings") g.hud.Fresh(); if (name == "Online") on.Tell(); if (name == "OnlineResult") resultPhone.text = g.save.meter ? g.quality.Race : ""; if (name == "Board") { ShowBoard(on.LastBoard >= 0 ? on.LastBoard : Net.Wire.Board(g.save.track, g.save.weather)); }
        }

        void OnlineFresh()
        {
            if (!menuCanvasOn || g.stage == Stage.Racing && !g.paused) return; if (now == "Online" && line.room != null && !g.OnlineRace) { Open("Lobby"); return; } if (now == "Lobby" && line.room == null) { Open("Online"); return; } if (now == "Home" || now == "Online" || now == "Login" || now == "Lobby" || now == "Board" || now == "OnlineResult" || now == "OnlinePause") Fresh();
        }
        bool menuCanvasOn => gameObject.activeInHierarchy;
        void OnlineTick() { if (now == "Online") { Wishes(); Status(); } else if (now == "Login") { Wishes(); LoginState_(); } else if (now == "Lobby") Room(); else if (now == "OnlineResult") ResultState(); }

        /// <summary>A line to type into.</summary>
        InputField Field(Transform to, string name, string hint, float x, float y, float w, float h, int most, InputField.ContentType kind, Func<string> get, Action<string> set, int size = 28)
        {
            var r = Ui.Box(to, name, TL, TL, x, y, w, h); var back = Ui.Panel(r, new Color(.1f, .115f, .13f, .95f), 9, h * .12f, 0, true); Ui.Panel(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .22f), 9, h * .12f, 2); var t = Ui.Label(Ui.Fill(r, "Typed", 20, 2, 14, 2), "", size, Ui.Text, TextAnchor.MiddleLeft); t.supportRichText = false; var p = Ui.Label(Ui.Fill(r, "Hint", 20, 2, 14, 2), hint, size - 4, Ui.Muted, TextAnchor.MiddleLeft, Ui.Face.Text);
            var f = r.gameObject.AddComponent<InputField>(); f.targetGraphic = back; f.transition = Selectable.Transition.None; f.textComponent = t; f.placeholder = p; f.contentType = kind; f.characterLimit = most; f.lineType = InputField.LineType.SingleLine; f.customCaretColor = true; f.caretColor = Ui.Accent; f.selectionColor = new Color(1, .82f, .12f, .35f); f.text = get(); f.onEndEdit.AddListener(v => set(v)); refresh.Add(() => { if (!f.isFocused) f.text = get(); }); return f;
        }

        // --- ONLINE ------------------------------------------------------------------------------------------------
        void OnlineHome()
        {
            var p = Page("Online"); Side(p, 820); Ui.Panel(Ui.Box(p, "Plate", TL, TL, 26, -20, 606, 550), new Color(.03f, .035f, .045f, .78f), 14, 0); Title(p, "ONLINE", null); status = Ui.Label(p, "", 23, Ui.Text, TL, 48, -110, 700, 30, TextAnchor.UpperLeft, Ui.Face.Bold, TL);
            Ui.Label(p, "YOUR NAME", 18, Ui.Muted, TL, 51, -152, 300, 24, TextAnchor.UpperLeft, Ui.Face.Bold, TL); nameField = Field(p, "Name", "YOUR NAME", 48, -178, 276, 56, Wire.NameMost, InputField.ContentType.Standard, () => on.Name, v => on.Name = v); refresh.Add(() => { bool known = on.Known; onlineFace.Show(known ? on.Name : null, on.Photo); var r = (RectTransform)nameField.transform; r.anchoredPosition = new Vector2(known ? 116 : 48, -178); r.sizeDelta = new Vector2(known ? 208 : 276, 56); }); onlineFace = new Face(p, TL, 76, -206, 56); rankLine = Ui.Label(p, "", 22, Ui.Text, TL, 344, -178, 270, 56, TextAnchor.MiddleLeft, Ui.Face.Bold, TL);
            Ui.Button(p, "QUICK RACE", TL, TL, 48, -254, 560, 92, () => Wish("LOOKING FOR A RACE", () => line.Quick()), true, 46); Ui.Label(p, "Real people only, up to 12. It starts when two are there.", 19, Ui.Muted, TL, 51, -352, 560, 26, TextAnchor.UpperLeft, Ui.Face.Text, TL);
            Ui.Button(p, "MAKE A ROOM", TL, TL, 48, -392, 276, 68, () => Wish("MAKING YOUR ROOM", () => line.Create(MyRules())), false, 28); codeField = Field(p, "Code", "ROOM CODE", 332, -392, 168, 68, 5, InputField.ContentType.IntegerNumber, () => codeField ? codeField.text : "", v => { }, 28); Ui.Button(p, "JOIN", TL, TL, 508, -392, 100, 68, () => { if (codeField.text.Length < 5) { wish = null; on.note = "THE CODE OF A ROOM HAS 5 NUMBERS"; Status(); return; } string code = codeField.text; Wish("GOING TO ROOM " + code, () => line.Join(code)); }, false, 26);
            Ui.Label(p, "Make a room and send its code to your friends, or type the code that you were sent.", 17, Ui.Muted, TL, 51, -467, 560, 24, TextAnchor.UpperLeft, Ui.Face.Text, TL);
            Ui.Button(p, "LEADERBOARD", TL, TL, 48, -502, 276, 54, () => Wish("GETTING THE LEADERBOARD", () => Open("Board")), false, 24); loginButton = Ui.Button(p, "TELEGRAM LOGIN", TL, TL, 332, -502, 276, 54, () => ToLogin("Online"), false, 24);
            Ui.Button(p, "BACK", BL, BL, 48, 34, 150, 62, () => OnlineBack(), false, 26); var mine = Ui.Button(p, "", BL, BL, 210, 34, 398, 62, () => Open("Cars"), false, 26); refresh.Add(() => mine.Say("CAR:  " + Cars.Of(g.save.car).name)); refresh.Add(Status);
        }
        /// <summary>From the open world: as if QUICK RACE had been pressed on this page.</summary>
        public void QuickNow() => Wish("LOOKING FOR A RACE", () => line.Quick());
        // What was pressed while the server had not answered yet is done as soon as it does.
        Action wish; string wishWord, trouble = ""; float wishEnd, tryAt;
        void Wish(string word, Action what) { on.note = ""; if (line.link == Link.On) { wish = null; what(); return; } wish = what; wishWord = word; wishEnd = Time.unscaledTime + 20; on.Connect(); Status(); }
        void Wishes()
        {
            if (wish != null && line.link == Link.On) { var w = wish; wish = null; w(); return; } if (wish != null && Time.unscaledTime > wishEnd) wish = null;
            // The page goes on looking for the server by itself.
            if (line.link != Link.Off || line.refused != Refusal.None || on.note != "") tryAt = Time.unscaledTime + 4; else if (Time.unscaledTime > tryAt) on.Connect();
        }
        void Status()
        {
            if (line.link == Link.On) trouble = ""; else if (line.trouble != "") trouble = line.trouble; string t; Color c = Ui.Text; string dots = new string('.', 1 + (int)(Time.unscaledTime * 3) % 3);
            if (on.note != "" && line.link != Link.Connecting) { t = on.note; c = Ui.Accent; }
            else if (line.link == Link.On) t = "<color=#40e673>ONLINE</color>   " + line.CalmPing + " MS   " + (line.crowd == 1 ? "ONLY YOU ARE HERE" : line.crowd + " PEOPLE HERE");
            else if (trouble != "") { t = trouble.ToUpperInvariant() + ".  TRYING AGAIN" + dots; c = Ui.Red; }
            else { t = (wish != null ? wishWord : "CONNECTING") + dots; c = wish != null ? Ui.Accent : Ui.Muted; }
            if (status.text != t) status.text = t; status.color = c; var l = on.LoggedInAs(out _) ? "MY ACCOUNT" : "TELEGRAM LOGIN"; if (loginButton.word.text != l) loginButton.Say(l); var r = line.link == Link.On ? "<color=#ffd21e>" + Rank.Name(line.rating) + "</color>  " + line.rating + " POINTS\n<size=18><color=#adb8bf>" + line.races + " races   " + line.wins + " wins</color></size>" : ""; if (rankLine.text != r) rankLine.text = r;
        }
        // --- Login with Telegram -------------------------------------------------------------------------------------
        Tap loginButton, loginGo; Text loginHead, loginLines, loginNumber, loginSmall; Face onlineFace, loginFace; string loginFrom = "Online";
        /// <summary>The page of the account. Who is not logged in yet gets a code at once, and the bot opens.</summary>
        void ToLogin(string from) { loginFrom = from; if (from == "Home") { on.wanted = true; trouble = ""; on.Connect(); Open("Login"); } if (on.Known) { if (from != "Home") Wish("ASKING THE SERVER", () => Open("Login")); return; } Wish("ASKING THE SERVER", () => { if (now != "Login") Open("Login"); if (!on.LoggedInAs(out _) && !on.Asking) on.LogIn(); }); }
        /// <summary>On the first page: who is logged in and whether everything is saved, or the way to the login.</summary>
        void Account(Transform home)
        {
            var b = Ui.Button(home, "", TL, TL, 390, -250, 214, 92, () => ToLogin("Home"), false, 24); var face = new Face(b.transform, L, 44, 0, 56); var name = Ui.Label(b.transform, "", 23, Ui.Text, L, 82, 13, 124, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var small = Ui.Label(b.transform, "", 17, Ui.Muted, L, 82, -14, 124, 26, TextAnchor.MiddleLeft, Ui.Face.Text, L); var enter = Ui.Label(b.transform, "TELEGRAM LOGIN", 23, Ui.Text, M, 0, 13, 200, 30); var why = Ui.Label(b.transform, "Saves coins and cars", 17, Ui.Muted, M, 0, -14, 200, 26, TextAnchor.MiddleCenter, Ui.Face.Text);
            void Say() { bool known = on.Known; face.Show(known ? on.Name : null, on.Photo); name.enabled = small.enabled = known; enter.enabled = why.enabled = !known; if (!known) return; var n = on.Name; if (name.text != n) { name.text = n; name.fontSize = n.Length > 9 ? 19 : 23; } var s = on.cloud.Saved ? "Saved" : "My account"; if (small.text != s) small.text = s; }
            refresh.Add(Say); home.gameObject.AddComponent<Every>().call = Say;
        }
        void LoginPage()
        {
            var p = Page("Login"); Side(p, 820); Ui.Panel(Ui.Box(p, "Plate", TL, TL, 26, -20, 606, 550), new Color(.03f, .035f, .045f, .78f), 14, 0); Title(p, "ACCOUNT", null); loginFace = new Face(p, TL, 548, -100, 112); loginHead = Ui.Label(p, "", 30, Ui.Text, TL, 48, -122, 560, 40, TextAnchor.UpperLeft, Ui.Face.Bold, TL);
            loginLines = Ui.Label(p, "", 23, Ui.Muted, TL, 48, -172, 556, 130, TextAnchor.UpperLeft, Ui.Face.Text, TL); loginLines.lineSpacing = 1.1f; loginSmall = Ui.Label(p, "THE NUMBER IN TELEGRAM HAS TO BE", 19, Ui.Muted, TL, 51, -318, 400, 26, TextAnchor.UpperLeft, Ui.Face.Bold, TL); loginNumber = Ui.Label(p, "", 84, Ui.Accent, TL, 48, -336, 300, 96, TextAnchor.UpperLeft, Ui.Face.Title, TL);
            loginGo = Ui.Button(p, "OPEN TELEGRAM", TL, TL, 48, -446, 560, 84, () => { if (on.LoggedInAs(out _)) on.LogOut(); else Wish("ASKING THE SERVER", on.OpenBot); LoginState_(); }, true, 40); Ui.Button(p, "BACK", BL, BL, 48, 34, 150, 62, () => OnlineBack(), false, 26); refresh.Add(LoginState_);
        }
        void LoginState_()
        {
            string head, lines, go = "OPEN TELEGRAM"; var tone = Ui.Text; bool can = true, number = false, inside = on.LoggedInAs(out string who); var n = line.login;
            loginFace.Show(inside ? on.Name : null, on.Photo); if (line.link != Link.On && !on.Asking) { head = "CONNECTING" + new string('.', 1 + (int)(Time.unscaledTime * 3) % 3); lines = "The server is being looked for."; can = false; }
            else if (inside) { head = "YOU ARE LOGGED IN"; tone = Ui.Green; lines = "Telegram: " + who + "\n<color=#f4f5f3>" + on.cloud.Word + "</color>\n\nYour coins, cars, upgrades, stars, points and best laps\nare kept in this account. On a new phone, or when you\ninstall the game again, log in with the same Telegram\nand go on from where you were."; go = "LOG OUT"; }
            else if (on.Asking) { head = "SAY YES TO THE BOT"; lines = "1.  Telegram opens @" + on.asked.bot + "\n2.  Press START there, then YES, LOG IN\n3.  Come back to the game"; number = true; }
            else if (n.state == LoginState.Stopped) { head = "NOT LOGGED IN"; lines = "You said NO in Telegram. You can try it again."; go = "TRY AGAIN"; }
            else if (n.state == LoginState.NoBot || n.bot == null) { head = "NOT READY YET"; lines = "This server has no Telegram bot yet.\nYou can race without a login all the same."; can = false; }
            else { head = "LOG IN WITH TELEGRAM"; lines = "Keeps your coins, cars, upgrades and records for you:\non a new phone, or when you install the game again,\nlog in and go on from where you were.\n\nOther players see your Telegram name and photo."; }
            if (loginHead.text != head) loginHead.text = head; loginHead.color = tone; if (loginLines.text != lines) loginLines.text = lines; string b = number ? on.asked.number.ToString() : ""; if (loginNumber.text != b) loginNumber.text = b; if (loginSmall.enabled != number) loginSmall.enabled = number; if (loginGo.word.text != go) loginGo.Say(go); if (loginGo.gameObject.activeSelf != can) loginGo.gameObject.SetActive(can);
        }

        Rules MyRules() => new Rules { laps = (byte)g.save.laps, sky = (byte)g.save.weather, track = (byte)g.save.track }.Checked();

        // --- The room -----------------------------------------------------------------------------------------------
        Row Line(Transform to, int i, float y, float w, float h, List<Row> list)
        {
            var r = Ui.Box(to, "Row " + i, TR, TR, 0, y, w, h - 5); var o = new Row { box = r.gameObject, back = Ui.Panel(r, Ui.Glass, 7, 6) }; o.a = Ui.Label(r, "", 21, Ui.Muted, L, 30, 0, 40, 30); o.face = new Face(r, L, 74, 0, h - 11); o.b = Ui.Label(r, "", 23, Ui.Text, L, 98, 0, 160, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); o.c = Ui.Label(r, "", 18, Ui.Muted, L, 262, 0, 150, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); o.d = Ui.Label(r, "", 20, Ui.Text, R, -20, 0, 170, 30, TextAnchor.MiddleRight, Ui.Face.Bold, R); list.Add(o); return o;
        }
        void Rule(Func<Rules, Rules> change) { var room = line.room; if (room == null || room.host != line.id || room.open) return; var r = change(room.rules).Checked(); room.rules = r; line.SetRules(r); }

        void LobbyPage()
        {
            var p = Page("Lobby"); roomTitle = Ui.Label(p, "", 74, Ui.Text, TL, 44, -26, 700, 80, TextAnchor.UpperLeft, Ui.Face.Title, TL); roomState = Ui.Label(p, "", 23, Ui.Text, TL, 48, -108, 640, 30, TextAnchor.UpperLeft, Ui.Face.Bold, TL);
            var box = Ui.Fill(p, "Rules"); ruleBox = box.gameObject; Ui.Button(box, "SEND CODE", TL, TL, 448, -44, 160, 50, SendCode, false, 22); Rules R0() => line.room?.rules ?? Rules.Default;
            Choice(box, "TRACK", TrackNames, 48, -142, 560, () => R0().track, i => Rule(r => { r.track = (byte)i; return r; })); Choice(box, "SKY", Skies, 48, -226, 560, () => R0().sky, i => Rule(r => { r.sky = (byte)i; return r; })); Choice(box, "LAPS", new[] { "1", "2", "3", "5", "8" }, 48, -310, 560, () => Array.IndexOf(Wire.Laps, (int)R0().laps), i => Rule(r => { r.laps = (byte)Wire.Laps[i]; return r; }));
            Ui.Label(box, "Only the people in this room race, up to twelve.\nEverybody brings the own car, and all cars go equally well here.", 21, Ui.Muted, TL, 51, -412, 560, 64, TextAnchor.UpperLeft, Ui.Face.Text, TL).lineSpacing = 1.2f;
            var note = Ui.Fill(p, "Open"); openBox = note.gameObject; openNote = Ui.Label(note, "", 25, Ui.Text, TL, 48, -170, 580, 230, TextAnchor.UpperLeft, Ui.Face.Text, TL); openNote.lineSpacing = 1.25f;
            meanwhile = Ui.Button(note, "DRIVE WHILE YOU WAIT", TL, TL, 48, -420, 350, 72, () => { g.save.Keep(); g.Begin(Mode.TimeAttack); }, true, 28); Ui.Button(note, "CALL FRIENDS", TL, TL, 408, -420, 200, 72, SendCode, false, 24);
            for (int i = 0; i < Wire.MostPlayers; i++) Line(p, i, -92 - i * 41, 500, 41, people).box.GetComponent<RectTransform>().anchoredPosition = new Vector2(-48, -34 - i * 41);
            for (int i = 0; i < Wire.Phrases.Length; i++) { byte k = (byte)i; phrases.Add(Ui.Button(p, Wire.Phrases[i], BR, BR, -48 - (2 - i % 3) * 168, 88 - i / 3 * 54, 160, 47, () => line.Say(k), false, 20)); }
            Ui.Button(p, "LEAVE", BL, BL, 48, 34, 130, 84, () => OnlineBack(), false, 25); start = Ui.Button(p, "READY", BL, BL, 190, 34, 300, 84, Go, true, 42); refresh.Add(() => { if (line.room != null) Room(); });
        }
        /// <summary>Opens the list of apps that can take a line of text, with the code in it.</summary>
        void SendCode()
        {
            if (line.room == null) return; string text = line.room.open ? "Race with me in Apex Drive now: press ONLINE, then QUICK RACE" : "Race with me in Apex Drive: ONLINE, room code " + line.room.code;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var kind = new AndroidJavaClass("android.content.Intent"); using var send = new AndroidJavaObject("android.content.Intent", kind.GetStatic<string>("ACTION_SEND")); send.Call<AndroidJavaObject>("setType", "text/plain")?.Dispose(); send.Call<AndroidJavaObject>("putExtra", kind.GetStatic<string>("EXTRA_TEXT"), text)?.Dispose();
                using var choose = kind.CallStatic<AndroidJavaObject>("createChooser", send, "Room " + line.room.code); using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"); using var phone = player.GetStatic<AndroidJavaObject>("currentActivity"); phone.Call("startActivity", choose); return;
            }
            catch (AndroidJavaException e) { Debug.LogWarning("Share: " + e.Message); }
#endif
            GUIUtility.systemCopyBuffer = text;
        }
        Member Me() => line.room?.members.Find(m => m.id == line.id);
        void Go() { var r = line.room; if (r == null) return; if (!r.open && r.host == line.id) { line.Start(); return; } var me = Me(); if (me != null) { me.ready = !me.ready; line.Ready(me.ready); Room(); } }

        void Room()
        {
            var r = line.room; if (r == null) return; bool host = r.host == line.id; ruleBox.SetActive(!r.open); openBox.SetActive(r.open); roomTitle.text = r.open ? "QUICK RACE" : "ROOM " + r.code; string t; double left = (r.startsAt - line.ServerNow) / 1000;
            if (line.link != Link.On) t = "NO NETWORK.  LOOKING FOR THE SERVER"; else if (on.called) t = "HERE WE GO"; else if (r.phase == Phase.Racing) t = "A RACE IS RUNNING.  THE NEXT ONE IS YOURS"; else if (r.phase == Phase.Over) t = "THE NEXT RACE COMES IN A MOMENT"; else if (r.startsAt > 0) t = "STARTS IN " + Mathf.Max(0, Mathf.CeilToInt((float)left)) + "   " + r.members.Count + " DRIVERS"; else if (r.open) t = "LOOKING FOR OTHER PEOPLE   " + on.Since; else t = !host ? "THE HOST STARTS THE RACE" : r.members.Count == 1 ? "TELL YOUR FRIENDS THE CODE" : "EVERYBODY THERE?  THEN PRESS START"; if (roomState.text != t) roomState.text = t; roomState.color = r.startsAt > 0 ? Ui.Accent : Ui.Text;
            if (r.open) { string more = r.startsAt > 0 ? "2 laps. The track and the sky change from race to race.\nEvery car goes equally well here, only the driver counts.\nPoints for everybody you beat.\n\nPress READY to start sooner." : "Here you race against real people only.\nThe race starts when somebody else is there." + (line.racing > 0 ? "\n\n<color=#ffd21e>" + (line.racing == 1 ? "1 DRIVER IS" : line.racing + " DRIVERS ARE") + " IN A RACE JUST NOW.</color>\nYou meet them after it." : "\n\nDrive some laps until then: you are called\nas soon as the race begins."); if (openNote.text != more) openNote.text = more; meanwhile.Strong(r.startsAt == 0 && r.phase == Phase.Waiting); }
            for (int i = 0; i < people.Count; i++)
            {
                // Below the people of a quick race: the place that is still being looked for.
                var o = people[i]; bool next = r.open && r.phase == Phase.Waiting && i == r.members.Count, here = i < r.members.Count; if (o.box.activeSelf != (here || next)) o.box.SetActive(here || next); if (next) { o.back.Tone(Ui.Glass); o.b.color = Ui.Muted; o.face.Show(null, 0); o.a.text = o.c.text = ""; o.b.text = "LOOKING" + new string('.', 1 + (int)(Time.unscaledTime * 2) % 3); o.d.text = ""; } if (!here) continue; var m = r.members[i]; bool mine = m.id == line.id; o.back.Tone(mine ? Ui.Accent : Ui.Glass); o.b.color = mine ? Ui.OnAccent : Ui.Text; o.a.color = o.c.color = mine ? Ui.OnAccent : Ui.Muted; o.a.text = (i + 1).ToString(); o.face.Show(m.who.name, line.PhotoOf(m.id)); o.b.text = m.who.name; o.c.text = m.id == r.host && !r.open ? "HOST" : Rank.Name(m.rating); int w = on.words.FindIndex(x => x.who == m.id);
                o.d.text = w >= 0 ? Wire.Phrases[on.words[w].phrase % Wire.Phrases.Length] : m.ready ? "READY" : m.ping >= 999 ? "AWAY" : (m.id == line.id ? line.CalmPing : m.ping) + " MS"; o.d.color = w >= 0 ? mine ? Ui.OnAccent : Ui.Accent : m.ready ? mine ? Ui.OnAccent : Ui.Green : mine ? Ui.OnAccent : Ui.Muted;
            }
            bool starts = !r.open && host; var me = Me(); start.Say(starts ? r.members.Count == 1 ? "DRIVE ALONE" : "START" : me != null && me.ready ? "NOT YET" : "READY"); start.Strong(r.phase == Phase.Waiting && r.members.Count > 1 && (starts || me == null || !me.ready)); start.off = r.phase == Phase.Racing;
        }

        // --- Leaderboard ----------------------------------------------------------------------------------------
        void BoardPage()
        {
            var p = Page("Board"); Title(p, "LEADERBOARD", "Everybody on this server"); Choice(p, "BEST LAPS", TrackNames, 48, -152, 560, () => Points ? -1 : boardTrack, i => ShowBoard(Net.Wire.Board(i, boardSky))); Choice(p, "SKY", Skies, 48, -240, 560, () => Points ? -1 : boardSky, i => ShowBoard(Net.Wire.Board(boardTrack, i))); Choice(p, "QUICK RACES", new[] { "MOST POINTS" }, 48, -328, 272, () => Points ? 0 : -1, i => ShowBoard(Net.Wire.ByPoints)); boardNote = Ui.Label(p, "", 24, Ui.Muted, TL, 50, -438, 560, 30, TextAnchor.UpperLeft, Ui.Face.Text, TL); for (int i = 0; i < 11; i++) Line(p, i, 0, 560, 50, laps).box.GetComponent<RectTransform>().anchoredPosition = new Vector2(-48, -60 - i * 50); Ui.Button(p, "BACK", BL, BL, 48, 34, 150, 62, () => OnlineBack(), false, 26);
            refresh.Add(() =>
            {
                if (now != "Board") return; boardNote.text = board == null ? "A moment" : board.Count == 0 ? Points ? "Nobody has driven a race yet" : "Nobody has driven a lap here under this sky yet" : ""; for (int i = 0; i < laps.Count; i++) { var o = laps[i]; bool here = board != null && i < board.Count; o.box.SetActive(here); if (!here) continue; var b = board[i]; o.back.Tone(b.mine ? Ui.Accent : Ui.Glass); var ink = b.mine ? Ui.OnAccent : Ui.Text; o.a.color = o.c.color = b.mine ? ink : Ui.Muted; o.b.color = o.d.color = ink; o.a.text = b.place.ToString(); o.face.Show(b.name, b.photo); o.b.text = b.name; o.c.text = Rank.Name(b.rating); o.d.text = !Points ? Ui.Clock(b.ms / 1000f) : (b.ms > 0 ? b.ms + (b.ms == 1 ? " WIN   " : " WINS   ") : "") + b.rating; }
            });
        }
        static readonly string[] TrackNames = Array.ConvertAll(Tracks.All, t => t.short_); bool Points => boardShown == Net.Wire.ByPoints;
        /// <summary>which: see Wire.Board.</summary>
        public void ShowBoard(int which) { boardShown = which; if (!Points) { boardTrack = which >> 4; boardSky = which & 15; } board = null; line.AskBoard((byte)which); }

        // --- In the race -------------------------------------------------------------------------------------------
        void OnlinePausePage()
        {
            var p = Page("OnlinePause"); Ui.Label(p, "THE RACE GOES ON", 72, Ui.Text, M, 0, 170, 700, 90, TextAnchor.MiddleCenter, Ui.Face.Title); Ui.Label(p, "Other people are driving, so it cannot stop", 23, Ui.Muted, M, 0, 116, 700, 30, TextAnchor.MiddleCenter, Ui.Face.Text); Ui.Button(p, "DRIVE ON", M, M, 0, 40, 360, 82, () => g.Pause(false), true, 40); Ui.Button(p, "SETTINGS", M, M, -92, -40, 176, 62, () => Open("Settings"), false, 25); Ui.Button(p, "SENSITIVITY", M, M, 92, -40, 176, 62, FineOpen, false, 25); Ui.Button(p, "LEAVE THE RACE", M, M, 0, -112, 360, 62, () => { g.Pause(false); g.ToMenu(); }, false, 27); var price = Ui.Label(p, "", 20, Ui.Muted, M, 0, -166, 700, 28, TextAnchor.MiddleCenter, Ui.Face.Text); refresh.Add(() => price.text = line.room != null && line.room.open && !g.me.finished ? "Who leaves a quick race has lost it, also the points" : "");
        }

        void OnlineResultPage()
        {
            var p = Page("OnlineResult"); Side(p, 700); resultHead = Ui.Label(p, "", 92, Ui.Accent, TL, 48, -26, 500, 100, TextAnchor.UpperLeft, Ui.Face.Title, TL); resultLines = Ui.Label(p, "", 25, Ui.Text, TL, 52, -132, 480, 200, TextAnchor.UpperLeft, Ui.Face.Text, TL); resultLines.lineSpacing = 1.15f; resultPhone = Ui.Label(p, "", 17, Ui.Muted, BR, -48, 14, 760, 48, TextAnchor.LowerRight, Ui.Face.Text, BR); for (int i = 0; i < Wire.MostCars; i++) Line(p, i, 0, 600, 49, results).box.GetComponent<RectTransform>().anchoredPosition = new Vector2(-48, -44 - i * 49);
            toRoom = Ui.Button(p, "TO THE ROOM", BL, BL, 48, 116, 330, 84, () => g.ToMenu(), true, 36); Ui.Button(p, "LEAVE", BL, BL, 48, 40, 330, 62, () => { on.Leave(); g.ToMenu(); }, false, 27); refresh.Add(() => { if (now == "OnlineResult") ShowResult(); });
        }
        void ResultState() { var r = line.room; double left = r == null || r.phase == Phase.Racing || r.startsAt == 0 ? 0 : (r.startsAt - line.ServerNow) / 1000; toRoom.Say(r != null && r.phase == Phase.Waiting && r.open && left > 0 ? "NEXT RACE " + Mathf.CeilToInt((float)left) : "TO THE ROOM"); }

        void ShowResult()
        {
            var race = on.race; if (race == null) return; bool all = line.resultFinal && line.result.Count > 0; var rows = new List<ResultRow>(); if (all) rows.AddRange(line.result); else
            {
                // Until the server has the whole result: who is through, then the others as they lie on the road.
                foreach (var c in g.order) { byte n = c == g.me || c.net == null ? race.mine : c.net.number; rows.Add(new ResultRow { car = n, time = c.finished ? Mathf.RoundToInt(c.raceTime * 1000) : 0, best = Mathf.RoundToInt(c.bestLap * 1000), rating = race.grid[n].rating }); }
                rows.Sort((a, b) => a.time == 0 && b.time == 0 ? g.order.IndexOf(CarOf(a.car)).CompareTo(g.order.IndexOf(CarOf(b.car))) : a.time == 0 ? 1 : b.time == 0 ? -1 : a.time.CompareTo(b.time));
            }
            int first = rows.Count > 0 ? rows[0].time : 0; for (int i = 0; i < results.Count; i++)
            {
                var o = results[i]; bool here = i < rows.Count; o.box.SetActive(here); if (!here) continue; var r = rows[i]; bool mine = r.car == race.mine; var ink = mine ? Ui.OnAccent : Ui.Text; o.back.Tone(mine ? Ui.Accent : Ui.Glass); o.a.text = (i + 1).ToString(); o.face.Show(race.grid[r.car].who.name, line.PhotoOf(race.grid[r.car].id)); o.b.text = race.grid[r.car].who.name; o.a.color = o.c.color = mine ? ink : Ui.Muted; o.b.color = o.d.color = ink; o.c.text = Rank.Name(r.rating) + (r.change == 0 ? "" : r.change > 0 ? "  +" + r.change : "  " + r.change);
                o.d.text = r.time == 0 ? all ? "NOT THROUGH" : "DRIVING" : i == 0 ? Ui.Clock(r.time / 1000f) : "+" + ((r.time - first) / 1000f).ToString("0.000", CultureInfo.InvariantCulture);
            }
            int at = rows.FindIndex(r => r.car == race.mine); if (at < 0) return; var me = rows[at]; resultHead.text = me.time == 0 ? "NOT THROUGH" : rows.Count == 1 ? "FINISH" : at == 0 ? "WINNER" : Ui.Place(at + 1); resultHead.color = at == 0 && me.time > 0 ? Ui.Accent : Ui.Text;
            resultLines.text = (on.Alone ? "The others have left" : "Race time  " + Ui.Clock(me.time / 1000f)) + "\nBest lap  " + Ui.Clock(me.best / 1000f) + (all ? "\nPrize  <color=#ffd21e>" + on.reward.ToString("N0", CultureInfo.InvariantCulture) + "</color>\n" + Rank.Name(line.rating) + "  " + line.rating + " points" + (me.change == 0 ? line.room != null && !line.room.open ? "  (points only in QUICK RACE)" : "" : "  <color=" + (me.change > 0 ? "#40e673>+" : "#ff5445>") + me.change + "</color>") : "\nWaiting for the others"); ResultState();
        }
        F1Car CarOf(byte n) => n == on.race.mine ? g.me : on.others.TryGetValue(n, out var c) ? c.car : null;
    }

    /// <summary>Calls something four times a second, also while the game stands still.</summary>
    public sealed class Every : MonoBehaviour { public Action call; float next; void Update() { if (Time.unscaledTime < next) return; next = Time.unscaledTime + .25f; call?.Invoke(); } }
}
