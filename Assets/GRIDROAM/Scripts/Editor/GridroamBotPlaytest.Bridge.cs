#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode bridge: drives over the strait on both sides at town and at full speed, then looks for steps on every other road.</summary>
        private static IEnumerator Play_bridge()
        {
            yield return FishBoot();
            yield return EnsureDriving();
            SedanVehicleController car = Mode.CurrentVehicle;
            if (!Expect2(car != null, "in the car")) yield break;
            string part = Arg("-botPart", "all");
            _context = "bridge profile";
            foreach (float z in new[] { -6f, -3.4f, 0f, 3.4f, 6f }) RoadSteps("bridge z " + z, new Vector3(-545f, 0f, z), new Vector3(-776f, 0f, z), 14f, true);
            FishShot("Bridge_foot", new Vector3(-540f, 4.2f, 0f), new Vector3(-590f, 5f, 0f));
            FishShot("Bridge_top", new Vector3(-588f, 11.5f, 0f), new Vector3(-620f, 7.5f, 0f));
            FishShot("Bridge_side", new Vector3(-575f, 9f, 34f), new Vector3(-600f, 6f, 0f));
            _context = "bridge drive";
            Transform[] flow = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(q => q.name.StartsWith("IstanbulTrafficCar_0") && q.name.CompareTo("IstanbulTrafficCar_04") < 0).OrderBy(q => q.name).ToArray();
            var low = flow.ToDictionary(q => q, q => q.position.x); var high = flow.ToDictionary(q => q, q => q.position.x); int wrong = 0;
            void Watch()
            {
                foreach (Transform q in flow)
                {
                    low[q] = Mathf.Min(low[q], q.position.x); high[q] = Mathf.Max(high[q], q.position.x);
                    if (Mathf.Abs(q.forward.x) > .9f && Mathf.Abs(q.position.z) > 2f && q.forward.x * q.position.z > 0f) wrong++;
                }
            }
            // The traffic first, watched from the middle of the bridge at the kerb.
            if (part != "drive")
            {
                car.TeleportAndReset(new Vector3(-660f, 8.8f, 5.9f), Quaternion.LookRotation(Vector3.left));
                var still = flow.ToDictionary(q => q, q => 0f); var was = flow.ToDictionary(q => q, q => q.position);
                for (float w = 0f; w < 60f; w += .1f)
                {
                    Watch(); yield return .1f;
                    if (Mathf.Abs(w - 6f) < .05f) FishShot("Bridge_traffic", new Vector3(-560f, 5f, 16f), new Vector3(-585f, 3f, 0f));
                    foreach (Transform q in flow)
                    {
                        still[q] = q.gameObject.activeInHierarchy && (q.position - was[q]).sqrMagnitude < 1e-5f ? still[q] + .1f : 0f; was[q] = q.position;
                        if (Mathf.Abs(still[q] - 3f) > .04f) continue;
                        Vector3 from = q.position + q.forward * 2.35f + Vector3.up * .85f;
                        Note($"{q.name} waits at {q.position:0.0} pitch {q.eulerAngles.x:0.0}: cast " + string.Join(" | ", Physics.BoxCastAll(from, new Vector3(.95f, .55f, .3f), q.forward, q.rotation, 8.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(h => !h.transform.IsChildOf(q)).Select(h => $"{h.transform.root.name}/{h.collider.name} d{h.distance:0.0} n{h.normal:0.00} at {h.point:0.0}"))
                            + " || near " + string.Join(" | ", Physics.OverlapBox(q.position + q.forward * 2.65f + Vector3.up * .85f, new Vector3(.95f, .58f, .65f), q.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(q)).Select(k => k.name)));
                    }
                }
                // Those that were asleep beyond the culling distance are watched from the shore they are on.
                foreach (Transform q in flow) if (high[q] - low[q] < 5f) { car.TeleportAndReset(new Vector3(-545f, .4f, 5.9f), Quaternion.LookRotation(Vector3.left)); break; }
                for (float w = 0f; w < 20f; w += .1f) { Watch(); yield return .1f; }
                foreach (Transform q in flow) Expect(high[q] - low[q] > 80f, $"{q.name} keeps moving: {high[q] - low[q]:0} m");
                foreach (Transform q in flow) Note($"{q.name} moved over {high[q] - low[q]:0} m, now at {q.position:0}, active {q.gameObject.activeInHierarchy}");
                Expect(wrong == 0, $"traffic in the wrong lane: {wrong} looks");
            }
            if (part == "traffic") yield break;
            foreach ((float dir, float z, float top) in new[] { (-1f, 3.4f, 30f), (1f, -3.4f, 30f), (-1f, 3.4f, 95f), (1f, -3.4f, 95f) })
            {
                float from = -660f - dir * 122f;
                Object.FindAnyObjectByType<IslandLivingDistrictsPopulator>().enabled = top < 50f;
                if (top > 50f) foreach (Transform q in flow) q.gameObject.SetActive(false);
                car.SetFuel(1f);
                car.TeleportAndReset(new Vector3(from, .35f, z), Quaternion.LookRotation(Vector3.right * dir));
                yield return 1f;
                float slowest = 999f, tilt = 0f, fastest = 0f, t = 0f, jolt = 0f, lastV = 0f;
                Vector3 last = car.transform.position; bool told = false;
                for (; t < 60f; t += .05f)
                {
                    Vector3 p = car.transform.position;
                    float gone = (p.x - from) * dir;
                    if (gone > 240f) break;
                    float want = Mathf.Atan2(z - p.z, 14f) * Mathf.Rad2Deg * -dir + (dir > 0f ? 90f : 270f), ang = Mathf.DeltaAngle(car.transform.eulerAngles.y, want);
                    Hub.SetTouchSteerLeft(ang < -2.5f); Hub.SetTouchSteerRight(ang > 2.5f);
                    Hub.SetTouchGas(car.SpeedKmh < top);
                    yield return .05f;
                    float v = (car.transform.position.y - last.y) / .05f;
                    last = car.transform.position;
                    if (gone > 25f && car.SpeedKmh < 3f && !told)
                    {
                        told = true;
                        Note($"stops at {car.transform.position:0.00}, touching: " + string.Join(", ", Physics.OverlapBox(car.transform.position + Vector3.up * .8f, new Vector3(1.4f, .75f, 3.2f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(car.transform)).Select(k => k.transform.root.name + "/" + k.name).Distinct().Take(8)));
                    }
                    if (gone > 25f) { slowest = Mathf.Min(slowest, car.SpeedKmh); jolt = Mathf.Max(jolt, Mathf.Abs(v - lastV)); }
                    fastest = Mathf.Max(fastest, car.SpeedKmh);
                    tilt = Mathf.Max(tilt, Vector3.Angle(car.transform.up, Vector3.up));
                    lastV = v;
                }
                Hub.ClearDrivingTouchInputs();
                if (car.SpeedKmh < 3f)
                    Note($"stands at {car.transform.position:0.00}, touching: " + string.Join(", ", Physics.OverlapBox(car.transform.position + Vector3.up * .8f, new Vector3(1.2f, .75f, 2.9f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(car.transform)).Select(k => k.transform.root.name + "/" + k.name).Distinct().Take(8)));
                float done = (car.transform.position.x - from) * dir;
                Expect(done > 240f && slowest > 8f, $"{(dir < 0f ? "west" : "east")}bound up to {top:0} km/h: {done:0} m in {t:0.0} s, slowest {slowest:0}, fastest {fastest:0} km/h, tilt {tilt:0} deg, jolt {jolt:0.0} m/s, z {car.transform.position.z:0.0}");
            }
            Object.FindAnyObjectByType<IslandLivingDistrictsPopulator>().enabled = true;
            _context = "other roads";
            AmbientTrafficManager atm = AmbientTrafficManager.Instance;
            if (atm != null && Priv(atm, "loopWaypoints") is List<Transform> loop)
                for (int i = 0; i < loop.Count; i++) RoadSteps("traffic " + i, loop[i].position, loop[(i + 1) % loop.Count].position, 7f, false);
            foreach (Transform b in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(q => q.name.Contains("Bridge") && (q.name.Contains("Deck") || q.name.Contains("Ramp"))))
                Note($"also a bridge: {b.name} at {b.position:0.0}");
        }

        /// <summary>Height of the ground every 20 cm along a line; notes each jump a wheel would hit.</summary>
        private static void RoadSteps(string what, Vector3 a, Vector3 b, float above, bool always)
        {
            float length = Flat(b - a).magnitude, worst = 0f, last = float.NaN;
            var at = Vector3.zero; string on = "";
            for (float d = 0f; d < length; d += .2f)
            {
                Vector3 p = Vector3.Lerp(a, b, d / length); p.y = Mathf.Max(a.y, 0f) + above;
                float y = float.NaN; string n = "";
                foreach (RaycastHit h in Physics.RaycastAll(p, Vector3.down, above + 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(q => q.distance))
                {
                    if (h.rigidbody != null || h.collider is CharacterController || h.collider.GetComponentInParent<SedanVehicleController>() != null) continue;
                    if (float.IsNaN(y) && h.point.y < (always ? 9f : p.y - above + 1.2f)) { y = h.point.y; n = h.collider.name; }
                }
                if (!float.IsNaN(y) && !float.IsNaN(last) && Mathf.Abs(y - last) > worst) { worst = Mathf.Abs(y - last); at = p; on = n; }
                last = y;
            }
            if (always) Expect(worst < .07f, $"{what}: largest jump {worst * 100f:0.0} cm at x {at.x:0.0} ({on})");
            else if (worst > .08f) Note($"STEP {what}: {worst * 100f:0} cm at ({at.x:0.0}, {at.z:0.0}) on {on}");
        }
    }
}
#endif
