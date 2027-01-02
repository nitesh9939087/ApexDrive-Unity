using System.Collections.Generic;
using AroundTheGroundSimulator;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>The player's engine: the Vehicle Noise Synthesizer blends recordings under load and without, by revs. Each kind of engine has its own: V8, V10, V12, flat six, turbo, electric.</summary>
    public sealed class EngineVoice : MonoBehaviour
    {
        VehicleNoiseSynthesizer voice; F1Car car; Save save; int gear; float gas, runs = 1; bool off; public float duck = 1;

        /// <summary>The recordings are named after turns on the scale of the Formula car, 13200 at the limiter.</summary>
        public static float Turns(CarSpec c, float rpm) => c.motor == Motor.Race ? 4200 + Mathf.InverseLerp(c.voiceLow, c.voiceHigh, rpm) * 9000 : Mathf.Max(1500, rpm / c.voiceHigh * 13200);
        public static AudioClip[] Clips(GameAssets a, Motor m, bool on) { if (m != Motor.Race && a.engines != null) { string start = "engine_" + m.ToString().ToLowerInvariant() + (on ? "_on_" : "_off_"); var l = System.Array.FindAll(a.engines, c => c && c.name.StartsWith(start)); if (l.Length > 1) return l; } return on ? a.engineOn : a.engineOff; }
        static int Number(AudioClip c) => int.Parse(c.name.Substring(c.name.Length - 5));
        /// <summary>The one recording of an engine of the others, and the turns that it was made at.</summary>
        public static AudioClip One(GameAssets a, Motor m, out float turns) { AudioClip best = null; foreach (var c in Clips(a, m, true)) if (c && (!best || Mathf.Abs(Number(c) - 9700) < Mathf.Abs(Number(best) - 9700))) best = c; turns = best ? Number(best) : 9900; return best; }

        public static EngineVoice Make(GameAssets a, F1Car car, Save save)
        {
            var o = new GameObject("Engine voice"); o.SetActive(false); o.transform.SetParent(car.transform, false); o.transform.localPosition = new Vector3(0, .5f, -1.5f); var t = new GameObject("Template").AddComponent<AudioSource>(); t.transform.SetParent(o.transform, false); t.playOnAwake = false; t.spatialBlend = 0; t.dopplerLevel = 0; t.priority = 10; t.loop = true;
            var v = o.AddComponent<VehicleNoiseSynthesizer>(); v.audioSourceTemplate = t; var kind = car.Sim.spec.motor; bool electric = kind == Motor.Electric; v.acceleratingSounds = Bank(Clips(a, kind, true)); v.deceleratingSounds = Bank(Clips(a, kind, false)); v.cylinderCount = 6; v.maximumTheoricalRPM = 13500; v.rpmdeviation = 1000; v.masterVolume = 1; v.maxVolumeAcc = 1f; v.maxVolumeDcc = .72f; v.idleVolume = .45f; v.loadCrossoverPoint = .22f; v.loadBlendWidth = .3f; v.loadVolumeChangerMinValue = .45f; v.loadEffectivenessOnPitch = 0; v.pitchCurve = AnimationCurve.Constant(0, 1, car.Sim.spec.voicePitch); v.volumeCurve = AnimationCurve.Linear(0, electric ? .12f : .62f, 1, 1);
            v.distortionIntensity = 0; v.mufflingIntensity = 0; v.lowPassIntensity = 0; v.autoBlip = false; v.rpmResponseTime = .018f; v.loadResponseTime = .05f; v.pairHysteresisRpm = 60; v.useSharedMixerReverb = false; v.debug = false;
            AudioClip[] Some(params string[] n) { var l = new List<AudioClip>(); foreach (var x in n) { var c = a.Sound(x); if (c) l.Add(c); } return l.ToArray(); }
            v.enableExhaustBurble = !electric && Cars.Of(car.model).large <= 0; /* no diesel crackles */ v.burbleSounds = Some("pop_0", "pop_1", "pop_2", "pop_3", "crackle_0", "crackle_1"); v.burbleMinRPM = 8200; v.burbleVolume = .5f; v.burbleProbability = kind == Motor.V8 || kind == Motor.Turbo || kind == Motor.V8Turbo ? .65f : .4f; v.minBurbleDelay = .07f; v.maxBurbleDelay = .24f; v.enableDctShiftBurble = !electric; v.dctShiftBurbleSound = a.Sound("shift_0"); v.dctShiftBurbleVolume = .55f; v.dctShiftBurbleMinRPM = 6000; v.enableThrottleBody = !electric; v.intakeRoarSounds = new AudioClip[0]; v.throttleFlutterSounds = Some("flutter_0"); v.throttleFlutterVolume = kind == Motor.Turbo ? .7f : kind == Motor.V8Turbo || kind == Motor.V12Turbo ? .45f : .22f;   // the turbo lets its air go
            v.enableRedlineEffect = false; v.redlineSounds = new AudioClip[0];
            var e = o.AddComponent<EngineVoice>(); e.voice = v; e.car = car; e.save = save; o.SetActive(true); return e;
        }

        static List<VehicleNoiseSynthesizer.EngineAudioClipData> Bank(AudioClip[] clips)
        {
            var l = new List<VehicleNoiseSynthesizer.EngineAudioClipData>(); foreach (var c in clips) { int rpm = Number(c); l.Add(new VehicleNoiseSynthesizer.EngineAudioClipData { audioClip = c, rpmValue = rpm, loPitch = .6f, hiPitch = 1.6f }); } return l;
        }

        void Update()
        {
            if (!car || car.Sim == null) return; var s = car.Sim; float load = Mathf.Clamp01(s.throttle);
            // Switched off it runs down; the starter brings it back.
            if (car.show.EngineOff != off) { off = car.show.EngineOff; if (!off && Sounds.I && s.spec.motor != Motor.Electric) Sounds.I.Play("start_0", .8f * save.engine); } runs = Mathf.MoveTowards(runs, off ? 0 : 1, Time.deltaTime * (off ? 1.8f : 1.6f)); if (off) load = 0;
            voice.masterVolume = (s.Arcade ? .68f + .32f * gas : 1) * save.engine * duck * (Time.timeScale > 0 ? 1 : 0) * Mathf.Clamp01(runs * 1.4f); float turns = Turns(s.spec, s.drive.engineRpm) * Mathf.Lerp(.45f, 1, runs); voice.SetEngineState(turns, load, true);
            if (s.drive.gear != gear) { if (gear > 0 && s.speed > 8) voice.OnGearShift(); gear = s.drive.gear; } if (gas > .6f && load < .2f) voice.OnThrottleTipOut(turns, load); gas = Mathf.Lerp(gas, load, 1 - Mathf.Exp(-14 * Time.deltaTime));
        }
    }

    /// <summary>Engines of the nearest other cars, in space, with the falling tone when they pass by.</summary>
    public sealed class RivalVoices : MonoBehaviour
    {
        const int Voices = 4; readonly AudioSource[] from = new AudioSource[Voices]; readonly F1Car[] who = new F1Car[Voices]; readonly float[] loud = new float[Voices], pass = new float[Voices], made = new float[Voices]; GameAssets a; public Save save; public float duck = 1; public F1Car player; float look;

        public void Begin(GameAssets assets)
        {
            a = assets; for (int i = 0; i < Voices; i++) { var o = new GameObject("Rival voice " + i); o.transform.SetParent(transform, false); var s = from[i] = o.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.spatialBlend = 1; s.spread = 40; s.dopplerLevel = .85f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 5; s.maxDistance = 260; s.priority = 30 + i; s.volume = 0; s.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic; }
        }

        void LateUpdate()
        {
            if (save == null || !player) return; float dt = Mathf.Min(.05f, Time.deltaTime); look -= dt; var ear = player.transform.position;
            if (look < 0)
            {
                look = .25f; for (int i = 0; i < Voices; i++) if (who[i] && (!who[i].isActiveAndEnabled || (who[i].transform.position - ear).sqrMagnitude > 170 * 170)) who[i] = null;
                foreach (var c in F1Car.All)
                {
                    if (c == player || System.Array.IndexOf(who, c) >= 0) continue; float d = (c.transform.position - ear).sqrMagnitude; if (d > 150 * 150) continue; int worst = -1; float far = d * 1.3f; for (int i = 0; i < Voices; i++) { if (!who[i]) { worst = i; break; } float e = (who[i].transform.position - ear).sqrMagnitude; if (e > far) { far = e; worst = i; } } if (worst >= 0) { who[worst] = c; loud[worst] = 0; from[worst].Stop(); from[worst].clip = EngineVoice.One(a, c.Sim.spec.motor, out made[worst]); }
                }
            }
            for (int i = 0; i < Voices; i++)
            {
                var s = from[i]; var c = who[i]; if (!c || c.Sim == null || Time.timeScale == 0) { if (s.isPlaying) s.Stop(); continue; } s.transform.position = c.transform.position + Vector3.up * .5f; loud[i] = Mathf.Lerp(loud[i], .35f + .65f * c.Sim.throttle, 1 - Mathf.Exp(-6 * dt)); s.volume = loud[i] * save.engine * duck * (c.show.EngineOff ? 0 : 1); { var q = c.Sim.spec; s.pitch = EngineVoice.Turns(q, c.Sim.drive.engineRpm) / made[i] * q.voicePitch * (1 + (c.number % 5 - 2) * .012f); } if (!s.isPlaying) { s.time = Random.value * s.clip.length * .9f; s.Play(); }
                // A car that goes by close and much faster or slower.
                pass[i] -= dt; float gap = player.Sim.circuit.Ahead(player.Sim.s, c.Sim.s), off = player.Sim.forward - c.Sim.forward; if (pass[i] < 0 && Mathf.Abs(gap) < 4 && Mathf.Abs(off) > 13) { pass[i] = 4; if (Sounds.I) Sounds.I.Play("pass_" + Random.Range(0, 3), Mathf.Clamp01(Mathf.Abs(off) / 40) * .7f, 1, c.Sim.x > player.Sim.x ? .6f : -.6f); }
            }
        }
    }
}
