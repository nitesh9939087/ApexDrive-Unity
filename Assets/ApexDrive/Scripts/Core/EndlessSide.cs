using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    // What stands beside the endless road: walls and rails, lamps, signs, boards, houses, plants, and the tunnel.
    public sealed partial class Stretch
    {
        /// <summary>A piece of a picture: from the left, from below, 0 to 1.</summary>
        struct Bit { public float a, b, c, d; public Bit(float x, float y, float w, float h, float wide, float high) { a = x / wide; b = 1 - (y + h) / high; c = (x + w) / wide; d = 1 - y / high; } }
        static Bit T(float x, float y, float w, float h) => new Bit(x + 1, y + 1, w - 2, h - 2, 2048, 2048);                     // trackside.jpg
        static Bit H(float x, float y, float w, float h) => new Bit(x + 1, y + 1, w - 2, h - 2, 2048, 3840);                     // highway.jpg, see Tools/endless/pictures.py and Tools/open/signs.py
        static readonly Bit Metal = T(746, 1860, 180, 170), Black = T(1056, 1940, 60, 50), White = T(944, 1856, 32, 30), Lamp = T(944, 1856, 32, 30), Truss = T(1134, 1970, 490, 62), Plank = T(1644, 1956, 196, 76), Plain = T(1024, 4, 500, 130), Shutter_ = T(1854, 1858, 186, 176);
        static readonly Bit SignMetal = H(520, 1288, 112, 112), Chevron = H(0, 1280, 128, 128), Speed = H(256, 1280, 128, 128), Stone = H(384, 1280, 128, 192), Post = H(832, 1280, 64, 192), Beam_ = H(1024, 1264, 512, 256), Zinc = H(1552, 1264, 250, 250), Glass = H(650, 1290, 108, 108), Kerb = H(0, 1472, 512, 64);

        static readonly Vector3 Grey = new Vector3(.62f, .64f, .66f), Pale = new Vector3(.9f, .9f, .88f), One = new Vector3(1, 1, 1);

        /// <summary>A flat piece. Corners: below left, above left, above right, below right, as one sees them.</summary>
        static void Face(Shape<LandV> to, Vector3 a, Vector3 b, Vector3 c, Vector3 d, in Bit uv, Vector3 tone, uint own = 0)
        {
            if (!to.Room(4)) return; var n = Vector3.Normalize(Vector3.Cross(b - a, c - a)); uint w = Pack.Way(n), t = Pack.Tone(tone);
            int i = to.Add(new LandV { at = a, n = w, c = t, uv = new Vector2(uv.a, uv.b), own = own }, a); to.Add(new LandV { at = b, n = w, c = t, uv = new Vector2(uv.a, uv.d), own = own }, b); to.Add(new LandV { at = c, n = w, c = t, uv = new Vector2(uv.c, uv.d), own = own }, c); to.Add(new LandV { at = d, n = w, c = t, uv = new Vector2(uv.c, uv.b), own = own }, d); to.Quad(i, i + 1, i + 2, i + 3);
        }
        /// <summary>A box: middle of its foot, its half sizes to the right and ahead, and its height.</summary>
        static void Box(Shape<LandV> to, Vector3 at, Vector3 right, Vector3 ahead, Vector3 up, in Bit uv, Vector3 tone, bool lid = true, uint own = 0)
        {
            Vector3 a = at - right - ahead, b = at + right - ahead, c = at + right + ahead, d = at - right + ahead; Face(to, a, a + up, b + up, b, uv, tone, own); Face(to, b, b + up, c + up, c, uv, tone * .9f, own); Face(to, c, c + up, d + up, d, uv, tone, own); Face(to, d, d + up, a + up, a, uv, tone * .9f, own); if (lid) Face(to, a + up, d + up, c + up, b + up, uv, tone, own);
        }
        static Vector3 Right(Vector3 ahead) => new Vector3(ahead.Z, 0, -ahead.X);

        // --- Walls and rails -------------------------------------------------------------------------------
        void Walls()
        {
            for (int h = 0; h < 2; h++) for (int j = 0; j < Long; j += 2)
            {
                int hand = h * 2 - 1; float u = j * 2, mid = Den(u); if (Math.Abs(mid + 2) < 150) continue; int i = I(first + j); var c = (Country)r.country[i]; bool sea_ = c == Country.Coast && r.shore[i] == hand; float x0 = Wall(u, hand), x1 = Wall(u + 4, hand); int row = first + j; float s0 = row * 2 % 1024;
                // Before a tunnel, in the city and along the sea a wall, elsewhere a rail; in tight bends of the hills red and white blocks.
                bool city = c == Country.City, near = Math.Abs(mid) < 178, tight = c == Country.Forest && Bend(u + 2) * -hand > 1 / 330f;
                if (city || near) Rail(side, hand, u, x0, x1, Jersey, new Bit(0, 2, 1024, 146, 2048, 2048), s0, 8, near ? One : Pale);
                else if (sea_) Strip(hand, u, x0, x1, 0, .98f, .3f, new Bit(0, 156, 1024, 90, 2048, 2048), s0, 8, One);
                else if (tight) Strip(hand, u, x0, x1, 0, .82f, .35f, new Bit(0, 255, 1024, 92, 2048, 2048), s0, 8, One);
                else { Rail(signs, hand, u, x0, x1, WBeam, Beam_, 0, 4, One); Vector3 a = Way(u); Box(signs, At(u + .3f, hand * (x0 + .20f), -.4f), Right(a) * .07f, a * .05f, new Vector3(0, 1.22f, 0), Zinc, Grey, false); }
                // A kerb where the hard shoulder ends and the grass begins, right under the rail: a car that touches the rail does not stand in it.
                if (!city && !near && !sea_ && c != Country.Desert) Rail(signs, hand, u, x0, x1, Stones, Kerb, s0, 4, One);
            }
        }
        // Cross sections: metres behind the face, height, place in the picture from below. The steel rail and the concrete barrier are those of Road Architect (MIT).
        static readonly Vector3[] WBeam = { new Vector3(.08f, .43f, .06f), new Vector3(0, .48f, .24f), new Vector3(0, .515f, .29f), new Vector3(.07f, .57f, .45f), new Vector3(.07f, .63f, .58f), new Vector3(0, .685f, .73f), new Vector3(0, .72f, .78f), new Vector3(.08f, .78f, .95f), new Vector3(.12f, .77f, .98f) };
        static readonly Vector3[] Jersey = { new Vector3(0, -.2f, 0), new Vector3(0, .07f, .08f), new Vector3(.21f, .29f, .32f), new Vector3(.235f, .95f, .96f), new Vector3(.50f, .95f, 1), new Vector3(.53f, -.1f, .1f) };
        static readonly Vector3[] Stones = { new Vector3(0, -.1f, .05f), new Vector3(.02f, .11f, .85f), new Vector3(.24f, .13f, .98f), new Vector3(.26f, -.1f, .7f) };
        /// <summary>Four metres of something with a cross section, along the road.</summary>
        void Rail(Shape<LandV> to, int hand, float u, float x0, float x1, Vector3[] cut, Bit p, float s, float long_, Vector3 tone)
        {
            int m = cut.Length; if (!to.Room(m * 2)) return; float a = s % long_ / long_, wide = p.c - p.a; p.c = p.a + Math.Min(1, a + 4 / long_) * wide; p.a += a * wide; int q = to.n; var o = Right(Way(u)) * hand; uint c = Pack.Tone(tone);
            for (int k = 0; k < m; k++)
            {
                Vector3 e = cut[Math.Min(k + 1, m - 1)] - cut[Math.Max(k - 1, 0)]; uint n = Pack.Way(Vector3.Normalize(o * -e.Y + new Vector3(0, e.X, 0))); float v = p.b + cut[k].Z * (p.d - p.b);
                for (int f = 0; f < 2; f++) { var at = At(u + f * 4, hand * ((f == 0 ? x0 : x1) + cut[k].X), cut[k].Y); to.Add(new LandV { at = at, n = n, c = c, uv = new Vector2(f == 0 ? p.a : p.c, v) }, at); }
                if (k == 0) continue; int i = q + k * 2 - 2; if (hand > 0) to.Quad(i + 1, i + 3, i + 2, i); else to.Quad(i, i + 2, i + 3, i + 1);
            }
        }
        /// <summary>A shape of Road Architect. x: where its side points to (from the lamp to the road, or to the left of who looks at a sign).</summary>
        void Part(RoadPart p, Vector3 at, Vector3 x, float size, in Bit cell, Vector3 tone, uint own, bool lamp = false)
        {
            if (!signs.Room(p.at.Length)) return; var y = new Vector3(-x.Z, 0, x.X); var up = new Vector3(0, 1, 0); int q = signs.n; uint c = Pack.Tone(tone), white = Pack.Tone(One);
            for (int i = 0; i < p.at.Length; i++)
            {
                var a = p.at[i] * size; var w = p.way[i]; var t = p.uv[i]; bool glass = lamp && t.X > .9f; var b = glass ? Glass : cell; var g = at + x * a.X + y * a.Y + up * a.Z; signs.Add(new LandV { at = g, n = Pack.Way(x * w.X + y * w.Y + up * w.Z), c = glass ? white : c, uv = glass ? new Vector2((b.a + b.c) / 2, (b.b + b.d) / 2) : new Vector2(b.a + t.X * (b.c - b.a), b.b + t.Y * (b.d - b.b)), own = glass ? Glow : own }, g);
            }
            for (int i = 0; i < p.tri.Length; i += 3) signs.Tri(q + p.tri[i], q + p.tri[i + 2], q + p.tri[i + 1]);
        }
        /// <summary>Road signs on the right, where everybody who goes this way drives: a warning before a bend, a tunnel or in the wind of the coast, else a rule of the road.</summary>
        void RoadSign(float u, int row, Country c)
        {
            int next = I(row + 75); float k = r.bend[next], den_ = Den(u); int kind = MathF.Abs(k) > 1 / 520f ? (k > 0 ? 14 : 13) : den_ < -200 && den_ > -420 ? 11 : 0; if (kind == 0) { int n = (row / 75 + seed) % 6; if (n < 0) n += 6; kind = c == Country.Forest && n < 2 ? 9 : c == Country.Coast && n == 1 ? 12 : c == Country.Desert && n == 1 ? 10 : new[] { 0, 2, oneWay ? 5 : 4, 1, 3, n % 2 == 0 ? 7 : 6 }[n]; }
            var a = Way(u); var part = kind == 0 ? RoadArchitect.SignTall : kind < 8 ? RoadArchitect.SignWide : kind == 8 ? RoadArchitect.SignSquare : RoadArchitect.SignDiamond; Part(part, At(u, Wall(u, 1) + .95f, -.3f), -Right(Vector3.Normalize(a + Right(a) * .12f)), kind == 0 ? 2.1f : kind < 8 ? 1.9f : 1.55f, H(kind % 8 * 256, 1536 + kind / 8 * 256, 256, 256), One, Print);
        }
        /// <summary>Four metres of a wall: its face to the road, its top and its back. long_: metres that the picture is wide.</summary>
        void Strip(int hand, float u, float x0, float x1, float low, float high, float thick, Bit p, float s, float long_, Vector3 tone)
        {
            float a = s % long_ / long_, wide = p.c - p.a; p.c = p.a + (a + 4 / long_) * wide; p.a += a * wide; Vector3 g0 = At(u, hand * x0, low - (low == 0 ? .3f : 0)), g1 = At(u + 4, hand * x1, low - (low == 0 ? .3f : 0)), t0 = At(u, hand * x0, high), t1 = At(u + 4, hand * x1, high), b0 = At(u, hand * (x0 + thick), high), b1 = At(u + 4, hand * (x1 + thick), high), f0 = At(u, hand * (x0 + thick), low - (low == 0 ? 1 : 0)), f1 = At(u + 4, hand * (x1 + thick), low - (low == 0 ? 1 : 0));
            var lid = p; lid.b = p.d - (p.d - p.b) * .12f; if (hand < 0) { Face(side, g0, t0, t1, g1, p, tone); Face(side, t0, b0, b1, t1, lid, tone); Face(side, f1, b1, b0, f0, p, tone * .85f); } else { Face(side, g1, t1, t0, g0, p, tone); Face(side, t1, b1, b0, t0, lid, tone); Face(side, f0, b0, b1, f1, p, tone * .85f); }
        }

        // --- Lamps, signs, boards --------------------------------------------------------------------------
        const uint Glow = 255u << 8, Print = 150u;                                                                    // Side.shader: lamps, and boards that are lit at night
        void Furniture()
        {
            for (int j = 0; j < Long; j++)
            {
                int row = first + j; float u = j * 2, mid = Den(u), far = Math.Abs(mid); if (far < 156) continue; var c = (Country)r.country[I(row)];
                // The light at night comes from here: one lamp every 60 metres, left and right in turn. Endless World.Lane has the same places.
                if (row % 60 == 15) Mast(u, -1, c); if (row % 60 == 45) Mast(u, 1, c);
                float k = Bend(u); int out_ = k > 0 ? -1 : 1;
                if (Math.Abs(k) > 1 / 430f && row % 10 == 0 && c != Country.City) Arrow(u, out_);
                else if (row % 25 == 7 && c != Country.City) for (int hand = -1; hand < 2; hand += 2) Box(signs, At(u, hand * (Wall(u, hand) + .5f), -.3f), Right(Way(u)) * .07f, Way(u) * .05f, new Vector3(0, 1.35f, 0), Post, One);
                if (row % 75 == 37 && far > 190 && !Shown(u, 1, 80)) RoadSign(u, row, c);
                if (row % 500 == 220 && far > 260) Kilometre(u, row);
                if (row % 430 == 140 && far > 330) Gantry(u, row / 430, c);
                if (far > 300 && (row % 120 == 70 || row % 120 == 100) && BoardRow(row / 120, out int hand_) == row) Board(u, c, hand_);
                if (row % 700 == 350 && far > 330 && c != Country.Coast) Bridge(u, c);
                if (far > 260) Arches(u, row, c);
                if (row == EndlessRoad.First + 24) Start(u);
            }
        }
        void Mast(float u, int hand, Country c)
        {
            // In the city a double one: the second arm hangs over the pavement.
            { Vector3 w = Right(Way(u)) * hand; Part(c == Country.City ? RoadArchitect.LampTwo : RoadArchitect.LampOne, At(u, hand * (Wall(u, hand) + .62f), -.15f), -w, 1.02f, Zinc, Grey * .72f, 0, true); }
        }
        /// <summary>A board on two posts that looks back to those who come. turn: radians that it looks to the road.</summary>
        void Panel(Shape<LandV> to, Vector3 mid, Vector3 ahead, float wide, float high, float over, in Bit front, float posts, uint own, bool flip = false)
        {
            var o = Right(ahead); Vector3 a = mid - o * (wide / 2) + new Vector3(0, over, 0), b = mid + o * (wide / 2) + new Vector3(0, over, 0), up = new Vector3(0, high, 0); var p = front; if (flip) { p.a = front.c; p.c = front.a; }
            Face(to, a, a + up, b + up, b, p, One, own); var back = ahead * .07f; bool main = to == side; Face(to, b + back, b + up + back, a + up + back, a + back, main ? Metal : SignMetal, Grey * .8f); Face(to, a + up, a + up + back, b + up + back, b + up, main ? Metal : SignMetal, Grey);
            for (int e = -1; e < 2; e += 2) if (posts > 0 && (wide > .9f || e > 0)) Box(to, mid + o * (wide > .9f ? e * wide * .36f : 0) + ahead * (.10f + posts) + new Vector3(0, -2, 0), o * posts, ahead * posts, new Vector3(0, over + high * .9f + 2, 0), main ? Metal : SignMetal, Grey * .7f, false);
        }
        void Arrow(float u, int hand) { var a = Way(u); var m = At(u, hand * (Wall(u, hand) + .75f), 0); Panel(signs, m, Vector3.Normalize(a + Right(a) * hand * .25f), .95f, .95f, .95f, Chevron, .05f, Print, hand > 0); { var o = Right(Vector3.Normalize(a + Right(a) * hand * .25f)) * -hand; var f = m - a * .09f + new Vector3(0, 1.42f, 0); var y = new Vector3(0, .3f, 0); Tube(f - o * .16f + y, f + o * .2f, Amber, .16f); Tube(f - o * .16f - y, f + o * .2f, Amber, .16f); } }
        void Kilometre(float u, int row) { var a = Way(u); Box(signs, At(u, Wall(u, 1) + .9f, -.4f), Right(a) * .34f, a * .1f, new Vector3(0, 1.5f, 0), Stone, One); }
        /// <summary>One board for every 240 metres of road, in the same place for every stretch that asks. It stands where no lamp, gate, sign bridge or road above comes between it and those who drive towards it: just before the next lamp of its side. 0: none.</summary>
        int BoardRow(int block, out int hand)
        {
            hand = ((r.seed * 7 + block * 5 + block / 3) % 8 + 8) % 8 < 5 ? 1 : -1; int mid = I(block * 120 + 85); var c = (Country)r.country[mid]; if (c == Country.Coast && hand == r.shore[mid]) hand = -hand;
            for (int k = 0; k < 2; k++, hand = -hand)
            {
                int row = block * 120 + (hand > 0 ? 100 : 70); bool After(int step, int at, int from, int to) { int d = ((row - at) % step + step) % step; return d <= to || d >= step + from; }
                if (!After(c == Country.City ? 180 : 360, 19, -4, 45) && !After(430, 140, -4, 40) && (c == Country.Coast || !After(700, 350, -12, 45))) return row; if (c == Country.Coast) break;
            }
            return 0;
        }
        /// <summary>Is there a board on this side in the next metres, that a tree or a sign here would hide?</summary>
        bool Shown(float u, int hand, float metres) { int row = first + (int)(u / 2); for (int b = row / 120; b < row / 120 + 2; b++) { int at = BoardRow(b, out int h); if (at > 0 && h == hand && at > row - 3 && (at - row) * 2 < metres) return true; } return false; }
        void Board(float u, Country c, int hand)
        {
            bool town_ = c == Country.City; float off = town_ ? 3.35f : 6.5f, z = town_ ? .69f : 1; var p = On(hand, u, Col(off)); var a = Vector3.Normalize(Way(u) + Right(Way(u)) * hand * .3f); float road_ = At(u, 0, 0).Y, over = Math.Max(2.2f, road_ + 1.6f - p.Y); int k = dice.Of(13);
            if (k < 8) Panel(signs, p, a, 8 * z, 4 * z, over, H(k % 4 * 512, 512 + k / 4 * 256, 512, 256), .16f, Print); else Panel(side, p, a, 11 * z * z, 1.55f * z * z, over + .6f, T(dice.Of(2) * 1024, 762 + dice.Of(9) * 109, 1020, 106), .13f, Print);
            // Neon round it.
            { float w = k < 8 ? 4 * z + .12f : 5.5f * z * z + .12f, y0 = over - .12f + (k < 8 ? 0 : .6f), y1 = y0 + (k < 8 ? 4 * z : 1.55f * z * z) + .24f; var o = Right(a) * w; var f = p - a * .1f; Vector3 h0 = new Vector3(0, y0, 0), h1 = new Vector3(0, y1, 0); var hue = Frames[k % 8]; Tube(f - o + h0, f - o + h1, hue, .24f); Tube(f + o + h0, f + o + h1, hue, .24f); Tube(f - o + h1, f + o + h1, hue, .24f); Tube(f - o + h0, f + o + h0, hue, .24f); }
        }
        static readonly Vector3[] Frames = { Amber, Mint, Amber, Red, Cyan, Amber, Violet, Rose };
        void Gantry(float u, int number, Country c)
        {
            Vector3 a = Way(u), o = Right(a), up = new Vector3(0, 1, 0); float l = Wall(u, -1) + .8f, rr = Wall(u, 1) + .8f; Vector3 A_ = At(u, -l, 0), B_ = At(u, rr, 0); A_.Y = B_.Y = At(u, 0, 0).Y;
            foreach (var q in new[] { A_, B_ }) Box(side, q - up * 1.5f, o * .16f, a * .16f, up * 9.1f, Metal, Grey * .75f, false);
            Beam(A_ + up * 6.4f, B_ + up * 6.4f, a, 1.1f); int n = 6 + (number * 5 + seed) % 8; if (n < 0) n += 8; Panel(signs, Vector3.Lerp(A_, B_, .73f) - a * .5f, a, 6.6f, 3.3f, 5.7f, H(n % 4 * 512, n / 4 % 2 * 256, 512, 256), 0, Print); if (!oneWay) return; n++; Panel(signs, Vector3.Lerp(A_, B_, .27f) - a * .5f, a, 6.6f, 3.3f, 5.7f, H(n % 4 * 512, n / 4 % 2 * 256, 512, 256), 0, Print);
        }
        /// <summary>A lattice from a to b, high metres high, seen from both sides.</summary>
        void Beam(Vector3 a, Vector3 b, Vector3 ahead, float high) { Vector3 up = new Vector3(0, high, 0), t = ahead * .35f; Face(side, a - t, a - t + up, b - t + up, b - t, Truss, Grey); Face(side, b + t, b + t + up, a + t + up, a + t, Truss, Grey); Face(side, a - t + up, a + t + up, b + t + up, b - t + up, Metal, Grey * .8f); Face(side, a + t, a - t, b - t, b + t, Metal, Grey * .5f); }
        void Bridge(float u, Country c)
        {
            // Another road goes over this one.
            Vector3 a = Way(u), o = Right(a), up = new Vector3(0, 1, 0); float w = 4.4f, y = At(u, 0, 0).Y + 6.3f; Vector3 P(float x, float ahead, float h) { var q = At(u, x, 0); return new Vector3(q.X, y + h, q.Z) + a * ahead; } var plain = new Bit(0, 2, 2047, 146, 2048, 2048); float reach = 62;
            Face(side, P(-reach, -w, 0), P(-reach, -w, 1.9f), P(reach, -w, 1.9f), P(reach, -w, 0), plain, Pale); Face(side, P(reach, w, 0), P(reach, w, 1.9f), P(-reach, w, 1.9f), P(-reach, w, 0), plain, Pale); Face(side, P(-reach, w, 0), P(-reach, -w, 0), P(reach, -w, 0), P(reach, w, 0), plain, Pale * .55f);
            for (int e = -1; e < 2; e += 2) { Face(side, P(-reach, e * w - .1f, 1.9f), P(-reach, e * w - .1f, 2.7f), P(reach, e * w - .1f, 2.7f), P(reach, e * w - .1f, 1.9f), new Bit(0, 372, 2047, 70, 2048, 2048), One); Face(side, P(reach, e * w + .1f, 1.9f), P(reach, e * w + .1f, 2.7f), P(-reach, e * w + .1f, 2.7f), P(-reach, e * w + .1f, 1.9f), new Bit(0, 372, 2047, 70, 2048, 2048), One); }
            foreach (float x in new[] { -46f, -30f, -13.6f, 13.6f, 30f, 46f }) Box(side, P(x, 0, -16), o * .55f, a * 2.6f, up * 16.1f, Plain, Pale * .92f, false);
        }
        void Start(float u)
        {
            Vector3 a = Way(u), up = new Vector3(0, 1, 0), o = Right(a); Vector3 A_ = At(u, -Wall(u, -1) - .9f, 0), B_ = At(u, Wall(u, 1) + .9f, 0); A_.Y = B_.Y = At(u, 0, 0).Y; foreach (var q in new[] { A_, B_ }) Box(side, q - up * 1.5f, o * .3f, a * .3f, up * 9.6f, Metal, Grey, false);
            Beam(A_ + up * 6.6f, B_ + up * 6.6f, a, 1.5f); Panel(signs, Vector3.Lerp(A_, B_, .5f) - a * .5f, a, 15, 2.35f, 6.15f, H(0, 1024, 1024, 160), 0, Print);
        }

        // --- The tunnel -------------------------------------------------------------------------------------
        static readonly Vector2[] Arch = { new Vector2(9.0f, -.35f), new Vector2(9.0f, 1), new Vector2(8.95f, 4.1f), new Vector2(8.3f, 5.3f), new Vector2(6.9f, 6.1f), new Vector2(4.4f, 6.42f), new Vector2(0, 6.5f) };
        static readonly float[] Px = { 200, 165, 2, 400, 330, 260, 210 };                                                             // rows of tunnel.jpg
        void Tunnel()
        {
            if (!dark) return; Bit concrete = new Bit(0, 2, 1024, 146, 2048, 2048);
            for (int j = 0; j < Long; j += 2)
            {
                float u = j * 2, m0 = Den(u), m1 = m0 + 4; if (Math.Abs(m0) > 150.5f || Math.Abs(m1) > 150.5f) continue; float s = (first + j) * 2 % 1024;
                for (int hand = -1; hand < 2; hand += 2) for (int k = 0; k < Arch.Length - 1; k++)
                {
                    int split = k == 2 ? 1 : 0; float p0 = split == 1 ? 402 : Px[k], p1 = Px[k + 1]; var a = Arch[k]; var b = Arch[k + 1]; Vector3 n0 = Vector3.Normalize(new Vector3(-(b.Y - a.Y), b.X - a.X < 0 ? -(a.X - b.X) : 0, 0));
                    int q0 = Den_(u, hand, a, p0, m0, s, n0), q1 = Den_(u, hand, b, p1, m0, s, n0), q2 = Den_(u + 4, hand, b, p1, m1, s + 4, n0), q3 = Den_(u + 4, hand, a, p0, m1, s + 4, n0); if (hand < 0) den.Quad(q0, q1, q2, q3); else den.Quad(q3, q2, q1, q0);
                }
                // Lamps, one every six metres: Road.shader shows them in the asphalt at the same places.
            }
            for (int k = -24; k <= 24; k++)
            {
                float u = 0, m = k * 6; float at = Den(0); u = m - at; if (Math.Abs(at) > 9000 || u < 0 || u >= Metres) continue;
                foreach (float x in new[] { -3.1f, 3.1f }) { int q = den.n; for (int e = 0; e < 4; e++) { float du = e == 1 || e == 2 ? 1.5f : -1.5f, dx = e == 2 || e == 3 ? -.14f : .14f; var p = At(u + du, x + dx, 6.36f); den.Add(new DenV { at = p, n = Pack.Way(new Vector3(0, -1, 0)), uv = new Vector2(318 / 1024f, 1 - 912 / 1024f), den = Pack.Tone(0, 0, 0, 1), raw = new Vector2(x + dx, m + du) }, p); } den.Quad(q + 3, q + 2, q + 1, q); den.Quad(q, q + 1, q + 2, q + 3); }
            }
            // The two mouths: a wall in the hill with the road through it.
            for (int e = -1; e < 2; e += 2)
            {
                float at = Den(0), u = e * 150 - at; if (Math.Abs(at) > 9000 || u < 0 || u >= Metres) continue; Vector3 a = Way(u) * e, up = new Vector3(0, 1, 0); Vector3 P(float x, float y) => At(u, x * -e, y) + a * .12f; void Wall_(float x0, float y0, float x1, float y1) { float x = x0; while (x < x1 - .01f) { float n = Math.Min(x + 4, x1); Vector3 g0 = P(x, y0), g1 = P(n, y0); var uv = concrete; uv.c = uv.a + (uv.c - uv.a) * (n - x) / 4; uv.b = Mix(uv.d, uv.b, Math.Min(1, (y1 - y0) / 4)); Vector3 t0 = P(x, y1), t1 = P(n, y1); Face(side, g0, t0, t1, g1, uv, Pale); x = n; } }
                Wall_(-17, -2, -9, 3); Wall_(-17, 3, -9, 7); Wall_(-17, 7, -9, 10.4f); Wall_(9, -2, 17, 3); Wall_(9, 3, 17, 7); Wall_(9, 7, 17, 10.4f); Wall_(-9, 6.5f, 9, 10.4f);
                // The corners between the arch and the straight edge.
                for (int h = -1; h < 2; h += 2) for (int k = 2; k < Arch.Length - 1; k++) { Vector3 p0 = P(h * Arch[k].X, Arch[k].Y), p1 = P(h * Arch[k + 1].X, Arch[k + 1].Y), t0 = P(h * Arch[k].X, 6.55f), t1 = P(h * Arch[k + 1].X, 6.55f); if (h < 0) Face(side, p0, t0, t1, p1, Plain, Pale); else Face(side, p1, t1, t0, p0, Plain, Pale); }
                // A lid of stone over the mouth, and stripes at its sides.
                Vector3 l0 = P(-17.3f, 10.2f), l1 = P(17.3f, 10.2f); Face(side, l0 + a * .5f, l0 + a * .5f + up * .7f, l1 + a * .5f + up * .7f, l1 + a * .5f, Plain, One); Face(side, l0 + a * .5f + up * .7f, l0 - a * .6f + up * .7f, l1 - a * .6f + up * .7f, l1 + a * .5f + up * .7f, Plain, One);
                foreach (float x in new[] { -9.45f, 8.95f }) Face(side, P(x, 0) + a * .06f, P(x, 2.6f) + a * .06f, P(x + .5f, 2.6f) + a * .06f, P(x + .5f, 0) + a * .06f, T(390, 1854, 60, 84), One);
                Vector3 g = P(0, 0) + a * .1f; Panel(signs, g, -a, 9.6f, 2.1f, 7.3f, H(1024, 1024, 1024, 224), 0, Print);
            }
        }
        int Den_(float u, int hand, Vector2 p, float px, float m, float s, Vector3 n)
        {
            var at = At(u, hand * p.X, p.Y); float ends = Smooth(105, 150, Math.Abs(m)), lamp = p.Y < .5f ? .5f : p.Y < 3 ? .72f : p.Y < 5 ? .9f : .62f; var a = Way(u); var w = Right(a) * (n.X * hand) + new Vector3(0, n.Y, 0);
            return den.Add(new DenV { at = at, n = Pack.Way(w), uv = new Vector2(s / 16, 1 - px / 1024), den = Pack.Tone(lamp * (.9f + .14f * MathF.Cos(m * 1.0472f)) / 4, (.03f + ends * ends * .75f) / 4, 0, 0), raw = new Vector2(hand * p.X, m) }, at);
        }

        // --- Plants: flat pictures that turn to the eye, as on the circuits --------------------------------
        const int Date0 = 6, Date1 = 7, Wash0 = 8, Wash1 = 9, Oak0 = 10, Oak1 = 11, Pine0 = 12, Pine1 = 13, Cypress = 14, Bush = 15, Oleander = 16, Agave = 18, Tuft = 19, Tall = 20, Wood = 21;
        static readonly float[,] Cells = { { 1260, 468, 512, 144, 0, -.52f, 3.74f, .52f }, { 1788, 304, 224, 224, 0, -1.02f, 2.02f, 1.02f }, { 604, 836, 256, 72, 0, -.52f, 3.74f, .52f }, { 8, 8, 64, 512, -.345f, 0, .345f, 8.6f }, { 540, 8, 48, 512, -.31f, 0, .31f, 13.6f }, { 972, 616, 144, 172, -1.05f, 11.2f, 1.05f, 13.7f }, { 1788, 8, 176, 280, -3.214f, -.05f, 3.826f, 11.15f }, { 408, 536, 180, 280, -3.99f, -.05f, 3.21f, 11.15f }, { 1044, 8, 100, 396, -1.328f, -.05f, 2.518f, 15.181f }, { 1288, 8, 96, 396, -2.305f, -.05f, 1.387f, 15.181f }, { 604, 8, 424, 380, -5.503f, -.05f, 5.369f, 9.694f },
            { 88, 8, 436, 440, -5.675f, -.05f, 5.504f, 11.232f }, { 1400, 8, 372, 444, -5.415f, -.05f, 4.918f, 12.283f }, { 604, 404, 352, 416, -4.737f, -.05f, 4.526f, 10.897f }, { 1160, 8, 112, 416, -1.485f, -.05f, 1.542f, 11.193f }, { 64, 712, 324, 168, -2.242f, -.05f, 2.136f, 2.22f }, { 1788, 544, 240, 228, -1.814f, -.05f, 1.429f, 3.031f }, { 88, 464, 300, 232, -2.132f, -.05f, 2.034f, 3.172f }, { 408, 832, 172, 88, -1.008f, -.05f, .904f, .928f }, { 1788, 788, 240, 120, -1.078f, -.05f, .842f, .91f }, { 996, 440, 248, 160, -1.506f, -.05f, 1.447f, 1.855f }, { 1132, 628, 640, 218, -20, -.05f, 20, 13.6f } };       // Tools/plants_sheet.json
        void Plant(Vector3 at, int kind, float size, bool near = false)
        {
            if (!plants.Room(4)) return; float px = Cells[kind, 0], py = Cells[kind, 1], w = Cells[kind, 2], h = Cells[kind, 3], own = dice.Next(), shade = dice.In(-1, 1); bool flip = dice.Next() < .5f && kind > 9; uint c = Pack.Tone((kind + .5f) / 32, shade * .5f + .5f, ((kind < 10 ? 4 : kind == Tall || kind == Tuft ? 3 : dice.Of(6)) + .5f) / 8, near ? 1 : 0); int n = plants.n; if (near) palms.Add(new Palm { at = at, size = size, own = own, shade = shade, kind = kind });
            for (int e = 0; e < 4; e++)
            {
                float ex = e == 1 || e == 2 ? 1 : 0, ey = e > 1 ? 1 : 0, ux = flip ? 1 - ex : ex, high = Cells[kind, 7] - Cells[kind, 5], x = (Cells[kind, 4] + (Cells[kind, 6] - Cells[kind, 4]) * ex) * size, y = (Cells[kind, 5] + high * ey) * size;
                plants.Add(new PlantV { at = at, c = c, uv = new Vector2((px + w * ux) / 2048, 1 - (py + h * (1 - ey)) / 1024), own = new Vector4(x, y, kind == Wood ? 0 : high * size * ey * ey * .007f, own) }, at + new Vector3(ex * 2 - 1, 0, ex * 2 - 1) * (Cells[kind, 6] - Cells[kind, 4]) * size * .7f + new Vector3(0, y, 0));
            }
            plants.Quad(n, n + 2, n + 1, n); plants.m -= 6; plants.Tri(n, n + 2, n + 1); plants.Tri(n, n + 3, n + 2);
        }
        /// <summary>A palm next to the road: near by it gets real leaves instead of its picture, as in WorldView.Palms. kind: 6 and 7 a date palm, 8 and 9 a fan palm.</summary>
        public struct Palm { public Vector3 at; public float size, own, shade; public int kind; }
        public readonly List<Palm> palms = new List<Palm>();
        /// <summary>Is there room for a plant or a house? Not in the sea, not on another part of the road, not where a house stands.</summary>
        bool Free(Vector3 p, float wide, int hand, float off) { if (off > 150 && Other(p, out _) < 34 + wide) return false; if (p.Y < -1.1f) return false; for (int i = 0; i < built; i++) { float dx = p.X - houses[i].X, dz = p.Z - houses[i].Y, d = houses[i].Z + wide; if (dx * dx + dz * dz < d * d) return false; } return true; }

        void Some(int many, float from, float to, float a, float b, bool seaSide, params int[] kinds)
        {
            for (int k = 0; k < many; k++)
            {
                int hand = dice.Next() < .5f ? -1 : 1; float u = dice.In(0, Metres), off = from + (to - from) * MathF.Pow(dice.Next(), 1.35f); int i = I(first + (int)(u / 2)); bool sea_ = country == Country.Coast && r.shore[i] == hand; if (sea_ != seaSide && country == Country.Coast) { if (seaSide) continue; hand = -hand; }
                float far = Math.Abs(Den(u)); if (far < 158 && off < 12) continue; var p = On(hand, u, Col(off)); int kind = kinds[dice.Of(kinds.Length)]; if (Free(p, 1.5f, hand, off) && (kind == Tall || kind == Tuft || kind == Agave || off > 15 || !Shown(u, hand, 90))) Plant(p, kind, dice.In(a, b), off < 30 && kind < 10);
            }
        }
        void Rows_(float off, int every, int hand, float a, float b, params int[] kinds) { for (int j = 0; j < Long; j++) if ((first + j) % every == 0 && Math.Abs(Den(j * 2)) > (kinds[0] < 10 ? 255 : 175) && !(every > 2 && Shown(j * 2, hand, 90))) { var p = On(hand, j * 2, Col(off)); if (Free(p, 1, hand, off)) { int kind = kinds[dice.Of(kinds.Length)]; Plant(p, kind, dice.In(a, b), off < 30 && kind < 10); } } }

        /// <summary>What grows next to the rail: high grass, then bushes. from, to: metres behind it.</summary>
        void Hem(int grass, int bushes, params int[] kinds) { Some(grass, .5f, 3.4f, .45f, .95f, false, Tall, Tuft, Tall, Tuft, Tuft); Some(bushes, 2.6f, 9, .5f, 1.05f, false, kinds); }

        void Grow()
        {
            built = 0; palms.Clear(); Places(); int i = I(first + Long / 2), shore = r.shore[i];
            switch (country)
            {
                case Country.Coast:
                    Hem(46, 16, Oleander, Bush, Oleander, Agave); Rows_(1.6f, 9, shore, .85f, 1.1f, Wash0, Wash1, Date0, Date1); Rows_(3.6f, 12, -shore, .8f, 1.1f, Date0, Date1, Wash0); Some(16, 9, 24, .7f, 1.1f, true, Agave, Tuft, Tall, Tuft);
                    Some(34, 2, 24, .7f, 1.2f, false, Oleander, Bush, Tuft, Tall, Agave, Oleander); Some(44, 14, 190, .8f, 1.25f, false, Pine0, Pine1, Cypress, Oak0, Date0, Bush); Some(5, 190, 340, .9f, 1.3f, false, Wood); break;
                case Country.Fields:
                    Hem(64, 22, Bush, Bush, Oleander, Tall); Rows_(6.5f, 8, 1, .7f, 1.05f, Oak0, Oak1, Cypress, Bush); Some(52, 1.2f, 16, .7f, 1.2f, false, Tuft, Tall, Tuft, Tall, Bush); Rows_(8, 14, dice.Next() < .5f ? -1 : 1, .85f, 1.25f, Oak0, Oak1, Oak1); Some(30, 14, 150, .8f, 1.3f, false, Oak0, Oak1, Bush, Cypress, Oak1); Some(9, 120, 360, .9f, 1.5f, false, Wood); break;
                case Country.Forest:
                    Hem(56, 26, Bush, Tall, Bush); Some(44, 1.4f, 12, .7f, 1.2f, false, Tuft, Tall, Bush, Tall); Some(112, 5, 80, .8f, 1.35f, false, Pine0, Pine1, Oak0, Pine0, Oak1, Pine1, Bush); Some(44, 60, 200, .95f, 1.5f, false, Pine0, Pine1, Oak1); Some(15, 130, 360, .9f, 1.6f, false, Wood); break;
                case Country.Desert:
                    Hem(16, 10, Agave, Tuft, Tall); Some(58, 1.2f, 40, .6f, 1.3f, false, Tuft, Agave, Tall, Tuft, Agave); Some(20, 20, 130, .7f, 1.4f, false, Bush, Agave, Tall); if (seed % 3 == 0 || first / Long % 7 == 3) Some(7, 14, 40, .7f, 1.1f, false, Date0, Date1); break;
                default:
                    for (int hand = -1; hand < 2; hand += 2) Rows_(1.1f, 2, hand, .34f, .46f, Bush, Bush, Oleander); Rows_(2.2f, 11, -1, .75f, 1, Date0, Wash0, Oak0); Rows_(2.2f, 11, 1, .75f, 1, Date1, Wash1, Oak1); Some(10, 60, 180, .8f, 1.2f, false, Oak0, Oak1, Cypress); Some(6, 200, 360, .9f, 1.4f, false, Wood); break;
            }
        }

        // --- Houses: Town.shader with its fronts, each picture 5 or so windows wide and 6 floors high -------
        readonly Vector3[] houses = new Vector3[64]; readonly float[,] plan = new float[64, 7]; int built;                       // middle x, z, how wide; and: hand, u, offset, half wide, half deep, floors, kind
        static readonly Vector3[] Walls_ = { new Vector3(1, .97f, .9f), new Vector3(.98f, .9f, .74f), new Vector3(.95f, .80f, .62f), new Vector3(.90f, .93f, .95f), new Vector3(.99f, .84f, .74f), new Vector3(.82f, .90f, .84f), new Vector3(.93f, .78f, .72f) };
        void Places()
        {
            void One_(int hand, float u, float off, float w, float d, int floors, int kind)
            {
                if (built >= 63 || u - w < 0 && first == 0 || Math.Abs(Den(u)) < 200 + w) return; var p = On(hand, u, Col(off + d)); float wide = MathF.Sqrt(w * w + d * d); if (off > 150 && Other(p, out _) < 60) return; if (p.Y < .2f) return; for (int i = 0; i < built; i++) { float dx = p.X - houses[i].X, dz = p.Z - houses[i].Y, e = (houses[i].Z + wide) * .82f; if (dx * dx + dz * dz < e * e) return; }
                houses[built] = new Vector3(p.X, p.Z, wide); plan[built, 0] = hand; plan[built, 1] = u; plan[built, 2] = off; plan[built, 3] = w; plan[built, 4] = d; plan[built, 5] = floors; plan[built, 6] = kind; built++;
            }
            int i0 = I(first + Long / 2); int shore = r.shore[i0]; bool village = (first / Long * 7 + seed % 5 + 5) % 5 < 2;
            if (country == Country.City) for (int hand = -1; hand < 2; hand += 2)
            {
                float u = dice.In(2, 9); while (u < Metres - 8) { float w = dice.In(7, 13); int f = 3 + dice.Of(6) + (dice.Next() < .3f ? dice.Of(9) : 0); if (dice.Next() < .88f && u + 2 * w < Metres + 6) One_(hand, u + w, dice.In(6.5f, 9), w, dice.In(6, 9), f, 0); u += 2 * w + dice.In(.4f, 6); }
                u = dice.In(0, 20); while (u < Metres) { float w = dice.In(9, 16); if (dice.Next() < .75f) One_(hand, u + w, dice.In(36, 60), w, dice.In(9, 15), 8 + dice.Of(16), 1); u += 2 * w + dice.In(5, 26); }
                for (int k = 0; k < 3; k++) One_(hand, dice.In(10, Metres - 10), dice.In(90, 220), dice.In(10, 18), dice.In(10, 18), 10 + dice.Of(24), 1);
            }
            else if (country == Country.Coast) for (int k = 0; k < 7; k++) { bool block = dice.Next() < .3f; One_(-shore, dice.In(8, Metres - 8), dice.In(10, 95), block ? dice.In(9, 15) : dice.In(5, 8), block ? 7 : dice.In(4.5f, 6), block ? 4 + dice.Of(5) : 2 + dice.Of(2), block ? 3 : 2); }
            else if (country == Country.Fields && village) for (int k = 0; k < 9; k++) One_(dice.Next() < .5f ? -1 : 1, dice.In(8, Metres - 8), dice.In(9, 60), dice.In(5, 8.5f), dice.In(4.2f, 6), 1 + dice.Of(2), 2);
            else if (country == Country.Forest && village) for (int k = 0; k < 3; k++) One_(dice.Next() < .5f ? -1 : 1, dice.In(8, Metres - 8), dice.In(14, 60), dice.In(4.5f, 7), 4.5f, 2, 2);
            else if (country == Country.Desert && village) for (int k = 0; k < 4; k++) One_(dice.Next() < .5f ? -1 : 1, dice.In(8, Metres - 8), dice.In(10, 46), dice.In(5, 8), dice.In(4, 6), 1 + dice.Of(2), 4);
        }
        void Houses() { for (int i = 0; i < built; i++) House((int)plan[i, 0], plan[i, 1], plan[i, 2], plan[i, 3], plan[i, 4], (int)plan[i, 5], (int)plan[i, 6], i); }

        // kind: 0 block at the street with shops, 1 tower, 2 house with a roof of tiles, 3 hotel, 4 plain house of the desert.
        void House(int hand, float u, float off, float w, float d, int floors, int kind, int number)
        {
            var a = Way(u); var o = Right(a) * hand; var mid = new Vector3(houses[number].X, 0, houses[number].Y); float low = 1e9f, top_ = -1e9f; for (int e = 0; e < 4; e++) { float y = On(hand, u + (e < 2 ? -w : w) * .9f, Col(Math.Max(.4f, off + (e % 2) * 2 * d))).Y; low = Math.Min(low, y); top_ = Math.Max(top_, y); }
            if (top_ - low > 9) return; mid.Y = kind == 0 ? low : (low + top_) / 2; float turn = kind == 2 || kind == 4 ? dice.In(-.35f, .35f) : 0; { var a2 = Vector3.Normalize(a + o * turn); o = Vector3.Normalize(o - a * turn); a = a2; }
            House(mid, a, o, hand, w, d, floors, kind, number);
        }
        int style = -1; Vector3 coat; bool plainHouse;                                                                     // for a house of a place: its row of pictures and its paint, see TownShapes.cs
        /// <summary>A house at a place. a: along its front, o: from the road to its back; hand: 1 if that is to the right of a.</summary>
        void House(Vector3 mid, Vector3 a, Vector3 o, int hand, float w, float d, int floors, int kind, int number)
        {
            int tile = kind == 0 ? new[] { 0, 1, 2, 3, 8, 7, 1 }[dice.Of(7)] : kind == 1 ? new[] { 4, 5, 6, 7, 9, 2, 4 }[dice.Of(7)] : kind == 2 ? (dice.Next() < .75f ? 0 : 8) : kind == 3 ? new[] { 2, 6, 3, 1 }[dice.Of(4)] : 13; float rooms = tile == 1 || tile == 3 ? 5 : tile == 2 || tile == 4 || tile == 5 || tile == 9 ? 4 : tile == 7 ? 8 : 6, step = kind == 2 ? 3 : 3.3f, glass = tile == 4 || tile == 5 || tile == 9 ? .32f : tile == 13 ? 0 : .10f;
            var paint = tile == 8 ? new Vector3(1, .95f, .92f) : kind == 1 && glass > .2f ? new Vector3(.85f, .92f, 1) * dice.In(.8f, 1.05f) : kind == 4 ? new Vector3(.93f, .76f, .56f) * dice.In(.85f, 1.05f) : Walls_[dice.Of(Walls_.Length)]; if (style >= 0) { tile = style; paint = coat; rooms = tile == 3 ? 5 : tile == 9 ? 4 : 8; glass = tile == 9 ? .32f : .10f; } int start = dice.Of(5); float foot = kind == 0 ? 4 : 0, up = foot + floors * step; uint num = (uint)((number * 37 + first) & 255);
            void Piece(Vector3 p0, Vector3 p1, float y0, float y1, float v0, float v1, float u0, float u1, int t, Vector3 tone, float sky0, float sky1, float mirror)
            {
                if (!town.Room(4)) return; var n = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), p1 - p0)); uint way = Pack.Way(n, mirror), own = (uint)t | num << 8 | 16u << 16; var h0 = new Vector3(0, y0, 0); var h1 = new Vector3(0, y1, 0); int q = town.Add(new LandV { at = p0 + h0, n = way, c = Pack.Tone(tone, sky0), uv = new Vector2(u0, -v0), own = own }, p0 + h0);
                town.Add(new LandV { at = p0 + h1, n = way, c = Pack.Tone(tone, sky1), uv = new Vector2(u0, -v1), own = own }, p0 + h1); town.Add(new LandV { at = p1 + h1, n = way, c = Pack.Tone(tone, sky1), uv = new Vector2(u1, -v1), own = own }, p1 + h1); town.Add(new LandV { at = p1 + h0, n = way, c = Pack.Tone(tone, sky0), uv = new Vector2(u1, -v0), own = own }, p1 + h0); town.Quad(q, q + 1, q + 2, q + 3);
            }
            void Flat(Vector3 q0, Vector3 q1, Vector3 q2, Vector3 q3, int t, Vector3 tone, float uw, float vh) { if (!town.Room(4)) return; uint way = Pack.Way(Vector3.Normalize(Vector3.Cross(q1 - q0, q2 - q0))), own = (uint)t | num << 8 | 16u << 16, c = Pack.Tone(tone); int q = town.Add(new LandV { at = q0, n = way, c = c, uv = new Vector2(0, 0), own = own }, q0); town.Add(new LandV { at = q1, n = way, c = c, uv = new Vector2(0, -vh), own = own }, q1); town.Add(new LandV { at = q2, n = way, c = c, uv = new Vector2(uw, -vh), own = own }, q2); town.Add(new LandV { at = q3, n = way, c = c, uv = new Vector2(uw, 0), own = own }, q3); town.Quad(q, q + 1, q + 2, q + 3); }
            // The corners go round so that each wall runs from left to right for those who look at it from outside.
            Vector3 X = a * w * hand, Z = o * d; var ring = new[] { mid + X - Z, mid - X - Z, mid - X + Z, mid + X + Z }; if (Vector3.Dot(Vector3.Cross(new Vector3(0, 1, 0), ring[1] - ring[0]), ring[0] - ring[3]) < 0) Array.Reverse(ring);
            for (int k = 0; k < 4; k++)
            {
                Vector3 p0 = ring[k], p1 = ring[(k + 1) % 4]; float l = (p1 - p0).Length(), n = Math.Max(1, MathF.Round(l / 3.2f)) / rooms, s0 = (start + k * 2) / rooms; Piece(p0, p1, -5, 0, 0, .4f, 0, l / 10, 13, paint * .55f, .4f, .65f, 0);
                if (kind == 0) { int shop = dice.Of(4); Piece(p0, p1, 0, foot, shop * .25f, shop * .25f + .235f, 0, Math.Max(1, MathF.Round(l / 16)), 10, One * .95f, .6f, .85f, .08f); }
                Piece(p0, p1, foot, up, 0, floors / 6f, tile == 13 ? 0 : s0, tile == 13 ? l / 10 : s0 + n, tile, paint, .72f, 1, glass);
                if (tile == 13) { int doors = Math.Max(1, (int)(l / 3.4f)); var out_ = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), p1 - p0)) * .03f; for (int f = 0; f < floors; f++) for (int e = 0; e < doors; e++) { var c = Vector3.Lerp(p0, p1, (e + .5f) / doors) + out_; var g = Vector3.Normalize(p1 - p0) * .55f; Piece(c - g, c + g, f * step + (f == 0 && e == 0 ? 0 : .9f), f * step + 2.2f, 0, .15f, 0, .1f, 13, new Vector3(.20f, .15f, .12f), .8f, .9f, .05f); } }
                if (kind != 2) Piece(p0, p1, up, up + .8f, .25f, .32f, 0, l / 10, 13, paint * .95f, 1, 1, 0);
            }
            if (kind == 1 && dice.Next() < .5f) Edges(ring, up);
            if (kind == 0 && floors > 2 && !plainHouse) { var front = mid - o * d; bool named = dice.Next() < .3f; if (dice.Next() < .55f) Blade(front + a * (w * (named ? dice.Next() < .5f ? -.86f : .86f : dice.In(-.8f, .8f))), a, -o, foot + .7f, up - foot - 1.2f); if (named) Name(front, a, -o, foot + .55f); }
            Vector3 H_(int k, float y) => ring[k] + new Vector3(0, y, 0);
            if (kind != 2) { Flat(H_(0, up + .1f), H_(3, up + .1f), H_(2, up + .1f), H_(1, up + .1f), 13, new Vector3(.62f, .60f, .57f), (ring[0] - ring[1]).Length() / 10, (ring[1] - ring[2]).Length() / 10); if (Vector3.Cross(ring[3] - ring[0], ring[2] - ring[0]).Y < 0) { town.m -= 6; int q = town.n - 4; town.Quad(q + 3, q + 2, q + 1, q); } if (kind == 1 || kind == 3) Block(mid + new Vector3(0, up, 0), a * w * .4f, o * d * .4f, 2.8f, paint * .85f, num); return; }
            // A roof of tiles: its top runs along the longer side of the house.
            float e0 = .6f, rise = (d + e0) * .6f, x = w + .5f; Vector3 A = Vector3.Normalize(X), B = Vector3.Normalize(Z); Vector3 R(float p, float q, float y) => mid + A * p + B * q + new Vector3(0, y, 0); var roof = new Vector3(1, dice.In(.82f, .95f), dice.In(.72f, .88f));
            for (int s_ = -1; s_ < 2; s_ += 2) { Vector3 q0 = R(-s_ * x, -s_ * (d + e0), up - .05f), q1 = R(-s_ * x, 0, up + rise), q2 = R(s_ * x, 0, up + rise), q3 = R(s_ * x, -s_ * (d + e0), up - .05f); if (Vector3.Cross(q1 - q0, q2 - q0).Y < 0) { var t = q0; q0 = q3; q3 = t; t = q1; q1 = q2; q2 = t; } Flat(q0, q1, q2, q3, 12, roof, 2 * x / 11, MathF.Sqrt(rise * rise + d * d) / 11); }
            for (int s_ = -1; s_ < 2; s_ += 2) { Vector3 q0 = R(s_ * w, -d, up), q1 = R(s_ * w, 0, up + d * .6f), q2 = R(s_ * w, d, up); if (Vector3.Dot(Vector3.Cross(q1 - q0, q2 - q0), A * s_) < 0) { var t = q0; q0 = q2; q2 = t; } Flat(q0, q1, Vector3.Lerp(q1, q2, .5f), q2, 13, paint, .8f, .3f); }
        }
        void Block(Vector3 at, Vector3 x, Vector3 z, float high, Vector3 tone, uint num)
        {
            uint own = 13u | num << 8 | 16u << 16; var up = new Vector3(0, high, 0); Vector3[] c = { at - x - z, at + x - z, at + x + z, at - x + z }; if (Vector3.Cross(z, x).Y < 0) Array.Reverse(c); if (!town.Room(20)) return;
            for (int k = 0; k < 5; k++) { Vector3 a, b, d, e; if (k < 4) { a = c[k]; b = c[k] + up; d = c[(k + 1) % 4] + up; e = c[(k + 1) % 4]; } else { a = c[0] + up; b = c[3] + up; d = c[2] + up; e = c[1] + up; } uint n = Pack.Way(Vector3.Normalize(Vector3.Cross(b - a, d - a))), t = Pack.Tone(tone); int q = town.Add(new LandV { at = a, n = n, c = t, uv = new Vector2(0, 0), own = own }, a); town.Add(new LandV { at = b, n = n, c = t, uv = new Vector2(0, -.3f), own = own }, b); town.Add(new LandV { at = d, n = n, c = t, uv = new Vector2(.6f, -.3f), own = own }, d); town.Add(new LandV { at = e, n = n, c = t, uv = new Vector2(.6f, 0), own = own }, e); town.Quad(q, q + 1, q + 2, q + 3); }
        }
    }
}
