using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// San Francisco as the phone sees it: houses near the player with every window's depth, those further away flat with the same pictures.
    /// Lamps, meters, trees, standing cars and the traffic are drawn in few calls, many of a kind at once, and only those in sight.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class CityView : MonoBehaviour
    {
        public GameAssets assets; public Renderer[] fine, flat, ground, still, sea; public float reach = 1; public Traffic traffic; public People people; public Debris debris; public City city; public bool night;
        /// <summary>For the meter and the tests: calls and copies of the last picture.</summary>
        public int calls { get; private set; } public int copies { get; private set; }

        sealed class Heap
        {
            public Mesh mesh; public int n; public readonly Matrix4x4[] at; public readonly Vector4[] paint, state; public readonly MaterialPropertyBlock block = new MaterialPropertyBlock(); public ShadowCastingMode shadow; public Material with;
            public Heap(Mesh m, int most, bool cast, Material w = null) { with = w; mesh = m; at = new Matrix4x4[most]; paint = new Vector4[most]; state = new Vector4[most]; shadow = cast ? ShadowCastingMode.On : ShadowCastingMode.Off; }
            public void Add(in Matrix4x4 m, Vector4 p, Vector4 s) { if (n >= at.Length) return; at[n] = m; paint[n] = p; state[n++] = s; }
        }
        // One kind of thing: all its places, and those near by.
        sealed class Kind { public string name; public Heap heap; public float far, high; public bool cast; public Vector3[] spot; public Matrix4x4[] at; public float[] own, size; public bool[] gone; public bool plain; public Heap other; public float swap; public int code = -1; public readonly List<int> near = new List<int>(256); }
        readonly List<Kind> kinds = new List<Kind>(); Kind[] byKind; Heap shade; Heap[] cars, plain, dark; Heap bar; Heap[,] walk, run; Heap[] wait; readonly Plane[] sides = new Plane[6]; int turn, kindTurn; Vector3 lastLook = Vector3.one * 1e9f; List<int> standing = new List<int>(); Vector3 lastStand = Vector3.one * 1e9f; City.Thing[] parked; Matrix4x4[] parkedAt; float shown;

        static readonly int Paint = Shader.PropertyToID("_Paint"), State = Shader.PropertyToID("_State");
        /// <summary>Paints of the traffic, as light.</summary>
        public static readonly Color[] Tones = { new Color(.80f, .80f, .78f), new Color(.62f, .63f, .64f), new Color(.03f, .03f, .034f), new Color(.17f, .18f, .19f), new Color(.42f, .03f, .025f), new Color(.03f, .09f, .28f), new Color(.80f, .80f, .78f), new Color(.30f, .32f, .33f), new Color(.05f, .16f, .10f), new Color(.60f, .38f, .05f), new Color(.24f, .16f, .10f), new Color(.10f, .28f, .42f) };

        static readonly Color[] Shirts = { new Color(.78f, .78f, .76f), new Color(.05f, .06f, .08f), new Color(.45f, .05f, .04f), new Color(.06f, .14f, .36f), new Color(.70f, .48f, .10f), new Color(.08f, .26f, .14f), new Color(.34f, .36f, .38f), new Color(.58f, .24f, .26f), new Color(.16f, .38f, .50f), new Color(.62f, .55f, .42f), new Color(.24f, .10f, .28f) };
        static readonly Color[] Legs = { new Color(.035f, .055f, .12f), new Color(.02f, .02f, .024f), new Color(.075f, .11f, .19f), new Color(.24f, .19f, .13f), new Color(.10f, .10f, .11f), new Color(.17f, .23f, .32f) };

        public void Begin(City c)
        {
            if (city != null) return; city = c; ReadSeen(); byKind = new Kind[Debris.Kinds.Length]; void Put(string name, float far, bool cast, int most, float high)
            {
                bool kit = name.StartsWith("lamp") || name == "light"; var mesh = System.Array.Find(kit ? assets.street : assets.cityThings, m => m.name == name || name == "tree" && m.name == "tree near"); if (!mesh || !c.Things.TryGetValue(name, out var all)) return; var k = new Kind { name = name, far = far, cast = cast, high = high, plain = !kit, heap = new Heap(mesh, most, cast, kit ? assets.thing : name == "tree" ? assets.cityLeaf : assets.cityThing), spot = new Vector3[all.Length], at = new Matrix4x4[all.Length], own = new float[all.Length], size = new float[all.Length] };
                for (int i = 0; i < all.Length; i++) { ref var t = ref all[i]; float grow = name == "light" ? 1 : t.size; k.spot[i] = F1Car.V(t.at); k.at[i] = Matrix4x4.TRS(k.spot[i], Quaternion.Euler(0, t.turn * Mathf.Rad2Deg, 0), Vector3.one * grow); k.own[i] = t.own; k.size[i] = t.size; } kinds.Add(k);
                for (int i = 0; i < Debris.Kinds.Length; i++) if (Debris.Kinds[i].name == name) { k.code = i; byKind[i] = k; if (debris != null) k.gone = debris.gone[i]; } if (name == "tree") { var low = System.Array.Find(assets.cityThings, m => m.name == "tree far"); k.other = new Heap(low, 220, false, assets.cityLeaf); k.swap = 46; shade = new Heap(low, 60, true, assets.cityLeaf) { shadow = ShadowCastingMode.ShadowsOnly }; }
            }
            Put("lamp", 210, true, 96, 7); Put("lamp2", 260, true, 160, 9); Put("light", 230, true, 96, 6.5f); Put("meter", 85, false, 96, 1.4f); Put("mailbox", 120, true, 80, 1.6f); Put("news", 72, false, 40, 1.5f); Put("bin", 72, false, 40, 1.4f); Put("hydrant", 70, false, 40, .8f); Put("cone", 90, false, 80, .6f); Put("fence", 120, false, 120, 1.4f); Put("pillar", 170, true, 48, 5); Put("barrier", 110, false, 16, 1.1f); Put("chair", 60, false, 48, 1.3f); Put("table", 70, false, 24, 1); Put("table2", 70, false, 24, 1); Put("john", 150, false, 8, 2.3f); Put("ramp", 280, true, 16, 2); Put("tree", 330, false, 40, 9);
            cars = new Heap[assets.traffic.Length]; plain = new Heap[cars.Length]; dark = new Heap[cars.Length]; for (int i = 0; i < cars.Length; i++) { cars[i] = new Heap(assets.traffic[i], 24, false); plain[i] = new Heap(assets.trafficFar[i], 40, false); dark[i] = new Heap(assets.trafficFar[i], 24, true) { shadow = ShadowCastingMode.ShadowsOnly }; }
            bar = new Heap(LightBar(), 8, false, assets.thing);
            Mesh Body(string name) => System.Array.Find(assets.people, m => m.name == name); walk = new Heap[2, 8]; run = new Heap[2, 6]; wait = new Heap[2]; for (int s = 0; s < 2; s++) { string who = s == 1 ? "f" : "m"; for (int k = 0; k < 8; k++) walk[s, k] = new Heap(Body(who + "walk " + k), 48, true); for (int k = 0; k < 6; k++) run[s, k] = new Heap(Body(who + "run " + k), 48, true); wait[s] = new Heap(Body(who + "idle 0"), 48, true); }
            parked = c.Things["parked"]; parkedAt = new Matrix4x4[parked.Length]; for (int i = 0; i < parked.Length; i++) { ref var t = ref parked[i]; var q = Quaternion.Euler(0, t.turn * Mathf.Rad2Deg, 0); float s = Mathf.Sin(t.turn), z = Mathf.Cos(t.turn); float up = c.Height(t.at.X + s * 1.3f, t.at.Z + z * 1.3f) - c.Height(t.at.X - s * 1.3f, t.at.Z - z * 1.3f); parkedAt[i] = Matrix4x4.TRS(F1Car.V(t.at), q * Quaternion.Euler(-Mathf.Atan2(up, 2.6f) * Mathf.Rad2Deg, 0, 0), Vector3.one); }
        }

        // White doors on a black car: the shader reads it from the 2.
        static readonly Vector4 Patrol = new Vector4(.82f, .82f, .80f, 2);
        // Red on the left, blue on the right; each lamp shines in its turn.
        static Mesh LightBar()
        {
            var v = new System.Collections.Generic.List<Vector3>(); var n = new System.Collections.Generic.List<Vector3>(); var c = new System.Collections.Generic.List<Color>(); var look = new System.Collections.Generic.List<Vector4>(); var uv = new System.Collections.Generic.List<Vector2>(); var t = new System.Collections.Generic.List<int>();
            void Box(Vector3 mid, Vector3 size, Color tone, float kind) { for (int f = 0; f < 6; f++) { var d = f < 2 ? Vector3.right : f < 4 ? Vector3.up : Vector3.forward; if ((f & 1) == 1) d = -d; var a = f < 2 ? Vector3.up : f < 4 ? Vector3.forward : Vector3.right; var b = Vector3.Cross(d, a); int q = v.Count; for (int k = 0; k < 4; k++) { var w = d + a * (k == 0 || k == 3 ? -1 : 1) + b * (k < 2 ? -1 : 1); v.Add(mid + Vector3.Scale(w, size) * .5f); n.Add(d); c.Add(tone); look.Add(new Vector4(0, .5f, 0, kind / 16)); uv.Add(new Vector2(.97f, .03f)); } t.AddRange(new[] { q, q + 1, q + 2, q, q + 2, q + 3 }); } }
            const float y = 1.53f, z = -.42f; Box(new Vector3(-.33f, y, z), new Vector3(.44f, .13f, .24f), new Color(1, .12f, .10f, .2f), 4); Box(new Vector3(.33f, y, z), new Vector3(.44f, .13f, .24f), new Color(.12f, .30f, 1, .2f), 5); Box(new Vector3(0, y - .01f, z), new Vector3(.22f, .11f, .22f), new Color(.25f, .25f, .26f, .4f), 0); Box(new Vector3(0, y - .08f, z), new Vector3(1.12f, .04f, .18f), new Color(.2f, .2f, .2f, .6f), 0);
            var m = new Mesh { name = "Light bar" }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, look); m.SetUVs(2, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        /// <summary>Everything at once, for the first picture at a place.</summary>
        public void All(Vector3 p) { row = RowAt(p); for (int i = 0; i < 4; i++) Pieces(p, i, 1); foreach (var k in kinds) Near(k, p); lastStand = Vector3.one * 1e9f; Stand(p); }

        // What houses hide is not drawn: for each square of the city it is known what one sees from there (Tools/sanfrancisco/seen.py).
        byte[] rows; int[] squares; int side, across, lines, westX, southZ, atGround, atStill, wide, row = -1;
        void ReadSeen()
        {
            if (!assets.citySeen) return; var b = assets.citySeen.bytes; int I(int k) => System.BitConverter.ToInt32(b, k * 4); if (I(0) != 0x4E454553 || I(6) != flat.Length || I(7) != ground.Length || I(8) != still.Length) { Debug.LogWarning("What is seen does not fit the city"); return; }
            side = I(1); across = I(2); lines = I(3); westX = I(4); southZ = I(5); atGround = (I(6) + 7) / 8 * 8; atStill = atGround + (I(7) + 7) / 8 * 8; wide = (atStill + (I(8) + 7) / 8 * 8) / 8; squares = new int[across * lines]; System.Buffer.BlockCopy(b, 40, squares, 0, squares.Length * 4); rows = new byte[I(9) * wide]; System.Buffer.BlockCopy(b, 40 + squares.Length * 4, rows, 0, rows.Length); if (!Application.isEditor) Resources.UnloadAsset(assets.citySeen);
        }
        /// <summary>For tests: draw what is hidden as well.</summary>
        [System.NonSerialized] public bool whole;
        int RowAt(Vector3 p) { if (rows == null || whole || p.y > 5) return -1; int x = Mathf.FloorToInt((p.x - westX) / side), z = Mathf.FloorToInt((p.z - southZ) / side); return x < 0 || z < 0 || x >= across || z >= lines ? -1 : squares[z * across + x]; }
        bool Seen(int bit) => row < 0 || (rows[row * wide + (bit >> 3)] >> (bit & 7) & 1) != 0;

        void Pieces(Vector3 p, int from, float zoom)
        {
            float full = 100 * reach * zoom, all = 1100 * Mathf.Max(.62f, reach) * zoom, dark = 150 * Mathf.Min(1.1f, reach), small = 155 * reach * zoom; void Step(Renderer[] l, float most, int bit) { most *= most; for (int i = from; i < l.Length; i += 4) { var r = l[i]; if (!r) continue; bool on = r.bounds.SqrDistance(p) < most && Seen(bit + i); if (r.enabled != on) r.enabled = on; } }
            Step(ground, 900 * Mathf.Max(.7f, reach) * zoom, atGround); Step(still, small, atStill);
            // A house is there twice: with deep windows, and flat. Near by the flat one only throws the shadow.
            for (int i = from; i < flat.Length; i += 4) { var f = fine[i]; var r = flat[i]; float d = Mathf.Sqrt(r.bounds.SqrDistance(p)); bool there = Seen(i), deep = there && d < (f.enabled ? full * 1.06f : full); if (f.enabled != deep) f.enabled = deep; var cast = deep || !there ? ShadowCastingMode.ShadowsOnly : d < dark ? ShadowCastingMode.On : ShadowCastingMode.Off; if (r.shadowCastingMode != cast) r.shadowCastingMode = cast; bool on = d < (there ? all : dark); if (r.enabled != on) r.enabled = on; }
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
            var p = cam.transform.position; float zoom = Mathf.Min(1.5f, 58f / Mathf.Max(20, cam.fieldOfView)); if ((p - lastLook).sqrMagnitude > 1600) { All(p); lastLook = p; } else { int was = row; row = RowAt(p); if (row != was) for (int i = 0; i < 4; i++) Pieces(p, i, zoom); else Pieces(p, turn, zoom); turn = (turn + 1) & 3; if (kinds.Count > 0) { Near(kinds[kindTurn], p); kindTurn = (kindTurn + 1) % kinds.Count; } lastLook = p; Stand(p); }
            GeometryUtility.CalculateFrustumPlanes(cam, sides); calls = copies = 0; var white = Vector4.one; var lampState = new Vector4(night ? 9 : 0, 0, 0, 0); float grow = Mathf.Min(1.2f, reach);
            if (shade != null) shade.n = 0; foreach (var k in kinds)
            {
                var h = k.heap; h.n = 0; if (k.other != null) k.other.n = 0; float far = k.far * grow * zoom, swap = k.swap * grow * zoom; far *= far; swap *= swap; bool lights = k.name == "light"; foreach (int i in k.near)
                {
                    if (k.gone != null && k.gone[i]) continue; var s = k.spot[i]; float d = (s - p).sqrMagnitude; if (d > far) continue; if (k.other != null && d < 4900) shade.Add(k.at[i], white, white); if (!Seen(s + Vector3.up * (k.high * .5f), k.high * .6f + (k.cast && d < 900 ? 7 : 0))) continue; if (k.other != null && d > swap) k.other.Add(k.at[i], white, white); else h.Add(k.at[i], white, lights ? new Vector4(0, 0, 0, traffic != null ? traffic.Light((int)k.own[i], k.size[i] > 1.5f ? 1 : 0) : 2) : lampState);
                }
                if (debris != null && k.code >= 0) foreach (var o in debris.pieces) if (o.kind == k.code) { var q = new Quaternion(o.turn.X, o.turn.Y, o.turn.Z, o.turn.W); h.Add(Matrix4x4.TRS(F1Car.V(o.at) - q * Vector3.up * (Debris.Kinds[o.kind].high * o.size * .5f), q, Vector3.one * (lights ? 1 : o.size)), white, Vector4.zero); }
                Flush(h, p); if (k.other != null) Flush(k.other, p);
            }
            if (shade != null) Flush(shade, p);
            float carFar = 170 * grow * zoom, fine = 34 * grow * zoom; for (int i = 0; i < cars.Length; i++) cars[i].n = plain[i].n = dark[i].n = 0;
            foreach (int i in standing) { if (traffic.gone[i]) continue; ref var t = ref parked[i]; var s = F1Car.V(t.at); Car(Traffic.ModelOf(t.own, cars.Length), Traffic.ToneOf(t.own), s, parkedAt[i], new Vector4(0, .04f, 0, 0)); }
            if (traffic != null)
            {
                float blink = Mathf.Repeat(traffic.clock * 1.5f, 1) < .5f ? 1 : 0; bool Over(Traffic.Car c) { float x = p.x - c.at.X, z = p.z - c.at.Z, si = Mathf.Sin(c.heading), co = Mathf.Cos(c.heading), l = x * si + z * co; return p.y - c.at.Y < 3.2f && Mathf.Abs(x * co - z * si) < c.half + .4f && l < c.nose + .5f && l > c.tail - 1.1f; }
                // A car right under the eye would hide everything: it is not drawn as long as it is there.
                Matrix4x4 One(Traffic.Car c) { if (Over(c)) return Matrix4x4.zero; var s = F1Car.V(c.at); var m = Matrix4x4.TRS(s, Quaternion.Euler(0, c.heading * Mathf.Rad2Deg, 0) * Quaternion.Euler(-c.pitch * Mathf.Rad2Deg, 0, c.roll * Mathf.Rad2Deg), Vector3.one); bool stand = c.parked && !c.alarm; Car(c.model, c.tone, s, m, new Vector4(night && !stand ? 5 : 0, c.alarm ? blink * 2.4f : (night ? .5f : .05f) + c.brake * 2.6f, c.wheel, (c.alarm || c.blink != 0) ? blink * 2.5f : 0)); return m; }
                foreach (var c in traffic.cars) if (c.way != Traffic.Way.Off) One(c); foreach (var c in traffic.loose) One(c); bar.n = 0; int flash = (int)(traffic.clock * 9) & 3; foreach (var c in traffic.chase) { var m = One(c); if (!Over(c) && (F1Car.V(c.at) - p).sqrMagnitude < carFar * carFar && Seen(F1Car.V(c.at) + Vector3.up, 3)) bar.Add(m, white, new Vector4(0, 0, 0, flash == 0 ? 0 : flash == 2 ? 1 : 9)); } Flush(bar, p);
            }
            void Car(int model, int tone, Vector3 s, in Matrix4x4 m, Vector4 state) { float d = (s - p).magnitude; if (d > carFar || !Seen(s + Vector3.up * .7f, d < 40 ? 6 : 2.6f)) return; Vector4 paint = tone < 0 ? Patrol : (Vector4)Tones[tone % Tones.Length]; (d < fine ? cars : plain)[model].Add(m, paint, state); if (d < 70) dark[model].Add(m, paint, state); }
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
            if (h.n == 0) return; var m = with ? with : h.with ? h.with : assets.thing; bool own = m == assets.thing || m == assets.person; if (own) { h.block.SetVectorArray(Paint, h.paint); h.block.SetVectorArray(State, h.state); } var r = new RenderParams(m) { matProps = own ? h.block : null, shadowCastingMode = h.shadow, receiveShadows = true, worldBounds = new Bounds(p, Vector3.one * 740) }; Graphics.RenderMeshInstanced(r, h.mesh, 0, h.at, h.n); calls++; copies += h.n;
        }
    }
}
