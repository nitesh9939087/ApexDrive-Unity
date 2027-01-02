using System;
using System.Collections.Generic;
using LiteNetLib.Utils;

namespace ApexDrive.Net
{
    /// <summary>What phone and server say to each other. Both are built from this file. Plain C# without Unity.</summary>
    public static class Wire
    {
        /// <summary>Goes up when an old game and a new server no longer understand each other.</summary>
        public const ushort Version = 1;
        public const string Hello = "apex-drive";
        public const int Port = 7777, MostCars = 12, MostPlayers = 12, NameMost = 12, Skies = 5, ByPoints = Skies;
        /// <summary>So often a second a phone sends its car, and the server sends all cars.</summary>
        public const int Beat = 30;
        /// <summary>News of a car that far away along the road, in metres, are told with each beat, or only with each second, third or sixth: nobody sees the difference, and server and phones have less to do.</summary>
        public static int Every(float metres) { metres = Math.Abs(metres); return metres < 80 ? 1 : metres < 200 ? 2 : metres < 500 ? 3 : 6; }
        /// <summary>Who does not drive in a quick race makes room for others so many ms after GO. From IdleWarn on the phone says so.</summary>
        public const int IdleMost = 90000, IdleWarn = 60000;
        public static readonly int[] Laps = { 1, 2, 3, 5, 8 };
        public static readonly string[] Phrases = { "HELLO!", "GOOD LUCK", "NICE RACE", "SORRY!", "ONE MORE?", "WELL DRIVEN" };

        /// <summary>Place number p (0 is the first row) on the painted grid.</summary>
        public static void GridPlace(Track t, int p, out float s, out float x) { s = t.grid - p * 8; x = p % 2 == 0 ? 2 : -2; }
        /// <summary>The number of a list of best laps. ByPoints is the one of all drivers by points.</summary>
        public static int Board(int track, int sky) => track << 4 | sky;

        /// <summary>A name of simple letters that every phone can show.</summary>
        public static string CleanName(string raw)
        {
            var b = new System.Text.StringBuilder(NameMost);
            foreach (char c in (raw ?? "").ToUpperInvariant())
            {
                if (b.Length >= NameMost) break;
                if (c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || (c == ' ' || c == '_' || c == '-') && b.Length > 0) b.Append(c);
            }
            var s = b.ToString().Trim(); return s.Length == 0 ? "RACER" : s;
        }

        /// <summary>A number for circuits: phone and server must have the same ones. New circuits only come at the end, so a server can tell from it how many of them an older phone knows.</summary>
        public static uint Mark(params byte[][] files) { uint h = 2166136261; foreach (var file in files) foreach (byte b in file) h = (h ^ b) * 16777619; return h; }
    }

    public enum FromPhone : byte { Time = 1, State, Profile, Quick, Create, Join, Leave, Ready, Rules, Start, Back, Say, Board, Login, Face, Keep, Roam, Rove, Call, Able, Hit, Talk, Report, Duty, Dash, Lift }
    public enum FromServer : byte { Time = 1, Cars, Welcome, Room, NoRoom, Race, Resume, Finished, Result, Say, Board, Refused, Crowd, Around, Score, Login, Faces, BoardFaces, Face, Kept, Roamers, Rovers, Dots, Called, Able, Town, Near, Talked, Duties, Hold, Arrest, Dash, Lift }      // Roam and what follows: the open world, see OpenWire.cs. New ones go to the end: who does not know them passes over them

    /// <summary>
    /// The small photo of a driver who has logged in with Telegram: a JPEG that travels as it is. Its number is made from its bytes, so a phone
    /// asks only for photos that it has never seen. 0: none.
    /// </summary>
    public static class Photo
    {
        public const int MostBytes = 40000, MostSide = 640;
        public static uint Number(byte[] jpg) => jpg == null || jpg.Length == 0 ? 0 : Math.Max(1, Wire.Mark(jpg));
        /// <summary>Looks at the head of the file only: a JPEG, not too large, and its picture not either. Everything else is thrown away before anybody unpacks it.</summary>
        public static bool Good(byte[] b)
        {
            if (b == null || b.Length < 100 || b.Length > MostBytes || b[0] != 0xFF || b[1] != 0xD8) return false;
            for (int i = 2; i + 9 < b.Length;)
            {
                if (b[i] != 0xFF) return false; int kind = b[i + 1]; if (kind == 0xFF) { i++; continue; } if (kind == 0xD9 || kind == 0xDA || kind >= 0xD0 && kind <= 0xD7 || kind == 1) return false;
                if (kind >= 0xC0 && kind <= 0xCF && kind != 0xC4 && kind != 0xC8 && kind != 0xCC) { int h = b[i + 5] << 8 | b[i + 6], w = b[i + 7] << 8 | b[i + 8]; return w >= 16 && h >= 16 && w <= MostSide && h <= MostSide; } i += 2 + (b[i + 2] << 8 | b[i + 3]);
            }
            return false;
        }
    }

    /// <summary>
    /// What somebody has reached in the game: coins, cars, upgrades, records. For who has logged in the server keeps it, a text that only the game
    /// understands, with a number that goes up each time. A phone that comes with an older number gets the newer text back and puts both together.
    /// </summary>
    public static class Progress
    {
        public const int MostBytes = 60000;
        public static bool Good(byte[] b) => b != null && b.Length > 1 && b.Length <= MostBytes && b[0] == '{' && b[b.Length - 1] == '}';
    }

    /// <summary>Why something did not work.</summary>
    public enum Refusal : byte { None, OldGame, OldServer, OtherCircuit, Full, NoSuchRoom, RoomFull, RaceRunning, TooFast, ReplacedByOtherPhone, Idle, Closing, Away }

    /// <summary>What a phone wants of its login, and how it stands. Code: Telegram has to be opened with it. Stopped: refused there, or too old.</summary>
    public enum LoginWish : byte { Tell, Begin, Out }
    public enum LoginState : byte { Out, Code, In, NoBot, Stopped }

    /// <summary>The login with Telegram: the phone opens the bot with a code that is good once, and there its owner says yes.</summary>
    public struct LoginNews
    {
        /// <summary>who: the name in Telegram. name: what the driver is called from now on, empty when nothing changes.</summary>
        public LoginState state; public string bot, code, who, name; public byte number;
        public void Write(NetDataWriter w) { w.Put((byte)state); w.Put(bot ?? "", 40); w.Put(code ?? "", 64); w.Put(number); w.Put(who ?? "", Wire.NameMost); w.Put(name ?? "", Wire.NameMost); }
        public static LoginNews Read(NetDataReader r) => new LoginNews { state = (LoginState)r.GetByte(), bot = r.GetString(40), code = r.GetString(64), number = r.GetByte(), who = r.GetString(Wire.NameMost), name = r.GetString(Wire.NameMost) };
        static bool Plain(string t, int most) { if (string.IsNullOrEmpty(t) || t.Length > most) return false; foreach (char c in t) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-')) return false; return true; }
        /// <summary>The address that opens the bot in Telegram, null when something is wrong with it.</summary>
        public string Link => state == LoginState.Code && Plain(bot, 40) && Plain(code, 64) ? "https://t.me/" + bot + "?start=" + code : null;
    }

    public enum Phase : byte { Waiting, Racing, Over }

    /// <summary>What the host of a room chooses.</summary>
    public struct Rules
    {
        public byte laps, sky, track;     // track: see Tracks.cs. It travels in the upper half of the byte of the sky, where phones from before the second circuit find the 0 that they know
        public static Rules Default => new Rules { laps = 2 };
        public void Write(NetDataWriter w) { w.Put(laps); w.Put((byte)(sky | track << 4)); w.Put((byte)Wire.MostCars); w.Put((byte)1); w.Put(false); }     // the last three: cars and computers of games from before there were only people
        public static Rules Read(NetDataReader r) { var a = new Rules { laps = r.GetByte() }; byte both = r.GetByte(); a.sky = (byte)(both & 15); a.track = (byte)(both >> 4); r.GetByte(); r.GetByte(); r.GetBool(); return a.Checked(); }
        public Rules Checked()
        {
            var a = this; if (Array.IndexOf(Wire.Laps, a.laps) < 0) a.laps = 2;
            a.sky = Math.Min(a.sky, (byte)(Wire.Skies - 1)); if (a.track >= Tracks.All.Length) a.track = 0; return a;
        }
    }

    /// <summary>Who somebody is and what they drive.</summary>
    public struct Profile
    {
        public string name; public byte car, paint;
        public void Write(NetDataWriter w) { w.Put(name ?? "", Wire.NameMost); w.Put(car); w.Put(paint); }
        public static Profile Read(NetDataReader r) => new Profile { name = Wire.CleanName(r.GetString(Wire.NameMost)), car = r.GetByte(), paint = r.GetByte() };
    }

    public sealed class Member
    {
        public ushort id; public Profile who; public ushort rating, ping; public bool ready;
        public void Write(NetDataWriter w) { w.Put(id); who.Write(w); w.Put(rating); w.Put(ping); w.Put(ready); }
        public static Member Read(NetDataReader r) => new Member { id = r.GetUShort(), who = Profile.Read(r), rating = r.GetUShort(), ping = r.GetUShort(), ready = r.GetBool() };
    }

    public sealed class RoomInfo
    {
        public string code; public bool open; public Phase phase; public ushort host; public Rules rules;
        public long startsAt;                        // time of the server in ms, 0: nobody counts down
        public readonly List<Member> members = new List<Member>();
        public void Write(NetDataWriter w)
        {
            w.Put(code, 8); w.Put(open); w.Put((byte)phase); w.Put(host); rules.Write(w); w.Put(startsAt); w.Put((byte)members.Count); foreach (var m in members) m.Write(w);
        }
        public static RoomInfo Read(NetDataReader r)
        {
            var o = new RoomInfo { code = r.GetString(8), open = r.GetBool(), phase = (Phase)r.GetByte(), host = r.GetUShort(), rules = Rules.Read(r), startsAt = r.GetLong() }; int n = r.GetByte(); for (int i = 0; i < n; i++) o.members.Add(Member.Read(r)); return o;
        }
    }

    /// <summary>One car on the grid. Its place in the list is its number for the whole race.</summary>
    public struct Starter
    {
        public ushort id; public Profile who; public ushort rating;
        public void Write(NetDataWriter w) { w.Put(id); who.Write(w); w.Put(rating); w.Put(false); }      // false: not a computer, for older games
        public static Starter Read(NetDataReader r) { var o = new Starter { id = r.GetUShort(), who = Profile.Read(r), rating = r.GetUShort() }; r.GetBool(); return o; }
    }

    public sealed class RaceInfo
    {
        public byte race, mine; public Rules rules; public long goAt; public ushort hold;     // hold: ms from the fifth light to GO
        public readonly List<Starter> grid = new List<Starter>();
        public const int LightEvery = 700;
        public void Write(NetDataWriter w) { w.Put(race); w.Put(mine); rules.Write(w); w.Put(goAt); w.Put(hold); w.Put((byte)grid.Count); foreach (var g in grid) g.Write(w); }
        public static RaceInfo Read(NetDataReader r)
        {
            var o = new RaceInfo { race = r.GetByte(), mine = r.GetByte(), rules = Rules.Read(r), goAt = r.GetLong(), hold = r.GetUShort() }; int n = r.GetByte(); for (int i = 0; i < n; i++) o.grid.Add(Starter.Read(r)); return o;
        }
        /// <summary>How many lights are on, t ms after GO (before it: below zero).</summary>
        public int Lights(double t) => t >= 0 ? 0 : Math.Clamp((int)Math.Floor((t + hold + 5 * LightEvery) / LightEvery) + 1, 0, 5);
    }

    [Flags] public enum CarMarks : byte { None = 0, Finished = 1, Away = 4, Gone = 8 }        // Away: the computer drives for a moment; Gone: the car is no longer on the road

    /// <summary>A car as the server tells it to everybody.</summary>
    public struct CarNews
    {
        public byte car; public sbyte laps; public CarMarks marks; public CarState state;     // laps: whole laps behind it, -1 before the line
        public void Write(NetDataWriter w, int now) { w.Put(car); w.Put(laps); w.Put((byte)marks); w.Put((ushort)Math.Clamp(now - state.time, 0, 65535)); state.WriteBody(w); }
        public static CarNews Read(NetDataReader r, int now) { var o = new CarNews { car = r.GetByte(), laps = r.GetSByte(), marks = (CarMarks)r.GetByte() }; int age = r.GetUShort(); o.state = CarState.ReadBody(r); o.state.time = now - age; return o; }
    }

    public sealed class ResultRow
    {
        public byte car; public int time, best; public short change; public ushort rating;   // time 0: did not finish. ms
        public void Write(NetDataWriter w) { w.Put(car); w.Put(time); w.Put(best); w.Put(change); w.Put(rating); w.Put(false); }
        public static ResultRow Read(NetDataReader r) { var o = new ResultRow { car = r.GetByte(), time = r.GetInt(), best = r.GetInt(), change = r.GetShort(), rating = r.GetUShort() }; r.GetBool(); return o; }
    }

    /// <summary>One line of a board. By laps, ms is the lap; by points, the number of won races.</summary>
    public sealed class BoardRow
    {
        public string name; public int ms; public ushort rating; public bool mine; public ushort place; public uint photo;      // photo: comes in a message of its own (BoardFaces), older phones do not know it
        public void Write(NetDataWriter w) { w.Put(name, Wire.NameMost); w.Put(ms); w.Put(rating); w.Put(mine); w.Put(place); }
        public static BoardRow Read(NetDataReader r) => new BoardRow { name = r.GetString(Wire.NameMost), ms = r.GetInt(), rating = r.GetUShort(), mine = r.GetBool(), place = r.GetUShort() };
    }

    /// <summary>Points of a driver and the rank they give.</summary>
    public static class Rank
    {
        public const int Start = 1000;
        static readonly int[] from = { 0, 1050, 1150, 1300, 1450, 1650, 1900 };
        public static readonly string[] Names = { "BRONZE", "SILVER", "GOLD", "PLATINUM", "DIAMOND", "CROWN", "ACE" };
        public static int Of(int rating) { int i = from.Length - 1; while (i > 0 && rating < from[i]) i--; return i; }
        public static string Name(int rating) => Names[Of(rating)];
    }
}
