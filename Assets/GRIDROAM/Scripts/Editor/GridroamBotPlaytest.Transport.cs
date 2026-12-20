#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_transport()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var d = SaveManager.Instance.Data;
            d.hasVehicleKeys = true;
            OurWorld.Missions.MissionManager.Instance?.CancelActiveMission(notifyToast: false); // story missions gate job starts
            float originalScale = Time.timeScale;
            Time.timeScale = 3f;
            try
            {
                _context = "taxi meter";
                int day = TransportShift.TaxiFare(1f, 60f, 12f);
                int night = TransportShift.TaxiFare(1f, 60f, 2f);
                Note($"fare day={day} night={night}");
                if (day != 141 || night != 176 || TransportShift.TaxiFare(1f, 60f, 6f) != day)
                    Note("BUG: incorrect taxi tariff");
                yield return EnsureDriving();
                var taxi = IslandTaxiSystem.Instance;
                var car = Mode.CurrentVehicle;
                if (taxi == null || car == null) { Note("BUG: taxi unavailable"); yield break; }
                int taxiBefore = d.transportTaxiShifts;
                var jobs = JobManager.Instance;
                if (jobs != null && jobs.TryStartJob(JobType.Taxi))
                {
                    car = Mode.CurrentVehicle;
                    car.TeleportAndReset(jobs.ActiveWaypointPosition + Vector3.up * 0.25f, Quaternion.identity);
                    yield return 4f;
                    if (taxi.Meter.Active)
                    {
                        float rating = taxi.Meter.Rating;
                        taxi.Meter.RecordCrash();
                        if (taxi.Meter.Rating >= rating) Note("BUG: crash did not change rating");
                        // Feed a measured driving sample without teleporting the physical car.
                        Vector3 origin = car.transform.position;
                        for (int i = 1; i <= 20; i++) taxi.Meter.Sample(origin + Vector3.forward * i * 5f, 18f, 1f);
                        taxi.Meter.Sample(origin, 0f, 1f);
                        car.TeleportAndReset(jobs.ActiveWaypointPosition + Vector3.up * 0.25f, Quaternion.identity);
                        yield return 4f;
                        Note($"taxi gross={d.transportLastGross} fuel={d.transportLastFuel} net={d.transportLastNet} rating={d.transportLastRating:F2}");
                        if (d.transportTaxiShifts != taxiBefore + 1 || d.transportLastFuel <= 0 ||
                            d.transportLastNet != d.transportLastGross - d.transportLastFuel)
                            Note("BUG: taxi settlement missing or incorrect");
                    }
                    else Note("BUG: taxi meter boarding hook not installed or pickup failed");
                    if (jobs.HasActiveJob) jobs.CancelActiveJob();
                }
                else Note("BUG: taxi job did not start");

                _context = "dolmus terminal and leg";
                var dolmus = TransitAndDolmusManager.Instance;
                if (dolmus == null) { Note("BUG: dolmus missing"); yield break; }
                dolmus.StartDolmusShift();
                car = Mode.CurrentVehicle;
                if (!dolmus.IsDolmusShiftActive || car == null) { Note("BUG: dolmus start failed"); yield break; }
                car.TeleportAndReset(dolmus.DolmusTarget + Vector3.up * 0.25f, Quaternion.identity);
                yield return 4f;
                if (dolmus.WaitingForChange) Note("BUG: terminal departed before filling");
                for (int i = 0; i < 30 && !dolmus.WaitingForChange; i++) yield return 1f;
                if (!dolmus.WaitingForChange) Note("BUG: terminal did not fill");
                else
                {
                    dolmus.HandleChangeChosen(dolmus.ExpectedChange);
                    if (dolmus.DolmusOnboardCount != 8) Note("BUG: terminal did not fill capacity");
                    car.TeleportAndReset(dolmus.DolmusTarget + Vector3.up * 0.25f, Quaternion.identity);
                    for (int i = 0; i < 15 && !dolmus.WaitingForChange; i++) yield return 1f;
                    if (dolmus.WaitingForChange) dolmus.HandleChangeChosen(dolmus.ExpectedChange);
                    else Note("BUG: next dolmus stop failed");
                }
                dolmus.StopDolmusShift(false);
                Note($"dolmus gross={dolmus.DolmusShift.Gross} fuel={dolmus.DolmusShift.FuelCost} net={dolmus.DolmusShift.Net} rating={dolmus.DolmusShift.Rating:F2}");
                Mode.TryExitVehicle();
                yield return 2f;

                _context = "valet vehicle";
                var valet = ValetParkingJob.Instance;
                if (valet == null) { Note("BUG: valet missing"); yield break; }
                int reviews = d.transportValetReviews;
                int delivered = d.valetTotalDelivered;
                valet.StartShift();
                SedanVehicleController customer = null;
                for (int i = 0; i < 35 && customer == null; i++)
                {
                    customer = Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(c => c.name.StartsWith("ValetCustomerCar"));
                    if (customer == null) yield return 1f;
                }
                if (customer == null) { Note("BUG: valet customer missing"); valet.EndShift(); yield break; }
                Mode.TryEnterVehicle(customer, true);
                yield return 2f;
                GameObject bay = null;
                for (int i = 1; i <= 12 && bay == null; i++) bay = GameObject.Find($"ValetBay_{i}");
                if (bay == null) { Note("BUG: no reserved valet bay"); valet.EndShift(); yield break; }
                customer.TeleportAndReset(bay.transform.position + Vector3.up * 0.3f, Quaternion.identity);
                yield return 1f;
                Mode.TryExitVehicle();
                yield return 3f;
                GameObject drop = null;
                for (int i = 0; i < 100 && drop == null; i++)
                {
                    drop = GameObject.Find("ValetDropOff");
                    if (drop == null) yield return 1f;
                }
                if (drop == null) Note("BUG: valet return request missing");
                else
                {
                    Mode.TryEnterVehicle(customer, true);
                    yield return 1f;
                    customer.TeleportAndReset(drop.transform.position + Vector3.up * 0.3f, Quaternion.Euler(0f, 180f, 0f));
                    yield return 1f;
                    Mode.TryExitVehicle();
                    yield return 4f;
                    if (d.valetTotalDelivered != delivered + 1 || d.transportValetReviews != reviews + 1)
                        Note("BUG: valet delivery/review missing");
                }
                valet.EndShift();
                Note($"valet delivered={d.valetTotalDelivered - delivered}, rating={d.transportValetRating:F2}");
            }
            finally { Time.timeScale = originalScale; }
        }
    }
}
#endif
