using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Interactive GPS Full-Screen Map upgrade for PhonePanelController:
    /// - Full 1540m x 1540m Istanbul cartographic map (all 7 districts, Lake, Farm, Arena, M5 Metro).
    /// - Smooth Zoom (1.0x - 6x via +, -, scroll wheel) + Drag Pan + Tap-to-Pin accuracy at any zoom level.
    /// - Road-snapped glowing GPS route polyline from Player -> Active Mission / Custom Waypoint.
    /// - Smart zoom-based pin decluttering + floating Recenter ('Konumum') &amp; layer toggles.
    /// - Scrollable "Hızlı Bölgeler" Quick-Jump Directory in the right sidebar with live distances.
    /// </summary>
    public partial class PhonePanelController
    {
        private const float MapMinZoom = 1.0f;
        private const float MapMaxZoom = 6f;

        private float _mapZoom = 1.25f;
        private float _targetMapZoom = 1.25f;
        private Vector2 _mapCenterWorld = Vector2.zero;
        private Vector2 _targetMapCenterWorld = Vector2.zero;
        private bool _isDraggingMap;
        private Vector2 _dragStartScreenPos;
        private Vector2 _dragLastScreenPos;
        private float _dragAccumPx;
        private string _customWaypointLabel = string.Empty;

        private Image[] _mapProGpsSegments, _mapProGpsEdges;
        private readonly List<Vector3> _mapProRouteScratch = new List<Vector3>(24);
        private Vector3 _mapProLastFrom;
        private Vector3 _mapProLastTo;
        private bool _mapProHasRoute;

        private Image _targetPhoto, _targetIcon;
        private int _targetLook = -2;
        private Text _mapZoomBadgeLabel, _overviewLabel;
        private int _dragPointer;
        private int? _secondPointer;
        private Vector2 _secondPosition;
        private Text _mapLiveStatusText;
        private Text _mapPlaceSummaryText;
        private Button _mapCardRouteBtn;
        private Text _mapCardRouteLabel;
        private Button _mapCardGoBtn;
        private Text _mapCardGoLabel;
        private string _selectedPlaceSummary = string.Empty;
        private int _mapCategoryFilter = -1; // -1 = All, 0..4 = GuideCategory
        private readonly List<GuideCategory> _landmarkCategories = new List<GuideCategory>(40);
        private readonly List<(Button btn, Text lbl, int cat)> _mapFilterChips = new List<(Button, Text, int)>(6);
        private RectTransform _quickRegionsContent;
        private readonly List<(Text distLbl, Text nameLbl, string tr, string en, Vector3 pos, GuideCategory cat, GameObject rowGo)> _quickRegionRows
            = new List<(Text, Text, string, string, Vector3, GuideCategory, GameObject)>();
        private float _nextQuickDirRefresh;
        private bool _mapProBuilt;
        private bool _showCarsOnMap; // off until asked for: a dot per parked car hides the streets
        private Text _carsToggleLabel, _serviceLabel, _directoryHeading;
        private StreetNameTracker _mapStreet;
        private int _lastScale = -1;
        private readonly List<Rect> _labelBounds = new List<Rect>(48);
        private RectTransform _mapLiveBusPin;
        private readonly List<(RectTransform rt, Image img, int turfIdx)> _mapGangZoneOverlays = new List<(RectTransform, Image, int)>();

        // Dense inner-center landmarks only appear when zoomed in >= 1.35x (all 16 always accessible in sidebar!)
        private static readonly HashSet<int> ZoomDetailOnlyLandmarkIndices = new HashSet<int> { 1, 4, 5, 6, 8 };

        /// <summary>Opens the Phone directly to the Map tab and centers on the player's current location.</summary>
        public void OpenToMapAndRecenter()
        {
            if (!IsOpen) Open();
            SelectTab(0);
            RecenterMapOnPlayer(zoom: 2.65f, instant: true);
            AnalyticsService.LogEvent("map_open", ("source", "minimap_tap"));
        }

        private void InitMapProSystem()
        {
            if (_mapProBuilt || townMapRawImage == null || mapViewportRect == null || mapTabRoot == null) return;
            _mapProBuilt = true;
            OurWorldUiKit.EnsureInitialized();

            // 1. Bind crisp 760m x 760m dark-slate cartographic texture
            Texture2D cartoTex = OurWorldCartographicMap.GetOrBuildTexture();
            if (cartoTex != null)
            {
                townMapRawImage.texture = cartoTex;
                townMapRawImage.color = Color.white;
            }

            // 2. Mask viewport so zoomed/panned pins & GPS route lines never spill outside the map frame
            if (mapViewportRect.GetComponent<RectMask2D>() == null)
            {
                mapViewportRect.gameObject.AddComponent<RectMask2D>();
            }

            // 3. Replace plain click listener with unified PointerDown + Drag + PointerUp (tap-to-pin) + ScrollWheel
            EventTrigger trigger = townMapRawImage.GetComponent<EventTrigger>();
            if (trigger == null) trigger = townMapRawImage.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();

            EventTrigger.Entry downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(d => HandleMapPointerDown((PointerEventData)d));
            trigger.triggers.Add(downEntry);

            EventTrigger.Entry dragEntry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            dragEntry.callback.AddListener(d => HandleMapDrag((PointerEventData)d));
            trigger.triggers.Add(dragEntry);

            EventTrigger.Entry upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(d => HandleMapPointerUp((PointerEventData)d));
            trigger.triggers.Add(upEntry);

            EventTrigger.Entry scrollEntry = new EventTrigger.Entry { eventID = EventTriggerType.Scroll };
            scrollEntry.callback.AddListener(d => HandleMapScroll((PointerEventData)d));
            trigger.triggers.Add(scrollEntry);

            // 4. Pooled GPS route segments drawn cleanly on top of the cartographic texture, under all pins
            _mapProGpsSegments = new Image[22];
            _mapProGpsEdges = new Image[22];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _mapProGpsSegments.Length; i++)
                {
                    // Second pass goes in below the first: the dark edge of the route
                    Image img = UiArt.Picture(pass == 0 ? $"MapPro_GpsSeg_{i}" : $"MapPro_GpsEdge_{i}", mapViewportRect, OurWorldUiKit.PillSprite, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, true);
                    img.rectTransform.pivot = new Vector2(.5f, .5f);
                    img.transform.SetSiblingIndex(0);
                    img.gameObject.SetActive(false);
                    (pass == 0 ? _mapProGpsSegments : _mapProGpsEdges)[i] = img;
                }

            // 6. Polish player arrow on the full map so it stands out sharply
            if (mapPlayerArrow != null)
            {
                mapPlayerArrow.sizeDelta = new Vector2(46f, 46f);
                Image pBg = mapPlayerArrow.GetComponent<Image>();
                if (pBg != null) { pBg.color = new Color(.12f, .47f, .95f); OurWorldUiKit.AddHairlineBorder(mapPlayerArrow, OurWorldUiKit.CircleOutlineSprite, Color.white); }
                Text glyph = mapPlayerArrow.GetComponentInChildren<Text>(true);
                if (glyph != null)
                {
                    glyph.color = Color.white;
                    glyph.fontSize = 24;
                    glyph.alignment = TextAnchor.MiddleCenter;
                    RectTransform gr = glyph.rectTransform;
                    gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one; gr.pivot = new Vector2(.5f, .5f); gr.offsetMin = new Vector2(0f, 3f); gr.offsetMax = new Vector2(0f, 3f);
                }
                mapPlayerArrow.SetAsLastSibling();
            }

            // 7. Floating Zoom (+ / - / Recenter / Cars toggle) controls on the map frame
            BuildMapFloatingControls();

            // 7b. Live moving Istanbul İETT 131S Bus pin on the Full-Screen Map
            Button busBtn = OurWorldUiKit.CreatePillButton(
                "MapPro_LiveIettBusPin", mapViewportRect, "K10", 16,
                new Color(0.98f, 0.78f, 0.10f, 0.98f), new Color(0.06f, 0.08f, 0.12f, 1f), Color.black, out Text busLbl, () =>
                {
                    if (IslandBusSystem.Instance != null)
                    {
                        Vector3 bp = IslandBusSystem.Instance.BusWorldPosition;
                        SetCustomWaypoint(bp, LocalizationService.IsEnglish ? "K10 ADA HATTI Bus" : "K10 ADA HATTI Otobüsü");
                        FocusMapOnWorldPoint(bp, zoom: 2.1f);
                        GameFeelAudio.PlayUiClick();
                    }
                });
            _mapLiveBusPin = (RectTransform)busBtn.transform;
            _mapLiveBusPin.anchorMin = _mapLiveBusPin.anchorMax = _mapLiveBusPin.pivot = new Vector2(0.5f, 0.5f);
            _mapLiveBusPin.sizeDelta = new Vector2(92f, 36f);
            UiArt.AddTabIcon(busBtn, busLbl, OurWorldIconId.MinibusDolmus, 34f);
            _mapLiveBusPin.gameObject.SetActive(false);

            // 7c. Translucent Gang Territory Zone Circles on the Full-Screen Map (Rival color -> Emerald when captured!)
            _mapGangZoneOverlays.Clear();
            for (int g = 0; g < NeighborhoodGangTurfManager.Turfs.Length; g++)
            {
                var turf = NeighborhoodGangTurfManager.Turfs[g];
                GameObject gz = new GameObject($"MapPro_GangZone_{g}", typeof(RectTransform), typeof(Image));
                gz.transform.SetParent(mapViewportRect, false);
                gz.transform.SetSiblingIndex(0);
                RectTransform gzRt = (RectTransform)gz.transform;
                gzRt.anchorMin = gzRt.anchorMax = gzRt.pivot = new Vector2(0.5f, 0.5f);
                gzRt.sizeDelta = new Vector2(56f, 56f);
                Image gzImg = gz.GetComponent<Image>();
                if (OurWorldUiKit.CircleSprite != null) gzImg.sprite = OurWorldUiKit.CircleSprite;
                Color gc = NeighborhoodGangTurfManager.GetTurfDisplayColor(g);
                gzImg.color = new Color(gc.r, gc.g, gc.b, 0.28f);
                gzImg.raycastTarget = false;
                _mapGangZoneOverlays.Add((gzRt, gzImg, g));
            }

            // 8. Upgrade Right Sidebar with Live Status + Compact Legend + Scrollable Quick-Jump Regions Directory
            BuildSidebarQuickDirectory();

            // Start centered comfortably on Sultanbeyli / Player
            RecenterMapOnPlayer(zoom: 2.65f, instant: true);
            ApplyMapUvRect();
        }

        private void BuildMapFloatingControls()
        {
            Transform frameParent = mapViewportRect.parent != null ? mapViewportRect.parent : mapTabRoot.transform;

            // Bottom-Right vertical Zoom + Recenter stack — generous 58x56px mobile tap targets!
            GameObject zoomStack = new GameObject("MapPro_ZoomControls", typeof(RectTransform), typeof(VerticalLayoutGroup));
            zoomStack.transform.SetParent(frameParent, false);
            RectTransform zrt = (RectTransform)zoomStack.transform;
            zrt.anchorMin = zrt.anchorMax = new Vector2(1f, 0f);
            zrt.pivot = new Vector2(1f, 0f);
            zrt.anchoredPosition = new Vector2(-14f, 14f);
            zrt.sizeDelta = new Vector2(78f, 340f);
            VerticalLayoutGroup vlg = zoomStack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = vlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_ZoomIn", zoomStack.transform, "+", 26,
                new Color(0.058f, 0.163f, 0.254f, 0.94f), OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    AdjustMapZoom(0.45f);
                });

            OurWorldUiKit.CreatePillButton("Btn_ZoomOut", zoomStack.transform, "−", 26,
                new Color(0.058f, 0.163f, 0.254f, 0.94f), OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    AdjustMapZoom(-0.45f);
                });

            OurWorldUiKit.CreatePillButton("Btn_RecenterPlayer", zoomStack.transform, "GPS", 16,
                new Color(0.101f, 0.258f, 0.385f, 0.96f), OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentTeal, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    RecenterMapOnPlayer(zoom: 2.65f, instant: false);
                });

            // One tap: GPS route to the nearest place that repairs the car (garage / ATM / car wash)
            OurWorldUiKit.CreatePillButton("Btn_NearestRepair", zoomStack.transform, "Servis", 15,
                new Color(0.26f, 0.14f, 0.04f, 0.96f), new Color(0.98f, 0.62f, 0.24f), new Color(0.98f, 0.62f, 0.24f), out _serviceLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    if (RepairServiceLocator.Instance != null && RepairServiceLocator.Instance.RouteToNearest())
                    {
                        PlayerModeController m = PlayerModeController.Instance;
                        if (m != null && RepairServiceLocator.Instance.TryGetNearest(m.ActiveWorldPosition, out var spot))
                            FocusMapOnWorldPoint(spot.Position, zoom: 2.0f);
                    }
                });

            OurWorldUiKit.CreatePillButton("Btn_ToggleCars", zoomStack.transform, "Araç", 15,
                new Color(0.058f, 0.163f, 0.254f, 0.94f), OurWorldUiKit.AccentSky, OurWorldUiKit.BorderSubtle, out _carsToggleLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    _showCarsOnMap = !_showCarsOnMap;
                    if (_carsToggleLabel != null)
                    {
                        _carsToggleLabel.color = _showCarsOnMap ? OurWorldUiKit.AccentSky : OurWorldUiKit.TextSecondary;
                    }
                    UpdateMapMarkers();
                });

            foreach ((string name, OurWorldIconId icon) in new[] { ("Btn_RecenterPlayer", OurWorldIconId.UiGps), ("Btn_NearestRepair", OurWorldIconId.GarageWrench), ("Btn_ToggleCars", OurWorldIconId.CarSedan) })
            {
                Transform b = zoomStack.transform.Find(name);
                UiArt.IconAt(b, icon, 42f, new Vector2(.5f, 1f), new Vector2(0f, -1f)).rectTransform.pivot = new Vector2(.5f, 1f);
                Text word = b.GetComponentInChildren<Text>();
                word.alignment = TextAnchor.LowerCenter; word.fontSize = 14; word.resizeTextMaxSize = 14; word.resizeTextMinSize = 10;
                word.rectTransform.offsetMin = new Vector2(2f, 4f); word.rectTransform.offsetMax = new Vector2(-2f, -38f);
            }

            var overview = OurWorldUiKit.CreatePillButton("Btn_MapOverview",frameParent,"Rota",16,
                OurWorldUiKit.AccentTeal,OurWorldUiKit.InkDark,Color.clear,out _overviewLabel,ShowMapOverview);
            var overviewRt=(RectTransform)overview.transform;
            overviewRt.anchorMin=overviewRt.anchorMax=overviewRt.pivot=Vector2.zero;
            overviewRt.anchoredPosition=new Vector2(14,14);
            overviewRt.sizeDelta=new Vector2(140,48);

            GameObject scalePill = new GameObject("MapPro_ScaleBadge", typeof(RectTransform), typeof(Image));
            scalePill.transform.SetParent(frameParent, false);
            RectTransform srt = (RectTransform)scalePill.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(162f, 14f);
            srt.sizeDelta = new Vector2(140f, 48f);
            Image sImg = scalePill.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(sImg, OurWorldUiKit.PillSprite, new Color(0.054f, 0.155f, 0.243f, 0.90f));
            sImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(scalePill.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.BorderSubtle);
            _mapZoomBadgeLabel = OurWorldUiKit.CreateStretchText("Label", scalePill.transform, "1.3x · Kuzeyyaka", 14,
                FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);
            _mapZoomBadgeLabel.raycastTarget = false;
        }

        private void BuildSidebarQuickDirectory()
        {
            Transform sidebar = mapLegendText != null ? mapLegendText.transform.parent : null;
            if (sidebar == null) return;

            // Tighten top hint & legend so the right sidebar cleanly houses Selected Place Info Card + Category Filters + Places Directory!
            if (mapHintLabel != null)
            {
                RectTransform hrt = mapHintLabel.rectTransform;
                hrt.anchoredPosition = new Vector2(20f, -10f);
                hrt.sizeDelta = new Vector2(430f, 26f);
                mapHintLabel.fontSize = 16;
            }

            // Live Player Location & Selected Place Info Card ("Ne yapılır?" + Rota Çiz / Hızlı Git)
            GameObject statusCard = new GameObject("MapPro_LiveStatusCard", typeof(RectTransform), typeof(Image));
            statusCard.transform.SetParent(sidebar, false);
            RectTransform stRt = (RectTransform)statusCard.transform;
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -40f);
            stRt.sizeDelta = new Vector2(434f, 134f);
            OurWorldUiKit.ApplyRounded(statusCard.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.065f, 0.179f, 0.276f, 0.96f));
            OurWorldUiKit.AddHairlineBorder(statusCard.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.24f, 0.82f, 0.76f, 0.40f));

            RectTransform picture = UiArt.Box("Picture", statusCard.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 8f), new Vector2(114f, -8f));
            picture.gameObject.AddComponent<RectMask2D>();
            _targetPhoto = UiArt.Picture("Photo", picture, null, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _targetPhoto.preserveAspect = false;
            _targetIcon = UiArt.IconAt(picture, OurWorldIconId.UiPin, 74f, new Vector2(.5f, .5f), Vector2.zero);

            _mapLiveStatusText = OurWorldUiKit.CreateStretchText("Text", statusCard.transform, "", 16,
                FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft);
            _mapLiveStatusText.rectTransform.offsetMin = new Vector2(124f, 82f);
            _mapLiveStatusText.rectTransform.offsetMax = new Vector2(-12f, -6f);
            _mapLiveStatusText.lineSpacing = 1.02f;
            _mapLiveStatusText.resizeTextForBestFit = true;
            _mapLiveStatusText.resizeTextMinSize = 11;
            _mapLiveStatusText.resizeTextMaxSize = 16;
            _mapLiveStatusText.raycastTarget = false;

            _mapPlaceSummaryText = OurWorldUiKit.CreateStretchText("Summary", statusCard.transform, "", 13,
                FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperLeft);
            _mapPlaceSummaryText.rectTransform.offsetMin = new Vector2(124f, 44f);
            _mapPlaceSummaryText.rectTransform.offsetMax = new Vector2(-12f, -52f);
            _mapPlaceSummaryText.lineSpacing = 1.02f;
            _mapPlaceSummaryText.resizeTextForBestFit = true;
            _mapPlaceSummaryText.resizeTextMinSize = 10;
            _mapPlaceSummaryText.resizeTextMaxSize = 13;
            _mapPlaceSummaryText.raycastTarget = false;

            // Inline 1-tap actions on the Selected Place Card: "Rota Çiz" (close & follow GPS) + "Hızlı Git"
            GameObject cardActions = new GameObject("MapPro_CardActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cardActions.transform.SetParent(statusCard.transform, false);
            RectTransform caRt = (RectTransform)cardActions.transform;
            caRt.anchorMin = new Vector2(0f, 0f);
            caRt.anchorMax = new Vector2(1f, 0f);
            caRt.offsetMin = new Vector2(124f, 8f);
            caRt.offsetMax = new Vector2(-10f, 40f);
            HorizontalLayoutGroup cahlg = cardActions.GetComponent<HorizontalLayoutGroup>();
            cahlg.spacing = 8f;
            cahlg.childControlWidth = cahlg.childControlHeight = true;
            cahlg.childForceExpandWidth = cahlg.childForceExpandHeight = true;

            _mapCardRouteBtn = OurWorldUiKit.CreatePillButton("Btn_CardFollowRoute", cardActions.transform, "Rota Çiz", 14,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _mapCardRouteLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    if (HasCustomWaypoint)
                    {
                        Close();
                    }
                    else
                    {
                        Close();
                        WorldGuidePanel.OpenGuide(_mapCategoryFilter);
                    }
                });
            _mapCardGoBtn = OurWorldUiKit.CreatePillButton("Btn_CardFastGo", cardActions.transform, "Hızlı Git", 14,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _mapCardGoLabel, HandleFastTravelToWaypoint);

            // The icons explain themselves, so the old symbol legend stays hidden.
            mapLegendText.gameObject.SetActive(false);

            // Color-coded Category Filter Bar (filters BOTH Map Pins AND Sidebar Places!)
            GameObject filterRow = new GameObject("MapPro_CategoryFilterRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            filterRow.transform.SetParent(sidebar, false);
            RectTransform fRt = (RectTransform)filterRow.transform;
            fRt.anchorMin = fRt.anchorMax = new Vector2(0.5f, 1f);
            fRt.pivot = new Vector2(0.5f, 1f);
            fRt.anchoredPosition = new Vector2(0f, -180f);
            fRt.sizeDelta = new Vector2(434f, 40f);
            HorizontalLayoutGroup fhlg = filterRow.GetComponent<HorizontalLayoutGroup>();
            fhlg.spacing = 4f;
            fhlg.childControlWidth = fhlg.childControlHeight = true;
            fhlg.childForceExpandWidth = fhlg.childForceExpandHeight = true;

            _mapFilterChips.Clear();
            for (int cIdx = -1; cIdx < WorldGuideDirectory.CategoryCount; cIdx++)
            {
                int captured = cIdx;
                Button chip = OurWorldUiKit.CreatePillButton($"MapFilter_{captured + 1}", filterRow.transform, "", 13,
                    OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out Text lbl, () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        SetMapCategoryFilter(captured);
                    });
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 13;
                _mapFilterChips.Add((chip, lbl, captured));
            }

            // Section label for Quick Regions
            Text dirHeader = OurWorldUiKit.CreateText("MapPro_DirHeader", sidebar, "", 14,
                FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            _directoryHeading = dirHeader;
            RectTransform dhrt = dirHeader.rectTransform;
            dhrt.anchorMin = dhrt.anchorMax = new Vector2(0f, 1f);
            dhrt.pivot = new Vector2(0f, 1f);
            dhrt.anchoredPosition = new Vector2(20f, -224f);
            dhrt.sizeDelta = new Vector2(430f, 22f);

            // Scrollable Quick Directory List between y=-248 from top and y=96 from bottom (above Btn_ClearWaypoint!)
            GameObject scrollGo = new GameObject("MapPro_QuickDirScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(sidebar, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(16f, 96f);
            scRt.offsetMax = new Vector2(-16f, -248f);
            scrollGo.GetComponent<Image>().color = new Color(0.044f, 0.132f, 0.211f, 0.55f);

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            _quickRegionsContent = (RectTransform)content.transform;
            _quickRegionsContent.anchorMin = new Vector2(0f, 1f);
            _quickRegionsContent.anchorMax = new Vector2(1f, 1f);
            _quickRegionsContent.pivot = new Vector2(0.5f, 1f);
            _quickRegionsContent.offsetMin = _quickRegionsContent.offsetMax = Vector2.zero;

            VerticalLayoutGroup cvlg = content.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 6f;
            cvlg.padding = new RectOffset(6, 6, 6, 6);
            cvlg.childControlWidth = cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = _quickRegionsContent;
            sr.viewport = scRt;

            // Keep every destination accessible even when its map label is hidden.
            _quickRegionRows.Clear();
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                var lm = _mapLandmarkPins[i];
                Color accentCol = _landmarkColors[i];
                GuideCategory cat = i < _landmarkCategories.Count ? _landmarkCategories[i] : WorldGuideDirectory.ClassifyLandmark(lm.tr);
                Vector3 targetPos = lm.pos;
                string trName = lm.tr;
                string enName = lm.en;

                GameObject row = new GameObject($"QuickRegionRow_{i}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                row.transform.SetParent(_quickRegionsContent, false);
                OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.076f, 0.203f, 0.309f, 0.90f));
                row.GetComponent<LayoutElement>().preferredHeight = 62f;

                Button rowBtn = row.GetComponent<Button>();
                rowBtn.onClick.AddListener(() =>
                {
                    GameFeelAudio.PlayUiClick();
                    string chosen = LocalizationService.IsEnglish ? enName : trName;
                    SelectMapPlace(targetPos, chosen, accentCol);
                    FocusMapOnWorldPoint(targetPos, zoom: 2.0f);
                });

                RowIcon(row.transform, LandmarkLooks[i].icon, accentCol, 48f);

                // Region Name
                Text nLbl = OurWorldUiKit.CreateText("Name", row.transform, trName, 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                nLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                nLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                nLbl.rectTransform.offsetMin = new Vector2(68f, 0f);
                nLbl.rectTransform.offsetMax = new Vector2(-96f, 0f);
                nLbl.raycastTarget = false;

                // Distance Label
                Text distLbl = OurWorldUiKit.CreateText("Dist", row.transform, "", 16, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleRight);
                distLbl.rectTransform.anchorMin = new Vector2(1f, 0f);
                distLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                distLbl.rectTransform.offsetMin = new Vector2(-92f, 0f);
                distLbl.rectTransform.offsetMax = new Vector2(-12f, 0f);
                distLbl.raycastTarget = false;

                _quickRegionRows.Add((distLbl, nLbl, trName, enName, targetPos, cat, row));
            }
            RefreshMapFilterChipStyles();
        }

        public void SetMapCategoryFilter(int category)
        {
            _mapCategoryFilter = category >= 0 && category < WorldGuideDirectory.CategoryCount ? category : -1;
            RefreshMapFilterChipStyles();
            ApplySidebarCategoryFilter();
            UpdateMapMarkers();
            if (_mapCategoryFilter >= 0 && _targetMapZoom > 1.35f)
            {
                _targetMapZoom = 1.15f;
                _targetMapCenterWorld = ClampCenterForZoom(Vector2.zero, _targetMapZoom);
            }
            _nextQuickDirRefresh = 0f;
        }

        private void SelectMapPlace(Vector3 pos, string displayName, Color accentColor, string explicitSummary = null)
        {
            _selectedPlaceSummary = explicitSummary ?? string.Empty;
            if (string.IsNullOrEmpty(_selectedPlaceSummary) &&
                WorldGuideDirectory.TryFindNearestByPosition(pos, 42f, out GuidePlace matched))
            {
                _selectedPlaceSummary = matched.Summary;
            }
            SetCustomWaypoint(pos, displayName, accentColor);
            _nextQuickDirRefresh = 0f;
        }

        private void RefreshMapFilterChipStyles()
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _mapFilterChips.Count; i++)
            {
                var chip = _mapFilterChips[i];
                bool active = chip.cat == _mapCategoryFilter;
                Color accent = chip.cat < 0 ? OurWorldUiKit.AccentTeal : WorldGuideDirectory.CategoryColor((GuideCategory)chip.cat);
                if (chip.lbl != null)
                {
                    chip.lbl.text = chip.cat < 0 ? (en ? "All" : "Tümü") : WorldGuideDirectory.CategoryShortName((GuideCategory)chip.cat);
                    chip.lbl.color = active ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
                }
                Image img = chip.btn != null ? chip.btn.GetComponent<Image>() : null;
                if (img != null) img.color = active ? accent : OurWorldUiKit.SurfaceSoft;
            }
        }

        private void ApplySidebarCategoryFilter()
        {
            for (int i = 0; i < _quickRegionRows.Count; i++)
            {
                var row = _quickRegionRows[i];
                if (row.rowGo == null) continue;
                bool show = _mapCategoryFilter < 0 || (int)row.cat == _mapCategoryFilter;
                if (row.rowGo.activeSelf != show) row.rowGo.SetActive(show);
            }
            if (_quickRegionsContent != null) _quickRegionsContent.anchoredPosition = Vector2.zero;
        }

        private void ShowMapOverview()
        {
            GameFeelAudio.PlayUiClick();
            if (!_mapProHasRoute || _mapProRouteScratch.Count<2)
            {
                _targetMapZoom=MapMinZoom;
                _targetMapCenterWorld=ClampCenterForZoom(Vector2.zero,MapMinZoom);
                return;
            }
            var bounds = new Bounds(_mapProRouteScratch[0],Vector3.zero);
            foreach(var point in _mapProRouteScratch) bounds.Encapsulate(point);
            var size=VisibleSize(1);
            // Keep both endpoints clear of the zoom controls and bottom toolbar.
            float zoom = Mathf.Min(.66f*size.x/Mathf.Max(1,bounds.size.x),
                                   .69f*size.y/Mathf.Max(1,bounds.size.z));
            _targetMapZoom=Mathf.Clamp(zoom,MapMinZoom,MapMaxZoom);
            var span=VisibleSize(_targetMapZoom);
            _targetMapCenterWorld=ClampCenterForZoom(new Vector2(bounds.center.x+span.x*.06f,
                                                                  bounds.center.z-span.y*.05f),_targetMapZoom);
        }

        private void SortDestinations()
        {
            if (!_quickRegionsContent || !PlayerModeController.Instance) return;
            var origin = PlayerModeController.Instance.ActiveWorldPosition;
            origin.y = .2f;
            _quickRegionRows.Sort((a,b) => (a.pos-origin).sqrMagnitude.CompareTo((b.pos-origin).sqrMagnitude));
            for (int i=0; i<_quickRegionRows.Count; i++)
                _quickRegionRows[i].nameLbl.transform.parent.SetSiblingIndex(i);
            _quickRegionsContent.anchoredPosition=Vector2.zero;
            _nextQuickDirRefresh=0;
        }

        private void RecenterMapOnPlayer(float zoom, bool instant)
        {
            Vector3 p = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            _targetMapZoom = Mathf.Clamp(zoom, MapMinZoom, MapMaxZoom);
            _targetMapCenterWorld = ClampCenterForZoom(new Vector2(p.x, p.z), _targetMapZoom);
            if (instant)
            {
                _mapZoom = _targetMapZoom;
                _mapCenterWorld = _targetMapCenterWorld;
                ApplyMapUvRect();
            }
        }

        private void FocusMapOnWorldPoint(Vector3 worldPos, float zoom)
        {
            _targetMapZoom = Mathf.Clamp(Mathf.Max(_targetMapZoom, zoom), MapMinZoom, MapMaxZoom);
            _targetMapCenterWorld = ClampCenterForZoom(new Vector2(worldPos.x, worldPos.z), _targetMapZoom);
        }

        private void AdjustMapZoom(float delta)
        {
            _targetMapZoom = Mathf.Clamp(_targetMapZoom + delta, MapMinZoom, MapMaxZoom);
            _targetMapCenterWorld = ClampCenterForZoom(_targetMapCenterWorld, _targetMapZoom);
        }

        private Vector2 ClampCenterForZoom(Vector2 center, float zoom)
        {
            Vector2 half = VisibleSize(zoom)*.5f;
            return new Vector2(
                Mathf.Clamp(center.x, OurWorldCartographicMap.WorldMinX+half.x, OurWorldCartographicMap.WorldMaxX-half.x),
                Mathf.Clamp(center.y, OurWorldCartographicMap.WorldMinZ+half.y, OurWorldCartographicMap.WorldMaxZ-half.y));
        }

        // Keep a metre the same size on both axes, including during a resize or animated zoom.
        private Vector2 VisibleSize(float zoom)
        {
            var size = mapViewportRect.rect.size;
            if (size.x < 1 || size.y < 1) size = Vector2.one;
            return size * (OurWorldCartographicMap.WorldSpan / (Mathf.Max(size.x,size.y)*Mathf.Max(1,zoom)));
        }

        private float CurrentVisibleWorldSpan => VisibleSize(_mapZoom).x;

        private void ApplyMapUvRect()
        {
            if (townMapRawImage == null) return;
            Vector2 span = VisibleSize(_mapZoom);
            Vector2 uv = span / OurWorldCartographicMap.WorldSpan;
            Vector2 centre = OurWorldCartographicMap.WorldToNormalizedUv(new Vector3(_mapCenterWorld.x,0,_mapCenterWorld.y));
            var window = new Rect(centre - uv*.5f, uv);
            if (townMapRawImage.uvRect != window) townMapRawImage.uvRect = window;
            int metres = Mathf.RoundToInt(span.x);
            if (_mapZoomBadgeLabel != null && metres != _lastScale)
            {
                _lastScale = metres;
                _mapZoomBadgeLabel.text = $"{_mapZoom:0.0}×   /   {metres} m";
            }
        }

        private void HandleMapPointerDown(PointerEventData data)
        {
            if (data == null) return;
            if (_isDraggingMap && data.pointerId != _dragPointer)
            {
                if (_secondPointer.HasValue) return;
                _secondPointer = data.pointerId;
                _secondPosition = data.position;
                _dragAccumPx = float.PositiveInfinity;
                return;
            }
            _dragPointer = data.pointerId;
            _secondPointer = null;
            _isDraggingMap = true;
            _dragStartScreenPos = data.position;
            _dragLastScreenPos = data.position;
            _dragAccumPx = 0f;
        }

        private void HandleMapDrag(PointerEventData data)
        {
            if (!_isDraggingMap || data == null || mapViewportRect == null) return;
            if (_secondPointer.HasValue)
            {
                Vector2 previous = (_dragLastScreenPos+_secondPosition)*.5f;
                float distance = Vector2.Distance(_dragLastScreenPos,_secondPosition);
                if (data.pointerId==_dragPointer) _dragLastScreenPos=data.position;
                else if (data.pointerId==_secondPointer) _secondPosition=data.position;
                else return;
                Vector2 current = (_dragLastScreenPos+_secondPosition)*.5f;
                if (distance < 4f ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewportRect,previous,data.pressEventCamera,out var before) ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewportRect,current,data.pressEventCamera,out var after)) return;
                // Keep the same map point between the fingers as the gesture moves.
                float width = Mathf.Max(1,mapViewportRect.rect.width);
                Vector2 point = _mapCenterWorld + before*(CurrentVisibleWorldSpan/width);
                float scale = Vector2.Distance(_dragLastScreenPos,_secondPosition)/distance;
                _targetMapZoom = _mapZoom = Mathf.Clamp(_mapZoom*scale,MapMinZoom,MapMaxZoom);
                _targetMapCenterWorld = _mapCenterWorld = ClampCenterForZoom(point-after*(CurrentVisibleWorldSpan/width),_mapZoom);
                ApplyMapUvRect();
                return;
            }
            if (data.pointerId != _dragPointer) return;
            Vector2 deltaScreen = data.position - _dragLastScreenPos;
            _dragLastScreenPos = data.position;
            _dragAccumPx += deltaScreen.magnitude;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewportRect, data.position, data.pressEventCamera, out Vector2 curLocal) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewportRect, data.position - deltaScreen, data.pressEventCamera, out Vector2 prevLocal))
            {
                Vector2 localDelta = curLocal - prevLocal;
                Rect r = mapViewportRect.rect;
                if (r.width > 1f && r.height > 1f)
                {
                    Vector2 visibleSpan = VisibleSize(_mapZoom);
                    float wxDelta = -(localDelta.x / r.width) * visibleSpan.x;
                    float wzDelta = -(localDelta.y / r.height) * visibleSpan.y;
                    _mapCenterWorld = ClampCenterForZoom(_mapCenterWorld + new Vector2(wxDelta, wzDelta), _mapZoom);
                    _targetMapCenterWorld = _mapCenterWorld;
                    ApplyMapUvRect();
                }
            }
        }

        private void HandleMapPointerUp(PointerEventData data)
        {
            if (!_isDraggingMap || data==null || (data.pointerId!=_dragPointer && data.pointerId!=_secondPointer)) return;
            if (_secondPointer.HasValue)
            {
                if (data.pointerId==_dragPointer)
                {
                    _dragPointer=_secondPointer.Value;
                    _dragLastScreenPos=_secondPosition;
                }
                _secondPointer=null;
                return;
            }
            _isDraggingMap = false;

            // Treat short release (< 10 px movement) as a crisp Tap-to-Pin GPS Waypoint!
            if (data != null && _dragAccumPx < 10f && Vector2.Distance(data.position, _dragStartScreenPos) < 12f)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(mapViewportRect, data.position, data.pressEventCamera, out Vector2 local))
                {
                    Rect r = mapViewportRect.rect;
                    if (r.width > 1f && r.height > 1f)
                    {
                        float nx = Mathf.Clamp01((local.x - r.xMin) / r.width);
                        float ny = Mathf.Clamp01((local.y - r.yMin) / r.height);
                        Vector2 span = VisibleSize(_mapZoom);
                        float wx = _mapCenterWorld.x + (nx - 0.5f) * span.x;
                        float wz = _mapCenterWorld.y + (ny - 0.5f) * span.y;
                        GameFeelAudio.PlayUiClick();
                        SetCustomWaypoint(new Vector3(wx, 0.2f, wz));
                    }
                }
            }
        }

        private void HandleMapScroll(PointerEventData data)
        {
            if (data == null) return;
            float scrollY = data.scrollDelta.y;
            if (Mathf.Abs(scrollY) < 0.01f) return;
            AdjustMapZoom(scrollY > 0f ? 0.35f : -0.35f);
        }

        private Vector2 WorldToMapProViewportAnchored(Vector3 worldPos)
        {
            if (mapViewportRect == null) return Vector2.zero;
            Rect r = mapViewportRect.rect;
            Vector2 span = VisibleSize(_mapZoom);
            return new Vector2((worldPos.x-_mapCenterWorld.x)*r.width/span.x,
                               (worldPos.z-_mapCenterWorld.y)*r.height/span.y);
        }

        private void TickMapProFrame()
        {
            if (!_mapProBuilt) return;

            if (!_isDraggingMap)
            {
                float k = 1f - Mathf.Exp(-11f * Time.unscaledDeltaTime);
                _mapZoom = Mathf.Lerp(_mapZoom, _targetMapZoom, k);
                _mapCenterWorld = ClampCenterForZoom(Vector2.Lerp(_mapCenterWorld, _targetMapCenterWorld, k), _mapZoom);
            }
            ApplyMapUvRect();
            UpdateMapProGpsRoute();
            UpdateMapLiveBusPin();
            UpdateMapGangZones();
            UpdateSidebarLiveInfo();
        }

        private void UpdateMapGangZones()
        {
            if (_mapGangZoneOverlays.Count == 0 || mapViewportRect == null) return;
            float pxPerMeter = mapViewportRect.rect.width / Mathf.Max(10f, CurrentVisibleWorldSpan);
            float diaPx = Mathf.Clamp(64f * pxPerMeter, 28f, 180f);
            NeighborhoodGangTurfManager gangMgr = NeighborhoodGangTurfManager.Instance;
            for (int i = 0; i < _mapGangZoneOverlays.Count; i++)
            {
                var entry = _mapGangZoneOverlays[i];
                if (entry.rt == null || entry.img == null) continue;
                var turf = NeighborhoodGangTurfManager.Turfs[entry.turfIdx];
                // Keep rival gang zones hidden on the map (no colored spoiler circles!) — only show once
                // captured by the player or during an active Turf War right there.
                bool showZone = NeighborhoodGangTurfManager.IsTurfCaptured(turf.Id) ||
                                (gangMgr != null && gangMgr.IsTurfWarActive && gangMgr.ActiveWarTurfIndex == entry.turfIdx);
                if (entry.rt.gameObject.activeSelf != showZone) entry.rt.gameObject.SetActive(showZone);
                if (!showZone) continue;

                entry.rt.anchoredPosition = WorldToMapProViewportAnchored(turf.Center);
                entry.rt.sizeDelta = new Vector2(diaPx, diaPx);
                Color gc = NeighborhoodGangTurfManager.GetTurfDisplayColor(entry.turfIdx);
                entry.img.color = new Color(gc.r, gc.g, gc.b, 0.24f);
            }
        }

        private void UpdateMapLiveBusPin()
        {
            if (_mapLiveBusPin == null) return;
            IslandBusSystem bus = IslandBusSystem.Instance;
            bool active = bus != null;
            if (_mapLiveBusPin.gameObject.activeSelf != active) _mapLiveBusPin.gameObject.SetActive(active);
            if (active)
            {
                _mapLiveBusPin.anchoredPosition = WorldToMapProViewportAnchored(bus.BusWorldPosition);
            }
        }

        private void UpdateMapProGpsRoute()
        {
            if (_mapProGpsSegments == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || !ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out Vector3 targetPos, out bool isAccent))
            {
                _mapProHasRoute = false;
                for (int i = 0; i < _mapProGpsSegments.Length; i++)
                {
                    if (_mapProGpsSegments[i].gameObject.activeSelf) { _mapProGpsSegments[i].gameObject.SetActive(false); _mapProGpsEdges[i].gameObject.SetActive(false); }
                }
                return;
            }

            Vector3 playerPos = mode.ActiveWorldPosition;
            if (!_mapProHasRoute ||
                (playerPos - _mapProLastFrom).sqrMagnitude > 16f ||
                (targetPos - _mapProLastTo).sqrMagnitude > 2f)
            {
                _mapProLastFrom = playerPos;
                _mapProLastTo = targetPos;
                MapGpsRouter.ComputeRoute(playerPos, targetPos, _mapProRouteScratch);
                _mapProHasRoute = true;
            }

            Color lineCol = isAccent
                ? new Color(.14f, .50f, .98f)
                : new Color(1f, .58f, .10f);

            int used = 0;
            for (int i = 0; i < _mapProRouteScratch.Count - 1 && used < _mapProGpsSegments.Length; i++)
            {
                Vector3 wpA = i == 0 ? playerPos : _mapProRouteScratch[i];
                Vector3 wpB = _mapProRouteScratch[i + 1];
                Vector2 a = WorldToMapProViewportAnchored(wpA);
                Vector2 b = WorldToMapProViewportAnchored(wpB);
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1.5f) continue;

                Image edge = _mapProGpsEdges[used], seg = _mapProGpsSegments[used++];
                if (!seg.gameObject.activeSelf) { seg.gameObject.SetActive(true); edge.gameObject.SetActive(true); }
                seg.color = lineCol;
                RectTransform rt = seg.rectTransform;
                rt.anchoredPosition = (a + b) * 0.5f;
                float thick = Mathf.Lerp(8f, 13f, (_mapZoom - 1f) / (MapMaxZoom - 1f));
                rt.sizeDelta = new Vector2(len + thick, thick);
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                edge.color = new Color(.04f, .12f, .20f);
                edge.rectTransform.anchoredPosition = rt.anchoredPosition;
                edge.rectTransform.sizeDelta = rt.sizeDelta + new Vector2(5f, 5f);
                edge.rectTransform.localRotation = rt.localRotation;
            }

            for (int i = used; i < _mapProGpsSegments.Length; i++)
            {
                if (_mapProGpsSegments[i].gameObject.activeSelf) { _mapProGpsSegments[i].gameObject.SetActive(false); _mapProGpsEdges[i].gameObject.SetActive(false); }
            }
        }

        private const string ServicePinName = "Oto Servis";

        /// <summary>The auto service must stay findable: its label moves a row up or down instead of hiding behind a neighbour.</summary>
        private bool NudgeIntoFreeSpace(RectTransform rt, ref Rect box, Rect view)
        {
            for (int step = 1; step <= 4; step++)
            {
                float dy = (step + 1) / 2 * 16f * (step % 2 == 1 ? 1f : -1f);
                Rect moved = new Rect(box.x, box.y + dy, box.width, box.height);
                if (!view.Contains(moved.min) || !view.Contains(moved.max)) continue;
                bool free = true;
                for (int n = 0; free && n < _labelBounds.Count; n++) if (moved.Overlaps(_labelBounds[n])) free = false;
                if (!free) continue;
                rt.anchoredPosition += new Vector2(0f, dy); box = moved; return true;
            }
            return false;
        }

        private void UpdateMapProDecluttering()
        {
            Rect view = mapViewportRect.rect;
            _labelBounds.Clear();
            void Reserve(RectTransform item)
            {
                if (item == null || !item.gameObject.activeSelf) return;
                var size = item.rect.size + new Vector2(12,10);
                _labelBounds.Add(new Rect(item.anchoredPosition-Vector2.Scale(size,item.pivot),size));
            }
            Reserve(mapPlayerArrow);
            Reserve(mapWaypointMarker);
            Reserve(_mapChainMissionPin);
            Reserve(_mapLiveBusPin);
            _labelBounds.Add(new Rect(view.xMax-100,view.yMin,100,366));
            _labelBounds.Add(new Rect(view.xMin,view.yMin,310,70));
            bool Free(Rect box)
            {
                if (!view.Contains(box.min) || !view.Contains(box.max)) return false;
                for (int n = 0; n < _labelBounds.Count; n++) if (box.Overlaps(_labelBounds[n])) return false;
                return true;
            }
            bool filtering = _mapCategoryFilter >= 0;
            for (int i=0;i<_mapLandmarkPins.Count;i++)
            {
                var rt = _mapLandmarkPins[i].rt;
                if (!rt) continue;
                if (filtering && i < _landmarkCategories.Count && (int)_landmarkCategories[i] != _mapCategoryFilter)
                {
                    if (rt.gameObject.activeSelf) rt.gameObject.SetActive(false);
                    continue;
                }
                Vector2 size = rt.rect.size + new Vector2(6,6);
                var box = new Rect(rt.anchoredPosition-size*.5f,size);
                bool visible = Free(box) && (filtering || _mapZoom>=1.8f || !ZoomDetailOnlyLandmarkIndices.Contains(i));
                if (!visible && !filtering && _mapLandmarkPins[i].tr == ServicePinName) visible = NudgeIntoFreeSpace(rt, ref box, view);
                if (visible) _labelBounds.Add(box);
                if (rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
            }
            // Names come second: a name never pushes a pin away, it only appears where there is room for it.
            for (int i=0;i<_mapLandmarkPins.Count;i++)
            {
                var pin = _mapLandmarkPins[i];
                if (!pin.rt || !pin.rt.gameObject.activeSelf || pin.lbl == null) continue;
                var tag = (RectTransform)pin.lbl.transform.parent;
                var box = new Rect(pin.rt.anchoredPosition.x-tag.rect.width*.5f-3f, pin.rt.anchoredPosition.y-pin.rt.rect.height*.5f-tag.rect.height-2f, tag.rect.width+6f, tag.rect.height-2f);
                bool show = Free(box);
                if (show) _labelBounds.Add(box);
                if (tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
            }
            if (!_activityPinsVisible) return;
            foreach (var pin in _activityPins)
            {
                if (!pin.rt) continue;
                if (filtering && (int)WorldGuideDirectory.MapActivityCategory(pin.spot.Category, pin.spot.Id) != _mapCategoryFilter)
                {
                    if (pin.rt.gameObject.activeSelf) pin.rt.gameObject.SetActive(false);
                    continue;
                }
                var box = new Rect(pin.rt.anchoredPosition-new Vector2(18,18), new Vector2(36,36));
                bool visible = view.Contains(box.min) && view.Contains(box.max);
                if (!filtering && _mapZoom < 2.2f) visible = false; // money pins belong to the close view unless filtered
                for(int n=0;visible && n<_labelBounds.Count;n++)
                    if(box.Overlaps(_labelBounds[n])) visible=false;
                if(visible) _labelBounds.Add(box);
                if(pin.rt.gameObject.activeSelf!=visible) pin.rt.gameObject.SetActive(visible);
            }
        }

        private void UpdateSidebarLiveInfo()
        {
            if (Time.unscaledTime < _nextQuickDirRefresh) return;
            _nextQuickDirRefresh = Time.unscaledTime + 0.35f;

            bool en = LocalizationService.IsEnglish;
            Vector3 playerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;

            if (_mapLiveStatusText != null)
            {
                if (_overviewLabel) _overviewLabel.text = _mapProHasRoute ? (en?"Full route":"Tüm rota") : (en?"Whole city":"Tüm şehir");
                if (_directoryHeading)
                {
                    _directoryHeading.text = _mapCategoryFilter < 0
                        ? (en ? "PLACES" : "YERLER")
                        : WorldGuideDirectory.CategoryName((GuideCategory)_mapCategoryFilter).ToUpperInvariant();
                }
                RefreshMapFilterChipStyles();
                if (_serviceLabel) _serviceLabel.text = en ? "Repair" : "Servis";
                if (_carsToggleLabel)
                {
                    _carsToggleLabel.text = en ? "Cars" : "Araçlar";
                    _carsToggleLabel.color = _showCarsOnMap ? OurWorldUiKit.AccentSky : OurWorldUiKit.TextSecondary;
                }
                if (!_mapStreet) _mapStreet=FindFirstObjectByType<StreetNameTracker>();
                var tracker=_mapStreet;
                string street = tracker != null && !string.IsNullOrWhiteSpace(tracker.CurrentStreetName)
                    ? tracker.CurrentStreetName
                    : (WorldGuideDirectory.TryGetDistrictAt(playerPos, out WorldDistrictDef curDist) ? curDist.Name : (en ? "Kuzeyyaka Island" : "Kuzeyyaka Adası"));

                string line1 = street;
                string line2;
                string summaryLine = string.Empty;
                if (ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out Vector3 targetPos, out bool isCustom))
                {
                    float dist = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(targetPos.x, 0f, targetPos.z));
                    string distStr = WorldGuideDirectory.FormatDistance(dist);
                    string tName = !string.IsNullOrEmpty(_customWaypointLabel) && HasCustomWaypoint
                        ? _customWaypointLabel
                        : (isCustom ? (en ? "Custom Pin" : "İşaretli Hedef") : (en ? "Active Mission" : "Aktif Görev"));
                    line2 = $"{UiArt.Clean(tName)} · <color=#30D9C8>{distStr}</color>";

                    if (!string.IsNullOrEmpty(_selectedPlaceSummary))
                    {
                        summaryLine = _selectedPlaceSummary;
                    }
                    else if (WorldGuideDirectory.TryFindNearestByPosition(targetPos, 42f, out GuidePlace matchedPlace))
                    {
                        summaryLine = matchedPlace.Summary;
                    }
                    else
                    {
                        summaryLine = en ? "Follow the glowing GPS line and 3D beacon." : "Parlayan GPS çizgisini ve 3B ışık sütununu takip et.";
                    }
                }
                else
                {
                    line2 = en ? "Pick a category or tap any pin" : "Kategori seç veya bir ikona dokun";
                    summaryLine = en ? "Tap a pin to see what you can do there." : "Ne yapabileceğini görmek için bir yere dokun.";
                }
                _mapLiveStatusText.text = $"<color=#8FB4C8>{line1}</color>\n{line2}";
                if (_mapPlaceSummaryText != null) _mapPlaceSummaryText.text = summaryLine;
                if (_mapCardRouteLabel != null)
                {
                    _mapCardRouteLabel.text = HasCustomWaypoint
                        ? (en ? "Follow GPS" : "Rotayı İzle")
                        : (en ? "Open Guide" : "Rehberi Aç");
                }
                if (_mapCardGoLabel != null) _mapCardGoLabel.text = en ? "Go Now" : "Hızlı Git";
                if (_mapCardGoBtn != null) _mapCardGoBtn.interactable = HasCustomWaypoint;
                int look = -1;
                if (HasCustomWaypoint) for (int i = 0; i < _mapLandmarkPins.Count; i++) if ((_mapLandmarkPins[i].pos - CustomWaypointPosition).sqrMagnitude < 1f) { look = i; break; }
                if (look != _targetLook)
                {
                    _targetLook = look;
                    _targetPhoto.sprite = look >= 0 ? UiArt.Photo(LandmarkLooks[look].photo) : null;
                    _targetPhoto.enabled = _targetPhoto.sprite != null;
                    _targetIcon.sprite = OurWorldItemIcons.Get(look >= 0 ? LandmarkLooks[look].icon : HasCustomWaypoint ? OurWorldIconId.UiPin : OurWorldIconId.UiStory);
                    _targetIcon.enabled = !_targetPhoto.enabled;
                }
            }

            for (int i = 0; i < _quickRegionRows.Count; i++)
            {
                var row = _quickRegionRows[i];
                bool selected = HasCustomWaypoint && (row.pos-CustomWaypointPosition).sqrMagnitude<1;
                row.nameLbl.color = selected ? OurWorldUiKit.AccentTeal : OurWorldUiKit.TextPrimary;
                if (row.nameLbl != null) row.nameLbl.text = en ? row.en : row.tr;
                if (row.distLbl != null)
                {
                    float d = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(row.pos.x, 0f, row.pos.z));
                    row.distLbl.text = d >= 1000f ? $"{d / 1000f:0.0} km" : $"{Mathf.RoundToInt(d)} m";
                }
            }
        }
    }
}
