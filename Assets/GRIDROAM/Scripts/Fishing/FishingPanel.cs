using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Fishing
{
    /// <summary>Tackle, bait, fish bag, encyclopedia and challenges. Opens on the water and from the fish market.</summary>
    public sealed class FishingPanel : MonoBehaviour
    {
        public enum Tab { Tackle, Bait, Bag, Species, Goals }

        private static FishingPanel _instance;
        public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;
        public static Tab Current => _instance != null ? _instance._tab : Tab.Tackle;

        private GameObject _root;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _title, _info, _message;
        private readonly List<Button> _tabs = new List<Button>();
        private readonly List<Text> _tabLabels = new List<Text>();
        private Tab _tab;
        private bool _sellArmed;

        private static bool En => LocalizationService.IsEnglish;
        private static readonly string[] SlotTr = { "Kamış", "Makara", "Misina", "Kanca", "Şamandıra", "Ağırlık", "Fırdöndü", "Kepçe", "Sandalye", "Yem kutusu", "Balık çantası" };
        private static readonly string[] SlotEn = { "Rod", "Reel", "Line", "Hook", "Float", "Sinker", "Swivel", "Landing net", "Chair", "Bait box", "Fish bag" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static void Open(Tab tab = Tab.Tackle)
        {
            if (_instance == null) { _instance = new GameObject("OurWorld_FishingPanel").AddComponent<FishingPanel>(); _instance.Build(); }
            _instance._root.SetActive(true);
            _instance._message.text = string.Empty;
            PlayerModeController.Instance?.SetModalLock(_instance, true);
            FishingProgress.EnsureChallenges();
            _instance.Select(tab);
        }

        public static void Close()
        {
            if (!IsOpen) return;
            _instance._root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(_instance, false);
            GameFeelAudio.PlayUiClick();
        }

        private void OnEnable()
        {
            FishingProgress.Changed += OnChanged;
            if (OurWorldIapManager.Instance != null) OurWorldIapManager.Instance.OnEntitlementsChanged += OnChanged;
        }
        private void OnDisable()
        {
            FishingProgress.Changed -= OnChanged;
            if (OurWorldIapManager.Instance != null) OurWorldIapManager.Instance.OnEntitlementsChanged -= OnChanged;
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void OnChanged() { if (IsOpen) _dirty = true; }
        private bool _dirty;

        private void Update()
        {
            if (!IsOpen || !_dirty) return;
            _dirty = false;
            Rebuild(true);
        }

        private void Build()
        {
            OurWorldUiKit.EnsureInitialized();
            var canvas = new GameObject("Canvas_FishingPanel", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 201;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());
            _root = canvas;
            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            Stretch(scrim, canvas.transform, 0, 0, 0, 0);
            scrim.GetComponent<Image>().color = new Color(.02f, .035f, .05f, .72f);
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvas.transform);
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            RectTransform c = Stretch(card, safe, 0, 0, 0, 0);
            c.anchorMin = new Vector2(.14f, .06f); c.anchorMax = new Vector2(.86f, .94f);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            _title = Label(c, "", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -74), new Vector2(-100, -20));
            _info = Label(c, "", 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(34, -104), new Vector2(-100, -72));
            Button x = OurWorldUiKit.CreateCircularIconButton("Close", c, OurWorldUiKit.IconClose, 58f, 24f, OurWorldUiKit.SurfaceBg, Color.white, OurWorldUiKit.BorderSubtle, Close);
            var xr = (RectTransform)x.transform;
            xr.anchorMin = xr.anchorMax = xr.pivot = Vector2.one; xr.anchoredPosition = new Vector2(-22, -20);

            string[] names = En ? new[] { "Tackle", "Bait", "Fish Bag", "Species", "Goals" } : new[] { "Takım", "Yem", "Balık Çantası", "Türler", "Hedefler" };
            for (int i = 0; i < names.Length; i++)
            {
                Tab tab = (Tab)i;
                Button b = OurWorldUiKit.CreatePillButton("Tab_" + tab, c, names[i], 18, OurWorldUiKit.SurfaceBg, Color.white, Color.clear, out Text l, () => { GameFeelAudio.PlayUiClick(); Select(tab); });
                var r = (RectTransform)b.transform;
                r.anchorMin = new Vector2(i / 5f, 1); r.anchorMax = new Vector2((i + 1) / 5f, 1);
                r.offsetMin = new Vector2(i == 0 ? 30 : 6, -166); r.offsetMax = new Vector2(i == 4 ? -30 : -6, -114);
                UiArt.AddTabIcon(b, l, new[] { OurWorldIconId.TackleRod, OurWorldIconId.TackleWorm, OurWorldIconId.GenericBag, OurWorldIconId.ShopBook, OurWorldIconId.TrophyStar }[i]);
                _tabs.Add(b); _tabLabels.Add(l);
            }

            var view = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            Stretch(view, c, 30, 70, -30, -182);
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
            _message = Label(c, "", 18, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0), new Vector2(30, 14), new Vector2(-30, 58));
        }

        private static RectTransform Stretch(GameObject go, Transform parent, float l, float b, float r, float t)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
            return rt;
        }

        private static Text Label(Transform p, string s, int size, FontStyle style, Color c, TextAnchor a, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax)
        {
            Text t = OurWorldUiKit.CreateText("Text", p, s, size, style, c, a);
            RectTransform r = t.rectTransform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = omin; r.offsetMax = omax;
            t.supportRichText = true;
            return t;
        }

        private void Select(Tab tab)
        {
            _tab = tab;
            _sellArmed = false;
            _message.text = string.Empty;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == (int)tab;
                _tabs[i].GetComponent<Image>().color = on ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg;
                _tabLabels[i].color = on ? OurWorldUiKit.InkDark : Color.white;
            }
            Rebuild(false);
        }

        private void Say(string text, bool ok)
        {
            _message.text = text;
            _message.color = ok ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentCoral;
            if (ok) GameFeelAudio.PlayUiClick();
            _dirty = true;
        }

        private void Rebuild(bool keepScroll)
        {
            float at = _content.anchoredPosition.y;
            for (int i = _content.childCount - 1; i >= 0; i--) { GameObject g = _content.GetChild(i).gameObject; g.transform.SetParent(null, false); Destroy(g); }
            FishingSimulationEconomy.GetFishingLevelProgress(out int lv, out int into, out int need);
            int money = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
            _title.text = En ? "Fishing" : "Balıkçılık";
            _info.text = $"{(En ? "Level" : "Seviye")} {lv}  ·  {into}/{need} XP  ·  {money:N0} ₺  ·  {(En ? "bag" : "çanta")} {FishingProgress.CarriedCount}/{FishingProgress.BagCapacity}  ·  {(En ? "freezer" : "dondurucu")} {FishingProgress.StoredCount}/{FishingCatalog.Tuning.storageCapacity}";
            switch (_tab)
            {
                case Tab.Tackle: Tackle(); break;
                case Tab.Bait: Bait(); break;
                case Tab.Bag: Bag(); break;
                case Tab.Species: Species(); break;
                case Tab.Goals: Goals(); break;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            _scroll.StopMovement();
            float max = Mathf.Max(0f, _content.rect.height - ((RectTransform)_scroll.transform).rect.height);
            _content.anchoredPosition = new Vector2(0, keepScroll ? Mathf.Clamp(at, 0f, max) : 0f);
        }

        // --- Rows ------------------------------------------------------------------------

        private void Header(string text)
        {
            var go = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            go.GetComponent<LayoutElement>().preferredHeight = 38;
            Label(go.transform, text, 18, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(8, 4), Vector2.zero);
        }

        private readonly struct Act
        {
            public readonly string Name, Text; public readonly Color Bg; public readonly bool On; public readonly Action Go;
            public Act(string name, string text, Color bg, Action go, bool on = true) { Name = name; Text = text; Bg = bg; Go = go; On = on; }
        }

        private static readonly Color Blue = new Color(.16f, .3f, .42f);

        /// <summary>Picture of a species, by its catalogue id.</summary>
        public static OurWorldIconId SpeciesIcon(string id)
        {
            switch (id)
            {
                case "common_carp": case "red_mullet": case "dentex": case "grouper": return OurWorldIconId.FishRed;
                case "sea_bream": case "crucian_carp": return OurWorldIconId.FishGold;
                case "catfish": return OurWorldIconId.FishCatfish;
                case "trout": case "perch": return OurWorldIconId.FishTrout;
                case "pike": case "tench": case "bass": case "grass_carp": return OurWorldIconId.FishGreen;
                case "bluefish": case "tuna": return OurWorldIconId.FishBlue;
                case "bonito": case "mackerel": return OurWorldIconId.FishBonito;
                default: return OurWorldIconId.FishSilver;
            }
        }

        private static OurWorldIconId IconFor(string row)
        {
            string id = row.Substring(row.IndexOf('_') + 1);
            if (row.StartsWith("SimSpecial_")) return OurWorldIconId.UiCrown;
            if (row == "Respool") return OurWorldIconId.TackleLine;
            if (row.StartsWith("Species_")) return SpeciesIcon(id);
            if (row.StartsWith("Fish_")) { int uid; CaughtFish f = int.TryParse(id, out uid) ? FishingProgress.Find(uid) : null; return f != null ? SpeciesIcon(f.species) : OurWorldIconId.UiFish; }
            if (row.StartsWith("Task_")) return OurWorldIconId.UiCalendar;
            if (row.StartsWith("Ach_")) return OurWorldIconId.TrophyStar;
            if (row.StartsWith("Sell")) return OurWorldIconId.UiCoins;
            BaitDef bait = FishingCatalog.Config.baits.FirstOrDefault(b => b.id == id);
            if (bait != null)
                return bait.IsLure ? OurWorldIconId.TackleLure : id == "bread" ? OurWorldIconId.FoodBread : id == "corn" ? OurWorldIconId.CropCorn : id == "shrimp" ? OurWorldIconId.FishLobster
                    : id == "small_fish" ? OurWorldIconId.FishSilver : id == "boilies" || id == "mussel" ? OurWorldIconId.FarmJar : OurWorldIconId.TackleWorm;
            GearDef gear = FishingCatalog.Config.gear.FirstOrDefault(g => g.id == id);
            switch (gear != null ? gear.slot : "")
            {
                case "rod": return OurWorldIconId.TackleRod;
                case "reel": return OurWorldIconId.TackleReel;
                case "line": return OurWorldIconId.TackleLine;
                case "hook": case "swivel": return OurWorldIconId.TackleHook;
                case "float": case "sinker": return OurWorldIconId.TackleFloat;
                case "net": return OurWorldIconId.TackleNet;
                case "chair": return OurWorldIconId.DecorSofa;
                case "baitbox": return OurWorldIconId.FarmJar;
                case "bag": return OurWorldIconId.GenericBag;
                default: return OurWorldIconId.UiFish;
            }
        }

        /// <summary>Row with a title, a detail line and up to three actions on the right.</summary>
        private void Row(string name, string title, string detail, bool active, Color? swatch, params Act[] acts)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, active ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceBg).raycastTarget = false;
            go.GetComponent<LayoutElement>().preferredHeight = 96;
            float left = 20;
            Color tint = swatch ?? (active ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentSky);
            PhonePanelController.RowIcon(go.transform, IconFor(name), tint, 80);
            left = 102;
            float right = 18;
            for (int i = acts.Length - 1; i >= 0; i--)
            {
                Act a = acts[i];
                float w = acts.Length > 2 ? 128 : 168;
                bool light = a.Bg == OurWorldUiKit.AccentTeal || a.Bg == OurWorldUiKit.AccentGold;
                Button b = OurWorldUiKit.CreatePillButton(a.Name, go.transform, a.Text, 16, a.On ? a.Bg : OurWorldUiKit.SurfaceSoft, a.On ? light ? OurWorldUiKit.InkDark : Color.white : OurWorldUiKit.TextMuted, Color.clear, out _, a.Go);
                b.interactable = a.On;
                var r = (RectTransform)b.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, .5f); r.anchoredPosition = new Vector2(-right, 0); r.sizeDelta = new Vector2(w, 54);
                right += w + 10;
            }
            Label(go.transform, UiArt.Clean(title), 22, FontStyle.Bold, Color.white, TextAnchor.LowerLeft, new Vector2(0, .5f), Vector2.one, new Vector2(left, 3), new Vector2(-right, -6));
            Text d = Label(go.transform, UiArt.Clean(detail), 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, .5f), new Vector2(left, 4), new Vector2(-right, 1));
            d.resizeTextForBestFit = true; d.resizeTextMinSize = 13; d.resizeTextMaxSize = 17;
        }

        private void Paragraph(string text, float height)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            Label(go.transform, text, 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
        }

        /// <summary>Tackle is fixed while a line is in the water.</summary>
        private bool TackleFree()
        {
            FishingSession s = FishingSession.Instance;
            if (s == null || s.CanChangeTackle) return true;
            Say(En ? "Reel in first: your line is in the water" : "Önce oltayı topla: misinan suda", false);
            return false;
        }

        private void Applied(string text, bool ok)
        {
            if (ok && FishingSession.Instance != null && FishingSession.Instance.RodOut) FishingSession.Instance.RefreshRig();
            Say(text, ok);
        }

        // --- Tabs --------------------------------------------------------------------------

        private static string Stats(GearDef g)
        {
            string N(float v) => v.ToString("0.##");
            string kg = "kg";
            switch (g.slot)
            {
                case "rod": return En ? $"rated {N(g.ratedKg)} {kg} · {N(g.lengthM)} m · cast ×{N(g.cast)} · feel {g.sensitivity * 100:0}% · lure control {g.lureControl * 100:0}%" : $"{N(g.ratedKg)} {kg} taşır · {N(g.lengthM)} m · atış ×{N(g.cast)} · hassasiyet %{g.sensitivity * 100:0} · suni yem kontrolü %{g.lureControl * 100:0}";
                case "reel": return En ? $"drag {N(g.dragKg)} {kg} · {N(g.retrieve)} m/s · holds {N(g.capacityM)} m" : $"kaluma {N(g.dragKg)} {kg} · {N(g.retrieve)} m/sn · {N(g.capacityM)} m misina alır";
                case "line": return En ? $"breaks at {N(g.strengthKg)} {kg} · visibility {g.visibility * 100:0}% · stretch {g.stretch * 100:0}% · abrasion resistance {g.abrasion * 100:0}%" : $"{N(g.strengthKg)} {kg} çeker · görünürlük %{g.visibility * 100:0} · esneme %{g.stretch * 100:0} · sürtünme direnci %{g.abrasion * 100:0}";
                case "hook": return En ? $"size rank {g.size} · holds {N(g.holdKg)} {kg}" : $"boy sırası {g.size} · {N(g.holdKg)} {kg} tutar";
                case "float": return g.drift <= 0f ? (En ? "bottom rig: bait rests on the bed" : "dip takımı: yem tabanda durur") : En ? $"feel {g.sensitivity * 100:0}% · drift {g.drift * 100:0}% · {N(g.weightG)} g" : $"hassasiyet %{g.sensitivity * 100:0} · sürüklenme %{g.drift * 100:0} · {N(g.weightG)} g";
                case "sinker": return En ? $"{N(g.weightG)} g · holds bottom {g.stability * 100:0}% · splash {g.splash * 100:0}%{(g.attract > 0 ? $" · attracts {g.attract * 100:0}%" : "")}" : $"{N(g.weightG)} g · dipte tutunma %{g.stability * 100:0} · şapırtı %{g.splash * 100:0}{(g.attract > 0 ? $" · balık çeker %{g.attract * 100:0}" : "")}";
                case "swivel": return En ? $"rated {N(g.ratedKg)} {kg} · twist {g.twist * 100:0}%" : $"{N(g.ratedKg)} {kg} taşır · misina burulması %{g.twist * 100:0}";
                case "net": return En ? $"up to {N(g.ratedKg)} {kg} · reach +{N(g.reachM)} m" : $"{N(g.ratedKg)} {kg} balığa kadar · erişim +{N(g.reachM)} m";
                case "chair": return En ? $"comfort {g.comfort * 100:0}%: calmer fish, longer strike window" : $"konfor %{g.comfort * 100:0}: balık ürkmez, vuruş süresi uzar";
                case "baitbox": return En ? $"{g.capacity} baits of a kind · bait lasts ×{N(g.freshness)}" : $"her yemden {g.capacity} adet · yem ömrü ×{N(g.freshness)}";
                default: return En ? $"{g.capacity} fish · fresh for {N(g.freshness)} h" : $"{g.capacity} balık · {N(g.freshness)} saat taze tutar";
            }
        }

        private void Tackle()
        {
            OurWorldIapProductSpec sonarSpec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimFishingSonarId);
            if (sonarSpec != null)
            {
                bool hasSonar = OurWorldIapManager.HasSimFishingSonar;
                string price = OurWorldIapManager.Instance != null ? OurWorldIapManager.Instance.GetLocalizedPrice(OurWorldIapCatalog.SimFishingSonarId) : (En ? sonarSpec.FallbackPriceEn : sonarSpec.FallbackPriceTr);
                string title = (hasSonar ? "✓ " : "★ ") + (En ? sonarSpec.TitleEn : sonarSpec.TitleTr) + (hasSonar ? (En ? " (Active)" : " (Aktif)") : (En ? " · Pro" : " · Özel"));
                Row("SimSpecial_fishing_sonar", title, En ? sonarSpec.DetailEn : sonarSpec.DetailTr, true, hasSonar ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold,
                    new Act("BuySimFishingSonar", hasSonar ? (En ? "Active" : "Aktif") : price, hasSonar ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold, () =>
                    {
                        OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                        mgr.OnEntitlementsChanged -= OnChanged;
                        mgr.OnEntitlementsChanged += OnChanged;
                        mgr.Buy(OurWorldIapCatalog.SimFishingSonarId);
                        if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) Say(mgr.LastStatusMessage, false);
                    }, !hasSonar));
            }
            FishingRig rig = FishingProgress.Rig;
            GearDef line = rig.Line;
            bool worn = rig.LineWear >= .01f;
            Row("Respool", $"{(En ? "Fitted line" : "Takılı misina")}: {line.Name}", En ? $"wear {rig.LineWear * 100:0}% · breaks at {rig.LineStrengthN / FishingRig.G:0.0} kg now" : $"yıpranma %{rig.LineWear * 100:0} · şu an {rig.LineStrengthN / FishingRig.G:0.0} kg çeker", false, null,
                new Act("RespoolBtn", En ? $"Respool {line.respool} ₺" : $"Yenile {line.respool} ₺", OurWorldUiKit.AccentGold, () => { if (!TackleFree()) return; bool ok = FishingProgress.Respool(out string m); Applied(m, ok); }, worn));
            int level = FishingProgress.Level;
            for (int s = 0; s < FishingCatalog.Slots.Length; s++)
            {
                Header(En ? SlotEn[s] : SlotTr[s]);
                foreach (GearDef g in FishingCatalog.Config.gear)
                {
                    if (g.slot != FishingCatalog.Slots[s]) continue;
                    string id = g.id;
                    bool on = FishingProgress.IsEquipped(id), own = FishingProgress.Owns(id);
                    Act a = on ? new Act("Gear_" + id, En ? "In use" : "Takılı", Blue, null, false)
                        : own ? new Act("Gear_" + id, En ? "Use" : "Tak", OurWorldUiKit.AccentTeal, () => { if (TackleFree()) Applied(En ? "Fitted" : "Takıldı", FishingProgress.Equip(id)); })
                        : level < g.level ? new Act("Gear_" + id, En ? $"Level {g.level}" : $"Seviye {g.level}", Blue, null, false)
                        : new Act("Gear_" + id, $"{g.price:N0} ₺", OurWorldUiKit.AccentGold, () => { if (!TackleFree()) return; bool ok = FishingProgress.BuyGear(id, out string m); Applied(m, ok); });
                    Row("Row_" + id, g.Name, Stats(g), on, null, a);
                }
            }
        }

        private void Bait()
        {
            int level = FishingProgress.Level;
            foreach (bool lure in new[] { false, true })
            {
                Header(lure ? (En ? "Lures: work only while you retrieve" : "Suni yemler: yalnız sararken çalışır") : (En ? "Natural bait: soaks, then washes out" : "Doğal yemler: suda bekler, zamanla dağılır"));
                foreach (BaitDef b in FishingCatalog.Config.baits)
                {
                    if (b.IsLure != lure) continue;
                    string id = b.id;
                    int have = FishingProgress.BaitCount(id);
                    bool on = FishingProgress.Save.bait == id, open = level >= b.level;
                    IEnumerable<string> likes = FishingCatalog.AllSpecies.Where(x => FishingProgress.Record(x.id)?.caught > 0 && x.BaitAffinity(id) >= .7f).Take(4).Select(x => x.Name);
                    string known = string.Join(", ", likes);
                    string body = lure ? (En ? $"best at {b.vMin:0.0}–{b.vMax:0.0} m/s · runs at {b.runDepth * 100:0}% depth" : $"en iyi {b.vMin:0.0}–{b.vMax:0.0} m/sn · derinliğin %{b.runDepth * 100:0} seviyesinde yüzer") : (En ? $"lasts {b.life / 60f:0.0} min · scent {b.scent * 100:0}%" : $"{b.life / 60f:0.0} dk dayanır · koku %{b.scent * 100:0}");
                    if (known.Length > 0) body += (En ? " · you know it works for " : " · tuttuğu bilinen: ") + known;
                    Row("Row_" + id, $"{b.Name}  ×{have}", body, on, FishingCatalog.ParseColor(b.color),
                        new Act("Use_" + id, on ? (En ? "On the hook" : "Kancada") : (En ? "Use" : "Kullan"), OurWorldUiKit.AccentTeal, () => { if (TackleFree()) Applied(b.Name, FishingProgress.SelectBait(id)); }, !on && have > 0),
                        new Act("Buy_" + id, open ? $"+{b.pack}  {(b.price == 0 ? (En ? "free" : "bedava") : b.price + " ₺")}" : En ? $"Level {b.level}" : $"Seviye {b.level}", OurWorldUiKit.AccentGold, () => { if (!TackleFree()) return; bool ok = FishingProgress.BuyBait(id, out string m); Applied(m, ok); }, open));
                }
            }
        }

        private static string When(int day, float hour) => En ? $"day {day}, {Clock(hour)}" : $"{day}. gün {Clock(hour)}";
        private static string Clock(float h) { int m = Mathf.FloorToInt(Mathf.Repeat(h, 24f) * 60f); return $"{m / 60:00}:{m % 60:00}"; }

        private void Bag()
        {
            List<CaughtFish> fish = FishingProgress.Save.fish;
            if (FishingProgress.CarriedCount > 0)
                Row("SellAll", En ? "Sell everything in the bag" : "Çantadaki her şeyi sat", En ? "Cooperative price. The fishmonger pays more; the freezer is not touched." : "Kooperatif fiyatı. Balıkçı dükkânı daha iyi öder; dondurucuya dokunulmaz.", false, null,
                    new Act("SellAllBtn", _sellArmed ? (En ? "Sure?" : "Emin misin?") : (En ? "Sell All" : "Hepsini Sat"), OurWorldUiKit.AccentGold, () =>
                    {
                        if (!_sellArmed) { _sellArmed = true; _dirty = true; return; }
                        _sellArmed = false;
                        FishingProgress.SellAll(out string m); GameFeelAudio.PlayCoinChime(); Say(m, true);
                    }));
            foreach (bool stored in new[] { false, true })
            {
                Header(stored ? (En ? $"Freezer {FishingProgress.StoredCount}/{FishingCatalog.Tuning.storageCapacity}" : $"Dondurucu {FishingProgress.StoredCount}/{FishingCatalog.Tuning.storageCapacity}") : (En ? "Bag" : "Çanta"));
                int n = 0;
                for (int i = fish.Count - 1; i >= 0; i--)
                {
                    CaughtFish f = fish[i];
                    if (f.stored != stored) continue;
                    FishSpeciesDef sp = FishingCatalog.Species(f.species);
                    if (sp == null) continue;
                    n++;
                    int uid = f.uid;
                    float fresh = FishingProgress.Freshness(f);
                    string rare = $"<color=#{ColorUtility.ToHtmlStringRGB(FishingSimulationEconomy.RarityColor(sp.Rarity))}>{FishingSimulationEconomy.RarityLabel(sp.Rarity, En)}</color>";
                    string title = $"{(f.golden ? (En ? "Golden " : "Altın ") : "")}{sp.Name}  <size=17>{FishingProgress.WeightText(f.kg)} · {f.cm:0} cm</size>{(f.legal ? "" : En ? "  <size=14><color=#F2805E>undersized</color></size>" : "  <size=14><color=#F2805E>boyu küçük</color></size>")}";
                    string detail = $"{rare} · {FishingProgress.QualityName(f.quality)} · {(En ? "fresh" : "tazelik")} %{fresh * 100:0} · {FishingCatalog.Location(f.location)?.Name} · {When(f.day, f.hour)} · {FishingCatalog.Bait(f.bait)?.Name}";
                    var acts = new List<Act>();
                    if (!stored) acts.Add(new Act("Release_" + uid, En ? "Release" : "Bırak", Blue, () => { bool ok = FishingProgress.ReleaseFromBag(uid); Say(ok ? (En ? "Released" : "Suya bırakıldı") : (En ? "Too late to release it alive" : "Canlı bırakmak için geç"), ok); }, fresh >= .9f));
                    acts.Add(new Act("Move_" + uid, stored ? (En ? "To Bag" : "Çantaya") : (En ? "Freeze" : "Dondur"), Blue, () => { bool ok = FishingProgress.MoveToStorage(uid, !stored, out string m); Say(ok ? (En ? "Moved" : "Taşındı") : m, ok); }));
                    acts.Add(new Act("Sell_" + uid, $"{(En ? "Sell" : "Sat")} {Mathf.RoundToInt(FishingProgress.Value(f) * FishingCatalog.Tuning.cooperativePrice)} ₺", OurWorldUiKit.AccentGold, () => { FishingProgress.Sell(uid, out string m); GameFeelAudio.PlayCoinChime(); Say(m, true); }));
                    Row("Fish_" + uid, title, detail, false, null, acts.ToArray());
                }
                if (n == 0) Paragraph(stored ? (En ? "Nothing frozen yet." : "Dondurucu boş.") : (En ? "No fish yet. Keep a catch and it shows up here." : "Henüz balık yok. Tuttuğunu çantaya koyunca burada görünür."), 54);
            }
        }

        private void Species()
        {
            FishingSimSave s = FishingProgress.Save;
            int known = FishingCatalog.AllSpecies.Count(x => FishingProgress.Record(x.id)?.caught > 0);
            string big = string.IsNullOrEmpty(s.biggestSpecies) ? "—" : $"{FishingCatalog.Species(s.biggestSpecies)?.Name} {FishingProgress.WeightText(s.biggestKg)}";
            Paragraph(En
                ? $"Species {known}/{FishingCatalog.AllSpecies.Length}  ·  caught {s.totalCaught}  ·  released {s.totalReleased}  ·  lost {s.totalLost}  ·  total {s.totalKg:0.0} kg\nBiggest: {big}  ·  trophies {s.trophies}  ·  earned {s.revenue:N0} ₺"
                : $"Tür {known}/{FishingCatalog.AllSpecies.Length}  ·  tutulan {s.totalCaught}  ·  bırakılan {s.totalReleased}  ·  kaçan {s.totalLost}  ·  toplam {s.totalKg:0.0} kg\nEn büyük: {big}  ·  kupa {s.trophies}  ·  kazanç {s.revenue:N0} ₺", 64);
            foreach (bool salt in new[] { false, true })
            {
                Header(salt ? (En ? "Salt water" : "Tuzlu su") : (En ? "Fresh water" : "Tatlı su"));
                foreach (FishSpeciesDef sp in FishingCatalog.AllSpecies)
                {
                    if (sp.IsSalt != salt) continue;
                    FishRecord r = FishingProgress.Record(sp.id);
                    bool found = r != null && r.caught > 0;
                    string where = string.Join(", ", FishingCatalog.Config.locations.Where(l => l.species.Any(w => w.id == sp.id)).Take(3).Select(l => l.Name));
                    string rare = $"<size=15><color=#{ColorUtility.ToHtmlStringRGB(FishingSimulationEconomy.RarityColor(sp.Rarity))}>{FishingSimulationEconomy.RarityLabel(sp.Rarity, En)}</color></size>";
                    string best = string.Join(", ", sp.baits.OrderByDescending(b => sp.BaitAffinity(b.id)).Take(3).Select(b => FishingCatalog.Bait(b.id)?.Name));
                    Row("Species_" + sp.id, found ? $"{sp.Name}  {rare}" : $"???  {rare}",
                        found ? (En ? $"{r.caught} caught · best {FishingProgress.WeightText(r.bestKg)}, {r.bestCm:0} cm at {FishingCatalog.Location(r.bestLocation)?.Name}, {When(r.bestDay, r.bestHour)} · likes {best} · {sp.depthMin:0}–{sp.depthMax:0} m\n{sp.Description}" : $"{r.caught} kez · en iyi {FishingProgress.WeightText(r.bestKg)}, {r.bestCm:0} cm, {FishingCatalog.Location(r.bestLocation)?.Name}, {When(r.bestDay, r.bestHour)} · sevdiği: {best} · {sp.depthMin:0}–{sp.depthMax:0} m\n{sp.Description}")
                              : (En ? $"Not caught yet. Lives around: {where}" : $"Henüz tutmadın. Yaşadığı yer: {where}"), found, FishingCatalog.ParseColor(sp.sideColor) * (found ? 1f : .35f) + new Color(0, 0, 0, 1));
                }
            }
        }

        private void Goals()
        {
            FishingSimSave s = FishingProgress.Save;
            foreach (bool weekly in new[] { false, true })
            {
                Header(weekly ? (En ? "This week" : "Bu hafta") : (En ? "Today" : "Bugün"));
                foreach (FishingTask t in weekly ? s.weekly : s.daily)
                {
                    ChallengeDef c = FishingProgress.Challenge(t.id);
                    if (c == null) continue;
                    FishingTask task = t;
                    bool done = t.progress >= c.target;
                    Row("Task_" + t.id, c.Name, $"{Mathf.Min(t.progress, c.target):0.#}/{c.target:0.#}  ·  +{c.money} ₺  ·  +{c.xp} XP", done && !t.claimed, null,
                        new Act("Claim_" + t.id, t.claimed ? (En ? "Collected" : "Alındı") : done ? (En ? "Collect" : "Ödülü Al") : (En ? "In progress" : "Sürüyor"), OurWorldUiKit.AccentTeal, () => { bool ok = FishingProgress.Claim(task); if (ok) GameFeelAudio.PlayCoinChime(); Say($"+{c.money} ₺ · +{c.xp} XP", ok); }, done && !t.claimed));
                }
            }
            Header(En ? "Achievements" : "Başarımlar");
            foreach (AchievementDef a in FishingCatalog.Config.achievements)
            {
                bool done = s.achievements.Contains(a.id);
                Row("Ach_" + a.id, a.Name, $"{a.Description}  ·  {Mathf.Min(FishingProgress.AchievementProgress(a), a.target):0.#}/{a.target:0.#}  ·  +{a.money} ₺", done, done ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft);
            }
        }
    }
}
