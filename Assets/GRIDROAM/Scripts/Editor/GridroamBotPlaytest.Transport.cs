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
                    car.TeleportAndReset(TransportStopPosition(car, jobs.ActiveWaypointPosition), Quaternion.identity);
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
                        car.TeleportAndReset(TransportStopPosition(car, jobs.ActiveWaypointPosition), Quaternion.identity);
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

                Note($"post-taxi mode={Mode.CurrentMode} car={Mode.CurrentVehicle?.name} activeJob={jobs?.HasActiveJob} meter={taxi.Meter.Active} passenger={car != null && car.HasSeatedPassenger} modal={Mode.IsModalLocked} scale={Time.timeScale} health={OurWorld.Player.PlayerNeedsController.Instance?.Health}");
                if (jobs != null && jobs.HasActiveJob) Note("BUG: job still active after taxi cleanup");
                if (taxi.Meter.Active) Note("BUG: taxi meter still active after cleanup");
                if (car != null && car.HasSeatedPassenger) Note("BUG: taxi passenger remains seated after cleanup");
                // Teleporting directly onto crowded taxi destinations can injure the driver or trigger wanted/arrest.
                // Let any recovery/bust modal finish, then clear wanted/prison state before starting the next shift.
                for (int i = 0; i < 12 && (Mode.IsModalLocked || (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsBusting)); i++)
                    yield return 1f;
                PoliceWantedSystem.Instance?.ClearWantedQuietly();
                PrisonSystem.Instance?.ReleaseQuietlyForMission(teleportToGate: false);
                yield return CloseEverything();
                Time.timeScale = 3f;
                OurWorld.Player.PlayerNeedsController.Instance?.SetHealth(100f);
                OurWorld.Player.PlayerNeedsController.Instance?.SetEnergy(100f);
                OurWorld.Player.PlayerNeedsController.Instance?.SetHunger(100f);

                _context = "dolmus terminal and leg";
                var dolmus = TransitAndDolmusManager.Instance;
                if (dolmus == null) { Note("BUG: dolmus missing"); yield break; }
                dolmus.StartDolmusShift();
                car = Mode.CurrentVehicle;
                if (!dolmus.IsDolmusShiftActive || car == null) { Note("BUG: dolmus start failed"); yield break; }
                car.TeleportAndReset(TransportStopPosition(car, dolmus.DolmusTarget), Quaternion.identity);
                yield return 4f;
                if (dolmus.WaitingForChange) Note("BUG: terminal departed before filling");
                for (int i = 0; i < 30 && !dolmus.WaitingForChange; i++) yield return 1f;
                if (!dolmus.WaitingForChange) Note($"BUG: terminal did not fill mode={Mode.CurrentMode} sameCar={Mode.CurrentVehicle == car} modal={Mode.IsModalLocked} speed={car.SpeedKmh:F1} distance={Vector3.Distance(car.transform.position, dolmus.DolmusTarget):F1} scale={Time.timeScale}");
                else
                {
                    dolmus.HandleChangeChosen(dolmus.ExpectedChange);
                    if (dolmus.DolmusOnboardCount != 8) Note("BUG: terminal did not fill capacity");
                    car.TeleportAndReset(TransportStopPosition(car, dolmus.DolmusTarget), Quaternion.identity);
                    for (int i = 0; i < 15 && !dolmus.WaitingForChange; i++) yield return 1f;
                    if (dolmus.WaitingForChange) dolmus.HandleChangeChosen(dolmus.ExpectedChange);
                    else Note("BUG: next dolmus stop failed");
                }
                dolmus.StopDolmusShift(false);
                Note($"dolmus gross={dolmus.DolmusShift.Gross} fuel={dolmus.DolmusShift.FuelCost} net={dolmus.DolmusShift.Net} rating={dolmus.DolmusShift.Rating:F2}");
                if (Mode.IsDriving) Mode.TryExitVehicle();
                for (int i = 0; i < 12 && (Mode.IsModalLocked || (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsBusting)); i++)
                    yield return 1f;
                PoliceWantedSystem.Instance?.ClearWantedQuietly();
                PrisonSystem.Instance?.ReleaseQuietlyForMission(teleportToGate: false);
                yield return CloseEverything();
                Time.timeScale = 3f;

                _context = "valet vehicle";
                var valet = ValetParkingJob.Instance;
                if (valet == null) { Note("BUG: valet missing"); yield break; }
                int reviews = d.transportValetReviews;
                int delivered = d.valetTotalDelivered;
                valet.StartShift();
                SedanVehicleController customer = null;
                for (int i = 0; i < 35 && customer == null; i++)
                {
                    // Wait until the customer car finishes approaching the valet stand and enters WaitingPark ("PARK").
                    customer = Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(c => c.name.StartsWith("ValetCustomerCar") && (c.GetComponentInChildren<TextMesh>()?.text.Contains("PARK") == true));
                    if (customer == null) yield return 1f;
                }
                if (customer == null) { Note("BUG: valet customer missing"); valet.EndShift(); yield break; }
                Mode.TryEnterVehicle(customer, true);
                GameObject bay = null;
                for (int attempt = 0; attempt < 12 && bay == null; attempt++)
                {
                    yield return .5f;
                    for (int i = 1; i <= 12 && bay == null; i++) bay = GameObject.Find($"ValetBay_{i}");
                }
                if (bay == null) { Note($"BUG: no reserved valet bay mode={Mode.CurrentMode} sameCar={Mode.CurrentVehicle == customer} modal={Mode.IsModalLocked} scale={Time.timeScale}"); valet.EndShift(); yield break; }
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
        private static Vector3 TransportStopPosition(SedanVehicleController car, Vector3 target)
        {
            Vector3 desired = target + Vector3.up * .25f;
            // Keep the car within both jobs' 6.5 m trigger radius.
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector3 candidate = desired + (i == 0 ? Vector3.zero :
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 4f);
                bool blocked = false;
                foreach (var collider in Physics.OverlapBox(candidate + Vector3.up * .85f,
                    new Vector3(1.15f, .65f, 2.5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (collider.transform.IsChildOf(car.transform) || collider.bounds.size.x > 60f ||
                        collider.bounds.size.z > 60f) continue;
                    blocked = true;
                    break;
                }
                if (!blocked) return candidate;
            }
            Note("No clear arrival within job radius; using waypoint");
            return desired;
        }
    }
}
#endif
