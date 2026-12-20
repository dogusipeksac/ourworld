using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Installs realistic swimming & aquatic sports across Our World at runtime:
    /// 1. Olympic 3-Lane 50m Swimming Race (LiveSwimRace) at Hamidiye Açık Yüzme Havuzu (16, 0, -40)
    ///    with floating lane ropes, 2 animated NPC rival swimmers, Dive-Start Reaction bar,
    ///    Rhythmic Stroke Boost bar, Freestyle/Breaststroke toggle, and Wall Flip Turns!
    /// 2. Acrobatic Springboard Diving (AcrobaticDivingBoard) using Blender 5.3 OW_DivingBoard.fbx
    ///    with spring charge, mid-air somersault/twist combos & live Jury Scoring (0.0 - 10.0)!
    /// 3. Swimmable WaterZone at Sultanbeyli Göleti (-198, 0, 0) + collectible glowing underwater pearls!
    /// </summary>
    public sealed class SwimWorldInstaller : MonoBehaviour
    {
        public static SwimWorldInstaller Instance { get; private set; }
        public static LiveSwimRace ActiveSwimRace { get; private set; }
        public static AcrobaticDivingBoard ActiveDivingBoard { get; private set; }

        private static readonly Vector3 PoolCenter = new Vector3(16.0f, 0.0f, -40.0f);
        private static readonly Vector3 LakeCenter = new Vector3(-198.0f, 0.0f, 0.0f);

        private readonly List<GameObject> _pearls = new List<GameObject>(8);
        private readonly List<float> _pearlBaseYs = new List<float>(8);
        private readonly List<Material> _ownedMats = new List<Material>(8);
        private Material _pearlMat;
        private bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_AquaticSportsAndLakeSwim");
            go.AddComponent<SwimWorldInstaller>();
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

        private IEnumerator Start()
        {
            yield return null;
            BuildPoolRaceAndDivingBoard();
            BuildLakeSwimmableZoneAndPearls();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandlePearlInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandlePearlInteracted;
            }
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // Gently bob & shimmer uncollected underwater pearls
            float t = Time.time;
            for (int i = 0; i < _pearls.Count; i++)
            {
                GameObject p = _pearls[i];
                if (p == null || !p.activeSelf) continue;
                p.transform.Rotate(0f, 55f * Time.deltaTime, 0f, Space.World);
                Vector3 pos = p.transform.localPosition;
                float baseY = i < _pearlBaseYs.Count ? _pearlBaseYs[i] : pos.y;
                pos.y = baseY + Mathf.Sin(t * 2.6f + i * 1.4f) * 0.12f;
                p.transform.localPosition = pos;
            }
        }

        private void BuildPoolRaceAndDivingBoard()
        {
            GameObject raceRoot = new GameObject("Hamidiye_SwimRaceArena");
            raceRoot.transform.SetParent(transform, false);
            raceRoot.transform.position = PoolCenter;

            // Floating Olympic Red-White-Blue Lane Ropes dividing the 3 lanes (z = -1.35 and z = +1.35)
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material buoyRed = new Material(lit) { color = new Color(0.92f, 0.20f, 0.18f) };
            Material buoyWhite = new Material(lit) { color = new Color(0.96f, 0.97f, 0.99f) };
            Material buoyBlue = new Material(lit) { color = new Color(0.14f, 0.48f, 0.90f) };
            _ownedMats.Add(buoyRed);
            _ownedMats.Add(buoyWhite);
            _ownedMats.Add(buoyBlue);

            float[] ropeZs = { -1.35f, 1.35f };
            for (int r = 0; r < ropeZs.Length; r++)
            {
                GameObject rope = new GameObject($"OlympicLaneRope_{r}");
                rope.transform.SetParent(raceRoot.transform, false);
                for (int b = 0; b < 26; b++)
                {
                    float bx = Mathf.Lerp(-6.5f, 6.5f, b / 25f);
                    GameObject buoy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    buoy.name = $"Buoy_{b}";
                    Destroy(buoy.GetComponent<Collider>());
                    buoy.transform.SetParent(rope.transform, false);
                    buoy.transform.localPosition = new Vector3(bx, 1.18f, ropeZs[r]);
                    buoy.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    buoy.transform.localScale = new Vector3(0.13f, 0.18f, 0.13f);
                    MeshRenderer mr = buoy.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.sharedMaterial = (b < 3 || b > 22) ? buoyRed : (b % 2 == 0 ? buoyWhite : buoyBlue);
                    }
                }
            }

            LiveSwimRace race = raceRoot.AddComponent<LiveSwimRace>();
            ActiveSwimRace = race;

            // Starting trigger stand on West/North pool entrance deck
            GameObject raceTrigGo = new GameObject("SwimRace_StartTrigger");
            raceTrigGo.transform.SetParent(raceRoot.transform, false);
            raceTrigGo.transform.localPosition = new Vector3(-7.6f, 1.45f, 3.6f);
            InteractableTrigger raceTrig = raceTrigGo.AddComponent<InteractableTrigger>();
            raceTrig.Configure(InteractableKind.SportsArena, "sport_swim_race", "ui.btn.interact", 3.4f);
            raceTrig.SetCustomPrompt(
                "50m Yüzme Yarışı Başlat (3 Kulvar · +95 ₺)",
                "Start 50m Swim Race (3 Lanes · +95 ₺)");

            // Blender 5.3.0 Olympic Springboard Diving Stand on South-West deck edge facing +X into pool!
            GameObject diveRoot = new GameObject("Hamidiye_DivingBoardArena");
            diveRoot.transform.SetParent(transform, false);
            diveRoot.transform.position = PoolCenter + new Vector3(-7.6f, 1.38f, 0.0f);
            diveRoot.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject diveBoard = OurWorldModelLibrary.InstantiateModel("OW_DivingBoard", diveRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one);
            WorldPhysicsSolidifier.EnsureSolidBoundsCollider(diveBoard, minSize: 0.30f, shrinkXZ: 0.92f);

            AcrobaticDivingBoard diving = diveRoot.AddComponent<AcrobaticDivingBoard>();
            diving.ConfigurePool(PoolCenter, waterY: 1.18f);
            ActiveDivingBoard = diving;

            GameObject diveTrigGo = new GameObject("DivingBoard_Trigger");
            diveTrigGo.transform.SetParent(diveRoot.transform, false);
            diveTrigGo.transform.localPosition = new Vector3(0f, 0.6f, -1.1f);
            InteractableTrigger diveTrig = diveTrigGo.AddComponent<InteractableTrigger>();
            diveTrig.Configure(InteractableKind.SportsArena, "sport_diving_board", "ui.btn.interact", 2.9f);
            diveTrig.SetCustomPrompt(
                "Tramplenden Akrobatik Dalış Yap! (Jüri Puanlı)",
                "Acrobatic Springboard Dive! (Judged Score)");
            WorldPlacementValidator.AuditBuilt("SwimRaceArena", raceRoot.transform); WorldPlacementValidator.AuditBuilt("DivingBoard", diveRoot.transform);
        }

        private void BuildLakeSwimmableZoneAndPearls()
        {
            // Make Sultanbeyli Lake genuinely swimmable!
            GameObject lakeZoneGo = new GameObject("SultanbeyliLake_SwimmableWaterZone");
            lakeZoneGo.transform.SetParent(transform, false);
            lakeZoneGo.transform.position = LakeCenter;
            WaterZone lakeWz = lakeZoneGo.AddComponent<WaterZone>();
            lakeWz.Configure(new Vector3(0f, -1.65f, 0f), new Vector3(48f, 4.4f, 36f), surfaceY: 0.08f, floorY: -3.50f);

            // Spawn 6 shimmering collectible Underwater Pearls (4 in Sultanbeyli Lake, 2 on Hamidiye Pool floor!)
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _pearlMat = new Material(unlit) { color = new Color(0.70f, 0.98f, 1.0f, 1f) };
            _ownedMats.Add(_pearlMat);

            Vector3[] spots =
            {
                PoolCenter + new Vector3(3.2f, 0.28f, -2.1f),
                PoolCenter + new Vector3(-2.6f, 0.28f, 2.2f),
                LakeCenter + new Vector3(11.5f, -0.85f, 4.5f),
                LakeCenter + new Vector3(8.0f, -0.85f, -5.5f),
                LakeCenter + new Vector3(-4.5f, -0.85f, 7.2f),
                LakeCenter + new Vector3(-8.0f, -0.85f, -6.0f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                GameObject pearl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pearl.name = $"SunkenPearl_{i + 1}";
                Destroy(pearl.GetComponent<Collider>());
                pearl.transform.SetParent(transform, false);
                pearl.transform.position = spots[i];
                pearl.transform.localScale = Vector3.one * 0.34f;
                MeshRenderer mr = pearl.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.sharedMaterial = _pearlMat;
                }

                InteractableTrigger trig = pearl.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, $"sunken_pearl_{i}", "ui.btn.interact", 2.6f);
                trig.SetCustomPrompt("Parlayan Sualtı İncisini Topla (+35 ₺)", "Collect Glowing Underwater Pearl (+35 ₺)");
                _pearls.Add(pearl);
                _pearlBaseYs.Add(pearl.transform.localPosition.y);
            }
        }

        private void HandlePearlInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            if (!trig.InteractableId.StartsWith("sunken_pearl_", StringComparison.Ordinal)) return;

            trig.gameObject.SetActive(false);
            SaveManager.Instance?.AddMoney(35);
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.PlayWaterSplash();
            GameFeelAudio.SpawnBurst(trig.transform.position + Vector3.up * 0.25f, new Color(0.55f, 0.96f, 1.0f), count: 14, spread: 0.55f);
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            NeighborhoodReputation.AddReputation(12, isEn ? "Underwater Pearl Found! (+35 ₺)" : "Sualtı İncisi Bulundu! (+35 ₺)");
            PlayerModeController.Instance?.RaiseStatusMessage(isEn
                ? "Collected a glowing underwater pearl! (+35 ₺ · +12 Rep)"
                : "Parlayan sualtı incisi toplandı! (+35 ₺ · +12 İtibar)");
        }
    }

    // =========================================================================
    // 1. OLYMPIC 3-LANE 50m SWIMMING RACE (IPlayableSportArena)
    // =========================================================================
    public sealed class LiveSwimRace : MonoBehaviour, IPlayableSportArena
    {
        private enum RacePhase { ReadyBlock, DivingIn, Swimming, FlipWindow, Finished }

        private const float LaneMinX = -6.2f;
        private const float LaneMaxX = 6.2f;
        private const float WaterBodyY = 0.42f;
        private const float DeckY = 1.44f;
        private const float HudMinInterval = 0.25f;

        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Vector3 _beginPos;
        private Quaternion _beginRot;

        private ProceduralHumanoid _rivalTop;
        private ProceduralHumanoid _rivalBot;
        private float _rivalTopX, _rivalBotX;
        private float _rivalTopYaw = 90f, _rivalBotYaw = 90f;
        private int _rivalTopLap, _rivalBotLap;
        private int _rivalTopDir, _rivalBotDir;
        private bool _rivalTopDone, _rivalBotDone;
        private float _rivalTopBoost, _rivalBotBoost;

        private RacePhase _phase;
        private SwimEventType _eventType = SwimEventType.Freestyle50m;
        private SwimEventSpec _eventSpec;
        private SwimDifficultyProfile _difficulty;
        private SwimRaceStats _stats;
        private bool _careerRecorded;

        // Career multipliers cached at race start (zero per-frame lookups)
        private float _careerSpeedMul = 1f;
        private float _careerTechBonus;
        private float _careerStaminaRegenMul = 1f;
        private float _careerStaminaDrainMul = 1f;

        private int _playerLap;
        private int _playerDir; // +1 going East, -1 going West
        private float _playerVisualYaw = 90f;
        private float _playerX;
        private float _playerSpeed;
        private float _stamina = 100f;
        private float _oxygen = 100f;
        private int _strokesSinceBreath;
        private bool _inHypoxia;
        private float _strokeEfficiency = 1.0f;
        private bool _breaststroke;
        private float _raceTimer;
        private float _rhythmCursor;
        private float _rhythmDir = 1f;
        private float _diveTimer;
        private Vector3 _diveStartPos;
        private Vector3 _diveEndPos;
        private int _strokeCombo;
        private bool _flipBonusClaimed;
        private int _playerFinishRank;
        private float _finishWaitTimer;
        private string _calloutText;
        private Color _calloutColor = new Color(0.28f, 0.94f, 0.84f);
        private float _calloutTimer;
        private float _splashTimer;
        private float _hudTickTimer;
        private int _cachedHudRev = -1;
        private string _cachedHudText = string.Empty;

        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public Vector3 ReturnPosition => _beginPos;
        public Quaternion ReturnRotation => _beginRot;
        public bool HasSecondaryAction => _player != null && (_phase == RacePhase.ReadyBlock || _phase == RacePhase.Swimming || _phase == RacePhase.FlipWindow);
        public bool AcceptsPrimaryAction => _player != null;

        // Public API for Career UI & Bot Playtest
        public SwimEventType CurrentEvent => _eventType;
        public SwimEventSpec CurrentEventSpec => _eventSpec;
        public SwimDifficultyProfile CurrentDifficulty => _difficulty;
        public float RaceTimer => _raceTimer;
        public float PlayerDistanceMeters => GetPlayerDistanceMeters();
        public int TargetDistanceMeters => _eventSpec.DistanceMeters > 0 ? _eventSpec.DistanceMeters : 50;
        public float PlayerOxygen => _oxygen;
        public float PlayerStamina => _stamina;
        public float RhythmCursor => _rhythmCursor;
        public int PlayerFinishRank => _playerFinishRank;
        public bool IsRaceFinished => _phase == RacePhase.Finished;
        public bool IsInFlipWindow => _phase == RacePhase.FlipWindow;
        public bool IsReadyOnBlock => _phase == RacePhase.ReadyBlock;
        public bool IsSwimmingPhase => _phase == RacePhase.Swimming;
        public SwimRaceStats GetRaceStats() => _stats;

        public void SelectEvent(SwimEventType evt)
        {
            _eventType = evt;
            _eventSpec = SwimEventSpec.Get(evt);
            if (_player != null && (_phase == RacePhase.ReadyBlock || _phase == RacePhase.Finished))
            {
                ResetRace();
            }
            HudRevision++;
        }

        public void CycleEvent()
        {
            int next = ((int)_eventType + 1) % 4;
            SelectEvent((SwimEventType)next);
            string evName = IsEn ? _eventSpec.NameEn : _eventSpec.NameTr;
            SetCallout(L($"Yarış: {evName}", $"Event: {evName}"), new Color(0.32f, 0.92f, 0.96f), 1.3f);
        }

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        private static string L(string tr, string en) => IsEn ? en : tr;

        private string GetLeagueLabel() => IsEn ? _difficulty.TierLabelEn : _difficulty.TierLabelTr;

        private void SetCallout(string text, Color color, float duration)
        {
            _calloutText = text;
            _calloutColor = color;
            _calloutTimer = duration;
            HudRevision++;
        }

        private void RefreshCareerMultipliers()
        {
            _careerSpeedMul = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Swimming);
            _careerTechBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Swimming);
            _careerStaminaRegenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
            _careerStaminaDrainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
            int tier = SportsCareerSimulation.GetSwimDifficultyTier();
            _difficulty = SwimDifficultyProfile.GetProfile(tier);
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            _player = player;
            _beginPos = player.transform.position;
            _beginRot = player.transform.rotation;
            _eventType = SwimEventType.Freestyle50m;
            _eventSpec = SwimEventSpec.Get(_eventType);
            RefreshCareerMultipliers();

            EnsureRivals(player.Humanoid);
            player.SetSeatedState(true);

            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                // Side-elevated Olympic broadcast camera looking smoothly across all 3 swimming lanes!
                _cameraRig.SetSportCameraOverride(true, distance: 10.6f, pitch: 30f, fov: 62f, lockYaw: 0f);
            }

            ResetRace();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
            string evName = IsEn ? _eventSpec.NameEn : _eventSpec.NameTr;
            SetCallout(L($"{GetLeagueLabel()} · {evName}! Hazırlan!", $"{GetLeagueLabel()} · {evName}! Get Ready!"), new Color(0.28f, 0.94f, 0.84f), 1.6f);
        }

        private void EnsureRivals(ProceduralHumanoid template)
        {
            if (template == null) return;
            if (_rivalTop == null)
            {
                Color c1 = new Color(0.92f, 0.30f, 0.22f);
                _rivalTop = ProceduralHumanoid.CloneVisible(template, transform);
                _rivalTop.name = "SwimRival_Lane1";
                TintRival(_rivalTop, c1);
                MixamoNpcSkin.TryAttach(_rivalTop, CharacterArchetype.SportyYouth, c1, leatherCoat: false, tintStrength: 0.85f);
            }
            if (_rivalBot == null)
            {
                Color c2 = new Color(0.96f, 0.72f, 0.14f);
                _rivalBot = ProceduralHumanoid.CloneVisible(template, transform);
                _rivalBot.name = "SwimRival_Lane3";
                TintRival(_rivalBot, c2);
                MixamoNpcSkin.TryAttach(_rivalBot, CharacterArchetype.SportyYouth, c2, leatherCoat: false, tintStrength: 0.85f);
            }
            _rivalTop.gameObject.SetActive(true);
            _rivalBot.gameObject.SetActive(true);
        }

        private static void TintRival(ProceduralHumanoid hum, Color col)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null || hum == null) return;
            Material m = new Material(lit) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            Renderer[] rends = hum.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                string n = rends[i].name.ToLowerInvariant();
                if (n.Contains("chest") || n.Contains("torso") || n.Contains("shirt") || n.Contains("arm"))
                {
                    rends[i].sharedMaterial = m;
                }
            }
        }

        private void ResetRace()
        {
            _eventSpec = SwimEventSpec.Get(_eventType);
            _phase = RacePhase.ReadyBlock;
            _careerRecorded = false;
            _playerLap = 0;
            _playerDir = 1;
            _playerVisualYaw = 90f;
            _playerX = LaneMinX - 0.85f;
            _playerSpeed = 0f;
            _stamina = 100f;
            _oxygen = 100f;
            _strokesSinceBreath = 0;
            _inHypoxia = false;
            _strokeEfficiency = 1.0f;
            _breaststroke = _eventSpec.ForcedBreaststroke;
            _raceTimer = 0f;
            _rhythmCursor = 0.08f;
            _rhythmDir = 1f;
            _strokeCombo = 0;
            _flipBonusClaimed = false;
            _playerFinishRank = 0;
            _finishWaitTimer = 0f;

            _rivalTopX = LaneMinX + 0.2f;
            _rivalBotX = LaneMinX + 0.2f;
            _rivalTopYaw = 90f;
            _rivalBotYaw = 90f;
            _rivalTopLap = 0;
            _rivalBotLap = 0;
            _rivalTopDir = 1;
            _rivalBotDir = 1;
            _rivalTopDone = false;
            _rivalBotDone = false;
            _rivalTopBoost = 0f;
            _rivalBotBoost = 0f;

            _stats = new SwimRaceStats
            {
                EventType = _eventType,
                DistanceMeters = _eventSpec.DistanceMeters,
                TotalTurns = Mathf.Max(0, _eventSpec.TotalLaps - 1),
                DifficultyTier = _difficulty.Tier
            };

            _player.TeleportTo(transform.TransformPoint(new Vector3(_playerX, DeckY, 0f)), Quaternion.Euler(0f, 90f, 0f));
            _player.Humanoid?.SetSwimming(false, 0f, false);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            // Olympic starting-block crouched track-start stance
            Vector3 blockEdge = transform.TransformPoint(new Vector3(_playerX + 0.26f, DeckY + 0.08f, 0f));
            _player.Humanoid?.SetDualHandAction(true,
                blockEdge - _player.transform.right * 0.19f,
                blockEdge + _player.transform.right * 0.19f,
                0.75f, 0.75f, spineLeanDeg: 44f, headPitchDeg: 18f, hipsDrop: 0.16f);

            if (_rivalTop != null)
            {
                _rivalTop.transform.localPosition = new Vector3(_rivalTopX, WaterBodyY, 2.55f);
                _rivalTop.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _rivalTop.SetSwimming(true, 0f, _eventSpec.ForcedBreaststroke);
            }
            if (_rivalBot != null)
            {
                _rivalBot.transform.localPosition = new Vector3(_rivalBotX, WaterBodyY, -2.55f);
                _rivalBot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _rivalBot.SetSwimming(true, 0f, _eventSpec.ForcedBreaststroke);
            }
            HudRevision++;
        }

        public void EndPlayerMatch()
        {
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }
            if (_player != null)
            {
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _player.Humanoid?.SetSwimming(false, 0f, false);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                _player.SetSeatedState(false);
            }
            _player = null;
            if (_rivalTop != null) _rivalTop.gameObject.SetActive(false);
            if (_rivalBot != null) _rivalBot.gameObject.SetActive(false);
        }

        public string ControlsHintKey() => "sports.swim.controls";

        public string PrimaryButtonLabel()
        {
            return _phase switch
            {
                RacePhase.ReadyBlock => L("DALIŞ ÇIKIŞI!", "DIVE START!"),
                RacePhase.FlipWindow => L("TAKLALI DÖN!", "FLIP TURN!"),
                RacePhase.Finished => L("Tekrar Yarış", "Race Again"),
                _ => L("KULAÇ!", "STROKE!")
            };
        }

        public string SecondaryButtonLabel()
        {
            if (_phase == RacePhase.ReadyBlock) return L("Yarış Değiştir", "Switch Event");
            if (_oxygen < 68f) return L("Nefes Al!", "Breathe!");
            if (_eventSpec.ForcedBreaststroke) return L("Nefes / Tempo", "Breathe / Pace");
            return _breaststroke ? L("Serbest Stil", "Freestyle") : L("Kurbağalama", "Breaststroke");
        }

        private float GetPlayerDistanceMeters()
        {
            float lapDist = _playerDir > 0
                ? Mathf.InverseLerp(LaneMinX, LaneMaxX, _playerX)
                : Mathf.InverseLerp(LaneMaxX, LaneMinX, _playerX);
            float maxDist = TargetDistanceMeters;
            return Mathf.Clamp((_playerLap + Mathf.Clamp01(lapDist)) * 12.5f, 0f, maxDist);
        }

        public string HudText()
        {
            if (_cachedHudRev == HudRevision && !string.IsNullOrEmpty(_cachedHudText))
            {
                return _cachedHudText;
            }
            _cachedHudRev = HudRevision;

            float meters = GetPlayerDistanceMeters();
            int targetM = TargetDistanceMeters;
            string evName = IsEn ? _eventSpec.NameEn : _eventSpec.NameTr;
            string style = _breaststroke ? L("Kurbağalama", "Breaststroke") : L("Serbest", "Freestyle");
            string unit = L("sn", "s");
            string oxyStr = L($"O₂ %{Mathf.RoundToInt(_oxygen)}", $"O₂ {Mathf.RoundToInt(_oxygen)}%");
            string status = _phase switch
            {
                RacePhase.ReadyBlock => L("Altın bölgede DALIŞ ÇIKIŞI yap! · İkinci Tuş: 50/100/200m veya Kurbağalama seç", "Tap DIVE START in GOLD zone! · Secondary: switch 50/100/200m or Breaststroke"),
                RacePhase.DivingIn => L("SUYA DALDIK! Su altı süzülme — ritim kulaçlarına hazırlan!", "SPLASH IN! Streamline glide — get ready for rhythm strokes!"),
                RacePhase.FlipWindow => L("DUVARA GELDİN! ŞİMDİ VUR -> Taklalı Dönüş Hızlanması (+O₂)!", "AT THE WALL! TAP NOW -> Flip Turn Boost (+O₂)!"),
                RacePhase.Finished => _playerFinishRank == 1
                    ? L($"1. ALTIN MADALYA! Süre: {_raceTimer:F2} {unit}{(_stats.IsPersonalBest ? " · YENİ REKOR!" : "")} (+{_stats.CareerPayoutTl} ₺) — Tekrar için Vur!",
                        $"1ST GOLD MEDAL! Time: {_raceTimer:F2}{unit}{(_stats.IsPersonalBest ? " · NEW PB!" : "")} (+{_stats.CareerPayoutTl} ₺) — Tap to Race Again!")
                    : L($"{_playerFinishRank}. Sırada Bitirdin ({_raceTimer:F2} {unit} · +{_stats.CareerPayoutTl} ₺) — Rövanş için Vur!",
                        $"Finished #{_playerFinishRank} ({_raceTimer:F2}{unit} · +{_stats.CareerPayoutTl} ₺) — Tap for Rematch!"),
                _ => _inHypoxia
                    ? L($"NEFESİN TÜKENDİ! İkinci tuşla NEFES AL! ({oxyStr})", $"LOW OXYGEN! Tap Secondary to BREATHE! ({oxyStr})")
                    : L($"Stil: {style} · {oxyStr} · Verim %{Mathf.RoundToInt(_strokeEfficiency * 100f)} · Seri x{_strokeCombo}",
                        $"Style: {style} · {oxyStr} · Eff {Mathf.RoundToInt(_strokeEfficiency * 100f)}% · Combo x{_strokeCombo}")
            };

            _cachedHudText = $"{evName} [{GetLeagueLabel()}]  ·  {meters:F1}m / {targetM}m  ·  {_raceTimer:F2} {unit}\n{status}";
            return _cachedHudText;
        }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                ShowStaminaBar = _player != null && _phase != RacePhase.Finished,
                StaminaFill01 = Mathf.Clamp01(_stamina / 100f),
                CalloutBadge = _calloutTimer > 0f ? _calloutText : null,
                CalloutColor = _calloutColor
            };

            if (_phase == RacePhase.ReadyBlock)
            {
                bool sweet = _rhythmCursor >= 0.62f && _rhythmCursor <= 0.88f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _rhythmCursor;
                state.PrimaryColor = sweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.90f, 0.84f);
                state.PrimaryLabel = sweet ? L("ALTIN ÇIKIŞ! ŞİMDİ VUR!", "GOLD START! TAP NOW!") : L("ÇIKIŞ TEPKİSİ", "START REACTION");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = 0.62f;
                state.SweetSpotMax01 = 0.88f;
            }
            else if (_phase == RacePhase.FlipWindow)
            {
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = 0.82f;
                state.PrimaryColor = new Color(1.0f, 0.84f, 0.20f);
                state.PrimaryLabel = L("DÖNÜŞ TAKLASI! ŞİMDİ VUR!", "FLIP TURN! TAP NOW!");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = 0.65f;
                state.SweetSpotMax01 = 0.95f;
            }
            else if (_phase == RacePhase.Swimming)
            {
                bool sweet = _rhythmCursor >= 0.56f && _rhythmCursor <= 0.92f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _rhythmCursor;
                state.PrimaryColor = sweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.88f, 0.96f);
                state.PrimaryLabel = sweet ? L("ALTIN KULAÇ!", "GOLD STROKE!") : L("KULAÇ RİTMİ", "STROKE RHYTHM");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = 0.56f;
                state.SweetSpotMax01 = 0.92f;
            }

            return state;
        }

        private float GetSwimStatSpeedScale()
        {
            // Maps _careerSpeedMul (1.00 at Lv.1 up to 1.41 at Lv.10 + Pro Swimsuit) into 1.00..1.24
            // so 50m Freestyle spans realistic ~24s (max stats + golden strokes) to ~40s (rookie/sloppy).
            return Mathf.Lerp(1.00f, 1.24f, Mathf.Clamp01((_careerSpeedMul - 1f) / 0.41f));
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;

            if (_phase == RacePhase.Finished)
            {
                if (_finishWaitTimer <= 0f)
                {
                    ResetRace();
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                }
                return;
            }

            if (_phase == RacePhase.ReadyBlock)
            {
                float sweetMin = Mathf.Max(0.54f, 0.62f - _careerTechBonus * 0.25f);
                float sweetMax = Mathf.Min(0.92f, 0.88f + _careerTechBonus * 0.14f);
                bool golden = _rhythmCursor >= sweetMin && _rhythmCursor <= sweetMax;
                float statScale = GetSwimStatSpeedScale();
                _phase = RacePhase.DivingIn;
                _diveTimer = 0f;
                _diveStartPos = new Vector3(_playerX, DeckY, 0f);
                // Realistic ~1.0-1.45m streamline dive entry past start wall (-6.2)
                _diveEndPos = new Vector3(golden ? -4.75f : -5.25f, WaterBodyY, 0f);
                _playerSpeed = Mathf.Min(2.15f, (golden ? 1.80f : 1.36f) * statScale);
                _stats.GoldenDiveStart = golden;
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimDiveStart, 0.62f);
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                if (golden)
                {
                    GameFeelAudio.TriggerHitstop(0.032f);
                    _cameraRig?.AddShake(0.12f, 0.16f);
                    SetCallout(L("ALTIN DALIŞ ÇIKIŞI! (+Süzülme Hızı)", "GOLDEN DIVE START! (+Streamline Burst)"), new Color(1.0f, 0.86f, 0.22f), 1.4f);
                }
                else
                {
                    SetCallout(L("TEMİZ ÇIKIŞ!", "CLEAN START!"), new Color(0.32f, 0.92f, 0.86f), 1.1f);
                }
                HudRevision++;
                return;
            }

            if (_phase == RacePhase.FlipWindow && !_flipBonusClaimed)
            {
                // Queue the perfect flip turn — executes cleanly when the swimmer actually reaches the wall
                // so the full 50m distance is swum without skipping meters!
                _flipBonusClaimed = true;
                _stats.PerfectTurns++;
                _stamina = Mathf.Min(100f, _stamina + 10f * _careerStaminaRegenMul);
                _oxygen = Mathf.Min(100f, _oxygen + 24f);
                _strokesSinceBreath = 0;
                _inHypoxia = false;
                SetCallout(L("MÜKEMMEL DÖNÜŞ TAKLASI! (+İtme & O₂)", "PERFECT FLIP TURN! (+Push & O₂)"), new Color(1.0f, 0.86f, 0.22f), 1.35f);
                HudRevision++;
                return;
            }

            if (_phase == RacePhase.Swimming)
            {
                float sweetMin = Mathf.Max(0.48f, 0.56f - _careerTechBonus * 0.28f);
                float sweetMax = Mathf.Min(0.95f, 0.92f + _careerTechBonus * 0.12f);
                bool golden = _rhythmCursor >= sweetMin && _rhythmCursor <= sweetMax;

                // Distance fatigue slightly raises stamina cost on later laps in 100m/200m
                float distFatigue = 1f + (_playerLap / Mathf.Max(4f, (float)_eventSpec.TotalLaps)) * 0.35f;
                float stamCost = (_breaststroke ? 3.2f : 5.4f) * distFatigue * _careerStaminaDrainMul;
                float oxyCost = (_breaststroke ? 6.5f : 11.0f) * _careerStaminaDrainMul;

                _strokesSinceBreath++;
                _oxygen = Mathf.Max(0f, _oxygen - oxyCost);

                // In Breaststroke, swimmer naturally surfaces to breathe every 2nd stroke
                if (_breaststroke && _strokesSinceBreath >= 2)
                {
                    TakeSwimBreath(silent: true);
                }

                if (_oxygen < 16f && !_inHypoxia)
                {
                    _inHypoxia = true;
                    _stats.HypoxiaEvents++;
                    SetCallout(L("NEFESİN TÜKENDİ! İkinci tuşla NEFES AL!", "OUT OF BREATH! Tap Secondary to BREATHE!"), new Color(0.98f, 0.34f, 0.28f), 1.3f);
                }

                float statScale = GetSwimStatSpeedScale();
                if (golden && _stamina >= 4f)
                {
                    _strokeCombo++;
                    _stats.GoldenStrokes++;
                    if (_strokeCombo > _stats.MaxStrokeCombo) _stats.MaxStrokeCombo = _strokeCombo;
                    _stamina = Mathf.Max(0f, _stamina - stamCost);
                    _strokeEfficiency = Mathf.Min(1.10f, _strokeEfficiency + 0.035f);

                    // Holding breath cleanly for 2-3 strokes gives a subtle hydrodynamic streamline edge
                    float breathStreamline = (!_inHypoxia && _strokesSinceBreath >= 2 && _strokesSinceBreath <= 4) ? 1.03f : 1.0f;
                    float hypoxiaPenalty = _inHypoxia ? 0.76f : 1.0f;
                    float comboBonus = Mathf.Min(0.16f, _strokeCombo * 0.025f);
                    float baseStroke = _breaststroke ? 1.18f : 1.38f;
                    _playerSpeed = Mathf.Min(2.22f, (baseStroke + comboBonus) * statScale * _strokeEfficiency * breathStreamline * hypoxiaPenalty);

                    GameFeelAudio.PlayWaterSplash();
                    GameFeelAudio.SpawnBurst(_player.transform.position + Vector3.up * 0.65f, new Color(0.72f, 0.96f, 1.0f), count: 8, spread: 0.45f);
                    if (_strokeCombo >= 3 && (_strokeCombo % 3 == 0))
                    {
                        SetCallout(L($"ALTIN KULAÇ SERİSİ x{_strokeCombo}!", $"GOLD STROKE COMBO x{_strokeCombo}!"), new Color(1.0f, 0.86f, 0.24f), 0.95f);
                    }
                    _rhythmCursor = 0.14f;
                    _rhythmDir = 1f;
                }
                else
                {
                    // Off-rhythm slap: water drag, lower efficiency, higher stamina drain
                    _strokeCombo = 0;
                    _stats.OffRhythmStrokes++;
                    _strokeEfficiency = Mathf.Max(0.82f, _strokeEfficiency - 0.06f);
                    _stamina = Mathf.Max(0f, _stamina - stamCost * 1.45f);
                    _playerSpeed = Mathf.Max(_playerSpeed * 0.92f, (_breaststroke ? 0.92f : 1.04f) * statScale);
                }
                HudRevision++;
            }
        }

        private void TakeSwimBreath(bool silent)
        {
            _oxygen = Mathf.Min(100f, _oxygen + 38f * _careerStaminaRegenMul);
            _stamina = Mathf.Min(100f, _stamina + 6f * _careerStaminaRegenMul);
            _strokesSinceBreath = 0;
            _inHypoxia = false;
            _stats.BreathsTaken++;
            // Small authentic head-turn drag trade-off when taking a breath
            _playerSpeed = Mathf.Max(1.05f, _playerSpeed - 0.10f);
            if (!silent)
            {
                GameFeelAudio.PlayWaterSplash();
                SetCallout(L($"TEMİZ NEFES! (O₂ %{Mathf.RoundToInt(_oxygen)})", $"CLEAN BREATH! (O₂ {Mathf.RoundToInt(_oxygen)}%)"), new Color(0.32f, 0.94f, 0.88f), 0.95f);
            }
        }

        public void TriggerPrimaryRelease(float holdSeconds) { }

        public void TriggerSecondaryAction()
        {
            if (_player == null) return;

            if (_phase == RacePhase.ReadyBlock)
            {
                CycleEvent();
                return;
            }

            if (_phase != RacePhase.Swimming && _phase != RacePhase.FlipWindow) return;

            // If oxygen is below 72% (or event locks style), Secondary takes a crisp breath!
            if (_oxygen < 72f || _eventSpec.ForcedBreaststroke)
            {
                TakeSwimBreath(silent: false);
                HudRevision++;
                return;
            }

            _breaststroke = !_breaststroke;
            SetCallout(_breaststroke
                ? L("KURBAĞALAMA (Enerji & O₂ Koruma)", "BREASTSTROKE (Save Stamina & O₂)")
                : L("SERBEST STİL (Maksimum Hız)", "FREESTYLE (Max Speed)"), new Color(0.32f, 0.92f, 0.96f), 1.1f);
            HudRevision++;
        }

        public void TriggerSecondaryRelease(float holdSeconds) { }

        private void ExecuteLapTurn()
        {
            _playerLap++;
            if (_playerLap >= _eventSpec.TotalLaps)
            {
                FinishRace();
                return;
            }
            _playerDir = -_playerDir;
            _phase = RacePhase.Swimming;
            _flipBonusClaimed = false;
            HudRevision++;
        }

        private void FinishRace()
        {
            if (_phase == RacePhase.Finished) return;
            _phase = RacePhase.Finished;
            _finishWaitTimer = 0.9f;
            int finishedBefore = (_rivalTopDone ? 1 : 0) + (_rivalBotDone ? 1 : 0);
            _playerFinishRank = finishedBefore + 1;
            bool won = _playerFinishRank == 1;

            _stats.FinishTimeSeconds = _raceTimer;
            _stats.Placement = _playerFinishRank;

            _player.Humanoid?.SetSwimming(true, 0.2f, _breaststroke);
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);

            // Strictly single career payout, PB recording & XP via SportsCareerSimulation!
            if (!_careerRecorded)
            {
                _careerRecorded = true;
                SportsCareerSimulation.RecordSwimRaceResult(ref _stats);
                SportMatchEvents.NotifyMatchFinished("sport_swim_race", won);
            }

            if (won)
            {
                GameFeelAudio.PlayCrowdCheer(bigCheer: true);
                GameFeelAudio.PlayMilestoneFanfare();
                string pbTag = _stats.IsPersonalBest ? L(" · YENİ REKOR!", " · NEW PB!") : string.Empty;
                SetCallout(L($"ALTIN MADALYA! ({_raceTimer:F2} sn{pbTag} · +{_stats.CareerPayoutTl} ₺)", $"GOLD MEDAL! ({_raceTimer:F2}s{pbTag} · +{_stats.CareerPayoutTl} ₺)"), new Color(1.0f, 0.86f, 0.22f), 2.8f);
            }
            else
            {
                GameFeelAudio.PlayCoinChime();
                string medalLbl = _playerFinishRank == 2 ? L("GÜMÜŞ MADALYA", "SILVER MEDAL") : L("BRONZ MADALYA", "BRONZE MEDAL");
                SetCallout(L($"{medalLbl} (#{_playerFinishRank} · {_raceTimer:F2} sn · +{_stats.CareerPayoutTl} ₺)", $"{medalLbl} (#{_playerFinishRank} · {_raceTimer:F2}s · +{_stats.CareerPayoutTl} ₺)"), new Color(0.42f, 0.82f, 1.0f), 2.4f);
            }

            HudRevision++;
        }

        private void Update()
        {
            if (_player == null) return;
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f) * Time.timeScale;
            if (_calloutTimer > 0f) { _calloutTimer -= dt; if (_calloutTimer <= 0f) HudRevision++; }
            if (_finishWaitTimer > 0f) _finishWaitTimer -= dt;

            if (_phase == RacePhase.ReadyBlock)
            {
                _rhythmCursor += _rhythmDir * dt * 1.12f;
                if (_rhythmCursor >= 1f) { _rhythmCursor = 1f; _rhythmDir = -1f; }
                else if (_rhythmCursor <= 0.05f) { _rhythmCursor = 0.05f; _rhythmDir = 1f; }
                return;
            }

            if (_phase == RacePhase.Finished) return;

            _raceTimer += dt;
            _hudTickTimer += dt;
            if (_hudTickTimer >= HudMinInterval)
            {
                _hudTickTimer = 0f;
                HudRevision++;
            }
            UpdateRivals(dt);

            if (_phase == RacePhase.DivingIn)
            {
                _diveTimer += dt;
                float u = Mathf.Clamp01(_diveTimer / 0.72f);
                Vector3 pos = Vector3.Lerp(_diveStartPos, _diveEndPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * 1.05f;
                _playerX = pos.x;
                _player.TeleportTo(transform.TransformPoint(pos), Quaternion.Euler(0f, 90f, 0f));
                if (u >= 1f)
                {
                    _phase = RacePhase.Swimming;
                    GameFeelAudio.PlayWaterSplash();
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(_diveEndPos + Vector3.up * 0.65f), new Color(0.80f, 0.98f, 1.0f), count: 18, spread: 0.72f);
                    HudRevision++;
                }
                return;
            }

            // Swimming & Wall Flip Turn phase
            float oscSpeed = _breaststroke ? 0.96f : 1.18f;
            _rhythmCursor += _rhythmDir * dt * oscSpeed;
            if (_rhythmCursor >= 1f) { _rhythmCursor = 1f; _rhythmDir = -1f; }
            else if (_rhythmCursor <= 0.04f) { _rhythmCursor = 0.04f; _rhythmDir = 1f; }

            // Passive stamina & oxygen recovery (faster in Breaststroke!)
            _stamina = Mathf.Min(100f, _stamina + (_breaststroke ? 12f : 5.5f) * _careerStaminaRegenMul * dt);
            if (_breaststroke)
            {
                _oxygen = Mathf.Min(100f, _oxygen + 7.5f * dt);
                if (_oxygen >= 30f) _inHypoxia = false;
            }
            else if (_oxygen <= 2f)
            {
                // Auto gasp-breath so player never gets permanently stuck at 0% O2, at a speed cost
                TakeSwimBreath(silent: true);
                _playerSpeed *= 0.80f;
            }

            // Distance fatigue slowly trims cruise speed on long events (100m/200m)
            float statScale = GetSwimStatSpeedScale();
            float lapRatio = Mathf.Clamp01(_playerLap / Mathf.Max(4f, (float)_eventSpec.TotalLaps));
            float fatigueFactor = 1f - lapRatio * (_eventSpec.TotalLaps > 4 ? 0.14f : 0.05f);
            float cruise = (_breaststroke ? 0.96f : 1.12f) * statScale * fatigueFactor;
            if (_stamina < 15f) cruise *= 0.80f;
            if (_inHypoxia) cruise *= 0.78f;
            _playerSpeed = Mathf.MoveTowards(_playerSpeed, cruise, 0.58f * dt);

            _playerX += _playerDir * _playerSpeed * dt;
            float targetYaw = _playerDir > 0 ? 90f : -90f;
            _playerVisualYaw = Mathf.MoveTowardsAngle(_playerVisualYaw, targetYaw, 520f * dt);
            _player.TeleportTo(transform.TransformPoint(new Vector3(_playerX, WaterBodyY, 0f)), Quaternion.Euler(0f, _playerVisualYaw, 0f));
            _player.Humanoid?.SetSwimming(true, _playerSpeed * 2.2f, _breaststroke);

            _splashTimer -= dt;
            if (_splashTimer <= 0f && _playerSpeed > 1.15f)
            {
                _splashTimer = _playerSpeed > 1.75f ? 0.18f : 0.28f;
                Vector3 wakePos = _player.transform.position - _player.transform.forward * 0.65f + Vector3.up * 0.58f;
                GameFeelAudio.SpawnBurst(wakePos, new Color(0.78f, 0.97f, 1.0f), count: _playerSpeed > 1.75f ? 6 : 4, spread: 0.34f);
            }

            // Detect approaching East / West pool wall -> Flip Turn Window (executes at wall, never skips distance!)
            float distToWall = _playerDir > 0 ? (LaneMaxX - _playerX) : (_playerX - LaneMinX);
            if (_playerLap < _eventSpec.TotalLaps - 1 && distToWall <= 1.65f && _phase != RacePhase.FlipWindow)
            {
                _phase = RacePhase.FlipWindow;
                _flipBonusClaimed = false;
                HudRevision++;
            }

            if (distToWall <= 0.12f)
            {
                _playerX = _playerDir > 0 ? LaneMaxX - 0.1f : LaneMinX + 0.1f;
                if (_playerLap >= _eventSpec.TotalLaps - 1)
                {
                    FinishRace();
                }
                else if (_flipBonusClaimed)
                {
                    // Execute queued perfect flip turn right at the wall!
                    _playerSpeed = Mathf.Min(2.15f, (_breaststroke ? 1.50f : 1.76f) * statScale);
                    _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimFlipTurn, 0.56f);
                    GameFeelAudio.PlayWaterSplash();
                    GameFeelAudio.SpawnBurst(_player.transform.position + Vector3.up * 0.5f, new Color(0.74f, 0.98f, 1.0f), count: 14, spread: 0.65f);
                    _cameraRig?.AddShake(0.11f, 0.14f);
                    ExecuteLapTurn();
                }
                else
                {
                    // Auto-turn if player missed the golden flip-turn window
                    _playerSpeed = 1.04f * statScale;
                    _oxygen = Mathf.Min(100f, _oxygen + 14f);
                    _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimFlipTurn, 0.44f);
                    ExecuteLapTurn();
                }
            }
        }

        private void UpdateRivals(float dt)
        {
            float styleScale = _eventSpec.ForcedBreaststroke ? 0.86f : 1.0f;
            float distScale = _eventSpec.TotalLaps >= 16 ? 0.88f : (_eventSpec.TotalLaps >= 8 ? 0.94f : 1.0f);
            float baseSpd1 = _difficulty.Rival1SpeedMps * styleScale * distScale;
            float baseSpd2 = _difficulty.Rival2SpeedMps * styleScale * distScale;
            StepRival(_rivalTop, ref _rivalTopX, ref _rivalTopYaw, ref _rivalTopLap, ref _rivalTopDir, ref _rivalTopDone, ref _rivalTopBoost, 2.55f, baseSpd1, dt);
            StepRival(_rivalBot, ref _rivalBotX, ref _rivalBotYaw, ref _rivalBotLap, ref _rivalBotDir, ref _rivalBotDone, ref _rivalBotBoost, -2.55f, baseSpd2, dt);
        }

        private void StepRival(ProceduralHumanoid hum, ref float rx, ref float rYaw, ref int lap, ref int dir, ref bool done, ref float turnBoost, float laneZ, float speed, float dt)
        {
            if (hum == null || done) return;
            if (turnBoost > 0f) turnBoost = Mathf.Max(0f, turnBoost - 0.55f * dt);
            bool finalLap = lap >= _eventSpec.TotalLaps - 1;
            float kick = finalLap ? _difficulty.FinalLapKick : 1.0f;
            float wave = 1f + Mathf.Sin(_raceTimer * 2.0f + laneZ) * 0.06f;
            float effSpeed = (speed * kick + turnBoost) * wave;
            rx += dir * effSpeed * dt;
            if ((dir > 0 && rx >= LaneMaxX) || (dir < 0 && rx <= LaneMinX))
            {
                rx = dir > 0 ? LaneMaxX : LaneMinX;
                lap++;
                if (lap >= _eventSpec.TotalLaps)
                {
                    done = true;
                    hum.SetSwimming(true, 0.2f, _eventSpec.ForcedBreaststroke);
                    return;
                }
                dir = -dir;
                turnBoost = _difficulty.TurnBoostMps;
                hum.PlaySportAnim(SportAnimKind.SwimFlipTurn, 0.48f);
            }
            float targetYaw = dir > 0 ? 90f : -90f;
            rYaw = Mathf.MoveTowardsAngle(rYaw, targetYaw, 500f * dt);
            hum.transform.localPosition = new Vector3(rx, WaterBodyY, laneZ);
            hum.transform.localRotation = Quaternion.Euler(0f, rYaw, 0f);
            hum.SetSwimming(true, effSpeed * 2.2f, _eventSpec.ForcedBreaststroke);
        }
    }

    // =========================================================================
    // 2. ACROBATIC SPRINGBOARD DIVING (OW_DivingBoard + JURY SCORING!)
    // =========================================================================
    public sealed class AcrobaticDivingBoard : MonoBehaviour, IPlayableSportArena
    {
        private enum DiveStage { ChargeSpring, Airborne, SplashScored }

        private Vector3 _poolCenter;
        private float _waterY = 1.18f;
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Vector3 _beginPos;
        private Quaternion _beginRot;

        private DiveStage _stage;
        private float _springCharge;
        private float _springDir = 1f;
        private float _airElapsed;
        private float _airDuration = 1.55f;
        private float _peakHeight = 4.4f;
        private int _flipsDone;
        private int _twistsDone;
        private float _currentTwistDeg;
        private float _juryScore;
        private float _scoreWaitTimer;
        private Vector3 _launchWorldPos;
        private Vector3 _entryWorldPos;
        private string _calloutText;
        private Color _calloutColor = new Color(1.0f, 0.86f, 0.24f);
        private float _calloutTimer;

        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public Vector3 ReturnPosition => _beginPos;
        public Quaternion ReturnRotation => _beginRot;
        public bool HasSecondaryAction => _player != null && _stage == DiveStage.Airborne;
        public bool AcceptsPrimaryAction => _player != null;

        public void ConfigurePool(Vector3 poolCenter, float waterY)
        {
            _poolCenter = poolCenter;
            _waterY = waterY;
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            _player = player;
            _beginPos = player.transform.position;
            _beginRot = player.transform.rotation;
            player.SetSeatedState(true);

            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(true, distance: 8.8f, pitch: 18f, fov: 62f, lockYaw: 18f);
            }

            ResetDive();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
        }

        private void ResetDive()
        {
            _stage = DiveStage.ChargeSpring;
            _springCharge = 0.12f;
            _springDir = 1f;
            _airElapsed = 0f;
            _flipsDone = 0;
            _twistsDone = 0;
            _currentTwistDeg = 0f;
            _juryScore = 0f;
            _calloutText = L("TRAMPLEN DALIŞI · Altın bölgede zıpla!", "SPRINGBOARD DIVE · Jump in the gold zone!");
            _calloutColor = new Color(0.28f, 0.94f, 0.86f);
            _calloutTimer = 1.8f;

            _launchWorldPos = transform.TransformPoint(new Vector3(0f, 1.24f, 2.15f));
            _entryWorldPos = new Vector3(_poolCenter.x - 1.8f, _waterY - 0.55f, _poolCenter.z);
            _player.TeleportTo(_launchWorldPos, transform.rotation);
            _player.Humanoid?.SetSwimming(false, 0f, false);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            HudRevision++;
        }

        public void EndPlayerMatch()
        {
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }
            if (_player != null)
            {
                _player.Humanoid?.PlaySportAnim(SportAnimKind.None);
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _player.Humanoid?.SetSwimming(false, 0f, false);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                _player.SetSeatedState(false);
            }
            _player = null;
        }

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        private static string L(string tr, string en) => IsEn ? en : tr;

        public string ControlsHintKey() => "sports.swim.controls";

        public string PrimaryButtonLabel()
        {
            return _stage switch
            {
                DiveStage.ChargeSpring => L("SIÇRA!", "JUMP!"),
                DiveStage.Airborne => L("TAKLA!", "FLIP!"),
                _ => L("Tekrar Atla", "Dive Again")
            };
        }

        public string SecondaryButtonLabel() => L("BURGU!", "TWIST!");

        public string HudText()
        {
            string status = _stage switch
            {
                DiveStage.ChargeSpring => L("Yay barı ALTIN bölgedeyken SIÇRA! (Yüksek atlayış = Çok takla)", "Tap JUMP in the GOLD spring zone! (Higher jump = More flips)"),
                DiveStage.Airborne => L($"HAVADASIN! Takla: {_flipsDone} · Burgu: {_twistsDone} — Suya girmeden kombinasyon yap!", $"AIRBORNE! Flips: {_flipsDone} · Twists: {_twistsDone} — Combo before splash!"),
                _ => L($"JÜRİ PUANI: {_juryScore:F1} / 10.0  ·  Tekrar atlamak için Vur!", $"JUDGES SCORE: {_juryScore:F1} / 10.0  ·  Tap Hit to Dive Again!")
            };
            return $"{L("Tramplen Akrobatik Dalış", "Acrobatic Springboard Diving")}  ·  {_flipsDone} {L("Takla", "Flips")} · {_twistsDone} {L("Burgu", "Twists")}\n{status}";
        }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                ShowStaminaBar = false,
                CalloutBadge = _calloutTimer > 0f ? _calloutText : null,
                CalloutColor = _calloutColor
            };

            if (_stage == DiveStage.ChargeSpring)
            {
                bool sweet = _springCharge >= 0.64f && _springCharge <= 0.90f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _springCharge;
                state.PrimaryColor = sweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.90f, 0.86f);
                state.PrimaryLabel = sweet ? L("ALTIN SIÇRAMA!", "GOLD LAUNCH!") : L("TRAMPLEN YAY GÜCÜ", "SPRINGBOARD POWER");
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = 0.64f;
                state.SweetSpotMax01 = 0.90f;
            }
            else if (_stage == DiveStage.Airborne)
            {
                float u = Mathf.Clamp01(_airElapsed / Mathf.Max(0.2f, _airDuration));
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = 1f - u;
                state.PrimaryColor = new Color(0.32f, 0.86f, 1.0f);
                state.PrimaryLabel = L("HAVADA KOMBİNASYON SÜRESİ", "AIR COMBO WINDOW");
                state.ShowSweetSpot = false;
            }

            return state;
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;

            if (_stage == DiveStage.SplashScored)
            {
                if (_scoreWaitTimer <= 0f) ResetDive();
                return;
            }

            if (_stage == DiveStage.ChargeSpring)
            {
                bool golden = _springCharge >= 0.64f && _springCharge <= 0.90f;
                _stage = DiveStage.Airborne;
                _airElapsed = 0f;
                _peakHeight = golden ? 4.85f : Mathf.Lerp(2.4f, 3.8f, _springCharge);
                _airDuration = golden ? 1.75f : 1.35f;
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimDiveStart, 0.55f);
                GameFeelAudio.PlaySlideWhoosh();
                _calloutText = golden
                    ? L("ALTIN SIÇRAMA! Havada Takla & Burgu bas!", "GOLD LAUNCH! Tap Flip & Twist mid-air!")
                    : L("ATLADIN! Havada Takla bas!", "LAUNCHED! Tap Flip mid-air!");
                _calloutColor = golden ? new Color(1.0f, 0.86f, 0.22f) : new Color(0.32f, 0.92f, 0.86f);
                _calloutTimer = 1.3f;
                HudRevision++;
                return;
            }

            if (_stage == DiveStage.Airborne && _flipsDone < 4)
            {
                _flipsDone++;
                _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimFlipTurn, 0.42f);
                GameFeelAudio.PlaySlideWhoosh();
                _calloutText = L($"{_flipsDone}x TAKLA!", $"{_flipsDone}x FLIP!");
                _calloutColor = new Color(1.0f, 0.86f, 0.24f);
                _calloutTimer = 0.9f;
                HudRevision++;
            }
        }

        public void TriggerPrimaryRelease(float holdSeconds) { }

        public void TriggerSecondaryAction()
        {
            if (_player == null || _stage != DiveStage.Airborne || _twistsDone >= 3) return;
            _twistsDone++;
            // Don't interrupt an active somersault flip animation with a dive-start pose.
            if (_flipsDone == 0)
            {
                _player.Humanoid?.PlaySportAnim(SportAnimKind.SwimDiveStart, 0.36f);
            }
            GameFeelAudio.PlayUiClick();
            _calloutText = L($"{_flipsDone}x TAKLA + {_twistsDone}x BURGU!", $"{_flipsDone}x FLIP + {_twistsDone}x TWIST!");
            _calloutColor = new Color(0.36f, 0.96f, 0.86f);
            _calloutTimer = 0.9f;
            HudRevision++;
        }

        public void TriggerSecondaryRelease(float holdSeconds) { }

        private void Update()
        {
            if (_player == null) return;
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_calloutTimer > 0f) { _calloutTimer -= dt; if (_calloutTimer <= 0f) HudRevision++; }
            if (_scoreWaitTimer > 0f) _scoreWaitTimer -= dt;

            if (_stage == DiveStage.ChargeSpring)
            {
                _springCharge += _springDir * dt * 1.18f;
                if (_springCharge >= 1f) { _springCharge = 1f; _springDir = -1f; }
                else if (_springCharge <= 0.08f) { _springCharge = 0.08f; _springDir = 1f; }
                // Subtle rhythmic knee-dip bounce while charging springboard launch
                _player.Humanoid?.SetDualHandAction(true, Vector3.zero, Vector3.zero, 0f, 0f,
                    spineLeanDeg: Mathf.Lerp(6f, 22f, _springCharge),
                    headPitchDeg: 6f,
                    hipsDrop: Mathf.Lerp(0.02f, 0.14f, _springCharge));
                return;
            }

            if (_stage == DiveStage.Airborne)
            {
                _airElapsed += dt;
                float u = Mathf.Clamp01(_airElapsed / _airDuration);
                Vector3 pos = Vector3.Lerp(_launchWorldPos, _entryWorldPos, u);
                pos.y += 4f * _peakHeight * u * (1f - u);
                float targetTwistDeg = _twistsDone * 360f;
                float twistSpeed = Mathf.Max(560f, (targetTwistDeg - _currentTwistDeg) * 7.5f);
                _currentTwistDeg = Mathf.MoveTowards(_currentTwistDeg, targetTwistDeg, twistSpeed * dt);
                _player.TeleportTo(pos, transform.rotation * Quaternion.Euler(0f, _currentTwistDeg, 0f));

                if (u >= 1f)
                {
                    CompleteDiveSplash();
                }
            }
        }

        private static readonly List<float> _recentDiveTimes = new List<float>();

        private void CompleteDiveSplash()
        {
            _stage = DiveStage.SplashScored;
            _scoreWaitTimer = 0.85f;
            _player.Humanoid?.SetSwimming(true, 0.2f, false);

            float rawScore = 5.4f + _flipsDone * 1.15f + _twistsDone * 0.85f + (_peakHeight > 4.2f ? 0.8f : 0.2f);
            _juryScore = Mathf.Clamp(Mathf.Round(rawScore * 10f) / 10f, 5.0f, 10.0f);

            GameFeelAudio.PlayWaterSplash();
            GameFeelAudio.SpawnBurst(_entryWorldPos + Vector3.up * 0.65f, new Color(0.84f, 0.98f, 1.0f), count: 24, spread: 0.95f);
            _cameraRig?.AddShake(0.16f, 0.22f);

            // Diminishing returns for back-to-back dives: unlimited 35–70 ₺ every few seconds paid ~900 ₺ a minute,
            // far above every job in town. Full pay for the first dives, then it tapers (resets after a 3 min break).
            float now = Time.time;
            _recentDiveTimes.RemoveAll(t => now - t > 180f);
            _recentDiveTimes.Add(now);
            float taper = 1f / (1f + Mathf.Max(0, _recentDiveTimes.Count - 3) * 0.6f);
            int cash = Mathf.Max(3, Mathf.RoundToInt(_juryScore * 7f * taper));
            SaveManager.Instance?.AddMoney(cash);
            if (_juryScore >= 8.5f)
            {
                GameFeelAudio.PlayCrowdCheer(bigCheer: true);
                NeighborhoodReputation.AddReputation(18, L($"Müthiş Tramplen Dalışı ({_juryScore:F1}/10 · +{cash} ₺)", $"Awesome Springboard Dive ({_juryScore:F1}/10 · +{cash} ₺)"));
            }
            else
            {
                GameFeelAudio.PlayCoinChime();
            }

            _calloutText = L($"JÜRİ PUANI: {_juryScore:F1} / 10.0  (+{cash} ₺)", $"JUDGES SCORE: {_juryScore:F1} / 10.0  (+{cash} ₺)");
            _calloutColor = _juryScore >= 8.5f ? new Color(1.0f, 0.86f, 0.22f) : new Color(0.32f, 0.94f, 0.86f);
            _calloutTimer = 3.2f;
            SportMatchEvents.NotifyMatchFinished("sport_diving_board", _juryScore >= 7.5f);
            HudRevision++;
        }
    }
}
