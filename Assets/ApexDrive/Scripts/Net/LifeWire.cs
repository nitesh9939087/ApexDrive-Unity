using System;
using System.Collections.Generic;
using System.Numerics;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    /// <summary>Who hears what somebody writes: those within some metres, or everybody in this world. Word: not from a person, but from the server.</summary>
    public enum Talk : byte { Near, World, Word }

    /// <summary>What somebody is in the life of the open world, for all others to see. Three bytes.</summary>
    public struct Role : IEquatable<Role>
    {
        /// <summary>job: a number of Job. stars: how much the police want him, 0 to 5. badge: the server counts him as an officer.</summary>
        public byte job, stars, level; public bool siren, badge;
        public void Write(NetDataWriter w) { w.Put((byte)(job & 31 | (siren ? 32 : 0) | (badge ? 64 : 0))); w.Put((byte)Math.Min(stars, (byte)5)); w.Put(level); }
        public static Role Read(NetDataReader r) { byte a = r.GetByte(); return new Role { job = (byte)(a & 31), siren = (a & 32) != 0, badge = (a & 64) != 0, stars = Math.Min(r.GetByte(), (byte)5), level = r.GetByte() }; }
        public bool Equals(Role o) => job == o.job && stars == o.stars && level == o.level && siren == o.siren && badge == o.badge; public override bool Equals(object o) => o is Role r && Equals(r); public override int GetHashCode() => job | stars << 8 | level << 16;
    }

    /// <summary>The rules of the police among people. The server keeps to them; they stand here so that the phone can show them.</summary>
    public static class Force
    {
        /// <summary>So many officers a world has at most; who works as one beyond that only drives the car.</summary>
        public const int MostOfficers = 10;
        /// <summary>Metres, ms, metres a second: how near an officer has to be, for how long the other one has to stand, and what still counts as standing.</summary>
        public const float Reach = 10, Loses = 15, Stands = 2.2f, Flees = 4.2f; public const int Takes = 4000;
        /// <summary>ms: the same two people only once in so long, and how long somebody is left alone after he was let go.</summary>
        public const int PairRest = 600000, Peace = 30000;
        /// <summary>ms that an officer must have been on duty before it counts, and how long nobody is rewarded for anything after he was suddenly somewhere else.</summary>
        public const int Settled = 5000, JumpRest = 10000;
        /// <summary>What an arrest brings the officer, in coins.</summary>
        public static int Pay(int stars) => 80 + 40 * Math.Clamp(stars, 1, 5);
    }

    public enum DashAsk : byte { Ask, Yes, No, Leave }
    /// <summary>Asked: somebody wants to race. Route: both have said yes, here are the gates. Gate: somebody is through one more. Over: it is decided. No: it does not come about.</summary>
    public enum DashStep : byte { Asked, Route, Gate, Over, No }
    public enum DashWhy : byte { None, Busy, TooFar, NoCar, NoRoad, SaidNo, Left, TimeUp, Jumped }

    /// <summary>News of a street race between two people.</summary>
    public struct DashNews
    {
        /// <summary>who, other: the two people by their slots; in Gate who is through, in Over who has won (255: nobody). gate: so many gates he has behind him. ms: his time.</summary>
        public DashStep step; public byte who, other, gate; public DashWhy why; public double goAt; public int ms; public ushort prize;
        /// <summary>ms: to answer, from the yes to GO, how long the slower one may still drive, and the longest race of all.</summary>
        public const int Answer = 15000, Countdown = 5000, LastCall = 25000, Longest = 240000; public const int Prize = 150; public const float Meet = 70;

        public void Write(NetDataWriter w, List<Dash.Gate> gates)
        {
            w.Put((byte)step); w.Put(who); w.Put(other); switch (step)
            {
                case DashStep.Route: w.Put(goAt); w.Put((byte)gates.Count); foreach (var g in gates) { w.Put((short)MathF.Round(g.place.X * 16)); w.Put((short)MathF.Round(g.place.Z * 16)); w.Put((short)MathF.Round(g.place.Y * 32)); w.Put((byte)((int)MathF.Round(g.way / (2 * MathF.PI) * 256) & 255)); w.Put((byte)MathF.Round(g.half * 10)); } break;
                case DashStep.Gate: w.Put(gate); w.Put(ms); break;
                case DashStep.Over: w.Put((byte)why); w.Put(ms); w.Put(prize); break;
                case DashStep.No: w.Put((byte)why); break;
            }
        }
        public static DashNews Read(NetDataReader r, List<Dash.Gate> gates)
        {
            var o = new DashNews { step = (DashStep)r.GetByte(), who = r.GetByte(), other = r.GetByte() }; switch (o.step)
            {
                case DashStep.Route: o.goAt = r.GetDouble(); int n = r.GetByte(); gates.Clear(); for (int i = 0; i < n; i++) { float x = r.GetShort() / 16f, z = r.GetShort() / 16f, y = r.GetShort() / 32f; gates.Add(new Dash.Gate { place = new Vector3(x, y, z), way = r.GetByte() * (2 * MathF.PI / 256), half = r.GetByte() / 10f }); } break;
                case DashStep.Gate: o.gate = r.GetByte(); o.ms = r.GetInt(); break;
                case DashStep.Over: o.why = (DashWhy)r.GetByte(); o.ms = r.GetInt(); o.prize = r.GetUShort(); break;
                case DashStep.No: o.why = (DashWhy)r.GetByte(); break;
            }
            return o;
        }
    }

    public enum LiftAsk : byte { Ask, Yes, No, Out }
    /// <summary>Asked: somebody stands beside the car and wants to come along. In, Out: who sits in whose car, and who no longer does. No: the driver does not want to, or it cannot be.</summary>
    public enum LiftStep : byte { Asked, In, Out, No }
    /// <summary>The rules of a lift: metres, metres a second, ms, and how many come along in one car.</summary>
    public static class Lifts { public const float Reach = 6, Slow = 2.6f; public const int Answer = 15000, Seats = 3; public const byte Nobody = 255; }
}
