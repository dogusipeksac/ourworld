using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Live 3D Navigation Beacon + Floating Screen-Space Waypoint Marker:
    /// 1. Projects a translucent 3D sky light pillar + pulsing ground ring + spinning diamond
    ///    at any player-marked custom GPS waypoint (from City Guide or Phone Map), fading gently
    ///    as the player approaches and auto-completing with a chime upon arrival (&lt; 11m).
    /// 2. Displays a sleek non-interactive floating marker over the active target in 3D space,
    ///    or clamps cleanly inside the screen border with a directional arrow when off-screen.
    /// Zero colliders, ShadowCastingMode.Off, zero GraphicRaycaster, hidden on menus/matches/photo mode.
    /// </summary>
    public sealed class WorldWaypointBeaconAndMarker : MonoBehaviour
    {
        public static WorldWaypointBeaconAndMarker Instance { get; private set; }
        public static event Action<Vector3, string> OnCustomWaypointArrived;

        private const float ArrivalDistanceMeters = 11.5f;
        private const float MinFloatingHideDistance = 5.5f;

        // 3D World Beacon parts
        private GameObject _beaconRoot;
        private Transform _skyPillar;
        private Transform _groundRing;
        private Transform _diamond;
        private Material _pillarMat;
        private Material _ringMat;
        private Material _diamondMat;
        private Vector3 _lastGroundQueryPos = new Vector3(99999f, 0f, 99999f);
        private float _cachedGroundY;

        // Screen-space Floating Marker UI (non-raycast overlay canvas)
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RectTransform _markerRoot;
        private Image _markerBg;
        private Image _markerBorder;
        private RectTransform _arrowRect;
        private Image _arrowBg;
        private Text _arrowGlyph;
        private Text _titleText;
        private Text _distanceText;

        private Camera _cachedCam;
        private Color _lastAppliedColor = Color.clear;
        private string _lastLabel = string.Empty;
        private int _lastMeters = -1;
        private bool _lastOffscreen;
        private float _pulseClock;
        private readonly string[] _meterCache = new string[1000];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnCustomWaypointArrived = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_WorldWaypointBeacon");
            DontDestroyOnLoad(go);
            go.AddComponent<WorldWaypointBeaconAndMarker>();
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

        private void OnDestroy()
        {
            if (_pillarMat != null) Destroy(_pillarMat);
            if (_ringMat != null) Destroy(_ringMat);
            if (_diamondMat != null) Destroy(_diamondMat);
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            PlayerModeController player = PlayerModeController.Instance;
            bool blocked = player == null ||
                           MainMenuController.IsMenuActive ||
                           StoryIntroOverlay.IsShowing ||
                           player.IsModalLocked ||
                           (MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive) ||
                           player.CurrentMode == ControlMode.ArenaSport ||
                           player.CurrentMode == ControlMode.Tennis ||
                           (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying) ||
                           (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing);

            if (blocked || !ObjectiveWaypointIndicator.TryGetActiveNavigationTarget(
                    out Vector3 targetPos, out bool isSideOrCustom, out string label, out Color accentColor, out bool isCustomPin))
            {
                SetAllVisible(false, false);
                return;
            }

            Vector3 playerPos = player.ActiveWorldPosition;
            float flatDist = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(targetPos.x, targetPos.z));

            // Auto-clear custom waypoint on arrival so the player gets satisfying closure!
            if (isCustomPin && flatDist <= ArrivalDistanceMeters && PhonePanelController.Instance != null && PhonePanelController.Instance.HasCustomWaypoint)
            {
                string arrivedName = label;
                Vector3 arrivedPos = targetPos;
                PhonePanelController.Instance.ClearCustomWaypoint();
                GameFeelAudio.PlayCoinChime();
                GameFeelAudio.SpawnBurst(playerPos + Vector3.up * 1.4f, accentColor, count: 12, spread: 0.65f);
                bool en = LocalizationService.IsEnglish;
                player.RaiseStatusMessage(en ? $"Arrived at destination: {arrivedName}" : $"Hedefe ulaştın: {arrivedName}");
                OnCustomWaypointArrived?.Invoke(arrivedPos, arrivedName);
                SetAllVisible(false, false);
                return;
            }

            // Show 3D Sky Pillar Beacon for custom waypoints (and side/bus targets that don't have a story ObjectiveBeacon)
            bool showBeacon = isCustomPin || isSideOrCustom;
            if (showBeacon)
            {
                UpdateWorldBeacon(targetPos, flatDist, accentColor);
            }
            else if (_beaconRoot != null && _beaconRoot.activeSelf)
            {
                _beaconRoot.SetActive(false);
            }

            // Floating screen-space marker (hides once very close so it never blocks interaction prompts)
            if (flatDist < MinFloatingHideDistance)
            {
                if (_markerRoot != null && _markerRoot.gameObject.activeSelf) _markerRoot.gameObject.SetActive(false);
                return;
            }

            UpdateFloatingMarker(targetPos, flatDist, label, accentColor);
        }

        private void SetAllVisible(bool beaconVisible, bool markerVisible)
        {
            if (_beaconRoot != null && _beaconRoot.activeSelf != beaconVisible) _beaconRoot.SetActive(beaconVisible);
            if (_markerRoot != null && _markerRoot.gameObject.activeSelf != markerVisible) _markerRoot.gameObject.SetActive(markerVisible);
        }

        // ------------------------------------------------------------------ 3D Sky Pillar Beacon

        private void UpdateWorldBeacon(Vector3 targetPos, float flatDist, Color accentColor)
        {
            EnsureBeaconBuilt();
            if (!_beaconRoot.activeSelf) _beaconRoot.SetActive(true);

            // Cache ground height whenever target moves > 1m
            if ((new Vector2(targetPos.x - _lastGroundQueryPos.x, targetPos.z - _lastGroundQueryPos.z)).sqrMagnitude > 1f)
            {
                _lastGroundQueryPos = targetPos;
                _cachedGroundY = ResolveGroundHeight(targetPos);
            }

            _beaconRoot.transform.position = new Vector3(targetPos.x, _cachedGroundY, targetPos.z);

            _pulseClock += Time.deltaTime;
            float pulse = 1f + Mathf.Sin(_pulseClock * 3.0f) * 0.10f;

            if (_groundRing != null)
            {
                _groundRing.localScale = new Vector3(4.6f * pulse, 0.06f, 4.6f * pulse);
            }
            if (_diamond != null)
            {
                float bob = Mathf.Sin(_pulseClock * 2.8f) * 0.32f;
                _diamond.localPosition = new Vector3(0f, 2.5f + bob, 0f);
                _diamond.Rotate(0f, 78f * Time.deltaTime, 0f, Space.World);
            }

            // Smoothly fade the tall sky pillar as the player approaches (< 22m -> 7m)
            float pillarFade = Mathf.InverseLerp(7f, 22f, flatDist);
            if (_skyPillar != null)
            {
                bool showPillar = pillarFade > 0.04f;
                if (_skyPillar.gameObject.activeSelf != showPillar) _skyPillar.gameObject.SetActive(showPillar);
            }

            ApplyBeaconColors(accentColor, pillarFade);
        }

        private void EnsureBeaconBuilt()
        {
            if (_beaconRoot != null) return;

            _beaconRoot = new GameObject("CustomWaypoint_3DBeacon");
            _beaconRoot.transform.SetParent(transform, false);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
                           ?? Shader.Find("Unlit/Color")
                           ?? Shader.Find("Universal Render Pipeline/Lit");

            _pillarMat = CreateTranslucentMat(unlit, new Color(0.18f, 0.85f, 0.76f, 0.22f));
            _ringMat = CreateTranslucentMat(unlit, new Color(0.18f, 0.85f, 0.76f, 0.45f));
            _diamondMat = CreateTranslucentMat(unlit, new Color(0.18f, 0.85f, 0.76f, 0.94f));

            GameObject pillar = CreateVisualPrimitive(PrimitiveType.Cylinder, "SkyPillar", _beaconRoot.transform, _pillarMat);
            pillar.transform.localPosition = new Vector3(0f, 13.5f, 0f);
            pillar.transform.localScale = new Vector3(1.05f, 13.5f, 1.05f);
            _skyPillar = pillar.transform;

            GameObject ring = CreateVisualPrimitive(PrimitiveType.Cylinder, "GroundRing", _beaconRoot.transform, _ringMat);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.transform.localScale = new Vector3(4.6f, 0.06f, 4.6f);
            _groundRing = ring.transform;

            GameObject dia = CreateVisualPrimitive(PrimitiveType.Cube, "FloatingDiamond", _beaconRoot.transform, _diamondMat);
            dia.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            dia.transform.localRotation = Quaternion.Euler(45f, 35f, 45f);
            dia.transform.localScale = new Vector3(0.56f, 0.56f, 0.56f);
            _diamond = dia.transform;
        }

        private void ApplyBeaconColors(Color c, float pillarFade)
        {
            if (_pillarMat != null) SetMatColor(_pillarMat, new Color(c.r, c.g, c.b, 0.22f * pillarFade));
            if (_ringMat != null) SetMatColor(_ringMat, new Color(c.r, c.g, c.b, 0.42f));
            if (_diamondMat != null) SetMatColor(_diamondMat, new Color(c.r, c.g, c.b, 0.94f));
        }

        private static GameObject CreateVisualPrimitive(PrimitiveType type, string name, Transform parent, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        private static Material CreateTranslucentMat(Shader shader, Color col)
        {
            Material m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent + 8;
            SetMatColor(m, col);
            return m;
        }

        private static void SetMatColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private static float ResolveGroundHeight(Vector3 targetPos)
        {
            Vector3 origin = new Vector3(targetPos.x, Mathf.Max(targetPos.y, 0f) + 45f, targetPos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                return Mathf.Max(-0.5f, hit.point.y);
            }
            return Mathf.Max(0.05f, targetPos.y);
        }

        // ------------------------------------------------------------------ Floating Screen-Space Marker

        private void EnsureMarkerUiBuilt()
        {
            if (_canvas != null) return;
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("Canvas_WorldWaypointMarker", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 12; // Below modals, crisp above world
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            _canvasRect = (RectTransform)cGo.transform;

            CanvasGroup cg = cGo.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;

            GameObject pill = new GameObject("FloatingWaypointPill", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(_canvasRect, false);
            _markerRoot = (RectTransform)pill.transform;
            _markerRoot.anchorMin = _markerRoot.anchorMax = _markerRoot.pivot = new Vector2(0.5f, 0.5f);
            _markerRoot.sizeDelta = new Vector2(184f, 44f);
            _markerBg = pill.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(_markerBg, OurWorldUiKit.PillSprite, new Color(0.045f, 0.135f, 0.215f, 0.88f));
            _markerBg.raycastTarget = false;
            _markerBorder = OurWorldUiKit.AddHairlineBorder(pill.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.AccentTeal);

            // Left circular direction / pin badge
            GameObject arrowGo = new GameObject("DirectionBadge", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(pill.transform, false);
            _arrowRect = (RectTransform)arrowGo.transform;
            _arrowRect.anchorMin = _arrowRect.anchorMax = new Vector2(0f, 0.5f);
            _arrowRect.pivot = new Vector2(0.5f, 0.5f);
            _arrowRect.anchoredPosition = new Vector2(22f, 0f);
            _arrowRect.sizeDelta = new Vector2(30f, 30f);
            _arrowBg = arrowGo.GetComponent<Image>();
            if (OurWorldUiKit.CircleSprite != null) _arrowBg.sprite = OurWorldUiKit.CircleSprite;
            _arrowBg.color = OurWorldUiKit.AccentTeal;
            _arrowBg.raycastTarget = false;

            _arrowGlyph = OurWorldUiKit.CreateStretchText("Glyph", arrowGo.transform, "▼", 15, FontStyle.Bold, OurWorldUiKit.InkDark, TextAnchor.MiddleCenter);
            _arrowGlyph.raycastTarget = false;

            // Target Title (top half)
            _titleText = OurWorldUiKit.CreateText("TargetTitle", pill.transform, "", 13, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.LowerLeft);
            _titleText.raycastTarget = false;
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 10;
            _titleText.resizeTextMaxSize = 13;
            _titleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _titleText.verticalOverflow = VerticalWrapMode.Truncate;
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.offsetMin = new Vector2(42f, 0f);
            _titleText.rectTransform.offsetMax = new Vector2(-12f, -3f);

            // Live Distance (bottom half)
            _distanceText = OurWorldUiKit.CreateText("TargetDist", pill.transform, "", 13, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.UpperLeft);
            _distanceText.raycastTarget = false;
            _distanceText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _distanceText.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _distanceText.rectTransform.offsetMin = new Vector2(42f, 3f);
            _distanceText.rectTransform.offsetMax = new Vector2(-12f, 0f);

            _markerRoot.gameObject.SetActive(false);
        }

        private void UpdateFloatingMarker(Vector3 targetPos, float flatDist, string label, Color accentColor)
        {
            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_cachedCam == null) return;

            EnsureMarkerUiBuilt();
            if (!_markerRoot.gameObject.activeSelf) _markerRoot.gameObject.SetActive(true);

            // Apply accent tint only when changed
            if (_lastAppliedColor != accentColor)
            {
                _lastAppliedColor = accentColor;
                if (_markerBorder != null) _markerBorder.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.85f);
                if (_arrowBg != null) _arrowBg.color = accentColor;
                if (_distanceText != null) _distanceText.color = accentColor;
            }

            // Clean short title
            string cleanLabel = UiArt.Clean(label);
            if (cleanLabel.Length > 20) cleanLabel = cleanLabel.Substring(0, 19) + "…";
            if (!string.Equals(_lastLabel, cleanLabel, StringComparison.Ordinal))
            {
                _lastLabel = cleanLabel;
                if (_titleText != null) _titleText.text = cleanLabel;
            }

            // Zero-GC cached distance text
            int meters = Mathf.Max(0, Mathf.RoundToInt(flatDist));
            if (meters != _lastMeters)
            {
                _lastMeters = meters;
                if (_distanceText != null)
                {
                    if (meters < _meterCache.Length)
                    {
                        string cached = _meterCache[meters];
                        if (cached == null)
                        {
                            cached = $"{meters} m";
                            _meterCache[meters] = cached;
                        }
                        _distanceText.text = cached;
                    }
                    else
                    {
                        _distanceText.text = WorldGuideDirectory.FormatDistance(flatDist);
                    }
                }
            }

            // Project world beacon top into screen & canvas local coordinates
            Vector3 worldPoint = new Vector3(targetPos.x, _cachedGroundY + 3.4f, targetPos.z);
            Vector3 vp = _cachedCam.WorldToViewportPoint(worldPoint);
            bool behind = vp.z < 0f;

            // Mirror coordinates when target is behind the camera so edge indicator points the right way!
            Vector2 centered = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
            if (behind) centered = -centered;

            Rect cRect = _canvasRect.rect;
            float halfW = cRect.width * 0.5f;
            float halfH = cRect.height * 0.5f;

            // Generous safe insets so floating marker stays clear of top HUD & bottom touch controls
            float maxX = Mathf.Max(80f, halfW - 120f);
            float maxYTop = Mathf.Max(60f, halfH - 138f);
            float maxYBottom = Mathf.Max(60f, halfH - 220f);

            Vector2 localPos = new Vector2(centered.x * cRect.width, centered.y * cRect.height);
            bool offscreen = behind ||
                             localPos.x < -maxX || localPos.x > maxX ||
                             localPos.y < -maxYBottom || localPos.y > maxYTop;

            if (offscreen)
            {
                Vector2 dir = localPos.sqrMagnitude > 0.001f ? localPos.normalized : Vector2.up;
                float tx = Mathf.Abs(dir.x) > 0.001f ? (dir.x > 0f ? maxX / dir.x : -maxX / dir.x) : float.MaxValue;
                float ty = Mathf.Abs(dir.y) > 0.001f ? (dir.y > 0f ? maxYTop / dir.y : -maxYBottom / dir.y) : float.MaxValue;
                float t = Mathf.Min(tx, ty);
                localPos = dir * t;

                if (_arrowGlyph != null && !_lastOffscreen)
                {
                    _arrowGlyph.text = "▲";
                }
                if (_arrowRect != null)
                {
                    float deg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                    _arrowRect.localEulerAngles = new Vector3(0f, 0f, deg);
                }
            }
            else
            {
                if (_arrowGlyph != null && _lastOffscreen)
                {
                    _arrowGlyph.text = "▼";
                }
                if (_arrowRect != null)
                {
                    _arrowRect.localEulerAngles = Vector3.zero;
                }
            }
            _lastOffscreen = offscreen;

            _markerRoot.anchoredPosition = localPos;
        }
    }
}
