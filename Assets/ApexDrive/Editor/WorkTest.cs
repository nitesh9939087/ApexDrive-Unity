using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace ApexDrive.Build
{
    // The work of the open world and the days round it, for the pictures: begins jobs, stands where they want one to stand, opens the pages.
    public static partial class CI
    {
        /// <summary>work new | old LEVEL | start JOB | pick N | answer N (-1: the right one) | on | goal METRES SECONDS | foot METRES SECONDS | press SECONDS | task | page N DOWN | map N | place ID SECONDS foot | fuel SHARE | says</summary>
        static IEnumerator WorkStep(Game g, string[] w, string name, Camera cam, Camera eye)
        {
            float F(int i, float d = 0) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : d; var l = g.life; var s = g.save.life; IEnumerator p;
            void Stand(Vector3 at, float way) { if (g.walks) g.GetIn(); at.y = g.map.Height(at.x, at.z, at.y + 2); g.me.PlaceOpen(at, way); g.rig.Fresh(); }
            switch (w[1])
            {
                // A life that has just begun, or one that has done a lot.
                case "new": s.Mend(); Fill(s, new LifeSave()); g.save.credits = 1000; break;
                case "old":
                    {
                        int level = (int)F(2, 4); Fill(s, new LifeSave { licence = true, theory = true, met = true, known = true, first = 255, xp = Life.Needs(level) + 60, trips = 31, parcels = 22, fixes = 9, riders = 140, loads = 4, patients = 6, km = 61.4f, hours = 3.2f, earned = 8450, fines = 240, debt = 130, bank = 2400, rating = 4.6f, rated = 31, perfect = 18, days = 4, medals = 1, fed = 420, fuel = .62f, worked = 190 });
                        s.owned[0] = s.owned[3] = true; g.save.credits = 12480; break;
                    }
                case "start":
                    {
                        var job = (Job)Enum.Parse(typeof(Job), w[2]); bool may = l.Begin(job); var y = l.YardSpot(job); Stand(new Vector3(y.X, y.Y, y.Z), g.Turned); for (int i = 0; i < 40 && g.land.Left > 0; i++) yield return null;
                        p = Until(() => l.step > 0 || l.quiz != null || l.choice != null || !may, 6, "the work " + w[2]); while (p.MoveNext()) yield return null; p = Wait(F(3, 1.2f)); while (p.MoveNext()) yield return null; break;
                    }
                case "pick": l.Pick((int)F(2)); p = Wait(F(3, .6f)); while (p.MoveNext()) yield return null; break;
                case "answer": if (l.quiz != null) { int a = (int)F(2, -1); l.Answer(a < 0 ? l.quiz.now.right : a); } yield return null; yield return null; break;
                case "on": l.Further(); yield return null; yield return null; break;
                // The car stands so many metres before the goal, in the way of the road; on foot: beside it.
                case "goal":
                    {
                        var goal = g.Goal ?? g.Here; g.route.Find(new System.Numerics.Vector3(g.Here.x, g.Here.y, g.Here.z), new System.Numerics.Vector3(goal.x, goal.y, goal.z)); var line = g.route.line; float left = F(2); var at = goal; var before = goal;
                        for (int i = line.Count - 2; i >= 0; i--) { var q = F1Car.V(line[i]); q.y = at.y; float d = (q - at).magnitude; before = q; if (left <= 0 && (q - goal).magnitude > 6) break; if (d < .01f || left <= 0) continue; at = Vector3.MoveTowards(at, q, left); left -= d; }
                        var look = goal - before; Stand(at, look.sqrMagnitude > 1 ? Mathf.Atan2(look.x, look.z) : g.Turned); for (int i = 0; i < 40 && g.land.Left > 0; i++) yield return null; p = Wait(F(3, 1.5f)); while (p.MoveNext()) yield return null; break;
                    }
                case "foot":
                    {
                        var goal = g.Goal ?? g.Here; if (!g.walks) g.GetOut(); yield return null; var d = g.Here - goal; d.y = 0; if (d.sqrMagnitude < .01f) d = Vector3.forward; var at = goal + d.normalized * F(2, 1.2f);
                        g.walker.Put(new System.Numerics.Vector3(at.x, g.map.Height(at.x, at.z, goal.y + 1.5f), at.z), Mathf.Atan2(-d.x, -d.z)); p = Wait(F(3, .6f)); while (p.MoveNext()) yield return null; break;
                    }
                case "press": g.Press(); p = Wait(F(2, .5f)); while (p.MoveNext()) yield return null; break;
                // All three tasks of the day, one after the other.
                case "task": for (int i = 0; i < LifeSave.Tasks; i++) { var c = Life.Chores[s.task[i]]; l.Did(c.deed, c.much); p = Wait(.6f); while (p.MoveNext()) yield return null; } break;
                case "page": g.hud.roam.LifeOpen((int)F(2)); yield return null; if (w.Length > 3) g.hud.roam.LifeDown(F(3)); yield return null; break;
                case "map": g.hud.roam.Open("Map"); yield return null; g.hud.roam.Group((int)F(2)); yield return null; break;
                case "place":
                    {
                        var q = g.map.Places.Of(w[2]); if (q == null) { Note("WORK no place " + w[2]); break; } bool foot = w.Length > 4; Stand(F1Car.V(q.spot), q.spotWay); for (int i = 0; i < 40 && g.land.Left > 0; i++) yield return null;
                        if (foot) { yield return null; g.GetOut(); yield return null; g.walker.Put(q.door, q.way); } p = Wait(F(3, 1.4f)); while (p.MoveNext()) yield return null; break;
                    }
                case "fuel": s.fuel = Mathf.Clamp01(F(2)); yield return null; break;
                case "says": break;
                default: Note("What is work " + w[1] + "?"); yield break;
            }
            l = g.life; if (l == null) yield break; s = l.save; Note($"WORK {string.Join(" ", w.Skip(1))}: {l.job} step {l.step}, {(l.hasGoal ? l.title + " | " + l.note : "no goal")}, button {l.button ?? "none"}, cards {(l.choice != null ? string.Join(", ", l.choice.head.Take(l.choice.n)) : "none")}, mood {l.mood:0.00}, level {l.Level}, coins {g.save.credits}, debt {s.debt}, row {l.row}, first step {l.NextFirst}, vehicle {l.vehicle ?? "own"}, here {l.here?.id ?? "nowhere"}");
        }
        // The life in the save stays the same object, because the game holds it; only what is in it changes.
        static void Fill(LifeSave to, LifeSave from) { foreach (var f in typeof(LifeSave).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) f.SetValue(to, f.GetValue(from)); to.Mend(); }
    }
}
