using System;
using System.Linq;
using ApexDrive.Net;
using ApexDrive.Server;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>More than one circuit, and phones whose game does not know all of them.</summary>
public class TrackTests(ITestOutputHelper say)
{
    static readonly Rules Valley = new() { laps = 1, sky = 1, track = 1, cars = 6, level = 1, bots = true };

    [Fact] public void The_grid_stands_where_it_is_painted()
    {
        for (int k = 0; k < Tracks.All.Length; k++) for (int p = 0; p < Wire.MostCars; p++) { Wire.GridPlace(Tracks.Of(k), p, out float s, out float x); Assert.InRange(World.Circuits[k].Ahead(s, Tracks.Of(k).line), 8, 110); Assert.Equal(2, Math.Abs(x)); }
        Wire.GridPlace(Tracks.Of(0), 21, out float last, out _); Assert.Equal(17.25f, last, 3);
    }

    [Fact] public void Rules_of_the_first_circuit_look_as_before()
    {
        byte[] Bytes(Rules r) { var w = new LiteNetLib.Utils.NetDataWriter(); r.Write(w); return w.CopyData(); } Assert.Equal(new byte[] { 2, 4, 8, 1, 1 }, Bytes(new Rules { laps = 2, sky = 4, cars = 8, level = 1, bots = true }));
        var back = Rules.Read(new LiteNetLib.Utils.NetDataReader(Bytes(Valley))); Assert.Equal(1, back.track); Assert.Equal(1, back.sky); Assert.Equal(6, back.cars); Assert.Equal(0, new Rules { laps = 1, track = 9, cars = 4 }.Checked().track);
    }

    [Fact] public void A_race_on_the_second_circuit()
    {
        using var w = new World(); var a = w.Phone("ANNA", 1.04f); var b = w.Phone("BEN"); a.net.Create(Valley); w.Until(() => a.net.room != null, 3, "room"); b.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "both"); a.net.Start(); w.Until(() => b.net.race != null, 4, "race"); Assert.Equal(1, b.net.race.rules.track);
        double worst = 0; int seen = 0; w.Until(() => { if (a.net.RaceNow > 12000 && a.crossed == 0 && b.Other(a.net.race.mine) is { Has: true } f) { double d = Math.Abs(World.Circuits[1].Ahead(f.At(b.net.RaceNow).s, a.Car.sim.s)); if (d < 100) { seen++; worst = Math.Max(worst, d); } } return a.net.resultFinal && b.net.resultFinal; }, 30, "result");
        foreach (var r in a.net.result) say.WriteLine($"{a.net.race.grid[r.car].who.name} {(r.bot ? "computer" : "person")} {r.time} ms"); say.WriteLine($"seen up to {worst:0.0} m from the place"); Assert.True(seen > 50); Assert.All(a.net.result, r => Assert.InRange(r.time, 45000, 110000)); var mine = a.net.result.Single(r => r.car == a.net.race.mine); Assert.True(Math.Abs(mine.time - a.crossed) < 25, "time of the line");
        // Its laps stand in a list of their own.
        int which = -1; System.Collections.Generic.List<BoardRow> rows = null; a.net.BoardCame += (k, r) => { which = k; rows = r; }; a.net.AskBoard((byte)Wire.Board(1, 1)); w.Until(() => rows != null, 3, "board"); Assert.Equal(Wire.Board(1, 1), which); Assert.Equal(2, rows.Count); rows = null; a.net.AskBoard((byte)Wire.Board(0, 1)); w.Until(() => rows != null, 3, "the other board"); Assert.Empty(rows);
    }

    [Fact] public void Quick_races_change_the_circuit()
    {
        using var w = new World(); var a = w.Phone("ANNA", 1.05f); a.net.Quick(); w.Until(() => a.net.race != null, 6, "race"); int first = a.net.race.rules.track; w.Until(() => a.net.race != null && a.net.race.race == 2, 60, "the next race"); Assert.NotEqual(first, a.net.race.rules.track);
    }

    [Fact] public void A_game_that_was_not_updated_races_where_it_can()
    {
        using var w = new World(); var a = w.Phone("ANNA"); var old = w.Phone("OLD", knows: 1); Refusal no = default; old.net.Refused += r => no = r;
        a.net.Create(Valley); w.Until(() => a.net.room != null, 3, "room"); old.net.Join(a.net.room.code); w.Until(() => no == Refusal.OldGame, 3, "it does not know this circuit"); Assert.Single(a.net.room.members);
        var home = Valley; home.track = 0; a.net.SetRules(home); w.Until(() => w.lobby.Rooms.Single().rules.track == 0, 3, "the host changes it"); old.net.Join(a.net.room.code); w.Until(() => a.net.room.members.Count == 2, 3, "now it can"); a.net.SetRules(Valley); w.Run(.3); Assert.Equal(0, w.lobby.Rooms.Single().rules.track);
        old.net.Leave(); a.net.Leave(); old.net.Quick(); w.Until(() => old.net.room != null, 3, "quick race"); a.net.Quick(); w.Until(() => old.net.race != null, 6, "race"); Assert.Equal(0, old.net.race.rules.track);
    }
}
