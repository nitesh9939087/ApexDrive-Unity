using UnityEngine;

namespace ApexDrive
{
    public class MobileHUDController : MonoBehaviour
    {
        public ApexCarController car;
        public CarVisualLoader loader;
        public TrafficManager traffic;
        public HighwayEndlessTrack track;
        public ChaseCameraRig camRig;
        public SkyManager sky;

        private Texture2D texDarkGlass;
        private Texture2D texDeepPanel;
        private Texture2D texCyan;
        private Texture2D texMagenta;
        private Texture2D texGold;
        private Texture2D texGreen;
        private Texture2D texRed;
        private Texture2D texWhite;
        private Texture2D texBtnIdle;

        private GUIStyle lblBig;
        private GUIStyle lblMed;
        private GUIStyle lblSmall;
        private GUIStyle lblBanner;
        private GUIStyle btnStyle;
        private bool stylesReady;

        private float wheelAngleVisual;
        private bool showUpgradePanel;

        private readonly string[] modeNames = { "ENDLESS", "TWO-WAY 2X", "TIME ATTACK", "HEAT CHASE" };
        private readonly string[] steerNames = { "BTNS", "WHEEL", "TILT" };

        private void Awake()
        {
            texDarkGlass = MakeTex(new Color(0.04f, 0.06f, 0.10f, 0.78f));
            texDeepPanel = MakeTex(new Color(0.02f, 0.03f, 0.06f, 0.90f));
            texCyan      = MakeTex(new Color(0.08f, 0.88f, 1.00f, 0.95f));
            texMagenta   = MakeTex(new Color(0.96f, 0.16f, 0.88f, 0.95f));
            texGold      = MakeTex(new Color(1.00f, 0.76f, 0.12f, 0.95f));
            texGreen     = MakeTex(new Color(0.18f, 0.95f, 0.48f, 0.95f));
            texRed       = MakeTex(new Color(0.98f, 0.18f, 0.22f, 0.95f));
            texWhite     = MakeTex(new Color(1f, 1f, 1f, 0.90f));
            texBtnIdle   = MakeTex(new Color(0.06f, 0.09f, 0.15f, 0.68f));
        }

        private Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void EnsureStyles()
        {
            if (stylesReady) return;
            stylesReady = true;

            lblBig = new GUIStyle(GUI.skin.label) { fontSize = 36, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
            lblBig.normal.textColor = Color.white;

            lblMed = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            lblMed.normal.textColor = Color.white;

            lblSmall = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            lblSmall.normal.textColor = new Color(0.84f, 0.90f, 0.96f);

            lblBanner = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
            lblBanner.normal.textColor = Color.white;

            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            btnStyle.normal.background = texBtnIdle;
            btnStyle.hover.background = texDarkGlass;
            btnStyle.active.background = texCyan;
            btnStyle.normal.textColor = Color.white;
        }

        private void DrawNeonPanel(Rect r, Texture2D bg, Texture2D accent, float barH = 3f)
        {
            GUI.DrawTexture(r, bg);
            if (accent != null)
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, barH), accent);
        }

        private void OnGUI()
        {
            if (car == null || loader == null || traffic == null) return;
            EnsureStyles();

            float scale = Mathf.Clamp(Screen.height / 720f, 0.72f, 2.2f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            if (!car.isRacing)
            {
                DrawGarageUI(w, h);
                return;
            }

            if (traffic.runFinished)
            {
                DrawGameOverUI(w, h);
                return;
            }

            if (car.isPaused)
            {
                DrawPauseUI(w, h);
                return;
            }

            DrawRacingHUD(w, h);
        }

        private void DrawGarageUI(float w, float h)
        {
            CarSpec spec = loader.CurrentSpec;
            bool unlocked = SaveSystem.IsCarUnlocked(loader.CurrentIndex);
            string paintName = ModelUtils.PaintNames[SaveSystem.SelectedPaint % ModelUtils.PaintNames.Length];

            // Top Brand & Wallet Bar
            DrawNeonPanel(new Rect(18, 14, w - 36, 56), texDarkGlass, texCyan, 3f);
            lblBig.alignment = TextAnchor.MiddleLeft;
            lblBig.fontSize = 26;
            lblBig.normal.textColor = new Color(0.12f, 0.90f, 1f);
            GUI.Label(new Rect(34, 18, 280, 48), "APEX DRIVE // PRO", lblBig);

            lblMed.alignment = TextAnchor.MiddleRight;
            lblMed.normal.textColor = new Color(1f, 0.82f, 0.18f);
            GUI.Label(new Rect(w - 280, 20, 244, 44), "$ " + SaveSystem.Cash.ToString("N0"), lblMed);
            lblMed.normal.textColor = Color.white;

            // Left Panel: Car Specs + Paint + Upgrades
            DrawNeonPanel(new Rect(18, 82, 330, 320), texDarkGlass, texGold, 3f);
            lblBig.fontSize = 24;
            lblBig.normal.textColor = Color.white;
            GUI.Label(new Rect(32, 92, 300, 34), spec.name, lblBig);

            lblSmall.normal.textColor = new Color(0.75f, 0.85f, 0.95f);
            GUI.Label(new Rect(32, 126, 300, 36), spec.desc, lblSmall);

            // Stat Bars
            DrawStatBar(32, 168, 296, "TOP SPEED", (spec.top + (SaveSystem.GetUpgrade("eng") - 1) * 14f) / 420f, texCyan);
            DrawStatBar(32, 202, 296, "ACCEL", (spec.acc + (SaveSystem.GetUpgrade("trb") - 1) * 9f) / 145f, texGold);
            DrawStatBar(32, 236, 296, "HANDLING", spec.handling / 1.35f, texGreen);
            DrawStatBar(32, 270, 296, "SHOCKWAVE", spec.shock / 430f, texMagenta);

            // Paint & Upgrades buttons
            if (GUI.Button(new Rect(32, 312, 144, 40), "PAINT: " + paintName, btnStyle))
                loader.CyclePaint();

            if (GUI.Button(new Rect(184, 312, 144, 40), showUpgradePanel ? "CLOSE TUNING" : "TUNING SHOP", btnStyle))
                showUpgradePanel = !showUpgradePanel;

            // Car Switcher
            if (GUI.Button(new Rect(32, 358, 92, 36), "< PREV", btnStyle))
            {
                loader.PrevCar();
                SaveSystem.SelectedCar = loader.CurrentIndex;
            }
            lblSmall.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(128, 358, 102, 36), (loader.CurrentIndex + 1) + " / " + CarCatalog.Cars.Length, lblSmall);
            lblSmall.alignment = TextAnchor.MiddleLeft;
            if (GUI.Button(new Rect(236, 358, 92, 36), "NEXT >", btnStyle))
            {
                loader.NextCar();
                SaveSystem.SelectedCar = loader.CurrentIndex;
            }

            // Optional Tuning Upgrade Drawer
            if (showUpgradePanel)
            {
                DrawNeonPanel(new Rect(18, 412, 330, 152), texDeepPanel, texMagenta, 3f);
                DrawUpgradeRow(32, 424, "ENGINE", "eng");
                DrawUpgradeRow(32, 468, "TURBO", "trb");
                DrawUpgradeRow(32, 512, "NITRO", "nos");
            }

            // Right Panel: Mode, Sky & Controls
            DrawNeonPanel(new Rect(w - 280, 82, 262, 248), texDarkGlass, texCyan, 3f);
            lblSmall.normal.textColor = new Color(0.12f, 0.90f, 1f);
            GUI.Label(new Rect(w - 266, 90, 230, 24), "SELECT RACE MODE", lblSmall);
            for (int i = 0; i < 4; i++)
            {
                Rect mr = new Rect(w - 266, 118 + i * 44, 234, 38);
                bool sel = (int)SaveSystem.SelectedMode == i;
                if (sel) GUI.DrawTexture(new Rect(mr.x - 2, mr.y - 2, mr.width + 4, mr.height + 4), texCyan);
                if (GUI.Button(mr, modeNames[i], btnStyle)) SaveSystem.SelectedMode = (RaceMode)i;
            }

            // Sky & Control toggles below mode
            if (GUI.Button(new Rect(w - 280, 340, 126, 44), sky != null ? sky.skyNames[sky.CurrentSky] : "SKY", btnStyle))
                if (sky != null) sky.NextSky();

            if (GUI.Button(new Rect(w - 144, 340, 126, 44), "CTRL: " + steerNames[(int)SaveSystem.SelectedSteer], btnStyle))
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3);

            // Bottom Center PLAY / BUY CTA
            Rect playRect = new Rect(w * 0.5f - 170, h - 92, 340, 68);
            GUI.DrawTexture(new Rect(playRect.x - 3, playRect.y - 3, playRect.width + 6, playRect.height + 6), unlocked ? texGreen : texGold);
            GUI.DrawTexture(playRect, texDeepPanel);

            if (unlocked)
            {
                if (GUI.Button(playRect, "RACE NOW  >>", btnStyle))
                {
                    showUpgradePanel = false;
                    track.ResetTrack();
                    car.StartNewRun(spec);
                    traffic.ResetForRun(SaveSystem.SelectedMode);
                }
            }
            else
            {
                bool canAfford = SaveSystem.Cash >= spec.price;
                if (GUI.Button(playRect, "UNLOCK  $" + spec.price.ToString("N0"), btnStyle) && canAfford)
                {
                    SaveSystem.Cash -= spec.price;
                    SaveSystem.UnlockCar(loader.CurrentIndex);
                }
            }

            lblSmall.alignment = TextAnchor.MiddleCenter;
            lblSmall.normal.textColor = new Color(0.8f, 0.85f, 0.92f, 0.75f);
            GUI.Label(new Rect(w * 0.5f - 180, h - 24, 360, 22), "SWIPE CENTER TO ROTATE 3D CAR", lblSmall);
            lblSmall.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawUpgradeRow(float x, float y, string label, string key)
        {
            int lvl = SaveSystem.GetUpgrade(key);
            int cost = SaveSystem.UpgradeCost(lvl);
            lblSmall.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y, 140, 34), label + "  LV." + lvl + "/5", lblSmall);
            if (lvl < 5)
            {
                if (GUI.Button(new Rect(x + 150, y, 146, 34), "UPGRADE $" + cost, btnStyle) && SaveSystem.Cash >= cost)
                {
                    SaveSystem.Cash -= cost;
                    SaveSystem.SetUpgrade(key, lvl + 1);
                }
            }
            else
            {
                lblSmall.normal.textColor = new Color(0.2f, 1f, 0.5f);
                GUI.Label(new Rect(x + 175, y, 120, 34), "MAXED", lblSmall);
            }
        }

        private void DrawStatBar(float x, float y, float w, string name, float norm, Texture2D fill)
        {
            lblSmall.fontSize = 13;
            lblSmall.normal.textColor = new Color(0.8f, 0.86f, 0.94f);
            GUI.Label(new Rect(x, y, 100, 22), name, lblSmall);
            GUI.DrawTexture(new Rect(x + 104, y + 6, w - 104, 11), texDeepPanel);
            GUI.DrawTexture(new Rect(x + 104, y + 6, (w - 104) * Mathf.Clamp01(norm), 11), fill);
            lblSmall.fontSize = 15;
        }

        private void DrawRacingHUD(float w, float h)
        {
            // Top-Left: Score, Distance, Cash, Health & Takedowns
            DrawNeonPanel(new Rect(14, 12, 232, 102), texDarkGlass, texCyan, 3f);
            lblMed.alignment = TextAnchor.MiddleLeft;
            lblMed.normal.textColor = new Color(1f, 0.82f, 0.18f);
            GUI.Label(new Rect(24, 16, 110, 26), "+$" + traffic.runCash, lblMed);
            lblSmall.normal.textColor = new Color(0.85f, 0.92f, 1f);
            GUI.Label(new Rect(136, 18, 100, 24), (car.distanceMeters / 1000f).ToString("0.00") + " km", lblSmall);

            GUI.Label(new Rect(24, 44, 212, 24), "SCORE " + Mathf.FloorToInt(traffic.score) + "   x" + traffic.combo, lblSmall);
            if (traffic.takedownCount > 0)
            {
                lblSmall.normal.textColor = new Color(1f, 0.25f, 0.9f);
                GUI.Label(new Rect(24, 66, 212, 20), "TAKEDOWNS: " + traffic.takedownCount, lblSmall);
            }

            // Car HP Bar
            GUI.DrawTexture(new Rect(24, 92, 208, 11), texDeepPanel);
            Texture2D hpCol = car.hp > 40f ? texGreen : texRed;
            GUI.DrawTexture(new Rect(24, 92, 208 * (car.hp / car.maxHp), 11), hpCol);

            // Top-Center: Pro Digital Speedometer + RPM + Nitro/Shockwave Bar
            Rect speedRect = new Rect(w * 0.5f - 148, 12, 296, 98);
            DrawNeonPanel(speedRect, texDarkGlass, car.isShockwave ? texMagenta : texGold, 3f);

            // 12-segment RPM LED strip
            for (int i = 0; i < 12; i++)
            {
                bool lit = car.rpmNorm >= (i / 12f);
                Texture2D seg = !lit ? texDeepPanel : (i >= 10 ? texRed : i >= 7 ? texGold : texGreen);
                GUI.DrawTexture(new Rect(speedRect.x + 16 + i * 22, speedRect.y + 10, 18, 8), seg);
            }

            lblBig.alignment = TextAnchor.MiddleCenter;
            lblBig.fontSize = 36;
            lblBig.normal.textColor = car.isShockwave ? new Color(1f, 0.3f, 1f) : (car.isBoosting ? new Color(0.15f, 0.92f, 1f) : new Color(0.95f, 1f, 0.25f));
            GUI.Label(new Rect(speedRect.x, speedRect.y + 20, speedRect.width, 46), "G" + car.gear + "   " + Mathf.RoundToInt(car.speedKmh) + " km/h", lblBig);

            // Nitro / Shockwave Gauge
            GUI.DrawTexture(new Rect(speedRect.x + 16, speedRect.y + 72, speedRect.width - 32, 14), texDeepPanel);
            Texture2D nitTex = (car.nitro >= 99.5f || car.isShockwave) ? texMagenta : texCyan;
            GUI.DrawTexture(new Rect(speedRect.x + 16, speedRect.y + 72, (speedRect.width - 32) * (car.nitro / 100f), 14), nitTex);

            // Mini Radar below speedo
            DrawRadar(new Rect(w * 0.5f - 84, 114, 168, 28));

            // Mode-specific HUD strip
            if (traffic.activeMode == RaceMode.TimeAttack)
            {
                DrawNeonPanel(new Rect(w * 0.5f - 120, 148, 240, 32), texDarkGlass, texGold, 2f);
                lblSmall.alignment = TextAnchor.MiddleCenter;
                lblSmall.normal.textColor = traffic.timeLeft < 6f ? new Color(1f, 0.25f, 0.25f) : Color.white;
                GUI.Label(new Rect(w * 0.5f - 120, 150, 240, 28), "TIME " + traffic.timeLeft.ToString("0.0") + "s  |  CP " + traffic.checkpointsCleared + "/10", lblSmall);
                lblSmall.alignment = TextAnchor.MiddleLeft;
            }
            else if (traffic.activeMode == RaceMode.HeatChase)
            {
                DrawNeonPanel(new Rect(w * 0.5f - 120, 148, 240, 34), texDarkGlass, texRed, 2f);
                lblSmall.alignment = TextAnchor.MiddleCenter;
                lblSmall.normal.textColor = new Color(1f, 0.35f, 0.35f);
                GUI.Label(new Rect(w * 0.5f - 120, 150, 240, 20), "HEAT LVL " + traffic.heatLevel + "  |  BUST " + Mathf.RoundToInt(traffic.bustMeter) + "%", lblSmall);
                GUI.DrawTexture(new Rect(w * 0.5f - 108, 172, 216 * (traffic.bustMeter / 100f), 6), texRed);
                lblSmall.alignment = TextAnchor.MiddleLeft;
            }

            // Top-Right Quick Controls
            if (GUI.Button(new Rect(w - 178, 12, 80, 38), camRig != null ? camRig.viewNames[camRig.viewIndex] : "CAM", btnStyle))
                if (camRig != null) camRig.NextView();
            if (GUI.Button(new Rect(w - 92, 12, 80, 38), "PAUSE", btnStyle))
            {
                car.isPaused = true;
                Time.timeScale = 0f;
            }
            if (GUI.Button(new Rect(w - 178, 56, 80, 38), sky != null ? sky.skyNames[sky.CurrentSky] : "SKY", btnStyle))
                if (sky != null) sky.NextSky();
            if (GUI.Button(new Rect(w - 92, 56, 80, 38), steerNames[(int)SaveSystem.SelectedSteer], btnStyle))
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3);

            // Animated Action Banner (NEAR MISS, TAKEDOWN, AIR TIME, NITRO PAD!)
            if (traffic.bannerTimer > 0f)
            {
                float alpha = Mathf.Clamp01(traffic.bannerTimer * 1.5f);
                float ySlide = (1f - alpha) * -18f;
                lblBanner.normal.textColor = new Color(traffic.bannerColor.r, traffic.bannerColor.g, traffic.bannerColor.b, alpha);
                GUI.Label(new Rect(0, 190 + ySlide, w, 48), traffic.lastBanner, lblBanner);
            }

            // Touch Controls (Left Steering + Right Drift / Nitro)
            HandleTouchControls(w, h);
        }

        private void DrawRadar(Rect r)
        {
            GUI.DrawTexture(r, texDarkGlass);
            float px = r.x + r.width * 0.5f + (car.transform.position.x / 7.5f) * (r.width * 0.42f);
            GUI.DrawTexture(new Rect(px - 3, r.y + r.height - 9, 7, 7), texGold);

            foreach (var tc in traffic.pool)
            {
                if (tc.root == null || !tc.root.activeSelf || tc.flying) continue;
                float dz = tc.root.transform.position.z - car.transform.position.z;
                if (dz < -10f || dz > 140f) continue;
                float tx = r.x + r.width * 0.5f + (tc.root.transform.position.x / 7.5f) * (r.width * 0.42f);
                float ty = r.y + r.height - 6 - ((dz + 10f) / 150f) * (r.height - 8);
                GUI.DrawTexture(new Rect(tx - 2.5f, ty - 2.5f, 5, 5), tc.oncoming ? texRed : texCyan);
            }
        }

        private void HandleTouchControls(float w, float h)
        {
            float scale = Screen.height / h;
            float steer = 0f;
            bool drift = false;
            bool nitro = false;
            bool brake = false;

            Rect leftBtn  = new Rect(18, h - 134, 114, 114);
            Rect rightBtn = new Rect(144, h - 134, 114, 114);
            Rect wheelRect = new Rect(22, h - 172, 152, 152);
            Rect driftBtn = new Rect(w - 256, h - 126, 110, 106);
            Rect nitroBtn = new Rect(w - 136, h - 142, 120, 122);

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                Vector2 gp = new Vector2(t.position.x / scale, (Screen.height - t.position.y) / scale);

                if (SaveSystem.SelectedSteer == SteerMode.Buttons)
                {
                    if (leftBtn.Contains(gp)) steer = -1f;
                    if (rightBtn.Contains(gp)) steer = 1f;
                }
                else if (SaveSystem.SelectedSteer == SteerMode.Wheel && wheelRect.Contains(gp))
                {
                    steer = Mathf.Clamp((gp.x - wheelRect.center.x) / (wheelRect.width * 0.45f), -1f, 1f);
                }

                if (driftBtn.Contains(gp)) { drift = true; if (car.isShockwave) brake = true; }
                if (nitroBtn.Contains(gp)) nitro = true;
            }

            if (Input.GetMouseButton(0) && Input.touchCount == 0)
            {
                Vector2 mp = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
                if (SaveSystem.SelectedSteer == SteerMode.Buttons)
                {
                    if (leftBtn.Contains(mp)) steer = -1f;
                    if (rightBtn.Contains(mp)) steer = 1f;
                }
                if (driftBtn.Contains(mp)) drift = true;
                if (nitroBtn.Contains(mp)) nitro = true;
            }

            car.inputSteer = steer;
            car.inputDrift = drift;
            car.inputNitro = nitro;
            car.inputBrake = brake;

            if (SaveSystem.SelectedSteer == SteerMode.Buttons)
            {
                DrawNeonPanel(leftBtn, steer < -0.1f ? texCyan : texBtnIdle, texCyan, 3f);
                GUI.Label(leftBtn, "<", lblBig);
                DrawNeonPanel(rightBtn, steer > 0.1f ? texCyan : texBtnIdle, texCyan, 3f);
                GUI.Label(rightBtn, ">", lblBig);
            }
            else if (SaveSystem.SelectedSteer == SteerMode.Wheel)
            {
                wheelAngleVisual = Mathf.Lerp(wheelAngleVisual, steer * 65f, Time.deltaTime * 12f);
                DrawNeonPanel(wheelRect, texBtnIdle, texCyan, 3f);
                lblMed.alignment = TextAnchor.MiddleCenter;
                GUI.Label(wheelRect, "STEER\n" + Mathf.RoundToInt(wheelAngleVisual) + " deg", lblMed);
                lblMed.alignment = TextAnchor.MiddleLeft;
            }

            DrawNeonPanel(driftBtn, drift ? texGold : texBtnIdle, texGold, 3f);
            lblMed.alignment = TextAnchor.MiddleCenter;
            GUI.Label(driftBtn, "DRIFT", lblMed);

            bool shockReady = car.nitro >= 99.5f || car.isShockwave;
            DrawNeonPanel(nitroBtn, shockReady ? texMagenta : (nitro ? texCyan : texBtnIdle), shockReady ? texMagenta : texCyan, 4f);
            GUI.Label(nitroBtn, shockReady ? "SHOCK!" : "NITRO", lblMed);
            lblMed.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawPauseUI(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), texDeepPanel);
            DrawNeonPanel(new Rect(w * 0.5f - 170, h * 0.5f - 140, 340, 280), texDarkGlass, texCyan, 4f);
            lblBig.alignment = TextAnchor.MiddleCenter;
            lblBig.normal.textColor = Color.white;
            GUI.Label(new Rect(w * 0.5f - 160, h * 0.5f - 122, 320, 48), "PAUSED", lblBig);

            if (GUI.Button(new Rect(w * 0.5f - 120, h * 0.5f - 54, 240, 50), "RESUME", btnStyle))
            {
                car.isPaused = false;
                Time.timeScale = 1f;
            }
            if (GUI.Button(new Rect(w * 0.5f - 120, h * 0.5f + 10, 240, 50), "RESTART", btnStyle))
            {
                Time.timeScale = 1f;
                track.ResetTrack();
                car.StartNewRun(loader.CurrentSpec);
                traffic.ResetForRun(SaveSystem.SelectedMode);
            }
            if (GUI.Button(new Rect(w * 0.5f - 120, h * 0.5f + 74, 240, 50), "GARAGE", btnStyle))
            {
                Time.timeScale = 1f;
                traffic.SetEntitiesVisible(false);
                car.EnterGaragePose();
            }
        }

        private void DrawGameOverUI(float w, float h)
        {
            GUI.DrawTexture(new Rect(0, 0, w, h), texDeepPanel);
            DrawNeonPanel(new Rect(w * 0.5f - 210, h * 0.5f - 175, 420, 350), texDarkGlass, traffic.wonTimeAttack ? texGreen : texRed, 4f);

            string title = traffic.wonTimeAttack ? "VICTORY!" : (traffic.wasBusted ? "BUSTED!" : "RUN COMPLETE");
            lblBig.alignment = TextAnchor.MiddleCenter;
            lblBig.normal.textColor = traffic.wonTimeAttack ? new Color(0.2f, 1f, 0.5f) : new Color(1f, 0.3f, 0.3f);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 156, 400, 48), title, lblBig);

            lblMed.alignment = TextAnchor.MiddleCenter;
            lblMed.normal.textColor = Color.white;
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 102, 400, 32), "SCORE: " + Mathf.FloorToInt(traffic.score).ToString("N0"), lblMed);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 66, 400, 32), "DIST: " + (car.distanceMeters / 1000f).ToString("0.00") + " km  |  TOP: " + Mathf.RoundToInt(car.maxSpeedReached) + " km/h", lblMed);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f - 30, 400, 32), "NEAR MISS: " + traffic.nearMissCount + "  |  TAKEDOWNS: " + traffic.takedownCount, lblMed);
            lblMed.normal.textColor = new Color(1f, 0.82f, 0.18f);
            GUI.Label(new Rect(w * 0.5f - 200, h * 0.5f + 8, 400, 34), "EARNED  +$" + traffic.runCash.ToString("N0"), lblMed);
            lblMed.alignment = TextAnchor.MiddleLeft;

            if (GUI.Button(new Rect(w * 0.5f - 180, h * 0.5f + 68, 170, 56), "RETRY", btnStyle))
            {
                track.ResetTrack();
                car.StartNewRun(loader.CurrentSpec);
                traffic.ResetForRun(SaveSystem.SelectedMode);
            }
            if (GUI.Button(new Rect(w * 0.5f + 10, h * 0.5f + 68, 170, 56), "GARAGE", btnStyle))
            {
                traffic.SetEntitiesVisible(false);
                car.EnterGaragePose();
            }
        }
    }
}
