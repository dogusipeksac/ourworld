namespace OurWorld.Core
{
    public partial class SaveData
    {
        // Gigs & Dispatch: customer ratings (1.0 .. 5.0)
        public float simitRating = 4.0f;
        public float buskingRating = 4.0f;
        public float courierRating = 4.0f;
        public float roadsideRating = 4.0f;
        public float movingRating = 4.0f;

        // Gigs & Dispatch: daily streaks and career stats
        public int gigDailyStreak;
        public int gigLastActiveDay = -1;
        public int gigBestDailyStreak;
        public int gigBestSingleRunTl;
        public int gigTotalEarnedTl;
        public int simitShiftsDone;
        public int buskingShiftsDone;

        // Simit stand: fresh/stale inventory, price tier, municipal permit (zabıta)
        public int simitStockFresh = 12;
        public int simitStockStale;
        public float simitStockBakedGameHour = -1f;
        public int simitStockBakedDay = -1;
        public bool hasSimitPermit;
        public int simitPriceTier = 1; // 0 = budget (12 TL), 1 = fair (16 TL), 2 = high (24 TL)
        public int simitZabitaFinesCount;

        // Busking: instruments, unlocks, song repetition fatigue
        public int buskingSelectedInstrument; // 0 = Bağlama, 1 = Gitar, 2 = Kemençe, 3 = Ney
        public int buskingUnlockedInstrumentMask = 1; // bit 0 = Bağlama unlocked by default
        public int buskingLastSongIndex = -1;
        public int buskingSameSongStreak;

        // Dispatch upgrades & detailed records
        public bool hasMovingDolly;
        public bool hasRoadsideProKit;
        public bool hasCourierThermalBox;
        public int courierFragileDelivered;
        public int courierNotHomeResolved;
        public int roadsideWrongDiagnoses;
        public int movingBrokenItems;
    }
}
