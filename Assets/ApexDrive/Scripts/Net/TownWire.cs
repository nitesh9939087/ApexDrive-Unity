using System;
using System.Collections.Generic;
using System.Numerics;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    /// <summary>
    /// What game and server tell each other about what they understand. Neither says anything about it in older versions: then the level is 0, races, login and the
    /// open world are as they always were, and there are no cars of the town, no talk and no police between people.
    /// </summary>
    public static class Able
    {
        /// <summary>0: from before all this. 1: town, talk, roles, street races and lifts.</summary>
        public const byte Level = 1;
        /// <summary>The version in words, for who keeps the server.</summary>
        public const string Word = "3.0";
    }

    /// <summary>A car of the town, which all people of a world see at the same place. 11 bytes.</summary>
    public struct TownCar
    {
        /// <summary>Its number in the town, what it is, its paint, and a small number that changes when another car gets this number.</summary>
        public byte number, ride, coat, life;
        /// <summary>place: where it is. way: radians from north, turn: how fast that changes. Who has been hit slides with speed along slide, which need not be its way.</summary>
        public Vector3 place; public float way, turn, speed, slide; public bool brakes, loose, hoots;
        public const int Bytes = 11, GoneBytes = 2; const byte Gone_ = 255;

        public void Write(NetDataWriter w)
        {
            w.Put(number); w.Put((byte)(ride & 31 | (life & 7) << 5)); w.Put((byte)(coat & 31 | (brakes ? 32 : 0) | (loose ? 64 : 0) | (hoots ? 128 : 0)));
            w.Put((ushort)Math.Clamp(MathF.Round((place.X + 1024) * 32), 0, 65535)); w.Put((ushort)Math.Clamp(MathF.Round((place.Z + 1024) * 32), 0, 65535)); w.Put((byte)Math.Clamp(MathF.Round((place.Y + 24) * 1.25f), 0, 255));
            int a = (int)MathF.Round(way / (2 * MathF.PI) * 1024) & 1023, t = loose ? (int)MathF.Round(slide / (2 * MathF.PI) * 64) & 63 : (int)Math.Clamp(MathF.Round(turn * 20), -31, 31) + 32;
            w.Put((ushort)(a | t << 10)); w.Put((byte)Math.Clamp(MathF.Round(speed * 6), 0, 255));
        }
        /// <summary>This car is out of sight or no longer there.</summary>
        public static void WriteGone(NetDataWriter w, byte number) { w.Put(number); w.Put(Gone_); }
        /// <summary>False: the car with this number is gone.</summary>
        public static bool Read(NetDataReader r, out TownCar c)
        {
            c = new TownCar { number = r.GetByte() }; byte b = r.GetByte(); if (b == Gone_) return false; c.ride = (byte)(b & 31); c.life = (byte)(b >> 5); b = r.GetByte(); c.coat = (byte)(b & 31); c.brakes = (b & 32) != 0; c.loose = (b & 64) != 0; c.hoots = (b & 128) != 0;
            c.place.X = r.GetUShort() / 32f - 1024; c.place.Z = r.GetUShort() / 32f - 1024; c.place.Y = r.GetByte() / 1.25f - 24; int a = r.GetUShort(); c.way = (a & 1023) * (2 * MathF.PI / 1024); int t = a >> 10; if (c.loose) c.slide = t * (2 * MathF.PI / 64); else c.turn = (t - 32) / 20f; c.speed = r.GetByte() / 6f; return true;
        }

        /// <summary>Nobody guesses further than this, in seconds.</summary>
        public const float Most = .9f;
        /// <summary>The best guess of where it is some seconds later.</summary>
        public void Forward(float seconds)
        {
            float t = Math.Clamp(seconds, 0, Most); if (loose) { float l = speed * (1 - MathF.Exp(-2.6f * t)) / 2.6f; place.X += MathF.Sin(slide) * l; place.Z += MathF.Cos(slide) * l; speed *= MathF.Exp(-2.6f * t); return; }
            if (Math.Abs(turn) < .02f) { place.X += MathF.Sin(way) * speed * t; place.Z += MathF.Cos(way) * speed * t; way += turn * t; return; }
            // Along a bend, which it has left after a second or so.
            float s = Math.Min(t, 1.2f), b = way + turn * s, r = speed / turn; place.X += (MathF.Cos(way) - MathF.Cos(b)) * r; place.Z += (MathF.Sin(b) - MathF.Sin(way)) * r; way = b;
        }
        public bool Sound => ride < Rides.All.Length;
    }

    /// <summary>Somebody has run into a car of the town: where it stood then, and how it slides away from there. His phone has worked that out with its physics; the server looks whether it can be.</summary>
    public struct TownHit
    {
        public byte number, life; public float x, z, way, speedX, speedZ, spin;
        static short S(float v, float k) => (short)Math.Clamp(MathF.Round(v * k), -32767, 32767);
        public void Write(NetDataWriter w) { w.Put(number); w.Put(life); w.Put(S(x, 30)); w.Put(S(z, 30)); w.Put(S(way, 10000)); w.Put(S(speedX, 200)); w.Put(S(speedZ, 200)); w.Put(S(spin, 2000)); }
        public static TownHit Read(NetDataReader r) => new TownHit { number = r.GetByte(), life = r.GetByte(), x = r.GetShort() / 30f, z = r.GetShort() / 30f, way = r.GetShort() / 10000f, speedX = r.GetShort() / 200f, speedZ = r.GetShort() / 200f, spin = r.GetShort() / 2000f };
    }

    /// <summary>
    /// The cars of the town as the server tells of them, on the phone. They are put into the streets of the phone in the places of its own cars, so that everything there (the
    /// picture, the bodies that one can run into, people who wait at a kerb) works with them as it does when one drives alone. Nothing is made anew while one drives.
    /// </summary>
    public sealed class TownMirror
    {
        sealed class One { public TownCar last; public bool on; public double stamp, at, heard; public float offX, offZ, offWay; public int born, place = -1; }
        readonly One[] all = new One[128]; int count; const float Soft = .22f; double stepped;
        /// <summary>For each car of the streets: which car of the town it shows.</summary>
        int[] shows = new int[0];
        public TownMirror() { for (int i = 0; i < all.Length; i++) all[i] = new One(); }
        /// <summary>So many cars of the town are known here.</summary>
        public int Count { get { int n = 0; foreach (var o in all) if (o.on) n++; return n; } }
        /// <summary>News of one car. time: when it was there, now: both by the clock of the server, in ms.</summary>
        public long news;

        public void Clear() { foreach (var o in all) { o.on = false; o.place = -1; } for (int i = 0; i < shows.Length; i++) shows[i] = -1; }
        public void Gone(byte number) { if (number < all.Length) all[number].on = false; }

        public void Take(in TownCar c, double time, double now)
        {
            if (c.number >= all.Length || !c.Sound) return; var o = all[c.number]; news++; if (o.on && o.last.life == c.life && o.last.ride == c.ride)
            {
                if (time <= o.stamp) return; var was = At(o, now); o.last = c; o.stamp = time; o.heard = now; o.at = now; o.offX = o.offZ = o.offWay = 0; var fresh = At(o, now); o.offX = was.place.X - fresh.place.X; o.offZ = was.place.Z - fresh.place.Z; o.offWay = Walker.Turn(was.way - fresh.way);
                if (o.offX * o.offX + o.offZ * o.offZ > 12 * 12) o.offX = o.offZ = o.offWay = 0; return;
            }
            o.last = c; o.on = true; o.stamp = time; o.at = o.heard = now; o.offX = o.offZ = o.offWay = 0; o.born = ++count; o.place = -1;
        }

        static TownCar At(One o, double now)
        {
            var c = o.last; c.Forward((float)(now - o.stamp) / 1000); float k = MathF.Exp(-(float)Math.Max(0, now - o.at) / 1000 / Soft); if (k > .004f) { c.place.X += o.offX * k; c.place.Z += o.offZ * k; c.way += o.offWay * k; } return c;
        }
        /// <summary>Where a car of the town is now. False: it is not known here.</summary>
        public bool At(byte number, double now, out TownCar c) { var o = all[number]; c = o.on ? At(o, now) : default; return o.on; }

        /// <summary>Which car of the town stands in this place of the streets. False: none.</summary>
        public bool Of(int place, out byte number, out byte life) { number = life = 0; if (place < 0 || place >= shows.Length || shows[place] < 0) return false; number = (byte)shows[place]; life = all[number].last.life; return all[number].on; }

        /// <summary>Puts all cars where they are now. eye: the person; what is near to him lies on the ground of the map.</summary>
        public void Feed(Streets s, Vector3 eye, double now)
        {
            if (shows.Length != s.cars.Length) { shows = new int[s.cars.Length]; for (int i = 0; i < shows.Length; i++) shows[i] = -1; }
            float dt = Math.Clamp((float)(now - stepped) / 1000, 0, .1f); stepped = now;
            for (int i = 0; i < shows.Length; i++)
            {
                int k = shows[i]; if (k < 0) continue; var o = all[k]; if (o.on && now - o.heard > 3500) o.on = false;
                if (!o.on || o.place != i || !s.cars[i].on || s.cars[i].born != o.born) { if (s.cars[i].born == o.born || !o.on) s.cars[i].on = false; if (o.place == i) o.place = -1; shows[i] = -1; }
            }
            for (int k = 0; k < all.Length; k++)
            {
                var o = all[k]; if (!o.on || o.place >= 0) continue; if (now - o.heard > 3500) { o.on = false; continue; } int free = -1; for (int i = 0; i < shows.Length; i++) if (shows[i] < 0) { free = i; break; } if (free < 0) break;
                var m = s.cars[free]; m.on = true; m.born = o.born; m.ride = Rides.All[o.last.ride]; m.coat = o.last.coat; m.roll = m.brake = m.sideways = 0; m.loose = false; m.looseFor = 0; shows[free] = k; o.place = free; var a = At(o, now); m.place = new Vector3(a.place.X, s.map.Height(a.place.X, a.place.Z, a.place.Y + 1.2f), a.place.Z); m.ahead = Ahead(a.way); m.speed = a.speed;
            }
            s.hoot = null; for (int i = 0; i < shows.Length; i++)
            {
                if (shows[i] < 0) continue; var o = all[shows[i]]; var m = s.cars[i]; var a = At(o, now);
                // The own phone has just pushed it: its physics lead for a moment, until the server tells of the knock too.
                if (m.loose)
                {
                    m.looseFor -= dt; m.brake = 1; m.speed = 0; if (m.looseFor > 0) continue;
                    m.loose = false; o.offX = o.offZ = o.offWay = 0; a = At(o, now); o.offX = m.place.X - a.place.X; o.offZ = m.place.Z - a.place.Z; o.offWay = Walker.Turn(MathF.Atan2(m.ahead.X, m.ahead.Z) - a.way); o.at = now; a = At(o, now);
                }
                float dx = a.place.X - eye.X, dz = a.place.Z - eye.Z, d = dx * dx + dz * dz, v = a.loose ? 0 : a.speed; float y = d < 130 * 130 ? s.map.Height(a.place.X, a.place.Z, Math.Abs(m.place.Y - a.place.Y) < 3 ? m.place.Y + 1 : a.place.Y + 1.2f) : m.place.Y + Math.Clamp(a.place.Y - m.place.Y, -4 * dt, 4 * dt);
                m.place = new Vector3(a.place.X, y, a.place.Z); m.ahead = Ahead(a.way); m.speed = v; m.brake = a.brakes || a.loose ? 1 : 0; m.roll += v * dt / m.ride.radius; m.sideways += (a.turn * v - m.sideways) * (1 - MathF.Exp(-5 * dt)); if (a.hoots && d < 40 * 40) s.hoot = m;
            }
        }
        static Vector3 Ahead(float way) => new Vector3(MathF.Sin(way), 0, MathF.Cos(way));
    }
}
