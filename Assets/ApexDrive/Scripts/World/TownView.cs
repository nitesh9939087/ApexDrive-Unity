using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>
    /// The life of the streets on the screen: cars and people of Core/Streets.cs. Cars that are near have a body that can be hit; who is hit is pushed away as his weight says,
    /// and finds back to his lane by himself. People cannot be hurt: they jump aside, and nothing of them is in the way of a car.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class TownView : MonoBehaviour
    {
        public const float Beat = .02f; public Streets streets { get; private set; } public Human.Wardrobe clothes { get; private set; } TrafficView cars; readonly Mover[] shown = new Mover[Streets.MostCars + 1]; readonly Human[] people = new Human[Streets.MostSouls + 6]; readonly int[] bornAs = new int[Streets.MostSouls + 6]; readonly Vector3[] was = new Vector3[Streets.MostSouls + 6], now = new Vector3[Streets.MostSouls + 6]; readonly float[] way = new float[Streets.MostSouls + 6]; float stepAt; int tick;
        sealed class Hull { public Rigidbody body; public BoxCollider box; public int of = -1, born; public Knock knock; } readonly Hull[] hulls = new Hull[8]; static readonly Mover nobody = new Mover();

        public static TownView Make(GameAssets a, Transform to, OpenMap map, Folk folk)
        {
            var o = new GameObject("Town"); o.transform.SetParent(to, false); var t = o.AddComponent<TownView>(); t.streets = new Streets(map, System.Environment.TickCount & 1023); t.clothes = new Human.Wardrobe(a, folk); t.streets.looks = folk.people.Count; t.cars = TrafficView.Make(a, o.transform); for (int i = 0; i < t.hulls.Length; i++) t.hulls[i] = t.NewHull(i); return t;
        }
        public void Begin() { gameObject.SetActive(true); streets.Clear(); for (int i = 0; i < Streets.MostCars; i++) shown[i] = streets.cars[i]; shown[Streets.MostCars] = nobody; cars.Show(shown, streets.map, Beat); foreach (var p in people) if (p) p.gameObject.SetActive(false); for (int i = 0; i < bornAs.Length; i++) bornAs[i] = -1; }
        public void Close() { streets.Clear(); cars.Close(); foreach (var h in hulls) Empty(h); foreach (var p in people) if (p) p.gameObject.SetActive(false); gameObject.SetActive(false); }
        /// <summary>How many of them this phone can carry. quality: 0 to 3; with: others drive here too, then the cars come from the server, or there are none when it is too old for that, because each phone would have its own.</summary>
        public void Much(int quality, bool with) { int most = quality <= 0 ? 7 : quality == 1 ? 11 : quality == 2 ? 15 : 20; streets.Lead(with && live); shows = most; streets.wantCars = with ? 0 : most; streets.wantSouls = quality <= 0 ? 7 : quality == 1 ? 12 : quality == 2 ? 18 : 26; if (with && !live) foreach (var c in streets.cars) c.on = false; }
        /// <summary>The server lets the cars of this world drive, the same ones for everybody: feed puts them where they are after each step, struck tells of one that somebody has run into. See Race/OpenLife.cs.</summary>
        public bool live; public System.Action feed; public System.Action<int, Vector3, float> struck; /// <summary>So many cars this phone can show.</summary>
        public int shows { get; private set; } = 15;

        Hull NewHull(int i)
        {
            var o = new GameObject("Hull " + i); o.transform.SetParent(transform, false); var b = o.AddComponent<Rigidbody>(); b.useGravity = false; b.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; b.interpolation = RigidbodyInterpolation.None; b.sleepThreshold = 0; var h = new Hull { body = b, box = o.AddComponent<BoxCollider>(), knock = o.AddComponent<Knock>() }; o.SetActive(false); return h;
        }
        static void Empty(Hull h) { h.of = -1; if (h.body.gameObject.activeSelf) h.body.gameObject.SetActive(false); }
        static Vector3 Speed(Rigidbody b)
        {
#if UNITY_6000_0_OR_NEWER
            return b.linearVelocity;
#else
            return b.velocity;
#endif
        }
        static void Speed(Rigidbody b, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            b.linearVelocity = v;
#else
            b.velocity = v;
#endif
        }

        /// <summary>Every physics step; the streets move in every second one. True when they did.</summary>
        public bool Tick(Vector3 eye, Vector3 ahead, Vector3 car)
        {
            bool go = (++tick & 1) == 0; if (go)
            {
                Feel(); cars.Before(); streets.Step(new N.Vector3(eye.x, eye.y, eye.z), new N.Vector3(ahead.x, ahead.y, ahead.z), Beat); if (streets.led) feed(); shown[Streets.MostCars] = streets.broken ?? nobody; if (streets.broken != null) streets.broken.brake = Time.time % .9f < .45f ? 1 : 0; cars.After(); stepAt = Time.fixedTime; for (int i = 0; i < people.Length; i++) { var s = streets.souls[i]; if (!s.on) continue; var p = F1Car.V(s.place); was[i] = bornAs[i] == s.born ? now[i] : p; now[i] = p; if (bornAs[i] != s.born) { bornAs[i] = s.born; way[i] = s.way; if (people[i]) people[i].gameObject.SetActive(false); } }
            }
            Bodies(car, go); return go;
        }

        // Cars that somebody has hit: where their body is now, and when they stand still they drive on.
        void Feel()
        {
            foreach (var h in hulls)
            {
                if (h.of < 0 || h.of == Streets.MostCars) continue; var m = streets.cars[h.of]; if (!m.on || m.born != h.born) { Empty(h); continue; } if (h.knock.hit > 0) { m.loose = true; m.looseFor = Mathf.Max(m.looseFor, streets.led ? .55f : 1.1f + Mathf.Min(1.5f, h.knock.hit * .12f)); if (streets.led) struck(h.of, Speed(h.body), h.body.angularVelocity.y); h.knock.hit = 0; }
                if (!m.loose) continue; var b = h.body; var f = b.transform.forward; m.place = new N.Vector3(b.position.x, streets.map.Height(b.position.x, b.position.z, b.position.y + 1), b.position.z); m.ahead = new N.Vector3(f.x, 0, f.z); var v = Speed(b); m.roll += Vector3.Dot(v, f) * Beat / m.ride.radius; float k = Mathf.Exp(-2.6f * Beat); Speed(b, v * k); b.angularVelocity *= k;
            }
        }
        void Bodies(Vector3 car, bool go)
        {
            if (go && tick % 10 == 0) for (int i = 0; i < shown.Length; i++)
            {
                var m = shown[i]; if (!m.on) continue; float d = (F1Car.V(m.place) - car).sqrMagnitude; if (d > 55 * 55) continue; bool has = false; foreach (var h in hulls) if (h.of == i && h.born == m.born) has = true; if (has) continue; Hull free = null; float far = d; foreach (var h in hulls) { if (h.of < 0) { free = h; break; } if (streets.cars.Length > h.of && streets.cars[h.of].loose) continue; float e = (h.body.position - car).sqrMagnitude; if (e > far + 60) { far = e; free = h; } } if (free == null || d < 3.2f * 3.2f) continue;
                free.of = i; free.born = m.born; free.knock.hit = 0; var r = m.ride; free.box.size = new Vector3(r.wide * 2, r.high - .25f, r.half * 2); free.box.center = new Vector3(0, r.high * .5f + .12f, 0); bool still = i == Streets.MostCars; var g = free.body.gameObject; var at = F1Car.V(m.place); var q = Quaternion.LookRotation(F1Car.V(m.ahead)); g.transform.SetPositionAndRotation(at, q); g.SetActive(true); free.body.isKinematic = still; free.body.mass = r.mass; free.body.position = at; free.body.rotation = q; if (!still) { Speed(free.body, F1Car.V(m.ahead) * m.speed); free.body.angularVelocity = Vector3.zero; }
            }
            foreach (var h in hulls)
            {
                if (h.of < 0) continue; var m = shown[h.of]; if (!m.on || m.born != h.born || (h.body.position - car).sqrMagnitude > 75 * 75) { if (m.on && m.loose && m.born == h.born && h.of < Streets.MostCars) continue; Empty(h); continue; } if (h.of == Streets.MostCars || m.loose || !go) continue; var b = h.body; var to = F1Car.V(m.place); var gap = to - b.position; if (gap.sqrMagnitude > 9) { b.position = to; gap = Vector3.zero; } b.position = new Vector3(b.position.x, to.y, b.position.z); gap.y = 0; Speed(b, gap / Beat); var q = Quaternion.LookRotation(F1Car.V(m.ahead)); float a = Mathf.DeltaAngle(b.rotation.eulerAngles.y, q.eulerAngles.y); b.angularVelocity = new Vector3(0, a * Mathf.Deg2Rad / Beat, 0);
            }
        }

        void Update()
        {
            var cam = Camera.main; if (!cam || streets == null) return; var eye = cam.transform.position; float k = Mathf.Clamp01((Time.time - stepAt) / Beat), dt = Time.deltaTime; int made = 0; for (int i = 0; i < people.Length; i++)
            {
                var s = streets.souls[i]; var h = people[i]; bool on = s.on && bornAs[i] == s.born; if (!on) { if (h && h.gameObject.activeSelf) h.gameObject.SetActive(false); continue; } if (!h) { if (made++ > 0) continue; h = people[i] = Human.Make(clothes, transform, "Person " + i, s.who); } if (!h.gameObject.activeSelf) { h.Dress(s.who); h.gameObject.SetActive(true); h.mime.Play(s.act, 0); }
                way[i] += Mathf.DeltaAngle(way[i] * Mathf.Rad2Deg, s.way * Mathf.Rad2Deg) * Mathf.Deg2Rad * (1 - Mathf.Exp(-14 * dt)); var p = Vector3.Lerp(was[i], now[i], k); h.transform.SetPositionAndRotation(p, Quaternion.Euler(0, way[i] * Mathf.Rad2Deg, 0)); h.mime.Play(s.act); h.Step(dt, s.speed, (p - eye).magnitude * cam.fieldOfView / 60);
            }
        }
        /// <summary>What stands in the way of who walks: cars of the town that are near.</summary>
        public int Blocks(Vector3 at, Block[] to, int n) { foreach (var m in shown) { if (n >= to.Length) break; if (!m.on || (F1Car.V(m.place) - at).sqrMagnitude > 12 * 12) continue; to[n++] = new Block { x = m.place.X, y = m.place.Y, z = m.place.Z, way = Mathf.Atan2(m.ahead.X, m.ahead.Z), wide = m.ride.wide, half = m.ride.half, high = m.ride.high, speedX = m.ahead.X * m.speed, speedZ = m.ahead.Z * m.speed }; } return n; }
        void OnDestroy() => clothes?.Free();

        /// <summary>Notes how hard a car of the town was hit, and by what.</summary>
        sealed class Knock : MonoBehaviour { public float hit; void OnCollisionEnter(Collision c) { hit = Mathf.Max(hit, .5f + c.relativeVelocity.magnitude); } void OnCollisionStay(Collision c) { hit = Mathf.Max(hit, .1f); } }
    }
}
