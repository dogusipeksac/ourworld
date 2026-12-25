using OurWorld.Fishing;
using OurWorld.World;

namespace OurWorld.UI
{
    /// <summary>
    /// What an activity that has its own strip at the top of the screen needs from the shared HUD: the mission card
    /// lies under the strip, and punching or jumping means nothing while the player sits in a boat or stands at the table.
    /// </summary>
    public static class ActivityHud
    {
        /// <summary>The activity has its own buttons, so the on-foot action buttons and the interact pill step aside.</summary>
        public static bool OwnControls =>
            (LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating) ||
            (FishingSkiff.Instance != null && FishingSkiff.Instance.Aboard) ||
            (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying);

        private static bool Dolmus => TransitAndDolmusManager.Instance != null && TransitAndDolmusManager.Instance.IsDolmusShiftActive;

        /// <summary>A shift strip sits where the parking strip would be.</summary>
        public static bool ShiftStrip =>
            Dolmus || OpenWorldDispatchJobs.IsBusy || (ValetParkingJob.Instance != null && ValetParkingJob.Instance.IsShiftActive);

        public static bool CoversMissionCard =>
            OwnControls || OpenWorldDispatchJobs.IsBusy || Dolmus ||
            (IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus);
    }
}
