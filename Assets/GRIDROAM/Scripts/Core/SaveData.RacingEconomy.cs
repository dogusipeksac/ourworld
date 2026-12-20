namespace OurWorld.Core
{
    public partial class SaveData
    {
        public int ownerEconomyLastHour = -1;
        public int ownerEconomyHours;
        public int ownerEconomyEvent;
        public int ownerEconomyGross;
        public int ownerEconomyCosts;
        public int ownerRentPending;
        public int[] ownerInvestmentHours = new int[6];
        public int racingLastFee;
        public int racingLastPrize;
        public int racingLastScore;
        public int[] dealershipPurchaseDay = new int[5];
        public float[] dealershipMileage = new float[5];
        public float dealershipLastOdometer;
    }
}
