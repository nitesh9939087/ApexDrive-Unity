// Makes everyday cars with the builders of Car Studio by unitycoder.com and writes them to cars.bin.gz, which ../vehicles.py puts into Traffic.apx.
//   dotnet run -c Release -p:Studio=CLONE_OF/com.unitycoder.carstudio/Packages/com.unitycoder.carstudio/Runtime -- cars.bin.gz
// Car Studio: https://github.com/unitycoder/com.unitycoder.carstudio, copyright (c) 2026 unitycoder.com, VibeLicense 1.0 (Licences/CarStudio.txt).
using System; using System.IO; using System.Collections.Generic; using UnityEngine; using UnityCoder.CarStudio;
static class Export
{
    static void Main(string[] a)
    {
        using var w = new BinaryWriter(new System.IO.Compression.GZipStream(File.Create(a[0]), System.IO.Compression.CompressionLevel.SmallestSize)); var all = new List<(string, VehicleDefinition)>(); void Add(string id, VehicleType t, Action<VehicleDefinition> more = null) { var d = VehicleDefinition.CreateDefault(t); d.mirrors = true; more?.Invoke(d); all.Add((id, d)); }
        Add("sedan", VehicleType.Sedan, d => { d.length = 4.62f; d.spokeCount = 7; d.planRounding = .55f; }); Add("hatch", VehicleType.Hatchback, d => { d.blackBumpers = true; d.spokeCount = 6; }); Add("suv", VehicleType.SUV, d => { d.spareWheel = false; d.rimStyle = RimStyle.Spokes; d.rimColor = new Color(.6f, .6f, .62f); d.sideSkirts = true; });
        Add("sport", VehicleType.SportsCar, d => { d.sideSkirts = true; d.dualExhaust = true; d.spokeCount = 10; }); Add("pickup", VehicleType.Pickup, d => { d.variant = 1; d.cabinLength = .42f; d.cabinPosition = .56f; d.length = 5.5f; d.bullBar = true; }); Add("mover", VehicleType.Van, d => d.variant = 1); Add("box", VehicleType.BoxTruck);
        w.Write(all.Count * 2); foreach (var (id, d) in all) foreach (bool low in new[] { false, true })
        {
            d.lowPoly = low; var r = VehicleBuilder.Build(d); w.Write(id + (low ? " far" : " near")); w.Write(d.length); w.Write(d.width); w.Write(d.height); w.Write(r.wheels.Count); foreach (var q in r.wheels) { w.Write(q.position.x); w.Write(q.position.y); w.Write(q.position.z); w.Write(q.radius); }
            var parts = new List<(int, MeshBuilder, Vector3, bool)> { (-1, r.body, Vector3.zero, false) }; for (int i = 0; i < r.wheels.Count; i++) { var b = new MeshBuilder { lowPoly = low }; WheelMesh.Build(b, r.wheels[i], low ? 16 : 18); parts.Add((i, b, r.wheels[i].position, r.wheels[i].left)); } w.Write(parts.Count); int sum = 0;
            foreach (var (wheel, b, at, left) in parts)
            {
                var m = b.ToMesh(id, out var slots); w.Write(wheel); w.Write(m.v.Count); for (int i = 0; i < m.v.Count; i++) { var p = m.v[i]; var n = m.n[i]; if (left) { p = new Vector3(-p.x, p.y, -p.z); n = new Vector3(-n.x, n.y, -n.z); } p += at; foreach (var f in new[] { p.x, p.y, p.z, n.x, n.y, n.z }) w.Write(f); }
                w.Write(slots.Length); for (int s = 0; s < slots.Length; s++) { w.Write((int)slots[s]); w.Write(m.t[s].Count); foreach (int i in m.t[s]) w.Write(i); sum += m.t[s].Count / 3; }
            }
            Console.WriteLine($"{id,-7}{(low ? "far " : "near")} {sum,6} triangles  {d.length:0.00} x {d.width:0.00} x {d.height:0.00}  lamps {r.headlights.Count}  wheels " + string.Join(" ", r.wheels.ConvertAll(q => $"({q.position.x:0.00} {q.position.y:0.00} {q.position.z:0.00} r{q.radius:0.00})")));
        }
    }
}
