using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Attached to every mall dining table chair so the Food Court Dining System knows
    /// exactly where the tabletop surface is for placing the player's ordered meal tray.
    /// </summary>
    public sealed class MallDiningTableAnchor : MonoBehaviour
    {
        public Transform TableTopPoint;
        public SeatInteractable Seat;
    }

    /// <summary>
    /// Full "Order Food -> Carry 3D Meal Tray -> Sit at Table & Eat" simulation for Atlas AVM's
    /// Top-Floor Panoramic Food Terrace (Floor 4) and Food Court (Floor 2).
    /// </summary>
    public sealed class MallFoodCourtDiningSystem : MonoBehaviour
    {
        public static MallFoodCourtDiningSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public sealed class MenuItem
        {
            public string NameTr;
            public string NameEn;
            public string DescTr;
            public string DescEn;
            public int Price;
            public float HungerRestore;
            public float EnergyRestore;
            public float HealthRestore;
            public int RepXp;
            public ShopPropVisual PropVisual = ShopPropVisual.MealTray;
        }

        private sealed class CounterMenu
        {
            public string Id;
            public string TitleTr;
            public string TitleEn;
            public Color Accent;
            public MenuItem[] Items;
        }

        private readonly Dictionary<string, CounterMenu> _menus = new Dictionary<string, CounterMenu>(StringComparer.Ordinal);

        // Active carried meal tray state
        private MenuItem _carriedMeal;
        private GameObject _carriedTrayVisual;
        private GameObject _activeTableTray;
        private Coroutine _eatRoutine;
        private bool _isMenuOpen;
        private bool _isEatingAtTable;

        // UI references
        private Canvas _canvas;
        private GraphicRaycaster _raycaster;

        private void SyncCanvasActive()
        {
            bool any = (_menuRoot != null && _menuRoot.activeSelf) ||
                       (_trayBannerRoot != null && _trayBannerRoot.activeSelf) ||
                       (_eatBarRoot != null && _eatBarRoot.activeSelf);
            if (_canvas != null) _canvas.enabled = any;
            if (_raycaster != null) _raycaster.enabled = any;
        }
        private GameObject _menuRoot;
        private Text _menuTitle;
        private Text _walletText;
        private Transform _menuListRoot;
        private GameObject _trayBannerRoot;
        private Text _trayBannerText;
        private GameObject _eatBarRoot;
        private Image _eatBarFill;
        private Text _eatBarText;

        public bool HasCarriedMeal => _carriedMeal != null;
        public bool IsEating => _isEatingAtTable;
        public string CarriedMealName => _carriedMeal == null ? string.Empty
            : (LocalizationService.IsEnglish ? _carriedMeal.NameEn : _carriedMeal.NameTr);

        public static MallFoodCourtDiningSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("MallFoodCourtDiningSystem");
            Instance = go.AddComponent<MallFoodCourtDiningSystem>();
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
            RegisterDefaultTopFloorMenus();
        }

        private void OnDestroy()
        {
            AbortForTeleport();
            if (Instance == this) Instance = null;
        }

        public void AbortForTeleport()
        {
            if (_isMenuOpen) CloseOrderMenu();
            if (_eatRoutine != null)
            {
                StopCoroutine(_eatRoutine);
                _eatRoutine = null;
            }
            if (_activeTableTray != null)
            {
                Destroy(_activeTableTray);
                _activeTableTray = null;
            }
            if (_isEatingAtTable)
            {
                _isEatingAtTable = false;
                if (_eatBarRoot != null) _eatBarRoot.SetActive(false);
                PlayerModeController mode = PlayerModeController.Instance;
                PlayerFootController foot = mode != null ? mode.FootController : null;
                if (foot != null)
                {
                    if (foot.Humanoid != null) foot.Humanoid.SetSitting(false, driving: false);
                    foot.SetSeatedState(false);
                    foot.SetMovementEnabled(true);
                }
                if (mode != null) mode.SetModalLock(this, false);
            }
            if (_carriedMeal != null || _carriedTrayVisual != null || (_trayBannerRoot != null && _trayBannerRoot.activeSelf))
            {
                ClearCarriedTray();
            }
            else
            {
                SyncCanvasActive();
            }
        }

        private void RegisterDefaultTopFloorMenus()
        {
            // 1. Boğaz Ocakbaşı & Kebap (Top Floor)
            _menus["mall_order_ocakbasi"] = new CounterMenu
            {
                Id = "mall_order_ocakbasi",
                TitleTr = "BOĞAZ OCAKBAŞI & KEBAP",
                TitleEn = "BOSPHORUS KEBAB GRILL",
                Accent = new Color(0.76f, 0.22f, 0.18f),
                Items = new[]
                {
                    new MenuItem { NameTr = "Adana Kebap & Köz Biber", NameEn = "Adana Kebab Platter", DescTr = "+65 Tokluk · +55 Enerji · +18 Can", DescEn = "+65 Hunger · +55 Energy · +18 Health", Price = 62, HungerRestore = 65f, EnergyRestore = 55f, HealthRestore = 18f, RepXp = 10 },
                    new MenuItem { NameTr = "Tereyağlı İskender & Ayran", NameEn = "Butter Iskender & Ayran", DescTr = "+72 Tokluk · +62 Enerji · +20 Can", DescEn = "+72 Hunger · +62 Energy · +20 Health", Price = 68, HungerRestore = 72f, EnergyRestore = 62f, HealthRestore = 20f, RepXp = 12 },
                    new MenuItem { NameTr = "Urfa Dürüm & Şalgam", NameEn = "Urfa Wrap & Turnip Juice", DescTr = "+48 Tokluk · +40 Enerji · +10 Can", DescEn = "+48 Hunger · +40 Energy · +10 Health", Price = 44, HungerRestore = 48f, EnergyRestore = 40f, HealthRestore = 10f, RepXp = 6 },
                    new MenuItem { NameTr = "Fıstıklı Künefe & Çay", NameEn = "Hot Pistachio Kunefe & Tea", DescTr = "+38 Tokluk · +50 Enerji · +12 Can", DescEn = "+38 Hunger · +50 Energy · +12 Health", Price = 42, HungerRestore = 38f, EnergyRestore = 50f, HealthRestore = 12f, RepXp = 8 }
                }
            };

            // 2. Usta Taş Fırın Pide & Pizza (Top Floor)
            _menus["mall_order_pide"] = new CounterMenu
            {
                Id = "mall_order_pide",
                TitleTr = "USTA TAŞ FIRIN · PİDE & PİZZA",
                TitleEn = "STONE OVEN PIDE & PIZZA",
                Accent = new Color(0.84f, 0.46f, 0.14f),
                Items = new[]
                {
                    new MenuItem { NameTr = "Kuşbaşılı Kaşarlı Pide", NameEn = "Diced Beef & Cheese Pide", DescTr = "+68 Tokluk · +54 Enerji · +15 Can", DescEn = "+68 Hunger · +54 Energy · +15 Health", Price = 56, HungerRestore = 68f, EnergyRestore = 54f, HealthRestore = 15f, RepXp = 9 },
                    new MenuItem { NameTr = "Çıtır Lahmacun Menü (2 Adet)", NameEn = "Crispy Lahmacun Set (x2)", DescTr = "+52 Tokluk · +44 Enerji · +12 Can", DescEn = "+52 Hunger · +44 Energy · +12 Health", Price = 40, HungerRestore = 52f, EnergyRestore = 44f, HealthRestore = 12f, RepXp = 6 },
                    new MenuItem { NameTr = "Karışık Sultan Pizza", NameEn = "Supreme Turkish Pizza", DescTr = "+64 Tokluk · +56 Enerji · +15 Can", DescEn = "+64 Hunger · +56 Energy · +15 Health", Price = 54, HungerRestore = 64f, EnergyRestore = 56f, HealthRestore = 15f, RepXp = 8 },
                    new MenuItem { NameTr = "Fırın Sütlaç & Limonata", NameEn = "Baked Rice Pudding & Lemonade", DescTr = "+32 Tokluk · +42 Enerji · +10 Can", DescEn = "+32 Hunger · +42 Energy · +10 Health", Price = 32, HungerRestore = 32f, EnergyRestore = 42f, HealthRestore = 10f, RepXp = 5 }
                }
            };

            // 3. Atlas Gurme Burger & Tavuk (Top Floor)
            _menus["mall_order_gurme_burger"] = new CounterMenu
            {
                Id = "mall_order_gurme_burger",
                TitleTr = "ATLAS GURME BURGER & TAVUK",
                TitleEn = "ATLAS GOURMET BURGER",
                Accent = new Color(0.16f, 0.46f, 0.44f),
                Items = new[]
                {
                    new MenuItem { NameTr = "Double Gurme Burger Menü", NameEn = "Double Gourmet Burger Meal", DescTr = "+66 Tokluk · +58 Enerji · +16 Can", DescEn = "+66 Hunger · +58 Energy · +16 Health", Price = 54, HungerRestore = 66f, EnergyRestore = 58f, HealthRestore = 16f, RepXp = 8 },
                    new MenuItem { NameTr = "Kekikli Tavuk Tava Menü", NameEn = "Herb Chicken Skillet Meal", DescTr = "+62 Tokluk · +56 Enerji · +16 Can", DescEn = "+62 Hunger · +56 Energy · +16 Health", Price = 52, HungerRestore = 62f, EnergyRestore = 56f, HealthRestore = 16f, RepXp = 8 },
                    new MenuItem { NameTr = "Çıtır Tavuk & Patates Kovası", NameEn = "Crispy Chicken & Fries Bucket", DescTr = "+50 Tokluk · +46 Enerji · +10 Can", DescEn = "+50 Hunger · +46 Energy · +10 Health", Price = 42, HungerRestore = 50f, EnergyRestore = 46f, HealthRestore = 10f, RepXp = 6 },
                    new MenuItem { NameTr = "Buzlu Limonata & Tatlı", NameEn = "Iced Lemonade & Dessert", DescTr = "+28 Tokluk · +40 Enerji · +8 Can", DescEn = "+28 Hunger · +40 Energy · +8 Health", Price = 26, HungerRestore = 28f, EnergyRestore = 40f, HealthRestore = 8f, RepXp = 4 }
                }
            };

            // 4. Ennjoy Teras Kafe & Kahvaltı (Top Floor)
            _menus["mall_order_ennjoy"] = new CounterMenu
            {
                Id = "mall_order_ennjoy",
                TitleTr = "SEYİR TERAS KAFE · MANZARA",
                TitleEn = "SEYİR ROOFTOP CAFE",
                Accent = new Color(0.80f, 0.62f, 0.24f),
                Items = new[]
                {
                    new MenuItem { NameTr = "Çamtepe Serpme Kahvaltı", NameEn = "Çamtepe Rooftop Brunch", DescTr = "+85 Tokluk · +80 Enerji · +25 Can", DescEn = "+85 Hunger · +80 Energy · +25 Health", Price = 68, HungerRestore = 85f, EnergyRestore = 80f, HealthRestore = 25f, RepXp = 16 },
                    new MenuItem { NameTr = "Teras Meyve & Waffle", NameEn = "Terrace Fruit & Waffle", DescTr = "+48 Tokluk · +55 Enerji · +12 Can", DescEn = "+48 Hunger · +55 Energy · +12 Health", Price = 44, HungerRestore = 48f, EnergyRestore = 55f, HealthRestore = 12f, RepXp = 8 },
                    new MenuItem { NameTr = "Teras Signature Latte", NameEn = "Rooftop Signature Latte", DescTr = "+18 Tokluk · +44 Enerji · +8 Can", DescEn = "+18 Hunger · +44 Energy · +8 Health", Price = 30, HungerRestore = 18f, EnergyRestore = 44f, HealthRestore = 8f, RepXp = 6, PropVisual = ShopPropVisual.TurkishCoffee },
                    new MenuItem { NameTr = "San Sebastian & Demli Çay", NameEn = "San Sebastian & Turkish Tea", DescTr = "+42 Tokluk · +50 Enerji · +10 Can", DescEn = "+42 Hunger · +50 Energy · +10 Health", Price = 42, HungerRestore = 42f, EnergyRestore = 50f, HealthRestore = 10f, RepXp = 8 }
                }
            };
        }

        public bool TryHandleInteract(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return false;
            string id = trig.InteractableId;

            // 1. Restaurant Order Counter
            if (_menus.TryGetValue(id, out CounterMenu menu))
            {
                if (_isEatingAtTable) return true;
                OpenOrderMenu(menu);
                return true;
            }

            // 2. Sitting at a dining table while carrying an ordered meal tray -> Sit down & Eat!
            if (_carriedMeal != null && !_isEatingAtTable && id.StartsWith("seat_", StringComparison.Ordinal))
            {
                MallDiningTableAnchor anchor = trig.GetComponent<MallDiningTableAnchor>();
                if (anchor != null)
                {
                    _eatRoutine = StartCoroutine(SitAndEatRoutine(anchor));
                    return true;
                }
            }

            return false;
        }

        private void OpenOrderMenu(CounterMenu menu)
        {
            if (_isMenuOpen) return;
            _isMenuOpen = true;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.SetModalLock(this, true);
                mode.FootController?.SetMovementEnabled(false);
            }

            EnsureUiBuilt();
            // Enable Canvas & GraphicRaycaster before building/activating rows so every Button/Graphic
            // registers with uGUI's GraphicRegistry immediately on first open.
            UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _menuRoot, true);
            bool en = LocalizationService.IsEnglish;
            _menuTitle.text = en ? menu.TitleEn : menu.TitleTr;
            int cash = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0;
            _walletText.text = en ? $"Wallet: {cash} ₺" : $"Cüzdan: {cash} ₺";

            for (int i = _menuListRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(_menuListRoot.GetChild(i).gameObject);
            }

            for (int i = 0; i < menu.Items.Length; i++)
            {
                MenuItem item = menu.Items[i];
                BuildMenuRow(_menuListRoot, item, menu.Accent, en);
            }
            OurWorldFontUpgrader.UpgradeHierarchy(_menuListRoot);

            GameFeelAudio.PlayUiClick();
        }

        private void CloseOrderMenu()
        {
            if (!_isMenuOpen) return;
            _isMenuOpen = false;
            if (_menuRoot != null) _menuRoot.SetActive(false);
            SyncCanvasActive();

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.SetModalLock(this, false);
                mode.FootController?.SetMovementEnabled(true);
            }
        }

        private void PlaceOrder(MenuItem item)
        {
            bool en = LocalizationService.IsEnglish;
            SaveManager sm = SaveManager.Instance;
            if (sm != null && !sm.TrySpend(item.Price))
            {
                GameFeelAudio.PlayUiClick();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Not enough cash! Need {item.Price} ₺."
                    : $"Yetersiz bakiye! {item.Price} ₺ gerekiyor.");
                return;
            }

            CloseOrderMenu();
            GiveCarriedTray(item);
            GameFeelAudio.PlayCoinChime();

            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"Order ready: {item.NameEn}! Walk to any food court table to sit down and eat."
                : $"Siparişin hazır: {item.NameTr}! Boş bir masaya gidip oturarak yiyebilirsin.");
        }

        private void GiveCarriedTray(MenuItem item)
        {
            ClearCarriedTray();
            _carriedMeal = item;

            PlayerFootController foot = PlayerModeController.Instance?.FootController;
            if (foot != null)
            {
                _carriedTrayVisual = ShopPropFactory.BuildProp(foot.transform, item.PropVisual, new Vector3(0.22f, 1.06f, 0.44f), 1.05f);
                if (_carriedTrayVisual != null)
                {
                    _carriedTrayVisual.name = "CarriedFoodCourtTray";
                    Collider[] cols = _carriedTrayVisual.GetComponentsInChildren<Collider>(true);
                    for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                }
            }

            EnsureUiBuilt();
            bool en = LocalizationService.IsEnglish;
            _trayBannerText.text = en
                ? $"🍽️ Carrying: {item.NameEn}  ·  Sit at any dining table to eat!"
                : $"🍽️ Elinde Tepsi: {item.NameTr}  ·  Yemek için bir masaya otur!";
            UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _trayBannerRoot, true);
        }

        private void ClearCarriedTray()
        {
            _carriedMeal = null;
            if (_carriedTrayVisual != null)
            {
                Destroy(_carriedTrayVisual);
                _carriedTrayVisual = null;
            }
            if (_trayBannerRoot != null) _trayBannerRoot.SetActive(false);
            SyncCanvasActive();
        }

        private IEnumerator SitAndEatRoutine(MallDiningTableAnchor anchor)
        {
            MenuItem meal = _carriedMeal;
            if (meal == null) yield break;

            _isEatingAtTable = true;
            if (_trayBannerRoot != null) _trayBannerRoot.SetActive(false);
            SyncCanvasActive();

            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            if (mode == null || foot == null)
            {
                _isEatingAtTable = false;
                yield break;
            }

            bool en = LocalizationService.IsEnglish;
            mode.SetModalLock(this, true);
            foot.SetMovementEnabled(false);

            // Sit player neatly in the dining chair facing the table
            Transform sitPt = anchor.Seat != null ? anchor.Seat.SitPoint : anchor.transform;
            Vector3 exitPos = foot.transform.position;
            Quaternion exitRot = foot.transform.rotation;

            foot.SetSeatedState(true);
            foot.TeleportTo(sitPt.position, sitPt.rotation);
            if (foot.Humanoid != null)
            {
                foot.Humanoid.SetSitting(true, driving: false);
                foot.Humanoid.SetSeatContact(sitPt.position.y - 0.48f, 1f);
            }

            // Place the 3D meal tray directly on top of the dining table!
            GameObject tableTray = _carriedTrayVisual;
            _carriedTrayVisual = null;
            _activeTableTray = tableTray;
            if (tableTray != null && anchor.TableTopPoint != null)
            {
                tableTray.transform.SetParent(anchor.TableTopPoint, false);
                tableTray.transform.localPosition = new Vector3(0f, 0.05f, 0.25f);
                tableTray.transform.localRotation = Quaternion.identity;
                tableTray.transform.localScale = Vector3.one * 1.15f;
            }

            EnsureUiBuilt();
            UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _eatBarRoot, true);
            _eatBarText.text = en ? $"🍽️ Enjoying {meal.NameEn}..." : $"🍽️ Afiyet olsun: {meal.NameTr} yeniyor...";
            GameFeelAudio.PlayUiClick();

            const float eatDuration = 4.0f;
            float elapsed = 0f;
            float nextSteam = 0.2f;
            while (elapsed < eatDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / eatDuration);
                if (_eatBarFill != null) _eatBarFill.fillAmount = u;

                if (elapsed >= nextSteam && tableTray != null)
                {
                    nextSteam += 0.75f;
                    GameFeelAudio.SpawnBurst(tableTray.transform.position + Vector3.up * 0.18f, new Color(1f, 0.94f, 0.80f), 4, 0.35f);
                }
                yield return null;
            }

            // Apply full meal restoration & reputation
            PlayerNeedsController.Instance?.ApplyMealRestore(meal.HungerRestore, meal.EnergyRestore, meal.HealthRestore);
            if (meal.RepXp > 0) NeighborhoodReputation.AddReputation(meal.RepXp);
            GameFeelAudio.PlayMilestoneFanfare();

            if (tableTray != null) Destroy(tableTray);
            _activeTableTray = null;
            _carriedMeal = null;
            if (_eatBarRoot != null) _eatBarRoot.SetActive(false);
            SyncCanvasActive();

            // Stand back up cleanly beside the table
            if (foot.Humanoid != null) foot.Humanoid.SetSitting(false, driving: false);
            foot.SetSeatedState(false);
            foot.TeleportTo(exitPos, exitRot);
            foot.SetMovementEnabled(true);
            mode.SetModalLock(this, false);

            mode.RaiseStatusMessage(en
                ? $"Delicious! {meal.NameEn} (+{Mathf.RoundToInt(meal.HungerRestore)} Hunger · +{Mathf.RoundToInt(meal.EnergyRestore)} Energy)"
                : $"Afiyet olsun! {meal.NameTr} (+{Mathf.RoundToInt(meal.HungerRestore)} Tokluk · +{Mathf.RoundToInt(meal.EnergyRestore)} Enerji)");

            _isEatingAtTable = false;
            _eatRoutine = null;
        }

        private void Update()
        {
            if (_isMenuOpen && UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseOrderMenu();
            }
        }

        // =====================================================================
        // CLEAN ORDER MENU + TRAY BANNER + EATING PROGRESS UI
        // =====================================================================
        private void EnsureUiBuilt()
        {
            if (_canvas != null) return;

            GameObject canvasGo = new GameObject("MallFoodCourtCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 64;

            CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            _raycaster = canvasGo.AddComponent<GraphicRaycaster>();

            // 1. Order Menu Modal
            _menuRoot = new GameObject("OrderMenuModal");
            _menuRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform mrt = _menuRoot.AddComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.22f, 0.14f);
            mrt.anchorMax = new Vector2(0.78f, 0.86f);
            mrt.offsetMin = Vector2.zero;
            mrt.offsetMax = Vector2.zero;

            Image mbg = _menuRoot.AddComponent<Image>();
            mbg.color = new Color(0.06f, 0.09f, 0.14f, 0.94f);
            Outline mout = _menuRoot.AddComponent<Outline>();
            mout.effectColor = new Color(0.86f, 0.68f, 0.30f, 0.65f);
            mout.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup vlg = _menuRoot.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(32, 32, 24, 24);
            vlg.spacing = 16f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Header row
            GameObject hdr = new GameObject("Header");
            hdr.transform.SetParent(_menuRoot.transform, false);
            LayoutElement hdrLe = hdr.AddComponent<LayoutElement>();
            hdrLe.preferredHeight = 56f;
            hdrLe.minHeight = 56f;
            HorizontalLayoutGroup hh = hdr.AddComponent<HorizontalLayoutGroup>();
            hh.spacing = 14f;
            hh.childControlWidth = true;
            hh.childControlHeight = true;
            hh.childForceExpandWidth = false;
            hh.childForceExpandHeight = true;

            GameObject titleGo = new GameObject("Title");
            titleGo.transform.SetParent(hdr.transform, false);
            LayoutElement tle = titleGo.AddComponent<LayoutElement>();
            tle.flexibleWidth = 1f;
            _menuTitle = titleGo.AddComponent<Text>();
            _menuTitle.font = OurWorldUiKit.DefaultFont;
            _menuTitle.fontSize = 30;
            _menuTitle.fontStyle = FontStyle.Bold;
            _menuTitle.color = new Color(0.98f, 0.86f, 0.46f);
            _menuTitle.alignment = TextAnchor.MiddleLeft;

            GameObject walGo = new GameObject("Wallet");
            walGo.transform.SetParent(hdr.transform, false);
            LayoutElement wle = walGo.AddComponent<LayoutElement>();
            wle.preferredWidth = 220f;
            _walletText = walGo.AddComponent<Text>();
            _walletText.font = OurWorldUiKit.DefaultFont;
            _walletText.fontSize = 22;
            _walletText.fontStyle = FontStyle.Bold;
            _walletText.color = new Color(0.45f, 0.96f, 0.72f);
            _walletText.alignment = TextAnchor.MiddleRight;

            GameObject closeGo = new GameObject("CloseBtn");
            closeGo.transform.SetParent(hdr.transform, false);
            LayoutElement cle = closeGo.AddComponent<LayoutElement>();
            cle.preferredWidth = 52f;
            Image cbg = closeGo.AddComponent<Image>();
            cbg.color = new Color(0.62f, 0.20f, 0.22f);
            Button cbtn = closeGo.AddComponent<Button>();
            cbtn.targetGraphic = cbg;
            cbtn.onClick.AddListener(CloseOrderMenu);
            Text ctxt = MakeText(closeGo.transform, "✕", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _ = ctxt;

            // Items list container
            GameObject listGo = new GameObject("ItemsList");
            listGo.transform.SetParent(_menuRoot.transform, false);
            LayoutElement listLe = listGo.AddComponent<LayoutElement>();
            listLe.flexibleHeight = 1f;
            VerticalLayoutGroup lvlg = listGo.AddComponent<VerticalLayoutGroup>();
            lvlg.spacing = 12f;
            lvlg.childControlWidth = true;
            lvlg.childControlHeight = true;
            lvlg.childForceExpandWidth = true;
            lvlg.childForceExpandHeight = false;
            _menuListRoot = listGo.transform;

            _menuRoot.SetActive(false);

            // 2. Top Tray Reminder Banner (while carrying ordered meal tray)
            _trayBannerRoot = new GameObject("TrayBanner");
            _trayBannerRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform trt = _trayBannerRoot.AddComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.26f, 0.88f);
            trt.anchorMax = new Vector2(0.74f, 0.945f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            Image tbg = _trayBannerRoot.AddComponent<Image>();
            tbg.color = new Color(0.08f, 0.18f, 0.16f, 0.90f);
            Outline tout = _trayBannerRoot.AddComponent<Outline>();
            tout.effectColor = new Color(0.96f, 0.78f, 0.32f, 0.75f);
            _trayBannerText = MakeText(_trayBannerRoot.transform, "", 22, FontStyle.Bold, new Color(1f, 0.94f, 0.76f), TextAnchor.MiddleCenter);
            _trayBannerRoot.SetActive(false);

            // 3. Eating Progress Bar (bottom-center while seated & eating)
            _eatBarRoot = new GameObject("EatingProgressBar");
            _eatBarRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform ert = _eatBarRoot.AddComponent<RectTransform>();
            ert.anchorMin = new Vector2(0.32f, 0.14f);
            ert.anchorMax = new Vector2(0.68f, 0.22f);
            ert.offsetMin = Vector2.zero;
            ert.offsetMax = Vector2.zero;
            Image ebg = _eatBarRoot.AddComponent<Image>();
            ebg.color = new Color(0.06f, 0.10f, 0.14f, 0.90f);

            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_eatBarRoot.transform, false);
            RectTransform frt = fillGo.AddComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.04f, 0.16f);
            frt.anchorMax = new Vector2(0.96f, 0.36f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _eatBarFill = fillGo.AddComponent<Image>();
            _eatBarFill.color = new Color(0.24f, 0.84f, 0.56f);
            _eatBarFill.type = Image.Type.Filled;
            _eatBarFill.fillMethod = Image.FillMethod.Horizontal;
            _eatBarFill.fillAmount = 0f;

            GameObject etxtGo = new GameObject("EatLabel");
            etxtGo.transform.SetParent(_eatBarRoot.transform, false);
            RectTransform etrt = etxtGo.AddComponent<RectTransform>();
            etrt.anchorMin = new Vector2(0.04f, 0.42f);
            etrt.anchorMax = new Vector2(0.96f, 0.92f);
            etrt.offsetMin = Vector2.zero;
            etrt.offsetMax = Vector2.zero;
            _eatBarText = etxtGo.AddComponent<Text>();
            _eatBarText.font = OurWorldUiKit.DefaultFont;
            _eatBarText.fontSize = 22;
            _eatBarText.fontStyle = FontStyle.Bold;
            _eatBarText.color = Color.white;
            _eatBarText.alignment = TextAnchor.MiddleCenter;

            OurWorldFontUpgrader.UpgradeHierarchy(canvasGo.transform);
            _eatBarRoot.SetActive(false);
            SyncCanvasActive();
        }

        private void BuildMenuRow(Transform parent, MenuItem item, Color accent, bool en)
        {
            GameObject row = new GameObject("Row_" + item.NameTr);
            row.transform.SetParent(parent, false);
            LayoutElement rle = row.AddComponent<LayoutElement>();
            rle.preferredHeight = 96f;

            Image rbg = row.AddComponent<Image>();
            rbg.color = new Color(0.11f, 0.15f, 0.22f, 0.94f);

            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 18, 12, 12);
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            // Left info block
            GameObject info = new GameObject("Info");
            info.transform.SetParent(row.transform, false);
            LayoutElement ile = info.AddComponent<LayoutElement>();
            ile.flexibleWidth = 1f;
            VerticalLayoutGroup ivlg = info.AddComponent<VerticalLayoutGroup>();
            ivlg.childForceExpandHeight = true;

            GameObject nGo = new GameObject("Name");
            nGo.transform.SetParent(info.transform, false);
            Text nt = nGo.AddComponent<Text>();
            nt.font = OurWorldUiKit.DefaultFont;
            nt.text = en ? item.NameEn : item.NameTr;
            nt.fontSize = 23;
            nt.fontStyle = FontStyle.Bold;
            nt.color = Color.white;
            nt.alignment = TextAnchor.MiddleLeft;

            GameObject dGo = new GameObject("Desc");
            dGo.transform.SetParent(info.transform, false);
            Text dt = dGo.AddComponent<Text>();
            dt.font = OurWorldUiKit.DefaultFont;
            dt.text = en ? item.DescEn : item.DescTr;
            dt.fontSize = 18;
            dt.color = new Color(0.76f, 0.86f, 0.92f);
            dt.alignment = TextAnchor.MiddleLeft;

            // Right Order Button
            GameObject btnGo = new GameObject("OrderBtn");
            btnGo.transform.SetParent(row.transform, false);
            LayoutElement ble = btnGo.AddComponent<LayoutElement>();
            ble.preferredWidth = 230f;
            Image bbg = btnGo.AddComponent<Image>();
            bbg.color = accent;
            Button btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = bbg;
            btn.onClick.AddListener(() => PlaceOrder(item));
            MakeText(btnGo.transform, en ? $"Order · {item.Price} ₺" : $"Sipariş Ver · {item.Price} ₺", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        }

        private static Text MakeText(Transform parent, string txt, int size, FontStyle style, Color col, TextAnchor align)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 4f);
            rt.offsetMax = new Vector2(-8f, -4f);
            Text t = go.AddComponent<Text>();
            t.font = OurWorldUiKit.DefaultFont;
            t.text = txt;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            return t;
        }
    }
}
