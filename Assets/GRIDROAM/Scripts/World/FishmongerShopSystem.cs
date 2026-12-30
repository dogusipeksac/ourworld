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
    /// Sultanbeyli Balıkçısı (Fishmonger Shop) next to Sultanbeyli Lake's fishing pier.
    /// Players deliver caught fish (SaveData.invFishCount / invFishTotalValue) either:
    /// 1) Onto the iced display counter for Reis Hasan to sell live to strolling 3D NPC customers (+20% retail profit!), or
    /// 2) Instant wholesale cash-out.
    /// Live 3D OW_LakeFish props populate the ice bed, and real Mixamo NPC customers walk up, browse,
    /// speak in 3D speech bubbles, buy fish, and fill the player's pending register earnings!
    /// </summary>
    public sealed class FishmongerShopSystem : MonoBehaviour
    {
        public static FishmongerShopSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        // Clean lakeside promenade spot just east of Sultanbeyli Lake pier (-182, 0, 0)
        public static readonly Vector3 ShopWorldPos = new Vector3(-164.5f, 0.04f, -15.0f);
        private const float ShopYaw = -28f;
        private const float ConsignmentBonusMul = 1.20f; // +20% more profit when sold to customers!

        // Consignment stock & register state
        private int _stockFishCount;
        private int _stockTotalRetailValue;
        private int _pendingEarnings;
        private int _totalSoldToCustomers;
        private float _nextCustomerTimer = 4.5f;

        // Live 3D shop visuals
        private Transform _shopRoot;
        private Transform _iceBedRoot;
        private ProceduralHumanoid _fishmongerNpc;
        private readonly List<GameObject> _displayFishProps = new List<GameObject>(12);
        private readonly List<Material> _mats = new List<Material>(16);

        // Live NPC customer state
        private enum CustState { None, WalkingIn, Browsing, WalkingOut }
        private CustState _custState = CustState.None;
        private ProceduralHumanoid _activeCustomer;
        private string _activeCustomerName;
        private Vector3 _custSpawnWorld;
        private Vector3 _custBrowseWorld;
        private float _custBrowseTimer;
        private int _custSerial;

        // Interactive UI
        private Canvas _canvas;
        private GameObject _modalRoot;
        private Text _titleText;
        private Text _playerFishText;
        private Text _shopStockText;
        private Text _pendingCashText;
        private Text _soldStatsText;
        private Button _deliverConsignBtn;
        private Text _deliverConsignLbl;
        private Button _instantSellBtn;
        private Text _instantSellLbl;
        private Button _collectCashBtn;
        private Text _collectCashLbl;
        private bool _isUiOpen;
        private bool _subscribed;

        private static readonly string[] CustomerNames =
        {
            "Ayşe Teyze", "Mustafa Amca", "Zehra Hanım", "Selim Abi", "Fatma Abla", "Orhan Bey", "Elif", "Kemal Usta"
        };

        private static readonly string[] BuyLinesTr =
        {
            "Maşallah balıklar çok taze! İki porsiyon sarar mısın Reis?",
            "Göletten yeni mi çıktı bunlar? Akşama tava yapalım!",
            "Mis gibi taze balık! Bir tane seçip alayım hemen.",
            "Kuzeyyaka Balıkçısı'nın balığı bambaşka, ellerine sağlık!"
        };

        private static readonly string[] BuyLinesEn =
        {
            "These fish look super fresh! Wrap one up for me, captain!",
            "Freshly caught from the lake? Perfect for dinner tonight!",
            "Nothing beats fresh local fish from Kuzeyyaka Fishmonger!",
            "Looks delicious! I'll take one right away!"
        };

        public static FishmongerShopSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("Sultanbeyli_FishmongerShop");
            Instance = go.AddComponent<FishmongerShopSystem>();
            return Instance;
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
            LoadShopStateFromSave();
            BuildPhysicalFishShop();
            if (_stockFishCount > 0) RebuildIcedFishDisplay();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                _subscribed = true;
            }
        }

        private void LoadShopStateFromSave()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            _stockFishCount = Mathf.Max(0, d.fishShopStockCount);
            _stockTotalRetailValue = Mathf.Max(0, d.fishShopStockRetailValue);
            _pendingEarnings = Mathf.Max(0, d.fishShopPendingEarnings);
            _totalSoldToCustomers = Mathf.Max(0, d.fishShopTotalSold);
        }

        private void SaveShopStateToSave(bool persistDisk)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            d.fishShopStockCount = Mathf.Max(0, _stockFishCount);
            d.fishShopStockRetailValue = Mathf.Max(0, _stockTotalRetailValue);
            d.fishShopPendingEarnings = Mathf.Max(0, _pendingEarnings);
            d.fishShopTotalSold = Mathf.Max(0, _totalSoldToCustomers);
            if (persistDisk) SaveManager.Instance.Save();
        }

        private void OnDestroy()
        {
            SaveShopStateToSave(persistDisk: true);
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            if (_isUiOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
                PlayerModeController.Instance.FootController?.SetMovementEnabled(true);
            }
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] != null) Destroy(_mats[i]);
            }
            _mats.Clear();
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // 1. REALISTIC LAKESIDE FISHMONGER SHOP ARCHITECTURE
        // =====================================================================
        private void BuildPhysicalFishShop()
        {
            if (_shopRoot != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Sprites/Default");

            Material stoneMat   = MakeMat(lit, "FishShop_Stone",   new Color(0.84f, 0.82f, 0.77f), 0.28f, "hamidiye_concrete_slab_albedo", "hamidiye_concrete_slab_normal", new Vector2(3f, 2f));
            Material woodMat    = MakeMat(lit, "FishShop_Wood",    new Color(0.54f, 0.36f, 0.22f), 0.36f, "wood_oak_albedo", "wood_oak_normal", new Vector2(2f, 2f));
            Material navyMat    = MakeMat(lit, "FishShop_Navy",    new Color(0.10f, 0.26f, 0.44f), 0.38f, null, "metal_brushed_normal", new Vector2(2f, 2f));
            Material whiteMat   = MakeMat(lit, "FishShop_White",   new Color(0.94f, 0.96f, 0.98f), 0.45f, null, null, Vector2.one);
            Material iceMat     = MakeMat(lit, "FishShop_Ice",     new Color(0.76f, 0.92f, 0.98f), 0.86f, null, null, Vector2.one);
            Material steelMat   = MakeMat(lit, "FishShop_Steel",   new Color(0.66f, 0.70f, 0.74f), 0.74f, null, "metal_brushed_normal", new Vector2(2f, 2f), 0.65f);
            Material glowMat    = MakeEmissive(lit, "FishShop_Glow", new Color(0.88f, 0.96f, 1.0f), 1.15f);

            _shopRoot = new GameObject("Sultanbeyli_BalikciDukkani").transform;
            _shopRoot.SetParent(transform, false);
            _shopRoot.position = ShopWorldPos;
            _shopRoot.rotation = Quaternion.Euler(0f, ShopYaw, 0f);
            RelocateOverlappingTrees();
            StartCoroutine(DeferredRelocateOverlappingTrees());

            GameObject kitShop = WorldKit.Place("Shop_Fishmonger", _shopRoot, Vector3.zero, 0f, name: "WK_Shop_Fishmonger");
            if (kitShop != null)
            {
                WorldKit.Solid("ShopFloor", _shopRoot, new Vector3(0f, 0.05f, 0f), new Vector3(7.2f, 0.12f, 5.2f));
                WorldKit.Solid("BackWall", _shopRoot, new Vector3(0f, 1.55f, -2.15f), new Vector3(6.8f, 3.0f, 0.24f));
                WorldKit.Solid("SideWall_L", _shopRoot, new Vector3(-3.3f, 1.55f, -0.45f), new Vector3(0.24f, 3.0f, 3.6f));
                WorldKit.Solid("SideWall_R", _shopRoot, new Vector3( 3.3f, 1.55f, -0.45f), new Vector3(0.24f, 3.0f, 3.6f));
                WorldKit.Solid("Crate_L", _shopRoot, new Vector3(-2.35f, 0.45f, -1.35f), new Vector3(0.95f, 0.85f, 0.65f));
                WorldKit.Solid("Crate_R", _shopRoot, new Vector3( 2.35f, 0.34f, -1.35f), new Vector3(0.95f, 0.55f, 0.65f));
                CreateSign("KUZEYYAKA BALIKÇISI · TAZE BALIK", _shopRoot, new Vector3(0f, 3.46f, 2.01f), Quaternion.Euler(0f, 180f, 0f), 0.055f, Color.white);

                GameObject counter = WorldKit.Solid("FishCounterBase", _shopRoot, new Vector3(0f, 0.52f, 1.05f), new Vector3(4.8f, 0.98f, 1.25f)).gameObject;
                GameObject iceAnchor = new GameObject("CrushedIceBed");
                iceAnchor.transform.SetParent(_shopRoot, false);
                iceAnchor.transform.localPosition = new Vector3(0f, 1.04f, 1.08f);
                iceAnchor.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                iceAnchor.transform.localScale = new Vector3(4.45f, 0.10f, 1.06f);
                _iceBedRoot = iceAnchor.transform;

                InteractableTrigger trigKit = counter.AddComponent<InteractableTrigger>();
                trigKit.Configure(InteractableKind.InspectObject, "fishmonger_shop_counter", "ui.btn.interact", 3.4f);
                trigKit.SetCustomPrompt(
                    "Kuzeyyaka Balıkçısı · Balık Ver & Kazanç Topla",
                    "Kuzeyyaka Fishmonger · Deliver Fish & Collect Earnings");
            }
            else
            {
                // Stone shop deck & back kiosk cabin fallback
                Box("ShopFloor",   _shopRoot, new Vector3(0f, 0.05f, 0f),     new Vector3(7.2f, 0.12f, 5.2f), stoneMat, col: true);
                Box("BackWall",    _shopRoot, new Vector3(0f, 1.55f, -2.15f), new Vector3(6.8f, 3.0f, 0.22f),  stoneMat, col: true);
                Box("SideWall_L",  _shopRoot, new Vector3(-3.3f, 1.55f, -0.45f), new Vector3(0.22f, 3.0f, 3.6f), woodMat, col: true);
                Box("SideWall_R",  _shopRoot, new Vector3( 3.3f, 1.55f, -0.45f), new Vector3(0.22f, 3.0f, 3.6f), woodMat, col: true);
                Box("RoofSlab",    _shopRoot, new Vector3(0f, 3.12f, -0.25f), new Vector3(7.4f, 0.22f, 4.4f),  navyMat, col: false);

                for (int s = -3; s <= 3; s++)
                {
                    GameObject stripe = Box($"AwningStripe_{s}", _shopRoot, new Vector3(s * 0.98f, 2.86f, 2.25f), new Vector3(0.96f, 0.08f, 1.75f), (s % 2 == 0) ? navyMat : whiteMat, col: false);
                    stripe.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                }

                Box("SignBoard", _shopRoot, new Vector3(0f, 3.45f, 1.85f), new Vector3(6.6f, 0.72f, 0.22f), navyMat, col: false);
                Box("SignStrip", _shopRoot, new Vector3(0f, 3.06f, 1.94f), new Vector3(6.4f, 0.07f, 0.08f), glowMat, col: false);
                CreateSign("KUZEYYAKA BALIKÇISI · TAZE BALIK", _shopRoot, new Vector3(0f, 3.46f, 2.02f), Quaternion.Euler(0f, 180f, 0f), 0.055f, Color.white);

                GameObject counter = Box("FishCounterBase", _shopRoot, new Vector3(0f, 0.52f, 1.05f), new Vector3(4.8f, 0.98f, 1.25f), whiteMat, col: true);
                Box("CounterTrim", _shopRoot, new Vector3(0f, 0.98f, 1.05f), new Vector3(4.92f, 0.09f, 1.35f), steelMat, col: false);
                GameObject iceBed = Box("CrushedIceBed", _shopRoot, new Vector3(0f, 1.04f, 1.08f), new Vector3(4.45f, 0.10f, 1.06f), iceMat, col: false);
                iceBed.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                _iceBedRoot = iceBed.transform;

                Box("Crate_L", _shopRoot, new Vector3(-2.35f, 0.34f, -1.35f), new Vector3(0.95f, 0.55f, 0.65f), woodMat, col: true);
                Box("Crate_R", _shopRoot, new Vector3( 2.35f, 0.34f, -1.35f), new Vector3(0.95f, 0.55f, 0.65f), woodMat, col: true);
                Box("ScaleBase", _shopRoot, new Vector3(1.85f, 1.09f, 0.78f), new Vector3(0.36f, 0.14f, 0.34f), steelMat, col: false);

                InteractableTrigger trig = counter.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, "fishmonger_shop_counter", "ui.btn.interact", 3.4f);
                trig.SetCustomPrompt(
                    "Kuzeyyaka Balıkçısı · Balık Ver & Kazanç Topla",
                    "Kuzeyyaka Fishmonger · Deliver Fish & Collect Earnings");
            }

            // Spawn Fishmonger NPC (Reis Hasan) standing behind the iced counter
            ProceduralHumanoid tpl = PlayerModeController.Instance?.FootController?.Humanoid;
            if (tpl != null)
            {
                _fishmongerNpc = ProceduralHumanoid.CloneVisible(tpl, _shopRoot);
                _fishmongerNpc.name = "NPC_BalikciReisHasan";
                _fishmongerNpc.transform.localPosition = new Vector3(0f, 0.11f, -0.35f);
                _fishmongerNpc.transform.localRotation = Quaternion.identity;
                _fishmongerNpc.SetLocomotion(0f, true, 0f);
                Collider[] cols = _fishmongerNpc.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                WorldPhysicsSolidifier.EnsureKinematicActorPhysics(_fishmongerNpc.gameObject, 0.29f, 1.76f, 0.88f);
                MixamoNpcSkin.TryAttach(_fishmongerNpc, CharacterArchetype.CasualMale, new Color(0.12f, 0.36f, 0.62f), leatherCoat: false, tintStrength: 0.72f);
            }

            // World anchor points for live visiting NPC customers
            _custSpawnWorld = _shopRoot.TransformPoint(new Vector3(-7.5f, 0.04f, 4.6f));
            _custBrowseWorld = _shopRoot.TransformPoint(new Vector3(0.2f, 0.04f, 2.55f));
        }

        private void RebuildIcedFishDisplay()
        {
            for (int i = 0; i < _displayFishProps.Count; i++)
            {
                if (_displayFishProps[i] != null) Destroy(_displayFishProps[i]);
            }
            _displayFishProps.Clear();

            if (_iceBedRoot == null || _stockFishCount <= 0) return;

            int showCount = Mathf.Min(_stockFishCount, 12);
            for (int i = 0; i < showCount; i++)
            {
                int row = i / 6;
                int col = i % 6;
                float lx = -0.38f + col * 0.15f;
                float lz = row == 0 ? -0.22f : 0.22f;

                GameObject fish = OurWorldModelLibrary.InstantiateModel(
                    "OW_LakeFish", _iceBedRoot,
                    new Vector3(lx, 0.58f, lz),
                    Quaternion.Euler(0f, (i % 2 == 0 ? 84f : 96f), 90f));
                if (fish == null)
                {
                    fish = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    fish.transform.SetParent(_iceBedRoot, false);
                    fish.transform.localPosition = new Vector3(lx, 0.58f, lz);
                    fish.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    fish.transform.localScale = new Vector3(0.06f, 0.14f, 0.04f);
                    Destroy(fish.GetComponent<Collider>());
                }
                else
                {
                    // Compensate parent non-uniform scale (4.45, 0.10, 1.06) cleanly via world-scale wrapper
                    fish.transform.SetParent(_shopRoot, false);
                    Vector3 worldSlot = _iceBedRoot.TransformPoint(new Vector3(lx, 0.58f, lz));
                    fish.transform.position = worldSlot + Vector3.up * 0.04f;
                    fish.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 85f : 95f), 90f);
                    fish.transform.localScale = Vector3.one * 0.52f;
                    Collider[] fc = fish.GetComponentsInChildren<Collider>(true);
                    for (int c = 0; c < fc.Length; c++) Destroy(fc[c]);
                }
                _displayFishProps.Add(fish);
            }
        }

        // =====================================================================
        // 2. LIVE NPC CUSTOMER SHOPPING & AUTOMATIC FISH SALES LOOP
        // =====================================================================
        private void Update()
        {
            if (_isUiOpen && UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseUi();
            }

            if (_stockFishCount <= 0 && _custState == CustState.None) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_custState == CustState.None)
            {
                _nextCustomerTimer -= dt;
                if (_nextCustomerTimer <= 0f && _stockFishCount > 0)
                {
                    SpawnShoppingCustomer();
                }
                return;
            }

            if (_activeCustomer == null)
            {
                _custState = CustState.None;
                _nextCustomerTimer = 6f;
                return;
            }

            if (_custState == CustState.WalkingIn)
            {
                if (MoveCustomerToward(_custBrowseWorld, dt))
                {
                    _custState = CustState.Browsing;
                    _custBrowseTimer = 3.2f;
                    _activeCustomer.SetLocomotion(0f, true, 0f);
                    if (_shopRoot != null)
                    {
                        Vector3 look = _shopRoot.position - _activeCustomer.transform.position;
                        look.y = 0f;
                        if (look.sqrMagnitude > 0.01f) _activeCustomer.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                    }
                    bool en = LocalizationService.IsEnglish;
                    string line = en
                        ? BuyLinesEn[_custSerial % BuyLinesEn.Length]
                        : BuyLinesTr[_custSerial % BuyLinesTr.Length];
                    NpcSpeechBubbleManager.Say(_activeCustomer.transform, _activeCustomerName, line, 3.0f, NpcBubbleMood.Friendly, 1.9f);
                }
            }
            else if (_custState == CustState.Browsing)
            {
                _custBrowseTimer -= dt;
                if (_custBrowseTimer <= 0f)
                {
                    CompleteCustomerFishSale();
                    _custState = CustState.WalkingOut;
                }
            }
            else if (_custState == CustState.WalkingOut)
            {
                if (MoveCustomerToward(_custSpawnWorld, dt))
                {
                    Destroy(_activeCustomer.gameObject);
                    _activeCustomer = null;
                    _custState = CustState.None;
                    _nextCustomerTimer = UnityEngine.Random.Range(5.5f, 9.0f);
                }
            }
        }

        private void SpawnShoppingCustomer()
        {
            ProceduralHumanoid tpl = PlayerModeController.Instance?.FootController?.Humanoid;
            if (tpl == null)
            {
                // Fallback headless sale if player template isn't ready
                CompleteCustomerFishSale();
                _nextCustomerTimer = 7.0f;
                return;
            }

            _custSerial++;
            _activeCustomerName = CustomerNames[_custSerial % CustomerNames.Length];
            _activeCustomer = ProceduralHumanoid.CloneVisible(tpl, transform);
            _activeCustomer.name = $"FishCustomer_{_custSerial:00}";
            _activeCustomer.transform.position = _custSpawnWorld;
            Collider[] cols = _activeCustomer.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

            CharacterArchetype arch = (_custSerial % 2 == 0) ? CharacterArchetype.CasualFemale : CharacterArchetype.CasualMale;
            Color shirtCol = Color.HSVToRGB((_custSerial * 0.19f) % 1f, 0.45f, 0.58f);
            MixamoNpcSkin.TryAttach(_activeCustomer, arch, shirtCol, leatherCoat: false, tintStrength: 0.65f);

            _custState = CustState.WalkingIn;
        }

        private bool MoveCustomerToward(Vector3 target, float dt)
        {
            Vector3 cur = _activeCustomer.transform.position;
            Vector3 delta = target - cur;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist <= 0.35f) return true;

            Vector3 dir = delta / dist;
            float speed = 1.65f;
            cur += dir * Mathf.Min(dist, speed * dt);
            cur.y = 0.11f;
            _activeCustomer.transform.position = cur;
            _activeCustomer.transform.rotation = Quaternion.Slerp(_activeCustomer.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 6f);
            _activeCustomer.SetLocomotion(0.55f, true, 0f);
            return false;
        }

        private void CompleteCustomerFishSale()
        {
            if (_stockFishCount <= 0) return;

            int unitRetail = Mathf.Max(20, Mathf.RoundToInt(_stockTotalRetailValue / (float)_stockFishCount));
            _stockFishCount--;
            _stockTotalRetailValue = Mathf.Max(0, _stockTotalRetailValue - unitRetail);
            _pendingEarnings += unitRetail;
            _totalSoldToCustomers++;
            SaveShopStateToSave(persistDisk: true);

            RebuildIcedFishDisplay();

            bool en = LocalizationService.IsEnglish;
            if (_fishmongerNpc != null)
            {
                NpcSpeechBubbleManager.Say(
                    _fishmongerNpc.transform,
                    en ? "Captain Hasan" : "Balıkçı Reis Hasan",
                    en ? $"Sold 1 fresh fish (+{unitRetail} ₺ waiting in register!)" : $"1 taze balık satıldı! (+{unitRetail} ₺ kasada birikti!)",
                    2.8f, NpcBubbleMood.Friendly, 2.0f);
            }

            if (_shopRoot != null)
            {
                GameFeelAudio.SpawnBurst(_shopRoot.TransformPoint(new Vector3(0f, 1.35f, 1.0f)), OurWorldUiKit.AccentGold, 8, 0.5f);
            }

            if (_isUiOpen) RefreshUi();
        }

        // =====================================================================
        // 3. INTERACTION & TRANSACTION LOGIC
        // =====================================================================
        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig.InteractableId != "fishmonger_shop_counter") return;
            OpenUi();
        }

        private void DeliverFishToCounter()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.invFishCount + OurWorld.Fishing.FishingProgress.CarriedCount <= 0) return;

            int count = d.invFishCount;
            int baseVal = 0;
            int tracked = FishingSimulationEconomy.GetCoolerFishCount();
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++)
                baseVal += FishingSimulationEconomy.RemoveStock(i, d.fishSpeciesCounts[i]);
            if (count > tracked) baseVal += Mathf.Max(0, d.invFishTotalValue - baseVal);
            count = Mathf.Max(count, tracked);
            baseVal += OurWorld.Fishing.FishingProgress.HandOverAll(out int bagged);
            count += bagged;
            int retailVal = Mathf.RoundToInt(baseVal * ConsignmentBonusMul);

            d.invFishCount = 0;
            d.invFishTotalValue = 0;

            _stockFishCount += count;
            _stockTotalRetailValue += retailVal;
            SaveShopStateToSave(persistDisk: true);
            _nextCustomerTimer = Mathf.Min(_nextCustomerTimer, 2.2f);
            RebuildIcedFishDisplay();
            GameFeelAudio.PlayCoinChime();

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"Delivered {count} fish to Kuzeyyaka Fishmonger! Customers will buy them for ~{retailVal} ₺ (+20% bonus)!"
                : $"{count} balık tezgaha dizildi! Müşteriler aldıkça ~{retailVal} ₺ (%20 kârlı) kasada birikecek!");
            RefreshUi();
        }

        private void InstantSellWholesale()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.invFishCount + OurWorld.Fishing.FishingProgress.CarriedCount <= 0) return;

            int count = d.invFishCount;
            int baseVal = 0;
            int tracked = FishingSimulationEconomy.GetCoolerFishCount();
            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++)
                baseVal += FishingSimulationEconomy.RemoveStock(i, d.fishSpeciesCounts[i]);
            if (count > tracked) baseVal += Mathf.Max(0, d.invFishTotalValue - baseVal);
            count = Mathf.Max(count, tracked);
            baseVal += OurWorld.Fishing.FishingProgress.HandOverAll(out int bagged);
            count += bagged;

            d.invFishCount = 0;
            d.invFishTotalValue = 0;
            d.fishTotalRevenue += baseVal;
            SaveManager.Instance.AddMoney(baseVal);
            NeighborhoodReputation.AddReputation(count * 4);
            GameFeelAudio.PlayMilestoneFanfare();

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"Sold {count} fish wholesale for +{baseVal} ₺!"
                : $"{count} balık toptan satıldı! (+{baseVal} ₺)");
            RefreshUi();
        }

        private void CollectPendingEarnings()
        {
            if (_pendingEarnings <= 0) return;
            int payout = _pendingEarnings;
            _pendingEarnings = 0;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null) d.fishTotalRevenue += payout;
            SaveShopStateToSave(persistDisk: false);

            SaveManager.Instance?.AddMoney(payout);
            NeighborhoodReputation.AddReputation(Mathf.Clamp(payout / 15, 5, 40));
            GameFeelAudio.PlayMilestoneFanfare();

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"Collected +{payout} ₺ from Kuzeyyaka Fishmonger register!"
                : $"Balıkçı kasasından +{payout} ₺ satış geliri toplandı!");
            RefreshUi();
        }

        // =====================================================================
        // 4. CLEAN TRANSPARENT FISHMONGER SHOP UI
        // =====================================================================
        private void OpenUi()
        {
            if (_isUiOpen) return;
            _isUiOpen = true;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.SetModalLock(this, true);
                mode.FootController?.SetMovementEnabled(false);
            }
            EnsureUiBuilt();
            RefreshUi();
            if (_canvas != null) _canvas.gameObject.SetActive(true);
            _modalRoot.SetActive(true);
            GameFeelAudio.PlayUiClick();
        }

        private void CloseUi()
        {
            if (!_isUiOpen) return;
            _isUiOpen = false;
            if (_modalRoot != null) _modalRoot.SetActive(false);
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.SetModalLock(this, false);
                mode.FootController?.SetMovementEnabled(true);
            }
        }

        private void EnsureUiBuilt()
        {
            if (_modalRoot != null) return;

            GameObject cGo = new GameObject("FishmongerShopCanvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 66;
            CanvasScaler cs = cGo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();

            _modalRoot = new GameObject("FishShopModal");
            _modalRoot.transform.SetParent(cGo.transform, false);
            RectTransform rt = _modalRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.24f, 0.16f);
            rt.anchorMax = new Vector2(0.76f, 0.84f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = _modalRoot.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.10f, 0.16f, 0.94f);
            Outline o = _modalRoot.AddComponent<Outline>();
            o.effectColor = new Color(0.24f, 0.72f, 0.88f, 0.70f);
            o.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup vlg = _modalRoot.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(34, 34, 26, 26);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            _titleText = MakeLabel(_modalRoot.transform, "KUZEYYAKA BALIKÇISI · REİS HASAN", 30, FontStyle.Bold, new Color(0.56f, 0.92f, 1f), 44f);
            _playerFishText = MakeLabel(_modalRoot.transform, "", 22, FontStyle.Bold, Color.white, 34f);
            _shopStockText  = MakeLabel(_modalRoot.transform, "", 21, FontStyle.Normal, new Color(0.80f, 0.92f, 0.98f), 32f);
            _pendingCashText = MakeLabel(_modalRoot.transform, "", 24, FontStyle.Bold, new Color(0.42f, 0.96f, 0.68f), 36f);
            _soldStatsText  = MakeLabel(_modalRoot.transform, "", 19, FontStyle.Normal, new Color(0.76f, 0.84f, 0.90f), 28f);

            _deliverConsignBtn = MakeBtn(_modalRoot.transform, "Tezgaha Ver — Müşterilere Satsın (+%20 Kâr)", new Color(0.12f, 0.56f, 0.68f), 68f, out _deliverConsignLbl, DeliverFishToCounter);
            _collectCashBtn    = MakeBtn(_modalRoot.transform, "Biriken Satış Gelirini Topla", new Color(0.16f, 0.64f, 0.42f), 64f, out _collectCashLbl, CollectPendingEarnings);
            _instantSellBtn    = MakeBtn(_modalRoot.transform, "Hemen Toptan Sat (Anında Nakit)", new Color(0.68f, 0.48f, 0.16f), 58f, out _instantSellLbl, InstantSellWholesale);
            MakeBtn(_modalRoot.transform, "Kapat", new Color(0.32f, 0.36f, 0.44f), 54f, out _, CloseUi);

            _modalRoot.SetActive(false);
        }

        private void RefreshUi()
        {
            if (_modalRoot == null) return;
            bool en = LocalizationService.IsEnglish;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int invCount = d != null ? d.invFishCount : 0;
            int invVal = d != null ? FishingSimulationEconomy.GetCoolerTotalValue() : 0;
            if (d != null && invCount > FishingSimulationEconomy.GetCoolerFishCount())
                invVal += Mathf.Max(0, d.invFishTotalValue - invVal);
            invCount += OurWorld.Fishing.FishingProgress.CarriedCount;
            invVal += OurWorld.Fishing.FishingProgress.CarriedValue();
            int retailEst = Mathf.RoundToInt(invVal * ConsignmentBonusMul);

            _titleText.text = en ? "KUZEYYAKA FISHMONGER · CAPTAIN HASAN" : "KUZEYYAKA BALIKÇISI · REİS HASAN";
            _playerFishText.text = en
                ? $"🐟 Your Caught Fish: {invCount}  (Base Value: {invVal} ₺)"
                : $"🐟 Tuttuğun Balıklar: {invCount} adet  (Toptan Değer: {invVal} ₺)";
            _shopStockText.text = en
                ? $"🧊 On Iced Counter for Customers: {_stockFishCount} fish  (Est. {_stockTotalRetailValue} ₺)"
                : $"🧊 Buzlu Tezgahta Satışta: {_stockFishCount} balık  (Tahmini {_stockTotalRetailValue} ₺)";
            _pendingCashText.text = en
                ? $"💰 Waiting in Register: {_pendingEarnings} ₺"
                : $"💰 Kasada Biriken Payın: {_pendingEarnings} ₺";
            _soldStatsText.text = en
                ? $"Customers served so far: {_totalSoldToCustomers} fish sold · Go fish at the pier to restock!"
                : $"Şimdiye kadar müşterilere satılan: {_totalSoldToCustomers} balık · Gölet iskelesinden tutup getirebilirsin!";

            _deliverConsignBtn.interactable = invCount > 0;
            _deliverConsignLbl.text = invCount > 0
                ? (en ? $"Stock Counter (+20% Retail · ~{retailEst} ₺)" : $"Tezgaha Ver — İnsanlara Satsın (~{retailEst} ₺ · +%20)")
                : (en ? "No Fish to Deliver (Catch at Lake Pier)" : "Teslim Edilecek Balık Yok (İskeleden Tut)");

            _collectCashBtn.interactable = _pendingEarnings > 0;
            _collectCashLbl.text = _pendingEarnings > 0
                ? (en ? $"Collect Register Earnings (+{_pendingEarnings} ₺)" : $"Kasada Biriken Geliri Topla (+{_pendingEarnings} ₺)")
                : (en ? "No Earnings Waiting Yet" : "Henüz Kasada Biriken Gelir Yok");

            _instantSellBtn.interactable = invCount > 0;
            _instantSellLbl.text = invCount > 0
                ? (en ? $"Instant Wholesale Sell (+{invVal} ₺)" : $"Beklemeden Toptan Sat (+{invVal} ₺)")
                : (en ? "Instant Wholesale Sell" : "Hemen Toptan Sat");
        }

        private static Text MakeLabel(Transform parent, string txt, int size, FontStyle style, Color col, float h)
        {
            GameObject go = new GameObject("Lbl");
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            Text t = go.AddComponent<Text>();
            t.font = OurWorldUiKit.DefaultFont;
            t.text = txt;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        private static Button MakeBtn(Transform parent, string txt, Color bgCol, float h, out Text lbl, Action onClick)
        {
            GameObject go = new GameObject("Btn");
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            Image bg = go.AddComponent<Image>();
            bg.color = bgCol;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject tGo = new GameObject("Txt");
            tGo.transform.SetParent(go.transform, false);
            RectTransform rt = tGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 4f);
            rt.offsetMax = new Vector2(-12f, -4f);
            lbl = tGo.AddComponent<Text>();
            lbl.font = OurWorldUiKit.DefaultFont;
            lbl.text = txt;
            lbl.fontSize = 21;
            lbl.fontStyle = FontStyle.Bold;
            lbl.color = Color.white;
            lbl.alignment = TextAnchor.MiddleCenter;
            return btn;
        }

        // =====================================================================
        // PRIMITIVE & PBR MATERIAL HELPERS
        // =====================================================================
        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!col) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void CreateSign(string text, Transform parent, Vector3 pos, Quaternion rot, float charSize, Color col)
        {
            GameObject go = new GameObject("FishSign");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 46;
            tm.characterSize = charSize;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = col;
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            Shader ls = Resources.Load<Shader>("AtlasLettering");
            if (ls != null && mr != null)
            {
                Material m = new Material(ls);
                m.mainTexture = tm.font.material.mainTexture;
                _mats.Add(m);
                mr.sharedMaterial = m;
            }
        }

        private Material MakeMat(Shader sh, string name, Color col, float smooth, string albName, string nrmName, Vector2 tile, float metal = 0f)
        {
            Material m = new Material(sh) { name = name };
            _mats.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (!string.IsNullOrEmpty(albName))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albName);
                if (alb != null && m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tile); }
            }
            if (!string.IsNullOrEmpty(nrmName) && m.HasProperty("_BumpMap"))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + nrmName);
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", tile); m.EnableKeyword("_NORMALMAP"); }
            }
            return m;
        }

        private Material MakeEmissive(Shader sh, string name, Color col, float intensity)
        {
            Material m = MakeMat(sh, name, col, 0.5f, null, null, Vector2.one);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", col * intensity); }
            return m;
        }

        private System.Collections.IEnumerator DeferredRelocateOverlappingTrees()
        {
            yield return null;
            yield return null;
            RelocateOverlappingTrees();
            yield return new WaitForSeconds(1.2f);
            RelocateOverlappingTrees();
        }

        private void RelocateOverlappingTrees()
        {
            if (_shopRoot == null) return;
            LODGroup[] lods = FindObjectsByType<LODGroup>(FindObjectsInactive.Include);
            for (int i = 0; i < lods.Length; i++)
            {
                LODGroup lg = lods[i];
                if (lg == null || lg.transform.IsChildOf(_shopRoot)) continue;
                Transform root = lg.transform;
                if (root.parent != null && (root.parent.name.StartsWith("PlantedTree_", StringComparison.Ordinal) || root.parent.name.Contains("Pine_") || root.parent.name.Contains("Tree_")))
                {
                    root = root.parent;
                }
                Vector3 local = _shopRoot.InverseTransformPoint(root.position);
                if (Mathf.Abs(local.x) < 4.3f && local.z > -3.4f && local.z < 3.5f)
                {
                    Vector3 moved = _shopRoot.TransformPoint(new Vector3(local.x < 0f ? -5.1f : 5.1f, 0f, -4.1f));
                    moved.y = root.position.y;
                    root.position = moved;
                }
            }
        }
    }
}
