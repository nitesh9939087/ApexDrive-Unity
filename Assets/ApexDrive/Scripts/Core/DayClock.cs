using System;
using System.Threading.Tasks;

namespace ApexDrive
{
    /// <summary>
    /// The day of the open world for who is alone there: 24 minutes long, so an hour is a minute. Morning, day, evening and night follow each other, and each goes over into the next
    /// for a minute and a half. On every third day it rains around noon. A plain function of the time. The numbers of the skies are those of the menu: 0 day, 1 sunset, 2 sunrise, 3 night, 4 rain.
    /// </summary>
    public static class DayClock
    {
        public const double Hour = 60, Day = 24 * Hour; public const int Clear = 0, Sunset = 1, Sunrise = 2, Night = 3, Rain = 4;
        // At this hour the sky is the new one; the change began so many hours before.
        static readonly (float at, float takes, int sky)[] plain = { (6, 1.5f, Sunrise), (9, 1.5f, Clear), (18.5f, 1.5f, Sunset), (21, 1.5f, Night) };
        static readonly (float at, float takes, int sky)[] wet = { (6, 1.5f, Sunrise), (9, 1.5f, Clear), (12, .8f, Rain), (14.5f, .8f, Clear), (18.5f, 1.5f, Sunset), (21, 1.5f, Night) };

        /// <summary>What the clock shows, 0 to 24.</summary>
        public static float HourOf(double seconds) => (float)((seconds % Day + Day) % Day / Hour);
        /// <summary>The sky that goes and the one that comes, and how far the change is, 0 to 1. At 1 only the new one is there.</summary>
        public static void At(double seconds, out int from, out int to, out float t)
        {
            long day = (long)Math.Floor(seconds / Day); float h = HourOf(seconds); var keys = day % 3 == 2 ? wet : plain; from = Night; to = Night; t = 1; foreach (var k in keys) { if (h < k.at - k.takes) return; from = to; to = k.sky; t = Math.Min(1, (h - k.at + k.takes) / k.takes); if (t < 1) return; }
        }

        // --- Mixing two pictures of the sky light -----------------------------------------------------------------------------
        /// <summary>Two colours of the form RGB9E5 (three numbers of nine bits and one exponent), mixed: 0 the first, 1 the second.</summary>
        public static uint Mix(uint a, uint b, float t)
        {
            float ka = Step[a >> 27] * (1 - t), kb = Step[b >> 27] * t, r = (a & 511) * ka + (b & 511) * kb, g = (a >> 9 & 511) * ka + (b >> 9 & 511) * kb, c = (a >> 18 & 511) * ka + (b >> 18 & 511) * kb, most = Math.Max(r, Math.Max(g, c)); if (most < 1e-9f) return 0;
            // The exponent of the stronger of both is enough, and often one less is enough too: then the numbers are finer.
            int e = (int)Math.Max(a >> 27, b >> 27); while (e > 0 && most / Step[e - 1] < 511) e--; while (e < 31 && most / Step[e] > 511.4f) e++; float k = 1 / Step[e]; return Math.Min(511u, (uint)(r * k + .5f)) | Math.Min(511u, (uint)(g * k + .5f)) << 9 | Math.Min(511u, (uint)(c * k + .5f)) << 18 | (uint)e << 27;
        }
        static readonly float[] Step = Steps(); static float[] Steps() { var s = new float[32]; for (int i = 0; i < 32; i++) s[i] = (float)Math.Pow(2, i - 15 - 9); return s; }
        public static void Mix(uint[] a, uint[] b, float t, uint[] to) { for (int i = 0; i < to.Length; i++) to[i] = Mix(a[i], b[i], t); }
    }
}
