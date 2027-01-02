using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ApexDrive.Net;
using ApexDrive.Server;
using LiteNetLib.Utils;
using Xunit;
using Xunit.Abstractions;

namespace ApexDrive.Tests;

/// <summary>What people write, and what the server lets through of it.</summary>
public class TalkTests(ITestOutputHelper say)
{
    [Theory, InlineData("hello  there ", "hello there"), InlineData("<color=red>big</color>", "(color=red)big(/color)"), InlineData("a\u0000b\u202Ec\u200Bd\n e", "abcd e"), InlineData("come to www.bad.com now", "come to *** now"), InlineData("http://x.y/z", "***"), InlineData("t.me/scam", "***"), InlineData("join discord.gg/abc please", "join *** please"), InlineData("ok.see you", "ok.see you"), InlineData("wait...what", "wait...what"), InlineData("3.5 km left", "3.5 km left"), InlineData("call 98765 43210", "call ***"), InlineData("+91-98765-43210 ok", "+*** ok"), InlineData("120 km/h 300 m", "120 km/h 300 m"), InlineData("नमस्ते भाई, कैसे हो?", "नमस्ते भाई, कैसे हो?"), InlineData("  \t ", ""), InlineData(null, "")]
    public void Lines_are_made_fit_to_read(string raw, string clean) => Assert.Equal(clean, Manners.Clean(raw));

    [Fact] public void A_line_has_eighty_letters_at_most() { Assert.Equal(80, Manners.Clean(new string('a', 500)).Length); Assert.Equal(79, Manners.Clean(new string('a', 79) + "  b").Length); var tower = Manners.Clean("a" + new string('\u0301', 40)); Assert.InRange(tower.Length, 1, 4); }

    [Theory, InlineData("what the fuck", "what the f***"), InlineData("FUUUCK you", "F***** you"), InlineData("f u c k you", "f * * * you"), InlineData("f.u.c.k", "f.*.*.*"), InlineData("sh1t!", "s****"), InlineData("b1tch", "b****"), InlineData("madarchod hai tu", "m******** hai tu"), InlineData("Bhenchodd", "B********"), InlineData("teri gaand", "teri g****"), InlineData("chutiya driver", "c****** driver"), InlineData("CHUTIYE", "C******"), InlineData("bsdk ruk", "b*** ruk"), InlineData("चूतिया है", "****** है"), InlineData("b i t c h", "b * * * *")]
    public void Bad_words_get_stars(string raw, string mild) => Assert.Equal(mild, Manners.Mild(raw));

    [Theory, InlineData("class assam pass"), InlineData("gandhi road par chalo"), InlineData("chutney aur samosa"), InlineData("chhod do yaar, chod do"), InlineData("Sheetal and Shital"), InlineData("nigeria vs niger"), InlineData("Niki Lauda was fast"), InlineData("mujhe chot lagi"), InlineData("dekho, ganda road hai"), InlineData("a b c d e"), InlineData("I am at the bus stop"), InlineData("kutta road pe hai"), InlineData("sexton grapes"), InlineData("Fukrey dekhi?"), InlineData("hi! a 5$ tip"), InlineData("lundi ko milte hain"), InlineData("random race?")]
    public void Ordinary_words_stay(string text) => Assert.Equal(text, Manners.Mild(text));

    static Func<double, RoverState> Stands(float x, float z) => t => new RoverState { place = new Vector3(x, 5, z), turned = Quaternion.Identity, gear = 1 };

    [Fact] public void Near_talk_is_heard_near_and_world_talk_everywhere()
    {
        using var w = new World(); var a = w.Roams("ANNA", Stands(0, 0)); var b = w.Roams("BEN", Stands(30, 0), 5); var c = w.Roams("CARA", Stands(45, 0), 7); w.Until(() => w.rovers.All(r => r.inside && r.others.Count == 2 && r.others.Values.All(o => o.news > 2)), 6, "three");
        a.net.Write(Talk.Near, "hello <b>you</b>"); w.Until(() => b.heard.Count == 1 && a.heard.Count == 1, 3, "heard by the near one, and by himself"); Assert.Equal((Talk.Near, a.slot, "hello (b)you(/b)"), b.heard[0]); w.Run(.1); Assert.Empty(c.heard);
        a.net.Write(Talk.World, "fuck off to bad.com"); w.Until(() => c.heard.Count == 1 && b.heard.Count == 2, 3, "heard by all"); Assert.Equal((Talk.World, a.slot, "f*** off to ***"), c.heard[0]);
        // Nothing of nothing is sent; and after three lines at once one has to wait a moment.
        a.net.Write(Talk.World, " \u200B "); for (int i = 0; i < 4; i++) c.net.Write(Talk.World, "line " + i); w.Until(() => c.heard.Any(h => h.where == Talk.Word && h.text == "NOT SO FAST"), 3, "told so"); w.Run(.1); Assert.Equal(3, b.heard.Count(h => h.who == c.slot)); w.Until(() => c.net.ServerNow > 0, 1, "now"); double from = c.net.ServerNow; w.Until(() => c.net.ServerNow > from + Manners.Every + 100, 3, "a pause"); c.net.Write(Talk.World, "again"); w.Until(() => b.heard.Any(h => h.text == "again"), 3, "heard again"); Assert.Equal(1, a.heard.Count(h => h.who == a.slot && h.where == Talk.World));
        // A report is written down, but not without end, and nobody can report himself.
        for (int i = 0; i < 9; i++) b.net.Report(a.slot); b.net.Report(b.slot); b.net.Report(200); w.Run(.2); Assert.Equal(5, w.lobby.Worlds[0].reports); say.WriteLine(string.Join("\n", b.heard.Select(h => h.ToString())));
        // All quick words go, the new ones too.
        Assert.Equal(12, Plains.Phrases.Length); a.net.Call(11); w.Until(() => b.called == 11, 3, "a new word"); w.Run(.2); a.net.Call(12); w.Run(.1); Assert.Equal(11, b.called);
    }
}

/// <summary>Officers who are people, and people who are wanted: the server says who arrests whom.</summary>
public class ForceTests(ITestOutputHelper say)
{
    // Stands until told to drive on; where, and how fast, may change while the test runs.
    sealed class Spot { public Vector3 at; public float speed; public Func<double, RoverState> Way => t => new RoverState { place = at, speed = new Vector3(0, 0, speed), turned = Quaternion.Identity, gear = 1 }; }
    static Role Cop => new() { job = (byte)Job.Police, level = 5 }; static Role Wanted(int stars) => new() { stars = (byte)stars, level = 2 };

    [Fact] public void An_officer_beside_a_wanted_one_who_stands_arrests_him()
    {
        using var w = new World(); var where = new Spot { at = new Vector3(8, 5, 0) }; var cop = w.Roams("COP", new Spot().Way); var bad = w.Roams("BAD", where.Way, 5); var other = w.Roams("EVE", new Spot { at = new Vector3(5, 5, 5) }.Way, 7); cop.role = Cop; w.Until(() => cop.badge && bad.roles.TryGetValue(cop.slot, out var r) && r.badge, 5, "an officer, and all see it"); Assert.Equal(5, bad.roles[cop.slot].level);
        // Nobody is wanted: nothing happens. Then he is, and after four seconds of standing it is done.
        double from = cop.net.ServerNow; w.Until(() => cop.net.ServerNow > from + Force.Settled + 3000, 4, "some time"); Assert.Equal(0, bad.held); bad.role = Wanted(3); w.Until(() => cop.roles.TryGetValue(bad.slot, out var r) && r.stars == 3 && other.roles.ContainsKey(bad.slot), 3, "all see his stars"); from = cop.net.ServerNow; w.Until(() => bad.arrests.Count == 1 && cop.arrests.Count == 1 && other.arrests.Count == 1, 4, "arrested"); double took = cop.net.ServerNow - from;
        Assert.Equal((cop.slot, bad.slot, 3, Force.Pay(3)), cop.arrests[0]); Assert.InRange(took, 3000, 5200); Assert.InRange(bad.held, .5f, 1); Assert.Equal(0, other.held); w.Until(() => other.roles[bad.slot].stars == 0, 2, "his stars are gone for all");
        // Wanted again at once: the same two not again for ten minutes, a second officer may once the peace is over.
        bad.role.stars = 2; w.Until(() => w.lobby.Worlds[0].RoleOf(w.lobby.Of(bad.net.id)).stars == 2, 3, "wanted again"); from = cop.net.ServerNow; w.Until(() => cop.net.ServerNow > from + Force.Peace + 8000, 7, "a good while"); Assert.Single(cop.arrests); other.role = Cop; w.Until(() => other.arrests.Count == 2, 4, "by the other one"); Assert.Equal(other.slot, other.arrests[1].officer); say.WriteLine($"took {took:0} ms, pays {cop.arrests[0].pay} and {other.arrests[1].pay}");
    }

    [Fact] public void Who_drives_on_or_cheats_is_not_arrested_and_gives_no_reward()
    {
        using var w = new World(); var where = new Spot { at = new Vector3(8, 5, 0) }; var from = new Spot { at = new Vector3(0, 5, 0) }; var cop = w.Roams("COP", from.Way); var bad = w.Roams("BAD", where.Way, 5); cop.role = Cop; w.Until(() => cop.badge, 5, "an officer"); double t0 = cop.net.ServerNow; void Wait(double ms) { double t = cop.net.ServerNow; w.Until(() => cop.net.ServerNow > t + ms, 6, "time"); } Wait(Force.Settled + 500);
        // Half held, then he drives away: the hold melts twice as quickly.
        bad.role = Wanted(2); w.Until(() => bad.held > .45f, 4, "half"); where.speed = 9; Wait(1600); Assert.Empty(bad.arrests); where.speed = 0; where.at.X = 14; Wait(6000); Assert.Empty(bad.arrests);
        // The officer drops out of the sky beside him: he has to wait until that counts.
        where.at = new Vector3(600, 5, 0); Wait(Force.JumpRest + 500); from.at = new Vector3(595, 5, 0); Wait(8000); Assert.Empty(bad.arrests); w.Until(() => bad.arrests.Count == 1, 5, "then it does");
        // Who is wanted himself is no officer, and comes back as one only with empty hands.
        cop.role.stars = 1; w.Until(() => !cop.badge, 3, "no officer"); cop.role.stars = 0; w.Until(() => cop.badge, 3, "one again");
    }

    [Fact] public void Ten_officers_are_enough_for_one_world()
    {
        using var w = new World(); var all = Enumerable.Range(0, 12).Select(i => w.Roams("COP " + i, new Spot { at = new Vector3(i * 20, 5, 0) }.Way, i)).ToArray(); foreach (var r in all) r.role = Cop; w.Until(() => all.Count(r => r.badge) == 10 && all.Sum(r => r.heard.Count(h => h.text.Contains("POLICE"))) == 2, 8, "ten of twelve");
        var late = all.First(r => !r.badge); all.First(r => r.badge).role.job = (byte)Job.Taxi; w.Until(() => all.Count(r => r.badge) == 9, 3, "one works as something else"); late.role.level++; w.Until(() => late.badge, 3, "the place is his");
        // Who comes late hears what all the others are.
        var fresh = w.Roams("LATE", new Spot { at = new Vector3(0, 5, 90) }.Way); w.Until(() => fresh.roles.Count == 12 && fresh.roles.Values.Count(r => r.badge) == 10, 5, "told of all");
    }

    [Fact] public void A_role_is_three_bytes() { var w = new NetDataWriter(); var r = new Role { job = (byte)Job.Police, stars = 4, level = 77, siren = true, badge = true }; r.Write(w); Assert.Equal(3, w.Length); Assert.Equal(r, Role.Read(new NetDataReader(w.CopyData()))); foreach (Job j in Enum.GetValues<Job>()) Assert.True((int)j < 32); }
}

/// <summary>Street races between two who have met, and lifts.</summary>
public class DashTests(ITestOutputHelper say)
{
    static Func<double, RoverState> Stands(float x, float z, float way = 0) => Rover.Stands(World.Land, x, z, way); static OpenMap.Zone City => World.Land.zones.First(q => q.name == "CITY CENTER");

    [Fact] public void A_way_for_a_race_lies_on_roads_from_everywhere()
    {
        var map = World.Land; var dice = new Random(3); int none = 0; var longs = new List<float>(); var counts = new List<int>(); var line = new Route(map); double worst = 0; for (int k = 0; k < 160; k++)
        {
            var r = map.roads[dice.Next(map.roads.Count)]; if (!r.Paved) continue; var from = r.At(dice.Next(r.n), (float)dice.NextDouble() * 30 - 15); float a = (float)dice.NextDouble() * 6.3f; var d = Dash.Make(map, from, new Vector3(MathF.Sin(a), 0, MathF.Cos(a)), k); if (d == null) { none++; say.WriteLine($"none from {r.name} {from:0}"); continue; }
            longs.Add(d.Long); counts.Add(d.gates.Count); Assert.InRange(d.Long, Dash.Shortest, Dash.Longest); Assert.InRange(d.gates.Count, Dash.Fewest, Dash.MostGates); var at = from; double way = 0; foreach (var g in d.gates) { Assert.Equal(Surface.Road, map.On(g.place.X, g.place.Z, g.place.Y + .5f)); Assert.True((g.place - at).Length() > 50 || at == from, "gates beside each other"); if (k % 5 == 0) { Assert.True(line.Find(at, g.place)); way += line.Long; } at = g.place; } if (k % 5 == 0) worst = Math.Max(worst, way / d.Long);
        }
        say.WriteLine($"{longs.Count} ways of {longs.Min():0} to {longs.Max():0} m, mean {longs.Average():0}, {counts.Min()} to {counts.Max()} gates; none from {none}; the line on the map is at most {worst:0.00} times as long"); Assert.True(none < 8); Assert.InRange(worst, .5, 1.35);
    }

    [Fact] public void Two_race_and_the_quicker_one_gets_the_prize_once()
    {
        using var w = new World(null, true); var (x, z) = (World.Land.roads.First(r => r.name == "main").x[60], World.Land.roads.First(r => r.name == "main").z[60]); Rover R(string name, float dx, int car) { var r = new Rover(name, car, Stands(x + dx, z), World.Land); w.rovers.Add(r); r.Connect(w.Address(), World.Mark); return r; } var a = R("ANNA", 0, 3); var b = R("BEN", 6, 5); b.pace = 30; a.pace = 24; var c = w.Roams("CARA", Stands(x + 400, z), 7); c.races = false; w.Until(() => w.rovers.All(r => r.inside && r.others.Count == 2 && r.others.Values.All(o => o.news + o.dots > 0)), 8, "three");
        // The word RACE? is a question to the one beside him, not to the one far away. He says yes, and both get the same gates.
        a.net.Call(Plains.RaceWord); w.Until(() => b.dashes.Any(d => d.step == DashStep.Asked && d.who == a.slot), 3, "asked"); w.Until(() => a.dashes.Any(d => d.step == DashStep.Route) && b.dashes.Any(d => d.step == DashStep.Route), 4, "the way"); Assert.Empty(c.dashes); Assert.Equal(a.net.gates.Select(g => g.place), b.net.gates.Select(g => g.place)); Assert.InRange(a.net.gates.Count, Dash.Fewest, Dash.MostGates); double go = a.dashes.First(d => d.step == DashStep.Route).goAt; Assert.InRange(go - a.net.ServerNow, 2000, DashNews.Countdown);
        // Somebody else cannot ask one of them now.
        c.net.AskDash(DashAsk.Ask, a.slot); w.Until(() => c.dashes.Any(d => d.step == DashStep.No && d.why == DashWhy.Busy), 3, "busy"); w.Until(() => a.dashes.Any(d => d.step == DashStep.Over) && b.dashes.Any(d => d.step == DashStep.Over), 25, "over"); var over = a.dashes.Last(); Assert.Equal((b.slot, DashWhy.None, 0), (over.who, over.why, over.prize)); var won = b.dashes.Last(); Assert.Equal(DashNews.Prize, won.prize); say.WriteLine($"{a.net.gates.Count} gates, BEN took {won.ms / 1000.0:0.0} s; ANNA had {a.dashes.Count(d => d.step == DashStep.Gate && d.who == a.slot)} gates then"); Assert.Equal(b.net.gates.Count, b.dashes.Count(d => d.step == DashStep.Gate && d.who == b.slot)); Assert.InRange(won.ms, 1000 * 1000 / 33, 2200 * 1000 / 25);
        // Again at once: they may, but there is no second prize. This time the other one gives up.
        a.dashes.Clear(); b.dashes.Clear(); w.Run(.2); b.net.AskDash(DashAsk.Ask, a.slot); w.Until(() => b.dashes.Any(d => d.step is DashStep.Route or DashStep.No), 4, "again"); if (b.dashes.Any(d => d.step == DashStep.No)) { Assert.Equal(DashWhy.TooFar, b.dashes.Last(d => d.step == DashStep.No).why); return; } b.net.AskDash(DashAsk.Leave, 255); w.Until(() => a.dashes.Any(d => d.step == DashStep.Over), 3, "over at once"); Assert.Equal((a.slot, DashWhy.Left, 0), (a.dashes.Last().who, a.dashes.Last().why, a.dashes.Last().prize));
    }

    [Fact] public void Who_jumps_ahead_loses_and_who_says_no_need_not()
    {
        using var w = new World(null, true); var road = World.Land.roads.First(r => r.name == "main"); Rover R(string name, float dx, int car) { var r = new Rover(name, car, Stands(road.x[60] + dx, road.z[60]), World.Land); w.rovers.Add(r); r.Connect(w.Address(), World.Mark); return r; } var a = R("ANNA", 0, 3); var b = R("CHEAT", 6, 5); w.Until(() => a.inside && b.inside && a.others.Count == 1 && a.others.Values.First().news > 3 && b.others.Count == 1 && b.others.Values.First().news > 3, 8, "both");
        b.races = false; a.net.AskDash(DashAsk.Ask, b.slot); w.Until(() => b.dashes.Count == 1, 3, "asked"); b.net.AskDash(DashAsk.No, a.slot); w.Until(() => a.dashes.Any(d => d.step == DashStep.No && d.why == DashWhy.SaidNo), 3, "no");
        b.races = true; a.net.AskDash(DashAsk.Ask, b.slot); w.Until(() => b.dashes.Any(d => d.step == DashStep.Route), 5, "the way"); double go = b.dashes.Last(d => d.step == DashStep.Route).goAt; w.Until(() => b.net.ServerNow > go + 4000, 4, "they drive"); b.runAhead = 700; w.Until(() => a.dashes.Any(d => d.step == DashStep.Over), 3, "out"); Assert.Equal((a.slot, DashWhy.Jumped), (a.dashes.Last().who, a.dashes.Last().why)); Assert.Equal(0, b.dashes.Last().prize); say.WriteLine("prize of the honest one: " + a.dashes.Last().prize);
    }

    [Fact] public void A_lift_from_here_to_there()
    {
        // The guest walks up, the host drives with him to another place, and there he gets out.
        using var w = new World(); var at = new Vector3(3, 5, 0); float speed = 0; Func<double, RoverState> car = t => new RoverState { place = at, speed = new Vector3(speed, 0, 0), turned = Quaternion.Identity, gear = 1 }; bool seated = false; Func<double, RoverState> feet = t => new RoverState { place = seated ? at : new Vector3(0, 5, 0), turned = Quaternion.Identity, gear = RoverState.OnFoot, show = 3 }; var host = w.Roams("HOST", car, 4); var guest = w.Roams("GUEST", feet); var eve = w.Roams("EVE", t => new RoverState { place = new Vector3(20, 5, 0), turned = Quaternion.Identity, gear = 1 }, 9); w.Until(() => w.rovers.All(r => r.inside && r.others.Count == 2 && r.others.Values.All(o => o.news > 2)), 6, "three");
        host.takes = false; guest.net.AskLift(LiftAsk.Ask, host.slot); w.Until(() => host.lifts.Count == 1, 3, "asked"); Assert.Equal((LiftStep.Asked, guest.slot, host.slot), host.lifts[0]); host.net.AskLift(LiftAsk.No, guest.slot); w.Until(() => guest.lifts.Any(l => l.step == LiftStep.No), 3, "no"); Assert.Empty(eve.lifts);
        host.takes = true; guest.net.AskLift(LiftAsk.Ask, host.slot); w.Until(() => w.rovers.All(r => r.lifts.Any(l => l.step == LiftStep.In && l.guest == guest.slot && l.host == host.slot)), 3, "in, and all know it"); seated = true;
        // He is seen in the car, not beside it a second time; who comes now is told so; and while it drives he stays in.
        w.Run(.2); int news = eve.others[guest.slot].news; speed = 12; for (int i = 0; i < 12; i++) { at.X += 15; w.Run(.15); } Assert.InRange(eve.others[guest.slot].news, news, news + 1); guest.net.AskLift(LiftAsk.Out, 255); w.Run(.1); Assert.DoesNotContain(guest.lifts, l => l.step == LiftStep.Out); var late = w.Roams("LATE", t => new RoverState { place = new Vector3(at.X, 5, 30), turned = Quaternion.Identity, gear = 1 }, 2); w.Until(() => late.lifts.Any(l => l.step == LiftStep.In && l.guest == guest.slot), 5, "told who sits where");
        speed = 0; w.Run(.1); guest.net.AskLift(LiftAsk.Out, 255); w.Until(() => eve.lifts.Any(l => l.step == LiftStep.Out), 3, "out"); w.Until(() => late.others[guest.slot].news > 2, 3, "and seen again"); Assert.InRange(late.others[guest.slot].car.Last.place.X, at.X - 1, at.X + 1);
        // In once more; the host leaves the world, and the guest stands there.
        guest.lifts.Clear(); guest.net.AskLift(LiftAsk.Ask, host.slot); w.Until(() => guest.lifts.Any(l => l.step == LiftStep.In), 4, "in again"); host.net.Roam(false); w.Until(() => guest.lifts.Any(l => l.step == LiftStep.Out), 3, "left alone");
        // Too far away, or a car that drives: no lift.
        guest.lifts.Clear(); guest.net.AskLift(LiftAsk.Ask, eve.slot); w.Until(() => guest.lifts.Any(l => l.step == LiftStep.No), 3, "too far");
    }
}
