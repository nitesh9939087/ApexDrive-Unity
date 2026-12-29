using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    // Neon beside and over the endless road. One shape and one material for all of it (Shaders/Neon.shader): a tube is two triangles.
    public sealed partial class Stretch
    {
        public readonly Shape<LandV> neon = new Shape<LandV>();
        static readonly Vector3 Cyan = new Vector3(.12f, .82f, 1), Rose = new Vector3(1, .16f, .62f), Amber = new Vector3(1, .60f, .14f), Mint = new Vector3(.20f, 1, .58f), Violet = new Vector3(.58f, .28f, 1), Red = new Vector3(1, .14f, .12f);
        static readonly Vector3[] Hues = { Cyan, Rose, Violet, Amber, Mint };
        const float Steady = 0, Breath = 1 / 3f, Run = 2 / 3f, Worn = 1;

        /// <summary>A tube from a to b. reach: how far its glow goes, the tube itself is a quarter of that. where: its place in the beat, 0 to 1.</summary>
        void Tube(Vector3 a, Vector3 b, Vector3 hue, float reach = .3f, float beat = Steady, float where = 0, float bright = 1, bool joined = false)
        {
            if (!neon.Room(4)) return; var d = b - a; float half = d.Length() / 2; if (half < .01f) return; uint n = Pack.Way(d / (2 * half)), c = Pack.Tone(hue, bright), own = Pack.Tone(reach / 2, joined ? .25f : 0, beat, where - MathF.Floor(where)); int q = neon.n; var far = new Vector3(reach);
            for (int e = 0; e < 4; e++) { bool end = e == 1 || e == 2; var p = end ? b : a; neon.Add(new LandV { at = p, n = n, c = c, uv = new Vector2(e > 1 ? 1 : -1, end ? half : -half), own = own }, p); } neon.lo = Vector3.Min(neon.lo, Vector3.Min(a, b) - far); neon.hi = Vector3.Max(neon.hi, Vector3.Max(a, b) + far); neon.Quad(q, q + 1, q + 2, q + 3);
        }

        // --- Arches over the road -------------------------------------------------------------------------
        /// <summary>Three gates one after the other: every 360 metres in the city, every 720 outside. They keep away from other things over the road and from the lamps.</summary>
        void Arches(float u, int row, Country c)
        {
            int every = c == Country.City ? 180 : 360, k = row % every; if (k != 19 && k != 30 && k != 41) return; int number = row / every; bool Near(int step, int at) { int d = ((row - at) % step + step) % step; return Math.Min(d, step - d) < 20; }
            if (Near(430, 140) || c != Country.Coast && Near(700, 350) || Math.Abs(row - EndlessRoad.First - 24) < 30) return; int set = (k - 19) / 11, look = ((number * 7 + seed) % 3 + 3) % 3; var one = Hues[((number + seed) % 5 + 5) % 5]; var two = Hues[(((number + seed) % 5 + 5) % 5 + 1 + number % 2) % 5];
            if (look == 0) Ring(u, one, two, set / 3f); else if (look == 1) Portal(u, one, two, set / 3f); else Peak(u, one, two, set / 3f);
        }
        void Feet(float u, float out_, out Vector3 l, out Vector3 r_, out Vector3 a) { a = Way(u); l = At(u, -Wall(u, -1) - out_, 0); r_ = At(u, Wall(u, 1) + out_, 0); l.Y = r_.Y = At(u, 0, 0).Y; }
        static readonly Vector3 Steel = new Vector3(.23f, .24f, .27f);
        void Bar(Vector3 p, Vector3 q, Vector3 a, float half)
        {
            // A beam of dark steel between two places, across the road.
            var d = Vector3.Normalize(q - p); var up = Vector3.Normalize(Vector3.Cross(a, d)) * half; var t = a * half * .8f; Vector3[] f = { p - t - up, p - t + up, p + t + up, p + t - up }, g = { q - t - up, q - t + up, q + t + up, q + t - up }; for (int k = 0; k < 4; k++) { int m = (k + 1) % 4; Face(side, f[k], f[m], g[m], g[k], Metal, Steel); }
        }
        void Ring(float u, Vector3 one, Vector3 two, float where)
        {
            Feet(u, .8f, out var l, out var r_, out var a); var mid = (l + r_) / 2; var o = (r_ - l) / 2; var up = new Vector3(0, 1, 0); const int N = 14; Vector3 P(float k, float more) { float w = MathF.PI * k / N, s = 1 + more / 9, rise = Math.Max(0, MathF.Sin(w)); return mid - o * (MathF.Cos(w) * s) + up * (MathF.Pow(rise, .72f) * (8.3f + more) - .9f * (1 - rise)); }
            for (int k = 0; k < N; k++) { Bar(P(k, 0), P(k + 1, 0), a, .17f); Tube(P(k, -.3f) - a * .05f, P(k + 1, -.3f) - a * .05f, one, .36f, Run, where + Math.Min(k, N - k) * .05f, 1, true); if (k > 0 && k < N - 1) Tube(P(k, .42f), P(k + 1, .42f), two, .26f, Steady, 0, 1, true); }
        }
        void Portal(float u, Vector3 one, Vector3 two, float where)
        {
            Feet(u, .85f, out var l, out var r_, out var a); var o = Vector3.Normalize(r_ - l); var up = new Vector3(0, 1, 0); float high = 7.9f; foreach (var q in new[] { l, r_ }) Box(side, q - up * 1.5f, o * .2f, a * .2f, up * (high + 1.7f), Metal, Steel); Bar(l + up * high, r_ + up * high, a, .24f);
            Vector3 f = -a * .3f, i0 = l + o * .3f, i1 = r_ - o * .3f; Tube(i0 + up * .5f + f, i0 + up * (high - .3f) + f, one, .34f, Run, where); Tube(i0 + up * (high - .3f) + f, i1 + up * (high - .3f) + f, one, .34f, Run, where + .16f); Tube(i1 + up * .5f + f, i1 + up * (high - .3f) + f, one, .34f, Run, where);
            // Points in the middle that show the way.
            for (int k = -2; k < 3; k++) { var m = (l + r_) / 2 + o * (k * 1.5f) + up * (high + .75f) + f; Tube(m - o * .55f, m + up * .5f, two, .24f, Breath, k * .1f); Tube(m + up * .5f, m + o * .55f, two, .24f, Breath, k * .1f); }
        }
        void Peak(float u, Vector3 one, Vector3 two, float where)
        {
            Feet(u, .8f, out var l, out var r_, out var a); var up = new Vector3(0, 1, 0); var o = r_ - l; Vector3[] p = { l - up * .8f, l + up * 5.2f - o * .015f, l + o * .24f + up * 8.1f, r_ - o * .24f + up * 8.1f, r_ + up * 5.2f + o * .015f, r_ - up * .8f }; var m = (l + r_) / 2 + up * 4;
            for (int k = 0; k < 5; k++) { Bar(p[k], p[k + 1], a, .19f); Vector3 In(Vector3 q, float s) => m + (q - m) * s - a * .12f; Tube(In(p[k], .965f), In(p[k + 1], .965f), one, .34f, Run, where + Math.Min(k, 4 - k) * .12f); if (k > 0 && k < 4) Tube(In(p[k], 1.045f), In(p[k + 1], 1.045f), two, .26f); }
        }

        // --- Words of tubes --------------------------------------------------------------------------------
        // Letters of straight lines, places in a grid of 5 (across, 0 to 4) and 7 (up, 0 to 6). A blank lifts the pen.
        static readonly Dictionary<char, int[][]> Pen = new Dictionary<char, int[][]>
        {
            ['A'] = P_("00 04 26 44 40|02 42"), ['B'] = P_("00 06 36 45 44 33 03|33 42 41 30 00"), ['C'] = P_("45 36 16 05 01 10 30 41"), ['D'] = P_("00 06 26 44 42 20 00"), ['E'] = P_("46 06 00 40|03 33"), ['F'] = P_("46 06 00|03 33"), ['G'] = P_("45 36 16 05 01 10 30 41 43 23"), ['H'] = P_("00 06|40 46|03 43"), ['I'] = P_("20 26"),
            ['K'] = P_("00 06|46 03 40"), ['L'] = P_("06 00 40"), ['M'] = P_("00 06 23 46 40"), ['N'] = P_("00 06 40 46"), ['O'] = P_("10 01 05 16 36 45 41 30 10"), ['P'] = P_("00 06 36 45 44 33 03"), ['R'] = P_("00 06 36 45 44 33 03|23 40"), ['S'] = P_("45 36 16 05 04 13 33 42 41 30 10 01"),
            ['T'] = P_("06 46|26 20"), ['U'] = P_("06 01 10 30 41 46"), ['V'] = P_("06 20 46"), ['X'] = P_("00 46|06 40"), ['Y'] = P_("06 23 46|23 20"), ['Z'] = P_("06 46 00 40"), ['2'] = P_("05 16 36 45 44 00 40"), ['4'] = P_("30 36 02 42")
        };
        static int[][] P_(string s) { var lines = s.Split('|'); var all = new int[lines.Length][]; for (int k = 0; k < lines.Length; k++) { var p = lines[k].Split(' '); all[k] = new int[p.Length]; for (int i = 0; i < p.Length; i++) all[k][i] = (p[i][0] - '0') * 10 + p[i][1] - '0'; } return all; }
        /// <summary>One letter: its lower left corner, its width and its height as directions.</summary>
        void Letter(char c, Vector3 at, Vector3 x, Vector3 y, Vector3 hue, float reach, float beat, float where) { if (!Pen.TryGetValue(c, out var all)) return; foreach (var l in all) for (int k = 1; k < l.Length; k++) Tube(at + x * (l[k - 1] / 10 / 4f) + y * (l[k - 1] % 10 / 6f), at + x * (l[k] / 10 / 4f) + y * (l[k] % 10 / 6f), hue, reach, beat, where); }

        static readonly string[] Names = { "HOTEL", "CAFE", "CHAI", "24H", "CLUB", "DINER", "MUSIC", "TYRES", "ZORA", "KINETO", "NOVA", "PIZZA" };
        int said; int Next() { said = (said + 5) % Names.Length; return said; }                                              // no two the same next to each other
        /// <summary>A sign that stands out from the front of a house, its letters one above the other, and tubes round it.</summary>
        void Blade(Vector3 at, Vector3 a, Vector3 out_, float low, float room)
        {
            string name = Names[Next()]; float one = 1.15f, high = name.Length * one + .5f; if (high > room) { name = "24H"; high = 3 * one + .5f; if (high > room) return; } var up = new Vector3(0, 1, 0); var hue = Hues[dice.Of(5)]; var rim = Hues[dice.Of(5)]; float beat = dice.Next() < .12f ? Worn : Steady, where = dice.Next();
            // It is read by those who come along the road: letters on the side that looks back at them.
            var right = Right(a); var foot = at + out_ * .95f + up * low; Box(side, foot, out_ * .78f, a * .11f, up * high, Plank, new Vector3(.10f, .10f, .13f)); var f = foot - a * .19f; Vector3 c0 = f - right * .7f + up * .08f, c1 = f + right * .7f + up * .08f, h = up * (high - .16f); Tube(c0, c0 + h, rim, .15f); Tube(c1, c1 + h, rim, .15f); Tube(c0, c1, rim, .15f); Tube(c0 + h, c1 + h, rim, .15f);
            for (int k = 0; k < name.Length; k++) Letter(name[k], f - right * .33f + up * (high - .3f - (k + 1) * one + .22f), right * .66f, up * .86f, hue, .17f, beat, where);
        }
        /// <summary>A name along the front of a house, over its shops.</summary>
        void Name(Vector3 at, Vector3 a, Vector3 out_, float y)
        {
            string name = Names[Next()]; var up = new Vector3(0, 1, 0); var hue = Hues[dice.Of(5)]; var along = Right(-out_); float w = 1.0f, wide = name.Length * (w + .36f) - .36f; var p = at + out_ * .16f + up * y - along * (wide / 2); for (int k = 0; k < name.Length; k++) Letter(name[k], p + along * (k * (w + .36f)), along * w, up * 1.35f, hue, .2f, Steady, 0);
            Tube(p - up * .4f, p + along * wide - up * .4f, Hues[dice.Of(5)], .18f);
        }
        /// <summary>Tubes along the edges of a tower.</summary>
        void Edges(Vector3[] ring, float up)
        {
            var hue = Hues[dice.Of(5)]; var h = new Vector3(0, up + .9f, 0); for (int k = 0; k < 4; k++) Tube(ring[k] + h, ring[(k + 1) % 4] + h, hue, .9f, Breath, .1f); if (dice.Next() < .5f) for (int k = 0; k < 4; k++) Tube(ring[k] + new Vector3(0, up * .35f, 0), ring[k] + h, hue, .7f, Breath, .3f);
        }
    }
}
