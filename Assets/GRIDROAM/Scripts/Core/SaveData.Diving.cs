using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    [Serializable]
    public sealed class DivingSave
    {
        public int dives, pearls, speared;
        public float deepestM, longestSeconds, biggestKg;
        public bool wreckFound, chestOpened;
        public int itemsDay = -1;
        public List<int> takenToday = new List<int>();
    }

    public partial class SaveData
    {
        public DivingSave diving = new DivingSave();
    }
}
