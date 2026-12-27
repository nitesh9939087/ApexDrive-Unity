using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    /// <summary>Shows only what the viewer can make out: small things near by, coast with few or many triangles, palms with real leaves next to the road.</summary>
    [ExecuteAlways]
    public sealed class WorldView : MonoBehaviour
    {
        public GameAssets assets;
        public Renderer[] near, mid, net, coastFine, coastPlain, people, plants, large; public Transform sky, farLand;
        /// <summary>1 as made, less for weak phones.</summary>
        public float reach = 1; public int palmsNear = 26;
        Camera seen; int turn; Matrix4x4[][] palms; Vector4[][] looks; Vector3[][] spots; readonly Matrix4x4[] draw = new Matrix4x4[64]; readonly Vector4[] drawLook = new Vector4[64]; MaterialPropertyBlock block; static readonly int Look = Shader.PropertyToID("_Look");
        readonly List<int> close = new List<int>(64);

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Before; palms = null; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; }

        void Before(ScriptableRenderContext c, Camera cam)
        {
            if (cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView || cam.name == FilmFeature.Plain) return; var p = cam.transform.position; if (sky) sky.position = p; if (farLand) farLand.position = new Vector3(p.x, 0, p.z); if (cam != seen) { seen = cam; All(p); }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return; var p = cam.transform.position; float zoom = Mathf.Min(1.6f, 55f / Mathf.Max(20, cam.fieldOfView));
            // A sixth of the world is looked at in each picture.
            if (city == null) { Step(near, p, 125 * zoom, turn); Step(mid, p, 220 * zoom, turn); Step(net, p, 330 * zoom, turn); Step(people, p, 700 * zoom, turn); Step(plants, p, 520 * zoom, turn); Coast(p, zoom, turn); turn = (turn + 1) % 6; }
            Palms(p);
        }
        public void All(Vector3 p) { if (city != null) return; for (int i = 0; i < 6; i++) { Step(near, p, 125, i); Step(mid, p, 220, i); Step(net, p, 330, i); Step(people, p, 700, i); Step(plants, p, 520, i); Coast(p, 1, i); } }

        void Step(Renderer[] all, Vector3 p, float far, int from)
        {
            if (all == null) return; far *= reach; for (int i = from; i < all.Length; i += 6) { var r = all[i]; if (!r) continue; float d = r.bounds.SqrDistance(p); bool on = d < far * far; if (r.enabled != on && (on || d > far * far * 1.08f)) r.enabled = on; }
        }
        void Coast(Vector3 p, float zoom, int from)
        {
            float far = 150 * zoom * reach; for (int i = from; coastFine != null && i < coastFine.Length; i += 6) { if (!coastFine[i]) continue; bool on = coastFine[i].bounds.SqrDistance(p) < far * far; coastFine[i].enabled = on; if (coastPlain[i]) coastPlain[i].enabled = !on; }
        }

        City city; public Transform[] parts;
        /// <summary>The circuit goes, the city comes, or the other way round. Only its palms and its sky are looked after here.</summary>
        public void Show(City c) { if (city == c && palms != null) return; city = c; palms = null; if (parts != null) foreach (var t in parts) if (t) t.gameObject.SetActive(c == null); }

        void Load()
        {
            if (city != null)
            {
                palms = new Matrix4x4[2][]; looks = new Vector4[2][]; spots = new Vector3[2][]; block = new MaterialPropertyBlock(); var all = city.Things["palm"];
                for (int k = 0; k < 2; k++)
                {
                    // The same choice as in Tools/street.py: date palms and fan palms, two pictures of each.
                    var a = System.Array.FindAll(all, t => (t.own < .5f ? 1 : 0) == k); int n = a.Length; palms[k] = new Matrix4x4[n]; looks[k] = new Vector4[n]; spots[k] = new Vector3[n];
                    for (int i = 0; i < n; i++) { float size = (k == 1 ? 11f / 15.181f : 7.6f / 11.15f) * a[i].size; spots[k][i] = F1Car.V(a[i].at) + Vector3.down * .05f; palms[k][i] = Matrix4x4.TRS(spots[k][i], Quaternion.Euler(0, a[i].own * 720, 0), Vector3.one * size); looks[k][i] = new Vector4((k == 1 ? 8 : 6) + (int)(a[i].own * 20) % 2, a[i].own * 11 % 1 * 2 - 1, a[i].own, 0); }
                }
                return;
            }
            var d = PlantData.Read(assets.plants.text); palms = new Matrix4x4[2][]; looks = new Vector4[2][]; spots = new Vector3[2][]; block = new MaterialPropertyBlock();
            for (int k = 0; k < 2; k++)
            {
                int n = d.palms[k].Count; palms[k] = new Matrix4x4[n]; looks[k] = new Vector4[n]; spots[k] = new Vector3[n];
                for (int i = 0; i < n; i++) { var a = d.palms[k][i]; spots[k][i] = new Vector3(a[0], a[1], a[2]); palms[k][i] = Matrix4x4.TRS(spots[k][i], Quaternion.Euler(0, a[5] * 360, 0), Vector3.one * a[3]); looks[k][i] = new Vector4(a[7], a[6], a[5], 0); }
            }
        }
        /// <summary>Palms near the viewer get real leaves; the pictures of the same palms, further away, are left out by their shader.</summary>
        void Palms(Vector3 p)
        {
            if (!assets || !assets.palm || assets.palms == null || assets.palms.Length < 2) return; if (palms == null) Load(); float far = PalmReach * reach;
            for (int k = 0; k < 2; k++)
            {
                int n = 0; var s = spots[k]; for (int i = 0; i < s.Length && n < draw.Length; i++) { if ((s[i] - p).sqrMagnitude > far * far) continue; draw[n] = palms[k][i]; drawLook[n++] = looks[k][i]; } if (n == 0) continue;
                block.Clear(); block.SetVectorArray(Look, drawLook); var r = new RenderParams(assets.palm) { matProps = block, shadowCastingMode = ShadowCastingMode.On, receiveShadows = false, worldBounds = new Bounds(p, Vector3.one * far * 2.2f) }; Graphics.RenderMeshInstanced(r, assets.palms[k], 0, draw, n);
            }
            Shader.SetGlobalFloat(PalmFar, far);
        }
        public const float PalmReach = 75; static readonly int PalmFar = Shader.PropertyToID("_ApexPalmFar");
    }
}
