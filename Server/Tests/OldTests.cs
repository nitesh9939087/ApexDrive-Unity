using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Numerics;
using ApexDrive.Net;
using ApexDrive.Server;
using LiteNetLib;
using LiteNetLib.Utils;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>
/// Games and servers from before the town (3.0) stay around: a phone is not updated at once, and the server only when its owner runs his command. What the two said to each other then
/// stands here byte by byte, written down from that version, and must be understood for as long as Wire.Version stays what it is.
/// </summary>
public class OldTests(ITestOutputHelper say)
{
    static byte[] Hex(string s) => Convert.FromHexString(s); static byte[] Of(Action<NetDataWriter> write) { var w = new NetDataWriter(); write(w); return w.CopyData(); }

    [Fact] public void The_bytes_are_those_of_the_older_version()
    {
        var rover = Hex("40E2010038B841B81E65BC34DC613EE1CC108EF9FEDC05D83954D204"); var s = RoverState.Read(new NetDataReader(rover)); Assert.Equal(123456, s.time); Assert.InRange((s.place - new Vector3(-123.25f, 7.5f, 456.75f)).Length(), 0, .01f); Assert.InRange((s.speed - new Vector3(21.5f, -.5f, -8.25f)).Length(), 0, .01f); Assert.Equal((4, 1234, CarFlags.Drift | CarFlags.Boost), (s.gear, s.show, s.flags)); Assert.Equal(rover, Of(s.Write));
        var card = Hex("072C0107004E49544553481306"); var c = Roamer.Read(new NetDataReader(card)); Assert.Equal((7, 300, "NITESH", 19, 6), (c.slot, c.id, c.who.name, c.who.car, c.who.paint)); Assert.Equal(card, Of(c.Write));
        var race = Hex("030102140C0100B168DE3A000000000903020B000500414E4E410201D204000C00040042454E0003E70300"); var r = RaceInfo.Read(new NetDataReader(race)); Assert.Equal((3, 1, 2, 4, 1, 987654321L, 777), (r.race, r.mine, r.rules.laps, r.rules.sky, r.rules.track, r.goAt, r.hold)); Assert.Equal(new[] { "ANNA", "BEN" }, r.grid.Select(g => g.who.name)); Assert.Equal(race, Of(r.Write));
        var car = Hex("05FF04280000509A44A7F9F401E8035C2B38FFF401140F0602"); var n = CarNews.Read(new NetDataReader(car), 5040); Assert.Equal((5, -1, CarMarks.Away, 5000, 1234.5f, 6, CarFlags.Flap), (n.car, n.laps, n.marks, n.state.time, n.state.s, n.state.gear, n.state.flags)); Assert.Equal(car, Of(w => n.Write(w, 5040)));
        var room = Hex("0600313233343501000B0003120C010003D9000000000000010B000500414E4E410201D2042D0001"); var o = RoomInfo.Read(new NetDataReader(room)); Assert.Equal(("12345", true, 11, 3, 55555L), (o.code, o.open, o.host, o.rules.laps, o.startsAt)); Assert.Equal(45, o.members.Single().ping); Assert.Equal(room, Of(o.Write));
        var login = Hex("01080041706578426F7408006162632D3132332A00000000"); var l = LoginNews.Read(new NetDataReader(login)); Assert.Equal((LoginState.Code, "ApexBot", "abc-123", 42), (l.state, l.bot, l.code, l.number)); Assert.Equal(login, Of(l.Write));
        // And the numbers in front of them: new ones only come behind the last one of then.
        Assert.Equal(new[] { 1, 2, 4, 5, 6, 7, 12, 14, 16, 17, 18, 19 }, new[] { FromPhone.Time, FromPhone.State, FromPhone.Quick, FromPhone.Create, FromPhone.Join, FromPhone.Leave, FromPhone.Say, FromPhone.Login, FromPhone.Keep, FromPhone.Roam, FromPhone.Rove, FromPhone.Call }.Select(x => (int)x)); Assert.Equal(new[] { 1, 2, 3, 4, 6, 9, 16, 20, 21, 22, 23, 24 }, new[] { FromServer.Time, FromServer.Cars, FromServer.Welcome, FromServer.Room, FromServer.Race, FromServer.Result, FromServer.Login, FromServer.Kept, FromServer.Roamers, FromServer.Rovers, FromServer.Dots, FromServer.Called }.Select(x => (int)x)); Assert.Equal(1, Wire.Version);
        Assert.Equal(new[] { "FOLLOW ME!", "RACE?", "MEET AT AIRPORT", "NICE CAR!", "HELLO!", "THANK YOU!" }, Plains.Phrases.Take(Plains.OldPhrases));
    }

    /// <summary>A phone with the older game: nothing but its bytes.</summary>
    sealed class OldPhone : IDisposable
    {
        readonly NetManager net; NetPeer peer; readonly NetDataWriter w = new(); public readonly Dictionary<int, int> heard = new(); public readonly Dictionary<byte, Vector3> cars = new(); public byte slot = 255; public int words = -1, badly; public double offset; public string race; public int size;
        public OldPhone(int port, string name, uint mark)
        {
            var ears = new EventBasedNetListener(); ears.NetworkReceiveEvent += (p, r, c, m) => { try { Hear(r); } catch (Exception) { badly++; } r.Recycle(); }; net = new NetManager(ears) { UpdateTime = 5 }; net.Start(); var token = Guid.NewGuid().ToByteArray();
            w.Put("apex-drive"); w.Put((ushort)1); w.Put(mark); w.Put((byte)16); w.Put(token); w.Put(name, 12); w.Put((byte)3); w.Put((byte)1); peer = net.Connect(new IPEndPoint(IPAddress.Loopback, port), w) as NetPeer;
        }
        public void Say(params object[] what) { w.Reset(); foreach (var o in what) switch (o) { case byte b: w.Put(b); break; case bool b: w.Put(b); break; case int i: w.Put(i); break; case float f: w.Put(f); break; case byte[] b: w.Put(b); break; } peer.Send(w, DeliveryMethod.ReliableOrdered); net.TriggerUpdate(); }
        public void Stands(float x, float z) { int t = Plains.Stamp(Clock.Now); var s = new RoverState { time = t, place = new Vector3(x, 1, z), turned = Quaternion.Identity, gear = 1 }; w.Reset(); w.Put((byte)18); s.Write(w); peer.Send(w, DeliveryMethod.Sequenced); }
        void Hear(NetDataReader r)
        {
            size += r.AvailableBytes; int what = r.GetByte(); heard[what] = heard.GetValueOrDefault(what) + 1; switch (what)
            {
                case 3: r.GetUShort(); r.GetUShort(); r.GetInt(); r.GetInt(); r.GetInt(); r.GetDouble(); r.GetBool(); break;
                case 6: { byte number = r.GetByte(), mine = r.GetByte(), laps = r.GetByte(), sky = r.GetByte(); r.GetByte(); r.GetByte(); r.GetBool(); r.GetLong(); r.GetUShort(); int n = r.GetByte(); race = ""; for (int i = 0; i < n; i++) { r.GetUShort(); race += r.GetString(12) + " "; r.GetByte(); r.GetByte(); r.GetUShort(); r.GetBool(); } break; }
                case 21: { int kind = r.GetByte(); slot = r.GetByte(); int n = r.GetByte(); for (int i = 0; i < n; i++) { byte k = r.GetByte(); r.GetUShort(); r.GetString(12); r.GetByte(); r.GetByte(); if (kind == 2) cars.Remove(k); } break; }
                case 22: { r.GetInt(); int n = r.GetByte(); for (int i = 0; i < n; i++) { byte k = r.GetByte(); r.GetUShort(); cars[k] = new Vector3((r.GetByte() | r.GetByte() << 8 | r.GetByte() << 16) / 4000f - 1200, 0, (r.GetByte() | r.GetByte() << 8 | r.GetByte() << 16) / 4000f - 1200); r.SkipBytes(18); } break; }
                case 24: r.GetByte(); words = r.GetByte(); break;
                default: return;
            }
            if (r.AvailableBytes != 0) badly++;
        }
        public void Poll() => net.PollEvents(); public void Dispose() { peer?.Disconnect(); net.Stop(); }
    }

    [Fact] public void An_older_game_lives_on_with_a_new_server()
    {
        using var w = new World(null, true); var c = World.Land.zones.First(q => q.name == "CITY CENTER"); using var old = new OldPhone(w.lobby.Port, "OLDIE", World.Mark); double next = 0; void Until(Func<bool> yes, double s, string what) => w.Until(() => { old.Poll(); if (Clock.Now > next && old.slot != 255) { next = Clock.Now + 100; old.Stands(c.x, c.z); } return yes(); }, s, what);
        var a = w.Roams("ANNA", Rover.Stands(World.Land, c.x + 8, c.z, 0)); var b = w.Roams("BEN", Rover.Stands(World.Land, c.x - 300, c.z, 0)); Until(() => old.heard.ContainsKey(3), 5, "welcome"); old.Say((byte)17, true); Until(() => old.slot != 255 && old.cars.Count == 2 && a.others.Count == 2, 6, "in the world with the others"); byte slot = old.slot;
        // It sees the new ones and they see it, near and far, and the cars of the town stop for it.
        Until(() => a.others[slot].news > 5, 4, "seen"); Assert.InRange((a.others[slot].car.At(a.net.ServerNow).place - new Vector3(c.x, 1, c.z)).Length(), 0, .1f); Assert.InRange((old.cars[a.slot] - a.now.place with { Y = 0 }).Length(), 0, .1f); Assert.InRange((old.cars[b.slot] - b.now.place with { Y = 0 }).Length(), 0, .1f);
        // Words: its own six, and a seventh that it passes over by itself. What is written, who is wanted and the town are not sent to it at all.
        old.Say((byte)19, (byte)4); Until(() => a.called == 4 && a.calledBy == slot, 3, "its word"); a.net.Call(3); Until(() => old.words == 3, 3, "a word for it"); a.net.Write(Talk.World, "hello"); a.net.Be(new Role { job = (byte)Job.Taxi, level = 3 }); Until(() => b.net.town.Count > 0 && w.lobby.Worlds[0].RoleOf(w.lobby.Of(a.net.id)).level == 3, 5, "the new things go on"); Until(() => a.net.ServerNow > 0, 1, "a moment"); w.Run(.5); old.Poll();
        Assert.Equal(0, old.badly); Assert.All(old.heard.Keys, k => Assert.InRange(k, 1, 25)); Assert.Equal(1, old.heard.GetValueOrDefault(25)); say.WriteLine("It heard " + string.Join(", ", old.heard.OrderBy(k => k.Key).Select(k => (FromServer)k.Key + " " + k.Value)));
        // A question for a race or a lift does not reach it, and the one who asks is told so.
        DashNews? no = null; a.net.DashCame += n => no = n; a.net.AskDash(DashAsk.Ask, slot); Until(() => no is { step: DashStep.No, why: DashWhy.Busy }, 3, "it cannot");
        // And from there into a quick race against a new game.
        old.slot = 255; old.Say((byte)4); var r = w.Phone("CARA"); r.net.Quick(); w.Until(() => { old.Poll(); return old.race != null; }, 8, "a race"); Assert.Contains("OLDIE", old.race); Assert.Contains("CARA", old.race); Assert.Equal(0, old.badly);
    }

    [Fact] public void A_new_game_lives_on_with_an_older_server()
    {
        // The older server: answers as it did then, and notes what it does not know.
        var ears = new EventBasedNetListener(); var net = new NetManager(ears) { UpdateTime = 5 }; var heard = new Dictionary<int, int>(); var w = new NetDataWriter(); int unknown = 0; RoverState rove = default; byte call = 0; ears.ConnectionRequestEvent += q => { Assert.Equal("apex-drive", q.Data.GetString(32)); Assert.Equal(1, q.Data.GetUShort()); Assert.Equal(World.Mark, q.Data.GetUInt()); q.Accept(); }; ears.PeerConnectedEvent += p => { w.Reset(); w.Put((byte)3); w.Put((ushort)9); w.Put((ushort)1111); w.Put(4); w.Put(2); w.Put(7); w.Put(Clock.Now); w.Put(false); p.Send(w, DeliveryMethod.ReliableOrdered); };
        ears.NetworkReceiveEvent += (p, r, ch, m) =>
        {
            int what = r.GetByte(); heard[what] = heard.GetValueOrDefault(what) + 1; switch (what)
            {
                case 1: { double sent = r.GetDouble(); w.Reset(); w.Put((byte)1); w.Put(sent); w.Put(Clock.Now); p.Send(w, DeliveryMethod.Unreliable); break; }
                case 17: { bool on = r.GetBool(); w.Reset(); w.Put(Hex("150005" + "02" + "0509000700" + "4E4955455345"[..12] + "1306" + "072C0107004E49544553481306")); if (on) p.Send(w, DeliveryMethod.ReliableOrdered); break; }
                case 18: rove = RoverState.Read(r); { w.Reset(); w.Put((byte)22); w.Put(Plains.Stamp(Clock.Now)); w.Put((byte)1); w.Put((byte)7); w.Put((ushort)20); w.Put(Hex("38B841B81E65BC34DC613EE1CC108EF9FEDC05D83954D204")); p.Send(w, DeliveryMethod.Unreliable); } break;
                case 19: call = r.GetByte(); break;
                case 3: break; default: unknown++; break;
            }
            r.Recycle();
        };
        Assert.True(net.Start(0)); try
        {
            var a = new Rover("NITESH", 19, Rover.Stands(World.Land, 0, -40, 0)); int roles = 0; a.net.RoleCame += (_, _) => roles++; a.Connect("127.0.0.1:" + net.LocalPort, World.Mark); var end = DateTime.UtcNow.AddSeconds(8); void Until(Func<bool> yes, string what) { while (!yes()) { net.PollEvents(); a.Tick(); Assert.True(DateTime.UtcNow < end, what); System.Threading.Thread.Sleep(1); } }
            Until(() => a.net.link == Link.On && a.net.ClockGood, "connected"); Assert.Equal((0, 1111, 7), (a.net.able, a.net.rating, a.net.crowd)); Assert.False(a.net.HasTown); Until(() => a.inside && a.others.TryGetValue(7, out var o) && o.news > 3, "with the others"); Assert.Equal("NITESH", a.others[7].who.who.name); Assert.Equal(new Vector2(0, -40), new Vector2(rove.place.X, rove.place.Z));
            // Everything new keeps silent there, and the old words go.
            a.net.WantTown(7); a.net.Write(Talk.Near, "hello"); a.net.Be(new Role { job = 2 }); a.net.AskDash(DashAsk.Ask, 7); a.net.AskLift(LiftAsk.Ask, 7); a.net.Report(7); a.net.Hit(default); a.net.Call(5); Until(() => call == 5, "the word"); Assert.Equal(0, unknown); Assert.Equal(0, roles); say.WriteLine("The older server heard " + string.Join(", ", heard.Select(k => (FromPhone)k.Key + " " + k.Value))); a.net.Close();
        }
        finally { net.Stop(); }
    }
}
