using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Something that somebody does and that counts for tasks and milestones. Only used while the game runs; new ones go to the end.</summary>
    public enum Deed : byte { None, Drive, Clean, Fast, Rough, Walk, Ride, Perfect, Parcel, Quick, Repair, Rider, Load, Patient, Coins, Row, Visit, Trap, Jump, Drift, Fill, Meal, PayDay, Fix, Dress, Arrest }

    // What there is to do beyond the next job: the first steps of somebody new, three tasks each day, milestones.
    public sealed partial class Life
    {
        // --- First steps ------------------------------------------------------------------------------------------------
        /// <summary>One of the first steps: what it is called, what stands below it, the coins for it, a job or a kind of place where it is done.</summary>
        public sealed class First { public string name, note; public int coins; public Job job; public PlaceKind? at; public Func<Life, bool> done; }
        public static readonly First[] Firsts =
        {
            new First { name = "STRETCH YOUR LEGS", note = "Stop, tap GET OUT, walk a bit", coins = 100, done = l => l.save.walked >= 25 },
            new First { name = "GET THE LICENCE", note = "5 questions, 6 corners", coins = 150, job = Job.School, done = l => l.save.licence },
            new First { name = "FIRST TAXI RIDE", note = "Bring somebody to a street", coins = 150, job = Job.Taxi, done = l => l.save.trips > 0 },
            new First { name = "FILL THE TANK", note = "Stop at the pumps", coins = 150, at = PlaceKind.Fuel, done = l => l.save.fills > 0 },
            new First { name = "BRING 2 PARCELS", note = "The post has work for you", coins = 150, job = Job.Courier, done = l => l.save.parcels > 1 },
            new First { name = "A CAR OF YOUR OWN", note = "Buy one, or a part for one", coins = 250, at = PlaceKind.Dealer, done = l => (l.Bought?.Invoke() ?? 0) > 0 },
            new First { name = "SEE THE GARAGE", note = "Here they mend your car", coins = 150, at = PlaceKind.Garage, done = l => l.here != null && l.here.kind == PlaceKind.Garage && l.still > .3f },
            new First { name = "REACH LEVEL 3", note = "Each job brings you closer", coins = 400, done = l => l.Level >= 3 },
        };
        /// <summary>How many cars and parts he has bought. The game says it, because that lies in another part of the save.</summary>
        public Func<int> Bought;
        /// <summary>The first step that is next, or -1 when all are done.</summary>
        public int NextFirst { get { for (int i = 0; i < Firsts.Length; i++) if ((save.first >> i & 1) == 0) return i; return -1; } }
        void FirstsStep()
        {
            if (!save.known)
            {
                // Who was here before there were first steps has done some of them: those are ticked, and nothing is paid for them. Somebody new begins with a tank that is half full.
                bool old = save.xp > 0 || save.licence || save.paydays > 0 || save.met || save.trips + save.parcels + save.fixes > 0; save.known = true;
                if (old) { for (int i = 0; i < Firsts.Length; i++) if (i == 0 || Firsts[i].done(this)) save.first |= 1 << i; } else save.fuel = Math.Min(save.fuel, .55f); Kept?.Invoke();
            }
            int k = NextFirst; if (k < 0 || doing > 0 || Firsts[k].done(this) == false) return; save.first |= 1 << k; int left = 0; for (int i = 0; i < Firsts.Length; i++) if ((save.first >> i & 1) == 0) left++;
            Gift(Firsts[k].coins, Firsts[k].name, left > 0 ? "First steps: " + (Firsts.Length - left) + " of " + Firsts.Length : "All first steps are done. The town is yours");
        }

        // --- Tasks of the day --------------------------------------------------------------------------------------------
        /// <summary>A task for one day: what counts, how much of it, the coins, the job it needs. group: of each of the three groups there is one each day.</summary>
        public sealed class Chore { public Deed deed; public float much; public int coins, group; public Job job; public string text; public bool longest; }
        static Chore Make(int group, Deed deed, float much, int coins, string text, Job job = Job.None, bool longest = false) => new Chore { group = group, deed = deed, much = much, coins = coins, text = text, job = job, longest = longest };
        // The numbers of these lie in saves: new ones go to the end.
        public static readonly Chore[] Chores =
        {
            Make(0, Deed.Drive, 6000, 150, "DRIVE 6 KM"), Make(0, Deed.Drive, 10000, 220, "DRIVE 10 KM"), Make(0, Deed.Clean, 2500, 200, "DRIVE 2.5 KM WITHOUT A KNOCK"), Make(0, Deed.Fast, 2000, 200, "2 KM FASTER THAN 110 KM/H"), Make(0, Deed.Rough, 1000, 200, "1 KM WHERE THERE IS NO TAR"), Make(0, Deed.Visit, 5, 200, "STOP AT 5 DIFFERENT PLACES"),
            Make(1, Deed.Ride, 4, 200, "4 TAXI RIDES", Job.Taxi), Make(1, Deed.Perfect, 3, 250, "3 PERFECT TAXI RIDES", Job.Taxi), Make(1, Deed.Parcel, 6, 200, "BRING 6 PARCELS OR MEALS", Job.Courier), Make(1, Deed.Quick, 4, 220, "4 PARCELS OR MEALS IN TIME", Job.Courier), Make(1, Deed.Repair, 3, 220, "HELP 3 BROKEN CARS", Job.Service),
            Make(1, Deed.Rider, 20, 250, "20 PASSENGERS FOR THE BUS", Job.Bus), Make(1, Deed.Load, 2, 300, "DELIVER 2 TRUCK LOADS", Job.Truck), Make(1, Deed.Patient, 2, 300, "HELP 2 PATIENTS", Job.Medic), Make(1, Deed.Coins, 600, 250, "EARN 600 COINS AT WORK"), Make(1, Deed.Row, 4, 250, "4 GOOD JOBS IN A ROW", Job.None, true),
            Make(2, Deed.Drift, 3000, 180, "DRIFT FOR 3,000 POINTS"), Make(2, Deed.Walk, 500, 150, "WALK 500 METRES"), Make(2, Deed.Fill, 1, 150, "FILL THE TANK ONCE"), Make(2, Deed.Meal, 1, 120, "EAT SOMETHING IN A CAFE"), Make(2, Deed.PayDay, 1, 150, "BE THERE ON A PAY DAY"), Make(2, Deed.Jump, 3, 180, "3 BIG JUMPS"), Make(2, Deed.Trap, 4, 180, "PASS 4 SPEED TRAPS"),
        };
        public const int AllThree = 200, WeekCoins = 1000, Week = 7;
        /// <summary>A task of the day as it stands now: 0 to 1, and whether it is paid.</summary>
        public float Far(int i) => Math.Clamp(save.did[i] / Chores[save.task[i]].much, 0, 1); public bool Paid_(int i) => (save.paid >> i & 1) != 0;
        void Days()
        {
            int now = Today();
            // The clock of a phone may be wrong. One day back is a journey to the west: the tasks stay. Farther back: it was wrong before, and today counts again.
            if (now == save.day || now == save.day - 1) return; save.day = now; save.paid = save.places = 0; Array.Clear(save.did, 0, LifeSave.Tasks);
            var d = new EndlessRoad.Dice(now * 7919 + 13); for (int i = 0; i < 8; i++) d.Next();
            for (int g = 0; g < LifeSave.Tasks; g++) { int k; do k = d.Of(Chores.Length); while (Chores[k].group != g || Chores[k].job != Job.None && !May(Chores[k].job)); save.task[g] = k; }
            Kept?.Invoke();
        }
        void Chores_()
        {
            for (int i = 0; i < LifeSave.Tasks; i++)
            {
                if (Paid_(i) || Far(i) < 1) continue; var c = Chores[save.task[i]]; save.paid |= 1 << i; save.tasks++;
                // A day on which one task is done counts; a day without one takes nothing away.
                if (save.lastDay < save.day || save.lastDay > save.day + 1) { save.days++; save.lastDay = save.day; }
                bool all = (save.paid & 7) == 7 && (save.paid & 8) == 0; if (all) save.paid |= 8; int week = save.days / Week > save.weeks ? WeekCoins : 0; if (week > 0) save.weeks = save.days / Week;
                Gift(c.coins + (all ? AllThree : 0) + week, week > 0 ? "A WEEK OF TASKS" : all ? "ALL THREE TASKS" : "TASK OF THE DAY", c.text + (all ? "   +" + AllThree + " for all three" : "") + (week > 0 ? "   +" + WeekCoins + " for 7 days" : "")); return;
            }
        }
        /// <summary>Something was done. much: how often, metres or points; best: this is how much it is now, and not how much more.</summary>
        public void Did(Deed d, float much = 1, bool best = false) { for (int i = 0; i < LifeSave.Tasks; i++) { var c = Chores[save.task[i]]; if (c.deed != d || Paid_(i)) continue; save.did[i] = best || c.longest ? Math.Max(save.did[i], much) : save.did[i] + much; } }
        // Something has ended what must be done in one go.
        void Broke(Deed d) { for (int i = 0; i < LifeSave.Tasks; i++) if (Chores[save.task[i]].deed == d && !Paid_(i)) save.did[i] = 0; }
        void Seen(Place p) { int bit = 1 << (map.Places.all.IndexOf(p) & 31); if ((save.places & bit) != 0) return; save.places |= bit; Did(Deed.Visit); }

        // --- Milestones ---------------------------------------------------------------------------------------------------
        /// <summary>Something large that is paid once: how much of it, and how far he is.</summary>
        public sealed class Medal { public string name; public float much; public int coins; public Func<Life, float> has; }
        static Medal Mile(string name, float much, int coins, Func<Life, float> has) => new Medal { name = name, much = much, coins = coins, has = has };
        // A bit of LifeSave.medals for each: new ones go to the end.
        public static readonly Medal[] Medals =
        {
            Mile("DRIVE 50 KM", 50, 300, l => l.save.km), Mile("DRIVE 250 KM", 250, 1000, l => l.save.km), Mile("25 TAXI RIDES", 25, 400, l => l.save.trips), Mile("50 PARCELS", 50, 400, l => l.save.parcels), Mile("25 CARS HELPED", 25, 500, l => l.save.fixes), Mile("100 BUS PASSENGERS", 100, 500, l => l.save.riders),
            Mile("15 TRUCK LOADS", 15, 600, l => l.save.loads), Mile("15 PATIENTS", 15, 600, l => l.save.patients), Mile("10,000 COINS EARNED", 10000, 800, l => l.save.earned), Mile("LEVEL 10", 10, 1000, l => l.Level), Mile("A HOUSE OF YOUR OWN", 1, 500, l => l.Home != null ? 1 : 0), Mile("10 DAYS WITH A TASK", 10, 700, l => l.save.days),
        };
        public bool Claimed(int i) => (save.medals >> i & 1) != 0; public bool Ripe(int i) => !Claimed(i) && Medals[i].has(this) >= Medals[i].much;
        /// <summary>How many milestones wait for him to take their coins.</summary>
        public int Ripes { get { int n = 0; for (int i = 0; i < Medals.Length; i++) if (Ripe(i)) n++; return n; } }
        /// <summary>Takes the coins of a milestone, once.</summary>
        public bool Claim(int i) { if (i < 0 || i >= Medals.Length || !Ripe(i)) return false; save.medals |= 1 << i; Gift(Medals[i].coins, Medals[i].name, "Milestone"); return true; }

        // --- What counts ----------------------------------------------------------------------------------------------------
        float drove, strode, sped, roamed, unhit; bool wild; float ticks;
        void Counts(in Now n, float dt)
        {
            placed = n.place; float go = Math.Min(n.speed, 110) * dt; if (n.knock > 1.5f) { Broke(Deed.Clean); unhit = 0; } if (n.walks) strode += Math.Min(n.speed, 8) * dt; else { drove += go; unhit += go; if (n.speed * 3.6f > 110) sped += go; if (wild) roamed += go; }
            // Small pieces are collected and added now and then: a large number would swallow them.
            ticks += dt; if (ticks < .5f) return; save.hours += ticks / 3600; ticks = 0; wild = !n.walks && map.On(n.place.X, n.place.Z, n.place.Y + .5f) != Surface.Road;
            if (drove > 0) { save.km += drove / 1000; Did(Deed.Drive, drove); drove = 0; } if (unhit > 0) { Did(Deed.Clean, unhit); unhit = 0; } if (sped > 0) { Did(Deed.Fast, sped); sped = 0; } if (roamed > 0) { Did(Deed.Rough, roamed); roamed = 0; } if (strode > 0) { save.walked += strode; Did(Deed.Walk, strode); strode = 0; }
        }
        void TasksStep(in Now n) { Days(); FirstsStep(); if (doing <= 0) Chores_(); }

        // --- What to do next --------------------------------------------------------------------------------------------------
        /// <summary>What stands in the box beside the map while he has no goal: the next first step, else the task of the day that is furthest. kind: 0 nothing, 1 a first step, 2 a task of the day; which: its number.</summary>
        public int Hint(out int which)
        {
            which = NextFirst; if (which >= 0) return 1; float most = -1; for (int i = 0; i < LifeSave.Tasks; i++) if (!Paid_(i) && Far(i) > most) { most = Far(i); which = i; } return most >= 0 && save.day > 0 ? 2 : 0;
        }
        /// <summary>The place for a first step or a task, when it has one: the nearest of its kind.</summary>
        public Place Spot(PlaceKind? kind, Vector3 from) => kind == null ? null : map.Places.Nearest(kind.Value, from);
    }
}
