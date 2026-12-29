using System.Collections;
using System.Linq;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>Does the car stay in front of walls and rails, in the game itself? And is each car as wide and long as its numbers say?</summary>
    public static partial class CI
    {
        static bool deepOn; static float deepMost, deepLong, deepHit; static string deepAt = "";
        /// <summary>In each picture: how far the outermost corner of the body stands behind the face of the wall.</summary>
        static void Deep(Game g)
        {
            if (!deepOn || !g || !g.me) return; var m = g.me.Sim; var c = m.circuit; var t = g.me.transform; deepHit = Mathf.Max(deepHit, m.wallHit); float most = -99; for (int i = 0; i < 4; i++) { var p = t.TransformPoint(new Vector3((i & 1) == 0 ? -m.spec.halfWidth : m.spec.halfWidth, 0, i < 2 ? m.spec.noseZ : m.spec.tailZ)); float s = m.s; c.Locate(new System.Numerics.Vector3(p.x, p.y, p.z), ref s, out float x); most = Mathf.Max(most, Mathf.Abs(x) - (x > 0 ? c.WallRight(s) : c.WallLeft(s))); }
            if (most > .05f) deepLong += Time.deltaTime; if (most > deepMost) { deepMost = most; deepAt = $"at {m.s:0} m, x {m.x:0.0}, {g.me.KmH:0} km/h"; }
        }

        /// <summary>crash S X KMH DEGREES ARROW: the car comes to S (below 0: where it is) turned so far from the way of the road, with gas and an arrow (-1, 0, 1) held. crash end: how deep it was</summary>
        static IEnumerator Crash(Game g, string[] w)
        {
            if (w[1] == "end") { deepOn = false; Note($"WALL deepest {deepMost * 100:0} cm {deepAt}, deeper than 5 cm for {deepLong:0.00} s, hit with {deepHit:0.0} m/s, now {g.me.KmH:0} km/h, x {g.me.Sim.x:0.0}"); g.input.Free(); yield break; }
            float N(int i) => i < w.Length ? float.Parse(w[i], System.Globalization.CultureInfo.InvariantCulture) : 0; person = cruise = false; keys.Clear(); g.me.pilot = null; g.input.Free(); g.save.steering = 1; float v = N(3) / 3.6f; g.me.Place(N(1) < 0 ? g.me.Sim.s : g.circuit.Wrap(N(1)), N(2), v); var q = Quaternion.Euler(0, N(4), 0) * g.me.transform.rotation; g.me.transform.rotation = q; g.me.Body.rotation = q; g.me.Velocity = q * Vector3.forward * v; g.rig.Fresh();
            g.input.gas = 1; g.input.left = N(5) < 0; g.input.right = N(5) > 0; deepMost = -99; deepLong = deepHit = 0; deepAt = ""; deepOn = true; yield return null;
        }

        /// <summary>The visible body of each car against the box that walls and other cars feel.</summary>
        static IEnumerator Bodies(Game g)
        {
            for (int k = 0; k < Cars.All.Length; k++)
            {
                g.pick = k; g.Renew(); yield return null; yield return null; var t = g.me.transform; var spec = g.me.Sim.spec; float left = 0, right = 0, nose = 0, tail = 0, low = 9; foreach (var f in g.me.GetComponentsInChildren<MeshFilter>())
                {
                    var r = f.GetComponent<MeshRenderer>(); if (!r || !r.enabled || !f.sharedMesh || !f.sharedMesh.isReadable && f.sharedMesh.vertexCount == 0) continue; var b = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var p = t.InverseTransformPoint(f.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)))); if (r.name.Contains("hadow") || r.name.Contains("lame")) continue; left = Mathf.Min(left, p.x); right = Mathf.Max(right, p.x); nose = Mathf.Max(nose, p.z); tail = Mathf.Min(tail, p.z); low = Mathf.Min(low, p.y); }
                }
                Note($"BODY {Cars.Of(k).id}: seen {left:0.00} to {right:0.00} wide, {tail:0.00} to {nose:0.00} long; box {spec.halfWidth:0.00} and {spec.tailZ:0.00} to {spec.noseZ:0.00}");
            }
            g.pick = -1; g.Renew(); yield return null;
        }
    }
}
