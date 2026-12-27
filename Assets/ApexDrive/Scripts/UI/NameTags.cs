using System.Collections.Generic;
using ApexDrive.Net;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>The names above the cars of other people in an online race.</summary>
    public sealed class NameTags : MonoBehaviour
    {
        sealed class Tag { public RectTransform box; public Text word; public CanvasGroup see; public F1Car of; }
        const float Far = 130; Game g; RectTransform area; readonly List<Tag> tags = new List<Tag>(); Text slow; float look;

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
            int n = 0; bool on = g.OnlineRace && g.stage != Stage.Over && !g.paused; if (on && g.cam)
            {
                var size = area.rect.size; var eye = g.cam.transform.position; foreach (var c in g.online.others.Values)
                {
                    if (!c.car || (c.marks & CarMarks.Bot) != 0 && g.online.race.grid[c.number].bot) continue; var at = c.car.transform.position + Vector3.up * 1.45f; float d = (at - eye).magnitude; if (d > Far) continue; var v = g.cam.WorldToViewportPoint(at); if (v.z < 1 || v.x < -.05f || v.x > 1.05f || v.y < 0 || v.y > 1) continue;
                    var t = Get(n++); if (t.of != c.car) { t.of = c.car; t.word.text = c.car.driver; t.box.sizeDelta = new Vector2(t.word.preferredWidth + 22, 24); } if (!t.box.gameObject.activeSelf) t.box.gameObject.SetActive(true); t.box.anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); t.box.localScale = Vector3.one * Mathf.Lerp(1.15f, .7f, d / Far); t.see.alpha = Mathf.Clamp01((Far - d) / 40) * Mathf.Clamp01((d - 3) / 3);
                }
            }
            for (int i = n; i < tags.Count; i++) if (tags[i].box.gameObject.activeSelf) { tags[i].box.gameObject.SetActive(false); tags[i].of = null; }
            look -= Time.unscaledDeltaTime; if (look > 0) return; look = .5f; int p = g.online.net.ping; var say = on && p > 220 ? "WEAK NETWORK  " + p + " MS" : ""; if (slow.text != say) slow.text = say;
        }
    }
}
