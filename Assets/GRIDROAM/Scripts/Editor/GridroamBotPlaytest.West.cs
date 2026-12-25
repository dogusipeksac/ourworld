#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode west, -botPart tour|use|life|drive: the far shore as a player meets it. Pictures from every corner, every prompt pressed,
        /// people and cars watched, every street driven.</summary>
        private static IEnumerator Play_west()
        {
            yield return FishBoot();
            yield return EnsureOnFoot();
            Mode.OnStatusMessage += m => { if (!string.IsNullOrEmpty(m)) _statusLog.Add(m.Replace('\n', ' ')); };
            DayNightCycle.Instance?.SetTimeOfDay(float.Parse(Arg("-hour", "13"), System.Globalization.CultureInfo.InvariantCulture));
            string part = Arg("-botPart", "all");
            if (part == "all" || part == "tour") yield return WestTour();
            if (part == "all" || part == "use") yield return WestUse();
            if (part == "all" || part == "life") yield return WestLife();
            if (part == "all" || part == "drive") yield return WestDrive();
            Note("west complete");
        }

        private static IEnumerator WestTour()
        {
            var stops = new List<(string, Vector3, float)>
            {
                ("bridge_end", new Vector3(-768f, 1f, 6f), 270f), ("coast_n", new Vector3(-776f, 0f, 30f), 340f), ("clock", new Vector3(-776f, 0f, 80f), 140f), ("harbour", new Vector3(-790f, 0f, 84f), 45f),
                ("harbour_shops", new Vector3(-797f, 0f, 100f), 270f), ("pier", new Vector3(-776f, 0f, 104f), 100f), ("barbaros_s", new Vector3(-835f, 0f, 52f), 0f), ("barbaros_n", new Vector3(-835f, 0f, 134f), 180f),
                ("ciragan", new Vector3(-795f, 0f, 46f), 270f), ("ihlamur", new Vector3(-890f, 0f, 52f), 0f), ("block_w", new Vector3(-925f, 0f, 90f), 270f), ("tarla_s", new Vector3(-965f, 0f, 52f), 0f),
                ("tarla_n", new Vector3(-965f, 0f, 250f), 180f), ("sinan", new Vector3(-800f, 0f, 140f), 270f), ("galata_e", new Vector3(-805f, 0f, 195f), 270f), ("galata_s", new Vector3(-850f, 0f, 155f), 0f),
                ("galata_n", new Vector3(-860f, 0f, 238f), 180f), ("tram", new Vector3(-872f, 0f, 160f), 340f), ("mesrut", new Vector3(-915f, 0f, 150f), 0f), ("galip", new Vector3(-800f, 0f, 258f), 270f),
                ("behind_beyoglu", new Vector3(-905f, 0f, 200f), 90f), ("north_end", new Vector3(-785f, 0f, 262f), 0f), ("karakoy", new Vector3(-795f, 0f, -46f), 270f), ("divan", new Vector3(-815f, 0f, -50f), 180f),
                ("beyazit", new Vector3(-915f, 0f, -50f), 180f), ("alemdar", new Vector3(-795f, 0f, -118f), 270f), ("square_e", new Vector3(-808f, 0f, -195f), 270f), ("square_n", new Vector3(-850f, 0f, -150f), 180f),
                ("mosque_back", new Vector3(-898f, 0f, -195f), 90f), ("bazaar_gate", new Vector3(-900f, 0f, -195f), 270f), ("bazaar_in", new Vector3(-918f, 0f, -195f), 270f), ("bazaar_w", new Vector3(-968f, 0f, -195f), 90f),
                ("ayasofya", new Vector3(-895f, 0f, -262f), 0f), ("kennedy", new Vector3(-800f, 0f, -272f), 270f), ("nuru", new Vector3(-978f, 0f, -262f), 0f), ("south_end", new Vector3(-785f, 0f, -270f), 180f),
                ("beach_sw", new Vector3(-930f, 0f, -330f), 215f), ("west_shore", new Vector3(-1010f, 0f, 0f), 270f), ("nw", new Vector3(-940f, 0f, 320f), 320f), ("meadow_n", new Vector3(-850f, 0f, 330f), 0f),
                ("between", new Vector3(-880f, 0f, 0f), 90f), ("quay_n", new Vector3(-748f, .8f, 180f), 0f), ("quay_s", new Vector3(-748f, .8f, -180f), 180f), ("quay_end", new Vector3(-748f, .8f, 400f), 0f)
            };
            foreach ((string name, Vector3 at, float yaw) in stops)
            {
                _context = "tour " + name;
                Vector3 feet = Ground(at + Vector3.up * 1f);
                PlacePlayer(feet);
                yield return 1.5f;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 dir = Quaternion.Euler(0f, yaw + k * 180f, 0f) * Vector3.forward;
                    FishShot($"West_{name}_{k}", feet + Vector3.up * 2.1f, feet + Vector3.up * 1.9f + dir * 10f, 960, 540);
                }
            }
        }

        private static readonly Vector3[] WestPlaces =
        {
            new Vector3(-805f, .3f, 92f), new Vector3(-846f, .3f, 172f), new Vector3(-828f, .3f, -206f), new Vector3(-905f, .3f, -190f), new Vector3(-950f, .3f, 90f), new Vector3(-890f, .3f, -90f)
        };

        /// <summary>Goes to every prompt of the shore, presses it, and says what came of it.</summary>
        private static IEnumerator WestUse()
        {
            var done = new HashSet<string>();
            foreach (Vector3 place in WestPlaces)
            {
                PlacePlayer(place);
                yield return 4f;
                Mode.RefreshInteractablesCache();
                foreach (InteractableTrigger t in Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(t => t.enabled && t.transform.position.x < -740f).OrderBy(t => (t.transform.position - place).sqrMagnitude).ToArray())
                {
                    if (t == null || !t.isActiveAndEnabled || !done.Add(t.InteractableId + t.name)) continue;
                    Vector3 p = t.transform.position;
                    _context = $"use {t.Kind} {t.InteractableId}";
                    yield return CloseEverything();
                    SetMoney(500);
                    bool near = false; string other = "";
                    foreach (Vector3 side in new[] { t.transform.forward, -t.transform.forward, t.transform.right, -t.transform.right })
                        foreach (float r in new[] { 1.3f, 2.1f })
                        {
                            if (near || t == null) continue;
                            Vector3 d = new Vector3(side.x, 0f, side.z).normalized;
                            Mode.FootController.TeleportTo(Ground(t.transform.position + d * r), Quaternion.LookRotation(-d));
                            yield return .5f;
                            near = Mode.NearestInteractable == t;
                            if (!near) other = Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "none";
                        }
                    if (!near) { Note($"BUG: {t?.Kind} {t?.InteractableId} at {p:0.0}: no prompt, nearest {other}"); continue; }
                    _snapSubject = t.transform; Snap before = TakeSnap(); int said = _statusLog.Count;
                    Hub.TriggerTouchInteract();
                    yield return 1.5f;
                    string diff = before.Diff(TakeSnap());
                    Expect(!string.IsNullOrEmpty(diff) || _statusLog.Count > said, $"{t?.Kind} {t?.InteractableId} at {p:0.0}: {diff} {(_statusLog.Count > said ? _statusLog.Last() : "")}");
                    if (Mode.CurrentMode != ControlMode.OnFoot) { yield return CloseEverything(); if (Mode.CurrentMode != ControlMode.OnFoot) Mode.SetOnFootMode(true); yield return .4f; }
                }
            }
        }

        /// <summary>Watches people and cars: who walks through a wall or a thing, hangs in the air, drives through something or jumps.</summary>
        private static IEnumerator WestLife()
        {
            foreach (Vector3 place in WestPlaces)
            {
                _context = $"life at {place:0}";
                PlacePlayer(place);
                yield return 4f;
                var inside = new Dictionary<string, int>(); var last = new Dictionary<Transform, (Vector3 p, Vector3 f)>();
                int people = 0, cars = 0; var way = new Dictionary<Transform, (float m, int n)>();
                for (int i = 0; i < 100; i++)
                {
                    yield return .2f;
                    foreach (ProceduralHumanoid h in Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    {
                        Vector3 p = h.transform.position;
                        if (h.transform.IsChildOf(Mode.FootController.transform) || p.x > -745f || (p - place).sqrMagnitude > 90f * 90f) continue;
                        if (i == 50) people++;
                        foreach (Collider c in Physics.OverlapSphere(p + Vector3.up * .95f, .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            if (c.transform.IsChildOf(h.transform) || c is CharacterController || c.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                            string k = $"{h.name} in {PathOf(c.transform)}"; inside.TryGetValue(k, out int n); inside[k] = n + 1;
                        }
                        float gap = FeetGap(p);
                        if (gap > .2f) { string k = $"{h.name} {gap:0.0} m in the air"; inside.TryGetValue(k, out int n); inside[k] = n + 1; }
                    }
                    foreach (Transform t in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.name.Contains("TrafficCar") && r.position.x < -745f).Select(r => r.transform))
                    {
                        if (i == 50) cars++;
                        if (last.TryGetValue(t, out var was) && (Vector3.Angle(was.f, t.forward) > 75f || (t.position - was.p).magnitude > 6f)) { string k = $"{t.name} jumps or flips at {t.position:0}"; inside.TryGetValue(k, out int n); inside[k] = n + 1; }
                        way.TryGetValue(t, out var w); way[t] = (w.m + (last.ContainsKey(t) ? (t.position - last[t].p).magnitude : 0f), w.n + 1);
                        last[t] = (t.position, t.forward);
                        foreach (Collider c in Physics.OverlapBox(t.position + Vector3.up * .9f, new Vector3(.8f, .35f, 2f), t.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            if (c.transform.IsChildOf(t)) continue;
                            string k = $"{t.name} in {PathOf(c.transform)}"; inside.TryGetValue(k, out int n); inside[k] = n + 1;
                        }
                    }
                }
                Note($"{people} people, {cars} cars near: " + string.Join(", ", way.Select(k => $"{k.Key.name} {k.Value.m:0} m in {k.Value.n * .2f:0} s")));
                foreach (var k in way.Where(k => k.Value.n > 50 && k.Value.m < 5f)) Note($"BUG: {k.Key.name} stands at {k.Key.position:0.0}");
                foreach (var kv in inside.Where(k => k.Value > 1 || k.Key.Contains("jumps")).OrderByDescending(k => k.Value).Take(25)) Note($"BUG: x{kv.Value} {kv.Key}");
            }
        }

        /// <summary>Drives a car sized box along both lanes of every road of the shore: anything standing there stops a player's car as well.</summary>
        private static IEnumerator WestDrive()
        {
            foreach (IslandRoads.Road r in IslandRoads.West.Concat(IslandRoads.WestStreets).Where(r => Mathf.Min(r.Ax, r.Bx) < -760f))
            {
                Vector3 a = new Vector3(Mathf.Min(r.Ax, -765f), 0f, r.Az), b = new Vector3(r.Bx, 0f, r.Bz), dir = (b - a).normalized, side = Vector3.Cross(Vector3.up, dir);
                float len = Vector3.Distance(a, b); var hits = new Dictionary<string, Vector3>();
                for (float d = 0f; d <= len; d += 1.5f)
                {
                    if (Mathf.Repeat(d, 30f) < 1.5f) { PlacePlayer(Ground(a + dir * d + Vector3.up) + side * (r.Width * .5f + 2f)); yield return .8f; }
                    foreach (float lane in new[] { -r.Width * .25f, r.Width * .25f })
                        foreach (Collider c in Physics.OverlapBox(a + dir * d + side * lane + Vector3.up * .95f, new Vector3(1f, .55f, 1.5f), Quaternion.LookRotation(dir), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            if (!(c is CharacterController) && !c.transform.IsChildOf(Mode.FootController.transform) && c.GetComponentInParent<ProceduralHumanoid>() == null && !c.name.Contains("Traffic") && !PathOf(c.transform).Contains("Traffic")) hits.TryAdd(PathOf(c.transform), c.bounds.center);
                }
                Expect(hits.Count == 0, $"{r.Name ?? "coast road"} ({r.Ax},{r.Az})-({r.Bx},{r.Bz}): " + string.Join("; ", hits.Take(8).Select(h => $"{h.Key} {h.Value:0.0}")));
            }
        }
    }
}
#endif
