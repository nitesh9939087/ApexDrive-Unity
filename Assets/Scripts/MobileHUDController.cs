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
        public WeatherSystem weather;

        private Font uiFont;
        private Sprite roundedSprite;
        private Sprite ringSprite;

        private GameObject garageRoot;
        private GameObject raceRoot;
        private GameObject pauseRoot;
        private GameObject gameOverRoot;
        private GameObject tuningDrawer;

        // Garage UI refs
        private Text gCashTxt, gCarName, gCarDesc, gCarIdx, gPaintBtnTxt, gPlayBtnTxt;
        private Text gSkyBtnTxt, gWeatherBtnTxt, gCtrlBtnTxt;
        private Image gBarTop, gBarAcc, gBarHnd, gBarShk, gPlayBtnBg;
        private Image[] gModeBgs = new Image[4];
        private Text[] gUpgLabels = new Text[3];
        private Text[] gUpgBtnTxts = new Text[3];

        // Race HUD refs
        private Text rCashTxt, rDistTxt, rScoreTxt, rTdTxt, rSpeedTxt, rGearTxt, rFpsTxt;
        private Text rModeInfoTxt, rBannerTxt, rCamTxt, rSkyTxt, rWthTxt, rNitroBtnTxt;
        private Image rHpFill, rNitroFill, rRpmArc, rNitroBtnBg, rDriftBtnBg, rLeftBg, rRightBg;
        private GameObject rModeStrip;

        // GameOver refs
        private Text goTitle, goStats, goCash;

        // Touch state via real uGUI EventTriggers
        private bool holdLeft, holdRight, holdDrift, holdNitro;
        private float fpsAccum;
        private int fpsFrames;
        private int currentFps = 60;

        private readonly string[] modeNames = { "ENDLESS", "TWO-WAY 2X", "TIME ATTACK", "HEAT CHASE" };
        private readonly string[] steerNames = { "BTNS", "WHEEL", "TILT" };

        private void Start()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            roundedSprite = CreateRoundedSprite(64, 16);
            ringSprite = CreateRingSprite(128, 18);

            EnsureEventSystem();
            BuildCanvasUI();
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
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - dist + 0.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        private Sprite CreateRingSprite(int size, int thickness)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = size * 0.5f;
            float outer = c - 2f;
            float inner = outer - thickness;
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

        private void BuildCanvasUI()
        {
            var cObj = new GameObject("ProCanvasHUD");
            var canvas = cObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            cObj.AddComponent<GraphicRaycaster>();

            garageRoot = MakeFullLayer(cObj.transform, "GarageLayer");
            raceRoot = MakeFullLayer(cObj.transform, "RaceLayer");
            pauseRoot = MakeFullLayer(cObj.transform, "PauseLayer");
            gameOverRoot = MakeFullLayer(cObj.transform, "GameOverLayer");

            BuildGarageLayer();
            BuildRaceLayer();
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

        private void BuildGarageLayer()
        {
            Color glass = new Color(0.04f, 0.06f, 0.11f, 0.82f);
            Color accent = new Color(0.08f, 0.86f, 1f, 0.95f);

            // Top Header
            var topBar = MakePanel(garageRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(1240f, 58f), glass);
            MakeText(topBar.transform, new Vector2(-390f, 0f), new Vector2(420f, 50f), "APEX DRIVE // UNITY 6 NEXT-GEN", 24, accent, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            gCashTxt = MakeText(topBar.transform, new Vector2(430f, 0f), new Vector2(320f, 50f), "$ 5,000", 24, new Color(1f, 0.82f, 0.18f), TextAnchor.MiddleRight);

            // Left Spec Card
            var leftCard = MakePanel(garageRoot.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(190f, 20f), new Vector2(344f, 360f), glass);
            gCarName = MakeText(leftCard.transform, new Vector2(0f, 146f), new Vector2(310f, 38f), "APEX GT", 26, Color.white, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            gCarDesc = MakeText(leftCard.transform, new Vector2(0f, 110f), new Vector2(310f, 36f), "Sports coupe", 14, new Color(0.75f, 0.85f, 0.95f), TextAnchor.MiddleLeft, FontStyle.Normal);

            gBarTop = MakeStatRow(leftCard.transform, 64f, "TOP SPEED", accent);
            gBarAcc = MakeStatRow(leftCard.transform, 28f, "ACCEL", new Color(1f, 0.76f, 0.14f));
            gBarHnd = MakeStatRow(leftCard.transform, -8f, "HANDLING", new Color(0.18f, 0.95f, 0.48f));
            gBarShk = MakeStatRow(leftCard.transform, -44f, "SHOCKWAVE", new Color(0.96f, 0.18f, 0.90f));

            MakeButton(leftCard.transform, new Vector2(0.5f, 0.5f), new Vector2(-78f, -96f), new Vector2(148f, 40f), "PAINT: STOCK", new Color(0.12f, 0.18f, 0.28f, 0.92f), 14, out gPaintBtnTxt, out _, () => {
                loader.CyclePaint();
                RefreshGarageUI();
            });
            MakeButton(leftCard.transform, new Vector2(0.5f, 0.5f), new Vector2(78f, -96f), new Vector2(148f, 40f), "TUNING SHOP", new Color(0.32f, 0.10f, 0.42f, 0.92f), 14, out _, out _, () => {
                tuningDrawer.SetActive(!tuningDrawer.activeSelf);
                RefreshGarageUI();
            });

            MakeButton(leftCard.transform, new Vector2(0.5f, 0.5f), new Vector2(-104f, -148f), new Vector2(96f, 38f), "< PREV", new Color(0.10f, 0.14f, 0.22f, 0.92f), 15, out _, out _, () => {
                loader.PrevCar(); SaveSystem.SelectedCar = loader.CurrentIndex; RefreshGarageUI();
            });
            gCarIdx = MakeText(leftCard.transform, new Vector2(0f, -148f), new Vector2(100f, 38f), "1 / 21", 16, Color.white);
            MakeButton(leftCard.transform, new Vector2(0.5f, 0.5f), new Vector2(104f, -148f), new Vector2(96f, 38f), "NEXT >", new Color(0.10f, 0.14f, 0.22f, 0.92f), 15, out _, out _, () => {
                loader.NextCar(); SaveSystem.SelectedCar = loader.CurrentIndex; RefreshGarageUI();
            });

            // Tuning Drawer
            var tdImg = MakePanel(garageRoot.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(190f, 96f), new Vector2(344f, 152f), new Color(0.03f, 0.04f, 0.08f, 0.94f));
            tuningDrawer = tdImg.gameObject;
            string[] uNames = { "ENGINE", "TURBO", "NITRO" };
            string[] uKeys = { "eng", "trb", "nos" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                float y = 46f - i * 46f;
                gUpgLabels[i] = MakeText(tuningDrawer.transform, new Vector2(-86f, y), new Vector2(140f, 34f), uNames[i] + " LV.1", 15, Color.white, TextAnchor.MiddleLeft);
                MakeButton(tuningDrawer.transform, new Vector2(0.5f, 0.5f), new Vector2(78f, y), new Vector2(150f, 34f), "UPGRADE $750", new Color(0.08f, 0.52f, 0.72f, 0.95f), 14, out gUpgBtnTxts[i], out _, () => {
                    int lv = SaveSystem.GetUpgrade(uKeys[idx]);
                    int cost = SaveSystem.UpgradeCost(lv);
                    if (lv < 5 && SaveSystem.Cash >= cost) { SaveSystem.Cash -= cost; SaveSystem.SetUpgrade(uKeys[idx], lv + 1); RefreshGarageUI(); }
                });
            }
            tuningDrawer.SetActive(false);

            // Right Mode & World Card
            var rightCard = MakePanel(garageRoot.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-156f, 24f), new Vector2(276f, 354f), glass);
            MakeText(rightCard.transform, new Vector2(0f, 150f), new Vector2(244f, 28f), "SELECT RACE MODE", 15, accent, TextAnchor.MiddleLeft);
            for (int i = 0; i < 4; i++)
            {
                int mIdx = i;
                MakeButton(rightCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 108f - i * 46f), new Vector2(246f, 38f), modeNames[i], new Color(0.10f, 0.14f, 0.22f, 0.9f), 15, out _, out gModeBgs[i], () => {
                    SaveSystem.SelectedMode = (RaceMode)mIdx; RefreshGarageUI();
                });
            }
            MakeButton(rightCard.transform, new Vector2(0.5f, 0.5f), new Vector2(-64f, -90f), new Vector2(118f, 40f), "SUNSET", new Color(0.14f, 0.18f, 0.28f, 0.9f), 14, out gSkyBtnTxt, out _, () => {
                if (sky != null) sky.NextSky(); RefreshGarageUI();
            });
            MakeButton(rightCard.transform, new Vector2(0.5f, 0.5f), new Vector2(64f, -90f), new Vector2(118f, 40f), "RAIN", new Color(0.10f, 0.34f, 0.52f, 0.95f), 14, out gWeatherBtnTxt, out _, () => {
                if (weather != null) weather.NextWeather(); RefreshGarageUI();
            });
            MakeButton(rightCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -142f), new Vector2(246f, 38f), "CONTROLS: BTNS", new Color(0.12f, 0.16f, 0.25f, 0.9f), 14, out gCtrlBtnTxt, out _, () => {
                SaveSystem.SelectedSteer = (SteerMode)(((int)SaveSystem.SelectedSteer + 1) % 3); RefreshGarageUI();
            });

            // Bottom Center PLAY CTA
            MakeButton(garageRoot.transform, new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(360f, 66f), "RACE NOW  >>", new Color(0.10f, 0.78f, 0.42f, 0.96f), 24, out gPlayBtnTxt, out gPlayBtnBg, () => {
                CarSpec sp = loader.CurrentSpec;
                if (SaveSystem.IsCarUnlocked(loader.CurrentIndex))
                {
                    tuningDrawer.SetActive(false);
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
        }

        private Image MakeStatRow(Transform parent, float y, string label, Color col)
        {
            MakeText(parent, new Vector2(-106f, y), new Vector2(100f, 22f), label, 13, new Color(0.82f, 0.88f, 0.96f), TextAnchor.MiddleLeft);
            var bg = MakePanel(parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(54f, y), new Vector2(204f, 12f), new Color(0.02f, 0.03f, 0.06f, 0.9f));
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(bg.transform, false);
            var rt = fillGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = fillGo.AddComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.color = col;
            return img;
        }

        private void BuildRaceLayer()
        {
            Color glass = new Color(0.04f, 0.06f, 0.11f, 0.76f);

            // Top-Left Stats Pill
            var tl = MakePanel(raceRoot.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(138f, -62f), new Vector2(246f, 102f), glass);
            rCashTxt  = MakeText(tl.transform, new Vector2(-56f, 30f), new Vector2(115f, 26f), "+$0", 20, new Color(1f, 0.82f, 0.18f), TextAnchor.MiddleLeft);
            rDistTxt  = MakeText(tl.transform, new Vector2(60f, 30f), new Vector2(105f, 24f), "0.00 km", 16, Color.white, TextAnchor.MiddleRight);
            rScoreTxt = MakeText(tl.transform, new Vector2(0f, 4f), new Vector2(222f, 24f), "SCORE 0  x1", 16, new Color(0.82f, 0.94f, 1f), TextAnchor.MiddleLeft);
            rTdTxt    = MakeText(tl.transform, new Vector2(0f, -18f), new Vector2(222f, 20f), "", 14, new Color(1f, 0.25f, 0.92f), TextAnchor.MiddleLeft);

            var hpBg = MakePanel(tl.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(220f, 10f), new Color(0.02f, 0.03f, 0.06f, 0.9f));
            var hpF = new GameObject("HPFill"); hpF.transform.SetParent(hpBg.transform, false);
            var hpRt = hpF.AddComponent<RectTransform>(); hpRt.anchorMin = Vector2.zero; hpRt.anchorMax = Vector2.one; hpRt.offsetMin = Vector2.zero; hpRt.offsetMax = Vector2.zero;
            rHpFill = hpF.AddComponent<Image>(); rHpFill.sprite = roundedSprite; rHpFill.type = Image.Type.Filled; rHpFill.fillMethod = Image.FillMethod.Horizontal; rHpFill.color = new Color(0.18f, 0.95f, 0.48f);

            // Top-Center Radial 360 Speedometer & Nitro Gauge!
            var spCard = MakePanel(raceRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(310f, 114f), glass);

            // Radial RPM Ring on left side of speed card
            var ringBgGo = new GameObject("RpmRingBg"); ringBgGo.transform.SetParent(spCard.transform, false);
            var rbRt = ringBgGo.AddComponent<RectTransform>(); rbRt.anchoredPosition = new Vector2(-102f, 6f); rbRt.sizeDelta = new Vector2(82f, 82f);
            var rbImg = ringBgGo.AddComponent<Image>(); rbImg.sprite = ringSprite; rbImg.color = new Color(1f, 1f, 1f, 0.14f);

            var ringFillGo = new GameObject("RpmRingFill"); ringFillGo.transform.SetParent(ringBgGo.transform, false);
            var rfRt = ringFillGo.AddComponent<RectTransform>(); rfRt.anchorMin = Vector2.zero; rfRt.anchorMax = Vector2.one; rfRt.offsetMin = Vector2.zero; rfRt.offsetMax = Vector2.zero;
            rRpmArc = ringFillGo.AddComponent<Image>(); rRpmArc.sprite = ringSprite; rRpmArc.type = Image.Type.Filled; rRpmArc.fillMethod = Image.FillMethod.Radial360; rRpmArc.fillOrigin = 2; rRpmArc.color = new Color(0.08f, 0.90f, 1f);

            rGearTxt  = MakeText(ringBgGo.transform, Vector2.zero, new Vector2(64f, 40f), "G1", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            rSpeedTxt = MakeText(spCard.transform, new Vector2(44f, 14f), new Vector2(204f, 54f), "0 km/h", 38, new Color(0.96f, 1f, 0.25f), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

            // Nitro Bar under speed
            var nBg = MakePanel(spCard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, -34f), new Vector2(188f, 14f), new Color(0.02f, 0.03f, 0.06f, 0.95f));
            var nF = new GameObject("NitroFill"); nF.transform.SetParent(nBg.transform, false);
            var nRt = nF.AddComponent<RectTransform>(); nRt.anchorMin = Vector2.zero; nRt.anchorMax = Vector2.one; nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;
            rNitroFill = nF.AddComponent<Image>(); rNitroFill.sprite = roundedSprite; rNitroFill.type = Image.Type.Filled; rNitroFill.fillMethod = Image.FillMethod.Horizontal; rNitroFill.color = new Color(0.08f, 0.88f, 1f);

            // Mode info pill below speedo
            var msImg = MakePanel(raceRoot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -144f), new Vector2(260f, 32f), glass);
            rModeStrip = msImg.gameObject;
            rModeInfoTxt = MakeText(rModeStrip.transform, Vector2.zero, new Vector2(250f, 28f), "", 15, Color.white);
            rModeStrip.SetActive(false);

            // Center Action Banner
            rBannerTxt = MakeText(raceRoot.transform, new Vector2(0f, 130f), new Vector2(760f, 56f), "", 34, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

            // Top-Right Quick Buttons + Live FPS Counter
            rFpsTxt = MakeText(raceRoot.transform, new Vector2(540f, 336f), new Vector2(160f, 26f), "60 FPS", 14, new Color(0.25f, 1f, 0.55f), TextAnchor.MiddleRight);
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-146f, -46f), new Vector2(84f, 38f), "CHASE", glass, 14, out rCamTxt, out _, () => {
                if (camRig != null) { camRig.NextView(); rCamTxt.text = camRig.viewNames[camRig.viewIndex]; }
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-54f, -46f), new Vector2(84f, 38f), "PAUSE", glass, 14, out _, out _, () => {
                car.isPaused = true; Time.timeScale = 0f;
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-146f, -92f), new Vector2(84f, 38f), "SUNSET", glass, 13, out rSkyTxt, out _, () => {
                if (sky != null) { sky.NextSky(); rSkyTxt.text = sky.skyNames[sky.CurrentSky]; }
            });
            MakeButton(raceRoot.transform, new Vector2(1f, 1f), new Vector2(-54f, -92f), new Vector2(84f, 38f), "RAIN", new Color(0.08f, 0.32f, 0.52f, 0.85f), 13, out rWthTxt, out _, () => {
                if (weather != null) { weather.NextWeather(); rWthTxt.text = weather.weatherNames[weather.CurrentWeather]; }
            });

            // Bottom Touch Controls (Rounded Glass Multi-Touch Buttons!)
            var bL = MakeButton(raceRoot.transform, new Vector2(0f, 0f), new Vector2(82f, 82f), new Vector2(120f, 120f), "<", glass, 42, out _, out rLeftBg, null);
            AddHoldEvents(bL.gameObject, v => holdLeft = v);

            var bR = MakeButton(raceRoot.transform, new Vector2(0f, 0f), new Vector2(218f, 82f), new Vector2(120f, 120f), ">", glass, 42, out _, out rRightBg, null);
            AddHoldEvents(bR.gameObject, v => holdRight = v);

            var bD = MakeButton(raceRoot.transform, new Vector2(1f, 0f), new Vector2(-216f, 78f), new Vector2(114f, 110f), "DRIFT", glass, 20, out _, out rDriftBtnBg, null);
            AddHoldEvents(bD.gameObject, v => holdDrift = v);

            var bN = MakeButton(raceRoot.transform, new Vector2(1f, 0f), new Vector2(-84f, 88f), new Vector2(126f, 128f), "NITRO", new Color(0.06f, 0.42f, 0.62f, 0.85f), 22, out rNitroBtnTxt, out rNitroBtnBg, null);
            AddHoldEvents(bN.gameObject, v => holdNitro = v);
        }

        private void BuildPauseLayer()
        {
            MakePanel(pauseRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.68f));
            var card = MakePanel(pauseRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 300f), new Color(0.05f, 0.08f, 0.14f, 0.95f));
            MakeText(card.transform, new Vector2(0f, 108f), new Vector2(300f, 46f), "PAUSED", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(260f, 50f), "RESUME", new Color(0.10f, 0.72f, 0.40f, 0.95f), 20, out _, out _, () => {
                car.isPaused = false; Time.timeScale = 1f;
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -26f), new Vector2(260f, 50f), "RESTART", new Color(0.12f, 0.45f, 0.78f, 0.95f), 20, out _, out _, () => {
                Time.timeScale = 1f; track.ResetTrack(); car.StartNewRun(loader.CurrentSpec); traffic.ResetForRun(SaveSystem.SelectedMode);
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -88f), new Vector2(260f, 50f), "GARAGE", new Color(0.24f, 0.26f, 0.34f, 0.95f), 20, out _, out _, () => {
                Time.timeScale = 1f; traffic.SetEntitiesVisible(false); car.EnterGaragePose(); RefreshGarageUI();
            });
        }

        private void BuildGameOverLayer()
        {
            MakePanel(gameOverRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.74f));
            var card = MakePanel(gameOverRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 350f), new Color(0.05f, 0.08f, 0.14f, 0.96f));
            goTitle = MakeText(card.transform, new Vector2(0f, 128f), new Vector2(420f, 48f), "RUN COMPLETE", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            goStats = MakeText(card.transform, new Vector2(0f, 34f), new Vector2(420f, 120f), "", 19, new Color(0.86f, 0.92f, 0.98f));
            goCash  = MakeText(card.transform, new Vector2(0f, -44f), new Vector2(420f, 36f), "+$0", 24, new Color(1f, 0.82f, 0.18f));

            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(-102f, -116f), new Vector2(182f, 56f), "RETRY", new Color(0.10f, 0.75f, 0.42f, 0.95f), 20, out _, out _, () => {
                track.ResetTrack(); car.StartNewRun(loader.CurrentSpec); traffic.ResetForRun(SaveSystem.SelectedMode);
            });
            MakeButton(card.transform, new Vector2(0.5f, 0.5f), new Vector2(102f, -116f), new Vector2(182f, 56f), "GARAGE", new Color(0.22f, 0.26f, 0.36f, 0.95f), 20, out _, out _, () => {
                traffic.SetEntitiesVisible(false); car.EnterGaragePose(); RefreshGarageUI();
            });
        }

        private void RefreshGarageUI()
        {
            if (loader == null) return;
            CarSpec sp = loader.CurrentSpec;
            bool unlocked = SaveSystem.IsCarUnlocked(loader.CurrentIndex);

            gCashTxt.text = "$ " + SaveSystem.Cash.ToString("N0");
            gCarName.text = sp.name;
            gCarDesc.text = sp.desc;
            gCarIdx.text = (loader.CurrentIndex + 1) + " / " + CarCatalog.Cars.Length;

            gBarTop.fillAmount = Mathf.Clamp01((sp.top + (SaveSystem.GetUpgrade("eng") - 1) * 14f) / 420f);
            gBarAcc.fillAmount = Mathf.Clamp01((sp.acc + (SaveSystem.GetUpgrade("trb") - 1) * 9f) / 145f);
            gBarHnd.fillAmount = Mathf.Clamp01(sp.handling / 1.35f);
            gBarShk.fillAmount = Mathf.Clamp01(sp.shock / 430f);

            gPaintBtnTxt.text = "PAINT: " + ModelUtils.PaintNames[SaveSystem.SelectedPaint % ModelUtils.PaintNames.Length];
            if (sky != null) gSkyBtnTxt.text = sky.skyNames[sky.CurrentSky];
            if (weather != null) gWeatherBtnTxt.text = weather.weatherNames[weather.CurrentWeather];
            gCtrlBtnTxt.text = "CONTROLS: " + steerNames[(int)SaveSystem.SelectedSteer];

            for (int i = 0; i < 4; i++)
                gModeBgs[i].color = ((int)SaveSystem.SelectedMode == i) ? new Color(0.08f, 0.62f, 0.88f, 0.96f) : new Color(0.10f, 0.14f, 0.22f, 0.9f);

            string[] uNames = { "ENGINE", "TURBO", "NITRO" };
            string[] uKeys = { "eng", "trb", "nos" };
            for (int i = 0; i < 3; i++)
            {
                int lv = SaveSystem.GetUpgrade(uKeys[i]);
                gUpgLabels[i].text = uNames[i] + "  LV." + lv + "/5";
                gUpgBtnTxts[i].text = lv < 5 ? ("UPGRADE $" + SaveSystem.UpgradeCost(lv)) : "MAXED";
            }

            gPlayBtnTxt.text = unlocked ? "RACE NOW  >>" : ("UNLOCK  $" + sp.price.ToString("N0"));
            gPlayBtnBg.color = unlocked ? new Color(0.10f, 0.78f, 0.42f, 0.96f) : new Color(0.86f, 0.62f, 0.08f, 0.96f);
        }

        private void Update()
        {
            if (car == null || traffic == null) return;

            // Live FPS counter
            fpsAccum += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsAccum >= 0.4f)
            {
                currentFps = Mathf.RoundToInt(fpsFrames / fpsAccum);
                fpsAccum = 0f; fpsFrames = 0;
            }

            bool inGarage = !car.isRacing;
            bool inGameOver = car.isRacing && traffic.runFinished;
            bool inPause = car.isRacing && !traffic.runFinished && car.isPaused;
            bool inRace = car.isRacing && !traffic.runFinished && !car.isPaused;

            garageRoot.SetActive(inGarage);
            raceRoot.SetActive(inRace);
            pauseRoot.SetActive(inPause);
            gameOverRoot.SetActive(inGameOver);

            if (inGameOver)
            {
                goTitle.text = traffic.wonTimeAttack ? "VICTORY!" : (traffic.wasBusted ? "BUSTED!" : "RUN COMPLETE");
                goTitle.color = traffic.wonTimeAttack ? new Color(0.2f, 1f, 0.5f) : new Color(1f, 0.3f, 0.3f);
                goStats.text = "SCORE: " + Mathf.FloorToInt(traffic.score).ToString("N0")
                             + "\nDIST: " + (car.distanceMeters / 1000f).ToString("0.00") + " km   |   TOP: " + Mathf.RoundToInt(car.maxSpeedReached) + " km/h"
                             + "\nNEAR MISS: " + traffic.nearMissCount + "   |   TAKEDOWNS: " + traffic.takedownCount;
                goCash.text = "EARNED  +$" + traffic.runCash.ToString("N0");
                holdLeft = holdRight = holdDrift = holdNitro = false;
                return;
            }

            if (!inRace)
            {
                holdLeft = holdRight = holdDrift = holdNitro = false;
                return;
            }

            // Apply uGUI touch state to car controller
            car.inputSteer = (holdRight ? 1f : 0f) - (holdLeft ? 1f : 0f);
            car.inputDrift = holdDrift;
            car.inputNitro = holdNitro;
            car.inputBrake = holdDrift && car.isShockwave;

            // Update Live Race HUD
            rCashTxt.text = "+$" + traffic.runCash;
            rDistTxt.text = (car.distanceMeters / 1000f).ToString("0.00") + " km";
            rScoreTxt.text = "SCORE " + Mathf.FloorToInt(traffic.score) + "   x" + traffic.combo;
            rTdTxt.text = traffic.takedownCount > 0 ? ("TAKEDOWNS: " + traffic.takedownCount) : "";
            rHpFill.fillAmount = car.hp / car.maxHp;
            rHpFill.color = car.hp > 40f ? new Color(0.18f, 0.95f, 0.48f) : new Color(0.98f, 0.18f, 0.22f);

            rGearTxt.text = "G" + car.gear;
            rSpeedTxt.text = Mathf.RoundToInt(car.speedKmh) + " km/h";
            rSpeedTxt.color = car.isShockwave ? new Color(1f, 0.28f, 1f) : (car.isBoosting ? new Color(0.12f, 0.92f, 1f) : new Color(0.96f, 1f, 0.25f));

            rRpmArc.fillAmount = Mathf.Clamp(car.rpmNorm * 0.85f + 0.10f, 0.10f, 0.98f);
            rRpmArc.color = car.rpmNorm > 0.86f ? new Color(1f, 0.2f, 0.2f) : (car.rpmNorm > 0.65f ? new Color(1f, 0.78f, 0.14f) : new Color(0.08f, 0.90f, 1f));

            rNitroFill.fillAmount = car.nitro / 100f;
            bool shockReady = car.nitro >= 99.5f || car.isShockwave;
            rNitroFill.color = shockReady ? new Color(0.96f, 0.18f, 0.92f) : new Color(0.08f, 0.88f, 1f);
            rNitroBtnTxt.text = shockReady ? "SHOCK!" : "NITRO";
            rNitroBtnBg.color = shockReady ? new Color(0.88f, 0.12f, 0.82f, 0.94f) : (holdNitro ? new Color(0.08f, 0.82f, 1f, 0.94f) : new Color(0.06f, 0.42f, 0.62f, 0.82f));
            rDriftBtnBg.color = holdDrift ? new Color(0.95f, 0.68f, 0.10f, 0.92f) : new Color(0.04f, 0.06f, 0.11f, 0.76f);
            rLeftBg.color = holdLeft ? new Color(0.08f, 0.82f, 1f, 0.90f) : new Color(0.04f, 0.06f, 0.11f, 0.76f);
            rRightBg.color = holdRight ? new Color(0.08f, 0.82f, 1f, 0.90f) : new Color(0.04f, 0.06f, 0.11f, 0.76f);

            rFpsTxt.text = currentFps + " FPS";
            if (sky != null) rSkyTxt.text = sky.skyNames[sky.CurrentSky];
            if (weather != null) rWthTxt.text = weather.weatherNames[weather.CurrentWeather];

            if (traffic.activeMode == RaceMode.TimeAttack)
            {
                rModeStrip.SetActive(true);
                rModeInfoTxt.text = "TIME " + traffic.timeLeft.ToString("0.0") + "s   |   CP " + traffic.checkpointsCleared + "/10";
                rModeInfoTxt.color = traffic.timeLeft < 6f ? new Color(1f, 0.25f, 0.25f) : Color.white;
            }
            else if (traffic.activeMode == RaceMode.HeatChase)
            {
                rModeStrip.SetActive(true);
                rModeInfoTxt.text = "HEAT LVL " + traffic.heatLevel + "   |   BUST " + Mathf.RoundToInt(traffic.bustMeter) + "%";
                rModeInfoTxt.color = new Color(1f, 0.35f, 0.35f);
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
