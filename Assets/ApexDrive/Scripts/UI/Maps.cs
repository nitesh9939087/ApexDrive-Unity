using System;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>A picture with round corners.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Photo : MaskableGraphic
    {
        public Texture picture; public float round = 12; /// <summary>The part of the picture that is shown, from its lower left corner, 0 to 1.</summary>
        public Rect part = new Rect(0, 0, 1, 1); public override Texture mainTexture => picture ? picture : s_WhiteTexture;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = GetPixelAdjustedRect(); if (r.width < 1 || r.height < 1) return; Color32 c = color; void Put(Vector2 p) => vh.AddVert(p, c, new Vector4(part.x + part.width * Mathf.Lerp(.004f, .996f, (p.x - r.xMin) / r.width), part.y + part.height * Mathf.Lerp(.004f, .996f, (p.y - r.yMin) / r.height)));
            Put(r.center); for (int k = 0; k < 4; k++) { var mid = new Vector2(k == 0 || k == 3 ? r.xMax - round : r.xMin + round, k < 2 ? r.yMax - round : r.yMin + round); for (int i = 0; i < 7; i++) { float a = (k * 90 + 15 * i) * Mathf.Deg2Rad; Put(mid + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * round); } }
            for (int i = 0; i < 28; i++) vh.AddTriangle(0, 1 + (i + 1) % 28, 1 + i);
        }
        public void Show(Rect r) { if (part == r) return; part = r; SetVerticesDirty(); }
    }

    /// <summary>The circuits seen from above, and the cards with their pictures to choose one.</summary>
    public static class Maps
    {
        /// <summary>The way of a circuit as a line that fits into w times h. mid and scale: how places in the world come onto it.</summary>
        public static Vector2[] Way(Circuit c, float w, float h, out Vector2 mid, out float scale, int n = 220)
        {
            var at = new Vector2[n]; Vector2 lo = Vector2.one * 1e9f, hi = -lo; for (int i = 0; i < n; i++) { var p = c.Point(c.Length * i / n, 0); at[i] = new Vector2(p.X, p.Z); lo = Vector2.Min(lo, at[i]); hi = Vector2.Max(hi, at[i]); }
            mid = (lo + hi) * .5f; var size = hi - lo; scale = Mathf.Min(w / size.x, h / size.y); for (int i = 0; i < n; i++) at[i] = (at[i] - mid) * scale; return at;
        }
        public static Shape Draw(Transform on, string name, Vector2[] at, float thick, Color tone) { var s = Ui.Fill(on, name).gameObject.AddComponent<Shape>(); s.kind = Shape.Kind.Path; s.closed = true; s.path = at; s.thick = thick; s.color = tone; s.raycastTarget = false; return s; }

        /// <summary>A few words on a dark strip above the cards.</summary>
        public static void Word(Transform to, string text, float x, float y, float w) { var r = Ui.Box(to, "Word " + text, new Vector2(1, 0), new Vector2(0, 0), x, y, w, 28); Ui.Panel(r, new Color(.02f, .025f, .035f, .82f), 8, 5); Ui.Label(Ui.Fill(r, "Text"), text, 18, Ui.Text, TextAnchor.MiddleCenter, Ui.Face.Bold); }

        /// <summary>A card with the picture, the name and the way of a circuit. The result says it anew: which circuit, whether it is the chosen one, whether nobody has driven there yet.</summary>
        public static Action<int, bool, bool> Card(Transform to, Vector2 anchor, float x, float y, float w, float h, Func<int, Circuit> circuit, Action click)
        {
            var r = Ui.Box(to, "Map", anchor, anchor, x, y, w, h); var photo = r.gameObject.AddComponent<Photo>(); photo.raycastTarget = true; var tap = r.gameObject.AddComponent<Tap>(); tap.click = click;
            var foot = Ui.Box(r, "Foot", Vector2.zero, Vector2.zero, 0, 0, w, 56); Ui.Panel(foot, new Color(.02f, .025f, .035f, .82f), 12); var name = Ui.Label(foot, "", 28, Ui.Text, new Vector2(0, .5f), 14, 10, w - 24, 32, TextAnchor.MiddleLeft, Ui.Face.Title, new Vector2(0, .5f)); var words = Ui.Label(foot, "", 16, Ui.Muted, new Vector2(0, .5f), 14, -13, w - 24, 22, TextAnchor.MiddleLeft, Ui.Face.Bold, new Vector2(0, .5f));
            var way = Ui.Box(r, "Way", Vector2.one, Vector2.one, -8, -8, 60, 74); Ui.Panel(way, new Color(.02f, .025f, .035f, .72f), 8); var line = Draw(way, "Line", null, 3, Ui.Text);
            var fresh = Ui.Box(r, "New", new Vector2(0, 1), new Vector2(0, 1), 8, -8, 58, 28); Ui.Panel(fresh, Ui.Red, 7, 5); Ui.Label(Ui.Fill(fresh, "Word"), "NEW", 18, Color.white, TextAnchor.MiddleCenter, Ui.Face.Title); var edge = Ui.Panel(Ui.Fill(r, "Edge", -2, -2, -2, -2), Ui.Accent, 14, 0, 5); var plain = Ui.Panel(Ui.Fill(r, "Plain", -1, -1, -1, -1), new Color(1, 1, 1, .35f), 13, 0, 2); int shown = -1;
            return (k, chosen, new_) =>
            {
                if (shown != k) { shown = k; var t = Tracks.Of(k); photo.picture = Ui.assets.tracks[k].photo; photo.SetMaterialDirty(); name.text = t.short_; words.text = t.facts; line.path = Way(circuit(k), 44, 58, out _, out _, 90); line.SetVerticesDirty(); }
                edge.gameObject.SetActive(chosen); plain.gameObject.SetActive(!chosen); photo.color = chosen ? Color.white : new Color(.72f, .74f, .78f); name.color = chosen ? Ui.Accent : Ui.Text; fresh.gameObject.SetActive(new_);
            };
        }
    }
}
