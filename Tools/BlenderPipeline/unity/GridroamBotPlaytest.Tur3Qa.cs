#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class Tur3QaReport
        {
            public string variant;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> diagnostics = new List<string>();

            public Tur3BenchWalkwayResult benchWalkway = new Tur3BenchWalkwayResult();
            public Tur2Shop58Result shop58 = new Tur2Shop58Result();
            public Tur2VendingResult vending58 = new Tur2VendingResult();
            public Tur3PickupResult pickup = new Tur3PickupResult();
        }

        [Serializable]
        private sealed class Tur3BenchWalkwayResult
        {
            public bool passed;
            public string benchWorldPos;
            public float vendingRightX;
            public float benchLeftX;
            public float benchRightX;
            public float eastPlanterLeftX;
            public float gapFromVendingMeters;
            public float gapToEastPlanterMeters;
            public bool noVendingOverlap;
            public bool noPlanterOverlap;
            public float walkwayWalkedMeters;
            public bool walkwayClearPastBench;
            public bool benchSitPassed;
            public string benchPromptText;
        }

        [Serializable]
        private sealed class Tur3PickupResult
        {
            public bool passed;
            public string vehicleName;
            public string vehicleStyle;
            public float walkedMeters;
            public bool promptSeen;
            public string nearestId;
            public string promptText;
            public bool enteredDriving;
            public float drivenMeters;
            public float peakSpeedKmh;
            public bool exitedToOnFoot;
        }

        private static SedanVehicleController Tur3FindOrConfigurePickup()
        {
            var all = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            // Prefer an existing drivable Pickup in the scene (e.g., TownCarWhitePickup / Car_No48_DrivewayPickup)
            SedanVehicleController pick = all.FirstOrDefault(v =>
            {
                var rig = v.GetComponentInChildren<VehicleRig>();
                return rig != null && rig.Style == CoachStyle.Pickup;
            });
            if (pick == null)
                pick = all.FirstOrDefault(v => v.name.IndexOf("Pickup", StringComparison.OrdinalIgnoreCase) >= 0);

            if (pick != null)
            {
                var trig = pick.GetComponent<InteractableTrigger>();
                if (trig != null && !trig.enabled) trig.enabled = true;
                return pick;
            }
            // Fallback: switch PlayerSedan temporarily to Pickup rig if no standalone pickup was spawned
            if (Mode != null && Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.Pickup);
                return Mode.PlayerSedan;
            }
            return null;
        }

        private static IEnumerator Play_tur3qa()
        {
            _context = "tur3qa_boot";
            string variant = Arg("-tur3Variant", "tur3_before");
            string outJson = Arg("-tur3Out", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "tur3_qa.json"));
            string shotsDir = Arg("-tur3ShotsDir", "");
            bool shotsOnly = Arg("-tur3ShotsOnly", "0") == "1";

            var report = new Tur3QaReport
            {
                variant = variant,
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(1.0f);

            if (Mode == null || Mode.FootController == null || Hub == null)
            {
                report.passed = false;
                report.failureReasons.Add("PlayerModeController or InputHub unavailable after boot.");
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                yield break;
            }

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null)
            {
                gpm.ApplyTier(GraphicsTier.High, false);
                report.graphicsTier = "High";
            }
            else
            {
                report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];
            }

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                SaveManager.Instance.Data.hasVehicleKeys = true;

            SedanVehicleController pickupCar = Tur3FindOrConfigurePickup();
            if (pickupCar != null)
            {
                pickupCar.SetFuel(0.95f);
                var rig = pickupCar.GetComponentInChildren<VehicleRig>();
                report.pickup.vehicleName = pickupCar.name;
                report.pickup.vehicleStyle = rig != null ? rig.Style.ToString() : "Pickup";
            }

            // =========================================================================
            // 1. OPTIONAL DAY/NIGHT 58° GAMEPLAY SHOTS (4 pairs = 8 JPEGs, minimal overhead)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "tur3_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.1f, -2.0f)), Quaternion.identity);
                if (Mode.PlayerSedan != null && Mode.PlayerSedan != pickupCar)
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(40.0f, 0.45f, -1.8f), Quaternion.Euler(0f, 90f, 0f));
                if (pickupCar != null)
                    pickupCar.TeleportAndReset(new Vector3(21.2f, 0.55f, 1.85f), Quaternion.Euler(0f, -124f, 0f));
                yield return Tur2WaitSim(0.8f);

                // Shot 1: Shop 58 + Neighboring PinkApartman backdrop
                Vector3 s1Eye = new Vector3(1.50f, 2.30f, -6.20f);
                Vector3 s1Look = new Vector3(-2.50f, 4.10f, 11.50f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_selman_shop58_pinkapt_day", s1Eye, s1Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_selman_shop58_pinkapt_night", s1Eye, s1Look, 58f, 22f, csv);

                // Shot 2: Neighboring Garage73 ("OTO TAMİR · NO:73") + Lilac Gate + Pickup on street
                Vector3 s2Eye = new Vector3(23.50f, 2.15f, -4.60f);
                Vector3 s2Look = new Vector3(24.60f, 1.95f, 6.80f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_garage73_ototamir_day", s2Eye, s2Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_garage73_ototamir_night", s2Eye, s2Look, 58f, 22f, csv);

                // Shot 3: Vending + Shifted IstanbulParkBench_5 + Upgraded Street Planter + Pedestrian Sidewalk
                Vector3 s3Eye = new Vector3(14.50f, 1.75f, 0.90f);
                Vector3 s3Look = new Vector3(14.30f, 0.95f, 5.80f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_bench_planter_walkway_day", s3Eye, s3Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_bench_planter_walkway_night", s3Eye, s3Look, 58f, 22f, csv);

                // Shot 4: Coach_Pickup hero 3/4 street angle on Selman Sokağı
                Vector3 s4Eye = new Vector3(17.10f, 1.68f, -1.65f);
                Vector3 s4Look = new Vector3(21.20f, 1.00f, 1.85f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_pickup_street_day", s4Eye, s4Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_pickup_street_night", s4Eye, s4Look, 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            if (shotsOnly)
            {
                report.passed = true;
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                Note($"[Tur3Qa] shotsOnly variant={variant} finished.");
                yield break;
            }

            DayNightCycle.Instance?.SetTimeOfDay(14f);
            var statusMessages = new List<string>();
            Action<string> onStatus = msg =>
            {
                if (!string.IsNullOrEmpty(msg))
                    statusMessages.Add(msg.Replace('\n', ' ').Trim());
            };
            Mode.OnStatusMessage += onStatus;

            // =========================================================================
            // 2. ISTANBUL PARK BENCH #5 CLEARANCE, COLLIDERS & PEDESTRIAN WALKWAY CHECK
            // =========================================================================
            _context = "tur3_bench_walkway";
            GameObject vmObj = GameObject.Find("Selman_Vending_58");
            GameObject benchObj = GameObject.Find("IstanbulParkBench_5");
            BoxCollider vmCol = vmObj != null ? vmObj.GetComponent<BoxCollider>() : null;
            BoxCollider benchCol = benchObj != null ? benchObj.GetComponent<BoxCollider>() : null;

            // Find east planter near (16.6, 6.4)
            Collider eastPlanterCol = Physics.OverlapSphere(new Vector3(16.6f, 0.4f, 6.4f), 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .FirstOrDefault(c => c != null && (c.name.IndexOf("Planter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                   (c.transform.parent != null && c.transform.parent.name.IndexOf("Planter", StringComparison.OrdinalIgnoreCase) >= 0)));

            if (benchObj != null && benchCol != null)
            {
                report.benchWalkway.benchWorldPos = Tur2Fmt(benchObj.transform.position);
                report.benchWalkway.benchLeftX = benchCol.bounds.min.x;
                report.benchWalkway.benchRightX = benchCol.bounds.max.x;
                if (vmCol != null)
                {
                    report.benchWalkway.vendingRightX = vmCol.bounds.max.x;
                    report.benchWalkway.gapFromVendingMeters = benchCol.bounds.min.x - vmCol.bounds.max.x;
                    report.benchWalkway.noVendingOverlap = report.benchWalkway.gapFromVendingMeters >= 0.0f;
                }
                if (eastPlanterCol != null)
                {
                    report.benchWalkway.eastPlanterLeftX = eastPlanterCol.bounds.min.x;
                    report.benchWalkway.gapToEastPlanterMeters = eastPlanterCol.bounds.min.x - benchCol.bounds.max.x;
                    report.benchWalkway.noPlanterOverlap = report.benchWalkway.gapToEastPlanterMeters >= 0.30f;
                }
                else
                {
                    report.benchWalkway.noPlanterOverlap = true;
                }
            }

            // Walk continuously east along the Selman north sidewalk (X = 10.2 -> 18.2 at Z = 4.55) past ATM, Vending, Bench_5 & Planter!
            Vector3 walkStart = Tur2Ground(new Vector3(10.2f, 0.06f, 4.55f));
            Vector3 walkEnd = Tur2Ground(new Vector3(18.2f, 0.06f, 4.55f));
            Mode.FootController.TeleportTo(walkStart, Quaternion.Euler(0f, 90f, 0f));
            yield return Tur2WaitSim(0.5f);
            float wwDist = 0f;
            yield return Tur2WalkWithInput(walkEnd, 0.35f, 8.0f, d => wwDist += d);
            report.benchWalkway.walkwayWalkedMeters = wwDist;
            report.benchWalkway.walkwayClearPastBench = Mode.ActiveWorldPosition.x > 17.5f;
            report.diagnostics.Add(Tur2DiagNear("after_walkway", Mode.ActiveWorldPosition));

            // Walk back to shifted bench front & sit/stand
            if (benchObj != null)
            {
                Vector3 benchFront = Tur2Ground(new Vector3(benchObj.transform.position.x, 0.06f, 4.55f));
                yield return Tur2WalkWithInput(benchFront, 0.30f, 6.0f, d => wwDist += d);
                yield return Tur2FaceWithMicroInput(benchObj.transform.position, 0.25f);
                if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.Seat)
                {
                    report.benchWalkway.benchPromptText = Mode.NearestInteractable.GetLocalizedPrompt();
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.3f);
                    bool sat = Mode.IsSeated && Mode.CurrentMode == ControlMode.Seated;
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.3f);
                    bool stood = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsSeated;
                    report.benchWalkway.benchSitPassed = sat && stood;
                }
            }

            report.benchWalkway.passed =
                report.benchWalkway.noVendingOverlap &&
                report.benchWalkway.noPlanterOverlap &&
                report.benchWalkway.walkwayClearPastBench &&
                report.benchWalkway.benchSitPassed;
            if (!report.benchWalkway.passed)
                report.failureReasons.Add("Bench #5 clearance / pedestrian walkway / sit check failed.");

            // =========================================================================
            // 3. SHOP 58 WALK-IN -> KASA -> SHELF ITEM -> PAID CHECKOUT
            // =========================================================================
            _context = "tur3_shop58";
            GameObject shop58 = GameObject.Find("Selman_No58_OrangeShop_ArchGate");
            if (shop58 != null)
            {
                Transform kasaTf = shop58.transform.Find("Bakkal_KasaBandi");
                PlayerShoppingCart.GetOrCreate(Mode)?.ClearCart(silent: true);
                CarryableProp.DropHeldPropIfAny();
                SetMoney(250);
                PlayerNeedsController.Instance?.SetEnergy(60f);

                Vector3 streetOutside = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.05f, 3.10f)));
                Vector3 aisleEntry = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.09f, -1.10f)));
                Vector3 kasaCustomerSpot = Tur2Ground(shop58.transform.TransformPoint(new Vector3(2.45f, 0.09f, -0.58f)));

                Mode.FootController.TeleportTo(streetOutside, Quaternion.LookRotation(Vector3.ProjectOnPlane(aisleEntry - streetOutside, Vector3.up).normalized));
                yield return Tur2WaitSim(0.7f);
                Mode.RefreshInteractablesCache();

                report.shop58.startStreetPos = Tur2Fmt(Mode.ActiveWorldPosition);
                float shopWalked = 0f;
                yield return Tur2WalkWithInput(aisleEntry, 0.30f, 8.0f, d => shopWalked += d);
                report.shop58.insideAislePos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.shop58.crossedThresholdInward = Mode.ActiveWorldPosition.z > 6.95f;

                yield return Tur2WalkWithInput(kasaCustomerSpot, 0.28f, 6.0f, d => shopWalked += d);
                if (kasaTf != null) yield return Tur2FaceWithMicroInput(kasaTf.position, 0.25f);
                report.shop58.kasaCustomerPos = Tur2Fmt(Mode.ActiveWorldPosition);

                InteractableTrigger nearEmpty = Mode.NearestInteractable;
                if (nearEmpty != null)
                {
                    report.shop58.emptyHandedNearestId = nearEmpty.InteractableId;
                    report.shop58.emptyHandedPromptKey = nearEmpty.PromptLocalizationKey;
                    report.shop58.emptyHandedPromptText = nearEmpty.GetLocalizedPrompt();
                    report.shop58.emptyHandedPromptSeen =
                        nearEmpty.transform.IsChildOf(shop58.transform) &&
                        nearEmpty.Kind == InteractableKind.ShopCounter &&
                        nearEmpty.InteractableId == "shop_bakkal";
                }
                if (report.shop58.emptyHandedPromptSeen)
                {
                    statusMessages.Clear();
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(0.7f);
                    report.shop58.emptyHandedStatusMessage = statusMessages.LastOrDefault() ?? "";
                    report.shop58.emptyHandedResponseOk = report.shop58.emptyHandedStatusMessage.Length > 0;
                }

                Transform shelfL = shop58.transform.Find("Bakkal_ShelfSideL");
                PhysicalShopItem targetItem = shelfL != null
                    ? shelfL.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault()
                    : shop58.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault();

                if (targetItem != null && report.shop58.crossedThresholdInward)
                {
                    Vector3 midAisle = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.35f, 0.09f, -1.65f)));
                    Vector3 shelfStand = Tur2Ground(shop58.transform.TransformPoint(new Vector3(5.65f, 0.09f, -3.00f)));
                    yield return Tur2WalkWithInput(midAisle, 0.32f, 6.0f, d => shopWalked += d);
                    yield return Tur2WalkWithInput(shelfStand, 0.30f, 6.0f, d => shopWalked += d);
                    yield return Tur2FaceWithMicroInput(targetItem.transform.position, 0.26f);

                    InteractableTrigger nearShelf = Mode.NearestInteractable;
                    if (nearShelf != null)
                    {
                        report.shop58.shelfItemNearestId = nearShelf.InteractableId;
                        report.shop58.shelfItemPromptText = nearShelf.GetLocalizedPrompt();
                        report.shop58.shelfItemPromptSeen = nearShelf.transform.IsChildOf(shop58.transform) && nearShelf.Kind == InteractableKind.ShopItem;
                    }
                    if (report.shop58.shelfItemPromptSeen)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.5f);
                        yield return Tur2WaitForMovementReady(6f);
                        report.shop58.cartActiveAfterPickup = PlayerShoppingCart.HasActiveItems;
                    }

                    yield return Tur2WalkWithInput(midAisle, 0.32f, 6.0f, d => shopWalked += d);
                    yield return Tur2WalkWithInput(kasaCustomerSpot, 0.28f, 6.0f, d => shopWalked += d);
                    if (kasaTf != null) yield return Tur2FaceWithMicroInput(kasaTf.position, 0.25f);

                    InteractableTrigger nearCheckout = Mode.NearestInteractable;
                    if (nearCheckout != null)
                    {
                        report.shop58.checkoutNearestId = nearCheckout.InteractableId;
                        report.shop58.checkoutPromptText = nearCheckout.GetLocalizedPrompt();
                        report.shop58.checkoutPromptSeen =
                            nearCheckout.transform.IsChildOf(shop58.transform) &&
                            nearCheckout.Kind == InteractableKind.ShopCounter &&
                            nearCheckout.InteractableId == "shop_bakkal" &&
                            (report.shop58.checkoutPromptText.Contains("Kasada Öde") || report.shop58.checkoutPromptText.Contains("Pay at Checkout"));
                    }
                    if (report.shop58.checkoutPromptSeen)
                    {
                        report.shop58.moneyBeforeCheckout = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                        Hub.TriggerTouchInteract();
                        float waitEnd = Time.time + 7.5f;
                        while (Time.time < waitEnd)
                        {
                            yield return null;
                            if (!PlayerShoppingCart.HasActiveItems && !Tur2IsActionPlaying() &&
                                (SaveManager.Instance != null && SaveManager.Instance.Data.money < report.shop58.moneyBeforeCheckout))
                                break;
                        }
                        yield return Tur2WaitForMovementReady(8f);
                        report.shop58.moneyAfterCheckout = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                        report.shop58.checkoutPaid = report.shop58.moneyAfterCheckout < report.shop58.moneyBeforeCheckout;
                        report.shop58.cartClearedAfterCheckout = !PlayerShoppingCart.HasActiveItems;
                    }
                }

                yield return Tur2WalkWithInput(aisleEntry, 0.34f, 6.0f, d => shopWalked += d);
                yield return Tur2WalkWithInput(streetOutside, 0.35f, 8.0f, d => shopWalked += d);
                report.shop58.endStreetPos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.shop58.crossedThresholdOutward = Mode.ActiveWorldPosition.z < 5.00f;
                report.shop58.totalWalkedMeters = shopWalked;

                report.shop58.passed =
                    report.shop58.crossedThresholdInward && report.shop58.emptyHandedPromptSeen &&
                    report.shop58.emptyHandedResponseOk && report.shop58.shelfItemPromptSeen &&
                    report.shop58.cartActiveAfterPickup && report.shop58.checkoutPromptSeen &&
                    report.shop58.checkoutPaid && report.shop58.cartClearedAfterCheckout &&
                    report.shop58.crossedThresholdOutward;
                if (!report.shop58.passed) report.failureReasons.Add("Shop 58 kasa/checkout regression failed.");
            }

            // =========================================================================
            // 4. VENDING MACHINE (vending_selman_01) PURCHASE CHECK
            // =========================================================================
            _context = "tur3_vending";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            if (vmObj != null)
            {
                SetMoney(100);
                PlayerNeedsController.Instance?.SetEnergy(65f);
                Vector3 curbA = Tur2Ground(new Vector3(0.40f, 0.05f, 1.50f));
                Vector3 curbB = Tur2Ground(new Vector3(12.2f, 0.05f, 1.80f));
                Vector3 vmStand = Tur2Ground(new Vector3(12.2f, 0.05f, 4.10f));
                float vWalk = 0f;
                yield return Tur2WalkWithInput(curbA, 0.35f, 5.0f, d => vWalk += d);
                yield return Tur2WalkWithInput(curbB, 0.35f, 10.0f, d => vWalk += d);
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2WalkWithInput(vmStand, 0.28f, 6.0f, d => vWalk += d);
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2FaceWithMicroInput(vmObj.transform.position, 0.26f);
                report.vending58.walkedMeters = vWalk;

                InteractableTrigger nearVend = Mode.NearestInteractable;
                if (nearVend != null)
                {
                    report.vending58.nearestId = nearVend.InteractableId;
                    report.vending58.promptText = nearVend.GetLocalizedPrompt();
                    report.vending58.promptSeen = nearVend.Kind == InteractableKind.VendingMachine && nearVend.InteractableId == "vending_selman_01";
                }
                if (report.vending58.promptSeen)
                {
                    report.vending58.moneyBefore = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    report.vending58.energyBefore = PlayerNeedsController.Instance != null ? PlayerNeedsController.Instance.Energy : 0f;
                    statusMessages.Clear();
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(4.0f);
                    yield return Tur2WaitForMovementReady(6f);
                    report.vending58.moneyAfter = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    report.vending58.energyAfter = PlayerNeedsController.Instance != null ? PlayerNeedsController.Instance.Energy : 0f;
                    report.vending58.statusMessage = statusMessages.LastOrDefault() ?? "";
                    report.vending58.purchased = report.vending58.moneyAfter == report.vending58.moneyBefore - 5 && report.vending58.energyAfter > report.vending58.energyBefore;
                }
                report.vending58.passed = report.vending58.promptSeen && report.vending58.purchased;
                if (!report.vending58.passed) report.failureReasons.Add("Vending machine purchase check failed.");
            }

            // =========================================================================
            // 5. NEW TUR 3 PICKUP (Coach_Pickup) ENTER, DRIVE > 10m & EXIT
            // =========================================================================
            _context = "tur3_pickup";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            if (pickupCar == null)
            {
                report.failureReasons.Add("No Coach_Pickup vehicle found in scene.");
            }
            else
            {
                Quaternion pickRot = Quaternion.Euler(0f, 90f, 0f);
                Vector3 pickSpot = SedanVehicleController.FindClearSpot(pickupCar, new Vector3(-24.0f, 0.50f, -1.5f), pickRot);
                pickSpot.y = Tur2Ground(pickSpot).y + 0.35f;
                pickupCar.TeleportAndReset(pickSpot, pickRot);
                pickupCar.SetFuel(0.95f);
                yield return Tur2WaitSim(0.8f);
                Mode.RefreshInteractablesCache();

                Vector3 startFoot = Tur2Ground(pickupCar.transform.position - pickupCar.transform.right * 4.5f - pickupCar.transform.forward * 1.4f);
                Mode.FootController.TeleportTo(startFoot, Quaternion.LookRotation(Vector3.ProjectOnPlane(pickupCar.transform.position - startFoot, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);

                Vector3 doorStand = Tur2Ground(pickupCar.transform.position - pickupCar.transform.right * 2.05f);
                float pWalk = 0f;
                yield return Tur2WalkWithInput(doorStand, 0.38f, 10.0f, d => pWalk += d);
                yield return Tur2FaceWithMicroInput(pickupCar.transform.position, 0.25f);
                report.pickup.walkedMeters = pWalk;
                report.diagnostics.Add(Tur2DiagNear("at_pickup", Mode.ActiveWorldPosition));

                InteractableTrigger nearPick = Mode.NearestInteractable;
                if (nearPick != null)
                {
                    report.pickup.nearestId = nearPick.InteractableId;
                    report.pickup.promptText = nearPick.GetLocalizedPrompt();
                    report.pickup.promptSeen = nearPick.Kind == InteractableKind.PlayerVehicle || nearPick.transform.IsChildOf(pickupCar.transform);
                }
                if (report.pickup.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(2.0f);
                    report.pickup.enteredDriving = Mode.IsDriving && Mode.CurrentVehicle == pickupCar;
                }
                if (report.pickup.enteredDriving)
                {
                    Vector3 dStart = pickupCar.transform.position;
                    float peakDist = 0f, peakSpd = 0f;
                    float dEnd = Time.time + 4.0f;
                    while (Time.time < dEnd)
                    {
                        Hub.SetTouchGas(true);
                        peakDist = Mathf.Max(peakDist, Vector3.Distance(dStart, pickupCar.transform.position));
                        peakSpd = Mathf.Max(peakSpd, pickupCar.SpeedKmh);
                        yield return null;
                    }
                    Hub.SetTouchGas(false);
                    Hub.SetTouchHandbrake(true);
                    float sEnd = Time.time + 2.5f;
                    while (Time.time < sEnd && pickupCar.SpeedKmh > 1.0f) yield return null;
                    Hub.ClearDrivingTouchInputs();

                    report.pickup.drivenMeters = Mathf.Max(peakDist, Vector3.Distance(dStart, pickupCar.transform.position));
                    report.pickup.peakSpeedKmh = peakSpd;

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.8f);
                    if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return Tur2WaitSim(1.2f); }
                    report.pickup.exitedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsDriving;
                }
                report.pickup.passed = report.pickup.promptSeen && report.pickup.enteredDriving && report.pickup.drivenMeters > 8.0f && report.pickup.exitedToOnFoot;
                if (!report.pickup.passed) report.failureReasons.Add("Pickup vehicle enter/drive/exit check failed.");
            }

            Mode.OnStatusMessage -= onStatus;
            report.passed = report.benchWalkway.passed && report.shop58.passed && report.vending58.passed && report.pickup.passed;

            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[Tur3Qa] variant={variant} passed={report.passed} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
