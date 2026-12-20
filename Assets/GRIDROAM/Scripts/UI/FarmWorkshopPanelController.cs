using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Farm Workshop &amp; Orders overlay:
    /// - Left: 4 Machine tabs (Mandıra, Kazan, Değirmen &amp; Yağhane, Dokuma Tezgahı) with up to 4 multi-ingredient
    ///   artisan recipes each, Collect/Setup button, and Machine Level Upgrade (Lv.1 → Lv.3).
    /// - Right: Order Board with Streak Bonus (x1..x5 up to +40%) and Golden VIP Contracts (1.85x reward).
    /// </summary>
    public sealed class FarmWorkshopPanelController : MonoBehaviour
    {
        public enum Focus { Production, Orders }

        public static FarmWorkshopPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private const int MachineCount = 4;
        private const int MaxRecipeSlots = 4;

        private sealed class OrderUi
        {
            public Text Body;
            public Button Deliver;
            public Text DeliverLabel;
            public Button Skip;
            public Text SkipLabel;
            public Image Bg;
        }

        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private Font _font;
        private Text _titleText;
        private Text _moneyText;
        private Text _prodHeader;
        private Text _orderHeader;
        private Text _footer;

        private FarmMachineKind _selectedMachine = FarmMachineKind.Dairy;
        private readonly Button[] _machineTabBtns = new Button[MachineCount];
        private readonly Image[] _machineTabBgs = new Image[MachineCount];
        private readonly Text[] _machineTabLabels = new Text[MachineCount];

        private Text _machNameText;
        private Text _machStatusText;
        private readonly Button[] _recipeBtns = new Button[MaxRecipeSlots];
        private readonly Text[] _recipeLabels = new Text[MaxRecipeSlots];
        private readonly FarmItem[] _recipeOutputs = new FarmItem[MaxRecipeSlots];
        private Button _actionBtn;
        private Text _actionLabel;
        private Button _upgradeBtn;
        private Text _upgradeLabel;

        private readonly OrderUi[] _orders = new OrderUi[FarmOrderManager.SlotCount];
        private readonly List<FarmRecipe> _recipeBuffer = new List<FarmRecipe>();
        private float _tick;

        private static readonly Color CardBg = new Color(0.102f, 0.148f, 0.228f, 0.95f);
        private static readonly Color CardReady = new Color(0.095f, 0.36f, 0.34f, 0.98f);
        private static readonly Color CardVip = new Color(0.24f, 0.18f, 0.08f, 0.96f);
        private static readonly Color AccentTeal = new Color(0.14f, 0.74f, 0.66f, 1f);
        private static readonly Color AccentGold = new Color(0.98f, 0.78f, 0.28f, 1f);
        private static readonly Color TextLight = new Color(0.96f, 0.98f, 1f, 1f);
        private static readonly Color TextMuted = new Color(0.75f, 0.83f, 0.92f, 1f);

        private static bool IsEn => LocalizationService.IsEnglish;

        public static FarmWorkshopPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FarmWorkshopPanelController");
            return go.AddComponent<FarmWorkshopPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => FarmEconomyManager.OnFarmDataChanged += RefreshAll;

        private void OnDisable()
        {
            FarmEconomyManager.OnFarmDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null) PlayerModeController.Instance.SetModalLock(this, false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open(Focus focus = Focus.Production, FarmMachineKind? initialMachine = null)
        {
            if (_panelRoot == null) BuildUi();
            if (initialMachine.HasValue) _selectedMachine = initialMachine.Value;
            IsOpen = true;
            _panelRoot.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            FarmOrderManager.EnsureOrders();
            RefreshAll();
            SetFooter(focus == Focus.Orders
                ? (IsEn ? "Deliver orders in a streak for up to +40% bonus!" : "Siparişleri seri teslim et, +%40'a kadar ekstra prim kazan!")
                : (IsEn ? "Upgrade machines to Lv.3 for 1.75x speed, 5 queue slots & 25% bonus yield!" : "Makineleri Sv.3 yap: 1.75x hız, 5 sıra ve %25 bonus çift ürün!"));
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_panelRoot != null) _panelRoot.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void Update()
        {
            if (!IsOpen) return;
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 0.5f;
            FarmOrderManager.EnsureOrders();
            RefreshAll();
        }

        private void SetFooter(string msg)
        {
            if (_footer != null) _footer.text = msg ?? string.Empty;
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            _canvasObj = new GameObject("Canvas_OurWorld_FarmWorkshopPanel");
            _canvasObj.layer = LayerMask.NameToLayer("UI");
            _canvasObj.transform.SetParent(transform, false);
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 191;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            OurWorldUiKit.EnsureInitialized();
            _panelRoot = new GameObject("FarmWorkshopModalRoot", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _panelRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            GameObject card = CreateRect("Card", _panelRoot.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1280f, 820f), OurWorldUiKit.CardBg, OurWorldUiKit.CardSprite);
            ((RectTransform)card.transform).pivot = new Vector2(0.5f, 0.5f);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, AccentGold, heightPx: 140f, alpha: 0.12f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.34f));

            _titleText = CreateText("Title", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -22f), new Vector2(760f, 48f), 30, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);

            GameObject moneyPill = CreateRect("MoneyPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-98f, -24f), new Vector2(190f, 44f), new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.14f), OurWorldUiKit.PillSprite);
            OurWorldUiKit.AddHairlineBorder(moneyPill.transform, OurWorldUiKit.PillOutlineSprite, new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.36f));
            _moneyText = OurWorldUiKit.CreateStretchText("Money", moneyPill.transform, "₺ 0", 24, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton(
                "BtnClose", card.transform, OurWorldUiKit.IconClose,
                diameter: 46f, iconSize: 18f,
                bgColor: new Color(0.14f, 0.19f, 0.27f, 0.94f),
                iconColor: OurWorldUiKit.TextSecondary,
                borderColor: OurWorldUiKit.BorderSubtle,
                onClick: Close);
            RectTransform closeRt = (RectTransform)closeBtn.transform;
            closeRt.anchorMin = closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-32f, -22f);

            OurWorldUiKit.AddDividerLine(card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(36f, -86f), new Vector2(-36f, -84.5f));

            // --- LEFT: 4-MACHINE WORKSHOP ---
            _prodHeader = CreateText("ProdHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -98f), new Vector2(588f, 32f), 20, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);

            // 4 Machine selector tabs across top of left column
            for (int m = 0; m < MachineCount; m++)
            {
                FarmMachineKind mk = (FarmMachineKind)m;
                float tx = 36f + m * 149f;
                _machineTabBtns[m] = CreateButton($"Tab_{mk}", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(tx, -138f), new Vector2(141f, 66f), CardBg, "", 14, out _machineTabLabels[m]);
                _machineTabBgs[m] = _machineTabBtns[m].GetComponent<Image>();
                _machineTabBtns[m].onClick.AddListener(() =>
                {
                    _selectedMachine = mk;
                    GameFeelAudio.PlayUiClick();
                    RefreshAll();
                });
            }

            // Selected Machine detail box
            GameObject box = CreateRect("ActiveMachineBox", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -214f), new Vector2(588f, 520f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(box.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);

            _machNameText = CreateText("MachName", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -14f), new Vector2(552f, 34f), 23, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            _machStatusText = CreateText("MachStatus", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -50f), new Vector2(552f, 52f), 17, FontStyle.Normal, TextMuted, TextAnchor.UpperLeft);

            // 2x2 Recipe grid inside machine box
            for (int r = 0; r < MaxRecipeSlots; r++)
            {
                int idx = r;
                int col = r % 2;
                int row = r / 2;
                float rx = 18f + col * 280f;
                float ry = -112f - row * 142f;
                _recipeBtns[r] = CreateButton($"Recipe_{r}", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(rx, ry), new Vector2(272f, 132f), CardBg, "", 15, out _recipeLabels[r]);
                _recipeBtns[r].onClick.AddListener(() =>
                {
                    FarmProductionManager.TryStart(_recipeOutputs[idx], out string msg);
                    SetFooter(msg);
                });
            }

            // Bottom action bar: Setup/Collect + Upgrade Level
            _actionBtn = CreateButton("BtnAction", box.transform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(18f, 18f), new Vector2(272f, 92f), AccentTeal, "", 18, out _actionLabel);
            ((RectTransform)_actionBtn.transform).pivot = new Vector2(0f, 0f);
            _actionBtn.onClick.AddListener(() =>
            {
                string msg;
                if (!FarmProductionManager.IsOwned(_selectedMachine)) FarmProductionManager.TryBuyMachine(_selectedMachine, out msg);
                else FarmProductionManager.Collect(_selectedMachine, out msg);
                SetFooter(msg);
            });

            _upgradeBtn = CreateButton("BtnUpgrade", box.transform, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-18f, 18f), new Vector2(272f, 92f), new Color(0.76f, 0.54f, 0.14f, 1f), "", 16, out _upgradeLabel);
            ((RectTransform)_upgradeBtn.transform).pivot = new Vector2(1f, 0f);
            _upgradeBtn.onClick.AddListener(() =>
            {
                FarmProductionManager.TryUpgradeMachine(_selectedMachine, out string msg);
                SetFooter(msg);
            });

            // --- RIGHT: ORDER BOARD ---
            _orderHeader = CreateText("OrderHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(656f, -98f), new Vector2(588f, 32f), 20, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            for (int j = 0; j < _orders.Length; j++) _orders[j] = BuildOrderCard(card.transform, j, -138f - j * 200f);

            _footer = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 18f), new Vector2(-72f, 40f), 19, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footer.rectTransform.anchoredPosition = new Vector2(0f, 18f);

            _panelRoot.SetActive(false);
        }

        private OrderUi BuildOrderCard(Transform card, int slot, float y)
        {
            var ui = new OrderUi();
            GameObject box = CreateRect($"Order_{slot}", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(656f, y), new Vector2(588f, 188f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(box.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            ui.Bg = box.GetComponent<Image>();

            OurWorldItemIcons.AttachLeftIconBadge(box.transform, OurWorldItemIcons.Get(OurWorldIconId.FarmBasket), 64f, 14f,
                new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.36f));

            ui.Body = CreateText("Body", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(88f, -12f), new Vector2(326f, 164f), 17, FontStyle.Normal, TextLight, TextAnchor.UpperLeft);
            ui.Body.supportRichText = true;
            ui.Body.lineSpacing = 1.12f;

            ui.Deliver = CreateButton("Deliver", box.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -14f), new Vector2(156f, 98f), AccentTeal, "", 18, out ui.DeliverLabel);
            ui.Deliver.onClick.AddListener(() =>
            {
                FarmOrderManager.TryDeliver(slot, out string msg);
                SetFooter(msg);
            });

            ui.Skip = CreateButton("Skip", box.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -122f), new Vector2(156f, 52f), CardBg, "", 16, out ui.SkipLabel);
            ui.Skip.onClick.AddListener(() =>
            {
                FarmOrderManager.Skip(slot, out string msg);
                SetFooter(msg);
            });
            return ui;
        }

        private void RefreshAll()
        {
            if (_panelRoot == null || !_panelRoot.activeSelf) return;
            bool en = IsEn;
            SaveData d = FarmEconomyManager.Data;

            _titleText.text = en ? "FARM WORKSHOP & ORDERS" : "ÇİFTLİK ATÖLYESİ & SİPARİŞLER";
            _moneyText.text = $"₺ {(d != null ? d.money : 0)}";
            _prodHeader.text = en ? "1. ARTISAN MACHINES (4 STATIONS)" : "1. ZANAAT ATÖLYESİ (4 MAKİNE)";
            int streak = FarmOrderManager.CurrentStreak;
            _orderHeader.text = en
                ? $"2. ORDER BOARD  •  Streak x{streak} (+{streak * 8}%)"
                : $"2. SİPARİŞ PANOSU  •  Seri x{streak} (+%{streak * 8})";

            // Refresh 4 machine tabs
            for (int m = 0; m < MachineCount; m++)
            {
                FarmMachineKind mk = (FarmMachineKind)m;
                bool sel = mk == _selectedMachine;
                bool owned = FarmProductionManager.IsOwned(mk);
                int ready = FarmProductionManager.ReadyCount(mk);
                _machineTabBgs[m].color = sel ? CardReady : CardBg;
                string shortName = mk switch
                {
                    FarmMachineKind.Dairy => en ? "Dairy" : "Mandıra",
                    FarmMachineKind.Kettle => en ? "Kettle" : "Kazan",
                    FarmMachineKind.Mill => en ? "Mill" : "Değirmen",
                    _ => en ? "Loom" : "Tezgah"
                };
                string sub = !owned
                    ? $"{FarmProductionManager.MachineCost(mk)} ₺"
                    : (ready > 0 ? (en ? $"★ {ready} READY" : $"★ {ready} HAZIR") : $"Sv.{FarmProductionManager.GetMachineLevel(mk)}");
                _machineTabLabels[m].text = $"{shortName}\n{sub}";
            }

            RefreshSelectedMachine(d, en);

            List<FarmOrderSaveEntry> orders = d?.farmOrders;
            for (int j = 0; j < _orders.Length; j++)
            {
                FarmOrderSaveEntry o = orders != null && j < orders.Count ? orders[j] : null;
                RefreshOrder(_orders[j], o, en);
            }
        }

        private void RefreshSelectedMachine(SaveData d, bool en)
        {
            FarmMachineKind kind = _selectedMachine;
            bool owned = FarmProductionManager.IsOwned(kind);
            int lv = FarmProductionManager.GetMachineLevel(kind);
            int cap = FarmProductionManager.GetQueueCapacity(kind);
            int ready = FarmProductionManager.ReadyCount(kind);
            int queued = FarmProductionManager.JobsOf(kind).Count;
            float spd = FarmProductionManager.GetSpeedMultiplier(kind);

            _machNameText.text = FarmProductionManager.MachineName(kind, en) + (owned ? (en ? $"  (Lv.{lv} · {spd:0.##}x)" : $"  (Sv.{lv} · {spd:0.##}x)") : string.Empty);
            _machStatusText.text = FarmProductionManager.StatusLine(kind, en) +
                                   (owned ? (en ? $"\nQueue: {queued}/{cap}  •  Bonus yield: {Mathf.RoundToInt(FarmProductionManager.GetBonusYieldChance(kind) * 100)}%"
                                                : $"\nSıra: {queued}/{cap}  •  Çift ürün şansı: %{Mathf.RoundToInt(FarmProductionManager.GetBonusYieldChance(kind) * 100)}")
                                          : string.Empty);

            FarmProductionManager.RecipesFor(kind, _recipeBuffer);
            for (int r = 0; r < MaxRecipeSlots; r++)
            {
                bool has = r < _recipeBuffer.Count;
                _recipeBtns[r].gameObject.SetActive(has);
                if (!has) continue;

                FarmRecipe rec = _recipeBuffer[r];
                _recipeOutputs[r] = rec.Output;
                bool canCraft = owned && queued < cap && FarmProductionManager.CanCraftRecipe(d, rec);
                _recipeBtns[r].interactable = owned;
                _recipeBtns[r].GetComponent<Image>().color = canCraft ? CardReady : CardBg;
                _recipeLabels[r].color = owned ? TextLight : TextMuted;

                string in1 = $"{rec.InputCount} {FarmItems.Name(rec.Input, en)} ({FarmItems.Count(d, rec.Input)})";
                string in2 = rec.Input2Count > 0 ? $" + {rec.Input2Count} {FarmItems.Name(rec.Input2, en)} ({FarmItems.Count(d, rec.Input2)})" : "";
                string outQty = rec.OutputCount > 1 ? $" x{rec.OutputCount}" : "";
                float effSec = rec.Seconds / spd;
                int effPrice = FarmEconomyManager.GetEffectiveSellPrice(rec.Output);
                string hotTag = rec.Output == FarmEconomyManager.GetHotDemandItem() ? " 🔥" : "";

                _recipeLabels[r].text =
                    $"{FarmItems.Name(rec.Output, en).ToUpper()}{outQty}{hotTag}\n" +
                    $"{in1}{in2}\n" +
                    $"{FarmEconomyManager.FormatDuration(effSec, en)}  •  {effPrice} ₺";
            }

            if (!owned)
            {
                _actionLabel.text = en
                    ? $"SET UP\n{FarmProductionManager.MachineCost(kind)} ₺"
                    : $"KUR\n{FarmProductionManager.MachineCost(kind)} ₺";
                _actionBtn.interactable = true;
                _upgradeBtn.interactable = false;
                _upgradeLabel.text = en ? "UPGRADE\nSet up first" : "YÜKSELT\nÖnce kur";
            }
            else
            {
                _actionLabel.text = ready > 0
                    ? (en ? $"COLLECT\n{ready} ready!" : $"TOPLA\n{ready} hazır!")
                    : (en ? "COLLECT\nnothing yet" : "TOPLA\nhenüz yok");
                _actionBtn.interactable = ready > 0;

                int upCost = FarmProductionManager.GetUpgradeCost(kind);
                if (lv >= FarmProductionManager.MaxMachineLevel)
                {
                    _upgradeBtn.interactable = false;
                    _upgradeLabel.text = en ? "MAX LEVEL ✓\n1.75x · 25% bonus" : "MAKS. SEVİYE ✓\n1.75x · %25 bonus";
                }
                else
                {
                    _upgradeBtn.interactable = true;
                    _upgradeLabel.text = en
                        ? $"UPGRADE Lv.{lv + 1}\n{upCost} ₺\nFaster + Queue"
                        : $"SV.{lv + 1} YÜKSELT\n{upCost} ₺\nHız + Sıra + Bonus";
                }
            }
        }

        private void RefreshOrder(OrderUi ui, FarmOrderSaveEntry o, bool en)
        {
            bool active = FarmOrderManager.IsActive(o);
            ui.Deliver.gameObject.SetActive(active);
            ui.Skip.gameObject.SetActive(active);
            if (!active)
            {
                double wait = o != null ? FarmClock.SecondsUntil(o.readyAtUtc) : 0.0;
                ui.Bg.color = OurWorldUiKit.SurfaceBg;
                ui.Body.text = en
                    ? $"<b>Waiting for a new order…</b>\nArrives in {FarmEconomyManager.FormatDuration(wait, true)}"
                    : $"<b>Yeni sipariş bekleniyor…</b>\n{FarmEconomyManager.FormatDuration(wait, false)} sonra gelir";
                return;
            }

            bool can = FarmOrderManager.CanDeliver(o);
            ui.Bg.color = o.isVip ? CardVip : OurWorldUiKit.SurfaceBg;
            float mult = NeighborhoodReputation.GetJobRewardMultiplier() *
                         FarmEconomyManager.GetFarmPriceMultiplier() *
                         FarmOrderManager.GetStreakBonusMultiplier();
            int reward = Mathf.RoundToInt(o.reward * mult);
            string vipTag = o.isVip ? "<color=#FFD54F>★ VIP </color>" : "";
            ui.Body.text =
                $"{vipTag}<b>{FarmOrderManager.CustomerName(o.customerId, en)}</b>\n" +
                FarmOrderManager.ItemsLine(o, en) + "\n" +
                $"{(en ? "Due" : "Süre")}: {FarmEconomyManager.FormatDuration(FarmClock.SecondsUntil(o.readyAtUtc), en)}\n" +
                $"<color=#FAC747><b>+{reward} ₺</b></color>";
            ui.Deliver.interactable = can;
            ui.Deliver.GetComponent<Image>().color = can ? AccentTeal : CardBg;
            ui.DeliverLabel.text = en ? (can ? "DELIVER" : "MISSING\nITEMS") : (can ? "TESLİM ET" : "EKSİK\nÜRÜN");
            ui.SkipLabel.text = en ? "Skip" : "Geç";
        }

        private GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col, Sprite sprite = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            if (sprite != null) OurWorldUiKit.ApplyRounded(img, sprite, col);
            else img.color = col;
            return go;
        }

        private Text CreateText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color col, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Button CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color col, string labelText, int fontSize, out Text outText)
        {
            GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pos, size, col, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            Image bg = go.GetComponent<Image>();
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(btn, bg);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblObj.transform.SetParent(go.transform, false);
            RectTransform lrt = (RectTransform)lblObj.transform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(10f, 6f);
            lrt.offsetMax = new Vector2(-10f, -6f);
            Text txt = lblObj.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = TextLight;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.lineSpacing = 1.12f;
            txt.text = labelText;
            txt.raycastTarget = false;
            outText = txt;
            return btn;
        }
    }
}
