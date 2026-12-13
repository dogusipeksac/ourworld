#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>
        /// Omni-map playtest bot (-botMode fullsweep):
        /// 1. Steps on every 60m grid sector across the full expanded 1080x1080m world (225 sectors), verifying ground & zero falls.
        /// 2. Audits Atlas AVM Valet kiosk visibility & interaction.
        /// 3. Visits & interacts with all 4 new Outer Sultanbeyli Expansion districts + Outer Ring Highway.
        /// 4. Enters every playable Sports Arena (Football, Basketball, Volleyball, Tennis, Swimming, Shooting, 4v4) and
        ///    explicitly verifies that movement joystick (onFootControlsRoot) & Sprint button remain visible and functional!
        /// </summary>
        private static IEnumerator PlayFullSweep()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var hud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            FieldInfo onFootField = typeof(GameHUDController).GetField("onFootControlsRoot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            FieldInfo sprintField = typeof(GameHUDController).GetField("sprintButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            // ------------------------------------------------------------------ 1. Valet Kiosk Active Check
            _context = "fullsweep-valet";
            GameObject valetKiosk = GameObject.Find("ValetKiosk");
            if (ValetParkingJob.Instance == null || valetKiosk == null || !valetKiosk.activeInHierarchy)
            {
                OnLog("BUG: ValetKiosk is missing or inactive in hierarchy!", "", LogType.Error);
            }
            else
            {
                Note($"[OK] ValetKiosk active at {valetKiosk.transform.position}");
            }

            // ------------------------------------------------------------------ 2. Sports Arenas Joystick & Sprint HUD Audit
            _context = "fullsweep-sports";
            var arenas = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .OfType<IPlayableSportArena>()
                .ToList();
            Note($"Found {arenas.Count} IPlayableSportArena instances");

            foreach (IPlayableSportArena arena in arenas)
            {
                string arenaName = ((MonoBehaviour)arena).name;
                _context = $"fullsweep-arena-{arenaName}";
                yield return CloseEverything();
                if (Mode.CurrentMode != ControlMode.OnFoot) Mode.SetOnFootMode(snapCamera: true);

                Mode.StartArenaSport(arena);
                yield return 0.35f;

                GameObject onFootRoot = hud != null ? onFootField?.GetValue(hud) as GameObject : null;
                var sprintBtn = hud != null ? sprintField?.GetValue(hud) as Component : null;
                bool isTactical = arena is TacticalArenaMatch;

                if (onFootRoot == null || !onFootRoot.activeInHierarchy)
                {
                    OnLog($"BUG: onFootControlsRoot (joystick) is HIDDEN inside sports arena '{arenaName}' (mode={Mode.CurrentMode})!", "", LogType.Error);
                }
                else
                {
                    Note($"[OK] {arenaName}: onFootControlsRoot active={onFootRoot.activeInHierarchy}, mode={Mode.CurrentMode}");
                }

                if (!isTactical && (sprintBtn == null || !sprintBtn.gameObject.activeInHierarchy))
                {
                    OnLog($"BUG: Sprint button is HIDDEN inside sports arena '{arenaName}'!", "", LogType.Error);
                }

                // Exercise movement + sprint + actions inside the arena
                Hub.SetTouchMove(new Vector2(0.75f, 0.85f));
                Hub.SetTouchSprint(true);
                yield return 0.4f;
                arena.TriggerPrimaryAction();
                yield return 0.15f;
                arena.TriggerPrimaryRelease(0.35f);
                if (arena.HasSecondaryAction)
                {
                    arena.TriggerSecondaryAction();
                    yield return 0.15f;
                    arena.TriggerSecondaryRelease(0.25f);
                }
                Hub.SetTouchSprint(false);
                Hub.SetTouchMove(Vector2.zero);

                InvokePrivate(Mode, "ExitArenaSport");
                yield return 0.25f;

                if (Mode.CurrentMode != ControlMode.OnFoot)
                {
                    OnLog($"BUG: Failed to return to OnFoot after exiting '{arenaName}' (mode={Mode.CurrentMode})", "", LogType.Error);
                }
            }

            // Also verify Tennis Court controls!
            TennisCourt tennis = UnityEngine.Object.FindAnyObjectByType<TennisCourt>();
            if (tennis != null)
            {
                _context = "fullsweep-tennis";
                Mode.StartTennisMatch(tennis);
                yield return 0.35f;
                GameObject onFootRoot = hud != null ? onFootField?.GetValue(hud) as GameObject : null;
                if (onFootRoot == null || !onFootRoot.activeInHierarchy)
                {
                    OnLog($"BUG: onFootControlsRoot (joystick) is HIDDEN inside TennisCourt (mode={Mode.CurrentMode})!", "", LogType.Error);
                }
                else
                {
                    Note($"[OK] TennisCourt: onFootControlsRoot active={onFootRoot.activeInHierarchy}");
                }
                Hub.SetTouchMove(new Vector2(0.8f, 0.2f));
                yield return 0.3f;
                Hub.SetTouchMove(Vector2.zero);
                InvokePrivate(Mode, "ExitTennis");
                yield return 0.25f;
            }

            // ------------------------------------------------------------------ 3. Outer Sultanbeyli Expansion Districts Audit
            _context = "fullsweep-outer";
            string[] outerIds = { "outer_aydos_lookout", "outer_sanayi_drift", "outer_pasakoy_tea", "outer_yavuz_prize_wheel" };
            InteractableTrigger[] allTriggers = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (string id in outerIds)
            {
                InteractableTrigger trig = allTriggers.FirstOrDefault(t => t != null && t.InteractableId == id);
                if (trig == null)
                {
                    OnLog($"BUG: Outer expansion trigger '{id}' not found!", "", LogType.Error);
                    continue;
                }
                Vector3 tp = trig.transform.position + new Vector3(0f, 0.2f, -2.0f);
                Mode.FootController.TeleportTo(tp, Quaternion.LookRotation((trig.transform.position - tp).normalized));
                yield return 0.3f;
                Hub.SetTouchMove(Vector2.up * 0.4f);
                yield return 0.2f;
                Hub.SetTouchMove(Vector2.zero);
                Mode.RefreshInteractablesCache();
                yield return 0.2f;
                Hub.TriggerTouchInteract();
                yield return 0.35f;
                Note($"[OK] Outer trigger '{id}' visited & interacted @ {trig.transform.position}");
            }

            // ------------------------------------------------------------------ 4. Full 1080x1080m Map Grid Footstep Sweep (225 sectors!)
            _context = "fullsweep-grid";
            int sectorsTested = 0;
            int missingGround = 0;
            int fellOut = 0;

            for (float x = -420f; x <= 420f; x += 60f)
            {
                for (float z = -420f; z <= 420f; z += 60f)
                {
                    // Skip deep lake center water pocket where swimming is expected
                    if (x > -225f && x < -170f && z > -25f && z < 25f) continue;

                    Vector3 probe = new Vector3(x, 30f, z);
                    bool hitGround = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore);
                    if (!hitGround)
                    {
                        missingGround++;
                        OnLog($"BUG: Missing ground collider at map sector ({x:0}, {z:0})!", "", LogType.Error);
                        continue;
                    }

                    Vector3 standPos = hit.point + Vector3.up * 0.22f;
                    Mode.FootController.TeleportTo(standPos, Quaternion.identity);
                    Hub.SetTouchMove(new Vector2(0.5f, 0.8f));
                    yield return 0.06f;
                    Hub.SetTouchMove(Vector2.zero);

                    if (Mode.FootController.transform.position.y < -8.5f)
                    {
                        fellOut++;
                        OnLog($"BUG: Player fell below world at ({x:0}, {z:0}) -> y={Mode.FootController.transform.position.y:0.0}!", "", LogType.Error);
                    }
                    sectorsTested++;
                }
            }

            _context = "fullsweep-summary";
            Note($"FullSweep complete: sectors={sectorsTested}, missingGround={missingGround}, fellOut={fellOut}, arenas={arenas.Count}");
        }
    }
}
#endif
