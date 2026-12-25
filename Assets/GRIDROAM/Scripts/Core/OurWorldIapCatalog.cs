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

        // Simulation Cosmetic & Starter Micro-IAP Product Keys (9.99 - 14.99 TL)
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

        /// <summary>Only these can be bought. Everything else in the catalog is kept for past owners and stays out of the menus.</summary>
        public static bool IsOnSale(string productId) => IsDeveloperSupport(productId) || GetGameMoney(productId) > 0;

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
            if (IsOnSale(productId)) return true;
            return productId == FarmSeedBundleId || productId == FishingLegendaryBaitId;
        }

        public static List<ProductDefinition> BuildProductDefinitions()
        {
            var list = new List<ProductDefinition>(MoneyPacks.Length + All.Length + DeveloperSupportTiers.Length + SimulationMicroIaps.Length);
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
