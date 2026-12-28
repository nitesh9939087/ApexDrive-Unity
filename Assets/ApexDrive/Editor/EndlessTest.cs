using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>Drives on the endless road for the pictures: looks for the free lane, turns the wheel and brakes as a person does.</summary>
    public static partial class CI
    {
        static bool cruise, blind, tight; static float cruisePace, lane, laneNow, laneAsked, worst; static int rideSteps, looks, shutLooks, ownSum, ownMost;

        // Somebody who drifts from side to side with the arrows, DRIFT on, and lets go for a moment in between. The road is empty for him.
        static bool weave; static float weaveX, weaveAt; static int weaveTo;
        static void Weave(Game g, CarSim m)
        {
            foreach (var o in g.traffic.all) o.on = false; var i = g.input; float dt = Time.deltaTime; if (dt <= 0) return; float to = m.x + (m.x - weaveX) / dt * 1.1f; weaveX = m.x; if (weaveTo == 0) { weaveTo = -1; weaveAt = Time.time; }
            if (Time.time - weaveAt > .3f && weaveTo * to > 4) { weaveTo = -weaveTo; weaveAt = Time.time; } bool rest = Time.time - weaveAt < .12f; i.wheelHeld = false; i.left = !rest && weaveTo < 0; i.right = !rest && weaveTo > 0; i.brake = 0; i.gas = m.forward > cruisePace + 2 ? .3f : 1;
        }

        static void Cruise(Game g)
        {
            if (!cruise || !g || !g.OnRoad || g.stage != Stage.Racing || g.paused || g.traffic == null) return; var m = g.me.Sim; if (weave) { Weave(g, m); return; } var c = m.circuit; float dt = Time.deltaTime, v = Mathf.Max(3, m.forward), near = 400, lead = 99; var all = g.traffic.all; double here = g.traffic.here; rideSteps++; Shut(g);
            // Which lane has the most room?
            if (!blind && Time.time > laneAsked) { laneAsked = Time.time + .15f; float best = -1e9f; for (int l = g.save.oneWay ? 0 : 2; l < 4; l++) { float x_ = (l - 1.5f) * Traffic.Lane, room = 260; foreach (var o in all) { if (!o.on || Mathf.Abs(o.x - x_) > 2.4f) continue; float d = (float)(o.at - here); if (d > -9 && d < 300) room = Mathf.Min(room, d - 6 - Mathf.Max(0, v - o.speed * o.way) * .6f); } float worth = room - Mathf.Abs(x_ - m.x) * 7; if (worth > best) { best = worth; lane = x_; } } }
            // Somebody who wants points leaves half a metre to the one in the next lane.
            float line = lane; if (tight) { float first = 70; foreach (var o in all) { float side = lane - o.x, d = (float)(o.at - here); if (!o.on || Mathf.Abs(side) < 2.4f || Mathf.Abs(side) > 4.8f || d < -5 || d > first) continue; first = d; line = Mathf.Clamp(o.x + Mathf.Sign(side) * (o.ride.wide + 1.5f), lane - 1.3f, lane + 1.3f); } }
            foreach (var o in all) { if (!o.on || Mathf.Abs(o.x - m.x) > o.ride.wide + (tight ? 1.05f : 1.35f)) continue; float d = (float)(o.at - here) - o.ride.half - 2.4f; if (d > -2 && d < near) { near = d; lead = o.speed * o.way; } }
            laneNow = Mathf.MoveTowards(laneNow, line, dt * 3.4f); float s = m.s, x; var at = g.me.transform.position + g.me.Velocity * .12f; c.Locate(new System.Numerics.Vector3(at.x, at.y, at.z), ref s, out x); var vel = g.me.Velocity; float way = (vel.sqrMagnitude > 9 ? Mathf.Atan2(vel.x, vel.z) : m.heading) + m.yawRate * .08f; System.Numerics.Vector3 P(float q) => c.Point(c.Wrap(q), laneNow); float Way(float q, float d) { var u = P(q - d); var w = P(q + d); return Mathf.Atan2(w.X - u.X, w.Z - u.Z); } float Turn(float q) => Mathf.DeltaAngle(0, q * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float ahead = s + v * .06f, reach = 4 + v * .7f, bend = .9f * Turn(Way(ahead + 4, 4) - Way(ahead - 4, 4)) / 8 + Turn(Way(s, 3) - way) * 1.6f / reach - (x - laneNow) / (reach * reach), want = Mathf.Clamp(bend / m.FullBend(v), -1, 1); want = Mathf.Clamp(Mathf.Sign(want) * (-.55f + Mathf.Sqrt(.3025f + 1.8f * Mathf.Abs(want) / g.save.feel)) / .9f, -1, 1); g.input.wheelHeld = true; g.input.wheel = want;
            float may = Mathf.Min(cruisePace, m.Allowed(c.Wrap(m.s + v * .2f)) * .95f); if (!blind && near < 200) { float safe = Mathf.Sqrt(Mathf.Max(0, Mathf.Max(lead, 0) * Mathf.Max(lead, 0) + 2 * 7 * (near - 7))); may = Mathf.Min(may, safe); } g.input.brake = v > may + 1.5f ? Mathf.Clamp((v - may) * .2f, .2f, 1) : 0; g.input.gas = g.input.brake > 0 ? 0 : v < may ? 1 : .25f; worst = Mathf.Max(worst, Mathf.Abs(m.x));
        }

        // Is the whole own side closed somewhere in the next 220 metres, all lanes side by side? And how many go the own way within 200 metres?
        static void Shut(Game g)
        {
            var all = g.traffic.all; double here = g.traffic.here; int own = g.save.oneWay ? 4 : 2, n = 0; bool shut = false; looks++;
            foreach (var m in all)
            {
                if (!m.on || m.way < 0 || m.loose) continue; double d = m.at - here; if (d > 0 && d < 200) n++; if (d < 8 || d > 220) continue; int taken = 0;
                for (int l = 4 - own; l < 4; l++) { float x = (l - 1.5f) * Traffic.Lane; foreach (var q in all) if (q.on && q.way > 0 && !q.loose && Mathf.Abs(q.x - x) < 1 + q.ride.wide && System.Math.Abs(q.at - m.at) < q.ride.half + m.ride.half + 7) { taken++; break; } }
                if (taken >= own) shut = true;
            }
            if (shut) shutLooks++; ownSum += n; ownMost = Mathf.Max(ownMost, n);
        }
        // Where everybody is before the car: metres ahead, lane from the left, km/h.
        static void Who(Game g)
        {
            var t = new StringBuilder("AHEAD "); var on = new System.Collections.Generic.List<Mover>(); foreach (var m in g.traffic.all) if (m.on && m.at > g.traffic.here - 5 && m.at < g.traffic.here + 500) on.Add(m); on.Sort((a, b) => a.at.CompareTo(b.at)); foreach (var m in on) t.Append((m.at - g.traffic.here).ToString("0")).Append(" m ").Append(m.way < 0 ? "oncoming " : "").Append("lane ").Append((m.x / Traffic.Lane + 2.5f).ToString("0.0")).Append(' ').Append(m.ride.id).Append(' ').Append((m.speed * 3.6f).ToString("0")).Append(" | "); Note(t.ToString());
        }

        static void RideNote(Game g)
        {
            var r = g.ride; if (r == null) { Note("No ride"); return; } int on = 0, before = 0; if (g.traffic != null) foreach (var o in g.traffic.all) if (o.on) { on++; if (o.at > g.traffic.here) before++; } var t = new StringBuilder("RIDE "); t.Append(r.metres.ToString("0")).Append(" m  ").Append(r.points.ToString("0")).Append(" points  lives ").Append(r.lives).Append("  near ").Append(r.nears).Append("  overtakes ").Append(r.overtakes).Append("  chain ").Append(r.chain).Append(" best ").Append(r.bestChain).Append("  crashes ").Append(r.crashes).Append("  ").Append((g.me.KmH).ToString("0")).Append(" km/h  x ").Append(g.me.Sim.x.ToString("0.0")).Append(" widest ").Append(worst.ToString("0.0")).Append("  y ").Append((g.me.transform.position.y - g.circuit.Height(g.me.Sim.s, g.me.Sim.x)).ToString("0.00")).Append("  traffic ").Append(on).Append(" (").Append(before).Append(" before)  stage ").Append(g.stage).Append("  land ").Append(g.OnRoad ? g.highway.road.LegAt((int)(g.traffic.here / 2)).country.ToString() : "-"); if (looks > 0) t.Append("  all own lanes shut ").Append((shutLooks * 100f / looks).ToString("0.0")).Append(" % of ").Append(looks).Append(" looks, own way in 200 m ").Append((ownSum / (float)looks).ToString("0.0")).Append(" most ").Append(ownMost); looks = shutLooks = ownSum = ownMost = 0; Note(t.ToString()); worst = 0;
        }

        static IEnumerator RideStep(Game g, string[] w, string number)
        {
            float F(int i, float d = 0) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : d;
            switch (w[1])
            {
                // ride go SEED COUNTRY ONEWAY DENSE SKY: COUNTRY 0 anywhere, then coast, fields, forest, desert, city; SKY 5: all
                case "go": person = false; cruise = weave = false; g.me.pilot = null; Game.rideSeed = (int)F(2, 7); g.save.rideFrom = (int)F(3); g.save.oneWay = F(4) > 0; g.save.dense = (int)F(5, 1); g.save.rideSky = (int)F(6); var last = g.ride; g.Begin(Mode.Endless); { float t0 = Time.realtimeSinceStartup; int frames = 0; while (!(g.ride != last && g.OnRoad && g.stage == Stage.Racing && g.traffic != null) && frames < 900) { frames++; yield return null; } Note("The road is there after " + frames + " pictures, " + ((Time.realtimeSinceStartup - t0) * 1000).ToString("0") + " ms"); } break;
                // ride drive KMH: somebody careful drives; ride close KMH: the same, but close past the others; ride blind KMH X: somebody who does not look, X metres right of the middle
                case "drive": case "close": cruise = true; blind = false; tight = w[1] == "close"; cruisePace = F(2, 160) / 3.6f; laneNow = lane = g.me.Sim.x; break;
                // ride weave KMH: drifts from side to side
                case "weave": cruise = weave = true; cruisePace = F(2, 170) / 3.6f; weaveTo = 0; weaveX = g.me.Sim.x; g.save.steering = 1; if (!g.input.drift) g.input.DriftTap(); break;
                case "blind": cruise = true; blind = true; tight = false; cruisePace = F(2, 160) / 3.6f; laneNow = g.me.Sim.x; lane = F(3, 1.8f); break;
                // ride put X KMH: the car stands X metres right of the middle and drives so fast, straight on
                case "put": cruise = person = false; g.me.pilot = null; g.input.Free(); g.me.Place(g.me.Sim.s, F(2), F(3) / 3.6f); g.rig.Fresh(); break;
                case "off": if (weave) { g.input.left = g.input.right = false; if (g.input.drift) g.input.DriftTap(); } cruise = weave = false; g.input.Free(); break;
                // ride far N: the traffic is as if N metres were driven already; ride who: a list of everybody before the car
                case "far": typeof(Traffic).GetField("from", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).SetValue(g.traffic, g.traffic.here - F(2)); break;
                case "who": Who(g); break;
                case "horn": g.input.horn = F(2, 1) > 0; break;
                case "how": RideNote(g); break;
                // ride metres N: until so many metres are driven
                case "metres": { float end = Time.time + F(3, 300), next = 0; while (g.ride != null && g.ride.metres < F(2) && g.stage == Stage.Racing && Time.time < end) { if (Time.time > next) { next = Time.time + 15; RideNote(g); } yield return null; } RideNote(g); break; }
                // ride near N SECONDS: until so many close passes are counted, then a moment more, so that the words are on the screen
                case "near": { float end = Time.time + F(3, 120); while (g.ride != null && g.ride.nears < F(2, 1) && g.stage == Stage.Racing && Time.time < end) yield return null; { var p = Wait(.35f); while (p.MoveNext()) yield return null; } RideNote(g); break; }
                // ride over: until it has ended and its page is there
                case "over": { float end = Time.time + F(2, 120); while (g.stage != Stage.Over && Time.time < end) yield return null; RideNote(g); { var p = Wait(5.5f); while (p.MoveNext()) yield return null; } cruise = false; break; }
                case "end": g.EndRide(); { var p = Wait(5.5f); while (p.MoveNext()) yield return null; } cruise = false; break;
                default: Note("What is ride " + w[1] + "?"); break;
            }
        }
    }
}
