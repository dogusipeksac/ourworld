#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Fishing;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static readonly string[] _omniForbiddenButtonWords =
        {
            "buy", "purchase", "iap", "store", "rewarded", "watchad", "ad_", "_ad",
            "cloud", "backup", "restore", "upload", "sync", "satın", "satin", "reklam", "bulut"
        };

        private sealed class OmniUseSnapshot
        {
            public ControlMode Mode;
            public bool ModalLocked;
            public string ModalLocks;
            public bool MainMenuOpen;
            public bool PhoneOpen;
            public int Money;
            public int BankBalance;
            public bool CartHasItems;
            public string CartSummary;
            public int BackpackCount;
            public int FarmProduceCount;
            public int FishCount;
            public string HeldPropName;
            public float Health;
            public float Hunger;
            public float Energy;
            public float Hour;
            public string ActiveMissionId;
            public int MissionStep;
            public JobType ActiveJob;
            public string JobHudText;
            public OpenWorldDispatchJobs.Kind DispatchJob;
            public bool StreetGigOpen;
            public bool Boating;
            public string FishingState;
            public bool Praying;
            public bool ActionBusy;
            public bool PettingCat;
            public Vector3 PlayerPos;
            public bool InsideInterior;
            public bool MovementEnabled;
            public double TriggerSubtreeHash;
            public int StatusCount;
            public string LastStatus;
            public bool DialoguePlaying;
            public int SpeechBubbles;
            public int ActiveButtons;
            public float VehicleFuel;
        }

        // ------------------------------------------------------------------ main use runner
        private static IEnumerator OmniRunUse()
        {
            _context = "omni_use_init";
            yield return EnsureOnFoot();
            yield return CloseEverything();
            OmniSafeCloseExternalPanels();
            PoliceWantedSystem.Instance?.ClearWantedQuietly();
            DayNightCycle.Instance?.SetTimeOfDay(12.0f);

            Mode.RefreshInteractablesCache();

            // Discover all InteractableTriggers (including inactive ones in culled districts).
            InteractableTrigger[] initial = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            string onlyKey = _omniOnlyTarget != null && !string.IsNullOrEmpty(_omniOnlyTarget.triggerKey)
                ? _omniOnlyTarget.triggerKey
                : _omniOnlyRaw;
            bool hasOnly = !string.IsNullOrEmpty(onlyKey);

            // Build unique list keyed by InteractableId + quantized world position, grouped by 100 m tiles.
            var candidates = new Dictionary<string, InteractableTrigger>(StringComparer.Ordinal);
            for (int i = 0; i < initial.Length; i++)
            {
                InteractableTrigger t = initial[i];
                if (t == null) continue;
                Vector3 p = t.transform.position;
                if (float.IsNaN(p.x + p.y + p.z)) continue;
                string key = OmniMakeTriggerKey(t);

                if (hasOnly)
                {
                    bool matched = string.Equals(key, onlyKey, StringComparison.OrdinalIgnoreCase)
                                || (!string.IsNullOrEmpty(t.InteractableId) && string.Equals(t.InteractableId, onlyKey, StringComparison.OrdinalIgnoreCase))
                                || (_omniOnlyTarget != null && Vector3.Distance(p, new Vector3(_omniOnlyTarget.x, _omniOnlyTarget.y, _omniOnlyTarget.z)) < 3.5f);
                    if (!matched) continue;
                }
                else
                {
                    if (!_omniBox.Contains(p.x, p.z)) continue;
                    if (!OmniInSelectedHalfWorld(p.x, p.z)) continue;
                }

                if (!candidates.ContainsKey(key))
                    candidates[key] = t;
            }

            // Register all candidates in coverage dictionary upfront so skipped/timeout counts are exact.
            foreach (var kv in candidates)
            {
                if (_omniUseRecords.ContainsKey(kv.Key)) continue;
                InteractableTrigger t = kv.Value;
                Vector3 p = t.transform.position;
                _omniUseRecords[kv.Key] = new OmniUseRecord
                {
                    key = kv.Key,
                    kind = t.Kind.ToString(),
                    id = t.InteractableId ?? string.Empty,
                    x = p.x,
                    y = p.y,
                    z = p.z,
                    status = "unvisited",
                    detail = string.Empty
                };
            }

            // Sort spatially by 100 m tile so culled districts wake up once per tile.
            var ordered = candidates
                .OrderBy(kv => OmniTileCoords(kv.Value.transform.position.x, kv.Value.transform.position.z).tz)
                .ThenBy(kv => OmniTileCoords(kv.Value.transform.position.x, kv.Value.transform.position.z).tx)
                .ThenBy(kv => kv.Value.transform.position.x)
                .ThenBy(kv => kv.Value.transform.position.z)
                .ToList();

            Note($"omni use starting: triggers={ordered.Count} half={OmniHalfTag()} box='{_omniBoxRaw}' resume={_omniResume} only='{onlyKey}'");

            string lastTileKey = string.Empty;
            int testedInSession = 0;

            for (int i = 0; i < ordered.Count; i++)
            {
                if (OmniTimeUp())
                {
                    Note($"omni use stopping cleanly for deadline at {i}/{ordered.Count}");
                    yield break;
                }

                string key = ordered[i].Key;
                InteractableTrigger trig = ordered[i].Value;
                if (_omniResume && !hasOnly && _omniDoneUseKeys.Contains(key)) continue;

                OmniUseRecord rec = _omniUseRecords[key];
                if (trig == null)
                {
                    rec.status = "skipped";
                    rec.detail = "destroyed_before_visit";
                    _omniDoneUseKeys.Add(key);
                    continue;
                }

                Vector3 tp = trig.transform.position;
                _context = $"use [{i + 1}/{ordered.Count}] {trig.Kind} '{trig.InteractableId}' @ ({tp.x:F1},{tp.y:F1},{tp.z:F1})";

                // Guard: never engage IAP / ad / cloud triggers.
                if (OmniIsForbiddenMonetizationTrigger(trig))
                {
                    rec.status = "skipped";
                    rec.detail = "excluded_monetization_or_cloud";
                    _omniDoneUseKeys.Add(key);
                    continue;
                }

                // Wake up tile if we entered a new 100 m tile or are far away.
                var (tx, tz) = OmniTileCoords(tp.x, tp.z);
                string tileKey = $"{tx},{tz}";
                bool farJump = Vector3.Distance(Mode.ActiveWorldPosition, tp) > 35f || tileKey != lastTileKey;
                if (farJump)
                {
                    yield return OmniUseCleanState();
                    Vector3 approachStart = OmniFindTriggerApproachPoint(trig, 4.2f);
                    Mode.FootController.TeleportTo(approachStart, Quaternion.identity);
                    OmniRecordTeleport(tileKey != lastTileKey ? "use_tile_wake" : "use_far_approach");
                    lastTileKey = tileKey;

                    yield return 1.0f;
                    if (UniversalColliderCoverage.Instance != null)
                    {
                        UniversalColliderCoverage.Instance.SweepNow();
                        yield return 0.05f;
                    }
                    Physics.SyncTransforms();
                    Mode.RefreshInteractablesCache();
                }

                if (trig == null || !trig.gameObject.activeInHierarchy || !trig.enabled)
                {
                    rec.status = "skipped";
                    rec.detail = trig == null ? "destroyed" : (!trig.gameObject.activeInHierarchy ? "inactive_in_hierarchy" : "component_disabled");
                    _omniDoneUseKeys.Add(key);
                    OmniMaybeFlushProgress();
                    continue;
                }

                // Reset clean gameplay state before testing this trigger.
                yield return OmniUseCleanState();
                OmniPreparePlayerStatsForUse();

                // 1. Walk up to the trigger (real joystick walk from nearby approach point).
                bool promptAcquired = false;
                yield return OmniWalkAndAcquirePrompt(trig, ok => promptAcquired = ok);

                if (OmniTimeUp()) yield break;

                if (!promptAcquired)
                {
                    InteractableTrigger winner = Mode.NearestInteractable;
                    string winnerDesc = winner != null
                        ? $"{winner.Kind}:'{winner.InteractableId}' (d={Vector3.Distance(Mode.ActiveWorldPosition, winner.transform.position):F2}m)"
                        : "none";
                    Vector3 eyeFrom = Mode.ActiveWorldPosition + Vector3.up * 1.15f;
                    Vector3 probeTo = trig.transform.position + Vector3.up * (trig.Kind == InteractableKind.ShopItem ? 0.15f : 0.85f);
                    string los = Physics.Linecast(eyeFrom, probeTo, out RaycastHit lh, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        ? $"LOS blocked by '{OmniGetHierarchyPath(lh.transform)}'"
                        : "LOS clear";

                    OmniRecordFinding(
                        severity: "P1",
                        type: "use_no_prompt",
                        part: "use",
                        objectName: $"{trig.Kind}_{trig.InteractableId}",
                        pos: tp,
                        expected: $"Approaching {trig.Kind} '{trig.InteractableId}' within {trig.InteractionRadius:F1} m selects it as Mode.NearestInteractable.",
                        actual: $"NearestInteractable={winnerDesc}; playerDist={Vector3.Distance(Mode.ActiveWorldPosition, tp):F2} m; {los}.",
                        captureShot: true,
                        triggerKey: key);

                    rec.status = "no_prompt";
                    rec.detail = $"nearest={winnerDesc}; {los}";
                    _omniDoneUseKeys.Add(key);
                    OmniMaybeFlushProgress();
                    continue;
                }

                // 2. Verify Mode's nearest target and prompt text (localized + HUD label).
                OmniVerifyPromptText(trig, key, tp);

                // 3. Capture comprehensive BEFORE snapshot.
                OmniUseSnapshot before = OmniTakeUseSnapshot(trig);

                // 4. Press TriggerTouchInteract and observe changes over 1.6 s (catching transient state too).
                Hub.TriggerTouchInteract();
                string diffSummary = string.Empty;
                yield return OmniPollUseDiff(trig, before, 1.6f, d => diffSummary = d);

                // Two-step prompts (e.g. ATM confirm or toggle) get a second press before declaring dead.
                if (string.IsNullOrEmpty(diffSummary) && !OmniTimeUp() && trig != null && trig.isActiveAndEnabled)
                {
                    OmniSafeCloseExternalPanels();
                    if (!Mode.IsModalLocked && Mode.NearestInteractable == trig)
                    {
                        Hub.TriggerTouchInteract();
                        yield return OmniPollUseDiff(trig, before, 1.2f, d => diffSummary = d);
                    }
                }

                bool isDead = string.IsNullOrEmpty(diffSummary);
                if (isDead)
                {
                    OmniRecordFinding(
                        severity: "P1",
                        type: "use_dead_interaction",
                        part: "use",
                        objectName: $"{trig.Kind}_{trig.InteractableId}",
                        pos: tp,
                        expected: $"TriggerTouchInteract on {trig.Kind} '{trig.InteractableId}' changes game state, UI, world object, or emits a status/dialogue response.",
                        actual: $"Zero measurable state diff after interacting with '{trig.InteractableId}' ({trig.Kind}, prompt='{trig.GetLocalizedPrompt()}').",
                        captureShot: true,
                        triggerKey: key);
                }

                // 5. CloseEverything (safely avoiding purchase/ad/cloud buttons) & verify player can walk freely.
                bool canWalkAfter = false;
                string stuckDetail = string.Empty;
                yield return OmniVerifyCloseAndWalkable(trig, key, (ok, detail) => { canWalkAfter = ok; stuckDetail = detail; });

                if (!canWalkAfter)
                {
                    rec.status = "stuck_after";
                    rec.detail = stuckDetail;
                }
                else if (isDead)
                {
                    rec.status = "dead";
                    rec.detail = "no_state_diff";
                }
                else
                {
                    rec.status = "passed";
                    rec.detail = diffSummary;
                }

                _omniDoneUseKeys.Add(key);
                testedInSession++;
                if (testedInSession % 20 == 0)
                    Note($"omni use progress: {i + 1}/{ordered.Count}, findings={_omniFindings.Count}");

                OmniMaybeFlushProgress();
            }

            Note($"omni use finished: total={_omniUseRecords.Count}, passed={_omniUseRecords.Values.Count(r => r.status == "passed")}, dead={_omniUseRecords.Values.Count(r => r.status == "dead")}, noPrompt={_omniUseRecords.Values.Count(r => r.status == "no_prompt")}, stuck={_omniUseRecords.Values.Count(r => r.status == "stuck_after")}");
        }

        // ------------------------------------------------------------------ trigger identity & safety
        private static string OmniMakeTriggerKey(InteractableTrigger t)
        {
            Vector3 p = t.transform.position;
            return $"{t.Kind}|{t.InteractableId ?? ""}|{Mathf.RoundToInt(p.x)}_{Mathf.RoundToInt(p.y)}_{Mathf.RoundToInt(p.z)}";
        }

        private static bool OmniIsForbiddenMonetizationTrigger(InteractableTrigger t)
        {
            if (t == null) return false;
            string hay = ((t.InteractableId ?? "") + " " + t.name + " " + (t.PromptLocalizationKey ?? "")).ToLowerInvariant();
            for (int i = 0; i < _omniForbiddenButtonWords.Length; i++)
            {
                string w = _omniForbiddenButtonWords[i];
                // Allow normal in-game shops/stores (ShopItem/ShopCounter/FarmMarket), only block real-money IAP/ad/cloud.
                if (w == "store" || w == "buy" || w == "purchase" || w == "satın" || w == "satin")
                {
                    if (hay.Contains("iap") || hay.Contains("premium_store") || hay.Contains("real_money") || hay.Contains("rewarded"))
                        return true;
                    continue;
                }
                if (hay.Contains(w)) return true;
            }
            return false;
        }

        private static void OmniPreparePlayerStatsForUse()
        {
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.money = 500;
                SaveManager.Instance.Data.hasVehicleKeys = true;
            }
            if (PlayerNeedsController.Instance != null)
            {
                PlayerNeedsController.Instance.SetHealth(95f);
                PlayerNeedsController.Instance.SetHunger(70f);
                PlayerNeedsController.Instance.SetEnergy(70f);
            }
            PoliceWantedSystem.Instance?.ClearWantedQuietly();
        }

        private static bool OmniIsPettingCat()
        {
            PropertyInfo p = typeof(StreetCatController).GetProperty("ActivePet", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return p != null && p.GetValue(null) != null;
        }

        private static void OmniCancelCatPet()
        {
            MethodInfo m = typeof(StreetCatController).GetMethod("CancelActivePet", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(null, null);
        }

        private static IEnumerator OmniUseCleanState()
        {
            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);
            OmniSafeCloseExternalPanels();

            if (OmniIsPettingCat()) OmniCancelCatPet();
            CarryableProp.DropHeldPropIfAny();
            PlayerShoppingCart.ClearAndRevertOnTeleport();

            if (JobManager.Instance != null && JobManager.Instance.HasActiveJob)
            {
                JobManager.Instance.CancelActiveJob(silent: true);
            }
            if (MissionManager.Instance != null && MissionManager.Instance.ActiveMission != null)
            {
                MissionManager.Instance.CancelActiveMission(notifyToast: false);
            }

            yield return CloseEverything();
            OmniSafeCloseExternalPanels();

            if (Mode.CurrentMode != ControlMode.OnFoot)
            {
                Mode.SetOnFootMode(true);
                yield return 0.25f;
            }
            if (Equals(Priv(Mode.FootController, "_movementEnabled"), false))
            {
                Mode.FootController.SetMovementEnabled(true);
            }
        }

        // ------------------------------------------------------------------ approach & prompt check
        private static Vector3 OmniFindTriggerApproachPoint(InteractableTrigger trig, float desiredDist)
        {
            Vector3 tp = trig.transform.position;
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            float r = cc != null ? Mathf.Max(0.24f, cc.radius) : 0.30f;
            float h = cc != null ? Mathf.Max(1.4f, cc.height) : 1.80f;
            float step = cc != null ? Mathf.Max(0.25f, cc.stepOffset) : 0.40f;

            Vector3[] dirs =
            {
                trig.transform.forward, -trig.transform.forward,
                trig.transform.right, -trig.transform.right,
                (trig.transform.forward + trig.transform.right).normalized,
                (trig.transform.forward - trig.transform.right).normalized,
                (-trig.transform.forward + trig.transform.right).normalized,
                (-trig.transform.forward - trig.transform.right).normalized
            };

            foreach (float dist in new[] { desiredDist, Mathf.Max(1.1f, desiredDist * 0.55f), 1.3f })
            {
                for (int i = 0; i < dirs.Length; i++)
                {
                    Vector3 d = dirs[i]; d.y = 0f;
                    if (d.sqrMagnitude < 0.001f) d = Vector3.forward;
                    d.Normalize();
                    Vector3 probe = tp + d * dist;
                    // Raycast from below any upper-story floor slab (e.g. Floor2_Slab at +3.3m above a ground-floor sink at +0.89m).
                    if (!OmniRaycastStaticGround(new Vector3(probe.x, tp.y + 1.15f, probe.z), 3.4f, out RaycastHit g)) continue;
                    if (g.point.y > tp.y + 0.45f || g.point.y < tp.y - 1.85f) continue;
                    if (!OmniIsCapsuleFreeStatic(g.point, r, h, step)) continue;
                    return g.point + Vector3.up * 0.08f;
                }
            }
            return Ground(tp + Vector3.forward * Mathf.Min(desiredDist, 2.0f));
        }

        private static IEnumerator OmniWalkAndAcquirePrompt(InteractableTrigger trig, Action<bool> onResult)
        {
            Vector3 tp = trig.transform.position;
            float standRadius = Mathf.Clamp(trig.InteractionRadius * 0.55f, 0.9f, 2.0f);

            // If moderately far (> 18 m or different floor), move to an approach point 4 m out, then walk in.
            float initDist = Vector3.Distance(Mode.ActiveWorldPosition, tp);
            if (initDist > 18f || Mathf.Abs(Mode.ActiveWorldPosition.y - tp.y) > 2.8f)
            {
                Vector3 approach = OmniFindTriggerApproachPoint(trig, 3.8f);
                Vector3 lookDir = tp - approach; lookDir.y = 0f;
                Quaternion rot = lookDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookDir.normalized) : Quaternion.identity;
                Mode.FootController.TeleportTo(approach, rot);
                OmniRecordTeleport("use_approach");
                yield return 0.25f;
            }

            // Walk in using camera-relative joystick (tracks moving NPC triggers dynamically).
            yield return OmniWalkJoystickToward(() => trig != null ? trig.transform.position : tp, standRadius, 4.5f);
            Mode.RefreshInteractablesCache();
            yield return 0.35f;

            if (Mode.NearestInteractable == trig)
            {
                onResult(true);
                yield break;
            }

            // Try walking / approaching from 4 cardinal sides around the trigger.
            Vector3[] sides = { trig.transform.forward, -trig.transform.forward, trig.transform.right, -trig.transform.right };
            for (int s = 0; s < sides.Length && !OmniTimeUp(); s++)
            {
                if (trig == null || !trig.isActiveAndEnabled) break;
                Vector3 d = sides[s]; d.y = 0f;
                if (d.sqrMagnitude < 0.001f) d = Vector3.forward;
                d.Normalize();

                Vector3 sideGoal = tp + d * standRadius;
                if (OmniRaycastStaticGround(new Vector3(sideGoal.x, tp.y + 1.15f, sideGoal.z), 3.4f, out RaycastHit g)
                    && g.point.y <= tp.y + 0.45f && g.point.y >= tp.y - 1.85f)
                    sideGoal = g.point + Vector3.up * 0.08f;

                // Walk from current side to this side; if blocked, place at sideGoal.
                Vector3 goalCopy = sideGoal;
                yield return OmniWalkJoystickToward(() => goalCopy, 0.7f, 2.2f);
                Vector3 face = tp - Mode.ActiveWorldPosition; face.y = 0f;
                if (face.sqrMagnitude > 0.01f) Mode.FootController.transform.rotation = Quaternion.LookRotation(face.normalized);
                yield return 0.35f;
                if (Mode.NearestInteractable == trig) { onResult(true); yield break; }

                // One fallback placement on this side if a counter/fence prevented walking around
                Vector3 nearSpot = sideGoal;
                if ((Mode.ActiveWorldPosition - sideGoal).sqrMagnitude > 1.5f * 1.5f)
                {
                    Mode.FootController.TeleportTo(nearSpot, Quaternion.LookRotation(-d));
                    OmniRecordTeleport("use_side_retry");
                    yield return 0.35f;
                    if (Mode.NearestInteractable == trig) { onResult(true); yield break; }
                }
            }

            onResult(Mode.NearestInteractable == trig);
        }

        private static IEnumerator OmniWalkJoystickToward(Func<Vector3> getTarget, float stopDist, float maxSeconds)
        {
            float elapsed = 0f;
            float prevTime = Time.time;
            while (elapsed < maxSeconds && !OmniTimeUp())
            {
                yield return OmniNextFrame();
                float dt = Mathf.Clamp(Time.time - prevTime, 0.001f, 0.25f);
                prevTime = Time.time;
                elapsed += dt;

                if (Mode == null || Mode.CurrentMode != ControlMode.OnFoot || Mode.IsModalLocked) break;
                Vector3 target = getTarget();
                Vector3 to = target - Mode.ActiveWorldPosition;
                to.y = 0f;
                if (to.magnitude <= stopDist) break;

                Camera cam = Camera.main;
                Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 d = to.normalized;
                Vector2 stick = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, fwd));
                if (stick.sqrMagnitude > 1f) stick.Normalize();
                Hub.SetTouchMove(stick);
                Hub.SetTouchSprint(to.magnitude > 3.0f);
            }
            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);
        }

        private static void OmniVerifyPromptText(InteractableTrigger trig, string key, Vector3 tp)
        {
            string expected = (trig.GetLocalizedPrompt() ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(expected) || OmniLooksLikeRawKey(expected))
            {
                OmniRecordFinding(
                    severity: "P2",
                    type: "use_bad_prompt",
                    part: "use",
                    objectName: $"{trig.Kind}_{trig.InteractableId}",
                    pos: tp,
                    expected: "Trigger provides a readable, localized prompt string.",
                    actual: $"GetLocalizedPrompt() returned '{expected}' (key='{trig.PromptLocalizationKey}').",
                    captureShot: true,
                    triggerKey: key);
                return;
            }

            if (_omniHud == null) _omniHud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            if (_omniHud == null) return;

            var btn = Priv(_omniHud, "interactButton") as UnityEngine.UI.Button;
            var lbl = Priv(_omniHud, "interactButtonLabel") as UnityEngine.UI.Text;

            bool btnVisible = btn != null && btn.gameObject.activeInHierarchy;
            string hudText = lbl != null ? (lbl.text ?? string.Empty).Trim() : string.Empty;

            if (!btnVisible || string.IsNullOrEmpty(hudText) || OmniLooksLikeRawKey(hudText))
            {
                OmniRecordFinding(
                    severity: "P2",
                    type: "use_hud_prompt_missing",
                    part: "use",
                    objectName: $"{trig.Kind}_{trig.InteractableId}",
                    pos: tp,
                    expected: $"HUD interact pill visible with prompt '{expected}'.",
                    actual: $"HUD interactButton active={btnVisible}, label='{hudText}' (expected='{expected}').",
                    captureShot: true,
                    triggerKey: key);
            }
        }

        private static bool OmniLooksLikeRawKey(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            if (text.Contains(' ')) return false;
            return text.StartsWith("ui.", StringComparison.Ordinal)
                || text.StartsWith("job.", StringComparison.Ordinal)
                || text.StartsWith("interact.", StringComparison.Ordinal)
                || text.StartsWith("mission.", StringComparison.Ordinal)
                || text.StartsWith("dlg.", StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------ state snapshot & diff
        private static OmniUseSnapshot OmniTakeUseSnapshot(InteractableTrigger trig)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            MissionManager mm = MissionManager.Instance;
            JobManager jm = JobManager.Instance;
            SedanVehicleController car = Mode.CurrentVehicle != null ? Mode.CurrentVehicle : Mode.PlayerSedan;

            int backpackCount = 0;
            if (d?.backpackItems != null)
                for (int i = 0; i < d.backpackItems.Count; i++)
                    if (d.backpackItems[i] != null) backpackCount += d.backpackItems[i].count;

            int bubbles = 0;
            GameObject bubGo = GameObject.Find("OurWorld_NpcSpeechBubbles");
            if (bubGo != null) bubbles = bubGo.GetComponentsInChildren<Canvas>(false).Length;

            int activeBtns = 0;
            UnityEngine.UI.Button[] btns = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < btns.Length; i++) if (btns[i] != null && btns[i].isActiveAndEnabled) activeBtns++;

            return new OmniUseSnapshot
            {
                Mode = Mode.CurrentMode,
                ModalLocked = Mode.IsModalLocked,
                ModalLocks = DescribeModal(),
                MainMenuOpen = MainMenuController.IsMenuActive,
                PhoneOpen = PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen,
                Money = d != null ? d.money : 0,
                BankBalance = d != null ? d.bankBalance : 0,
                CartHasItems = PlayerShoppingCart.HasActiveItems,
                CartSummary = PlayerShoppingCart.ActiveSummary ?? string.Empty,
                BackpackCount = backpackCount,
                FarmProduceCount = FarmEconomyManager.GetTotalProduceCount(),
                FishCount = d != null ? d.invFishCount : 0,
                HeldPropName = CarryableProp.CurrentlyHeld != null ? CarryableProp.CurrentlyHeld.name : string.Empty,
                Health = needs != null ? needs.Health : 0f,
                Hunger = needs != null ? needs.Hunger : 0f,
                Energy = needs != null ? needs.Energy : 0f,
                Hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 0f,
                ActiveMissionId = mm != null && mm.ActiveMission != null ? mm.ActiveMission.missionId : string.Empty,
                MissionStep = mm != null ? mm.CurrentStepNumber : -1,
                ActiveJob = jm != null ? jm.ActiveJob : JobType.None,
                JobHudText = jm != null ? (jm.CurrentJobHudText ?? string.Empty) : string.Empty,
                DispatchJob = OpenWorldDispatchJobs.Instance != null ? OpenWorldDispatchJobs.Instance.Active : OpenWorldDispatchJobs.Kind.None,
                StreetGigOpen = StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen,
                Boating = LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating,
                FishingState = FishingSession.Instance != null ? FishingSession.Instance.State.ToString() : string.Empty,
                Praying = MosquePrayerInteractable.IsPlayerPraying,
                ActionBusy = PlayerActionAnimator.IsBusyOn(Mode),
                PettingCat = OmniIsPettingCat(),
                PlayerPos = Mode.ActiveWorldPosition,
                InsideInterior = InteriorZone.IsPlayerInsideAny,
                MovementEnabled = !Equals(Priv(Mode.FootController, "_movementEnabled"), false),
                TriggerSubtreeHash = OmniHashTriggerSubtree(trig),
                StatusCount = _omniStatusMessages.Count,
                LastStatus = _omniStatusMessages.Count > 0 ? _omniStatusMessages[_omniStatusMessages.Count - 1] : string.Empty,
                DialoguePlaying = (mm != null && mm.IsDialoguePlaying) || Mode.IsDialogueActive,
                SpeechBubbles = bubbles,
                ActiveButtons = activeBtns,
                VehicleFuel = car != null ? car.Fuel : 0f
            };
        }

        private static double OmniHashTriggerSubtree(InteractableTrigger trig)
        {
            if (trig == null) return -99999.0;
            Transform root = trig.transform;
            if (root.parent != null && root.parent.childCount <= 36) root = root.parent;

            double h = trig.enabled ? 1.0 : 0.0;
            h += trig.gameObject.activeInHierarchy ? 2.0 : 0.0;
            int n = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (++n > 64) break;
                double w = 1.0 + n * 0.13;
                h += w * (t.localPosition.x * 1.7 + t.localPosition.y * 2.3 + t.localPosition.z * 3.1
                        + t.localRotation.x * 5.0 + t.localRotation.y * 7.0 + t.localRotation.z * 11.0
                        + t.localScale.x * 0.9 + t.localScale.y * 1.1
                        + (t.gameObject.activeSelf ? 13.0 : 0.0));
            }
            return h;
        }

        private static List<string> OmniDiffSnapshots(OmniUseSnapshot a, OmniUseSnapshot b)
        {
            var diffs = new List<string>();
            if (a.Mode != b.Mode) diffs.Add($"mode:{a.Mode}->{b.Mode}");
            if (a.ModalLocked != b.ModalLocked || a.ModalLocks != b.ModalLocks) diffs.Add($"modal:{b.ModalLocked}[{b.ModalLocks.Trim()}]");
            if (a.MainMenuOpen != b.MainMenuOpen) diffs.Add($"menu:{b.MainMenuOpen}");
            if (a.PhoneOpen != b.PhoneOpen) diffs.Add($"phone:{b.PhoneOpen}");
            if (a.Money != b.Money) diffs.Add($"money:{a.Money}->{b.Money}");
            if (a.BankBalance != b.BankBalance) diffs.Add($"bank:{a.BankBalance}->{b.BankBalance}");
            if (a.CartHasItems != b.CartHasItems || a.CartSummary != b.CartSummary) diffs.Add($"cart:'{b.CartSummary}'");
            if (a.BackpackCount != b.BackpackCount) diffs.Add($"backpack:{a.BackpackCount}->{b.BackpackCount}");
            if (a.FarmProduceCount != b.FarmProduceCount) diffs.Add($"produce:{a.FarmProduceCount}->{b.FarmProduceCount}");
            if (a.FishCount != b.FishCount) diffs.Add($"fish:{a.FishCount}->{b.FishCount}");
            if (a.HeldPropName != b.HeldPropName) diffs.Add($"held:'{b.HeldPropName}'");
            if (Mathf.Abs(a.Health - b.Health) > 0.4f) diffs.Add($"hp:{a.Health:F0}->{b.Health:F0}");
            if (Mathf.Abs(a.Hunger - b.Hunger) > 0.4f) diffs.Add($"hunger:{a.Hunger:F0}->{b.Hunger:F0}");
            if (Mathf.Abs(a.Energy - b.Energy) > 0.4f) diffs.Add($"energy:{a.Energy:F0}->{b.Energy:F0}");
            if (Mathf.Abs(Mathf.DeltaAngle(a.Hour * 15f, b.Hour * 15f)) > 5f) diffs.Add($"hour:{a.Hour:F1}->{b.Hour:F1}");
            if (a.ActiveMissionId != b.ActiveMissionId || a.MissionStep != b.MissionStep) diffs.Add($"mission:{b.ActiveMissionId}#{b.MissionStep}");
            if (a.ActiveJob != b.ActiveJob || a.JobHudText != b.JobHudText) diffs.Add($"job:{b.ActiveJob}");
            if (a.DispatchJob != b.DispatchJob) diffs.Add($"dispatch:{b.DispatchJob}");
            if (a.StreetGigOpen != b.StreetGigOpen) diffs.Add($"gig:{b.StreetGigOpen}");
            if (a.Boating != b.Boating) diffs.Add($"boating:{b.Boating}");
            if (a.FishingState != b.FishingState) diffs.Add($"fishing:{b.FishingState}");
            if (a.Praying != b.Praying) diffs.Add($"praying:{b.Praying}");
            if (a.ActionBusy != b.ActionBusy) diffs.Add($"action:{b.ActionBusy}");
            if (a.PettingCat != b.PettingCat) diffs.Add($"petCat:{b.PettingCat}");
            if (Vector3.Distance(a.PlayerPos, b.PlayerPos) > 1.2f) diffs.Add($"pos:{Vector3.Distance(a.PlayerPos, b.PlayerPos):F1}m");
            if (a.InsideInterior != b.InsideInterior) diffs.Add($"inside:{b.InsideInterior}");
            if (a.MovementEnabled != b.MovementEnabled) diffs.Add($"moveEnabled:{b.MovementEnabled}");
            if (Math.Abs(a.TriggerSubtreeHash - b.TriggerSubtreeHash) > 0.02) diffs.Add("trigger_subtree_changed");
            if (a.StatusCount != b.StatusCount) diffs.Add($"status:'{b.LastStatus}'");
            if (a.DialoguePlaying != b.DialoguePlaying) diffs.Add($"dialogue:{b.DialoguePlaying}");
            if (a.SpeechBubbles != b.SpeechBubbles) diffs.Add($"speechBubble:{a.SpeechBubbles}->{b.SpeechBubbles}");
            if (a.ActiveButtons != b.ActiveButtons) diffs.Add($"uiButtons:{a.ActiveButtons}->{b.ActiveButtons}");
            if (Mathf.Abs(a.VehicleFuel - b.VehicleFuel) > 0.01f) diffs.Add($"fuel:{a.VehicleFuel:F2}->{b.VehicleFuel:F2}");
            return diffs;
        }

        private static IEnumerator OmniPollUseDiff(InteractableTrigger trig, OmniUseSnapshot before, float duration, Action<string> onSummary)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            float elapsed = 0f;
            while (elapsed < duration && !OmniTimeUp())
            {
                yield return 0.20f;
                elapsed += 0.20f;
                OmniUseSnapshot snap = OmniTakeUseSnapshot(trig);
                List<string> diffs = OmniDiffSnapshots(before, snap);
                for (int i = 0; i < diffs.Count; i++) seen.Add(diffs[i]);
            }
            onSummary(string.Join(", ", seen.Take(10)));
        }

        // ------------------------------------------------------------------ close & post-walk verification
        private static IEnumerator OmniVerifyCloseAndWalkable(InteractableTrigger trig, string key, Action<bool, string> onDone)
        {
            OmniSafeCloseExternalPanels();
            yield return CloseEverything();
            OmniSafeCloseExternalPanels();
            CarryableProp.DropHeldPropIfAny();
            if (OmniIsPettingCat()) OmniCancelCatPet();
            yield return 0.35f;

            // Wait briefly if a short action animation (e.g. inspect/pet/wave) is still finishing.
            float waitAnim = 0f;
            while (waitAnim < 3.5f && (PlayerActionAnimator.IsBusyOn(Mode) || Equals(Priv(Mode.FootController, "_movementEnabled"), false)))
            {
                yield return 0.25f;
                waitAnim += 0.25f;
            }

            bool modeOk = Mode.CurrentMode == ControlMode.OnFoot;
            bool modalOk = !Mode.IsModalLocked && !MainMenuController.IsMenuActive;
            bool moveFlagOk = !Equals(Priv(Mode.FootController, "_movementEnabled"), false);

            // Real joystick walkability test (try up to 3 directions so facing a counter doesn't give a false negative).
            float bestMoved = 0f;
            if (modeOk && modalOk && moveFlagOk)
            {
                Vector2[] testSticks = { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(1f, 0f) };
                for (int d = 0; d < testSticks.Length && bestMoved < 0.25f && !OmniTimeUp(); d++)
                {
                    Vector3 p0 = Mode.ActiveWorldPosition;
                    float t = 0f;
                    float prev = Time.time;
                    while (t < 0.45f)
                    {
                        Hub.SetTouchMove(testSticks[d]);
                        yield return OmniNextFrame();
                        t += Mathf.Clamp(Time.time - prev, 0.001f, 0.2f);
                        prev = Time.time;
                    }
                    Hub.SetTouchMove(Vector2.zero);
                    float moved = Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(Mode.ActiveWorldPosition.x, Mode.ActiveWorldPosition.z));
                    if (moved > bestMoved) bestMoved = moved;
                }
            }

            if (modeOk && modalOk && moveFlagOk && bestMoved >= 0.25f)
            {
                onDone(true, string.Empty);
                yield break;
            }

            string diag = $"mode={Mode.CurrentMode} modal={Mode.IsModalLocked}[{DescribeModal().Trim()}] moveFlag={moveFlagOk} walked={bestMoved:F2}m | {PlayerDiag(Mode.ActiveWorldPosition)}";
            Vector3 p = trig != null ? trig.transform.position : Mode.ActiveWorldPosition;
            OmniRecordFinding(
                severity: "P0",
                type: "use_stuck_after_close",
                part: "use",
                objectName: trig != null ? $"{trig.Kind}_{trig.InteractableId}" : "Player",
                pos: p,
                expected: "After CloseEverything(), player is OnFoot, unlocked, and able to walk >= 0.25 m.",
                actual: diag,
                captureShot: true,
                triggerKey: key);

            // Hard-recover so the rest of the run can continue cleanly.
            foreach (object owner in Mode.ActiveModalLocks.ToList()) Mode.SetModalLock(owner, false);
            Mode.SetDialogueActive(false);
            if (Mode.CurrentMode != ControlMode.OnFoot) Mode.SetOnFootMode(true);
            Mode.FootController.SetMovementEnabled(true);
            yield return 0.25f;

            onDone(false, diag);
        }

        // ------------------------------------------------------------------ use coverage outputs
        private static void OmniWriteUseCoverageTsv(string path)
        {
            var sb = new StringBuilder(_omniUseRecords.Count * 64 + 64);
            sb.AppendLine("key\tkind\tid\tx\ty\tz\tstatus\tdetail");
            foreach (OmniUseRecord r in _omniUseRecords.Values.OrderBy(r => r.kind).ThenBy(r => r.id))
            {
                sb.Append(r.key).Append('\t')
                  .Append(r.kind).Append('\t')
                  .Append(r.id).Append('\t')
                  .Append(r.x.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.y.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.z.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.status).Append('\t')
                  .Append((r.detail ?? string.Empty).Replace('\t', ' ').Replace('\n', ' ')).AppendLine();
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void OmniWriteUseCoveragePng(string path)
        {
            int cols = Mathf.CeilToInt((OurWorldCartographicMap.WorldMaxX - OurWorldCartographicMap.WorldMinX) / OmniCellSize);
            int rows = Mathf.CeilToInt((OurWorldCartographicMap.WorldMaxZ - OurWorldCartographicMap.WorldMinZ) / OmniCellSize);
            const int Scale = 2;
            int w = cols * Scale;
            int h = rows * Scale;

            var pixels = new Color32[w * h];
            Color32 bg = new Color32(24, 27, 32, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            Color32 colPass = new Color32(46, 204, 113, 255);
            Color32 colFail = new Color32(231, 76, 60, 255);
            Color32 colNoPrompt = new Color32(230, 126, 34, 255);
            Color32 colSkip = new Color32(127, 140, 141, 255);

            foreach (OmniUseRecord r in _omniUseRecords.Values)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt((r.x - OurWorldCartographicMap.WorldMinX) / OmniCellSize) * Scale, 0, w - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt((r.z - OurWorldCartographicMap.WorldMinZ) / OmniCellSize) * Scale, 0, h - 1);
                Color32 col = r.status == "passed" ? colPass
                            : (r.status == "dead" || r.status == "stuck_after") ? colFail
                            : r.status == "no_prompt" ? colNoPrompt
                            : colSkip;

                for (int dy = -1; dy <= 1; dy++)
                {
                    int yy = py + dy;
                    if (yy < 0 || yy >= h) continue;
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = px + dx;
                        if (xx < 0 || xx >= w) continue;
                        pixels[yy * w + xx] = col;
                    }
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
#endif
