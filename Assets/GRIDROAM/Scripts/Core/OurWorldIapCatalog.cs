using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace OurWorld.Core
{
    public sealed class OurWorldIapProductSpec
    {
        public string ProductId;
        public ProductType Type;
        public string TitleTr;
        public string TitleEn;
        public string DescTr;
        public string DescEn;
        public string FallbackPriceTr;
        public string FallbackPriceEn;
        public Color AccentColor;
        /// <summary>In-game TL this product adds; 0 for everything that is not a money pack.</summary>
        public int GameMoney;
        /// <summary>Short simulation category tag shown on Store cards (not sent to App Store Connect).</summary>
        public string SimTagTr;
        public string SimTagEn;
        /// <summary>Detailed in-game perk summary shown inside simulation panels &amp; Store.</summary>
        public string DetailTr;
        public string DetailEn;
    }

    /// <summary>
    /// Single place for every store product ID. The same IDs go into App Store Connect and Google Play Console;
    /// docs/IAP_PRODUCTS.md is the sheet to enter them from.
    /// On sale: <see cref="MoneyPacks"/> and <see cref="DeveloperSupportTiers"/>. The older packs stay registered so
    /// past owners keep them, but they are hidden from every menu and cannot be bought (see <see cref="IsOnSale"/>).
    /// </summary>
    public static class OurWorldIapCatalog
    {
        public const string TacticalWeaponSkinsId = "com.dogusipeksac.ourworld.tactical_weapon_skins";
        public const string LuxuryGarageBoatId = "com.dogusipeksac.ourworld.luxury_garage_boat";
        public const string VipPetAccessoriesId = "com.dogusipeksac.ourworld.vip_pet_accessories";

        // Game money packs (consumable)
        public const string Money5000Id   = "com.dogusipeksac.ourworld.money_5000";
        public const string Money10000Id  = "com.dogusipeksac.ourworld.money_10000";
        public const string Money100000Id = "com.dogusipeksac.ourworld.money_100000";

        // Developer support (consumable, gives nothing in the game): 10, 50, 100, 200, 500 TL
        public const string SupportDev10Id  = "com.dogusipeksac.ourworld.support_dev_10";
        public const string SupportDev50Id  = "com.dogusipeksac.ourworld.support_dev_50";
        public const string SupportDev100Id = "com.dogusipeksac.ourworld.support_dev_100";
        public const string SupportDev200Id = "com.dogusipeksac.ourworld.support_dev_200";
        public const string SupportDev500Id = "com.dogusipeksac.ourworld.support_dev_500";

        // Simulation Special Permanent Pro Packs (Non-Consumable, real-money IAP — one per simulation!)
        public const string SimDivingScubaId  = "com.dogusipeksac.ourworld.sim_diving_scuba";
        public const string SimAgroMasterId   = "com.dogusipeksac.ourworld.sim_agro_master";
        public const string SimFishingSonarId = "com.dogusipeksac.ourworld.sim_fishing_sonar";
        public const string SimAutoProKitId   = "com.dogusipeksac.ourworld.sim_auto_prokit";
        public const string SimWashTurboId    = "com.dogusipeksac.ourworld.sim_wash_turbo";
        public const string SimValetVipId     = "com.dogusipeksac.ourworld.sim_valet_vip";
        public const string SimParkingPilotId = "com.dogusipeksac.ourworld.sim_parking_pilot";
        public const string SimSportsProId    = "com.dogusipeksac.ourworld.sim_sports_pro";
        public const string SimCarRaceNitroId = "com.dogusipeksac.ourworld.sim_carrace_nitro";
        public const string SimMotoRaceGpId   = "com.dogusipeksac.ourworld.sim_motorace_gp";

        // Premium Luxury 3D Outfits (Non-Consumable, 20–30 TL real-money IAPs)
        public const string OutfitGoldTuxedoId       = "com.dogusipeksac.ourworld.outfit_gold_tuxedo";
        public const string OutfitCyberStreetId      = "com.dogusipeksac.ourworld.outfit_cyber_street";
        public const string OutfitBosphorusCaptainId = "com.dogusipeksac.ourworld.outfit_bosphorus_captain";
        public const string OutfitGtRacerId          = "com.dogusipeksac.ourworld.outfit_gt_racer";
        public const string OutfitStreetKingId       = "com.dogusipeksac.ourworld.outfit_street_king";
        public const string OutfitObsidianBikerId    = "com.dogusipeksac.ourworld.outfit_obsidian_biker";
        public const string OutfitRoyalOttomanId     = "com.dogusipeksac.ourworld.outfit_royal_ottoman";
        public const string OutfitRivieraBossId      = "com.dogusipeksac.ourworld.outfit_riviera_boss";

        // Simulation Cosmetic & Starter Micro-IAP Product Keys (9.99 - 14.99 TL — hidden legacy)
        public const string FarmGoldenTractorId    = "com.dogusipeksac.ourworld.farm_golden_tractor";
        public const string FarmSeedBundleId       = "com.dogusipeksac.ourworld.farm_seed_bundle";
        public const string FishingCaptainRodId    = "com.dogusipeksac.ourworld.fishing_captain_rod";
        public const string FishingLegendaryBaitId = "com.dogusipeksac.ourworld.fishing_legendary_bait";
        public const string AutoGoldChromeKitId    = "com.dogusipeksac.ourworld.auto_gold_chrome_kit";
        public const string SportNeonCleatsId      = "com.dogusipeksac.ourworld.sport_neon_cleats";
        public const string ValetVipTuxedoId       = "com.dogusipeksac.ourworld.valet_vip_tuxedo";

        public static readonly OurWorldIapProductSpec[] MoneyPacks =
        {
            MoneyPack(Money5000Id, 5000, "5.000 Oyun TL", "5,000 Game TL", "Oyundaki cüzdanına 5.000 TL ekler.", "Adds 5,000 TL to your in-game wallet.", "₺25", new Color(0.24f, 0.78f, 0.96f)),
            MoneyPack(Money10000Id, 10000, "10.000 Oyun TL", "10,000 Game TL", "Oyundaki cüzdanına 10.000 TL ekler.", "Adds 10,000 TL to your in-game wallet.", "₺50", new Color(0.28f, 0.86f, 0.72f)),
            MoneyPack(Money100000Id, 100000, "100.000 Oyun TL", "100,000 Game TL", "Oyundaki cüzdanına 100.000 TL ekler.", "Adds 100,000 TL to your in-game wallet.", "₺250", new Color(0.98f, 0.76f, 0.22f)),
        };

        private static OurWorldIapProductSpec MoneyPack(string id, int money, string tr, string en, string descTr, string descEn, string price, Color accent) => new OurWorldIapProductSpec
        {
            ProductId = id, Type = ProductType.Consumable, GameMoney = money, TitleTr = tr, TitleEn = en, DescTr = descTr, DescEn = descEn,
            FallbackPriceTr = price, FallbackPriceEn = price, AccentColor = accent
        };

        public static readonly OurWorldIapProductSpec[] SimulationSpecialItems =
        {
            SimSpecial(
                SimDivingScubaId,
                "Özel Dalış Tüpü (1 Saat)", "Special 1-Hr Scuba Tank",
                "1 saat oksijen, hızlı yüzme ve +%50 ödül.", "1-hr air, faster swim & +50% dive rewards.",
                "Dalış", "Diving",
                "Su altında tam 1 saat (60:00) oksijen, vurgun koruması, +%25 yüzme & zıpkın hızı ve +%50 inci/sandık/av ödülü.",
                "1 full hour (60:00) underwater air, no bends, +25% swim & harpoon speed, and +50% treasure/catch rewards.",
                "₺50", "$1.49", new Color(0.18f, 0.80f, 0.92f)),
            SimSpecial(
                SimAgroMasterId,
                "Süper Çiftlik Paketi", "Super Farm Booster",
                "2x büyüme ve hasat, yarı sürede inşaat.", "2x crop growth & yield, half build times.",
                "Çiftlik", "Farm",
                "2x hızlı ekin büyümesi, +%50 hasat & hayvan verimi, %50 hızlı bina inşaatı, otomatik su takviyesi ve +%50 çalışan hızı.",
                "2x crop growth, +50% harvest & animal yield, half building build times, auto tank top-up & +50% staff speed.",
                "₺100", "$2.99", new Color(0.30f, 0.82f, 0.44f)),
            SimSpecial(
                SimFishingSonarId,
                "Pro Balıkçı & Sonar Set", "Pro Angler & Sonar Kit",
                "2x hızlı vuruş, güçlü misina ve +%40 satış.", "2x faster bites, strong line & +40% sales.",
                "Balıkçılık", "Fishing",
                "2x hızlı balık vuruşu, +%60 misina gücü (aşınmasız), kolay çekme, 2x çanta & buzluk kapasitesi ve +%40 balık satışı.",
                "2x faster bites, +60% no-wear line strength, easier reeling, 2x bag & cooler capacity, and +40% fish sales.",
                "₺50", "$1.49", new Color(0.24f, 0.72f, 0.96f)),
            SimSpecial(
                SimAutoProKitId,
                "Usta Tamir & OBD Pro", "Master Auto Repair Kit",
                "Tam OBD tarama, 2x hızlı tamir ve +%40 kâr.", "Max OBD scan, 2x repair speed & +40% pay.",
                "Oto Servis", "Auto Service",
                "Anında 4/4 OBD arıza tarama, 2x hızlı lift onarımı, otomatik tam tork, %50 ucuz işçilik, 2x XP ve +%40 tamirhane kârı.",
                "Instant 4/4 OBD scan, 2x faster lift repairs, auto perfect torque, 50% off labour, 2x XP & +40% workshop profit.",
                "₺100", "$2.99", new Color(0.96f, 0.56f, 0.26f)),
            SimSpecial(
                SimWashTurboId,
                "Turbo Oto Yıkama Seti", "Turbo Car Wash Suite",
                "2x yıkama gücü, sonsuz köpük ve +%40 kâr.", "2x wash power, endless foam & +40% profit.",
                "Oto Yıkama", "Car Wash",
                "2x tazyik & köpük temizliği, sıfır boya hasarı, bitmeyen şampuan/köpük/cila stoğu, 2x ekip hızı ve +%40 yıkama kârı.",
                "2x cleaning power, zero paint damage, endless soap/foam/wax supply, 2x crew speed, and +40% wash business profit.",
                "₺50", "$1.49", new Color(0.26f, 0.86f, 0.82f)),
            SimSpecial(
                SimValetVipId,
                "VIP Vale Master Paketi", "VIP Valet Master Kit",
                "Çizik kalkanı, çok VIP araç ve +%50 bahşiş.", "Scratch shield, VIP cars & +50% valet tips.",
                "AVM Vale", "Mall Valet",
                "Çizik & hasar cezası kalkanı, otomatik VIP sensör/telsiz/kırmızı halı, sık lüks araç gelişi, +%50 bahşiş ve 2x Vale XP.",
                "Zero scratch penalty shield, instant sensor/radio/red carpet, frequent luxury cars, +50% tips & 2x Valet XP.",
                "₺50", "$1.49", new Color(0.68f, 0.54f, 0.98f)),
            SimSpecial(
                SimParkingPilotId,
                "Akıllı Park Pilotu Pro", "Smart Park Pilot Pro",
                "Ücretsiz otopark, 360 kamera ve +%50 ödül.", "Free parking, 360 cam & +50% exam rewards.",
                "Park Sınavı", "Parking",
                "Tüm otoparklar ve vale ücretsiz, ceza yok, tüm sensör/360° kamera açık, asistanla tam XP ve +%50 sınav ödülü.",
                "Free city parking & valet, no tickets, all sensors & 360° cam on, full XP with park assist & +50% exam rewards.",
                "₺50", "$1.49", new Color(0.32f, 0.78f, 0.98f)),
            SimSpecial(
                SimSportsProId,
                "Şampiyon Sporcu Paketi", "Pro Athlete Booster",
                "+%20 hız/güç, geniş şut alanı ve +%50 ödül.", "+20% speed/power, wide aim & +50% prizes.",
                "Spor", "Sports",
                "Tüm 5 sporda +%20 hız & şut gücü, geniş altın isabet, 2x enerji yenilenmesi, %50 ucuz antrenman ve +%50 maç ödülü.",
                "+20% speed & power in all 5 sports, wider sweet-spot, 2x stamina regen, 50% off training & +50% match prizes.",
                "₺50", "$1.49", new Color(0.34f, 0.84f, 0.52f)),
            SimSpecial(
                SimCarRaceNitroId,
                "GT Pist Nitro & Turbo", "GT Track Nitro & Aero",
                "Bedava giriş, 2x nitro dolumu ve +%50 ödül.", "Free entry, 2x nitro charge & +50% prizes.",
                "Araba Yarışı", "Car Circuit",
                "GT liglerine ücretsiz katılım, yarışa %100 dolu nitroyla başla, 2x hızlı dolum, +%35 güçlü nitro ve +%50 podyum ödülü.",
                "Free GT league entry, start with 100% nitro, 2x charge rate, +35% stronger boost & +50% podium cash prizes.",
                "₺50", "$1.49", new Color(0.98f, 0.74f, 0.20f)),
            SimSpecial(
                SimMotoRaceGpId,
                "MotoGP Süper Yarış Kiti", "MotoGP Pro Race Kit",
                "Bedava giriş, 2x aero nitro ve +%50 ödül.", "Free entry, 2x aero boost & +50% prizes.",
                "Motor Yarışı", "Moto Circuit",
                "MotoGP liglerine ücretsiz katılım, %100 dolu aero nitroyla başla, 2x dolum, +%35 güçlü boost ve +%50 podyum ödülü.",
                "Free MotoGP entry, start with 100% aero boost, 2x charge rate, +35% stronger boost & +50% podium prizes.",
                "₺50", "$1.49", new Color(0.98f, 0.40f, 0.34f)),
        };

        private static OurWorldIapProductSpec SimSpecial(
            string id, string tr, string en, string descTr, string descEn,
            string tagTr, string tagEn, string detailTr, string detailEn,
            string priceTr, string priceEn, Color accent) => new OurWorldIapProductSpec
        {
            ProductId = id, Type = ProductType.NonConsumable,
            TitleTr = tr, TitleEn = en, DescTr = descTr, DescEn = descEn,
            SimTagTr = tagTr, SimTagEn = tagEn, DetailTr = detailTr, DetailEn = detailEn,
            FallbackPriceTr = priceTr, FallbackPriceEn = priceEn, AccentColor = accent
        };

        public static readonly OurWorldIapProductSpec[] PremiumOutfits =
        {
            SimSpecial(
                OutfitGoldTuxedoId,
                "Altın VIP Smokin", "Gold VIP Tuxedo",
                "Siyah-altın smokin, papyon ve altın saat.", "Black-gold tux, bow tie & luxury gold watch.",
                "Lüks Gala", "VIP Gala",
                "Özel kesim siyah-altın smokin, saten papyon, altın gül broş, pilot gözlük ve altın kronograf saat.",
                "Tailored black-gold tuxedo, satin bow tie, gold lapel rose, gold aviators & luxury chronograph watch.",
                "₺25", "$0.99", new Color(0.98f, 0.78f, 0.24f)),
            SimSpecial(
                OutfitCyberStreetId,
                "Gece Siber Ceket", "Cyber Night Jacket",
                "Işıklı neon yaka, siber vizör ve zırh stil.", "Glowing neon collar, cyber visor & tech gear.",
                "Gece Stili", "Cyber Tech",
                "Gece parlayan neon devre işlemeli techwear ceket, yüksek karbon yaka, ayna siber vizör ve holo-saat.",
                "Night-glowing neon circuit techwear jacket, high carbon collar, mirror cyber visor & holo-watch.",
                "₺30", "$0.99", new Color(0.16f, 0.90f, 0.98f)),
            SimSpecial(
                OutfitBosphorusCaptainId,
                "Boğaz Yat Kaptanı", "Yacht Captain Set",
                "Beyaz üniforma, altın apolet ve kaptan şapka.", "White uniform, gold epaulets & captain cap.",
                "Denizci", "Yacht VIP",
                "Kruvaze beyaz yat kaptanı üniforması, 4 şeritli altın omuz apoletleri, kaptan şapkası ve altın gözlük.",
                "Double-breasted white yacht captain uniform, 4-bar gold epaulets, peaked captain cap & gold aviators.",
                "₺20", "$0.79", new Color(0.24f, 0.68f, 0.98f)),
            SimSpecial(
                OutfitGtRacerId,
                "GT Şampiyon Tulumu", "GT Champion Suit",
                "Kırmızı-karbon yarış tulumu ve aero kask.", "Crimson-carbon race suit & tinted helmet.",
                "Motorsport", "GT Racing",
                "İtalyan kırmızı-karbon GT yarış tulumu, aynalı vizörlü tam kapalı yarış kaskı, karbon HANS yaka ve kronograf.",
                "Italian crimson-carbon GT race suit, full-face mirror-visor racing helmet, carbon HANS collar & chrono.",
                "₺25", "$0.99", new Color(0.96f, 0.28f, 0.30f)),
            SimSpecial(
                OutfitStreetKingId,
                "Sokak Kralı & Zincir", "Street King & Chain",
                "Altın küba zincir, lüks şapka ve sokak stil.", "Cuban gold chain, designer cap & hype style.",
                "Sokak Lüksü", "Street Luxe",
                "Ağır 3D altın Küba zincir & taç madalyon, monogram siyah sokak kombini, altın detaylı şapka ve buzlu saat.",
                "Heavy 3D Cuban-link gold chain & crown medallion, monogram streetwear, gold snapback & iced watch.",
                "₺25", "$0.99", new Color(0.98f, 0.72f, 0.18f)),
            SimSpecial(
                OutfitObsidianBikerId,
                "Siyah Deri Motorcu", "Obsidian Biker Set",
                "Deri ceket, krom gözlük ve motorcu stili.", "Black leather jacket, shades & biker style.",
                "Motorcu", "Biker Pro",
                "Kapitone omuzlu siyah deri motorcu ceketi, krom fermuar & zımbalı yakalar, gümüş zincir ve krom gözlük.",
                "Quilted black leather biker jacket, chrome zips & studded lapels, silver chain & chrome aviators.",
                "₺20", "$0.79", new Color(0.76f, 0.80f, 0.88f)),
            SimSpecial(
                OutfitRoyalOttomanId,
                "Sultan Kadife Kaftan", "Royal Velvet Coat",
                "Zümrüt-altın kadife ceket ve kraliyet tacı.", "Emerald-gold velvet coat & sovereign crown.",
                "Kraliyet", "Royal VIP",
                "Zümrüt ve bordo kadife altın işlemeli kaftan ceket, omuz pelerini, zümrüt broş ve mücevherli altın taç.",
                "Emerald & burgundy velvet gold-brocade coat, royal shoulder mantle, emerald brooch & jeweled gold crown.",
                "₺30", "$0.99", new Color(0.18f, 0.84f, 0.56f)),
            SimSpecial(
                OutfitRivieraBossId,
                "Riviera Beyaz Blazer", "Riviera White Suit",
                "Krem-altın yazlık blazer, gözlük ve saat.", "Cream-gold luxury blazer, shades & watch.",
                "Riviera", "Riviera Chic",
                "Krem keten İtalyan yazlık blazer, lacivert ipek polo, pembe altın zincir, bağa gözlük ve zarif saat.",
                "Ivory Italian linen summer blazer, navy silk polo, rose-gold chain, tortoiseshell shades & dress watch.",
                "₺20", "$0.79", new Color(0.96f, 0.78f, 0.54f)),
        };

        public static bool IsSimulationSpecial(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return false;
            for (int i = 0; i < SimulationSpecialItems.Length; i++)
                if (SimulationSpecialItems[i].ProductId == productId) return true;
            return false;
        }

        public static bool IsPremiumOutfit(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return false;
            for (int i = 0; i < PremiumOutfits.Length; i++)
                if (PremiumOutfits[i].ProductId == productId) return true;
            return false;
        }

        /// <summary>Only these can be bought. Everything else in the catalog is kept for past owners and stays out of the menus.</summary>
        public static bool IsOnSale(string productId) => IsSimulationSpecial(productId) || IsPremiumOutfit(productId) || IsDeveloperSupport(productId) || GetGameMoney(productId) > 0;

        public static int GetGameMoney(string productId)
        {
            foreach (OurWorldIapProductSpec pack in MoneyPacks)
                if (pack.ProductId == productId) return pack.GameMoney;
            return 0;
        }

        public static readonly OurWorldIapProductSpec[] All =
        {
            new OurWorldIapProductSpec
            {
                ProductId = TacticalWeaponSkinsId,
                Type = ProductType.NonConsumable,
                TitleTr = "4v4 Özel Silah Skinleri",
                TitleEn = "4v4 Tactical Weapon Skins",
                DescTr = "4v4 Taktik Arena'da tüm silahlar için 4 kalıcı lüks kaplama açar: Altın İmparator, Gece Neon, Çamtepe Karbon ve Sultan Kırmızı (FPS + 3. Şahıs).",
                DescEn = "Unlocks 4 permanent luxury weapon finishes across all 4v4 Tactical Arena guns: Gold Sovereign, Cyber Neon, Carbon Emerald & Crimson Dragon (FPS + TPS).",
                FallbackPriceTr = "₺199,99",
                FallbackPriceEn = "$2.99",
                AccentColor = new Color(1.00f, 0.78f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = LuxuryGarageBoatId,
                Type = ProductType.NonConsumable,
                TitleTr = "Lüks Garaj & Yat Paketi",
                TitleEn = "Luxury Garage & Yacht Pack",
                DescTr = "Aracın için 3 ayna parlaklığında VIP boya (Altın Krom, Gece Moru, Zümrüt) + Neon Alt Aydınlatma + Zümrüt Göleti'nde ücretsiz Altın Yat (%15 hızlı).",
                DescEn = "Unlocks 3 mirror-gloss VIP car finishes (Gold Chrome, Midnight Pearl, Emerald Gloss) + Neon Underglow + Free Golden Yacht (+15% speed) on Emerald Lake.",
                FallbackPriceTr = "₺299,99",
                FallbackPriceEn = "$4.99",
                AccentColor = new Color(0.22f, 0.88f, 0.94f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = VipPetAccessoriesId,
                Type = ProductType.NonConsumable,
                TitleTr = "VIP Evcil Hayvan Aksesuarları",
                TitleEn = "VIP Pet Accessories Pack",
                DescTr = "Köpeğin/kedin için 3B Altın Taç, Altın Tasma & Yakut Papyon, No:48 bahçesinde Altın Çatılı Kraliyet Kulübesi ve Parlayan Altın Oyun Topu açar.",
                DescEn = "Unlocks a 3D Golden Crown, Gold Collar & Ruby Bowtie for your adopted dog/cat, Royal Gold-Roofed Pet House at No:48, and Glowing Golden Fetch Ball.",
                FallbackPriceTr = "₺119,99",
                FallbackPriceEn = "$1.99",
                AccentColor = new Color(0.96f, 0.42f, 0.58f)
            }
        };

        public static readonly OurWorldIapProductSpec[] DeveloperSupportTiers =
        {
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev10Id,
                Type = ProductType.Consumable,
                TitleTr = "Çay Ismarla",
                TitleEn = "Buy Me a Tea",
                DescTr = "Geliştiriciye küçük bir destek.",
                DescEn = "A small thank-you to the developer.",
                FallbackPriceTr = "₺10",
                FallbackPriceEn = "$0.49",
                AccentColor = new Color(0.28f, 0.86f, 0.72f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev50Id,
                Type = ProductType.Consumable,
                TitleTr = "Kahve Ismarla",
                TitleEn = "Buy Me a Coffee",
                DescTr = "Geliştiriciye bir kahve desteği.",
                DescEn = "A coffee for the developer.",
                FallbackPriceTr = "₺50",
                FallbackPriceEn = "$1.49",
                AccentColor = new Color(0.24f, 0.78f, 0.96f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev100Id,
                Type = ProductType.Consumable,
                TitleTr = "Güzel Destek",
                TitleEn = "Kind Support",
                DescTr = "Yeni güncellemelere destek.",
                DescEn = "Helps make new updates.",
                FallbackPriceTr = "₺100",
                FallbackPriceEn = "$2.99",
                AccentColor = new Color(0.98f, 0.76f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev200Id,
                Type = ProductType.Consumable,
                TitleTr = "Büyük Destek",
                TitleEn = "Big Support",
                DescTr = "Yeni güncellemelere büyük destek.",
                DescEn = "Big help for new updates.",
                FallbackPriceTr = "₺200",
                FallbackPriceEn = "$5.99",
                AccentColor = new Color(0.98f, 0.52f, 0.24f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev500Id,
                Type = ProductType.Consumable,
                TitleTr = "Efsane Destek",
                TitleEn = "Legendary Support",
                DescTr = "Geliştiriciye efsane destek.",
                DescEn = "Legendary help for the developer.",
                FallbackPriceTr = "₺500",
                FallbackPriceEn = "$14.99",
                AccentColor = new Color(0.96f, 0.34f, 0.56f)
            }
        };

        public static bool IsDeveloperSupport(string productId)
        {
            return productId == SupportDev10Id ||
                   productId == SupportDev50Id ||
                   productId == SupportDev100Id ||
                   productId == SupportDev200Id ||
                   productId == SupportDev500Id;
        }

        public static int GetDeveloperSupportTlAmount(string productId)
        {
            return productId switch
            {
                SupportDev10Id => 10,
                SupportDev50Id => 50,
                SupportDev100Id => 100,
                SupportDev200Id => 200,
                SupportDev500Id => 500,
                _ => 0
            };
        }

        public static readonly OurWorldIapProductSpec[] SimulationMicroIaps =
        {
            new OurWorldIapProductSpec
            {
                ProductId = FarmGoldenTractorId,
                Type = ProductType.NonConsumable,
                TitleTr = "Altın Çiftlik Prestij Görünümü",
                TitleEn = "Golden Farm Prestige Look",
                DescTr = "Aydos Çiftliği'ndeki traktörlerini ve makinelerini altın rengine boyar (sadece kozmetik).",
                DescEn = "Paints your tractors and machines at Aydos Farm gold (cosmetic only).",
                FallbackPriceTr = "₺14,99",
                FallbackPriceEn = "$0.49",
                AccentColor = new Color(0.99f, 0.80f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = FarmSeedBundleId,
                Type = ProductType.Consumable,
                TitleTr = "Egzotik Çiftlik Paketi",
                TitleEn = "Exotic Farm Starter Pack",
                DescTr = "Anında +6 Organik Gübre, +6 Hayvan Yemi ve +500 ₺ çiftlik sermayesi verir.",
                DescEn = "Instantly grants +6 Organic Fertilizer, +6 Animal Feed & +500 ₺ farm cash.",
                FallbackPriceTr = "₺9,99",
                FallbackPriceEn = "$0.29",
                AccentColor = new Color(0.24f, 0.84f, 0.48f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = FishingCaptainRodId,
                Type = ProductType.NonConsumable,
                TitleTr = "Altın Kaptan Oltası & Neon Zıpkın",
                TitleEn = "Golden Captain Rod & Neon Harpoon",
                DescTr = "Parlayan altın olta & neon turkuaz sualtı zıpkın görünümü açar (kozmetik prestij).",
                DescEn = "Unlocks gleaming Golden Rod & Neon Turquoise Harpoon visuals (cosmetic prestige).",
                FallbackPriceTr = "₺14,99",
                FallbackPriceEn = "$0.49",
                AccentColor = new Color(0.20f, 0.84f, 0.96f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = FishingLegendaryBaitId,
                Type = ProductType.Consumable,
                TitleTr = "Efsanevi Yem Sandığı",
                TitleEn = "Legendary Bait Chest",
                DescTr = "Anında +10 Karides ve +10 Canlı Zargana nadir yem verir.",
                DescEn = "Instantly grants +10 Shrimp & +10 Live Garfish rare baits.",
                FallbackPriceTr = "₺9,99",
                FallbackPriceEn = "$0.29",
                AccentColor = new Color(0.96f, 0.62f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = AutoGoldChromeKitId,
                Type = ProductType.NonConsumable,
                TitleTr = "Altın Krom & Gökkuşağı Köpük",
                TitleEn = "Gold Chrome & Rainbow Foam Kit",
                DescTr = "Oto Servis'te özel Altın Krom kaplama & Gökkuşağı Köpük yıkama efektini açar (kozmetik).",
                DescEn = "Unlocks Gold Chrome finish & Rainbow Foam car wash visuals in your Auto Service (cosmetic).",
                FallbackPriceTr = "₺14,99",
                FallbackPriceEn = "$0.49",
                AccentColor = new Color(0.96f, 0.54f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SportNeonCleatsId,
                Type = ProductType.NonConsumable,
                TitleTr = "Neon Altın Krampon (Kozmetik)",
                TitleEn = "Neon Gold Cleats (Cosmetic)",
                DescTr = "Futbol ve spor sahalarında dikkat çekici Neon Altın krampon & yıldız izi (ek güç kazandırmaz, sadece görünüş!).",
                DescEn = "Eye-catching Neon Gold cleats & star trail on sports pitches (purely cosmetic, zero pay-to-win!).",
                FallbackPriceTr = "₺9,99",
                FallbackPriceEn = "$0.29",
                AccentColor = new Color(0.98f, 0.86f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = ValetVipTuxedoId,
                Type = ProductType.NonConsumable,
                TitleTr = "VIP Altın Vale Smokin (Kozmetik)",
                TitleEn = "VIP Gold Valet Tuxedo (Cosmetic)",
                DescTr = "Vale vardiyasında dikkat çekici VIP Altın Smokin & Altın Anahtarlık görünümü (sadece görünüş, ek güç vermez!).",
                DescEn = "Stylish VIP Gold Valet Tuxedo & Gold Keychain flair during valet shifts (purely cosmetic!).",
                FallbackPriceTr = "₺9,99",
                FallbackPriceEn = "$0.29",
                AccentColor = new Color(0.98f, 0.78f, 0.24f)
            }
        };

        public static bool IsConsumableProduct(string productId)
        {
            OurWorldIapProductSpec spec = Find(productId);
            return spec != null && spec.Type == ProductType.Consumable;
        }

        public static List<ProductDefinition> BuildProductDefinitions()
        {
            var list = new List<ProductDefinition>(SimulationSpecialItems.Length + PremiumOutfits.Length + MoneyPacks.Length + All.Length + DeveloperSupportTiers.Length + SimulationMicroIaps.Length);
            for (int i = 0; i < SimulationSpecialItems.Length; i++)
            {
                list.Add(new ProductDefinition(SimulationSpecialItems[i].ProductId, SimulationSpecialItems[i].Type));
            }
            for (int i = 0; i < PremiumOutfits.Length; i++)
            {
                list.Add(new ProductDefinition(PremiumOutfits[i].ProductId, PremiumOutfits[i].Type));
            }
            for (int i = 0; i < MoneyPacks.Length; i++)
            {
                list.Add(new ProductDefinition(MoneyPacks[i].ProductId, MoneyPacks[i].Type));
            }
            for (int i = 0; i < All.Length; i++)
            {
                list.Add(new ProductDefinition(All[i].ProductId, All[i].Type));
            }
            for (int i = 0; i < DeveloperSupportTiers.Length; i++)
            {
                list.Add(new ProductDefinition(DeveloperSupportTiers[i].ProductId, DeveloperSupportTiers[i].Type));
            }
            for (int i = 0; i < SimulationMicroIaps.Length; i++)
            {
                list.Add(new ProductDefinition(SimulationMicroIaps[i].ProductId, SimulationMicroIaps[i].Type));
            }
            return list;
        }

        public static OurWorldIapProductSpec Find(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return null;
            for (int i = 0; i < SimulationSpecialItems.Length; i++)
            {
                if (SimulationSpecialItems[i].ProductId == productId) return SimulationSpecialItems[i];
            }
            for (int i = 0; i < PremiumOutfits.Length; i++)
            {
                if (PremiumOutfits[i].ProductId == productId) return PremiumOutfits[i];
            }
            for (int i = 0; i < MoneyPacks.Length; i++)
            {
                if (MoneyPacks[i].ProductId == productId) return MoneyPacks[i];
            }
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].ProductId == productId) return All[i];
            }
            for (int i = 0; i < DeveloperSupportTiers.Length; i++)
            {
                if (DeveloperSupportTiers[i].ProductId == productId) return DeveloperSupportTiers[i];
            }
            for (int i = 0; i < SimulationMicroIaps.Length; i++)
            {
                if (SimulationMicroIaps[i].ProductId == productId) return SimulationMicroIaps[i];
            }
            return null;
        }
    }
}
