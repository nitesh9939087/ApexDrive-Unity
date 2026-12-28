using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// Shows the endless road: lays it ahead of the car, lets another thread make the shapes of the next 128 metres (Core/Stretch) and
    /// hands them to the graphics chip a little in each picture. What lies far behind the car is used again for what comes.
    /// </summary>
    public sealed class EndlessWorld : MonoBehaviour
    {
        public GameAssets assets; public Transform sky, farLand; public float reach = 1;
        public EndlessRoad road { get; private set; } public bool oneWay { get; private set; }
        /// <summary>So many stretches lie ahead of the car and behind it.</summary>
        const int Front = 12, Back = 4, Long = Stretch.Long;
        public const float Metres = Stretch.Metres;

        enum Kind { Road, Marks, Ground, Side, Signs, Town, Plants, Sea, Den, Neon }
        const int Kinds = 10; static readonly bool[] Casts = { false, false, false, true, true, true, true, false, true, false };
        static readonly VertexAttributeDescriptor At = new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), Way = new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), Tone = new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4);
        static VertexAttributeDescriptor U(int i, int n, VertexAttributeFormat f = VertexAttributeFormat.Float32) => new VertexAttributeDescriptor(VertexAttribute.TexCoord0 + i, f, n);
        static readonly VertexAttributeDescriptor[] LandAs = { At, Way, Tone, U(0, 2), U(1, 4, VertexAttributeFormat.UNorm8) };
        // The layouts of EndlessShapes.cs.
        static readonly VertexAttributeDescriptor[][] As = { new[] { At, Way, Tone, U(0, 2), U(1, 4), U(2, 4, VertexAttributeFormat.UNorm8) }, new[] { At, Way, Tone, U(0, 2), U(1, 4), U(2, 4) }, LandAs, LandAs, LandAs, LandAs, new[] { At, Tone, U(0, 2), U(1, 4) }, new[] { At, U(0, 4) }, new[] { At, Way, U(0, 2), U(1, 4, VertexAttributeFormat.UNorm8), U(2, 2) }, LandAs };

        /// <summary>128 metres as they stand in the world.</summary>
        sealed class Piece { public GameObject on; public int first = -1; public readonly Mesh[] mesh = new Mesh[Kinds]; public readonly MeshRenderer[] part = new MeshRenderer[Kinds]; public readonly bool[] there = new bool[Kinds]; public readonly List<Stretch.Palm> palms = new List<Stretch.Palm>(); public Vector3 mid; }
        readonly List<Piece> pieces = new List<Piece>(); Piece filled; int part, next, here; readonly Stretch made = new Stretch(); Task work; bool putMap; LaneMap map; Texture2D lane; WorldLight.Own own; Material[] mats; WorldLight light_; GameObject trial;

        /// <summary>What the light needs to know about this road.</summary>
        public WorldLight.Own Own => own;

        public static EndlessWorld Make(GameAssets a, Transform to, Transform sky, Transform farLand, WorldLight light)
        {
            var o = new GameObject("Endless road"); o.SetActive(false); o.transform.SetParent(to, false); var w = o.AddComponent<EndlessWorld>(); w.assets = a; w.sky = sky; w.farLand = farLand; w.light_ = light; w.mats = new[] { a.road, a.marks, a.ground, a.side, a.highway, a.town, a.plants, a.sea, a.tunnel, a.neon };
            w.lane = new Texture2D(LaneMap.Size, LaneMap.Size, TextureFormat.RGBAHalf, false, true) { name = "Lane of the endless road", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontSave }; w.own = new WorldLight.Own { lane = w.lane, at = new Vector4(0, 0, 1 / LaneMap.Wide, 1 / LaneMap.Wide), haze = 1.35f, denSky = .55f }; return w;
        }

        /// <summary>A new road. Afterwards call Fill until it says that all is there.</summary>
        public void Begin(int seed, Country? first, bool oneWay_, int row)
        {
            Rest(); road = new EndlessRoad(seed, first); oneWay = oneWay_; map = new LaneMap(); foreach (var p in pieces) { p.first = -1; p.on.SetActive(false); } filled = null; putMap = false; next = 0; here = row; gameObject.SetActive(true);
        }
        void Rest() { if (work != null) { try { work.Wait(); } catch (Exception e) { Debug.LogException(e); } work = null; } }

        /// <summary>One more stretch for a road that is not seen yet. True when all of it is there.</summary>
        public bool Fill()
        {
            if (filled != null) { while (filled != null) Hand(); return next > here / Long + Front; }
            if (work == null && !Order()) return true; Rest(); Took(); while (filled != null) Hand(); return next > here / Long + Front;
        }

        /// <summary>Where the car is now: its row on the whole road.</summary>
        public void Follow(int row)
        {
            here = row; if (filled != null) { Hand(); return; } if (work == null) { Order(); return; } if (!work.IsCompleted) return; Rest(); Took();
        }

        // Lets the next stretch be made, if it is time. The road is laid here and not over there: while somebody works on a stretch nobody writes rows.
        bool Order()
        {
            if (next > here / Long + Front) return false; int first = next * Long; road.Lay(first + Long + Stretch.Ahead + 4); bool two = oneWay; var r = road; var m = map; int gone = (here / Long - Back) * Long; next++; work = Task.Run(() => { made.Build(r, first, two); m.Drop(gone); m.Put(r, first); }); return true;
        }

        // It is made: finds a piece that lies far behind, or a new one.
        void Took()
        {
            Piece p = null; int old = made.first - (Front + Back + 1) * Long; foreach (var q in pieces) if (q.first < 0 || q.first <= old) { p = q; break; } if (p == null) { p = New(); pieces.Add(p); }
            p.on.SetActive(false); p.first = made.first; p.palms.Clear(); p.palms.AddRange(made.palms); filled = p; part = 0; putMap = true;
        }

        Piece New()
        {
            var p = new Piece { on = new GameObject("Stretch " + pieces.Count) }; p.on.transform.SetParent(transform, false); p.on.SetActive(false);
            for (int k = 0; k < Kinds; k++) { var o = new GameObject(((Kind)k).ToString(), typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(p.on.transform, false); p.mesh[k] = new Mesh { name = "Endless " + (Kind)k, hideFlags = HideFlags.DontSave }; o.GetComponent<MeshFilter>().sharedMesh = p.mesh[k]; var r = p.part[k] = o.GetComponent<MeshRenderer>(); Plain(r, mats[k], Casts[k]); } return p;
        }
        static void Plain(MeshRenderer r, Material m, bool shadow) { r.sharedMaterial = m; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.allowOcclusionWhenDynamic = false; }

        // One shape for each picture, then the map of the lanes, then it is there.
        void Hand()
        {
            var p = filled; if (part < Kinds)
            {
                int k = part++; switch ((Kind)k) { case Kind.Road: Put(p, k, made.road); break; case Kind.Marks: Put(p, k, made.marks); break; case Kind.Ground: Put(p, k, made.ground); break; case Kind.Side: Put(p, k, made.side); break; case Kind.Signs: Put(p, k, made.signs); break; case Kind.Town: Put(p, k, made.town); break; case Kind.Plants: Put(p, k, made.plants); break; case Kind.Sea: Put(p, k, made.sea); break; case Kind.Neon: Put(p, k, made.neon); break; default: Put(p, k, made.den); break; } return;
            }
            if (putMap) { putMap = false; lane.SetPixelData(map.half, 0); lane.Apply(false, false); return; } p.on.SetActive(true); filled = null; int i = (p.first + Long / 2) % EndlessRoad.Rows; p.mid = new Vector3(road.x[i], road.y[i], road.z[i]);
        }
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;
        void Put<T>(Piece p, int k, Shape<T> s) where T : struct
        {
            p.there[k] = s.m > 0; p.part[k].enabled = s.m > 0; if (s.m == 0) return; Fill(p.mesh[k], k, s.v, s.t, s.n, s.m, F1Car.V(s.lo), F1Car.V(s.hi));
        }
        static void Fill<T>(Mesh m, int k, T[] v, ushort[] t, int n, int c, Vector3 lo, Vector3 hi) where T : struct
        {
            m.SetVertexBufferParams(n, As[k]); m.SetVertexBufferData(v, 0, 0, n, 0, Quiet); m.SetIndexBufferParams(c, IndexFormat.UInt16); m.SetIndexBufferData(t, 0, 0, c, Quiet); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, c), Quiet); var b = new Bounds(); b.SetMinMax(lo, hi); m.bounds = b;
        }

        /// <summary>Hangs a small piece of each kind before the camera, so that the graphics chip knows all of them before the ride begins. false takes them away.</summary>
        public void Try(bool on, Transform eye)
        {
            if (trial) Destroy(trial); trial = null; if (!on) return; trial = new GameObject("Trial"); trial.transform.SetParent(transform, false);
            for (int k = 0; k < Kinds; k++)
            {
                var o = new GameObject("Try " + (Kind)k, typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetParent(trial.transform, false); o.transform.SetPositionAndRotation(eye.position + eye.forward * 6 + eye.right * (k - 4), eye.rotation); var m = new Mesh { hideFlags = HideFlags.DontSave }; int size = 0; foreach (var a in As[k]) size += a.dimension * (a.format == VertexAttributeFormat.Float32 ? 4 : 1); size /= 4;
                var v = new float[size * 3]; v[size + 1] = .4f; v[size * 2] = .4f; m.SetVertexBufferParams(3, As[k]); m.SetVertexBufferData(v, 0, 0, v.Length, 0, Quiet); m.SetIndexBufferParams(3, IndexFormat.UInt16); m.SetIndexBufferData(new ushort[] { 0, 1, 2 }, 0, 0, 3, Quiet); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, 3), Quiet); m.bounds = new Bounds(Vector3.zero, Vector3.one * 3); o.GetComponent<MeshFilter>().sharedMesh = m; Plain(o.GetComponent<MeshRenderer>(), mats[k], Casts[k]);
            }
        }

        public void Close() { Rest(); filled = null; Try(false, null); gameObject.SetActive(false); }

        // --- Every picture ---------------------------------------------------------------------------------
        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; }
        void Before(ScriptableRenderContext c, Camera cam) { if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView || cam.name == FilmFeature.Plain) return; var p = cam.transform.position; if (sky) sky.position = p; if (farLand) farLand.position = new Vector3(p.x, 0, p.z); }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return; var p = cam.transform.position; float zoom = Mathf.Min(1.6f, 55f / Mathf.Max(20, cam.fieldOfView));
            // Weak phones: small things only as far as one can make them out.
            foreach (var q in pieces)
            {
                if (!q.on.activeSelf) continue; float d = Mathf.Max(0, new Vector2(q.mid.x - p.x, q.mid.z - p.z).magnitude - Metres * .5f); Show(q, Kind.Side, d < 900 * reach * zoom); Show(q, Kind.Signs, d < 800 * reach * zoom); Show(q, Kind.Plants, d < 1500 * reach * zoom); Show(q, Kind.Marks, d < 700 * reach * zoom); Show(q, Kind.Neon, d < 1300 * zoom);
            }
            Palms(p);
        }
        static void Show(Piece q, Kind k, bool on) { int i = (int)k; on &= q.there[i]; if (q.part[i].enabled != on) q.part[i].enabled = on; }

        // Real leaves for the palms next to the viewer, as in WorldView.Palms.
        readonly Matrix4x4[] draw = new Matrix4x4[64]; readonly Vector4[] drawLook = new Vector4[64]; MaterialPropertyBlock block; static readonly int Look = Shader.PropertyToID("_Look"), PalmFar = Shader.PropertyToID("_ApexPalmFar");
        void Palms(Vector3 p)
        {
            if (!assets.palm || assets.palms == null || assets.palms.Length < 2) return; block ??= new MaterialPropertyBlock(); float far = WorldView.PalmReach * reach; Shader.SetGlobalFloat(PalmFar, far);
            for (int k = 0; k < 2; k++)
            {
                int n = 0; foreach (var q in pieces)
                {
                    if (!q.on.activeSelf || q.palms.Count == 0 || (q.mid - p).sqrMagnitude > (far + 90) * (far + 90)) continue;
                    foreach (var a in q.palms) { if (n >= draw.Length) break; if ((a.kind > 7 ? 1 : 0) != k) continue; var at = F1Car.V(a.at); if ((at - p).sqrMagnitude > far * far) continue; draw[n] = Matrix4x4.TRS(at, Quaternion.Euler(0, a.own * 360, 0), Vector3.one * a.size); drawLook[n++] = new Vector4(a.kind, a.shade, a.own, 0); }
                }
                if (n == 0) continue; block.Clear(); block.SetVectorArray(Look, drawLook); var r = new RenderParams(assets.palm) { matProps = block, shadowCastingMode = ShadowCastingMode.On, receiveShadows = false, worldBounds = new Bounds(p, Vector3.one * far * 2.2f) }; Graphics.RenderMeshInstanced(r, assets.palms[k], 0, draw, n);
            }
        }

        void OnDestroy() { Rest(); foreach (var p in pieces) foreach (var m in p.mesh) if (m) Destroy(m); if (lane) Destroy(lane); }
    }
}
