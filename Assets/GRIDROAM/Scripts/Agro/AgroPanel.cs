using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Core.Ads;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>Farm office: overview, fields, animals, stores, machines, buildings, market and staff.</summary>
    public sealed class AgroPanel : SimPanel
    {
        protected override Color Awning => OurWorldUiKit.AccentGreen;
        private static AgroPanel _instance; public static AgroPanel Instance => _instance; private string _field, _building, _item; private int _animal, _line; private bool _adSpeedupInFlight;
        private static AgroSave S => AgroManager.S; private static AgroManager A => AgroManager.Instance; private static float Now => AgroManager.Now; private static AgroConfig C => AgroCatalog.Config;
        private static readonly Color Leaf = new Color(.35f, .65f, .25f), Sky1 = new Color(.3f, .6f, .85f), Clay = new Color(.62f, .42f, .26f);

        public static void Open(int tab = 0) { if (S == null) return; AgroPanel p = Ensure(ref _instance); p._field = p._building = null; p._animal = 0; p.Show(tab); }
        public static void OpenField(string id) { AgroPanel p = Ensure(ref _instance); p._field = id; p._building = null; p._animal = 0; p.Show(1); }
        public static void OpenBuilding(string id) { AgroPanel p = Ensure(ref _instance); if (id == "greenhouse") { OpenField("gh"); return; } p._building = id; p._field = null; FarmBuildingDef d = AgroCatalog.Building(id); p.Show(d.store != "" ? 3 : id == "workshop" ? 4 : id == "farmhouse" ? 0 : d.pastureL > 0f ? 2 : 5); }
        public static void OpenAnimal(int uid) { AgroPanel p = Ensure(ref _instance); p._animal = uid; p._field = null; p.Show(2); }

        protected override string Title => T("Çiftlik Yönetimi", "Farm Management");
        protected override string Info => S == null || !S.started ? $"{Money:N0} ₺" : T($"{Money:N0} ₺  ·  seviye {AgroCatalog.Level(S)}  ·  {A.Weather.Name} {A.Weather.Air:0}°", $"{Money:N0} ₺  ·  level {AgroCatalog.Level(S)}  ·  {A.Weather.Name} {A.Weather.Air:0}°");
        protected override OurWorldIconId PanelIcon => OurWorldIconId.UiTractor;
        protected override OurWorldIconId[] TabIcons => Icons;
        private static readonly OurWorldIconId[] Icons = { OurWorldIconId.UiMap, OurWorldIconId.FarmSunflower, OurWorldIconId.FarmCow, OurWorldIconId.FarmBasket, OurWorldIconId.UiTractor, OurWorldIconId.BusinessShop, OurWorldIconId.UiCoins, OurWorldIconId.UiPeople };
        protected override string[] TabNames => En ? new[] { "Overview", "Fields", "Animals", "Stores", "Machines", "Buildings", "Market", "Staff" } : new[] { "Genel", "Tarlalar", "Hayvanlar", "Depo", "Makineler", "Binalar", "Pazar", "Çalışanlar" };
        protected override float LiveRefresh => 3f;

        protected override void OnShown()
        {
            _adSpeedupInFlight = false;
            PreloadConstructionAdIfNeeded();
        }

        protected override void OnClosed()
        {
            _adSpeedupInFlight = false;
        }

        private static void PreloadConstructionAdIfNeeded()
        {
            if (S == null || S.buildings == null || !S.buildings.Exists(b => b != null && b.ready > Now)) return;
            OurWorldAdsManager ads = OurWorldAdsManager.EnsureInstance();
            if (!ads.IsEnabled) return;
            if (!ads.IsInitialized) ads.RequestConsentAndInitialize();
            else ads.PreloadRewarded(AdPlacements.RewardedAgroConstructionSpeedup);
        }

        private static string Season => (En ? new[] { "Spring", "Summer", "Autumn", "Winter" } : new[] { "İlkbahar", "Yaz", "Sonbahar", "Kış" })[AgroWeather.SeasonOf(Now)];
        private void Try(bool ok, string why, string good = "") { Say(ok ? string.IsNullOrEmpty(why) ? good : why : why, ok); if (ok) GameFeelAudio.PlayUiClick(); MarkDirty(); }
        private static string Pct(float v) => $"%{v * 100f:0}";
        private static Color Grade(float v) => v > .66f ? Leaf : v > .33f ? Gold : Red;
        private static string Hours(float h) => h < 0f ? T("büyümüyor", "not growing") : h < 1f ? T("hazır", "ready") : h < 48f ? T($"{h:0} saat", $"{h:0} h") : T($"{h / 24f:0.0} gün", $"{h / 24f:0.0} days");

        public static string Condition(AgroAnimal a)
        {
            AnimalDef d = AgroCatalog.Animal(a.kind); if (a.sick) return T("hasta", "ill"); if (a.hunger > .7f) return T("aç", "hungry"); if (a.thirst > .7f) return T("susuz", "thirsty"); if (AgroSim.Ready(a)) return d.gives == "milk" ? T("sağılmaya hazır", "ready to milk") : d.gives == "wool" ? T("kırkılmaya hazır", "ready to shear") : T("yumurtası var", "has an egg"); if (a.pregnant >= 0f) return T("gebe", "pregnant"); if (a.clean < .4f) return T("kirli", "dirty"); return a.happy > .7f ? T("mutlu", "happy") : a.happy > .4f ? T("sakin", "calm") : T("mutsuz", "unhappy");
        }

        protected override void Fill(int tab)
        {
            if (S == null) return; AgroSim.Ensure(S);
            if (!S.started)
            {
                SimSpecialRow(OurWorldIapCatalog.SimAgroMasterId);
                Header(T("Aydos vadisinde kendi çiftliğin", "Your own farm in Aydos valley")); Paragraph(T("Başlangıç paketi: Güney tarla 5 günlüğüne kiralık, 10 birim tohum, 10 birim organik gübre ve el aletleri. Buradan tarla alır, hayvan yetiştirir, makine sürer ve ürünü pazarda satarsın.", "Starter pack: the south field leased for 5 days, 10 units of seed, 10 units of organic fertilizer and hand tools. From here you buy land, raise animals, drive machines and sell at the market."), 84);
                Row("Start", T("Çiftliği kur", "Found the farm"), T("Pazarda ürün satınca ve sözleşme teslim edince büyürsün", "Grow by selling produce and delivering contracts"), false, Leaf, new Act("AgroStart", AgroFarm.StartCost + " ₺", Teal, () => { bool ok = AgroFarm.Start(S, Now, A.Pay, out string why); Try(ok, why, T("Çiftlik kuruldu! Tarlalar sekmesinden çapayla başla", "The farm is yours! Start with the hoe in the Fields tab")); if (ok) SaveManager.Instance.Save(); })); return;
            }
            switch (tab) { case 0: Overview(); break; case 1: if (_field != null) Field(); else Fields(); break; case 2: if (_animal != 0 && S.animals.Exists(a => a.uid == _animal)) Animal(); else Animals(); break; case 3: Stores(); break; case 4: Machines(); break; case 5: Buildings(); break; case 6: Market(); break; default: Staff(); break; }
        }

        private void Overview()
        {
            SimSpecialRow(OurWorldIapCatalog.SimAgroMasterId);
            AgroDay t = AgroSim.Today(S, Now); int next = AgroCatalog.NextXp(S), xp = S.xp + S.animalXp; Header($"{Season} · {A.Weather.Name} {A.Weather.Air:0}°  ·  " + T($"toprak {A.Weather.Soil:0}°", $"soil {A.Weather.Soil:0}°")); Bar("Level", T("Çiftçilik seviyesi ", "Farming level ") + AgroCatalog.Level(S), next < 0 ? 1f : xp / (float)next, next < 0 ? T("en üst", "top") : $"{xp}/{next}", Teal); Bar("Tank", T("Su deposu", "Water tank"), S.tank / AgroSim.TankSize(S, Now), $"{S.tank:0}/{AgroSim.TankSize(S, Now):0}", Sky1, new Act("TankFill", T("Doldur", "Fill"), Blue, () => Try(AgroFarm.FillTank(S, Now, A.Pay, out string why), why, T("Depo doldu", "Tank filled"))));
            Row("Today", T($"Bugün: +{t.income:0} ₺  −{t.Expense:0} ₺", $"Today: +{t.income:0} ₺  −{t.Expense:0} ₺"), T($"tohum {t.seed:0} · yem {t.feed:0} · maaş {t.wages:0} · mazot {t.fuel:0} · bakım {t.care:0} · nakliye {t.transport:0} · kira {t.rent:0} · diğer {t.other:0}", $"seed {t.seed:0} · feed {t.feed:0} · wages {t.wages:0} · fuel {t.fuel:0} · care {t.care:0} · transport {t.transport:0} · rent {t.rent:0} · other {t.other:0}"), t.income > t.Expense, null);
            if (S.ledger.Count > 1) { float[] net = S.ledger.Take(14).Reverse().Select(x => x.income - x.Expense).ToArray(); Header(T("Son günlerin kârı", "Profit of the last days")); foreach (AgroDay d in S.ledger.Skip(1).Take(4)) Row("Day" + d.day, T($"{d.day}. gün: {d.income - d.Expense:+0;-0} ₺", $"Day {d.day}: {d.income - d.Expense:+0;-0} ₺"), T($"gelir {d.income:0} · gider {d.Expense:0}", $"income {d.income:0} · costs {d.Expense:0}"), false, d.income >= d.Expense ? Leaf : Red); }
            Header(T("Yapılacaklar", "To do")); int n = 0; foreach (AgroField f in S.fields.Where(f => AgroSim.Usable(S, f, Now))) { FieldWork w = AgroSim.Next(f, Now); if (w == FieldWork.None) continue; n++; string id = f.id; Row("Todo_" + id, AgroCatalog.Field(id).Name + ": " + AgroSim.WorkLabel(w), AgroSim.StageName(AgroSim.Stage(f)), false, Clay, new Act("Go_" + id, T("Aç", "Open"), Blue, () => { _field = id; Select(1); })); }
            int hungry = S.animals.Count(a => a.hunger > .7f || a.thirst > .7f), ill = S.animals.Count(a => a.sick), ready = S.animals.Count(a => AgroSim.Ready(a)); if (hungry + ill + ready > 0) { n++; Row("TodoAnimals", T($"{ready} hayvanda ürün hazır · {hungry} aç/susuz · {ill} hasta", $"{ready} with produce ready · {hungry} hungry or thirsty · {ill} ill"), "", false, ill > 0 ? Red : Gold, new Act("GoAnimals", T("Aç", "Open"), Blue, () => Select(2))); } if (n == 0) Paragraph(T("Şu an acil iş yok.", "Nothing urgent right now."));
            Header(T("Başarımlar", "Achievements")); foreach (AgroAchievement a in C.achievements) { bool got = S.achievements.Contains(a.id); Bar("Ach_" + a.id, a.Name, got ? 1f : AgroSim.Stat(S, a.stat) / a.need, got ? T("tamam", "done") : $"{AgroSim.Stat(S, a.stat):0}/{a.need:0} · +{a.reward} ₺", got ? Teal : Gold); }
            Header(T("Defter", "Journal")); foreach (AgroNote l in S.log.Take(8)) Paragraph($"{Mathf.FloorToInt(l.hour / 24f)}. {T("gün", "day")} {Mathf.Repeat(l.hour, 24f):00}:00 — {(En ? l.en : l.tr)}", 30);
        }

        private void Fields()
        {
            foreach (FieldDef d in C.fields)
            {
                AgroField f = S.fields.Find(x => x.id == d.id); string id = d.id; bool use = AgroSim.Usable(S, f, Now); CropDef c = AgroCatalog.Crop(f.crop); if (!use) { if (d.kind == "greenhouse") { Row("Field_" + id, d.Name, T("Binalar sekmesinden kurulur", "Built in the Buildings tab"), false, null); continue; } Row("Field_" + id, d.Name + T($" · seviye {d.level}", $" · level {d.level}"), T($"{d.w * d.l * 4} m² · satın al {d.price:N0} ₺ · 5 gün kira {d.rent * 5:0} ₺", $"{d.w * d.l * 4} m² · buy {d.price:N0} ₺ · 5 days {d.rent * 5:0} ₺"), false, null, new Act("Rent_" + id, T("5 gün kirala", "Rent 5 days"), Blue, () => Try(AgroFarm.RentField(S, id, 5, Now, A.Pay, out string why), why, T("Kiralandı", "Leased"))), new Act("Buy_" + id, T("Satın al", "Buy"), Gold, () => Try(AgroFarm.BuyField(S, id, Now, A.Pay, out string why), why, T("Tarla senin", "The field is yours")))); continue; }
                float left = c != null ? AgroSim.HoursLeft(S, f, Now) : 0f; string own = f.owned || d.kind == "greenhouse" ? T("senin", "owned") : T($"kira {(f.rentUntil - Now) / 24f:0.0} gün", $"lease {(f.rentUntil - Now) / 24f:0.0} d"); Row("Field_" + id, d.Name + " · " + (c != null ? c.Name + " " + Pct(AgroSim.Growth(f)) : AgroSim.StageName(AgroSim.Stage(f))), own + (c != null ? T(" · hasada ", " · harvest in ") + Hours(left) : "") + T(" · nem ", " · moisture ") + Pct(AgroSim.Mean(f.Moist)) + " · " + AgroSim.WorkLabel(AgroSim.Next(f, Now)), true, c != null ? Leaf : Clay, new Act("Open_" + id, T("Aç", "Open"), Teal, () => { _field = id; MarkDirty(); }));
            }
        }

        private void Field()
        {
            FieldDef d = AgroCatalog.Field(_field); AgroField f = S.fields.Find(x => x.id == _field); if (d == null || !AgroSim.Usable(S, f, Now)) { Fields(); return; } bool glass = d.kind == "greenhouse"; CropDef c = AgroCatalog.Crop(f.crop); FieldWork next = AgroSim.Next(f, Now);
            Row("FieldTop", d.Name + " · " + (c != null ? c.Name + ", " + AgroSim.StageName(AgroSim.Stage(f)).ToLower() : AgroSim.StageName(AgroSim.Stage(f))), c != null ? T("hasada ", "harvest in ") + Hours(AgroSim.HoursLeft(S, f, Now)) + T(" · beklenen ", " · expected ") + $"{Expect(f, c):0}" : T("Sıradaki iş: ", "Next: ") + AgroSim.WorkLabel(next), true, c != null ? Leaf : Clay, new Act("Back", T("Tüm tarlalar", "All fields"), Blue, () => { _field = null; MarkDirty(); }), new Act("Mark", T("Haritada göster", "Show on map"), Blue, () => { PhonePanelController.Instance?.SetCustomWaypoint(new Vector3(d.x, 0f, d.z), d.Name); Say(T("Haritada işaretlendi", "Marked on the map"), true); }));
            Header(T("Elle çalış: aleti al, tarlada X'e basılı tut", "Work by hand: take the tool, hold X on the field")); HandTool best = AgroHands.For(next); if (next == FieldWork.Harvest && c != null && c.harvest == "combine") best = HandTool.Scythe; foreach (HandTool[] row in new[] { new[] { HandTool.Hoe, HandTool.Seed, HandTool.Fertilizer, HandTool.Can }, new[] { HandTool.Weeder, HandTool.Basket, HandTool.Scythe, HandTool.Fork } }) Row("Tools" + (int)row[0], row.Contains(best) ? "→ " + AgroHands.Name(best) : AgroHands.Name(row[0]) + "…", AgroSim.WorkLabel(next), row.Contains(best), null, row.Select(t => new Act("Tool_" + t, AgroHands.Name(t), t == best ? Teal : Blue, () => { A.Hands.Equip(t); Close(); AgroManager.Say(AgroHands.Name(t) + T(": tarlada X'e (ya da Çalış düğmesine) basılı tut, Z bırakır", ": hold X (or the Work button) on the field, Z puts it away")); })).ToArray());
            Header(T("Toprak", "Soil")); float water = c?.water ?? .5f, m = AgroSim.Mean(f.Moist); Bar("Moist", T("Nem", "Moisture"), m, Pct(m) + (c != null ? T($" (ister {c.water * 100:0})", $" (wants {c.water * 100:0})") : ""), m < water - .12f ? Red : Sky1); foreach ((string id, string tr, string en, float v, float want) in new[] { ("N", "Azot", "Nitrogen", f.n, c?.n ?? .3f), ("P", "Fosfor", "Phosphorus", f.p, c?.p ?? .2f), ("K", "Potasyum", "Potassium", f.k, c?.k ?? .2f), ("O", "Organik madde", "Organic matter", f.organic, .3f) }) Bar("Soil" + id, T(tr, en), v, Pct(v), v < want ? Red : v > 1.02f ? Gold : Clay);
            Row("SoilInfo", T($"Toprak kalitesi {Pct(AgroSim.SoilQuality(f))} · bitki sağlığı {Pct(f.health)}", $"Soil quality {Pct(AgroSim.SoilQuality(f))} · plant health {Pct(f.health)}"), T($"yabani ot {Pct(AgroSim.Mean(f.Weed))} · zararlı {Pct(f.pests)} · önceki ürün {AgroCatalog.Crop(f.lastCrop)?.Name ?? "yok"}{(f.repeats > 0 ? $" · üst üste {f.repeats + 1}. ekim" : "")}", $"weeds {Pct(AgroSim.Mean(f.Weed))} · pests {Pct(f.pests)} · previous crop {AgroCatalog.Crop(f.lastCrop)?.Name ?? "none"}{(f.repeats > 0 ? $" · planted {f.repeats + 1} times in a row" : "")}"), false, null);
            string fert = A.Fleet.Fertilizer; Row("Fert", T("Kullanılacak gübre: ", "Fertilizer in use: ") + AgroCatalog.Item(fert).Name, T($"depoda {AgroSim.Have(S, fert):0.#}, tarla başına 10", $"{AgroSim.Have(S, fert):0.#} in store, 10 per field"), false, null, new Act("FertNext", T("Değiştir", "Change"), Blue, () => { A.Fleet.CycleFertilizer(); MarkDirty(); }));
            Row("Irrigation", T("Sulama: ", "Watering: ") + AgroFarm.IrrigationName(f.irrigation), f.irrigation == 0 ? T("sulama kabı, tanker ya da yağmur", "can, tanker or rain") : f.watering ? T("şu an çalışıyor", "running now") : f.irrigation == 4 ? T("toprak sensörü açıp kapatır", "the soil sensor switches it") : T("kapalı", "off"), f.watering, null, f.irrigation > 0 && f.irrigation < 4 ? new Act("WaterSwitch", f.watering ? T("Kapat", "Stop") : T("Aç", "Start"), f.watering ? Gold : Teal, () => { f.watering = !f.watering; MarkDirty(); }) : new Act("WaterNone", T("Elle", "By hand"), Blue, () => { }, false), f.irrigation < 4 ? new Act("WaterUp", T("Yükselt: ", "Upgrade: ") + AgroFarm.IrrigationName(f.irrigation + 1), Gold, () => Try(AgroFarm.Irrigation(S, f, f.irrigation + 1, Now, A.Pay, out string why), why, T("Kuruldu", "Installed"))) : new Act("WaterMax", T("En üst", "Top level"), Blue, () => { }, false));
            if (glass) { Header(T("Sera iklimi", "Greenhouse climate")); Row("GhAir", T($"İçerisi {S.ghAir:0.0}° · nem {Pct(S.ghHumidity)}", $"Inside {S.ghAir:0.0}° · humidity {Pct(S.ghHumidity)}"), T($"dışarısı {A.Weather.Air:0}°, hedef {S.ghTemp:0}°", $"outside {A.Weather.Air:0}°, target {S.ghTemp:0}°"), true, null, new Act("GhHeat", S.ghHeat ? T("Isıtıcı açık", "Heater on") : T("Isıtıcı kapalı", "Heater off"), S.ghHeat ? Teal : Blue, () => { S.ghHeat = !S.ghHeat; MarkDirty(); }), new Act("GhLight", S.ghLight ? T("Lamba açık", "Lamps on") : T("Lamba kapalı", "Lamps off"), S.ghLight ? Teal : Blue, () => { S.ghLight = !S.ghLight; MarkDirty(); })); Row("GhSet", T($"Hedef {S.ghTemp:0}° · havalandırma {Pct(S.ghVent)}", $"Target {S.ghTemp:0}° · vents {Pct(S.ghVent)}"), T("Havalandırma nemi ve sıcağı düşürür", "Vents lower heat and humidity"), false, null, new Act("GhCool", "−1°", Blue, () => { S.ghTemp = Mathf.Max(10f, S.ghTemp - 1f); MarkDirty(); }), new Act("GhWarm", "+1°", Blue, () => { S.ghTemp = Mathf.Min(32f, S.ghTemp + 1f); MarkDirty(); }), new Act("GhVentDown", T("Kıs", "Close"), Blue, () => { S.ghVent = Mathf.Max(0f, S.ghVent - .2f); MarkDirty(); }), new Act("GhVentUp", T("Aç", "Open"), Blue, () => { S.ghVent = Mathf.Min(1f, S.ghVent + .2f); MarkDirty(); })); }
            Row("Auto", T("Çalışanlar bu tarlada çalışsın", "Staff may work this field"), T("Ekim planındaki ürünü eker, bakar ve hasat eder", "They sow the planned crop, tend it and harvest"), f.auto, null, new Act("AutoSwitch", f.auto ? T("Evet", "Yes") : T("Hayır", "No"), f.auto ? Teal : Blue, () => { f.auto = !f.auto; MarkDirty(); }), !glass && f.owned ? new Act("SellField", T($"Sat {d.price * .75f:0} ₺", $"Sell {d.price * .75f:0} ₺"), Red, () => Try(AgroFarm.SellField(S, d.id, Now, A.Pay, out string why), why, T("Tarla satıldı", "Field sold"))) : new Act("RentMore", T($"+5 gün {d.rent * 5:0} ₺", $"+5 days {d.rent * 5:0} ₺"), Gold, () => Try(AgroFarm.RentField(S, d.id, 5, Now, A.Pay, out string why), why, T("Kira uzadı", "Lease extended")), !glass));
            Header(T("Ekim planı: tohum seç", "Sowing plan: choose a seed")); int season = AgroWeather.SeasonOf(Now); foreach (CropDef x in C.crops.OrderByDescending(x => AgroSim.Have(S, "seed_" + x.id) > .01f).ThenBy(x => x.level)) { if (glass && x.group != "vegetable" && x.id != "strawberry") continue; bool ok = glass || x.GrowsIn(season), open = AgroCatalog.Level(S) >= x.level; float have = AgroSim.Have(S, "seed_" + x.id), cost = AgroCatalog.Item("seed_" + x.id).buy * 10f; string id = x.id; Row("Crop_" + id, x.Name + (open ? "" : T($" · seviye {x.level}", $" · level {x.level}")) + (ok ? "" : T(" · mevsimi değil", " · out of season")), T($"{x.days:0.0} gün · verim ~{x.yield:0} · {AgroSim.MarketPrice(S, x.item, Now):0.0} ₺ · en iyi {x.tempBest:0}° · {HarvestBy(x)} · tohum {have:0.#}", $"{x.days:0.0} days · yield ~{x.yield:0} · {AgroSim.MarketPrice(S, x.item, Now):0.0} ₺ · best at {x.tempBest:0}° · {HarvestBy(x)} · seed {have:0.#}"), f.plan == id, new Color(x.ripe[0], x.ripe[1], x.ripe[2]), new Act("Seed_" + id, T($"10 tohum {cost:0} ₺", $"10 seed {cost:0} ₺"), Gold, () => Try(AgroFarm.BuyItem(S, "seed_" + id, 10f, Now, A.Pay, out string why), why, T("Tohum alındı", "Seed bought")), open), new Act("Plan_" + id, f.plan == id ? T("Seçili", "Chosen") : T("Bunu ek", "Sow this"), Teal, () => { f.plan = id; MarkDirty(); }, f.plan != id)); }
        }

        private static float Expect(AgroField f, CropDef c) => c.yield * Mathf.Lerp(.35f, 1.1f, f.health) * Mathf.Lerp(.75f, 1.15f, AgroSim.SoilQuality(f)) * (1f - .4f * AgroSim.Mean(f.Weed)) * (1f - .4f * f.pests);
        private static string HarvestBy(CropDef c) => c.harvest == "combine" ? T("biçerdöver ya da tırpan", "combine or scythe") : c.harvest == "harvester" ? T("kök hasat makinesi ya da el", "root harvester or by hand") : c.harvest == "mow" ? T("biç ve balyala", "mow and bale") : T("elle toplanır", "picked by hand");

        private void Animals()
        {
            Row("Line", T("Satın alınacak soy: ", "Line to buy: ") + AgroSim.LineName(AgroFarm.LineValue[_line]), T($"verim ×{AgroFarm.LineValue[_line]:0.00}, fiyat ×{AgroFarm.LinePrice[_line]:0.0}, seviye {AgroFarm.LineLevel[_line]} · yavrular soyu miras alır", $"yield ×{AgroFarm.LineValue[_line]:0.00}, price ×{AgroFarm.LinePrice[_line]:0.0}, level {AgroFarm.LineLevel[_line]} · young inherit it"), false, null, new Act("LineNext", T("Değiştir", "Change"), Blue, () => { _line = (_line + 1) % 3; MarkDirty(); }));
            foreach (FarmBuildingDef d in C.buildings.Where(b => b.pastureL > 0f).OrderByDescending(b => b.id == _building))
            {
                AgroBuilding b = AgroSim.Building(S, d.id); int level = AgroSim.Level(S, d.id, Now), living = AgroSim.Living(S, d.id), room = AgroSim.Room(S, d.id, Now); string id = d.id; if (level == 0) { Row("Pen_" + id, d.Name, b != null ? T($"inşaat {b.ready - Now:0.#} saat daha", $"building for {b.ready - Now:0.#} more hours") : T("henüz yok", "not built yet"), false, null, new Act("GoBuild_" + id, T("Binalar", "Buildings"), Blue, () => Select(5))); continue; }
                float cap = AgroSim.TroughSize(S, b); Header($"{d.Name} · {living}/{room}"); Row("Care_" + id, T($"Yem {Pct(b.feed / cap)} · su {Pct(b.water / cap)} · kir {Pct(b.dirt)}", $"Feed {Pct(b.feed / cap)} · water {Pct(b.water / cap)} · dirt {Pct(b.dirt)}"), living > 0 ? T($"ortalama mutluluk {Pct(S.animals.Where(a => AgroCatalog.Animal(a.kind).building == id).Average(a => a.happy))}", $"average mood {Pct(S.animals.Where(a => AgroCatalog.Animal(a.kind).building == id).Average(a => a.happy))}") : T("boş", "empty"), false, null, new Act("Feed_" + id, T("Yem ver", "Feed"), Teal, () => Chore("feed", id)), new Act("Water_" + id, T("Su ver", "Water"), Blue, () => Chore("water", id)), new Act("Clean_" + id, d.look == "coop" ? T("Topla / temizle", "Collect / clean") : T("Temizle", "Clean"), Blue, () => Chore("clean", id)));
                foreach (AnimalDef k in C.animals.Where(k => k.building == id)) { string kind = k.id; Row("Buy_" + kind, T($"{k.nameTr} al · {k.price * AgroFarm.LinePrice[_line]:0} ₺", $"Buy {k.nameEn} · {k.price * AgroFarm.LinePrice[_line]:0} ₺"), (AgroCatalog.Level(S) < k.level ? T($"seviye {k.level} · ", $"level {k.level} · ") : "") + (k.product != "" ? T($"{AgroCatalog.Item(k.product).nameTr}, {k.cycleHours:0} saatte {k.amount:0.#}", $"{AgroCatalog.Item(k.product).nameEn}, {k.amount:0.#} every {k.cycleHours:0} h") : T("canlı satış, ağırlığa göre", "sold live by weight")), false, null, new Act("Female_" + kind, T("Dişi", "Female"), Gold, () => Try(AgroFarm.BuyAnimal(S, kind, true, true, Now, A.Pay, A.Rnd, out string why, _line), why, T("Çiftliğe geldi", "Arrived at the farm"))), new Act("Male_" + kind, En ? k.maleEn : k.maleTr, Gold, () => Try(AgroFarm.BuyAnimal(S, kind, false, true, Now, A.Pay, A.Rnd, out string why, _line), why, T("Çiftliğe geldi", "Arrived at the farm"))), new Act("Young_" + kind, $"{k.childTr} {k.price * .45f * AgroFarm.LinePrice[_line]:0} ₺".Replace(k.childTr, En ? k.childEn : k.childTr), Blue, () => Try(AgroFarm.BuyAnimal(S, kind, A.Rnd.Next(2) == 0, false, Now, A.Pay, A.Rnd, out string why, _line), why, T("Çiftliğe geldi", "Arrived at the farm")))); }
                foreach (AgroAnimal a in S.animals.Where(a => AgroCatalog.Animal(a.kind).building == id).OrderByDescending(a => a.sick).ThenByDescending(a => a.product)) { AgroAnimal x = a; Row("Animal_" + a.uid, $"{a.name} · {AgroCatalog.Animal(a.kind).NameOf(a)}", T($"{Condition(a)} · sağlık {Pct(a.health)} · {a.weight:0.#} kg", $"{Condition(a)} · health {Pct(a.health)} · {a.weight:0.#} kg"), false, a.sick ? Red : a.hunger > .7f || a.thirst > .7f ? Gold : Leaf, new Act("Look_" + a.uid, T("Aç", "Open"), Blue, () => { _animal = x.uid; MarkDirty(); })); }
            }
        }

        private void Chore(string kind, string building)
        {
            FarmBuildingDef d = AgroCatalog.Building(building); if (Vector2.Distance(new Vector2(d.x, d.z), Here) > 45f) { PhonePanelController.Instance?.SetCustomWaypoint(new Vector3(d.x, 0f, d.z), d.Name); Say(T("Çiftlikte olmalısın, yeri haritada işaretlendi", "You must be at the farm, marked on the map"), false); return; } Close(); A.Hands.Care(kind, building);
        }
        private static Vector2 Here { get { Vector3 p = Player.PlayerModeController.Instance.ActiveWorldPosition; return new Vector2(p.x, p.z); } }
        private void Tend(string kind, AgroAnimal a) { AgroAnimalActor x = A.Herd.Actor(a.uid); if (x == null || Vector2.Distance(new Vector2(x.transform.position.x, x.transform.position.z), Here) > 45f) { Say(T("Çiftlikte olmalısın", "You must be at the farm"), false); return; } Close(); A.Hands.Tend(kind, a); }

        private void Animal()
        {
            AgroAnimal a = S.animals.Find(x => x.uid == _animal); AnimalDef d = AgroCatalog.Animal(a.kind); bool gives = d.product != "" && AgroSim.Adult(a) && (a.female || d.gives == "wool"); Row("AnimalTop", $"{a.name} · {d.NameOf(a)} · {(a.female ? T("dişi", "female") : T("erkek", "male"))}", T($"{a.ageDays:0.0} günlük · {a.weight:0.#} kg · {Condition(a)} · {AgroSim.LineName(a.line)} ×{a.line:0.00}{(a.mother > 0 ? " · çiftlikte doğdu" : "")}", $"{a.ageDays:0.0} days old · {a.weight:0.#} kg · {Condition(a)} · {AgroSim.LineName(a.line)} ×{a.line:0.00}{(a.mother > 0 ? " · born here" : "")}"), true, a.sick ? Red : Leaf, new Act("BackAnimals", T("Tüm hayvanlar", "All animals"), Blue, () => { _animal = 0; MarkDirty(); }));
            foreach ((string id, string tr, string en, float v) in new[] { ("H", "Sağlık", "Health", a.health), ("F", "Tokluk", "Fullness", 1f - a.hunger), ("W", "Suya doygunluk", "Hydration", 1f - a.thirst), ("E", "Enerji", "Energy", a.energy), ("M", "Mutluluk", "Happiness", a.happy), ("C", "Temizlik", "Cleanliness", a.clean) }) Bar("Need" + id, T(tr, en), v, Pct(v), Grade(v)); if (gives) Bar("Product", AgroCatalog.Item(d.product).Name, a.product, a.product >= .5f ? T("hazır", "ready") : Pct(a.product), Gold, new Act("Collect", d.gives == "milk" ? T("Sağ", "Milk") : d.gives == "wool" ? T("Kırk", "Shear") : T("Topla", "Collect"), Teal, () => Tend("collect", a), a.product >= .5f && !a.sick)); if (a.pregnant >= 0f) Bar("Pregnant", T("Gebelik", "Pregnancy"), a.pregnant / (d.pregnantDays * 24f), T($"{d.pregnantDays - a.pregnant / 24f:0.0} gün kaldı", $"{d.pregnantDays - a.pregnant / 24f:0.0} days left"), Leaf);
            Row("Tend", T("Yanında ilgilen", "Care for it"), T("Muayene, tımar ve tedavi birkaç saniye sürer", "Checks, brushing and treatment take a few seconds"), false, null, new Act("Check", T("Muayene", "Check"), Blue, () => Tend("check", a)), new Act("Brush", T("Tımar et", "Brush"), Blue, () => Tend("brush", a)), new Act("Vet", T($"Veteriner {C.vetPrice:0} ₺", $"Vet {C.vetPrice:0} ₺"), Gold, () => Tend("treat", a), a.sick || a.health < .9f));
            Row("Place", a.pasture ? T("Gündüz otlakta", "Out on pasture by day") : T("Barınakta kalıyor", "Kept in the shelter"), T("Otlak mutluluk ve taze ot verir, barınak kötü havadan korur", "Pasture gives grass and joy, the shelter protects from bad weather"), false, null, new Act("Pasture", a.pasture ? T("Barınağa al", "Bring in") : T("Otlağa çıkar", "Turn out"), Teal, () => { a.pasture = !a.pasture; MarkDirty(); }), new Act("PastureAll", T("Hepsi", "All of them"), Blue, () => { bool to = !a.pasture; foreach (AgroAnimal o in S.animals.Where(o => AgroCatalog.Animal(o.kind).building == d.building)) o.pasture = to; MarkDirty(); }));
            Row("Breed", T("Çiftleştir", "Breed"), a.breedWait > 0f ? T($"dinlenme {a.breedWait:0} saat", $"rest {a.breedWait:0} h") : T($"gebelik {d.pregnantDays:0.#} gün, en çok {d.litter} yavru", $"{d.pregnantDays:0.#} days, up to {d.litter} young"), false, null, new Act("BreedBtn", T("Çiftleştir", "Breed"), Teal, () => Try(AgroSim.Breed(S, a, Now, out string why), why, T("Gebe kaldı", "She is pregnant")), a.female)); Row("Sell", T($"Canlı satış: {AgroSim.SaleValue(a)} ₺", $"Live sale: {AgroSim.SaleValue(a)} ₺"), T("Ağırlık ve sağlığa göre", "By weight and health"), false, null, new Act("SellAnimal", T("Sat", "Sell"), Red, () => { bool ok = AgroFarm.SellAnimal(S, a, Now, A.Pay, out string why); if (ok) _animal = 0; Try(ok, why, T("Satıldı", "Sold")); }));
        }

        private void Stores()
        {
            foreach ((string store, string tr, string en) in new[] { ("grain", "Tahıl", "Grain"), ("produce", "Sebze, meyve, yumurta", "Produce and eggs"), ("milk", "Süt", "Milk"), ("goods", "Yün ve pamuk", "Wool and cotton"), ("feed", "Yem", "Feed"), ("supply", "Malzeme", "Supplies"), ("seed", "Tohum", "Seed") })
            {
                float used = AgroSim.Used(S, store), cap = AgroSim.Capacity(S, store, Now); Bar("Store_" + store, T(tr, en), used / Mathf.Max(1f, cap), $"{used:0}/{cap:0}", used > cap * .9f ? Red : Teal); foreach (AgroStack x in S.store.Where(x => AgroCatalog.Item(x.item)?.store == store)) { ItemDef d = AgroCatalog.Item(x.item); string id = x.item; bool sale = store != "supply" && store != "seed"; if (sale) Row("Stock_" + id, $"{d.Name}: {x.amount:0.#}", T($"kalite {x.quality * 100:0} · {(d.spoilDays > 0f ? "tazelik " + Pct(x.fresh) + " · " : "")}piyasa {AgroSim.MarketPrice(S, id, Now):0.00} ₺", $"quality {x.quality * 100:0} · {(d.spoilDays > 0f ? "freshness " + Pct(x.fresh) + " · " : "")}market {AgroSim.MarketPrice(S, id, Now):0.00} ₺"), false, null, new Act("Load_" + id, T("Araca yükle", "Load up"), Blue, () => { AgroMachineView v = A.Fleet.Views.FirstOrDefault(k => (k.Def.look == "trailer" || k.Def.look == "pickup") && A.Fleet.InYard(k.transform.position) && (k.Data.amount < .01f || k.Data.load == id) && k.Data.amount < k.Def.hopper - .1f); Try(A.Fleet.LoadUp(v, id, 200f, out string why), why, T("Yüklendi: pazara ya da otele götür", "Loaded: take it to the market or the hotel")); }), new Act("Market_" + id, T("Sat", "Sell"), Teal, () => { _item = id; Select(6); })); else Row("Stock_" + id, $"{d.Name}: {x.amount:0.#}", "", false, null); }
            }
            Header(T("Malzeme al", "Buy supplies")); foreach (ItemDef d in C.items.Where(d => d.buy > 0f && !d.id.StartsWith("seed_"))) { string id = d.id; float pack = id == "feed" || id == "fuel" ? 40f : id == "spares" ? 2f : 10f; Row("BuyItem_" + id, $"{d.Name} · {d.buy:0.0} ₺", T($"depoda {AgroSim.Have(S, id):0.#}", $"{AgroSim.Have(S, id):0.#} in store") + (d.n + d.p + d.k > 0f ? $" · N {d.n * 100:0} P {d.p * 100:0} K {d.k * 100:0}" : ""), false, null, new Act("Get_" + id, T($"{pack:0} al · {pack * d.buy:0} ₺", $"Buy {pack:0} · {pack * d.buy:0} ₺"), Gold, () => Try(AgroFarm.BuyItem(S, id, pack, Now, A.Pay, out string why), why, T("Alındı", "Bought")))); }
        }

        private void Machines()
        {
            foreach (AgroMachine m in S.machines) { AgroMachine x = m; MachineDef d = AgroCatalog.Machine(m.def); Row("Machine_" + m.uid, d.Name + (m.wear >= .95f ? T(" · ARIZALI", " · BROKEN") : ""), (d.Vehicle ? T("yakıt ", "fuel ") + Pct(m.fuel) + " · " : "") + T("yıpranma ", "wear ") + Pct(m.wear) + (d.hopper > 0f ? T($" · yük {m.amount:0}/{d.hopper:0} {AgroCatalog.Item(m.load)?.nameTr}", $" · load {m.amount:0}/{d.hopper:0} {AgroCatalog.Item(m.load)?.nameEn}") : ""), false, m.wear > .7f ? Red : Leaf, new Act("Fuel_" + m.uid, T("Yakıt", "Fuel"), Teal, () => Try(AgroFarm.Refuel(S, x, out string why), why, T("Yakıt dolduruldu", "Refuelled")), d.Vehicle), new Act("Service_" + m.uid, T("Bakım", "Service"), Blue, () => Try(AgroFarm.Service(S, x, Now, out string why), why, T("Bakım yapıldı", "Serviced"))), new Act("SellM_" + m.uid, T("Sat", "Sell"), Red, () => Try(AgroFarm.SellMachine(S, x, Now, A.Pay, out string why), why, T("Satıldı", "Sold")))); } if (S.machines.Count == 0) Paragraph(T("Henüz makinen yok. El aletleriyle başlayabilir, sonra küçük traktör, pulluk, kültivatör ve mibzer alabilirsin.", "No machines yet. Start with hand tools, then get a small tractor, plow, cultivator and seed drill."), 58);
            Header(T("Sürüş: P bağla/ayır · K indir/kaldır · U boşalt/doldur", "Driving: P hitch · K lower/raise · U unload/fill")); foreach (IGrouping<bool, MachineDef> g in C.machines.GroupBy(d => d.Vehicle)) { Header(g.Key ? T("Araçlar", "Vehicles") : T("Takılan ekipman", "Implements")); foreach (MachineDef d in g) { string id = d.id; Row("Shop_" + id, d.Name + (AgroCatalog.Level(S) < d.level ? T($" · seviye {d.level}", $" · level {d.level}") : ""), (d.width > 0f ? T($"iş genişliği {d.width:0.#} m · ", $"width {d.width:0.#} m · ") : "") + (d.hopper > 0f ? T($"kapasite {d.hopper:0} · ", $"capacity {d.hopper:0} · ") : "") + (d.Vehicle ? T($"güç {d.power:0} · en çok {d.speed:0} km/s", $"power {d.power:0} · up to {d.speed:0} km/h") : T($"traktör gücü {d.power:0}+", $"tractor power {d.power:0}+")), false, null, new Act("BuyM_" + id, $"{d.price:N0} ₺", Gold, () => { if (S.machines.Count(m => AgroCatalog.Machine(m.def).Vehicle == d.Vehicle) >= (d.Vehicle ? AgroFleet.MaxVehicles : AgroFleet.MaxTools)) { Say(T("Avluda yer kalmadı", "The yard is full"), false); return; } Try(AgroFarm.BuyMachine(S, id, Now, A.Pay, out string why), why, T("Avluya teslim edildi", "Delivered to the yard")); })); } }
        }

        private void Buildings()
        {
            PreloadConstructionAdIfNeeded();
            SimSpecialRow(OurWorldIapCatalog.SimAgroMasterId);
            foreach (FarmBuildingDef d in C.buildings)
            {
                AgroBuilding b = AgroSim.Building(S, d.id); string id = d.id; int max = id == "fence" ? 1 : d.max; bool work = b != null && b.ready > Now, top = b != null && b.level >= max;
                Act action = work
                    ? new Act("SpeedUp_" + id, T("Reklam (-2 sa)", "Ad (-2h)"), Teal, () => WatchAdSpeedUp(id), !_adSpeedupInFlight)
                    : new Act("Build_" + id, top ? T("En üst", "Top") : (b == null ? T("Kur ", "Build ") : T("Büyüt ", "Extend ")) + $"{AgroFarm.BuildCost(S, d):N0} ₺", Gold, () => Try(AgroFarm.Build(S, id, Now, A.Pay, out string why), why, T($"İnşaat başladı, {d.hours:0} saat sürer", $"Work began, takes {d.hours:0} h")), !top);
                Row("Building_" + id, d.Name + (b != null ? T($" · seviye {b.level}", $" · level {b.level}") : ""), work ? T($"inşaat: {b.ready - Now:0.#} saat kaldı", $"under construction: {b.ready - Now:0.#} h left") : d.Note + (AgroCatalog.Level(S) < d.level ? T($" (çiftçilik {d.level})", $" (farming {d.level})") : ""), b != null, null, action);
            }
        }

        private void WatchAdSpeedUp(string buildingId)
        {
            if (_adSpeedupInFlight || S == null) return;
            AgroBuilding b = AgroSim.Building(S, buildingId);
            if (b == null || b.ready <= Now) { MarkDirty(); return; }

            OurWorldAdsManager ads = OurWorldAdsManager.EnsureInstance();
            if (!ads.IsEnabled)
            {
                Say(T("Ödüllü reklam şu an kapalı.", "Rewarded ads are currently disabled."), false);
                return;
            }
            if (!ads.IsInitialized)
            {
                ads.RequestConsentAndInitialize();
                Say(T("Reklam hazırlanıyor, birkaç saniye sonra tekrar dene.", "Ad is loading, try again in a moment."), false);
                return;
            }

            _adSpeedupInFlight = true;
            MarkDirty();
            bool rewarded = false;
            bool closed = false;
            bool applied = false;
            string placement = AdPlacements.RewardedAgroConstructionSpeedup + "_" + buildingId;

            void ApplySpeedupReward()
            {
                if (applied) return;
                applied = true;
                FarmBuildingDef def = AgroCatalog.Building(buildingId);
                if (AgroFarm.SpeedUpBuilding(S, buildingId, Now, AgroFarm.ConstructionAdSpeedupHours, out float rem, out bool completed, out string why))
                {
                    A?.Yard?.RefreshNow();
                    SaveManager.Instance?.Save();
                    if (completed) GameFeelAudio.PlayMilestoneFanfare(); else GameFeelAudio.PlayCoinChime();
                    AnalyticsService.LogEvent("agro_construction_speedup", ("building", buildingId), ("hours", "2"), ("completed", completed ? "1" : "0"));
                    string name = def != null ? def.Name : buildingId;
                    Say(completed
                        ? T($"{name} inşaatı 2 saat hızlandırıldı ve tamamlandı!", $"{name} sped up by 2h and completed!")
                        : T($"{name} 2 saat hızlandırıldı ({rem:0.#} saat kaldı)", $"{name} sped up by 2h ({rem:0.#} h left)"), true);
                }
                else
                {
                    Say(why, false);
                }
                MarkDirty();
            }

            ads.ShowRewarded(
                placement,
                onRewarded: _ =>
                {
                    rewarded = true;
                    if (closed && !applied)
                    {
                        _adSpeedupInFlight = false;
                        ApplySpeedupReward();
                    }
                },
                onCompleted: result =>
                {
                    closed = true;
                    _adSpeedupInFlight = false;
                    if (applied) { MarkDirty(); return; }
                    if (rewarded || result == AdShowResult.Rewarded)
                    {
                        ApplySpeedupReward();
                    }
                    else if (result == AdShowResult.DismissedWithoutReward)
                    {
                        Say(T("2 saat hızlandırmak için reklamı sonuna kadar izlemelisin!", "Watch the full ad to speed up construction by 2h!"), false);
                        MarkDirty();
                    }
                    else if (result == AdShowResult.BlockedByPacing)
                    {
                        int waitSec = Mathf.Max(1, Mathf.CeilToInt(ads.Pacing.GetRewardedCooldownRemaining(placement, Time.realtimeSinceStartupAsDouble)));
                        Say(T($"Bu bina için sonraki reklam {waitSec} sn sonra hazır.", $"Next ad for this building in {waitSec}s."), false);
                        MarkDirty();
                    }
                    else if (result == AdShowResult.NotReady)
                    {
                        ads.PreloadRewarded(AdPlacements.RewardedAgroConstructionSpeedup);
                        Say(T("Reklam yükleniyor, birkaç saniye sonra tekrar dene.", "Ad is loading, try again shortly."), false);
                        MarkDirty();
                    }
                    else
                    {
                        Say(T("Şu an reklam bulunamadı, daha sonra tekrar dene.", "Ad unavailable right now, try again later."), false);
                        MarkDirty();
                    }
                });
        }

        private void Market()
        {
            AgroStack x = S.store.Find(k => k.item == _item) ?? S.store.FirstOrDefault(k => { string t = AgroCatalog.Item(k.item)?.store; return t != "supply" && t != "seed"; }); List<AgroStack> goods = S.store.Where(k => { string t = AgroCatalog.Item(k.item)?.store; return t != "supply" && t != "seed"; }).ToList();
            if (x == null || goods.Count == 0) Paragraph(T("Satılacak ürün yok. Hasat, süt, yumurta ya da yün depoya girince burada satarsın.", "Nothing to sell yet. Harvest, milk, eggs or wool appear here once in store."));
            else
            {
                ItemDef d = AgroCatalog.Item(x.item); int at = goods.IndexOf(x); Row("SellWhat", $"{d.Name}: {x.amount:0.#}", T($"kalite {x.quality * 100:0} · piyasa {AgroSim.MarketPrice(S, x.item, Now):0.00} ₺ · doygunluk {Pct(AgroSim.Pressure(S, x.item))}", $"quality {x.quality * 100:0} · market {AgroSim.MarketPrice(S, x.item, Now):0.00} ₺ · glut {Pct(AgroSim.Pressure(S, x.item))}"), true, null, new Act("NextGood", T("Başka ürün", "Other goods"), Blue, () => { _item = goods[(at + 1) % goods.Count].item; MarkDirty(); }, goods.Count > 1)); string item = x.item;
                foreach (BuyerDef b in C.buyers.Where(b => AgroSim.Accepts(b, d))) { float half = Mathf.Max(b.minAmount, x.amount * .5f); if (b.dayLimit > 0f) half = Mathf.Min(half, b.dayLimit); half = Mathf.Min(half, x.amount); float all = b.dayLimit > 0f ? Mathf.Min(x.amount, b.dayLimit) : x.amount; float n1 = AgroSim.Offer(S, b, item, half, Now) - AgroSim.Transport(S, b, half, Now), n2 = AgroSim.Offer(S, b, item, all, Now) - AgroSim.Transport(S, b, all, Now); BuyerDef k = b; bool fits = x.quality >= b.minQuality && x.amount >= b.minAmount; Row("Buyer_" + b.id, b.Name + (fits ? "" : T($" · en az kalite {b.minQuality * 100:0}, miktar {b.minAmount:0}", $" · needs quality {b.minQuality * 100:0}, amount {b.minAmount:0}")), T($"{b.km:0} km, nakliye {AgroSim.Transport(S, b, all, Now):0} ₺ · {b.noteTr}", $"{b.km:0} km, transport {AgroSim.Transport(S, b, all, Now):0} ₺ · {b.noteEn}"), false, null, new Act("Half_" + b.id, $"{half:0.#} → {n1:0} ₺", Blue, () => SellTo(k, item, half), fits), new Act("All_" + b.id, $"{all:0.#} → {n2:0} ₺", Teal, () => SellTo(k, item, all), fits), b.x != 0f ? new Act("Drive_" + b.id, T("Yol tarifi", "Directions"), Blue, () => { PhonePanelController.Instance?.SetCustomWaypoint(new Vector3(k.x, 0f, k.z), k.Name); Say(T("Haritada işaretlendi: yükü kendin götürürsen nakliye ödemezsin", "Marked: haul it yourself and pay no transport"), true); }) : new Act("Drive_" + b.id, T("Kamyon alır", "Truck pickup"), Blue, () => { }, false)); }
            }
            Header(T("Sözleşmeler", "Contracts")); if (S.contracts.Count == 0) Paragraph(T("Yeni teklifler her gün gelir.", "New offers come every day.")); foreach (AgroContract c in S.contracts) { AgroContract k = c; ItemDef d = AgroCatalog.Item(c.item); Row("Contract_" + c.uid, $"{AgroCatalog.Buyer(c.buyer)?.Name ?? c.buyer}: {c.amount:0} {d.Name}", T($"{c.amount * c.price:0} ₺ · kalite {c.quality * 100:0}+ · {(c.until - Now) / 24f:0.0} gün · elinde {AgroSim.Have(S, c.item):0}", $"{c.amount * c.price:0} ₺ · quality {c.quality * 100:0}+ · {(c.until - Now) / 24f:0.0} days · you have {AgroSim.Have(S, c.item):0}"), c.taken, null, c.taken ? new Act("Deliver_" + c.uid, T("Teslim et", "Deliver"), Teal, () => { bool ok = AgroSim.Deliver(S, k, Now, out float net, out string why); if (ok) A.Pay(-net); Try(ok, why, T($"Teslim edildi: {net:0} ₺", $"Delivered: {net:0} ₺")); }) : new Act("Take_" + c.uid, T("Kabul et", "Accept"), Gold, () => { k.taken = true; Try(true, "", T("Kabul edildi. Gecikirsen %15 ceza var", "Accepted. A 15% penalty applies if late")); })); }
            Header(T("Piyasa", "Prices")); foreach (CropDef c in C.crops.Where(c => c.level <= AgroCatalog.Level(S) + 1).Take(10)) { float now = AgroSim.MarketPrice(S, c.item, Now), was = AgroSim.MarketPrice(S, c.item, Now - 24f), usual = AgroCatalog.Item(c.item).price; Bar("Price_" + c.item, AgroCatalog.Item(c.item).Name, Mathf.Clamp01(now / usual * .5f), $"{now:0.00} ₺ {(now > was ? "▲" : "▼")}", now >= usual ? Leaf : Gold); }
        }

        private void SellTo(BuyerDef b, string item, float amount) { bool ok = AgroSim.Sell(S, b, item, amount, Now, out float net, out string why); if (ok) { A.Pay(-net); GameFeelAudio.PlayMilestoneFanfare(); } Try(ok, why, T($"{amount:0.#} {AgroCatalog.Item(item).nameTr} satıldı: {net:0} ₺", $"Sold {amount:0.#} {AgroCatalog.Item(item).nameEn}: {net:0} ₺")); }

        private void Staff()
        {
            Paragraph(T("Çalışanlar 07:00-18:00 arası çalışır, saatlik ücret alır. Makine, yakıt ve malzeme deponda olmalı.", "Staff work 07:00-18:00 for hourly pay. Machines, fuel and supplies must be in store.")); foreach (AgroWorker w in S.workers) { AgroWorker x = w; RoleDef r = System.Array.Find(C.roles, k => k.id == w.role); Row("Worker_" + w.uid, $"{w.name} · {r.Name} · " + new string('★', w.skill), $"{w.state} · {r.wage * (.8f + .2f * w.skill):0.0} ₺/{T("saat", "h")} · " + T($"moral {Pct(w.mood)}", $"mood {Pct(w.mood)}"), true, Grade(w.mood), new Act("Train_" + w.uid, w.skill < 5 ? T($"Eğit {60 * w.skill} ₺", $"Train {60 * w.skill} ₺") : T("Usta", "Expert"), Gold, () => { if (!A.Pay(60 * x.skill)) { Say(T("Paran yetmiyor", "Not enough money"), false); return; } x.skill++; Try(true, "", T("Beceri arttı", "Skill improved")); }, w.skill < 5), new Act("Fire_" + w.uid, T("İşten çıkar", "Dismiss"), Red, () => { S.workers.Remove(x); Try(true, "", T("Ayrıldı", "Dismissed")); })); }
            Header(T("İşe al", "Hire")); foreach (RoleDef r in C.roles) { string id = r.id; Row("Role_" + id, r.Name, (En ? r.noteEn : r.noteTr) + $" · {r.wage:0} ₺/" + T("saat", "h"), false, null, new Act("Hire_" + id, T("İşe al", "Hire"), Teal, () => Try(AgroFarm.Hire(S, id, Now, A.Rnd, out string why), why, T("Yeni çalışan başladı", "A new worker started")))); }
        }
    }
}
