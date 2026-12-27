using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// The free city as the phone sees it: only the pieces near the player are drawn in full, houses further away as plain boxes with their pictures.
    /// Lamps, lights, benches, standing cars and the traffic are drawn in few calls, many of a kind at once, and only those in sight.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class CityView : MonoBehaviour
    {
        public GameAssets assets; public Renderer[] road, ground, house, far, trees, sea; public float reach = 1; public Traffic traffic; public People people; public City city; public bool night;
        /// <summary>For the meter and the tests: calls and copies of the last picture.</summary>
        public int calls { get; private set; } public int copies { get; private set; }

        sealed class Heap
        {
            public Mesh mesh; public int n; public readonly Matrix4x4[] at; public readonly Vector4[] paint, state; public readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); public ShadowCastingMode shadow; public bool dirty = true;
            public Heap(Mesh m, int most, bool cast) { mesh = m; at = new Matrix4x4[most]; paint = new Vector4[most]; state = new Vector4[most]; shadow = cast ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            public void Add(in Matrix4x4 m, Vector4 p, Vector4 s) { if (n >= at.Length) return; at[n] = m; paint[n] = p; state[n++] = s; }
        }
        // One kind of thing: all its places, and those near by.
        sealed class Kind { public string name; public Heap heap; public float far, high; public bool cast; public Vector3[] spot; public Matrix4x4[] at; public float[] own, size; public readonly List<int> near = new List<int>(256); }
        readonly List<Kind> kinds = new List<Kind>(); Heap[] cars, plain, dark; Heap[,] walk, run; Heap[] wait; readonly Plane[] sides = new Plane[6]; int turn, kindTurn; Vector3 lastLook = Vector3.one * 1e9f; List<int> standing = new List<int>(); Vector3 lastStand = Vector3.one * 1e9f; City.Thing[] parked; Matrix4x4[] parkedAt; float shown;

        static readonly int Paint = Shader.PropertyToID("_Paint"), State = Shader.PropertyToID("_State");
        /// <summary>Paints of the traffic, as light.</summary>
        public static readonly Color[] Tones = { new Color(.80f, .80f, .78f), new Color(.62f, .63f, .64f), new Color(.03f, .03f, .034f), new Color(.17f, .18f, .19f), new Color(.42f, .03f, .025f), new Color(.03f, .09f, .28f), new Color(.80f, .80f, .78f), new Color(.30f, .32f, .33f), new Color(.05f, .16f, .10f), new Color(.60f, .38f, .05f), new Color(.24f, .16f, .10f), new Color(.10f, .28f, .42f) };

        static readonly Color[] Shirts = { new Color(.78f, .78f, .76f), new Color(.05f, .06f, .08f), new Color(.45f, .05f, .04f), new Color(.06f, .14f, .36f), new Color(.70f, .48f, .10f), new Color(.08f, .26f, .14f), new Color(.34f, .36f, .38f), new Color(.58f, .24f, .26f), new Color(.16f, .38f, .50f), new Color(.62f, .55f, .42f), new Color(.24f, .10f, .28f) };
        static readonly Color[] Legs = { new Color(.035f, .055f, .12f), new Color(.02f, .02f, .024f), new Color(.075f, .11f, .19f), new Color(.24f, .19f, .13f), new Color(.10f, .10f, .11f), new Color(.17f, .23f, .32f) };

        public void Begin(City c)
        {
            if (city != null) return; city = c; void Put(string name, float far, bool cast, int most, float high)
            {
                var mesh = System.Array.Find(assets.street, m => m.name == name); if (!mesh || !c.Things.TryGetValue(name, out var all)) return; var k = new Kind { name = name, far = far, cast = cast, high = high, heap = new Heap(mesh, most, cast), spot = new Vector3[all.Length], at = new Matrix4x4[all.Length], own = new float[all.Length], size = new float[all.Length] };
                for (int i = 0; i < all.Length; i++) { ref var t = ref all[i]; float grow = name == "light" || name == "stop" ? 1 : t.size; k.spot[i] = F1Car.V(t.at); k.at[i] = Matrix4x4.TRS(k.spot[i], Quaternion.Euler(0, t.turn * Mathf.Rad2Deg, 0), Vector3.one * grow); k.own[i] = t.own; k.size[i] = t.size; } kinds.Add(k);
            }
            Put("lamp", 210, true, 160, 7); Put("lamp2", 260, true, 160, 9); Put("light", 230, true, 96, 6.5f); Put("hydrant", 60, false, 48, 1); Put("bin", 65, false, 48, 1); Put("bench", 80, false, 48, 1); Put("stop", 110, false, 64, 3); Put("planter", 90, false, 24, 1);
            cars = new Heap[assets.traffic.Length]; plain = new Heap[cars.Length]; dark = new Heap[cars.Length]; for (int i = 0; i < cars.Length; i++) { cars[i] = new Heap(assets.traffic[i], 24, false); plain[i] = new Heap(assets.trafficFar[i], 40, false); dark[i] = new Heap(assets.trafficFar[i], 24, true) { shadow = ShadowCastingMode.ShadowsOnly }; }
            Mesh Body(string name) => System.Array.Find(assets.people, m => m.name == name); walk = new Heap[2, 8]; run = new Heap[2, 6]; wait = new Heap[2]; for (int s = 0; s < 2; s++) { string who = s == 1 ? "f" : "m"; for (int k = 0; k < 8; k++) walk[s, k] = new Heap(Body(who + "walk " + k), 48, true); for (int k = 0; k < 6; k++) run[s, k] = new Heap(Body(who + "run " + k), 48, true); wait[s] = new Heap(Body(who + "idle 0"), 48, true); }
            parked = c.Things["parked"]; parkedAt = new Matrix4x4[parked.Length]; for (int i = 0; i < parked.Length; i++) { ref var t = ref parked[i]; var q = Quaternion.Euler(0, t.turn * Mathf.Rad2Deg, 0); float s = Mathf.Sin(t.turn), z = Mathf.Cos(t.turn); float up = c.Height(t.at.X + s * 1.3f, t.at.Z + z * 1.3f) - c.Height(t.at.X - s * 1.3f, t.at.Z - z * 1.3f); parkedAt[i] = Matrix4x4.TRS(F1Car.V(t.at), q * Quaternion.Euler(-Mathf.Atan2(up, 2.6f) * Mathf.Rad2Deg, 0, 0), Vector3.one); }
        }

        /// <summary>Everything at once, for the first picture at a place.</summary>
        public void All(Vector3 p) { for (int i = 0; i < 4; i++) Pieces(p, i, 1); foreach (var k in kinds) Near(k, p); lastStand = Vector3.one * 1e9f; Stand(p); }

        void Pieces(Vector3 p, int from, float zoom)
        {
            float full = 360 * reach * zoom, road_ = 760 * reach * zoom, tree = 420 * reach * zoom; void Step(Renderer[] all, float least, float most) { for (int i = from; i < all.Length; i += 4) { var r = all[i]; if (!r) continue; float d = r.bounds.SqrDistance(p); bool on = d < most * most && d >= least * least; if (r.enabled != on) r.enabled = on; } }
            Step(house, 0, full); Step(far, full, 4000); Step(road, 0, road_); Step(ground, 0, road_); Step(trees, 0, tree);
        }

        void Near(Kind k, Vector3 p) { float f = k.far * Mathf.Min(1.2f, reach) + 14; f *= f; k.near.Clear(); var s = k.spot; for (int i = 0; i < s.Length; i++) { float x = s[i].x - p.x, z = s[i].z - p.z; if (x * x + z * z < f) k.near.Add(i); } }
        void Stand(Vector3 p) { if ((p - lastStand).sqrMagnitude < 100) return; lastStand = p; standing = traffic != null ? traffic.Standing(new System.Numerics.Vector3(p.x, p.y, p.z), 3) : standing; }

        bool Seen(Vector3 p, float r) { for (int i = 0; i < 4; i++) if (sides[i].GetDistanceToPoint(p) < -r) return false; return true; }

        void LateUpdate()
        {
            var cam = Camera.main; if (cam && city != null) Draw(cam);
        }

        public void Draw(Camera cam)
        {
            var p = cam.transform.position; float zoom = Mathf.Min(1.5f, 58f / Mathf.Max(20, cam.fieldOfView)); if ((p - lastLook).sqrMagnitude > 1600) { All(p); lastLook = p; } else { Pieces(p, turn, zoom); turn = (turn + 1) & 3; if (kinds.Count > 0) { Near(kinds[kindTurn], p); kindTurn = (kindTurn + 1) % kinds.Count; } lastLook = p; Stand(p); }
            GeometryUtility.CalculateFrustumPlanes(cam, sides); calls = copies = 0; var white = Vector4.one; var lampState = new Vector4(night ? 9 : 0, 0, 0, 0); float grow = Mathf.Min(1.2f, reach);
            foreach (var k in kinds)
            {
                var h = k.heap; h.n = 0; float far = k.far * grow * zoom; far *= far; bool lights = k.name == "light"; foreach (int i in k.near)
                {
                    var s = k.spot[i]; float d = (s - p).sqrMagnitude; if (d > far || !Seen(s + Vector3.up * (k.high * .5f), k.high * .6f + (k.cast && d < 900 ? 7 : 0))) continue; h.Add(k.at[i], white, lights ? new Vector4(0, 0, 0, traffic != null ? traffic.Light((int)k.own[i], k.size[i] > 1.5f) : 2) : lampState);
                }
                Flush(h, p);
            }
            float carFar = 170 * grow * zoom, fine = 34 * grow * zoom; for (int i = 0; i < cars.Length; i++) cars[i].n = plain[i].n = dark[i].n = 0;
            foreach (int i in standing) { if (traffic.gone[i]) continue; ref var t = ref parked[i]; var s = F1Car.V(t.at); Car(Traffic.ModelOf(t.own, cars.Length), Traffic.ToneOf(t.own), s, parkedAt[i], new Vector4(0, .04f, 0, 0)); }
            if (traffic != null)
            {
                float blink = Mathf.Repeat(traffic.clock * 1.5f, 1) < .5f ? 1 : 0; void One(Traffic.Car c) { var s = F1Car.V(c.at); var m = Matrix4x4.TRS(s, Quaternion.Euler(0, c.heading * Mathf.Rad2Deg, 0) * Quaternion.Euler(-c.pitch * Mathf.Rad2Deg, 0, c.roll * Mathf.Rad2Deg), Vector3.one); bool stand = c.parked && !c.alarm; Car(c.model, c.tone, s, m, new Vector4(night && !stand ? 5 : 0, c.alarm ? blink * 2.4f : (night ? .5f : .05f) + c.brake * 2.6f, c.wheel, (c.alarm || c.blink != 0) ? blink * 2.5f : 0)); }
                foreach (var c in traffic.cars) if (c.way != Traffic.Way.Off) One(c); foreach (var c in traffic.loose) One(c);
            }
            void Car(int model, int tone, Vector3 s, in Matrix4x4 m, Vector4 state) { float d = (s - p).magnitude; if (d > carFar || !Seen(s + Vector3.up * .7f, d < 40 ? 6 : 2.6f)) return; Vector4 paint = Tones[tone % Tones.Length]; (d < fine ? cars : plain)[model].Add(m, paint, state); if (d < 70) dark[model].Add(m, paint, state); }
            if (people != null && walk != null)
            {
                float most = 120 * grow * zoom; most *= most; foreach (var h in walk) h.n = 0; foreach (var h in run) h.n = 0; foreach (var h in wait) h.n = 0;
                foreach (var o in people.all)
                {
                    if (o.way == People.Way.Off) continue; var s = F1Car.V(o.at); float d = (s - p).sqrMagnitude; if (d > most || !Seen(s + Vector3.up * .9f, d < 400 ? 3 : 1.1f)) continue; int w = o.woman ? 1 : 0; Heap h; float glide = 0; if (o.way == People.Way.Stand) h = wait[w]; else { bool fast = o.way == People.Way.Run; float at = o.beat * (fast ? 6 : 8); int k = (int)at; glide = at - k; h = fast ? run[w, k % 6] : walk[w, k % 8]; }
                    Vector4 shirt = Shirts[o.shirt % Shirts.Length], legs = Legs[o.trousers % Legs.Length]; shirt.w = Mathf.Floor(o.own * 4.999f) + (o.own * 17.3f % 1) * .98f; legs.w = glide; h.Add(Matrix4x4.TRS(s, Quaternion.Euler(0, o.heading * Mathf.Rad2Deg, 0), Vector3.one * o.size), shirt, legs);
                }
                foreach (var h in walk) Flush(h, p, assets.person); foreach (var h in run) Flush(h, p, assets.person); foreach (var h in wait) Flush(h, p, assets.person);
            }
            for (int i = 0; i < cars.Length; i++) { Flush(cars[i], p); Flush(plain[i], p); Flush(dark[i], p); }
        }

        void Flush(Heap h, Vector3 p, Material with = null)
        {
            if (h.n == 0) return; h.block.SetVectorArray(Paint, h.paint); h.block.SetVectorArray(State, h.state); var r = new RenderParams(with ? with : assets.thing) { matProps = h.block, shadowCastingMode = h.shadow, receiveShadows = true, worldBounds = new Bounds(p, Vector3.one * 640) }; Graphics.RenderMeshInstanced(r, h.mesh, 0, h.at, h.n); calls++; copies += h.n;
        }
    }
}
