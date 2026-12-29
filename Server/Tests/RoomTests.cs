using System;
using System.IO;
using System.Linq;
using ApexDrive.Net;
using ApexDrive.Server;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

static class Some { public static readonly Rules Short = new() { laps = 1, sky = 1 }; }

public class RoomTests
{

    [Fact] public void Friends_meet_with_a_code()
    {
        using var w = new World(); var a = w.Phone("ANNA"); var b = w.Phone("BEN"); a.net.Create(Some.Short); w.Until(() => a.net.room != null, 3, "room"); Assert.Equal(5, a.net.room.code.Length); Assert.False(a.net.room.open); Assert.Equal(a.net.id, a.net.room.host);
        Refusal no = default; b.net.Refused += r => no = r; b.net.Join("00000"); w.Until(() => no == Refusal.NoSuchRoom, 3, "no such room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2 && b.net.room != null, 3, "both there"); Assert.Equal(new[] { "ANNA", "BEN" }, b.net.room.members.Select(m => m.who.name));
        // Only the host decides.
        b.net.SetRules(new Rules { laps = 8 }); b.net.Start(); b.net.Ready(true); w.Until(() => a.net.room.members[1].ready, 3, "ready"); Assert.Equal(1, a.net.room.rules.laps); Assert.Equal(Phase.Waiting, a.net.room.phase);
        byte said = 99; a.net.Said += (id, p) => { if (id == b.net.id) said = p; }; b.net.Say(2); w.Until(() => said == 2, 3, "a word"); a.net.Leave(); w.Until(() => b.net.room.members.Count == 1 && b.net.room.host == b.net.id, 3, "new host"); b.net.Leave(); w.Until(() => !w.lobby.Rooms.Any(), 4, "empty room goes");
    }

    [Fact] public void Quick_race_brings_people_together_and_nobody_else()
    {
        // Alone one waits, however long it takes, also when one is ready.
        using var w = new World(); var a = w.Phone("ANNA"); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); a.net.Ready(true); double from = a.net.ServerNow; w.Until(() => a.net.ServerNow > from + 25000, 6, "some time goes by"); Assert.Null(a.net.race); Assert.Equal(0, a.net.room.startsAt); Assert.Equal(0, a.net.racing);
        var b = w.Phone("BEN"); b.net.Quick(); w.Until(() => b.net.room?.members.Count == 2 && a.net.room.startsAt > 0, 3, "together"); Assert.Equal(a.net.room.code, b.net.room.code); Assert.InRange(a.net.room.startsAt - a.net.ServerNow, 5000, 15100);
        w.Until(() => a.net.race != null && b.net.race != null, 6, "race starts by itself"); Assert.Equal(new[] { "ANNA", "BEN" }, a.net.race.grid.Select(g => g.who.name).Order()); Assert.Equal(a.net.race.goAt, b.net.race.goAt); Assert.NotEqual(a.net.race.mine, b.net.race.mine); double more = a.net.race.rules.track > 0 ? 3000 : 0; Assert.InRange(a.net.RaceNow, -10300 - more, -4000 - more);   // a phone gets more time to bring a circuit that it has not shown yet
        // Somebody who comes now waits, hears that two are driving, and meets them after their race.
        var c = w.Phone("CARA"); c.net.Quick(); w.Until(() => c.net.racing == 2, 3, "it hears of the others"); Assert.NotEqual(a.net.room.code, c.net.room.code); w.Until(() => a.net.resultFinal, 60, "the first race"); w.Until(() => c.net.room.members.Count == 3 && c.net.room.code == a.net.room.code, 5, "all in one room"); Assert.Equal(0, c.net.racing); w.Until(() => c.net.race != null, 6, "the next race"); Assert.Equal(3, c.net.race.grid.Count); w.Until(() => w.lobby.Rooms.Count() == 1, 3, "the empty room goes");
    }

    [Fact] public void Who_gets_out_while_the_clock_runs_stops_it()
    {
        using var w = new World(); var a = w.Phone("ANNA"); var b = w.Phone("BEN"); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); b.net.Quick(); w.Until(() => a.net.room.startsAt > 0, 3, "the clock runs"); b.net.Leave(); w.Until(() => a.net.room.members.Count == 1 && a.net.room.startsAt == 0, 3, "it stands"); double from = a.net.ServerNow; w.Until(() => a.net.ServerNow > from + 16000, 4, "some time goes by"); Assert.Null(a.net.race);
        // A room with a code is for friends: there one may also drive alone.
        a.net.Create(Some.Short); w.Until(() => a.net.room is { open: false }, 3, "own room"); a.net.Start(); w.Until(() => a.net.race != null, 4, "race"); Assert.Single(a.net.race.grid); w.Until(() => a.net.resultFinal, 40, "result"); Assert.Equal(0, a.net.wins); Assert.True(a.net.result.Single().time > 0);
    }

}

public class RaceTests(ITestOutputHelper say)
{
    [Theory, InlineData(0, 0, 0), InlineData(70, 50, .05)]
    public void A_whole_race(int delay, int shake, double loss)
    {
        using var w = new World(); var phones = new[] { ("ANNA", 1.04f), ("BEN", 1f), ("CARA", .96f) }.Select(p => w.Phone(p.Item1, p.Item2, delay == 0 ? null : w.Line(delay, shake, loss))).ToArray(); var a = phones[0]; a.net.Create(Some.Short); w.Until(() => a.net.room != null, 3, "room"); foreach (var p in phones.Skip(1)) p.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 3, 4, "all there"); a.net.Start(); w.Until(() => phones.All(p => p.net.race != null), 4, "race"); Assert.Equal(3, a.net.race.grid.Count);
        double worst = 0; int seen = 0; w.Until(() =>
        {
            // Everybody sees the others where these are on their own phones, at the same moment.
            if (a.net.RaceNow > 15000 && a.crossed == 0) foreach (var p in phones) foreach (var q in phones) if (p != q && q.Car != null && p.Other(q.net.race.mine) is { Has: true } f) { double d = Math.Abs(World.Circuit.Ahead(f.At(p.net.RaceNow).s, q.Car.sim.s)); if (d < 100) { seen++; if (d > worst) worst = d; } } return phones.All(p => p.net.resultFinal && p.net.result.Count == 3);
        }, 45, "result");
        foreach (var p in phones) { var rows = p.net.result; Assert.Equal(a.net.result.Select(r => (r.car, r.time)), rows.Select(r => (r.car, r.time))); var mine = rows.Single(r => r.car == p.net.race.mine); say.WriteLine($"{p.net.race.grid[mine.car].who.name}: {mine.time} ms, own clock {p.crossed:0} ms, ping {p.net.ping}"); Assert.True(Math.Abs(mine.time - p.crossed) < 25, "time of the line"); Assert.InRange(mine.time, 60000, 200000); Assert.Equal(0, mine.change); }
        say.WriteLine($"others were seen up to {worst:0.0} m from their place, {seen} looks"); Assert.True(seen > 100); Assert.Equal(a.net.result.OrderBy(r => r.time).Select(r => r.car), a.net.result.Select(r => r.car)); w.Until(() => a.net.room.phase == Phase.Waiting, 6, "back in the room");
    }

}

public class AwayTests
{
    [Fact] public void Who_loses_the_line_keeps_the_car_and_comes_back()
    {
        using var w = new World(); var line = w.Line(20, 5, 0); var a = w.Phone("ANNA"); var b = w.Phone("BEN", 1, line); a.net.Create(new Rules { laps = 1 }); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null && b.net.RaceNow > 12000, 6, "racing");
        byte car = b.net.race.mine; line.cut = true; w.Until(() => a.net.cars[car].marks.HasFlag(CarMarks.Away), 3, "the computer drives"); double at = b.net.RaceNow; float s = a.net.cars[car].state.s; w.Until(() => a.net.RaceNow > at + 4000, 3, "goes on"); Assert.True(World.Circuit.Ahead(s, a.net.cars[car].state.s) > 60, "the car goes on driving");
        line.cut = false; w.Until(() => !a.net.cars[car].marks.HasFlag(CarMarks.Away), 6, "the person drives again"); w.Until(() => a.net.resultFinal, 30, "result"); Assert.All(a.net.result, r => Assert.True(r.time > 0));
    }

    [Fact] public void A_game_that_was_closed_finds_its_race_again()
    {
        using var w = new World(); var token = Guid.NewGuid().ToByteArray(); var a = w.Phone("ANNA"); var b = w.Phone("BEN", 1, null, token); a.net.Create(new Rules { laps = 1 }); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null && b.net.RaceNow > 15000, 6, "racing"); b.net.Close(); w.robots.Remove(b); w.Run(.8);
        var again = w.Phone("BEN", 1, null, token); w.Until(() => again.net.race != null && again.Progress > 100, 5, "back in the race"); byte car = again.net.race.mine; w.Until(() => !a.net.cars[car].marks.HasFlag(CarMarks.Away), 5, "drives again"); w.Until(() => again.net.resultFinal, 30, "result"); Assert.True(again.net.result.Single(r => r.car == car).time > 0);
    }

}

public class LeavingTests(ITestOutputHelper say)
{
    [Fact] public void Who_gives_up_is_off_the_road_and_loses()
    {
        using var w = new World(); var p = new[] { "ANNA", "BEN", "CARA" }.Select(n => w.Phone(n)).ToArray(); var (a, b, c) = (p[0], p[1], p[2]); foreach (var r in p) { r.net.Quick(); w.Until(() => r.net.room != null, 3, "room"); } foreach (var r in p) r.net.Ready(true); w.Until(() => p.All(r => r.net.race != null && r.net.RaceNow > 9000), 8, "racing"); byte car = c.net.race.mine;
        c.net.Leave(); w.Until(() => a.net.cars[car].marks.HasFlag(CarMarks.Gone), 3, "the car is gone"); Assert.Null(a.Other(car)); Assert.True(a.net.cars[car].state.x > 40); double at = a.net.RaceNow; w.Until(() => a.net.RaceNow > at + 6000, 3, "the others go on"); Assert.False(a.net.resultFinal);
        // The second one gives up too: the last one has won and need not drive on alone.
        b.net.Leave(); w.Until(() => a.net.resultFinal, 3, "over"); var rows = a.net.result; Assert.Equal(new[] { a.net.race.mine, }, rows.Take(1).Select(r => r.car)); Assert.True(rows[0].time > 0); Assert.All(rows.Skip(1), r => Assert.Equal(0, r.time)); Assert.True(rows[0].change > 0); Assert.True(rows[2].change < 0); Assert.InRange(rows.Sum(r => r.change), -1, 1); say.WriteLine(string.Join(" ", rows.Select(r => r.change)));
        w.Until(() => c.net.races == 1 && b.net.races == 1, 3, "they are told"); Assert.True(c.net.rating < 1000); Assert.Equal(1, a.net.wins); Assert.Equal(0, c.net.wins);
    }

    [Fact] public void Who_is_away_for_too_long_is_out()
    {
        using var w = new World(); var line = w.Line(20, 5, 0); var a = w.Phone("ANNA"); var b = w.Phone("BEN", 1, line); a.net.Create(new Rules { laps = 2 }); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null && b.net.RaceNow > 8000, 6, "racing"); byte car = b.net.race.mine;
        line.cut = true; w.Until(() => a.net.cars[car].marks == CarMarks.Away, 3, "the computer keeps the car going"); w.Until(() => a.net.cars[car].marks.HasFlag(CarMarks.Gone), 6, "but not for ever");
        // That a car is gone comes with the next news of the cars, who is left in the room in a message of its own a moment later.
        w.Until(() => a.net.room.members.Count == 1, 3, "and out of the room"); line.cut = false; w.Until(() => b.net.link == Link.On && b.net.room == null, 8, "it hears of it"); Assert.Null(b.net.race); w.Until(() => a.net.resultFinal, 45, "the race goes on for the other one"); Assert.Equal(new[] { a.net.race.mine, car }, a.net.result.Select(r => r.car)); Assert.Equal(0, a.net.result[1].time);
    }

    [Fact] public void Who_does_not_drive_makes_room()
    {
        using var w = new World(); var a = w.Phone("ANNA"); var b = w.Phone("BEN"); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); b.net.Quick(); Refusal why = default; b.net.Refused += r => why = r; w.Until(() => b.net.race != null, 6, "race"); b.silent = true; float s = b.Car.sim.s;
        w.Until(() => { if (b.net.race != null && b.net.RaceNow > 0) b.net.Send(new CarState { time = (int)b.net.RaceNow, s = s, x = b.Car.sim.x, gear = 1 }); return why == Refusal.Idle; }, 20, "it has to go"); Assert.InRange(a.net.RaceNow, Wire.IdleMost - 100, Wire.IdleMost + 3000); w.Until(() => a.net.resultFinal, 4, "the other one has won"); Assert.Equal(a.net.race.mine, a.net.result[0].car);
    }

    [Fact] public void Who_drives_slowly_may_stay()
    {
        // Walking pace, 7 metres each second: that is driving, too.
        using var w = new World(); var a = w.Phone("ANNA"); var b = w.Phone("BEN"); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); b.net.Quick(); bool gone = false; b.net.Refused += r => gone = true; w.Until(() => b.net.race != null, 6, "race"); b.silent = true; float s = b.Car.sim.s, x = b.Car.sim.x;
        w.Until(() => { double t = b.net.RaceNow; if (t > 0) b.net.Send(new CarState { time = (int)t, s = World.Circuit.Wrap(s + (float)(Math.Min(t, 20000) * .007)), x = x, along = t < 20000 ? 7 : 0, gear = 1 }); return gone || t > Wire.IdleMost + 4000; }, 20, "time goes by"); Assert.False(gone);
    }
}

public class SafetyTests(ITestOutputHelper say)
{
    [Fact] public void Nobody_flies_to_the_finish()
    {
        using var w = new World(); var a = w.Phone("ANNA"); var b = w.Phone("CHEAT"); a.net.Create(new Rules { laps = 1 }); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null && b.net.RaceNow > 5000, 6, "racing"); byte car = b.net.race.mine; b.silent = true; float s = b.Car.sim.s; int back = 0; b.net.Resumed += (_, _) => back++;
        // Three hundred metres with each piece of news.
        w.Until(() => { s = World.Circuit.Wrap(s + 300); b.net.Send(new CarState { time = (int)b.net.RaceNow, s = s, along = 80 }); return back > 0; }, 6, "the server puts it back"); Assert.True(a.net.cars[car].laps <= 0); Assert.Equal(0, w.lobby.Rooms.Single().Racers[car].finish);
    }

    [Fact] public void Other_versions_are_told_so() { using var w = new World(); var r = new Robot(World.Circuits, "OLD", 1); w.robots.Add(r); r.Connect(w.Address(), World.Mark + 1); w.Until(() => r.net.refused == Refusal.OtherCircuit && r.net.link == Link.Off, 5, "refused"); }

    [Fact] public void The_same_phone_twice() { using var w = new World(); var t = Guid.NewGuid().ToByteArray(); var a = w.Phone("A", 1, null, t); var b = w.Phone("A", 1, null, t); w.Until(() => a.net.refused == Refusal.ReplacedByOtherPhone, 5, "the first one goes"); Assert.Equal(Link.On, b.net.link); }

    [Fact] public void Points_and_laps_are_kept()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid()); var t = Guid.NewGuid().ToByteArray();
        try
        {
            int rating; using (var w = new World(folder)) { var a = w.Phone("ANNA", 1.1f, null, t); var b = w.Phone("BEN", .9f); a.net.Quick(); w.Until(() => a.net.room != null, 3, "room"); b.net.Quick(); w.Until(() => a.net.resultFinal, 60, "a quick race"); var mine = a.net.result.Single(r => r.car == a.net.race.mine); say.WriteLine($"place {a.net.result.IndexOf(mine) + 1} change {mine.change} best {mine.best}"); Assert.NotEqual(0, mine.change); rating = a.net.rating; Assert.Equal(1000 + mine.change, rating); Assert.Equal(1, a.net.races); System.Collections.Generic.List<BoardRow> rows = null; a.net.BoardCame += (_, r) => rows = r; a.net.AskBoard((byte)Wire.Board(a.net.race.rules.track, a.net.race.rules.sky)); w.Until(() => rows != null, 3, "board"); Assert.Equal(mine.best, rows.Single(r => r.mine).ms); Assert.Equal(2, rows.Count); rows = null; a.net.AskBoard(Wire.ByPoints); w.Until(() => rows != null, 3, "the board of points"); Assert.Equal(rating, rows.Single(r => r.mine).rating); Assert.Equal(1000 - mine.change, b.net.rating); }
            using (var w = new World(folder)) { var a = w.Phone("ANNA", 1, null, t); Assert.Equal(rating, a.net.rating); Assert.Equal(1, a.net.races); } Assert.DoesNotContain(Convert.ToHexString(t), File.ReadAllText(Path.Combine(folder, "drivers.json")), StringComparison.OrdinalIgnoreCase);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    [Fact] public void Rubbish_does_not_hurt()
    {
        using var w = new World(); var a = w.Phone("ANNA"); using var u = new System.Net.Sockets.UdpClient(); var dice = new Random(1); for (int i = 0; i < 3000; i++) { var b = new byte[dice.Next(1, 300)]; dice.NextBytes(b); u.Send(b, b.Length, "127.0.0.1", w.lobby.Port); } w.Run(.5); Assert.Equal(Link.On, a.net.link); a.net.Create(Some.Short); w.Until(() => a.net.room != null, 3, "still works");
    }
}

public class StoreTests
{
    [Fact]
    public void Drivers_with_a_race_are_kept_and_visitors_are_not()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid().ToString("N")); var s = new Store(folder); s.Get("AA", "VISITOR"); var d = s.Get("BB", "DRIVER"); d.Races = 1; s.Lap(d, 0, 2, 81000); s.Changed(); s.Keep(true);
        var again = new Store(folder); Assert.Equal(1, again.Count); Assert.Equal(81000, again.Get("BB", "DRIVER").Best[2]); Directory.Delete(folder, true);
    }

    [Fact]
    public void Laps_from_before_the_second_circuit_stay()
    {
        var folder = Path.Combine(Path.GetTempPath(), "apex-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "drivers.json"), "[{\"Key\":\"AA\",\"Name\":\"ANNA\",\"Rating\":1100,\"Races\":3,\"Wins\":1,\"Best\":[0,82000,0,0,95000],\"Seen\":\"2026-12-28T00:00:00Z\"}]");
        var s = new Store(folder); var a = s.Get("AA", "ANNA"); Assert.Equal(82000, Assert.Single(s.Board(Wire.Board(0, 1), a)).ms); Assert.Empty(s.Board(Wire.Board(1, 1), a)); s.Lap(a, 1, 1, 62000); Assert.Equal(62000, Assert.Single(s.Board(Wire.Board(1, 1), a)).ms); Assert.Equal(82000, Assert.Single(s.Board(Wire.Board(0, 1), a)).ms);
        Assert.Empty(s.Board(Wire.Board(2, 0), a)); Assert.Empty(s.Board(255 - 15, a)); Assert.Equal(1, Assert.Single(s.Board(Wire.ByPoints, a)).ms); Directory.Delete(folder, true);
    }

    [Fact]
    public void The_board_of_points_follows_the_races()
    {
        var s = new Store(null); for (int i = 0; i < 14; i++) { var a = s.Get("K" + i, "D" + i); a.Races = i == 13 ? 0 : 1; a.Rating = 1000 + i; } var last = s.Get("K0", "D0"); s.Changed();
        var rows = s.Board(Wire.ByPoints, last); Assert.Equal(11, rows.Count); Assert.Equal("D12", rows[0].name); Assert.True(rows[10].mine); Assert.Equal(13, rows[10].place);
        last.Rating = 2000; last.Wins = 1; s.Changed(); rows = s.Board(Wire.ByPoints, last); Assert.Equal(10, rows.Count); Assert.True(rows[0].mine); Assert.Equal(1, rows[0].ms); Assert.Equal(2000, rows[0].rating);
    }
}
