using System;
using System.Collections.Generic;

namespace ApexDrive
{
    /// <summary>
    /// The other drivers. A pilot sits in the same car with the same physics as the player and only has the same
    /// controls: he looks ahead along the ideal line, brakes for the bend, and goes beside who is slower.
    /// </summary>
    public sealed class Pilot
    {
        public float skill = 1f;                 // share of the speed of the ideal line
        public float nerve = .5f;                // how close he goes, 0 to 1
        public float offset;                     // metres beside the ideal line, now
        public float push = 1f;                  // set by the race: a little more or less, so that the field stays together
        bool leaving = true;   // on the way from the grid to the first bend
        public int grid;                         // his place at the start, 0 is the first
        public bool heavy;                       // against the heavy car of ARCADE: brakes and bends like that car, so that nobody has to race against another kind of car
        float want, mood, stuck, side, shy; int shySide; readonly float phase; readonly Random dice;

        public Pilot(int number) { phase = number * 1.7f; dice = new Random(number * 7919 + 13); }

        public static float SteerTo(CarSim car, float reach, float lateral)
        {
            var c = car.circuit; float ts = car.s + reach; var h = c.Heading(car.s); var p = c.Point(ts, lateral); var me = c.Point(car.s, car.x);
            float dx = p.X - me.X, dz = p.Z - me.Z; float yaw = car.heading; float sn = MathF.Sin(yaw), cs = MathF.Cos(yaw);
            float right = dx * cs - dz * sn, d2 = Math.Max(9, dx * dx + dz * dz);
            return 2 * right / d2;                // the bend of a circle through both places
        }

        public Controls Drive(CarSim me, IReadOnlyList<CarSim> all, float dt, bool go = true)
        {
            var c = me.circuit; float v = Math.Max(0, me.forward); mood += dt;
            // --- Who is in front?
            float block = 0, near = 999, slower = 0; CarSim ahead = null; bool leftBusy = false, rightBusy = false; float leftFree = -99, rightFree = 99; me.slipstream = 0; shy = Math.Max(0, shy - dt);
            for (int i = 0; i < all.Count; i++)
            {
                var o = all[i]; if (o == me) continue; float gap = c.Ahead(me.s, o.s), beside = o.x - me.x;
                if (Math.Abs(gap) < 7.5f) { float room = me.spec.halfWidth + o.spec.halfWidth + .45f; if (beside < 0 && beside > -3.6f) { leftBusy = true; leftFree = Math.Max(leftFree, o.x + room); } if (beside > 0 && beside < 3.6f) { rightBusy = true; rightFree = Math.Min(rightFree, o.x - room); } }
                if (gap > 2 && gap < 45 && Math.Abs(beside) < 1.6f) me.slipstream = Math.Max(me.slipstream, 1 - gap / 45);
                if (gap <= 0 || gap > 12 + v * .75f || gap > near) continue;
                near = gap; ahead = o; slower = v - o.forward; block = beside;
            }
            float line = c.Line(me.s + v * .3f), wl = c.WallLeft(me.s + v * .4f) - 1.75f, wr = c.WallRight(me.s + v * .4f) - 1.75f; wl = Math.Min(wl, 7.2f); wr = Math.Min(wr, 7.2f);
            float goal = 0;
            if (ahead != null && (slower > -1.5f || near < 14))
            {
                float o = ahead.x; float roomL = o - 2.7f + wl, roomR = wr - o - 2.7f; if (side == 0 || near > 40) side = roomR > roomL ? 1 : -1; if (side > 0 && roomR < 0 && roomL > .4f) side = -1; if (side < 0 && roomL < 0 && roomR > .4f) side = 1;
                goal = o + side * (2.75f - .3f * nerve) - line; if ((side > 0 ? roomR : roomL) < -.4f) goal = 0;
            }
            else side = 0;
            want += Math.Clamp(goal - want, -5.2f * dt, 5.2f * dt);
            offset = want; float lateral = Math.Clamp(line + offset + .22f * MathF.Sin(mood * .37f + phase), -wl, wr);
            
            // Side by side he leaves the other one his road; after a touch he goes further away for a moment.
            if (shy > 0) lateral += shySide * 1.3f * Math.Min(1, shy); if (leftBusy && rightBusy) lateral = leftFree < rightFree ? Math.Clamp(lateral, leftFree, rightFree) : (leftFree + rightFree) * .5f; else if (leftBusy) lateral = Math.Max(lateral, leftFree); else if (rightBusy) lateral = Math.Min(lateral, rightFree); if (leftBusy || rightBusy || shy > 0) lateral = Math.Clamp(lateral, -wl, wr);
            // --- Steering.
            float reach = Math.Clamp(5.5f + v * .185f, 7, 24); float bend = SteerTo(me, reach, lateral); float steer = bend / me.TightestBend(v);
            steer -= Math.Clamp(me.slide, -.3f, .3f) * -.6f * 0; steer = Math.Clamp(steer, -1, 1);
            // --- Speed: what the line allows here and a moment later. Beside the line the bends are tighter.
            if (heavy) { me.bendShare = skill; me.brakeShare = 1.05f; me.launch = 3 * me.spec.arcWork; if (!go) leaving = true; else if (v > 62 || me.brake > .3f && v > 20) leaving = false; me.leap = leaving ? .84f + .14f * nerve : 0; } float pace = (heavy ? 1 : skill) * push * (heavy ? 1 : MathF.Sqrt(Math.Max(.4f, 1 - .27f * me.wet) * me.gripScale)) * (1 - .012f * Math.Min(4, Math.Abs(me.x - line))); float line_ = heavy ? Math.Min(me.ArcadePace(me.s + v * .05f), me.ArcadePace(me.s + v * .16f)) : Math.Min(c.LineSpeed(me.s + v * .05f), c.LineSpeed(me.s + v * .16f)); pace += Math.Max(0, .97f * push - pace) * .75f * Math.Clamp((line_ - 60) / 18, 0, 1); float allow = line_ * pace;
            if (ahead != null && near < 9 + Math.Max(0, slower) * .55f && Math.Abs(ahead.x - me.x) < 1.9f) allow = Math.Min(allow, ahead.forward - (near < 6.5f ? 1.5f : 0));
            float off = allow - v; var k = new Controls { steer = steer };
            if (!go) { k.brake = 1; return k; }
            if (off > -.4f) k.throttle = Math.Clamp(.35f + off * .45f, 0, 1); else k.brake = Math.Clamp((-off - .4f) * .22f, 0, 1);
            k.throttle *= 1 - .35f * Math.Clamp(Math.Abs(steer) - .8f, 0, 1);
            bool straight = Math.Abs(c.LineBend(me.s + v * 1.2f)) < .004f && Math.Abs(steer) < .25f; k.flap = straight && v > 45; k.boost = straight && me.charge > .25f && off > 4 && v > 30;
            // --- Help out of a corner of the wall.
            stuck = v < 2.5f && k.throttle > .3f ? stuck + dt : Math.Max(0, stuck - dt * 2);
            return k;
        }

        /// <summary>The field stays near the person: who is far ahead eases off a little, who is far behind pushes on. behind: metres that this driver is behind the person, below 0 ahead. strong: 0 to 1. wait: how much the ones ahead wait, more for beginners.</summary>
        public static float Band(float behind, float strong, float wait = 1) => behind < 0 ? 1 - Math.Clamp((-behind - 15) / 190, 0, 1) * .15f * strong * wait : 1 + Math.Clamp((behind - 10) / 100, 0, 1) * .20f * strong;

        public bool Stuck => stuck > 3.5f;
        /// <summary>Somebody has touched him: he goes to this side, 1 to the right, -1 to the left.</summary>
        public void Shy(int to) { shySide = to; shy = 1.4f; }
        public void Free() { stuck = want = shy = 0; }
    }
}
