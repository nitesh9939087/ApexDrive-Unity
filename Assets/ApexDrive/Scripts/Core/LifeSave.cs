using System;

namespace ApexDrive
{
    /// <summary>
    /// What came later to the life that is kept: all jobs, savings and debts, the first steps, the tasks of the day, milestones, and what was done so far.
    /// A save that was written before has none of these fields: then they are as they stand here. Fields may only be added.
    /// </summary>
    public sealed partial class LifeSave
    {
        // How often: passengers and whole rounds of the bus, loads of the truck, patients, meals, tanks filled, rides without a fault, parcels in time, repairs of the own car, new clothes.
        public int riders, rounds, loads, patients, meals, fills, perfect, quick, repairs, dresses;
        /// <summary>Coins earned at work since the beginning, coins of all fines, what he still owes, what lies in the bank.</summary>
        public int earned, fines, debt, bank;
        /// <summary>Kilometres driven, metres walked, hours in the open world.</summary>
        public float km, walked, hours;
        /// <summary>Stars that his passengers give him, 1 to 5, and how many have; the theory of the driving test is passed.</summary>
        public float rating; public int rated; public bool theory;
        /// <summary>Seconds for which he is still well fed; the day on which he took the last free can of petrol.</summary>
        public float fed; public int can;
        /// <summary>A bit for each first step that is done; known: what was done before there were first steps has been looked up; a bit for each milestone that was paid.</summary>
        public int first, medals; public bool known;
        /// <summary>The tasks of one day: which day, which three, how far, and bits for the ones that are paid (the fourth bit: all three). places: bits of the places seen on that day.</summary>
        public int day, paid, places; public int[] task = new int[Tasks]; public float[] did = new float[Tasks];
        /// <summary>Tasks done since the beginning, days on which one was done, the last of them, and the weekly rewards that were given for them.</summary>
        public int tasks, days, lastDay, weeks;
        public const int Tasks = 3;

        static float Sound(float v, float most = 1e9f) => float.IsNaN(v) ? 0 : Math.Clamp(v, 0, most);
        partial void MendMore()
        {
            if (task == null || task.Length != Tasks || did == null || did.Length != Tasks) { task = new int[Tasks]; did = new float[Tasks]; day = paid = places = 0; }
            for (int i = 0; i < Tasks; i++) { did[i] = Sound(did[i]); if (task[i] < 0 || task[i] >= Life.Chores.Length) { day = paid = places = 0; task[i] = 0; } }
            km = Sound(km); walked = Sound(walked); hours = Sound(hours); rating = Sound(rating, 5); fed = Sound(fed, Life.FedFor); debt = Math.Max(0, debt); bank = Math.Max(0, bank); earned = Math.Max(0, earned); fines = Math.Max(0, fines);
        }

        partial void JoinMore(LifeSave o)
        {
            riders = Math.Max(riders, o.riders); rounds = Math.Max(rounds, o.rounds); loads = Math.Max(loads, o.loads); patients = Math.Max(patients, o.patients); meals = Math.Max(meals, o.meals);
            fills = Math.Max(fills, o.fills); perfect = Math.Max(perfect, o.perfect); quick = Math.Max(quick, o.quick); repairs = Math.Max(repairs, o.repairs); dresses = Math.Max(dresses, o.dresses);
            // Who has paid on one of the two phones owes nothing any more. What lies in the bank: Save.Join puts that right together with the coins.
            earned = Math.Max(earned, o.earned); fines = Math.Max(fines, o.fines); debt = Math.Min(debt, o.debt); bank = Math.Max(bank, o.bank);
            km = Math.Max(km, o.km); walked = Math.Max(walked, o.walked); hours = Math.Max(hours, o.hours); theory |= o.theory; fed = Math.Max(fed, o.fed); can = Math.Max(can, o.can); known |= o.known; first |= o.first; medals |= o.medals;
            if (o.rated > rated || o.rated == rated && o.rating > rating) { rated = o.rated; rating = o.rating; }
            tasks = Math.Max(tasks, o.tasks); weeks = Math.Max(weeks, o.weeks);
            // Each of the two may have had its task on a day of its own: then the later one has one more than the earlier one at least.
            days = lastDay == o.lastDay ? Math.Max(days, o.days) : lastDay > o.lastDay ? Math.Max(days, o.days + (o.days > 0 || days > 0 ? 1 : 0)) : Math.Max(o.days, days + (o.days > 0 || days > 0 ? 1 : 0)); lastDay = Math.Max(lastDay, o.lastDay);
            // The tasks of the later day count; of the same day what was done on both, and nothing is paid a second time.
            bool same = day == o.day && task[0] == o.task[0] && task[1] == o.task[1] && task[2] == o.task[2];
            if (same) { paid |= o.paid; places |= o.places; for (int i = 0; i < Tasks; i++) did[i] = Math.Max(did[i], o.did[i]); }
            else if (o.day > day || o.day == day && Further(o, this)) { int had = o.day == day ? paid : 0; day = o.day; paid = o.paid; places = o.places; Array.Copy(o.task, task, Tasks); Array.Copy(o.did, did, Tasks); if (had > 0) paid |= had & 8; }
            else if (o.day == day) paid |= o.paid & 8;
        }
        // Of two sets of tasks for the same day the one in which more is paid; then the one with the larger numbers, so that both phones choose the same one.
        static bool Further(LifeSave a, LifeSave b)
        {
            int Bits(int v) { int n = 0; for (; v != 0; v &= v - 1) n++; return n; }
            int p = Bits(a.paid), q = Bits(b.paid); if (p != q) return p > q;
            for (int i = 0; i < Tasks; i++) if (a.task[i] != b.task[i]) return a.task[i] > b.task[i];
            return false;
        }

        partial void CopyMore(LifeSave c) { c.task = (int[])task.Clone(); c.did = (float[])did.Clone(); }
    }
}
