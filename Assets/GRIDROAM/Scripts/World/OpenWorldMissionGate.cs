using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Open-world rule for jobs vs. story missions: an active story mission no longer locks the player out of work.
    /// The first press warns that starting the job puts the mission on hold; pressing again within a few seconds
    /// cancels the mission (it can be restarted any time from its ★ map marker) and lets the job start.
    /// </summary>
    public static class OpenWorldMissionGate
    {
        private const float ConfirmWindow = 6f;
        private static string _confirmKey;
        private static float _confirmUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _confirmKey = null; _confirmUntil = 0f; }

        private static bool En => LocalizationService.IsEnglish;

        /// <summary>True when the job identified by <paramref name="jobKey"/> may start right now.</summary>
        public enum Shift { SideJob, Dispatch, Valet, Dolmus, BusDriver, Errand }

        /// <summary>One shift at a time: two of them would fight over the waypoint, the car and the HUD. Tells the player why.</summary>
        public static bool OtherShiftActive(Shift starting)
        {
            bool busy =
                (starting != Shift.SideJob && OurWorld.Jobs.JobManager.Instance != null && OurWorld.Jobs.JobManager.Instance.HasActiveJob) ||
                (starting != Shift.Dispatch && OpenWorldDispatchJobs.IsBusy) ||
                (starting != Shift.Valet && ValetParkingJob.Instance != null && ValetParkingJob.Instance.IsShiftActive) ||
                (starting != Shift.Dolmus && TransitAndDolmusManager.Instance != null && TransitAndDolmusManager.Instance.IsDolmusShiftActive) ||
                (starting != Shift.BusDriver && IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerDrivingBus);
            if (busy) PlayerModeController.Instance?.RaiseStatusMessage(En ? "Finish your current shift first." : "Önce elindeki vardiyayı bitir.");
            return busy;
        }

        public static bool AllowJobStart(string jobKey)
        {
            MissionManager mm = MissionManager.Instance;
            if (mm == null || mm.IsInFreeRoam) return true;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mm.IsDialoguePlaying)
            {
                mode?.RaiseStatusMessage(En ? "Finish the conversation first." : "Önce konuşmayı bitir.");
                return false;
            }
            if (mm.IsFailed)
            {
                mm.CancelActiveMission(notifyToast: false);
                return true;
            }
            if (_confirmKey == jobKey && Time.unscaledTime < _confirmUntil)
            {
                _confirmKey = null;
                mm.CancelActiveMission(notifyToast: false);
                mode?.RaiseStatusMessage(En
                    ? "📌 Story mission put on hold — continue it any time from its ★ map marker."
                    : "📌 Hikâye görevi beklemeye alındı — haritadaki ★ noktasından istediğin zaman devam edebilirsin.");
                return true;
            }
            _confirmKey = jobKey;
            _confirmUntil = Time.unscaledTime + ConfirmWindow;
            mode?.RaiseStatusMessage(En
                ? "📖 You have an active story mission. Starting this job puts it on hold (restart it from its ★ marker). Press again to start."
                : "📖 Aktif hikâye görevin var. Bu işe başlarsan görev beklemeye alınır (★ noktasından tekrar alırsın). Başlamak için tekrar bas.");
            return false;
        }
    }
}
