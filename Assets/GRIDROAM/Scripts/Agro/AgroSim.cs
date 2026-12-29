using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Agro
{
    public enum FieldWork { None, Plow, Cultivate, Seed, Fertilize, Spray, Water, Mow, Bale, Harvest, Weed }

    /// <summary>
    /// The farm as numbers: fields, animals, stock, market, staff. No scene objects, so an hour costs microseconds and the farm runs the same
    /// next to the player, across the map, during sleep and in tests.
    /// </summary>
    public static class AgroSim
    {
        // Soil values of one cell.
        public const byte Stubble = 0, Plowed = 1, Fine = 2, Planted = 3, Swath = 4;
        private static AgroConfig C => AgroCatalog.Config;
        private static bool En => LocalizationService.IsEnglish;

        // --- Setup --------------------------------------------------------------------------------------------------------

        public static void Ensure(AgroSave s)
        {
            foreach (FieldDef f in C.fields) if (!s.fields.Exists(x => x.id == f.id)) s.fields.Add(new AgroField { id = f.id, n = .55f, p = .55f, k = .55f });
            foreach (AgroField f in s.fields) Unpack(f);
            // The farm moved to Aydos: machines saved at the old place come to the new yard.
            if (s.site < 1) { s.site = 1; foreach (AgroMachine m in s.machines) m.placed = false; }
        }

        public static int Count(AgroField f) { FieldDef d = AgroCatalog.Field(f.id); return d.w * d.l; }

        public static void Unpack(AgroField f)
        {
            int n = Count(f); if (f.Soil != null && f.Soil.Length == n) return;
            f.Soil = new byte[n]; f.Grow = new byte[n]; f.Moist = new byte[n]; f.Weed = new byte[n]; f.Version++;
            byte[] raw = null; if (!string.IsNullOrEmpty(f.cells)) try { raw = Convert.FromBase64String(f.cells); } catch (FormatException) { }
            if (raw != null && raw.Length == n * 4) { Buffer.BlockCopy(raw, 0, f.Soil, 0, n); Buffer.BlockCopy(raw, n, f.Grow, 0, n); Buffer.BlockCopy(raw, n * 2, f.Moist, 0, n); Buffer.BlockCopy(raw, n * 3, f.Weed, 0, n); return; }
            for (int i = 0; i < n; i++) { f.Moist[i] = 115; f.Weed[i] = (byte)(60 + i * 37 % 70); }
        }

        public static void Pack(AgroSave s)
        {
            foreach (AgroField f in s.fields) { if (f.Soil == null) continue; int n = f.Soil.Length; var raw = new byte[n * 4]; Buffer.BlockCopy(f.Soil, 0, raw, 0, n); Buffer.BlockCopy(f.Grow, 0, raw, n, n); Buffer.BlockCopy(f.Moist, 0, raw, n * 2, n); Buffer.BlockCopy(f.Weed, 0, raw, n * 3, n); f.cells = Convert.ToBase64String(raw); }
        }

        public static bool Usable(AgroSave s, AgroField f, float now) => AgroCatalog.Field(f.id).kind == "greenhouse" ? Level(s, "greenhouse", now) > 0 : f.owned || f.rentUntil > now;
        public static float Mean(byte[] b) { if (b == null || b.Length == 0) return 0f; long t = 0; foreach (byte x in b) t += x; return t / (255f * b.Length); }
        public static float Share(AgroField f, byte soil) { int n = 0; foreach (byte b in f.Soil) if (b == soil) n++; return n / (float)f.Soil.Length; }
        /// <summary>Mean growth of the planted cells, 0..1; 1 is ripe.</summary>
        public static float Growth(AgroField f) { int n = 0; float t = 0f; for (int i = 0; i < f.Soil.Length; i++) if (f.Soil[i] == Planted) { n++; t += f.Grow[i]; } return n == 0 ? 0f : t / n / 250f; }

        /// <summary>The eight visible stages.</summary>
        public static int Stage(AgroField f)
        {
            if (Share(f, Planted) < .02f) return !string.IsNullOrEmpty(f.lastCrop) && Share(f, Stubble) > .5f ? 7 : 0;
            float g = Growth(f); return g < .05f ? 1 : g < .15f ? 2 : g < .4f ? 3 : g < .75f ? 4 : g < .985f ? 5 : 6;
        }

        public static string StageName(int s) => (En ? new[] { "Empty soil", "Seeds in the ground", "Germinating", "Young plants", "Growing", "Mature", "Ready to harvest", "Harvested" } : new[] { "Boş toprak", "Tohum ekili", "Çimleniyor", "Genç bitki", "Büyüyor", "Olgun", "Hasada hazır", "Hasat edildi" })[s];

        public static float SoilQuality(AgroField f) => Mathf.Clamp01(.2f * (f.n + f.p + f.k) + .4f * f.organic) * (1f - .06f * Mathf.Min(4, f.repeats));

        // --- Growing ------------------------------------------------------------------------------------------------------

        public static float TempFactor(CropDef c, float t) => t <= c.tempMin || t >= c.tempMax ? 0f : t < c.tempBest ? Mathf.InverseLerp(c.tempMin, c.tempBest, t) : 1f - Mathf.InverseLerp(c.tempBest, c.tempMax, t) * .8f;
        /// <summary>1 near the wanted moisture; drops when dry, and when too wet for this crop.</summary>
        public static float WaterFactor(CropDef c, float m) => m < c.water ? Mathf.Clamp01(m / Mathf.Max(.05f, c.water) * 1.1f - .1f) : m > c.wetLimit ? Mathf.Clamp01(1f - (m - c.wetLimit) / .15f * .8f) : 1f;
        public static float FoodFactor(CropDef c, AgroField f) => Mathf.Clamp01(.25f + .75f * Mathf.Min(f.n / Mathf.Max(.05f, c.n), Mathf.Min(f.p / Mathf.Max(.05f, c.p), f.k / Mathf.Max(.05f, c.k))));

        public static float GreenhouseAir(AgroSave s, AgroWeather w) { float outside = w.Air + 5f * w.Light * (1f - s.ghVent); return s.ghHeat ? Mathf.Max(outside, Mathf.Lerp(s.ghTemp, outside, s.ghVent * .35f)) : outside; }

        public static void FieldHour(AgroSave s, AgroField f, AgroWeather w, float hour)
        {
            FieldDef d = AgroCatalog.Field(f.id); bool glass = d.kind == "greenhouse"; CropDef c = AgroCatalog.Crop(f.crop);
            float air = w.Air, light = w.Light, rain = w.Rain;
            if (glass) { air = s.ghAir = GreenhouseAir(s, w); rain = 0f; light = Mathf.Max(light * .9f, s.ghLight && s.ghHumidity >= 0f ? .55f : 0f); }
            float dry = glass ? .010f * (1.2f - s.ghHumidity) + .006f * s.ghVent : .004f + .010f * Mathf.InverseLerp(5f, 34f, air) * (.4f + light) + .003f * w.Wind;
            Irrigate(s, f, c, w, ref rain);
            int n = f.Soil.Length; float wet = 0f, weeds = 0f; int planted = 0, ripe = 0; bool night = light < .05f;
            bool agroPro = OurWorldIapManager.HasSimAgroMaster;
            // Growing happens mostly in light; the day length is part of the listed days.
            float perHour = c == null ? 0f : C.growthSpeed * (agroPro ? 2f : 1f) / (c.days * 24f) * (night ? .55f : .9f + .5f * light) * TempFactor(c, glass ? air : w.Soil * .4f + air * .6f) * FoodFactor(c, f) * (1f - .55f * f.pests) * 1.18f;
            if (c != null && !glass && !c.GrowsIn(AgroWeather.SeasonOf(hour))) perHour *= c.perennial ? .1f : .35f;
            for (int i = 0; i < n; i++)
            {
                float m = f.Moist[i] / 255f + rain - dry * (f.Soil[i] == Planted ? 1.25f : 1f); m = Mathf.Clamp01(m); f.Moist[i] = (byte)Mathf.RoundToInt(m * 255f); wet += m;
                if (m > .25f && air > 5f && (i * 31 + (int)hour) % 3 == 0 && f.Weed[i] < 250) f.Weed[i] += (byte)(f.Soil[i] == Planted || f.Soil[i] == Stubble ? 1 : glass ? 0 : 1);
                weeds += f.Weed[i] / 255f;
                if (f.Soil[i] != Planted || c == null) continue;
                planted++;
                float g = perHour * WaterFactor(c, m) * (1f - .5f * f.Weed[i] / 255f) * 250f; g += Mathf.Repeat(i * .618f + hour * .37f, 1f); // dithering keeps slow growth from being rounded away
                f.Grow[i] = (byte)Mathf.Min(250, f.Grow[i] + (int)g); if (f.Grow[i] >= 246) ripe++;
            }
            wet /= n; weeds /= n;
            if (c != null && planted > 0)
            {
                float use = planted / (float)n * perHour;
                f.n = Mathf.Clamp01(f.n - c.n * .55f * use + c.fixN * use); f.p = Mathf.Clamp01(f.p - c.p * .5f * use); f.k = Mathf.Clamp01(f.k - c.k * .5f * use);
                float pest = (glass ? .0006f : .0011f) * Mathf.InverseLerp(8f, 26f, air) * (1f + f.repeats * .5f) * (1f + weeds); f.pests = Mathf.Clamp01(f.pests + pest);
                float stress = (1f - WaterFactor(c, wet)) * .010f + f.pests * .005f + (air < c.tempMin - 4f || air > c.tempMax + 3f ? .02f : 0f) + (1f - FoodFactor(c, f)) * .003f + (w.Sky == Sky.Stormy && !glass ? .004f : 0f);
                f.health = Mathf.Clamp01(f.health - stress + (stress < .001f ? .004f : 0f));
                bool ready = ripe > planted * .8f; f.ripeHours = ready ? f.ripeHours + 1f : 0f;
                if (!agroPro && f.ripeHours > (c.perennial ? 72f : 96f)) f.health = Mathf.Max(.15f, f.health - .006f); // over-ripe crops fall and rot
            }
            else f.pests = Mathf.Max(0f, f.pests - .003f);
            f.n = Mathf.Clamp01(f.n + f.organic * .0004f); f.organic = Mathf.Clamp01(f.organic - .0001f);
            f.Version++;
        }

        private static void Irrigate(AgroSave s, AgroField f, CropDef c, AgroWeather w, ref float rain)
        {
            f.watering = false; if (f.irrigation < 1) return;
            float want = c != null ? Mathf.Min(c.wetLimit - .08f, c.water + .14f) : .35f, now = Mean(f.Moist); float hour = Mathf.Repeat(_hour, 24f);
            // Hose: fixed morning round. Sprinkler: twice a day. Drip: slow and steady. Automatic: whenever the sensor says so.
            bool run = f.irrigation == 1 ? hour >= 7f && hour < 9f : f.irrigation == 2 ? hour >= 5f && hour < 8f || hour >= 19f && hour < 21f : f.irrigation == 3 ? now < want + .05f : now < want;
            if (f.irrigation < 3 && now > .8f || !run || w.Rain > 0f && f.irrigation == 4) return;
            float give = f.irrigation == 1 ? .045f : f.irrigation == 2 ? .06f : f.irrigation == 3 ? .022f : .05f, litres = give * f.Soil.Length * (f.irrigation == 3 ? .45f : f.irrigation == 4 ? .6f : 1f) * .1f;
            if (s.tank < litres) return;
            s.tank -= litres; s.waterTotal += litres; rain += give; f.watering = true;
        }

        private static float _hour;

        /// <summary>Works one cell. Returns true when something changed; harvested goods come back in amount and quality.</summary>
        public static bool Work(AgroSave s, AgroField f, int i, FieldWork work, string material, float strength, out string item, out float amount, out float quality)
        {
            item = null; amount = 0f; quality = 1f; if (i < 0 || i >= f.Soil.Length) return false;
            int n = f.Soil.Length; float part = strength / n; CropDef c = AgroCatalog.Crop(f.crop);
            switch (work)
            {
                case FieldWork.Plow:
                    if (f.Soil[i] == Plowed || f.Soil[i] == Planted && f.Grow[i] >= 246 && c != null && !c.perennial) return false;
                    if (f.Soil[i] == Planted) f.organic = Mathf.Clamp01(f.organic + .05f * part);
                    else if (f.Soil[i] == Stubble) f.organic = Mathf.Clamp01(f.organic + .03f * part);
                    f.Soil[i] = Plowed; f.Grow[i] = 0; f.Weed[i] = 0; f.Moist[i] = (byte)(f.Moist[i] * .92f); AfterClear(f); break;
                case FieldWork.Cultivate: if (f.Soil[i] != Plowed) return false; f.Soil[i] = Fine; f.Weed[i] = 0; break;
                case FieldWork.Seed:
                    CropDef seed = AgroCatalog.Crop(material); if (seed == null || f.Soil[i] != Fine || !string.IsNullOrEmpty(f.crop) && f.crop != material) return false;
                    if (string.IsNullOrEmpty(f.crop)) { f.crop = material; f.health = 1f; f.ripeHours = 0f; f.repeats = f.lastCrop == material ? f.repeats + 1 : 0; if (f.repeats == 0 && f.lastCrop != "") { f.pests *= .5f; f.organic = Mathf.Clamp01(f.organic + .03f); } }
                    f.Soil[i] = Planted; f.Grow[i] = 1; f.Weed[i] = 0; break;
                case FieldWork.Fertilize:
                    ItemDef fert = AgroCatalog.Item(material); if (fert == null || fert.n + fert.p + fert.k + fert.organic <= 0f) return false;
                    f.n += fert.n * part; f.p += fert.p * part; f.k += fert.k * part; f.organic = Mathf.Clamp01(f.organic + fert.organic * part);
                    // Too much salt burns the roots.
                    if (f.n > 1.05f && c != null) f.health = Mathf.Clamp01(f.health - .1f * part); f.n = Mathf.Min(1.1f, f.n); f.p = Mathf.Min(1.1f, f.p); f.k = Mathf.Min(1.1f, f.k); break;
                case FieldWork.Spray: if (f.Weed[i] < 8 && f.pests < .02f) return false; f.Weed[i] = (byte)(f.Weed[i] * .15f); f.pests = Mathf.Max(0f, f.pests - .85f * part); f.organic = Mathf.Max(0f, f.organic - .01f * part); break;
                case FieldWork.Weed: if (f.Weed[i] < 8 || f.Soil[i] == Stubble) return false; f.Weed[i] = 0; break;
                case FieldWork.Water: if (f.Moist[i] >= 250) return false; f.Moist[i] = (byte)Mathf.Min(255, f.Moist[i] + 90 * strength); break;
                case FieldWork.Mow: if (f.Soil[i] != Planted || c == null || c.harvest != "mow" || f.Grow[i] < 200) return false; f.Soil[i] = Swath; break;
                case FieldWork.Bale: if (f.Soil[i] != Swath || c == null) return false; Yield(f, c, i, out item, out amount, out quality); f.Soil[i] = Planted; f.Grow[i] = 60; break; // grass grows back
                case FieldWork.Harvest:
                    if (f.Soil[i] != Planted || c == null || c.harvest == "mow" || f.Grow[i] < 246) return false;
                    Yield(f, c, i, out item, out amount, out quality);
                    if (c.perennial) f.Grow[i] = 110; else { f.Soil[i] = Stubble; f.Grow[i] = 0; AfterClear(f); }
                    break;
                default: return false;
            }
            f.Version++; return true;
        }

        private static void Yield(AgroField f, CropDef c, int i, out string item, out float amount, out float quality)
        {
            item = c.item; float weeds = f.Weed[i] / 255f;
            float proMul = OurWorldIapManager.HasSimAgroMaster ? 1.50f : 1f;
            amount = c.yield / f.Soil.Length * Mathf.Lerp(.35f, 1.1f, f.health) * Mathf.Lerp(.75f, 1.15f, SoilQuality(f)) * (1f - .4f * weeds) * (1f - .4f * f.pests) * proMul;
            quality = Mathf.Clamp01(.35f + .5f * f.health + .2f * SoilQuality(f) - .25f * f.pests - .1f * weeds);
        }

        /// <summary>Forgets the crop once the last planted cell is gone.</summary>
        private static void AfterClear(AgroField f) { if (string.IsNullOrEmpty(f.crop)) return; for (int i = 0; i < f.Soil.Length; i++) if (f.Soil[i] == Planted || f.Soil[i] == Swath) return; f.lastCrop = f.crop; f.crop = ""; f.ripeHours = 0f; }

        /// <summary>Game hours until harvest with the present soil and weather; -1 when it does not grow.</summary>
        public static float HoursLeft(AgroSave s, AgroField f, float hour)
        {
            CropDef c = AgroCatalog.Crop(f.crop); if (c == null) return -1f; float g = Growth(f); if (g >= .985f) return 0f; bool glass = AgroCatalog.Field(f.id).kind == "greenhouse"; float rate = 0f;
            for (int h = 0; h < 24; h += 3) { AgroWeather w = AgroWeather.At(hour + h); float air = glass ? GreenhouseAir(s, w) : w.Air * .6f + w.Soil * .4f, light = glass ? Mathf.Max(w.Light * .9f, s.ghLight ? .55f : 0f) : w.Light; rate += (light < .05f ? .55f : .9f + .5f * light) * TempFactor(c, air) / 8f; }
            rate *= C.growthSpeed * (OurWorldIapManager.HasSimAgroMaster ? 2f : 1f) / (c.days * 24f) * FoodFactor(c, f) * (1f - .55f * f.pests) * 1.18f * WaterFactor(c, Mean(f.Moist)); if (!glass && !c.GrowsIn(AgroWeather.SeasonOf(hour))) rate *= .35f;
            return rate < .0004f ? -1f : (1f - g) / rate;
        }

        // --- Stock --------------------------------------------------------------------------------------------------------

        public static AgroBuilding Building(AgroSave s, string def) { foreach (AgroBuilding b in s.buildings) if (b.def == def) return b; return null; }
        public static int Level(AgroSave s, string def, float now) { AgroBuilding b = Building(s, def); return b == null ? 0 : b.ready > now ? b.level - 1 : b.level; }
        public static float Capacity(AgroSave s, string store, float now)
        {
            float cap = store == "seed" || store == "supply" ? 400f : store == "grain" ? 60f : store == "produce" ? 60f : store == "milk" ? 12f : store == "feed" ? 120f : 40f;
            foreach (FarmBuildingDef d in C.buildings) if (d.store == store || store == "goods" && d.store == "produce") cap += d.capacity * Level(s, d.id, now);
            return cap;
        }
        public static float Used(AgroSave s, string store) => s.store.Where(x => AgroCatalog.Item(x.item)?.store == store).Sum(x => x.amount);
        public static float Have(AgroSave s, string item) => s.store.Where(x => x.item == item).Sum(x => x.amount);

        /// <summary>Puts goods in store; returns what fitted.</summary>
        public static float Add(AgroSave s, string item, float amount, float quality, float now)
        {
            ItemDef d = AgroCatalog.Item(item); if (d == null || amount <= 0f) return 0f;
            amount = Mathf.Min(amount, Mathf.Max(0f, Capacity(s, d.store, now) - Used(s, d.store))); if (amount <= 0f) return 0f;
            AgroStack x = s.store.Find(k => k.item == item); if (x == null) { x = new AgroStack { item = item, quality = quality }; s.store.Add(x); }
            float t = x.amount + amount; x.quality = (x.quality * x.amount + quality * amount) / t; x.fresh = (x.fresh * x.amount + amount) / t; x.amount = t; return amount;
        }

        public static bool Take(AgroSave s, string item, float amount)
        {
            AgroStack x = s.store.Find(k => k.item == item); if (x == null || x.amount + .0001f < amount) return false;
            x.amount -= amount; if (x.amount < .001f) s.store.Remove(x); return true;
        }

        // --- Money --------------------------------------------------------------------------------------------------------

        public static AgroDay Today(AgroSave s, float now) { int day = Mathf.FloorToInt(now / 24f); AgroDay x = s.ledger.Find(k => k.day == day); if (x == null) { x = new AgroDay { day = day }; s.ledger.Insert(0, x); if (s.ledger.Count > 35) s.ledger.RemoveAt(35); } return x; }
        public static void Log(AgroSave s, float hour, string tr, string en) { s.log.Insert(0, new AgroNote { hour = hour, tr = tr, en = en }); if (s.log.Count > 40) s.log.RemoveAt(40); }
        public static float Pressure(AgroSave s, string item) => s.market.Find(x => x.item == item)?.value ?? 0f;

        /// <summary>Base price moved by the season, a slow daily wave and what the player has sold lately.</summary>
        public static float MarketPrice(AgroSave s, string item, float now)
        {
            ItemDef d = AgroCatalog.Item(item); if (d == null) return 0f; int seed = item.Sum(ch => ch); CropDef c = Array.Find(C.crops, x => x.item == item); int season = AgroWeather.SeasonOf(now);
            float wave = 1f + .12f * Mathf.Sin(now / 24f * .9f + seed) + .06f * Mathf.Sin(now / 24f * 2.3f + seed * .7f), rare = c != null && !c.GrowsIn(season) ? 1.22f : 1f;
            return d.price * wave * rare * Mathf.Clamp(1f - Pressure(s, item), .45f, 1.25f);
        }

        public static float Transport(AgroSave s, BuyerDef b, float amount, float now)
        {
            bool own = s.machines.Exists(m => m.def == "pickup" || m.def == "trailer"); return amount * b.km * C.transportPerKm * (own ? .45f : 1f);
        }

        public static bool Accepts(BuyerDef b, ItemDef d) => b.stores.Contains(d.store);

        /// <summary>What a buyer pays for this lot after freshness and quality; the price falls while the lot is sold.</summary>
        public static float Offer(AgroSave s, BuyerDef b, string item, float amount, float now)
        {
            AgroStack x = s.store.Find(k => k.item == item); return x == null ? 0f : Value(s, b, item, amount, x.quality, x.fresh, now);
        }

        public static float Value(AgroSave s, BuyerDef b, string item, float amount, float quality, float fresh, float now)
        {
            ItemDef d = AgroCatalog.Item(item); float slide = 1f - Mathf.Min(.35f, amount / Mathf.Max(1f, d.depth) * (b.id == "wholesale" ? .1f : .35f) * .5f); return amount * MarketPrice(s, item, now) * b.price * Mathf.Lerp(.5f, 1.15f, quality) * Mathf.Lerp(.35f, 1f, fresh) * slide;
        }

        public static bool Sell(AgroSave s, BuyerDef b, string item, float amount, float now, out float net, out string why)
        {
            net = 0f; why = ""; ItemDef d = AgroCatalog.Item(item); AgroStack x = s.store.Find(k => k.item == item); amount = Mathf.Min(amount, x?.amount ?? 0f);
            if (amount <= .01f) { why = En ? "Nothing to sell" : "Satacak ürün yok"; return false; }
            if (!Accepts(b, d)) { why = En ? b.Name + " does not buy this" : b.Name + " bunu almıyor"; return false; }
            if (x.quality < b.minQuality) { why = En ? $"Quality of {b.minQuality * 100:0} is needed" : $"En az {b.minQuality * 100:0} kalite istiyor"; return false; }
            if (amount < b.minAmount) { why = En ? $"Buys from {b.minAmount:0} units" : $"En az {b.minAmount:0} birim alır"; return false; }
            if (b.dayLimit > 0f) amount = Mathf.Min(amount, b.dayLimit);
            float gross = Offer(s, b, item, amount, now), road = Transport(s, b, amount, now); net = gross - road; Take(s, item, amount);
            Push(s, item, amount / Mathf.Max(1f, d.depth) * (b.id == "wholesale" ? .12f : .35f)); AgroDay t = Today(s, now); t.income += gross; t.transport += road; s.seasonProfit += net; return true;
        }

        /// <summary>Sells what a pickup or trailer carries at the buyer's own door: no haulage to pay.</summary>
        public static bool SellLoad(AgroSave s, BuyerDef b, AgroMachine m, float now, out float net, out string why)
        {
            net = 0f; why = ""; ItemDef d = AgroCatalog.Item(m.load); if (d == null || m.amount <= .01f) { why = En ? "The load bed is empty" : "Kasa boş"; return false; }
            if (!Accepts(b, d)) { why = En ? b.Name + " does not buy this" : b.Name + " bunu almıyor"; return false; }
            if (m.quality < b.minQuality) { why = En ? $"Quality of {b.minQuality * 100:0} is needed" : $"En az {b.minQuality * 100:0} kalite istiyor"; return false; }
            float amount = b.dayLimit > 0f ? Mathf.Min(m.amount, b.dayLimit) : m.amount; net = Value(s, b, m.load, amount, m.quality, 1f, now); Push(s, m.load, amount / Mathf.Max(1f, d.depth) * (b.id == "wholesale" ? .12f : .35f));
            m.amount -= amount; if (m.amount < .01f) { m.amount = 0f; m.load = ""; } Today(s, now).income += net; s.seasonProfit += net; return true;
        }

        private static void Push(AgroSave s, string item, float v) { AgroPressure p = s.market.Find(x => x.item == item); if (p == null) { p = new AgroPressure { item = item }; s.market.Add(p); } p.value = Mathf.Min(.55f, p.value + v); }

        public static void MakeContracts(AgroSave s, float now, System.Random rnd)
        {
            s.contracts.RemoveAll(c => !c.taken && c.until < now + 6f); if (now < s.contractAt) return; s.contractAt = now + 24f;
            string[] buyers = En ? new[] { "Lake Boutique Hotel", "Kuzey Plaza Mall market", "Neighbourhood bakery", "Çamtepe dairy", "School kitchen" } : new[] { "Göl Butik Otel", "Kuzey Plaza AVM marketi", "Mahalle fırını", "Çamtepe mandırası", "Okul yemekhanesi" };
            var goods = C.crops.Where(c => c.level <= AgroCatalog.Level(s) && c.harvest != "mow").Select(c => c.item).Concat(C.animals.Where(a => a.level <= AgroCatalog.Level(s) && a.product != "").Select(a => a.product)).Distinct().ToArray();
            while (s.contracts.Count(c => !c.taken) < 3) { string item = goods[rnd.Next(goods.Length)]; ItemDef d = AgroCatalog.Item(item); float amount = Mathf.Round(d.depth * (.12f + .25f * (float)rnd.NextDouble())); s.contracts.Add(new AgroContract { uid = ++s.uid, item = item, buyer = buyers[rnd.Next(buyers.Length)], amount = Mathf.Max(3f, amount), price = d.price * (1.2f + .35f * (float)rnd.NextDouble()), until = now + 24f * (3 + rnd.Next(5)), quality = rnd.Next(3) == 0 ? .7f : .45f }); }
        }

        public static bool Deliver(AgroSave s, AgroContract c, float now, out float net, out string why)
        {
            net = 0f; why = ""; AgroStack x = s.store.Find(k => k.item == c.item); if (x == null || x.amount < c.amount) { why = En ? "Not enough in store" : "Depoda yeterli ürün yok"; return false; }
            if (x.quality * Mathf.Lerp(.5f, 1f, x.fresh) < c.quality) { why = En ? "The quality is too low" : "Kalite yetersiz"; return false; }
            Take(s, c.item, c.amount); float gross = c.amount * c.price, road = Transport(s, AgroCatalog.Buyer("market"), c.amount, now); net = gross - road; AgroDay t = Today(s, now); t.income += gross; t.transport += road; s.seasonProfit += net; s.contracts.Remove(c); s.xp += 25; return true;
        }

        // --- Animals ------------------------------------------------------------------------------------------------------

        /// <summary>Has something to milk, shear or collect.</summary>
        public static bool Ready(AgroAnimal a, float from = .8f) { AnimalDef d = AgroCatalog.Animal(a.kind); return a.product >= from && d.product != "" && Adult(a) && (a.female || d.gives == "wool"); }
        private static string Unused(AgroSave s, string[] names, System.Random rnd) { string[] free = names.Where(n => !s.animals.Exists(a => a.name == n)).ToArray(); return free.Length > 0 ? free[rnd.Next(free.Length)] : names[rnd.Next(names.Length)] + " " + (s.animals.Count + 1); }
        public static bool Adult(AgroAnimal a) => a.ageDays >= AgroCatalog.Animal(a.kind).adultDays;
        public static int Room(AgroSave s, string building, float now) => Mathf.RoundToInt(AgroCatalog.Building(building).capacity * Level(s, building, now));
        public static int Living(AgroSave s, string building) => s.animals.Count(a => AgroCatalog.Animal(a.kind).building == building);
        public static float Productivity(AgroAnimal a) { AnimalDef d = AgroCatalog.Animal(a.kind); float old = Mathf.Clamp01(1.4f - a.ageDays / d.lifeDays); return Adult(a) && !a.sick ? Mathf.Clamp01(a.health * .5f + a.happy * .5f) * Mathf.Clamp01(1.3f - a.hunger) * Mathf.Clamp01(1.3f - a.thirst) * old * a.line : 0f; }
        /// <summary>Breeding quality: better lines give more, grow heavier and pass it on.</summary>
        public static string LineName(float line) => line >= 1.32f ? En ? "champion line" : "damızlık soy" : line >= 1.12f ? En ? "selected line" : "seçkin soy" : En ? "ordinary line" : "sıradan soy";

        public static AgroAnimal Buy(AgroSave s, string kind, bool female, bool grown, float now, System.Random rnd, float line = 1f)
        {
            AnimalDef d = AgroCatalog.Animal(kind); string[] names = { "Sarıkız", "Benek", "Karaca", "Pamuk", "Boncuk", "Ceylan", "Fındık", "Maviş", "Duman", "Kınalı", "Yıldız", "Çiçek", "Zeytin", "Bulut", "Ateş", "Şeker" };
            var a = new AgroAnimal { uid = ++s.uid, kind = kind, line = line, name = Unused(s, names, rnd), female = female, ageDays = grown ? d.adultDays * 1.4f : 0f, hunger = .2f, thirst = .2f, weight = d.weight * (grown ? .85f : .15f) }; s.animals.Add(a); return a;
        }

        private static void AnimalHour(AgroSave s, AgroAnimal a, AgroWeather w, float hour, System.Random rnd, List<AgroAnimal> born, List<AgroAnimal> lost)
        {
            AnimalDef d = AgroCatalog.Animal(a.kind); AgroBuilding home = Building(s, d.building); float h = Mathf.Repeat(hour, 24f), size = Mathf.Clamp(a.weight / d.weight, .15f, 1f); bool shelter = home != null && Level(s, d.building, hour) > 0, night = h < 6f || h > 21f, outside = a.pasture && !night;
            float careMul = OurWorldIapManager.HasSimAgroMaster ? 0.5f : 1f;
            a.ageDays += C.animalSpeed / 24f; a.hunger = Mathf.Clamp01(a.hunger + .045f * careMul * (night ? .5f : 1f)); a.thirst = Mathf.Clamp01(a.thirst + (.055f + Mathf.Max(0f, w.Air - 24f) * .004f) * careMul * (night ? .5f : 1f));
            bool grazes = d.look != "chicken" && d.look != "pig" && d.look != "duck" && d.look != "turkey";
            if (outside && grazes && w.Air > 6f && w.Sky != Sky.Snowy) a.hunger = Mathf.Max(0f, a.hunger - .05f);
            if (home != null)
            {
                float eat = d.feed / 24f * size; if (a.hunger > .3f && home.feed >= eat) { home.feed -= eat; a.hunger = Mathf.Max(0f, a.hunger - .22f); }
                float drink = d.water / 24f * size * .1f; if (a.thirst > .25f && home.water >= drink) { home.water -= drink; a.thirst = Mathf.Max(0f, a.thirst - .3f); }
                home.dirt = Mathf.Clamp01(home.dirt + .004f * size * d.weight / 400f + .0008f); a.clean = Mathf.Clamp01(a.clean - .004f - .012f * home.dirt);
                float manure = d.weight * size * .0009f; Add(s, "manure", manure * .25f, 1f, hour);
            }
            a.energy = Mathf.Clamp01(a.energy + (night ? .12f : -.05f));
            bool exposed = (w.Rain > .02f || w.Air < 0f || w.Air > 35f) && !shelter; float bad = (a.hunger > .85f ? .02f : 0f) + (a.thirst > .85f ? .03f : 0f) + (exposed ? .008f : 0f) + (a.clean < .25f ? .004f : 0f) + (a.sick ? .012f : 0f) + (a.ageDays > d.lifeDays ? .004f : 0f);
            a.health = Mathf.Clamp01(a.health - bad + (bad <= 0f ? .008f : 0f));
            if (night && a.pasture && Level(s, "fence", hour) == 0 && rnd.NextDouble() < .0012) { a.health = Mathf.Max(.05f, a.health - .35f); a.happy *= .5f; Log(s, hour, a.name + " gece çitsiz otlakta yaralandı", a.name + " was hurt at night on the unfenced pasture"); }
            float crowd = Mathf.Clamp01(Living(s, d.building) / (float)Mathf.Max(1, Room(s, d.building, hour)) - .8f), mood = 1f - .45f * Mathf.Max(a.hunger, a.thirst) - .25f * (1f - a.clean) - crowd - (a.sick ? .3f : 0f) + (outside ? .08f : -.04f); a.happy = Mathf.MoveTowards(a.happy, Mathf.Clamp01(mood), .02f);
            if (!a.sick && rnd.NextDouble() < .0004f + .004f * (1f - a.clean) * (1f - a.health) + (exposed ? .0015f : 0f)) { a.sick = true; Log(s, hour, a.name + " hastalandı", a.name + " fell ill"); }
            else if (a.sick && a.health > .75f && rnd.NextDouble() < .01) a.sick = false;
            a.weight = Mathf.Min(d.weight * 1.15f * Mathf.Lerp(1f, a.line, .5f), a.weight + d.weight * .9f / (d.adultDays * 24f) * C.animalSpeed * (a.hunger < .6f ? 1f : .2f) * (a.weight < d.weight ? 1f : .06f));
            if (a.product < 1f && d.product != "" && (a.female || d.gives == "wool")) { a.product = Mathf.Min(1f, a.product + Productivity(a) / d.cycleHours); a.milkQuality = Mathf.Lerp(a.milkQuality, .4f + .6f * a.health * a.clean, .03f); }
            if (a.breedWait > 0f) a.breedWait -= 1f;
            if (a.pregnant >= 0f)
            {
                a.pregnant += C.animalSpeed * (a.hunger < .8f ? 1f : .4f); if (a.pregnant >= d.pregnantDays * 24f)
                {
                    a.pregnant = -1f; a.breedWait = d.pregnantDays * 12f; int young = 1 + rnd.Next(Mathf.Max(1, d.litter)), space = Room(s, d.building, hour) - Living(s, d.building) - born.Count;
                    for (int i = 0; i < Mathf.Min(young, Mathf.Max(0, space)); i++) { var y = new AgroAnimal { uid = ++s.uid, kind = a.kind, line = Mathf.Clamp((a.line + a.sire) * .5f + ((float)rnd.NextDouble() - .4f) * .08f, .85f, 1.5f), mother = a.uid, name = a.name + " " + (i + 1), female = rnd.Next(2) == 0, weight = d.weight * .1f, born = hour, hunger = .3f, thirst = .3f }; born.Add(y); s.births++; s.animalXp += 20; }
                    Log(s, hour, $"{a.name} doğum yaptı: {Mathf.Min(young, Mathf.Max(0, space))} yavru", $"{a.name} gave birth: {Mathf.Min(young, Mathf.Max(0, space))} young");
                }
            }
            if (a.health <= .01f || a.ageDays > d.lifeDays * 1.25f) { lost.Add(a); Log(s, hour, a.name + " öldü", a.name + " died"); }
        }

        public static bool Breed(AgroSave s, AgroAnimal a, float now, out string why)
        {
            AnimalDef d = AgroCatalog.Animal(a.kind); why = "";
            if (!a.female || !Adult(a)) why = En ? "Only grown females can be bred" : "Yalnız yetişkin dişiler çiftleşir"; else if (a.pregnant >= 0f) why = En ? "Already pregnant" : "Zaten gebe"; else if (a.breedWait > 0f) why = En ? "She needs rest first" : "Önce dinlenmesi gerekiyor"; else if (a.health < .6f || a.sick) why = En ? "Not healthy enough" : "Sağlığı yetersiz";
            else if (!s.animals.Exists(m => m.kind == a.kind && !m.female && Adult(m) && !m.sick)) why = En ? "You need a grown male" : "Yetişkin bir erkek gerekiyor"; else if (Living(s, d.building) >= Room(s, d.building, now)) why = En ? "No room for young" : "Yavru için yer yok";
            if (why != "") return false; a.sire = s.animals.Where(m => m.kind == a.kind && !m.female && Adult(m) && !m.sick).Max(m => m.line); a.pregnant = 0f; return true;
        }

        /// <summary>Milking, egg collecting or shearing.</summary>
        public static float Collect(AgroSave s, AgroAnimal a, float now, float skill, out string item)
        {
            AnimalDef d = AgroCatalog.Animal(a.kind); item = d.product; if (a.product < .5f || item == "" || a.sick) return 0f;
            float proMul = OurWorldIapManager.HasSimAgroMaster ? 1.50f : 1f;
            float want = d.amount * a.product * proMul, got = Add(s, item, want, Mathf.Clamp01(a.milkQuality * skill), now); if (got <= .001f) return 0f;
            a.product = Mathf.Max(0f, a.product - got / (d.amount * proMul)); if (d.gives == "egg") s.eggs += got; else if (d.gives == "milk") s.milkings++; s.animalXp += 2; return got;
        }

        public static int SaleValue(AgroAnimal a) { AnimalDef d = AgroCatalog.Animal(a.kind); return Mathf.RoundToInt(a.weight * d.meatPrice * Mathf.Lerp(.4f, 1.1f, a.health) * a.line * a.line); }

        // --- Staff --------------------------------------------------------------------------------------------------------

        private static float Rate(AgroWorker w) => (.7f + .25f * w.skill) * Mathf.Lerp(.6f, 1.1f, w.mood) * (OurWorldIapManager.HasSimAgroMaster ? 1.5f : 1f);
        public static AgroMachine Tool(AgroSave s, string work, float maxPower) => s.machines.Where(m => { MachineDef d = AgroCatalog.Machine(m.def); return d.work == work && !d.Vehicle && d.power <= maxPower && m.wear < .95f; }).OrderByDescending(m => AgroCatalog.Machine(m.def).width).FirstOrDefault();
        public static AgroMachine Tractor(AgroSave s) => s.machines.Where(m => AgroCatalog.Machine(m.def).kind == "tractor" && m.wear < .95f && m.fuel > .02f).OrderByDescending(m => AgroCatalog.Machine(m.def).power).FirstOrDefault();

        /// <summary>The next thing a field needs, for the staff and for the hint in the panel.</summary>
        public static FieldWork Next(AgroField f, float hour)
        {
            CropDef c = AgroCatalog.Crop(f.crop); if (c != null)
            {
                if (Share(f, Swath) > .02f) return FieldWork.Bale; float g = Growth(f);
                if (g >= .97f && c.harvest != "mow") return FieldWork.Harvest; if (g > .85f && c.harvest == "mow") return FieldWork.Mow;
                if (Share(f, Fine) > .05f) return FieldWork.Seed; if (f.pests > .22f || Mean(f.Weed) > .3f) return FieldWork.Spray; if (Mathf.Min(f.n - c.n, Mathf.Min(f.p - c.p, f.k - c.k)) < -.08f) return FieldWork.Fertilize; if (Mean(f.Moist) < c.water - .15f && f.irrigation == 0) return FieldWork.Water; return FieldWork.None;
            }
            if (Share(f, Fine) > .8f) return FieldWork.Seed; return Share(f, Stubble) > .05f ? FieldWork.Plow : FieldWork.Cultivate;
        }

        private static void StaffHour(AgroSave s, AgroWorker w, AgroWeather weather, float hour, Func<float, bool> pay)
        {
            float h = Mathf.Repeat(hour, 24f); RoleDef role = Array.Find(C.roles, r => r.id == w.role); bool shift = h >= 7f && h < 18f; if (!shift) { w.state = En ? "Off duty" : "Mesai dışı"; return; }
            float wage = role.wage * (.8f + .2f * w.skill); if (!pay(wage)) { w.mood = Mathf.Max(0f, w.mood - .06f); w.state = En ? "Unpaid, not working" : "Maaşı ödenmedi, çalışmıyor"; return; }
            Today(s, hour).wages += wage; w.mood = Mathf.MoveTowards(w.mood, .92f, .01f); w.state = En ? "Waiting for work" : "İş bekliyor"; float rate = Rate(w);
            switch (w.role)
            {
                case "tractor": case "harvester": FieldStaff(s, w, hour, rate); break;
                case "caretaker":
                    foreach (AgroBuilding b in s.buildings) { if (Living(s, b.def) == 0) continue; Fill(s, b, hour, rate); if (b.dirt > .35f) { b.dirt = Mathf.Max(0f, b.dirt - .35f * rate); foreach (AgroAnimal a in s.animals) if (AgroCatalog.Animal(a.kind).building == b.def) a.clean = Mathf.Min(1f, a.clean + .3f); Done(w, "Ahır temizledi", "Cleaned a barn"); } }
                    AgroAnimal ill = s.animals.Find(a => a.sick); if (ill != null && pay(C.vetPrice)) { ill.sick = false; ill.health = Mathf.Max(ill.health, .6f); Today(s, hour).care += C.vetPrice; Done(w, ill.name + " için veteriner çağırdı", "Called the vet for " + ill.name); Log(s, hour, ill.name + " tedavi edildi", ill.name + " was treated"); } break;
                case "milker": int left = Mathf.CeilToInt(6 * rate); foreach (AgroAnimal a in s.animals.OrderByDescending(a => a.product)) { if (left <= 0 || a.product < .8f) break; if (Collect(s, a, hour, .85f + .05f * w.skill, out string item) > 0f) { left--; Done(w, AgroCatalog.Item(item).nameTr + " topladı", "Collected " + AgroCatalog.Item(item).nameEn); } else { w.state = En ? "Storage is full" : "Depo dolu"; break; } } break;
                case "maintenance": foreach (AgroMachine m in s.machines) { MachineDef d = AgroCatalog.Machine(m.def); if (m.wear > .3f && Take(s, "spares", 1f)) { m.wear = Mathf.Max(0f, m.wear - .45f * rate); Done(w, d.nameTr + " bakımını yaptı", "Serviced " + d.nameEn); break; } if (d.Vehicle && m.fuel < .4f && Take(s, "fuel", 10f)) { m.fuel = Mathf.Min(1f, m.fuel + 10f / Mathf.Max(10f, d.tank)); Done(w, d.nameTr + " yakıtını doldurdu", "Refuelled " + d.nameEn); break; } } if (s.tank < TankSize(s, hour) * .5f && pay(20f * C.waterPrice)) { s.tank += 20f; Today(s, hour).other += 20f * C.waterPrice; Done(w, "Su deposunu doldurdu", "Topped up the water tank"); } break;
                case "warehouse":
                    foreach (AgroContract c in s.contracts.Where(c => c.taken).ToArray()) if (Deliver(s, c, hour, out float net, out _)) { pay(-net); Done(w, "Sözleşme teslim etti", "Delivered a contract"); Log(s, hour, $"{AgroCatalog.Item(c.item).nameTr} sözleşmesi teslim edildi: {net:0} ₺", $"Contract for {AgroCatalog.Item(c.item).nameEn} delivered: {net:0} ₺"); return; }
                    foreach (AgroStack x in s.store.ToArray()) { ItemDef d = AgroCatalog.Item(x.item); if (d.store != "grain" && d.store != "produce" && d.store != "milk" && d.store != "goods" || s.contracts.Exists(c => c.taken && c.item == x.item)) continue; bool full = Used(s, d.store) > Capacity(s, d.store, hour) * .7f, rotting = d.spoilDays > 0f && x.fresh < .6f; if (!full && !rotting) continue; BuyerDef b = C.buyers.Where(k => Accepts(k, d) && x.quality >= k.minQuality && x.amount >= k.minAmount).OrderByDescending(k => { float q = k.dayLimit > 0f ? Mathf.Min(k.dayLimit, x.amount * .5f) : x.amount * .5f; return (Offer(s, k, x.item, q, hour) - Transport(s, k, q, hour)) / Mathf.Max(.01f, q); }).FirstOrDefault(); if (b != null && Sell(s, b, x.item, Mathf.Max(b.minAmount, x.amount * .5f), hour, out float got, out _)) { pay(-got); Done(w, $"{d.nameTr} sattı: {got:0} ₺", $"Sold {d.nameEn}: {got:0} ₺"); break; } } break;
            }
        }

        private static void Done(AgroWorker w, string tr, string en) { w.done++; w.state = En ? en : tr; }
        public static float TankSize(AgroSave s, float now) => 60f + AgroCatalog.Building("water_tank").capacity * Level(s, "water_tank", now);

        private static void Fill(AgroSave s, AgroBuilding b, float hour, float rate)
        {
            float cap = TroughSize(s, b); if (b.feed < cap * .6f) { float want = Mathf.Min(cap - b.feed, 40f * rate), have = Mathf.Min(want, Have(s, "feed")); if (have > 0f) { Take(s, "feed", have); b.feed += have; } }
            if (b.water < cap * .6f) { float want = Mathf.Min(cap - b.water, s.tank); s.tank -= want; b.water += want; }
        }
        public static float TroughSize(AgroSave s, AgroBuilding b) => 20f + AgroCatalog.Building(b.def).capacity * 5f * Mathf.Max(1, b.level);

        private static void FieldStaff(AgroSave s, AgroWorker w, float hour, float rate)
        {
            AgroMachine tractor = Tractor(s); bool harvester = w.role == "harvester";
            foreach (AgroField f in s.fields)
            {
                if (!f.auto || !Usable(s, f, hour)) continue; FieldWork job = Next(f, hour); if (job == FieldWork.None || (job == FieldWork.Harvest) != harvester) continue;
                bool glass = AgroCatalog.Field(f.id).kind == "greenhouse"; CropDef c = AgroCatalog.Crop(f.crop); string material = ""; float width = 1.2f; AgroMachine tool = null, mover = tractor;
                if (job == FieldWork.Seed) { material = c != null ? f.crop : f.plan; CropDef p = AgroCatalog.Crop(material); if (p == null) { w.state = En ? "No crop is planned" : "Ekim planı yok"; continue; } if (!glass && !p.GrowsIn(AgroWeather.SeasonOf(hour))) { w.state = En ? "Waiting for the season" : "Mevsimini bekliyor"; continue; } if (Have(s, "seed_" + material) < .05f) { w.state = En ? "Out of seed: " + p.Name : "Tohum bitti: " + p.Name; continue; } }
                if (job == FieldWork.Fertilize) { material = new[] { "compost", "manure", "npk" }.FirstOrDefault(x => Have(s, x) > 2f); if (material == null) { w.state = En ? "Out of fertilizer" : "Gübre bitti"; continue; } }
                if (job == FieldWork.Spray && Have(s, "pesticide") < .2f) { w.state = En ? "Out of pesticide" : "İlaç bitti"; continue; }
                if (job == FieldWork.Water && s.tank < 3f) { w.state = En ? "The water tank is empty" : "Su deposu boş"; continue; }
                bool byHand = glass || job == FieldWork.Harvest && c.harvest == "hand";
                if (!byHand)
                {
                    if (job == FieldWork.Harvest && c.harvest == "combine") { mover = s.machines.Find(m => m.def == "combine" && m.wear < .95f && m.fuel > .02f); tool = mover; if (mover == null) { w.state = En ? "A working combine is needed" : "Çalışan bir biçerdöver gerekiyor"; continue; } }
                    else { if (tractor == null) { w.state = En ? "A tractor with fuel is needed" : "Yakıtı olan bir traktör gerekiyor"; continue; } tool = Tool(s, WorkName(job), AgroCatalog.Machine(tractor.def).power); if (tool == null) { w.state = (En ? "Missing equipment: " : "Eksik ekipman: ") + WorkLabel(job); continue; } }
                    width = AgroCatalog.Machine(tool.def).width; float burn = AgroCatalog.Machine(mover.def).fuelPerHour / Mathf.Max(10f, AgroCatalog.Machine(mover.def).tank); mover.fuel = Mathf.Max(0f, mover.fuel - burn); mover.wear = Mathf.Min(1f, mover.wear + .004f); if (tool != mover) tool.wear = Mathf.Min(1f, tool.wear + .006f);
                }
                int cells = Mathf.CeilToInt((byHand ? 26f : 45f * width) * rate), done = 0;
                for (int i = 0; i < f.Soil.Length && cells > 0; i++)
                {
                    if (!Use(s, f, job, material, 1f)) { w.state = En ? "Ran out of supplies" : "Malzeme bitti"; break; }
                    if (Work(s, f, i, job, material, 1f, out string item, out float amount, out float q)) { cells--; done++; if (item != null) { float kept = Add(s, item, amount, q * (.92f + .03f * w.skill), hour); Harvested(s, kept); if (kept < amount * .5f) { w.state = En ? "Storage is full" : "Depo dolu"; Unuse(s, f, job, material); break; } } }
                    else Unuse(s, f, job, material);
                }
                if (done == 0) continue; s.xp += Mathf.Max(1, done / 40); w.Field = f.id; w.Job = (int)job; w.Mover = byHand ? 0 : mover.uid; w.Tool = byHand || tool == mover ? 0 : tool.uid; w.At = hour;
                Done(w, $"{AgroCatalog.Field(f.id).nameTr}: {WorkLabelTr(job)} ({done} parça)", $"{AgroCatalog.Field(f.id).nameEn}: {WorkLabelEn(job)} ({done} cells)"); if (Next(f, hour) != job) { Log(s, hour, $"{w.name}: {AgroCatalog.Field(f.id).nameTr} {WorkLabelTr(job)} bitti", $"{w.name}: {WorkLabelEn(job)} finished on {AgroCatalog.Field(f.id).nameEn}"); if (job == FieldWork.Harvest) s.harvests++; } return;
            }
        }

        public static void Harvested(AgroSave s, float amount) { s.harvestTotal += amount; }

        /// <summary>Supplies one cell of work costs; seeds, fertilizer and pesticide are counted per whole field.</summary>
        public static bool Use(AgroSave s, AgroField f, FieldWork job, string material, float strength)
        {
            float part = strength / f.Soil.Length; switch (job) { case FieldWork.Seed: return Take(s, "seed_" + material, 10f * part); case FieldWork.Fertilize: return Take(s, material, 10f * part); case FieldWork.Spray: return Take(s, "pesticide", 4f * part); case FieldWork.Water: if (s.tank < 12f * part) return false; s.tank -= 12f * part; return true; default: return true; }
        }

        public static void Unuse(AgroSave s, AgroField f, FieldWork job, string material)
        {
            float part = 1f / f.Soil.Length; string item = job == FieldWork.Seed ? "seed_" + material : job == FieldWork.Fertilize ? material : job == FieldWork.Spray ? "pesticide" : null; if (job == FieldWork.Water) s.tank += 12f * part;
            if (item == null) return; float back = (job == FieldWork.Spray ? 4f : 10f) * part; AgroStack x = s.store.Find(k => k.item == item); if (x != null) x.amount += back; else s.store.Add(new AgroStack { item = item, amount = back });
        }

        public static string WorkName(FieldWork w) => w.ToString().ToLowerInvariant();
        public static string WorkLabelTr(FieldWork w) => new[] { "bekliyor", "pullukla sür", "toprağı işle", "tohum ek", "gübrele", "ilaçla", "sula", "biç", "balyala", "hasat et", "ot temizle" }[(int)w];
        public static string WorkLabelEn(FieldWork w) => new[] { "nothing needed", "plow", "cultivate", "sow", "fertilize", "spray", "water", "mow", "bale", "harvest", "weed" }[(int)w];
        public static string WorkLabel(FieldWork w) => En ? WorkLabelEn(w) : WorkLabelTr(w);

        // --- Time ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Runs all whole hours since the last call. pay takes a cost (or gives a negative one back) and says whether it could be paid;
        /// now is the present weather for the last hour. Returns the hours simulated.
        /// </summary>
        public static int Advance(AgroSave s, float now, System.Random rnd, Func<float, bool> pay, AgroWeather? live = null)
        {
            Ensure(s); if (!s.started) { s.lastHour = now; return 0; }
            if (s.lastHour < 0f || now < s.lastHour) s.lastHour = now; float gap = now - s.lastHour; if (gap > C.maxCatchUpHours) { s.lastHour = now - C.maxCatchUpHours; gap = C.maxCatchUpHours; }
            int n = Mathf.FloorToInt(gap); if (n <= 0) return 0;
            for (int i = 0; i < n; i++) { s.lastHour += 1f; Hour(s, s.lastHour, i == n - 1 && live.HasValue ? live.Value : AgroWeather.At(s.lastHour), rnd, pay); }
            return n;
        }

        private static void Hour(AgroSave s, float hour, AgroWeather w, System.Random rnd, Func<float, bool> pay)
        {
            _hour = hour; int season = AgroWeather.SeasonOf(hour); if (s.season != season) { if (s.season >= 0 && s.seasonProfit > 0f && !s.achievements.Contains("_season")) s.achievements.Add("_season"); s.season = season; s.seasonProfit = 0f; }
            bool any = false; foreach (AgroField f in s.fields) { if (f.rentUntil > 0f && !f.owned && f.rentUntil <= hour && f.rentUntil > hour - 1f) Log(s, hour, AgroCatalog.Field(f.id).nameTr + " kirası bitti", "The lease of " + AgroCatalog.Field(f.id).nameEn + " ended"); if (!Usable(s, f, hour)) continue; FieldHour(s, f, w, hour); any = true; }
            if (any && Level(s, "greenhouse", hour) > 0) { float cost = (s.ghHeat ? Mathf.Max(0f, s.ghTemp - w.Air) * .05f : 0f) + (s.ghLight && w.Light < .3f ? .25f : 0f); if (cost > 0f) { if (pay(cost)) Today(s, hour).other += cost; else s.ghHeat = s.ghLight = false; } }
            s.tank = Mathf.Min(TankSize(s, hour), s.tank + w.Rain * 30f + (OurWorldIapManager.HasSimAgroMaster ? 6.25f : .25f));
            var born = new List<AgroAnimal>(); var lost = new List<AgroAnimal>(); foreach (AgroAnimal a in s.animals) AnimalHour(s, a, w, hour, rnd, born, lost); s.animals.AddRange(born); foreach (AgroAnimal a in lost) s.animals.Remove(a);
            foreach (AgroWorker x in s.workers) StaffHour(s, x, w, hour, pay);
            foreach (AgroStack x in s.store.ToArray()) { ItemDef d = AgroCatalog.Item(x.item); if (d == null || d.spoilDays <= 0f) continue; float cool = d.store == "milk" && Level(s, "milk_store", hour) > 0 ? .3f : d.store == "produce" && Level(s, "warehouse", hour) > 0 ? .5f : 1f; x.fresh -= cool / (d.spoilDays * 24f); if (x.fresh <= 0f) { s.store.Remove(x); Log(s, hour, $"{d.nameTr} bozuldu: {x.amount:0.#}", $"{d.nameEn} spoiled: {x.amount:0.#}"); if (d.store == "produce") Add(s, "compost", x.amount * .2f, 1f, hour); } }
            // Manure ripens into compost.
            float raw = Have(s, "manure"); if (raw > 6f) { float turn = raw * .008f; Take(s, "manure", turn); Add(s, "compost", turn * .7f, 1f, hour); }
            foreach (AgroPressure p in s.market) p.value = Mathf.MoveTowards(p.value, 0f, .004f); MakeContracts(s, hour, rnd);
            foreach (AgroContract c in s.contracts.Where(c => c.taken && c.until < hour).ToArray()) { s.contracts.Remove(c); float fine = c.amount * c.price * .15f; pay(fine); Today(s, hour).other += fine; Log(s, hour, $"Sözleşme kaçtı: {AgroCatalog.Item(c.item).nameTr}, ceza {fine:0} ₺", $"Contract missed: {AgroCatalog.Item(c.item).nameEn}, penalty {fine:0} ₺"); }
        }

        public static float Stat(AgroSave s, string stat) => stat == "harvests" ? s.harvests : stat == "milkings" ? s.milkings : stat == "births" ? s.births : stat == "eggs" ? s.eggs : stat == "season" ? s.achievements.Contains("_season") ? 1 : 0 : stat == "best" ? s.bestHarvest : stat == "fields" ? s.fields.Count(f => f.owned) : 0;
    }
}
