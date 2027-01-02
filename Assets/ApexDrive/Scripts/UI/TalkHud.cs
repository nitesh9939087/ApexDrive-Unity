using System;
using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    // What people of one world say to each other and ask of each other, on the screen: the page CHAT with the last lines, a line to type into, quick words and dances; lines of news at the left;
    // the question for a race or a lift with YES and NO; the button for a lift; and the small box for one person (mute, report, race).
    public sealed partial class RoamHud
    {
        const float TalkWide = DrawerWide - 52; static readonly Color WorldTone = new Color(.35f, .78f, 1);

        // --- While one drives ------------------------------------------------------------------------------------------------
        RectTransform askBox, askTime, liftBox, heldBox, heldBar; Text askWord, liftWord, heldWord; GameObject leaveRun; string askShown, heldShown; bool liftOut;

        partial void TalkHud(Transform canvas)
        {
            askBox = Ui.Box(area, "Question", T, T, 0, -172, 452, 112); Ui.Alone(askBox, true); Ui.Panel(askBox, new Color(.05f, .06f, .07f, .9f), 13, 0); Ui.Panel(Ui.Fill(askBox, "Edge"), Ui.Accent, 13, 0, 2.5f);
            askWord = Ui.Label(askBox, "", 27, Ui.Text, T, 0, -24, 430, 34, TextAnchor.MiddleCenter, Ui.Face.Title);
            Ui.Button(askBox, "YES", BL, BL, 10, 12, 212, 52, () => g.openOnline.Answer(true), true, 28); Ui.Button(askBox, "NO", BR, BR, -10, 12, 212, 52, () => g.openOnline.Answer(false), false, 26);
            askTime = Ui.Box(askBox, "Time", BL, BL, 10, 5, 432, 3); Ui.Panel(askTime, Ui.Accent, 1); askBox.gameObject.SetActive(false);

            liftBox = Ui.Box(area, "Lift", B, B, 0, 96, 320, 60); Ui.Alone(liftBox, true); var t = Ui.Button(liftBox, "ASK FOR A LIFT", M, M, 0, 0, 320, 60, () => { if (g.openOnline.host != null) g.openOnline.GetOut(); else g.openOnline.AskLift(); }, true, 27); liftWord = t.word; liftBox.gameObject.SetActive(false);

            heldBox = Ui.Box(area, "Held", T, T, 0, -172, 320, 54); Ui.Alone(heldBox); Ui.Panel(heldBox, new Color(.05f, .06f, .07f, .86f), 11, 6); heldWord = Ui.Label(heldBox, "", 20, Ui.Text, M, 0, 8, 310, 26, TextAnchor.MiddleCenter, Ui.Face.Title);
            var bar = Ui.Box(heldBox, "Bar", B, B, 0, 8, 280, 8); Ui.Panel(bar, Ui.Line, 4); heldBar = Ui.Box(bar, "Full", L, L, 0, 0, 280, 8); Ui.Panel(heldBar, Roles.Wanted, 4); heldBox.gameObject.SetActive(false);

            var leave = Ui.Box(area, "Leave race", TR, TR, -16 - Small - 12, -182, 150, 40); Ui.Alone(leave, true); Ui.Button(leave, "LEAVE RACE", M, M, 0, 0, 150, 40, () => g.openOnline.GiveUp(), false, 18); leaveRun = leave.gameObject; leaveRun.SetActive(false);
        }

        static void Shows(GameObject o, bool on) { if (o.activeSelf != on) o.SetActive(on); }

        partial void TalkHudStep(float real)
        {
            var w = g.openOnline; bool on = g.OpenRoom && w.inside && !g.photo, free = on && !g.busyHands; TalkKeys();
            bool ask = free && w.question != null; Shows(askBox.gameObject, ask);
            if (ask) { if (askShown != w.question) { askShown = w.question; askWord.text = askShown; askTime.sizeDelta = new Vector2(432, 3); } float wide = Mathf.Round(432 * Mathf.Clamp01(w.QuestionLeft * 1000 / DashNews.Answer)); if (askTime.sizeDelta.x != wide) askTime.sizeDelta = new Vector2(wide, 3); } else askShown = null;
            bool guest = w.host != null, lift = free && g.walks && (guest ? w.MayOut : w.MayAsk != null); Shows(liftBox.gameObject, lift);
            if (lift && (liftOut != guest || liftWord.text.Length == 0)) { liftOut = guest; liftWord.text = guest ? "GET OUT" : "ASK FOR A LIFT"; }
            float much = free ? w.Hold : 0; bool held = much > .02f && !ask; Shows(heldBox.gameObject, held);
            if (held) { var s = w.Holds ? w.HoldWith : "!"; if (heldShown != s) { heldShown = s; heldWord.text = w.Holds ? "HOLD " + w.HoldWith : "OFFICER " + w.HoldWith + ": DRIVE AWAY"; } heldBar.sizeDelta = new Vector2(Mathf.Round(280 * much), 8); } else heldShown = null;
            Shows(leaveRun, free && w.dash != null && !w.holds);
            if (open == Page.Chat) ChatStep();
        }
        partial void TalkHudFresh() { Shows(askBox.gameObject, false); Shows(liftBox.gameObject, false); Shows(heldBox.gameObject, false); Shows(leaveRun, false); askShown = heldShown = null; chatShown = -1; keys = null; }

        /// <summary>Somebody has said something: two short lines at the left rather than a long one over the road.</summary>
        public void Spoken(string name, string text, Talk where, bool own)
        {
            if (open == Page.Chat) return; var parts = NameTags.Broken(text, 44, out _).Split('\n'); Feed("<color=" + (where == Talk.World ? "#59c7ff>WORLD  " : "#ffd21e>") + name + "</color>  " + parts[0]); for (int i = 1; i < parts.Length; i++) Feed("      " + parts[i]);
        }

        // --- The page CHAT -----------------------------------------------------------------------------------------------------
        sealed class Said { public RectTransform r; public Text t; public OpenOnline.Line of; } readonly List<Said> said = new List<Said>(); readonly Tap[] talkTabs = new Tap[2], words = new Tap[Plains.Phrases.Length]; Talk talkTo = Talk.Near;
        RectTransform saidAll, saidWindow, showRow; ScrollRect saidRoll; InputField typed; Text typedHint, chatNote; int chatShown = -1; TouchScreenKeyboard keys; string draft = ""; PersonBox chatPerson, mapPerson; static readonly (string, Act)[] Shows_ = { ("DANCE", Act.Dance), ("SIT", Act.Sit), ("TALK", Act.Talk) };

        void ChatBuild()
        {
            var p = chatPage; const float w = TalkWide, half = (w - 7) / 2; for (int i = 0; i < 2; i++) { var to = (Talk)i; talkTabs[i] = Ui.Button(p, i == 0 ? "NEAR" : "WORLD", TL, TL, i * (half + 7), 0, half, 44, () => { talkTo = to; chatShown = -1; ChatStep(); }, false, 21); }
            // The last lines; a tap on one opens the box of who has said it.
            saidWindow = Ui.Box(p, "Lines", TL, TL, 0, -50, w, 214); Ui.Panel(saidWindow, new Color(1, 1, 1, .045f), 9, 0, 0, true); saidWindow.gameObject.AddComponent<RectMask2D>(); saidRoll = saidWindow.gameObject.AddComponent<ScrollRect>(); saidAll = Ui.Box(saidWindow, "All", BL, BL, 0, 0, w, 10); saidRoll.content = saidAll; saidRoll.viewport = saidWindow; saidRoll.horizontal = false; saidRoll.movementType = ScrollRect.MovementType.Elastic; saidRoll.elasticity = .08f; saidRoll.scrollSensitivity = 30;
            chatNote = Ui.Label(saidWindow, "", 19, Ui.Muted, M, 0, 0, w - 30, 80, TextAnchor.MiddleCenter, Ui.Face.Text);
            // A line to type into. On a phone its keyboard brings a field of its own; elsewhere one types right here.
            var line = Ui.Box(p, "Write", TL, TL, 0, -270, w - 107, 52); var back = Ui.Panel(line, new Color(.1f, .115f, .13f, .95f), 9, 0, 0, true); Ui.Panel(Ui.Fill(line, "Edge"), new Color(1, 1, 1, .22f), 9, 0, 2); var ink = Ui.Label(Ui.Fill(line, "Typed", 16, 2, 12, 2), "", 21, Ui.Text, TextAnchor.MiddleLeft); ink.supportRichText = false; ink.horizontalOverflow = HorizontalWrapMode.Wrap; typedHint = Ui.Label(Ui.Fill(line, "Hint", 16, 2, 12, 2), "WRITE SOMETHING", 20, Ui.Muted, TextAnchor.MiddleLeft, Ui.Face.Text);
            if (TouchScreenKeyboard.isSupported) line.gameObject.AddComponent<Tap>().click = Type;
            else { typed = line.gameObject.AddComponent<InputField>(); typed.targetGraphic = back; typed.transition = Selectable.Transition.None; typed.textComponent = ink; typed.placeholder = typedHint; typed.characterLimit = Manners.Most; typed.lineType = InputField.LineType.SingleLine; typed.customCaretColor = true; typed.caretColor = Ui.Accent; typed.onEndEdit.AddListener(v => { if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.enterKey.isPressed) SendLine(v); }); }
            Ui.Button(p, "SEND", TL, TL, w - 100, -270, 100, 52, () => { if (typed) SendLine(typed.text); else if (draft.Length > 0) SendLine(draft); else Type(); }, true, 24);
            // Words that go with one tap, in three columns.
            float each = (w - 14) / 3; for (int i = 0; i < words.Length; i++) { int k = i; words[i] = Ui.Button(p, Plains.Phrases[i], TL, TL, i % 3 * (each + 7), -332 - i / 3 * 49, each, 43, () => { g.openOnline.Say(k); Close(false); }, false, Plains.Phrases[i].Length > 12 ? 17 : 19); }
            showRow = Ui.Box(p, "Show", TL, TL, 0, -534, w, 70); Ui.Label(showRow, "SHOW SOMETHING", 15, Ui.Muted, TL, 2, 0, 300, 20, TextAnchor.UpperLeft, Ui.Face.Bold, TL); for (int i = 0; i < Shows_.Length; i++) { var a = Shows_[i].Item2; Ui.Button(showRow, Shows_[i].Item1, TL, TL, i * (each + 7), -21, each, 45, () => { Close(false); g.Show(a); }, false, 19); }
            chatPerson = new PersonBox(this, p, TL, TL, 0, -214, w);
        }

        void Type() { keys = TouchScreenKeyboard.Open(draft, TouchScreenKeyboardType.Default, true, false, false, false, talkTo == Talk.Near ? "TO THOSE AROUND YOU" : "TO THE WHOLE WORLD", Manners.Most); }
        // The keyboard of a phone: what was typed goes out when DONE is pressed, and stays there for the next time when it was only closed.
        void TalkKeys()
        {
            if (keys == null) return; var how = keys.status; if (how == TouchScreenKeyboard.Status.Visible) return; var text = keys.text ?? ""; keys = null; if (how == TouchScreenKeyboard.Status.Done) SendLine(text); else { draft = text; Hint(); }
        }
        void Hint() { if (!typed) { typedHint.text = draft.Length == 0 ? "WRITE SOMETHING" : draft.Length > 38 ? draft.Substring(0, 37) + "..." : draft; typedHint.color = draft.Length == 0 ? Ui.Muted : Ui.Text; } }
        /// <summary>Sends a typed line to where the page is open for, NEAR or WORLD. Also for tests.</summary>
        public void SendLine(string text) { g.openOnline.Write(talkTo, text); draft = ""; if (typed) typed.text = ""; Hint(); }
        /// <summary>For tests: NEAR (0) or WORLD (1).</summary>
        public void TalkTab(int k) { talkTo = (Talk)Mathf.Clamp(k, 0, 1); chatShown = -1; }

        void ChatStep()
        {
            var w = g.openOnline; if (showRow.gameObject.activeSelf != (g.walks && w.host == null)) showRow.gameObject.SetActive(g.walks && w.host == null); if (chatShown == w.talks) return; bool first = chatShown < 0; chatShown = w.talks; Hint();
            for (int i = 0; i < 2; i++) talkTabs[i].Strong((int)talkTo == i); for (int i = 0; i < words.Length; i++) { bool on = i < w.Phrases; if (words[i].gameObject.activeSelf != on) words[i].gameObject.SetActive(on); }
            // From the newest upwards, each as high as its words need.
            float y = 6; int n = 0; for (int i = w.talk.Count - 1; i >= 0; i--)
            {
                var l = w.talk[i]; if (l.where != talkTo || w.Muted(l.id)) continue; var o = Get(n++); o.of = l; o.t.text = "<color=" + (l.mine ? "#adb8bf>" : l.where == Talk.World ? "#59c7ff>" : "#ffd21e>") + l.name + "</color>  " + NameTags.Broken(l.text, 48, out int lines); float h = 4 + 23 * lines; o.r.anchoredPosition = new Vector2(0, y); o.r.sizeDelta = new Vector2(TalkWide, h); y += h; if (!o.r.gameObject.activeSelf) o.r.gameObject.SetActive(true);
            }
            for (int i = n; i < said.Count; i++) if (said[i].r.gameObject.activeSelf) said[i].r.gameObject.SetActive(false); saidAll.sizeDelta = new Vector2(TalkWide, y + 4); if (first || saidAll.anchoredPosition.y > -40) saidAll.anchoredPosition = Vector2.zero;
            var note = n > 0 ? "" : !w.Knows ? "This server needs an update before one can write here.\nThe quick words below work." : talkTo == Talk.Near ? "Everybody within 35 metres reads this.\nBe kind, and never write your address or number." : "Everybody in this world reads this.\nBe kind, and never write your address or number."; if (chatNote.text != note) chatNote.text = note;
        }
        Said Get(int i)
        {
            while (said.Count <= i) { var r = Ui.Box(saidAll, "Line", BL, BL, 0, 0, TalkWide, 27); Ui.Panel(r, Color.clear, 0, 0, 0, true); var o = new Said { r = r, t = Ui.Label(Ui.Fill(r, "Words", 10, 0, 6, 2), "", 19, Ui.Text, TextAnchor.UpperLeft) }; r.gameObject.AddComponent<Tap>().click = () => { if (o.of != null && !o.of.mine) chatPerson.Show(o.of.id, o.of.slot, o.of.name); }; said.Add(o); } return said[i];
        }

        // --- One person: mute, report, race ---------------------------------------------------------------------------------------
        /// <summary>A strip with the name of somebody and what one can do about him.</summary>
        sealed class PersonBox
        {
            readonly RoamHud h; readonly RectTransform r; readonly Text name; readonly Tap mute, race; ushort id; byte slot; bool sure; readonly Tap report;
            public PersonBox(RoamHud h, Transform to, Vector2 anchor, Vector2 pivot, float x, float y, float wide)
            {
                this.h = h; r = Ui.Box(to, "Person", anchor, pivot, x, y, wide, 50); Ui.Panel(r, new Color(.08f, .095f, .11f, .98f), 10, 0, 0, true); Ui.Panel(Ui.Fill(r, "Edge"), Ui.Accent, 10, 0, 2); name = Ui.Label(r, "", 20, Ui.Text, L, 14, 0, 120, 30, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var o = h.g.openOnline; float b = (wide - 140 - 46) / 3 - 5, at = 136;
                race = Ui.Button(r, "RACE?", L, L, at, 0, b, 40, () => { o.Challenge(slot); Hide(); }, false, 17); mute = Ui.Button(r, "MUTE", L, L, at + b + 5, 0, b, 40, () => { o.Mute(id, !o.Muted(id)); Hide(); }, false, 17);
                report = Ui.Button(r, "REPORT", L, L, at + 2 * (b + 5), 0, b, 40, () => { if (!sure) { sure = true; report.Say("SURE?"); return; } if (Here) o.Report(slot); Hide(); }, false, 17); var x_ = Ui.Button(r, "X", R, R, -5, 0, 40, 40, Hide, false, 18); x_.sound = "back_0"; r.gameObject.SetActive(false);
            }
            bool Here => h.g.openOnline.others.TryGetValue(slot, out var o) && o.who.id == id;
            public void Show(ushort id, byte slot, string who) { this.id = id; this.slot = slot; sure = false; name.text = who; var o = h.g.openOnline; mute.Say(o.Muted(id) ? "UNMUTE" : "MUTE"); report.Say("REPORT"); race.off = !Here || !o.Knows; report.off = !Here || !o.Knows; r.gameObject.SetActive(true); r.SetAsLastSibling(); }
            public void Hide() { if (r.gameObject.activeSelf) r.gameObject.SetActive(false); }
        }
        /// <summary>On the large map, for the one whose name was tapped.</summary>
        void PersonOnMap(OpenOnline.Other o) { mapPerson ??= new PersonBox(this, sheet, B, B, 0, 14, 470); mapPerson.Show(o.who.id, o.who.slot, o.who.who.name); }
        void PersonAway() { chatPerson?.Hide(); mapPerson?.Hide(); }
    }
}
