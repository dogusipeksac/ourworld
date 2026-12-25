#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Fishing;
using OurWorld.Input;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static void DiveLook(float yaw, float pitch) => Object.FindAnyObjectByType<ThirdPersonCameraRig>().SetAimAngles(yaw, pitch);

        private static void DiveTo(float x, float y, float z, float yaw = 90f)
        {
            Mode.FootController.TeleportTo(new Vector3(x, y - DiveSystem.BodyCentre, z), Quaternion.Euler(0f, yaw, 0f));
            DiveLook(yaw, 8f);
        }

        private static IEnumerator EnterDive(float x, float z)
        {
            DiveSystem s = DiveSystem.Instance;
            Mode.FootController.TeleportTo(new Vector3(x, IslandDesertedOceanBuilder.OceanSurfaceY - 1.1f, z), Quaternion.Euler(0f, 90f, 0f));
            yield return FishUntil(() => s.AtSurface, 4f);
            s.SetAir01(1f);
            s.RequestDive();
            yield return FishUntil(() => s.IsDiving, 2f);
            yield return 1.3f;
        }

        /// <summary>-botMode divelife: close-ups of every kind of game fish, the reef animals and the surface from below.</summary>
        private static IEnumerator Play_divelife()
        {
            yield return FishBoot();
            _context = "dive life";
            DiveSystem s = DiveSystem.Instance;
            SaveManager.Instance.Data.scubaTankLevel = 4; SaveManager.Instance.Data.harpoonLevel = 4;
            DayNightCycle.Instance.SetTimeOfDay(12.5f);
            foreach (Vector2 at in new[] { new Vector2(626f, 6f), new Vector2(655f, -20f), new Vector2(690f, -6f) })
            {
                yield return EnterDive(at.x, at.y);
                Vector3 start = s.Centre;
                DiveLook(90f, 32f); Hub.SetTouchMove(Vector2.up); yield return 3f; Hub.SetTouchMove(Vector2.zero);
                Expect((s.Centre - start).magnitude < 14f, $"free swim moves at swimming speed ({(s.Centre - start).magnitude:0.0} m in 3 s)");
            }
            DiveTo(660f, -5f, 0f); yield return 1.5f;
            DiveLook(90f, -66f); yield return 1f; FishShot("DiveL_up");
            FishShot("DiveL_window", s.Centre + new Vector3(0f, -1f, 0f), s.Centre + new Vector3(1f, 5f, .5f));
            var seen = new System.Collections.Generic.HashSet<int>();
            int file = 0;
            for (float t = 0; t < 24f && file < 8; t += .5f)
            {
                s.SetAir01(1f);
                DiveFish f = s.Life.Fish.FirstOrDefault(x => !seen.Contains(x.Spec.Index));
                if (f != null)
                {
                    seen.Add(f.Spec.Index);
                    float d = Mathf.Max(.6f, f.LengthCm * .013f);
                    FishShot($"DiveL_fish{file++}", f.Pos + (f.Tr.right + f.Tr.forward * .35f + Vector3.up * .25f).normalized * d, f.Pos);
                    Note($"fish{file - 1}: {f.Spec.NameTr} {f.Kg:0.0} kg {f.LengthCm:0} cm at depth {s.SurfaceY - f.Pos.y:0.0}, undersized {f.Undersized}");
                }
                else if ((int)(t * 2) % 8 == 7) DiveTo(640f + t * 5f, DiveReef.FloorAt(640f + t * 5f, -30f + t * 3f) + 3f, -30f + t * 3f);
                yield return .5f;
            }
            Expect(seen.Count >= 4, $"{seen.Count} kinds of fish around the reef");
            Note($"legal size: {s.Life.Fish.Count(x => !x.Undersized)} of {s.Life.Fish.Count}");
            foreach (string name in new[] { "Turtle", "Jellyfish", "Shoal", "Reef_Clownfish", "Reef_BlueTang", "Reef_Butterflyfish", "Reef_Parrotfish", "Reef_Pufferfish", "Reef_Seahorse", "Reef_Stingray", "Reef_Manta", "Reef_Sunfish" })
            {
                Transform a = s.Life.transform.Find("DiveLife/" + name);
                Expect(a != null && a.gameObject.activeSelf, name + " swims at the reef");
                float d = name == "Shoal" || name == "Reef_Manta" || name == "Reef_Sunfish" ? 6f : 2f;
                if (a != null) { DiveTo(a.position.x + d, Mathf.Max(a.position.y, DiveReef.FloorAt(a.position.x + d, a.position.z) + 1f), a.position.z, -90f); yield return .4f; FishShot("DiveL_" + name, a.position + new Vector3(-d * .7f, d * .45f, d * .7f), a.position); }
            }
            DiveTo(DiveReef.WreckAt.x + 16f, DiveReef.FloorAt(DiveReef.WreckAt.x + 16f, DiveReef.WreckAt.z) + 6f, DiveReef.WreckAt.z, -90f); yield return 1.5f;
            {   // every modelled animal in turn over the reef
                Vector3 at = s.Centre + new Vector3(0f, 2f, 0f); Material skin = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.name == "MarineVisitor").sharedMaterial;
                foreach (string kind in new[] { "Dolphin", "Shark", "Whale", "Octopus", "Lobster", "Swordfish", "Garfish", "RedBream", "Barracuda", "Mahi", "Turbot", "Scorpionfish", "Moray", "Lionfish", "Parrotfish", "Clownfish", "BlueTang", "Butterflyfish", "Pufferfish", "Seahorse", "Stingray", "Manta", "Sunfish" })
                {
                    var g = new GameObject("BotVisitor", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = Resources.Load<GameObject>("MarineLife/" + kind).GetComponentInChildren<MeshFilter>().sharedMesh; g.GetComponent<MeshRenderer>().sharedMaterial = skin;
                    float size = kind == "Whale" ? 8f : kind == "Octopus" || kind == "Lobster" ? 1.2f : 3f; g.transform.position = at; g.transform.localScale = Vector3.one * size; yield return .2f;
                    FishShot("DiveL_" + kind, at + new Vector3(size * .9f, size * .12f, size * .5f), at); Object.Destroy(g); yield return .2f;
                }
            }
            FishShot("DiveL_wreck", new Vector3(DiveReef.WreckAt.x + 13f, DiveReef.FloorAt(DiveReef.WreckAt.x + 13f, DiveReef.WreckAt.z - 9f) + 4f, DiveReef.WreckAt.z - 9f), new Vector3(DiveReef.WreckAt.x, DiveReef.FloorAt(DiveReef.WreckAt.x, DiveReef.WreckAt.z) + 1f, DiveReef.WreckAt.z));
            Mode.FootController.TeleportTo(DiveReef.PierEntry, Quaternion.identity); yield return 1.5f;
            foreach (Vector4 k in DiveReef.SeaStacks) { FishShot("DiveL_stack", new Vector3(k.x - 45f, 6f, k.z - 30f), new Vector3(k.x, 5f, k.z)); break; }
            yield return EnterDive(-196f, 6f); yield return 1.5f;
            Expect(s.IsDiving && !s.Salt, "lake dive holds");
            Note("dive life finished");
        }

        /// <summary>-botMode divelake: a dive in the park lake has to hold wherever it starts.</summary>
        private static IEnumerator Play_divelake()
        {
            yield return FishBoot();
            _context = "dive lake";
            DiveSystem s = DiveSystem.Instance;
            SaveManager.Instance.Data.scubaTankLevel = 4;
            Mode.FootController.TeleportTo(DiveReef.PierEntry, Quaternion.identity); yield return 1.5f;
            var spots = new[] { new Vector2(-196f, 6f), new Vector2(-200f, 12f), new Vector2(-190f, -8f), new Vector2(-204f, 0f), new Vector2(-196f, 6f) };
            for (int i = 0; i < spots.Length; i++)
            {
                yield return EnterDive(spots[i].x, spots[i].y);
                DiveLook(i * 70f, 0f); yield return 2.5f;
                Expect(s.IsDiving && !s.Salt, $"lake dive {i} holds at {spots[i]}: depth {s.Depth:0.0}, floor {s.FloorY:0.0}, body {Mode.FootController.transform.position}");
                if (i == 0) FishShot("DiveK_lake");
            }
            // Something solid drifting over the diver just as the dive starts must not throw it out of the water.
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube); block.transform.localScale = new Vector3(1.6f, 1f, 1.6f);
            Mode.FootController.TeleportTo(DiveReef.PierEntry, Quaternion.identity); yield return 1.5f;
            Mode.FootController.TeleportTo(new Vector3(-196f, -1.1f, 6f), Quaternion.identity);
            yield return FishUntil(() => s.AtSurface, 4f);
            s.RequestDive(); yield return FishUntil(() => s.IsDiving, 2f);
            block.transform.position = Mode.FootController.transform.position + new Vector3(.3f, .1f, .5f);
            yield return 2.5f;
            Expect(s.IsDiving, $"a solid thing on top of the diver does not end the dive: {Mode.FootController.transform.position}");
            Object.Destroy(block);
            Note("dive lake finished");
        }

        /// <summary>-botMode dive: enter the water, swim down the reef, hunt, collect, run out of air, climb back into the boat.</summary>
        private static IEnumerator Play_dive()
        {
            yield return FishBoot();
            _context = "dive";
            DiveSystem s = DiveSystem.Instance;
            SaveData data = SaveManager.Instance.Data;
            data.scubaTankLevel = 1; data.harpoonLevel = 1; data.diving = new DivingSave();
            if (DayNightCycle.Instance != null) DayNightCycle.Instance.SetTimeOfDay(12.5f);
            Hub.ClearAllTouchInputs();
            foreach (Vector4 v in DiveReef.SeaStacks) Note($"sea stack in site at {v}");

            // Surface: buttons and entry.
            Mode.FootController.TeleportTo(new Vector3(626f, IslandDesertedOceanBuilder.OceanSurfaceY - 1.1f, 6f), Quaternion.Euler(0f, 90f, 0f));
            DiveLook(90f, 14f);
            yield return FishUntil(() => s.AtSurface, 5f);
            Expect(s.AtSurface, "deep water offers a dive");
            yield return 1f;
            FishShot("Dive_surface");
            Expect(FishPress("DiveStart"), "dive button works");
            yield return FishUntil(() => s.IsDiving, 2f);
            yield return 1.6f;
            Expect(s.IsDiving && s.Depth > .9f, $"under water at {s.Depth:0.0} m");
            Expect(Camera.main.transform.position.y < s.SurfaceY - .2f, "camera is under water");
            FishShot("Dive_shallow");

            // Swim where you look, on touch input.
            float before = s.Depth; Vector3 start = s.Centre;
            DiveLook(90f, 32f);
            Hub.SetTouchMove(Vector2.up);
            yield return 4.5f;
            Expect(s.Depth > before + 1.5f, $"looking down swims down: {before:0.0} -> {s.Depth:0.0} m, moved {Vector3.Distance(start, s.Centre):0.0} m");
            FishShot("Dive_swim");
            Hub.SetTouchMove(Vector2.zero);
            float air = s.Air; yield return 2f;
            Expect(s.Air < air - .8f, $"air runs down {air:0.0} -> {s.Air:0.0} s");
            float d0 = s.Depth;
            Hub.SetTouchJumpHeld(true); yield return 2f; Hub.SetTouchJumpHeld(false);
            Expect(s.Depth < d0 - 1.2f, $"up button rises {d0:0.0} -> {s.Depth:0.0} m");
            Hub.SetTouchJumpHeld(true);
            yield return FishUntil(() => !s.IsDiving, 12f);
            Hub.SetTouchJumpHeld(false);
            Expect(!s.IsDiving, "rising to the top ends the dive");
            yield return 1.2f;
            Expect(Mode.FootController.IsSwimming && !Mode.FootController.IsUnderwater, "back at the surface, swimming");
            Expect(data.diving.dives == 1 && data.diving.deepestM > 2f, $"dive saved: {data.diving.deepestM:0.0} m");

            // Full kit: tour of the site.
            data.scubaTankLevel = 4; data.harpoonLevel = 3;
            yield return EnterDive(640f, -18f);
            Expect(s.HasTank, "tank level");
            (string shot, float x, float up, float z, float yaw, float pitch)[] tour =
            {
                ("Dive_garden", 632f, 1.6f, -16f, 100f, 14f), ("Dive_wall", 668f, 2.2f, 10f, 60f, 10f), ("Dive_wreck", 730f, 4f, 12f, 48f, 10f),
                ("Dive_plain", 760f, 2.5f, -20f, 125f, 0f), ("Dive_up", 640f, 1.5f, 0f, 90f, -55f)
            };
            foreach (var t in tour)
            {
                s.SetAir01(1f);
                float y = DiveReef.FloorAt(t.x, t.z) + t.up;
                DiveTo(t.x, y, t.z, t.yaw);
                yield return 1.2f;
                DiveLook(t.yaw, t.pitch);
                yield return 1.4f;
                FishShot(t.shot);
                Note($"{t.shot}: depth {s.Depth:0.0} m, floor {s.FloorY:0.0}, fish {s.Life.Fish.Count}, water {s.WaterTemp:0.0} C");
                Expect(s.IsDiving, t.shot + " still diving");
            }
            FishShot("Dive_body", s.Centre + new Vector3(1.9f, .5f, 2.2f), s.Centre);
            Hub.SetTouchMove(Vector2.up); DiveLook(90f, 0f);
            yield return 1.6f;
            FishShot("Dive_body_swim", s.Centre + new Vector3(.4f, .4f, 2.8f), s.Centre);
            Hub.SetTouchMove(Vector2.zero);

            // Cannot pass through the bottom.
            DiveTo(650f, DiveReef.FloorAt(650f, 0f) + 1.5f, 0f);
            yield return .4f;
            DiveLook(90f, 70f); Hub.SetTouchMove(Vector2.up); yield return 3f; Hub.SetTouchMove(Vector2.zero);
            Expect(s.Centre.y > DiveReef.FloorAt(s.Centre.x, s.Centre.z) - .3f, $"sea bed is solid ({s.Centre.y - DiveReef.FloorAt(s.Centre.x, s.Centre.z):0.00} m above)");

            // Hunting with the real gun: aim at a legal fish and fire through the attack input.
            _context = "dive hunt";
            data.fishingDay = -1;
            int caught = 0, shots = 0;
            for (int round = 0; round < 14 && caught < 2; round++)
            {
                s.SetAir01(1f);
                DiveFish fish = null;
                yield return FishUntil(() => (fish = s.Life.Fish.Where(f => !f.Undersized && f.Kg < 40f && !Physics.Linecast(f.Pos + Vector3.up * .3f, f.Pos + new Vector3(-4f, 1f, 0f))).OrderBy(f => (f.Pos - s.Centre).sqrMagnitude).FirstOrDefault()) != null, 6f);
                if (fish == null) continue;
                Vector3 stand = fish.Pos + new Vector3(-5.2f, .6f, 0f);
                stand.y = Mathf.Clamp(stand.y, DiveReef.FloorAt(stand.x, stand.z) + 1f, s.SurfaceY - 1f);
                DiveTo(stand.x, stand.y, stand.z);
                for (float t = 0; t < 3f && s.Harpoon.Target == null; t += .03f)
                {
                    Vector3 to = fish.Pos - Camera.main.transform.position;
                    DiveLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg);
                    yield return .03f;
                }
                if (s.Harpoon.Target == null)
                {
                    Transform eye = Camera.main.transform;
                    Vector3 way = fish.Pos - eye.position;
                    bool wall = Physics.Linecast(s.Centre, fish.Pos, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore);
                    Note($"no target: {fish.Spec.NameTr} listed {s.Life.Fish.Contains(fish)} range {Vector3.Distance(fish.Pos, s.Centre):0.0} off axis {Vector3.Angle(way, eye.forward):0.0} blocked by {(wall ? hit.collider.name : "nothing")} state {s.Harpoon.Now} loaded gun, diver at {(s.Centre - stand).magnitude:0.0} from the stand");
                    continue;
                }
                if (shots == 0) { yield return .15f; FishShot("Dive_aim"); }
                shots++;
                Hub.TriggerTouchAttack();
                yield return .12f;
                if (shots == 1) FishShot("Dive_shot");
                yield return FishUntil(() => s.Harpoon.Now != DiveHarpoon.State.Flying, 2f);
                DiveFish on = s.Harpoon.Hooked;
                if (on == null) { yield return FishUntil(() => s.Harpoon.Now == DiveHarpoon.State.Loaded, 4f); continue; }
                string was = on.Spec.NameTr;
                Note($"hit {on.Spec.NameTr} {on.Kg:0.0} kg, clean kill {on.Dead}");
                yield return .6f;
                if (caught == 0) FishShot("Dive_fight");
                int had = data.diving.speared;
                for (float t = 0; t < 40f && s.Harpoon.Hooked != null; t += .05f)
                {
                    s.SetAir01(1f);
                    Hub.SetTouchAttackHeld(!(s.Harpoon.Surging && s.Harpoon.Strain > .5f));
                    yield return .05f;
                }
                Hub.SetTouchAttackHeld(false);
                if (data.diving.speared > had) { caught++; Note($"landed {was}, cooler {FishingSimulationEconomy.GetCoolerFishCount()}"); } else Note($"lost or released {was}");
                yield return FishUntil(() => s.Harpoon.Now == DiveHarpoon.State.Loaded, 4f);
            }
            Expect(caught > 0, $"speared and landed {caught} fish with {shots} shots");

            // Finds.
            _context = "dive finds";
            foreach (DiveReef.ItemKind kind in new[] { DiveReef.ItemKind.Pearl, DiveReef.ItemKind.Amphora, DiveReef.ItemKind.Chest })
            {
                DiveReef.Item it = DiveReef.Instance.Items.FirstOrDefault(i => i.Kind == kind && !i.Taken);
                Vector3 at = it.Tr.position + new Vector3(-1.2f, 1.05f, 0f);
                DiveTo(at.x, at.y, at.z);
                DiveLook(90f, 40f);
                yield return 1f;
                FishShot("Dive_find_" + kind);
                int cash = data.money;
                Expect(FishPress("DiveCollect"), kind + " can be taken");
                yield return .3f;
                Expect(it.Taken && data.money > cash, $"{kind} pays {data.money - cash} TL");
            }

            Expect(data.diving.wreckFound, "wreck discovery recorded");
            // Night with a torch.
            _context = "dive night";
            DayNightCycle.Instance?.SetTimeOfDay(23f);
            s.SetAir01(1f);
            DiveTo(634f, DiveReef.FloorAt(634f, -14f) + 1.6f, -14f, 100f);
            if (!s.View.Torch) FishPress("DiveTorch");
            DiveLook(100f, 14f); yield return 1.6f;
            FishShot("Dive_night");
            DayNightCycle.Instance?.SetTimeOfDay(12.5f);
            yield return .5f;

            // Out of air.
            _context = "dive air";
            float hp = OurWorld.Player.PlayerNeedsController.Instance.Health;
            s.SetAir01(0f); yield return 3f;
            Expect(OurWorld.Player.PlayerNeedsController.Instance.Health < hp, $"no air hurts ({hp:0} -> {OurWorld.Player.PlayerNeedsController.Instance.Health:0})");
            s.SetAir01(1f);
            Hub.SetTouchJumpHeld(true); yield return FishUntil(() => !s.IsDiving, 20f); Hub.SetTouchJumpHeld(false);
            Expect(!s.IsDiving, "surfaced again");

            // From the boat.
            _context = "dive boat";
            FishingSkiff skiff = FishingSkiff.Instance;
            Mode.FootController.TeleportTo(DiveReef.PierEntry, Quaternion.identity); yield return 1f;
            Expect(skiff.Board(), "boarded the skiff");
            skiff.PlaceOffshore(120f); yield return 1f;
            FishShot("Dive_boat");
            Expect(FishPress("SkiffDive"), "boat has a dive button");
            yield return FishUntil(() => s.IsDiving, 4f);
            Expect(s.IsDiving && skiff.Anchored, "rolled off the boat into a dive");
            DiveLook(200f, 20f);
            yield return 2.5f;
            FishShot("Dive_fromboat");
            Hub.SetTouchJumpHeld(true); yield return FishUntil(() => !s.IsDiving, 10f); Hub.SetTouchJumpHeld(false);
            yield return 1f;
            Expect(FishPress("DiveClimbAboard") && skiff.Aboard, "climbed back aboard");
            yield return .5f; skiff.Return(); yield return 1f;
            Expect(!Mode.FootController.IsSwimming, "home on the pier");

            // Lake.
            _context = "dive lake";
            Mode.FootController.TeleportTo(new Vector3(-196f, -1f, 6f), Quaternion.identity);
            yield return FishUntil(() => s.AtSurface, 4f);
            s.RequestDive(); yield return 2f;
            Expect(s.IsDiving && !s.Salt, $"lake dive, floor {s.FloorY:0.0}");
            s.SetAir01(1f); yield return 2f;
            Note($"lake fish {s.Life.Fish.Count}: {string.Join(", ", s.Life.Fish.Select(f => f.Spec.NameTr).Distinct())}");
            FishShot("Dive_lake");
            Mode.FootController.TeleportTo(DiveReef.PierEntry, Quaternion.identity); yield return 1.5f;
            Expect(!s.IsDiving && Mathf.Abs(Mode.FootController.GetComponent<CharacterController>().height - 1.8f) < .5f, "teleport ends the dive and restores the body");
            Expect(s.Life.Fish.Count == 0, "dive fish are cleared");
            string json = JsonUtility.ToJson(data);
            Expect(JsonUtility.FromJson<SaveData>(json).diving.pearls == data.diving.pearls, "dive save round trip");
            Note("dive bot finished");
        }
    }
}
#endif
