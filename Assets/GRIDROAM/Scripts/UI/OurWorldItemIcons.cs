using System;
using System.Collections.Generic;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public enum OurWorldIconId
    {
        GenericBag = 0,
        // CS:GO Tactical Weapons (wide 192x96)
        WeaponPistol,
        WeaponShotgun,
        WeaponSmg,
        WeaponAk,
        WeaponM4S,
        WeaponAwp,
        // Tactical Gear & Utility
        ArmorVest,
        ArmorHelmet,
        GrenadeHe,
        GrenadeSmoke,
        GrenadeFlash,
        BombC4,
        CamFps,
        StanceCrouch,
        ActionJump,
        ActionReload,
        // Home Decor
        DecorSofa,
        DecorTv,
        DecorAquarium,
        DecorBookshelf,
        DecorRug,
        DecorMangal,
        // Auto Garage
        GarageRim,
        GarageSpoiler,
        GarageRoofRack,
        GarageHeadlight,
        GarageTurbo,
        GarageSuspension,
        GarageNitro,
        GarageWrench,
        // Farm & Workshop
        FarmSunflower,
        FarmTomato,
        FarmPepper,
        FarmStrawberry,
        FarmChicken,
        FarmSheep,
        FarmCow,
        FarmSprinkler,
        FarmDairy,
        FarmJar,
        FarmBasket,
        // Shops, Mall, Backpack & Fashion
        FoodSimit,
        FoodBurger,
        FoodFruit,
        FoodCoffee,
        FoodDrink,
        FoodDessert,
        ShopMedicine,
        ShopBook,
        ShopPhone,
        ShopPerfume,
        ShopTicket,
        StyleJacket,
        StyleJacketPlain,
        StylePants,
        StyleShoes,
        StyleSunglasses,
        StyleCap,
        StyleHair,
        // Sports & Quests
        SportTennis,
        SportFootball,
        SportBasketball,
        SportVolleyball,
        SportSwimming,
        TrophyStar,
        // Dealership Vehicles (wide 192x96)
        CarSedan,
        CarSuv,
        CarPickup,
        CarCoupe,
        CarSupercar,
        // Open-World Sandbox Systems
        PoliceBadge,
        MinibusDolmus,
        MetroTrain,
        RaceFlag,
        Speedboat,
        BusinessShop,
        RealEstateVilla,
        PetDog,
        PetCat,
        CameraPhoto,
        ParkourBoot,
        FriendsHeart,
        // Rendered set (scripts/blender/ui_icons): interface signs, more food and goods
        UiCoins, UiEnergy, UiFood, UiHealth, UiMap, UiPin, UiCalendar, UiTarget, UiGift, UiLock, UiCheck, UiClock, UiBank,
        UiSettings, UiChat, UiCloud, UiStats, UiStory, UiDelivery, UiTaxi, UiBroom, UiPaint, UiCompass, UiFish, UiDive,
        UiParking, UiCrown, UiTractor, UiPlay, UiGps,
        FoodTea, FoodAyran, FoodToast, FoodBread, FoodCheese, FoodEnergy, FoodMeal,
        StyleWatch, GarageFuel, ShopPorcelain, ShopSeeds, CarMotorbike,
        CropCorn, CropEggplant, CropGrape, CropOlive, CropWatermelon, CropWheat, FarmOil, FishBlue, FishBonito, FishCatfish, FishGold, FishGreen, FishLegend,
        FishLobster, FishOctopus, FishRed, FishSilver, FishSword, FishTrout, PartBattery, PartBrake, PartEngine, PartExhaust, PartGearbox, PartRadiator, UiPeople,
        TackleFloat, TackleHook, TackleLine, TackleLure, TackleNet, TackleReel, TackleRod, TackleWorm,
        FishGarfish, FishPorgy, FishBarracuda, FishMahi, FishTurbot, FishScorpion, FishMoray, FishLion,
        FishAmberjack, FishDentex, FishSailfish, DiveSpecialTank,
        OutfitGoldTuxedo, OutfitCyberStreet, OutfitBosphorusCaptain, OutfitGtRacer,
        OutfitStreetKing, OutfitObsidianBiker, OutfitRoyalOttoman, OutfitRivieraBoss
    }

    /// <summary>
    /// Icons rendered in Blender (Resources/UI/Items); the painter below only fills in when a picture is missing.
    /// Universal cached library of crisp, anti-aliased multi-tone 2D illustrated sprites for EVERY
    /// weapon, tactical grenade, armor, shop item, backpack food, mall product, garage mod, farm seed/animal,
    /// home decor piece, and fashion accessory in Our World — ensuring zero text-only cards anywhere in the UI.
    /// </summary>
    public static class OurWorldItemIcons
    {
        private static readonly Dictionary<OurWorldIconId, Sprite> Cache = new Dictionary<OurWorldIconId, Sprite>(64);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        public static Sprite Get(OurWorldIconId id)
        {
            if (Cache.TryGetValue(id, out Sprite sp) && sp != null) return sp;
            sp = Resources.Load<Sprite>("UI/Items/" + id);
            if (sp == null) sp = BuildIcon(id);
            Cache[id] = sp;
            return sp;
        }

        public static Sprite GetForTacticalWeapon(TacticalWeaponId id) => id switch
        {
            TacticalWeaponId.Pistol9mm => Get(OurWorldIconId.WeaponPistol),
            TacticalWeaponId.Shotgun12G => Get(OurWorldIconId.WeaponShotgun),
            TacticalWeaponId.SmgMp7 => Get(OurWorldIconId.WeaponSmg),
            TacticalWeaponId.RifleAk => Get(OurWorldIconId.WeaponAk),
            TacticalWeaponId.CarbineM4S => Get(OurWorldIconId.WeaponM4S),
            _ => Get(OurWorldIconId.WeaponAwp)
        };

        public static Sprite GetForGrenade(TacticalGrenadeType type) => type switch
        {
            TacticalGrenadeType.He => Get(OurWorldIconId.GrenadeHe),
            TacticalGrenadeType.Smoke => Get(OurWorldIconId.GrenadeSmoke),
            _ => Get(OurWorldIconId.GrenadeFlash)
        };

        /// <summary>Smart keyword matcher so ANY shop, mall, backpack, or farm text/ID always receives a matching illustration.</summary>
        public static OurWorldIconId ResolveIconIdForText(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return OurWorldIconId.GenericBag;
            string s = idOrName.ToLowerInvariant();

            // Weapons & Tactical (use exact weapon codes so Turkish words like "sıcak", "paket", "ayakkabı", "tesisat" never match!)
            if (s.Contains("awp") || s.Contains("sniper") || s.Contains("keskin")) return OurWorldIconId.WeaponAwp;
            if (s.Contains("m4a1") || s.Contains("m4a4") || s.Contains("susturucu")) return OurWorldIconId.WeaponM4S;
            if (s.Contains("ak-47") || s.Contains("ak47") || s.Contains("ak_47") || s.Contains("tüfek") || s.Contains("rifle") || s.Contains("karabin")) return OurWorldIconId.WeaponAk;
            if (s.Contains("mp7") || s.Contains("smg")) return OurWorldIconId.WeaponSmg;
            if (s.Contains("pompal") || s.Contains("shotgun") || s.Contains("nova")) return OurWorldIconId.WeaponShotgun;
            if (s.Contains("tabanca") || s.Contains("pistol") || s.Contains("usp")) return OurWorldIconId.WeaponPistol;
            if (s.Contains("kask") || s.Contains("helmet")) return OurWorldIconId.ArmorHelmet;
            if (s.Contains("yelek") || s.Contains("zırh") || s.Contains("armor") || s.Contains("kevlar")) return OurWorldIconId.ArmorVest;
            if (s.Contains("sis bomba") || s.Contains("smoke")) return OurWorldIconId.GrenadeSmoke;
            if (s.Contains("flaş") || s.Contains("flash")) return OurWorldIconId.GrenadeFlash;
            if (s.Contains("c4")) return OurWorldIconId.BombC4;
            if (s.Contains("bomba") || s.Contains("frag") || s.Contains("grenade")) return OurWorldIconId.GrenadeHe;

            if (s.Contains("kumanya") || s.Contains("groceries")) return OurWorldIconId.FarmBasket;
            // Crops and car parts with their own picture
            if (s.Contains("yağ") && (s.Contains("zeytin") || s.Contains("ayçiç")) || s.Contains("olive oil") || s.Contains("sunflower oil")) return OurWorldIconId.FarmOil;
            if (s.Contains("karpuz") || s.Contains("watermelon")) return OurWorldIconId.CropWatermelon;
            if (s.Contains("mısır") || s.Contains("corn")) return OurWorldIconId.CropCorn;
            if (s.Contains("buğday") || s.Contains("wheat") || s.Contains("arpa") || s.Contains("barley")) return OurWorldIconId.CropWheat;
            if (s.Contains("patlıcan") || s.Contains("eggplant")) return OurWorldIconId.CropEggplant;
            if (s.Contains("üzüm") || s.Contains("grape")) return OurWorldIconId.CropGrape;
            if (s.Contains("pekmez") || s.Contains("molasses")) return OurWorldIconId.FarmJar;
            if (s.StartsWith("zeytin") || s.StartsWith("olive")) return OurWorldIconId.CropOlive;

            // Food & Drinks
            if (s.Contains("enerji içeceği") || s.Contains("energy drink") || s.Contains("energy_drink")) return OurWorldIconId.FoodEnergy;
            if (s.Contains("ayran")) return OurWorldIconId.FoodAyran;
            if ((s.Contains("çay") || s.Contains("tea")) && !(s.Contains("steak") || s.Contains("team") || s.Contains("çayır"))) return OurWorldIconId.FoodTea;
            if (s.Contains("tost") || s.Contains("toast") || s.Contains("sandviç") || s.Contains("sandwich")) return OurWorldIconId.FoodToast;
            if (s.Contains("ekmek") || s.Contains("bread") || s.Contains("poğaça") || s.Contains("pogaca") || s.Contains("açma") || s.Contains("fırın") || s.Contains("bakery") || s.Contains("börek")) return OurWorldIconId.FoodBread;
            if (s.Contains("peynir") || s.Contains("cheese") || s.Contains("zeytin") || s.Contains("olive") || s.Contains("şarküteri")) return OurWorldIconId.FoodCheese;
            if (s.Contains("öğün") || s.Contains("tepsi") || s.Contains("menü") || s.Contains("çorba") || s.Contains("meal") || s.Contains("soup") || s.Contains("yemek")) return OurWorldIconId.FoodMeal;
            if (s.Contains("simit") || s.Contains("poğaça") || s.Contains("pogaca") || s.Contains("börek") || s.Contains("ekmek") || s.Contains("bakery") || s.Contains("fırın") || s.Contains("açma"))
                return OurWorldIconId.FoodSimit;
            if (s.Contains("kahve") || s.Contains("coffee") || s.Contains("latte") || s.Contains("espresso") || s.Contains("çay") || s.Contains("tea") || s.Contains("mocha") || s.Contains("salep"))
                return OurWorldIconId.FoodCoffee;
            if (s.Contains("soğuk su") || s.Contains("water") || s.Contains("gazoz") || s.Contains("kola") || s.Contains("limonata") || s.Contains("soda") || s.Contains("meyve suyu") || s.Contains("drink") || s.Contains("juice"))
                return OurWorldIconId.FoodDrink;
            if (s.Contains("pasta") || s.Contains("baklava") || s.Contains("tatlı") || s.Contains("dondurma") || s.Contains("cookie") || s.Contains("kurabiye") || s.Contains("cake") || s.Contains("waffle") || s.Contains("dessert") || s.Contains("çikolata"))
                return OurWorldIconId.FoodDessert;
            if (s.Contains("burger") || s.Contains("tost") || s.Contains("toast") || s.Contains("döner") || s.Contains("pizza") || s.Contains("kebap") || s.Contains("lahmacun") || s.Contains("sandviç") || s.Contains("sandwich") || s.Contains("köfte") || s.Contains("iskender") || s.Contains("wrap") || s.Contains("menü") || s.Contains("pide") || s.Contains("yemek") || s.Contains("zeytin") || s.Contains("sucuk"))
                return OurWorldIconId.FoodBurger;
            if (s.Contains("çilek") || s.Contains("strawb")) return OurWorldIconId.FarmStrawberry;
            if (s.Contains("domates") || s.Contains("tomato") || s.Contains("salça") || s.Contains("paste")) return OurWorldIconId.FarmTomato;
            if (s.Contains("biber") || s.Contains("pepper")) return OurWorldIconId.FarmPepper;
            if (s.Contains("ayçiç") || s.Contains("sunflower")) return OurWorldIconId.FarmSunflower;
            if (s.Contains("elma") || s.Contains("meyve") || s.Contains("fruit") || s.Contains("portakal") || s.Contains("muz") || s.Contains("apple") || s.Contains("vitamin"))
                return OurWorldIconId.FoodFruit;

            // Dairy / Farm / Animals
            if (s.Contains("süt") || s.Contains("yoğurt") || s.Contains("peynir") || s.Contains("milk") || s.Contains("yogurt") || s.Contains("cheese"))
                return OurWorldIconId.FarmDairy;
            if (s.Contains("reçel") || s.Contains("jam") || s.Contains("bal") || s.Contains("honey"))
                return OurWorldIconId.FarmJar;
            if (s.Contains("tavuk") || s.Contains("yumurta") || s.Contains("chicken") || s.Contains("egg"))
                return OurWorldIconId.FarmChicken;
            if (s.Contains("koyun") || s.Contains("yün") || s.Contains("sheep") || s.Contains("wool"))
                return OurWorldIconId.FarmSheep;
            if (s.Contains("inek") || s.Contains("cow")) return OurWorldIconId.FarmCow;
            if (s.Contains("sulama") || s.Contains("sprinkler")) return OurWorldIconId.FarmSprinkler;
            if (s.Contains("tohum") || s.Contains("seed") || s.Contains("fide")) return OurWorldIconId.ShopSeeds;
            if (s.Contains("traktör") || s.Contains("tractor") || s.Contains("biçerdöver") || s.Contains("harvester")) return OurWorldIconId.UiTractor;
            if (s.Contains("tohum") || s.Contains("seed") || s.Contains("hasat") || s.Contains("harvest") || s.Contains("sepet"))
                return OurWorldIconId.FarmBasket;

            // Auto & Garage
            if (s.Contains("turbo")) return OurWorldIconId.GarageTurbo;
            if (s.Contains("nitro") || s.Contains("nos")) return OurWorldIconId.GarageNitro;
            if (s.Contains("jant") || s.Contains("rim") || s.Contains("lastik") || s.Contains("tire")) return OurWorldIconId.GarageRim;
            if (s.Contains("rüzgarlık") || s.Contains("spoiler")) return OurWorldIconId.GarageSpoiler;
            if (s.Contains("tavan") || s.Contains("rack")) return OurWorldIconId.GarageRoofRack;
            if (s.Contains("far") || s.Contains("headlight") || s.Contains("xenon")) return OurWorldIconId.GarageHeadlight;
            if (s.Contains("süspansiyon") || s.Contains("susp")) return OurWorldIconId.GarageSuspension;
            if (s.Contains("yakıt") || s.Contains("fuel") || s.Contains("benzin")) return OurWorldIconId.GarageFuel;
            if (s.Contains("motosiklet") || s.Contains("motorcycle") || s.Contains("superbike")) return OurWorldIconId.CarMotorbike;
            if (s.Contains("tamir") || s.Contains("repair") || s.Contains("motor") || s.Contains("oto") || s.Contains("wrench") || s.Contains("yakıt") || s.Contains("fuel") || s.Contains("tesisat") || s.Contains("nalbur") || s.Contains("matkap") || s.Contains("anahtar") || s.Contains("boya") || s.Contains("musluk"))
                return OurWorldIconId.GarageWrench;

            // Fashion, Mall & Accessories
            if (s.Contains("gözlük") || s.Contains("sunglass")) return OurWorldIconId.StyleSunglasses;
            if (s.Contains("şapka") || s.Contains("cap") || s.Contains("bere")) return OurWorldIconId.StyleCap;
            if (s.Contains("ayakkabı") || s.Contains("shoe") || s.Contains("koşu") || s.Contains("sneaker")) return OurWorldIconId.StyleShoes;
            if (s.Contains("pantolon") || s.Contains("jeans") || s.Contains("pants")) return OurWorldIconId.StylePants;
            if (s.Contains("ceket") || s.Contains("mont") || s.Contains("parka") || s.Contains("jacket") || s.Contains("tişört") || s.Contains("gömlek") || s.Contains("kazak") || s.Contains("hoodie") || s.Contains("kıyafet"))
                return OurWorldIconId.StyleJacket;
            if (s.Contains("saç") || s.Contains("berber") || s.Contains("hair")) return OurWorldIconId.StyleHair;
            if (s.Contains("parfüm") || s.Contains("kozmetik") || s.Contains("krem") || s.Contains("perfume") || s.Contains("beauty") || s.Contains("bakım") || s.Contains("sabun"))
                return OurWorldIconId.ShopPerfume;
            if ((s.Contains("kol saati") || s.Contains("watch") || s.Contains("saat")) && !(s.Contains("saatlik") || s.Contains("kulesi"))) return OurWorldIconId.StyleWatch;
            if (s.Contains("porselen") || s.Contains("porcelain") || s.Contains("fincan") || s.Contains("vazo") || s.Contains("çini")) return OurWorldIconId.ShopPorcelain;
            if (s.Contains("telefon") || s.Contains("kulaklık") || s.Contains("akıllı") || s.Contains("phone") || s.Contains("tekno") || s.Contains("şarj") || s.Contains("saat") || s.Contains("watch"))
                return OurWorldIconId.ShopPhone;
            if (s.Contains("kitaplık") || s.Contains("bookshelf")) return OurWorldIconId.DecorBookshelf;
            if (s.Contains("kitap") || s.Contains("roman") || s.Contains("book") || s.Contains("defter") || s.Contains("dergi"))
                return OurWorldIconId.ShopBook;
            if (s.Contains("sinema") || s.Contains("bilet") || s.Contains("film") || s.Contains("ticket") || s.Contains("arcade") || s.Contains("jeton") || s.Contains("oyun"))
                return OurWorldIconId.ShopTicket;
            if (s.Contains("ilaç") || s.Contains("eczane") || s.Contains("ilk yardım") || s.Contains("sağlık") || s.Contains("med") || s.Contains("health") || s.Contains("ağrı") || s.Contains("bandaj"))
                return OurWorldIconId.ShopMedicine;

            // Sports & World
            if (s.Contains("tenis") || s.Contains("tennis") || s.Contains("kort")) return OurWorldIconId.SportTennis;
            if (s.Contains("futbol") || s.Contains("halı saha") || s.Contains("football") || s.Contains("gol")) return OurWorldIconId.SportFootball;
            if (s.Contains("basket") || s.Contains("streetball")) return OurWorldIconId.SportBasketball;
            if (s.Contains("voleybol") || s.Contains("volleyball")) return OurWorldIconId.SportVolleyball;
            if (s.Contains("özel dalış tüpü") || s.Contains("1-hour scuba") || s.Contains("special scuba") || s.Contains("pro scuba")) return OurWorldIconId.DiveSpecialTank;
            if (s.Contains("dalış") || s.Contains("zıpkın") || s.Contains("scuba") || s.Contains("dalgıç") || s.Contains("diving") || s.Contains("oksijen")) return OurWorldIconId.UiDive;
            if (s.Contains("yüzme") || s.Contains("havuz") || s.Contains("swim") || s.Contains("dalış")) return OurWorldIconId.SportSwimming;
            if (s.Contains("taktik") || s.Contains("arena") || s.Contains("4v4") || s.Contains("çatışma")) return OurWorldIconId.WeaponAk;
            if (s.Contains("taksi") || s.Contains("taxi")) return OurWorldIconId.UiTaxi;
            if (s.Contains("park sensör") || s.Contains("otopark") || s.Contains("vale") || s.Contains("valet") || s.Contains("parking")) return OurWorldIconId.UiParking;
            if (s.Contains("görev") || s.Contains("başarım") || s.Contains("xp") || s.Contains("saygınlık") || s.Contains("quest") || s.Contains("taksi") || s.Contains("taxi"))
                return OurWorldIconId.TrophyStar;
            if (s.Contains("polis") || s.Contains("zabıta") || s.Contains("devriye") || s.Contains("wanted") || s.Contains("ceza"))
                return OurWorldIconId.PoliceBadge;
            if (s.Contains("dolmuş") || s.Contains("minibüs") || s.Contains("dolmus") || s.Contains("minibus"))
                return OurWorldIconId.MinibusDolmus;
            if (s.Contains("metro") || s.Contains("m5") || s.Contains("istasyon") || s.Contains("tren"))
                return OurWorldIconId.MetroTrain;
            if (s.Contains("yarış") || s.Contains("drift") || s.Contains("race") || s.Contains("sprint"))
                return OurWorldIconId.RaceFlag;
            if (s.Contains("tekne") || s.Contains("sandal") || s.Contains("boat") || s.Contains("ada") || s.Contains("island"))
                return OurWorldIconId.Speedboat;
            if (s.Contains("dükkan") || s.Contains("işletme") || s.Contains("kafe") || s.Contains("döner") || s.Contains("yıkama") || s.Contains("business"))
                return OurWorldIconId.BusinessShop;
            if (s.Contains("villa") || s.Contains("emlak") || s.Contains("rezidans") || s.Contains("kira") || s.Contains("ahşap ev") || s.Contains("cabin"))
                return OurWorldIconId.RealEstateVilla;
            if (s.Contains("köpek") || s.Contains("dog") || s.Contains("kulübe") || s.Contains("pati"))
                return OurWorldIconId.PetDog;
            if (s.Contains("kedi") || s.Contains("cat") || s.Contains("pamuk"))
                return OurWorldIconId.PetCat;
            if (s.Contains("foto") || s.Contains("kamera") || s.Contains("photo") || s.Contains("camera"))
                return OurWorldIconId.CameraPhoto;
            if (s.Contains("parkur") || s.Contains("tırman") || s.Contains("çatı") || s.Contains("parkour"))
                return OurWorldIconId.ParkourBoot;
            if (s.Contains("dost") || s.Contains("komşu") || s.Contains("buluş") || s.Contains("rehber") || s.Contains("friend"))
                return OurWorldIconId.FriendsHeart;

            // Home Decor
            if ((s.Contains("balık") || s.Contains("fish") || s.Contains("olta") || s.Contains("yem")) && !s.Contains("akvaryum") && !s.Contains("aquarium")) return OurWorldIconId.UiFish;
            if (s.Contains("koltuk") || s.Contains("sofa") || s.Contains("kanepe")) return OurWorldIconId.DecorSofa;
            if (s.Contains("tv") || s.Contains("televizyon")) return OurWorldIconId.DecorTv;
            if (s.Contains("akvaryum") || s.Contains("aquarium") || s.Contains("balık") || s.Contains("fish")) return OurWorldIconId.DecorAquarium;
            if (s.Contains("halı") || s.Contains("kilim") || s.Contains("rug")) return OurWorldIconId.DecorRug;
            if (s.Contains("mangal") || s.Contains("barbekü") || s.Contains("grill") || s.Contains("bbq")) return OurWorldIconId.DecorMangal;

            return OurWorldIconId.GenericBag;
        }

        public static Sprite GetForText(string idOrName) => Get(ResolveIconIdForText(idOrName));

        /// <summary>
        /// Attaches a sleek dark-glass rounded icon badge onto the left side of any UI card/row/button.
        /// Returns the inner icon Image so callers can dynamically swap sprites on refresh.
        /// </summary>
        public static Image AttachLeftIconBadge(Transform cardParent, Sprite icon, float boxSize, float leftMargin, Color? accentBorder = null)
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject box = new GameObject("IconBadge", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(cardParent, false);
            RectTransform brt = (RectTransform)box.transform;
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(leftMargin, 0f);
            brt.sizeDelta = new Vector2(boxSize, boxSize);
            Image bg = OurWorldUiKit.ApplyRounded(box.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.055f, 0.085f, 0.145f, 0.94f));
            bg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(box.transform, OurWorldUiKit.SubCardOutlineSprite, accentBorder ?? new Color(1f, 1f, 1f, 0.16f));

            GameObject icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(box.transform, false);
            RectTransform irt = (RectTransform)icGo.transform;
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(6f, 6f);
            irt.offsetMax = new Vector2(-6f, -6f);
            Image img = icGo.GetComponent<Image>();
            img.sprite = icon;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Attaches a top-centered icon (without heavy box border) for vertical weapon/gear/recipe cards.
        /// </summary>
        public static Image AttachTopIcon(Transform cardParent, Sprite icon, Vector2 size, float topOffset)
        {
            GameObject icGo = new GameObject("TopIcon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(cardParent, false);
            RectTransform irt = (RectTransform)icGo.transform;
            irt.anchorMin = new Vector2(0.5f, 1f);
            irt.anchorMax = new Vector2(0.5f, 1f);
            irt.pivot = new Vector2(0.5f, 1f);
            irt.anchoredPosition = new Vector2(0f, -topOffset);
            irt.sizeDelta = size;
            Image img = icGo.GetComponent<Image>();
            img.sprite = icon;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        // =====================================================================
        // PROCEDURAL ANTI-ALIASED 2D CANVAS PAINTER (SHAPES + SHADING + GLOW)
        // =====================================================================

        private sealed class Canvas2D
        {
            public readonly int W;
            public readonly int H;
            public readonly Color[] Px;

            public Canvas2D(int w, int h)
            {
                W = w;
                H = h;
                Px = new Color[w * h];
            }

            public void Blend(int x, int y, Color c, float alpha)
            {
                if (x < 0 || x >= W || y < 0 || y >= H || alpha <= 0.001f) return;
                float a = Mathf.Clamp01(c.a * alpha);
                int idx = y * W + x;
                Color dst = Px[idx];
                float outA = a + dst.a * (1f - a);
                if (outA <= 0.0001f) return;
                Px[idx] = new Color(
                    (c.r * a + dst.r * dst.a * (1f - a)) / outA,
                    (c.g * a + dst.g * dst.a * (1f - a)) / outA,
                    (c.b * a + dst.b * dst.a * (1f - a)) / outA,
                    outA);
            }

            public void Rect(float x0, float y0, float x1, float y1, Color col, float r = 2f)
            {
                float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
                float hx = Mathf.Max(0.5f, Mathf.Abs(x1 - x0) * 0.5f);
                float hy = Mathf.Max(0.5f, Mathf.Abs(y1 - y0) * 0.5f);
                r = Mathf.Min(r, Mathf.Min(hx, hy));
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - hx - 2f));
                int maxX = Mathf.Min(W - 1, Mathf.CeilToInt(cx + hx + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - hy - 2f));
                int maxY = Mathf.Min(H - 1, Mathf.CeilToInt(cy + hy + 2f));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - cx) - (hx - r);
                    float dy = Mathf.Abs(y + 0.5f - cy) - (hy - r);
                    float d = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
                    float a = Mathf.Clamp01(0.65f - d);
                    if (a > 0f)
                    {
                        float shade = Mathf.Lerp(0.86f, 1.12f, Mathf.InverseLerp(cy - hy, cy + hy, y + 0.5f));
                        Blend(x, y, new Color(Mathf.Clamp01(col.r * shade), Mathf.Clamp01(col.g * shade), Mathf.Clamp01(col.b * shade), col.a), a);
                    }
                }
            }

            public void Circle(float cx, float cy, float rad, Color col)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rad - 2f));
                int maxX = Mathf.Min(W - 1, Mathf.CeilToInt(cx + rad + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - rad - 2f));
                int maxY = Mathf.Min(H - 1, Mathf.CeilToInt(cy + rad + 2f));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                    float a = Mathf.Clamp01(0.65f - d);
                    if (a > 0f)
                    {
                        float shade = Mathf.Lerp(0.85f, 1.15f, Mathf.InverseLerp(-rad, rad, dy - dx * 0.25f));
                        Blend(x, y, new Color(Mathf.Clamp01(col.r * shade), Mathf.Clamp01(col.g * shade), Mathf.Clamp01(col.b * shade), col.a), a);
                    }
                }
            }

            public void Ring(float cx, float cy, float rad, float halfThick, Color col)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(cx - rad - halfThick - 2f));
                int maxX = Mathf.Min(W - 1, Mathf.CeilToInt(cx + rad + halfThick + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(cy - rad - halfThick - 2f));
                int maxY = Mathf.Min(H - 1, Mathf.CeilToInt(cy + rad + halfThick + 2f));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - rad) - halfThick;
                    float a = Mathf.Clamp01(0.65f - d);
                    if (a > 0f) Blend(x, y, col, a);
                }
            }

            public void Capsule(float x0, float y0, float x1, float y1, float rad, Color col)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, x1) - rad - 2f));
                int maxX = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(x0, x1) + rad + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, y1) - rad - 2f));
                int maxY = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(y0, y1) + rad + 2f));
                float vx = x1 - x0, vy = y1 - y0;
                float lenSq = Mathf.Max(1e-4f, vx * vx + vy * vy);
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f - x0, py = y + 0.5f - y0;
                    float t = Mathf.Clamp01((px * vx + py * vy) / lenSq);
                    float dx = px - vx * t, dy = py - vy * t;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                    float a = Mathf.Clamp01(0.65f - d);
                    if (a > 0f) Blend(x, y, col, a);
                }
            }

            public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col)
            {
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - 2f));
                int maxX = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 2f));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - 2f));
                int maxY = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + 2f));

                static float Edge(Vector2 p, Vector2 v0, Vector2 v1) => (p.x - v0.x) * (v1.y - v0.y) - (p.y - v0.y) * (v1.x - v0.x);
                float area = Edge(c, a, b);
                if (Mathf.Abs(area) < 1e-4f) return;
                float sign = area > 0f ? 1f : -1f;
                float l0 = Mathf.Max(1f, (b - a).magnitude);
                float l1 = Mathf.Max(1f, (c - b).magnitude);
                float l2 = Mathf.Max(1f, (a - c).magnitude);

                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d0 = Edge(p, a, b) * sign / l0;
                    float d1 = Edge(p, b, c) * sign / l1;
                    float d2 = Edge(p, c, a) * sign / l2;
                    float minD = Mathf.Min(d0, Mathf.Min(d1, d2));
                    float alpha = Mathf.Clamp01(minD + 0.65f);
                    if (alpha > 0f) Blend(x, y, col, alpha);
                }
            }

            public Sprite ToSprite(string name)
            {
                Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, mipChain: false)
                {
                    name = name,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                tex.SetPixels(Px);
                tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
                return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            }
        }

        private static Sprite BuildIcon(OurWorldIconId id)
        {
            // Wide 192x96 canvas for weapons & vehicles so side-profile silhouettes look razor-sharp!
            bool isWide = (id >= OurWorldIconId.WeaponPistol && id <= OurWorldIconId.WeaponAwp) ||
                          (id >= OurWorldIconId.CarSedan && id <= OurWorldIconId.CarSupercar);
            Canvas2D c = isWide ? new Canvas2D(192, 96) : new Canvas2D(96, 96);

            Color steel = new Color(0.76f, 0.82f, 0.88f);
            Color steelDark = new Color(0.32f, 0.38f, 0.46f);
            Color gunMetal = new Color(0.54f, 0.60f, 0.68f);
            Color wood = new Color(0.74f, 0.45f, 0.22f);
            Color woodDark = new Color(0.48f, 0.26f, 0.12f);
            Color olive = new Color(0.36f, 0.54f, 0.34f);
            Color gold = new Color(0.98f, 0.78f, 0.26f);
            Color teal = new Color(0.20f, 0.86f, 0.78f);
            Color sky = new Color(0.32f, 0.76f, 1.0f);
            Color red = new Color(0.94f, 0.28f, 0.24f);
            Color orange = new Color(0.98f, 0.56f, 0.18f);
            Color cream = new Color(0.96f, 0.93f, 0.86f);
            Color green = new Color(0.34f, 0.80f, 0.40f);
            Color pink = new Color(0.95f, 0.42f, 0.64f);

            switch (id)
            {
                // ======================== CS:GO WEAPONS (192x96) ========================
                case OurWorldIconId.WeaponPistol:
                    c.Capsule(64, 52, 52, 16, 11, steelDark);          // angled grip
                    c.Rect(50, 12, 68, 19, gold, 2);                   // gold magwell
                    c.Rect(52, 50, 146, 70, steel, 4);                 // slide
                    c.Rect(60, 44, 142, 54, gunMetal, 2);              // lower frame
                    c.Rect(142, 56, 154, 65, steelDark, 2);            // muzzle
                    c.Ring(82, 40, 10, 2.2f, steelDark);               // trigger guard
                    c.Rect(56, 70, 64, 75, teal, 1);                   // rear sight
                    c.Rect(136, 70, 142, 75, teal, 1);                 // front tritium sight
                    break;

                case OurWorldIconId.WeaponShotgun:
                    c.Tri(new Vector2(14, 24), new Vector2(56, 46), new Vector2(16, 48), wood); // stock
                    c.Rect(12, 24, 20, 48, steelDark, 2);              // buttpad
                    c.Capsule(52, 44, 68, 52, 7, wood);                // stock neck
                    c.Rect(64, 46, 106, 62, steel, 3);                 // receiver
                    c.Rect(102, 55, 182, 63, gunMetal, 2);             // long barrel
                    c.Rect(102, 47, 158, 53, steelDark, 2);            // mag tube
                    c.Rect(114, 42, 148, 54, wood, 4);                 // walnut pump forend
                    c.Circle(180, 65, 3, red);                         // fiber-optic bead
                    c.Ring(82, 39, 7, 2f, steelDark);
                    break;

                case OurWorldIconId.WeaponSmg:
                    c.Rect(24, 48, 54, 58, steelDark, 3);              // compact wire stock
                    c.Rect(20, 38, 28, 60, steelDark, 2);
                    c.Rect(50, 44, 134, 66, gunMetal, 4);              // compact receiver
                    c.Capsule(72, 46, 64, 16, 8, steelDark);           // grip + mag
                    c.Rect(60, 8, 70, 22, steel, 2);                   // extended mag
                    c.Capsule(118, 44, 122, 24, 5, steelDark);         // vertical foregrip
                    c.Rect(132, 52, 166, 60, steel, 2);                // barrel + flash hider
                    c.Rect(82, 66, 104, 78, steelDark, 3);             // holo optic
                    c.Circle(93, 72, 3, red);
                    break;

                case OurWorldIconId.WeaponAk:
                    c.Tri(new Vector2(10, 24), new Vector2(54, 48), new Vector2(12, 52), wood); // iconic AK wood stock
                    c.Rect(50, 44, 114, 62, steel, 3);                 // stamped steel receiver
                    c.Capsule(64, 44, 56, 20, 7, woodDark);            // pistol grip
                    // Iconic curved banana magazine!
                    c.Capsule(92, 44, 102, 24, 7.5f, wood);
                    c.Capsule(102, 24, 116, 10, 7.5f, woodDark);
                    c.Rect(112, 45, 148, 59, wood, 3);                 // wooden handguard
                    c.Rect(114, 59, 146, 65, steelDark, 2);            // gas tube
                    c.Rect(146, 52, 182, 58, gunMetal, 2);             // barrel
                    c.Rect(172, 56, 178, 70, steel, 1);                // front sight post
                    break;

                case OurWorldIconId.WeaponM4S:
                    c.Rect(12, 36, 36, 58, steelDark, 4);              // tactical stock
                    c.Rect(34, 48, 56, 56, gunMetal, 2);               // buffer tube
                    c.Rect(52, 44, 108, 63, steel, 3);                 // upper/lower receiver
                    c.Capsule(64, 44, 56, 20, 7, steelDark);           // grip
                    c.Capsule(90, 44, 96, 16, 7, gunMetal);            // straight 25-rd mag
                    c.Rect(106, 47, 144, 60, steelDark, 3);            // M-LOK rail
                    c.Rect(144, 49, 184, 59, teal, 4);                 // iconic long tactical suppressor!
                    c.Rect(74, 63, 102, 76, steelDark, 3);             // holo optic
                    c.Circle(88, 70, 3, sky);
                    break;

                case OurWorldIconId.WeaponAwp:
                    c.Rect(8, 30, 56, 52, olive, 5);                   // thumbhole sniper stock
                    c.Rect(20, 36, 38, 44, new Color(0.08f, 0.11f, 0.16f), 3);
                    c.Rect(52, 40, 126, 56, olive, 4);                 // green chassis
                    c.Rect(84, 24, 104, 42, steelDark, 2);             // sniper mag
                    c.Rect(124, 47, 184, 54, steel, 2);                // long free-float barrel
                    c.Rect(176, 45, 188, 56, steelDark, 2);            // muzzle brake
                    c.Capsule(124, 42, 138, 22, 2.5f, gunMetal);       // bipod leg
                    // Big 8x Scope on top!
                    c.Rect(62, 62, 124, 72, steelDark, 3);
                    c.Rect(56, 60, 70, 75, steel, 3);
                    c.Rect(114, 59, 132, 76, steel, 3);
                    c.Circle(128, 68, 4, sky);
                    break;

                // ======================== TACTICAL GEAR & UTILITY (96x96) ========================
                case OurWorldIconId.ArmorVest:
                    c.Rect(22, 16, 74, 72, sky, 10);
                    c.Rect(34, 64, 62, 82, new Color(0.06f, 0.10f, 0.16f), 6); // collar cutout
                    c.Rect(28, 28, 68, 58, new Color(0.14f, 0.42f, 0.72f), 6); // Kevlar plate
                    c.Rect(34, 38, 62, 44, steel, 2);
                    c.Rect(34, 49, 62, 54, steel, 2);
                    break;

                case OurWorldIconId.ArmorHelmet:
                    c.Circle(48, 62, 22, sky);                         // ballistic helmet dome
                    c.Rect(24, 50, 72, 62, new Color(0.14f, 0.44f, 0.76f), 5);
                    c.Rect(26, 14, 70, 44, steel, 8);                  // vest below
                    c.Rect(34, 22, 62, 36, sky, 4);
                    break;

                case OurWorldIconId.GrenadeHe:
                    c.Circle(48, 40, 24, olive);
                    c.Rect(30, 36, 66, 44, new Color(0.20f, 0.32f, 0.18f), 2);
                    c.Rect(40, 62, 56, 76, steel, 3);                  // fuse neck
                    c.Capsule(54, 72, 70, 56, 3.5f, gold);             // safety spoon
                    c.Ring(34, 72, 8, 2.2f, gold);                     // pull pin ring!
                    break;

                case OurWorldIconId.GrenadeSmoke:
                    c.Circle(34, 68, 16, new Color(0.84f, 0.88f, 0.92f, 0.92f));
                    c.Circle(56, 72, 18, new Color(0.92f, 0.95f, 0.98f, 0.92f));
                    c.Circle(66, 58, 13, new Color(0.76f, 0.82f, 0.88f, 0.90f));
                    c.Rect(34, 14, 62, 58, gunMetal, 6);               // canister
                    c.Rect(34, 32, 62, 44, teal, 2);                   // smoke band
                    c.Rect(42, 56, 54, 64, steel, 2);
                    break;

                case OurWorldIconId.GrenadeFlash:
                    c.Tri(new Vector2(48, 90), new Vector2(40, 60), new Vector2(56, 60), gold);
                    c.Tri(new Vector2(84, 58), new Vector2(56, 50), new Vector2(56, 66), gold);
                    c.Tri(new Vector2(12, 58), new Vector2(40, 50), new Vector2(40, 66), gold);
                    c.Circle(48, 58, 14, Color.white);
                    c.Rect(36, 12, 60, 48, steel, 6);
                    c.Rect(36, 26, 60, 34, sky, 2);
                    break;

                case OurWorldIconId.BombC4:
                    c.Rect(14, 20, 82, 72, olive, 8);
                    c.Rect(24, 30, 54, 62, steelDark, 4);              // keypad
                    c.Rect(58, 44, 76, 62, new Color(0.10f, 0.16f, 0.12f), 3);
                    c.Circle(67, 53, 6, red);                          // blinking LED
                    c.Capsule(22, 72, 74, 72, 3, orange);              // wires
                    break;

                case OurWorldIconId.CamFps:
                    c.Ring(48, 48, 28, 4, sky);
                    c.Rect(46, 14, 50, 34, sky, 1);
                    c.Rect(46, 62, 50, 82, sky, 1);
                    c.Rect(14, 46, 34, 50, sky, 1);
                    c.Rect(62, 46, 82, 50, sky, 1);
                    c.Circle(48, 48, 6, red);
                    break;

                case OurWorldIconId.StanceCrouch:
                    c.Circle(52, 72, 11, cream);
                    c.Capsule(50, 58, 40, 38, 7, sky);
                    c.Capsule(40, 38, 62, 30, 6, steel);
                    c.Capsule(62, 30, 54, 14, 6, steel);
                    c.Capsule(40, 38, 26, 18, 6, steelDark);
                    break;

                case OurWorldIconId.ActionJump:
                    c.Tri(new Vector2(48, 84), new Vector2(24, 50), new Vector2(72, 50), teal);
                    c.Rect(38, 16, 58, 54, teal, 4);
                    break;

                case OurWorldIconId.ActionReload:
                    c.Ring(48, 48, 26, 5, gold);
                    c.Tri(new Vector2(78, 52), new Vector2(60, 66), new Vector2(62, 38), gold);
                    break;

                // ======================== HOME DECOR (96x96) ========================
                case OurWorldIconId.DecorSofa:
                    c.Rect(14, 34, 82, 68, teal, 10);                  // backrest
                    c.Rect(10, 22, 86, 44, new Color(0.10f, 0.62f, 0.58f), 8); // cushions
                    c.Rect(10, 24, 22, 54, teal, 5);                   // left arm
                    c.Rect(74, 24, 86, 54, teal, 5);                   // right arm
                    c.Rect(18, 14, 26, 24, woodDark, 2);
                    c.Rect(70, 14, 78, 24, woodDark, 2);
                    break;

                case OurWorldIconId.DecorTv:
                    c.Rect(10, 32, 86, 78, steelDark, 6);
                    c.Rect(16, 38, 80, 72, sky, 3);
                    c.Rect(42, 22, 54, 34, steel, 2);
                    c.Rect(28, 16, 68, 24, wood, 3);
                    break;

                case OurWorldIconId.DecorAquarium:
                    c.Rect(12, 18, 84, 76, new Color(0.14f, 0.66f, 0.88f), 8);
                    c.Rect(12, 18, 84, 30, gold, 4);                   // sand bottom
                    c.Circle(44, 50, 10, orange);                      // goldfish
                    c.Tri(new Vector2(24, 50), new Vector2(36, 58), new Vector2(36, 42), orange);
                    c.Circle(66, 60, 6, gold);                         // bubble/fish
                    c.Circle(62, 42, 4, cream);
                    break;

                case OurWorldIconId.DecorBookshelf:
                    c.Rect(18, 12, 78, 84, wood, 6);
                    c.Rect(24, 60, 72, 78, woodDark, 2);
                    c.Rect(24, 36, 72, 54, woodDark, 2);
                    c.Rect(28, 62, 38, 76, red, 1);
                    c.Rect(40, 62, 50, 76, sky, 1);
                    c.Rect(52, 62, 64, 76, gold, 1);
                    c.Rect(28, 38, 42, 52, green, 1);
                    c.Rect(45, 38, 58, 52, orange, 1);
                    break;

                case OurWorldIconId.DecorRug:
                    c.Rect(12, 20, 84, 76, red, 6);
                    c.Rect(20, 28, 76, 68, gold, 4);
                    c.Rect(28, 36, 68, 60, teal, 3);
                    c.Tri(new Vector2(48, 58), new Vector2(36, 48), new Vector2(60, 48), cream);
                    c.Tri(new Vector2(48, 38), new Vector2(36, 48), new Vector2(60, 48), cream);
                    break;

                case OurWorldIconId.DecorMangal:
                    c.Rect(16, 42, 80, 66, steelDark, 5);              // grill box
                    c.Rect(22, 56, 74, 66, orange, 3);                 // glowing embers
                    c.Circle(36, 74, 8, red);
                    c.Circle(52, 78, 10, gold);
                    c.Circle(64, 72, 7, orange);
                    c.Capsule(24, 42, 18, 14, 3.5f, steel);
                    c.Capsule(72, 42, 78, 14, 3.5f, steel);
                    break;

                // ======================== AUTO GARAGE (96x96) ========================
                case OurWorldIconId.GarageRim:
                    c.Circle(48, 48, 36, steelDark);
                    c.Ring(48, 48, 25, 4, steel);
                    c.Circle(48, 48, 8, gold);
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * Mathf.PI * 2f / 5f;
                        c.Capsule(48, 48, 48 + Mathf.Cos(a) * 24f, 48 + Mathf.Sin(a) * 24f, 3.5f, steel);
                    }
                    break;

                case OurWorldIconId.GarageSpoiler:
                    c.Rect(10, 56, 86, 70, red, 6);
                    c.Tri(new Vector2(10, 54), new Vector2(18, 76), new Vector2(22, 54), steelDark);
                    c.Tri(new Vector2(86, 54), new Vector2(78, 76), new Vector2(74, 54), steelDark);
                    c.Rect(28, 26, 36, 58, steel, 3);
                    c.Rect(60, 26, 68, 58, steel, 3);
                    break;

                case OurWorldIconId.GarageRoofRack:
                    c.Rect(14, 44, 82, 68, steelDark, 10);
                    c.Rect(22, 50, 74, 62, orange, 5);
                    c.Rect(18, 34, 78, 42, steel, 3);
                    c.Rect(26, 24, 32, 38, steel, 2);
                    c.Rect(64, 24, 70, 38, steel, 2);
                    break;

                case OurWorldIconId.GarageHeadlight:
                    c.Tri(new Vector2(36, 48), new Vector2(88, 76), new Vector2(88, 20), new Color(0.55f, 0.90f, 1f, 0.85f));
                    c.Circle(30, 48, 18, sky);
                    c.Circle(30, 48, 10, Color.white);
                    break;

                case OurWorldIconId.GarageTurbo:
                    c.Circle(46, 48, 26, steel);
                    c.Circle(46, 48, 12, orange);
                    c.Rect(46, 58, 82, 74, gunMetal, 4);
                    c.Rect(14, 24, 42, 38, steelDark, 4);
                    break;

                case OurWorldIconId.GarageSuspension:
                    c.Rect(42, 14, 54, 82, steel, 3);
                    for (int k = 0; k < 4; k++)
                        c.Capsule(28, 24 + k * 14, 68, 32 + k * 14, 4.5f, red);
                    c.Rect(32, 12, 64, 22, gold, 3);
                    c.Rect(32, 74, 64, 84, gold, 3);
                    break;

                case OurWorldIconId.GarageNitro:
                    c.Rect(32, 16, 64, 68, sky, 12);
                    c.Rect(42, 66, 54, 78, steel, 3);
                    c.Rect(36, 76, 60, 84, red, 3);
                    c.Tri(new Vector2(48, 56), new Vector2(38, 34), new Vector2(58, 34), gold);
                    break;

                case OurWorldIconId.GarageWrench:
                    c.Capsule(24, 22, 66, 64, 8, steel);
                    c.Circle(70, 68, 16, steel);
                    c.Circle(76, 74, 8, new Color(0.06f, 0.09f, 0.15f));
                    c.Circle(22, 20, 10, orange);
                    break;

                // ======================== FARM & WORKSHOP (96x96) ========================
                case OurWorldIconId.FarmSunflower:
                    c.Rect(44, 12, 52, 48, green, 3);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4f;
                        c.Circle(48 + Mathf.Cos(a) * 20f, 58 + Mathf.Sin(a) * 20f, 9f, gold);
                    }
                    c.Circle(48, 58, 13, woodDark);
                    break;

                case OurWorldIconId.FarmTomato:
                    c.Circle(48, 44, 28, red);
                    c.Circle(38, 54, 7, new Color(1f, 0.65f, 0.60f));
                    c.Tri(new Vector2(48, 82), new Vector2(36, 68), new Vector2(60, 68), green);
                    c.Rect(45, 70, 51, 84, green, 2);
                    break;

                case OurWorldIconId.FarmPepper:
                    c.Capsule(38, 66, 56, 22, 15, green);
                    c.Capsule(52, 34, 60, 18, 10, green);
                    c.Rect(34, 72, 44, 84, wood, 3);
                    break;

                case OurWorldIconId.FarmStrawberry:
                    c.Tri(new Vector2(48, 14), new Vector2(20, 62), new Vector2(76, 62), red);
                    c.Circle(36, 56, 16, red);
                    c.Circle(60, 56, 16, red);
                    c.Rect(28, 66, 68, 78, green, 5);
                    c.Circle(40, 48, 2.5f, gold);
                    c.Circle(56, 46, 2.5f, gold);
                    c.Circle(48, 32, 2.5f, gold);
                    break;

                case OurWorldIconId.FarmChicken:
                    c.Circle(46, 42, 24, cream);
                    c.Circle(62, 62, 13, cream);
                    c.Circle(60, 76, 6, red);
                    c.Tri(new Vector2(82, 60), new Vector2(72, 66), new Vector2(72, 54), orange);
                    c.Circle(65, 65, 2.5f, steelDark);
                    break;

                case OurWorldIconId.FarmSheep:
                    c.Circle(36, 48, 16, cream);
                    c.Circle(56, 48, 16, cream);
                    c.Circle(46, 60, 16, cream);
                    c.Circle(46, 38, 15, cream);
                    c.Circle(68, 52, 11, steelDark);
                    c.Rect(30, 16, 38, 34, steelDark, 2);
                    c.Rect(54, 16, 62, 34, steelDark, 2);
                    break;

                case OurWorldIconId.FarmCow:
                    c.Rect(20, 26, 76, 68, cream, 14);
                    c.Circle(32, 56, 10, steelDark);
                    c.Rect(26, 20, 70, 38, pink, 10);
                    c.Circle(38, 29, 3, woodDark);
                    c.Circle(58, 29, 3, woodDark);
                    c.Tri(new Vector2(20, 78), new Vector2(26, 66), new Vector2(36, 68), gold);
                    c.Tri(new Vector2(76, 78), new Vector2(70, 66), new Vector2(60, 68), gold);
                    break;

                case OurWorldIconId.FarmSprinkler:
                    c.Rect(42, 14, 54, 48, steel, 3);
                    c.Rect(28, 44, 68, 54, teal, 4);
                    c.Circle(26, 68, 6, sky);
                    c.Circle(48, 78, 7, sky);
                    c.Circle(70, 68, 6, sky);
                    c.Circle(16, 56, 4, sky);
                    c.Circle(80, 56, 4, sky);
                    break;

                case OurWorldIconId.FarmDairy:
                    c.Rect(20, 18, 52, 66, cream, 8);
                    c.Rect(26, 64, 46, 78, sky, 4);
                    c.Tri(new Vector2(46, 20), new Vector2(84, 20), new Vector2(80, 52), gold);
                    c.Circle(68, 30, 4, orange);
                    break;

                case OurWorldIconId.FarmJar:
                    c.Rect(26, 16, 70, 66, red, 12);
                    c.Rect(28, 66, 68, 80, gold, 4);
                    c.Rect(34, 34, 62, 50, cream, 4);
                    break;

                case OurWorldIconId.FarmBasket:
                    c.Rect(16, 18, 80, 54, wood, 10);
                    c.Ring(48, 54, 24, 4, woodDark);
                    c.Circle(34, 56, 10, red);
                    c.Circle(50, 60, 11, gold);
                    c.Circle(64, 56, 10, green);
                    break;

                // ======================== SHOPS, MALL, BACKPACK & STYLE (96x96) ========================
                case OurWorldIconId.FoodSimit:
                    c.Ring(48, 48, 26, 10, orange);
                    c.Ring(48, 48, 26, 4, gold);
                    break;

                case OurWorldIconId.FoodBurger:
                    c.Circle(48, 54, 26, orange);
                    c.Rect(16, 20, 80, 52, new Color(0.06f, 0.09f, 0.14f), 0); // trim bottom of top bun
                    c.Rect(18, 46, 78, 56, green, 4);
                    c.Rect(18, 34, 78, 46, woodDark, 5);
                    c.Rect(20, 20, 76, 34, orange, 7);
                    break;

                case OurWorldIconId.FoodFruit:
                    c.Circle(42, 42, 22, red);
                    c.Circle(56, 42, 22, red);
                    c.Rect(46, 62, 52, 78, wood, 2);
                    c.Circle(60, 72, 9, green);
                    break;

                case OurWorldIconId.FoodCoffee:
                    c.Rect(22, 18, 66, 60, cream, 8);
                    c.Ring(68, 40, 11, 4, cream);
                    c.Rect(26, 48, 62, 58, woodDark, 3);
                    c.Capsule(36, 68, 38, 82, 3, new Color(1f, 1f, 1f, 0.7f));
                    c.Capsule(52, 68, 54, 84, 3, new Color(1f, 1f, 1f, 0.7f));
                    break;

                case OurWorldIconId.FoodDrink:
                    c.Rect(32, 14, 64, 60, sky, 8);
                    c.Rect(38, 60, 58, 76, cream, 3);
                    c.Rect(36, 74, 60, 84, red, 3);
                    c.Rect(32, 30, 64, 44, Color.white, 2);
                    break;

                case OurWorldIconId.FoodDessert:
                    c.Tri(new Vector2(18, 24), new Vector2(80, 24), new Vector2(76, 64), pink);
                    c.Rect(18, 22, 62, 44, cream, 4);
                    c.Rect(18, 42, 62, 50, gold, 3);
                    c.Circle(58, 66, 9, red);
                    break;

                case OurWorldIconId.ShopMedicine:
                    c.Rect(16, 20, 80, 72, cream, 10);
                    c.Rect(36, 70, 60, 82, steel, 4);
                    c.Rect(41, 30, 55, 62, red, 2);
                    c.Rect(32, 39, 64, 53, red, 2);
                    break;

                case OurWorldIconId.ShopBook:
                    c.Rect(16, 18, 48, 78, sky, 5);
                    c.Rect(48, 18, 80, 78, teal, 5);
                    c.Rect(22, 24, 45, 72, cream, 2);
                    c.Rect(51, 24, 74, 72, cream, 2);
                    break;

                case OurWorldIconId.ShopPhone:
                    c.Rect(26, 12, 70, 84, steelDark, 10);
                    c.Rect(32, 22, 64, 76, sky, 4);
                    c.Circle(48, 17, 3, cream);
                    break;

                case OurWorldIconId.ShopPerfume:
                    c.Rect(26, 16, 70, 60, pink, 10);
                    c.Rect(38, 60, 58, 72, gold, 3);
                    c.Rect(34, 72, 62, 84, cream, 4);
                    c.Rect(34, 32, 62, 48, cream, 3);
                    break;

                case OurWorldIconId.ShopTicket:
                    c.Rect(12, 26, 84, 70, gold, 8);
                    c.Circle(12, 48, 9, new Color(0.06f, 0.09f, 0.14f));
                    c.Circle(84, 48, 9, new Color(0.06f, 0.09f, 0.14f));
                    c.Rect(34, 34, 62, 62, orange, 4);
                    break;

                case OurWorldIconId.StyleJacket:
                case OurWorldIconId.StyleJacketPlain:
                    c.Rect(26, 16, 70, 74, cream, 8);
                    c.Capsule(26, 66, 14, 30, 9, cream);
                    c.Capsule(70, 66, 82, 30, 9, cream);
                    c.Rect(45, 16, 51, 72, steelDark, 1);
                    break;

                case OurWorldIconId.StylePants:
                    c.Rect(24, 54, 72, 82, cream, 5);
                    c.Rect(24, 14, 44, 58, cream, 4);
                    c.Rect(52, 14, 72, 58, cream, 4);
                    c.Rect(24, 72, 72, 80, steel, 2);
                    break;

                case OurWorldIconId.StyleShoes:
                    c.Rect(14, 24, 82, 36, cream, 5);
                    c.Rect(18, 34, 56, 62, red, 10);
                    c.Tri(new Vector2(54, 58), new Vector2(82, 34), new Vector2(54, 34), red);
                    break;

                case OurWorldIconId.StyleSunglasses:
                    c.Rect(10, 38, 44, 62, steelDark, 8);
                    c.Rect(52, 38, 86, 62, steelDark, 8);
                    c.Rect(40, 52, 56, 58, gold, 2);
                    c.Rect(16, 44, 38, 56, sky, 4);
                    c.Rect(58, 44, 80, 56, sky, 4);
                    break;

                case OurWorldIconId.StyleCap:
                    c.Circle(46, 48, 24, orange);
                    c.Rect(16, 20, 80, 44, new Color(0.06f, 0.09f, 0.14f), 0);
                    c.Rect(20, 38, 84, 48, orange, 5);
                    break;

                case OurWorldIconId.StyleHair:
                    c.Circle(48, 52, 26, cream);
                    c.Circle(38, 66, 13, cream);
                    c.Circle(58, 64, 13, cream);
                    c.Circle(48, 36, 14, new Color(0.82f, 0.72f, 0.64f));
                    break;

                case OurWorldIconId.SportTennis:
                    c.Ring(56, 58, 22, 4, gold);
                    c.Capsule(40, 42, 18, 20, 5, wood);
                    c.Circle(28, 66, 10, new Color(0.76f, 0.96f, 0.22f));
                    break;

                case OurWorldIconId.SportFootball:
                    c.Circle(48, 48, 30, cream);
                    c.Circle(48, 48, 10, steelDark);
                    c.Circle(48, 72, 7, steelDark);
                    c.Circle(26, 54, 7, steelDark);
                    c.Circle(70, 54, 7, steelDark);
                    c.Circle(34, 28, 7, steelDark);
                    c.Circle(62, 28, 7, steelDark);
                    break;

                case OurWorldIconId.SportBasketball:
                    c.Circle(48, 48, 30, orange);
                    c.Rect(18, 46, 78, 50, steelDark, 1);
                    c.Rect(46, 18, 50, 78, steelDark, 1);
                    c.Ring(48, 48, 30, 2, steelDark);
                    break;

                case OurWorldIconId.SportVolleyball:
                    c.Circle(48, 48, 30, cream);
                    c.Capsule(22, 54, 74, 54, 3, sky);
                    c.Capsule(26, 36, 70, 62, 3, gold);
                    c.Ring(48, 48, 30, 2, steel);
                    break;

                case OurWorldIconId.SportSwimming:
                    c.Capsule(14, 30, 82, 30, 6, sky);
                    c.Capsule(14, 18, 82, 18, 5, teal);
                    c.Circle(62, 60, 10, gold);
                    c.Capsule(28, 44, 54, 54, 6, cream);
                    c.Capsule(54, 54, 74, 44, 5, cream);
                    break;

                case OurWorldIconId.TrophyStar:
                    c.Rect(28, 44, 68, 78, gold, 8);
                    c.Ring(24, 62, 9, 3, gold);
                    c.Ring(72, 62, 9, 3, gold);
                    c.Rect(42, 26, 54, 46, gold, 2);
                    c.Rect(30, 16, 66, 28, wood, 4);
                    c.Circle(48, 62, 7, cream);
                    break;

                // ======================== DEALERSHIP VEHICLES (192x96) ========================
                case OurWorldIconId.CarSedan:
                    c.Rect(20, 26, 172, 52, cream, 10);
                    c.Tri(new Vector2(46, 50), new Vector2(68, 74), new Vector2(130, 74), cream);
                    c.Tri(new Vector2(46, 50), new Vector2(130, 74), new Vector2(146, 50), cream);
                    c.Rect(68, 54, 126, 69, sky, 5);
                    c.Circle(52, 26, 16, steelDark); c.Circle(52, 26, 8, steel);
                    c.Circle(142, 26, 16, steelDark); c.Circle(142, 26, 8, steel);
                    c.Rect(164, 38, 174, 46, gold, 2);
                    break;

                case OurWorldIconId.CarSuv:
                    c.Rect(18, 28, 174, 56, cream, 9);
                    c.Rect(34, 52, 146, 80, cream, 10);
                    c.Rect(44, 58, 134, 74, sky, 4);
                    c.Circle(52, 26, 18, steelDark); c.Circle(52, 26, 9, steel);
                    c.Circle(144, 26, 18, steelDark); c.Circle(144, 26, 9, steel);
                    c.Rect(166, 42, 176, 52, gold, 2);
                    break;

                case OurWorldIconId.CarPickup:
                    c.Rect(16, 28, 176, 54, cream, 8);
                    c.Rect(78, 52, 140, 78, cream, 8);
                    c.Rect(88, 58, 132, 72, sky, 4);
                    c.Rect(22, 52, 76, 58, steelDark, 2);
                    c.Circle(50, 26, 18, steelDark); c.Circle(50, 26, 9, steel);
                    c.Circle(144, 26, 18, steelDark); c.Circle(144, 26, 9, steel);
                    c.Rect(168, 40, 178, 50, gold, 2);
                    break;

                case OurWorldIconId.CarCoupe:
                    c.Rect(16, 24, 178, 46, cream, 10);
                    c.Tri(new Vector2(44, 44), new Vector2(76, 68), new Vector2(132, 66), cream);
                    c.Tri(new Vector2(44, 44), new Vector2(132, 66), new Vector2(154, 44), cream);
                    c.Rect(74, 48, 128, 62, sky, 5);
                    c.Rect(16, 46, 36, 56, steelDark, 2); // rear wing
                    c.Circle(52, 24, 16, steelDark); c.Circle(52, 24, 9, gold);
                    c.Circle(144, 24, 16, steelDark); c.Circle(144, 24, 9, gold);
                    break;

                case OurWorldIconId.CarSupercar:
                    c.Tri(new Vector2(14, 24), new Vector2(184, 24), new Vector2(174, 42), cream);
                    c.Tri(new Vector2(14, 24), new Vector2(174, 42), new Vector2(22, 46), cream);
                    c.Tri(new Vector2(54, 44), new Vector2(88, 66), new Vector2(142, 56), cream);
                    c.Tri(new Vector2(54, 44), new Vector2(142, 56), new Vector2(154, 42), cream);
                    c.Rect(82, 46, 134, 58, sky, 5);
                    c.Rect(12, 46, 42, 58, steelDark, 2); // GT wing
                    c.Circle(52, 24, 16, steelDark); c.Circle(52, 24, 9, teal);
                    c.Circle(146, 24, 16, steelDark); c.Circle(146, 24, 9, teal);
                    break;

                // ======================== OPEN-WORLD SANDBOX ICONS ========================
                case OurWorldIconId.PoliceBadge:
                    c.Rect(22, 34, 74, 78, sky, 10);
                    c.Tri(new Vector2(22, 38), new Vector2(74, 38), new Vector2(48, 12), sky);
                    c.Circle(48, 52, 14, gold);
                    c.Circle(48, 52, 6, cream);
                    break;

                case OurWorldIconId.MinibusDolmus:
                    c.Rect(12, 26, 84, 68, cream, 9);
                    c.Rect(12, 26, 84, 44, sky, 4);
                    c.Rect(20, 48, 42, 62, steelDark, 3);
                    c.Rect(46, 48, 76, 62, steelDark, 3);
                    c.Circle(28, 24, 9, steelDark); c.Circle(28, 24, 4, steel);
                    c.Circle(68, 24, 9, steelDark); c.Circle(68, 24, 4, steel);
                    c.Rect(34, 68, 62, 76, gold, 3);
                    break;

                case OurWorldIconId.MetroTrain:
                    c.Rect(20, 22, 76, 82, red, 12);
                    c.Rect(28, 46, 68, 72, sky, 6);
                    c.Circle(32, 32, 5, gold);
                    c.Circle(64, 32, 5, gold);
                    c.Capsule(24, 14, 72, 14, 3, steel);
                    break;

                case OurWorldIconId.RaceFlag:
                    c.Rect(18, 14, 24, 82, steel, 2);
                    c.Rect(24, 46, 78, 80, cream, 3);
                    c.Rect(24, 63, 42, 80, steelDark, 0);
                    c.Rect(60, 63, 78, 80, steelDark, 0);
                    c.Rect(42, 46, 60, 63, steelDark, 0);
                    break;

                case OurWorldIconId.Speedboat:
                    c.Capsule(10, 24, 86, 24, 5, sky);
                    c.Tri(new Vector2(14, 34), new Vector2(84, 34), new Vector2(72, 24), cream);
                    c.Tri(new Vector2(14, 34), new Vector2(72, 24), new Vector2(24, 24), cream);
                    c.Rect(22, 34, 66, 46, teal, 4);
                    c.Tri(new Vector2(36, 46), new Vector2(54, 62), new Vector2(68, 46), sky);
                    break;

                case OurWorldIconId.BusinessShop:
                    c.Rect(16, 16, 80, 62, cream, 5);
                    c.Rect(12, 56, 84, 76, orange, 6);
                    c.Rect(24, 56, 38, 76, cream, 0);
                    c.Rect(58, 56, 72, 76, cream, 0);
                    c.Rect(26, 28, 52, 50, sky, 3);
                    c.Rect(58, 16, 72, 48, wood, 2);
                    break;

                case OurWorldIconId.RealEstateVilla:
                    c.Rect(16, 16, 80, 56, cream, 4);
                    c.Tri(new Vector2(10, 54), new Vector2(48, 84), new Vector2(86, 54), red);
                    c.Rect(40, 16, 56, 42, wood, 3);
                    c.Rect(22, 32, 34, 46, sky, 2);
                    c.Rect(62, 32, 74, 46, sky, 2);
                    break;

                case OurWorldIconId.PetDog:
                    c.Circle(48, 46, 24, wood);
                    c.Capsule(24, 60, 18, 36, 7, woodDark);
                    c.Capsule(72, 60, 78, 36, 7, woodDark);
                    c.Circle(48, 38, 11, cream);
                    c.Circle(48, 42, 4, steelDark);
                    c.Circle(38, 54, 4, steelDark);
                    c.Circle(58, 54, 4, steelDark);
                    break;

                case OurWorldIconId.PetCat:
                    c.Circle(48, 44, 22, orange);
                    c.Tri(new Vector2(26, 54), new Vector2(30, 80), new Vector2(44, 62), orange);
                    c.Tri(new Vector2(70, 54), new Vector2(66, 80), new Vector2(52, 62), orange);
                    c.Circle(40, 48, 4, green);
                    c.Circle(56, 48, 4, green);
                    c.Circle(48, 40, 3, pink);
                    break;

                case OurWorldIconId.CameraPhoto:
                    c.Rect(14, 22, 82, 66, steelDark, 9);
                    c.Rect(34, 64, 62, 76, steelDark, 4);
                    c.Circle(48, 44, 16, steel);
                    c.Circle(48, 44, 10, sky);
                    c.Circle(72, 58, 4, gold);
                    break;

                case OurWorldIconId.ParkourBoot:
                    c.Capsule(22, 22, 76, 74, 6, teal);
                    c.Circle(68, 72, 10, gold);
                    c.Rect(14, 16, 48, 28, orange, 5);
                    c.Rect(46, 36, 82, 48, orange, 5);
                    break;

                case OurWorldIconId.FriendsHeart:
                    c.Circle(36, 56, 17, pink);
                    c.Circle(60, 56, 17, pink);
                    c.Tri(new Vector2(20, 50), new Vector2(76, 50), new Vector2(48, 18), pink);
                    c.Circle(48, 52, 7, cream);
                    break;

                default: // GenericBag
                    c.Rect(20, 16, 76, 64, gold, 8);
                    c.Ring(48, 64, 16, 4, cream);
                    c.Rect(34, 34, 62, 48, orange, 3);
                    break;
            }

            return c.ToSprite("Icon_" + id);
        }
    }
}
