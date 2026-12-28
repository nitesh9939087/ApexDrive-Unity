using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Time attack: the best lap under this sky drives along as a car of light. It is kept on the phone.</summary>
    public sealed class Ghost : MonoBehaviour
    {
        const float Beat = .05f; const int Size = 7;
        public GameAssets assets; List<float> now = new List<float>(16384); float[] best; Material mine; GameObject body; float show; static readonly int Show = Shader.PropertyToID("_Show");

        static string File_(int track, int sky, int car) => Path.Combine(Application.persistentDataPath, (car > 0 ? "ghost6-" : "ghost5-") + (track > 0 ? Tracks.Of(track).id + "-" : "") + sky + (car > 0 ? "-" + Cars.Of(car).id : "") + ".bin");
        public bool There => best != null;

        void Awake() { enabled = false; }
        void Build()
        {
            if (body) return; mine = new Material(assets.ghost); body = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer)); body.transform.SetParent(transform, false); body.transform.localPosition = new Vector3(0, 0, .14f); body.GetComponent<MeshFilter>().sharedMesh = assets.rivals[1]; var r = body.GetComponent<MeshRenderer>(); r.sharedMaterial = mine; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        /// <summary>A new try on this circuit under this sky.</summary>
        public void Begin(int track, int sky, int car)
        {
            Build(); bool closed = car > 0 && car <= assets.racers.Length; body.GetComponent<MeshFilter>().sharedMesh = closed ? assets.racers[car - 1].mid : assets.rivals[1]; body.transform.localPosition = new Vector3(0, 0, closed ? 0 : .14f); now.Clear(); best = null; show = 0; enabled = true; body.SetActive(false);
            try { var p = File_(track, sky, car); if (File.Exists(p)) { var raw = File.ReadAllBytes(p); if (raw.Length >= Size * 4 * 40 && raw.Length % (Size * 4) == 0) { best = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, best, 0, raw.Length); } } } catch (Exception e) { Debug.LogWarning("Ghost: " + e.Message); best = null; }
        }
        public void Stop() { enabled = false; now.Clear(); if (body) body.SetActive(false); }

        /// <summary>The lap is over. Was it the best one?</summary>
        public void Lap(bool keep, int track, int sky, int car)
        {
            if (keep && now.Count >= Size * 40) { best = now.ToArray(); try { var raw = new byte[best.Length * 4]; Buffer.BlockCopy(best, 0, raw, 0, raw.Length); File.WriteAllBytes(File_(track, sky, car), raw); } catch (Exception e) { Debug.LogWarning("Ghost: " + e.Message); } } now.Clear();
        }

        /// <summary>Once for each picture: writes down where the car is and shows where the best lap was at this time.</summary>
        public void Drive(F1Car me)
        {
            if (!enabled) return; float t = me.lapTime; var p = me.transform.position; var q = me.transform.rotation;
            if (me.lap >= 1) while (now.Count / Size * Beat <= t && now.Count < 400000) { now.Add(p.x); now.Add(p.y); now.Add(p.z); now.Add(q.x); now.Add(q.y); now.Add(q.z); now.Add(q.w); }
            bool on = best != null && me.lap >= 1; int n = best == null ? 0 : best.Length / Size; float at = t / Beat; int i = (int)at; if (i + 1 >= n) on = false;
            if (on) { float f = at - i; transform.SetPositionAndRotation(Vector3.Lerp(P(i), P(i + 1), f), Quaternion.Slerp(Q(i), Q(i + 1), f)); }
            // It gets out of the way where it would hide the own car.
            float far = on ? (transform.position - p).magnitude : 0; show = Mathf.MoveTowards(show, on ? Mathf.Clamp01((far - 2.2f) / 5) : 0, Time.deltaTime * 3); bool seen = show > .01f && on; if (body.activeSelf != seen) body.SetActive(seen); if (seen) mine.SetFloat(Show, show);
        }
        Vector3 P(int i) => new Vector3(best[i * Size], best[i * Size + 1], best[i * Size + 2]); Quaternion Q(int i) => new Quaternion(best[i * Size + 3], best[i * Size + 4], best[i * Size + 5], best[i * Size + 6]);
        void OnDestroy() { if (mine) Destroy(mine); }
    }
}
