using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    [Serializable] public sealed class BaitStack { public string id; public int count; }

    /// <summary>One individual fish the player owns.</summary>
    [Serializable]
    public sealed class CaughtFish
    {
        public int uid;
        public string species, location, bait;
        public float kg, cm;
        public int quality;      // 0 poor, 1 good, 2 fine, 3 trophy
        public bool golden, legal, stored;
        public int day;
        public float hour;
        public float freshness;  // frozen value while in cold storage
    }

    [Serializable]
    public sealed class FishRecord
    {
        public string species, bestLocation, bestBait;
        public int caught, released, firstDay, bestDay;
        public float bestKg, bestCm, bestHour;
    }

    [Serializable] public sealed class FishingTask { public string id; public float progress; public bool claimed; public List<string> seen = new List<string>(); }

    [Serializable]
    public sealed class FishingSimSave
    {
        public int version;
        public List<string> owned = new List<string>();
        public List<string> equipped = new List<string>();
        public string bait = "bread";
        public List<BaitStack> baits = new List<BaitStack>();
        public float baitDepth = 0.6f;     // 0 surface, 1 bottom
        public float drag = 0.45f;
        public bool relaxed;
        public float lineWear;
        public int nextUid = 1;
        public List<CaughtFish> fish = new List<CaughtFish>();
        public List<FishRecord> records = new List<FishRecord>();
        public int totalCaught, totalReleased, totalLost, lineBreaks, trophies, goldens, undergunned, revenue;
        public float totalKg, biggestKg;
        public string biggestSpecies;
        public int dailyDay = -1, weeklyWeek = -1;
        public List<FishingTask> daily = new List<FishingTask>();
        public List<FishingTask> weekly = new List<FishingTask>();
        public List<string> achievements = new List<string>();
        public int keepDay = -1;
        public List<BaitStack> keptToday = new List<BaitStack>();
        public List<BaitStack> soldToday = new List<BaitStack>();
    }

    public partial class SaveData
    {
        public FishingSimSave fishingSim = new FishingSimSave();
    }
}
