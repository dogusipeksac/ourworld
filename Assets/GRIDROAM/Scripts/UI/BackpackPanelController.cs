using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship glassmorphic Backpack ("Sırt Çantam") overlay panel:
    /// - Opens via 1-tap HUD "Çanta" button or keyboard B / I (Esc to close)
    /// - Shows live Tokluk (Hunger), Enerji (Energy), and Can (Health) bars
    /// - Lists every bought Fruit Bag, grocery, snack, drink, vitamin, and fresh farm produce
    /// - 1-tap Eat / Drink triggers live 3D handheld consumption on the player character!
    /// </summary>
    public sealed class BackpackPanelController : MonoBehaviour
    {
        public static BackpackPanelController Instance { get; private set; }

        public bool IsOpen { get; private set; }

        private GameObject _rootObj;
        private Text _titleText;
        private Text _subtitleText;
        private Image _hungerFill;
        private Text _hungerValueText;
        private Image _energyFill;
        private Text _energyValueText;
        private Image _healthFill;
        private Text _healthValueText;
        private RectTransform _gridContent;
        private GameObject _emptyStateObj;
        private Text _emptyStateText;
        private Text _emptyShopLabel;
        private readonly List<GameObject> _rowObjects = new List<GameObject>(24);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            EnsureInstance();
        }

        public static BackpackPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_BackpackPanelController");
            return go.AddComponent<BackpackPanelController>();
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
            BuildUi();
            PlayerBackpackInventory inv = PlayerBackpackInventory.EnsureInstance();
            inv.OnInventoryChanged += HandleInventoryChanged;
            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnHungerChanged += HandleNeedsChanged;
                PlayerNeedsController.Instance.OnEnergyChanged += HandleNeedsChanged;
                PlayerNeedsController.Instance.OnHealthChanged += HandleHealthChanged;
            }
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
        }

        private void OnDisable()
        {
            if (IsOpen) Close();
        }

        private void OnDestroy()
        {
            if (IsOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            if (PlayerBackpackInventory.Instance != null)
            {
                PlayerBackpackInventory.Instance.OnInventoryChanged -= HandleInventoryChanged;
            }
            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.OnHungerChanged -= HandleNeedsChanged;
                PlayerNeedsController.Instance.OnEnergyChanged -= HandleNeedsChanged;
                PlayerNeedsController.Instance.OnHealthChanged -= HandleHealthChanged;
            }
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (IsOpen)
            {
                if (kb.escapeKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)
                {
                    Close();
                }
                return;
            }

            if (kb.bKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame)
            {
                if (CanOpenNow())
                {
                    Open();
                }
            }
        }

        private static bool CanOpenNow()
        {
            if (MainMenuController.IsMenuActive) return false;
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) return false;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked) return false;
            if (mode.CurrentMode == ControlMode.Tennis || mode.CurrentMode == ControlMode.ArenaSport) return false;
            if (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut) return false;
            return true;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else if (CanOpenNow()) Open();
        }

        public void Open()
        {
            if (_rootObj == null) BuildUi();
            if (_rootObj == null || IsOpen) return;

            IsOpen = true;
            _rootObj.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
            RefreshAll();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_rootObj != null) _rootObj.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void HandleInventoryChanged()
        {
            if (IsOpen) RefreshAll();
        }

        private void HandleNeedsChanged(float _, bool __)
        {
            if (IsOpen) RefreshNeedsBars();
        }

        private void HandleHealthChanged(float _, float __)
        {
            if (IsOpen) RefreshNeedsBars();
        }

        private void HandleLanguageChanged(string _)
        {
            if (IsOpen) RefreshAll();
        }

        private void BuildUi()
        {
            if (_rootObj != null) return;
            OurWorldUiKit.EnsureInitialized();
            Font font = OurWorldUiKit.DefaultFont;

            GameObject canvasGo = new GameObject("Canvas_BackpackOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 235;
            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);

            _rootObj = canvasGo;

            // Dimmed click-outside-to-close scrim
            GameObject scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image), typeof(Button));
            scrim.transform.SetParent(canvasGo.transform, false);
            RectTransform srt = (RectTransform)scrim.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrim.GetComponent<Image>().color = new Color(0.02f, 0.035f, 0.065f, 0.72f);
            scrim.GetComponent<Button>().onClick.AddListener(Close);

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(canvasGo.transform);

            // Main Glassmorphic Backpack Card 
            GameObject card = new GameObject("BackpackCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1240f, 780f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(crt, spread: 28f, offsetY: -12f, alpha: 0.62f);
            OurWorldUiKit.AddSoftTopGlow(crt, OurWorldUiKit.AccentGold, heightPx: 145f, alpha: 0.14f);
            OurWorldUiKit.AddHairlineBorder(crt, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            // Header Title + Subtitle + Close Button
            UiArt.IconAt(card.transform, OurWorldIconId.GenericBag, 92f, new Vector2(0f, 1f), new Vector2(26f, -14f));
            _titleText = CreateText("Title", card.transform, font, "Çantam", 34, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_titleText);
            SetAnchoredRect(_titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(132f, -66f), new Vector2(-100f, -20f));

            _subtitleText = CreateText("Subtitle", card.transform, font, string.Empty, 19, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            SetAnchoredRect(_subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(132f, -98f), new Vector2(-100f, -66f));

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton(
                "Btn_CloseBackpack", card.transform, OurWorldUiKit.IconClose, 50f, 22f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform closeRt = (RectTransform)closeBtn.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-26f, -26f);

            // Hunger, energy and health: an icon, a bar and the number
            RectTransform strip = UiArt.Box("NeedsStrip", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -190f), new Vector2(-28f, -116f));
            BuildNeedGauge(strip, OurWorldIconId.UiFood, 0, new Color(0.98f, 0.66f, 0.18f), out _hungerFill, out _hungerValueText);
            BuildNeedGauge(strip, OurWorldIconId.UiEnergy, 1, OurWorldUiKit.AccentTeal, out _energyFill, out _energyValueText);
            BuildNeedGauge(strip, OurWorldIconId.UiHealth, 2, new Color(0.94f, 0.28f, 0.32f), out _healthFill, out _healthValueText);

            // ScrollView Area for Backpack Item Cards
            GameObject scrollGo = new GameObject("ItemsScroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image));
            scrollGo.transform.SetParent(card.transform, false);
            SetAnchoredRect((RectTransform)scrollGo.transform, Vector2.zero, Vector2.one, new Vector2(26f, 24f), new Vector2(-26f, -204f));
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            RectTransform vRt = (RectTransform)viewport.transform;
            vRt.anchorMin = Vector2.zero;
            vRt.anchorMax = Vector2.one;
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            _gridContent = (RectTransform)content.transform;
            _gridContent.anchorMin = new Vector2(0f, 1f);
            _gridContent.anchorMax = new Vector2(1f, 1f);
            _gridContent.pivot = new Vector2(0.5f, 1f);
            _gridContent.anchoredPosition = Vector2.zero;
            _gridContent.sizeDelta = new Vector2(0f, 200f);

            UiArt.UseGrid(_gridContent, 4, 296f, 14f, 2f);

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vRt;
            sr.content = _gridContent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            sr.movementType = ScrollRect.MovementType.Clamped;

            // Empty state message
            _emptyStateObj = new GameObject("EmptyState", typeof(RectTransform));
            _emptyStateObj.transform.SetParent(scrollGo.transform, false);
            RectTransform ert = (RectTransform)_emptyStateObj.transform;
            ert.anchorMin = Vector2.zero;
            ert.anchorMax = Vector2.one;
            ert.offsetMin = new Vector2(40f, 40f);
            ert.offsetMax = new Vector2(-40f, -40f);
            UiArt.IconAt(ert, OurWorldIconId.GenericBag, 190f, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f));
            _emptyStateText = CreateText("EmptyText", _emptyStateObj.transform, font, "", 24, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            SetAnchoredRect(_emptyStateText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -78f), new Vector2(0f, -14f));
            Button shop = OurWorldUiKit.CreatePillButton("Btn_ShowShop", ert, string.Empty, 21, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _emptyShopLabel, () =>
            {
                Close();
                if (OurWorld.Jobs.JobManager.Instance != null)
                    PhonePanelController.Instance?.SetCustomWaypoint(OurWorld.Jobs.JobManager.Instance.GetJobBoardPosition(OurWorld.Jobs.JobType.PizzaDelivery), LocalizationService.IsEnglish ? "Market" : "Bakkal");
            });
            RectTransform shopRt = (RectTransform)shop.transform;
            shopRt.anchorMin = shopRt.anchorMax = shopRt.pivot = new Vector2(0.5f, 0.5f);
            shopRt.sizeDelta = new Vector2(330f, 58f); shopRt.anchoredPosition = new Vector2(0f, -116f);
            _emptyStateObj.SetActive(false);

            _rootObj.SetActive(false);
        }

        private static void BuildNeedGauge(Transform parent, OurWorldIconId icon, int slot, Color fillCol, out Image fillImg, out Text valueText)
        {
            RectTransform host = UiArt.Box(icon + "Gauge", parent, new Vector2(slot / 3f, 0f), new Vector2((slot + 1) / 3f, 1f), new Vector2(slot == 0 ? 0f : 7f, 0f), new Vector2(slot == 2 ? 0f : -7f, 0f));
            OurWorldUiKit.ApplyRounded(host.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg).raycastTarget = false;
            UiArt.IconAt(host, icon, 58f, new Vector2(0f, 0.5f), new Vector2(12f, 0f));
            valueText = UiArt.Label("Value", host, "100", 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleRight, new Vector2(1f, 0f), Vector2.one, new Vector2(-82f, 0f), new Vector2(-18f, 0f));
            fillImg = UiArt.AddProgress(host, 1f, fillCol, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(82f, -9f), new Vector2(-88f, 9f));
        }

        private static void SetGauge(Image fill, Text label, float value, Color color)
        {
            if (fill != null)
            {
                fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value / 100f), 1f);
                fill.enabled = value > 1f;
                fill.color = value < 28f ? OurWorldUiKit.AccentCoral : color;
            }
            if (label != null) label.text = Mathf.RoundToInt(value).ToString();
        }

        private void RefreshAll()
        {
            bool en = LocalizationService.IsEnglish;
            if (_titleText != null) _titleText.text = en ? "My Backpack" : "Çantam";
            if (_subtitleText != null) _subtitleText.text = en ? "Tap to eat or drink" : "Yemek ya da içmek için dokun";
            if (_emptyShopLabel != null) _emptyShopLabel.text = en ? "Show the Market" : "Bakkalı Göster";

            RefreshNeedsBars();
            RebuildItemRows(en);
        }

        private void RefreshNeedsBars()
        {
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            SetGauge(_hungerFill, _hungerValueText, needs != null ? needs.Hunger : 85f, new Color(0.98f, 0.68f, 0.18f));
            SetGauge(_energyFill, _energyValueText, needs != null ? needs.Energy : 80f, OurWorldUiKit.AccentTeal);
            SetGauge(_healthFill, _healthValueText, needs != null ? needs.Health : 100f, new Color(0.94f, 0.28f, 0.32f));
        }

        private void RebuildItemRows(bool en)
        {
            for (int i = 0; i < _rowObjects.Count; i++)
            {
                if (_rowObjects[i] != null) Destroy(_rowObjects[i]);
            }
            _rowObjects.Clear();

            if (_gridContent == null) return;
            List<BackpackDisplayItem> items = PlayerBackpackInventory.EnsureInstance().GetAllEntriesSnapshot();

            bool empty = items.Count == 0;
            if (_emptyStateObj != null)
            {
                _emptyStateObj.SetActive(empty);
                if (empty && _emptyStateText != null)
                {
                    _emptyStateText.text = en ? "Your backpack is empty" : "Çantan boş";
                }
            }
            if (empty) return;

            Font font = OurWorldUiKit.DefaultFont;
            for (int i = 0; i < items.Count; i++)
            {
                BackpackDisplayItem item = items[i];
                GameObject row = BuildItemCard(item, font, en);
                _rowObjects.Add(row);
            }
        }

        /// <summary>Picture of the item, how many there are, and what it restores as icons with numbers.</summary>
        private GameObject BuildItemCard(BackpackDisplayItem item, Font font, bool en)
        {
            bool isDrink = item.ConsumeKind == ConsumeAnimKind.DrinkWater || item.ConsumeKind == ConsumeAnimKind.DrinkHotCup;
            string capturedId = item.ItemId;
            GameObject card = UiArt.AddTile(_gridContent, new UiArt.Tile
            {
                Name = "BagItem_" + item.ItemId,
                Icon = OurWorldItemIcons.ResolveIconIdForText($"{item.ItemId} {item.NameTr} {item.NameEn}"),
                Accent = GetCategoryColor(item), Title = en ? item.NameEn : item.NameTr, TitleSize = 21, PictureHeight = 128f,
                Value = new UiArt.Chip("×" + item.Count),
                Status = item.IsFromFarm ? new UiArt.Chip(en ? "Farm" : "Çiftlik") : (UiArt.Chip?)null,
                Line = " ", Button = isDrink ? (en ? "Drink" : "İç") : (en ? "Eat" : "Ye"), ButtonColor = OurWorldUiKit.AccentGold,
                OnButton = () =>
                {
                    Close();
                    PlayerBackpackInventory.EnsureInstance().TryConsumeItem(capturedId, PlayerModeController.Instance);
                }
            });
            float x = 14f;
            void Gain(OurWorldIconId icon, float v)
            {
                if (v < 0.5f) return;
                RectTransform r = UiArt.Box("Gain", card.transform, Vector2.zero, Vector2.zero, new Vector2(x, 68f), new Vector2(x + 78f, 102f));
                UiArt.IconAt(r, icon, 32f, new Vector2(0f, 0.5f), Vector2.zero);
                UiArt.Label("Text", r, "+" + Mathf.RoundToInt(v), 18, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(36f, 0f), Vector2.zero);
                x += 82f;
            }
            Gain(OurWorldIconId.UiFood, item.HungerRestore);
            Gain(OurWorldIconId.UiEnergy, item.EnergyRestore);
            Gain(OurWorldIconId.UiHealth, item.HealthRestore);
            return card;
        }

        private static Color GetCategoryColor(BackpackDisplayItem item)
        {
            if (item.IsFromFarm) return new Color(0.94f, 0.42f, 0.54f);
            if (item.PropVisual == ShopPropVisual.MedicineBox) return new Color(0.24f, 0.86f, 0.56f);
            if (item.ConsumeKind == ConsumeAnimKind.DrinkWater || item.ConsumeKind == ConsumeAnimKind.DrinkHotCup)
                return OurWorldUiKit.AccentSky;
            if (item.PropVisual == ShopPropVisual.FreshFruit) return new Color(0.98f, 0.64f, 0.20f);
            return OurWorldUiKit.AccentGold;
        }

        private static Text CreateText(string name, Transform parent, Font font, string content, int size, FontStyle style, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.text = content;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void SetAnchoredRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }
    }
}
