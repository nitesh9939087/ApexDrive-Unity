using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ApexDrive
{
    // Everything that the work shows on the screen: the box beside the map with the goal or with what is next, the card after each job, the cards to choose from,
    // the page with the theory of the driving test, and the signs of the places on both maps.
    public sealed partial class RoamHud
    {
        static readonly Color Night = new Color(.05f, .06f, .07f, .82f), Deep = new Color(.028f, .034f, .044f, .95f), Edge = new Color(1, 1, 1, .2f);

        // --- The box beside the map ------------------------------------------------------------------------------------
        RectTransform task, extra; Shape taskFace, moodBar, moodBack, extraFace; Text taskTitle, taskNote, taskFar, taskClock; GameObject taskGo; readonly Text[] extras = new Text[3];
        int farStep = -1, clockStep = -1, hintSeen = -1, hintKind, hintWhich = -1, extraSeen = -1; float hintIn, extraIn; Job extraJob;

        void TaskBox()
        {
            task = Ui.Box(area, "Task", TR, TR, -16 - Small - 12, -82, 262, 92); Ui.Alone(task, true); taskFace = Ui.Panel(task, Night, 11, 6); Ui.Panel(Ui.Box(task, "Tag", L, L, 8, 0, 5, 68), Ui.Accent, 2, 4);
            taskTitle = Ui.Label(task, "", 23, Ui.Text, TL, 24, -8, 226, 30, TextAnchor.MiddleLeft, Ui.Face.Title, TL); taskNote = Ui.Label(task, "", 17, Ui.Muted, TL, 24, -36, 226, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, TL);
            taskFar = Ui.Label(task, "", 20, Ui.Accent, TL, 24, -60, 110, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); taskClock = Ui.Label(task, "", 20, Ui.Text, TL, 92, -60, 48, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL);
            var bar = Ui.Box(task, "Mood", BR, BR, -14, 15, 104, 9); moodBack = Ui.Panel(bar, Ui.Line, 4); moodBar = Ui.Panel(Ui.Box(bar, "Full", L, L, 0, 0, 104, 9), Ui.Green, 4);
            // While there is no goal the box says what is next, and a tap begins it.
            var go = Ui.Box(task, "Go", TR, TR, -10, -10, 46, 28); Ui.Panel(go, Ui.Accent, 7, 5); Ui.Label(Ui.Fill(go, "Word"), "GO", 19, Ui.OnAccent, TextAnchor.MiddleCenter, Ui.Face.Title); taskGo = go.gameObject; var tap = task.gameObject.AddComponent<Tap>(); tap.click = TaskTapped; tap.face = taskFace; task.gameObject.SetActive(false);
            // More lines about the work, beside the button to get out.
            extra = Ui.Box(area, "More", TR, TR, -16 - Small - 12 - 90, -82 - 92 - 5, 172, 32); Ui.Alone(extra); extraFace = Ui.Panel(extra, Night, 9, 5); for (int i = 0; i < extras.Length; i++) extras[i] = Ui.Label(extra, "", 17, Ui.Text, TL, 16, -4 - i * 24, 150, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); extra.gameObject.SetActive(false);
        }

        void TaskStep(Life l, bool hands, Vector3? goal)
        {
            bool job = hands && l.job != Job.None; hintIn -= Time.unscaledDeltaTime; if (hintIn <= 0) { hintIn = .25f; hintKind = hands && !job && goal == null ? l.Hint(out hintWhich) : 0; }
            int kind = goal == null && hands && !job ? hintKind : 0; bool on = hands && (goal != null || job || kind > 0); if (task.gameObject.activeSelf != on) task.gameObject.SetActive(on); ExtraStep(l, job); if (!on) { hintSeen = -1; return; }
            int seen = kind * 100 + hintWhich; if (kind == 0) hintSeen = -1;
            string head, note; if (goal != null) { head = l.hasGoal ? l.title : g.guideName; note = l.hasGoal ? l.note : "Marked on the map"; }
            else if (job) { head = Life.JobNames[(int)l.job]; note = l.choice != null ? "Tap one of the cards" : l.busy && l.working != null ? "Wait a moment" : "The next one comes at once"; }
            else if (kind == 1) { var f = Life.Firsts[hintWhich]; head = f.name; note = f.note; }
            else { head = "TASK OF THE DAY"; note = Life.Chores[l.save.task[hintWhich]].text; }
            if (taskTitle.text != head) { taskTitle.text = head; Fit(taskTitle, 23, kind == 1 ? 176 : 226); } if (taskNote.text != note) { taskNote.text = note; Fit(taskNote, 17, 226); }
            if (goal != null) { float line = (goal.Value - g.Here).magnitude, road = g.route.Has ? Mathf.Max(line, g.route.Long) : line; int step = Mathf.RoundToInt(road / 5); if (step != farStep) { farStep = step; taskFar.text = Metres(road); } }
            else if (job) { if (farStep != -2) { farStep = -2; taskFar.text = ""; } }
            else if (seen != hintSeen) { hintSeen = seen; farStep = -1; taskFar.text = "+" + (kind == 1 ? Life.Firsts[hintWhich].coins : Life.Chores[l.save.task[hintWhich]].coins); }
            bool tap = kind == 1 && Life.Firsts[hintWhich].coins > 0 && Leads(hintWhich); if (taskGo.activeSelf != tap) taskGo.SetActive(tap); if (taskFace.raycastTarget != kind > 0) taskFace.raycastTarget = kind > 0;
            // The bar: how the customer feels, what is left of the load, seconds, or how far the task is.
            float mood = l.mood >= 0 ? l.mood : l.left >= 0 ? l.job == Job.School ? l.left / 3 : Mathf.Clamp01(l.left / 90) : kind == 2 ? l.Far(hintWhich) : -1; if (!job && kind != 2) mood = -1; bool m = mood >= 0; if (moodBack.enabled != m) moodBack.enabled = moodBar.enabled = m;
            if (m) { moodBar.rectTransform.sizeDelta = new Vector2(Mathf.Round(104 * mood), 9); moodBar.Tone(kind == 2 ? Ui.Accent : mood > .6f ? Ui.Green : mood > .3f ? Ui.Accent : Ui.Red); }
            int clock = job && l.left >= 0 && l.job != Job.School ? Mathf.CeilToInt(l.left) : -1; if (clock != clockStep) { clockStep = clock; taskClock.text = clock < 0 ? "" : clock / 60 + ":" + (clock % 60).ToString("00"); taskClock.color = clock < 10 ? Ui.Red : Ui.Text; }
        }
        // Letters as large as they are meant to be, smaller when the words would not fit.
        static void Fit(Text t, int size, float wide) { t.fontSize = size; float w = t.preferredWidth; if (w > wide) t.fontSize = Mathf.Max(11, Mathf.FloorToInt(size * wide / w)); }

        void ExtraStep(Life l, bool job)
        {
            extraIn -= Time.unscaledDeltaTime; if (job && extraIn > 0 && extraJob == l.job) return; extraJob = job ? l.job : Job.None; extraIn = .3f; if (!job) { if (extra.gameObject.activeSelf) extra.gameObject.SetActive(false); extraSeen = -1; return; }
            int fed = Mathf.CeilToInt(l.save.fed / 60), whole = l.mood >= 0 ? Mathf.RoundToInt(l.mood * 100) : 0, stars = Mathf.RoundToInt(l.save.rating * 10), a = l.job == Job.Bus ? l.aboard : l.job == Job.Truck ? l.cargo > 0 ? (int)l.cargo * 101 + whole : 0 : l.job == Job.Medic ? whole : l.job == Job.Taxi ? stars : 0;
            int key = ((int)l.job * 7919 + a) * 131 + Mathf.Min(l.row, 99) * 17 + fed * 7; if (key == extraSeen) return; extraSeen = key; int n = 0; void Say(string t, Color c) { extras[n].text = t; extras[n].color = c; n++; }
            if (l.job == Job.Bus && l.vehicle != null) Say(l.aboard + " ON BOARD", Ui.Text); else if (l.job == Job.Truck && l.cargo > 0) Say(l.cargo.ToString("0", C) + " T    " + whole + " % WHOLE", Ui.Text); else if (l.job == Job.Medic && l.mood >= 0) Say("CONDITION " + whole + " %", Ui.Text); else if (l.job == Job.Taxi && stars > 0) Say((stars / 10f).ToString("0.0", C) + " STARS", Ui.Text);
            if (l.row > 1) Say("ROW " + l.row + "    +" + Mathf.RoundToInt(l.Streak * 100) + " %", Ui.Accent); if (fed > 0) Say("WELL FED " + fed + " MIN", Ui.Green); for (int i = n; i < extras.Length; i++) extras[i].text = "";
            if (extra.gameObject.activeSelf != n > 0) extra.gameObject.SetActive(n > 0); extra.sizeDelta = new Vector2(172, 8 + n * 24);
        }
        bool Leads(int first) { var f = Life.Firsts[first]; return f.job != Job.None || f.at != null; }
        /// <summary>A tap on the box: to the next first step, or to the page with the tasks.</summary>
        public void TaskTapped()
        {
            var l = g.life; if (l == null || g.busyHands) return; if (hintKind == 2 || hintKind == 1 && !Leads(hintWhich)) { LifeOpen(1); return; } if (hintKind != 1) return; FirstGo(hintWhich);
        }
        void FirstGo(int i) { var l = g.life; var f = Life.Firsts[i]; if (f.job != Job.None) { if (l.Begin(f.job)) g.Guide(null, null); } else if (f.at != null) { var p = l.Spot(f.at, Num3(g.Here)); if (p != null) g.Guide(F1Car.V(p.spot), p.name); } }
        static System.Numerics.Vector3 Num3(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);

        // --- The card after a piece of work --------------------------------------------------------------------------------
        struct Shown { public string title, note; public int coins, xp, streak, debt, level; public bool fed, gift; }
        readonly Shown[] results = new Shown[6]; int resultsHad, resultsSeen; RectTransform resultBox, resultLevelBox; CanvasGroup resultVeil; Text resultTitle, resultCoins, resultNote, resultMore, resultLevel; float resultAt = -9, resultFor;
        void ResultBuild()
        {
            resultBox = Ui.Box(area, "Result", T, T, -6, -112, 300, 138); Ui.Alone(resultBox); resultVeil = resultBox.gameObject.AddComponent<CanvasGroup>(); resultVeil.blocksRaycasts = false; Ui.Panel(resultBox, new Color(.03f, .037f, .048f, .9f), 13, 8); Ui.Panel(Ui.Fill(resultBox, "Edge"), new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, .7f), 13, 8, 2);
            resultTitle = Ui.Label(resultBox, "", 28, Ui.Text, T, 0, -24, 276, 34, TextAnchor.MiddleCenter, Ui.Face.Title); resultCoins = Ui.Label(resultBox, "", 42, Ui.Accent, T, 0, -60, 276, 46, TextAnchor.MiddleCenter, Ui.Face.Title); resultNote = Ui.Label(resultBox, "", 16, Ui.Muted, T, 0, -92, 272, 22); resultMore = Ui.Label(resultBox, "", 16, Ui.Green, T, 0, -115, 272, 22);
            resultLevelBox = Ui.Box(resultBox, "Level", B, T, 0, -6, 300, 40); Ui.Panel(resultLevelBox, new Color(.16f, .09f, .27f, .94f), 10, 6); resultLevel = Ui.Label(Ui.Fill(resultLevelBox, "Word"), "", 20, new Color(.86f, .74f, 1), TextAnchor.MiddleCenter, Ui.Face.Title); resultBox.gameObject.SetActive(false);
        }
        void ResultCame(Life.Result r)
        {
            results[resultsHad++ % results.Length] = new Shown { title = r.title, note = r.note, coins = r.coins, xp = r.xp, streak = r.streak, debt = r.debt, level = r.level, fed = r.fed, gift = r.gift }; if (resultsHad - resultsSeen > results.Length) resultsSeen = resultsHad - results.Length; if (r.gift || r.level > 0) g.sounds.Play("win_0", .4f);
        }
        void ResultStep()
        {
            float now = Time.unscaledTime, gone = now - resultAt; bool on = resultBox.gameObject.activeSelf; bool more = resultsSeen < resultsHad;
            if (more && (!on || gone > 1.3f))
            {
                var r = results[resultsSeen++ % results.Length]; resultTitle.text = r.title; Fit(resultTitle, 28, 272); resultCoins.text = "+" + r.coins.ToString("N0", C) + " COINS"; resultNote.text = r.note ?? ""; Fit(resultNote, 16, 276);
                string add = ""; void Put(string t) { add += add.Length > 0 ? "    " + t : t; } if (r.streak > 0) Put("ROW +" + r.streak + " %"); if (r.fed) Put("FED +10 %"); if (r.debt > 0) Put("<color=#ff5445>DEBT -" + r.debt + "</color>"); if (r.xp > 0) Put("<color=#adb8bf>" + r.xp + " XP</color>"); resultMore.text = add; Fit(resultMore, 16, 276);
                resultBox.sizeDelta = new Vector2(300, add.Length > 0 ? 134 : 110); bool up = r.level > 0; if (resultLevelBox.gameObject.activeSelf != up) resultLevelBox.gameObject.SetActive(up); if (up) { resultLevel.text = "LEVEL " + r.level + Opened(r.level); Fit(resultLevel, 20, 284); }
                resultAt = now; gone = 0; resultFor = 2.5f + (up ? .9f : 0); if (!on) resultBox.gameObject.SetActive(on = true);
            }
            if (!on) return; if (gone > resultFor) { resultBox.gameObject.SetActive(false); return; }
            float pop = Mathf.Clamp01(gone / .16f), alpha = Mathf.Min(pop, Mathf.Clamp01((resultFor - gone) / .3f)); if (resultVeil.alpha != alpha) resultVeil.alpha = alpha; if (pop < 1 || resultBox.localScale.x != 1) resultBox.localScale = Vector3.one * (pop < 1 ? 1.12f - .12f * pop : 1);
            var at = new Vector2(g.busyHands ? -270 : -6, -112); if (resultBox.anchoredPosition != at) resultBox.anchoredPosition = at;
        }
        // Which jobs a level opens.
        static string Opened(int level) { string s = null; for (int j = 2; j < Life.From.Length; j++) if (Life.From[j] == level) s = s == null ? Life.JobNames[j] : s + ", " + Life.JobNames[j]; return s == null ? ":  EVERY JOB PAYS MORE" : ":  " + s + " IS OPEN"; }

        // --- Cards to choose from ------------------------------------------------------------------------------------------
        RectTransform choiceBox, choiceTime; Text choiceTitle; readonly RectTransform[] choiceCards = new RectTransform[3]; readonly Shape[] choiceEdges = new Shape[3]; readonly Text[] choiceHeads = new Text[3], choiceSmalls = new Text[3], choicePays = new Text[3]; int choiceSeen = -1, choicePick = -1; float choiceLong;
        void ChoiceBuild()
        {
            const float w = 206, h = 148, gap = 10; choiceBox = Ui.Box(area, "Choice", M, M, 0, 26, 3 * w + 2 * gap, h + 40); Ui.Alone(choiceBox, true); var head = Ui.Box(choiceBox, "Head", T, T, 0, 0, 360, 34); Ui.Panel(head, Deep, 9, 6); choiceTitle = Ui.Label(Ui.Fill(head, "Word"), "", 22, Ui.Text, TextAnchor.MiddleCenter, Ui.Face.Title);
            choiceTime = Ui.Box(head, "Time", B, B, 0, 1, 340, 3); Ui.Panel(choiceTime, Ui.Accent, 1);
            for (int i = 0; i < 3; i++)
            {
                int k = i; var r = choiceCards[i] = Ui.Box(choiceBox, "Card " + (i + 1), M, B, 0, -(h + 40) * .5f, w, h); var face = Ui.Panel(r, Deep, 12, 0, 0, true); choiceEdges[i] = Ui.Panel(Ui.Fill(r, "Edge"), Edge, 12, 0, 2.5f);
                var tag = Ui.Ring(Ui.Box(r, "Number", TR, TR, -9, -9, 26, 26), Ui.Raised, 26); Ui.Label(tag.transform, (i + 1).ToString(), 17, Ui.Text, M, 0, 0, 26, 26, TextAnchor.MiddleCenter, Ui.Face.Title);
                choiceHeads[i] = Ui.Label(r, "", 25, Ui.Text, TL, 14, -10, w - 52, 32, TextAnchor.MiddleLeft, Ui.Face.Title, TL); choiceSmalls[i] = Ui.Label(r, "", 16, Ui.Muted, TL, 14, -46, w - 26, 62, TextAnchor.UpperLeft, Ui.Face.Bold, TL); choicePays[i] = Ui.Label(r, "", 26, Ui.Accent, BL, 14, 8, w - 26, 32, TextAnchor.MiddleLeft, Ui.Face.Title, BL);
                var t = r.gameObject.AddComponent<Tap>(); t.face = face; t.click = () => g.life?.Pick(k);
            }
            choiceBox.gameObject.SetActive(false);
        }
        void ChoiceStep(Life l)
        {
            var c = l?.choice; bool on = c != null && !g.busyHands && !g.photo; if (choiceBox.gameObject.activeSelf != on) choiceBox.gameObject.SetActive(on); if (!on) return;
            if (choiceSeen != l.choices) { choiceSeen = l.choices; choicePick = -1; choiceTitle.text = c.title; choiceLong = Mathf.Max(c.time, .01f); for (int i = 0; i < 3; i++) { bool there = i < c.n; choiceCards[i].gameObject.SetActive(there); if (!there) continue; choiceCards[i].anchoredPosition = new Vector2((i - (c.n - 1) * .5f) * 216, choiceCards[i].anchoredPosition.y); choiceHeads[i].text = c.head[i]; Fit(choiceHeads[i], 25, 154); choiceSmalls[i].text = c.small[i]; Fit(choiceSmalls[i], 16, 182); choicePays[i].text = c.pay[i] + " COINS"; } }
            if (choicePick != c.pick) { choicePick = c.pick; for (int i = 0; i < c.n; i++) choiceEdges[i].Tone(i == c.pick ? Ui.Accent : Edge); }
            float wide = c.time > 0 ? Mathf.Round(340 * Mathf.Clamp01(c.time / choiceLong)) : 0; if (choiceTime.sizeDelta.x != wide) choiceTime.sizeDelta = new Vector2(wide, 3);
            var k = Keyboard.current; if (k != null) { if (k.digit1Key.wasPressedThisFrame) l.Pick(0); else if (k.digit2Key.wasPressedThisFrame) l.Pick(1); else if (k.digit3Key.wasPressedThisFrame) l.Pick(2); else if (k.tabKey.wasPressedThisFrame) l.Next(); } var p = Gamepad.current; if (p != null && p.dpad.right.wasPressedThisFrame) l.Next();
        }

        // --- The theory of the driving test ------------------------------------------------------------------------------------
        RectTransform quizPage; Text quizHead, quizAsk, quizWhy; readonly Tap[] quizTaps = new Tap[3]; readonly Shape[] quizDots = new Shape[Life.Asks]; Tap quizOn; int quizSeen = -1; bool quizOpen; readonly bool?[] quizWas = new bool?[Life.Asks];
        void QuizBuild()
        {
            quizPage = Ui.Fill(drawer.parent, "Theory"); Ui.Alone(quizPage, true); var veil = Ui.Panel(Ui.Fill(quizPage, "Veil", -400, -60, -400, -60), new Color(0, 0, 0, .62f), 0, 0, 0, true); veil.round = 0; var box = Ui.Box(quizPage, "Box", M, M, 0, 0, 760, 500); Ui.Panel(box, Deep, 18, 0, 0, true); Ui.Panel(Ui.Fill(box, "Edge", -1, -1, -1, -1), new Color(1, 1, 1, .3f), 19, 0, 2.5f); Ui.Panel(Ui.Box(box, "Tag", TL, TL, 30, -26, 6, 44), Ui.Accent, 2, 7);
            Ui.Label(box, "DRIVING SCHOOL", 38, Ui.Text, TL, 50, -22, 400, 50, TextAnchor.MiddleLeft, Ui.Face.Title, TL); quizHead = Ui.Label(box, "", 19, Ui.Muted, TL, 50, -68, 400, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); for (int i = 0; i < quizDots.Length; i++) quizDots[i] = Ui.Ring(Ui.Box(box, "Dot", TR, M, -120 - (quizDots.Length - 1 - i) * 26, -48, 16, 16), Ui.Line, 16);
            quizAsk = Ui.Label(box, "", 28, Ui.Text, T, 0, -124, 700, 40, TextAnchor.MiddleCenter, Ui.Face.Bold);
            for (int i = 0; i < 3; i++) { int k = i; quizTaps[i] = Ui.Button(box, "", T, T, 0, -162 - i * 70, 640, 60, () => { if (g.life?.quiz == null) return; if (g.life.quiz.told) g.life.Further(); else g.life.Answer(k); }, false, 25); }
            quizWhy = Ui.Label(box, "", 20, Ui.Text, BL, 62, 28, 430, 60, TextAnchor.MiddleLeft, Ui.Face.Text, BL); quizWhy.horizontalOverflow = HorizontalWrapMode.Wrap; quizOn = Ui.Button(box, "NEXT", BR, BR, -60, 28, 180, 60, () => g.life?.Further(), true, 28);
            var close = Ui.Box(box, "Close", TR, M, -42, -46, 60, 60); var ring = Ui.Ring(close, Ui.Raised, 60); ring.raycastTarget = true; Cross(close, 11, Ui.Text); var t = close.gameObject.AddComponent<Tap>(); t.sound = "back_0"; t.click = () => QuizLeave(); quizPage.gameObject.SetActive(false);
        }
        /// <summary>He does not want to be asked now: the test is over, and can be begun again at any time.</summary>
        bool QuizLeave() { if (!quizOpen) return false; g.life?.Stop(); return true; }
        void QuizStep(Life l)
        {
            var q = l?.quiz; bool on = q != null && open == Page.None; if (on != quizOpen) { quizOpen = on; quizPage.gameObject.SetActive(on); g.busyHands = on || open != Page.None; if (on) { g.input.Free(); Array.Clear(quizWas, 0, quizWas.Length); } quizSeen = -1; } if (!on) return; g.busyHands = true;
            var k = Keyboard.current; if (k != null) { int a = k.digit1Key.wasPressedThisFrame ? 0 : k.digit2Key.wasPressedThisFrame ? 1 : k.digit3Key.wasPressedThisFrame ? 2 : -1; if (q.told) { if (a >= 0 || k.enterKey.wasPressedThisFrame || k.hKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame) l.Further(); } else if (a >= 0) l.Answer(a); q = l.quiz; if (q == null) return; }
            if (quizSeen == l.quizzes) return; quizSeen = l.quizzes; var now = q.now; if (q.number == 0 && !q.told) Array.Clear(quizWas, 0, quizWas.Length); if (q.told) { quizWas[q.number] = q.right; g.sounds.Play(q.right ? "pop_0" : "back_0", .6f); }
            quizHead.text = "THEORY   " + (q.number + 1) + " OF " + Life.Asks + (q.number == 0 && !q.told ? "   " + (Life.Asks - Life.MayMiss) + " RIGHT ANSWERS ARE ENOUGH" : ""); quizAsk.text = now.ask; Fit(quizAsk, 28, 690); for (int i = 0; i < quizDots.Length; i++) quizDots[i].Tone(quizWas[i] == true ? Ui.Green : quizWas[i] == false ? Ui.Red : i == q.number ? Ui.Accent : new Color(1, 1, 1, .2f));
            for (int i = 0; i < 3; i++) { bool there = i < now.answers.Length; quizTaps[i].gameObject.SetActive(there); if (!there) continue; quizTaps[i].Say((i + 1) + "    " + now.answers[i]); bool right = q.told && i == now.right, wrong = q.told && i == q.picked && !right; quizTaps[i].face.Tone(right ? new Color(.12f, .5f, .26f, .96f) : wrong ? new Color(.55f, .16f, .13f, .96f) : Ui.Raised); quizTaps[i].word.color = q.told && !right && !wrong ? Ui.Muted : Ui.Text; }
            quizWhy.text = q.told ? (q.right ? "<color=#40e673>RIGHT.</color>  " : "<color=#ff5445>NOT QUITE.</color>  ") + now.why : ""; if (quizOn.gameObject.activeSelf != q.told) quizOn.gameObject.SetActive(q.told); quizOn.Say(q.number + 1 < Life.Asks ? "NEXT" : "READY");
        }

        // --- Places on the maps --------------------------------------------------------------------------------------------------
        sealed class Spot { public Vector2 at; public string name; public int group; public Picto sign; public Color tone; public Job job; public RectTransform small, large; public Pictogram face; } readonly List<Spot> spots = new List<Spot>();
        static readonly string[] Groups = { "TRAVEL", "PETROL", "WORK", "TOWN" }; int group; readonly Tap[] groupTaps = new Tap[4]; RectTransform groupRows; readonly List<Action> groupFresh = new List<Action>();
        void SpotsFresh()
        {
            foreach (var s in spots) { if (s.small) Destroy(s.small.gameObject); if (s.large) Destroy(s.large.gameObject); } spots.Clear(); var m = g.map; var l = g.life; if (m == null || l == null) return;
            void Add(System.Numerics.Vector3 at, string name, int group, Picto sign, Color tone, Job job = Job.None) => spots.Add(new Spot { at = new Vector2(at.X, at.Z), name = name, group = group, sign = sign, tone = tone, job = job });
            foreach (var p in m.Places.all) { if (p.kind == PlaceKind.Bus || p.kind == PlaceKind.Cargo || p.kind == PlaceKind.Yard || p.kind == PlaceKind.Home || p.kind == PlaceKind.Shop) continue; Add(p.spot, p.name, p.kind == PlaceKind.Fuel ? 1 : 3, Pictogram.For(p.kind), Pictogram.Tone(p.kind)); }
            for (var j = Job.School; j <= Job.Police; j++) { var y = l.Yard(j); if (y.name != null) Add(new System.Numerics.Vector3(y.x, y.y, y.z), j == Job.School ? "DRIVING SCHOOL" : Life.JobNames[(int)j], 2, Pictogram.For(j), Pictogram.Tone(j), j); }
            foreach (var e in l.estates) if (l.Owns(e)) Add(e.kerb, e.name, 3, e.shop ? Picto.Coin : Picto.Home, Pictogram.Tone(e.shop ? PlaceKind.Shop : PlaceKind.Home));
            foreach (var s in spots)
            {
                // On the small map the yard of a job that lies at another place shows only once.
                bool twice = false; foreach (var o in spots) if (o != s && o.group != 2 && s.group == 2 && (o.at - s.at).sqrMagnitude < 15 * 15) twice = true; if (!twice) { s.small = Ui.Box(slip, "Place", M, M, 0, 0, 4, 4); Pictogram.Make(s.small, s.sign, M, 0, 0, 19, s.tone); s.small.gameObject.SetActive(false); }
                s.large = Ui.Box(marks, "Place", M, M, 0, 0, 4, 4); s.face = Pictogram.Make(s.large, s.sign, M, 0, 0, 24, s.tone);
            }
            GroupShow();
        }
        partial void WorkMaps(Vector3 here, float scale) { const float Rim = Small * .5f - 12; for (int i = 0; i < spots.Count; i++) { var s = spots[i]; if (!s.small) continue; var d = (s.at - new Vector2(here.x, here.z)) * scale; bool on = Mathf.Abs(d.x) < Rim && Mathf.Abs(d.y) < Rim; if (s.small.gameObject.activeSelf != on) s.small.gameObject.SetActive(on); if (on) s.small.anchoredPosition = d; } }
        /// <summary>A tap on the large map: the sign that is meant, if it shows now.</summary>
        bool SpotAt(Vector2 world, out Vector2 at, out string name)
        {
            at = default; name = null; float least = 15; var tap = world / Wide * (Large * .5f); foreach (var s in spots) { if (!s.large || !s.large.gameObject.activeSelf) continue; float d = (s.large.anchoredPosition - tap).magnitude; if (d < least) { least = d; at = s.at; name = s.name; } } return name != null;
        }
        /// <summary>What the list of places and the large map show: where to travel, petrol, work, or the rest of the town.</summary>
        public void Group(int k) { group = k; GroupShow(); }
        void GroupShow()
        {
            if (!groupRows) return; for (int i = 0; i < groupTaps.Length; i++) groupTaps[i].Strong(i == group); zoneRows.gameObject.SetActive(group == 0); groupRows.gameObject.SetActive(group != 0); foreach (Transform t in groupRows) Destroy(t.gameObject); int n = 0; var here = new Vector2(g.Here.x, g.Here.z);
            foreach (var s in spots)
            {
                bool on = group == 0 ? s.group == 1 || s.sign == Picto.Home : s.group == group; s.large.gameObject.SetActive(on); s.large.localScale = Vector3.one * (group == 0 ? .68f : 1); s.large.anchoredPosition = s.at / Wide * (Large * .5f); if (!on || group == 0) continue; var q = s;
                var tap = Half(groupRows, "", n % 2, -(n / 2) * 56, 50, () => Pick(q.at, q.name), 19); bool locked = s.job != Job.None && g.life != null && !g.life.May(s.job); Pictogram.Make(tap.transform, locked ? Picto.Lock : s.sign, L, 28, 0, 32, locked ? Ui.Muted : s.tone); Ui.Label(tap.transform, s.name, 18, Ui.Text, L, 52, 9, 190, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, L); string more = locked ? g.life.Needs(s.job) : Metres((s.at - here).magnitude); Ui.Label(tap.transform, more, 15, locked ? Ui.Red : Ui.Muted, L, 52, -11, 190, 18, TextAnchor.MiddleLeft, Ui.Face.Bold, L); n++;
            }
            // In the town they lie close together: pushed apart a little, until one can see and hit each of them.
            if (group != 0) for (int again = 0; again < 24; again++) for (int i = 0; i < spots.Count; i++) for (int j = 0; j < i; j++) { var a = spots[i].large; var b = spots[j].large; if (!a.gameObject.activeSelf || !b.gameObject.activeSelf) continue; var d = a.anchoredPosition - b.anchoredPosition; float l = d.magnitude; if (l >= 25) continue; d = l < .1f ? Vector2.up : d / l; a.anchoredPosition += d * (25 - l) * .5f; b.anchoredPosition -= d * (25 - l) * .5f; }
        }
        RectTransform zoneRows;
        /// <summary>The page PLACES of the large map: four words above, and below them either the places to travel to or those of one kind.</summary>
        RectTransform PlacesPage()
        {
            var page = tabs[0].transform; var bar = Ui.Box(page, "Groups", TL, TL, 0, 0, 0, 44); bar.anchorMax = new Vector2(1, 1); bar.offsetMax = new Vector2(0, 0);
            for (int i = 0; i < 4; i++) { int k = i; var t = groupTaps[i] = Ui.Button(bar, Groups[i], BL, BL, 0, 0, 10, 44, () => Group(k), false, 17); var r = (RectTransform)t.transform; r.anchorMin = new Vector2(i / 4f, 0); r.anchorMax = new Vector2((i + 1) / 4f, 1); r.offsetMin = new Vector2(i == 0 ? 0 : 3, 0); r.offsetMax = new Vector2(i == 3 ? 0 : -3, 0); }
            groupRows = Ui.Fill(page, "Kind", 0, 0, 0, 54); zoneRows = Ui.Fill(page, "Travel", 0, 0, 0, 54); return zoneRows;
        }

        // --- Where the parts join in ------------------------------------------------------------------------------------------------
        GameObject badge; float badgeIn;
        partial void WorkHud(Transform canvas)
        {
            ResultBuild(); ChoiceBuild(); QuizBuild(); var life = side.Find("Round LIFE"); if (!life) return; var b = Ui.Ring(Ui.Box(life, "News", TR, M, -10, -10, 20, 20), Ui.Red, 20); badge = b.gameObject; badge.SetActive(false);
        }
        partial void WorkHudFresh()
        {
            var l = g.life; resultsSeen = resultsHad; resultBox.gameObject.SetActive(false); choiceBox.gameObject.SetActive(false); choiceSeen = quizSeen = extraSeen = hintSeen = -1; if (l == null) return;
            l.Done = ResultCame; l.Bought = Bought; l.Opens = Opens; SpotsFresh();
        }
        partial void WorkHudStep(float real)
        {
            var l = g.life; ResultStep(); ChoiceStep(l); QuizStep(l); badgeIn -= real; if (badgeIn > 0 || !badge) return; badgeIn = .5f; bool on = l != null && l.Ripes > 0; if (badge.activeSelf != on) badge.SetActive(on);
        }
        /// <summary>How many cars and parts of cars he has bought so far.</summary>
        int Bought() { var s = g.save; int n = 0; foreach (bool b in s.bought) if (b) n++; foreach (int u in s.tuned) n += u; foreach (int u in s.upgrades) n += u; return n; }
        void Opens(string page) { if (page == "cars") { if (open != Page.Cars) Drawer(Page.Cars); } else { LifeOpen(page == "bank" ? 4 : 2); if (page == "clothes") LifeDown(330); } }
    }
}
