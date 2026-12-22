using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    public partial class SaveData
    {
        public List<FarmSoilState> farmSoils = new List<FarmSoilState>();
        public List<FarmCareState> farmCare = new List<FarmCareState>();
        public float[] farmGradeValue = new float[27];
        public int farmIrrigationPaidDay = -1;
        public int farmCompost;
        public bool farmTractor;
        public int farmTractorPaidDay = -1;
        /// <summary>The first Aydos farm and the first car service were replaced by the new simulations: what was paid for them is returned once.</summary>
        public bool oldSitesClosed;
        public int oldSitesRefund; // still to be announced to the player

        public void CloseOldSites()
        {
            if (oldSitesClosed) return;
            oldSitesClosed = true;
            int[] parcels = { 550, 1250, 2400 };
            int refund = extraChickens * 120 + extraSheep * 200 + extraCows * 320 + (farmTractor ? 900 : 0);
            for (int i = 0; i < Math.Min(unlockedFarmParcels, parcels.Length); i++) refund += parcels[i];
            refund += Machine(hasDairyMachine, 450, dairyMachineLevel) + Machine(hasKettleMachine, 350, kettleMachineLevel)
                    + Machine(hasMillMachine, 520, millMachineLevel) + Machine(hasLoomMachine, 600, loomMachineLevel);
            // Foam machine and dyno bench only served the old service; the customer workshop is free to take over now.
            refund += (hasProWashCannon ? 520 : 0) + (hasDynoTuningBench ? 1150 : 0) + (automotive != null && automotive.workshop != null && automotive.workshop.owned ? 3500 : 0);
            hasProWashCannon = hasDynoTuningBench = false;
            money += refund;
            oldSitesRefund = refund;
            extraChickens = extraSheep = extraCows = unlockedFarmParcels = 0;
            farmTractor = hasDairyMachine = hasKettleMachine = hasMillMachine = hasLoomMachine = false;
            farmMachineJobs?.Clear();
            farmOrders?.Clear();
            farmAnimals?.Clear();
            farmPlots?.RemoveAll(p => p == null || string.IsNullOrEmpty(p.plotId) || p.plotId.StartsWith("aydos_plot") || p.plotId.StartsWith("parcel"));
        }

        private static int Machine(bool owned, int cost, int level) => owned ? cost + (level > 1 ? 450 : 0) + (level > 2 ? 900 : 0) : 0;
    }

    [Serializable]
    public class FarmSoilState
    {
        public string id;
        public float moisture = .5f;
        public float fertility = .85f;
        public float pests;
        public float weeds;
        public float stress;
        public int previousCrop;
        public float lastHour = -1;
    }

    [Serializable]
    public class FarmCareState
    {
        public string id;
        public float health = 1f;
        public float happiness = .8f;
        public float feed = 1f;
        public float water = 1f;
        public float lastHour = -1;
        public float remainingHours;
        public bool initialized;
    }
}
