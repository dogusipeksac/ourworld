using System;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Realistic Sultanbeyli Banking &amp; Credit Engine:
    /// - Savings Account (Bank Balance): 100% safe from street fines/hospital fees, earns +3% daily interest at 08:00.
    /// - Credit Score (300..900, starts at 600): rises with on-time bills, loan repayments, career progress &amp; assets.
    /// - Esnaf / Personal Micro-Loans (1,000 / 2,500 / 5,000 ₺ depending on credit score, 12% flat interest,
    ///   10% automatic daily installment or penalty-free early payoff).
    /// </summary>
    public static class BankEconomyService
    {
        public const int MinCreditScore = 300;
        public const int MaxCreditScore = 900;
        public const float DailySavingsInterestRate = 0.03f; // +3% per in-game day
        public const float LoanInterestRate = 0.12f;         // 12% flat fee
        public const float DailyLoanInstallmentRate = 0.12f; // 12% of debt per morning (min 80 ₺)

        public static event Action OnBankDataChanged;

        private static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;
        private static bool En => LocalizationService.IsEnglish;

        public static int BankBalance => Data != null ? Mathf.Max(0, Data.bankBalance) : 0;
        public static int LoanDebt => Data != null ? Mathf.Max(0, Data.bankLoanDebt) : 0;
        public static int CreditScore => Data != null ? Mathf.Clamp(Data.creditScore <= 0 ? 600 : Data.creditScore, MinCreditScore, MaxCreditScore) : 600;

        public static string CreditTierLabel(bool en)
        {
            int s = CreditScore;
            if (s >= 800) return en ? "Excellent (AAA)" : "Mükemmel (AAA)";
            if (s >= 700) return en ? "Very Good (AA)" : "Çok İyi (AA)";
            if (s >= 600) return en ? "Good (A)" : "İyi (A)";
            if (s >= 500) return en ? "Fair (B)" : "Orta (B)";
            return en ? "Risky (C)" : "Riskli (C)";
        }

        public static int MaxLoanLimit()
        {
            int s = CreditScore;
            if (s >= 760) return 5000;
            if (s >= 650) return 2500;
            if (s >= 520) return 1000;
            return 500;
        }

        public static void AdjustCreditScore(int delta)
        {
            SaveData d = Data;
            if (d == null || delta == 0) return;
            int cur = d.creditScore <= 0 ? 600 : d.creditScore;
            d.creditScore = Mathf.Clamp(cur + delta, MinCreditScore, MaxCreditScore);
        }

        public static bool TryDeposit(int amount, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            int actual = Mathf.Min(amount, d.money);
            if (actual <= 0)
            {
                feedback = En ? "No cash in wallet to deposit." : "Cüzdanda yatırılacak nakit yok.";
                return false;
            }
            if (!SaveManager.Instance.TrySpend(actual)) return false;
            d.bankBalance += actual;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = En
                ? $"Deposited {actual} ₺ to bank! (Bank: {d.bankBalance} ₺ · earns +3% daily)"
                : $"Bankaya {actual} ₺ yatırıldı! (Banka: {d.bankBalance} ₺ · günlük +%3 faiz)";
            OnBankDataChanged?.Invoke();
            return true;
        }

        public static bool TryWithdraw(int amount, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            int actual = Mathf.Min(amount, d.bankBalance);
            if (actual <= 0)
            {
                feedback = En ? "Your bank account is empty." : "Banka hesabında bakiye yok.";
                return false;
            }
            d.bankBalance -= actual;
            SaveManager.Instance.AddMoney(actual);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = En
                ? $"Withdrew {actual} ₺ to wallet! (Bank: {d.bankBalance} ₺)"
                : $"Hesaptan {actual} ₺ çekildi! (Banka: {d.bankBalance} ₺)";
            OnBankDataChanged?.Invoke();
            return true;
        }

        public static bool TryTakeLoan(int principal, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            if (d.bankLoanDebt > 0)
            {
                feedback = En
                    ? $"Pay off your current loan ({d.bankLoanDebt} ₺) before taking a new one."
                    : $"Yeni kredi çekmeden önce mevcut kredi borcunu ({d.bankLoanDebt} ₺) kapatmalısın.";
                return false;
            }
            int limit = MaxLoanLimit();
            if (principal > limit)
            {
                feedback = En
                    ? $"Your Credit Score ({CreditScore}) allows up to {limit} ₺."
                    : $"Kredi Notun ({CreditScore}) en fazla {limit} ₺ krediye izin veriyor.";
                return false;
            }
            int totalRepay = Mathf.RoundToInt(principal * (1f + LoanInterestRate));
            d.bankLoanDebt = totalRepay;
            SaveManager.Instance.AddMoney(principal);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = En
                ? $"Loan approved: +{principal} ₺ cash! Total repayment: {totalRepay} ₺ (auto daily installments)."
                : $"Esnaf Kredisi onaylandı: +{principal} ₺ nakit! Toplam geri ödeme: {totalRepay} ₺.";
            OnBankDataChanged?.Invoke();
            return true;
        }

        public static bool TryRepayLoan(int amount, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            if (d.bankLoanDebt <= 0)
            {
                feedback = En ? "You have no active bank loan." : "Aktif kredi borcun yok.";
                return false;
            }
            int pay = Mathf.Min(amount, Mathf.Min(d.bankLoanDebt, d.money));
            if (pay <= 0)
            {
                feedback = En ? "Not enough cash in wallet to pay loan." : "Kredi ödemesi için cüzdanda yeterli nakit yok.";
                return false;
            }
            if (!SaveManager.Instance.TrySpend(pay)) return false;
            d.bankLoanDebt -= pay;
            bool cleared = d.bankLoanDebt <= 0;
            AdjustCreditScore(cleared ? 35 : 8);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = cleared
                ? (En ? $"Loan fully paid off (-{pay} ₺)! Credit Score +35 ({CreditScore})." : $"Kredi tamamen kapandı (-{pay} ₺)! Kredi Notu +35 ({CreditScore}).")
                : (En ? $"Paid {pay} ₺ toward loan ({d.bankLoanDebt} ₺ left · Score +8)." : $"Krediden {pay} ₺ ödendi ({d.bankLoanDebt} ₺ kaldı · Kredi Notu +8).");
            OnBankDataChanged?.Invoke();
            return true;
        }

        public static bool TryPayLivingDebt(out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            if (d.livingCostDebt <= 0)
            {
                feedback = En ? "No overdue rent or utility bills!" : "Gecikmiş kira veya fatura borcun yok!";
                return false;
            }
            int pay = Mathf.Min(d.livingCostDebt, d.money);
            if (pay <= 0)
            {
                feedback = En ? "Not enough cash in wallet." : "Cüzdanda yeterli nakit yok.";
                return false;
            }
            if (!SaveManager.Instance.TrySpend(pay)) return false;
            d.livingCostDebt -= pay;
            d.totalLivingCostsPaid += pay;
            AdjustCreditScore(d.livingCostDebt <= 0 ? 15 : 5);
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = d.livingCostDebt <= 0
                ? (En ? $"Overdue bills cleared (-{pay} ₺)! Credit Score +15." : $"Gecikmiş faturalar ödendi (-{pay} ₺)! Kredi Notu +15.")
                : (En ? $"Paid {pay} ₺ of bills ({d.livingCostDebt} ₺ left)." : $"Faturadan {pay} ₺ ödendi ({d.livingCostDebt} ₺ kaldı).");
            OnBankDataChanged?.Invoke();
            return true;
        }

        /// <summary>Called each in-game morning by LivingCostSystem: pays daily savings interest &amp; deducts loan installment.</summary>
        public static (int interestEarned, int loanPaid) ProcessMorningBanking(SaveManager sm)
        {
            SaveData d = sm != null ? sm.Data : null;
            if (d == null) return (0, 0);

            int interest = 0;
            if (d.bankBalance >= 50)
            {
                interest = Mathf.Max(1, Mathf.RoundToInt(d.bankBalance * DailySavingsInterestRate));
                d.bankBalance += interest;
                d.totalBankInterestEarned += interest;
            }

            int loanPaid = 0;
            if (d.bankLoanDebt > 0)
            {
                int installment = Mathf.Min(d.bankLoanDebt, Mathf.Max(80, Mathf.RoundToInt(d.bankLoanDebt * DailyLoanInstallmentRate)));
                // Prefer pulling installment from bank balance first, then wallet
                int fromBank = Mathf.Min(installment, d.bankBalance);
                d.bankBalance -= fromBank;
                int rem = installment - fromBank;
                int fromWallet = rem > 0 ? Mathf.Min(rem, d.money) : 0;
                if (fromWallet > 0) sm.TrySpend(fromWallet);

                loanPaid = fromBank + fromWallet;
                d.bankLoanDebt -= loanPaid;
                if (loanPaid >= installment) AdjustCreditScore(12);
                else AdjustCreditScore(-10);
            }

            if (interest > 0 || loanPaid > 0)
            {
                OnBankDataChanged?.Invoke();
            }
            return (interest, loanPaid);
        }
    }
}
