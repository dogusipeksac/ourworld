using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    public enum GuideCategory
    {
        Jobs = 0,
        Vehicles = 1,
        Sports = 2,
        Sea = 3,
        Life = 4
    }

    public struct GuidePlace
    {
        public string Id;
        public GuideCategory Category;
        public OurWorldIconId Icon;
        public string PhotoKey;
        public string TitleTr;
        public string TitleEn;
        public string SummaryTr;
        public string SummaryEn;
        public string DistrictTr;
        public string DistrictEn;
        public string TagTr;
        public string TagEn;
        public Vector3 Position;

        public string Title => LocalizationService.IsEnglish ? TitleEn : TitleTr;
        public string Summary => LocalizationService.IsEnglish ? SummaryEn : SummaryTr;
        public string District => LocalizationService.IsEnglish ? DistrictEn : DistrictTr;
        public string Tag => LocalizationService.IsEnglish ? TagEn : TagTr;
    }

    public struct WorldDistrictDef
    {
        public string Id;
        public string NameTr;
        public string NameEn;
        public string ActivitiesTr;
        public string ActivitiesEn;
        public GuideCategory PrimaryCategory;
        public OurWorldIconId Icon;
        public Vector2 Center;
        public float Radius;
        public int Priority;

        public string Name => LocalizationService.IsEnglish ? NameEn : NameTr;
        public string Activities => LocalizationService.IsEnglish ? ActivitiesEn : ActivitiesTr;
    }

    /// <summary>
    /// Single unified discovery directory for every major activity, service, landmark, and district
    /// across Kuzeyyaka &amp; the Bosphorus side. Powers:
    ///   1. One-tap "Keşfet / Rehber" WorldGuidePanel
    ///   2. Filtered &amp; color-coded Phone Map + Selected Place Info Card
    ///   3. 3-second District Activity Banner when entering a new neighborhood
    ///   4. Optional first-3-minute Starter Onboarding Guide
    /// </summary>
    public static class WorldGuideDirectory
    {
        public const int CategoryCount = 5;

        private static readonly List<GuidePlace> Places = new List<GuidePlace>(64);
        private static readonly HashSet<string> SeenIds = new HashSet<string>();
        private static readonly PlaceDistanceComparer DistComparer = new PlaceDistanceComparer();
        private static float _builtAt = -999f;
        private const float RefreshSeconds = 15f;

        private sealed class PlaceDistanceComparer : IComparer<GuidePlace>
        {
            public Vector3 Origin;
            public int Compare(GuidePlace a, GuidePlace b)
            {
                float da = (a.Position - Origin).sqrMagnitude;
                float db = (b.Position - Origin).sqrMagnitude;
                return da < db ? -1 : (da > db ? 1 : 0);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Places.Clear();
            SeenIds.Clear();
            _builtAt = -999f;
        }

        // ------------------------------------------------------------------ Category palette & labels

        public static Color CategoryColor(GuideCategory category)
        {
            switch (category)
            {
                case GuideCategory.Jobs:     return new Color(0.98f, 0.78f, 0.22f, 1f); // Gold
                case GuideCategory.Vehicles: return new Color(0.24f, 0.76f, 0.98f, 1f); // Sky Blue
                case GuideCategory.Sports:   return new Color(0.98f, 0.48f, 0.28f, 1f); // Coral Orange
                case GuideCategory.Sea:      return new Color(0.18f, 0.85f, 0.76f, 1f); // Turquoise
                default:                     return new Color(0.68f, 0.56f, 0.98f, 1f); // Violet
            }
        }

        public static string CategoryName(GuideCategory category)
        {
            bool en = LocalizationService.IsEnglish;
            switch (category)
            {
                case GuideCategory.Jobs:     return en ? "Jobs & Earn" : "İşler & Para";
                case GuideCategory.Vehicles: return en ? "Vehicles" : "Araç & Pist";
                case GuideCategory.Sports:   return en ? "Sports" : "Spor & Arena";
                case GuideCategory.Sea:      return en ? "Sea & Dive" : "Deniz & Dalma";
                default:                     return en ? "City & Shops" : "Yaşam & Şehir";
            }
        }

        public static string CategoryShortName(GuideCategory category)
        {
            bool en = LocalizationService.IsEnglish;
            switch (category)
            {
                case GuideCategory.Jobs:     return en ? "Jobs" : "İşler";
                case GuideCategory.Vehicles: return en ? "Cars" : "Araç";
                case GuideCategory.Sports:   return en ? "Sport" : "Spor";
                case GuideCategory.Sea:      return en ? "Sea" : "Deniz";
                default:                     return en ? "City" : "Yaşam";
            }
        }

        public static OurWorldIconId CategoryIcon(GuideCategory category)
        {
            switch (category)
            {
                case GuideCategory.Jobs:     return OurWorldIconId.UiCoins;
                case GuideCategory.Vehicles: return OurWorldIconId.CarSedan;
                case GuideCategory.Sports:   return OurWorldIconId.SportFootball;
                case GuideCategory.Sea:      return OurWorldIconId.Speedboat;
                default:                     return OurWorldIconId.BusinessShop;
            }
        }

        public static GuideCategory MapActivityCategory(ActivityCategory cat, string spotId)
        {
            string id = spotId ?? string.Empty;
            if (id.StartsWith("dive_", StringComparison.Ordinal) ||
                id.StartsWith("fish_", StringComparison.Ordinal) ||
                id.StartsWith("beach_", StringComparison.Ordinal) ||
                id == "ch_boating")
            {
                return GuideCategory.Sea;
            }
            if (id == "own_car_bay" || id == "auto_business_wash" || id == "parking_academy" || id == "ch_night_race")
            {
                return GuideCategory.Vehicles;
            }

            switch (cat)
            {
                case ActivityCategory.Job:
                case ActivityCategory.StreetGig:
                case ActivityCategory.Farm:
                    return GuideCategory.Jobs;
                case ActivityCategory.Sport:
                    return GuideCategory.Sports;
                case ActivityCategory.Challenge:
                    return GuideCategory.Sports;
                case ActivityCategory.Investment:
                    return GuideCategory.Life;
                default:
                    return GuideCategory.Jobs;
            }
        }

        // ------------------------------------------------------------------ 14 Cohesive World Districts

        public static readonly WorldDistrictDef[] Districts =
        {
            new WorldDistrictDef
            {
                Id = "dist_arena",
                NameTr = "4v4 Taktik Arena",
                NameEn = "4v4 Tactical Arena",
                ActivitiesTr = "4v4 Takım Savaşı • Silah Marketi • Yüksek Ödül",
                ActivitiesEn = "4v4 Team Combat • Weapon Buy • High Rewards",
                PrimaryCategory = GuideCategory.Sports,
                Icon = OurWorldIconId.UiTarget,
                Center = new Vector2(96f, -230f),
                Radius = 62f,
                Priority = 6
            },
            new WorldDistrictDef
            {
                Id = "dist_sports",
                NameTr = "Çınarlı Spor Kompleksi",
                NameEn = "Çınarlı Sports Complex",
                ActivitiesTr = "Futbol • Basketbol • Tenis • Voleybol • Yüzme Havuzu",
                ActivitiesEn = "Football • Basketball • Tennis • Volleyball • Pool",
                PrimaryCategory = GuideCategory.Sports,
                Icon = OurWorldIconId.SportFootball,
                Center = new Vector2(-12f, -34f),
                Radius = 56f,
                Priority = 5
            },
            new WorldDistrictDef
            {
                Id = "dist_mall_gallery",
                NameTr = "Kuzey Plaza & Oto Galeri",
                NameEn = "Kuzey Plaza & Auto Gallery",
                ActivitiesTr = "5 Katlı AVM • Vale İşi • Araç Galerisi • Kıyafet & Sinema",
                ActivitiesEn = "5-Level Mall • Valet Job • Car Dealership • Fashion",
                PrimaryCategory = GuideCategory.Life,
                Icon = OurWorldIconId.GenericBag,
                Center = new Vector2(-115f, 12f),
                Radius = 78f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_auto_service",
                NameTr = "Sanayi & Oto Servis",
                NameEn = "Auto Service & Tuning",
                ActivitiesTr = "Araç Tamir • Boya & Modifiye • Oto Yıkama • Drift",
                ActivitiesEn = "Car Repair • Paint & Tuning • Car Wash • Drift",
                PrimaryCategory = GuideCategory.Vehicles,
                Icon = OurWorldIconId.GarageWrench,
                Center = new Vector2(130f, 14f),
                Radius = 52f,
                Priority = 5
            },
            new WorldDistrictDef
            {
                Id = "dist_farm",
                NameTr = "Aydos Çiftliği & Vadi",
                NameEn = "Aydos Farm & Valley",
                ActivitiesTr = "Tarla Ekimi • Hayvancılık • Mandıra • Traktör & Siparişler",
                ActivitiesEn = "Crops • Livestock • Dairy & Mill • Tractor & Orders",
                PrimaryCategory = GuideCategory.Jobs,
                Icon = OurWorldIconId.UiTractor,
                Center = new Vector2(190f, 0f),
                Radius = 72f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_lake",
                NameTr = "Zümrüt Göleti & Koru",
                NameEn = "Emerald Lake & Grove",
                ActivitiesTr = "Gölet Tekne Turu • Balıkçılık • Yürüyüş Yolu",
                ActivitiesEn = "Lake Boating • Fishing Pier • Lakeside Trail",
                PrimaryCategory = GuideCategory.Sea,
                Icon = OurWorldIconId.UiFish,
                Center = new Vector2(-192f, 0f),
                Radius = 72f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_center",
                NameTr = "Çınarlı Merkez & Meydan",
                NameEn = "Çınarlı Center & Square",
                ActivitiesTr = "Evim No:48 • Taksi & Pizza İşi • ATM • Saat Kulesi • K10 Otobüs",
                ActivitiesEn = "Home No:48 • Taxi & Pizza Jobs • ATM • Clock Tower • Bus",
                PrimaryCategory = GuideCategory.Life,
                Icon = OurWorldIconId.RealEstateVilla,
                Center = new Vector2(0f, 44f),
                Radius = 115f,
                Priority = 2
            },
            new WorldDistrictDef
            {
                Id = "dist_motorsport",
                NameTr = "Kuzeyyaka Motorspor Pistleri",
                NameEn = "Kuzeyyaka Motorsport Circuits",
                ActivitiesTr = "Araba Yarış Pisti • Motor Pisti • Drift Alanı • Gece Yarışı",
                ActivitiesEn = "Car Circuit • Moto Track • Drift Arena • Night Race",
                PrimaryCategory = GuideCategory.Vehicles,
                Icon = OurWorldIconId.RaceFlag,
                Center = new Vector2(OuterIslandExpansion.SanayiDriftCenter.x, OuterIslandExpansion.SanayiDriftCenter.z),
                Radius = 145f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_marina",
                NameTr = "Kuzeyyaka Marina & Mercan Koyu",
                NameEn = "Kuzeyyaka Marina & Coral Cove",
                ActivitiesTr = "Tekne & Yat • Balıkçılık • Mercan Resifi & Batık Dalışı",
                ActivitiesEn = "Boats & Yachts • Fishing • Coral Reef & Wreck Diving",
                PrimaryCategory = GuideCategory.Sea,
                Icon = OurWorldIconId.Speedboat,
                Center = new Vector2(OuterIslandExpansion.PasakoyMarinaCenter.x, OuterIslandExpansion.PasakoyMarinaCenter.z),
                Radius = 140f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_fair_square",
                NameTr = "Büyük Meydan & Fuar Alanı",
                NameEn = "Grand Square & Fairground",
                ActivitiesTr = "Fuar Eğlencesi • İşletmeler • Kent Meydanı • Parkur",
                ActivitiesEn = "Fairground • Businesses • City Square • Parkour",
                PrimaryCategory = GuideCategory.Life,
                Icon = OurWorldIconId.UiGift,
                Center = new Vector2(180f, 195f),
                Radius = 115f,
                Priority = 3
            },
            new WorldDistrictDef
            {
                Id = "dist_castle",
                NameTr = "Fenerburnu & Tarihi Kale",
                NameEn = "Fenerburnu & Historic Castle",
                ActivitiesTr = "Fener Kalesi • Seyir Tepesi • Foto Görevleri • Gizli Anılar",
                ActivitiesEn = "Lantern Castle • Scenic Lookout • Photo Quests",
                PrimaryCategory = GuideCategory.Life,
                Icon = OurWorldIconId.UiCrown,
                Center = new Vector2(240f, -135f),
                Radius = 105f,
                Priority = 3
            },
            new WorldDistrictDef
            {
                Id = "dist_bosphorus",
                NameTr = "Boğaz Köprüsü & Fener Adacığı",
                NameEn = "Bosphorus Bridge & Maiden Tower",
                ActivitiesTr = "Boğaz Geçişi • Yüzme & Dalma • Tekne Turları • Manzara",
                ActivitiesEn = "Strait Bridge • Swimming & Diving • Boats • Views",
                PrimaryCategory = GuideCategory.Sea,
                Icon = OurWorldIconId.UiDive,
                Center = new Vector2(-548f, -40f),
                Radius = 165f,
                Priority = 3
            },
            new WorldDistrictDef
            {
                Id = "dist_ferry_port",
                NameTr = "Martı Limanı & Vapur İskelesi",
                NameEn = "Martı Harbor & Ferry Pier",
                ActivitiesTr = "Şehir Hatları Vapuru • Balıkçılık • Deniz Ulaşımı • Kumsal",
                ActivitiesEn = "City Ferry • Fishing • Sea Transport • Waterfront",
                PrimaryCategory = GuideCategory.Sea,
                Icon = OurWorldIconId.Speedboat,
                Center = new Vector2(-798f, 130f),
                Radius = 135f,
                Priority = 4
            },
            new WorldDistrictDef
            {
                Id = "dist_old_bazaar",
                NameTr = "Eski Meydan & Kemerli Çarşı",
                NameEn = "Old Square & Grand Bazaar",
                ActivitiesTr = "Tarihi Çarşı • Alışveriş • Mahalle İstekleri • Fotoğraf",
                ActivitiesEn = "Historic Bazaar • Shopping • Errands • Photography",
                PrimaryCategory = GuideCategory.Life,
                Icon = OurWorldIconId.BusinessShop,
                Center = new Vector2(-880f, -195f),
                Radius = 155f,
                Priority = 4
            }
        };

        /// <summary>Resolves the player's current cohesive district with priority &amp; hysteresis support.</summary>
        public static bool TryGetDistrictAt(Vector3 worldPos, out WorldDistrictDef district, float radiusBonus = 0f)
        {
            Vector2 p = new Vector2(worldPos.x, worldPos.z);
            int bestIdx = -1;
            int bestPrio = int.MinValue;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < Districts.Length; i++)
            {
                WorldDistrictDef d = Districts[i];
                float r = d.Radius + radiusBonus;
                float dSq = (p - d.Center).sqrMagnitude;
                if (dSq > r * r) continue;

                if (d.Priority > bestPrio || (d.Priority == bestPrio && dSq < bestDistSq))
                {
                    bestPrio = d.Priority;
                    bestDistSq = dSq;
                    bestIdx = i;
                }
            }

            if (bestIdx >= 0)
            {
                district = Districts[bestIdx];
                return true;
            }

            // Fallback: check beaches near coast
            if (BeachLife.Beaches != null)
            {
                for (int i = 0; i < BeachLife.Beaches.Length; i++)
                {
                    var b = BeachLife.Beaches[i];
                    float dSq = (p - new Vector2(b.Centre.x, b.Centre.z)).sqrMagnitude;
                    float r = 72f + radiusBonus;
                    if (dSq <= r * r)
                    {
                        district = new WorldDistrictDef
                        {
                            Id = "dist_beach_" + b.Id,
                            NameTr = b.NameTr + " Plajı",
                            NameEn = b.NameEn + " Beach",
                            ActivitiesTr = "Yüzme • Şezlong • Sahil Büfesi • Tekne & Dalış",
                            ActivitiesEn = "Swimming • Loungers • Beach Kiosk • Boats & Diving",
                            PrimaryCategory = GuideCategory.Sea,
                            Icon = OurWorldIconId.SportSwimming,
                            Center = new Vector2(b.Centre.x, b.Centre.z),
                            Radius = 72f,
                            Priority = 4
                        };
                        return true;
                    }
                }
            }

            district = default;
            return false;
        }

        // ------------------------------------------------------------------ Unified Places Directory

        public static IReadOnlyList<GuidePlace> All
        {
            get
            {
                if (Places.Count == 0 || Time.unscaledTime - _builtAt > RefreshSeconds) Rebuild();
                return Places;
            }
        }

        public static void Invalidate() => _builtAt = -999f;

        public static List<GuidePlace> SortedByDistance(Vector3 from, int categoryFilter = -1)
        {
            IReadOnlyList<GuidePlace> all = All;
            List<GuidePlace> result = new List<GuidePlace>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                if (categoryFilter >= 0 && (int)all[i].Category != categoryFilter) continue;
                result.Add(all[i]);
            }
            DistComparer.Origin = from;
            result.Sort(DistComparer);
            return result;
        }

        public static bool TryFindById(string id, out GuidePlace place)
        {
            if (!string.IsNullOrEmpty(id))
            {
                IReadOnlyList<GuidePlace> all = All;
                for (int i = 0; i < all.Count; i++)
                {
                    if (string.Equals(all[i].Id, id, StringComparison.Ordinal))
                    {
                        place = all[i];
                        return true;
                    }
                }
            }
            place = default;
            return false;
        }

        /// <summary>Matches a map tap or landmark coordinate to its rich GuidePlace description.</summary>
        public static bool TryFindNearestByPosition(Vector3 worldPos, float maxDistance, out GuidePlace place)
        {
            IReadOnlyList<GuidePlace> all = All;
            float bestSq = maxDistance * maxDistance;
            int bestIdx = -1;
            for (int i = 0; i < all.Count; i++)
            {
                float dx = all[i].Position.x - worldPos.x;
                float dz = all[i].Position.z - worldPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestIdx = i;
                }
            }
            if (bestIdx >= 0)
            {
                place = all[bestIdx];
                return true;
            }
            place = default;
            return false;
        }

        /// <summary>Maps any Phone Map landmark name to its GuideCategory so pins &amp; filters stay color-consistent.</summary>
        public static GuideCategory ClassifyLandmark(string trName)
        {
            string n = (trName ?? string.Empty).ToLowerInvariant();
            if (n.Contains("galeri") || n.Contains("servis") || n.Contains("yıkama") || n.Contains("drift") || n.Contains("pisti"))
                return GuideCategory.Vehicles;
            if (n.Contains("arena") || n.Contains("spor"))
                return GuideCategory.Sports;
            if (n.Contains("gölet") || n.Contains("mercan") || n.Contains("köp") || n.Contains("fener adac") ||
                n.Contains("yelkenli") || n.Contains("moda") || n.Contains("martı") || n.Contains("liman"))
                return GuideCategory.Sea;
            if (n.Contains("çiftli") || n.Contains("vale") || n.Contains("otobüs") || n.Contains("taksi"))
                return GuideCategory.Jobs;
            return GuideCategory.Life;
        }

        public static string FormatDistance(float meters)
        {
            if (meters >= 1000f) return $"{meters / 1000f:0.0} km";
            int rounded = Mathf.Max(0, Mathf.RoundToInt(meters));
            return $"{rounded} m";
        }

        private static void Rebuild()
        {
            _builtAt = Time.unscaledTime;
            Places.Clear();
            SeenIds.Clear();

            void Add(
                string id,
                GuideCategory cat,
                OurWorldIconId icon,
                string photoKey,
                string tr, string en,
                string sumTr, string sumEn,
                string distTr, string distEn,
                string tagTr, string tagEn,
                Vector3 pos)
            {
                if (!SeenIds.Add(id)) return;
                Places.Add(new GuidePlace
                {
                    Id = id,
                    Category = cat,
                    Icon = icon,
                    PhotoKey = photoKey,
                    TitleTr = tr,
                    TitleEn = en,
                    SummaryTr = sumTr,
                    SummaryEn = sumEn,
                    DistrictTr = distTr,
                    DistrictEn = distEn,
                    TagTr = tagTr,
                    TagEn = tagEn,
                    Position = pos
                });
            }

            // === 1. VEHICLES & AUTO (Araç & Pist) ===
            Add("guide_auto_gallery", GuideCategory.Vehicles, OurWorldIconId.CarSedan, "gallery",
                "Oto Galeri", "Auto Gallery",
                "Yeni araba, motor ve spor araç satın al veya test sürüşü yap.",
                "Buy new cars, motorcycles, and sports vehicles or test drive.",
                "Kuzey Plaza", "Kuzey Plaza", "Satın Al", "Buy Cars",
                new Vector3(-115f, 0.2f, 56f));

            Add("guide_auto_service", GuideCategory.Vehicles, OurWorldIconId.GarageWrench, "service",
                "Oto Servis & Modifiye", "Auto Service & Tuning",
                "Arabanı tamir et, boya, jant/turbo tak ve müşteri araçlarından para kazan.",
                "Repair, paint, tune your car, and earn cash servicing customer cars.",
                "Sanayi", "Industrial", "Modifiye & İş", "Tune & Job",
                OurWorld.Automotive.OwnCarBay.Position + new Vector3(-3.1f, 0f, -3.4f));

            Add("guide_car_wash", GuideCategory.Vehicles, OurWorldIconId.UiBroom, "carwash",
                "Oto Yıkama", "Car Wash",
                "Kirlenen aracını köpüklü yıkamadan geçir veya işletme geliri topla.",
                "Wash your dirty car with foam jets or collect business revenue.",
                "Sanayi", "Industrial", "Temizle", "Wash",
                CarWashStationController.StationWorldPos);

            Vector3 gasPos = new Vector3(-84.5f, 0.2f, 12.0f);
            List<InteractableTrigger> triggers = InteractableTrigger.AllActive;
            for (int i = 0; i < triggers.Count; i++)
            {
                if (triggers[i] != null && triggers[i].Kind == InteractableKind.FuelPump)
                {
                    gasPos = triggers[i].transform.position;
                    break;
                }
            }
            Add("guide_fuel", GuideCategory.Vehicles, OurWorldIconId.GarageFuel, null,
                "Akaryakıt İstasyonu", "Fuel Station",
                "Aracının yakıt deposunu doldur, yolda kalma.",
                "Refuel your vehicle before long island drives.",
                "Çınarlı Merkez", "Çınarlı Center", "Yakıt", "Fuel",
                gasPos);

            Add("guide_car_circuit", GuideCategory.Vehicles, OurWorldIconId.RaceFlag, "circuit",
                "Araba Yarış Pisti", "Car Racing Circuit",
                "Profesyonel asfalt pistte tur zamanı kır ve yarış ödülü kazan.",
                "Race on the pro asphalt circuit and win podium prizes.",
                "Motorspor", "Motorsport", "Yarış", "Circuit",
                KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn);

            Add("guide_moto_circuit", GuideCategory.Vehicles, OurWorldIconId.CarMotorbike, "circuit",
                "Motor Yarış Pisti", "Moto Racing Track",
                "Motosikletle keskin virajlı pistte zamana ve rakiplere karşı yarış.",
                "Race motorcycles around the technical circuit for cash.",
                "Motorspor", "Motorsport", "Motor", "Moto",
                KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn);

            Add("guide_drift_track", GuideCategory.Vehicles, OurWorldIconId.GarageRim, "night_race",
                "Drift & Gece Yarışı", "Drift & Night Race",
                "Yanlayarak drift puanı topla ve gece sokak yarışlarına katıl.",
                "Chain drift combos and compete in street night races.",
                "Sanayi", "Industrial", "120–450 ₺", "120–450 ₺",
                NightRacingAndDriftManager.AutoMeetPos);

            Add("guide_parking_academy", GuideCategory.Vehicles, OurWorldIconId.UiParking, null,
                "Park Sınavı Akademisi", "Parking Academy",
                "Hassas park parkurlarını hatasız tamamlayıp ödül kazan.",
                "Complete precision parking tests to earn rewards.",
                "Çınarlı", "Çınarlı", "15–90 ₺", "15–90 ₺",
                new Vector3(74f, 0.2f, 111f));

            // === 2. JOBS & EARN (İşler & Para Kazan) ===
            Add("guide_farm", GuideCategory.Jobs, OurWorldIconId.UiTractor, "farm",
                "Aydos Çiftliği", "Aydos Farm",
                "Tohum ek, hayvan besle, süt/peynir üret ve sipariş teslim ederek kazan.",
                "Plant crops, raise animals, craft goods, and fulfill farm orders.",
                "Çamtepe Vadisi", "Çamtepe Valley", "Çiftlik", "Farm",
                OurWorld.Agro.AgroYard.Office);

            Add("guide_valet", GuideCategory.Jobs, OurWorldIconId.UiParking, "valet",
                "AVM VIP Vale", "Mall VIP Valet",
                "AVM'ye gelen lüks araçları çizmeden park et, yüksek bahşiş topla.",
                "Park arriving VIP cars cleanly at the mall for big tips.",
                "Kuzey Plaza AVM", "Kuzey Plaza Mall", "10–200 ₺", "10–200 ₺",
                ValetParkingJob.StandPosition);

            Add("guide_bus_job", GuideCategory.Jobs, OurWorldIconId.MinibusDolmus, null,
                "K10 Otobüs Şoförlüğü", "K10 Bus Driver Shift",
                "Ada hattında 6 duraktan yolcu alıp indirerek düzenli maaş kazan.",
                "Drive the 6-stop island bus route and pick up commuters.",
                "Çınarlı", "Çınarlı", "55–85 ₺/durak", "55–85 ₺/stop",
                IslandBusSystem.Stops[0].ShelterPos);

            // Resolve live job boards & street gigs
            for (int i = 0; i < triggers.Count; i++)
            {
                InteractableTrigger t = triggers[i];
                if (t == null) continue;
                Vector3 p = t.transform.position;
                if (t.Kind == InteractableKind.JobBoard)
                {
                    JobBoardPoint jb = t.GetComponentInParent<JobBoardPoint>();
                    JobType jt = jb != null ? jb.Type : JobType.None;
                    switch (jt)
                    {
                        case JobType.PizzaDelivery:
                            Add("guide_job_pizza", GuideCategory.Jobs, OurWorldIconId.UiDelivery, "town",
                                "Pizza Teslimatı", "Pizza Delivery",
                                "Sıcak pizzaları zamanında adreslere ulaştır, 5'li zincir bonusu kap.",
                                "Deliver hot pizzas on time and chain 5-drop bonuses.",
                                "Çınarlı Merkez", "Çınarlı Center", "40–80 ₺", "40–80 ₺", p);
                            break;
                        case JobType.Taxi:
                            Add("guide_job_taxi", GuideCategory.Jobs, OurWorldIconId.UiTaxi, "street",
                                "Taksi Durağı", "Taxi Stand",
                                "Yolcuları güvenle istedikleri mahalleye götür, mesafe ücreti + bahşiş al.",
                                "Drive passengers across the island for distance fares and tips.",
                                "Çınarlı Merkez", "Çınarlı Center", "Bahşişli", "Fare + Tip", p);
                            break;
                        case JobType.StreetCleanup:
                            Add("guide_job_cleanup", GuideCategory.Jobs, OurWorldIconId.UiBroom, "square",
                                "Sokak Temizliği", "Street Cleanup",
                                "Mahalledeki çöpleri toplayıp sokakları tertemiz yap, hızlı nakit kazan.",
                                "Collect neighborhood litter for quick starter cash.",
                                "Çınarlı Merkez", "Çınarlı Center", "~50 ₺", "~50 ₺", p);
                            break;
                        case JobType.HousePainting:
                            Add("guide_job_paint", GuideCategory.Jobs, OurWorldIconId.UiPaint, "home",
                                "Ev Boyama İşi", "House Painting",
                                "Mahalle evlerini istenen renge boyayarak komşulardan ücret al.",
                                "Paint neighborhood houses in requested colors for cash.",
                                "Çınarlı Merkez", "Çınarlı Center", "~60 ₺/ev", "~60 ₺/house", p);
                            break;
                    }
                }
                else if (t.Kind == InteractableKind.StreetGig)
                {
                    StreetGigStation st = t.GetComponentInParent<StreetGigStation>();
                    if (st == null) continue;
                    if (st.Kind == StreetGigKind.SimitStand)
                    {
                        Add("guide_gig_simit", GuideCategory.Jobs, OurWorldIconId.FoodSimit, null,
                            "Simit Tezgahı", "Simit Stand",
                            "45 saniyelik sıcak simit vardiyasıyla hızlı kazanç elde et.",
                            "Run a lively 45-second simit stand shift for quick cash.",
                            "Meydan", "Plaza", "150–300 ₺", "150–300 ₺", p);
                    }
                    else
                    {
                        Add("guide_gig_busk", GuideCategory.Jobs, OurWorldIconId.UiPeople, null,
                            "Sokak Müzisyeni", "Street Busking",
                            "Ritim yakalayarak sokakta müzik çal, geçenlerden bahşiş topla.",
                            "Perform street music rhythms and collect crowd tips.",
                            "Meydan", "Plaza", "90–240 ₺", "90–240 ₺", p);
                    }
                }
                else if (t.Kind == InteractableKind.FarmBoard)
                {
                    Add("guide_home_garden", GuideCategory.Jobs, OurWorldIconId.FarmTomato, "home",
                        "Ev Bostanı (No:48)", "Home Garden (No:48)",
                        "Evinin bahçesinde domates, biber, çilek yetiştirip sat.",
                        "Grow tomatoes, peppers, and strawberries right at home.",
                        "Evim No:48", "Home No:48", "Bahçe", "Garden", p);
                }
            }

            // Dispatch kiosks (Courier, Roadside, Moving — first kiosk of each)
            foreach ((OpenWorldDispatchJobs.Kind kind, Vector3 at) in OpenWorldDispatchJobs.Kiosks())
            {
                if (kind == OpenWorldDispatchJobs.Kind.Courier)
                    Add("guide_dispatch_courier", GuideCategory.Jobs, OurWorldIconId.UiDelivery, null,
                        "Moto Kurye", "Moto Courier",
                        "3 kargo paketini hızlıca teslim et, zaman bonusu kazan.",
                        "Deliver 3 express parcels for fast on-time bonuses.",
                        "Kuzeyyaka", "Kuzeyyaka", "35–110 ₺", "35–110 ₺", at);
                else if (kind == OpenWorldDispatchJobs.Kind.Roadside)
                    Add("guide_dispatch_roadside", GuideCategory.Jobs, OurWorldIconId.GarageWrench, null,
                        "Yol Yardım", "Roadside Assistance",
                        "Yolda kalan sürücülerin araçlarını tamir edip yüksek ücret al.",
                        "Rescue stranded drivers with quick roadside repairs.",
                        "Kuzeyyaka", "Kuzeyyaka", "100–200 ₺", "100–200 ₺", at);
                else
                    Add("guide_dispatch_moving", GuideCategory.Jobs, OurWorldIconId.CarPickup, null,
                        "Nakliyat İşi", "Moving Job",
                        "Aracınla 3 büyük ev kolisini yeni adresine taşı.",
                        "Haul 3 moving boxes across town with your vehicle.",
                        "Kuzeyyaka", "Kuzeyyaka", "150–320 ₺", "150–320 ₺", at);
            }

            // === 3. SPORTS & ACTION (Spor & Arena) ===
            Add("guide_tactical_arena", GuideCategory.Sports, OurWorldIconId.UiTarget, "arena",
                "4v4 Taktik Arena", "4v4 Tactical Arena",
                "4v4 takım çatışmasına gir, silah satın al ve maç başı 600 ₺'ye kadar kazan.",
                "Play 4v4 tactical team matches, buy loadouts, win up to 600 ₺.",
                "Taktik Arena", "Tactical Arena", "600 ₺'ye kadar", "Up to 600 ₺",
                new Vector3(96f, 0.2f, -206f));

            bool addedFootball = false, addedBasket = false, addedVolley = false, addedTennis = false, addedRange = false, addedSwim = false;
            for (int i = 0; i < triggers.Count; i++)
            {
                InteractableTrigger t = triggers[i];
                if (t == null) continue;
                Vector3 p = t.transform.position;
                string id = t.InteractableId ?? string.Empty;
                if (t.Kind == InteractableKind.SportsArena)
                {
                    if (id.Contains("football") && !addedFootball)
                    {
                        addedFootball = true;
                        Add("guide_sport_football", GuideCategory.Sports, OurWorldIconId.SportFootball, "sports",
                            "Futbol Sahası", "Football Pitch",
                            "Mahalle maçına çık, gol at ve ligini yükselterek ödül kazan.",
                            "Play live football matches, score goals, and climb leagues.",
                            "Spor Kompleksi", "Sports Complex", "90+ ₺", "90+ ₺", p);
                    }
                    else if (id.Contains("basketball") && !addedBasket)
                    {
                        addedBasket = true;
                        Add("guide_sport_basketball", GuideCategory.Sports, OurWorldIconId.SportBasketball, "sports",
                            "Basketbol Sahası", "Basketball Court",
                            "Sayı at, maçı kazan ve basket başı ekstra nakit topla.",
                            "Shoot hoops, win street games, and earn per-basket bonuses.",
                            "Spor Kompleksi", "Sports Complex", "90+ ₺", "90+ ₺", p);
                    }
                    else if (id.Contains("volleyball") && !addedVolley)
                    {
                        addedVolley = true;
                        Add("guide_sport_volleyball", GuideCategory.Sports, OurWorldIconId.SportVolleyball, "sports",
                            "Voleybol Sahası", "Volleyball Court",
                            "Smaç ve bloklarla maçı kazan, turnuva puanı topla.",
                            "Spike and block your way to victory for cash prizes.",
                            "Spor Kompleksi", "Sports Complex", "85+ ₺", "85+ ₺", p);
                    }
                    else if (id.Contains("shooting") && !addedRange)
                    {
                        addedRange = true;
                        Add("guide_sport_shooting", GuideCategory.Sports, OurWorldIconId.UiTarget, null,
                            "Atış Poligonu", "Shooting Range",
                            "Hedefleri isabetli vurarak nişancılık ödülleri kazan.",
                            "Hit moving targets for accuracy cash payouts.",
                            "Spor Kompleksi", "Sports Complex", "İsabet Ödülü", "Accuracy", p);
                    }
                    else if (id.Contains("swim") && !addedSwim)
                    {
                        addedSwim = true;
                        Add("guide_sport_swim", GuideCategory.Sports, OurWorldIconId.SportSwimming, null,
                            "Açık Yüzme Havuzu", "Outdoor Swimming Pool",
                            "Havuzda yüzme yarışına katıl veya serinleyip enerjini tazele.",
                            "Compete in swimming races or cool off in the pool.",
                            "Spor Kompleksi", "Sports Complex", "95+ ₺", "95+ ₺", p);
                    }
                }
                else if (t.Kind == InteractableKind.Tennis && !addedTennis)
                {
                    addedTennis = true;
                    Add("guide_sport_tennis", GuideCategory.Sports, OurWorldIconId.SportTennis, "sports",
                        "Tenis Kortu", "Tennis Court",
                        "Rakibine karşı set kazan, servis ve volelerle ödül topla.",
                        "Play singles tennis matches and earn win bonuses.",
                        "Gürsu Sokağı", "Gürsu Street", "85+ ₺", "85+ ₺", p);
                }
            }

            if (!addedFootball)
            {
                Add("guide_sport_complex_fallback", GuideCategory.Sports, OurWorldIconId.SportFootball, "sports",
                    "Spor Kompleksi", "Sports Complex",
                    "Futbol, basketbol, tenis, voleybol ve yüzme yarışlarına katıl.",
                    "Play football, basketball, tennis, volleyball, and swim races.",
                    "Çınarlı", "Çınarlı", "Sporlar", "Sports", new Vector3(-14f, 0.2f, -29f));
            }

            Add("guide_table_tennis", GuideCategory.Sports, OurWorldIconId.SportTennis, null,
                "Masa Tenisi (Ping-Pong)", "Table Tennis",
                "Hızlı refleks maçları oyna, smaç başına bonus kazan.",
                "Play fast ping-pong matches with +10 ₺ smash bonuses.",
                "Çınarlı", "Çınarlı", "95+ ₺", "95+ ₺",
                TableTennisMiniGame.TableCenter);

            // === 4. SEA & DIVING (Deniz & Dalma) ===
            Add("guide_marina", GuideCategory.Sea, OurWorldIconId.Speedboat, "sea",
                "Mercan Koyu Marina", "Coral Cove Marina",
                "Tekne & sürat motoru kullan, balık tut ve açık denize açıl.",
                "Launch speedboats, go fishing, and cruise out to sea.",
                "Mercan Koyu", "Coral Cove", "Tekne & Deniz", "Marina",
                OuterIslandExpansion.PasakoyMarinaCenter + new Vector3(-20f, 0.2f, -28f));

            Add("guide_dive_reef", GuideCategory.Sea, OurWorldIconId.UiDive, "sea",
                "Mercan Resifi & Batık Dalışı", "Coral Reef & Wreck Diving",
                "Tüple dalış yap, zıpkınla balık avla, inci ve batık hazine sandığı bul.",
                "Scuba dive, spearfish, gather pearls, and open sunken chests.",
                "Mercan Resifi", "Coral Reef", "Dalış & Hazine", "Scuba & Loot",
                OurWorld.Diving.DiveReef.PierEntry);

            Add("guide_lake_boating", GuideCategory.Sea, OurWorldIconId.UiFish, "lake",
                "Zümrüt Göleti İskelesi", "Emerald Lake Pier",
                "Gölette tekne turu yap, gizli adayı keşfet ve tatlı su balığı tut.",
                "Take a lake boat tour, explore the hidden island, and fish.",
                "Zümrüt Göleti", "Emerald Lake", "250–350 ₺", "250–350 ₺",
                LakeBoatingManager.BoatDockPos);

            Add("guide_ferry_port", GuideCategory.Sea, OurWorldIconId.Speedboat, "ferry",
                "Martı Limanı & Vapur", "Martı Harbor & Ferry",
                "İstanbul vapuruyla Boğaz turu yap, iskeleden denize açıl.",
                "Board the Istanbul ferry and enjoy Bosphorus sea views.",
                "Martı Limanı", "Martı Harbor", "Vapur", "Ferry",
                new Vector3(-798f, 0.2f, 100f));

            Add("guide_bosphorus_bridge", GuideCategory.Sea, OurWorldIconId.CarCoupe, "bridge",
                "Göksu Boğaz Köprüsü", "Göksu Bosphorus Bridge",
                "İki yakayı birleştiren köprüden geç veya altındaki Boğaz sularında yüz.",
                "Drive across the iconic strait bridge or swim in the cove below.",
                "Boğaz", "Bosphorus", "Köprü", "Bridge",
                new Vector3(-548f, 0.2f, 0f));

            Add("guide_maiden_tower", GuideCategory.Sea, OurWorldIconId.TrophyStar, "maiden",
                "Fener Adacığı (Kız Kulesi)", "Maiden Tower Islet",
                "Tekneyle veya yüzerek adacığa ulaş, fotoğraf ve keşif ödülü kazan.",
                "Sail or swim to the islet for photo quests and views.",
                "Boğaz", "Bosphorus", "Manzara", "Landmark",
                new Vector3(-548f, 0.2f, -170f));

            if (OurWorld.Diving.SeaWrecks.Yards != null && OurWorld.Diving.SeaWrecks.Yards.Length > 0)
            {
                var y = OurWorld.Diving.SeaWrecks.Yards[0];
                Add("guide_wreck_" + y.Id, GuideCategory.Sea, OurWorldIconId.UiDive, "sea",
                    "Batık Dalışı: " + y.NameTr, "Wreck Dive: " + y.NameEn,
                    $"{y.Depth:0} m derinlikteki batık gemiyi keşfet, antika sandık çıkar.",
                    $"Dive {y.Depth:0} m to the sunken wreck for antique treasure.",
                    "Açık Deniz", "Open Sea", $"{y.Depth:0} m", $"{y.Depth:0} m",
                    OurWorld.Diving.SeaWrecks.PierAt(y.Angle) + Vector3.up * 0.5f);
            }

            if (BeachLife.Beaches != null && BeachLife.Beaches.Length > 0)
            {
                var b = BeachLife.Beaches[0];
                Add("guide_beach_" + b.Id, GuideCategory.Sea, OurWorldIconId.SportSwimming, "cafe",
                    b.NameTr + " Plajı", b.NameEn + " Beach",
                    "Denizde yüz, şezlongda dinlen ve sahil büfesinden içecek al.",
                    "Swim at the beach, relax on loungers, and grab cold drinks.",
                    "Sahil", "Coastline", "Plaj", "Beach",
                    b.Centre);
            }

            if (OurWorld.Fishing.FishingSpots.Instance != null)
            {
                var spots = OurWorld.Fishing.FishingSpots.Instance.Spots;
                if (spots != null && spots.Count > 0)
                {
                    var fs = spots[0];
                    Add("guide_fishing_spot", GuideCategory.Sea, OurWorldIconId.UiFish, "lake",
                        "Balıkçılık: " + fs.Loc.nameTr, "Fishing: " + fs.Loc.nameEn,
                        "Olta at, nadir balıkları çek ve balık pazarında sat.",
                        "Cast your line, reel in rare fish, and sell at the market.",
                        "İskele", "Pier", "Balık", "Fishing",
                        fs.Stand);
                }
            }

            // === 5. CITY & SHOPS (Yaşam & Şehir) ===
            Add("guide_mall", GuideCategory.Life, OurWorldIconId.GenericBag, "mall",
                "Kuzey Plaza AVM (5 Katlı)", "Kuzey Plaza Mall (5 Levels)",
                "Kıyafet, berber/stil, yemek katı, sinema ve teras — hepsi tek binada.",
                "Fashion, style studio, food court, cinema, and rooftop terrace.",
                "Kuzey Plaza", "Kuzey Plaza", "5 Katlı AVM", "5-Level Mall",
                new Vector3(-116f, 0.2f, -58f));

            Add("guide_home", GuideCategory.Life, OurWorldIconId.RealEstateVilla, "home",
                "Evim No:48", "Home No:48",
                "Evinde dinlenip enerjini yenile, mobilya dekore et ve bostanını sula.",
                "Rest to restore energy, decorate rooms, and tend your garden.",
                "Selman Sokağı", "Selman Street", "Ev & Dekor", "Home",
                new Vector3(-62f, 0.2f, 4f));

            Add("guide_atm", GuideCategory.Life, OurWorldIconId.UiBank, null,
                "ATM & Banka", "ATM & Bank",
                "Para yatırıp faiz kazan, kredi çek veya günlük nakit ödülünü al.",
                "Deposit savings for interest, take loans, or claim cash.",
                "Çınarlı Merkez", "Çınarlı Center", "Banka", "Bank",
                new Vector3(10.8f, 0.2f, 4.2f));

            Add("guide_bazaar", GuideCategory.Life, OurWorldIconId.FarmBasket, "bazaar",
                "Semt Pazarı & Çarşı", "Neighborhood Bazaar",
                "Taze yiyecek, yerel ürünler al ve komşu görevlerine göz at.",
                "Shop fresh local food and check neighborhood errands.",
                "Taşköprü", "Taşköprü", "Pazar", "Bazaar",
                new Vector3(-176f, 0.2f, -174f));

            Add("guide_clock_tower", GuideCategory.Life, OurWorldIconId.UiClock, "clock",
                "Saat Kulesi Meydanı", "Clock Tower Plaza",
                "Şehrin merkezi buluşma noktası, sokak olayları ve otobüs durağı.",
                "Central city hub with street events and bus connections.",
                "Ada Bulvarı", "Island Blvd", "Meydan", "Plaza",
                new Vector3(0f, 0.2f, 136f));

            Add("guide_fairground", GuideCategory.Life, OurWorldIconId.UiGift, "fair",
                "Fuar & Eğlence Alanı", "Fairground & Festival",
                "Dönme dolap, lunapark atmosferi ve keşif fotoğraf noktaları.",
                "Ferris wheel, festival stalls, and photo quest viewpoints.",
                "Büyük Meydan", "Grand Square", "Eğlence", "Festival",
                OuterIslandExpansion.YavuzFairCenter + new Vector3(34f, 0.2f, -32f));

            Add("guide_castle", GuideCategory.Life, OurWorldIconId.UiCrown, "castle",
                "Tarihi Fener Kalesi", "Historic Lantern Castle",
                "Adanın en yüksek tarihi kalesi, gizli anılar ve panoramik manzara.",
                "Hilltop historic fortress with collectibles and island views.",
                "Fenerburnu", "Fenerburnu", "Keşif", "Explore",
                new Vector3(236f, 0.2f, -138f));

            Add("guide_metro", GuideCategory.Life, OurWorldIconId.MetroTrain, "metro",
                "Ada Raylı İstasyonu", "Island Rail Station",
                "Hızlı raylı ulaşım istasyonu ve kuzey bölgesi geçiş noktası.",
                "Fast rail transit station connecting northern districts.",
                "Rüzgarlı", "Rüzgarlı", "Ulaşım", "Transit",
                new Vector3(-6f, 0.2f, 266f));

            Add("guide_grand_bazaar", GuideCategory.Life, OurWorldIconId.BusinessShop, "market",
                "Kemerli Çarşı & Eski Meydan", "Grand Bazaar & Old Square",
                "Batı yakasının tarihi çarşısında alışveriş yap ve şehri keşfet.",
                "Explore the historic west-shore bazaar and plaza.",
                "Eski Meydan", "Old Square", "Tarihi", "Historic",
                new Vector3(-932f, 0.2f, -195f));
        }
    }
}
