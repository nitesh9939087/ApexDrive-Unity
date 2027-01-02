using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using ApexDrive.Tests;

namespace ApexDrive
{
    /// <summary>
    /// The open world on the bench: dotnet run -c Release -- open [all|CARS] [part]. Parts: go, turn, slide, ground, slope, hit, jump, town. The drives themselves stand in Server/Tests/OpenBench.cs, because the tests look at the same numbers.
    /// open time: what a step of the physics, of the streets and a way through the town cost the processor.
    /// </summary>
    static class Open
    {
        static readonly OpenMap.Cover[] Grounds = { OpenMap.Cover.Tar, OpenMap.Cover.Stones, OpenMap.Cover.Dirt, OpenMap.Cover.Grass, OpenMap.Cover.Sand, OpenMap.Cover.Mud, OpenMap.Cover.Rock };
        static string F(float v, string as_ = "0.0") => float.IsNaN(v) ? "-" : v.ToString(as_);

        public static void Say(string[] a)
        {
            if (a.Length > 1 && a[1] == "watch")
            {
                int n = 0; OpenBench.Watch = r => { if (n++ % 10 == 0) Console.WriteLine($"{r.time:0.0} at {r.place.X,6:0.0} {r.place.Y - r.map.Height(r.place.X, r.place.Z, r.place.Y + .5f),5:0.00} {r.place.Z,6:0.0} {r.KmH,4:0} km/h up {r.speed.Y,5:0.0} nose {MathF.Atan2(r.Ahead.X, r.Ahead.Z) * 57.3f,5:0.0} nod {MathF.Asin(r.Ahead.Y) * 57.3f,5:0.0} turn {r.sim.yawRate * 57.3f,5:0} slide {r.sim.slide * 57.3f,5:0.0} {(r.sim.airborne ? "air" : string.Concat(r.sim.wheels.Select(w => w.grounded ? "o" : ".")))} on {r.sim.wheels[0].surface} hit {r.sim.wallHit:0.0} belly {r.sim.bellyHit:0.0} thud {r.sim.thud:0.0} pen {r.sim.wheels[0].spring.compression:0.00}"); };
                if (a[3] == "country") { OpenBench.Drive(int.Parse(a[2]), OpenBench.Country, 1, 120); return; } if (a[3] == "town") { OpenBench.Drive(int.Parse(a[2]), OpenBench.Town, a.Length > 4 ? float.Parse(a[4]) : 1, 40); return; } OpenBench.Jump(int.Parse(a[2]), float.Parse(a[3]), int.Parse(a[4])); return;
            }
            if (a.Length > 1 && a[1] == "time") { Time(); return; }
            var cars = a.Length < 2 || a[1] == "three" ? new[] { 2, 13, 19 } : a[1] == "all" ? Enumerable.Range(0, Cars.All.Length).ToArray() : a[1].Split(',').Select(int.Parse).ToArray(); var part = a.Length > 2 ? a[2] : ""; bool P(string p) => part == "" || part == p;
            foreach (int car in cars)
            {
                string n = Cars.All[car].id.PadRight(9);
                if (P("go"))
                {
                    var p = OpenBench.Pull(car, OpenMap.Cover.Tar, new[] { 50f, 100, 150, 200 }); var r = OpenBench.Back(car); var w = OpenBench.Weight(car);
                    Console.WriteLine($"{n} go     0-50 {F(p[0])}  0-100 {F(p[1])}  0-150 {F(p[2])}  0-200 {F(p[3])} s   100-0 {F(OpenBench.Stop(car, OpenMap.Cover.Tar, 100))} m, 50-0 {F(OpenBench.Stop(car, OpenMap.Cover.Tar, 50))} m, wet {F(OpenBench.Stop(car, OpenMap.Cover.Tar, 100, 1))} m   gas off from 80: after 3 s {F(OpenBench.Coast(car, OpenMap.Cover.Tar, 80, 3), "0")} km/h   back {F(r.kmh, "0")} km/h, circle {F(r.radius)} m{(r.right ? "" : " WRONG WAY")}   leans {F(w.lean)}\u00b0, dives {F(w.dive)}\u00b0, squats {F(w.squat)}\u00b0");
                }
                if (P("turn"))
                {
                    Console.Write($"{n} circle"); foreach (var v in new[] { 15f, 30, 45, 60, 90, 130 }) { var c = OpenBench.Circle(car, v); Console.Write($"   {v:0}: {F(c.radius)} m {F(c.g, "0.00")} g slide {F(c.slide, "0")}{(c.shake > 3 ? " SHAKES " + F(c.shake, "0") : "")}"); } Console.WriteLine();
                    Console.Write($"{n} answer"); foreach (var v in new[] { 30f, 60, 100, 150 }) { var c = OpenBench.Answer(car, v); Console.Write($"   {v:0}: 50% {F(c.half, "0.00")} 90% {F(c.nearly, "0.00")} s, after {F(c.after)}\u00b0 over {F(c.over, "0")}"); } Console.WriteLine();
                    Console.Write($"{n} lane  "); foreach (var (v, h) in new[] { (60f, .25f), (100f, .25f), (100f, .5f), (150f, .25f) }) { var c = OpenBench.Lane(car, v, h); Console.Write($"   {v:0} tap {h:0.00}: {F(c.side)} m, calm {F(c.calm)} s, slide {F(c.slide)}"); } Console.WriteLine();
                }
                if (P("slide"))
                {
                    Console.Write($"{n} lever "); foreach (var v in new[] { 40f, 60, 100 }) { var c = OpenBench.Lever(car, v, 1.2f); var o = OpenBench.Out(car, v, .7f); Console.Write($"   {v:0}: {F(c.half, "0")}/{F(c.one, "0")}/{F(c.end, "0")}\u00b0 to {F(c.kmh, "0")} km/h in {F(c.way, "0")} m; gas: straight {F(o.straight)} s, over {F(o.over, "0")}\u00b0"); } Console.WriteLine();
                    Console.Write($"{n} drift "); foreach (var v in new[] { 50f, 80, 120 }) { var c = OpenBench.Drift(car, v); Console.Write($"   {v:0}: {F(c.slide, "0")}\u00b0 for {F(c.drifts)} of 3 s, {F(c.kmh, "0")} km/h, back {F(c.back)} s"); } Console.WriteLine();
                    Console.Write($"{n} catch "); foreach (var (v, d) in new[] { (60f, 25f), (100f, 25f), (100f, 50f), (140f, 25f) }) { var c = OpenBench.Catch(car, v, d); Console.Write($"   {v:0} aside {d:0}\u00b0: {F(c.straight)} s, over {F(c.over, "0")}\u00b0"); } Console.WriteLine();
                }
                if (P("ground")) foreach (var g in Grounds)
                {
                    var p = OpenBench.Pull(car, g, new[] { 50f, 100 }); var c = OpenBench.Circle(car, 50, g); var w = OpenBench.Circle(car, 90, g); var s = OpenBench.Rough(car, g, 60); var l = OpenBench.Lever(car, 60, 1, g);
                    Console.WriteLine($"{n} {g,-6} 0-50 {F(p[0])} 0-100 {F(p[1])} s, 80-0 {F(OpenBench.Stop(car, g, 80))} m, circle 50: {F(c.radius)} m {F(c.g, "0.00")} g slide {F(c.slide, "0")}, 90: {F(w.radius)} m {F(w.g, "0.00")} g slide {F(w.slide, "0")}; off gas 80, 3 s: {F(OpenBench.Coast(car, g, 80, 3), "0")} km/h; shakes {F(s.shake)} m/s2, air {F(s.air * 100, "0")} %, lean {F(s.lean)}\u00b0; lever {F(l.end, "0")}\u00b0");
                }
                if (P("slope"))
                {
                    Console.Write($"{n} slope "); foreach (var g in new[] { .1f, .25f, .4f }) { var c = OpenBench.Creep(car, g, 0); var d = OpenBench.Creep(car, g, 90); var k = OpenBench.Climb(car, g); var o = OpenBench.Down(car, g); Console.Write($"   {g * 100:0} %: creeps {F(c.free, "0.00")}/{F(c.held, "0.00")} m, across {F(d.free, "0.00")}/{F(d.held, "0.00")}, up {F(k.way, "0")} m {F(k.kmh, "0")} km/h back {F(k.back, "0.00")}, down 30>{F(o.rolls, "0")} km/h, stop {F(o.stop, "0")} m"); } Console.WriteLine();
                    Console.Write($"{n} climb "); foreach (var g in new[] { OpenMap.Cover.Grass, OpenMap.Cover.Dirt, OpenMap.Cover.Mud, OpenMap.Cover.Rock }) foreach (var s in new[] { .2f, .35f, .5f }) { var k = OpenBench.Climb(car, s, g); Console.Write($"   {g} {s * 100:0} %: {F(k.way, "0")} m {F(k.kmh, "0")}"); } Console.WriteLine();
                    Console.Write($"{n} still "); foreach (var (g, w, s) in new[] { (OpenMap.Cover.Tar, 0f, 0f), (OpenMap.Cover.Tar, 0f, .15f), (OpenMap.Cover.Tar, 60f, .15f), (OpenMap.Cover.Grass, 30f, 0f), (OpenMap.Cover.Mud, 30f, 0f), (OpenMap.Cover.Rock, 30f, 0f) }) { var c = OpenBench.Still(car, g, w, s); Console.Write($"   {g} {s * 100:0} % {w:0}\u00b0: {F(c.creep)} mm/s {F(c.turn, "0.00")}\u00b0/s"); } Console.WriteLine();
                }
                if (P("hit")) foreach (var v in new[] { 50f, 100 }) { Console.Write($"{n} wall   {v:0} km/h"); foreach (var d in new[] { 5f, 10, 20, 30, 45, 60, 90 }) { var c = OpenBench.Wall(car, v, d); Console.Write($"   {d:0}\u00b0: {F(c.after, "0")} > {F(c.later, "0")} km/h, nose {F(c.angle, "0")}\u00b0, off {F(c.off)}"); } Console.WriteLine(); }
                if (P("hit")) foreach (bool thin in new[] { false, true }) { Console.Write($"{n} {(thin ? "lamp " : "trunk")} "); foreach (var (v, d) in new[] { (20f, 0f), (50f, 0f), (50f, .5f), (50f, .9f), (50f, 1.1f), (100f, .5f), (100f, .95f), (150f, .5f) }) { var c = OpenBench.Pole(car, v, d, thin); Console.Write($"   {v:0} aside {d:0.00}: {F(c.after, "0")} > {F(c.later, "0")} km/h, in {F(c.deep, "0.00")} m{(c.down > 0 ? ", lies" : "")}"); } Console.WriteLine(); }
                if (P("ram")) for (int how = 0; how < 5; how++) { Console.Write($"{n} {new[] { "behind", "side", "head on", "along", "hit us" }[how],-8}"); foreach (string id in new[] { "auto", "saloon", "truck" }) foreach (var v in new[] { 50f, 90 }) { int o = Array.FindIndex(Rides.All, x => x.id == id); if (o < 0) o = Array.FindIndex(Rides.All, x => x.painted && !x.heavy); var c = OpenBench.Ram(car, o, v, how); Console.Write($"   {Rides.All[o].id} {v:0}: {F(c.before, "0")} > {F(c.after, "0")} > {F(c.later, "0")}, it {F(c.its, "0")} km/h turns {F(c.itsTurn, "0")}\u00b0 goes {F(c.itsWay, "0")} m, we turn {F(c.turn, "0")}\u00b0"); } Console.WriteLine(); }
                if (P("jump")) { Console.Write($"{n} jump  "); foreach (var (v, k) in new[] { (60f, 0), (100f, 0), (100f, 1), (140f, 1) }) { var c = OpenBench.Jump(car, v, k); Console.Write($"   {v:0}: {F(c.far, "0")} m, thud {F(c.thud)}, hops {c.hops}, aside {F(c.aside)}\u00b0, nod {F(c.nod)}\u00b0, {F(c.kmh, "0")} km/h"); } Console.WriteLine(); }
                if (P("drive")) foreach (float push in new[] { .8f, 1, 1.3f }) { var c = OpenBench.Drive(car, OpenBench.Town, push); var d = OpenBench.Drive(car, OpenBench.Country, push); Console.WriteLine($"{n} drive  push {push:0.0}: town {F(c.kmh, "0")} km/h, beside {F(c.beside * 100)} %, hits {c.hits}, {F(c.presses, "0")} presses a minute, slide {F(c.slide, "0")}\u00b0   country {F(d.kmh, "0")} km/h, beside {F(d.beside * 100)} %, hits {d.hits}, {F(d.presses, "0")} presses, slide {F(d.slide, "0")}\u00b0"); }
                if (P("town")) { Console.Write($"{n} corner"); foreach (var v in new[] { 30f, 35, 40, 45, 50, 60 }) { var c = OpenBench.Corner(car, v, 4.3f); var d = OpenBench.Corner(car, v, 9.2f); Console.Write($"   {v:0}: {F(c.window, "0.00")} s (best {F(c.best, "0.0")} m) pavement {F(d.window, "0.00")} s, foot off {F(OpenBench.Corner(car, v, 4.3f, true).window, "0.00")} s"); } Console.WriteLine(); }
            }
        }

        static void Time() { }
    }
}
