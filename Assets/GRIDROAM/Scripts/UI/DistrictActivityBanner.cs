using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Non-intrusive 3-second top-center District &amp; Activity Banner:
    /// Whenever the player drives or walks into a new district (e.g. Kuzeyyaka Marina, Sanayi &amp; Oto Servis,
    /// Spor Kompleksi, Aydos Çiftliği), smoothly slides in the district name + a bulleted line of
    /// what activities are available right there — teaching the map naturally without walls of text.
    /// </summary>
    public sealed class DistrictActivityBanner : MonoBehaviour
    {
        public static DistrictActivityBanner Instance { get; private set; }
        public static event Action<WorldDistrictDef> OnDistrictEntered;

        private const float PollIntervalSeconds = 0.55f;
        private const float HysteresisMeters = 14f;
        private const float RepeatCooldownSeconds = 28f;

        private readonly Dictionary<string, float> _lastShownAtByDistrict = new Dictionary<string, float>(16);
        private bool _hasCurrentDistrict;
        private WorldDistrictDef _currentDistrict;
        private float _pollTimer = 1.4f;
        private bool _seededInitialDistrict;

        private Canvas _canvas;
        private CanvasGroup _group;
        private RectTransform _bannerRect;
        private Image _accentStripe;
        private Image _iconImage;
        private Text _titleText;
        private Text _activitiesText;
        private Coroutine _animRoutine;

        public string CurrentDistrictId => _hasCurrentDistrict ? _currentDistrict.Id : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            OnDistrictEntered = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_DistrictActivityBanner");
            DontDestroyOnLoad(go);
            go.AddComponent<DistrictActivityBanner>();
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
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            bool blocked = IsUiBlocked();
            if (blocked)
            {
                HideImmediate();
                return;
            }

            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = PollIntervalSeconds;

            PlayerModeController player = PlayerModeController.Instance;
            if (player == null) return;
            Vector3 pos = player.ActiveWorldPosition;

            // Check hysteresis: if still comfortably inside current district + margin, stay put
            if (_hasCurrentDistrict)
            {
                Vector2 flat = new Vector2(pos.x, pos.z);
                float stayRadius = _currentDistrict.Radius + HysteresisMeters;
                if ((flat - _currentDistrict.Center).sqrMagnitude <= stayRadius * stayRadius)
                {
                    // Still check if a higher-priority sub-district (e.g. Sports Complex inside Center) was entered
                    if (WorldGuideDirectory.TryGetDistrictAt(pos, out WorldDistrictDef tighter) &&
                        tighter.Id != _currentDistrict.Id &&
                        tighter.Priority > _currentDistrict.Priority)
                    {
                        HandleEnteredDistrict(tighter, announce: true);
                    }
                    return;
                }
            }

            if (WorldGuideDirectory.TryGetDistrictAt(pos, out WorldDistrictDef next))
            {
                bool changed = !_hasCurrentDistrict || !string.Equals(next.Id, _currentDistrict.Id, StringComparison.Ordinal);
                if (changed)
                {
                    // Announce on entering a new district (also show initial district once 2s after entering world)
                    bool announce = _seededInitialDistrict || !MainMenuController.IsMenuActive;
                    _seededInitialDistrict = true;
                    HandleEnteredDistrict(next, announce);
                }
            }
            else
            {
                _hasCurrentDistrict = false;
            }
        }

        private void HandleEnteredDistrict(WorldDistrictDef district, bool announce)
        {
            _hasCurrentDistrict = true;
            _currentDistrict = district;

            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (save != null)
            {
                if (save.visitedGuideDistrictIds == null) save.visitedGuideDistrictIds = new List<string>();
                if (!save.visitedGuideDistrictIds.Contains(district.Id))
                {
                    save.visitedGuideDistrictIds.Add(district.Id);
                }
            }

            OnDistrictEntered?.Invoke(district);

            if (!announce) return;

            float now = Time.unscaledTime;
            if (_lastShownAtByDistrict.TryGetValue(district.Id, out float lastAt) &&
                now - lastAt < RepeatCooldownSeconds)
            {
                return;
            }
            _lastShownAtByDistrict[district.Id] = now;
            ShowBanner(district);
        }

        public void ShowBanner(WorldDistrictDef district)
        {
            if (IsUiBlocked()) return;
            EnsureUiBuilt();

            Color accent = WorldGuideDirectory.CategoryColor(district.PrimaryCategory);
            if (_accentStripe != null) _accentStripe.color = accent;
            if (_iconImage != null)
            {
                _iconImage.sprite = OurWorldItemIcons.Get(district.Icon);
                _iconImage.enabled = _iconImage.sprite != null;
            }
            if (_titleText != null)
            {
                _titleText.text = district.Name.ToUpperInvariant();
                _titleText.color = OurWorldUiKit.TextPrimary;
            }
            if (_activitiesText != null)
            {
                _activitiesText.text = district.Activities;
                _activitiesText.color = accent;
            }

            if (_animRoutine != null) StopCoroutine(_animRoutine);
            _animRoutine = StartCoroutine(AnimateRoutine());
        }

        private void HideImmediate()
        {
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            if (_group != null) _group.alpha = 0f;
            if (_bannerRect != null && _bannerRect.gameObject.activeSelf)
            {
                _bannerRect.gameObject.SetActive(false);
            }
        }

        private static bool IsUiBlocked()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            return pm == null ||
                   MainMenuController.IsMenuActive ||
                   StoryIntroOverlay.IsShowing ||
                   pm.IsModalLocked ||
                   (MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive) ||
                   pm.CurrentMode == ControlMode.ArenaSport ||
                   pm.CurrentMode == ControlMode.Tennis ||
                   (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying) ||
                   (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing);
        }

        private void EnsureUiBuilt()
        {
            if (_canvas != null) return;
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("Canvas_DistrictActivityBanner", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 134; // Just under LandmarkDiscoveryBanner (140), above HUD
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            _group = cGo.AddComponent<CanvasGroup>();
            _group.interactable = false;
            _group.blocksRaycasts = false;
            _group.alpha = 0f;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            GameObject card = new GameObject("DistrictBannerCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            _bannerRect = (RectTransform)card.transform;
            _bannerRect.anchorMin = _bannerRect.anchorMax = new Vector2(0.5f, 1f);
            _bannerRect.pivot = new Vector2(0.5f, 1f);
            _bannerRect.anchoredPosition = new Vector2(0f, -72f);
            _bannerRect.sizeDelta = new Vector2(510f, 66f);

            Image bg = card.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.SubCardSprite, new Color(0.042f, 0.125f, 0.205f, 0.92f));
            bg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(1f, 0.96f, 0.89f, 0.24f));

            // Left accent stripe
            GameObject stripe = new GameObject("AccentStripe", typeof(RectTransform), typeof(Image));
            stripe.transform.SetParent(card.transform, false);
            RectTransform stRt = (RectTransform)stripe.transform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(0f, 1f);
            stRt.offsetMin = new Vector2(2f, 8f);
            stRt.offsetMax = new Vector2(8f, -8f);
            _accentStripe = stripe.GetComponent<Image>();
            _accentStripe.color = OurWorldUiKit.AccentTeal;
            _accentStripe.raycastTarget = false;

            // District icon
            GameObject iconGo = new GameObject("DistrictIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(card.transform, false);
            RectTransform icRt = (RectTransform)iconGo.transform;
            icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
            icRt.pivot = new Vector2(0f, 0.5f);
            icRt.anchoredPosition = new Vector2(18f, 0f);
            icRt.sizeDelta = new Vector2(44f, 44f);
            _iconImage = iconGo.GetComponent<Image>();
            _iconImage.preserveAspect = true;
            _iconImage.raycastTarget = false;

            // Uppercase bold district name
            _titleText = OurWorldUiKit.CreateText("DistrictName", card.transform, "", 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.LowerLeft);
            OurWorldUiKit.UseDisplayFont(_titleText);
            _titleText.raycastTarget = false;
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 13;
            _titleText.resizeTextMaxSize = 19;
            _titleText.rectTransform.anchorMin = new Vector2(0f, 0.50f);
            _titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _titleText.rectTransform.offsetMin = new Vector2(72f, 0f);
            _titleText.rectTransform.offsetMax = new Vector2(-18f, -5f);

            // Bulleted activities summary ("Tekne • Balıkçılık • Batık Dalışı")
            _activitiesText = OurWorldUiKit.CreateText("DistrictActivities", card.transform, "", 14, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.UpperLeft);
            _activitiesText.raycastTarget = false;
            _activitiesText.resizeTextForBestFit = true;
            _activitiesText.resizeTextMinSize = 11;
            _activitiesText.resizeTextMaxSize = 14;
            _activitiesText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _activitiesText.rectTransform.anchorMax = new Vector2(1f, 0.50f);
            _activitiesText.rectTransform.offsetMin = new Vector2(72f, 6f);
            _activitiesText.rectTransform.offsetMax = new Vector2(-18f, 0f);

            card.SetActive(false);
        }

        private IEnumerator AnimateRoutine()
        {
            if (_bannerRect == null || _group == null) yield break;

            _bannerRect.gameObject.SetActive(true);
            const float hiddenY = -44f;
            const float shownY = -72f;

            // Slide & fade in (0.28s)
            float t = 0f;
            while (t < 0.28f)
            {
                if (IsUiBlocked()) { HideImmediate(); yield break; }
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.28f), 3f);
                _group.alpha = k;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(hiddenY, shownY, k));
                yield return null;
            }
            _group.alpha = 1f;
            _bannerRect.anchoredPosition = new Vector2(0f, shownY);

            // Hold cleanly (~3.0s)
            float hold = 3.0f;
            while (hold > 0f)
            {
                if (IsUiBlocked()) { HideImmediate(); yield break; }
                hold -= Time.unscaledDeltaTime;
                yield return null;
            }

            // Fade & slide out (0.38s)
            t = 0f;
            while (t < 0.38f)
            {
                if (IsUiBlocked()) { HideImmediate(); yield break; }
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.38f);
                _group.alpha = 1f - k;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(shownY, hiddenY, k));
                yield return null;
            }

            HideImmediate();
        }
    }
}
