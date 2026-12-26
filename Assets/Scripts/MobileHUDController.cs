using UnityEngine;

namespace ApexDrive
{
    public class MobileHUDController : MonoBehaviour
    {
        public ApexCarController car;
        public TrafficManager traffic;
        public HighwayEndlessTrack track;
        public ChaseCameraRig camRig;
        public CarVisualLoader carLoader;
        public SkyManager skyMgr;

        private GUIStyle titleStyle;
        private GUIStyle speedStyle;
        private GUIStyle labelStyle;
        private GUIStyle subStyle;
        private GUIStyle btnStyle;
        private GUIStyle raceBtnStyle;
        private GUIStyle padStyle;
        private GUIStyle bannerStyle;
        private Texture2D glassBg;
        private Texture2D accentBg;
        private Texture2D padBg;
        private Texture2D nitroBg;
        private Texture2D shockBg;

        private void InitStyles()
        {
            if (speedStyle != null) return;

            glassBg = MakeTex(new Color(0.04f, 0.07f, 0.13f, 0.84f));
            accentBg = MakeTex(new Color(0.84f, 1f, 0.24f, 0.95f));
            padBg = MakeTex(new Color(0.08f, 0.13f, 0.22f, 0.62f));
            nitroBg = MakeTex(new Color(0.10f, 0.78f, 0.96f, 0.78f));
            shockBg = MakeTex(new Color(0.72f, 0.20f, 1.00f, 0.88f));

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft };
            titleStyle.normal.textColor = new Color(0.84f, 1f, 0.26f);

            speedStyle = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
            speedStyle.normal.textColor = new Color(0.84f, 1f, 0.26f);

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = Color.white;

            subStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Normal, alignment = TextAnchor.MiddleLeft };
            subStyle.normal.textColor = new Color(0.74f, 0.82f, 0.94f);

            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
            btnStyle.normal.background = glassBg;
            btnStyle.hover.background = glassBg;
            btnStyle.normal.textColor = Color.white;

            raceBtnStyle = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.BoldAndItalic };
            raceBtnStyle.normal.background = accentBg;
            raceBtnStyle.hover.background = accentBg;
            raceBtnStyle.normal.textColor = new Color(0.04f, 0.06f, 0.10f);

            padStyle = new GUIStyle(GUI.skin.box) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            padStyle.normal.background = padBg;
            padStyle.normal.textColor = Color.white;

            bannerStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
            bannerStyle.normal.textColor = new Color(0.32f, 0.94f, 1f);
        }

        private Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (car == null) return;
            InitStyles();

            float scale = Screen.height / 720f;
            float vw = Screen.width / scale;
            float vh = 720f;
            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));

            if (!car.isRacing) DrawGarageUI(vw, vh);
            else if (traffic != null && traffic.runFinished) DrawFinishUI(vw, vh);
            else if (car.isPaused) DrawPauseUI(vw, vh);
            else DrawRaceHUD(vw, vh, scale);

            GUI.matrix = prevMatrix;
        }

        private void DrawGarageUI(float w, float h)
        {
            CarSpec spec = carLoader.CurrentSpec;
            int idx = carLoader.CurrentIndex;
            bool unlocked = SaveSystem.IsCarUnlocked(idx);

            GUI.DrawTexture(new Rect(18f, 14f, w - 36f, 64f), glassBg);
            GUI.Label(new Rect(34f, 20f, 340f, 50f), "APEX DRIVE", titleStyle);
            GUI.Label(new Rect(w - 500f, 22f, 180f, 24f), $"CASH: ${SaveSystem.Cash}", labelStyle);
            GUI.Label(new Rect(w - 500f, 46f, 180f, 22f), $"CAR {idx + 1}/{CarCatalog.Cars.Length}", subStyle);

            string steerLabel = SaveSystem.SelectedSteer == SteerMode.Wheel ? "WHEEL" : (SaveSystem.SelectedSteer == SteerMode.Tilt ? "TILT" : "BUTTONS");
            if (GUI.Button(new Rect(w - 315f, 24f, 140f, 42f), "STEER: " + steerLabel, btnStyle))
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3);
            if (GUI.Button(new Rect(w - 165f, 24f, 130f, 42f), "SKY: " + skyMgr.skyNames[skyMgr.CurrentSky], btnStyle))
                skyMgr.NextSky();

            // Left Panel: Car Specs & Upgrades
            Rect left = new Rect(18f, 90f, 325f, h - 178f);
            GUI.DrawTexture(left, glassBg);
            GUI.Label(new Rect(34f, 100f, 295f, 30f), spec.name, labelStyle);
            GUI.Label(new Rect(34f, 128f, 295f, 24f), spec.desc, subStyle);

            int eng = SaveSystem.GetUpgrade("engine");
            int nit = SaveSystem.GetUpgrade("nitro");
            int arm = SaveSystem.GetUpgrade("armor");

            DrawStatBar(34f, 162f, 285f, "TOP SPEED", (spec.top + (eng - 1) * 14f) / 420f, $"{Mathf.RoundToInt(spec.top + (eng - 1) * 14f)} km/h");
            DrawStatBar(34f, 208f, 285f, "SHOCKWAVE", (spec.shock + (nit - 1) * 14f) / 460f, $"{Mathf.RoundToInt(spec.shock + (nit - 1) * 14f)} km/h");
            DrawStatBar(34f, 254f, 285f, "HANDLING", spec.handling / 1.35f, $"{spec.handling:F2}x");

            DrawUpgradeButton(34f, 310f, 285f, "ENGINE", "engine", eng);
            DrawUpgradeButton(34f, 366f, 285f, "NITRO", "nitro", nit);
            DrawUpgradeButton(34f, 422f, 285f, "ARMOR", "armor", arm);

            // Right Panel: 4 Exact Modes from apex-drive-web
            Rect right = new Rect(w - 270f, 90f, 252f, 288f);
            GUI.DrawTexture(right, glassBg);
            GUI.Label(new Rect(right.x + 16f, right.y + 10f, 220f, 26f), "GAME MODE", labelStyle);
            RaceMode cur = SaveSystem.SelectedMode;
            DrawModeBtn(right.x + 16f, right.y + 44f, 220f, "ENDLESS HIGHWAY", RaceMode.Endless, cur);
            DrawModeBtn(right.x + 16f, right.y + 98f, 220f, "TWO-WAY (2x CASH)", RaceMode.TwoWay, cur);
            DrawModeBtn(right.x + 16f, right.y + 152f, 220f, "TIME ATTACK (10 CP)", RaceMode.TimeAttack, cur);
            DrawModeBtn(right.x + 16f, right.y + 206f, 220f, "HEAT CHASE (POLICE)", RaceMode.HeatChase, cur);

            // Bottom Bar
            if (GUI.Button(new Rect(18f, h - 74f, 125f, 56f), "< PREV", btnStyle)) carLoader.PrevCar();
            if (GUI.Button(new Rect(153f, h - 74f, 125f, 56f), "NEXT >", btnStyle)) carLoader.NextCar();

            if (unlocked)
            {
                if (GUI.Button(new Rect(w - 280f, h - 76f, 262f, 60f), "PLAY RACE  >", raceBtnStyle)) StartRace();
            }
            else
            {
                bool canBuy = SaveSystem.Cash >= spec.price;
                if (GUI.Button(new Rect(w - 280f, h - 76f, 262f, 60f), $"BUY  ${spec.price}", canBuy ? raceBtnStyle : btnStyle) && canBuy)
                {
                    SaveSystem.Cash -= spec.price;
                    SaveSystem.UnlockCar(idx);
                }
            }
        }

        private void DrawStatBar(float x, float y, float w, string name, float fill, string val)
        {
            GUI.Label(new Rect(x, y, 160f, 20f), name, subStyle);
            GUI.Label(new Rect(x + w - 105f, y, 105f, 20f), val, subStyle);
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(x, y + 22f, w, 9f), Texture2D.whiteTexture);
            GUI.color = new Color(0.84f, 1f, 0.26f);
            GUI.DrawTexture(new Rect(x, y + 22f, w * Mathf.Clamp01(fill), 9f), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void DrawUpgradeButton(float x, float y, float w, string label, string key, int lvl)
        {
            int cost = SaveSystem.UpgradeCost(lvl);
            string txt = lvl >= 5 ? $"{label}  MAX" : $"{label} L{lvl}  (${cost})";
            if (GUI.Button(new Rect(x, y, w, 44f), txt, btnStyle) && lvl < 5 && SaveSystem.Cash >= cost)
            {
                SaveSystem.Cash -= cost;
                SaveSystem.SetUpgrade(key, lvl + 1);
            }
        }

        private void DrawModeBtn(float x, float y, float w, string label, RaceMode m, RaceMode active)
        {
            if (GUI.Button(new Rect(x, y, w, 44f), (m == active ? "> " : "") + label, m == active ? raceBtnStyle : btnStyle))
                SaveSystem.SelectedMode = m;
        }

        private void StartRace()
        {
            SaveSystem.SelectedCar = carLoader.CurrentIndex;
            track.ResetTrack();
            car.StartNewRun(carLoader.CurrentSpec);
            traffic.ResetForRun(SaveSystem.SelectedMode);
        }

        private void DrawRaceHUD(float w, float h, float scale)
        {
            Rect dash = new Rect(w * 0.5f - 155f, 12f, 310f, 104f);
            GUI.DrawTexture(dash, glassBg);

            int lit = Mathf.RoundToInt(car.rpmNorm * 12f);
            for (int i = 0; i < 12; i++)
            {
                GUI.color = i < lit
                    ? (i >= 9 ? Color.red : i >= 6 ? new Color(1f, 0.76f, 0.2f) : new Color(0.84f, 1f, 0.26f))
                    : new Color(1f, 1f, 1f, 0.16f);
                GUI.DrawTexture(new Rect(dash.x + 14f + i * 23.8f, dash.y + 8f, 19f, 7f), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            speedStyle.normal.textColor = car.isShockwave ? new Color(0.85f, 0.35f, 1f) : (car.isBoosting ? Color.cyan : new Color(0.84f, 1f, 0.26f));
            GUI.Label(new Rect(dash.x, dash.y + 18f, dash.width, 48f), $"G{car.gear}  {Mathf.RoundToInt(car.speedKmh)} km/h", speedStyle);

            // Nitro / Shockwave bar
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(dash.x + 16f, dash.y + 74f, dash.width - 32f, 12f), Texture2D.whiteTexture);
            GUI.color = car.isShockwave ? new Color(0.85f, 0.35f, 1f) : (car.nitro >= 98f ? Color.magenta : Color.cyan);
            float nFill = car.isShockwave ? (car.shockTime / 3.8f) : (car.nitro / 100f);
            GUI.DrawTexture(new Rect(dash.x + 16f, dash.y + 74f, (dash.width - 32f) * Mathf.Clamp01(nFill), 12f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // 4-Lane Radar
            Rect radar = new Rect(w * 0.5f - 95f, 122f, 190f, 36f);
            GUI.DrawTexture(radar, glassBg);
            float px = car.transform.position.x, pz = car.transform.position.z;
            foreach (var tc in traffic.pool)
            {
                float dz = tc.root.transform.position.z - pz;
                if (dz < -10f || dz > 165f) continue;
                float nx = Mathf.Clamp01((tc.root.transform.position.x + 7.5f) / 15f);
                float ny = 1f - Mathf.Clamp01((dz + 10f) / 175f);
                GUI.color = tc.oncoming ? Color.yellow : Color.cyan;
                GUI.DrawTexture(new Rect(radar.x + nx * (radar.width - 8f), radar.y + ny * (radar.height - 8f), 7f, 6f), Texture2D.whiteTexture);
            }
            GUI.color = new Color(0.84f, 1f, 0.26f);
            GUI.DrawTexture(new Rect(radar.x + Mathf.Clamp01((px + 7.5f) / 15f) * (radar.width - 10f), radar.y + radar.height - 9f, 9f, 7f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Top-Left Stats
            Rect stat = new Rect(16f, 12f, 240f, 108f);
            GUI.DrawTexture(stat, glassBg);
            GUI.Label(new Rect(28f, 18f, 215f, 24f), $"+${traffic.runCash}   {(car.distanceMeters / 1000f):F2} km", labelStyle);
            string modeLine = traffic.activeMode == RaceMode.TimeAttack
                ? $"CP {traffic.checkpointsCleared}/10   TIME {traffic.timeLeft:F1}s"
                : traffic.activeMode == RaceMode.HeatChase
                    ? $"HEAT LVL {traffic.heatLevel}   BUST {Mathf.RoundToInt(traffic.bustMeter)}%"
                    : $"SCORE {Mathf.FloorToInt(traffic.score)}   x{traffic.combo}";
            GUI.Label(new Rect(28f, 46f, 215f, 22f), modeLine, subStyle);
            GUI.color = new Color(1f, 1f, 1f, 0.16f);
            GUI.DrawTexture(new Rect(28f, 82f, 212f, 12f), Texture2D.whiteTexture);
            GUI.color = (car.hp / car.maxHp) > 0.35f ? new Color(0.32f, 0.96f, 0.62f) : Color.red;
            GUI.DrawTexture(new Rect(28f, 82f, 212f * Mathf.Clamp01(car.hp / car.maxHp), 12f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Top-Right Actions
            if (GUI.Button(new Rect(w - 208f, 12f, 92f, 44f), "CAM", btnStyle)) camRig?.NextView();
            if (GUI.Button(new Rect(w - 108f, 12f, 92f, 44f), "PAUSE", btnStyle)) car.isPaused = true;
            if (GUI.Button(new Rect(w - 208f, 62f, 92f, 44f), skyMgr.skyNames[skyMgr.CurrentSky], btnStyle)) skyMgr.NextSky();
            string sLbl = SaveSystem.SelectedSteer == SteerMode.Wheel ? "WHEEL" : (SaveSystem.SelectedSteer == SteerMode.Tilt ? "TILT" : "BTNS");
            if (GUI.Button(new Rect(w - 108f, 62f, 92f, 44f), sLbl, btnStyle))
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3);

            if (traffic.bannerTimer > 0f)
                GUI.Label(new Rect(w * 0.5f - 290f, 168f, 580f, 44f), traffic.lastBanner, bannerStyle);

            // Multi-touch Controls (Buttons, Steering Wheel Pad, or Tilt)
            float padW = 148f, padH = 120f;
            float botY = h - padH - 22f;
            Rect leftR = new Rect(22f, botY, padW, padH);
            Rect rightR = new Rect(36f + padW, botY, padW, padH);
            Rect wheelR = new Rect(22f, botY - 12f, padW * 2f + 14f, padH + 12f);
            Rect driftR = new Rect(w - padW * 2f - 36f, botY, padW, padH);
            Rect nitroR = new Rect(w - padW - 22f, botY - 14f, padW, padH + 14f);

            SteerMode sm = SaveSystem.SelectedSteer;
            if (sm == SteerMode.Buttons)
            {
                GUI.Box(leftR, "<", padStyle);
                GUI.Box(rightR, ">", padStyle);
            }
            else if (sm == SteerMode.Wheel)
            {
                GUI.Box(wheelR, "<  STEER WHEEL  >", padStyle);
            }

            GUI.Box(driftR, "DRIFT", padStyle);
            var prevBg = padStyle.normal.background;
            padStyle.normal.background = car.nitro >= 98f || car.isShockwave ? shockBg : nitroBg;
            GUI.Box(nitroR, car.nitro >= 98f ? "SHOCK!" : "NITRO", padStyle);
            padStyle.normal.background = prevBg;

            float steer = 0f;
            bool drift = false;
            bool nitro = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 vPos = new Vector2(t.position.x / scale, (Screen.height - t.position.y) / scale);
                if (sm == SteerMode.Buttons)
                {
                    if (leftR.Contains(vPos)) steer = -1f;
                    if (rightR.Contains(vPos)) steer = 1f;
                }
                else if (sm == SteerMode.Wheel && wheelR.Contains(vPos))
                {
                    steer = Mathf.Clamp(((vPos.x - wheelR.center.x) / (wheelR.width * 0.45f)), -1f, 1f);
                }
                if (driftR.Contains(vPos)) drift = true;
                if (nitroR.Contains(vPos)) nitro = true;
            }
            car.steerInput = steer;
            car.driftInput = drift;
            car.nitroInput = nitro;
        }

        private void DrawPauseUI(float w, float h)
        {
            Rect box = new Rect(w * 0.5f - 180f, h * 0.5f - 130f, 360f, 260f);
            GUI.DrawTexture(box, glassBg);
            GUI.Label(new Rect(box.x, box.y + 18f, box.width, 46f), "PAUSED", speedStyle);
            if (GUI.Button(new Rect(box.x + 40f, box.y + 82f, 280f, 52f), "RESUME", raceBtnStyle)) car.isPaused = false;
            if (GUI.Button(new Rect(box.x + 40f, box.y + 146f, 280f, 46f), "RESTART", btnStyle)) StartRace();
            if (GUI.Button(new Rect(box.x + 40f, box.y + 202f, 280f, 44f), "GARAGE", btnStyle))
            {
                traffic.SetEntitiesVisible(false);
                car.EnterGaragePose();
            }
        }

        private void DrawFinishUI(float w, float h)
        {
            Rect box = new Rect(w * 0.5f - 230f, h * 0.5f - 185f, 460f, 370f);
            GUI.DrawTexture(box, glassBg);
            string heading = traffic.wonTimeAttack ? "FINISHED!" : (traffic.wasBusted ? "BUSTED!" : (car.isCrashed ? "WRECKED!" : "TIME UP!"));
            GUI.Label(new Rect(box.x, box.y + 18f, box.width, 48f), heading, speedStyle);

            float y = box.y + 82f;
            GUI.Label(new Rect(box.x + 36f, y, 388f, 28f), $"SCORE: {Mathf.FloorToInt(traffic.score)}   (BEST: {SaveSystem.GetBest(traffic.activeMode)})", labelStyle);
            GUI.Label(new Rect(box.x + 36f, y + 34f, 388f, 26f), $"DISTANCE: {(car.distanceMeters / 1000f):F2} km   TOP: {Mathf.RoundToInt(car.maxSpeedReached)} km/h", subStyle);
            GUI.Label(new Rect(box.x + 36f, y + 66f, 388f, 26f), $"NEAR MISSES: {traffic.nearMissCount}", subStyle);
            GUI.Label(new Rect(box.x + 36f, y + 104f, 388f, 34f), $"EARNED: +${traffic.runCash}   (BANK: ${SaveSystem.Cash})", labelStyle);

            if (GUI.Button(new Rect(box.x + 36f, box.y + 240f, 388f, 56f), "RACE AGAIN", raceBtnStyle)) StartRace();
            if (GUI.Button(new Rect(box.x + 36f, box.y + 306f, 388f, 46f), "GARAGE (21 CARS)", btnStyle))
            {
                traffic.SetEntitiesVisible(false);
                car.EnterGaragePose();
            }
        }
    }
}
