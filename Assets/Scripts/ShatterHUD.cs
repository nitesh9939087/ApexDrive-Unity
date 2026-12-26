using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ShatterPulse
{
    public class ShatterHUD : MonoBehaviour
    {
        public ShatterGameManager gm;

        private Font uiFont;
        private Sprite pillSprite;

        private GameObject titleLayer;
        private GameObject hudLayer;
        private GameObject pauseLayer;
        private GameObject overLayer;

        private Text tBestTxt;
        private Text hOrbsTxt, hMultiTxt, hDistTxt, hZoneTxt, hPopupTxt, hSoundTxt, hPowerTxt;
        private Image hDamageOverlay, hPowerFill;
        private GameObject hPowerObj;
        private Text oStatsTxt;

        private void Start()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

            pillSprite = CreateRoundedSprite(64, 20);
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            BuildUI();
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

        private void BuildUI()
        {
            var cObj = new GameObject("ShatterCanvas");
            var canvas = cObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f);
            scaler.matchWidthOrHeight = 0.5f;
            cObj.AddComponent<GraphicRaycaster>();

            // Red Damage Flash Overlay
            var dmgGo = new GameObject("DamageFlash");
            dmgGo.transform.SetParent(cObj.transform, false);
            var drt = dmgGo.AddComponent<RectTransform>();
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            hDamageOverlay = dmgGo.AddComponent<Image>();
            hDamageOverlay.color = new Color(1f, 0.1f, 0.15f, 0f);
            hDamageOverlay.raycastTarget = false;

            titleLayer = MakeLayer(cObj.transform, "TitleLayer");
            hudLayer   = MakeLayer(cObj.transform, "HudLayer");
            pauseLayer = MakeLayer(cObj.transform, "PauseLayer");
            overLayer  = MakeLayer(cObj.transform, "OverLayer");

            Color glass = new Color(0.04f, 0.07f, 0.14f, 0.78f);
            Color cyan  = new Color(0.08f, 0.90f, 1.00f, 1f);

            // --- TITLE SCREEN ---
            MakeText(titleLayer.transform, new Vector2(0f, 240f), new Vector2(640f, 140f), "SHATTER\nPULSE", 66, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            MakeText(titleLayer.transform, new Vector2(0f, 130f), new Vector2(580f, 44f), "TAP CRYSTALS TO GAIN ORBS  •  SMASH GLASS BARRIERS", 18, cyan);
            tBestTxt = MakeText(titleLayer.transform, new Vector2(0f, 76f), new Vector2(400f, 40f), "BEST: 0 m", 24, new Color(1f, 0.84f, 0.22f));

            MakeButton(titleLayer.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(420f, 92f), "TAP TO PLAY", cyan, 32, out Text playTxt, () => gm.StartGame());
            playTxt.color = new Color(0.04f, 0.08f, 0.14f);

            // --- IN-GAME HUD ---
            var orbPill = MakePanel(hudLayer.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(180f, 96f), glass);
            hOrbsTxt  = MakeText(orbPill.transform, new Vector2(0f, 10f), new Vector2(160f, 56f), "25", 46, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            hMultiTxt = MakeText(orbPill.transform, new Vector2(0f, -28f), new Vector2(160f, 24f), "ORBS  •  x1", 15, cyan);

            var leftPill = MakePanel(hudLayer.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(124f, -74f), new Vector2(214f, 72f), glass);
            hDistTxt = MakeText(leftPill.transform, new Vector2(0f, 12f), new Vector2(190f, 32f), "0 m", 24, Color.white, TextAnchor.MiddleLeft);
            hZoneTxt = MakeText(leftPill.transform, new Vector2(0f, -16f), new Vector2(190f, 22f), "CYBER CITADEL", 13, cyan, TextAnchor.MiddleLeft);

            MakeButton(hudLayer.transform, new Vector2(1f, 1f), new Vector2(-56f, -66f), new Vector2(74f, 56f), "||", glass, 24, out _, () => { gm.isPaused = true; Time.timeScale = 0f; });
            MakeButton(hudLayer.transform, new Vector2(1f, 1f), new Vector2(-142f, -66f), new Vector2(74f, 56f), "SFX", glass, 16, out hSoundTxt, () => {
                ShatterAudio.Instance?.ToggleMute();
                hSoundTxt.text = (ShatterAudio.Instance != null && ShatterAudio.Instance.Muted) ? "MUTE" : "SFX";
            });

            // Power-Up Bar
            var pBar = MakePanel(hudLayer.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(320f, 32f), glass);
            hPowerObj = pBar.gameObject;
            var pf = new GameObject("Fill"); pf.transform.SetParent(pBar.transform, false);
            var pfrt = pf.AddComponent<RectTransform>(); pfrt.anchorMin = Vector2.zero; pfrt.anchorMax = Vector2.one; pfrt.offsetMin = new Vector2(4, 4); pfrt.offsetMax = new Vector2(-4, -4);
            hPowerFill = pf.AddComponent<Image>(); hPowerFill.sprite = pillSprite; hPowerFill.type = Image.Type.Filled; hPowerFill.fillMethod = Image.FillMethod.Horizontal; hPowerFill.color = new Color(1f, 0.82f, 0.16f);
            hPowerTxt = MakeText(pBar.transform, Vector2.zero, new Vector2(300f, 28f), "SLOW-MO", 15, Color.white);
            hPowerObj.SetActive(false);

            // Center Popup Banner
            hPopupTxt = MakeText(hudLayer.transform, new Vector2(0f, 220f), new Vector2(660f, 64f), "", 32, cyan, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            hPopupTxt.raycastTarget = false;

            // --- PAUSE LAYER ---
            MakePanel(pauseLayer.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.72f));
            var pc = MakePanel(pauseLayer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 360f), new Color(0.05f, 0.08f, 0.15f, 0.96f));
            MakeText(pc.transform, new Vector2(0f, 124f), new Vector2(380f, 52f), "PAUSED", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            MakeButton(pc.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, 38f), new Vector2(340f, 64f), "RESUME", new Color(0.08f, 0.78f, 0.50f, 0.96f), 24, out _, () => { gm.isPaused = false; Time.timeScale = 1f; });
            MakeButton(pc.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(340f, 64f), "RESTART", new Color(0.10f, 0.50f, 0.88f, 0.96f), 24, out _, () => gm.StartGame());
            MakeButton(pc.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -118f), new Vector2(340f, 64f), "MAIN MENU", new Color(0.24f, 0.28f, 0.36f, 0.96f), 24, out _, () => gm.ReturnToTitle());

            // --- GAME OVER LAYER ---
            MakePanel(overLayer.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.76f));
            var oc = MakePanel(overLayer.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 400f), new Color(0.05f, 0.08f, 0.15f, 0.96f));
            MakeText(oc.transform, new Vector2(0f, 138f), new Vector2(460f, 56f), "OUT OF ORBS", 38, new Color(1f, 0.28f, 0.32f), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            oStatsTxt = MakeText(oc.transform, new Vector2(0f, 22f), new Vector2(460f, 140f), "", 24, Color.white);
            MakeButton(oc.transform, new Vector2(0.5f, 0.5f), new Vector2(-115f, -124f), new Vector2(210f, 68f), "RETRY", cyan, 24, out Text rtTxt, () => gm.StartGame());
            rtTxt.color = new Color(0.04f, 0.08f, 0.14f);
            MakeButton(oc.transform, new Vector2(0.5f, 0.5f), new Vector2(115f, -124f), new Vector2(210f, 68f), "MENU", new Color(0.22f, 0.26f, 0.36f, 0.96f), 24, out _, () => gm.ReturnToTitle());
        }

        private GameObject MakeLayer(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return go;
        }

        private Image MakePanel(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Color col)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.sprite = pillSprite; img.type = Image.Type.Sliced; img.color = col;
            return img;
        }

        private Text MakeText(Transform parent, Vector2 pos, Vector2 size, string txt, int fontSize, Color col, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold)
        {
            var go = new GameObject("Txt");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = uiFont; t.text = txt; t.fontSize = fontSize; t.fontStyle = style; t.color = col; t.alignment = align;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0f, 0f, 0f, 0.7f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        private Button MakeButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, Color bgCol, int fontSize, out Text txtOut, UnityEngine.Events.UnityAction onClick)
        {
            var img = MakePanel(parent, anchor, anchor, pos, size, bgCol);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);
            txtOut = MakeText(img.transform, Vector2.zero, size, label, fontSize, Color.white);
            return btn;
        }

        private void Update()
        {
            if (gm == null) return;

            hDamageOverlay.color = new Color(1f, 0.1f, 0.15f, gm.damageFlash * 0.48f);

            titleLayer.SetActive(!gm.isPlaying);
            hudLayer.SetActive(gm.isPlaying && !gm.isPaused && !gm.isGameOver);
            pauseLayer.SetActive(gm.isPlaying && gm.isPaused && !gm.isGameOver);
            overLayer.SetActive(gm.isPlaying && gm.isGameOver);

            if (!gm.isPlaying)
            {
                tBestTxt.text = "BEST DISTANCE: " + gm.BestDistance + " m";
                return;
            }

            if (gm.isGameOver)
            {
                oStatsTxt.text = "DISTANCE:  " + Mathf.FloorToInt(gm.distanceMeters) + " m"
                               + "\nBEST:  " + gm.BestDistance + " m"
                               + "\nSHARDS SHATTERED:  " + gm.shardsShattered;
                return;
            }

            hOrbsTxt.text = gm.orbs.ToString();
            hOrbsTxt.color = gm.orbs <= 5 ? new Color(1f, 0.25f, 0.25f) : Color.white;
            hMultiTxt.text = "ORBS  •  x" + gm.multiBall;
            hDistTxt.text = Mathf.FloorToInt(gm.distanceMeters) + " m";
            hZoneTxt.text = gm.corridor.zoneNames[gm.currentZone];

            if (gm.slowMoTimer > 0f)
            {
                hPowerObj.SetActive(true);
                hPowerFill.fillAmount = gm.slowMoTimer / 5.5f;
                hPowerFill.color = new Color(1f, 0.82f, 0.16f);
                hPowerTxt.text = "SLOW-MO MATRIX";
            }
            else if (gm.rapidFireTimer > 0f)
            {
                hPowerObj.SetActive(true);
                hPowerFill.fillAmount = gm.rapidFireTimer / 5.5f;
                hPowerFill.color = new Color(0.98f, 0.18f, 0.92f);
                hPowerTxt.text = "RAPID LASER PULSE";
            }
            else
            {
                hPowerObj.SetActive(false);
            }

            if (gm.popupTimer > 0f)
            {
                hPopupTxt.text = gm.popupText;
                hPopupTxt.color = new Color(gm.popupColor.r, gm.popupColor.g, gm.popupColor.b, Mathf.Clamp01(gm.popupTimer * 1.5f));
            }
            else
            {
                hPopupTxt.text = "";
            }
        }
    }
}
