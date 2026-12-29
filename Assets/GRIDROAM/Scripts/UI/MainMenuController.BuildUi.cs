using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public sealed partial class MainMenuController
    {
        // --- Brand / hero CTA visual assets ---
        private const float DefaultLogoMaxWidth = 436f;
        private const float DefaultLogoMaxHeight = 132f;
        private float _activeLogoMaxWidth = DefaultLogoMaxWidth;
        private float _activeLogoMaxHeight = DefaultLogoMaxHeight;
        private static readonly Color NavRim = new Color(1f, 0.965f, 0.890f, 0.25f);
        private static readonly Color CtaInk = OurWorldUiKit.InkDark;

        private RectTransform _brandLogoRect;
        private UnityEngine.UI.Image _brandLogoImage;
        private Sprite _logoTrSprite;
        private Sprite _logoEnSprite;
        private Sprite _ctaGradientSprite;
        private Sprite _shineBandSprite;
        private readonly List<Sprite> _runtimeBrandSprites = new List<Sprite>();

        private Sprite LoadBrandSprite(string resourcePath)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _runtimeBrandSprites.Add(sp);
            return sp;
        }

        /// <summary>Swaps the wordmark between TR (Bizim Dünyamız) and EN (Our World) and syncs header height cleanly.</summary>
        private void ApplyBrandLogoForLanguage()
        {
            if (_brandLogoImage == null) return;
            if (_logoTrSprite == null) _logoTrSprite = LoadBrandSprite("UI/Branding/ourworld_logo_tr");
            if (_logoEnSprite == null) _logoEnSprite = LoadBrandSprite("UI/Branding/ourworld_logo_en");

            Sprite target = IsEnglish() && _logoEnSprite != null ? _logoEnSprite : _logoTrSprite;
            bool hasLogo = target != null;
            _brandLogoImage.sprite = target;
            _brandLogoImage.enabled = hasLogo;

            float usedLogoH = 96f;
            if (hasLogo && _brandLogoRect != null)
            {
                float aspect = target.rect.width / Mathf.Max(1f, target.rect.height);
                float w = Mathf.Min(_activeLogoMaxWidth, _activeLogoMaxHeight * aspect);
                usedLogoH = w / Mathf.Max(0.1f, aspect);
                _brandLogoRect.sizeDelta = new Vector2(w, usedLogoH);
            }

            if (_brandTitleText != null) _brandTitleText.gameObject.SetActive(!hasLogo);
            if (_brandSubtitleText != null) _brandSubtitleText.gameObject.SetActive(!hasLogo);

            float eyebrowTopY = -(usedLogoH + 8f);
            if (_eyebrowRowRect != null)
            {
                _eyebrowRowRect.anchoredPosition = new Vector2(0f, eyebrowTopY);
            }
            if (_brandHeaderLayout != null)
            {
                _brandHeaderLayout.preferredHeight = usedLogoH + 82f;
            }
        }

        // =====================================================================
        // HUD PAUSE / MENU BUTTON INTEGRATION
        // =====================================================================

        private void InstallHudMenuButton()
        {
            if (_hud == null) return;

            _hud.SetLegacyTopRightUtilityVisible(false);

            Transform safeArea = _hud.transform.Find("SafeAreaRoot");
            Transform parent = safeArea != null ? safeArea : _hud.transform;

            if (parent.Find("Btn_MainMenu") != null) return;

            GameObject btnGo = CreateRoundedPanel("Btn_MainMenu", parent, _roundedCardSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -100f), new Vector2(72f, 46f),
                PanelGlass, addBorder: true);
            UnityEngine.UI.Shadow btnSh = btnGo.AddComponent<UnityEngine.UI.Shadow>();
            btnSh.effectColor = new Color(0f, 0f, 0f, 0.36f);
            btnSh.effectDistance = new Vector2(0f, -2f);

            UnityEngine.UI.Image bg = btnGo.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = true;

            UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() =>
            {
                if (IsOpen || IsTransitioning) return;
                if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) return;
                GameFeelAudio.PlayUiClick();
                OpenMenu(asPauseMenu: true, instant: false);
            });

            UiButtonFeedback fb = btnGo.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);

            GameObject iconGo = new GameObject("MenuIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            iconGo.transform.SetParent(btnGo.transform, false);
            RectTransform irt = (RectTransform)iconGo.transform;
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(9f, 0f);
            irt.sizeDelta = new Vector2(14f, 14f);
            UnityEngine.UI.Image iconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = _iconMenuBarsSprite;
            iconImg.color = AccentGold;
            iconImg.raycastTarget = false;

            _hudMenuButtonLabel = CreateText("Label", btnGo.transform, "Menü", 15, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
            RectTransform lrt = _hudMenuButtonLabel.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(24f, 2f);
            lrt.offsetMax = new Vector2(-4f, -2f);
            FitSingleLineText(_hudMenuButtonLabel, 11);
            _hudMenuButtonObj = btnGo;
        }

        // =====================================================================
        // UI HIERARCHY BUILDER (uGUI · Responsive Safe-Area + Aspect-Aware)
        // =====================================================================

        public const int MenuCanvasSortingOrder = 300;

        private void BuildMenuCanvas()
        {
            OurWorldUiKit.EnsureInitialized();
            _uiFont = OurWorldUiKit.BodyFont;

            _canvasObj = new GameObject("Canvas_OurWorld_MainMenu");
            _canvasObj.transform.SetParent(transform, false);

            _menuCanvas = _canvasObj.AddComponent<Canvas>();
            _menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _menuCanvas.sortingOrder = MenuCanvasSortingOrder;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();
            GameObject content = new GameObject("MenuContent", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(_canvasObj.transform, false);
            StretchFull((RectTransform)content.transform, 0f, 0f);
            _menuCanvasGroup = content.GetComponent<CanvasGroup>();

            // 1. Edge gradient scrims + Widescreen Anamorphic Cinema Letterbox framing
            GameObject leftScrim = new GameObject("Scrim_LeftGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            leftScrim.transform.SetParent(content.transform, false);
            RectTransform lrt = (RectTransform)leftScrim.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = new Vector2(0.58f, 1f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image lImg = leftScrim.GetComponent<UnityEngine.UI.Image>();
            lImg.sprite = _leftVignetteSprite;
            lImg.color = new Color(0.35f, 0.42f, 0.52f, 1f);
            lImg.raycastTarget = false;

            GameObject bottomScrim = new GameObject("Scrim_BottomGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bottomScrim.transform.SetParent(content.transform, false);
            RectTransform brt = (RectTransform)bottomScrim.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = new Vector2(1f, 0.24f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image bImg = bottomScrim.GetComponent<UnityEngine.UI.Image>();
            bImg.sprite = _bottomVignetteSprite;
            bImg.color = new Color(1f, 1f, 1f, 0.86f);
            bImg.raycastTarget = false;

            GameObject topScrim = new GameObject("Scrim_TopGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            topScrim.transform.SetParent(content.transform, false);
            RectTransform trt = (RectTransform)topScrim.transform;
            trt.anchorMin = new Vector2(0f, 0.84f);
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image tImg = topScrim.GetComponent<UnityEngine.UI.Image>();
            tImg.sprite = _topVignetteSprite;
            tImg.color = new Color(1f, 1f, 1f, 0.82f);
            tImg.raycastTarget = false;

            // Widescreen GTA Cinema Letterbox Bars (Top & Bottom)
            GameObject topCineBar = new GameObject("CinemaLetterbox_Top", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            topCineBar.transform.SetParent(content.transform, false);
            RectTransform tcRt = (RectTransform)topCineBar.transform;
            tcRt.anchorMin = new Vector2(0f, 1f);
            tcRt.anchorMax = new Vector2(1f, 1f);
            tcRt.pivot = new Vector2(0.5f, 1f);
            tcRt.anchoredPosition = Vector2.zero;
            tcRt.sizeDelta = new Vector2(0f, 28f);
            UnityEngine.UI.Image tcImg = topCineBar.GetComponent<UnityEngine.UI.Image>();
            tcImg.color = new Color(0.012f, 0.018f, 0.030f, 0.96f);
            tcImg.raycastTarget = false;
            OurWorldUiKit.AddDividerLine(topCineBar.transform, Vector2.zero, new Vector2(1f, 0f),
                Vector2.zero, new Vector2(0f, 1.5f), new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.42f));

            GameObject botCineBar = new GameObject("CinemaLetterbox_Bottom", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            botCineBar.transform.SetParent(content.transform, false);
            RectTransform bcRt = (RectTransform)botCineBar.transform;
            bcRt.anchorMin = new Vector2(0f, 0f);
            bcRt.anchorMax = new Vector2(1f, 0f);
            bcRt.pivot = new Vector2(0.5f, 0f);
            bcRt.anchoredPosition = Vector2.zero;
            bcRt.sizeDelta = new Vector2(0f, 24f);
            UnityEngine.UI.Image bcImg = botCineBar.GetComponent<UnityEngine.UI.Image>();
            bcImg.color = new Color(0.012f, 0.018f, 0.030f, 0.96f);
            bcImg.raycastTarget = false;
            OurWorldUiKit.AddDividerLine(botCineBar.transform, new Vector2(0f, 1f), Vector2.one,
                new Vector2(0f, -1.5f), Vector2.zero, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.42f));

            // Subtle vista transition cross-fade veil (prevents jarring hard camera cuts)
            GameObject flashGo = new GameObject("VistaTransitionFlash", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            flashGo.transform.SetParent(_canvasObj.transform, false);
            StretchFull((RectTransform)flashGo.transform, 0f, 0f);
            _vistaFlashScrim = flashGo.GetComponent<UnityEngine.UI.Image>();
            _vistaFlashScrim.color = new Color(0.020f, 0.075f, 0.130f, 0f);
            _vistaFlashScrim.raycastTarget = false;
            flashGo.SetActive(false);

            // 2. Safe-Area container for all interactive content
            GameObject safeRoot = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safeRoot.transform.SetParent(content.transform, false);
            _safeAreaRect = (RectTransform)safeRoot.transform;
            StretchFull(_safeAreaRect, 0f, 0f);
            safeRoot.AddComponent<SafeAreaFitter>();

            BuildLeftHeroRail(_safeAreaRect);
            BuildRightWorldInfo(_safeAreaRect);
            BuildDrawerHost(_safeAreaRect);
            ApplyMenuResponsiveLayout();
        }

        private void BuildLeftHeroRail(Transform parent)
        {
            GameObject rail = new GameObject("LeftHeroRail", typeof(RectTransform));
            rail.transform.SetParent(parent, false);
            _leftRailRect = (RectTransform)rail.transform;
            _leftRailRect.anchorMin = new Vector2(0f, 0f);
            _leftRailRect.anchorMax = new Vector2(0f, 1f);
            _leftRailRect.pivot = new Vector2(0f, 0.5f);
            _leftRailRect.anchoredPosition = Vector2.zero;
            _leftRailRect.sizeDelta = new Vector2(432f, 0f);

            // Clean minimal vertical flow column inside LeftHeroRail
            GameObject colGo = new GameObject("LeftContentColumn", typeof(RectTransform));
            colGo.transform.SetParent(rail.transform, false);
            RectTransform colRt = (RectTransform)colGo.transform;
            colRt.anchorMin = Vector2.zero;
            colRt.anchorMax = Vector2.one;
            colRt.offsetMin = new Vector2(58f, 56f);
            colRt.offsetMax = new Vector2(-20f, -76f);

            _leftColumnLayout = colGo.AddComponent<VerticalLayoutGroup>();
            _leftColumnLayout.spacing = 12f;
            _leftColumnLayout.childAlignment = TextAnchor.UpperLeft;
            _leftColumnLayout.childControlWidth = true;
            _leftColumnLayout.childControlHeight = true;
            _leftColumnLayout.childForceExpandWidth = true;
            _leftColumnLayout.childForceExpandHeight = false;

            // --- 1. Brand Header (Official Wordmark + Contrast Halo + Location Eyebrow) ---
            GameObject header = new GameObject("BrandHeader", typeof(RectTransform));
            header.transform.SetParent(colGo.transform, false);
            _brandHeaderLayout = header.AddComponent<LayoutElement>();
            _brandHeaderLayout.preferredHeight = 166f;

            // Soft radial dark halo behind logo so white "BİZİM" letters pop against bright clouds
            GameObject haloGo = new GameObject("LogoBackdropHalo", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            haloGo.transform.SetParent(header.transform, false);
            RectTransform haloRt = (RectTransform)haloGo.transform;
            haloRt.anchorMin = new Vector2(0f, 1f);
            haloRt.anchorMax = new Vector2(1f, 1f);
            haloRt.pivot = new Vector2(0.5f, 1f);
            haloRt.anchoredPosition = new Vector2(-12f, 24f);
            haloRt.sizeDelta = new Vector2(64f, 190f);
            UnityEngine.UI.Image haloImg = haloGo.GetComponent<UnityEngine.UI.Image>();
            haloImg.sprite = _radialBackdropSprite;
            haloImg.color = Color.white;
            haloImg.raycastTarget = false;

            GameObject logoGo = new GameObject("BrandLogo", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            logoGo.transform.SetParent(header.transform, false);
            _brandLogoRect = (RectTransform)logoGo.transform;
            _brandLogoRect.anchorMin = new Vector2(0f, 1f);
            _brandLogoRect.anchorMax = new Vector2(0f, 1f);
            _brandLogoRect.pivot = new Vector2(0f, 1f);
            _brandLogoRect.anchoredPosition = Vector2.zero;
            _brandLogoRect.sizeDelta = new Vector2(DefaultLogoMaxWidth, DefaultLogoMaxHeight);
            _brandLogoImage = logoGo.GetComponent<UnityEngine.UI.Image>();
            _brandLogoImage.preserveAspect = true;
            _brandLogoImage.raycastTarget = false;

            // Text fallback (only visible when logo textures are missing)
            _brandTitleText = CreateText("BrandTitle", header.transform, "BİZİM DÜNYAMIZ",
                46, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft, addShadow: true);
            OurWorldUiKit.UseDisplayFont(_brandTitleText);
            PlaceTopLeft(_brandTitleText.rectTransform, 0f, -10f, 460f, 58f);

            _brandSubtitleText = CreateText("BrandSubtitle", header.transform, "Yaşayan Açık Dünya · Mahalle Yaşamı",
                18, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft, addShadow: true);
            PlaceTopLeft(_brandSubtitleText.rectTransform, 2f, -72f, 460f, 26f);

            // Location Eyebrow Row + Inline Pause Badge directly under logo
            GameObject eyebrowRow = new GameObject("EyebrowRow", typeof(RectTransform));
            eyebrowRow.transform.SetParent(header.transform, false);
            _eyebrowRowRect = (RectTransform)eyebrowRow.transform;
            _eyebrowRowRect.anchorMin = new Vector2(0f, 1f);
            _eyebrowRowRect.anchorMax = new Vector2(1f, 1f);
            _eyebrowRowRect.pivot = new Vector2(0f, 1f);
            _eyebrowRowRect.anchoredPosition = new Vector2(0f, -(DefaultLogoMaxHeight + 8f));
            _eyebrowRowRect.sizeDelta = new Vector2(0f, 28f);

            GameObject leadLine = CreateRoundedPanel("EyebrowLead", eyebrowRow.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f, 0f), new Vector2(26f, 4f), AccentGold, addBorder: false);
            leadLine.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Simple;

            _eyebrowText = CreateText("Eyebrow", eyebrowRow.transform, "İSTANBUL  ·  KUZEYYAKA  ·  AÇIK DÜNYA",
                16, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft, addShadow: true);
            RectTransform eyRt = _eyebrowText.rectTransform;
            eyRt.anchorMin = Vector2.zero;
            eyRt.anchorMax = Vector2.one;
            eyRt.offsetMin = new Vector2(38f, 0f);
            eyRt.offsetMax = new Vector2(-156f, 0f);
            FitSingleLineText(_eyebrowText, 11);

            _pauseBadgeObj = CreateRoundedPanel("PauseBadge", eyebrowRow.transform, _pillSprite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0f), new Vector2(148f, 26f),
                BadgeExploreBg, addBorder: false);
            AddOutlineOverlay(_pauseBadgeObj.transform, new Color(0.98f, 0.76f, 0.28f, 0.78f), _pillOutlineSprite);
            _pauseBadgeText = CreateText("Label", _pauseBadgeObj.transform, "●  DURAKLATILDI", 13, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            StretchFull(_pauseBadgeText.rectTransform, 6f, 0f);
            _pauseBadgeObj.SetActive(false);

            ApplyBrandLogoForLanguage();

            // --- 2. Primary Hero CTA ("HİKÂYEYE BAŞLA") — Sleek Single-Line Button ---
            GameObject playCard = new GameObject("PlayCard", typeof(RectTransform));
            playCard.transform.SetParent(colGo.transform, false);
            ((RectTransform)playCard.transform).sizeDelta = new Vector2(0f, 74f);
            _playCardLayout = playCard.AddComponent<LayoutElement>();
            _playCardLayout.preferredHeight = 74f;

            OurWorldUiKit.AddCardDropShadow(playCard.transform, spread: 20f, offsetY: -8f, alpha: 0.46f);

            GameObject playGo = CreateRoundedPanel("Btn_PrimaryPlay", playCard.transform, _ctaGradientSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, addBorder: false);
            UnityEngine.UI.Image ctaRim = AddOutlineOverlay(playGo.transform, new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.80f));

            UnityEngine.UI.Image playImg = playGo.GetComponent<UnityEngine.UI.Image>();
            playImg.raycastTarget = true;
            _primaryPlayBtn = playGo.AddComponent<UnityEngine.UI.Button>();
            _primaryPlayBtn.targetGraphic = playImg;
            _primaryPlayBtn.transition = Selectable.Transition.None;
            _primaryPlayBtn.onClick.AddListener(ResumeOrEnterWorld);

            // Compact left circular play emblem
            GameObject playGlyphBg = CreateRoundedPanel("PlayGlyphCircle", playGo.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 4f), new Vector2(50f, 50f), CtaInk, addBorder: false);
            CreateCenteredIcon("PlayIcon", playGlyphBg.transform, _iconPlaySprite, 20f, AccentGold);

            _primaryPlayLabel = CreateText("Title", playGo.transform, "OYUNA BAŞLA", 29, FontStyle.Bold, CtaInk, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_primaryPlayLabel);
            RectTransform playTitleRt = _primaryPlayLabel.rectTransform;
            playTitleRt.anchorMin = Vector2.zero;
            playTitleRt.anchorMax = Vector2.one;
            playTitleRt.pivot = new Vector2(0.5f, 0.5f);
            playTitleRt.offsetMin = new Vector2(84f, 8f);
            playTitleRt.offsetMax = new Vector2(-24f, 0f);
            FitSingleLineText(_primaryPlayLabel, 17);

            // Keep sublabel & chip hidden so CTA stays clean and uncluttered
            _primaryPlaySubLabel = CreateText("Sub", playGo.transform, "", 13, FontStyle.Bold,
                new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.72f), TextAnchor.MiddleLeft);
            _primaryPlaySubLabel.gameObject.SetActive(false);

            GameObject playChipGo = CreateRoundedPanel("PlayActionChip", playGo.transform, _pillSprite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(74f, 34f),
                new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.14f), addBorder: false);
            _primaryPlayChipLabel = CreateText("ChipLabel", playChipGo.transform, "›", 15, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            StretchFull(_primaryPlayChipLabel.rectTransform, 4f, 0f);
            playChipGo.SetActive(false);

            UiButtonFeedback playFb = playGo.AddComponent<UiButtonFeedback>();
            playFb.Configure(_primaryPlayBtn, playImg);
            playFb.SetHoverScale(1.02f, 0.96f);
            playFb.ConfigureHoverAccent(null, slidePx: 0f, rimGraphic: ctaRim,
                rimHoverColor: CtaInk);

            // --- 3. Section Separator (hidden for calm, minimal hierarchy) ---
            GameObject secRow = new GameObject("SectionDividerRow", typeof(RectTransform));
            secRow.transform.SetParent(colGo.transform, false);
            LayoutElement secLe = secRow.AddComponent<LayoutElement>();
            secLe.preferredHeight = 4f;
            _sectionLabelText = CreateText("SectionLabel", secRow.transform, "", 12, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);
            secRow.SetActive(false);

            // --- 4. Clean GTA Navigation Stack (Zero Teleport Menus — Pure Exploration & GPS!) ---
            (_navDistrictsBtn, _navDistrictsBg, _navDistrictsRim, _navDistrictsLabel, _navDistrictsSubLabel, _navDistrictsLayout) =
                CreateMenuNavCard(
                    "Btn_Districts", colGo.transform, _iconPinSprite, AccentTeal,
                    "Keşif & GPS", "",
                    () => OpenDrawer(MenuDrawer.Districts));

            Sprite sportsTrophyIcon = OurWorldUiKit.IconSports != null ? OurWorldUiKit.IconSports : _iconPlaySprite;
            (_navSportsBtn, _navSportsBg, _navSportsRim, _navSportsLabel, _navSportsSubLabel, _navSportsLayout) =
                CreateMenuNavCard(
                    "Btn_Sports", colGo.transform, sportsTrophyIcon, AccentMint,
                    "Spor & Arena", "",
                    () => OpenDrawer(MenuDrawer.Sports));
            // Keep Sports drawer reachable programmatically for UI tests while keeping the main GTA rail uncluttered (4 core items)
            if (_navSportsBtn != null) _navSportsBtn.gameObject.SetActive(false);

            (_navSimulationsBtn, _navSimulationsBg, _navSimulationsRim, _navSimulationsLabel, _navSimulationsSubLabel, _navSimulationsLayout) =
                CreateMenuNavCard(
                    "Btn_Simulations", colGo.transform, OurWorldUiKit.IconSteeringWheel, AccentGold,
                    "İşler & Kariyer", "",
                    () => OpenDrawer(MenuDrawer.Simulations));

            (_navSettingsBtn, _navSettingsBg, _navSettingsRim, _navSettingsLabel, _navSettingsSubLabel, _navSettingsLayout) =
                CreateMenuNavCard(
                    "Btn_Settings", colGo.transform, OurWorldUiKit.IconMechanic, AccentSky,
                    "Ayarlar", "",
                    () => OpenDrawer(MenuDrawer.Settings));

            // --- 5. Subtle 2-Chip Utility Row (Store & Language / Phone Map) ---
            GameObject utilRow = new GameObject("UtilityRow", typeof(RectTransform));
            utilRow.transform.SetParent(colGo.transform, false);
            _utilityRowLayout = utilRow.AddComponent<LayoutElement>();
            _utilityRowLayout.preferredHeight = 44f;
            _utilityRowLayout.flexibleHeight = 0;
            _utilityRowLayout.minHeight = 0;

            HorizontalLayoutGroup uhlg = utilRow.AddComponent<HorizontalLayoutGroup>();
            uhlg.spacing = 8f;
            uhlg.childControlWidth = true;
            uhlg.childControlHeight = true;
            uhlg.childForceExpandWidth = true;
            uhlg.childForceExpandHeight = true;

            (_navWhatsNewBtn, _, _navWhatsNewLabel) = CreateUtilityPillButton(
                "Btn_WhatsNew", utilRow.transform, _iconSparkleSprite, AccentGold, "Mağaza",
                HandleOpenStore);

            (_navGuideBtn, _navGuideIcon, _navGuideLabel) = CreateUtilityPillButton(
                "Btn_TownGuideOrLang", utilRow.transform, _iconGlobeLangSprite, AccentTeal, "Türkçe",
                HandleUtilitySecondaryClicked);

            // --- Minimal Version Caption (Bottom-Left) ---
            string version = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version;
            _footerText = CreateText("FooterVersion", rail.transform, $"v{version}",
                12, FontStyle.Normal, new Color(TextMuted.r, TextMuted.g, TextMuted.b, 0.65f), TextAnchor.MiddleLeft, addShadow: true);
            RectTransform frt = _footerText.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0f, 0f);
            frt.anchoredPosition = new Vector2(58f, 32f);
            frt.sizeDelta = new Vector2(-56f, 20f);
        }

        private (UnityEngine.UI.Button btn, UnityEngine.UI.Image bg, UnityEngine.UI.Image rim, UnityEngine.UI.Text lbl, UnityEngine.UI.Text sub, LayoutElement le)
            CreateMenuNavCard(
                string name, Transform parent, Sprite iconSprite, Color iconAccent,
                string defaultLabel, string defaultSubtitle, Action onClick, bool preserveFullColorIcon = false)
        {
            GameObject go = CreateRoundedPanel(name, parent, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 54f), PanelGlass, addBorder: false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 54f;

            UnityEngine.UI.Image rim = AddOutlineOverlay(go.transform, NavRim);

            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Compact tinted icon chip on left
            Color chipCol = preserveFullColorIcon ? new Color(0.05f, 0.10f, 0.17f, 0.96f) : iconAccent;
            GameObject chip = CreateRoundedPanel("IconChip", go.transform, _roundedCardSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(13f, 0f), new Vector2(46f, 46f), chipCol, addBorder: preserveFullColorIcon);
            CreateCenteredIcon("Icon", chip.transform, iconSprite, preserveFullColorIcon ? 40f : 30f, preserveFullColorIcon ? Color.white : CtaInk);

            UnityEngine.UI.Text lbl = CreateText("Label", go.transform, defaultLabel, 23, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            RectTransform lrt = lbl.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.offsetMin = new Vector2(74f, 0f);
            lrt.offsetMax = new Vector2(-46f, 0f);
            FitSingleLineText(lbl, 14);

            // Keep sublabel inactive for calm single-line navigation
            UnityEngine.UI.Text sub = CreateText("SubLabel", go.transform, defaultSubtitle, 12, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
            sub.gameObject.SetActive(false);

            UnityEngine.UI.Text chev = CreateText("Chevron", go.transform, "›", 26, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            RectTransform crt = chev.rectTransform;
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-20f, 1f);
            crt.sizeDelta = new Vector2(22f, 36f);

            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);
            fb.SetHoverScale(1.016f, 0.96f);
            fb.ConfigureHoverAccent(crt, slidePx: 3f, rimGraphic: rim,
                rimHoverColor: iconAccent);

            return (btn, bg, rim, lbl, sub, le);
        }

        private (UnityEngine.UI.Button btn, UnityEngine.UI.Image iconImg, UnityEngine.UI.Text lbl) CreateUtilityPillButton(
            string name, Transform parent, Sprite iconSprite, Color accent, string defaultLabel, Action onClick)
        {
            GameObject go = CreateRoundedPanel(name, parent, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, PanelGlass, addBorder: false);
            UnityEngine.UI.Image rim = AddOutlineOverlay(go.transform, BorderSubtle);

            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject chip = CreateRoundedPanel("IconDot", go.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(32f, 32f),
                accent, addBorder: false);
            UnityEngine.UI.Image iconImg = CreateCenteredIcon("Icon", chip.transform, iconSprite, 20f, CtaInk);

            UnityEngine.UI.Text lbl = CreateText("Label", go.transform, defaultLabel, 19, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            RectTransform lrt = lbl.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(52f, 0f);
            lrt.offsetMax = new Vector2(-10f, 0f);
            FitSingleLineText(lbl, 12);

            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);
            fb.SetHoverScale(1.02f, 0.95f);
            fb.ConfigureHoverAccent(null, 0f, rimGraphic: rim,
                rimHoverColor: new Color(accent.r, accent.g, accent.b, 0.65f));

            return (btn, iconImg, lbl);
        }

        private void BuildRightWorldInfo(Transform parent)
        {
            _rightInfoRoot = new GameObject("RightWorldInfo", typeof(RectTransform));
            _rightInfoRoot.transform.SetParent(parent, false);
            StretchFull((RectTransform)_rightInfoRoot.transform, 0f, 0f);
            _rightInfoGroup = _rightInfoRoot.AddComponent<CanvasGroup>();

            // The location and weather travel together when the camera cycles.
            GameObject topPill = CreateRoundedPanel("LiveVistaCard", _rightInfoRoot.transform, _roundedCardSprite,
                Vector2.right, Vector2.right, Vector2.right, new Vector2(-42,42), new Vector2(530,102), PanelGlass, addBorder:true);
            _topVistaCardRect = (RectTransform)topPill.transform;
            CreateCompactIconButton("Btn_VistaPrev", topPill.transform, "‹", new Vector2(15,0), false, () => CycleVista(-1));
            CreateCompactIconButton("Btn_VistaNext", topPill.transform, "›", new Vector2(-15,0), true, () => CycleVista(1));

            UnityEngine.UI.Text Caption(string id, int size, Color tint, Vector2 min, Vector2 max, float left, float right)
            {
                var t = CreateText(id,topPill.transform,"",size,FontStyle.Bold,tint,TextAnchor.MiddleLeft);
                var r = t.rectTransform;
                r.anchorMin=min;
                r.anchorMax=max;
                r.offsetMin=new Vector2(left,0);
                r.offsetMax=new Vector2(-right,0);
                FitSingleLineText(t,14);
                return t;
            }
            _liveClockText=Caption("Time",18,AccentGold,new Vector2(0,.52f),new Vector2(0,.91f),87,-152);
            _liveWeatherText=Caption("Weather",17,TextSecondary,new Vector2(0,.52f),new Vector2(1,.91f),161,78);
            _vistaNameText=Caption("VistaName",24,TextPrimary,new Vector2(0,.11f),new Vector2(1,.57f),87,82);
            // Ultra-thin bottom camera-tour progress line
            GameObject progTrack = CreateRoundedPanel("VistaProgressTrack", topPill.transform, _pillSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 2f), new Vector2(-28f, 2f), new Color(1f, 1f, 1f, 0.06f), addBorder: false);
            GameObject progFillGo = CreateRoundedPanel("Fill", progTrack.transform, _pillSprite,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.72f), addBorder: false);
            StretchFull((RectTransform)progFillGo.transform, 0f, 0f);
            _vistaProgressFill = progFillGo.GetComponent<UnityEngine.UI.Image>();
            _vistaProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _vistaProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _vistaProgressFill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            _vistaProgressFill.fillAmount = 0f;

            // Keep bottom-right space completely open so the live 3D Sultanbeyli vista breathes!
            GameObject profileCard = new GameObject("BottomRight_WorldProfileCard", typeof(RectTransform));
            profileCard.transform.SetParent(_rightInfoRoot.transform, false);
            _bottomProfileCardRect = (RectTransform)profileCard.transform;
            profileCard.SetActive(false);
        }

        private (UnityEngine.UI.Text cap, UnityEngine.UI.Text val) CreateStatTile(
            Transform parent, string name, string caption, string value, Color valueColor)
        {
            GameObject tile = CreateRoundedPanel(name, parent, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, CardSurface, addBorder: true);

            UnityEngine.UI.Text cap = CreateText("Caption", tile.transform, caption, 13, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);
            RectTransform capRt = cap.rectTransform;
            capRt.anchorMin = new Vector2(0f, 0.5f);
            capRt.anchorMax = new Vector2(1f, 1f);
            capRt.offsetMin = new Vector2(14f, 0f);
            capRt.offsetMax = new Vector2(-10f, -5f);

            UnityEngine.UI.Text val = CreateText("Value", tile.transform, value, 21, FontStyle.Bold, valueColor, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(val);
            RectTransform valRt = val.rectTransform;
            valRt.anchorMin = new Vector2(0f, 0f);
            valRt.anchorMax = new Vector2(1f, 0.55f);
            valRt.offsetMin = new Vector2(14f, 4f);
            valRt.offsetMax = new Vector2(-10f, 2f);

            return (cap, val);
        }

        private void CreateCompactIconButton(string name, Transform parent, string glyph, Vector2 anchoredPos, bool isRightAnchored, Action onClick)
        {
            Vector2 anchor = isRightAnchored ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
            GameObject go = CreateRoundedPanel(name, parent, _pillSprite,
                anchor, anchor, anchor,
                anchoredPos, new Vector2(54f, 54f), CardSurface, addBorder: true);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, img);
            fb.SetHoverScale(1.06f, 0.92f);

            UnityEngine.UI.Text txt = CreateText("Glyph", go.transform, glyph, 32, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
            StretchFull(txt.rectTransform, 0f, 0f);
        }

        // =====================================================================
        // RESPONSIVE MULTI-SCREEN ADAPTER (21:9, 19.5:9 PHONES, 16:9, 16:10, 4:3)
        // =====================================================================
        public void ApplyMenuResponsiveLayout()
        {
            if (_safeAreaRect == null) return;
            Canvas.ForceUpdateCanvases();

            Vector2 safe = _safeAreaRect.rect.size;
            if (safe.x < 200f || safe.y < 200f)
            {
                safe = new Vector2(1920f, 1080f);
            }
            _lastSafeRectSize = safe;

            bool tablet = ResponsiveTabletLayout.IsTabletLayoutActive;
            bool compactH = safe.y < 915f;
            bool veryCompactH = safe.y < 820f;
            float leftW = Mathf.Clamp(safe.x * 0.315f, 445f, 566f);

            if (_leftRailRect != null)
            {
                _leftRailRect.sizeDelta = new Vector2(leftW, 0f);
            }

            _activeLogoMaxWidth = Mathf.Clamp(leftW - 78f, 312f, 488f);
            _activeLogoMaxHeight = veryCompactH ? 100f : (compactH ? 119f : 148f);
            ApplyBrandLogoForLanguage();

            if (_leftColumnLayout != null)
            {
                _leftColumnLayout.spacing = veryCompactH ? 8f : (compactH ? 10f : 13f);
            }
            if (_playCardLayout != null)
            {
                _playCardLayout.preferredHeight = veryCompactH ? 74f : (compactH ? 82f : 90f);
            }

            float navH = veryCompactH ? 60f : (compactH ? 69f : 77f);
            if (_navDistrictsLayout != null) _navDistrictsLayout.preferredHeight = navH;
            if (_navSportsLayout != null) _navSportsLayout.preferredHeight = navH;
            if (_navSimulationsLayout != null) _navSimulationsLayout.preferredHeight = navH;
            if (_navSettingsLayout != null) _navSettingsLayout.preferredHeight = navH;
            if (_utilityRowLayout != null) _utilityRowLayout.preferredHeight = veryCompactH ? 50f : (tablet ? 70f : 62f);

            // Lower-right camera controls
            if (_topVistaCardRect != null)
            {
                float pillW = Mathf.Clamp(safe.x * 0.34f, 472f, 570f);
                _topVistaCardRect.sizeDelta = new Vector2(pillW, compactH ? 90f : 102f);
            }

            // Right Drawer Host + 2-column Grids (kept < 900w so ResponsiveTabletLayout never double-scales it off-screen, and inset cleanly between cinema letterbox bars)
            if (_drawerHostRect != null)
            {
                float availDrawerW = safe.x - leftW - 72f;
                float drawerW = Mathf.Clamp(availDrawerW, 470f, tablet ? 880f : 756f);
                float drawerH = Mathf.Clamp(safe.y - 96f, 500f, tablet ? 860f : 790f);
                _drawerHostRect.sizeDelta = new Vector2(drawerW, drawerH);
                _drawerHostRect.localScale = Vector3.one;
                foreach (HorizontalLayoutGroup seg in _drawerHostRect.GetComponentsInChildren<HorizontalLayoutGroup>(true))
                {
                    if (seg.name != "Segments") continue;
                    var segRect = (RectTransform)seg.transform; var rowRect = (RectTransform)segRect.parent;
                    segRect.sizeDelta = new Vector2(segRect.sizeDelta.x, tablet ? 64f : 44f);
                    if (rowRect.name.StartsWith("Row_") && rowRect.sizeDelta.y < 80f) rowRect.sizeDelta = new Vector2(rowRect.sizeDelta.x, tablet ? 78f : 64f);
                }

                if (_districtsGridLayout != null)
                {
                    float dColW = Mathf.Floor((drawerW - 60f - 18f) * 0.5f);
                    _districtsGridLayout.cellSize = new Vector2(Mathf.Max(200f, dColW), 190f);
                }
                if (_simulationsGrid != null)
                {
                    bool two = drawerW >= 600f;
                    _simulationsGrid.constraintCount = two ? 2 : 1;
                    float simW = two ? (drawerW - 54f - _simulationsGrid.spacing.x) * 0.5f : drawerW - 54f;
                    _simulationsGrid.cellSize = new Vector2(Mathf.Floor(simW), 206f);
                }
                if (_sportsGridLayout != null)
                {
                    float sColW = Mathf.Floor((drawerW - 60f - 18f) * 0.5f);
                    float sRowH = Mathf.Clamp((drawerH - 250f) / 3f, 132f, 196f);
                    _sportsGridLayout.cellSize = new Vector2(Mathf.Max(200f, sColW), sRowH);
                }
            }
            ResponsiveTabletLayout.GrowTouchAreas(_safeAreaRect);
        }
    }
}
