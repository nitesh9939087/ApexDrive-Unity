using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>Panels, rings and lines with smooth edges, made of triangles. No pictures needed, sharp on every screen.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Shape : MaskableGraphic
    {
        public enum Kind { Panel, Ring, Path }
        public Kind kind; public float round = 10, lean, edge, thick = 8, from, to = 1; public bool closed; public Vector2[] path; public Color low = Color.white;  // low: colour of the lower edge, times the colour
        const float Soft = 1.1f; static readonly List<Vector2> pts = new List<Vector2>(256), nor = new List<Vector2>(256); static readonly List<UIVertex> none = null;

        public void Set(float a, float b) { if (Mathf.Abs(a - from) < .0004f && Mathf.Abs(b - to) < .0004f) return; from = a; to = b; SetVerticesDirty(); }
        public void Tone(Color c) { if (color != c) color = c; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = GetPixelAdjustedRect(); pts.Clear(); nor.Clear(); if (kind == Kind.Ring) { Ring(vh, r); return; } if (kind == Kind.Path) { Path(vh); return; }
            if (r.width <= .01f || r.height <= .01f) return; float q = Mathf.Min(round, Mathf.Min(r.width, r.height) * .5f); int n = q < 1 ? 1 : 7; for (int c = 0; c < 4; c++)
            {
                var mid = new Vector2(c == 0 || c == 3 ? r.xMax - q : r.xMin + q, c < 2 ? r.yMax - q : r.yMin + q); for (int i = 0; i < n; i++) { float a = (c * 90 + (n == 1 ? 45 : 90f * i / (n - 1))) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var p = mid + (n == 1 ? new Vector2(Mathf.Sign(d.x), Mathf.Sign(d.y)) * q : d * q); p.x += lean * ((p.y - r.yMin) / r.height - .5f); pts.Add(p); nor.Add(d); }
            }
            int k = pts.Count; if (edge <= 0)
            {
                Put(vh, r.center, 1, r); for (int i = 0; i < k; i++) { Put(vh, pts[i] - nor[i] * Soft * .5f, 1, r); Put(vh, pts[i] + nor[i] * Soft * .5f, 0, r); }
                for (int i = 0; i < k; i++) { int a = 1 + i * 2, b = 1 + (i + 1) % k * 2; vh.AddTriangle(0, b, a); vh.AddTriangle(a, b, b + 1); vh.AddTriangle(a, b + 1, a + 1); }
            }
            else
            {
                for (int i = 0; i < k; i++) { var p = pts[i]; var d = nor[i]; Put(vh, p + d * Soft * .5f, 0, r); Put(vh, p - d * Soft * .5f, 1, r); Put(vh, p - d * edge, 1, r); Put(vh, p - d * (edge + Soft), 0, r); }
                for (int i = 0; i < k; i++) { int a = i * 4, b = (i + 1) % k * 4; for (int j = 0; j < 3; j++) { vh.AddTriangle(a + j, b + j, b + j + 1); vh.AddTriangle(a + j, b + j + 1, a + j + 1); } }
            }
        }

        void Put(VertexHelper vh, Vector2 p, float solid, Rect r) { var c = color * Color.Lerp(low, Color.white, r.height > 0 ? Mathf.Clamp01((p.y - r.yMin) / r.height) : 1); c.a *= solid; vh.AddVert(p, c, Vector4.zero); }

        // from and to in turns, 0 at the top, clockwise.
        void Ring(VertexHelper vh, Rect r)
        {
            float far = Mathf.Min(r.width, r.height) * .5f, near = Mathf.Max(0, far - thick), span = to - from; if (Mathf.Abs(span) < .0005f) return; int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(span) * 72)); bool full = near <= 0;
            for (int i = 0; i <= n; i++) { float a = (from + span * i / n) * Mathf.PI * 2; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); Put(vh, r.center + d * (far + Soft * .5f), 0, r); Put(vh, r.center + d * (far - Soft * .5f), 1, r); Put(vh, r.center + d * (full ? 0 : near + Soft * .5f), 1, r); Put(vh, r.center + d * (full ? 0 : Mathf.Max(0, near - Soft * .5f)), full ? 1 : 0, r); }
            for (int i = 0; i < n; i++) { int a = i * 4, b = a + 4; for (int j = 0; j < 3; j++) { vh.AddTriangle(a + j, b + j, b + j + 1); vh.AddTriangle(a + j, b + j + 1, a + j + 1); } }
        }

        void Path(VertexHelper vh)
        {
            if (path == null || path.Length < 2) return; int n = path.Length; float h = thick * .5f; var r = rectTransform.rect;
            for (int i = 0; i < n; i++)
            {
                var a = path[closed ? (i + n - 1) % n : Mathf.Max(0, i - 1)]; var b = path[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)]; var p = path[i]; var d1 = (p - a).normalized; var d2 = (b - p).normalized; if (d1 == Vector2.zero) d1 = d2; if (d2 == Vector2.zero) d2 = d1; var d = (d1 + d2).normalized; if (d == Vector2.zero) d = d1; var side = new Vector2(-d.y, d.x); float m = 1 / Mathf.Max(.55f, Vector2.Dot(side, new Vector2(-d1.y, d1.x)));
                Put(vh, p + side * ((h + Soft * .5f) * m), 0, r); Put(vh, p + side * ((h - Soft * .5f) * m), 1, r); Put(vh, p - side * ((h - Soft * .5f) * m), 1, r); Put(vh, p - side * ((h + Soft * .5f) * m), 0, r);
            }
            for (int i = 0; i < (closed ? n : n - 1); i++) { int a = i * 4, b = (i + 1) % n * 4; for (int j = 0; j < 3; j++) { vh.AddTriangle(a + j, b + j, b + j + 1); vh.AddTriangle(a + j, b + j + 1, a + j + 1); } }
        }
    }
}
