using System;
using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// The open world with up to fifty real people. Tells the server where the own car is, shows the others who are near as cars and the rest as dots on the map,
    /// and carries what somebody shows of his car: another car, paint, doors, lamps, horn and a few words.
    /// </summary>
    [DefaultExecutionOrder(-39)]
    public sealed class OpenOnline : MonoBehaviour
    {
        public sealed class Other
        {
            public Roamer who; public RoverFollower follow; public OpenCar car; public Vector2 dot; public float dotAt = -99, newsAt = -99, wordEnd; public string word; public int coat, kind;
            /// <summary>Where the car is on the map, as far as one knows.</summary>
            public Vector2 At => car != null ? new Vector2(car.car.transform.position.x, car.car.transform.position.z) : dot;
            public bool Known => car != null || Time.unscaledTime - dotAt < 6;
        }
        public Game g; public readonly Dictionary<byte, Other> others = new Dictionary<byte, Other>(); NetClient net => g.online.net;
        /// <summary>The person wants to drive with others; the server has said yes.</summary>
        public bool wanted { get; private set; } public bool inside { get; private set; } public byte slot { get; private set; }
        /// <summary>So many people are in this world, the own car with them.</summary>
        public int People => inside ? others.Count + 1 : 0;
        /// <summary>No more than so many of the others are drawn with every detail.</summary>
        const int Full = 16, Middle = 26; double lag; bool lagGood; float nextSend, askedAt = -99, sort, made; int sky = -1; readonly List<Other> near = new List<Other>(); public Action Fresh; string lastWord; float wordRest;

        public static OpenOnline Make(Game g)
        {
            var o = new GameObject("Open world online").AddComponent<OpenOnline>(); o.g = g; var n = g.online.net; n.RoamersCame += o.Came; n.RoverMoved += o.Moved; n.DotMoved += (k, x, z) => { if (o.others.TryGetValue(k, out var c)) { c.dot = new Vector2(x, z); c.dotAt = Time.unscaledTime; } }; n.CalledOut += o.Called; n.Changed += () => { if (n.link != Link.On) o.inside = false; o.Fresh?.Invoke(); }; n.Refused += why => { if (o.wanted && n.link == Link.Off) { o.Drop(); o.wanted = false; } }; return o;
        }

        // --- In and out ------------------------------------------------------------------------------------------------
        /// <summary>From now on with others, or alone again. The world on the screen stays as it is.</summary>
        public void Want(bool on) { if (wanted == on) return; wanted = on; if (on) { askedAt = -99; g.online.wanted = false; g.online.note = ""; if (net.room != null) g.online.Leave(); } else Quit(); Fresh?.Invoke(); }
        void Quit() { if (net.link == Link.On && inside) net.Roam(false); Drop(); sky = -1; if (g.OnOpen) g.SkyBack(); if (!g.online.wanted && net.room == null) net.Close(); }
        void Drop() { foreach (var o in others.Values) Away(o); others.Clear(); near.Clear(); inside = false; }
        /// <summary>The open world is on the screen now, or no longer.</summary>
        public void Entered() { askedAt = -99; lagGood = false; }
        public void Left() { if (!wanted) return; wanted = false; if (net.link == Link.On && inside) net.Roam(false); Drop(); sky = -1; }
        /// <summary>The own car stands somewhere else now: nobody may be inside it.</summary>
        public void Jumped() { foreach (var o in others.Values) o.car?.Ghost(); nextSend = 0; }
        /// <summary>Another car or paint.</summary>
        public void Changed() { if (inside) g.online.Tell(); nextSend = 0; }
        public void Say(int phrase) { if (!inside || Time.unscaledTime < wordRest) return; wordRest = Time.unscaledTime + 1; net.Call((byte)phrase); }

        /// <summary>One line on how it stands, for the box in the corner and the map.</summary>
        public string State(out Color tone)
        {
            tone = Ui.Muted; if (!wanted) return "SOLO"; if (inside) { tone = Ui.Green; return People + "/" + Plains.Most + " ONLINE"; } tone = Ui.Accent; if (net.link == Link.On) return Time.unscaledTime - firstAsk > 6 ? "SERVER NEEDS AN UPDATE" : "CONNECTING"; if (net.link == Link.Off && net.refused != Refusal.None) { tone = Ui.Red; return "NOT CONNECTED"; } return net.link == Link.Lost ? "NO NETWORK" : "CONNECTING";
        }
        float firstAsk;

        // --- Time: that of the game, tied softly to that of the server, as in a race --------------------------------------
        public double Now => Time.timeAsDouble * 1000 + lag; public double FixedNow => Time.fixedTimeAsDouble * 1000 + lag;

        void Update()
        {
            if (!wanted || !g.OnOpen) return; float real = Time.unscaledDeltaTime; if (net.link == Link.Off && net.refused == Refusal.None && Time.unscaledTime - askedAt > 3) { askedAt = Time.unscaledTime; g.online.Connect(); }
            if (net.link != Link.On || !net.ClockGood) { firstAsk = Time.unscaledTime; return; } if (!inside) { if (Time.unscaledTime - askedAt > 2.5f && g.stage == Stage.Racing) { askedAt = Time.unscaledTime; g.online.Tell(); net.Roam(true); } return; }
            double off = net.ServerNow - Now; if (!lagGood || Math.Abs(off) > 150) { lag += off; lagGood = true; } else lag += off * (1 - Math.Exp(-2 * real));
            int s = Plains.Sky(net.ServerNow); if (s != sky) { bool first = sky < 0; sky = s; g.SharedSky(s, first); } sort -= real; if (sort <= 0) { sort = .3f; Sort(); }
        }
        // Who is near gets a car, who has gone far away gives it back; the nearest ones show every detail.
        static Vector3 eye; static readonly Comparison<Other> Nearest = (a, b) => (a.car.car.transform.position - eye).sqrMagnitude.CompareTo((b.car.car.transform.position - eye).sqrMagnitude);
        void Sort()
        {
            near.Clear(); eye = g.me.transform.position; float now = Time.unscaledTime; foreach (var o in others.Values) { if (o.car != null && now - o.newsAt > 4 || o.car != null && (o.car.car.transform.position - eye).sqrMagnitude > 440 * 440) Away(o); if (o.car != null) near.Add(o); if (o.word != null && now > o.wordEnd) o.word = null; } near.Sort(Nearest); for (int i = 0; i < near.Count; i++) if (near[i].car.car.Look is RacerRival r) r.least = i < Full ? 0 : i < Middle ? 1 : 2;
        }
        /// <summary>The others who are near, the nearest first.</summary>
        public IReadOnlyList<Other> Near => near;
        void Away(Other o) { if (o.car == null) return; o.dot = o.At; o.dotAt = Time.unscaledTime; var c = o.car.car; o.car = null; if (c) { c.gameObject.SetActive(false); Destroy(c.gameObject); } }

        void FixedUpdate()
        {
            if (!inside || !g.OnOpen || !lagGood || g.stage != Stage.Racing || g.Moving) return; nextSend -= Time.fixedDeltaTime; if (nextSend > .0001f) return; var me = g.me; var p = me.Body.position; var q = me.Body.rotation; var v = me.Velocity; float least = 1e9f; foreach (var o in others.Values) if (o.car != null) least = Mathf.Min(least, (o.car.car.transform.position - p).sqrMagnitude); var show = me.show; show.Horn = g.input.horn; bool other = show.bits != told; told = show.bits;
            var s = RoverState.Of(me.Sim, new System.Numerics.Vector3(p.x, p.y, p.z), new System.Numerics.Quaternion(q.x, q.y, q.z, q.w), new System.Numerics.Vector3(v.x, v.y, v.z), show.bits, Plains.Stamp(FixedNow)); float gap = Plains.Tell(Mathf.Sqrt(least), s.Still && !other) / 1000f; nextSend += gap; if (nextSend < 0) nextSend = gap; net.Rove(s);
        }
        ushort told;

        // --- News --------------------------------------------------------------------------------------------------------
        void Came(RoamersNews what, byte own, List<Roamer> list)
        {
            if (!wanted || !g.OnOpen) return; if (what == RoamersNews.All) { slot = own; bool first = !inside; inside = true; nextSend = 0; foreach (var k in new List<byte>(others.Keys)) if (!list.Exists(r => r.slot == k && r.id == others[k].who.id)) { Away(others[k]); others.Remove(k); } if (first) { lagGood = false; g.sounds.Play("pop_0", .5f); } }
            foreach (var r in list)
            {
                if (what == RoamersNews.Gone) { if (r.slot == own) { Drop(); askedAt = -99; } else if (others.TryGetValue(r.slot, out var gone)) { if (gone.car != null) g.hud.roam?.Feed(gone.who.who.name + " HAS LEFT"); Away(gone); others.Remove(r.slot); } continue; } if (r.slot == own) continue;
                if (!others.TryGetValue(r.slot, out var o) || o.who.id != r.id) { if (o != null) Away(o); others[r.slot] = o = new Other { follow = new RoverFollower(g.map) }; if (what == RoamersNews.One) g.hud.roam?.Feed(r.who.name + " IS HERE"); }
                bool other = o.who.who.car != r.who.car || o.who.who.paint != r.who.paint; o.who = r; if (other && o.car != null) { var at = o.car.car.transform; g.effects.Swapped(at.position); g.sounds.Play("swap_0", .35f * Mathf.Clamp01(1 - (at.position - g.me.transform.position).magnitude / 90)); Away(o); Build(o); }
                else if (o.car != null) o.car.car.driver = r.who.name;
            }
            Fresh?.Invoke();
        }
        void Moved(byte k, RoverState s)
        {
            if (!inside || !others.TryGetValue(k, out var o)) return; bool jump = o.follow.Take(s, net.ServerNow); o.newsAt = Time.unscaledTime; if (jump) o.car?.Jumped(); if (o.car == null && Time.unscaledTime - made > .05f && (F1Car.V(s.place) - g.me.transform.position).sqrMagnitude < 420 * 420) { made = Time.unscaledTime; Build(o); }
        }
        void Build(Other o)
        {
            var who = o.who.who; o.kind = who.car < Cars.All.Length ? who.car : 0; o.coat = who.paint % Coats.Names.Length; var c = F1Car.Make(g.assets, g.circuit, Cars.Online(o.kind), o.kind > 0 ? 10 + o.coat : RivalLook.Own + who.paint % 5, who.name, false, o.coat, o.kind); c.go = true; c.Sim.wet = g.me.Sim.wet; o.car = new OpenCar(c, o.who.slot, o.follow, g.map, this); if (o.follow.Has) { var a = o.follow.At(Now); c.transform.SetPositionAndRotation(F1Car.V(a.place), new Quaternion(a.turned.X, a.turned.Y, a.turned.Z, a.turned.W)); c.Body.position = c.transform.position; c.Body.rotation = c.transform.rotation; } sort = 0;
        }
        void Called(byte k, byte phrase)
        {
            if (phrase >= Plains.Phrases.Length) return; var word = Plains.Phrases[phrase]; if (k == slot) { g.hud.roam?.Feed("YOU: " + word); return; } if (!others.TryGetValue(k, out var o)) return; o.word = word; o.wordEnd = Time.unscaledTime + 5; g.hud.roam?.Feed(o.who.who.name + ": " + word, Ui.Accent); g.sounds.Play("pop_0", .5f);
        }

        void OnApplicationPause(bool pause) { if (!pause && wanted) { net.Resync(); lagGood = false; } }
    }

    public sealed partial class Game
    {
        public OpenOnline openOnline { get; private set; }
        /// <summary>The open world on the screen is one with other people: nothing stands still, and all have the same sky.</summary>
        public bool OpenRoom => OnOpen && openOnline && openOnline.wanted;
        /// <summary>Other people drive too, so there is no pause.</summary>
        public bool Together => OnlineRace || OpenRoom;
        /// <summary>From the menu into the open world. online: with others.</summary>
        public void BeginOpen(bool with) { save.openWith = with; save.Keep(); openOnline.Want(with); Begin(Mode.Open); }
        /// <summary>Inside the open world: with others from now on, or alone.</summary>
        public void OpenWith(bool with) { if (!OnOpen) return; save.openWith = with; save.Keep(); openOnline.Want(with); if (with) Time.timeScale = 1; hud.Say(with ? "ONLINE" : "SOLO", with ? "Real people only, up to " + Net.Plains.Most : "Nobody else is here", 1.4f); }
        /// <summary>While the large map covers the picture the world stands still, but for others it goes on.</summary>
        public void Hold(bool on) { if (paused) return; Time.timeScale = on && !Together ? 0 : 1; AudioListener.pause = on && !Together; }
        /// <summary>From inside the map straight into the search for a race against people.</summary>
        public void GoQuick() { Pause(false); online.wanted = true; ToMenu("Online"); menus.QuickNow(); }
        public void SharedSky(int i, bool first) { if (!OnOpen) return; SkyOver(i); if (!first || stage == Stage.Racing) fade = Mathf.Max(fade, .5f); }
        public void SkyBack() { SkyOver(Mathf.Clamp(save.openSky, 0, 4)); fade = Mathf.Max(fade, .4f); }
    }
}
