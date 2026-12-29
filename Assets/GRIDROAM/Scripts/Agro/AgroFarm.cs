using System;
using System.Linq;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>Everything the farmer decides: buying, renting, building, hiring, caring. Pure data, pay returns false when the wallet is too thin.</summary>
    public static class AgroFarm
    {
        public const int StartCost = 250;
        public const float ConstructionAdSpeedupHours = 2f;
        private static bool En => LocalizationService.IsEnglish;
        private static AgroConfig C => AgroCatalog.Config;
        private static string T(string tr, string en) => En ? en : tr;

        private static bool Fail(out string why, string tr, string en) { why = En ? en : tr; return false; }
        private static bool Poor(out string why, float cost) => Fail(out why, $"{cost:N0} ₺ gerekiyor", $"You need {cost:N0} ₺");
        private static bool Locked(AgroSave s, int level, out string why) { why = ""; if (AgroCatalog.Level(s) >= level) return false; why = T($"Çiftçilik seviyesi {level} gerekiyor", $"Needs farming level {level}"); return true; }

        /// <summary>Lease of the first field for five days, a hand tool set and seed to begin with.</summary>
        public static bool Start(AgroSave s, float now, Func<float, bool> pay, out string why)
        {
            why = ""; if (s.started) return true; if (!pay(StartCost)) return Poor(out why, StartCost);
            AgroSim.Ensure(s); s.started = true; s.lastHour = now; s.version = 1; s.season = AgroWeather.SeasonOf(now); s.fields.Find(f => f.id == "f1").rentUntil = now + 120f; AgroSim.Today(s, now).other += StartCost;
            string first = AgroWeather.SeasonOf(now) == 1 ? "corn" : AgroWeather.SeasonOf(now) == 3 ? "lettuce" : "wheat"; AgroSim.Add(s, "seed_" + first, 10f, 1f, now); AgroSim.Add(s, "organic", 10f, 1f, now); s.fields.Find(f => f.id == "f1").plan = first;
            AgroSim.Log(s, now, "Çiftlik kuruldu", "The farm was founded"); AgroSim.MakeContracts(s, now, new System.Random((int)now)); return true;
        }

        public static bool BuyField(AgroSave s, string id, float now, Func<float, bool> pay, out string why)
        {
            FieldDef d = AgroCatalog.Field(id); AgroField f = s.fields.Find(x => x.id == id); if (f.owned) return Fail(out why, "Zaten senin", "Already yours"); if (Locked(s, d.level, out why)) return false; if (!pay(d.price)) return Poor(out why, d.price);
            f.owned = true; AgroSim.Today(s, now).other += d.price; AgroSim.Log(s, now, d.nameTr + " satın alındı", d.nameEn + " bought"); return true;
        }

        public static bool SellField(AgroSave s, string id, float now, Func<float, bool> pay, out string why)
        {
            FieldDef d = AgroCatalog.Field(id); AgroField f = s.fields.Find(x => x.id == id); if (!f.owned) return Fail(out why, "Bu tarla senin değil", "You do not own it"); if (f.crop != "") return Fail(out why, "Önce ürünü kaldır", "Clear the crop first");
            why = ""; f.owned = false; f.irrigation = 0; pay(-d.price * .75f); AgroSim.Today(s, now).income += d.price * .75f; return true;
        }

        public static bool RentField(AgroSave s, string id, int days, float now, Func<float, bool> pay, out string why)
        {
            FieldDef d = AgroCatalog.Field(id); AgroField f = s.fields.Find(x => x.id == id); if (f.owned) return Fail(out why, "Zaten senin", "Already yours"); if (Locked(s, d.level - 1, out why)) return false; float cost = d.rent * days; if (!pay(cost)) return Poor(out why, cost);
            f.rentUntil = Mathf.Max(now, f.rentUntil) + days * 24f; AgroSim.Today(s, now).rent += cost; return true;
        }

        public static bool Irrigation(AgroSave s, AgroField f, int kind, float now, Func<float, bool> pay, out string why)
        {
            FieldDef d = AgroCatalog.Field(f.id); if (kind <= f.irrigation) return Fail(out why, "Zaten kurulu", "Already installed"); if (Locked(s, kind, out why)) return false; float cost = (C.irrigationCost[kind] - C.irrigationCost[f.irrigation]) * (d.kind == "greenhouse" ? .3f : d.w * d.l / 238f); if (!pay(cost)) return Poor(out why, cost); f.irrigation = kind; AgroSim.Today(s, now).other += cost; return true;
        }

        public static string IrrigationName(int k) => (En ? new[] { "By hand", "Hose", "Sprinklers", "Drip lines", "Automatic" } : new[] { "Elle", "Hortum", "Fıskiye", "Damla sulama", "Otomatik" })[k];

        public static bool BuyItem(AgroSave s, string item, float amount, float now, Func<float, bool> pay, out string why)
        {
            ItemDef d = AgroCatalog.Item(item); why = ""; CropDef c = item.StartsWith("seed_") ? AgroCatalog.Crop(item.Substring(5)) : null; if (c != null && Locked(s, c.level, out why)) return false;
            float room = AgroSim.Capacity(s, d.store, now) - AgroSim.Used(s, d.store); if (room < amount) return Fail(out why, $"Depoda yer yok ({room:0} birim boş)", $"No storage room ({room:0} units free)"); float cost = d.buy * amount; if (!pay(cost)) return Poor(out why, cost);
            AgroSim.Add(s, item, amount, 1f, now); AgroDay t = AgroSim.Today(s, now); if (c != null) t.seed += cost; else if (item == "feed") t.feed += cost; else if (item == "fuel") t.fuel += cost; else t.other += cost; return true;
        }

        public static bool BuyMachine(AgroSave s, string def, float now, Func<float, bool> pay, out string why)
        {
            MachineDef d = AgroCatalog.Machine(def); if (Locked(s, d.level, out why)) return false; if (s.machines.Count(m => m.def == def) >= 2) return Fail(out why, "Aynısından en fazla iki tane", "Two of the same at most"); if (!pay(d.price)) return Poor(out why, d.price);
            s.machines.Add(new AgroMachine { uid = ++s.uid, def = def }); AgroSim.Today(s, now).other += d.price; return true;
        }

        public static bool SellMachine(AgroSave s, AgroMachine m, float now, Func<float, bool> pay, out string why)
        {
            why = ""; if (m.amount > .5f) return Fail(out why, "Önce yükü boşalt", "Unload it first"); MachineDef d = AgroCatalog.Machine(m.def); float back = d.price * Mathf.Lerp(.6f, .25f, m.wear); foreach (AgroMachine o in s.machines) if (o.attached == m.uid.ToString()) o.attached = ""; s.machines.Remove(m); pay(-back); AgroSim.Today(s, now).income += back; return true;
        }

        public static bool Refuel(AgroSave s, AgroMachine m, out string why)
        {
            MachineDef d = AgroCatalog.Machine(m.def); float want = (1f - m.fuel) * d.tank; if (want < .5f) return Fail(out why, "Depo zaten dolu", "The tank is full"); float have = Mathf.Min(want, AgroSim.Have(s, "fuel")); if (have < .5f) return Fail(out why, "Mazot yok, depodan al", "No diesel in store, buy some"); why = ""; AgroSim.Take(s, "fuel", have); m.fuel = Mathf.Min(1f, m.fuel + have / d.tank); return true;
        }

        /// <summary>The workshop saves parts: without one a service needs two spares and never gets the machine like new.</summary>
        public static bool Service(AgroSave s, AgroMachine m, float now, out string why)
        {
            if (m.wear < .05f) return Fail(out why, "Bakıma gerek yok", "No service needed"); int shop = AgroSim.Level(s, "workshop", now); float need = shop > 0 ? Mathf.Max(1f, 3f - shop) * .5f + .5f : 2f; if (!AgroSim.Take(s, "spares", need)) return Fail(out why, $"{need:0.#} yedek parça gerekiyor", $"Needs {need:0.#} spare parts");
            why = ""; m.wear = shop > 0 ? 0f : Mathf.Min(m.wear, .25f); return true;
        }

        public static float BuildCost(AgroSave s, FarmBuildingDef d) { AgroBuilding b = AgroSim.Building(s, d.id); return d.cost * (1f + .7f * (b?.level ?? 0)); }

        public static bool Build(AgroSave s, string def, float now, Func<float, bool> pay, out string why)
        {
            FarmBuildingDef d = AgroCatalog.Building(def); AgroBuilding b = AgroSim.Building(s, def); int next = (b?.level ?? 0) + 1; if (next > (def == "fence" ? 1 : d.max)) return Fail(out why, "En üst seviyede", "Already at the top level"); if (b != null && b.ready > now) return Fail(out why, "İnşaat sürüyor", "Under construction"); if (Locked(s, d.level + next - 1, out why)) return false;
            float buildHours = d.hours * (OurWorldIapManager.HasSimAgroMaster ? 0.5f : 1f);
            float cost = BuildCost(s, d); if (!pay(cost)) return Poor(out why, cost); if (b == null) { b = new AgroBuilding { def = def }; s.buildings.Add(b); } b.level = next; b.ready = now + buildHours; AgroSim.Today(s, now).other += cost; s.xp += 15; AgroSim.Log(s, now, d.nameTr + " inşaatı başladı", "Work on the " + d.nameEn.ToLowerInvariant() + " began"); return true;
        }

        /// <summary>Shortens an active farm building construction by <paramref name="hours"/> (e.g. 2 h via rewarded ad).</summary>
        public static bool SpeedUpBuilding(AgroSave s, string def, float now, float hours, out float remaining, out bool completed, out string why)
        {
            remaining = 0f; completed = false; why = "";
            if (s == null || string.IsNullOrEmpty(def) || hours <= 0f) return Fail(out why, "Geçersiz inşaat", "Invalid construction");
            FarmBuildingDef d = AgroCatalog.Building(def);
            AgroBuilding b = AgroSim.Building(s, def);
            if (d == null || b == null || b.ready <= now) return Fail(out why, "Bu bina şu an inşaatta değil", "This building is not under construction");
            b.ready = Mathf.Max(now, b.ready - hours);
            remaining = Mathf.Max(0f, b.ready - now);
            completed = remaining <= 0.001f;
            if (completed)
            {
                b.ready = now;
                remaining = 0f;
                AgroSim.Log(s, now, d.nameTr + " inşaatı tamamlandı", d.nameEn + " construction finished");
            }
            return true;
        }

        public static bool Hire(AgroSave s, string role, float now, System.Random rnd, out string why)
        {
            if (s.workers.Count >= 8) return Fail(out why, "En fazla 8 çalışan", "Eight workers at most"); why = ""; string[] names = { "Hasan", "Emine", "Yusuf", "Fatma", "İbrahim", "Zeynep", "Kemal", "Hatice", "Osman", "Gül", "Recep", "Nuray" }; string n = names.Where(x => !s.workers.Exists(w => w.name == x)).OrderBy(_ => rnd.Next()).First();
            s.workers.Add(new AgroWorker { uid = ++s.uid, name = n, role = role, skill = 1 + rnd.Next(3) }); return true;
        }

        /// <summary>Ordinary, selected and champion lines: value, price factor and farming level.</summary>
        public static readonly float[] LineValue = { 1f, 1.18f, 1.36f }, LinePrice = { 1f, 1.6f, 2.5f }; public static readonly int[] LineLevel = { 1, 4, 6 };
        public static bool BuyAnimal(AgroSave s, string kind, bool female, bool grown, float now, Func<float, bool> pay, System.Random rnd, out string why, int line = 0)
        {
            AnimalDef d = AgroCatalog.Animal(kind); if (Locked(s, Mathf.Max(d.level, LineLevel[line]), out why)) return false; int room = AgroSim.Room(s, d.building, now); if (AgroSim.Living(s, d.building) >= room) return room == 0 ? Fail(out why, "Önce kur: " + AgroCatalog.Building(d.building).nameTr, "Build first: " + AgroCatalog.Building(d.building).nameEn) : Fail(out why, "Barınakta yer yok", "No room in the shelter"); float cost = d.price * (grown ? 1f : .45f) * LinePrice[line]; if (!pay(cost)) return Poor(out why, cost);
            AgroSim.Buy(s, kind, female, grown, now, rnd, LineValue[line]); AgroSim.Today(s, now).other += cost; return true;
        }

        public static bool SellAnimal(AgroSave s, AgroAnimal a, float now, Func<float, bool> pay, out string why)
        {
            why = ""; int v = AgroSim.SaleValue(a); s.animals.Remove(a); pay(-v); AgroSim.Today(s, now).income += v; s.seasonProfit += v; AgroSim.Log(s, now, $"{a.name} satıldı: {v} ₺", $"{a.name} sold: {v} ₺"); return true;
        }

        public static bool Treat(AgroSave s, AgroAnimal a, float now, Func<float, bool> pay, out string why)
        {
            if (!a.sick && a.health > .9f) return Fail(out why, "Sağlığı yerinde", "In good health"); if (!pay(C.vetPrice)) return Poor(out why, C.vetPrice); why = ""; a.sick = false; a.health = Mathf.Max(a.health, .75f); AgroSim.Today(s, now).care += C.vetPrice; s.animalXp += 5; return true;
        }

        public static bool Feed(AgroSave s, AgroBuilding b, out string why)
        {
            float cap = AgroSim.TroughSize(s, b), want = cap - b.feed; if (want < 1f) return Fail(out why, "Yemlik dolu", "The trough is full"); float have = Mathf.Min(want, AgroSim.Have(s, "feed")); string item = "feed"; if (have < 1f) { item = "hay"; have = Mathf.Min(want, AgroSim.Have(s, "hay")); } if (have < 1f) return Fail(out why, "Depoda yem yok", "No feed in store"); why = ""; AgroSim.Take(s, item, have); b.feed += have; s.animalXp += 1; return true;
        }

        public static bool Water(AgroSave s, AgroBuilding b, out string why)
        {
            float want = AgroSim.TroughSize(s, b) - b.water; if (want < 1f) return Fail(out why, "Suluk dolu", "The water trough is full"); float have = Mathf.Min(want, s.tank); if (have < 1f) return Fail(out why, "Su deposu boş", "The water tank is empty"); why = ""; s.tank -= have; b.water += have; s.animalXp += 1; return true;
        }

        public static bool Clean(AgroSave s, AgroBuilding b, float now, out string why)
        {
            if (b.dirt < .05f) return Fail(out why, "Zaten temiz", "Already clean"); why = ""; AgroSim.Add(s, "manure", b.dirt * 8f, 1f, now); b.dirt = 0f; foreach (AgroAnimal a in s.animals) if (AgroCatalog.Animal(a.kind).building == b.def) a.clean = 1f; s.animalXp += 3; return true;
        }

        public static bool FillTank(AgroSave s, float now, Func<float, bool> pay, out string why)
        {
            float want = AgroSim.TankSize(s, now) - s.tank; if (want < 1f) return Fail(out why, "Su deposu dolu", "The tank is full"); float cost = want * C.waterPrice; if (!pay(cost)) return Poor(out why, cost); why = ""; s.tank += want; AgroSim.Today(s, now).other += cost; return true;
        }
    }
}
