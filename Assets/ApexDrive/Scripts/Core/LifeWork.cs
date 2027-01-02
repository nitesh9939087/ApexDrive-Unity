using System;
using System.Numerics;

namespace ApexDrive
{
    // The first jobs: the driving test, taxi, courier and road service; and the cards on which one chooses what to do next.
    public sealed partial class Life
    {
        // --- Something to choose from --------------------------------------------------------------------------------
        /// <summary>Up to three cards on the screen: loads of the truck, rides of the taxi, what the post has. One is marked; the large button or a tap takes it.</summary>
        public sealed class Choice { public string title; public int n, pick; public readonly string[] head = new string[3], small = new string[3], pay = new string[3]; public float time; }
        /// <summary>What he may choose from now, or null. time: seconds until the marked one is taken by itself, 0 when nobody hurries.</summary>
        public Choice choice { get; private set; } public int choices { get; private set; } readonly Choice cards = new Choice(); int taken = -1;
        /// <summary>Takes card number i.</summary>
        public void Pick(int i) { if (choice != null && i >= 0 && i < choice.n) { choice.pick = i; taken = i; } }
        /// <summary>Marks the next card.</summary>
        public void Next() { if (choice != null) choice.pick = (choice.pick + 1) % choice.n; }
        void Offer(string title, int n, float time) { cards.title = title; cards.n = n; cards.pick = 0; cards.time = time; choice = cards; choices++; taken = -1; }
        // True when one of the cards was taken in this step; its number is pick.
        bool Chosen(in Now n, float dt, string word)
        {
            var c = choice; if (c == null) return true;
            if (Press(n, word + c.head[c.pick])) taken = c.pick;
            if (c.time > 0 && (c.time -= dt) <= 0) taken = c.pick;
            if (taken < 0) return false;
            c.pick = taken; choice = null; taken = -1; button = null; return true;
        }

        // --- The driving test ----------------------------------------------------------------------------------------
        /// <summary>A question of the theory. right: the number of the right answer; why: what one should know about it.</summary>
        public sealed class Question { public string ask, why; public string[] answers; public int right; public Question(string ask, int right, string why, params string[] answers) { this.ask = ask; this.right = right; this.why = why; this.answers = answers; } }
        public static readonly Question[] Questions =
        {
            new Question("On which side of the road do you drive here?", 1, "Right-hand traffic, everywhere in this world.", "LEFT", "RIGHT", "WHERE IT IS SHADY"),
            new Question("How fast may you drive in the town?", 0, "60 in the town. The brakes are good, but not magic.", "60 KM/H", "90 KM/H", "AS FAST AS IT GOES"),
            new Question("How fast may you drive on roads outside the town?", 1, "90 out there. The bends come sooner than you think.", "60 KM/H", "90 KM/H", "200 KM/H"),
            new Question("And on the highway ring?", 2, "130 on the ring, and the slow lane is the right one.", "60 KM/H", "90 KM/H", "130 KM/H"),
            new Question("The traffic light is red. What now?", 0, "Red means stop. Even when nobody seems to look.", "STOP AND WAIT", "HOOT AND GO", "CLOSE YOUR EYES"),
            new Question("A police car behind you has its lights on.", 2, "Stop at the right side. Running away only makes it dearer.", "RACE IT", "WAVE", "PULL OVER AND STOP"),
            new Question("Somebody wants to cross at the bars.", 1, "Who walks goes first at a crossing.", "DRIVE AROUND THEM", "STOP AND LET THEM GO", "ASK FOR AN AUTOGRAPH"),
            new Question("Who may drive first at a green light?", 0, "Green is for you. Look left and right all the same.", "WHO HAS GREEN", "WHO IS LOUDER", "WHO HAS THE BIGGER CAR"),
            new Question("You drive behind a bus. How close?", 2, "Two seconds of room. Buses stop more often than you like.", "I READ ITS NUMBER PLATE", "I SIT IN IT", "TWO SECONDS BEHIND"),
            new Question("The tank is almost empty. What do you do?", 1, "Four stations stand on the map. Without petrol the car only crawls.", "SING", "GO TO THE PUMPS", "PUSH THE GAS HARDER"),
            new Question("You have hit a parked car. And now?", 0, "Stop, say sorry, and have it repaired at the garage.", "STOP AND HELP", "DRIVE OFF QUICKLY", "BLAME THE CAR"),
            new Question("A speed trap has flashed. What was that?", 2, "It measures how fast you are. In the town it costs money.", "LIGHTNING", "A FAN", "A RADAR"),
        };
        public const int Asks = 5, MayMiss = 1;
        /// <summary>The theory: which question, how many were right, and what was said to the last answer until he goes on.</summary>
        public sealed class Quiz { public int number, good, bad, picked = -1; public readonly int[] order = new int[Asks]; public Question now => Questions[order[Math.Min(number, Asks - 1)]]; public bool told => picked >= 0; public bool right => picked == now.right; }
        /// <summary>The theory of the driving test is on the screen; null: no.</summary>
        public Quiz quiz { get; private set; } public int quizzes { get; private set; }
        /// <summary>His answer to the question that is asked now. After it stands there why, and the next press goes on.</summary>
        public void Answer(int i) { var q = quiz; if (q == null || q.told || i < 0 || i >= q.now.answers.Length) return; q.picked = i; if (q.right) q.good++; else q.bad++; quizzes++; }
        /// <summary>Goes on to the next question, or out of the theory after the last one.</summary>
        public void Further()
        {
            var q = quiz; if (q == null || !q.told) return; q.number++; q.picked = -1; quizzes++; if (q.number < Asks) return;
            quiz = null; quizzes++; if (q.bad <= MayMiss) { save.theory = true; Said?.Invoke("THEORY PASSED", q.good + " of " + Asks + " right. Now show it on the road", true); Kept?.Invoke(); }
            else { Said?.Invoke("ONCE MORE", q.good + " of " + Asks + " right, " + (Asks - MayMiss) + " are enough", false); Ask(); }
        }
        void Ask()
        {
            quiz = new Quiz(); int n = Questions.Length; for (int i = 0; i < Asks; i++) { int k; bool had; do { k = dice.Of(n); had = false; for (int e = 0; e < i; e++) had |= quiz.order[e] == k; } while (had); quiz.order[i] = k; }
            quizzes++;
        }

        void School(in Now n, float dt)
        {
            if (step == 0)
            {
                if (quiz != null) { if (n.press && quiz.told) Further(); return; }
                if (n.speed > 1.2f || !In(Yard(Job.School), n.place)) return;
                // The theory first; who has passed it once need not do it again.
                if (!save.theory && !save.licence) { Ask(); return; }
                if (n.walks) { note = "Now get into the car"; return; }
                step = 1; faults = 0; fast = 0; ride = 0; Said?.Invoke("DRIVING TEST", "Not over 60 km/h, touch nothing", true); Goal(test[0], 13, "TEST  1/" + (test.Count + 1), "Follow the line"); return;
            }
            left = 3 - faults;
            if (!n.walks)
            {
                fast = n.speed * 3.6f > 66 ? fast + dt : Math.Max(0, fast - dt * 2); string why = n.knock > 2.2f ? "You hit something" : fast > 1.2f ? "Too fast" : null;
                if (why != null && ride <= 0) { faults++; fast = 0; ride = 2.5f; if (faults >= 3) { Said?.Invoke("NOT PASSED", why + ". Try again", false); Stop(false); return; } Said?.Invoke("FAULT " + faults + " OF 3", why, false); }
                ride -= dt;
            }
            if (step <= test.Count)
            {
                if (n.walks || Far(n.place) >= reach) return; step++;
                if (step <= test.Count) Goal(test[step - 1], 13, "TEST  " + step + "/" + (test.Count + 1), "Follow the line"); else Goal(YardSpot(Job.School), 12, "TEST  " + step + "/" + (test.Count + 1), "Park in the yard of the school"); return;
            }
            if (n.walks || n.speed >= .8f || !In(Yard(Job.School), n.place)) return;
            bool first = !save.licence; save.licence = true; Earn(first ? 600 : 50, first ? 150 : 10, "LICENCE!", first ? "Taxi, road service and more are open" : "You still know how"); Stop(false);
        }

        // --- Taxi ---------------------------------------------------------------------------------------------------
        /// <summary>A kind of customer: what it pays, how much it minds, from which stars on it calls.</summary>
        sealed class Guest { public string name, says; public float pay, minds, hurry; public float stars; public Guest(string name, string says, float pay, float minds, float hurry, float stars) { this.name = name; this.says = says; this.pay = pay; this.minds = minds; this.hurry = hurry; this.stars = stars; } }
        static readonly Guest[] Guests = { new Guest("EASY RIDE", "please", 1, 1, 0, 0), new Guest("IN A HURRY", "and quickly", 1.18f, .6f, 1, 0), new Guest("WANTS IT SMOOTH", "and gently, please", 1.15f, 1.9f, 0, 0), new Guest("VIP", "no bumps", 1.4f, 1.6f, 0, 4) };
        struct Call_ { public Vector3 spot, kerb, goal; public float way, face, far; public string from, to, who; public int mate, guest; }
        readonly Call_[] calls = new Call_[3]; Call_ call; float clock;
        /// <summary>The cab of the company; from this level on he drives with his own car.</summary>
        public const int OwnCab = 3;
        static float Stars(float rating) => rating <= 0 ? 1 : 1 + .04f * (rating - 3);

        void Taxi(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Taxi), n.place)) { vehicle = Level < OwnCab ? "cab" : null; Calls(n); } return; }
            // Which ride? After some seconds the marked one is taken.
            if (step == 4) { if (!Chosen(n, dt, "TAKE: ")) return; Come(calls[cards.pick]); return; }
            if (step == 1)
            {
                // The customer waits. Close enough and standing: he walks to the door.
                if (soul == null || !soul.on) { Calls(n); return; }
                if (n.walks || Far(n.place) > 11 || n.speed > .7f) { soul.goal = spot; note = n.walks ? "Get back into the car" : who + " waits"; soul.then = Far(n.place) < 60 ? Act.Talk : Act.Idle; return; }
                var door = Door_(n, soul.place); soul.goal = door; note = who + " gets in"; if (Flat(soul.place, door) > .9f) return;
                soul.on = false; ride = Flat(call.goal, n.place); mood = 1; hurry = 0; step = 2; var g = Guests[call.guest]; clock = g.hurry > 0 ? 16 + ride * 1.35f / 11 : 0; Said?.Invoke(who, "To " + call.to + ", " + g.says, true); Goal(call.goal, 9, call.to, "Bring " + who + " there"); return;
            }
            if (step == 2)
            {
                // Blows and hard braking spoil the ride, and dawdling does a little.
                var g = Guests[call.guest]; hurry += dt; if (clock > 0) { left = Math.Max(0, clock - hurry); if (hurry > clock) mood -= dt * .012f; }
                if (!n.walks) { if (n.knock > 1.5f) mood -= Math.Min(.35f, .06f + n.knock * .02f) * g.minds; if (n.slow > 9) mood -= dt * .05f * g.minds; if (swing > 12) mood -= dt * .03f * g.minds; }
                mood = Math.Clamp(mood - dt * .0012f, 0, 1); if (mood <= .02f) { Star(1); Lost("CUSTOMER LEFT", who + " had enough"); left = -1; Calls(n); return; }
                if (n.walks || Far(n.place) > reach || n.speed > .7f) return;
                var out_ = Door_(n, goal + (goal - n.place)); soul = streets.Send(0, mate, out_, MathF.Atan2(n.carAhead.X, n.carAhead.Z)); soul.goal = Curb(goal); soul.then = Act.Idle; save.trips++; bool clean = mood > .9f; if (clean) { save.perfect++; Did(Deed.Perfect); } Did(Deed.Ride);
                Star(1 + 4 * Math.Clamp(mood * 1.06f, 0, 1)); float pay = (26 + ride * .125f) * g.pay * Stars(save.rating), tip = pay * .3f * Math.Max(0, mood - .5f) * 2; string stars = save.rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " STARS";
                Earn(pay * (.6f + .4f * mood) + tip, 16 + (int)(ride * .02f), clean ? "PERFECT RIDE" : mood > .6f ? "GOOD RIDE" : "RIDE DONE", tip > 5 ? "With a tip, " + stars : stars); mood = left = -1; step = 3; hasGoal = false; hurry = 0; return;
            }
            hurry += dt; if (hurry > 1.6f) Calls(n);
        }
        void Star(float s) { save.rated++; save.rating = save.rating <= 0 ? s : save.rating + (s - save.rating) / Math.Min(save.rated, 15); }
        // Three who have called; he takes one of them.
        void Calls(in Now n)
        {
            mood = left = -1; hasGoal = false; step = 4; int k = 0;
            for (int i = 0; i < 3; i++)
            {
                ref var c = ref calls[k]; if (!Pavement(n.place, 50, 320, out c.spot, out c.kerb, out c.face, out c.from) && !Pavement(n.place, 50, 2500, out c.spot, out c.kerb, out c.face, out c.from)) continue;
                if (!Pavement(c.kerb, i == 2 ? 420 : 230, i == 2 ? 1100 : 560, out _, out c.goal, out c.way, out c.to) && !Pavement(c.kerb, 120, 2000, out _, out c.goal, out c.way, out c.to)) continue;
                c.guest = i == 0 ? 0 : save.rating >= Guests[3].stars && dice.Next() < .4f ? 3 : dice.Of(3); c.mate = Somebody(); c.who = Name(c.mate); c.far = Flat(c.goal, c.kerb); var g = Guests[c.guest];
                cards.head[k] = c.who; cards.small[k] = g.name + "\nTO " + c.to; cards.pay[k] = "~" + Five((26 + c.far * .125f) * g.pay * Stars(save.rating) * 1.3f * More * (1 + Streak)); k++;
            }
            if (k == 0) { Stop(); return; }
            Offer("WHO DO YOU DRIVE?", k, 8);
        }
        void Come(in Call_ c)
        {
            call = c; mood = -1; step = 1; spot = c.spot; spot.Y = map.Height(spot.X, spot.Z, spot.Y + 1); mate = c.mate; who = c.who; way = c.face; soul = streets.Send(0, mate, spot, way); Goal(c.kerb, 9, c.from, who + " waits");
        }

        // --- Courier ------------------------------------------------------------------------------------------------
        bool meal; Place kitchen; float heat;
        void Courier(in Now n, float dt)
        {
            if (step == 0)
            {
                if (n.speed >= 1.5f || !In(Yard(Job.Courier), n.place)) return; kitchen = null; foreach (var p in map.Places.all) if (p.kind == PlaceKind.Cafe && (kitchen == null || dice.Next() < .5f)) kitchen = p;
                cards.head[0] = "PARCELS"; cards.small[0] = "4 DOORS\nNO HURRY"; cards.pay[0] = "~" + Five(4 * 50 * More * (1 + Streak)); cards.head[1] = "HOT FOOD"; cards.small[1] = "3 DOORS, WITH THE CLOCK\n" + (kitchen?.name ?? ""); cards.pay[1] = "~" + Five(3 * 65 * More * (1 + Streak));
                step = 3; hasGoal = false; Offer("WHAT DO YOU TAKE ALONG?", kitchen == null ? 1 : 2, 10); return;
            }
            if (step == 3)
            {
                if (!Chosen(n, dt, "TAKE: ")) return; meal = cards.pick == 1; if (meal) { step = 4; Goal(kitchen.spot, Math.Max(6, kitchen.a), kitchen.name, "Fetch the hot food"); return; }
                stops = 4; Said?.Invoke("4 PARCELS", "Bring them to the doors", true); Deliver(n); return;
            }
            if (step == 4)
            {
                // At the kerb before the kitchen, or at its door.
                if (!(n.walks ? kitchen.AtDoor(n.place) : kitchen.InSpot(n.place) && still > .5f)) return; stops = 3; heat = 50; Said?.Invoke("3 MEALS, STILL HOT", "Be quick: cold food brings less", true); Deliver(n); return;
            }
            if (step == 1)
            {
                hurry -= dt; left = Math.Max(0, hurry); if (meal) mood = Math.Clamp(hurry / heat, 0, 1); int all = meal ? 3 : 4; string what = meal ? "Meal " : "Parcel ";
                note = n.walks ? Far(n.place) > 60 ? "Take the car, it is far" : "Ring at the door" : Far(n.place) < 45 ? "Get out and bring it" : what + (all + 1 - stops) + " of " + all; if (!n.walks || Far(n.place) > reach) return; if (!Press(n, "HAND OVER")) return; Start("HANDING OVER", Act.Use); step = 2; return;
            }
            if (step == 2)
            {
                if (!n.walks) { Rest(); step = 1; return; } doing += dt / 1.4f; button = ""; if (doing < 1) return; Rest(); save.parcels++; Did(Deed.Parcel); bool quick = hurry > 0; if (quick) { save.quick++; Did(Deed.Quick); } else row = 0;
                float warm = meal ? .55f + .45f * mood : 1; Earn(meal ? (27 + ride * .1f) * (quick ? 1.25f : 1) * warm : 25 + ride * .08f + (quick ? 7 : 0), 15, quick ? meal ? "STILL HOT" : "RIGHT ON TIME" : meal ? "A LITTLE COLD" : "DELIVERED", stops > 1 ? stops - 1 + " left" : "All of them");
                if (--stops > 0) Deliver(n); else { left = mood = -1; Goal(YardSpot(Job.Courier), 12, "POST", "Fetch more"); step = 0; }
            }
        }
        void Deliver(in Now n)
        {
            step = 1; int best = -1; for (int i = 0; i < 300; i++)
            {
                int k = dice.Of(map.houses.Count); var h = map.houses[k]; if (h.kind > 4 || h.floors < 1) continue; var d = Door(h); float l = (d - n.place).Length(); if (l < 90 || l > 420 || map.OnPad(d.X, d.Z, out _) > .5f) continue;
                var close = Curb(d); if ((close - d).LengthSquared() > 16 * 16 || close == d) continue; best = k; break;
            }
            if (best < 0) { Stop(); return; }
            var to = Door(map.houses[best]); ride = (to - n.place).Length(); hurry = meal ? 34 + ride / 8 : 45 + ride / 7; heat = hurry; Goal(to, 2.4f, meal ? "HOT FOOD" : "PARCEL", (meal ? "Meal " : "Parcel ") + ((meal ? 4 : 5) - stops) + (meal ? " of 3" : " of 4"), true);
        }

        // --- Road service -------------------------------------------------------------------------------------------
        enum Trouble { Engine, Petrol, Battery } Trouble trouble; Place pump; bool canned;
        void Service(in Now n, float dt)
        {
            if (step == 0) { if (n.speed < 1.5f && In(Yard(Job.Service), n.place)) Breakdown(n); return; }
            if (step == 4)
            {
                // First to the pumps: somebody out there has run dry.
                if (broken == null) { Breakdown(n); return; } note = "Fetch petrol for " + who; if (!pump.InSpot(n.place) || still < .5f && !n.walks) return;
                canned = true; step = 1; Said?.Invoke("THE CAN IS FULL", "Bring it to " + who, true); Goal(spot, 1.9f, "OUT OF PETROL", who + " waits for you", true); return;
            }
            if (step == 1)
            {
                if (broken == null) { Breakdown(n); return; } bool near = Far(n.place) < 40; float cable = Flat(n.car, broken.place);
                note = n.walks ? Far(n.place) > 50 ? "Take the car, it is far" : trouble == Trouble.Engine ? "Look under the hood" : trouble == Trouble.Petrol ? "Pour the petrol in" : cable > Cable ? "Your car is too far away for the cable" : "Connect the cable" : near ? trouble == Trouble.Battery && cable > Cable ? "Park close to the car" : "Get out and help" : who + " needs help";
                if (!n.walks || Far(n.place) > reach || trouble == Trouble.Battery && cable > Cable) return; if (!Press(n, trouble == Trouble.Engine ? "REPAIR" : trouble == Trouble.Petrol ? "POUR IT IN" : "CONNECT THE CABLE")) return;
                Start(trouble == Trouble.Engine ? "REPAIRING" : trouble == Trouble.Petrol ? "POURING" : "CHARGING", trouble == Trouble.Petrol ? Act.Use : Act.Fix); step = 2; return;
            }
            if (step == 2)
            {
                if (!n.walks || Far(n.place) > reach + 1.5f) { Rest(); step = 1; return; } doing += dt / (trouble == Trouble.Engine ? 5.5f : 4); button = ""; if (doing < 1) return; Rest(); save.fixes++; Did(Deed.Repair); if (soul != null) soul.then = Act.Dance; if (broken != null) broken.loose = false;
                float far = trouble == Trouble.Petrol ? 24 : trouble == Trouble.Battery ? 8 : 0; Earn(66 + far + ride * .095f, 24, trouble == Trouble.Petrol ? "READY TO GO" : trouble == Trouble.Battery ? "FULL OF ENERGY" : "IT RUNS AGAIN", who + " says thank you"); hasGoal = false; step = 3; hurry = 0; return;
            }
            hurry += dt; if (hurry > 2.5f) Breakdown(n);
        }
        const float Cable = 12;
        void Breakdown(in Now n)
        {
            Away(); step = 1; canned = false; for (int i = 0; i < 500; i++)
            {
                var r = map.roads[dice.Of(map.roads.Count)]; if (!r.Paved) continue; int row = dice.Of(r.n); if ((r.flags[row] & (OpenMap.Bridge | OpenMap.RailLeft | OpenMap.RailRight)) != 0 || Math.Abs(r.den[row]) < 170 || Math.Abs(r.bend[row]) > .01f || !r.closed && (row < 12 || row > r.n - 12)) continue;
                int hand = dice.Next() < .5f ? 1 : -1; var at = r.At(row, hand * (r.half + 1.3f)); float d = (at - n.place).Length(); if (d < 140 || d > (i < 250 ? 650 : 2500) || map.Taken(at.X, at.Z, r.number) || Corner(at, 26) || Blocked(at)) continue;
                var ahead = r.Ahead(row) * hand; at.Y = map.Height(at.X, at.Z, at.Y + 1); broken = streets.Park(at, ahead); spot = at + ahead * (broken.ride.half + .75f); ride = d; mate = Somebody(); who = Name(mate);
                var right = new Vector3(ahead.Z, 0, -ahead.X); var stand = at + right * (broken.ride.wide + .9f) + ahead * (broken.ride.half * .6f); soul = streets.Send(0, mate, stand, MathF.Atan2(-right.X, -right.Z)); soul.then = soul.act = Act.Talk;
                trouble = (Trouble)dice.Of(3); if (trouble == Trouble.Petrol) { pump = map.Places.Nearest(PlaceKind.Fuel, n.place); if (pump == null || Flat(pump.spot, n.place) > 600) trouble = Trouble.Engine; }
                if (trouble == Trouble.Petrol) { ride = Flat(pump.spot, n.place) + Flat(pump.spot, at); step = 4; Goal(pump.spot, 7, pump.name, "Fetch petrol for " + who); return; }
                Goal(spot, 1.9f, trouble == Trouble.Battery ? "FLAT BATTERY" : "BREAKDOWN", who + " needs help", true); return;
            }
            Stop();
        }
    }
}
