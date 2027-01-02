using System;
using System.Collections.Generic;
using System.Numerics;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    /// <summary>
    /// The open world with other people: up to fifty in one world. Nobody is told everything. Who is near is told thirty or twenty times a second, who is
    /// farther away six times, and of all others only their dot on the map. So the load grows with the people around somebody and not with all of them.
    /// </summary>
    public static class Plains
    {
        public const int Most = 50;
        /// <summary>Metres: full news up to here, fewer up to here, only a dot beyond.</summary>
        public const float Near = 180, Middle = 400;
        /// <summary>ms between two news of a car: close by (or when only a few are around), near, in the middle, the dots, and of a car that stands still.</summary>
        public const int CloseEvery = 33, NearEvery = 45, MiddleEvery = 150, DotsEvery = 700, StillEvery = 200; public const float Close = 80;
        /// <summary>So many moving cars around somebody, and each of them is told a little less often.</summary>
        public const int Crowded = 20;
        /// <summary>So many ms a car stays in the world whose phone has lost its line, and one whose phone still has it but says nothing more.</summary>
        public const int Silent = 9000, Asleep = 120000; public const int CarsInPacket = 14;
        public static readonly string[] Phrases = { "FOLLOW ME!", "RACE?", "MEET AT AIRPORT", "NICE CAR!", "HELLO!", "THANK YOU!" };
        /// <summary>The sky is the same for all of one world and changes every few minutes, by the clock of the server: day, sunset, night, sunrise, day, rain.</summary>
        public const int SkyLasts = 300000; static readonly byte[] skies = { 0, 1, 3, 2, 0, 4 };
        public static int Sky(double now) => skies[(int)((long)(now / SkyLasts) % skies.Length)];
        /// <summary>The time in a state goes round after some weeks; the difference of two of them stays right.</summary>
        public static int Stamp(double now) => unchecked((int)(long)now); public static int Since(int from, int to) => unchecked(to - from);
        /// <summary>So many ms a phone may leave between two news of its own car: nobody needs them more often than the nearest of the others.</summary>
        public static int Tell(float nearest, bool still) => still ? StillEvery : nearest < Near ? CloseEvery : nearest < Middle ? 100 : 200;
    }

    /// <summary>Who is in the open world. slot: the number of the car there, as long as its driver stays.</summary>
    public struct Roamer
    {
        public byte slot; public ushort id; public Profile who;
        public void Write(NetDataWriter w) { w.Put(slot); w.Put(id); who.Write(w); }
        public static Roamer Read(NetDataReader r) => new Roamer { slot = r.GetByte(), id = r.GetUShort(), who = Profile.Read(r) };
    }
    public enum RoamersNews : byte { All, One, Gone, Full }

    /// <summary>A car anywhere in the open world: place, all three turns, speed, what the driver does, and what he shows of the car. 27 bytes.</summary>
    public struct RoverState
    {
        public int time; public Vector3 place, speed; public Quaternion turned; public float spin, steer, throttle, brake; public byte gear; public CarFlags flags; public ushort show;
        const float Fine = 4000, Half = 1200; static void Three(NetDataWriter w, float v) { int k = (int)Math.Clamp(MathF.Round((v + Half) * Fine), 0, 16777215); w.Put((byte)k); w.Put((byte)(k >> 8)); w.Put((byte)(k >> 16)); }
        static float Three(NetDataReader r) { int a = r.GetByte(), b = r.GetByte(), c = r.GetByte(); return (a | b << 8 | c << 16) / Fine - Half; }
        static short Small(float v, float k) => (short)Math.Clamp(MathF.Round(v * k), -32767, 32767); static sbyte Tiny(float v, float k) => (sbyte)Math.Clamp(MathF.Round(v * k), -127, 127);

        // The three smaller parts of the quaternion, ten bits each, and which one is missing.
        static uint Pack(Quaternion q)
        {
            Span<float> v = stackalloc float[] { q.X, q.Y, q.Z, q.W }; int big = 0; for (int i = 1; i < 4; i++) if (Math.Abs(v[i]) > Math.Abs(v[big])) big = i; float sign = v[big] < 0 ? -1 : 1; uint o = (uint)big; for (int i = 0; i < 4; i++) if (i != big) o = o << 10 | (uint)Math.Clamp(MathF.Round((v[i] * sign * 1.41421356f + 1) * 511.5f), 0, 1023); return o;
        }
        static Quaternion Unpack(uint o)
        {
            Span<float> v = stackalloc float[4]; int big = (int)(o >> 30); float sum = 0; for (int i = 3; i >= 0; i--) if (i != big) { v[i] = ((o & 1023) / 511.5f - 1) / 1.41421356f; sum += v[i] * v[i]; o >>= 10; } v[big] = MathF.Sqrt(Math.Max(0, 1 - sum)); return Quaternion.Normalize(new Quaternion(v[0], v[1], v[2], v[3]));
        }

        public void WriteBody(NetDataWriter w)
        {
            Three(w, place.X); Three(w, place.Z); w.Put((ushort)Math.Clamp(MathF.Round((place.Y + 60) * 200), 0, 65535)); w.Put(Pack(turned)); w.Put(Small(speed.X, 200)); w.Put(Small(speed.Z, 200)); w.Put(Tiny(speed.Y, 4)); w.Put(Small(spin, 2000)); w.Put(Tiny(steer, 200));
            w.Put((byte)((int)MathF.Round(Math.Clamp(throttle, 0, 1) * 15) | (int)MathF.Round(Math.Clamp(brake, 0, 1) * 15) << 4)); w.Put((byte)(gear & 15 | (byte)flags << 4 & 240)); w.Put((ushort)(show & 0x7fff | ((flags & CarFlags.Air) != 0 ? 0x8000 : 0)));
        }
        public static RoverState ReadBody(NetDataReader r)
        {
            var o = new RoverState { place = new Vector3(Three(r), 0, Three(r)) }; o.place.Y = r.GetUShort() / 200f - 60; o.turned = Unpack(r.GetUInt()); o.speed.X = r.GetShort() / 200f; o.speed.Z = r.GetShort() / 200f; o.speed.Y = r.GetSByte() / 4f; o.spin = r.GetShort() / 2000f; o.steer = r.GetSByte() / 200f;
            int p = r.GetByte(); o.throttle = (p & 15) / 15f; o.brake = (p >> 4) / 15f; int g = r.GetByte(); o.gear = (byte)(g & 15); o.flags = (CarFlags)(g >> 4); int s = r.GetUShort(); o.show = (ushort)(s & 0x7fff); if ((s & 0x8000) != 0) o.flags |= CarFlags.Air; return o;
        }
        public void Write(NetDataWriter w) { w.Put(time); WriteBody(w); }
        public static RoverState Read(NetDataReader r) { int t = r.GetInt(); var o = ReadBody(r); o.time = t; return o; }
        public bool Sound { get { float a = place.X + place.Y + place.Z + speed.X + speed.Y + speed.Z + spin; return !float.IsNaN(a) && !float.IsInfinity(a); } }
        /// <summary>A gear that no car has: this is not the car but its driver on his feet. Then show holds who he is and what his body does.</summary>
        public const byte OnFoot = 15; public bool Walks => gear == OnFoot; public int Who => show & 15; public Act Does => (Act)Math.Min(show >> 4 & 31, (int)Act.Float);
        public static RoverState Foot(Walker w, int who, Act act, int time) => new RoverState { time = time, place = w.place, speed = w.speed, turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, w.way), gear = OnFoot, show = (ushort)(who & 15 | (int)act << 4), flags = w.ground ? 0 : CarFlags.Air };
        public bool Still => speed.LengthSquared() < .04f && Math.Abs(spin) < .03f;
        public bool OnGround => (flags & CarFlags.Air) == 0;

        public static RoverState Of(CarSim c, Vector3 place, Quaternion turned, Vector3 speed, ushort show, int time)
        {
            var o = new RoverState { time = time, place = place, turned = turned, speed = speed, spin = c.yawRate, steer = c.steerAngle, throttle = c.throttle, brake = c.brake, gear = (byte)Math.Clamp(c.drive.gear, 0, 9), show = show };
            if (c.boosting) o.flags |= CarFlags.Boost; if (c.flapOpen) o.flags |= CarFlags.Flap; if (c.handbrake || Math.Abs(c.slide) > .16f && c.speed > 8) o.flags |= CarFlags.Drift; if (c.reversing) o.flags |= CarFlags.Back; if (c.airborne) o.flags |= CarFlags.Air; return o;
        }

        /// <summary>The best guess of where the car is some seconds later. map: then a car on the ground stays on it, over every hill and hole.</summary>
        public void Forward(OpenMap map, float seconds, float gain = 0)
        {
            time = unchecked(time + (int)MathF.Round(seconds * 1000)); float left = Math.Clamp(seconds, 0, Most); if (left < 1e-4f) return; bool ground = OnGround; float before = map != null && ground ? map.Height(place.X, place.Z, place.Y + 1) : 0, turn = 0, was = place.Y;
            while (left > 1e-4f)
            {
                float dt = Math.Min(left, .04f); left -= dt; float a = spin * dt; turn += a; float cs = MathF.Cos(a), sn = MathF.Sin(a); speed = new Vector3(speed.X * cs + speed.Z * sn, speed.Y, speed.Z * cs - speed.X * sn); if (gain != 0) { float v = MathF.Sqrt(speed.X * speed.X + speed.Z * speed.Z); if (v > .5f) { float to = Math.Max(0, v + gain * dt) / v; speed.X *= to; speed.Z *= to; } gain *= MathF.Exp(-dt / .3f); }
                place.X += speed.X * dt; place.Z += speed.Z * dt; if (!ground) { place.Y += speed.Y * dt; speed.Y -= 9.81f * dt; } else if (map == null) place.Y += speed.Y * dt; spin *= MathF.Exp(-dt / 1.1f);
            }
            if (map != null && ground) place.Y = was + Math.Clamp(map.Height(place.X, place.Z, was + 1.5f) - before, -4, 4); else if (map != null) place.Y = Math.Max(place.Y, map.Height(place.X, place.Z, was + 1) - .05f);
            if (turn != 0) turned = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn) * turned);
        }
        /// <summary>Nobody guesses further than this, in seconds.</summary>
        public const float Most = 1.0f;
    }

    /// <summary>Shows the car of somebody else in the open world: guesses from the last news where it is now, and wipes out the mistake of the guess softly when better news come.</summary>
    public sealed class RoverFollower
    {
        readonly OpenMap map; RoverState last; float gain; Vector3 off; Quaternion bent = Quaternion.Identity; double at; const float Soft = .15f; public bool Has { get; private set; } public RoverState Last => last;
        public RoverFollower(OpenMap map) => this.map = map;
        public void Clear() { Has = false; off = Vector3.Zero; bent = Quaternion.Identity; gain = 0; }

        /// <summary>now: the time of the server. True when the car had to jump.</summary>
        public bool Take(in RoverState news, double now)
        {
            if (!news.Sound || Has && Plains.Since(last.time, news.time) <= 0) return false; bool jump = !Has; if (Has)
            {
                var was = At(now); float dt = Plains.Since(last.time, news.time) / 1000f, v0 = last.speed.Length(), v1 = news.speed.Length(), got = dt < .5f ? Math.Clamp((v1 - v0) / dt, -40, 22) : 0; gain = v1 < 2 ? 0 : gain + (got - gain) * .5f; var fresh = news; fresh.Forward(map, Plains.Since(news.time, Plains.Stamp(now)) / 1000f, gain); off = was.place - fresh.place; bent = Quaternion.Normalize(was.turned * Quaternion.Conjugate(fresh.turned)); if (off.LengthSquared() > 14 * 14 || Math.Abs(off.Y) > 5) { off = Vector3.Zero; bent = Quaternion.Identity; gain = 0; jump = true; }
            }
            last = news; at = now; Has = true; return jump;
        }
        public RoverState At(double now)
        {
            var o = last; o.Forward(map, Plains.Since(last.time, Plains.Stamp(now)) / 1000f, gain); float k = MathF.Exp(-(float)Math.Max(0, now - at) / 1000 / Soft); if (k > .002f) { o.place += off * k; o.turned = Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, bent.W < 0 ? new Quaternion(-bent.X, -bent.Y, -bent.Z, -bent.W) : bent, k) * o.turned); } return o;
        }
        /// <summary>Seconds since the last news were true.</summary>
        public float Age(double now) => Has ? Plains.Since(last.time, Plains.Stamp(now)) / 1000f : 999;
    }
}
