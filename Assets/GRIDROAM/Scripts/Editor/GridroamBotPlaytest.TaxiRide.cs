#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static void TaxiFailure(string reason) => OnLog(reason, "", LogType.Error);

        private static IEnumerator Play_taxiride()
        {
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            OurWorld.Missions.MissionManager.Instance?.CancelActiveMission(notifyToast: false);
            StoryIntroOverlay.DismissIfShowing();
            yield return 1f;
            yield return CloseEverything();
            var taxi = IslandTaxiSystem.EnsureInstance();
            var data = SaveManager.Instance.Data;
            var approach = new List<Vector3>();
            var path = new List<Vector3>();
            Vector3 start = new Vector3(6, .3f, 0), end = new Vector3(-116, .2f, -58);
            if (!MapGpsRouter.TaxiRoute(start, new Vector3(-855, 0, 195), approach, path) ||
                !path.Exists(p => Mathf.Abs(p.z) < 8 && p.x < -540 && p.x > -800)) TaxiFailure("taxi bridge route");
            if (!MapGpsRouter.TaxiRoute(start, end, approach, path)) { TaxiFailure("no taxi route"); yield break; }
            Note($"Taxi path: {string.Join(" ",path)} approach: {string.Join(" ",approach)}");
            Mode.FootController.TeleportTo(path[0] + new Vector3(0,.25f,4.1f), Quaternion.identity);
            yield return .5f;
            var expenses = Object.FindAnyObjectByType<LivingCostSystem>();
            bool expenseEnabled = expenses != null && expenses.enabled;
            var discovery = Object.FindAnyObjectByType<LandmarkDiscoverySystem>();
            bool discoveryEnabled = discovery != null && discovery.enabled;
            var goals = Object.FindAnyObjectByType<ProgressionGoalsRunner>();
            bool goalsEnabled = goals != null && goals.enabled;
            if (expenses != null) expenses.enabled = false;
            if (discovery != null) discovery.enabled = false;
            if (goals != null) goals.enabled = false;
            GameObject barrier = null;
            try
            {
                data.money = 199;
                if (taxi.RequestRide(end, "AVM", out string error)) { TaxiFailure("accepted underfunded taxi"); yield break; }
                data.money = 1000;
                FastTravelChoiceModal.Show(end, "AVM");
                InvokePrivate(FastTravelChoiceModal.Instance, "HandleTaxi");
                if (!taxi.RideActive) { TaxiFailure("taxi refused via menu"); yield break; }
                if (data.money != 1000 || taxi.RequestRide(end, "AVM", out _)) TaxiFailure("early charge or double booking");
                float until = Time.realtimeSinceStartup + 155f;
                float report = 0;
                bool rode = false, stopped = false;
                float peak = 0f;
                barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
                barrier.name = "TaxiTestBarrier";
                barrier.transform.position = new Vector3(-35f, 1f, 1.35f);
                barrier.transform.localScale = new Vector3(.1f, 2f, 5f);
                while (taxi.RideActive && Time.realtimeSinceStartup < until)
                {
                    if (!taxi.HasRider && Mode.IsModalLocked)
                    {
                        Note("Before boarding: " + DescribeModal());
                        StoryIntroOverlay.DismissIfShowing();
                        if (Mode.IsModalLocked) yield return CloseEverything();
                    }
                    if (taxi.HasRider)
                    {
                        peak = Mathf.Max(peak, taxi.RideSpeedKmh);
                        if (!stopped && taxi.LiveTaxi.transform.position.x < -33f)
                        {
                            TaxiFailure("taxi crossed or clipped barrier");
                            break;
                        }
                        if (!stopped && taxi.RideObstacle == barrier.GetComponent<Collider>() && taxi.RideSpeedKmh < .2f)
                        {
                            Note($"Stopped at {taxi.LiveTaxi.transform.position} before barrier");
                            stopped = true;
                            barrier.SetActive(false);
                        }
                    }
                    if (Time.realtimeSinceStartup > report)
                    {
                        report = Time.realtimeSinceStartup + 5;
                        float sigGap = TrafficSignalNetwork.QueryVehicleStopGap(taxi.LiveTaxi.transform.position, taxi.LiveTaxi.transform.forward, out bool sigRed, out bool sigPed);
                        string sigInfo = float.IsInfinity(sigGap) ? "none" : $"{(sigRed ? "red" : (sigPed ? "crosswalk" : "wait"))}@{sigGap:F1}m";
                        Note($"Taxi progress {taxi.RideSpeedKmh:F1} km/h obstacle={taxi.RideObstacle?.name} {taxi.RideObstacle?.bounds} {taxi.RideObstacle?.transform.root.name} signal={sigInfo} {taxi.LiveTaxi.transform.position:F2} player={Mode.ActiveWorldPosition:F2} locked={Mode.IsModalLocked} time={Time.timeScale} active={taxi.isActiveAndEnabled}");
                    }
                    if (taxi.HasRider && !rode)
                    {
                        rode = true;
                        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                            yield return CaptureCameraShot(System.IO.Path.GetFullPath("Logs/taxi.png"), null, null, 76, true);
                        Note($"Boarded {Mode.ActiveWorldPosition} cash={data.money}");
                        if (data.money != 800 || !Mode.IsModalLocked) TaxiFailure("taxi boarding");
                    }
                    yield return .2f;
                }
                Note($"Peak taxi speed {peak:F1} km/h");
                if (!stopped || peak < 50f) TaxiFailure("taxi braking or cruising speed");
                Note($"Taxi end {Mode.ActiveWorldPosition} car={taxi.LiveTaxi.transform.position} cash={data.money} locked={Mode.IsModalLocked}");
                if (!rode || taxi.RideActive || Mode.IsModalLocked || !Mode.FootController.enabled ||
                    Vector3.Distance(Mode.ActiveWorldPosition, path[^1]) > 9f || data.money != 800) TaxiFailure("taxi arrival failed");
            }
            finally
            {
                if (barrier != null) Object.Destroy(barrier);
                if (expenses != null) expenses.enabled = expenseEnabled;
                if (discovery != null) discovery.enabled = discoveryEnabled;
                if (goals != null) goals.enabled = goalsEnabled;
            }
        }
    }
}
#endif
