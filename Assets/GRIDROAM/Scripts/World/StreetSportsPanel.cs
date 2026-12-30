using System.Text;
using OurWorld.Core;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Runtime-built Mahalle Street Sports hub panel &amp; compact live match HUD:
    /// - Tab 0: Pickup Match &amp; Weekly Tournament (time/weather/crowd status, rule selection, start/apologize actions)
    /// - Tab 1: Mahalle Leaderboard (Deniz + 8 named neighbours)
    /// - Tab 2: Neighbour Roster (skill, personality, Friendship &amp; Rivalry progression)
    /// Refreshes UI at most 4 Hz and only when dirty.
    /// </summary>
    public sealed class StreetSportsPanel : MonoBehaviour
    {
        public static StreetSportsPanel Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private const float UiRefreshInterval = 0.25f; // max 4 Hz

        private Canvas _canvas;
        private GraphicRaycaster _raycaster;

        private void SyncCanvasActive()
        {
            bool any = (_modalRoot != null && _modalRoot.activeSelf) ||
                       (_liveHudRoot != null && _liveHudRoot.activeSelf);
            if (_canvas != null) _canvas.enabled = any;
            if (_raycaster != null) _raycaster.enabled = any;
        }
        private GameObject _modalRoot;
        private GameObject _liveHudRoot;
        private Text _liveHudText;
        private Text _titleText;
        private Text _subtitleText;
        private Text _bodyText;
        private Text _statusFooterText;

        private Button _tabMatchBtn;
        private Button _tabBoardBtn;
        private Button _tabCrewBtn;
        private Text _tabMatchLbl;
        private Text _tabBoardLbl;
        private Text _tabCrewLbl;

        private Button _ruleKaleBtn;
        private Button _ruleCornerBtn;
        private Button _ruleTekBtn;
        private Button _startMatchBtn;
        private Button _tournamentBtn;
        private Button _apologizeBtn;
        private Text _startMatchLbl;
        private Text _tournamentLbl;
        private Text _apologizeLbl;

        private GameObject _matchActionsRow;
        private GameObject _ruleButtonsRow;

        private int _activeTab; // 0 = Match, 1 = Leaderboard, 2 = Crew
        private bool _isOpen;
        private bool _dirty = true;
        private float _refreshTimer;
        private string _lastLiveHudStr = string.Empty;
        private (bool en, int player, int rival, int seconds, int corners, bool penalty)? _lastLiveHudState;
        private string _lastBodyStr = string.Empty;

        private readonly StreetLeaderboardRow[] _boardBuffer = new StreetLeaderboardRow[StreetSportsCatalog.Neighbors.Length + 1];
        private readonly StringBuilder _sb = new StringBuilder(1024);

        public bool IsOpen => _isOpen;

        public static StreetSportsPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("StreetSportsPanel");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<StreetSportsPanel>();
            Instance.BuildUi();
            return Instance;
        }

        private void OnDestroy()
        {
            if (StreetSportsManager.Instance != null)
            {
                StreetSportsManager.Instance.OnStateChanged -= MarkDirty;
            }
            if (Instance == this) Instance = null;
        }

        public void Open(int initialTab = 0)
        {
            if (_modalRoot == null) BuildUi();
            _activeTab = Mathf.Clamp(initialTab, 0, 2);
            _isOpen = true;
            UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _modalRoot, true);
            _dirty = true;
            HookManagerEvents();
            RefreshModalNow();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            _isOpen = false;
            bool keepCanvas = _liveHudRoot != null && _liveHudRoot.activeSelf;
            UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _modalRoot, false, keepCanvas);
        }

        private void HookManagerEvents()
        {
            if (StreetSportsManager.Instance != null)
            {
                StreetSportsManager.Instance.OnStateChanged -= MarkDirty;
                StreetSportsManager.Instance.OnStateChanged += MarkDirty;
            }
        }

        private void MarkDirty() => _dirty = true;

        private void Update()
        {
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer < UiRefreshInterval) return;
            _refreshTimer = 0f;

            RefreshLiveHud();
            if (_isOpen && _dirty)
            {
                RefreshModalNow();
            }
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 140;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(scaler);
            _raycaster = gameObject.AddComponent<GraphicRaycaster>();

            RectTransform safeRoot = OurWorldUiKit.EnsureSafeAreaContainer(transform);

            // --- Compact Live Street Match HUD Pill (top-center, only shown during active pickup game) ---
            _liveHudRoot = new GameObject("LiveStreetMatchHud", typeof(RectTransform), typeof(Image));
            _liveHudRoot.transform.SetParent(safeRoot, false);
            RectTransform hudRt = (RectTransform)_liveHudRoot.transform;
            hudRt.anchorMin = new Vector2(0.5f, 1f);
            hudRt.anchorMax = new Vector2(0.5f, 1f);
            hudRt.pivot = new Vector2(0.5f, 1f);
            hudRt.anchoredPosition = new Vector2(0f, -18f);
            hudRt.sizeDelta = new Vector2(560f, 56f);
            OurWorldUiKit.ApplyRounded(_liveHudRoot.GetComponent<Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddHairlineBorder(_liveHudRoot.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.AccentTeal);
            _liveHudText = OurWorldUiKit.CreateStretchText(
                "HudText", _liveHudRoot.transform, string.Empty, 17, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, 16f, 4f);
            _liveHudRoot.SetActive(false);

            // --- Full-screen modal scrim ---
            _modalRoot = new GameObject("StreetSportsModal", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            RectTransform scrimRt = (RectTransform)_modalRoot.transform;
            scrimRt.anchorMin = Vector2.zero;
            scrimRt.anchorMax = Vector2.one;
            scrimRt.offsetMin = Vector2.zero;
            scrimRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            // --- Main Card ---
            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_modalRoot.transform, false);
            RectTransform cardRt = (RectTransform)card.transform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(780f, 560f);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentTeal, 120f, 0.14f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            // Header
            GameObject header = CreatePanelBox("Header", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -86f), new Vector2(-24f, -16f));
            _titleText = OurWorldUiKit.CreateText("Title", header.transform, "MAHALLE SPOR PANOSU", 24, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft);
            OurWorldUiKit.UseDisplayFont(_titleText);
            _subtitleText = OurWorldUiKit.CreateText("Subtitle", header.transform, string.Empty, 14, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.LowerLeft);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton(
                "CloseBtn", card.transform, OurWorldUiKit.IconClose, 52f, 22f,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform closeRt = (RectTransform)closeBtn.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-18f, -18f);

            // Tabs row
            GameObject tabRow = CreatePanelBox("Tabs", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -138f), new Vector2(-24f, -94f));
            _tabMatchBtn = CreateRowButton("TabMatch", tabRow.transform, 0f, 0.32f, "Mahalle Maçı", OurWorldUiKit.SurfaceActive, out _tabMatchLbl, () => SwitchTab(0));
            _tabBoardBtn = CreateRowButton("TabBoard", tabRow.transform, 0.34f, 0.66f, "Sıralama", OurWorldUiKit.SurfaceSoft, out _tabBoardLbl, () => SwitchTab(1));
            _tabCrewBtn  = CreateRowButton("TabCrew",  tabRow.transform, 0.68f, 1.00f, "Komşular", OurWorldUiKit.SurfaceSoft, out _tabCrewLbl, () => SwitchTab(2));

            // Rule selector row (visible on Tab 0)
            _ruleButtonsRow = CreatePanelBox("RuleRow", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -188f), new Vector2(-24f, -148f));
            _ruleKaleBtn = CreateRowButton("RuleKale", _ruleButtonsRow.transform, 0f, 0.32f, "Kale Kale", OurWorldUiKit.SurfaceSoft, out _, () => SelectRule(StreetMatchRuleSet.KaleKale));
            _ruleCornerBtn = CreateRowButton("RuleCorner", _ruleButtonsRow.transform, 0.34f, 0.66f, "3 Korner = Penaltı", OurWorldUiKit.SurfaceSoft, out _, () => SelectRule(StreetMatchRuleSet.ThreeCornersPenalty));
            _ruleTekBtn = CreateRowButton("RuleTek", _ruleButtonsRow.transform, 0.68f, 1.00f, "Tek Kale", OurWorldUiKit.SurfaceSoft, out _, () => SelectRule(StreetMatchRuleSet.TekKale));

            // Content body box
            GameObject bodyBox = new GameObject("BodyBox", typeof(RectTransform), typeof(Image));
            bodyBox.transform.SetParent(card.transform, false);
            RectTransform bodyRt = (RectTransform)bodyBox.transform;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(24f, 108f);
            bodyRt.offsetMax = new Vector2(-24f, -198f);
            OurWorldUiKit.ApplyRounded(bodyBox.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
            _bodyText = OurWorldUiKit.CreateStretchText("BodyText", bodyBox.transform, string.Empty, 16, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft, 16f, 12f);
            _bodyText.verticalOverflow = VerticalWrapMode.Overflow;

            // Match actions row (bottom, visible on Tab 0)
            _matchActionsRow = CreatePanelBox("ActionsRow", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 48f), new Vector2(-24f, 96f));
            _startMatchBtn = CreateRowButton("StartPickup", _matchActionsRow.transform, 0f, 0.36f, "Maça Başla", OurWorldUiKit.AccentTeal, out _startMatchLbl, OnStartPickupClicked, darkInk: true);
            _tournamentBtn = CreateRowButton("StartTournament", _matchActionsRow.transform, 0.38f, 0.72f, "Haftalık Turnuva", OurWorldUiKit.AccentGold, out _tournamentLbl, OnTournamentClicked, darkInk: true);
            _apologizeBtn = CreateRowButton("ApologizeBtn", _matchActionsRow.transform, 0.74f, 1.00f, "Topu Geri Al", OurWorldUiKit.AccentCoral, out _apologizeLbl, OnApologizeClicked, darkInk: true);

            // Footer status text
            GameObject footer = CreatePanelBox("Footer", card.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 12f), new Vector2(-24f, 42f));
            _statusFooterText = OurWorldUiKit.CreateText("FooterText", footer.transform, string.Empty, 13, FontStyle.Italic, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);

            _modalRoot.SetActive(false);
            SyncCanvasActive();
            HookManagerEvents();
        }

        private void SwitchTab(int tab)
        {
            _activeTab = tab;
            _dirty = true;
            RefreshModalNow();
            GameFeelAudio.PlayUiClick();
        }

        private void SelectRule(StreetMatchRuleSet rule)
        {
            StreetSportsManager.Instance?.SetSelectedRuleSet(rule);
            _dirty = true;
            RefreshModalNow();
            GameFeelAudio.PlayUiClick();
        }

        private void OnStartPickupClicked()
        {
            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (mgr == null) return;
            if (mgr.TryStartPickupGame(mgr.ActiveRuleSet, out string fb, isTournament: false))
            {
                _statusFooterText.text = fb;
                Close();
            }
            else
            {
                _statusFooterText.text = fb;
                _dirty = true;
                RefreshModalNow();
            }
        }

        private void OnTournamentClicked()
        {
            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (mgr == null) return;
            if (mgr.TryStartWeeklyTournament(out string fb))
            {
                _statusFooterText.text = fb;
                Close();
            }
            else
            {
                _statusFooterText.text = fb;
                _dirty = true;
                RefreshModalNow();
            }
        }

        private void OnApologizeClicked()
        {
            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (mgr == null) return;
            mgr.TryApologizeForBall(out string fb);
            _statusFooterText.text = fb;
            _dirty = true;
            RefreshModalNow();
        }

        private void RefreshLiveHud()
        {
            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (_liveHudRoot == null) return;

            bool active = mgr != null && (mgr.State == StreetMatchState.Playing || mgr.State == StreetMatchState.PenaltyKick);
            if (_liveHudRoot.activeSelf != active)
            {
                bool keepCanvas = _modalRoot != null && _modalRoot.activeSelf;
                UiCanvasOptimizer.SetPanelActive(_canvas, _raycaster, _liveHudRoot, active, keepCanvas);
            }
            if (!active)
            {
                _lastLiveHudState = null;
                return;
            }

            bool en = LocalizationService.IsEnglish;
            var state = (en, mgr.PlayerTeamScore, mgr.RivalTeamScore,
                Mathf.CeilToInt(mgr.MatchTimeRemaining),
                mgr.ActiveRuleSet == StreetMatchRuleSet.ThreeCornersPenalty ? mgr.PlayerCorners : -1,
                mgr.State == StreetMatchState.PenaltyKick);
            if (_lastLiveHudState.HasValue && _lastLiveHudState.Value == state) return;
            _lastLiveHudState = state;
            _sb.Length = 0;
            _sb.Append(en ? "STREET MATCH  " : "MAHALLE MAÇI  ");
            _sb.Append(mgr.PlayerTeamScore).Append(" - ").Append(mgr.RivalTeamScore);
            _sb.Append("  ·  ").Append(Mathf.CeilToInt(mgr.MatchTimeRemaining)).Append(en ? "s" : "sn");
            if (mgr.ActiveRuleSet == StreetMatchRuleSet.ThreeCornersPenalty)
            {
                _sb.Append(en ? "  ·  Corners " : "  ·  Korner ").Append(mgr.PlayerCorners).Append("/3");
            }
            if (mgr.State == StreetMatchState.PenaltyKick)
            {
                _sb.Append(en ? "  ⚡ PENALTY!" : "  ⚡ PENALTI!");
            }

            string hudStr = _sb.ToString();
            if (hudStr != _lastLiveHudStr)
            {
                _lastLiveHudStr = hudStr;
                _liveHudText.text = hudStr;
            }
        }

        private void RefreshModalNow()
        {
            _dirty = false;
            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (mgr == null) return;

            bool en = LocalizationService.IsEnglish;
            _titleText.text = en ? "MAHALLE STREET SPORTS" : "MAHALLE SPOR PANOSU";

            string dayName = StreetSportsCatalog.GetDayName(mgr.CurrentDayOfWeek, en);
            int hh = Mathf.FloorToInt(mgr.GetCurrentHour()) % 24;
            int mm = Mathf.FloorToInt((mgr.GetCurrentHour() - Mathf.Floor(mgr.GetCurrentHour())) * 60f);
            string weatherStr = mgr.IsRaining() ? (en ? "Rain" : "Yağmurlu") : (en ? "Clear" : "Açık");
            _subtitleText.text = en
                ? $"Week {mgr.CurrentWeekNumber} · {dayName} {hh:00}:{mm:00} · {weatherStr} · Gathered: {mgr.GatheredCount}/{StreetSportsCatalog.MinNeighborsToStart}+"
                : $"Hafta {mgr.CurrentWeekNumber} · {dayName} {hh:00}:{mm:00} · {weatherStr} · Toplanan: {mgr.GatheredCount}/{StreetSportsCatalog.MinNeighborsToStart}+";

            _tabMatchLbl.text = en ? "Pickup Match" : "Mahalle Maçı";
            _tabBoardLbl.text = en ? "Leaderboard" : "Sıralama";
            _tabCrewLbl.text = en ? "Neighbors" : "Komşular";

            SetButtonTint(_tabMatchBtn, _activeTab == 0 ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);
            SetButtonTint(_tabBoardBtn, _activeTab == 1 ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);
            SetButtonTint(_tabCrewBtn, _activeTab == 2 ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);

            bool matchTab = _activeTab == 0;
            _ruleButtonsRow.SetActive(matchTab);
            _matchActionsRow.SetActive(matchTab);

            _sb.Length = 0;
            if (_activeTab == 0)
            {
                BuildMatchTabBody(mgr, en);
            }
            else if (_activeTab == 1)
            {
                BuildLeaderboardBody(mgr, en);
            }
            else
            {
                BuildNeighborsBody(mgr, en);
            }

            string body = _sb.ToString();
            if (body != _lastBodyStr)
            {
                _lastBodyStr = body;
                _bodyText.text = body;
            }

            if (!string.IsNullOrEmpty(mgr.LastEventText))
            {
                _statusFooterText.text = mgr.LastEventText;
            }
        }

        private void BuildMatchTabBody(StreetSportsManager mgr, bool en)
        {
            SetButtonTint(_ruleKaleBtn, mgr.ActiveRuleSet == StreetMatchRuleSet.KaleKale ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);
            SetButtonTint(_ruleCornerBtn, mgr.ActiveRuleSet == StreetMatchRuleSet.ThreeCornersPenalty ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);
            SetButtonTint(_ruleTekBtn, mgr.ActiveRuleSet == StreetMatchRuleSet.TekKale ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceSoft);

            _startMatchLbl.text = en ? "Start Pickup" : "Maça Başla";
            _tournamentLbl.text = mgr.ActiveTournamentRound == 2
                ? (en ? "Play Final!" : "Finali Oyna!")
                : (en ? "Weekly Cup" : "Haftalık Turnuva");
            _apologizeLbl.text = en ? "Apologize (Ball)" : "Topu Geri Al";
            _apologizeBtn.gameObject.SetActive(mgr.IsBallConfiscated);

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool canPlay = mgr.CanStartPickupGame(out _, out string refusal);

            _sb.Append(en ? "Selected Rule: " : "Seçili Kural: ")
               .AppendLine(StreetSportsCatalog.GetRuleName(mgr.ActiveRuleSet, en));
            _sb.Append(en ? "Status: " : "Durum: ")
               .AppendLine(canPlay ? (en ? "Ready to kick off!" : "Maça hazır, kadrolar tamam!") : refusal);
            _sb.AppendLine();

            if (d != null)
            {
                _sb.Append(en ? "Your Record: " : "Senin Karnen: ")
                   .Append(d.streetSportsWins).Append(en ? "W / " : "G / ")
                   .Append(d.streetSportsDraws).Append(en ? "D / " : "B / ")
                   .Append(d.streetSportsLosses).Append(en ? "L · Goals: " : "M · Gol: ")
                   .Append(d.streetSportsGoalsScored)
                   .Append(en ? " · Rank #" : " · Sıra #").AppendLine(mgr.GetPlayerLeaderboardRank().ToString());
                _sb.Append(en ? "Weekly Cups Won: " : "Haftalık Kupa: ")
                   .Append(d.streetSportsTournamentsWon)
                   .Append(en ? " · Casual Payout Cap: 40–200 ₺" : " · Mahalle Primi: 40–200 ₺")
                   .AppendLine();
            }

            _sb.AppendLine();
            _sb.AppendLine(en
                ? "Mahalle Rules:\n• Gather after school/evening (15:00–22:30) or weekends (10:00–22:30).\n• No pickup games late at night or in the rain.\n• Watch neighbor windows & yards — broken glass costs a fine & reputation!"
                : "Mahalle Kuralları:\n• Okul sonrası/akşam (15:00–22:30) veya hafta sonu (10:00–22:30) toplanılır.\n• Gece yarısı veya yağmurda sokak maçı olmaz.\n• Komşu camı ve bahçesine dikkat — cam/bahçe cezası ve saygınlık düşüşü olur!");
        }

        private void BuildLeaderboardBody(StreetSportsManager mgr, bool en)
        {
            int count = mgr.GetLeaderboard(_boardBuffer);
            _sb.AppendLine(en ? "RANK  PLAYER              PTS   W   GOALS" : "SIRA  OYUNCU              PUAN  G   GOL");
            _sb.AppendLine("------------------------------------------------");
            for (int i = 0; i < count; i++)
            {
                StreetLeaderboardRow r = _boardBuffer[i];
                _sb.Append(i + 1).Append(".    ");
                _sb.Append(r.Name);
                int pad = Mathf.Max(2, 20 - r.Name.Length);
                for (int p = 0; p < pad; p++) _sb.Append(' ');
                _sb.Append(r.Points).Append("     ").Append(r.Wins).Append("   ").Append(r.Goals);
                if (r.IsPlayer) _sb.Append(en ? "  <-- YOU" : "  <-- SEN");
                _sb.AppendLine();
            }
        }

        private void BuildNeighborsBody(StreetSportsManager mgr, bool en)
        {
            for (int i = 0; i < StreetSportsCatalog.Neighbors.Length; i++)
            {
                StreetNeighborProfile p = StreetSportsCatalog.Neighbors[i];
                StreetSportsNeighborSaveEntry st = mgr.GetNeighborState(p.Id);
                int fr = st != null ? st.friendship : 0;
                int rv = st != null ? st.rivalry : 0;
                int gp = st != null ? st.gamesPlayed : 0;
                _sb.Append(p.DisplayName).Append(" (").Append(en ? p.NicknameEn : p.NicknameTr).Append(") · ")
                   .Append(en ? "Skill " : "Yetenek ").Append(p.Skill).Append(" · ")
                   .Append(en ? "Friend " : "Dostluk ").Append(fr).Append(" · ")
                   .Append(en ? "Rival " : "Rekabet ").Append(rv).Append(" · ")
                   .Append(gp).AppendLine(en ? " games" : " maç");
            }
        }

        private static GameObject CreatePanelBox(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return go;
        }

        private static Button CreateRowButton(
            string name,
            Transform parent,
            float minX,
            float maxX,
            string label,
            Color bgColor,
            out Text outLabel,
            System.Action onClick,
            bool darkInk = false)
        {
            Button btn = OurWorldUiKit.CreatePillButton(
                name, parent, label, 15, bgColor,
                darkInk ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary,
                OurWorldUiKit.BorderSubtle, out outLabel, onClick);
            RectTransform rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return btn;
        }

        private static void SetButtonTint(Button btn, Color col)
        {
            if (btn == null || btn.targetGraphic == null) return;
            btn.targetGraphic.color = col;
        }
    }
}
