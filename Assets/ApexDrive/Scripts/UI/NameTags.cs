using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>
    /// The names above other people, in an online race and in the open world. There also what they say, what they work as, and how much the police want them.
    /// The nearest come first: a name that would lie over another one stays away.
    /// </summary>
    public sealed class NameTags : MonoBehaviour
    {
        sealed class Tag { public RectTransform box, starRow; public Text word; public CanvasGroup see; public Object of; public string says, name; public Role role; public int guests; public readonly Shape[] stars = new Shape[5]; }
        struct Shown { public Vector3 at; public Object of; public string name, says; public Role role; public int guests; }
        const float Far = 100, Spoken = 60; readonly List<Rect> taken = new List<Rect>(); readonly List<OtherCar> near = new List<OtherCar>(); readonly List<Shown> all = new List<Shown>(); readonly List<Tag> tags = new List<Tag>();
        static Vector3 from; static readonly System.Comparison<OtherCar> Nearest = (a, b) => (a.car.transform.position - from).sqrMagnitude.CompareTo((b.car.transform.position - from).sqrMagnitude);
        Game g; RectTransform area; Text slow; float look;

        public static NameTags Make(Game g)
        {
            var r = Ui.Fill(g.hudCanvas.transform, "Names"); Ui.Alone(r); var o = r.gameObject.AddComponent<NameTags>(); o.g = g; o.area = r;
            o.slow = Ui.Label(r, "", 18, Ui.Red, new Vector2(.5f, 1), 0, -92, 300, 24, TextAnchor.MiddleCenter, Ui.Face.Bold); return o;
        }
        Tag Get(int i)
        {
            while (tags.Count <= i)
            {
                var b = Ui.Box(area, "Name", Vector2.zero, new Vector2(.5f, 0), 0, 0, 120, 24); Ui.Panel(b, new Color(.04f, .05f, .06f, .55f), 6, 4);
                var t = new Tag { box = b, see = b.gameObject.AddComponent<CanvasGroup>(), word = Ui.Label(Ui.Fill(b, "Word", 0, 1, 0, 1), "", 17, Ui.Text, TextAnchor.LowerCenter) }; t.see.blocksRaycasts = false;
                t.starRow = Ui.Box(b, "Stars", new Vector2(.5f, 1), new Vector2(.5f, 0), 0, 3, 90, 16);
                for (int k = 0; k < 5; k++) t.stars[k] = Star(t.starRow, k, 15, Roles.Wanted);
                t.starRow.gameObject.SetActive(false); tags.Add(t);
            }
            return tags[i];
        }

        static readonly Vector2[] star = MakeStar();
        static Vector2[] MakeStar() { var v = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5, r = i % 2 == 0 ? .36f : .17f; v[i] = new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r); } return v; }
        /// <summary>A small star with five points. The letters of the game have none.</summary>
        public static Shape Star(Transform on, int place, float size, Color tone)
        {
            var b = Ui.Box(on, "Star", new Vector2(0, .5f), new Vector2(.5f, .5f), size * .55f + place * size * 1.06f, 0, size, size); return Maps.Draw(b, "Shape", System.Array.ConvertAll(star, v => v * size), size * .30f, tone);
        }

        void LateUpdate()
        {
            bool open = g.OpenRoom && g.openOnline.inside && !g.photo && !g.hud.roam.MapIsOpen; int n = 0; bool on = (g.OnlineRace || open) && g.stage != Stage.Over && !g.paused;
            if (on && g.cam) { Gather(open); n = Lay(); }
            for (int i = n; i < tags.Count; i++) if (tags[i].box.gameObject.activeSelf) { tags[i].box.gameObject.SetActive(false); tags[i].of = null; }
            look -= Time.unscaledDeltaTime; if (look > 0) return; look = .5f;
            int p = g.online.net.ping; var say = on && p > 220 ? "WEAK NETWORK  " + p + " MS" : ""; if (slow.text != say) slow.text = say;
        }

        void Gather(bool open)
        {
            from = g.cam.transform.position; near.Clear(); all.Clear();
            if (!open)
            {
                foreach (var c in g.online.others.Values) if (c.car) near.Add(c);
                near.Sort(Nearest); foreach (var c in near) all.Add(new Shown { at = c.car.transform.position + Vector3.up * 1.45f, of = c.car, name = c.car.driver }); return;
            }
            var w = g.openOnline; foreach (var o in w.others.Values) if (w.OnFeet(o)) all.Add(new Shown { at = o.body.transform.position + Vector3.up * 1.95f, of = o.body, name = o.who.who.name, says = o.word, role = o.role });
            foreach (var o in w.Near) if (o.car != null && o.car.car) near.Add(o.car);
            near.Sort(Nearest); foreach (var c in near)
            {
                if (!w.others.TryGetValue(c.number, out var who) || who.walks) continue; int guests = 0; string says = who.word;
                // Who sits beside him speaks from the same car.
                foreach (var o in w.others.Values) if (o.Sits && o.by == who) { guests++; says ??= o.word; }
                if (w.host == who) guests++;
                all.Add(new Shown { at = c.car.transform.position + Vector3.up * (Cars.Of(c.car.model).high + .35f), of = c.car, name = c.car.driver, says = says, role = who.role, guests = guests });
            }
        }

        int Lay()
        {
            int n = 0; var size = area.rect.size; taken.Clear(); foreach (var s in all)
            {
                float d = (s.at - from).magnitude; if (d > Far) continue; var v = g.cam.WorldToViewportPoint(s.at); if (v.z < 1 || v.x < -.05f || v.x > 1.05f || v.y < 0 || v.y > 1) continue;
                var t = Get(n); var says = d < Spoken ? s.says : null; if (t.of != s.of || t.says != says || t.name != s.name || t.guests != s.guests || !t.role.Equals(s.role)) Write(t, s, says);
                float big = Mathf.Lerp(1.15f, .7f, d / Far), wide = t.box.sizeDelta.x * big, high = (t.box.sizeDelta.y + (t.role.stars > 0 ? 18 : 0)) * big; var here = new Rect(v.x * size.x - wide * .5f, v.y * size.y, wide, high);
                bool free = true; foreach (var o in taken) if (o.Overlaps(here)) { free = false; break; } if (!free) continue;
                taken.Add(here); n++; if (!t.box.gameObject.activeSelf) t.box.gameObject.SetActive(true);
                t.box.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); t.box.localScale = Vector3.one * big; t.see.alpha = Mathf.Clamp01((Far - d) / 40) * Mathf.Clamp01((d - 3) / 3);
            }
            return n;
        }
        // Only when something of it is different, because putting letters together costs more than everything else here.
        void Write(Tag t, in Shown s, string says)
        {
            t.of = s.of; t.says = says; t.name = s.name; t.role = s.role; t.guests = s.guests; int lines = 1; string work = Roles.Word(s.role.job), name = s.name + (s.guests > 0 ? " +" + s.guests : "");
            if (work != null) name = "<size=13><color=" + Roles.Hex(s.role.job) + ">" + work + "</color></size>  " + name;
            if (says != null) { var w = Broken(says, 30, out int more); lines += more; name = "<color=#ffd21e><size=" + (says.Length > 20 ? 18 : 22) + ">" + w + "</size></color>\n" + name; }
            t.word.text = name; t.box.sizeDelta = new Vector2(t.word.preferredWidth + 22, lines == 1 ? 24 : 24 + (lines - 1) * (says.Length > 20 ? 22 : 30));
            bool wanted = s.role.stars > 0; if (t.starRow.gameObject.activeSelf != wanted) t.starRow.gameObject.SetActive(wanted); if (!wanted) return;
            for (int i = 0; i < 5; i++) t.stars[i].enabled = i < s.role.stars; t.starRow.sizeDelta = new Vector2(s.role.stars * 15.9f, 16);
        }
        /// <summary>A long line in several short ones, cut between words where that is possible.</summary>
        public static string Broken(string text, int most, out int lines)
        {
            lines = 1; if (text.Length <= most) return text; var b = new System.Text.StringBuilder(text.Length + 4); int at = 0; while (text.Length - at > most) { int cut = text.LastIndexOf(' ', at + most, most / 2); if (cut < 0) cut = at + most; b.Append(text, at, cut - at).Append('\n'); at = cut < text.Length && text[cut] == ' ' ? cut + 1 : cut; lines++; }
            b.Append(text, at, text.Length - at); return b.ToString();
        }
    }

    /// <summary>How the work of somebody and his stars look beside his name and on the map.</summary>
    public static class Roles
    {
        public static readonly Color Wanted = new Color(1, .30f, .24f), Force = new Color(.36f, .62f, 1), Help = new Color(1, .55f, .75f), Cab = new Color(1, .82f, .12f), Other = new Color(.62f, .86f, .92f);
        /// <summary>A short word for a job, null for who has none that the others care about.</summary>
        public static string Word(byte job)
        {
            switch ((Job)job) { case Job.Police: return "POLICE"; case Job.Medic: return "MEDIC"; case Job.Taxi: return "TAXI"; case Job.Bus: return "BUS"; case Job.Truck: return "TRUCK"; case Job.Service: return "SERVICE"; case Job.Courier: return "COURIER"; default: return null; }
        }
        public static Color Tone(byte job) { switch ((Job)job) { case Job.Police: return Force; case Job.Medic: return Help; case Job.Taxi: return Cab; default: return Other; } }
        static readonly string[] hex = new string[32];
        public static string Hex(byte job) => hex[job & 31] ??= "#" + ColorUtility.ToHtmlStringRGB(Tone(job));
        /// <summary>The colour of somebody's dot on the map: red for who is wanted, blue for the police, else the one that all have.</summary>
        public static Color Dot(in Role r, Color plain) => r.stars > 0 ? Wanted : r.job == (byte)Job.Police ? Force : r.job == (byte)Job.Medic ? Help : plain;
    }
}
