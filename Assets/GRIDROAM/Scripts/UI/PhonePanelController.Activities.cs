using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Activity map layer for the phone: colour-coded ₺ pins for every money-making activity on the MAP tab
    /// (tap = waypoint + pay info), a pin toggle and a "Para Kazan" sheet listing all activities sorted by
    /// distance with category filters and a one-tap "Git" (set route) button.
    /// </summary>
    public partial class PhonePanelController
    {
        private readonly List<(RectTransform rt, ActivitySpot spot)> _activityPins = new List<(RectTransform, ActivitySpot)>();
        private RectTransform _activityPinLayer;
        private bool _activityPinsVisible = true;
        private Text _activityToggleLabel;
        private Text _activityListBtnLabel;
        private Text _mapGuideBtnLabel;
        private float _activityPinsBuiltAt = -999f;

        private GameObject _activitySheet;
        private Text _activitySheetTitle;
        private RectTransform _activityListContent;
        private ScrollRect _activityScroll;
        private int _activityFilter = -1; // -1 = all
        private readonly List<(Button btn, Text lbl, int cat)> _activityChips = new List<(Button, Text, int)>();

        private void BuildActivityLayer()
        {
            if (mapViewportRect == null || mapTabRoot == null || panelRoot == null) return;
            OurWorldUiKit.EnsureInitialized();

            GameObject layer = new GameObject("ActivityPinLayer", typeof(RectTransform));
            layer.transform.SetParent(mapViewportRect, false);
            _activityPinLayer = (RectTransform)layer.transform;
            _activityPinLayer.anchorMin = Vector2.zero;
            _activityPinLayer.anchorMax = Vector2.one;
            _activityPinLayer.offsetMin = _activityPinLayer.offsetMax = Vector2.zero;

            // Top-left toolbar cleanly ABOVE MapViewportFrame (zero overlap with map canvas or pins!)
            GameObject bar = new GameObject("ActivityMapBar", typeof(RectTransform));
            bar.transform.SetParent(mapTabRoot.transform, false);
            RectTransform brt = (RectTransform)bar.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
            brt.anchoredPosition = new Vector2(8f, -4f);
            brt.sizeDelta = new Vector2(692f, 52f);
            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_WorldGuideMap", bar.transform, "Keşfet", 19,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _mapGuideBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    Close();
                    WorldGuidePanel.OpenGuide(_mapCategoryFilter);
                });
            OurWorldUiKit.CreatePillButton("Btn_ActivityList", bar.transform, "Para Kazan", 19,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _activityListBtnLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    OpenActivitySheet();
                });
            OurWorldUiKit.CreatePillButton("Btn_ActivityToggle", bar.transform, "İşler: Açık", 17,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _activityToggleLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    _activityPinsVisible = !_activityPinsVisible;
                    if (_activityPinLayer != null) _activityPinLayer.gameObject.SetActive(_activityPinsVisible);
                    RefreshActivityTexts();
                });
            BuildGoalsUi(bar.transform);
            UiArt.AddTabIcon(bar.transform.Find("Btn_WorldGuideMap").GetComponent<Button>(), _mapGuideBtnLabel, OurWorldIconId.UiCompass);
            UiArt.AddTabIcon(bar.transform.Find("Btn_ActivityList").GetComponent<Button>(), _activityListBtnLabel, OurWorldIconId.UiCoins);
            UiArt.AddTabIcon(bar.transform.Find("Btn_ActivityToggle").GetComponent<Button>(), _activityToggleLabel, OurWorldIconId.UiPin);
            UiArt.AddTabIcon(bar.transform.Find("Btn_Goals").GetComponent<Button>(), _goalsBtnLabel, OurWorldIconId.TrophyStar);
            bar.transform.SetAsLastSibling();

            BuildActivitySheet();
            RefreshActivityTexts();
        }

        private void RebuildActivityPins()
        {
            if (_activityPinLayer == null) return;
            _activityPinsBuiltAt = Time.unscaledTime;
            foreach (var p in _activityPins) if (p.rt != null) Destroy(p.rt.gameObject);
            _activityPins.Clear();

            foreach (ActivitySpot spot in ActivityDirectory.All)
            {
                ActivitySpot s = spot;
                GuideCategory gCat = WorldGuideDirectory.MapActivityCategory(s.Category, s.Id);
                Color col = WorldGuideDirectory.CategoryColor(gCat);
                RectTransform rt = CreateMapPin("ActivityPin_" + s.Id, _activityPinLayer, ActivityIcon(s), col, 34f, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    SelectMapPlace(s.Position, UiArt.Clean(s.Name), col, UiArt.Clean(s.Pay));
                    FocusMapOnWorldPoint(s.Position, zoom: 2.2f);
                    PlayerModeController.Instance?.RaiseStatusMessage($"{UiArt.Clean(s.Name)} · {UiArt.Clean(s.Pay)}");
                });
                _activityPins.Add((rt, s));
            }
        }

        /// <summary>Called from UpdateMapMarkers while the MAP tab is visible.</summary>
        private void UpdateActivityPins()
        {
            if (_activityPinLayer == null || !_activityPinsVisible) return;
            if (Time.unscaledTime - _activityPinsBuiltAt > 8f) RebuildActivityPins();
            foreach (var p in _activityPins)
            {
                if (p.rt == null) continue;
                p.rt.anchoredPosition = WorldToViewportAnchored(p.spot.Position);
            }
        }

        private void RefreshActivityTexts()
        {
            bool en = LocalizationService.IsEnglish;
            if (_mapGuideBtnLabel != null) _mapGuideBtnLabel.text = en ? "Explore" : "Keşfet";
            if (_activityListBtnLabel != null) _activityListBtnLabel.text = en ? "Earn Money" : "Para Kazan";
            if (_activityToggleLabel != null)
                _activityToggleLabel.text = en ? (_activityPinsVisible ? "Jobs: On" : "Jobs: Off") : (_activityPinsVisible ? "İşler: Açık" : "İşler: Kapalı");
            SetButtonText(mapTabRoot, "Btn_OpenWorldHubMap", en ? "City Center" : "Şehir Merkezi");
            RefreshGoalsTexts();
            if (_activitySheetTitle != null) _activitySheetTitle.text = en ? "Earn Money" : "Para Kazan";
            foreach (var c in _activityChips)
            {
                if (c.lbl != null) c.lbl.text = c.cat < 0 ? (en ? "All" : "Tümü") : ActivityDirectory.CategoryName((ActivityCategory)c.cat);
                Image img = c.btn != null ? c.btn.GetComponent<Image>() : null;
                if (img != null) img.color = c.cat == _activityFilter ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceSoft;
            }
        }

        // ------------------------------------------------------------------ list sheet

        private void BuildActivitySheet()
        {
            _activitySheet = new GameObject("ActivitySheet", typeof(RectTransform), typeof(Image));
            _activitySheet.transform.SetParent(panelRoot.transform, false);
            RectTransform srt = (RectTransform)_activitySheet.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(24f, 24f);
            srt.offsetMax = new Vector2(-24f, -24f);
            Image bg = _activitySheet.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.CardSprite;
            bg.type = Image.Type.Sliced;
            Color solid = OurWorldUiKit.CardBg; solid.a = 1f; bg.color = solid;

            _activitySheetTitle = OurWorldUiKit.CreateText("Title", _activitySheet.transform, "", 30, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            Place(_activitySheetTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -64f), new Vector2(-180f, -12f));

            Button close = OurWorldUiKit.CreatePillButton("Close", _activitySheet.transform, "✕", 24, OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
            {
                GameFeelAudio.PlayUiClick();
                _activitySheet.SetActive(false);
            });
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-78f, -68f), new Vector2(-18f, -12f));

            // Category chips (generous 50px tall mobile touch pills!)
            GameObject chips = new GameObject("Chips", typeof(RectTransform));
            chips.transform.SetParent(_activitySheet.transform, false);
            Place((RectTransform)chips.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -126f), new Vector2(-24f, -76f));
            HorizontalLayoutGroup hlg = chips.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;
            for (int c = -1; c <= (int)ActivityCategory.Farm; c++)
            {
                int cat = c;
                Button b = OurWorldUiKit.CreatePillButton("Chip" + c, chips.transform, "", 16, OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out Text lbl, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    _activityFilter = cat;
                    RefreshActivityTexts();
                    RebuildActivityList();
                });
                UiArt.AddTabIcon(b, lbl, CategoryIcon(cat), 38f);
                _activityChips.Add((b, lbl, cat));
            }

            // Scroll list
            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_activitySheet.transform, false);
            Place((RectTransform)scrollGo.transform, Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -138f));
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.18f);
            _activityScroll = scrollGo.GetComponent<ScrollRect>();
            _activityScroll.horizontal = false;
            _activityScroll.scrollSensitivity = 30f;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            _activityListContent = (RectTransform)content.transform;
            _activityListContent.anchorMin = new Vector2(0f, 1f);
            _activityListContent.anchorMax = new Vector2(1f, 1f);
            _activityListContent.pivot = new Vector2(0.5f, 1f);
            _activityListContent.offsetMin = _activityListContent.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _activityScroll.content = _activityListContent;
            _activityScroll.viewport = (RectTransform)scrollGo.transform;

            _activitySheet.SetActive(false);
        }

        private void OpenActivitySheet()
        {
            if (_activitySheet == null) return;
            if (_goalsSheet != null) _goalsSheet.SetActive(false);
            ActivityDirectory.Invalidate();
            _activitySheet.SetActive(true);
            _activitySheet.transform.SetAsLastSibling();
            RefreshActivityTexts();
            RebuildActivityList();
            if (_activityScroll != null) _activityScroll.verticalNormalizedPosition = 1f;
        }

        private void RebuildActivityList()
        {
            if (_activityListContent == null) return;
            for (int i = _activityListContent.childCount - 1; i >= 0; i--) Destroy(_activityListContent.GetChild(i).gameObject);

            bool en = LocalizationService.IsEnglish;
            Vector3 from = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            foreach (ActivitySpot spot in ActivityDirectory.SortedByDistance(from))
            {
                if (_activityFilter >= 0 && (int)spot.Category != _activityFilter) continue;
                ActivitySpot s = spot;
                Color col = ActivityDirectory.CategoryColor(s.Category);

                GameObject row = new GameObject("Row_" + s.Id, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                row.transform.SetParent(_activityListContent, false);
                Image rbg = row.GetComponent<Image>();
                rbg.sprite = OurWorldUiKit.SubCardSprite;
                rbg.type = Image.Type.Sliced;
                rbg.color = OurWorldUiKit.SurfaceBg;
                row.GetComponent<LayoutElement>().preferredHeight = 96f;

                RowIcon(row.transform, ActivityIcon(s), col, 80f);

                Text name = OurWorldUiKit.CreateText("Name", row.transform, UiArt.Clean(s.Name), 23, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(104f, 0f), new Vector2(-270f, -10f));
                Text info = OurWorldUiKit.CreateText("Info", row.transform, UiArt.Clean(s.Pay), 18, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
                Place(info.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(104f, 10f), new Vector2(-270f, 0f));

                float dist = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(s.Position.x, 0f, s.Position.z));
                string distTxt = dist >= 1000f ? $"{dist / 1000f:0.0} km" : $"{Mathf.RoundToInt(dist / 10f) * 10} m";
                Text d = OurWorldUiKit.CreateText("Dist", row.transform, distTxt, 17, FontStyle.Bold, col, TextAnchor.MiddleRight);
                Place(d.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-262f, 0f), new Vector2(-152f, 0f));

                Button go = OurWorldUiKit.CreatePillButton("Go", row.transform, en ? "Teleport" : "Işınlan", 18, OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    string cleanName = UiArt.Clean(s.Name);
                    if (PhonePanelController.TryValidateFastTravel(s.Position, out string err, out bool isDriving, out Vector3 safeDest))
                    {
                        PhonePanelController.ExecuteFastTravelLanding(safeDest, s.Position, null, isDriving);
                        GameFeelAudio.PlayCoinChime();
                        PlayerModeController.Instance?.RaiseStatusMessage(en ? $"Teleported to {cleanName}" : $"Işınlandın: {cleanName}");
                        AnalyticsService.LogEvent("activity_fast_travel", ("activity_id", s.Id), ("category", s.Category.ToString().ToLowerInvariant()), ("distance_m", Mathf.RoundToInt(dist)));
                    }
                    else
                    {
                        SetCustomWaypoint(s.Position, cleanName);
                        PlayerModeController.Instance?.RaiseStatusMessage(err);
                        AnalyticsService.LogEvent("activity_route_set", ("activity_id", s.Id), ("category", s.Category.ToString().ToLowerInvariant()), ("distance_m", Mathf.RoundToInt(dist)));
                    }
                    _activitySheet.SetActive(false);
                    Close();
                });
                Place((RectTransform)go.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-138f, -30f), new Vector2(-14f, 30f));
            }
        }

        private static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
