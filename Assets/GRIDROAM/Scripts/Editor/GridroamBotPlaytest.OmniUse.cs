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
        private const int OmniUseDefaultMaxPerKind = 12;

        private struct OmniUseDistrictZone
        {
            public string Id;
            public float Cx;
            public float Cz;
            public float Radius;

            public OmniUseDistrictZone(string id, float cx, float cz, float radius)
            {
                Id = id;
                Cx = cx;
                Cz = cz;
                Radius = radius;
            }
        }

        private static readonly OmniUseDistrictZone[] OmniUseDistrictZones =
        {
            new OmniUseDistrictZone("hamidiye",        0f,    0f,   128f),
            new OmniUseDistrictZone("abdurrahmangazi", 180f,  195f,  64f),
            new OmniUseDistrictZone("mehmetakif",     -6f,    285f,  66f),
            new OmniUseDistrictZone("hasanpasa",      -185f,  195f,  64f),
            new OmniUseDistrictZone("battalgazi",     -185f, -185f,  64f),
            new OmniUseDistrictZone("mimarsinan",     -52f,  -282f,  64f),
            new OmniUseDistrictZone("turgutreis",      238f, -138f,  68f),
            new OmniUseDistrictZone("aydos_seyir",     376f,  362f,  80f),
            new OmniUseDistrictZone("sanayi_drift",   -384f,  384f,  86f),
            new OmniUseDistrictZone("pasakoy_marina", -386f, -380f,  84f),
            new OmniUseDistrictZone("yavuzselim_fuar", 384f, -376f,  82f),
            new OmniUseDistrictZone("ist_bridge",     -660f,    0f,  96f),
            new OmniUseDistrictZone("ist_uskudar",    -550f, -170f,  84f),
            new OmniUseDistrictZone("ist_kadikoy",    -530f,  210f,  84f),
            new OmniUseDistrictZone("ist_galata",     -855f,  195f,  92f),
            new OmniUseDistrictZone("ist_sultanahmet",-855f, -195f,  82f),
            new OmniUseDistrictZone("ist_moda",       -552f,  280f,  74f),
            new OmniUseDistrictZone("ist_besiktas",   -805f,  100f,  76f),
            new OmniUseDistrictZone("ist_kapalicarsi",-938f, -195f,  74f),
        };

        private sealed class OmniUseCandidate
        {
            public string Key;
            public InteractableTrigger Trigger;
            public InteractableKind Kind;
            public string District;
            public string StructKey;
            public Vector3 Pos;
            public bool IsOneOff;
            public int KindRank;
        }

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
            PoliceWantedSystem initialPolice = PoliceWantedSystem.Instance;
            bool policeWasEnabled = initialPolice != null && initialPolice.enabled;
            OmniSuppressPolice();

            try
            {
                yield return EnsureOnFoot();
                yield return CloseEverything();
                OmniSafeCloseExternalPanels();
                OmniSuppressPolice();
                DayNightCycle.Instance?.SetTimeOfDay(12.0f);

                Mode.RefreshInteractablesCache();

                // Discover all InteractableTriggers (including inactive ones in culled districts).
                InteractableTrigger[] initial = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);

                string onlyKey = _omniOnlyTarget != null && !string.IsNullOrEmpty(_omniOnlyTarget.triggerKey)
                    ? _omniOnlyTarget.triggerKey
                    : _omniOnlyRaw;
                bool hasOnly = !string.IsNullOrEmpty(onlyKey);
                int maxPerKind = Mathf.Max(1, OmniArgInt("-botUseMaxPerKind", OmniUseDefaultMaxPerKind));

                // Build unique map keyed by InteractableKind + InteractableId + quantized world position.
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

                // Select a diverse, deterministic plan (all one-offs + up to maxPerKind per kind across districts)
                // or restore the persisted plan when resuming with -botResume.
                List<KeyValuePair<string, InteractableTrigger>> ordered;
                HashSet<string> selectedKeys;
                int oneOffSelectedCount = 0;
                int distinctDistrictCount = 0;

                if (hasOnly)
                {
                    ordered = candidates
                        .OrderBy(kv => OmniTileCoords(kv.Value.transform.position.x, kv.Value.transform.position.z).tz)
                        .ThenBy(kv => OmniTileCoords(kv.Value.transform.position.x, kv.Value.transform.position.z).tx)
                        .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                        .ToList();
                    selectedKeys = new HashSet<string>(ordered.Select(kv => kv.Key), StringComparer.Ordinal);
                }
                else if (_omniResume && _omniPlannedUseKeys.Count > 0)
                {
                    ordered = new List<KeyValuePair<string, InteractableTrigger>>(_omniPlannedUseKeys.Count);
                    selectedKeys = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < _omniPlannedUseKeys.Count; i++)
                    {
                        string pk = _omniPlannedUseKeys[i];
                        if (string.IsNullOrEmpty(pk) || selectedKeys.Contains(pk)) continue;
                        if (candidates.TryGetValue(pk, out InteractableTrigger trig) && trig != null)
                        {
                            selectedKeys.Add(pk);
                            ordered.Add(new KeyValuePair<string, InteractableTrigger>(pk, trig));
                        }
                    }
                    distinctDistrictCount = ordered.Select(kv => OmniDistrictOf(kv.Value.transform.position)).Distinct(StringComparer.Ordinal).Count();
                }
                else
                {
                    List<OmniUseCandidate> plan = OmniSelectUseTargets(candidates, maxPerKind, out selectedKeys, out oneOffSelectedCount, out distinctDistrictCount);
                    ordered = plan.Select(c => new KeyValuePair<string, InteractableTrigger>(c.Key, c.Trigger)).ToList();
                    _omniPlannedUseKeys.Clear();
                    for (int i = 0; i < ordered.Count; i++) _omniPlannedUseKeys.Add(ordered[i].Key);
                }

                // Register ALL discovered triggers in coverage records so per-kind totals reflect the whole map.
                // Repeated triggers outside the sample are marked skipped (sampled_out) without overwriting resumed results.
                foreach (var kv in candidates)
                {
                    bool isSelected = selectedKeys.Contains(kv.Key);
                    if (_omniUseRecords.TryGetValue(kv.Key, out OmniUseRecord existing))
                    {
                        if (!isSelected && existing.status == "unvisited")
                        {
                            existing.status = "skipped";
                            existing.detail = "sampled_out:" + OmniStructureKey(kv.Value);
                        }
                        continue;
                    }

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
                        status = isSelected ? "unvisited" : "skipped",
                        detail = isSelected ? string.Empty : ("sampled_out:" + OmniStructureKey(t))
                    };
                }

                int alreadyDoneInPlan = ordered.Count(kv => _omniDoneUseKeys.Contains(kv.Key));
                Note($"omni use starting: discovered={candidates.Count} planned={ordered.Count} (oneOffs={oneOffSelectedCount}, maxPerKind={maxPerKind}, districts={distinctDistrictCount}, resumeDone={alreadyDoneInPlan}) half={OmniHalfTag()} box='{_omniBoxRaw}' resume={_omniResume} only='{onlyKey}' police=OFF");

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
                    string distName = OmniDistrictOf(tp);
                    _context = $"use [{i + 1}/{ordered.Count}] {trig.Kind} '{trig.InteractableId}' [{distName}] @ ({tp.x:F1},{tp.y:F1},{tp.z:F1})";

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

                    // Keep police off even if an interaction (e.g. forced door entry / loot / town car) raised crime heat.
                    OmniSuppressPolice();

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
            }
            finally
            {
                PoliceWantedSystem restorePolice = initialPolice != null ? initialPolice : PoliceWantedSystem.Instance;
                if (restorePolice != null)
                {
                    restorePolice.ClearWantedQuietly();
                    restorePolice.enabled = policeWasEnabled;
                }
                NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
                OmniLogUseCoverageTable();
            }
        }

        // ------------------------------------------------------------------ police, district & sampling helpers
        private static void OmniSuppressPolice()
        {
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            if (police != null)
            {
                police.ClearWantedQuietly();
                if (police.enabled) police.enabled = false;
            }
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
        }

        private static string OmniDistrictOf(Vector3 pos)
        {
            string bestId = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < OmniUseDistrictZones.Length; i++)
            {
                OmniUseDistrictZone z = OmniUseDistrictZones[i];
                float dx = pos.x - z.Cx;
                float dz = pos.z - z.Cz;
                float dSq = dx * dx + dz * dz;
                float maxR = z.Radius * 1.45f;
                if (dSq <= maxR * maxR && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestId = z.Id;
                }
            }
            if (bestId != null) return bestId;
            int sx = Mathf.FloorToInt(pos.x / 200f);
            int sz = Mathf.FloorToInt(pos.z / 200f);
            return $"sector_{sx}_{sz}";
        }

        private static string OmniTriggerComponentSignature(InteractableTrigger t)
        {
            if (t == null) return "none";
            var names = new List<string>(4);
            CollectOurWorldBehaviourNames(t.gameObject, names);
            if (names.Count == 0 && t.transform.parent != null && t.transform.parent.childCount <= 12)
                CollectOurWorldBehaviourNames(t.transform.parent.gameObject, names);
            if (names.Count == 0) return "none";
            names.Sort(StringComparer.Ordinal);
            return string.Join("+", names);
        }

        private static void CollectOurWorldBehaviourNames(GameObject go, List<string> dst)
        {
            MonoBehaviour[] mbs = go.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbs.Length; i++)
            {
                MonoBehaviour mb = mbs[i];
                if (mb == null || mb is InteractableTrigger) continue;
                Type tp = mb.GetType();
                string ns = tp.Namespace ?? string.Empty;
                if (!ns.StartsWith("OurWorld", StringComparison.Ordinal)) continue;
                string n = tp.Name;
                if (!dst.Contains(n)) dst.Add(n);
            }
        }

        private static string OmniStripTrailingIndex(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string s = raw.Trim().ToLowerInvariant();
            while (s.Length > 0)
            {
                int end = s.Length - 1;
                if (char.IsDigit(s[end]))
                {
                    while (end >= 0 && char.IsDigit(s[end])) end--;
                    if (end >= 0 && (s[end] == '_' || s[end] == '-')) end--;
                    s = end >= 0 ? s.Substring(0, end + 1) : string.Empty;
                    continue;
                }
                break;
            }
            return s;
        }

        private static string OmniNormalizeTriggerIdFamily(InteractableKind kind, string rawId)
        {
            string id = (rawId ?? string.Empty).Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(id)) return string.Empty;

            switch (kind)
            {
                case InteractableKind.Door:
                    if (id.StartsWith("city_door", StringComparison.Ordinal)) return "city_door";
                    if (id.StartsWith("house_door_", StringComparison.Ordinal)) return "house_door";
                    return OmniStripTrailingIndex(id);

                case InteractableKind.HouseLoot:
                    if (id.Contains("stash") || id.Contains("loot")) return "house_loot_stash";
                    return OmniStripTrailingIndex(id);

                case InteractableKind.HomeAppliance:
                {
                    int sep = id.IndexOf('_');
                    return sep > 0 ? id.Substring(0, sep) : OmniStripTrailingIndex(id);
                }

                case InteractableKind.ShopItem:
                    if (id.StartsWith("shopitem_", StringComparison.Ordinal)) return "shopitem";
                    return OmniStripTrailingIndex(id);

                case InteractableKind.Seat:
                    return "seat";

                case InteractableKind.TownVehicle:
                    return "town_vehicle";

                case InteractableKind.TownCitizen:
                    if (id.StartsWith("diverse_npc", StringComparison.Ordinal)) return "diverse_npc";
                    if (id.StartsWith("island_citizen", StringComparison.Ordinal)) return "island_citizen";
                    if (id.StartsWith("mall_npc", StringComparison.Ordinal)) return "mall_npc";
                    return "town_citizen";

                case InteractableKind.PaintableHouse:
                    return "paintable_house";

                case InteractableKind.StreetCat:
                    return "street_cat";

                case InteractableKind.FarmPlot:
                    return "farm_plot";

                case InteractableKind.CarryableProp:
                    if (id.StartsWith("prop_damacana", StringComparison.Ordinal)) return "prop_damacana";
                    if (id.StartsWith("prop_koni", StringComparison.Ordinal)) return "prop_koni";
                    if (id.StartsWith("prop_kasa", StringComparison.Ordinal)) return "prop_kasa";
                    return OmniStripTrailingIndex(id);

                case InteractableKind.InspectObject:
                    if (id.StartsWith("iett_stop", StringComparison.Ordinal)) return "iett_stop";
                    if (id.StartsWith("mailbox", StringComparison.Ordinal)) return "mailbox";
                    if (id.StartsWith("fountain", StringComparison.Ordinal) || id.StartsWith("dist_fountain", StringComparison.Ordinal)) return "fountain";
                    if (id.StartsWith("metro_", StringComparison.Ordinal)) return "metro";
                    if (id.StartsWith("kiosk_", StringComparison.Ordinal) || id.StartsWith("dist_kiosk", StringComparison.Ordinal)) return "kiosk";
                    if (id.StartsWith("wreck_", StringComparison.Ordinal) || id.StartsWith("sea_wreck", StringComparison.Ordinal)) return "sea_wreck";
                    return OmniStripTrailingIndex(id);

                default:
                    return OmniStripTrailingIndex(id);
            }
        }

        private static string OmniStructureKey(InteractableTrigger t)
        {
            if (t == null) return "null";
            string comp = OmniTriggerComponentSignature(t);
            string idFam = OmniNormalizeTriggerIdFamily(t.Kind, t.InteractableId);
            string prompt = (t.PromptLocalizationKey ?? string.Empty).Trim().ToLowerInvariant();
            return $"{t.Kind}|{comp}|{idFam}|{prompt}";
        }

        private static List<OmniUseCandidate> OmniSelectUseTargets(
            Dictionary<string, InteractableTrigger> candidates,
            int maxPerKind,
            out HashSet<string> selectedKeys,
            out int oneOffSelectedCount,
            out int distinctDistrictCount)
        {
            selectedKeys = new HashSet<string>(StringComparer.Ordinal);
            oneOffSelectedCount = 0;

            var byKind = new Dictionary<InteractableKind, List<OmniUseCandidate>>();
            foreach (var kv in candidates)
            {
                InteractableTrigger t = kv.Value;
                if (t == null || OmniIsForbiddenMonetizationTrigger(t)) continue;
                Vector3 p = t.transform.position;
                var cand = new OmniUseCandidate
                {
                    Key = kv.Key,
                    Trigger = t,
                    Kind = t.Kind,
                    District = OmniDistrictOf(p),
                    StructKey = OmniStructureKey(t),
                    Pos = p
                };
                if (!byKind.TryGetValue(t.Kind, out List<OmniUseCandidate> list))
                {
                    list = new List<OmniUseCandidate>();
                    byKind[t.Kind] = list;
                }
                list.Add(cand);
            }

            var selected = new List<OmniUseCandidate>(256);
            var districtsCovered = new HashSet<string>(StringComparer.Ordinal);

            foreach (InteractableKind kind in Enum.GetValues(typeof(InteractableKind)))
            {
                if (!byKind.TryGetValue(kind, out List<OmniUseCandidate> kindItems) || kindItems.Count == 0)
                    continue;

                var byStruct = new Dictionary<string, List<OmniUseCandidate>>(StringComparer.Ordinal);
                for (int i = 0; i < kindItems.Count; i++)
                {
                    OmniUseCandidate c = kindItems[i];
                    if (!byStruct.TryGetValue(c.StructKey, out List<OmniUseCandidate> sg))
                    {
                        sg = new List<OmniUseCandidate>();
                        byStruct[c.StructKey] = sg;
                    }
                    sg.Add(c);
                }

                var oneOffs = new List<OmniUseCandidate>();
                var repeated = new List<OmniUseCandidate>();
                int distinctRepeatedStructs = 0;

                foreach (var sg in byStruct.Values)
                {
                    if (sg.Count == 1)
                    {
                        sg[0].IsOneOff = true;
                        oneOffs.Add(sg[0]);
                    }
                    else
                    {
                        distinctRepeatedStructs++;
                        repeated.AddRange(sg);
                    }
                }

                oneOffs.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

                var kindPicked = new List<OmniUseCandidate>(Mathf.Max(oneOffs.Count, maxPerKind));
                // 1. Always include ALL one-off triggers ("tek seferlik olanların hepsi").
                for (int i = 0; i < oneOffs.Count; i++)
                {
                    kindPicked.Add(oneOffs[i]);
                    oneOffSelectedCount++;
                }

                // 2. Sample repeated same-kind+same-structure triggers across different districts
                //    (at most maxPerKind per kind, or 1 per distinct repeated structure if one-offs already fill maxPerKind).
                if (repeated.Count > 0)
                {
                    int repeatedBudget;
                    if (kindItems.Count <= maxPerKind)
                        repeatedBudget = repeated.Count;
                    else if (oneOffs.Count < maxPerKind)
                        repeatedBudget = maxPerKind - oneOffs.Count;
                    else
                        repeatedBudget = Mathf.Min(distinctRepeatedStructs, maxPerKind);

                    OmniPickDiverseSamples(repeated, kindPicked, repeatedBudget);
                }

                // Assign per-kind rank (0..N-1) so wave ordering guarantees 1st-of-every-kind coverage first.
                for (int i = 0; i < kindPicked.Count; i++)
                {
                    OmniUseCandidate c = kindPicked[i];
                    c.KindRank = i;
                    selected.Add(c);
                    selectedKeys.Add(c.Key);
                    districtsCovered.Add(c.District);
                }
            }

            distinctDistrictCount = districtsCovered.Count;

            // 3-wave coverage-first ordering with spatial 100 m tile clustering inside each wave:
            //   Wave 0: 1st representative of EVERY InteractableKind on the map.
            //   Wave 1: All remaining one-offs + samples #2..#4 per kind.
            //   Wave 2: Remaining district-diverse samples up to maxPerKind.
            return selected
                .OrderBy(c => c.KindRank == 0 ? 0 : ((c.IsOneOff || c.KindRank < 4) ? 1 : 2))
                .ThenBy(c => OmniTileCoords(c.Pos.x, c.Pos.z).tz)
                .ThenBy(c => OmniTileCoords(c.Pos.x, c.Pos.z).tx)
                .ThenBy(c => c.Pos.x)
                .ThenBy(c => c.Pos.z)
                .ThenBy(c => c.Key, StringComparer.Ordinal)
                .ToList();
        }

        private static void OmniPickDiverseSamples(
            List<OmniUseCandidate> pool,
            List<OmniUseCandidate> dst,
            int budget)
        {
            if (budget <= 0 || pool.Count == 0) return;

            var districtCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var structCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var pickedPositions = new List<Vector2>(dst.Count + budget);

            for (int i = 0; i < dst.Count; i++)
            {
                OmniUseCandidate existing = dst[i];
                districtCounts.TryGetValue(existing.District, out int dc);
                districtCounts[existing.District] = dc + 1;
                structCounts.TryGetValue(existing.StructKey, out int sc);
                structCounts[existing.StructKey] = sc + 1;
                pickedPositions.Add(new Vector2(existing.Pos.x, existing.Pos.z));
            }

            var used = new bool[pool.Count];
            int toPick = Mathf.Min(budget, pool.Count);

            for (int step = 0; step < toPick; step++)
            {
                int bestIdx = -1;
                bool bestEnabled = false;
                int bestDistCount = int.MaxValue;
                int bestStructCount = int.MaxValue;
                float bestMinSpreadSq = -1f;

                for (int i = 0; i < pool.Count; i++)
                {
                    if (used[i]) continue;
                    OmniUseCandidate c = pool[i];
                    bool enabledNow = c.Trigger != null && c.Trigger.enabled;
                    districtCounts.TryGetValue(c.District, out int dc);
                    structCounts.TryGetValue(c.StructKey, out int sc);

                    float minSpreadSq = float.MaxValue;
                    if (pickedPositions.Count == 0)
                    {
                        minSpreadSq = 0f;
                    }
                    else
                    {
                        Vector2 cp = new Vector2(c.Pos.x, c.Pos.z);
                        for (int p = 0; p < pickedPositions.Count; p++)
                        {
                            float dSq = (cp - pickedPositions[p]).sqrMagnitude;
                            if (dSq < minSpreadSq) minSpreadSq = dSq;
                        }
                    }

                    bool better = false;
                    if (bestIdx < 0) better = true;
                    else if (enabledNow != bestEnabled) better = enabledNow;
                    else if (dc != bestDistCount) better = dc < bestDistCount;
                    else if (sc != bestStructCount) better = sc < bestStructCount;
                    else if (Mathf.Abs(minSpreadSq - bestMinSpreadSq) > 1f) better = minSpreadSq > bestMinSpreadSq;
                    else better = string.CompareOrdinal(c.Key, pool[bestIdx].Key) < 0;

                    if (better)
                    {
                        bestIdx = i;
                        bestEnabled = enabledNow;
                        bestDistCount = dc;
                        bestStructCount = sc;
                        bestMinSpreadSq = minSpreadSq;
                    }
                }

                if (bestIdx < 0) break;
                used[bestIdx] = true;
                OmniUseCandidate pick = pool[bestIdx];
                dst.Add(pick);
                districtCounts[pick.District] = bestDistCount + 1;
                structCounts[pick.StructKey] = bestStructCount + 1;
                pickedPositions.Add(new Vector2(pick.Pos.x, pick.Pos.z));
            }
        }

        private static void OmniLogUseCoverageTable()
        {
            var sb = new StringBuilder(1024);
            int grandTotal = 0, grandAttempted = 0, grandPassed = 0, grandSampled = 0, grandRemaining = 0;
            var emptyKinds = new List<string>();

            sb.AppendLine($"omni use coverage table (tür: toplam/denenen/geçen) [deadline={_omniStoppedForDeadline}]:");
            foreach (InteractableKind k in Enum.GetValues(typeof(InteractableKind)))
            {
                string ks = k.ToString();
                int total = 0, passed = 0, attempted = 0, sampledOut = 0, remaining = 0;
                foreach (OmniUseRecord r in _omniUseRecords.Values)
                {
                    if (!string.Equals(r.kind, ks, StringComparison.Ordinal)) continue;
                    total++;
                    if (r.status == "passed") { passed++; attempted++; }
                    else if (r.status == "no_prompt" || r.status == "dead" || r.status == "stuck_after") attempted++;
                    else if (r.status == "unvisited") remaining++;
                    else if (r.status == "skipped" && r.detail != null && r.detail.StartsWith("sampled_out", StringComparison.Ordinal)) sampledOut++;
                }
                if (total == 0)
                {
                    emptyKinds.Add(ks);
                    continue;
                }
                int sampled = total - sampledOut;
                grandTotal += total;
                grandAttempted += attempted;
                grandPassed += passed;
                grandSampled += sampled;
                grandRemaining += remaining;
                sb.AppendLine($"  {ks}: {total}/{attempted}/{passed} (sampled={sampled}, remaining={remaining})");
            }
            sb.AppendLine($"  TOTAL: {grandTotal}/{grandAttempted}/{grandPassed} (sampled={grandSampled}, remaining={grandRemaining})");
            if (emptyKinds.Count > 0)
                sb.AppendLine("  empty_kinds: " + string.Join(", ", emptyKinds));

            Note(sb.ToString().TrimEnd());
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
            OmniSuppressPolice();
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
            OmniSuppressPolice();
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
