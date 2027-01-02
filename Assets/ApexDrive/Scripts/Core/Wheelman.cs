using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Everybody who is on the road near somebody, filled once for each step: cars of the town, the car of the person, the police. Whoever drives looks here for what is in his way.</summary>
    public sealed class Crowd
    {
        public struct One { public float x, y, z, vx, vz, half, wide; public int id; }
        public readonly One[] all = new One[64];
        public int n;
        public void Clear() => n = 0;
        public void Add(Vector3 at, float vx, float vz, float half, float wide, int id = 0)
        {
            if (n < all.Length) all[n++] = new One { x = at.X, y = at.Y, z = at.Z, vx = vx, vz = vz, half = half, wide = wide, id = id };
        }

        public void Add(Mover m) { if (m.on && m.ride != null) Add(m.place, m.ahead.X * m.speed, m.ahead.Z * m.speed, m.ride.half, m.ride.wide); }
        public void Add(Wheelman w) { if (w.on) Add(w.place, w.vx, w.vz, w.car.half, w.car.wide, w.id); }
    }

    /// <summary>Somebody who is hunted or followed: where he is, how he moves, how large his car is. id: his number in the Crowd.</summary>
    public struct Prey
    {
        public Vector3 place;
        public float vx, vz, way, half, wide;
        public int id;
        public float Speed => MathF.Sqrt(vx * vx + vz * vz);
    }

    /// <summary>Where somebody has driven, a point every five metres: whoever hunts him can go the same way, also where there is no road.</summary>
    public sealed class Trail
    {
        public const int Most = 180;
        public const float Gap = 5;
        public readonly Vector3[] at = new Vector3[Most];
        /// <summary>How many points there have ever been; the last Most of them are kept.</summary>
        public int count;
        public int First => Math.Max(0, count - Most + 1);
        public Vector3 this[int i] => at[i % Most];
        public void Clear() => count = 0;
        /// <summary>Notes the next point when he has gone far enough. Who is suddenly somewhere else begins a new trail.</summary>
        public void Note(Vector3 p)
        {
            if (count > 0) { float d = (p - this[count - 1]).LengthSquared(); if (d < Gap * Gap) return; if (d > 900) count = 0; }
            at[count % Most] = p;
            count++;
        }

        /// <summary>The point nearest to a place, the newest of those that are about as near. -1: none within that many metres.</summary>
        public int Nearest(Vector3 p, float within)
        {
            int best = -1;
            float least = within * within;
            for (int i = First; i < count; i++)
            {
                var q = this[i];
                float d = (q - p).LengthSquared();
                if (d <= least + 4) { least = Math.Min(least, d); best = i; }
            }
            return best;
        }
    }

    /// <summary>
    /// Somebody who drives a car in the open world: police, somebody who runs away from it, later rivals in the streets or a car that one follows in a story.
    /// He has a light car model of his own: speed and direction with the limits of engine, brakes and tyres, hills, soft ground, walls that he slides along, blows that throw him out of his line.
    /// He drives along roads to a place, follows a trail or a path, hunts somebody or runs away, brakes for bends, goes round others, and gets himself free when he is stuck.
    /// A rigid body of the game may have the car in between (<see cref="Take"/>): then only what he wants counts, and where that ends up is up to the body.
    /// Plain C#, no memory in a step, nothing static: many of them can drive on a server too.
    /// </summary>
    public sealed class Wheelman
    {
        /// <summary>What his car can do: top speed, push of the engine, brakes and grip to the side in m/s²; half sizes, kilograms.</summary>
        public struct Nature
        {
            public float top, pull, stop, hold, half, wide, high, mass;
            public static Nature Of(Ride r, float top, float pull, float stop, float hold) => new Nature { top = top, pull = pull, stop = stop, hold = hold, half = r.half,
                wide = r.wide, high = r.high, mass = r.mass };
        }

        /// <summary>All that somebody else has to know to show him, or to go on with him on another machine.</summary>
        public struct Pose { public float x, y, z, way, vx, vz, spin; public byte flags; }
        public enum Order : byte { Park, Way, Roam, Path, Flee, Chase }

        public const float Round = 5.4f;   // the smallest circle that the car turns, metres
        public readonly Ways ways;
        public readonly OpenMap map;
        public readonly int id;
        public Ride ride;
        public int coat, born;
        public bool on;
        public Nature car;
        public EndlessRoad.Dice dice;

        // Where it is and how it moves. vx, vz: over the ground; spin: how fast it turns; rolled: radians of its wheels; slide: metres each second to the right that its tyres do not hold.
        public Vector3 place;
        public float way, vx, vz, vy, spin, rolled, slide, lean, brake;
        public bool air, back, siren, lights, wet;
        /// <summary>How hard it has run into a wall or has been hit since somebody asked, m/s. Whoever has shown or heard it sets it back.</summary>
        public float bump;
        public Surface ground = Surface.Road;
        public Vector3 Ahead => new Vector3(MathF.Sin(way), 0, MathF.Cos(way));
        public Vector3 Right => new Vector3(MathF.Cos(way), 0, -MathF.Sin(way));
        public float Forward => vx * MathF.Sin(way) + vz * MathF.Cos(way);
        public float Speed => MathF.Sqrt(vx * vx + vz * vz);

        // What he has been told to do.
        public Order order { get; private set; }
        public float pace = 20;
        /// <summary>Keeps to his lane and behind others like everybody, or drives as if the road was his.</summary>
        public bool polite;
        /// <summary>May he touch the one whom he hunts?</summary>
        public bool ram;
        public float slotX, slotZ = -8;
        public Prey prey;
        public Trail trail;
        public Crowd crowd;
        /// <summary>Those from whom he runs away.</summary>
        public readonly List<Wheelman> hunters = new List<Wheelman>();
        public Prey hunter;
        public bool hasHunter;
        /// <summary>He has reached the place where he was sent to and stands there.</summary>
        public bool arrived { get; private set; }
        /// <summary>Seconds that he has not got anywhere although he wanted to, and whether he does not get out by himself any more. seen: somebody looks at him, so he may not be lifted back to the road.</summary>
        public float still { get; private set; }
        public bool lost { get; private set; }
        public bool seen = true;
        public int rescued;
        /// <summary>A rigid body of the game has the car just now.</summary>
        public bool held;
        /// <summary>Goes straight for his prey, with nothing between them.</summary>
        public bool close { get; private set; }

        public Wheelman(Ways ways, int id, int seed = 1)
        {
            this.ways = ways;
            map = ways.map;
            this.id = id;
            dice = new EndlessRoad.Dice(seed * 733 + id * 91 + 7);
            beat = id * 3;
        }

        // --- What he is told ------------------------------------------------------------------------------------
        public void Put(Vector3 at, float way, float speed = 0)
        {
            place = at;
            place.Y = map.Height(at.X, at.Z, at.Y + 1);
            this.way = way;
            vx = MathF.Sin(way) * speed;
            vz = MathF.Cos(way) * speed;
            vy = spin = slide = lean = brake = bump = still = 0;
            air = back = lost = wet = false;
            asked = new Vector3(1e9f);
            tries = 0;
            reverse = 0;
            n = at_ = 0;
            shift = 0;
            close = false;
            freeAt = place;
            free = 0;
            arrived = false;
            relay = 0;
        }

        public void Park() { order = Order.Park; n = at_ = 0; arrived = true; }
        /// <summary>To a place along the roads, and the last piece straight to it. Does not stop there when through is set.</summary>
        public void Drive(Vector3 to, float pace, bool through = false)
        {
            this.pace = pace;
            this.through = through;
            if (order == Order.Way && (to - goal).LengthSquared() < 9) return;
            if (order != Order.Way || (to - goal).LengthSquared() > 400) arrived = false;
            order = Order.Way;
            goal = to;
            goalAim = ways.Target(to);
            relay = 0;
        }

        /// <summary>Wherever the road leads, as everybody does.</summary>
        public void Roam(float pace)
        {
            this.pace = pace;
            if (order == Order.Roam) return;
            order = Order.Roam;
            relay = 0;
            arrived = false;
        }

        /// <summary>Along these points, one after the other.</summary>
        public void Follow(IReadOnlyList<Vector3> path, float pace)
        {
            this.pace = pace;
            if (order == Order.Path && path == this.path) return;
            order = Order.Path;
            this.path = path;
            pathAt = 0;
            relay = 0;
            arrived = false;
        }

        public void Flee(float pace)
        {
            this.pace = pace;
            if (order == Order.Flee) return;
            order = Order.Flee;
            relay = 0;
            arrived = false;
        }

        /// <summary>After somebody: his place has to be told anew in each step. slotX, slotZ: where beside him, as seen from him, this one wants to be.</summary>
        public void Chase(in Prey q, float pace, float slotX, float slotZ, bool ram)
        {
            prey = q;
            this.pace = pace;
            this.slotX = slotX;
            this.slotZ = slotZ;
            this.ram = ram;
            if (order == Order.Chase) return;
            order = Order.Chase;
            relay = look = 0;
            close = arrived = false;
        }

        /// <summary>A blow: how much speed it gives the car, and how it turns it, radians a second.</summary>
        public void Hit(float dvx, float dvz, float turn)
        {
            vx += dvx;
            vz += dvz;
            spin = Math.Clamp(spin + turn, -5, 5);
            bump = Math.Max(bump, MathF.Sqrt(dvx * dvx + dvz * dvz));
        }

        /// <summary>A rigid body has the car: this is where it is now and how it moves. The next step goes on from there.</summary>
        public void Take(Vector3 at, float way, float vx, float vz, float spin)
        {
            place.X = at.X;
            place.Z = at.Z;
            this.way = way;
            this.vx = vx;
            this.vz = vz;
            this.spin = spin;
        }

        public Pose State
        {
            get => new Pose { x = place.X, y = place.Y, z = place.Z, way = way, vx = vx, vz = vz, spin = spin,
                flags = (byte)((on ? 1 : 0) | (siren ? 2 : 0) | (lights ? 4 : 0) | (back ? 8 : 0) | (air ? 16 : 0) | (brake > .2f ? 32 : 0)) };
            set
            {
                place = new Vector3(value.x, value.y, value.z);
                way = value.way;
                vx = value.vx;
                vz = value.vz;
                spin = value.spin;
                on = (value.flags & 1) != 0;
                siren = (value.flags & 2) != 0;
                lights = (value.flags & 4) != 0;
                back = (value.flags & 8) != 0;
                air = (value.flags & 16) != 0;
                brake = (value.flags & 32) != 0 ? 1 : 0;
            }
        }

        // --- One step --------------------------------------------------------------------------------------------
        int beat;
        float grip = 1, drag;
        const float Spare = .9f;   // Spare: he never asks for all that his tyres can hold
        public void Step(float dt)
        {
            if (!on) return;
            Plan(dt, out float bend, out float want);
            float v = Forward, gas;
            if (back) gas = Math.Clamp((want - v) * 2.5f, -5, car.stop);
            else gas = Math.Clamp((want - v) * (want < v ? 6 : 2.5f), -car.stop, car.pull);
            brake = !back && (gas < -1.5f || want < .3f && v < 1) ? 1 : 0;
            Move(bend, gas, want, dt);
            Stuck(want, dt);
        }

        /// <summary>
        /// Only what he wants to do in this moment: bend, the circle that he would like to drive (1 / metres, + to the right), and want, metres a second, below zero backwards.
        /// For a car that somebody else moves, see <see cref="Take"/> and <see cref="Hands"/>; such a car has to tell him in each step where it is.
        /// </summary>
        public void Plan(float dt, out float bend, out float want)
        {
            beat++;
            if ((beat & 7) == 0) Soil();
            bend = want = 0;
            back = false;
            if (order != Order.Park) Think(dt, Forward, out bend, out want);
            if (reverse <= 0) return;
            // Backwards out of a corner that he does not get round: the wheel is turned the other way.
            reverse -= dt;
            back = true;
            want = -4.5f;
            bend = reverseBend;
            if (reverse <= 0) relay = 0;
        }

        /// <summary>He sits in a real car of the game: what he does with wheel and pedals. The car is where the body of it is.</summary>
        public Controls Hands(CarSim sim, Vector3 at, Vector3 speed, float dt)
        {
            place = at;
            Take(at, sim.heading, speed.X, speed.Z, sim.yawRate);
            Plan(dt, out float bend, out float want);
            Stuck(want, dt);
            float v = Forward, steer = MathF.Atan(sim.spec.Wheelbase * bend) / Math.Max(.02f, sim.ArcadeLock(Math.Max(3, v)));
            var c = new Controls { steer = Math.Clamp(back ? -steer : steer, -1, 1) };
            if (back) { c.back = v < 1; c.brake = v > 1 ? 1 : 0; }
            else { c.throttle = Math.Clamp((want - v) * .5f, 0, 1); c.brake = want < .5f ? 1 : Math.Clamp((v - want - .5f) * .35f, 0, 1); }
            return c;
        }

        void Soil()
        {
            ground = map.On(place.X, place.Z, place.Y + .5f);
            CarSim.Kind(ground, out grip, out _, out drag, out float fast);
            drag += fast * Speed;
            grip = .35f + .65f * grip;
            float deep = map.Deep(place.X, place.Z, place.Y);
            wet = deep > .75f;
            if (deep > .15f) drag += deep * 9;
        }

        // The car: the body turns as fast as steering and tyres let it, the tyres pull the speed round after it, and what they do not hold slides.
        void Move(float bend, float gas, float want, float dt)
        {
            var was = place;
            float hold = (air ? .45f : 1) * car.hold * grip, f = Forward, k = Math.Clamp(bend, -1 / Round, 1 / Round),
                most = Math.Min(2.3f, hold / Math.Max(4, Math.Abs(f))), turn = Math.Clamp(k * f, -most, most);
            spin += Math.Clamp(turn - spin, -10 * dt, 10 * dt);
            way = Walker.Turn(way + spin * dt);
            float hx = MathF.Sin(way), hz = MathF.Cos(way), rx = hz, rz = -hx;
            f = vx * hx + vz * hz;
            float s = vx * rx + vz * rz, take = Math.Clamp(s, -hold * dt, hold * dt);
            s -= take;
            slide = s;
            float used = Math.Min(1, Math.Abs(take) / Math.Max(1e-4f, hold * dt)), rest = MathF.Sqrt(Math.Max(.12f, 1 - used * used)) * grip;
            if (Math.Abs(s) > 2) rest *= .5f;
            float push = car.pull * Math.Max(0, 1 - MathF.Pow(Math.Max(0, f) / car.top, 1.6f));
            float a = air ? 0 : gas > 0 ? Math.Min(gas, push * rest) : Math.Max(gas, -(f > 0 ? car.stop : car.pull) * rest);
            a -= hill * 7;
            if (!air && Math.Abs(f) > .05f) { float less = drag + .0004f * f * f; a -= Math.Sign(f) * Math.Min(less, Math.Abs(f) / dt); }
            if (Math.Abs(want) < .1f && Math.Abs(f) < .6f && !air) { a = -f / dt; }
            f += a * dt;
            if (wet) f *= 1 - dt * 1.2f;
            vx = hx * f + rx * s;
            vz = hz * f + rz * s;
            float across = take / Math.Max(dt, 1e-4f);
            lean += (across - lean) * Math.Min(1, 6 * dt);
            rolled += f * dt / (ride?.radius ?? .33f);
            place.X += vx * dt;
            place.Z += vz * dt;
            Walls(was, dt);
            High(was, f, dt);
        }

        // Hills, and the air behind a crest or a ramp. A step as high as a wall is one.
        float hill;
        void High(Vector3 was, float f, float dt)
        {
            float g = map.Height(place.X, place.Z, place.Y + 1), up = g - place.Y;
            if (!air && up > .55f && up > 1.1f * Speed * dt + .25f)
            {
                bump = Math.Max(bump, Speed * .5f);
                place = was;
                vx *= -.15f;
                vz *= -.15f;
                return;
            }
            // It falls no faster than things fall. A hand's breadth of air under the wheels is still the springs, more than that is a jump.
            float fall = vy - 17 * dt, y = place.Y + fall * dt;
            if (g < y - .02f)
            {
                vy = fall;
                place.Y = y;
                air = y - g > .4f;
                return;
            }
            if (air && vy < -3) bump = Math.Max(bump, -vy * .3f);
            air = false;
            float rise = up / dt;
            vy += (Math.Clamp(rise, -12, 12) - vy) * .4f;
            place.Y = g;
            float slope = Math.Abs(f) > 2 ? Math.Clamp(vy / f, -.5f, .5f) : 0;
            hill += (slope - hill) * .1f;
        }

        // Three circles along the car against all that stands there. He slides along it, loses what went into it, and the end that touched is turned away.
        readonly OpenMap.Solid[] near = new OpenMap.Solid[28];
        int solids;
        Vector3 asked = new Vector3(1e9f);
        void Walls(Vector3 was, float dt)
        {
            float v = Speed, reach = 6 + v * .06f;
            if ((place - asked).LengthSquared() > 9) { asked = place; solids = map.Around(place.X, place.Z, reach + 3, near); }
            if (solids == 0) return;
            float low = place.Y + .35f, top = place.Y + 1.1f, r = car.wide + .02f, arm = car.half - car.wide;
            float hx = MathF.Sin(way), hz = MathF.Cos(way);
            for (int k = 0; k < solids; k++)
            {
                ref var o = ref near[k];
                if (low > o.high || top < o.low) continue;
                for (int e = -1; e < 2; e++)
                {
                    float cx = place.X + hx * arm * e, cz = place.Z + hz * arm * e;
                    if (!o.Away(cx, cz, was.X, was.Z, out float d, out float nx, out float nz) || d >= r) continue;
                    if (e != 0 && d < -1) { if (!o.Away(place.X, place.Z, was.X, was.Z, out d, out nx, out nz) || d >= r) continue; }
                    float by = Math.Min(r - d, .9f);
                    place.X += nx * by;
                    place.Z += nz * by;
                    float into = vx * nx + vz * nz;
                    if (into >= 0) continue;
                    vx -= nx * into * 1.12f;
                    vz -= nz * into * 1.12f;
                    float rub = Math.Min(.5f, -into * .018f + .004f);
                    vx *= 1 - rub;
                    vz *= 1 - rub;
                    if (-into > 1.2f) bump = Math.Max(bump, -into);
                    float side = nx * hz - nz * hx;
                    spin = Math.Clamp(spin + e * side * Math.Min(1.6f, .25f - into * .12f), -2.6f, 2.6f);
                }
            }
        }

        // --- What he does ------------------------------------------------------------------------------------------
        Vector3 goal;
        Ways.Aim goalAim = Ways.Nowhere;
        bool through;
        IReadOnlyList<Vector3> path;
        int pathAt;
        float relay, look, shift;
        void Think(float dt, float v, out float bend, out float want)
        {
            relay -= dt;
            look -= dt;
            bool hunts = order == Order.Chase;
            if (hunts)
            {
                Hunt(v);
                if (close) { Straight(v, out bend, out want); return; }
            }
            if (relay <= 0 || n - at_ < 2 && !ended) Lay(v);
            On();
            int need = (int)Math.Clamp(9 + v * v / (1.15f * car.stop) / Gap, 10, 110);
            while (!ended && n - at_ < need) if (!Grow()) break;
            want = pace;
            if (n - at_ < 2)
            {
                bend = 0;
                want = 0;
                if (order != Order.Way) relay = Math.Min(relay, .3f);
                else Arrive(v);
                return;
            }
            // Bends ahead: how fast may he be now, so that the brakes still suffice?
            float a = car.hold * grip * Spare, stop = car.stop * .62f * grip, room = want * want;
            for (int i = at_ + 1; i < n; i++)
            {
                float d = Math.Max(0, (i - at_) * Gap - along - 1);
                if (bends[i] > .0015f) room = Math.Min(room, a / bends[i] + 2 * stop * d);
            }
            if (ended && !through && order != Order.Chase)
            {
                float d = Math.Max(0, (n - 1 - at_) * Gap - along);
                room = Math.Min(room, 2 * stop * .8f * Math.Max(0, d - 1.5f) + .2f);
                if (d < 3) Arrive(v);
            }
            else if (!ended) room = Math.Min(room, 2 * stop * ((n - 1 - at_) * Gap - along) + 400);
            want = MathF.Sqrt(room);
            Dodge(v, ref want, dt);
            float far = Math.Clamp(3.5f + v * (polite ? .5f : .42f), 5, 30);
            var to = Point(far);
            bend = Bend(to);
            if (Math.Abs(bend) > .004f) want = Math.Min(want, MathF.Sqrt(Math.Max(9, a / Math.Abs(bend)) + 2 * stop * 2));
            // The way goes back where he came from: first he brakes, then he turns.
            if (v > 9 && (to.X - place.X) * MathF.Sin(way) + (to.Z - place.Z) * MathF.Cos(way) < -2) { bend *= .15f; want = 5; }
            Feel(v, ref bend, ref want);
        }

        void Arrive(float v) { if (v < 1.5f || through) arrived = true; }

        // The wheel that brings him to a point: a circle through it.
        float Bend(Vector3 to)
        {
            float dx = to.X - place.X, dz = to.Z - place.Z, l2 = Math.Max(4, dx * dx + dz * dz), side = dx * MathF.Cos(way) - dz * MathF.Sin(way),
                front = dx * MathF.Sin(way) + dz * MathF.Cos(way);
            if (front < 0) return side < 0 ? -1 / Round : 1 / Round;
            return 2 * side / l2;
        }

        // A wall close before him, on the way that he is going: away from it, and slower when there is no room.
        void Feel(float v, ref float bend, ref float want)
        {
            if (solids == 0 || v < 2) return;
            float hx = MathF.Sin(way), hz = MathF.Cos(way), far = car.half + Math.Min(14, 1 + v * .32f), low = place.Y + .4f, top = place.Y + 1.1f;
            float least = 1e9f, nx = 0, nz = 0, at = 0;
            for (int q = 1; q < 3; q++)
            {
                float u = far * q / 2, curve = .5f * bend * u * u, x = place.X + hx * u + hz * curve, z = place.Z + hz * u - hx * curve;
                for (int k = 0; k < solids; k++)
                {
                    ref var o = ref near[k];
                    if (low > o.high || top < o.low || !o.Away(x, z, place.X, place.Z, out float d, out float ax, out float az) || d >= least) continue;
                    least = d;
                    nx = ax;
                    nz = az;
                    at = u;
                }
            }
            float room = car.wide + .35f;
            if (least > room) return;
            float side = nx * hz - nz * hx, much = Math.Min(1.6f, (room - least) / .8f);
            if (Math.Abs(side) > .25f) bend += Math.Sign(side) * much * 2 * .9f / Math.Max(9, at * at * .5f);
            else want = Math.Min(want, MathF.Sqrt(Math.Max(0, 2 * car.stop * .7f * (at - car.half - 1))) + 1.5f);
        }

        // --- He hunts somebody -----------------------------------------------------------------------------------------
        void Hunt(float v)
        {
            float dx = prey.place.X - place.X, dz = prey.place.Z - place.Z, d = MathF.Sqrt(dx * dx + dz * dz);
            if (look <= 0)
            {
                look = d < 40 ? .12f : .25f;
                bool was = close;
                close = d < (was ? 120 : 95) && Math.Abs(prey.place.Y - place.Y) < (d < 30 ? 3.2f : 9) && Clear(place, prey.place, car.wide + .25f);
                if (was && !close) relay = 0;
            }
        }

        /// <summary>Is there room for a car on the straight way from here to there, and no water or step in it?</summary>
        public bool Clear(Vector3 a, Vector3 b, float wide)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, l = MathF.Sqrt(dx * dx + dz * dz);
            int k = Math.Max(1, (int)(l / 4));
            float y = a.Y;
            for (int i = 1; i < k; i++)
            {
                float t = i / (float)k, x = a.X + dx * t, z = a.Z + dz * t, g = map.Height(x, z, y + 1.6f);
                if (Math.Abs(g - y) > 2.6f) return false;
                y = g;
                if ((i & 1) == 0 && map.Deep(x, z, g) > .6f) return false;
                int c = map.Around(x, z, wide + 2.2f, some);
                for (int q = 0; q < c; q++)
                {
                    ref var o = ref some[q];
                    if (y + .35f > o.high || y + 1.1f < o.low) continue;
                    if (o.Away(x, z, a.X, a.Z, out float d, out _, out _) && d < wide + (o.box || o.ax != o.bx ? .2f : 0)) return false;
                    if (!o.box && (o.ax != o.bx || o.az != o.bz) && Cross(o, a, b)) return false;
                }
            }
            return true;
        }

        readonly OpenMap.Solid[] some = new OpenMap.Solid[16];
        static bool Cross(in OpenMap.Solid o, Vector3 a, Vector3 b)
        {
            float ex = o.bx - o.ax, ez = o.bz - o.az, s = (a.X - o.ax) * ez - (a.Z - o.az) * ex, t = (b.X - o.ax) * ez - (b.Z - o.az) * ex;
            if (s * t > 0) return false;
            float fx = b.X - a.X, fz = b.Z - a.Z, p = (o.ax - a.X) * fz - (o.az - a.Z) * fx, q = (o.bx - a.X) * fz - (o.bz - a.Z) * fx;
            return p * q <= 0;
        }

        // With nothing between them he goes straight for the place beside his prey that he was told to take, and drives there as fast as the other.
        void Straight(float v, out float bend, out float want)
        {
            float px = MathF.Sin(prey.way), pz = MathF.Cos(prey.way), speed = prey.Speed, goes = prey.vx * px + prey.vz * pz;
            if (speed > 5) { px = prey.vx / speed; pz = prey.vz / speed; goes = speed; }
            var spot = new Vector3(prey.place.X + pz * slotX + px * slotZ, prey.place.Y, prey.place.Z - px * slotX + pz * slotZ);
            float dx = spot.X - place.X, dz = spot.Z - place.Z, d = MathF.Sqrt(dx * dx + dz * dz), behind = dx * px + dz * pz;
            float mate = MathF.Sin(way) * px + MathF.Cos(way) * pz;
            Vector3 to;
            if (speed > 5 && mate > .5f)
            {
                float more = Math.Max(5, v * .45f), lead = Math.Clamp(behind / Math.Max(8, v), 0, 1.1f);
                to = spot + new Vector3(px, 0, pz) * (behind < more ? more - Math.Min(behind, 0) : 0) + new Vector3(prey.vx, 0, prey.vz) * lead;
                want = speed + Math.Clamp(behind * (ram ? 1.1f : .8f), -12, ram ? 17 : 13) + (ram && behind > -1 ? 2.5f : 0);
            }
            else
            {
                float time = Math.Clamp(d / Math.Max(10, v + speed), 0, 1.6f);
                to = spot + new Vector3(prey.vx, 0, prey.vz) * time;
                want = MathF.Sqrt(2 * car.stop * .45f * Math.Max(0, d - 1.2f)) + Math.Max(0, goes * mate) + (ram && speed < 5 ? 2 : 0);
                if (d < 1.5f && speed < 2) want = 0;
            }
            // A line of a few points to there, so that he can go round who is in between.
            want = Math.Min(want, pace);
            n = at_ = 0;
            along = 0;
            ended = true;
            float lx = to.X - place.X, lz = to.Z - place.Z, l = MathF.Sqrt(lx * lx + lz * lz);
            if (l < .5f) { lx = MathF.Sin(way); lz = MathF.Cos(way); l = 1; }
            int k = Math.Clamp((int)(l / Gap) + 1, 2, 16);
            for (int i = 0; i < k; i++) Dot(place.X + lx / l * i * Gap, place.Z + lz / l * i * Gap, -2.6f, 2.6f);
            Dodge(v, ref want, .02f);
            var aim = to;
            if (Math.Abs(shift) > .05f)
            {
                float u = Math.Min(l, Math.Max(7, v * .6f));
                aim = new Vector3(place.X + lx / l * u + lz / l * shift, 0, place.Z + lz / l * u - lx / l * shift);
            }
            bend = Bend(aim);
            float a = car.hold * grip * Spare;
            if (Math.Abs(bend) > .003f) want = Math.Min(want, MathF.Sqrt(Math.Max(12, a / Math.Abs(bend))));
            Feel(v, ref bend, ref want);
            relay = 0;
        }

        // --- The line that he drives along: points four metres from one to the next ------------------------------------------
        const int Most = 144;
        const float Gap = 4;
        readonly float[] px = new float[Most], pz = new float[Most], sx = new float[Most], sz = new float[Most];
        readonly float[] bends = new float[Most], lo = new float[Most], hi = new float[Most];
        int n, at_;
        float along;
        bool ended;
        // Its far end: on which road, in which direction, how far to the right; whether the next crossing is decided, and where it goes there.
        int endRoad, endDir, source;
        float endRow, endOff;
        bool decided, turns, goalNext;
        Ways.Arm arm;
        int armDir;
        float stopRow, cut;
        int trailAt;
        void Dot(float x, float z, float left, float right)
        {
            if (n >= Most) return;
            int i = n++;
            px[i] = x;
            pz[i] = z;
            lo[i] = left;
            hi[i] = right;
            bends[i] = 0;
            if (i == 0) { sx[0] = MathF.Cos(way); sz[0] = -MathF.Sin(way); return; }
            float dx = x - px[i - 1], dz = z - pz[i - 1], l = MathF.Sqrt(dx * dx + dz * dz);
            if (l < .05f) { n--; return; }
            sx[i] = dz / l;
            sz[i] = -dx / l;
            if (i == 1) { sx[0] = sx[1]; sz[0] = sz[1]; }
            // The circle through three points in a row.
            if (i > 1) bends[i - 1] = Curve(i - 2, i - 1, i);
        }

        // What lies behind him is done.
        void On()
        {
            while (at_ + 1 < n)
            {
                float dx = px[at_ + 1] - px[at_], dz = pz[at_ + 1] - pz[at_], l = MathF.Sqrt(dx * dx + dz * dz);
                along = ((place.X - px[at_]) * dx + (place.Z - pz[at_]) * dz) / Math.Max(.1f, l);
                if (along < l) break;
                at_++;
            }
            if (at_ + 1 >= n) along = 0;
            else along = Math.Clamp(along, -6, Gap);
            if (n > 2 && at_ < n - 1)
            {
                float off = (place.X - px[at_]) * sx[at_] + (place.Z - pz[at_]) * sz[at_];
                if (Math.Abs(off) > 13 && relay > .4f) relay = .4f;
            }
            if (at_ > 20)
            {
                int by = at_ - 2;
                n -= by;
                at_ = 2;
                Array.Copy(px, by, px, 0, n);
                Array.Copy(pz, by, pz, 0, n);
                Array.Copy(sx, by, sx, 0, n);
                Array.Copy(sz, by, sz, 0, n);
                Array.Copy(bends, by, bends, 0, n);
                Array.Copy(lo, by, lo, 0, n);
                Array.Copy(hi, by, hi, 0, n);
            }
        }

        Vector3 Point(float far)
        {
            far += along;
            int i = at_;
            while (i + 1 < n && far > Gap) { i++; far -= Gap; }
            int j = Math.Min(i + 1, n - 1);
            float t = j == i ? 0 : Math.Clamp(far / Gap, 0, 1), x = px[i] + (px[j] - px[i]) * t, z = pz[i] + (pz[j] - pz[i]) * t, s = Math.Clamp(shift, lo[i], hi[i]);
            return new Vector3(x + sx[j] * s, 0, z + sz[j] * s);
        }

        // A new line from where he is.
        void Lay(float v)
        {
            n = at_ = 0;
            along = 0;
            ended = decided = turns = goalNext = false;
            relay = order == Order.Flee ? .9f : order == Order.Chase ? .8f : 1e9f;
            shift = 0;
            Dot(place.X, place.Z, -1, 1);
            source = 0;
            if (order == Order.Path)
            {
                source = 2;
                while (pathAt + 1 < path.Count && Flat(path[pathAt], place) < 36) pathAt++;
                while (n < 30 && Grow()) { }
                return;
            }
            if (order == Order.Chase)
            {
                // Where the other has driven is always a way that a car can go. Without a trail near him he takes the roads.
                trailAt = trail != null ? trail.Nearest(place, 16) : -1;
                if (trailAt >= 0 && trail.count - trailAt < 110)
                {
                    trailAt++;
                    source = 1;
                    while (n < 30 && Grow()) { }
                    if (n > 2) return;
                    n = 1;
                    source = 0;
                    ended = false;
                }
                goalAim = Lead();
            }
            if (!ways.Locate(place, out endRoad, out int row)) { ended = true; return; }
            var r = map.roads[endRoad];
            var h = r.Ahead(row);
            float off = (place.X - r.x[row]) * h.Z - (place.Z - r.z[row]) * h.X;
            int now = h.X * MathF.Sin(way) + h.Z * MathF.Cos(way) < 0 ? -1 : 1;
            endDir = now;
            if (order == Order.Way || order == Order.Chase)
            {
                if (!goalAim.Has) { ended = true; return; }
                float stay = ways.Left(endRoad, row, now, goalAim), turn = ways.Left(endRoad, row, -now, goalAim) + 26 + v * v * .2f;
                if (turn < stay) endDir = -now;
            }
            else if (order == Order.Flee) { if (Away(endRoad, row, -now) > Away(endRoad, row, now) + 55 + v * v * .2f) endDir = -now; }
            if (!Ways.Inside(r, row + endDir * 5, 0) && !(goalAim.Has && goalAim.road == endRoad))
            {
                if (Ways.Inside(r, row - endDir * 12, 0) && !ways.Next(endRoad, row, endDir, 0, out _, out _)) endDir = -endDir;
            }
            float start = Math.Clamp(Math.Abs(off) - r.half, 0, 30) * .6f + 6 + Math.Max(0, v) * .25f;
            if (ways.Next(endRoad, row, endDir, 0, out _, out float m) && start > m - 14) start = Math.Max(0, Math.Min(start, m - 14));
            if (goalAim.Has && goalAim.road == endRoad)
            {
                float d = Ways.Along(r, row, goalAim.row, endDir);
                if (d >= 0) start = Math.Min(start, d);
            }
            endRow = row + endDir * start / 2;
            if (r.closed) endRow = (endRow % r.n + r.n) % r.n;
            else endRow = Math.Clamp(endRow, 0, r.n - 1);
            endOff = Math.Clamp(off * endDir, -r.half + 1.4f, r.half - 1.4f);
            // Far beside the road: straight to it first.
            var to = r.At((int)endRow, endOff * endDir);
            float gap = Flat(to, place);
            if (gap > 36)
            {
                gap = MathF.Sqrt(gap);
                int k = Math.Min(20, (int)(gap / Gap));
                for (int i = 1; i < k; i++) Dot(place.X + (to.X - place.X) * i / k, place.Z + (to.Z - place.Z) * i / k, -1, 1);
            }
            while (n < 26 && Grow()) { }
        }

        static float Flat(Vector3 a, Vector3 b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);
        // Where he will be when this one gets there: along his road, but not round its next corner.
        Ways.Aim Lead()
        {
            if (!ways.Locate(prey.place, out int road, out int row)) return Ways.Nowhere;
            var r = map.roads[road];
            var h = r.Ahead(row);
            float goes = prey.vx * h.X + prey.vz * h.Z;
            if (Math.Abs(goes) < 6) return ways.Target(road, row);
            int dir = goes < 0 ? -1 : 1;
            float far = MathF.Sqrt(Flat(prey.place, place)), ahead = Math.Abs(goes) * Math.Clamp(far / 45, .3f, 5);
            if (ways.Next(road, row, dir, 0, out _, out float m)) ahead = Math.Min(ahead, m);
            int to = row + dir * (int)(ahead / 2);
            return ways.Target(road, r.closed ? r.Wrap(to) : Math.Clamp(to, 0, r.n - 1));
        }

        // One more point, or a whole bend, at the far end of the line. False: there is nothing more.
        bool Grow()
        {
            if (ended || n > Most - 20) return false;
            if (source == 1)
            {
                // As far as the other has come by now; more of it is there in the next step.
                if (trailAt < trail.First) { relay = 0; return false; }
                while (trailAt < trail.count) { if (Even(trail[trailAt])) return true; trailAt++; }
                return false;
            }
            if (source == 2)
            {
                while (pathAt < path.Count) { if (Even(path[pathAt])) return true; pathAt++; }
                var q = path[path.Count - 1];
                Dot(q.X, q.Z, -1, 1);
                ended = true;
                return false;
            }
            var r = map.roads[endRoad];
            float step = Gap;
            if (!decided) Decide(r);
            float lane = polite ? r.kind == RoadKind.Highway ? 5.4f : Math.Min(2.05f, r.half * .5f) : r.kind == RoadKind.Highway ? 2.4f : Math.Min(1.5f, r.half * .35f);
            if (turns)
            {
                float left = Ways.Along(r, endRow, stopRow, endDir) - cut;
                if (!r.closed && left < -400 || r.closed && left > r.n) left = 0;
                if (r.closed && left > r.n * 2 - 60) left = 0;
                if (left < 50) lane = turnOff;
                if (left < .6f) { Corner(r); return true; }
                step = Math.Min(Gap, left);
            }
            if (goalNext)
            {
                float g = Ways.Along(r, endRow, goalAim.row, endDir);
                if (r.closed && g > r.n * 2 - 20 || g < .6f)
                {
                    // The road ends here for him; where the goal lies beside it he goes straight there.
                    if (order == Order.Way)
                    {
                        var end = new Vector3(px[n - 1], r.y[r.Wrap((int)endRow)], pz[n - 1]);
                        if (Flat(goal, end) > 9 && Clear(end, goal, car.wide + .2f)) Fill(goal.X, goal.Z, .5f, true);
                    }
                    ended = true;
                    if (order == Order.Way) relay = 1e9f;
                    return n > 1;
                }
                step = Math.Min(step, g);
            }
            else if (!turns)
            {
                float s = Ways.Along(r, endRow, stopRow, endDir);
                if (s < .6f || r.closed && s > r.n * 2 - 20)
                {
                    decided = false;
                    if (Ways.Inside(r, stopRow)) { Decide(r); return true; }
                }
                else step = Math.Min(step, s);
            }
            float row = endRow + endDir * step / 2;
            if (r.closed) row = (row % r.n + r.n) % r.n;
            else if (row < 0 || row > r.n - 1) { ended = true; if (order != Order.Way) relay = Math.Min(relay, .2f); return false; }
            endRow = row;
            endOff += Math.Clamp(lane - endOff, -.5f, .5f);
            int i = (int)row;
            float f = row - i;
            var a = r.At(i, endOff * endDir);
            var b = r.At(i + 1, endOff * endDir);
            var p = Vector3.Lerp(a, b, f);
            float w = Math.Max(.2f, r.half - car.wide - .3f);
            Dot(p.X, p.Z, Math.Min(0, -w - endOff), Math.Max(0, w - endOff));
            return true;
        }

        float turnOff;
        // The next point of a line that is given by its corners, always the same way from the last one. False: this corner is reached, now the next one counts.
        bool Even(Vector3 q)
        {
            float dx = q.X - px[n - 1], dz = q.Z - pz[n - 1], l = MathF.Sqrt(dx * dx + dz * dz);
            if (l < Gap) return false;
            Dot(px[n - 1] + dx / l * Gap, pz[n - 1] + dz / l * Gap, -1.4f, 1.4f);
            // Small corners between its points are no bends.
            if (n > 4) bends[n - 3] = Curve(n - 5, n - 3, n - 1);
            bends[n - 2] = 0;
            return true;
        }

        float Curve(int a, int b, int c)
        {
            float ax = px[b] - px[a], az = pz[b] - pz[a], bx = px[c] - px[b], bz = pz[c] - pz[b], cx = px[c] - px[a], cz = pz[c] - pz[a];
            if (ax * bx + az * bz < 0) return .3f;
            return 2 * Math.Abs(ax * bz - az * bx) / Math.Max(.01f, MathF.Sqrt((ax * ax + az * az) * (bx * bx + bz * bz) * (cx * cx + cz * cz)));
        }

        // Points on the straight way to one that may be further than a step away. True: it is reached.
        bool Fill(float x, float z, float room, bool all = false)
        {
            do
            {
                float dx = x - px[n - 1], dz = z - pz[n - 1], l = MathF.Sqrt(dx * dx + dz * dz);
                if (l < Gap * 1.35f) { Dot(x, z, -room, room); return true; }
                Dot(px[n - 1] + dx / l * Gap, pz[n - 1] + dz / l * Gap, -room, room);
            }
            while (all && n < Most - 2);
            return false;
        }

        // The next crossing: where does he go there? Looked at from its far end, one after the other.
        void Decide(OpenMap.Road r)
        {
            decided = true;
            turns = goalNext = false;
            bool has = ways.Next(endRoad, endRow, endDir, decidedAt == endRoad ? 1.5f : 0, out var stop, out float m);
            decidedAt = endRoad;
            if (order == Order.Way || order == Order.Chase)
            {
                if (goalAim.road == endRoad)
                {
                    float d = Ways.Along(r, endRow, goalAim.row, endDir);
                    if (d >= 0 && (!has || d <= m + 1)) { goalNext = true; stopRow = goalAim.row; return; }
                }
            }
            if (!has) { stopRow = endDir > 0 ? r.n + 9999 : -9999; return; }
            stopRow = stop.row;
            var node = ways.nodes[stop.node];
            float best = -1e9f;
            int on = -1;
            Ways.Arm take = default;
            int dir = 1;
            var h = r.Ahead(stop.row) * endDir;
            for (int q = 0; q < node.arms.Count * 2; q++)
            {
                var a = node.arms[q / 2];
                int e = (q & 1) == 0 ? -1 : 1;
                bool same = a.road == endRoad;
                if (same && e != endDir) continue;
                var o = map.roads[a.road];
                bool hasAim = goalAim.Has && goalAim.road == a.road && order != Order.Roam && order != Order.Flee;
                if (!hasAim && !Ways.Inside(o, a.row + e * 9, 2)) continue;
                var to = o.Ahead(a.row) * e;
                float straight = same ? 1 : h.X * to.X + h.Z * to.Z, score;
                if (straight < Ways.Sharpest) continue;
                if (order == Order.Roam)
                {
                    if (!o.Paved) continue;
                    score = dice.Next() * (same ? 1.6f : .8f + .3f * straight);
                }
                else if (order == Order.Flee) score = Away(a.road, a.row, e) + straight * 22 + (o.Paved ? 0 : -90) + dice.Next() * 30;
                else score = -(ways.Left(a.road, a.row, e, goalAim, 1) + (1 - straight) * (polite ? 2 : 7));
                if (score <= best) continue;
                best = score;
                on = q;
                take = a;
                dir = e;
            }
            if (on < 0)
            {
                // No arm leads on from here: the road ends.
                if (!Ways.Inside(r, endRow + endDir * (m / 2 + 4))) stopRow = endDir > 0 ? r.n + 9999 : -9999;
                return;
            }
            if (take.road == endRoad) return;
            turns = true;
            arm = take;
            armDir = dir;
            // How wide the bend can be: from the outer side of the one road past the inner corner to the outer side of the other.
            var t = map.roads[arm.road];
            var b = t.Ahead(arm.row) * armDir;
            float cos = Math.Clamp(h.X * b.X + h.Z * b.Z, -.95f, 1), right = b.X * h.Z - b.Z * h.X;
            int side = right > 0 ? 1 : -1;
            float half = MathF.Sqrt((1 + cos) / 2), tan = MathF.Sqrt((1 - cos) / (1 + cos)), wide = Math.Min(r.half, t.half), out_ = polite
                ? -side * Math.Min(2.05f, wide * .5f) : Math.Max(0, wide - car.wide - .9f);
            turnOff = polite ? r.kind == RoadKind.Highway ? 5.4f : 2.05f : -side * out_;
            float R = half > .995f ? 90 : Math.Clamp((wide + out_ - (car.wide + .45f) * half) / (1 - half), 6.6f, 90);
            cut = Math.Clamp(R * tan, 5, 34);
        }

        int decidedAt = -1;

        void Corner(OpenMap.Road r)
        {
            var o = map.roads[arm.road];
            float c = cut;
            if (!o.closed) c = Math.Min(c, Math.Max(5, (armDir > 0 ? o.n - 1 - arm.row : arm.row) * 2 - 2));
            bool there = false;
            if (goalAim.Has && goalAim.road == arm.road && (order == Order.Way || order == Order.Chase))
            {
                float g = Ways.Along(o, arm.row, goalAim.row, armDir);
                there = g >= 0 && g <= c + 1;
                if (there) c = Math.Max(5, g);
            }
            int side = -Math.Sign(turnOff == 0 ? 1 : turnOff);
            float off = polite ? o.kind == RoadKind.Highway ? 5.4f : 2.05f : o.kind == RoadKind.Highway ? Math.Clamp(-side * 3f, -5, 5) : turnOff;
            float row = arm.row + armDir * c / 2;
            if (o.closed) row = (row % o.n + o.n) % o.n;
            var A = new Vector3(px[n - 1], 0, pz[n - 1]);
            var D = o.At((int)row, off * armDir);
            D.Y = 0;
            var h = r.Ahead((int)Math.Clamp(endRow, 0, r.n - 1)) * endDir;
            var k = o.Ahead((int)row) * armDir;
            // As near to a circle as such a curve gets: both ends pull towards the point where the two roads would cross.
            float l = (D - A).Length(), cross = h.X * k.Z - h.Z * k.X, dot = Math.Clamp(h.X * k.X + h.Z * k.Z, -1, 1), ea = l * .39f, ed = ea;
            if (Math.Abs(cross) > .2f)
            {
                float dx = D.X - A.X, dz = D.Z - A.Z, a = (dx * k.Z - dz * k.X) / cross, d = (dz * h.X - dx * h.Z) / cross, turn = MathF.Acos(dot),
                    share = 4 / 3f * MathF.Tan(turn / 4) / Math.Max(.05f, MathF.Tan(turn / 2));
                if (a > 1 && d > 1 && a < l * 3 && d < l * 3) { ea = a * share; ed = d * share; }
            }
            var B = A + h * ea;
            var C = D - k * ed;
            int count = Math.Clamp((int)(l * 1.1f / Gap + .5f), 2, 16);
            for (int i = 1; i <= count; i++)
            {
                float u = i / (float)count, w = 1 - u;
                var p = A * (w * w * w) + B * (3 * w * w * u) + C * (3 * w * u * u) + D * (u * u * u);
                Dot(p.X, p.Z, -.9f, .9f);
            }
            endRoad = arm.road;
            endDir = armDir;
            endRow = row;
            endOff = off;
            decided = goalNext = there;
            turns = false;
            decidedAt = -1;
            if (there) endRow = goalAim.row;
        }

        // How good it is to run away along this road: how far from it those are who hunt him.
        float Away(int road, float row, int dir)
        {
            var r = map.roads[road];
            if (!Ways.Inside(r, row + dir * 12)) return -300;
            var a = r.At((int)(row + dir * 25), 0);
            var b = r.At((int)(row + dir * 80), 0);
            float best = 260;
            for (int i = 0; i < hunters.Count; i++)
            {
                var w = hunters[i];
                if (!w.on) continue;
                best = Math.Min(best, MathF.Sqrt(Flat(w.place, a)) * .7f + MathF.Sqrt(Flat(w.place, b)) * .5f);
            }
            if (hasHunter) best = Math.Min(best, MathF.Sqrt(Flat(hunter.place, a)) * .7f + MathF.Sqrt(Flat(hunter.place, b)) * .5f);
            return best;
        }

        // --- Others on the road ---------------------------------------------------------------------------------------
        static readonly float[] Lanes = { 0, -1.7f, 1.7f, -3.4f, 3.4f, -5.1f, 5.1f };
        // Who is in his way: he looks for the lane with the most room, goes over to it, and brakes when there is none.
        void Dodge(float v, ref float want, float dt)
        {
            if (crowd == null) { shift -= Math.Clamp(shift, -2 * dt, 2 * dt); return; }
            Span<float> room = stackalloc float[7];
            for (int i = 0; i < 7; i++) room[i] = 99;
            bool any = false;
            float hx = MathF.Sin(way), hz = MathF.Cos(way), reach = 14 + v * 2.2f;
            int last = n - 1;
            for (int i = 0; i < crowd.n; i++)
            {
                ref var o = ref crowd.all[i];
                if (o.id == id && id != 0 || order == Order.Chase && ram && o.id == prey.id && prey.id != 0) continue;
                float dx = o.x - place.X, dz = o.z - place.Z;
                if (dx * dx + dz * dz > reach * reach || Math.Abs(o.y - place.Y) > 4) continue;
                float f = dx * hx + dz * hz;
                if (f < -1) continue;
                int j = Math.Clamp(at_ + 1 + (int)((f + along) / Gap), at_ + 1, last);
                float best = 1e9f;
                int at = j;
                for (int q = Math.Max(at_ + 1, j - 2); q <= Math.Min(last, j + 3); q++)
                {
                    float ex = o.x - px[q], ez = o.z - pz[q], e = ex * ex + ez * ez;
                    if (e < best) { best = e; at = q; }
                }
                if (at == last && best > 64) continue;
                float side = (o.x - px[at]) * sx[at] + (o.z - pz[at]) * sz[at], goes = -o.vx * sz[at] + o.vz * sx[at], gap = (at - at_) * Gap - along - car.half - o.half,
                    time = gap / Math.Max(.5f, v - goes);
                if (gap > 9 && time > (polite ? 4 : 2.8f)) continue;
                float wide = car.wide + o.wide + (polite ? .1f : .4f), may = MathF.Sqrt(Math.Max(0, goes) * Math.Max(0, goes)
                    + 2 * car.stop * .5f * Math.Max(0, gap - (polite ? 2.5f : 1.2f)));
                any = true;
                for (int q = 0; q < 7; q++) if (Math.Abs(side - Lanes[q]) < wide) room[q] = Math.Min(room[q], may);
            }
            int to = 0;
            if (any && !polite)
            {
                float best = -1e9f, left = lo[Math.Min(at_ + 2, last)], right = hi[Math.Min(at_ + 2, last)];
                if (at_ + 6 <= last) { left = Math.Max(left, lo[at_ + 6]); right = Math.Min(right, hi[at_ + 6]); }
                for (int q = 0; q < 7; q++)
                {
                    if (Lanes[q] < left - .3f || Lanes[q] > right + .3f) { if (q != 0) continue; }
                    float good = Math.Min(room[q], want) - Math.Abs(Lanes[q] - shift) * .9f - Math.Abs(Lanes[q]) * .5f;
                    if (good > best) { best = good; to = q; }
                }
            }
            float go = (1.5f + .14f * Math.Abs(v)) * dt;
            shift += Math.Clamp(Lanes[to] - shift, -go, go);
            if (!any) return;
            int now = 0;
            for (int q = 1; q < 7; q++) if (Math.Abs(Lanes[q] - shift) < Math.Abs(Lanes[now] - shift)) now = q;
            want = Math.Min(want, now == to ? room[to] : Math.Max(room[now] + 2.5f, 3));
            want = Math.Min(want, Math.Max(room[to], 0));
            if (order == Order.Flee) want = Math.Max(want, 5);   // who runs away pushes
        }

        // --- Out of a corner that he does not get round ----------------------------------------------------------------
        float reverse, reverseBend, free;
        int tries;
        Vector3 freeAt;
        void Stuck(float want, float dt)
        {
            if (order == Order.Park || want < 1 && !back && order != Order.Chase)
            {
                still = 0;
                if (order == Order.Park) { tries = 0; lost = false; }
                return;
            }
            // Gets somewhere: all is well.
            if (Flat(place, freeAt) > 12 * 12)
            {
                freeAt = place;
                free = 0;
                tries = 0;
                lost = false;
                still = 0;
            }
            if (want < 1 && !back) { free = 0; return; }
            free += dt;
            bool stands = Speed < 1.1f;
            still = stands ? still + dt : Math.Max(0, still - dt * 2);
            if (reverse <= 0 && still > (tries == 0 ? .9f : .6f))
            {
                still = 0;
                tries++;
                reverse = .9f + .35f * Math.Min(3, tries) + dice.Next() * .4f;
                float to = n > at_ + 1 ? Bend(Point(12)) : 0;
                reverseBend = Math.Abs(to) < .01f ? dice.Next() < .5f ? .16f : -.16f : -Math.Sign(to) * .18f;
                if (tries % 3 == 0) reverseBend = -reverseBend;
            }
            lost = free > 7 || tries > 4 || wet;
            if (lost && !seen) PutBack();
        }

        /// <summary>Back on a road with tar near here. Only when nobody looks.</summary>
        public bool PutBack()
        {
            if (!ways.Locate(place, out int road, out int row, true)) return false;
            var r = map.roads[road];
            for (int k = 0; k < 40; k++)
            {
                int q = row + ((k & 1) == 0 ? 1 : -1) * (k / 2) * 4;
                if (!Ways.Inside(r, q, 4)) continue;
                var h = r.Ahead(q);
                int dir = h.X * MathF.Sin(way) + h.Z * MathF.Cos(way) < 0 ? -1 : 1;
                var p = r.At(q, dir * Math.Min(2.05f, r.half * .5f));
                if (Taken(p)) continue;
                Put(p, MathF.Atan2(h.X * dir, h.Z * dir), 8);
                rescued++;
                relay = 0;
                return true;
            }
            return false;
        }

        bool Taken(Vector3 p)
        {
            for (int i = 0; crowd != null && i < crowd.n; i++)
            {
                ref var o = ref crowd.all[i];
                if (o.id == id && id != 0) continue;
                if ((o.x - p.X) * (o.x - p.X) + (o.z - p.Z) * (o.z - p.Z) < 64) return true;
            }
            return !Empty(p);
        }

        /// <summary>Is there nothing in which a car would stand here?</summary>
        public bool Empty(Vector3 p)
        {
            int c = map.Around(p.X, p.Z, car.half + .3f, some);
            for (int i = 0; i < c; i++) if (p.Y + .35f < some[i].high && p.Y + 1.1f > some[i].low) return false;
            return true;
        }

        // --- Two cars that touch, where no rigid bodies do it ---------------------------------------------------------------
        /// <summary>Pushes two cars apart that overlap and gives each its part of the blow. Gives how hard they met, m/s; zero: they do not touch.</summary>
        public static float Touch(Wheelman a, Wheelman b)
        {
            float dx = b.place.X - a.place.X, dz = b.place.Z - a.place.Z, r = a.car.half + b.car.half + .5f;
            if (dx * dx + dz * dz > r * r || Math.Abs(a.place.Y - b.place.Y) > 2) return 0;
            float least = 1e9f, nx = 0, nz = 0;
            for (int i = 0; i < 4; i++)
            {
                float w = i < 2 ? a.way : b.way, ax = (i & 1) == 0 ? MathF.Sin(w) : MathF.Cos(w), az = (i & 1) == 0 ? MathF.Cos(w) : -MathF.Sin(w), d = dx * ax + dz * az,
                    over = Reach(a, ax, az) + Reach(b, ax, az) - Math.Abs(d);
                if (over <= 0) return 0;
                if (over < least)
                {
                    least = over;
                    float s = d < 0 ? -1 : 1;
                    nx = ax * s;
                    nz = az * s;
                }
            }
            float ma = a.car.mass, mb = b.car.mass, sum = ma + mb;
            a.place.X -= nx * least * mb / sum;
            a.place.Z -= nz * least * mb / sum;
            b.place.X += nx * least * ma / sum;
            b.place.Z += nz * least * ma / sum;
            float into = (a.vx - b.vx) * nx + (a.vz - b.vz) * nz;
            if (into <= 0) return .01f;
            float j = into * 1.15f;
            float pa = j * mb / sum, pb = j * ma / sum;
            // Where they touch: about half way, as far along each as the other lies.
            float Arm(Wheelman m, float ox, float oz) => Math.Clamp(ox * MathF.Sin(m.way) + oz * MathF.Cos(m.way), -m.car.half, m.car.half);
            float ta = Arm(a, dx * .5f, dz * .5f) * (nx * MathF.Cos(a.way) - nz * MathF.Sin(a.way)),
                tb = Arm(b, -dx * .5f, -dz * .5f) * (nx * MathF.Cos(b.way) - nz * MathF.Sin(b.way));
            a.Hit(-nx * pa, -nz * pa, -ta * pa * .22f);
            b.Hit(nx * pb, nz * pb, tb * pb * .22f);
            return into;
        }

        static float Reach(Wheelman m, float ax, float az) => Math.Abs(MathF.Sin(m.way) * ax + MathF.Cos(m.way) * az) * m.car.half
            + Math.Abs(MathF.Cos(m.way) * ax - MathF.Sin(m.way) * az) * m.car.wide;
    }
}
