using System;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Sets sun, sky, air and lamps for all shaders of the world, see Shaders/Apex.hlsl.</summary>
    [ExecuteAlways]
    public sealed class WorldLight : MonoBehaviour
    {
        public GameAssets assets; public Light sun; public Transform skyRing;
        public int Now { get; private set; } = -1;
        public Weather Look => Weather.All[Mathf.Clamp(Now, 0, 4)];
        public float Tunnel;                                      // 0 outside to 1 inside, for the car
        public int startLights = 0;                               // 0 none to 5 all red
        public bool yellow, town;                                  // town: the free city, without floodlights

        Cubemap[] cubes; Vector4[][] rounds; Texture2D lane; Vector4 laneAt; float seconds; int laneW, laneH;

        static int Id(string n) => Shader.PropertyToID(n);
        static readonly int Sun = Id("_ApexSun"), SunWay = Id("_ApexSunWay"), High = Id("_ApexHemiHigh"), Low = Id("_ApexHemiLow"), Round = Id("_ApexRound"), Airs = Id("_ApexAirs"), Water = Id("_ApexWater"), Mood = Id("_ApexMood"), Night = Id("_ApexNight"),
            Bounce = Id("_ApexBounce"), Lane = Id("_ApexLane"), LaneMap = Id("_ApexLaneMap"), Sky = Id("_ApexSky"), DenLamps = Id("_ApexDenLamps"), DenSky = Id("_ApexDenSky"), DenSun = Id("_ApexDenSun"), Clock = Id("_ApexTime"), Grade = Id("_ApexGrade"),
            RoadLight = Id("_ApexRoadLight"), RoadWay = Id("_ApexRoadWay"), Lit = Id("_Lit"), Flag = Id("_Flag"), Street = Id("_Street"), Rooms = Id("_Rooms"), FarHaze = Id("_FarHaze"), Main = Id("_Main"), Leaf = Id("_ApexLeaf"), Bark = Id("_ApexBark"), Bloom = Id("_ApexBloom"), CarNow = Id("_ApexCarNow"), Bones = Id("_ApexBones");
        readonly Vector4[] air = new Vector4[5], grade = new Vector4[4];


        void OnEnable() { if (assets) { Load(); Set(Now < 0 ? 4 : Now); } }

        public void Load()
        {
            if (cubes != null || !assets) return;
            var b = assets.skies.bytes; int n = BitConverter.ToInt32(b, 4), size = BitConverter.ToInt32(b, 8), steps = BitConverter.ToInt32(b, 12), at = 16; cubes = new Cubemap[n]; rounds = new Vector4[n][];
            for (int i = 0; i < n; i++) { rounds[i] = new Vector4[10]; for (int t = 0; t < 10; t++) { rounds[i][t] = new Vector4(BitConverter.ToSingle(b, at), BitConverter.ToSingle(b, at + 4), BitConverter.ToSingle(b, at + 8)); at += 12; } }
            for (int i = 0; i < n; i++)
            {
                var c = new Cubemap(size, TextureFormat.RGB9e5Float, steps) { name = "Sky light " + i, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int m = 0; m < steps; m++) for (int f = 0; f < 6; f++) { int s = size >> m; var part = new uint[s * s]; Buffer.BlockCopy(b, at, part, 0, s * s * 4); at += s * s * 4; c.SetPixelData(part, m, (CubemapFace)f); }
                c.Apply(false, true); cubes[i] = c;
            }
            b = assets.lane.bytes; int w = laneW = BitConverter.ToInt32(b, 4), h = laneH = BitConverter.ToInt32(b, 8); laneAt = new Vector4(BitConverter.ToSingle(b, 12), BitConverter.ToSingle(b, 16), 1f / BitConverter.ToSingle(b, 20), 1f / BitConverter.ToSingle(b, 24));
            lane = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = "Lane", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; var raw = new byte[w * h * 8]; Buffer.BlockCopy(b, 28, raw, 0, raw.Length); lane.LoadRawTextureData(raw); lane.Apply(false, true);
            Plants();
        }

        void Plants()
        {
            var p = PlantData.Read(assets.plants.text); Shader.SetGlobalVectorArray(Leaf, p.leaf); Shader.SetGlobalVectorArray(Bark, p.bark); Shader.SetGlobalVectorArray(Bloom, p.blooms);
        }

        static Vector4 Light(Color c, float power) { c = c.linear; return new Vector4(c.r * power, c.g * power, c.b * power, 0); }

        public static Vector3 WayTo(Vector2 at) { float a = at.x * Mathf.Deg2Rad, e = at.y * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)); }

        public void Set(int w)
        {
            Load(); if (cubes == null) return; Now = w; var l = Look; var way = WayTo(l.sunAt); bool moon = town && w == 1; float floods = town ? 0 : l.floods;
            Shader.SetGlobalVector(Sun, moon ? Light(new Color(.62f, .74f, 1), .42f) : Light(l.sun, l.power)); Shader.SetGlobalVector(Town, town ? new Vector4(1, .70f, .40f, 0) * StreetLamps + new Vector4(0, 0, 0, 1) : Vector4.zero); if (!town) Beam(Vector3.zero, Vector3.forward, 0); Shader.SetGlobalVector(SunWay, way); Shader.SetGlobalVector(High, Light(l.high, l.soft)); Shader.SetGlobalVector(Low, Light(l.low, l.soft));
            Shader.SetGlobalVectorArray(Round, rounds[w]); for (int i = 0; i < 4; i++) air[i] = new Vector4(l.air[i * 3], l.air[i * 3 + 1], l.air[i * 3 + 2]); air[4] = new Vector4(l.air[12], l.air[13]); Shader.SetGlobalVectorArray(Airs, air);
            Shader.SetGlobalVector(Water, l.water); Shader.SetGlobalVector(Mood, new Vector4(l.haze, floods, l.wet, l.lamps)); float dark = Mathf.Clamp01((l.lamps - 1.3f) / 3.2f); Shader.SetGlobalVector(Night, new Vector4(l.lit, l.stand.x, l.stand.y, l.coast)); Shader.SetGlobalVector(Bounce, l.bounce);
            if (town && !nowhere) { nowhere = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true) { hideFlags = HideFlags.DontSave }; nowhere.SetPixel(0, 0, new Color(90, 0, 0, 9000)); nowhere.Apply(false, true); } Shader.SetGlobalVector(Lane, town ? new Vector4(0, 0, 1, 1) : laneAt); Shader.SetGlobalTexture(LaneMap, town ? nowhere : lane); Shader.SetGlobalTexture(Sky, cubes[w]); Shader.SetGlobalVector(DenLamps, l.denLamps); Shader.SetGlobalVector(DenSky, l.denSky); Shader.SetGlobalVector(DenSun, l.denSun);
            grade[0] = new Vector4(l.grade.x, l.grade.y, l.grade.z, 0); grade[1] = l.tintLow; grade[2] = l.tintHigh; grade[3] = new Vector4(l.exposure, .22f + .2f * dark, 0, 0); Shader.SetGlobalVectorArray(Grade, grade);
            if (sun) { sun.transform.rotation = Quaternion.LookRotation(-way); sun.color = l.sun; sun.intensity = 1; sun.shadowStrength = 1; }
            if (assets.sky) assets.sky.SetTexture(Main, assets.skyPictures[w]);
            if (assets.town) { assets.town.SetColor(Street, new Color(1, .64f, .34f) * l.street); assets.town.SetVector(Rooms, new Vector4(l.rooms, l.dull)); }
            if (assets.far) assets.far.SetVector(FarHaze, new Vector4(l.farHaze, l.name == "Rain" ? .3f : 1, l.farLamps));
            foreach (var m in new[] { assets.cityHouse, assets.cityFar }) if (m) m.SetVector(Rooms, new Vector4(l.rooms * 1.15f, l.lit * .8f, l.dull, 0));
            Lamps(); Clocks(0, 0, 0); CarSees(new Vector3(0, 0, 1), 0, 0);
        }

        void Lamps()
        {
            var l = Look; float dark = Mathf.Clamp01((l.lamps - 1.3f) / 3.2f);
            if (!assets.side) return; assets.side.SetVector(Lit, new Vector4(Mathf.Max(.1f, dark * .4f), Mathf.Lerp(.12f, l.lamps * .34f, Mathf.Min(1, dark * 4)), 1.5f - dark * .4f, startLights)); assets.side.SetColor(Flag, yellow ? new Color(1, .72f, .02f) : new Color(.05f, .95f, .22f));
        }
        int shownLights = -1; bool shownYellow; Texture2D nowhere; static readonly int Town = Id("_ApexCity"), BeamAt = Id("_ApexBeamAt"), BeamWay = Id("_ApexBeamWay");
        /// <summary>How bright the street lamps of the city are under this sky, and whether cars have their lamps on.</summary>
        public float StreetLamps => Now == 1 ? 5.2f : Now == 2 ? 1.1f : Now == 0 ? .7f : 0; public bool Dark => Now <= 2 && Now >= 0;
        /// <summary>The headlamps of the player's car.</summary>
        public static void Beam(Vector3 at, Vector3 way, float power) { Shader.SetGlobalVector(BeamAt, new Vector4(at.x, at.y, at.z, power)); Shader.SetGlobalVector(BeamWay, way.normalized); }

        /// <summary>Once for each picture. speed: metres per second of the player.</summary>
        public void Clocks(float dt, float driven, float speed, float smear = 0)
        {
            seconds = (seconds + dt) % 3600; float blur = Mathf.Clamp01((speed - 6) / 26); Shader.SetGlobalVector(Clock, new Vector4(seconds, driven, speed / 84f, blur));
            grade[3].z = smear * Mathf.Clamp01((speed - 25) / 60); Shader.SetGlobalVectorArray(Grade, grade); if (shownLights != startLights || shownYellow != yellow) { shownLights = startLights; shownYellow = yellow; Lamps(); }
        }

        /// <summary>What the paint of the player's car sees: the road below it and the walls beside it.</summary>
        public void CarSees(Vector3 heading, float driven, float inside)
        {
            Tunnel = inside; var l = Look; var s = l.sun.linear; float up = .115f * (1 - .35f * l.wet), flat = Mathf.Max(0, Mathf.Sin(l.sunAt.y * Mathf.Deg2Rad)) * l.power / Mathf.PI, lamps = Mathf.Max(town ? 0 : l.floods, inside * .7f), sky = l.level * (1 - inside * .9f) + lamps * .75f;
            Shader.SetGlobalVector(RoadLight, new Vector4(up * (sky + flat * s.r * (1 - inside)), up * (sky + flat * s.g * (1 - inside)), up * (sky + flat * s.b * (1 - inside)), 1)); Shader.SetGlobalVector(RoadWay, new Vector4(heading.x, heading.z, driven, inside));
        }

        public static void CarLamps(float rear, float heat, float blur, float hall) => Shader.SetGlobalVector(CarNow, new Vector4(rear, heat, blur, hall));
        public static void CarBones(Matrix4x4[] bones) => Shader.SetGlobalMatrixArray(Bones, bones);

        void OnDestroy()
        {
            if (cubes == null) return; foreach (var c in cubes) if (c) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); } if (lane) { if (Application.isPlaying) Destroy(lane); else DestroyImmediate(lane); } cubes = null;
        }
    }
}
