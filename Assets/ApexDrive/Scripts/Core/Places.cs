using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What one can do at a place of the town. New kinds go to the end.</summary>
    public enum PlaceKind : byte { Fuel, Garage, Dealer, Police, Hospital, Bank, Cafe, Clothes, Bus, Cargo, Home, Shop, Yard }

    /// <summary>A place where something can be done: bought, filled up, repaired, begun.</summary>
    public sealed class Place
    {
        public PlaceKind kind; public string id, name;
        /// <summary>Where one stands on foot: before the door, or beside the pumps.</summary>
        public Vector3 door;
        /// <summary>Where a car stops for it, and the half sizes of that piece of ground.</summary>
        public Vector3 spot; public float a = 7, b = 7;
        /// <summary>The way out of the door, and the way of a car that stands there, radians from north.</summary>
        public float way, spotWay;
        /// <summary>The number of its house in OpenMap.houses, or -1: then it is a flat place of its own.</summary>
        public int house = -1;
        /// <summary>The bay at the kerb before its door: road, row of its middle and side of the road (1: right of the way of the rows). road -1: there is none.</summary>
        public int road = -1, row, hand;
        public bool InSpot(Vector3 p) => Math.Abs(p.X - spot.X) < a && Math.Abs(p.Z - spot.Z) < b;
        public bool AtDoor(Vector3 p, float reach = 3) => (p.X - door.X) * (p.X - door.X) + (p.Z - door.Z) * (p.Z - door.Z) < reach * reach;
    }

    /// <summary>A place where the bus stops. The stops follow each other on one loop: town, plaza, coast, airport.</summary>
    public sealed class Stop
    {
        public int number, road, row, hand; public string name;
        /// <summary>Where the middle of the bus stands, in its lane at the kerb, and the way it goes; where people wait for it, and the way they look.</summary>
        public Vector3 place, ahead, wait; public float way, waitWay;
    }

    /// <summary>
    /// All places of the open world where something can be done, worked out from the map: always the same ones, for every phone and for the server.
    /// Everybody else asks here where the police, the hospital or the next pump is, and nobody writes such a place down a second time.
    /// </summary>
    public sealed class Places
    {
        public readonly OpenMap map; public readonly List<Place> all = new List<Place>(); public readonly List<Stop> stops = new List<Stop>();
        /// <summary>The houses that wear the front of a place (Core/TownShapes.cs), by their numbers in OpenMap.houses.</summary>
        public readonly Dictionary<int, Place> fronts = new Dictionary<int, Place>();
        /// <summary>From the kerb to the middle of a car that stands in a bay, and half a bay before a door, metres.</summary>
        public const float Bay = 1.25f, HalfBay = 6.6f;

        // --- What the town has beyond World/open.bytes ----------------------------------------------------------------------------
        /// <summary>Puts new flat places and houses into the map while it is read, before anything is worked out from its lists.</summary>
        public static void Lay(OpenMap m)
        {
            // Apex Motors: a yard beside the airport road with a hall of glass at its back.
            m.pads.Add(new OpenMap.Pad { name = "dealer", x = -42, z = -399.5f, a = 31, b = 14.5f, y = 10.15f });
            m.houses.Add(new OpenMap.House { x = -42, z = -391, way = 0, wide = 17, deep = 5.5f, floors = 1, kind = 8 });
            // Fuel: on the apron, in the beach park and in a corner of the drift pad, away from the circles and the ramp.
            m.houses.Add(new OpenMap.House { x = -52, z = -457, way = 0, wide = 11, deep = 6.5f, floors = 1, kind = 7 });
            m.houses.Add(new OpenMap.House { x = -742, z = -285, way = 0, wide = 11, deep = 6.5f, floors = 1, kind = 7 });
            m.houses.Add(new OpenMap.House { x = 632, z = -506, way = 0, wide = 11, deep = 6.5f, floors = 1, kind = 7 });
            // Houses whose height should fit to what they are now.
            void Floors(float x, float z, int floors) { int i = Nearest(m, x, z); if (i < 0) return; var h = m.houses[i]; h.floors = floors; h.kind = 0; m.houses[i] = h; }
            Floors(60, -194, 2); Floors(-42, -334, 4); Floors(24, -225, 3);
        }
        static int Nearest(OpenMap m, float x, float z)
        {
            int best = -1; float least = 60 * 60; for (int i = 0; i < m.houses.Count; i++) { var h = m.houses[i]; if (h.kind > 4) continue; float d = (h.x - x) * (h.x - x) + (h.z - z) * (h.z - z); if (d < least) { least = d; best = i; } } return best;
        }

        public Places(OpenMap map)
        {
            this.map = map;
            // Houses of the town that get a task: the one whose middle is nearest to these metres.
            InHouse(PlaceKind.Police, "police", "POLICE STATION", 60, -194); InHouse(PlaceKind.Hospital, "hospital", "HOSPITAL", -42, -334); OnGround(PlaceKind.Dealer, "dealer", "CAR DEALER", -42, -410, 9, 6, 90); InHouse(PlaceKind.Bank, "bank", "BANK", 24, -225);
            InHouse(PlaceKind.Cafe, "cafe", "BURGER CORNER", -72, -255); InHouse(PlaceKind.Cafe, "cafe2", "COAST CAFE", -464, -97); InHouse(PlaceKind.Clothes, "clothes", "ROSE STYLE", -40, -255);
            // Pumps: beside the plaza, at the airport, at the beach and at the drift pad.
            OnGround(PlaceKind.Fuel, "fuel", "PLAZA FUEL", 34, -74, 12, 9, 0); OnGround(PlaceKind.Fuel, "fuel2", "AIRPORT FUEL", -52, -457, 12, 9, 0); OnGround(PlaceKind.Fuel, "fuel3", "BEACH FUEL", -742, -285, 12, 9, 0); OnGround(PlaceKind.Fuel, "fuel4", "QUARRY FUEL", 632, -506, 12, 9, 0);
            OnGround(PlaceKind.Garage, "garage", "GARAGE", -141, -288.5f, 21, 14.7f, 0); OnGround(PlaceKind.Bus, "bus", "BUS DEPOT", -120, -505, 20, 14, 90); OnGround(PlaceKind.Cargo, "cargo", "CARGO YARD", -220, -505, 24, 14, 90);
            // Who buys a car goes to the door of the hall; the house behind the yard of the garage is its workshop.
            var hall = Of("dealer"); for (int i = 0; i < map.houses.Count; i++) if (map.houses[i].kind == 8) { hall.house = i; hall.door = Door(map, map.houses[i]); hall.way = MathF.PI; fronts[i] = hall; } int shop = Nearest(map, -141, -310.7f); if (shop >= 0) fronts[shop] = Of("garage");
            Stops();
        }

        /// <summary>Three metres before the front of a house.</summary>
        public static Vector3 Door(OpenMap map, in OpenMap.House h) { float x = h.x - MathF.Sin(h.way) * (h.deep + 1.3f), z = h.z - MathF.Cos(h.way) * (h.deep + 1.3f); return new Vector3(x, map.Height(x, z), z); }

        void InHouse(PlaceKind kind, string id, string name, float x, float z)
        {
            int best = Nearest(map, x, z); if (best < 0) return; var q = map.houses[best]; var door = Door(map, q); var p = new Place { kind = kind, id = id, name = name, house = best, door = door, way = q.way + MathF.PI, spot = door, a = 7, b = 7 };
            // A car stops in the bay before it, so that the others get past.
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(door.X, door.Z, s); float near = 1e9f; for (int i = 0; i < k; i++)
            {
                if (!s[i].Paved || s[i].away > near) continue; near = s[i].away; var r = map.roads[s[i].road]; int side = s[i].side < 0 ? -1 : 1, row = Clear(r, s[i].row, side); p.road = r.number; p.row = row; p.hand = side;
                p.spot = r.At(row, side * (r.half + Bay)); var h = r.Ahead(row) * side; p.spotWay = MathF.Atan2(h.X, h.Z);
            }
            fronts[best] = p; all.Add(p);
        }
        /// <summary>Is there a lamp beside this row? The same places as in Stretch.OpenFurniture.</summary>
        public static bool LampAt(OpenMap.Road r, int row, int hand) => (r.flags[r.Wrap(row)] & OpenMap.Lamps) != 0 && (r.closed ? row : row + 320) % 60 == (hand < 0 ? 15 : 45);
        // The row nearest to this one where a bay has room between the lamps and the corners.
        int Clear(OpenMap.Road r, int row, int hand)
        {
            for (int k = 0; k < 13; k++)
            {
                int i = row + (k % 2 == 0 ? k / 2 : -(k + 1) / 2); if (i < 6 || i > r.n - 7) continue; bool good = true; for (int e = -4; e <= 4; e++) if (LampAt(r, i + e, hand)) good = false;
                foreach (var j in map.joints) { int at = j.a == r.number ? j.rowA : j.b == r.number ? j.rowB : -99; if (at < -9) continue; var o = map.roads[j.a == r.number ? j.b : j.a]; if (o.Paved && Math.Abs(at - i) * 2 < o.half + 7.5f + HalfBay) good = false; }
                if (good) return i;
            }
            return row;
        }
        void OnGround(PlaceKind kind, string id, string name, float x, float z, float a, float b, float way) { var at = new Vector3(x, map.Height(x, z), z); way *= MathF.PI / 180; all.Add(new Place { kind = kind, id = id, name = name, door = at, spot = at, a = a, b = b, way = way, spotWay = way }); }

        // --- The bus ----------------------------------------------------------------------------------------------------------------
        void Stops()
        {
            // dir: the way of the bus along the rows of the road; it stops at its right.
            void Add(string name, string road, float x, float z, int dir)
            {
                OpenMap.Road r = null; foreach (var q in map.roads) if (q.name == road) r = q; if (r == null) return; int row = 0; float least = 1e9f; for (int i = 0; i < r.n; i++) { float d = (r.x[i] - x) * (r.x[i] - x) + (r.z[i] - z) * (r.z[i] - z); if (d < least) { least = d; row = i; } }
                var s = new Stop { number = stops.Count, name = name, road = r.number, row = row, hand = dir, ahead = r.Ahead(row) * dir, place = r.At(row, dir * (r.half - 1.55f)) }; s.way = MathF.Atan2(s.ahead.X, s.ahead.Z);
                var w = r.At(row, dir * (r.half + 2.1f)); s.wait = new Vector3(w.X, map.Height(w.X, w.Z, w.Y + 1), w.Z); s.waitWay = MathF.Atan2(-s.ahead.Z, s.ahead.X); stops.Add(s);
            }
            Add("AIRPORT", "air", -125, -427, 1); Add("ROSE AVENUE", "rose", 9, -388, -1); Add("HOSPITAL", "park", -66, -350, -1); Add("KING STREET", "lime", -90, -240, -1); Add("POLICE", "elm", 32, -178, 1);
            Add("MEET PLAZA", "main", -36, -38, -1); Add("OAK AVENUE", "main", -152, -56, -1); Add("COAST CAFE", "main", -470, -68, -1); Add("BEACH", "main", -770, -58, 1); Add("RIVER BRIDGE", "air", -441, -262, 1);
        }
        public Stop NearestStop(Vector3 from) { Stop best = null; float least = float.MaxValue; foreach (var s in stops) { float d = (s.place - from).LengthSquared(); if (d < least) { least = d; best = s; } } return best; }

        /// <summary>Is this piece of pavement kept free for a bay before a door or for a bus stop? No tree grows there.</summary>
        public bool Kept(float x, float z)
        {
            foreach (var p in all) { if (p.road < 0) continue; float dx = p.spot.X - x, dz = p.spot.Z - z; if (dx * dx + dz * dz < (HalfBay + 2) * (HalfBay + 2)) return true; } foreach (var s in stops) { float dx = s.wait.X - x, dz = s.wait.Z - z; if (dx * dx + dz * dz < 36) return true; } return false;
        }

        public Place Of(string id) { foreach (var p in all) if (p.id == id) return p; return null; }
        public Place First(PlaceKind kind) { foreach (var p in all) if (p.kind == kind) return p; return null; }
        /// <summary>The nearest place of this kind.</summary>
        public Place Nearest(PlaceKind kind, Vector3 from) { Place best = null; float least = float.MaxValue; foreach (var p in all) { if (p.kind != kind) continue; float d = (p.spot - from).LengthSquared(); if (d < least) { least = d; best = p; } } return best; }
    }
}
