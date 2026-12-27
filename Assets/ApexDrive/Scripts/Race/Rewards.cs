using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Who drives well fills the boost: places won, cars passed closely, fast clean bends, slides and the air behind another car. A word on the screen says for what.</summary>
    public sealed class Rewards
    {
        public int passes, bends, close, boosts, hits; readonly Dictionary<F1Car, float> won = new Dictionary<F1Car, float>(); readonly Dictionary<F1Car, bool> infront = new Dictionary<F1Car, bool>(); int corner = -1; float slowest, touched = -9, air, slide, airSaid, slideSaid, asked, struck = -9; bool pushed, early, off;

        public void Fresh() { passes = bends = close = boosts = hits = 0; struck = -9; pushed = early = off = false; won.Clear(); infront.Clear(); corner = -1; touched = -9; air = slide = airSaid = slideSaid = 0; asked = 9; }

        /// <summary>While the red lights are on. Who already stands on the gas starts like the others.</summary>
        public void Lights(bool gas) { early = gas; off = false; }

        public void Step(Game g, float dt)
        {
            var me = g.me; var s = me.Sim; if (!s.Arcade || me.finished) return; float now = me.raceTime; if (me.hit > 1.5f || me.scrape > 3) touched = now; if (me.hit > 9 && now - struck > 2) { struck = now; hits++; } if (s.boosting && !pushed) boosts++; pushed = s.boosting; airSaid -= dt; slideSaid -= dt; var c = s.circuit;
            // The start: gas in the moment the lights go out.
            if (!off && g.mode == Mode.Race) { if (early || now > .6f) off = true; else if (me.controls.throttle > .5f) { off = true; bool best = now < .32f; s.shove = best ? 6 : 4; s.Fill(best ? .3f : .12f); g.sounds.Play("pickup_0", .5f); g.hud.Toast(best ? "PERFECT START" : "GOOD START", Ui.Green); } }
            // Places: a car counts when it is really behind, and not again a moment later.
            int fresh = 0; bool near = false; foreach (var o in g.order)
            {
                if (o == me) continue; float gap = o.progress - me.progress; if (!infront.TryGetValue(o, out bool ahead)) { infront[o] = gap > 0; continue; } if (!ahead && gap > 4) infront[o] = true; if (!ahead || gap > -4) continue;
                infront[o] = false; if (won.TryGetValue(o, out float last) && now - last < 12) continue; won[o] = now; fresh++; near |= Mathf.Abs(o.Sim.x - s.x) < 3 && now - touched > .8f;
            }
            if (fresh > 0) { passes += fresh; s.Fill(.18f * fresh); g.sounds.Play("combo_0", .5f); g.hud.Toast(fresh > 1 ? "OVERTAKE x" + fresh : near ? "CLOSE OVERTAKE" : "OVERTAKE", Ui.Green); if (near) { close++; s.Fill(.06f); } }
            // Bends: fast through the slowest part, and no wall.
            for (int i = 0; i < c.Corners.Count; i++)
            {
                float to = c.Ahead(c.Corners[i].at, s.s); if (corner != i && to > -12 && to < 0) { corner = i; slowest = 9; } if (corner != i) continue; if (to < 14) { slowest = Mathf.Min(slowest, s.forward / Mathf.Max(8, s.Allowed(s.s))); continue; }
                corner = -1; if (slowest > .9f && slowest < 9 && now - touched > 2.5f && s.Allowed(c.Wrap(c.Corners[i].at)) < 58) { bends++; s.Fill(.08f); g.sounds.Play("pickup_0", .4f); g.hud.Toast("FAST CORNER", Ui.Accent); }
            }
            air = s.slipstream > .3f && s.forward > 35 ? air + dt : 0; if (air > .6f && airSaid <= 0) { airSaid = 9; g.hud.Toast("SLIPSTREAM", new Color(.45f, .8f, 1)); }
            slide = Mathf.Abs(s.slide) > .13f && s.forward > 11 && now - touched > 1 ? slide + dt : 0; if (slide > .7f && slideSaid <= 0) { slideSaid = 8; g.hud.Toast("SLIDE", new Color(1, .6f, .25f)); }
            // Whoever has never used the boost is told where it is.
            asked -= dt; if (!g.save.boosted && asked <= 0 && s.charge > .5f && s.forward > 30 && Mathf.Abs(s.steerAngle) < .05f) { asked = 14; g.hud.Say("TAP BOOST", "On a straight, for a few seconds of full power", 2.6f, false, Ui.Accent); }
            if (s.boosting && !g.save.boosted) { g.save.boosted = true; g.save.Keep(); }
        }
    }
}
