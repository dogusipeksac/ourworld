using System.Collections;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Real-time in-engine GTA-style cinematic opening prologue shown on a brand-new save.
    /// Directs a 4-shot live camera sequence across Zümrüt Göleti, Ada Bulvarı Saat Kulesi,
    /// Grandfather's tuned Sedan &amp; Selman Sokağı, placing Deniz's 3D Blender arrival luggage
    /// beside him and craning seamlessly behind his shoulder into live gameplay with an active GPS route.
    /// </summary>
    public sealed class StoryIntroOverlay : MonoBehaviour
    {
        private struct ShotSpec
        {
            public float Duration;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Vector3 StartLook;
            public Vector3 EndLook;
            public float StartFov;
            public float EndFov;
            public string LocationTr;
            public string LocationEn;
            public string SubtitleTr;
            public string SubtitleEn;
            public bool HandoverToShoulder;
        }

        private GameObject _rootCanvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private Image _shutterFade;
        private CanvasGroup _titleCardGroup;
        private Text _superLocationText;
        private Text _superSubText;
        private Text _subtitleText;
        private CanvasGroup _subtitleGroup;
        private Image _progressFill;

        private bool _holdingLock;
        private bool _isPlayingMovie;
        private Coroutine _movieRoutine;
        private ThirdPersonCameraRig _cameraRig;
        private Camera _mainCamera;
        private GameHUDController _hud;
        private static GameObject _arrivalLuggageProp;

        private static StoryIntroOverlay _open;
        public static StoryIntroOverlay Instance { get; private set; }
        public static bool IsShowing => _open != null && (_open._isPlayingMovie || _open._rootCanvas != null);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _open = null;
            Instance = null;
            _arrivalLuggageProp = null;
        }

        /// <summary>True when the current save is brand new and has not yet watched the opening film.</summary>
        public static bool ShouldPlayForCurrentSave()
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return false;
            if (sm.Data.hasSeenStoryIntro) return false;
            if (sm.Data.completedMissionIds != null && sm.Data.completedMissionIds.Count > 0) return false;
            return true;
        }

        /// <summary>
        /// Called directly by MainMenuController when pressing "HİKÂYEYE BAŞLA" on a fresh save so the camera
        /// transitions seamlessly from the Main Menu into Shot 1 of the opening film without flashing the HUD.
        /// </summary>
        public static bool TryBeginPrologueImmediate()
        {
            if (!ShouldPlayForCurrentSave()) return false;
            if (Instance == null)
            {
                StoryIntroOverlay existing = FindAnyObjectByType<StoryIntroOverlay>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject go = new GameObject("StoryIntroOverlay");
                    Instance = go.AddComponent<StoryIntroOverlay>();
                }
            }
            if (IsShowing) return true;
            Instance.BeginCinematicPrologue();
            return true;
        }

        /// <summary>Android Back / Escape: skips the opening film cleanly into live gameplay.</summary>
        public static void DismissIfShowing()
        {
            if (IsShowing) _open.Dismiss();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<StoryIntroOverlay>() != null) return;
            GameObject go = new GameObject("StoryIntroOverlay");
            go.AddComponent<StoryIntroOverlay>();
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

        private void Start()
        {
            StartCoroutine(MaybeShowIntroRoutine());
        }

        private void Update()
        {
            if (!_isPlayingMovie) return;
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            {
                Dismiss();
            }
        }

        private void OnDestroy()
        {
            ReleaseCameraAndHud(snapBehindPlayer: false, showHud: false);
            ReleaseLock();
            if (_open == this) _open = null;
            if (Instance == this) Instance = null;
        }

        private IEnumerator MaybeShowIntroRoutine()
        {
            yield return new WaitForSecondsRealtime(0.85f);

            if (!ShouldPlayForCurrentSave() || IsShowing) yield break;

            while (MainMenuController.IsMenuActive ||
                   AppUpdateOverlay.IsShowing ||
                   WhatsNewOverlay.IsShowing ||
                   (PlayerModeController.Instance != null &&
                    (PlayerModeController.Instance.IsModalLocked ||
                     PlayerModeController.Instance.CurrentMode == ControlMode.Tennis ||
                     PlayerModeController.Instance.CurrentMode == ControlMode.ArenaSport)))
            {
                yield return new WaitForSecondsRealtime(0.25f);
                if (!ShouldPlayForCurrentSave() || IsShowing) yield break;
            }

            if (!ShouldPlayForCurrentSave() || IsShowing) yield break;
            BeginCinematicPrologue();
        }

        public void BeginCinematicPrologue()
        {
            if (_isPlayingMovie) return;
            _open = this;
            _isPlayingMovie = true;

            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            _mainCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            _hud = FindAnyObjectByType<GameHUDController>();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
                _holdingLock = true;
            }

            if (_hud != null)
            {
                _hud.SetHudVisible(false, 0.15f);
            }

            if (_cameraRig != null)
            {
                _cameraRig.ExternalCameraControl = true;
            }

            // Golden-hour cinema lighting for Deniz's arrival if DayNightCycle is present
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.SetTimeOfDay(DayNightCycle.ArrivalHour);
            }

            EnsureArrivalLuggagePropPlaced();
            BuildCinemaUi();

            if (_movieRoutine != null) StopCoroutine(_movieRoutine);
            _movieRoutine = StartCoroutine(PlayPrologueDirectorRoutine());
        }

        private static void EnsureArrivalLuggagePropPlaced()
        {
            if (_arrivalLuggageProp != null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null) return;
            if (!WorldKit.Has("Prop_ArrivalLuggage")) return;

            Transform heroTf = mode.FootController.transform;
            Vector3 sideOffset = heroTf.right * 0.92f + heroTf.forward * 0.28f;
            Vector3 spawnPos = heroTf.position + sideOffset;
            spawnPos.y = Mathf.Max(0.08f, heroTf.position.y);

            GameObject host = new GameObject("Deniz_ArrivalLuggageProp");
            host.transform.position = spawnPos;
            host.transform.rotation = Quaternion.Euler(0f, heroTf.eulerAngles.y - 24f, 0f);
            GameObject placed = WorldKit.Place("Prop_ArrivalLuggage", host.transform, Vector3.zero, Quaternion.identity);
            if (placed == null)
            {
                Destroy(host);
                return;
            }
            _arrivalLuggageProp = host;
        }

        private void BuildCinemaUi()
        {
            if (_rootCanvas != null) Destroy(_rootCanvas);

            bool isEn = LocalizationService.IsEnglish;
            OurWorldUiKit.EnsureInitialized();

            _rootCanvas = new GameObject("CinematicPrologueCanvas");
            _rootCanvas.transform.SetParent(transform, false);
            Canvas canvas = _rootCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 290;

            CanvasScaler scaler = _rootCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _rootCanvas.AddComponent<GraphicRaycaster>();
            _canvasGroup = _rootCanvas.AddComponent<CanvasGroup>();

            // 1. Anamorphic 2.39:1 Cinema Letterbox Bars (Top & Bottom)
            GameObject topGo = new GameObject("LetterboxTop", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            topGo.transform.SetParent(_rootCanvas.transform, false);
            _topBar = (RectTransform)topGo.transform;
            _topBar.anchorMin = new Vector2(0f, 1f);
            _topBar.anchorMax = new Vector2(1f, 1f);
            _topBar.pivot = new Vector2(0.5f, 1f);
            _topBar.anchoredPosition = Vector2.zero;
            _topBar.sizeDelta = new Vector2(0f, 118f);
            UnityEngine.UI.Image topImg = topGo.GetComponent<UnityEngine.UI.Image>();
            topImg.color = new Color(0.015f, 0.022f, 0.035f, 0.98f);
            topImg.raycastTarget = false;

            OurWorldUiKit.AddDividerLine(topGo.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1.5f),
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.38f));

            GameObject botGo = new GameObject("LetterboxBottom", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            botGo.transform.SetParent(_rootCanvas.transform, false);
            _bottomBar = (RectTransform)botGo.transform;
            _bottomBar.anchorMin = new Vector2(0f, 0f);
            _bottomBar.anchorMax = new Vector2(1f, 0f);
            _bottomBar.pivot = new Vector2(0.5f, 0f);
            _bottomBar.anchoredPosition = Vector2.zero;
            _bottomBar.sizeDelta = new Vector2(0f, 138f);
            UnityEngine.UI.Image botImg = botGo.GetComponent<UnityEngine.UI.Image>();
            botImg.color = new Color(0.015f, 0.022f, 0.035f, 0.98f);
            botImg.raycastTarget = false;

            OurWorldUiKit.AddDividerLine(botGo.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -1.5f), new Vector2(0f, 0f),
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.38f));

            // Ultra-thin film progress bar along bottom edge
            GameObject progGo = new GameObject("FilmProgress", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            progGo.transform.SetParent(botGo.transform, false);
            RectTransform prt = (RectTransform)progGo.transform;
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(1f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(0f, 4f);
            _progressFill = progGo.GetComponent<UnityEngine.UI.Image>();
            _progressFill.sprite = OurWorldUiKit.PillSprite;
            _progressFill.type = UnityEngine.UI.Image.Type.Filled;
            _progressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _progressFill.fillAmount = 0f;
            _progressFill.color = OurWorldUiKit.AccentGold;
            _progressFill.raycastTarget = false;

            // 2. Safe-area container for typography & Skip button
            GameObject safeGo = new GameObject("SafeArea", typeof(RectTransform));
            safeGo.transform.SetParent(_rootCanvas.transform, false);
            RectTransform safeRt = (RectTransform)safeGo.transform;
            safeRt.anchorMin = Vector2.zero;
            safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero;
            safeRt.offsetMax = Vector2.zero;
            safeGo.AddComponent<SafeAreaFitter>();

            // Top-left Film Reel Label
            UnityEngine.UI.Text filmTag = OurWorldUiKit.CreateText("FilmHeader", safeGo.transform,
                isEn ? "PROLOGUE  ·  THE WIND OF ÇINARLI" : "PROLOG  ·  ÇINARLI'NIN RÜZGÂRI",
                16, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform ftRt = filmTag.rectTransform;
            ftRt.anchorMin = ftRt.anchorMax = new Vector2(0f, 1f);
            ftRt.pivot = new Vector2(0f, 1f);
            ftRt.anchoredPosition = new Vector2(48f, -34f);
            ftRt.sizeDelta = new Vector2(680f, 36f);

            // Top-right Skip Pill ("Btn_SkipClosePrologue" matches bot dismiss word "close" as well!)
            UnityEngine.UI.Button skipBtn = OurWorldUiKit.CreatePillButton(
                "Btn_SkipClosePrologue", safeGo.transform,
                isEn ? "SKIP  ›" : "ATLA  ›",
                18,
                new Color(0.08f, 0.13f, 0.20f, 0.92f),
                OurWorldUiKit.TextPrimary,
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.55f),
                out _,
                onClick: Dismiss);
            RectTransform skRt = (RectTransform)skipBtn.transform;
            skRt.anchorMin = skRt.anchorMax = new Vector2(1f, 1f);
            skRt.pivot = new Vector2(1f, 1f);
            skRt.anchoredPosition = new Vector2(-42f, -26f);
            skRt.sizeDelta = new Vector2(156f, 52f);

            // Lower-left GTA Cinema Super-Title Card (above bottom letterbox bar)
            GameObject superRoot = new GameObject("SuperTitleBlock", typeof(RectTransform));
            superRoot.transform.SetParent(safeGo.transform, false);
            RectTransform srRt = (RectTransform)superRoot.transform;
            srRt.anchorMin = srRt.anchorMax = new Vector2(0f, 0f);
            srRt.pivot = new Vector2(0f, 0f);
            srRt.anchoredPosition = new Vector2(54f, 156f);
            srRt.sizeDelta = new Vector2(920f, 108f);
            _titleCardGroup = superRoot.AddComponent<CanvasGroup>();
            _titleCardGroup.alpha = 0f;

            GameObject accentBar = new GameObject("GoldAccentBar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            accentBar.transform.SetParent(superRoot.transform, false);
            RectTransform abRt = (RectTransform)accentBar.transform;
            abRt.anchorMin = new Vector2(0f, 0.1f);
            abRt.anchorMax = new Vector2(0f, 0.92f);
            abRt.pivot = new Vector2(0f, 0.5f);
            abRt.anchoredPosition = Vector2.zero;
            abRt.sizeDelta = new Vector2(6f, 0f);
            UnityEngine.UI.Image abImg = accentBar.GetComponent<UnityEngine.UI.Image>();
            abImg.color = OurWorldUiKit.AccentGold;
            abImg.raycastTarget = false;

            _superLocationText = OurWorldUiKit.CreateText("SuperLocation", superRoot.transform, "",
                34, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.LowerLeft);
            OurWorldUiKit.UseDisplayFont(_superLocationText);
            UnityEngine.UI.Shadow slSh = _superLocationText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            slSh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            slSh.effectDistance = new Vector2(0f, -3f);
            RectTransform slRt = _superLocationText.rectTransform;
            slRt.anchorMin = new Vector2(0f, 0.42f);
            slRt.anchorMax = new Vector2(1f, 1f);
            slRt.offsetMin = new Vector2(22f, 0f);
            slRt.offsetMax = Vector2.zero;

            _superSubText = OurWorldUiKit.CreateText("SuperSub", superRoot.transform,
                isEn ? "ISTANBUL  ·  KUZEYYAKA ISLAND  ·  YEARS LATER" : "İSTANBUL  ·  KUZEYYAKA ADASI  ·  YILLAR SONRA",
                17, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.UpperLeft);
            UnityEngine.UI.Shadow ssSh = _superSubText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            ssSh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            ssSh.effectDistance = new Vector2(0f, -2f);
            RectTransform ssRt = _superSubText.rectTransform;
            ssRt.anchorMin = new Vector2(0f, 0f);
            ssRt.anchorMax = new Vector2(1f, 0.42f);
            ssRt.offsetMin = new Vector2(22f, 0f);
            ssRt.offsetMax = Vector2.zero;

            // Centered Movie Subtitle inside Bottom Letterbox Bar
            GameObject subHost = new GameObject("SubtitleHost", typeof(RectTransform));
            subHost.transform.SetParent(safeGo.transform, false);
            RectTransform shRt = (RectTransform)subHost.transform;
            shRt.anchorMin = new Vector2(0.08f, 0f);
            shRt.anchorMax = new Vector2(0.92f, 0f);
            shRt.pivot = new Vector2(0.5f, 0f);
            shRt.anchoredPosition = new Vector2(0f, 18f);
            shRt.sizeDelta = new Vector2(0f, 104f);
            _subtitleGroup = subHost.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;

            _subtitleText = OurWorldUiKit.CreateText("Subtitle", subHost.transform, "",
                25, FontStyle.Normal, new Color(0.96f, 0.95f, 0.91f, 1f), TextAnchor.MiddleCenter);
            _subtitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _subtitleText.verticalOverflow = VerticalWrapMode.Overflow;
            _subtitleText.lineSpacing = 1.22f;
            RectTransform stRt = _subtitleText.rectTransform;
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;

            // Film Cut Shutter Veil (above letterbox scene, below text)
            GameObject shutterGo = new GameObject("FilmCutShutter", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            shutterGo.transform.SetParent(_rootCanvas.transform, false);
            shutterGo.transform.SetAsFirstSibling();
            RectTransform shutRt = (RectTransform)shutterGo.transform;
            shutRt.anchorMin = Vector2.zero;
            shutRt.anchorMax = Vector2.one;
            shutRt.offsetMin = Vector2.zero;
            shutRt.offsetMax = Vector2.zero;
            _shutterFade = shutterGo.GetComponent<UnityEngine.UI.Image>();
            _shutterFade.color = new Color(0.01f, 0.015f, 0.025f, 0f);
            _shutterFade.raycastTarget = false;
        }

        private ShotSpec[] BuildPrologueShots()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            Transform heroTf = mode != null && mode.FootController != null ? mode.FootController.transform : null;
            Transform carTf = mode != null && mode.PlayerSedan != null ? mode.PlayerSedan.transform : null;

            Vector3 heroPos = heroTf != null ? heroTf.position : new Vector3(-58.0f, 0.12f, 4.5f);
            Vector3 heroFwd = heroTf != null ? heroTf.forward : Vector3.forward;
            Vector3 heroRight = heroTf != null ? heroTf.right : Vector3.right;

            Vector3 carPos = carTf != null ? carTf.position : new Vector3(31.8f, 0.12f, 4.7f);
            Vector3 carFwd = carTf != null ? carTf.forward : Vector3.right;
            Vector3 carRight = carTf != null ? carTf.right : Vector3.back;

            return new[]
            {
                // Shot 1: Wide Golden-Hour Aerial Crane over Zümrüt Göleti & Pine Grove
                new ShotSpec
                {
                    Duration = 5.4f,
                    StartPos = new Vector3(-164.0f, 8.2f, -15.5f),
                    EndPos = new Vector3(-156.5f, 5.4f, -4.5f),
                    StartLook = new Vector3(-194.0f, 1.4f, 4.0f),
                    EndLook = new Vector3(-188.0f, 1.8f, 6.5f),
                    StartFov = 54f,
                    EndFov = 51f,
                    LocationTr = "ZÜMRÜT GÖLETİ  ·  ÇAM KORUSU",
                    LocationEn = "EMERALD LAKE  ·  PINE GROVE",
                    SubtitleTr = "Dedemle sabahın köründe şu iskeleye gelirdik. Bir gün bile balık tutamadık.",
                    SubtitleEn = "Grandpa and I used to come to this pier at dawn. Never caught a thing.",
                    HandoverToShoulder = false
                },
                // Shot 2: Street-Level Cinema Tracking Shot across Ada Bulvarı Clock Tower Plaza
                new ShotSpec
                {
                    Duration = 5.4f,
                    StartPos = new Vector3(-16.5f, 4.9f, 123.5f),
                    EndPos = new Vector3(-6.2f, 3.8f, 130.5f),
                    StartLook = new Vector3(2.0f, 5.4f, 142.5f),
                    EndLook = new Vector3(1.5f, 4.6f, 143.0f),
                    StartFov = 52f,
                    EndFov = 49f,
                    LocationTr = "ADA BULVARI  ·  SAAT KULESİ",
                    LocationEn = "ISLAND BLVD  ·  CLOCK TOWER PLAZA",
                    SubtitleTr = "Saat kulesini dönünce taş fırının kokusu gelir. Bak, yine sıcak ekmek çıkmış.",
                    SubtitleEn = "Turn at the clock tower and you can smell the bakery. Fresh bread, right on time.",
                    HandoverToShoulder = false
                },
                // Shot 3: Low-Angle GTA Hero Pan across Grandfather's Tuned Sedan
                new ShotSpec
                {
                    Duration = 5.2f,
                    StartPos = carPos + carFwd * 6.2f - carRight * 3.5f + Vector3.up * 1.22f,
                    EndPos = carPos + carFwd * 5.3f + carRight * 3.2f + Vector3.up * 1.05f,
                    StartLook = carPos + Vector3.up * 0.85f,
                    EndLook = carPos + Vector3.up * 0.92f,
                    StartFov = 48f,
                    EndFov = 46f,
                    LocationTr = "SELMAN SOKAĞI  ·  DEDENİN SEDANI",
                    LocationEn = "SELMAN STREET  ·  GRANDFATHER'S SEDAN",
                    SubtitleTr = "Dedemin arabası da burada! Bir servise uğrarız, sonra doğru Aydos Çiftliği’ne.",
                    SubtitleEn = "Grandpa’s car is still here! A quick tune-up, then we’re off to Aydos Farm.",
                    HandoverToShoulder = false
                },
                // Shot 4: Deniz & His Arrival Luggage -> Seamless Over-The-Shoulder Camera Handover
                new ShotSpec
                {
                    Duration = 5.2f,
                    StartPos = heroPos + heroFwd * 3.8f + heroRight * 2.2f + Vector3.up * 1.85f,
                    EndPos = heroPos - heroFwd * 3.8f + Vector3.up * 2.1f,
                    StartLook = heroPos + heroRight * 0.35f + Vector3.up * 1.05f,
                    EndLook = heroPos + heroFwd * 4.0f + Vector3.up * 1.35f,
                    StartFov = 50f,
                    EndFov = 58f,
                    LocationTr = "EVE DÖNÜŞ  ·  NO:48",
                    LocationEn = "HOMECOMING  ·  NO. 48",
                    SubtitleTr = "Deniz! Hoş geldin evladım. Bırak bavulu, çayın hazır.",
                    SubtitleEn = "Deniz! Welcome home, love. Put your bags down. Tea’s ready.",
                    HandoverToShoulder = true
                }
            };
        }

        private IEnumerator PlayPrologueDirectorRoutine()
        {
            ShotSpec[] shots = BuildPrologueShots();
            float totalDuration = 0f;
            for (int i = 0; i < shots.Length; i++) totalDuration += shots[i].Duration;

            if (_cameraRig != null)
            {
                _cameraRig.SnapBehindTargetImmediate();
            }

            float globalElapsed = 0f;
            for (int s = 0; s < shots.Length; s++)
            {
                ShotSpec shot = shots[s];
                bool isEn = LocalizationService.IsEnglish;

                if (_superLocationText != null) _superLocationText.text = isEn ? shot.LocationEn : shot.LocationTr;
                if (_subtitleText != null) _subtitleText.text = isEn ? shot.SubtitleEn : shot.SubtitleTr;

                Vector3 finalEndPos = shot.EndPos;
                Quaternion finalEndRot = Quaternion.LookRotation((shot.EndLook - shot.EndPos).normalized, Vector3.up);
                float finalEndFov = shot.EndFov;
                if (shot.HandoverToShoulder && _cameraRig != null &&
                    _cameraRig.TryGetGameplayPose(out Vector3 gpPos, out Quaternion gpRot, out float gpFov))
                {
                    finalEndPos = gpPos;
                    finalEndRot = gpRot;
                    finalEndFov = gpFov;
                }

                float shotElapsed = 0f;
                while (shotElapsed < shot.Duration)
                {
                    float dt = Time.unscaledDeltaTime;
                    dt = Mathf.Min(dt, 0.1f);
                    shotElapsed += dt;
                    globalElapsed += dt;

                    float u = Mathf.Clamp01(shotElapsed / shot.Duration);
                    float smooth = u * u * (3f - 2f * u);

                    if (_progressFill != null && totalDuration > 0.01f)
                    {
                        _progressFill.fillAmount = Mathf.Clamp01(globalElapsed / totalDuration);
                    }

                    // Camera interpolation
                    if (_mainCamera == null) _mainCamera = Camera.main;
                    if (_mainCamera != null)
                    {
                        if (shot.HandoverToShoulder)
                        {
                            // Orbit at a constant radius until the final pull back to the rig.
                            Vector3 pivot = shot.StartLook;
                            Vector3 from = shot.StartPos - pivot;
                            Vector3 to = finalEndPos - pivot;
                            float height = Mathf.Lerp(from.y, to.y, smooth);
                            from.y = to.y = 0f;
                            Vector3 offset = Vector3.Slerp(from, to, smooth);
                            offset.y = height;
                            Vector3 position = pivot + offset;
                            Quaternion framing = Quaternion.LookRotation(-offset, Vector3.up);
                            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, smooth));
                            _mainCamera.transform.SetPositionAndRotation(position, Quaternion.Slerp(framing, finalEndRot, settle));
                            _mainCamera.fieldOfView = Mathf.Lerp(shot.StartFov, finalEndFov, smooth);
                        }
                        else
                        {
                            Vector3 camPos = Vector3.Lerp(shot.StartPos, shot.EndPos, smooth);
                            Vector3 lookAt = Vector3.Lerp(shot.StartLook, shot.EndLook, smooth);
                            _mainCamera.transform.position = camPos;
                            Vector3 dir = lookAt - camPos;
                            if (dir.sqrMagnitude > 0.001f)
                            {
                                _mainCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                            }
                            _mainCamera.fieldOfView = Mathf.Lerp(shot.StartFov, shot.EndFov, smooth);
                        }
                    }

                    // Taper the drift to zero at both ends, including the exact gameplay pose.
                    if (_mainCamera != null)
                    {
                        float phase = globalElapsed * 0.52f;
                        float weight = 4f * u * (1f - u);
                        _mainCamera.transform.Translate(new Vector3(
                            (Mathf.PerlinNoise(phase, 2.7f) - .5f) * .14f,
                            (Mathf.PerlinNoise(phase, 9.3f) - .5f) * .08f, 0f) * weight);
                    }

                    // Film shutter dissolve at shot boundaries (except end of Shot 4 which opens directly into gameplay!)
                    if (_shutterFade != null)
                    {
                        float cutIn = s == 0 ? Mathf.Clamp01(1f - shotElapsed / 0.55f) : Mathf.Clamp01(1f - shotElapsed / 0.34f);
                        float cutOut = (!shot.HandoverToShoulder && shot.Duration - shotElapsed < 0.32f)
                            ? Mathf.Clamp01(1f - (shot.Duration - shotElapsed) / 0.32f)
                            : 0f;
                        _shutterFade.color = new Color(0.01f, 0.015f, 0.025f, Mathf.SmoothStep(0f, 1f, Mathf.Max(cutIn, cutOut)));
                    }

                    // Super-title & subtitle fades
                    float textIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((shotElapsed - 0.22f) / 0.45f));
                    float textOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((shot.Duration - shotElapsed - 0.15f) / 0.45f));
                    float vis = textIn * textOut;
                    if (_titleCardGroup != null) _titleCardGroup.alpha = vis;
                    if (_subtitleGroup != null) _subtitleGroup.alpha = vis;

                    // Retract letterbox bars smoothly during the final 1.1s of Shot 4
                    if (shot.HandoverToShoulder && shot.Duration - shotElapsed < 1.15f)
                    {
                        float retract = 1f - Mathf.Clamp01((shot.Duration - shotElapsed) / 1.15f);
                        float ease = retract * retract * (3f - 2f * retract);
                        if (_topBar != null) _topBar.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 130f, ease));
                        if (_bottomBar != null) _bottomBar.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -150f, ease));
                        if (_canvasGroup != null) _canvasGroup.alpha = 1f - ease * 0.85f;
                    }

                    yield return null;
                }
            }

            FinishPrologue(wasSkipped: false);
        }

        private void Dismiss()
        {
            GameFeelAudio.PlayUiClick();
            FinishPrologue(wasSkipped: true);
        }

        private void FinishPrologue(bool wasSkipped)
        {
            if (_movieRoutine != null)
            {
                StopCoroutine(_movieRoutine);
                _movieRoutine = null;
            }

            _isPlayingMovie = false;

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.hasSeenStoryIntro = true;
                SaveManager.Instance.Save();
            }

            ReleaseCameraAndHud(snapBehindPlayer: wasSkipped, showHud: true);
            ReleaseLock();
            ArmInitialStoryGpsRoute();

            if (_rootCanvas != null)
            {
                Destroy(_rootCanvas);
                _rootCanvas = null;
            }
            if (_open == this) _open = null;
        }

        private void ReleaseCameraAndHud(bool snapBehindPlayer, bool showHud)
        {
            if (_cameraRig == null) _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.ExternalCameraControl = false;
                if (snapBehindPlayer)
                {
                    _cameraRig.SnapBehindTargetImmediate();
                    if (_mainCamera != null && _cameraRig.TryGetGameplayPose(out var pos, out var rot, out float fov))
                    {
                        _mainCamera.transform.SetPositionAndRotation(pos, rot);
                        _mainCamera.fieldOfView = fov;
                    }
                }
            }

            if (showHud)
            {
                if (_hud == null) _hud = FindAnyObjectByType<GameHUDController>();
                if (_hud != null)
                {
                    _hud.SetHudVisible(true, 0.28f);
                }
            }
        }

        private static void ArmInitialStoryGpsRoute()
        {
            PhonePanelController phone = PhonePanelController.Instance;
            if (phone == null || phone.HasCustomWaypoint) return;

            bool isEn = LocalizationService.IsEnglish;
            if (KuzeyyakaStoryChainController.TryGetAvailableMissionMarker(
                    out Vector3 markerPos, out string titleTr, out string titleEn, out _, out _, out _))
            {
                phone.SetCustomWaypoint(markerPos, isEn ? titleEn : titleTr);
            }
            else
            {
                phone.SetCustomWaypoint(new Vector3(5.4f, 0.12f, 4.6f),
                    isEn ? "Selman Market · First Neighborhood Job" : "Selman Bakkal · İlk Mahalle İşi");
            }
        }

        private void ReleaseLock()
        {
            if (_holdingLock && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            _holdingLock = false;
        }
    }
}
