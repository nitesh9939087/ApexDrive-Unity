using System;
using System.Text;
using ApexDrive.Net;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// Keeps what somebody has reached (coins, cars, upgrades, stars, championship, records) in the account of the login: after a race, in the menu,
    /// over a line that is opened for a moment only. Another phone, or the game installed once more, gets it back with the same login. When two
    /// phones have both gone on, nothing is lost: of each thing the better one counts.
    /// </summary>
    public sealed class Cloud
    {
        [Serializable] sealed class Bag { public int format = 1, stars; public string save, season; }
        // of: whose progress lies on this phone. number: how new it was when phone and server last agreed. coins: how many there were then. mark: of what the server has.
        [Serializable] sealed class Aside { public string bag, mark; public int number, coins; }
        const string AsideKey = "apex-cloud-aside-", OfKey = "apex-cloud-of", NumberKey = "apex-cloud-number", CoinsKey = "apex-cloud-coins", MarkKey = "apex-cloud-mark";
        readonly Online on; readonly Game g; float look = 3, nextTry, answerBy, onSince = -1, welcome = -99; bool heard, asking, waiting, news, quiet, dialled, silent, tooNew; int touched = -1, sentCoins; string sentMark;

        public Cloud(Online on, Game g) { this.on = on; this.g = g; on.net.KeptCame += Came; }

        static float Now => Time.unscaledTime;
        /// <summary>How it stands, for the page of the account.</summary>
        public string Word => tooNew ? "A newer game has saved here. Please update this one." : silent ? "This server cannot keep coins and cars yet." : Now < welcome + 20 ? "Welcome back! Your coins, cars and records are here again." : heard && !news && !waiting ? "Coins, cars and records are saved." : "Saving" + new string('.', 1 + (int)(Now * 3) % 3);
        public bool Saved => heard && !news && !waiting;

        string Pack() => JsonUtility.ToJson(new Bag { save = g.save.Text, season = Season.Kept, stars = Goals.Stars });
        static string Mark(string bag) => Wire.Mark(Encoding.UTF8.GetBytes(bag)).ToString();
        /// <summary>Somebody has just logged in: what does the server have of them?</summary>
        public void Again() { heard = waiting = silent = tooNew = false; nextTry = 0; look = 0; touched = -1; }

        public void Step(float dt)
        {
            look -= dt; if (look > 0) return; look = .4f; var n = on.net; if (n.link == Link.On) { if (onSince < 0) onSince = Now; dialled = false; } else onSince = -1; if (!on.Known || tooNew) { Hang(); return; }
            if (touched != Save.Touched) { touched = Save.Touched; news = Mark(Pack()) != PlayerPrefs.GetString(MarkKey, ""); }
            // An old server says nothing at all.
            if (waiting) { if (n.link == Link.On && Now < answerBy) return; waiting = false; if (n.link == Link.On) { silent = true; nextTry = Now + 120; } }
            if (heard && !news) { Hang(); return; } if (g.stage == Stage.Racing || g.stage == Stage.Lights) return; if (Now < nextTry) { if (nextTry - Now > 5) Hang(); return; }
            if (n.link == Link.On) { if (n.login.state == LoginState.In) Send(true); else if (Now > onSince + 6) { nextTry = Now + 120; Hang(); } return; }
            // The pages of ONLINE look for the server by themselves. From everywhere else the phone calls it once and hangs up again.
            if (n.link != Link.Off || on.wanted) return; if (dialled) { dialled = quiet = false; nextTry = Now + 120; return; } dialled = quiet = true; on.Connect();
        }
        /// <summary>Ends the line that was opened only for this.</summary>
        void Hang() { if (!quiet) return; quiet = false; if (!on.wanted && !on.racing && on.net.room == null && !(on.g.openOnline && on.g.openOnline.wanted)) on.net.Close(); }
        /// <summary>The page that needed the line is closed: it stays open only as long as there is something to be kept.</summary>
        public void Leave() => quiet = true;

        void Send(bool answer)
        {
            var bag = Pack(); sentMark = Mark(bag); sentCoins = g.save.credits; bool same = sentMark == PlayerPrefs.GetString(MarkKey, "") && PlayerPrefs.GetInt(NumberKey, 0) > 0;     // the first question of all only asks: it may be another person than before
            asking = !heard; if (asking) same = true; var b = Encoding.UTF8.GetBytes(bag); if (!Progress.Good(b)) { Debug.LogWarning("Cloud: " + b.Length + " bytes"); tooNew = true; return; }
            if (on.net.Keep(PlayerPrefs.GetString(OfKey, ""), PlayerPrefs.GetInt(NumberKey, 0), same ? null : b) && answer) { waiting = true; answerBy = Now + 8; }
        }
        /// <summary>Before somebody logs out: the last news go along.</summary>
        public void Last() { if (on.net.link == Link.On && on.net.login.state == LoginState.In && heard && news) Send(false); }

        void Came(string of, int number, byte[] b)
        {
            waiting = false; silent = false; if (!on.Known) return; nextTry = Now + 1.2f; string had = PlayerPrefs.GetString(OfKey, "");
            // Not in the middle of a race, and not while another car stands on the stage.
            if ((b != null || had != "" && had != of) && (g.stage != Stage.Menu || g.season.on || g.pick >= 0)) { nextTry = Now + 3; return; }
            if (had != "" && had != of) Change(had, of); bool mine = had != "";
            // The server has what was sent, or has nothing newer than this phone.
            if (b == null) { heard = true; if (!asking) Agree(of, number, sentCoins, sentMark); else if (number == 0 || number != PlayerPrefs.GetInt(NumberKey, 0)) Agree(of, number, -1, ""); else { touched = -1; look = 0; on.Fresh?.Invoke(); } return; }
            Bag o = null; Save there = null; bool newer = false; try { o = JsonUtility.FromJson<Bag>(Encoding.UTF8.GetString(b)); there = o == null ? null : Save.Read(o.save, out newer); } catch (Exception e) { Debug.LogWarning("Cloud: " + e.Message); }
            if (newer || o != null && o.format > 1) { tooNew = true; return; } heard = true; if (there == null) { Agree(of, number, -1, ""); return; }
            // Nothing of its own on this phone, or it belongs to somebody else: then the other one is simply the right one.
            var mark = PlayerPrefs.GetString(MarkKey, ""); bool fresh = g.save.Untouched_;
            if (fresh || mine && Mark(Pack()) == mark) { g.save.Take(there); if (fresh) { g.save.Habits(there); welcome = Now; } Season.Kept = o.season; Goals.Stars = o.stars; g.Restored(); Agree(of, number, there.credits, Mark(Pack())); }
            else { g.save.Join(there, mine ? PlayerPrefs.GetInt(CoinsKey, -1) : -1); Season.Kept = Season.Join(Season.Kept, o.season); Goals.Stars = Mathf.Max(Goals.Stars, o.stars); g.Restored(); Agree(of, number, there.credits, ""); }
        }
        /// <summary>Another person logs in on this phone: what the last one has reached is put aside until they come again, and does not become that of the new one.</summary>
        void Change(string from, string to)
        {
            PlayerPrefs.SetString(AsideKey + from, JsonUtility.ToJson(new Aside { bag = Pack(), mark = PlayerPrefs.GetString(MarkKey, ""), number = PlayerPrefs.GetInt(NumberKey, 0), coins = PlayerPrefs.GetInt(CoinsKey, -1) })); Aside a = null; Bag o = null; Save s = null; try { var t = PlayerPrefs.GetString(AsideKey + to, ""); if (t != "") { a = JsonUtility.FromJson<Aside>(t); o = JsonUtility.FromJson<Bag>(a.bag); s = Save.Read(o.save, out _); } } catch (Exception e) { Debug.LogWarning("Cloud: " + e.Message); }
            g.save.Take(s ?? new Save()); Season.Kept = s != null ? o.season : ""; Goals.Stars = s != null ? o.stars : 0; g.Restored(); PlayerPrefs.DeleteKey(AsideKey + to); Agree(to, s != null ? a.number : 0, s != null ? a.coins : -1, s != null ? a.mark : "");
        }
        void Agree(string of, int number, int coins, string mark) { PlayerPrefs.SetString(OfKey, of); PlayerPrefs.SetInt(NumberKey, number); PlayerPrefs.SetInt(CoinsKey, coins); PlayerPrefs.SetString(MarkKey, mark); PlayerPrefs.Save(); touched = -1; look = 0; on.Fresh?.Invoke(); }
    }
}
