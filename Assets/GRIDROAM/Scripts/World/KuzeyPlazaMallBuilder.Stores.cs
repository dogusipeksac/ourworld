using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public sealed partial class KuzeyPlazaMallBuilder
    {
        // =====================================================================
        // FLOOR 0 — GROUND ATRIUM + 5M ATLAS MARKET + STARBEAN + KAHVE DİYARI + GRATIS + OPTİK + ECZANE
        // =====================================================================
        private void BuildFloor0_GroundAtriumAndStores(Transform interior)
        {
            Transform f0 = new GameObject("Floor0_GroundAtriumAndStores").transform;
            f0.SetParent(interior, false);

            // Central Illuminated Marble Fountain
            Vector3 fPos = new Vector3(0f, 0f, -1.2f);
            Bare(Cylinder("FountainBasin", f0, fPos + new Vector3(0f, 0.32f, 0f), new Vector3(4.4f, 0.32f, 4.4f), _facadeStone, col: true, shadows: false));
            Kit("Mall_Fountain", f0, fPos);
            GameObject spinner = new GameObject("FountainSpinner");
            spinner.transform.SetParent(f0, false);
            spinner.transform.localPosition = fPos + new Vector3(0f, 0.65f, 0f);
            _fountainSpinner = spinner.transform;
            Kit("Mall_FountainJet", spinner.transform, new Vector3(0f, -0.65f, 0f));

            // South-West Info Desk (clear of South Main Entrance x:-3.8..+3.8)
            // Lobby side of the closed entrance facade.
            foreach (float side in new[] { -10.2f, 10.2f })
                Kit("Mall_BackWall", f0, new Vector3(side, 0.08f, -HalfD + 0.26f), 0f, side < 0f ? _tealAccent : _brandRose, new Vector3(13.5f / 11f, 1f, 1f));

            GameObject info = Box("InfoDesk", f0, new Vector3(-7.0f, 0.55f, -13.0f), new Vector3(3.6f, 1.1f, 1.35f), _darkFrame, col: true);
            Skin(info, "Mall_InfoDesk");
            CreateSignText("AVM DANIŞMA", f0, new Vector3(-7.0f, 2.35f, -13.12f), Quaternion.Euler(0f, 180f, 0f), 0.062f, Color.white);
            CreateSignText("AVM DANIŞMA", f0, new Vector3(-7.0f, 2.35f, -13.27f), Quaternion.identity, 0.062f, Color.white);
            InteractableTrigger infoTrig = info.AddComponent<InteractableTrigger>();
            infoTrig.Configure(InteractableKind.InspectObject, "mall_info_desk", "ui.btn.interact", 3.0f);
            infoTrig.SetCustomPrompt("AVM Kat Rehberi & Danışma", "Kuzey Plaza Mall Floor Guide & Info");
            SpawnMallNpc(f0, new Vector3(-7.0f, 0.05f, -14.1f), 0f, "Danışma · Selin", "Kuzey Plaza AVM Danışma", "Kuzey Plaza Mall Info",
                new Color(0.12f, 0.56f, 0.62f),
                new[] { "Kuzey Plaza AVM'ye hoş geldin! 0'da Kuzey Market ve Çekirdek Kahve, 1'de Moda Kıyısı ve Devre Teknoloji, 2'de Yemek Katı, 3'te Kuzey Perde Sinema var!" });

            // South-East Working ATM + Mado & Waffle Stop Kiosk
            GameObject atm = Box("Mall_ATM", f0, new Vector3(9.0f, 1.05f, -14.8f), new Vector3(1.1f, 2.1f, 0.75f), _tealAccent, col: true);
            Skin(atm, "Prop_ATM");
            CreateSignText("KUZEY ATM", f0, new Vector3(9.0f, 2.48f, -14.4f), Quaternion.Euler(0f, 180f, 0f), 0.062f, new Color(0.75f, 1f, 0.96f));
            atm.AddComponent<InteractableTrigger>().Configure(InteractableKind.AtmTerminal, "mall_atm_01", "ui.btn.use_atm", 2.8f);

            GameObject waffle = Box("MadoWaffleKiosk", f0, new Vector3(6.2f, 0.54f, -12.6f), new Vector3(2.8f, 1.08f, 1.25f), _brandRose, col: true);
            Skin(waffle, "Mall_FoodKiosk", 0f, _brandRose, new Vector3(1f, 1.10f, 1f)); // worktop at 1.19 m
            CreateSignText("DONDURMA & WAFFLE", f0, new Vector3(6.2f, 2.585f, -12.57f), Quaternion.Euler(0f, 180f, 0f), 0.056f, Color.white);
            SpawnMallPhysicalItem(f0, "Maraş Dondurma", "Maraş Ice Cream", 24, ShopItemEffect.Energy, 30f, ConsumeAnimKind.EatIceCream, ShopPropVisual.IceCreamCone,
                new Vector3(5.52f, 1.19f, -12.35f), requiresCheckout: false, storeName: "Dondurma & Waffle");
            SpawnMallPhysicalItem(f0, "Çilekli Waffle", "Strawberry Waffle", 38, ShopItemEffect.Energy, 46f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(6.88f, 1.19f, -12.35f), requiresCheckout: false, storeName: "Dondurma & Waffle", repXp: 6);

            // 1. WEST-NORTH: 5M ATLAS MARKET (Walk-in Physical Hypermarket with EAS Door Gate!)
            Transform market = BuildWalkInStore(
                f0, "Store_5M_AtlasMarket", new Vector3(-13.4f, 0f, 6.1f), 90f, 11.0f, 6.4f,
                _brandOrange, _marbleFloor, "KUZEY MARKET", "mall_shop_5m_market",
                null, null,
                "Kasiyer Mert", new Color(0.92f, 0.46f, 0.12f),
                new[] { "Kuzey Market'te reyonlardan ürünlerini eline alıp kasaya getir komşu!", "Dikkat et, ödemeden kapıdan çıkarsan alarm çalar!" },
                isPhysicalCheckoutStore: true);
            // Grocery aisles + waist-high stocked display counters inside 5M Atlas Market
            for (int a = -1; a <= 1; a += 2)
            {
                Skin(Box($"GroceryAisle_{a}", market, new Vector3(a * 3.55f, 0.95f, 0.2f), new Vector3(0.95f, 1.9f, 3.2f), _storeWallLight, col: true, shadows: false), "Mall_Gondola", 0f, a < 0 ? _brandGreen : _brandOrange);
                Skin(Box($"MarketDisplay_{a}", market, new Vector3(a * 2.45f, 0.45f, 0.2f), new Vector3(0.78f, 0.90f, 3.0f), _woodWarm, col: true, shadows: false), "Mall_Stand");
            }
            Skin(Box("CoolerWall", market, new Vector3(0f, 1.25f, -2.95f), new Vector3(8.8f, 2.5f, 0.4f), _glassCurtain, col: true, shadows: false), "Mall_Cooler", 0f, _brandOrange);
            // Left produce & grocery aisle (requiresCheckout: true — packs into Backpack at checkout!)
            SpawnMallPhysicalItem(market, "Meyve Çantası", "Fruit Bag", 30, ShopItemEffect.Energy, 40f, ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit,
                new Vector3(-2.45f, 0.91f, 1.15f), requiresCheckout: true, storeName: "Kuzey Market", repXp: 8);
            SpawnMallPhysicalItem(market, "Bostan Tohum Paketi", "Farm Seed Pack", 45, ShopItemEffect.SeedPack, 0f, ConsumeAnimKind.None, ShopPropVisual.FreshFruit,
                new Vector3(-2.45f, 0.91f, 0.20f), requiresCheckout: true, storeName: "Kuzey Market", repXp: 10);
            SpawnMallPhysicalItem(market, "Piknik Kumanyası", "Family Picnic Box", 55, ShopItemEffect.Energy, 65f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3(-2.45f, 0.91f, -0.75f), requiresCheckout: true, storeName: "Kuzey Market", repXp: 12);
            // Right drinks & bakery aisle (requiresCheckout: true)
            SpawnMallPhysicalItem(market, "Soğuk Maden Suyu", "Sparkling Water", 10, ShopItemEffect.Energy, 16f, ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle,
                new Vector3( 2.45f, 0.91f, 1.15f), requiresCheckout: true, storeName: "Kuzey Market");
            SpawnMallPhysicalItem(market, "Enerji İçeceği", "Energy Drink", 26, ShopItemEffect.Energy, 48f, ConsumeAnimKind.DrinkWater, ShopPropVisual.EnergyDrink,
                new Vector3( 2.45f, 0.91f, 0.20f), requiresCheckout: true, storeName: "Kuzey Market");
            SpawnMallPhysicalItem(market, "Taze Somun Ekmek", "Fresh Bread Loaf", 12, ShopItemEffect.Energy, 24f, ConsumeAnimKind.EatFood, ShopPropVisual.BreadLoaf,
                new Vector3( 2.45f, 0.91f, -0.75f), requiresCheckout: true, storeName: "Kuzey Market");

            // 2. WEST-SOUTH: STARBEAN COFFEE (Walk-in Coffee House with direct 3D counter drinks & bakery!)
            Transform starbean = BuildWalkInStore(
                f0, "Store_StarBeanCoffee", new Vector3(-13.4f, 0f, -6.1f), 90f, 11.0f, 6.4f,
                _brandGreen, _woodWarm, "ÇEKİRDEK KAHVE", "mall_shop_starbean",
                null, null,
                "Barista Ece", new Color(0.06f, 0.42f, 0.26f),
                new[] { "Hoş geldin! Tezgâhtaki taze kahvelerden veya cheesecake'ten doğrudan seçebilirsin!", "Kahveni alıp içerideki koltuklarda oturabilirsin!" },
                disableCounterTrigger: true);
            Kit("Mall_Espresso", starbean, new Vector3(-1.62f, 1.20f, -1.86f));
            Kit("Mall_Pastry", starbean, new Vector3(-0.30f, 1.20f, -1.80f), 0f, null, new Vector3(0.9f, 0.9f, 0.9f));
            SpawnMallPhysicalItem(starbean, "Caramel Macchiato", "Caramel Macchiato", 28, ShopItemEffect.Energy, 34f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishCoffee,
                new Vector3(-1.55f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Çekirdek Kahve", repXp: 4);
            SpawnMallPhysicalItem(starbean, "Iced White Mocha", "Iced White Mocha", 26, ShopItemEffect.Energy, 30f, ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle,
                new Vector3(-0.52f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Çekirdek Kahve", repXp: 4);
            SpawnMallPhysicalItem(starbean, "Taze Filtre Kahve", "Fresh Filter Coffee", 20, ShopItemEffect.Energy, 24f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishCoffee,
                new Vector3( 0.52f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Çekirdek Kahve");
            SpawnMallPhysicalItem(starbean, "Cheesecake", "San Sebastian Cheesecake", 36, ShopItemEffect.Energy, 44f, ConsumeAnimKind.EatFood, ShopPropVisual.ToastSandwich,
                new Vector3( 1.55f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Çekirdek Kahve", repXp: 6);
            BuildDiningSet(starbean, "StarBeanTable_L", new Vector3(-3.5f, 0.04f, 0.9f), _brandGreen);
            BuildDiningSet(starbean, "StarBeanTable_R", new Vector3( 3.5f, 0.04f, 0.9f), _brandGreen);

            // 3. EAST-NORTH: KAHVE DİYARI (Walk-in Turkish Coffee & Chocolate House!)
            Transform kahve = BuildWalkInStore(
                f0, "Store_KahveDiyari", new Vector3(13.4f, 0f, 8.0f), -90f, 9.0f, 6.4f,
                _brandBrown, _woodWarm, "CEZVE KEYFİ", "mall_shop_kahve_diyari",
                null, null,
                "Barista Kemal", new Color(0.42f, 0.22f, 0.14f),
                new[] { "Bol köpüklü Türk kahvesi ve fıstıklı çikolata tezgâhta seni bekliyor!", "Buyur otur, kahven taze kavruldu!" },
                disableCounterTrigger: true);
            SpawnMallPhysicalItem(kahve, "Türk Kahvesi & Lokum", "Turkish Coffee & Lokum", 22, ShopItemEffect.Energy, 32f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishCoffee,
                new Vector3(-1.42f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Cezve Keyfi", repXp: 6);
            SpawnMallPhysicalItem(kahve, "Fıstıklı Çikolata", "Pistachio Chocolate", 30, ShopItemEffect.Energy, 36f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3(-0.48f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Cezve Keyfi", repXp: 8);
            SpawnMallPhysicalItem(kahve, "Sıcak Çikolata", "Rich Hot Chocolate", 25, ShopItemEffect.Energy, 30f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishCoffee,
                new Vector3( 0.48f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Cezve Keyfi");
            SpawnMallPhysicalItem(kahve, "Fıstıklı Dondurma", "Pistachio Ice Cream", 20, ShopItemEffect.Energy, 26f, ConsumeAnimKind.EatIceCream, ShopPropVisual.IceCreamCone,
                new Vector3( 1.42f, 1.20f, -1.32f), requiresCheckout: false, storeName: "Cezve Keyfi");
            Kit("Mall_Espresso", kahve, new Vector3(-1.45f, 1.20f, -1.86f));
            BuildDiningSet(kahve, "KahveTable_L", new Vector3(-2.8f, 0.04f, 0.9f), _brandBrown);
            BuildDiningSet(kahve, "KahveTable_R", new Vector3( 2.8f, 0.04f, 0.9f), _brandBrown);

            // 4. EAST-SOUTH: GRATIS BEAUTY & KOZMETİK (Physical Perfume Vanity Tables + EAS Door Gate!)
            Transform gratis = BuildWalkInStore(
                f0, "Store_GratisBeauty", new Vector3(13.4f, 0f, -8.0f), -90f, 9.0f, 6.4f,
                _brandLilac, _marbleFloor, "IŞILTI GÜZELLİK", "mall_shop_gratis",
                null, null,
                "Uzman Selin", new Color(0.60f, 0.22f, 0.64f),
                new[] { "Parfüm stantlarından beğendiğini eline alıp kasaya getir komşu!", "Kuzeyyaka Adası Esintisi parfümü mahallede çok beğeniliyor!" },
                isPhysicalCheckoutStore: true);
            Skin(Box("PerfumeDisplay_L", gratis, new Vector3(-3.1f, 0.95f, 0.3f), new Vector3(0.65f, 1.9f, 2.4f), _brandLilac, col: true, shadows: false), "Mall_WallShelf", 0f, _brandLilac, new Vector3(1f, 0.90f, 0.92f));
            Skin(Box("PerfumeDisplay_R", gratis, new Vector3( 3.1f, 0.95f, 0.3f), new Vector3(0.65f, 1.9f, 2.4f), _brandRose, col: true, shadows: false), "Mall_WallShelf", 180f, _brandRose, new Vector3(1f, 0.90f, 0.92f));
            Skin(Box("PerfumeVanity_L",  gratis, new Vector3(-2.12f, 0.46f, 0.3f), new Vector3(0.76f, 0.92f, 2.2f), _marbleFloor, col: true, shadows: false), "Mall_Vanity", 0f, _brandLilac);
            Skin(Box("PerfumeVanity_R",  gratis, new Vector3( 2.12f, 0.46f, 0.3f), new Vector3(0.76f, 0.92f, 2.2f), _marbleFloor, col: true, shadows: false), "Mall_Vanity", 0f, _brandRose);
            SpawnMallPhysicalItem(gratis, "Kuzeyyaka Adası Esintisi Parfüm", "Kuzeyyaka Island Breeze Perfume", 55, ShopItemEffect.ReputationPrestige, 15f, ConsumeAnimKind.None, ShopPropVisual.PerfumeBottle,
                new Vector3(-2.12f, 0.93f, 0.85f), requiresCheckout: true, storeName: "Işıltı Güzellik", repXp: 25, scale: 1.25f);
            SpawnMallPhysicalItem(gratis, "Ferahlatıcı Bakım Seti", "Fresh Skincare Kit", 38, ShopItemEffect.ReputationPrestige, 20f, ConsumeAnimKind.None, ShopPropVisual.PerfumeBottle,
                new Vector3(-2.12f, 0.93f, -0.25f), requiresCheckout: true, storeName: "Işıltı Güzellik", repXp: 14, scale: 1.18f);
            SpawnMallPhysicalItem(gratis, "Nane & Limon Kolonya", "Classic Lemon Cologne", 20, ShopItemEffect.ReputationPrestige, 12f, ConsumeAnimKind.None, ShopPropVisual.WaterBottle,
                new Vector3( 2.12f, 0.93f, 0.85f), requiresCheckout: true, storeName: "Işıltı Güzellik", repXp: 10);
            SpawnMallPhysicalItem(gratis, "Hediye Kozmetik Kutusu", "Deluxe Gift Box", 75, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.PerfumeBottle,
                new Vector3( 2.12f, 0.93f, -0.25f), requiresCheckout: true, storeName: "Işıltı Güzellik", repXp: 38, scale: 1.30f);

            // 5. NORTH-WEST: ATLAS OPTİK & SAAT (Live 3D Sunglasses Try-On Stand + Watch Showcase + EAS Gate!)
            Transform optik = BuildWalkInStore(
                f0, "Store_AtlasOptik", new Vector3(-5.8f, 0f, 13.0f), 180f, 8.2f, 5.2f,
                _brandBlue, _marbleFloor, "ATLAS OPTİK & SAAT", "mall_shop_optik",
                null, null,
                "Optisyen Burak", new Color(0.16f, 0.42f, 0.72f),
                new[] { "Sol vitrindeki polarize güneş gözlüğünü yüzünde dene, beğenirsen kasada ödeyebilirsin!", "Ödeme yapmadan kapıdan çıkarsan güvenlik sensörleri hemen öter!" },
                isPhysicalCheckoutStore: true);
            Skin(Box("OptikShowcase", optik, new Vector3(-2.35f, 0.48f, 0.45f), new Vector3(1.55f, 0.96f, 0.84f), _darkFrame, col: true, shadows: false), "Mall_Showcase", 0f, _brandBlue);
            Skin(Box("WatchShowcase", optik, new Vector3( 2.35f, 0.48f, 0.45f), new Vector3(1.55f, 0.96f, 0.84f), _darkFrame, col: true, shadows: false), "Mall_Showcase", 0f, _coralRed);
            Kit("Mall_Mirror", optik, new Vector3(-3.96f, 1.42f, 0.45f));
            // Try-On Mirror on left interior wall
            SpawnMallPhysicalItem(optik, "Polarize Güneş Gözlüğü", "Polarized Sunglasses", 60, ShopItemEffect.Sunglasses, 0f, ConsumeAnimKind.None, ShopPropVisual.Sunglasses,
                new Vector3(-2.35f, 0.99f, 0.45f), requiresCheckout: true, storeName: "Atlas Optik & Saat", repXp: 28, isTryOn: true, scale: 1.45f, radius: 2.35f);
            SpawnMallPhysicalItem(optik, "Klasik Çelik Saat", "Classic Steel Watch", 95, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.Wristwatch,
                new Vector3( 2.35f, 0.99f, 0.45f), requiresCheckout: true, storeName: "Atlas Optik & Saat", repXp: 45, scale: 1.38f, radius: 2.35f);

            // 6. NORTH-EAST: ECZANE ATLAS (Physical Vitamin Shelf + EAS Door Gate!)
            Transform eczane = BuildWalkInStore(
                f0, "Store_EczaneAtlas", new Vector3(5.8f, 0f, 13.0f), 180f, 8.2f, 5.2f,
                _coralRed, _marbleFloor, "ECZANE ATLAS", "mall_shop_eczane",
                null, null,
                "Eczacı Deniz", new Color(0.95f, 0.96f, 0.97f),
                new[] { "Vitamin stantından ihtiyacın olan takviyeyi seçip kasada okutabilirsin!", "Sağlıklı günler komşu!" },
                isPhysicalCheckoutStore: true);
            Skin(Box("MedShelf_L", eczane, new Vector3(-3.25f, 1.1f, -0.4f), new Vector3(0.55f, 2.2f, 2.6f), _storeWallLight, col: true, shadows: false), "Mall_WallShelf", 0f, _coralRed);
            Skin(Box("MedDisplay_L", eczane, new Vector3(-2.22f, 0.46f, 0.35f), new Vector3(0.78f, 0.92f, 2.1f), _storeWallLight, col: true, shadows: false), "Mall_Vanity", 0f, _coralRed, new Vector3(1f, 1f, 0.95f));
            SpawnMallPhysicalItem(eczane, "C Vitamini & Elektrolit", "Vitamin C & Electrolytes", 25, ShopItemEffect.Energy, 55f, ConsumeAnimKind.DrinkWater, ShopPropVisual.MedicineBox,
                new Vector3(-2.22f, 0.93f, 0.85f), requiresCheckout: true, storeName: "Eczane Atlas", scale: 1.25f);
            SpawnMallPhysicalItem(eczane, "Tam Enerji Multivitamin", "Full-Recovery Multivitamin", 42, ShopItemEffect.Energy, 100f, ConsumeAnimKind.DrinkWater, ShopPropVisual.MedicineBox,
                new Vector3(-2.22f, 0.93f, -0.15f), requiresCheckout: true, storeName: "Eczane Atlas", scale: 1.25f);

            // Corridor Benches
            BuildMallBench(f0, "Bench_F0_W", new Vector3(-7.6f, 0f, 0f), 90f);
            BuildMallBench(f0, "Bench_F0_E", new Vector3( 7.6f, 0f, 0f), -90f);
        }

        // =====================================================================
        // FLOOR 1 — ATLAS WAIKIKI, MAVI & KOTONICA, TEKNOCELL, KARACA HOME, D&M KİTAP
        // =====================================================================
        private void BuildFloor1_FashionTechAndHome(Transform interior)
        {
            float y = 1f * FloorH;
            Transform f1 = new GameObject("Floor1_FashionTechAndHome").transform;
            f1.SetParent(interior, false);

            // 7. WEST-NORTH: ATLAS WAIKIKI (Physical 8-Jacket Live 3D Try-On Boutique + EAS Door Gate!)
            Transform waikiki = BuildWalkInStore(
                f1, "Store_AtlasWaikiki", new Vector3(-13.4f, y, 6.1f), 90f, 11.0f, 6.4f,
                _brandBlue, _woodWarm, "MODA KIYISI · GİYİM", "mall_shop_waikiki",
                null, null,
                "Moda Danışmanı Zeynep", new Color(0.12f, 0.34f, 0.68f),
                new[] { "Moda Kıyısı'na hoş geldin! Stantlardaki 8 farklı ceketi üzerinde anında deneyip beğenince kasada ödeyebilirsin!", "Ödeme yapmadan ceketle kapıdan çıkarsan alarm çalar!" },
                isPhysicalCheckoutStore: true);
            for (int r = -1; r <= 1; r += 2)
            {
                Skin(Box($"ClothRack_{r}", waikiki, new Vector3(r * 3.85f, 0.875f, 0.4f), new Vector3(0.45f, 1.75f, 3.6f), _darkFrame, col: true, shadows: false), "Mall_Rack");
                Skin(Box($"JacketTable_{r}", waikiki, new Vector3(r * 2.35f, 0.45f, 0.4f), new Vector3(0.88f, 0.90f, 3.8f), _marbleFloor, col: true, shadows: false), "Mall_ClothTable");
            }
            BuildStoreMannequin(waikiki, "WaikikiMannequin_L", new Vector3(-3.6f, 0.04f, 2.55f), _brandBlue, _darkFrame);
            BuildStoreMannequin(waikiki, "WaikikiMannequin_R", new Vector3( 3.6f, 0.04f, 2.55f), _coralRed,  _woodWarm);

            // Real walk-in 3D Fitting Room with full-length mirror & velvet curtain!
            MallFittingRoomSystem.BuildPhysicalFittingBooth(
                waikiki, "mall_fitting_waikiki", "Moda Kıyısı",
                new Vector3(-4.15f, 0.02f, -2.05f), 0f,
                _storeWallLight, _woodWarm, _goldAccent, _cinemaRed, _glassCurtain, _ceilingGlow);

            string[] jacketTr = { "Klasik Lacivert Ceket", "Bordo Deri Ceket", "Zeytin Parka", "Antrasit Sokak Montu", "Kuzeyyaka Adası Turkuazı Ceket", "Safran Hardal Ceket", "Krem Keten Ceket", "Mürdüm Kadife Ceket" };
            string[] jacketEn = { "Classic Navy Jacket", "Burgundy Leather", "Olive Parka", "Charcoal Street Jacket", "Kuzeyyaka Island Turquoise", "Saffron Ochre Jacket", "Cream Linen Jacket", "Plum Velvet Jacket" };
            float[] jZ = { 1.75f, 0.85f, -0.05f, -0.95f };
            for (int j = 0; j < 8; j++)
            {
                float jx = j < 4 ? -2.35f : 2.35f;
                float jz = jZ[j % 4];
                SpawnMallPhysicalItem(waikiki, jacketTr[j], jacketEn[j], 35, ShopItemEffect.JacketColor, j, ConsumeAnimKind.None, ShopPropVisual.JacketFolded,
                    new Vector3(jx, 0.91f, jz), requiresCheckout: true, storeName: "Moda Kıyısı", jacketColorIdx: j, repXp: 10, isTryOn: true, scale: 1.12f, radius: 1.85f);
            }

            // 8. WEST-SOUTH: MAVI DENIM & KOTONICA (Live 3D Street Cap Try-On + Running Shoes + EAS Gate!)
            Transform mavi = BuildWalkInStore(
                f1, "Store_MaviKotonica", new Vector3(-13.4f, y, -6.1f), 90f, 11.0f, 6.4f,
                _darkFrame, _woodWarm, "LACİVERT DENİM", "mall_shop_mavi_koton",
                null, null,
                "Stilist Emre", new Color(0.18f, 0.24f, 0.38f),
                new[] { "Soldaki masadan 3D şapkayı başında dene, sağdaki stanttan Pro Koşu Ayakkabısını al!", "Seçtiklerini kasada okutmayı unutma!" },
                isPhysicalCheckoutStore: true);
            Skin(Box("DenimTable_L", mavi, new Vector3(-2.75f, 0.48f, 0.55f), new Vector3(1.15f, 0.96f, 2.3f), _brandBlue, col: true, shadows: false), "Mall_ClothTable", 0f, null, new Vector3(1.28f, 1.067f, 0.605f));
            Skin(Box("ShoeWall_R", mavi, new Vector3( 3.95f, 1.10f, 0.4f), new Vector3(0.65f, 2.2f, 2.6f), _tealAccent, col: true, shadows: false), "Mall_ShoeWall", 180f, _tealAccent);
            Skin(Box("ShoeBench_R", mavi, new Vector3( 2.65f, 0.46f, 0.45f), new Vector3(0.95f, 0.92f, 2.3f), _marbleFloor, col: true, shadows: false), "Mall_Vanity", 0f, _tealAccent, new Vector3(1.2f, 1f, 1.04f));
            Skin(Box("DenimRack", mavi, new Vector3(-4.55f, 0.875f, 0.55f), new Vector3(0.45f, 1.75f, 2.4f), _darkFrame, col: true, shadows: false), "Mall_Rack", 0f, null, new Vector3(1f, 1f, 0.66f));
            BuildStoreMannequin(mavi, "MaviMannequin_L", new Vector3(-3.6f, 0.04f, 2.55f), _darkFrame, _brandBlue);
            MallFittingRoomSystem.BuildPhysicalFittingBooth(
                mavi, "mall_fitting_mavi", "Lacivert Denim",
                new Vector3(4.15f, 0.02f, -2.05f), 0f,
                _storeWallLight, _woodWarm, _goldAccent, _brandBlue, _glassCurtain, _ceilingGlow);
            SpawnMallPhysicalItem(mavi, "3D Spor Şapka", "3D Street Cap", 45, ShopItemEffect.StreetCap, 0f, ConsumeAnimKind.None, ShopPropVisual.StreetCap,
                new Vector3(-2.75f, 0.97f, 1.10f), requiresCheckout: true, storeName: "Lacivert Denim", repXp: 20, isTryOn: true, scale: 1.28f);
            SpawnMallPhysicalItem(mavi, "Kuzeyyaka Adası Denim Kombin", "Kuzeyyaka Island Denim Outfit", 65, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.JacketFolded,
                new Vector3(-2.75f, 0.97f, 0.00f), requiresCheckout: true, storeName: "Lacivert Denim", jacketColorIdx: 0, repXp: 32);
            SpawnMallPhysicalItem(mavi, "Pro Koşu Ayakkabısı", "Pro Running Shoes", 120, ShopItemEffect.RunningShoes, 0f, ConsumeAnimKind.None, ShopPropVisual.RunningShoes,
                new Vector3( 2.65f, 0.93f, 1.00f), requiresCheckout: true, storeName: "Lacivert Denim", repXp: 30, scale: 1.25f);
            SpawnMallPhysicalItem(mavi, "Kışlık Kaşkol & Eldiven", "Winter Scarf & Gloves", 35, ShopItemEffect.ReputationPrestige, 10f, ConsumeAnimKind.None, ShopPropVisual.JacketFolded,
                new Vector3( 2.65f, 0.93f, -0.10f), requiresCheckout: true, storeName: "Lacivert Denim", jacketColorIdx: 1, repXp: 18);

            // 9. EAST-NORTH: TEKNOCELL & ELEKTRONİK (Physical Tech Demo Tables + Turbo ECU Kit + EAS Gate!)
            Transform tekno = BuildWalkInStore(
                f1, "Store_TeknoCell", new Vector3(13.4f, y, 6.1f), -90f, 11.0f, 6.4f,
                _brandYellow, _marbleFloor, "DEVRE TEKNOLOJİ · ELEKTRONİK", "mall_shop_teknocell",
                null, null,
                "Teknoloji Uzmanı Can", new Color(0.94f, 0.74f, 0.12f),
                new[] { "Demo masalarından akıllı saat, oyun konsolu veya araç Turbo ECU Kitini eline alıp kasaya getir!", "Kapıda güvenlik sensörü var, ödemeyi unutma!" },
                isPhysicalCheckoutStore: true);
            for (int t = -1; t <= 1; t += 2)
            {
                Skin(Box($"TechDemoTable_{t}", tekno, new Vector3(t * 2.85f, 0.50f, 0.65f), new Vector3(1.35f, 1.00f, 2.2f), _darkFrame, col: true, shadows: false), "Mall_TechTable", 0f, _brandYellow, new Vector3(1f, 1.03f, 1f));
                Kit("Mall_WallTV", tekno, new Vector3(t * 5.36f, 1.92f, 0.45f), t < 0 ? 0f : 180f);
                // Side wall 4K Smart TV & OLED display showcase
            }
            SpawnMallPhysicalItem(tekno, "Araç Turbo ECU Kiti", "Vehicle Turbo ECU Kit", 180, ShopItemEffect.TurboKit, 0f, ConsumeAnimKind.None, ShopPropVisual.TurboKit,
                new Vector3(-2.85f, 1.07f, 1.18f), requiresCheckout: true, storeName: "Devre Teknoloji", repXp: 35, scale: 1.20f);
            SpawnMallPhysicalItem(tekno, "Kablosuz Pro Kulaklık", "Wireless Pro Earbuds", 70, ShopItemEffect.ReputationPrestige, 15f, ConsumeAnimKind.None, ShopPropVisual.TechGadget,
                new Vector3(-2.85f, 1.07f, 0.12f), requiresCheckout: true, storeName: "Devre Teknoloji", repXp: 28, scale: 1.15f);
            SpawnMallPhysicalItem(tekno, "Akıllı Spor Saat", "Smart Fitness Watch", 85, ShopItemEffect.ReputationPrestige, 20f, ConsumeAnimKind.None, ShopPropVisual.Wristwatch,
                new Vector3( 2.85f, 1.07f, 1.18f), requiresCheckout: true, storeName: "Devre Teknoloji", repXp: 34, scale: 1.28f);
            SpawnMallPhysicalItem(tekno, "Taşınabilir Oyun Konsolu", "Handheld Gaming Console", 125, ShopItemEffect.ReputationPrestige, 25f, ConsumeAnimKind.None, ShopPropVisual.TechGadget,
                new Vector3( 2.85f, 1.07f, 0.12f), requiresCheckout: true, storeName: "Devre Teknoloji", repXp: 48, scale: 1.25f);

            // 10. EAST-SOUTH: KARACA HOME & ENGLISH LIVING (Physical Porcelain & Home Tables + EAS Gate!)
            Transform karaca = BuildWalkInStore(
                f1, "Store_KaracaHome", new Vector3(13.4f, y, -6.1f), -90f, 11.0f, 6.4f,
                _brandRose, _marbleFloor, "FİNCAN EV & YAŞAM", "mall_shop_karaca",
                null, null,
                "Sorumlu Derya", new Color(0.82f, 0.56f, 0.54f),
                new[] { "Masalardaki porselen çay ve kahve takımlarını yakından inceleyip kasada alabilirsin!", "Ev tekstili koleksiyonumuz yeni yenilendi!" },
                isPhysicalCheckoutStore: true);
            Skin(Box("PorcelainTable_L", karaca, new Vector3(-2.85f, 0.48f, 0.55f), new Vector3(1.25f, 0.96f, 2.3f), _storeWallLight, col: true, shadows: false), "Mall_ChinaTable", 0f, _brandBlue);
            Skin(Box("PorcelainTable_R", karaca, new Vector3( 2.85f, 0.48f, 0.55f), new Vector3(1.25f, 0.96f, 2.3f), _brandRose, col: true, shadows: false), "Mall_ChinaTable", 180f, _brandRose);
            for (int c = -1; c <= 1; c += 2)
                Skin(Box($"PorcelainShelf_{c}", karaca, new Vector3(c * 5.05f, 1.1f, 0.4f), new Vector3(0.6f, 2.2f, 2.6f), _storeWallLight, col: true, shadows: false), "Mall_WallShelf", c < 0 ? 0f : 180f, _brandRose);
            SpawnMallPhysicalItem(karaca, "İnce Belli Çay Takımı", "Turkish Tea Glass Set", 50, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.PorcelainSet,
                new Vector3(-2.85f, 0.97f, 1.10f), requiresCheckout: true, storeName: "Fincan Ev", repXp: 24, scale: 1.22f);
            SpawnMallPhysicalItem(karaca, "Porselen Kahve Fincanı", "Porcelain Coffee Set", 65, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.PorcelainSet,
                new Vector3(-2.85f, 0.97f, 0.00f), requiresCheckout: true, storeName: "Fincan Ev", repXp: 30, scale: 1.22f);
            SpawnMallPhysicalItem(karaca, "Yumuşak Ev Battaniyesi", "Cozy Woven Throw", 48, ShopItemEffect.ReputationPrestige, 20f, ConsumeAnimKind.None, ShopPropVisual.JacketFolded,
                new Vector3( 2.85f, 0.97f, 1.10f), requiresCheckout: true, storeName: "Fincan Ev", jacketColorIdx: 5, repXp: 20);
            SpawnMallPhysicalItem(karaca, "Akıllı Kahve Makinesi", "Turkish Coffee Maker", 110, ShopItemEffect.ReputationPrestige, 25f, ConsumeAnimKind.None, ShopPropVisual.TurkishCoffee,
                new Vector3( 2.85f, 0.97f, 0.00f), requiresCheckout: true, storeName: "Fincan Ev", repXp: 45, scale: 1.30f);

            // 11. SOUTH ANCHOR: D&M KİTAP, MÜZİK & KÜLTÜR (Physical Book & Vinyl Display Tables + EAS Gate!)
            Transform dm = BuildWalkInStore(
                f1, "Store_DM_Kitap", new Vector3(0f, y, -13.0f), 0f, 19.6f, 5.2f,
                _brandBlue, _woodWarm, "SAYFA KİTAP · MÜZİK & PLAK", "mall_shop_dm_kitap",
                null, null,
                "Kitapçı Hakan", new Color(0.18f, 0.36f, 0.68f),
                new[] { "Kitap masalarından roman, plak veya satranç setini eline alıp kasada ödeyebilirsin!", "Okuma koltuğuna oturup biraz dinlenebilirsin." },
                isPhysicalCheckoutStore: true);
            for (int b = -1; b <= 1; b += 2)
            {
                Skin(Box($"BookcaseA_{b}", dm, new Vector3(b * 6.5f, 1.15f, -1.65f), new Vector3(3.6f, 2.3f, 0.55f), _woodDark, col: true, shadows: false), "Mall_Bookcase");
                Skin(Box($"BookTable_{b}", dm, new Vector3(b * 5.2f, 0.46f, 0.45f), new Vector3(2.8f, 0.92f, 0.96f), _woodWarm, col: true, shadows: false), "Mall_BookTable");
            }
            SpawnMallPhysicalItem(dm, "Kuzeyyaka Adası Mahalle Tarihi", "History of Kuzeyyaka Island", 35, ShopItemEffect.ReputationPrestige, 15f, ConsumeAnimKind.None, ShopPropVisual.BookStack,
                new Vector3(-5.85f, 0.93f, 0.45f), requiresCheckout: true, storeName: "Sayfa Kitap", repXp: 22, scale: 1.22f);
            SpawnMallPhysicalItem(dm, "Anadolu Rock Plağı", "Anatolian Rock Vinyl", 65, ShopItemEffect.ReputationPrestige, 20f, ConsumeAnimKind.None, ShopPropVisual.BookStack,
                new Vector3(-4.55f, 0.93f, 0.45f), requiresCheckout: true, storeName: "Sayfa Kitap", repXp: 35, scale: 1.22f);
            SpawnMallPhysicalItem(dm, "Satranç & Tavla Seti", "Chess & Backgammon Set", 55, ShopItemEffect.ReputationPrestige, 0f, ConsumeAnimKind.None, ShopPropVisual.BookStack,
                new Vector3( 4.55f, 0.93f, 0.45f), requiresCheckout: true, storeName: "Sayfa Kitap", repXp: 28, scale: 1.22f);
            SpawnMallPhysicalItem(dm, "Çizim & Defter Seti", "Sketchbook & Pen Set", 28, ShopItemEffect.ReputationPrestige, 12f, ConsumeAnimKind.None, ShopPropVisual.BookStack,
                new Vector3( 5.85f, 0.93f, 0.45f), requiresCheckout: true, storeName: "Sayfa Kitap", repXp: 16, scale: 1.18f);
            BuildMallBench(dm, "DM_ReadingBench", new Vector3(8.0f, 0.04f, 1.3f), 180f);
        }

        // =====================================================================
        // FLOOR 2 — DEV ATLASPARK FOOD COURT (6 RESTAURANTS + 10 DINING TABLES!)
        // =====================================================================
        private void BuildFloor2_AtlasparkFoodCourt(Transform interior)
        {
            float y = 2f * FloorH;
            Transform f2 = new GameObject("Floor2_AtlasparkFoodCourt").transform;
            f2.SetParent(interior, false);

            // 12. WEST-NORTH: KRAL BURGER
            Transform burger = BuildWalkInStore(
                f2, "Food_KralBurger", new Vector3(-13.4f, y, 6.1f), 90f, 11.0f, 6.4f,
                _coralRed, _marbleFloor, "USTA BURGER", "mall_food_burger",
                null, null,
                "Kasiyer Berkay", new Color(0.84f, 0.20f, 0.16f),
                new[] { "Alevde ızgara Usta Double Menü tezgâhta sıcak sıcak seni bekliyor!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(burger, "Usta Double Menü", "Usta Double Meal", 48, ShopItemEffect.Energy, 62f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(-1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Usta Burger", repXp: 6);
            SpawnMallPhysicalItem(burger, "Çıtır Tavuk Menü", "Crispy Chicken Meal", 38, ShopItemEffect.Energy, 48f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3( 0.00f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Usta Burger");
            SpawnMallPhysicalItem(burger, "Çikolatalı Sundae", "Chocolate Sundae", 18, ShopItemEffect.Energy, 24f, ConsumeAnimKind.EatIceCream, ShopPropVisual.IceCreamCone,
                new Vector3( 1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Usta Burger");

            // 13. WEST-SOUTH: TAVUK DİYARI
            Transform tavuk = BuildWalkInStore(
                f2, "Food_TavukDiyari", new Vector3(-13.4f, y, -6.1f), 90f, 11.0f, 6.4f,
                _brandYellow, _woodWarm, "ÇITIR TAVUK", "mall_food_tavuk",
                null, null,
                "Şef Kadir", new Color(0.92f, 0.68f, 0.14f),
                new[] { "Kekikli Şef Tabağı ve limonata tezgâhta hazır!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(tavuk, "Kekikli Şef Tabağı", "Thyme Chef's Plate", 52, ShopItemEffect.Energy, 66f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(-1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Çıtır Tavuk", repXp: 8);
            SpawnMallPhysicalItem(tavuk, "Köri Soslu Tavuk", "Curry Chicken Skillet", 48, ShopItemEffect.Energy, 60f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3( 0.00f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Çıtır Tavuk");
            SpawnMallPhysicalItem(tavuk, "Ev Yapımı Limonata", "Mint Lemonade", 16, ShopItemEffect.Energy, 22f, ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle,
                new Vector3( 1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Çıtır Tavuk");

            // 14. EAST-NORTH: BEREKET DÖNER
            Transform doner = BuildWalkInStore(
                f2, "Food_BereketDoner", new Vector3(13.4f, y, 6.1f), -90f, 11.0f, 6.4f,
                _coralRed, _marbleFloor, "YAPRAK DÖNER", "mall_food_doner",
                null, null,
                "Döner Ustası Yusuf", new Color(0.82f, 0.18f, 0.18f),
                new[] { "Tereyağlı İskender, yaprak dürüm ve yayık ayran tezgâhta hazır!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(doner, "Tereyağlı İskender", "Butter İskender", 58, ShopItemEffect.Energy, 72f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(-1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Yaprak Döner", repXp: 10);
            SpawnMallPhysicalItem(doner, "Yaprak Et Dürüm", "Beef Döner Wrap", 42, ShopItemEffect.Energy, 52f, ConsumeAnimKind.EatFood, ShopPropVisual.ToastSandwich,
                new Vector3( 0.00f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Yaprak Döner");
            SpawnMallPhysicalItem(doner, "Köpüklü Yayık Ayran", "Frothy Cold Ayran", 14, ShopItemEffect.Energy, 20f, ConsumeAnimKind.DrinkWater, ShopPropVisual.AyranCup,
                new Vector3( 1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Yaprak Döner");

            // 15. EAST-SOUTH: PİZZA LAZZA
            Transform pizza = BuildWalkInStore(
                f2, "Food_PizzaLazza", new Vector3(13.4f, y, -6.1f), -90f, 11.0f, 6.4f,
                _brandGreen, _woodWarm, "TAŞ FIRIN PİZZA", "mall_food_pizza",
                null, null,
                "Pizzacı İrem", new Color(0.14f, 0.54f, 0.28f),
                new[] { "Fırından yeni çıkan Karışık Sultan Pizza ve sıcak sufle tezgâhta!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(pizza, "Karışık Sultan Pizza", "Supreme Turkish Pizza", 50, ShopItemEffect.Energy, 64f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(-1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Taş Fırın Pizza", repXp: 6);
            SpawnMallPhysicalItem(pizza, "Çikolatalı Sufle", "Chocolate Soufflé", 26, ShopItemEffect.Energy, 34f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3( 0.00f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Taş Fırın Pizza");
            SpawnMallPhysicalItem(pizza, "Buzlu İçecek", "Chilled Soft Drink", 12, ShopItemEffect.Energy, 16f, ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle,
                new Vector3( 1.30f, 1.20f, 2.02f), requiresCheckout: false, storeName: "Taş Fırın Pizza");

            // 16. NORTH-WEST: CAJUN CORNER & KOVADA PİLAV
            Transform cajun = BuildWalkInStore(
                f2, "Food_CajunPilav", new Vector3(-5.8f, y, 13.0f), 180f, 8.2f, 5.2f,
                _brandOrange, _marbleFloor, "BAHARAT & PİLAV", "mall_food_cajun",
                null, null,
                "Usta Sinan", new Color(0.92f, 0.46f, 0.14f),
                new[] { "Çıtır cajun tavuk ya da nohutlu tavuk pilav tezgâhtan seçebilirsin!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(cajun, "Çıtır Cajun Sepeti", "Crispy Cajun Basket", 44, ShopItemEffect.Energy, 56f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3(-0.82f, 1.20f, 1.42f), requiresCheckout: false, storeName: "Baharat & Pilav");
            SpawnMallPhysicalItem(cajun, "Nohutlu Tavuk Pilav", "Chickpea Rice Bowl", 38, ShopItemEffect.Energy, 54f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3( 0.82f, 1.20f, 1.42f), requiresCheckout: false, storeName: "Baharat & Pilav");

            // 17. SOUTH ANCHOR: SÜTLÜCE KADAYIF & ALAÇATI MUHALLEBİ
            Transform sutluce = BuildWalkInStore(
                f2, "Food_SutluceAlacati", new Vector3(0f, y, -13.0f), 0f, 19.6f, 5.2f,
                _tealAccent, _marbleFloor, "KÜNEFE & MUHALLEBİ EVİ", "mall_food_baklava",
                null, null,
                "Tatlıcı Fatma Hanım", new Color(0.12f, 0.60f, 0.58f),
                new[] { "Sıcak fıstıklı künefe, sakızlı muhallebi ve demli çay tezgâhta hazır!" },
                counterAtBack: false, disableCounterTrigger: true);
            SpawnMallPhysicalItem(sutluce, "Fıstıklı Künefe", "Hot Pistachio Künefe", 42, ShopItemEffect.Energy, 52f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3(-1.30f, 1.20f, 1.42f), requiresCheckout: false, storeName: "Künefe & Muhallebi Evi", repXp: 10);
            SpawnMallPhysicalItem(sutluce, "Sakızlı Muhallebi", "Mastic Milk Pudding", 28, ShopItemEffect.Energy, 36f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3( 0.00f, 1.20f, 1.42f), requiresCheckout: false, storeName: "Künefe & Muhallebi Evi");
            SpawnMallPhysicalItem(sutluce, "İnce Belli Çay", "Fresh Turkish Tea", 10, ShopItemEffect.Energy, 18f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishTea,
                new Vector3( 1.30f, 1.20f, 1.42f), requiresCheckout: false, storeName: "Künefe & Muhallebi Evi");

            // Spacious Food Court Seating Gallery (8 sittable dining tables positioned neatly clear of walking lanes!)
            Vector3[] tables =
            {
                new Vector3(-7.0f, y,  3.0f),
                new Vector3(-7.0f, y, -3.0f),
                new Vector3( 7.0f, y,  3.0f),
                new Vector3( 7.0f, y, -3.0f),
                new Vector3( 3.8f, y, 11.8f),
                new Vector3( 7.2f, y, 11.8f),
                new Vector3( 3.8f, y, 14.2f),
                new Vector3( 7.2f, y, 14.2f)
            };
            for (int i = 0; i < tables.Length; i++)
            {
                BuildDiningSet(f2, $"FoodCourtTable_{i}", tables[i], i % 2 == 0 ? _tealAccent : _brandOrange);
            }
        }

        // =====================================================================
        // FLOOR 3 — CİNEATLAS SİNEMA SALONU (ENCLOSED THEATER) & JOYPARK ARCADE
        // =====================================================================
        private void BuildFloor3_CineAtlasAndJoyPark(Transform interior)
        {
            float y = 3f * FloorH;
            Transform f3 = new GameObject("Floor3_CineAtlasAndJoyPark").transform;
            f3.SetParent(interior, false);

            // 18. SOUTH ANCHOR — CİNEATLAS SİNEMA SALONU (Real Darkened Walk-In Cinema Auditorium!)
            Transform cinema = BuildWalkInStore(
                f3, "CineAtlas_TheaterHall", new Vector3(0f, y, -13.0f), 0f, 19.6f, 5.2f,
                _cinemaRed, _cinemaDarkWall, "KUZEY PERDE · SİNEMA", null, null, null, null, Color.clear, null, darkInterior: true);

            // Giant Glowing Cinema Screen along South back wall (local z = -2.35)
            Kit("Mall_Screen", cinema, new Vector3(0f, 2.15f, -2.42f));
            Box("CinemaBigScreen",   cinema, new Vector3(0f, 2.15f, -2.30f), new Vector3(12.4f, 2.95f, 0.10f), _screenGlow, col: false, shadows: false);

            // 8 Red Plush Cinema Seats in 2 tiered rows facing South screen!
            for (int row = 0; row < 2; row++)
            {
                for (int col = -2; col <= 1; col++)
                {
                    Vector3 sp = new Vector3((col + 0.5f) * 2.4f, 0.04f, -0.35f + row * 1.45f);
                    BuildCinemaSeat(cinema, $"CineAtlasSeat_{row}_{col}", sp);
                }
            }
            // Store exact top-of-cushion world pos of hero seat (row=1, col=0) so watching a film sits Deniz cleanly IN the plush seat!
            _cinemaSeatWorldPos = cinema.TransformPoint(new Vector3(1.2f, 0.58f, 1.06f));

            // EAST-SOUTH: CİNEATLAS BİLET GİŞESİ & PATLAMIŞ MISIR BARI
            Transform boxOffice = BuildWalkInStore(
                f3, "CineAtlas_TicketLobby", new Vector3(13.4f, y, -6.1f), -90f, 11.0f, 6.4f,
                _cinemaRed, _cinemaDarkWall, "KUZEY PERDE GİŞE & MISIR", "mall_cinema_watch",
                "Kuzey Perde Sinema — Film Seç & İzle (35 ₺)", "Kuzey Perde Cinema — Pick & Watch a Movie (35 ₺)",
                "Gişe Görevlisi Arda", new Color(0.62f, 0.10f, 0.14f),
                new[] { "Kuzey Perde'de 3 film vizyonda: Kuzeyyaka Adası Geceleri, Çamtepe'de Hız Tutkusu ve Boğaz'ın Gizemi!", "Patlamış mısır bilete dahil!" }, darkInterior: true);
            Kit("Mall_Popcorn", boxOffice, new Vector3(-1.65f, 1.20f, -1.62f));

            // WEST WING (North & South combined entertainment zone): JOYPARK EĞLENCE & OYUN MERKEZİ
            Transform joyNorth = BuildWalkInStore(
                f3, "JoyPark_ArcadeNorth", new Vector3(-13.4f, y, 6.1f), 90f, 11.0f, 6.4f,
                _brandLilac, _cinemaDarkWall, "NEŞE DÜNYASI · ARCADE & EĞLENCE", null, null, null, null, Color.clear, null, darkInterior: true);
            Transform joySouth = BuildWalkInStore(
                f3, "JoyPark_ArcadeSouth", new Vector3(-13.4f, y, -6.1f), 90f, 11.0f, 6.4f,
                _tealAccent, _cinemaDarkWall, "NEŞE DÜNYASI · OYUN SALONU", null, null, null, null, Color.clear, null, darkInterior: true);

            SpawnMallNpc(joyNorth, new Vector3(0f, 0.05f, -1.6f), 0f, "Neşe Dünyası Görevlisi Oğuz", "Neşe Dünyası Oyun Merkezi", "Neşe Dünyası Game Center",
                new Color(0.60f, 0.22f, 0.64f),
                new[] { "Neşe Dünyası'nda 6 farklı arcade makinesi var! 10 TL jetonla rekor kır, ödül bileti kazan!" });

            // 6 Playable Neon Arcade Cabinets (3 in JoyPark North, 3 in JoyPark South)
            string[] trGames = { "Kuzeyyaka Adası Drift", "Boğaz Uzay Savaşı", "Retro Futbol", "Kule Zıplama", "Süper Basket", "Ödül Pençesi" };
            string[] enGames = { "Kuzeyyaka Island Drift", "Göksu Strait Starfighter", "Retro Football", "Tower Hopper", "Super Hoops", "Claw Machine" };
            for (int i = 0; i < 6; i++)
            {
                Transform host = i < 3 ? joyNorth : joySouth;
                int localIdx = i % 3;
                float cx = -3.2f + localIdx * 3.2f;
                GameObject cab = Box($"JoyArcade_{i}", host, new Vector3(cx, 1.05f, -2.1f), new Vector3(1.15f, 2.1f, 1.05f), _darkFrame, col: true);
                Skin(cab, "Mall_Arcade", 0f, new[] { _brandBlue, _coralRed, _brandGreen, _brandLilac, _brandOrange, _tealAccent }[i]);

                InteractableTrigger trig = cab.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, $"mall_arcade_{i}", "ui.btn.interact", 2.6f);
                trig.SetCustomPrompt($"Neşe Dünyası · {trGames[i]} Oyna (10 ₺)", $"Neşe Dünyası · Play {enGames[i]} (10 ₺)");
            }

            // Neon Air-Hockey decor table inside JoyPark South
            Skin(Box("AirHockeyTable", joySouth, new Vector3(0f, 0.45f, 0.8f), new Vector3(2.8f, 0.90f, 1.35f), _darkFrame, col: true, shadows: false), "Mall_AirHockey", 0f, _brandBlue);
        }

        // =====================================================================
        // FLOOR 4 — ENNJOY LOUNGE TERAS KAFE & PANORAMİK SEYİR DÜRBÜNÜ
        // =====================================================================
        private void BuildFloor4_EnnjoyRooftopTerrace(Transform interior)
        {
            float y = 4f * FloorH;
            Transform f4 = new GameObject("Floor4_EnnjoyRooftopTerrace").transform;
            f4.SetParent(interior, false);

            // Ennjoy Lounge Open-Air Cafe Bar (West Terrace)
            Transform lounge = new GameObject("Ennjoy_TerraceBar").transform;
            lounge.SetParent(f4, false);
            lounge.localPosition = new Vector3(-13.2f, y, 0f);
            lounge.localRotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject loungeCounter = Box("LoungeCounter", lounge, new Vector3(0f, 0.56f, 0f), new Vector3(7.4f, 1.12f, 1.35f), _woodDark, col: true);
            Skin(loungeCounter, "Mall_LoungeBar");
            CreateSignText("SEYİR LOUNGE · TERAS KAFE", lounge, new Vector3(0f, 3.25f, -0.36f), Quaternion.Euler(0f, 180f, 0f), 0.068f, new Color(1f, 0.90f, 0.52f));

            InteractableTrigger ennjoyOrderTrig = loungeCounter.AddComponent<InteractableTrigger>();
            ennjoyOrderTrig.Configure(InteractableKind.InspectObject, "mall_order_ennjoy", "ui.btn.interact", 3.2f);
            ennjoyOrderTrig.SetCustomPrompt("Sipariş Ver: Seyir Teras Kafe (Tepsini Al & Masada Ye)", "Order: Seyir Rooftop Cafe (Carry Tray & Dine)");

            // Top-Floor Rooftop Food Court: 3 Full-Service Open-Terrace Restaurant Order Counters!
            BuildRooftopRestaurantCounter(
                f4, "RoofRest_Ocakbasi", new Vector3(-11.2f, y, -10.8f), 45f,
                _coralRed, "BOĞAZ OCAKBAŞI & KEBAP", "mall_order_ocakbasi",
                "Sipariş Ver: Boğaz Ocakbaşı (Kebap & İskender)", "Order: Göksu Strait Kebab Grill",
                "Kebap Ustası Mahmut", new Color(0.76f, 0.20f, 0.16f),
                new[] { "En üst kat terasta manzaraya karşı sıcak Adana ve İskender! Siparişini ver, tepsini alıp masaya otur!" });

            BuildRooftopRestaurantCounter(
                f4, "RoofRest_TasFirin", new Vector3(-11.2f, y, 10.8f), 135f,
                _brandOrange, "USTA TAŞ FIRIN · PİDE & PİZZA", "mall_order_pide",
                "Sipariş Ver: Usta Taş Fırın (Pide & Lahmacun)", "Order: Stone Oven Pide & Pizza",
                "Fırın Ustası Rıza", new Color(0.84f, 0.44f, 0.14f),
                new[] { "Taş fırından yeni çıktı! Kuşbaşılı kaşarlı pide ve çıtır lahmacun siparişini hemen hazırlıyorum!" });

            BuildRooftopRestaurantCounter(
                f4, "RoofRest_GurmeBurger", new Vector3(11.2f, y, -10.8f), -45f,
                _tealAccent, "ATLAS GURME BURGER", "mall_order_gurme_burger",
                "Sipariş Ver: Atlas Gurme Burger & Tavuk", "Order: Atlas Gourmet Burger & Chicken",
                "Şef Melis", new Color(0.14f, 0.48f, 0.46f),
                new[] { "Double Gurme Burger ve kekikli tavuk tava hazır! Siparişini al, pergola altındaki masalarda tadını çıkar!" });

            SpawnMallPhysicalItem(lounge, "Teras Signature Latte", "Rooftop Signature Latte", 30, ShopItemEffect.Energy, 38f, ConsumeAnimKind.DrinkHotCup, ShopPropVisual.TurkishCoffee,
                new Vector3(-2.35f, 1.26f, 0.28f), requiresCheckout: false, storeName: "Seyir Terası", repXp: 8);
            SpawnMallPhysicalItem(lounge, "Çamtepe Serpme Kahvaltı", "Çamtepe Rooftop Brunch", 68, ShopItemEffect.Energy, 85f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives,
                new Vector3(-0.78f, 1.26f, 0.28f), requiresCheckout: false, storeName: "Seyir Terası", repXp: 18);
            SpawnMallPhysicalItem(lounge, "Çilekli Limonata", "Strawberry Lemonade", 24, ShopItemEffect.Energy, 30f, ConsumeAnimKind.DrinkWater, ShopPropVisual.WaterBottle,
                new Vector3( 0.78f, 1.26f, 0.28f), requiresCheckout: false, storeName: "Seyir Terası");
            SpawnMallPhysicalItem(lounge, "Teras Meyve & Waffle", "Terrace Fruit & Waffle", 44, ShopItemEffect.Energy, 52f, ConsumeAnimKind.EatFood, ShopPropVisual.MealTray,
                new Vector3( 2.35f, 1.26f, 0.28f), requiresCheckout: false, storeName: "Seyir Terası", repXp: 10);

            SpawnMallNpc(f4, new Vector3(-14.6f, y + 0.05f, 0.2f), 90f, "Teras Barista Tarık", "Seyir Teras Kafe", "Seyir Rooftop Cafe",
                new Color(0.54f, 0.36f, 0.22f),
                new[] { "5. kat terastan gün batımında bütün Kuzeyyaka ışıl ışıl görünür!", "Teras Latte ve Çamtepe Serpme Kahvaltı favorimiz!" });

            // Wooden Shade Pergola over East Terrace Lounge
            Vector3 pg = new Vector3(11.5f, y, 0f);
            foreach (float px in new[] { -3.2f, 3.2f })
            {
                foreach (float pz in new[] { -5.0f, 5.0f })
                {
                    WorldKit.Solid($"PergPost_{px}_{pz}", f4, pg + new Vector3(px, 1.55f, pz), new Vector3(0.24f, 3.1f, 0.24f));
                }
            }
            Kit("Mall_Pergola", f4, pg);

            BuildDiningSet(f4, "TerraceTable_1", new Vector3( 11.5f, y, -2.6f), _goldAccent);
            BuildDiningSet(f4, "TerraceTable_2", new Vector3( 11.5f, y,  2.6f), _goldAccent);
            BuildDiningSet(f4, "TerraceTable_3", new Vector3( -9.2f, y, -3.2f), _tealAccent);
            BuildDiningSet(f4, "TerraceTable_4", new Vector3( -9.2f, y,  3.2f), _tealAccent);
            BuildDiningSet(f4, "TerraceTable_5", new Vector3( -3.6f, y, -11.2f), _coralRed);
            BuildDiningSet(f4, "TerraceTable_6", new Vector3(  3.6f, y, -11.2f), _coralRed);
            BuildDiningSet(f4, "TerraceTable_7", new Vector3( -3.6f, y,  11.4f), _brandOrange);
            BuildDiningSet(f4, "TerraceTable_8", new Vector3(  3.6f, y,  11.4f), _brandOrange);
            BuildMallBench(f4, "TerraceBench_S", new Vector3( -8.5f, y, -14.2f), 0f);
            BuildMallBench(f4, "TerraceBench_N", new Vector3(  8.5f, y,  14.2f), 180f);

            // Panoramic Rooftop Binoculars
            GameObject tele = Cylinder("RooftopBinoculars", f4, new Vector3(-12.5f, y + 0.72f, -14.2f), new Vector3(0.22f, 0.72f, 0.22f), _darkFrame, col: true, shadows: false);
            Kit("Mall_Binoculars", f4, new Vector3(-12.5f, y, -14.2f), 225f);
            Bare(tele);
            InteractableTrigger tTrig = tele.AddComponent<InteractableTrigger>();
            tTrig.Configure(InteractableKind.InspectObject, "mall_telescope", "ui.btn.interact", 2.8f);
            tTrig.SetCustomPrompt("Panoramik Seyir Dürbününe Bak", "Look Through Rooftop Binoculars");

            Vector3[] shrubs =
            {
                new Vector3(-15.2f, y, -14.2f),
                new Vector3( 15.2f, y, -14.2f),
                new Vector3(-15.2f, y,  14.2f),
                new Vector3( 15.2f, y,  14.2f)
            };
            for (int i = 0; i < shrubs.Length; i++)
            {
                Skin(Box($"RoofPlanter_{i}", f4, shrubs[i] + new Vector3(0f, 0.35f, 0f), new Vector3(1.6f, 0.7f, 1.6f), _facadeStone, col: true, shadows: false), "Mall_RoofPlanter", i * 90f);
            }
        }

        // =====================================================================
        // 12 STROLLING CORRIDOR SHOPPERS ACROSS ALL 5 FLOORS (AUTO-CULLED!)
        // =====================================================================
        private void SpawnStrollingMallShoppers(Transform interior)
        {
            Transform root = new GameObject("AVM_StrollingShoppers").transform;
            root.SetParent(interior, false);

            (int floor, string name, Color shirt, Vector3[] route, string[] lines)[] shoppers =
            {
                (0, "Merve",  new Color(0.76f, 0.24f, 0.34f), new[] { new Vector3(-8.2f, 0.06f, -8.2f), new Vector3(-8.2f, 0.06f, 8.2f), new Vector3(8.2f, 0.06f, 8.2f), new Vector3(8.2f, 0.06f, -8.2f) },
                    new[] { "Çekirdek Kahve'den kahvemi aldım, şimdi Kuzey Market'e uğrayacağım!", "Zemin kattaki süs havuzu çok şık olmuş!" }),
                (0, "Ahmet",  new Color(0.22f, 0.42f, 0.64f), new[] { new Vector3(8.0f, 0.06f, 7.8f), new Vector3(-8.0f, 0.06f, 7.8f), new Vector3(-8.0f, 0.06f, -7.8f), new Vector3(8.0f, 0.06f, -7.8f) },
                    new[] { "Cezve Keyfi'nin Türk kahvesi ve lokumu harika!", "Akşam sinemaya da çıkacağım." }),
                (0, "Elif",   new Color(0.58f, 0.28f, 0.62f), new[] { new Vector3(8.4f, 0.06f, -9.0f), new Vector3(8.4f, 0.06f, 4.0f) },
                    new[] { "Işıltı Güzellik'te yeni parfümler çıkmış, harika kokuyor!" }),

                (1, "Ceren",  new Color(0.14f, 0.58f, 0.62f), new[] { new Vector3(-8.2f, 4.66f, 8.0f), new Vector3(8.2f, 4.66f, 8.0f), new Vector3(8.2f, 4.66f, -8.0f), new Vector3(-8.2f, 4.66f, -8.0f) },
                    new[] { "Moda Kıyısı'nda yeni ceket renklerine bayıldım!", "Lacivert Denim'de koşu ayakkabısı da varmış." }),
                (1, "Okan",   new Color(0.86f, 0.56f, 0.16f), new[] { new Vector3(8.0f, 4.66f, -7.8f), new Vector3(8.0f, 4.66f, 7.8f), new Vector3(-8.0f, 4.66f, 7.8f), new Vector3(-8.0f, 4.66f, -7.8f) },
                    new[] { "Devre Teknoloji'deki araç Turbo ECU kiti harika bir yükseltme!", "Sayfa Kitap'tan nostalji plağı da aldım." }),
                (1, "Sude",   new Color(0.82f, 0.48f, 0.52f), new[] { new Vector3(-7.6f, 4.66f, -8.4f), new Vector3(7.6f, 4.66f, -8.4f) },
                    new[] { "Fincan Ev'in porselen fincan takımları çok zarif!" }),

                (2, "Burak",  new Color(0.84f, 0.34f, 0.18f), new[] { new Vector3(-9.0f, 9.26f, -8.0f), new Vector3(-9.0f, 9.26f, 8.0f), new Vector3(9.0f, 9.26f, 8.0f), new Vector3(9.0f, 9.26f, -8.0f) },
                    new[] { "Usta Burger mi yesem Yaprak Döner mi karar veremiyorum!", "Yemek katı mis gibi kokuyor!" }),
                (2, "Gizem",  new Color(0.24f, 0.56f, 0.34f), new[] { new Vector3(9.0f, 9.26f, 8.0f), new Vector3(9.0f, 9.26f, -8.0f), new Vector3(-9.0f, 9.26f, -8.0f), new Vector3(-9.0f, 9.26f, 8.0f) },
                    new[] { "Çıtır Tavuk'tan sonra Künefe Evi'nde sıcak künefe yemeden dönülmez!" }),

                (3, "Yusuf",  new Color(0.26f, 0.32f, 0.58f), new[] { new Vector3(-8.2f, 13.86f, 7.6f), new Vector3(-8.2f, 13.86f, -7.6f), new Vector3(8.2f, 13.86f, -7.6f), new Vector3(8.2f, 13.86f, 7.6f) },
                    new[] { "Neşe Dünyası'nda Kuzeyyaka Adası Drift makinesinde 8500 puan yaptım!", "Şimdi Kuzey Perde'de aksiyon filmine giriyorum!" }),
                (3, "Damla",  new Color(0.72f, 0.18f, 0.26f), new[] { new Vector3(8.2f, 13.86f, -7.8f), new Vector3(8.2f, 13.86f, 7.8f) },
                    new[] { "Kuzey Perde salonunun ses sistemi ve koltukları süper rahat!" }),

                (4, "Ömer",   new Color(0.18f, 0.56f, 0.52f), new[] { new Vector3(-8.2f, 18.46f, -8.2f), new Vector3(8.2f, 18.46f, -8.2f), new Vector3(8.2f, 18.46f, 8.2f), new Vector3(-8.2f, 18.46f, 8.2f) },
                    new[] { "Seyir Teras Kafe'den bütün Kuzeyyaka manzarası görünüyor!", "Dürbünle Çamtepe Tepeleri'ne baktın mı?" }),
                (4, "Nisa",   new Color(0.90f, 0.68f, 0.24f), new[] { new Vector3(8.0f, 18.46f, 8.0f), new Vector3(-8.0f, 18.46f, 8.0f), new Vector3(-8.0f, 18.46f, -8.0f), new Vector3(8.0f, 18.46f, -8.0f) },
                    new[] { "Akşam serinliğinde terasta latte içmek paha biçilmez!" })
            };

            for (int i = 0; i < shoppers.Length; i++)
            {
                var sh = shoppers[i];
                ProceduralHumanoid hum = SpawnMallNpc(
                    root, sh.route[0], 0f, sh.name,
                    $"Kuzey Plaza AVM · {sh.floor}. Kat Ziyaretçisi",
                    $"Kuzey Plaza Mall · Floor {sh.floor} Shopper",
                    sh.shirt, sh.lines);
                if (hum == null || _handler == null) continue;

                int shopperIdx = _handler.Strollers.Count;
                hum.gameObject.AddComponent<MallShopperColliderBridge>().Configure(shopperIdx);
                _handler.Strollers.Add(new MallStrollingShopper
                {
                    DisplayName = sh.name,
                    Root = hum.transform,
                    Rb = hum.GetComponent<Rigidbody>(),
                    Humanoid = hum,
                    LocalWaypoints = sh.route,
                    TargetIdx = 1 % sh.route.Length,
                    Speed = Random.Range(1.35f, 1.85f),
                    PauseTimer = Random.Range(0.2f, 2.0f),
                    LastProgressPos = hum.transform.position,
                    IsFighter = (i % 2 == 0)
                });
            }
        }

        private void BuildStoreMannequin(Transform parent, string name, Vector3 localPos, Material topMat, Material bottomMat)
        {
            Transform m = new GameObject(name).transform;
            m.SetParent(parent, false);
            m.localPosition = localPos;

            WorldKit.Solid("Plinth", m, new Vector3(0f, 0.92f, 0f), new Vector3(0.52f, 1.84f, 0.42f));
            uint tint = WorldKit.Tint((Color32)topMat.GetColor("_BaseColor"), bottomMat == _brandBlue ? 1 : bottomMat == _woodWarm ? 4 : 7);
            WorldKit.Place("Mall_Mannequin", m, Vector3.zero, Quaternion.identity, null, tint, shadows: false);
        }

        private void BuildRooftopRestaurantCounter(
            Transform parent,
            string name,
            Vector3 localPos,
            float yaw,
            Material brandMat,
            string signText,
            string orderId,
            string promptTr,
            string promptEn,
            string chefName,
            Color uniformColor,
            string[] lines)
        {
            Transform kiosk = new GameObject(name).transform;
            kiosk.SetParent(parent, false);
            kiosk.localPosition = localPos;
            kiosk.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Counter, marble service top, back wall, illuminated menu board & overhead canopy
            GameObject counter = Box("OrderCounter", kiosk, new Vector3(0f, 0.56f, 0f), new Vector3(4.6f, 1.12f, 1.10f), brandMat, col: true, shadows: false);
            WorldKit.Solid("BackWall", kiosk, new Vector3(0f, 1.45f, -1.65f), new Vector3(4.8f, 2.90f, 0.18f));
            Skin(counter, "Mall_RoofKiosk", 0f, brandMat);
            CreateSignText(signText, kiosk, new Vector3(0f, 3.08f, 0.78f), Quaternion.Euler(0f, 180f, 0f), 0.052f, Color.white);

            InteractableTrigger trig = counter.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, orderId, "ui.btn.interact", 3.2f);
            trig.SetCustomPrompt(promptTr, promptEn);

            SpawnMallNpc(kiosk, new Vector3(0f, 0.05f, -0.95f), 0f, chefName, signText, signText, uniformColor, lines);
        }
    }
}
