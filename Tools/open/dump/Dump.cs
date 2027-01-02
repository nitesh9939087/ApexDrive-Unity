using System; using System.Collections.Generic; using System.IO; using System.Numerics; using System.Runtime.InteropServices; using System.Text;
namespace ApexDrive
{
    /// <summary>Makes the shapes of the open world round a place for see.py, with the C# of the game.   dump OPEN.bytes X Z OUT [reach]        dump OPEN.bytes ask X Z ...: heights</summary>
    static class Dump
    {
        static readonly List<string> heads = new List<string>(); static readonly MemoryStream data = new MemoryStream(); static readonly Dictionary<string, int> sums = new Dictionary<string, int>();
        const string p = "[[\"Position\",\"Float32\",3],", n = "[\"Normal\",\"SNorm8\",4],", c = "[\"Color\",\"UNorm8\",4],", land = p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"UNorm8\",4]]";
        static void Put<T>(string name, Shape<T> q, string kinds) where T : struct
        {
            if (q.m == 0) return; long at = data.Length; var v = MemoryMarshal.AsBytes(q.v.AsSpan(0, q.n)); int stride = v.Length / q.n; data.Write(v); long ia = data.Length; data.Write(MemoryMarshal.AsBytes(q.t.AsSpan(0, q.m))); while (data.Length % 4 != 0) data.WriteByte(0); var m = (q.lo + q.hi) / 2; var s = q.hi - q.lo; string k = name.Split(' ')[0]; sums[k] = (sums.TryGetValue(k, out int z) ? z : 0) + q.m / 3;
            heads.Add($"{{\"name\":\"{name}\",\"vertices\":{q.n},\"attributes\":{kinds},\"stride\":{stride},\"at\":{at},\"indices\":{q.m},\"wide\":false,\"indexAt\":{ia},\"center\":[{m.X},{m.Y},{m.Z}],\"size\":[{s.X},{s.Y},{s.Z}]}}");
        }
        static void All(string id, Stretch st)
        {
            Put("road " + id, st.road, p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4],[\"TexCoord2\",\"UNorm8\",4]]"); Put("marks " + id, st.marks, p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4],[\"TexCoord2\",\"Float32\",4]]");
            Put("ground v" + id, st.ground, land); Put("side " + id, st.side, land); Put("signs " + id, st.signs, land); Put("town " + id, st.town, land); Put("plants " + id, st.plants, p + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4]]"); Put("neon " + id, st.neon, land); Put("den " + id, st.den, p + n + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"UNorm8\",4],[\"TexCoord2\",\"Float32\",2]]");
        }
        static void Main(string[] a)
        {
            var map = new OpenMap(File.ReadAllBytes(a[0])); float F(int i) => float.Parse(a[i]); if (a[1] == "map")
            {
                // The world from above as numbers, for map.py: height, kind of ground, water, wood; then the roads, places and houses as text.
                int size = int.Parse(a[3]); float half = F(4); using var f = new BinaryWriter(File.Create(a[2])); for (int j = 0; j < size; j++) for (int i = 0; i < size; i++) { float mx = (i + .5f) / size * 2 * half - half, mz = (j + .5f) / size * 2 * half - half; bool there = Math.Abs(mx) < OpenMap.Half && Math.Abs(mz) < OpenMap.Half; float y = there ? map.Land(mx, mz) : -9, wet = there ? map.Water(mx, mz) : 0; f.Write(y); f.Write((byte)(there ? (int)map.At(mx, mz) : 0)); f.Write((byte)(wet > y ? 1 : 0)); f.Write((byte)(there ? map.Wood(mx, mz) * 255 : 0)); f.Write((byte)0); }
                using var t = File.CreateText(a[2] + ".txt"); foreach (var r in map.roads) { t.WriteLine($"road {r.name} {r.kind} {(r.closed ? 1 : 0)} {r.half} {r.n}"); for (int i = 0; i < r.n; i++) t.WriteLine($"{r.x[i]} {r.z[i]} {r.y[i]} {r.flags[i]} {r.den[i]}"); } foreach (var o in map.pads) t.WriteLine($"pad {o.name} {o.x} {o.z} {o.a} {o.b}"); foreach (var o in map.houses) t.WriteLine($"house {o.x} {o.z} {o.way} {o.wide} {o.deep} {o.kind}"); foreach (var o in map.pits) t.WriteLine($"pit {o.x} {o.z} {o.a} {o.b} {o.turn}"); for (int i = 0; i < map.rx.Length; i++) t.WriteLine($"river {map.rx[i]} {map.rz[i]} {map.rw[i]}"); return;
            }
            if (a[1] == "ask") { for (int i = 2; i + 1 < a.Length; i += 2) { float ax = F(i), az = F(i + 1); map.Ground(ax, az, float.MaxValue, out float ay, out var an); Console.WriteLine($"{ax} {az} {ay} {an.X} {an.Y} {an.Z} {map.On(ax, az, ay)} {map.Deep(ax, az, ay)}"); } return; }
            float x = F(1), z = F(2), reach = a.Length > 4 ? F(4) : 1200; string file = a[3]; var w = System.Diagnostics.Stopwatch.StartNew(); var l = new OpenLand(map); var g = new Shape<LandV>(); var s = new Shape<SeaV>(); var st = new Stretch(); float Far(float mx, float mz, float half) => MathF.Sqrt(MathF.Pow(Math.Max(0, Math.Abs(mx - x) - half), 2) + MathF.Pow(Math.Max(0, Math.Abs(mz - z) - half), 2));
            for (int cz = 0; cz < 16; cz++) for (int cx = 0; cx < 16; cx++) { float d = Far(cx * 128 - 960, cz * 128 - 960, 64); if (d > reach * 1.6f) continue; int step = d < 96 ? 2 : d < 260 ? 4 : d < 620 ? 8 : 16; l.Square(cx, cz, step, g); Put($"ground s{cx},{cz}", g, land); if (d < Math.Min(reach, 700)) { st.Grow(map, cx, cz); All($"g{cx},{cz}", st); } }
            Console.WriteLine($"land {w.ElapsedMilliseconds} ms"); foreach (var r in map.roads) for (int i = 0; i < r.n - 1; i += 64) { int q = r.Wrap(i + 32); float d = Far(r.x[q], r.z[q], 64); if (d > reach) continue; if (r.Paved) { st.BuildOpen(map, r, i); All($"r{r.number},{i}", st); } else { l.Trail(r, i, d < 90 ? .5f : 2, g); Put($"ground t{r.number},{i}", g, land); } }
            int k = 0; foreach (var o in map.pits) if (Far(o.x, o.z, 20) < 250) { l.Pit(o, g); Put("ground p" + k++, g, land); } foreach (var o in map.pads) if (Far(o.x, o.z, o.a) < reach) { st.Place(map, o); Put("flat " + k, st.ground, land); st.ground.Clear(); All("a" + k++, st); } for (int cz = 0; cz < 8; cz++) for (int cx = 0; cx < 8; cx++) if (Far(cx * 256 - 896, cz * 256 - 896, 128) < reach) { st.Stand(map, cx, cz); All($"h{cx},{cz}", st); }
            l.Beyond(g); Put("ground beyond", g, land); l.Sea(s); Put("sea 0", s, p + "[\"TexCoord0\",\"Float32\",4]]"); for (int i = 0; i < map.rx.Length - 1; i += 64) { l.River(i, i + 64, s); Put("sea r" + i, s, p + "[\"TexCoord0\",\"Float32\",4]]"); }
            Console.WriteLine($"all {w.ElapsedMilliseconds} ms, triangles " + string.Join(", ", System.Linq.Enumerable.Select(sums, q => q.Key + " " + q.Value))); string head = "{\"meshes\":[" + string.Join(",", heads) + "]}"; while (Encoding.UTF8.GetByteCount(head) % 4 != 0) head += " "; using (var f = File.Create(file + ".apx")) { f.Write(Encoding.ASCII.GetBytes("APX1")); f.Write(BitConverter.GetBytes(Encoding.UTF8.GetByteCount(head))); f.Write(Encoding.UTF8.GetBytes(head)); data.WriteTo(f); }
            File.WriteAllBytes(file + ".lane", MemoryMarshal.AsBytes(Stretch.OpenLane(map).AsSpan()).ToArray());
        }
    }
}
