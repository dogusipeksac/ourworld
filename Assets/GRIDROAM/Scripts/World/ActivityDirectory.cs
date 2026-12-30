using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public enum ActivityCategory
    {
        Job = 0,
        StreetGig = 1,
        Sport = 2,
        Challenge = 3,
        Investment = 4,
        Farm = 5
    }

    public struct ActivitySpot
    {
        public string Id;
        public string NameTr;
        public string NameEn;
        public string PayTr;
        public string PayEn;
        public ActivityCategory Category;
        public Vector3 Position;

        public string Name => LocalizationService.IsEnglish ? NameEn : NameTr;
        public string Pay => LocalizationService.IsEnglish ? PayEn : PayTr;
    }

    /// <summary>
    /// One list of every money-making activity in the world (side jobs, street gigs, sport arenas, challenges,
    /// businesses, real estate, farm, garage), resolved from the live scene's interaction points plus the static
    /// catalogs of the open-world managers. Feeds the phone map pins, the "Para Kazan" list and the minimap blips.
    /// </summary>
    public static class ActivityDirectory
    {
        private static readonly List<ActivitySpot> Spots = new List<ActivitySpot>();
        private static readonly HashSet<string> SeenIds = new HashSet<string>();
        private static readonly Dictionary<OpenWorldDispatchJobs.Kind, int> KioskCounts = new Dictionary<OpenWorldDispatchJobs.Kind, int>();
        private static readonly DistanceComparer DistComparer = new DistanceComparer();
        private static float _builtAt = -999f;
        private const float RefreshSeconds = 12f;

        private sealed class DistanceComparer : IComparer<ActivitySpot>
        {
            public Vector3 Origin;
            public int Compare(ActivitySpot a, ActivitySpot b)
            {
                float da = (a.Position - Origin).sqrMagnitude;
                float db = (b.Position - Origin).sqrMagnitude;
                return da < db ? -1 : (da > db ? 1 : 0);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Spots.Clear();
            SeenIds.Clear();
            KioskCounts.Clear();
            _builtAt = -999f;
        }

        public static Color CategoryColor(ActivityCategory c)
        {
            switch (c)
            {
                case ActivityCategory.Job: return new Color(0.97f, 0.75f, 0.24f);
                case ActivityCategory.StreetGig: return new Color(0.98f, 0.52f, 0.30f);
                case ActivityCategory.Sport: return new Color(0.30f, 0.82f, 0.48f);
                case ActivityCategory.Challenge: return new Color(0.72f, 0.52f, 0.98f);
                case ActivityCategory.Investment: return new Color(0.24f, 0.72f, 0.98f);
                default: return new Color(0.62f, 0.86f, 0.36f);
            }
        }

        public static string CategoryName(ActivityCategory c)
        {
            bool en = LocalizationService.IsEnglish;
            switch (c)
            {
                case ActivityCategory.Job: return en ? "Side job" : "Ek iş";
                case ActivityCategory.StreetGig: return en ? "Street gig" : "Sokak işi";
                case ActivityCategory.Sport: return en ? "Sport" : "Spor";
                case ActivityCategory.Challenge: return en ? "Challenge" : "Meydan okuma";
                case ActivityCategory.Investment: return en ? "Investment" : "Yatırım";
                default: return en ? "Farm & Garage" : "Çiftlik & Garaj";
            }
        }

        /// <summary>Single-letter glyph for small map/radar badges.</summary>
        public static string CategoryGlyph(ActivityCategory c)
        {
            switch (c)
            {
                case ActivityCategory.Job: return "₺";
                case ActivityCategory.StreetGig: return "♪";
                case ActivityCategory.Sport: return "●";
                case ActivityCategory.Challenge: return "★";
                case ActivityCategory.Investment: return "■";
                default: return "✿";
            }
        }

        public static IReadOnlyList<ActivitySpot> All
        {
            get
            {
                if (Time.unscaledTime - _builtAt > RefreshSeconds || Spots.Count == 0) Rebuild();
                return Spots;
            }
        }

        public static void Invalidate() => _builtAt = -999f;

        /// <summary>Spots sorted by distance to <paramref name="from"/> (new list).</summary>
        public static List<ActivitySpot> SortedByDistance(Vector3 from)
        {
            List<ActivitySpot> list = new List<ActivitySpot>(All.Count);
            CopySortedByDistance(from, list, allowPeriodicRebuild: true);
            return list;
        }

        /// <summary>Zero-allocation copy of spots sorted by distance to <paramref name="from"/>.</summary>
        public static void CopySortedByDistance(Vector3 from, List<ActivitySpot> dst, bool allowPeriodicRebuild = true)
        {
            if (dst == null) return;
            if (Spots.Count == 0 || (allowPeriodicRebuild && Time.unscaledTime - _builtAt > RefreshSeconds))
                Rebuild();
            dst.Clear();
            for (int i = 0; i < Spots.Count; i++) dst.Add(Spots[i]);
            DistComparer.Origin = from;
            dst.Sort(DistComparer);
        }

        /// <summary>Career that a phone-list activity grows (null when it is not a job).</summary>
        public static string CareerIdForSpot(string id)
        {
            switch (id)
            {
                case "job_pizza": return CareerSystem.Pizza;
                case "job_taxi": return CareerSystem.Taxi;
                case "job_cleanup": return CareerSystem.Cleanup;
                case "job_paint": return CareerSystem.Paint;
                case "job_iett_bus": return CareerSystem.Bus;
                case "job_valet": return CareerSystem.Valet;
                case "job_courier": return CareerSystem.Courier;
                case "job_roadside": return CareerSystem.Roadside;
                case "job_moving": return CareerSystem.Moving;
                case "gig_simit": return CareerSystem.Simit;
                case "gig_busk": return CareerSystem.Busking;
                case "own_car_bay": return CareerSystem.Garage;
                case "agro_office": return CareerSystem.Farm;
                default:
                {
                    int branch = id.IndexOf('#');                                  // "job_courier#2": a branch of the same trade
                    return branch > 0 ? CareerIdForSpot(id.Substring(0, branch)) : null;
                }
            }
        }

        private static void Rebuild()
        {
            _builtAt = Time.unscaledTime;
            Spots.Clear();
            SeenIds.Clear();

            void Add(string id, string tr, string en, string payTr, string payEn, ActivityCategory cat, Vector3 pos)
            {
                if (!SeenIds.Add(id)) return;
                string career = CareerIdForSpot(id);
                if (career != null)
                {
                    payTr = $"{payTr} · {CareerSystem.Badge(career)}";
                    payEn = $"{payEn} · {CareerSystem.Badge(career)}";
                }
                Spots.Add(new ActivitySpot { Id = id, NameTr = tr, NameEn = en, PayTr = payTr, PayEn = payEn, Category = cat, Position = pos });
            }

            // 1) Live interaction points in the scene
            List<InteractableTrigger> triggers = InteractableTrigger.AllActive;
            for (int ti = 0; ti < triggers.Count; ti++)
            {
                InteractableTrigger t = triggers[ti];
                if (t == null) continue;
                Vector3 p = t.transform.position;
                string id = t.InteractableId ?? string.Empty;
                switch (t.Kind)
                {
                    case InteractableKind.JobBoard:
                    {
                        JobBoardPoint jb = t.GetComponentInParent<JobBoardPoint>();
                        JobType jt = jb != null ? jb.Type : JobType.None;
                        switch (jt)
                        {
                            case JobType.PizzaDelivery: Add("job_pizza", "Pizza Teslimatı", "Pizza Delivery", "40-80 ₺ / teslimat · 5'li zincir", "40-80 ₺ / drop · 5-chain", ActivityCategory.Job, p); break;
                            case JobType.Taxi: Add("job_taxi", "Taksi", "Taxi", "Mesafeye göre ücret + bahşiş", "Distance fare + tip", ActivityCategory.Job, p); break;
                            case JobType.StreetCleanup: Add("job_cleanup", "Sokak Temizliği", "Street Cleanup", "5 ₺ / çöp · ~50 ₺", "5 ₺ / litter · ~50 ₺", ActivityCategory.Job, p); break;
                            case JobType.HousePainting: Add("job_paint", "Ev Boyama", "House Painting", "~60 ₺ / ev", "~60 ₺ / house", ActivityCategory.Job, p); break;
                        }
                        break;
                    }
                    case InteractableKind.StreetGig:
                    {
                        StreetGigStation st = t.GetComponentInParent<StreetGigStation>();
                        if (st == null) break;
                        if (st.Kind == StreetGigKind.SimitStand)
                            Add("gig_simit", "Simit Tezgahı", "Simit Stand", "150-300 ₺ / 45 sn vardiya", "150-300 ₺ / 45 s shift", ActivityCategory.StreetGig, p);
                        else
                            Add("gig_busk", "Sokak Müzisyeni", "Street Busking", "90-240 ₺ bahşiş / şarkı", "90-240 ₺ tips / song", ActivityCategory.StreetGig, p);
                        break;
                    }
                    case InteractableKind.SportsArena:
                        if (id.Contains("football")) Add("sport_football", "Futbol Sahası", "Football Pitch", "Galibiyet 90+ ₺ · lig arttıkça artar", "Win 90+ ₺ · grows per league", ActivityCategory.Sport, p);
                        else if (id.Contains("basketball")) Add("sport_basketball", "Basketbol Sahası", "Basketball Court", "Sayı başı 15-25 ₺ + 90 ₺ galibiyet", "15-25 ₺ / basket + 90 ₺ win", ActivityCategory.Sport, p);
                        else if (id.Contains("volleyball")) Add("sport_volleyball", "Voleybol Sahası", "Volleyball Court", "Galibiyet 85+ ₺", "Win 85+ ₺", ActivityCategory.Sport, p);
                        else if (id.Contains("tactical")) Add("sport_tactical", "4v4 Taktik Arena", "4v4 Tactical Arena", "Maç başı ~600 ₺'ye kadar", "Up to ~600 ₺ / match", ActivityCategory.Sport, p);
                        else if (id.Contains("shooting")) Add("sport_range", "Atış Poligonu", "Shooting Range", "İsabete göre nakit", "Cash by accuracy", ActivityCategory.Sport, p);
                        else if (id.Contains("swim")) Add("sport_swim", "Yüzme Yarışı", "Swim Race", "Galibiyet 95+ ₺", "Win 95+ ₺", ActivityCategory.Sport, p);
                        break;
                    case InteractableKind.Tennis:
                        Add("sport_tennis", "Tenis Kortu", "Tennis Court", "Galibiyet 85+ ₺", "Win 85+ ₺", ActivityCategory.Sport, p);
                        break;
                    case InteractableKind.FarmBoard:
                        Add("home_garden", "Ev Bostanı (No:48)", "Home Garden (No:48)", "Ek, sula, topla ve sat", "Plant, water, pick and sell", ActivityCategory.Farm, p);
                        break;
                }
            }

            // 2) Static catalogs of the open-world managers
            foreach (PlayerBusinessEmpireManager.BusinessDef b in PlayerBusinessEmpireManager.Catalog)
            {
                Add(b.Id, b.NameTr, b.NameEn, $"{b.BuyPrice} ₺'ye al · saatte {b.BaseIncomePerHour} ₺", $"Buy {b.BuyPrice} ₺ · {b.BaseIncomePerHour} ₺/h", ActivityCategory.Investment, b.WorldPos);
            }
            foreach (RealEstatePortfolioManager.PropertyDef r in RealEstatePortfolioManager.Catalog)
            {
                Add(r.Id, r.NameTr, r.NameEn, $"{r.BuyPrice} ₺ · kira saatte {r.BaseRentPerHour} ₺", $"{r.BuyPrice} ₺ · rent {r.BaseRentPerHour} ₺/h", ActivityCategory.Investment, r.WorldPos);
            }
            Add("ch_night_race", "Gece Yarışı & Drift", "Night Racing & Drift", "120-450 ₺ / yarış", "120-450 ₺ / race", ActivityCategory.Challenge, NightRacingAndDriftManager.AutoMeetPos);
            Add("ch_boating", "Gölet Tekne Turu", "Lake Boating", "250-350 ₺ ödül", "250-350 ₺ rewards", ActivityCategory.Challenge, LakeBoatingManager.BoatDockPos);
            if (OurWorld.Fishing.FishingSpots.Instance != null)
                foreach (OurWorld.Fishing.FishingSpot fs in OurWorld.Fishing.FishingSpots.Instance.Spots)
                    Add("fish_" + fs.Loc.id, "Balık: " + fs.Loc.nameTr, "Fishing: " + fs.Loc.nameEn, $"Balıkçılık seviyesi {fs.Loc.level} · tuttuğunu sat", $"Fishing level {fs.Loc.level} · sell your catch", ActivityCategory.Challenge, fs.Stand);
            Add("dive_reef", "Dalış: Mercan Resifi ve Batık", "Diving: Coral Reef and Wreck", "Zıpkın, inci, batık sandığı", "Spearfishing, pearls, wreck chest", ActivityCategory.Challenge, OurWorld.Diving.DiveReef.PierEntry);
            foreach (OurWorld.Diving.SeaWrecks.Yard y in OurWorld.Diving.SeaWrecks.Yards)
                Add("dive_" + y.Id, "Dalış: " + y.NameTr, "Diving: " + y.NameEn, $"{y.Depth:0} m · sandık, antika eşya · iskelede tekne var", $"{y.Depth:0} m · chest, sunken finds · boat at the pier", ActivityCategory.Challenge, OurWorld.Diving.SeaWrecks.PierAt(y.Angle) + Vector3.up * .5f);
            foreach (BeachLife.Beach b in BeachLife.Beaches)
                Add("beach_" + b.Id, "Plaj: " + b.NameTr, "Beach: " + b.NameEn, "Yüz, şezlongda dinlen, büfeden içecek al", "Swim, rest on a lounger, grab a drink", ActivityCategory.Sport, b.Centre);
            Add("sport_table_tennis", "Masa Tenisi (Ping-Pong)", "Table Tennis (Ping-Pong)", "Galibiyet 95+ ₺ · Smash +10 ₺", "Win 95+ ₺ · Smash +10 ₺", ActivityCategory.Sport, TableTennisMiniGame.TableCenter);
            KioskCounts.Clear();
            foreach ((OpenWorldDispatchJobs.Kind kind, Vector3 at) in OpenWorldDispatchJobs.Kiosks())
            {
                KioskCounts.TryGetValue(kind, out int n);
                KioskCounts[kind] = n + 1;
                string id = (kind == OpenWorldDispatchJobs.Kind.Courier ? "job_courier" : kind == OpenWorldDispatchJobs.Kind.Roadside ? "job_roadside" : "job_moving") + (n == 0 ? "" : "#" + n);
                if (kind == OpenWorldDispatchJobs.Kind.Courier) Add(id, "📦 Moto Kurye (Sultan Kargo)", "📦 Moto Courier (Sultan Kargo)", "3 paket · 35–110 ₺/paket + zaman bonusu", "3 parcels · 35–110 ₺ each + on-time bonus", ActivityCategory.Job, at);
                else if (kind == OpenWorldDispatchJobs.Kind.Roadside) Add(id, "🔧 Yol Yardım", "🔧 Roadside Assistance", "Arıza başı 100–200 ₺ + hız bonusu", "100–200 ₺ per fix + speed bonus", ActivityCategory.Job, at);
                else Add(id, "🚚 Nakliyat", "🚚 Moving Job", "3 koli · 150–320 ₺ (araçla)", "3 boxes · 150–320 ₺ (by car)", ActivityCategory.Job, at);
            }
            foreach (DistrictErrands.Errand e in DistrictErrands.All)
            {
                int pay = DistrictErrands.PayFor(e);
                bool done = DistrictErrands.HelpedBefore(e.Id);
                Add("errand_" + e.Id, $"🤝 {e.AreaTr}: {e.Name}", $"🤝 {e.AreaEn}: {e.Name}",
                    done ? $"Mahalle isteği · {pay} ₺ · ✓" : $"Mahalle isteği · {pay} ₺ + ilk yardım {DistrictErrands.FirstTimeBonusTl} ₺",
                    done ? $"Neighbour's request · {pay} ₺ · ✓" : $"Neighbour's request · {pay} ₺ + first time {DistrictErrands.FirstTimeBonusTl} ₺", ActivityCategory.StreetGig, e.Place);
            }
            Add("own_car_bay", "Oto Servis & Modifiye", "Auto Service & Tuning", "Kendi aracın, dyno ve müşteri tamiri", "Your own car, dyno and customer repairs", ActivityCategory.Farm, OurWorld.Automotive.OwnCarBay.Position + new Vector3(-3.1f, 0f, -3.4f));
            Add("agro_office", "Aydos Çiftliği", "Aydos Farm", "Ekin, hayvan, süt, sözleşme geliri", "Crops, animals, milk, contracts", ActivityCategory.Farm, OurWorld.Agro.AgroYard.Office);
            Add("auto_business_wash", "Oto yıkama işletmesi", "Car wash business", "Müşteri başı kâr, günlük gelir", "Profit per customer, daily income", ActivityCategory.Investment, OurWorld.Automotive.BusinessSite.Wash + new Vector3(-6f, 0f, 9f));
            Add("parking_academy", "Park sınavları", "Parking tests", "Sınav ödülü 15-90 ₺", "15-90 ₺ per test", ActivityCategory.Challenge, new Vector3(74f, 0f, 111f));
            Add("job_valet", "🅿️ AVM Vale", "🅿️ Mall Valet", "Araç başı 10–200 ₺ + bahşiş", "10–200 ₺ per car + tips", ActivityCategory.Job, ValetParkingJob.StandPosition);
            Add("job_iett_bus", "K10 ADA HATTI Otobüs Şoförlüğü", "K10 ADA HATTI City Bus Shift", "55-85 ₺ / durak · 6 durak", "55-85 ₺ / stop · 6 stops", ActivityCategory.Job, IslandBusSystem.Stops[0].ShelterPos);
            foreach (NeighborhoodGangTurfManager.GangTurfDef gt in NeighborhoodGangTurfManager.Turfs)
            {
                bool cap = NeighborhoodGangTurfManager.IsTurfCaptured(gt.Id);
                Add(gt.Id,
                    cap ? $"Bölgen: {gt.DistrictTr}" : $"Çete: {gt.GangNameTr}",
                    cap ? $"Your Turf: {gt.DistrictEn}" : $"Gang: {gt.GangNameEn}",
                    cap ? $"Saatte {gt.HourlyTributeTl} ₺ gelir · savun" : $"Ele geçir: +{gt.CaptureRewardTl} ₺ + {gt.HourlyTributeTl} ₺/sa",
                    cap ? $"{gt.HourlyTributeTl} ₺/h tribute · defend" : $"Capture: +{gt.CaptureRewardTl} ₺ + {gt.HourlyTributeTl} ₺/h",
                    ActivityCategory.Challenge, gt.Center);
            }
            foreach (ParkourAndPhotoQuestManager.ParkourCourseDef c in ParkourAndPhotoQuestManager.ParkourCourses)
            {
                Add("ch_parkour_" + c.NameEn, c.NameTr, c.NameEn, $"İlk seferde {c.RewardTl} ₺", $"{c.RewardTl} ₺ first clear", ActivityCategory.Challenge, c.StartPos);
            }
        }
    }
}
