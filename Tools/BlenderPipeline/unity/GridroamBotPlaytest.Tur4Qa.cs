#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private sealed class Tur4QaReport
        {
            public string variant;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> diagnostics = new List<string>();

            public Tur4CharacterRigResult playerRig = new Tur4CharacterRigResult();
            public Tur4TreeResult cinarTree = new Tur4TreeResult();
            public Tur4RegressionResult regression = new Tur4RegressionResult();
        }

        [Serializable]
        private sealed class Tur4CharacterRigResult
        {
            public bool passed;
            public string rigRootName;
            public bool hasAnimator;
            public bool avatarValid;
            public bool avatarIsHuman;
            public bool hasController;
            public int skinnedRendererCount;
            public int totalTriangles;
            public int characterShaderParts;
            public float standingHeightMeters;
            public float footGroundOffsetMeters;
            public bool feetGrounded;
            public float walkedMeters;
            public float peakAnimatorSpeed;
            public float footBoneSwingMeters;
            public bool animationLive;
        }

        [Serializable]
        private sealed class Tur4TreeResult
        {
            public bool passed;
            public int upgradedCinarCount;
            public string sampleTreeName;
            public int lodCount;
            public bool hasFoliageShader;
            public bool hasBarkRenderer;
            public bool hasTrunkCollider;
            public float trunkBaseOffsetY;
            public bool trunkGrounded;
        }

        [Serializable]
        private sealed class Tur4RegressionResult
        {
            public bool passed;
            public bool benchGapOk;
            public bool benchSitOk;
            public bool vendingPurchaseOk;
            public bool shopThresholdOk;
        }

        private static IEnumerator Play_tur4qa()
        {
            string outPath = Arg("-tur4Out", "");
            string shotsDir = Arg("-tur4ShotsDir", "");
            string variant = Arg("-tur4Variant", "tur4");
            bool shotsOnly = Arg("-tur4ShotsOnly", "0") == "1";

            var report = new Tur4QaReport
            {
                variant = variant,
                timestampUtc = DateTime.UtcNow.ToString("o"),
                graphicsTier = GraphicsProfileManager.Instance != null ? GraphicsProfileManager.Instance.CurrentTier.ToString() : "Unknown",
            };

            // 1. Dismiss start menu / story intro cleanly (identical to Tur3Qa)
            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(1.2f); // Let RealisticTreeUpgrader & CharacterLook finish

            if (Mode == null || Mode.FootController == null || Hub == null)
            {
                report.passed = false;
                report.failureReasons.Add("PlayerModeController, FootController, or InputHub not found.");
                WriteTur4Report(report, outPath);
                yield break;
            }

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null)
            {
                gpm.ApplyTier(GraphicsTier.High, false);
                report.graphicsTier = "High";
            }
            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);

            // 2. Capture 4 targeted Day (14:00) & Night (22:00) 58-deg FOV gameplay-camera shots (8 JPEGs)
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "tur4_screenshots";
                Directory.CreateDirectory(shotsDir);
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                // Place Player Deniz cleanly on Selman Sokagi sidewalk directly in front of Shop 58 (clear of cyan mission circle!)
                Vector3 denizPos = Tur2Ground(new Vector3(2.35f, 0.25f, 4.45f));
                Quaternion denizRot = Quaternion.Euler(0f, 166f, 0f);
                Mode.FootController.TeleportTo(denizPos, denizRot);
                yield return Tur2WaitSim(0.45f);

                // Shot 1: Player Deniz on Selman Sokagi in front of Shop 58 & Cinar trees (~4.1 m gameplay distance)
                Vector3 s1Eye = new Vector3(1.55f, 1.82f, 0.35f);
                Vector3 s1Look = new Vector3(2.55f, 1.32f, 4.75f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_player_deniz_selman58_day", s1Eye, s1Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_player_deniz_selman58_night", s1Eye, s1Look, 58f, 22f, csv);

                // Shot 2: Player Deniz close-up 3/4 view (hair, face/skin, knit top, denim, shoes ~2.05 m)
                Vector3 s2Eye = new Vector3(2.95f, 1.48f, 2.48f);
                Vector3 s2Look = new Vector3(2.35f, 1.05f, 4.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_player_deniz_closeup_day", s2Eye, s2Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_player_deniz_closeup_night", s2Eye, s2Look, 58f, 22f, csv);

                // Move player aside so tree shots have clean unobstructed view
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.25f, -2.0f)), Quaternion.identity);
                yield return Tur2WaitSim(0.25f);

                // Shot 3: Selman Sokagi Tea Garden Cinar trees full crown silhouette & branching (clear above canopy bar!)
                Vector3 s3Eye = new Vector3(15.5f, 3.65f, 3.55f);
                Vector3 s3Look = new Vector3(16.2f, 5.10f, 18.6f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_cinar_tree_crown_selman_day", s3Eye, s3Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_cinar_tree_crown_selman_night", s3Eye, s3Look, 58f, 22f, csv);

                // Shot 4: Close-up Cinar tree trunk, buttress root flare & ground/grass junction (clear of festoon post!)
                Vector3 s4Eye = new Vector3(12.95f, 1.45f, 14.35f);
                Vector3 s4Look = new Vector3(11.50f, 1.15f, 18.50f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_cinar_trunk_ground_junction_day", s4Eye, s4Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_cinar_trunk_ground_junction_night", s4Eye, s4Look, 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString(), Encoding.UTF8);
            }

            if (shotsOnly)
            {
                report.passed = true;
                WriteTur4Report(report, outPath);
                Note($"[Tur4Qa] shotsOnly variant={variant} finished.");
                yield break;
            }

            DayNightCycle.Instance?.SetTimeOfDay(14f);

            // 3. Rig, Avatar, Grounding & Live Walk Animation Verification on Player Deniz
            yield return VerifyTur4PlayerRig(report);

            // 4. Street Tree (TR_Cinar) 3-LOD, Foliage Shader, Trunk Grounding & Collider Verification
            VerifyTur4CinarTree(report);

            // 5. Scene Interactions Regression (Bench gap/sit, Vending 58, Shop 58 threshold)
            yield return VerifyTur4Regression(report);

            if (!report.playerRig.passed) report.failureReasons.Add("playerRig failed");
            if (!report.cinarTree.passed) report.failureReasons.Add("cinarTree failed");
            if (!report.regression.passed) report.failureReasons.Add("regression failed");
            report.passed = report.failureReasons.Count == 0;

            WriteTur4Report(report, outPath);
            Note($"[Tur4Qa] variant={variant} passed={report.passed} failures=[{string.Join(", ", report.failureReasons)}]");
        }

        private static IEnumerator VerifyTur4PlayerRig(Tur4QaReport report)
        {
            _context = "tur4_player_rig";
            var r = report.playerRig;
            Mode.FootController.TeleportTo(Tur2Ground(new Vector3(10.0f, 0.25f, 4.25f)), Quaternion.Euler(0f, 90f, 0f));
            yield return Tur2WaitSim(0.35f);

            Transform playerTf = Mode.FootController.transform;
            Transform mixRoot = playerTf.Find("MixamoVisualRoot");
            Animator anim = mixRoot != null ? mixRoot.GetComponentInChildren<Animator>(true) : playerTf.GetComponentInChildren<Animator>(true);
            r.rigRootName = anim != null ? anim.gameObject.name : "NONE";
            r.hasAnimator = anim != null;
            r.avatarValid = anim != null && anim.avatar != null && anim.avatar.isValid;
            r.avatarIsHuman = anim != null && anim.avatar != null && anim.avatar.isHuman;
            r.hasController = anim != null && anim.runtimeAnimatorController != null;

            SkinnedMeshRenderer[] smrs = mixRoot != null
                ? mixRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                : playerTf.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            r.skinnedRendererCount = smrs.Length;

            int totalTris = 0;
            int charShaderCount = 0;
            foreach (SkinnedMeshRenderer smr in smrs)
            {
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                Mesh m = smr.sharedMesh;
                for (int s = 0; s < m.subMeshCount; s++)
                    totalTris += (int)m.GetIndexCount(s) / 3;
                if (smr.sharedMaterial != null && smr.sharedMaterial.shader != null &&
                    smr.sharedMaterial.shader.name.IndexOf("Character", StringComparison.OrdinalIgnoreCase) >= 0)
                    charShaderCount++;
            }
            r.totalTriangles = totalTris;
            r.characterShaderParts = charShaderCount;

            // Measure true standing height & ground foot contact from Humanoid bones (not padded rest-pose AABB!)
            Transform headBone = r.avatarIsHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform leftFoot = r.avatarIsHuman ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            Transform rightFoot = r.avatarIsHuman ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            Transform hips = r.avatarIsHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (headBone != null && leftFoot != null && rightFoot != null)
            {
                float soleY = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - 0.085f;
                float crownY = headBone.position.y + 0.21f;
                r.standingHeightMeters = crownY - soleY;
                r.footGroundOffsetMeters = soleY - playerTf.position.y;
            }
            r.feetGrounded = r.standingHeightMeters >= 1.60f && r.standingHeightMeters <= 1.92f && Mathf.Abs(r.footGroundOffsetMeters) <= 0.14f;

            // Ensure Animator evaluates bones continuously during batchmode test (bypassing offscreen cull)
            AnimatorCullingMode prevCull = anim != null ? anim.cullingMode : AnimatorCullingMode.AlwaysAnimate;
            if (anim != null) anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Live walk animation check using Tur2WalkWithInput (exact real player input!)
            Vector3 startPos = playerTf.position;
            float minFootSep = float.MaxValue;
            float maxFootSep = float.MinValue;
            float peakSpeed = 0f;

            Vector3 targetPos = new Vector3(14.5f, playerTf.position.y, 4.25f);
            float walkedAcc = 0f;
            IEnumerator walkRoutine = Tur2WalkWithInput(targetPos, 0.30f, 5.0f, d => walkedAcc += d);
            while (walkRoutine.MoveNext())
            {
                if (anim != null)
                {
                    float spd = anim.GetFloat("Speed");
                    if (spd > peakSpeed) peakSpeed = spd;
                }
                if (leftFoot != null && rightFoot != null)
                {
                    float sep = Vector3.Dot(leftFoot.position - rightFoot.position, playerTf.forward);
                    if (sep < minFootSep) minFootSep = sep;
                    if (sep > maxFootSep) maxFootSep = sep;
                }
                yield return walkRoutine.Current;
            }
            if (anim != null) anim.cullingMode = prevCull;
            yield return Tur2WaitSim(0.2f);

            r.walkedMeters = Vector3.Distance(new Vector3(startPos.x, 0f, startPos.z), new Vector3(playerTf.position.x, 0f, playerTf.position.z));
            r.peakAnimatorSpeed = peakSpeed;
            r.footBoneSwingMeters = maxFootSep > minFootSep ? (maxFootSep - minFootSep) : 0f;
            r.animationLive = r.walkedMeters >= 2.0f && r.peakAnimatorSpeed >= 0.15f && r.footBoneSwingMeters >= 0.12f;

            r.passed = r.hasAnimator && r.avatarValid && r.avatarIsHuman && r.hasController &&
                       r.skinnedRendererCount >= 5 && r.characterShaderParts >= 5 &&
                       r.feetGrounded && r.animationLive;

            report.diagnostics.Add($"[PlayerRig] rig={r.rigRootName} tris={r.totalTriangles} human={r.avatarIsHuman} charMats={r.characterShaderParts} h={r.standingHeightMeters:F2}m footOff={r.footGroundOffsetMeters:F3}m walked={r.walkedMeters:F2}m swing={r.footBoneSwingMeters:F3}m spd={r.peakAnimatorSpeed:F2}");
        }

        private static void VerifyTur4CinarTree(Tur4QaReport report)
        {
            _context = "tur4_cinar_tree";
            var t = report.cinarTree;
            LODGroup[] groups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            LODGroup best = null;
            float bestDist = float.MaxValue;
            Vector3 refSpot = new Vector3(11.5f, 0f, 18.5f);

            foreach (LODGroup g in groups)
            {
                if (g == null) continue;
                bool isCinar = g.name.IndexOf("TR_Cinar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               (g.transform.parent != null && g.transform.parent.name.IndexOf("OW_PlaneTree", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!isCinar)
                {
                    foreach (Transform ch in g.transform)
                    {
                        if (ch.name.StartsWith("TR_Cinar", StringComparison.OrdinalIgnoreCase)) { isCinar = true; break; }
                    }
                }
                if (!isCinar) continue;
                t.upgradedCinarCount++;
                float d = Vector3.Distance(g.transform.position, refSpot);
                if (d < bestDist) { bestDist = d; best = g; }
            }

            if (best != null)
            {
                t.sampleTreeName = best.transform.parent != null ? $"{best.transform.parent.name}/{best.name}" : best.name;
                LOD[] lods = best.GetLODs();
                t.lodCount = lods.Length;

                Transform root = best.transform.parent != null ? best.transform.parent : best.transform;
                t.hasTrunkCollider = root.GetComponentInChildren<Collider>(true) != null;

                MeshRenderer[] rends = best.GetComponentsInChildren<MeshRenderer>(true);
                float barkMinY = float.MaxValue;
                foreach (MeshRenderer mr in rends)
                {
                    if (mr == null || mr.sharedMaterial == null) continue;
                    string sh = mr.sharedMaterial.shader != null ? mr.sharedMaterial.shader.name : "";
                    if (mr.name.IndexOf("Canopy", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        sh.IndexOf("Foliage", StringComparison.OrdinalIgnoreCase) >= 0)
                        t.hasFoliageShader = true;
                    if (mr.name.IndexOf("Bark_LOD0", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        t.hasBarkRenderer = true;
                        if (mr.bounds.min.y < barkMinY) barkMinY = mr.bounds.min.y;
                    }
                }
                if (barkMinY < float.MaxValue)
                {
                    t.trunkBaseOffsetY = barkMinY - best.transform.position.y;
                    t.trunkGrounded = t.trunkBaseOffsetY <= 0.06f && t.trunkBaseOffsetY >= -0.45f;
                }
            }

            t.passed = t.upgradedCinarCount >= 5 && t.lodCount >= 3 && t.hasFoliageShader && t.hasBarkRenderer && t.hasTrunkCollider && t.trunkGrounded;
            report.diagnostics.Add($"[CinarTree] count={t.upgradedCinarCount} sample={t.sampleTreeName} lods={t.lodCount} foliage={t.hasFoliageShader} bark={t.hasBarkRenderer} col={t.hasTrunkCollider} baseY={t.trunkBaseOffsetY:F3}");
        }

        private static IEnumerator VerifyTur4Regression(Tur4QaReport report)
        {
            _context = "tur4_regression";
            var reg = report.regression;

            // 1. Bench clearance & sit
            GameObject vmObj = GameObject.Find("Selman_Vending_58");
            GameObject benchObj = GameObject.Find("IstanbulParkBench_5");
            if (vmObj != null && benchObj != null)
            {
                BoxCollider vmCol = vmObj.GetComponent<BoxCollider>();
                BoxCollider benchCol = benchObj.GetComponent<BoxCollider>();
                if (vmCol != null && benchCol != null)
                {
                    float gap = benchCol.bounds.min.x - vmCol.bounds.max.x;
                    reg.benchGapOk = gap >= 0.05f;
                }
                Vector3 benchApproach = Tur2Ground(new Vector3(16.2f, 0.25f, 4.35f));
                Vector3 benchFront = Tur2Ground(new Vector3(benchObj.transform.position.x, 0.06f, 4.55f));
                Mode.FootController.TeleportTo(benchApproach, Quaternion.Euler(0f, -90f, 0f));
                yield return Tur2WaitSim(0.2f);
                float walkTmp = 0f;
                yield return Tur2WalkWithInput(benchFront, 0.30f, 6.0f, d => walkTmp += d);
                yield return Tur2FaceWithMicroInput(benchObj.transform.position, 0.25f);
                yield return Tur2WaitSim(0.25f);
                if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.Seat)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.3f);
                    bool sat = Mode.IsSeated && Mode.CurrentMode == ControlMode.Seated;
                    if (sat) { Hub.TriggerTouchInteract(); yield return Tur2WaitSim(1.3f); }
                    reg.benchSitOk = sat && !Mode.IsSeated;
                }
            }

            // 2. Vending 58 purchase (walk up naturally like a player!)
            if (vmObj != null && SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SetMoney(100);
                PlayerNeedsController.Instance?.SetEnergy(65f);
                Vector3 vmApproach = Tur2Ground(new Vector3(10.0f, 0.25f, 4.25f));
                Vector3 vmFront = Tur2Ground(new Vector3(vmObj.transform.position.x, 0.06f, 4.42f));
                Mode.FootController.TeleportTo(vmApproach, Quaternion.Euler(0f, 90f, 0f));
                yield return Tur2WaitSim(0.2f);
                float walkTmp2 = 0f;
                yield return Tur2WalkWithInput(vmFront, 0.30f, 6.0f, d => walkTmp2 += d);
                yield return Tur2FaceWithMicroInput(vmObj.transform.position, 0.25f);
                yield return Tur2WaitSim(0.25f);
                int before = SaveManager.Instance.Data.money;
                if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.VendingMachine)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(0.6f);
                    reg.vendingPurchaseOk = SaveManager.Instance.Data.money < before;
                }
            }

            // 3. Shop 58 threshold entry & kasa prompt
            Mode.FootController.TeleportTo(Tur2Ground(new Vector3(0.30f, 0.25f, 3.85f)), Quaternion.identity);
            yield return Tur2WaitSim(0.2f);
            float walked = 0f;
            yield return Tur2WalkWithInput(new Vector3(0.30f, 0.1f, 7.65f), 0.35f, 6.0f, d => walked += d);
            reg.shopThresholdOk = Mode.ActiveWorldPosition.z > 7.10f;

            reg.passed = reg.benchGapOk && reg.benchSitOk && reg.vendingPurchaseOk && reg.shopThresholdOk;
            report.diagnostics.Add($"[Regression] benchGap={reg.benchGapOk} benchSit={reg.benchSitOk} vending={reg.vendingPurchaseOk} shopThreshold={reg.shopThresholdOk}");
        }

        private static void WriteTur4Report(Tur4QaReport report, string outPath)
        {
            if (string.IsNullOrEmpty(outPath)) return;
            string dir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(outPath, JsonUtility.ToJson(report, true), Encoding.UTF8);
        }
    }
}
#endif
