#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>-botMode valet: plays an AVM valet shift (park 2 cars, return them) and checks the repair locator.</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator PlayValet()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            if (SaveManager.Instance != null) SaveManager.Instance.Data.hasVehicleKeys = true;
            Mode.OnStatusMessage += m => { if (m != null && (m.Contains("🅿️") || m.Contains("🚗") || m.Contains("✅") || m.Contains("🤝") || m.Contains("🔔") || m.Contains("🔧") || m.Contains("⚠️") || m.Contains("🚨"))) Note("status: " + m.Replace('\n', ' ')); };

            // ---- repair locator
            _context = "repair-locator";
            if (RepairServiceLocator.Instance == null) Note("BUG: RepairServiceLocator missing");
            else
            {
                Note($"repair spots: {RepairServiceLocator.Instance.Spots.Count} → " + string.Join(", ", RepairServiceLocator.Instance.Spots.Select(s => $"{s.NameTr}@{s.Position:F0}")));
                if (!RepairServiceLocator.Instance.RouteToNearest()) Note("BUG: RouteToNearest failed");
                else if (PhonePanelController.Instance != null && !PhonePanelController.Instance.HasCustomWaypoint) Note("BUG: route did not set a waypoint");
            }
            // damage warning: drive the sedan, wreck it, expect the warning + route
            yield return EnsureDriving();
            VehicleDamageSystem dmg = Mode.CurrentVehicle != null ? Mode.CurrentVehicle.GetComponent<VehicleDamageSystem>() : null;
            if (dmg != null)
            {
                PhonePanelController.Instance?.ClearCustomWaypoint();
                FieldInfo hf = typeof(VehicleDamageSystem).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo mf = typeof(VehicleDamageSystem).GetField("maxHealth", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                float max = mf != null ? System.Convert.ToSingle(mf.GetValue(dmg)) : 100f;
                hf?.SetValue(dmg, max * 0.2f);
                yield return 2.5f;
                bool routed = PhonePanelController.Instance != null && PhonePanelController.Instance.HasCustomWaypoint;
                Note($"damage warning test: health={dmg.HealthNormalized:F2} routed={routed}");
                if (!routed) Note("BUG: badly damaged car did not route to a repair spot");
                dmg.RepairFull();
            }
            Mode.TryExitVehicle();
            yield return 1.5f;

            // ---- valet shift
            _context = "valet";
            ValetParkingJob job = ValetParkingJob.Instance;
            if (job == null) { Note("BUG: ValetParkingJob missing"); yield break; }
            InteractableTrigger kiosk = Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(t => t.InteractableId == "valet_kiosk");
            if (kiosk == null) { Note("BUG: valet kiosk trigger missing"); yield break; }
            int money0 = SaveManager.Instance.Data.money;

            yield return WalkInto(kiosk.transform.position + new Vector3(-1.2f, 0f, -0.2f));
            Mode.RefreshInteractablesCache();
            yield return 0.8f;
            if (Mode.NearestInteractable != kiosk) { Note($"at {Mode.ActiveWorldPosition:0.0}, kiosk {kiosk.transform.position:0.0} on={kiosk.isActiveAndEnabled} mode={Mode.CurrentMode} locked={Mode.IsModalLocked} between: {string.Join(", ", Physics.RaycastAll(Mode.ActiveWorldPosition + Vector3.up * 1.15f, kiosk.transform.position + Vector3.up * .85f - Mode.ActiveWorldPosition - Vector3.up * 1.15f, 2f, ~0, QueryTriggerInteraction.Ignore).Select(h => PathOf(h.transform) + h.collider.bounds.max.y.ToString("0.0")))}"); FishShot("Valet_kiosk"); }
            if (Mode.NearestInteractable != kiosk) Note($"BUG: valet kiosk is not the interact prompt (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})");
            Hub.TriggerTouchInteract();
            yield return 0.5f;
            if (SimulationHostDialoguePanel.IsDialogueOpen)
            {
                SimulationHostDialoguePanel.Instance.SelectChoice(0);
                yield return 0.4f;
                if (SimulationHostDialoguePanel.IsDialogueOpen)
                {
                    SimulationHostDialoguePanel.Instance.SelectChoice(0);
                }
            }
            yield return 1.8f;
            if (!job.IsShiftActive) { Note("BUG: valet shift did not start from the kiosk"); yield break; }

            for (int carNo = 1; carNo <= 2; carNo++)
            {
                _context = $"valet car {carNo} park";
                SedanVehicleController car = null;
                for (int i = 0; i < 40 && car == null; i++)
                {
                    car = Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(c => c.name.StartsWith("ValetCustomerCar") && c.GetComponentInChildren<TextMesh>()?.text.Contains("PARK") == true);
                    if (car == null) yield return 1f;
                }
                if (car == null) { Note("BUG: no valet customer car arrived"); yield break; }
                InteractableTrigger ct = car.GetComponent<InteractableTrigger>();
                yield return WalkInto(car.transform.position + car.transform.right * 2.3f);
                Mode.RefreshInteractablesCache();
                yield return 0.8f;
                if (Mode.NearestInteractable != ct) Note($"info: customer car not the nearest prompt (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})");
                Mode.TryEnterVehicle(car, true);
                yield return 1.5f;
                if (Mode.CurrentVehicle != car) { Note("BUG: could not enter the customer's car"); yield break; }
                yield return 1f;

                // which bay was reserved? read label "→ Pn"
                string lbl = car.GetComponentInChildren<TextMesh>()?.text ?? "";
                int bay = -1;
                int arrow = lbl.IndexOf("→ P");
                if (arrow >= 0) int.TryParse(new string(lbl.Substring(arrow + 3).TakeWhile(char.IsDigit).ToArray()), out bay);
                if (bay <= 0) { Note($"BUG: no bay reserved after entering (label='{lbl.Replace('\n', ' ')}')"); yield break; }
                GameObject marker = GameObject.Find($"ValetBay_{bay}");
                if (marker == null || !marker.activeInHierarchy) Note($"BUG: bay marker P{bay} not shown");
                Vector3 bayPos = marker != null ? marker.transform.position : car.transform.position;

                // first a sloppy try: stop 4 m short and get out → must not count
                if (carNo == 1)
                {
                    car.TeleportAndReset(bayPos + new Vector3(0f, 0.3f, -5f), Quaternion.identity);
                    yield return 1.2f;
                    Mode.TryExitVehicle();
                    yield return 3f;
                    if (car.GetComponentInChildren<TextMesh>()?.text.StartsWith("P") == true && !car.GetComponentInChildren<TextMesh>().text.Contains("PARK"))
                        Bug("Car counted as parked outside its bay");
                    Mode.TryEnterVehicle(car, true);
                    yield return 1.5f;
                }

                // Approach at manoeuvring speed. Test both directions and hold the pedal
                // through the stop to catch an accidental shift into reverse.
                bool reverse = carNo == 2;
                car.TeleportAndReset(bayPos + new Vector3(0f, 0.3f, -4f), Quaternion.Euler(0,reverse?180:0,0));
                yield return 0.8f;
                double until = EditorApplication.timeSinceStartup + 10;
                while (EditorApplication.timeSinceStartup < until && car.transform.position.z < bayPos.z - .24f)
                {
                    bool drive = car.SpeedKmh < 4.5f;
                    if (reverse) Hub.SetTouchBrake(drive);
                    else Hub.SetTouchGas(drive);
                    yield return null;
                }
                Hub.ClearDrivingTouchInputs();
                if (reverse) Hub.SetTouchGas(true);
                else Hub.SetTouchBrake(true);
                yield return 1.5f;
                Hub.ClearDrivingTouchInputs();
                if (car.SpeedKmh >= 1.5f) Bug("Valet brake did not hold at rest");
                Note($"car {carNo}: stopped {Vector3.Distance(Flat(car.transform.position), Flat(bayPos)):F2} m from bay centre, yaw {car.transform.eulerAngles.y:F0}, speed {car.SpeedKmh:F1}");
                int before = SaveManager.Instance.Data.money;
                Mode.TryExitVehicle();
                yield return 3f;
                int fee = SaveManager.Instance.Data.money - before;
                Note($"car {carNo}: parked fee=+{fee}");
                if (fee < 10 || fee > 200) Bug($"Valet fee {fee} outside 10–200");
            }

            // ---- wait for owners, return cars
            for (int ret = 1; ret <= 2; ret++)
            {
                _context = $"valet return {ret}";
                SedanVehicleController car = null;
                for (int i = 0; i < 110 && car == null; i++)
                {
                    car = Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(c => c.name.StartsWith("ValetCustomerCar") && (c.GetComponentInChildren<TextMesh>()?.text.Contains("SAHİBİ") == true || c.GetComponentInChildren<TextMesh>()?.text.Contains("OWNER") == true));
                    if (car == null) yield return 1f;
                }
                if (car == null) { Note("BUG: no owner asked for a car within 110 s"); break; }
                GameObject drop = GameObject.Find("ValetDropOff");
                if (drop == null || !drop.activeInHierarchy) Note("BUG: drop-off marker not shown while an owner waits");
                yield return WalkInto(car.transform.position + car.transform.right * 2.3f);
                Mode.TryEnterVehicle(car, true);
                yield return 1.5f;
                Vector3 dp = drop != null ? drop.transform.position : car.transform.position;
                car.TeleportAndReset(dp + new Vector3(0f, 0.3f, 0f), Quaternion.Euler(0f, 180f, 0f));
                yield return 1.2f;
                int before = SaveManager.Instance.Data.money;
                Mode.TryExitVehicle();
                yield return 3f;
                Note($"return {ret}: tip=+{SaveManager.Instance.Data.money - before}");
                yield return 3f;
                if (car != null) Note("BUG: delivered car was not removed");
            }

            _context = "valet end";
            yield return WalkInto(kiosk.transform.position + new Vector3(-1.2f, 0f, -0.2f));
            Mode.RefreshInteractablesCache();
            yield return 0.8f;
            Hub.TriggerTouchInteract();
            yield return 0.5f;
            if (SimulationHostDialoguePanel.IsDialogueOpen)
            {
                SimulationHostDialoguePanel.Instance.SelectChoice(0);
                yield return 0.5f;
            }
            yield return 1.8f;
            if (job.IsShiftActive)
            {
                Hub.TriggerTouchInteract();
                yield return 0.5f;
                if (SimulationHostDialoguePanel.IsDialogueOpen) SimulationHostDialoguePanel.Instance.SelectChoice(0);
                yield return 1.8f;
            }
            if (job.IsShiftActive) Note("BUG: valet shift did not end from the kiosk");
            Note($"valet total earned: {SaveManager.Instance.Data.money - money0} ₺");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
#endif
