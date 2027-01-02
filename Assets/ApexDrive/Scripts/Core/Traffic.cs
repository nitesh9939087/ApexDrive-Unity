using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>A kind of vehicle of the everyday traffic. model: number in Cars.All, or -1 for the ones of World/Traffic.apx, whose shapes begin with its id.</summary>
    public sealed class Ride
    {
        public string id; public int model = -1, coats = 1; public float wide, half, high, mass, slow, fast, share; public bool heavy, painted;            // painted: one shape in many paints; else each coat has a picture of its own
        /// <summary>Hubs of the wheels, as in CarModel.</summary>
        public float frontX, frontZ, rearX, rearZ, radius;
        /// <summary>Head lamps and rear lamps: metres to the side, and high.</summary>
        public float lampX, lampY, tailX, tailY;
        /// <summary>One shape in the colours of a company, from World/Livery.apx: taxi, ambulance, bus with a board.</summary>
        public bool dressed;
        /// <summary>How many of all in the town; below zero: as many as on the endless road.</summary>
        public float town = -1; public float InTown => town < 0 ? share : town;
        /// <summary>Too long for the corners of the town: it stays on the highway. The city bus knows its way, and goes straight on there.</summary>
        public bool Long => heavy && half > 4; public bool Streets => !Long || id == "citybus";
    }

    public static class Rides
    {
        /// <summary>What everyday cars wear: numbers of Coats.</summary>
        public static readonly int[] Paints = { 1, 5, 1, 2, 4, 6, 1, 3, 8, 9, 8, 12, 9, 11, 13, 22, 15, 18, 14, 10 };
        // slow, fast: what they like to drive, metres each second. share: how many of all.
        public static readonly Ride[] All =
        {
            Car(8, 24, 33, 7), Car(11, 24, 34, 7), Car(2, 19, 27, 4), Car(9, 25, 35, 4), Car(12, 28, 37, 4), Car(10, 27, 36, 4), Car(1, 26, 36, 2), Car(13, 26, 37, 2), Car(19, 24, 34, 3),
            new Ride { id = "auto", coats = 2, wide = .70f, half = 1.40f, high = 1.78f, mass = 520, slow = 13, fast = 16.5f, share = 5, frontX = 0, frontZ = 1.02f, rearX = .56f, rearZ = -.82f, radius = .24f, lampX = 0, lampY = .78f, tailX = .575f, tailY = .72f },
            new Ride { id = "van", coats = 3, wide = .86f, half = 2.15f, high = 1.95f, mass = 1500, slow = 18, fast = 26, share = 8, frontX = .70f, frontZ = 1.42f, rearX = .70f, rearZ = -1.28f, radius = .32f, lampX = .62f, lampY = .74f, tailX = .745f, tailY = 1.0f },
            new Ride { id = "truck", coats = 3, wide = 1.24f, half = 4.30f, high = 3.25f, mass = 11000, slow = 14, fast = 20, share = 11, heavy = true, frontX = 1.02f, frontZ = 2.90f, rearX = 1.02f, rearZ = -2.35f, radius = .50f, lampX = .95f, lampY = .97f, tailX = 1.0f, tailY = .81f },
            new Ride { id = "tanker", coats = 2, wide = 1.24f, half = 4.90f, high = 3.25f, mass = 14000, slow = 13, fast = 19, share = 4, heavy = true, frontX = 1.02f, frontZ = 3.45f, rearX = 1.02f, rearZ = -2.95f, radius = .50f, lampX = .95f, lampY = .97f, tailX = 1.0f, tailY = .81f },
            new Ride { id = "bus", coats = 3, wide = 1.27f, half = 5.40f, high = 3.20f, mass = 12000, slow = 18, fast = 25, share = 7, heavy = true, frontX = 1.05f, frontZ = 3.35f, rearX = 1.05f, rearZ = -2.75f, radius = .50f, lampX = .93f, lampY = .97f, tailX = 1.12f, tailY = 1.6f },
            // Everyday cars made with Car Studio of unitycoder.com (Tools/endless/carstudio): they wear the same paints as the cars of the garage.
            Plain("sedan", 23, 32, 11, .90f, 2.31f, 1.45f, 1350, .78f, 1.39f, .33f, .36f, .6f, .465f, .645f), Plain("hatch", 22, 30, 10, .875f, 1.95f, 1.50f, 1120, .76f, 1.23f, .31f, .35f, .6f, .45f, .665f), Plain("suv", 22, 31, 11, .975f, 2.35f, 1.80f, 1900, .83f, 1.41f, .40f, .52f, .81f, .8f, .75f),
            Plain("sport", 28, 38, 6, .975f, 2.20f, 1.20f, 1400, .83f, 1.32f, .33f, .4f, .575f, .505f, .605f), Plain("pickup", 20, 28, 8, .975f, 2.75f, 1.85f, 2100, .83f, 1.71f, .40f, .55f, .82f, .85f, .81f), Plain("mover", 19, 28, 8, 1.0f, 2.50f, 2.10f, 2000, .87f, 1.58f, .36f, .53f, .67f, .82f, .69f), Plain("box", 16, 23, 8, 1.15f, 3.25f, 3.10f, 5000, 1.0f, 1.95f, .46f, .81f, .93f, .88f, .695f, true),
            // In the colours of a company (Tools/livery.py): the same that one can work with, and a van that brings parcels.
            Dressed("cab", 3, 15, Car(11, 23, 31, 0)), Dressed("medic", 1, 2.5f, Plain("medic", 22, 29, 0, 1.0f, 2.50f, 2.10f, 2400, .87f, 1.58f, .36f, .53f, .67f, .82f, .69f)),
            Dressed("citybus", 0, 7, new Ride { wide = 1.27f, half = 5.42f, high = 3.20f, mass = 11000, slow = 16, fast = 22, heavy = true, frontX = 1.05f, frontZ = 3.35f, rearX = 1.05f, rearZ = -2.75f, radius = .50f, lampX = .80f, lampY = .80f, tailX = 1.10f, tailY = 1.24f }),
            Dressed("hauler", 5, 5, Plain("hauler", 16, 23, 0, 1.15f, 3.25f, 3.10f, 5500, 1.0f, 1.95f, .46f, .81f, .93f, .88f, .695f, true)), Dressed("parcel", 4, 8, Plain("parcel", 19, 28, 0, 1.0f, 2.50f, 2.10f, 2100, .87f, 1.58f, .36f, .53f, .67f, .82f, .69f)),
        };
        static Ride Dressed(string id, float share, float town, Ride r) { r.id = id; r.model = -1; r.dressed = true; r.painted = false; r.coats = 4; r.share = share; r.town = town; return r; }   // coats: what its signs say, see World/TrafficView.cs
        static Ride Plain(string id, float slow, float fast, float share, float wide, float half, float high, float mass, float hubX, float hubZ, float radius, float lampX, float lampY, float tailX, float tailY, bool heavy = false) => new Ride { id = id, painted = true, coats = Paints.Length, wide = wide, half = half, high = high, mass = mass, slow = slow, fast = fast, share = share, heavy = heavy, frontX = hubX, frontZ = hubZ, rearX = hubX, rearZ = -hubZ, radius = radius, lampX = lampX, lampY = lampY, tailX = tailX, tailY = tailY };
        static Ride Car(int model, float slow, float fast, float share) { var c = Cars.All[model]; return new Ride { id = c.id, model = model, coats = Paints.Length, wide = c.wide - .04f, half = c.half, high = c.high, mass = 1250, slow = slow, fast = fast, share = share, frontX = c.frontX, frontZ = c.frontZ, rearX = c.rearX, rearZ = c.rearZ, radius = c.radiusFront, lampX = c.wide - .28f, lampY = .66f, tailX = c.wide - .32f, tailY = .78f }; }
    }

    /// <summary>One vehicle of the traffic. at: metres along the whole endless road, x: metres right of its middle.</summary>
    public sealed class Mover
    {
        public Ride ride; public int number, coat; public double at; public float x, speed, want, laneX; public int way = 1; public bool on;
        /// <summary>Turned from the way that it should look, + to the right; sideways: metres each second to the right.</summary>
        public float yaw, sideways, spin; public bool loose; public float looseFor, still, even; public float brake, seen; public bool passed, warned; public float wait, asked, give; public int born;                      // born: another number for each new vehicle in this place
        /// <summary>Its place in the world, for the picture and for knocks.</summary>
        public Vector3 place, ahead;
        public float roll;                                                          // how far its wheels have turned, radians
    }

    /// <summary>The player's car as the traffic sees it.</summary>
    public struct Bumper { public Vector3 place, speed; public Vector3 ahead; public float spin, mass, inertia, wide, half; }

    public enum Feat { Overtake, Near, Knock, Crash }
    /// <summary>Something that happened with the traffic. gap: metres between both, power: how much speed the player lost at once, m/s.</summary>
    public struct Happened { public Feat what; public Mover who; public float gap, power; public bool oncoming; public Vector3 at; public int side; }

    /// <summary>
    /// The other vehicles on the endless road. They keep to their lanes (right-hand traffic: the own way on the right half, those who come towards you on the left), follow the one before them, change
    /// the lane when it is free, and are pushed aside when somebody hits them. Plain C#, so the tests can drive through it without Unity.
    /// </summary>
    public sealed class Traffic
    {
        /// <summary>Metres between both cars that count as a close pass.</summary>
        public const float Close = 1.2f;
        // Each half of the road has two lanes, and one of them is always open: two in the same half never drive side by side where the player comes to them, but one behind the other in turns, with so many metres between them. So there is always a way through.
        const float ApartFirst = 36, ApartFull = 23, Open = 340, Even = 9, Far = 440; float Apart => Mix(ApartFirst, ApartFull, much);
        public const float Lane = 3.55f; const int Most = 60; const float Sight = 820, Behind = 130;
        public readonly Mover[] all = new Mover[Most]; public readonly List<Happened> news = new List<Happened>(); public readonly bool oneWay; readonly EndlessRoad road; EndlessRoad.Dice dice; readonly float[] next = new float[2], rear = new float[2]; readonly int[] latest = { -1, -1 }; float shares, shut, much, pace, look; double from; int count;
        /// <summary>How dense it is, 0 to 2. It gets fuller by itself with the metres of the ride.</summary>
        public int dense = 1; public bool ghost;                                                         // ghost: nobody touches the player just now
        /// <summary>Metres that the player's car has gone along the whole road.</summary>
        public double here; public float hereX;

        public Traffic(EndlessRoad road, int seed, bool oneWay, int dense) { this.road = road; this.oneWay = oneWay; this.dense = dense; dice = new EndlessRoad.Dice(seed * 7 + 3); for (int i = 0; i < Most; i++) all[i] = new Mover { number = i }; foreach (var r in Rides.All) shares += r.share; }

        // Lanes from left to right, 0 to 3. Which way do they go?
        int WayOf(int lane) => oneWay || lane > 1 ? 1 : -1;
        static float XOf(int lane) => (lane - 1.5f) * Lane;
        static int LaneOf(float x) => Math.Clamp((int)MathF.Floor(x / Lane + 2), 0, 3);
        /// <summary>Is this lane one for slow ones: the outer one on each side.</summary>
        bool Outer(int lane) => lane == 3 || !oneWay && lane == 0;

        // They come one after the other over all lanes of a side, not lane by lane: so there are neither heaps nor long empty stretches. side: 0 the own way, 1 towards the player.
        int Lanes(int side) => side > 0 ? oneWay ? 0 : 2 : oneWay ? 4 : 2;
        float Gap(int side)
        {
            float mean = dense == 0 ? Mix(320, 175, much) : dense == 1 ? Mix(245, 108, much) : Mix(175, 78, much); if (oneWay || side > 0) mean *= 1.3f;
            return mean / Math.Max(1, Lanes(side)) * (.7f + .6f * dice.Next());
        }
        // The next one takes another lane than the last, and with four lanes rather one in the other half of the road.
        bool Spawn(int side, float ahead, bool any)
        {
            int n = Lanes(side), first = oneWay || side > 0 ? 0 : 2; if (n == 0) return false; int lane; do lane = first + Math.Min(n - 1, (int)(dice.Next() * n)); while (lane == latest[side] || n > 2 && latest[side] >= 0 && lane / 2 == latest[side] / 2 && dice.Next() < .65f);
            for (int i = 0; i < n; i++) { int l = first + (lane - first + i) % n; if (Spawn(l, ahead)) { latest[side] = l; return true; } if (!any) return false; } return false;
        }
        static float Mix(float a, float b, float t) => a + (b - a) * t;

        /// <summary>The first vehicles, so that the road is not empty at the start.</summary>
        public void Begin(double at) { here = from = at; much = pace = 0; foreach (var m in all) m.on = false; latest[0] = latest[1] = -1; for (int l = 0; l < 2; l++) { float d = l == 0 ? 170 + dice.In(0, 90) : 300 + dice.In(0, 110); while (d < Sight && Lanes(l) > 0) { Spawn(l, d, true); d += Gap(l); } next[l] = d - Sight; rear[l] = 60; } }

        bool Spawn(int lane, float ahead)
        {
            Mover m = null; foreach (var o in all) if (!o.on) { m = o; break; } if (m == null) return false; int way = WayOf(lane); double at = here + ahead;
            // Somebody next to this place? Then the row would be closed: a little gap has to stay.
            int beside = 0; foreach (var o in all) { if (!o.on || o.way != way) continue; double d = Math.Abs(o.at - at); if (LaneOf(o.laneX) == lane) { if (d < 30 + o.ride.half) return false; } else if (Half(o.laneX) == Half(XOf(lane))) { if (d < Apart + o.ride.half + 6) return false; } else if (d < 14 + o.ride.half) beside++; } if (beside > 1) return false;
            Ride r; do { float k = dice.Next() * shares; int i = 0; while (i < Rides.All.Length - 1 && k > Rides.All[i].share) k -= Rides.All[i++].share; r = Rides.All[i]; } while (r.heavy && !Outer(lane) && dice.Next() < .7f || r.id == "auto" && !Outer(lane));
            m.on = true; m.ride = r; m.coat = dice.Of(r.coats); m.way = way; m.at = at; m.laneX = m.x = XOf(lane) + dice.In(-.18f, .18f); m.want = Mix(dice.In(r.slow, r.fast), Outer(lane) ? 20 : 27, .55f) * (1 + .12f * (1 - MathF.Exp(-(float)here / 15000))); m.speed = m.want; m.yaw = m.sideways = m.spin = m.looseFor = m.still = m.brake = m.seen = m.even = 0; m.loose = m.passed = m.warned = false; m.asked = m.give = 0; m.wait = dice.In(2, 12); m.roll = dice.In(0, 6); Stand(m); m.born = ++count; return true;
        }

        // A long empty stretch, still too far away for the eye: somebody drives there too.
        void Fill(int side)
        {
            float most = Gap(side) * 1.9f + 25, from = Far, hole = 0, where = 0; while (from < Sight) { float to = Sight; foreach (var o in all) if (o.on && (o.way > 0) == (side == 0)) { float d = (float)(o.at - here); if (d >= from && d < to) to = d; } if (to - from > hole) { hole = to - from; where = (from + to) * .5f; } from = to + .1f; }
            if (hole > most) Spawn(side, where, true);
        }

        static int Half(float x) => x < 0 ? 0 : 1;

        void Stand(Mover m)
        {
            float s = road.ring.Wrap((float)(m.at % EndlessRoad.Lap)); m.place = road.ring.Point(s, m.x); var h = road.ring.Heading(s) * m.way; float c = MathF.Cos(m.yaw), n = MathF.Sin(m.yaw); m.ahead = new Vector3(h.X * c + h.Z * n, 0, h.Z * c - h.X * n);
        }

        /// <summary>The player begins again after a crash, while the picture is dark: the wrecks are towed away, and nobody stands right before or beside the car.</summary>
        public void Clear()
        {
            foreach (var m in all) { if (!m.on) continue; float d = (float)(m.at - here); if (m.loose || d > -30 && d < (m.way > 0 ? 75 : 130)) m.on = false; }
            // What had piled up behind the wreck is not there any more either.
            foreach (var m in all) { if (!m.on || m.way < 0 || m.at < here || m.at > here + 320) continue; foreach (var o in all) if (o != m && o.on && o.way > 0 && o.at >= m.at && o.at - m.at < Apart + 14 && Half(o.x) == Half(m.x)) { m.on = false; break; } }
        }

        /// <summary>One step. The player's car is hit where it touches somebody: its speed and turn are changed in it.</summary>
        public void Step(ref Bumper me, double at, float x, float speed, float dt)
        {
            news.Clear(); here = at; hereX = x; shut = 0; pace += (Math.Clamp((speed - 24) / 36, 0, 1) - pace) * Math.Min(1, dt * .12f); { float far = Math.Max(0, (float)(at - from)); much = Math.Clamp((1 - MathF.Exp(-far / 6500)) * (.72f + .28f * pace), 0, 1); } foreach (var o in all) { if (!o.on || o.way < 0 || Math.Abs(o.x - x) > o.ride.wide + 1.15f) continue; float d = (float)(o.at - at); if (d > 0 && d < 46 && (shut == 0 || d < shut)) shut = d; }
            for (int l = 0; l < 2; l++)
            {
                float mean = l == 0 ? 23 : -25; next[l] -= (speed - mean) * dt; // Whoever drives slower than the others is overtaken: they come from behind, out of the picture.
                if (l == 0 && speed < mean - 1) { rear[l] -= (mean + 3 - speed) * dt; if (rear[l] < 0) rear[l] = Spawn(l, 25 - Behind, true) ? Gap(l) * 1.2f : 15; next[l] = Math.Max(next[l], 20); }
                if (next[l] > 0) continue; if (Spawn(l, Sight, true)) next[l] = Gap(l); else next[l] = 12;
            }
            if ((look -= dt) < 0) { look = .4f; Fill(0); if (!oneWay) Fill(1); }
            foreach (var m in all)
            {
                if (!m.on) continue; double was = m.at - at; if (was < -Behind || was > Sight + 260) { m.on = false; continue; }
                if (m.loose) Slide(m, dt); else Drive(m, x, speed, dt); Stand(m); m.roll += m.speed / m.ride.radius * dt; m.brake = Math.Max(0, m.brake - dt * 3); double now = m.at - at;
                if (!m.passed && now <= 0 && was > -40) { m.passed = true; Passed(m, me, speed); }
                if (Math.Abs(now) < me.half + m.ride.half + 3 && !ghost) Touch(m, ref me, dt);
            }
        }

        void Passed(Mover m, in Bumper me, float speed)
        {
            float gap = Math.Abs(m.x - hereX) - m.ride.wide - me.wide, meet = speed - m.speed * m.way; if (meet < 5 || speed < 12 || m.loose || ghost) return; bool near = gap < Close && meet > 11; news.Add(new Happened { what = near ? Feat.Near : Feat.Overtake, who = m, gap = Math.Max(0, gap), oncoming = m.way < 0, at = m.place, side = Math.Sign(m.x - hereX) });
        }

        void Drive(Mover m, float px, float pv, float dt)
        {
            // The one before it, or the player who crept in there.
            float room = 400, lead = m.want, more = 0, most = 99, first = 220, last = 220; int lane = LaneOf(m.x); double before = m.at - here; bool opens = m.way > 0 ? before > -20 && before < Open : before > -10 && before < Open * 1.6f; foreach (var o in all)
            {
                if (!o.on || o == m) continue; float d = (float)(o.at - m.at) * m.way; if (o.way == m.way && !o.loose) { if (d > 0) first = Math.Min(first, d); else last = Math.Min(last, -d); }
                // Two side by side before the player would be a wall: the one a little behind waits until there is room between them, the one before goes on faster.
                if (opens && o.way == m.way && !o.loose && Half(o.x) == Half(m.x) && Math.Abs(o.x - m.x) > 1.6f) { float clear = Math.Abs(d) - o.ride.half - m.ride.half; if (clear < Apart + 25) { if (d > 0 || d == 0 && m.number < o.number) most = Math.Min(most, o.speed + (clear - Apart) * .3f); else if (clear < Apart) more = 1; } }
                if (d <= 0 || d > 160 || Math.Abs(o.x - m.x) > o.ride.wide + m.ride.wide + .35f) continue; d -= o.ride.half + m.ride.half; if (d < room) { room = d; lead = o.loose ? 0 : o.way == m.way ? o.speed : -o.speed; }
            }
            { float d = (float)(here - m.at) * m.way; if (d > 0 && d < 120 && Math.Abs(px - m.x) < m.ride.wide + 1.15f) { d -= m.ride.half + 2.4f; if (d < room) { room = d; lead = pv * m.way; } } }
            // Whoever has much room before him and little behind him goes on a little faster, the other way round a little slower: heaps come apart by themselves.
            m.even += ((first - last) / (first + last) * Even - m.even) * Math.Min(1, dt); float keep = 4 + m.speed * 1.1f, wish = Math.Min(m.want + m.even, m.ride.fast * 1.2f) + more * 3;
            // The player hangs behind somebody and this one drives beside him: it falls back and lets him out.
            if (shut > 0 && m.way > 0 && before > -18 && before < shut + 4 && Math.Abs(m.x - px) > 2 && Math.Abs(m.x - px) < 4.8f) most = Math.Min(most, pv - 4);
            wish = Math.Min(wish, Math.Max(most, m.want * .45f));
            if (room < 160) { float slow = MathF.Sqrt(Math.Max(0, lead * Math.Abs(lead) + 2 * 3.2f * (room - keep))); if (room < keep) slow = Math.Max(0, lead - (keep - room) * .5f); wish = Math.Min(wish, slow); }
            float a = Math.Clamp((wish - m.speed) * 1.2f, -7.5f, m.ride.heavy ? .8f : 1.8f); if (a < -1.2f) m.brake = Math.Min(1, m.brake + dt * 9); m.speed = Math.Max(0, m.speed + a * dt); m.at += m.speed * m.way * dt;
            // Somebody comes towards it in its own lane: it keeps to the edge.
            float aside = 0; if (m.way < 0) { float d = (float)(m.at - here); if (d > 0 && d < 150 && Math.Abs(px - m.x) < m.ride.wide + 1.4f) { aside = LaneOf(m.laneX) == 0 ? -.75f : -.45f; m.brake = 1; m.speed = Math.Max(Math.Min(m.speed, m.want * .72f), m.speed - 4 * dt); m.warned = true; } }
            m.wait -= dt; m.asked = Math.Max(0, m.asked - dt); if (m.wait < 0) { m.wait = dice.In(3, 11); Change(m, room, px, pv); } if (m.give > 0 && (m.give -= dt) <= 0) Give(m, px, pv);
            float goal = m.laneX + aside, off = goal - m.x, side = Math.Clamp(off * 1.1f, -1.5f, 1.5f); side *= Math.Clamp(m.speed / 10, 0, 1); m.sideways += (side - m.sideways) * Math.Min(1, dt * 3); m.x += m.sideways * dt; m.yaw += Math.Clamp(m.sideways * m.way / Math.Max(m.speed, 8) - m.yaw, -1.4f * dt, 1.4f * dt);
        }

        /// <summary>The player sounds the horn. The one right before him makes room a moment later: into the next lane if it is free, otherwise it drives a little faster. Returns who heard it.</summary>
        public Mover Honk()
        {
            Mover m = null; float near = 80; foreach (var o in all) { if (!o.on || o.loose || o.way < 0) continue; float d = (float)(o.at - here) - o.ride.half; if (d > 0 && d < near && Math.Abs(o.x - hereX) < o.ride.wide + 1.3f) { near = d; m = o; } }
            if (m == null || m.asked > 0) return null; m.asked = 5; m.give = dice.In(.25f, .7f); return m;
        }
        void Give(Mover m, float px, float pv)
        {
            int lane = LaneOf(m.laneX); for (int i = 0; i < 2; i++) { int to = lane + (i == 0 ? 1 : -1); if (to < 0 || to > 3 || WayOf(to) != m.way) continue; float x = XOf(to); if (!Free(m, x, px, pv)) continue; m.laneX = x + dice.In(-.18f, .18f); m.wait = dice.In(6, 12); return; }
            m.want = Math.Min(m.want + 3.5f, m.ride.fast * 1.25f);
        }

        void Change(Mover m, float room, float px, float pv)
        {
            int lane = LaneOf(m.laneX); bool blocked = room < 45 && m.speed < m.want - 1.5f; if (!blocked && dice.Next() < (oneWay ? .72f : .82f)) return; if (m.ride.id == "auto") return;
            int to = lane + (dice.Next() < .5f ? -1 : 1); if (to < 0 || to > 3 || WayOf(to) != m.way) to = 2 * lane - to; if (to < 0 || to > 3 || WayOf(to) != m.way || m.ride.heavy && !Outer(to) && dice.Next() < .7f) return; float x = XOf(to); if (Free(m, x, px, pv)) m.laneX = x + dice.In(-.18f, .18f);
        }
        bool Free(Mover m, float x, float px, float pv)
        {
            // Never right in front of the player's nose: he has to see it come.
            { float d = (float)(m.at - here); float close = Math.Max(0, pv - m.speed * m.way); if (Math.Abs(px - x) < 2.6f && d > -14 - Math.Max(0, m.speed * m.way - pv) * 2.4f && d < 26 + close * 2.6f) return false; }
            foreach (var o in all)
            {
                if (!o.on || o == m) continue; float d = (float)(o.at - m.at) * m.way, off = Math.Abs(o.x - x); if (off < 2.4f) { if (d > -22 - o.ride.half - (o.speed - m.speed) * 2 && d < 20 + o.ride.half) return false; }
                else if (!o.loose && o.way == m.way && off < 4.8f && Half(o.x) == Half(x) && Math.Abs(d) < Apart * .8f + o.ride.half + m.ride.half) return false;
            }
            return true;
        }

        // Hit hard: it slides and turns until it stands.
        void Slide(Mover m, float dt)
        {
            m.looseFor += dt; float hold = (m.ride.heavy ? 5.5f : 6.5f) * dt, v = MathF.Sqrt(m.speed * m.speed + m.sideways * m.sideways); if (v > 1e-3f) { float k = Math.Max(0, v - hold) / v; m.speed *= k; m.sideways *= k; } m.spin *= MathF.Exp(-dt * (1.1f + 3 * MathF.Exp(-v * .3f))); m.yaw += m.spin * dt; m.at += m.speed * m.way * dt; m.x += m.sideways * dt; m.brake = 1;
            // Who stands and still points along the road takes a breath and drives on. Whoever lies across it is gone as soon as nobody looks.
            m.still = v < .4f ? m.still + dt : 0; if (m.still > 1.3f && Math.Abs(m.yaw) < 1.1f) { m.loose = false; m.spin = m.sideways = 0; m.laneX = XOf(LaneOf(m.x)); if (WayOf(LaneOf(m.x)) != m.way) m.laneX = XOf(m.way > 0 ? 2 : 1); m.wait = 6; return; } if (m.still > 1.5f && (m.at < here - 25 || m.at > here + 160)) { m.on = false; return; }
            float s = road.ring.Wrap((float)(m.at % EndlessRoad.Lap)), edge = m.ride.wide + (m.ride.half - m.ride.wide) * Math.Abs(MathF.Sin(m.yaw)), left = -road.ring.WallLeft(s) + edge, right = road.ring.WallRight(s) - edge; if (m.x < left) { m.x = left; m.sideways = Math.Abs(m.sideways) * .3f; m.speed *= .9f; m.spin *= -.4f; } else if (m.x > right) { m.x = right; m.sideways = -Math.Abs(m.sideways) * .3f; m.speed *= .9f; m.spin *= -.4f; }
        }

        // --- Knocks: two boxes seen from above ---------------------------------------------------------------
        void Touch(Mover m, ref Bumper me, float dt)
        {
            if (Math.Abs(me.place.Y - m.place.Y) > m.ride.high) return; Vector2 a = new Vector2(me.place.X, me.place.Z), b = new Vector2(m.place.X, m.place.Z), fa = Vector2.Normalize(new Vector2(me.ahead.X, me.ahead.Z)), fb = new Vector2(m.ahead.X, m.ahead.Z), ra = new Vector2(fa.Y, -fa.X), rb = new Vector2(fb.Y, -fb.X), d = b - a; float deep = 1e9f; Vector2 n = default;
            // Along which of the four ways do they overlap least?
            for (int k = 0; k < 4; k++)
            {
                var w = k == 0 ? fa : k == 1 ? ra : k == 2 ? fb : rb; float away = Vector2.Dot(d, w), reach = Math.Abs(Vector2.Dot(fa, w)) * me.half + Math.Abs(Vector2.Dot(ra, w)) * me.wide + Math.Abs(Vector2.Dot(fb, w)) * m.ride.half + Math.Abs(Vector2.Dot(rb, w)) * m.ride.wide, over = reach - Math.Abs(away); if (over <= 0) return; if (over < deep) { deep = over; n = away < 0 ? -w : w; }
            }
            // Where: the mean of the corners of each that lie inside the other.
            Vector2 at = default; int many = 0; for (int e = 0; e < 4; e++) { float sx = (e & 1) * 2 - 1, sy = (e >> 1) * 2 - 1; var p = a + ra * (sx * me.wide) + fa * (sy * me.half); if (Math.Abs(Vector2.Dot(p - b, rb)) < m.ride.wide + .02f && Math.Abs(Vector2.Dot(p - b, fb)) < m.ride.half + .02f) { at += p; many++; } p = b + rb * (sx * m.ride.wide) + fb * (sy * m.ride.half); if (Math.Abs(Vector2.Dot(p - a, ra)) < me.wide + .02f && Math.Abs(Vector2.Dot(p - a, fa)) < me.half + .02f) { at += p; many++; } }
            at = many > 0 ? at / many : (a + b) / 2; Vector2 la = at - a, lb = at - b; var road_ = fb * m.way; { float c = MathF.Cos(-m.yaw), s = MathF.Sin(-m.yaw); var f = new Vector2(fb.X * c + fb.Y * s, fb.Y * c - fb.X * s); road_ = f * m.way; } var beside = new Vector2(road_.Y, -road_.X); Vector2 va = new Vector2(me.speed.X, me.speed.Z), vb = road_ * (m.speed * m.way) + beside * m.sideways;
            // Turning to the right (from ahead to the right) moves a point at l by spin * (l.Y, -l.X).
            Vector2 Turn(Vector2 l) => new Vector2(l.Y, -l.X); float im = 1 / me.mass, ij = 1 / me.inertia, om = 1 / m.ride.mass, oj = 3 / (m.ride.mass * (m.ride.half * m.ride.half + m.ride.wide * m.ride.wide)); Vector2 rel = vb + Turn(lb) * m.spin - va - Turn(la) * me.spin; float into = -Vector2.Dot(rel, n), ta = Vector2.Dot(Turn(la), n), tb = Vector2.Dot(Turn(lb), n), press = 0;
            if (into > 0)
            {
                press = into * 1.12f / (im + om + ta * ta * ij + tb * tb * oj); var t = rel + n * into; float slip = t.Length(); Vector2 j = -n * press; if (slip > .1f) { t /= slip; float ga = Vector2.Dot(Turn(la), t), gb = Vector2.Dot(Turn(lb), t); j += t * Math.Min(slip / (im + om + ga * ga * ij + gb * gb * oj), press * .28f); }
                va += j * im; me.spin = Math.Clamp(me.spin + Vector2.Dot(Turn(la), j) * ij * .6f, -2.6f, 2.6f); vb -= j * om; float spun = -Vector2.Dot(Turn(lb), j) * oj; m.speed = Vector2.Dot(vb, road_) * m.way; m.sideways = Vector2.Dot(vb, beside);
                float felt = press * om; if (felt > 2.2f || m.loose) { m.loose = true; m.spin = Math.Clamp(m.spin + spun, -5, 5); } else m.speed = Math.Max(0, m.speed);
            }
            // Out of each other: the lighter one gives way more.
            float share = om / (im + om); var out_ = n * Math.Min(deep, .5f); me.place -= new Vector3(out_.X, 0, out_.Y) * (1 - share); va -= n * (deep * 2 * (1 - share)); m.x += Vector2.Dot(out_, beside) * share; m.at += Vector2.Dot(out_, road_) * share; me.speed = new Vector3(va.X, me.speed.Y, va.Y);
            // Between it and a wall there is no room left to give way: then the other one has to.
            float side_ = 0, over_ = 0, s0 = road.ring.Wrap((float)(here % EndlessRoad.Lap)), sw = s0; for (int e = 0; e < 4; e++) { var p = ra * (((e & 1) * 2 - 1) * me.wide) + fa * ((e >> 1) * 2 - 1) * me.half; float s = s0; road.ring.Locate(me.place + new Vector3(p.X, 0, p.Y), ref s, out float x); float o = Math.Abs(x) - (x > 0 ? road.ring.WallRight(s) : road.ring.WallLeft(s)); if (o > over_) { over_ = o; side_ = Math.Sign(x); sw = s; } }
            if (over_ > 0) { var h = road.ring.Heading(sw); over_ = Math.Min(over_, .5f); me.place -= new Vector3(h.Z, 0, -h.X) * (side_ * over_); m.x -= side_ * over_; }
            float lost = press * im; if (lost > .6f) news.Add(new Happened { what = lost > 6.5f ? Feat.Crash : Feat.Knock, who = m, power = lost, oncoming = m.way < 0, at = new Vector3(at.X, me.place.Y + .5f, at.Y), side = Math.Sign(Vector2.Dot(la, ra)) }); m.passed = true;
        }
    }
}
