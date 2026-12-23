using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Phase 3C Mobile-Ergonomic Home Decoration & Real Estate Upgrade Catalog (No:48 Hero House & Aydos Farm).
    /// Displays all 6 commercial Blender furniture/pergola/aquarium/lantern upgrades in a clean 2x3 grid.
    /// </summary>
    public sealed class HomeDecorPanelController : MonoBehaviour
    {
        public static HomeDecorPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private UiShell _shell;

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public static HomeDecorPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_HomeDecorPanel");
            return go.AddComponent<HomeDecorPanelController>();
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

        private void OnDisable()
        {
            if (IsOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (_shell == null) BuildUi();
            IsOpen = true;
            _shell.Root.SetActive(true);
            _shell.Say("");
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, true);
            }
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shell?.Root.SetActive(false);
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            GameFeelAudio.PlayUiClick();
        }

        private static readonly OurWorldIconId[] Icons =
        {
            OurWorldIconId.DecorSofa, OurWorldIconId.DecorTv, OurWorldIconId.DecorAquarium, OurWorldIconId.DecorBookshelf, OurWorldIconId.DecorRug, OurWorldIconId.DecorMangal
        };
        private static readonly Color[] Tints =
        {
            OurWorldUiKit.AccentCoral, OurWorldUiKit.AccentSky, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentGold, new Color(.80f, .46f, .66f), OurWorldUiKit.AccentGreen
        };

        private void BuildUi() => _shell = UiShell.Create(transform, "HomeDecor", 194, new Vector2(1340f, 840f), OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentTeal, Close, 3, 330f);

        private void RefreshAll()
        {
            if (_shell == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _shell.Title.text = en ? "Decorate Your Home" : "Evini Döşe";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.Clear();
            int owned = 0;
            for (int i = 0; i < HomeDecorManager.Catalog.Length; i++)
            {
                int idx = i;
                HomeDecorCatalogItem item = HomeDecorManager.Catalog[i];
                bool have = HomeDecorManager.IsUnlocked(item.Id);
                if (have) owned++;
                _shell.Add(new UiArt.Tile
                {
                    Name = "DecorItem_" + i, Icon = Icons[i % Icons.Length], Accent = Tints[i % Tints.Length], PictureHeight = 178f, Title = en ? item.NameEn : item.NameTr, Line = FirstSentence(en ? item.DescEn : item.DescTr), LineSize = 16, Done = have,
                    Value = have ? (UiArt.Chip?)null : new UiArt.Chip($"{item.CostTl:N0} ₺", OurWorldIconId.UiCoins),
                    Button = have ? (en ? "In Your Home" : "Evinde") : (en ? "Buy" : "Satın Al"), ButtonOn = !have, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () =>
                    {
                        if (HomeDecorManager.Instance == null) return;
                        HomeDecorManager.Instance.TryBuyUpgrade((HomeDecorUpgradeId)idx, out string msg);
                        _shell.Say(msg);
                        RefreshAll();
                    }
                });
            }
            _shell.Sub.text = en ? $"{owned}/{HomeDecorManager.Catalog.Length} pieces placed" : $"{owned}/{HomeDecorManager.Catalog.Length} parça yerleştirildi";
        }

        private static string FirstSentence(string s)
        {
            int i = s == null ? -1 : s.IndexOfAny(new[] { '.', '!', '\n', '·', '(' });
            return i > 8 ? s.Substring(0, i).Trim() : s;
        }
    }
}
