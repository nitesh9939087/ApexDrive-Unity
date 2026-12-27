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
    }
}
