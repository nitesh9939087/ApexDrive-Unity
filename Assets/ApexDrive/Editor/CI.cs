using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ApexDrive.Build
{
    /// <summary>What GitHub does: builds the scene, drives the game by itself, takes pictures, makes the APK.</summary>
    public static partial class CI
    {
        static string Out; static readonly StringBuilder notes = new StringBuilder(); static readonly HashSet<string> seen = new HashSet<string>(); static IEnumerator run; static float started; static bool failed;

        static void Note(string t) { notes.AppendLine(t); Debug.Log("CI: " + t); File.WriteAllText(Out + "/notes.txt", notes.ToString()); }
        static void Hear(string text, string stack, LogType type) { if (type == LogType.Log || type == LogType.Warning && !text.Contains("hader") || stack.Contains("UnityEditor.Search")) return; string k = type + ": " + text; if (!seen.Add(k.Length > 200 ? k.Substring(0, 200) : k) || seen.Count > 60) return; notes.AppendLine(k + "\n    " + stack.Replace("\n", "\n    ").TrimEnd()); File.WriteAllText(Out + "/notes.txt", notes.ToString()); if (type != LogType.Warning) failed = true; }

        static void Shaders()
        {
            foreach (var p in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/ApexDrive" }).Select(AssetDatabase.GUIDToAssetPath)) { var s = AssetDatabase.LoadAssetAtPath<Shader>(p); foreach (var m in ShaderUtil.GetShaderMessages(s)) if (m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Note("Shader error " + Path.GetFileName(p) + ":" + m.line + " " + m.message + " [" + m.platform + "]"); }
        }

        public static void Pictures()
        {
            Out = Path.GetFullPath("ci-out"); Directory.CreateDirectory(Out); Application.logMessageReceived += Hear; ShaderUtil.allowAsyncCompilation = false;
            try { Builder.All(); Shaders(); } catch (Exception e) { Note("Building the scene failed: " + e); EditorApplication.Exit(2); return; }
            Note("Graphics: " + SystemInfo.graphicsDeviceName + " | " + SystemInfo.graphicsDeviceType); foreach (var r in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.parent && t.parent.name == "World")) Note("  " + r.name + ": " + r.childCount + " pieces");
            PlayerPrefs.DeleteAll(); EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) { run = Tour(); started = Time.realtimeSinceStartup; EditorApplication.update += Step; } }; EditorApplication.EnterPlaymode();
        }

        static bool person, slides, hot; static float pace, late, shaky, knocks, tapped, told, wallMost, hitMost; static readonly StringBuilder track = new StringBuilder(); static readonly Queue<Vector2> seen2 = new Queue<Vector2>(); static readonly Queue<(float at, bool left, bool right, float gas, float brake, bool drift, bool lever)> keys = new Queue<(float, bool, bool, float, float, bool, bool)>(); static float keyed; static Vector2 thumbAt;
        static void Person(Game g)
        {
            if (!person || !g || g.stage != Stage.Racing || g.paused) return; var m = g.me.Sim; var c = m.circuit; float dt = Time.deltaTime, v = Mathf.Max(3, m.forward); if (m.wallHit > 1) knocks++;
            // Ten times a second what happened, for the file that finish writes.
            wallMost = Mathf.Max(wallMost, m.wallHit); hitMost = Mathf.Max(hitMost, g.me.hit); if (g.me.raceTime >= told + .1f) { told = g.me.raceTime; float next = 999; foreach (var o in F1Car.Sims) if (o != m) next = Mathf.Min(next, Mathf.Abs(m.circuit.Ahead(m.s, o.s)) + Mathf.Abs(o.x - m.x)); track.AppendLine(string.Join(",", new[] { told, g.me.progress, m.s, m.x, m.forward * 3.6f, m.Allowed(m.s) * 3.6f, g.input.wheel, m.throttle, m.brake, wallMost, hitMost, g.me.scrape, m.boosting ? 1 : 0, next, g.me.place }.Select(q => q.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)))); wallMost = hitMost = 0; }
            // Knows the road and where the car will be once the hand has moved; the thumb is not steady.
            // He is used to the sensitivity that is set.
            shaky += ((UnityEngine.Random.value - .5f) * 2.2f - shaky) * Mathf.Min(1, dt * 5); float soon = late + .12f, s = m.s, x; var at = g.me.transform.position + g.me.Velocity * soon; c.Locate(new System.Numerics.Vector3(at.x, at.y, at.z), ref s, out x); var vel = g.me.Velocity; float way = (vel.sqrMagnitude > 9 ? Mathf.Atan2(vel.x, vel.z) : m.heading) + m.yawRate * soon * .7f;
            float beside = 0; foreach (var o in F1Car.Sims) { float gap = c.Ahead(m.s, o.s); if (o != m && gap > -5 && gap < 10 + Mathf.Max(0, v - o.forward) * 1.2f && Mathf.Abs(o.x - m.x) < 2.6f) beside = o.x > 0 ? o.x - 3 : o.x + 3; }
            float Goal(float q) => beside != 0 ? beside : Mathf.Clamp(c.Line(c.Wrap(q)), -5.5f, 5.5f) * .78f; System.Numerics.Vector3 P(float q) => c.Point(c.Wrap(q), Goal(q)); float Way(float q, float d) { var u = P(q - d); var w = P(q + d); return Mathf.Atan2(w.X - u.X, w.Z - u.Z); } float Turn(float q) => Mathf.DeltaAngle(0, q * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float off = x - Goal(s), near = s + v * .06f, reach = 4 + v * .7f, bend = .9f * Turn(Way(near + 4, 4) - Way(near - 4, 4)) / 8 + Turn(Way(s, 3) - way) * 1.6f / reach - off / (reach * reach), want = Mathf.Clamp(bend / m.FullBend(v), -1, 1); want = Mathf.Clamp(Mathf.Sign(want) * (-.55f + Mathf.Sqrt(.3025f + 1.8f * Mathf.Abs(want) / g.save.feel)) / .9f + shaky * .1f, -1, 1);
            float allow = Mathf.Min(m.Allowed(c.Wrap(m.s + v * (.05f + late))), m.Allowed(c.Wrap(m.s + v * (.17f + late)))) * pace; foreach (var o in F1Car.Sims) { float gap = c.Ahead(m.s, o.s); if (o != m && gap > 0 && gap < 9 + Mathf.Max(0, v - o.forward) * .6f && Mathf.Abs(o.x - m.x) < 1.9f) allow = Mathf.Min(allow, o.forward - 1); }
            seen2.Enqueue(new Vector2(want, v > allow ? Mathf.Clamp((v - allow) * .3f, .25f, 1) : 0)); if (seen2.Count < late / dt) return; var now = seen2.Dequeue(); g.input.wheelHeld = true; g.input.wheel = hot && Mathf.Abs(now.x) > .35f ? Mathf.Clamp(now.x * 1.7f, -1, 1) : now.x; if (hot && now.y <= 0 && m.charge > .5f && !m.boosting && Mathf.Abs(now.x) < .4f && v > 15 && Time.time > tapped + 1.5f) { tapped = Time.time; g.input.BoostTap(); } g.input.brake = now.y; g.input.gas = now.y > 0 ? 0 : 1; g.input.drift = slides && Mathf.Abs(now.x) > .35f && v > 10 && v < 45;
        }

        // What the car, the gearbox, the camera and the smoke did in each picture of a film.
        const string TraceHead = "t,kmh,slide,gear,rpm,x,hit,scrape,steer,gas,brake,lever,drift,lean,smoke,points,yaw";
        static ParticleSystem smoke_;
        static string Trace(Game g, Camera cam, float t)
        {
            var m = g.me.Sim; if (!smoke_) smoke_ = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Smoke"); float lean = Mathf.DeltaAngle(0, cam.transform.eulerAngles.x), way = Mathf.DeltaAngle(Mathf.Atan2(g.me.transform.forward.x, g.me.transform.forward.z) * Mathf.Rad2Deg, cam.transform.eulerAngles.y);
            return string.Join(",", new[] { t, g.me.KmH, m.slide * Mathf.Rad2Deg, m.reversing ? -1 : m.drive.gear, m.drive.engineRpm, m.x, m.wallHit, m.wallScrape, m.steerAngle * Mathf.Rad2Deg, m.throttle, m.brake, m.pulling ? 1 : 0, g.input.drift ? 1 : 0, lean, smoke_ ? smoke_.particleCount : -1, g.rewards.score, way }.Select(q => q.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
        }
        // The rules that a film has to keep: no gear is jumped over, no smoke without a real slide, never across the road, the camera never steep.
        static void TraceNote(string rows)
        {
            var v = rows.Split('\n').Skip(1).Where(l => l.Length > 5).Select(l => l.Split(',').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray(); int jumps = 0; string gears = ""; float most = 0, steep = 0, low = 99, smoky = 0, slow = 0; for (int i = 0; i < v.Length; i++) { var a = v[i]; if (i > 0 && a[3] != v[i - 1][3]) { if (a[3] > 0 && v[i - 1][3] > 0 && Mathf.Abs(a[3] - v[i - 1][3]) > 1) jumps++; gears += $" {a[3]:0}@{a[1]:0}"; } if (a[7] == 0 && a[1] > 15) most = Mathf.Max(most, Mathf.Abs(a[2])); if (a[1] < 62 && a[7] == 0 && a[1] > 15) slow = Mathf.Max(slow, Mathf.Abs(a[2])); steep = Mathf.Max(steep, a[13]); low = Mathf.Min(low, a[13]); if (i > 0 && a[14] > v[i - 1][14] + 1 && (a[1] < 58 || Mathf.Abs(a[2]) < 11)) smoky++; }
            Note($"FILM slide at most {most:0}\u00b0, below 62 km/h {slow:0}\u00b0, camera looks down {low:0} to {steep:0}\u00b0, pictures with new smoke without a slide {smoky:0}, gears jumped {jumps}, gears{gears}");
        }

        // With the arrow buttons and the brake of the phone through a bend; every picture's slide goes into a file, how quickly it came and went into the notes.
        static IEnumerator Slide(Game g, Camera cam, string number, float s, float x, float speed, int side, float turn, float hold, float more, bool film, float foot, bool drift)
        {
            person = cruise = false; keys.Clear(); g.me.pilot = null; var i = g.input; i.Free(); g.save.steering = 1; if (s >= 0) g.me.Place(g.circuit.Wrap(s), x, speed); g.rig.Fresh(); if (i.drift != drift) i.DriftTap(); var sim = g.me.Sim; float t0 = Time.time, end = turn + hold + more + 1.9f, most = 0, was = 0, wayOut = 0, back = 0, wide = 0, hard = 0; int frame = 0; var all = new StringBuilder("t,kmh,slide,steer,brake,gas,x\n"); var row = new StringBuilder("SLIDE "); if (film) { Directory.CreateDirectory(Out + "/film"); File.WriteAllText(Out + "/film/" + number + ".fps", "30"); }
            while (Time.time - t0 < end)
            {
                float t = Time.time - t0; bool wheel = t >= turn && t < turn + hold + more, brakes = foot > 0 && t >= turn + .12f && t < turn + hold; i.left = wheel && side < 0; i.right = wheel && side > 0; i.brake = brakes ? 1 : 0; i.gas = brakes ? 0 : 1; if (drift && t > turn + hold && i.drift) i.DriftTap(); yield return null;
                float a = sim.slide * Mathf.Rad2Deg, rate = (Mathf.Abs(a) - Mathf.Abs(was)) / Time.deltaTime; was = a; if (t > .2f) { most = Mathf.Max(most, Mathf.Abs(a)); wayOut = Mathf.Max(wayOut, rate); back = Mathf.Max(back, -rate); } wide = Mathf.Max(wide, Mathf.Abs(sim.x)); hard = Mathf.Max(hard, sim.wallHit); all.AppendLine(string.Join(",", new[] { t, g.me.KmH, a, i.Steer, i.brake, i.gas, sim.x }.Select(q => q.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)))); if (frame % 6 == 0) row.Append(t.ToString("0.0")).Append("s ").Append(g.me.KmH.ToString("0")).Append("km/h ").Append(a.ToString("0")).Append("\u00b0 | "); if (film) Shoot(cam, "film/" + number + "-" + frame.ToString("0000"), true, 82); frame++;
            }
            Note(row.ToString()); Note($"SLIDE {number}: most {most:0}\u00b0, comes with at most {wayOut:0}\u00b0/s, goes with at most {back:0}\u00b0/s, widest {wide:0.0} m from the middle, wall {hard:0.0} m/s"); File.WriteAllText(Out + "/slide-" + number + ".csv", all.ToString()); i.Free(); i.left = i.right = false; if (i.drift) i.DriftTap();
        }

        static int lastFrame = -1;
        static void Step()
        {
            if (Time.frameCount == lastFrame) return; lastFrame = Time.frameCount; Tape(); Beat(); Deep(Game.I); Along(Game.I); while (keys.Count > 0 && Time.time >= keys.Peek().at && Game.I) { var q = keys.Dequeue(); var i = Game.I.input; person = false; Game.I.me.pilot = null; i.wheelHeld = false; i.left = q.left; i.right = q.right; i.gas = q.gas; i.brake = q.brake; i.drift = q.drift; i.lever = q.lever; } Person(Game.I); Cruise(Game.I); bool more; try { more = run.MoveNext(); } catch (Exception e) { Note("Tour failed: " + e); more = false; failed = true; }
            if (!more) { EditorApplication.update -= Step; Shaders(); Note("Done after " + (Time.realtimeSinceStartup - started).ToString("0") + " s, problems: " + failed); EditorApplication.Exit(0); }
        }

        // --- Sound: written down as it would come out of the phone --------------------------------------------
        static readonly List<short> tape = new List<short>(); static bool taping; static string tapeName;
        static void Tape()
        {
            if (!taping) return; int n = AudioRenderer.GetSampleCountForCaptureFrame(), ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2; if (n <= 0) return; using var part = new Unity.Collections.NativeArray<float>(n * ch, Unity.Collections.Allocator.Temp); if (!AudioRenderer.Render(part)) return; for (int i = 0; i < n * ch; i++) tape.Add((short)(Mathf.Clamp(part[i], -1, 1) * 32767));
        }
        static void TapeOn(string name) { tapeName = name; tape.Clear(); taping = AudioRenderer.Start(); Note("Recording " + name + ": " + taping + ", " + AudioSettings.outputSampleRate + " Hz " + AudioSettings.speakerMode); }
        static void TapeOff()
        {
            if (!taping) return; taping = false; AudioRenderer.Stop(); int rate = AudioSettings.outputSampleRate, ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2, size = tape.Count * 2; using var w = new BinaryWriter(File.Create(Out + "/" + tapeName + ".wav")); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + size); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(size); foreach (var s in tape) w.Write(s); Note("Recorded " + tape.Count / ch / (float)rate + " s"); tape.Clear();
        }

        // --- Pictures ----------------------------------------------------------------------------------------
        const int W = 1280, H = 720; static RenderTexture world, screen; static Camera letters; static Texture2D page;

        static void Prepare(Game g)
        {
            world = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); screen = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); page = new Texture2D(W, H, TextureFormat.RGBA32, false); letters = new GameObject(FilmFeature.Plain, typeof(Camera)).GetComponent<Camera>(); letters.clearFlags = CameraClearFlags.SolidColor; letters.backgroundColor = Color.clear; letters.cullingMask = 1 << 5; letters.allowHDR = false; letters.allowMSAA = false; letters.targetTexture = screen; letters.enabled = false; letters.nearClipPlane = .1f; letters.farClipPlane = 10; letters.transform.position = new Vector3(0, -900, 0); letters.orthographic = true; var x = letters.gameObject.AddComponent<UniversalAdditionalCameraData>(); x.renderPostProcessing = false; x.renderShadows = false;
            foreach (var c in new[] { g.hudCanvas, g.menuCanvas, g.coverCanvas }) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = letters; c.planeDistance = 1; }
        }

        static Color32[] Read(RenderTexture t) { var old = RenderTexture.active; RenderTexture.active = t; page.ReadPixels(new Rect(0, 0, W, H), 0, 0, false); RenderTexture.active = old; return page.GetPixels32(); }
        static readonly float[] light = Enumerable.Range(0, 256).Select(i => Mathf.GammaToLinearSpace(i / 255f)).ToArray();

        static void Shoot(Camera cam, string name, bool ui, int quality = 88)
        {
            float t = Time.realtimeSinceStartup; cam.targetTexture = world; cam.aspect = W / (float)H; cam.Render(); cam.targetTexture = null; cam.ResetAspect(); var a = Read(world);
            if (ui) { Canvas.ForceUpdateCanvases(); letters.Render(); var b = Read(screen); for (int i = 0; i < a.Length; i++) { var u = b[i]; if (u.a == 0 && u.r == 0 && u.g == 0 && u.b == 0) continue; float k = 1 - u.a / 255f; a[i].r = Mix(light[u.r] + light[a[i].r] * k); a[i].g = Mix(light[u.g] + light[a[i].g] * k); a[i].b = Mix(light[u.b] + light[a[i].b] * k); } }
            for (int i = 0; i < a.Length; i++) a[i].a = 255; page.SetPixels32(a); page.Apply(false); File.WriteAllBytes(Out + "/" + name + ".jpg", page.EncodeToJPG(quality)); if (!name.StartsWith("film")) Note("Picture " + name + " " + ((Time.realtimeSinceStartup - t) * 1000).ToString("0") + " ms, " + Load(cam));
        }
        /// <summary>What the graphics chip gets to do: pieces and triangles in sight, and those that throw shadows near by.</summary>
        static string Load(Camera cam)
        {
            var sides = GeometryUtility.CalculateFrustumPlanes(cam); int n = 0, k = 0, seen = 0; long tri = 0, dark = 0, real = 0; foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) { if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue; long c = f.sharedMesh.GetIndexCount(0) / 3; if (r.isVisible) { seen++; real += c; } if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off && r.bounds.SqrDistance(cam.transform.position) < 110 * 110) { k++; dark += c; } if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly && GeometryUtility.TestPlanesAABB(sides, r.bounds)) { n++; tri += c; } } return "drawn " + seen + " / " + real / 1000 + "k, in front " + n + " pieces " + tri / 1000 + "k triangles, shadows " + k + " / " + dark / 1000 + "k";
        }
        static byte Mix(float v) => (byte)(Mathf.LinearToGammaSpace(Mathf.Clamp01(v)) * 255 + .5f);

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; int still = 0; while (Time.time < end && still < seconds * 30) { if (Time.timeScale == 0) still++; yield return null; } }   // the large map stops the time
        static IEnumerator All(params IEnumerator[] parts) { foreach (var p in parts) while (p.MoveNext()) yield return p.Current; }

        static IEnumerator Tour()
        {
            Time.captureDeltaTime = 1 / 30f; for (int i = 0; i < 5; i++) yield return null; var g = Game.I; if (!g) { Note("No game"); yield break; } while (!g.Ready) yield return null; Note("Ready after " + Time.realtimeSinceStartup.ToString("0.0") + " s"); var cam = g.cam; Prepare(g); g.quality.Set(3, 60); g.quality.enabled = false; UniversalRenderPipeline.asset.renderScale = 1; var plan = File.Exists("ci/pictures.txt") ? File.ReadAllLines("ci/pictures.txt") : Array.Empty<string>(); int n = 0; var eye = new GameObject("Eye", typeof(Camera)).GetComponent<Camera>(); eye.CopyFrom(cam); eye.enabled = false; var ex = eye.gameObject.AddComponent<UniversalAdditionalCameraData>(); ex.renderPostProcessing = false;
            foreach (var raw in plan)
            {
                var line = raw.Trim(); if (line == "" || line[0] == '#') continue; var w = line.Split(' '); string name = (++n).ToString("00") + "-" + string.Join("-", w).Replace(".", "_").Replace(",", "_"); float F(int i, float d = 0) => i < w.Length && float.TryParse(w[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : d;
                switch (w[0])
                {
                    case "menu": if (g.stage != Stage.Menu) g.ToMenu(); g.menus.Open(w[1]); { var p = Wait(1.6f); while (p.MoveNext()) yield return null; } Shoot(cam, name, true); break;
                    // track N: the circuit, see Tracks.cs
                    case "track": g.save.track = (int)F(1); if (g.stage != Stage.Menu) g.ToMenu(); g.Change(); { var p = Wait(2.5f); while (p.MoveNext()) yield return null; } break;
                    case "sky": g.Sky((int)F(1)); yield return null; break;
                    // car N: the person drives this car, see Cars.cs; coat N: its paint; pick N: only looks at it in the show room
                    case "pick": g.pick = (int)F(1); g.Renew(); yield return null; break;
                    case "car": g.save.car = (int)F(1); g.save.bought[g.save.car] = true; g.pick = -1; g.Renew(); yield return null; break;
                    case "coat": g.save.coats[g.save.car] = (int)F(1) + 1; Game.Look(g.me).Paint((int)F(1)); yield return null; break;
                    // beside N AHEAD X: car number N as others see it stands on the road, AHEAD metres in front of the person
                    case "beside": { int k = (int)F(1); var c = F1Car.Make(g.assets, g.circuit, Cars.Rival(k, g.Car), 10, "NEXT", false, Coats.New[k], k); c.go = false; c.Place(g.me.Sim.s + F(2, 8), F(3, 3)); yield return null; yield return null; break; }
                    case "livery": g.save.livery = (int)F(1); Game.Look(g.me).Paint((int)F(1)); yield return null; break;
                    // place S X HEIGHT TURN TILT FOV: a camera standing at the road
                    case "place": { var c = g.circuit; float s = c.Wrap(F(1)); var q = c.Point(s, F(2)); var h = c.Heading(s); eye.transform.position = new Vector3(q.X, c.Height(s, Mathf.Clamp(F(2), -9, 9)) + F(3, 2.3f), q.Z); eye.transform.rotation = Quaternion.LookRotation(new Vector3(h.X, 0, h.Z)) * Quaternion.Euler(F(5, 4), F(4), 0); eye.fieldOfView = F(6, 54); eye.nearClipPlane = .3f; g.view.All(eye.transform.position); Shoot(eye, name, false); g.view.All(cam.transform.position); break; }
                    // race SKILL LEVEL CARS LAPS SCENE: SCENE = 1 with the opening; the computer drives the person's car
                    case "novice": g.thumb = F(1) > 0 ? new Novice { bold = F(1) } : null; break;
                    case "race": g.save.level = (int)F(2, 1); g.save.cars = (int)F(3, 12); g.save.laps = (int)F(4, 1); Game.quick = F(5) <= 0; g.Begin(Mode.Race); yield return null; { var p = Wait(1.2f); while (p.MoveNext()) yield return null; } if (F(1) > 0) g.Ghost(F(1)); break;
                    case "attack": g.Begin(Mode.TimeAttack); { var p = Wait(1f); while (p.MoveNext()) yield return null; } if (F(1) > 0) g.Ghost(F(1)); break;
                    case "view": g.rig.view = (View)(int)F(1); g.save.view = (int)F(1); g.rig.Fresh(); Game.Look(g.me)?.Close(g.rig.view >= View.Cockpit); Game.Look(g.me)?.Inside(g.rig.view == View.Cockpit); yield return null; yield return null; break;
                    case "wait": { var p = Wait(F(1, 1)); while (p.MoveNext()) yield return null; Report(g); break; }
                    // to S: until the car is at this place of the circuit
                    case "to": { float end = Time.time + 120; while (Mathf.Abs(g.circuit.Ahead(F(1), g.me.Sim.s)) > 4 && Time.time < end) yield return null; Report(g); break; }
                    case "shot": Shoot(cam, name, w.Length < 2 || w[1] != "plain"); break;
                    case "around": { var t = g.me.transform; eye.transform.position = t.TransformPoint(Quaternion.Euler(F(2), F(1), 0) * Vector3.back * F(3, 6)) + Vector3.up * .5f; eye.transform.LookAt(t.position + Vector3.up * .5f); eye.fieldOfView = F(4, 40); eye.nearClipPlane = .05f; g.view.All(eye.transform.position); Shoot(eye, name, false); break; }
                    case "steer": g.me.pilot = null; person = false; g.input.wheel = F(1); g.input.wheelHeld = true; g.input.gas = F(2, 1); g.input.brake = F(3, 0); break;
                    // keys AFTER LEFT RIGHT GAS BRAKE DRIFT LEVER: the buttons (DRIFT: the switch is on, LEVER: the hand brake), so many seconds after the line of this kind before it; film and wait go on meanwhile
                    // keyend: until the last button of the keys lines was pressed
                    case "keyend": while (keys.Count > 0) yield return null; break;
                    case "keys": keyed = (keys.Count > 0 ? keyed : Time.time) + F(1); g.save.steering = 1; keys.Enqueue((keyed, F(2) > 0, F(3) > 0, F(4), F(5), F(6) > 0, F(7) > 0)); break;
                    // person PACE LATE DRIFT HOT: HOT turns the wheel to its end and taps BOOST. Somebody with slow eyes and a shaky thumb drives through the wheel and the pedals of the game
                    case "person": g.me.pilot = null; person = F(1) > 0; slides = F(3) > 0; hot = F(4) > 0; pace = F(1, .95f); late = F(2, .2f); seen2.Clear(); knocks = 0; told = 0; track.Clear().AppendLine("t,progress,s,x,kmh,allowed,wheel,gas,brake,wall,hit,scrape,boost,near,place"); if (!person) g.input.Free(); break;
                    // thumb NAME HIGH up|down|drag WIDE: touches a thing on the screen the way a finger does, in the race or in the menu
                    case "thumb": { var o = (g.stage == Stage.Menu ? g.menuCanvas : g.hudCanvas).GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == w[1] || r.name == "Round " + w[1]); if (!o) { Note("No " + w[1]); break; } var at = RectTransformUtility.WorldToScreenPoint(letters, o.TransformPoint(new Vector3(Mathf.Lerp(o.rect.xMin, o.rect.xMax, F(4, .5f)), Mathf.Lerp(o.rect.yMin, o.rect.yMax, F(2, .5f))))); var e = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 5, position = at, pressPosition = at, delta = at - thumbAt }; thumbAt = at; var hits = new List<UnityEngine.EventSystems.RaycastResult>(); UnityEngine.EventSystems.EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) { Note("Nothing under the thumb on " + w[1]); break; } e.pointerPressRaycast = hits[0]; var got = w.Length > 3 && w[3] == "up" ? UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler) : w.Length > 3 && w[3] == "drag" ? UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, e, UnityEngine.EventSystems.ExecuteEvents.dragHandler) : UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); { var p = Wait(.4f); while (p.MoveNext()) yield return null; } Note("Thumb on " + w[1] + " meets " + (got ? got.name : "nobody") + ": gas " + g.input.gas.ToString("0.00") + " brake " + g.input.brake.ToString("0.00") + " wheel " + g.input.wheel.ToString("0.00") + " held " + g.input.wheelHeld + " ers " + g.input.boost + " drift " + g.input.drift + " lever " + g.input.lever + " look " + g.input.look.ToString("0") + " sensitivity " + g.save.feel.ToString("0.00") + " " + g.save.quick.ToString("0.00")); break; }
                    case "film": { int rate = (int)F(2, 15) > 15 ? 30 : 15, frames = (int)(F(1, 5) * rate); Directory.CreateDirectory(Out + "/film"); File.WriteAllText(Out + "/film/" + n.ToString("00") + ".fps", rate.ToString()); var row = new StringBuilder(TraceHead + "\n"); float t0 = Time.time; for (int i = 0; i < frames; i++) { Shoot(cam, "film/" + n.ToString("00") + "-" + i.ToString("0000"), true, 80); row.AppendLine(Trace(g, cam, Time.time - t0)); yield return null; if (rate == 15) { row.AppendLine(Trace(g, cam, Time.time - t0)); yield return null; } } File.WriteAllText(Out + "/film-" + n.ToString("00") + ".csv", row.ToString()); TraceNote(row.ToString()); break; }
                    // slide S X KMH SIDE TURN HOLD MORE FILM FOOT DRIFT: the car comes to S with this speed and full gas; the arrow button goes down after TURN seconds, the brake (FOOT 1) a moment later until HOLD seconds are over, the arrow stays MORE seconds longer. FOOT 0: gas all the time; DRIFT 1: with the DRIFT button on
                    case "slide": { var p = Slide(g, cam, n.ToString("00"), F(1), F(2), F(3) / 3.6f, (int)F(4), F(5), F(6), F(7), F(8) > 0, F(9, 1), F(10) > 0); while (p.MoveNext()) yield return null; break; }
                    case "finish": { float end = Time.time + 400; float next = 0; while (g.stage != Stage.Over && Time.time < end) { if (Time.time > next) { next = Time.time + 15; Report(g); } yield return null; } if (track.Length > 100) File.WriteAllText(Out + "/" + name + ".csv", track.ToString()); if (F(1, 1) > 0) { var p = Wait(4.2f); while (p.MoveNext()) yield return null; } Report(g); Note($"level {g.save.level}, hand {g.save.hand:0.000} from {g.save.seen} laps"); break; }
                    case "record": if (w[1] == "off") TapeOff(); else TapeOn(w[1]); break;
                    case "hand": g.input.lever = F(1) > 0; break;
                    // look X Y: a finger has turned the camera so far, and holds it there for the next picture
                    case "look": { var p = Wait(1f); while (p.MoveNext()) { g.input.look = new Vector2(F(1), F(2)); g.input.looking = g.input.lookHeld = true; yield return null; } } break;
                    // roll S KMH: puts the person's car on the line at S metres, rolling, with nobody at the wheel
                    case "roll": g.me.pilot = null; person = false; g.input.Free(); keys.Clear(); g.me.Place(g.circuit.Wrap(F(1)), g.circuit.Line(g.circuit.Wrap(F(1))), F(2) / 3.6f); g.rig.Fresh(); break;
                    // turn: puts the car against the way of the race, to see whether it gets back by itself
                    case "turn": g.me.pilot = null; person = false; g.me.Body.rotation = Quaternion.Euler(0, F(1, 180), 0) * g.me.Body.rotation; g.me.Velocity = Vector3.zero; g.input.Free(); g.input.gas = 1; break;
                    // smooth SECONDS: how evenly it runs, see Smooth.cs
                    case "smooth": { var p = Smooth.Run(g, F(1, 10), Out + "/" + name + ".csv", Note); while (p.MoveNext()) yield return null; break; }
                    // season LEVEL: starts the championship, or drives its next race. points: its page; points 1 after a race: as if all others ended like it
                    case "season": Game.quick = F(2) <= 0; if (!g.season.Running) g.season.New((int)F(1)); g.season.Begin(g); { var p = Wait(1.2f); while (p.MoveNext()) yield return null; } break;
                    case "points": if (F(1) > 0) while (g.season.Running) g.season.Count(g); g.menus.Open("Season"); { var p = Wait(1.6f); while (p.MoveNext()) yield return null; } Shoot(cam, name, true); break;
                    case "meter": g.save.meter = F(1, 1) > 0; break;
                    // garbage: which parts of the game ask for memory in every picture, and which take the most time
                    case "garbage": { var p = Smooth.Garbage(Note); while (p.MoveNext()) yield return null; break; }
                    // cost METRES: what a picture costs along the lap
                    case "cost": { var p = Smooth.Cost(g, eye, F(1, 120), Out + "/" + name + ".csv", Note); while (p.MoveNext()) yield return null; break; }
                    case "boost": g.input.boost = F(1) > 0; break;
                    case "hop": g.me.Body.position += Vector3.up * F(1, .5f); break;   // lifts the car, metres: how does it come down?
                    case "menuend": g.ToMenu(); yield return null; break;
                    // online WHAT: races against other people, see OnlineTest.cs
                    case "finger": case "glass": { var p = FingerStep(g, w); while (p.MoveNext()) yield return null; break; }
                    case "must": Must(g, w); break;
                    // auto 1: AUTO BRAKE is on; with person 9 nobody else brakes
                    case "auto": g.save.autoBrake = F(1) > 0; break;
                    case "crash": { var p = Crash(g, w); while (p.MoveNext()) yield return null; break; }
                    case "bodies": { var p = Bodies(g); while (p.MoveNext()) yield return null; break; }
                    case "online": { var p = OnlineStep(g, w); while (p.MoveNext()) yield return null; break; }
                    // ride WHAT: the endless road, see EndlessTest.cs
                    case "ride": { var p = RideStep(g, w, n.ToString("00")); while (p.MoveNext()) yield return null; break; }
                    // world WHAT: the open world, see OpenTest.cs
                    case "world": { var p = WorldStep(g, w, name, cam, eye); while (p.MoveNext()) yield return null; break; }
                    default: Note("What is " + line + "?"); break;
                }
            }
        }

        static void Report(Game g)
        {
            var s = g.me.Sim; var t = new StringBuilder(); if (person) t.Append("knocks ").Append(knocks).Append("  passes ").Append(g.rewards.passes).Append(" bends ").Append(g.rewards.bends).Append(" boost ").Append(g.me.Sim.charge.ToString("0.0")).Append("  "); t.Append("t ").Append(g.me.raceTime.ToString("0.0")).Append("  s ").Append(s.s.ToString("0")).Append("  x ").Append(s.x.ToString("0.0")).Append("  ").Append(g.me.KmH.ToString("0")).Append(" km/h  gear ").Append(s.drive.gear).Append("  rpm ").Append(s.drive.engineRpm.ToString("0")).Append("  lap ").Append(g.me.lap).Append("  place ").Append(g.me.place).Append("  best ").Append(g.me.bestLap.ToString("0.00")).Append("  y ").Append((g.me.transform.position.y - s.circuit.Height(s.s, s.x)).ToString("0.000")).Append(" | "); foreach (var c in g.order) t.Append(c.driver).Append(' ').Append(c.progress.ToString("0")).Append('/').Append(c.KmH.ToString("0")).Append("  "); Note(t.ToString());
        }

        public static void Apk()
        {
            if (!File.Exists(Builder.ScenePath) || Environment.GetEnvironmentVariable("KEEP_SCENE") != "yes") Builder.All(); Directory.CreateDirectory("build/Android"); Directory.CreateDirectory("build/Phone"); EditorUserBuildSettings.buildAppBundle = false; EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            // Unity knows only the open test key. The release key comes afterwards, see ci/sign.sh.
            PlayerSettings.Android.useCustomKeystore = true; PlayerSettings.Android.keystoreName = Path.GetFullPath("ci/test.keystore"); PlayerSettings.Android.keystorePass = "android"; PlayerSettings.Android.keyaliasName = "androiddebugkey"; PlayerSettings.Android.keyaliasPass = "android";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Builder.ScenePath }, locationPathName = "build/Android/ApexDrive.apk", target = BuildTarget.Android, options = BuildOptions.CompressWithLz4HC }); Debug.Log("CI build: " + r.summary.result + " " + r.summary.totalSize); if (r.summary.result != BuildResult.Succeeded) { EditorApplication.Exit(1); return; }
            // The emulator of GitHub is a PC: it needs its own kind of APK, only for the test.
            if (Environment.GetEnvironmentVariable("PHONE") != "yes") return; var kind = PlayerSettings.Android.targetArchitectures; PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64; try { r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Builder.ScenePath }, locationPathName = "build/Phone/ApexDrive.apk", target = BuildTarget.Android, extraScriptingDefines = new[] { "APEX_PHONE_TEST" }, options = BuildOptions.CompressWithLz4 }); Debug.Log("CI test build: " + r.summary.result); } finally { PlayerSettings.Android.targetArchitectures = kind; }
        }
    }
}
