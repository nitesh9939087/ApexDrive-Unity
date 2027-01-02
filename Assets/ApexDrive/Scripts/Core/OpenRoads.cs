using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    // The roads of the open world with the same shapes as the endless road: a Stretch whose rows come from OpenMap. Bridges, streets, flat places and houses are here.
    public sealed partial class Stretch
    {
        OpenMap map; OpenMap.Road lane; EndlessRoad rows; int pad, count;
        /// <summary>Half a road from its middle to its rail.</summary>
        public static float RailAt(RoadKind k) => k == RoadKind.Highway ? 8.7f : k == RoadKind.Street ? 4.85f : 3.9f;

        void Wipe() { road.Clear(); marks.Clear(); ground.Clear(); side.Clear(); signs.Clear(); town.Clear(); plants.Clear(); sea.Clear(); den.Clear(); neon.Clear(); palms.Clear(); built = 0; }

        /// <summary>64 rows of a highway or a street of the open world, from this row on.</summary>
        public void BuildOpen(OpenMap m, OpenMap.Road o, int from)
        {
            map = m; lane = o; rows ??= new EndlessRoad(); r = rows; oneWay = false; country = Country.Fields; seed = 7; Wipe(); pad = o.closed ? o.n : 320; first = from + pad; count = o.closed ? Long : Math.Min(Long, o.n - 1 - from); dice = new EndlessRoad.Dice(o.number * 977 + from); said = (from / Long * 7 + 3) % 12;
            float wall = RailAt(o.kind); r.made = first + Long + 420; for (int k = first - 300; k < r.made; k++)
            {
                if (k < 0) continue; int q = o.Wrap(k - pad), i = k % Rows; r.x[i] = o.x[q]; r.y[i] = o.y[q]; r.z[i] = o.z[q]; r.hx[i] = o.hx[q]; r.hz[i] = o.hz[q]; r.bank[i] = o.bank[q]; r.bend[i] = o.bend[q]; r.left[i] = r.right[i] = wall; r.den[i] = o.den[q]; r.country[i] = (byte)Country.Fields; r.shore[i] = 0; r.leg[i] = 0;
            }
            dark = Math.Abs(o.den[o.Wrap(from)]) < 152 || Math.Abs(o.den[o.Wrap(from + Long)]) < 152; if (o.kind == RoadKind.Highway) { Road(); Marks(); Tunnel(); } else { Street(); StreetMarks(); Zebras(); Bays(); }
            Verge(); Rails(); Bridges(); OpenFurniture();
        }
        int F(int j) => lane.flags[lane.Wrap(first - pad + j)];
        bool Over(int j) { int q = lane.Wrap(first - pad + j); return (lane.flags[q] & OpenMap.Bridge) != 0 && map.Land(lane.x[q], lane.z[q]) < lane.y[q] - .5f; }

        /// <summary>Is this place inside a road that goes before this one? By how many metres it has to be.</summary>
        bool Under_(float x, float z, float in_, bool all)
        {
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(x, z, s); for (int e = 0; e < k; e++) if (s[e].road != lane.number && (s[e].Paved && (all || s[e].road < lane.number) && s[e].away < s[e].half - in_ && Math.Abs(s[e].den) > 151 || all && !s[e].Paved && s[e].away < s[e].half - .6f)) return true; return map.OnPad(x, z, out var p) >= 1 && Math.Max(Math.Abs(x - p.x) - p.a, Math.Abs(z - p.z) - p.b) < -in_;
        }

        static readonly float[] Across = { -4.6f, -4.35f, -3.4f, -2.2f, -1.1f, 0, 1.1f, 2.2f, 3.4f, 4.35f, 4.6f };
        void Street()
        {
            const int M = 11; for (int j = 0; j <= count; j++)
            {
                float u = j * 2, s = (first % 960 + j) * 2; var a = Way(u); var right = Right(a); for (int c = 0; c < M; c++)
                {
                    bool deck = Over(j) || Over(j + 1) || Over(j - 1); float x = Across[c] * (deck && (c == 0 || c == M - 1) ? 1.16f : 1); var p = At(u, x, 0); float y = Over(j) ? p.Y : map.Height(p.X, p.Z, p.Y + 1); if ((c == 0 || c == M - 1) && !deck) y -= .22f; p.Y = y + .004f; float rise = (lane.y[lane.Wrap(first - pad + j + 1)] - lane.y[lane.Wrap(first - pad + j - 1)]) / 4; uint n = Pack.Way(Vector3.Normalize(new Vector3(0, 1, 0) - a * rise + right * lane.bank[lane.Wrap(first - pad + j)]));
                    road.Add(new RoadV { at = p, n = n, c = Pack.Tone(0, 0, 0, .56f + .05f * MathF.Sin(s * .031f)), uv = new Vector2(x, s), e = new Vector4(Math.Min(Math.Abs(Math.Abs(x) - 1.35f), Math.Abs(Math.Abs(x) - 2.9f)) + .3f, 9.5f, 9.5f, 0) }, p);
                }
                if (j == 0) continue; int q = (j - 1) * M; for (int c = 0; c < M - 1; c++) { var m = (road.v[q + c].at + road.v[q + M + c + 1].at) / 2; if (Under_(m.X, m.Z, 1.3f, false)) continue; road.Quad(q + c, q + M + c, q + M + c + 1, q + c + 1); }
            }
        }
        void Stripe(float u0, float u1, float x, float wide, uint tone, bool ends)
        {
            int parts = Math.Max(1, (int)MathF.Ceiling((u1 - u0) / 2)), last = -1; float mid = (u0 + u1) / 2, half = ends ? (u1 - u0) / 2 : 1000; uint up = Pack.Way(new Vector3(0, 1, 0)); for (int k = 0; k <= parts; k++)
            {
                float u = Mix(u0, u1, k / (float)parts); int a = marks.n; var c = At(u, x, 0); if (Under_(c.X, c.Z, -.2f, false) || map.OnPad(c.X, c.Z, out _) > .2f || Crossed(c.X, c.Z)) { last = -1; continue; }
                for (int e = -1; e < 2; e += 2) { float o = e * (wide / 2 + .03f); var p = At(u, x + o, .018f); marks.Add(new MarkV { at = p, n = up, c = tone, uv = new Vector2(x + o, (first % Rows) * 2 + u), a = new Vector4(o, ends ? u - mid : 0, wide / 2, half) }, p); } if (last >= 0) marks.Quad(last, a, a + 1, last + 1); last = a;
            }
        }
        /// <summary>Does another paved road come in here? Its mouth has no edge line.</summary>
        bool Crossed(float x, float z) { Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(x, z, s); for (int e = 0; e < k; e++) if (s[e].road != lane.number && s[e].Paved && s[e].away < s[e].half + 1.2f && Math.Abs(s[e].y - lane.y[lane.Wrap(0)]) < 200) return true; return false; }
        void StreetMarks()
        {
            uint white = Pack.Tone(1, 1, 1, 0), yellow = Pack.Tone(.98f, .80f, .22f, 0); float end = count * 2; Stripe(0, end, -4.02f, .12f, white, false); Stripe(0, end, 4.02f, .12f, white, false); int from = first * 2;
            for (int k = (int)MathF.Ceiling(from / 9f); k * 9f < from + end; k++) { float u = k * 9f - from; if (u + 4 > end) break; bool tight = Math.Abs(Bend(u)) > 1 / 90f; if (!tight) Stripe(u, u + 4, 0, .12f, yellow, true); } for (int j = 0; j < count; j += 2) if (Math.Abs(Bend(j * 2)) > 1 / 90f) Stripe(j * 2, Math.Min(end, j * 2 + 4), 0, .12f, yellow, false);
        }

        // Where streets of the town meet, people cross them on broad white bars.
        void Zebras()
        {
            uint white = Pack.Tone(1, 1, 1, 0); foreach (var q in map.joints)
            {
                bool a = q.a == lane.number; if (!a && q.b != lane.number) continue; var o = map.roads[a ? q.b : q.a]; if (!o.Paved || o.kind == RoadKind.Highway) continue; int row = a ? q.rowA : q.rowB; for (int e = -1; e < 2; e += 2)
                {
                    float u = (row - (first - pad)) * 2 + e * (o.half + 4.1f), v = u / 2; if (v < 1 || v > count - 1 || (F((int)v) & OpenMap.Pave) == 0 || row + e * 9 < 0 || row + e * 9 >= lane.n) continue; for (int k = -4; k < 5; k++) Stripe(u - 1.5f, u + 1.5f, k * .88f, .46f, white, true); Stripe(u + e * 2.3f, u + e * 2.3f + .35f, -e * 2.05f, 3.5f, white, true);
                }
            }
        }

        // --- The hard shoulder and the grass next to it: from the edge of the road until the land has its own height ------
        static readonly float[] Off = { -.12f, .35f, .9f, 1.6f, 2.4f, 3.3f }, Slab = { -.12f, -.02f, .20f, .24f, 2.4f, 4.72f };
        void Verge()
        {
            const int M = 6; float edge = lane.kind == RoadKind.Highway ? lane.half + .75f : lane.half + .2f; for (int hand = -1; hand < 2; hand += 2)
            {
                int start = ground.n; for (int j = 0; j <= count; j++)
                {
                    float u = j * 2; bool pave = (F(j) & OpenMap.Pave) != 0; for (int c = 0; c < M; c++)
                    {
                        var p = At(u, hand * (edge + (pave ? Slab : Off)[c]), 0); const float E = .4f; float y0 = p.Y + 1, y = map.Height(p.X, p.Z, y0), dx = map.Height(p.X + E, p.Z, y0) - map.Height(p.X - E, p.Z, y0), dz = map.Height(p.X, p.Z + E, y0) - map.Height(p.X, p.Z - E, y0); p.Y = y - .022f - (c == M - 1 ? .10f : 0);
                        var cover = map.At(p.X, p.Z); float shade, mix; Verge(cover, c / 5f, out int two, out shade, out mix); mix += .22f * OpenMap.Bumps(p.X, p.Z, 1.9f, 75); if (c == 0) mix = 0; if (pave) { bool under = Under_(p.X, p.Z, c == 1 ? .2f : .04f, true); ground.Add(new LandV { at = new Vector3(p.X, y + (c == 0 || c == 5 || under ? -.12f : .012f), p.Z), n = Pack.Way(Vector3.Normalize(new Vector3(-dx, 2 * E, -dz))), c = Pack.Tone(.7f * ((c < 3 ? 1.24f : .92f) + .06f * OpenMap.Bumps(p.X, p.Z, 5, 73)), c < 3 ? 0 : .10f, (c < 3 ? CONCRETE : SLABS) / 15f, (c < 3 ? SLABS : CONCRETE) / 15f), uv = new Vector2(p.X, p.Z), own = Pack.Tone(0, .5f, 0, 0) }, p); continue; } shade *= 1 + .07f * OpenMap.Bumps(p.X, p.Z, 5, 73);
                        ground.Add(new LandV { at = p, n = Pack.Way(Vector3.Normalize(new Vector3(-dx, 2 * E, -dz))), c = Pack.Tone(.7f * shade, mix, SOIL / 15f, two / 15f), uv = new Vector2(p.X, p.Z), own = Pack.Tone(0, .5f, 0, 0) }, p);
                    }
                    if (j == 0) continue; int q = start + (j - 1) * M; if (Over(j - 1) && Over(j) || Math.Abs(Den(u - 1)) < 151) continue;
                    for (int c = 0; c < M - 1; c++) { var m = (ground.v[q + c].at + ground.v[q + M + c + 1].at) / 2; if (Under_(m.X, m.Z, pave ? 1.7f : 1.2f, true)) continue; if (hand > 0) ground.Quad(q + c, q + M + c, q + M + c + 1, q + c + 1); else ground.Quad(q + c + 1, q + M + c + 1, q + M + c, q + c); }
                }
            }
        }
        // two: what the land is made of there; the change from earth to that comes over the first metres.
        static void Verge(OpenMap.Cover c, float t, out int two, out float shade, out float mix) { two = c == OpenMap.Cover.Sand ? SAND : c == OpenMap.Cover.Rock ? ROCK : c == OpenMap.Cover.Mud || c == OpenMap.Cover.Dirt || c == OpenMap.Cover.Stones ? SOIL : VERGE; mix = Smooth(.02f, .45f, t); float b = c == OpenMap.Cover.Mud ? .5f : c == OpenMap.Cover.Leaves ? .66f : .84f; shade = .8f * (1 - mix) + b * mix; }

        // --- Rails and bridges ------------------------------------------------------------------------------
        void Rails()
        {
            float x = RailAt(lane.kind); for (int h = 0; h < 2; h++) for (int j = 0; j + 1 < count; j += 2)
            {
                int hand = h * 2 - 1, bit = hand < 0 ? OpenMap.RailLeft : OpenMap.RailRight; float u = j * 2, mid = Den(u); if (Math.Abs(mid + 2) < 150) continue; bool on = (F(j) & bit) != 0 && (F(j + 2) & bit) != 0, over = Over(j) || Over(j + 2); if (!on && !over) continue; float s0 = (first + j) * 2 % 1024;
                if (over || Math.Abs(mid) < 178) Rail(side, hand, u, x, x, Jersey, new Bit(0, 2, 1024, 146, 2048, 2048), s0, 8, Pale); else { Rail(signs, hand, u, x, x, WBeam, Beam_, 0, 4, One); var a = Way(u); var foot = At(u + .3f, hand * (x + .20f), -.5f); Box(signs, foot, Right(a) * .07f, a * .05f, new Vector3(0, 1.32f, 0), Zinc, Grey, false); }
            }
        }
        void Bridges()
        {
            float e = RailAt(lane.kind) + .56f; var stone = new Bit(0, 2, 1024, 146, 2048, 2048); for (int j = 0; j < count; j += 2)
            {
                if (!Over(j) && !Over(j + 2)) continue; float u = j * 2, s = (first + j) * 2 % 1024; for (int hand = -1; hand < 2; hand += 2)
                {
                    Vector3 a0 = At(u, hand * e, .02f), a1 = At(u + 4, hand * e, .02f), down = new Vector3(0, -1.25f, 0); var uv = stone; uv.a = s % 8 / 8 * .5f; uv.c = uv.a + .25f; if (hand > 0) Face(side, a0 + down, a0, a1, a1 + down, uv, Pale); else Face(side, a1 + down, a1, a0, a0 + down, uv, Pale);
                    if (hand < 0) { Vector3 b0 = At(u, e, -1.23f), b1 = At(u + 4, e, -1.23f); Face(side, a0 + down, b0, b1, a1 + down, uv, Pale * .5f); }
                }
                if ((first - pad + j) % 8 < 2) { var a = Way(u); var o = Right(a); var top = At(u, 0, -1.2f); float land = map.Land(top.X, top.Z) - 1.5f; if (top.Y - land > 1) { Box(side, new Vector3(top.X, land, top.Z), o * (e * .62f), a * .55f, new Vector3(0, top.Y - land, 0), Plain, Pale * .92f, false); Box(side, top - new Vector3(0, .5f, 0), o * (e * .9f), a * .75f, new Vector3(0, .55f, 0), Plain, Pale * .95f, false); } }
            }
        }

        // --- Lamps, signs, gates ----------------------------------------------------------------------------
        void OpenFurniture()
        {
            bool high = lane.kind == RoadKind.Highway; for (int j = 0; j < count; j++)
            {
                int row = first + j; float u = j * 2, far = Math.Abs(Den(u)); if (far < 156) continue; if ((F(j) & OpenMap.Lamps) != 0) for (int hand = -1; hand < 2; hand += 2) if (row % 60 == (hand < 0 ? 15 : 45)) { var p = At(u, hand * (Wall(u, hand) + .62f), 0); if (!Under_(p.X, p.Z, -1.2f, true)) { if (!Over(j)) p.Y = Math.Min(p.Y, map.Height(p.X, p.Z, p.Y + 1)); var w = Right(Way(u)) * hand; if (high) Part(RoadArchitect.LampOne, p - new Vector3(0, .15f, 0), -w, 1.02f, Zinc, Grey * .72f, 0, true); else StreetLamp(p, w); } }
                float k = Bend(u); int out_ = k > 0 ? -1 : 1; if (Math.Abs(k) > (high ? 1 / 430f : 1 / 110f) && row % (high ? 10 : 6) == 0 && (F(j) & OpenMap.Pave) == 0) { var p = At(u, out_ * (Wall(u, out_) + .75f), 0); if (!Under_(p.X, p.Z, -1, true)) Arrow(u, out_); }
                else if (row % 25 == 7 && (F(j) & OpenMap.Pave) == 0) for (int hand = -1; hand < 2; hand += 2) { var p = At(u, hand * (Wall(u, hand) + .5f), -.4f); if (!Under_(p.X, p.Z, -1, true)) Box(signs, p, Right(Way(u)) * .07f, Way(u) * .05f, new Vector3(0, 1.45f, 0), Post, One); }
                if (!high) { if (row % 110 == 40) { var p = At(u, Wall(u, 1) + .95f, 0); if (!Under_(p.X, p.Z, -2, true)) RoadSign(u, row, Country.Fields); } continue; }
                if (row % 75 == 37 && far > 190) { var p = At(u, Wall(u, 1) + .95f, 0); if (!Under_(p.X, p.Z, -2, true)) RoadSign(u, row, Country.Fields); }
                if (row % 480 == 220 && far > 260) Gantry(u, row / 480, Country.Fields); if (row % 240 == 100 && far > 300) { var p = At(u, Wall(u, 1) + 6, 0); if (!Under_(p.X, p.Z, -9, true)) Board(u, Country.Fields, 1); }
                // Neon gates: three one after the other, every 720 metres.
                { int g = row % 360; if ((g == 19 || g == 30 || g == 41) && far > 260) { int number = row / 360, set = (g - 19) / 11; var one = Hues[number % 5]; var two = Hues[(number + 2) % 5]; if (number % 3 == 0) Ring(u, one, two, set / 3f); else if (number % 3 == 1) Portal(u, one, two, set / 3f); else Peak(u, one, two, set / 3f); } }
            }
        }

        // --- Flat places: the plaza, the runway, the apron, the drift pad -------------------------------------
        public void Place(OpenMap m, OpenMap.Pad p)
        {
            map = m; Wipe(); lane = m.roads[0]; dice = new EndlessRoad.Dice(91); int nx = (int)MathF.Ceiling(p.a * 2 / 8), nz = (int)MathF.Ceiling(p.b * 2 / 8); float sx_ = p.a * 2 / nx, sz_ = p.b * 2 / nz; uint up = Pack.Way(new Vector3(0, 1, 0)), white = Pack.Tone(1, 1, 1, 0), yellow = Pack.Tone(.98f, .80f, .22f, 0); bool plaza = p.name == "plaza", strip = p.name == "runway";
            for (int j = -1; j <= nz + 1; j++) for (int i = -1; i <= nx + 1; i++)
            {
                bool rim = i < 0 || j < 0 || i > nx || j > nz; float x = p.x - p.a + Math.Clamp(i, 0, nx) * sx_ + (i < 0 ? -.3f : i > nx ? .3f : 0), z = p.z - p.b + Math.Clamp(j, 0, nz) * sz_ + (j < 0 ? -.3f : j > nz ? .3f : 0); var at = new Vector3(x, p.y + .006f - (rim ? .2f : 0), z); float patch = OpenMap.Bumps(x, z, 34, 76), edge = Math.Max(Math.Abs(x - p.x) - p.a, Math.Abs(z - p.z) - p.b);
                ground.Add(new LandV { at = at, n = up, c = Pack.Tone(.7f * ((plaza ? .92f : strip ? .74f : .66f) + .07f * patch), plaza ? .06f : edge > -9 ? .20f : .05f + .05f * patch, (plaza ? CONCRETE : TARMAC) / 15f, (plaza ? TARMAC : SOIL) / 15f), uv = new Vector2(x, z), own = 0 }, at);
            }
            int w = nx + 3; for (int j = 0; j < nz + 2; j++) for (int i = 0; i < nx + 2; i++) { int a = j * w + i; ground.Quad(a, a + w, a + w + 1, a + 1); }
            Vector3 P(float x, float z, float y = .02f) => new Vector3(p.x + x, p.y + y, p.z + z);
            void Bar(float x0, float z0, float x1, float z1, float wide, uint tone) { var a = P(x0, z0); var b = P(x1, z1); var d = b - a; float half = d.Length() / 2; if (half < .01f || !marks.Room(4)) return; d /= 2 * half; var o = new Vector3(d.Z, 0, -d.X); int q = marks.n; for (int e = 0; e < 4; e++) { float l = e == 1 || e == 2 ? half + .06f : -half - .06f, s = e > 1 ? wide / 2 + .03f : -wide / 2 - .03f; var at = (a + b) / 2 + d * l + o * s; marks.Add(new MarkV { at = at, n = up, c = tone, uv = new Vector2(s, l), a = new Vector4(s, l, wide / 2, half) }, at); } marks.Quad(q, q + 1, q + 2, q + 3); }
            void Round(float x, float z, float rad, float wide, uint tone, int parts = 40) { for (int k = 0; k < parts; k++) { float a = k * 6.2832f / parts, b = (k + 1) * 6.2832f / parts; Bar(x + MathF.Cos(a) * rad, z + MathF.Sin(a) * rad, x + MathF.Cos(b) * rad, z + MathF.Sin(b) * rad, wide, tone); } }
            void Lights(float x, float z, float high) { var foot = P(x, z, -.3f); Box(side, foot, new Vector3(.14f, 0, 0), new Vector3(0, 0, .14f), new Vector3(0, high, 0), Metal, Grey * .7f); foreach (var d in new[] { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) }) { var o = new Vector3(d.Z, 0, -d.X); var c = foot + new Vector3(0, high, 0) + d * .5f; Face(side, c - o * .5f, c - o * .5f + new Vector3(0, .5f, 0) - d * .1f, c + o * .5f + new Vector3(0, .5f, 0) - d * .1f, c + o * .5f, Lamp, One, Glow); } }
            if (strip)
            {
                for (float x = -p.a + 60; x < p.a - 60; x += 32) Bar(x, 0, x + 18, 0, .9f, white); for (int e = -1; e < 2; e += 2) { Bar(-p.a + 6, e * (p.b - 2), p.a - 6, e * (p.b - 2), .5f, white); for (int k = -4; k < 5; k++) if (k != 0) Bar(e * (p.a - 14), k * 2.3f, e * (p.a - 40), k * 2.3f, 1.1f, white); Bar(e * (p.a - 130), 7, e * (p.a - 105), 7, 3, white); Bar(e * (p.a - 130), -7, e * (p.a - 105), -7, 3, white); }
                // Lamps in a row on both sides: green where it begins, then white, red at its end.
                for (float x = -p.a; x <= p.a; x += 30) for (int e = -1; e < 2; e += 2) { var at = P(x, e * (p.b + 1.1f), 0); Box(side, at - new Vector3(0, .2f, 0), new Vector3(.09f, 0, 0), new Vector3(0, 0, .09f), new Vector3(0, .5f, 0), Metal, Grey * .6f); var hue = Math.Abs(x) > p.a - 40 ? x < 0 ? Mint : Red : Math.Abs(x) > p.a - 140 ? Amber : new Vector3(1, .95f, .8f); Tube(at + new Vector3(0, .3f, 0), at + new Vector3(0, .42f, 0), hue, .5f); }
            }
            else if (p.name == "apron")
            {
                for (float x = -p.a + 10; x < p.a - 8; x += 24) { Bar(x, p.b - 6, x, p.b - 34, .25f, yellow); Bar(x - 5, p.b - 14, x + 5, p.b - 14, .2f, yellow); } Bar(-p.a + 4, -p.b + 12, p.a - 4, -p.b + 12, .3f, yellow); Lights(-p.a + 4, p.b - 4, 15); Lights(p.a - 4, p.b - 4, 15); Lights(0, p.b - 2, 15);
            }
            else if (p.name == "drift")
            {
                Round(0, 0, 11, .3f, white); Round(0, 0, 30, .35f, yellow); Round(-54, 30, 9, .3f, white); Round(54, -30, 9, .3f, white); Round(-54, -30, 9, .3f, white); Round(54, 30, 9, .3f, white); Bar(-p.a + 3, -p.b + 3, p.a - 3, -p.b + 3, .3f, white); Bar(-p.a + 3, p.b - 3, p.a - 3, p.b - 3, .3f, white); Bar(-p.a + 3, -p.b + 3, -p.a + 3, p.b - 3, .3f, white); Bar(p.a - 3, -p.b + 3, p.a - 3, p.b - 3, .3f, white);
                for (int e = -1; e < 2; e += 2) for (int h = -1; h < 2; h += 2) Lights(e * (p.a - 2), h * (p.b - 2), 14); for (int k = 0; k < 24; k++) { float a = k * 6.2832f / 24, b = (k + 1) * 6.2832f / 24; Tube(P(MathF.Cos(a) * 3.2f, MathF.Sin(a) * 3.2f, .5f), P(MathF.Cos(b) * 3.2f, MathF.Sin(b) * 3.2f, .5f), Cyan, .3f, Run, k / 24f, 1, true); } Box(side, P(0, 0, -.2f), new Vector3(1.1f, 0, 0), new Vector3(0, 0, 1.1f), new Vector3(0, .9f, 0), Plain, One);
            }
            else if (plaza)
            {
                Round(0, 0, 13, .4f, yellow, 48); Round(0, 0, 21, .25f, white, 56); for (int e = -1; e < 2; e += 2) { for (int k = 0; k < 15; k++) { float x = -p.a + 14 + k * 3.2f; if (x < -8 || e < 0) Bar(x, e * (p.b - 2.5f), x, e * (p.b - 8), .12f, white); if (-x > 8 || e < 0) Bar(-x, e * (p.b - 2.5f), -x, e * (p.b - 8), .12f, white); } for (int h = -1; h < 2; h += 2) Lights(h * (p.a - 3), e * (p.b - 2), 11); }
                // A ring of neon over the middle, on four legs, and the name of the place.
                for (int k = 0; k < 28; k++) { float a = k * 6.2832f / 28, b = (k + 1) * 6.2832f / 28; Vector3 q0 = P(MathF.Cos(a) * 15, MathF.Sin(a) * 15, 8), q1 = P(MathF.Cos(b) * 15, MathF.Sin(b) * 15, 8); this.Bar(q0, q1, new Vector3(0, 1, 0), .2f); Tube(q0 - new Vector3(0, .32f, 0), q1 - new Vector3(0, .32f, 0), Cyan, .5f, Run, k / 28f, 1, true); Tube(q0 + new Vector3(0, .36f, 0), q1 + new Vector3(0, .36f, 0), Rose, .36f, Steady, 0, 1, true); }
                for (int k = 0; k < 4; k++) { float a = (k + .5f) * 1.5708f; Box(side, P(MathF.Cos(a) * 15, MathF.Sin(a) * 15, -.3f), new Vector3(.22f, 0, 0), new Vector3(0, 0, .22f), new Vector3(0, 8.3f, 0), Metal, Steel); }
                Box(side, P(0, 30.15f, 5), new Vector3(8, 0, 0), new Vector3(0, 0, .1f), new Vector3(0, 4.1f, 0), Plank, new Vector3(.08f, .08f, .10f)); Word("MEET", P(-7.2f, 29.98f, 5.4f), new Vector3(1, 0, 0), 2.6f, Rose); Word("MEET", P(7.2f, 30.32f, 5.4f), new Vector3(-1, 0, 0), 2.6f, Rose); for (int e = -1; e < 2; e += 2) Box(side, P(e * 8.2f, 30.15f, -.3f), new Vector3(.18f, 0, 0), new Vector3(0, 0, .18f), new Vector3(0, 9.4f, 0), Metal, Steel);
            }
            else if (OpenMap.Yards.TryGetValue(p.name, out var sign))
            {
                // A yard of the town: places to park at both sides, a line to wait on, and its name in light above the way in.
                for (int e = -1; e < 2; e += 2) { for (int k = 0; k < 8; k++) Bar(e * (p.a - 1.5f), -p.b + 2 + k * 3, e * (p.a - 6.5f), -p.b + 2 + k * 3, .12f, white); Lights(e * (p.a - 1), -p.b + 1, 7); } Bar(-9, 2, 9, 2, .25f, yellow); Bar(-9, -6, 9, -6, .25f, yellow); var hue = p.name == "taxi" ? Amber : p.name == "school" ? Cyan : p.name == "post" ? Rose : Mint;
                Vector3 foot = P(p.a - 2.2f, p.b - 6.4f, -.3f); float one = 1.05f, wide_ = sign.Length * one * 1.42f + .5f; Box(side, foot, new Vector3(.13f, 0, 0), new Vector3(0, 0, .13f), new Vector3(0, 7.6f, 0), Metal, Steel); var at = foot + new Vector3(-wide_ / 2 + .15f, 5.5f, 0); Box(side, at, new Vector3(wide_ / 2, 0, 0), new Vector3(0, 0, .09f), new Vector3(0, 2, 0), Plank, new Vector3(.07f, .07f, .09f)); var left = new Vector3(-wide_ / 2 + .45f, .32f, 0); Word(sign, at + left - new Vector3(0, 0, .13f), new Vector3(1, 0, 0), one, hue); Word(sign, at + new Vector3(-left.X, left.Y, .13f), new Vector3(-1, 0, 0), one, hue);
            }
            else if (p.name == "dealer")
            {
                // A way in and out with arrows of lines, and places for those who come to look.
                Bar(-p.a + 1, -p.b + 1.4f, p.a - 1, -p.b + 1.4f, .14f, white); for (int k = 0; k < 7; k++) Bar(-9 + k * 3, -p.b + 2.4f, -9 + k * 3, -p.b + 7, .12f, k == 0 || k == 6 ? yellow : white); Bar(14, p.b - 11.5f, 28.5f, p.b - 11.5f, .12f, white);
            }
            else if (p.name == "beachpark") { for (int k = 0; k < 8; k++) Bar(p.a - 1.5f, -34 + k * 4.2f, p.a - 6.5f, -34 + k * 4.2f, .12f, white); Bar(-p.a + 4, -p.b + 4, -p.a + 4, p.b - 4, .2f, yellow); }
            else Round(0, 0, Math.Min(p.a, p.b) - 4, .25f, white);
            void Frame(float x, float z, float a, float b, float wide, uint tone) { Bar(x - a, z - b, x + a, z - b, wide, tone); Bar(x - a, z + b, x + a, z + b, wide, tone); Bar(x - a, z - b, x - a, z + b, wide, tone); Bar(x + a, z - b, x + a, z + b, wide, tone); }
            if (p.name == "apron")
            {
                // The ground of the bus depot and of the cargo yard, with places for buses behind the one and for trucks before the other.
                uint blue = Pack.Tone(.25f, .5f, 1, 0); var bus = m.Places.Of("bus"); var cargo = m.Places.Of("cargo"); float bx = bus.spot.X - p.x, bz = bus.spot.Z - p.z, cx = cargo.spot.X - p.x, cz = cargo.spot.Z - p.z; Frame(bx, bz, bus.a, bus.b, .3f, blue); Frame(cx, cz, cargo.a, cargo.b, .3f, yellow);
                for (int k = 0; k < 6; k++) Bar(bx - 20.5f + k * 5, bz + 16.5f, bx - 20.5f + k * 5, bz + 29.5f, .15f, white); for (int k = 0; k < 9; k++) { Bar(bx - bus.a + 1 + k * 4.6f, bz - bus.b + .4f, bx - bus.a + 3 + k * 4.6f, bz - bus.b + 2.4f, .2f, blue); Bar(cx - cargo.a + 1 + k * 5.5f, cz - cargo.b + .4f, cx - cargo.a + 3 + k * 5.5f, cz - cargo.b + 2.4f, .2f, yellow); }
                for (int k = 0; k < 6; k++) Bar(cx - 12.5f + k * 5, cz - 6, cx - 12.5f + k * 5, cz + 7, .15f, white); Bar(cx - 12.5f, cz + 7, cx + 12.5f, cz + 7, .15f, white); for (int k = 0; k < 4; k++) Bar(cx - 37.5f + k * 5, cz + 4, cx - 37.5f + k * 5, cz + 19, .15f, white);
            }
            // At the pumps: where to stop, two cars beside each row.
            foreach (var h in m.houses) if (h.kind == 7 && Math.Abs(h.x - p.x) < p.a && Math.Abs(h.z - p.z) < p.b) for (int e = -1; e < 2; e += 2) for (int s = -1; s < 2; s += 2) { float fx = h.x - p.x + e * Island + s * 2.15f, fz = h.z - p.z; Frame(fx, fz, 1.35f, 3.1f, .1f, yellow); }
        }
        void Word(string w, Vector3 at, Vector3 along, float one, Vector3 hue) { for (int k = 0; k < w.Length; k++) Letter(w[k], at + along * (k * one * 1.42f), along * one, new Vector3(0, one * 1.25f, 0), hue, .34f, Steady, 0); }

        // --- Houses, hangars, ramps: all that stands in one square of 256 metres ------------------------------
        public void Stand(OpenMap m, int cx, int cz)
        {
            map = m; Wipe(); lane = m.roads[0]; seed = 7; first = cx * 37 + cz * 101; dice = new EndlessRoad.Dice(first * 13 + 5); said = first % 12; bool Mine(float x, float z) => (int)((x + OpenMap.Half) / 256) == cx && (int)((z + OpenMap.Half) / 256) == cz; var up = new Vector3(0, 1, 0);
            for (int i = 0; i < m.houses.Count; i++)
            {
                var h = m.houses[i]; if (!Mine(h.x, h.z)) continue; var o = new Vector3(MathF.Sin(h.way), 0, MathF.Cos(h.way)); var a = Right(o); var mid = new Vector3(h.x, 0, h.z); float low = 1e9f, top_ = -1e9f; for (int e = 0; e < 4; e++) { var q = mid + a * (h.wide * (e < 2 ? -1 : 1)) + o * (h.deep * (e % 2 * 2 - 1)); float y = m.Land(q.X, q.Z); low = Math.Min(low, y); top_ = Math.Max(top_, y); }
                mid.Y = h.kind == 0 ? Math.Max(low, m.Land(h.x - o.X * h.deep, h.z - o.Z * h.deep)) + .05f : (low + top_) / 2 + .05f; if (h.kind < 5)
                {
                    bool place = m.Places.fronts.TryGetValue(i, out var p); plainHouse = place; style = -1; if (place && Styled(p.kind, out int row, out var paint)) { style = row; coat = paint; } House(mid, a, o, Vector3.Dot(Right(a), o) > 0 ? 1 : -1, h.wide, h.deep, h.floors, h.kind, i);
                    if (place) Front(p, mid, a, o, h.wide, h.deep, h.floors); else if (h.kind == 0) Shops(mid, a, o, h.wide, h.deep, i); style = -1; plainHouse = false;
                }
                else if (h.kind == 8) { mid.Y = m.Height(h.x, h.z); Hall(mid, a, o, h.wide, h.deep); } else if (h.kind == 5) Hangar(mid, a, o, h.wide, h.deep); else if (h.kind == 6) Tower(mid, a, o); else Fuel(mid, a, o, h.wide, h.deep);
            }
            foreach (var q in m.ramps) if (Mine(q.x, q.z)) Jump(q);
            foreach (var t in m.traps) if (Mine(t.x, t.z)) Trap(t); Town_(cx, cz);
        }
        void Hangar(Vector3 at, Vector3 a, Vector3 o, float w, float d)
        {
            const int N = 10; float high = 7.5f; var up = new Vector3(0, 1, 0); Vector3 P(float k, float ahead) { float t = MathF.PI * k / N; return at + a * (-MathF.Cos(t) * w) + up * (MathF.Pow(MathF.Max(0, MathF.Sin(t)), .75f) * high) + o * ahead; } var sheet_ = new Vector3(.62f, .68f, .74f); for (int k = 0; k < N; k++) { Vector3 p0 = P(k, -d), p1 = P(k + 1, -d), q0 = P(k, d), q1 = P(k + 1, d); Face(side, q0, q1, p1, p0, Shutter_, sheet_); Face(side, p0, p1, q1, q0, Shutter_, sheet_ * .42f); var foot = (p0 + p1) / 2; foot.Y = at.Y - .3f; Vector3 g0 = q0, g1 = q1; g0.Y = g1.Y = at.Y - .4f; Face(side, g1, q1, q0, g0, Shutter_, sheet_ * .5f); Face(side, g0, q0, q1, g1, Shutter_, sheet_ * .9f); }
            // Its mouth: an edge of neon, and doors pushed aside.
            for (int k = 0; k < N; k++) Tube(P(k, -d - .1f), P(k + 1, -d - .1f), Amber, .28f, Steady, 0, 1, true); for (int e = -1; e < 2; e += 2) { Vector3 c0 = at + a * (e * w * .98f) - o * (d + .1f), c1 = at + a * (e * w * .74f) - o * (d + .1f); var h = up * (high * .55f); if (e < 0) Face(side, c0, c0 + h, c1 + h * 1.35f, c1, Metal, sheet_ * .8f); else Face(side, c1, c1 + h * 1.35f, c0 + h, c0, Metal, sheet_ * .8f); }
        }
        void Tower(Vector3 at, Vector3 a, Vector3 o)
        {
            var up = new Vector3(0, 1, 0); Box(side, at - up, a * 2.6f, o * 2.6f, up * 17, Plain, Pale); Box(side, at + up * 16, a * 4.4f, o * 4.4f, up * .7f, Plain, One); Block(at + up * 16.7f, a * 3.7f, o * 3.7f, 2.7f, new Vector3(.16f, .24f, .30f), 3); Box(side, at + up * 19.4f, a * 4.5f, o * 4.5f, up * .6f, Plain, One); Vector3[] c = { a * 4.5f + o * 4.5f, a * 4.5f - o * 4.5f, -a * 4.5f - o * 4.5f, -a * 4.5f + o * 4.5f }; for (int k = 0; k < 4; k++) Tube(at + c[k] + up * 16.4f, at + c[(k + 1) % 4] + up * 16.4f, Red, .45f, Breath); Box(side, at + up * 20, a * .07f, o * .07f, up * 5, Metal, Grey); Tube(at + up * 24.6f, at + up * 25, Red, .9f, Breath);
        }
        void Jump(OpenMap.Ramp q)
        {
            var a = new Vector3(MathF.Sin(q.way), 0, MathF.Cos(q.way)); var o = Right(a); var up = new Vector3(0, 1, 0); const int N = 12; Vector3 P(int k, float s) { float t = k / (float)N, y = q.foot + q.high * t * t * (1.35f - .35f * t); return new Vector3(q.x, 0, q.z) + a * (t * q.length) + o * (s * q.wide / 2) + up * y; } var plate = new Vector3(.44f, .46f, .50f);
            for (int k = 0; k < N; k++)
            {
                Vector3 l0 = P(k, -1), l1 = P(k + 1, -1), r0 = P(k, 1), r1 = P(k + 1, 1); Face(side, l0, l1, r1, r0, Metal, plate); for (int e = -1; e < 2; e += 2) { Vector3 t0 = P(k, e), t1 = P(k + 1, e), g0 = t0, g1 = t1; g0.Y = Math.Min(q.foot - 1.2f, t0.Y); g1.Y = g0.Y; if (e < 0) Face(side, g1, t1, t0, g0, Metal, plate * .6f); else Face(side, g0, t0, t1, g1, Metal, plate * .6f); Tube(t0 + o * (e * .06f) + up * .02f, t1 + o * (e * .06f) + up * .02f, k > N - 4 ? Rose : Cyan, .3f, Run, k / (float)N, 1, true); }
                if (k % 3 == 1) { Vector3 m0 = P(k, 0) + up * .02f, m1 = P(k + 2 > N ? N : k + 1, 0) + up * .02f; float h = .28f * q.wide / 2; Tube(m0 - o * h, m1, Amber, .2f, Run, k / (float)N); Tube(m0 + o * h, m1, Amber, .2f, Run, k / (float)N); }
            }
            { Vector3 l = P(N, -1), r1 = P(N, 1), gl = l, gr = r1; gl.Y = gr.Y = q.foot - 1.2f; Face(side, gr, r1, l, gl, Metal, plate * .5f); Tube(l + a * .05f, r1 + a * .05f, Rose, .4f, Breath); }
        }
        void Trap(OpenMap.Trap t)
        {
            // A camera on a post at each side, and a line of light over the road.
            var a = new Vector3(MathF.Sin(t.way), 0, MathF.Cos(t.way)); var o = Right(a); var up = new Vector3(0, 1, 0); float y = map.Height(t.x, t.z, map.Land(t.x, t.z) + 12), w = t.wide / 2 + .6f; Vector3 l = new Vector3(t.x, y, t.z) - o * w, r1 = new Vector3(t.x, y, t.z) + o * w; foreach (var p in new[] { l, r1 }) { Box(side, p - up * 1.5f, o * .13f, a * .13f, up * 8.1f, Metal, Steel); Box(side, p + up * 3.2f, o * .3f, a * .42f, up * .7f, Plank, new Vector3(.95f, .78f, .12f)); Tube(p + up * 3.55f - a * .5f - o * .2f, p + up * 3.55f - a * .5f + o * .2f, Red, .3f, Breath); }
            Bar(l + up * 6.5f, r1 + up * 6.5f, a, .16f); Tube(l + up * 6.2f, r1 + up * 6.2f, Red, .34f, Run, 0); var m = (l + r1) / 2 + up * 6.85f; Box(side, m - up * .15f, o * 3.9f, a * .08f, up * 1.65f, Plank, new Vector3(.08f, .08f, .10f)); Word("SPEED", m - o * 3.45f - a * .14f, o, 1.05f, Amber); Word("SPEED", m + o * 3.45f + a * .14f, -o, 1.05f, Amber);
        }

        // --- What grows, for one square of 128 metres ---------------------------------------------------------
        /// <summary>near: with grass and small bushes.</summary>
        public void Grow(OpenMap m, int cx, int cz)
        {
            map = m; Wipe(); lane = m.roads[0]; dice = new EndlessRoad.Dice(cx * 7919 + cz * 104729 + 3); float x0 = cx * 128 - OpenMap.Half, z0 = cz * 128 - OpenMap.Half;
            void Put(float x, float z, int kind, float a, float b) { float y = map.Under(x, z, out _); if (map.Water(x, z) > y - .15f) return; Plant(new Vector3(x, y - .06f, z), kind, dice.In(a, b), false); }
            trees.Clear(); map.Trees(cx, cz, trees); foreach (var t in trees) { int kind = t.kind == 0 ? Pine0 + t.look : t.kind == 1 ? Oak0 + t.look : Date0 + t.look; Plant(new Vector3(t.x, t.y - .06f, t.z), kind, t.size, t.kind == 2); }
            // Bushes and high grass.
            for (int k = 0; k < 330; k++)
            {
                float px = x0 + dice.Next() * 128, pz = z0 + dice.Next() * 128; var c = map.At(px, pz); float free = map.Free(px, pz); if (free < .7f || c == OpenMap.Cover.Mud || c == OpenMap.Cover.Rock) continue; bool dry = c == OpenMap.Cover.Sand || c == OpenMap.Cover.Dirt || c == OpenMap.Cover.Stones; if (dry && dice.Next() < .6f) continue; float l = dice.Next(); int kind = l < .42f ? Tall : l < .78f ? Tuft : dry ? Agave : l < .93f ? Bush : Oleander; if (kind >= Bush && kind <= Oleander && free < 2) kind = Tuft; Put(px, pz, kind, .55f, 1.1f);
            }
        }
        readonly List<OpenMap.Tree> trees = new List<OpenMap.Tree>();

        // --- Where the lamps stand and how far the road is: the same map as on the endless road ----------------
        /// <summary>Four numbers for every 8 metres of the whole world: metres beside the road, its height, the turn of its lamps, metres from the middle of the tunnel.</summary>
        public static ushort[] OpenLane(OpenMap m)
        {
            const int S = LaneMap.Size; var half = new ushort[S * S * 4]; var near = new float[S * S]; for (int i = 0; i < near.Length; i++) { near[i] = 1e9f; half[i * 4] = LaneMap.Half(200); half[i * 4 + 2] = LaneMap.Half(1); half[i * 4 + 3] = LaneMap.Half(400); float x = (i % S + .5f) * 8 - 1024, z = (i / S + .5f) * 8 - 1024; half[i * 4 + 1] = LaneMap.Half(m.Land(x, z)); }
            foreach (var o in m.roads)
            {
                if (!o.Paved) continue; bool high = o.kind == RoadKind.Highway; for (int i = 0; i < o.n; i++)
                {
                    if ((o.flags[i] & OpenMap.Lamps) == 0) continue; float reach = high ? 72 : 34; int a = (int)MathF.Floor((o.x[i] - reach + 1024) / 8), b = (int)MathF.Ceiling((o.x[i] + reach + 1024) / 8), c = (int)MathF.Floor((o.z[i] - reach + 1024) / 8), d = (int)MathF.Ceiling((o.z[i] + reach + 1024) / 8);
                    for (int v = Math.Max(0, c); v <= Math.Min(S - 1, d); v++) for (int u = Math.Max(0, a); u <= Math.Min(S - 1, b); u++)
                    {
                        float dx = (u + .5f) * 8 - 1024 - o.x[i], dz = (v + .5f) * 8 - 1024 - o.z[i], off = dx * o.hx[i] + dz * o.hz[i]; if (Math.Abs(off) > 1.4f) continue; float side = dx * o.hz[i] - dz * o.hx[i], far = Math.Abs(side); if (far > reach) continue; float cost = far + (high ? 0 : 6); int q = v * S + u; if (cost >= near[q]) continue; near[q] = cost; float s = i * 2 + off;
                        float show = high ? side : side * 1.5f; half[q * 4] = LaneMap.Half(Math.Clamp(show, -200, 200)); half[q * 4 + 1] = LaneMap.Half(o.y[i]); half[q * 4 + 2] = LaneMap.Half(MathF.Cos((s % 120 - 30) * MathF.PI / 60)); half[q * 4 + 3] = LaneMap.Half(o.den[i] > 9000 ? 400 : Math.Clamp(o.den[i] + off, -400, 400));
                    }
                }
            }
            return half;
        }
    }
}
