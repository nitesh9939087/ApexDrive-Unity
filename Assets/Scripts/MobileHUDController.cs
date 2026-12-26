using UnityEngine;

namespace ApexDrive
{
    public class MobileHUDController : MonoBehaviour
    {
        public ApexCarController car;
        public TrafficManager traffic;
        public ChaseCameraRig camRig;
        public CarVisualLoader carLoader;
        public SkyManager skyMgr;

        private GUIStyle speedStyle;
        private GUIStyle infoStyle;
        private GUIStyle btnStyle;
        private GUIStyle smallBtnStyle;
        private GUIStyle bannerStyle;
        private Texture2D darkPanel;

        private void InitStyles()
        {
            if (speedStyle != null) return;

            darkPanel = new Texture2D(1, 1);
            darkPanel.SetPixel(0, 0, new Color(0.04f, 0.07f, 0.13f, 0.78f));
            darkPanel.Apply();

            speedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 42,
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter
            };
            speedStyle.normal.textColor = new Color(0.84f, 1f, 0.26f);

            infoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            infoStyle.normal.textColor = Color.white;

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold
            };

            smallBtnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };

            bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.BoldAndItalic,
                alignment = TextAnchor.MiddleCenter
            };
            bannerStyle.normal.textColor = new Color(0.34f, 0.92f, 1f);
        }

        private void OnGUI()
        {
            if (car == null) return;
            InitStyles();

            float w = Screen.width;
            float h = Screen.height;

            // Top-center Speedometer + RPM + Nitro
            Rect dash = new Rect(w * 0.5f - 135f, 16f, 270f, 108f);
            GUI.DrawTexture(dash, darkPanel);

            // 12-segment RPM shift lights
            int lit = Mathf.RoundToInt(car.rpmNorm * 12f);
            for (int i = 0; i < 12; i++)
            {
                GUI.color = i < lit
                    ? (i >= 9 ? Color.red : i >= 6 ? new Color(1f, 0.76f, 0.2f) : new Color(0.84f, 1f, 0.26f))
                    : new Color(1f, 1f, 1f, 0.16f);
                GUI.DrawTexture(new Rect(dash.x + 14f + i * 20.5f, dash.y + 8f, 17f, 7f), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            speedStyle.normal.textColor = car.isBoosting ? Color.cyan : new Color(0.84f, 1f, 0.26f);
            GUI.Label(new Rect(dash.x, dash.y + 18f, dash.width, 50f),
                $"G{car.gear}  {Mathf.RoundToInt(car.speedKmh)} km/h", speedStyle);

            // Nitro Bar
            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTexture(new Rect(dash.x + 16f, dash.y + 74f, dash.width - 32f, 12f), Texture2D.whiteTexture);
            GUI.color = car.isBoosting ? Color.cyan : new Color(0.84f, 1f, 0.26f);
            GUI.DrawTexture(new Rect(dash.x + 16f, dash.y + 74f, (dash.width - 32f) * (car.nitro / 100f), 12f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Live 4-Lane Traffic Radar below dash
            Rect radar = new Rect(w * 0.5f - 90f, 130f, 180f, 38f);
            GUI.DrawTexture(radar, darkPanel);
            if (traffic != null)
            {
                float px = car.transform.position.x;
                float pz = car.transform.position.z;
                foreach (var tc in traffic.pool)
                {
                    float dz = tc.root.transform.position.z - pz;
                    if (dz < -10f || dz > 160f) continue;
                    float nx = Mathf.Clamp01((tc.root.transform.position.x + 7.5f) / 15f);
                    float ny = 1f - Mathf.Clamp01((dz + 10f) / 170f);
                    bool danger = Mathf.Abs(tc.root.transform.position.x - px) < 2.3f && dz > 0f && dz < 75f;
                    GUI.color = danger ? new Color(1f, 0.45f, 0.25f) : Color.cyan;
                    GUI.DrawTexture(new Rect(radar.x + nx * (radar.width - 8f), radar.y + ny * (radar.height - 8f), 7f, 6f), Texture2D.whiteTexture);
                }
                float pnx = Mathf.Clamp01((px + 7.5f) / 15f);
                GUI.color = new Color(0.84f, 1f, 0.26f);
                GUI.DrawTexture(new Rect(radar.x + pnx * (radar.width - 10f), radar.y + radar.height - 9f, 9f, 7f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            // Top-left Cash, Score & HP
            Rect statBox = new Rect(16f, 16f, 200f, 96f);
            GUI.DrawTexture(statBox, darkPanel);
            GUI.Label(new Rect(26f, 20f, 185f, 28f), $"${traffic.cash}", infoStyle);
            GUI.Label(new Rect(26f, 48f, 185f, 26f), $"SCORE {Mathf.FloorToInt(traffic.score)}", infoStyle);
            GUI.color = car.hp > 35f ? new Color(0.35f, 0.95f, 0.65f) : Color.red;
            GUI.DrawTexture(new Rect(26f, 82f, 178f * (car.hp / 100f), 12f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Top-right Quick Actions (CAM, CAR, SKY, TILT)
            if (GUI.Button(new Rect(w - 196f, 16f, 88f, 46f), "CAM", smallBtnStyle))
                camRig?.NextView();
            if (GUI.Button(new Rect(w - 102f, 16f, 88f, 46f), "CAR", smallBtnStyle))
                carLoader?.NextCar();
            if (GUI.Button(new Rect(w - 196f, 68f, 88f, 46f), skyMgr != null ? skyMgr.skyNames[skyMgr.CurrentSky] : "SKY", smallBtnStyle))
                skyMgr?.NextSky();
            if (GUI.Button(new Rect(w - 102f, 68f, 88f, 46f), car.useTilt ? "TILT ON" : "TOUCH", smallBtnStyle))
                car.useTilt = !car.useTilt;

            if (traffic != null && traffic.bannerTimer > 0f)
                GUI.Label(new Rect(w * 0.5f - 250f, 174f, 500f, 42f), traffic.lastBanner, bannerStyle);

            if (car.isCrashed)
            {
                Rect over = new Rect(w * 0.5f - 180f, h * 0.38f, 360f, 170f);
                GUI.DrawTexture(over, darkPanel);
                GUI.Label(new Rect(over.x, over.y + 18f, over.width, 46f), "WRECKED!", speedStyle);
                if (GUI.Button(new Rect(over.x + 50f, over.y + 84f, 260f, 62f), "RACE AGAIN", btnStyle))
                    car.ResetCar();
                return;
            }

            // Multi-touch Controls
            float btnW = Mathf.Min(138f, w * 0.19f);
            float btnH = Mathf.Min(115f, h * 0.17f);
            float bottomY = h - btnH - 24f;

            Rect leftRect = new Rect(20f, bottomY, btnW, btnH);
            Rect rightRect = new Rect(34f + btnW, bottomY, btnW, btnH);
            Rect driftRect = new Rect(w - btnW * 2f - 34f, bottomY, btnW, btnH);
            Rect nitroRect = new Rect(w - btnW - 20f, bottomY - 14f, btnW, btnH + 14f);

            if (!car.useTilt)
            {
                GUI.Box(leftRect, "LEFT", btnStyle);
                GUI.Box(rightRect, "RIGHT", btnStyle);
            }
            GUI.Box(driftRect, "DRIFT", btnStyle);
            GUI.color = new Color(0.84f, 1f, 0.26f);
            GUI.Box(nitroRect, "NITRO", btnStyle);
            GUI.color = Color.white;

            float steer = 0f;
            bool drift = false;
            bool nitro = false;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 guiPos = new Vector2(t.position.x, h - t.position.y);
                if (!car.useTilt && leftRect.Contains(guiPos)) steer = -1f;
                if (!car.useTilt && rightRect.Contains(guiPos)) steer = 1f;
                if (driftRect.Contains(guiPos)) drift = true;
                if (nitroRect.Contains(guiPos)) nitro = true;
            }

            car.steerInput = steer;
            car.driftInput = drift;
            car.nitroInput = nitro;
        }
    }
}
