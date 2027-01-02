using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;

namespace ApexDrive
{
    /// <summary>What somebody does with his body. The numbers are those of the file and go over the net: new ones come at the end.</summary>
    public enum Act : byte { Idle, Walk, Jog, Sprint, Jump, Fall, Land, Drive, Sit, Talk, Use, Pick, Fix, Dance, Push, Swim, Float }

    /// <summary>
    /// The people of the open world as they come from Tools/people/people.py: 22 bones, two bodies, the movements of each and nine persons with their clothes.
    /// Here are only the numbers; World/Human.cs shows them. Every person of one kind shares everything but the pose.
    /// </summary>
    public sealed class Folk
    {
        public const int Bones = 22; public const int Hips = 0, Spine = 2, Head = 5, LeftHand = 9, RightHand = 13, LeftFoot = 16, RightFoot = 20;
        public sealed class Clip { public string name; public int frames; public bool loops; public float pace; public Vector3[] hips; public Quaternion[] turns; public float Long => frames / 30f; }
        /// <summary>One person in two steps of detail. joints: where each bone begins while he stands with his arms out.</summary>
        public sealed class Person { public string name; public int body; public Vector3[] joints; public Shape fine, coarse; public float high; }
        public sealed class Shape { public Vector3[] at, n; public Vector2[] uv; public byte[] bones, weights; public int[] faces; }
        public readonly sbyte[] parent = new sbyte[Bones]; public readonly Clip[][] clips = new Clip[2][]; public readonly List<Person> people = new List<Person>();

        public Folk(byte[] file)
        {
            var r = new BinaryReader(new MemoryStream(file)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "APPL") throw new ArgumentException("no people"); int bones = r.ReadByte(), many = r.ReadByte(), count = r.ReadByte(); if (bones != Bones) throw new ArgumentException("other bones"); string S() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); for (int i = 0; i < Bones; i++) parent[i] = r.ReadSByte();
            for (int s = 0; s < 2; s++)
            {
                clips[s] = new Clip[many]; for (int k = 0; k < many; k++)
                {
                    var c = clips[s][k] = new Clip { name = S(), frames = r.ReadUInt16(), loops = r.ReadByte() == 1, pace = r.ReadSingle() }; c.hips = new Vector3[c.frames]; c.turns = new Quaternion[c.frames * Bones]; for (int f = 0; f < c.frames; f++) { c.hips[f] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 8192f; for (int b = 0; b < Bones; b++) c.turns[f * Bones + b] = Quaternion.Normalize(new Quaternion(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16())); }
                }
            }
            for (int i = 0; i < count; i++)
            {
                var p = new Person { name = S(), body = r.ReadByte(), joints = new Vector3[Bones] }; for (int b = 0; b < Bones; b++) p.joints[b] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int l = 0; l < 2; l++)
                {
                    int nv = r.ReadUInt16(), nt = r.ReadUInt16(); var o = new Shape { at = new Vector3[nv], n = new Vector3[nv], uv = new Vector2[nv], bones = new byte[nv * 4], weights = new byte[nv * 4], faces = new int[nt * 3] };
                    for (int v = 0; v < nv; v++) { o.at[v] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) / 1e4f; o.n[v] = Vector3.Normalize(new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte())); o.uv[v] = new Vector2(r.ReadUInt16(), r.ReadUInt16()) / 65535f; r.Read(o.bones, v * 4, 4); r.Read(o.weights, v * 4, 4); p.high = Math.Max(p.high, o.at[v].Y); }
                    for (int k = 0; k < o.faces.Length; k++) o.faces[k] = r.ReadUInt16(); if (l == 0) p.fine = o; else p.coarse = o;
                }
                people.Add(p);
            }
        }
        public Clip Of(int body, Act a) => clips[body][(int)a];
    }

    /// <summary>The pose of one person: a movement that runs, and the one before that fades out of it.</summary>
    public sealed class Mime
    {
        readonly Folk folk; readonly int body; public Act act { get; private set; } = Act.Idle; public float at { get; private set; } float fade, fadeLong; public readonly Quaternion[] turns = new Quaternion[Folk.Bones]; public Vector3 hips; readonly Quaternion[] old = new Quaternion[Folk.Bones]; Vector3 oldHips; bool begun;
        public Mime(Folk folk, int body, float from = 0) { this.folk = folk; this.body = body; at = from; }
        Folk.Clip clip => folk.Of(body, act);
        /// <summary>The movement has come to its end. One that goes round never does.</summary>
        public bool Over => !clip.loops && at >= clip.Long - .034f;
        public float Share => at / clip.Long;
        /// <summary>From now on this movement. again: from its beginning, also when it runs already.</summary>
        public void Play(Act a, float soft = .22f, bool again = false)
        {
            if (a == act && !again) return; bool steps = Steps(a) && Steps(act); float share = Share; if (begun) { Array.Copy(turns, old, turns.Length); oldHips = hips; fade = fadeLong = Math.Max(.01f, soft); } act = a; at = steps ? share * clip.Long : 0;
        }
        // From one way of walking into another the feet keep their step.
        static bool Steps(Act a) => a == Act.Walk || a == Act.Jog || a == Act.Sprint;
        /// <summary>speed: metres a second over the ground, for walking; else the movement runs as it was made, times pace.</summary>
        public void Step(float dt, float speed = -1, float pace = 1)
        {
            var c = clip; at += dt * (speed >= 0 && c.pace > .1f ? Math.Clamp(speed / c.pace, .3f, 1.6f) : pace); if (c.loops) at %= c.Long; else at = Math.Min(at, c.Long - .033f); if (at < 0) at += c.Long; float f = at * 30; int a = Math.Min((int)f, c.frames - 1), b = a + 1 >= c.frames ? c.loops ? 0 : a : a + 1; float k = Math.Clamp(f - a, 0, 1);
            hips = Vector3.Lerp(c.hips[a], c.hips[b], k); for (int i = 0; i < Folk.Bones; i++) turns[i] = Mix(c.turns[a * Folk.Bones + i], c.turns[b * Folk.Bones + i], k);
            if (fade > 0 && begun) { fade -= dt; float o = Math.Clamp(fade / fadeLong, 0, 1); o = o * o * (3 - 2 * o); hips = Vector3.Lerp(hips, oldHips, o); for (int i = 0; i < Folk.Bones; i++) turns[i] = Mix(turns[i], old[i], o); } begun = true;
        }
        // The short way between two turns; nobody sees the difference to a true slerp at 30 pictures a second.
        static Quaternion Mix(in Quaternion a, in Quaternion b, float k) { float s = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0 ? -k : k, r = 1 - k; var q = new Quaternion(a.X * r + b.X * s, a.Y * r + b.Y * s, a.Z * r + b.Z * s, a.W * r + b.W * s); float l = 1 / MathF.Sqrt(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W); return new Quaternion(q.X * l, q.Y * l, q.Z * l, q.W * l); }
    }
}
