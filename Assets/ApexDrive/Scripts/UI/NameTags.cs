using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The names above the cars of other people in an online race.</summary>
    public sealed class NameTags : MonoBehaviour
    {
        sealed class Tag { public RectTransform box; public Text word; public CanvasGroup see; public Object of; public string says; }
        const float Far = 100; readonly List<Rect> taken = new List<Rect>(); readonly List<OtherCar> near = new List<OtherCar>(); readonly List<(Vector3 at, Object of, string name, string says)> all = new List<(Vector3, Object, string, string)>(); static Vector3 from; static readonly System.Comparison<OtherCar> Nearest = (a, b) => (a.car.transform.position - from).sqrMagnitude.CompareTo((b.car.transform.position - from).sqrMagnitude); Game g; RectTransform area; readonly List<Tag> tags = new List<Tag>(); Text slow; float look;

        public static NameTags Make(Game g)
        {
            var r = Ui.Fill(g.hudCanvas.transform, "Names"); Ui.Alone(r); var o = r.gameObject.AddComponent<NameTags>(); o.g = g; o.area = r; o.slow = Ui.Label(r, "", 18, Ui.Red, new Vector2(.5f, 1), 0, -92, 300, 24, TextAnchor.MiddleCenter, Ui.Face.Bold); return o;
        }
        Tag Get(int i)
        {
            while (tags.Count <= i) { var b = Ui.Box(area, "Name", Vector2.zero, new Vector2(.5f, 0), 0, 0, 120, 24); Ui.Panel(b, new Color(.04f, .05f, .06f, .55f), 6, 4); var t = new Tag { box = b, see = b.gameObject.AddComponent<CanvasGroup>(), word = Ui.Label(Ui.Fill(b, "Word"), "", 17, Ui.Text) }; t.see.blocksRaycasts = false; tags.Add(t); } return tags[i];
        }

        void LateUpdate()
        {
            bool open = g.OpenRoom && g.openOnline.inside && !g.photo && !g.hud.roam.MapIsOpen; int n = 0; bool on = (g.OnlineRace || open) && g.stage != Stage.Over && !g.paused; if (on && g.cam)
            {
                var size = area.rect.size; var eye = from = g.cam.transform.position; taken.Clear(); near.Clear(); if (open) { foreach (var o in g.openOnline.Near) if (o.car != null && o.car.car) near.Add(o.car); } else foreach (var c in g.online.others.Values) if (c.car) near.Add(c); near.Sort(Nearest); all.Clear(); if (open) foreach (var o in g.openOnline.Walkers) all.Add((o.body.transform.position + Vector3.up * 1.95f, o.body, o.who.who.name, o.word)); foreach (var c in near) { OpenOnline.Other who = null; if (open && g.openOnline.others.TryGetValue(c.number, out who) && who.walks) continue; all.Add((c.car.transform.position + Vector3.up * (open ? Cars.Of(c.car.model).high + .35f : 1.45f), c.car, c.car.driver, who?.word)); } foreach (var (at, of, name, says) in all)
                { float d = (at - eye).magnitude; if (d > Far) continue; var v = g.cam.WorldToViewportPoint(at); if (v.z < 1 || v.x < -.05f || v.x > 1.05f || v.y < 0 || v.y > 1) continue;
                    // The nearest car first: a name that would lie over another one stays away.
                    var t = Get(n); if (t.of != of || t.says != says) { t.of = of; t.says = says; t.word.text = says == null ? name : "<color=#ffd21e><size=22>" + says + "</size></color>\n" + name; t.box.sizeDelta = new Vector2(t.word.preferredWidth + 22, says == null ? 24 : 54); } float big = Mathf.Lerp(1.15f, .7f, d / Far), w = t.box.sizeDelta.x * big; var here = new Rect(v.x * size.x - w * .5f, v.y * size.y, w, t.box.sizeDelta.y * big); bool free = true; foreach (var o in taken) if (o.Overlaps(here)) { free = false; break; } if (!free) continue; taken.Add(here); n++; if (!t.box.gameObject.activeSelf) t.box.gameObject.SetActive(true); t.box.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); t.box.localScale = Vector3.one * big; t.see.alpha = Mathf.Clamp01((Far - d) / 40) * Mathf.Clamp01((d - 3) / 3);
                }
            }
            for (int i = n; i < tags.Count; i++) if (tags[i].box.gameObject.activeSelf) { tags[i].box.gameObject.SetActive(false); tags[i].of = null; }
            look -= Time.unscaledDeltaTime; if (look > 0) return; look = .5f; int p = g.online.net.ping; var say = on && p > 220 ? "WEAK NETWORK  " + p + " MS" : ""; if (slow.text != say) slow.text = say;
        }
    }
}
