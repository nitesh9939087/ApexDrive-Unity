using System;

namespace ApexDrive
{
    /// <summary>
    /// Steering help for a thumb. The car goes along with the road by itself to a good part, as if it knew the way;
    /// the person pulls it to the side, tightens the line and makes the rest of the bend. A full pull always wins.
    /// </summary>
    public sealed class LaneHelp
    {
        float lane, lastX, sideSpeed; bool fresh = true;
        public void Fresh() => fresh = true;

        public float Steer(CarSim me, float hand, float strength, float dt)
        {
            float v = me.forward; if (strength <= 0 || v < 4 || dt <= 0) { fresh = true; return hand; } var c = me.circuit;
            if (fresh) { fresh = false; lane = me.x; lastX = me.x; sideSpeed = 0; } sideSpeed += ((me.x - lastX) / dt - sideSpeed) * Math.Min(1, dt * 12); lastX = me.x;
            // The place beside the middle of the road that the car keeps: where the hand has put it, later slowly the ideal line.
            float pull = Math.Min(1, Math.Abs(hand) * 3.2f), s = c.Wrap(me.s + v * .45f); lane += (me.x + sideSpeed * .3f - lane) * (1 - MathF.Exp(-dt * (.4f + 11 * pull))); lane += (c.Line(s) - lane) * (1 - MathF.Exp(-dt * 1.1f)) * (1 - pull); float left = -c.WallLeft(s) + 1.9f, right = c.WallRight(s) - 1.9f; lane = Math.Clamp(lane, Math.Max(left, -6.4f), Math.Min(right, 6.4f));
            float reach = Math.Clamp(6 + v * .27f, 9, 30), bend = Math.Clamp(Pilot.SteerTo(me, reach, lane) / me.TightestBend(v), -1, 1);
            // Close to a wall, and still moving towards it, the help gets firm.
            float room = sideSpeed > 0 ? c.WallRight(me.s) - 1.1f - me.x : c.WallLeft(me.s) - 1.1f + me.x, time = Math.Abs(sideSpeed) > .3f ? room / Math.Abs(sideSpeed) : 9, firm = Math.Clamp((.55f - time) * 2.4f, 0, 1) * strength; float most = strength + (1 - strength) * firm;
                        // It gives only its share of what the bend of the road asks for: without a hand the car runs wide.
            float road = Math.Clamp(c.LineBend(c.Wrap(me.s + v * .12f)) / me.TightestBend(v), -1, 1), give = Math.Abs(road) * strength + .05f + .12f * firm, help = Math.Clamp(bend * most, -give, give);
            float against = hand * bend < 0 ? 1 - .55f * Math.Abs(hand) * (1 - firm) : 1; return Math.Clamp(hand * (1 - .5f * firm * (hand * sideSpeed > 0 ? 1 : 0)) + help * against, -1, 1);
        }
    }
}
