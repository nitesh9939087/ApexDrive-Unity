using System;
using System.Numerics;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    [Flags] public enum CarFlags : byte { None = 0, Boost = 1, Flap = 2, Drift = 4, Back = 8, Air = 16 }

    /// <summary>
    /// Where a car is and how it moves, counted along the road: metres along the lap, metres to the right of its middle.
    /// A guess of what comes next then follows the bend by itself and never ends behind a wall.
    /// </summary>
    public struct CarState
    {
        public int time;                             // ms of the race, 0 is GO
        public float s, x, high;                     // high: metres above the road, 0 while the body only swings on its springs
        public float yaw, along, aside, spin;        // nose against the way of the road; metres a second along it and to the right; how fast it turns
        public float steer, throttle, brake; public byte gear; public CarFlags flags;

        const float Angle = 10000f, Speed = 200f, Turn = 2000f;
        static short Small(float v, float k) => (short)Math.Clamp(MathF.Round(v * k), -32767, 32767);

        public void Write(NetDataWriter w) { w.Put(time); WriteBody(w); }
        public static CarState Read(NetDataReader r) { int t = r.GetInt(); var o = ReadBody(r); o.time = t; return o; }
        public void WriteBody(NetDataWriter w)
        {
            w.Put(s); w.Put(Small(x, 500)); w.Put(Small(high, 1000)); w.Put(Small(yaw, Angle)); w.Put(Small(along, Speed)); w.Put(Small(aside, Speed)); w.Put(Small(spin, Turn)); w.Put((sbyte)Math.Clamp(MathF.Round(steer * 200), -127, 127));
            w.Put((byte)((int)MathF.Round(Math.Clamp(throttle, 0, 1) * 15) | (int)MathF.Round(Math.Clamp(brake, 0, 1) * 15) << 4)); w.Put(gear); w.Put((byte)flags);
        }
        public static CarState ReadBody(NetDataReader r)
        {
            var o = new CarState { s = r.GetFloat(), x = r.GetShort() / 500f, high = r.GetShort() / 1000f, yaw = r.GetShort() / Angle, along = r.GetShort() / Speed, aside = r.GetShort() / Speed, spin = r.GetShort() / Turn, steer = r.GetSByte() / 200f };
            int p = r.GetByte(); o.throttle = (p & 15) / 15f; o.brake = (p >> 4) / 15f; o.gear = r.GetByte(); o.flags = (CarFlags)r.GetByte(); return o;
        }
        public bool Sound => !float.IsNaN(s) && !float.IsInfinity(s) && s >= 0 && s < 100000;

        public static float Round(float a) { while (a > MathF.PI) a -= 2 * MathF.PI; while (a < -MathF.PI) a += 2 * MathF.PI; return a; }

        // A body on soft springs goes some centimetres up and down while its wheels stay on the road. The others see it as one piece with its wheels, which would float or sink, so that is not told.
        const float Swing = .1f; static float Off(float y) => y - Math.Clamp(y, -Swing, Swing);
        /// <summary>Written down from a car that is simulated here.</summary>
        public static CarState Of(CarSim c, Vector3 position, Vector3 velocity, int time)
        {
            var h = c.circuit.Heading(c.s); var o = new CarState { time = time, s = c.s, x = c.x, high = Off(position.Y - c.circuit.Height(c.s, c.x)), yaw = Round(c.heading - MathF.Atan2(h.X, h.Z)), along = velocity.X * h.X + velocity.Z * h.Z, aside = velocity.X * h.Z - velocity.Z * h.X, spin = c.yawRate, steer = c.steerAngle, throttle = c.throttle, brake = c.brake, gear = (byte)Math.Clamp(c.drive.gear, 0, 9) };
            if (c.boosting) o.flags |= CarFlags.Boost; if (c.flapOpen) o.flags |= CarFlags.Flap; if (c.handbrake || Math.Abs(c.slide) > .16f && c.speed > 8) o.flags |= CarFlags.Drift; if (c.reversing) o.flags |= CarFlags.Back; if (o.high > .5f - Swing) o.flags |= CarFlags.Air; return o;
        }

        /// <summary>The place in the world.</summary>
        public void Pose(Circuit c, out Vector3 position, out Vector3 ahead, out Vector3 up)
        {
            position = c.Point(s, x); position.Y += high; c.Ground(s, x, out _, out up); var h = c.Heading(s); var r = new Vector3(h.Z, 0, -h.X); var f = h * MathF.Cos(yaw) + r * MathF.Sin(yaw); ahead = Vector3.Normalize(f - up * Vector3.Dot(f, up));
        }

        /// <summary>The best guess of where the car is some seconds later: it goes on turning as it does, and more and more follows the road.
        /// gain: how much faster it gets, metres a second each second.</summary>
        public void Forward(Circuit c, float seconds, float gain = 0)
        {
            float left = Math.Clamp(seconds, 0, Most); time += (int)MathF.Round(seconds * 1000);
            while (left > 1e-4f)
            {
                float dt = MathF.Min(left, .04f); left -= dt; if (gain != 0) { float had = along; along += gain * dt; gain *= MathF.Exp(-dt / Push); if (had > 0 && along < 0) along = gain = 0; } float bend = c.Bend(s), v = along / Math.Max(.25f, 1 - bend * x), road = bend * v; s = c.Wrap(s + v * dt); x += aside * dt; float turn = spin - road; yaw = Round(yaw + turn * dt); aside += turn * along * dt;
                float k = MathF.Exp(-dt / Settle); spin = road + turn * k; aside *= k; yaw *= MathF.Exp(-dt / (Settle * 2));
                float l = -c.WallLeft(s) + 1, r = c.WallRight(s) - 1; if (x < l) { x = l; aside = Math.Max(0, aside); } if (x > r) { x = r; aside = Math.Min(0, aside); } if (high > 0) high = Math.Max(0, high - dt * 2);
            }
        }
        /// <summary>Nobody guesses further than this. A car whose news stop then stands still for the others.</summary>
        public const float Most = 1.2f; const float Settle = 2f, Push = .3f;   // seconds: found by trying them on laps with a bad line, see Server/Tests/WireTests.cs
    }

    /// <summary>Shows the car of somebody else: guesses from the last news where it is now, and wipes out the mistake of the guess softly when better news come.</summary>
    public sealed class Follower
    {
        readonly Circuit c; CarState last; float gain, es, ex, ey, eh; double at; public bool Has { get; private set; } public CarState Last => last; const float Soft = .16f;
        public Follower(Circuit circuit) => c = circuit;
        public void Clear() { Has = false; es = ex = ey = eh = gain = 0; }

        /// <summary>now: ms of the race. True when the car had to jump.</summary>
        public bool Take(in CarState news, double now)
        {
            if (!news.Sound || Has && news.time <= last.time) return false; bool jump = !Has; if (Has)
            {
                var was = At(now); float dt = (news.time - last.time) / 1000f, got = dt < .5f ? Math.Clamp((news.along - last.along) / dt, -45, 25) : 0; gain = news.along < 3 ? 0 : gain + (got - gain) * .6f; var fresh = news; fresh.Forward(c, (float)(now - news.time) / 1000, gain); es = c.Ahead(fresh.s, was.s); ex = was.x - fresh.x; ey = CarState.Round(was.yaw - fresh.yaw); eh = was.high - fresh.high; if (Math.Abs(es) > 22 || Math.Abs(ex) > 7) { es = ex = ey = eh = gain = 0; jump = true; }
            }
            last = news; at = now; Has = true; return jump;
        }

        public CarState At(double now)
        {
            var o = last; o.Forward(c, (float)(now - last.time) / 1000, gain); float k = MathF.Exp(-(float)Math.Max(0, now - at) / 1000 / Soft); o.s = c.Wrap(o.s + es * k); o.x += ex * k; o.yaw = CarState.Round(o.yaw + ey * k); o.high += eh * k; return o;
        }
        /// <summary>Seconds since the last news were true.</summary>
        public float Age(double now) => Has ? (float)(now - last.time) / 1000 : 999;
    }
}
