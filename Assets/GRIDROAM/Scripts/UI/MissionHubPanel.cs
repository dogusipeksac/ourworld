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

        private UiShell _shell;
        private Button _cancelActiveBtn;
        private Text _cancelActiveBtnLabel;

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
            if (_shell == null) BuildUi();
            _activeTab = Mathf.Clamp(tabIndex, 0, 3);
            _isOpen = true;
            _shell.Root.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();
            _toTop = true;
            RefreshView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _shell?.Root.SetActive(false);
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

        private bool _toTop;

        private void BuildUi()
        {
            _shell = UiShell.Create(transform, "MissionHub", 162, new Vector2(1400f, 870f), OurWorldIconId.UiTarget, OurWorldUiKit.AccentGold, Close, 3, 322f,
                new[] { OurWorldIconId.UiStory, OurWorldIconId.WeaponPistol, OurWorldIconId.CarSedan, OurWorldIconId.TrophyStar }, tab => { _activeTab = tab; _toTop = true; RefreshView(); });
            _cancelActiveBtn = OurWorldUiKit.CreatePillButton("BtnCancelActiveMission", _shell.Card, string.Empty, 18, new Color(.62f, .18f, .22f), OurWorldUiKit.TextPrimary, Color.clear, out _cancelActiveBtnLabel, () =>
            {
                MissionManager.Instance?.CancelActiveMission(notifyToast: true);
                RefreshView();
            });
            var r = (RectTransform)_cancelActiveBtn.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, 0f);
            r.anchoredPosition = new Vector2(0f, 6f); r.sizeDelta = new Vector2(280f, 44f);
        }

        public void RefreshView()
        {
            if (_shell == null) return;
            bool en = LocalizationService.IsEnglish;
            MissionManager mm = MissionManager.Instance;
            List<MissionData> all = mm != null && mm.Catalog != null && mm.Catalog.missions != null ? mm.Catalog.missions : new List<MissionData>();
            bool hasActive = mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam;
            int done = 0, gold = 0;
            MissionData next = null;
            foreach (MissionData m in all)
            {
                if (m == null) continue;
                if (SaveManager.Instance != null && SaveManager.Instance.IsMissionCompleted(m.missionId)) done++;
                else if (next == null) next = m;
                if (MissionGameplayDirector.GetBestMedal(m.missionId) == MissionGameplayDirector.MedalGold) gold++;
            }

            _shell.Title.text = en ? "Missions" : "Görevler";
            _shell.Sub.text = (en ? $"{done}/{all.Count} completed" : $"{done}/{all.Count} tamamlandı") + (gold > 0 ? (en ? $", {gold} gold medals" : $", {gold} altın madalya") : "");
            _shell.SetMoney(SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0);
            _shell.SetTabs(_activeTab, en ? "Story" : "Hikâye", en ? "Action" : "Aksiyon", en ? "Driving" : "Sürüş", en ? "Adventure" : "Macera");
            _cancelActiveBtn.gameObject.SetActive(hasActive);
            _cancelActiveBtnLabel.text = en ? "Leave Active Mission" : "Aktif Görevi Bırak";

            _shell.Clear(_toTop);
            _toTop = false;
            MissionData hero = hasActive ? mm.ActiveMission : next;
            if (_activeTab == 0 && hero != null) BuildMissionCard(hero, all.IndexOf(hero) + 1, true, en);
            int shown = 0;
            for (int i = 0; i < all.Count; i++)
            {
                MissionData m = all[i];
                if (m == null || (_activeTab == 0 && hero == m) || !MatchesTab(m, _activeTab)) continue;
                BuildMissionCard(m, i + 1, false, en);
                shown++;
            }
            _shell.Say(shown == 0 && hero == null ? (en ? "No missions here yet." : "Burada henüz görev yok.") : "");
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

        private void BuildMissionCard(MissionData mission, int number, bool hero, bool en)
        {
            MissionManager mm = MissionManager.Instance;
            bool active = mm != null && mm.ActiveMission == mission && !mm.IsInFreeRoam;
            bool completed = SaveManager.Instance != null && SaveManager.Instance.IsMissionCompleted(mission.missionId);
            int medal = MissionGameplayDirector.GetBestMedal(mission.missionId);
            AnalyzeMissionTraits(mission, out bool combat, out bool police, out bool stealth, out bool drive, out bool sport, out bool choices);

            OurWorldIconId icon = combat ? OurWorldIconId.WeaponPistol : police ? OurWorldIconId.PoliceBadge : sport ? OurWorldIconId.TrophyStar : stealth ? OurWorldIconId.StyleSunglasses
                : drive ? OurWorldIconId.CarSedan : choices ? OurWorldIconId.UiChat : OurWorldIconId.UiStory;
            string first = mission.steps != null && mission.steps.Count > 0 && mission.steps[0] != null ? LocalizationService.Tr(mission.steps[0].objectiveKey, string.Empty) : string.Empty;
            int reward = completed ? Mathf.Max(50, Mathf.RoundToInt(mission.rewardMoney * 0.50f)) : Mathf.Max(100, mission.rewardMoney);
            string title = LocalizationService.Tr(mission.titleKey, mission.missionId);
            string[] medals = en ? new[] { "", "Bronze", "Silver", "Gold" } : new[] { "", "Bronz", "Gümüş", "Altın" };
            Color[] metal = { Color.white, new Color(.86f, .55f, .32f), new Color(.80f, .86f, .92f), OurWorldUiKit.AccentGold };

            _shell.Add(new UiArt.Tile
            {
                Name = "MissionRow_" + mission.missionId, Photo = PhotoFor(mission, combat || police || stealth, number), Icon = icon, PictureHeight = 156f, LineSize = 16, TitleSize = 21,
                Accent = active ? OurWorldUiKit.AccentTeal : combat || police ? OurWorldUiKit.AccentCoral : OurWorldUiKit.AccentGold, Highlight = hero || active, Done = completed,
                Title = $"{number}. {title}", Line = first,
                Status = active ? new UiArt.Chip(en ? "Active" : "Aktif", null, OurWorldUiKit.AccentTeal) : hero ? new UiArt.Chip(en ? "Next" : "Sıradaki", null, OurWorldUiKit.AccentGold)
                    : medal > 0 ? new UiArt.Chip(medals[Mathf.Clamp(medal, 0, 3)], OurWorldIconId.TrophyStar, metal[Mathf.Clamp(medal, 0, 3)]) : (UiArt.Chip?)null,
                Value = new UiArt.Chip($"+{reward} ₺", OurWorldIconId.UiCoins),
                Button = active ? (en ? "Go to Target" : "Hedefe Git") : completed ? (en ? "Play Again" : "Tekrar Oyna") : (en ? "Start" : "Başla"), ButtonColor = active ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold, OnButton = () => HandleInstantPlayMission(mission),
                Button2 = en ? "Show Route" : "Yol Göster", Button2Color = new Color(.16f, .42f, .60f), OnButton2 = () => HandlePinMissionRoute(mission, title)
            });
        }

        // Where the mission starts decides its picture; night shots for action missions.
        private static readonly (float x, float z, string key)[] Places =
        {
            (6, 4, "street"), (-41, -18, "football"), (-41, -66, "basketball"), (-16, -40, "volleyball"), (-116, -58, "mall"), (121, 20, "workshop"), (-6, 248, "metro"), (0, 130, "clock"), (236, -138, "castle")
        };

        private static string PhotoFor(MissionData m, bool action, int number)
        {
            if (m.steps != null)
                foreach (MissionStepData s in m.steps)
                    if (s != null && s.stepType == MissionStepType.SwimAtPool) return "pool";
            if (action) return number % 3 == 0 ? "night_race" : number % 3 == 1 ? "night" : "parkour_street";
            WorldAnchor a = null;
            if (m.steps != null)
                for (int i = 0; i < m.steps.Count && a == null; i++)
                    if (m.steps[i] != null && !string.IsNullOrEmpty(m.steps[i].targetAnchorId)) a = WorldAnchorRegistry.Get(m.steps[i].targetAnchorId);
            string best = null;
            if (a != null)
            {
                float d = 45f * 45f;
                Vector3 p = a.transform.position;
                foreach (var (x, z, key) in Places)
                {
                    float q = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                    if (q < d) { d = q; best = key; }
                }
            }
            string[] rest = { "square", "bazaar", "park", "bridge", "cafe", "drive", "mosque", "home", "lighthouse", "ferry", "market" };
            return best == null || best == "street" ? rest[number % rest.Length] : best;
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
