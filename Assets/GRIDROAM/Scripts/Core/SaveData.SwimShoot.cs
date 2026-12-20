namespace OurWorld.Core
{
    public partial class SaveData
    {
        // --- Swimming career & personal bests ---
        public int swimMatchesPlayed;
        public int swimGoldMedals;
        public int swimSilverMedals;
        public int swimBronzeMedals;
        public int swimLeagueTier;
        public int swimLeaguePoints;
        public float bestSwim50mFreeSeconds;
        public float bestSwim100mFreeSeconds;
        public float bestSwim200mFreeSeconds;
        public float bestSwim50mBreastSeconds;
        public int swimBestStrokeCombo;
        public int swimPerfectTurns;
        public int swimPerfectStarts;

        // --- Shooting range career, ISSF decimal PBs & licence progression ---
        public int shootingSeriesCompleted;
        public int shootingQualificationsPassed;
        public int shootingFinalsWon;
        public int shootingLicenceTier; // 0 = Club, 1 = Sport C, 2 = National B, 3 = Master A
        public int shootingLicenceXp;
        public float bestShooting10mPistolDecimal;
        public float bestShooting25mPrecisionDecimal;
        public float bestShooting100mRifleDecimal;
        public int bestShootingIpscScore;
        public int bestShootingTrapScore;
        public int shootingTotalInnerTens;
        public int shootingSafetyPenalties;
    }
}
