using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Farm workshop overlay (same look as <see cref="FarmPanelController"/>):
    /// - left: Mandıra and Salça & Reçel Kazanı — set up, start recipes (queue of 3), collect finished goods
    /// - right: three order-board slots — deliver a basket for a bonus, or skip it for a new one later
    /// Timers are wall-clock based, so everything keeps running while the game is closed.
    /// </summary>
    public sealed class FarmWorkshopPanelController : MonoBehaviour
    {
        public enum Focus { Production, Orders }

        public static FarmWorkshopPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private const int MachineCount = 2;

        private sealed class MachineUi
        {
            public FarmMachineKind Kind;
            public Text Name;
            public Text Status;
            public readonly Button[] RecipeBtns = new Button[2];
            public readonly Text[] RecipeLabels = new Text[2];
            public readonly FarmItem[] RecipeOutputs = new FarmItem[2];
            public Button ActionBtn;
            public Text ActionLabel;
        }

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
        private readonly MachineUi[] _machines = new MachineUi[MachineCount];
        private readonly OrderUi[] _orders = new OrderUi[FarmOrderManager.SlotCount];
        private readonly List<FarmRecipe> _recipeBuffer = new List<FarmRecipe>();
        private float _tick;

        private static readonly Color CardBg = new Color(0.102f, 0.148f, 0.228f, 0.95f);
        private static readonly Color CardReady = new Color(0.095f, 0.36f, 0.34f, 0.98f);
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

        public void Open(Focus focus = Focus.Production)
        {
            if (_panelRoot == null) BuildUi();
            IsOpen = true;
            _panelRoot.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            FarmOrderManager.EnsureOrders();
            RefreshAll();
            SetFooter(focus == Focus.Orders
                ? (IsEn ? "Fill orders for more than the market pays." : "Siparişleri doldur, pazardan daha fazla kazan.")
                : (IsEn ? "Machines and crops keep working while the game is closed." : "Makineler ve tarlalar oyun kapalıyken de çalışır."));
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

        // ------------------------------------------------------------------ build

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
                new Vector2(36f, -24f), new Vector2(760f, 52f), 32, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);

            GameObject moneyPill = CreateRect("MoneyPill", card.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-98f, -26f), new Vector2(190f, 44f), new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.14f), OurWorldUiKit.PillSprite);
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
            closeRt.anchoredPosition = new Vector2(-32f, -24f);

            OurWorldUiKit.AddDividerLine(card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(36f, -88f), new Vector2(-36f, -86.5f));

            // --- LEFT: PRODUCTION ---
            _prodHeader = CreateText("ProdHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -104f), new Vector2(588f, 36f), 22, FontStyle.Bold, AccentTeal, TextAnchor.MiddleLeft);
            for (int m = 0; m < MachineCount; m++) _machines[m] = BuildMachineBox(card.transform, (FarmMachineKind)m, -148f - m * 292f);

            // --- RIGHT: ORDERS ---
            _orderHeader = CreateText("OrderHeader", card.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(656f, -104f), new Vector2(588f, 36f), 22, FontStyle.Bold, AccentGold, TextAnchor.MiddleLeft);
            for (int j = 0; j < _orders.Length; j++) _orders[j] = BuildOrderCard(card.transform, j, -148f - j * 194f);

            _footer = CreateText("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 22f), new Vector2(-72f, 44f), 21, FontStyle.Bold, AccentGold, TextAnchor.MiddleCenter);
            _footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            _footer.rectTransform.anchoredPosition = new Vector2(0f, 22f);

            _panelRoot.SetActive(false);
        }

        private MachineUi BuildMachineBox(Transform card, FarmMachineKind kind, float y)
        {
            var ui = new MachineUi { Kind = kind };
            GameObject box = CreateRect($"Machine_{kind}", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, y), new Vector2(588f, 278f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(box.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);

            OurWorldIconId machIconId = kind == FarmMachineKind.Dairy ? OurWorldIconId.FarmDairy : OurWorldIconId.FarmJar;
            Image mBadge = OurWorldItemIcons.AttachLeftIconBadge(box.transform, OurWorldItemIcons.Get(machIconId), 68f, 16f,
                new Color(AccentTeal.r, AccentTeal.g, AccentTeal.b, 0.38f));
            RectTransform mBadgeRoot = (RectTransform)mBadge.transform.parent;
            mBadgeRoot.anchorMin = mBadgeRoot.anchorMax = new Vector2(0f, 1f);
            mBadgeRoot.pivot = new Vector2(0f, 1f);
            mBadgeRoot.anchoredPosition = new Vector2(16f, -16f);

            ui.Name = CreateText("Name", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(96f, -12f), new Vector2(472f, 36f), 24, FontStyle.Bold, TextLight, TextAnchor.MiddleLeft);
            ui.Status = CreateText("Status", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(96f, -50f), new Vector2(472f, 58f), 18, FontStyle.Normal, TextMuted, TextAnchor.UpperLeft);

            FarmProductionManager.RecipesFor(kind, _recipeBuffer);
            for (int r = 0; r < 2; r++)
            {
                int idx = r;
                ui.RecipeOutputs[r] = r < _recipeBuffer.Count ? _recipeBuffer[r].Output : FarmItem.Yogurt;
                ui.RecipeBtns[r] = CreateButton($"Recipe_{r}", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f + r * 188f, -118f), new Vector2(178f, 146f), CardBg, "", 15, out ui.RecipeLabels[r]);
                Sprite recSprite = OurWorldItemIcons.GetForText(FarmItems.Name(ui.RecipeOutputs[r], false));
                OurWorldItemIcons.AttachTopIcon(ui.RecipeBtns[r].transform, recSprite, new Vector2(42f, 42f), 6f);
                ui.RecipeLabels[r].rectTransform.offsetMax = new Vector2(-8f, -48f);
                ui.RecipeBtns[r].onClick.AddListener(() =>
                {
                    FarmProductionManager.TryStart(ui.RecipeOutputs[idx], out string msg);
                    SetFooter(msg);
                });
            }

            ui.ActionBtn = CreateButton("Action", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(392f, -118f), new Vector2(180f, 146f), AccentTeal, "", 18, out ui.ActionLabel);
            OurWorldItemIcons.AttachTopIcon(ui.ActionBtn.transform, OurWorldItemIcons.Get(machIconId), new Vector2(46f, 46f), 8f);
            ui.ActionLabel.rectTransform.offsetMax = new Vector2(-8f, -54f);
            ui.ActionBtn.onClick.AddListener(() =>
            {
                string msg;
                if (!FarmProductionManager.IsOwned(kind)) FarmProductionManager.TryBuyMachine(kind, out msg);
                else FarmProductionManager.Collect(kind, out msg);
                SetFooter(msg);
            });
            return ui;
        }

        private OrderUi BuildOrderCard(Transform card, int slot, float y)
        {
            var ui = new OrderUi();
            GameObject box = CreateRect($"Order_{slot}", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(656f, y), new Vector2(588f, 182f), OurWorldUiKit.SurfaceBg, OurWorldUiKit.SubCardSprite);
            OurWorldUiKit.AddHairlineBorder(box.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            ui.Bg = box.GetComponent<Image>();

            OurWorldItemIcons.AttachLeftIconBadge(box.transform, OurWorldItemIcons.Get(OurWorldIconId.FarmBasket), 68f, 14f,
                new Color(AccentGold.r, AccentGold.g, AccentGold.b, 0.36f));

            ui.Body = CreateText("Body", box.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(92f, -12f), new Vector2(320f, 158f), 18, FontStyle.Normal, TextLight, TextAnchor.UpperLeft);
            ui.Body.supportRichText = true;
            ui.Body.lineSpacing = 1.12f;

            ui.Deliver = CreateButton("Deliver", box.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -14f), new Vector2(156f, 96f), AccentTeal, "", 19, out ui.DeliverLabel);
            ui.Deliver.onClick.AddListener(() =>
            {
                FarmOrderManager.TryDeliver(slot, out string msg);
                SetFooter(msg);
            });

            ui.Skip = CreateButton("Skip", box.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -120f), new Vector2(156f, 48f), CardBg, "", 17, out ui.SkipLabel);
            ui.Skip.onClick.AddListener(() =>
            {
                FarmOrderManager.Skip(slot, out string msg);
                SetFooter(msg);
            });
            return ui;
        }

        // ------------------------------------------------------------------ refresh

        private void RefreshAll()
        {
            if (_panelRoot == null || !_panelRoot.activeSelf) return;
            bool en = IsEn;
            SaveData d = FarmEconomyManager.Data;

            _titleText.text = en ? "FARM WORKSHOP & ORDERS" : "ÇİFTLİK ATÖLYESİ & SİPARİŞLER";
            _moneyText.text = $"₺ {(d != null ? d.money : 0)}";
            _prodHeader.text = en ? "1. PRODUCTION" : "1. ÜRETİM";
            _orderHeader.text = en ? "2. ORDER BOARD" : "2. SİPARİŞ PANOSU";

            for (int m = 0; m < MachineCount; m++) RefreshMachine(_machines[m], d, en);

            List<FarmOrderSaveEntry> orders = d?.farmOrders;
            for (int j = 0; j < _orders.Length; j++)
            {
                FarmOrderSaveEntry o = orders != null && j < orders.Count ? orders[j] : null;
                RefreshOrder(_orders[j], o, en);
            }
        }

        private void RefreshMachine(MachineUi ui, SaveData d, bool en)
        {
            bool owned = FarmProductionManager.IsOwned(ui.Kind);
            int ready = FarmProductionManager.ReadyCount(ui.Kind);
            int queued = FarmProductionManager.JobsOf(ui.Kind).Count;

            ui.Name.text = FarmProductionManager.MachineName(ui.Kind, en);
            ui.Status.text = FarmProductionManager.StatusLine(ui.Kind, en) +
                             (owned ? (en ? $"\nQueue {queued}/{FarmProductionManager.QueueCapacity}" : $"\nSıra {queued}/{FarmProductionManager.QueueCapacity}") : string.Empty);

            for (int r = 0; r < 2; r++)
            {
                if (!FarmProductionManager.TryGetRecipe(ui.RecipeOutputs[r], out FarmRecipe rec)) continue;
                int have = FarmItems.Count(d, rec.Input);
                bool canStart = owned && have >= rec.InputCount && queued < FarmProductionManager.QueueCapacity;
                ui.RecipeBtns[r].interactable = owned;
                ui.RecipeBtns[r].GetComponent<Image>().color = canStart ? CardReady : CardBg;
                ui.RecipeLabels[r].color = owned ? TextLight : TextMuted;
                ui.RecipeLabels[r].text =
                    $"{FarmItems.Name(rec.Output, en).ToUpper()}\n" +
                    $"{rec.InputCount} {FarmItems.Name(rec.Input, en)} → 1\n" +
                    $"{FarmEconomyManager.FormatDuration(rec.Seconds, en)} • {FarmItems.SellPrice(rec.Output)} ₺\n" +
                    (en ? $"(have {have})" : $"(sende {have})");
            }

            if (!owned)
            {
                ui.ActionLabel.text = en
                    ? $"SET UP\n{FarmProductionManager.MachineCost(ui.Kind)} ₺"
                    : $"KUR\n{FarmProductionManager.MachineCost(ui.Kind)} ₺";
                ui.ActionBtn.interactable = true;
            }
            else
            {
                ui.ActionLabel.text = ready > 0
                    ? (en ? $"COLLECT\n{ready} ready" : $"TOPLA\n{ready} hazır")
                    : (en ? "COLLECT\nnothing yet" : "TOPLA\nhenüz yok");
                ui.ActionBtn.interactable = ready > 0;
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
            int reward = Mathf.RoundToInt(o.reward * NeighborhoodReputation.GetJobRewardMultiplier());
            ui.Body.text =
                $"<b>{FarmOrderManager.CustomerName(o.customerId, en)}</b>\n" +
                FarmOrderManager.ItemsLine(o, en) + "\n" +
                $"<color=#FAC747><b>+{reward} ₺</b></color>";
            ui.Deliver.interactable = can;
            ui.Deliver.GetComponent<Image>().color = can ? AccentTeal : CardBg;
            ui.DeliverLabel.text = en ? (can ? "DELIVER" : "MISSING\nITEMS") : (can ? "TESLİM ET" : "EKSİK\nÜRÜN");
            ui.SkipLabel.text = en ? "Skip" : "Geç";
        }

        // ------------------------------------------------------------------ ui helpers (same style as FarmPanelController)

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
            lrt.offsetMin = new Vector2(10f, 8f);
            lrt.offsetMax = new Vector2(-10f, -8f);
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
