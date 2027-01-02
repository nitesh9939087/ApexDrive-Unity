using System;
using System.Threading.Tasks;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Sets sun, sky, air and lamps for all shaders of the world, see Shaders/Apex.hlsl.</summary>
    [ExecuteAlways]
    public sealed class WorldLight : MonoBehaviour
    {
        public GameAssets assets; public Light sun; public Transform skyRing;
        public int Now { get; private set; } = -1;
        public Weather Look => mixing ? mixed : Weather.All[Mathf.Clamp(Now, 0, 4)];
        public float Tunnel;                                      // 0 outside to 1 inside, for the car
        public int startLights = 0;                               // 0 none to 5 all red
        public bool yellow;

        Cubemap[] cubes; Vector4[][] rounds; Texture2D[] lanes; Vector4[] lanesAt; float seconds; int track;

        static int Id(string n) => Shader.PropertyToID(n);
        static readonly int Sun = Id("_ApexSun"), SunWay = Id("_ApexSunWay"), High = Id("_ApexHemiHigh"), Low = Id("_ApexHemiLow"), Round = Id("_ApexRound"), Airs = Id("_ApexAirs"), Water = Id("_ApexWater"), Mood = Id("_ApexMood"), Night = Id("_ApexNight"),
            Bounce = Id("_ApexBounce"), Lane = Id("_ApexLane"), LaneMap = Id("_ApexLaneMap"), Sky = Id("_ApexSky"), DenLamps = Id("_ApexDenLamps"), DenSky = Id("_ApexDenSky"), DenSun = Id("_ApexDenSun"), Clock = Id("_ApexTime"), Grade = Id("_ApexGrade"),
            RoadLight = Id("_ApexRoadLight"), RoadWay = Id("_ApexRoadWay"), Lit = Id("_Lit"), Flag = Id("_Flag"), Street = Id("_Street"), Rooms = Id("_Rooms"), FarHaze = Id("_FarHaze"), Main = Id("_Main"), Next = Id("_Next"), MixId = Id("_Mix"), Leaf = Id("_ApexLeaf"), Bark = Id("_ApexBark"), Bloom = Id("_ApexBloom"), CarNow = Id("_ApexCarNow"), Around = Id("_ApexAround"), AroundAt = Id("_ApexAroundAt"), AroundLight = Id("_ApexAroundLight"), Bones = Id("_ApexBones"), BeamAt = Id("_ApexBeam"), Beams = Id("_ApexBeams");
        readonly Vector4[] air = new Vector4[5], grade = new Vector4[4];


        void OnEnable() { if (assets) { Load(); Set(Now < 0 ? 4 : Now); } }

        public void Load()
        {
            if (cubes != null || !assets) return;
            var b = assets.skies.bytes; int n = BitConverter.ToInt32(b, 4), size = BitConverter.ToInt32(b, 8), steps = BitConverter.ToInt32(b, 12), at = 16; cubes = new Cubemap[n]; rounds = new Vector4[n][]; raw = new uint[n][]; cubeSize = size; cubeSteps = steps; int all = 0; for (int m = 0; m < steps; m++) all += 6 * (size >> m) * (size >> m);
            for (int i = 0; i < n; i++) { rounds[i] = new Vector4[10]; for (int t = 0; t < 10; t++) { rounds[i][t] = new Vector4(BitConverter.ToSingle(b, at), BitConverter.ToSingle(b, at + 4), BitConverter.ToSingle(b, at + 8)); at += 12; } }
            for (int i = 0; i < n; i++)
            {
                var c = new Cubemap(size, TextureFormat.RGB9e5Float, steps) { name = "Sky light " + i, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                var whole = raw[i] = new uint[all]; int into = 0; for (int m = 0; m < steps; m++) for (int f = 0; f < 6; f++) { int s = size >> m; var part = new uint[s * s]; Buffer.BlockCopy(b, at, part, 0, s * s * 4); at += s * s * 4; c.SetPixelData(part, m, (CubemapFace)f); Buffer.BlockCopy(part, 0, whole, (into * 4), s * s * 4); into += s * s; }
                c.Apply(false, true); cubes[i] = c;
            }
            lanes = new Texture2D[assets.tracks.Length]; lanesAt = new Vector4[lanes.Length]; Show(track);
        }

        /// <summary>What a road that is no circuit brings itself, see EndlessWorld.cs: the map of its lanes, more haze, and how much daylight comes into its tunnels.</summary>
        public sealed class Own { public Texture2D lane; public Vector4 at; public float haze = 1, denSky = 1; }
        Own own;

        /// <summary>The map of the road and the colours of the plants of this circuit, see Tracks.cs. mine: a road of its own, which borrows only the plants.</summary>
        public void Show(int to, Own mine = null)
        {
            track = to; own = mine; if (lanes == null) return;
            if (!lanes[track])
            {
                var b = assets.tracks[track].lane.bytes; int w = BitConverter.ToInt32(b, 4), h = BitConverter.ToInt32(b, 8); lanesAt[track] = new Vector4(BitConverter.ToSingle(b, 12), BitConverter.ToSingle(b, 16), 1f / BitConverter.ToSingle(b, 20), 1f / BitConverter.ToSingle(b, 24));
                var lane = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = "Lane " + track, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; var raw = new byte[w * h * 8]; Buffer.BlockCopy(b, 28, raw, 0, raw.Length); lane.LoadRawTextureData(raw); lane.Apply(false, true); lanes[track] = lane;
            }
            Road(); if (assets.tracks[track].around) Shader.SetGlobalTexture(Around, assets.tracks[track].around); var p = PlantData.Read(assets.tracks[track].plants.text); Shader.SetGlobalVectorArray(Leaf, p.leaf); Shader.SetGlobalVectorArray(Bark, p.bark); Shader.SetGlobalVectorArray(Bloom, p.blooms); if (Now >= 0) Set(Now);
        }

        void Road() { Shader.SetGlobalVector(Lane, own != null ? own.at : lanesAt[track]); Shader.SetGlobalTexture(LaneMap, own != null ? own.lane : lanes[track]); }

        static Vector4 Light(Color c, float power) { c = c.linear; return new Vector4(c.r * power, c.g * power, c.b * power, 0); }

        public static Vector3 WayTo(Vector2 at) { float a = at.x * Mathf.Deg2Rad, e = at.y * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)); }

        public void Set(int w)
        {
            Load(); if (cubes == null) return; Now = w; mixing = false; var l = Look; Shader.SetGlobalVectorArray(Round, rounds[w]); Shader.SetGlobalTexture(Sky, cubes[w]); if (assets.sky) { assets.sky.SetTexture(Main, assets.skyPictures[w]); assets.sky.SetFloat(MixId, 0); }
            Pour(l); CarSees(new Vector3(0, 0, 1), 0, 0); Along(Vector3.zero, new Vector3(0, 0, 1), 0, 4000);
        }

        // --- From one look into another ---------------------------------------------------------------------------------------
        // The light of the sky lies in a small cube picture. Two of them in every shader would cost too much, so now and then another thread mixes a new one.
        readonly Weather mixed = new Weather(); bool mixing; uint[][] raw; uint[] blend; int cubeSize, cubeSteps, pictureA = -1, pictureB = -1, cubeA = -1, cubeB = -1; float cubeAt = -1, blendAt; Cubemap between; Task blending; readonly Vector4[] round = new Vector4[10];

        /// <summary>The world between two looks (numbers of Weather.All): t 0 the first, 1 the second. Call it again as t goes on; where nothing changes it costs nothing.</summary>
        public void Between(int a, int b, float t)
        {
            if (t <= 0 || a == b) { if (mixing || Now != a) Set(a); return; } if (t >= 1) { if (mixing || Now != b) Set(b); return; } Load(); if (cubes == null) return; bool fresh = !mixing || pictureA != a || pictureB != b; mixing = true; Now = t < .5f ? a : b; mixed.Mix(Weather.All[a], Weather.All[b], t); float w = mixed.share;
            for (int i = 0; i < 10; i++) round[i] = Vector4.LerpUnclamped(rounds[a][i], rounds[b][i], w); Shader.SetGlobalVectorArray(Round, round);
            if (assets.sky) { if (fresh) { assets.sky.SetTexture(Main, assets.skyPictures[a]); assets.sky.SetTexture(Next, assets.skyPictures[b]); } assets.sky.SetFloat(MixId, w); } pictureA = a; pictureB = b; Cube(a, b, w, fresh); Pour(mixed);
        }
        void Cube(int a, int b, float w, bool fresh)
        {
            if (blending != null && blending.IsCompleted)
            {
                bool good = !blending.IsFaulted && cubeA == a && cubeB == b; blending = null; if (good)
                {
                    if (!between) between = new Cubemap(cubeSize, TextureFormat.RGB9e5Float, cubeSteps) { name = "Sky light between", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; int at = 0; for (int m = 0; m < cubeSteps; m++) for (int f = 0; f < 6; f++) { int n = (cubeSize >> m) * (cubeSize >> m); between.SetPixelData(blend, m, (CubemapFace)f, at); at += n; } between.Apply(false, false); cubeAt = blendAt; Shader.SetGlobalTexture(Sky, between);
                }
            }
            if (fresh) { cubeAt = -1; Shader.SetGlobalTexture(Sky, cubes[w < .5f ? a : b]); } if (blending != null || cubeAt >= 0 && Mathf.Abs(w - cubeAt) < .03f) return; cubeA = a; cubeB = b; blendAt = w; blend ??= new uint[raw[a].Length]; var p = raw[a]; var q = raw[b]; var to = blend; blending = Task.Run(() => DayClock.Mix(p, q, w, to));
        }

        // All numbers of a look to the shaders.
        void Pour(Weather l)
        {
            var way = WayTo(l.sunAt); Shader.SetGlobalVector(Sun, Light(l.sun, l.power)); Shader.SetGlobalVector(SunWay, way); Shader.SetGlobalVector(High, Light(l.high, l.soft)); Shader.SetGlobalVector(Low, Light(l.low, l.soft));
            for (int i = 0; i < 4; i++) air[i] = new Vector4(l.air[i * 3], l.air[i * 3 + 1], l.air[i * 3 + 2]); air[4] = new Vector4(l.air[12], l.air[13]); Shader.SetGlobalVectorArray(Airs, air);
            Shader.SetGlobalVector(Water, l.water); Shader.SetGlobalVector(Mood, new Vector4(l.haze * (own?.haze ?? Tracks.Of(track).haze), l.floods, l.wet, l.lamps)); float dark = Mathf.Clamp01((l.lamps - 1.3f) / 3.2f); gloom = Mathf.Max(dark, l.wet * .4f); Shader.SetGlobalVector(Night, new Vector4(l.lit, l.stand.x, l.stand.y, l.coast)); Shader.SetGlobalVector(Bounce, l.bounce);
            Road(); Shader.SetGlobalVector(DenLamps, l.denLamps); Shader.SetGlobalVector(DenSky, l.denSky * (own?.denSky ?? 1)); Shader.SetGlobalVector(DenSun, own != null ? new Vector4(0, 0, 0, 1) : l.denSun);
            grade[0] = new Vector4(l.grade.x, l.grade.y, l.grade.z, 0); grade[1] = l.tintLow; grade[2] = l.tintHigh; grade[3] = new Vector4(l.exposure, .22f + .2f * dark, grade[3].z, 0); Shader.SetGlobalVectorArray(Grade, grade);
            if (sun) { sun.transform.rotation = Quaternion.LookRotation(-way); sun.color = l.sun; sun.intensity = 1; sun.shadowStrength = 1; }
            if (assets.town) { assets.town.SetColor(Street, new Color(1, .64f, .34f) * l.street); assets.town.SetVector(Rooms, new Vector4(l.rooms, l.dull)); }
            if (assets.far) assets.far.SetVector(FarHaze, new Vector4(l.farHaze, Mathf.Lerp(1, .3f, Mathf.InverseLerp(.16f, 1, l.wet)), l.farLamps));
            var day = l.sun.linear; float strong = l.level + l.floods * .3f + .6f * Flat(l) * (1 - .55f * l.floods), only = l.level + l.floods * .3f; Shader.SetGlobalVector(AroundLight, new Vector4(Mathf.LerpUnclamped(only, strong, day.r), Mathf.LerpUnclamped(only, strong, day.g), Mathf.LerpUnclamped(only, strong, day.b), 1)); Lamps();
        }

        void Lamps()
        {
            var l = Look; float dark = Mathf.Clamp01((l.lamps - 1.3f) / 3.2f);
            if (!assets.side) return; assets.side.SetVector(Lit, new Vector4(Mathf.Max(.1f, dark * .4f), Mathf.Lerp(.12f, l.lamps * .34f, Mathf.Min(1, dark * 4)), 1.5f - dark * .4f, startLights)); assets.side.SetColor(Flag, yellow ? new Color(1, .72f, .02f) : new Color(.05f, .95f, .22f));
        }
        int shownLights = -1; bool shownYellow;

        /// <summary>Once for each picture. speed: metres per second of the player.</summary>
        public void Clocks(float dt, float driven, float speed, float smear = 0)
        {
            seconds = (seconds + dt) % 3600; float blur = Mathf.Clamp01((speed - 6) / 26); Shader.SetGlobalVector(Clock, new Vector4(seconds, driven, speed / 84f, blur));
            grade[3].z = smear * Mathf.Clamp01((speed - 25) / 60); Shader.SetGlobalVectorArray(Grade, grade); if (shownLights != startLights || shownYellow != yellow) { shownLights = startLights; shownYellow = yellow; Lamps(); }
        }

        static float Flat(Weather l) => Mathf.Max(0, Mathf.Sin(l.sunAt.y * Mathf.Deg2Rad)) * l.power / Mathf.PI;

        /// <summary>Where on the lap the player is, so that paint and wet asphalt mirror what stands there (Tools/view/around.py). way: of the road.</summary>
        public void Along(Vector3 at, Vector3 way, float s, float length) => Shader.SetGlobalVector(AroundAt, new Vector4((s - at.x * way.x - at.z * way.z) / length, 1 / length, way.x, way.z));

        /// <summary>What the paint of the player's car sees: the road below it.</summary>
        public void CarSees(Vector3 heading, float driven, float inside)
        {
            Tunnel = under = inside; var l = Look; var s = l.sun.linear; float up = .115f * (1 - .35f * l.wet), flat = Flat(l), lamps = Mathf.Max(l.floods, inside * .7f), sky = l.level * (1 - inside * .9f) + lamps * .75f;
            Shader.SetGlobalVector(RoadLight, new Vector4(up * (sky + flat * s.r * (1 - inside)), up * (sky + flat * s.g * (1 - inside)), up * (sky + flat * s.b * (1 - inside)), 1)); Shader.SetGlobalVector(RoadWay, new Vector4(heading.x, heading.z, driven, inside));
        }

        public static void CarLamps(float rear, float heat, float blur, float hall) { Shader.SetGlobalVector(CarNow, new Vector4(rear, heat, blur, hall)); Shader.SetGlobalFloat(Beams, 0); }

        /// <summary>The front lamps of the player's car on the road: in the dark, in the rain and in the tunnel. A formula car has none.</summary>
        public static void Beam(Transform car, bool lamps, int switch_ = 0)
        {
            float power = lamps && switch_ != 1 ? Mathf.Max(gloom, under * .8f) * (switch_ == 3 ? 1.9f : 1) : 0; Shader.SetGlobalFloat(Beams, power * 7.5f); if (power <= 0) return; var p = car.position; var way = car.forward; way.y = 0; way.Normalize(); Shader.SetGlobalVector(BeamAt, new Vector4(p.x, p.z, way.x, way.z));
        }
        static float gloom, under;   // how dark it is, and 1 in the tunnel
        /// <summary>How much lamps are needed here, 0 to 1.</summary>
        public static float Gloom => Mathf.Max(gloom, under * .8f);
        public static void CarBones(Matrix4x4[] bones) => Shader.SetGlobalMatrixArray(Bones, bones);

        void OnDestroy()
        {
            if (between) { if (Application.isPlaying) Destroy(between); else DestroyImmediate(between); } if (cubes == null) return; foreach (var c in cubes) if (c) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); } foreach (var l in lanes) if (l) { if (Application.isPlaying) Destroy(l); else DestroyImmediate(l); } cubes = null; lanes = null;
        }
    }
}
