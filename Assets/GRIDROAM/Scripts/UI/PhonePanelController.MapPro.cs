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
    /// - Full 760m x 760m dark-slate Sultanbeyli cartographic map (all 7 districts, Lake, Farm, Arena, M5 Metro).
    /// - Smooth Zoom (1.0x - 3.6x via +, -, scroll wheel) + Drag Pan + Tap-to-Pin accuracy at any zoom level.
    /// - Road-snapped glowing GPS route polyline from Player -> Active Mission / Custom Waypoint.
    /// - Smart zoom-based pin decluttering + floating Recenter ('Konumum') &amp; layer toggles.
    /// - Scrollable "Hızlı Bölgeler" Quick-Jump Directory in the right sidebar with live distances.
    /// </summary>
    public partial class PhonePanelController
    {
        private const float MapMinZoom = 1.0f;
        private const float MapMaxZoom = 3.6f;

        private float _mapZoom = 1.25f;
        private float _targetMapZoom = 1.25f;
        private Vector2 _mapCenterWorld = Vector2.zero;
        private Vector2 _targetMapCenterWorld = Vector2.zero;
        private bool _isDraggingMap;
        private Vector2 _dragStartScreenPos;
        private Vector2 _dragLastScreenPos;
        private float _dragAccumPx;
        private string _customWaypointLabel = string.Empty;

        private Image[] _mapProGpsSegments;
        private readonly List<Vector3> _mapProRouteScratch = new List<Vector3>(24);
        private Vector3 _mapProLastFrom;
        private Vector3 _mapProLastTo;
        private bool _mapProHasRoute;

        private Text _mapZoomBadgeLabel;
        private Text _mapLiveStatusText;
        private RectTransform _quickRegionsContent;
        private readonly List<(Text distLbl, Text nameLbl, string tr, string en, Vector3 pos)> _quickRegionRows
            = new List<(Text, Text, string, string, Vector3)>();
        private float _nextQuickDirRefresh;
        private bool _mapProBuilt;
        private bool _showCarsOnMap = true;
        private Text _carsToggleLabel;
        private RectTransform _mapLiveBusPin;
        private readonly List<(RectTransform rt, Image img, int turfIdx)> _mapGangZoneOverlays = new List<(RectTransform, Image, int)>();

        // Dense inner-center landmarks only appear when zoomed in >= 1.35x (all 16 always accessible in sidebar!)
        private static readonly HashSet<int> ZoomDetailOnlyLandmarkIndices = new HashSet<int> { 1, 4, 5, 6, 8 };

        /// <summary>Opens the Phone directly to the Map tab and centers on the player's current location.</summary>
        public void OpenToMapAndRecenter()
        {
            if (!IsOpen) Open();
            SelectTab(0);
            RecenterMapOnPlayer(zoom: 1.75f, instant: true);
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
            for (int i = 0; i < _mapProGpsSegments.Length; i++)
            {
                GameObject segGo = new GameObject($"MapPro_GpsSeg_{i}", typeof(RectTransform), typeof(Image));
                segGo.transform.SetParent(mapViewportRect, false);
                segGo.transform.SetSiblingIndex(0);
                RectTransform srt = (RectTransform)segGo.transform;
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(12f, 5.5f);
                Image img = segGo.GetComponent<Image>();
                img.raycastTarget = false;
                img.color = OurWorldUiKit.AccentTeal;
                segGo.SetActive(false);
                _mapProGpsSegments[i] = img;
            }

            // 5. Polish existing landmark pins into readable, tappable mobile pills
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                var pin = _mapLandmarkPins[i];
                if (pin.rt != null)
                {
                    pin.rt.sizeDelta = new Vector2(104f, 26f);
                }
                if (pin.lbl != null)
                {
                    pin.lbl.fontSize = 13;
                    pin.lbl.fontStyle = FontStyle.Bold;
                }
            }

            // 6. Polish player arrow on the full map so it stands out sharply
            if (mapPlayerArrow != null)
            {
                mapPlayerArrow.sizeDelta = new Vector2(26f, 26f);
                Image pBg = mapPlayerArrow.GetComponent<Image>();
                if (pBg != null) pBg.color = new Color(0.05f, 0.09f, 0.14f, 0.96f);
                Text glyph = mapPlayerArrow.GetComponentInChildren<Text>(true);
                if (glyph != null)
                {
                    glyph.color = new Color(0.34f, 0.96f, 0.90f, 1f);
                    glyph.fontSize = 17;
                }
                mapPlayerArrow.SetAsLastSibling();
            }

            // 7. Floating Zoom (+ / - / Recenter / Cars toggle) controls on the map frame
            BuildMapFloatingControls();

            // 7b. Live moving Istanbul İETT 131S Bus pin on the Full-Screen Map
            Button busBtn = OurWorldUiKit.CreatePillButton(
                "MapPro_LiveIettBusPin", mapViewportRect, "🚌 131S", 11,
                new Color(0.98f, 0.78f, 0.10f, 0.98f), new Color(0.06f, 0.08f, 0.12f, 1f), Color.black, out Text busLbl, () =>
                {
                    if (IstanbulBusSystem.Instance != null)
                    {
                        Vector3 bp = IstanbulBusSystem.Instance.BusWorldPosition;
                        SetCustomWaypoint(bp, LocalizationService.IsEnglish ? "131S İETT Bus" : "131S İETT Otobüsü");
                        FocusMapOnWorldPoint(bp, zoom: 2.1f);
                        GameFeelAudio.PlayUiClick();
                    }
                });
            _mapLiveBusPin = (RectTransform)busBtn.transform;
            _mapLiveBusPin.anchorMin = _mapLiveBusPin.anchorMax = _mapLiveBusPin.pivot = new Vector2(0.5f, 0.5f);
            _mapLiveBusPin.sizeDelta = new Vector2(68f, 22f);
            busLbl.rectTransform.offsetMin = new Vector2(4f, 0f);
            busLbl.rectTransform.offsetMax = new Vector2(-4f, 0f);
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
            RecenterMapOnPlayer(zoom: 1.35f, instant: true);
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
            zrt.sizeDelta = new Vector2(58f, 306f);
            VerticalLayoutGroup vlg = zoomStack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = vlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_ZoomIn", zoomStack.transform, "+", 26,
                new Color(0.06f, 0.09f, 0.14f, 0.94f), OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    AdjustMapZoom(0.45f);
                });

            OurWorldUiKit.CreatePillButton("Btn_ZoomOut", zoomStack.transform, "−", 26,
                new Color(0.06f, 0.09f, 0.14f, 0.94f), OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    AdjustMapZoom(-0.45f);
                });

            OurWorldUiKit.CreatePillButton("Btn_RecenterPlayer", zoomStack.transform, "◎", 24,
                new Color(0.08f, 0.24f, 0.26f, 0.96f), OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentTeal, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    RecenterMapOnPlayer(zoom: 1.85f, instant: false);
                });

            // One tap: GPS route to the nearest place that repairs the car (garage / ATM / car wash)
            OurWorldUiKit.CreatePillButton("Btn_NearestRepair", zoomStack.transform, "🔧", 22,
                new Color(0.26f, 0.14f, 0.04f, 0.96f), new Color(0.98f, 0.62f, 0.24f), new Color(0.98f, 0.62f, 0.24f), out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    if (RepairServiceLocator.Instance != null && RepairServiceLocator.Instance.RouteToNearest())
                    {
                        PlayerModeController m = PlayerModeController.Instance;
                        if (m != null && RepairServiceLocator.Instance.TryGetNearest(m.ActiveWorldPosition, out var spot))
                            FocusMapOnWorldPoint(spot.Position, zoom: 2.0f);
                    }
                });

            OurWorldUiKit.CreatePillButton("Btn_ToggleCars", zoomStack.transform, "🚗", 20,
                new Color(0.06f, 0.09f, 0.14f, 0.94f), OurWorldUiKit.AccentSky, OurWorldUiKit.BorderSubtle, out _carsToggleLabel, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    _showCarsOnMap = !_showCarsOnMap;
                    if (_carsToggleLabel != null)
                    {
                        _carsToggleLabel.color = _showCarsOnMap ? OurWorldUiKit.AccentSky : OurWorldUiKit.TextMuted;
                    }
                    UpdateMapMarkers();
                });

            // Bottom-Left Zoom & Scale indicator badge (non-interactive, 100% clear of MapTravelValetBar!)
            GameObject scalePill = new GameObject("MapPro_ScaleBadge", typeof(RectTransform), typeof(Image));
            scalePill.transform.SetParent(frameParent, false);
            RectTransform srt = (RectTransform)scalePill.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(14f, 14f);
            srt.sizeDelta = new Vector2(214f, 34f);
            Image sImg = scalePill.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(sImg, OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.90f));
            sImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(scalePill.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.BorderSubtle);
            _mapZoomBadgeLabel = OurWorldUiKit.CreateStretchText("Label", scalePill.transform, "1.3x · Sultanbeyli", 14,
                FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);
            _mapZoomBadgeLabel.raycastTarget = false;
        }

        private void BuildSidebarQuickDirectory()
        {
            Transform sidebar = mapLegendText != null ? mapLegendText.transform.parent : null;
            if (sidebar == null) return;

            // Tighten top hint & legend so the right sidebar cleanly houses Live Status + Quick Districts Directory!
            if (mapHintLabel != null)
            {
                RectTransform hrt = mapHintLabel.rectTransform;
                hrt.anchoredPosition = new Vector2(20f, -14f);
                hrt.sizeDelta = new Vector2(430f, 36f);
                mapHintLabel.fontSize = 15;
            }

            // Live Player Location & Active Target Status Card
            GameObject statusCard = new GameObject("MapPro_LiveStatusCard", typeof(RectTransform), typeof(Image));
            statusCard.transform.SetParent(sidebar, false);
            RectTransform stRt = (RectTransform)statusCard.transform;
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -54f);
            stRt.sizeDelta = new Vector2(434f, 64f);
            OurWorldUiKit.ApplyRounded(statusCard.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.07f, 0.11f, 0.16f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(statusCard.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.24f, 0.82f, 0.76f, 0.35f));

            _mapLiveStatusText = OurWorldUiKit.CreateStretchText("Text", statusCard.transform, "", 14,
                FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _mapLiveStatusText.rectTransform.offsetMin = new Vector2(14f, 6f);
            _mapLiveStatusText.rectTransform.offsetMax = new Vector2(-14f, -6f);
            _mapLiveStatusText.lineSpacing = 1.25f;

            // Compact Legend right below Status Card
            if (mapLegendText != null)
            {
                RectTransform lrt = mapLegendText.rectTransform;
                lrt.anchoredPosition = new Vector2(20f, -124f);
                lrt.sizeDelta = new Vector2(430f, 44f);
                mapLegendText.fontSize = 13;
                mapLegendText.lineSpacing = 1.2f;
                mapLegendText.color = OurWorldUiKit.TextSecondary;
            }

            // Section label for Quick Regions
            Text dirHeader = OurWorldUiKit.CreateText("MapPro_DirHeader", sidebar, "HIZLI BÖLGELER & MAHALLELER", 13,
                FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform dhrt = dirHeader.rectTransform;
            dhrt.anchorMin = dhrt.anchorMax = new Vector2(0f, 1f);
            dhrt.pivot = new Vector2(0f, 1f);
            dhrt.anchoredPosition = new Vector2(20f, -174f);
            dhrt.sizeDelta = new Vector2(430f, 22f);

            // Scrollable Quick Directory List between y=-200 from top and y=98 from bottom (above Btn_ClearWaypoint!)
            GameObject scrollGo = new GameObject("MapPro_QuickDirScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(sidebar, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(16f, 96f);
            scRt.offsetMax = new Vector2(-16f, -198f);
            scrollGo.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.10f, 0.55f);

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

            // Populate rows matching all 16 Sultanbeyli landmarks
            _quickRegionRows.Clear();
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                var lm = _mapLandmarkPins[i];
                Color accentCol = lm.lbl != null ? lm.lbl.color : OurWorldUiKit.AccentTeal;
                Vector3 targetPos = lm.pos;
                string trName = lm.tr;
                string enName = lm.en;

                GameObject row = new GameObject($"QuickRegionRow_{i}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                row.transform.SetParent(_quickRegionsContent, false);
                OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.09f, 0.13f, 0.19f, 0.90f));
                row.GetComponent<LayoutElement>().preferredHeight = 50f;

                Button rowBtn = row.GetComponent<Button>();
                rowBtn.onClick.AddListener(() =>
                {
                    GameFeelAudio.PlayUiClick();
                    string chosen = LocalizationService.IsEnglish ? enName : trName;
                    SetCustomWaypoint(targetPos, chosen);
                    FocusMapOnWorldPoint(targetPos, zoom: 2.0f);
                });

                // Color dot
                GameObject dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                dot.transform.SetParent(row.transform, false);
                RectTransform drt = (RectTransform)dot.transform;
                drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
                drt.pivot = new Vector2(0.5f, 0.5f);
                drt.anchoredPosition = new Vector2(18f, 0f);
                drt.sizeDelta = new Vector2(11f, 11f);
                Image dImg = dot.GetComponent<Image>();
                if (OurWorldUiKit.CircleSprite != null) dImg.sprite = OurWorldUiKit.CircleSprite;
                dImg.color = accentCol;
                dImg.raycastTarget = false;

                // Region Name
                Text nLbl = OurWorldUiKit.CreateText("Name", row.transform, trName, 15, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                nLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                nLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                nLbl.rectTransform.offsetMin = new Vector2(34f, 0f);
                nLbl.rectTransform.offsetMax = new Vector2(-96f, 0f);
                nLbl.raycastTarget = false;

                // Distance Label
                Text distLbl = OurWorldUiKit.CreateText("Dist", row.transform, "— m", 14, FontStyle.Bold, accentCol, TextAnchor.MiddleRight);
                distLbl.rectTransform.anchorMin = new Vector2(1f, 0f);
                distLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                distLbl.rectTransform.offsetMin = new Vector2(-92f, 0f);
                distLbl.rectTransform.offsetMax = new Vector2(-12f, 0f);
                distLbl.raycastTarget = false;

                _quickRegionRows.Add((distLbl, nLbl, trName, enName, targetPos));
            }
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

        private static Vector2 ClampCenterForZoom(Vector2 center, float zoom)
        {
            float halfVisible = OurWorldCartographicMap.WorldSpan / Mathf.Max(1f, zoom) * 0.5f;
            float minX = OurWorldCartographicMap.WorldMinX + halfVisible;
            float maxX = OurWorldCartographicMap.WorldMaxX - halfVisible;
            float minZ = OurWorldCartographicMap.WorldMinZ + halfVisible;
            float maxZ = OurWorldCartographicMap.WorldMaxZ - halfVisible;
            if (minX > maxX) center.x = (OurWorldCartographicMap.WorldMinX + OurWorldCartographicMap.WorldMaxX) * 0.5f;
            else center.x = Mathf.Clamp(center.x, minX, maxX);
            if (minZ > maxZ) center.y = (OurWorldCartographicMap.WorldMinZ + OurWorldCartographicMap.WorldMaxZ) * 0.5f;
            else center.y = Mathf.Clamp(center.y, minZ, maxZ);
            return center;
        }

        private float CurrentVisibleWorldSpan => OurWorldCartographicMap.WorldSpan / Mathf.Max(1f, _mapZoom);

        private void ApplyMapUvRect()
        {
            if (townMapRawImage == null) return;
            float uvSpan = 1f / Mathf.Max(1f, _mapZoom);
            Vector2 centerUv = OurWorldCartographicMap.WorldToNormalizedUv(new Vector3(_mapCenterWorld.x, 0f, _mapCenterWorld.y));
            float u0 = Mathf.Clamp(centerUv.x - uvSpan * 0.5f, 0f, 1f - uvSpan);
            float v0 = Mathf.Clamp(centerUv.y - uvSpan * 0.5f, 0f, 1f - uvSpan);
            townMapRawImage.uvRect = new Rect(u0, v0, uvSpan, uvSpan);

            if (_mapZoomBadgeLabel != null)
            {
                bool en = LocalizationService.IsEnglish;
                _mapZoomBadgeLabel.text = en
                    ? $"{_mapZoom:0.0}x · Drag / Zoom"
                    : $"{_mapZoom:0.0}x · Sürükle / Yakınlaş";
            }
        }

        private void HandleMapPointerDown(PointerEventData data)
        {
            if (data == null) return;
            _isDraggingMap = true;
            _dragStartScreenPos = data.position;
            _dragLastScreenPos = data.position;
            _dragAccumPx = 0f;
        }

        private void HandleMapDrag(PointerEventData data)
        {
            if (!_isDraggingMap || data == null || mapViewportRect == null) return;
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
                    float visibleSpan = CurrentVisibleWorldSpan;
                    float wxDelta = -(localDelta.x / r.width) * visibleSpan;
                    float wzDelta = -(localDelta.y / r.height) * visibleSpan;
                    _mapCenterWorld = ClampCenterForZoom(_mapCenterWorld + new Vector2(wxDelta, wzDelta), _mapZoom);
                    _targetMapCenterWorld = _mapCenterWorld;
                    ApplyMapUvRect();
                }
            }
        }

        private void HandleMapPointerUp(PointerEventData data)
        {
            if (!_isDraggingMap) return;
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
                        float span = CurrentVisibleWorldSpan;
                        float wx = _mapCenterWorld.x + (nx - 0.5f) * span;
                        float wz = _mapCenterWorld.y + (ny - 0.5f) * span;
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
            float span = CurrentVisibleWorldSpan;
            float nx = (worldPos.x - (_mapCenterWorld.x - span * 0.5f)) / span;
            float ny = (worldPos.z - (_mapCenterWorld.y - span * 0.5f)) / span;
            return new Vector2((nx - 0.5f) * r.width, (ny - 0.5f) * r.height);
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
            UpdateMapProDecluttering();
            UpdateMapLiveBusPin();
            UpdateMapGangZones();
            UpdateSidebarLiveInfo();
        }

        private void UpdateMapGangZones()
        {
            if (_mapGangZoneOverlays.Count == 0 || mapViewportRect == null) return;
            float pxPerMeter = mapViewportRect.rect.width / Mathf.Max(10f, CurrentVisibleWorldSpan);
            float diaPx = Mathf.Clamp(64f * pxPerMeter, 28f, 180f);
            for (int i = 0; i < _mapGangZoneOverlays.Count; i++)
            {
                var entry = _mapGangZoneOverlays[i];
                if (entry.rt == null || entry.img == null) continue;
                var turf = NeighborhoodGangTurfManager.Turfs[entry.turfIdx];
                entry.rt.anchoredPosition = WorldToMapProViewportAnchored(turf.Center);
                entry.rt.sizeDelta = new Vector2(diaPx, diaPx);
                Color gc = NeighborhoodGangTurfManager.GetTurfDisplayColor(entry.turfIdx);
                entry.img.color = new Color(gc.r, gc.g, gc.b, 0.28f);
            }
        }

        private void UpdateMapLiveBusPin()
        {
            if (_mapLiveBusPin == null) return;
            IstanbulBusSystem bus = IstanbulBusSystem.Instance;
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
                    if (_mapProGpsSegments[i].gameObject.activeSelf) _mapProGpsSegments[i].gameObject.SetActive(false);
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
                ? new Color(0.24f, 0.90f, 0.82f, 0.94f)
                : new Color(0.98f, 0.78f, 0.28f, 0.96f);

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

                Image seg = _mapProGpsSegments[used++];
                if (!seg.gameObject.activeSelf) seg.gameObject.SetActive(true);
                seg.color = lineCol;
                RectTransform rt = seg.rectTransform;
                rt.anchoredPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(len + 3f, Mathf.Lerp(4.2f, 6.2f, (_mapZoom - 1f) / (MapMaxZoom - 1f)));
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }

            for (int i = used; i < _mapProGpsSegments.Length; i++)
            {
                if (_mapProGpsSegments[i].gameObject.activeSelf) _mapProGpsSegments[i].gameObject.SetActive(false);
            }
        }

        private void UpdateMapProDecluttering()
        {
            // Keep dense center pins tidy when zoomed out; reveal all details as player zooms in
            bool showDetailPins = _mapZoom >= 1.38f;
            for (int i = 0; i < _mapLandmarkPins.Count; i++)
            {
                RectTransform rt = _mapLandmarkPins[i].rt;
                if (rt == null) continue;
                bool visible = showDetailPins || !ZoomDetailOnlyLandmarkIndices.Contains(i);
                if (rt.gameObject.activeSelf != visible) rt.gameObject.SetActive(visible);
            }

            // Respect user's car-layer toggle
            if (mapCarMarkers != null && !_showCarsOnMap)
            {
                for (int i = 0; i < mapCarMarkers.Length; i++)
                {
                    if (mapCarMarkers[i] != null && mapCarMarkers[i].gameObject.activeSelf)
                    {
                        mapCarMarkers[i].gameObject.SetActive(false);
                    }
                }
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
                StreetNameTracker tracker = FindFirstObjectByType<StreetNameTracker>();
                string street = tracker != null && !string.IsNullOrWhiteSpace(tracker.CurrentStreetName)
                    ? tracker.CurrentStreetName
                    : (en ? "Hamidiye District" : "Hamidiye Mahallesi");

                string line1 = en ? $"📍 You: {street}" : $"📍 Konum: {street}";
                string line2;
                if (ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out Vector3 targetPos, out bool isCustom))
                {
                    float dist = Vector3.Distance(new Vector3(playerPos.x, 0f, playerPos.z), new Vector3(targetPos.x, 0f, targetPos.z));
                    string distStr = dist >= 1000f ? $"{dist / 1000f:0.0} km" : $"{Mathf.RoundToInt(dist)} m";
                    string tName = !string.IsNullOrEmpty(_customWaypointLabel) && HasCustomWaypoint
                        ? _customWaypointLabel
                        : (isCustom ? (en ? "Custom Pin" : "İşaretli Hedef") : (en ? "Active Mission" : "Aktif Görev"));
                    line2 = en ? $"🎯 Target: {tName} ({distStr})" : $"🎯 Hedef: {tName} ({distStr})";
                }
                else
                {
                    line2 = en ? "🎯 Tap any road or region to set GPS" : "🎯 Rota için yola veya bölgeye dokun";
                }
                _mapLiveStatusText.text = $"{line1}\n{line2}";
            }

            for (int i = 0; i < _quickRegionRows.Count; i++)
            {
                var row = _quickRegionRows[i];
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
