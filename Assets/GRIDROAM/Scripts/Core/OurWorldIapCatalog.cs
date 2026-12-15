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
    }

    /// <summary>
    /// Single authoritative catalog of Our World Non-Consumable Cosmetic &amp; Luxury IAP packs.
    /// Store IDs match App Store Connect (com.dogusipeksac.ourworld) and Google Play Console.
    /// </summary>
    public static class OurWorldIapCatalog
    {
        public const string TacticalWeaponSkinsId = "com.dogusipeksac.ourworld.tactical_weapon_skins";
        public const string LuxuryGarageBoatId = "com.dogusipeksac.ourworld.luxury_garage_boat";
        public const string VipPetAccessoriesId = "com.dogusipeksac.ourworld.vip_pet_accessories";

        // Optional Consumable Developer Support / Tip Jar Tiers (10, 50, 100, 200, 500 TL)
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
                TitleTr = "Çay Ismarla (10 ₺)",
                TitleEn = "Buy a Tea (₺10)",
                DescTr = "Geliştiriciye 10 ₺ gönüllü destek.",
                DescEn = "Optional ₺10 developer support tip.",
                FallbackPriceTr = "₺10",
                FallbackPriceEn = "$0.49",
                AccentColor = new Color(0.28f, 0.86f, 0.72f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev50Id,
                Type = ProductType.Consumable,
                TitleTr = "Kahve Ismarla (50 ₺)",
                TitleEn = "Buy a Coffee (₺50)",
                DescTr = "Geliştiriciye 50 ₺ gönüllü destek.",
                DescEn = "Optional ₺50 developer support tip.",
                FallbackPriceTr = "₺50",
                FallbackPriceEn = "$1.49",
                AccentColor = new Color(0.24f, 0.78f, 0.96f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev100Id,
                Type = ProductType.Consumable,
                TitleTr = "Geliştiriciye Destek (100 ₺)",
                TitleEn = "Support Dev (₺100)",
                DescTr = "Geliştiriciye 100 ₺ gönüllü destek.",
                DescEn = "Optional ₺100 developer support tip.",
                FallbackPriceTr = "₺100",
                FallbackPriceEn = "$2.99",
                AccentColor = new Color(0.98f, 0.76f, 0.22f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev200Id,
                Type = ProductType.Consumable,
                TitleTr = "Büyük Destek (200 ₺)",
                TitleEn = "Big Support (₺200)",
                DescTr = "Geliştiriciye 200 ₺ gönüllü destek.",
                DescEn = "Optional ₺200 developer support tip.",
                FallbackPriceTr = "₺200",
                FallbackPriceEn = "$5.99",
                AccentColor = new Color(0.98f, 0.52f, 0.24f)
            },
            new OurWorldIapProductSpec
            {
                ProductId = SupportDev500Id,
                Type = ProductType.Consumable,
                TitleTr = "Efsane Destekçi (500 ₺)",
                TitleEn = "Legendary Tip (₺500)",
                DescTr = "Geliştiriciye 500 ₺ gönüllü destek.",
                DescEn = "Optional ₺500 developer support tip.",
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
                DescTr = "Çiftliğinde parlayan Altın Çiftlik teması & hasat ışıltısı açar (sadece kozmetik).",
                DescEn = "Unlocks gleaming Golden Farm visuals & golden harvest sparkles (cosmetic only).",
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
            if (IsDeveloperSupport(productId)) return true;
            return productId == FarmSeedBundleId || productId == FishingLegendaryBaitId;
        }

        public static List<ProductDefinition> BuildProductDefinitions()
        {
            var list = new List<ProductDefinition>(All.Length + DeveloperSupportTiers.Length + SimulationMicroIaps.Length);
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
