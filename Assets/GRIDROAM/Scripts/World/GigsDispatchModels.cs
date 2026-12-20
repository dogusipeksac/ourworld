using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    // ========================================================================= COURIER
    public enum ParcelSize
    {
        Small = 0,
        Medium = 1,
        Large = 2
    }

    public sealed class CourierParcel
    {
        public PaintableHouse House;
        public ParcelSize Size;
        public float WeightKg;
        public bool IsFragile;
        public float Integrity = 100f; // 0..100
        public bool CustomerNotHome;
        public bool WasDeferredRetry;
        public bool DeliveredToNeighbour;
        public float TimeWindowSec;
        public string ContentsTr;
        public string ContentsEn;

        public bool IsBroken => IsFragile && Integrity <= 0.1f;
        public bool IsDamaged => IsFragile && Integrity < 60f && Integrity > 0.1f;
    }

    // ========================================================================= ROADSIDE
    public enum RoadsideCallType
    {
        FlatTyre = 0,
        DeadBattery = 1,
        OutOfFuel = 2,
        TowNeeded = 3
    }

    public struct RoadsideCallDef
    {
        public RoadsideCallType Type;
        public string TitleTr;
        public string TitleEn;
        public string SymptomTr;
        public string SymptomEn;
        public string ToolTr;
        public string ToolEn;
        public string StepTr;
        public string StepEn;
        public float BaseRepairSeconds;
        public int BasePayBonusTl;
    }

    // ========================================================================= MOVING
    public enum MovingItemWeight
    {
        Standard = 0,
        Heavy = 1,
        Fragile = 2
    }

    public sealed class MovingCargoItem
    {
        public string NameTr;
        public string NameEn;
        public MovingItemWeight Kind;
        public int LoadStepsRequired; // 2 for Heavy without dolly, 1 otherwise
        public int LoadStepsDone;
        public int UnloadStepsDone;
        public bool IsBroken;
        public GameObject Visual;
    }

    /// <summary>
    /// Pure data & rules for realistic Dispatch Jobs (Moto Courier, Roadside Assistance, Moving).
    /// </summary>
    public static class GigsDispatchModels
    {
        public static readonly RoadsideCallDef[] RoadsideDefs =
        {
            new RoadsideCallDef
            {
                Type = RoadsideCallType.FlatTyre,
                TitleTr = "Patlak Lastik", TitleEn = "Flat Tyre",
                SymptomTr = "Sağ ön lastik tamamen inmiş, jant yere oturmuş.",
                SymptomEn = "Front right tyre is flat, rim sitting on asphalt.",
                ToolTr = "Kriko & Stepne", ToolEn = "Jack & Spare",
                StepTr = "Kriko kaldırılıyor, stepne takılıp bijonlar sıkılıyor…",
                StepEn = "Lifting jack, swapping spare wheel and torquing lugs…",
                BaseRepairSeconds = 4.6f, BasePayBonusTl = 15
            },
            new RoadsideCallDef
            {
                Type = RoadsideCallType.DeadBattery,
                TitleTr = "Bitik Akü", TitleEn = "Dead Battery",
                SymptomTr = "Kontak tık ediyor, farlar sönük ve marş dönmüyor.",
                SymptomEn = "Ignition clicks, dim headlights, engine won't crank.",
                ToolTr = "Takviye Kablosu", ToolEn = "Jumper Cables",
                StepTr = "Takviye kabloları bağlandı, akü şarj edilip marş deneniyor…",
                StepEn = "Jumper cables clamped, charging battery and cranking…",
                BaseRepairSeconds = 4.0f, BasePayBonusTl = 10
            },
            new RoadsideCallDef
            {
                Type = RoadsideCallType.OutOfFuel,
                TitleTr = "Yakıt Bitmiş", TitleEn = "Out of Fuel",
                SymptomTr = "Motor tekleyerek stop etmiş, yakıt göstergesi sıfırda.",
                SymptomEn = "Engine sputtered out, fuel gauge reads empty.",
                ToolTr = "Yedek Bidon (5L)", ToolEn = "Fuel Jerrycan (5L)",
                StepTr = "Depoya 5L benzin dolduruluyor, yakıt hattı havası alınıyor…",
                StepEn = "Pouring 5L petrol and priming the fuel line…",
                BaseRepairSeconds = 3.6f, BasePayBonusTl = 10
            },
            new RoadsideCallDef
            {
                Type = RoadsideCallType.TowNeeded,
                TitleTr = "Çekici Gerekli", TitleEn = "Tow Needed",
                SymptomTr = "Kaputtan yoğun duman çıktı, motor kilitlendi — yolda yürümez.",
                SymptomEn = "Heavy smoke from hood, engine seized — cannot be driven.",
                ToolTr = "Çekici Kancası", ToolEn = "Tow Hook & Winch",
                StepTr = "Çekici kancası takılıyor, araç güvenli şeride alınıp sevk ediliyor…",
                StepEn = "Securing tow hook, winching and dispatching flatbed…",
                BaseRepairSeconds = 5.4f, BasePayBonusTl = 45
            }
        };

        private static readonly (string tr, string en, ParcelSize size, float kg, bool fragile)[] ParcelTemplates =
        {
            ("Evrak Zarfı", "Document Envelope", ParcelSize.Small, 0.5f, false),
            ("Kitap Paketi", "Book Parcel", ParcelSize.Small, 1.8f, false),
            ("Porselen Fincan", "Porcelain Cups", ParcelSize.Medium, 2.6f, true),
            ("Elektronik Kutu", "Electronics Box", ParcelSize.Medium, 3.8f, true),
            ("Cam Vazo", "Glass Vase", ParcelSize.Medium, 3.1f, true),
            ("Market Kolisi", "Grocery Box", ParcelSize.Large, 8.5f, false),
            ("Küçük Ev Aleti", "Kitchen Appliance", ParcelSize.Large, 11.4f, true),
            ("Yedek Parça", "Auto Parts", ParcelSize.Large, 13.0f, false)
        };

        private static readonly (string tr, string en, MovingItemWeight kind)[] StandardMoveItems =
        {
            ("Kitap Kolisi", "Book Box", MovingItemWeight.Standard),
            ("Kıyafet Kolisi", "Clothing Box", MovingItemWeight.Standard),
            ("Mutfak Kolisi", "Kitchen Box", MovingItemWeight.Standard)
        };

        private static readonly (string tr, string en, MovingItemWeight kind)[] FragileMoveItems =
        {
            ("Kristal Avize", "Crystal Chandelier", MovingItemWeight.Fragile),
            ("Porselen Takımı", "Porcelain Set", MovingItemWeight.Fragile),
            ("Akıllı TV", "Flatscreen TV", MovingItemWeight.Fragile)
        };

        private static readonly (string tr, string en, MovingItemWeight kind)[] HeavyMoveItems =
        {
            ("Çamaşır Makinesi", "Washing Machine", MovingItemWeight.Heavy),
            ("Buzdolabı", "Refrigerator", MovingItemWeight.Heavy),
            ("Üçlü Koltuk", "3-Seat Sofa", MovingItemWeight.Heavy)
        };

        public static CourierParcel CreateParcel(PaintableHouse house, GigContractTier tier, bool allowNotHome, float distanceM)
        {
            int idx = Random.Range(0, ParcelTemplates.Length);
            // Higher tiers bias toward fragile & heavier parcels
            if (tier >= GigContractTier.Express && Random.value < 0.55f)
            {
                int[] highIdx = { 2, 3, 4, 6, 7 };
                idx = highIdx[Random.Range(0, highIdx.Length)];
            }
            var t = ParcelTemplates[idx];
            float windowSec = (tier == GigContractTier.Vip ? 34f : tier == GigContractTier.Express ? 38f : 44f) + distanceM * 0.16f;
            if (SaveManager.Instance != null && SaveManager.Instance.Data.hasCourierThermalBox) windowSec += 8f;

            return new CourierParcel
            {
                House = house,
                Size = t.size,
                WeightKg = t.kg,
                IsFragile = t.fragile,
                Integrity = 100f,
                CustomerNotHome = allowNotHome && Random.value < 0.34f,
                TimeWindowSec = windowSec,
                ContentsTr = t.tr,
                ContentsEn = t.en
            };
        }

        public static RoadsideCallDef GetRoadsideDef(RoadsideCallType type)
        {
            int idx = Mathf.Clamp((int)type, 0, RoadsideDefs.Length - 1);
            return RoadsideDefs[idx];
        }

        public static MovingCargoItem CreateMovingItem(MovingItemWeight kind, bool hasDolly)
        {
            (string tr, string en, MovingItemWeight kind) pick;
            if (kind == MovingItemWeight.Heavy) pick = HeavyMoveItems[Random.Range(0, HeavyMoveItems.Length)];
            else if (kind == MovingItemWeight.Fragile) pick = FragileMoveItems[Random.Range(0, FragileMoveItems.Length)];
            else pick = StandardMoveItems[Random.Range(0, StandardMoveItems.Length)];

            return new MovingCargoItem
            {
                NameTr = pick.tr,
                NameEn = pick.en,
                Kind = kind,
                LoadStepsRequired = (kind == MovingItemWeight.Heavy && !hasDolly) ? 2 : 1
            };
        }

        public static string ParcelSizeLabel(ParcelSize size, bool en)
        {
            switch (size)
            {
                case ParcelSize.Small: return en ? "Small" : "Küçük";
                case ParcelSize.Large: return en ? "Large" : "Büyük";
                default: return en ? "Medium" : "Orta";
            }
        }
    }
}
