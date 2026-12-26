using UnityEngine;

namespace ApexDrive
{
    public class WeatherSystem : MonoBehaviour
    {
        public Transform player;
        public Material roadMaterial;
        public Light sunLight;
        public SkyManager skyManager;

        public int CurrentWeather { get; private set; } // 0=CLEAR, 1=RAIN, 2=STORM
        public readonly string[] weatherNames = { "CLEAR", "RAIN", "STORM" };

        private ParticleSystem rainPS;
        private AudioSource rainAudio;
        private AudioSource thunderAudio;
        private AudioClip thunderClip;

        private float lightningTimer = 5f;
        private float lightningFlash = 0f;
        private float baseSunIntensity = 1.75f;

        public void InitWeather()
        {
            // High-speed 3D Rain streaks attached above player
            var go = new GameObject("RainSystem");
            go.transform.parent = transform;
            rainPS = go.AddComponent<ParticleSystem>();
            var main = rainPS.main;
            main.startColor = new Color(0.76f, 0.88f, 1f, 0.52f);
            main.startSize = 0.09f;
            main.startLifetime = 0.55f;
            main.startSpeed = 42f;
            main.maxParticles = 900;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var shape = rainPS.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 1f, 45f);

            var em = rainPS.emission;
            em.rateOverTime = 0f;

            var r = rainPS.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.055f;
            r.lengthScale = 2.4f;
            Material tpl = Resources.Load<Material>("Materials/URPParticleTemplate");
            if (tpl != null) r.sharedMaterial = tpl;

            // Procedural Rain + Thunder audio
            int sr = 22050;
            AudioClip rClip = AudioClip.Create("RainLoop", sr * 2, 1, sr, false);
            float[] rData = new float[sr * 2];
            float lp = 0f;
            for (int i = 0; i < rData.Length; i++)
            {
                lp = Mathf.Lerp(lp, Random.Range(-1f, 1f), 0.18f);
                rData[i] = lp * 0.35f;
            }
            rClip.SetData(rData, 0);
            rainAudio = gameObject.AddComponent<AudioSource>();
            rainAudio.clip = rClip;
            rainAudio.loop = true;
            rainAudio.volume = 0f;
            rainAudio.Play();

            thunderClip = AudioClip.Create("Thunder", sr * 2, 1, sr, false);
            float[] tData = new float[sr * 2];
            float tlp = 0f;
            for (int i = 0; i < tData.Length; i++)
            {
                float p = (float)i / tData.Length;
                float env = Mathf.Pow(1f - p, 1.8f);
                tlp = Mathf.Lerp(tlp, Random.Range(-1f, 1f), 0.04f);
                tData[i] = (tlp * 1.4f + Mathf.Sin(2f * Mathf.PI * 38f * (i / (float)sr)) * 0.35f) * env;
            }
            thunderClip.SetData(tData, 0);
            thunderAudio = gameObject.AddComponent<AudioSource>();
            thunderAudio.volume = 0.65f;

            ApplyWeather(1); // Start with RAIN ON to immediately showcase Wet Mirror Asphalt!
        }

        public void NextWeather() => ApplyWeather((CurrentWeather + 1) % 3);

        public void ApplyWeather(int mode)
        {
            CurrentWeather = (mode % 3 + 3) % 3;
            bool raining = CurrentWeather >= 1;

            if (rainPS != null)
            {
                var em = rainPS.emission;
                em.rateOverTime = CurrentWeather == 0 ? 0f : (CurrentWeather == 1 ? 450f : 850f);
                if (raining && !rainPS.isPlaying) rainPS.Play();
            }

            // Wet Mirror-Reflective Asphalt shader update!
            if (roadMaterial != null)
            {
                if (roadMaterial.HasProperty("_Smoothness"))
                    roadMaterial.SetFloat("_Smoothness", raining ? 0.92f : 0.50f);
                if (roadMaterial.HasProperty("_Metallic"))
                    roadMaterial.SetFloat("_Metallic", raining ? 0.36f : 0.08f);
                Color roadTint = raining ? new Color(0.68f, 0.72f, 0.80f) : Color.white;
                roadMaterial.color = roadTint;
                if (roadMaterial.HasProperty("_BaseColor")) roadMaterial.SetColor("_BaseColor", roadTint);
            }

            if (sunLight != null) baseSunIntensity = sunLight.intensity;
        }

        private void Update()
        {
            if (player != null && rainPS != null)
            {
                rainPS.transform.position = player.position + new Vector3(0f, 16f, 18f);
                rainPS.transform.rotation = Quaternion.Euler(105f, 0f, 0f);
            }

            if (rainAudio != null)
            {
                float targetVol = CurrentWeather == 0 ? 0f : (CurrentWeather == 1 ? 0.16f : 0.28f);
                rainAudio.volume = Mathf.Lerp(rainAudio.volume, targetVol, Time.deltaTime * 3f);
            }

            // Storm Lightning Flashes
            if (CurrentWeather == 2 && sunLight != null)
            {
                lightningTimer -= Time.deltaTime;
                if (lightningTimer <= 0f)
                {
                    lightningTimer = Random.Range(4.5f, 10.5f);
                    lightningFlash = 1.0f;
                    if (thunderAudio != null && thunderClip != null)
                        thunderAudio.PlayOneShot(thunderClip, Random.Range(0.45f, 0.75f));
                }

                if (lightningFlash > 0.01f)
                {
                    lightningFlash = Mathf.MoveTowards(lightningFlash, 0f, Time.deltaTime * 4.5f);
                    sunLight.intensity = baseSunIntensity + lightningFlash * 4.2f;
                }
            }
        }
    }
}
