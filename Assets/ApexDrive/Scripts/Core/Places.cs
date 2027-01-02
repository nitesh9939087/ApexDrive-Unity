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
        public bool InSpot(Vector3 p) => Math.Abs(p.X - spot.X) < a && Math.Abs(p.Z - spot.Z) < b;
        public bool AtDoor(Vector3 p, float reach = 3) => (p.X - door.X) * (p.X - door.X) + (p.Z - door.Z) * (p.Z - door.Z) < reach * reach;
    }

    /// <summary>
    /// All places of the open world where something can be done, worked out from the map: always the same ones, for every phone and for the server.
    /// Everybody else asks here where the police, the hospital or the next pump is, and nobody writes such a place down a second time.
    /// </summary>
    public sealed class Places
    {
        public readonly OpenMap map; public readonly List<Place> all = new List<Place>();

        public Places(OpenMap map)
        {
            this.map = map;
            // Houses of the town that get a task: the one whose middle is nearest to these metres.
            InHouse(PlaceKind.Police, "police", "POLICE STATION", 60, -194); InHouse(PlaceKind.Hospital, "hospital", "HOSPITAL", -42, -334);
            InHouse(PlaceKind.Dealer, "dealer", "CAR DEALER", 24, -143); InHouse(PlaceKind.Bank, "bank", "BANK", 24, -225);
            InHouse(PlaceKind.Cafe, "cafe", "BURGER CORNER", -74, -222); InHouse(PlaceKind.Cafe, "cafe2", "COAST CAFE", -464, -97); InHouse(PlaceKind.Clothes, "clothes", "ROSE STYLE", -40, -255);
            // Pumps: beside the plaza, at the airport, at the beach and at the drift pad.
            OnGround(PlaceKind.Fuel, "fuel", "PLAZA FUEL", 34, -74, 12, 9, 0); OnGround(PlaceKind.Fuel, "fuel2", "AIRPORT FUEL", -290, -500, 9, 9, 90); OnGround(PlaceKind.Fuel, "fuel3", "BEACH FUEL", -742, -285, 9, 9, 0); OnGround(PlaceKind.Fuel, "fuel4", "QUARRY FUEL", 490, -515, 9, 9, 0);
            OnGround(PlaceKind.Garage, "garage", "GARAGE", -141, -288.5f, 21, 14.7f, 0); OnGround(PlaceKind.Bus, "bus", "BUS DEPOT", -120, -505, 20, 14, 90); OnGround(PlaceKind.Cargo, "cargo", "CARGO YARD", -220, -505, 24, 14, 90);
        }

        /// <summary>Three metres before the front of a house.</summary>
        public static Vector3 Door(OpenMap map, in OpenMap.House h) { float x = h.x - MathF.Sin(h.way) * (h.deep + 1.3f), z = h.z - MathF.Cos(h.way) * (h.deep + 1.3f); return new Vector3(x, map.Height(x, z), z); }

        void InHouse(PlaceKind kind, string id, string name, float x, float z)
        {
            int best = -1; float least = 60 * 60; for (int i = 0; i < map.houses.Count; i++) { var h = map.houses[i]; if (h.kind > 4) continue; float d = (h.x - x) * (h.x - x) + (h.z - z) * (h.z - z); if (d < least) { least = d; best = i; } }
            if (best < 0) return; var q = map.houses[best]; var door = Door(map, q); var p = new Place { kind = kind, id = id, name = name, house = best, door = door, way = q.way + MathF.PI, spot = door };
            // A car stops at the kerb before it.
            Span<OpenMap.Spot> s = stackalloc OpenMap.Spot[6]; int k = map.Near(door.X, door.Z, s); float near = 1e9f; for (int i = 0; i < k; i++) { if (!s[i].Paved || s[i].away > near) continue; near = s[i].away; var r = map.roads[s[i].road]; int side = s[i].side < 0 ? -1 : 1; p.spot = r.At(s[i].row, side * (r.half - 1.6f)); var h = r.Ahead(s[i].row) * side; p.spotWay = MathF.Atan2(h.X, h.Z); }
            p.a = p.b = 7; all.Add(p);
        }
        void OnGround(PlaceKind kind, string id, string name, float x, float z, float a, float b, float way) { var at = new Vector3(x, map.Height(x, z), z); way *= MathF.PI / 180; all.Add(new Place { kind = kind, id = id, name = name, door = at, spot = at, a = a, b = b, way = way, spotWay = way }); }

        public Place Of(string id) { foreach (var p in all) if (p.id == id) return p; return null; }
        public Place First(PlaceKind kind) { foreach (var p in all) if (p.kind == kind) return p; return null; }
        /// <summary>The nearest place of this kind.</summary>
        public Place Nearest(PlaceKind kind, Vector3 from) { Place best = null; float least = float.MaxValue; foreach (var p in all) { if (p.kind != kind) continue; float d = (p.spot - from).LengthSquared(); if (d < least) { least = d; best = p; } } return best; }
    }
}
