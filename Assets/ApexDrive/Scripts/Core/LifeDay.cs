using System;
using System.Numerics;

namespace ApexDrive
{
    // The day round the work: petrol, the garage, food, clothes, the bank, resting at home, pay day.
    public sealed partial class Life
    {
        /// <summary>The body of his car, as the damage of the car sees it (Core/Harm.cs): how whole it is, 0 to 1; what the repair costs; the repair. patch: a rough one for who has no coins, may be missing.</summary>
        public sealed class Body { public Func<float> health; public Func<int> price; public Action repair, patch; }
        /// <summary>Set by whoever knows the car. Without it nothing can be repaired.</summary>
        public Body body;
        /// <summary>A place wants a page of the screen: "bank", "clothes", "cars".</summary>
        public Action<string> Opens;
        public const int MealPrice = 25, DressPrice = 50, HelpPrice = 40; public const float CanFor = .10f, HelpFor = .25f;
        /// <summary>Savings grow by 2 % on each pay day, by so many coins at most.</summary>
        public const int GrowMost = 150; public const float Grows = .02f;
        /// <summary>The place of the town where he is now, or null.</summary>
        public Place here { get; private set; } float look, eating, resting; Estate bed;
        /// <summary>The day of today as a number. Only tests put another one here.</summary>
        public Func<int> Today = () => (int)(DateTime.Now.Date - new DateTime(2020, 1, 1)).TotalDays;

        partial void DayStep(in Now n, float dt)
        {
            save.fed = Math.Max(0, save.fed - dt); Counts(n, dt); look -= dt; if (look <= 0) { look = .2f; here = Where(n); if (here != null && still > .3f) Seen(here); TasksStep(n); }
            // A meal and a rest at home take a moment; who walks away ends them.
            if (eating > 0) { if (n.speed > 2.3f) { eating = 0; Rest(); } else { eating += dt / 2.2f; doing = Math.Min(.99f, eating); button = ""; if (eating >= 1) { eating = 0; Rest(); Fed(); } } }
            if (resting > 0) { if (n.speed > 2.3f || !n.walks) { resting = 0; Rest(); } else { resting += dt / 2.6f; doing = Math.Min(.99f, resting); button = ""; if (resting >= 1) { resting = 0; Rest(); Slept(); } } }
        }
        // On foot it is the door of a house, in the car the piece of ground or of the kerb that belongs to it.
        Place Where(in Now n)
        {
            var all = map.Places.all; for (int i = 0; i < all.Count; i++) { var p = all[i]; if (n.walks && p.house >= 0 ? p.AtDoor(n.place, 3.4f) : p.InSpot(n.place)) return p; }
            return null;
        }

        // What can be done at this place, with whatever job. True when the button says something.
        bool Errand(in Now n)
        {
            if (!n.walks && save.fuel < .015f && vehicle == null && n.speed < 1 && here?.kind != PlaceKind.Fuel)
            {
                // Run dry: a can for nothing once a day, then the road service for a few coins. Without both the car crawls to the pumps.
                if (save.can != Today()) { if (Press(n, "OPEN THE SPARE CAN")) { save.can = Today(); save.fuel = Math.Min(1, save.fuel + CanFor); Said?.Invoke("SPARE CAN", "10 %: enough to the next pumps. A new one comes tomorrow", true); Kept?.Invoke(); } return true; }
                if ((Coins?.Invoke() ?? 0) >= HelpPrice) { if (Press(n, Word("CALL PETROL HELP   ", HelpPrice))) CallHelp(); return true; }
            }
            if (here == null) return false; bool stands = n.walks || n.speed < 1.5f && (here.house < 0 || still > .7f);
            switch (here.kind)
            {
                case PlaceKind.Fuel:
                    if (n.walks || n.speed >= 1.5f || save.fuel > .97f || vehicle != null) return false; int cost = FillCost(); if (Press(n, Word("FILL UP   ", cost))) Fill(); return true;
                case PlaceKind.Garage:
                    if (n.walks || n.speed >= 1.5f || body == null || body.health() > .985f) return false; if (Press(n, Word("REPAIR   ", body.price()))) Mended(); return true;
                case PlaceKind.Cafe:
                    if (!stands || save.fed > FedFor * .75f) return false; if (Press(n, Word("EAT SOMETHING   ", MealPrice))) { if ((Coins?.Invoke() ?? 0) < MealPrice) Said?.Invoke("NO COINS", "A meal costs " + MealPrice, false); else { Paid?.Invoke(-MealPrice); eating = .001f; Start("EATING", Act.Use); } } return true;
                case PlaceKind.Clothes: if (!stands) return false; if (Press(n, save.dresses == 0 ? "NEW CLOTHES" : Word("NEW CLOTHES   ", DressPrice))) Opens?.Invoke("clothes"); return true;
                case PlaceKind.Bank: if (!stands) return false; if (Press(n, "BANK")) Opens?.Invoke("bank"); return true;
                case PlaceKind.Dealer: if (!stands || vehicle != null) return false; if (Press(n, "LOOK AT THE CARS")) Opens?.Invoke("cars"); return true;
            }
            return false;
        }

        // --- Petrol ---------------------------------------------------------------------------------------------------
        /// <summary>What it costs to fill the tank now.</summary>
        public int FillCost() => Math.Max(5, Five((1 - save.fuel) * FuelPrice));
        void Fill()
        {
            int cost = FillCost(), has = Coins?.Invoke() ?? 0;
            // Who has nothing at all still gets so much that he can drive to work.
            if (has < 5) { if (save.fuel < CanFor) { save.fuel = CanFor; Said?.Invoke("A LITTLE PETROL", "On the house. A job pays the next one", true); } else Said?.Invoke("NO COINS", "A job pays the next tank", false); Kept?.Invoke(); return; }
            float much = has >= cost ? 1 : has / (float)cost; save.fuel = Math.Min(1, save.fuel + (1 - save.fuel) * much); Paid?.Invoke(-Math.Min(has, cost)); save.fills++; Did(Deed.Fill); Said?.Invoke(much >= 1 ? "TANK FILLED" : "AS FAR AS THE COINS GO", much >= 1 ? null : "The tank is at " + (int)(save.fuel * 100) + " %", true); Kept?.Invoke();
        }
        /// <summary>Somebody brings petrol to where he stands. False when he cannot pay it or needs none.</summary>
        public bool CallHelp()
        {
            if (save.fuel > .5f || vehicle != null) { Said?.Invoke("NO NEED", "There is enough in the tank", false); return false; }
            if ((Coins?.Invoke() ?? 0) < HelpPrice) { Said?.Invoke("NO COINS", "Petrol help costs " + HelpPrice, false); return false; }
            Paid?.Invoke(-HelpPrice); save.fuel = Math.Min(1, save.fuel + HelpFor); Said?.Invoke("PETROL IS HERE", "25 % in the tank", true); Kept?.Invoke(); return true;
        }

        // --- Garage, food, clothes --------------------------------------------------------------------------------------
        void Mended()
        {
            int cost = Math.Max(0, body.price()), has = Coins?.Invoke() ?? 0; if (has < cost) { if (has < cost / 2) { (body.patch ?? body.repair)?.Invoke(); Said?.Invoke("ROUGHLY REPAIRED", "For nothing. Come back with coins", true); Kept?.Invoke(); return; } cost = has; }
            body.repair?.Invoke(); Paid?.Invoke(-cost); save.repairs++; Did(Deed.Fix); Said?.Invoke("GOOD AS NEW", "-" + cost + " COINS", true); Kept?.Invoke();
        }
        void Fed() { save.fed = FedFor; save.meals++; Did(Deed.Meal); Said?.Invoke("WELL FED", "+10 % pay for 10 minutes", true); Kept?.Invoke(); }
        /// <summary>What it costs to put on something else here: nothing at home and for the first time, 50 in the shop for clothes, below zero: not here.</summary>
        public int DressCost => save.dresses == 0 || AtHome ? 0 : here != null && here.kind == PlaceKind.Clothes ? DressPrice : -1;
        /// <summary>He wants to be somebody else. False when he may not do it here or cannot pay it.</summary>
        public bool Dress(int who)
        {
            if (who == save.who) return true; int cost = DressCost; if (cost < 0) { Said?.Invoke("NOT HERE", "At home for nothing, at " + (map.Places.First(PlaceKind.Clothes)?.name ?? "the shop") + " for " + DressPrice, false); return false; }
            if ((Coins?.Invoke() ?? 0) < cost) { Said?.Invoke("NO COINS", "New clothes cost " + cost, false); return false; }
            if (cost > 0) Paid?.Invoke(-cost); save.dresses++; save.who = who; Did(Deed.Dress); Kept?.Invoke(); return true;
        }

        // --- At home ----------------------------------------------------------------------------------------------------
        Vector3 placed; /// <summary>He stands before a door of his own house.</summary>
        public bool AtHome => Mine(placed) != null;
        Estate Mine(Vector3 p) { foreach (var e in estates) if (!e.shop && Owns(e) && Flat(e.door, p) < 3.5f) return e; return null; }
        // Resting ends the pay period now: paid is the part of it that has gone by.
        void Slept() { float share = Math.Min(1, save.worked / PayEvery); save.worked = 0; save.fuel = Math.Max(save.fuel, 0); PayDay(share); }
        bool Bed(in Now n) { bed = n.walks ? Mine(n.place) : null; if (bed == null || save.worked < 60) return false; if (Press(n, "REST AT HOME")) { resting = .001f; Start("RESTING", Act.Sit); } return true; }

        // --- Pay day and the bank -----------------------------------------------------------------------------------------
        /// <summary>What the savings bring on the next pay day.</summary>
        public int Grown => Math.Min(GrowMost, (int)(save.bank * Grows));
        void PayDay(float share)
        {
            int c = share >= 1 ? Income : Five(Income * share), more = share >= 1 ? Grown : (int)(Grown * share); if (share >= 1) { save.paydays++; Did(Deed.PayDay); } save.bank += more; int owed = Give(c);
            Said?.Invoke(share >= 1 ? "PAY DAY" : "WELL RESTED", "+" + c + " COINS" + (owed > 0 ? ", " + owed + " of them for what you owe" : "") + (more > 0 ? "   +" + more + " in the bank" : ""), true); Kept?.Invoke();
        }
        public bool AtBank => here != null && here.kind == PlaceKind.Bank;
        /// <summary>Puts coins into the bank, or takes them out again (below zero). As much of it as there is. Gives how many moved.</summary>
        public int Bring(int coins)
        {
            int has = Math.Max(0, Coins?.Invoke() ?? 0), c = coins >= 0 ? Math.Min(coins, has) : -Math.Min(-coins, save.bank); if (c == 0) return 0;
            save.bank += c; Paid?.Invoke(-c); Kept?.Invoke(); return c;
        }
        /// <summary>Pays what he owes, as much of it as he can.</summary>
        public int PayDebt() { int c = Math.Min(save.debt, Math.Max(0, Coins?.Invoke() ?? 0)); if (c <= 0) return 0; save.debt -= c; Paid?.Invoke(-c); Said?.Invoke(save.debt > 0 ? "PARTLY PAID" : "ALL PAID", "-" + c + " COINS", true); Kept?.Invoke(); return c; }
    }
}
