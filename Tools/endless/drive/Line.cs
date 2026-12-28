using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Numerics; using System.Globalization;
namespace ApexDrive { static partial class T {
  static void Main(string[] a){ CultureInfo.CurrentCulture=CultureInfo.InvariantCulture; foreach(var k in a) typeof(T).GetMethod(k,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,null); }
  // The line: 60 roads of 60 km each. Never NaN, never too far, no bend too tight, does not cross itself within what is there.
  static void Line(){
    float far=0,near=1e9f,off=0,kmax=0,gmax=0,ymin=1e9f,ymax=-1e9f,least=1e9f,slow=1e9f; double vsum=0; long n=0; int cross=0; var hist=new Dictionary<string,int>(); var sw=System.Diagnostics.Stopwatch.StartNew();
    for(int seed=1;seed<=60;seed++){ var r=new EndlessRoad(seed); var pts=new List<Vector3>(); while(r.made<30000){ r.Lay(r.made+64); }
      var q=new EndlessRoad(seed); while(q.made<30000){ int f=q.made; q.Lay(f+64); for(int i=f;i<q.made;i++){ int j=i%1600; var p=new Vector3(q.x[j],q.y[j],q.z[j]); if(float.IsNaN(p.X+p.Y+p.Z)) throw new Exception("NaN "+i); pts.Add(p); float d=MathF.Sqrt(p.X*p.X+p.Z*p.Z); far=Math.Max(far,d); near=Math.Min(near,d); kmax=Math.Max(kmax,Math.Abs(q.bend[j])); ymin=Math.Min(ymin,p.Y); ymax=Math.Max(ymax,p.Y); if(i>0&&i-1>=0){ var o=pts[i-1]; gmax=Math.Max(gmax,Math.Abs(p.Y-o.Y)/2); } }
        for(int i=Math.Max(0,f-200);i<f;i++){ float v=q.ring.LineSpeed((i%1600)*2f); slow=Math.Min(slow,v); vsum+=v; n++; string key=((Country)q.country[i%1600]).ToString(); hist.TryGetValue(key,out int c); hist[key]=c+1; } }
      for(int i=0;i<pts.Count;i+=8) for(int j=i+60;j<Math.Min(pts.Count,i+1300);j+=8){ float dx=pts[i].X-pts[j].X,dz=pts[i].Z-pts[j].Z,d=MathF.Sqrt(dx*dx+dz*dz); if(j>i+150) least=Math.Min(least,d); if(d<60&&j>i+150)cross++; }
    }
    Console.WriteLine($"circle {near:0}..{far:0} m, tightest {1/kmax:0} m, steepest {gmax*100:0.0} %, height {ymin:0.0}..{ymax:0.0}, nearest other part {least:0} m ({cross}), slowest {slow*3.6f:0} km/h, mean {vsum/n*3.6:0}, {sw.ElapsedMilliseconds} ms"); foreach(var h in hist)Console.Write($"{h.Key} {h.Value*100/n}%  "); Console.WriteLine();
  }
  static void Map(){ var r=new EndlessRoad(7); using var w=new StreamWriter("map.csv"); while(r.made<20000){ int f=r.made; r.Lay(f+64); for(int i=f;i<r.made;i++){ int j=i%1600; w.WriteLine($"{r.x[j]},{r.y[j]},{r.z[j]},{r.bend[j]},{r.den[j]},{r.country[j]}"); } } }
}}
