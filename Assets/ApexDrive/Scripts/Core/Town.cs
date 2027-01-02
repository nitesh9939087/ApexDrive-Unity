using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>Somebody who looks at the streets: where he is and which way he looks. fresh: he has just come here and sees nothing yet.</summary>
    public struct Viewer { public Vector3 place, ahead; public int fresh; }

    /// <summary>
    /// The same streets for many people at once. The server of the open world runs one town for everybody in it: cars live where somebody is who could see them,
    /// and nowhere else. On a phone that is in such a world the cars are led by the server and only shown, see Net/TownWire.cs.
    /// </summary>
    public sealed partial class Streets
    {
        /// <summary>So many cars the whole world has at most, and so many of them one person has round himself.</summary>
        public const int TownCars = 90, TownRound = 18;
        /// <summary>The cars come from outside and nobody steps them here: the people still walk, and wait for them.</summary>
        public bool led;
        /// <summary>The time of the traffic lights, in seconds: that of the server, for everybody in a world.</summary>
        public double clock;
        /// <summary>A town with more cars than one phone has, for a world with many people.</summary>
        public Streets(OpenMap map, int seed, int most) : this(map, seed) { cars = new Mover[most]; plans = new Plan[most]; for (int i = 0; i < most; i++) { cars[i] = new Mover { number = i }; plans[i] = new Plan(); } }
        /// <summary>From now on the cars come from outside, or are the own ones again. Those of before go.</summary>
        public void Lead(bool on) { if (led == on) return; for (int i = 0; i < cars.Length; i++) if (cars[i].on) Gone(i); led = on; }
        List<Viewer> viewers; readonly List<int> roundMe = new List<int>(); Vector3[] slip; float[] whirl;

        /// <summary>One step of a town with many people in it.</summary>
        public void Step(List<Viewer> eyes, float dt)
        {
            time += dt; beat++; hoot = null; viewers = eyes;
            if (eyes.Count == 0) { for (int i = 0; i < cars.Length; i++) if (cars[i].on) Gone(i); return; }
            if (beat % 8 == 0 || roundMe.Count != eyes.Count) Count(eyes);
            // Who has just come or was carried to another place finds its streets full of life: his screen is still dark. Else cars come from afar.
            for (int k = 0; k < eyes.Count; k++)
            {
                var e = eyes[k]; if (e.fresh <= 0) continue;
                int near = Near(e.place), most = Round(eyes, k); for (int i = 0; i < 250 && near < most; i++) { int had = born; Hire(e.place, e.ahead, 45); if (born != had) near++; }
                roundMe.Clear();
            }
            for (int i = 0; i < 14 && roundMe.Count == eyes.Count; i++)
            {
                // Of two people the one who has fewer cars round himself.
                int a = dice.Of(eyes.Count), b = dice.Of(eyes.Count), k = roundMe[b] < roundMe[a] ? b : a;
                if (roundMe[k] < Round(eyes, k)) { int had = born; Hire(eyes[k].place, eyes[k].ahead, 150); if (born != had) roundMe[k]++; }
            }
            for (int i = 0; i < cars.Length; i++)
            {
                var m = cars[i]; if (!m.on) continue; float least = Nearest(m.place);
                if (least > (Sight + 50) * (Sight + 50) || plans[i].patience > 14 && least > 70 * 70 || plans[i].patience > 45 && least > 25 * 25) { Gone(i); continue; }
                if (m.loose) Slide(i, dt);
                Drive(i, dt);
            }
        }

        /// <summary>Where many people are together, their own cars fill the streets too.</summary>
        static int Round(List<Viewer> eyes, int k)
        {
            int near = 0; var p = eyes[k].place; foreach (var o in eyes) { float dx = o.place.X - p.X, dz = o.place.Z - p.Z; if (dx * dx + dz * dz < 120 * 120) near++; }
            return Math.Max(12, TownRound - (near - 1) / 4);
        }
        void Count(List<Viewer> eyes)
        {
            roundMe.Clear(); for (int k = 0; k < eyes.Count; k++) roundMe.Add(Near(eyes[k].place));
        }
        int Near(Vector3 p) { int n = 0; foreach (var c in cars) { if (!c.on) continue; float dx = c.place.X - p.X, dz = c.place.Z - p.Z; if (dx * dx + dz * dz < 260 * 260) n++; } return n; }
        float Nearest(Vector3 p) { float least = 1e12f; foreach (var e in viewers) { float dx = e.place.X - p.X, dz = e.place.Z - p.Z, d = dx * dx + dz * dz; if (d < least) least = d; } return least; }

        // Would somebody else than the one it is made for see it come into being?
        bool Watched(Vector3 at, Vector3 mine)
        {
            foreach (var e in viewers)
            {
                if (e.fresh > 0 || e.place == mine) continue; float dx = at.X - e.place.X, dz = at.Z - e.place.Z, d = MathF.Sqrt(dx * dx + dz * dz);
                if (d < 130 || d < 230 && (dx * e.ahead.X + dz * e.ahead.Z) / d > .2f) return true;
            }
            return false;
        }

        // --- Cars that somebody has hit: on a phone the physics moves them, here a few lines do -----------------------------
        /// <summary>Somebody has run into this car: from now on it slides with this speed, turns with this spin (radians a second), and finds back to its lane when it stands.</summary>
        public void Hit(int i, Vector3 speed, float spin)
        {
            slip ??= new Vector3[cars.Length]; whirl ??= new float[cars.Length]; var m = cars[i]; speed.Y = 0; slip[i] = speed; whirl[i] = Math.Clamp(spin, -6, 6);
            m.loose = true; m.looseFor = Math.Max(m.looseFor, 1.1f + Math.Min(1.5f, speed.Length() * .12f)); m.speed = 0; m.brake = 1;
        }
        /// <summary>How fast a loose car slides.</summary>
        public Vector3 Slip(int i) => slip != null && cars[i].loose ? slip[i] : default;
        void Slide(int i, float dt)
        {
            if (slip == null) return; var m = cars[i]; var v = slip[i]; float k = MathF.Exp(-2.6f * dt); if (v.LengthSquared() > .01f)
            {
                var to = m.place + v * dt; if (Wall(to)) { slip[i] = v = default; whirl[i] *= .3f; }
                else { m.roll += (v.X * m.ahead.X + v.Z * m.ahead.Z) * dt / m.ride.radius; to.Y = map.Height(to.X, to.Z, to.Y + 1); m.place = to; }
            }
            float a = whirl[i] * dt, c = MathF.Cos(a), s = MathF.Sin(a); if (Math.Abs(a) > 1e-4f) m.ahead = Vector3.Normalize(new Vector3(m.ahead.X * c + m.ahead.Z * s, 0, m.ahead.Z * c - m.ahead.X * s));
            slip[i] = v * k; whirl[i] *= k;
        }
    }
}
