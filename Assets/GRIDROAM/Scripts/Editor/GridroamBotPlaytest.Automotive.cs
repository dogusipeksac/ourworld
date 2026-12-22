#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.Automotive;
using OurWorld.Parking;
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
        private static SedanVehicleController ParkInBay3()
        {
            SedanVehicleController car = VehicleGarage.Car;
            if (Mode.IsDriving) Mode.TryExitVehicle();
            car.TeleportAndReset(OwnCarBay.Position + Vector3.up * .25f, Quaternion.identity);
            return car;
        }

        private static void PlacePlayer(Vector3 at) => Mode.FootController.TeleportTo(at, Quaternion.identity);

        /// <summary>Bay 3: scan, order parts, a full repair with torque, hand wash, tuning part, dyno, look, garage.</summary>
        private static IEnumerator Play_ownbay()
        {
            _context = "boot";
            IEnumerator boot = FishBoot(); while (boot.MoveNext()) yield return boot.Current;
            SaveData d = VehicleGarage.Live; d.money = 60000; d.mechanicXp = 5000;
            _context = "bay";
            SedanVehicleController car = ParkInBay3();
            PlacePlayer(OwnCarBay.Position + new Vector3(-3.1f, .2f, -3.6f));
            yield return 3f;
            Expect(OwnCarBay.Instance.CarInBay(out string why), "car stands in bay 3 " + why);
            FishShot("Four_bay3", OwnCarBay.Position + new Vector3(-3.5f, 3.2f, -13f), OwnCarBay.Position + Vector3.up * 1.2f);
            VehicleRecord r = VehicleGarage.Active;
            Note($"start condition: body {d.vehicleCareBodyDamage:0.00} engine {d.vehicleCareEngineDamage:0.00} health {car.GetComponent<VehicleDamageSystem>()?.Health}");

            _context = "diagnosis";
            VehicleHealth.AddFault(r, "coolant_leak"); VehicleHealth.Set(d, r, VehicleComponent.Brake, .3f);
            yield return 1.2f;
            ServicePanel.Open(0); yield return .5f; FishShot("Four_service_status");
            ServicePanel.Instance.Select(1); yield return .3f;
            Expect(!r.faults[0].known, "fault hidden before the scan"); Expect(FishPress("ScanBtn"), "scan button"); yield return .4f;
            Expect(r.faults[0].known, "scan names the fault"); FishShot("Four_service_scan");
            foreach (int tab in new[] { 2, 3, 4 }) { ServicePanel.Instance.Select(tab); yield return .3f; FishShot($"Four_service_{tab}"); }

            _context = "repair";
            RepairDef op = AutomotiveCatalog.Config.repairs.First(x => x.component == "brake" && x.restoreTo > .8f && x.steps.Any(s => s.torque));
            Expect(!OwnCarBay.Instance.Begin(op, out why), "repair refused without parts: " + why);
            foreach (string p in op.parts) PartsStore.Add(d.automotive.parts, p, 1, 1f);
            SimPanel.CloseCurrent(); yield return .3f;
            Expect(OwnCarBay.Instance.Begin(op, out why), "repair starts " + why);
            bool shot = false; float limit = Time.time + 75f;
            while (OwnCarBay.Instance.Op != null && Time.time < limit)
            {
                if (!shot && OwnCarBay.Instance.LiftLevel > 1f) { shot = true; FishShot("Four_repair_lift"); }
                PressTorque();
                yield return .05f;
            }
            Expect(OwnCarBay.Instance.Op == null, "repair finished, step " + OwnCarBay.Instance.Step); Expect(shot, "the car was lifted");
            Expect(VehicleHealth.Get(d, r, VehicleComponent.Brake) > .6f, "brakes restored to " + VehicleHealth.Get(d, r, VehicleComponent.Brake)); Expect(r.history.Count > 0, "service book entry");
            yield return 3f;
            Expect(!car.GetComponent<Rigidbody>().isKinematic && car.transform.position.y < .7f, "car is back on the ground");

            _context = "wash";
            VehicleSurface surface = VehicleSurface.For(car);
            for (int i = 0; i < DirtMask.Cells; i++) { surface.Mask.Mud[i] = .75f; surface.Mask.Dust[i] = .5f; }
            for (int i = 0; i < 4; i++) surface.Mask.Wheels[i] = .9f;
            surface.Mask.Dirty = true; yield return .5f;
            FishShot("Four_dirty_car", car.transform.position + new Vector3(-4.2f, 1.8f, -5f), car.transform.position + Vector3.up * .6f);
            PartsStore.Add(d.automotive.parts, "foam", 1, 1f); PartsStore.Add(d.automotive.parts, "shampoo", 1, 1f); PartsStore.Add(d.automotive.parts, "wax", 1, 1f);
            float dirt0 = surface.Mask.Dirtiness;
            Expect(CarWashSession.Begin(car), "wash starts");
            CarWashSession w = CarWashSession.Instance; w.ManualAim = true; w.Yaw = 270f; w.Distance = 2.6f; yield return 1.2f;
            w.Select(WashTool.Foam); w.Pressing = true;
            for (int i = 0; i < 24; i++) { w.Aim = new Vector2(.22f + i % 8 * .08f, .32f + i / 8 * .12f); if (i == 20) FishShot("Four_wash_foam"); yield return .22f; }
            w.Select(WashTool.Washer);
            for (int i = 0; i < 32; i++) { w.Aim = new Vector2(.22f + i % 8 * .08f, .62f - i / 8 * .1f); if (i == 18) FishShot("Four_wash_rinse"); yield return .25f; }
            w.Pressing = false; yield return .3f;
            float dirt1 = surface.Mask.Dirtiness;
            Expect(dirt1 < dirt0 - .04f && dirt1 > dirt0 * .4f, $"one side washed: dirt {dirt0:0.00} -> {dirt1:0.00}"); Expect(w.WaterLitres > 1f, "water used " + w.WaterLitres);
            w.Select(WashTool.Vacuum); w.Pressing = true; w.Aim = new Vector2(.5f, .5f); yield return 1f; FishShot("Four_wash_inside"); w.Pressing = false;
            w.Finish(); yield return .5f; Expect(!CarWashSession.Active && !Mode.IsModalLocked, "wash closes and frees the player");

            Note("ownbay complete");
        }

        /// <summary>Tuning garage: fit a part, setup steppers, look preview and purchase, dyno, garage space, driving.</summary>
        private static IEnumerator Play_tuning()
        {
            _context = "boot";
            IEnumerator boot = FishBoot(); while (boot.MoveNext()) yield return boot.Current;
            SaveData d = VehicleGarage.Live; d.money = 60000; d.mechanicXp = 5000;
            SedanVehicleController car = ParkInBay3(); PlacePlayer(OwnCarBay.Position + new Vector3(-3.1f, .2f, -3.6f)); yield return 2.5f;
            VehicleRecord r = VehicleGarage.Active; float limit;
            _context = "tuning";
            int hp0 = VehicleGarage.Sheet(d, r, false).Horsepower;
            TuningPanel.Open(0); yield return .8f; FishShot("Four_tuning_parts");
            Expect(FishPress("Buy_turbo"), "buy turbo button"); yield return .5f; Expect(OwnCarBay.Instance.Op != null, "turbo is being fitted");
            limit = Time.time + 60f; while (OwnCarBay.Instance.Op != null && Time.time < limit) { PressTorque(); yield return .05f; }
            Expect(r.LevelOf("turbo") == 1 && d.carTurboStage == 1, "turbo fitted"); Expect(VehicleGarage.Sheet(d, r, false).Horsepower > hp0, "more power on the dyno sheet"); Expect(car.Dynamics.TurboStage == 1, "physics has the turbo");
            yield return 2f;
            TuningPanel.Open(1); yield return .5f; FishShot("Four_tuning_setup");
            float front = r.setup.pressureF; FishPress("Set_pressureF_Minus"); yield return .3f; Expect(r.setup.pressureF == front - 1f, "tyre pressure stepper");
            _context = "look";
            TuningPanel.Instance.Select(2); yield return .4f; int money = d.money; float mass = car.Dynamics.MassKg;
            foreach (string b in new[] { "Look_wing_Plus", "Look_wing_Plus", "Look_scoop_Plus", "Look_fender_Plus", "Look_rimDesign_Plus", "Look_decal_Plus", "Look_number_Plus", "Look_cage_Plus", "Look_seats_Plus", "Look_tips_Plus", "Look_rimSize_Plus", "Look_rimSize_Plus", "Look_rimSize_Plus", "Look_rimWidth_Plus", "Look_tyreWidth_Plus", "Look_tyreWidth_Plus", "Look_steering_Plus", "Look_shifter_Plus", "Look_shifter_Plus", "Look_gauges_Plus", "Look_r_Plus", "Look_r_Plus", "Look_g_Minus", "Look_g_Minus" }) { Expect(FishPress(b), b); yield return .15f; }
            yield return .5f; FishShot("Four_look_rear"); InvokeSet(TuningPanel.Instance, "_yaw", 140f); yield return 1.2f; FishShot("Four_look_front");
            Expect(r.look.wing == 0 && d.money == money, "preview costs nothing"); Expect(FishPress("LookApply"), "buy look"); yield return .4f; Expect(r.look.wing == 2 && d.money < money, "look bought"); Expect(car.Dynamics.MassKg > mass + 20f, $"wheels changed the physics: {mass:0} -> {car.Dynamics.MassKg:0} kg, {VehiclePerformanceCalculator.TyreCode(r.look)}");
            _context = "dyno";
            TuningPanel.Instance.Select(3); yield return .3f; Expect(FishPress("DynoGo"), "dyno start"); yield return 3f; FishShot("Four_dyno_run"); yield return 4f; Expect(!TuningPanel.Instance.DynoRunning, "dyno run ends"); FishShot("Four_dyno_done");
            TuningPanel.Instance.Select(4); yield return .4f; FishShot("Four_garage"); int cap = d.automotive.garageCapacity; FishPress("BuySlot"); yield return .3f; Expect(d.automotive.garageCapacity == cap + 1, "garage space bought");
            TuningPanel.Instance.Select(5); yield return .4f; FishShot("Four_races");
            SimPanel.CloseCurrent(); yield return .5f; Expect(!Mode.IsModalLocked, "panel closed frees the player");
            _context = "drive";
            Mode.ForceVehicleMode(snapCamera: true); yield return .5f; car.TeleportAndReset(new Vector3(OwnCarBay.Position.x, .3f, 18f), Quaternion.Euler(0f, 180f, 0f)); yield return 1f;
            Vector3 from = car.transform.position; car.SetExternalControl(0f, .5f, 0f, false); yield return 2f; Vector3 cp = car.transform.position; Transform ct = car.transform; FishShot("Four_custom_front", cp + ct.forward * 4.2f - ct.right * 3f + Vector3.up * 1.5f, cp + Vector3.up * .55f); FishShot("Four_custom_rear", cp - ct.forward * 4.2f + ct.right * 3f + Vector3.up * 1.7f, cp + Vector3.up * .55f); FishShot("Four_custom_wheel", cp - ct.right * 2.2f + ct.forward * 1.9f + Vector3.up * .6f, cp - ct.right * .8f + ct.forward * 1.35f + Vector3.up * .35f); VehicleRecord tinted = VehicleGarage.Active; int oldTint = tinted.look.tint; Renderer pane = car.BodyVisualRoot.GetComponentsInChildren<Renderer>().FirstOrDefault(x => !x.name.StartsWith("BodyPart") && x.sharedMaterials.Any(m => m != null && m.name.Contains("Glass"))); Color GlassNow() => pane.sharedMaterials.First(m => m != null && m.name.Contains("Glass")).GetColor("_BaseColor");
            if (Expect2(pane != null, "the car has window glass")) { tinted.look.tint = 0; VehicleLookApplier.Apply(car, tinted); Color clear = GlassNow(); FishShot("Four_tint_none", cp + ct.forward * 3.4f - ct.right * 2.6f + Vector3.up * 1.6f, cp + Vector3.up * .8f); tinted.look.tint = 3; VehicleLookApplier.Apply(car, tinted); Color dark = GlassNow(); FishShot("Four_tint_dark", cp + ct.forward * 3.4f - ct.right * 2.6f + Vector3.up * 1.6f, cp + Vector3.up * .8f); Expect(dark.a > clear.a + .2f || dark.grayscale < clear.grayscale - .2f, $"window film shows on the glass {pane.name} {clear} -> {dark}"); tinted.look.tint = 0; VehicleLookApplier.Apply(car, tinted); Expect(GlassNow() == clear, "clear glass comes back"); tinted.look.tint = oldTint; VehicleLookApplier.Apply(car, tinted); }
            CockpitDials dials = car.GetComponentInChildren<CockpitDials>(); Expect(dials != null && Quaternion.Angle(dials.Rev.localRotation, Quaternion.Euler(0f, 0f, CockpitDials.Angle(0f))) > 5f, "rev needle follows the engine"); Vector3 eye = car.GetFirstPersonCockpitEyeWorldPos(); Transform seat = car.BodyVisualRoot.Find("SeatedDriverRoot"); bool sat = seat != null && seat.gameObject.activeSelf; if (sat) seat.gameObject.SetActive(false); FishShot("Four_cockpit", eye, eye + car.transform.forward * .9f - car.transform.up * .38f); if (sat) seat.gameObject.SetActive(true); car.ClearExternalControl();
            Expect(Vector3.Distance(from, car.transform.position) > 2f, "car drives under external control " + Vector3.Distance(from, car.transform.position));
            Note("tuning complete");
        }

        /// <summary>Owned workshop and car wash: buy, customers drive in, quote, serve one by hand, staff serve the rest.</summary>
        private static IEnumerator Play_autobusiness()
        {
            _context = "boot";
            IEnumerator boot = FishBoot(); while (boot.MoveNext()) yield return boot.Current;
            SaveData d = VehicleGarage.Live; d.money = 60000; DayNightCycle.Instance.SetTimeOfDay(9f);
            if (Mode.IsDriving) Mode.TryExitVehicle();
            PlacePlayer(BusinessSite.Workshop + new Vector3(-6f, .2f, -9f)); yield return 2f;
            FishShot("Four_business_sale", BusinessSite.Workshop + new Vector3(4f, 9f, -34f), BusinessSite.Workshop + new Vector3(8f, 1f, 0f));
            foreach (bool wash in new[] { false, true })
            {
                _context = wash ? "carwash" : "workshop";
                PlacePlayer(BusinessSite.Centre(wash) + new Vector3(0f, .2f, wash ? 9f : -9f)); yield return .5f;
                BusinessPanel.Open(wash); yield return .4f; Expect(FishPress("BuyBusinessBtn"), "buy button"); yield return .4f;
                AutoBusiness b = BusinessSite.Data(wash); Expect(b.owned, "owned");
                foreach (PartDef p in AutomotiveCatalog.Config.parts) PartsStore.Add(b.stock, p.id, 20, 1f);
                var j = new BusinessJob { uid = ++b.uid, customer = "Ayşe", car = "car_classic_sedan", service = wash ? "hand" : "brake_pads", need = 1f, patience = 30f, arrivedHour = PartsStore.Now };
                b.jobs.Add(j); b.priceFactor = .6f; b.reputation = 100f; yield return .8f;
                FishShot("Four_business_jobs_" + wash); Expect(FishPress("Quote_" + j.uid), "quote button"); yield return .3f; Expect(j.stage == BusinessSim.Queued, "customer agreed");
                SimPanel.CloseCurrent(); yield return 1f; Expect(BusinessSite.Instance.VisibleCars > 0, "customer car is on the road");
                Expect(BusinessSite.Instance.Serve(j, wash, out string why), "serve " + why);
                float limit = Time.time + 75f; bool shot = false;
                while (BusinessSite.Instance.Mine != null && Time.time < limit) { PressTorque(); if (!shot && AutoServiceLiveActionRunner.Instance != null && AutoServiceLiveActionRunner.Instance.IsRunning) { yield return 5f; shot = true; FishShot("Four_business_work_" + wash); } yield return .05f; }
                Expect(BusinessSite.Instance.Mine == null && b.ledger.Sum(x => x.served) >= 1, "customer served"); Expect(b.cash > 0, "till " + b.cash);
                b.tier = 3; b.staff.Clear(); for (int i = 0; i < 4; i++) BusinessSim.Hire(b, wash, 2, new System.Random(i));
                for (int i = 0; i < 6; i++) b.jobs.Add(new BusinessJob { uid = ++b.uid, customer = "Emre", car = "car_classic_sedan", service = wash ? "tunnel" : "oil_change", need = 1.4f, patience = 30f, estimate = 60, stage = BusinessSim.Queued, arrivedHour = PartsStore.Now });
            }
            _context = "crew"; DayNightCycle.Instance.SetTimeOfDay(11f); PlacePlayer(BusinessSite.Workshop + new Vector3(-6f, .2f, -9f)); yield return 24f;
            FishShot("Four_business_busy", BusinessSite.Workshop + new Vector3(-4f, 9f, -36f), BusinessSite.Workshop + new Vector3(6f, 1f, -4f));
            Expect(d.automotive.workshop.jobs.Any(x => x.stage == BusinessSim.InBay) || d.automotive.workshop.ledger.Sum(x => x.served) > 1, "staff work by themselves");
            BusinessPanel.Open(false); foreach (int tab in new[] { 1, 2, 3, 4 }) { BusinessPanel.Instance.Select(tab); yield return .3f; FishShot("Four_business_tab" + tab); }
            int money = d.money, till = d.automotive.workshop.cash; Expect(FishPress("Collect") && d.money == money + till, "till collected"); SimPanel.CloseCurrent();
            Note("autobusiness complete");
        }

        /// <summary>Car parks: assistant really drives into each kind of space, sensors, cameras, scoring by hand, fee, ticket, valet.</summary>
        private static string SeatNote(SedanVehicleController car)
        {
            Transform root = car.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SeatedDriverRoot"); ProceduralHumanoid h = root != null ? root.GetComponentInChildren<ProceduralHumanoid>(true) : null; if (h == null) return "no driver model";
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; object Get(string n) => typeof(ProceduralHumanoid).GetField(n, F)?.GetValue(h);
            string over = string.Join(", ", Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && (new Vector2(r.bounds.center.x, r.bounds.center.z) - new Vector2(car.transform.position.x, car.transform.position.z)).magnitude < 1f && r.bounds.max.y > car.transform.position.y + 1.5f && r.bounds.size.x < 6f).Take(6).Select(r => r.transform.root.name + ".." + (r.transform.parent != null ? r.transform.parent.name : "") + "/" + r.name + " " + r.bounds.min.y.ToString("0.0") + "-" + r.bounds.max.y.ToString("0.0")));
            return $"over the roof: {over}; driver root {root.localPosition} scale {root.lossyScale.y:0.00} active {root.gameObject.activeInHierarchy} sitting {Get("isSitting")}/{Get("isDrivingSeat")} hips {(Get("hips") as Transform)?.localPosition} enabled {h.enabled} skin {h.GetComponent<MixamoNpcSkin>() != null} head {h.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.name + r.bounds.max.y.ToString("0.0")).FirstOrDefault()} roof {car.transform.position.y + 1.4f:0.0}";
        }
        private static IEnumerator Play_parking() => ParkTests("b_reverse", "b_forward", "b_angle", "b_parallel", "i_homes", "i_street", "i_beach", "a_office", "a_airport", "a_suv", "i_b1", "e_centre", "e_slope");
        /// <summary>The remaining tests, two of them at night.</summary>
        private static IEnumerator Play_parkhard() => ParkTests("e_tight", "e_b1", "a_night", "e_hotel");
        private static IEnumerator ParkTests(params string[] ids)
        {
            _context = "boot";
            IEnumerator boot = FishBoot(); while (boot.MoveNext()) yield return boot.Current;
            SaveData d = VehicleGarage.Live; d.money = 9000; d.parking = new ParkingSave { xp = 3000, topCamera = true }; DayNightCycle.Instance.SetTimeOfDay(10f);
            ParkingManager pm = ParkingManager.Instance; ParkingHud hud = ParkingHud.Instance;
            int rends = 0; pm.World.Populate(ParkingCatalog.Lot("homes")); foreach (Renderer r in pm.World.GetComponentsInChildren<Renderer>()) if (r.transform.parent != null && r.transform.root != null && r.GetComponentInParent<BoxCollider>()?.name.StartsWith("ParkedCar") == true) rends++; Note("renderers of parked cars in one lot: " + rends);
            foreach (ParkingLotDef l in ParkingCatalog.Config.lots) if (l.y > -1f) FishShot("Four_lot_" + l.id, l.World(0f, l.id == "mall" ? 18f : -3f, l.id == "mall" ? 14f : 24f), l.World(0f, l.id == "mall" ? 25f : 0f));
            foreach (string id in ids)
            {
                _context = id; ParkingChallengeDef c = ParkingCatalog.Challenge(id); ParkingLotDef lot = ParkingCatalog.Lot(c.lot);
                if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return .3f; }
                DayNightCycle.Instance.SetTimeOfDay(c.hour >= 0f ? c.hour : 10f); PlacePlayer(lot.World(lot.promptX, lot.promptZ - 1.5f, .3f)); yield return .8f;
                bool ok = pm.StartChallenge(c, out string why); Expect(ok, "test starts " + why); if (!ok) continue;
                yield return 1.2f; Expect(hud.Visible, "parking strip is shown"); Note(SeatNote(pm.Car));
                FishShot("Four_park_" + id + "_start", lot.World(c.startX, c.startZ) + new Vector3(-6f, lot.y < -1f ? 3.2f : 9f, -9f), pm.Bay(c).Centre);
                Expect(pm.StartAssist(out why), "assistant starts " + why);
                Time.timeScale = 2f; float limit = Time.time + 55f; bool rear = false, shot = false; int beeps = pm.Sensors.Beeps;
                while (!hud.ResultOpen && pm.Assist != null && (pm.Assist.Active || pm.Assist.State == ParkingAssist.Phase.Done) && Time.time < limit) { rear |= hud.RearShown && pm.Sensors.Reversing; if (!shot && pm.Sensors.Reversing && pm.Car.SpeedKmh > 1f) { yield return 1.6f; shot = true; if (id == "b_reverse" || id == "i_b1" || id == "b_parallel") FishShot("Four_park_" + id + "_hud"); } yield return .05f; }
                Time.timeScale = 1f; Note($"t {Time.time:0.0} hits {string.Join("|", pm.Car.GetComponent<ParkingHitSensor>().Log)} trace {pm.Assist?.Trace}"); string phase = pm.Assist != null ? pm.Assist.State + " " + pm.Assist.Reason + " " + pm.Assist.Detail : "?";
                Expect(hud.ResultOpen, "assistant finished " + phase);
                if (pm.Last != null && hud.ResultOpen) { Expect(pm.Last.Score >= 80, $"replans {pm.Assist?.Replans} margin {pm.Assist?.Margin} cross {pm.Assist?.MaxCross:0.00} {pm.Assist?.Detail} {string.Join("|", pm.Car.GetComponent<ParkingHitSensor>().Log)} score {pm.Last.Score} in {pm.Last.Seconds:0} s, off {pm.Last.SideError:0.00}/{pm.Last.DepthError:0.00} m {pm.Last.AngleError:0.0} deg, touches {pm.Last.Collisions}, turns {pm.Last.Corrections}: " + string.Join("; ", pm.Last.Notes.Select(n => n.en))); FishShot("Four_park_" + id + "_end", pm.LastBay.Centre + new Vector3(-5f, lot.y < -1f ? 3.2f : 7f, -7f), pm.LastBay.Centre); if (id == "b_reverse") FishShot("Four_park_result"); }
                hud.HideResult(); pm.CancelChallenge(); yield return 1.8f;
            }
            Note("parking complete");
        }

        /// <summary>The same lots driven by hand: score, retry, replay, fee, ticket, pass, valet and the panel.</summary>
        private static IEnumerator Play_parkrules()
        {
            _context = "boot";
            IEnumerator boot = FishBoot(); while (boot.MoveNext()) yield return boot.Current;
            SaveData d = VehicleGarage.Live; d.money = 9000; d.parking = new ParkingSave { xp = 100 }; DayNightCycle.Instance.SetTimeOfDay(10f);
            ParkingManager pm = ParkingManager.Instance; ParkingHud hud = ParkingHud.Instance; SedanVehicleController car = VehicleGarage.Car; string why;
            _context = "byhand"; ParkingChallengeDef c = ParkingCatalog.Challenge("b_forward"); ParkingLotDef lot = ParkingCatalog.Lot("academy");
            if (Mode.IsDriving) Mode.TryExitVehicle(); PlacePlayer(lot.World(-17f, -1.5f, .3f)); yield return .8f; Expect(pm.StartChallenge(c, out why), "start " + why); yield return 1f;
            ParkingBay b = pm.Bay(c); car.TeleportAndReset(b.Centre - b.Rotation * Vector3.forward * 5.5f + Vector3.up * .2f, b.Rotation); yield return .6f;
            float limit = Time.time + 12f; while (Vector3.Dot(b.Centre - car.transform.position, b.Rotation * Vector3.forward) > .25f && Time.time < limit) { car.SetExternalControl(0f, car.ForwardSpeedMs < 1.2f ? .3f : 0f, 0f); yield return .02f; }
            limit = Time.time + 3f; while (car.SpeedKmh > .4f && Time.time < limit) { car.SetExternalControl(0f, 0f, 1f, true); yield return .02f; } car.ClearExternalControl();
            Expect(FishPress("ParkFinishBtn"), "finish button"); yield return .4f; Expect(hud.ResultOpen && pm.Last.Score >= 80, "driven by hand: " + pm.Last?.Score + " " + string.Join("; ", pm.Last.Notes.Select(n => n.en))); Expect(d.parking.xp > 100, "xp earned"); FishShot("Four_park_byhand");
            Expect(FishPress("ParkReplayBtn"), "replay button"); yield return 1f; Expect(pm.Replaying, "replay runs"); FishShot("Four_park_replay"); limit = Time.time + 25f; while (pm.Replaying && Time.time < limit) yield return .1f; Expect(!pm.Replaying && (car.transform.position - b.Centre).magnitude < 1.5f, "replay puts the car back");
            _context = "crash"; Expect(pm.StartChallenge(c, out why), "again " + why); yield return .8f; ParkingBay full = pm.World.Bays.First(x => x.Lot == lot && x.Row == 0 && x.Index == 3);
            car.TeleportAndReset(full.Centre - full.Rotation * Vector3.forward * 7f + Vector3.up * .2f, full.Rotation); yield return .5f; limit = Time.time + 4f; while (Time.time < limit && car.GetComponent<ParkingHitSensor>().Hits[(int)BumpKind.Vehicle] == 0) { car.SetExternalControl(0f, .5f, 0f); yield return .02f; } car.ClearExternalControl();
            Expect(car.GetComponent<ParkingHitSensor>().Hits[(int)BumpKind.Vehicle] > 0, "touching a parked car is counted"); pm.CancelChallenge(); car.CachedDamageSystem?.RepairFull(); yield return .5f;
            _context = "fees"; lot = ParkingCatalog.Lot("office"); if (Mode.IsDriving) Mode.TryExitVehicle(); yield return .3f; b = pm.World.Bays.First(x => x.Lot == lot && x.Row == 0 && x.Index == 4);
            car.TeleportAndReset(b.Centre + Vector3.up * .2f, b.Rotation); PlacePlayer(lot.World(14f, 0f, .3f)); yield return 1.2f; Mode.TryEnterVehicle(car, true); yield return 1f; Mode.TryExitVehicle(); yield return .6f; hud.HideResult();
            Expect(d.parking.stayLot == "office" && d.parking.stayReason == "", "legal stay " + d.parking.stayReason); d.parking.stayFrom -= 2f; int money = d.money; car.TeleportAndReset(lot.World(0f, 0f, .2f), Quaternion.Euler(0f, 90f, 0f)); yield return 1f; Expect(d.money == money - 15, $"three started hours paid {money}->{d.money}");
            _context = "ticket"; b = pm.World.Bays.First(x => x.Lot == lot && x.Disabled); car.TeleportAndReset(b.Centre + Vector3.up * .2f, b.Rotation); yield return .5f; Mode.TryEnterVehicle(car, true); yield return .8f; Mode.TryExitVehicle(); yield return .5f; hud.HideResult();
            Expect(d.parking.stayReason == "disabled", "disabled space noticed: " + d.parking.stayReason); d.parking.stayFrom -= 1f; yield return 1f; Expect(d.parking.tickets.Count == 1, "ticket written"); ParkingPanel.Open(null, 4); yield return .3f; FishShot("Four_park_tickets"); Expect(FishPress("TicketPay"), "pay button"); yield return .2f; Expect(d.parking.tickets.Count == 0, "ticket paid");
            foreach (int tab in new[] { 0, 1, 2, 3 }) { ParkingPanel.Instance.Select(tab); yield return .3f; FishShot("Four_park_tab" + tab); }
            ParkingPanel.Instance.Select(2); yield return .2f; bool cam = d.parking.topCamera; Expect(FishPress("TopCameraBtn") && d.parking.topCamera != cam, "camera switch"); ParkingPanel.Instance.Select(1); yield return .2f; Expect(FishPress("LotPass_office") && ParkingManager.HasPass("office"), "pass bought"); Expect(FishPress("LotRent_homes") && ParkingManager.Rented("homes"), "space rented"); SimPanel.CloseCurrent();
            _context = "valet"; lot = ParkingCatalog.Lot("homes"); car.TeleportAndReset(lot.World(-1f, 0f, .2f), Quaternion.Euler(0f, 90f, 0f)); PlacePlayer(lot.World(14f, -2f, .3f)); yield return 1.2f; Expect(pm.Valet(out why), "valet takes the car " + why); limit = Time.time + 50f; while (d.parking.stayLot != "homes" && Time.time < limit) yield return .2f;
            Expect(d.parking.stayLot == "homes", "attendant parked the car"); FishShot("Four_park_valet", car.transform.position + new Vector3(-6f, 7f, -8f), car.transform.position); FishShot("Four_park_hotel", ParkingCatalog.Lot("hotel").World(-14f, -20f, 9f), ParkingCatalog.Lot("hotel").World(0f, 4f, 2f)); FishShot("Four_park_airport", ParkingCatalog.Lot("airport").World(-22f, -24f, 14f), ParkingCatalog.Lot("airport").World(2f, 0f, 0f));
            Note("parkrules complete");
        }

        /// <summary>Taps the torque button in the green, like a player.</summary>
        private static void PressTorque()
        {
            AutoServiceLiveActionRunner run = AutoServiceLiveActionRunner.Instance;
            if (run == null || !run.IsRunning) return;
            var button = (UnityEngine.UI.Button)typeof(AutoServiceLiveActionRunner).GetField("_lockButton", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(run);
            if (button != null && button.enabled && run.Torque > .42f && run.Torque < .58f) button.onClick.Invoke();
        }

        private static void InvokeSet(object target, string field, object value) => target.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(target, value);
    }
}
#endif
