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
        private static readonly Color CtaInk = new Color(0.08f, 0.055f, 0.02f, 1f);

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
                _brandHeaderLayout.preferredHeight = usedLogoH + 36f;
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
                new Vector2(-24f, -114f), new Vector2(176f, 70f),
                new Color(0.055f, 0.082f, 0.130f, 0.92f), addBorder: true);
            UnityEngine.UI.Shadow btnSh = btnGo.AddComponent<UnityEngine.UI.Shadow>();
            btnSh.effectColor = new Color(0f, 0f, 0f, 0.42f);
            btnSh.effectDistance = new Vector2(0f, -3f);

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
            irt.anchoredPosition = new Vector2(20f, 0f);
            irt.sizeDelta = new Vector2(28f, 28f);
            UnityEngine.UI.Image iconImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            iconImg.sprite = _iconMenuBarsSprite;
            iconImg.color = AccentTeal;
            iconImg.raycastTarget = false;

            _hudMenuButtonLabel = CreateText("Label", btnGo.transform, "Menü", 22, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            RectTransform lrt = _hudMenuButtonLabel.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(60f, 0f);
            lrt.offsetMax = new Vector2(-12f, 0f);
            _hudMenuButtonObj = btnGo;
        }

        // =====================================================================
        // UI HIERARCHY BUILDER (uGUI · Responsive Safe-Area + Aspect-Aware)
        // =====================================================================

        private void BuildMenuCanvas()
        {
            OurWorldUiKit.EnsureInitialized();
            _uiFont = OurWorldUiKit.BodyFont;

            _canvasObj = new GameObject("Canvas_OurWorld_MainMenu");
            _canvasObj.transform.SetParent(transform, false);

            _menuCanvas = _canvasObj.AddComponent<Canvas>();
            _menuCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _menuCanvas.sortingOrder = 300;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();
            _menuCanvasGroup = _canvasObj.AddComponent<CanvasGroup>();

            // 1. Full-bleed atmospheric gradient scrims (frame the live 3D Sultanbeyli showcase cleanly)
            GameObject leftScrim = new GameObject("Scrim_LeftGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            leftScrim.transform.SetParent(_canvasObj.transform, false);
            RectTransform lrt = (RectTransform)leftScrim.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = new Vector2(0.68f, 1f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image lImg = leftScrim.GetComponent<UnityEngine.UI.Image>();
            lImg.sprite = _leftVignetteSprite;
            lImg.color = Color.white;
            lImg.raycastTarget = false;

            GameObject bottomScrim = new GameObject("Scrim_BottomGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bottomScrim.transform.SetParent(_canvasObj.transform, false);
            RectTransform brt = (RectTransform)bottomScrim.transform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = new Vector2(1f, 0.34f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image bImg = bottomScrim.GetComponent<UnityEngine.UI.Image>();
            bImg.sprite = _bottomVignetteSprite;
            bImg.color = Color.white;
            bImg.raycastTarget = false;

            GameObject topScrim = new GameObject("Scrim_TopGradient", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            topScrim.transform.SetParent(_canvasObj.transform, false);
            RectTransform trt = (RectTransform)topScrim.transform;
            trt.anchorMin = new Vector2(0f, 0.78f);
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image tImg = topScrim.GetComponent<UnityEngine.UI.Image>();
            tImg.sprite = _topVignetteSprite;
            tImg.color = Color.white;
            tImg.raycastTarget = false;

            // Subtle vista transition cross-fade veil (prevents jarring hard camera cuts)
            GameObject flashGo = new GameObject("VistaTransitionFlash", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            flashGo.transform.SetParent(_canvasObj.transform, false);
            StretchFull((RectTransform)flashGo.transform, 0f, 0f);
            _vistaFlashScrim = flashGo.GetComponent<UnityEngine.UI.Image>();
            _vistaFlashScrim.color = new Color(0.016f, 0.028f, 0.056f, 0f);
            _vistaFlashScrim.raycastTarget = false;
            flashGo.SetActive(false);

            // 2. Safe-Area container for all interactive content
            GameObject safeRoot = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safeRoot.transform.SetParent(_canvasObj.transform, false);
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
            _leftRailRect.sizeDelta = new Vector2(548f, 0f);

            // Single unified vertical flow column inside LeftHeroRail so Header, Hero CTA, Nav Cards & Utility Row never overlap!
            GameObject colGo = new GameObject("LeftContentColumn", typeof(RectTransform));
            colGo.transform.SetParent(rail.transform, false);
            RectTransform colRt = (RectTransform)colGo.transform;
            colRt.anchorMin = Vector2.zero;
            colRt.anchorMax = Vector2.one;
            colRt.offsetMin = new Vector2(40f, 52f);
            colRt.offsetMax = new Vector2(-24f, -26f);

            _leftColumnLayout = colGo.AddComponent<VerticalLayoutGroup>();
            _leftColumnLayout.spacing = 12f;
            _leftColumnLayout.childAlignment = TextAnchor.UpperLeft;
            _leftColumnLayout.childControlWidth = true;
            _leftColumnLayout.childControlHeight = false;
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

            _eyebrowText = CreateText("Eyebrow", eyebrowRow.transform, "İSTANBUL  ·  SULTANBEYLİ  ·  HAMİDİYE",
                14, FontStyle.Bold, new Color(0.99f, 0.87f, 0.56f, 1f), TextAnchor.MiddleLeft, addShadow: true);
            RectTransform eyRt = _eyebrowText.rectTransform;
            eyRt.anchorMin = Vector2.zero;
            eyRt.anchorMax = Vector2.one;
            eyRt.offsetMin = new Vector2(40f, 0f);
            eyRt.offsetMax = new Vector2(-150f, 0f);

            _pauseBadgeObj = CreateRoundedPanel("PauseBadge", eyebrowRow.transform, _pillSprite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0f), new Vector2(148f, 26f),
                BadgeExploreBg, addBorder: false);
            AddOutlineOverlay(_pauseBadgeObj.transform, new Color(0.98f, 0.76f, 0.28f, 0.78f), _pillOutlineSprite);
            _pauseBadgeText = CreateText("Label", _pauseBadgeObj.transform, "●  DURAKLATILDI", 13, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            StretchFull(_pauseBadgeText.rectTransform, 6f, 0f);
            _pauseBadgeObj.SetActive(false);

            ApplyBrandLogoForLanguage();

            // --- 2. Primary Hero CTA ("OYUNA BAŞLA") ---
            GameObject playCard = new GameObject("PlayCard", typeof(RectTransform));
            playCard.transform.SetParent(colGo.transform, false);
            ((RectTransform)playCard.transform).sizeDelta = new Vector2(0f, 100f);
            _playCardLayout = playCard.AddComponent<LayoutElement>();
            _playCardLayout.preferredHeight = 100f;

            OurWorldUiKit.AddCardDropShadow(playCard.transform, spread: 24f, offsetY: -10f, alpha: 0.54f);

            GameObject glowGo = new GameObject("CtaGlow", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            glowGo.transform.SetParent(playCard.transform, false);
            RectTransform glowRt = (RectTransform)glowGo.transform;
            glowRt.anchorMin = Vector2.zero;
            glowRt.anchorMax = Vector2.one;
            glowRt.offsetMin = new Vector2(-24f, -26f);
            glowRt.offsetMax = new Vector2(24f, 18f);
            UnityEngine.UI.Image glowImg = glowGo.GetComponent<UnityEngine.UI.Image>();
            glowImg.sprite = OurWorldUiKit.DropShadowSprite;
            glowImg.type = UnityEngine.UI.Image.Type.Sliced;
            glowImg.color = new Color(1f, 0.68f, 0.16f, 0.44f);
            glowImg.raycastTarget = false;

            GameObject playGo = CreateRoundedPanel("Btn_PrimaryPlay", playCard.transform, _ctaGradientSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, addBorder: false);
            UnityEngine.UI.Image ctaRim = AddOutlineOverlay(playGo.transform, new Color(1f, 0.96f, 0.80f, 0.78f));

            UnityEngine.UI.Image playImg = playGo.GetComponent<UnityEngine.UI.Image>();
            playImg.raycastTarget = true;
            _primaryPlayBtn = playGo.AddComponent<UnityEngine.UI.Button>();
            _primaryPlayBtn.targetGraphic = playImg;
            _primaryPlayBtn.transition = Selectable.Transition.None;
            _primaryPlayBtn.onClick.AddListener(ResumeOrEnterWorld);

            // Light sweep clipped to the rounded CTA card shape
            GameObject shineMask = CreateRoundedPanel("ShineMask", playGo.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.white, addBorder: false);
            StretchFull((RectTransform)shineMask.transform, 0f, 0f);
            UnityEngine.UI.Mask sm = shineMask.AddComponent<UnityEngine.UI.Mask>();
            sm.showMaskGraphic = false;
            GameObject shineGo = new GameObject("Shine", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            shineGo.transform.SetParent(shineMask.transform, false);
            RectTransform shineRt = (RectTransform)shineGo.transform;
            shineRt.anchorMin = new Vector2(0f, 0.5f);
            shineRt.anchorMax = new Vector2(0f, 0.5f);
            shineRt.pivot = new Vector2(0.5f, 0.5f);
            shineRt.sizeDelta = new Vector2(92f, 220f);
            shineRt.localRotation = Quaternion.Euler(0f, 0f, -22f);
            UnityEngine.UI.Image shineImg = shineGo.GetComponent<UnityEngine.UI.Image>();
            shineImg.sprite = _shineBandSprite;
            shineImg.color = new Color(1f, 1f, 1f, 0.56f);
            shineImg.raycastTarget = false;
            MenuCtaShine shine = playCard.AddComponent<MenuCtaShine>();
            shine.Configure(shineRt, (RectTransform)playGo.transform, glowImg);

            // Left circular play emblem with gold inner ring
            GameObject playGlyphBg = CreateRoundedPanel("PlayGlyphCircle", playGo.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(62f, 62f), CtaInk, addBorder: false);
            AddOutlineOverlay(playGlyphBg.transform, new Color(1f, 0.86f, 0.42f, 0.55f), _pillOutlineSprite);
            CreateCenteredIcon("PlayIcon", playGlyphBg.transform, _iconPlaySprite, 25f, AccentGold);

            _primaryPlayLabel = CreateText("Title", playGo.transform, "OYUNA BAŞLA", 29, FontStyle.Bold, CtaInk, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_primaryPlayLabel);
            RectTransform playTitleRt = _primaryPlayLabel.rectTransform;
            playTitleRt.anchorMin = new Vector2(0f, 0.5f);
            playTitleRt.anchorMax = new Vector2(1f, 0.5f);
            playTitleRt.pivot = new Vector2(0.5f, 0f);
            playTitleRt.offsetMin = new Vector2(94f, -2f);
            playTitleRt.offsetMax = new Vector2(-108f, 36f);

            _primaryPlaySubLabel = CreateText("Sub", playGo.transform, "Sultanbeyli Açık Dünya · Hemen Başla", 15, FontStyle.Bold,
                new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.76f), TextAnchor.MiddleLeft);
            RectTransform playSubRt = _primaryPlaySubLabel.rectTransform;
            playSubRt.anchorMin = new Vector2(0f, 0.5f);
            playSubRt.anchorMax = new Vector2(1f, 0.5f);
            playSubRt.pivot = new Vector2(0.5f, 1f);
            playSubRt.offsetMin = new Vector2(95f, -30f);
            playSubRt.offsetMax = new Vector2(-108f, -2f);
            FitSingleLineText(_primaryPlaySubLabel, 11);

            // Right high-contrast action badge ("BAŞLA ›") that glides slightly right on hover
            GameObject playChipGo = CreateRoundedPanel("PlayActionChip", playGo.transform, _pillSprite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-16f, 0f), new Vector2(84f, 38f),
                new Color(0.08f, 0.055f, 0.02f, 0.16f), addBorder: false);
            _primaryPlayChipLabel = CreateText("ChipLabel", playChipGo.transform, "BAŞLA ›", 15, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            StretchFull(_primaryPlayChipLabel.rectTransform, 6f, 0f);

            UiButtonFeedback playFb = playGo.AddComponent<UiButtonFeedback>();
            playFb.Configure(_primaryPlayBtn, playImg);
            playFb.SetHoverScale(1.024f, 0.96f);
            playFb.ConfigureHoverAccent((RectTransform)playChipGo.transform, slidePx: 4f, rimGraphic: ctaRim,
                rimHoverColor: new Color(1f, 1f, 0.92f, 1f));

            // --- 3. Section Separator ("MENÜ SEÇENEKLERİ") ---
            GameObject secRow = new GameObject("SectionDividerRow", typeof(RectTransform));
            secRow.transform.SetParent(colGo.transform, false);
            LayoutElement secLe = secRow.AddComponent<LayoutElement>();
            secLe.preferredHeight = 20f;

            _sectionLabelText = CreateText("SectionLabel", secRow.transform, "KEŞFET & YÖNET", 13, FontStyle.Bold, TextMuted, TextAnchor.MiddleLeft);
            RectTransform secLblRt = _sectionLabelText.rectTransform;
            secLblRt.anchorMin = new Vector2(0f, 0f);
            secLblRt.anchorMax = new Vector2(0f, 1f);
            secLblRt.pivot = new Vector2(0f, 0.5f);
            secLblRt.anchoredPosition = new Vector2(4f, 0f);
            secLblRt.sizeDelta = new Vector2(156f, 0f);

            OurWorldUiKit.AddDividerLine(secRow.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(158f, -0.5f), new Vector2(-4f, 0.5f),
                new Color(1f, 1f, 1f, 0.12f));

            // --- 4. Clear, Grouped Secondary Action Cards (Unique Icons + Descriptive Subtitles) ---
            (_navDistrictsBtn, _navDistrictsBg, _navDistrictsRim, _navDistrictsLabel, _navDistrictsSubLabel, _navDistrictsLayout) =
                CreateMenuNavCard(
                    "Btn_Districts", colGo.transform, _iconPinSprite, AccentTeal,
                    "Bölge Seç & Başla", "18 mahalle ve meydanı canlı kamerayla seç",
                    () => OpenDrawer(MenuDrawer.Districts));

            Sprite sportsTrophyIcon = OurWorldUiKit.IconSports != null ? OurWorldUiKit.IconSports : _iconPlaySprite;
            (_navSportsBtn, _navSportsBg, _navSportsRim, _navSportsLabel, _navSportsSubLabel, _navSportsLayout) =
                CreateMenuNavCard(
                    "Btn_Sports", colGo.transform, sportsTrophyIcon, AccentMint,
                    "Spor & Mini Oyunlar", "Futbol, tenis, basketbol, yüzme ve 4v4 arena",
                    () => OpenDrawer(MenuDrawer.Sports));

            (_navSettingsBtn, _navSettingsBg, _navSettingsRim, _navSettingsLabel, _navSettingsSubLabel, _navSettingsLayout) =
                CreateMenuNavCard(
                    "Btn_Settings", colGo.transform, _iconSlidersSprite, AccentGold,
                    "Ayarlar & Dünya", "Grafik, ses, kontroller, saat ve hava durumu",
                    () => OpenDrawer(MenuDrawer.Settings));

            // --- 5. Compact 2-Column Utility Row (WhatsNew + Quick Language / Pause Map) ---
            GameObject utilRow = new GameObject("UtilityRow", typeof(RectTransform));
            utilRow.transform.SetParent(colGo.transform, false);
            _utilityRowLayout = utilRow.AddComponent<LayoutElement>();
            _utilityRowLayout.preferredHeight = 52f;

            HorizontalLayoutGroup uhlg = utilRow.AddComponent<HorizontalLayoutGroup>();
            uhlg.spacing = 10f;
            uhlg.childControlWidth = true;
            uhlg.childControlHeight = true;
            uhlg.childForceExpandWidth = true;
            uhlg.childForceExpandHeight = true;

            (_navWhatsNewBtn, _, _navWhatsNewLabel) = CreateUtilityPillButton(
                "Btn_WhatsNew", utilRow.transform, _iconSparkleSprite, AccentSky, "Yenilikler",
                HandleOpenWhatsNew);

            (_navGuideBtn, _navGuideIcon, _navGuideLabel) = CreateUtilityPillButton(
                "Btn_TownGuideOrLang", utilRow.transform, _iconGlobeLangSprite, AccentTeal, "Dil: Türkçe",
                HandleUtilitySecondaryClicked);

            // --- Footer (Bottom-Left) ---
            string version = string.IsNullOrEmpty(Application.version) ? "1.0.0" : Application.version;
            _footerText = CreateText("FooterVersion", rail.transform, $"GRIDROAM · Bizim Dünyamız   ·   v{version}",
                14, FontStyle.Normal, TextMuted, TextAnchor.MiddleLeft, addShadow: true);
            RectTransform frt = _footerText.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0f, 0f);
            frt.anchoredPosition = new Vector2(44f, 18f);
            frt.sizeDelta = new Vector2(-60f, 24f);
        }

        private (UnityEngine.UI.Button btn, UnityEngine.UI.Image bg, UnityEngine.UI.Image rim, UnityEngine.UI.Text lbl, UnityEngine.UI.Text sub, LayoutElement le)
            CreateMenuNavCard(
                string name, Transform parent, Sprite iconSprite, Color iconAccent,
                string defaultLabel, string defaultSubtitle, Action onClick)
        {
            GameObject go = CreateRoundedPanel(name, parent, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 70f), PanelGlass, addBorder: false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 70f;

            OurWorldUiKit.AddCardDropShadow(go.transform, spread: 16f, offsetY: -6f, alpha: 0.36f);
            UnityEngine.UI.Image rim = AddOutlineOverlay(go.transform, BorderSubtle);

            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            bg.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Slim accent rail on the left edge
            GameObject rail = CreateRoundedPanel("AccentRail", go.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(3f, 0f), new Vector2(4f, 36f),
                new Color(iconAccent.r, iconAccent.g, iconAccent.b, 0.95f), addBorder: false);
            rail.GetComponent<UnityEngine.UI.Image>().type = UnityEngine.UI.Image.Type.Simple;

            // Distinct tinted icon chip on left
            GameObject chip = CreateRoundedPanel("IconChip", go.transform, _roundedCardSprite,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(15f, 0f), new Vector2(46f, 46f),
                new Color(iconAccent.r, iconAccent.g, iconAccent.b, 0.18f), addBorder: false);
            AddOutlineOverlay(chip.transform, new Color(iconAccent.r, iconAccent.g, iconAccent.b, 0.34f));
            CreateCenteredIcon("Icon", chip.transform, iconSprite, 24f, iconAccent);

            UnityEngine.UI.Text lbl = CreateText("Label", go.transform, defaultLabel, 20, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            RectTransform lrt = lbl.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(1f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.offsetMin = new Vector2(74f, -1f);
            lrt.offsetMax = new Vector2(-42f, 27f);

            UnityEngine.UI.Text sub = CreateText("SubLabel", go.transform, defaultSubtitle, 14, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
            RectTransform subRt = sub.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0.5f);
            subRt.anchorMax = new Vector2(1f, 0.5f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.offsetMin = new Vector2(74f, -25f);
            subRt.offsetMax = new Vector2(-42f, -2f);
            FitSingleLineText(sub, 11);

            UnityEngine.UI.Text chev = CreateText("Chevron", go.transform, "›", 28, FontStyle.Bold, TextMuted, TextAnchor.MiddleCenter);
            RectTransform crt = chev.rectTransform;
            crt.anchorMin = new Vector2(1f, 0.5f);
            crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.anchoredPosition = new Vector2(-16f, 1f);
            crt.sizeDelta = new Vector2(26f, 40f);

            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);
            fb.SetHoverScale(1.018f, 0.96f);
            fb.ConfigureHoverAccent(crt, slidePx: 4f, rimGraphic: rim,
                rimHoverColor: new Color(iconAccent.r, iconAccent.g, iconAccent.b, 0.72f));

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
                new Color(accent.r, accent.g, accent.b, 0.18f), addBorder: false);
            UnityEngine.UI.Image iconImg = CreateCenteredIcon("Icon", chip.transform, iconSprite, 18f, accent);

            UnityEngine.UI.Text lbl = CreateText("Label", go.transform, defaultLabel, 16, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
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

            // --- Top-Right Live World Clock, Weather & Scenic Camera Switcher ---
            GameObject topPill = CreateRoundedPanel("TopRight_LiveVistaCard", _rightInfoRoot.transform, _roundedCardSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -28f), new Vector2(540f, 88f), PanelDark, addBorder: true);
            _topVistaCardRect = (RectTransform)topPill.transform;
            OurWorldUiKit.AddCardDropShadow(_topVistaCardRect, spread: 22f, offsetY: -10f, alpha: 0.48f);
            OurWorldUiKit.AddSoftTopGlow(_topVistaCardRect, AccentTeal, heightPx: 44f, alpha: 0.12f);

            _liveClockText = CreateText("Clock", topPill.transform, "09:00", 27, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_liveClockText);
            PlaceTopLeft(_liveClockText.rectTransform, 22f, -12f, 124f, 34f);

            _liveWeatherText = CreateText("Weather", topPill.transform, "Açık & Güneşli", 14, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            PlaceTopLeft(_liveWeatherText.rectTransform, 22f, -49f, 148f, 22f);

            OurWorldUiKit.AddDividerLine(topPill.transform,
                new Vector2(0f, 0.18f), new Vector2(0f, 0.82f),
                new Vector2(170f, 0f), new Vector2(171.5f, 0f), BorderSubtle);

            CreateCompactIconButton("Btn_VistaPrev", topPill.transform, "‹", new Vector2(186f, 0f), isRightAnchored: false, () => CycleVista(-1));

            _vistaEyebrowText = CreateText("VistaEyebrow", topPill.transform, "CANLI KAMERA", 12, FontStyle.Bold, AccentTeal, TextAnchor.MiddleCenter);
            RectTransform vEyRt = _vistaEyebrowText.rectTransform;
            vEyRt.anchorMin = new Vector2(0f, 1f);
            vEyRt.anchorMax = new Vector2(1f, 1f);
            vEyRt.pivot = new Vector2(0.5f, 1f);
            vEyRt.offsetMin = new Vector2(236f, -30f);
            vEyRt.offsetMax = new Vector2(-62f, -12f);

            _vistaNameText = CreateText("VistaName", topPill.transform, "Fatih Bulvarı · Saat Kulesi", 16, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
            RectTransform vrt = _vistaNameText.rectTransform;
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(236f, 10f);
            vrt.offsetMax = new Vector2(-62f, -32f);
            _vistaNameText.horizontalOverflow = HorizontalWrapMode.Wrap;

            CreateCompactIconButton("Btn_VistaNext", topPill.transform, "›", new Vector2(-14f, 0f), isRightAnchored: true, () => CycleVista(1));

            // Slim bottom camera-tour progress bar
            GameObject progTrack = CreateRoundedPanel("VistaProgressTrack", topPill.transform, _pillSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 3f), new Vector2(-36f, 3f), new Color(1f, 1f, 1f, 0.08f), addBorder: false);
            GameObject progFillGo = CreateRoundedPanel("Fill", progTrack.transform, _pillSprite,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.78f), addBorder: false);
            StretchFull((RectTransform)progFillGo.transform, 0f, 0f);
            _vistaProgressFill = progFillGo.GetComponent<UnityEngine.UI.Image>();
            _vistaProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _vistaProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _vistaProgressFill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            _vistaProgressFill.fillAmount = 0f;

            // --- Bottom-Right Living Neighborhood Profile & Active Mission Card ---
            GameObject profileCard = CreateRoundedPanel("BottomRight_WorldProfileCard", _rightInfoRoot.transform, _roundedCardSprite,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-36f, 26f), new Vector2(540f, 272f), PanelDark, addBorder: true);
            _bottomProfileCardRect = (RectTransform)profileCard.transform;
            OurWorldUiKit.AddCardDropShadow(_bottomProfileCardRect, spread: 24f, offsetY: -12f, alpha: 0.52f);
            AddTopAccentStrip(profileCard.transform, AccentGold);

            _profileHeaderText = CreateText("ProfileHeader", profileCard.transform, "MAHALLE PROFİLİN", 14, FontStyle.Bold, TextSecondary, TextAnchor.MiddleLeft);
            PlaceTopLeft(_profileHeaderText.rectTransform, 22f, -18f, 236f, 24f);

            GameObject rankPill = CreateRoundedPanel("RankPill", profileCard.transform, _pillSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -13f), new Vector2(224f, 32f),
                BadgeExploreBg, addBorder: false);
            AddOutlineOverlay(rankPill.transform, new Color(0.98f, 0.76f, 0.28f, 0.68f), _pillOutlineSprite);
            _rankBadgeText = CreateText("RankLabel", rankPill.transform, "★  Yeni Komşu", 14, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            StretchFull(_rankBadgeText.rectTransform, 10f, 0f);

            GameObject xpTrack = CreateRoundedPanel("RankXpTrack", profileCard.transform, _pillSprite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -54f), new Vector2(-44f, 7f), new Color(1f, 1f, 1f, 0.11f), addBorder: false);
            GameObject xpFillGo = CreateRoundedPanel("Fill", xpTrack.transform, _pillSprite,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, AccentGold, addBorder: false);
            StretchFull((RectTransform)xpFillGo.transform, 0f, 0f);
            _rankProgressFill = xpFillGo.GetComponent<UnityEngine.UI.Image>();
            _rankProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _rankProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _rankProgressFill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            _rankProgressFill.fillAmount = 0.15f;

            // Active / Next Mission highlight strip
            GameObject missionStrip = CreateRoundedPanel("ActiveMissionStrip", profileCard.transform, _roundedCardSprite,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -70f), new Vector2(-44f, 36f),
                new Color(0.09f, 0.22f, 0.24f, 0.92f), addBorder: false);
            AddOutlineOverlay(missionStrip.transform, new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.42f));
            _activeMissionBannerText = CreateText("MissionBannerText", missionStrip.transform,
                "★  Sıradaki Görev: Esnafın Acil Sevkiyatı (+350 ₺)", 14, FontStyle.Bold, AccentMint, TextAnchor.MiddleLeft);
            StretchFull(_activeMissionBannerText.rectTransform, 14f, 0f);
            FitSingleLineText(_activeMissionBannerText, 11);

            GameObject gridGo = new GameObject("StatGrid", typeof(RectTransform));
            gridGo.transform.SetParent(profileCard.transform, false);
            RectTransform grt = (RectTransform)gridGo.transform;
            grt.anchorMin = Vector2.zero;
            grt.anchorMax = Vector2.one;
            grt.offsetMin = new Vector2(22f, 18f);
            grt.offsetMax = new Vector2(-22f, -116f);

            _statGridLayout = gridGo.AddComponent<GridLayoutGroup>();
            _statGridLayout.cellSize = new Vector2(240f, 62f);
            _statGridLayout.spacing = new Vector2(14f, 10f);
            _statGridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _statGridLayout.constraintCount = 2;

            (_statCashLabel, _statCashValue) = CreateStatTile(gridGo.transform, "Stat_Cash", "NAKİT", "₺ 250", AccentMint);
            (_statMissionsLabel, _statMissionsValue) = CreateStatTile(gridGo.transform, "Stat_Missions", "GÖREV", "0 / 35", AccentTeal);
            (_statLandmarksLabel, _statLandmarksValue) = CreateStatTile(gridGo.transform, "Stat_Landmarks", "KEŞİF", "0 / 10", AccentSky);
            (_statMemoriesLabel, _statMemoriesValue) = CreateStatTile(gridGo.transform, "Stat_Memories", "HATIRA", "0 / 12", AccentGold);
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
                anchoredPos, new Vector2(42f, 42f), CardSurface, addBorder: true);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, img);
            fb.SetHoverScale(1.06f, 0.92f);

            UnityEngine.UI.Text txt = CreateText("Glyph", go.transform, glyph, 24, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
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

            bool compactH = safe.y < 915f;
            bool veryCompactH = safe.y < 820f;
            float leftW = Mathf.Clamp(safe.x * 0.34f, 456f, 560f);

            if (_leftRailRect != null)
            {
                _leftRailRect.sizeDelta = new Vector2(leftW, 0f);
            }

            _activeLogoMaxWidth = Mathf.Clamp(leftW - 76f, 340f, DefaultLogoMaxWidth);
            _activeLogoMaxHeight = veryCompactH ? 96f : (compactH ? 114f : DefaultLogoMaxHeight);
            ApplyBrandLogoForLanguage();

            if (_leftColumnLayout != null)
            {
                _leftColumnLayout.spacing = veryCompactH ? 8f : (compactH ? 10f : 13f);
            }
            if (_playCardLayout != null)
            {
                _playCardLayout.preferredHeight = veryCompactH ? 84f : (compactH ? 92f : 102f);
            }

            float navH = veryCompactH ? 58f : (compactH ? 64f : 70f);
            if (_navDistrictsLayout != null) _navDistrictsLayout.preferredHeight = navH;
            if (_navSportsLayout != null) _navSportsLayout.preferredHeight = navH;
            if (_navSettingsLayout != null) _navSettingsLayout.preferredHeight = navH;
            if (_utilityRowLayout != null) _utilityRowLayout.preferredHeight = veryCompactH ? 44f : (compactH ? 48f : 52f);

            // Right World Info Cards (leave wide open scenic window in the center)
            float rightW = Mathf.Clamp(safe.x * 0.32f, 412f, 540f);
            if (_topVistaCardRect != null)
            {
                _topVistaCardRect.sizeDelta = new Vector2(rightW, compactH ? 82f : 88f);
            }
            if (_bottomProfileCardRect != null)
            {
                float profH = compactH ? 252f : 272f;
                _bottomProfileCardRect.sizeDelta = new Vector2(rightW, profH);
                if (_statGridLayout != null)
                {
                    float cellW = Mathf.Floor((rightW - 44f - 14f) * 0.5f);
                    float cellH = compactH ? 54f : 62f;
                    _statGridLayout.cellSize = new Vector2(Mathf.Max(160f, cellW), cellH);
                }
            }

            // Right Drawer Host + 2-column Grids (Districts & Sports)
            if (_drawerHostRect != null)
            {
                float availDrawerW = safe.x - leftW - 72f;
                float drawerW = Mathf.Clamp(availDrawerW, 470f, 744f);
                float drawerH = Mathf.Clamp(safe.y - 52f, 520f, 810f);
                _drawerHostRect.sizeDelta = new Vector2(drawerW, drawerH);

                if (_districtsGridLayout != null)
                {
                    float dColW = Mathf.Floor((drawerW - 60f - 18f) * 0.5f);
                    _districtsGridLayout.cellSize = new Vector2(Mathf.Max(200f, dColW), 104f);
                }
                if (_sportsGridLayout != null)
                {
                    float sColW = Mathf.Floor((drawerW - 60f - 18f) * 0.5f);
                    float sRowH = Mathf.Clamp((drawerH - 250f) / 3f, 132f, 168f);
                    _sportsGridLayout.cellSize = new Vector2(Mathf.Max(200f, sColW), sRowH);
                }
            }
        }
    }
}
