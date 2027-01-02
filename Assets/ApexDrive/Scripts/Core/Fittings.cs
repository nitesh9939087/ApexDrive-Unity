using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What a thing of the street is. Core/TownShapes.cs knows how each of them looks.</summary>
    public enum Fit : byte { Car, Bench, Bin, Hydrant, Shelter, Bollard, Planter, Plates, Board, Stall, Kiosk, Fountain, Table, Container, Pallet, Prices, Mast, YardSign, Podium, Flag, Cone }

    /// <summary>One thing that stands in the street. way: where its front looks, radians from north. look, hue: which of its kind, and its colour. wide, half, high: the block that one runs into, 0: none.</summary>
    public struct Fitting { public Fit what; public Vector3 at; public float way; public int look, hue; public float wide, half, high; }

    /// <summary>A piece of tar in the pavement where cars stand. from, to: metres along the road; look: 0 for everybody, else the number of a colour for the place it belongs to.</summary>
    public struct Bay { public int road, hand, look; public float from, to; }

    /// <summary>Somewhere a person of the town stands or sits. way: where he looks.</summary>
    public struct Post { public Vector3 at; public float way; public Act act; public int who; }

    /// <summary>
    /// What stands in the streets of the town beside houses, trees and lamps: cars at the kerb, benches, bins, bus stops, boards, the market, containers. Worked out once from the map,
    /// so it is the same for every phone; the shapes, the things one runs into and the people who sit there all come from this one list.
    /// </summary>
    public sealed class Fittings
    {
        public readonly OpenMap map; public readonly List<Fitting> all = new List<Fitting>(); public readonly List<Bay> bays = new List<Bay>(); public readonly List<Post> posts = new List<Post>();
        readonly Places places; EndlessRoad.Dice dice; readonly List<OpenMap.Tree> trees = new List<OpenMap.Tree>(); int plainCars;

        public Fittings(OpenMap map)
        {
            this.map = map; places = map.Places; dice = new EndlessRoad.Dice(4711); for (int cz = 0; cz < OpenLand.Squares; cz++) for (int cx = 0; cx < OpenLand.Squares; cx++) map.Trees(cx, cz, trees);
            Masts(); Stations(); Dealer(); Depot(); Cargo(); Yards(); Plaza(); BeachPark(); foreach (var s in places.stops) Halt(s); foreach (var p in places.all) if (p.road >= 0) Before(p); Kerbs(); Corners(); Boards();
        }

        // --- Small helpers --------------------------------------------------------------------------------------------------
        static Vector3 Way(float way) => new Vector3(MathF.Sin(way), 0, MathF.Cos(way)); static Vector3 Right(Vector3 f) => new Vector3(f.Z, 0, -f.X); static float Turn(Vector3 f) => MathF.Atan2(f.X, f.Z);
        Vector3 Ground(float x, float z, float y = float.MaxValue) => new Vector3(x, map.Height(x, z, y), z);
        /// <summary>A place on a road, s: metres along it, side: metres right of its middle.</summary>
        public static Vector3 At(OpenMap.Road r, float s, float side) { float q = Math.Clamp(s / 2, 0, r.n - 1.001f); int i = (int)q; return Vector3.Lerp(r.At(i, side), r.At(i + 1, side), q - i); }
        static Vector3 Along(OpenMap.Road r, float s) => r.Ahead((int)MathF.Round(s / 2));
        bool Near(Vector3 p, float reach) { foreach (var f in all) { float dx = f.at.X - p.X, dz = f.at.Z - p.Z, d = reach + Math.Max(f.wide, f.half); if (dx * dx + dz * dz < d * d) return true; } return false; }

        void Put(Fit what, Vector3 at, float way, float wide, float half, float high, int look = 0, int hue = 0) => all.Add(new Fitting { what = what, at = at, way = way, wide = wide, half = half, high = high, look = look, hue = hue });
        void Stand(Vector3 at, float way, Act act, int who = -1) => posts.Add(new Post { at = at, way = way, act = act, who = who });
        // A bench with its seat behind it, and perhaps somebody on it.
        void Bench(Vector3 at, float way, float luck) { Put(Fit.Bench, at, way, .95f, .3f, .8f); var f = Way(way); var r = Right(f); if (dice.Next() < luck) Stand(at + f * .26f + r * .42f, way, Act.Sit); if (dice.Next() < luck * .6f) Stand(at + f * .26f - r * .42f, way, Act.Sit); }
        /// <summary>A car that stands. look: a number in Parked.All, -1: any everyday car. paint: -1 for any.</summary>
        void Car(Vector3 at, float way, int look = -1, int paint = -1)
        {
            // No two of the same kind stand next to each other.
            if (look < 0) { int[] usual = { Parked.Sedan, Parked.Hatch, Parked.Suv, Parked.Hatch, Parked.Mover, Parked.Sedan, Parked.Pickup }; look = usual[plainCars++ * 3 % usual.Length]; } if (paint < 0) paint = dice.Of(Paints); var s = Parked.All[look]; Put(Fit.Car, at, way, s.wide - .04f, s.half - .05f, s.high - .25f, look, paint);
        }
        /// <summary>So many paints there are for cars that stand.</summary>
        public const int Paints = 9;

        // --- Traffic lights ---------------------------------------------------------------------------------------------------
        void Masts() { foreach (var c in map.Signals.all) foreach (var a in c.arms) Put(Fit.Mast, a.post, Turn(-a.into), .17f, 0, 5, a.plate); }

        // --- Places on flat ground ---------------------------------------------------------------------------------------------
        void Stations()
        {
            // The price board stands where one comes from, the kiosk at the back.
            foreach (var p in places.all)
            {
                if (p.kind != PlaceKind.Fuel) continue; float side = p.id == "fuel" ? -1 : 1, ahead = p.id == "fuel2" || p.id == "fuel" ? 1 : -1; Vector3 At(float x, float z) => Ground(p.spot.X + x, p.spot.Z + z);
                Put(Fit.Prices, At(side * 13.2f, ahead * 4.2f), p.id == "fuel3" ? MathF.PI / 2 : p.id == "fuel4" ? MathF.PI : 0, 1.1f, .25f, 6); for (int e = -1; e < 2; e += 2) Put(Fit.Bin, At(e * Stretch.Island, 3.5f), 0, .3f, 0, 1);
                if (p.id == "fuel3") { Put(Fit.Kiosk, At(-17, 6), MathF.PI, 1.7f, 1.3f, 2.7f); Stand(At(-16.2f, 3.9f), 0, Act.Talk); }
                if (p.id == "fuel4") { Put(Fit.Kiosk, At(-15, 2), MathF.PI, 1.7f, 1.3f, 2.7f, 1); Stand(At(-15, -.2f), 0, Act.Idle); }
                Stand(At(Stretch.Island + 1.1f, -.6f), -MathF.PI / 2, Act.Idle, 5);
            }
        }
        void Dealer()
        {
            var p = places.Of("dealer"); float z = p.spot.Z; int[] kinds = { Parked.Sport, Parked.Suv, Parked.Sedan, Parked.Pickup, Parked.Hatch, Parked.Sport }; int[] paints = { 3, 1, 4, 6, 7, 5 };
            // Three on podiums before the glass, three in a row at the side.
            for (int k = 0; k < 3; k++) { var at = Ground(p.spot.X - 11 + k * 11, z + 9); Put(Fit.Podium, at, 0, 0, 0, 0); at.Y += .22f; Car(at, MathF.PI + .55f, kinds[k], paints[k]); }
            for (int k = 0; k < 3; k++) Car(Ground(p.spot.X + 17 + k * 4.4f, z + 7.6f), MathF.PI + .3f, kinds[3 + k], paints[3 + k]);
            for (int k = 0; k < 6; k++) Put(Fit.Flag, Ground(p.spot.X - 29 + k * 11.6f, z - 2.6f), MathF.PI, .1f, 0, 6, k % 3); Put(Fit.YardSign, Ground(p.spot.X - 26, z + 3.5f), MathF.PI, .25f, 0, 6, 3);
            Stand(Ground(p.spot.X - 5.5f, z + 7.5f), 2.2f, Act.Talk, 6); Stand(Ground(p.spot.X - 4.7f, z + 6.7f), 2.2f + MathF.PI, Act.Idle); Bench(Ground(p.spot.X - 20, z + 11.6f), MathF.PI, .6f);
        }
        void Depot()
        {
            var p = places.Of("bus"); float x = p.spot.X, z = p.spot.Z + 23; for (int k = 0; k < 3; k++) Car(Ground(x - 18 + k * 5, z), MathF.PI, Parked.Bus, k); Put(Fit.YardSign, Ground(x + 6, z - 3), MathF.PI, .25f, 0, 6, 8); Bench(Ground(x + 12, z - 3), MathF.PI, .7f); Put(Fit.Bin, Ground(x + 14, z - 3), 0, .3f, 0, 1);
            Stand(Ground(x - 2, z - 7), 2.6f, Act.Talk, 6); Stand(Ground(x - 1.3f, z - 7.9f), 2.6f + MathF.PI, Act.Idle, 5); for (int k = 0; k < 5; k++) Put(Fit.Cone, Ground(x - 20.5f, z - 8 - k * 5.4f), 0, 0, 0, 0);
        }
        void Cargo()
        {
            var p = places.Of("cargo"); float x = p.spot.X, z = p.spot.Z + 22; for (int k = 0; k < 4; k++) { Put(Fit.Container, Ground(x - 20 + k * 13, z + 2.6f), 0, 6.06f, 1.22f, 2.6f, k % 3 == 1 ? 2 : 1, k); if (k % 2 == 0) Put(Fit.Container, Ground(x - 20 + k * 13, z - .2f), 0, 6.06f, 1.22f, 2.6f, 1, k + 2); }
            for (int k = 0; k < 7; k++) Put(Fit.Pallet, Ground(x + 29 + k % 2 * 2.1f, z - 4 - k / 2 * 2.2f), k * .11f, .62f, .62f, 1.1f, k % 3, k); Car(Ground(x - 28, z - 9), MathF.PI, Parked.Truck, 1); Car(Ground(x - 33, z - 9), MathF.PI, Parked.Box, 0); Put(Fit.YardSign, Ground(x - 7, z - 3.6f), MathF.PI, .25f, 0, 6, 9);
            Stand(Ground(x + 27.3f, z - 7), 1.5f, Act.Use, 5); Stand(Ground(x - 25, z - 7), -1.9f, Act.Talk, 5);
        }
        void Yards()
        {
            foreach (var p in map.pads)
            {
                if (!OpenMap.Yards.ContainsKey(p.name)) continue; int cars = 0; for (int k = 0; k < 14 && cars < 5; k++)
                {
                    int e = k % 2 * 2 - 1, slot = (k * 5 + 2) % 7; if (slot == 6 && e > 0 || slot == 0 || dice.Next() < .35f) continue; var at = Ground(p.x + e * (p.a - 4), p.z - p.b + 3.5f + slot * 3); if (Near(at, 1)) continue; cars++; Car(at, e * MathF.PI / 2 + (dice.Next() < .3f ? MathF.PI : 0), p.name == "works" && cars < 3 ? Parked.Pickup : p.name == "post" ? Parked.Mover : -1, p.name == "taxi" ? 8 : p.name == "post" ? 1 : -1);
                }
                if (p.name == "works") { for (int k = 0; k < 3; k++) Put(Fit.Pallet, Ground(p.x + 9 + k * 1.5f, p.z - p.b + 1.1f), 0, .55f, .55f, 1, 3, k); Stand(Ground(p.x - 5, p.z - p.b + 1.5f), .4f, Act.Fix, 5); Stand(Ground(p.x + 7, p.z - p.b + 1.3f), 1.4f, Act.Use, 5); }
                if (p.name == "taxi") { Stand(Ground(p.x - 13, p.z + 6), 2, Act.Talk, 0); Stand(Ground(p.x - 12.2f, p.z + 5.5f), 2 + MathF.PI, Act.Idle, 4); }
            }
        }
        void Plaza()
        {
            OpenMap.Pad p = default; foreach (var q in map.pads) if (q.name == "plaza") p = q; Vector3 At(float x, float z) => Ground(p.x + x, p.z + z);
            // The market and the fountain in the quarter between the road to the coast and the road over the hill.
            Put(Fit.Fountain, At(-41, 21), 0, 3.5f, 0, .7f); for (int k = 0; k < 4; k++) { float a = k * MathF.PI / 2 + .785f; var b = At(-41 + MathF.Sin(a) * 6.2f, 21 + MathF.Cos(a) * 6.2f); Bench(b, a, .55f); }
            for (int k = 0; k < 5; k++) { float x = -28 + k * 4.6f; if (k == 4) x = -9.4f; var at = At(x, 31.5f); Put(Fit.Stall, at, MathF.PI, 1.5f, .95f, 1.1f, k % 3, k); Stand(at + new Vector3(.3f, 0, 1.5f), MathF.PI, k % 2 == 0 ? Act.Talk : Act.Idle, k % 2 == 0 ? 7 : 2); if (k != 2) Stand(at + new Vector3(-.4f + k * .2f, 0, -1.75f), 0, k % 3 == 1 ? Act.Use : Act.Idle); }
            Put(Fit.Kiosk, At(27, 27), MathF.PI, 1.7f, 1.3f, 2.7f); for (int k = 0; k < 3; k++) Table(At(33 + k * 4.2f, 26.5f - k % 2 * 1.6f), k); Stand(At(26.2f, 24.7f), 0, Act.Use); for (int k = 0; k < 4; k++) Put(Fit.Planter, At(-52, 12 + k * 7), MathF.PI / 2, 1, .4f, .6f); Put(Fit.Bin, At(30, 28.4f), 0, .3f, 0, 1); Put(Fit.Bin, At(-34, 29), 0, .3f, 0, 1);
            // Cars in some of the painted places at both ends.
            for (int k = 0; k < 7; k++) { int e = k % 2 * 2 - 1; float x = (k % 4 < 2 ? 1 : -1) * (p.a - 14 - (k * 5 % 11) * 3.2f - 1.6f); var at = At(x, e * (p.b - 5.3f)); if (Math.Abs(x) < 9 || e > 0 && x < 0 || Near(at, 1.6f) || e < 0 && x > 16) continue; Car(at, e > 0 ? MathF.PI : 0); }
        }
        // A round table with two chairs under a parasol, and who sits there.
        void Table(Vector3 at, int look, float luck = .75f) { Put(Fit.Table, at, 0, .5f, 0, .9f, look); for (int e = -1; e < 2; e += 2) { if (dice.Next() > luck) continue; Stand(at + new Vector3(e * .62f, 0, 0), -e * MathF.PI / 2, Act.Sit); } }
        void BeachPark()
        {
            OpenMap.Pad p = default; foreach (var q in map.pads) if (q.name == "beachpark") p = q; Vector3 At(float x, float z) => Ground(p.x + x, p.z + z); for (int k = 0; k < 6; k++) { if (k == 2) continue; Car(At(p.a - 4, -32 + k * 4.2f), MathF.PI / 2 + (k % 3 == 0 ? MathF.PI : 0)); } for (int k = 0; k < 3; k++) Bench(At(-p.a + 3, -30 + k * 9), -MathF.PI / 2, .6f); for (int k = 0; k < 2; k++) Table(At(-22 + k * 4.4f, 13.5f - k), k + 1);
        }

        // --- Bus stops, and the kerb before a door ------------------------------------------------------------------------------------
        void Halt(Stop s)
        {
            var r = map.roads[s.road]; bool pad = map.OnPad(s.wait.X, s.wait.Z, out _) > .5f; float way = s.waitWay; var f = Way(way); var at = s.wait - f * .35f; Put(Fit.Shelter, at - f * .62f, way, 2.1f, .1f, 2.5f, s.number);
            var side = Right(f); Stand(at + side * .5f - f * .02f, way, Act.Sit); if (s.number % 3 != 1) Stand(at - side * .45f - f * .02f, way, Act.Sit); Stand(at + side * 2.9f + f * .5f, way + .3f, Act.Idle); if (s.number % 2 == 0) Stand(at - side * 1.3f + f * .75f, way - .5f, Act.Talk); if (!pad && s.number % 2 == 1) Put(Fit.Bin, at - side * 2.9f - f * .3f, 0, .3f, 0, 1);
        }
        void Before(Place p)
        {
            var r = map.roads[p.road]; float s = p.row * 2, half = Places.HalfBay; int look = p.kind == PlaceKind.Police ? 1 : p.kind == PlaceKind.Hospital ? 2 : 3; bays.Add(new Bay { road = p.road, hand = p.hand, look = look, from = s - half, to = s + half }); float kerb = r.half + 1.9f, back = r.half + 2.65f; Vector3 At(float along, float side) => this.Kerb(r, s + along, p.hand * side);
            // A little to the left and to the right of the bay: what belongs to this place. Seen from the road, along grows to the right of the way of the rows.
            var look_ = Turn(Right(Along(r, s)) * -p.hand); switch (p.kind)
            {
                case PlaceKind.Cafe: for (int k = 0; k < 2; k++) Table(At((k == 0 ? -1 : 1) * (half + 2.3f), back - .3f), p.id == "cafe" ? 0 : 1, .9f); Stand(At(1.2f, r.half + 3.5f), look_ + 2.6f, Act.Talk, 2); Stand(At(.5f, r.half + 3.8f), look_ - .5f, Act.Idle, 1); break;
                case PlaceKind.Police: for (int e = -1; e < 2; e += 2) { Put(Fit.Bollard, At(e * (half + .8f), kerb), 0, .1f, 0, 1); Put(Fit.Flag, At(e * (half + 1.8f), back + .2f), look_, .1f, 0, 6, 3); } Stand(At(-2.6f, r.half + 3.7f), look_, Act.Idle, 8); break;
                case PlaceKind.Hospital: for (int e = -1; e < 2; e += 2) Put(Fit.Planter, At(e * (half + 1.7f), back), look_, 1, .4f, .6f); Bench(At(half + 5.4f, back), look_, .8f); Stand(At(2, r.half + 3.9f), look_ + .3f, Act.Talk, 3); Stand(At(3, r.half + 3.6f), look_ - 2.4f, Act.Idle); break;
                case PlaceKind.Bank: for (int e = -1; e < 2; e += 2) { Put(Fit.Planter, At(e * (half + 1.7f), back), look_, 1, .4f, .6f); Put(Fit.Bollard, At(e * (half + .45f), kerb), 0, .1f, 0, 1); } Stand(At(3.4f, r.half + 4.1f), look_ + MathF.PI, Act.Use); break;
                default: Bench(At(half + 1.9f, back), look_, .7f); Put(Fit.Planter, At(-half - 1.7f, back), look_, 1, .4f, .6f); Stand(At(-1.5f, r.half + 3.7f), look_ + 2.2f, Act.Idle, 3); Stand(At(-2.3f, r.half + 3.9f), look_ + 1.2f, Act.Talk, 7); break;
            }
        }
        Vector3 Kerb(OpenMap.Road r, float s, float side) { var p = At(r, s, side); p.Y = map.Height(p.X, p.Z, p.Y + 1); return p; }

        // --- Along the kerbs of the town --------------------------------------------------------------------------------------------------
        void Kerbs()
        {
            Span<OpenMap.Spot> near = stackalloc OpenMap.Spot[6]; foreach (var r in map.roads)
            {
                if (r.kind != RoadKind.Street) continue; for (int hand = -1; hand < 2; hand += 2)
                {
                    int n = (r.n - 1) * 2; var taken = new bool[n + 1]; void Take(float from, float to) { for (int i = Math.Max(0, (int)MathF.Floor(from)); i <= Math.Min(n, (int)MathF.Ceiling(to)); i++) taken[i] = true; }
                    bool any = false; for (int s = 0; s <= n; s++) { int row = Math.Min(s / 2, r.n - 1); if ((r.flags[row] & OpenMap.Pave) == 0) { taken[s] = true; continue; } var p = r.At(row, hand * (r.half + 2)); var q = r.At(row, hand * (r.half + 4.4f)); if (map.Taken(p.X, p.Z, r.number) || map.Taken(q.X, q.Z, r.number)) taken[s] = true; else any = true; } if (!any) continue;
                    foreach (var j in map.joints) { int at = j.a == r.number ? j.rowA : j.b == r.number ? j.rowB : -1; if (at < 0) continue; var o = map.roads[j.a == r.number ? j.b : j.a]; if (o.Paved) Take(at * 2 - o.half - 12, at * 2 + o.half + 12); }
                    for (int i = 0; i < r.n; i++) if (Places.LampAt(r, i, hand)) Take(i * 2 - 1, i * 2 + 1); foreach (var b in bays) if (b.road == r.number && b.hand == hand) Take(b.from - 7.5f, b.to + 7.5f); foreach (var s in places.stops) if (s.road == r.number && s.hand == hand) Take(s.row * 2 - 11, s.row * 2 + 9);
                    foreach (var t in trees) { int m = map.Near(t.x, t.z, near); for (int i = 0; i < m; i++) if (near[i].road == r.number && near[i].away < r.half + 3.4f && near[i].side * hand > 0) Take(near[i].S - 1.1f, near[i].S + 1.1f); }
                    for (int s = 0; s <= n;) { if (taken[s]) { s++; continue; } int e = s; while (e <= n && !taken[e]) e++; Fill(r, hand, s, e - 1); s = e; }
                }
            }
        }
        // A free piece of kerb between two trees, lamps or corners.
        void Fill(OpenMap.Road r, int hand, float from, float to)
        {
            float free = to - from, mid = (from + to) / 2, back = r.half + 2.35f; if (free < 2.4f) return; var road = Along(r, mid); float look = Turn(Right(road) * -hand);      // look: from the houses to the road
            if (free > 7.4f && dice.Next() < .62f)
            {
                const float One = 5.9f; int many = Math.Min(3, (int)((free - .8f) / One)); float half = many * One / 2, at = Mix(from + .4f + half, to - .4f - half, dice.Next()); bays.Add(new Bay { road = r.number, hand = hand, from = at - half, to = at + half });
                for (int k = 0; k < many; k++) { if (dice.Next() < .26f) continue; float s = at - half + (k + .5f) * One + dice.In(-.3f, .3f); var p = Kerb(r, s, hand * (r.half + Places.Bay + dice.In(-.08f, .1f))); var h = Along(r, s) * hand; Car(p, Turn(h) + (dice.Next() < .12f ? MathF.PI : 0) + dice.In(-.02f, .02f), dice.Next() < .07f ? Parked.Auto : -1); }
                if (at - half - from > 2.6f) Small(r, hand, at - half - 1.4f, back, look); if (to - at - half > 2.6f) Small(r, hand, at + half + 1.4f, back, look); return;
            }
            // Else somewhere to sit down.
            if (free > 6) { Bench(Kerb(r, mid, hand * back), look, .45f); Put(Fit.Bin, Kerb(r, mid + 1.6f, hand * back), 0, .3f, 0, 1); if (free > 9) for (int e = -1; e < 2; e += 2) Put(Fit.Planter, Kerb(r, mid + e * 3.6f, hand * back), look, 1, .4f, .6f); } else Small(r, hand, mid, back, look);
        }
        void Small(OpenMap.Road r, int hand, float s, float back, float look)
        {
            float luck = dice.Next(); if (luck < .28f) Put(Fit.Hydrant, Kerb(r, s, hand * (r.half + .75f)), look, .2f, 0, .8f); else if (luck < .55f) Put(Fit.Bin, Kerb(r, s, hand * back), 0, .3f, 0, 1); else if (luck < .85f) Put(Fit.Planter, Kerb(r, s, hand * back), look, 1, .4f, .6f); else for (int k = -1; k < 2; k++) Put(Fit.Bollard, Kerb(r, s + k * 1.1f, hand * (r.half + .6f)), 0, .1f, 0, 1);
        }
        static float Mix(float a, float b, float t) => a + (b - a) * t;

        // --- Names of the streets at the corners ---------------------------------------------------------------------------------------------
        /// <summary>Which plate of the picture bears the name of this road; -1: none.</summary>
        public static int Plate(string road) => Array.IndexOf(new[] { "main", "port", "air", "hill", "oak", "lime", "rose", "elm", "king", "park" }, road);
        void Corners()
        {
            foreach (var j in map.joints)
            {
                var a = map.roads[j.a]; var b = map.roads[j.b]; if (a.kind != RoadKind.Street || b.kind != RoadKind.Street || Plate(a.name) < 0 || Plate(b.name) < 0 || map.Signals.At(map.joints.IndexOf(j)) != null) continue; bool done = false;
                // On the first corner where there is ground that belongs to no road.
                for (int k = 0; k < 4 && !done; k++)
                {
                    int e = k % 2 * 2 - 1, h = k / 2 * 2 - 1; if (j.rowA + e * 6 < 0 || j.rowA + e * 6 >= a.n) continue; var p = a.At(j.rowA + e * (int)MathF.Ceiling((b.half + 1.5f) / 2), h * (a.half + 1.2f)); if (Tar(p, .7f) || Near(p, .6f) || map.OnPad(p.X, p.Z, out _) > 0) continue;
                    Put(Fit.Plates, Ground(p.X, p.Z, p.Y + 1), Turn(a.Ahead(j.rowA)), .07f, 0, 3.2f, Plate(a.name), Plate(b.name)); done = true;
                }
            }
        }
        bool Tar(Vector3 p, float more) { Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(p.X, p.Z, s); for (int i = 0; i < k; i++) if (s[i].Paved && s[i].away < s[i].half + more) return true; return false; }

        // --- Boards beside the roads -------------------------------------------------------------------------------------------------------------
        void Boards()
        {
            int shown = 0; foreach (var r in map.roads)
            {
                if (r.kind != RoadKind.Street) continue; int last = -99; for (int i = 20; i < r.n - 20; i += 4)
                {
                    if (i - last < 52) continue; int hand = (i / 4 + r.number) % 3 == 0 ? -1 : 1; bool pave = (r.flags[i] & OpenMap.Pave) != 0; float off = r.half + (pave ? 8.2f : 6.5f); var p = r.At(i, hand * off); if (map.Free(p.X, p.Z) < (pave ? 3.4f : 1.8f) || Math.Abs(r.bend[i]) > 1 / 120f) continue;
                    // Even ground at the height of the road, nothing before it for those who come.
                    var h = r.Ahead(i) * hand; var o = Right(h); float y = map.Height(p.X, p.Z), lo = y, hi = y; for (int e = -1; e < 2; e += 2) { float q = map.Height(p.X + o.X * e * 3.6f, p.Z + o.Z * e * 3.6f); lo = Math.Min(lo, q); hi = Math.Max(hi, q); } if (hi - lo > 1.3f || Math.Abs(y - r.y[i]) > 1.6f || map.Water(p.X, p.Z) > y - .5f) continue;
                    bool hidden = Near(p, 4); foreach (var t in trees) { float dx = t.x - p.X, dz = t.z - p.Z, f = dx * h.X + dz * h.Z, s = dx * o.X + dz * o.Z; if (f < 3 && f > -30 && Math.Abs(s + f * .16f) < 5.5f) { hidden = true; break; } } foreach (var q in map.houses) { float dx = q.x - p.X, dz = q.z - p.Z; if (dx * dx + dz * dz < 17 * 17) hidden = true; } if (hidden) continue;
                    p.Y = y; var turned = Vector3.Normalize(-h - o * .22f); Put(Fit.Board, p, Turn(turned), 2.9f, .16f, 6, shown * 5 % 16); last = i; shown++;
                }
            }
        }
    }
}
