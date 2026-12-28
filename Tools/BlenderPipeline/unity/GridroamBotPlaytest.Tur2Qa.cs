#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class Tur2QaReport
        {
            public string variant;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public bool round2Included;
            public List<string> failureReasons = new List<string>();
            public List<string> diagnostics = new List<string>();
            public Tur2Shop58Result shop58 = new Tur2Shop58Result();
            public Tur2VendingResult vending58 = new Tur2VendingResult();
            public Tur2SedanResult sedan = new Tur2SedanResult();
            public Tur2VisualDefectAudit shop58SceneAudit = new Tur2VisualDefectAudit();
            public Tur2Round2Result round2 = new Tur2Round2Result();
        }

        [Serializable]
        private sealed class Tur2Shop58Result
        {
            public bool passed;
            public string startStreetPos;
            public string insideAislePos;
            public string kasaCustomerPos;
            public string endStreetPos;
            public float totalWalkedMeters;
            public bool crossedThresholdInward;
            public bool emptyHandedPromptSeen;
            public string emptyHandedNearestId;
            public string emptyHandedPromptKey;
            public string emptyHandedPromptText;
            public string emptyHandedStatusMessage;
            public bool emptyHandedResponseOk;
            public bool shelfItemPromptSeen;
            public string shelfItemNearestId;
            public string shelfItemPromptText;
            public bool cartActiveAfterPickup;
            public bool checkoutPromptSeen;
            public string checkoutNearestId;
            public string checkoutPromptText;
            public int moneyBeforeCheckout;
            public int moneyAfterCheckout;
            public bool checkoutPaid;
            public bool cartClearedAfterCheckout;
            public bool crossedThresholdOutward;
        }

        [Serializable]
        private sealed class Tur2VendingResult
        {
            public bool passed;
            public float walkedMeters;
            public bool promptSeen;
            public string nearestId;
            public string promptText;
            public int moneyBefore;
            public int moneyAfter;
            public float energyBefore;
            public float energyAfter;
            public string statusMessage;
            public bool purchased;
        }

        [Serializable]
        private sealed class Tur2SedanResult
        {
            public bool passed;
            public float walkedMeters;
            public bool promptSeen;
            public string nearestId;
            public string promptText;
            public bool enteredDriving;
            public float drivenMeters;
            public bool exitedToOnFoot;
        }

        [Serializable]
        private sealed class Tur2VisualDefectAudit
        {
            public bool duplicateRuntimeAwningPresent;
            public bool legacyVitrinFrontVisible;
            public float signboardCanvasWorldY;
            public bool signboardElevatedAboveDoor;
            public string atmActiveMeshName;
            public float atmForwardSouthDot;
            public float atmNightLightBaseIntensity;
        }

        [Serializable]
        private sealed class Tur2Round2Result
        {
            public bool benchPassed;
            public string benchNearestId;
            public string benchPromptText;
            public bool benchEnteredSeated;
            public bool benchExitedToOnFoot;

            public bool motorcyclePassed;
            public string motorcycleStyle;
            public string motorcycleNearestId;
            public bool motorcycleMounted;
            public float motorcycleRiddenMeters;
            public float motorcycleMaxLeanDegrees;
            public bool motorcycleDismountedToOnFoot;

            public bool bicyclePassed;
            public string bicycleStyle;
            public string bicycleNearestId;
            public bool bicycleMounted;
            public float bicycleRiddenMeters;
            public float bicycleCrankRotatedDegrees;
            public bool bicycleDismountedToOnFoot;
        }

        /// <summary>
        /// Waits in simulated Unity game-time (Time.time), NOT wall-clock EditorApplication.timeSinceStartup,
        /// so headless batchmode frame-time variations never starve walking or animation durations.
        /// </summary>
        private static IEnumerator Tur2WaitSim(float simSeconds)
        {
            float end = Time.time + simSeconds;
            while (Time.time < end)
                yield return null;
        }

        private static Vector3 Tur2Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 3.0f, Vector3.down, out RaycastHit hit, 8.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return new Vector3(p.x, hit.point.y + 0.08f, p.z);
            return p;
        }

        private static string Tur2Fmt(Vector3 v) =>
            string.Format(CultureInfo.InvariantCulture, "({0:F2}, {1:F2}, {2:F2})", v.x, v.y, v.z);

        private static Vector2 Tur2ComputeStickToward(Vector3 worldTarget)
        {
            Vector3 pos = Mode.ActiveWorldPosition;
            Vector3 flat = new Vector3(worldTarget.x - pos.x, 0f, worldTarget.z - pos.z);
            if (flat.sqrMagnitude < 0.0001f) return Vector2.zero;
            Vector3 dir = flat.normalized;

            ThirdPersonCameraRig rig = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCameraRig>();
            Vector3 camFwd = rig != null ? rig.FlatForward : (Camera.main != null ? Camera.main.transform.forward : Vector3.forward);
            Vector3 camRight = rig != null ? rig.FlatRight : (Camera.main != null ? Camera.main.transform.right : Vector3.right);
            camFwd.y = 0f;
            camRight.y = 0f;
            if (camFwd.sqrMagnitude < 0.001f) camFwd = Vector3.forward; else camFwd.Normalize();
            if (camRight.sqrMagnitude < 0.001f) camRight = Vector3.right; else camRight.Normalize();

            Vector2 stick = new Vector2(Vector3.Dot(dir, camRight), Vector3.Dot(dir, camFwd));
            return stick.sqrMagnitude > 0.0001f ? stick.normalized : Vector2.zero;
        }

        private static bool Tur2IsActionPlaying()
        {
            if (Mode == null || Mode.FootController == null) return false;
            var pa = Mode.FootController.GetComponent<PlayerActionAnimator>();
            var ca = Mode.FootController.GetComponent<PlayerConsumeAnimator>();
            bool act = pa != null && Equals(Priv(pa, "IsPlaying"), true);
            bool con = ca != null && Equals(Priv(ca, "IsPlaying"), true);
            return act || con;
        }

        private static IEnumerator Tur2WaitForMovementReady(float maxSimSec = 8f)
        {
            CarryableProp.DropHeldPropIfAny();
            float end = Time.time + maxSimSec;
            while (Time.time < end)
            {
                bool busy = Tur2IsActionPlaying() || Equals(Priv(Mode.FootController, "_movementEnabled"), false) || Mode.IsModalLocked;
                if (!busy) break;
                yield return null;
            }
            if (Equals(Priv(Mode.FootController, "_movementEnabled"), false))
            {
                Mode.FootController.SetMovementEnabled(true);
            }
            CarryableProp.DropHeldPropIfAny();
        }

        private static IEnumerator Tur2WalkWithInput(Vector3 targetWorld, float stopDist, float simTimeoutSec, Action<float> addDistance, bool sprint = false)
        {
            yield return Tur2WaitForMovementReady();
            Mode.FootController.SetCrouching(false);
            Hub.SetTouchSprint(sprint);

            float end = Time.time + simTimeoutSec;
            Vector3 prev = Mode.ActiveWorldPosition;
            float walked = 0f;
            while (Time.time < end)
            {
                Vector3 cur = Mode.ActiveWorldPosition;
                walked += Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(cur.x, cur.z));
                prev = cur;

                Vector3 delta = new Vector3(targetWorld.x - cur.x, 0f, targetWorld.z - cur.z);
                if (delta.magnitude <= stopDist)
                    break;

                Hub.SetTouchMove(Tur2ComputeStickToward(targetWorld));
                yield return null;
            }
            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);
            yield return Tur2WaitSim(0.35f);
            Vector3 endPos = Mode.ActiveWorldPosition;
            walked += Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(endPos.x, endPos.z));
            addDistance?.Invoke(walked);
        }

        private static IEnumerator Tur2FaceWithMicroInput(Vector3 lookAtWorld, float pulseSimSec = 0.28f)
        {
            float end = Time.time + pulseSimSec;
            while (Time.time < end)
            {
                Vector2 stick = Tur2ComputeStickToward(lookAtWorld);
                if (stick.sqrMagnitude < 0.001f) break;
                Hub.SetTouchMove(stick);
                yield return null;
            }
            Hub.SetTouchMove(Vector2.zero);
            yield return Tur2WaitSim(0.35f);
        }

        private sealed class Tur2ControllerHitSpy : MonoBehaviour
        {
            public readonly HashSet<string> WallHits = new HashSet<string>();
            private void OnControllerColliderHit(ControllerColliderHit h)
            {
                if (h.collider == null || Mathf.Abs(h.normal.y) > 0.68f) return;
                string p = h.collider.transform.parent != null ? h.collider.transform.parent.name + "/" + h.collider.name : h.collider.name;
                WallHits.Add($"{p}(L{h.collider.gameObject.layer} {h.collider.GetType().Name} pt={Tur2Fmt(h.point)} n={Tur2Fmt(h.normal)} min={Tur2Fmt(h.collider.bounds.min)} max={Tur2Fmt(h.collider.bounds.max)})");
            }
        }

        private static string Tur2DiagNear(string tag, Vector3 at)
        {
            var trigs = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t != null)
                .Select(t => (t, d: Vector3.Distance(at, t.transform.position)))
                .OrderBy(x => x.d)
                .Take(5)
                .Select(x => $"{x.t.InteractableId}({x.t.Kind},d={x.d:F2},r={x.t.InteractionRadius:F1},en={x.t.isActiveAndEnabled},go={x.t.name})");
            var cols = Physics.OverlapSphere(at + Vector3.up * 0.85f, 0.85f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(c => c != null && !c.transform.IsChildOf(Mode.FootController.transform))
                .Select(c => $"{(c.transform.parent != null ? c.transform.parent.name + "/" : "")}{c.name}[{c.GetType().Name} min={Tur2Fmt(c.bounds.min)} max={Tur2Fmt(c.bounds.max)}]")
                .Take(8);
            return $"[{tag}] pos={Tur2Fmt(at)} fwd={Tur2Fmt(Mode.FootController.transform.forward)} mode={Mode.CurrentMode} modal={Mode.IsModalLocked}({DescribeModal().Trim()}) nearest={(Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "NULL")} touchingCols=[{string.Join("; ", cols)}] closest5=[{string.Join("; ", trigs)}]";
        }

        private static string Tur2DiagDoorwayColliders(Vector3 from, Vector3 to)
        {
            var sb = new StringBuilder();
            foreach (float h in new[] { 0.12f, 0.55f, 1.10f, 1.68f })
            {
                Vector3 a = new Vector3(from.x, from.y + h, from.z);
                Vector3 b = new Vector3(to.x, to.y + h, to.z);
                RaycastHit[] hits = Physics.RaycastAll(a, (b - a).normalized, Vector3.Distance(a, b), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                foreach (var hit in hits.OrderBy(x => x.distance))
                {
                    Collider c = hit.collider;
                    string p = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
                    sb.Append($"h={h:F2}@Z={hit.point.z:F2}:{p}({c.GetType().Name},bMin={Tur2Fmt(c.bounds.min)},bMax={Tur2Fmt(c.bounds.max)}) | ");
                }
            }
            return sb.Length > 0 ? sb.ToString() : "CLEAR";
        }

        private static void Tur2AuditShop58VisualState(Tur2VisualDefectAudit audit)
        {
            Vector3 shopAwningSpot = new Vector3(2.6f, 3.05f, 5.05f);
            bool dupAwning = false;
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t != null && t.name.Contains("ShopAwning") && Vector3.Distance(t.position, shopAwningSpot) < 2.5f)
                {
                    if (t.GetComponentsInChildren<MeshRenderer>(false).Any(r => r.enabled))
                    {
                        dupAwning = true;
                        break;
                    }
                }
            }
            audit.duplicateRuntimeAwningPresent = dupAwning;

            GameObject shop58 = GameObject.Find("Selman_No58_OrangeShop_ArchGate");
            if (shop58 != null)
            {
                Transform vitrin = shop58.transform.Find("Bakkal_VitrinFront");
                audit.legacyVitrinFrontVisible = vitrin != null && vitrin.GetComponentsInChildren<MeshRenderer>(false).Any(r => r.enabled);

                Canvas signCanvas = shop58.GetComponentsInChildren<Canvas>(true).FirstOrDefault(c => c.name.StartsWith("SignText_", StringComparison.Ordinal));
                if (signCanvas != null)
                {
                    audit.signboardCanvasWorldY = signCanvas.transform.position.y;
                    audit.signboardElevatedAboveDoor = signCanvas.transform.position.y > 2.4f && signCanvas.enabled && signCanvas.gameObject.activeInHierarchy;
                }
            }

            GameObject atm = GameObject.Find("Selman_ATM_1");
            if (atm != null)
            {
                Transform wkAtm = atm.GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name.StartsWith("WK_Istanbul_ATM", StringComparison.Ordinal));
                Transform activeAtm = wkAtm != null ? wkAtm : atm.transform;
                audit.atmActiveMeshName = activeAtm.name;
                // In WorldKit props.py, front faces +Y in Blender -> +Z in local mesh space -> activeAtm.forward in world space!
                // Because Selman Sokağı is south (-Z world) of Selman_ATM_1 at Z=+5.35, an ATM facing the street has activeAtm.forward == Vector3.back (-Z), so Dot(forward, back) == +1.0 ONLY when activeAtm.forward points -Z!
                // Wait: let's measure Dot(activeAtm.TransformDirection(Vector3.forward), Vector3.back) AND inspect localEulerAngles!
                audit.atmForwardSouthDot = Vector3.Dot(activeAtm.forward, Vector3.back);
                Light glow = atm.GetComponentsInChildren<Light>(true).FirstOrDefault();
                audit.atmNightLightBaseIntensity = glow != null ? glow.intensity : 0f;
            }
        }

        private static IEnumerator Tur2CaptureGameplayShot(string dir, string shotName, Vector3 eye, Vector3 look, float fov, float hour, StringBuilder csv)
        {
            DayNightCycle.Instance?.SetTimeOfDay(hour);
            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            UrpRealismLightingOverhaul.Instance?.ForceRefreshProbesNear(eye, synchronous: true);
            yield return Tur2WaitSim(0.6f);

            Camera cam = Camera.main;
            if (cam == null) yield break;

            // Preserve RenderMode.WorldSpace shop signs while hiding HUD overlays!
            Canvas[] hud = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c != null && c.enabled && c.renderMode != RenderMode.WorldSpace)
                .ToArray();
            foreach (Canvas c in hud) c.enabled = false;

            Vector3 prevPos = cam.transform.position;
            Quaternion prevRot = cam.transform.rotation;
            float prevFov = cam.fieldOfView;

            Behaviour[] follow = cam.GetComponents<MonoBehaviour>()
                .Where(m => m != null && m.enabled && !m.GetType().Name.Contains("AdditionalCameraData"))
                .ToArray<Behaviour>();
            foreach (Behaviour b in follow) b.enabled = false;

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            RenderTexture prevRt = cam.targetTexture;
            cam.targetTexture = rt;
            cam.fieldOfView = fov;

            var watch = new Stopwatch();
            double bestMs = double.MaxValue;
            ProfilerRecorder[] rec = ArtCounters.Select(n => ProfilerRecorder.StartNew(ProfilerCategory.Render, n, 24)).ToArray();
            for (int i = 0; i < 24; i++)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(look);
                watch.Restart();
                cam.Render();
                watch.Stop();
                bestMs = Math.Min(bestMs, watch.Elapsed.TotalMilliseconds);
                yield return null;
            }
            long[] c6 = rec.Select(ArtMax).ToArray();
            foreach (ProfilerRecorder r in rec) r.Dispose();

            cam.transform.position = eye;
            cam.transform.LookAt(look);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, shotName + ".jpg"), tex.EncodeToJPG(92));
            UnityEngine.Object.Destroy(tex);

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            float[] cull = cam.layerCullDistances;
            int visible = 0;
            long visTris = 0;
            var mats = new HashSet<Material>();
            HashSet<Renderer> lodHidden = ArtHiddenByLod(cam);
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lodHidden.Contains(r)) continue;
                if (!r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                float limit = cull[r.gameObject.layer] > 0f ? cull[r.gameObject.layer] : cam.farClipPlane;
                if (Vector3.Distance(r.bounds.ClosestPoint(cam.transform.position), cam.transform.position) > limit) continue;
                visible++;
                foreach (Material m in r.sharedMaterials) if (m != null) mats.Add(m);
                Mesh mesh = ArtMeshOf(r);
                if (mesh != null) visTris += ArtTris(mesh);
            }

            csv?.AppendLine(string.Join(",",
                shotName,
                "Apple_M5_Desktop_Editor_Batchmode",
                hour.ToString("F1", CultureInfo.InvariantCulture),
                fov.ToString("F0", CultureInfo.InvariantCulture),
                bestMs.ToString("F2", CultureInfo.InvariantCulture),
                c6[0], c6[1], c6[2], c6[3], c6[4], c6[5],
                visible, visTris, mats.Count));

            cam.targetTexture = prevRt;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            cam.transform.SetPositionAndRotation(prevPos, prevRot);
            cam.fieldOfView = prevFov;
            foreach (Behaviour b in follow) if (b != null) b.enabled = true;
            foreach (Canvas c in hud) if (c != null) c.enabled = true;
        }

        private static IEnumerator Play_tur2qa()
        {
            _context = "tur2qa_boot";
            string variant = Arg("-tur2Variant", "baseline");
            string outJson = Arg("-tur2Out", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "tur2_interactions.json"));
            string shotsDir = Arg("-tur2ShotsDir", "");
            bool runRound2 = Arg("-tur2Round2", "0") == "1";

            var report = new Tur2QaReport
            {
                variant = variant,
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                round2Included = runRound2
            };

            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(1.0f);

            if (Mode == null || Mode.FootController == null || Hub == null)
            {
                report.passed = false;
                report.failureReasons.Add("PlayerModeController or InputHub unavailable after boot.");
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                yield break;
            }

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null)
            {
                gpm.ApplyTier(GraphicsTier.High, false);
                report.graphicsTier = "High";
            }
            else
            {
                report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];
            }

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.hasVehicleKeys = true;
            }

            var statusMessages = new List<string>();
            Action<string> onStatus = msg =>
            {
                if (!string.IsNullOrEmpty(msg))
                    statusMessages.Add(msg.Replace('\n', ' ').Trim());
            };
            Mode.OnStatusMessage += onStatus;

            if (Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.TeleportAndReset(new Vector3(18.0f, 0.62f, -1.8f), Quaternion.Euler(0f, 90f, 0f));
                Mode.PlayerSedan.SetFuel(0.95f);
            }
            yield return Tur2WaitSim(0.8f);
            Mode.RefreshInteractablesCache();

            Tur2AuditShop58VisualState(report.shop58SceneAudit);

            // =========================================================================
            // 1. REAL PLAYER WALK-IN TO SHOP 58 -> KASA -> SHELF ITEM -> PAID CHECKOUT
            // =========================================================================
            _context = "tur2_shop58_walkin";
            GameObject shop58 = GameObject.Find("Selman_No58_OrangeShop_ArchGate");
            if (shop58 == null)
            {
                report.failureReasons.Add("Selman_No58_OrangeShop_ArchGate not found in scene.");
            }
            else
            {
                Transform kasaTf = shop58.transform.Find("Bakkal_KasaBandi");
                PlayerShoppingCart.GetOrCreate(Mode)?.ClearCart(silent: true);
                CarryableProp.DropHeldPropIfAny();
                SetMoney(250);
                PlayerNeedsController.Instance?.SetEnergy(60f);

                Vector3 streetOutside = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.05f, 3.10f)));
                Vector3 aisleEntry = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.09f, -1.10f)));
                Vector3 kasaCustomerSpot = Tur2Ground(shop58.transform.TransformPoint(new Vector3(2.45f, 0.09f, -0.58f)));

                Mode.FootController.TeleportTo(
                    streetOutside,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(aisleEntry - streetOutside, Vector3.up).normalized));
                yield return Tur2WaitSim(0.8f);
                Mode.RefreshInteractablesCache();

                report.shop58.startStreetPos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.diagnostics.Add("DoorwayRay: " + Tur2DiagDoorwayColliders(streetOutside, aisleEntry));
                var hitSpy = Mode.FootController.gameObject.GetComponent<Tur2ControllerHitSpy>() ?? Mode.FootController.gameObject.AddComponent<Tur2ControllerHitSpy>();
                hitSpy.WallHits.Clear();
                float shopWalked = 0f;

                // Walk via InputHub.SetTouchMove straight across doorway threshold into Shop 58 aisle
                yield return Tur2WalkWithInput(aisleEntry, 0.30f, 8.0f, d => shopWalked += d);
                report.shop58.insideAislePos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.diagnostics.Add("DoorwayWallHits: " + string.Join(" | ", hitSpy.WallHits));
                report.diagnostics.Add(Tur2DiagNear("after_aisleEntry", Mode.ActiveWorldPosition));
                report.shop58.crossedThresholdInward = Mode.ActiveWorldPosition.z > 6.95f;

                // Walk to customer side of Bakkal_KasaBandi and turn toward counter with touch input
                yield return Tur2WalkWithInput(kasaCustomerSpot, 0.28f, 6.0f, d => shopWalked += d);
                if (kasaTf != null)
                    yield return Tur2FaceWithMicroInput(kasaTf.position, 0.25f);

                report.shop58.kasaCustomerPos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.diagnostics.Add(Tur2DiagNear("at_kasa_empty", Mode.ActiveWorldPosition));
                InteractableTrigger nearEmpty = Mode.NearestInteractable;
                if (nearEmpty != null)
                {
                    report.shop58.emptyHandedNearestId = nearEmpty.InteractableId;
                    report.shop58.emptyHandedPromptKey = nearEmpty.PromptLocalizationKey;
                    report.shop58.emptyHandedPromptText = nearEmpty.GetLocalizedPrompt();
                    report.shop58.emptyHandedPromptSeen =
                        nearEmpty.transform.IsChildOf(shop58.transform) &&
                        nearEmpty.Kind == InteractableKind.ShopCounter &&
                        nearEmpty.InteractableId == "shop_bakkal";
                }

                if (report.shop58.emptyHandedPromptSeen)
                {
                    statusMessages.Clear();
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(0.8f);
                    report.shop58.emptyHandedStatusMessage = statusMessages.LastOrDefault() ?? "";
                    report.shop58.emptyHandedResponseOk = report.shop58.emptyHandedStatusMessage.Length > 0;
                }

                // Walk across open shop aisle to Bakkal_ShelfSideL, pick up a physical product, and pay at kasa!
                Transform shelfL = shop58.transform.Find("Bakkal_ShelfSideL");
                PhysicalShopItem targetItem = shelfL != null
                    ? shelfL.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault()
                    : shop58.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault();

                if (targetItem != null && report.shop58.crossedThresholdInward)
                {
                    Vector3 midAisle = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.35f, 0.09f, -1.65f)));
                    Vector3 shelfStand = Tur2Ground(shop58.transform.TransformPoint(new Vector3(5.65f, 0.09f, -3.00f)));
                    yield return Tur2WalkWithInput(midAisle, 0.32f, 6.0f, d => shopWalked += d);
                    yield return Tur2WalkWithInput(shelfStand, 0.30f, 6.0f, d => shopWalked += d);
                    yield return Tur2FaceWithMicroInput(targetItem.transform.position, 0.26f);

                    InteractableTrigger nearShelf = Mode.NearestInteractable;
                    if (nearShelf != null)
                    {
                        report.shop58.shelfItemNearestId = nearShelf.InteractableId;
                        report.shop58.shelfItemPromptText = nearShelf.GetLocalizedPrompt();
                        report.shop58.shelfItemPromptSeen =
                            nearShelf.transform.IsChildOf(shop58.transform) &&
                            nearShelf.Kind == InteractableKind.ShopItem;
                    }

                    if (report.shop58.shelfItemPromptSeen)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.6f);
                        yield return Tur2WaitForMovementReady(6f);
                        report.shop58.cartActiveAfterPickup = PlayerShoppingCart.HasActiveItems;
                    }

                    // Walk back across aisle to Bakkal_KasaBandi to pay at checkout
                    yield return Tur2WalkWithInput(midAisle, 0.32f, 6.0f, d => shopWalked += d);
                    yield return Tur2WalkWithInput(kasaCustomerSpot, 0.28f, 6.0f, d => shopWalked += d);
                    if (kasaTf != null)
                        yield return Tur2FaceWithMicroInput(kasaTf.position, 0.25f);

                    InteractableTrigger nearCheckout = Mode.NearestInteractable;
                    if (nearCheckout != null)
                    {
                        report.shop58.checkoutNearestId = nearCheckout.InteractableId;
                        report.shop58.checkoutPromptText = nearCheckout.GetLocalizedPrompt();
                        report.shop58.checkoutPromptSeen =
                            nearCheckout.transform.IsChildOf(shop58.transform) &&
                            nearCheckout.Kind == InteractableKind.ShopCounter &&
                            nearCheckout.InteractableId == "shop_bakkal" &&
                            (report.shop58.checkoutPromptText.Contains("Kasada Öde") || report.shop58.checkoutPromptText.Contains("Pay at Checkout"));
                    }

                    if (report.shop58.checkoutPromptSeen)
                    {
                        report.shop58.moneyBeforeCheckout = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                        Hub.TriggerTouchInteract();

                        float waitEnd = Time.time + 7.5f;
                        while (Time.time < waitEnd)
                        {
                            yield return null;
                            if (!PlayerShoppingCart.HasActiveItems && !Tur2IsActionPlaying() &&
                                (SaveManager.Instance != null && SaveManager.Instance.Data.money < report.shop58.moneyBeforeCheckout))
                                break;
                        }
                        yield return Tur2WaitForMovementReady(8f);

                        report.shop58.moneyAfterCheckout = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                        report.shop58.checkoutPaid = report.shop58.moneyAfterCheckout < report.shop58.moneyBeforeCheckout;
                        report.shop58.cartClearedAfterCheckout = !PlayerShoppingCart.HasActiveItems;
                    }
                }

                // Walk back out through Shop 58 doorway threshold onto Selman Sokağı sidewalk
                yield return Tur2WalkWithInput(aisleEntry, 0.34f, 6.0f, d => shopWalked += d);
                yield return Tur2WalkWithInput(streetOutside, 0.35f, 8.0f, d => shopWalked += d);
                report.shop58.endStreetPos = Tur2Fmt(Mode.ActiveWorldPosition);
                report.shop58.crossedThresholdOutward = Mode.ActiveWorldPosition.z < 5.00f;
                report.shop58.totalWalkedMeters = shopWalked;

                report.shop58.passed =
                    report.shop58.crossedThresholdInward &&
                    report.shop58.emptyHandedPromptSeen &&
                    report.shop58.emptyHandedResponseOk &&
                    report.shop58.shelfItemPromptSeen &&
                    report.shop58.cartActiveAfterPickup &&
                    report.shop58.checkoutPromptSeen &&
                    report.shop58.checkoutPaid &&
                    report.shop58.cartClearedAfterCheckout &&
                    report.shop58.crossedThresholdOutward;

                if (!report.shop58.passed)
                    report.failureReasons.Add("Shop 58 walk-in kasa/checkout sequence failed one or more assertions.");
            }

            // =========================================================================
            // 2. WALK TO VENDING MACHINE (Selman_Vending_58 / vending_selman_01) & BUY
            // =========================================================================
            _context = "tur2_vending";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            GameObject vendingObj = GameObject.Find("Selman_Vending_58");
            if (vendingObj == null)
            {
                report.failureReasons.Add("Selman_Vending_58 not found in scene.");
            }
            else
            {
                SetMoney(100);
                PlayerNeedsController.Instance?.SetEnergy(65f);
                // Walk out to street lane Z=1.5 to skirt around StoryNPC_SB_npc_sb_murat's auto-trigger ring at (4.5, 4.8), then step onto sidewalk at X=12.2!
                Vector3 curbBypassA = Tur2Ground(new Vector3(0.40f, 0.05f, 1.50f));
                Vector3 curbBypassB = Tur2Ground(new Vector3(12.2f, 0.05f, 1.80f));
                Vector3 vendingStand = Tur2Ground(new Vector3(12.2f, 0.05f, 4.10f));
                float vendWalked = 0f;
                yield return Tur2WalkWithInput(curbBypassA, 0.35f, 5.0f, d => vendWalked += d);
                yield return Tur2WalkWithInput(curbBypassB, 0.35f, 10.0f, d => vendWalked += d);
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2WalkWithInput(vendingStand, 0.28f, 6.0f, d => vendWalked += d);
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2FaceWithMicroInput(vendingObj.transform.position, 0.26f);
                report.vending58.walkedMeters = vendWalked;
                report.diagnostics.Add(Tur2DiagNear("at_vending", Mode.ActiveWorldPosition));

                InteractableTrigger nearVend = Mode.NearestInteractable;
                if (nearVend != null)
                {
                    report.vending58.nearestId = nearVend.InteractableId;
                    report.vending58.promptText = nearVend.GetLocalizedPrompt();
                    report.vending58.promptSeen =
                        nearVend.Kind == InteractableKind.VendingMachine &&
                        nearVend.InteractableId == "vending_selman_01";
                }

                if (report.vending58.promptSeen)
                {
                    report.vending58.moneyBefore = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    report.vending58.energyBefore = PlayerNeedsController.Instance != null ? PlayerNeedsController.Instance.Energy : 0f;
                    statusMessages.Clear();
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(4.2f);
                    yield return Tur2WaitForMovementReady(6f);

                    report.vending58.moneyAfter = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    report.vending58.energyAfter = PlayerNeedsController.Instance != null ? PlayerNeedsController.Instance.Energy : 0f;
                    report.vending58.statusMessage = statusMessages.LastOrDefault() ?? "";
                    report.vending58.purchased =
                        report.vending58.moneyAfter == report.vending58.moneyBefore - 5 &&
                        report.vending58.energyAfter > report.vending58.energyBefore;
                }

                report.vending58.passed = report.vending58.promptSeen && report.vending58.purchased;
                if (!report.vending58.passed)
                    report.failureReasons.Add("Selman_Vending_58 purchase check failed.");
            }

            // =========================================================================
            // 3. WALK TO PLAYER SEDAN (Coach_Classic), ENTER, DRIVE > 6m, BRAKE & EXIT
            // =========================================================================
            _context = "tur2_sedan";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            if (Mode.PlayerSedan == null)
            {
                report.failureReasons.Add("PlayerSedan missing.");
            }
            else
            {
                SedanVehicleController sedan = Mode.PlayerSedan;
                Quaternion sedanRot = Quaternion.Euler(0f, 90f, 0f); // face East (+X) along clear open Selman Sokağı stretch (-24..+6, Z=-1.5)
                Vector3 sedanSpot = SedanVehicleController.FindClearSpot(sedan, new Vector3(-24.0f, 0.40f, -1.5f), sedanRot);
                sedanSpot.y = Tur2Ground(sedanSpot).y + 0.28f;
                sedan.TeleportAndReset(sedanSpot, sedanRot);
                sedan.SetFuel(0.95f);
                yield return Tur2WaitSim(0.8f);
                Mode.RefreshInteractablesCache();

                Vector3 carApproachStart = Tur2Ground(sedan.transform.position - sedan.transform.right * 4.5f - sedan.transform.forward * 1.5f);
                Mode.FootController.TeleportTo(carApproachStart, Quaternion.LookRotation(Vector3.ProjectOnPlane(sedan.transform.position - carApproachStart, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);

                Vector3 driverDoorStand = Tur2Ground(sedan.transform.position - sedan.transform.right * 1.95f);
                float carWalked = 0f;
                yield return Tur2WalkWithInput(driverDoorStand, 0.36f, 14.0f, d => carWalked += d);
                yield return Tur2FaceWithMicroInput(sedan.transform.position, 0.26f);
                report.sedan.walkedMeters = carWalked;
                report.diagnostics.Add(Tur2DiagNear("at_sedan", Mode.ActiveWorldPosition));

                InteractableTrigger nearCar = Mode.NearestInteractable;
                if (nearCar != null)
                {
                    report.sedan.nearestId = nearCar.InteractableId;
                    report.sedan.promptText = nearCar.GetLocalizedPrompt();
                    report.sedan.promptSeen = nearCar.Kind == InteractableKind.PlayerVehicle;
                }

                if (report.sedan.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(2.0f);
                    report.sedan.enteredDriving = Mode.IsDriving && Mode.CurrentVehicle == sedan;
                }

                if (report.sedan.enteredDriving)
                {
                    Vector3 driveStart = sedan.transform.position;
                    float peakDist = 0f;
                    float driveEnd = Time.time + 4.2f;
                    while (Time.time < driveEnd)
                    {
                        Hub.SetTouchGas(true);
                        peakDist = Mathf.Max(peakDist, Vector3.Distance(driveStart, sedan.transform.position));
                        yield return null;
                    }
                    Rigidbody sRb = sedan.GetComponent<Rigidbody>();
                    WheelCollider[] wcs = sedan.GetComponentsInChildren<WheelCollider>(true);
                    string wInfo = string.Join(";", wcs.Select(w => $"{w.name}[g={w.isGrounded},mt={w.motorTorque:F0},bt={w.brakeTorque:F0},rpm={w.rpm:F0}]"));
                    string aheadInfo = string.Join(",", Physics.OverlapBox(sedan.transform.position + sedan.transform.forward * 2.8f + Vector3.up * 0.7f, new Vector3(1.0f, 0.55f, 1.0f), sedan.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => c != null && !c.transform.IsChildOf(sedan.transform))
                        .Select(c => (c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name).Take(5));
                    report.diagnostics.Add($"SedanDriveState: {VehicleState(sedan)} spd={sedan.SpeedKmh:F1} pos={Tur2Fmt(sedan.transform.position)} peakDist={peakDist:F2} rbKin={sRb?.isKinematic} rbSleep={sRb?.IsSleeping()} dmgStall={sedan.GetComponent<VehicleDamageSystem>()?.IsStalled} wheels=[{wInfo}] ahead=[{aheadInfo}]");

                    Hub.SetTouchGas(false);
                    Hub.SetTouchHandbrake(true);
                    float stopEnd = Time.time + 2.5f;
                    while (Time.time < stopEnd && sedan.SpeedKmh > 1.0f)
                        yield return null;
                    Hub.ClearDrivingTouchInputs();
                    report.sedan.drivenMeters = Mathf.Max(peakDist, Vector3.Distance(driveStart, sedan.transform.position));

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.8f);
                    if (Mode.IsDriving)
                    {
                        Mode.TryExitVehicle();
                        yield return Tur2WaitSim(1.2f);
                    }
                    report.sedan.exitedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsDriving;
                }

                report.sedan.passed =
                    report.sedan.promptSeen &&
                    report.sedan.enteredDriving &&
                    report.sedan.drivenMeters > 5.0f &&
                    report.sedan.exitedToOnFoot;

                if (!report.sedan.passed)
                    report.failureReasons.Add("Sedan enter/drive/exit check failed.");
            }

            // =========================================================================
            // 4. OPTIONAL ROUND 2 CHECKS: PARK BENCH + MOTORCYCLE LEAN + BICYCLE CRANK
            // =========================================================================
            if (runRound2)
            {
                _context = "tur2_round2_bench";
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2WaitForMovementReady();
                if (Mode.PlayerSedan != null)
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(34.0f, 0.30f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                SeatInteractable benchSeat = UnityEngine.Object.FindObjectsByType<SeatInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .OrderBy(s => Vector3.Distance(s.transform.position, new Vector3(14.0f, 0f, 5.4f)))
                    .FirstOrDefault(s => !s.IsOccupied);

                if (benchSeat != null)
                {
                    Vector3 seatFront = Tur2Ground(benchSeat.transform.position + Vector3.back * 0.95f);
                    Mode.FootController.TeleportTo(seatFront, Quaternion.LookRotation(Vector3.ProjectOnPlane(benchSeat.transform.position - seatFront, Vector3.up).normalized));
                    yield return Tur2WaitSim(0.7f);
                    report.diagnostics.Add(Tur2DiagNear("at_bench", Mode.ActiveWorldPosition));

                    if (Mode.NearestInteractable != null)
                    {
                        report.round2.benchNearestId = Mode.NearestInteractable.InteractableId;
                        report.round2.benchPromptText = Mode.NearestInteractable.GetLocalizedPrompt();
                    }

                    if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.Seat)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                        report.round2.benchEnteredSeated = Mode.IsSeated && Mode.CurrentMode == ControlMode.Seated;

                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                        report.round2.benchExitedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsSeated;
                    }
                    report.round2.benchPassed = report.round2.benchEnteredSeated && report.round2.benchExitedToOnFoot;
                }
                if (!report.round2.benchPassed)
                    report.failureReasons.Add("Round 2 park bench sit/stand check failed.");

                // Motorcycle ride & cornering lean verification
                _context = "tur2_round2_motorcycle";
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2WaitForMovementReady();
                BicycleController moto = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(b => b.IsMotorcycle && !b.IsTrackSuperbike && !b.name.Contains("MotoGP") && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.Sport)
                    ?? UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.IsMotorcycle && !b.name.Contains("MotoGP"));

                if (moto != null)
                {
                    VehicleRig mRig = moto.GetComponentInChildren<VehicleRig>();
                    report.round2.motorcycleStyle = mRig != null ? mRig.Cycle.ToString() : "Motorcycle";
                    moto.TeleportBike(Tur2Ground(new Vector3(-18.0f, 0.12f, -1.6f)), Quaternion.Euler(0f, 90f, 0f));
                    yield return Tur2WaitSim(0.5f);
                    Mode.RefreshInteractablesCache();

                    Vector3 motoSide = Tur2Ground(moto.transform.position - moto.transform.right * 1.15f);
                    Mode.FootController.TeleportTo(motoSide, Quaternion.LookRotation(Vector3.ProjectOnPlane(moto.transform.position - motoSide, Vector3.up).normalized));
                    yield return Tur2WaitSim(0.7f);
                    report.diagnostics.Add(Tur2DiagNear("at_moto", Mode.ActiveWorldPosition));

                    if (Mode.NearestInteractable != null)
                        report.round2.motorcycleNearestId = Mode.NearestInteractable.InteractableId;

                    if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.Motorcycle)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                        report.round2.motorcycleMounted = Mode.CurrentMode == ControlMode.Cycling && Mode.CurrentBicycle == moto;
                    }

                    if (report.round2.motorcycleMounted)
                    {
                        Vector3 mStart = moto.transform.position;
                        float maxLean = 0f;
                        float t0 = Time.time;
                        while (Time.time - t0 < 3.6f)
                        {
                            float el = Time.time - t0;
                            float steer = el < 1.2f ? 0f : (el < 2.4f ? 1f : -1f);
                            Hub.SetTouchGas(true);
                            Hub.SetTouchSteerRight(steer > 0.2f);
                            Hub.SetTouchSteerLeft(steer < -0.2f);
                            yield return null;
                            maxLean = Mathf.Max(maxLean, Mathf.Abs(moto.CurrentLeanAngle));
                        }
                        Hub.ClearAllTouchInputs();
                        Hub.SetTouchHandbrake(true);
                        float stopEnd = Time.time + 2.5f;
                        while (Time.time < stopEnd && moto.SpeedKmh > 0.8f)
                            yield return null;
                        Hub.ClearAllTouchInputs();

                        report.round2.motorcycleRiddenMeters = Vector3.Distance(mStart, moto.transform.position);
                        report.round2.motorcycleMaxLeanDegrees = maxLean;

                        Hub.TriggerTouchExitVehicle();
                        yield return Tur2WaitSim(1.6f);
                        if (Mode.CurrentMode == ControlMode.Cycling)
                        {
                            Hub.TriggerTouchInteract();
                            yield return Tur2WaitSim(1.4f);
                        }
                        report.round2.motorcycleDismountedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot;
                    }

                    report.round2.motorcyclePassed =
                        report.round2.motorcycleMounted &&
                        report.round2.motorcycleRiddenMeters > 8.0f &&
                        report.round2.motorcycleMaxLeanDegrees > 8.0f &&
                        report.round2.motorcycleDismountedToOnFoot;
                }
                if (!report.round2.motorcyclePassed)
                    report.failureReasons.Add("Round 2 motorcycle mount/ride/lean/dismount check failed.");

                // Bicycle ride & 3D Crank pedal rotation verification
                _context = "tur2_round2_bicycle";
                if (Mode.IsModalLocked) yield return CloseEverything();
                yield return Tur2WaitForMovementReady();
                BicycleController bike = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(b => !b.IsMotorcycle && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.City)
                    ?? UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => !b.IsMotorcycle);

                if (bike != null)
                {
                    VehicleRig bRig = bike.GetComponentInChildren<VehicleRig>();
                    Transform crankTf = bRig != null ? bRig.transform.Find("Crank") : null;
                    report.round2.bicycleStyle = bRig != null ? bRig.Cycle.ToString() : "Bicycle";
                    bike.TeleportBike(Tur2Ground(new Vector3(-18.0f, 0.12f, 1.6f)), Quaternion.Euler(0f, 90f, 0f));
                    yield return Tur2WaitSim(0.5f);
                    Mode.RefreshInteractablesCache();

                    Vector3 bikeSide = Tur2Ground(bike.transform.position + bike.transform.right * 1.10f);
                    Mode.FootController.TeleportTo(bikeSide, Quaternion.LookRotation(Vector3.ProjectOnPlane(bike.transform.position - bikeSide, Vector3.up).normalized));
                    yield return Tur2WaitSim(0.7f);
                    report.diagnostics.Add(Tur2DiagNear("at_bike", Mode.ActiveWorldPosition));

                    if (Mode.NearestInteractable != null)
                        report.round2.bicycleNearestId = Mode.NearestInteractable.InteractableId;

                    if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.Bicycle)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                        report.round2.bicycleMounted = Mode.CurrentMode == ControlMode.Cycling && Mode.CurrentBicycle == bike;
                    }

                    if (report.round2.bicycleMounted)
                    {
                        Vector3 bStart = bike.transform.position;
                        float crankAccum = 0f;
                        Quaternion prevCrankRot = crankTf != null ? crankTf.localRotation : Quaternion.identity;

                        float t0 = Time.time;
                        while (Time.time - t0 < 3.4f)
                        {
                            Hub.SetTouchGas(true);
                            yield return null;
                            if (crankTf != null)
                            {
                                crankAccum += Quaternion.Angle(prevCrankRot, crankTf.localRotation);
                                prevCrankRot = crankTf.localRotation;
                            }
                        }
                        Hub.ClearAllTouchInputs();
                        Hub.SetTouchHandbrake(true);
                        float stopEnd = Time.time + 2.2f;
                        while (Time.time < stopEnd && bike.SpeedKmh > 0.6f)
                            yield return null;
                        Hub.ClearAllTouchInputs();

                        report.round2.bicycleRiddenMeters = Vector3.Distance(bStart, bike.transform.position);
                        report.round2.bicycleCrankRotatedDegrees = crankAccum;

                        Hub.TriggerTouchExitVehicle();
                        yield return Tur2WaitSim(1.6f);
                        if (Mode.CurrentMode == ControlMode.Cycling)
                        {
                            Hub.TriggerTouchInteract();
                            yield return Tur2WaitSim(1.4f);
                        }
                        report.round2.bicycleDismountedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot;
                    }

                    report.round2.bicyclePassed =
                        report.round2.bicycleMounted &&
                        report.round2.bicycleRiddenMeters > 5.0f &&
                        report.round2.bicycleCrankRotatedDegrees > 180.0f &&
                        report.round2.bicycleDismountedToOnFoot;
                }
                if (!report.round2.bicyclePassed)
                    report.failureReasons.Add("Round 2 bicycle mount/pedal-crank/dismount check failed.");
            }

            // =========================================================================
            // 5. OPTIONAL DAY/NIGHT 58° GAMEPLAY CAMERA SCREENSHOTS
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "tur2_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                if (Mode.PlayerSedan != null)
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(7.35f, 0.25f, 2.15f), Quaternion.Euler(0f, -108f, 0f));
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-18.0f, 0.1f, -2.0f)), Quaternion.identity);
                yield return Tur2WaitSim(0.6f);

                Vector3 trioEye = new Vector3(5.60f, 2.35f, -3.40f);
                Vector3 trioLook = new Vector3(5.40f, 1.85f, 6.20f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_selman58_trio_day", trioEye, trioLook, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_selman58_trio_night", trioEye, trioLook, 58f, 22f, csv);

                Vector3 shopEye = new Vector3(3.20f, 2.10f, -0.40f);
                Vector3 shopLook = new Vector3(4.20f, 1.95f, 6.30f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_shop58_front_day", shopEye, shopLook, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_shop58_front_night", shopEye, shopLook, 58f, 22f, csv);

                Vector3 atmVendEye = new Vector3(11.50f, 1.85f, 1.15f);
                Vector3 atmVendLook = new Vector3(11.50f, 1.35f, 5.40f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_atm_vending_day", atmVendEye, atmVendLook, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_atm_vending_night", atmVendEye, atmVendLook, 58f, 22f, csv);

                if (runRound2)
                {
                    BicycleController moto = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(b => b.IsMotorcycle && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.Sport)
                        ?? UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.IsMotorcycle);
                    BicycleController bike = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .FirstOrDefault(b => !b.IsMotorcycle && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.City)
                        ?? UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => !b.IsMotorcycle);

                    SeatInteractable nearBench = UnityEngine.Object.FindObjectsByType<SeatInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                        .OrderBy(s => Vector3.Distance(s.transform.position, new Vector3(14.0f, 0f, 5.4f)))
                        .FirstOrDefault();

                    if (nearBench != null)
                    {
                        Vector3 bPos = nearBench.transform.parent != null ? nearBench.transform.parent.position : nearBench.transform.position;
                        Vector3 bFwd = nearBench.transform.parent != null ? nearBench.transform.parent.forward : Vector3.back;
                        if (bFwd.sqrMagnitude < 0.01f) bFwd = Vector3.back;
                        Vector3 benchEye = bPos + bFwd * 2.55f + Vector3.right * 0.65f + Vector3.up * 1.42f;
                        Vector3 benchLook = bPos + Vector3.up * 0.48f;
                        yield return Tur2CaptureGameplayShot(shotsDir, "04_parkbench_day", benchEye, benchLook, 58f, 14f, csv);
                        yield return Tur2CaptureGameplayShot(shotsDir, "04_parkbench_night", benchEye, benchLook, 58f, 22f, csv);
                    }

                    if (moto != null && bike != null)
                    {
                        if (Mode.PlayerSedan != null)
                            Mode.PlayerSedan.TeleportAndReset(new Vector3(28.0f, 0.30f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                        moto.TeleportBike(Tur2Ground(new Vector3(8.20f, 0.12f, 3.10f)), Quaternion.Euler(0f, -122f, 0f));
                        bike.TeleportBike(Tur2Ground(new Vector3(10.65f, 0.12f, 3.25f)), Quaternion.Euler(0f, -128f, 0f));
                        yield return Tur2WaitSim(0.5f);

                        Vector3 twoWheelEye = new Vector3(9.35f, 1.62f, 0.25f);
                        Vector3 twoWheelLook = new Vector3(9.45f, 0.86f, 3.40f);
                        yield return Tur2CaptureGameplayShot(shotsDir, "05_twowheelers_street_day", twoWheelEye, twoWheelLook, 58f, 14f, csv);
                        yield return Tur2CaptureGameplayShot(shotsDir, "05_twowheelers_street_night", twoWheelEye, twoWheelLook, 58f, 22f, csv);

                        Vector3 motoCloseEye = new Vector3(7.05f, 1.08f, 1.65f);
                        Vector3 motoCloseLook = new Vector3(8.20f, 0.62f, 3.10f);
                        yield return Tur2CaptureGameplayShot(shotsDir, "06_motorcycle_detail_day", motoCloseEye, motoCloseLook, 58f, 14f, csv);
                        yield return Tur2CaptureGameplayShot(shotsDir, "06_motorcycle_detail_night", motoCloseEye, motoCloseLook, 58f, 22f, csv);

                        Vector3 bikeCloseEye = new Vector3(9.65f, 1.08f, 1.80f);
                        Vector3 bikeCloseLook = new Vector3(10.65f, 0.62f, 3.25f);
                        yield return Tur2CaptureGameplayShot(shotsDir, "07_bicycle_detail_day", bikeCloseEye, bikeCloseLook, 58f, 14f, csv);
                        yield return Tur2CaptureGameplayShot(shotsDir, "07_bicycle_detail_night", bikeCloseEye, bikeCloseLook, 58f, 22f, csv);

                        // Active cornering lean shot on motorcycle (in simulation frames!)
                        Mode.FootController.TeleportTo(Tur2Ground(moto.transform.position - moto.transform.right * 1.15f), Quaternion.identity);
                        yield return Tur2WaitSim(0.4f);
                        moto.Mount(Mode.FootController);
                        yield return Tur2WaitSim(0.8f);
                        moto.TeleportBike(Tur2Ground(new Vector3(-12.0f, 0.12f, -1.6f)), Quaternion.Euler(0f, 90f, 0f));
                        float leanT0 = Time.time;
                        while (Time.time - leanT0 < 1.8f)
                        {
                            bool turn = (Time.time - leanT0) > 0.7f;
                            Hub.SetTouchGas(true);
                            Hub.SetTouchSteerRight(turn);
                            yield return null;
                        }
                        Vector3 mPos = moto.transform.position;
                        Vector3 mFwd = moto.transform.forward;
                        Vector3 leanEye = mPos - mFwd * 3.4f + moto.transform.right * 1.1f + Vector3.up * 1.38f;
                        Vector3 leanLook = mPos + Vector3.up * 0.78f;
                        yield return Tur2CaptureGameplayShot(shotsDir, "08_motorcycle_active_lean_day", leanEye, leanLook, 58f, 14f, csv);
                        Hub.ClearAllTouchInputs();
                        Hub.TriggerTouchExitVehicle();
                        yield return Tur2WaitSim(1.0f);
                    }
                }

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            Mode.OnStatusMessage -= onStatus;

            report.passed =
                report.shop58.passed &&
                report.vending58.passed &&
                report.sedan.passed &&
                (!runRound2 || (report.round2.benchPassed && report.round2.motorcyclePassed && report.round2.bicyclePassed));

            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[Tur2Qa] variant={variant} passed={report.passed} out={outJson} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
