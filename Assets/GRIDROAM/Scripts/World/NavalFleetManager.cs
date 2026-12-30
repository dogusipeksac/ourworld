using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Fishing;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Makes every ship, ferry, yacht, gulet, trawler, sailboat, and speedboat across the Bosphorus Strait,
    /// Open Island Ocean, and Paşaköy Marina boardable and drivable — either from dry pier boarding terminals
    /// or directly by swimming / walking up alongside any moored, anchored, or cruising vessel.
    /// </summary>
    public sealed class NavalFleetManager : MonoBehaviour
    {
        public static NavalFleetManager Instance { get; private set; }

        public sealed class NavalVessel
        {
            public string Id;
            public Transform Root;
            public MarineStyle Style;
            public MarineSpec Spec;
            public bool IsMarinaBasin;
            public bool IsTrafficShip;
            public bool PlayerClaimed;
            public Vector3 HomePos;
            public float HomeYaw;
            public Vector3 NearestPierLandPos;
            public float NearestPierLandYaw;
            public string HarborNameTr;
            public string HarborNameEn;
            public InteractableTrigger ShipTrigger;
        }

        private sealed class PierStation
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public Vector3 LandPos;
            public float LandYaw;
            public int StraitSide; // +1 = Asia, -1 = Europe, 0 = Ocean/Marina
            public NavalVessel AssignedVessel;
            public InteractableTrigger PierTrigger;
        }

        // Bosphorus Strait & Paşaköy Marina geometry constants (matched to WestShoreIslandExpansion & OuterIslandExpansion)
        private const float StraitMinX = -745.0f;
        private const float StraitMaxX = -575.0f;
        private const float StraitHalfZ = 428.0f;
        private const float BridgeUndersideClearanceY = 7.82f;
        private const float BridgeDeckHalfZ = 8.5f;
        private static readonly Vector2 KizKulesiPos = new(-625.0f, -170.0f);
        private const float KizKulesiRadius = 13.8f;

        private static readonly Vector2 MarinaWaterCenter = new(-394.0f, -394.0f);
        private static readonly Vector2 MarinaWaterHalf = new(33.5f, 19.5f);

        private readonly List<NavalVessel> _vessels = new(32);
        private readonly Dictionary<string, NavalVessel> _byTriggerId = new(64);
        private readonly List<PierStation> _piers = new(8);

        private NavalVessel _activeVessel;
        private float _speed;
        private float _yaw;
        private float _rudderSmooth;
        private float _orbitYawOffset;
        private float _orbitPitchOffset;
        private bool _bridgePov;
        private int _boardedStraitSide;
        private float _crossingRewardCooldown;
        private float _wakeTimer;
        private bool _subscribed;
        private float _cacheRefreshTimer;
        private bool _cacheDirty;

        private ThirdPersonCameraRig _camRig;
        private Vector3 _camVel;

        // Audio (ship horn & engine hum)
        private AudioSource _hornSource;
        private AudioClip _deepHornClip;
        private AudioClip _yachtHornClip;

        // Maritime Captain HUD
        private Canvas _canvas;
        private GameObject _hudRoot;
        private Text _hudText;
        private Text _camBtnLabel;
        private bool _hudEnglish;

        public bool IsPiloting => _activeVessel != null && _activeVessel.Root != null;
        public NavalVessel ActiveVessel => _activeVessel;
        public int RegisteredVesselCount => _vessels.Count;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_NavalFleet").AddComponent<NavalFleetManager>();
        }

        public static NavalFleetManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            if (FindAnyObjectByType<PlayerModeController>() == null) return null;
            return new GameObject("OurWorld_NavalFleet").AddComponent<NavalFleetManager>();
        }

        /// <summary>True when autonomous traffic (WestShore ferries / SeaTraffic) must yield helm control of this ship.</summary>
        public static bool IsTrafficPausedFor(Transform shipRoot)
        {
            if (Instance == null || shipRoot == null) return false;
            if (Instance._activeVessel != null && Instance._activeVessel.Root == shipRoot) return true;
            for (int i = 0; i < Instance._vessels.Count; i++)
            {
                NavalVessel v = Instance._vessels[i];
                if (v.Root == shipRoot && v.PlayerClaimed) return true;
            }
            return false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            InitAudio();
            SpawnHarborFleetAndPierTerminals();
            BuildNavalHud();
            TrySubscribeInteraction();
            RequestInteractableCacheRefresh();
        }

        private void OnDestroy()
        {
            if (IsPiloting) LeaveVessel(toPier: false, intoWater: false);
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            if (Instance == this) Instance = null;
        }

        private void TrySubscribeInteraction()
        {
            if (_subscribed) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null) return;
            pm.OnInteracted -= HandleInteracted;
            pm.OnInteracted += HandleInteracted;
            _subscribed = true;
        }

        private void RequestInteractableCacheRefresh()
        {
            _cacheDirty = true;
            _cacheRefreshTimer = 0.25f;
        }

        // =====================================================================
        // HARBOR HERO SHIPS & PIER BOARDING TERMINALS
        // =====================================================================
        private void SpawnHarborFleetAndPierTerminals()
        {
            float seaY = IslandDesertedOceanBuilder.OceanSurfaceY;

            // 1. Üsküdar / Sazlık Vapur İskelesi (Asia Bosphorus Quay -> 27.2m Şehir Hatları Ferry)
            NavalVessel uskudarFerry = SpawnMooredHeroShip(
                "harbor_uskudar_ferry",
                MarineStyle.Ferry,
                new Color(0.10f, 0.17f, 0.28f),
                new Vector3(-581.8f, 0.10f, -175.0f),
                0f,
                new Vector3(-573.8f, 0.80f, -175.0f),
                90f,
                "Sazlık Vapur İskelesi",
                "Sazlık Ferry Pier");
            AddPierTerminal(
                "pier_uskudar_ferry",
                "Sazlık Vapur İskelesi",
                "Sazlık Ferry Pier",
                new Vector3(-574.3f, 0.80f, -175.0f),
                90f,
                straitSide: 1,
                uskudarFerry);

            // 2. Moda / Kumsal Tarihi İskelesi (Asia North Pier -> 17.4m Flybridge Luxury Superyacht, clear of stone quay!)
            NavalVessel modaYacht = SpawnMooredHeroShip(
                "harbor_moda_yacht",
                MarineStyle.Yacht,
                new Color(0.92f, 0.94f, 0.96f),
                new Vector3(-586.8f, 0.08f, 291.0f),
                270f,
                new Vector3(-583.5f, 0.42f, 282.4f),
                180f,
                "Kumsal Yat İskelesi",
                "Kumsal Yacht Pier");
            AddPierTerminal(
                "pier_moda_yacht",
                "Kumsal Yat İskelesi",
                "Kumsal Yacht Pier",
                new Vector3(-583.5f, 0.40f, 283.1f),
                0f,
                straitSide: 1,
                modaYacht);

            // 3. Beşiktaş / Martı Limanı Taş İskelesi (Europe Bosphorus Quay -> 23.2m Bodrum Wooden Gulet)
            NavalVessel besiktasGulet = SpawnMooredHeroShip(
                "harbor_besiktas_gulet",
                MarineStyle.Gulet,
                new Color(0.42f, 0.20f, 0.11f),
                new Vector3(-738.8f, 0.10f, 118.0f),
                0f,
                new Vector3(-746.4f, 0.80f, 118.0f),
                270f,
                "Martı Limanı İskelesi",
                "Martı Harbor Pier");
            AddPierTerminal(
                "pier_besiktas_gulet",
                "Martı Limanı Gulet İskelesi",
                "Martı Harbor Gulet Pier",
                new Vector3(-745.6f, 0.80f, 118.0f),
                90f,
                straitSide: -1,
                besiktasGulet);

            // 4. Paşaköy / Mercan Koyu Marina İskelesi (SW Marina Pier -> 5.8m Riva Mahogany Speedboat)
            NavalVessel marinaSpeedboat = SpawnMooredHeroShip(
                "harbor_marina_speedboat",
                MarineStyle.Speedboat,
                new Color(0.68f, 0.14f, 0.10f),
                new Vector3(-387.2f, 0.08f, -391.5f),
                180f,
                new Vector3(-382.0f, 0.34f, -391.5f),
                0f,
                "Mercan Koyu Marinası",
                "Mercan Cove Marina",
                isMarinaBasin: true);
            AddPierTerminal(
                "pier_pasakoy_marina",
                "Mercan Koyu Marina İskelesi",
                "Mercan Cove Marina Pier",
                new Vector3(-383.8f, 0.32f, -391.5f),
                270f,
                straitSide: 0,
                marinaSpeedboat);

            // 5. Doğu Açık Deniz Okyanus İskelesi (East Ocean Pier -> 8.8m Cruising Sailboat & 52m Container Cargo Ship!)
            Vector3 eastPier = SeaWrecks.PierAt(0f);
            Vector3 eastOut = SeaWrecks.Outward(0f); // +X
            Vector3 northAlong = new(-eastOut.z, 0f, eastOut.x); // +Z (clear of FishingSkiff on -Z side!)

            NavalVessel oceanSailboat = SpawnMooredHeroShip(
                "harbor_east_sailboat",
                MarineStyle.Sailboat,
                new Color(0.11f, 0.32f, 0.56f),
                eastPier + eastOut * 11.0f + northAlong * 6.0f + Vector3.up * seaY,
                90f,
                eastPier + eastOut * 6.0f + Vector3.up * 0.62f,
                270f,
                "Doğu Okyanus İskelesi",
                "East Ocean Pier");
            AddPierTerminal(
                "pier_east_sailboat",
                "Doğu İskelesi · Yelkenli",
                "East Pier · Sailboat",
                eastPier + eastOut * 6.2f + northAlong * 1.65f + Vector3.up * 0.58f,
                0f,
                straitSide: 0,
                oceanSailboat);

            NavalVessel oceanCargo = SpawnMooredHeroShip(
                "harbor_east_cargo",
                MarineStyle.Cargo,
                new Color(0.14f, 0.24f, 0.34f),
                eastPier + eastOut * 52.0f + northAlong * 18.0f + Vector3.up * seaY,
                0f,
                eastPier + eastOut * 8.5f + Vector3.up * 0.62f,
                270f,
                "Açık Deniz Demirleme Sahası",
                "Deep-Water Cargo Anchorage");
            AddPierTerminal(
                "pier_east_cargo",
                "Açık Deniz Kargo Gemisi Kaptan Filikası",
                "Offshore Container Ship Launch",
                eastPier + eastOut * 10.2f + northAlong * 1.65f + Vector3.up * 0.58f,
                90f,
                straitSide: 0,
                oceanCargo);
        }

        private NavalVessel SpawnMooredHeroShip(
            string id,
            MarineStyle style,
            Color paint,
            Vector3 waterPos,
            float yaw,
            Vector3 pierLandPos,
            float pierLandYaw,
            string harborTr,
            string harborEn,
            bool isMarinaBasin = false)
        {
            var go = new GameObject("Naval_" + id);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(waterPos, Quaternion.Euler(0f, yaw, 0f));
            VehicleRig.Marine(go.transform, style, paint);
            return RegisterVessel(
                go.transform,
                style,
                id,
                addHullCollider: true,
                isTrafficShip: false,
                isMarinaBasin: isMarinaBasin,
                nearestPierLandPos: pierLandPos,
                nearestPierLandYaw: pierLandYaw,
                harborTr: harborTr,
                harborEn: harborEn);
        }

        private void AddPierTerminal(
            string id,
            string nameTr,
            string nameEn,
            Vector3 pos,
            float yaw,
            int straitSide,
            NavalVessel vessel)
        {
            var go = new GameObject("NavalPier_" + id);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            // Crisp nautical mooring bollard visual (no tall box blocking quay walkers!)
            WorldKit.Place("Prop_Bollard", go.transform, Vector3.down * 0.04f);

            var trig = go.AddComponent<InteractableTrigger>();
            string trigId = "naval_pier_" + id;
            trig.Configure(InteractableKind.InspectObject, trigId, "ui.btn.inspect", 3.4f);
            trig.SetCustomPrompt(
                $"⚓ {nameTr} · {vessel.Spec.titleTr} Dümenine Geç",
                $"⚓ {nameEn} · Board & Captain {vessel.Spec.titleEn}");

            _piers.Add(new PierStation
            {
                Id = trigId,
                NameTr = nameTr,
                NameEn = nameEn,
                LandPos = vessel.NearestPierLandPos,
                LandYaw = vessel.NearestPierLandYaw,
                StraitSide = straitSide,
                AssignedVessel = vessel,
                PierTrigger = trig
            });
            _byTriggerId[trigId] = vessel;
        }

        /// <summary>
        /// Registers any ship (moored hero ships, Bosphorus ferries, SeaTraffic coasters/yachts/gulets/trawlers,
        /// or Paşaköy Marina sailboats) so the player can board and captain it!
        /// </summary>
        public NavalVessel RegisterVessel(
            Transform shipRoot,
            MarineStyle style,
            string uniqueId,
            bool addHullCollider = true,
            bool isTrafficShip = false,
            bool isMarinaBasin = false,
            Vector3? nearestPierLandPos = null,
            float nearestPierLandYaw = 0f,
            string harborTr = null,
            string harborEn = null)
        {
            if (shipRoot == null) return null;
            MarineSpec spec = MarineSpec.Of(style);

            if (addHullCollider && shipRoot.Find("NavalHullSolid") == null && shipRoot.Find("Hull") == null)
            {
                var hullGo = new GameObject("NavalHullSolid");
                hullGo.layer = shipRoot.gameObject.layer;
                hullGo.transform.SetParent(shipRoot, false);
                var box = hullGo.AddComponent<BoxCollider>();
                box.center = spec.hullColliderCenter;
                box.size = spec.hullColliderSize;
                WorldPhysicsSolidifier.EnsureKinematicRigidbody(shipRoot.gameObject);
            }

            // Attach boarding InteractableTrigger directly on shipRoot (near waterline Y ~ 0.08..0.14m)
            // so PlayerModeController's |delta.y| <= 2.3m floor check and t.IsChildOf(trigger) hull LOS check always pass!
            if (!shipRoot.TryGetComponent(out InteractableTrigger trig))
                trig = shipRoot.gameObject.AddComponent<InteractableTrigger>();

            string trigId = "naval_ship_" + uniqueId;
            float boardRadius = Mathf.Clamp(spec.halfBeam + spec.length * 0.22f + 4.2f, 5.4f, 16.8f);
            trig.Configure(InteractableKind.InspectObject, trigId, "ui.btn.inspect", boardRadius);
            trig.MovesAtRuntime = true;
            trig.SetCustomPrompt(
                $"⚓ {spec.titleTr} · Gemiye Bin & Dümeni Devral",
                $"⚓ {spec.titleEn} · Board & Take the Helm");

            ResolveClosestSafeLandExit(shipRoot.position, out Vector3 autoLandPos, out float autoLandYaw);

            var vessel = new NavalVessel
            {
                Id = uniqueId,
                Root = shipRoot,
                Style = style,
                Spec = spec,
                IsMarinaBasin = isMarinaBasin,
                IsTrafficShip = isTrafficShip,
                HomePos = shipRoot.position,
                HomeYaw = shipRoot.eulerAngles.y,
                NearestPierLandPos = nearestPierLandPos ?? autoLandPos,
                NearestPierLandYaw = nearestPierLandPos.HasValue ? nearestPierLandYaw : autoLandYaw,
                HarborNameTr = harborTr ?? "Açık Deniz",
                HarborNameEn = harborEn ?? "Open Sea",
                ShipTrigger = trig
            };

            _vessels.Add(vessel);
            _byTriggerId[trigId] = vessel;
            RequestInteractableCacheRefresh();
            return vessel;
        }

        // =====================================================================
        // BOARDING, PILOTING & DISEMBARKING
        // =====================================================================
        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            if (!_byTriggerId.TryGetValue(trig.InteractableId, out NavalVessel vessel) || vessel == null) return;
            StartCoroutine(BoardVesselWhenFree(vessel));
        }

        private IEnumerator BoardVesselWhenFree(NavalVessel vessel)
        {
            for (float t = 0f; t < 2.8f && !IsPiloting; t += Time.deltaTime)
            {
                if (BoardVessel(vessel)) yield break;
                yield return null;
            }
        }

        public bool BoardVessel(NavalVessel vessel)
        {
            if (vessel == null || vessel.Root == null) return false;
            if (_activeVessel == vessel) return true;

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null || pm.IsModalLocked) return false;
            if (FishingSession.Instance != null && FishingSession.Instance.IsFishing)
                FishingSession.Instance.StopFishing();
            if (IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus) return false;
            if (LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating)
                LakeBoatingManager.Instance.ExitBoatToPier();
            if (FishingSkiff.Instance != null && FishingSkiff.Instance.Aboard)
                FishingSkiff.Instance.Return();
            if (pm.IsDriving) pm.TryExitVehicle();
            if (IsPiloting) LeaveVessel(toPier: false, intoWater: false);

            if (!vessel.Root.gameObject.activeSelf) vessel.Root.gameObject.SetActive(true);

            _activeVessel = vessel;
            vessel.PlayerClaimed = true;
            if (vessel.ShipTrigger != null) vessel.ShipTrigger.enabled = false;

            _speed = 0f;
            _rudderSmooth = 0f;
            _yaw = vessel.Root.eulerAngles.y;
            _orbitYawOffset = 0f;
            _orbitPitchOffset = 0f;
            _bridgePov = false;
            _boardedStraitSide = ClassifyStraitSide(vessel.Root.position);

            // Exit any active scuba dive cleanly before taking the captain's bridge
            if (DiveSystem.Instance != null && DiveSystem.Instance.IsDiving)
                DiveSystem.Instance.LeaveWater();

            pm.FootController.SetSeatedState(true);
            pm.FootController.Humanoid?.SetSwimming(false, 0f);
            pm.FootController.Humanoid?.SetSitting(vessel.Style == MarineStyle.Speedboat || vessel.Style == MarineStyle.Skiff, driving: true);
            SyncCaptainOnBridge(pm);
            SetNavalCameraActive(true);

            if (_hudEnglish != En && _canvas != null)
            {
                Destroy(_canvas.gameObject);
                BuildNavalHud();
            }
            if (_hudRoot != null) _hudRoot.SetActive(true);
            RefreshNavalHud(force: true);

            PlayShipHorn();
            pm.RaiseStatusMessage(En
                ? $"⚓ Captaining {vessel.Spec.titleEn}! [W/S] Throttle · [A/D] Rudder · [H] Foghorn · [V] Bridge Cam"
                : $"⚓ {vessel.Spec.titleTr} dümenindesin! [W/S] İleri/ Tornistan · [A/D] Dümen · [H] Gemi Düdüğü · [V] Köprüüstü Kamerası");
            return true;
        }

        public void DropAnchorAndSwim() => LeaveVessel(toPier: false, intoWater: true);

        public void DockToNearestPier() => LeaveVessel(toPier: true, intoWater: false);
        public void AbandonVesselForTeleport() => LeaveVessel(toPier: false, intoWater: false);

        private void LeaveVessel(bool toPier, bool intoWater)
        {
            if (_activeVessel == null) return;
            NavalVessel vessel = _activeVessel;
            _activeVessel = null;
            _speed = 0f;

            if (vessel.ShipTrigger != null) vessel.ShipTrigger.enabled = true;
            if (_hudRoot != null) _hudRoot.SetActive(false);
            SetNavalCameraActive(false);

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null && pm.FootController != null)
            {
                pm.FootController.Humanoid?.SetSitting(false);
                pm.FootController.SetSeatedState(false);

                if (toPier && vessel.Root != null)
                {
                    ResolveClosestSafeLandExit(vessel.Root.position, out Vector3 landPos, out float landYaw, vessel);
                    pm.FootController.TeleportTo(landPos, Quaternion.Euler(0f, landYaw, 0f));
                    CheckStraitCrossingDockBonus(pm, landPos);
                    GameFeelAudio.PlayUiClick();
                }
                else if (intoWater && vessel.Root != null)
                {
                    float side = 1f;
                    Vector3 splashPos = vessel.Root.position + vessel.Root.right * (vessel.Spec.halfBeam + 2.2f) * side;
                    if (!IsNavigableWater(splashPos.x, splashPos.z, 2f, 0.5f, vessel.IsMarinaBasin))
                        splashPos = vessel.Root.position - vessel.Root.right * (vessel.Spec.halfBeam + 2.2f);
                    float surfY = vessel.IsMarinaBasin ? 0.07f : IslandDesertedOceanBuilder.OceanSurfaceY;
                    splashPos.y = surfY - 0.85f;
                    pm.FootController.TeleportTo(splashPos, Quaternion.Euler(0f, _yaw + 90f, 0f));
                    VisualEffectsManager.SpawnWaterSplash(new Vector3(splashPos.x, surfY, splashPos.z), bigDive: true);
                    pm.RaiseStatusMessage(En
                        ? $"⚓ {vessel.Spec.titleEn} anchored! Swim back alongside anytime to re-board."
                        : $"⚓ {vessel.Spec.titleTr} demir attı! İstediğin zaman yanına yüzüp tekrar dümene geçebilirsin.");
                }
            }
            _camRig?.SnapBehindTargetImmediate();
        }

        private void SyncCaptainOnBridge(PlayerModeController pm)
        {
            if (_activeVessel == null || _activeVessel.Root == null || pm == null || pm.FootController == null) return;
            Vector3 helmWorld = _activeVessel.Root.TransformPoint(_activeVessel.Spec.helmLocal);
            pm.FootController.TeleportTo(helmWorld, Quaternion.Euler(0f, _yaw, 0f));
        }

        // =====================================================================
        // NAVAL PHYSICS, WATER BOUNDARIES & BRIDGE CLEARANCE
        // =====================================================================
        private void Update()
        {
            if (!_subscribed) TrySubscribeInteraction();
            if (_cacheDirty)
            {
                _cacheRefreshTimer -= Time.unscaledDeltaTime;
                if (_cacheRefreshTimer <= 0f)
                {
                    _cacheDirty = false;
                    PlayerModeController.Instance?.RefreshInteractablesCache();
                }
            }

            if (!IsPiloting) return;

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null)
            {
                LeaveVessel(toPier: false, intoWater: false);
                return;
            }

            Vector3 helmExpected = _activeVessel.Root.TransformPoint(_activeVessel.Spec.helmLocal);
            if (pm.CurrentMode != ControlMode.OnFoot ||
                (pm.FootController.transform.position - helmExpected).sqrMagnitude > 22f * 22f)
            {
                // Fast-travel, pause-menu respawn, or external teleport moved player away cleanly
                LeaveVessel(toPier: false, intoWater: false);
                return;
            }

            if (pm.IsModalLocked) return;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.hKey.wasPressedThisFrame) PlayShipHorn();
                if (kb.vKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame) ToggleBridgeCamera();
                if (kb.fKey.wasPressedThisFrame)
                {
                    DropAnchorAndSwim();
                    return;
                }
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y = 1f;
                else if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y = -1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x = 1f;
                else if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x = -1f;
            }

            MarineSpec spec = _activeVessel.Spec;
            float targetSpeed = move.y >= 0f ? move.y * spec.maxSpeed : move.y * spec.reverseSpeed;
            float response = Mathf.Abs(targetSpeed) > Mathf.Abs(_speed) ? spec.accel : spec.accel * 0.78f;
            _speed = Mathf.Lerp(_speed, targetSpeed, 1f - Mathf.Exp(-response * dt));
            if (Mathf.Abs(move.y) < 0.05f && Mathf.Abs(_speed) < 0.08f) _speed = 0f;

            _rudderSmooth = Mathf.Lerp(_rudderSmooth, move.x, 1f - Mathf.Exp(-3.4f * dt));
            float speedFactor = 0.28f + 0.72f * Mathf.Clamp01(Mathf.Abs(_speed) / Mathf.Max(3.5f, spec.maxSpeed * 0.45f));
            float dirSign = _speed >= -0.25f ? 1f : -1f;
            _yaw = Mathf.Repeat(_yaw + _rudderSmooth * spec.turnRate * speedFactor * dirSign * dt, 360f);

            Vector3 curPos = _activeVessel.Root.position;
            Vector3 fwd = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            Vector3 nextPos = curPos + fwd * (_speed * dt);

            // Enforce Bosphorus Suspension Bridge vertical clearance for tall-masted vessels (Cargo, Gulet, Sailboat)
            if (spec.airDraft > BridgeUndersideClearanceY &&
                nextPos.x > StraitMinX - 8f && nextPos.x < StraitMaxX + 8f)
            {
                float minSafeBridgeZ = BridgeDeckHalfZ + spec.length * 0.50f + 2.5f;
                if (Mathf.Abs(nextPos.z) < minSafeBridgeZ)
                {
                    float sideSign = curPos.z >= 0f ? 1f : -1f;
                    nextPos.z = sideSign * minSafeBridgeZ;
                    _speed = 0f;
                    pm.RaiseStatusMessage(En
                        ? $"🌉 {spec.titleEn} mast height ({spec.airDraft:0.0} m) exceeds Göksu Bridge clearance (7.8 m)!"
                        : $"🌉 {spec.titleTr} direk yüksekliği ({spec.airDraft:0.0} m) Göksu Köprüsü yüksekliğini (7.8 m) aşıyor!");
                }
            }

            // Enforce navigable deep water (Strait seawalls + Kız Kulesi islet + 360° Island Coastline + Outer Sea Cap)
            if (!TryClampToNavigableWater(curPos, ref nextPos, spec, _activeVessel.IsMarinaBasin))
            {
                _speed *= 0.35f;
            }

            // Realistic naval wave motion: gentle ocean swell heave, bow surge pitch & turn heel
            float t = Time.time;
            float baseWaterY = _activeVessel.IsMarinaBasin ? 0.07f : IslandDesertedOceanBuilder.OceanSurfaceY;
            float swellAmp = spec.length > 25f ? 0.055f : (spec.length > 12f ? 0.065f : 0.050f);
            nextPos.y = baseWaterY + 0.02f + Mathf.Sin(t * 1.55f) * swellAmp;

            float surgePitch = -Mathf.Clamp(_speed / Mathf.Max(8f, spec.maxSpeed), -0.4f, 1f) * (spec.length < 10f ? 3.8f : 1.35f)
                               + Mathf.Sin(t * 1.25f) * 0.75f;
            float heelFactor = _activeVessel.Style == MarineStyle.Sailboat ? 6.5f : (spec.length < 10f ? -6.2f : -2.6f);
            float roll = _rudderSmooth * heelFactor * Mathf.Clamp01(Mathf.Abs(_speed) / 6f) + Mathf.Sin(t * 0.95f + 1.1f) * 1.1f;

            _activeVessel.Root.SetPositionAndRotation(nextPos, Quaternion.Euler(surgePitch, _yaw, roll));
            SyncCaptainOnBridge(pm);

            // Continuous world-space Kelvin V-wake ribbon, curved bow wave collar & pooled spray (forward + reverse!)
            Vector3 right = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
            MarineWakeSystem.EnsureInstance().ReportVessel(
                _activeVessel.Root,
                _activeVessel.Style,
                nextPos,
                fwd,
                right,
                spec.length,
                spec.halfBeam,
                _speed,
                spec.maxSpeed,
                baseWaterY);

            RefreshNavalHud(force: false);
        }

        public static bool IsNavigableWater(float x, float z, float minOffshore, float halfBeam, bool marinaBasin = false)
        {
            if (marinaBasin)
            {
                return Mathf.Abs(x - MarinaWaterCenter.x) <= (MarinaWaterHalf.x - halfBeam) &&
                       Mathf.Abs(z - MarinaWaterCenter.y) <= (MarinaWaterHalf.y - halfBeam);
            }

            // 1. Inside Göksu / Bosphorus Strait Channel (connects smoothly at |Z| > 380m into the 360° Open Ocean!)
            float wallMargin = halfBeam + 1.8f;
            bool inStraitX = x >= StraitMinX + wallMargin && x <= StraitMaxX - wallMargin;
            bool inStraitZ = Mathf.Abs(z) <= StraitHalfZ;
            if (inStraitX && inStraitZ)
            {
                float dxK = x - KizKulesiPos.x;
                float dzK = z - KizKulesiPos.y;
                float minKiz = KizKulesiRadius + halfBeam + 1.5f;
                if (dxK * dxK + dzK * dzK < minKiz * minKiz) return false;
                return true;
            }

            // 2. Outside the organic rounded island coastline in the 360° Open Ocean (up to 540m offshore)
            float offshore = IslandDesertedOceanBuilder.SignedDistanceToCoast(x, z);
            return offshore >= minOffshore && offshore <= 540f;
        }

        private static bool TryClampToNavigableWater(Vector3 prev, ref Vector3 next, MarineSpec spec, bool marinaBasin)
        {
            // Push smoothly away from Kız Kulesi Islet first if inside strait
            if (!marinaBasin)
            {
                float dxK = next.x - KizKulesiPos.x;
                float dzK = next.z - KizKulesiPos.y;
                float minKiz = KizKulesiRadius + spec.halfBeam + 1.8f;
                float d2 = dxK * dxK + dzK * dzK;
                if (d2 < minKiz * minKiz)
                {
                    float d = Mathf.Sqrt(Mathf.Max(0.0001f, d2));
                    next.x = KizKulesiPos.x + (dxK / d) * minKiz;
                    next.z = KizKulesiPos.y + (dzK / d) * minKiz;
                }
            }

            if (IsNavigableWater(next.x, next.z, spec.minOffshore, spec.halfBeam, marinaBasin))
                return true;

            // Try axis-sliding along X or Z so ships glide smoothly parallel to quays/coastlines instead of snagging!
            if (IsNavigableWater(prev.x, next.z, spec.minOffshore, spec.halfBeam, marinaBasin))
            {
                next.x = prev.x;
                return false;
            }
            if (IsNavigableWater(next.x, prev.z, spec.minOffshore, spec.halfBeam, marinaBasin))
            {
                next.z = prev.z;
                return false;
            }

            next.x = prev.x;
            next.z = prev.z;
            return false;
        }

        // =====================================================================
        // CAMERA RIG (360° Naval Chase Camera + 1st-Person Captain's Bridge POV)
        // =====================================================================
        public void ToggleBridgeCamera()
        {
            _bridgePov = !_bridgePov;
            _camVel = Vector3.zero;
            if (_camBtnLabel != null)
                _camBtnLabel.text = _bridgePov ? (En ? "Ship Cam" : "Dış Kamera") : (En ? "Bridge POV" : "Köprüüstü");
            GameFeelAudio.PlayUiClick();
        }

        private void SetNavalCameraActive(bool active)
        {
            if (_camRig == null) _camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_camRig == null) return;
            _camRig.ExternalCameraControl = active;
            _camVel = Vector3.zero;
            if (!active) _camRig.SnapBehindTargetImmediate();
        }

        private void LateUpdate()
        {
            if (!IsPiloting) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            float dt = Time.deltaTime;
            Vector2 look = InputHub.Instance != null ? InputHub.Instance.LookDelta : Vector2.zero;
            if (look.sqrMagnitude > 0.0001f)
            {
                _orbitYawOffset = Mathf.Repeat(_orbitYawOffset + look.x * 0.18f + 180f, 360f) - 180f;
                _orbitPitchOffset = Mathf.Clamp(_orbitPitchOffset - look.y * 0.12f, -12f, 22f);
            }
            else if (!_bridgePov && Mathf.Abs(_speed) > 1.5f)
            {
                // Gently recenter behind vessel course while cruising unless actively orbiting
                _orbitYawOffset = Mathf.Lerp(_orbitYawOffset, 0f, 1f - Mathf.Exp(-0.45f * dt));
            }

            MarineSpec spec = _activeVessel.Spec;
            Transform ship = _activeVessel.Root;

            if (_bridgePov)
            {
                Vector3 eyeLocal = spec.helmLocal + new Vector3(0f, spec.bridgeEyeOffsetY, 0.22f);
                Vector3 eye = ship.TransformPoint(eyeLocal);
                Quaternion bridgeRot = ship.rotation * Quaternion.Euler(
                    Mathf.Clamp(_orbitPitchOffset * 0.6f, -18f, 18f),
                    Mathf.Clamp(_orbitYawOffset, -85f, 85f),
                    0f);
                cam.transform.SetPositionAndRotation(eye, bridgeRot);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 68f, dt * 8f);
            }
            else
            {
                Quaternion orbitRot = Quaternion.Euler(0f, _yaw + _orbitYawOffset, 0f);
                float pitchLift = _orbitPitchOffset * (spec.camDist * 0.022f);
                Vector3 desiredPos = ship.position
                                     - (orbitRot * Vector3.forward) * spec.camDist
                                     + Vector3.up * Mathf.Max(1.8f, spec.camHeight + pitchLift);
                Vector3 lookTarget = ship.position
                                     + ship.forward * (spec.length * 0.12f)
                                     + Vector3.up * Mathf.Clamp(spec.camHeight * 0.36f, 0.9f, 5.2f);

                if ((cam.transform.position - desiredPos).sqrMagnitude > 220f * 220f)
                    cam.transform.position = desiredPos;
                else
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, desiredPos, ref _camVel, 0.14f, 120f, dt);

                Vector3 dir = lookTarget - cam.transform.position;
                if (dir.sqrMagnitude > 0.001f)
                {
                    Quaternion wantRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, wantRot, 1f - Mathf.Exp(-9f * dt));
                }
                float wantFov = Mathf.Lerp(58f, 65f, Mathf.Clamp01(Mathf.Abs(_speed) / Mathf.Max(10f, spec.maxSpeed)));
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantFov, dt * 5f);
            }
        }

        // =====================================================================
        // DOCKING HELPERS & BOSPHORUS CROSSING REWARD
        // =====================================================================
        private static int ClassifyStraitSide(Vector3 pos)
        {
            if (Mathf.Abs(pos.z) > StraitHalfZ + 40f) return 0;
            if (pos.x >= -655f && pos.x <= -480f) return 1;  // Asian Shore (Üsküdar / Moda / Kadıköy)
            if (pos.x <= -665f && pos.x >= -840f) return -1; // European Shore (Beşiktaş / Galata / Tarihi Yarımada)
            return 0;
        }

        private void CheckStraitCrossingDockBonus(PlayerModeController pm, Vector3 landedPos)
        {
            if (Time.time < _crossingRewardCooldown || _boardedStraitSide == 0) return;
            int arrivedSide = ClassifyStraitSide(landedPos);
            if (arrivedSide != 0 && arrivedSide != _boardedStraitSide)
            {
                _crossingRewardCooldown = Time.time + 75f;
                SaveManager.Instance?.AddMoney(85);
                NeighborhoodReputation.AddReputation(15, En ? "Strait Captain" : "Boğaz Kaptanı");
                GameFeelAudio.PlayMilestoneFanfare();
                pm.RaiseStatusMessage(En
                    ? "⚓ Intercontinental Strait Crossing Complete! Earned +85 ₺ & +15 Rep!"
                    : "⚓ Kıtalararası Boğaz Seferi Tamamlandı! +85 ₺ & +15 Saygınlık kazandın!");
            }
        }

        private void ResolveClosestSafeLandExit(Vector3 fromWaterPos, out Vector3 landPos, out float landYaw, NavalVessel vessel = null)
        {
            if (vessel != null && vessel.IsMarinaBasin)
            {
                landPos = new Vector3(-382.0f, 0.42f, -390.0f);
                landYaw = 0f;
                return;
            }

            float bestSq = float.MaxValue;
            Vector3 bestPos = new Vector3(-573.6f, 0.85f, -175.0f);
            float bestYaw = 90f;

            // Check all registered harbor piers
            for (int i = 0; i < _piers.Count; i++)
            {
                PierStation p = _piers[i];
                if (p.AssignedVessel != null && p.AssignedVessel.IsMarinaBasin) continue;
                float dSq = (p.LandPos - fromWaterPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestPos = p.LandPos + Vector3.up * 0.08f;
                    bestYaw = p.LandYaw;
                }
            }

            // Also check straight across onto the nearest Bosphorus Quay if currently inside the Strait!
            if (fromWaterPos.x >= StraitMinX - 15f && fromWaterPos.x <= StraitMaxX + 15f && Mathf.Abs(fromWaterPos.z) <= 350f)
            {
                float safeZ = Mathf.Abs(fromWaterPos.z) < 18f ? (fromWaterPos.z >= 0f ? 20f : -20f) : fromWaterPos.z;
                Vector3 asiaQuay = new(-573.4f, 0.86f, safeZ);
                Vector3 euroQuay = new(-746.6f, 0.86f, safeZ);
                if ((asiaQuay - fromWaterPos).sqrMagnitude < bestSq)
                {
                    bestSq = (asiaQuay - fromWaterPos).sqrMagnitude;
                    bestPos = asiaQuay;
                    bestYaw = 90f;
                }
                if ((euroQuay - fromWaterPos).sqrMagnitude < bestSq)
                {
                    bestSq = (euroQuay - fromWaterPos).sqrMagnitude;
                    bestPos = euroQuay;
                    bestYaw = 270f;
                }
            }

            // Check ocean wreck/coastal piers around the 360° island
            void TryOceanPier(float ang)
            {
                Vector3 c = SeaWrecks.PierAt(ang);
                Vector3 o = SeaWrecks.Outward(ang);
                Vector3 exit = c + o * 5.0f + Vector3.up * 0.65f;
                float dSq = (exit - fromWaterPos).sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    bestPos = exit;
                    bestYaw = Mathf.Atan2(-o.x, -o.z) * Mathf.Rad2Deg;
                }
            }

            TryOceanPier(0f);
            foreach (SeaWrecks.Yard y in SeaWrecks.Yards)
                TryOceanPier(y.Angle);

            landPos = bestPos;
            landYaw = bestYaw;
        }

        // =====================================================================
        // SHIP HORN AUDIO SYNTHESIS (Zero external audio bloat!)
        // =====================================================================
        private void InitAudio()
        {
            _hornSource = gameObject.AddComponent<AudioSource>();
            _hornSource.spatialBlend = 0f;
            _hornSource.playOnAwake = false;
            _hornSource.volume = 0.52f;
            _deepHornClip = BuildHornClip("ShipDeepFoghorn", 116f, 146.1f, 1.35f);
            _yachtHornClip = BuildHornClip("YachtTwinHorn", 246f, 311f, 0.85f);
        }

        public void PlayShipHorn()
        {
            if (_hornSource == null) return;
            bool heavy = _activeVessel == null ||
                         _activeVessel.Style == MarineStyle.Ferry ||
                         _activeVessel.Style == MarineStyle.Cargo ||
                         _activeVessel.Style == MarineStyle.Trawler ||
                         _activeVessel.Style == MarineStyle.Gulet;
            AudioClip clip = heavy ? _deepHornClip : _yachtHornClip;
            if (clip != null) _hornSource.PlayOneShot(clip, heavy ? 0.58f : 0.46f);
        }

        private static AudioClip BuildHornClip(string name, float f1, float f2, float duration)
        {
            const int rate = 22050;
            int samples = Mathf.RoundToInt(rate * duration);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((duration - t) / 0.22f);
                // Rich brassy harmonic overtone stack of a real Şehir Hatları / merchant ship air-whistle
                float sig = 0.50f * Mathf.Sin(2f * Mathf.PI * f1 * t)
                          + 0.34f * Mathf.Sin(2f * Mathf.PI * f2 * t)
                          + 0.18f * Mathf.Sin(2f * Mathf.PI * f1 * 2f * t)
                          + 0.10f * Mathf.Sin(2f * Mathf.PI * f2 * 3f * t);
                data[i] = Mathf.Clamp(sig * env * 0.72f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // MARITIME CAPTAIN HUD (OurWorldUiKit styled, safe-area & mobile touch ready)
        // =====================================================================
        private float _nextHudRefresh;

        private void RefreshNavalHud(bool force)
        {
            if (_hudText == null || _activeVessel == null) return;
            if (!force && Time.unscaledTime < _nextHudRefresh) return;
            _nextHudRefresh = Time.unscaledTime + 0.20f;

            float knots = Mathf.Abs(_speed) * 1.9438f;
            string gear = _speed < -0.4f ? (En ? "ASTERN" : "TORNİSTAN") : (_speed > 0.4f ? (En ? "AHEAD" : "İLERİ YOL") : (En ? "IDLE" : "STOP"));
            Vector3 p = _activeVessel.Root.position;
            string zone = _activeVessel.IsMarinaBasin
                ? (En ? "Mercan Cove Marina" : "Mercan Koyu Marinası")
                : (p.x >= StraitMinX - 10f && p.x <= StraitMaxX + 10f && Mathf.Abs(p.z) <= StraitHalfZ
                    ? (En ? "Göksu / Bosphorus Strait" : "Göksu Boğazı Hattı")
                    : (En ? "Open Island Sea" : "Açık Ada Denizi"));

            string title = En ? _activeVessel.Spec.titleEn.ToUpperInvariant() : _activeVessel.Spec.titleTr.ToUpperInvariant();
            _hudText.text = $"<b>⚓ {title}</b> · {knots:0.0} knot ({gear})\n{zone}";
        }

        private void BuildNavalHud()
        {
            OurWorldUiKit.EnsureInitialized();
            var cGo = new GameObject("Canvas_NavalFleet", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 168;
            OurWorldUiKit.ApplyResponsiveScaler(cGo.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            _hudRoot = new GameObject("NavalHudBar", typeof(RectTransform), typeof(Image));
            _hudRoot.transform.SetParent(safe, false);
            RectTransform rt = (RectTransform)_hudRoot.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -76f);
            rt.sizeDelta = new Vector2(860f, 80f);
            OurWorldUiKit.ApplyRounded(_hudRoot.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.04f, 0.10f, 0.18f, 0.93f));
            OurWorldUiKit.AddHairlineBorder(_hudRoot.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentTeal);
            OurWorldItemIcons.AttachLeftIconBadge(_hudRoot.transform, OurWorldItemIcons.Get(OurWorldIconId.Speedboat), 54f, 10f, OurWorldUiKit.AccentTeal);

            _hudText = OurWorldUiKit.CreateStretchText("NavalTxt", _hudRoot.transform, "", 17, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft, 76f, 6f);
            _hudText.supportRichText = true;
            _hudText.rectTransform.offsetMax = new Vector2(-438f, -6f);

            bool en = _hudEnglish = En;

            // 1. Ship Horn Button
            Button hornBtn = OurWorldUiKit.CreatePillButton("BtnHorn", _hudRoot.transform, en ? "Horn" : "Düdük", 15,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, PlayShipHorn);
            PlaceHudButton((RectTransform)hornBtn.transform, -352f, 84f);

            // 2. Bridge POV / Exterior Naval Camera Button
            Button camBtn = OurWorldUiKit.CreatePillButton("BtnCam", _hudRoot.transform, en ? "Bridge POV" : "Köprüüstü", 15,
                new Color(0.14f, 0.34f, 0.52f), Color.white, Color.clear, out _camBtnLabel, ToggleBridgeCamera);
            PlaceHudButton((RectTransform)camBtn.transform, -242f, 104f);

            // 3. Drop Anchor & Swim Button
            Button anchorBtn = OurWorldUiKit.CreatePillButton("BtnAnchor", _hudRoot.transform, en ? "Anchor & Swim" : "Demir At", 15,
                new Color(0.12f, 0.44f, 0.42f), Color.white, Color.clear, out _, DropAnchorAndSwim);
            PlaceHudButton((RectTransform)anchorBtn.transform, -132f, 104f);

            // 4. Dock to Nearest Pier Button
            Button dockBtn = OurWorldUiKit.CreatePillButton("BtnDockPier", _hudRoot.transform, en ? "Dock Pier" : "İskeleye İn", 15,
                new Color(0.58f, 0.18f, 0.18f), Color.white, Color.clear, out _, DockToNearestPier);
            PlaceHudButton((RectTransform)dockBtn.transform, -12f, 114f);

            _hudRoot.SetActive(false);
        }

        private static void PlaceHudButton(RectTransform rt, float rightOffsetX, float width)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(rightOffsetX, 0f);
            rt.sizeDelta = new Vector2(width, 50f);
        }
    }
}
