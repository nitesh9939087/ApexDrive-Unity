using UnityEngine;

namespace ShatterPulse
{
    public class ShatterAudio : MonoBehaviour
    {
        public static ShatterAudio Instance { get; private set; }
        public bool Muted { get; private set; }

        private AudioSource sfx;
        private AudioSource bgm;
        private AudioClip throwClip;
        private AudioClip crystalClip;
        private AudioClip glassCrashClip;
        private AudioClip powerupClip;
        private AudioClip hitPenaltyClip;

        // Pentatonic scale pitch multipliers for musical combo chimes!
        private readonly float[] scalePitches = { 1.0f, 1.122f, 1.26f, 1.498f, 1.682f, 2.0f, 2.245f };

        private void Awake()
        {
            Instance = this;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.volume = 0.72f;

            int sr = 22050;

            // 1. Crisp metallic orb launch whoosh
            throwClip = AudioClip.Create("OrbThrow", sr / 5, 1, sr, false);
            float[] td = new float[sr / 5];
            for (int i = 0; i < td.Length; i++)
            {
                float p = (float)i / td.Length;
                float t = i / (float)sr;
                float freq = Mathf.Lerp(420f, 140f, p);
                td[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f + Random.Range(-0.18f, 0.18f)) * (1f - p);
            }
            throwClip.SetData(td, 0);

            // 2. Crystalline glass chime shatter (ASMR sparkling harmonics!)
            crystalClip = AudioClip.Create("CrystalShatter", sr / 2, 1, sr, false);
            float[] cd = new float[sr / 2];
            for (int i = 0; i < cd.Length; i++)
            {
                float p = (float)i / cd.Length;
                float t = i / (float)sr;
                float env = Mathf.Pow(1f - p, 2.4f);
                float sparkle = Mathf.Sin(2f * Mathf.PI * 1046f * t) * 0.35f
                              + Mathf.Sin(2f * Mathf.PI * 1568f * t) * 0.28f
                              + Mathf.Sin(2f * Mathf.PI * 2637f * t) * 0.22f
                              + Random.Range(-0.22f, 0.22f) * Mathf.Pow(1f - p, 5f);
                cd[i] = Mathf.Clamp(sparkle * env, -0.95f, 0.95f);
            }
            crystalClip.SetData(cd, 0);

            // 3. Heavy glass pane smash
            glassCrashClip = AudioClip.Create("GlassSmash", sr / 2, 1, sr, false);
            float[] gd = new float[sr / 2];
            for (int i = 0; i < gd.Length; i++)
            {
                float p = (float)i / gd.Length;
                float t = i / (float)sr;
                float env = Mathf.Pow(1f - p, 1.9f);
                float s = Random.Range(-0.55f, 0.55f)
                        + Mathf.Sin(2f * Mathf.PI * 1950f * t) * 0.25f
                        + Mathf.Sin(2f * Mathf.PI * 3100f * t) * 0.20f
                        + Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.35f;
                gd[i] = Mathf.Clamp(s * env, -0.95f, 0.95f);
            }
            glassCrashClip.SetData(gd, 0);

            // 4. Power-up ascending synth swell
            powerupClip = AudioClip.Create("PowerUp", sr * 2 / 3, 1, sr, false);
            float[] pd = new float[sr * 2 / 3];
            for (int i = 0; i < pd.Length; i++)
            {
                float p = (float)i / pd.Length;
                float t = i / (float)sr;
                float f = Mathf.Lerp(330f, 1320f, p);
                pd[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.25f) * Mathf.Sin(p * Mathf.PI);
            }
            powerupClip.SetData(pd, 0);

            // 5. Heavy obstacle impact thud
            hitPenaltyClip = AudioClip.Create("PenaltyHit", sr / 2, 1, sr, false);
            float[] hd = new float[sr / 2];
            for (int i = 0; i < hd.Length; i++)
            {
                float p = (float)i / hd.Length;
                float t = i / (float)sr;
                hd[i] = (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 38f, p) * t) * 0.7f + Random.Range(-0.4f, 0.4f)) * Mathf.Pow(1f - p, 1.6f);
            }
            hitPenaltyClip.SetData(hd, 0);

            // 6. Deep hypnotic sci-fi ambient pad loop
            AudioClip padClip = AudioClip.Create("AmbientPad", sr * 4, 1, sr, false);
            float[] bg = new float[sr * 4];
            for (int i = 0; i < bg.Length; i++)
            {
                float t = i / (float)sr;
                float lfo = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                bg[i] = (Mathf.Sin(2f * Mathf.PI * 65.41f * t) * 0.30f
                       + Mathf.Sin(2f * Mathf.PI * 98.00f * t) * 0.20f
                       + Mathf.Sin(2f * Mathf.PI * 130.81f * t) * 0.14f) * lfo;
            }
            padClip.SetData(bg, 0);
            bgm = gameObject.AddComponent<AudioSource>();
            bgm.clip = padClip;
            bgm.loop = true;
            bgm.volume = 0.18f;
            bgm.Play();
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            AudioListener.volume = Muted ? 0f : 1f;
        }

        public void PlayThrow()
        {
            if (sfx == null) return;
            sfx.pitch = Random.Range(0.94f, 1.08f);
            sfx.PlayOneShot(throwClip, 0.45f);
        }

        public void PlayCrystal(int streak)
        {
            if (sfx == null) return;
            sfx.pitch = scalePitches[streak % scalePitches.Length];
            sfx.PlayOneShot(crystalClip, 0.78f);
        }

        public void PlayGlassSmash()
        {
            if (sfx == null) return;
            sfx.pitch = Random.Range(0.85f, 1.15f);
            sfx.PlayOneShot(glassCrashClip, 0.75f);
        }

        public void PlayPowerUp()
        {
            if (sfx == null) return;
            sfx.pitch = 1.0f;
            sfx.PlayOneShot(powerupClip, 0.80f);
        }

        public void PlayPenalty()
        {
            if (sfx == null) return;
            sfx.pitch = 0.9f;
            sfx.PlayOneShot(hitPenaltyClip, 0.85f);
        }
    }
}
