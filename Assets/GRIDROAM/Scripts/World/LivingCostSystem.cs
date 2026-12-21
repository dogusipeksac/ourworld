using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Daily living costs so open-world money matters: every in-game morning at 08:00 rent + bills are charged
    /// (more once the player owns property or businesses). If the wallet can't cover it, the rest becomes a debt
    /// that is paid automatically as soon as money comes in. No other penalty — this is a gentle money sink.
    /// New players get a grace period (first 20 minutes of play) before the first bill.
    /// </summary>
    public sealed class LivingCostSystem : MonoBehaviour
    {
        public const int BaseRent = 90;
        public const int BaseBills = 30;
        public const int UpkeepPerAsset = 15;
        public const float BillHour = 8f;
        private const float GraceSeconds = 20f * 60f;

        public static LivingCostSystem Instance { get; private set; }

        private float _lastHour = -1f;
        private float _nextDebtCheck;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null || Instance != null) return;
            new GameObject("LivingCostSystem").AddComponent<LivingCostSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Owned businesses + rented-out properties each add a small daily upkeep.</summary>
        public static int AssetCount()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return 0;
            int n = 0;
            if (d.propertyRentedFlags != null) foreach (bool f in d.propertyRentedFlags) if (f) n++;
            if (d.ownedBusinessIds != null) n += d.ownedBusinessIds.Count;
            return n;
        }

        /// <summary>Homeowners pay 0 ₺ rent — only utility bills &amp; asset upkeep!</summary>
        public static bool OwnsAnyHome()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.ownedPropertyIds != null && d.ownedPropertyIds.Count > 0;
        }

        public static int EffectiveRent() => OwnsAnyHome() ? 0 : BaseRent;

        public static int DailyCost() => EffectiveRent() + BaseBills + UpkeepPerAsset * AssetCount();

        public void SyncManualClockJump(float newHour)
        {
            _lastHour = Mathf.Repeat(newHour, 24f);
        }

        public void AdvanceHoursWithBilling(float oldHour, float hoursAdded, float newHour)
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null || hoursAdded <= 0f)
            {
                _lastHour = Mathf.Repeat(newHour, 24f);
                return;
            }

            float total = oldHour + hoursAdded;
            int crossedMidnights = Mathf.FloorToInt(total / 24f);
            if (crossedMidnights > 0) sm.Data.gameDayCount += crossedMidnights;

            bool crossedBill = crossedMidnights > 0
                ? (oldHour < BillHour || newHour >= BillHour || hoursAdded >= 24f)
                : (oldHour < BillHour && newHour >= BillHour);
            _lastHour = Mathf.Repeat(newHour, 24f);
            if (crossedBill) TryChargeDay(sm);
        }

        private void Update()
        {
            DayNightCycle clock = DayNightCycle.Instance;
            SaveManager sm = SaveManager.Instance;
            if (clock == null || sm == null || sm.Data == null) return;

            float h = clock.CurrentHour;
            if (_lastHour < 0f) { _lastHour = h; return; }

            // Natural midnight wrap only when evening/night clock rolls past 24:00 into early morning (never on backward menu presets)
            bool naturalMidnightWrap = _lastHour >= 21f && h < 4f;
            if (naturalMidnightWrap) sm.Data.gameDayCount++;
            bool crossedBillHour = !naturalMidnightWrap && _lastHour < BillHour && h >= BillHour && (h - _lastHour) < 3f;
            _lastHour = h;

            if (crossedBillHour) TryChargeDay(sm);

            if (sm.Data.livingCostDebt > 0 && Time.unscaledTime >= _nextDebtCheck)
            {
                _nextDebtCheck = Time.unscaledTime + 10f;
                PayDebt(sm, silent: false);
            }
        }

        private void TryChargeDay(SaveManager sm)
        {
            SaveData d = sm.Data;
            if (d.lastLivingCostDay == d.gameDayCount) return;
            if (d.totalPlayTimeSeconds < GraceSeconds) { d.lastLivingCostDay = d.gameDayCount; return; }
            d.lastLivingCostDay = d.gameDayCount;

            int assets = AssetCount();
            int rent = EffectiveRent();
            int cost = rent + BaseBills + UpkeepPerAsset * assets;
            int paid = Mathf.Min(cost, d.money);
            if (paid > 0) sm.TrySpend(paid);
            d.totalLivingCostsPaid += paid;
            int owed = cost - paid;
            d.livingCostDebt += owed;
            BankEconomyService.AdjustCreditScore(owed <= 0 ? 8 : -8);

            // Process morning bank savings interest (+3%) and automatic loan installment
            (int interest, int loanPaid) = BankEconomyService.ProcessMorningBanking(sm);
            sm.Save();

            GameFeelAudio.PlayUiClick();
            float curH = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : BillHour;
            bool isMorning = curH >= 5f && curH < 12.5f;
            string greetTr = isMorning ? "Günaydın!" : "Günlük giderler:";
            string greetEn = isMorning ? "Good morning!" : "Daily bills:";
            string rentPartTr = rent > 0 ? $"Kira {rent} ₺ + " : "Ev sahibi (0 ₺ kira) · ";
            string rentPartEn = rent > 0 ? $"Rent {rent} ₺ + " : "Homeowner (0 ₺ rent) · ";
            string upkeepTr = assets > 0 ? $" + bakım {UpkeepPerAsset * assets} ₺" : "";
            string upkeepEn = assets > 0 ? $" + upkeep {UpkeepPerAsset * assets} ₺" : "";
            string bankTr = (interest > 0 ? $" · Banka faizi +{interest} ₺" : "") + (loanPaid > 0 ? $" · Kredi taksiti −{loanPaid} ₺" : "");
            string bankEn = (interest > 0 ? $" · Bank interest +{interest} ₺" : "") + (loanPaid > 0 ? $" · Loan installment −{loanPaid} ₺" : "");

            string msg = owed <= 0
                ? (En ? $"🏠 {greetEn} {rentPartEn}Bills {BaseBills} ₺{upkeepEn} paid (−{cost} ₺){bankEn}."
                      : $"🏠 {greetTr} {rentPartTr}Faturalar {BaseBills} ₺{upkeepTr} ödendi (−{cost} ₺){bankTr}.")
                : (En ? $"🏠 Bills due: {cost} ₺ ({paid} ₺ paid, {d.livingCostDebt} ₺ owed){bankEn}."
                      : $"🏠 Faturalar: {cost} ₺ ({paid} ₺ ödendi, {d.livingCostDebt} ₺ borç kaldı){bankTr}.");
            PlayerModeController.Instance?.RaiseStatusMessage(msg);
        }

        private static void PayDebt(SaveManager sm, bool silent)
        {
            SaveData d = sm.Data;
            int pay = Mathf.Min(d.livingCostDebt, d.money);
            if (pay <= 0) return;
            sm.TrySpend(pay);
            d.livingCostDebt -= pay;
            d.totalLivingCostsPaid += pay;
            sm.Save();
            if (silent) return;
            PlayerModeController.Instance?.RaiseStatusMessage(d.livingCostDebt <= 0
                ? (En ? $"🏠 Rent debt cleared (−{pay} ₺)." : $"🏠 Kira borcu kapandı (−{pay} ₺).")
                : (En ? $"🏠 Paid {pay} ₺ of rent debt — {d.livingCostDebt} ₺ left." : $"🏠 Kira borcundan {pay} ₺ ödendi — {d.livingCostDebt} ₺ kaldı."));
        }
    }
}
