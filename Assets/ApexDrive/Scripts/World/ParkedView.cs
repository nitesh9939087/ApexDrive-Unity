using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>
    /// Cars that stand at the kerb are part of the shape of the town, with few triangles (Core/Parked.cs). Over the few that are next to the viewer this lays the shape of the traffic,
    /// with its glass, lamps and paint; it is a little larger, so nothing of the plain one looks out. Shadows still come from the plain ones.
    /// </summary>
    public sealed class ParkedView : MonoBehaviour
    {
        const float Near = 34, Fine = 17; const int Most = 8;
        sealed class Slot { public GameObject on; public MeshFilter shape; public MeshRenderer body; public Material coat, skin; public Transform shade; public int of = -1; public bool fine; public Mesh near, mid; }
        readonly Slot[] slots = new Slot[Most]; readonly List<int> cars = new List<int>(); readonly int[] best = new int[Most]; readonly float[] bestAt = new float[Most]; readonly Dictionary<string, Mesh> shapes = new Dictionary<string, Mesh>(); readonly Dictionary<string, Ride> rides = new Dictionary<string, Ride>(); OpenMap map; GameAssets assets;
        static readonly int PaintId = Shader.PropertyToID("_Paint"), SecondId = Shader.PropertyToID("_Second"), Body = Shader.PropertyToID("_Body");

        public static ParkedView Make(GameAssets a, Transform to, OpenMap map)
        {
            var o = new GameObject("Cars that stand"); o.transform.SetParent(to, false); var v = o.AddComponent<ParkedView>(); v.map = map; v.assets = a; foreach (var m in a.rides) v.shapes[m.name] = m; foreach (var r in Rides.All) v.rides[r.id] = r; var all = map.Fittings.all; for (int i = 0; i < all.Count; i++) if (all[i].what == Fit.Car) v.cars.Add(i); return v;
        }
        public void Close() { foreach (var s in slots) if (s != null && s.of >= 0) { s.of = -1; s.on.SetActive(false); } gameObject.SetActive(false); }

        Slot New(int i)
        {
            var s = new Slot { on = new GameObject("Standing " + i) }; s.on.transform.SetParent(transform, false); s.coat = new Material(assets.racer) { name = "Standing" }; s.skin = new Material(assets.traffic) { name = "Standing with a picture" }; var b = CarLook.Part(s.on.transform, "Body", shapes["sedan 0 near"], s.coat, ShadowCastingMode.Off);
            s.shape = b.GetComponent<MeshFilter>(); s.body = b.GetComponent<MeshRenderer>(); s.shade = CarLook.Shade(s.on.transform, assets.shade, 2, 4, .82f); foreach (var m in new[] { s.coat, s.skin }) { m.SetVector(RacerLook.Rim, new Vector4(.3f, .3f, .31f, 0)); m.SetVector(Body, Vector4.zero); m.SetVector(RacerLook.Motion, Vector4.zero); m.SetFloat(RacerLook.Alone, 0); } return s;
        }

        /// <summary>A few times each second. zoom: degrees of the lens; most: so many of them this phone can carry.</summary>
        public void Look(Vector3 eye, float zoom, int most)
        {
            most = Mathf.Min(most, Most); float k = zoom / 60; k *= k; int n = 0; var all = map.Fittings.all; foreach (int i in cars)
            {
                var at = all[i].at; float x = at.X - eye.x, y = at.Y - eye.y, z = at.Z - eye.z, d = (x * x + y * y + z * z) * k; if (d > Near * Near || n == most && d >= bestAt[n - 1]) continue;
                int p = n < most ? n++ : n - 1; while (p > 0 && bestAt[p - 1] > d) { best[p] = best[p - 1]; bestAt[p] = bestAt[p - 1]; p--; } best[p] = i; bestAt[p] = d;
            }
            foreach (var s in slots) { if (s == null || s.of < 0) continue; bool stays = false; for (int j = 0; j < n; j++) if (best[j] == s.of) stays = true; if (!stays) { s.of = -1; s.on.SetActive(false); } }
            for (int j = 0; j < n; j++)
            {
                Slot mine = null, free = null; for (int i = 0; i < Most; i++) { var s = slots[i]; if (s != null && s.of == best[j]) { mine = s; break; } if (free == null && (s == null || s.of < 0)) free = s ?? (slots[i] = New(i)); } if (mine == null) { if (free == null) break; Dress(mine = free, best[j]); }
                bool fine = bestAt[j] < (mine.fine ? 1.3f : 1) * Fine * Fine; if (fine != mine.fine) { mine.fine = fine; mine.shape.sharedMesh = fine ? mine.near : mine.mid; }
            }
        }
        void Dress(Slot s, int i)
        {
            var f = map.Fittings.all[i]; var p = Parked.All[f.look]; var r = rides[p.id]; string name = p.id + (f.look == Parked.Truck ? " 1" : " 0"); s.of = i; s.near = shapes[name + " near"]; s.mid = r.painted ? shapes[name + " mid"] : s.near; s.fine = false; s.shape.sharedMesh = s.mid; var m = r.painted ? s.coat : s.skin; s.body.sharedMaterial = m;
            if (r.painted) { m.SetVector(PaintId, Paint(f.hue)); m.SetVector(SecondId, new Vector4(.018f, .018f, .02f, .2f)); } else { m.SetVector(PaintId, new Vector4(1, 1, 1, 0)); m.SetVector(SecondId, new Vector4(1, 1, 1, 0)); } m.SetVector(RacerLook.Front, new Vector4(r.frontX, r.radius, r.frontZ, r.radius)); m.SetVector(RacerLook.Rear, new Vector4(r.rearX, r.radius, r.rearZ, r.radius));
            Stretch.Stood(map, f.at, f.way, p.half, out var mid, out _, out var y, out var z); s.on.transform.SetPositionAndRotation(F1Car.V(mid), Quaternion.LookRotation(F1Car.V(z), F1Car.V(y))); s.shade.localScale = new Vector3(r.wide * 2 + .3f, 1, r.half * 2 + .45f); s.on.SetActive(true);
        }
        static Vector4 Paint(int hue) { var c = Stretch.ParkedPaint(hue); return new Vector4(c.X, c.Y, c.Z, .42f); }
        void OnDestroy() { foreach (var s in slots) if (s != null) { Destroy(s.coat); Destroy(s.skin); } }
    }
}
