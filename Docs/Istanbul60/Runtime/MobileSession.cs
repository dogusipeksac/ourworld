using UnityEngine;
using OurWorld.Core;

namespace OurWorld.Istanbul
{
    // Owned by GraphicsProfileManager. Feed samples on Unity's main thread.
    public sealed class MobileSession
    {
        readonly GraphicsProfileManager profiles;
        readonly int preferredFps;
        GraphicsTier preference;
        HeatPolicy heat;

        public MobileSession(GraphicsProfileManager manager, int fps)
        {
            profiles = manager;
            preference = profiles.CurrentTier;
            preferredFps = fps;
            Application.targetFrameRate = preferredFps;
        }

        public void PreferenceChanged(GraphicsTier desired)
        {
            preference = desired;
            Apply();
        }

        public void TickSecond(bool warning, bool severe, bool overBudget)
        {
            if (heat.Sample(warning, severe, overBudget)) Apply();
        }

        void Apply()
        {
            var target = heat.Level == 0 ? preference : GraphicsTier.Low;
            if (profiles.CurrentTier != target) profiles.ApplyTier(target, persist: false);
            Application.targetFrameRate = heat.Level == 2 ? 30 : preferredFps;
        }
    }
}
