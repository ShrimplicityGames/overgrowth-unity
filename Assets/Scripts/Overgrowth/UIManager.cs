using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Overgrowth
{
    /// <summary>
    /// Full uGUI build (SPEC §17), constructed in code. Canvas 390x844 portrait
    /// reference, Scale With Screen Size. All buttons use pointer-down handlers.
    /// Text uses UnityEngine.UI.Text with the built-in font (no TextMeshPro in
    /// the project, no new packages installed).
    /// </summary>
    public partial class UIManager : MonoBehaviour
    {
        [Header("Wired by SetupGameScene")]
        [SerializeField] public GameManager gameManager;

        public static readonly Color TextCol = new Color(0.92f, 0.97f, 0.93f);
        public static readonly Color MutedCol = new Color(0.92f, 0.97f, 0.93f, 0.68f);
        public static readonly Color GoldCol = new Color(0.83f, 0.69f, 0.22f);
        public static readonly Color GoldLight = new Color(0.91f, 0.79f, 0.42f);
        public static readonly Color MoneyCol = new Color(1f, 0.91f, 0.64f);
        public static readonly Color Glass = new Color(0.02f, 0.10f, 0.08f, 0.78f);
        public static readonly Color GlassSolid = new Color(0.02f, 0.10f, 0.08f, 0.94f);
        public static readonly Color SageBorder = new Color(0.62f, 0.72f, 0.60f, 0.38f);
        public static readonly Color BtnBg = new Color(0.20f, 0.45f, 0.31f, 0.12f);

        public static Font UiFont;

        private Canvas _canvas;
        private GameObject _topBar, _deck, _onboarding, _toast, _titleScreen, _qaPanel;
        private Text _moneyText, _trimText, _growthText, _patchText, _onboardBody, _toastLabel, _toastTitle, _toastBody;
        private Image _muteIcon;
        private Image _growthFill;
        private GameObject _flowBtn, _anchorBtn, _lightBtn, _trimBtn, _sellBtn, _cultBtn;
        private Text _flowCost, _anchorCost, _lightCost, _trimState, _sellLabel, _cultLabel;
        private GameObject _inspectDot;
        private Coroutine _toastRoutine;
        private Text _qaSnapshot;
        private InputField _qaInput;

        private static readonly string[] Tips = new[]
        {
            "Moss grows on the stone on its own. Trim it when it matures.",
            "Shrimp haul clippings away. Sell Trimmings, or Cultivate a new strain.",
            "Flow, Anchor, and Light shift which strains appear."
        };

        void Awake()
        {
            if (UiFont == null)
                UiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildCanvas();
        }

        // ---------- generic helpers ----------
        public static GameObject PanelGO(GameObject parent, string name, Color bg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        public static RectTransform RT(GameObject go, float axMin, float ayMin, float axMax, float ayMax,
            float offL, float offB, float offR, float offT)
        {
            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(axMin, ayMin);
            rt.anchorMax = new Vector2(axMax, ayMax);
            rt.offsetMin = new Vector2(offL, offB);
            rt.offsetMax = new Vector2(offR, offT);
            return rt;
        }

        public static Text MakeText(GameObject parent, string name, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var t = go.AddComponent<Text>();
            t.font = UiFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        /// <summary>Pointer-down press (matches the HTML's pointerdown behaviour).</summary>
        public void AddPress(GameObject go, Action act, Func<bool> enabled = null)
        {
            var trigger = go.GetComponent<EventTrigger>();
            if (trigger == null) trigger = go.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            entry.callback.AddListener(_ =>
            {
                if (enabled != null && !enabled()) return;
                if (gameManager != null && gameManager.sfx != null) gameManager.sfx.Play("tap");
                act?.Invoke();
            });
            trigger.triggers.Add(entry);
        }

        private void SetInteractable(GameObject go, bool on)
        {
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                var c = img.color;
                c.a = on ? 1f : 0.42f;
                img.color = c;
            }
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = on ? 1f : 0.42f;
            cg.blocksRaycasts = on;
        }

        // ---------- canvas ----------
        private void BuildCanvas()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Full-screen tap catcher (first child — behind all UI). Only used for
            // organism-dot inspection; deck/topbar/panels sit above it.
            var tap = PanelGO(canvasGo, "TapCatcher", new Color(0, 0, 0, 0));
            RT(tap, 0, 0, 1, 1, 0, 0, 0, 0);
            var tapTrig = tap.AddComponent<EventTrigger>();
            var tapEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            tapEntry.callback.AddListener(data =>
            {
                if (gameManager == null) return;
                var ped = (PointerEventData)data;
                float px = ped.position.x / Screen.width * 390f;
                float py = (1f - ped.position.y / Screen.height) * 844f;
                gameManager.TryInspectDot(px, py);
            });
            tapTrig.triggers.Add(tapEntry);

            BuildTopBar(canvasGo);
            BuildOnboarding(canvasGo);
            BuildToast(canvasGo);
            BuildInspectDot(canvasGo);
            BuildDeck(canvasGo);
            BuildEcoPanel(canvasGo);
            BuildAchPanel(canvasGo);
            BuildModals(canvasGo);
            BuildTitleScreen(canvasGo);
            BuildQAPanel(canvasGo);
        }

        // ---------- top bar ----------
        private void BuildTopBar(GameObject canvas)
        {
            _topBar = PanelGO(canvas, "TopBar", new Color(0.02f, 0.10f, 0.08f, 0.88f));
            RT(_topBar, 0, 1, 1, 1, 0, -50, 0, 0);
            var border = PanelGO(_topBar, "BottomBorder", SageBorder);
            RT(border, 0, 0, 1, 0, 0, 0, 0, 1);

            var brand = MakeText(_topBar, "BrandTitle", "OVERGROWTH", 15, new Color(0.86f, 0.94f, 0.88f), TextAnchor.UpperLeft, true);
            RT(brand.gameObject, 0, 0, 0, 1, 10, 4, 130, -4);
            var byline = MakeText(_topBar, "BrandByline", "By Shrimplicity Games", 8, new Color(1, 1, 1, 0.6f), TextAnchor.LowerLeft);
            RT(byline.gameObject, 0, 0, 0, 1, 10, 4, 160, -26);

            _moneyText = MakeText(_topBar, "Money", "$20", 17, MoneyCol, TextAnchor.UpperCenter, true);
            RT(_moneyText.gameObject, 0.5f, 0, 0.5f, 1, -60, 4, 60, -4);
            _trimText = MakeText(_topBar, "Trimmings", "0 Trimmings", 11, MutedCol, TextAnchor.LowerCenter);
            RT(_trimText.gameObject, 0.5f, 0, 0.5f, 1, -60, 4, 60, -26);

            _muteIcon = BuildIconButton(_topBar, "MuteBtn", IconFactory.SpeakerOn, 340, () => gameManager.ToggleMute());
            BuildIconButton(_topBar, "EcoBtn", IconFactory.Leaf, 296, () => { OpenEco(); });
            BuildIconButton(_topBar, "AchBtn", IconFactory.Trophy, 252, () => { OpenAchievements(); });
        }

        /// <summary>Top-bar icon button with a drawn sprite icon (never a text glyph).</summary>
        private Image BuildIconButton(GameObject parent, string name, Sprite icon, float rightX, Action act)
        {
            var go = PanelGO(parent, name, new Color(0.02f, 0.10f, 0.08f, 0.72f));
            RT(go, 1, 0, 1, 1, -rightX - 38, 6, -rightX, -6);
            var imgGo = new GameObject("Icon");
            imgGo.transform.SetParent(go.transform, false);
            var img = imgGo.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            RT(imgGo, 0.5f, 0.5f, 0.5f, 0.5f, -13, -13, 13, 13);
            AddPress(go, act);
            return img;
        }

        // ---------- onboarding chip ----------
        private void BuildOnboarding(GameObject canvas)
        {
            _onboarding = PanelGO(canvas, "OnboardingChip", Glass);
            RT(_onboarding, 0.5f, 1, 0.5f, 1, -181, -108, 181, -58);
            var title = MakeText(_onboarding, "Title", "First Growth", 11, new Color(0.66f, 0.85f, 0.63f), TextAnchor.UpperLeft, true);
            RT(title.gameObject, 0, 0, 1, 1, 10, 4, -30, -20);
            _onboardBody = MakeText(_onboarding, "Body", Tips[0], 12, TextCol, TextAnchor.MiddleLeft);
            RT(_onboardBody.gameObject, 0, 0, 1, 1, 10, 4, -30, -22);
            var close = PanelGO(_onboarding, "Close", new Color(0, 0, 0, 0));
            RT(close, 1, 1, 1, 1, -26, -26, 0, 0);
            var ct = MakeText(close, "X", "×", 16, MutedCol, TextAnchor.MiddleCenter);
            RT(ct.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(close, () =>
            {
                gameManager.GuidanceDismissed = true;
                gameManager.Save();
                RefreshOnboarding();
            });
            _onboarding.SetActive(false);
        }

        public void RefreshOnboarding()
        {
            if (gameManager == null) return;
            bool show = gameManager.Started && !gameManager.GuidanceDismissed && gameManager.TrimCount < 2;
            _onboarding.SetActive(show);
            if (show) _onboardBody.text = Tips[gameManager.OnboardingTipIdx % 3];
        }

        // ---------- toast ----------
        private void BuildToast(GameObject canvas)
        {
            _toast = PanelGO(canvas, "Toast", new Color(0.02f, 0.10f, 0.08f, 0.92f));
            RT(_toast, 0.5f, 1, 0.5f, 1, -181, -218, 181, -118);
            var goldBar = PanelGO(_toast, "GoldBar", GoldCol);
            RT(goldBar, 0, 0, 0, 1, 0, 0, 3, 0);
            _toastLabel = MakeText(_toast, "Label", "", 10, GoldLight, TextAnchor.UpperLeft, true);
            RT(_toastLabel.gameObject, 0, 0, 1, 1, 12, 6, -8, -22);
            _toastTitle = MakeText(_toast, "Title", "", 15, TextCol, TextAnchor.UpperLeft, true);
            RT(_toastTitle.gameObject, 0, 0, 1, 1, 12, 6, -8, -40);
            _toastBody = MakeText(_toast, "Body", "", 12, new Color(1, 1, 1, 0.85f), TextAnchor.UpperLeft);
            RT(_toastBody.gameObject, 0, 0, 1, 1, 12, 6, -8, -62);
            _toast.SetActive(false);
        }

        public void ShowToast(string label, string title, string text)
        {
            if (string.IsNullOrEmpty(title)) return;
            _toast.SetActive(true);
            _toastLabel.text = label ?? "";
            _toastLabel.gameObject.SetActive(!string.IsNullOrEmpty(label));
            _toastTitle.text = title;
            _toastBody.text = text ?? "";
            _toastBody.gameObject.SetActive(!string.IsNullOrEmpty(text));
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(HideToastAfter(4.2f));
        }

        private IEnumerator HideToastAfter(float s)
        {
            yield return new WaitForSeconds(s);
            _toast.SetActive(false);
        }

        // ---------- inspection dot ----------
        private void BuildInspectDot(GameObject canvas)
        {
            _inspectDot = new GameObject("InspectDot");
            _inspectDot.transform.SetParent(canvas.transform, false);
            var img = _inspectDot.AddComponent<Image>();
            img.sprite = MakeRingSprite();
            img.color = new Color(1f, 0.94f, 0.66f, 0.9f);
            RT(_inspectDot, 0.5f, 0.5f, 0.5f, 0.5f, -11, -11, 11, 11);
            _inspectDot.SetActive(false);
        }

        private Sprite MakeRingSprite()
        {
            int s = 44;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            var px = new Color[s * s];
            float c = s / 2f;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    if (d >= 17f && d <= 21f) px[y * s + x] = new Color(1f, 0.94f, 0.66f, 0.95f);
                    else if (d < 17f) px[y * s + x] = new Color(1f, 0.85f, 0.39f, 0.18f);
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        public void SetInspectionDot(InspectionTargetData t)
        {
            if (t == null) { _inspectDot.SetActive(false); return; }
            _inspectDot.SetActive(true);
            var rt = _inspectDot.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(t.x - 195f, 422f - t.y);
        }

        void Update()
        {
            // Pulse the inspection dot (SPEC §10: pulseDot 1.3 s)
            if (_inspectDot != null && _inspectDot.activeSelf)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(UnityEngine.Time.time * Mathf.PI * 2f / 1.3f);
                _inspectDot.transform.localScale = Vector3.one * (1f + 0.25f * p);
            }
        }

        // ---------- bottom deck ----------
        private void BuildDeck(GameObject canvas)
        {
            _deck = PanelGO(canvas, "Deck", new Color(0.02f, 0.10f, 0.08f, 0.78f));
            RT(_deck, 0, 0, 1, 0, 8, 8, -8, 238);

            _growthText = MakeText(_deck, "GrowthPct", "0% Growth", 16, TextCol, TextAnchor.MiddleLeft, true);
            RT(_growthText.gameObject, 0, 1, 0.5f, 1, 10, -28, 0, -6);
            _patchText = MakeText(_deck, "Patches", "0 patches · 0/19 strains", 11, MutedCol, TextAnchor.MiddleRight);
            RT(_patchText.gameObject, 0.5f, 1, 1, 1, 0, -28, -10, -6);

            var barBg = PanelGO(_deck, "GrowthBarBg", new Color(1, 1, 1, 0.12f));
            RT(barBg, 0, 1, 1, 1, 10, -38, -10, -32);
            _growthFill = PanelGO(barBg, "Fill", new Color(0.25f, 0.62f, 0.34f)).GetComponent<Image>();
            RT(_growthFill.gameObject, 0, 0, 0, 1, 0, 0, 0, 0);

            // 2x2 upgrade grid
            var grid = new GameObject("UpgradeGrid");
            grid.transform.SetParent(_deck.transform, false);
            RT(grid, 0, 0, 1, 0, 8, 52, -8, 140);
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(176, 40);
            gl.spacing = new Vector2(8, 8);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 2;

            _flowBtn = BuildDeckCell(grid, "Flow", "Gentle current. Smoother overgrowth.", out _flowCost);
            AddPress(_flowBtn, () => gameManager.Buy("flow"));
            _anchorBtn = BuildDeckCell(grid, "Anchor", "Moss holds better to the stone.", out _anchorCost);
            AddPress(_anchorBtn, () => gameManager.Buy("anchor"));
            _lightBtn = BuildDeckCell(grid, "Light", "Soft surface glow. Fuller mature moss.", out _lightCost);
            AddPress(_lightBtn, () => gameManager.Buy("light"));
            _trimBtn = BuildDeckCell(grid, "Trim", "Cut back mature moss. The enclosure remembers.", out _trimState);
            AddPress(_trimBtn, () => { if (gameManager.CanTrim()) ShowTrimModal(); }, () => gameManager.CanTrim());

            // Bottom row: Sell / Cultivate
            _sellBtn = PanelGO(_deck, "SellBtn", BtnBg);
            RT(_sellBtn, 0, 0, 0.5f, 0, 8, 8, -4, 44);
            _sellLabel = MakeText(_sellBtn, "Label", "Sell Trimmings", 13, TextCol, TextAnchor.MiddleCenter, true);
            RT(_sellLabel.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(_sellBtn, () => gameManager.SellAllTrimmings(), () => gameManager.Clippings > 0);

            _cultBtn = PanelGO(_deck, "CultBtn", BtnBg);
            RT(_cultBtn, 0.5f, 0, 1, 0, 4, 8, -8, 44);
            _cultLabel = MakeText(_cultBtn, "Label", "Cultivate · 0", 13, TextCol, TextAnchor.MiddleCenter, true);
            RT(_cultLabel.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(_cultBtn, () => gameManager.CultivateStrain(), () =>
                gameManager.CultivationChoices().Count > 0 && gameManager.Clippings >= gameManager.CultivateCost());
        }

        private GameObject BuildDeckCell(GameObject grid, string name, string desc, out Text rightText)
        {
            var cell = PanelGO(grid, name + "Btn", BtnBg);
            var title = MakeText(cell, "Title", name, 13, TextCol, TextAnchor.UpperLeft, true);
            RT(title.gameObject, 0, 0, 0.6f, 1, 8, 20, 0, 0);
            rightText = MakeText(cell, "Cost", "", 12, MoneyCol, TextAnchor.UpperRight, true);
            RT(rightText.gameObject, 0.6f, 0, 1, 1, 0, 20, -8, 0);
            var d = MakeText(cell, "Desc", desc, 9, MutedCol, TextAnchor.LowerLeft);
            d.lineSpacing = 0.85f;
            RT(d.gameObject, 0, 0, 1, 1, 8, 0, -8, -20);
            return cell;
        }

        // ---------- dynamic refresh (0.25 s + after actions) ----------
        public void RefreshDynamic()
        {
            if (gameManager == null) return;
            _moneyText.text = "$" + gameManager.Money;
            _trimText.text = gameManager.Clippings + " Trimmings";
            _growthText.text = gameManager.GrowthPct() + "% Growth";
            _patchText.text = gameManager.MossNodes.Count + " patches · " + gameManager.DiscoveredMoss.Count + "/19 strains";
            _growthFill.rectTransform.anchorMax = new Vector2(gameManager.GrowthPct() / 100f, 1f);
            _muteIcon.sprite = gameManager.Muted ? IconFactory.SpeakerOff : IconFactory.SpeakerOn;

            _flowCost.text = "$" + gameManager.FlowCost();
            _anchorCost.text = "$" + gameManager.AnchorCost();
            _lightCost.text = gameManager.Light >= 8 ? "MAX" : "$" + gameManager.LightCost();
            SetAffordDim(_flowBtn, gameManager.Money >= gameManager.FlowCost());
            SetAffordDim(_anchorBtn, gameManager.Money >= gameManager.AnchorCost());
            SetAffordDim(_lightBtn, gameManager.Light >= 8 || gameManager.Money >= gameManager.LightCost());

            bool canTrim = gameManager.CanTrim();
            _trimState.text = canTrim ? "Ready" : "Mature";
            SetInteractable(_trimBtn, canTrim);

            SetInteractable(_sellBtn, gameManager.Clippings > 0);
            var choices = gameManager.CultivationChoices();
            if (choices.Count == 0) _cultLabel.text = "Collection Complete";
            else _cultLabel.text = "Cultivate · " + gameManager.CultivateCost();
            SetInteractable(_cultBtn, choices.Count > 0 && gameManager.Clippings >= gameManager.CultivateCost());

            RefreshOnboarding();
        }
    }
}
