using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace ApexDrive.Build
{
    /// <summary>Measures how evenly the game runs: what every picture costs the processor, and how the car and the camera move from one picture to the next.</summary>
    public static class Smooth
    {
        static readonly (string part, string name)[] Marks = { ("Scripts", "FixedBehaviourUpdate"), ("Scripts", "BehaviourUpdate"), ("Scripts", "LateBehaviourUpdate"), ("Physics", "Physics.Processing"), ("Physics", "Physics.Simulate"), ("GUI", "UGUI.Rendering.UpdateBatches"), ("Render", "Canvas.SendWillRenderCanvases"), ("Memory", "GC Allocated In Frame") };

        public static IEnumerator Run(Game g, float seconds, string file, System.Action<string> note)
        {
            float step = Time.captureDeltaTime; Time.captureDeltaTime = 1 / 60f; for (int i = 0; i < 20; i++) yield return null;
            var parts = Marks.Select(m => ProfilerRecorder.StartNew(new ProfilerCategory(m.part), m.name, 1)).ToArray(); var cost = Marks.Select(m => new List<double>()).ToArray(); var t = new StringBuilder("time,speed,steer,s,x,carYaw,carPitch,carRoll,camYaw,camPitch,camRoll,seenX,seenY,seenZ,fov\n");
            int n = Mathf.RoundToInt(seconds * 60); var cam = g.cam; string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
            for (int i = 0; i < n; i++)
            {
                yield return null;
                for (int k = 0; k < parts.Length; k++) if (parts[k].Valid) cost[k].Add(Marks[k].part == "Memory" ? parts[k].LastValue : parts[k].LastValue * 1e-6);
                // After the last LateUpdate of the picture before: what the person saw.
                var c = g.me.transform; var s = g.me.Sim; var q = cam.transform.eulerAngles; var e = c.eulerAngles; cam.aspect = 16 / 9f; var p = cam.WorldToViewportPoint(c.position + Vector3.up * .5f); cam.ResetAspect(); t.AppendLine(string.Join(",", new[] { Time.time, s.speed, s.steerAngle, s.s, s.x, e.y, e.x, e.z, q.y, q.x, q.z, p.x, p.y, p.z, cam.fieldOfView }.Select(F)));
            }
            File.WriteAllText(file, t.ToString()); note("Smooth " + Path.GetFileName(file) + ", " + n + " pictures, 60 a second");
            for (int k = 0; k < parts.Length; k++) { var v = cost[k]; if (v.Count == 0) { note("  " + Marks[k].name + ": not known"); continue; } v.Sort(); string unit = Marks[k].part == "Memory" ? " bytes" : " ms"; note("  " + Marks[k].name + ": middle " + v[v.Count / 2].ToString("0.###") + unit + ", 95 % " + v[v.Count * 95 / 100].ToString("0.###") + ", most " + v[v.Count - 1].ToString("0.###") + ", mean " + v.Average().ToString("0.###")); parts[k].Dispose(); }
            Time.captureDeltaTime = step;
        }

        /// <summary>Which parts ask for memory in every picture: with much of it the game has to stop now and then to clear up.</summary>
        public static IEnumerator Garbage(System.Action<string> note)
        {
            UnityEditorInternal.ProfilerDriver.ClearAllFrames(); UnityEditorInternal.ProfilerDriver.profileEditor = false; UnityEditorInternal.ProfilerDriver.enabled = true; UnityEngine.Profiling.Profiler.enabled = true; for (int i = 0; i < 150; i++) yield return null; UnityEditorInternal.ProfilerDriver.enabled = false; UnityEngine.Profiling.Profiler.enabled = false;
            var bytes = new Dictionary<string, float>(); var time = new Dictionary<string, float>(); int n = 0; var kids = new List<int>();
            for (int f = UnityEditorInternal.ProfilerDriver.lastFrameIndex - 1; f > UnityEditorInternal.ProfilerDriver.firstFrameIndex && n < 100; f--)
                using (var v = UnityEditorInternal.ProfilerDriver.GetHierarchyFrameDataView(f, 0, UnityEditor.Profiling.HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, UnityEditor.Profiling.HierarchyFrameDataView.columnGcMemory, false))
                {
                    if (v == null || !v.valid) continue; n++; var open = new Stack<int>(); open.Push(v.GetRootItemID());
                    while (open.Count > 0)
                    {
                        int at = open.Pop(); string name = v.GetItemName(at); float mine = v.GetItemColumnDataAsFloat(at, UnityEditor.Profiling.HierarchyFrameDataView.columnGcMemory), own = v.GetItemColumnDataAsFloat(at, UnityEditor.Profiling.HierarchyFrameDataView.columnSelfTime); time[name] = (time.TryGetValue(name, out float o) ? o : 0) + own;
                        kids.Clear(); v.GetItemChildren(at, kids); foreach (int k in kids) { if (v.GetItemName(k) != "GC.Alloc") mine -= v.GetItemColumnDataAsFloat(k, UnityEditor.Profiling.HierarchyFrameDataView.columnGcMemory); open.Push(k); } if (mine > 0 && name != "GC.Alloc") bytes[name] = (bytes.TryGetValue(name, out float b) ? b : 0) + mine;
                    }
                }
            note("Memory asked for in a picture, " + n + " pictures looked at"); foreach (var p in bytes.OrderByDescending(p => p.Value).Take(14)) note("  " + (p.Value / Mathf.Max(1, n)).ToString("0") + " bytes  " + p.Key); note("Time of a picture on the main thread"); foreach (var p in time.OrderByDescending(p => p.Value).Take(22)) note("  " + (p.Value / Mathf.Max(1, n)).ToString("0.000") + " ms  " + p.Key);
        }

        /// <summary>What a picture costs along the lap, seen from behind the car, and which materials cost the most where it is dearest. The graphics here are worked out by the processor, so only the shares count, not the milliseconds.</summary>
        public static IEnumerator Cost(Game g, Camera eye, float every, string file, System.Action<string> note)
        {
            var target = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; target.Create(); var c = g.circuit; var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None); var clock = new System.Diagnostics.Stopwatch(); var one = new Texture2D(1, 1); var t = new StringBuilder("s,ms,triangles,pieces\n"); var found = new List<(float ms, float s)>();
            double Take(int times) { double best = 1e9; for (int i = 0; i < times; i++) { clock.Restart(); eye.targetTexture = target; eye.Render(); eye.targetTexture = null; RenderTexture.active = target; one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; best = System.Math.Min(best, clock.Elapsed.TotalMilliseconds); } return best; }
            void Stand(float s) { var p = c.Point(s, c.Line(s)); var h = c.Heading(s); var way = new Vector3(h.X, 0, h.Z); eye.transform.position = new Vector3(p.X, p.Y, p.Z) - way * 6 + Vector3.up * 2.1f; eye.transform.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(6, 0, 0); eye.fieldOfView = 62; eye.nearClipPlane = .3f; g.view.All(eye.transform.position); }
            for (float s = 0; s < c.Length; s += every) { Stand(s); Take(1); float ms = (float)Take(2); int tri = 0, n = 0; foreach (var r in all) if (r && r.enabled && r.isVisible && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh) { n++; tri += (int)(f.sharedMesh.GetIndexCount(0) / 3); } t.AppendLine(string.Join(",", new[] { s, ms, tri, n }.Select(v => v.ToString("0.#", CultureInfo.InvariantCulture)))); found.Add((ms, s)); yield return null; }
            File.WriteAllText(file, t.ToString()); found.Sort(); note("Cost of a picture: least " + found[0].ms.ToString("0") + " ms at " + found[0].s + ", middle " + found[found.Count / 2].ms.ToString("0") + ", most " + found[found.Count - 1].ms.ToString("0") + " at " + found[found.Count - 1].s);
            foreach (float s in new[] { 300f, found[found.Count - 1].s, found[found.Count * 4 / 5].s })
            {
                Stand(s); yield return null; Take(1); double whole = Take(4); note("  at " + s + ": " + whole.ToString("0") + " ms"); var parts = new List<(double, string)>();
                foreach (var kind in all.Where(r => r && r.enabled && r.sharedMaterial).GroupBy(r => r.sharedMaterial.shader.name).ToArray()) { foreach (var r in kind) r.enabled = false; double less = Take(3); foreach (var r in kind) r.enabled = true; parts.Add((whole - less, kind.Key + " (" + kind.Count() + ")")); yield return null; }
                foreach (var p in parts.OrderByDescending(p => p.Item1).Take(9)) note("    without " + p.Item2 + ": " + (-p.Item1).ToString("0") + " ms");
                var urp = UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset; int msaa = urp.msaaSampleCount; urp.msaaSampleCount = 1; Take(1); note("    without smooth edges: " + (Take(3) - whole).ToString("0") + " ms"); urp.msaaSampleCount = msaa; float far = urp.shadowDistance; urp.shadowDistance = 0; Take(1); note("    without shadows: " + (Take(3) - whole).ToString("0") + " ms"); urp.shadowDistance = far; Take(1);
            }
            Object.DestroyImmediate(target); Object.DestroyImmediate(one);
        }
    }
}
