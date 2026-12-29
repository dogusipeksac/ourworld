using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using OurWorld.Agro;
using OurWorld.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OurWorld.Editor.Tests
{
    public sealed class AgroTests
    {
        private float _money; private bool Pay(float c) { if (c > 0f && _money < c) return false; _money -= c; return true; }
        private static readonly AgroWeather Fair = new AgroWeather { Sky = Sky.Sunny, Air = 20f, Soil = 18f, Light = .8f };
        private AgroSave Farm(float money = 5000f, float hour = 8f) { _money = money; var s = new AgroSave(); Assert.That(AgroFarm.Start(s, hour, Pay, out string why), why); return s; }
        private static AgroField F(AgroSave s, string id = "f1") => s.fields.Find(f => f.id == id);
        private static int All(AgroSave s, AgroField f, FieldWork w, string material = "") { int n = 0; for (int i = 0; i < f.Soil.Length; i++) if (AgroSim.Use(s, f, w, material, 1f)) { if (AgroSim.Work(s, f, i, w, material, 1f, out _, out _, out _)) n++; else AgroSim.Unuse(s, f, w, material); } return n; }
        private static float Reap(AgroSave s, AgroField f, FieldWork w, float now) { float sum = 0f; for (int i = 0; i < f.Soil.Length; i++) if (AgroSim.Work(s, f, i, w, "", 1f, out string item, out float a, out float q) && item != null) sum += a; return sum; }
        private static void Grow(AgroSave s, AgroField f, float hours, float moist = .6f, int seed = 1) { var fair = Fair; for (int h = 0; h < hours; h++) { if (moist >= 0f) for (int i = 0; i < f.Moist.Length; i++) f.Moist[i] = (byte)(moist * 255f); AgroSim.FieldHour(s, f, fair, 8f + h); } }

        [Test]
        public void Config_ReferencesExist()
        {
            AgroConfig c = AgroCatalog.Config; Assert.That(c.crops.Length, Is.GreaterThanOrEqualTo(21)); Assert.That(c.animals.Select(a => a.look).Distinct().Count(), Is.GreaterThanOrEqualTo(9));
            foreach (CropDef x in c.crops) { Assert.NotNull(AgroCatalog.Item(x.item), x.id); Assert.NotNull(AgroCatalog.Item("seed_" + x.id), x.id); Assert.That(c.buyers.Any(b => AgroSim.Accepts(b, AgroCatalog.Item(x.item))), x.id + " cannot be sold"); Assert.That(x.leaf.Length + x.ripe.Length, Is.EqualTo(6)); }
            foreach (AnimalDef a in c.animals) { Assert.NotNull(AgroCatalog.Building(a.building), a.id); if (a.product != "") Assert.That(c.buyers.Any(b => AgroSim.Accepts(b, AgroCatalog.Item(a.product))), a.id); Assert.That(AgroCatalog.Building(a.building).pastureL, Is.GreaterThan(0f)); }
            foreach (MachineDef m in c.machines) if (m.work != "" && m.work != "haul") Assert.That(Enum.TryParse(m.work, true, out FieldWork _), m.id); foreach (string w in new[] { "plow", "cultivate", "seed", "fertilize", "spray", "mow", "bale", "harvest", "water" }) Assert.That(c.machines.Any(m => m.work == w), w);
            foreach (FarmBuildingDef b in c.buildings) Assert.That(b.store == "" || c.items.Any(i => i.store == b.store), b.id); foreach (string id in new[] { "f1", "f2", "f3", "f4", "f5", "f6", "gh" }) Assert.NotNull(AgroCatalog.Field(id));
        }

        [Test]
        public void Layout_NothingOverlaps()
        {
            var r = AgroCatalog.Config.buildings.Where(b => b.w > 0f).Select(b => (b.id, box: new Rect(b.x - b.w * .5f, b.z - b.l * .5f, b.w, b.l + (b.pastureL > 0f ? b.pastureL + .4f : 0f)), wide: b)).ToList(); foreach (FarmBuildingDef b in AgroCatalog.Config.buildings.Where(b => b.pastureL > 0f)) { Bounds p = AgroYard.Pasture(b); r.Add((b.id, new Rect(p.min.x, p.min.z, p.size.x, p.size.z), b)); }
            for (int i = 0; i < r.Count; i++) for (int k = i + 1; k < r.Count; k++) if (r[i].id != r[k].id) Assert.That(r[i].box.Overlaps(r[k].box), Is.False, r[i].id + " / " + r[k].id); var well = new Rect(AgroYard.Well.x - 1f, AgroYard.Well.z - 1f, 2f, 2f); foreach (var x in r) { Assert.That(x.box.Overlaps(well), Is.False, x.id + " on the well"); Assert.That(x.box.Overlaps(new Rect(156f, -2.3f, 90f, 4.6f)), Is.False, x.id + " on the track"); }
            float cell = AgroCatalog.Config.cellSize; var land = AgroCatalog.Config.fields.Where(f => f.kind == "field").Select(f => (f.id, box: new Rect(f.x - f.w * cell * .5f, f.z - f.l * cell * .5f, f.w * cell, f.l * cell))).ToList(); for (int i = 0; i < land.Count; i++) { foreach (var x in r) Assert.That(x.box.Overlaps(land[i].box), Is.False, x.id + " on " + land[i].id); Assert.That(land[i].box.yMax < -5f || land[i].box.yMin > 5f, land[i].id + " covers the track"); for (int k = i + 1; k < land.Count; k++) Assert.That(land[i].box.Overlaps(land[k].box), Is.False, land[i].id + land[k].id); }
        }

        [Test]
        public void Field_NeedsEveryStep_AndWorksCellByCell()
        {
            AgroSave s = Farm(); AgroField f = F(s); string crop = f.plan; Assert.That(AgroSim.Usable(s, f, 8f)); Assert.That(All(s, f, FieldWork.Seed, crop), Is.EqualTo(0), "no sowing on stubble"); Assert.That(All(s, f, FieldWork.Cultivate), Is.EqualTo(0));
            Assert.That(AgroSim.Work(s, f, 0, FieldWork.Plow, "", 1f, out _, out _, out _)); Assert.That(AgroSim.Share(f, AgroSim.Plowed), Is.EqualTo(1f / f.Soil.Length).Within(.0001f), "one cell per stroke"); All(s, f, FieldWork.Plow); Assert.That(All(s, f, FieldWork.Cultivate), Is.EqualTo(f.Soil.Length)); Assert.That(AgroSim.Stage(f), Is.EqualTo(0));
            Assert.That(All(s, f, FieldWork.Seed, crop), Is.GreaterThanOrEqualTo(f.Soil.Length - 1)); Assert.That(AgroSim.Have(s, "seed_" + crop), Is.LessThan(.1f), "the seed is used up"); var seen = new System.Collections.Generic.HashSet<int> { AgroSim.Stage(f) }; CropDef c = AgroCatalog.Crop(crop);
            for (int d = 0; d < 400 && f.Soil.Where((x, i) => x == AgroSim.Planted && f.Grow[i] < 247).Any(); d++) { Grow(s, f, 1); seen.Add(AgroSim.Stage(f)); } Assert.That(seen.Count, Is.GreaterThanOrEqualTo(5), string.Join(",", seen)); float got = Reap(s, f, FieldWork.Harvest, 100f); Assert.That(got, Is.InRange(c.yield * .5f, c.yield * 1.35f)); Assert.That(f.crop, Is.Empty); Assert.That(f.lastCrop, Is.EqualTo(crop)); Assert.That(f.n, Is.LessThan(.55f), "the crop eats nitrogen");
        }

        [Test]
        public void Neglect_CostsYield_AndRotationHelps()
        {
            float Run(float moist, float n, int repeats, bool weeds) { AgroSave s = Farm(); AgroField f = F(s); f.n = f.p = f.k = n; All(s, f, FieldWork.Plow); All(s, f, FieldWork.Cultivate); AgroSim.Add(s, "seed_wheat", 20f, 1f, 8f); All(s, f, FieldWork.Seed, "wheat"); f.repeats = repeats; for (int h = 0; h < 110; h++) { Grow(s, f, 1, moist); if (!weeds) All(s, f, FieldWork.Weed); } for (int i = 0; i < f.Grow.Length; i++) f.Grow[i] = 250; return Reap(s, f, FieldWork.Harvest, 100f); }
            float good = Run(.6f, .8f, 0, false), dry = Run(.05f, .8f, 0, false), poor = Run(.6f, .02f, 0, false), weedy = Run(.6f, .8f, 0, true), tired = Run(.6f, .8f, 4, false); Debug.Log($"[SHEETS] wheat good {good:0} dry {dry:0} poor {poor:0} weedy {weedy:0} repeated {tired:0}"); Assert.That(dry, Is.LessThan(good * .85f)); Assert.That(poor, Is.LessThan(good * .97f)); Assert.That(weedy, Is.LessThan(good * .97f)); Assert.That(tired, Is.LessThan(good * .97f));
        }

        [Test]
        public void EveryCrop_Grows_InItsSeason_AndPays()
        {
            string line = ""; foreach (CropDef c in AgroCatalog.Config.crops)
            {
                AgroSave s = Farm(); AgroField f = F(s); f.n = f.p = f.k = .8f; for (int i = 0; i < f.Soil.Length; i++) { f.Soil[i] = AgroSim.Fine; } AgroSim.Add(s, "seed_" + c.id, 12f, 1f, 8f); Assert.That(All(s, f, FieldWork.Seed, c.id), Is.GreaterThan(230), c.id); var w = Fair; w.Air = w.Soil = c.tempBest; int h = 0; for (; h < 400 && AgroSim.Growth(f) < (c.harvest == "mow" ? .9f : .985f); h++) { for (int i = 0; i < f.Moist.Length; i++) f.Moist[i] = (byte)((c.water + .05f) * 255f); AgroSim.FieldHour(s, f, w, 8f + h % 11); }
                Assert.That(h, Is.InRange(c.days * 14f, c.days * 60f), c.id + " grows in " + h + " h"); float got; if (c.harvest == "mow") { All(s, f, FieldWork.Mow); got = Reap(s, f, FieldWork.Bale, 100f); } else got = Reap(s, f, FieldWork.Harvest, 100f); float value = got * AgroCatalog.Item(c.item).price * .85f, cost = AgroCatalog.Item("seed_" + c.id).buy * 10f; line += $"{c.id} {h / 24f:0.0}d {got:0} {value - cost:+0;-0}₺ | "; Assert.That(value, Is.GreaterThan(cost * 1.3f), c.id + " must pay"); if (c.perennial) Assert.That(f.crop, Is.EqualTo(c.id));
            }
            Debug.Log("[SHEETS] crops " + line);
        }

        [Test]
        public void SaveRoundTrip_KeepsEverything()
        {
            AgroSave s = Farm(50000f); s.xp = 5000; AgroField f = F(s); All(s, f, FieldWork.Plow); for (int i = 0; i < 40; i++) AgroSim.Work(s, f, i, FieldWork.Cultivate, "", 1f, out _, out _, out _); f.Moist[7] = 99; string why; Assert.That(AgroFarm.BuyMachine(s, "tractor_s", 8f, Pay, out why), why); Assert.That(AgroFarm.Build(s, "chicken_coop", 8f, Pay, out why), why); Assert.That(AgroFarm.BuyAnimal(s, "chicken", true, true, 20f, Pay, new System.Random(1), out why), why); AgroFarm.Hire(s, "tractor", 8f, new System.Random(1), out _);
            AgroSim.Pack(s); var d = new SaveData { agro = s }; AgroSave b = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d)).agro; AgroSim.Ensure(b); AgroField g = F(b); Assert.That(g.Soil, Is.EqualTo(f.Soil)); Assert.That(g.Moist[7], Is.EqualTo(99)); Assert.That(b.machines.Count + b.animals.Count + b.workers.Count + b.buildings.Count, Is.EqualTo(4)); Assert.That(b.animals[0].name, Is.EqualTo(s.animals[0].name)); Assert.That(b.started); var old = JsonUtility.FromJson<SaveData>("{\"money\":5}"); if (old.agro == null) old.agro = new AgroSave(); AgroSim.Ensure(old.agro); Assert.That(old.agro.fields.Count, Is.EqualTo(7));
        }

        [Test]
        public void Animals_Eat_Produce_Breed_AndSuffer()
        {
            AgroSave s = Farm(200000f); s.xp = 9000; string why; var rnd = new System.Random(3); foreach (string b in new[] { "cow_shed", "sheep_shelter", "goat_shelter", "chicken_coop", "pig_pen", "rabbit_hutch", "stable", "warehouse", "milk_store", "feed_store", "fence" }) Assert.That(AgroFarm.Build(s, b, 8f, Pay, out why), b + why); foreach (AgroBuilding b in s.buildings) b.ready = 8f; foreach (AnimalDef d in AgroCatalog.Config.animals) { Assert.That(AgroFarm.BuyAnimal(s, d.id, true, true, 9f, Pay, rnd, out why), d.id + why); if (d.id != "beef_cow" && d.id != "horse") Assert.That(AgroFarm.BuyAnimal(s, d.id, false, true, 9f, Pay, rnd, out why), d.id + why); }
            s.lastHour = 9f; float hour = 9f; int got = 0; string line = ""; foreach (AgroAnimal a in s.animals.Where(a => a.female && s.animals.Exists(m => m.kind == a.kind && !m.female)).ToArray()) Assert.That(AgroSim.Breed(s, a, 9f, out why), a.kind + ": " + why); var sum = new System.Collections.Generic.Dictionary<string, float>();
            for (int d = 0; d < 12; d++) for (int h = 0; h < 24; h++) { hour += 1f; if (h % 8 == 0) { AgroSim.Add(s, "feed", 300f, 1f, hour); s.tank = 200f; foreach (AgroBuilding b in s.buildings) if (AgroCatalog.Building(b.def).pastureL > 0f) { AgroFarm.Feed(s, b, out _); AgroFarm.Water(s, b, out _); AgroFarm.Clean(s, b, hour, out _); } } AgroSim.Advance(s, hour, rnd, Pay, Fair); foreach (AgroAnimal a in s.animals) { a.sick = false; float x = AgroSim.Collect(s, a, hour, 1f, out string item); if (x > 0f) { got++; sum.TryGetValue(item, out float t); sum[item] = t + x; } } foreach (AgroStack x in s.store.Where(x => AgroCatalog.Item(x.item).store == "milk" || AgroCatalog.Item(x.item).store == "produce").ToArray()) s.store.Remove(x); }
            line = string.Join(", ", sum.Select(x => $"{x.Key} {x.Value:0.#}")); Debug.Log($"[SHEETS] animals 12 days: {line}; births {s.births}; herd {s.animals.Count}; moods {string.Join(" ", s.animals.Take(14).Select(a => $"{a.kind}:{a.happy:0.0}/{a.health:0.0}"))}"); Assert.That(sum.Keys, Is.SupersetOf(new[] { "milk", "goat_milk", "egg", "duck_egg", "wool", "rabbit_wool" })); Assert.That(s.births, Is.GreaterThanOrEqualTo(6)); Assert.That(s.animals.Where(a => a.mother == 0).Average(a => a.health), Is.GreaterThan(.8f));
            AgroAnimal calf = s.animals.First(a => a.mother > 0); Assert.That(calf.weight, Is.GreaterThan(AgroCatalog.Animal(calf.kind).weight * .12f)); foreach (AgroBuilding b in s.buildings) b.feed = b.water = 0f; s.tank = 0f; s.store.Clear(); AgroAnimal cow = s.animals.First(a => a.kind == "dairy_cow" && a.female); foreach (AgroAnimal a in s.animals) a.pasture = false; float health = cow.health; for (int h = 0; h < 72; h++) { hour += 1f; s.tank = 0f; AgroSim.Advance(s, hour, rnd, Pay, Fair); } Assert.That(cow.health, Is.LessThan(health - .3f), "hunger and thirst must hurt");
        }

        [Test]
        public void BetterLines_YieldMore_AndAreInherited()
        {
            AgroSave s = Farm(100000f); s.xp = 9000; var rnd = new System.Random(4); AgroFarm.Build(s, "cow_shed", 8f, Pay, out _); s.buildings[0].ready = 8f; Assert.That(AgroFarm.BuyAnimal(s, "dairy_cow", true, true, 9f, Pay, rnd, out string why, 2), why); Assert.That(AgroFarm.BuyAnimal(s, "dairy_cow", false, true, 9f, Pay, rnd, out why, 1), why); AgroAnimal cow = s.animals[0], plain = new AgroAnimal { kind = "dairy_cow", ageDays = cow.ageDays, weight = cow.weight };
            plain.health = cow.health; plain.happy = cow.happy; plain.hunger = cow.hunger; plain.thirst = cow.thirst; Assert.That(AgroSim.Productivity(cow), Is.GreaterThan(AgroSim.Productivity(plain) * 1.3f)); Assert.That(AgroSim.SaleValue(cow), Is.GreaterThan(AgroSim.SaleValue(plain))); Assert.That(AgroSim.Breed(s, cow, 9f, out why), why); cow.pregnant = AgroCatalog.Animal("dairy_cow").pregnantDays * 24f; s.lastHour = 9f; AgroSim.Advance(s, 11f, rnd, Pay, Fair); AgroAnimal calf = s.animals.Find(a => a.mother == cow.uid); Assert.NotNull(calf); Assert.That(calf.line, Is.InRange(1.2f, 1.33f)); s.xp = 0; s.animalXp = 0; Assert.That(AgroFarm.BuyAnimal(s, "dairy_cow", true, true, 9f, Pay, rnd, out _, 2), Is.False, "champion lines need experience");
        }

        [Test]
        public void Market_Saturates_AndContractsPay()
        {
            AgroSave s = Farm(50000f); s.xp = 3000; AgroFarm.Build(s, "warehouse", 8f, Pay, out _); s.buildings[0].ready = 8f; AgroSim.Add(s, "tomato", 200f, .9f, 9f); BuyerDef b = AgroCatalog.Buyer("wholesale"); float unit = AgroSim.Offer(s, b, "tomato", 20f, 9f) / 20f, bulk = AgroSim.Offer(s, b, "tomato", 200f, 9f) / 200f; Assert.That(bulk, Is.LessThan(unit)); Assert.That(AgroSim.Sell(s, b, "tomato", 150f, 9f, out float net, out string why), why); Assert.That(net, Is.GreaterThan(0f)); Assert.That(AgroSim.Offer(s, b, "tomato", 20f, 9f) / 20f, Is.LessThan(unit)); float a1 = AgroSim.MarketPrice(s, "wheat", 9f); Assert.That(Enumerable.Range(1, 20).Any(i => Mathf.Abs(AgroSim.MarketPrice(s, "wheat", 9f + i * 24f) - a1) > .02f), "prices move");
            float had = AgroSim.Have(s, "tomato"); BuyerDef hotel = AgroCatalog.Buyer("hotel"); AgroSim.Sell(s, hotel, "tomato", 999f, 9f, out _, out _); Assert.That(had - AgroSim.Have(s, "tomato"), Is.LessThanOrEqualTo(hotel.dayLimit + .01f), "the hotel takes a limited amount"); Assert.That(AgroSim.Sell(s, hotel, "wheat", 1f, 9f, out _, out _), Is.False); for (int d = 0; d < 6 && s.contracts.Count == 0; d++) { s.contractAt = 0f; AgroSim.MakeContracts(s, 9f + d * 24f, new System.Random(d)); } Assert.That(s.contracts.Count, Is.GreaterThan(0)); AgroContract c = s.contracts[0]; c.taken = true; Assert.That(AgroSim.Deliver(s, c, 20f, out _, out why), Is.False, "nothing in store"); s.store.Add(new AgroStack { item = c.item, amount = c.amount + 1f, quality = 1f }); Assert.That(AgroSim.Deliver(s, c, 20f, out net, out why), why); Assert.That(net, Is.GreaterThan(0f)); Assert.That(s.contracts.Contains(c), Is.False);
            var m = new AgroMachine { def = "pickup", load = "tomato", amount = 40f, quality = .9f }; Assert.That(AgroSim.SellLoad(s, AgroCatalog.Buyer("market"), m, 9f, out net, out why), why); Assert.That(net, Is.GreaterThan(0f)); Assert.That(m.amount, Is.Zero);
        }

        [Test]
        public void Staff_RunTheFarmAlone_FromPlowToSale()
        {
            AgroSave s = Farm(60000f); s.xp = 5000; string why; foreach (string m in new[] { "tractor_m", "plow", "cultivator", "seeder", "spreader", "sprayer", "combine" }) Assert.That(AgroFarm.BuyMachine(s, m, 8f, Pay, out why), m + why); foreach (string b in new[] { "silo", "warehouse", "workshop" }) AgroFarm.Build(s, b, 8f, Pay, out _); foreach (AgroBuilding b in s.buildings) b.ready = 8f; foreach (string r in new[] { "tractor", "harvester", "maintenance", "warehouse" }) AgroFarm.Hire(s, r, 8f, new System.Random(2), out _); AgroField f = F(s); f.owned = true; f.plan = "wheat"; AgroFarm.Irrigation(s, f, 4, 8f, Pay, out _); AgroSim.Add(s, "seed_wheat", 30f, 1f, 8f); AgroSim.Add(s, "npk", 30f, 1f, 8f); AgroSim.Add(s, "pesticide", 20f, 1f, 8f); AgroSim.Add(s, "fuel", 80f, 1f, 8f); AgroSim.Add(s, "spares", 6f, 1f, 8f);
            float money = _money, h = 8f; var rnd = new System.Random(5); int harvests = s.harvests; bool drove = false; for (int i = 0; i < 24 * 14 && s.harvests == harvests; i++) { h += 1f; s.tank = 200f; AgroSim.Advance(s, h, rnd, Pay, Fair); drove |= s.workers.Any(w => w.Mover != 0 && w.Field == "f1"); } Debug.Log($"[SHEETS] staff: harvest after {(h - 8f) / 24f:0.0} days, store wheat {AgroSim.Have(s, "wheat"):0}, spent {money - _money:0}, log: {string.Join(" / ", s.log.Take(6).Select(l => l.tr))}, states {string.Join("; ", s.workers.Select(w => w.role + ":" + w.state))}"); Assert.That(s.harvests, Is.GreaterThan(harvests)); Assert.That(drove, "operators name their machine"); Assert.That(AgroSim.Have(s, "wheat"), Is.GreaterThan(40f)); Assert.That(s.ledger.Sum(d => d.wages), Is.GreaterThan(0f));
            _money = 0f; AgroSim.Advance(s, h + 24f, rnd, Pay, Fair); Assert.That(_money, Is.GreaterThanOrEqualTo(-.01f), "wages never make debt"); Assert.That(s.workers.Min(w => w.mood), Is.LessThan(.95f));
        }

        [Test]
        public void Away_IsSimulatedQuickly_AndStoresSpoil()
        {
            AgroSave s = Farm(1e6f); s.xp = 9000; foreach (AgroField f in s.fields) { f.owned = true; for (int i = 0; i < f.Soil.Length; i++) { f.Soil[i] = AgroSim.Planted; f.Grow[i] = 2; } f.crop = "wheat"; } AgroFarm.Build(s, "chicken_coop", 8f, Pay, out _); s.buildings[0].level = 3; s.buildings[0].ready = 0f; for (int i = 0; i < 30; i++) AgroFarm.BuyAnimal(s, "chicken", i % 6 != 0, true, 9f, Pay, new System.Random(i), out _); AgroSim.Add(s, "milk", 20f, 1f, 8f); var t = Stopwatch.StartNew(); int h = AgroSim.Advance(s, 8f + 720f, new System.Random(1), Pay); t.Stop(); Debug.Log($"[SHEETS] away: {h} h in {t.ElapsedMilliseconds} ms"); Assert.That(h, Is.EqualTo(720)); Assert.That(t.ElapsedMilliseconds, Is.LessThan(1500)); Assert.That(AgroSim.Have(s, "milk"), Is.Zero, "milk spoils"); Assert.That(AgroSim.Advance(s, 8f + 720.5f, new System.Random(1), Pay), Is.Zero);
        }

        [Test]
        public void Machines_FuelWearAndPower_Matter()
        {
            AgroSave s = Farm(50000f); s.xp = 5000; AgroFarm.BuyMachine(s, "tractor_s", 8f, Pay, out _); AgroMachine m = s.machines[0]; m.fuel = .1f; Assert.That(AgroFarm.Refuel(s, m, out _), Is.False, "no diesel in store"); AgroFarm.BuyItem(s, "fuel", 60f, 8f, Pay, out _); Assert.That(AgroFarm.Refuel(s, m, out string why), why); Assert.That(m.fuel, Is.EqualTo(1f).Within(.01f)); m.wear = .97f; Assert.That(AgroSim.Tractor(s), Is.Null, "a broken tractor does not work"); Assert.That(AgroFarm.Service(s, m, 8f, out _), Is.False); AgroFarm.BuyItem(s, "spares", 4f, 8f, Pay, out _); Assert.That(AgroFarm.Service(s, m, 8f, out why), why); Assert.That(m.wear, Is.LessThan(.3f)); Assert.That(AgroCatalog.Machine("plow_l").power, Is.GreaterThan(AgroCatalog.Machine("tractor_s").power));
        }

        [Test]
        public void Building_RewardedAdSpeedup_ReducesByTwoHoursAndCompletesCleanly()
        {
            AgroSave s = Farm(50000f, 10f); s.xp = 9000;
            Assert.That(AgroFarm.ConstructionAdSpeedupHours, Is.EqualTo(2f));
            Assert.That(AgroFarm.Build(s, "warehouse", 10f, Pay, out string why), why); // 6 hours -> ready at 16
            Assert.That(AgroSim.Level(s, "warehouse", 10f), Is.EqualTo(0), "still building before speedup");

            // 1st rewarded ad: 6h -> 4h left
            Assert.That(AgroFarm.SpeedUpBuilding(s, "warehouse", 10f, AgroFarm.ConstructionAdSpeedupHours, out float rem, out bool done, out why), why);
            Assert.That(done, Is.False);
            Assert.That(rem, Is.EqualTo(4f).Within(0.01f));
            Assert.That(AgroSim.Level(s, "warehouse", 10f), Is.EqualTo(0));

            // 2nd & 3rd rewarded ads: 4h -> 2h -> 0h (completed!)
            Assert.That(AgroFarm.SpeedUpBuilding(s, "warehouse", 10f, 2f, out rem, out done, out why), why);
            Assert.That(done, Is.False);
            Assert.That(rem, Is.EqualTo(2f).Within(0.01f));

            Assert.That(AgroFarm.SpeedUpBuilding(s, "warehouse", 10f, 2f, out rem, out done, out why), why);
            Assert.That(done, Is.True);
            Assert.That(rem, Is.EqualTo(0f).Within(0.001f));
            Assert.That(AgroSim.Level(s, "warehouse", 10f), Is.EqualTo(1), "warehouse must be operational immediately on completion");

            // Refuses speedup when already complete
            Assert.That(AgroFarm.SpeedUpBuilding(s, "warehouse", 10f, 2f, out _, out _, out _), Is.False);

            // Verify Blender construction gear models exist in Resources/OurWorldLife
            foreach (string gear in new[] { "OW_HardHat", "OW_SafetyVest", "OW_BuilderHammer", "OW_TimberPlank" })
            {
                Assert.IsNotNull(Resources.Load<GameObject>("OurWorldLife/" + gear), "Missing Blender construction gear model: " + gear);
            }
        }
    }
}
