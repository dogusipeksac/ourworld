namespace OurWorld.Core
{
    public partial class SaveData
    {
        public int fishingCoolerTier;
        public int fishingLineTier;
        public int fishingReelTier;
        public int fishingDay = -1;
        public int[] fishingDailyKept = new int[14];
        public int[] fishingDailySold = new int[14];
        public float[] fishingStockKg = new float[14];
        public float[] fishingStockHourSum = new float[14];
        public int[] fishingTrackedCount = new int[14];
        public int fishingReleased;
        public int[] fishingUndersizedStock = new int[14];
        public int fishingFines;
        public bool fishingKeepUndersized;
        public int fishingSnapped;
        public int fishingTournamentDay = -1;
        public float fishingTournamentBest;
        public int fishingTournamentPaidDay = -1;
    }
}
