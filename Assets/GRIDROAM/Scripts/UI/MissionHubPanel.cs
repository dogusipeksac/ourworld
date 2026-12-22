using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship 1-Tap Open-World Mission Hub ("Görev Merkezi"):
    /// Lets players browse, pin GPS routes to, replay for Gold Medals, or instant-launch ("▶ Hemen Başla")
    /// all 38 story, gang-action, driving, and tournament missions across 4 categorized tabs.
    /// </summary>
    public sealed class MissionHubPanel : MonoBehaviour
    {
        public static MissionHubPanel Instance { get; private set; }

        private GameObject _root;
        private RectTransform _content;
        private Text _titleText;
        private Text _statsHeaderText;
        private Text _footerText;
        private Button _cancelActiveBtn;
        private Text _cancelActiveBtnLabel;
        private readonly Button[] _tabBtns = new Button[4];
        private readonly Text[] _tabLabels = new Text[4];
        private readonly List<GameObject> _spawnedRows = new List<GameObject>();

        private int _activeTab;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_MissionHubPanel");
            DontDestroyOnLoad(go);
            go.AddComponent<MissionHubPanel>();
        }

        public static MissionHubPanel EnsureInstance()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("OurWorld_MissionHubPanel");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<MissionHubPanel>();
            }
            return Instance;
        }

        public static void OpenToTab(int tabIndex = 0)
        {
            if (MainMenuController.IsMenuActive) return;
            MissionManager mm = MissionManager.Instance;
            if (mm != null && (mm.IsDialoguePlaying || mm.IsFailed)) return;
            EnsureInstance().Show(tabIndex);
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

        private void OnDestroy()
        {
            if (_isOpen) PlayerModeController.Instance?.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        public void Show(int tabIndex = 0)
        {
            if (_root == null) BuildUi();
            _activeTab = Mathf.Clamp(tabIndex, 0, 3);
            _isOpen = true;
            _root.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
            RefreshView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null) _root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (_isOpen && kb.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (!_isOpen && kb.jKey.wasPressedThisFrame && !MainMenuController.IsMenuActive)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                MissionManager mm = MissionManager.Instance;
                if (pm != null && !pm.IsModalLocked && (mm == null || (!mm.IsDialoguePlaying && !mm.IsFailed)))
                {
                    Show(_activeTab);
                }
            }
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            GameObject cGo = new GameObject("Canvas_MissionHub", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 162;
            OurWorldUiKit.ApplyResponsiveScaler(cGo.GetComponent<CanvasScaler>());

            _root = new GameObject("MissionHubScrim", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(cGo.transform, false);
            RectTransform srt = (RectTransform)_root.transform;
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            _root.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            GameObject card = new GameObject("MissionHubCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(1360f, 850f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.60f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, 150f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.98f, 0.78f, 0.28f, 0.44f));

            _titleText = OurWorldUiKit.CreateText("Title", card.transform, "GÖREV & HİKÂYE MERKEZİ", 28, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _titleText.resizeTextForBestFit = true;
            _titleText.resizeTextMinSize = 18;
            _titleText.resizeTextMaxSize = 28;
            RectTransform trt = _titleText.rectTransform;
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(32f, -18f);
            trt.sizeDelta = new Vector2(-560f, 48f);

            _statsHeaderText = OurWorldUiKit.CreateText("StatsSummary", card.transform, string.Empty, 19, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight);
            _statsHeaderText.resizeTextForBestFit = true;
            _statsHeaderText.resizeTextMinSize = 13;
            _statsHeaderText.resizeTextMaxSize = 20;
            RectTransform shrt = _statsHeaderText.rectTransform;
            shrt.anchorMin = shrt.anchorMax = shrt.pivot = new Vector2(1f, 1f);
            shrt.anchoredPosition = new Vector2(-94f, -20f);
            shrt.sizeDelta = new Vector2(450f, 44f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("BtnClose", card.transform, OurWorldUiKit.IconClose, 54f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, Close);
            RectTransform clrt = (RectTransform)closeBtn.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-24f, -18f);

            // 4 Illustrated Filter Tabs
            GameObject tabRow = new GameObject("TabRow", typeof(RectTransform));
            tabRow.transform.SetParent(card.transform, false);
            RectTransform tabRt = (RectTransform)tabRow.transform;
            tabRt.anchorMin = new Vector2(0f, 1f);
            tabRt.anchorMax = new Vector2(1f, 1f);
            tabRt.pivot = new Vector2(0.5f, 1f);
            tabRt.anchoredPosition = new Vector2(0f, -80f);
            tabRt.sizeDelta = new Vector2(-60f, 58f);
            HorizontalLayoutGroup thlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            thlg.spacing = 12f;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true;
            thlg.childForceExpandHeight = true;

            OurWorldIconId[] tabIcons =
            {
                OurWorldIconId.TrophyStar,
                OurWorldIconId.WeaponPistol,
                OurWorldIconId.RaceFlag,
                OurWorldIconId.SportFootball
            };

            for (int i = 0; i < 4; i++)
            {
                int tab = i;
                _tabBtns[i] = OurWorldUiKit.CreatePillButton($"MissionTab_{i}", tabRow.transform, string.Empty, 17,
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _tabLabels[i], () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        _activeTab = tab;
                        RefreshView();
                    });
                OurWorldItemIcons.AttachLeftIconBadge(_tabBtns[i].transform, OurWorldItemIcons.Get(tabIcons[i]), 36f, 10f, new Color(1f, 1f, 1f, 0.22f));
                _tabLabels[i].alignment = TextAnchor.MiddleLeft;
                _tabLabels[i].rectTransform.offsetMin = new Vector2(52f, 2f);
                _tabLabels[i].rectTransform.offsetMax = new Vector2(-8f, -2f);
            }

            // Scrollable Mission Cards Area
            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image));
            scrollGo.transform.SetParent(card.transform, false);
            RectTransform scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = Vector2.zero;
            scRt.anchorMax = Vector2.one;
            scRt.offsetMin = new Vector2(28f, 68f);
            scRt.offsetMax = new Vector2(-28f, -148f);
            scrollGo.GetComponent<Image>().color = Color.clear;

            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 38f;

            GameObject vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vp.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = (RectTransform)vp.transform;
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;
            sr.viewport = vpRt;

            GameObject cont = new GameObject("Content", typeof(RectTransform));
            cont.transform.SetParent(vp.transform, false);
            _content = (RectTransform)cont.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = new Vector2(0f, 600f);
            sr.content = _content;

            VerticalLayoutGroup vlg = cont.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(4, 4, 4, 16);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = cont.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Footer tip + Cancel Active Mission button
            _footerText = OurWorldUiKit.CreateText("Footer", card.transform, string.Empty, 16, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            RectTransform frt = _footerText.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0f, 0f);
            frt.anchoredPosition = new Vector2(32f, 16f);
            frt.sizeDelta = new Vector2(-340f, 40f);

            _cancelActiveBtn = OurWorldUiKit.CreatePillButton("BtnCancelActiveMission", card.transform, string.Empty, 17,
                new Color(0.58f, 0.16f, 0.20f, 0.94f), OurWorldUiKit.TextPrimary, new Color(0.95f, 0.36f, 0.38f, 0.65f),
                out _cancelActiveBtnLabel, () =>
                {
                    MissionManager.Instance?.CancelActiveMission(notifyToast: true);
                    RefreshView();
                });
            RectTransform cart = (RectTransform)_cancelActiveBtn.transform;
            cart.anchorMin = cart.anchorMax = cart.pivot = new Vector2(1f, 0f);
            cart.anchoredPosition = new Vector2(-28f, 12f);
            cart.sizeDelta = new Vector2(270f, 46f);

            _root.SetActive(false);
        }

        private void ClearRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null) Destroy(_spawnedRows[i]);
            }
            _spawnedRows.Clear();
        }

        public void RefreshView()
        {
            if (_root == null) return;
            ClearRows();

            bool en = LocalizationService.IsEnglish;
            MissionManager mm = MissionManager.Instance;
            List<MissionData> allMissions = (mm != null && mm.Catalog != null && mm.Catalog.missions != null)
                ? mm.Catalog.missions
                : new List<MissionData>();

            _titleText.text = en ? "🎯 MISSION & STORY HUB" : "🎯 GÖREV & HİKÂYE MERKEZİ";
            _footerText.text = en
                ? "💡 Drift, Near-Miss & KO Adrenaline combos pay instant cash + Gold Medal (+40%) bonuses! (Shortcut: J)"
                : "💡 Görevde Makas, Drift ve Nakavt komboları anlık para + 🥇 Altın Madalya (%40 ek ödül) kazandırır! (Kısayol: J)";

            string[] trTabs = { "Hikâye & Sıradaki", "Aksiyon & Çete", "Hız & Sevkiyat", "Turnuva & Macera" };
            string[] enTabs = { "Story & Next Up", "Action & Syndicate", "Speed & Delivery", "Sports & Adventure" };
            for (int i = 0; i < 4; i++)
            {
                bool active = i == _activeTab;
                _tabLabels[i].text = en ? enTabs[i] : trTabs[i];
                _tabLabels[i].color = active ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;
                Image img = _tabBtns[i].GetComponent<Image>();
                if (img != null) img.color = active ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceBg;
            }

            bool hasActiveMission = mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam;
            _cancelActiveBtn.gameObject.SetActive(hasActiveMission);
            if (hasActiveMission)
            {
                _cancelActiveBtnLabel.text = en ? "✕ Cancel Active Mission" : "✕ Aktif Görevi Bırak";
            }

            int completedCount = 0;
            int goldCount = 0;
            MissionData recommendedNext = null;
            for (int i = 0; i < allMissions.Count; i++)
            {
                MissionData m = allMissions[i];
                if (m == null) continue;
                bool done = SaveManager.Instance != null && SaveManager.Instance.IsMissionCompleted(m.missionId);
                if (done) completedCount++;
                else if (recommendedNext == null) recommendedNext = m;
                if (MissionGameplayDirector.GetBestMedal(m.missionId) == MissionGameplayDirector.MedalGold) goldCount++;
            }

            int money = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0;
            _statsHeaderText.text = en
                ? $"Completed: {completedCount}/{allMissions.Count}  ·  🥇 {goldCount}  ·  ₺ {money}"
                : $"Tamamlanan: {completedCount}/{allMissions.Count}  ·  🥇 {goldCount}  ·  ₺ {money}";

            // Hero Featured Card on Tab 0 for the next uncompleted mission (or active mission)
            MissionData heroMission = hasActiveMission ? mm.ActiveMission : recommendedNext;
            if (_activeTab == 0 && heroMission != null)
            {
                int heroIdx = allMissions.IndexOf(heroMission) + 1;
                BuildMissionCard(heroMission, heroIdx, allMissions.Count, isHeroFeatured: true, en: en);
            }

            int shown = 0;
            for (int i = 0; i < allMissions.Count; i++)
            {
                MissionData m = allMissions[i];
                if (m == null) continue;
                if (_activeTab == 0 && heroMission == m) continue; // Already shown in hero slot at top
                if (!MatchesTab(m, _activeTab)) continue;

                BuildMissionCard(m, i + 1, allMissions.Count, isHeroFeatured: false, en: en);
                shown++;
            }

            if (shown == 0 && (_activeTab != 0 || heroMission == null))
            {
                GameObject empty = new GameObject("EmptyNote", typeof(RectTransform));
                empty.transform.SetParent(_content, false);
                LayoutElement le = empty.AddComponent<LayoutElement>();
                le.preferredHeight = 90f;
                Text t = OurWorldUiKit.CreateText("Lbl", empty.transform,
                    en ? "No missions available in this category yet." : "Bu kategoride henüz görev bulunamadı.",
                    20, FontStyle.Italic, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);
                t.rectTransform.anchorMin = Vector2.zero;
                t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = Vector2.zero;
                t.rectTransform.offsetMax = Vector2.zero;
                _spawnedRows.Add(empty);
            }

            _content.anchoredPosition = Vector2.zero;
        }

        private static bool MatchesTab(MissionData m, int tab)
        {
            AnalyzeMissionTraits(m, out bool hasCombat, out bool hasPolice, out bool hasStealth,
                out bool hasTimedDrive, out bool hasSportOrSwim, out bool hasChoices);

            bool isCh78OrGang = m.missionId.StartsWith("m2", StringComparison.Ordinal) ||
                                m.missionId.StartsWith("m3", StringComparison.Ordinal) ||
                                hasCombat || hasPolice || hasStealth;

            switch (tab)
            {
                case 0: // All Story & Featured order
                    return true;
                case 1: // Action, Syndicate, Police & Stealth
                    return isCh78OrGang;
                case 2: // Speed, Timed Sprints, Deliveries & Tail
                    return hasTimedDrive;
                case 3: // Sports, Coastal Adventures & Choice Finales
                    return hasSportOrSwim || hasChoices || m.missionId.StartsWith("sb", StringComparison.Ordinal);
                default:
                    return true;
            }
        }

        private static void AnalyzeMissionTraits(
            MissionData m,
            out bool hasCombat,
            out bool hasPolice,
            out bool hasStealth,
            out bool hasTimedDrive,
            out bool hasSportOrSwim,
            out bool hasChoices)
        {
            hasCombat = false;
            hasPolice = false;
            hasStealth = false;
            hasTimedDrive = false;
            hasSportOrSwim = false;
            hasChoices = false;

            if (m == null || m.steps == null) return;
            for (int i = 0; i < m.steps.Count; i++)
            {
                MissionStepData s = m.steps[i];
                if (s == null) continue;
                if (s.stepType == MissionStepType.DefeatHostiles) hasCombat = true;
                if (s.stepType == MissionStepType.EvadePolice) hasPolice = true;
                if (s.stepType == MissionStepType.StealthReach) hasStealth = true;
                if (s.stepType == MissionStepType.DeliverToZone || s.stepType == MissionStepType.TailVehicle ||
                    s.requiresVehicle || s.timeLimitSeconds > 0f || s.stepType == MissionStepType.RideTwoWheeler) hasTimedDrive = true;
                if (s.stepType == MissionStepType.PlaySportMatch || s.stepType == MissionStepType.SwimAtPool) hasSportOrSwim = true;
                if (s.dialogueAsset != null && s.dialogueAsset.choices != null && s.dialogueAsset.choices.Count > 0) hasChoices = true;
            }
        }

        private void BuildMissionCard(MissionData mission, int index1Based, int totalCount, bool isHeroFeatured, bool en)
        {
            MissionManager mm = MissionManager.Instance;
            bool isActive = mm != null && mm.ActiveMission == mission && !mm.IsInFreeRoam;
            bool isCompleted = SaveManager.Instance != null && SaveManager.Instance.IsMissionCompleted(mission.missionId);
            int bestMedal = MissionGameplayDirector.GetBestMedal(mission.missionId);

            AnalyzeMissionTraits(mission, out bool hasCombat, out bool hasPolice, out bool hasStealth,
                out bool hasTimedDrive, out bool hasSportOrSwim, out bool hasChoices);

            GameObject row = new GameObject("MissionRow_" + mission.missionId, typeof(RectTransform), typeof(Image));
            row.transform.SetParent(_content, false);
            _spawnedRows.Add(row);

            LayoutElement le = row.AddComponent<LayoutElement>();
            float cardHeight = isHeroFeatured ? 128f : 108f;
            le.minHeight = cardHeight;
            le.preferredHeight = cardHeight;

            Color bgCol = isActive
                ? new Color(0.101f, 0.258f, 0.385f, 0.96f)
                : (isHeroFeatured
                    ? new Color(0.101f, 0.258f, 0.385f, 0.96f)
                    : OurWorldUiKit.SurfaceBg);
            Color borderCol = isActive
                ? OurWorldUiKit.AccentTeal
                : (isHeroFeatured
                    ? OurWorldUiKit.AccentGold
                    : (isCompleted ? new Color(0.24f, 0.72f, 0.56f, 0.45f) : OurWorldUiKit.BorderSubtle));

            OurWorldUiKit.ApplyRounded(row.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, bgCol);
            OurWorldUiKit.AddHairlineBorder(row.transform, OurWorldUiKit.SubCardOutlineSprite, borderCol);

            // Illustrated Theme Icon on the Left
            OurWorldIconId iconId = hasCombat ? OurWorldIconId.WeaponPistol
                : (hasPolice ? OurWorldIconId.PoliceBadge
                : (hasSportOrSwim ? OurWorldIconId.SportFootball
                : (hasTimedDrive ? OurWorldIconId.RaceFlag
                : (mission.missionId.StartsWith("sb", StringComparison.Ordinal) ? OurWorldIconId.BusinessShop : OurWorldIconId.TrophyStar))));

            Color badgeTint = hasCombat || hasPolice
                ? new Color(0.95f, 0.28f, 0.32f, 0.32f)
                : (isHeroFeatured ? new Color(0.98f, 0.78f, 0.24f, 0.34f) : new Color(0.20f, 0.84f, 0.76f, 0.26f));

            OurWorldItemIcons.AttachLeftIconBadge(row.transform, OurWorldItemIcons.Get(iconId), 64f, 18f, badgeTint);

            // Title + Hero / Status Tag
            string rawTitle = LocalizationService.Tr(mission.titleKey, mission.missionId);
            string prefixTag = isActive
                ? (en ? "▶ ACTIVE NOW · " : "▶ ŞU AN AKTİF · ")
                : (isHeroFeatured
                    ? (en ? "🔥 RECOMMENDED NEXT · " : "🔥 SIRADAKİ ÖNERİLEN · ")
                    : (isCompleted ? "✓ " : string.Empty));

            string medalTag = bestMedal > 0 ? $"   [{MissionGameplayDirector.GetMedalShortBadge(bestMedal)}]" : string.Empty;
            Text titleLbl = OurWorldUiKit.CreateText("Title", row.transform,
                $"{prefixTag}#{index1Based}/{totalCount} · {rawTitle}{medalTag}",
                isHeroFeatured ? 22 : 20, FontStyle.Bold,
                isHeroFeatured || isActive ? OurWorldUiKit.AccentGold : OurWorldUiKit.TextPrimary,
                TextAnchor.MiddleLeft);
            titleLbl.resizeTextForBestFit = true;
            titleLbl.resizeTextMinSize = 14;
            titleLbl.resizeTextMaxSize = isHeroFeatured ? 22 : 20;
            RectTransform trt = titleLbl.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.50f);
            trt.anchorMax = new Vector2(1f, 0.94f);
            trt.offsetMin = new Vector2(98f, 0f);
            trt.offsetMax = new Vector2(-410f, 0f);

            // Subtitle: First Step Preview + Action Trait Badges + Payout
            string firstObj = (mission.steps != null && mission.steps.Count > 0 && mission.steps[0] != null)
                ? LocalizationService.Tr(mission.steps[0].objectiveKey, string.Empty)
                : string.Empty;

            string traits = BuildTraitTags(mission, hasCombat, hasPolice, hasStealth, hasTimedDrive, hasSportOrSwim, hasChoices, en);
            int displayReward = isCompleted
                ? Mathf.Max(50, Mathf.RoundToInt(mission.rewardMoney * 0.50f))
                : Mathf.Max(100, mission.rewardMoney);
            string rewardLabel = isCompleted
                ? (en ? $"Replay +{displayReward} ₺ + Medal Bonus" : $"Tekrar +{displayReward} ₺ + Madalya Bonusu")
                : $"+{displayReward} ₺";

            Text subLbl = OurWorldUiKit.CreateText("Sub", row.transform,
                $"{traits}   ·   💰 {rewardLabel}\n{firstObj}",
                15, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            subLbl.resizeTextForBestFit = true;
            subLbl.resizeTextMinSize = 12;
            subLbl.resizeTextMaxSize = 16;
            RectTransform subRt = subLbl.rectTransform;
            subRt.anchorMin = new Vector2(0f, 0.06f);
            subRt.anchorMax = new Vector2(1f, 0.52f);
            subRt.offsetMin = new Vector2(98f, 0f);
            subRt.offsetMax = new Vector2(-410f, 0f);

            // Button 1: Pin GPS Route ("📍 Rota Çiz")
            MissionData captured = mission;
            string capturedTitle = rawTitle;
            Button routeBtn = OurWorldUiKit.CreatePillButton("BtnRoute", row.transform,
                en ? "📍 GPS Route" : "📍 Rota Çiz", 16,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal,
                out _, () => HandlePinMissionRoute(captured, capturedTitle));
            RectTransform rbrt = (RectTransform)routeBtn.transform;
            rbrt.anchorMin = rbrt.anchorMax = rbrt.pivot = new Vector2(1f, 0.5f);
            rbrt.anchoredPosition = new Vector2(-224f, 0f);
            rbrt.sizeDelta = new Vector2(162f, 54f);

            // Button 2: 1-Tap Instant Launch ("▶ Hemen Başla" / "↻ Tekrar Oyna")
            string playText = isActive
                ? (en ? "⚡ Teleport Step" : "⚡ Hedefe Git")
                : (isCompleted
                    ? (en ? "↻ Replay Now" : "↻ Tekrar Oyna")
                    : (en ? "▶ Play Now" : "▶ Hemen Başla"));
            Color playBg = isActive ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold;

            Button playBtn = OurWorldUiKit.CreatePillButton("BtnPlayNow", row.transform,
                playText, 17, playBg, OurWorldUiKit.InkDark, Color.clear,
                out _, () => HandleInstantPlayMission(captured));
            RectTransform pbrt = (RectTransform)playBtn.transform;
            pbrt.anchorMin = pbrt.anchorMax = pbrt.pivot = new Vector2(1f, 0.5f);
            pbrt.anchoredPosition = new Vector2(-20f, 0f);
            pbrt.sizeDelta = new Vector2(192f, 56f);
        }

        private static string BuildTraitTags(
            MissionData m,
            bool hasCombat,
            bool hasPolice,
            bool hasStealth,
            bool hasTimedDrive,
            bool hasSportOrSwim,
            bool hasChoices,
            bool en)
        {
            List<string> tags = new List<string>(4);
            int stepCount = m.steps != null ? m.steps.Count : 1;
            tags.Add(en ? $"{stepCount} Steps" : $"{stepCount} Aşama");

            if (hasCombat) tags.Add(en ? "⚔️ Brawl" : "⚔️ Çete Dövüşü");
            if (hasPolice) tags.Add(en ? "🚓 Pursuit" : "🚓 Polis Takibi");
            if (hasStealth) tags.Add(en ? "🤫 Stealth" : "🤫 Gizlilik");
            if (hasTimedDrive) tags.Add(en ? "🏎️ Driving" : "🏎️ Sürüş & Hız");
            if (hasSportOrSwim) tags.Add(en ? "🏆 Sport/Sea" : "🏆 Spor/Sahil");
            if (hasChoices) tags.Add(en ? "🎭 Choices" : "🎭 Seçimli Hikâye");

            return string.Join(" · ", tags);
        }

        private void HandlePinMissionRoute(MissionData mission, string displayTitle)
        {
            if (mission == null || mission.steps == null || mission.steps.Count == 0) return;
            MissionManager mm = MissionManager.Instance;
            MissionStepData targetStep = (mm != null && mm.ActiveMission == mission && mm.CurrentStep != null)
                ? mm.CurrentStep
                : mission.steps[0];

            WorldAnchor anchor = targetStep != null && !string.IsNullOrEmpty(targetStep.targetAnchorId)
                ? WorldAnchorRegistry.Get(targetStep.targetAnchorId)
                : null;
            if (anchor == null && !string.IsNullOrEmpty(mission.retryPlayerAnchorId))
            {
                anchor = WorldAnchorRegistry.Get(mission.retryPlayerAnchorId);
            }

            Close();

            if (mm != null && mm.ActiveMission != mission)
            {
                mm.JumpToMissionById(mission.missionId);
            }

            if (anchor != null && PhonePanelController.Instance != null)
            {
                PhonePanelController.Instance.SetCustomWaypoint(anchor.transform.position, displayTitle);
            }
        }

        private void HandleInstantPlayMission(MissionData mission)
        {
            if (mission == null) return;
            MissionManager mm = MissionManager.Instance;
            if (mm == null) return;

            Close();
            mm.StartMissionWithQuickApproach(mission);
        }
    }
}
