using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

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

        private Font uiFont;
        private Sprite roundedSprite;
        private Sprite ringSprite;

        private GameObject garageRoot;
        private GameObject raceRoot;
        private GameObject pauseRoot;
        private GameObject gameOverRoot;

        // Garage UI
        private Text gCashTxt, gCarName, gCarDesc, gCarIdx, gPlayBtnTxt;
        private Text gSkyBtnTxt, gCtrlBtnTxt;
        private Image gBarTop, gBarAcc, gBarHnd, gPlayBtnBg;
        private Image[] gModeBgs = new Image[4];

        // Race HUD
        private Text rCashTxt, rScoreTxt, rGearTxt, rSpeedTxt, rStatusTxt;
        private Text rModeInfoTxt, rBannerTxt, rComboTxt, rSoundTxt, rNitroBtnTxt;
        private Image rHpFill, rNitroFill, rNitroBtnBg, rDriftBtnBg, rLeftBg, rRightBg;
        private Image[] rRevBars = new Image[12];
        private GameObject rModeStrip, rComboObj, rArrowsCluster, rWheelCluster;
        private RectTransform rWheelVisual;

        // GameOver UI
        private Text goTitle, goStats, goCash;

        private bool holdLeft, holdRight, holdDrift, holdNitro;
        private float wheelSteerValue;
        private bool wheelTouching;
        private RectTransform wheelPadRect;

        private readonly string[] modeNames = { "ENDLESS", "TWO-WAY", "TIME ATTACK", "HEAT CHASE" };
        private readonly string[] steerNames = { "BTNS", "WHEEL", "TILT" };

        private void Start()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            roundedSprite = CreateRoundedSprite(64, 16);
            ringSprite = CreateRingSprite(160, 20);

            EnsureEventSystem();
            BuildPortraitCanvasUI();
            RefreshGarageUI();
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
        }

        private Sprite CreateRoundedSprite(int size, int radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                int dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));
                float a = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private Sprite CreateRingSprite(int size, int thickness)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f, outer = c - 2f, inner = outer - thickness;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private void BuildPortraitCanvasUI()
        {
            var cObj = new GameObject("ApexPortraitCanvas");
            var canvas = cObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f); // Exact Portrait reference!
            scaler.matchWidthOrHeight = 0.5f;
            cObj.AddComponent<GraphicRaycaster>();

            garageRoot   = MakeFullLayer(cObj.transform, "MenuLayer");
            raceRoot     = MakeFullLayer(cObj.transform, "HudLayer");
            pauseRoot    = MakeFullLayer(cObj.transform, "PauseLayer");
            gameOverRoot = MakeFullLayer(cObj.transform, "GameOverLayer");

            BuildMenuLayer();
            BuildHudLayer();
            BuildPauseLayer();
            BuildGameOverLayer();
        }

        private GameObject MakeFullLayer(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        private Image MakePanel(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = col;
            return img;
        }

        private Text MakeText(Transform parent, Vector2 pos, Vector2 size, string txt, int fontSize, Color col, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject("Txt");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = txt;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private Button MakeButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bgCol, int fontSize, out Text txtOut, out Image imgOut, UnityEngine.Events.UnityAction onClick)
        {
            imgOut = MakePanel(parent, anchor, anchor, pos, size, bgCol);
            var btn = imgOut.gameObject.AddComponent<Button>();
            btn.targetGraphic = imgOut;
            if (onClick != null) btn.onClick.AddListener(onClick);
            txtOut = MakeText(imgOut.transform, Vector2.zero, size, label, fontSize, Color.white);
            return btn;
        }

        private void AddHoldEvents(GameObject go, System.Action<bool> onState)
        {
            var et = go.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => onState(true));
            et.triggers.Add(down);
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onState(false));
            et.triggers.Add(up);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onState(false));
            et.triggers.Add(exit);
        }

        private void BuildMenuLayer()
        {
            Color cardBg = new Color(0.05f, 0.08f, 0.13f, 0.84f);
            Color lime   = new Color(0.84f, 1.00f, 0.26f, 1f);

            // Top Brand Bar (Matches #menuTop: APEX DRIVE left, $bank right)
            MakeText(garageRoot.transform, new Vector2(-175f, 565f), new Vector2(310f, 92f), "APEX\nDRIVE", 38, lime, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            var bankPill = MakePanel(garageRoot.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, -76f), new Vector2(196f, 54f), cardBg);
            gCashTxt = MakeText(bankPill.transform, Vector2.zero, new Vector2(180f, 44f), "$0", 26, lime, TextAnchor.MiddleCenter);

            // Bottom Portrait Sheet (leaves upper 55% wide open for spinning 3D car showcase!)
            var sheet = MakePanel(garageRoot.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 275f), new Vector2(680f, 520f), cardBg);

            // Car Name + Prev / Next
            MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(-272f, 212f), new Vector2(84f, 54f), "<", new Color(0.12f, 0.16f, 0.24f, 0.95f), 28, out _, out _, () => {
                loader.PrevCar(); SaveSystem.SelectedCar = loader.CurrentIndex; RefreshGarageUI();
            });
            gCarName = MakeText(sheet.transform, new Vector2(0f, 222f), new Vector2(430f, 38f), "APEX GT", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            gCarDesc = MakeText(sheet.transform, new Vector2(0f, 186f), new Vector2(430f, 28f), "Balanced sports coupe", 16, new Color(0.74f, 0.82f, 0.92f), TextAnchor.MiddleCenter, FontStyle.Normal);
            MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(272f, 212f), new Vector2(84f, 54f), ">", new Color(0.12f, 0.16f, 0.24f, 0.95f), 28, out _, out _, () => {
                loader.NextCar(); SaveSystem.SelectedCar = loader.CurrentIndex; RefreshGarageUI();
            });
            gCarIdx = MakeText(sheet.transform, new Vector2(0f, 158f), new Vector2(120f, 22f), "1 / 21", 15, lime);

            // 3 Compact Stat Bars (TOP, ACCEL, HANDLING)
            gBarTop = MakeStatRow(sheet.transform, 118f, "SPEED", lime);
            gBarAcc = MakeStatRow(sheet.transform, 84f,  "ACCEL", new Color(0.14f, 0.84f, 1f));
            gBarHnd = MakeStatRow(sheet.transform, 50f,  "GRIP",  new Color(0.24f, 0.95f, 0.54f));

            // 4 Exact Race Modes (2x2 clean grid)
            for (int i = 0; i < 4; i++)
            {
                int mIdx = i;
                float mx = (i % 2 == 0) ? -156f : 156f;
                float my = (i < 2) ? -8f : -64f;
                MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(mx, my), new Vector2(300f, 48f), modeNames[i], new Color(0.11f, 0.15f, 0.22f, 0.95f), 19, out _, out gModeBgs[i], () => {
                    SaveSystem.SelectedMode = (RaceMode)mIdx; RefreshGarageUI();
                });
            }

            // Sky & Control toggles
            MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(-156f, -124f), new Vector2(300f, 46f), "SKY: SUNSET", new Color(0.11f, 0.15f, 0.22f, 0.95f), 18, out gSkyBtnTxt, out _, () => {
                if (sky != null) sky.NextSky(); RefreshGarageUI();
            });
            MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(156f, -124f), new Vector2(300f, 46f), "CTRL: BTNS", new Color(0.11f, 0.15f, 0.22f, 0.95f), 18, out gCtrlBtnTxt, out _, () => {
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3); RefreshGarageUI();
            });

            // Big Lime DRIVE / UNLOCK Button
            MakeButton(sheet.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -204f), new Vector2(616f, 74f), "DRIVE", lime, 30, out gPlayBtnTxt, out gPlayBtnBg, () => {
                CarSpec sp = loader.CurrentSpec;
                if (SaveSystem.IsCarUnlocked(loader.CurrentIndex))
                {
                    track.ResetTrack();
                    car.StartNewRun(sp);
                    traffic.ResetForRun(SaveSystem.SelectedMode);
                }
                else if (SaveSystem.Cash >= sp.price)
                {
                    SaveSystem.Cash -= sp.price;
                    SaveSystem.UnlockCar(loader.CurrentIndex);
                    RefreshGarageUI();
                }
            });
            gPlayBtnTxt.color = new Color(0.05f, 0.08f, 0.12f);
        }

        private Image MakeStatRow(Transform parent, float y, string label, Color col)
        {
            MakeText(parent, new Vector2(-248f, y), new Vector2(110f, 24f), label, 16, new Color(0.84f, 0.90f, 0.96f), TextAnchor.MiddleLeft);
            var bg = MakePanel(parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(56f, y), new Vector2(490f, 14f), new Color(0.02f, 0.04f, 0.08f, 0.92f));
            var f = new GameObject("Fill"); f.transform.SetParent(bg.transform, false);
            var rt = f.AddComponent<RectTransform>(); rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = f.AddComponent<Image>(); img.sprite = roundedSprite; img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.color = col;
            return img;
        }

        private void BuildHudLayer()
        {
            Color cardBg = new Color(0.05f, 0.08f, 0.13f, 0.78f);
            Color lime   = new Color(0.84f, 1.00f, 0.26f, 1f);

            // Top-Left Card (#stats: $cash, score, hp bar)
            var stats = MakePanel(raceRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -82f), new Vector2(204f, 108f), cardBg);
            rCashTxt  = MakeText(stats.transform, new Vector2(0f, 30f), new Vector2(180f, 30f), "$0", 24, lime, TextAnchor.MiddleLeft);
            rScoreTxt = MakeText(stats.transform, new Vector2(0f, 0f), new Vector2(180f, 26f), "000000", 20, Color.white, TextAnchor.MiddleLeft);
            var hpBg = MakePanel(stats.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(180f, 12f), new Color(0.02f, 0.03f, 0.06f, 0.92f));
            var hpF = new GameObject("HPFill"); hpF.transform.SetParent(hpBg.transform, false);
            var hpRt = hpF.AddComponent<RectTransform>(); hpRt.anchorMin = Vector2.zero; hpRt.anchorMax = Vector2.one; hpRt.offsetMin = Vector2.zero; hpRt.offsetMax = Vector2.zero;
            rHpFill = hpF.AddComponent<Image>(); rHpFill.sprite = roundedSprite; rHpFill.type = Image.Type.Filled; rHpFill.fillMethod = Image.FillMethod.Horizontal; rHpFill.color = new Color(0.2f, 0.95f, 0.5f);

            // Top-Center Card (#dash: 12 rev bars, Gear + Speed km/h, Nitro bar + Status)
            var dash = MakePanel(raceRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(268f, 120f), cardBg);
            for (int i = 0; i < 12; i++)
            {
                var seg = MakePanel(dash.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-110f + i * 20f, 44f), new Vector2(15f, 8f), new Color(0.15f, 0.2f, 0.28f));
                rRevBars[i] = seg;
            }
            rGearTxt   = MakeText(dash.transform, new Vector2(-94f, 8f), new Vector2(54f, 48f), "1", 34, lime, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            rSpeedTxt  = MakeText(dash.transform, new Vector2(24f, 8f), new Vector2(182f, 52f), "000 km/h", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var nBg = MakePanel(dash.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(236f, 12f), new Color(0.02f, 0.03f, 0.06f, 0.92f));
            var nF = new GameObject("NitFill"); nF.transform.SetParent(nBg.transform, false);
            var nRt = nF.AddComponent<RectTransform>(); nRt.anchorMin = Vector2.zero; nRt.anchorMax = Vector2.one; nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;
            rNitroFill = nF.AddComponent<Image>(); rNitroFill.sprite = roundedSprite; rNitroFill.type = Image.Type.Filled; rNitroFill.fillMethod = Image.FillMethod.Horizontal; rNitroFill.color = new Color(0.12f, 0.86f, 1f);
            rStatusTxt = MakeText(dash.transform, new Vector2(0f, -46f), new Vector2(230f, 20f), "NITRO", 13, new Color(0.75f, 0.85f, 0.95f));

            // Top-Right Action Buttons (2x2: CAM, PAUSE, SFX, SKY)
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-148f, -54f), new Vector2(82f, 50f), "CAM", cardBg, 16, out _, out _, () => {
                if (camRig != null) camRig.NextView();
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-56f, -54f), new Vector2(82f, 50f), "||", cardBg, 22, out _, out _, () => {
                car.isPaused = true; Time.timeScale = 0f;
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-148f, -112f), new Vector2(82f, 50f), "SFX", cardBg, 16, out rSoundTxt, out _, () => {
                car.ToggleSound(); rSoundTxt.text = car.soundMuted ? "MUTE" : "SFX";
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-56f, -112f), new Vector2(82f, 50f), "SKY", cardBg, 16, out _, out _, () => {
                if (sky != null) sky.NextSky();
            });

            // Goal Card (Time Attack / Heat Chase)
            var goalImg = MakePanel(raceRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -182f), new Vector2(360f, 44f), cardBg);
            rModeStrip = goalImg.gameObject;
            rModeInfoTxt = MakeText(rModeStrip.transform, Vector2.zero, new Vector2(340f, 36f), "", 18, Color.white);
            rModeStrip.SetActive(false);

            // Combo Pill
            var cImg = MakePanel(raceRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(84f, -172f), new Vector2(124f, 44f), new Color(0.08f, 0.14f, 0.22f, 0.85f));
            rComboObj = cImg.gameObject;
            rComboTxt = MakeText(rComboObj.transform, Vector2.zero, new Vector2(110f, 36f), "x2", 24, lime);
            rComboObj.SetActive(false);

            // Notice Banner
            rBannerTxt = MakeText(raceRoot.transform, new Vector2(0f, 280f), new Vector2(660f, 60f), "", 34, lime, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

            // Bottom-Left Controls: Buttons Cluster
            rArrowsCluster = new GameObject("ArrowsCluster");
            rArrowsCluster.transform.SetParent(raceRoot.transform, false);
            var acRt = rArrowsCluster.AddComponent<RectTransform>();
            acRt.anchorMin = Vector2.zero; acRt.anchorMax = Vector2.zero; acRt.anchoredPosition = Vector2.zero;

            var bL = MakeButton(rArrowsCluster.transform, Vector2.zero, new Vector2(88f, 118f), new Vector2(138f, 138f), "<", cardBg, 50, out _, out rLeftBg, null);
            AddHoldEvents(bL.gameObject, v => holdLeft = v);
            var bR = MakeButton(rArrowsCluster.transform, Vector2.zero, new Vector2(244f, 118f), new Vector2(138f, 138f), ">", cardBg, 50, out _, out rRightBg, null);
            AddHoldEvents(bR.gameObject, v => holdRight = v);

            // Bottom-Left Controls: Steering Wheel Cluster
            rWheelCluster = new GameObject("WheelCluster");
            rWheelCluster.transform.SetParent(raceRoot.transform, false);
            wheelPadRect = rWheelCluster.AddComponent<RectTransform>();
            wheelPadRect.anchorMin = Vector2.zero; wheelPadRect.anchorMax = Vector2.zero;
            wheelPadRect.anchoredPosition = new Vector2(150f, 138f);
            wheelPadRect.sizeDelta = new Vector2(220f, 220f);
            var wBg = rWheelCluster.AddComponent<Image>();
            wBg.sprite = ringSprite;
            wBg.color = new Color(0.22f, 0.28f, 0.38f, 0.88f);
            rWheelVisual = wheelPadRect;
            // Top lime center marker on steering wheel
            MakePanel(rWheelCluster.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(36f, 14f), lime);

            // Bottom-Right Pedals: DRIFT + NITRO
            var bD = MakeButton(raceRoot.transform, new Vector2(1f, 0f), new Vector2(-234f, 112f), new Vector2(126f, 126f), "DRIFT", cardBg, 22, out _, out rDriftBtnBg, null);
            AddHoldEvents(bD.gameObject, v => holdDrift = v);

            var bN = MakeButton(raceRoot.transform, new Vector2(1f, 0f), new Vector2(-88f, 124f), new Vector2(142f, 150f), "NITRO", new Color(0.08f, 0.42f, 0.64f, 0.86f), 24, out rNitroBtnTxt, out rNitroBtnBg, null);
            AddHoldEvents(bN.gameObject, v => holdNitro = v);
        }

        private void BuildPauseLayer()
        {
            MakePanel(pauseRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.70f));
            var card = MakePanel(pauseRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 360f), new Color(0.05f, 0.08f, 0.14f, 0.96f));
            MakeText(card.transform, new Vector2(0f, 128f), new Vector2(380f, 52f), "PAUSED", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 44f), new Vector2(340f, 62f), "RESUME", new Color(0.12f, 0.72f, 0.42f, 0.96f), 24, out _, out _, () => {
                car.isPaused = false; Time.timeScale = 1f;
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(340f, 62f), "RESTART", new Color(0.14f, 0.45f, 0.80f, 0.96f), 24, out _, out _, () => {
                Time.timeScale = 1f; track.ResetTrack(); car.StartNewRun(loader.CurrentSpec); traffic.ResetForRun(SaveSystem.SelectedMode);
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(340f, 62f), "GARAGE", new Color(0.24f, 0.28f, 0.36f, 0.96f), 24, out _, out _, () => {
                Time.timeScale = 1f; traffic.SetEntitiesVisible(false); car.EnterGaragePose(); RefreshGarageUI();
            });
        }

        private void BuildGameOverLayer()
        {
            MakePanel(gameOverRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.75f));
            var card = MakePanel(gameOverRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 420f), new Color(0.05f, 0.08f, 0.14f, 0.96f));
            goTitle = MakeText(card.transform, new Vector2(0f, 150f), new Vector2(480f, 54f), "RUN COMPLETE", 36, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            goStats = MakeText(card.transform, new Vector2(0f, 46f), new Vector2(480f, 130f), "", 22, new Color(0.88f, 0.92f, 0.98f));
            goCash  = MakeText(card.transform, new Vector2(0f, -46f), new Vector2(480f, 44f), "+$0", 28, new Color(0.84f, 1f, 0.26f));

            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(-120f, -136f), new Vector2(215f, 68f), "RETRY", new Color(0.12f, 0.76f, 0.44f, 0.96f), 24, out _, out _, () => {
                track.ResetTrack(); car.StartNewRun(loader.CurrentSpec); traffic.ResetForRun(SaveSystem.SelectedMode);
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(120f, -136f), new Vector2(215f, 68f), "GARAGE", new Color(0.24f, 0.28f, 0.36f, 0.96f), 24, out _, out _, () => {
                traffic.SetEntitiesVisible(false); car.EnterGaragePose(); RefreshGarageUI();
            });
        }

        private void RefreshGarageUI()
        {
            if (loader == null) return;
            CarSpec sp = loader.CurrentSpec;
            bool unlocked = SaveSystem.IsCarUnlocked(loader.CurrentIndex);

            gCashTxt.text = "$" + SaveSystem.Cash.ToString("N0");
            gCarName.text = sp.name;
            gCarDesc.text = sp.desc;
            gCarIdx.text = (loader.CurrentIndex + 1) + " / " + CarCatalog.Cars.Length;

            gBarTop.fillAmount = Mathf.Clamp01(sp.top / 380f);
            gBarAcc.fillAmount = Mathf.Clamp01(sp.acc / 120f);
            gBarHnd.fillAmount = Mathf.Clamp01(sp.handling / 1.35f);

            if (sky != null) gSkyBtnTxt.text = "SKY: " + sky.skyNames[sky.CurrentSky];
            gCtrlBtnTxt.text = "CTRL: " + steerNames[(int)SaveSystem.SelectedSteer];

            for (int i = 0; i < 4; i++)
                gModeBgs[i].color = ((int)SaveSystem.SelectedMode == i) ? new Color(0.14f, 0.62f, 0.90f, 0.96f) : new Color(0.11f, 0.15f, 0.22f, 0.95f);

            gPlayBtnTxt.text = unlocked ? "DRIVE" : ("UNLOCK  $" + sp.price.ToString("N0"));
            gPlayBtnBg.color = unlocked ? new Color(0.84f, 1.00f, 0.26f, 1f) : new Color(0.95f, 0.70f, 0.14f, 1f);
        }

        private void Update()
        {
            if (car == null || traffic == null) return;

            bool inGarage   = !car.isRacing;
            bool inGameOver = car.isRacing && traffic.runFinished;
            bool inPause    = car.isRacing && !traffic.runFinished && car.isPaused;
            bool inRace     = car.isRacing && !traffic.runFinished && !car.isPaused;

            garageRoot.SetActive(inGarage);
            raceRoot.SetActive(inRace);
            pauseRoot.SetActive(inPause);
            gameOverRoot.SetActive(inGameOver);

            if (inGameOver)
            {
                goTitle.text = traffic.wonTimeAttack ? "VICTORY!" : (traffic.wasBusted ? "BUSTED!" : "RUN COMPLETE");
                goTitle.color = traffic.wonTimeAttack ? new Color(0.84f, 1f, 0.26f) : new Color(1f, 0.32f, 0.32f);
                goStats.text = "SCORE: " + Mathf.FloorToInt(traffic.score).ToString("N0")
                             + "\nDIST: " + (car.distanceMeters / 1000f).ToString("0.00") + " km"
                             + "\nTOP SPEED: " + Mathf.RoundToInt(car.maxSpeedReached) + " km/h   |   NEAR MISS: " + traffic.nearMissCount;
                goCash.text = "EARNED  +$" + traffic.runCash.ToString("N0");
                holdLeft = holdRight = holdDrift = holdNitro = false;
                return;
            }

            if (!inRace)
            {
                holdLeft = holdRight = holdDrift = holdNitro = false;
                return;
            }

            // Show active steering control style
            SteerMode sm = SaveSystem.SelectedSteer;
            rArrowsCluster.SetActive(sm == SteerMode.Buttons);
            rWheelCluster.SetActive(sm == SteerMode.Wheel);

            float steer = 0f;
            if (sm == SteerMode.Buttons)
            {
                steer = (holdRight ? 1f : 0f) - (holdLeft ? 1f : 0f);
            }
            else if (sm == SteerMode.Wheel)
            {
                wheelTouching = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (t.position.x < Screen.width * 0.5f && t.position.y < Screen.height * 0.35f)
                    {
                        float center = Screen.width * 0.22f;
                        wheelSteerValue = Mathf.Clamp((t.position.x - center) / (Screen.width * 0.16f), -1f, 1f);
                        wheelTouching = true;
                        break;
                    }
                }
                if (!wheelTouching) wheelSteerValue = Mathf.Lerp(wheelSteerValue, 0f, Time.deltaTime * 10f);
                steer = wheelSteerValue;
                if (rWheelVisual != null) rWheelVisual.localRotation = Quaternion.Euler(0f, 0f, -steer * 70f);
            }

            car.inputSteer = steer;
            car.inputDrift = holdDrift;
            car.inputNitro = holdNitro;
            car.inputBrake = holdDrift && car.isShockwave;

            // Update Live Portrait HUD
            rCashTxt.text = "$" + traffic.runCash;
            rScoreTxt.text = Mathf.FloorToInt(traffic.score).ToString("D6");
            rHpFill.fillAmount = car.hp / car.maxHp;
            rHpFill.color = car.hp > 40f ? new Color(0.20f, 0.95f, 0.50f) : new Color(0.98f, 0.22f, 0.22f);

            for (int i = 0; i < 12; i++)
            {
                bool lit = car.rpmNorm >= (i / 12f);
                rRevBars[i].color = !lit ? new Color(0.12f, 0.16f, 0.22f) : (i >= 10 ? new Color(1f, 0.22f, 0.22f) : i >= 7 ? new Color(1f, 0.80f, 0.16f) : new Color(0.84f, 1f, 0.26f));
            }
            rGearTxt.text = car.gear.ToString();
            rSpeedTxt.text = Mathf.RoundToInt(car.speedKmh).ToString("D3") + " km/h";

            rNitroFill.fillAmount = car.nitro / 100f;
            bool shockReady = car.nitro >= 99.5f || car.isShockwave;
            rNitroFill.color = shockReady ? new Color(0.96f, 0.20f, 0.92f) : new Color(0.12f, 0.86f, 1f);
            rStatusTxt.text = car.isShockwave ? "SHOCKWAVE!" : (shockReady ? "SHOCKWAVE READY" : "NITRO");
            rNitroBtnTxt.text = shockReady ? "SHOCK!" : "NITRO";
            rNitroBtnBg.color = shockReady ? new Color(0.86f, 0.14f, 0.82f, 0.92f) : (holdNitro ? new Color(0.10f, 0.82f, 1f, 0.92f) : new Color(0.08f, 0.42f, 0.64f, 0.86f));
            rDriftBtnBg.color = holdDrift ? new Color(0.94f, 0.66f, 0.12f, 0.92f) : new Color(0.05f, 0.08f, 0.13f, 0.78f);
            rLeftBg.color = holdLeft ? new Color(0.84f, 1f, 0.26f, 0.88f) : new Color(0.05f, 0.08f, 0.13f, 0.78f);
            rRightBg.color = holdRight ? new Color(0.84f, 1f, 0.26f, 0.88f) : new Color(0.05f, 0.08f, 0.13f, 0.78f);

            rComboObj.SetActive(traffic.combo > 1);
            if (traffic.combo > 1) rComboTxt.text = "x" + traffic.combo;

            if (traffic.activeMode == RaceMode.TimeAttack)
            {
                rModeStrip.SetActive(true);
                rModeInfoTxt.text = "TIME " + traffic.timeLeft.ToString("0.0") + "s  |  CP " + traffic.checkpointsCleared + "/10";
                rModeInfoTxt.color = traffic.timeLeft < 6f ? new Color(1f, 0.28f, 0.28f) : Color.white;
            }
            else if (traffic.activeMode == RaceMode.HeatChase)
            {
                rModeStrip.SetActive(true);
                rModeInfoTxt.text = "HEAT " + traffic.heatLevel + "  |  BUST " + Mathf.RoundToInt(traffic.bustMeter) + "%";
                rModeInfoTxt.color = new Color(1f, 0.34f, 0.34f);
            }
            else
            {
                rModeStrip.SetActive(false);
            }

            if (traffic.bannerTimer > 0f)
            {
                rBannerTxt.text = traffic.lastBanner;
                rBannerTxt.color = new Color(traffic.bannerColor.r, traffic.bannerColor.g, traffic.bannerColor.b, Mathf.Clamp01(traffic.bannerTimer * 1.5f));
            }
            else
            {
                rBannerTxt.text = "";
            }
        }
    }
}
