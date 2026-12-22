using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Gentle conveyor-style escalator boost when walking on a mall escalator ramp.
    /// Automatically determines ascent or descent based on the player's facing direction!
    /// </summary>
    public sealed class MallEscalatorZone : MonoBehaviour
    {
        public Vector3 UpDirection = Vector3.forward;
        public float AssistSpeed = 1.65f;

        private void OnTriggerStay(Collider other)
        {
            if (other == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.CurrentMode != ControlMode.OnFoot || mode.IsModalLocked) return;

            CharacterController cc = other.GetComponentInParent<CharacterController>();
            if (cc == null || !cc.enabled || mode.FootController == null) return;
            if (cc.transform != mode.FootController.transform) return;

            Vector3 flatForward = mode.FootController.transform.forward;
            flatForward.y = 0f;
            Vector3 flatUp = new Vector3(UpDirection.x, 0f, UpDirection.z);
            float dirSign = Vector3.Dot(flatForward.normalized, flatUp.normalized) >= -0.15f ? 1f : -1f;

            cc.Move(UpDirection * (dirSign * AssistSpeed * Time.deltaTime));
        }
    }

    /// <summary>
    /// Working 5-level panoramic glass elevator inside Hamidiye Atlas AVM.
    /// Smoothly animates the illuminated glass cabin between levels 0..4 and carries the player safely.
    /// </summary>
    public sealed class MallElevatorController : MonoBehaviour
    {
        public Transform CabinTransform;
        public float[] FloorHeights = { 0f, 4.6f, 9.2f, 13.8f, 18.4f };
        public Vector3 LandingOffsetLocal = new Vector3(0f, 0.08f, 2.55f);

        private int _currentFloor;
        private bool _isMoving;

        public int CurrentFloor => _currentFloor;
        public bool IsMoving => _isMoving;

        private void OnDestroy()
        {
            if (_isMoving && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
        }

        private float GetFloorY(int floorId)
        {
            if (floorId < 0) return -4.6f;
            return FloorHeights[Mathf.Clamp(floorId, 0, FloorHeights.Length - 1)];
        }

        public void OpenFloorSelector(int calledFromFloor)
        {
            if (_isMoving) return;
            int floor = Mathf.Clamp(calledFromFloor, -1, FloorHeights.Length - 1);
            MallUiPanels.EnsureInstance().ShowElevatorModal(floor, target => TravelToFloor(floor, target));
        }

        public void TravelToFloor(int startFloor, int targetFloor)
        {
            if (_isMoving) return;
            targetFloor = Mathf.Clamp(targetFloor, -1, FloorHeights.Length - 1);
            if (targetFloor == startFloor && _currentFloor == targetFloor)
            {
                bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                string fl = targetFloor < 0 ? "B1" : targetFloor.ToString();
                PlayerModeController.Instance?.RaiseStatusMessage(isEn
                    ? $"You are already on Floor {fl}."
                    : $"Zaten {fl}. kattasın.");
                return;
            }
            StartCoroutine(ElevatorRideRoutine(startFloor, targetFloor));
        }

        private IEnumerator ElevatorRideRoutine(int startFloor, int targetFloor)
        {
            _isMoving = true;
            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            bool carryPlayer = foot != null && mode.CurrentMode == ControlMode.OnFoot;

            if (mode != null) mode.SetModalLock(this, true);
            if (foot != null)
            {
                CarryableProp.DropHeldPropIfAny();
                StreetCatController.CancelActivePet();
                foot.SetMovementEnabled(false);
            }

            GameFeelAudio.PlayUiClick();

            float startY = GetFloorY(startFloor);
            float endY = GetFloorY(targetFloor);
            float distFloors = Mathf.Abs(targetFloor - startFloor);
            float duration = Mathf.Clamp(0.65f + distFloors * 0.45f, 0.75f, 2.35f);

            Vector3 cabinBase = CabinTransform != null ? CabinTransform.position : transform.position;
            Quaternion faceAtrium = Quaternion.Euler(0f, 180f, 0f);
            CharacterController footCc = carryPlayer ? foot.GetComponent<CharacterController>() : null;

            if (CabinTransform != null) CabinTransform.position = new Vector3(cabinBase.x, startY, cabinBase.z);
            if (carryPlayer)
            {
                if (footCc != null) footCc.enabled = false;
                foot.transform.SetPositionAndRotation(new Vector3(cabinBase.x, startY + 0.14f, cabinBase.z), faceAtrium);
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float eased = u * u * (3f - 2f * u);
                float curY = Mathf.Lerp(startY, endY, eased);

                if (CabinTransform != null) CabinTransform.position = new Vector3(cabinBase.x, curY, cabinBase.z);
                if (carryPlayer && foot != null)
                {
                    foot.transform.SetPositionAndRotation(new Vector3(cabinBase.x, curY + 0.14f, cabinBase.z), faceAtrium);
                }
                yield return null;
            }

            _currentFloor = targetFloor;
            if (CabinTransform != null) CabinTransform.position = new Vector3(cabinBase.x, endY, cabinBase.z);

            if (carryPlayer && foot != null)
            {
                if (footCc != null) footCc.enabled = true;
                Vector3 exitWorld = new Vector3(cabinBase.x + LandingOffsetLocal.x, endY + LandingOffsetLocal.y, cabinBase.z + LandingOffsetLocal.z);
                foot.TeleportTo(exitWorld, faceAtrium);
                foot.SetMovementEnabled(true);
            }

            if (mode != null) mode.SetModalLock(this, false);
            GameFeelAudio.PlayCoinChime();

            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            string[] trNames = { "Zemin Kat (Market & Kafeler)", "1. Kat (Moda, Kabin & Teknoloji)", "2. Kat (Yemek Katı)", "3. Kat (Kuzey Perde & Neşe Dünyası)", "4. Kat (Teras Yemek Katı & Kafe)" };
            string[] enNames = { "Ground Floor (Market & Cafes)", "1st Floor (Fashion, Fitting & Tech)", "2nd Floor (Food Court)", "3rd Floor (Kuzey Perde & Neşe Dünyası)", "4th Floor (Rooftop Food Court & Cafe)" };
            string arrived = targetFloor < 0
                ? (isEn ? "B1 Underground Parking Garage" : "B1 Kapalı Otopark")
                : (isEn ? enNames[targetFloor] : trNames[targetFloor]);
            mode?.RaiseStatusMessage(isEn ? $"Arrived: {arrived}" : $"Ulaşıldı: {arrived}");

            _isMoving = false;
        }
    }

    public sealed class MallStrollingShopper
    {
        public string DisplayName;
        public Transform Root;
        public Rigidbody Rb;
        public ProceduralHumanoid Humanoid;
        public Vector3[] LocalWaypoints;
        public int TargetIdx;
        public float Speed;
        public float PauseTimer;
        public float BumpCooldown;
        public float AlertCooldown;
        public Vector3 StumbleVel;
        public Vector3 LastProgressPos;
        public float StuckTimer;
        public bool IsFighter;
        public float Health;
        public float MaxHealth;
        public bool IsKnockedOut;
        public float KnockdownTimer;
        public float HitCooldown;
        public float FightTimer;
        public float PunchCooldown;
        public float PendingPunchTimer;
        public bool PendingPunchHeavy;
        public int PunchCombo;
    }

    public sealed class MallNpcProfile
    {
        public string DisplayName;
        public string RoleTr;
        public string RoleEn;
        public string[] Lines;
    }

    /// <summary>
    /// Central interaction dispatcher, animated mall shopper controller, cinema screen animator,
    /// and distance-based interior culling manager for Hamidiye Atlas AVM.
    /// </summary>
    public sealed class HamidiyeMallInteractionHandler : MonoBehaviour
    {
        public static HamidiyeMallInteractionHandler ActiveInstance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMallStatics() => ActiveInstance = null;

        public Vector3 MallCenter;
        public GameObject InteriorRoot;
        public Transform FountainSpinner;
        public Transform[] EscalatorStepStrips;
        public MallElevatorController Elevator;
        public Material CinemaScreenMaterial;
        public Vector3 CinemaSeatWorldPos;
        public float InteriorActiveRadius = 60f;

        public readonly List<MallStrollingShopper> Strollers = new List<MallStrollingShopper>(16);
        public readonly Dictionary<string, MallNpcProfile> NpcProfiles = new Dictionary<string, MallNpcProfile>(32);

        private Dictionary<string, MallShopCatalog> _catalogs;
        private bool _subscribed;
        private bool _interiorActive = true;
        private float _cullTimer = 0.25f;
        private float _lastArcadePlayTime = -20f;
        private float _lastTelescopeXpTime = -99f;

        private void Awake()
        {
            ActiveInstance = this;
            BuildAllAtlasparkCatalogs();
        }

        private void Start()
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                _subscribed = true;
            }
            NpcWorldAwareness.OnStoreAlarmTriggered += HandleStoreAlarmForShoppers;
        }

        private void OnDestroy()
        {
            NpcWorldAwareness.OnStoreAlarmTriggered -= HandleStoreAlarmForShoppers;
            if (ActiveInstance == this) ActiveInstance = null;
            TurkishCarRadio.SetMallAmbienceActive(false);
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
        }

        private void Update()
        {
            _cullTimer -= Time.deltaTime;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.45f;
                UpdateInteriorCulling();
            }

            if (!_interiorActive) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (FountainSpinner != null)
            {
                FountainSpinner.Rotate(0f, 38f * dt, 0f, Space.Self);
            }

            if (EscalatorStepStrips != null)
            {
                float wave = Mathf.Repeat(Time.time * 0.85f, 1f);
                for (int i = 0; i < EscalatorStepStrips.Length; i++)
                {
                    if (EscalatorStepStrips[i] == null) continue;
                    Vector3 lp = EscalatorStepStrips[i].localPosition;
                    lp.y = 0.08f + Mathf.Sin((wave + i * 0.25f) * Mathf.PI * 2f) * 0.012f;
                    EscalatorStepStrips[i].localPosition = lp;
                }
            }

            // Gently animate the CineAtlas 3D screen glow so the theater always feels alive!
            if (CinemaScreenMaterial != null && CinemaScreenMaterial.HasProperty("_EmissionColor"))
            {
                float h = Mathf.Repeat(Time.time * 0.055f, 1f);
                Color glow = Color.HSVToRGB(0.56f + Mathf.Sin(h * Mathf.PI * 2f) * 0.14f, 0.55f, 0.92f);
                CinemaScreenMaterial.SetColor("_EmissionColor", glow * 1.35f);
            }

            UpdateStrollingShoppers(dt);
        }

        public void OnShopperBumpedByPlayer(int shopperIdx, Vector3 playerPos, Vector3 playerVelocity)
        {
            if (!_interiorActive || shopperIdx < 0 || shopperIdx >= Strollers.Count) return;
            MallStrollingShopper s = Strollers[shopperIdx];
            if (s == null || s.Root == null || s.Humanoid == null || s.BumpCooldown > 0f) return;
            s.BumpCooldown = 2.4f;
            Vector3 away = s.Root.position - playerPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = playerVelocity;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : s.Root.right;
            s.StumbleVel = away * 1.9f;
            s.PauseTimer = Mathf.Max(s.PauseTimer, 1.25f);
            s.Humanoid.PlayStartled(0.62f, playerPos);
            bool en = LocalizationService.IsEnglish;
            NpcSpeechBubbleManager.Say(s.Root, s.DisplayName, en ? "Excuse me! Careful in the corridor!" : "Pardon! AVM koridorunda biraz yavaş!", 2.4f, NpcBubbleMood.Alert, 2.0f);
        }

        private void HandleStoreAlarmForShoppers(Vector3 alarmPos, string storeName)
        {
            if (!_interiorActive) return;
            bool en = LocalizationService.IsEnglish;
            int spoke = 0;
            for (int i = 0; i < Strollers.Count; i++)
            {
                MallStrollingShopper s = Strollers[i];
                if (s == null || s.Root == null || s.AlertCooldown > 0f) continue;
                Vector3 d = alarmPos - s.Root.position;
                if (Mathf.Abs(d.y) > 2.6f) continue;
                d.y = 0f;
                if (d.sqrMagnitude > 22f * 22f) continue;
                s.AlertCooldown = 8f;
                s.PauseTimer = Mathf.Max(s.PauseTimer, 2.4f);
                s.Humanoid?.PlayStartled(0.70f, alarmPos);
                if (spoke < 2)
                {
                    spoke++;
                    NpcSpeechBubbleManager.Say(s.Root, s.DisplayName, en ? "Whoa, the store security alarm went off!" : "Eyvah, mağaza alarmı çaldı!", 2.8f, NpcBubbleMood.Alert, 2.0f);
                }
            }
        }

        public static void CalmAllShoppers()
        {
            if (ActiveInstance == null) return;
            for (int i = 0; i < ActiveInstance.Strollers.Count; i++)
            {
                MallStrollingShopper s = ActiveInstance.Strollers[i];
                if (s == null) continue;
                s.FightTimer = 0f;
                s.PendingPunchTimer = 0f;
            }
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            if (!_interiorActive) return false;
            MallStrollingShopper best = null;
            float maxR = radius + 0.55f;
            float bestSq = maxR * maxR;
            for (int i = 0; i < Strollers.Count; i++)
            {
                MallStrollingShopper s = Strollers[i];
                if (s == null || s.Root == null || s.Humanoid == null || s.HitCooldown > 0f || s.KnockdownTimer > 0f) continue;
                Vector3 p = s.Root.position;
                if (Mathf.Abs(p.y - attackerPos.y) > 1.8f) continue;
                float dSq = ((p + Vector3.up * 1.0f) - strikeCenter).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = s;
                }
            }
            if (best == null) return false;

            if (best.MaxHealth <= 0f)
            {
                best.MaxHealth = best.IsFighter ? 120f : 100f;
                best.Health = best.MaxHealth;
            }

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f) knockDir = best.Root.position - attackerPos;
            knockDir.y = 0f;
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            best.Health = Mathf.Max(0f, best.Health - dmg);
            bool knockedOut = best.Health <= 0f;

            bool en = LocalizationService.IsEnglish;
            string who = string.IsNullOrEmpty(best.DisplayName) ? (en ? "Mall Shopper" : "AVM Ziyaretçisi") : best.DisplayName;

            if (knockedOut)
            {
                const float koDur = 20.0f;
                best.IsKnockedOut = true;
                best.HitCooldown = 1.2f;
                best.KnockdownTimer = koDur;
                best.FightTimer = 0f;
                best.PendingPunchTimer = 0f;
                best.StumbleVel = knockDir * 6.8f;
                best.Root.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid.PlayKnockdown(koDur);

                VisualEffectsManager.SpawnFloatingText(
                    best.Root.position + Vector3.up * 1.65f,
                    en ? "💫 KNOCKED OUT!" : "💫 BAYILDI!",
                    new Color(1.0f, 0.86f, 0.22f),
                    scale: 1.18f,
                    duration: 1.45f);
                GameFeelAudio.SpawnBurst(best.Root.position + Vector3.up * 1.25f, new Color(1.0f, 0.88f, 0.26f), count: 14, spread: 0.65f);
                GameFeelAudio.TriggerHitstop(0.068f, slowScale: 0.18f);

                NpcSpeechBubbleManager.Say(best.Root, who,
                    en ? "😵 Ugh... lights out..." : "😵 Off... gözlerim karardı...", 3.4f, NpcBubbleMood.Alert, 2.0f);
                PlayerModeController.Instance?.RaiseStatusMessage(en ? $"💫 {who} was knocked out!" : $"💫 {who} bayıldı!");
            }
            else
            {
                best.HitCooldown = 0.30f;
                best.StumbleVel = knockDir * 3.8f;
                best.Humanoid.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    best.Root.position + Vector3.up * 1.55f,
                    $"-{Mathf.RoundToInt(dmg)}",
                    new Color(1.0f, 0.68f, 0.28f),
                    scale: 0.88f,
                    duration: 0.65f);

                if (best.IsFighter)
                {
                    best.FightTimer = 10f;
                    best.PunchCooldown = 0.55f;
                    best.PendingPunchTimer = 0f;
                    string line = en ? "Hey! Don't touch me in the mall!" : "Hey! AVM'nin ortasında kime vuruyorsun sen?!";
                    NpcSpeechBubbleManager.Say(best.Root, who, line, 2.8f, NpcBubbleMood.Alert, 2.0f);
                    PlayerModeController.Instance?.RaiseStatusMessage($"{who}: {line}");
                }
                else
                {
                    best.PauseTimer = 0f;
                    string line = en ? "Security! Help!" : "Güvenlik! İmdat!";
                    NpcSpeechBubbleManager.Say(best.Root, who, line, 2.8f, NpcBubbleMood.Alert, 2.0f);
                    PlayerModeController.Instance?.RaiseStatusMessage($"{who}: {line}");
                }
            }
            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                NeighborhoodOffenseKind.AssaultCitizen,
                best.Root.position,
                who,
                repPenalty: 12,
                immediateFineTl: 0,
                heatDelta: 1.15f);
            return true;
        }

        private void UpdateStrollingShoppers(float dt)
        {
            bool modalOpen = PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked;
            bool playerKo = PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut;
            Vector3 playerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.one * 9999f;

            for (int i = 0; i < Strollers.Count; i++)
            {
                MallStrollingShopper s = Strollers[i];
                if (s == null || s.Root == null || s.LocalWaypoints == null || s.LocalWaypoints.Length < 2) continue;

                if (s.HitCooldown > 0f) s.HitCooldown -= dt;
                if (s.BumpCooldown > 0f) s.BumpCooldown -= dt;
                if (s.AlertCooldown > 0f) s.AlertCooldown -= dt;

                if (s.StumbleVel.sqrMagnitude > 0.01f)
                {
                    Vector3 sRef = s.StumbleVel.normalized;
                    float floorY = s.Root.position.y;
                    NpcSmartNavigation.MoveActorSafely(s.Root, s.Rb, s.StumbleVel * dt, ref sRef, false, bodyRadius: 0.28f, clampWorldBounds: false);
                    Vector3 fixY = s.Root.position;
                    fixY.y = floorY;
                    s.Root.position = fixY;
                    s.StumbleVel = Vector3.MoveTowards(s.StumbleVel, Vector3.zero, 10f * dt);
                }

                // Unconscious knockout state inside Atlas AVM
                if (s.KnockdownTimer > 0f)
                {
                    s.KnockdownTimer -= dt;
                    s.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (s.KnockdownTimer <= 0f && s.IsKnockedOut)
                    {
                        s.IsKnockedOut = false;
                        s.Health = s.MaxHealth > 0f ? s.MaxHealth : 100f;
                        s.FightTimer = 0f;
                        s.PendingPunchTimer = 0f;
                    }
                    continue;
                }

                // Retaliating mall shopper fights back!
                if (s.FightTimer > 0f)
                {
                    s.FightTimer -= dt;
                    if (s.PunchCooldown > 0f) s.PunchCooldown -= dt;
                    Vector3 toP = playerPos - s.Root.position;
                    bool sameFloor = Mathf.Abs(toP.y) < 2.2f;
                    toP.y = 0f;
                    float distP = toP.magnitude;

                    if (modalOpen || playerKo || !sameFloor || distP > 14f)
                    {
                        s.FightTimer = 0f;
                        s.PendingPunchTimer = 0f;
                    }
                    else
                    {
                        if (toP.sqrMagnitude > 0.01f)
                        {
                            s.Root.rotation = Quaternion.Slerp(s.Root.rotation, Quaternion.LookRotation(toP.normalized, Vector3.up), dt * 10f);
                        }
                        if (s.PendingPunchTimer > 0f)
                        {
                            s.PendingPunchTimer -= dt;
                            if (s.PendingPunchTimer <= 0f && distP <= 2.25f)
                            {
                                float dmg = s.PendingPunchHeavy ? 18f : 13f;
                                PlayerNeedsController.Instance?.TakeDamage(dmg, s.Root.position, s.DisplayName, s.PendingPunchHeavy);
                            }
                        }
                        if (distP > 1.65f)
                        {
                            Vector3 step = toP.normalized * (3.2f * dt);
                            if (!Physics.Raycast(s.Root.position + Vector3.up * 0.9f, toP.normalized, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                s.Root.position += step;
                                s.Humanoid?.SetLocomotion(3.2f, true, 0f);
                            }
                            else
                            {
                                s.Humanoid?.SetLocomotion(0f, true, 0f);
                            }
                        }
                        else
                        {
                            s.Humanoid?.SetLocomotion(0f, true, 0f);
                            if (s.PunchCooldown <= 0f && s.PendingPunchTimer <= 0f)
                            {
                                int combo = s.PunchCombo % 3;
                                s.PunchCombo++;
                                s.PendingPunchHeavy = combo == 2;
                                s.PunchCooldown = s.PendingPunchHeavy ? 1.4f : 1.05f;
                                s.PendingPunchTimer = 0.16f;
                                s.Humanoid?.PlayCombatMove(combo);
                            }
                        }
                        continue;
                    }
                }

                // Stop politely when player talks nearby or modal is open, with natural eye contact
                Vector3 toPlayer = playerPos - s.Root.position;
                bool sameFloorPlayer = Mathf.Abs(toPlayer.y) < 2.2f;
                float pFlatSq = toPlayer.x * toPlayer.x + toPlayer.z * toPlayer.z;
                if (sameFloorPlayer && pFlatSq < 36f)
                {
                    s.Humanoid?.SetLookAtPoint(true, playerPos + Vector3.up * 1.55f);
                }
                else
                {
                    s.Humanoid?.SetLookAtPoint(false, Vector3.zero);
                }

                bool playerClose = sameFloorPlayer && pFlatSq < 1.85f;
                if (modalOpen || playerClose || s.PauseTimer > 0f)
                {
                    if (s.PauseTimer > 0f) s.PauseTimer -= dt;
                    s.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }

                Vector3 target = s.LocalWaypoints[s.TargetIdx];
                Vector3 delta = target - s.Root.localPosition;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist < 0.45f)
                {
                    s.TargetIdx = (s.TargetIdx + 1) % s.LocalWaypoints.Length;
                    s.PauseTimer = Random.Range(1.2f, 3.2f); // Pause to window-shop!
                    s.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }

                Vector3 worldDir = s.Root.parent != null
                    ? s.Root.parent.TransformDirection(delta / dist)
                    : (delta / dist);
                worldDir.y = 0f;
                if (worldDir.sqrMagnitude > 0.001f) worldDir.Normalize();

                Vector3 smartDir = NpcSmartNavigation.ComputeSmartSteering(s.Root, worldDir, probeDistance: 1.85f, bodyRadius: 0.28f, avoidPlayer: true, avoidNeighbors: false);
                // Separation from other shoppers on the same floor
                for (int j = 0; j < Strollers.Count; j++)
                {
                    if (j == i) continue;
                    MallStrollingShopper other = Strollers[j];
                    if (other == null || other.Root == null) continue;
                    Vector3 away = s.Root.position - other.Root.position;
                    if (Mathf.Abs(away.y) > 2.0f) continue;
                    away.y = 0f;
                    float oSq = away.sqrMagnitude;
                    if (oSq > 0.001f && oSq < 1.25f * 1.25f)
                    {
                        float oD = Mathf.Sqrt(oSq);
                        smartDir += (away / oD) * Mathf.InverseLerp(1.25f, 0.45f, oD);
                    }
                }
                smartDir.y = 0f;
                if (smartDir.sqrMagnitude > 0.001f) smartDir.Normalize();
                else smartDir = worldDir;

                float keepFloorY = s.Root.position.y;
                Vector3 moveRef = smartDir;
                NpcSmartNavigation.MoveActorSafely(s.Root, s.Rb, smartDir * (s.Speed * dt), ref moveRef, false, bodyRadius: 0.28f, clampWorldBounds: false);
                Vector3 clampedPos = s.Root.position;
                clampedPos.y = keepFloorY;
                s.Root.position = clampedPos;

                Quaternion desired = Quaternion.LookRotation(smartDir, Vector3.up);
                s.Root.rotation = Quaternion.Slerp(s.Root.rotation, desired, dt * 6.5f);
                s.Humanoid?.SetLocomotion(s.Speed * 0.55f, true, 0f);

                s.StuckTimer += dt;
                if (s.StuckTimer >= 2.0f)
                {
                    float movedSq = (s.Root.position - s.LastProgressPos).sqrMagnitude;
                    s.LastProgressPos = s.Root.position;
                    s.StuckTimer = 0f;
                    if (movedSq < 0.08f)
                    {
                        s.TargetIdx = (s.TargetIdx + 1) % s.LocalWaypoints.Length;
                    }
                }
            }
        }

        private void UpdateInteriorCulling()
        {
            if (InteriorRoot == null || PlayerModeController.Instance == null) return;
            Vector3 p = PlayerModeController.Instance.ActiveWorldPosition;
            float dx = p.x - MallCenter.x;
            float dz = p.z - MallCenter.z;
            float distSq = dx * dx + dz * dz;

            bool insideMall = Mathf.Abs(dx) < 24.0f && Mathf.Abs(dz) < 22.0f && p.y >= -6.5f && p.y < 23.0f;
            TurkishCarRadio.SetMallAmbienceActive(insideMall);

            float thresh = _interiorActive ? (InteriorActiveRadius + 8f) : InteriorActiveRadius;
            bool shouldBeActive = distSq <= thresh * thresh;
            if (shouldBeActive != _interiorActive)
            {
                _interiorActive = shouldBeActive;
                InteriorRoot.SetActive(_interiorActive);
            }
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            string id = trig.InteractableId;
            if (!id.StartsWith("mall_", System.StringComparison.Ordinal)) return;

            PlayerModeController mode = PlayerModeController.Instance;
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

            // 0. Interactive 3D Fitting Rooms (Try on clothes in front of the mirror!)
            if (id.StartsWith("mall_fitting_", System.StringComparison.Ordinal))
            {
                if (MallFittingRoomSystem.EnsureInstance().TryHandleInteract(id)) return;
            }

            // 0b. Top-Floor & Food-Court Restaurant Order Counters (Order -> Tray -> Sit & Eat!)
            if (id.StartsWith("mall_order_", System.StringComparison.Ordinal))
            {
                if (MallFoodCourtDiningSystem.EnsureInstance().TryHandleInteract(trig)) return;
            }

            // 1. Panoramic Elevator Call Buttons
            if (id.StartsWith("mall_elevator_", System.StringComparison.Ordinal))
            {
                int floor = 0;
                int.TryParse(id.Substring("mall_elevator_".Length), out floor);
                Elevator?.OpenFloorSelector(floor);
                return;
            }

            // 2. Smart Interactive Mall Staff & Strolling Visitors
            if (id.StartsWith("mall_npc_", System.StringComparison.Ordinal))
            {
                MallNpcProfile prof = NpcProfiles.TryGetValue(id, out MallNpcProfile found)
                    ? found
                    : new MallNpcProfile
                    {
                        DisplayName = isEn ? "Kuzey Plaza Mall Visitor" : "Kuzey Plaza AVM Ziyaretçisi",
                        RoleTr = "Kuzey Plaza AVM",
                        RoleEn = "Kuzey Plaza Mall",
                        Lines = new[] { "Kuzey Plaza AVM'nin içi çok güzel olmuş, her katta gezilecek mağaza var!" }
                    };

                ProceduralHumanoid hum = trig.GetComponentInParent<ProceduralHumanoid>();
                Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : trig.transform.position;
                SmartNpcInteractionPanel.EnsureInstance().OpenForLivingNpc(
                    trig.transform, hum, prof.DisplayName, prof.RoleTr, prof.RoleEn, prof.Lines, playerPos);
                return;
            }

            // 3. CineAtlas Movie Theater Ticket Selector + Live Screening!
            if (id == "mall_cinema_watch")
            {
                MallUiPanels.EnsureInstance().ShowCinemaModal(movieIdx => BeginCinemaExperience(movieIdx, isEn));
                return;
            }

            // 4. Ground Floor Info Desk
            if (id == "mall_info_desk")
            {
                GameFeelAudio.PlayUiClick();
                mode?.RaiseStatusMessage(isEn
                    ? "Kuzey Plaza Guide: 0 Market & Çekirdek Kahve · 1 Moda Kıyısı, Devre, Sayfa Kitap · 2 Food Court · 3 Kuzey Perde & Neşe Dünyası · 4 Rooftop!"
                    : "Kuzey Plaza AVM Rehberi: 0 Kuzey Market & Çekirdek Kahve · 1 Moda Kıyısı, Lacivert Denim, Devre, Fincan Ev, Sayfa Kitap · 2 Yemek · 3 Kuzey Perde & Neşe Dünyası · 4 Teras!");
                return;
            }

            // 7. JoyPark 3rd-Floor Arcade Machines (balanced odds + 10s cooldown to prevent infinite cash/XP exploit)
            if (id.StartsWith("mall_arcade_", System.StringComparison.Ordinal))
            {
                if (Time.time - _lastArcadePlayTime < 10f)
                {
                    int waitSec = Mathf.CeilToInt(10f - (Time.time - _lastArcadePlayTime));
                    mode?.RaiseStatusMessage(isEn ? $"Machine resetting ({waitSec}s)!" : $"Oyun makinesi hazırlanıyor ({waitSec} sn)!");
                    return;
                }
                _lastArcadePlayTime = Time.time;

                SaveManager sm = SaveManager.Instance;
                if (sm != null && !sm.TrySpend(10))
                {
                    mode?.RaiseStatusMessage(isEn ? "Need 10 ₺ Neşe Dünyası token!" : "Neşe Dünyası oyun jetonu 10 ₺!");
                    return;
                }

                int roll = Random.Range(0, 100);
                int score, prize, xp;
                if (roll >= 95) { score = Random.Range(9200, 9990); prize = 32; xp = 16; }
                else if (roll >= 80) { score = Random.Range(7400, 9199); prize = 18; xp = 10; }
                else if (roll >= 45) { score = Random.Range(4600, 7399); prize = 10; xp = 6; }
                else { score = Random.Range(1400, 4599); prize = 4; xp = 3; }

                sm?.AddMoney(prize);
                NeighborhoodReputation.AddReputation(xp);
                DailyQuestAndAchievementSystem.RecordNpcChatOrArcade();
                if (prize >= 18) GameFeelAudio.PlayMilestoneFanfare();
                else GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(trig.transform.position + Vector3.up * 1.4f, OurWorldUiKit.AccentGold, 10, 0.55f);
                mode?.RaiseStatusMessage(isEn
                    ? $"Neşe Dünyası Score: {score} pts! Prize Ticket +{prize} ₺ (+{xp} XP)"
                    : $"Neşe Dünyası Skoru: {score} puan! Ödül Bileti +{prize} ₺ (+{xp} XP)");
                return;
            }

            // 8. 4th Floor Rooftop Panoramic Binoculars (60s XP cooldown to prevent spam)
            if (id == "mall_telescope")
            {
                if (Time.time - _lastTelescopeXpTime >= 60f)
                {
                    _lastTelescopeXpTime = Time.time;
                    GameFeelAudio.PlayCoinChime();
                    NeighborhoodReputation.AddReputation(8);
                }
                else
                {
                    GameFeelAudio.PlayUiClick();
                }
                mode?.RaiseStatusMessage(isEn
                    ? "Rooftop Panorama: Emerald Lake shines west, Fatih Clock Tower north, and Çamtepe Farm hills east!"
                    : "Çatı Dürbünü: Batıda Zümrüt Göleti, kuzeyde Fatih Saat Kulesi, doğuda Çamtepe Çiftliği tepeleri görünüyor!");
            }
        }

        private void BeginCinemaExperience(int movieIdx, bool isEn)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            float cinemaFloorY = CinemaSeatWorldPos.y - 0.54f;
            if (foot != null && CinemaSeatWorldPos.sqrMagnitude > 1f)
            {
                foot.SetSeatedState(true);
                foot.transform.SetPositionAndRotation(CinemaSeatWorldPos, Quaternion.Euler(0f, 180f, 0f));
                if (foot.Humanoid != null)
                {
                    foot.Humanoid.SetSitting(true, driving: false);
                    foot.Humanoid.SetSeatContact(cinemaFloorY, 1f);
                }
            }

            MallUiPanels.EnsureInstance().StartCinemaScreening(movieIdx, () =>
            {
                if (foot != null)
                {
                    foot.Humanoid?.SetSitting(false, driving: false);
                    foot.SetSeatedState(false);
                    foot.TeleportTo(new Vector3(CinemaSeatWorldPos.x, cinemaFloorY + 0.06f, CinemaSeatWorldPos.z + 1.45f), Quaternion.identity);
                    foot.SetMovementEnabled(mode == null || !mode.IsModalLocked);
                }

                float energy = movieIdx == 1 ? 50f : 45f;
                int xp = movieIdx == 1 ? 20 : (movieIdx == 2 ? 18 : 15);
                DayNightCycle.Instance?.AdvanceHours(1.5f);
                PlayerNeedsController.Instance?.RestoreEnergy(energy);
                NeighborhoodReputation.AddReputation(xp);
                DailyQuestAndAchievementSystem.RecordNpcChatOrArcade();
                GameFeelAudio.PlayMilestoneFanfare();
                mode?.RaiseStatusMessage(isEn
                    ? $"Movie finished at Kuzey Perde! (+{Mathf.RoundToInt(energy)} Energy · +{xp} XP · +1.5h)"
                    : $"Kuzey Perde seansı bitti! (+{Mathf.RoundToInt(energy)} Enerji · +{xp} Saygınlık · +1.5 saat)");
            });
        }

        // =====================================================================
        // ATLASPARK-INSPIRED INTERACTIVE STORE CATALOGS (16 UNIQUE VENUES!)
        // =====================================================================
        private void BuildAllAtlasparkCatalogs()
        {
            _catalogs = new Dictionary<string, MallShopCatalog>(20);

            // FLOOR 0 — 5M Atlas Market (Migros inspired)
            _catalogs["mall_shop_5m_market"] = new MallShopCatalog
            {
                ShopId = "mall_5m",
                TitleTr = "Kuzey Market · Hipermarket",
                TitleEn = "Kuzey Market · Hypermarket",
                SubtitleTr = "Zemin Kat · Taze meyve, içecek, atıştırmalık ve bahçe tohumu",
                SubtitleEn = "Ground Floor · Fresh produce, cold drinks, snacks & garden seeds",
                AccentColor = new Color(0.95f, 0.50f, 0.14f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Soğuk Maden Suyu", NameEn = "Sparkling Water", DescTr = "+16 Enerji · Ferahlatıcı", DescEn = "+16 Energy · Refreshing", Price = 10, EnergyRestore = 16f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.24f, 0.78f, 0.92f) },
                    new MallShopItemDef { NameTr = "Taze Meyve Sepeti", NameEn = "Fresh Fruit Basket", DescTr = "+38 Enerji · +8 Saygınlık", DescEn = "+38 Energy · +8 Reputation", Price = 32, EnergyRestore = 38f, ReputationXp = 8, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.92f, 0.36f, 0.24f) },
                    new MallShopItemDef { NameTr = "Bostan & Çiftlik Paketi", NameEn = "Farm Produce Pack", DescTr = "+2 Domates & +2 Çilek · +10 XP", DescEn = "+2 Tomato & +2 Strawberry · +10 XP", Price = 45, ReputationXp = 10, SpecialUpgradeId = "seed_pack", SwatchColor = new Color(0.26f, 0.72f, 0.34f) },
                    new MallShopItemDef { NameTr = "Aile Piknik Kumanyası", NameEn = "Family Picnic Box", DescTr = "+65 Enerji · +12 Saygınlık", DescEn = "+65 Energy · +12 Reputation", Price = 55, EnergyRestore = 65f, ReputationXp = 12, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.95f, 0.70f, 0.20f) }
                }
            };

            // FLOOR 0 — StarBean Coffee (Starbucks inspired)
            _catalogs["mall_shop_starbean"] = new MallShopCatalog
            {
                ShopId = "mall_starbean",
                TitleTr = "Çekirdek Kahve · Kahve Evi",
                TitleEn = "Çekirdek Coffee House",
                SubtitleTr = "Zemin Kat · Kahveni al, koltuklara oturup yudumla!",
                SubtitleEn = "Ground Floor · Order fresh coffee & relax in the lounge!",
                AccentColor = new Color(0.08f, 0.48f, 0.30f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Caramel Macchiato", NameEn = "Caramel Macchiato", DescTr = "+34 Enerji · Sıcak Bardak", DescEn = "+34 Energy · Hot Cup", Price = 28, EnergyRestore = 34f, ReputationXp = 4, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.76f, 0.50f, 0.24f) },
                    new MallShopItemDef { NameTr = "Iced White Mocha", NameEn = "Iced White Mocha", DescTr = "+30 Enerji · Buzlu Kahve", DescEn = "+30 Energy · Iced Coffee", Price = 26, EnergyRestore = 30f, ReputationXp = 4, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.18f, 0.62f, 0.44f) },
                    new MallShopItemDef { NameTr = "San Sebastian Cheesecake", NameEn = "San Sebastian Cheesecake", DescTr = "+44 Enerji · Akışkan Çikolatalı", DescEn = "+44 Energy · Warm Chocolate", Price = 36, EnergyRestore = 44f, ReputationXp = 6, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.92f, 0.74f, 0.38f) },
                    new MallShopItemDef { NameTr = "Taze Filtre Kahve", NameEn = "Fresh Filter Coffee", DescTr = "+24 Enerji · Sabah Klasiği", DescEn = "+24 Energy · Morning Roast", Price = 20, EnergyRestore = 24f, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.36f, 0.22f, 0.14f) }
                }
            };

            // FLOOR 0 — Kahve Diyarı (Kahve Dünyası inspired)
            _catalogs["mall_shop_kahve_diyari"] = new MallShopCatalog
            {
                ShopId = "mall_kahvediyari",
                TitleTr = "Cezve Keyfi · Kahve & Çikolata",
                TitleEn = "Cezve Keyfi · Turkish Coffee & Chocolate",
                SubtitleTr = "Zemin Kat · Bol köpüklü Türk kahvesi, lokum ve el yapımı çikolata",
                SubtitleEn = "Ground Floor · Authentic Turkish coffee, lokum & artisan chocolate",
                AccentColor = new Color(0.46f, 0.24f, 0.14f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Orta Türk Kahvesi & Lokum", NameEn = "Turkish Coffee & Lokum", DescTr = "+32 Enerji · +6 Saygınlık", DescEn = "+32 Energy · +6 Reputation", Price = 22, EnergyRestore = 32f, ReputationXp = 6, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.62f, 0.38f, 0.20f) },
                    new MallShopItemDef { NameTr = "Antep Fıstıklı Çikolata", NameEn = "Pistachio Chocolate Box", DescTr = "+36 Enerji · +8 Saygınlık", DescEn = "+36 Energy · +8 Reputation", Price = 30, EnergyRestore = 36f, ReputationXp = 8, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.34f, 0.62f, 0.28f) },
                    new MallShopItemDef { NameTr = "Sıcak Çikolata", NameEn = "Rich Hot Chocolate", DescTr = "+30 Enerji · Kış Favorisi", DescEn = "+30 Energy · Cozy Classic", Price = 25, EnergyRestore = 30f, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.48f, 0.24f, 0.16f) },
                    new MallShopItemDef { NameTr = "Fıstıklı Dondurma Külahı", NameEn = "Pistachio Ice Cream Cone", DescTr = "+26 Enerji · Serinletici", DescEn = "+26 Energy · Cool Treat", Price = 20, EnergyRestore = 26f, ConsumeAnim = ConsumeAnimKind.EatIceCream, SwatchColor = new Color(0.58f, 0.84f, 0.44f) }
                }
            };

            // FLOOR 0 — Gratis Beauty & Kozmetik
            _catalogs["mall_shop_gratis"] = new MallShopCatalog
            {
                ShopId = "mall_gratis",
                TitleTr = "Işıltı Güzellik · Kozmetik & Bakım",
                TitleEn = "Işıltı Beauty & Personal Care",
                SubtitleTr = "Zemin Kat · Parfüm, cilt bakımı ve mahalle karizma ürünleri",
                SubtitleEn = "Ground Floor · Perfumes, skincare & neighborhood charm",
                AccentColor = new Color(0.66f, 0.26f, 0.68f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Kuzeyyaka Adası Esintisi Parfüm", NameEn = "Kuzeyyaka Island Breeze Perfume", DescTr = "+25 Saygınlık · +15 Enerji", DescEn = "+25 Reputation · +15 Energy", Price = 55, EnergyRestore = 15f, ReputationXp = 25, SwatchColor = new Color(0.76f, 0.34f, 0.78f) },
                    new MallShopItemDef { NameTr = "Ferahlatıcı Bakım Seti", NameEn = "Fresh Skincare Kit", DescTr = "+20 Enerji · +14 Saygınlık", DescEn = "+20 Energy · +14 Reputation", Price = 38, EnergyRestore = 20f, ReputationXp = 14, SwatchColor = new Color(0.32f, 0.78f, 0.72f) },
                    new MallShopItemDef { NameTr = "Nane & Limon Kolonya", NameEn = "Classic Lemon Cologne", DescTr = "+12 Enerji · +10 Saygınlık", DescEn = "+12 Energy · +10 Reputation", Price = 20, EnergyRestore = 12f, ReputationXp = 10, SwatchColor = new Color(0.95f, 0.82f, 0.26f) },
                    new MallShopItemDef { NameTr = "Hediye Kozmetik Kutusu", NameEn = "Deluxe Gift Box", DescTr = "+38 Saygınlık · Mahalle Yıldızı", DescEn = "+38 Reputation · Local Star", Price = 75, ReputationXp = 38, SwatchColor = new Color(0.92f, 0.42f, 0.56f) }
                }
            };

            // FLOOR 0 — Atasun Optik & Aksesuar
            _catalogs["mall_shop_optik"] = new MallShopCatalog
            {
                ShopId = "mall_optik",
                TitleTr = "Atlas Optik & Saat",
                TitleEn = "Atlas Optics & Watches",
                SubtitleTr = "Zemin Kat · Güneş gözlüğü ve şık kol saatleri",
                SubtitleEn = "Ground Floor · Designer sunglasses & wristwatches",
                AccentColor = new Color(0.16f, 0.52f, 0.78f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Polarize Güneş Gözlüğü", NameEn = "Polarized Sunglasses", DescTr = "3D Gözlük Takılır! · +28 Saygınlık", DescEn = "Equips 3D Sunglasses! · +28 Reputation", Price = 60, ReputationXp = 28, SpecialUpgradeId = "sunglasses", SwatchColor = new Color(0.18f, 0.56f, 0.84f) },
                    new MallShopItemDef { NameTr = "Klasik Çelik Saat", NameEn = "Classic Steel Watch", DescTr = "+45 Saygınlık · Prestij", DescEn = "+45 Reputation · Prestige", Price = 95, ReputationXp = 45, SwatchColor = new Color(0.86f, 0.70f, 0.26f) }
                }
            };

            // FLOOR 0 — Eczane Atlas
            _catalogs["mall_shop_eczane"] = new MallShopCatalog
            {
                ShopId = "mall_eczane",
                TitleTr = "Eczane Atlas · Sağlık & Vitamin",
                TitleEn = "Atlas Pharmacy & Wellness",
                SubtitleTr = "Zemin Kat · Anında enerji yenileyen vitamin ve sağlık destekleri",
                SubtitleEn = "Ground Floor · Instant energy vitamins & wellness packs",
                AccentColor = new Color(0.86f, 0.18f, 0.20f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "C Vitamini & Elektrolit", NameEn = "Vitamin C & Electrolytes", DescTr = "+55 Enerji · Anında Canlanma", DescEn = "+55 Energy · Fast Boost", Price = 25, EnergyRestore = 55f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.96f, 0.62f, 0.16f) },
                    new MallShopItemDef { NameTr = "Tam Enerji Multivitamin", NameEn = "Full-Recovery Multivitamin", DescTr = "+100 Tam Enerji Yenileme!", DescEn = "+100 Full Energy Restore!", Price = 42, EnergyRestore = 100f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.88f, 0.22f, 0.24f) }
                }
            };

            // FLOOR 0 — Mado & Waffle Stop Kiosk
            _catalogs["mall_shop_waffle"] = new MallShopCatalog
            {
                ShopId = "mall_waffle",
                TitleTr = "Dondurma & Waffle Stop · Atrium",
                TitleEn = "Ice Cream & Waffle Stop · Atrium",
                SubtitleTr = "Zemin Kat · Maraş dondurması ve bol meyveli sıcak waffle",
                SubtitleEn = "Ground Floor · Traditional Maraş ice cream & Belgian waffles",
                AccentColor = new Color(0.92f, 0.44f, 0.56f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Maraş Kesme Dondurma", NameEn = "Maraş Traditional Ice Cream", DescTr = "+30 Enerji · 3 Top", DescEn = "+30 Energy · 3 Scoops", Price = 24, EnergyRestore = 30f, ConsumeAnim = ConsumeAnimKind.EatIceCream, SwatchColor = new Color(0.96f, 0.88f, 0.72f) },
                    new MallShopItemDef { NameTr = "Çilekli & Fıstıklı Waffle", NameEn = "Strawberry Pistachio Waffle", DescTr = "+46 Enerji · +6 Saygınlık", DescEn = "+46 Energy · +6 Reputation", Price = 38, EnergyRestore = 46f, ReputationXp = 6, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.90f, 0.34f, 0.44f) }
                }
            };

            // FLOOR 1 — Mavi Denim & Kotonica (Includes permanent Running Shoes upgrade!)
            _catalogs["mall_shop_mavi_koton"] = new MallShopCatalog
            {
                ShopId = "mall_mavi",
                TitleTr = "Lacivert Denim · Sokak Modası",
                TitleEn = "Lacivert Denim · Streetwear",
                SubtitleTr = "1. Kat · Denim koleksiyonu ve kalıcı Koşu Ayakkabısı yükseltmesi",
                SubtitleEn = "1st Floor · Denim collection & permanent Running Shoes upgrade",
                AccentColor = new Color(0.14f, 0.36f, 0.72f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Pro Koşu Ayakkabısı (Kalıcı)", NameEn = "Pro Running Shoes (Permanent)", DescTr = "Kalıcı hızlı koşu yükseltmesi! · +30 XP", DescEn = "Permanent sprint upgrade! · +30 XP", Price = 120, ReputationXp = 30, SpecialUpgradeId = "running_shoes", SwatchColor = new Color(0.14f, 0.78f, 0.70f) },
                    new MallShopItemDef { NameTr = "Kuzeyyaka Adası Denim Kombin", NameEn = "Kuzeyyaka Island Denim Outfit", DescTr = "+32 Saygınlık · Yeni Sezon", DescEn = "+32 Reputation · New Season", Price = 65, ReputationXp = 32, SwatchColor = new Color(0.18f, 0.38f, 0.76f) },
                    new MallShopItemDef { NameTr = "Spor Şapka & Çanta", NameEn = "Street Cap & Backpack", DescTr = "3D Şapka Takılır! · +20 Saygınlık · +15 Enerji", DescEn = "Equips 3D Cap! · +20 Reputation · +15 Energy", Price = 45, EnergyRestore = 15f, ReputationXp = 20, SpecialUpgradeId = "street_cap", SwatchColor = new Color(0.86f, 0.56f, 0.18f) },
                    new MallShopItemDef { NameTr = "Kışlık Kaşkol & Eldiven", NameEn = "Winter Scarf & Gloves", DescTr = "+18 Saygınlık · +10 Enerji", DescEn = "+18 Reputation · +10 Energy", Price = 35, EnergyRestore = 10f, ReputationXp = 18, SwatchColor = new Color(0.68f, 0.22f, 0.26f) }
                }
            };

            // FLOOR 1 — TeknoCell & Elektronik (Includes permanent Turbo Kit!)
            _catalogs["mall_shop_teknocell"] = new MallShopCatalog
            {
                ShopId = "mall_teknocell",
                TitleTr = "Devre Teknoloji · Elektronik & Akıllı Cihazlar",
                TitleEn = "Devre Teknoloji · Electronics & Gadgets",
                SubtitleTr = "1. Kat · Telefon, kulaklık, konsol ve araç performans çipi",
                SubtitleEn = "1st Floor · Smartphones, audio, consoles & car ECU Turbo Kit",
                AccentColor = new Color(0.96f, 0.76f, 0.12f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Araç Turbo ECU Kiti (Kalıcı)", NameEn = "Vehicle Turbo ECU Kit (Perm)", DescTr = "Tüm araçlara kalıcı turbo hız! · +35 XP", DescEn = "Permanent turbo boost for cars! · +35 XP", Price = 180, ReputationXp = 35, SpecialUpgradeId = "turbo_kit", SwatchColor = new Color(0.96f, 0.42f, 0.24f) },
                    new MallShopItemDef { NameTr = "Kablosuz Pro Kulaklık", NameEn = "Wireless Pro Earbuds", DescTr = "+28 Saygınlık · +15 Enerji", DescEn = "+28 Reputation · +15 Energy", Price = 70, EnergyRestore = 15f, ReputationXp = 28, SwatchColor = new Color(0.24f, 0.72f, 0.96f) },
                    new MallShopItemDef { NameTr = "Akıllı Spor Saat", NameEn = "Smart Fitness Watch", DescTr = "+34 Saygınlık · +20 Enerji", DescEn = "+34 Reputation · +20 Energy", Price = 85, EnergyRestore = 20f, ReputationXp = 34, SwatchColor = new Color(0.14f, 0.80f, 0.68f) },
                    new MallShopItemDef { NameTr = "Taşınabilir Oyun Konsolu", NameEn = "Handheld Gaming Console", DescTr = "+48 Saygınlık · +25 Enerji", DescEn = "+48 Reputation · +25 Energy", Price = 125, EnergyRestore = 25f, ReputationXp = 48, SwatchColor = new Color(0.96f, 0.76f, 0.18f) }
                }
            };

            // FLOOR 1 — Karaca Home & English Living
            _catalogs["mall_shop_karaca"] = new MallShopCatalog
            {
                ShopId = "mall_karaca",
                TitleTr = "Fincan Ev & Yaşam",
                TitleEn = "Fincan Home & Living",
                SubtitleTr = "1. Kat · Ev dekorasyonu, porselen fincan ve çay takımları",
                SubtitleEn = "1st Floor · Home decor, porcelain coffee sets & cozy textiles",
                AccentColor = new Color(0.84f, 0.62f, 0.56f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "İnce Belli Çay Takımı", NameEn = "Turkish Tea Glass Set", DescTr = "+24 Saygınlık · No:48 Evine Yakışır", DescEn = "+24 Reputation · Great for Home", Price = 50, ReputationXp = 24, SwatchColor = new Color(0.88f, 0.66f, 0.24f) },
                    new MallShopItemDef { NameTr = "Porselen Kahve Fincanı", NameEn = "Porcelain Coffee Set", DescTr = "+30 Saygınlık · Altın Yaldızlı", DescEn = "+30 Reputation · Gold Trim", Price = 65, ReputationXp = 30, SwatchColor = new Color(0.86f, 0.56f, 0.62f) },
                    new MallShopItemDef { NameTr = "Yumuşak Ev Battaniyesi", NameEn = "Cozy Woven Throw", DescTr = "+20 Enerji · +20 Saygınlık", DescEn = "+20 Energy · +20 Reputation", Price = 48, EnergyRestore = 20f, ReputationXp = 20, SwatchColor = new Color(0.56f, 0.74f, 0.78f) },
                    new MallShopItemDef { NameTr = "Akıllı Kahve Makinesi", NameEn = "Turkish Coffee Maker", DescTr = "+45 Saygınlık · +25 Enerji", DescEn = "+45 Reputation · +25 Energy", Price = 110, EnergyRestore = 25f, ReputationXp = 45, SwatchColor = new Color(0.28f, 0.30f, 0.36f) }
                }
            };

            // FLOOR 1 — D&M Kitap, Müzik & Kültür (D&R inspired)
            _catalogs["mall_shop_dm_kitap"] = new MallShopCatalog
            {
                ShopId = "mall_dm",
                TitleTr = "Sayfa Kitap · Kitap, Müzik & Kültür",
                TitleEn = "Sayfa Kitap · Books, Vinyl & Culture",
                SubtitleTr = "1. Kat · Romanlar, Kuzeyyaka Adası rehberleri ve nostaljik plaklar",
                SubtitleEn = "1st Floor · Novels, Kuzeyyaka Island guides & classic vinyl records",
                AccentColor = new Color(0.20f, 0.44f, 0.76f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Kuzeyyaka Adası Mahalle Tarihi", NameEn = "History of Kuzeyyaka Island", DescTr = "+22 Saygınlık · +15 Enerji", DescEn = "+22 Reputation · +15 Energy", Price = 35, EnergyRestore = 15f, ReputationXp = 22, SwatchColor = new Color(0.24f, 0.52f, 0.84f) },
                    new MallShopItemDef { NameTr = "Anadolu Rock Nostalji Plağı", NameEn = "Anatolian Rock Vinyl", DescTr = "+35 Saygınlık · +20 Enerji", DescEn = "+35 Reputation · +20 Energy", Price = 65, EnergyRestore = 20f, ReputationXp = 35, SwatchColor = new Color(0.88f, 0.56f, 0.16f) },
                    new MallShopItemDef { NameTr = "Satranç & Tavla Seti", NameEn = "Backgammon & Chess Set", DescTr = "+28 Saygınlık · Kıraathane Klasiği", DescEn = "+28 Reputation · Tea House Classic", Price = 55, ReputationXp = 28, SwatchColor = new Color(0.58f, 0.38f, 0.22f) },
                    new MallShopItemDef { NameTr = "Çizim & Defter Seti", NameEn = "Sketchbook & Pen Set", DescTr = "+16 Saygınlık · +12 Enerji", DescEn = "+16 Reputation · +12 Energy", Price = 28, EnergyRestore = 12f, ReputationXp = 16, SwatchColor = new Color(0.18f, 0.68f, 0.60f) }
                }
            };

            // FLOOR 2 — Kral Burger (Burger King inspired)
            _catalogs["mall_food_burger"] = new MallShopCatalog
            {
                ShopId = "mall_burger",
                TitleTr = "Usta Burger · Yemek Katı",
                TitleEn = "Usta Burger · Food Court",
                SubtitleTr = "2. Kat · Alevde ızgara burgerler, çıtır patates ve soğuk içecek",
                SubtitleEn = "2nd Floor · Flame-grilled burgers, crispy fries & cold drinks",
                AccentColor = new Color(0.92f, 0.32f, 0.16f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Usta Double Menü", NameEn = "Usta Double Meal", DescTr = "+62 Enerji · Patates + İçecek", DescEn = "+62 Energy · Fries + Drink", Price = 48, EnergyRestore = 62f, ReputationXp = 6, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.92f, 0.32f, 0.16f) },
                    new MallShopItemDef { NameTr = "Çıtır Tavuk Burger Menü", NameEn = "Crispy Chicken Meal", DescTr = "+48 Enerji · Sıcak Menü", DescEn = "+48 Energy · Hot Meal", Price = 38, EnergyRestore = 48f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.95f, 0.66f, 0.18f) },
                    new MallShopItemDef { NameTr = "Soğan Halkası & Patates", NameEn = "Onion Rings & Fries", DescTr = "+28 Enerji · Atıştırmalık", DescEn = "+28 Energy · Snack", Price = 22, EnergyRestore = 28f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.88f, 0.72f, 0.24f) },
                    new MallShopItemDef { NameTr = "Çikolatalı Sundae", NameEn = "Chocolate Sundae", DescTr = "+24 Enerji · Tatlı", DescEn = "+24 Energy · Dessert", Price = 18, EnergyRestore = 24f, ConsumeAnim = ConsumeAnimKind.EatIceCream, SwatchColor = new Color(0.46f, 0.26f, 0.18f) }
                }
            };

            // FLOOR 2 — Tavuk Diyarı (Tavuk Dünyası inspired)
            _catalogs["mall_food_tavuk"] = new MallShopCatalog
            {
                ShopId = "mall_tavuk",
                TitleTr = "Çıtır Tavuk · Şefin Tavası",
                TitleEn = "Çıtır Tavuk · Chef's Skillet",
                SubtitleTr = "2. Kat · Kekikli tavuk, kremalı makarna ve Akdeniz salatası",
                SubtitleEn = "2nd Floor · Herb-marinated chicken, creamy pasta & fresh salad",
                AccentColor = new Color(0.90f, 0.56f, 0.12f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Kekikli Şef Tabağı", NameEn = "Thyme Chef's Plate", DescTr = "+66 Enerji · Makarna + Salata", DescEn = "+66 Energy · Pasta + Salad", Price = 52, EnergyRestore = 66f, ReputationXp = 8, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.90f, 0.58f, 0.14f) },
                    new MallShopItemDef { NameTr = "Köri Soslu Tavuk Tava", NameEn = "Curry Chicken Skillet", DescTr = "+60 Enerji · Sıcak Tava", DescEn = "+60 Energy · Sizzling Pan", Price = 48, EnergyRestore = 60f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.96f, 0.76f, 0.20f) },
                    new MallShopItemDef { NameTr = "Barbekü Soslu Tavuk", NameEn = "BBQ Grilled Chicken", DescTr = "+56 Enerji · Doyurucu", DescEn = "+56 Energy · Hearty", Price = 46, EnergyRestore = 56f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.76f, 0.26f, 0.18f) },
                    new MallShopItemDef { NameTr = "Ev Yapımı Limonata", NameEn = "Homemade Mint Lemonade", DescTr = "+22 Enerji · Buz Gibi", DescEn = "+22 Energy · Ice Cold", Price = 16, EnergyRestore = 22f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.95f, 0.88f, 0.26f) }
                }
            };

            // FLOOR 2 — Bereket Döner
            _catalogs["mall_food_doner"] = new MallShopCatalog
            {
                ShopId = "mall_doner",
                TitleTr = "Yaprak Döner · Odun Ateşi",
                TitleEn = "Yaprak Döner · Turkish Grill",
                SubtitleTr = "2. Kat · Tereyağlı İskender, yaprak dürüm ve yayık ayran",
                SubtitleEn = "2nd Floor · Sizzling İskender, döner wraps & cold ayran",
                AccentColor = new Color(0.80f, 0.18f, 0.18f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Tereyağlı İskender & Ayran", NameEn = "Butter İskender & Ayran", DescTr = "+72 Enerji · +10 Saygınlık", DescEn = "+72 Energy · +10 Reputation", Price = 58, EnergyRestore = 72f, ReputationXp = 10, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.82f, 0.20f, 0.18f) },
                    new MallShopItemDef { NameTr = "Yaprak Et Döner Dürüm", NameEn = "Beef Döner Wrap", DescTr = "+52 Enerji · Bol Malzemeli", DescEn = "+52 Energy · Fresh Wrap", Price = 42, EnergyRestore = 52f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.86f, 0.48f, 0.20f) },
                    new MallShopItemDef { NameTr = "Pilav Üstü Döner", NameEn = "Döner Over Butter Rice", DescTr = "+60 Enerji · Geleneksel", DescEn = "+60 Energy · Classic", Price = 48, EnergyRestore = 60f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.92f, 0.84f, 0.62f) },
                    new MallShopItemDef { NameTr = "Köpüklü Yayık Ayran", NameEn = "Frothy Cold Ayran", DescTr = "+20 Enerji · Ferah", DescEn = "+20 Energy · Refreshing", Price = 14, EnergyRestore = 20f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.94f, 0.96f, 0.98f) }
                }
            };

            // FLOOR 2 — Pizza Lazza
            _catalogs["mall_food_pizza"] = new MallShopCatalog
            {
                ShopId = "mall_pizza",
                TitleTr = "Taş Fırın Pizza · İnce Hamur",
                TitleEn = "Taş Fırın Pizza · Stone-Oven",
                SubtitleTr = "2. Kat · İnce hamurlu sıcak pizzalar ve sufle",
                SubtitleEn = "2nd Floor · Hot stone-baked pizzas & warm chocolate soufflé",
                AccentColor = new Color(0.18f, 0.56f, 0.28f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Karışık Sultan Pizza", NameEn = "Supreme Turkish Pizza", DescTr = "+64 Enerji · Bol Malzemeli", DescEn = "+64 Energy · Loaded", Price = 50, EnergyRestore = 64f, ReputationXp = 6, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.86f, 0.26f, 0.20f) },
                    new MallShopItemDef { NameTr = "Margarita & Sarımsaklı Ekmek", NameEn = "Margherita & Garlic Bread", DescTr = "+48 Enerji · Fesleğenli", DescEn = "+48 Energy · Fresh Basil", Price = 38, EnergyRestore = 48f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.24f, 0.66f, 0.34f) },
                    new MallShopItemDef { NameTr = "Sıcak Çikolatalı Sufle", NameEn = "Warm Chocolate Soufflé", DescTr = "+34 Enerji · Tatlı Keyfi", DescEn = "+34 Energy · Sweet Treat", Price = 26, EnergyRestore = 34f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.46f, 0.24f, 0.16f) },
                    new MallShopItemDef { NameTr = "Buzlu İçecek", NameEn = "Chilled Soft Drink", DescTr = "+16 Enerji", DescEn = "+16 Energy", Price = 12, EnergyRestore = 16f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.24f, 0.62f, 0.90f) }
                }
            };

            // FLOOR 2 — Cajun Corner & Kovada Pilav
            _catalogs["mall_food_cajun"] = new MallShopCatalog
            {
                ShopId = "mall_cajun",
                TitleTr = "Baharat Köşesi & Pilav",
                TitleEn = "Spice Corner & Pilav Bowl",
                SubtitleTr = "2. Kat · Çıtır cajun tavuk sepeti ve nohutlu tavuk pilav",
                SubtitleEn = "2nd Floor · Crispy cajun chicken buckets & chickpea rice bowls",
                AccentColor = new Color(0.92f, 0.46f, 0.14f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Çıtır Cajun Tavuk Sepeti", NameEn = "Crispy Cajun Chicken Basket", DescTr = "+56 Enerji · Baharatlı Soslu", DescEn = "+56 Energy · Spiced Dip", Price = 44, EnergyRestore = 56f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.92f, 0.46f, 0.14f) },
                    new MallShopItemDef { NameTr = "Kovada Nohutlu Tavuk Pilav", NameEn = "Chickpea Chicken Rice Bowl", DescTr = "+54 Enerji · Turşu + Ayran", DescEn = "+54 Energy · Pickles + Ayran", Price = 38, EnergyRestore = 54f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.94f, 0.82f, 0.42f) }
                }
            };

            // FLOOR 2 — Sütlüce Kadayıf & Alaçatı Muhallebi
            _catalogs["mall_food_baklava"] = new MallShopCatalog
            {
                ShopId = "mall_baklava",
                TitleTr = "Künefe & Muhallebi Evi",
                TitleEn = "Künefe & Pudding House",
                SubtitleTr = "2. Kat · Sıcak künefe, fıstıklı kadayıf, sakızlı muhallebi ve çay",
                SubtitleEn = "2nd Floor · Hot künefe, pistachio kadayıf, mastic pudding & tea",
                AccentColor = new Color(0.14f, 0.64f, 0.60f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Sıcak Antep Fıstıklı Künefe", NameEn = "Hot Pistachio Künefe", DescTr = "+52 Enerji · +10 Saygınlık", DescEn = "+52 Energy · +10 Reputation", Price = 42, EnergyRestore = 52f, ReputationXp = 10, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.90f, 0.66f, 0.18f) },
                    new MallShopItemDef { NameTr = "Fıstıklı Kadayıf & Kaymak", NameEn = "Pistachio Kadayıf & Cream", DescTr = "+46 Enerji · +8 Saygınlık", DescEn = "+46 Energy · +8 Reputation", Price = 36, EnergyRestore = 46f, ReputationXp = 8, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.42f, 0.72f, 0.28f) },
                    new MallShopItemDef { NameTr = "Damla Sakızlı Muhallebi", NameEn = "Alaçatı Mastic Pudding", DescTr = "+36 Enerji · Hafif Sütlü Tatlı", DescEn = "+36 Energy · Light Milk Dessert", Price = 28, EnergyRestore = 36f, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.94f, 0.92f, 0.86f) },
                    new MallShopItemDef { NameTr = "İnce Belli Demli Çay", NameEn = "Fresh Brewed Turkish Tea", DescTr = "+18 Enerji · Tavşan Kanı", DescEn = "+18 Energy · Fresh Tea", Price = 10, EnergyRestore = 18f, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.76f, 0.24f, 0.16f) }
                }
            };

            // FLOOR 4 — Ennjoy Lounge & Teras Kafe
            _catalogs["mall_food_terrace"] = new MallShopCatalog
            {
                ShopId = "mall_terrace",
                TitleTr = "Seyir Lounge · Açık Çatı Teras Kafe",
                TitleEn = "Seyir Lounge · Rooftop Sky Cafe",
                SubtitleTr = "4. Kat Teras · Kuzeyyaka ve Çamtepe manzarasına karşı kahve & serpme keyfi",
                SubtitleEn = "4th Floor Roof · Coffee, brunch & desserts overlooking Kuzeyyaka",
                AccentColor = new Color(0.96f, 0.72f, 0.22f),
                Items = new[]
                {
                    new MallShopItemDef { NameTr = "Teras Signature Latte", NameEn = "Rooftop Signature Latte", DescTr = "+38 Enerji · +8 Saygınlık", DescEn = "+38 Energy · +8 Reputation", Price = 30, EnergyRestore = 38f, ReputationXp = 8, ConsumeAnim = ConsumeAnimKind.DrinkHotCup, SwatchColor = new Color(0.84f, 0.58f, 0.26f) },
                    new MallShopItemDef { NameTr = "Çamtepe Serpme Kahvaltı", NameEn = "Çamtepe Rooftop Brunch", DescTr = "+85 Enerji · +18 Saygınlık", DescEn = "+85 Energy · +18 Reputation", Price = 68, EnergyRestore = 85f, ReputationXp = 18, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.96f, 0.74f, 0.24f) },
                    new MallShopItemDef { NameTr = "Buzlu Çilekli Limonata", NameEn = "Iced Strawberry Lemonade", DescTr = "+30 Enerji · Gün Batımı İçeceği", DescEn = "+30 Energy · Sunset Cooler", Price = 24, EnergyRestore = 30f, ConsumeAnim = ConsumeAnimKind.DrinkWater, SwatchColor = new Color(0.92f, 0.34f, 0.44f) },
                    new MallShopItemDef { NameTr = "Teras Meyve & Waffle Tabağı", NameEn = "Terrace Fruit & Waffle Platter", DescTr = "+52 Enerji · +10 Saygınlık", DescEn = "+52 Energy · +10 Reputation", Price = 44, EnergyRestore = 52f, ReputationXp = 10, ConsumeAnim = ConsumeAnimKind.EatFood, SwatchColor = new Color(0.24f, 0.74f, 0.66f) }
                }
            };
        }
    }
}
