using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public sealed partial class MainMenuController
    {
        // =====================================================================
        // INLINE OPEN-WORLD DRAWERS (DISTRICTS + SPORTS + SETTINGS)
        // =====================================================================

        /// <summary>What each district is known for, in the order of Districts.</summary>
        private static readonly OurWorldIconId[] DistrictIcons =
        {
            OurWorldIconId.RealEstateVilla, OurWorldIconId.CameraPhoto, OurWorldIconId.ShopBook, OurWorldIconId.BusinessShop,
            OurWorldIconId.SportTennis, OurWorldIconId.SportSwimming, OurWorldIconId.FarmSunflower, OurWorldIconId.Speedboat,
            OurWorldIconId.FoodSimit, OurWorldIconId.FoodCoffee, OurWorldIconId.StyleJacket, OurWorldIconId.CarSedan,
            OurWorldIconId.MinibusDolmus, OurWorldIconId.MetroTrain, OurWorldIconId.ParkourBoot, OurWorldIconId.FoodFruit,
            OurWorldIconId.FriendsHeart, OurWorldIconId.CameraPhoto
        };

        /// <summary>Resources/UI/Places picture of each district and sport.</summary>
        private static readonly string[] DistrictPhotos =
        {
            "home", "clock", "mosque", "market", "tennis", "pool", "farm", "lake", "havadis", "kadife", "mall", "gallery", "square", "metro", "park", "bazaar", "playground", "castle"
        };
        private static readonly string[] SportPhotos = { "tennis", "football", "basketball", "volleyball", "swim", "arena" };

        /// <summary>Indexed by MenuDrawer - 1.</summary>
        private UnityEngine.UI.Image[] _drawerAwnings;

        private void SetDrawerAwning(MenuDrawer drawer)
        {
            for (int i = 0; i < _drawerAwnings.Length; i++)
                _drawerAwnings[i].gameObject.SetActive(i == (int)drawer - 1);
        }

        private void BuildDrawerHost(Transform parent)
        {
            _drawerHost = CreateRoundedPanel("RightDrawerHost", parent, _roundedCardSprite,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-36f, 0f), new Vector2(724f, 780f), PanelDark, addBorder: true);
            _drawerHostRect = (RectTransform)_drawerHost.transform;
            OurWorldUiKit.AddCardDropShadow(_drawerHostRect, spread: 28f, offsetY: -12f, alpha: 0.56f);
            // One shop awning per drawer, in the colour of its menu sign
            _drawerAwnings = new[]
            {
                OurWorldUiKit.AddAwning(_drawerHostRect, AccentTeal), OurWorldUiKit.AddAwning(_drawerHostRect, AccentSky),
                OurWorldUiKit.AddAwning(_drawerHostRect, AccentMint), OurWorldUiKit.AddAwning(_drawerHostRect, OurWorldUiKit.AccentCoral)
            };
            _drawerGroup = _drawerHost.AddComponent<CanvasGroup>();

            BuildDistrictsDrawer(_drawerHost.transform);
            BuildSportsDrawer(_drawerHost.transform);
            BuildSimulationsDrawer(_drawerHost.transform);
            BuildSettingsDrawer(_drawerHost.transform);
            _drawerHost.SetActive(false);
        }

        private void BuildSportsDrawer(Transform parent)
        {
            _sportsPanel = new GameObject("SportsPanel", typeof(RectTransform));
            _sportsPanel.transform.SetParent(parent, false);
            StretchFull((RectTransform)_sportsPanel.transform, 0f, 0f);

            _sportsHeaderText = CreateText("Header", _sportsPanel.transform, "SPOR & MİNİ OYUNLAR", 26, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_sportsHeaderText);
            PlaceTopLeft(_sportsHeaderText.rectTransform, 30f, -24f, 540f, 36f);

            _sportsHintText = CreateText("Hint", _sportsPanel.transform, "Sahanı seç ve maça başla", 16, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
            RectTransform shRt = _sportsHintText.rectTransform;
            shRt.anchorMin = new Vector2(0f, 1f);
            shRt.anchorMax = new Vector2(1f, 1f);
            shRt.pivot = new Vector2(0.5f, 1f);
            shRt.offsetMin = new Vector2(30f, -94f);
            shRt.offsetMax = new Vector2(-84f, -64f);
            FitSingleLineText(_sportsHintText, 12);

            CreateDrawerCloseButton(_sportsPanel.transform);

            GameObject gridGo = new GameObject("SportsGrid", typeof(RectTransform));
            gridGo.transform.SetParent(_sportsPanel.transform, false);
            RectTransform grt = (RectTransform)gridGo.transform;
            grt.anchorMin = Vector2.zero;
            grt.anchorMax = Vector2.one;
            grt.offsetMin = new Vector2(30f, 108f);
            grt.offsetMax = new Vector2(-30f, -106f);

            _sportsGridLayout = gridGo.AddComponent<GridLayoutGroup>();
            _sportsGridLayout.cellSize = new Vector2(322f, 162f);
            _sportsGridLayout.spacing = new Vector2(18f, 14f);
            _sportsGridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _sportsGridLayout.constraintCount = 2;

            for (int i = 0; i < QuickSports.Length; i++)
            {
                int idx = i;
                SportQuickOption opt = QuickSports[i];
                GameObject card = CreateRoundedPanel($"SportCard_{i}", gridGo.transform, _roundedCardSprite,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, CardSurface, addBorder: false);
                UnityEngine.UI.Image bg = card.GetComponent<UnityEngine.UI.Image>();
                bg.raycastTarget = true;

                UnityEngine.UI.Image border = AddOutlineOverlay(card.transform, BorderSubtle);
                UnityEngine.UI.Button btn = card.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectSportCard(idx));

                UiButtonFeedback fb = card.AddComponent<UiButtonFeedback>();
                fb.Configure(btn, bg);
                fb.SetHoverScale(1.018f, 0.96f);
                fb.ConfigureHoverAccent(null, 0f, rimGraphic: border,
                    rimHoverColor: new Color(AccentMint.r, AccentMint.g, AccentMint.b, 0.72f));

                GameObject badgeGo = CreateRoundedPanel("RewardBadge", card.transform, _pillSprite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -12f), new Vector2(188f, 30f),
                    BadgeFoundBg, addBorder: false);
                UnityEngine.UI.Text badgeLbl = CreateText("BadgeLabel", badgeGo.transform, opt.BadgeTr, 14, FontStyle.Bold, AccentMint, TextAnchor.MiddleCenter);
                StretchFull(badgeLbl.rectTransform, 6f, 0f);

                OurWorldIconId[] sportIcons =
                {
                    OurWorldIconId.SportTennis,
                    OurWorldIconId.SportFootball,
                    OurWorldIconId.SportBasketball,
                    OurWorldIconId.SportVolleyball,
                    OurWorldIconId.SportSwimming,
                    OurWorldIconId.WeaponAk
                };
                OurWorldIconId spIconId = idx < sportIcons.Length ? sportIcons[idx] : OurWorldIconId.TrophyStar;
                UnityEngine.UI.Text title = CreateText("Title", card.transform, opt.NameTr, 20, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
                RectTransform tRt = title.rectTransform;
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.offsetMin = new Vector2(14f, -78f);
                tRt.offsetMax = new Vector2(-74f, -48f);
                FitSingleLineText(title, 13);

                UnityEngine.UI.Text tag = CreateText("Tag", card.transform, opt.TagTr, 14, FontStyle.Normal, TextSecondary, TextAnchor.UpperLeft);
                RectTransform tagRt = tag.rectTransform;
                tagRt.anchorMin = Vector2.zero;
                tagRt.anchorMax = Vector2.one;
                tagRt.offsetMin = new Vector2(14f, 10f);
                tagRt.offsetMax = new Vector2(-14f, -82f);
                tag.horizontalOverflow = HorizontalWrapMode.Wrap;
                tag.lineSpacing = 1.15f;

                UiArt.DressCard(card.transform, bg, idx < SportPhotos.Length ? SportPhotos[idx] : null, spIconId, AccentMint, title, tag, border.transform, badgeGo.transform);

                _sportCardBgs.Add(bg);
                _sportCardBorders.Add(border);
                _sportTitleTexts.Add(title);
                _sportTagTexts.Add(tag);
                _sportBadgeTexts.Add(badgeLbl);
            }

            GameObject playBtnGo = CreateRoundedPanel("Btn_StartSelectedSport", _sportsPanel.transform, _ctaGradientSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-60f, 64f), Color.white, addBorder: false);
            UnityEngine.UI.Image sRim = AddOutlineOverlay(playBtnGo.transform, new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.80f));
            UnityEngine.UI.Image sImg = playBtnGo.GetComponent<UnityEngine.UI.Image>();
            sImg.raycastTarget = true;
            _startSportBtn = playBtnGo.AddComponent<UnityEngine.UI.Button>();
            _startSportBtn.targetGraphic = sImg;
            _startSportBtn.transition = Selectable.Transition.None;
            _startSportBtn.onClick.AddListener(() => EnterWorldAndStartSport(_selectedSportIndex));
            UiButtonFeedback sFb = playBtnGo.AddComponent<UiButtonFeedback>();
            sFb.Configure(_startSportBtn, sImg);
            sFb.SetHoverScale(1.02f, 0.96f);
            sFb.ConfigureHoverAccent(null, 0f, rimGraphic: sRim, rimHoverColor: CtaInk);

            _startSportBtnLabel = CreateText("Label", playBtnGo.transform, "▶   MAÇA BAŞLA", 21, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            OurWorldUiKit.UseDisplayFont(_startSportBtnLabel);
            StretchFull(_startSportBtnLabel.rectTransform, 16f, 0f);
        }

        private void BuildDistrictsDrawer(Transform parent)
        {
            _districtsPanel = new GameObject("DistrictsPanel", typeof(RectTransform));
            _districtsPanel.transform.SetParent(parent, false);
            StretchFull((RectTransform)_districtsPanel.transform, 0f, 0f);

            _districtsHeaderText = CreateText("Header", _districtsPanel.transform, "BAŞLANGIÇ BÖLGESİ", 26, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_districtsHeaderText);
            PlaceTopLeft(_districtsHeaderText.rectTransform, 30f, -24f, 540f, 36f);

            _districtsHintText = CreateText("Hint", _districtsPanel.transform, "Nereden başlamak istersin?", 16, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
            RectTransform dhRt = _districtsHintText.rectTransform;
            dhRt.anchorMin = new Vector2(0f, 1f);
            dhRt.anchorMax = new Vector2(1f, 1f);
            dhRt.pivot = new Vector2(0.5f, 1f);
            dhRt.offsetMin = new Vector2(30f, -94f);
            dhRt.offsetMax = new Vector2(-84f, -64f);
            FitSingleLineText(_districtsHintText, 12);

            CreateDrawerCloseButton(_districtsPanel.transform);

            GameObject dScrollGo = new GameObject("DistrictsScroll", typeof(RectTransform));
            dScrollGo.transform.SetParent(_districtsPanel.transform, false);
            RectTransform dScRt = (RectTransform)dScrollGo.transform;
            dScRt.anchorMin = Vector2.zero;
            dScRt.anchorMax = Vector2.one;
            dScRt.offsetMin = new Vector2(26f, 104f);
            dScRt.offsetMax = new Vector2(-26f, -104f);
            UnityEngine.UI.Image dScImg = dScrollGo.AddComponent<UnityEngine.UI.Image>();
            dScImg.color = new Color(0f, 0f, 0f, 0f);
            dScImg.raycastTarget = true;

            ScrollRect dSr = dScrollGo.AddComponent<ScrollRect>();
            dSr.horizontal = false;
            dSr.vertical = true;
            dSr.movementType = ScrollRect.MovementType.Elastic;
            dSr.scrollSensitivity = 36f;

            GameObject dVpGo = new GameObject("Viewport", typeof(RectTransform));
            dVpGo.transform.SetParent(dScrollGo.transform, false);
            StretchFull((RectTransform)dVpGo.transform, 0f, 0f);
            dVpGo.AddComponent<RectMask2D>();
            dSr.viewport = (RectTransform)dVpGo.transform;

            GameObject gridGo = new GameObject("DistrictGrid", typeof(RectTransform));
            gridGo.transform.SetParent(dVpGo.transform, false);
            RectTransform grt = (RectTransform)gridGo.transform;
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.anchoredPosition = Vector2.zero;
            grt.sizeDelta = new Vector2(0f, 680f);
            dSr.content = grt;

            _districtsGridLayout = gridGo.AddComponent<GridLayoutGroup>();
            _districtsGridLayout.cellSize = new Vector2(322f, 104f);
            _districtsGridLayout.spacing = new Vector2(18f, 10f);
            _districtsGridLayout.padding = new RectOffset(4, 4, 2, 12);
            _districtsGridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _districtsGridLayout.constraintCount = 2;

            ContentSizeFitter dCsf = gridGo.AddComponent<ContentSizeFitter>();
            dCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < Districts.Length; i++)
            {
                int idx = i;
                GameObject card = CreateRoundedPanel($"DistrictCard_{i}", gridGo.transform, _roundedCardSprite,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, CardSurface, addBorder: false);
                UnityEngine.UI.Image bg = card.GetComponent<UnityEngine.UI.Image>();
                bg.raycastTarget = true;

                UnityEngine.UI.Image border = AddOutlineOverlay(card.transform, BorderSubtle);

                UnityEngine.UI.Button btn = card.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectDistrictCard(idx));

                UiButtonFeedback fb = card.AddComponent<UiButtonFeedback>();
                fb.Configure(btn, bg);
                fb.SetHoverScale(1.018f, 0.96f);
                fb.ConfigureHoverAccent(null, 0f, rimGraphic: border,
                    rimHoverColor: new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.72f));

                GameObject badgeGo = CreateRoundedPanel("StatusBadge", card.transform, _pillSprite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -10f), new Vector2(138f, 24f),
                    BadgeExploreBg, addBorder: false);
                UnityEngine.UI.Text badgeLbl = CreateText("BadgeLabel", badgeGo.transform, "•  KEŞFET", 13, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
                StretchFull(badgeLbl.rectTransform, 6f, 0f);

                UnityEngine.UI.Text title = CreateText("Title", card.transform, Districts[i].NameTr, 18, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
                RectTransform tRt = title.rectTransform;
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.offsetMin = new Vector2(14f, -66f);
                tRt.offsetMax = new Vector2(-62f, -38f);
                FitSingleLineText(title, 13);

                UnityEngine.UI.Text tag = CreateText("Tag", card.transform, Districts[i].TagTr, 13, FontStyle.Normal, TextSecondary, TextAnchor.UpperLeft);
                RectTransform tagRt = tag.rectTransform;
                tagRt.anchorMin = Vector2.zero;
                tagRt.anchorMax = Vector2.one;
                tagRt.offsetMin = new Vector2(14f, 8f);
                tagRt.offsetMax = new Vector2(-12f, -68f);
                tag.horizontalOverflow = HorizontalWrapMode.Wrap;
                tag.verticalOverflow = VerticalWrapMode.Truncate;

                UiArt.DressCard(card.transform, bg, i < DistrictPhotos.Length ? DistrictPhotos[i] : null, i < DistrictIcons.Length ? DistrictIcons[i] : OurWorldIconId.RealEstateVilla, AccentTeal, title, tag, border.transform, badgeGo.transform);

                _districtCardBgs.Add(bg);
                _districtCardBorders.Add(border);
                _districtTitleTexts.Add(title);
                _districtTagTexts.Add(tag);
                _districtBadgeTexts.Add(badgeLbl);
                _districtBadgeBgs.Add(badgeGo.GetComponent<UnityEngine.UI.Image>());
            }

            GameObject spawnBtnGo = CreateRoundedPanel("Btn_SpawnSelectedDistrict", _districtsPanel.transform, _ctaGradientSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-60f, 64f), Color.white, addBorder: false);
            UnityEngine.UI.Image sRim = AddOutlineOverlay(spawnBtnGo.transform, new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.80f));
            UnityEngine.UI.Image sImg = spawnBtnGo.GetComponent<UnityEngine.UI.Image>();
            sImg.raycastTarget = true;
            _spawnDistrictBtn = spawnBtnGo.AddComponent<UnityEngine.UI.Button>();
            _spawnDistrictBtn.targetGraphic = sImg;
            _spawnDistrictBtn.transition = Selectable.Transition.None;
            _spawnDistrictBtn.onClick.AddListener(() => EnterWorldAtDistrict(_selectedDistrictIndex));
            UiButtonFeedback sFb = spawnBtnGo.AddComponent<UiButtonFeedback>();
            sFb.Configure(_spawnDistrictBtn, sImg);
            sFb.SetHoverScale(1.02f, 0.96f);
            sFb.ConfigureHoverAccent(null, 0f, rimGraphic: sRim, rimHoverColor: CtaInk);

            _spawnDistrictBtnLabel = CreateText("Label", spawnBtnGo.transform, "▶   BURADA BAŞLA", 21, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            OurWorldUiKit.UseDisplayFont(_spawnDistrictBtnLabel);
            StretchFull(_spawnDistrictBtnLabel.rectTransform, 16f, 0f);
        }

        private void BuildSettingsDrawer(Transform parent)
        {
            _settingsPanel = new GameObject("SettingsPanel", typeof(RectTransform));
            _settingsPanel.transform.SetParent(parent, false);
            StretchFull((RectTransform)_settingsPanel.transform, 0f, 0f);

            _settingsHeaderText = CreateText("Header", _settingsPanel.transform, "AYARLAR & ATMOSFER", 26, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_settingsHeaderText);
            PlaceTopLeft(_settingsHeaderText.rectTransform, 30f, -24f, 540f, 36f);

            CreateDrawerCloseButton(_settingsPanel.transform);

            GameObject scrollGo = new GameObject("SettingsScroll", typeof(RectTransform));
            scrollGo.transform.SetParent(_settingsPanel.transform, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(26f, 22f);
            scRt.offsetMax = new Vector2(-26f, -82f);
            UnityEngine.UI.Image scImg = scrollGo.AddComponent<UnityEngine.UI.Image>();
            scImg.color = new Color(0f, 0f, 0f, 0f);
            scImg.raycastTarget = true;

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 36f;

            GameObject vpGo = new GameObject("Viewport", typeof(RectTransform));
            vpGo.transform.SetParent(scrollGo.transform, false);
            StretchFull((RectTransform)vpGo.transform, 0f, 0f);
            vpGo.AddComponent<RectMask2D>();
            sr.viewport = (RectTransform)vpGo.transform;

            GameObject listGo = new GameObject("SettingsList", typeof(RectTransform));
            listGo.transform.SetParent(vpGo.transform, false);
            RectTransform lrt = (RectTransform)listGo.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(0f, 800f);
            sr.content = lrt;

            VerticalLayoutGroup vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(4, 4, 2, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            ContentSizeFitter csf = listGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 1. Graphics Quality Row (4 Profiles: Low / Medium / High / Ultra)
            GameObject gfxRow = CreateSettingRow(listGo.transform, "Row_Graphics", 64f, out _setGfxCaption, "Grafik Kalitesi");
            GameObject gfxSegs = CreateRightSegmentContainer(gfxRow.transform, 356f);
            (_gfxLowBg, _gfxLowText) = CreateSegmentButton(gfxSegs.transform, "Btn_GfxLow", "Düşük", () =>
            {
                GameFeelAudio.PlayUiClick();
                if (GraphicsProfileManager.Instance != null) GraphicsProfileManager.Instance.ApplyTier(GraphicsTier.Low, persist: true);
                RefreshSettingsUiState();
            });
            (_gfxMedBg, _gfxMedText) = CreateSegmentButton(gfxSegs.transform, "Btn_GfxMed", "Orta", () =>
            {
                GameFeelAudio.PlayUiClick();
                if (GraphicsProfileManager.Instance != null) GraphicsProfileManager.Instance.ApplyTier(GraphicsTier.Medium, persist: true);
                RefreshSettingsUiState();
            });
            (_gfxHighBg, _gfxHighText) = CreateSegmentButton(gfxSegs.transform, "Btn_GfxHigh", "Yüksek", () =>
            {
                GameFeelAudio.PlayUiClick();
                if (GraphicsProfileManager.Instance != null) GraphicsProfileManager.Instance.ApplyTier(GraphicsTier.High, persist: true);
                RefreshSettingsUiState();
            });
            (_gfxUltraBg, _gfxUltraText) = CreateSegmentButton(gfxSegs.transform, "Btn_GfxUltra", "Ultra", () =>
            {
                GameFeelAudio.PlayUiClick();
                if (GraphicsProfileManager.Instance != null) GraphicsProfileManager.Instance.ApplyTier(GraphicsTier.Ultra, persist: true);
                RefreshSettingsUiState();
            });

            // 2. Language Row
            GameObject langRow = CreateSettingRow(listGo.transform, "Row_Language", 64f, out _setLangCaption, "Dil");
            GameObject langSegs = CreateRightSegmentContainer(langRow.transform, 276f);
            (_langTrBg, _langTrText) = CreateSegmentButton(langSegs.transform, "Btn_LangTR", "Türkçe", () => ApplyLanguage("tr"));
            (_langEnBg, _langEnText) = CreateSegmentButton(langSegs.transform, "Btn_LangEN", "English", () => ApplyLanguage("en"));

            // 3. Audio Volume Row
            GameObject volRow = CreateSettingRow(listGo.transform, "Row_Audio", 64f, out _setAudioCaption, "Ses Seviyesi");
            BuildPercentSlider(volRow.transform, "VolumeSlider", AudioListener.volume, out _volumeSlider, out _volumeValueText, HandleVolumeSliderChanged);

            // 3b. Music & Radio Volume Row
            GameObject musicRow = CreateSettingRow(listGo.transform, "Row_Music", 64f, out _setMusicCaption, "Müzik & Radyo");
            BuildPercentSlider(musicRow.transform, "MusicSlider", TurkishCarRadio.MusicVolume, out _musicSlider, out _musicValueText, HandleMusicSliderChanged);

            // 4. Voiceover Row
            GameObject voiceRow = CreateSettingRow(listGo.transform, "Row_Voiceover", 64f, out _setVoiceCaption, "Seslendirme");
            GameObject voiceSegs = CreateRightSegmentContainer(voiceRow.transform, 248f);
            (_voiceOffBg, _voiceOffText) = CreateSegmentButton(voiceSegs.transform, "Btn_VoiceOff", "Kapalı", () => SetVoiceoverEnabled(false));
            (_voiceOnBg, _voiceOnText) = CreateSegmentButton(voiceSegs.transform, "Btn_VoiceOn", "Açık", () => SetVoiceoverEnabled(true));

            // 5. Camera Sensitivity Row
            GameObject sensRow = CreateSettingRow(listGo.transform, "Row_Sensitivity", 64f, out _setSensCaption, "Kamera Hassasiyeti");
            GameObject sensSegs = CreateRightSegmentContainer(sensRow.transform, 336f);
            (_sensLowBg, _sensLowText) = CreateSegmentButton(sensSegs.transform, "Btn_SensLow", "Yavaş", () => ApplySensitivity(0.70f));
            (_sensMidBg, _sensMidText) = CreateSegmentButton(sensSegs.transform, "Btn_SensMid", "Normal", () => ApplySensitivity(1.00f));
            (_sensHighBg, _sensHighText) = CreateSegmentButton(sensSegs.transform, "Btn_SensHigh", "Hızlı", () => ApplySensitivity(1.40f));

            // 6. Camera Y Axis (Invert Y) Row
            GameObject invYRow = CreateSettingRow(listGo.transform, "Row_InvertY", 64f, out _setInvertYCaption, "Kamera Y Ekseni");
            GameObject invYSegs = CreateRightSegmentContainer(invYRow.transform, 248f);
            (_invertYOffBg, _invertYOffText) = CreateSegmentButton(invYSegs.transform, "Btn_InvertYOff", "Normal", () => SetInvertY(false));
            (_invertYOnBg, _invertYOnText) = CreateSegmentButton(invYSegs.transform, "Btn_InvertYOn", "Ters", () => SetInvertY(true));

            // 7. Subtitle Size Row
            GameObject subRow = CreateSettingRow(listGo.transform, "Row_Subtitles", 64f, out _setSubtitleCaption, "Altyazı Boyutu");
            GameObject subSegs = CreateRightSegmentContainer(subRow.transform, 248f);
            (_subNormBg, _subNormText) = CreateSegmentButton(subSegs.transform, "Btn_SubNorm", "Normal", () => SetLargeSubtitles(false));
            (_subLargeBg, _subLargeText) = CreateSegmentButton(subSegs.transform, "Btn_SubLarge", "Büyük", () => SetLargeSubtitles(true));

            // 8. Time of Day Live Preview Row
            GameObject timeRow = CreateRoundedPanel("Row_TimeOfDay", listGo.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 100f), CardSurface, addBorder: true);
            timeRow.AddComponent<LayoutElement>().preferredHeight = 100f;

            _setTimeCaption = CreateText("Caption", timeRow.transform, "Günün Saati (Canlı Önizleme)", 17, FontStyle.Bold, TextSecondary, TextAnchor.MiddleLeft);
            PlaceTopLeft(_setTimeCaption.rectTransform, 20f, -10f, 480f, 24f);

            GameObject timeGrid = new GameObject("TimeChips", typeof(RectTransform));
            timeGrid.transform.SetParent(timeRow.transform, false);
            RectTransform trt = (RectTransform)timeGrid.transform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.anchoredPosition = new Vector2(0f, 10f);
            trt.sizeDelta = new Vector2(-40f, 44f);

            HorizontalLayoutGroup thlg = timeGrid.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 10f;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true;
            thlg.childForceExpandHeight = true;

            string[] defaultTimeLabels = { "Sabah", "Öğle", "Akşam", "Gece" };
            for (int i = 0; i < 4; i++)
            {
                float presetHour = TimePresetHours[i];
                (_timeChipBgs[i], _timeChipTexts[i]) = CreateSegmentButton(
                    timeGrid.transform, $"Btn_Time_{i}", defaultTimeLabels[i],
                    () => SetPreviewTimePreset(presetHour));
            }

            // 9. Weather Live Preview Row (Sunny / Overcast / Summer Shower)
            GameObject weatherRow = CreateRoundedPanel("Row_Weather", listGo.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 98f), CardSurface, addBorder: true);
            weatherRow.AddComponent<LayoutElement>().preferredHeight = 98f;

            _setWeatherCaption = CreateText("Caption", weatherRow.transform, "Hava Durumu (Canlı)", 17, FontStyle.Bold, TextSecondary, TextAnchor.MiddleLeft);
            PlaceTopLeft(_setWeatherCaption.rectTransform, 20f, -10f, 480f, 24f);

            GameObject weatherGrid = new GameObject("WeatherChips", typeof(RectTransform));
            weatherGrid.transform.SetParent(weatherRow.transform, false);
            RectTransform wrt = (RectTransform)weatherGrid.transform;
            wrt.anchorMin = new Vector2(0f, 0f);
            wrt.anchorMax = new Vector2(1f, 0f);
            wrt.pivot = new Vector2(0.5f, 0f);
            wrt.anchoredPosition = new Vector2(0f, 10f);
            wrt.sizeDelta = new Vector2(-40f, 44f);

            HorizontalLayoutGroup whlg = weatherGrid.AddComponent<HorizontalLayoutGroup>();
            whlg.spacing = 10f;
            whlg.childControlWidth = true;
            whlg.childControlHeight = true;
            whlg.childForceExpandWidth = true;
            whlg.childForceExpandHeight = true;

            string[] defaultWeatherLabels = { "Güneşli", "Bulutlu", "Yağmurlu" };
            for (int i = 0; i < 3; i++)
            {
                NeighborhoodWeatherState state = (NeighborhoodWeatherState)i;
                (_weatherChipBgs[i], _weatherChipTexts[i]) = CreateSegmentButton(
                    weatherGrid.transform, $"Btn_Weather_{i}", defaultWeatherLabels[i],
                    () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        NeighborhoodWeatherSystem.Instance?.SetWeather(state);
                        RefreshSettingsUiState();
                    });
            }

            // 10. FPS Telemetry Row
            GameObject fpsRow = CreateSettingRow(listGo.transform, "Row_FPS", 64f, out _setFpsCaption, "FPS Göstergesi");
            GameObject fpsSegs = CreateRightSegmentContainer(fpsRow.transform, 248f);
            (_fpsOffBg, _fpsOffText) = CreateSegmentButton(fpsSegs.transform, "Btn_FpsOff", "Kapalı", () => SetTelemetry(false));
            (_fpsOnBg, _fpsOnText) = CreateSegmentButton(fpsSegs.transform, "Btn_FpsOn", "Açık", () => SetTelemetry(true));

            // 11. Safe 2-Step Reset Save / New Game Row
            GameObject resetContainer = new GameObject("Row_ResetSave", typeof(RectTransform));
            resetContainer.transform.SetParent(listGo.transform, false);
            resetContainer.AddComponent<LayoutElement>().preferredHeight = 58f;

            _resetInitialRow = CreateRoundedPanel("Btn_ResetInitial", resetContainer.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, DangerSoft, addBorder: false);
            StretchFull((RectTransform)_resetInitialRow.transform, 0f, 0f);
            AddOutlineOverlay(_resetInitialRow.transform, new Color(0.90f, 0.38f, 0.36f, 0.52f));
            UnityEngine.UI.Image riImg = _resetInitialRow.GetComponent<UnityEngine.UI.Image>();
            riImg.raycastTarget = true;
            UnityEngine.UI.Button riBtn = _resetInitialRow.AddComponent<UnityEngine.UI.Button>();
            riBtn.targetGraphic = riImg;
            riBtn.transition = Selectable.Transition.None;
            riBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                ResetConfirmRowVisibility(confirming: true);
            });
            UiButtonFeedback riFb = _resetInitialRow.AddComponent<UiButtonFeedback>();
            riFb.Configure(riBtn, riImg);
            _resetInitialLabel = CreateText("Label", _resetInitialRow.transform, "Yeni Oyun (Kaydı Sıfırla)", 18, FontStyle.Bold, new Color(1f, 0.84f, 0.84f, 1f), TextAnchor.MiddleCenter);
            StretchFull(_resetInitialLabel.rectTransform, 12f, 0f);

            _resetConfirmRow = new GameObject("ResetConfirmRow", typeof(RectTransform));
            _resetConfirmRow.transform.SetParent(resetContainer.transform, false);
            StretchFull((RectTransform)_resetConfirmRow.transform, 0f, 0f);
            HorizontalLayoutGroup rhlg = _resetConfirmRow.AddComponent<HorizontalLayoutGroup>();
            rhlg.spacing = 12f;
            rhlg.childControlWidth = true;
            rhlg.childControlHeight = true;
            rhlg.childForceExpandWidth = true;
            rhlg.childForceExpandHeight = true;

            GameObject confirmBtnGo = CreateRoundedPanel("Btn_ConfirmReset", _resetConfirmRow.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, DangerRed, addBorder: false);
            UnityEngine.UI.Image cImg = confirmBtnGo.GetComponent<UnityEngine.UI.Image>();
            cImg.raycastTarget = true;
            UnityEngine.UI.Button cBtn = confirmBtnGo.AddComponent<UnityEngine.UI.Button>();
            cBtn.targetGraphic = cImg;
            cBtn.transition = Selectable.Transition.None;
            cBtn.onClick.AddListener(HandleConfirmResetSave);
            UiButtonFeedback cFb = confirmBtnGo.AddComponent<UiButtonFeedback>();
            cFb.Configure(cBtn, cImg);
            _resetConfirmLabel = CreateText("Label", confirmBtnGo.transform, "EMİN MİSİN? SIFIRLA", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            StretchFull(_resetConfirmLabel.rectTransform, 8f, 0f);

            GameObject cancelBtnGo = CreateRoundedPanel("Btn_CancelReset", _resetConfirmRow.transform, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, SegInactive, addBorder: true);
            UnityEngine.UI.Image xImg = cancelBtnGo.GetComponent<UnityEngine.UI.Image>();
            xImg.raycastTarget = true;
            UnityEngine.UI.Button xBtn = cancelBtnGo.AddComponent<UnityEngine.UI.Button>();
            xBtn.targetGraphic = xImg;
            xBtn.transition = Selectable.Transition.None;
            xBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                ResetConfirmRowVisibility(confirming: false);
            });
            UiButtonFeedback xFb = cancelBtnGo.AddComponent<UiButtonFeedback>();
            xFb.Configure(xBtn, xImg);
            _resetCancelLabel = CreateText("Label", cancelBtnGo.transform, "Vazgeç", 18, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
            StretchFull(_resetCancelLabel.rectTransform, 8f, 0f);

            _resetConfirmRow.SetActive(false);
        }

        private GameObject CreateSettingRow(Transform parent, string name, float height, out UnityEngine.UI.Text captionOut, string defaultCaption)
        {
            GameObject row = CreateRoundedPanel(name, parent, _roundedCardSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, height), CardSurface, addBorder: true);
            row.AddComponent<LayoutElement>().preferredHeight = height;

            OurWorldIconId icon = name.EndsWith("Graphics") ? OurWorldIconId.DecorTv : name.EndsWith("Language") ? OurWorldIconId.UiChat : name.EndsWith("Audio") ? OurWorldIconId.ShopPhone
                : name.EndsWith("Music") ? OurWorldIconId.CarSedan : name.EndsWith("Voiceover") ? OurWorldIconId.FriendsHeart : name.EndsWith("Sensitivity") ? OurWorldIconId.CameraPhoto
                : name.EndsWith("InvertY") ? OurWorldIconId.UiCompass : name.EndsWith("Subtitles") ? OurWorldIconId.ShopBook : OurWorldIconId.UiStats;
            UiArt.IconAt(row.transform, icon, 54f, new Vector2(0f, 0.5f), new Vector2(10f, 0f));
            captionOut = CreateText("Caption", row.transform, defaultCaption, 20, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            RectTransform crt = captionOut.rectTransform;
            crt.anchorMin = new Vector2(0f, 0f);
            crt.anchorMax = new Vector2(0.46f, 1f);
            crt.offsetMin = new Vector2(74f, 0f);
            crt.offsetMax = Vector2.zero;
            FitSingleLineText(captionOut, 13);
            return row;
        }

        private GameObject CreateRightSegmentContainer(Transform rowParent, float width)
        {
            GameObject seg = new GameObject("Segments", typeof(RectTransform));
            seg.transform.SetParent(rowParent, false);
            RectTransform srt = (RectTransform)seg.transform;
            srt.anchorMin = new Vector2(1f, 0.5f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(1f, 0.5f);
            srt.anchoredPosition = new Vector2(-16f, 0f);
            srt.sizeDelta = new Vector2(width, 44f);

            HorizontalLayoutGroup hlg = seg.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return seg;
        }

        private (UnityEngine.UI.Image bg, UnityEngine.UI.Text lbl) CreateSegmentButton(
            Transform parent, string name, string label, Action onClick)
        {
            GameObject go = CreateRoundedPanel(name, parent, _pillSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, SegInactive, addBorder: false);
            AddOutlineOverlay(go.transform, new Color(1f, 0.965f, 0.890f, 0.18f), _pillOutlineSprite);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, img);
            fb.SetHoverScale(1.03f, 0.94f);

            UnityEngine.UI.Text txt = CreateText("Label", go.transform, label, 16, FontStyle.Bold, TextSecondary, TextAnchor.MiddleCenter);
            StretchFull(txt.rectTransform, 6f, 0f);
            return (img, txt);
        }

        private void BuildPercentSlider(
            Transform rowParent,
            string sliderName,
            float initialValue,
            out UnityEngine.UI.Slider sliderOut,
            out UnityEngine.UI.Text valueTextOut,
            UnityEngine.Events.UnityAction<float> onChanged)
        {
            GameObject sliderGo = new GameObject(sliderName, typeof(RectTransform));
            sliderGo.transform.SetParent(rowParent, false);
            RectTransform srt = (RectTransform)sliderGo.transform;
            srt.anchorMin = new Vector2(1f, 0.5f);
            srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(1f, 0.5f);
            srt.anchoredPosition = new Vector2(-88f, 0f);
            srt.sizeDelta = new Vector2(228f, 36f);

            CreateRoundedPanel("Background", sliderGo.transform, _pillSprite,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 10f), new Color(1f, 1f, 1f, 0.16f), addBorder: false);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fart = (RectTransform)fillArea.transform;
            fart.anchorMin = new Vector2(0f, 0.5f);
            fart.anchorMax = new Vector2(1f, 0.5f);
            fart.offsetMin = new Vector2(0f, -5f);
            fart.offsetMax = new Vector2(0f, 5f);

            GameObject fillGo = CreateRoundedPanel("Fill", fillArea.transform, _pillSprite,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, AccentTeal, addBorder: false);
            StretchFull((RectTransform)fillGo.transform, 0f, 0f);

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform hart = (RectTransform)handleArea.transform;
            hart.anchorMin = new Vector2(0f, 0.5f);
            hart.anchorMax = new Vector2(1f, 0.5f);
            hart.pivot = new Vector2(0.5f, 0.5f);
            hart.anchoredPosition = Vector2.zero;
            hart.sizeDelta = new Vector2(-24f, 26f);

            GameObject handleGo = CreateRoundedPanel("Handle", handleArea.transform, _pillSprite,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(26f, 0f), Color.white, addBorder: false);
            UnityEngine.UI.Image handleImg = handleGo.GetComponent<UnityEngine.UI.Image>();
            handleImg.raycastTarget = true;

            sliderOut = sliderGo.AddComponent<UnityEngine.UI.Slider>();
            sliderOut.minValue = 0f;
            sliderOut.maxValue = 1f;
            sliderOut.fillRect = (RectTransform)fillGo.transform;
            sliderOut.handleRect = (RectTransform)handleGo.transform;
            sliderOut.targetGraphic = handleImg;
            sliderOut.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            sliderOut.SetValueWithoutNotify(initialValue);
            sliderOut.onValueChanged.AddListener(onChanged);

            valueTextOut = CreateText($"{sliderName}Pct", rowParent, $"{Mathf.RoundToInt(initialValue * 100f)}%", 17, FontStyle.Bold, AccentTeal, TextAnchor.MiddleRight);
            RectTransform vrt = valueTextOut.rectTransform;
            vrt.anchorMin = new Vector2(1f, 0.5f);
            vrt.anchorMax = new Vector2(1f, 0.5f);
            vrt.pivot = new Vector2(1f, 0.5f);
            vrt.anchoredPosition = new Vector2(-18f, 0f);
            vrt.sizeDelta = new Vector2(64f, 32f);
        }

        private void CreateDrawerCloseButton(Transform drawerRoot)
        {
            GameObject closeGo = CreateRoundedPanel("Btn_CloseDrawer", drawerRoot, _pillSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -22f), new Vector2(52f, 52f), CardSurface, addBorder: true);
            UnityEngine.UI.Image img = closeGo.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;
            UnityEngine.UI.Button btn = closeGo.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => OpenDrawer(MenuDrawer.None));
            UiButtonFeedback fb = closeGo.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, img);
            fb.SetHoverScale(1.06f, 0.92f);

            UnityEngine.UI.Text xTxt = CreateText("X", closeGo.transform, "✕", 22, FontStyle.Bold, TextPrimary, TextAnchor.MiddleCenter);
            StretchFull(xTxt.rectTransform, 0f, 0f);
        }
    }
}
