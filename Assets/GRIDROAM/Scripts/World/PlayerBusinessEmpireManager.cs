using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Pillar 3A: Player-Owned Business Empire (Cafe, Döner Shop, Auto Car Wash):
    /// - 3 real 3D storefronts placed around Sultanbeyli that unlock tables, neon signage & hired 3D staff as you upgrade.
    /// - Interactive "Müşteri Siparişi Hazırla" (Counter Order Serving Mini-Game) with illustrated item icons!
    /// - Hire up to 3 staff per shop & collect real-time passive income (works offline up to 24 hours).
    /// </summary>
    public sealed class PlayerBusinessEmpireManager : MonoBehaviour
    {
        public static PlayerBusinessEmpireManager Instance { get; private set; }

        public struct BusinessDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public string SubtitleTr;
            public string SubtitleEn;
            public Vector3 WorldPos;
            public float Yaw;
            public int BuyPrice;
            public int UpgradeBaseCost;
            public int StaffCost;
            public int BaseIncomePerHour;
            public Color BrandColor;
            public OurWorldIconId IconId;
            public string[] MenuItemsTr;
            public string[] MenuItemsEn;
            public OurWorldIconId[] MenuIcons;
        }

        public static readonly BusinessDef[] Catalog =
        {
            new BusinessDef
            {
                Id = "biz_cafe",
                NameTr = "Deniz Kahve & Kafe",
                NameEn = "Deniz Coffee & Cafe",
                SubtitleTr = "Mürşit Cd. Köşesi · Kahve, Tatlı & Sıcak Çay",
                SubtitleEn = "Mürşit Ave Corner · Coffee, Pastries & Tea",
                WorldPos = new Vector3(34f, 0.12f, 44f),
                Yaw = 180f,
                BuyPrice = 1200,
                UpgradeBaseCost = 550,
                StaffCost = 400,
                BaseIncomePerHour = 180,
                BrandColor = new Color(0.16f, 0.72f, 0.72f),
                IconId = OurWorldIconId.FoodCoffee,
                MenuItemsTr = new[] { "Türk Kahvesi", "Sıcak Simit", "Fıstıklı Tatlı" },
                MenuItemsEn = new[] { "Turkish Coffee", "Warm Simit", "Pistachio Cake" },
                MenuIcons = new[] { OurWorldIconId.FoodCoffee, OurWorldIconId.FoodSimit, OurWorldIconId.FoodDessert }
            },
            new BusinessDef
            {
                Id = "biz_doner",
                NameTr = "Kuzeyyaka Usta Dönerci",
                NameEn = "Kuzeyyaka Master Döner",
                SubtitleTr = "Ada Bulvarı Çarşısı · Döner, Tost & Ayran",
                SubtitleEn = "Island Blvd Strip · Döner Wrap, Toast & Ayran",
                WorldPos = new Vector3(-42f, 0.12f, 124f),
                Yaw = 0f,
                BuyPrice = 1800,
                UpgradeBaseCost = 750,
                StaffCost = 520,
                BaseIncomePerHour = 260,
                BrandColor = new Color(0.94f, 0.36f, 0.16f),
                IconId = OurWorldIconId.FoodBurger,
                MenuItemsTr = new[] { "Et Döner Dürüm", "Soğuk Ayran", "Taze Meyve" },
                MenuItemsEn = new[] { "Beef Döner Wrap", "Cold Ayran", "Fresh Fruit" },
                MenuIcons = new[] { OurWorldIconId.FoodBurger, OurWorldIconId.FoodDrink, OurWorldIconId.FoodFruit }
            },
            new BusinessDef
            {
                Id = "biz_carwash",
                NameTr = "Express Oto Yıkama & Detay",
                NameEn = "Express Car Wash & Detailing",
                SubtitleTr = "Petrol Yolu Cd. · Köpüklü Yıkama, Jant & Cila",
                SubtitleEn = "Petrol Yolu Ave · Foam Wash, Rims & Wax",
                WorldPos = new Vector3(-62f, 0.12f, -64f),
                Yaw = 90f,
                BuyPrice = 2400,
                UpgradeBaseCost = 950,
                StaffCost = 650,
                BaseIncomePerHour = 360,
                BrandColor = new Color(0.20f, 0.56f, 0.96f),
                IconId = OurWorldIconId.GarageRim,
                MenuItemsTr = new[] { "Köpüklü Yıkama", "Jant Parlatma", "Far & Cila" },
                MenuItemsEn = new[] { "Foam Wash", "Rim Polish", "Headlight Wax" },
                MenuIcons = new[] { OurWorldIconId.GarageWrench, OurWorldIconId.GarageRim, OurWorldIconId.GarageHeadlight }
            }
        };

        private readonly GameObject[] _shopRoots = new GameObject[3];
        private readonly GameObject[] _tier2Props = new GameObject[3];
        private readonly GameObject[] _tier3Staff = new GameObject[3];
        private readonly List<Material> _mats = new List<Material>(12);

        // Counter Order Serving Mini-Game UI
        private Canvas _canvas;
        private GameObject _shiftModal;
        private Text _shiftHeader;
        private Text _shiftOrderText;
        private Image _shiftTargetIcon;
        private readonly Button[] _shiftBtns = new Button[3];
        private readonly Text[] _shiftBtnLabels = new Text[3];
        private readonly Image[] _shiftBtnIcons = new Image[3];
        private int _shiftBizIdx;
        private int _shiftRemaining;
        private int _shiftExpectedChoice;
        private int _shiftEarned;
        private bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_BusinessEmpire");
            go.AddComponent<PlayerBusinessEmpireManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            AccruePassiveIncome();
            InvokeRepeating(nameof(AccruePassiveIncome), 1f, 1f);
            BuildWorldStorefronts();
            BuildShiftUi();
            RefreshWorldVisuals();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        private Material MakeMat(Color col, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private void BuildWorldStorefronts()
        {
            Material wallCream = MakeMat(new Color(0.92f, 0.90f, 0.85f));
            Material darkWood = MakeMat(new Color(0.32f, 0.22f, 0.14f));
            Material glass = MakeMat(new Color(0.24f, 0.44f, 0.56f));
            Material steel = MakeMat(new Color(0.18f, 0.22f, 0.28f));

            for (int i = 0; i < Catalog.Length; i++)
            {
                BusinessDef b = Catalog[i];
                GameObject root = new GameObject($"PlayerBiz_{b.Id}");
                root.transform.SetParent(transform, false);
                root.transform.position = b.WorldPos;
                root.transform.rotation = Quaternion.Euler(0f, b.Yaw, 0f);
                _shopRoots[i] = root;

                Material brandMat = MakeMat(b.BrandColor, b.BrandColor * 0.55f);

                // Compact Kiosk / Storefront Pavilion
                MakeBox(root.transform, "Deck", new Vector3(0f, 0.08f, 0f), new Vector3(6.4f, 0.16f, 5.2f), steel, true);
                MakeBox(root.transform, "BackBuilding", new Vector3(0f, 1.7f, -1.2f), new Vector3(5.8f, 3.2f, 2.6f), wallCream, true);
                MakeBox(root.transform, "FrontGlass", new Vector3(0f, 1.55f, 0.14f), new Vector3(4.6f, 1.9f, 0.12f), glass, false);
                MakeBox(root.transform, "Counter", new Vector3(0f, 0.65f, 0.9f), new Vector3(3.8f, 1.0f, 0.72f), darkWood, true);
                MakeBox(root.transform, "BrandAwning", new Vector3(0f, 3.05f, 0.65f), new Vector3(6.2f, 0.48f, 2.2f), brandMat, false);

                // Tier 2 Outdoor Seating / Arch Upgrade Props (revealed when upgraded >= Lv2!)
                GameObject t2 = new GameObject("Upgrade_Tier2_Seating");
                t2.transform.SetParent(root.transform, false);
                for (int t = 0; t < 2; t++)
                {
                    float tx = t == 0 ? -2.2f : 2.2f;
                    MakeBox(t2.transform, $"Table_{t}", new Vector3(tx, 0.55f, 2.15f), new Vector3(1.1f, 0.12f, 1.1f), darkWood, true);
                    MakeBox(t2.transform, $"Leg_{t}", new Vector3(tx, 0.28f, 2.15f), new Vector3(0.18f, 0.52f, 0.18f), steel, false);
                    MakeBox(t2.transform, $"Umbrella_{t}", new Vector3(tx, 2.15f, 2.15f), new Vector3(1.8f, 0.14f, 1.8f), brandMat, false);
                }
                _tier2Props[i] = t2;

                // Staff Figure Behind Counter (revealed when StaffCount >= 1!)
                GameObject stf = new GameObject("HiredStaff_Visual");
                stf.transform.SetParent(root.transform, false);
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(stf.transform, false);
                body.transform.localPosition = new Vector3(0f, 1.02f, 0.25f);
                body.transform.localScale = new Vector3(0.54f, 0.88f, 0.54f);
                Destroy(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().sharedMaterial = brandMat;
                _tier3Staff[i] = stf;

                SphereCollider trigCol = root.AddComponent<SphereCollider>();
                trigCol.isTrigger = true;
                trigCol.radius = 3.8f;
                InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, b.Id, b.NameTr, 3.8f);
                trig.SetCustomPrompt($"İşletme Yönetimi: {b.NameTr}", $"Manage Business: {b.NameEn}");
            }
        }

        private static void MakeBox(Transform p, string n, Vector3 pos, Vector3 scl, Material m, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scl;
            if (!col) Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (trig.InteractableId == Catalog[i].Id)
                {
                    if (IsOwned(i))
                    {
                        int idx = i;
                        EconomyOwnerPanel.Open(this, LocalizationService.IsEnglish ? Catalog[i].NameEn : Catalog[i].NameTr,
                            GetSaleValue(i), () => StartServingShift(idx), () => SellBusiness(idx));
                    }
                    else OpenWorldSandboxHubPanel.OpenToTab(2); // Businesses tab
                    return;
                }
            }
        }

        // =====================================================================
        // PUBLIC ECONOMY API (BUY, UPGRADE, HIRE STAFF, PASSIVE INCOME)
        // =====================================================================
        public static bool IsOwned(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.ownedBusinessIds == null || idx < 0 || idx >= Catalog.Length) return false;
            return d.ownedBusinessIds.Contains(Catalog[idx].Id);
        }

        public static int GetLevel(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.ownedBusinessIds == null || idx < 0 || idx >= Catalog.Length) return 0;
            int pos = d.ownedBusinessIds.IndexOf(Catalog[idx].Id);
            if (pos < 0) return 0;
            return (d.businessLevels != null && pos < d.businessLevels.Count) ? Mathf.Max(1, d.businessLevels[pos]) : 1;
        }

        public static int GetStaffCount(int idx)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.ownedBusinessIds == null || idx < 0 || idx >= Catalog.Length) return 0;
            int pos = d.ownedBusinessIds.IndexOf(Catalog[idx].Id);
            if (pos < 0) return 0;
            return (d.businessStaffCounts != null && pos < d.businessStaffCounts.Count) ? Mathf.Max(0, d.businessStaffCounts[pos]) : 0;
        }

        public static int GetHourlyPassiveIncome(int idx)
        {
            return IsOwned(idx) ? Mathf.Max(0, EconomyInvestmentLedger.BusinessGross(idx) - EconomyInvestmentLedger.BusinessCosts(idx)) : 0;
        }

        public static int GetTotalHourlyPassiveIncome()
        {
            int sum = 0;
            for (int i = 0; i < Catalog.Length; i++) sum += GetHourlyPassiveIncome(i);
            return sum;
        }

        public static int PendingCash
        {
            get
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                return d != null ? d.businessPendingCash : 0;
            }
        }

        public void AccruePassiveIncome()
        {
            EconomyInvestmentLedger.Tick();
        }

        public bool TryBuyBusiness(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (idx < 0 || idx >= Catalog.Length) { msg = ""; return false; }
            BusinessDef b = Catalog[idx];
            if (IsOwned(idx)) { msg = en ? "Already owned!" : "Bu dükkan zaten senin!"; return false; }

            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(b.BuyPrice))
            {
                msg = en ? $"Need {b.BuyPrice} ₺ to buy {b.NameEn}!" : $"{b.NameTr} için {b.BuyPrice} ₺ gerekli!";
                return false;
            }
            SaveData d = sm.Data;
            if (d.ownedBusinessIds == null) d.ownedBusinessIds = new List<string>();
            if (d.businessLevels == null) d.businessLevels = new List<int>();
            if (d.businessStaffCounts == null) d.businessStaffCounts = new List<int>();
            EconomyInvestmentLedger.Ensure(d);
            d.ownerInvestmentHours[idx] = 0;
            while (d.businessLevels.Count < d.ownedBusinessIds.Count) d.businessLevels.Add(1);
            while (d.businessStaffCounts.Count < d.ownedBusinessIds.Count) d.businessStaffCounts.Add(0);
            d.ownedBusinessIds.Add(b.Id);
            d.businessLevels.Add(1);
            d.businessStaffCounts.Add(0);
            if (d.lastBusinessIncomeUtc <= 0) d.lastBusinessIncomeUtc = DateTime.UtcNow.Ticks;
            BankEconomyService.AdjustCreditScore(25);
            sm.Save();

            RefreshWorldVisuals();
            NeighborhoodReputation.AddReputation(65);
            GameFeelAudio.PlayMilestoneFanfare();
            msg = en ? $"🎉 Bought {b.NameEn}! Serve customers or hire staff!" : $"🎉 {b.NameTr} artık senin! Tezgâha geç veya eleman işe al!";
            return true;
        }

        public bool TryUpgradeBusiness(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (!IsOwned(idx)) { msg = en ? "Buy the shop first!" : "Önce dükkanı satın al!"; return false; }
            int lv = GetLevel(idx);
            if (lv >= 3) { msg = en ? "Already Max Level (Lv.3)!" : "Zaten son seviye (Sv.3)!"; return false; }
            int cost = Catalog[idx].UpgradeBaseCost * lv;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(cost))
            {
                msg = en ? $"Upgrade costs {cost} ₺!" : $"Yükseltme {cost} ₺!";
                return false;
            }
            int pos = sm.Data.ownedBusinessIds.IndexOf(Catalog[idx].Id);
            while (sm.Data.businessLevels.Count <= pos) sm.Data.businessLevels.Add(1);
            sm.Data.businessLevels[pos] = lv + 1;
            BankEconomyService.AdjustCreditScore(15);
            sm.Save();
            RefreshWorldVisuals();
            GameFeelAudio.PlayCoinChime();
            msg = en ? $"✨ Upgraded to Lv.{lv + 1}! New tables & higher revenue!" : $"✨ Sv.{lv + 1}'e yükseltildi! Yeni masa/donanım ve yüksek ciro!";
            return true;
        }

        public bool TryHireStaff(int idx, out string msg)
        {
            EconomyInvestmentLedger.Tick();
            bool en = LocalizationService.IsEnglish;
            if (!IsOwned(idx)) { msg = en ? "Buy the shop first!" : "Önce dükkanı satın al!"; return false; }
            int st = GetStaffCount(idx);
            if (st >= 3) { msg = en ? "Full staff team (3/3)!" : "Ekip tamamen dolu (3/3)!"; return false; }
            int cost = Catalog[idx].StaffCost;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(cost))
            {
                msg = en ? $"Hiring costs {cost} ₺!" : $"Çalışan alımı {cost} ₺!";
                return false;
            }
            int pos = sm.Data.ownedBusinessIds.IndexOf(Catalog[idx].Id);
            while (sm.Data.businessStaffCounts.Count <= pos) sm.Data.businessStaffCounts.Add(0);
            sm.Data.businessStaffCounts[pos] = st + 1;
            sm.Save();
            RefreshWorldVisuals();
            GameFeelAudio.PlayCoinChime();
            msg = en ? $"👨‍🍳 Hired staff #{st + 1}! Passive income increased!" : $"👨‍🍳 {st + 1}. çalışan işe alındı! Pasif gelirin arttı!";
            return true;
        }

        public int CollectPassiveIncome()
        {
            AccruePassiveIncome();
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null || sm.Data.businessPendingCash <= 0) return 0;
            int cash = sm.Data.businessPendingCash;
            sm.Data.businessPendingCash = 0;
            sm.AddMoney(cash);
            sm.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            return cash;
        }

        public int GetSaleValue(int idx) => IsOwned(idx) ? EconomyInvestmentLedger.Resale(idx, Catalog[idx].BuyPrice,
            Catalog[idx].UpgradeBaseCost * (GetLevel(idx) == 3 ? 3 : GetLevel(idx) - 1)) : 0;

        public int SellBusiness(int idx)
        {
            EconomyInvestmentLedger.Tick();
            int value = GetSaleValue(idx);
            if (value <= 0) return 0;
            SaveManager sm = SaveManager.Instance;
            SaveData d = sm.Data;
            int pos = d.ownedBusinessIds.IndexOf(Catalog[idx].Id);
            d.ownedBusinessIds.RemoveAt(pos);
            if (pos < d.businessLevels.Count) d.businessLevels.RemoveAt(pos);
            if (pos < d.businessStaffCounts.Count) d.businessStaffCounts.RemoveAt(pos);
            sm.AddMoney(value);
            sm.Save();
            RefreshWorldVisuals();
            return value;
        }

        private void RefreshWorldVisuals()
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (_tier2Props[i] != null) _tier2Props[i].SetActive(GetLevel(i) >= 2);
                if (_tier3Staff[i] != null) _tier3Staff[i].SetActive(GetStaffCount(i) >= 1);
            }
        }

        // =====================================================================
        // HANDS-ON COUNTER ORDER SERVING MINI-GAME (ILLUSTRATED!)
        // =====================================================================
        public void StartServingShift(int bizIdx)
        {
            if (bizIdx < 0 || bizIdx >= Catalog.Length || !IsOwned(bizIdx)) return;
            _shiftBizIdx = bizIdx;
            _shiftRemaining = 3;
            _shiftEarned = 0;

            bool en = LocalizationService.IsEnglish;
            BusinessDef b = Catalog[bizIdx];
            _shiftHeader.text = en ? $"{b.NameEn} · Serve Orders" : $"{b.NameTr} · Müşteri Tezgâhı";

            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                _shiftBtnIcons[i].sprite = OurWorldItemIcons.Get(b.MenuIcons[i]);
                _shiftBtnLabels[i].text = en ? b.MenuItemsEn[i] : b.MenuItemsTr[i];
                _shiftBtns[i].onClick.RemoveAllListeners();
                _shiftBtns[i].onClick.AddListener(() => HandleServeChoice(choice));
            }

            NextShiftOrder();
            _shiftModal.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
        }

        private void NextShiftOrder()
        {
            bool en = LocalizationService.IsEnglish;
            BusinessDef b = Catalog[_shiftBizIdx];
            _shiftExpectedChoice = UnityEngine.Random.Range(0, 3);
            string want = en ? b.MenuItemsEn[_shiftExpectedChoice] : b.MenuItemsTr[_shiftExpectedChoice];
            _shiftTargetIcon.sprite = OurWorldItemIcons.Get(b.MenuIcons[_shiftExpectedChoice]);
            _shiftOrderText.text = en
                ? $"Customer Order ({4 - _shiftRemaining}/3):\n<b>\"One {want}, please!\"</b>"
                : $"Müşteri Siparişi ({4 - _shiftRemaining}/3):\n<b>\"Usta, bir {want} alabilir miyim?\"</b>";
        }

        public static int CalculateOrderPay(int level, bool correct) => correct ? 12 + level * 3 : 0;

        private void HandleServeChoice(int chosen)
        {
            bool en = LocalizationService.IsEnglish;
            bool ok = chosen == _shiftExpectedChoice;
            int pay = CalculateOrderPay(GetLevel(_shiftBizIdx), ok);
            _shiftEarned += pay;
            if (ok) GameFeelAudio.PlayCoinChime(); else GameFeelAudio.PlayUiClick();

            _shiftRemaining--;
            if (_shiftRemaining <= 0)
            {
                _shiftModal.SetActive(false);
                PlayerModeController.Instance?.SetModalLock(this, false);
                SaveManager sm = SaveManager.Instance;
                if (sm != null && sm.Data != null)
                {
                    sm.Data.totalBusinessServed += 3;
                    sm.AddMoney(_shiftEarned);
                    sm.Save();
                }
                NeighborhoodReputation.AddReputation(25);
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"💼 Business Shift Complete! Earned +{_shiftEarned} ₺ & +25 Rep!"
                    : $"💼 Tezgâh Vardiyası Tamamlandı! +{_shiftEarned} ₺ & +25 Saygınlık!");
                return;
            }
            NextShiftOrder();
        }

        private void BuildShiftUi()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_BusinessShift", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 168;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _shiftModal = new GameObject("BizShiftScrim", typeof(RectTransform), typeof(Image));
            _shiftModal.transform.SetParent(cGo.transform, false);
            RectTransform srt = (RectTransform)_shiftModal.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            _shiftModal.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = new GameObject("ShiftCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_shiftModal.transform, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(780f, 440f);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentGold);

            _shiftHeader = OurWorldUiKit.CreateText("Hdr", card.transform, "", 25, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            RectTransform hrt = _shiftHeader.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(28f, -20f); hrt.sizeDelta = new Vector2(-100f, 36f);

            Button cl = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 42f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, () =>
                {
                    _shiftModal.SetActive(false);
                    PlayerModeController.Instance?.SetModalLock(this, false);
                });
            RectTransform clrt = (RectTransform)cl.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-20f, -18f);

            _shiftTargetIcon = OurWorldItemIcons.AttachTopIcon(card.transform, OurWorldItemIcons.Get(OurWorldIconId.FoodCoffee), new Vector2(84f, 84f), 74f);

            _shiftOrderText = OurWorldUiKit.CreateText("Order", card.transform, "", 22, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
            _shiftOrderText.supportRichText = true;
            RectTransform ort = _shiftOrderText.rectTransform;
            ort.anchorMin = new Vector2(0f, 0.34f); ort.anchorMax = new Vector2(1f, 0.62f);
            ort.offsetMin = new Vector2(24f, 0f); ort.offsetMax = new Vector2(-24f, 0f);

            GameObject row = new GameObject("ServeButtons", typeof(RectTransform));
            row.transform.SetParent(card.transform, false);
            RectTransform rrt = (RectTransform)row.transform;
            rrt.anchorMin = new Vector2(0f, 0f); rrt.anchorMax = new Vector2(1f, 0f); rrt.pivot = new Vector2(0.5f, 0f);
            rrt.anchoredPosition = new Vector2(0f, 24f); rrt.sizeDelta = new Vector2(-48f, 118f);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f; hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;

            for (int i = 0; i < 3; i++)
            {
                GameObject btnGo = new GameObject($"Serve_{i}", typeof(RectTransform), typeof(Image));
                btnGo.transform.SetParent(row.transform, false);
                Image bg = OurWorldUiKit.ApplyRounded(btnGo.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
                OurWorldUiKit.AddHairlineBorder(btnGo.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentTeal);
                _shiftBtnIcons[i] = OurWorldItemIcons.AttachTopIcon(btnGo.transform, OurWorldItemIcons.Get(OurWorldIconId.GenericBag), new Vector2(54f, 54f), 10f);
                _shiftBtnLabels[i] = OurWorldUiKit.CreateStretchText("Lbl", btnGo.transform, "", 18, FontStyle.Bold, Color.white, TextAnchor.LowerCenter, 8f, 12f);
                Button b = btnGo.AddComponent<Button>();
                b.targetGraphic = bg;
                _shiftBtns[i] = b;
            }
            _shiftModal.SetActive(false);
        }
    }
}
