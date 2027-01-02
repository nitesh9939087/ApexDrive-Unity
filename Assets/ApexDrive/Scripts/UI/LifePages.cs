using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    // The drawer MY LIFE: jobs, first steps and tasks, the own person, houses and shops, the bank. Each page rolls when it is longer than the screen.
    public sealed partial class RoamHud
    {
        static readonly string[] LifeTabs = { "JOBS", "TASKS", "ME", "HOUSES", "BANK" }; const int LifePages_ = 5; const float LifeWide = DrawerWide - 52;
        readonly GameObject[] lifePages = new GameObject[LifePages_]; readonly RectTransform[] lifeAll = new RectTransform[LifePages_]; readonly Tap[] lifeTaps = new Tap[LifePages_]; readonly List<Action>[] lifeFresh = new List<Action>[LifePages_]; int lifeTab; float lifeIn; Shape taskNews;

        void LifeBuild()
        {
            float each = (LifeWide - 4 * 6) / LifePages_; for (int i = 0; i < LifePages_; i++) { int k = i; lifeFresh[i] = new List<Action>(); lifeTaps[i] = Ui.Button(lifePage, LifeTabs[i], TL, TL, i * (each + 6), 0, each, 48, () => { lifeTab = k; LifeFresh(); }, false, 20); lifePages[i] = Roll(lifePage, LifeTabs[i], 60, out lifeAll[i]); }
            taskNews = Ui.Ring(Ui.Box(lifeTaps[1].transform, "News", TR, M, -8, -6, 14, 14), Ui.Red, 14); JobsBuild(lifeAll[0]); TasksBuild(lifeAll[1]); MeBuild(lifeAll[2]); HousesBuild(lifeAll[3]); BankBuild(lifeAll[4]); lifePage.gameObject.SetActive(false);
        }
        // A window in which a long page rolls up and down under the thumb.
        static GameObject Roll(Transform to, string name, float top, out RectTransform all)
        {
            var window = Ui.Fill(to, name, -10, -16, -10, top); window.gameObject.AddComponent<RectMask2D>(); var hit = window.gameObject.AddComponent<Image>(); hit.color = Color.clear; var roll = window.gameObject.AddComponent<ScrollRect>(); all = Ui.Box(window, "All", TL, TL, 10, 0, LifeWide, 100);
            roll.content = all; roll.viewport = window; roll.horizontal = false; roll.movementType = ScrollRect.MovementType.Elastic; roll.elasticity = .08f; roll.decelerationRate = .12f; roll.scrollSensitivity = 30; return window.gameObject;
        }
        static void Tall(RectTransform all, float high) { if (Mathf.Abs(all.sizeDelta.y - high) > .5f) all.sizeDelta = new Vector2(LifeWide, high); }
        static Text Head(Transform to, string word, float y) => Ui.Label(to, word, 17, Ui.Muted, TL, 2, y, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL);

        /// <summary>Opens the drawer on one of its pages: 0 jobs, 1 tasks, 2 the person, 3 houses, 4 the bank.</summary>
        public void LifeOpen(int page) { lifeTab = Mathf.Clamp(page, 0, LifePages_ - 1); if (open != Page.Life) Drawer(Page.Life); if (open == Page.Life) LifeFresh(); }
        /// <summary>Rolls the open page down so far.</summary>
        public void LifeDown(float y) { var a = lifeAll[lifeTab]; a.anchoredPosition = new Vector2(10, Mathf.Clamp(y, 0, Mathf.Max(0, a.sizeDelta.y - 560))); }
        void LifeFresh()
        {
            var l = g.life; if (l == null) return; for (int i = 0; i < LifePages_; i++) { if (lifePages[i].activeSelf != (i == lifeTab)) { lifePages[i].SetActive(i == lifeTab); if (i == lifeTab) lifeAll[i].anchoredPosition = new Vector2(10, 0); } lifeTaps[i].Strong(i == lifeTab); }
            drawerNote.text = g.save.credits.ToString("N0", C) + " COINS"; bool news = l.Ripes > 0; if (taskNews.gameObject.activeSelf != news) taskNews.gameObject.SetActive(news); foreach (var f in lifeFresh[lifeTab]) f();
        }
        void LifePageStep() { lifeIn -= Time.unscaledDeltaTime; if (lifeIn > 0) return; lifeIn = 1; LifeFresh(); }
        // Closes the drawer and lets the line lead there; a job that was going on is over then.
        void Lead(System.Numerics.Vector3 to, string name) { Close(false); var l = g.life; if (l != null && l.job != Job.None) l.Stop(); g.Guide(F1Car.V(to), name); }
        void LeadTo(PlaceKind kind) { var p = g.map.Places.Nearest(kind, Num3(g.Here)); if (p != null) Lead(p.spot, p.name); }

        // --- Jobs --------------------------------------------------------------------------------------------------------
        static readonly string[] JobWords =
        {
            "", "5 questions, then 6 corners. Opens most jobs.", "Choose who you drive. Gentle driving brings stars and tips.", "Parcels or hot food. The last steps are on foot.", "Repair cars, bring petrol, wake up batteries.",
            "Nine stops round the town. Stop close to the kerb.", "Choose a load and bring it there in one piece.", "Help people on the spot, then gently to the hospital.", "Stop who drives too fast, catch who runs away.",
        };
        void JobsBuild(RectTransform all)
        {
            const float h = 102, gap = 8; var cards = new List<(Job job, RectTransform card)>(); for (var i = Job.School; i <= Job.Police; i++)
            {
                var j = i; var r = Ui.Box(all, Life.JobNames[(int)j], TL, TL, 0, 0, LifeWide, h); Ui.Panel(r, Ui.Glass, 11); var edge = Ui.Panel(Ui.Fill(r, "Edge"), Edge, 11, 0, 2); var sign = Pictogram.Make(r, Pictogram.For(j), L, 42, 0, 56, Pictogram.Tone(j));
                Ui.Label(r, Life.JobNames[(int)j], 25, Ui.Text, TL, 82, -8, 240, 32, TextAnchor.MiddleLeft, Ui.Face.Title, TL); var words = Ui.Label(r, JobWords[(int)j], 15, Ui.Muted, TL, 82, -39, 262, 38, TextAnchor.UpperLeft, Ui.Face.Text, TL); words.horizontalOverflow = HorizontalWrapMode.Wrap; words.lineSpacing = .9f;
                var count = Ui.Label(r, "", 16, Ui.Accent, BL, 82, 6, 270, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, BL); var b = Ui.Button(r, "START", R, R, -12, 0, 118, 62, () => JobTap(j), false, 23); cards.Add((j, r));
                lifeFresh[0].Add(() =>
                {
                    var l = g.life; var s = l.save; bool on = l.job == j, may = l.May(j); int n = j == Job.Taxi ? s.trips : j == Job.Courier ? s.parcels : j == Job.Service ? s.fixes : j == Job.Bus ? s.riders : j == Job.Truck ? s.loads : j == Job.Medic ? s.patients : s.arrests;
                    string done = n < 0 ? "" : "   <color=#adb8bf>" + n.ToString("N0", C) + (j == Job.Taxi ? " RIDE" : j == Job.Courier ? " PARCEL" : j == Job.Service ? " CAR" : j == Job.Bus ? " PASSENGER" : j == Job.Truck ? " LOAD" : j == Job.Medic ? " PATIENT" : " ARREST") + (n == 1 ? "" : "S") + "</color>";
                    count.text = j == Job.School ? s.licence ? "<color=#40e673>YOU HAVE THE LICENCE</color>" : "600 COINS WHEN YOU PASS" : !may ? "<color=#ff5445>" + l.Needs(j) + "</color>   ~" + l.PerMinute(j) + " / MIN" : "~" + l.PerMinute(j) + " / MIN" + done;
                    b.Say(on ? "STOP" : may ? "START" : "LOCKED"); b.Strong(!on && may); b.word.color = on ? Ui.Text : may ? Ui.OnAccent : Ui.Muted; edge.Tone(on ? Ui.Accent : Edge); sign.Show(may ? Pictogram.For(j) : Picto.Lock); sign.Tone(may ? Pictogram.Tone(j) : new Color(.42f, .46f, .5f), new Color(.05f, .055f, .065f));
                });
            }
            var note = Ui.Label(all, "Work begins in the yard of each job. The line on the map leads there. Several good jobs in a row pay up to 25 % more, a meal in a cafe 10 %.", 16, Ui.Muted, TL, 2, 0, LifeWide - 6, 66, TextAnchor.UpperLeft, Ui.Face.Text, TL); note.horizontalOverflow = HorizontalWrapMode.Wrap;
            // The driving test stands first as long as he needs it, then last.
            lifeFresh[0].Add(() => { bool has = g.life.save.licence; for (int i = 0; i < cards.Count; i++) { int at = !has ? i : cards[i].job == Job.School ? cards.Count - 1 : i - 1; cards[i].card.anchoredPosition = new Vector2(0, -at * (h + gap)); } note.rectTransform.anchoredPosition = new Vector2(2, -cards.Count * (h + gap) - 2); Tall(all, cards.Count * (h + gap) + 84); });
        }
        void JobTap(Job j) { var l = g.life; if (l == null) return; if (l.job == j) { l.Stop(); Close(false); return; } if (!l.Begin(j)) { LifeFresh(); return; } g.Guide(null, null); Close(false); }

        // --- Tasks ---------------------------------------------------------------------------------------------------------
        // One line of a list: a sign, words, something at the right, and a bar below the words when there is a way to go.
        sealed class TaskRow { public RectTransform r; public Pictogram sign; public Text name, right; public Shape bar, back, edge; public Tap tap; }
        TaskRow Row_(RectTransform all, string button, Action click)
        {
            var t = new TaskRow { r = Ui.Box(all, "Row", TL, TL, 0, 0, LifeWide, 54) }; Ui.Panel(t.r, Ui.Glass, 9); t.edge = Ui.Panel(Ui.Fill(t.r, "Edge"), new Color(1, 1, 1, .1f), 9, 0, 1.5f); t.sign = Pictogram.Make(t.r, Picto.Star, L, 30, 0, 34, Ui.Muted);
            t.name = Ui.Label(t.r, "", 18, Ui.Text, L, 58, 7, 290, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, L); t.right = Ui.Label(t.r, "", 18, Ui.Accent, R, -16, 0, 110, 24, TextAnchor.MiddleRight, Ui.Face.Bold, R); var bar = Ui.Box(t.r, "Bar", L, L, 58, -14, 286, 6); t.back = Ui.Panel(bar, Ui.Line, 3); t.bar = Ui.Panel(Ui.Box(bar, "Full", L, L, 0, 0, 0, 6), Ui.Accent, 3);
            if (button != null) { t.tap = Ui.Button(t.r, button, R, R, -8, 0, 104, 40, click, true, 20); } return t;
        }
        static void Fill(TaskRow t, Picto sign, Color tone, string name, string right, float share, bool done)
        {
            t.sign.Show(done ? Picto.Check : sign); t.sign.Tone(done ? new Color(.2f, .7f, .38f) : tone, done ? Color.white : new Color(.05f, .055f, .065f)); if (t.name.text != name) { t.name.text = name; Fit(t.name, 18, 290); } t.name.color = done ? Ui.Muted : Ui.Text; t.right.text = right; t.right.color = done ? Ui.Green : Ui.Accent;
            bool bar = !done && share >= 0; t.back.enabled = t.bar.enabled = bar; t.name.rectTransform.anchoredPosition = new Vector2(58, bar ? 7 : 0); if (bar) { t.bar.rectTransform.sizeDelta = new Vector2(Mathf.Round(286 * Mathf.Clamp01(share)), 6); t.bar.enabled = share > .005f; }
        }
        static Picto SignOf(Deed d) => d switch { Deed.Ride or Deed.Perfect => Picto.Taxi, Deed.Parcel or Deed.Quick => Picto.Post, Deed.Repair => Picto.Garage, Deed.Rider => Picto.Bus, Deed.Load => Picto.Truck, Deed.Patient => Picto.Hospital, Deed.Coins => Picto.Coin, Deed.Row => Picto.Work, Deed.Walk => Picto.Walk, Deed.Fill => Picto.Fuel, Deed.Meal => Picto.Cafe, Deed.PayDay => Picto.Clock, Deed.Visit => Picto.Home, Deed.Drift or Deed.Jump or Deed.Trap => Picto.Star, _ => Picto.Road };
        static readonly Picto[] MedalSigns = { Picto.Road, Picto.Road, Picto.Taxi, Picto.Post, Picto.Garage, Picto.Bus, Picto.Truck, Picto.Hospital, Picto.Coin, Picto.Star, Picto.Home, Picto.Clock };
        static readonly Picto[] FirstSigns = { Picto.Walk, Picto.School, Picto.Taxi, Picto.Fuel, Picto.Post, Picto.Car, Picto.Garage, Picto.Star };
        void TasksBuild(RectTransform all)
        {
            const float step = 60; var firstHead = Head(all, "", 0); var first = new TaskRow[2]; first[0] = Row_(all, "GO", () => { int k = g.life.NextFirst; if (k < 0) return; if (!Leads(k)) { if (k == Life.Firsts.Length - 1) LifeOpen(0); else Close(false); return; } Close(false); FirstGo(k); }); first[1] = Row_(all, null, null);
            var dayHead = Head(all, "", 0); var days = new TaskRow[LifeSave.Tasks]; for (int i = 0; i < days.Length; i++) days[i] = Row_(all, null, null);
            var week = Ui.Box(all, "Week", TL, TL, 0, 0, LifeWide, 46); Ui.Panel(week, new Color(.16f, .12f, .03f, .8f), 9); var weekWord = Ui.Label(week, "", 17, Ui.Text, L, 16, 0, 260, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, L); var dots = new Shape[Life.Week]; for (int i = 0; i < dots.Length; i++) dots[i] = Ui.Ring(Ui.Box(week, "Day", R, M, -24 - (dots.Length - 1 - i) * 26, 0, 18, 18), Ui.Line, 18);
            var medalHead = Head(all, "", 0); var medals = new TaskRow[Life.Medals.Length]; for (int i = 0; i < medals.Length; i++) { int k = i; medals[i] = Row_(all, "CLAIM", () => { if (g.life.Claim(k)) LifeFresh(); }); }
            lifeFresh[1].Add(() =>
            {
                var l = g.life; var s = l.save; float y = 0; void Put(RectTransform r, float high) { r.anchoredPosition = new Vector2(r.anchoredPosition.x, y); y -= high; }
                // The next two first steps, then no more of them.
                int next = l.NextFirst, done = 0; for (int i = 0; i < Life.Firsts.Length; i++) if ((s.first >> i & 1) != 0) done++; firstHead.gameObject.SetActive(next >= 0); first[0].r.gameObject.SetActive(next >= 0); int after = next < 0 ? -1 : next + 1; while (after >= 0 && after < Life.Firsts.Length && (s.first >> after & 1) != 0) after++; if (after >= Life.Firsts.Length) after = -1; first[1].r.gameObject.SetActive(after >= 0);
                if (next >= 0) { var f = Life.Firsts[next]; firstHead.text = "FIRST STEPS   " + done + " OF " + Life.Firsts.Length; Put(firstHead.rectTransform, 24); Fill(first[0], FirstSigns[next], Ui.Accent, f.name + "\n<size=14><color=#adb8bf>" + f.note + "   +" + f.coins + "</color></size>", "", -1, false); first[0].edge.Tone(Ui.Accent); first[0].tap.Say(Leads(next) ? "GO" : "OK"); Put(first[0].r, step); }
                if (after >= 0) { Fill(first[1], FirstSigns[after], Ui.Muted, Life.Firsts[after].name, "+" + Life.Firsts[after].coins, -1, false); first[1].name.color = Ui.Muted; Put(first[1].r, step); } if (next >= 0) y -= 8;
                dayHead.text = (s.paid & 7) == 7 ? "TODAY: ALL DONE. NEW TASKS TOMORROW" : "TODAY   +" + Life.AllThree + " FOR ALL THREE"; Put(dayHead.rectTransform, 24); for (int i = 0; i < days.Length; i++) { var c = Life.Chores[s.task[i]]; bool paid = l.Paid_(i); Fill(days[i], SignOf(c.deed), Ui.Accent, c.text, paid ? "DONE" : "+" + c.coins, l.Far(i), paid); Put(days[i].r, step); }
                int day = s.days % Life.Week; weekWord.text = Life.WeekCoins.ToString("N0", C) + " COINS ON DAY " + Life.Week; for (int i = 0; i < dots.Length; i++) dots[i].Tone(i < day ? Ui.Accent : new Color(1, 1, 1, .18f)); Put(week, 62);
                int had = 0; for (int i = 0; i < medals.Length; i++) if (l.Claimed(i)) had++; medalHead.text = "MILESTONES   " + had + " OF " + medals.Length; Put(medalHead.rectTransform, 24);
                // First what waits for him, then what is on its way, at the end what he has.
                for (int pass = 0; pass < 3; pass++) for (int i = 0; i < medals.Length; i++)
                {
                    bool ripe = l.Ripe(i), claimed = l.Claimed(i); if (pass != (ripe ? 0 : claimed ? 2 : 1)) continue; var m = Life.Medals[i]; float have = m.has(l); Fill(medals[i], MedalSigns[i], ripe ? Ui.Accent : new Color(.72f, .5f, 1), ripe ? m.name + "   <color=#ffd21e>+" + m.coins.ToString("N0", C) + "</color>" : m.name, ripe ? "" : claimed ? "DONE" : "+" + m.coins.ToString("N0", C), ripe ? 1 : have / m.much, claimed); medals[i].tap.gameObject.SetActive(ripe); medals[i].edge.Tone(ripe ? Ui.Accent : new Color(1, 1, 1, .1f)); Put(medals[i].r, step);
                }
                Tall(all, -y + 16);
            });
        }

        // --- The own person ------------------------------------------------------------------------------------------------------
        void MeBuild(RectTransform p)
        {
            const float w = LifeWide; var fresh = lifeFresh[2]; var level = Ui.Label(p, "", 30, Ui.Text, TL, 2, 0, 200, 38, TextAnchor.MiddleLeft, Ui.Face.Title, TL); var xp = Ui.Label(p, "", 17, Ui.Muted, TR, -2, -8, 260, 24, TextAnchor.MiddleRight, Ui.Face.Bold, TR); var bar = Ui.Box(p, "Level", TL, TL, 0, -42, w, 12); Ui.Panel(bar, Ui.Line, 5); var full = Ui.Panel(Ui.Box(bar, "Full", L, L, 0, 0, w, 12), Ui.Accent, 5);
            var pay = Ui.Label(p, "", 18, Ui.Text, TL, 2, -60, w, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); var fed = Ui.Label(p, "", 18, Ui.Text, TL, 2, -86, w, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL);
            fresh.Add(() =>
            {
                var l = g.life; var s = l.save; level.text = "LEVEL " + l.Level; xp.text = s.xp.ToString("N0", C) + " / " + Life.Needs(l.Level + 1).ToString("N0", C) + " XP"; full.rectTransform.sizeDelta = new Vector2(Mathf.Max(6, w * l.Share), 12); int left = Mathf.CeilToInt((Life.PayEvery - s.worked) / 60);
                pay.text = "PAY DAY IN " + left + " MIN   <color=#ffd21e>+" + l.Income + " COINS</color>"; fed.text = (s.licence ? "LICENCE: YES" : "LICENCE: NO") + "      " + (s.fed > 0 ? "<color=#40e673>WELL FED FOR " + Mathf.CeilToInt(s.fed / 60) + " MIN: +10 % PAY</color>" : "HUNGRY: A MEAL BRINGS +10 % PAY");
            });
            // What was done so far, in two rows of boxes.
            var boxes = new (string word, Func<Life, string> what)[]
            {
                ("KM DRIVEN", l => (g.save.km ? l.save.km : l.save.km * .62137f).ToString(l.save.km < 100 ? "0.0" : "0", C)), ("HOURS HERE", l => l.save.hours.ToString("0.0", C)), ("EARNED", l => l.save.earned.ToString("N0", C)), ("FINES", l => l.save.fines.ToString("N0", C)),
                ("JOBS DONE", l => (l.save.trips + l.save.parcels + l.save.fixes + l.save.rounds + l.save.loads + l.save.patients + l.save.arrests).ToString("N0", C)), ("PERFECT RIDES", l => l.save.perfect.ToString("N0", C)), ("TAXI STARS", l => l.save.rated > 0 ? l.save.rating.ToString("0.0", C) : "-"), ("TASK DAYS", l => l.save.days.ToString("N0", C)),
            };
            float each = (w - 3 * 7) / 4; for (int i = 0; i < boxes.Length; i++) { var q = boxes[i]; var r = Ui.Box(p, q.word, TL, TL, i % 4 * (each + 7), -122 - i / 4 * 66, each, 59); Ui.Panel(r, Ui.Glass, 9); var n = Ui.Label(r, "", 24, Ui.Text, M, 0, 9, each, 30, TextAnchor.MiddleCenter, Ui.Face.Title); Ui.Label(r, q.word, 14, Ui.Muted, M, 0, -17, each, 18); fresh.Add(() => { n.text = q.what(g.life); Fit(n, 24, each - 12); }); }
            // Petrol.
            float y = -262; Head(p, "PETROL", y); var tank = Ui.Box(p, "Tank", TL, TL, 74, y - 5, w - 76, 10); Ui.Panel(tank, Ui.Line, 4); var fuel = Ui.Panel(Ui.Box(tank, "Full", L, L, 0, 0, w - 76, 10), Ui.Green, 4); Ui.Button(p, "SHOW THE PUMPS", TL, TL, 0, y - 26, (w - 7) * .5f, 52, () => LeadTo(PlaceKind.Fuel), false, 20); var help = Ui.Button(p, "", TL, TL, (w + 7) * .5f, y - 26, (w - 7) * .5f, 52, () => { g.life.CallHelp(); LifeFresh(); }, false, 20);
            fresh.Add(() => { float u = g.life.save.fuel; fuel.rectTransform.sizeDelta = new Vector2(Mathf.Max(4, (w - 76) * u), 10); fuel.Tone(u < .15f ? Ui.Red : u < .35f ? Ui.Accent : Ui.Green); help.Say("PETROL HELP   " + Life.HelpPrice); help.word.color = u > .5f ? Ui.Muted : Ui.Text; });
            // Who one is.
            y = -352; Head(p, "WHO YOU ARE", y); var where_ = Ui.Label(p, "", 16, Ui.Accent, TR, -2, y, 320, 22, TextAnchor.UpperRight, Ui.Face.Bold, TR); string[] names = { "JACKET", "WHITE TEE", "ROSE TEE", "OFFICE", "SHIRT", "MECHANIC", "SUIT", "MINT TEE", "OFFICER" }; each = (w - 14) / 3;
            for (int i = 0; i < 9; i++) { int k = i; var b = Ui.Button(p, names[i], TL, TL, i % 3 * (each + 7), y - 24 - i / 3 * 58, each, 51, () => { if (g.life.Dress(k)) g.Become(k); LifeFresh(); }, false, 20); fresh.Add(() => { b.Strong(g.save.life.who == k); if (g.save.life.who != k) b.word.color = g.life.DressCost < 0 ? Ui.Muted : Ui.Text; }); }
            fresh.Add(() => { int c = g.life.DressCost; where_.text = c < 0 ? "AT HOME OR IN THE CLOTHES SHOP" : c == 0 ? "FREE HERE" : c + " COINS"; });
            y -= 24 + 3 * 58; Ui.Button(p, "SHOW THE CLOTHES SHOP", TL, TL, 0, y, w, 46, () => LeadTo(PlaceKind.Clothes), false, 19); y -= 60; Head(p, "SHOW SOMETHING (ON FOOT)", y); var acts = new[] { ("DANCE", Act.Dance), ("SIT", Act.Sit), ("TALK", Act.Talk) };
            for (int i = 0; i < 3; i++) { var a = acts[i].Item2; Ui.Button(p, acts[i].Item1, TL, TL, i * (each + 7), y - 24, each, 51, () => { if (!g.walks) { g.hud.Toast("GET OUT FIRST", Ui.Accent, false); return; } Close(false); g.Show(a); }, false, 20); } Tall(p, -y + 24 + 51 + 16);
        }

        // --- Houses and shops --------------------------------------------------------------------------------------------------------
        void HousesBuild(RectTransform all)
        {
            const float h = 92, gap = 8; var made = new List<GameObject>(); string had = null; lifeFresh[3].Add(() =>
            {
                // Built anew only when something was bought.
                var l = g.life; string now = g.map.GetHashCode().ToString(); foreach (var e in l.estates) now += l.Owns(e) ? "1" : "0"; if (now == had) return; had = now; foreach (var o in made) Destroy(o); made.Clear(); float y = 0;
                foreach (bool shop in new[] { false, true })
                {
                    var head = Head(all, shop ? "SHOPS: THEY EARN ON EACH PAY DAY" : "HOUSES: REST, DRESS AND TRAVEL HOME", y); made.Add(head.gameObject); y -= 26; foreach (var e in l.estates)
                    {
                        if (e.shop != shop) continue; var q = e; bool mine = l.Owns(e); var r = Ui.Box(all, e.name, TL, TL, 0, y, LifeWide, h); made.Add(r.gameObject); y -= h + gap; Ui.Panel(r, Ui.Glass, 11); Ui.Panel(Ui.Fill(r, "Edge"), mine ? new Color(.25f, .9f, .45f, .7f) : Edge, 11, 0, 2); Pictogram.Make(r, shop ? Picto.Coin : Picto.Home, L, 38, 0, 48, mine ? Ui.Green : shop ? Ui.Violet : Place);
                        Ui.Label(r, e.name, 23, Ui.Text, TL, 74, -10, 250, 30, TextAnchor.MiddleLeft, Ui.Face.Title, TL); Ui.Label(r, "+" + e.income + " COINS EACH PAY DAY", 15, Ui.Muted, TL, 74, -38, 250, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); Ui.Label(r, mine ? "YOURS" : e.price.ToString("N0", C) + " COINS", 17, mine ? Ui.Green : Ui.Accent, BL, 74, 8, 250, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, BL);
                        if (mine && !shop) { Ui.Button(r, "GO HOME", TR, TR, -10, -9, 124, 36, () => { var no = g.NoTravel; Close(false); if (no != null) g.hud.Toast(no, Ui.Red, false); else g.Travel(F1Car.V(q.kerb)); }, true, 19); Ui.Button(r, "THE WAY", BR, BR, -10, 9, 124, 34, () => Lead(q.door, q.name), false, 17); } else Ui.Button(r, "THE WAY", R, R, -10, 0, 124, 52, () => Lead(q.door, q.name), false, 20);
                    }
                    y -= 6;
                }
                var note = Ui.Label(all, "Walk to the door to buy. At your own door REST ends the pay period early, and clothes cost nothing.", 16, Ui.Muted, TL, 2, y, LifeWide - 6, 44, TextAnchor.UpperLeft, Ui.Face.Text, TL); note.horizontalOverflow = HorizontalWrapMode.Wrap; made.Add(note.gameObject); Tall(all, -y + 60);
            });
        }

        // --- The bank -------------------------------------------------------------------------------------------------------------------
        void BankBuild(RectTransform p)
        {
            const float w = LifeWide; float half = (w - 8) * .5f; (Text big, Text small) Card(string head, float x, float y, float wide, Picto sign, Color tone)
            {
                var r = Ui.Box(p, head, TL, TL, x, y, wide, 96); Ui.Panel(r, Ui.Glass, 11); Ui.Panel(Ui.Fill(r, "Edge"), Edge, 11, 0, 2); Pictogram.Make(r, sign, TR, -28, -28, 36, tone); Ui.Label(r, head, 16, Ui.Muted, TL, 16, -10, 200, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); return (Ui.Label(r, "", 34, Ui.Text, TL, 16, -32, wide - 30, 40, TextAnchor.MiddleLeft, Ui.Face.Title, TL), Ui.Label(r, "", 15, Ui.Muted, BL, 16, 6, wide - 24, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, BL));
            }
            var pocket = Card("IN YOUR POCKET", 0, 0, half, Picto.Coin, Ui.Accent); var saved = Card("IN THE BANK", half + 8, 0, half, Picto.Bank, Ui.Green); var moves = new List<Tap>(); void Move(string word, int i, int coins) => moves.Add(Ui.Button(p, word, TL, TL, i % 2 * (half + 8), -106 - i / 2 * 62, half, 54, () => { if (g.life.AtBank) { g.life.Bring(coins); LifeFresh(); } else LeadTo(PlaceKind.Bank); }, false, 20));
            Move("PUT IN 500", 0, 500); Move("TAKE OUT 500", 1, -500); Move("PUT IN ALL", 2, 1000000000); Move("TAKE OUT ALL", 3, -1000000000); var way_ = Ui.Button(p, "SHOW THE WAY TO THE BANK", TL, TL, 0, -106, w, 54, () => LeadTo(PlaceKind.Bank), true, 24);
            var note = Ui.Label(p, "", 16, Ui.Muted, TL, 2, -166, w - 6, 44, TextAnchor.UpperLeft, Ui.Face.Text, TL); note.horizontalOverflow = HorizontalWrapMode.Wrap; var debt = Ui.Box(p, "Debt", TL, TL, 0, -236, w, 96); Ui.Panel(debt, Ui.Glass, 11); var edge = Ui.Panel(Ui.Fill(debt, "Edge"), Edge, 11, 0, 2);
            Ui.Label(debt, "WHAT YOU OWE", 16, Ui.Muted, TL, 16, -10, 200, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); var owed = Ui.Label(debt, "", 34, Ui.Text, TL, 16, -32, 260, 40, TextAnchor.MiddleLeft, Ui.Face.Title, TL); var owedNote = Ui.Label(debt, "", 15, Ui.Muted, BL, 16, 6, 300, 20, TextAnchor.MiddleLeft, Ui.Face.Bold, BL); var payNow = Ui.Button(debt, "PAY NOW", R, R, -12, 0, 130, 58, () => { g.life.PayDebt(); LifeFresh(); }, true, 23);
            lifeFresh[4].Add(() =>
            {
                var l = g.life; var s = l.save; pocket.big.text = g.save.credits.ToString("N0", C); saved.big.text = s.bank.ToString("N0", C); pocket.small.text = "FOR CARS, PETROL, FINES"; saved.small.text = "<color=#40e673>+" + l.Grown + "</color> ON THE NEXT PAY DAY"; bool here = l.AtBank; foreach (var m in moves) if (m.gameObject.activeSelf != here) m.gameObject.SetActive(here); if (way_.gameObject.activeSelf == here) way_.gameObject.SetActive(!here);
                note.rectTransform.anchoredPosition = new Vector2(2, here ? -232 : -166); note.text = "Savings grow by 2 % on each pay day, by " + Life.GrowMost + " coins at most." + (here ? "" : " Coins are put in and taken out at the bank in Rose Avenue."); debt.anchoredPosition = new Vector2(0, here ? -290 : -222);
                bool owes = s.debt > 0; owed.text = s.debt.ToString("N0", C); owed.color = owes ? Ui.Red : Ui.Text; owedNote.text = owes ? "THREE TENTHS OF EACH PAY GO THERE" : "NOTHING. WELL DONE"; payNow.gameObject.SetActive(owes); edge.Tone(owes ? new Color(1, .33f, .27f, .7f) : Edge); Tall(p, here ? 400 : 330);
            });
        }
    }
}
