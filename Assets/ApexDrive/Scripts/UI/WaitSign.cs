using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>
    /// QUICK RACE has only real people in it, so one may have to wait for them, and can drive alone meanwhile. This sign in the
    /// corner says how the search goes. The race then begins by itself, see Game.BeginOnline.
    /// </summary>
    public sealed class WaitSign : MonoBehaviour
    {
        Game g; GameObject box; Text word, more; Shape tag; float next; int seen;

        public static WaitSign Make(Game g)
        {
            Vector2 left = new Vector2(0, 1), side = new Vector2(0, .5f); var r = Ui.Fill(g.hudCanvas.transform, "Waiting"); r.gameObject.AddComponent<SafeArea>(); var o = r.gameObject.AddComponent<WaitSign>(); o.g = g; var b = Ui.Box(r, "Sign", left, left, 22, -18, 312, 74); Ui.Alone(b); Ui.Panel(b, Ui.Glass, 9, 12); o.box = b.gameObject;
            o.tag = Ui.Panel(Ui.Box(b, "Tag", side, side, 7, 0, 5, 50), Ui.Accent, 2, 8); o.word = Ui.Label(b, "", 30, Ui.Text, side, 28, 12, 280, 36, TextAnchor.MiddleLeft, Ui.Face.Title, side); o.more = Ui.Label(b, "", 18, Ui.Muted, side, 28, -17, 280, 26, TextAnchor.MiddleLeft, Ui.Face.Bold, side); b.gameObject.SetActive(false); return o;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + .25f; var on = g.online; bool show = on.Waiting && g.stage == Stage.Racing && g.mode == Mode.TimeAttack; if (box.activeSelf != show) box.SetActive(show); var r = on.net.room; if (!show) { seen = r == null ? 0 : r.members.Count; return; }
            // Somebody has come.
            if (r.members.Count > seen && seen > 0) { var m = r.members[r.members.Count - 1]; if (m.id != on.net.id) { g.hud.Toast(m.who.name + " IS HERE", Ui.Accent, false); g.sounds.Play("near_0", .6f); } } seen = r.members.Count;
            string a, b; if (on.net.link != Link.On) { a = "NO NETWORK"; b = "LOOKING FOR THE SERVER"; }
            else if (on.called || r.startsAt > 0) { int s = Mathf.Max(0, Mathf.CeilToInt((float)(r.startsAt - on.net.ServerNow) / 1000)); a = on.called || s == 0 ? "HERE WE GO" : "RACE IN " + s; b = r.members.Count + " DRIVERS"; }
            else { a = "LOOKING FOR DRIVERS"; b = on.Since + (on.net.racing > 0 ? "   " + on.net.racing + (on.net.racing == 1 ? " IS" : " ARE") + " RACING JUST NOW" : ""); }
            var tone = r.startsAt > 0 || on.called ? Ui.Accent : Ui.Text; if (word.text != a) word.text = a; if (word.color != tone) word.color = tone; if (more.text != b) more.text = b;
        }
    }
}
