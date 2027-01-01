using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// One-tap "Keşfet / Şehir Rehberi" ("What to Do?") modal overlay:
    /// Organizes every major job, vehicle service, sport, sea/diving spot, and city landmark into
    /// 5 color-coded categories, sorted by distance from the player, with a 1-sentence explanation
    /// and instant "Rota Çiz" (live GPS + 3D beacon) and "Hızlı Git" (safe fast-travel) buttons.
    /// </summary>
    public sealed class WorldGuidePanel : MonoBehaviour
    {
        public static WorldGuidePanel Instance { get; private set; }
        public static event Action OnGuideOpened;
        public static event Action<GuidePlace> OnPlaceRouted;

        private GameObject _root;
        private RectTransform _cardRect;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _titleText;
        private Text _subtitleText;
        private Text _mapShortcutLabel;
        private readonly List<(Button btn, Text lbl, int cat)> _filterChips = new List<(Button, Text, int)>(6);
        private int _selectedCategory = -1; // -1 = All
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnGuideOpened = null;
            OnPlaceRouted = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_WorldGuidePanel");
            DontDestroyOnLoad(go);
            go.AddComponent<WorldGuidePanel>();
        }

        public static WorldGuidePanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_WorldGuidePanel");
            DontDestroyOnLoad(go);
            return go.AddComponent<WorldGuidePanel>();
        }

        public static void OpenGuide(int categoryFilter = -1)
        {
            EnsureInstance().Show(categoryFilter);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
        }

        private void OnDisable()
        {
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
        }

        private void OnDestroy()
        {
            if (_isOpen) PlayerModeController.Instance?.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        private void HandleLanguageChanged(string _)
        {
            if (_isOpen) RefreshAll();
        }

        public void Show(int categoryFilter = -1)
        {
            if (_root == null) BuildUi();
            _selectedCategory = categoryFilter >= 0 && categoryFilter < WorldGuideDirectory.CategoryCount
                ? categoryFilter
                : -1;

            _isOpen = true;
            _root.SetActive(true);
            if (_cardRect != null) ResponsiveTabletLayout.FitModalToSafeArea(_cardRect);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
            WorldGuideDirectory.Invalidate();
            RefreshAll();
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            OnGuideOpened?.Invoke();
            AnalyticsService.LogEvent("world_guide_open", ("category", _selectedCategory));
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null) _root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_isOpen && (kb.escapeKey.wasPressedThisFrame || kb.gKey.wasPressedThisFrame))
            {
                Close();
                return;
            }

            if (!_isOpen && kb.gKey.wasPressedThisFrame && !MainMenuController.IsMenuActive && !StoryIntroOverlay.IsShowing)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                if (pm != null && !pm.IsModalLocked) Show(_selectedCategory);
            }
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("Canvas_WorldGuide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 162;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            _root = new GameObject("GuideRoot", typeof(RectTransform));
            _root.transform.SetParent(cGo.transform, false);
            RectTransform rrt = (RectTransform)_root.transform;
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;

            // Tap scrim outside card to close
            GameObject scrim = new GameObject("GuideScrim", typeof(RectTransform), typeof(Image), typeof(Button));
            scrim.transform.SetParent(_root.transform, false);
            RectTransform srt = (RectTransform)scrim.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrim.GetComponent<Image>().color = OurWorldUiKit.Scrim;
            Button scrimBtn = scrim.GetComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.onClick.AddListener(Close);

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            GameObject card = new GameObject("WorldGuideCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            _cardRect = (RectTransform)card.transform;
            _cardRect.anchorMin = _cardRect.anchorMax = _cardRect.pivot = new Vector2(0.5f, 0.5f);
            _cardRect.sizeDelta = new Vector2(1380f, 860f);
            ResponsiveTabletLayout.FitModalToSafeArea(_cardRect);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentTeal, 150f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.18f, 0.86f, 0.80f, 0.44f));

            // Header Title + Subtitle
            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "", 32, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_titleText);
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 18;
            _titleText.resizeTextMaxSize = 32;
            PlaceTopLeft(_titleText.rectTransform, 32f, -16f, 840f, 44f);

            _subtitleText = OurWorldUiKit.CreateText("Subtitle", card.transform, "", 18, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            _subtitleText.resizeTextForBestFit = true;
            _subtitleText.resizeTextMinSize = 13;
            _subtitleText.resizeTextMaxSize = 18;
            PlaceTopLeft(_subtitleText.rectTransform, 32f, -58f, 840f, 26f);

            // Top-Right "Harita" shortcut button + Close button
            Button mapBtn = OurWorldUiKit.CreatePillButton("Btn_OpenMapFromGuide", card.transform, "Harita", 19,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentTeal, out _mapShortcutLabel, () =>
                {
                    Close();
                    PhonePanelController.Instance?.OpenToMapAndRecenter();
                });
            UiArt.AddTabIcon(mapBtn, _mapShortcutLabel, OurWorldIconId.UiMap, 38f);
            RectTransform mrt = (RectTransform)mapBtn.transform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(1f, 1f);
            mrt.anchoredPosition = new Vector2(-94f, -18f);
            mrt.sizeDelta = new Vector2(184f, 54f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("Btn_CloseGuide", card.transform, OurWorldUiKit.IconClose, 54f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform clrt = (RectTransform)closeBtn.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-24f, -18f);

            // 6 Category Filter Chips (tall 56px mobile touch targets)
            GameObject chipRow = new GameObject("GuideFilterRow", typeof(RectTransform));
            chipRow.transform.SetParent(card.transform, false);
            RectTransform chipRt = (RectTransform)chipRow.transform;
            chipRt.anchorMin = new Vector2(0f, 1f);
            chipRt.anchorMax = new Vector2(1f, 1f);
            chipRt.pivot = new Vector2(0.5f, 1f);
            chipRt.anchoredPosition = new Vector2(0f, -94f);
            chipRt.sizeDelta = new Vector2(-56f, 56f);
            HorizontalLayoutGroup hlg = chipRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            _filterChips.Clear();
            for (int cIdx = -1; cIdx < WorldGuideDirectory.CategoryCount; cIdx++)
            {
                int captured = cIdx;
                OurWorldIconId icon = captured < 0 ? OurWorldIconId.UiCompass : WorldGuideDirectory.CategoryIcon((GuideCategory)captured);
                Button chip = OurWorldUiKit.CreatePillButton($"GuideChip_{captured + 1}", chipRow.transform, "", 18,
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out Text lbl, () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        _selectedCategory = captured;
                        RefreshAll();
                        if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
                    });
                UiArt.AddTabIcon(chip, lbl, icon, 38f);
                _filterChips.Add((chip, lbl, captured));
            }

            // Scrollable Places List
            GameObject scrollGo = new GameObject("GuideScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(card.transform, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(28f, 24f);
            scRt.offsetMax = new Vector2(-28f, -162f);
            scrollGo.GetComponent<Image>().color = new Color(0.032f, 0.095f, 0.155f, 0.56f);
            _scroll = scrollGo.GetComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.scrollSensitivity = 36f;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = _content.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.content = _content;
            _scroll.viewport = scRt;

            _root.SetActive(false);
        }

        public void SelectCategory(int categoryFilter)
        {
            _selectedCategory = categoryFilter >= 0 && categoryFilter < WorldGuideDirectory.CategoryCount ? categoryFilter : -1;
            if (_isOpen) RefreshAll();
        }

        private void RefreshAll()
        {
            bool en = LocalizationService.IsEnglish;
            Vector3 playerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            List<GuidePlace> items = WorldGuideDirectory.SortedByDistance(playerPos, _selectedCategory);

            if (_titleText != null)
            {
                _titleText.text = en ? "City Guide — What to Do?" : "Şehir Rehberi — Ne Yapmak İstiyorsun?";
            }
            if (_subtitleText != null)
            {
                string distName = WorldGuideDirectory.TryGetDistrictAt(playerPos, out WorldDistrictDef d)
                    ? d.Name
                    : (en ? "Kuzeyyaka Island" : "Kuzeyyaka Adası");
                _subtitleText.text = en
                    ? $"You are in: {distName}   ·   {items.Count} places sorted by distance"
                    : $"Şu an: {distName}   ·   Mesafeye göre sıralı {items.Count} nokta";
            }
            if (_mapShortcutLabel != null)
            {
                _mapShortcutLabel.text = en ? "Full Map" : "Harita";
            }

            // Update Filter Chips styling
            for (int i = 0; i < _filterChips.Count; i++)
            {
                var chip = _filterChips[i];
                bool active = chip.cat == _selectedCategory;
                Color accent = chip.cat < 0 ? OurWorldUiKit.AccentTeal : WorldGuideDirectory.CategoryColor((GuideCategory)chip.cat);
                if (chip.lbl != null)
                {
                    chip.lbl.text = chip.cat < 0 ? (en ? "All" : "Tümü") : WorldGuideDirectory.CategoryName((GuideCategory)chip.cat);
                    chip.lbl.color = active ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
                }
                Image bg = chip.btn != null ? chip.btn.GetComponent<Image>() : null;
                if (bg != null)
                {
                    bg.color = active ? accent : OurWorldUiKit.SurfaceBg;
                }
            }

            RebuildCards(items, playerPos, en);
            ResponsiveTabletLayout.GrowTouchAreas(_cardRect);
        }

        private void RebuildCards(List<GuidePlace> items, Vector3 playerPos, bool en)
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Destroy(_content.GetChild(i).gameObject);
            }

            for (int i = 0; i < items.Count; i++)
            {
                GuidePlace place = items[i];
                Color catCol = WorldGuideDirectory.CategoryColor(place.Category);

                GameObject row = new GameObject($"GuideRow_{place.Id}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_content, false);
                OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
                OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(catCol.r, catCol.g, catCol.b, 0.34f));
                row.GetComponent<LayoutElement>().preferredHeight = 108f;

                // Category left accent bar
                GameObject stripe = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
                stripe.transform.SetParent(row.transform, false);
                RectTransform stRt = (RectTransform)stripe.transform;
                stRt.anchorMin = new Vector2(0f, 0f);
                stRt.anchorMax = new Vector2(0f, 1f);
                stRt.offsetMin = new Vector2(2f, 10f);
                stRt.offsetMax = new Vector2(8f, -10f);
                Image stImg = stripe.GetComponent<Image>();
                stImg.color = catCol;
                stImg.raycastTarget = false;

                // Illustrated Icon Box
                RectTransform iconBox = UiArt.Box("IconBox", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                iconBox.pivot = new Vector2(0f, 0.5f);
                iconBox.anchoredPosition = new Vector2(18f, 0f);
                iconBox.sizeDelta = new Vector2(82f, 82f);
                Color iconBg = Color.Lerp(catCol, new Color(0.03f, 0.11f, 0.19f), 0.65f);
                iconBg.a = 1f;
                OurWorldUiKit.ApplyRounded(iconBox.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, iconBg).raycastTarget = false;
                UiArt.IconAt(iconBox, place.Icon, 68f, new Vector2(0.5f, 0.5f), Vector2.zero);

                // Distance string
                float dist = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(place.Position.x, 0f, place.Position.z));
                string distTxt = WorldGuideDirectory.FormatDistance(dist);

                // Title + Category/District/Tag header
                string metaLine = $"{WorldGuideDirectory.CategoryShortName(place.Category)} · {place.District}";
                if (!string.IsNullOrEmpty(place.Tag)) metaLine += $" · {place.Tag}";

                Text title = OurWorldUiKit.CreateText("Title", row.transform, place.Title, 24, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 16;
                title.resizeTextMaxSize = 24;
                title.raycastTarget = false;
                Stretch(title.rectTransform, new Vector2(0f, 0.56f), new Vector2(1f, 1f), new Vector2(114f, 0f), new Vector2(-430f, -6f));

                Text summary = OurWorldUiKit.CreateText("Summary", row.transform, place.Summary, 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
                summary.resizeTextForBestFit = true;
                summary.resizeTextMinSize = 13;
                summary.resizeTextMaxSize = 17;
                summary.raycastTarget = false;
                Stretch(summary.rectTransform, new Vector2(0f, 0.22f), new Vector2(1f, 0.58f), new Vector2(114f, 0f), new Vector2(-430f, 0f));

                Text meta = OurWorldUiKit.CreateText("Meta", row.transform, metaLine, 14, FontStyle.Bold, catCol, TextAnchor.MiddleLeft);
                meta.raycastTarget = false;
                Stretch(meta.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.26f), new Vector2(114f, 6f), new Vector2(-430f, 0f));

                // Distance badge
                Text distLbl = OurWorldUiKit.CreateText("Dist", row.transform, distTxt, 19, FontStyle.Bold, catCol, TextAnchor.MiddleRight);
                distLbl.raycastTarget = false;
                Stretch(distLbl.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-426f, 0f), new Vector2(-330f, 0f));

                // Action 1: "Rota Çiz" (Set Live GPS + 3D Beacon)
                Button routeBtn = OurWorldUiKit.CreatePillButton("Btn_Route", row.transform, en ? "Route" : "Rota Çiz", 17,
                    OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                    {
                        HandleRouteToPlace(place);
                    });
                Stretch((RectTransform)routeBtn.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-318f, -30f), new Vector2(-172f, 30f));

                // Action 2: "Hızlı Git" (Safe Free Fast Travel)
                Button goBtn = OurWorldUiKit.CreatePillButton("Btn_FastGo", row.transform, en ? "Go Now" : "Hızlı Git", 17,
                    OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                    {
                        HandleFastTravelToPlace(place);
                    });
                Stretch((RectTransform)goBtn.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-160f, -30f), new Vector2(-14f, 30f));
            }
        }

        private void HandleRouteToPlace(GuidePlace place)
        {
            GameFeelAudio.PlayUiClick();
            Color col = WorldGuideDirectory.CategoryColor(place.Category);
            if (PhonePanelController.Instance != null)
            {
                PhonePanelController.Instance.SetCustomWaypoint(place.Position, place.Title, col);
            }
            OnPlaceRouted?.Invoke(place);
            AnalyticsService.LogEvent("world_guide_route", ("place_id", place.Id), ("category", place.Category.ToString().ToLowerInvariant()));
            Close();
        }

        private void HandleFastTravelToPlace(GuidePlace place)
        {
            GameFeelAudio.PlayUiClick();
            bool en = LocalizationService.IsEnglish;
            if (PhonePanelController.TryValidateFastTravel(place.Position, out string err, out bool isDriving, out Vector3 safeDest))
            {
                PhonePanelController.ExecuteFastTravelLanding(safeDest, place.Position, null, isDriving);
                if (PhonePanelController.Instance != null)
                {
                    PhonePanelController.Instance.ClearCustomWaypoint();
                }
                GameFeelAudio.PlayCoinChime();
                PlayerModeController.Instance?.RaiseStatusMessage(en ? $"Arrived: {place.Title}" : $"Ulaştın: {place.Title}");
                OnPlaceRouted?.Invoke(place);
                AnalyticsService.LogEvent("world_guide_fast_travel", ("place_id", place.Id), ("category", place.Category.ToString().ToLowerInvariant()));
                Close();
            }
            else
            {
                PlayerModeController.Instance?.RaiseStatusMessage(err);
            }
        }

        private static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
