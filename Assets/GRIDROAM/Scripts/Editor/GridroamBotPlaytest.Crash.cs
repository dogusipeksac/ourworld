#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private sealed class BotCrashCollisionProbe : MonoBehaviour
        {
            public readonly List<string> Hits = new List<string>(32);
            public Transform ActiveRamp;
            public Rigidbody Body;

            public void ClearForRun(Transform ramp, Rigidbody rb)
            {
                Hits.Clear();
                ActiveRamp = ramp;
                Body = rb;
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (collision == null || collision.collider == null || collision.collider.isTrigger) return;
                if (Hits.Count >= 32) return;

                ContactPoint cp = collision.contactCount > 0 ? collision.GetContact(0) : default;
                Vector3 pt = collision.contactCount > 0 ? cp.point : transform.position;
                Vector3 nrm = collision.contactCount > 0 ? cp.normal : Vector3.zero;
                float carKmh = Body != null ? Body.linearVelocity.magnitude * 3.6f : 0f;
                float relKmh = collision.relativeVelocity.magnitude * 3.6f;
                string alongStr = ActiveRamp != null
                    ? $" along={Vector3.Dot(transform.position - ActiveRamp.position, ActiveRamp.forward):0.0}"
                    : "";
                PlayerModeController m = Mode;
                string modeStr = m != null
                    ? $"mode={m.CurrentMode} veh={(m.CurrentVehicle != null ? m.CurrentVehicle.name : "null")} locked={m.IsModalLocked}"
                    : "mode=null";
                Hits.Add($"{PathOf(collision.collider.transform)} car={carKmh:0}km/h rel={relKmh:0}km/h{alongStr} pt=({pt.x:0.0},{pt.y:0.0},{pt.z:0.0}) n=({nrm.x:0.0},{nrm.y:0.0},{nrm.z:0.0}) [{modeStr}]");
            }
        }

        private static string DescribeVehicleState(string phase)
        {
            PlayerModeController m = Mode;
            PoliceWantedSystem pol = PoliceWantedSystem.Instance;
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            string lastStatus = _statusLog.Count > 0 ? _statusLog[_statusLog.Count - 1] : "-";
            string reason = "unknown";
            if (PrisonSystem.IsPlayerInPrison || (pol != null && (pol.IsBusting || pol.WasLastClearByBusted)))
                reason = "police_busted";
            else if (needs != null && (needs.IsKnockedOut || needs.Health <= 0.1f))
                reason = "crash_knockout";
            else if (m != null && m.CurrentMode != ControlMode.Driving)
                reason = $"mode_{m.CurrentMode}";
            else if (m == null || m.CurrentVehicle == null)
                reason = "vehicle_null";

            return $"{phase}: reason={reason} mode={(m != null ? m.CurrentMode.ToString() : "null")} veh={(m != null && m.CurrentVehicle != null ? m.CurrentVehicle.name : "null")} locked={(m != null && m.IsModalLocked)} wanted={(pol != null ? pol.WantedLevel : 0)} busting={(pol != null && pol.IsBusting)} prison={PrisonSystem.IsPlayerInPrison} hp={(needs != null ? needs.Health : -1f):0} ko={(needs != null && needs.IsKnockedOut)} status='{lastStatus}'";
        }

        private static IEnumerator EnsureCrashCarReady(string phase)
        {
            if (Mode != null && Mode.IsDriving && Mode.CurrentVehicle != null) yield break;

            Note("BUG: vehicle lost (" + DescribeVehicleState(phase) + ") — recovering car");

            // Wait briefly if a police bust or clinic knockout transition is mid-flight so recovery does not race it.
            for (int w = 0; w < 20; w++)
            {
                bool busy = (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsBusting)
                    || (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut);
                if (!busy) break;
                yield return .25f;
            }

            if (PrisonSystem.IsPlayerInPrison)
                PrisonSystem.Instance?.ReleaseQuietlyForMission(true);
            PoliceWantedSystem.Instance?.ClearWantedQuietly();
            if (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.Health < 80f)
                PlayerNeedsController.Instance.ApplyMealRestore(0f, 0f, 100f);

            yield return CloseEverything();
            yield return EnsureDriving();
            if (Mode != null && (!Mode.IsDriving || Mode.CurrentVehicle == null) && Mode.PlayerSedan != null)
            {
                Mode.ForceVehicleMode(true);
                yield return .3f;
            }
            if (Mode == null || Mode.CurrentVehicle == null)
                Note("BUG: could not restore car (" + DescribeVehicleState(phase + " after recovery") + ")");
        }

        /// <summary>-botMode crash, -botPart ramps|people: drives over every ramp at several speeds, and into people of every kind.</summary>
        private static IEnumerator Play_crash()
        {
            yield return FishBoot();
            yield return CloseEverything();
            DayNightCycle.Instance?.SetTimeOfDay(13f);

            // Suppress police/wanted for the duration of the crash bot so cruisers don't block stunt ramps
            // or arrest the player during pedestrian-impact runs; restore original state on exit.
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            bool policeWasEnabled = police != null && police.enabled;
            if (police != null)
            {
                police.ClearWantedQuietly();
                police.enabled = false;
            }

            try
            {
                yield return EnsureDriving();
                string part = Arg("-botPart", "all");
                if (part == "all" || part == "ramps") yield return CrashRamps();
                if (part == "all" || part == "people") yield return CrashPeople();
                Note("crash complete");
            }
            finally
            {
                PoliceWantedSystem restorePolice = police != null ? police : PoliceWantedSystem.Instance;
                if (restorePolice != null)
                {
                    restorePolice.ClearWantedQuietly();
                    restorePolice.enabled = policeWasEnabled;
                }
            }
        }

        private static IEnumerator SetCar(Rigidbody body, Vector3 at, Vector3 dir, float wait)
        {
            Hub.SetTouchGas(false);
            body.position = at + Vector3.up * .6f; body.rotation = Quaternion.LookRotation(dir);
            body.transform.SetPositionAndRotation(body.position, body.rotation);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            yield return wait;
        }

        private static IEnumerator CrashRamps()
        {
            BotCrashCollisionProbe probe = null;
            foreach (Transform ramp in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x.name.StartsWith("StuntRamp_")).OrderBy(x => x.name).Skip(int.Parse(Arg("-first", "0"))).Take(int.Parse(Arg("-count", "99"))).ToArray())
            {
                _context = ramp.name;
                yield return EnsureCrashCarReady("before " + ramp.name);
                if (Mode == null || Mode.CurrentVehicle == null) continue;

                foreach ((float kmh, float side) in new[] { (35f, 0f), (60f, 0f), (90f, 1.2f) })
                {
                    yield return EnsureCrashCarReady($"{ramp.name} {kmh:0} km/h start");
                    if (Mode == null || Mode.CurrentVehicle == null) break;

                    SedanVehicleController car = Mode.CurrentVehicle;
                    Rigidbody body = car.GetComponent<Rigidbody>();
                    if (body == null) { Note("BUG: current vehicle has no Rigidbody"); break; }

                    if (probe == null || probe.gameObject != car.gameObject)
                    {
                        if (probe != null) Object.Destroy(probe);
                        probe = car.gameObject.AddComponent<BotCrashCollisionProbe>();
                    }
                    probe.ClearForRun(ramp, body);

                    Vector3 start = ramp.position - ramp.forward * 14f + ramp.right * side;
                    yield return SetCar(body, start, ramp.forward, 1.2f);

                    if (Mode.CurrentVehicle == null || !Mode.IsDriving)
                    {
                        Note("BUG: vehicle lost during SetCar: " + DescribeVehicleState($"{ramp.name} {kmh:0} km/h SetCar"));
                        if (probe.Hits.Count > 0) Note("hits: " + string.Join(" ; ", probe.Hits));
                        yield return EnsureCrashCarReady($"{ramp.name} {kmh:0} km/h post-SetCar");
                        if (Mode == null || Mode.CurrentVehicle == null) break;
                        car = Mode.CurrentVehicle;
                        body = car.GetComponent<Rigidbody>();
                        if (probe == null || probe.gameObject != car.gameObject)
                        {
                            if (probe != null) Object.Destroy(probe);
                            probe = car.gameObject.AddComponent<BotCrashCollisionProbe>();
                        }
                        probe.ClearForRun(ramp, body);
                        yield return SetCar(body, start, ramp.forward, .5f);
                    }

                    body.linearVelocity = ramp.forward * (kmh / 3.6f);
                    float top = 0f, ground = body.position.y, air = 0f, slow = 999f, end = 0f, seen = Time.time; bool shot = false; string trace = "";
                    float t0 = Time.time, real = Time.realtimeSinceStartup;
                    bool lostMidRun = false;
                    for (float w = 0f; w < 3.4f && Vector3.Dot(body.position - ramp.position, ramp.forward) < 38f; w = Time.time - t0)
                    {
                        SedanVehicleController curVeh = Mode != null ? Mode.CurrentVehicle : null;
                        if (curVeh == null || !Mode.IsDriving)
                        {
                            lostMidRun = true;
                            Note("BUG: vehicle lost mid-ramp: " + DescribeVehicleState($"{ramp.name} {kmh:0} km/h w={w:0.0}s"));
                            break;
                        }
                        Hub.SetTouchGas(Vector3.Dot(body.position - ramp.position, ramp.forward) < 3f && body.linearVelocity.magnitude * 3.6f < kmh);
                        float along = Vector3.Dot(body.position - ramp.position, ramp.forward), v = body.linearVelocity.magnitude * 3.6f;
                        if (along < 6f) { slow = Mathf.Min(slow, v); if (trace.Length < 260) trace += $" {along:0.0}/{body.position.y - ground:0.0}/{v:0}"; }
                        top = Mathf.Max(top, body.position.y - ground);
                        if (curVeh.IsAllWheelsAirborne && along > -4f) { air += Time.time - seen; end = along; if (!shot && along > 5f && side == 0f && kmh == 60f) { shot = true; FishShot("Crash_" + ramp.name, body.position - ramp.forward * 9f + ramp.right * 7f + Vector3.up * 3f, body.position, 960, 540); } }
                        seen = Time.time;
                        yield return .02f;
                    }
                    Hub.SetTouchGas(false);
                    yield return .5f;
                    SedanVehicleController afterVeh = Mode != null ? Mode.CurrentVehicle : null;
                    var harm = afterVeh != null ? afterVeh.GetComponent<VehicleDamageSystem>() : (car != null ? car.GetComponent<VehicleDamageSystem>() : null);
                    Note($"car after it: health {(harm != null ? harm.Health : -1f):0} mode={(Mode != null ? Mode.CurrentMode.ToString() : "null")} veh={(afterVeh != null ? afterVeh.name : "null")}");
                    if (probe != null && probe.Hits.Count > 0)
                        Note($"collisions ({probe.Hits.Count}): " + string.Join(" ; ", probe.Hits));
                    if (Arg("-repair", "1") == "1") harm?.RepairFull();
                    bool okRun = !lostMidRun && air > .15f && slow > kmh * .7f && Vector3.Dot(body.transform.up, Vector3.up) > .7f;
                    Expect(okRun, $"{ramp.name} {kmh:0} km/h side {side}: top {top:0.0} m, air {air:0.0} s to {end:0} m, took {Time.realtimeSinceStartup - real:0} s, slowest {slow:0}, upright {Vector3.Dot(body.transform.up, Vector3.up):0.0} |{(!okRun ? trace : "")}");
                    if (lostMidRun || afterVeh == null)
                        yield return EnsureCrashCarReady($"{ramp.name} {kmh:0} km/h post-run");
                }
            }
            if (probe != null) Object.Destroy(probe);
        }

        private static IEnumerator CrashPeople()
        {
            yield return EnsureCrashCarReady("before CrashPeople");
            if (Mode == null || Mode.CurrentVehicle == null) yield break;
            Vector3 road = new Vector3(-790f, 0f, -230f), dir = Vector3.forward;
            Rigidbody body = Mode.CurrentVehicle.GetComponent<Rigidbody>();
            foreach (string kind in Arg("-kinds", "CityLife_CrowdCitizen,IstanbulCitizen,Town,Living,Diverse,other").Split(','))
                foreach (float kmh in Arg("-kmh", "50,15").Split(',').Select(float.Parse))
                {
                    _context = $"{kind} at {kmh:0}";
                    Vector3 at = kind == "CityLife_CrowdCitizen" ? road : kind == "IstanbulCitizen" ? new Vector3(-846f, .1f, -230f) : kind == "Diverse" ? new Vector3(-40f, 0f, 98.5f) : new Vector3(-100f, 0f, 98.5f);
                    dir = at == road ? Vector3.forward : Vector3.right;
                    yield return SetCar(body, at, dir, 5f);
                    if (kind == "Diverse") yield return 3f;   // they wake up when somebody comes near
                    ProceduralHumanoid who = Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(h => !h.transform.IsChildOf(body.transform) && !h.transform.IsChildOf(Mode.FootController.transform)
                        && (kind == "Town" ? h.GetComponentInParent<TownPedestrian>() != null : kind == "Living" ? h.GetComponentInParent<LivingNpcColliderBridge>() is LivingNpcColliderBridge b && b != null && !b.IsDiverseCitizen
                            : kind == "Diverse" ? h.GetComponentInParent<LivingNpcColliderBridge>() is LivingNpcColliderBridge d && d != null && d.IsDiverseCitizen
                            : kind == "other" ? !h.name.Contains("Citizen") && h.GetComponentInChildren<Collider>() != null && h.GetComponentInParent<TownPedestrian>() == null && h.GetComponentInParent<LivingNpcColliderBridge>() == null : h.name.StartsWith(kind)))
                        .OrderBy(h => (h.transform.position - at).sqrMagnitude).FirstOrDefault();
                    if (who == null)
                    {
                        LivingNpcColliderBridge[] all = Object.FindObjectsByType<LivingNpcColliderBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                        Note($"nobody of this kind; bridges {all.Length}, diverse {all.Count(x => x.IsDiverseCitizen)}, active diverse {all.Count(x => x.IsDiverseCitizen && x.isActiveAndEnabled)}, populator {OurWorld.World.IslandCitizensPopulator.Instance != null}");
                        continue;
                    }
                    TownPedestrian town = who.GetComponentInParent<TownPedestrian>();
                    Transform root = town != null ? town.transform : who.transform;
                    Vector3 stand = Ground(at + dir * 7f + Vector3.up);
                    if (Physics.BoxCast(at + Vector3.up * 1.1f, new Vector3(.9f, .4f, .5f), dir, out RaycastHit way, Quaternion.LookRotation(dir), 25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !way.transform.IsChildOf(body.transform)) Note($"in the way: {PathOf(way.transform)} at {way.point:0.0}");
                    if (!Mode.IsDriving || Mode.CurrentVehicle == null)
                    {
                        yield return EnsureCrashCarReady($"CrashPeople {kind} {kmh:0}");
                        if (Mode == null || Mode.CurrentVehicle == null) continue;
                        body = Mode.CurrentVehicle.GetComponent<Rigidbody>();
                        if (body == null) continue;
                        yield return SetCar(body, at, dir, .5f);
                    }
                    root.position = stand; Physics.SyncTransforms();
                    body.linearVelocity = dir * (kmh / 3.6f);
                    float slow = 999f, high = 0f, far = 0f, wobble = 0f; bool shot = false; Vector3 left = stand; float gap = 99f, miss = 99f; bool struck = false;
                    float t0 = Time.time;
                    for (float w = 0f; w < 3f; w = Time.time - t0)
                    {
                        Hub.SetTouchGas(body.linearVelocity.magnitude * 3.6f < kmh);
                        float v = Vector3.Dot(body.linearVelocity, dir) * 3.6f, along = Vector3.Dot(body.position - stand, dir);
                        if (along < -3f) left = root.position; else if (along < 5f) slow = Mathf.Min(slow, v);
                        wobble = Mathf.Max(wobble, body.position.y - at.y);
                        Vector3 local = body.transform.InverseTransformPoint(root.position);
                        struck |= root.GetComponentInChildren<OurWorld.Vehicle.StruckPerson>() is OurWorld.Vehicle.StruckPerson sp && sp != null && sp.Busy;
                        if (!struck && Mathf.Abs(local.z) < 2.3f) miss = Mathf.Min(miss, Mathf.Abs(local.x));
                        gap = Mathf.Min(gap, new Vector2(local.x, local.z).magnitude);
                        high = Mathf.Max(high, root.position.y - stand.y); far = Mathf.Max(far, Vector3.Dot(root.position - left, dir));
                        if (!shot && along > 0f && kmh > 40f) { shot = true; FishShot("Crash_" + kind, body.position + Vector3.right * 10f - Vector3.forward * 5f + Vector3.up * 2.5f, body.position + dir * 3f + Vector3.up, 960, 540); }
                        yield return .02f;
                    }
                    Hub.SetTouchGas(false);
                    PoliceWantedSystem.Instance?.ClearWantedQuietly();
                    Expect(slow > kmh * .75f && far > 1f, $"{who.name}: car {kmh:0} -> {slow:0} km/h, person thrown {far:0.0} m, {high:0.0} m up, stands {Vector3.Distance(root.position, stand):0.0} m away; car rose {wobble:0.0}; struck {struck}, nearest {gap:0.0} m, passed beside at {miss:0.0} m, active {root.gameObject.activeInHierarchy}");
                    if (kmh > 40f) FishShot($"Crash_{kind}_after", root.position + new Vector3(4f, 2f, -3f), root.position + Vector3.up * .4f, 960, 540);
                }
        }
    }
}
#endif
