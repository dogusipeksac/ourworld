#if OURWORLD_PERF || UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Perf
{
    /// <summary>
    /// Scenario "check": things that have only gone wrong in a real build (meshes that cannot be read there, shaders left out).
    /// Writes [PHONE] ok / BUG lines to the log and pictures to the persistent folder; measures nothing.
    /// </summary>
    public static class PerfPhoneChecks
    {
        private static int _bugs;
        private static void Say(bool ok, string what) { if (!ok) _bugs++; Debug.Log($"[PHONE] {(ok ? "ok" : "BUG")}: {what}"); }

        public static IEnumerator Run(PlayerModeController mode, InputHub hub, ThirdPersonCameraRig cam, PerfScenarioResult result)
        {
            _bugs = 0;
            // The restaurant on the west shore where one used to end up between table and window, off the floor
            Vector3 place = new Vector3(-845f, 0f, -281f);
            for (int round = 0; round < 4; round++)
            {
                int door = Enumerable.Range(0, CityHomes.DoorCount).OrderBy(i => Flat(CityHomes.DoorAt(i).at - place).sqrMagnitude).First();
                var d = CityHomes.DoorAt(door);
                Vector3 ahead = Quaternion.Euler(0f, d.yaw, 0f) * Vector3.forward;
                mode.FootController.TeleportTo(d.at + ahead * 1.1f + Vector3.up * .1f, Quaternion.LookRotation(-ahead));
                yield return new WaitForSecondsRealtime(round == 0 ? 5f : 1.5f);
                InteractableTrigger t = mode.NearestInteractable;
                hub.TriggerTouchInteract();
                yield return new WaitForSecondsRealtime(1.6f);
                bool inside = CityHomes.Instance != null && CityHomes.Instance.IsInside;
                if (!inside) { Say(false, $"door {door} {d.trade} stays shut, prompt {(t != null ? t.InteractableId : "none")}"); continue; }
                Transform rooms = GameObject.Find("CityHome_Rooms").transform, foot = mode.FootController.transform;
                float high = 0f;
                for (int k = 0; k < 6; k++)
                {
                    Vector3 dir = Quaternion.Euler(0f, d.yaw + 180f + (k + round) * 77f, 0f) * Vector3.forward;
                    Vector3 fwd = cam != null ? cam.FlatForward : Vector3.forward, right = cam != null ? cam.FlatRight : Vector3.right;
                    hub.SetTouchMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd)));
                    yield return new WaitForSecondsRealtime(.8f);
                    hub.SetTouchMove(Vector2.zero);
                    yield return new WaitForSecondsRealtime(.3f);
                    high = Mathf.Max(high, rooms.InverseTransformPoint(foot.position).y);
                }
                Say(high < .32f, $"door {door} {d.trade}: walked about, highest {high:0.00} m over the lawn, now at {rooms.InverseTransformPoint(foot.position):0.0}");
                if (round == 0) { ScreenCapture.CaptureScreenshot("phone_room.png"); yield return new WaitForSecondsRealtime(1f); }
                InteractableTrigger exit = rooms.GetComponentsInChildren<InteractableTrigger>().First(x => x.InteractableId == "city_exit");
                mode.FootController.TeleportTo(exit.transform.position - rooms.forward * .8f, rooms.rotation);
                yield return new WaitForSecondsRealtime(.8f);
                hub.TriggerTouchInteract();
                yield return new WaitForSecondsRealtime(1.5f);
                Say(!CityHomes.Instance.IsInside, "out again");
            }

            // Sunken boat and reef rocks: is there something to bump into?
            DiveReef reef = Object.FindAnyObjectByType<DiveReef>();
            int solid = 0, empty = 0;
            foreach (MeshCollider c in reef != null ? reef.GetComponentsInChildren<MeshCollider>(true) : new MeshCollider[0])
            {
                if (c.sharedMesh == null || !c.gameObject.activeInHierarchy) continue;
                // From just outside some of its own faces: loose rocks share one mesh, so rays spread over its box would miss them
                Mesh m = c.sharedMesh;
                bool hit = false;
                if (m.isReadable)
                {
                    Vector3[] v = m.vertices; int[] t = m.triangles;
                    for (int k = 0; k < 12 && !hit; k++)
                    {
                        int n3 = t.Length / 3, f = (n3 * k / 12 + 37 + k * 5) % n3 * 3; // shifted: the first faces of a rock are its pole, without area
                        Vector3 p0 = c.transform.TransformPoint(v[t[f]]), p1 = c.transform.TransformPoint(v[t[f + 1]]), p2 = c.transform.TransformPoint(v[t[f + 2]]);
                        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                        hit = n != Vector3.zero && c.Raycast(new Ray((p0 + p1 + p2) / 3f + n * .2f, -n), out _, .4f);
                    }
                }
                if (hit) solid++; else { empty++; if (empty < 4) Debug.Log($"[PHONE] not solid: {c.sharedMesh.name} at {c.transform.position:0}, readable {m.isReadable}, {m.vertexCount} corners, box {c.bounds.center:0.0} {c.bounds.size:0.0}, on {c.enabled}"); }
            }
            Say(solid > 0 && empty == 0, $"sea bed: {solid} solid, {empty} one can swim through");
            result.Valid = _bugs == 0;
            result.InvalidReason = _bugs == 0 ? string.Empty : _bugs + "_phone_bugs";
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
#endif
