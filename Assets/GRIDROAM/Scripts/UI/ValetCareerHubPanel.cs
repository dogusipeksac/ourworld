using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// VIP Valet Career, Upgrades &amp; Cosmetic Flair Hub (Kuzey Plaza AVM Valet):
    /// - Shows Valet Mastery Level (Lv.1–10), Delivered Cars, 5-Star Perfect Parks, Total Valet Earnings &amp; 1-tap GPS to Valet Kiosk
    /// - 3 In-Game Money Upgrades: Digital Park Sensor (380 ₺), VIP Valet Radio (650 ₺), Red Carpet Welcome (1,200 ₺)
    /// - 1 Purely Cosmetic Micro-IAP: VIP Gold Valet Tuxedo &amp; Keychain (₺9,99 — zero pay-to-win!)
    /// </summary>
    public sealed class ValetCareerHubPanel : MonoBehaviour
    {
        public static ValetCareerHubPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private UiShell _shell;

        private static bool IsEn => LocalizationService.IsEnglish;

        public static ValetCareerHubPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_ValetCareerHub");
            return go.AddComponent<ValetCareerHubPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnDisable()
        {
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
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
            PlayerModeController.Instance?.SetModalLock(this, true);
            RefreshAll();
            GameFeelAudio.PlayUiClick();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _shell?.Root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        private static readonly Color Violet = new Color(.66f, .54f, .98f);

        private void BuildUi() => _shell = UiShell.Create(transform, "ValetCareer", 196, new Vector2(1380f, 850f), OurWorldIconId.UiParking, Violet, Close, 3, 320f);

        private void TryBuyUpgrade(int which)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (which == 0)
            {
                if (d.hasValetParkSensor) { ShowFooter(IsEn ? "Already installed!" : "Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(380)) { ShowFooter(IsEn ? "You need 380 ₺!" : "380 ₺ gerekiyor!"); return; }
                d.hasValetParkSensor = true;
                ShowFooter(IsEn ? "📱 Park sensor installed! Parking score is 18% higher." : "📱 Park sensörü kuruldu! Park puanın %18 arttı.");
            }
            else if (which == 1)
            {
                if (d.hasValetVipRadio) { ShowFooter(IsEn ? "Already installed!" : "Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(650)) { ShowFooter(IsEn ? "You need 650 ₺!" : "650 ₺ gerekiyor!"); return; }
                d.hasValetVipRadio = true;
                ShowFooter(IsEn ? "🦺 VIP radio installed! Luxury cars will come more often." : "🦺 VIP telsiz kuruldu! Lüks araçlar daha sık gelecek.");
            }
            else
            {
                if (d.hasValetRedCarpet) { ShowFooter(IsEn ? "Already installed!" : "Zaten kurulu!"); return; }
                if (!SaveManager.Instance.TrySpend(1200)) { ShowFooter(IsEn ? "You need 1,200 ₺!" : "1.200 ₺ gerekiyor!"); return; }
                d.hasValetRedCarpet = true;
                ShowFooter(IsEn ? "☂️ Red carpet laid! Tips are 25% higher." : "☂️ Kırmızı halı serildi! Bahşişler %25 arttı.");
            }
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (_shell == null) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            ValetParkingJob.GetValetCareerLevel(out int lv, out int cxp, out int nxp);
            _shell.Title.text = en ? "Valet Career" : "Vale Kariyeri";
            _shell.Sub.text = en ? $"{(d != null ? d.valetTotalDelivered : 0)} cars delivered, {(d != null ? d.valetPerfectParks : 0)} perfect" : $"{(d != null ? d.valetTotalDelivered : 0)} araç teslim, {(d != null ? d.valetPerfectParks : 0)} kusursuz park";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.Clear();

            _shell.Add(new UiArt.Tile
            {
                Photo = "valet", Icon = OurWorldIconId.UiParking, Accent = Violet, PictureHeight = 156f, Title = en ? $"Level {lv}" : $"Seviye {lv}", Line = $"{cxp}/{nxp} XP",
                Progress = nxp > 0 ? cxp / (float)nxp : 1f, Status = new UiArt.Chip($"★ {(d != null ? d.transportValetRating : 4f):0.0}", null, OurWorldUiKit.AccentGold),
                Value = lv > 1 ? new UiArt.Chip(en ? $"Tips +{(lv - 1) * 6}%" : $"Bahşiş +%{(lv - 1) * 6}", OurWorldIconId.UiCoins) : (UiArt.Chip?)null,
                Button = en ? "Show on Map" : "Haritada Göster", ButtonColor = Violet, OnButton = () =>
                {
                    PhonePanelController.Instance?.SetCustomWaypoint(ValetParkingJob.StandPosition);
                    Close();
                }
            });
            Gear(0, OurWorldIconId.ShopPhone, "Park Sensörü", "Park Sensor", "Park puanı +%18", "Parking score +18%", 380, d != null && d.hasValetParkSensor);
            Gear(1, OurWorldIconId.UiChat, "VIP Telsiz", "VIP Radio", "Lüks araçlar daha sık gelir", "Luxury cars come more often", 650, d != null && d.hasValetVipRadio);
            Gear(2, OurWorldIconId.DecorRug, "Kırmızı Halı", "Red Carpet", "Bahşişler +%25", "Tips +25%", 1200, d != null && d.hasValetRedCarpet);

            OurWorldIapManager iap = OurWorldIapManager.Instance;
            bool vipMaster = OurWorldIapManager.HasSimValetVip;
            OurWorldIapProductSpec vipSpec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimValetVipId);
            string vipPrice = iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.SimValetVipId) : (en ? vipSpec.FallbackPriceEn : vipSpec.FallbackPriceTr);
            _shell.Add(new UiArt.Tile
            {
                Name = "SimValetVip", Icon = OurWorldIconId.UiCrown, Accent = OurWorldUiKit.AccentGold, PictureHeight = 156f,
                Title = en ? vipSpec.TitleEn : vipSpec.TitleTr, Line = en ? vipSpec.DetailEn : vipSpec.DetailTr, Highlight = !vipMaster, Done = vipMaster,
                Status = new UiArt.Chip(en ? "SPECIAL · STORE" : "ÖZEL · MAĞAZA", OurWorldIconId.UiCrown, OurWorldUiKit.AccentGold),
                Value = vipMaster ? (UiArt.Chip?)null : new UiArt.Chip(vipPrice, OurWorldIconId.UiCrown),
                Button = vipMaster ? (en ? "Active" : "Aktif") : (en ? $"Buy · {vipPrice}" : $"Satın Al · {vipPrice}"),
                ButtonColor = OurWorldUiKit.AccentGold, ButtonOn = !vipMaster, OnButton = () =>
                {
                    OurWorldIapManager mgr = OurWorldIapManager.EnsureInstance();
                    mgr.Buy(OurWorldIapCatalog.SimValetVipId);
                    if (!string.IsNullOrEmpty(mgr.LastStatusMessage)) ShowFooter(mgr.LastStatusMessage);
                    RefreshAll();
                }
            });

            bool owned = OurWorldIapManager.IsOwned(OurWorldIapCatalog.ValetVipTuxedoId);
            if (OurWorldIapManager.IsVisibleInMenus(OurWorldIapCatalog.ValetVipTuxedoId)) _shell.Add(new UiArt.Tile
            {
                Name = "IapTuxedo", Icon = OurWorldIconId.StyleJacketPlain, IconTint = new Color(1f, .86f, .42f), Accent = OurWorldUiKit.AccentGold, PictureHeight = 156f, Title = en ? "Gold Tuxedo" : "Altın Smokin", Line = en ? "Look only, no extra power" : "Sadece görünüş, ek güç vermez",
                Status = new UiArt.Chip(en ? "Special" : "Özel", OurWorldIconId.UiCrown), Done = owned, Button = owned ? (en ? "Owned" : "Sahipsin") : iap != null ? iap.GetLocalizedPrice(OurWorldIapCatalog.ValetVipTuxedoId) : "₺9,99",
                ButtonColor = OurWorldUiKit.AccentGold, ButtonOn = !owned, OnButton = () => OurWorldIapManager.EnsureInstance().Buy(OurWorldIapCatalog.ValetVipTuxedoId)
            });
        }

        private void Gear(int which, OurWorldIconId icon, string tr, string en, string lineTr, string lineEn, int price, bool owned) => _shell.Add(new UiArt.Tile
        {
            Icon = icon, Accent = Violet, PictureHeight = 156f, Title = IsEn ? en : tr, Line = IsEn ? lineEn : lineTr, Done = owned, Highlight = false,
            Value = owned ? (UiArt.Chip?)null : new UiArt.Chip($"{price:N0} ₺", OurWorldIconId.UiCoins),
            Button = owned ? (IsEn ? "Installed" : "Kurulu") : (IsEn ? "Buy" : "Satın Al"), ButtonOn = !owned, ButtonColor = OurWorldUiKit.AccentGold, OnButton = () => TryBuyUpgrade(which)
        });

        private void ShowFooter(string msg) => _shell?.Say(msg);
    }
}
