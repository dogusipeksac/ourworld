using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship OurWorldUiKit modal for Daily Quests (with 1-tap reward claims)
    /// and 10 Neighborhood Achievements with live progress bars.
    /// Opened directly from the Phone panel or Barber/Mall quick links.
    /// </summary>
    public sealed class DailyQuestsOverlay : MonoBehaviour
    {
        public static DailyQuestsOverlay Instance { get; private set; }

        private UiShell _shell;
        private int _activeTab; // 0 = Daily Quests, 1 = Achievements
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public static DailyQuestsOverlay EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_DailyQuestsOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DailyQuestsOverlay>();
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
            BuildUi();
        }

        private void OnDestroy()
        {
            if (_isOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            if (Instance == this) Instance = null;
        }

        public void Show(int initialTab = 0)
        {
            _activeTab = Mathf.Clamp(initialTab, 0, 1);
            if (_shell == null) BuildUi();
            _isOpen = true;
            _shell.Root.SetActive(true);
            _shell.Say("");
            PlayerModeController.Instance?.SetModalLock(this, true);
            RefreshView();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _shell?.Root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void BuildUi() => _shell = UiShell.Create(transform, "DailyQuests", 195, new Vector2(1240f, 820f), OurWorldIconId.TrophyStar, OurWorldUiKit.AccentGold, () => { GameFeelAudio.PlayUiClick(); Close(); }, 3, 318f,
            new[] { OurWorldIconId.UiCalendar, OurWorldIconId.TrophyStar }, tab => { _activeTab = tab; RefreshView(); });

        private void RefreshView()
        {
            bool en = LocalizationService.IsEnglish;
            int ready = DailyQuestAndAchievementSystem.GetUnclaimedReadyCount();
            AchievementInfo[] achs = DailyQuestAndAchievementSystem.GetAchievements();
            int unlocked = 0;
            for (int i = 0; i < achs.Length; i++) if (achs[i].Unlocked) unlocked++;
            _shell.Title.text = _activeTab == 0 ? (en ? "Daily Quests" : "Günlük Görevler") : (en ? "Achievements" : "Başarımlar");
            _shell.Sub.text = _activeTab == 0
                ? (ready > 0 ? (en ? $"{ready} rewards ready" : $"{ready} ödül hazır") : (en ? "New quests every day" : "Her gün yeni görevler"))
                : (en ? $"{unlocked}/{achs.Length} unlocked" : $"{unlocked}/{achs.Length} açıldı");
            _shell.SetTabs(_activeTab, (en ? "Today" : "Bugün") + (ready > 0 ? $" ({ready})" : ""), (en ? "Achievements" : "Başarımlar") + $" {unlocked}/{achs.Length}");
            _shell.SetMoney(SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0);
            _shell.Clear(true);
            if (_activeTab == 0)
                foreach (DailyQuestInfo q in DailyQuestAndAchievementSystem.GetDailyQuests()) AddQuest(q, en);
            else
                foreach (AchievementInfo a in achs) AddAchievement(a, en);
        }

        private static OurWorldIconId IconFor(string text)
        {
            OurWorldIconId id = OurWorldItemIcons.ResolveIconIdForText(text);
            return id == OurWorldIconId.GenericBag ? OurWorldIconId.TrophyStar : id;
        }

        private void AddQuest(DailyQuestInfo q, bool en)
        {
            int idx = q.Index;
            _shell.Add(new UiArt.Tile
            {
                Name = "Daily_" + idx, Icon = IconFor($"{q.TitleTr} {q.DescTr}"), Accent = q.ReadyToClaim ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentTeal, Highlight = q.ReadyToClaim, PictureHeight = 138f,
                Title = en ? q.TitleEn : q.TitleTr, Line = en ? q.DescEn : q.DescTr, LineSize = 16, Progress = q.Target > 0 ? q.Current / (float)q.Target : 0f,
                Status = new UiArt.Chip($"{Mathf.Min(q.Current, q.Target)}/{q.Target}"), Value = new UiArt.Chip($"+{q.RewardCash} ₺", OurWorldIconId.UiCoins), Done = q.Claimed,
                Button = q.Claimed ? (en ? "Claimed" : "Alındı") : (en ? "Claim Reward" : "Ödülü Al"), ButtonOn = q.ReadyToClaim, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
                {
                    if (DailyQuestAndAchievementSystem.TryClaimDailyQuest(idx)) RefreshView();
                    else GameFeelAudio.PlayUiClick();
                }
            });
        }

        private void AddAchievement(AchievementInfo a, bool en) => _shell.Add(new UiArt.Tile
        {
            Name = "Ach_" + a.Id, Icon = IconFor($"{a.TitleTr} {a.DescTr}"), Accent = a.Unlocked ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentSky, IconTint = a.Unlocked ? Color.white : new Color(.62f, .70f, .78f, .75f), PictureHeight = 160f,
            Title = en ? a.TitleEn : a.TitleTr, Line = en ? a.DescEn : a.DescTr, LineSize = 17, Progress = a.Target > 0 ? a.Current / (float)a.Target : 0f, Done = a.Unlocked, Status = a.Unlocked ? (UiArt.Chip?)null : new UiArt.Chip($"{a.Current}/{a.Target}")
        });
    }
}
