using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Long-term economy layer:
    ///  - "Büyük Hedefler": an ordered goals ladder (net worth 1k → 250k, first car / business / property, full
    ///    garage, max-level business, villa, holding, legend). Progress is read from existing SaveData; a reached
    ///    goal pays its reward automatically (one per check so a veteran save doesn't spam).
    ///  - "Mahalle Yatırımları": big permanent upgrades that act as money sinks and multiply income
    ///    (job / gig pay, simit stand, busking, business income) plus a 100k trophy.
    /// Also owns the global street-gig pay scale used to keep active income in line with prices.
    /// </summary>
    public static class ProgressionGoals
    {
        // ------------------------------------------------------------------ balance knobs

        /// <summary>Base scale on street-gig payouts (was 1.0 → simit ~250-500, busking ~150-400 per shift).</summary>
        public const float GigBasePayScale = 0.28f;

        // ------------------------------------------------------------------ investments

        public sealed class InvestmentDef
        {
            public string Id;
            public string NameTr, NameEn;
            public string DescTr, DescEn;
            public int Cost;
        }

        public const string InvEsnafOdasi = "inv_esnaf_odasi";
        public const string InvSimitFirini = "inv_simit_firini";
        public const string InvSahne = "inv_sahne_ekipmani";
        public const string InvHolding = "inv_holding";
        public const string InvEfsane = "inv_efsane";

        public static readonly InvestmentDef[] Investments =
        {
            new InvestmentDef { Id = InvEsnafOdasi, Cost = 3000, NameTr = "Esnaf Odası Üyeliği", NameEn = "Trade Guild Membership",
                DescTr = "Tüm ek işler ve sokak işleri +%10 kazanç", DescEn = "+10% pay on all side jobs and street gigs" },
            new InvestmentDef { Id = InvSahne, Cost = 4000, NameTr = "Sahne Ekipmanı", NameEn = "Stage Gear",
                DescTr = "Sokak müzisyeni bahşişleri x1.5", DescEn = "Busking tips x1.5" },
            new InvestmentDef { Id = InvSimitFirini, Cost = 6000, NameTr = "Mahalle Simit Fırını", NameEn = "Neighborhood Simit Bakery",
                DescTr = "Simit tezgahı kazancı x1.5", DescEn = "Simit stand earnings x1.5" },
            new InvestmentDef { Id = InvHolding, Cost = 25000, NameTr = "Kuzeyyaka Holding", NameEn = "Kuzeyyaka Holdings",
                DescTr = "Tüm işletmelerin saatlik geliri +%25", DescEn = "+25% hourly income on all businesses" },
            new InvestmentDef { Id = InvEfsane, Cost = 100000, NameTr = "Kuzeyyaka'nın Efsanesi", NameEn = "Legend of Kuzeyyaka",
                DescTr = "Altın heykel kupası · mahallenin en büyüğü sensin", DescEn = "Golden statue trophy · you run the neighborhood" },
        };

        private static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;

        public static bool OwnsInvestment(string id)
        {
            SaveData d = Data;
            return d != null && d.ownedInvestmentIds != null && d.ownedInvestmentIds.Contains(id);
        }

        public static float JobPayMult => OwnsInvestment(InvEsnafOdasi) ? 1.1f : 1f;
        public static float BusinessIncomeMult => OwnsInvestment(InvHolding) ? 1.25f : 1f;

        public static float GigPayScale(StreetGigKind kind)
        {
            float m = GigBasePayScale * JobPayMult;
            if (kind == StreetGigKind.SimitStand && OwnsInvestment(InvSimitFirini)) m *= 1.5f;
            if (kind != StreetGigKind.SimitStand && OwnsInvestment(InvSahne)) m *= 1.5f;
            return m;
        }

        public static bool TryBuyInvestment(InvestmentDef def, out string message)
        {
            bool en = LocalizationService.IsEnglish;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) { message = "-"; return false; }
            if (OwnsInvestment(def.Id)) { message = en ? "Already owned." : "Zaten sahipsin."; return false; }
            if (!sm.TrySpend(def.Cost))
            {
                message = en ? $"Not enough money ({def.Cost} ₺ needed)." : $"Yetersiz bakiye ({def.Cost} ₺ gerekli).";
                return false;
            }
            if (sm.Data.ownedInvestmentIds == null) sm.Data.ownedInvestmentIds = new List<string>();
            sm.Data.ownedInvestmentIds.Add(def.Id);
            sm.Save();
            AnalyticsService.LogEvent("investment_bought", ("investment_id", def.Id), ("cost", def.Cost), ("net_worth", NetWorth()));
            GameFeelAudio.PlayCoinChime();
            message = en ? $"{def.NameEn} is yours! {def.DescEn}" : $"{def.NameTr} artık senin! {def.DescTr}";
            return true;
        }

        // ------------------------------------------------------------------ net worth

        /// <summary>Cash + purchase value of cars, businesses, properties and investments.</summary>
        public static int NetWorth()
        {
            SaveData d = Data;
            if (d == null) return 0;
            long sum = d.money;
            if (d.ownedVehicleIds != null)
                foreach (string id in d.ownedVehicleIds) sum += AutoDealershipManager.GetCarPrice(id);
            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++)
                if (PlayerBusinessEmpireManager.IsOwned(i)) sum += PlayerBusinessEmpireManager.Catalog[i].BuyPrice;
            for (int i = 0; i < RealEstatePortfolioManager.Catalog.Length; i++)
                if (RealEstatePortfolioManager.IsOwned(i)) sum += RealEstatePortfolioManager.Catalog[i].BuyPrice;
            foreach (InvestmentDef inv in Investments)
                if (OwnsInvestment(inv.Id)) sum += inv.Cost;
            return (int)Mathf.Min(int.MaxValue, sum);
        }

        // ------------------------------------------------------------------ goals

        public sealed class GoalDef
        {
            public string Id;
            public string NameTr, NameEn;
            public int Reward;
            public System.Func<int> Current;
            public int Target;
            public bool Money; // show values as ₺
            public string Name => LocalizationService.IsEnglish ? NameEn : NameTr;
        }

        private static int OwnedPaidCars()
        {
            SaveData d = Data;
            if (d == null || d.ownedVehicleIds == null) return 0;
            int n = 0;
            foreach (string id in d.ownedVehicleIds) if (AutoDealershipManager.GetCarPrice(id) > 0) n++;
            return n;
        }

        private static int OwnedBusinesses()
        {
            int n = 0;
            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++) if (PlayerBusinessEmpireManager.IsOwned(i)) n++;
            return n;
        }

        private static int MaxBusinessLevel()
        {
            int best = 0;
            for (int i = 0; i < PlayerBusinessEmpireManager.Catalog.Length; i++)
                if (PlayerBusinessEmpireManager.IsOwned(i)) best = Mathf.Max(best, PlayerBusinessEmpireManager.GetLevel(i));
            return best;
        }

        private static int OwnedProperties()
        {
            int n = 0;
            for (int i = 0; i < RealEstatePortfolioManager.Catalog.Length; i++) if (RealEstatePortfolioManager.IsOwned(i)) n++;
            return n;
        }

        private static int MostExpensivePropertyIndex()
        {
            int best = 0;
            for (int i = 1; i < RealEstatePortfolioManager.Catalog.Length; i++)
                if (RealEstatePortfolioManager.Catalog[i].BuyPrice > RealEstatePortfolioManager.Catalog[best].BuyPrice) best = i;
            return best;
        }

        private static int OwnedInvestments()
        {
            int n = 0;
            foreach (InvestmentDef inv in Investments) if (OwnsInvestment(inv.Id)) n++;
            return n;
        }

        private static List<GoalDef> _goals;

        /// <summary>Goals in ladder order; the first unclaimed one is the "next goal".</summary>
        public static IReadOnlyList<GoalDef> Goals
        {
            get
            {
                if (_goals != null) return _goals;
                RealEstatePortfolioManager.PropertyDef villa = RealEstatePortfolioManager.Catalog[MostExpensivePropertyIndex()];
                _goals = new List<GoalDef>
                {
                    new GoalDef { Id = "goal_nw_1k", NameTr = "İlk 1.000 ₺ servet", NameEn = "First 1,000 ₺ net worth", Reward = 100, Current = NetWorth, Target = 1000, Money = true },
                    new GoalDef { Id = "goal_car_first", NameTr = "İlk arabanı galeriden al", NameEn = "Buy your first car", Reward = 200, Current = OwnedPaidCars, Target = 1 },
                    new GoalDef { Id = "goal_biz_first", NameTr = "İlk işletmeni aç", NameEn = "Open your first business", Reward = 300, Current = OwnedBusinesses, Target = 1 },
                    new GoalDef { Id = "goal_inv_first", NameTr = "İlk mahalle yatırımını yap", NameEn = "Make your first neighborhood investment", Reward = 300, Current = OwnedInvestments, Target = 1 },
                    new GoalDef { Id = "goal_nw_10k", NameTr = "10.000 ₺ servet", NameEn = "10,000 ₺ net worth", Reward = 500, Current = NetWorth, Target = 10000, Money = true },
                    new GoalDef { Id = "goal_prop_first", NameTr = "İlk mülkünü satın al", NameEn = "Buy your first property", Reward = 500, Current = OwnedProperties, Target = 1 },
                    new GoalDef { Id = "goal_biz_max", NameTr = "Bir işletmeyi Sv.3'e çıkar", NameEn = "Max out a business (Lv.3)", Reward = 800, Current = MaxBusinessLevel, Target = 3 },
                    new GoalDef { Id = "goal_biz_all", NameTr = "Tüm işletmelerin sahibi ol", NameEn = "Own every business", Reward = 1500, Current = OwnedBusinesses, Target = PlayerBusinessEmpireManager.Catalog.Length },
                    new GoalDef { Id = "goal_cars_all", NameTr = "Galerideki tüm arabalar", NameEn = "Own every dealership car", Reward = 2000, Current = OwnedPaidCars, Target = AutoDealershipManager.PaidCarCount },
                    new GoalDef { Id = "goal_nw_50k", NameTr = "50.000 ₺ servet", NameEn = "50,000 ₺ net worth", Reward = 2500, Current = NetWorth, Target = 50000, Money = true },
                    new GoalDef { Id = "goal_villa", NameTr = villa.NameTr + " senin olsun", NameEn = "Own the " + villa.NameEn, Reward = 2000,
                        Current = () => RealEstatePortfolioManager.IsOwned(MostExpensivePropertyIndex()) ? 1 : 0, Target = 1 },
                    new GoalDef { Id = "goal_holding", NameTr = "Kuzeyyaka Holding'i kur", NameEn = "Found Kuzeyyaka Holdings", Reward = 3000,
                        Current = () => OwnsInvestment(InvHolding) ? 1 : 0, Target = 1 },
                    new GoalDef { Id = "goal_nw_250k", NameTr = "Çeyrek milyon: 250.000 ₺ servet", NameEn = "Quarter million: 250,000 ₺ net worth", Reward = 10000, Current = NetWorth, Target = 250000, Money = true },
                    new GoalDef { Id = "goal_legend", NameTr = "Kuzeyyaka'nın Efsanesi ol", NameEn = "Become the Legend of Kuzeyyaka", Reward = 0,
                        Current = () => OwnsInvestment(InvEfsane) ? 1 : 0, Target = 1 },
                };
                return _goals;
            }
        }

        public static bool IsClaimed(GoalDef g)
        {
            SaveData d = Data;
            return d != null && d.claimedGoalIds != null && d.claimedGoalIds.Contains(g.Id);
        }

        public static float Progress01(GoalDef g) => g.Target <= 0 ? 1f : Mathf.Clamp01(g.Current() / (float)g.Target);

        public static GoalDef NextGoal()
        {
            IReadOnlyList<GoalDef> goals = Goals;
            for (int i = 0; i < goals.Count; i++)
                if (!IsClaimed(goals[i])) return goals[i];
            return null;
        }

        public static int ClaimedCount()
        {
            int n = 0;
            IReadOnlyList<GoalDef> goals = Goals;
            for (int i = 0; i < goals.Count; i++)
                if (IsClaimed(goals[i])) n++;
            return n;
        }

        public static string FormatValue(GoalDef g, int v)
        {
            if (!g.Money) return v.ToString();
            if (v >= 1000000) return $"{v / 1000000f:0.##}M ₺";
            if (v >= 10000) return $"{v / 1000f:0.#}k ₺";
            return $"{v} ₺";
        }

        /// <summary>Claims the first reached-but-unclaimed goal (one per call). Returns it, or null.</summary>
        public static GoalDef CheckAndClaimOne()
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return null;
            IReadOnlyList<GoalDef> goals = Goals;
            for (int i = 0; i < goals.Count; i++)
            {
                GoalDef g = goals[i];
                if (IsClaimed(g)) continue;
                if (g.Current() < g.Target) continue;
                if (sm.Data.claimedGoalIds == null) sm.Data.claimedGoalIds = new List<string>();
                sm.Data.claimedGoalIds.Add(g.Id);
                if (g.Reward > 0) sm.AddMoney(g.Reward);
                sm.Save();
                AnalyticsService.LogEvent("goal_completed", ("goal_id", g.Id), ("reward", g.Reward),
                    ("net_worth", NetWorth()), ("goals_done", ClaimedCount()));
                return g;
            }
            return null;
        }
    }

    /// <summary>Polls the goal ladder, pays rewards and drives the small "Next goal" HUD card under the money pill.</summary>
    public sealed class ProgressionGoalsRunner : MonoBehaviour
    {
        public static ProgressionGoalsRunner Instance { get; private set; }

        private float _nextCheck;
        private RectTransform _card;
        private Text _title, _value;
        private Image _fill;
        private GameHUDController _hud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("OurWorld_ProgressionGoals");
            DontDestroyOnLoad(go);
            go.AddComponent<ProgressionGoalsRunner>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private float _nextLayout;
        private string _lastShownGoalId;
        private int _lastShownGoalCur = -1;
        private string _lastTextGoalId;
        private int _lastTextGoalCur = -1;
        private bool _lastTextEn;
        private float _showCardUntil = -1f;
        private bool _wasAllowed;
        private readonly Dictionary<int, bool> _scrimById = new Dictionary<int, bool>(32);

        private void Update()
        {
            // Visibility every frame (a menu / modal must hide the card immediately, not on the next data tick).
            bool allowed = CardAllowedNow();
            if (!allowed) SetCardVisible(false);

            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + 1.5f;
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode == null || SaveManager.Instance == null) { SetCardVisible(false); return; }

                ProgressionGoals.GoalDef done = ProgressionGoals.CheckAndClaimOne();
                if (done != null) Celebrate(mode, done);

                EnsureCard();
                RefreshCard(allowed);
                _nextLayout = 0f;
            }

            // Re-place under the top-right HUD cluster (buttons appear/move with modes & responsive layout).
            if (_card != null && _card.gameObject.activeSelf && Time.unscaledTime >= _nextLayout)
            {
                _nextLayout = Time.unscaledTime + 0.25f;
                if (!PlaceBelowTopRightCluster()) SetCardVisible(false);
            }
        }

        private bool CardAllowedNow()
        {
            if (MainMenuController.IsMenuActive) return false;
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) return false;
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen) return false;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && (mode.IsModalLocked || mode.CurrentMode != ControlMode.OnFoot)) return false;
            if (_hud == null || _hud.MoneyPillRect == null || !_hud.MoneyPillRect.gameObject.activeInHierarchy) return false;
            return EffectiveAlpha(_hud.MoneyPillRect) > 0.5f; // HUD faded out (menu, photo mode, cutscene...)
        }

        private static float EffectiveAlpha(Transform t)
        {
            float a = 1f;
            for (Transform p = t; p != null; p = p.parent)
            {
                if (!p.TryGetComponent(out CanvasGroup cg)) continue;
                a *= cg.alpha;
                if (cg.ignoreParentGroups) break;
            }
            return a;
        }

        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>
        /// Puts the card right-aligned directly below the lowest visible widget of the top-right HUD column
        /// (status card, Menü / Çanta, Foto / Şehir...). Returns false when there is no room above mid-screen.
        /// </summary>
        private bool PlaceBelowTopRightCluster()
        {
            RectTransform parent = _card.parent as RectTransform;
            if (parent == null) return false;
            Rect pr = parent.rect;
            const float margin = 18f, gap = 8f;
            float w = _card.sizeDelta.x, h = _card.sizeDelta.y;
            float right = pr.xMax - margin, left = right - w;
            float top = pr.yMax - margin;
            for (int i = 0; i < parent.childCount; i++)
            {
                RectTransform sib = parent.GetChild(i) as RectTransform;
                if (sib == null || sib == _card || !sib.gameObject.activeInHierarchy) continue;
                int sibId = sib.GetInstanceID();
                if (!_scrimById.TryGetValue(sibId, out bool isScrim))
                {
                    isScrim = sib.name.StartsWith("HudScrim", System.StringComparison.Ordinal);
                    _scrimById[sibId] = isScrim;
                }
                if (isScrim) continue;
                if (!sib.TryGetComponent(out Graphic g) || !g.enabled || g.color.a <= 0.01f || EffectiveAlpha(sib) <= 0.01f) continue;
                sib.GetWorldCorners(Corners);
                Vector3 bl = parent.InverseTransformPoint(Corners[0]);
                Vector3 tr = parent.InverseTransformPoint(Corners[2]);
                if (tr.x - bl.x > pr.width * 0.6f) continue;          // full-width banners / panels
                if (bl.y < pr.center.y) continue;                     // only the top half of the screen
                if (tr.x <= left || bl.x >= right) continue;          // not in this column
                top = Mathf.Min(top, bl.y - gap);
            }
            if (top - h < pr.center.y) return false;
            _card.anchorMin = _card.anchorMax = new Vector2(1f, 1f);
            _card.pivot = new Vector2(1f, 1f);
            Vector2 target = new Vector2(-margin, top - pr.yMax);
            if ((_card.anchoredPosition - target).sqrMagnitude > 0.25f) _card.anchoredPosition = target;
            return true;
        }

        private static void Celebrate(PlayerModeController mode, ProgressionGoals.GoalDef g)
        {
            bool en = LocalizationService.IsEnglish;
            GameFeelAudio.PlayCoinChime();
            string reward = g.Reward > 0 ? $" +{g.Reward} ₺" : string.Empty;
            mode.RaiseStatusMessage((en ? "★ BIG GOAL: " : "★ BÜYÜK HEDEF: ") + g.Name + reward);
            if (g.Reward > 0)
                VisualEffectsManager.SpawnFloatingText(mode.ActiveWorldPosition + Vector3.up * 2.6f, $"★ +{g.Reward} ₺", new Color(1f, 0.82f, 0.2f), scale: 1.5f, duration: 1.8f);
        }

        private void EnsureCard()
        {
            if (_card != null) return;
            if (_hud == null) _hud = FindFirstObjectByType<GameHUDController>();
            RectTransform pill = _hud != null ? _hud.MoneyPillRect : null;
            if (pill == null || pill.parent == null) return;
            OurWorldUiKit.EnsureInitialized();

            GameObject go = new GameObject("NextGoalCard", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(pill.parent, false);
            go.transform.SetSiblingIndex(pill.GetSiblingIndex() + 1);
            _card = (RectTransform)go.transform;
            _card.anchorMin = new Vector2(1f, 1f);
            _card.anchorMax = new Vector2(1f, 1f);
            _card.pivot = new Vector2(1f, 1f);
            _card.sizeDelta = new Vector2(308f, 48f);
            // Aligned flush under StatusCard (-14..-94) and the single Top-Right 4-Chip Toolbar (-100..-146)
            _card.anchoredPosition = new Vector2(-18f, -154f);
            Image bg = go.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.SubCardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.055f, 0.082f, 0.130f, 0.80f);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.28f));
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                PhonePanelController phone = PhonePanelController.Instance;
                if (phone != null) phone.OpenGoalsSheet();
            });

            _title = OurWorldUiKit.CreateText("Title", go.transform, "", 15, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            Fit(_title.rectTransform, new Vector2(0f, 0.48f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-10f, -4f));
            _title.horizontalOverflow = HorizontalWrapMode.Wrap;
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 11;
            _title.resizeTextMaxSize = 15;
            _value = OurWorldUiKit.CreateText("Value", go.transform, "", 13, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleRight);
            Fit(_value.rectTransform, new Vector2(0.54f, 0f), new Vector2(1f, 0.48f), new Vector2(4f, 3f), new Vector2(-10f, 0f));
            _value.resizeTextForBestFit = true;
            _value.resizeTextMinSize = 10;
            _value.resizeTextMaxSize = 13;

            GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(go.transform, false);
            Image ti = track.GetComponent<Image>();
            ti.sprite = OurWorldUiKit.PillSprite;
            ti.type = Image.Type.Sliced;
            ti.color = new Color(1f, 1f, 1f, 0.12f);
            Fit((RectTransform)track.transform, new Vector2(0f, 0f), new Vector2(0.53f, 0.46f), new Vector2(12f, 9f), new Vector2(0f, -5f));
            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            _fill = fill.GetComponent<Image>();
            _fill.sprite = OurWorldUiKit.PillSprite;
            _fill.type = Image.Type.Sliced;
            _fill.color = OurWorldUiKit.AccentGold;
            Fit((RectTransform)fill.transform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
        }

        private void RefreshCard(bool allowed)
        {
            if (_card == null) return;
            bool wanted = PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted;
            ProgressionGoals.GoalDef g = ProgressionGoals.NextGoal();
            if (!allowed || wanted || g == null)
            {
                _wasAllowed = allowed;
                SetCardVisible(false);
                return;
            }

            int cur = Mathf.Min(g.Current(), g.Target);
            bool newlyAllowed = allowed && !_wasAllowed;
            _wasAllowed = allowed;

            // Show NextGoalCard non-intrusively for 8s on world entry or whenever goal progress changes, then auto-hide!
            if (newlyAllowed || g.Id != _lastShownGoalId || cur != _lastShownGoalCur)
            {
                _lastShownGoalId = g.Id;
                _lastShownGoalCur = cur;
                _showCardUntil = Time.unscaledTime + 8.0f;
            }

            bool showNow = Time.unscaledTime <= _showCardUntil;
            SetCardVisible(showNow);
            if (!showNow || !_card.gameObject.activeSelf) return;

            bool en = LocalizationService.IsEnglish;
            if (_lastTextGoalId != g.Id || _lastTextGoalCur != cur || _lastTextEn != en)
            {
                _lastTextGoalId = g.Id;
                _lastTextGoalCur = cur;
                _lastTextEn = en;
                float p = ProgressionGoals.Progress01(g);
                _title.text = (en ? "★ Goal: " : "★ Hedef: ") + g.Name;
                _value.text = $"{ProgressionGoals.FormatValue(g, cur)} / {ProgressionGoals.FormatValue(g, g.Target)}" + (g.Reward > 0 ? $" · +{g.Reward}₺" : string.Empty);
                RectTransform frt = _fill.rectTransform;
                frt.anchorMax = new Vector2(Mathf.Max(0.04f, p), 1f);
            }
        }

        private void SetCardVisible(bool v)
        {
            if (_card != null && _card.gameObject.activeSelf != v) _card.gameObject.SetActive(v);
        }

        private static void Fit(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
