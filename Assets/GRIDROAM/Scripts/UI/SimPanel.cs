using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>Tabbed list panel shared by the garage, business, parking and farm screens: rows with actions, steppers, bars and graphs.</summary>
    public abstract class SimPanel : MonoBehaviour
    {
        public static SimPanel Current { get; private set; }
        public static bool AnyOpen => Current != null && Current.IsOpen;
        public static void CloseCurrent() { if (AnyOpen) Current.Close(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        protected static bool En => LocalizationService.IsEnglish;
        protected static string T(string tr, string en) => LocalizationService.IsEnglish ? en : tr;
        protected static readonly Color Blue = new Color(.16f, .42f, .6f);
        /// <summary>Stripe colour of the shop awning over the panel.</summary>
        protected virtual Color Awning => Teal;
        protected static Color Teal => OurWorldUiKit.AccentTeal;
        protected static Color Gold => OurWorldUiKit.AccentGold;
        protected static Color Red => OurWorldUiKit.AccentRed;

        private GameObject _root;
        private RectTransform _content, _card;
        private ScrollRect _scroll;
        private Text _title, _info, _message;
        private readonly List<Button> _tabs = new List<Button>();
        private readonly List<Text> _tabLabels = new List<Text>();
        private readonly List<Texture2D> _graphs = new List<Texture2D>();
        private bool _dirty;
        private float _refresh;

        public int Tab { get; private set; }
        public bool IsOpen => _root != null && _root.activeSelf;
        public string Message => _message != null ? _message.text : "";

        protected abstract string Title { get; }
        /// <summary>Picture next to the title, and on rows whose text names nothing better.</summary>
        protected virtual OurWorldIconId PanelIcon => OurWorldIconId.GarageWrench;
        protected virtual OurWorldIconId[] TabIcons => null;

        // Words the general resolver does not know; the first hit wins.
        private static readonly (string word, OurWorldIconId icon)[] Words =
        {
            ("simspecial_", OurWorldIconId.UiCrown), ("look_scoop", OurWorldIconId.CarSedan), /* or "coop" makes the bonnet a chicken */ ("turbo", OurWorldIconId.GarageTurbo), ("nitro", OurWorldIconId.GarageNitro), ("piston", OurWorldIconId.PartEngine), ("transmission", OurWorldIconId.PartGearbox), ("gearbox", OurWorldIconId.PartGearbox), ("şanzıman", OurWorldIconId.PartGearbox), ("clutch", OurWorldIconId.PartGearbox), ("debriyaj", OurWorldIconId.PartGearbox), ("different", OurWorldIconId.PartGearbox), ("diferansiyel", OurWorldIconId.PartGearbox), ("dişli", OurWorldIconId.PartGearbox), ("soğut", OurWorldIconId.PartRadiator), ("oil", OurWorldIconId.GarageFuel), ("yağ", OurWorldIconId.GarageFuel), ("brake", OurWorldIconId.PartBrake), ("fren", OurWorldIconId.PartBrake), ("tyre", OurWorldIconId.GarageRim), ("lastik", OurWorldIconId.GarageRim), ("wheel", OurWorldIconId.GarageRim),
            ("suspension", OurWorldIconId.GarageSuspension), ("battery", OurWorldIconId.PartBattery), ("akü", OurWorldIconId.PartBattery), ("electr", OurWorldIconId.PartBattery), ("exhaust", OurWorldIconId.PartExhaust), ("egzoz", OurWorldIconId.PartExhaust),
            ("engine", OurWorldIconId.PartEngine), ("motor", OurWorldIconId.PartEngine), ("intake", OurWorldIconId.GarageTurbo), ("supercharger", OurWorldIconId.GarageTurbo), ("kompresör", OurWorldIconId.GarageTurbo), ("water", OurWorldIconId.FarmSprinkler), ("su deposu", OurWorldIconId.FarmSprinkler), ("cool", OurWorldIconId.PartRadiator), ("radyat", OurWorldIconId.PartRadiator),
            ("paint", OurWorldIconId.UiPaint), ("boya", OurWorldIconId.UiPaint), ("vinyl", OurWorldIconId.UiPaint), ("wash", OurWorldIconId.UiBroom), ("clean", OurWorldIconId.UiBroom), ("temiz", OurWorldIconId.UiBroom), ("yıka", OurWorldIconId.UiBroom), ("body", OurWorldIconId.CarSedan), ("kaporta", OurWorldIconId.CarSedan), ("car_", OurWorldIconId.CarSedan), ("customer", OurWorldIconId.CarSedan),
            ("light", OurWorldIconId.GarageHeadlight), ("dyno", OurWorldIconId.UiStats), ("tuning", OurWorldIconId.GarageTurbo), ("supplier", OurWorldIconId.UiDelivery), ("order", OurWorldIconId.UiDelivery), ("event_", OurWorldIconId.RaceFlag), ("race", OurWorldIconId.RaceFlag),
            ("staff", OurWorldIconId.UiPeople), ("hire", OurWorldIconId.UiPeople), ("worker", OurWorldIconId.UiPeople), ("bank", OurWorldIconId.UiBank), ("rent", OurWorldIconId.UiCoins), ("price", OurWorldIconId.UiCoins), ("money", OurWorldIconId.UiCoins), ("cash", OurWorldIconId.UiCoins), ("loan", OurWorldIconId.UiBank),
            ("ach_", OurWorldIconId.TrophyStar), ("goal", OurWorldIconId.TrophyStar), ("level", OurWorldIconId.TrophyStar), ("seviye", OurWorldIconId.TrophyStar), ("test_", OurWorldIconId.UiTarget), ("lot_", OurWorldIconId.UiParking), ("valet", OurWorldIconId.UiParking), ("fine", OurWorldIconId.PoliceBadge), ("ticket", OurWorldIconId.PoliceBadge),
            ("fish", OurWorldIconId.UiFish), ("species", OurWorldIconId.UiFish), ("task", OurWorldIconId.UiCalendar), ("contract", OurWorldIconId.UiStory), ("field", OurWorldIconId.UiTractor), ("tarla", OurWorldIconId.UiTractor), ("machine", OurWorldIconId.UiTractor), ("plough", OurWorldIconId.UiTractor), ("egg", OurWorldIconId.FarmChicken), ("yumurta", OurWorldIconId.FarmChicken),
            ("feed", OurWorldIconId.ShopSeeds), ("yem", OurWorldIconId.ShopSeeds), ("buğday", OurWorldIconId.CropWheat), ("wheat", OurWorldIconId.CropWheat), ("hay", OurWorldIconId.ShopSeeds), ("silo", OurWorldIconId.BusinessShop), ("barn", OurWorldIconId.FarmCow), ("ahır", OurWorldIconId.FarmCow), ("coop", OurWorldIconId.FarmChicken), ("kümes", OurWorldIconId.FarmChicken), ("milk", OurWorldIconId.FarmDairy)
        };

        /// <summary>Picture of a row, from its id first and its title second.</summary>
        protected virtual OurWorldIconId? IconFor(string name, string title)
        {
            string id = name.ToLowerInvariant(), text = (title ?? "").Split('·')[0].ToLowerInvariant(); // "Silo · level 2" is a silo, not a trophy
            foreach ((string word, OurWorldIconId icon) in Words) if ((word == "lot_" ? id.StartsWith(word) : id.Contains(word)) || text.Contains(word)) return icon;
            OurWorldIconId r = OurWorldItemIcons.ResolveIconIdForText(text);
            return r != OurWorldIconId.GenericBag ? r : PanelIcon;
        }

        private static void IconStage(Transform row, OurWorldIconId icon, Color accent, float size)
        {
            RectTransform box = UiArt.Box("Stage", row, new Vector2(0, .5f), new Vector2(0, .5f), Vector2.zero, Vector2.zero);
            box.pivot = new Vector2(0, .5f); box.sizeDelta = new Vector2(size, size); box.anchoredPosition = new Vector2(8, 0);
            Color deep = Color.Lerp(accent, new Color(.03f, .11f, .19f), .62f); deep.a = 1f;
            OurWorldUiKit.ApplyRounded(box.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, deep).raycastTarget = false;
            UiArt.IconAt(box, icon, size * .92f, new Vector2(.5f, .5f), Vector2.zero);
        }

        protected virtual string Info => $"{Money:N0} ₺";
        protected abstract string[] TabNames { get; }
        protected abstract void Fill(int tab);
        protected virtual void OnShown() { }
        protected virtual void OnClosed() { }
        /// <summary>Seconds between automatic refreshes, 0 = only when something changed.</summary>
        protected virtual float LiveRefresh => 0f;
        /// <summary>Side panels leave the car or field visible on the right.</summary>
        protected virtual Vector4 Frame => new Vector4(.12f, .05f, .88f, .95f);

        protected static int Money => SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;

        protected static P Ensure<P>(ref P instance) where P : SimPanel
        {
            if (instance == null) { instance = new GameObject("OurWorld_" + typeof(P).Name).AddComponent<P>(); instance.Build(); instance._root.SetActive(false); }
            return instance;
        }

        public void Show(int tab = 0)
        {
            if (Current != null && Current != this) Current.Close();
            Current = this;
            _root.SetActive(true);
            _message.text = "";
            PlayerModeController.Instance?.SetModalLock(this, true);
            HookIap(true);
            OnShown();
            Select(tab);
        }

        public void Close()
        {
            if (!IsOpen) return;
            _root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            HookIap(false);
            OnClosed();
            GameFeelAudio.PlayUiClick();
        }

        protected virtual void OnDisable() { HookIap(false); if (_root != null) _root.SetActive(false); PlayerModeController.Instance?.SetModalLock(this, false); }
        protected void MarkDirty() => _dirty = true;

        private OurWorldIapManager _iapHooked;
        private void HookIap(bool on)
        {
            if (on)
            {
                OurWorldIapManager iap = OurWorldIapManager.Instance;
                if (iap == null || _iapHooked == iap) return;
                HookIap(false);
                _iapHooked = iap;
                iap.OnEntitlementsChanged += OnIapChanged;
                iap.OnProductsLoaded += OnIapChanged;
            }
            else if (_iapHooked != null)
            {
                _iapHooked.OnEntitlementsChanged -= OnIapChanged;
                _iapHooked.OnProductsLoaded -= OnIapChanged;
                _iapHooked = null;
            }
        }
        private void OnIapChanged() { if (IsOpen) MarkDirty(); }

        /// <summary>Renders the simulation's permanent real-money special booster card with 1-tap Store IAP purchase.</summary>
        protected void SimSpecialRow(string productId)
        {
            OurWorldIapProductSpec spec = OurWorldIapCatalog.Find(productId);
            if (spec == null) return;
            bool owned = OurWorldIapManager.IsOwned(productId);
            OurWorldIapManager iap = OurWorldIapManager.Instance;
            string price = iap != null ? iap.GetLocalizedPrice(productId) : (En ? spec.FallbackPriceEn : spec.FallbackPriceTr);
            string title = (owned ? "✓ " : "★ ") + (En ? spec.TitleEn : spec.TitleTr) + (owned ? T(" (Aktif)", " (Active)") : T(" · Özel", " · Pro"));
            string detail = En ? (string.IsNullOrEmpty(spec.DetailEn) ? spec.DescEn : spec.DetailEn) : (string.IsNullOrEmpty(spec.DetailTr) ? spec.DescTr : spec.DetailTr);
            Row("SimSpecial_" + productId.Substring(productId.LastIndexOf('.') + 1), title, detail, true, owned ? Teal : Gold,
                new Act("BuySimSpecial", owned ? T("Aktif", "Active") : price, owned ? Teal : Gold, () =>
                {
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    HookIap(true);
                    mgr.Buy(productId);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) Say(mgr.LastStatusMessage, false);
                }, !owned));
        }

        protected virtual void Update()
        {
            if (!IsOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Close(); return; }
            _refresh += Time.unscaledDeltaTime;
            if (LiveRefresh > 0f && _refresh >= LiveRefresh) _dirty = true;
            if (_dirty) Rebuild(true);
        }

        private void Build()
        {
            OurWorldUiKit.EnsureInitialized();
            var canvas = new GameObject("Canvas_" + GetType().Name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 202;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());
            _root = canvas;
            Vector4 f = Frame;
            if (f.z - f.x > .6f)
            {
                var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
                Stretch(scrim, canvas.transform, 0, 0, 0, 0);
                scrim.GetComponent<Image>().color = OurWorldUiKit.Scrim;
            }
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvas.transform);
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            _card = Stretch(card, safe, 0, 0, 0, 0);
            _card.anchorMin = new Vector2(f.x, f.y); _card.anchorMax = new Vector2(f.z, f.w);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.56f);
            OurWorldUiKit.AddAwning(card.transform, Awning);
            UiArt.IconAt(_card, PanelIcon, 82f, new Vector2(0, 1), new Vector2(24, -22));
            _title = Label(_card, "", 30, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(118, -70), new Vector2(-100, -22));
            OurWorldUiKit.UseDisplayFont(_title);
            _title.resizeTextForBestFit = true; _title.resizeTextMinSize = 18; _title.resizeTextMaxSize = 30;
            _info = Label(_card, "", 19, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(118, -102), new Vector2(-100, -68));
            _info.resizeTextForBestFit = true; _info.resizeTextMinSize = 12; _info.resizeTextMaxSize = 19;
            Button x = OurWorldUiKit.CreateCircularIconButton("Close", _card, OurWorldUiKit.IconClose, 58f, 24f, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, Close);
            var xr = (RectTransform)x.transform;
            xr.anchorMin = xr.anchorMax = xr.pivot = Vector2.one; xr.anchoredPosition = new Vector2(-22, -18);
            int n = TabNames.Length;
            for (int i = 0; i < n; i++)
            {
                int tab = i;
                Button b = OurWorldUiKit.CreatePillButton("Tab_" + i, _card, TabNames[i], 19, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, Color.clear, out Text l, () => { GameFeelAudio.PlayUiClick(); Select(tab); });
                l.resizeTextForBestFit = true; l.resizeTextMinSize = 11; l.resizeTextMaxSize = 19;
                if (TabIcons != null && i < TabIcons.Length) UiArt.AddTabIcon(b, l, TabIcons[i], 38f);
                var r = (RectTransform)b.transform;
                r.anchorMin = new Vector2(i / (float)n, 1); r.anchorMax = new Vector2((i + 1) / (float)n, 1);
                r.offsetMin = new Vector2(i == 0 ? 28 : 4, -170); r.offsetMax = new Vector2(i == n - 1 ? -28 : -4, -114);
                _tabs.Add(b); _tabLabels.Add(l);
            }
            FitTabs();
            ResponsiveTabletLayout.LayoutChanged += FitTabs;
            var view = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            Stretch(view, _card, 28, 58, -28, -184);
            view.GetComponent<Image>().color = new Color(0, 0, 0, .001f);
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _content = (RectTransform)content.transform;
            _content.SetParent(view.transform, false);
            _content.anchorMin = new Vector2(0, 1); _content.anchorMax = Vector2.one; _content.pivot = new Vector2(.5f, 1);
            _content.offsetMin = _content.offsetMax = Vector2.zero;
            var v = content.GetComponent<VerticalLayoutGroup>();
            v.spacing = 8; v.childForceExpandHeight = false; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandWidth = true;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll = view.GetComponent<ScrollRect>();
            _scroll.content = _content; _scroll.viewport = (RectTransform)view.transform; _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped; _scroll.scrollSensitivity = 32;
            _message = Label(_card, "", 20, FontStyle.Bold, Gold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0), new Vector2(28, 10), new Vector2(-28, 54));
            _message.resizeTextForBestFit = true; _message.resizeTextMinSize = 11; _message.resizeTextMaxSize = 20;
        }

        private void OnDestroy() => ResponsiveTabletLayout.LayoutChanged -= FitTabs;

        /// <summary>Six or more tabs in a narrow window: the picture gets smaller so the word next to it fits on one line.</summary>
        private void FitTabs()
        {
            if (TabIcons == null) return;
            int n = _tabs.Count;
            float card = (Frame.z - Frame.x) * ResponsiveTabletLayout.EffectiveSafeWidth;
            bool compact = card / n < 190f;
            const float side = 28f, gap = 8f;
            float width = (card - 2f * side - gap * (n - 1)) / n, size = compact ? 28f : 38f;
            for (int i = 0; i < n && i < TabIcons.Length; i++)
            {
                Text text = _tabLabels[i];
                RectTransform label = text.rectTransform, tab = (RectTransform)_tabs[i].transform;
                label.offsetMin = new Vector2(compact ? size + 8f : size + 14f, 2f); label.offsetMax = new Vector2(compact ? -5f : -10f, -2f);
                if (tab.Find("Icon") is RectTransform icon) { icon.sizeDelta = new Vector2(size, size); icon.anchoredPosition = new Vector2(compact ? 5f : 10f, 0f); }
                text.resizeTextForBestFit = !compact;
                text.horizontalOverflow = compact ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
                text.fontSize = 19;
                if (!compact)
                {
                    tab.offsetMin = new Vector2(i == 0 ? side : 4f, tab.offsetMin.y); tab.offsetMax = new Vector2(i == n - 1 ? -side : -4f, tab.offsetMax.y);
                    continue;
                }
                // Equal tabs (the outer ones used to lose the side margin), and the word shrinks instead of breaking.
                float left = side + i * (width + gap);
                tab.offsetMin = new Vector2(left - card * i / n, tab.offsetMin.y); tab.offsetMax = new Vector2(left + width - card * (i + 1) / n, tab.offsetMax.y);
                float need = text.preferredWidth, room = width - size - 13f;
                if (need > room) text.fontSize = Mathf.Max(12, Mathf.FloorToInt(19f * room / need));
            }
        }

        protected static RectTransform Stretch(GameObject go, Transform parent, float l, float b, float r, float t)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
            return rt;
        }

        protected static Text Label(Transform p, string s, int size, FontStyle style, Color c, TextAnchor a, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax)
        {
            Text t = OurWorldUiKit.CreateText("Text", p, s, size, style, c, a);
            RectTransform r = t.rectTransform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = omin; r.offsetMax = omax;
            t.supportRichText = true; t.raycastTarget = false;
            return t;
        }

        public void Select(int tab)
        {
            Tab = Mathf.Clamp(tab, 0, _tabs.Count - 1);
            _message.text = "";
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == Tab;
                _tabs[i].GetComponent<Image>().color = on ? Teal : OurWorldUiKit.SurfaceBg;
                _tabLabels[i].color = on ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
                _tabLabels[i].text = TabNames[i];
            }
            FitTabs();
            Rebuild(false);
        }

        protected void Say(string text, bool ok = true)
        {
            _message.text = UiArt.Clean(text);
            _message.color = ok ? Teal : OurWorldUiKit.AccentCoral;
            if (ok) GameFeelAudio.PlayUiClick();
            _dirty = true;
        }

        private void Rebuild(bool keepScroll)
        {
            _dirty = false; _refresh = 0f; _pair = null;
            float at = _content.anchoredPosition.y;
            for (int i = _content.childCount - 1; i >= 0; i--) { GameObject g = _content.GetChild(i).gameObject; g.transform.SetParent(null, false); Destroy(g); }
            foreach (Texture2D g in _graphs) Destroy(g);
            _graphs.Clear();
            _title.text = UiArt.Clean(Title); _info.text = UiArt.Clean(Info);
            Fill(Tab);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scroll.StopMovement();
            float max = Mathf.Max(0f, _content.rect.height - ((RectTransform)_scroll.transform).rect.height);
            _content.anchoredPosition = new Vector2(0, keepScroll ? Mathf.Clamp(at, 0f, max) : 0f);
        }

        // --- Rows ----------------------------------------------------------------------------------------------------

        protected readonly struct Act
        {
            public readonly string Name, Text; public readonly Color Bg; public readonly bool On; public readonly Action Go;
            public Act(string name, string text, Color bg, Action go, bool on = true) { Name = name; Text = text; Bg = bg; Go = go; On = on; }
        }

        private Transform _pair;
        private float _pairHeight;
        private bool Wide => Frame.z - Frame.x > .6f;

        /// <summary>Two short entries share a line on wide panels, so the list reads as cards and not as a table.</summary>
        private Transform Slot(float height)
        {
            if (_pair != null && Mathf.Approximately(_pairHeight, height)) { Transform p = _pair; _pair = null; return p; }
            var line = new GameObject("Line", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            line.transform.SetParent(_content, false);
            line.GetComponent<LayoutElement>().preferredHeight = height;
            var h = line.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12; h.childControlWidth = h.childControlHeight = h.childForceExpandWidth = h.childForceExpandHeight = true;
            _pair = line.transform; _pairHeight = height;
            return _pair;
        }

        private GameObject Item(string name, float height, Color? bg = null, bool pair = false)
        {
            if (!pair || !Wide) _pair = null;
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(pair && Wide ? Slot(height) : _content, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            go.GetComponent<LayoutElement>().preferredWidth = 10; go.GetComponent<LayoutElement>().flexibleWidth = 1;
            if (bg.HasValue) OurWorldUiKit.ApplyRounded(go.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, bg.Value).raycastTarget = false;
            return go;
        }

        protected void Header(string text) => Label(Item("Header", 42).transform, UiArt.Clean(text), 21, FontStyle.Bold, Teal, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(8, 4), Vector2.zero);

        protected void Paragraph(string text, float height = 52) => Label(Item("Text", height).transform, UiArt.Clean(text), 18, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));

        private float Buttons(Transform row, Act[] acts, float width)
        {
            float right = 16;
            for (int i = acts.Length - 1; i >= 0; i--)
            {
                Act a = acts[i];
                bool light = a.Bg == Teal || a.Bg == Gold;
                Button b = OurWorldUiKit.CreatePillButton(a.Name, row, UiArt.Clean(a.Text), 18, a.On ? a.Bg : OurWorldUiKit.SurfaceSoft, a.On ? light ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary : OurWorldUiKit.TextMuted, Color.clear, out Text l, () => a.Go?.Invoke());
                l.resizeTextForBestFit = true; l.resizeTextMinSize = 11; l.resizeTextMaxSize = 18;
                b.interactable = a.On;
                var r = (RectTransform)b.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, .5f); r.anchoredPosition = new Vector2(-right, 0); r.sizeDelta = new Vector2(width, 50);
                right += width + 8;
            }
            return right;
        }

        protected void Row(string name, string title, string detail, bool active, Color? swatch, params Act[] acts)
        {
            Transform go = Item(name, 96, active ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceBg, acts.Length < 2 && !name.StartsWith("SimSpecial_")).transform;
            float left = 104;
            OurWorldIconId? icon = IconFor(name, title);
            if (icon.HasValue) IconStage(go, icon.Value, swatch ?? Teal, 80);
            else left = 24;
            if (!icon.HasValue && swatch.HasValue)
            {
                var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                var dr = (RectTransform)dot.transform;
                dr.SetParent(go, false);
                dr.anchorMin = dr.anchorMax = dr.pivot = new Vector2(0, .5f); dr.anchoredPosition = new Vector2(20, 0); dr.sizeDelta = new Vector2(22, 22);
                OurWorldUiKit.ApplyRounded(dot.GetComponent<Image>(), OurWorldUiKit.CircleSprite, swatch.Value).raycastTarget = false;
                left = 58;
            }
            float right = Buttons(go, acts, acts.Length > 2 ? 118 : 158);
            Text t = Label(go, UiArt.Clean(title), 21, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, .5f), Vector2.one, new Vector2(left, 2), new Vector2(-right, -5));
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = 21;
            Text d = Label(go, UiArt.Clean(detail), 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, .5f), new Vector2(left, 6), new Vector2(-right, 1));
            d.resizeTextForBestFit = true; d.resizeTextMinSize = 12; d.resizeTextMaxSize = 17;
        }

        protected static Color Health(float v) => v > .66f ? Teal : v > .33f ? Gold : OurWorldUiKit.AccentCoral;

        /// <summary>Label, a 0..1 bar and optional actions.</summary>
        protected void Bar(string name, string title, float value, string text, Color color, params Act[] acts)
        {
            Transform go = Item(name, 66, OurWorldUiKit.SurfaceBg, acts.Length < 2).transform;
            OurWorldIconId? icon = IconFor(name, title);
            if (icon.HasValue) IconStage(go, icon.Value, color, 54);
            float right = Buttons(go, acts, 138);
            Text bt = Label(go, UiArt.Clean(title), 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(.37f, 1), new Vector2(icon.HasValue ? 72 : 20, 0), Vector2.zero);
            bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 12; bt.resizeTextMaxSize = 19;
            var track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            var tr = (RectTransform)track.transform; tr.SetParent(go, false);
            tr.anchorMin = new Vector2(.385f, .5f); tr.anchorMax = new Vector2(1, .5f); tr.offsetMin = new Vector2(0, -7); tr.offsetMax = new Vector2(-right - 96, 7);
            OurWorldUiKit.ApplyRounded(track.GetComponent<Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.SurfaceSoft); track.GetComponent<Image>().raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var fr = (RectTransform)fill.transform; fr.SetParent(tr, false);
            fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01(value), 1); fr.offsetMin = fr.offsetMax = Vector2.zero;
            OurWorldUiKit.ApplyRounded(fill.GetComponent<Image>(), OurWorldUiKit.PillSprite, color).enabled = value > .01f; fill.GetComponent<Image>().raycastTarget = false;
            Text vt = Label(go, text, 18, FontStyle.Bold, color, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-right - 92, 0), new Vector2(-right, 0));
            vt.resizeTextForBestFit = true; vt.resizeTextMinSize = 12; vt.resizeTextMaxSize = 18;
        }

        /// <summary>A setting with minus and plus buttons.</summary>
        protected void Stepper(string name, string title, string detail, string value, Action<int> change, bool on = true)
        {
            Transform go = Item(name, 74, OurWorldUiKit.SurfaceBg).transform;
            OurWorldIconId? icon = IconFor(name, title);
            float left = icon.HasValue ? 84 : 20;
            if (icon.HasValue) IconStage(go, icon.Value, Gold, 62);
            Buttons(go, new[] { new Act(name + "_Minus", "−", Blue, () => change(-1), on), new Act(name + "_Plus", "+", Blue, () => change(1), on) }, 62);
            Label(go, value, 20, FontStyle.Bold, on ? Gold : OurWorldUiKit.TextMuted, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-330, 0), new Vector2(-170, 0));
            Label(go, UiArt.Clean(title), 19, FontStyle.Bold, on ? OurWorldUiKit.TextPrimary : OurWorldUiKit.TextMuted, TextAnchor.LowerLeft, new Vector2(0, .5f), Vector2.one, new Vector2(left, 0), new Vector2(-335, -3));
            Text d = Label(go, UiArt.Clean(detail), 16, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, .5f), new Vector2(left, 3), new Vector2(-335, 0));
            d.resizeTextForBestFit = true; d.resizeTextMinSize = 11; d.resizeTextMaxSize = 16;
        }

        /// <summary>Line graph; every series is sampled over 0..1.</summary>
        protected void Graph(string name, string legend, float maxY, params (Color color, Func<float, float> f)[] series)
        {
            const int w = 512, h = 160;
            Transform go = Item(name, 236, OurWorldUiKit.SurfaceBg).transform;
            Label(go, legend, 15, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(20, -34), new Vector2(-20, -4));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = (i / w) % 32 == 0 || (i % w) % 64 == 0 ? new Color32(255, 255, 255, 22) : new Color32(0, 0, 0, 60);
            foreach ((Color color, Func<float, float> f) in series)
            {
                int last = -1; Color32 c = color;
                for (int x = 0; x < w; x++)
                {
                    int y = Mathf.Clamp(Mathf.RoundToInt(f(x / (w - 1f)) / maxY * (h - 4)) + 1, 1, h - 2);
                    for (int k = Mathf.Min(y, last < 0 ? y : last); k <= Mathf.Max(y, last < 0 ? y : last); k++) { px[k * w + x] = c; px[(k + 1) * w + x] = c; }
                    last = y;
                }
            }
            tex.SetPixels32(px); tex.Apply();
            _graphs.Add(tex);
            var img = new GameObject("Plot", typeof(RectTransform), typeof(RawImage));
            Stretch(img, go, 20, 12, -20, -38);
            img.GetComponent<RawImage>().texture = tex; img.GetComponent<RawImage>().raycastTarget = false;
        }
    }
}
