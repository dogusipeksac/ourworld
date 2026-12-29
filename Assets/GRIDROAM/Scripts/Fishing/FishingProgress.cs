using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    public struct CatchReport
    {
        public CaughtFish Fish;
        public bool NewSpecies, NewRecord;
        public int Xp;
    }

    /// <summary>
    /// Owned tackle, bait, fish, records, challenges and achievements. The only place that writes the fishing save.
    /// </summary>
    public static class FishingProgress
    {
        /// <summary>Anything the UI shows may have changed.</summary>
        public static event Action Changed;
        /// <summary>A toast-worthy line of progress (level, achievement, challenge).</summary>
        public static event Action<string> Milestone;

        private static FishingTuning T => FishingCatalog.Tuning;
        private static bool En => LocalizationService.IsEnglish;
        private static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;
        private static readonly FishingSimSave Detached = new FishingSimSave();

        public static FishingSimSave Save
        {
            get
            {
                SaveData d = Data;
                if (d == null) return Detached;
                d.fishingSim ??= new FishingSimSave();
                SyncLegacy(d);
                return d.fishingSim;
            }
        }

        public static int Day => Data != null ? Data.gameDayCount : 0;
        public static float Hour => DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
        public static int Level { get { FishingSimulationEconomy.GetFishingLevelProgress(out int lv, out _, out _); return lv; } }

        public static void Commit()
        {
            SaveManager.Instance?.Save();
            Changed?.Invoke();
        }

        // --- Migration ---------------------------------------------------------

        /// <summary>
        /// Converts tackle bought before this system existed, and keeps draining the old bait counters because the
        /// store's bait chest still pays into them.
        /// </summary>
        private static void SyncLegacy(SaveData d)
        {
            FishingSimSave s = d.fishingSim;
            if (s.version < 1)
            {
                s.version = 1;
                foreach (string slot in FishingCatalog.Slots)
                {
                    GearDef g = FishingCatalog.DefaultGear(slot);
                    foreach (GearDef x in FishingCatalog.Config.gear) if (x.slot == slot && x.price == 0 && !s.owned.Contains(x.id)) s.owned.Add(x.id);
                    if (!s.equipped.Contains(g.id)) s.equipped.Add(g.id);
                }
                foreach (BaitDef b in FishingCatalog.Config.baits) if (b.startCount > 0) Stack(s.baits, b.id).count += b.startCount;
                s.owned.Add("hook_10");
                EquipInto(s, "hook_10");
                string[] rods = { "rod_beginner", "rod_spinning", "rod_feeder", "rod_carp", "rod_sea" };
                Grant(s, rods, d.fishingRodLevel);
                Grant(s, new[] { "line_mono", "line_mono_heavy", "line_fluoro", "line_braid" }, d.fishingLineTier + 1);
                Grant(s, new[] { "reel_basic", "reel_spinning", "reel_spinning", "reel_heavy" }, d.fishingReelTier + 1);
                Grant(s, new[] { "bag_net", "bag_cooler", "bag_cooler", "bag_pro" }, d.fishingCoolerTier + 1);
            }
            if (d.baitCounts != null && d.baitCounts.Length >= 4)
            {
                Drain(d, s, 1, "worm");
                Drain(d, s, 2, "shrimp");
                Drain(d, s, 3, "small_fish");
            }
        }

        private static void Grant(FishingSimSave s, string[] ladder, int count)
        {
            for (int i = 0; i < Mathf.Min(count, ladder.Length); i++)
            {
                if (!s.owned.Contains(ladder[i])) s.owned.Add(ladder[i]);
                EquipInto(s, ladder[i]);
            }
        }

        private static void Drain(SaveData d, FishingSimSave s, int index, string bait)
        {
            if (d.baitCounts[index] <= 0) return;
            Stack(s.baits, bait).count += d.baitCounts[index];
            d.baitCounts[index] = 0;
        }

        private static BaitStack Stack(List<BaitStack> list, string id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].id == id) return list[i];
            var b = new BaitStack { id = id };
            list.Add(b);
            return b;
        }

        // --- Tackle ------------------------------------------------------------

        public static FishingRig Rig => FishingRig.From(Save);
        public static bool Owns(string gearId) => Save.owned.Contains(gearId);
        public static bool IsEquipped(string gearId) => Save.equipped.Contains(gearId);
        public static int BaitCount(string id)
        {
            foreach (BaitStack b in Save.baits) if (b.id == id) return b.count;
            return 0;
        }

        private static void EquipInto(FishingSimSave s, string id)
        {
            GearDef g = FishingCatalog.Gear(id);
            if (g == null) return;
            s.equipped.RemoveAll(e => FishingCatalog.Gear(e) == null || FishingCatalog.Gear(e).slot == g.slot);
            s.equipped.Add(id);
        }

        public static bool Equip(string id)
        {
            if (!Owns(id)) return false;
            EquipInto(Save, id);
            Commit();
            return true;
        }

        public static bool SelectBait(string id)
        {
            if (FishingCatalog.Bait(id) == null || BaitCount(id) <= 0) return false;
            Save.bait = id;
            Commit();
            return true;
        }

        public static bool BuyGear(string id, out string message)
        {
            GearDef g = FishingCatalog.Gear(id);
            message = string.Empty;
            if (g == null || Owns(id)) return false;
            if (Level < g.level) { message = En ? $"Needs fishing level {g.level}" : $"Balıkçılık seviyesi {g.level} gerekiyor"; return false; }
            if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(g.price)) { message = En ? $"Not enough money ({g.price} ₺)" : $"Paran yetmiyor ({g.price} ₺)"; return false; }
            Save.owned.Add(id);
            EquipInto(Save, id);
            if (g.slot == "line") Save.lineWear = 0f;
            Commit();
            message = En ? $"{g.Name} bought and fitted" : $"{g.Name} alındı ve takıldı";
            return true;
        }

        public static bool BuyBait(string id, out string message)
        {
            BaitDef b = FishingCatalog.Bait(id);
            message = string.Empty;
            if (b == null) return false;
            if (Level < b.level) { message = En ? $"Needs fishing level {b.level}" : $"Balıkçılık seviyesi {b.level} gerekiyor"; return false; }
            if (BaitCount(id) + b.pack > Mathf.Max(Rig.BaitBox.capacity, b.pack)) { message = En ? "Bait box is full" : "Yem kutusu dolu"; return false; }
            if (SaveManager.Instance == null || (b.price > 0 && !SaveManager.Instance.TrySpend(b.price))) { message = En ? $"Not enough money ({b.price} ₺)" : $"Paran yetmiyor ({b.price} ₺)"; return false; }
            Stack(Save.baits, id).count += b.pack;
            Save.bait = id;
            Commit();
            message = En ? $"+{b.pack} {b.Name}" : $"+{b.pack} {b.Name}";
            return true;
        }

        public static bool Respool(out string message)
        {
            GearDef line = Rig.Line;
            message = string.Empty;
            if (Save.lineWear < .01f) { message = En ? "Line is already fresh" : "Misina zaten yeni"; return false; }
            if (SaveManager.Instance == null || !SaveManager.Instance.TrySpend(line.respool)) { message = En ? $"Not enough money ({line.respool} ₺)" : $"Paran yetmiyor ({line.respool} ₺)"; return false; }
            Save.lineWear = 0f;
            Commit();
            message = En ? "Fresh line wound on" : "Yeni misina sarıldı";
            return true;
        }

        /// <summary>Uses one bait (or loses the lure). Falls back to bread so the player can always fish.</summary>
        public static void ConsumeBait()
        {
            FishingSimSave s = Save;
            BaitStack b = Stack(s.baits, s.bait);
            b.count = Mathf.Max(0, b.count - 1);
            if (b.count > 0) return;
            foreach (BaitStack other in s.baits) if (other.count > 0 && !FishingCatalog.Bait(other.id).IsLure) { s.bait = other.id; return; }
            // The river bank always has a loaf: the free bait refills itself.
            BaitDef free = Array.Find(FishingCatalog.Config.baits, x => x.price == 0);
            Stack(s.baits, free.id).count = free.pack;
            s.bait = free.id;
        }

        public static void SetLineWear(float wear) => Save.lineWear = Mathf.Clamp01(wear);

        public static void RecordLoss(bool lineBroke)
        {
            Save.totalLost++;
            if (lineBroke) Save.lineBreaks++;
            Commit();
        }

        // --- Catching -------------------------------------------------------------

        public static FishRecord Record(string species)
        {
            foreach (FishRecord r in Save.records) if (r.species == species) return r;
            return null;
        }

        public static CatchReport RegisterCatch(FishAgent fish, FishingRig rig, LocationDef loc, FishingConditions c)
        {
            FishingSimSave s = Save;
            FishSpeciesDef sp = fish.Species;
            float kg = sp.typicalKg < .1f ? Mathf.Round(fish.Kg * 1000f) / 1000f : Mathf.Round(fish.Kg * 100f) / 100f;
            var f = new CaughtFish
            {
                uid = s.nextUid++, species = sp.id, location = loc.id, bait = rig.Bait.id, kg = Mathf.Max(.001f, kg), cm = Mathf.Round(fish.LengthCm * 10f) / 10f,
                quality = fish.Quality, golden = fish.Golden, legal = fish.LengthCm >= sp.legalCm, day = Day, hour = Hour, freshness = 1f
            };
            FishRecord r = Record(sp.id);
            var report = new CatchReport { Fish = f, NewSpecies = r == null };
            if (r == null) s.records.Add(r = new FishRecord { species = sp.id, firstDay = Day });
            r.caught++;
            if (f.kg > r.bestKg)
            {
                report.NewRecord = r.caught > 1;
                r.bestKg = f.kg; r.bestCm = f.cm; r.bestLocation = loc.id; r.bestBait = f.bait; r.bestDay = Day; r.bestHour = Hour;
            }
            s.totalCaught++;
            s.totalKg += f.kg;
            if (f.quality == 3) s.trophies++;
            if (f.golden) s.goldens++;
            if (f.kg > rig.Line.strengthKg) s.undergunned++;
            if (f.kg > s.biggestKg) { s.biggestKg = f.kg; s.biggestSpecies = sp.id; }

            report.Xp = (sp.Rarity switch { FishRarity.Legendary => T.xpLegendary, FishRarity.Epic => T.xpEpic, FishRarity.Rare => T.xpRare, _ => T.xpCommon })
                        + (report.NewSpecies ? T.xpNewSpecies : 0) + (report.NewRecord ? T.xpRecord : 0);
            SaveData d = Data;
            if (d != null)
            {
                d.totalFishCaught++;
                d.bestFishName = sp.nameTr;
                if (f.legal) FishingSimulationEconomy.UpdateTournament(d, f.kg, false);
            }
            AddXp(report.Xp);
            Advance(f, sp, rig, c.IsNight);
            CheckAchievements();
            Commit();
            return report;
        }

        public static void AddXp(int xp)
        {
            SaveData d = Data;
            if (d == null || xp <= 0) return;
            int before = Level;
            d.fishingXp += xp;
            int after = Level;
            if (after > before) Milestone?.Invoke(En ? $"Fishing level {after}: new tackle and waters unlocked" : $"Balıkçılık seviyesi {after}: yeni ekipman ve sular açıldı");
        }

        public static int CarriedCount { get { int n = 0; foreach (CaughtFish f in Save.fish) if (!f.stored) n++; return n; } }
        public static int StoredCount => Save.fish.Count - CarriedCount;

        public static bool CanKeep(CaughtFish f, out string why)
        {
            why = string.Empty;
            FishSpeciesDef sp = FishingCatalog.Species(f.species);
            FishingSimSave s = Save;
            if (s.keepDay != Day) { s.keepDay = Day; s.keptToday.Clear(); s.soldToday.Clear(); }
            int limit = sp.Rarity >= FishRarity.Epic ? T.dailyKeepRare : T.dailyKeepCommon;
            if (Stack(s.keptToday, sp.id).count >= limit) { why = En ? $"Daily limit reached ({limit})" : $"Günlük av sınırı doldu ({limit})"; return false; }
            return true;
        }

        public static int BagCapacity => Rig.Bag.capacity * (OurWorldIapManager.HasSimFishingSonar ? 2 : 1);

        public static bool Keep(CaughtFish f, bool toStorage, out string message)
        {
            if (!CanKeep(f, out message)) return false;
            if (toStorage ? StoredCount >= T.storageCapacity : CarriedCount >= BagCapacity)
            {
                message = toStorage ? (En ? "Freezer is full" : "Derin dondurucu dolu") : (En ? "Fishing bag is full" : "Balık çantası dolu");
                return false;
            }
            f.stored = toStorage;
            Save.fish.Add(f);
            Stack(Save.keptToday, f.species).count++;
            Commit();
            message = toStorage ? (En ? "Sent to the freezer" : "Dondurucuya gönderildi") : (En ? "In the bag" : "Çantaya kondu");
            return true;
        }

        public static void Release(CaughtFish f)
        {
            FishRecord r = Record(f.species);
            if (r != null) r.released++;
            Save.totalReleased++;
            Bump("release", string.Empty, 1f, null);
            AddXp(T.xpRelease);
            NeighborhoodReputation.AddReputation(2);
            CheckAchievements();
            Commit();
        }

        // --- Keepnet and sales -----------------------------------------------------

        public static CaughtFish Find(int uid) => Save.fish.Find(f => f.uid == uid);

        public static float Freshness(CaughtFish f)
        {
            if (f.stored) return f.freshness * T.frozenPrice;
            float age = (Day - f.day) * 24f + Hour - f.hour;
            return Mathf.Clamp01(f.freshness - Mathf.Max(0f, age) / Rig.Bag.freshness);
        }

        public static int Value(CaughtFish f, int alreadySold = -1)
        {
            FishSpeciesDef sp = FishingCatalog.Species(f.species);
            if (sp == null) return 0;
            FishingSimSave s = Save;
            if (alreadySold < 0) alreadySold = s.keepDay == Day ? Stack(s.soldToday, f.species).count : 0;
            float v = Mathf.Min(f.kg, T.maxPaidKg) * sp.pricePerKg * T.qualityPrice[Mathf.Clamp(f.quality, 0, 3)] * (f.golden ? T.goldenPrice : 1f);
            v *= FishingSimulationEconomy.GetFishingPriceBonus() / (1f + alreadySold * T.demandDrop);
            return Mathf.RoundToInt(Mathf.Max(T.minFishPrice, v) * Freshness(f));
        }

        public static bool MoveToStorage(int uid, bool store, out string message)
        {
            CaughtFish f = Find(uid);
            message = string.Empty;
            if (f == null || f.stored == store) return false;
            if (store && StoredCount >= T.storageCapacity) { message = En ? "Freezer is full" : "Derin dondurucu dolu"; return false; }
            if (!store && CarriedCount >= BagCapacity) { message = En ? "Fishing bag is full" : "Balık çantası dolu"; return false; }
            if (store) f.freshness = Freshness(f);
            else { f.day = Day; f.hour = Hour; f.freshness *= T.frozenPrice; }
            f.stored = store;
            Commit();
            return true;
        }

        public static bool ReleaseFromBag(int uid)
        {
            CaughtFish f = Find(uid);
            if (f == null || f.stored || Freshness(f) < .9f) return false;   // only a lively fish can go back
            Save.fish.Remove(f);
            Release(f);
            return true;
        }

        /// <summary>Removes one fish and returns what a buyer pays. Undersized fish may be confiscated.</summary>
        private static int TakeForSale(CaughtFish f, float factor, ref int fine)
        {
            FishingSimSave s = Save;
            if (s.keepDay != Day) { s.keepDay = Day; s.keptToday.Clear(); s.soldToday.Clear(); }
            int value = Mathf.RoundToInt(Value(f) * factor);
            s.fish.Remove(f);
            Stack(s.soldToday, f.species).count++;
            if (!f.legal && UnityEngine.Random.value < T.undersizeInspection) { fine += T.undersizeFine; return 0; }
            return value;
        }

        /// <summary>Sells to the cooperative from anywhere, at a small discount.</summary>
        public static int Sell(int uid, out string message)
        {
            CaughtFish f = Find(uid);
            message = string.Empty;
            if (f == null) return 0;
            int fine = 0;
            int earned = TakeForSale(f, T.cooperativePrice, ref fine);
            Settle(earned, fine);
            message = SaleMessage(1, earned, fine);
            return earned;
        }

        public static int SellAll(out string message)
        {
            int fine = 0, earned = 0, n = 0;
            for (int i = Save.fish.Count - 1; i >= 0; i--)
            {
                if (Save.fish[i].stored) continue;
                earned += TakeForSale(Save.fish[i], T.cooperativePrice, ref fine);
                n++;
            }
            message = string.Empty;
            if (n == 0) return 0;
            Settle(earned, fine);
            message = SaleMessage(n, earned, fine);
            return earned;
        }

        private static string SaleMessage(int n, int earned, int fine) => fine > 0
            ? (En ? $"Undersized fish seized. Fine {fine} ₺, sale {earned} ₺" : $"Küçük balığa el kondu. Ceza {fine} ₺, satış {earned} ₺")
            : (En ? $"{n} fish sold: +{earned} ₺" : $"{n} balık satıldı: +{earned} ₺");

        private static void Settle(int earned, int fine)
        {
            SaveData d = Data;
            if (d == null) return;
            if (earned > 0) SaveManager.Instance.AddMoney(earned);
            if (fine > 0) { int pay = Mathf.Min(fine, d.money); if (pay > 0) SaveManager.Instance.TrySpend(pay); d.fishingFines += pay; }
            Save.revenue += earned;
            d.fishTotalRevenue += earned;
            Commit();
        }

        /// <summary>Full-price value of everything in the bag; used by the fishmonger's counter.</summary>
        public static int CarriedValue()
        {
            int sum = 0;
            foreach (CaughtFish f in Save.fish) if (!f.stored) sum += Value(f);
            return sum;
        }

        /// <summary>Hands the whole bag to the fishmonger. The caller pays the player.</summary>
        public static int HandOverAll(out int count)
        {
            int fine = 0, value = 0;
            count = 0;
            for (int i = Save.fish.Count - 1; i >= 0; i--)
            {
                if (Save.fish[i].stored) continue;
                value += TakeForSale(Save.fish[i], 1f, ref fine);
                count++;
            }
            if (count == 0) return 0;
            Save.revenue += value;
            if (fine > 0)
            {
                SaveData d = Data;
                int pay = d != null ? Mathf.Min(fine, d.money) : 0;
                if (pay > 0) { SaveManager.Instance.TrySpend(pay); d.fishingFines += pay; }
                PlayerModeController.Instance?.RaiseStatusMessage(En ? $"Undersized fish seized. Fine: {pay} ₺" : $"Küçük balığa el kondu. Ceza: {pay} ₺");
            }
            Commit();
            return value;
        }

        /// <summary>The barbecue eats the least valuable fish in the bag.</summary>
        public static bool TryEatOne(out string name)
        {
            CaughtFish worst = null;
            foreach (CaughtFish f in Save.fish) if (!f.stored && (worst == null || Value(f) < Value(worst))) worst = f;
            name = worst != null ? FishingCatalog.Species(worst.species).Name : string.Empty;
            if (worst == null) return false;
            Save.fish.Remove(worst);
            Commit();
            return true;
        }

        // --- Challenges -------------------------------------------------------------

        public static ChallengeDef Challenge(string id) => Array.Find(FishingCatalog.Config.challenges, c => c.id == id);

        public static void EnsureChallenges()
        {
            FishingSimSave s = Save;
            if (s.dailyDay != Day) { s.dailyDay = Day; Pick(s.daily, "daily", T.dailyCount, Day); }
            int week = Day / 7;
            if (s.weeklyWeek != week) { s.weeklyWeek = week; Pick(s.weekly, "weekly", T.weeklyCount, week + 1000); }
        }

        private static void Pick(List<FishingTask> into, string period, int count, int seed)
        {
            into.Clear();
            var pool = new List<ChallengeDef>();
            int level = Level;
            foreach (ChallengeDef c in FishingCatalog.Config.challenges) if (c.period == period && c.level <= level) pool.Add(c);
            var rng = new System.Random(seed * 7919 + 17);
            while (into.Count < count && pool.Count > 0)
            {
                int i = rng.Next(pool.Count);
                into.Add(new FishingTask { id = pool[i].id });
                pool.RemoveAt(i);
            }
        }

        private static void Advance(CaughtFish f, FishSpeciesDef sp, FishingRig rig, bool night)
        {
            Bump("catch", string.Empty, 1f, null);
            Bump("weight", string.Empty, f.kg, null);
            Bump("species", string.Empty, 1f, sp.id);
            Bump("water", sp.water, 1f, null);
            Bump("fish", sp.id, 1f, null);
            if (night) Bump("night", string.Empty, 1f, null);
            if (rig.Bait.IsLure) Bump("lure", string.Empty, 1f, null);
            EnsureChallenges();
            foreach (List<FishingTask> list in new[] { Save.daily, Save.weekly })
                foreach (FishingTask t in list) if (Challenge(t.id)?.type == "single") t.progress = Mathf.Max(t.progress, f.kg);
        }

        private static void Bump(string type, string arg, float amount, string unique)
        {
            EnsureChallenges();
            BumpList(Save.daily, type, arg, amount, unique);
            BumpList(Save.weekly, type, arg, amount, unique);
        }

        private static void BumpList(List<FishingTask> list, string type, string arg, float amount, string unique)
        {
            foreach (FishingTask t in list)
            {
                ChallengeDef c = Challenge(t.id);
                if (c == null || c.type != type || c.arg != arg || t.progress >= c.target) continue;
                if (unique != null) { if (t.seen.Contains(unique)) continue; t.seen.Add(unique); }
                t.progress += amount;
                if (t.progress >= c.target) Milestone?.Invoke(En ? $"Challenge done: {c.Name}" : $"Görev tamam: {c.Name}");
            }
        }

        public static bool Claim(FishingTask t)
        {
            ChallengeDef c = Challenge(t.id);
            if (c == null || t.claimed || t.progress < c.target) return false;
            t.claimed = true;
            SaveManager.Instance?.AddMoney(c.money);
            AddXp(c.xp);
            Commit();
            return true;
        }

        // --- Achievements --------------------------------------------------------------

        public static float AchievementProgress(AchievementDef a)
        {
            FishingSimSave s = Save;
            switch (a.type)
            {
                case "catch": return s.totalCaught;
                case "release": return s.totalReleased;
                case "single": return s.biggestKg;
                case "undergunned": return s.undergunned;
                case "golden": return s.goldens;
                case "trophy": return s.trophies;
                case "fish": FishRecord r = Record(a.arg); return r != null ? r.caught : 0;
                case "collection":
                    int n = 0;
                    foreach (FishRecord x in s.records) if (FishingCatalog.Species(x.species)?.water == a.arg) n++;
                    return n;
                default: return 0f;
            }
        }

        private static void CheckAchievements()
        {
            foreach (AchievementDef a in FishingCatalog.Config.achievements)
            {
                if (Save.achievements.Contains(a.id) || AchievementProgress(a) < a.target) continue;
                Save.achievements.Add(a.id);
                SaveManager.Instance?.AddMoney(a.money);
                AddXp(a.xp);
                Milestone?.Invoke(En ? $"Achievement: {a.Name} (+{a.money} ₺)" : $"Başarım: {a.Name} (+{a.money} ₺)");
            }
        }

        public static string QualityName(int q) => q switch { 3 => En ? "Trophy" : "Kupa", 2 => En ? "Fine" : "Çok iyi", 1 => En ? "Good" : "İyi", _ => En ? "Lean" : "Zayıf" };
        public static string WeightText(float kg) => kg < 1f ? $"{Mathf.RoundToInt(kg * 1000f)} g" : $"{kg:0.00} kg";
    }
}
