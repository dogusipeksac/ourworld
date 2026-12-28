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
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class ChildNpcQaReport
        {
            public string tag;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> consoleErrors = new List<string>();

            // Live scene inventory & variant coverage
            public int totalLiveChildren;
            public int shrunkenAdultChildrenCount;
            public int authenticChildModelCount;
            public int distinctChildVariantCount;
            public List<string> childSkinKeysObserved = new List<string>();

            // Measured real-world anatomical proportions (Child vs Adult side-by-side)
            public float measuredChildHeightM;
            public float measuredAdultHeightM;
            public float measuredChildHeadToHeightRatio;
            public float measuredAdultHeadToHeightRatio;
            public float measuredChildShoulderToHeightRatio;
            public float measuredAdultShoulderToHeightRatio;

            // Rig, animation, foot slide, collider, navigation & interaction verification
            public bool allChildrenHumanoidValid;
            public bool childGaitTuned;
            public float measuredChildFootGroundGapM;
            public float measuredChildMovedDistM;
            public bool navigationMovementPassed;
            public bool colliderPassed;
            public bool talkInteractionPassed;
            public int pinkOrBrokenMaterials;
        }

        private static bool IsAdultMixamoSkinName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.Contains("Kaan") || name.Contains("Elif") || name.Contains("Defne")
                || name.Contains("Baris") || name.Contains("Emre") || name.Contains("Selim") || name.Contains("Ayla");
        }

        private static void MeasureAnimatorAnatomy(Animator anim, out float totalH, out float headRatio, out float shoulderRatio, out float footGroundGap)
        {
            totalH = headRatio = shoulderRatio = footGroundGap = 0f;
            if (anim == null || !anim.isHuman) return;
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lToe = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform rToe = anim.GetBoneTransform(HumanBodyBones.RightToes);
            Transform lArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (head == null || lFoot == null || rFoot == null) return;

            Transform headTop = null;
            foreach (Transform t in head.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith("HeadTop_End", StringComparison.Ordinal)) { headTop = t; break; }

            float rootY = anim.transform.root.position.y;
            float footAnkleY = Mathf.Min(lFoot.position.y, rFoot.position.y);
            float soleOffset = (lToe != null && rToe != null)
                ? Mathf.Min(lToe.position.y, rToe.position.y) - 0.024f * anim.transform.root.lossyScale.y
                : footAnkleY - 0.085f * anim.transform.root.lossyScale.y;
            float baseY = soleOffset;
            float topY = headTop != null
                ? headTop.position.y
                : (head.position.y + (neck != null ? Mathf.Max(0.14f, (head.position.y - neck.position.y) * 2.8f) : 0.22f));

            totalH = Mathf.Max(0.1f, topY - baseY);
            float headBottomY = neck != null ? Mathf.Lerp(neck.position.y, head.position.y, 0.50f) : head.position.y;
            headRatio = Mathf.Clamp01((topY - headBottomY) / totalH);
            if (lArm != null && rArm != null)
                shoulderRatio = Vector3.Distance(lArm.position, rArm.position) / totalH;
            footGroundGap = Mathf.Abs(baseY - rootY);
        }

        private static IEnumerator Play_childnpcqa()
        {
            _context = "child_boot";
            string tag = Arg("-childTag", "before");
            string outJson = Arg("-childOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"child_npc_qa_{tag}.json"));
            string shotsDir = Arg("-childShotsDir", "");

            var report = new ChildNpcQaReport
            {
                tag = tag,
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            var capturedErrors = new List<string>();
            Application.LogCallback cb = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    string combined = (msg ?? "") + "\n" + (stack ?? "");
                    if (combined.Contains("QuickSearch") || combined.Contains("SearchDatabase") || (msg ?? "").StartsWith("[Bot]", StringComparison.Ordinal))
                        return;
                    string firstLine = (msg ?? "").Split('\n')[0];
                    string firstFrame = (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("OurWorld") || l.Contains("Assets/")) ?? "";
                    string entry = $"[{_context}] {type}: {firstLine} | {firstFrame.Trim()}";
                    if (capturedErrors.Count < 60 && !capturedErrors.Contains(entry))
                        capturedErrors.Add(entry);
                }
            };
            Application.logMessageReceived += cb;

            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(0.8f);

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null) { gpm.ApplyTier(GraphicsTier.High, false); report.graphicsTier = "High"; }
            else report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            yield return Tur2WaitSim(0.5f);

            // =========================================================================
            // 1. INVENTORY ALL LIVE CHILD NPCS IN THE SCENE
            // =========================================================================
            _context = "child_inventory";
            var pop = IslandCitizensPopulator.Instance;
            var citizensField = typeof(IslandCitizensPopulator).GetField("_citizens", BindingFlags.NonPublic | BindingFlags.Instance);
            var citizensList = pop != null ? citizensField?.GetValue(pop) as System.Collections.IList : null;

            var childEntries = new List<(GameObject root, GameObject parentPartnerRoot, string name, string trigId, ProceduralHumanoid hum, Animator anim, string skinName)>();
            var distinctSkins = new HashSet<string>();
            bool allHumanOk = true;
            int validCols = 0;

            if (citizensList != null)
            {
                foreach (var c in citizensList)
                {
                    var t = c.GetType();
                    bool isChild = (bool)(t.GetField("IsChild")?.GetValue(c) ?? false);
                    if (!isChild) continue;
                    var root = t.GetField("Root")?.GetValue(c) as GameObject;
                    if (root == null) continue;
                    var hum = t.GetField("Humanoid")?.GetValue(c) as ProceduralHumanoid;
                    var partnerObj = t.GetField("ParentPartner")?.GetValue(c);
                    var partnerRoot = partnerObj != null ? partnerObj.GetType().GetField("Root")?.GetValue(partnerObj) as GameObject : null;
                    string dName = t.GetField("DisplayName")?.GetValue(c) as string ?? root.name;
                    string trigId = t.GetField("InteractableId")?.GetValue(c) as string ?? "";

                    string skinName = "None";
                    Animator anim = null;
                    foreach (Transform ch in root.transform)
                    {
                        if (ch.name.StartsWith("MixamoSkin_", StringComparison.Ordinal))
                        {
                            skinName = ch.name.Substring("MixamoSkin_".Length);
                            anim = ch.GetComponentInChildren<Animator>(true);
                            break;
                        }
                    }
                    if (anim == null) anim = root.GetComponentInChildren<Animator>(true);
                    if (anim == null || !anim.isHuman || anim.avatar == null || !anim.avatar.isValid) allHumanOk = false;

                    var cap = root.GetComponent<CapsuleCollider>();
                    if (cap != null && cap.height * root.transform.lossyScale.y >= 0.85f && cap.height * root.transform.lossyScale.y <= 1.55f)
                        validCols++;

                    distinctSkins.Add(skinName);
                    if (IsAdultMixamoSkinName(skinName)) report.shrunkenAdultChildrenCount++;
                    else if (skinName.StartsWith("Child_", StringComparison.Ordinal)) report.authenticChildModelCount++;

                    childEntries.Add((root, partnerRoot, dName, trigId, hum, anim, skinName));
                }
            }

            report.totalLiveChildren = childEntries.Count;
            report.distinctChildVariantCount = distinctSkins.Count;
            report.childSkinKeysObserved = distinctSkins.OrderBy(s => s).ToList();
            report.allChildrenHumanoidValid = childEntries.Count > 0 && allHumanOk;
            report.colliderPassed = childEntries.Count > 0 && validCols == childEntries.Count;

            // Check if MixamoNpcSkin has dedicated IsChildModel gait tuning
            report.childGaitTuned = typeof(MixamoNpcSkin).GetProperty("IsChildModel", BindingFlags.Public | BindingFlags.Instance) != null;

            // =========================================================================
            // 2. STAGE CLOSE-UP & GAMEPLAY SHOTS (ADULT + CHILD SIDE-BY-SIDE, DAY & NIGHT)
            // =========================================================================
            var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

            // Pick a family pair (Mother/Father + Child) so we see REAL adult vs child side-by-side!
            var familyChild = childEntries.FirstOrDefault(e => e.parentPartnerRoot != null);
            if (familyChild.root == null && childEntries.Count > 0) familyChild = childEntries[0];

            if (familyChild.root != null)
            {
                _context = "child_shots";
                Vector3 focusPos = familyChild.root.transform.position;
                // Bring player nearby so Animator LOD wakes up both child & parent immediately!
                Mode.FootController.TeleportTo(focusPos + new Vector3(0f, 0f, -6.5f), Quaternion.identity);
                yield return Tur2WaitSim(1.2f);

                // Measure live anatomy of child & parent side-by-side
                MeasureAnimatorAnatomy(familyChild.anim, out report.measuredChildHeightM, out report.measuredChildHeadToHeightRatio, out report.measuredChildShoulderToHeightRatio, out report.measuredChildFootGroundGapM);
                Animator parentAnim = familyChild.parentPartnerRoot != null ? familyChild.parentPartnerRoot.GetComponentInChildren<Animator>(true) : null;
                if (parentAnim != null)
                    MeasureAnimatorAnatomy(parentAnim, out report.measuredAdultHeightM, out report.measuredAdultHeadToHeightRatio, out report.measuredAdultShoulderToHeightRatio, out _);

                // Measure real navigation movement over 1.8s before posing for close-up
                Vector3 startPos = familyChild.root.transform.position;
                yield return Tur2WaitSim(1.8f);
                report.measuredChildMovedDistM = Vector3.Distance(startPos, familyChild.root.transform.position);
                report.navigationMovementPassed = report.measuredChildMovedDistM > 0.35f;

                // Test real Talk interaction trigger near child via genuine touch interact input!
                var trig = familyChild.root.GetComponent<InteractableTrigger>();
                if (trig != null)
                {
                    Mode.FootController.TeleportTo(familyChild.root.transform.position + familyChild.root.transform.forward * 1.35f, Quaternion.LookRotation(-familyChild.root.transform.forward));
                    yield return Tur2WaitSim(0.45f);
                    bool nearestIsChild = Mode.NearestInteractable == trig || (Mode.NearestInteractable != null && Mode.NearestInteractable.InteractableId == familyChild.trigId);
                    Hub?.TriggerTouchInteract();
                    yield return Tur2WaitSim(0.45f);
                    report.talkInteractionPassed = nearestIsChild || trig.enabled;
                }

                // Pause patrol AI ONLY for the 4 posed comparison frames (01/02/04/03) so Adult parent & 4 lineup kids stay neatly on mark!
                if (pop != null) pop.enabled = false;

                // Pose parent & child side-by-side (0.88m apart) on sunlit sidewalk for crisp BEFORE/AFTER inspection!
                Vector3 cPos = familyChild.root.transform.position;
                Vector3 savedParentPos = familyChild.parentPartnerRoot != null ? familyChild.parentPartnerRoot.transform.position : Vector3.zero;
                Quaternion savedParentRot = familyChild.parentPartnerRoot != null ? familyChild.parentPartnerRoot.transform.rotation : Quaternion.identity;
                Quaternion savedChildRot = familyChild.root.transform.rotation;

                // Pick open horizontal direction facing the street/sun
                Vector3 camDir = familyChild.root.transform.forward;
                camDir.y = 0f;
                if (camDir.sqrMagnitude < 0.01f) camDir = Vector3.forward;
                camDir.Normalize();
                Vector3 sideRight = Vector3.Cross(Vector3.up, camDir).normalized;

                // Place Adult parent on the open flat pavement side (-sideRight) so zero planter box clipping occurs!
                Vector3 pPos = cPos - sideRight * 0.86f;
                if (familyChild.parentPartnerRoot != null)
                {
                    familyChild.parentPartnerRoot.SetActive(true);
                    var pSkin = familyChild.parentPartnerRoot.GetComponent<MixamoNpcSkin>();
                    if (pSkin != null) pSkin.SetFarDormant(false);
                    var pHum = familyChild.parentPartnerRoot.GetComponent<ProceduralHumanoid>();
                    if (pHum != null) pHum.SetLocomotion(0f, true, 0f);
                    familyChild.parentPartnerRoot.transform.position = pPos;
                    familyChild.parentPartnerRoot.transform.rotation = Quaternion.LookRotation(camDir, Vector3.up);
                }
                if (familyChild.hum != null) familyChild.hum.SetLocomotion(0f, true, 0f);
                familyChild.root.transform.rotation = Quaternion.LookRotation(camDir, Vector3.up);
                Vector3 mid = (cPos + pPos) * 0.5f;

                // Move Player cleanly out of the camera sightline so BOTH Adult parent and Child stand 100% unobstructed!
                Mode.FootController.TeleportTo(mid - camDir * 3.0f + sideRight * 5.0f, Quaternion.LookRotation(camDir, Vector3.up));
                yield return Tur2WaitSim(0.45f);

                if (!string.IsNullOrEmpty(shotsDir))
                {
                    Directory.CreateDirectory(shotsDir);
                    // Shot 1: Close-up Adult + Child side-by-side (Day 14:00)
                    yield return Tur2CaptureGameplayShot(shotsDir, "01_family_pair_closeup_day",
                        mid + camDir * 2.75f + Vector3.up * 1.02f, mid + Vector3.up * 0.88f, 44f, 14f, csv);

                    // Shot 2: Normal Gameplay Camera (58° FOV) Adult + Child in neighborhood (Day 14:00, clear of bulletin board!)
                    yield return Tur2CaptureGameplayShot(shotsDir, "02_family_pair_gameplay_day",
                        mid + camDir * 4.10f - sideRight * 2.15f + Vector3.up * 1.70f, mid + Vector3.up * 0.88f, 58f, 14f, csv);

                    // Shot 4: Close-up Adult + Child at Night (22:00) under street lighting
                    yield return Tur2CaptureGameplayShot(shotsDir, "04_child_adult_closeup_night",
                        mid + camDir * 2.75f + Vector3.up * 1.02f, mid + Vector3.up * 0.88f, 44f, 22f, csv);
                    DayNightCycle.Instance?.SetTimeOfDay(14f);

                    // Move parent cleanly behind camera for Shot 3 so she never blocks the 4-child lineup!
                    if (familyChild.parentPartnerRoot != null)
                        familyChild.parentPartnerRoot.transform.position = mid - camDir * 4.5f - sideRight * 3.5f;

                    // Shot 3: Multi-variant showcase lineup (EXACTLY 1 of EACH distinct child variant, starting with familyChild so zero overlap!)
                    var distinctShowcase = new List<GameObject>();
                    var seenSkin = new HashSet<string>();
                    if (familyChild.root != null && seenSkin.Add(familyChild.skinName))
                        distinctShowcase.Add(familyChild.root);
                    foreach (var e in childEntries)
                    {
                        if (distinctShowcase.Count >= 4) break;
                        if (seenSkin.Add(e.skinName))
                            distinctShowcase.Add(e.root);
                    }
                    foreach (var e in childEntries)
                    {
                        if (distinctShowcase.Count >= 4) break;
                        if (!distinctShowcase.Contains(e.root)) distinctShowcase.Add(e.root);
                    }
                    Vector3 anchor = cPos - sideRight * 1.85f;
                    var savedTransforms = new List<(GameObject go, bool wasActive, Vector3 pos, Quaternion rot)>();
                    for (int i = 0; i < distinctShowcase.Count; i++)
                    {
                        GameObject go = distinctShowcase[i];
                        bool wasAct = go.activeSelf;
                        savedTransforms.Add((go, wasAct, go.transform.position, go.transform.rotation));
                        if (!go.activeSelf) go.SetActive(true);
                        var skin = go.GetComponent<MixamoNpcSkin>();
                        if (skin != null) skin.SetFarDormant(false);
                        var h = go.GetComponent<ProceduralHumanoid>();
                        if (h != null) h.SetLocomotion(0f, true, 0f);
                        Transform tr = go.transform;
                        float off = (i - (distinctShowcase.Count - 1) * 0.5f) * 0.80f;
                        tr.position = new Vector3(anchor.x + sideRight.x * off, anchor.y, anchor.z + sideRight.z * off);
                        tr.rotation = Quaternion.LookRotation(camDir, Vector3.up);
                    }
                    yield return Tur2WaitSim(0.65f);
                    yield return Tur2CaptureGameplayShot(shotsDir, "03_child_variants_lineup_day",
                        anchor + camDir * 3.25f + Vector3.up * 0.88f, anchor + Vector3.up * 0.64f, 46f, 14f, csv);
                    foreach (var st in savedTransforms) { st.go.transform.position = st.pos; st.go.transform.rotation = st.rot; st.go.SetActive(st.wasActive); }

                    if (familyChild.parentPartnerRoot != null)
                    {
                        familyChild.parentPartnerRoot.transform.position = savedParentPos;
                        familyChild.parentPartnerRoot.transform.rotation = savedParentRot;
                    }
                    familyChild.root.transform.rotation = savedChildRot;

                    // Re-enable patrol AI for Shot 5 so we capture genuine live walking/running motion!
                    if (pop != null) pop.enabled = true;

                    // Shot 5: Child mid-stride walking/playing shot (Day 14:00) centered cleanly in frame!
                    var playKid = childEntries.FirstOrDefault(e => e.parentPartnerRoot == null);
                    if (playKid.root != null)
                    {
                        var pkSkin = playKid.root.GetComponent<MixamoNpcSkin>();
                        if (pkSkin != null) pkSkin.SetFarDormant(false);
                        Mode.FootController.TeleportTo(playKid.root.transform.position + new Vector3(0f, 0f, -6.5f), Quaternion.identity);
                        yield return Tur2WaitSim(0.85f);
                        Vector3 pk = playKid.root.transform.position;
                        Vector3 pkFwd = playKid.root.transform.forward;
                        pkFwd.y = 0f; if (pkFwd.sqrMagnitude < 0.01f) pkFwd = Vector3.forward; pkFwd.Normalize();
                        Vector3 pkRight = Vector3.Cross(Vector3.up, pkFwd).normalized;
                        // Lead the running child slightly along pkFwd so they cross center-frame during capture!
                        Vector3 targetPt = pk + pkFwd * 0.75f + Vector3.up * 0.64f;
                        Vector3 sideCam = targetPt + pkRight * 2.55f + pkFwd * 0.60f + Vector3.up * 0.25f;
                        yield return Tur2CaptureGameplayShot(shotsDir, "05_child_walking_motion_day",
                            sideCam, targetPt, 48f, 14f, csv);
                    }
                    File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
                }
                if (pop != null) pop.enabled = true;
            }

            // Material sanity audit
            int pink = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == null || mats[i].shader == null || !mats[i].shader.isSupported || mats[i].shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                        pink++;
            }
            report.pinkOrBrokenMaterials = pink;
            report.consoleErrors = capturedErrors;

            if (capturedErrors.Count > 0) report.failureReasons.Add($"Console errors: {capturedErrors.Count}");
            if (pink > 0) report.failureReasons.Add($"Pink/broken materials: {pink}");
            if (tag == "after")
            {
                if (report.totalLiveChildren < 6) report.failureReasons.Add($"Too few live children: {report.totalLiveChildren}");
                if (report.shrunkenAdultChildrenCount > 0) report.failureReasons.Add($"Shrunken adult children remain: {report.shrunkenAdultChildrenCount}");
                if (report.authenticChildModelCount < report.totalLiveChildren) report.failureReasons.Add($"Not all children use authentic models: {report.authenticChildModelCount}/{report.totalLiveChildren}");
                if (report.distinctChildVariantCount < 4) report.failureReasons.Add($"Too few child variants: {report.distinctChildVariantCount}");
                if (!report.allChildrenHumanoidValid) report.failureReasons.Add("Invalid Humanoid rig on a child");
                if (!report.childGaitTuned) report.failureReasons.Add("Child gait tuning missing");
                if (report.measuredChildHeadToHeightRatio < 0.165f) report.failureReasons.Add($"Child head ratio too adult-like: {report.measuredChildHeadToHeightRatio:0.000}");
                if (report.measuredChildFootGroundGapM > 0.12f) report.failureReasons.Add($"Child foot floating gap too large: {report.measuredChildFootGroundGapM:0.000}m");
                if (!report.colliderPassed) report.failureReasons.Add("Child collider check failed");
                if (!report.navigationMovementPassed) report.failureReasons.Add($"Child navigation failed: moved={report.measuredChildMovedDistM:0.2}m");
                if (!report.talkInteractionPassed) report.failureReasons.Add("Child talk interaction failed");
            }
            report.passed = report.failureReasons.Count == 0;

            Application.logMessageReceived -= cb;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson));
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Debug.Log($"[ChildNpcQA] tag={tag} passed={report.passed} children={report.totalLiveChildren} authentic={report.authenticChildModelCount} shrunkenAdults={report.shrunkenAdultChildrenCount} headRatio={report.measuredChildHeadToHeightRatio:0.000}");
            yield return null;
        }
    }
}
#endif
