using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    /// <summary>Every farm item that can sit in the basket, be processed or be ordered.</summary>
    public enum FarmItem
    {
        Tomato = 0,
        Pepper = 1,
        Strawberry = 2,
        Sunflower = 3,
        Egg = 4,
        Milk = 5,
        Wool = 6,
        Yogurt = 7,
        Cheese = 8,
        TomatoPaste = 9,
        Jam = 10
    }

    public enum FarmMachineKind
    {
        Dairy = 0,   // Mandıra
        Kettle = 1   // Salça & Reçel Kazanı
    }

    public struct FarmRecipe
    {
        public FarmItem Output;
        public FarmMachineKind Machine;
        public FarmItem Input;
        public int InputCount;
        public float Seconds;
    }

    /// <summary>Names, prices and inventory access for <see cref="FarmItem"/> (backed by SaveData inv* fields).</summary>
    public static class FarmItems
    {
        public const int YogurtSellPrice = 175;
        public const int CheeseSellPrice = 285;
        public const int TomatoPasteSellPrice = 270;
        public const int JamSellPrice = 430;

        public static string Name(FarmItem item, bool en)
        {
            switch (item)
            {
                case FarmItem.Tomato: return en ? "Tomato" : "Domates";
                case FarmItem.Pepper: return en ? "Pepper" : "Biber";
                case FarmItem.Strawberry: return en ? "Strawberry" : "Çilek";
                case FarmItem.Sunflower: return en ? "Sunflower" : "Ayçiçeği";
                case FarmItem.Egg: return en ? "Egg" : "Yumurta";
                case FarmItem.Milk: return en ? "Milk" : "Süt";
                case FarmItem.Wool: return en ? "Wool" : "Yün";
                case FarmItem.Yogurt: return en ? "Yogurt" : "Yoğurt";
                case FarmItem.Cheese: return en ? "Cheese" : "Peynir";
                case FarmItem.TomatoPaste: return en ? "Tomato Paste" : "Salça";
                case FarmItem.Jam: return en ? "Jam" : "Reçel";
                default: return item.ToString();
            }
        }

        public static int SellPrice(FarmItem item)
        {
            switch (item)
            {
                case FarmItem.Tomato: return FarmEconomyManager.GetCropSpec(FarmCropType.Tomato).SellPrice;
                case FarmItem.Pepper: return FarmEconomyManager.GetCropSpec(FarmCropType.Pepper).SellPrice;
                case FarmItem.Strawberry: return FarmEconomyManager.GetCropSpec(FarmCropType.Strawberry).SellPrice;
                case FarmItem.Sunflower: return FarmEconomyManager.GetCropSpec(FarmCropType.Sunflower).SellPrice;
                case FarmItem.Egg: return FarmEconomyManager.EggSellPrice;
                case FarmItem.Milk: return FarmEconomyManager.MilkSellPrice;
                case FarmItem.Wool: return FarmEconomyManager.WoolSellPrice;
                case FarmItem.Yogurt: return YogurtSellPrice;
                case FarmItem.Cheese: return CheeseSellPrice;
                case FarmItem.TomatoPaste: return TomatoPasteSellPrice;
                case FarmItem.Jam: return JamSellPrice;
                default: return 0;
            }
        }

        public static bool IsProcessed(FarmItem item) => item >= FarmItem.Yogurt;

        public static int Count(SaveData d, FarmItem item)
        {
            if (d == null) return 0;
            switch (item)
            {
                case FarmItem.Tomato: return d.invTomatoes;
                case FarmItem.Pepper: return d.invPeppers;
                case FarmItem.Strawberry: return d.invStrawberries;
                case FarmItem.Sunflower: return d.invSunflowers;
                case FarmItem.Egg: return d.invEggs;
                case FarmItem.Milk: return d.invMilk;
                case FarmItem.Wool: return d.invWool;
                case FarmItem.Yogurt: return d.invYogurt;
                case FarmItem.Cheese: return d.invCheese;
                case FarmItem.TomatoPaste: return d.invTomatoPaste;
                case FarmItem.Jam: return d.invJam;
                default: return 0;
            }
        }

        /// <summary>Adds (or removes with a negative delta) without saving; clamps at zero.</summary>
        public static void Add(SaveData d, FarmItem item, int delta)
        {
            if (d == null || delta == 0) return;
            switch (item)
            {
                case FarmItem.Tomato: d.invTomatoes = Mathf.Max(0, d.invTomatoes + delta); break;
                case FarmItem.Pepper: d.invPeppers = Mathf.Max(0, d.invPeppers + delta); break;
                case FarmItem.Strawberry: d.invStrawberries = Mathf.Max(0, d.invStrawberries + delta); break;
                case FarmItem.Sunflower: d.invSunflowers = Mathf.Max(0, d.invSunflowers + delta); break;
                case FarmItem.Egg: d.invEggs = Mathf.Max(0, d.invEggs + delta); break;
                case FarmItem.Milk: d.invMilk = Mathf.Max(0, d.invMilk + delta); break;
                case FarmItem.Wool: d.invWool = Mathf.Max(0, d.invWool + delta); break;
                case FarmItem.Yogurt: d.invYogurt = Mathf.Max(0, d.invYogurt + delta); break;
                case FarmItem.Cheese: d.invCheese = Mathf.Max(0, d.invCheese + delta); break;
                case FarmItem.TomatoPaste: d.invTomatoPaste = Mathf.Max(0, d.invTomatoPaste + delta); break;
                case FarmItem.Jam: d.invJam = Mathf.Max(0, d.invJam + delta); break;
            }
        }
    }

    /// <summary>Wall-clock helpers: production and orders keep running while the game is closed.</summary>
    public static class FarmClock
    {
        public static long Now => DateTime.UtcNow.Ticks;
        public static double SecondsUntil(long utcTicks) => (utcTicks - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond;
        public static long InSeconds(double seconds) => DateTime.UtcNow.Ticks + (long)(seconds * TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// Processing machines: Mandıra (milk -> yogurt / cheese) and Salça & Reçel Kazanı (tomato -> paste,
    /// strawberry -> jam). Each machine is bought once, holds a queue of <see cref="QueueCapacity"/> jobs that run
    /// one after another in real time (also offline), and finished goods wait in the machine until collected.
    /// </summary>
    public static class FarmProductionManager
    {
        public const int QueueCapacity = 3;
        public const int DairyMachineCost = 450;
        public const int KettleMachineCost = 350;

        public static readonly FarmRecipe[] Recipes =
        {
            new FarmRecipe { Output = FarmItem.Yogurt, Machine = FarmMachineKind.Dairy, Input = FarmItem.Milk, InputCount = 2, Seconds = 120f },
            new FarmRecipe { Output = FarmItem.Cheese, Machine = FarmMachineKind.Dairy, Input = FarmItem.Milk, InputCount = 3, Seconds = 300f },
            new FarmRecipe { Output = FarmItem.TomatoPaste, Machine = FarmMachineKind.Kettle, Input = FarmItem.Tomato, InputCount = 4, Seconds = 180f },
            new FarmRecipe { Output = FarmItem.Jam, Machine = FarmMachineKind.Kettle, Input = FarmItem.Strawberry, InputCount = 3, Seconds = 240f },
        };

        private static SaveData Data => FarmEconomyManager.Data;
        private static bool IsEn => LocalizationService.IsEnglish;

        public static string MachineName(FarmMachineKind m, bool en) => m == FarmMachineKind.Dairy
            ? (en ? "Dairy" : "Mandıra")
            : (en ? "Paste & Jam Kettle" : "Salça & Reçel Kazanı");

        public static int MachineCost(FarmMachineKind m) => m == FarmMachineKind.Dairy ? DairyMachineCost : KettleMachineCost;

        public static bool IsOwned(FarmMachineKind m)
        {
            SaveData d = Data;
            if (d == null) return false;
            return m == FarmMachineKind.Dairy ? d.hasDairyMachine : d.hasKettleMachine;
        }

        public static bool TryGetRecipe(FarmItem output, out FarmRecipe recipe)
        {
            for (int i = 0; i < Recipes.Length; i++)
            {
                if (Recipes[i].Output == output) { recipe = Recipes[i]; return true; }
            }
            recipe = default;
            return false;
        }

        public static void RecipesFor(FarmMachineKind m, List<FarmRecipe> into)
        {
            into.Clear();
            for (int i = 0; i < Recipes.Length; i++) if (Recipes[i].Machine == m) into.Add(Recipes[i]);
        }

        /// <summary>Jobs of this machine ordered by finish time (finished-but-uncollected first).</summary>
        public static List<FarmMachineJobSaveEntry> JobsOf(FarmMachineKind m)
        {
            var list = new List<FarmMachineJobSaveEntry>();
            SaveData d = Data;
            if (d?.farmMachineJobs == null) return list;
            for (int i = 0; i < d.farmMachineJobs.Count; i++)
            {
                FarmMachineJobSaveEntry j = d.farmMachineJobs[i];
                if (j != null && j.machine == (int)m) list.Add(j);
            }
            list.Sort((a, b) => a.finishUtc.CompareTo(b.finishUtc));
            return list;
        }

        public static int ReadyCount(FarmMachineKind m)
        {
            long now = FarmClock.Now;
            int n = 0;
            List<FarmMachineJobSaveEntry> jobs = JobsOf(m);
            for (int i = 0; i < jobs.Count; i++) if (jobs[i].finishUtc <= now) n++;
            return n;
        }

        public static bool TryBuyMachine(FarmMachineKind m, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            string name = MachineName(m, en);
            if (IsOwned(m))
            {
                feedback = en ? $"{name} is already set up." : $"{name} zaten kurulu.";
                return false;
            }
            int cost = MachineCost(m);
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = en ? $"Need {cost} ₺ to set up the {name}." : $"{name} kurmak için {cost} ₺ gerekiyor.";
                return false;
            }
            if (m == FarmMachineKind.Dairy) d.hasDairyMachine = true;
            else d.hasKettleMachine = true;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            feedback = en ? $"{name} set up! Turn your harvest into pricier goods." : $"{name} kuruldu! Artık ürünlerini daha değerli mallara dönüştürebilirsin.";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        public static bool TryStart(FarmItem output, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null || !TryGetRecipe(output, out FarmRecipe r)) return false;

            string machineName = MachineName(r.Machine, en);
            string outName = FarmItems.Name(output, en);
            if (!IsOwned(r.Machine))
            {
                feedback = en ? $"Set up the {machineName} first." : $"Önce {machineName} kurulmalı.";
                return false;
            }
            List<FarmMachineJobSaveEntry> jobs = JobsOf(r.Machine);
            if (jobs.Count >= QueueCapacity)
            {
                feedback = en ? $"{machineName} queue is full ({QueueCapacity}). Collect finished goods first." : $"{machineName} sırası dolu ({QueueCapacity}). Önce bitenleri topla.";
                return false;
            }
            int have = FarmItems.Count(d, r.Input);
            if (have < r.InputCount)
            {
                string inName = FarmItems.Name(r.Input, en);
                feedback = en ? $"{outName} needs {r.InputCount} {inName} (you have {have})." : $"{outName} için {r.InputCount} {inName} gerekiyor (sende {have} var).";
                return false;
            }

            FarmItems.Add(d, r.Input, -r.InputCount);
            long start = FarmClock.Now;
            for (int i = 0; i < jobs.Count; i++) start = Math.Max(start, jobs[i].finishUtc);
            d.farmMachineJobs.Add(new FarmMachineJobSaveEntry
            {
                machine = (int)r.Machine,
                output = (int)output,
                finishUtc = start + (long)(r.Seconds * TimeSpan.TicksPerSecond)
            });
            SaveManager.Instance.Save();
            GameFeelAudio.PlayUiClick();
            double wait = (start - FarmClock.Now) / (double)TimeSpan.TicksPerSecond + r.Seconds;
            feedback = en
                ? $"{outName} started — ready in {FarmEconomyManager.FormatDuration(wait, true)}."
                : $"{outName} hazırlanıyor — {FarmEconomyManager.FormatDuration(wait, false)} sonra hazır.";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        /// <summary>Moves every finished job of this machine into the basket. Returns how many goods were collected.</summary>
        public static int Collect(FarmMachineKind m, out string feedback)
        {
            SaveData d = Data;
            bool en = IsEn;
            feedback = string.Empty;
            if (d?.farmMachineJobs == null || SaveManager.Instance == null) return 0;

            long now = FarmClock.Now;
            var got = new Dictionary<FarmItem, int>();
            int total = 0;
            for (int i = d.farmMachineJobs.Count - 1; i >= 0; i--)
            {
                FarmMachineJobSaveEntry j = d.farmMachineJobs[i];
                if (j == null || j.machine != (int)m || j.finishUtc > now) continue;
                FarmItem item = (FarmItem)j.output;
                FarmItems.Add(d, item, 1);
                got.TryGetValue(item, out int c);
                got[item] = c + 1;
                total++;
                d.farmMachineJobs.RemoveAt(i);
            }
            if (total == 0)
            {
                feedback = en ? "Nothing is ready yet." : "Henüz hazır ürün yok.";
                return 0;
            }

            d.totalFarmGoodsProduced += total;
            NeighborhoodReputation.AddReputation(3 * total, en ? "Farm Workshop" : "Çiftlik Atölyesi");
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();

            var parts = new List<string>();
            foreach (KeyValuePair<FarmItem, int> kv in got) parts.Add($"+{kv.Value} {FarmItems.Name(kv.Key, en)}");
            feedback = (en ? "Collected: " : "Toplandı: ") + string.Join(", ", parts);
            FarmEconomyManager.RaiseFarmDataChanged();
            return total;
        }

        /// <summary>One-line live status: "Yoğurt · 1 dk 20 sn  •  2 sırada  •  1 hazır".</summary>
        public static string StatusLine(FarmMachineKind m, bool en)
        {
            if (!IsOwned(m))
            {
                return en ? $"Not set up — {MachineCost(m)} ₺" : $"Kurulu değil — {MachineCost(m)} ₺";
            }
            List<FarmMachineJobSaveEntry> jobs = JobsOf(m);
            if (jobs.Count == 0) return en ? "Idle — pick a recipe" : "Boş — bir tarif seç";

            long now = FarmClock.Now;
            int ready = 0;
            FarmMachineJobSaveEntry running = null;
            int waiting = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                if (jobs[i].finishUtc <= now) ready++;
                else if (running == null) running = jobs[i];
                else waiting++;
            }
            var parts = new List<string>();
            if (running != null)
            {
                parts.Add($"{FarmItems.Name((FarmItem)running.output, en)} · {FarmEconomyManager.FormatDuration(FarmClock.SecondsUntil(running.finishUtc), en)}");
            }
            if (waiting > 0) parts.Add(en ? $"{waiting} queued" : $"{waiting} sırada");
            if (ready > 0) parts.Add(en ? $"{ready} READY" : $"{ready} HAZIR");
            return string.Join("  •  ", parts);
        }
    }

    /// <summary>
    /// Farm order board: neighbours, shops and the bazaar ask for specific baskets (crops, animal products and,
    /// once the machines exist, processed goods) and pay well above the market price. Three slots; a delivered or
    /// skipped order is replaced after a short real-time wait.
    /// </summary>
    public static class FarmOrderManager
    {
        public const int SlotCount = 3;
        public const float RefillSeconds = 45f;
        public const float SkipSeconds = 150f;
        public const float RewardMarkup = 1.4f;

        private struct Customer
        {
            public string Id, Tr, En;
            public Customer(string id, string tr, string en) { Id = id; Tr = tr; En = en; }
        }

        private static readonly Customer[] Customers =
        {
            new Customer("selman", "Selman Bakkal", "Selman's Grocery"),
            new Customer("fatma", "Fatma Teyze", "Aunt Fatma"),
            new Customer("firinci", "Fırıncı Hasan", "Hasan the Baker"),
            new Customer("muhtar", "Muhtar Rıza", "Headman Rıza"),
            new Customer("kantin", "Okul Kantini", "School Canteen"),
            new Customer("kahve", "Köy Kahvesi", "Village Teahouse"),
            new Customer("pazar", "Salı Pazarı", "Tuesday Bazaar"),
            new Customer("lokanta", "Esnaf Lokantası", "Local Diner"),
        };

        private static SaveData Data => FarmEconomyManager.Data;

        public static string CustomerName(string id, bool en)
        {
            for (int i = 0; i < Customers.Length; i++)
                if (Customers[i].Id == id) return en ? Customers[i].En : Customers[i].Tr;
            return en ? "Neighbour" : "Komşu";
        }

        public static bool IsActive(FarmOrderSaveEntry o) => o != null && o.items != null && o.items.Count > 0;

        /// <summary>Makes sure there are <see cref="SlotCount"/> slots and fills every empty slot whose wait is over.</summary>
        public static List<FarmOrderSaveEntry> EnsureOrders()
        {
            SaveData d = Data;
            if (d == null) return new List<FarmOrderSaveEntry>();
            if (d.farmOrders == null) d.farmOrders = new List<FarmOrderSaveEntry>();
            bool changed = false;
            while (d.farmOrders.Count < SlotCount) { d.farmOrders.Add(new FarmOrderSaveEntry()); changed = true; }

            long now = FarmClock.Now;
            for (int i = 0; i < SlotCount; i++)
            {
                FarmOrderSaveEntry o = d.farmOrders[i];
                if (!IsActive(o) && o.readyAtUtc <= now)
                {
                    Generate(o, d);
                    changed = true;
                }
            }
            if (changed && SaveManager.Instance != null) SaveManager.Instance.Save();
            return d.farmOrders;
        }

        public static int ActiveCount()
        {
            List<FarmOrderSaveEntry> list = EnsureOrders();
            int n = 0;
            for (int i = 0; i < list.Count && i < SlotCount; i++) if (IsActive(list[i])) n++;
            return n;
        }

        public static int DeliverableCount()
        {
            List<FarmOrderSaveEntry> list = EnsureOrders();
            int n = 0;
            for (int i = 0; i < list.Count && i < SlotCount; i++) if (CanDeliver(list[i])) n++;
            return n;
        }

        /// <summary>True when the basket holds something an active order asks for (so a blind "sell all" would hurt).</summary>
        public static bool BasketHasOrderItems()
        {
            SaveData d = Data;
            if (d?.farmOrders == null) return false;
            for (int s = 0; s < d.farmOrders.Count; s++)
            {
                FarmOrderSaveEntry o = d.farmOrders[s];
                if (!IsActive(o)) continue;
                for (int i = 0; i < o.items.Count; i++)
                    if (FarmItems.Count(d, (FarmItem)o.items[i]) > 0) return true;
            }
            return false;
        }

        public static bool CanDeliver(FarmOrderSaveEntry o)
        {
            SaveData d = Data;
            if (d == null || !IsActive(o)) return false;
            for (int i = 0; i < o.items.Count; i++)
            {
                if (FarmItems.Count(d, (FarmItem)o.items[i]) < o.counts[i]) return false;
            }
            return true;
        }

        public static bool TryDeliver(int slot, out string feedback)
        {
            SaveData d = Data;
            bool en = LocalizationService.IsEnglish;
            feedback = string.Empty;
            List<FarmOrderSaveEntry> list = EnsureOrders();
            if (d == null || SaveManager.Instance == null || slot < 0 || slot >= list.Count) return false;
            FarmOrderSaveEntry o = list[slot];
            if (!IsActive(o)) return false;
            if (!CanDeliver(o))
            {
                feedback = en ? "Not enough items in your basket for this order yet." : "Bu sipariş için sepetinde yeterli ürün yok.";
                return false;
            }

            for (int i = 0; i < o.items.Count; i++) FarmItems.Add(d, (FarmItem)o.items[i], -o.counts[i]);
            int earned = Mathf.RoundToInt(o.reward * NeighborhoodReputation.GetJobRewardMultiplier());
            string who = CustomerName(o.customerId, en);
            int rep = 6 + o.items.Count * 3;

            Clear(o, RefillSeconds);
            d.totalFarmOrdersDelivered++;
            SaveManager.Instance.AddMoney(earned);
            NeighborhoodReputation.AddReputation(rep, en ? "Farm Order" : "Çiftlik Siparişi");
            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();

            feedback = en ? $"Delivered to {who}! +{earned} ₺" : $"{who} siparişi teslim edildi! +{earned} ₺";
            FarmEconomyManager.RaiseFarmDataChanged();
            return true;
        }

        public static void Skip(int slot, out string feedback)
        {
            bool en = LocalizationService.IsEnglish;
            feedback = string.Empty;
            List<FarmOrderSaveEntry> list = EnsureOrders();
            if (slot < 0 || slot >= list.Count || !IsActive(list[slot])) return;
            string who = CustomerName(list[slot].customerId, en);
            Clear(list[slot], SkipSeconds);
            SaveManager.Instance?.Save();
            feedback = en
                ? $"Skipped {who}'s order. A new one arrives in {FarmEconomyManager.FormatDuration(SkipSeconds, true)}."
                : $"{who} siparişi geçildi. Yenisi {FarmEconomyManager.FormatDuration(SkipSeconds, false)} sonra gelir.";
            FarmEconomyManager.RaiseFarmDataChanged();
        }

        private static void Clear(FarmOrderSaveEntry o, float waitSeconds)
        {
            o.items.Clear();
            o.counts.Clear();
            o.reward = 0;
            o.customerId = string.Empty;
            o.readyAtUtc = FarmClock.InSeconds(waitSeconds);
        }

        private static void Generate(FarmOrderSaveEntry o, SaveData d)
        {
            // Pool: crops & animal products always; processed goods once their machine exists
            var pool = new List<FarmItem>
            {
                FarmItem.Tomato, FarmItem.Pepper, FarmItem.Strawberry, FarmItem.Sunflower,
                FarmItem.Egg, FarmItem.Milk, FarmItem.Wool
            };
            if (d.hasDairyMachine) { pool.Add(FarmItem.Yogurt); pool.Add(FarmItem.Cheese); }
            if (d.hasKettleMachine) { pool.Add(FarmItem.TomatoPaste); pool.Add(FarmItem.Jam); }

            // Avoid two slots asking for the same customer at once
            var usedCustomers = new HashSet<string>();
            if (d.farmOrders != null)
                for (int i = 0; i < d.farmOrders.Count; i++)
                    if (IsActive(d.farmOrders[i])) usedCustomers.Add(d.farmOrders[i].customerId);
            Customer c = Customers[Random.Range(0, Customers.Length)];
            for (int tries = 0; tries < 8 && usedCustomers.Contains(c.Id); tries++) c = Customers[Random.Range(0, Customers.Length)];

            int kinds = Random.value < 0.45f ? 1 : (Random.value < 0.75f ? 2 : 3);
            o.items.Clear();
            o.counts.Clear();
            int value = 0;
            for (int k = 0; k < kinds && pool.Count > 0; k++)
            {
                int pick = Random.Range(0, pool.Count);
                // Processed goods are favoured a little so the machines pay off
                if (FarmItems.IsProcessed(pool[pool.Count - 1]) && Random.value < 0.35f) pick = pool.Count - 1 - Random.Range(0, 2);
                pick = Mathf.Clamp(pick, 0, pool.Count - 1);
                FarmItem item = pool[pick];
                pool.RemoveAt(pick);

                int count = FarmItems.IsProcessed(item) ? Random.Range(1, 3)
                    : item <= FarmItem.Sunflower ? Random.Range(2, 6)
                    : Random.Range(2, 5);
                o.items.Add((int)item);
                o.counts.Add(count);
                value += count * FarmItems.SellPrice(item);
            }
            o.customerId = c.Id;
            o.reward = Mathf.Max(20, Mathf.RoundToInt(value * RewardMarkup / 5f) * 5);
            o.readyAtUtc = 0;
        }

        /// <summary>"4 Domates (3/4), 1 Salça (0/1)".</summary>
        public static string ItemsLine(FarmOrderSaveEntry o, bool en)
        {
            if (!IsActive(o)) return string.Empty;
            SaveData d = Data;
            var parts = new List<string>();
            for (int i = 0; i < o.items.Count; i++)
            {
                FarmItem item = (FarmItem)o.items[i];
                int have = FarmItems.Count(d, item);
                parts.Add($"{o.counts[i]} {FarmItems.Name(item, en)} ({Mathf.Min(have, o.counts[i])}/{o.counts[i]})");
            }
            return string.Join(", ", parts);
        }
    }
}
