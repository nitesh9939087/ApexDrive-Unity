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
    public static class CI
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

        static bool person, slides; static float pace, late, shaky, knocks; static readonly Queue<Vector2> seen2 = new Queue<Vector2>();
        static void Person(Game g)
        {
            if (!person || !g || g.stage != Stage.Racing || g.paused) return; var m = g.me.Sim; var c = m.circuit; float dt = Time.deltaTime, v = Mathf.Max(0, m.forward), line = Mathf.Clamp(c.Line(c.Wrap(m.s + v * .42f)), -5.4f, 5.4f); var h = c.Heading(m.s); if (m.wallHit > 1) knocks++;
            shaky += ((UnityEngine.Random.value - .5f) * 2.2f - shaky) * Mathf.Min(1, dt * 5); float side = (line - m.x) * 1.6f + c.Bend(c.Wrap(m.s + v * .2f)) * v * v * .28f / 5.2f, want = Mathf.Clamp(side / 9.5f + shaky * .25f, -1, 1); want = Mathf.Sign(want) * (-.55f + Mathf.Sqrt(.3025f + 1.8f * Mathf.Abs(want))) / .9f;
            float allow = Mathf.Min(c.LineSpeed(c.Wrap(m.s + v * .05f)), c.LineSpeed(c.Wrap(m.s + v * .2f))) * pace * Mathf.Sqrt(1 - .27f * m.wet); foreach (var o in F1Car.Sims) { float gap = c.Ahead(m.s, o.s); if (o != m && gap > 0 && gap < 9 + Mathf.Max(0, v - o.forward) * .6f && Mathf.Abs(o.x - m.x) < 1.9f) allow = Mathf.Min(allow, o.forward - 1); }
            seen2.Enqueue(new Vector2(want, v > allow ? Mathf.Clamp((v - allow) * .3f, .25f, 1) : 0)); if (seen2.Count < late / dt) return; var now = seen2.Dequeue(); g.input.wheelHeld = true; g.input.wheel = now.x; g.input.brake = now.y; g.input.gas = now.y > 0 ? 0 : 1; g.input.hand = slides && Mathf.Abs(now.x) > .35f && v > 10 && v < 45;
        }

        static int lastFrame = -1;
        static void Step()
        {
            if (Time.frameCount == lastFrame) return; lastFrame = Time.frameCount; Tape(); Person(Game.I); bool more; try { more = run.MoveNext(); } catch (Exception e) { Note("Tour failed: " + e); more = false; failed = true; }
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
            foreach (var c in new[] { g.hudCanvas, g.menuCanvas }) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = letters; c.planeDistance = 1; }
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

        static IEnumerator Wait(float seconds) { float end = Time.time + seconds; while (Time.time < end) yield return null; }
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
                    case "sky": g.Sky((int)F(1)); yield return null; break;
                    case "livery": g.save.livery = (int)F(1); Game.Look(g.me).Paint((int)F(1)); yield return null; break;
                    // place S X HEIGHT TURN TILT FOV: a camera standing at the road
                    case "place": { var c = g.circuit; float s = c.Wrap(F(1)); var q = c.Point(s, F(2)); var h = c.Heading(s); eye.transform.position = new Vector3(q.X, c.Height(s, Mathf.Clamp(F(2), -9, 9)) + F(3, 2.3f), q.Z); eye.transform.rotation = Quaternion.LookRotation(new Vector3(h.X, 0, h.Z)) * Quaternion.Euler(F(5, 4), F(4), 0); eye.fieldOfView = F(6, 54); eye.nearClipPlane = .3f; g.view.All(eye.transform.position); Shoot(eye, name, false); g.view.All(cam.transform.position); break; }
                    // race SKILL LEVEL CARS LAPS: the computer drives the person's car
                    case "novice": g.thumb = F(1) > 0 ? new Novice { bold = F(1) } : null; break;
                    case "race": g.save.level = (int)F(2, 1); g.save.cars = (int)F(3, 12); g.save.laps = (int)F(4, 1); g.Begin(Mode.Race); yield return null; { var p = Wait(1.2f); while (p.MoveNext()) yield return null; } if (F(1) > 0) g.Ghost(F(1)); break;
                    // free PACE CAR X Z TURN: into the city; the computer drives through its streets
                    // holes N: does what is left out because houses hide it make a difference in the picture? At N places of the city
                    case "holes": { var dice = new System.Random(4); int bad = 0; float worst = 0; for (int i = 0; i < (int)F(1, 30); i++) { var q = g.city.Spots[dice.Next(g.city.Spots.Length)]; float x = q.at.X + (float)dice.NextDouble() * 8 - 4, z = q.at.Y + (float)dice.NextDouble() * 8 - 4; if (g.city.Wall(x, z) > -1) continue; eye.transform.position = new Vector3(x, 1.4f + (float)dice.NextDouble() * 2, z); eye.transform.rotation = Quaternion.Euler(-7, Mathf.Atan2(q.way.X, q.way.Y) * Mathf.Rad2Deg + dice.Next(8) * 45, 0); eye.fieldOfView = 64; Color32[] Take(bool all) { g.cityView.whole = all; g.cityView.All(eye.transform.position); eye.targetTexture = world; eye.aspect = W / (float)H; eye.Render(); eye.targetTexture = null; return Read(world); } var a = (Color32[])Take(false).Clone(); var b = Take(true); int off = 0; for (int k = 0; k < a.Length; k++) if (Mathf.Abs(a[k].r - b[k].r) + Mathf.Abs(a[k].g - b[k].g) + Mathf.Abs(a[k].b - b[k].b) > 40) off++; float share = off * 100f / a.Length; if (share > .1f) { bad++; Note("Hole at " + eye.transform.position + " way " + eye.transform.eulerAngles.y.ToString("0") + ": " + share.ToString("0.00") + " %"); if (share > worst) { worst = share; page.SetPixels32(a); page.Apply(false); File.WriteAllBytes(Out + "/hole-a.jpg", page.EncodeToJPG(80)); page.SetPixels32(b); page.Apply(false); File.WriteAllBytes(Out + "/hole-b.jpg", page.EncodeToJPG(80)); } } } g.cityView.whole = false; Note("Places with holes: " + bad + ", worst " + worst.ToString("0.00") + " %"); break; }
                    case "police": g.Testing = false; g.traffic.police = true; g.traffic.Crime(F(1, 1)); break;
                    case "free": g.Testing = true; g.save.cityCar = (int)F(2, 0); if (w.Length > 6) g.save.cityPaint = (int)F(6); g.Begin(Mode.Free); { var p = Wait(1f); while (p.MoveNext()) yield return null; } while (g.stage != Stage.Racing) yield return null; if (w.Length > 5) g.Down(F(3), F(4), F(5) * Mathf.Deg2Rad, 0); g.rig.Fresh(); if (F(1) > 0) g.wander = new Wander(g.city, 3) { pace = F(1) }; { var p = Wait(.6f); while (p.MoveNext()) yield return null; } break;
                    case "down": g.Down(F(1), F(2), F(3) * Mathf.Deg2Rad, F(4)); g.rig.Fresh(); { var p = Wait(.6f); while (p.MoveNext()) yield return null; } break;
                    // stand X Z HIGH TURN TILT FOV: a camera standing in the city
                    case "stand": { eye.transform.position = new Vector3(F(1), g.city.Level(F(1), F(2)) + F(3, 1.7f), F(2)); eye.transform.rotation = Quaternion.Euler(F(5, 2), F(4), 0); eye.fieldOfView = F(6, 58); eye.nearClipPlane = .2f; g.cityView.All(eye.transform.position); g.cityView.Draw(eye); Shoot(eye, name, false); g.cityView.All(cam.transform.position); break; }
                    case "attack": g.Begin(Mode.TimeAttack); { var p = Wait(1f); while (p.MoveNext()) yield return null; } if (F(1) > 0) g.Ghost(F(1)); break;
                    case "view": g.rig.view = (View)(int)F(1); g.save.view = (int)F(1); g.rig.Fresh(); Game.Look(g.me)?.Close(g.rig.view >= View.Cockpit); Game.Look(g.me)?.Inside(g.rig.view == View.Cockpit); yield return null; yield return null; break;
                    case "wait": { var p = Wait(F(1, 1)); while (p.MoveNext()) yield return null; Report(g); break; }
                    // to S: until the car is at this place of the circuit
                    case "to": { float end = Time.time + 120; while (Mathf.Abs(g.circuit.Ahead(F(1), g.me.Sim.s)) > 4 && Time.time < end) yield return null; Report(g); break; }
                    case "shot": Shoot(cam, name, w.Length < 2 || w[1] != "plain"); break;
                    case "around": { var t = g.me.transform; eye.transform.position = t.TransformPoint(Quaternion.Euler(F(2), F(1), 0) * Vector3.back * F(3, 6)) + Vector3.up * .5f; eye.transform.LookAt(t.position + Vector3.up * .5f); eye.fieldOfView = F(4, 40); eye.nearClipPlane = .05f; g.view.All(eye.transform.position); Shoot(eye, name, false); break; }
                    case "steer": g.me.pilot = null; person = false; g.input.wheel = F(1); g.input.wheelHeld = true; g.input.gas = F(2, 1); g.input.brake = F(3, 0); break;
                    // person PACE LATE DRIFT: somebody with slow eyes and a shaky thumb drives through the wheel and the pedals of the game
                    case "person": g.me.pilot = null; person = F(1) > 0; slides = F(3) > 0; pace = F(1, .95f); late = F(2, .2f); seen2.Clear(); knocks = 0; if (!person) g.input.Free(); break;
                    // thumb NAME HIGH up|down: touches a thing on the screen the way a finger does
                    case "thumb": { var o = g.hudCanvas.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == w[1] || r.name == "Round " + w[1]); if (!o) { Note("No " + w[1]); break; } var at = RectTransformUtility.WorldToScreenPoint(letters, o.TransformPoint(new Vector3(o.rect.center.x, Mathf.Lerp(o.rect.yMin, o.rect.yMax, F(2, .5f))))); var e = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = 5, position = at, pressPosition = at }; var hits = new List<UnityEngine.EventSystems.RaycastResult>(); UnityEngine.EventSystems.EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) { Note("Nothing under the thumb on " + w[1]); break; } e.pointerPressRaycast = hits[0]; var got = w.Length > 3 && w[3] == "up" ? UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler) : UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, e, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler); { var p = Wait(.4f); while (p.MoveNext()) yield return null; } Note("Thumb on " + w[1] + " meets " + (got ? got.name : "nobody") + ": gas " + g.input.gas.ToString("0.00") + " brake " + g.input.brake.ToString("0.00") + " wheel " + g.input.wheel.ToString("0.00") + " held " + g.input.wheelHeld + " ers " + g.input.boost + " drift " + g.input.hand); break; }
                    case "film": { int frames = (int)(F(1, 5) * 15); Directory.CreateDirectory(Out + "/film"); for (int i = 0; i < frames; i++) { Shoot(cam, "film/" + n.ToString("00") + "-" + i.ToString("0000"), true, 80); yield return null; yield return null; } break; }
                    case "finish": { float end = Time.time + 400; float next = 0; while (g.stage != Stage.Over && Time.time < end) { if (Time.time > next) { next = Time.time + 15; Report(g); } yield return null; } { var p = Wait(4.2f); while (p.MoveNext()) yield return null; } Report(g); break; }
                    case "record": if (w[1] == "off") TapeOff(); else TapeOn(w[1]); break;
                    case "hand": g.input.hand = F(1) > 0; break;
                    case "look": g.input.look = new Vector2(F(1), F(2)); g.input.looking = true; { var p = Wait(.8f); while (p.MoveNext()) yield return null; } break;
                    // turn: puts the car against the way of the race, to see whether it gets back by itself
                    case "turn": g.me.pilot = null; person = false; g.me.Body.rotation = Quaternion.Euler(0, F(1, 180), 0) * g.me.Body.rotation; g.me.Velocity = Vector3.zero; g.input.Free(); g.input.gas = 1; break;
                    case "boost": g.input.boost = F(1) > 0; break;
                    case "menuend": g.ToMenu(); yield return null; break;
                    default: Note("What is " + line + "?"); break;
                }
            }
        }

        static void Report(Game g)
        {
            if (g.roaming) { var q = g.me.transform.position; int loose = 0, on = 0; foreach (var c in g.traffic.cars) { if (c.way != Traffic.Way.Off) on++; if (c.way == Traffic.Way.Loose) loose++; } Note("city " + q.x.ToString("0") + "," + q.z.ToString("0") + "  " + g.me.KmH.ToString("0") + " km/h  driven " + g.metres.ToString("0") + "  fastest " + g.top.ToString("0") + "  drift " + g.drift + "  traffic " + on + " loose " + (loose + g.traffic.loose.Count) + "  calls " + g.cityView.calls + " copies " + g.cityView.copies + "  y " + (q.y - g.city.Height(q.x, q.z)).ToString("0.000")); return; }
            var s = g.me.Sim; var t = new StringBuilder(); if (person) t.Append("knocks ").Append(knocks).Append("  "); t.Append("t ").Append(g.me.raceTime.ToString("0.0")).Append("  s ").Append(s.s.ToString("0")).Append("  x ").Append(s.x.ToString("0.0")).Append("  ").Append(g.me.KmH.ToString("0")).Append(" km/h  gear ").Append(s.drive.gear).Append("  rpm ").Append(s.drive.engineRpm.ToString("0")).Append("  lap ").Append(g.me.lap).Append("  place ").Append(g.me.place).Append("  best ").Append(g.me.bestLap.ToString("0.00")).Append("  y ").Append((g.me.transform.position.y - s.circuit.Height(s.s, s.x)).ToString("0.000")).Append(" | "); foreach (var c in g.order) t.Append(c.driver).Append(' ').Append(c.progress.ToString("0")).Append('/').Append(c.KmH.ToString("0")).Append("  "); Note(t.ToString());
        }

        public static void Apk()
        {
            if (!File.Exists(Builder.ScenePath) || Environment.GetEnvironmentVariable("KEEP_SCENE") != "yes") Builder.All(); Directory.CreateDirectory("build/Android"); Directory.CreateDirectory("build/Phone"); EditorUserBuildSettings.buildAppBundle = false; EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            // The same test key each time: a new APK then installs over the old one and keeps the records. Take your own key for a store.
            PlayerSettings.Android.useCustomKeystore = true; PlayerSettings.Android.keystoreName = Path.GetFullPath("ci/test.keystore"); PlayerSettings.Android.keystorePass = "android"; PlayerSettings.Android.keyaliasName = "androiddebugkey"; PlayerSettings.Android.keyaliasPass = "android";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Builder.ScenePath }, locationPathName = "build/Android/ApexDrive.apk", target = BuildTarget.Android, options = BuildOptions.CompressWithLz4HC }); Debug.Log("CI build: " + r.summary.result + " " + r.summary.totalSize); if (r.summary.result != BuildResult.Succeeded) { EditorApplication.Exit(1); return; }
            // The emulator of GitHub is a PC: it needs its own kind of APK, only for the test.
            if (Environment.GetEnvironmentVariable("PHONE") != "yes") return; var kind = PlayerSettings.Android.targetArchitectures; PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64; try { r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Builder.ScenePath }, locationPathName = "build/Phone/ApexDrive.apk", target = BuildTarget.Android, options = BuildOptions.CompressWithLz4 }); Debug.Log("CI test build: " + r.summary.result); } finally { PlayerSettings.Android.targetArchitectures = kind; }
        }
    }
}
