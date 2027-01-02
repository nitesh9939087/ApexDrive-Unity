using System;
using System.Numerics;

namespace ApexDrive
{
    // The walls and rails, for all kinds of handling. What a touch costs is up to each of them (ArcadeWalls, EasyWalls, Walls);
    // that no corner of the body ever gets behind the face of a wall is seen to here, however fast the car comes.
    public sealed partial class CarSim
    {
        struct Corner { public Vector3 arm, inward, way; public float gap, s, tilt; public bool right; }
        readonly Corner[] corners = new Corner[14]; bool nearWall; int first, edges = 4;      // edges: so many of them count, more in the open world, and there one for each trunk and post that is near
        /// <summary>Where the body has met a wall, a house or a trunk in this step (wallHit), from the centre of its weight, and the way that it is pushed by it.</summary>
        public Vector3 WallArm => corners[first].arm; public Vector3 WallWay => corners[first].inward;
        /// <summary>What the wall has added to force and torque in this step. It holds for this one step only.</summary>
        public Vector3 wallForce, wallTorque;

        /// <summary>Where the four corners are, as seen from the walls. True when one of them touches now or within this step; "first" is the one that gets there first.</summary>
        bool Touches(Vector3 position, Vector3 com, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            if (circuit.open != null) return TouchesOpen(position, com, right, ahead, velocity, dt); nearWall = false; if (!walls || Math.Abs(x) < Math.Min(circuit.WallLeft(s), circuit.WallRight(s)) - 3.4f - speed * dt * 2) return false; nearWall = true; float least = 1e9f;
            for (int i = 0; i < 4; i++)
            {
                // The wall is met as it stands where this corner will be after the step: in a bend, or where the road gets narrower, that is another place than here.
                var p = position + right * ((i & 1) == 0 ? -spec.halfWidth : spec.halfWidth) + ahead * (i < 2 ? spec.noseZ : spec.tailZ); ref var c = ref corners[i]; c.s = s; c.arm = p - com; circuit.Locate(p, ref c.s, out _);
                p.X += (velocity.X + yawRate * c.arm.Z) * dt; p.Z += (velocity.Z - yawRate * c.arm.X) * dt; circuit.Locate(p, ref c.s, out float px); c.right = px > 0; c.way = circuit.Heading(c.s); c.inward = new Vector3(c.way.Z, 0, -c.way.X) * (c.right ? -1 : 1);
                float slope = Math.Clamp((Wall(c.s + .5f, c.right) - Wall(c.s - .5f, c.right)) / Math.Max(.25f, 1 - circuit.Bend(c.s) * px), -1, 1), flat = 1 / MathF.Sqrt(1 + slope * slope); float left = (Wall(c.s, c.right) - Math.Abs(px)) * flat;
                (c.way, c.inward) = ((c.way - c.inward * slope) * flat, (c.inward + c.way * slope) * flat); c.gap = left + Closing(c, velocity, yawRate) * dt;
                float after = c.gap - Math.Max(0, Closing(c, velocity, yawRate)) * dt; if (after < least) { least = after; first = i; }
            }
            return least < .015f;
        }
        float Wall(float at, bool r) => r ? circuit.WallRight(at) : circuit.WallLeft(at);
        // Metres per second at which this corner goes to its wall.
        static float Closing(in Corner c, Vector3 v, float turn) => -((v.X + turn * c.arm.Z) * c.inward.X + (v.Z - turn * c.arm.X) * c.inward.Z);

        /// <summary>The last word of a step: all forces are known, so it is known where each corner would be after it. What would be behind the wall is held at the wall.</summary>
        void Hold(Vector3 velocity, Vector3 spin, Vector3 right, Vector3 ahead, float dt)
        {
            wallForce = wallTorque = Vector3.Zero; if (!nearWall) return; var v = velocity + force * (dt / spec.mass); v.Y = 0; var v0 = v; float turn = yawRate + torque.Y * dt / spec.inertiaYaw, turn0 = turn, heavy = spec.inertiaYaw * spec.wallTurn;
            // A corner may come as near as it has room. One that another car has pushed behind the wall comes out again, quickly but not with a jump.
            float May(in Corner c) => c.gap > 0 ? c.gap / dt : Math.Max(-6, c.gap / dt * .2f);
            // The body also leans on its springs, and takes its corners along.
            var lean = ahead * (Vector3.Dot(spin, ahead) + Vector3.Dot(torque, ahead) * dt / spec.inertiaRoll) + right * (Vector3.Dot(spin, right) + Vector3.Dot(torque, right) * dt / spec.inertiaPitch); for (int i = 0; i < edges; i++) { ref var c = ref corners[i]; c.tilt = -Vector3.Dot(Vector3.Cross(lean, c.arm), c.inward); }
            // First as a body does it: a knock on a corner stops it and turns the car a little, never so fast that it snaps round.
            for (int k = 0; k < 6; k++) for (int i = 0; i < edges; i++)
            {
                ref var c = ref corners[i]; float over = Closing(c, v, turn) + c.tilt - May(c); if (over <= 0) continue; float lever = c.arm.Z * c.inward.X - c.arm.X * c.inward.Z, knock = over / (1 / spec.mass + lever * lever / heavy);
                v += c.inward * (knock / spec.mass); turn += knock * lever / heavy; float most = Math.Max(spec.wallSpin, Math.Abs(turn0)); turn = Math.Clamp(turn, -most, most);
            }
            // Then to the side alone, until nothing is left of it.
            for (int k = 0; k < 4; k++) for (int i = 0; i < edges; i++) { ref var c = ref corners[i]; float over = Closing(c, v, turn) + c.tilt - May(c); if (over > 0) v += c.inward * over; }
            wallForce = (v - v0) * (spec.mass / dt); wallTorque = new Vector3(0, (turn - turn0) * spec.inertiaYaw / dt, 0); force += wallForce; torque += wallTorque;
        }
    }
}
