using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexDrive
{
    using N = System.Numerics;

    /// <summary>
    /// One person on the screen: 22 bones that follow a Mime, and a skin with two steps of detail. Shapes and paints are shared by all who look alike.
    /// Who is far away is posed less often, and nobody is posed whom the camera does not see.
    /// </summary>
    public sealed class Human : MonoBehaviour
    {
        /// <summary>All shapes, made once from people.bytes: the numbers are read on another thread while the land is made.</summary>
        public sealed class Wardrobe
        {
            public readonly Folk folk; readonly GameAssets a; readonly Mesh[,] shapes; readonly Material[] coats;
            public Wardrobe(GameAssets a, Folk folk) { this.a = a; this.folk = folk; shapes = new Mesh[folk.people.Count, 2]; coats = new Material[folk.people.Count]; }
            public int Count => folk.people.Count;
            public Material Coat(int who) { if (!coats[who]) { coats[who] = new Material(a.person) { name = "Folk " + folk.people[who].name, hideFlags = HideFlags.DontSave }; coats[who].SetTexture("_Main", a.clothes[who]); } return coats[who]; }
            public Mesh Of(int who, int level)
            {
                if (shapes[who, level]) return shapes[who, level]; var p = folk.people[who]; var s = level == 0 ? p.fine : p.coarse; int n = s.at.Length; var m = new Mesh { name = p.name + (level == 0 ? " fine" : " coarse"), hideFlags = HideFlags.DontSave }; var at = new Vector3[n]; var nn = new Vector3[n]; var uv = new Vector2[n]; var w = new BoneWeight[n];
                for (int i = 0; i < n; i++)
                {
                    at[i] = F1Car.V(s.at[i]); nn[i] = F1Car.V(s.n[i]); uv[i] = new Vector2(s.uv[i].X, s.uv[i].Y); int q = i * 4; float all = s.weights[q] + s.weights[q + 1] + s.weights[q + 2] + s.weights[q + 3]; if (all < 1) all = 1;
                    // Unity wants the heaviest bone first.
                    int b0 = 0; for (int k = 1; k < 4; k++) if (s.weights[q + k] > s.weights[q + b0]) b0 = k; byte B(int k) => s.bones[q + (k == 0 ? b0 : k == b0 ? 0 : k)]; float W(int k) => s.weights[q + (k == 0 ? b0 : k == b0 ? 0 : k)] / all; w[i] = new BoneWeight { boneIndex0 = B(0), boneIndex1 = B(1), boneIndex2 = B(2), boneIndex3 = B(3), weight0 = W(0), weight1 = W(1), weight2 = W(2), weight3 = W(3) };
                }
                m.vertices = at; m.normals = nn; m.uv = uv; m.boneWeights = w; var bind = new Matrix4x4[Folk.Bones]; for (int b = 0; b < Folk.Bones; b++) bind[b] = Matrix4x4.Translate(-F1Car.V(p.joints[b])); m.bindposes = bind; m.triangles = s.faces; m.RecalculateBounds(); return shapes[who, level] = m;
            }
            public void Free() { foreach (var m in shapes) if (m) Destroy(m); foreach (var c in coats) if (c) Destroy(c); }
        }

        Wardrobe all; Transform[] bones; SkinnedMeshRenderer skin; public Mime mime { get; private set; } public int who { get; private set; } = -1; int level = -1, beat, own; float owed; static int made; Vector3 root; public Transform hand => bones[Folk.RightHand]; public Transform head => bones[Folk.Head];

        public static Human Make(Wardrobe all, Transform to, string name, int who)
        {
            var o = new GameObject(name); o.transform.SetParent(to, false); var h = o.AddComponent<Human>(); h.all = all; h.own = made++; h.bones = new Transform[Folk.Bones]; for (int i = 0; i < Folk.Bones; i++) { var b = new GameObject("Bone " + i).transform; b.SetParent(i == 0 ? o.transform : h.bones[all.folk.parent[i]], false); h.bones[i] = b; }
            var s = new GameObject("Skin"); s.transform.SetParent(o.transform, false); h.skin = s.AddComponent<SkinnedMeshRenderer>(); h.skin.bones = h.bones; h.skin.rootBone = h.bones[0]; h.skin.updateWhenOffscreen = false; h.skin.shadowCastingMode = ShadowCastingMode.On; h.skin.receiveShadows = true; h.skin.lightProbeUsage = LightProbeUsage.Off; h.skin.reflectionProbeUsage = ReflectionProbeUsage.Off; h.skin.quality = SkinQuality.Bone4; h.Dress(who); return h;
        }

        /// <summary>Another person with the same body parts: clothes, hair, height.</summary>
        public void Dress(int who)
        {
            who = Mathf.Clamp(who, 0, all.Count - 1); if (who == this.who) return; this.who = who; var p = all.folk.people[who]; for (int b = 0; b < Folk.Bones; b++) { int u = all.folk.parent[b]; bones[b].localPosition = F1Car.V(u < 0 ? p.joints[b] : p.joints[b] - p.joints[u]); } root = F1Car.V(p.joints[0]); mime = new Mime(all.folk, p.body, own * .37f % 2); level = -1; skin.sharedMaterial = all.Coat(who); Detail(0); skin.localBounds = new Bounds(new Vector3(0, -.05f, 0), new Vector3(1.9f, 2.1f, 1.9f)); owed = 0; mime.Step(0); Pose();
        }
        void Detail(int l) { if (l == level) return; level = l; skin.sharedMesh = all.Of(who, l); }

        /// <summary>One picture further. speed: metres a second over the ground, for walking; far: metres to the eye.</summary>
        public void Step(float dt, float speed, float far, float pace = 1)
        {
            owed += dt; Detail(far < (level == 0 ? 15 : 12) ? 0 : 1); bool dark = far < 45; if (skin.shadowCastingMode == ShadowCastingMode.On != dark) skin.shadowCastingMode = dark ? ShadowCastingMode.On : ShadowCastingMode.Off; int every = far < 22 ? 1 : far < 50 ? 2 : 3; if ((++beat + own) % every != 0) return; mime.Step(Mathf.Min(owed, .2f), speed, pace); owed = 0; if (skin.isVisible || far < 8) Pose();
        }
        void Pose() { bones[0].localPosition = root + F1Car.V(mime.hips); for (int i = 0; i < Folk.Bones; i++) { ref var q = ref mime.turns[i]; bones[i].localRotation = new Quaternion(q.X, q.Y, q.Z, q.W); } }
        public void Glow(bool on) { if (on == glowing) return; glowing = on; skin.sharedMaterial = on ? lit ? lit : lit = new Material(all.Coat(who)) { hideFlags = HideFlags.DontSave } : all.Coat(who); if (on) { lit.SetTexture("_Main", all.Coat(who).GetTexture("_Main")); lit.SetColor("_Glow", new Color(1, .72f, .12f)); } } bool glowing; Material lit;
        void OnDestroy() { if (lit) Destroy(lit); }
    }
}
