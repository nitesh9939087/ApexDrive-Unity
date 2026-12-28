using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Numerics; using System.Runtime.InteropServices; using System.Text;
namespace ApexDrive
{
    /// <summary>Lays the endless road up to a place and writes the shapes round it for see.py.   dump SEED COUNTRY METRES OUT ONEWAY REACH</summary>
    static class Dump
    {
        static readonly List<string> heads = new List<string>(); static readonly MemoryStream data = new MemoryStream();
        static void Put<T>(string name, Shape<T> q, string kinds) where T : struct
        {
            if (q.m == 0) return; long at = data.Length; var v = MemoryMarshal.AsBytes(q.v.AsSpan(0, q.n)); int stride = v.Length / q.n; data.Write(v); long ia = data.Length; data.Write(MemoryMarshal.AsBytes(q.t.AsSpan(0, q.m))); while (data.Length % 4 != 0) data.WriteByte(0); var c = (q.lo + q.hi) / 2; var s = q.hi - q.lo;
            heads.Add($"{{\"name\":\"{name}\",\"vertices\":{q.n},\"attributes\":{kinds},\"stride\":{stride},\"at\":{at},\"indices\":{q.m},\"wide\":false,\"indexAt\":{ia},\"center\":[{c.X},{c.Y},{c.Z}],\"size\":[{s.X},{s.Y},{s.Z}]}}");
        }
        static void Main(string[] a)
        {
            int seed = int.Parse(a[0]); float metres = float.Parse(a[2]); string file = a[3]; bool one = a[4] == "1"; int reach = int.Parse(a[5]); Directory.CreateDirectory(Path.GetDirectoryName(file)); var r = new EndlessRoad(seed, (Country)int.Parse(a[1])); int row = (int)(metres / 2), k0 = Math.Max(0, row / 64 - 1), k1 = (row + reach / 2) / 64; var lane = new LaneMap(); int most = 0;
            for (int k = 0; k <= k1; k++) { r.Lay(k * 64 + 64 + Stretch.Ahead + 2); if (k < k0) continue; var st = new Stretch(); var w = System.Diagnostics.Stopwatch.StartNew(); st.Build(r, k * 64, one); w.Stop(); lane.Put(r, k * 64); int sum = 0;
                void P<T>(string n, Shape<T> q, string kinds) where T : struct { Put(n + " " + k, q, kinds); sum += q.m / 3; }
                const string p = "[[\"Position\",\"Float32\",3],", n = "[\"Normal\",\"SNorm8\",4],", c = "[\"Color\",\"UNorm8\",4],", land = p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"UNorm8\",4]]";
                P("road", st.road, p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4],[\"TexCoord2\",\"UNorm8\",4]]"); P("marks", st.marks, p + n + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4],[\"TexCoord2\",\"Float32\",4]]");
                P("ground", st.ground, land); P("side", st.side, land); P("signs", st.signs, land); P("town", st.town, land); P("plants", st.plants, p + c + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"Float32\",4]]"); P("neon", st.neon, land); P("sea", st.sea, p + "[\"TexCoord0\",\"Float32\",4]]"); P("den", st.den, p + n + "[\"TexCoord0\",\"Float32\",2],[\"TexCoord1\",\"UNorm8\",4],[\"TexCoord2\",\"Float32\",2]]");
                most = Math.Max(most, sum); if (Environment.GetEnvironmentVariable("SAY") != null) Console.WriteLine($"{k} {st.country} {w.Elapsed.TotalMilliseconds:0.0} ms, triangles road {st.road.m / 3} marks {st.marks.m / 3} ground {st.ground.m / 3} side {st.side.m / 3} signs {st.signs.m / 3} town {st.town.m / 3} plants {st.plants.m / 3} sea {st.sea.m / 3} den {st.den.m / 3} neon {st.neon.m / 3} den {r.den[k * 64 % 1600]}"); }
            Console.WriteLine($"country {(Country)r.country[row % 1600]} bend {r.bend[row % 1600]:0.0000} tunnel {r.den[row % 1600]:0}  most triangles {most}");
            string head = "{\"meshes\":[" + string.Join(",", heads) + "]}"; while (Encoding.UTF8.GetByteCount(head) % 4 != 0) head += " "; using (var f = File.Create(file + ".apx")) { f.Write(Encoding.ASCII.GetBytes("APX1")); f.Write(BitConverter.GetBytes(Encoding.UTF8.GetByteCount(head))); f.Write(Encoding.UTF8.GetBytes(head)); data.WriteTo(f); }
            File.WriteAllBytes(file + ".lane", MemoryMarshal.AsBytes(lane.half.AsSpan()).ToArray());
            using (var f = File.Create(file + ".circuit")) { f.Write(Encoding.ASCII.GetBytes("CIR1")); f.Write(BitConverter.GetBytes(1600)); f.Write(BitConverter.GetBytes(17)); f.Write(BitConverter.GetBytes(2f)); f.Write(BitConverter.GetBytes(0)); for (int i = 0; i < 1600; i++) { var v = new float[17]; v[0] = r.x[i]; v[1] = r.z[i]; v[2] = r.y[i]; v[3] = r.hx[i]; v[4] = r.hz[i]; v[5] = r.bank[i]; f.Write(MemoryMarshal.AsBytes(v.AsSpan())); } }
        }
    }
}
