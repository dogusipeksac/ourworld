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

        public static readonly OurWorldIapProductSpec[] All =
        {
            new OurWorldIapProductSpec
            {
                ProductId = TacticalWeaponSkinsId,
                Type = ProductType.NonConsumable,
                TitleTr = "4v4 Özel Silah Skinleri",
                TitleEn = "4v4 Tactical Weapon Skins",
                DescTr = "4v4 Taktik Arena'da tüm silahlar için 4 kalıcı lüks kaplama açar: Altın İmparator, Gece Neon, Aydos Karbon ve Sultan Kırmızı (FPS + 3. Şahıs).",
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
                DescTr = "Aracın için 3 ayna parlaklığında VIP boya (Altın Krom, Gece Moru, Zümrüt) + Neon Alt Aydınlatma + Sultanbeyli Göleti'nde ücretsiz Altın Yat (%15 hızlı).",
                DescEn = "Unlocks 3 mirror-gloss VIP car finishes (Gold Chrome, Midnight Pearl, Emerald Gloss) + Neon Underglow + Free Golden Yacht (+15% speed) on Sultanbeyli Lake.",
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

        public static List<ProductDefinition> BuildProductDefinitions()
        {
            var list = new List<ProductDefinition>(All.Length);
            for (int i = 0; i < All.Length; i++)
            {
                list.Add(new ProductDefinition(All[i].ProductId, All[i].Type));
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
            return null;
        }
    }
}
