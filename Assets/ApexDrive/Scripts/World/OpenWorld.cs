using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// Shows the open world: 2 by 2 kilometres, laid out as squares of land, pieces of road, woods and places. What is near the viewer has many triangles, what is
    /// far away has few or is not there. Other threads make the shapes from the numbers of the map (Core/OpenShapes, Core/OpenRoads), here they go to the
    /// graphics chip, one for each picture. All of the land always exists, at least roughly, so there is never a hole.
    /// </summary>
    public sealed class OpenWorld : MonoBehaviour
    {
        public GameAssets assets; public Transform sky, farLand; public float reach = 1; public OpenMap map { get; private set; } public Circuit ground { get; private set; }

        enum Kind { Road, Marks, Ground, Flat, Side, Signs, Town, Plants, Sea, Den, Neon }
        const int Kinds = 11; static readonly bool[] Casts = { false, false, false, false, true, true, true, true, false, true, false };
        // From so far away one no longer sees such a thing, metres.
        static readonly float[] Seen = { 1500, 620, 9999, 1600, 620, 800, 1300, 760, 9999, 1300, 1200 };
        // Benches, cars at the kerb, boards and fronts of shops are small beside the signs over a road.
        const float SeenThings = 440;
        static readonly VertexAttributeDescriptor At = new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), Way = new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), Tone = new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4);
        static VertexAttributeDescriptor U(int i, int n, VertexAttributeFormat f = VertexAttributeFormat.Float32) => new VertexAttributeDescriptor(VertexAttribute.TexCoord0 + i, f, n);
        static readonly VertexAttributeDescriptor[] LandAs = { At, Way, Tone, U(0, 2), U(1, 4, VertexAttributeFormat.UNorm8) };
        // The layouts of EndlessShapes.cs.
        static readonly VertexAttributeDescriptor[][] As = { new[] { At, Way, Tone, U(0, 2), U(1, 4), U(2, 4, VertexAttributeFormat.UNorm8) }, new[] { At, Way, Tone, U(0, 2), U(1, 4), U(2, 4) }, LandAs, LandAs, LandAs, LandAs, LandAs, new[] { At, Tone, U(0, 2), U(1, 4) }, new[] { At, U(0, 4) }, new[] { At, Way, U(0, 2), U(1, 4, VertexAttributeFormat.UNorm8), U(2, 2) }, LandAs };

        // --- What there is -------------------------------------------------------------------------------
        enum Sort { Land, Wood, Road, Trail, Pit, Pad, Stand, Beyond, Sea, River }
        /// <summary>One thing that is made at a time. level: 0 it is not there; the higher, the finer.</summary>
        sealed class Item
        {
            public Sort sort; public int a, b, has, wants; public bool busy; public OpenMap.Road road; public float x, z, half, away; public GameObject on; public readonly Mesh[] mesh = new Mesh[Kinds]; public readonly MeshRenderer[] part = new MeshRenderer[Kinds]; public readonly bool[] there = new bool[Kinds]; public List<Stretch.Palm> palms;
        }
        readonly List<Item> items = new List<Item>();
        /// <summary>Somebody who makes shapes on another thread, with the memory for them.</summary>
        sealed class Maker { public readonly Stretch st = new Stretch(); public OpenLand land; public readonly Shape<LandV> g = new Shape<LandV>(); public readonly Shape<SeaV> sea = new Shape<SeaV>(); public Task work; public Item item; public int level, part; public bool ready; }
        readonly Maker[] makers = { new Maker(), new Maker(), new Maker() };
        Texture2D lane; WorldLight.Own own; Material[] mats; Material flat; GameObject trial; Task<OpenMap> reading; Task<ushort[]> lanes; Vector3 here; float look;
        public WorldLight.Own Own => own;

        public static OpenWorld Make(GameAssets a, Transform to, Transform sky, Transform farLand)
        {
            var o = new GameObject("Open world"); o.SetActive(false); o.transform.SetParent(to, false); var w = o.AddComponent<OpenWorld>(); w.assets = a; w.sky = sky; w.farLand = farLand;
            // Flat places lie under the paint that is on them, so they are drawn before it; the land itself comes after it.
            w.flat = new Material(a.ground) { name = "Ground below paint", renderQueue = 2022, hideFlags = HideFlags.DontSave }; w.mats = new[] { a.road, a.marks, a.ground, w.flat, a.side, a.highway, a.town, a.plants, a.sea, a.tunnel, a.neon };
            w.lane = new Texture2D(256, 256, TextureFormat.RGBAHalf, false, true) { name = "Lane of the open world", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; w.own = new WorldLight.Own { lane = w.lane, at = new Vector4(-OpenMap.Half, -OpenMap.Half, 1 / (2 * OpenMap.Half), 1 / (2 * OpenMap.Half)), haze = 1.15f, denSky = .55f }; var raw = a.open.bytes; w.reading = Task.Run(() => { var m = new OpenMap(raw); m.Stand(); return m; }); return w;
        }

        /// <summary>Has the map been read? Afterwards the numbers are there, and nothing to see yet.</summary>
        public bool Read()
        {
            if (map != null) return true; if (!reading.IsCompleted) return false; if (lanes == null) { var m = reading.Result; lanes = Task.Run(() => Stretch.OpenLane(m)); } if (!lanes.IsCompleted) return false;
            map = reading.Result; ground = new Circuit(map); lane.SetPixelData(lanes.Result, 0); lane.Apply(false, false); foreach (var k in makers) k.land = new OpenLand(map); List(); return true;
        }

        void List()
        {
            void Add(Sort s, float x, float z, float half, int a = 0, int b = 0, OpenMap.Road road = null) => items.Add(new Item { sort = s, x = x, z = z, half = half, a = a, b = b, road = road });
            const float H = OpenMap.Half; for (int j = 0; j < 16; j++) for (int i = 0; i < 16; i++) { Add(Sort.Land, i * 128 - H + 64, j * 128 - H + 64, 64, i, j); Add(Sort.Wood, i * 128 - H + 64, j * 128 - H + 64, 64, i, j); }
            foreach (var r in map.roads) for (int i = 0; i < (r.closed ? r.n : r.n - 1); i += 64) { int q = r.Wrap(i + 32); if (!r.closed) q = Math.Min(i + 32, r.n - 1); Add(r.Paved ? Sort.Road : Sort.Trail, r.x[q], r.z[q], 64, i, 0, r); }
            for (int i = 0; i < map.pits.Count; i++) Add(Sort.Pit, map.pits[i].x, map.pits[i].z, 20, i); for (int i = 0; i < map.pads.Count; i++) Add(Sort.Pad, map.pads[i].x, map.pads[i].z, Math.Max(map.pads[i].a, map.pads[i].b), i);
            for (int j = 0; j < 8; j++) for (int i = 0; i < 8; i++) Add(Sort.Stand, i * 256 - H + 128, j * 256 - H + 128, 128, i, j); Add(Sort.Beyond, 0, 0, 9999); Add(Sort.Sea, 0, 0, 9999); for (int i = 0; i < map.rx.Length - 1; i += 64) { int q = Math.Min(i + 32, map.rx.Length - 1); Add(Sort.River, map.rx[q], map.rz[q], 64, i); }
        }

        // How fine a thing should be at this distance. Who already has it finer keeps it a little longer, so that nothing goes to and fro.
        int Level(Item t, float d)
        {
            int Step(float near, int fine) => d < near * (t.has >= fine ? 1.22f : 1) ? fine : 0; float r = Mathf.Clamp(reach, .55f, 1.2f);
            switch (t.sort)
            {
                case Sort.Land: return Math.Max(1, Math.Max(Step(70 * r, 4), Math.Max(Step(210 * r, 3), Step(560 * r, 2)))); case Sort.Wood: return Step(700 * r, 1); case Sort.Road: return Step(1400, 1); case Sort.Trail: return Math.Max(1, Step(64 * r, 2)); case Sort.Pit: return Step(240, 1); case Sort.Pad: return Step(1500, 1); case Sort.Stand: return Step(1150 * r, 1); default: return 1;
            }
        }
        float Away(Item t) { float x = Mathf.Max(0, Mathf.Abs(t.x - here.x) - t.half), z = Mathf.Max(0, Mathf.Abs(t.z - here.z) - t.half); return t.half > 5000 ? 0 : Mathf.Sqrt(x * x + z * z); }

        /// <summary>From now on it is shown, seen from here. Afterwards call Fill until it says that all is there.</summary>
        public void Begin(Vector3 at) { here = at; look = 0; gameObject.SetActive(true); Shader.SetGlobalFloat(Open, 1); }
        static readonly int Open = Shader.PropertyToID("_ApexOpen");

        /// <summary>Works on what is missing with all hands. True when everything that matters from here is there; within: so many metres round the viewer have to be ready.</summary>
        public bool Fill(float within = 9999) { bool all = Work(3, 9999); foreach (var t in items) if (t.busy || t.wants != t.has && t.away < within) { all = false; break; } return all || within < 9999 && Ready(within); }
        bool Ready(float within) { foreach (var t in items) if ((t.busy || t.wants != t.has) && t.away < within) return false; return true; }
        /// <summary>The viewer is here now.</summary>
        public void Follow(Vector3 at) { here = at; Work(1, 1); }

        // most: so many threads at a time; hand: so many shapes go to the graphics chip now. True: there was nothing to do.
        bool Work(int most, int hand)
        {
            bool idle = true; for (int i = 0; i < makers.Length && hand > 0; i++)
            {
                var k = makers[i]; if (k.work != null) { idle = false; if (!k.work.IsCompleted) continue; if (k.work.IsFaulted) { Debug.LogException(k.work.Exception); k.item.busy = false; k.item.has = k.level; k.item = null; k.work = null; continue; } k.work = null; k.ready = true; k.part = 0; }
                while (k.ready && hand > 0) { idle = false; if (Hand(k)) hand--; }
            }
            int busy = 0; foreach (var k in makers) if (k.item != null) busy++; look -= Time.unscaledDeltaTime; if (busy >= most || most == 1 && look > 0) return false; bool any = false;
            foreach (var k in makers)
            {
                if (busy >= most) break; if (k.item != null) continue; Item best = null; float least = 1e9f; foreach (var t in items) { if (!any) { t.away = Away(t); t.wants = Level(t, t.away); } if (t.busy || t.wants == t.has) continue; if (t.wants == 0) { Drop(t); continue; } float d = t.away + (t.has > 0 ? 55 : 0) + (t.sort == Sort.Land ? -40 : 0) + (t.wants < t.has ? 900 : 0); if (d < least) { least = d; best = t; } } any = true;
                if (best == null) { look = .12f; break; } Order(k, best); busy++; idle = false;
            }
            return idle;
        }
        void Drop(Item t) { t.has = 0; if (t.on) t.on.SetActive(false); for (int i = 0; i < Kinds; i++) if (t.there[i]) { t.mesh[i].Clear(false); t.there[i] = false; t.part[i].enabled = false; } t.palms?.Clear(); }

        void Order(Maker k, Item t)
        {
            k.item = t; t.busy = true; int level = k.level = t.wants; var m = map; k.work = Task.Run(() =>
            {
                var g = k.g; var s = k.st; switch (t.sort)
                {
                    case Sort.Land: k.land.Square(t.a, t.b, level == 4 ? 2 : level == 3 ? 4 : level == 2 ? 8 : 16, g); break; case Sort.Trail: k.land.Trail(t.road, t.a, level == 2 ? .5f : 2, g); break; case Sort.Pit: k.land.Pit(m.pits[t.a], g); break; case Sort.Beyond: k.land.Beyond(g); break;
                    case Sort.Wood: s.Grow(m, t.a, t.b); break; case Sort.Road: s.BuildOpen(m, t.road, t.a); break; case Sort.Pad: s.Place(m, m.pads[t.a]); break; case Sort.Stand: s.Stand(m, t.a, t.b); break; case Sort.Sea: k.land.Sea(k.sea); break; case Sort.River: k.land.River(t.a, t.a + 64, k.sea); break;
                }
            });
        }

        // One shape of a finished thing. False: there was none of this kind.
        bool Hand(Maker k)
        {
            var t = k.item; int i = k.part++; if (i >= Kinds)
            {
                k.ready = false; k.item = null; t.busy = false; t.has = k.level; if (k.st.palms.Count > 0 && t.sort != Sort.Land && t.sort != Sort.Trail && t.sort != Sort.Pit && t.sort != Sort.Beyond && t.sort != Sort.Sea && t.sort != Sort.River) { t.palms ??= new List<Stretch.Palm>(); t.palms.Clear(); t.palms.AddRange(k.st.palms); } if (t.on) t.on.SetActive(true); return false;
            }
            var s = k.st; switch (t.sort)
            {
                case Sort.Land: case Sort.Trail: case Sort.Pit: case Sort.Beyond: return (Kind)i == Kind.Ground && Put(t, i, k.g);
                case Sort.Sea: case Sort.River: return (Kind)i == Kind.Sea && Put(t, i, k.sea);
            }
            switch ((Kind)i)
            {
                case Kind.Road: return Put(t, i, s.road); case Kind.Marks: return Put(t, i, s.marks); case Kind.Ground: return t.sort != Sort.Pad && Put(t, i, s.ground); case Kind.Flat: return t.sort == Sort.Pad && Put(t, i, s.ground); case Kind.Side: return Put(t, i, s.side); case Kind.Signs: return Put(t, i, s.signs); case Kind.Town: return Put(t, i, s.town); case Kind.Plants: return Put(t, i, s.plants); case Kind.Den: return Put(t, i, s.den); case Kind.Neon: return Put(t, i, s.neon); default: return false;
            }
        }
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        bool Put<T>(Item t, int k, Shape<T> s) where T : struct
        {
            if (s.m == 0) { if (t.there[k]) { t.there[k] = false; t.part[k].enabled = false; } return false; } if (!t.on) { t.on = new GameObject(t.sort + " " + t.a + " " + t.b); t.on.transform.SetParent(transform, false); t.on.SetActive(t.has > 0); }
            if (!t.part[k]) { var o = new GameObject(((Kind)k).ToString(), typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(t.on.transform, false); t.mesh[k] = new Mesh { name = "Open " + (Kind)k, hideFlags = HideFlags.DontSave }; o.GetComponent<MeshFilter>().sharedMesh = t.mesh[k]; Plain(t.part[k] = o.GetComponent<MeshRenderer>(), mats[k], Casts[k]); }
            Fill(t.mesh[k], k, s.v, s.t, s.n, s.m, F1Car.V(s.lo), F1Car.V(s.hi)); t.there[k] = true; t.part[k].enabled = true; return true;
        }
        static void Plain(MeshRenderer r, Material m, bool shadow) { r.sharedMaterial = m; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.allowOcclusionWhenDynamic = false; }
        static void Fill<T>(Mesh m, int k, T[] v, ushort[] t, int n, int c, Vector3 lo, Vector3 hi) where T : struct
        {
            m.SetVertexBufferParams(n, As[k]); m.SetVertexBufferData(v, 0, 0, n, 0, Quiet); m.SetIndexBufferParams(c, IndexFormat.UInt16); m.SetIndexBufferData(t, 0, 0, c, Quiet); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, c), Quiet); var b = new Bounds(); b.SetMinMax(lo, hi); m.bounds = b;
        }

        /// <summary>Hangs a small piece of each kind before the camera, so that the graphics chip knows all of them before one drives. false takes them away.</summary>
        public void Try(bool on, Transform eye)
        {
            if (trial) Destroy(trial); trial = null; if (!on) return; trial = new GameObject("Trial"); trial.transform.SetParent(transform, false);
            for (int k = 0; k < Kinds; k++)
            {
                var o = new GameObject("Try " + (Kind)k, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(trial.transform, false); o.transform.SetPositionAndRotation(eye.position + eye.forward * 6 + eye.right * (k - 4), eye.rotation); var m = new Mesh { hideFlags = HideFlags.DontSave }; int size = 0; foreach (var a in As[k]) size += a.dimension * (a.format == VertexAttributeFormat.Float32 ? 4 : 1); size /= 4;
                var v = new float[size * 3]; v[size + 1] = .4f; v[size * 2] = .4f; m.SetVertexBufferParams(3, As[k]); m.SetVertexBufferData(v, 0, 0, v.Length, 0, Quiet); m.SetIndexBufferParams(3, IndexFormat.UInt16); m.SetIndexBufferData(new ushort[] { 0, 1, 2 }, 0, 0, 3, Quiet); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, 3), Quiet); m.bounds = new Bounds(Vector3.zero, Vector3.one * 3); o.GetComponent<MeshFilter>().sharedMesh = m; Plain(o.GetComponent<MeshRenderer>(), mats[k], Casts[k]);
            }
        }

        void Rest() { foreach (var k in makers) { if (k.work != null) { try { k.work.Wait(); } catch (Exception e) { Debug.LogException(e); } k.work = null; } if (k.item != null) { k.item.busy = false; k.item = null; } k.ready = false; } }
        public void Close() { Rest(); Try(false, null); gameObject.SetActive(false); Shader.SetGlobalFloat(Open, 0); }

        // --- Every picture ---------------------------------------------------------------------------------
        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; }
        void Before(ScriptableRenderContext c, Camera cam) { if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView || cam.name == FilmFeature.Plain) return; var p = cam.transform.position; if (sky) sky.position = p; if (farLand) farLand.position = new Vector3(p.x, 0, p.z); }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return; var p = cam.transform.position; float zoom = Mathf.Min(1.6f, 55f / Mathf.Max(20, cam.fieldOfView)) * reach;
            foreach (var t in items) { if (t.has == 0 || t.half > 5000) continue; float x = Mathf.Max(0, Mathf.Abs(t.x - p.x) - t.half), z = Mathf.Max(0, Mathf.Abs(t.z - p.z) - t.half), d = x * x + z * z; for (int k = 0; k < Kinds; k++) { if (!t.there[k]) continue; float far = k == (int)Kind.Signs && t.sort == Sort.Stand ? SeenThings * zoom : Seen[k] * (Seen[k] > 5000 ? 1 : zoom); bool on = d < far * far; if (t.part[k].enabled != on) t.part[k].enabled = on; } }
            Palms(p);
        }

        // Real leaves for the palms next to the viewer, as in WorldView.Palms.
        readonly Matrix4x4[] draw = new Matrix4x4[64]; readonly Vector4[] drawLook = new Vector4[64]; MaterialPropertyBlock block; static readonly int Look = Shader.PropertyToID("_Look"), PalmFar = Shader.PropertyToID("_ApexPalmFar");
        void Palms(Vector3 p)
        {
            if (!assets.palm || assets.palms == null || assets.palms.Length < 2) return; block ??= new MaterialPropertyBlock(); float far = WorldView.PalmReach * reach; Shader.SetGlobalFloat(PalmFar, far);
            for (int k = 0; k < 2; k++)
            {
                int n = 0; foreach (var q in items)
                {
                    if (q.has == 0 || q.palms == null || q.palms.Count == 0 || Mathf.Abs(q.x - p.x) > far + 70 || Mathf.Abs(q.z - p.z) > far + 70) continue;
                    foreach (var a in q.palms) { if (n >= draw.Length) break; if ((a.kind > 7 ? 1 : 0) != k) continue; var at = F1Car.V(a.at); if ((at - p).sqrMagnitude > far * far) continue; draw[n] = Matrix4x4.TRS(at, Quaternion.Euler(0, a.own * 360, 0), Vector3.one * a.size); drawLook[n++] = new Vector4(a.kind, a.shade, a.own, 0); }
                }
                if (n == 0) continue; block.Clear(); block.SetVectorArray(Look, drawLook); var r = new RenderParams(assets.palm) { matProps = block, shadowCastingMode = ShadowCastingMode.On, receiveShadows = false, worldBounds = new Bounds(p, Vector3.one * far * 2.2f) }; Graphics.RenderMeshInstanced(r, assets.palms[k], 0, draw, n);
            }
        }

        /// <summary>So many things are still missing.</summary>
        public int Left { get { int n = 0; foreach (var t in items) if (t.busy || t.wants != t.has) n++; return n; } }
        /// <summary>For tests: how many things are there, are being made, and are still missing.</summary>
        public string Count() { int has = 0, missing = 0, shapes = 0; long points = 0; foreach (var t in items) { if (t.has > 0) has++; if (t.has != t.wants) missing++; for (int k = 0; k < Kinds; k++) if (t.there[k]) { shapes++; points += t.mesh[k].vertexCount; } } return has + " things, " + shapes + " shapes, " + points / 1000 + "k points, " + missing + " missing"; }

        void OnDestroy() { Rest(); foreach (var t in items) foreach (var m in t.mesh) if (m) Destroy(m); if (lane) Destroy(lane); if (flat) Destroy(flat); Shader.SetGlobalFloat(Open, 0); }
    }
}
