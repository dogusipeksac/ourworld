using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>
    /// Runs an owned workshop or car wash hour by hour: customers arrive, get a quote, wait, are served by staff and pay.
    /// Pure logic on the save, so it behaves the same while the player watches, sleeps or is on the other side of the map.
    /// </summary>
    public static class BusinessSim
    {
        public const int Waiting = 0, Queued = 1, InBay = 2;
        private static readonly string[] Names = { "Ayşe", "Mehmet", "Zeynep", "Emre", "Fatma", "Burak", "Elif", "Hakan", "Selin", "Murat", "Derya", "Okan", "Gül", "Serkan", "Nur", "Tolga" };
        private static readonly string[] Staff = { "Cem Usta", "Yusuf", "Kerem", "Sevgi", "Halil", "Deniz K.", "Oya", "Barış", "Tuna", "İlker" };
        private static BusinessConfig C => AutomotiveCatalog.Config.business;

        public static BusinessTier Tier(AutoBusiness b, bool wash) => (wash ? C.washTiers : C.repairTiers)[Mathf.Clamp(b.tier, 0, 3)];
        public static BusinessTier NextTier(AutoBusiness b, bool wash) => b.tier >= 3 ? null : (wash ? C.washTiers : C.repairTiers)[b.tier + 1];

        /// <summary>Repairs this workshop's equipment can handle.</summary>
        public static IEnumerable<RepairDef> Repairs(AutoBusiness b) => AutomotiveCatalog.Config.repairs.Where(r => r.level <= 1 + Tier(b, false).equipment);
        public static IEnumerable<WashServiceDef> Washes(AutoBusiness b) => C.washServices.Where(w => w.tier <= Tier(b, true).equipment);

        public static string[] Materials(BusinessJob j, bool wash) => wash ? AutomotiveCatalog.Get<WashServiceDef>(j.service).stock : AutomotiveCatalog.Get<RepairDef>(j.service).parts;
        public static string ServiceName(BusinessJob j, bool wash) => wash ? AutomotiveCatalog.Get<WashServiceDef>(j.service).Name : AutomotiveCatalog.Get<RepairDef>(j.service).Name;

        public static int MaterialCost(string service, bool wash) => wash
            ? AutomotiveCatalog.Get<WashServiceDef>(service).stock.Sum(p => Mathf.CeilToInt(AutomotiveCatalog.Get<PartDef>(p).price / (float)PartsStore.UsesPerPack(p)))
            : AutomotiveCatalog.Get<RepairDef>(service).parts.Sum(p => AutomotiveCatalog.Get<PartDef>(p).price);

        /// <summary>Fair market price: materials with a trade margin plus labour.</summary>
        public static int FairPrice(string service, bool wash) => wash ? AutomotiveCatalog.Get<WashServiceDef>(service).price : Mathf.CeilToInt(MaterialCost(service, false) * 1.35f + AutomotiveCatalog.Get<RepairDef>(service).labour * 1.8f + 15f);
        public static int Price(AutoBusiness b, string service, bool wash) => Mathf.CeilToInt(FairPrice(service, wash) * b.priceFactor);

        /// <summary>Hours of work for one person.</summary>
        public static float WorkHours(string service, bool wash) => wash ? AutomotiveCatalog.Get<WashServiceDef>(service).minutes / 60f : .5f + AutomotiveCatalog.Get<RepairDef>(service).steps.Length * .22f;

        /// <summary>Chance that the customer says yes; expensive shops need a good name.</summary>
        public static float AcceptChance(AutoBusiness b) => Mathf.Clamp01(1.35f + b.reputation / 250f - .72f * b.priceFactor * b.priceFactor);

        public static bool Buy(SaveData d, bool wash, Func<int, bool> pay)
        {
            AutoBusiness b = wash ? d.automotive.wash : d.automotive.workshop;
            if (b.owned || !pay(wash ? C.washPrice : C.repairPrice)) return false;
            b.owned = true; b.open = true; b.tier = 0; b.reputation = 25f; b.satisfaction = .7f; b.priceFactor = 1f; b.lastHour = -1f;
            foreach (string p in wash ? new[] { "shampoo" } : new[] { "oil_kit", "brake_pads", "battery" }) if (AutomotiveCatalog.Get<PartDef>(p) != null) PartsStore.Add(b.stock, p, 2, .9f);
            return true;
        }

        public static BusinessDay Today(AutoBusiness b, int day)
        {
            if (b.ledger.Count > 0 && b.ledger[0].day == day) return b.ledger[0];
            b.ledger.Insert(0, new BusinessDay { day = day });
            if (b.ledger.Count > 14) b.ledger.RemoveAt(14);
            return b.ledger[0];
        }

        public static void Expense(AutoBusiness b, int day, int amount) { b.cash -= amount; Today(b, day).expenses += amount; }

        public static bool Hire(AutoBusiness b, bool wash, int skill, System.Random rnd)
        {
            if (b.staff.Count >= Tier(b, wash).staff) return false;
            string name = Staff.OrderBy(_ => rnd.Next()).FirstOrDefault(n => !b.staff.Exists(w => w.name == n)) ?? "Usta";
            b.staff.Add(new Worker { id = "w" + ++b.uid, name = name, skill = Mathf.Clamp(skill, 1, 3) });
            return true;
        }

        public static float Wage(Worker w) => C.wagePerHour * (.7f + .3f * w.skill);

        public static bool Upgrade(AutoBusiness b, bool wash, Func<int, bool> pay)
        {
            BusinessTier next = NextTier(b, wash);
            if (next == null || b.reputation < next.reputation || !pay(next.cost)) return false;
            b.tier++; return true;
        }

        // --- Time --------------------------------------------------------------------------------------------------

        /// <summary>Catches up to the game clock in quarter-hour steps, at most one week.</summary>
        public static int Advance(SaveData d, float now, System.Random rnd)
        {
            int steps = 0;
            foreach (bool wash in new[] { false, true })
            {
                AutoBusiness b = wash ? d.automotive.wash : d.automotive.workshop;
                if (!b.owned) continue;
                if (b.lastHour < 0f || b.lastHour > now) { b.lastHour = now; b.nextArrival = now + .3f; }
                b.lastHour = Mathf.Max(b.lastHour, now - 168f);
                while (now - b.lastHour >= .25f) { b.lastHour += .25f; Step(b, wash, b.lastHour, .25f, rnd); steps++; }
            }
            return steps;
        }

        public static void Step(AutoBusiness b, bool wash, float now, float dt, System.Random rnd)
        {
            int day = Mathf.FloorToInt(now / 24f); float hour = Mathf.Repeat(now, 24f);
            bool open = b.open && hour >= C.openHour && hour < C.closeHour;
            BusinessTier tier = Tier(b, wash);
            // Rent runs all day; wages only during opening hours. Whole coins are booked once an hour.
            if (Mathf.Repeat(hour, 1f) < dt * .5f || Mathf.Repeat(hour, 1f) > 1f - dt * .5f)
            {
                float cost = C.rentPerHour * (1f + .6f * b.tier) * .25f + (open ? b.staff.Sum(Wage) : 0f);
                Expense(b, day, Mathf.CeilToInt(cost));
            }
            if (open && now >= b.nextArrival)
            {
                if (b.jobs.Count < tier.bays + 4) Arrive(b, wash, now, rnd);
                float rate = (wash ? 1.1f : .55f) * (.45f + b.reputation / 70f) * (.8f + .3f * tier.bays); // customers per hour
                b.nextArrival = now + Mathf.Clamp((float)(-Math.Log(1.0 - rnd.NextDouble() * .98)) / rate, .2f, 6f);
            }
            for (int i = b.jobs.Count - 1; i >= 0; i--)
            {
                BusinessJob j = b.jobs[i];
                if (j.stage == InBay) continue;
                j.patience -= dt;
                if (j.patience > 0f) continue;
                b.jobs.RemoveAt(i); Today(b, day).lost++; Rate(b, .15f, 1.5f);
            }
            if (!open) return;
            Assign(b, wash, now, rnd);
            foreach (Worker w in b.staff)
            {
                BusinessJob j = b.jobs.Find(x => x.stage == InBay && x.worker == w.id);
                w.mood = Mathf.Clamp01(w.mood + (j != null ? -.004f : .006f));
                if (j == null) continue;
                j.progress += dt * Speed(b, w, wash);
                if (j.progress >= j.need) Finish(b, wash, j, .55f + .13f * w.skill + .1f * w.mood, now);
            }
        }

        private static bool HasProBoost(bool wash) => wash ? OurWorldIapManager.HasSimWashTurbo : OurWorldIapManager.HasSimAutoProKit;

        public static float Speed(AutoBusiness b, Worker w, bool wash) => (.55f + .25f * w.skill) * (.8f + .2f * w.mood) * (1f + .16f * (Tier(b, wash).equipment - 1)) * (HasProBoost(wash) ? 2.0f : 1f);

        private static void Arrive(AutoBusiness b, bool wash, float now, System.Random rnd)
        {
            string service;
            if (wash) { WashServiceDef[] all = Washes(b).ToArray(); service = all[rnd.Next(all.Length)].id; }
            else { RepairDef[] all = Repairs(b).ToArray(); service = all[rnd.Next(all.Length)].id; }
            FaultDef[] faults = wash ? new FaultDef[0] : AutomotiveCatalog.Config.faults.Where(f => f.repair == service).ToArray();
            VehicleSpec[] cars = AutomotiveCatalog.Config.vehicles;
            b.jobs.Add(new BusinessJob
            {
                uid = ++b.uid, customer = Names[rnd.Next(Names.Length)], car = cars[rnd.Next(cars.Length)].id, service = service,
                problem = faults.Length > 0 ? faults[rnd.Next(faults.Length)].id : "", need = WorkHours(service, wash), arrivedHour = now, patience = (wash ? 2.2f : 5f) * (.7f + .6f * (float)rnd.NextDouble()), stage = Waiting
            });
        }

        /// <summary>Gives the price; the customer accepts or drives off.</summary>
        public static bool Quote(AutoBusiness b, bool wash, BusinessJob j, System.Random rnd)
        {
            if (j.stage != Waiting) return false;
            j.estimate = Price(b, j.service, wash);
            if (rnd.NextDouble() <= AcceptChance(b)) { j.stage = Queued; j.patience += wash ? 1.5f : 4f; return true; }
            b.jobs.Remove(j); b.reputation = Mathf.Max(0f, b.reputation - .3f);
            return false;
        }

        public static string MissingPart(AutoBusiness b, BusinessJob j, bool wash) => wash && OurWorldIapManager.HasSimWashTurbo ? null : Materials(j, wash).FirstOrDefault(p => !Has(b, p, wash));
        private static bool Has(AutoBusiness b, string part, bool wash) => (wash && OurWorldIapManager.HasSimWashTurbo) || PartsStore.Count(b.stock, part) > 0 || wash && b.stock.Exists(s => s.id == "open_" + part && s.count > 0);

        private static float Use(AutoBusiness b, string part, bool wash)
        {
            if (wash && OurWorldIapManager.HasSimWashTurbo) return 1f;
            if (!wash || PartsStore.UsesPerPack(part) == 1) { PartsStore.Take(b.stock, part, out float q); return q; }
            PartStack open = b.stock.Find(s => s.id == "open_" + part);
            if (open == null) b.stock.Add(open = new PartStack { id = "open_" + part });
            if (open.count <= 0) { PartsStore.Take(b.stock, part, out open.quality); open.count = PartsStore.UsesPerPack(part); }
            open.count--; return open.quality;
        }

        /// <summary>Puts a queued car into a free bay. Without the materials the job cannot start.</summary>
        public static bool Start(AutoBusiness b, bool wash, BusinessJob j, string worker, out string missing)
        {
            missing = null;
            if (j.stage != Queued || b.jobs.Count(x => x.stage == InBay) >= Tier(b, wash).bays) return false;
            missing = MissingPart(b, j, wash);
            if (missing != null) return false;
            float q = 1f;
            foreach (string p in Materials(j, wash)) q = Mathf.Min(q, Use(b, p, wash));
            j.stage = InBay; j.worker = worker; j.progress = 0f; j.partQuality = q;
            return true;
        }

        private static void Assign(AutoBusiness b, bool wash, float now, System.Random rnd)
        {
            // Staff greet customers too: the first free person quotes whoever has waited longest.
            foreach (Worker w in b.staff)
            {
                if (b.jobs.Exists(j => j.stage == InBay && j.worker == w.id)) continue;
                BusinessJob waiting = b.jobs.Find(j => j.stage == Waiting && now - j.arrivedHour >= .24f);
                if (waiting != null) Quote(b, wash, waiting, rnd);
                foreach (BusinessJob j in b.jobs) if (j.stage == Queued && Start(b, wash, j, w.id, out _)) break;
            }
        }

        /// <summary>Hands the car back: payment goes into the till, the customer rates the visit.</summary>
        public static int Finish(AutoBusiness b, bool wash, BusinessJob j, float quality, float now)
        {
            b.jobs.Remove(j);
            float q = Mathf.Clamp01(quality * Mathf.Clamp(j.partQuality <= 0f ? 1f : j.partQuality, .7f, 1.05f));
            float waited = Mathf.Max(0f, now - j.arrivedHour - j.need);
            float happy = Mathf.Clamp01(q * 1.12f - waited * (wash ? .1f : .035f) - Mathf.Max(0f, b.priceFactor - 1f) * .35f);
            int gross = HasProBoost(wash) ? Mathf.RoundToInt(j.estimate * 1.40f) : j.estimate;
            int tip = happy > .85f ? Mathf.CeilToInt(gross * .08f) : 0;
            BusinessDay day = Today(b, Mathf.FloorToInt(now / 24f));
            b.cash += gross + tip; day.revenue += gross + tip; day.served++;
            Rate(b, happy, 1f);
            return gross + tip;
        }

        private static void Rate(AutoBusiness b, float happy, float weight)
        {
            b.satisfaction = Mathf.Lerp(b.satisfaction, happy, .12f * weight);
            b.reputation = Mathf.Clamp(b.reputation + (happy - .58f) * 2.6f * weight, 0f, 100f);
        }
    }
}
