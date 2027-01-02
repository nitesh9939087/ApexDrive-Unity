using System;
using UnityEngine;
using UnityEngine.UI;

namespace ApexDrive
{
    /// <summary>What a small round sign shows.</summary>
    public enum Picto { None, Fuel, Garage, Car, Police, Hospital, Bank, Cafe, Clothes, Bus, Truck, Home, Taxi, Post, School, Star, Check, Lock, Walk, Road, Clock, Coin, Work }

    /// <summary>
    /// A round sign with a simple drawing: places on the maps, jobs, tasks. One piece of the canvas each, made of triangles like <see cref="Shape"/>, so a map full of them costs next to nothing.
    /// color is that of the disc, ink that of the drawing. Without a disc (bare) only the drawing is there.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Pictogram : MaskableGraphic
    {
        public Picto show; public Color ink = new Color(.05f, .055f, .065f); public bool bare;
        const float Soft = 1.1f;

        public static Pictogram Make(Transform to, Picto show, Vector2 anchor, float x, float y, float size, Color disc, Color? ink = null)
        {
            var p = Ui.Box(to, "Sign " + show, anchor, new Vector2(.5f, .5f), x, y, size, size).gameObject.AddComponent<Pictogram>(); p.show = show; p.color = disc; p.bare = disc.a <= 0; if (ink != null) p.ink = ink.Value; if (p.bare) p.color = Color.white; p.raycastTarget = false; return p;
        }
        public void Show(Picto what) { if (show == what) return; show = what; SetVerticesDirty(); }
        public void Tone(Color disc, Color line) { if (ink != line) { ink = line; SetVerticesDirty(); } if (!bare && color != disc) color = disc; }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = GetPixelAdjustedRect(); float far = Mathf.Min(r.width, r.height) * .5f; var mid = r.center;
            if (!bare) { Disc(vh, mid, far, new Color(0, 0, 0, .8f * color.a)); Disc(vh, mid, far * .86f, color); }
            var lines = Of(show); float k = far * (bare ? 1.35f : 1.05f), thick = Mathf.Max(1.5f, far * (bare ? .2f : .15f)); var tone = ink; tone.a *= color.a;
            foreach (var l in lines)
            {
                if (l.Length == 1) { Disc(vh, mid + l[0] * k, thick * .95f, tone); continue; }
                for (int i = 0; i + 1 < l.Length; i++) Stroke(vh, mid + l[i] * k, mid + l[i + 1] * k, thick, tone);
            }
        }
        static void Disc(VertexHelper vh, Vector2 at, float far, Color c)
        {
            int n = far > 14 ? 28 : far > 5 ? 20 : 10, from = vh.currentVertCount; var none = c; none.a = 0; vh.AddVert(at, c, Vector4.zero);
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); vh.AddVert(at + d * (far - Soft * .5f), c, Vector4.zero); vh.AddVert(at + d * (far + Soft * .5f), none, Vector4.zero); }
            for (int i = 0; i < n; i++) { int a = from + 1 + i * 2, b = from + 1 + (i + 1) % n * 2; vh.AddTriangle(from, b, a); vh.AddTriangle(a, b, b + 1); vh.AddTriangle(a, b + 1, a + 1); }
        }
        // A straight piece; it goes on for a third of its width at both ends, so that corners close.
        static void Stroke(VertexHelper vh, Vector2 a, Vector2 b, float thick, Color c)
        {
            var way = (b - a).normalized; var side = new Vector2(-way.y, way.x); a -= way * (thick * .34f); b += way * (thick * .34f); int q = vh.currentVertCount; var none = c; none.a = 0; float h = thick * .5f;
            foreach (var p in new[] { a, b }) { vh.AddVert(p + side * (h + Soft * .5f), none, Vector4.zero); vh.AddVert(p + side * (h - Soft * .5f), c, Vector4.zero); vh.AddVert(p - side * (h - Soft * .5f), c, Vector4.zero); vh.AddVert(p - side * (h + Soft * .5f), none, Vector4.zero); }
            for (int j = 0; j < 3; j++) { vh.AddTriangle(q + j, q + 4 + j, q + 5 + j); vh.AddTriangle(q + j, q + 5 + j, q + 1 + j); }
        }

        // --- The drawings: lines between -1 and 1; one point alone is a dot ---------------------------------------------------
        static readonly Vector2[][][] all = new Vector2[Enum.GetValues(typeof(Picto)).Length][][];
        static Vector2[][] Of(Picto p) => all[(int)p] ??= Draw(p);
        static Vector2[] L(params float[] v) { var a = new Vector2[v.Length / 2]; for (int i = 0; i < a.Length; i++) a[i] = new Vector2(v[i * 2], v[i * 2 + 1]); return a; }
        static Vector2[] Round(float x, float y, float far, int n, float from = 0, float to = 1) { var a = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { float t = (from + (to - from) * i / n) * Mathf.PI * 2; a[i] = new Vector2(x + Mathf.Sin(t) * far, y + Mathf.Cos(t) * far); } return a; }
        static Vector2[][] Draw(Picto p)
        {
            switch (p)
            {
                case Picto.Fuel: return new[] { L(-.42f, -.48f, -.42f, .48f, .12f, .48f, .12f, -.48f, -.42f, -.48f), L(-.24f, .2f, -.06f, .2f), L(.12f, .02f, .32f, .02f, .32f, -.34f, .5f, -.34f, .5f, .24f, .34f, .42f) };
                case Picto.Garage: return new[] { L(-.46f, -.46f, .1f, .1f), L(-.38f, -.5f, .12f, 0), Round(.27f, .27f, .25f, 12, .23f, 1.02f) };
                case Picto.Car: return new[] { L(-.56f, -.16f, -.52f, .1f, -.3f, .15f, -.14f, .38f, .2f, .38f, .36f, .15f, .56f, .08f, .56f, -.16f, -.56f, -.16f), L(-.29f, -.24f), L(.29f, -.24f) };
                case Picto.Taxi: return new[] { L(-.56f, -.2f, -.52f, .06f, -.3f, .11f, -.14f, .32f, .2f, .32f, .36f, .11f, .56f, .04f, .56f, -.2f, -.56f, -.2f), L(-.06f, .5f, .14f, .5f), L(-.29f, -.28f), L(.29f, -.28f) };
                case Picto.Police: return new[] { L(-.42f, .38f, 0, .54f, .42f, .38f, .38f, -.12f, 0, -.54f, -.38f, -.12f, -.42f, .38f), L(-.14f, .04f, .14f, .04f) };
                case Picto.Hospital: return new[] { L(0, -.46f, 0, .46f), L(-.46f, 0, .46f, 0), L(.08f, -.42f, .08f, .42f), L(-.08f, -.42f, -.08f, .42f), L(-.42f, .08f, .42f, .08f), L(-.42f, -.08f, .42f, -.08f) };
                case Picto.Bank: return new[] { L(-.5f, .18f, 0, .5f, .5f, .18f, -.5f, .18f), L(-.3f, .06f, -.3f, -.3f), L(0, .06f, 0, -.3f), L(.3f, .06f, .3f, -.3f), L(-.48f, -.46f, .48f, -.46f) };
                case Picto.Cafe: return new[] { L(-.44f, .24f, -.34f, -.38f, .14f, -.38f, .24f, .24f, -.44f, .24f), L(.24f, .12f, .48f, .08f, .42f, -.18f, .2f, -.18f), L(-.2f, .42f, -.14f, .56f), L(.02f, .42f, .08f, .56f) };
                case Picto.Clothes: return new[] { L(-.18f, .44f, -.56f, .2f, -.4f, -.06f, -.25f, .04f, -.25f, -.48f, .25f, -.48f, .25f, .04f, .4f, -.06f, .56f, .2f, .18f, .44f, 0, .32f, -.18f, .44f) };
                case Picto.Bus: return new[] { L(-.52f, -.26f, -.52f, .42f, .52f, .42f, .52f, -.26f, -.52f, -.26f), L(-.5f, .06f, .5f, .06f), L(0, .4f, 0, .08f), L(-.28f, -.34f), L(.28f, -.34f) };
                case Picto.Truck: return new[] { L(-.58f, -.22f, -.58f, .38f, .08f, .38f, .08f, -.22f, -.58f, -.22f), L(.08f, .16f, .34f, .16f, .56f, -.04f, .56f, -.22f, .08f, -.22f), L(-.3f, -.32f), L(.32f, -.32f) };
                case Picto.Home: return new[] { L(-.54f, .02f, 0, .5f, .54f, .02f), L(-.36f, 0, -.36f, -.44f, .36f, -.44f, .36f, 0), L(0, -.42f, 0, -.14f) };
                case Picto.Post: return new[] { L(-.46f, -.42f, -.46f, .34f, .46f, .34f, .46f, -.42f, -.46f, -.42f), L(0, .32f, 0, -.02f), L(-.44f, .1f, .44f, .1f) };
                case Picto.School: return new[] { L(-.58f, .14f, 0, .42f, .58f, .14f, 0, -.14f, -.58f, .14f), L(-.32f, 0, -.32f, -.34f, .32f, -.34f, .32f, 0), L(.56f, .12f, .56f, -.24f) };
                case Picto.Star: { var a = new Vector2[11]; for (int i = 0; i < 11; i++) { float t = i * Mathf.PI / 5, far = i % 2 == 0 ? .56f : .25f; a[i] = new Vector2(Mathf.Sin(t) * far, Mathf.Cos(t) * far); } return new[] { a, L(0, .2f, 0, -.1f), L(-.16f, .04f, .16f, .04f), L(-.1f, -.08f, .1f, -.08f) }; }
                case Picto.Check: return new[] { L(-.42f, .02f, -.12f, -.3f, .46f, .36f) };
                case Picto.Lock: return new[] { L(-.36f, -.44f, -.36f, .08f, .36f, .08f, .36f, -.44f, -.36f, -.44f), L(-.22f, .1f, -.22f, .36f, -.1f, .5f, .1f, .5f, .22f, .36f, .22f, .1f), L(0, -.18f) };
                case Picto.Walk: return new[] { L(.04f, .5f), L(.02f, .26f, 0, -.08f, -.24f, -.5f), L(0, -.08f, .18f, -.24f, .22f, -.5f), L(-.28f, -.02f, -.1f, .2f, .04f, .22f, .28f, .02f) };
                case Picto.Road: return new[] { L(-.22f, .5f, -.5f, -.5f), L(.22f, .5f, .5f, -.5f), L(0, .42f, 0, .2f), L(0, .04f, 0, -.18f), L(0, -.32f, 0, -.5f) };
                case Picto.Clock: return new[] { Round(0, 0, .5f, 16), L(0, .28f, 0, 0, .2f, -.12f) };
                case Picto.Coin: return new[] { Round(0, 0, .5f, 16), L(.16f, .18f, -.1f, .18f, -.16f, .02f, .12f, -.04f, .16f, -.2f, -.16f, -.2f), L(0, .3f, 0, -.32f) };
                case Picto.Work: return new[] { L(-.5f, -.38f, -.5f, .2f, .5f, .2f, .5f, -.38f, -.5f, -.38f), L(-.18f, .22f, -.18f, .42f, .18f, .42f, .18f, .22f), L(-.48f, -.06f, .48f, -.06f) };
                default: return Array.Empty<Vector2[]>();
            }
        }

        /// <summary>The sign of a place.</summary>
        public static Picto For(PlaceKind k) => k switch
        {
            PlaceKind.Fuel => Picto.Fuel, PlaceKind.Garage => Picto.Garage, PlaceKind.Dealer => Picto.Car, PlaceKind.Police => Picto.Police, PlaceKind.Hospital => Picto.Hospital, PlaceKind.Bank => Picto.Bank,
            PlaceKind.Cafe => Picto.Cafe, PlaceKind.Clothes => Picto.Clothes, PlaceKind.Bus => Picto.Bus, PlaceKind.Cargo => Picto.Truck, PlaceKind.Home => Picto.Home, PlaceKind.Shop => Picto.Coin, _ => Picto.Work,
        };
        public static Picto For(Job j) => j switch { Job.School => Picto.School, Job.Taxi => Picto.Taxi, Job.Courier => Picto.Post, Job.Service => Picto.Garage, Job.Bus => Picto.Bus, Job.Truck => Picto.Truck, Job.Medic => Picto.Hospital, Job.Police => Picto.Police, _ => Picto.Work };
        /// <summary>The colour of a place on the maps.</summary>
        public static Color Tone(PlaceKind k) => k switch
        {
            PlaceKind.Fuel => new Color(1, .62f, .2f), PlaceKind.Garage => new Color(.72f, .78f, .84f), PlaceKind.Dealer => new Color(.72f, .5f, 1), PlaceKind.Police => new Color(.38f, .62f, 1), PlaceKind.Hospital => new Color(1, .42f, .4f), PlaceKind.Bank => new Color(.35f, .88f, .5f),
            PlaceKind.Cafe => new Color(.95f, .74f, .5f), PlaceKind.Clothes => new Color(1, .58f, .78f), PlaceKind.Home => new Color(.35f, .78f, 1), PlaceKind.Shop => new Color(.35f, .88f, .5f), _ => new Color(1, .824f, .118f),
        };
        public static Color Tone(Job j) => j switch { Job.School => new Color(.72f, .78f, .84f), Job.Courier => new Color(.95f, .74f, .5f), Job.Service => new Color(1, .62f, .2f), Job.Bus => new Color(.35f, .88f, .5f), Job.Truck => new Color(.72f, .5f, 1), Job.Medic => new Color(1, .42f, .4f), Job.Police => new Color(.38f, .62f, 1), _ => new Color(1, .824f, .118f) };
    }
}
