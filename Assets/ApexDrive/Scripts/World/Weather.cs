using UnityEngine;

namespace ApexDrive
{
    /// <summary>The five looks of the world. Light and colour are the ones of the web version, worked out from photographs of skies.</summary>
    public sealed class Weather
    {
        public string name;
        public Vector2 sunAt;                    // degrees to the right of the start straight, and above the horizon
        public Color sun; public float power;    // colour as on the screen, strength
        public Color high, low; public float soft;
        public float exposure, haze, level, floods, wet, lamps;
        public float[] air;                      // see Apex.hlsl
        public Vector3 grade; public Vector3 tintLow, tintHigh;
        public Vector4 water;
        public float lit, rooms, street, dull;   // town at night
        public Vector2 stand; public Vector3 bounce;
        public float coast, farHaze, farLamps;
        public Vector4 denLamps; public Vector3 denSky; public Vector4 denSun;
        public Color smoke;

        static Color Hex(int h) => new Color((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);

        public static readonly Weather[] All =
        {
            new Weather { name = "Golden sunset", sunAt = new Vector2(21, 15), sun = Hex(0xffd0a8), power = 6.2f, high = Hex(0xf6f0e8), low = Hex(0xa08e80), soft = .65f, exposure = 1.2f, haze = .0011f, level = .21f, floods = 0, wet = 0, lamps = 1.4f,
                air = new[] { .491f, .264f, .208f, .004f, -.02f, -.024f, .124f, .014f, -.018f, .627f, .255f, .074f, .225f, .974f }, grade = new Vector3(1.15f, .13f, .32f), tintLow = new Vector3(.98f, .99f, 1.03f), tintHigh = new Vector3(1.02f, 1, .97f), water = new Vector4(.31f, .232f, .205f, .65f),
                lit = .24f, rooms = .9f, street = .02f, dull = 1, stand = new Vector2(.3f, .75f), bounce = new Vector3(.15f, .1f, .06f), coast = .2f, farHaze = .3f, farLamps = .5f,
                denLamps = Vector4.one * .5f, denSky = new Vector3(.62f, .5f, .42f), denSun = new Vector4(2.6f, 1.5f, .72f, .2f), smoke = new Color(.78f, .66f, .56f) },
            new Weather { name = "Night race", sunAt = new Vector2(20, 62), sun = Hex(0xc4d4ff), power = .75f, high = Hex(0xb4c6f4), low = Hex(0x3a414e), soft = .40f, exposure = 1.06f, haze = .0012f, level = .03f, floods = 1, wet = 0, lamps = 4.5f,   // the moon: weak, blue and high, so it lights the road and does not shine on it
                air = new[] { .053f, .073f, .105f, -.013f, -.013f, -.014f, .023f, .023f, .025f, -.008f, -.008f, -.009f, .342f, .94f }, grade = new Vector3(1.18f, .25f, .42f), tintLow = new Vector3(.92f, .98f, 1.08f), tintHigh = new Vector3(1.02f, 1, .98f), water = new Vector4(.034f, .045f, .062f, .55f),
                lit = .56f, rooms = 1.9f, street = .2f, dull = .95f, stand = new Vector2(1, 1.25f), bounce = new Vector3(.012f, .012f, .014f), coast = 1, farHaze = .25f, farLamps = .6f,
                denLamps = Vector4.one * 1.05f, denSky = new Vector3(.03f, .04f, .07f), denSun = new Vector4(0, 0, 0, .3f), smoke = new Color(.5f, .52f, .56f) },
            new Weather { name = "Rain", sunAt = new Vector2(20, 55), sun = Hex(0xe9f1f8), power = .9f, high = Hex(0xdde8f2), low = Hex(0x5a636b), soft = .2f, exposure = 1.1f, haze = .0025f, level = .32f, floods = .35f, wet = 1, lamps = 3.2f,
                air = new[] { .504f, .56f, .629f, .003f, .003f, .004f, .008f, .009f, .01f, .025f, .027f, .031f, .342f, .94f }, grade = new Vector3(1.09f, .19f, .35f), tintLow = new Vector3(.97f, 1, 1.04f), tintHigh = new Vector3(.99f, 1, 1.01f), water = new Vector4(.17f, .2f, .247f, .97f),
                lit = .36f, rooms = .7f, street = .03f, dull = .8f, stand = new Vector2(.34f, .95f), bounce = new Vector3(.05f, .055f, .06f), coast = .22f, farHaze = .6f, farLamps = .4f,
                denLamps = Vector4.one * .62f, denSky = new Vector3(.34f, .38f, .42f), denSun = new Vector4(0, 0, 0, .3f), smoke = new Color(.62f, .65f, .69f) },
            new Weather { name = "Sunrise", sunAt = new Vector2(42, 19), sun = Hex(0xffe0bd), power = 7.4f, high = Hex(0xf4f0f4), low = Hex(0x988f86), soft = .5f, exposure = 1.22f, haze = .0013f, level = .2f, floods = 0, wet = .16f, lamps = 1.2f,
                air = new[] { .493f, .463f, .461f, .252f, .071f, -.033f, .233f, .05f, -.053f, 1.091f, .57f, .215f, .643f, .766f }, grade = new Vector3(1.04f, .11f, .28f), tintLow = new Vector3(.98f, .99f, 1.05f), tintHigh = new Vector3(1.02f, 1, .98f), water = new Vector4(.23f, .215f, .228f, .7f),
                lit = .16f, rooms = .5f, street = .01f, dull = 1, stand = new Vector2(.18f, .7f), bounce = new Vector3(.13f, .1f, .07f), coast = .06f, farHaze = .4f, farLamps = .3f,
                denLamps = Vector4.one * .5f, denSky = new Vector3(.56f, .5f, .46f), denSun = new Vector4(2, 1.35f, .86f, .24f), smoke = new Color(.78f, .74f, .7f) },
            new Weather { name = "Clear day", sunAt = new Vector2(50, 41), sun = Hex(0xfff3e2), power = 6.2f, high = Hex(0xeef3ff), low = Hex(0xa89c8c), soft = .45f, exposure = 1.1f, haze = .0011f, level = .24f, floods = 0, wet = 0, lamps = .2f,
                air = new[] { .451f, .575f, .699f, .05f, .048f, .043f, .005f, -.003f, -.008f, .196f, .208f, .179f, .766f, .643f }, grade = new Vector3(1.21f, .2f, .3f), tintLow = new Vector3(.97f, .99f, 1.05f), tintHigh = new Vector3(1.01f, 1, .99f), water = new Vector4(.128f, .193f, .283f, .42f),
                lit = 0, rooms = 0, street = 0, dull = 1, stand = new Vector2(0, .5f), bounce = new Vector3(.15f, .14f, .12f), coast = 0, farHaze = .2f, farLamps = 0,
                denLamps = Vector4.one * .4f, denSky = new Vector3(.62f, .7f, .82f), denSun = new Vector4(3.1f, 2.8f, 2.35f, .33f), smoke = new Color(.86f, .87f, .9f) },
        };

        /// <summary>A look between two others, t from 0 to 1, written into this one. The sun goes down behind the horizon before the moon takes over, and the other way round.</summary>
        public void Mix(Weather a, Weather b, float t)
        {
            bool night = a.lamps > 4 || b.lamps > 4, falls = b.lamps > 4; name = t < .5f ? a.name : b.name;
            // By night a little light more or less is seen at once, by day it is not: so the change is quick while it is bright and slow while it is dark.
            float w = night ? falls ? 1 - (1 - t) * (1 - t) : t * t : t; float L(float x, float y) => x + (y - x) * w; Vector3 L3(Vector3 x, Vector3 y) => x + (y - x) * w; Vector4 L4(Vector4 x, Vector4 y) => x + (y - x) * w; float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
            if (night)
            {
                // One light in the sky at a time. turn: when the one is gone and the other begins.
                float turn = falls ? .55f : .45f; bool first = t < turn; var o = first ? a : b; float much = first ? 1 - Ease(t / turn) : Ease((t - turn) / (1 - turn)); bool moon = o.lamps > 4; sunAt = new Vector2(o.sunAt.x, moon ? o.sunAt.y : Mathf.Lerp(5, o.sunAt.y, much)); sun = moon ? o.sun : Color.Lerp(new Color(1, .55f, .30f), o.sun, much); power = o.power * much;
            }
            else { sunAt = new Vector2(Mathf.LerpAngle(a.sunAt.x, b.sunAt.x, t), Mathf.Lerp(a.sunAt.y, b.sunAt.y, t)); sun = Color.Lerp(a.sun, b.sun, t); power = Mathf.Lerp(a.power, b.power, t); }
            high = Color.Lerp(a.high, b.high, w); low = Color.Lerp(a.low, b.low, w); soft = L(a.soft, b.soft); exposure = L(a.exposure, b.exposure); haze = L(a.haze, b.haze); level = L(a.level, b.level); floods = L(a.floods, b.floods); wet = L(a.wet, b.wet); lamps = L(a.lamps, b.lamps); air ??= new float[14]; for (int i = 0; i < 14; i++) air[i] = L(a.air[i], b.air[i]);
            grade = L3(a.grade, b.grade); tintLow = L3(a.tintLow, b.tintLow); tintHigh = L3(a.tintHigh, b.tintHigh); water = L4(a.water, b.water); lit = L(a.lit, b.lit); rooms = L(a.rooms, b.rooms); street = L(a.street, b.street); dull = L(a.dull, b.dull); stand = Vector2.LerpUnclamped(a.stand, b.stand, w); bounce = L3(a.bounce, b.bounce); coast = L(a.coast, b.coast); farHaze = L(a.farHaze, b.farHaze); farLamps = L(a.farLamps, b.farLamps);
            denLamps = L4(a.denLamps, b.denLamps); denSky = L3(a.denSky, b.denSky); denSun = L4(a.denSun, b.denSun); smoke = Color.Lerp(a.smoke, b.smoke, w); share = w;
        }
        /// <summary>How much of the second look is in a mixed one.</summary>
        public float share;
        /// <summary>How wet the road is for the tyres: none, damp or full.</summary>
        public float Grip => Mathf.Lerp(wet * .4f, 1, Mathf.InverseLerp(.35f, .7f, wet));

        /// <summary>In the order in which the menu shows them: day, sunset, sunrise, night, rain.</summary>
        public static readonly int[] Order = { 4, 0, 3, 1, 2 };
    }
}
