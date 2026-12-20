using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public static class EconomyInvestmentLedger
    {
        public static int CurrentHour => (SaveManager.Instance?.Data?.gameDayCount ?? 0) * 24 +
            Mathf.FloorToInt(DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 0f);

        public static void Ensure(SaveData d)
        {
            if (d.ownerInvestmentHours == null || d.ownerInvestmentHours.Length != 6)
                System.Array.Resize(ref d.ownerInvestmentHours, 6);
        }

        public static int BusinessGross(int index)
        {
            return Mathf.RoundToInt(PlayerBusinessEmpireManager.Catalog[index].BaseIncomePerHour / 45f *
                (1f + 0.25f * (PlayerBusinessEmpireManager.GetLevel(index) - 1) +
                 0.35f * PlayerBusinessEmpireManager.GetStaffCount(index)));
        }

        public static int BusinessCosts(int index) => 2 + PlayerBusinessEmpireManager.GetStaffCount(index) +
            (PlayerBusinessEmpireManager.GetLevel(index) - 1);

        public static int PropertyGross(int index) => Mathf.RoundToInt(
            RealEstatePortfolioManager.Catalog[index].BaseRentPerHour / 85f *
            (1f + 0.2f * (RealEstatePortfolioManager.GetDecorTier(index) - 1)));

        public static int PropertyCosts(int index) => 1 + index / 2;

        public static void Tick()
        {
            SaveManager sm = SaveManager.Instance;
            SaveData d = sm?.Data;
            if (d == null || DayNightCycle.Instance == null) return;
            int now = CurrentHour;
            if (d.ownerEconomyLastHour < 0) { d.ownerEconomyLastHour = now; return; }
            if (now <= d.ownerEconomyLastHour) return;
            Ensure(d);
            // Limit a corrupted clock or extreme time skip to four weeks of settlement.
            int hours = Mathf.Min(now - d.ownerEconomyLastHour, 672);
            d.ownerEconomyLastHour = now;
            for (int hour = 0; hour < hours; hour++)
            {
                d.ownerEconomyHours++;
                if (d.ownerEconomyHours % 168 == 0)
                    d.ownerEconomyEvent = Random.Range(1, 4); // repair, vacancy, strong season
                bool eventHour = d.ownerEconomyHours % 168 == 0;
                for (int i = 0; i < 3; i++)
                {
                    if (PlayerBusinessEmpireManager.IsOwned(i))
                    {
                        d.ownerInvestmentHours[i]++;
                        int gross = BusinessGross(i);
                        int costs = BusinessCosts(i);
                        if (eventHour && d.ownerEconomyEvent == 1) costs += 20;
                        if (eventHour && d.ownerEconomyEvent == 3) gross += 25;
                        d.ownerEconomyGross += gross;
                        d.ownerEconomyCosts += costs;
                        d.businessPendingCash = Mathf.Clamp(d.businessPendingCash + gross - costs, -15000, 15000);
                    }
                    if (RealEstatePortfolioManager.IsOwned(i))
                    {
                        d.ownerInvestmentHours[i + 3]++;
                        int gross = RealEstatePortfolioManager.IsRentedOut(i) ? PropertyGross(i) : 0;
                        int costs = PropertyCosts(i);
                        if (eventHour && d.ownerEconomyEvent == 2) gross = 0;
                        if (eventHour && d.ownerEconomyEvent == 1) costs += 15;
                        if (eventHour && d.ownerEconomyEvent == 3 && gross > 0) gross += 15;
                        d.ownerEconomyGross += gross;
                        d.ownerEconomyCosts += costs;
                        d.ownerRentPending = Mathf.Clamp(d.ownerRentPending + gross - costs, -15000, 15000);
                    }
                }
            }
            sm.Save();
        }

        public static int Resale(int slot, int price, int upgradeValue)
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return 0;
            Ensure(d);
            float appreciation = Mathf.Min(0.20f, d.ownerInvestmentHours[slot] / 168f * 0.005f);
            return Mathf.RoundToInt(price * (0.65f + appreciation) + upgradeValue * 0.35f);
        }

        public static string Summary()
        {
            SaveData d = SaveManager.Instance?.Data;
            if (d == null) return "";
            bool en = LocalizationService.IsEnglish;
            string eventName = d.ownerEconomyEvent switch
            {
                1 => en ? "Repairs" : "Onarım",
                2 => en ? "Vacancy" : "Boş kiracı",
                3 => en ? "Strong season" : "İyi sezon",
                _ => en ? "None yet" : "Henüz yok"
            };
            return en
                ? $"Lifetime gross {d.ownerEconomyGross} ₺ · Costs {d.ownerEconomyCosts} ₺\nNet {d.ownerEconomyGross - d.ownerEconomyCosts} ₺ · Last weekly event: {eventName}"
                : $"Toplam ciro {d.ownerEconomyGross} ₺ · Gider {d.ownerEconomyCosts} ₺\nNet {d.ownerEconomyGross - d.ownerEconomyCosts} ₺ · Son haftalık olay: {eventName}";
        }
    }
}
