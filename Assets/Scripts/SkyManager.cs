using UnityEngine;

namespace ApexDrive
{
    public class SkyManager : MonoBehaviour
    {
        public Light sunLight;
        public int CurrentSky { get; private set; }
        public readonly string[] skyNames = { "SUNSET", "NIGHT", "SUNRISE" };

        private Texture2D sunsetExr;
        private Texture2D sunriseExr;
        private Material skyMat;

        private void Awake()
        {
            sunsetExr = Resources.Load<Texture2D>("Sky/venice_sunset_2k");
            sunriseExr = Resources.Load<Texture2D>("Sky/spruit_sunrise_2k");
            Material template = Resources.Load<Material>("Materials/SkyPanoramic");
            if (template != null)
            {
                skyMat = new Material(template);
            }
            else
            {
                Shader s = Shader.Find("Skybox/Panoramic");
                if (s != null) skyMat = new Material(s);
            }
        }

        public void ApplySky(int index)
        {
            CurrentSky = (index % 3 + 3) % 3;

            if (CurrentSky == 0) // Golden Sunset
            {
                if (skyMat != null && sunsetExr != null)
                {
                    skyMat.SetTexture("_MainTex", sunsetExr);
                    skyMat.SetFloat("_Exposure", 1.15f);
                    RenderSettings.skybox = skyMat;
                }
                if (sunLight != null)
                {
                    sunLight.color = new Color(1f, 0.78f, 0.52f);
                    sunLight.intensity = 1.75f;
                    sunLight.transform.rotation = Quaternion.Euler(22f, -35f, 0f);
                }
                RenderSettings.ambientLight = new Color(0.32f, 0.28f, 0.34f);
                RenderSettings.fogColor = new Color(0.86f, 0.62f, 0.44f);
            }
            else if (CurrentSky == 1) // Midnight Neon
            {
                if (skyMat != null && sunsetExr != null)
                {
                    skyMat.SetTexture("_MainTex", sunsetExr);
                    skyMat.SetFloat("_Exposure", 0.22f);
                    RenderSettings.skybox = skyMat;
                }
                if (sunLight != null)
                {
                    sunLight.color = new Color(0.35f, 0.55f, 1f);
                    sunLight.intensity = 0.65f;
                    sunLight.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
                }
                RenderSettings.ambientLight = new Color(0.10f, 0.14f, 0.24f);
                RenderSettings.fogColor = new Color(0.05f, 0.08f, 0.16f);
            }
            else // Misty Sunrise
            {
                if (skyMat != null && sunriseExr != null)
                {
                    skyMat.SetTexture("_MainTex", sunriseExr);
                    skyMat.SetFloat("_Exposure", 1.25f);
                    RenderSettings.skybox = skyMat;
                }
                if (sunLight != null)
                {
                    sunLight.color = new Color(1f, 0.90f, 0.76f);
                    sunLight.intensity = 1.85f;
                    sunLight.transform.rotation = Quaternion.Euler(18f, 40f, 0f);
                }
                RenderSettings.ambientLight = new Color(0.35f, 0.38f, 0.44f);
                RenderSettings.fogColor = new Color(0.78f, 0.76f, 0.72f);
            }

            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            DynamicGI.UpdateEnvironment();
        }

        public void NextSky() => ApplySky(CurrentSky + 1);
    }
}
