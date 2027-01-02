using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    // What people of one world share beyond their cars, as far as the server knows it (Net/Able): the traffic of the town, written talk, who works as what and whom the police want,
    // arrests between people, street races and lifts. All decisions are the server's; here they are asked for and shown.
    public sealed partial class OpenOnline
    {
        // --- The town ---------------------------------------------------------------------------------------------------
        uint landMark; Task<uint> marking; float hitRest; int hitLast = -1;
        /// <summary>The server knows talk, roles, races and lifts.</summary>
        public bool Knows => inside && net.able > 0;
        /// <summary>The traffic of this world is run by the server, and its map is that of this game.</summary>
        public bool Towns => Knows && net.HasTown && landMark != 0 && net.townMap == landMark;
        /// <summary>The time of the server in seconds, for everything that all phones have to see alike, like traffic lights.</summary>
        public double Seconds => net.ServerNow / 1000;

        void LifeMake()
        {
            net.Talked += Heard; net.RoleCame += Became; net.Holding += Held; net.Arrested += Arrest; net.DashCame += Dashed; net.LiftCame += Lifted;
        }

        // Every picture while one is with others.
        void LifeStep()
        {
            var t = g.town; if (!t) return; if (marking == null && g.assets.open) { var b = g.assets.open.bytes; marking = Task.Run(() => Wire.Mark(b)); } if (landMark == 0 && marking != null && marking.IsCompleted && !marking.IsFaulted) landMark = marking.Result;
            bool live = Towns; if (t.live != live) { t.live = live; if (t.feed == null) { t.feed = Feed; t.struck = Struck; } } if (live) net.WantTown(t.shows); if (!Knows) return; Tell_(); DashStep_(); LiftStep_();
        }
        void Feed() { var p = g.Here; g.town.streets.clock = FixedNow / 1000; net.town.Feed(g.town.streets, new N.Vector3(p.x, p.y, p.z), FixedNow); }
        // The own car pushes one of the town: the server is told how it slides away, at once, and a few times a second while both touch.
        void Struck(int place, Vector3 v, float spin)
        {
            if (!net.town.Of(place, out byte number, out byte life) || number == hitLast && Time.fixedTime < hitRest) return; hitLast = number; hitRest = Time.fixedTime + .2f; var m = g.town.streets.cars[place];
            net.Hit(new TownHit { number = number, life = life, x = m.place.X, z = m.place.Z, way = Mathf.Atan2(m.ahead.X, m.ahead.Z), speedX = v.x, speedZ = v.z, spin = spin });
        }

        // --- Who is what --------------------------------------------------------------------------------------------------
        Role mine, told_; float roleIn, toldAt; Job jobSeen = (Job)255;
        /// <summary>What the own person is for the others now.</summary>
        public Role Mine => mine;
        /// <summary>The server counts the own person as an officer: who has no stars himself, works as one, and there are not ten already.</summary>
        public bool Officer { get; private set; }
        /// <summary>Call it each time something of it changes: the work, how much the police want him (0 to 5), and whether his siren is on. Also when one drives alone; it is told when others are there.</summary>
        public void Duty(Job job, int stars, bool siren) { mine.job = (byte)job; mine.stars = (byte)Mathf.Clamp(stars, 0, 5); mine.siren = siren; roleIn = 0; }
        /// <summary>The own person was arrested by an officer who is a real person. Whoever keeps the stars takes the fine now and sets them to nothing.</summary>
        public event Action<string> Arrested;
        /// <summary>The own person has arrested somebody. The coins are in his purse already, this only tells.</summary>
        public event Action<string, int> Caught;
        /// <summary>How far an arrest has come, 0 to 1, and with whom. Holds: the own person is the officer; else he is the one who is held.</summary>
        public float Hold => Time.unscaledTime < holdEnd ? hold : 0; public bool Holds { get; private set; } public string HoldWith { get; private set; } float hold, holdEnd;

        void Tell_()
        {
            // Work and level are seen here by themselves.
            if ((roleIn -= Time.unscaledDeltaTime) > 0) return; roleIn = .5f; var l = g.life; if (l != null) { if (l.job != jobSeen) { jobSeen = l.job; mine.job = (byte)l.job; } mine.level = (byte)Mathf.Clamp(l.Level, 0, 255); } if (!mine.Equals(told_)) { if (Time.unscaledTime < toldAt + .2f) { roleIn = 0; return; } toldAt = Time.unscaledTime; told_ = mine; net.Be(mine); }
        }
        void Became(byte k, Role r)
        {
            if (k == slot) { Officer = r.badge; return; } if (!others.TryGetValue(k, out var o)) return; var was = o.role; o.role = r; if (r.stars > was.stars && Officer && o.Known && (o.At - new Vector2(g.Here.x, g.Here.z)).sqrMagnitude < 400 * 400) g.hud.roam?.Feed(o.who.who.name + " IS WANTED: " + r.stars + (r.stars == 1 ? " STAR" : " STARS"), Ui.Red);
        }
        string NameOf(byte k) => k == slot ? g.online.Name : others.TryGetValue(k, out var o) ? o.who.who.name : "SOMEBODY";
        void Held(byte officer, byte other, float much) { if (officer != slot && other != slot) return; Holds = officer == slot; HoldWith = NameOf(Holds ? other : officer); hold = much; holdEnd = Time.unscaledTime + 1.4f; }
        void Arrest(byte officer, byte other, int stars, int pay)
        {
            string cop = NameOf(officer), who = NameOf(other); hold = 0; if (other == slot)
            {
                mine.stars = told_.stars = 0; roleIn = .5f; if (Arrested != null) Arrested(cop); else g.hud.Say("ARRESTED", "By officer " + cop, 2.6f, false, Ui.Red); g.sounds.Play("back_0", .8f); return;
            }
            if (officer == slot) { Pay(pay); g.hud.Say("ARRESTED " + who, "+" + pay + " COINS", 2.4f, false, Ui.Green); Caught?.Invoke(who, pay); return; } g.hud.roam?.Feed(cop + " HAS ARRESTED " + who, Ui.Muted);
        }
        void Pay(int coins) { if (coins <= 0) return; if (g.life?.Paid != null) g.life.Paid(coins); else g.save.credits += coins; g.save.Keep(); }

        // --- Talk -----------------------------------------------------------------------------------------------------------
        /// <summary>A line that somebody has said.</summary>
        public sealed class Line { public string name, text; public Talk where; public bool mine; public ushort id; public byte slot; }
        public const int Keeps = 30; /// <summary>The last lines, the oldest first. lines: goes up with each new one.</summary>
        public readonly List<Line> talk = new List<Line>(); public int talks { get; private set; }
        readonly HashSet<ushort> muted = new HashSet<ushort>();
        /// <summary>Nothing that this person says is shown here, until the game is closed or he is heard again.</summary>
        public bool Muted(ushort id) => muted.Contains(id); public void Mute(ushort id, bool on) { if (on) muted.Add(id); else muted.Remove(id); if (on) foreach (var o in others.Values) if (o.who.id == id) o.word = null; talks++; }
        /// <summary>Tells the server of somebody who behaves badly, and hears him no more.</summary>
        public void Report(byte k) { if (!others.TryGetValue(k, out var o)) return; net.Report(k); Mute(o.who.id, true); g.hud.Toast(o.who.who.name + " WAS REPORTED", Ui.Text, false); }
        /// <summary>A written line, to those within 35 metres or to everybody in this world.</summary>
        public void Write(Talk where, string text) { text = Manners.Clean(text); if (text.Length == 0) return; if (!Knows) { g.hud.Toast(inside ? "THE SERVER NEEDS AN UPDATE FOR THIS" : "NOT CONNECTED", Ui.Accent, false); return; } net.Write(where, text); }

        void Heard(Talk where, byte k, string text)
        {
            if (!wanted || !g.OnOpen || string.IsNullOrEmpty(text)) return; if (where == Talk.Word) { g.hud.Toast(text, Ui.Accent, false); return; } others.TryGetValue(k, out var o); bool own = k == slot; if (!own && (o == null || muted.Contains(o.who.id))) return;
            // Once more: nothing from outside may change how the line is drawn.
            text = Manners.Clean(text); if (talk.Count >= Keeps) talk.RemoveAt(0); var name = own ? "YOU" : o.who.who.name; talk.Add(new Line { name = name, text = text, where = where, mine = own, id = own ? net.id : o.who.id, slot = k }); talks++; if (o != null) { o.word = text; o.wordEnd = Time.unscaledTime + 4 + text.Length * .06f; }
            g.hud.roam?.Spoken(name, text, where, own); if (!own) g.sounds.Play("pop_0", where == Talk.Near ? .5f : .3f);
        }

        // --- A street race with one other person ------------------------------------------------------------------------------
        /// <summary>The race that is called or runs: its gates, when it begins, how many gates both have, and who the other one is.</summary>
        public sealed class Run { public readonly List<Dash.Gate> gates = new List<Dash.Gate>(); public double goAt; public int mine, his, said = 9; public byte with; public string name; public float shownAt; }
        public Run dash { get; private set; } Vector3 dashWas; GateView gateNow, gateNext;
        /// <summary>Until GO the car stands.</summary>
        public bool holds => dash != null && !g.walks && net.ServerNow < dash.goAt;
        /// <summary>A question of somebody near that waits for an answer: a race, or a lift. Null: none.</summary>
        public string question { get; private set; } float questionEnd; byte questionOf; bool questionLift; public float QuestionLeft => Mathf.Max(0, questionEnd - Time.unscaledTime);
        void Ask_(string text, byte of, bool lift, float seconds) { question = text; questionOf = of; questionLift = lift; questionEnd = Time.unscaledTime + seconds; g.sounds.Play("pop_0", .8f); }
        public void Answer(bool yes)
        {
            if (question == null) return; question = null; if (questionLift) { net.AskLift(yes ? LiftAsk.Yes : LiftAsk.No, questionOf); return; } net.AskDash(yes ? DashAsk.Yes : DashAsk.No, questionOf);
        }
        /// <summary>Asks somebody near for a race.</summary>
        public void Challenge(byte k) { if (!Knows) return; net.AskDash(DashAsk.Ask, k); g.hud.Toast("ASKED " + NameOf(k) + " FOR A RACE", Ui.Text, false); }
        public void GiveUp() { if (dash != null) net.AskDash(DashAsk.Leave, 255); }

        void Dashed(DashNews n)
        {
            if (!wanted || !g.OnOpen) return; switch (n.step)
            {
                case DashStep.Asked: if (others.TryGetValue(n.who, out var o) && !muted.Contains(o.who.id)) Ask_(o.who.who.name + ":  RACE?", n.who, false, DashNews.Answer / 1000f - .5f); break;
                case DashStep.No: g.hud.Toast(n.why == DashWhy.SaidNo ? NameOf(n.other) + " DOES NOT WANT TO RACE" : n.why == DashWhy.TooFar ? "TOO FAR AWAY" : n.why == DashWhy.NoCar ? "BOTH HAVE TO SIT IN THEIR CARS" : n.why == DashWhy.NoRoad ? "NO ROAD FOR A RACE HERE" : "NO RACE JUST NOW", Ui.Accent, false); break;
                case DashStep.Route:
                    if (g.life != null && g.life.job != Job.None) g.life.Stop(); question = null; dash = new Run { goAt = n.goAt, with = n.who == slot ? n.other : n.who }; dash.gates.AddRange(net.gates); dash.name = NameOf(dash.with); dashWas = g.me.transform.position; Gates(); break;
                case DashStep.Gate: if (dash == null) break; if (n.who == slot) { if (n.gate > dash.mine) { dash.mine = n.gate; Gates(); } } else if (n.gate > dash.his) { dash.his = n.gate; Lead_(); } break;
                case DashStep.Over:
                {
                    if (dash == null) break; bool won = n.who == slot; var with = dash.name; EndRun(); if (won) Pay(n.prize); string why = n.why == DashWhy.Left ? won ? with + " has given up" : "You have left the race" : n.why == DashWhy.TimeUp ? "The time is up" : n.why == DashWhy.Jumped || n.why == DashWhy.NoCar ? won ? with + " is out" : "You are out" : won ? null : with + " was quicker";
                    g.hud.Say(n.who == Lifts.Nobody ? "NO WINNER" : won ? "YOU WIN" : with + " WINS", won ? (n.ms > 0 ? Ui.Clock(n.ms / 1000f) : why) + (n.prize > 0 ? "   +" + n.prize + " COINS" : "") : why, 3, false, won ? Ui.Accent : Ui.Text); g.sounds.Play(won ? "win_0" : "over_0", .8f); break;
                }
            }
        }
        void EndRun() { if (dash == null) return; dash = null; if (gateNow) gateNow.gameObject.SetActive(false); if (gateNext) gateNext.gameObject.SetActive(false); g.Guide(null, null); }
        // The next gate and the one behind it stand on the road; the line on the map leads to the next one.
        void Gates()
        {
            if (dash == null) return; if (!gateNow) { gateNow = GateView.Make(g, Ui.Accent); gateNext = GateView.Make(g, new Color(.35f, .78f, 1)); } int k = dash.mine; bool has = k < dash.gates.Count, more = k + 1 < dash.gates.Count; gateNow.gameObject.SetActive(has); gateNext.gameObject.SetActive(more); if (has) gateNow.Put(dash.gates[k], k + 1 == dash.gates.Count); if (more) gateNext.Put(dash.gates[k + 1], k + 2 == dash.gates.Count); Lead_();
        }
        void Lead_()
        {
            if (dash == null) return; int k = dash.mine; if (k >= dash.gates.Count) { g.Guide(null, null); return; } g.Guide(F1Car.V(dash.gates[k].place), (k + 1 == dash.gates.Count ? "FINISH" : "GATE " + (k + 1) + "/" + dash.gates.Count) + (dash.mine + dash.his > 0 ? dash.mine > dash.his ? "   1ST" : dash.mine < dash.his ? "   2ND" : "" : ""));
        }
        void DashStep_()
        {
            if (question != null && Time.unscaledTime > questionEnd) question = null; var d = dash; if (d == null) return; double left = d.goAt - net.ServerNow; if (left > 0) { int s = Mathf.CeilToInt((float)left / 1000); if (s != d.said) { d.said = s; if (s > 3) g.hud.Say("RACE: " + d.name, d.gates.Count + " gates. First through the last one wins", 1.6f); else { g.hud.Say(s.ToString(), null, .9f, false, Ui.Accent); g.sounds.Play("light_0", .8f); } } dashWas = g.me.transform.position; return; }
            if (d.said > 0) { d.said = 0; g.hud.Say("GO!", null, 1.1f); g.sounds.Play("go_0", .9f); } if (-left > DashNews.Longest + 8000) { EndRun(); return; }
            var p = g.me.transform.position; if (d.mine < d.gates.Count && !g.walks && Dash.Through(d.gates[d.mine], new N.Vector3(dashWas.x, 0, dashWas.z), new N.Vector3(p.x, 0, p.z), out _)) { d.mine++; g.sounds.Play("checkpoint_0", .7f); Gates(); } dashWas = p;
        }

        // --- Lifts ---------------------------------------------------------------------------------------------------------------
        /// <summary>In whose car the own person sits as a guest, null: in none.</summary>
        public Other host { get; private set; } bool hostSaid; float liftAsked = -99;
        /// <summary>The car of somebody else that the own person stands beside and could ask for a lift, null: none.</summary>
        public Other MayAsk { get; private set; } float mayIn;
        /// <summary>He may get out now: the car stands.</summary>
        public bool MayOut => host?.car != null && host.car.car.Velocity.sqrMagnitude < Lifts.Slow * Lifts.Slow;
        public void AskLift() { var o = MayAsk; if (o == null || Time.unscaledTime < liftAsked + 2) return; liftAsked = Time.unscaledTime; net.AskLift(LiftAsk.Ask, o.who.slot); g.hud.Toast("ASKED " + o.who.who.name + " FOR A LIFT", Ui.Text, false); }
        public void GetOut() { if (host != null) net.AskLift(LiftAsk.Out, 255); }

        void Lifted(LiftStep step, byte guest, byte of)
        {
            if (!wanted || !g.OnOpen) return; others.TryGetValue(guest, out var o); others.TryGetValue(of, out var h); switch (step)
            {
                case LiftStep.Asked: if (o != null && !muted.Contains(o.who.id)) Ask_(o.who.who.name + " WANTS A LIFT", guest, true, Lifts.Answer / 1000f - .5f); break;
                case LiftStep.No: if (guest == slot) g.hud.Toast(h == null ? "NO LIFT JUST NOW" : h.who.who.name + " CANNOT TAKE YOU NOW", Ui.Accent, false); break;
                case LiftStep.In:
                    if (guest == slot) { if (h == null || !g.walks) { net.AskLift(LiftAsk.Out, 255); break; } host = h; g.Seated(true); g.hud.Say("LIFT WITH " + h.who.who.name, "Get out wherever the car stops", 2); nextSend = 0; break; }
                    if (o != null) { o.hostSlot = of; o.by = h; Undress(o); } if (of == slot && o != null) g.hud.Toast(o.who.who.name + " IS IN YOUR CAR", Ui.Green, false); break;
                case LiftStep.Out:
                    if (guest == slot) { Alight(); break; } if (o != null) { o.hostSlot = Lifts.Nobody; o.by = null; } if (of == slot && o != null) g.hud.Toast(o.who.who.name + " HAS GOT OUT", Ui.Text, false); break;
            }
        }
        // Out of the car of the other one, beside it. Also when that car is no longer there.
        void Alight() { var h = host; if (h == null) return; host = null; g.Seated(false, h.car != null ? h.car.car : null); nextSend = 0; }
        void LiftStep_()
        {
            if (host != null) { MayAsk = null; if (!g.walks) { net.AskLift(LiftAsk.Out, 255); host = null; return; } if (!others.ContainsKey(host.who.slot)) Alight(); return; } if ((mayIn -= Time.unscaledDeltaTime) > 0) return; mayIn = .25f; MayAsk = null; if (!g.walks || g.Busy) return;
            float least = 5.5f * 5.5f; var p = g.Here; foreach (var o in near) { if (o.car == null || o.walks || o.hostSlot != Lifts.Nobody || o.car.car.Velocity.sqrMagnitude > 4) continue; float d = (o.car.car.transform.position - p).sqrMagnitude; if (d < least) { least = d; MayAsk = o; } }
        }
        /// <summary>Takes the one who sits beside somebody along: he is where the car is.</summary>
        public void Carry() { if (host?.car == null) return; var t = host.car.car.transform; var w = g.walker; var p = t.position; w.place = new N.Vector3(p.x, p.y, p.z); w.speed = default; w.way = Mathf.Atan2(t.forward.x, t.forward.z); }

        // Into a world, or back into it after a hole in the network: the server tells anew what is so, and hears anew who the own person is.
        void LifeFresh() { EndRun(); question = null; if (host != null) Alight(); Officer = false; told_ = default; roleIn = 0; foreach (var o in others.Values) { o.role = default; o.hostSlot = Lifts.Nobody; o.by = null; } }
        // With the line, all of it goes; what somebody is stays and is told again.
        void LifeDrop() { EndRun(); question = null; if (host != null) Alight(); MayAsk = null; Officer = false; told_ = default; roleIn = 0; net.town.Clear(); if (g.town) g.town.live = false; }
    }

    /// <summary>A gate across the road: two columns of light and a band between them.</summary>
    public sealed class GateView : MonoBehaviour
    {
        Transform left, right, band; static Mesh column, strip;
        public static GateView Make(Game g, Color tone)
        {
            var o = new GameObject("Gate"); o.transform.SetParent(g.land.transform.parent, false); var v = o.AddComponent<GateView>(); var m = new Material(g.assets.glow) { name = "Gate", hideFlags = HideFlags.DontSave }; if (!column) { column = Tube(); strip = Band(); }
            Transform Part(string name, Mesh mesh) => CarLook.Part(o.transform, name, Toned(mesh, tone), m, UnityEngine.Rendering.ShadowCastingMode.Off); v.left = Part("Left", column); v.right = Part("Right", column); v.band = Part("Band", strip); v.mine = m; return v;
        }
        Material mine;
        static Mesh Toned(Mesh m, Color c) { var n = Instantiate(m); n.hideFlags = HideFlags.DontSave; var v = new Color[m.vertexCount]; for (int i = 0; i < v.Length; i++) v[i] = new Color(c.r * .55f, c.g * .55f, c.b * .55f, 1); n.colors = v; return n; }
        static Mesh Tube()
        {
            const int S = 12; var v = new Vector3[(S + 1) * 2]; var u = new Vector2[v.Length]; var t = new int[S * 6]; for (int i = 0; i <= S; i++) { float a = i * Mathf.PI * 2 / S; v[i * 2] = new Vector3(Mathf.Cos(a) * .35f, 0, Mathf.Sin(a) * .35f); v[i * 2 + 1] = v[i * 2] + Vector3.up * 5.2f; u[i * 2] = new Vector2(.5f, .5f); u[i * 2 + 1] = new Vector2(.5f, .8f); if (i == S) break; int q = i * 6, w = i * 2; t[q] = w; t[q + 1] = w + 1; t[q + 2] = w + 3; t[q + 3] = w; t[q + 4] = w + 3; t[q + 5] = w + 2; }
            var m = new Mesh { name = "Gate column", vertices = v, uv = u, triangles = t, hideFlags = HideFlags.DontSave }; m.RecalculateBounds(); return m;
        }
        // One metre wide; the gate stretches it. Both sides are to be seen.
        static Mesh Band() { var m = new Mesh { name = "Gate band", vertices = new[] { new Vector3(-.5f, 4.3f, 0), new Vector3(.5f, 4.3f, 0), new Vector3(-.5f, 5.2f, 0), new Vector3(.5f, 5.2f, 0) }, uv = new[] { new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f) }, triangles = new[] { 0, 2, 3, 0, 3, 1, 0, 3, 2, 0, 1, 3 }, hideFlags = HideFlags.DontSave }; m.RecalculateBounds(); return m; }
        public void Put(in Dash.Gate g, bool last) { transform.SetPositionAndRotation(F1Car.V(g.place), Quaternion.Euler(0, g.way * Mathf.Rad2Deg, 0)); left.localPosition = new Vector3(-g.half, 0, 0); right.localPosition = new Vector3(g.half, 0, 0); band.localScale = new Vector3(g.half * 2, last ? 1.12f : 1, 1); }
        void OnDestroy() { if (mine) Destroy(mine); foreach (var t in new[] { left, right, band }) if (t) Destroy(t.GetComponent<MeshFilter>().sharedMesh); }
    }

    public sealed partial class Game
    {
        /// <summary>He sits in the car of somebody else, who takes him along.</summary>
        public bool IsGuest => walks && openOnline && openOnline.host != null; float rideYaw;
        /// <summary>In: he sits beside the other one, and nothing of him is seen. Out: he stands beside that car, where there is room.</summary>
        public void Seated(bool on, F1Car of = null)
        {
            if (body) body.gameObject.SetActive(!on && walks); sounds.Play("door_0", .7f); fade = Mathf.Max(fade, .55f); if (on) { poses = sprint = false; input.Free(); rideYaw = 0; return; } if (!walks || walker == null) return; var at = Here; float way = walker.way; if (of)
            {
                var t = of.transform; var s = of.Sim.spec; way = Mathf.Atan2(t.forward.x, t.forward.z); foreach (float side in new[] { 1f, -1f, 0f }) { var p = t.TransformPoint(side == 0 ? new Vector3(0, 0, -s.halfLength - .8f) : new Vector3(side * (s.halfWidth + .65f), 0, 0)); p.y = map.Height(p.x, p.z, t.position.y + 1); if (Mathf.Abs(p.y - t.position.y) > 1.3f || Wall(p)) continue; at = p; break; }
            }
            walker.Put(Num(at), way); bodyWay = way; eyeYaw = way * Mathf.Rad2Deg; eyePitch = 12; eyeFar = 4.2f; eyeRest = 0; eyeHigh = at.y;
        }
        // While he is carried: where the car is, and an eye behind it that a thumb turns.
        void Carried(float dt) { openOnline.Carry(); input.stick = Vector2.zero; doing = Act.Sit; var turn = input.turned; input.turned = Vector2.zero; if (turn.sqrMagnitude > 0) { eyeRest = 2.5f; rideYaw += turn.x * 210; eyePitch = Mathf.Clamp(eyePitch - turn.y * 130, 2, 50); } else if ((eyeRest -= dt) < 0) { rideYaw = Mathf.Lerp(Mathf.DeltaAngle(0, rideYaw), 0, 1 - Mathf.Exp(-1.5f * dt)); eyePitch = Mathf.Lerp(eyePitch, 14, 1 - Mathf.Exp(-.8f * dt)); } }
        void CarriedEye(float dt)
        {
            var c = openOnline.host?.car; if (c == null || !c.car) return; openOnline.Carry(); var t = c.car.transform; float way = Mathf.Atan2(t.forward.x, t.forward.z) * Mathf.Rad2Deg; eyeYaw += Mathf.DeltaAngle(eyeYaw, way + rideYaw) * (1 - Mathf.Exp(-(eyeRest > 0 ? 14 : 3.5f) * dt)); var s = c.car.Sim.spec; var q = Quaternion.Euler(eyePitch, eyeYaw, 0); var head = t.position + Vector3.up * 1.5f; float far = s.halfLength + 4.2f; for (float d = 1; d <= far; d += .5f) { var e = head + q * Vector3.back * d; if (e.y < map.Height(e.x, e.z, e.y + .6f) + .25f || InWall(e)) { far = Mathf.Max(1.5f, d - .5f); break; } }
            var at = head + q * Vector3.back * far; at.y = Mathf.Max(at.y, map.Height(at.x, at.z, at.y + .6f) + .25f); cam.nearClipPlane = .1f; cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 60, 1 - Mathf.Exp(-5 * dt)); cam.transform.SetPositionAndRotation(at, q); eyeHigh = t.position.y;
        }
    }
}
