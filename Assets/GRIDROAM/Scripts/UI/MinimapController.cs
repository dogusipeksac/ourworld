using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship circular top-left live GPS pursuit radar covering the full 760m x 760m Sultanbeyli open world:
    /// - Dark-slate cartographic vector map (all 7 districts, Sultanbeyli Lake, Aydos Farm, M5 Metro, real streets).
    /// - Live road-snapped GTA-style GPS route line drawn directly inside the radar mask.
    /// - Orbiting cardinal North ('N') compass badge + crisp player heading chevron.
    /// - Speed-based dynamic radar zoom (smoothly pulls out when driving fast).
    /// - Tap directly on the minimap to open the interactive Full-Screen Map.
    /// - Live Police pursuit blips, Street Crime blip, Hostile/Boss blips, and nearby Activity badges.
    /// </summary>
    public class MinimapController : MonoBehaviour
    {
        public const float MapWorldMinX = OurWorldCartographicMap.WorldMinX;
        public const float MapWorldMaxX = OurWorldCartographicMap.WorldMaxX;
        public const float MapWorldMinZ = OurWorldCartographicMap.WorldMinZ;
        public const float MapWorldMaxZ = OurWorldCartographicMap.WorldMaxZ;
        public const float MapWorldSpan = OurWorldCartographicMap.WorldSpan;

        [SerializeField] private RectTransform mapRotator;
        [SerializeField] private RawImage mapRawImage;
        [SerializeField] private RectTransform playerArrowRect;
        [SerializeField] private RectTransform waypointDotRect;
        [SerializeField] private Graphic waypointDotGraphic;
        [SerializeField] private float rotatorPixelSize = 244f;
        [SerializeField] private float visibleWorldSpanOnRotator = 220f;
        [SerializeField] private float rimClampRadiusPx = 70f;

        private static readonly Color MissionDotColor = new Color(0.96f, 0.77f, 0.30f, 0.98f);
        private static readonly Color AccentDotColor  = new Color(0.24f, 0.86f, 0.78f, 0.98f);
        private static readonly Color PoliceRedColor  = new Color(1.0f, 0.18f, 0.22f, 0.98f);
        private static readonly Color PoliceBlueColor = new Color(0.18f, 0.56f, 1.0f, 0.98f);
        private static readonly Color CrimeBlipColor  = new Color(0.22f, 0.86f, 1.0f, 0.98f);
        private static readonly Color HostileBlipColor = new Color(1.0f, 0.20f, 0.16f, 0.98f);
        private static readonly Color BossBlipColor   = new Color(1.0f, 0.82f, 0.14f, 1.0f);

        private Camera _cachedMainCam;
        private float _currentDynamicSpan = 220f;
        private Image[] _policeBlips;
        private Image[] _hostileBlips;
        private Image _bossBlip;
        private Image _crimeBlip;
        private Image _busBlip;
        private Image _wantedRimGlow;
        private Image[] _gpsLineSegments;
        private RectTransform _northBadge;
        private Text _streetPillText;
        private GameObject _streetPillRoot;
        private StreetNameTracker _streetTracker;
        private readonly List<Vector3> _hostilePosScratch = new List<Vector3>(8);
        private readonly List<Vector3> _gpsRouteScratch = new List<Vector3>(24);
        private Vector3 _lastRouteFrom;
        private Vector3 _lastRouteTo;
        private bool _hasCachedRoute;
        private float _nextStreetPillRefresh;
        private string _lastPillRawStreet;
        private bool _lastPillHasTarget;
        private int _lastPillDistKey = int.MinValue;
        private bool _radarOverlaysBuilt;
        private bool _mapTextureBound;
        private Image[] _activityBlips;
        private Text[] _activityGlyphs;
        private readonly List<ActivitySpot> _activityScratch = new List<ActivitySpot>(64);
        private float _nextActivitySort;
        private float _nextBlipRefreshTime;

        public void Configure(
            RectTransform rotator,
            RawImage rawImg,
            RectTransform playerArrow,
            RectTransform waypointDot,
            Graphic waypointGraphic = null)
        {
            mapRotator = rotator;
            mapRawImage = rawImg;
            playerArrowRect = playerArrow;
            waypointDotRect = waypointDot;
            waypointDotGraphic = waypointGraphic;
        }

        public static Vector2 WorldToNormalizedMapUv(Vector3 worldPos)
        {
            return OurWorldCartographicMap.WorldToNormalizedUv(worldPos);
        }

        private void Start()
        {
            // Isolate the 60-FPS rotating radar into its own nested UGUI Sub-Canvas so uvRect & rotation changes
            // NEVER dirty or rebuild the entire main GRIDROAM_HUD Canvas every frame on Android/iOS!
            if (GetComponent<Canvas>() == null)
            {
                Canvas subCanvas = gameObject.AddComponent<Canvas>();
                subCanvas.overrideSorting = false;
                if (GetComponent<GraphicRaycaster>() == null)
                {
                    gameObject.AddComponent<GraphicRaycaster>();
                }
            }

            BindCartographicTexture();
            WireTapToOpenMap();
        }

        private void BindCartographicTexture()
        {
            if (_mapTextureBound || mapRawImage == null) return;
            Texture2D tex = OurWorldCartographicMap.GetOrBuildTexture();
            if (tex != null)
            {
                mapRawImage.texture = tex;
                mapRawImage.color = Color.white;
                _mapTextureBound = true;
            }
        }

        private void WireTapToOpenMap()
        {
            // Tap anywhere on the circular minimap frame to jump straight into the Full-Screen Map!
            // Uses EventTrigger (not a Button Selectable) so mobile HUD overlap checks stay 100% clean.
            Image frameImg = GetComponent<Image>();
            if (frameImg != null)
            {
                frameImg.raycastTarget = true;
            }

            EventTrigger trig = GetComponent<EventTrigger>();
            if (trig == null) trig = gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry tap = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            tap.callback.AddListener(_ =>
            {
                PhonePanelController phone = PhonePanelController.Instance;
                if (phone == null) return;
                if (MainMenuController.IsMenuActive) return;
                if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked && !phone.IsOpen) return;

                GameFeelAudio.PlayUiClick();
                if (!phone.IsOpen)
                {
                    phone.OpenToMapAndRecenter();
                }
                else
                {
                    phone.Close();
                }
            });
            trig.triggers.Add(tap);
        }

        private void EnsureGtaRadarOverlays()
        {
            if (_radarOverlaysBuilt || waypointDotRect == null || waypointDotRect.parent == null) return;
            _radarOverlaysBuilt = true;
            OurWorldUiKit.EnsureInitialized();
            Transform overlayParent = waypointDotRect.parent;

            // 1. Pooled road-following GPS route line segments (drawn cleanly under blips & player arrow)
            _gpsLineSegments = new Image[18];
            int lineInsertIndex = mapRotator != null ? mapRotator.GetSiblingIndex() + 1 : 0;
            for (int i = 0; i < _gpsLineSegments.Length; i++)
            {
                GameObject segGo = new GameObject($"Radar_GpsSeg_{i}", typeof(RectTransform), typeof(Image));
                segGo.transform.SetParent(overlayParent, false);
                segGo.transform.SetSiblingIndex(lineInsertIndex);
                RectTransform srt = (RectTransform)segGo.transform;
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(10f, 4.4f);
                Image simg = segGo.GetComponent<Image>();
                simg.raycastTarget = false;
                simg.color = AccentDotColor;
                segGo.SetActive(false);
                _gpsLineSegments[i] = simg;
            }

            // 2. Subtle Red/Blue flashing radar rim tint during Wanted pursuit
            GameObject rimGo = new GameObject("Radar_WantedTint", typeof(RectTransform), typeof(Image));
            rimGo.transform.SetParent(overlayParent, false);
            rimGo.transform.SetAsFirstSibling();
            RectTransform rrt = (RectTransform)rimGo.transform;
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;
            _wantedRimGlow = rimGo.GetComponent<Image>();
            _wantedRimGlow.raycastTarget = false;
            _wantedRimGlow.color = new Color(1f, 0.15f, 0.2f, 0f);
            rimGo.SetActive(false);

            // 3. Upgrade player arrow visual so heading stands out sharply against dark slate map
            if (playerArrowRect != null)
            {
                Image bgCircle = playerArrowRect.GetComponent<Image>();
                if (bgCircle == null)
                {
                    bgCircle = playerArrowRect.gameObject.AddComponent<Image>();
                }
                if (OurWorldUiKit.CircleSprite != null) bgCircle.sprite = OurWorldUiKit.CircleSprite;
                bgCircle.color = new Color(0.058f, 0.163f, 0.254f, 0.90f);
                bgCircle.raycastTarget = false;
                playerArrowRect.sizeDelta = new Vector2(29f, 29f);
                Text glyph = playerArrowRect.GetComponentInChildren<Text>(true);
                if (glyph != null)
                {
                    glyph.text = "▲";
                    glyph.fontSize = 16;
                    glyph.color = new Color(0.38f, 0.96f, 0.90f, 1f);
                }
                playerArrowRect.SetAsLastSibling();
            }

            // 4. Orbiting Cardinal North ('N') badge mounted on the outer frame (not clipped by inner circle mask)
            GameObject northGo = new GameObject("Radar_NorthBadge", typeof(RectTransform), typeof(Image));
            northGo.transform.SetParent(transform, false);
            _northBadge = (RectTransform)northGo.transform;
            _northBadge.anchorMin = _northBadge.anchorMax = new Vector2(0.5f, 0.5f);
            _northBadge.pivot = new Vector2(0.5f, 0.5f);
            _northBadge.sizeDelta = new Vector2(22f, 22f);
            Image nImg = northGo.GetComponent<Image>();
            if (OurWorldUiKit.CircleSprite != null) nImg.sprite = OurWorldUiKit.CircleSprite;
            nImg.color = new Color(0.058f, 0.163f, 0.254f, 0.96f);
            nImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(northGo.transform, OurWorldUiKit.CircleOutlineSprite,
                new Color(0.95f, 0.76f, 0.30f, 0.85f));
            Text nTxt = OurWorldUiKit.CreateStretchText("N", northGo.transform, "N", 12, FontStyle.Bold,
                new Color(0.98f, 0.80f, 0.34f, 1f), TextAnchor.MiddleCenter);
            nTxt.raycastTarget = false;

            // 5. Compact non-interactive street / distance pill tucked cleanly along the bottom rim of the radar
            _streetPillRoot = new GameObject("Radar_StreetPill", typeof(RectTransform), typeof(Image));
            _streetPillRoot.transform.SetParent(transform, false);
            RectTransform sprt = (RectTransform)_streetPillRoot.transform;
            sprt.anchorMin = sprt.anchorMax = new Vector2(0.5f, 0f);
            sprt.pivot = new Vector2(0.5f, 0.5f);
            sprt.anchoredPosition = new Vector2(0f, 4f);
            sprt.sizeDelta = new Vector2(158f, 28f);
            Image spImg = _streetPillRoot.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(spImg, OurWorldUiKit.PillSprite, new Color(0.054f, 0.155f, 0.243f, 0.92f));
            spImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(_streetPillRoot.transform, OurWorldUiKit.PillOutlineSprite,
                new Color(0.31f, 0.78f, 0.74f, 0.48f));
            _streetPillText = OurWorldUiKit.CreateStretchText("Label", _streetPillRoot.transform, "Kuzeyyaka Adası", 14,
                FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            _streetPillText.rectTransform.offsetMin = new Vector2(6f, 0f);
            _streetPillText.rectTransform.offsetMax = new Vector2(-6f, 0f);
            _streetPillText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _streetPillText.resizeTextForBestFit = true;
            _streetPillText.resizeTextMinSize = 10;
            _streetPillText.resizeTextMaxSize = 14;
            _streetPillText.raycastTarget = false;

            // 6. Pool of 6 Police radar blips
            _policeBlips = new Image[6];
            for (int i = 0; i < _policeBlips.Length; i++)
            {
                GameObject go = new GameObject($"Radar_PoliceBlip_{i}", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(overlayParent, false);
                RectTransform brt = (RectTransform)go.transform;
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.sizeDelta = new Vector2(11f, 11f);
                Image img = go.GetComponent<Image>();
                if (OurWorldUiKit.CircleSprite != null) img.sprite = OurWorldUiKit.CircleSprite;
                img.raycastTarget = false;
                img.color = PoliceRedColor;
                go.SetActive(false);
                _policeBlips[i] = img;
            }

            // 7. World Crime (Purse Snatcher) blue radar blip
            GameObject cGo = new GameObject("Radar_CrimeBlip", typeof(RectTransform), typeof(Image));
            cGo.transform.SetParent(overlayParent, false);
            RectTransform crt = (RectTransform)cGo.transform;
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(12f, 12f);
            _crimeBlip = cGo.GetComponent<Image>();
            if (OurWorldUiKit.CircleSprite != null) _crimeBlip.sprite = OurWorldUiKit.CircleSprite;
            _crimeBlip.raycastTarget = false;
            _crimeBlip.color = CrimeBlipColor;
            cGo.SetActive(false);

            // 8. Pool of 4 crimson Story Hostile radar blips + 1 larger gold-crimson Boss radar blip
            _hostileBlips = new Image[4];
            for (int i = 0; i < _hostileBlips.Length; i++)
            {
                GameObject hGo = new GameObject($"Radar_HostileBlip_{i}", typeof(RectTransform), typeof(Image));
                hGo.transform.SetParent(overlayParent, false);
                RectTransform hrt = (RectTransform)hGo.transform;
                hrt.anchorMin = new Vector2(0.5f, 0.5f);
                hrt.anchorMax = new Vector2(0.5f, 0.5f);
                hrt.sizeDelta = new Vector2(10f, 10f);
                Image img = hGo.GetComponent<Image>();
                if (OurWorldUiKit.CircleSprite != null) img.sprite = OurWorldUiKit.CircleSprite;
                img.raycastTarget = false;
                img.color = HostileBlipColor;
                hGo.SetActive(false);
                _hostileBlips[i] = img;
            }

            GameObject bGo = new GameObject("Radar_BossBlip", typeof(RectTransform), typeof(Image));
            bGo.transform.SetParent(overlayParent, false);
            RectTransform brtBoss = (RectTransform)bGo.transform;
            brtBoss.anchorMin = new Vector2(0.5f, 0.5f);
            brtBoss.anchorMax = new Vector2(0.5f, 0.5f);
            brtBoss.sizeDelta = new Vector2(15f, 15f);
            _bossBlip = bGo.GetComponent<Image>();
            if (OurWorldUiKit.CircleSprite != null) _bossBlip.sprite = OurWorldUiKit.CircleSprite;
            _bossBlip.raycastTarget = false;
            _bossBlip.color = BossBlipColor;
            bGo.SetActive(false);

            // 9. Live Istanbul İETT 131S Municipal Bus Yellow Blip ('B')
            GameObject busGo = new GameObject("Radar_IettBusBlip", typeof(RectTransform), typeof(Image));
            busGo.transform.SetParent(overlayParent, false);
            RectTransform busRt = (RectTransform)busGo.transform;
            busRt.anchorMin = busRt.anchorMax = new Vector2(0.5f, 0.5f);
            busRt.sizeDelta = new Vector2(16f, 16f);
            _busBlip = busGo.GetComponent<Image>();
            if (OurWorldUiKit.CircleSprite != null) _busBlip.sprite = OurWorldUiKit.CircleSprite;
            _busBlip.raycastTarget = false;
            _busBlip.color = new Color(0.98f, 0.78f, 0.10f, 1f);
            Text busLbl = OurWorldUiKit.CreateStretchText("B", busGo.transform, "B", 10, FontStyle.Bold,
                new Color(0.06f, 0.08f, 0.12f, 1f), TextAnchor.MiddleCenter);
            busLbl.raycastTarget = false;
            busGo.SetActive(false);
        }

        private void UpdateGpsRouteLine(Vector3 playerPos, float camYaw, bool hasTarget, Vector3 targetPos, bool isAccent)
        {
            if (_gpsLineSegments == null) return;

            if (!hasTarget)
            {
                _hasCachedRoute = false;
                for (int i = 0; i < _gpsLineSegments.Length; i++)
                {
                    if (_gpsLineSegments[i].gameObject.activeSelf) _gpsLineSegments[i].gameObject.SetActive(false);
                }
                return;
            }

            if (!_hasCachedRoute ||
                (playerPos - _lastRouteFrom).sqrMagnitude > 36f ||
                (targetPos - _lastRouteTo).sqrMagnitude > 4f)
            {
                _lastRouteFrom = playerPos;
                _lastRouteTo = targetPos;
                MapGpsRouter.ComputeRoute(playerPos, targetPos, _gpsRouteScratch);
                _hasCachedRoute = true;
            }

            if (_gpsRouteScratch.Count < 2)
            {
                for (int i = 0; i < _gpsLineSegments.Length; i++)
                {
                    if (_gpsLineSegments[i].gameObject.activeSelf) _gpsLineSegments[i].gameObject.SetActive(false);
                }
                return;
            }

            // Always anchor segment 0 cleanly to the live player position
            Color lineCol = isAccent
                ? new Color(0.24f, 0.90f, 0.82f, 0.92f)
                : new Color(0.98f, 0.78f, 0.28f, 0.94f);

            int segCount = Mathf.Min(_gpsRouteScratch.Count - 1, _gpsLineSegments.Length);
            int used = 0;
            for (int i = 0; i < segCount; i++)
            {
                Vector3 wpA = i == 0 ? playerPos : _gpsRouteScratch[i];
                Vector3 wpB = _gpsRouteScratch[i + 1];
                Vector2 a = ProjectRadarOffsetUnclamped(wpA, playerPos, camYaw, _currentDynamicSpan);
                Vector2 b = ProjectRadarOffsetUnclamped(wpB, playerPos, camYaw, _currentDynamicSpan);

                // Skip segments completely outside the circular radar radius
                float maxR = rimClampRadiusPx + 24f;
                if (a.sqrMagnitude > maxR * maxR && b.sqrMagnitude > maxR * maxR &&
                    Vector2.Dot(a, b) > 0f)
                {
                    continue;
                }

                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1.5f) continue;

                Image seg = _gpsLineSegments[used++];
                if (!seg.gameObject.activeSelf) seg.gameObject.SetActive(true);
                seg.color = lineCol;
                RectTransform rt = seg.rectTransform;
                rt.anchoredPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(len + 2.2f, 5.2f);
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }

            for (int i = used; i < _gpsLineSegments.Length; i++)
            {
                if (_gpsLineSegments[i].gameObject.activeSelf) _gpsLineSegments[i].gameObject.SetActive(false);
            }
        }

        private void UpdateStreetPill(Vector3 playerPos, bool hasTarget, Vector3 targetPos)
        {
            if (_streetPillText == null || Time.unscaledTime < _nextStreetPillRefresh) return;
            _nextStreetPillRefresh = Time.unscaledTime + 0.4f;

            if (_streetTracker == null)
            {
                _streetTracker = FindFirstObjectByType<StreetNameTracker>();
            }

            string raw = _streetTracker != null && !string.IsNullOrWhiteSpace(_streetTracker.CurrentStreetName)
                ? _streetTracker.CurrentStreetName
                : "Çınarlı";

            int distKey = -1;
            float distM = 0f;
            if (hasTarget)
            {
                float dx = playerPos.x - targetPos.x;
                float dz = playerPos.z - targetPos.z;
                distM = Mathf.Sqrt(dx * dx + dz * dz);
                distKey = distM >= 1000f ? 1000000 + Mathf.RoundToInt(distM * 0.01f) : Mathf.RoundToInt(distM);
            }
            if (hasTarget == _lastPillHasTarget && distKey == _lastPillDistKey && string.Equals(raw, _lastPillRawStreet, System.StringComparison.Ordinal))
            {
                return;
            }
            _lastPillRawStreet = raw;
            _lastPillHasTarget = hasTarget;
            _lastPillDistKey = distKey;

            string label = raw;
            // Trim long subtitle after '·' so it always reads crisply inside the radar pill
            int dotIdx = label.IndexOf('·');
            if (dotIdx > 0 && label.Length > 15)
            {
                label = label.Substring(0, dotIdx).Trim();
            }
            if (label.Length > 15) label = label.Substring(0, 14).TrimEnd() + "…";

            if (hasTarget)
            {
                string distStr = distM >= 1000f ? $"{distM / 1000f:0.0}km" : $"{Mathf.RoundToInt(distM)}m";
                _streetPillText.text = $"{label} · {distStr}";
            }
            else
            {
                _streetPillText.text = label;
            }
        }

        /// <summary>Up to 6 nearest money-making activities shown as small colour-coded radar badges (inside the radar only).</summary>
        private void UpdateActivityBlips(Vector3 playerPos, float camYaw)
        {
            if (waypointDotRect == null || waypointDotRect.parent == null) return;
            if (_activityBlips == null)
            {
                _activityBlips = new Image[6];
                _activityGlyphs = new Text[6];
                Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                for (int i = 0; i < _activityBlips.Length; i++)
                {
                    GameObject go = new GameObject($"Radar_ActivityBlip_{i}", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(waypointDotRect.parent, false);
                    go.transform.SetSiblingIndex(waypointDotRect.GetSiblingIndex());
                    RectTransform rt = (RectTransform)go.transform;
                    rt.sizeDelta = new Vector2(14f, 14f);
                    Image img = go.GetComponent<Image>();
                    img.raycastTarget = false;
                    if (OurWorldUiKit.CircleSprite != null) img.sprite = OurWorldUiKit.CircleSprite;
                    GameObject tg = new GameObject("Glyph", typeof(RectTransform), typeof(Text));
                    tg.transform.SetParent(go.transform, false);
                    RectTransform trt = (RectTransform)tg.transform;
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = trt.offsetMax = Vector2.zero;
                    Text t = tg.GetComponent<Text>();
                    t.font = font;
                    t.fontSize = 9;
                    t.fontStyle = FontStyle.Bold;
                    t.alignment = TextAnchor.MiddleCenter;
                    t.color = new Color(0.04f, 0.06f, 0.1f, 1f);
                    t.raycastTarget = false;
                    _activityBlips[i] = img;
                    _activityGlyphs[i] = t;
                    go.SetActive(false);
                }
            }

            if (Time.unscaledTime >= _nextActivitySort)
            {
                _nextActivitySort = Time.unscaledTime + 1.5f;
                ActivityDirectory.CopySortedByDistance(playerPos, _activityScratch, allowPeriodicRebuild: false);
            }

            float radiusM = _currentDynamicSpan * 0.5f * (rimClampRadiusPx / (rotatorPixelSize * 0.5f));
            int shown = 0;
            for (int i = 0; i < _activityScratch.Count && shown < _activityBlips.Length; i++)
            {
                ActivitySpot spot = _activityScratch[i];
                float dx = spot.Position.x - playerPos.x;
                float dz = spot.Position.z - playerPos.z;
                if (dx * dx + dz * dz > radiusM * radiusM) break;
                Image b = _activityBlips[shown];
                b.color = ActivityDirectory.CategoryColor(spot.Category);
                string glyph = ActivityDirectory.CategoryGlyph(spot.Category);
                if (_activityGlyphs[shown].text != glyph)
                {
                    _activityGlyphs[shown].text = glyph;
                }
                b.rectTransform.anchoredPosition = ProjectRadarOffset(spot.Position, playerPos, camYaw, _currentDynamicSpan);
                if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
                shown++;
            }
            for (int i = shown; i < _activityBlips.Length; i++)
            {
                if (_activityBlips[i].gameObject.activeSelf) _activityBlips[i].gameObject.SetActive(false);
            }
        }

        private Vector2 ProjectRadarOffsetUnclamped(Vector3 targetPos, Vector3 playerPos, float camYaw, float activeSpan)
        {
            float dx = targetPos.x - playerPos.x;
            float dz = targetPos.z - playerPos.z;
            float rad = camYaw * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float rx = dx * cos - dz * sin;
            float ry = dx * sin + dz * cos;
            float pixelsPerMeter = rotatorPixelSize / Mathf.Max(10f, activeSpan);
            return new Vector2(rx * pixelsPerMeter, ry * pixelsPerMeter);
        }

        private Vector2 ProjectRadarOffset(Vector3 targetPos, Vector3 playerPos, float camYaw, float activeSpan)
        {
            return Vector2.ClampMagnitude(ProjectRadarOffsetUnclamped(targetPos, playerPos, camYaw, activeSpan), rimClampRadiusPx);
        }

        private void LateUpdate()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (_cachedMainCam == null) _cachedMainCam = Camera.main;
            Camera mainCam = _cachedMainCam;
            if (mode == null || mapRawImage == null || mapRotator == null)
            {
                return;
            }

            BindCartographicTexture();
            EnsureGtaRadarOverlays();

            Vector3 playerPos = mode.ActiveWorldPosition;
            float camYaw = mainCam != null ? mainCam.transform.eulerAngles.y : 0f;

            // Speed-Based Dynamic Radar Zoom (smoothly pulls out when driving fast!)
            float speedKmh = (mode.IsDriving && mode.CurrentVehicle != null) ? mode.CurrentVehicle.SpeedKmh : 0f;
            float targetSpan = visibleWorldSpanOnRotator + Mathf.InverseLerp(18f, 110f, speedKmh) * 145f;
            _currentDynamicSpan = Mathf.Lerp(_currentDynamicSpan, targetSpan, 1f - Mathf.Exp(-4.5f * Time.unscaledDeltaTime));

            float actorYaw = camYaw;
            if (mode.IsDriving && mode.CurrentVehicle != null)
            {
                actorYaw = mode.CurrentVehicle.transform.eulerAngles.y;
            }
            else if (mode.FootController != null)
            {
                actorYaw = mode.FootController.transform.eulerAngles.y;
            }

            Vector2 centerUv = WorldToNormalizedMapUv(playerPos);
            float uvSpan = _currentDynamicSpan / MapWorldSpan;
            float halfUv = uvSpan * 0.5f;
            mapRawImage.uvRect = new Rect(centerUv.x - halfUv, centerUv.y - halfUv, uvSpan, uvSpan);

            mapRotator.localEulerAngles = new Vector3(0f, 0f, camYaw);

            // Orbiting Cardinal North ('N') badge along the outer rim
            if (_northBadge != null)
            {
                float northAngleRad = (camYaw + 90f) * Mathf.Deg2Rad;
                float rimR = rimClampRadiusPx + 11f;
                _northBadge.anchoredPosition = new Vector2(Mathf.Cos(northAngleRad) * rimR, Mathf.Sin(northAngleRad) * rimR);
            }

            if (playerArrowRect != null)
            {
                playerArrowRect.localEulerAngles = new Vector3(0f, 0f, camYaw - actorYaw);
            }

            bool hasNavTarget = ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(out Vector3 targetPos, out bool isAccent);
            if (waypointDotRect != null)
            {
                if (hasNavTarget)
                {
                    if (!waypointDotRect.gameObject.activeSelf)
                    {
                        waypointDotRect.gameObject.SetActive(true);
                    }

                    if (waypointDotGraphic != null)
                    {
                        waypointDotGraphic.color = isAccent ? AccentDotColor : MissionDotColor;
                    }

                    waypointDotRect.anchoredPosition = ProjectRadarOffset(targetPos, playerPos, camYaw, _currentDynamicSpan);
                    float pulse = 1f + Mathf.Sin(Time.unscaledTime * 5.2f) * 0.16f;
                    waypointDotRect.localScale = new Vector3(pulse, pulse, 1f);
                }
                else if (waypointDotRect.gameObject.activeSelf)
                {
                    waypointDotRect.gameObject.SetActive(false);
                }
            }

            UpdateStreetPill(playerPos, hasNavTarget, targetPos);

            // Throttle secondary radar blip & GPS segment projections to 20 Hz across all platforms to cut UGUI dirtying by 66%
            if (Time.unscaledTime < _nextBlipRefreshTime)
            {
                return;
            }
            _nextBlipRefreshTime = Time.unscaledTime + 0.05f;

            UpdateGpsRouteLine(playerPos, camYaw, hasNavTarget, targetPos, isAccent);
            UpdateActivityBlips(playerPos, camYaw);

            // Update Police Pursuit Blips & Flashing Rim Tint
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            bool redPhase = Mathf.FloorToInt(Time.unscaledTime * 7.5f) % 2 == 0;
            if (_wantedRimGlow != null)
            {
                bool wanted = police != null && police.IsWanted;
                if (_wantedRimGlow.gameObject.activeSelf != wanted) _wantedRimGlow.gameObject.SetActive(wanted);
                if (wanted)
                {
                    if (police.IsInPoliceSight)
                    {
                        _wantedRimGlow.color = redPhase
                            ? new Color(1.0f, 0.14f, 0.18f, 0.22f)
                            : new Color(0.14f, 0.46f, 1.0f, 0.22f);
                    }
                    else
                    {
                        float pAlpha = 0.08f + 0.09f * Mathf.Sin(Time.unscaledTime * 4.5f);
                        _wantedRimGlow.color = new Color(0.28f, 0.88f, 0.96f, pAlpha);
                    }
                }
            }

            if (_policeBlips != null)
            {
                IReadOnlyList<Vector3> units = police != null ? police.ActivePolicePositions : null;
                int unitCount = units != null ? units.Count : 0;
                for (int i = 0; i < _policeBlips.Length; i++)
                {
                    Image blip = _policeBlips[i];
                    if (blip == null) continue;
                    bool active = i < unitCount;
                    if (blip.gameObject.activeSelf != active) blip.gameObject.SetActive(active);
                    if (active)
                    {
                        blip.rectTransform.anchoredPosition = ProjectRadarOffset(units[i], playerPos, camYaw, _currentDynamicSpan);
                        blip.color = ((i % 2 == 0) == redPhase) ? PoliceRedColor : PoliceBlueColor;
                    }
                }
            }

            // Update Dynamic Street Crime (Purse Snatcher) Blue Radar Blip
            if (_crimeBlip != null)
            {
                GtaSandboxActivities gta = GtaSandboxActivities.Instance;
                bool hasCrime = gta != null && gta.HasActiveCrimeEvent;
                if (_crimeBlip.gameObject.activeSelf != hasCrime) _crimeBlip.gameObject.SetActive(hasCrime);
                if (hasCrime)
                {
                    _crimeBlip.rectTransform.anchoredPosition = ProjectRadarOffset(gta.ActiveCrimePosition, playerPos, camYaw, _currentDynamicSpan);
                    float s = 1.0f + Mathf.Sin(Time.unscaledTime * 6f) * 0.22f;
                    _crimeBlip.rectTransform.localScale = new Vector3(s, s, 1f);
                }
            }

            // Update Live Istanbul İETT 131S Bus Blip
            if (_busBlip != null)
            {
                IslandBusSystem bus = IslandBusSystem.Instance;
                bool showBus = bus != null && !bus.IsPlayerOnBus;
                if (_busBlip.gameObject.activeSelf != showBus) _busBlip.gameObject.SetActive(showBus);
                if (showBus)
                {
                    _busBlip.rectTransform.anchoredPosition = ProjectRadarOffset(bus.BusWorldPosition, playerPos, camYaw, _currentDynamicSpan);
                }
            }

            // Update Active Story Gang Hostile & Boss Radar Blips
            if (_hostileBlips != null)
            {
                ChapterSevenEightStoryExpansion story = ChapterSevenEightStoryExpansion.Instance;
                Vector3 bossPos = Vector3.zero;
                bool hasBoss = false;
                if (story != null)
                {
                    story.CopyActiveHostileRadarBlips(_hostilePosScratch, out bossPos, out hasBoss);
                }
                else
                {
                    _hostilePosScratch.Clear();
                }

                if (NeighborhoodGangTurfManager.Instance != null)
                {
                    NeighborhoodGangTurfManager.Instance.AppendActiveGangRadarBlips(_hostilePosScratch, ref bossPos, ref hasBoss);
                }

                for (int i = 0; i < _hostileBlips.Length; i++)
                {
                    Image hBlip = _hostileBlips[i];
                    if (hBlip == null) continue;
                    bool active = i < _hostilePosScratch.Count;
                    if (hBlip.gameObject.activeSelf != active) hBlip.gameObject.SetActive(active);
                    if (active)
                    {
                        hBlip.rectTransform.anchoredPosition = ProjectRadarOffset(_hostilePosScratch[i], playerPos, camYaw, _currentDynamicSpan);
                    }
                }

                if (_bossBlip != null)
                {
                    if (_bossBlip.gameObject.activeSelf != hasBoss) _bossBlip.gameObject.SetActive(hasBoss);
                    if (hasBoss)
                    {
                        _bossBlip.rectTransform.anchoredPosition = ProjectRadarOffset(bossPos, playerPos, camYaw, _currentDynamicSpan);
                        float bs = 1.05f + Mathf.Sin(Time.unscaledTime * 7.5f) * 0.24f;
                        _bossBlip.rectTransform.localScale = new Vector3(bs, bs, 1f);
                        _bossBlip.color = redPhase ? BossBlipColor : HostileBlipColor;
                    }
                }
            }
        }
    }
}
