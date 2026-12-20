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
