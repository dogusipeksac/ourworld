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
        public bool specialTankOwned;
        public bool bosphorusMissionDone;
        public int bosphorusMissionStep;
        public int itemsDay = -1;
        public List<int> takenToday = new List<int>();
        /// <summary>Wreck yards found, chests opened there and one-time finds (SeaWrecks).</summary>
        public List<string> wrecks = new List<string>(), chests = new List<string>(), relics = new List<string>();
    }

    public partial class SaveData
    {
        public DivingSave diving = new DivingSave();
    }
}
