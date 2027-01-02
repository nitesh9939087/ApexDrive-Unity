using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ApexDrive
{
    // What belongs to the life in the open world: the stick and the buttons for who walks, the large button for what can be done here, where to go next, the line on the maps,
    // and the drawer MY LIFE with jobs, the own person and houses.
    public sealed partial class RoamHud
    {
        RectTransform foot, stickBox, knob, task, actBox, point, smallWay; Shape runFace, actFill, moodBar, moodBack; Text taskTitle, taskNote, taskFar, actWord, pointFar, doorWord; Tap door, act_; Vector2[] wayPath; Shape way, wayEdge, bigWay, bigWayEdge; float wayIn; RectTransform goalSmall, goalBig, fuelBox; Shape fuelBar; int farStep = -1, lineStep = -1; StickPad stick; int wayAt = -1; float wayLong;

        static void LifeSign(Transform r) { Ui.Ring(Ui.Box(r, "Head", M, M, 0, 18, 13, 13), Ui.Accent, 13); Line(r, "Body", 4, Ui.Text, new Vector2(-13, -5), new Vector2(-11, 5), new Vector2(0, 8), new Vector2(11, 5), new Vector2(13, -5), new Vector2(-13, -5)); }

        void LifeHud(Transform canvas)
        {
            // Where to go: to the left of the small map.
            task = Ui.Box(area, "Task", TR, TR, -16 - Small - 12, -82, 262, 92); Ui.Alone(task); Ui.Panel(task, new Color(.05f, .06f, .07f, .82f), 11, 6); Ui.Panel(Ui.Box(task, "Tag", L, L, 8, 0, 5, 68), Ui.Accent, 2, 4); taskTitle = Ui.Label(task, "", 23, Ui.Text, TL, 24, -8, 226, 30, TextAnchor.MiddleLeft, Ui.Face.Title, TL); taskNote = Ui.Label(task, "", 17, Ui.Muted, TL, 24, -36, 226, 24, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); taskFar = Ui.Label(task, "", 20, Ui.Accent, TL, 24, -60, 110, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); var bar = Ui.Box(task, "Mood", BR, BR, -14, 15, 104, 9); moodBack = Ui.Panel(bar, Ui.Line, 4); moodBar = Ui.Panel(Ui.Box(bar, "Full", L, L, 0, 0, 104, 9), Ui.Green, 4); task.gameObject.SetActive(false);
            // What can be done here and now.
            actBox = Ui.Box(area, "Act", B, B, 0, 92, 320, 64); Ui.Alone(actBox, true); var face = Ui.Panel(actBox, Ui.Accent, 14, 8, 0, true); actFill = Ui.Panel(Ui.Box(actBox, "Done", L, L, 0, 0, 320, 64), new Color(1, 1, 1, .45f), 14, 8); actWord = Ui.Label(Ui.Fill(actBox, "Word"), "", 30, Ui.OnAccent, TextAnchor.MiddleCenter, Ui.Face.Title); act_ = actBox.gameObject.AddComponent<Tap>(); act_.click = () => g.Press(); act_.face = face; actBox.gameObject.SetActive(false);
            // Out of the car and into it.
            var d = Ui.Box(area, "Door", TR, M, -16 - Small - 54, -228, 84, 84); Ui.Alone(d, true); var s = Ui.Ring(d, new Color(.05f, .06f, .07f, .74f), 84); s.raycastTarget = true; Ui.Ring(Ui.Fill(d, "Edge"), Ui.Accent, 3); Line(d, "Frame", 4, Ui.Text, new Vector2(-2, 24), new Vector2(14, 24), new Vector2(14, -2), new Vector2(-2, -2)); Line(d, "Way", 4, Ui.Accent, new Vector2(4, 11), new Vector2(-20, 11)); Line(d, "Head", 4, Ui.Accent, new Vector2(-13, 18), new Vector2(-20, 11), new Vector2(-13, 4)); doorWord = Ui.Label(d, "GET OUT", 15, Ui.Text, M, 0, -19, 80, 20, TextAnchor.MiddleCenter, Ui.Face.Title); door = d.gameObject.AddComponent<Tap>(); door.sound = null; door.click = () => { if (g.walks) g.GetIn(); else g.GetOut(); }; door.face = s; door.gameObject.SetActive(false);
            // The stick: the thumb may land anywhere in the lower left, the ring comes to it. On the right run and jump.
            foot = Ui.Fill(area, "Foot"); var reach = Ui.Box(foot, "Reach", BL, BL, 0, 0, 520, 420); Ui.Alone(reach, true); Ui.Panel(reach, Color.clear, 0, 0, 0, true); stick = reach.gameObject.AddComponent<StickPad>(); stick.input = g.input; stickBox = Ui.Box(reach, "Ring", BL, M, 176, 168, 212, 212); Ui.Ring(stickBox, new Color(.05f, .06f, .07f, .45f), 212); Ui.Ring(Ui.Fill(stickBox, "Edge"), new Color(1, 1, 1, .34f), 3); knob = Ui.Box(stickBox, "Knob", M, M, 0, 0, 92, 92); Ui.Ring(knob, new Color(1, 1, 1, .78f), 92); Ui.Ring(Ui.Fill(knob, "Edge"), Ui.Accent, 4); stick.ring = stickBox; stick.knob = knob;
            var hands = Ui.Box(foot, "Hands", BR, BR, 0, 0, 10, 10); Ui.Alone(hands, true); Tap Big(string word, float x, float y, float size, Action click, out Shape f) { var r = Ui.Box(hands, word, BR, M, x, y, size, size); f = Ui.Ring(r, new Color(.05f, .06f, .07f, .6f), size); f.raycastTarget = true; Ui.Ring(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .4f), 3); Ui.Label(r, word, 26, Ui.Text, M, 0, 0, size, 34, TextAnchor.MiddleCenter, Ui.Face.Title); var t = r.gameObject.AddComponent<Tap>(); t.click = click; t.face = f; return t; }
            Big("RUN", -118, 124, 142, () => g.sprint = !g.sprint, out runFace); var j = Big("JUMP", -268, 96, 112, null, out _); j.sound = null; j.down = g.Jump; Big("DANCE", -226, 222, 92, () => g.Show(Act.Dance), out _).transform.GetComponentInChildren<Text>().fontSize = 20; foot.gameObject.SetActive(false);
            // The goal on the picture, with the metres to it.
            point = Ui.Box(canvas, "Goal", BL, M, 0, 0, 10, 10); Ui.Alone(point); var dia = Ui.Panel(Ui.Box(point, "Edge", M, M, 0, 0, 30, 30), new Color(0, 0, 0, .75f), 4); dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); dia = Ui.Panel(Ui.Box(point, "Tone", M, M, 0, 0, 20, 20), Ui.Accent, 3); dia.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); pointFar = Ui.Label(point, "", 19, Ui.Text, M, 0, -28, 120, 24); pointFar.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); point.SetAsFirstSibling(); point.gameObject.SetActive(false);
            // The line on both maps, below all signs.
            smallWay = Ui.Box(smallAt, "Way", M, M, 0, 0, 10, 10); smallWay.SetSiblingIndex(0); wayEdge = WayLine(smallWay, 9, new Color(0, 0, 0, .7f)); way = WayLine(smallWay, 5, Ui.Accent); goalSmall = Ui.Box(slip, "Goal", M, M, 0, 0, 4, 4); Mark(goalSmall, 2, Ui.Accent, 15); goalSmall.gameObject.SetActive(false);
            var large = Ui.Box(sheet, "Way", M, M, 0, 0, 10, 10); large.SetSiblingIndex(0); bigWayEdge = WayLine(large, 9, new Color(0, 0, 0, .7f)); bigWay = WayLine(large, 5, Ui.Accent); goalBig = Ui.Box(sheet, "Goal", M, M, 0, 0, 4, 4); Mark(goalBig, 2, Ui.Accent, 19); goalBig.gameObject.SetActive(false);
            fuelBox = Ui.Box(area, "Fuel", B, M, -212, 43, 14, 62); Ui.Alone(fuelBox); Ui.Panel(fuelBox, Ui.Glass, 6); fuelBar = Ui.Panel(Ui.Box(fuelBox, "Full", B, B, 0, 4, 7, 54), Ui.Green, 3); Ui.Label(fuelBox, "F", 14, Ui.Muted, T, 0, 9, 20, 16); fuelBox.gameObject.SetActive(false);
        }
        static Shape WayLine(Transform on, float thick, Color c) { var s = Ui.Fill(on, "Line").gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.path = new Vector2[0]; s.thick = thick; s.color = c; s.raycastTarget = false; s.enabled = false; return s; }
        public void Walk(bool on) { if (!foot) return; foot.gameObject.SetActive(on && !g.busyHands); doorWord.text = on ? "GET IN" : "GET OUT"; g.input.stick = Vector2.zero; }

        // The part of the way that lies within the window of the small map, and all of it on the large one.
        readonly List<Vector2> cut = new List<Vector2>();
        static void Lay(Shape a, Shape b, List<Vector2> at) { bool on = at.Count > 1; if (a.enabled != on) a.enabled = b.enabled = on; if (!on) return; a.path = b.path = at.ToArray(); a.SetVerticesDirty(); b.SetVerticesDirty(); }
        static bool Clip(ref Vector2 a, ref Vector2 b, float e) { float t0 = 0, t1 = 1; var d = b - a; for (int i = 0; i < 4; i++) { float p = i == 0 ? -d.x : i == 1 ? d.x : i == 2 ? -d.y : d.y, q = i == 0 ? a.x + e : i == 1 ? e - a.x : i == 2 ? a.y + e : e - a.y; if (Mathf.Abs(p) < 1e-5f) { if (q < 0) return false; continue; } float r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } } b = a + d * t1; a += d * t0; return true; }
        void WayOnSmall(Vector3 p, float k)
        {
            if (!goalSmall) return; var r = g.route; var goal = g.Goal; bool on = goal != null && r != null; if (goalSmall.gameObject.activeSelf != on) goalSmall.gameObject.SetActive(on); if (!on) { if (way.enabled) way.enabled = wayEdge.enabled = false; return; } const float E = Small * .5f - 5; var to = (new Vector2(goal.Value.x, goal.Value.z) - new Vector2(p.x, p.z)) * k; float far = Mathf.Max(Mathf.Abs(to.x), Mathf.Abs(to.y)); if (far > E - 7) to *= (E - 7) / far; goalSmall.anchoredPosition = to;
            // The line is laid anew a few times a second; in between it only moves with the map.
            wayIn -= Time.unscaledDeltaTime; if (wayIn > 0) return; wayIn = .05f; cut.Clear(); var l = r.line; var last = Vector2.zero; for (int i = r.At; i < l.Count; i++) { var q = i == r.At ? Vector2.zero : (new Vector2(l[i].X, l[i].Z) - new Vector2(p.x, p.z)) * k; if (i > r.At) { Vector2 a = last, b = q; if (Clip(ref a, ref b, E)) { if (cut.Count == 0) cut.Add(a); if ((cut[cut.Count - 1] - b).sqrMagnitude > .6f) cut.Add(b); if ((b - q).sqrMagnitude > .01f) break; } } last = q; } Lay(wayEdge, way, cut);
        }
        void WayOnLarge()
        {
            var r = g.route; var goal = g.Goal; bool on = goal != null && r != null; if (goalBig.gameObject.activeSelf != on) goalBig.gameObject.SetActive(on); if (!on) { if (bigWay.enabled) bigWay.enabled = bigWayEdge.enabled = false; return; } const float K = Large * .5f / Wide; goalBig.anchoredPosition = new Vector2(goal.Value.x, goal.Value.z) * K; if (bigWay.enabled && wayAt == r.At && wayLong == r.Long) return; wayAt = r.At; wayLong = r.Long; cut.Clear(); for (int i = r.At; i < r.line.Count; i++) { var q = new Vector2(r.line[i].X, r.line[i].Z) * K; if (cut.Count == 0 || (cut[cut.Count - 1] - q).sqrMagnitude > 2 || i == r.line.Count - 1) cut.Add(q); } Lay(bigWayEdge, bigWay, cut);
        }
        string Metres(float m) { if (g.save.km) return m >= 1000 ? (m / 1000).ToString("0.0", C) + " KM" : Mathf.RoundToInt(m / 5) * 5 + " M"; m *= 3.28084f; return m >= 2640 ? (m / 5280).ToString("0.0", C) + " MI" : Mathf.RoundToInt(m / 20) * 20 + " FT"; }

        void LifeStep(float real)
        {
            var l = g.life; bool hands = !g.busyHands && l != null; if (foot.gameObject.activeSelf != (hands && g.walks)) foot.gameObject.SetActive(hands && g.walks); bool dr = hands && (g.walks ? g.MayEnter : g.MayLeave && !l.busy); if (door.gameObject.activeSelf != dr) door.gameObject.SetActive(dr); if (g.walks) runFace.Tone(g.sprint ? new Color(.45f, .36f, .05f, .85f) : new Color(.05f, .06f, .07f, .6f));
            // The large button.
            string word = hands ? l.button : null; bool a = word != null; if (actBox.gameObject.activeSelf != a) actBox.gameObject.SetActive(a); if (a) { var low = new Vector2(0, g.walks ? 18 : 92); if (actBox.anchoredPosition != low) actBox.anchoredPosition = low; string say = l.busy ? l.does == Act.Fix ? "REPAIRING" : "HANDING OVER" : word; if (actWord.text != say) { actWord.text = say; actBox.sizeDelta = new Vector2(Mathf.Max(220, actWord.preferredWidth + 70), 64); } actFill.rectTransform.sizeDelta = new Vector2(actBox.sizeDelta.x * (l.busy ? Mathf.Clamp01(l.doing) : 0), 64); if (actFill.enabled != l.busy) actFill.enabled = l.busy; }
            // Fuel beside the speed.
            bool f = hands && !g.walks; if (fuelBox.gameObject.activeSelf != f) fuelBox.gameObject.SetActive(f); if (f) { float u = l.save.fuel; fuelBar.rectTransform.sizeDelta = new Vector2(7, Mathf.Round(Mathf.Max(3, 54 * u))); fuelBar.Tone(u < .15f ? Ui.Red : u < .35f ? Ui.Accent : Ui.Green); }
            // The goal.
            var goal = g.Goal; bool t = goal != null && hands; if (task.gameObject.activeSelf != t) task.gameObject.SetActive(t); bool seen = false; if (t)
            {
                string head = l.hasGoal ? l.title : g.guideName, note = l.hasGoal ? l.note : "Marked on the map"; if (taskTitle.text != head) taskTitle.text = head; if (taskNote.text != note) taskNote.text = note; float line = (goal.Value - g.Here).magnitude, road = g.route.Has ? Mathf.Max(line, g.route.Long) : line; int step = Mathf.RoundToInt(road / 5); if (step != farStep) { farStep = step; taskFar.text = Metres(road); } float mood = l.mood >= 0 ? l.mood : l.left >= 0 ? l.job == Job.School ? l.left / 3 : Mathf.Clamp01(l.left / 90) : -1; bool m = mood >= 0; if (moodBack.enabled != m) moodBack.enabled = moodBar.enabled = m; if (m) { moodBar.rectTransform.sizeDelta = new Vector2(Mathf.Round(104 * mood), 9); moodBar.Tone(mood > .6f ? Ui.Green : mood > .3f ? Ui.Accent : Ui.Red); }
                // The sign on the picture: where the goal is, or at the edge on that side.
                var cam = g.cam; var v = cam.WorldToViewportPoint(goal.Value + Vector3.up * (l.onFoot && l.hasGoal ? 2.3f : 4)); if (v.z < 0) { v.x = 1 - v.x; v.y = 0; v.x = v.x > .5f ? 1 : 0; } var size = ((RectTransform)point.parent).rect.size; v.x = Mathf.Clamp(v.x, .2f, .73f); v.y = Mathf.Clamp(v.y, .34f, .80f);   // clear of the buttons on both sides
 seen = line > 9 && !g.photo; point.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); step = Mathf.RoundToInt(line / 5); if (seen && step != lineStep) { lineStep = step; pointFar.text = Metres(line); }
            }
            if (point.gameObject.activeSelf != seen) point.gameObject.SetActive(seen);
        }

        // --- MY LIFE ---------------------------------------------------------------------------------------------------------
        static readonly string[] LifeTabs = { "JOBS", "ME", "HOUSES" }; readonly GameObject[] lifePages = new GameObject[3]; readonly Tap[] lifeTaps = new Tap[3]; int lifeTab; readonly List<Action> lifeFresh = new List<Action>(); float lifeIn; RectTransform houseRows;
        void LifeBuild()
        {
            const float w = DrawerWide - 52; for (int i = 0; i < 3; i++) { int k = i; float each = (w - 14) / 3; lifeTaps[i] = Ui.Button(lifePage, LifeTabs[i], TL, TL, i * (each + 7), 0, each, 50, () => { lifeTab = k; LifeFresh(); }, false, 22); lifePages[i] = Ui.Fill(lifePage, LifeTabs[i], 0, 0, 0, 62).gameObject; }
            // JOBS: a card for each.
            var p = lifePages[0].transform; string[] what = { "", "Six corners, no mistakes. Opens taxi and road service.", "Bring people to their door. Drive smoothly for tips.", "Four parcels to four doors. The last steps on foot.", "Find cars that broke down and repair them." }; for (int i = 1; i < 5; i++)
            {
                var j = (Job)i; var r = Ui.Box(p, Life.JobNames[i], TL, TL, 0, -(i - 1) * 124, w, 116); var back = Ui.Panel(r, Ui.Glass, 11); var edge = Ui.Panel(Ui.Fill(r, "Edge"), new Color(1, 1, 1, .2f), 11, 0, 2); Ui.Label(r, Life.JobNames[i], 27, Ui.Text, TL, 16, -10, 300, 34, TextAnchor.MiddleLeft, Ui.Face.Title, TL); Ui.Label(r, what[i], 16, Ui.Muted, TL, 16, -44, w - 180, 42, TextAnchor.UpperLeft, Ui.Face.Text, TL); var count = Ui.Label(r, "", 16, Ui.Accent, BL, 16, 8, 300, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, BL); var b = Ui.Button(r, "START", R, R, -12, 0, 140, 70, () => { var l = g.life; if (l == null) return; if (l.job == j) l.Stop(); else { if (!l.Begin(j)) { LifeFresh(); return; } g.Guide(null, null); } Close(false); }, false, 24);
                lifeFresh.Add(() => { var l = g.life; bool on = l.job == j, may = l.May(j); int n = j == Job.Taxi ? l.save.trips : j == Job.Courier ? l.save.parcels : j == Job.Service ? l.save.fixes : 0; count.text = j == Job.School ? l.save.licence ? "YOU HAVE THE LICENCE" : "600 COINS WHEN YOU PASS" : !may ? "NEEDS THE LICENCE" : n + (j == Job.Taxi ? " RIDE" : j == Job.Courier ? " PARCEL" : " REPAIR") + (n == 1 ? "" : "S"); b.Say(on ? "STOP" : may ? "START" : "LOCKED"); b.Strong(!on && may); edge.Tone(on ? Ui.Accent : new Color(1, 1, 1, .2f)); });
            }
            Ui.Label(p, "Work begins in the yard of each job in the town. The line on the map leads there.", 16, Ui.Muted, TL, 2, -4 * 124 - 2, w, 44, TextAnchor.UpperLeft, Ui.Face.Text, TL);
            // ME: level, pay day, who one is.
            p = lifePages[1].transform; var level = Ui.Label(p, "", 30, Ui.Text, TL, 2, 0, 200, 38, TextAnchor.MiddleLeft, Ui.Face.Title, TL); var xp = Ui.Label(p, "", 17, Ui.Muted, TR, -2, -8, 260, 24, TextAnchor.MiddleRight, Ui.Face.Bold, TR); var bar = Ui.Box(p, "Level", TL, TL, 0, -42, w, 12); Ui.Panel(bar, Ui.Line, 5); var full = Ui.Panel(Ui.Box(bar, "Full", L, L, 0, 0, w, 12), Ui.Accent, 5); var pay = Ui.Label(p, "", 18, Ui.Text, TL, 2, -60, w, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL); var fuel = Ui.Label(p, "", 18, Ui.Text, TL, 2, -86, w, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, TL);
            lifeFresh.Add(() => { var l = g.life; level.text = "LEVEL " + l.Level; xp.text = l.save.xp + " / " + Life.Needs(l.Level + 1) + " XP"; full.rectTransform.sizeDelta = new Vector2(Mathf.Max(6, w * l.Share), 12); int left = Mathf.CeilToInt((Life.PayEvery - l.save.worked) / 60); pay.text = "PAY DAY IN " + left + " MIN   <color=#ffd21e>+" + l.Income + " COINS</color>"; fuel.text = "FUEL " + Mathf.RoundToInt(l.save.fuel * 100) + " %   " + (l.save.licence ? "LICENCE: YES" : "LICENCE: NO"); });
            Ui.Label(p, "WHO YOU ARE", 17, Ui.Muted, TL, 2, -122, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); string[] names = { "JACKET", "WHITE TEE", "ROSE TEE", "OFFICE", "SHIRT", "MECHANIC", "SUIT", "MINT TEE", "OFFICER" }; for (int i = 0; i < 9; i++) { int k = i; float each = (w - 14) / 3; var b = Ui.Button(p, names[i], TL, TL, i % 3 * (each + 7), -146 - i / 3 * 60, each, 53, () => { g.Become(k); LifeFresh(); }, false, 20); lifeFresh.Add(() => b.Strong(g.save.life.who == k)); }
            Ui.Label(p, "SHOW SOMETHING (ON FOOT)", 17, Ui.Muted, TL, 2, -334, 300, 22, TextAnchor.UpperLeft, Ui.Face.Bold, TL); var acts = new[] { ("DANCE", Act.Dance), ("SIT", Act.Sit), ("TALK", Act.Talk) }; for (int i = 0; i < 3; i++) { var a = acts[i].Item2; float each = (w - 14) / 3; Ui.Button(p, acts[i].Item1, TL, TL, i * (each + 7), -358, each, 53, () => { if (!g.walks) { g.hud.Toast("GET OUT FIRST", Ui.Accent, false); return; } Close(false); g.Show(a); }, false, 20); }
            Ui.Button(p, "FILL UP: SHOW THE PUMPS", TL, TL, 0, -428, w, 56, () => { var at = g.map.Places.Nearest(PlaceKind.Fuel, new System.Numerics.Vector3(g.Here.x, g.Here.y, g.Here.z)).spot; Close(false); if (g.life != null && g.life.job != Job.None) g.life.Stop(); g.Guide(F1Car.V(at), "FUEL"); }, false, 22);
            // HOUSES and shops.
            houseRows = Ui.Fill(lifePages[2].transform, "Rows"); lifePage.gameObject.SetActive(false);
        }
        void LifeFresh()
        {
            var l = g.life; if (l == null) return; for (int i = 0; i < 3; i++) { lifePages[i].SetActive(i == lifeTab); lifeTaps[i].Strong(i == lifeTab); } drawerNote.text = g.save.credits.ToString("N0", C) + " COINS"; foreach (var f in lifeFresh) f(); if (lifeTab != 2) return;
            var rows = new List<(string, string, string, Color, Action)>(); foreach (bool shop in new[] { false, true }) { rows.Add((shop ? "SHOPS: THEY EARN ON EACH PAY DAY" : "HOUSES: TAP TO SEE THE WAY", null, null, default, null)); foreach (var e in l.estates) { if (e.shop != shop) continue; var h = e; bool mine = l.Owns(e); rows.Add((null, e.name + "\n<size=15><color=#adb8bf>+" + e.income + " COINS EACH PAY DAY</color></size>", mine ? "YOURS" : e.price.ToString("N0", C), mine ? Ui.Green : shop ? Ui.Violet : Place, () => { Close(false); if (l.job != Job.None) l.Stop(); g.Guide(F1Car.V(h.door), h.name); })); } } rows.Add(("WALK TO THE DOOR TO BUY", null, null, default, null)); Table(houseRows, rows, 62);
        }
        void LifePageStep() { lifeIn -= Time.unscaledDeltaTime; if (lifeIn > 0) return; lifeIn = 1; if (lifeTab != 2) LifeFresh(); }
    }

    /// <summary>The stick for who walks: it comes to where the thumb lands. All the way out he jogs, half the way he walks.</summary>
    public sealed class StickPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public DriverInput input; public RectTransform ring, knob; int finger = int.MinValue; Vector2 rest, from; const float Far = 84;
        void Awake() { rest = new Vector2(176, 168); }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        bool At(PointerEventData e, out Vector2 p) { var r = (RectTransform)transform; if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return false; p -= r.rect.min; return true; }
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue || !At(e, out var p)) return; finger = e.pointerId; from = new Vector2(Mathf.Max(112, p.x), Mathf.Max(112, p.y)); ring.anchoredPosition = from; Move(p); }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger && At(e, out var p)) Move(p); }
        void Move(Vector2 p) { var d = p - from; var k = Vector2.ClampMagnitude(d, Far); knob.anchoredPosition = k; input.stick = k / Far; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Free(); }
        void Free() { finger = int.MinValue; if (input != null) input.stick = Vector2.zero; if (knob) { knob.anchoredPosition = Vector2.zero; ring.anchoredPosition = rest; } }
        void OnDisable() => Free(); void OnApplicationFocus(bool on) { if (!on) Free(); }
    }
}
