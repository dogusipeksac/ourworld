using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Automotive;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Core
{
    [Serializable] public sealed class ParkingBest { public string id; public int score, tries; public float seconds; }
    [Serializable] public sealed class ParkingRecord { public int day, score, collisions, corrections; public float seconds; public string place, kind; public bool assisted; }
    [Serializable] public sealed class ParkingTicket { public int day, amount; public string reasonTr, reasonEn; }
    [Serializable] public sealed class ParkingPass { public string lot, kind; public float untilHour; }

    [Serializable]
    public sealed class ParkingSave
    {
        public int xp, parked, perfect, cleanStreak, bestStreak, dailyDay = -1, dailyScore;
        public bool frontSensors = true, rearSensors = true, rearCamera = true, topCamera, guides = true, beeps = true;
        public List<ParkingBest> best = new List<ParkingBest>();
        public List<ParkingRecord> history = new List<ParkingRecord>();
        public List<ParkingTicket> tickets = new List<ParkingTicket>();
        public List<ParkingPass> passes = new List<ParkingPass>();
        public List<string> achievements = new List<string>();
        /// <summary>The player's car standing in a paid lot, so the fee is still due after loading.</summary>
        public string stayLot = "", stayReason = "";
        public float stayFrom = -1f;
        public bool stayTicketed;
    }

    public partial class SaveData { public ParkingSave parking = new ParkingSave(); }
}

namespace OurWorld.Parking
{
    public enum BayKind { Perpendicular, Angled, Parallel }
    public enum ParkMode { Any, Forward, Reverse, Parallel, Angle }
    public enum BumpKind { Curb, Object, Pillar, Vehicle, Pedestrian }

    [Serializable]
    public sealed class BayRow
    {
        public float x, z, y, dx, dz;      // first bay and step to the next one, local to the lot
        public float yaw;                  // direction a car faces when parked nose in
        public int count;
        public float width = 2.6f, length = 5.2f, slope;
        public string kind = "perp";
        public int[] disabled = Array.Empty<int>(), reserved = Array.Empty<int>(), empty = Array.Empty<int>();
        public BayKind Kind => kind == "parallel" ? BayKind.Parallel : kind == "angle" ? BayKind.Angled : BayKind.Perpendicular;
    }

    [Serializable] public sealed class LotLane { public float x, z, w, l, yaw; }

    [Serializable]
    public sealed class ParkingLotDef : NamedDef
    {
        public string env, noteTr, noteEn;
        /// <summary>Raises the paint where the road surface lies higher.</summary>
        public float x, y, z, yaw, w, l, lift;
        public float feePerHour, passPerDay, rentPerDay;
        public int level;
        public float fill = .6f;
        /// <summary>The bays already exist in the world: draw nothing.</summary>
        public bool existing;
        public bool crowd, dark, street;
        public BayRow[] rows = Array.Empty<BayRow>();
        public LotLane[] oneWay = Array.Empty<LotLane>(), keepClear = Array.Empty<LotLane>();
        public float promptX, promptZ;
        public string Note => LocalizationService.IsEnglish ? noteEn : noteTr;
        public Vector3 Origin => new Vector3(x, y, z);
        public Vector3 World(float lx, float lz, float ly = 0f) => Origin + Quaternion.Euler(0f, yaw, 0f) * new Vector3(lx, ly, lz);
    }

    [Serializable]
    public sealed class ParkingChallengeDef : NamedDef
    {
        public string lot, mode = "forward", tier = "beginner";
        public int row, bay, xp = 30, reward = 20;
        public float startX, startZ, startYaw, startY;
        public float seconds = 60f, hour = -1f;
        public int corrections = 2;
        public bool neighbours = true, noCollision;
        /// <summary>Extra free length (parallel) or width around the car; negative makes the gap tighter.</summary>
        public float tight;
        public string car = "";
        public ParkMode Mode => mode == "reverse" ? ParkMode.Reverse : mode == "parallel" ? ParkMode.Parallel : mode == "angle" ? ParkMode.Angle : ParkMode.Forward;
        public int Level => tier == "expert" ? 7 : tier == "advanced" ? 4 : tier == "intermediate" ? 2 : 1;
    }

    [Serializable] public sealed class ParkingAchievementDef : NamedDef { public string stat; public int need, reward; }

    [Serializable]
    public sealed class ParkingConfig
    {
        public int[] levelXp; public int ticketWrongBay, ticketOutside, ticketEntrance, ticketUnpaid, valetFee;
        public ParkingLotDef[] lots; public ParkingChallengeDef[] challenges; public ParkingAchievementDef[] achievements;
    }

    public static class ParkingCatalog
    {
        private static ParkingConfig _config;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() => _config = null;
        public static ParkingConfig Config => _config ?? (_config = JsonUtility.FromJson<ParkingConfig>(Resources.Load<TextAsset>("Automotive/ParkingConfig").text));
        public static ParkingLotDef Lot(string id) => Array.Find(Config.lots, l => l.id == id);
        public static ParkingChallengeDef Challenge(string id) => Array.Find(Config.challenges, c => c.id == id);

        public static int Level(int xp) { int l = 1; foreach (int need in Config.levelXp) if (xp >= need) l++; return l; }
        public static int NextXp(int xp) { foreach (int need in Config.levelXp) if (xp < need) return need; return -1; }

        /// <summary>One challenge a day, harder than its normal version and paying double.</summary>
        public static ParkingChallengeDef Daily(int day, int level)
        {
            ParkingChallengeDef[] open = Config.challenges.Where(c => c.Level <= level).ToArray();
            ParkingChallengeDef c = JsonUtility.FromJson<ParkingChallengeDef>(JsonUtility.ToJson(open[Mathf.Abs(day * 7 + 3) % open.Length]));
            c.id = "daily"; c.seconds *= .8f; c.reward *= 2; c.xp *= 2; c.noCollision = true; c.nameTr = "Günün parkı: " + c.nameTr; c.nameEn = "Park of the day: " + c.nameEn;
            return c;
        }
    }

    /// <summary>A marked space in world coordinates. Yaw points where the nose is when the car drove in forwards.</summary>
    public sealed class ParkingBay
    {
        public ParkingLotDef Lot; public int Row, Index; public BayKind Kind;
        public Vector3 Centre; public float Yaw, Width, Length, Slope;
        public bool Disabled, Reserved, Occupied;
        public Quaternion Rotation => Quaternion.Euler(-Slope, Yaw, 0f);
        public string Label => $"{(char)('A' + Row)}{Index + 1}";
    }

    public struct ParkingInput
    {
        /// <summary>Car centre in the bay frame (x right, z along the nose-in direction), and yaw relative to it.</summary>
        public Vector2 Offset; public float Angle;
        public float HalfWidth, HalfLength, BayWidth, BayLength;
        public BayKind Kind; public ParkMode Mode;
        /// <summary>Free space to the neighbours in metres; a value of 9 or more means nobody is there.</summary>
        public float GapLeft, GapRight, GapFront, GapRear;
        /// <summary>Parallel only: distance from the tyres on the kerb side to the kerb.</summary>
        public float CurbDistance;
        public int CurbHits, ObjectHits, PillarHits, VehicleHits, PedestrianHits, HardHits;
        public int Corrections, AllowedCorrections; public float Seconds, ParSeconds;
        public int WrongWay; public bool ForbiddenBay;
    }

    public sealed class ParkingResult
    {
        public int Score; public bool Inside, WrongDirection; public float Alignment, AngleError, SideError, DepthError, Overhang;
        public int Collisions; public float Seconds; public int Corrections;
        public readonly List<(string tr, string en, float points)> Notes = new List<(string, string, float)>();
        public string Grade => LocalizationService.IsEnglish
            ? Score >= 95 ? "Perfect parking" : Score >= 85 ? "Excellent" : Score >= 70 ? "Good" : Score >= 50 ? "Needs improvement" : "Failed"
            : Score >= 95 ? "Kusursuz park" : Score >= 85 ? "Çok iyi" : Score >= 70 ? "İyi" : Score >= 50 ? "Geliştirilmeli" : "Başarısız";
        public bool Passed => Score >= 70;
    }

    /// <summary>Scores the pose in which the car was really left. No Unity scene access, so every rule can be tested.</summary>
    public static class ParkingEvaluator
    {
        public static ParkingResult Evaluate(in ParkingInput p)
        {
            var r = new ParkingResult { Seconds = p.Seconds, Corrections = p.Corrections };
            float score = 100f;
            void Lose(float points, string tr, string en) { if (points < .5f) return; score -= points; r.Notes.Add((tr, en, points)); }

            float raw = Mathf.DeltaAngle(0f, p.Angle);
            bool noseOut = Mathf.Abs(raw) > 90f;
            float angle = Mathf.Abs(noseOut ? Mathf.DeltaAngle(180f, p.Angle) : raw);
            r.AngleError = angle; r.SideError = Mathf.Abs(p.Offset.x); r.DepthError = Mathf.Abs(p.Offset.y);
            r.Alignment = Mathf.Clamp01(1f - angle / 15f);
            r.Overhang = Outside(p.Offset, p.Angle, p.HalfWidth, p.HalfLength, p.BayWidth * .5f, p.BayLength * .5f);
            r.Inside = r.Overhang <= .03f;

            Lose(Mathf.Min(45f, r.Overhang * 75f), $"Çizgiyi {r.Overhang * 100f:0} cm aşıyor", $"{r.Overhang * 100f:0} cm over the line");
            Lose(Mathf.Min(30f, Mathf.Max(0f, angle - 1.2f) * 2.6f), $"Açı {angle:0.0}° kaçık", $"{angle:0.0}° off straight");
            float room = Mathf.Max(.12f, p.BayWidth * .5f - p.HalfWidth);
            if (p.Kind != BayKind.Parallel) Lose(Mathf.Clamp01((r.SideError - .08f) / room) * 14f, $"Ortadan {r.SideError * 100f:0} cm yanda", $"{r.SideError * 100f:0} cm off centre");
            else
            {
                Lose(Mathf.Min(22f, Mathf.Max(0f, p.CurbDistance - .35f) * 45f), $"Kaldırıma {p.CurbDistance * 100f:0} cm uzak", $"{p.CurbDistance * 100f:0} cm from the kerb");
                if (p.CurbDistance < .02f) Lose(10f, "Lastik kaldırıma çıktı", "Tyre on the kerb");
            }
            float depth = Mathf.Max(.2f, p.BayLength * .5f - p.HalfLength);
            Lose(Mathf.Clamp01((r.DepthError - .18f) / depth) * 8f, $"Yer boyunca {r.DepthError * 100f:0} cm kaçık", $"{r.DepthError * 100f:0} cm off along the bay");

            float side = Mathf.Min(p.GapLeft, p.GapRight), ends = Mathf.Min(p.GapFront, p.GapRear);
            if (p.Kind != BayKind.Parallel) Lose(Mathf.Clamp01((.42f - side) / .42f) * 12f, $"Yandaki araca {side * 100f:0} cm: kapı açılmaz", $"{side * 100f:0} cm to the next car: doors cannot open");
            else Lose(Mathf.Clamp01((.35f - ends) / .35f) * 10f, $"Öndeki ya da arkadaki araca {ends * 100f:0} cm", $"{ends * 100f:0} cm to the car in line");

            if (p.Mode == ParkMode.Reverse && !noseOut) { r.WrongDirection = true; Lose(35f, "Geri geri girmen gerekiyordu", "This one had to be reversed into"); }
            if (p.Mode == ParkMode.Forward && noseOut) { r.WrongDirection = true; Lose(35f, "Önden girmen gerekiyordu", "This one had to be entered forwards"); }
            if (p.Mode == ParkMode.Parallel && noseOut) { r.WrongDirection = true; Lose(20f, "Trafik yönünün tersine baktın", "Facing against the traffic"); }

            r.Collisions = p.ObjectHits + p.PillarHits + p.VehicleHits + p.PedestrianHits;
            Lose(p.CurbHits * 4f, $"{p.CurbHits} kaldırım teması", $"{p.CurbHits} kerb contacts");
            Lose(p.ObjectHits * 10f, $"{p.ObjectHits} engel teması", $"{p.ObjectHits} objects touched");
            Lose(p.PillarHits * 14f, $"{p.PillarHits} kolon ya da duvar teması", $"{p.PillarHits} pillar or wall contacts");
            Lose(p.VehicleHits * 18f, $"{p.VehicleHits} araca çarptın", $"{p.VehicleHits} cars hit");
            Lose(p.HardHits * 15f, "Sert çarpma", "Hard impact");
            Lose(p.PedestrianHits * 60f, "Yayaya çarptın", "You hit a pedestrian");
            Lose(p.WrongWay * 6f, "Tek yönde ters gittin", "Drove against the one-way lane");
            Lose(Mathf.Min(16f, Mathf.Max(0, p.Corrections - p.AllowedCorrections) * 3f), $"{p.Corrections} yön değişimi", $"{p.Corrections} direction changes");
            if (p.ParSeconds > 0f) Lose(Mathf.Min(12f, Mathf.Max(0f, p.Seconds - p.ParSeconds) * .3f), $"Süre {p.Seconds:0} sn (hedef {p.ParSeconds:0})", $"Took {p.Seconds:0} s (target {p.ParSeconds:0})");
            if (p.ForbiddenBay) Lose(40f, "Bu yer sana ait değil", "You may not use this space");
            if (!r.Inside && r.Overhang > .8f) score = Mathf.Min(score, 45f);
            if (p.PedestrianHits > 0) score = Mathf.Min(score, 40f);
            r.Score = Mathf.Clamp(Mathf.RoundToInt(score), 0, 100);
            return r;
        }

        /// <summary>How far the worst corner of the body sticks out of the marked rectangle, in metres.</summary>
        public static float Outside(Vector2 at, float angle, float hw, float hl, float bw, float bl)
        {
            float a = angle * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), worst = 0f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? hw : -hw, z = (i & 2) == 0 ? hl : -hl;
                float px = at.x + x * c + z * s, pz = at.y - x * s + z * c;
                worst = Mathf.Max(worst, Mathf.Max(Mathf.Abs(px) - bw, Mathf.Abs(pz) - bl));
            }
            return worst;
        }
    }
}
