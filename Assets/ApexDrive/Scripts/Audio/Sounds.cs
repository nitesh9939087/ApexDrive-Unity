using System.Collections.Generic;
using UnityEngine;

namespace ApexDrive
{
    /// <summary>Everything one hears but the engines: wind, road, kerbs, walls, crowd, sea, rain, and short sounds.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        public static Sounds I; public GameAssets assets; public Save save; public F1Car car; public bool racing; public float crowd = .0f, duck = 1;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); readonly List<AudioSource> pool = new List<AudioSource>(); readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>(); int next; AudioReverbFilter hall; float inside, scrape, gulls = 6; bool pushed; float boostAt = -9; readonly AudioSource[] music = new AudioSource[2]; readonly float[] musicNow = new float[2];

        public void Begin(AudioListener ear)
        {
            I = this; foreach (var s in assets.sounds) clips[s.name] = s; for (int i = 0; i < 10; i++) pool.Add(Source("Short " + i, false));
            foreach (var n in new[] { "wind", "road", "kerb", "scrape", "squeal", "rain", "hiss", "crowd", "sea", "ers", "horn" }) if (clips.TryGetValue("loop_" + n, out var c)) { var s = Source("Loop " + n, true); s.clip = c; s.volume = 0; loops[n] = s; }
            for (int i = 0; i < 2; i++) if (clips.TryGetValue(i == 0 ? "music_menu" : "music_race", out var c)) { var s = music[i] = Source("Music " + i, true); s.clip = c; s.volume = 0; s.priority = 10; s.bypassListenerEffects = true; s.ignoreListenerPause = true; }
            hall = ear.gameObject.AddComponent<AudioReverbFilter>(); hall.reverbPreset = AudioReverbPreset.User; hall.dryLevel = 0; hall.room = -10000; hall.roomHF = -900; hall.decayTime = 2.4f; hall.decayHFRatio = .6f; hall.reflectionsLevel = -300; hall.reflectionsDelay = .012f; hall.reverbLevel = 300; hall.reverbDelay = .02f; hall.diffusion = 90; hall.density = 90; hall.enabled = false; Ui.sound = n => Play(n, .7f);
        }
        AudioSource Source(string name, bool loop) { var o = new GameObject(name); o.transform.SetParent(transform, false); var s = o.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0; s.dopplerLevel = 0; s.priority = loop ? 40 : 90; s.ignoreListenerPause = !loop; return s; }

        public void Play(string name, float volume = 1, float pitch = 1, float pan = 0)
        {
            if (!clips.TryGetValue(name, out var c) || save == null) return; volume *= 1.25f * save.world; if (volume < .01f) return; AudioSource s = null; for (int i = 0; i < pool.Count; i++) { var p = pool[(next + i) % pool.Count]; if (!p.isPlaying) { s = p; next += i + 1; break; } } if (!s) s = pool[next++ % pool.Count]; s.clip = c; s.volume = Mathf.Min(1, volume); s.pitch = pitch; s.panStereo = Mathf.Clamp(pan, -1, 1); s.Play();
        }

        void Loop(string n, float volume, float pitch, float dt, float rate = 9)
        {
            if (!loops.TryGetValue(n, out var s)) return; volume *= 1.35f * save.world * duck; s.volume = Mathf.Lerp(s.volume, volume, 1 - Mathf.Exp(-rate * dt)); s.pitch = Mathf.Lerp(s.pitch, pitch, 1 - Mathf.Exp(-12 * dt)); if (s.volume > .004f) { if (!s.isPlaying) { s.time = Random.value * s.clip.length * .9f; s.Play(); } } else if (s.isPlaying && volume < .003f) s.Stop();
        }

        // One piece for the menu, one for the race, there quietly behind the engine. The race piece begins with the start; the other fades in after it.
        void Music(float dt)
        {
            var g = Game.I; if (!g || save == null) return; var at = g.stage; bool stop = Time.timeScale == 0; int play = !g.Ready || at == Stage.Lights ? -1 : at == Stage.Racing || at == Stage.Over && g.hudCanvas.gameObject.activeSelf ? 1 : 0; bool race = play == 1;
            for (int i = 0; i < 2; i++)
            {
                var s = music[i]; if (!s) continue; float want = i == play ? save.music * (race ? stop ? .16f : .34f : .5f) : 0; musicNow[i] = Mathf.MoveTowards(musicNow[i], want, dt * (want > musicNow[i] ? .5f : .7f)); s.volume = musicNow[i];
                if (want > 0 && !s.isPlaying) { s.time = 0; s.Play(); } else if (want <= 0 && musicNow[i] < .002f && s.isPlaying) s.Stop();
            }
        }

        /// <summary>The circuit lies by the sea: waves and gulls.</summary>
        static bool Coast => !Game.I || (Game.I.OnRoad ? Game.I.Shore : Game.I.Track == 0); static bool Road => Game.I && Game.I.OnRoad;

        void Update()
        {
            Music(Mathf.Min(.05f, Time.unscaledDeltaTime));
            if (!car || save == null || car.Sim == null) return; float dt = Mathf.Min(.05f, Time.unscaledDeltaTime); var m = car.Sim; bool on = racing && Time.timeScale > 0; float v = on ? m.speed : 0, fast = Mathf.Clamp01(v / 85); inside = Mathf.Lerp(inside, m.circuit.InTunnel(m.s) ? 1 : 0, 1 - Mathf.Exp(-5 * dt));
            float slip = 0, kerb = 0; int soft = 0; for (int i = 0; i < 4; i++) { ref var w = ref m.wheels[i]; if (!w.grounded) continue; slip = Mathf.Max(slip, Mathf.Max((Mathf.Abs(w.slipAngle) - .12f) * 6, (Mathf.Abs(w.slipRatio) - .16f) * 3)); if (m.Arcade) slip = Mathf.Max(slip, Mathf.Clamp01((w.use - 1.02f) / 1.1f) * .55f); if (w.surface == Surface.Kerb) kerb = 1; else if (w.surface == Surface.Gravel) { kerb = Mathf.Max(kerb, .85f); soft++; } else if (w.surface == Surface.Grass) { kerb = Mathf.Max(kerb, .4f); soft++; } } slip *= 1 - soft * .25f;
            if (m.Arcade && m.brake > .6f && v > 12) slip = Mathf.Max(slip, m.brake * (.38f + .1f * Mathf.Sin(Time.unscaledTime * 75)));   // the brakes let the tyres go again and again, never quite
             slip = Mathf.Clamp01(slip) * Mathf.Clamp01(v / 8); scrape = Mathf.Max(Mathf.Max(car.scrape, car.rub * .7f), scrape * Mathf.Exp(-8 * dt));
            // The wind: hardly there in slow bends, from 160 km/h on it rushes, with a second, brighter layer on top.
            float rush = Mathf.Clamp01((v * 3.6f - 160) / 130); Loop("wind", fast * fast * .34f + Mathf.Pow(rush, 1.3f) * .5f, .7f + fast * .62f + rush * .18f, dt);  Loop("road", Mathf.Clamp01(v / 25) * (.12f + .2f * fast) * (1 + m.wet * .4f), .6f + fast * .8f, dt); Loop("kerb", kerb * Mathf.Clamp01(v / 12) * .95f, .55f + fast * 1.1f, dt, 25); Loop("scrape", on ? Mathf.Clamp01(scrape / 18) : 0, .8f + fast * .4f, dt, 25); Loop("squeal", Mathf.Pow(slip, 1.35f) * .6f * (1 - m.wet * .7f), .80f + .16f * slip + fast * .2f, dt, 14);   // first a whisper, then a scream
            Loop("rain", m.wet > .5f ? .34f * (1 - inside * .8f) : 0, 1, dt, 3); Loop("hiss", Mathf.Max(m.wet * fast * .4f, rush * .2f), .8f + fast * .5f + rush * .15f, dt); if (m.boosting && !pushed && on && m.Arcade && Time.time > boostAt + 1.5f) { boostAt = Time.time; Play("boost_0", .8f); } pushed = m.boosting; Loop("ers", m.boosting ? m.Arcade ? .5f : .3f : 0, .7f + fast * .9f, dt, 12); int zone = m.circuit.Zone(m.s); float sea = !Coast ? 0 : zone == 1 || zone == 4 || zone == 5 ? .22f : .08f; Loop("sea", sea * (1 - fast * .6f) * (1 - inside), 1, dt, 2); float near = Road ? 0 : zone == 0 ? .5f : zone == 1 ? .25f : .12f; bool horn = on && Road && Game.I.input.horn; Loop("horn", horn ? .3f : 0, 1, dt, horn ? 60 : 32); Loop("crowd", Mathf.Max(crowd, near * .5f) * (1 - inside), 1, dt, 2);
            bool wet = inside > .02f; if (hall.enabled != wet) hall.enabled = wet; if (wet) hall.room = Mathf.Lerp(-10000, -650, Mathf.Pow(inside, .16f)); gulls -= dt; if (gulls < 0) { gulls = 7 + Random.value * 16; if (Coast && zone != 3 && zone != 2 && v < 40) Play("gull_" + Random.Range(0, 3), .16f, .95f + Random.value * .1f, Random.Range(-.8f, .8f)); } crowd = Mathf.MoveTowards(crowd, 0, dt * .12f);
            if (car.hit > 1.2f) { float p = Mathf.Clamp01(car.hit / 12); Play(p > .55f ? "crash_0" : p > .2f ? "wall_0" : "touch_" + Random.Range(0, 2), .35f + .65f * p, .92f + Random.value * .16f, car.hitSide * .4f); }
        }
    }
}
