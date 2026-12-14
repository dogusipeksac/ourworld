using System;

namespace OurWorld.IslandRules
{
    // Inputs from a native thermal callback or measured sustained overload, once per second.
    public struct HeatPolicy
    {
        public int Level { get; private set; }
        int hot, cool;
        public bool Sample(bool warning, bool severe, bool overloaded)
        {
            int old = Level;
            if (severe || warning || overloaded)
            {
                cool = 0;
                hot++;
                if (severe || hot >= 5)
                {
                    Level = severe ? 2 : Math.Min(2, Level + 1);
                    hot = 0;
                }
            }
            else
            {
                hot = 0;
                if (++cool >= 45)
                {
                    Level = Math.Max(0, Level - 1);
                    cool = 0;
                }
            }
            return Level != old;
        }
    }
}
