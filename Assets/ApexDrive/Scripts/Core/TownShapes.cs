using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    using Light = ApexDrive.Lamp;

    // How the places of the town and the things of its streets look: fronts of police, hospital, bank and shops, fuel stations, bus stops, parked cars, benches, boards,
    // the market, containers, masts of the traffic lights. All of it goes into the shapes of the piece of town it stands in, so it costs no draws of its own.
    // In here o always points away from who looks at the front of a thing, and a to his right.
    public sealed partial class Stretch
    {
        /// <summary>Metres from the middle of a fuel station to each of its two rows of pumps.</summary>
        public const float Island = 4.2f;

        // --- Cells of highway.jpg that Tools/open/signs.py paints --------------------------------------------------------------
        static Bit Fascia(int n) => H(n % 2 * 1024, 2048 + n / 2 * 112, 1024, 112); static Bit Advert(int n) => n < 8 ? H(n % 4 * 512, 2720 + n / 4 * 256, 512, 256) : H(n % 4 * 512, 512 + (n - 8) / 4 * 256, 512, 256);
        static Bit Square(int n) => H(n * 192, 3232, 192, 192); static Bit Label(int n) => H(n % 8 * 256, 3424 + n / 8 * 40, 256, 40);
        static readonly Bit PriceCell = H(0, 3584, 256, 256), Crates = H(256, 3584, 256, 256), Shelves = H(512, 3584, 384, 256), ShopGlass = H(896, 3584, 384, 256), Ridges = H(1280, 3584, 256, 256), StripesGreen = H(1536, 3584, 128, 256), StripesBlue = H(1664, 3584, 128, 256), StripesRed = H(1920, 3232, 128, 192), Roller = H(1920, 3584, 128, 256);
        static readonly Bit Boards_ = H(1792, 3584, 128, 128), Gloss = Dot(1792, 3712), DarkGlass = Dot(1856, 3712), Rubber = Dot(1792, 3776), Chrome = Dot(1856, 3776), Dull = Dot(640, 1280);
        static Bit Dot(int x, int y) => H(x + 16, y + 16, 32, 32);
        const int PoliceSign = 1, HospitalSign = 0, ParkSign = 2, BusSign = 3, PumpFace = 4, Atm = 5, StyleSign = 6, MenuSign = 7, WheelSign = 8, TaxiSign = 9;
        const uint Lit_ = 150u, Bright = 255u, Inside_ = 120u << 8;                     // how much a sign glows at night; rooms behind a shop window
        static readonly Vector3 Up1 = new Vector3(0, 1, 0), Navy = new Vector3(.02f, .05f, .22f), Teal = new Vector3(.02f, .30f, .26f), Night_ = new Vector3(.03f, .03f, .035f), Snow = new Vector3(.86f, .88f, .88f), Timber = new Vector3(1, .95f, .9f);

        /// <summary>A flat picture. low: the middle of its lower edge, a: half its width to the right of who looks at it.</summary>
        static void Show(Shape<LandV> to, Vector3 low, Vector3 a, Vector3 up, in Bit cell, Vector3 tone, uint own = 0) => Face(to, low - a, low - a + up, low + a + up, low + a, cell, tone, own);
        static Vector3 Ahead_(float way) => new Vector3(MathF.Sin(way), 0, MathF.Cos(way));
        /// <summary>A sign that is read from both sides, with an edge round it.</summary>
        void Both(Vector3 low, Vector3 a, Vector3 up, in Bit cell, float thick, uint own)
        {
            var o = Vector3.Normalize(Vector3.Cross(a, up)) * (thick / 2); if (Vector3.Dot(Right(o), a) < 0) o = -o; Show(signs, low - o, a, up, cell, One, own); Show(signs, low + o, -a, up, cell, One, own); Face(signs, low - a - o + up, low - a + o + up, low + a + o + up, low + a - o + up, Dull, Grey * .5f);
            Face(signs, low - a + o, low - a + o + up, low - a - o + up, low - a - o, Dull, Grey * .5f); Face(signs, low + a - o, low + a - o + up, low + a + o + up, low + a + o, Dull, Grey * .5f);
        }
        void Pole(Vector3 foot, float half, float high, Vector3 tone) => Box(signs, foot - Up1 * .3f, new Vector3(half, 0, 0), new Vector3(0, 0, half), Up1 * (high + .3f), Dull, tone, false);

        // --- One square of 256 metres -----------------------------------------------------------------------------------------------
        void Town_(int cx, int cz)
        {
            foreach (var f in map.Fittings.all) { if ((int)((f.at.X + OpenMap.Half) / 256) != cx || (int)((f.at.Z + OpenMap.Half) / 256) != cz) continue; if (!signs.Room(1500)) return; Fit_(f); }
        }

        // --- Fronts of houses ----------------------------------------------------------------------------------------------------------
        /// <summary>What a house of a place looks like above the ground floor: a row of Town.shader and its paint. False: as the dice say.</summary>
        static bool Styled(PlaceKind k, out int tile, out Vector3 paint)
        {
            tile = k == PlaceKind.Police ? 7 : k == PlaceKind.Hospital ? 9 : k == PlaceKind.Bank ? 3 : -1; paint = k == PlaceKind.Police ? new Vector3(.80f, .87f, 1) : k == PlaceKind.Bank ? new Vector3(1, .96f, .86f) : One; return tile >= 0;
        }
        static Vector3 Accent(PlaceKind k) => k == PlaceKind.Police ? new Vector3(.015f, .05f, .26f) : k == PlaceKind.Hospital ? new Vector3(.02f, .34f, .30f) : k == PlaceKind.Bank ? new Vector3(.025f, .10f, .075f) : k == PlaceKind.Clothes ? new Vector3(.55f, .035f, .16f) : k == PlaceKind.Garage ? new Vector3(.75f, .46f, .03f) : new Vector3(.52f, .025f, .025f);

        /// <summary>The ground floor of a place: glass and pillars, its board over the door, a band of its colour round the house, a sign that hangs over the pavement and its name in light on the roof.</summary>
        void Front(Place p, Vector3 mid, Vector3 a, Vector3 o, float w, float d, int floors)
        {
            var f = mid - o * d; var hue = Accent(p.kind); if (p.id == "cafe2") hue = new Vector3(.02f, .20f, .26f); float roof = 4 + floors * 3.3f + .8f; var neon_ = p.kind == PlaceKind.Police ? Cyan : p.kind == PlaceKind.Hospital ? Mint : p.kind == PlaceKind.Clothes ? Rose : Amber; bool work = p.kind == PlaceKind.Garage;
            int board = p.kind == PlaceKind.Police ? 0 : p.kind == PlaceKind.Hospital ? 1 : p.kind == PlaceKind.Bank ? 2 : p.id == "cafe" ? 4 : p.id == "cafe2" ? 5 : p.kind == PlaceKind.Clothes ? 6 : 7;
            // Panes from pillar to pillar; the workshop has gates instead.
            int parts = Math.Max(2, (int)MathF.Round(w * 2 / (work ? 5 : 5.2f))); float one = w * 2 / parts; for (int k = 0; k < parts; k++)
            {
                var c = f + a * (-w + (k + .5f) * one) - o * .07f; if (work && k != parts / 2) { Show(signs, c + Up1 * .02f, a * (one / 2 - .35f), Up1 * 3.3f, Roller, k % 2 == 0 ? One : Pale * .8f); for (int e = -1; e < 2; e += 2) Show(signs, c + a * (e * (one / 2 - .2f)) - o * .05f, a * .16f, Up1 * 1.2f, StripesRed, new Vector3(1, .85f, .3f)); }
                else Show(signs, c + Up1 * .12f, a * (one / 2), Up1 * 3.1f, ShopGlass, One, Inside_);
            }
            for (int k = 0; k <= parts; k++) Box(signs, f + a * (-w + .18f + k * (w * 2 - .36f) / parts) - o * .05f - Up1 * .6f, a * .18f, o * .12f, Up1 * 3.9f, p.kind == PlaceKind.Bank ? Dull : Gloss, p.kind == PlaceKind.Bank ? Snow : hue, false);
            if (p.kind == PlaceKind.Bank) for (int e = -1; e < 2; e += 2) { Show(signs, f + a * (e * (w - 1.5f)) - o * .12f + Up1 * .5f, a * .62f, Up1 * 1.3f, Square(Atm), One, Lit_); }
            // The band over it goes round the house; on it the board.
            for (int s = -1; s < 2; s++) { if (s == 0) { Box(signs, f - o * .02f + Up1 * 3.2f, a * (w + .14f), o * .16f, Up1 * 1.15f, Gloss, hue); continue; } var c = mid + a * (s * (w + .06f)) + Up1 * 3.2f; var r = o * -s; Show(signs, c, r * (d + .1f), Up1 * 1.15f, Gloss, hue * .85f); }
            float wide = Math.Min(w * .92f, 5.2f), high = wide * 2 * 112 / 1024 * 1.06f; Show(signs, f - o * .2f + Up1 * (3.78f - high / 2), a * wide, Up1 * high, Fascia(board), One, Bright); var b0 = f - a * wide - o * .24f; var b1 = f + a * wide - o * .24f; Tube(b0 + Up1 * (3.72f - high / 2), b1 + Up1 * (3.72f - high / 2), neon_, .2f); Tube(b0 + Up1 * (3.84f + high / 2), b1 + Up1 * (3.84f + high / 2), neon_, .2f);
            for (int s = -1; s < 2; s++) { var c = s == 0 ? f - o * .05f : mid + a * (s * (w + .05f)); Show(signs, c + Up1 * (roof - 1), s == 0 ? a * (w + .05f) : o * (-s * (d + .05f)), Up1 * 1.02f, Gloss, hue); }
            // Cloth over the windows where one eats and buys.
            if (p.kind == PlaceKind.Cafe || p.kind == PlaceKind.Clothes) { var cloth = p.id == "cafe" ? StripesRed : p.id == "cafe2" ? StripesBlue : StripesGreen; var tone = p.kind == PlaceKind.Clothes ? new Vector3(1, .55f, .75f) : One; for (int e = -1; e < 2; e += 2) Cloth(f + a * (e * (w * .5f + .55f)) + Up1 * 3.15f, a * (w * .5f - .75f), -o, 1.35f, cloth, tone); }
            if (p.kind == PlaceKind.Hospital || p.kind == PlaceKind.Police) { var c = f - o * 1.1f + Up1 * 3.05f; Box(signs, c, a * 2.3f, o * 1.2f, Up1 * .22f, Gloss, Snow); Face(signs, c - a * 2.3f + o * 1.2f, c - a * 2.3f - o * 1.2f, c + a * 2.3f - o * 1.2f, c + a * 2.3f + o * 1.2f, Dull, Pale * .7f, 90u << 8); for (int e = -1; e < 2; e += 2) Box(signs, f + a * (e * 2.1f) - o * 2.1f - Up1 * .2f, a * .07f, o * .07f, Up1 * 3.3f, Chrome, One, false); }
            // A sign over the pavement that is seen from far along the street.
            { int cell = p.kind == PlaceKind.Police ? PoliceSign : p.kind == PlaceKind.Hospital ? HospitalSign : p.kind == PlaceKind.Bank ? Atm : p.kind == PlaceKind.Cafe ? MenuSign : p.kind == PlaceKind.Clothes ? StyleSign : WheelSign; var c = f + a * (w - .5f) - o * 1.15f + Up1 * 4.75f; Both(c, o * -.85f, Up1 * 1.7f, Square(cell), .16f, Bright); Box(signs, c + o * .95f + Up1 * 1.1f, a * .05f, o * .25f, Up1 * .1f, Dull, Grey * .4f); for (int e = 0; e < 2; e++) { var q = c + Up1 * (e * 1.7f); Tube(q - o * .87f, q + o * .87f, neon_, .2f); var r = c + o * (e * 1.74f - .87f); Tube(r, r + Up1 * 1.7f, neon_, .2f); } }
            string name = p.kind == PlaceKind.Police ? "POLICE" : p.kind == PlaceKind.Hospital ? "HOSPITAL" : p.kind == PlaceKind.Bank ? "BANK" : p.kind == PlaceKind.Cafe ? "CAFE" : p.kind == PlaceKind.Clothes ? "STYLE" : "GARAGE"; Roof(name, f + o * .5f + Up1 * (roof - .05f), a, o, Math.Min(1.35f, w * 1.75f / (name.Length * 1.42f)), neon_);
            if (p.kind == PlaceKind.Police) { var c = mid + o * (d * .4f) + a * (w * .5f) + Up1 * (roof - .3f); Pole(c, .07f, 7, Grey * .6f); for (int k = 0; k < 3; k++) Box(signs, c + Up1 * (3.5f + k * 1.3f), a * (.9f - k * .2f), o * .03f, Up1 * .06f, Dull, Grey * .6f); Tube(c + Up1 * 6.9f, c + Up1 * 7.3f, Red, .8f, Breath); }
            if (p.kind == PlaceKind.Hospital) { var c = mid + Up1 * (roof - .6f); Box(signs, c, a * 3.4f, o * 2.6f, Up1 * .5f, Dull, Snow); Show(signs, c + Up1 * .52f - o * 2.2f, a * .01f, Up1 * .01f, Dull, Snow); var h = Square(HospitalSign); Face(signs, c - a * 2.2f - o * 2.2f + Up1 * .53f, c - a * 2.2f + o * 2.2f + Up1 * .53f, c + a * 2.2f + o * 2.2f + Up1 * .53f, c + a * 2.2f - o * 2.2f + Up1 * .53f, h, One, Lit_); }
        }
        /// <summary>A word of light that stands on the edge of a roof, before dark boards.</summary>
        void Roof(string name, Vector3 at, Vector3 a, Vector3 o, float one, Vector3 hue)
        {
            float wide = name.Length * one * 1.42f - one * .42f, high = one * 1.25f; Box(signs, at + Up1 * .15f + o * .12f, a * (wide / 2 + .4f), o * .08f, Up1 * (high + .5f), Dull, Night_); for (int e = -1; e < 2; e += 2) Box(signs, at + a * (e * wide * .4f) + o * .5f - Up1 * .4f, a * .05f, o * .3f, Up1 * (high * .8f), Dull, Grey * .4f, false);
            Word(name, at - a * (wide / 2) - o * .04f + Up1 * .4f, a, one, hue);
        }
        /// <summary>Striped cloth that leans out from a wall. at: the middle of its upper edge, a: half its width, f: away from the wall.</summary>
        void Cloth(Vector3 at, Vector3 a, Vector3 f, float deep, Bit stripes, Vector3 tone)
        {
            float w = a.Length(); stripes.c = stripes.a + (stripes.c - stripes.a) * Math.Min(1, MathF.Ceiling(w * 1.3f) / 4); var low = at + f * deep - Up1 * .5f; Face(signs, low - a, at - a, at + a, low + a, stripes, tone); Show(signs, low - Up1 * .28f, a, Up1 * .28f, stripes, tone * .9f); Face(signs, low + a - Up1 * .02f, at + a - Up1 * .02f, at - a - Up1 * .02f, low - a - Up1 * .02f, stripes, tone * .5f);
            var side = Vector3.Normalize(a); for (int e = -1; e < 2; e += 2) { var q0 = at + side * (e * w); var q1 = low + side * (e * w); Vector3 q2 = new Vector3(q0.X, q1.Y, q0.Z); if (e < 0) { if (signs.Room(3)) Three(q2, q0, q1, stripes, tone * .8f); } else if (signs.Room(3)) Three(q1, q0, q2, stripes, tone * .8f); }
        }
        void Three(Vector3 a, Vector3 b, Vector3 c, in Bit uv, Vector3 tone)
        {
            var n = Pack.Way(Vector3.Normalize(Vector3.Cross(b - a, c - a))); uint t = Pack.Tone(tone); int i = signs.Add(new LandV { at = a, n = n, c = t, uv = new Vector2(uv.a, uv.b) }, a); signs.Add(new LandV { at = b, n = n, c = t, uv = new Vector2((uv.a + uv.c) / 2, uv.d) }, b); signs.Add(new LandV { at = c, n = n, c = t, uv = new Vector2(uv.c, uv.b) }, c); signs.Tri(i, i + 1, i + 2);
        }
        /// <summary>Cloth over the shops of an ordinary house: the picture of its ground floor gets some depth.</summary>
        void Shops(Vector3 mid, Vector3 a, Vector3 o, float w, float d, int number)
        {
            int kind = number * 7 % 5; if (kind == 4) return; var f = mid - o * d; var cloth = kind == 0 ? StripesRed : kind == 1 ? StripesGreen : kind == 2 ? StripesBlue : StripesRed; var tone = kind == 3 ? new Vector3(1, .8f, .45f) : One; int parts = w > 11 ? 4 : w > 7.5f ? 3 : 2; float one = w * 2 / parts; for (int k = 0; k < parts; k++) if ((number + k) % 3 != 2) Cloth(f + a * (-w + (k + .5f) * one) + Up1 * 3.25f, a * (one * .5f - .45f), -o, 1.15f, cloth, tone);
        }

        // --- The hall of the car dealer ------------------------------------------------------------------------------------------------------
        void Hall(Vector3 at, Vector3 a, Vector3 o, float w, float d)
        {
            const float High = 5.2f; Box(signs, at - Up1 * .8f, a * (w + .5f), o * (d + .5f), Up1 * .86f, Dull, Pale * .8f); int parts = 7; for (int s = 0; s < 4; s++)
            {
                var n = s == 0 ? -o : s == 1 ? a : s == 2 ? o : -a; var r = Right(-n); float half = s % 2 == 0 ? w : d, off = s % 2 == 0 ? d : w; int many = s % 2 == 0 ? parts : 2; float one = half * 2 / many; for (int k = 0; k < many; k++) Show(signs, at + n * off + r * (-half + (k + .5f) * one) + Up1 * .05f, r * (one / 2), Up1 * High, ShopGlass, s == 2 ? Pale * .5f : One, Inside_);
                for (int k = 0; k <= many; k++) Box(signs, at + n * (off + .04f) + r * (-half + k * one), r * .13f, -n * .13f, Up1 * High, Gloss, Night_, false);
            }
            Box(signs, at + Up1 * High, a * (w + 1.5f), o * (d + 1.5f), Up1 * .55f, Gloss, Snow); var f = at - o * (d + 1.53f) + Up1 * High; Show(signs, f, a * (w + 1.5f), Up1 * .55f, Gloss, Night_); { var c = f + Up1 * .05f; Face(signs, c - a * (w + 1.5f) + o * 1.5f - Up1 * .06f, c - a * (w + 1.5f) - Up1 * .06f, c + a * (w + 1.5f) - Up1 * .06f, c + a * (w + 1.5f) + o * 1.5f - Up1 * .06f, Dull, Pale * .8f, 60u << 8); }
            var board = at - o * (d + .9f) + Up1 * (High + .5f); Box(signs, board + o * .2f, a * 8.1f, o * .12f, Up1 * 2, Gloss, Night_); Show(signs, board + Up1 * .1f + o * .07f, a * 7.9f, Up1 * 1.76f, Fascia(3), One, Bright); for (int e = -1; e < 2; e += 2) { Tube(f - a * (w + 1.5f) + Up1 * (e < 0 ? 0 : .55f), f + a * (w + 1.5f) + Up1 * (e < 0 ? 0 : .55f), Amber, .3f); Tube(board + a * (e * 8.1f), board + a * (e * 8.1f) + Up1 * 2, Red, .24f); }
            // Cars behind the glass are only seen from near: two dark shapes and a light ceiling would cost more than they show. A desk and plants do.
            for (int k = -2; k < 3; k++) Box(signs, at + a * (k * 6.1f) + o * (d + 1.1f) - Up1 * .2f, a * 1.3f, o * .4f, Up1 * .7f, Dull, Pale * .7f);
        }

        // --- Fuel -------------------------------------------------------------------------------------------------------------------------------
        void Fuel(Vector3 at, Vector3 a, Vector3 o, float w, float d)
        {
            // A roof with the board of the brand on all four sides, lamps below it, two islands with two pumps and a pillar at each end.
            Box(signs, at + Up1 * 5, a * w, o * d, Up1 * 1.1f, Gloss, new Vector3(.55f, .02f, .03f)); Face(signs, at - a * w + o * d + Up1 * 5, at - a * w - o * d + Up1 * 5, at + a * w - o * d + Up1 * 5, at + a * w + o * d + Up1 * 5, Dull, Snow, 50u << 8);
            for (int s = 0; s < 4; s++) { var n = s == 0 ? -o : s == 1 ? a : s == 2 ? o : -a; var r = Right(-n); float off = s % 2 == 0 ? d : w, half = s % 2 == 0 ? w : d; Show(signs, at + n * (off + .03f) + Up1 * 5.02f, r * Math.Min(half, 4.95f), Up1 * 1.06f, Fascia(10), One, Bright); Tube(at + n * (off + .05f) - r * half + Up1 * 4.96f, at + n * (off + .05f) + r * half + Up1 * 4.96f, Amber, .34f, Steady, 0, 1, true); Tube(at + n * (off + .05f) - r * half + Up1 * 6.14f, at + n * (off + .05f) + r * half + Up1 * 6.14f, Rose, .34f, Steady, 0, 1, true); }
            for (int e = -1; e < 2; e += 2) for (int h = -1; h < 2; h += 2) { var c = at + a * (e * Island) + o * (h * 3.9f) + Up1 * 4.97f; Face(signs, c - a * .8f + o * .8f, c - a * .8f - o * .8f, c + a * .8f - o * .8f, c + a * .8f + o * .8f, Gloss, One, Glow); }
            for (int e = -1; e < 2; e += 2)
            {
                var c = at + a * (e * Island); Box(signs, c - Up1 * .2f, a * .62f, o * 3.2f, Up1 * .36f, Dull, Pale * .9f); Box(signs, c - Up1 * .1f - o * 3.15f, a * .64f, o * .12f, Up1 * .3f, Gloss, new Vector3(.8f, .6f, .03f)); Box(signs, c - Up1 * .1f + o * 3.15f, a * .64f, o * .12f, Up1 * .3f, Gloss, new Vector3(.8f, .6f, .03f)); for (int h = -1; h < 2; h += 2)
                {
                    Box(signs, c + o * (h * 2.7f) - Up1 * .2f, a * .2f, o * .2f, Up1 * 5.3f, Gloss, Snow, false); var p = c + o * (h * .95f) + Up1 * .14f; Box(signs, p, a * .30f, o * .52f, Up1 * 1.75f, Gloss, new Vector3(.55f, .02f, .03f)); for (int s = -1; s < 2; s += 2) Show(signs, p + a * (s * .31f) + Up1 * .2f, o * (s * .5f), Up1 * 1.25f, Square(PumpFace), One, Lit_);
                    // The hose: from the top of the pump to its side.
                    for (int s = -1; s < 2; s += 2) { var q = p + o * (s * .53f); Box(signs, q + Up1 * .45f, a * .05f, o * .04f, Up1 * 1.05f, Rubber, One, false); }
                }
            }
        }

        // --- Things of the street ----------------------------------------------------------------------------------------------------------------
        static readonly Vector3[] Coats_ = { new Vector3(.50f, .52f, .54f), new Vector3(.84f, .85f, .85f), new Vector3(.022f, .023f, .026f), new Vector3(.46f, .02f, .018f), new Vector3(.025f, .07f, .28f), new Vector3(.13f, .14f, .15f), new Vector3(.05f, .16f, .11f), new Vector3(.55f, .44f, .28f), new Vector3(.80f, .52f, .025f) };
        static readonly Vector3[] Boxes = { new Vector3(.60f, .10f, .05f), new Vector3(.06f, .20f, .48f), new Vector3(.10f, .34f, .16f), new Vector3(.80f, .44f, .07f), new Vector3(.62f, .64f, .66f), new Vector3(.40f, .07f, .09f) };

        void Fit_(in Fitting q)
        {
            var f = Ahead_(q.way); var o = -f; var a = Right(o); var p = q.at; switch (q.what)
            {
                case Fit.Car: Parked_(Parked.All[q.look], p, f, Coats_[q.hue % Coats_.Length]); break;
                case Fit.Bench:
                    Box(signs, p + Up1 * .40f + f * .03f, a * .92f, o * .23f, Up1 * .07f, Boards_, Timber); Box(signs, p + Up1 * .56f + o * .24f, a * .92f, o * .03f, Up1 * .36f, Boards_, Timber); for (int e = -1; e < 2; e += 2) Box(signs, p + a * (e * .78f) - Up1 * .1f, a * .04f, o * .22f, Up1 * .52f, Dull, Grey * .25f, false); break;
                case Fit.Bin: Box(signs, p - Up1 * .1f, a * .24f, o * .24f, Up1 * .95f, Gloss, new Vector3(.03f, .17f, .09f), false); Box(signs, p + Up1 * .85f, a * .28f, o * .28f, Up1 * .1f, Gloss, Night_); Show(signs, p + Up1 * .6f - o * .25f, a * .15f, Up1 * .14f, Rubber, One); break;
                case Fit.Hydrant: Box(signs, p - Up1 * .1f, a * .11f, o * .11f, Up1 * .72f, Gloss, new Vector3(.62f, .035f, .02f)); Box(signs, p + Up1 * .36f, a * .22f, o * .07f, Up1 * .13f, Gloss, new Vector3(.75f, .6f, .1f)); Box(signs, p + Up1 * .62f, a * .07f, o * .07f, Up1 * .1f, Gloss, new Vector3(.75f, .6f, .1f)); break;
                case Fit.Bollard: Box(signs, p - Up1 * .1f, a * .07f, o * .07f, Up1 * .95f, Gloss, Night_); Box(signs, p + Up1 * .6f, a * .078f, o * .078f, Up1 * .12f, Gloss, Snow, false); break;
                case Fit.Planter: Box(signs, p - Up1 * .1f, a * .95f, o * .36f, Up1 * .58f, Dull, Pale * .62f, false); Leaves(p + Up1 * .45f, a * .88f, o * .30f, .55f); break;
                case Fit.Shelter: Shelter(p, a, o, q.look); break;
                case Fit.Plates: Pole(p, .035f, 3.2f, Grey * .5f); { var x = f; Both(p + Up1 * 2.95f + x * .02f, x * .72f, Up1 * .225f, Label(q.look), .05f, Lit_); var y = Right(f); Both(p + Up1 * 2.68f, y * .72f, Up1 * .225f, Label(q.hue), .05f, Lit_); } break;
                case Fit.Board: Panel(signs, p, o, 7.2f, 3.6f, 2.6f, Advert(q.look), .15f, Lit_); { var c = p - o * .06f; var hue = Hues[q.look % 5]; Tube(c - a * 3.7f + Up1 * 2.5f, c + a * 3.7f + Up1 * 2.5f, hue, .24f); Tube(c - a * 3.7f + Up1 * 6.3f, c + a * 3.7f + Up1 * 6.3f, hue, .24f); } break;
                case Fit.Stall: Stall(p, a, o, q.look); break;
                case Fit.Kiosk: Kiosk(p, a, o, q.look); break;
                case Fit.Fountain: Fountain(p); break;
                case Fit.Table: Table(p, q.look); break;
                case Fit.Container: { var tone = Boxes[q.hue % Boxes.Length]; for (int k = 0; k < q.look; k++) { var c = p + Up1 * (k * 2.62f) + a * (k * .25f); if (k > 0) tone = Boxes[(q.hue + 3) % Boxes.Length]; Steel_(c, a * 6.06f, o * 1.22f, Up1 * 2.6f, tone); } break; }
                case Fit.Pallet:
                    Box(signs, p - Up1 * .05f, a * .6f, o * .5f, Up1 * .17f, Boards_, Timber * .8f); if (q.look == 3) { for (int k = 0; k < 4; k++) Box(signs, p + Up1 * (.12f + k * .24f), a * .33f, o * .33f, Up1 * .22f, Rubber, One); break; } Box(signs, p + Up1 * .13f, a * .53f, o * .44f, Up1 * (.6f + q.look * .17f), Boards_, q.hue % 2 == 0 ? new Vector3(1.3f, 1.2f, 1) : new Vector3(.62f, .9f, 1.3f)); break;
                case Fit.Prices: for (int e = -1; e < 2; e += 2) Box(signs, p + a * (e * .85f) - Up1 * .3f, a * .09f, o * .09f, Up1 * 3.2f, Gloss, Snow, false); Both(p + Up1 * 2.6f, a * 1.25f, Up1 * 2.5f, PriceCell, .3f, Bright); { var c = p + Up1 * 5.1f; Box(signs, c, a * .5f, o * .15f, Up1 * .5f, Gloss, new Vector3(.8f, .6f, .03f)); for (int e = -1; e < 2; e += 2) Tube(p + a * (e * 1.3f) + Up1 * 2.6f, p + a * (e * 1.3f) + Up1 * 5.1f, Amber, .26f); } break;
                case Fit.Mast: Mast_(p, f, a, o, q.look); break;
                case Fit.YardSign: { for (int e = -1; e < 2; e += 2) Box(signs, p + a * (e * 3.6f) - Up1 * .3f, a * .1f, o * .1f, Up1 * 5.3f, Dull, Grey * .45f, false); Both(p + Up1 * 3.9f, a * 4.4f, Up1 * .98f, Fascia(q.look), .2f, Bright); var hue = q.look == 8 ? Cyan : Amber; Tube(p - a * 4.4f + Up1 * 3.82f - o * .12f, p + a * 4.4f + Up1 * 3.82f - o * .12f, hue, .22f); Tube(p - a * 4.4f + Up1 * 4.96f - o * .12f, p + a * 4.4f + Up1 * 4.96f - o * .12f, hue, .22f); break; }
                case Fit.Podium: { const int N = 12; for (int k = 0; k < N; k++) { float u = k * 6.2832f / N, v = (k + 1) * 6.2832f / N; Vector3 c0 = p + new Vector3(MathF.Sin(u), 0, MathF.Cos(u)) * 2.9f, c1 = p + new Vector3(MathF.Sin(v), 0, MathF.Cos(v)) * 2.9f; Face(signs, c1, c1 + Up1 * .22f, c0 + Up1 * .22f, c0, Gloss, Night_); Three(p + Up1 * .22f, c0 + Up1 * .22f, c1 + Up1 * .22f, Dull, Pale * .55f); Tube(c0 + Up1 * .12f, c1 + Up1 * .12f, Cyan, .2f, Steady, 0, 1, true); } break; }
                case Fit.Flag: { Pole(p, .045f, 6.2f, Snow); var hue = q.hue == 0 ? new Vector3(.62f, .03f, .03f) : q.hue == 1 ? new Vector3(.8f, .55f, .02f) : q.hue == 2 ? Snow : Navy; for (int e = 0; e < 2; e++) { var n = e == 0 ? a : -a; var c = p + a * .52f + o * (e == 0 ? -.01f : .01f) + Up1 * 4.0f; Show(signs, c, n * .48f, Up1 * 2.1f, Gloss, hue); } break; }
                case Fit.Cone: Box(signs, p, a * .2f, o * .2f, Up1 * .05f, Rubber, One); { var t = p + Up1 * .68f; var hue = new Vector3(.85f, .2f, .02f); for (int s = 0; s < 4; s++) { var n = s == 0 ? -o : s == 1 ? a : s == 2 ? o : -a; var r = Right(-n); Face(signs, p + n * .15f - r * .15f, t + n * .03f - r * .03f, t + n * .03f + r * .03f, p + n * .15f + r * .15f, Gloss, hue); } } break;
            }
        }
        void Steel_(Vector3 at, Vector3 x, Vector3 z, Vector3 up, Vector3 tone)
        {
            Vector3 a = at - x - z, b = at + x - z, c = at + x + z, d = at - x + z; var twice = Ridges; Face(signs, a, a + up, at - z + up, at - z, twice, tone); Face(signs, at - z, at - z + up, b + up, b, twice, tone); Face(signs, c, c + up, at + z + up, at + z, twice, tone); Face(signs, at + z, at + z + up, d + up, d, twice, tone); Face(signs, b, b + up, c + up, c, Roller, tone * .9f); Face(signs, d, d + up, a + up, a, Roller, tone * .9f); Face(signs, a + up, d + up, c + up, b + up, twice, tone * .95f);
        }
        /// <summary>A box of leaves: the ivy of the town's own picture.</summary>
        void Leaves(Vector3 at, Vector3 x, Vector3 z, float high)
        {
            if (!town.Room(20)) return; uint own = 15u | 16u << 16; var up = new Vector3(0, high, 0); Vector3[] c = { at - x - z, at + x - z, at + x + z, at - x + z }; for (int k = 0; k < 5; k++)
            {
                Vector3 p0 = k < 4 ? c[k] : c[0] + up, p1 = k < 4 ? c[k] + up : c[3] + up, p2 = k < 4 ? c[(k + 1) % 4] + up : c[2] + up, p3 = k < 4 ? c[(k + 1) % 4] : c[1] + up; float wide = Math.Min(.9f, (p3 - p0).Length() * .45f), tall = .22f; uint n = Pack.Way(Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0) + Up1 * (k < 4 ? .25f * high : 0))), t = Pack.Tone(new Vector3(.9f, .95f, .8f)); int q = town.Add(new LandV { at = p0, n = n, c = t, uv = new Vector2(.05f, -.6f), own = own }, p0);
                town.Add(new LandV { at = p1, n = n, c = t, uv = new Vector2(.05f, -.6f - tall), own = own }, p1); town.Add(new LandV { at = p2, n = n, c = t, uv = new Vector2(.05f + wide, -.6f - tall), own = own }, p2); town.Add(new LandV { at = p3, n = n, c = t, uv = new Vector2(.05f + wide, -.6f), own = own }, p3); town.Quad(q, q + 1, q + 2, q + 3);
            }
        }
        /// <summary>A car that only stands there. It lies on the ground as the ground lies.</summary>
        /// <summary>How a car stands on the ground that is there: its middle, and its right, up and ahead.</summary>
        public static void Stood(OpenMap map, Vector3 at, float way, float half, out Vector3 mid, out Vector3 x, out Vector3 y, out Vector3 z)
        {
            var f = Ahead_(way); float d = half * .62f, lift = at.Y - map.Height(at.X, at.Z, at.Y + .5f); Vector3 p0 = at - f * d, p1 = at + f * d; p0.Y = map.Height(p0.X, p0.Z, at.Y + 1) + lift; p1.Y = map.Height(p1.X, p1.Z, at.Y + 1) + lift; z = Vector3.Normalize(p1 - p0); x = Right(f); y = Vector3.Cross(z, x); mid = (p0 + p1) / 2;
        }
        /// <summary>The paint of a car that stands, linear.</summary>
        public static Vector3 ParkedPaint(int hue) => Coats_[hue % Coats_.Length];

        void Parked_(ParkedShape s, Vector3 at, Vector3 f, Vector3 paint)
        {
            if (!signs.Room(s.at.Length)) return; Stood(map, at, MathF.Atan2(f.X, f.Z), s.half, out var mid, out var x, out var y, out var z); int q = signs.n;
            for (int i = 0; i < s.at.Length; i++)
            {
                var v = s.at[i]; var w = s.way[i]; int of = s.of[i]; var g = mid + x * v.X + y * v.Y + z * v.Z; ref readonly var cell = ref (of == 4 ? ref DarkGlass : ref (of == 0 ? ref Dull : ref Gloss)); var tone = of == 0 ? s.tone[i] : of == 1 ? One * .9f : of == 2 ? new Vector3(.45f, .012f, .012f) : of == 3 ? paint : One;
                signs.Add(new LandV { at = g, n = Pack.Way(x * w.X + y * w.Y + z * w.Z), c = Pack.Tone(tone), uv = new Vector2((cell.a + cell.c) / 2, (cell.b + cell.d) / 2), own = 0 }, g);
            }
            for (int i = 0; i < s.tri.Length; i += 3) signs.Tri(q + s.tri[i], q + s.tri[i + 1], q + s.tri[i + 2]);
        }
        void Shelter(Vector3 p, Vector3 a, Vector3 o, int number)
        {
            // p is the foot of its back wall: a board at one half, glass at the other; then a roof on two posts, a bench, and the sign with the name of the stop.
            var blue = new Vector3(.03f, .12f, .40f); Show(signs, p + a * 1.05f + Up1 * .25f - o * .03f, a * 1.02f, Up1 * 2.05f, Advert((number * 3 + 1) % 8), One, Lit_); Show(signs, p + a * 1.05f + Up1 * .25f + o * .03f, a * -1.02f, Up1 * 2.05f, Advert((number * 3 + 4) % 8), One, Lit_); for (int e = -1; e < 2; e += 2) Show(signs, p - a * 1.05f + Up1 * .25f + o * (.03f * e), a * -1.02f * e, Up1 * 2.05f, DarkGlass, new Vector3(3.2f, 3.8f, 4.2f) * .24f);
            for (int e = -1; e < 2; e++) Box(signs, p + a * (e * 2.1f) - Up1 * .2f, a * .05f, o * .05f, Up1 * 2.7f, Gloss, blue, false); for (int e = -1; e < 2; e += 2) Box(signs, p + a * (e * 2.1f) - o * 1.35f - Up1 * .2f, a * .04f, o * .04f, Up1 * 2.7f, Gloss, blue, false);
            var c = p - o * .72f + Up1 * 2.48f; Box(signs, c, a * 2.35f, o * .95f, Up1 * .14f, Gloss, blue); Face(signs, c - a * 2.35f + o * .95f, c - a * 2.35f - o * .95f, c + a * 2.35f - o * .95f, c + a * 2.35f + o * .95f, Dull, Pale * .8f, 70u << 8); Tube(c - a * 2.35f - o * .97f + Up1 * .07f, c + a * 2.35f - o * .97f + Up1 * .07f, Cyan, .2f);
            Box(signs, p - o * .42f + Up1 * .42f, a * 1.7f, o * .2f, Up1 * .06f, Boards_, Timber); for (int e = -1; e < 2; e += 2) Box(signs, p - o * .42f + a * (e * 1.4f) - Up1 * .1f, a * .04f, o * .16f, Up1 * .52f, Dull, Grey * .3f, false);
            // The bus comes from the left of who waits here, so the sign stands at the right end, across the road.
            var s = p + a * 3.1f - o * 1.45f; Pole(s, .04f, 3.2f, Grey * .6f); Both(s + Up1 * 2.5f, o * .42f, Up1 * .84f, Square(BusSign), .06f, Bright); Both(s + Up1 * 2.2f, o * .62f, Up1 * .195f, Label(12 + StopPlate(number)), .05f, Bright);
        }
        static int StopPlate(int number) => number == 0 ? 0 : number == 1 ? 4 : number == 2 ? 6 : number == 3 ? 5 : number == 4 ? 11 : number == 5 ? 3 : number == 6 ? 1 : number == 7 ? 7 : number == 8 ? 8 : 9;
        void Stall(Vector3 p, Vector3 a, Vector3 o, int look)
        {
            var cloth = look == 0 ? StripesRed : look == 1 ? StripesGreen : StripesBlue; for (int e = -1; e < 2; e += 2) for (int h = -1; h < 2; h += 2) Box(signs, p + a * (e * 1.4f) + o * (h * .85f) - Up1 * .1f, a * .035f, o * .035f, Up1 * (h < 0 ? 2.25f : 2.65f), Boards_, Timber, false);
            Box(signs, p - o * .35f - Up1 * .1f, a * 1.4f, o * .42f, Up1 * .8f, Boards_, Timber); Face(signs, p - a * 1.4f - o * .78f + Up1 * .72f, p - a * 1.4f + o * .25f + Up1 * 1.06f, p + a * 1.4f + o * .25f + Up1 * 1.06f, p + a * 1.4f - o * .78f + Up1 * .72f, Crates, One); Box(signs, p + o * .27f + Up1 * .6f, a * 1.4f, o * .03f, Up1 * .46f, Boards_, Timber);
            Vector3 f0 = p - o * 1.15f + Up1 * 2.1f, b0 = p + o * .95f + Up1 * 2.62f; Face(signs, f0 - a * 1.6f, b0 - a * 1.6f, b0 + a * 1.6f, f0 + a * 1.6f, cloth, One); Face(signs, f0 + a * 1.6f, b0 + a * 1.6f, b0 - a * 1.6f, f0 - a * 1.6f, cloth, One * .5f); Show(signs, f0 - Up1 * .22f, a * 1.6f, Up1 * .22f, cloth, One * .92f); Show(signs, b0 - Up1 * .2f, a * -1.6f, Up1 * .22f, cloth, One * .92f); Tube(f0 - a * 1.5f - Up1 * .3f, f0 + a * 1.5f - Up1 * .3f, look == 1 ? Mint : Amber, .18f);
        }
        void Kiosk(Vector3 p, Vector3 a, Vector3 o, int look)
        {
            var hue = look == 0 ? new Vector3(.70f, .25f, .02f) : new Vector3(.04f, .28f, .33f); Box(signs, p - Up1 * .3f, a * 1.7f, o * 1.3f, Up1 * 2.95f, Gloss, hue, false); Show(signs, p - o * 1.33f + Up1 * 1.0f, a * 1.45f, Up1 * 1.35f, Shelves, One, Inside_); Box(signs, p - o * 1.45f + Up1 * .92f, a * 1.55f, o * .2f, Up1 * .07f, Boards_, Timber); Show(signs, p + a * 1.72f + Up1 * .9f, o * .9f, Up1 * 1.5f, Square(MenuSign), One, Lit_); Show(signs, p - a * 1.72f + Up1 * .9f, o * -.9f, Up1 * 1.5f, Square(MenuSign), One, Lit_);
            Box(signs, p + Up1 * 2.62f, a * 2.05f, o * 1.7f, Up1 * .14f, Gloss, Snow); Cloth(p - o * 1.32f + Up1 * 2.6f, a * 1.6f, -o, 1.1f, look == 0 ? StripesRed : StripesBlue, One); Box(signs, p - o * 1.2f + Up1 * 2.76f, a * 2.35f, o * .08f, Up1 * .56f, Gloss, hue); Show(signs, p - o * 1.29f + Up1 * 2.78f, a * 2.33f, Up1 * .52f, Fascia(11), One, Bright); Tube(p - a * 2.3f - o * 1.3f + Up1 * 3.36f, p + a * 2.3f - o * 1.3f + Up1 * 3.36f, Amber, .22f);
        }
        void Table(Vector3 p, int look)
        {
            // Two chairs, a round table, a parasol of eight pieces.
            Vector3 x = new Vector3(1, 0, 0), z = new Vector3(0, 0, 1); var hue = look % 3 == 0 ? new Vector3(.70f, .05f, .04f) : look % 3 == 1 ? new Vector3(.03f, .30f, .36f) : new Vector3(.85f, .55f, .05f); Box(signs, p + Up1 * .70f, x * .36f, z * .36f, Up1 * .05f, Gloss, Snow); Pole(p, .03f, 2.3f, Snow);
            for (int e = -1; e < 2; e += 2) { var c = p + x * (e * .88f); Box(signs, c + Up1 * .40f, x * .2f, z * .22f, Up1 * .05f, Gloss, hue); Box(signs, c + x * (e * .2f) + Up1 * .45f, x * .02f, z * .22f, Up1 * .42f, Gloss, hue); Box(signs, c, x * .17f, z * .19f, Up1 * .4f, Dull, Grey * .25f, false); }
            const int N = 8; var top = p + Up1 * 2.5f; for (int k = 0; k < N; k++) { float u = k * 6.2832f / N, v = (k + 1) * 6.2832f / N; Vector3 c0 = p + new Vector3(MathF.Sin(u) * 1.45f, 2.05f, MathF.Cos(u) * 1.45f), c1 = p + new Vector3(MathF.Sin(v) * 1.45f, 2.05f, MathF.Cos(v) * 1.45f); Three(top, c0, c1, Dull, k % 2 == 0 ? hue : Snow); Three(c1, c0, top - Up1 * .03f, Dull, (k % 2 == 0 ? hue : Snow) * .5f); }
        }
        void Fountain(Vector3 p)
        {
            const int N = 12; var stone = Pale * .78f; Vector3 C(int k, float r, float y) { float u = k * 6.2832f / N; return p + new Vector3(MathF.Sin(u) * r, y, MathF.Cos(u) * r); }
            // From outside in: the rim, the water, a bowl on a pillar with a smaller one on it, and light under the water.
            void Ring_(float r0, float y0, float r1, float y1, in Bit cell, Vector3 tone, uint own = 0) { for (int k = 0; k < N; k++) Face(signs, C(k + 1, r0, y0), C(k + 1, r1, y1), C(k, r1, y1), C(k, r0, y0), cell, tone, own); }
            Ring_(3.5f, -.3f, 3.5f, .55f, Dull, stone * .9f); Ring_(3.5f, .55f, 3.05f, .55f, Dull, stone); Ring_(3.05f, .55f, 3.05f, .2f, Dull, stone * .7f); var water = new Vector3(.5f, 2.6f, 3.4f) * .28f; Ring_(3.05f, .38f, .1f, .38f, DarkGlass, water, 60u << 8); Ring_(.35f, .2f, .28f, 1.25f, Dull, stone); Ring_(.28f, 1.15f, 1.35f, 1.5f, Dull, stone * .8f); Ring_(1.35f, 1.5f, .1f, 1.46f, DarkGlass, water, 40u << 8); Ring_(.2f, 1.4f, .14f, 2.1f, Dull, stone); Ring_(.14f, 2.05f, .62f, 2.28f, Dull, stone * .8f); Ring_(.62f, 2.28f, .05f, 2.26f, DarkGlass, water, 40u << 8);
            // Water that falls: thin light ribbons, seen by day and by night.
            for (int k = 0; k < N; k++) { Tube(C(k, 1.38f, 1.48f), C(k, 1.75f, .4f), new Vector3(.55f, .85f, 1), .13f, Run, k * .37f, .55f); if (k % 2 == 0) Tube(C(k, .64f, 2.26f), C(k, .85f, 1.5f), new Vector3(.55f, .85f, 1), .11f, Run, k * .23f, .55f); Tube(C(k, 3.02f, .42f), C(k + 1, 3.02f, .42f), Cyan, .26f, Steady, 0, 1, true); } Tube(p + Up1 * 2.2f, p + Up1 * 3.3f, new Vector3(.6f, .9f, 1), .2f, Run, .2f, .6f);
        }
        /// <summary>A mast with the lights of one arm. f: to those who wait here. The lamps themselves are in World/SignalView.cs, because they change.</summary>
        void Mast_(Vector3 p, Vector3 f, Vector3 a, Vector3 o, int plate)
        {
            var dark = Grey * .28f; Pole(p, .085f, 5.75f, dark); Box(signs, p - Up1 * .1f, a * .16f, o * .16f, Up1 * .55f, Dull, dark); Box(signs, p - a * 1.65f + Up1 * 5.52f, a * 1.7f, o * .06f, Up1 * .12f, Dull, dark); var arm = new Signals.Arm { into = o, post = p }; Signals.Places(arm, out var high, out var low, out float one, out float two);
            // The box, the dark board round it, and a small roof over each lamp.
            void Head(Vector3 at, float size)
            {
                var c = at + o * (size * .42f) - Up1 * (size * 1.72f); Box(signs, c, a * (size * .62f), o * (size * .4f), Up1 * (size * 3.44f), Gloss, Night_); var b = at + o * (size * .6f) - Up1 * (size * 2); Show(signs, b, a * (size * .95f), Up1 * (size * 4), Gloss, Night_ * .8f); Show(signs, b + o * .01f, a * (size * -.95f), Up1 * (size * 4), Gloss, Night_ * .8f);
                for (int k = 0; k < 3; k++) { var h = at + Up1 * ((1 - k) * size * 1.08f + size * .5f); Face(signs, h - a * (size * .46f), h - a * (size * .46f) - o * (size * .6f) - Up1 * (size * .1f), h + a * (size * .46f) - o * (size * .6f) - Up1 * (size * .1f), h + a * (size * .46f), Dull, Night_); Face(signs, h + a * (size * .46f), h + a * (size * .46f) - o * (size * .6f) - Up1 * (size * .1f), h - a * (size * .46f) - o * (size * .6f) - Up1 * (size * .1f), h - a * (size * .46f), Dull, Night_); }
            }
            Head(high, one); Head(low, two); Box(signs, low + o * .1f - Up1 * .05f, a * .05f, o * .1f, Up1 * .1f, Dull, dark); if (plate >= 0) { var c = p - a * 1.35f + Up1 * 5.02f; Both(c, a * .95f, Up1 * .3f, Label(plate), .05f, Bright); }
        }

        // --- The burning lamps of the traffic lights, for World/SignalView.cs -----------------------------------------------------------
        /// <summary>So many corners one head has among the discs, and among the soft lights.</summary>
        public const int LampCorners = 3 * 8, HaloCorners = 4; static readonly Vector3[] lampHues = { new Vector3(1, .018f, .012f), new Vector3(1, .36f, .01f), new Vector3(.02f, .92f, .34f) };
        static bool Burns(Light l, int k) => k == 0 ? l >= Light.Red : k == 1 ? l == Light.Yellow || l == Light.Ready : l == Light.Green;
        public static void LampShapes(List<Signals.Head> heads, Shape<LandV> discs, Shape<LandV> halos)
        {
            discs.Clear(); halos.Clear(); var uv = new Vector2((Dull.a + Dull.c) / 2, (Dull.b + Dull.d) / 2); foreach (var h in heads)
            {
                // a: to the right of who looks at it. Eight corners in the order of a clock.
                var a = new Vector3(-h.face.Z, 0, h.face.X); for (int k = 0; k < 3; k++) { var m = h.at + Up1 * ((1 - k) * h.size * 1.08f) + h.face * .025f; int q = discs.n; for (int i = 0; i < 8; i++) { float w = (i + .5f) * MathF.PI / 4; var g = m + (a * MathF.Sin(w) + Up1 * MathF.Cos(w)) * (h.size * .45f); discs.Add(new LandV { at = g, n = Pack.Way(h.face), uv = uv }, g); } for (int i = 2; i < 8; i++) discs.Tri(q, q + i - 1, q + i); }
                int b = halos.n; for (int e = 0; e < 4; e++) { var g = h.at + h.face * .12f; halos.Add(new LandV { at = g, n = Pack.Way(Up1), uv = new Vector2(e > 1 ? 1 : -1, e == 1 || e == 2 ? .01f : -.01f), own = Pack.Tone(h.size * .8f, 0, 0, 0) }, g); } halos.Quad(b, b + 1, b + 2, b + 3);
            }
        }
        /// <summary>The colours of head i for what it shows.</summary>
        public static void LampTones(List<Signals.Head> heads, LandV[] discs, LandV[] halos, int i, Light l)
        {
            var h = heads[i]; int burns = l == Light.Green ? 2 : l == Light.Yellow ? 1 : 0; for (int k = 0; k < 3; k++) { bool on = Burns(l, k); uint c = Pack.Tone(lampHues[k] * (on ? 1 : .07f)), own = on ? 255u << 16 : 0; for (int j = 0; j < 8; j++) { ref var v = ref discs[i * LampCorners + k * 8 + j]; v.c = c; v.own = own; } }
            var hue = lampHues[burns]; var c2 = Pack.Tone(MathF.Sqrt(hue.X), MathF.Sqrt(hue.Y), MathF.Sqrt(hue.Z), .22f); var at = h.at + Up1 * ((1 - burns) * h.size * 1.08f) + h.face * .12f; for (int e = 0; e < 4; e++) { ref var v = ref halos[i * HaloCorners + e]; v.at = at; v.c = c2; }
        }

        /// <summary>A lamp of a street: a post, an arm over the road, a flat head that shines down. There are many of them, so it has few triangles. w: from the road to the houses.</summary>
        void StreetLamp(Vector3 p, Vector3 w)
        {
            var z = Right(w); var dark = Grey * .34f; const float High = 6.9f; Box(signs, p - Up1 * .5f, z * .06f, w * .06f, Up1 * (High + .5f), Zinc, dark, false); Box(signs, p - Up1 * .2f, z * .11f, w * .11f, Up1 * .95f, Zinc, dark); var c = p - w * .85f + Up1 * (High - .08f); Box(signs, c, z * .04f, w * .9f, Up1 * .07f, Zinc, dark); c = p - w * 1.75f + Up1 * (High - .1f);
            Box(signs, c, z * .15f, w * .42f, Up1 * .1f, Zinc, dark); Face(signs, c - z * .13f + w * .38f - Up1 * .01f, c - z * .13f - w * .38f - Up1 * .01f, c + z * .13f - w * .38f - Up1 * .01f, c + z * .13f + w * .38f - Up1 * .01f, Glass, One, Glow);
        }

        // --- Bays at the kerb ------------------------------------------------------------------------------------------------------------------------
        /// <summary>The pieces of tar in the pavement of this road where cars stand, with their lines. They belong to the shape of the road.</summary>
        void Bays()
        {
            uint white = Pack.Tone(1, 1, 1, 0); int row0 = first - pad; foreach (var b in map.Fittings.bays)
            {
                if (b.road != lane.number) continue; float mid = (b.from + b.to) / 4; if (mid < row0 || mid >= row0 + Long) continue; float u0 = b.from - row0 * 2, u1 = b.to - row0 * 2, x0 = lane.half - .3f, x1 = lane.half + 2.35f; int parts = Math.Max(1, (int)MathF.Ceiling((u1 - u0) / 2)); uint up = Pack.Way(Up1), age = Pack.Tone(0, 0, 0, .44f);
                for (int k = 0; k <= parts; k++)
                {
                    float u = Mix(u0, u1, k / (float)parts), slant = k == 0 ? 1.1f : k == parts ? -1.1f : 0; for (int c = 0; c < 2; c++) { float x = b.hand * (c == 0 ? x0 : x1), v = u + (c == 1 ? slant : 0); var p = At(v, x, 0); p.Y = map.Height(p.X, p.Z, p.Y + 1) + .034f; road.Add(new RoadV { at = p, n = up, c = age, uv = new Vector2(x, (first % 960) * 2 + v), e = new Vector4(2, 9.5f, 9.5f, 0) }, p); }
                    if (k == 0) continue; int q = road.n - 4; if (b.hand > 0) road.Quad(q, q + 2, q + 3, q + 1); else road.Quad(q + 1, q + 3, q + 2, q);
                }
                uint tone = b.look == 1 ? Pack.Tone(.16f, .36f, .95f, 0) : b.look == 2 ? Pack.Tone(.95f, .25f, .2f, 0) : b.look == 3 ? Pack.Tone(.98f, .80f, .22f, 0) : white; float y = .046f; Line_(u0 + 1.1f, u1 - 1.1f, b.hand * (x1 - .1f), .12f, tone, y); Line_(u0, u1, b.hand * (lane.half + .02f), .1f, tone, y); int places = b.look > 0 ? 1 : Math.Max(1, (int)MathF.Round((u1 - u0) / 5.9f));
                for (int k = 0; k <= places; k++) { float u = Mix(u0 + .55f, u1 - .55f, k / (float)places); Across_(u, b.hand * (lane.half + .05f), b.hand * (x1 - .1f), .1f, tone, y); }
                // The bay of a place is hatched at both ends and has its colour all over.
                if (b.look > 0) for (int k = 1; k < 4; k++) for (int e = -1; e < 2; e += 2) { float u = e < 0 ? u0 + .6f + k * .55f : u1 - .6f - k * .55f; Across_(u, b.hand * (lane.half + .2f), b.hand * (x1 - .25f), .2f, tone, y); }
            }
            // The box of a bus stop on the road: yellow, with a zigzag at its ends.
            uint yellow = Pack.Tone(.98f, .80f, .22f, 0); foreach (var s in map.Places.stops) { if (s.road != lane.number || s.row < row0 || s.row >= row0 + Long) continue; float u = (s.row - row0) * 2, x = s.hand * (lane.half - .35f), x_ = s.hand * (lane.half - 2.75f); Line_(u - 7, u + 7, x_, .14f, yellow, .02f); for (int e = -1; e < 2; e += 2) Across_(u + e * 7, x, x_, .14f, yellow, .02f); for (int k = -2; k < 3; k++) Across_(u + k * 2.2f, x, x_, .14f, yellow, .02f, 1.1f); }
        }
        void Line_(float u0, float u1, float x, float wide, uint tone, float up)
        {
            int parts = Math.Max(1, (int)MathF.Ceiling((u1 - u0) / 2)), last = -1; float mid = (u0 + u1) / 2, half = (u1 - u0) / 2; for (int k = 0; k <= parts; k++) { float u = Mix(u0, u1, k / (float)parts); int a = marks.n; for (int e = -1; e < 2; e += 2) { float o = e * (wide / 2 + .03f); var p = At(u, x + o, 0); p.Y = map.Height(p.X, p.Z, p.Y + 1) + up; marks.Add(new MarkV { at = p, n = Pack.Way(Up1), c = tone, uv = new Vector2(x + o, (first % Rows) * 2 + u), a = new Vector4(o, u - mid, wide / 2, half) }, p); } if (last >= 0) marks.Quad(last, a, a + 1, last + 1); last = a; }
        }
        // A line across the road, from x0 to x1. lean: so many metres farther along the road at its end.
        void Across_(float u, float x0, float x1, float wide, uint tone, float up, float lean = 0)
        {
            if (x1 < x0) { float t = x0; x0 = x1; x1 = t; u += lean; lean = -lean; } int a = marks.n; float mid = (x0 + x1) / 2, half = (x1 - x0) / 2; for (int k = 0; k < 4; k++) { float x = k == 0 || k == 1 ? x0 : x1, o = (k == 1 || k == 2 ? 1 : -1) * (wide / 2 + .03f), v = u + o + (x - x0) / (x1 - x0) * lean; var p = At(v, x, 0); p.Y = map.Height(p.X, p.Z, p.Y + 1) + up; marks.Add(new MarkV { at = p, n = Pack.Way(Up1), c = tone, uv = new Vector2(x, (first % Rows) * 2 + v), a = new Vector4(o, x - mid, wide / 2, half) }, p); } marks.Quad(a, a + 1, a + 2, a + 3);
        }
    }
}
