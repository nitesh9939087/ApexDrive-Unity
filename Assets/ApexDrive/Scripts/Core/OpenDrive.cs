using System;
using System.Numerics;

namespace ApexDrive
{
    // Driving where there is no road: how much each kind of ground holds and what it takes, four driven wheels, water, a body that touches the ground, and whatever stands in the way.
    public sealed partial class CarSim
    {
        Vector3 at_, pointing; float deepest, stuckFor;
        /// <summary>Metres of water at the deepest wheel; how fast the belly rubs on the ground, metres per second, and how hard it hit it (whoever has heard it sets it back).</summary>
        public float Water => deepest; public float bellyRub, bellyHit, landed; public readonly float[] wade = new float[4];
        /// <summary>Does it stand in the mud or in the water and get nowhere although the driver wants to?</summary>
        public bool Stuck => stuckFor > 2.2f;

        /// <summary>What a kind of ground does: share of the grip to the side, how hard a wheel can push on it (share of the load on it), what rolling costs, m/s², and the same for each m/s.</summary>
        public static void Kind(Surface s, out float hold, out float push, out float drag, out float dragFast)
        {
            switch (s)
            {
                case Surface.Dirt: hold = .74f; push = .86f; drag = .30f; dragFast = .008f; break;
                case Surface.Gravel: hold = .68f; push = .80f; drag = .45f; dragFast = .010f; break;
                case Surface.Grass: hold = .64f; push = .74f; drag = .55f; dragFast = .013f; break;
                case Surface.Sand: hold = .58f; push = .64f; drag = 1.35f; dragFast = .030f; break;
                case Surface.Mud: hold = .44f; push = .52f; drag = 1.70f; dragFast = .045f; break;
                case Surface.Rock: hold = .84f; push = 1.05f; drag = .35f; dragFast = .010f; break;
                default: hold = 1; push = 1.35f; drag = 0; dragFast = 0; break;
            }
        }
        // Grip of one wheel to the side, as a share; most: newtons that it can push along.
        float Bite(ref Wheel w, out float most)
        {
            Kind(w.surface, out float hold, out float push, out _, out _); float r = spec.rough; if (w.surface != Surface.Road) { hold += (1 - hold) * .45f * r; push += (1.15f - push) * .62f * r; } float wet_ = w.surface == Surface.Road ? 0 : Math.Min(1, wade[Array.IndexOf(Order, w.mount)] * 2); hold *= 1 - .2f * wet_;
            // On the road the engine pushes as it does on the circuits: there the numbers of the car decide, not the ground.
            most = w.surface == Surface.Road ? spec.mass * ArcadeGrip(Math.Abs(forward)) * .25f * 1.25f * 1.4f : Math.Max(w.press, 0) * push * (1 - .15f * wet) * 1.12f; return hold;
        }
        Vector3[] order; Vector3[] Order => order ??= new[] { wheels[0].mount, wheels[1].mount, wheels[2].mount, wheels[3].mount };

        /// <summary>The way of the road here, as this car drives along it. Zero: there is none.</summary>
        Vector3 RoadWay() { var p = at_ + pointing * (forward * .12f); if (!circuit.open.Along(p.X, p.Z, p.Y, out var h, out _, 1.5f)) return Vector3.Zero; return Vector3.Dot(h, pointing) < 0 ? -h : h; }

        // Water and soft ground hold the wheels back, and the body stands on the ground where the wheels do not keep it up.
        void OpenGround(Vector3 position, Vector3 com, Vector3 right, Vector3 up, Vector3 ahead, Vector3 velocity, Vector3 spin, float dt)
        {
            var map = circuit.open; deepest = 0; float held = 0; for (int i = 0; i < 4; i++)
            {
                ref var w = ref wheels[i]; var at = position + right * w.mount.X + ahead * w.mount.Z; float y = at.Y - .05f, water = map.Water(at.X, at.Z), deep = water > y ? Math.Min(1.4f, water - y) : 0; wade[i] = deep; deepest = Math.Max(deepest, deep); if (!w.grounded) continue;
                Kind(w.surface, out _, out _, out float drag, out float fast); float less = 1 - .55f * spec.rough; held += .25f * (drag * less + fast * less * speed + (deep > .02f ? deep * (1.2f + .22f * speed) * (1 - .35f * spec.rough) : 0));
            }
            if (held > 0 && speed > .3f) force -= velocity / speed * (spec.mass * held * Math.Min(1, speed / 2));
            // So deep that the engine drowns.
            if (deepest > .95f + .35f * spec.rough) { stunned = Math.Max(stunned, .2f); force -= velocity * (spec.mass * 1.4f); }

            // Belly, bumpers and roof: a soft spring with friction under each.
            bellyRub *= MathF.Exp(-dt * 9); float h = spec.clear, len = Math.Max(1.6f, spec.noseZ); bool airy = position.Y - map.Height(position.X, position.Z, position.Y + .6f) > 2.2f && up.Y > .5f; if (!airy) for (int i = 0; i < 12; i++)
            {
                float sx = (i & 1) == 0 ? -1 : 1, px, py, pz; switch (i >> 1) { case 0: px = .55f; py = h; pz = spec.frontAxle * .45f; break; case 1: px = .55f; py = h; pz = spec.rearAxle * .45f; break; case 2: px = spec.halfWidth * .72f; py = h + .07f; pz = len * .97f; break; case 3: px = spec.halfWidth * .72f; py = h + .09f; pz = spec.tailZ * .97f; break; case 4: px = .55f; py = spec.roof; pz = .3f; break; default: px = .55f; py = spec.roof; pz = -.9f; break; }
                if (i >= 8 && up.Y > .55f) break; var p = position + right * (sx * px) + up * py + ahead * pz; float g = map.Height(p.X, p.Z, position.Y + .6f), pen = g - p.Y; if (pen <= 0 || pen > 1.2f) continue; var v = velocity + Vector3.Cross(spin, p - com); map.Ground(p.X, p.Z, position.Y + .6f, out _, out var n);
                float into = -Vector3.Dot(v, n), push = Math.Clamp(Math.Min(pen, .30f) * 95000 + into * 5200, 0, 42000); if (push <= 0) continue; var slip = v + n * into; float fast = slip.Length(); AddAt(n * push, p, com); if (fast > .1f) AddAt(slip / fast * (-push * (i >= 8 ? .45f : .22f) * Math.Min(1, fast)), p, com); bellyRub = Math.Max(bellyRub, fast * Math.Min(1, push / 4000)); if (into > 1.2f) { bellyHit = Math.Max(bellyHit, into); landed = Math.Max(landed, into); }
            }
            // Nobody flies away: a hill hit at full speed throws a car up as far as a ramp does, and no further.
            if (velocity.Y > 10.5f) force -= Vector3.UnitY * (spec.mass * (velocity.Y - 10.5f) * 12);
            shaken = Math.Max(0, shaken - dt / .75f); bool wants = throttle > .5f || reversing; stuckFor = speed < .7f && wants && !handbrake ? stuckFor + dt : Math.Max(0, stuckFor - dt * 3); if (up.Y < .35f && speed < 1.5f) stuckFor += dt * 2;
        }

        // Another car has hit this one. For a moment its tyres hold less and nothing straightens it, so that a hard knock really pushes it aside and turns it; then it catches itself.
        float shaken; /// <summary>0 to 1: how much it is still thrown about by a hit.</summary>
        public float Shaken => shaken;
        /// <summary>
        /// What a touch with another car does beyond what the two weights say. from: the way from the other car to this one; power: metres a second into each other; first: they have just met; had: how fast this car was before; v, spin: what the physics has made of it.
        /// A brush along the side costs little; who runs into something in front of him loses what the weights say, and nobody is whirled round without end.
        /// </summary>
        public void Struck(Vector3 from, float power, bool first, Vector3 had, ref Vector3 v, ref Vector3 spin)
        {
            float was = Vector3.Dot(had, pointing), now = Vector3.Dot(v, pointing); bool front = Vector3.Dot(from, pointing) < -.6f; if (!front && now < was && was > 4 && brake < .05f) v += pointing * ((was - now) * (first ? .6f : .8f));
            if (first) { shaken = Math.Max(shaken, Math.Clamp((power - 2.5f) * .075f, 0, 1)); float most = .9f + .16f * power; spin.Y = Math.Clamp(spin.Y * .8f, -most, most); } else spin.Y *= shaken > .2f ? .99f : .93f;
        }

        // With no foot on anything the car stands where it is, also on a slope and with its wheels in four different holes. Nearly standing it is held at the very spot, as by a parking brake, as hard as its tyres can;
        // who pushes it harder than that moves it, and it stands again a little further on.
        Vector3 parkedAt; float parkedWay, parked; bool parkedIs;
        /// <summary>It stands and is held at its spot.</summary>
        public bool Parked => parkedIs;
        void OpenIdle(float gas, int down, Vector3 up, Vector3 ahead, Vector3 right, Vector3 velocity)
        {
            bool foot = gas > .05f || reversing; if (foot || down < 2) { parked = 0; parkedIs = false; return; }
            float still = Math.Clamp(1.6f - speed, 0, 1); if (brake > .1f) still = Math.Clamp(3 - speed, 0, 1); if (still <= 0) { parked = 0; parkedIs = false; return; }
            var slope = Vector3.UnitY * 9.81f; slope -= up * Vector3.Dot(slope, up);
            parked = speed < .35f ? Math.Min(1, parked + .04f) : 0; if (parked < 1) { parkedIs = false; force += (slope - velocity * 6) * (spec.mass * still * down * .25f); return; }
            if (!parkedIs || (at_ - parkedAt).LengthSquared() > .05f * .05f || Math.Abs(Turned(heading - parkedWay)) > .05f) { parkedIs = true; parkedAt = at_; parkedWay = heading; }
            // All that pushes it now, from the springs, the slope and the tyres, is taken away as far as the tyres can hold, and what is left of its movement with it.
            var want = (parkedAt - at_) * 40 - velocity * 14; want -= up * Vector3.Dot(want, up); var got = force / spec.mass; got -= up * Vector3.Dot(got, up); got -= slope; var add = want - got; float most = ArcadeGrip(0) * .8f, much = add.Length(); if (much > most) add *= most / much; force += add * spec.mass;
            torque += Vector3.UnitY * (spec.inertiaYaw * Math.Clamp(Turned(parkedWay - heading) * 40 - yawRate * 14 - torque.Y / spec.inertiaYaw, -20, 20));
        }

        /// <summary>Puts the car on the ground of the open world. way: radians from north.</summary>
        public void PlaceOpen(float px, float pz, float py, float way, out Vector3 position, out Quaternion rotation, float speed_ = 0)
        {
            circuit.eye = py + 1; s = pz + OpenMap.Half; x = px; float y = circuit.open.Height(px, pz, py + 1); var h = new Vector3(MathF.Sin(way), 0, MathF.Cos(way)); var r = new Vector3(h.Z, 0, -h.X); float Y(float a, float b) { var q = new Vector3(px, 0, pz) + r * a + h * b; return circuit.open.Height(q.X, q.Z, y + 1.4f); }
            float fl = Y(-spec.frontTrack, spec.frontAxle), fr = Y(spec.frontTrack, spec.frontAxle), rl = Y(-spec.rearTrack, spec.rearAxle), rr = Y(spec.rearTrack, spec.rearAxle), front_ = (fl + fr) / 2, rear_ = (rl + rr) / 2; var f = Vector3.Normalize(h * spec.Wheelbase + Vector3.UnitY * (front_ - rear_)); var side = Vector3.Normalize(r * (2 * spec.rearTrack) + Vector3.UnitY * ((fr - fl + rr - rl) / 2)); var up = Vector3.Normalize(Vector3.Cross(f, side)); side = Vector3.Cross(up, f); rotation = Look(side, up, f);
            position = new Vector3(px, rear_ + (front_ - rear_) * (-spec.rearAxle / spec.Wheelbase) + .03f, pz); soft = Arcade ? 1 : 0; heading = way; for (int i = 0; i < 4; i++) { ref var w = ref wheels[i]; w.tyre = ParozuDev.PacejkaPhysics.Core.TireState.Rolling(speed_, w.radius); w.spring = new ParozuDev.PacejkaPhysics.Core.SuspensionState { compression = Sag(i) }; w.s = s; w.x = x; w.load = w.press = spec.mass * 2.375f; }
            drive = new ParozuDev.PacejkaPhysics.Core.DrivetrainState { gear = 1, engineRpm = spec.engine.idleRpm }; lastVelocity = f * speed_; steerAngle = 0; throttle = brake = 0; boosting = flapOpen = false; wallHit = wallScrape = 0; stunned = wounded = calmYaw = partTime = partRest = 0; stuckFor = deepest = bellyRub = bellyHit = 0; EasyFresh(); ArcadeFresh();
            if (speed_ > 5) { drive.gear = spec.gearbox.gears.Length; while (drive.gear > 1 && Rpm(speed_, drive.gear) < spec.downshift * 1.14f) drive.gear--; drive.clutch = ParozuDev.PacejkaPhysics.Core.ClutchState.Locked; drive.engineRpm = Rpm(speed_, drive.gear); }
        }

        // --- What stands in the way: rails, trunks, houses. The same rules as for the walls of a circuit (CarWalls.cs, ArcadeWalls), but each corner finds its own.
        readonly OpenMap.Solid[] near = new OpenMap.Solid[24]; int solids; Vector3 asked = new Vector3(1e9f);
        /// <summary>How hard it has just broken a thin post, metres a second; whoever has heard it sets it back.</summary>
        public float felled; const int Edges = 8;

        bool TouchesOpen(Vector3 position, Vector3 com, Vector3 right, Vector3 ahead, Vector3 velocity, float dt)
        {
            nearWall = false; edges = Edges; var map = circuit.open;
            if ((position - asked).LengthSquared() > 4 || solids < 0) { asked = position; solids = map.Around(position.X, position.Z, 6.5f + speed * .06f, near); for (int k = solids - 1; k >= 0; k--) if (Posts.Breaks(near[k]) && circuit.posts.Lies(near[k].ax, near[k].az)) near[k] = near[--solids]; }
            if (solids == 0) return false; float least = 1e9f; bool flat = false; for (int k = 0; k < solids; k++) if (!Round(near[k])) { flat = true; break; }

            // Rails and houses: the four corners of the car, the middle of its nose and of its tail, and its two sides.
            if (flat) for (int i = 0; i < Edges; i++)
            {
                float a = i < 4 ? (i & 1) == 0 ? -1 : 1 : i < 6 ? 0 : i == 6 ? -1 : 1, b = i < 4 ? i < 2 ? spec.noseZ : spec.tailZ : i == 4 ? spec.noseZ : i == 5 ? spec.tailZ : 0; var p = position + right * (a * spec.halfWidth) + ahead * b;
                ref var c = ref corners[i]; c.arm = p - com; c.s = s; c.gap = 50; c.right = a > 0; c.inward = -(right * a + ahead * Math.Sign(b)); c.inward.Y = 0; c.inward = c.inward.LengthSquared() > 1e-6f ? Vector3.Normalize(c.inward) : Vector3.UnitX; c.way = new Vector3(-c.inward.Z, 0, c.inward.X);
                // How high this corner is, with the nose up or down: on a ramp the front is far above the middle of the car.
                float low = p.Y + .32f, top = p.Y + spec.roof * .8f; p.X += (velocity.X + yawRate * c.arm.Z) * dt; p.Z += (velocity.Z - yawRate * c.arm.X) * dt;
                for (int k = 0; k < solids; k++)
                {
                    ref var o = ref near[k]; if (low > o.high || top < o.low || Round(o)) continue;
                    if (o.Away(p.X, p.Z, position.X, position.Z, out float d, out float nx, out float nz) && d < c.gap) { c.gap = d; c.inward = new Vector3(nx, 0, nz); c.way = new Vector3(-nz, 0, nx); c.right = Vector3.Dot(c.inward, right) < 0; }
                }
                if (c.gap > 4) { c.gap = 50; continue; }
                Met(i, velocity, dt, ref least);
            }
            else for (int i = 0; i < Edges; i++) corners[i].gap = 50;

            // Trunks, posts and the corners of houses are thinner than the car is wide: there the place of the body counts that comes nearest to them.
            for (int k = 0; k < solids; k++)
            {
                ref var o = ref near[k]; if (o.box) { var f = new Vector3(o.bx, 0, o.bz) * o.long_; var g = new Vector3(o.bz, 0, -o.bx) * o.r; for (int e = 0; e < 4; e++) { var q = f * (e < 2 ? 1 : -1) + g * ((e & 1) == 0 ? 1 : -1); Against(o.ax + q.X, o.az + q.Z, .02f, o.low, o.high, position, com, right, ahead, velocity, dt, ref least); } continue; }
                if (!Round(o)) continue; int at = Against(o.ax, o.az, o.r, o.low, o.high, position, com, right, ahead, velocity, dt, ref least); if (at < 0 || !Posts.Breaks(o) || speed < Posts.Least) continue;
                // A thin post gives way.
                ref var c = ref corners[at]; float into = Closing(c, velocity, yawRate); if (c.gap - 2 * Math.Max(0, into) * dt > .03f || into < Posts.Least * .8f) continue;
                edges--; if (first == at) { first = -1; least = 1e9f; for (int i = 0; i < edges; i++) if (corners[i].gap < 50) { float after = corners[i].gap - Math.Max(0, Closing(corners[i], velocity, yawRate)) * dt; if (after < least) { least = after; first = i; } } } Fell(k, velocity, right, ahead, dt); k--;
            }
            if (nearWall && first < 0) nearWall = false; return nearWall && least < .015f;
        }
        static bool Round(in OpenMap.Solid o) => !o.box && o.ax == o.bx && o.az == o.bz;
        // One place of the car is that near to something: is it the one that gets there first?
        void Met(int i, Vector3 velocity, float dt, ref float least) { ref var c = ref corners[i]; nearWall = true; float into = Closing(c, velocity, yawRate); c.gap += into * dt; float after = c.gap - Math.Max(0, into) * dt; if (after < least) { least = after; first = i; } }
        // Something round in the way: the place of the body that is nearest to it becomes one more corner. Gives its number, -1: it is too far away.
        // For this the corners of the body are round, as real bumpers are: a tree that is met with the edge of the bumper pushes the car aside, and only one in front of the middle stops it.
        const float Bumper = .5f;
        int Against(float x, float z, float r, float low, float high, Vector3 position, Vector3 com, Vector3 right, Vector3 ahead, Vector3 velocity, float dt, ref float least)
        {
            if (edges >= corners.Length) return -1; float dx = x - position.X - velocity.X * dt, dz = z - position.Z - velocity.Z * dt, u = dx * right.X + dz * right.Z, w = dx * ahead.X + dz * ahead.Z, wide = spec.halfWidth - Bumper, nose = spec.noseZ - Bumper, tail = spec.tailZ + Bumper; r += Bumper;
            if (Math.Abs(u) > wide + r + 1.2f || w > nose + r + 1.2f || w < tail - r - 1.2f) return -1; float nu = Math.Clamp(u, -wide, wide), nw = Math.Clamp(w, tail, nose), y = position.Y + ahead.Y * nw + right.Y * nu; if (y + .32f > high || y + spec.roof * .8f < low) return -1;
            float su = u - nu, sw = w - nw, gap = MathF.Sqrt(su * su + sw * sw); if (gap > 1e-4f) { su /= gap; sw /= gap; }
            // It is already inside the body: out through the nearest side.
            else { float side = wide - Math.Abs(u), front = nose - w, back = w - tail; if (side < front && side < back) { su = Math.Sign(u); sw = 0; gap = -side; nu = su * wide; } else if (front < back) { su = 0; sw = 1; gap = -front; nw = nose; } else { su = 0; sw = -1; gap = -back; nw = tail; } }
            int i = edges++; ref var c = ref corners[i]; c.arm = position + right * (nu + su * Bumper) + ahead * (nw + sw * Bumper) - com; c.s = s; c.gap = gap - r; var n = -(right * su + ahead * sw); n.Y = 0; c.inward = n.LengthSquared() > 1e-6f ? Vector3.Normalize(n) : Vector3.UnitX; c.way = new Vector3(-c.inward.Z, 0, c.inward.X); c.right = su > 0; Met(i, velocity, dt, ref least); return i;
        }
        void Fell(int k, Vector3 velocity, Vector3 right, Vector3 ahead, float dt)
        {
            circuit.posts.Fell(near[k], velocity); near[k] = near[--solids]; felled = Math.Max(felled, speed); float costs = Posts.Costs(speed); var flat = new Vector3(velocity.X, 0, velocity.Z);
            force -= flat * (spec.mass * costs / dt); Jolt(-Vector3.Normalize(flat), speed * costs, right, ahead, dt);
        }
    }
}
