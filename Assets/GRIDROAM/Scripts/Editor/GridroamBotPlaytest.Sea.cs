#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Fishing;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode sea: dives at every wreck yard, takes the chest and every sunken find, uses the piers ashore.</summary>
        private static IEnumerator Play_sea()
        {
            yield return FishBoot();
            DayNightCycle.Instance?.SetTimeOfDay(12f);
            SaveData data = SaveManager.Instance.Data;
            data.diving = new DivingSave();
            DiveSystem s = DiveSystem.Instance;
            foreach (SeaWrecks.Yard y in SeaWrecks.Yards)
            {
                _context = "yard " + y.Id;
                float floor = DiveReef.FloorAt(y.At.x, y.At.y);
                Expect(Mathf.Abs(floor + y.Depth) < 1.5f, $"{y.NameTr} lies at {-floor:0.0} m, {IslandDesertedOceanBuilder.SignedDistanceToCoast(y.At.x, y.At.y):0} m off the coast");
                float land = float.MaxValue;
                foreach (Vector2 c in new[] { new Vector2(y.Area.xMin, y.Area.yMin), new Vector2(y.Area.xMax, y.Area.yMin), new Vector2(y.Area.xMin, y.Area.yMax), new Vector2(y.Area.xMax, y.Area.yMax) }) land = Mathf.Min(land, IslandDesertedOceanBuilder.SignedDistanceToCoast(c.x, c.y));
                Expect(land > 20f, $"its hole keeps {land:0} m off the shore");
                Vector3 pier = SeaWrecks.PierAt(y.Angle), o = SeaWrecks.Outward(y.Angle);
                Mode.FootController.TeleportTo(pier - o * 20f + Vector3.up * .4f, Quaternion.LookRotation(o));
                yield return 9f;                                               // the boat of the last dive goes home first
                FishShot("Sea_pier_" + y.Id, pier - o * 24f + new Vector3(-o.z, 0f, o.x) * 9f + Vector3.up * 5f, pier + o * 12f, 1300, 760);
                Mode.FootController.TeleportTo(pier + o * 4f + Vector3.up * 1f, Quaternion.LookRotation(o));
                yield return 1.5f;
                Expect(Mode.ActiveWorldPosition.y > .4f, $"the pier carries at {Mode.ActiveWorldPosition.y:0.00} m");
                Expect(FindTrigger("fishing_skiff") != null && (FindTrigger("fishing_skiff").transform.position - pier).magnitude < 12f, "the boat waits at this pier");
                if (FishingSkiff.Instance.Board())
                {
                    yield return 1f;
                    FishingSkiff.Instance.PlaceOffshore(98f);
                    yield return .5f;
                    Expect((new Vector2(Mode.ActiveWorldPosition.x, Mode.ActiveWorldPosition.z) - y.At).magnitude < 34f, $"boat is {(new Vector2(Mode.ActiveWorldPosition.x, Mode.ActiveWorldPosition.z) - y.At).magnitude:0} m from the wreck");
                    FishingSkiff.Instance.DiveFromBoat();
                    yield return 3f;
                }
                else Note("BUG: cannot board");
                Expect(s.IsDiving, "diving from the boat");
                s.SetAir01(1f);
                Vector2 side = y.Local(new Vector2(17f, 0f));
                DiveTo(side.x, floor + 6f, side.y);
                yield return 2f;
                Expect(data.diving.wrecks.Contains(y.Id), "discovery recorded");
                foreach ((string n, float ax, float az, float up) in new[] { ("a", 20f, 9f, 8f), ("b", -17f, -12f, 5f) })
                {
                    Vector2 e = y.Local(new Vector2(ax, az));
                    FishShot($"Sea_{y.Id}_{n}", new Vector3(e.x, floor + up, e.y), new Vector3(y.At.x, floor + 2f, y.At.y), 1300, 760);
                }
                DiveReef.Item chest = DiveReef.Instance.Items.First(i => i.Key == y.Id);
                s.SetAir01(1f);
                yield return Take(chest, y.NameTr + " chest");
                Expect(data.diving.chests.Contains(y.Id), "chest recorded");
            }
            foreach (DiveReef.Item it in DiveReef.Instance.Items.Where(i => i.Kind == DiveReef.ItemKind.Relic).ToArray())
            {
                _context = "find " + it.Key;
                Vector3 p = it.Tr.position;
                if (!s.IsDiving || (s.Centre - p).magnitude > 60f) yield return EnterDive(p.x - 2f, p.z);
                s.SetAir01(1f);
                yield return Take(it, SeaWrecks.NameOf(it.Key));
            }
            _context = "stranded ship";
            Vector3 q = SeaWrecks.Outward(SeaWrecks.AgroundAngle), ship = SeaWrecks.ShoreAt(SeaWrecks.AgroundAngle, 0f, -3f);
            Mode.FootController.TeleportTo(ship - q * 6f + Vector3.up * .5f, Quaternion.LookRotation(q));
            yield return 3f;
            FishShot("Sea_aground", ship - q * 13f + new Vector3(-q.z, 0f, q.x) * 8f + Vector3.up * 3.4f, ship + Vector3.up * 1.4f, 1300, 760);
            Expect(Mode.NearestInteractable != null && Mode.NearestInteractable.InteractableId == "sea_aground", "the stranded ship can be searched");
            Hub.TriggerTouchInteract();
            yield return 2f;
            Expect(data.diving.relics.Count == SeaWrecks.Relics.Length, $"{data.diving.relics.Count}/{SeaWrecks.Relics.Length} finds in the collection");
            foreach ((float deg, float off, string n) in new[] { (20f, 390f, "cargo") })
            {
                Transform t = GameObject.Find("Sea_Ship_Cargo").transform;
                Vector3 side = Vector3.Cross(Vector3.up, t.forward);
                FishShot("Sea_" + n, t.position + side * 48f + t.forward * 26f + Vector3.up * 12f, t.position + Vector3.up * 4f, 1300, 760);
            }
        }

        private static IEnumerator Take(DiveReef.Item it, string what)
        {
            DiveSystem s = DiveSystem.Instance;
            SaveData data = SaveManager.Instance.Data;
            Vector3 p = it.Tr.position;
            DiveTo(p.x - 1.1f, p.y + 1.2f, p.z);
            DiveLook(90f, 40f);
            yield return 1.2f;
            if (it.Kind == DiveReef.ItemKind.Relic) FishShot("Sea_find_" + it.Key, p + new Vector3(-1.5f, 1f, -1.1f), p + Vector3.up * .25f, 700, 500);
            int cash = data.money;
            if (!s.IsDiving) { Note($"BUG: {what}: not diving at {Mode.ActiveWorldPosition}"); yield break; }
            bool pressed = FishPress("DiveCollect");
            yield return .4f;
            Expect(pressed && it.Taken, $"{what} taken (+{data.money - cash}), near={s.NearItem?.Key} distance {(s.Centre - p).magnitude:0.0}");
        }

        /// <summary>-botMode beach: people, places and walking room of the five beaches, by day and by night.</summary>
        private static IEnumerator Play_beach()
        {
            yield return FishBoot();
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            foreach (BeachLife.Beach b in BeachLife.Beaches)
            {
                _context = "beach " + b.Id;
                Vector3 c = b.Centre;
                Mode.FootController.TeleportTo(b.On(0f, -15f) + Vector3.up * .4f, b.ToSea(0f));
                yield return 5f;
                var guests = Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude).Where(h => h.name.StartsWith("BeachGuest_")).ToArray();
                Expect(guests.Length >= 7, $"{guests.Length} guests: {string.Join(" ", guests.GroupBy(g => g.name.Substring(11)).Select(g => g.Key + "x" + g.Count()))}");
                foreach (ProceduralHumanoid g in guests.Where(g => g.name.EndsWith("Swimmer")))
                {
                    Vector3 p = g.transform.position;
                    if (IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) < 5f) Note($"BUG: swimmer on the sand at {p:0.0}");
                }
                ProceduralHumanoid kid = guests.FirstOrDefault(g => g.name.EndsWith("Child"));
                if (kid != null) Note("child: " + string.Join(" ", new[] { "_kneelWeight", "_kneelBlend", "_grounded", "isSitting", "_isLyingDown", "_isSwimming", "_prayerStage", "_knockdownTimer" }.Select(f => f + "=" + typeof(ProceduralHumanoid).GetField(f, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(kid))) + $" enabled {kid.enabled} at {(kid.transform.position - Mode.ActiveWorldPosition).magnitude:0} m");
                // Whatever of the island's own buildings and roads reaches into the beach.
                var strange = new System.Collections.Generic.HashSet<string>();
                for (float u = -32f; u <= 32f; u += 4f)
                    for (float v = -26f; v <= -7f; v += 4f)
                    {
                        Vector3 p = b.On(u, v);
                        foreach (Collider k in Physics.OverlapBox(p + Vector3.up * 1.2f, new Vector3(1.6f, .8f, 1.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                            if (!k.transform.IsChildOf(b.Root.transform.parent) && !k.GetComponentInParent<ProceduralHumanoid>() && !k.GetComponentInParent<CharacterController>()) strange.Add(k.transform.root.name + "/" + k.name);
                        if (NpcSmartNavigation.IsOnVehicleRoadway(p, out _, out _, 0f)) strange.Add("ROAD");
                    }
                Expect(strange.Count == 0, "nothing else stands on the sand " + string.Join(", ", strange.Take(8)));
                Vector3 o = SeaWrecks.Outward(b.Angle), t = new Vector3(-o.z, 0f, o.x);
                FishShot($"Beach_{b.Id}", c - o * 27f - t * 26f + Vector3.up * 9f, c + o * 6f + t * 2f, 1500, 860);
                if (b == BeachLife.Beaches[0] || b == BeachLife.Beaches[2])
                {
                    FishShot($"Beach_{b.Id}_sun", b.On(-16f, -5f) + Vector3.up * 1.9f, b.On(-6f, -11f) + Vector3.up * .4f, 1300, 760);
                    FishShot($"Beach_{b.Id}_child", b.On(-9.5f, -5.5f) + Vector3.up * 1.3f, b.On(-7.4f, -8.5f) + Vector3.up * .5f, 1000, 700);
                    FishShot($"Beach_{b.Id}_swim", b.On(-3f, 5f) + Vector3.up * 2.2f, b.On(3f, 15f), 1300, 760);
                    FishShot($"Beach_{b.Id}_back", c + o * 34f + t * 10f + Vector3.up * 6f, c - o * 4f, 1500, 860);
                }
            }
            _context = "beach use";
            BeachLife.Beach a = BeachLife.Beaches[4];
            SaveManager.Instance.AddMoney(100);
            foreach (string id in new[] { "beach_bar", "beach_rest" })
            {
                InteractableTrigger k = FindTrigger(id);
                if (k == null) { Note("BUG: no " + id); continue; }
                Vector3 to = k.transform.position; to.y = .3f;
                Vector3 o = SeaWrecks.Outward(a.Angle);
                Mode.FootController.TeleportTo(to + o * 1.2f, Quaternion.LookRotation(-o));
                Mode.RefreshInteractablesCache();
                yield return 1.2f;
                Expect(Mode.NearestInteractable == k, $"{id} is offered (now {Mode.NearestInteractable?.InteractableId ?? "nothing"})");
                int cash = SaveManager.Instance.Data.money;
                Hub.TriggerTouchInteract();
                yield return 3f;
                if (id == "beach_rest") FishShot("Beach_rest", Mode.ActiveWorldPosition + o * 3f + Vector3.up * 1.8f, Mode.ActiveWorldPosition, 1000, 700);
                yield return 5f;
                Note($"{id}: money {SaveManager.Instance.Data.money - cash}, player at {Mode.ActiveWorldPosition - a.On(0f, -11f):0.0} from the loungers, modal {Mode.IsModalLocked}");
            }
            DayNightCycle.Instance?.SetTimeOfDay(22f);
            yield return 3f;
            Note($"night: {Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude).Count(h => h.name.StartsWith("BeachGuest_"))} guests");
            foreach (string root in new[] { "OurWorld_SeaTraffic", "OurWorld_BeachLife", "OurWorld_SeaWrecks" })
                Note($"{root}: " + string.Join(" ", GameObject.Find(root).GetComponentsInChildren<Collider>(true).GroupBy(k => k.name).Select(g => g.Key + "x" + g.Count())));
        }
    }
}
#endif
