using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>The vehicles of the work, the paints and the traffic for the pictures. All of it in the open world: a line "world go ..." has to come before.</summary>
    public static partial class CI
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static IEnumerator VehicleWait(float seconds) { var p = Wait(seconds); while (p.MoveNext()) yield return null; }

        // What the job asks for. Only the jobs themselves can write it, so the pictures go in by the back door.
        static void VehicleAsk(Game g, string id) => typeof(Life).GetProperty("vehicle").SetValue(g.life, id);

        static void VehicleNote(Game g, string what)
        {
            var m = g.me.Sim; var k = Cars.Of(g.me.model); var p = g.me.transform.position;
            Note($"VEHICLE {what}: {k.id} at {p.x:0.0} {p.y:0.0} {p.z:0.0}, {g.me.KmH:0} km/h, looks like {g.me.Look.GetType().Name}, springs {string.Join(" ", m.wheels.Select(w => (w.spring.compression * 100).ToString("0")))} cm, "
                + $"at work {g.AtWork}, siren {g.siren} of {g.HasSiren}, on foot {g.walks}, the save says {Cars.Of(g.save.car).id}, fuel {g.life.save.fuel:0.00}, charge {m.charge:0.00}, up {g.me.transform.up.y:0.00}");
        }

        // An eye beside the own car: degrees from its nose, metres high, and how far it stands for the length of this car.
        static void VehicleEye(Game g, Camera eye, float turn, float high, float far, float fov)
        {
            var t = g.me.transform; var k = Cars.Of(g.me.model); float a = Mathf.Atan2(t.forward.x, t.forward.z) + turn * Mathf.Deg2Rad, d = (k.half * 2.1f + k.high) * far; var at = t.position + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * d;
            at.y = Mathf.Max(g.map.Height(at.x, at.z, t.position.y + 2) + .4f, t.position.y + high); eye.transform.position = at; eye.transform.LookAt(t.position + Vector3.up * k.high * .45f); eye.fieldOfView = fov; eye.nearClipPlane = .1f;
        }

        /// <summary>vehicle on ID | around HIGH FAR | work JOB ID | quit | siren 0|1 | board TEXT | paints ID | traffic ID AHEAD SIDE HIGH | dress KIND | corner | how</summary>
        static IEnumerator VehicleStep(Game g, string[] w, string name, Camera cam, Camera eye)
        {
            float F(int i, float d = 0) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : d; person = cruise = false;
            if (!g.OnOpen || g.life == null) { Note("vehicle " + string.Join(" ", w.Skip(1)) + " needs the open world"); yield break; }
            switch (w[1])
            {
                // At once on this spot, without a job: for pictures. "on own" gives his own car back.
                case "on":
                    {
                        int k = w[2] == "own" ? -1 : Cars.Find(w[2]); VehicleAsk(g, k < 0 ? null : w[2]); var p = g.me.transform.position; float way = g.Turned; typeof(Game).GetMethod("Hand", Hidden).Invoke(g, new object[] { k }); g.me.PlaceOpen(p, way); g.rig.Fresh(); var q = VehicleWait(1.2f); while (q.MoveNext()) yield return null; VehicleNote(g, "on"); break;
                    }
                // From three sides.
                case "around": foreach (var (turn, word) in new[] { (38f, "front"), (92f, "side"), (-146f, "rear") }) { VehicleEye(g, eye, turn, F(2, 1.5f), F(3, 1.15f), 40); Shoot(eye, name + "-" + word, false); } break;
                // The real way: the job begins, he stands in the yard, it gets dark and the vehicle is there.
                case "work":
                    {
                        g.save.life.licence = true; var job = (Job)Enum.Parse(typeof(Job), w[2]); int own = g.save.car; g.life.Begin(job); var at = g.life.YardSpot(job); g.me.PlaceOpen(F1Car.V(at), g.Turned); g.rig.Fresh(); for (int i = 0; i < 60 && g.land.Left > 0; i++) yield return null;
                        VehicleAsk(g, w[3]); var p = Until(() => g.AtWork && g.life.vehicle == w[3] && !g.Moving, 20, "the vehicle of the work"); while (p.MoveNext()) yield return null; p = VehicleWait(1.5f); while (p.MoveNext()) yield return null; VehicleNote(g, "work"); if (g.save.car != own) { Note("The save has another car"); failed = true; } Shoot(cam, name, true); break;
                    }
                case "quit":
                    {
                        g.life.Stop(false); var p = Until(() => !g.AtWork, 20, "his own car"); while (p.MoveNext()) yield return null; p = VehicleWait(1.2f); while (p.MoveNext()) yield return null; VehicleNote(g, "quit"); if (g.me.model != g.save.car) { Note("Not his own car"); failed = true; } Shoot(cam, name, true); break;
                    }
                case "siren": g.siren = F(2, 1) > 0; { var p = VehicleWait(F(3, .3f)); while (p.MoveNext()) yield return null; } break;
                case "board": (g.me.Look as WorkLook)?.Board(w[2], string.Join(" ", w.Skip(3)).ToUpperInvariant()); yield return null; break;
                // All paints on one kind of car, six in a row.
                case "paints":
                    {
                        int k = Mathf.Max(1, Cars.Find(w[2])); var t = g.me.transform; var all = new List<F1Car>(); float way = g.Turned; var f = new Vector3(Mathf.Sin(way), 0, Mathf.Cos(way)); var r = new Vector3(f.z, 0, -f.x);
                        for (int i = 0; i < Coats.Names.Length; i++)
                        {
                            var c = F1Car.Make(g.assets, g.circuit, Cars.Spec(k), 10 + i, "PAINT", false, i, k); c.go = false; var at = t.position + f * (9 + i / 6 * 6.2f) + r * ((i % 6 - 2.5f) * 3.1f); at.y = g.map.Height(at.x, at.z, t.position.y + 2); c.PlaceOpen(at, way + 2.6f); all.Add(c);
                        }
                        var p = VehicleWait(.8f); while (p.MoveNext()) yield return null; eye.transform.position = t.position + f * 1.5f + Vector3.up * 7.5f; eye.transform.LookAt(t.position + f * 17.5f); eye.fieldOfView = 52; eye.nearClipPlane = .1f; Shoot(eye, name, false); Note("VEHICLE paints: " + string.Join(", ", Coats.Names)); foreach (var c in all) UnityEngine.Object.Destroy(c.gameObject); yield return null; break;
                    }
                // The nearest car of the town becomes one of this kind, and is looked at from AHEAD metres before it.
                case "traffic":
                    {
                        var st = g.town.streets; Mover m = null; for (float end = Time.time + 20; m == null && Time.time < end;) { float best = 110; foreach (var c in st.cars) if (c.on && !c.loose && (F1Car.V(c.place) - g.Here).magnitude is float d && d < best) { best = d; m = c; } if (m == null) yield return null; }
                        if (m == null) { Note("VEHICLE no traffic here"); break; } var ride = Rides.All.First(q => q.id == w[2]); m.ride = ride; m.coat = (int)F(6, 1); m.born = 1000000 + Time.frameCount; var p = VehicleWait(.5f); while (p.MoveNext()) yield return null;
                        var at = F1Car.V(m.place); var f = F1Car.V(m.ahead); var r = new Vector3(f.z, 0, -f.x); eye.transform.position = at + f * F(3, ride.half * 2 + 3) + r * F(4, -4) + Vector3.up * F(5, 1.8f); eye.transform.LookAt(at + Vector3.up * ride.high * .4f); eye.fieldOfView = 50; eye.nearClipPlane = .1f; Shoot(eye, name, false);
                        Note($"VEHICLE traffic: {ride.id} at {at.x:0} {at.z:0}, {m.speed * 3.6f:0} km/h, in the town now {string.Join(" ", st.cars.Where(c => c.on).Select(c => c.ride.id))}"); break;
                    }
                // Light bar and words on his own car, as others may hang them on theirs.
                case "dress":
                    {
                        var k = Cars.Of(g.me.model); var l = Livery.Dress(g.me.Look.hull, w[2], k.wide, k.half, k.roof, k.frontZ, g.assets); for (float end = Time.time + F(3, .5f); Time.time < end;) { l.Step(Time.time, true); yield return null; } VehicleEye(g, eye, 38, 1.5f, 1.15f, 40); Shoot(eye, name, false); break;
                    }
                // Into a bend with full lock: how far the body leans and what the springs do.
                case "corner":
                    {
                        g.input.wheelHeld = true; g.input.gas = 1; g.input.wheel = 0; var p = VehicleWait(F(2, 4)); while (p.MoveNext()) yield return null; float lean = 0; g.input.wheel = F(3, 1); for (float end = Time.time + 1.3f; Time.time < end;) { lean = Mathf.Max(lean, Mathf.Abs(Mathf.DeltaAngle(0, g.me.transform.eulerAngles.z))); yield return null; }
                        VehicleEye(g, eye, 20, 1.3f, 1.3f, 40); Shoot(eye, name, false); Shoot(cam, name + "-view", true); g.input.Free(); Note($"VEHICLE corner: {Cars.Of(g.me.model).id} leans {lean:0.0} degrees"); VehicleNote(g, "corner"); break;
                    }
                case "how": VehicleNote(g, name); break;
                default: Note("What is vehicle " + w[1] + "?"); break;
            }
        }
    }
}
