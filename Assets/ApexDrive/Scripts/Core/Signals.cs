using System;
using System.Collections.Generic;
using System.Numerics;

namespace ApexDrive
{
    /// <summary>What a traffic light shows. Ready: red and yellow together, green comes at once.</summary>
    public enum Lamp : byte { Green, Yellow, Red, Ready }

    /// <summary>
    /// The traffic lights of the town. What they show is a plain function of the time and of the number of the crossing, so all phones and the server agree without a word:
    /// online the time is that of the server, alone it is that of the streets (Streets.clock). Seconds everywhere.
    /// </summary>
    public sealed class Signals
    {
        /// <summary>One way into a crossing. end: 1 where the rows of the road are greater than that of the crossing; into: the way of those who come in by it.</summary>
        public struct Arm { public int road, end, plate; public Vector3 line, into, post; }
        public sealed class Crossing
        {
            public int number, joint, a, b; public float x, z, halfA, halfB; public readonly List<Arm> arms = new List<Arm>();
            /// <summary>Metres from the middle of the crossing to the stop line of this road.</summary>
            public float Line(int road) => (road == a ? halfB : halfA) + Before;
        }
        /// <summary>From the edge of the other road to the stop line: the bars for people lie between both.</summary>
        public const float Before = 6.9f;
        public const float Green = 17, Yellow = 2.5f, Clear = 2.5f, ReadyFor = 1, Half = Green + Yellow + Clear, Round = Half * 2;
        /// <summary>Somebody on foot needs so many seconds to get over a street.</summary>
        public const float Walk = 7.5f;

        public readonly OpenMap map; public readonly List<Crossing> all = new List<Crossing>(); readonly Crossing[] of;
        static readonly (string, string)[] Where = { ("main", "oak"), ("main", "lime"), ("lime", "elm"), ("lime", "king"), ("rose", "elm"), ("rose", "king"), ("rose", "park"), ("lime", "park") };

        public Signals(OpenMap map)
        {
            this.map = map; of = new Crossing[map.joints.Count]; foreach (var (p, q) in Where) for (int i = 0; i < map.joints.Count; i++)
            {
                var j = map.joints[i]; var a = map.roads[j.a]; var b = map.roads[j.b]; if (!(a.name == p && b.name == q || a.name == q && b.name == p)) continue;
                var c = new Crossing { number = all.Count, joint = i, a = j.a, b = j.b, x = j.x, z = j.z, halfA = a.half, halfB = b.half }; Arms(c, a, j.rowA, b); Arms(c, b, j.rowB, a); all.Add(c); of[i] = c; break;
            }
        }
        void Arms(Crossing c, OpenMap.Road r, int row, OpenMap.Road o)
        {
            for (int end = -1; end < 2; end += 2)
            {
                if (row + end * 10 < 0 || row + end * 10 >= r.n) continue; float far = o.half + Before; int i = row + end * (int)MathF.Round(far / 2); var into = r.Ahead(i) * -end; int side = -end;             // who comes in from the greater rows drives against them, so his right is the left of the road
                Vector3 At(float x) { float q = row + end * far / 2; int k = (int)MathF.Floor(q); return Vector3.Lerp(r.At(k, x), r.At(k + 1, x), q - k); } var post = At(side * (r.half + 1.05f)); post.Y = map.Height(post.X, post.Z, post.Y + 1);
                c.arms.Add(new Arm { road = r.number, end = end, into = into, line = At(side * 2.05f), post = post, plate = Fittings.Plate(o.name) });
            }
        }
        /// <summary>The lights of this joint of OpenMap.joints, or null.</summary>
        public Crossing At(int joint) => joint >= 0 && joint < of.Length ? of[joint] : null;

        // --- What they show ------------------------------------------------------------------------------------------------
        // Where in its round a road of a crossing is: 0 when its green begins. Crossings one after the other are a few seconds later, so a car at 45 km/h finds the next one green.
        static double Beat(Crossing c, int road, double time) { double t = time - c.number * 9.0 - (road == c.a ? 0 : Half); return t - Math.Floor(t / Round) * Round; }
        public static Lamp Look(Crossing c, int road, double time) { double t = Beat(c, road, time); return t < Green ? Lamp.Green : t < Green + Yellow ? Lamp.Yellow : t < Round - ReadyFor ? Lamp.Red : Lamp.Ready; }
        /// <summary>So many seconds since this road got its green, and until it gets it again (0 while it has it).</summary>
        public static float Since(Crossing c, int road, double time) => (float)Beat(c, road, time); public static float Until(Crossing c, int road, double time) { double t = Beat(c, road, time); return t < Green ? 0 : (float)(Round - t); }
        /// <summary>May somebody on foot begin to cross this road now?</summary>
        public static bool Walks(Crossing c, int road, double time) { double t = Beat(c, road, time); return t > Green + Yellow + .8f && t < Round - Walk; }

        // --- For the police and for the screen ------------------------------------------------------------------------------
        /// <summary>The arm that somebody here drives into, and how many metres it is to its stop line (below zero: he is over it). False: there is none within reach.</summary>
        public bool Coming(Vector3 place, Vector3 ahead, float reach, out Crossing c, out Arm arm, out float line)
        {
            foreach (var q in all)
            {
                float dx = q.x - place.X, dz = q.z - place.Z; if (dx * dx + dz * dz > (reach + 16) * (reach + 16)) continue; foreach (var a in q.arms)
                {
                    if (a.into.X * ahead.X + a.into.Z * ahead.Z < .6f) continue; float f = (a.line.X - place.X) * a.into.X + (a.line.Z - place.Z) * a.into.Z, s = (place.X - a.line.X) * a.into.Z - (place.Z - a.line.Z) * a.into.X; if (f > reach || f < -Before - 4 || s > 3.6f || s < -6.6f) continue; c = q; arm = a; line = f; return true;
                }
            }
            c = null; arm = default; line = 0; return false;
        }
        /// <summary>Does somebody at this place, who looks that way, have a red light before him?</summary>
        public bool RedFor(Vector3 place, Vector3 ahead, double time) => Coming(place, ahead, 60, out var c, out var arm, out float line) && line > 0 && Look(c, arm.road, time) >= Lamp.Red;
        /// <summary>Has somebody driven over a stop line at red between these two places? The first half second of red does not count.</summary>
        public bool CrossedRed(Vector3 before, Vector3 after, Vector3 ahead, double time)
        {
            var go = after - before; if (go.X * go.X + go.Z * go.Z > 400) return false; if (!Coming(after, ahead, .01f, out var c, out var arm, out float line) || line > 0) return false;
            float was = (arm.line.X - before.X) * arm.into.X + (arm.line.Z - before.Z) * arm.into.Z; if (was <= 0) return false; double t = Beat(c, arm.road, time); return t > Green + Yellow + .5 && t < Round - ReadyFor;
        }

        // --- Where its lamps are, for the picture --------------------------------------------------------------------------------
        /// <summary>One box with three lamps: the middle of its front, the way it looks. Two at each arm: over the lane, and lower at the post.</summary>
        public struct Head { public Crossing crossing; public int road; public Vector3 at, face; public float size; }
        public List<Head> Heads()
        {
            var l = new List<Head>(); foreach (var c in all) foreach (var a in c.arms) { Places(a, out var high, out var low, out float one, out float two); l.Add(new Head { crossing = c, road = a.road, at = high, face = -a.into, size = one }); l.Add(new Head { crossing = c, road = a.road, at = low, face = -a.into, size = two }); } return l;
        }
        /// <summary>The fronts of both boxes of an arm. Stretch builds the boxes round them.</summary>
        public static void Places(in Arm a, out Vector3 high, out Vector3 low, out float one, out float two)
        {
            var right = new Vector3(a.into.Z, 0, -a.into.X); one = .34f; two = .24f; high = a.post - right * 3.15f + new Vector3(0, 5.35f, 0) - a.into * .2f; low = a.post + new Vector3(0, 2.75f, 0) - a.into * .22f;
        }
    }
}
