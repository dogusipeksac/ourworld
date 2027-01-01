using System.Collections.Generic;

namespace OurWorld.Core
{
    public partial class SaveData
    {
        // First-3-minute optional starter onboarding guide progress (0..4, 4 = finished)
        public int starterGuideStep;
        public bool starterGuideDismissed;
        public List<string> visitedGuideDistrictIds = new List<string>();
    }
}
