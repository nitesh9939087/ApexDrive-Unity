using UnityEngine;

namespace ApexDrive
{
    /// <summary>
    /// What one sees of a blow: the body of the own car goes in where it was hit, and the paint is gone there. The shader bends the shape while it draws it (Racer.shader, Dents), so the meshes stay as they are
    /// in the memory of the graphics chip, nothing is copied and a dent costs nothing but a few numbers. Six dents at the most: what hits an old one again makes that one deeper.
    /// </summary>
    public sealed class Dents
    {
        const int Most = 6; const float Deepest = .30f, DeepestSide = .17f;
        static readonly int[] DentId = new int[Most], PushId = new int[Most]; static readonly int X = Shader.PropertyToID("_HullX"), Y = Shader.PropertyToID("_HullY"), Z = Shader.PropertyToID("_HullZ");
        static Dents() { for (int i = 0; i < Most; i++) { DentId[i] = Shader.PropertyToID("_Dent" + i); PushId[i] = Shader.PropertyToID("_Push" + i); } }

        /// <summary>The dents of one car. at: middle and how far it reaches; push: where the middle goes, and how scratched it is.</summary>
        public sealed class Marks { public readonly Vector4[] at = new Vector4[Most], push = new Vector4[Most]; public int count; }

        Material coat; Transform hull; Marks marks; Vector3 size;

        /// <summary>Another car, or the same one made anew: its dents are on it at once. half, wide: half of its length and of its width.</summary>
        public void On(F1Car car, Marks marks)
        {
            this.marks = marks; coat = null; hull = car && car.Look ? car.Look.hull : null; if (!hull) return; size = new Vector3(car.Sim.spec.halfWidth, car.Sim.spec.roof, car.Sim.spec.halfLength);
            // The paint of the body is a material of its own for each car. A car with another shader, like the Formula car, shows no dents.
            foreach (var r in hull.GetComponentsInChildren<MeshRenderer>(true)) { var m = r.sharedMaterial; if (m && m.name == "Coat" && m.HasProperty(DentId[0])) { coat = m; break; } } Write();
        }

        /// <summary>A blow at a place of the world, which pushed the car that way with so many metres per second.</summary>
        public void Blow(Vector3 at, Vector3 way, float power)
        {
            if (!hull) return; var p = hull.InverseTransformPoint(at); way = hull.InverseTransformDirection(way); way.y *= .3f; if (way.sqrMagnitude < .01f) return; Put(p, way.normalized, power);
        }

        void Put(Vector3 p, Vector3 way, float power)
        {
            if (marks == null) return; bool front = Mathf.Abs(way.z) > .9f; float wide = Mathf.Clamp(.40f + .022f * power, .45f, .95f), deep = Mathf.Clamp(.02f + .0125f * (power - 3), .03f, Deepest) * (Mathf.Abs(way.x) > .7f ? DeepestSide / Deepest : 1);
            // Flat against a wall the whole front goes in, not one corner of it. And never above the bonnet: glass does not bend.
            if (front) { p.x *= .4f; wide *= 1.35f; } p.x = Mathf.Clamp(p.x, -size.x, size.x); p.z = Mathf.Clamp(p.z, -size.z, size.z); p.y = Mathf.Clamp(p.y, .36f, Mathf.Max(.5f, size.y * .5f)); float worn = Mathf.Clamp01(.25f + power / 22);
            int k = -1; float best = float.MaxValue; for (int i = 0; i < marks.count; i++) { float d = ((Vector3)marks.at[i] - p).magnitude / marks.at[i].w; if (Vector3.Dot(((Vector3)marks.push[i]).normalized, way) < .3f) d += .6f; if (d < best) { best = d; k = i; } }
            if (marks.count < Most && best > .5f) { k = marks.count++; marks.at[k] = new Vector4(p.x, p.y, p.z, wide); var by = way * deep; marks.push[k] = new Vector4(by.x, by.y, by.z, worn); }
            else
            {
                // An old dent takes it: a little nearer to the new place, as wide as the wider of both, and deeper.
                var at = marks.at[k]; var had = (Vector3)marks.push[k]; float most = Mathf.Abs(way.x) > .7f ? DeepestSide : Deepest; var mid = Vector3.Lerp(at, p, Mathf.Clamp01(.5f - .3f * (best - .5f))); var by = had + way * (deep * .6f); by = Vector3.ClampMagnitude(by, Mathf.Max(most, had.magnitude));
                marks.at[k] = new Vector4(mid.x, mid.y, mid.z, Mathf.Max(at.w, wide)); marks.push[k] = new Vector4(by.x, by.y, by.z, Mathf.Max(marks.push[k].w, worn));
            }
            Write();
        }

        /// <summary>A car that was left broken on another day: where the blows were nobody has written down, only how many they must have been.</summary>
        public void Old(float health, int seed)
        {
            if (marks == null || marks.count > 0 || health > .93f) return; float bad = 1 - health; int many = Mathf.Clamp(1 + (int)(bad * 6), 1, Most); for (int i = 0; i < many; i++)
            {
                int k = (i * 5 + seed) % 6; float side = (seed + i & 1) == 0 ? 1 : -1, power = 5 + 15 * bad; switch (k)
                {
                    case 0: Put(new Vector3(side * size.x * .8f, .5f, size.z * .95f), new Vector3(-side * .45f, 0, -.89f), power); break; case 1: Put(new Vector3(side * size.x, .6f, -.2f), new Vector3(-side, 0, 0), power * .7f); break; case 2: Put(new Vector3(-side * size.x * .8f, .55f, -size.z * .95f), new Vector3(side * .4f, 0, .92f), power * .8f); break;
                    case 3: Put(new Vector3(0, .5f, size.z), new Vector3(0, 0, -1), power * .8f); break; case 4: Put(new Vector3(-side * size.x, .6f, size.z * .55f), new Vector3(side * .97f, 0, -.2f), power * .7f); break; default: Put(new Vector3(side * size.x * .95f, .6f, -size.z * .6f), new Vector3(-side * .97f, 0, .2f), power * .7f); break;
                }
            }
        }

        /// <summary>As new: from the workshop.</summary>
        public void Away() { if (marks == null) return; marks.count = 0; Write(); }
        /// <summary>Repaired in part: the dents are still there, but flatter.</summary>
        public void Flatter(float much) { if (marks == null) return; for (int i = 0; i < marks.count; i++) marks.push[i] *= much; Write(); }

        void Write()
        {
            if (!coat || marks == null) return; for (int i = 0; i < Most; i++) { coat.SetVector(DentId[i], i < marks.count ? marks.at[i] : Vector4.zero); coat.SetVector(PushId[i], i < marks.count ? marks.push[i] : Vector4.zero); } Step();
        }
        /// <summary>Every picture while there are dents: where the hull is now, so that doors and lids, which have a middle of their own, know where they belong.</summary>
        public void Step() { if (!coat || !hull || marks == null || marks.count == 0) return; var m = hull.worldToLocalMatrix; coat.SetVector(X, m.GetRow(0)); coat.SetVector(Y, m.GetRow(1)); coat.SetVector(Z, m.GetRow(2)); }
        public int Count => marks == null ? 0 : marks.count;
        public void Free() { coat = null; hull = null; marks = null; }
    }
}
