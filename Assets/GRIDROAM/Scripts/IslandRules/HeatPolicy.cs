using System;

namespace OurWorld.IslandRules
{
    /// <summary>
    /// Decides once per second whether the phone needs relief. Level 0 = the player's settings, 1 = low graphics, 2 = low graphics at 30 FPS.
    /// Load is judged against the frame rate that is allowed right now, so the 30 FPS cap can never look like overload by itself.
    /// </summary>
    public struct HeatPolicy
    {
        public const int CappedFps = 30;
        const int HotSeconds = 5, SevereSeconds = 3; // sustained load, never one heavy second
        const int CoolSeconds = 12;                  // clean seconds before one level is given back
        const int RelapseSeconds = 30, MaxHold = 8, ForgetSeconds = 60;

        public int Level { get; private set; }
        int hot, severeRun, cool, hold, sinceRelief, calm;

        /// <summary>Clean seconds needed now; doubles each time relief turned out to be too early, so a hot phone gets longer rests.</summary>
        public int CoolNeeded => CoolSeconds * Math.Max(1, hold);

        /// <summary>What one second of frames means. workMs is real CPU/GPU work, or 0 when the device cannot report it.</summary>
        public static void Judge(float frameMs, float workMs, int targetFps, out bool severe, out bool overloaded)
        {
            float budget = 1000f / Math.Max(1, targetFps);
            float load = workMs > 0.1f ? Math.Min(workMs, frameMs) : frameMs;
            overloaded = load > budget * 1.3f;
            severe = load > budget * 2f;
        }

        public bool Sample(bool warning, bool severe, bool overloaded)
        {
            int old = Level;
            if (sinceRelief > 0) sinceRelief--;
            if (severe || warning || overloaded)
            {
                cool = calm = 0;
                hot++;
                severeRun = severe ? severeRun + 1 : 0;
                bool jump = severeRun >= SevereSeconds;
                if ((jump || hot >= HotSeconds) && Level < 2)
                {
                    Level = jump ? 2 : Level + 1;
                    if (sinceRelief > 0) hold = Math.Min(MaxHold, Math.Max(1, hold) * 2);
                    sinceRelief = 0;
                    hot = severeRun = 0;
                }
            }
            else
            {
                hot = severeRun = 0;
                if (Level > 0)
                {
                    if (++cool >= CoolNeeded)
                    {
                        Level--;
                        cool = 0;
                        sinceRelief = RelapseSeconds;
                    }
                }
                else if (++calm >= ForgetSeconds) hold = 1;
            }
            return Level != old;
        }
    }
}
