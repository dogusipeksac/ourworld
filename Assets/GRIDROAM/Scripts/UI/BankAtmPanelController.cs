using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Realistic Sultanbeyli Bank &amp; ATM Overlay:
    /// - Savings Account (Deposit / Withdraw, +3% daily interest at 08:00, safe from fines)
    /// - Esnaf Micro-Loans &amp; Credit Score (300–900 Findeks)
    /// - Overdue Rent / Utility Bill Payment
    /// - Quick Neighborhood Services (Stipend, Car Repair+Fuel Voucher, Street Cat Donation)
    /// </summary>
    public sealed class BankAtmPanelController : MonoBehaviour
    {
        public static BankAtmPanelController Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private UiShell _shell;

        private string _bankName = "Kuzeyyaka Mahalle ATM";
        private AtmTerminalInteractable _activeAtm;
        private PlayerModeController _activeMode;

        private static bool IsEn => LocalizationService.IsEnglish;

        public static BankAtmPanelController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_BankAtmPanelController");
            return go.AddComponent<BankAtmPanelController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUi();
        }

        private void OnEnable() => BankEconomyService.OnBankDataChanged += RefreshAll;

        private void OnDisable()
        {
            BankEconomyService.OnBankDataChanged -= RefreshAll;
            if (IsOpen && PlayerModeController.Instance != null)
                PlayerModeController.Instance.SetModalLock(this, false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open(string bankName, AtmTerminalInteractable atm, PlayerModeController mode)
        {
            if (_shell == null) BuildUi();
            _bankName = string.IsNullOrEmpty(bankName) ? "Kuzeyyaka Mahalle ATM" : bankName;
            _activeAtm = atm;
            _activeMode = mode ?? PlayerModeController.Instance;
            IsOpen = true;
            _shell.Root.SetActive(true);
            PlayerModeController.Instance?.SetModalLock(this, true);
            SetFooter(IsEn
                ? "Savings grow 3% every morning."
                : "Bankadaki paran her sabah %3 büyür.");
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

        private void SetFooter(string msg) => _shell?.Say(msg);

        private void BuildUi() => _shell = UiShell.Create(transform, "BankAtm", 192, new Vector2(1380f, 850f), OurWorldIconId.UiBank, OurWorldUiKit.AccentSky, Close, 3, 306f);

        private delegate bool BankCall(int amount, out string message);

        /// <summary>One account card: big number on top, two amounts to tap.</summary>
        private void Money(string photo, OurWorldIconId icon, Color accent, string title, string line, UiArt.Chip? value, string b1, System.Action go1, string b2 = null, System.Action go2 = null, bool on = true, bool done = false, Color? c1 = null)
        {
            _shell.Add(new UiArt.Tile
            {
                Photo = photo, Icon = icon, Accent = accent, PictureHeight = 140f, Title = title, Line = line, Value = value, Done = done,
                Button = b1, OnButton = go1, ButtonOn = on, ButtonColor = c1 ?? accent, Button2 = b2, OnButton2 = go2, Button2Color = accent
            });
        }

        private System.Action Run(BankCall call, int amount) => () => { call(amount, out string m); SetFooter(m); };

        private void RefreshAll()
        {
            if (_shell == null || !_shell.Root.activeSelf) return;
            bool en = IsEn;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int bank = BankEconomyService.BankBalance, loan = BankEconomyService.LoanDebt, bills = d != null ? d.livingCostDebt : 0, limit = BankEconomyService.MaxLoanLimit();
            UiArt.Chip Amount(int v) => new UiArt.Chip($"{v:N0} ₺", OurWorldIconId.UiCoins);
            Color teal = OurWorldUiKit.AccentTeal, sky = OurWorldUiKit.AccentSky, gold = OurWorldUiKit.AccentGold;

            _shell.Title.text = _bankName;
            _shell.Sub.text = en ? $"Credit score {BankEconomyService.CreditScore} ({BankEconomyService.CreditTierLabel(true)})" : $"Kredi notu {BankEconomyService.CreditScore} ({BankEconomyService.CreditTierLabel(false)})";
            _shell.SetMoney(d != null ? d.money : 0);
            _shell.Clear();

            Money(null, OurWorldIconId.UiBank, teal, en ? "Deposit" : "Para Yatır", en ? "Grows 3% every morning" : "Her sabah %3 büyür", Amount(bank),
                "1.000 ₺", Run(BankEconomyService.TryDeposit, 1000), en ? "All" : "Tümü", Run(BankEconomyService.TryDeposit, int.MaxValue));
            Money(null, OurWorldIconId.UiCoins, sky, en ? "Withdraw" : "Para Çek", en ? "From your savings" : "Birikiminden çek", Amount(bank),
                "1.000 ₺", Run(BankEconomyService.TryWithdraw, 1000), en ? "All" : "Tümü", Run(BankEconomyService.TryWithdraw, int.MaxValue));
            Money(null, OurWorldIconId.UiClock, gold, en ? "Loan" : "Kredi", en ? $"Up to {limit:N0} ₺, 12% interest" : $"En çok {limit:N0} ₺, faiz %12", loan > 0 ? new UiArt.Chip(en ? $"Debt {loan:N0} ₺" : $"Borç {loan:N0} ₺", null, OurWorldUiKit.AccentCoral) : (UiArt.Chip?)null,
                loan > 0 ? (en ? "Pay 500 ₺" : "500 ₺ Öde") : (en ? "Take 1.000 ₺" : "1.000 ₺ Al"), loan > 0 ? Run(BankEconomyService.TryRepayLoan, 500) : Run(BankEconomyService.TryTakeLoan, 1000),
                en ? $"Take {limit:N0} ₺" : $"{limit:N0} ₺ Al", Run(BankEconomyService.TryTakeLoan, limit));
            Money(null, OurWorldIconId.RealEstateVilla, OurWorldUiKit.AccentCoral, en ? "Bills" : "Faturalar", bills > 0 ? (en ? "Paying raises your score" : "Ödersen kredi notun artar") : (en ? "Nothing to pay" : "Ödenecek fatura yok"), bills > 0 ? Amount(bills) : (UiArt.Chip?)null,
                bills > 0 ? (en ? "Pay" : "Öde") : (en ? "All Paid" : "Ödendi"), () => { BankEconomyService.TryPayLivingDebt(out string m); SetFooter(m); }, on: bills > 0, done: bills <= 0, c1: gold);

            int remain = _activeAtm != null ? _activeAtm.GetStipendRemainingSeconds() : 0;
            Money(null, OurWorldIconId.UiGift, teal, en ? "Daily Gift" : "Günlük Harçlık", remain > 0 ? (en ? $"Back in {remain} s" : $"{remain} sn sonra hazır") : (en ? "Ready to collect" : "Seni bekliyor"), Amount(75),
                en ? "Collect" : "Al", () => { if (_activeAtm == null) return; _activeAtm.ClaimStipendFromUi(_activeMode, out string m); SetFooter(m); RefreshAll(); }, on: remain <= 0, c1: gold);
            Money("service", OurWorldIconId.GarageFuel, sky, en ? "Repair and Fuel" : "Tamir ve Yakıt", en ? "Your car is fixed and full" : "Aracın onarılır, deposu dolar", Amount(45),
                en ? "Buy" : "Satın Al", () => Service(1), c1: gold);
            Money(null, OurWorldIconId.PetCat, OurWorldUiKit.AccentCoral, en ? "Feed Street Cats" : "Kedilere Mama", en ? "+35 energy and respect" : "+35 enerji ve saygınlık", Amount(25),
                en ? "Donate" : "Bağışla", () => Service(0), c1: gold);
        }

        private void Service(int index)
        {
            if (_activeAtm == null) return;
            _activeAtm.ExecuteServiceFromUi(_activeMode, serviceIdx: index, out string m);
            SetFooter(m);
            RefreshAll();
        }
    }
}
