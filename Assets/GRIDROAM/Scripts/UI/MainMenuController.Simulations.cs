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
            public bool BringPlayerCarToLift1;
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
                NameTr = "Oto Tamir & Modifiye",
                NameEn = "Auto Service & Tuning",
                BadgeTr = "LİFT 1 + ARACIM",
                BadgeEn = "LIFT 1 + MY CAR",
                TagTr = "OBD-II tamir, yıkama + kendi aracını boya, jant, neon & basık yap!",
                TagEn = "OBD-II repair, car wash + customize your own car with paint, rims & neon!",
                SpawnPos = new Vector3(113.5f, 0.25f, 25.5f),
                SpawnYaw = 22f,
                PreviewCamPos = new Vector3(122.0f, 6.2f, 15.5f),
                PreviewLookAt = new Vector3(119.0f, 1.8f, 32.0f),
                BringPlayerCarToLift1 = true,
                Icon = OurWorldIconId.GarageWrench,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Aracımın Bakımı & Dyno",
                NameEn = "My Car Bay & Dyno",
                BadgeTr = "3. PERON + ARACIM",
                BadgeEn = "BAY 3 + MY CAR",
                TagTr = "Kendi aracını liftte adım adım tamir et, köpükle yıka, parça tak ve dynoda ölç!",
                TagEn = "Repair your own car step by step on the lift, foam wash it, fit parts and run the dyno!",
                SpawnPos = new Vector3(138.1f, 0.25f, 27.8f),
                SpawnYaw = 20f,
                PreviewCamPos = new Vector3(133f, 5.5f, 20f),
                PreviewLookAt = new Vector3(141.2f, 1.2f, 31.2f),
                CarPos = new Vector3(141.2f, 0.22f, 31.2f),
                Icon = OurWorldIconId.GarageTurbo,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Tamirhane İşletmesi",
                NameEn = "Workshop Business",
                BadgeTr = "MÜŞTERİ · PERSONEL · GELİR",
                BadgeEn = "CUSTOMERS · STAFF · INCOME",
                TagTr = "Kendi tamirhaneni al, personel tut, peronları büyüt ve müşteri başına kazan!",
                TagEn = "Buy your own workshop, hire staff, add bays and earn from every customer!",
                SpawnPos = new Vector3(316.6f, 0.25f, 320.8f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(300f, 8f, 332f),
                PreviewLookAt = new Vector3(309f, 1.5f, 312f),
                Icon = OurWorldIconId.BusinessShop,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Oto Yıkama İşletmesi",
                NameEn = "Car Wash Business",
                BadgeTr = "MÜŞTERİ · PERSONEL · GELİR",
                BadgeEn = "CUSTOMERS · STAFF · INCOME",
                TagTr = "Oto yıkamanı aç, fiyatını belirle, sırayı yönet ve günlük gelirini topla!",
                TagEn = "Open a car wash, set your prices, run the queue and collect the daily income!",
                SpawnPos = new Vector3(320.4f, 0.25f, 320.8f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(338f, 8f, 332f),
                PreviewLookAt = new Vector3(328f, 1.5f, 312f),
                Icon = OurWorldIconId.BusinessShop,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Aydos Çiftliği & Tarım",
                NameEn = "Aydos Farm & Crops",
                BadgeTr = "CANLI 3B TARIM & BORSA",
                BadgeEn = "LIVE 3D FARM & MARKET",
                TagTr = "Çapa, sulama kabı ve hasat sepetiyle sahada ek, sula, hasat et ve borsada sat!",
                TagEn = "Walk the beds with 3D trowel, watering can & basket and trade on the crop exchange!",
                SpawnPos = new Vector3(145.5f, 0.25f, 1.5f),
                SpawnYaw = 85f,
                PreviewCamPos = new Vector3(136.0f, 7.5f, -9.0f),
                PreviewLookAt = new Vector3(162.0f, 1.6f, 2.5f),
                Icon = OurWorldIconId.FarmSunflower,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Çiftliğim · Göl Kıyısı",
                NameEn = "My Lakeside Farm",
                BadgeTr = "TRAKTÖR · HAYVAN · SÜT",
                BadgeEn = "TRACTOR · ANIMALS · MILK",
                TagTr = "Traktörle tarlanı sür, ek ve biç; hayvan besle, süt sağ ve sözleşmelerle sat!",
                TagEn = "Plough, sow and harvest by tractor, raise animals, milk them and sell on contract!",
                SpawnPos = new Vector3(126.5f, 0.25f, 236.2f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(112f, 9f, 226f),
                PreviewLookAt = new Vector3(128f, 1.5f, 244f),
                Icon = OurWorldIconId.FarmCow,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "Balıkçılık & Gölet",
                NameEn = "Fishing & Lake Pier",
                BadgeTr = "3B OLTA & BALIK PAZARI",
                BadgeEn = "3D ROD & FISH MARKET",
                TagTr = "Gerçek 3B misina/kalama ile iskeleden balık çek, tekneyle açıl ve pazarda sat!",
                TagEn = "Fight fish with live 3D line tension from the pier or a boat & sell at the market!",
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
                TagTr = "İskeleden denize gir, mercanlarda zıpkınla avlan, 27 metredeki batığın sandığını bul!",
                TagEn = "Jump off the pier, spearfish over the coral and find the wreck's chest 27 metres down!",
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
                TagTr = "Yanaşan müşteri araçlarından anahtar teslim al, sensörle P1-P8'e çiziksiz park et!",
                TagEn = "Receive keys from arriving VIP drivers, park cleanly with sensor assist & earn tips!",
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
                TagTr = "Paralel, geri geri ve dar yer park sınavlarını geç, seviye atla ve ödülünü al!",
                TagEn = "Pass parallel, reverse and tight-spot parking tests, level up and earn rewards!",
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
                TagTr = "Kesintisiz 3v3 halı saha, 2v2 sokak basketbolu, 1v1 tenis ve CS tarzı 4v4 taktik arena!",
                TagEn = "Non-stop 3v3 cage football, 2v2 street hoops, 1v1 clay tennis & 4v4 tactical arena!",
                SpawnPos = new Vector3(-14.0f, 0.25f, -33.5f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-26.0f, 7.2f, -26.0f),
                PreviewLookAt = new Vector3(-14.0f, 1.2f, -44.0f),
                Icon = OurWorldIconId.SportFootball,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "GT Araba Yarış Pisti",
                NameEn = "GT Car Racing Circuit",
                BadgeTr = "PİST · 3 BOT RAKİP · NİTRO",
                BadgeEn = "CIRCUIT · 3 AI BOTS · NITRO",
                TagTr = "Kuzeyyaka GT Otodromu'nda 5 ışık startı, rüzgâr tüneli nitro ve 3 bot rakiple tur yarışı!",
                TagEn = "Closed FIA GT circuit with 5-light F1 launch, slipstream nitro & 3 racing-line AI bots!",
                SpawnPos = new Vector3(-210.0f, 0.25f, 363.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-210.0f, 11.5f, 352.0f),
                PreviewLookAt = new Vector3(-210.0f, 1.5f, 392.0f),
                Icon = OurWorldIconId.RaceFlag,
                Updated = true
            },
            new SimulationTeleportOption
            {
                NameTr = "MotoGP Motor Yarış Pisti",
                NameEn = "MotoGP Motorcycle Circuit",
                BadgeTr = "1000cc · 37° YATIŞ · BOTLAR",
                BadgeEn = "1000cc · 37° LEAN · AI RIDERS",
                TagTr = "1000cc yarış motoruna bin, virajlara 37° yatan 3 MotoGP bot rakiple şampiyonluk yarışı at!",
                TagEn = "Mount a 1000cc race superbike and battle 3 leaning MotoGP AI riders through technical esses!",
                SpawnPos = new Vector3(-10.0f, 0.25f, 364.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-10.0f, 11.0f, 352.5f),
                PreviewLookAt = new Vector3(-10.0f, 1.5f, 392.0f),
                Icon = OurWorldIconId.GarageNitro,
                Updated = true
            }
        };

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
        private int _selectedSimIndex;
        private readonly List<Image> _simCardBgs = new List<Image>(6);
        private readonly List<Image> _simCardBorders = new List<Image>(6);
        private readonly List<Text> _simCardBadges = new List<Text>(6);
        private readonly List<Text> _simCardStatus = new List<Text>(6);

        private static string SimStatusText(SimulationTeleportOption opt, bool en) => opt.Updated
            ? (en ? "● UPDATED" : "● GÜNCELLENDİ")
            : (en ? "● UPDATING SOON" : "● GÜNCELLENECEK");
        private readonly List<Text> _simCardTitles = new List<Text>(6);
        private readonly List<Text> _simCardTags = new List<Text>(6);

        private void BuildSimulationsDrawer(Transform parent)
        {
            _simulationsPanel = new GameObject("SimulationsPanel", typeof(RectTransform));
            _simulationsPanel.transform.SetParent(parent, false);
            StretchFull((RectTransform)_simulationsPanel.transform, 0f, 0f);

            _simHeaderText = CreateText("Header", _simulationsPanel.transform, "SİMÜLASYONLAR · HIZLI IŞINLAN", 26, FontStyle.Bold, TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_simHeaderText);
            PlaceTopLeft(_simHeaderText.rectTransform, 30f, -24f, 560f, 36f);

            _simHintText = CreateText("Hint", _simulationsPanel.transform, "Bir simülasyon seç ve tek tıkla doğrudan kapısına ışınlan!", 16, FontStyle.Normal, TextSecondary, TextAnchor.MiddleLeft);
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

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(320f, 146f);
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
                    new Vector2(14f, -12f), new Vector2(204f, 30f),
                    BadgeExploreBg, addBorder: false);
                Text badgeLbl = CreateText("BadgeLabel", badgeGo.transform, opt.BadgeTr, 13, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
                StretchFull(badgeLbl.rectTransform, 6f, 0f);

                Image simIc = OurWorldItemIcons.AttachLeftIconBadge(card.transform, OurWorldItemIcons.Get(opt.Icon), 52f, 0f,
                    new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.42f));
                RectTransform icBox = (RectTransform)simIc.transform.parent;
                icBox.anchorMin = icBox.anchorMax = new Vector2(1f, 1f);
                icBox.pivot = new Vector2(1f, 1f);
                icBox.anchoredPosition = new Vector2(-12f, -10f);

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
                tagRt.offsetMin = new Vector2(14f, 36f);
                tagRt.offsetMax = new Vector2(-14f, -82f);
                tag.horizontalOverflow = HorizontalWrapMode.Wrap;
                tag.lineSpacing = 1.15f;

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

                _simCardBgs.Add(bg);
                _simCardBorders.Add(border);
                _simCardBadges.Add(badgeLbl);
                _simCardTitles.Add(title);
                _simCardTags.Add(tag);
            }

            // Bottom Primary Teleport CTA
            GameObject goBtnObj = CreateRoundedPanel("Btn_SimTeleport", _simulationsPanel.transform, _pillSprite,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-60f, 64f), AccentGold, addBorder: false);
            Image goBg = goBtnObj.GetComponent<Image>();
            goBg.raycastTarget = true;
            Button goBtn = goBtnObj.AddComponent<Button>();
            goBtn.targetGraphic = goBg;
            goBtn.onClick.AddListener(() => EnterWorldAtSimulation(_selectedSimIndex));
            UiButtonFeedback goFb = goBtnObj.AddComponent<UiButtonFeedback>();
            goFb.Configure(goBtn, goBg);

            _simGoBtnLabel = CreateText("Label", goBtnObj.transform, "IŞINLAN & BAŞLA", 22, FontStyle.Bold, CtaInk, TextAnchor.MiddleCenter);
            StretchFull(_simGoBtnLabel.rectTransform, 12f, 0f);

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
            if (_simHeaderText != null) _simHeaderText.text = en ? "SIMULATIONS · FAST TELEPORT" : "SİMÜLASYONLAR · HIZLI IŞINLAN";
            if (_simHintText != null) _simHintText.text = en
                ? "Pick any simulation to preview & teleport right to its entrance!"
                : "Bir simülasyon seç ve tek tıkla doğrudan kapısına ışınlan!";

            for (int i = 0; i < _simCardBgs.Count && i < SimulationOptions.Length; i++)
            {
                bool sel = i == _selectedSimIndex;
                SimulationTeleportOption opt = SimulationOptions[i];
                _simCardBgs[i].color = sel ? CardSelected : CardSurface;
                _simCardBorders[i].color = sel ? AccentGold : BorderSubtle;
                _simCardBadges[i].text = en ? opt.BadgeEn : opt.BadgeTr;
                if (i < _simCardStatus.Count) _simCardStatus[i].text = SimStatusText(opt, en);
                _simCardTitles[i].text = en ? opt.NameEn : opt.NameTr;
                _simCardTags[i].text = en ? opt.TagEn : opt.TagTr;
            }

            if (_simGoBtnLabel != null && _selectedSimIndex >= 0 && _selectedSimIndex < SimulationOptions.Length)
            {
                SimulationTeleportOption selOpt = SimulationOptions[_selectedSimIndex];
                _simGoBtnLabel.text = en
                    ? $"⚡ TELEPORT TO {(selOpt.NameEn).ToUpperInvariant()}"
                    : $"⚡ {selOpt.NameTr.ToUpperInvariant()} KONUMUNA IŞINLAN";
            }
        }

        public void EnterWorldAtSimulation(int simIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (simIndex < 0 || simIndex >= SimulationOptions.Length) return;
            GameFeelAudio.PlayUiClick();
            StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false, launchSportIndex: -1, teleportToSimIndex: simIndex);
        }

        private void TeleportPlayerToSimulation(SimulationTeleportOption opt)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (mode.CurrentMode != ControlMode.OnFoot)
            {
                mode.SetOnFootMode(snapCamera: false);
            }
            CarryableProp.DropHeldPropIfAny();
            StreetCatController.CancelActivePet();

            if (mode.FootController != null)
            {
                mode.FootController.TeleportTo(opt.SpawnPos, Quaternion.Euler(0f, opt.SpawnYaw, 0f));
            }

            if (opt.CarPos != Vector3.zero && mode.PlayerSedan != null)
                mode.PlayerSedan.TeleportAndReset(opt.CarPos, Quaternion.identity);

            // Park beside the approach, leaving the customer lane and both bumpers accessible.
            if (opt.BringPlayerCarToLift1 && mode.PlayerSedan != null)
                mode.PlayerSedan.TeleportAndReset(
                    KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(3.15f,.22f,-4.55f), Quaternion.identity);
        }
    }
}
