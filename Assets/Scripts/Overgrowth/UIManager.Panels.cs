using System;
using UnityEngine;
using UnityEngine.UI;

namespace Overgrowth
{
    /// <summary>UIManager panels — Eco, Achievements, modals, title screen, QA (SPEC §§17, 20).</summary>
    public partial class UIManager : MonoBehaviour
    {
        private GameObject _ecoPanel, _achPanel, _modalRoot, _trimModal, _howToModal, _confirmModal;
        private GameObject _ecoContent, _achContent;
        private GameObject[] _ecoTabs = new GameObject[4];
        private int _ecoTab;
        private Text _confirmTitle, _confirmText;
        private Action _confirmYes;
        private GameObject _continueBtn;

        // Dim without blocking taps (cantAfford style, SPEC §5: still tappable).
        private void SetAffordDim(GameObject go, bool affordable)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = affordable ? 1f : 0.62f;
        }

        // ---------- scroll panel scaffolding ----------
        private GameObject BuildScrollPanel(GameObject canvas, string name, string header, Action onClose, out GameObject content)
        {
            var root = PanelGO(canvas, name, GlassSolid);
            RT(root, 0, 0, 1, 1, 8, 250, -8, -60);
            var h = MakeText(root, "Header", header, 15, TextCol, TextAnchor.MiddleLeft, true);
            RT(h.gameObject, 0, 1, 1, 1, 12, -34, -80, -6);
            var close = PanelGO(root, "Close", BtnBg);
            RT(close, 1, 1, 1, 1, -64, -34, -8, -6);
            var ct = MakeText(close, "Label", "Close", 12, TextCol, TextAnchor.MiddleCenter, true);
            RT(ct.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(close, onClose);

            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(root.transform, false);
            RT(scrollGo, 0, 0, 1, 1, 4, 8, -4, -40);
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 18f;

            var viewport = PanelGO(scrollGo, "Viewport", new Color(0, 0, 0, 0));
            RT(viewport, 0, 0, 1, 1, 0, 0, 0, 0);
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = viewport.GetComponent<RectTransform>();

            content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var crt = content.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0, 1); crt.anchorMax = new Vector2(1, 1);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = new Vector2(0, 0); crt.offsetMax = new Vector2(0, 0);
            crt.sizeDelta = new Vector2(0, 0);
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6; vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true;
            var fitter = content.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = crt;

            root.SetActive(false);
            return root;
        }

        private void ClearContent(GameObject content)
        {
            foreach (Transform c in content.transform) Destroy(c.gameObject);
        }

        // ---------- QA diagnostic (temporary, build5 fix pass) ----------
        /// <summary>Dump the Eco/Achievements scroll-layout chain to the console so the
        /// empty-panel root cause can be read off directly (content size, child rects,
        /// mask state, world corners). Temporary diagnostic — remove once fixed.</summary>
        public void QaDumpPanelLayout()
        {
            Canvas.ForceUpdateCanvases();
            Debug.Log("QADIAG canvas scaleFactor=" + (_canvas != null ? _canvas.scaleFactor.ToString("F2") : "?")
                + " screen=" + Screen.width + "x" + Screen.height);
            DumpScrollPanel("Eco", _ecoPanel, _ecoContent, _ecoTab);
            DumpScrollPanel("Ach", _achPanel, _achContent, -1);
        }

        private void DumpScrollPanel(string tag, GameObject panel, GameObject content, int tab)
        {
            if (panel == null) { Debug.Log("QADIAG " + tag + ": panel null"); return; }
            var prt = panel.GetComponent<RectTransform>();
            Debug.Log("QADIAG " + tag + " panel active=" + panel.activeSelf + " tab=" + tab
                + " rect=" + RectStr(prt));
            var scrollT = panel.transform.Find("Scroll");
            if (scrollT == null) { Debug.Log("QADIAG " + tag + ": no Scroll"); return; }
            var scroll = scrollT.GetComponent<ScrollRect>();
            Debug.Log("QADIAG " + tag + " scroll rect=" + RectStr(scrollT.GetComponent<RectTransform>())
                + " vertNorm=" + scroll.verticalNormalizedPosition.ToString("F2")
                + " viewport=" + (scroll.viewport != null ? RectStr(scroll.viewport) : "null")
                + " content=" + (scroll.content != null ? RectStr(scroll.content) : "null"));
            var viewportT = scrollT.Find("Viewport");
            if (viewportT != null)
            {
                var mask = viewportT.GetComponent<Mask>();
                var rmask = viewportT.GetComponent<RectMask2D>();
                var vimg = viewportT.GetComponent<Image>();
                var vcr = viewportT.GetComponent<CanvasRenderer>();
                Debug.Log("QADIAG " + tag + " viewport rectMask=" + (rmask != null ? ("enabled=" + rmask.enabled) : "none")
                    + " mask=" + (mask != null ? ("enabled=" + mask.enabled + " showGraphic=" + mask.showMaskGraphic) : "none")
                    + " imgColor=" + (vimg != null ? vimg.color.ToString() : "null")
                    + " canvasRendererCull=" + (vcr != null ? vcr.cull.ToString() : "null"));
                Vector3[] vc = new Vector3[4];
                viewportT.GetComponent<RectTransform>().GetWorldCorners(vc);
                Debug.Log("QADIAG " + tag + " viewport worldCorners BL=" + vc[0] + " TR=" + vc[2]);
            }
            if (content == null) { Debug.Log("QADIAG " + tag + ": content null"); return; }
            var crt = content.GetComponent<RectTransform>();
            var vlg = content.GetComponent<VerticalLayoutGroup>();
            var fitter = content.GetComponent<ContentSizeFitter>();
            Debug.Log("QADIAG " + tag + " content active=" + content.activeSelf
                + " rect=" + RectStr(crt)
                + " prefH=" + LayoutUtility.GetPreferredHeight(crt).ToString("F1")
                + " prefW=" + LayoutUtility.GetPreferredWidth(crt).ToString("F1")
                + " children=" + content.transform.childCount
                + " vlg=" + (vlg != null ? ("spacing=" + vlg.spacing + " padT=" + vlg.padding.top + " padB=" + vlg.padding.bottom) : "null")
                + " fitter=" + (fitter != null ? fitter.verticalFit.ToString() : "null"));
            int n = 0;
            foreach (Transform c in content.transform)
            {
                if (n >= 8) break;
                var rt = c.GetComponent<RectTransform>();
                var img = c.GetComponent<Image>();
                var le = c.GetComponent<LayoutElement>();
                string txt = "";
                var t = c.GetComponentInChildren<Text>();
                if (t != null) txt = "'" + (t.text.Length > 40 ? t.text.Substring(0, 40) : t.text) + "' a=" + t.color.a.ToString("F2") + " active=" + t.gameObject.activeSelf;
                Vector3[] wc = new Vector3[4];
                if (rt != null) rt.GetWorldCorners(wc);
                Debug.Log("QADIAG " + tag + " child[" + n + "] " + c.gameObject.name
                    + " active=" + c.gameObject.activeSelf
                    + " rect=" + (rt != null ? RectStr(rt) : "null")
                    + " imgA=" + (img != null ? img.color.a.ToString("F2") : "null")
                    + " prefH=" + (le != null ? le.preferredHeight.ToString("F0") : "null")
                    + " worldBL=" + wc[0] + " worldTR=" + wc[2] + " text=" + txt);
                n++;
            }
        }

        private static string RectStr(RectTransform rt)
        {
            return "pos=" + rt.anchoredPosition + " size=" + rt.rect.size
                + " anchorMin=" + rt.anchorMin + " anchorMax=" + rt.anchorMax + " pivot=" + rt.pivot;
        }

        private GameObject MakeCard(GameObject content, float height)
        {
            var card = PanelGO(content, "Card", new Color(1, 1, 1, 0.05f));
            var le = card.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            return card;
        }

        private void CardText(GameObject card, string title, string sub, bool dimmed, Color? swatch = null)
        {
            float left = swatch.HasValue ? 30f : 10f;
            if (swatch.HasValue)
            {
                var dot = PanelGO(card, "Swatch", swatch.Value);
                RT(dot, 0, 0.5f, 0, 0.5f, 8, -6, 20, 6);
            }
            var t = MakeText(card, "Title", title, 13, dimmed ? MutedCol : TextCol, TextAnchor.UpperLeft, true);
            RT(t.gameObject, 0, 0, 1, 1, left, 4, -8, -22);
            if (!string.IsNullOrEmpty(sub))
            {
                var s = MakeText(card, "Sub", sub, 11, MutedCol, TextAnchor.UpperLeft);
                RT(s.gameObject, 0, 0, 1, 1, left, 4, -8, -42);
            }
        }

        private GameObject CardButton(GameObject card, string label, Action act, bool enabled)
        {
            var b = PanelGO(card, "Btn", BtnBg);
            RT(b, 1, 0.5f, 1, 0.5f, -118, -15, -8, 15);
            var t = MakeText(b, "Label", label, 11, TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            SetInteractable(b, enabled);
            if (enabled) AddPress(b, act);
            return b;
        }

        // ---------- Eco panel ----------
        private void BuildEcoPanel(GameObject canvas)
        {
            _ecoPanel = BuildScrollPanel(canvas, "EcoPanel", "ECOSYSTEM", () => _ecoPanel.SetActive(false), out _ecoContent);
            var tabRow = new GameObject("Tabs");
            tabRow.transform.SetParent(_ecoPanel.transform, false);
            RT(tabRow, 0, 1, 1, 1, 8, -72, -8, -38);
            var hg = tabRow.AddComponent<HorizontalLayoutGroup>();
            hg.spacing = 4; hg.childControlWidth = true; hg.childForceExpandWidth = true;
            string[] tabs = { "Tank", "Journal", "Goals", "Succession" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var tab = PanelGO(tabRow, "Tab" + tabs[i], BtnBg);
                var le = tab.AddComponent<LayoutElement>();
                le.preferredHeight = 30;
                var t = MakeText(tab, "Label", tabs[i], 12, TextCol, TextAnchor.MiddleCenter, true);
                RT(t.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
                AddPress(tab, () => { _ecoTab = idx; RenderEcoPanel(); });
                _ecoTabs[i] = tab;
            }
            // Shift scroll content below the tab row: rebuild scroll rect offsets
            var scroll = _ecoPanel.transform.Find("Scroll").gameObject;
            RT(scroll, 0, 0, 1, 1, 4, 8, -4, -76);
        }

        public void OpenEco() { _achPanel.SetActive(false); _ecoPanel.SetActive(true); RenderEcoPanel(); }
        public void OpenAchievements() { _ecoPanel.SetActive(false); _achPanel.SetActive(true); RenderAchievements(); }

        public void RenderEcoPanel()
        {
            if (_ecoPanel == null || !_ecoPanel.activeSelf) return;
            var gm = gameManager;
            for (int i = 0; i < 4; i++)
            {
                var img = _ecoTabs[i].GetComponent<Image>();
                img.color = i == _ecoTab ? new Color(0.47f, 0.82f, 0.65f, 0.22f) : BtnBg;
            }
            ClearContent(_ecoContent);
            switch (_ecoTab)
            {
                case 0: RenderTankTab(gm); break;
                case 1: RenderJournalTab(gm); break;
                case 2: RenderGoalsTab(gm); break;
                case 3: RenderSuccessionTab(gm); break;
            }
        }

        private void RenderTankTab(GameManager gm)
        {
            var env = MakeCard(_ecoContent, 86);
            var et = MakeText(env, "Title", "Environment", 13, TextCol, TextAnchor.UpperLeft, true);
            RT(et.gameObject, 0, 0, 1, 1, 10, 4, -8, -22);
            if (gm.Tools["waterTest"])
            {
                var stats = MakeText(env, "Stats",
                    string.Format("Water Age: {0}%\nNutrients: {1}%\nBiodiversity: {2}\nClippings: {3}",
                        gm.CurrentWaterAge(), gm.Nutrients, gm.Biodiversity(), gm.Clippings),
                    12, TextCol, TextAnchor.UpperLeft);
                RT(stats.gameObject, 0, 0, 1, 1, 10, 4, -8, -64);
            }
            else
            {
                var s = MakeText(env, "Stats", "Water tendencies remain mostly unknown. Unlock Water Testing for clearer readings.", 11, MutedCol, TextAnchor.UpperLeft);
                RT(s.gameObject, 0, 0, 1, 1, 10, 4, -8, -64);
            }

            var actions = MakeCard(_ecoContent, 108);
            var grid = new GameObject("ActionGrid");
            grid.transform.SetParent(actions.transform, false);
            RT(grid, 0, 0, 1, 1, 6, 6, -6, -6);
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(164, 30); gl.spacing = new Vector2(6, 6);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            AddActionBtn(grid, "Flow −", () => gm.AdjustEnvironment("flow", -1));
            AddActionBtn(grid, "Flow +", () => gm.AdjustEnvironment("flow", 1));
            AddActionBtn(grid, "Nutrients −", () => gm.AdjustEnvironment("nutrients", -10));
            AddActionBtn(grid, "Nutrients +", () => gm.AdjustEnvironment("nutrients", 10));
            AddActionBtn(grid, "Light −", () => gm.AdjustEnvironment("light", -1));
            AddActionBtn(grid, "Light +", () => gm.AdjustEnvironment("light", 1));

            if (gm.Tools["nightLight"])
            {
                var night = MakeCard(_ecoContent, 44);
                CardButton(night, gm.NightMode ? "Turn Daylight On" : "Turn Night Light On", () => gm.ToggleNight(), true);
                var nt = MakeText(night, "Title", "Night Light", 13, TextCol, TextAnchor.MiddleLeft, true);
                RT(nt.gameObject, 0, 0, 1, 1, 10, 0, -130, 0);
            }

            var tools = MakeCard(_ecoContent, 30);
            CardText(tools, "Research Tools", "Observations: " + gm.Observations, false);
            foreach (var def in Data.Tools)
            {
                bool owned = gm.Tools[def.id];
                var row = MakeCard(_ecoContent, 56);
                CardText(row, owned ? "✓ " + def.name : def.name, def.desc, false);
                if (!owned)
                    CardButton(row, def.cost + " Observations", () => gm.BuyTool(def.id), gm.Observations >= def.cost);
            }
        }

        private void AddActionBtn(GameObject grid, string label, Action act)
        {
            var b = PanelGO(grid, "Action", BtnBg);
            var t = MakeText(b, "Label", label, 12, TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(b, act);
        }

        private void RenderJournalTab(GameManager gm)
        {
            var mossH = MakeCard(_ecoContent, 30);
            CardText(mossH, "Moss Journal", gm.DiscoveredMoss.Count + "/19 strains", false);
            foreach (var s in Data.Strains)
            {
                var row = MakeCard(_ecoContent, 44);
                if (gm.DiscoveredMoss.TryGetValue(s.id, out _))
                    CardText(row, s.label, s.hint, false, s.ColorF);
                else
                    CardText(row, "???", "Undiscovered moss strain.", true);
            }
            var visH = MakeCard(_ecoContent, 30);
            CardText(visH, "Visitors", "", false);
            foreach (var v in Data.Visitors)
            {
                var row = MakeCard(_ecoContent, 44);
                if (gm.DiscoveredVisitors.TryGetValue(v.id, out _)) CardText(row, v.name, v.hint, false);
                else CardText(row, "Unknown Visitor", "No record.", true);
            }
            var orgH = MakeCard(_ecoContent, 30);
            CardText(orgH, "Microfauna & Organisms", "", false);
            foreach (var o in Data.Organisms)
            {
                var row = MakeCard(_ecoContent, 44);
                if (gm.DiscoveredOrganisms.TryGetValue(o.id, out _)) CardText(row, o.name, o.effect, false);
                else CardText(row, "Unknown Organism", "Not yet observed.", true);
            }
        }

        private void RenderGoalsTab(GameManager gm)
        {
            foreach (var g in Data.Goals)
            {
                bool done = gm.CompletedGoals.Contains(g.id);
                var row = MakeCard(_ecoContent, 48);
                CardText(row, done ? "✓ " + g.name : g.name,
                    g.desc + " • Reward " + g.reward + " Observations", !done);
            }
        }

        private void RenderSuccessionTab(GameManager gm)
        {
            var h = MakeCard(_ecoContent, 64);
            CardText(h, "Succession " + gm.Succession,
                "When the ecosystem becomes diverse and established, begin again with more of the enclosure available.", false);
            var grid = MakeCard(_ecoContent, 84);
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(164, 34); gl.spacing = new Vector2(6, 6);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            AddStatCell(grid, "Need Biodiversity 10");
            AddStatCell(grid, "Need 5 Moss Strains");
            AddStatCell(grid, "Need 3 Trims");
            AddStatCell(grid, gm.SuccessionReady() ? "Ready" : "Not Ready");
            var btn = MakeCard(_ecoContent, 48);
            CardButton(btn, "Begin Succession", () => gm.BeginSuccession(), gm.SuccessionReady());
            var bt = MakeText(btn, "Title", "Begin Succession", 13, TextCol, TextAnchor.MiddleLeft, true);
            RT(bt.gameObject, 0, 0, 1, 1, 10, 0, -130, 0);
        }

        private void AddStatCell(GameObject grid, string text)
        {
            var c = PanelGO(grid, "Stat", new Color(1, 1, 1, 0.05f));
            var t = MakeText(c, "Label", text, 11, TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 2, 0, -2, 0);
        }

        // ---------- Achievements panel ----------
        private void BuildAchPanel(GameObject canvas)
        {
            _achPanel = BuildScrollPanel(canvas, "AchPanel", "ACHIEVEMENTS", () => _achPanel.SetActive(false), out _achContent);
        }

        public void RenderAchievements()
        {
            if (_achPanel == null || !_achPanel.activeSelf) return;
            var gm = gameManager;
            ClearContent(_achContent);
            var sum = MakeCard(_achContent, 48);
            CardText(sum, gm.UnlockedAchievementCount() + " / 51 unlocked",
                "A small record of growth, trimming, and discovery.", false);
            foreach (var a in Data.Achievements)
            {
                bool unlocked = gm.Achievements.TryGetValue(a.id, out string date);
                var row = MakeCard(_achContent, 52);
                if (unlocked)
                {
                    CardText(row, "✓ " + a.name, a.flavour + " — Unlocked " + date, false);
                }
                else if (a.hidden)
                {
                    CardText(row, "□ ???", "Hidden achievement", true);
                }
                else
                {
                    CardText(row, "□ " + a.name, "Locked", true);
                }
            }
        }

        // ---------- modals ----------
        private void BuildModals(GameObject canvas)
        {
            _modalRoot = PanelGO(canvas, "ModalRoot", new Color(0, 0, 0, 0.68f));
            RT(_modalRoot, 0, 0, 1, 1, 0, 0, 0, 0);
            _modalRoot.SetActive(false);

            _trimModal = BuildModalCard("TrimModal", "Trim the Growth",
                "Shrimp will arrive to carry away the cuttings. A light trim preserves the ecosystem. A heavy trim creates more fresh-growth opportunities.");
            AddModalChoice(_trimModal, "Light Trim — 25%", "Fewer clippings. Faster recovery.", () => { HideModals(); gameManager.PerformTrim(false); });
            AddModalChoice(_trimModal, "Heavy Trim — 60%", "More clippings. Better strain shifts.", () => { HideModals(); gameManager.PerformTrim(true); });
            AddModalChoice(_trimModal, "Cancel", "", () => HideModals());

            _howToModal = BuildModalCard("HowToModal", "How to Play", "");
            string[] lines =
            {
                "Moss grows on the stone on its own.",
                "Trim mature moss. Shrimp haul the clippings away.",
                "Sell Trimmings for money. Cultivate to find new strains.",
                "Flow, Anchor, and Light shift which strains appear.",
                "Complete goals to earn Observations. Buy tools. Begin a Succession when the garden is diverse."
            };
            foreach (var line in lines)
            {
                var row = PanelGO(_howToModal, "Line", new Color(0, 0, 0, 0));
                var le = row.AddComponent<LayoutElement>();
                le.preferredHeight = 34;
                var t = MakeText(row, "Text", line, 12, TextCol, TextAnchor.MiddleLeft);
                RT(t.gameObject, 0, 0, 1, 1, 12, 0, -12, 0);
                var div = PanelGO(row, "Divider", new Color(1, 1, 1, 0.08f));
                RT(div, 0, 0, 1, 0, 12, 0, -12, 1);
            }
            AddModalChoice(_howToModal, "Close", "", () => HideModals());

            _confirmModal = BuildModalCard("ConfirmModal", "", "");
            _confirmTitle = _confirmModal.transform.Find("Title").GetComponent<Text>();
            _confirmText = _confirmModal.transform.Find("Body").GetComponent<Text>();
            AddModalChoice(_confirmModal, "Yes, erase it", "", () => { HideModals(); _confirmYes?.Invoke(); });
            AddModalChoice(_confirmModal, "Cancel", "", () => HideModals());
        }

        private GameObject BuildModalCard(string name, string title, string body)
        {
            var card = PanelGO(_modalRoot, name, GlassSolid);
            RT(card, 0.5f, 0.5f, 0.5f, 0.5f, -165, -190, 165, 190);
            var vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6; vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true;
            var t = MakeText(card, "Title", title, 16, TextCol, TextAnchor.MiddleLeft, true);
            var tle = t.gameObject.AddComponent<LayoutElement>(); tle.preferredHeight = 28;
            if (!string.IsNullOrEmpty(body))
            {
                var b = MakeText(card, "Body", body, 12, MutedCol, TextAnchor.UpperLeft);
                var ble = b.gameObject.AddComponent<LayoutElement>(); ble.preferredHeight = 64;
            }
            else
            {
                var b = MakeText(card, "Body", "", 12, MutedCol, TextAnchor.UpperLeft);
                var ble = b.gameObject.AddComponent<LayoutElement>(); ble.preferredHeight = 0;
            }
            card.SetActive(false);
            return card;
        }

        private void AddModalChoice(GameObject modal, string label, string sub, Action act)
        {
            var b = PanelGO(modal, "Choice", BtnBg);
            var le = b.AddComponent<LayoutElement>();
            le.preferredHeight = string.IsNullOrEmpty(sub) ? 44 : 74;
            le.minHeight = le.preferredHeight;
            var t = MakeText(b, "Label", label, 13, TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 8, 0, -8, 0);
            if (!string.IsNullOrEmpty(sub))
            {
                t.alignment = TextAnchor.UpperCenter;
                var s = MakeText(b, "Sub", sub, 11, MutedCol, TextAnchor.LowerCenter);
                RT(s.gameObject, 0, 0, 1, 1, 8, 4, -8, -24);
            }
            AddPress(b, act);
        }

        private void ShowModal(GameObject modal)
        {
            _modalRoot.SetActive(true);
            _trimModal.SetActive(false);
            _howToModal.SetActive(false);
            _confirmModal.SetActive(false);
            modal.SetActive(true);
        }

        public void HideModals() { _modalRoot.SetActive(false); }
        public void ShowTrimModal() => ShowModal(_trimModal);
        public void ShowHowTo() => ShowModal(_howToModal);
        public void ShowConfirm(string title, string text, Action onYes)
        {
            _confirmTitle.text = title;
            _confirmText.text = text;
            _confirmYes = onYes;
            ShowModal(_confirmModal);
        }

        // ---------- title screen ----------
        private void BuildTitleScreen(GameObject canvas)
        {
            _titleScreen = PanelGO(canvas, "TitleScreen", new Color(0.02f, 0.09f, 0.05f, 0.62f));
            RT(_titleScreen, 0, 0, 1, 1, 0, 0, 0, 0);
            var center = new GameObject("Center");
            center.transform.SetParent(_titleScreen.transform, false);
            RT(center, 0.5f, 0.5f, 0.5f, 0.5f, -160, -190, 160, 190);
            var vlg = center.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10; vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandWidth = true;

            var title = MakeText(center, "Title", "OVERGROWTH", 40, new Color(0.90f, 0.96f, 0.89f), TextAnchor.MiddleCenter, true);
            var tle = title.gameObject.AddComponent<LayoutElement>(); tle.preferredHeight = 52;
            var byline = MakeText(center, "Byline", "By Shrimplicity Games", 12, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter);
            var ble = byline.gameObject.AddComponent<LayoutElement>(); ble.preferredHeight = 20;
            var tag = MakeText(center, "Tagline", "The enclosure remained still.", 15, TextCol, TextAnchor.MiddleCenter);
            tag.fontStyle = FontStyle.Italic;
            var tage = tag.gameObject.AddComponent<LayoutElement>(); tage.preferredHeight = 26;

            _continueBtn = AddTitleButton(center, "Continue", true, () => gameManager.StartGame());
            AddTitleButton(center, "Begin New Garden", true, () =>
            {
                if (gameManager.SaveExisted)
                    ShowConfirm("Begin a New Garden?", "Your current garden will be erased and a fresh garden will start.", () => gameManager.BeginNewGarden());
                else gameManager.BeginNewGarden();
            });
            AddTitleButton(center, "How to Play", false, () => ShowHowTo());
            var reset = AddTitleButton(center, "Reset Garden", false, () =>
                ShowConfirm("Reset Garden?", "Your current garden will be erased.", () => gameManager.ResetGarden()));
            var rcg = reset.GetComponent<CanvasGroup>();
            if (rcg == null) rcg = reset.AddComponent<CanvasGroup>();
            rcg.alpha = 0.75f;

            var qa = PanelGO(_titleScreen, "QAButton", new Color(0, 0, 0, 0.25f));
            RT(qa, 1, 0, 1, 0, -52, 12, -12, 40);
            var qt = MakeText(qa, "Label", "QA", 11, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter);
            RT(qt.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(qa, () => _qaPanel.SetActive(true));
        }

        private GameObject AddTitleButton(GameObject parent, string label, bool primary, Action act)
        {
            var b = PanelGO(parent, "Btn_" + label, primary ? new Color(0.83f, 0.69f, 0.22f, 0.9f) : BtnBg);
            var le = b.AddComponent<LayoutElement>();
            le.preferredHeight = 48;
            var t = MakeText(b, "Label", label, 14, primary ? new Color(0.08f, 0.12f, 0.08f) : TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(b, act);
            return b;
        }

        public void ShowTitle()
        {
            _titleScreen.SetActive(true);
            if (_continueBtn != null) _continueBtn.SetActive(gameManager.SaveExisted);
            RefreshDynamic();
        }

        public void HideTitle()
        {
            _titleScreen.SetActive(false);
            RefreshDynamic();
        }

        // ---------- QA panel (SPEC §20) ----------
        private void BuildQAPanel(GameObject canvas)
        {
            _qaPanel = PanelGO(canvas, "QAPanel", GlassSolid);
            RT(_qaPanel, 0.5f, 0.5f, 0.5f, 0.5f, -170, -260, 170, 260);
            var title = MakeText(_qaPanel, "Title", "QA — debug hooks", 15, GoldLight, TextAnchor.MiddleLeft, true);
            RT(title.gameObject, 0, 1, 1, 1, 12, -32, -40, -8);
            var close = PanelGO(_qaPanel, "Close", BtnBg);
            RT(close, 1, 1, 1, 1, -40, -32, -8, -8);
            var ct = MakeText(close, "X", "×", 16, TextCol, TextAnchor.MiddleCenter);
            RT(ct.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(close, () => _qaPanel.SetActive(false));

            _qaSnapshot = MakeText(_qaPanel, "Snapshot", "state snapshot appears here", 11, TextCol, TextAnchor.UpperLeft);
            RT(_qaSnapshot.gameObject, 0, 1, 1, 1, 12, -118, -12, -36);

            var inputGo = PanelGO(_qaPanel, "IdInput", new Color(1, 1, 1, 0.08f));
            RT(inputGo, 0, 1, 1, 1, 12, -150, -12, -122);
            _qaInput = inputGo.AddComponent<InputField>();
            var inputText = MakeText(inputGo, "Text", "", 12, TextCol, TextAnchor.MiddleLeft);
            RT(inputText.gameObject, 0, 0, 1, 1, 8, 0, -8, 0);
            var ph = MakeText(inputGo, "Placeholder", "strain / organism / visitor id", 12, MutedCol, TextAnchor.MiddleLeft);
            RT(ph.gameObject, 0, 0, 1, 1, 8, 0, -8, 0);
            _qaInput.textComponent = inputText;
            _qaInput.placeholder = ph;

            var grid = new GameObject("QAGrid");
            grid.transform.SetParent(_qaPanel.transform, false);
            RT(grid, 0, 0, 1, 1, 10, 10, -10, -160);
            var gl = grid.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(152, 32); gl.spacing = new Vector2(6, 6);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            AddQaBtn(grid, "State", () => _qaSnapshot.text = gameManager.StateSnapshot());
            AddQaBtn(grid, "Add $100", () => gameManager.QaAddMoney(100));
            AddQaBtn(grid, "Grow All", () => gameManager.QaGrowAll());
            AddQaBtn(grid, "Start", () => gameManager.StartGame());
            AddQaBtn(grid, "Force Visitor", () => gameManager.QaForceVisitor());
            AddQaBtn(grid, "Force Organism", () => gameManager.QaForceOrganism());
            AddQaBtn(grid, "Read Dot", () => _qaSnapshot.text = gameManager.QaReadDot());
            AddQaBtn(grid, "Give 10 Obs", () => gameManager.QaGiveObs(10));
            AddQaBtn(grid, "Add 5 Nodes", () => gameManager.QaAddNodes(5));
            AddQaBtn(grid, "Discover Strain", () => gameManager.QaDiscoverStrain(_qaInput.text.Trim()));
            AddQaBtn(grid, "Discover Organism", () => gameManager.QaDiscoverOrganism(_qaInput.text.Trim()));
            AddQaBtn(grid, "Discover Visitor", () => gameManager.QaDiscoverVisitor(_qaInput.text.Trim()));
            _qaPanel.SetActive(false);
        }

        private void AddQaBtn(GameObject grid, string label, Action act)
        {
            var b = PanelGO(grid, "QA_" + label, BtnBg);
            var t = MakeText(b, "Label", label, 11, TextCol, TextAnchor.MiddleCenter, true);
            RT(t.gameObject, 0, 0, 1, 1, 0, 0, 0, 0);
            AddPress(b, act);
        }
    }
}
