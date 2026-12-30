using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public sealed partial class MainMenuController
    {
        private struct SimulationTeleportOption
        {
            public string NameTr;
            public string NameEn;
            public string BadgeTr;
            public string BadgeEn;
            public string TagTr;
            public string TagEn;
            public Vector3 SpawnPos;
            public float SpawnYaw;
            public Vector3 PreviewCamPos;
            public Vector3 PreviewLookAt;
            /// <summary>Where the player's own car is parked on arrival; zero leaves it where it is.</summary>
            public Vector3 CarPos;
            public OurWorldIconId Icon;
            /// <summary>True once this simulation got its full interactive rework; others show "update coming soon".</summary>
            public bool Updated;
        }

        private static readonly SimulationTeleportOption[] SimulationOptions =
        {
            new SimulationTeleportOption
            {
                NameTr = "Oto Servis & Modifiye",
                NameEn = "Auto Service & Tuning",
                BadgeTr = "TAMİR · DYNO · MÜŞTERİ",
                BadgeEn = "REPAIR · DYNO · CUSTOMERS",
                TagTr = "Tamir et, yıka, modifiye et",
                TagEn = "Repair, wash and tune",
                SpawnPos = new Vector3(138.1f, 0.25f, 27.8f),
                SpawnYaw = 20f,
                PreviewCamPos = new Vector3(131f, 8f, 9f),
                PreviewLookAt = new Vector3(132f, 1.4f, 32f),
                CarPos = new Vector3(141.2f, 0.22f, 31.2f),
                Icon = OurWorldIconId.GarageTurbo,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Oto Yıkama İşletmesi",
                NameEn = "Car Wash Business",
                BadgeTr = "MÜŞTERİ · PERSONEL · GELİR",
                BadgeEn = "CUSTOMERS · STAFF · INCOME",
                TagTr = "Aç, fiyat koy, gelirini topla",
                TagEn = "Open it, set prices, earn",
                SpawnPos = new Vector3(320.4f, 0.25f, 320.8f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(338f, 8f, 332f),
                PreviewLookAt = new Vector3(328f, 1.5f, 312f),
                Icon = OurWorldIconId.BusinessShop,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Aydos Çiftliği",
                NameEn = "Aydos Farm",
                BadgeTr = "TRAKTÖR · HAYVAN · SÜT",
                BadgeEn = "TRACTOR · ANIMALS · MILK",
                TagTr = "Sür, ek, biç; hayvan besle",
                TagEn = "Plough, sow, raise animals",
                SpawnPos = new Vector3(167.4f, 0.25f, -9.3f),
                SpawnYaw = 335f,
                PreviewCamPos = new Vector3(150f, 11f, -8f),
                PreviewLookAt = new Vector3(180f, 1f, 6f),
                Icon = OurWorldIconId.FarmCow,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Balıkçılık & Gölet",
                NameEn = "Fishing & Lake Pier",
                BadgeTr = "3B OLTA & BALIK PAZARI",
                BadgeEn = "3D ROD & FISH MARKET",
                TagTr = "Oltanı at, pazarda sat",
                TagEn = "Cast a line, sell the catch",
                SpawnPos = new Vector3(-178.5f, 0.45f, 0.0f),
                SpawnYaw = -90f,
                PreviewCamPos = new Vector3(-168.0f, 5.2f, -10.5f),
                PreviewLookAt = new Vector3(-192.0f, 0.8f, 1.5f),
                Icon = OurWorldIconId.DecorAquarium,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Dalış: Mercan Resifi & Batık",
                NameEn = "Diving: Reef & Wreck",
                BadgeTr = "ZIPKIN · İNCİ · BATIK",
                BadgeEn = "SPEARGUN · PEARLS · WRECK",
                TagTr = "Mercanlar ve batık hazinesi",
                TagEn = "Coral reef and a wreck",
                SpawnPos = OurWorld.Diving.DiveReef.PierEntry,
                SpawnYaw = 90f,
                PreviewCamPos = OurWorld.Diving.DiveReef.PierEntry + new Vector3(-16f, 7f, -14f),
                PreviewLookAt = OurWorld.Diving.DiveReef.PierEntry + new Vector3(12f, 0f, 2f),
                Icon = OurWorldIconId.SportSwimming,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "AVM Otoparkı & Vale",
                NameEn = "Mall Valet Parking",
                BadgeTr = "VIP VALE & PARK SENSÖRÜ",
                BadgeEn = "VIP VALET & PARK SENSOR",
                TagTr = "Araçları çiziksiz park et",
                TagEn = "Park cars without a scratch",
                SpawnPos = new Vector3(-106.0f, 0.25f, -66.5f),
                SpawnYaw = -35f,
                PreviewCamPos = new Vector3(-92.0f, 6.8f, -72.0f),
                PreviewLookAt = new Vector3(-114.0f, 2.2f, -54.0f),
                Icon = OurWorldIconId.CarSedan,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Direksiyon & Park Sınavları",
                NameEn = "Parking Academy",
                BadgeTr = "SINAV · SENSÖR · KARNE",
                BadgeEn = "TESTS · SENSORS · RECORD",
                TagTr = "Park sınavlarını geç",
                TagEn = "Pass the parking tests",
                SpawnPos = new Vector3(58.6f, 0.25f, 111f),
                SpawnYaw = -90f,
                PreviewCamPos = new Vector3(50f, 10f, 96f),
                PreviewLookAt = new Vector3(74f, 0.5f, 112f),
                Icon = OurWorldIconId.CarCoupe,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Spor & Turnuva Sahaları",
                NameEn = "Sports & Arenas",
                BadgeTr = "FUTBOL · BASKET · TENİS · 4V4",
                BadgeEn = "SOCCER · HOOPS · TENNIS · 4V4",
                TagTr = "Futbol, basket, tenis, 4v4",
                TagEn = "Football, hoops, tennis, 4v4",
                SpawnPos = new Vector3(-14.0f, 0.25f, -33.5f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-26.0f, 7.2f, -26.0f),
                PreviewLookAt = new Vector3(-14.0f, 1.2f, -44.0f),
                Icon = OurWorldIconId.SportFootball,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Araba Yarış Pisti",
                NameEn = "Car Racing Circuit",
                BadgeTr = "PİST · 3 BOT RAKİP · NİTRO",
                BadgeEn = "CIRCUIT · 3 AI BOTS · NITRO",
                TagTr = "3 rakiple tur yarışı",
                TagEn = "Lap race against 3 rivals",
                SpawnPos = new Vector3(-210.0f, 0.25f, 363.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-210.0f, 11.5f, 352.0f),
                PreviewLookAt = new Vector3(-210.0f, 1.5f, 392.0f),
                Icon = OurWorldIconId.RaceFlag,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Motor Yarış Pisti",
                NameEn = "Motorcycle Racing Circuit",
                BadgeTr = "1000cc · 37° YATIŞ · BOTLAR",
                BadgeEn = "1000cc · 37° LEAN · AI RIDERS",
                TagTr = "1000cc motorla yarış",
                TagEn = "Race a 1000cc superbike",
                SpawnPos = new Vector3(-10.0f, 0.25f, 364.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-10.0f, 11.0f, 352.5f),
                PreviewLookAt = new Vector3(-10.0f, 1.5f, 392.0f),
                Icon = OurWorldIconId.GarageNitro,
                Updated = true
            }
        };

        private static readonly string[] SimPhotos = { "service", "carwash", "tractor", "fishing", "dive", "valet", "academy", "sports", "circuit", "night_race" };

        private Button _navSimulationsBtn;
        private Image _navSimulationsBg;
        private Image _navSimulationsRim;
        private Text _navSimulationsLabel;
        private Text _navSimulationsSubLabel;
        private LayoutElement _navSimulationsLayout;

        private GameObject _simulationsPanel;
        private Text _simHeaderText;
        private Text _simHintText;
        private Text _simGoBtnLabel;
        private GridLayoutGroup _simulationsGrid;
        private int _selectedSimIndex;
        private readonly List<Image> _simCardBgs = new List<Image>(6);
        private readonly List<Image> _simCardBorders = new List<Image>(6);
        private readonly List<Text> _simCardBadges = new List<Text>(6);
        private readonly List<Text> _simCardStatus = new List<Text>(6);

        private static string SimStatusText(SimulationTeleportOption opt, bool en) => opt.Updated
            ? (en ? "● UPDATED" : "● GÜNCELLENDİ")
            : (en ? "● UPDATING SOON" : "● GÜNCELLENECEK");
        private readonly List<Text> _simCardGo = new List<Text>(10);
        private readonly List<Text> _simCardTitles = new List<Text>(6);
        private readonly List<Text> _simCardTags = new List<Text>(6);

        private void BuildSimulationsDrawer(Transform parent)
        {
            _simulationsPanel = new GameObject("SimulationsPanel", typeof(RectTransform));
            _simulationsPanel.transform.SetParent(parent, false);
            StretchFull((RectTransform)_simulationsPanel.transform, 0f, 0f);

            _simHeaderText = CreateText("Header", _simulationsPanel.transform, "SİMÜLASYONLARA IŞINLAN", 26, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_simHeaderText);
            PlaceTopLeft(_simHeaderText.rectTransform, 30f, -24f, 560f, 36f);

            _simHintText = CreateText("Hint", _simulationsPanel.transform, "Işınlan'a dokun, anında oradasın · ücretsiz", 16, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
            RectTransform shRt = _simHintText.rectTransform;
            shRt.anchorMin = new Vector2(0f, 1f);
            shRt.anchorMax = new Vector2(1f, 1f);
            shRt.pivot = new Vector2(0.5f, 1f);
            shRt.offsetMin = new Vector2(30f, -94f);
            shRt.offsetMax = new Vector2(-84f, -64f);
            FitSingleLineText(_simHintText, 12);

            CreateDrawerCloseButton(_simulationsPanel.transform);

            GameObject scrollGo = new GameObject("SimulationsScroll", typeof(RectTransform), typeof(Image));
            scrollGo.transform.SetParent(_simulationsPanel.transform, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(30f, 102f);
            scRt.offsetMax = new Vector2(-24f, -102f);
            scrollGo.GetComponent<Image>().color = Color.clear;

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 32f;

            GameObject vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = (RectTransform)vpGo.transform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            sr.viewport = vpRt;

            GameObject gridGo = new GameObject("SimulationsGrid", typeof(RectTransform));
            gridGo.transform.SetParent(vpGo.transform, false);
            RectTransform grt = (RectTransform)gridGo.transform;
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.anchoredPosition = Vector2.zero;
            grt.sizeDelta = new Vector2(0f, 540f);
            sr.content = grt;

            GridLayoutGroup grid = _simulationsGrid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(320f, 172f);
            grid.spacing = new Vector2(16f, 12f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            ContentSizeFitter csf = gridGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < SimulationOptions.Length; i++)
            {
                int idx = i;
                SimulationTeleportOption opt = SimulationOptions[i];
                GameObject card = CreateRoundedPanel($"SimCard_{i}", gridGo.transform, _roundedCardSprite,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, CardSurface, addBorder: false);
                Image bg = card.GetComponent<Image>();
                bg.raycastTarget = true;

                Image border = AddOutlineOverlay(card.transform, BorderSubtle);
                Button btn = card.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectSimulationCard(idx));

                UiButtonFeedback fb = card.AddComponent<UiButtonFeedback>();
                fb.Configure(btn, bg);
                fb.SetHoverScale(1.018f, 0.96f);
                fb.ConfigureHoverAccent(null, 0f, rimGraphic: border,
                    rimHoverColor: new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.78f));

                GameObject badgeGo = CreateRoundedPanel("SimBadge", card.transform, _pillSprite,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -12f), new Vector2(216f, 28f),
                    BadgeExploreBg, addBorder: false);
                Text badgeLbl = CreateText("BadgeLabel", badgeGo.transform, opt.BadgeTr, 13, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
                StretchFull(badgeLbl.rectTransform, 6f, 0f);
                FitSingleLineText(badgeLbl, 10);

                Text title = CreateText("Title", card.transform, opt.NameTr, 20, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
                RectTransform tRt = title.rectTransform;
                tRt.anchorMin = new Vector2(0f, 1f);
                tRt.anchorMax = new Vector2(1f, 1f);
                tRt.pivot = new Vector2(0.5f, 1f);
                tRt.offsetMin = new Vector2(14f, -78f);
                tRt.offsetMax = new Vector2(-74f, -48f);
                FitSingleLineText(title, 13);

                Text tag = CreateText("Tag", card.transform, opt.TagTr, 14, FontStyle.Normal, TextSecondary, TextAnchor.UpperLeft);
                RectTransform tagRt = tag.rectTransform;
                tagRt.anchorMin = Vector2.zero;
                tagRt.anchorMax = Vector2.one;
                tagRt.offsetMin = new Vector2(14f, 38f);
                tagRt.offsetMax = new Vector2(-14f, -78f);
                tag.horizontalOverflow = HorizontalWrapMode.Wrap;
                tag.verticalOverflow = VerticalWrapMode.Truncate;
                tag.resizeTextForBestFit = true;
                tag.resizeTextMinSize = 12;
                tag.resizeTextMaxSize = 14;

                // Update status pill, bottom-right: green "updated" for reworked sims, amber "coming soon" for the rest.
                GameObject statusGo = CreateRoundedPanel("SimStatus", card.transform, _pillSprite,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-12f, 9f), new Vector2(opt.Updated ? 150f : 168f, 24f),
                    opt.Updated ? BadgeFoundBg : BadgeExploreBg, addBorder: false);
                Text statusLbl = CreateText("StatusLabel", statusGo.transform, SimStatusText(opt, false), 12, FontStyle.Bold,
                    opt.Updated ? AccentMint : AccentGold, TextAnchor.MiddleCenter);
                StretchFull(statusLbl.rectTransform, 6f, 0f);
                FitSingleLineText(statusLbl, 9);
                _simCardStatus.Add(statusLbl);

                UiArt.DressCard(card.transform, bg, idx < SimPhotos.Length ? SimPhotos[idx] : null, opt.Icon, AccentGold, title, tag, border.transform, null);
                badgeGo.SetActive(false);                 // the line under the title says the same
                statusGo.SetActive(!opt.Updated);
                statusGo.transform.SetAsLastSibling();
                ((RectTransform)statusGo.transform).anchoredPosition = new Vector2(-12f, 70f);

                // One tap: no need to pick the card first and find the button under the list
                GameObject jump = CreateRoundedPanel("Btn_SimGo", card.transform, _pillSprite,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-12f, 68f), new Vector2(124f, 44f), AccentGold, addBorder: false);
                Image jumpBg = jump.GetComponent<Image>();
                jumpBg.raycastTarget = true;
                Button jumpBtn = jump.AddComponent<Button>();
                jumpBtn.targetGraphic = jumpBg;
                jumpBtn.onClick.AddListener(() => { _selectedSimIndex = idx; EnterWorldAtSimulation(idx); });
                Text jumpLbl = CreateText("Label", jump.transform, "Işınlan", 18, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
                StretchFull(jumpLbl.rectTransform, 8f, 0f);
                FitSingleLineText(jumpLbl, 12);
                jump.transform.SetAsLastSibling();
                _simCardGo.Add(jumpLbl);

                _simCardBgs.Add(bg);
                _simCardBorders.Add(border);
                _simCardBadges.Add(badgeLbl);
                _simCardTitles.Add(title);
                _simCardTags.Add(tag);
            }

            // Bottom Primary Teleport CTA
            GameObject goBtnObj = CreateRoundedPanel("Btn_SimTeleport", _simulationsPanel.transform, _ctaGradientSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-60f, 64f), Color.white, addBorder: false);
            AddOutlineOverlay(goBtnObj.transform, new Color(CtaInk.r, CtaInk.g, CtaInk.b, 0.80f));
            Image goBg = goBtnObj.GetComponent<Image>();
            goBg.raycastTarget = true;
            Button goBtn = goBtnObj.AddComponent<Button>();
            goBtn.targetGraphic = goBg;
            goBtn.onClick.AddListener(() => EnterWorldAtSimulation(_selectedSimIndex));
            UiButtonFeedback goFb = goBtnObj.AddComponent<UiButtonFeedback>();
            goFb.Configure(goBtn, goBg);

            _simGoBtnLabel = CreateText("Label", goBtnObj.transform, "▶   ÜCRETSİZ IŞINLAN", 22, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            OurWorldUiKit.UseDisplayFont(_simGoBtnLabel);
            StretchFull(_simGoBtnLabel.rectTransform, 20f, 0f);
            FitSingleLineText(_simGoBtnLabel, 13);

            _simulationsPanel.SetActive(false);
        }

        private void SelectSimulationCard(int index)
        {
            if (index < 0 || index >= SimulationOptions.Length) return;
            GameFeelAudio.PlayUiClick();
            _selectedSimIndex = index;
            RefreshSimulationCards();
            TriggerVistaCrossFade();
            PreviewSelectedSimulation(snapCamera: true);
        }

        private void PreviewSelectedSimulation(bool snapCamera)
        {
            if (_selectedSimIndex < 0 || _selectedSimIndex >= SimulationOptions.Length) return;
            SimulationTeleportOption opt = SimulationOptions[_selectedSimIndex];
            _usingCustomPreview = true;
            _customPreviewPos = opt.PreviewCamPos;
            _customPreviewLookAt = opt.PreviewLookAt;
            _customPreviewNameTr = opt.NameTr;
            _customPreviewNameEn = opt.NameEn;
            UpdateVistaLabel();
            if (snapCamera) SnapCameraToActiveVista();
        }

        private void RefreshSimulationCards()
        {
            bool en = IsEnglish();
            if (_simHeaderText != null) _simHeaderText.text = en ? "TELEPORT TO SIMULATIONS" : "SİMÜLASYONLARA IŞINLAN";
            if (_simHintText != null) _simHintText.text = en
                ? "Tap Teleport and you are there at once · free"
                : "Işınlan'a dokun, anında oradasın · ücretsiz";

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : new Vector3(-58f, 0f, 4.5f);

            for (int i = 0; i < _simCardBgs.Count && i < SimulationOptions.Length; i++)
            {
                bool sel = i == _selectedSimIndex;
                SimulationTeleportOption opt = SimulationOptions[i];
                float distMeters = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(opt.SpawnPos.x, opt.SpawnPos.z));
                string distLabel = distMeters >= 1000f ? $"{distMeters / 1000f:0.0} km" : $"{Mathf.Max(10, Mathf.RoundToInt(distMeters / 10f) * 10)} m";

                _simCardBgs[i].color = sel ? CardSelected : CardSurface;
                _simCardBorders[i].color = sel ? AccentGold : BorderSubtle;
                _simCardBadges[i].text = en ? opt.BadgeEn : opt.BadgeTr;
                if (i < _simCardStatus.Count) _simCardStatus[i].text = SimStatusText(opt, en);
                _simCardGo[i].text = en ? "Teleport" : "Işınlan";
                _simCardTitles[i].text = en ? opt.NameEn : opt.NameTr;
                _simCardTags[i].text = $"{(en ? opt.TagEn : opt.TagTr)}  ·  {distLabel}";
            }

            if (_simGoBtnLabel != null && _selectedSimIndex >= 0 && _selectedSimIndex < SimulationOptions.Length)
            {
                SimulationTeleportOption selOpt = SimulationOptions[_selectedSimIndex];
                _simGoBtnLabel.text = en
                    ? $"▶   FREE TELEPORT   ·   {(selOpt.NameEn).ToUpperInvariant()}"
                    : $"▶   ÜCRETSİZ IŞINLAN   ·   {selOpt.NameTr.ToUpper(new System.Globalization.CultureInfo("tr-TR"))}";
            }
        }

        /// <summary>The player's own car waits at the simulation that is about it, unless the player came in it.</summary>
        private static void BringOwnCar(SimulationTeleportOption opt)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (opt.CarPos == Vector3.zero || mode == null || mode.IsDriving || mode.PlayerSedan == null) return;
            var bay = OurWorld.Automotive.OwnCarBay.Instance;
            if (bay != null && bay.CarInBay(out _)) return;
            mode.PlayerSedan.TeleportAndReset(opt.CarPos, Quaternion.identity);
        }

        public void EnterWorldAtSimulation(int simIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (simIndex < 0 || simIndex >= SimulationOptions.Length) return;
            GameFeelAudio.PlayUiClick();
            StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false, launchSportIndex: -1, teleportToSimIndex: simIndex);
        }
    }
}
