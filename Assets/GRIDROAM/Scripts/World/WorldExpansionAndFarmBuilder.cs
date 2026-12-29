using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Expands & beautifies the Our World open-world map at runtime (zero scene rebuild required!):
    /// 1. Expands the lush valley ground to 660x660 m + rings the 360-degree horizon with 28 rolling green Aydos Hills
    ///    and hilltop pine silhouettes (eliminates flat empty horizon edges!).
    /// 2. Builds EAST EXPANSION: Aydos Yeşil Vadi · Çiftlik & Bostan (country road from Selman St., wooden archway,
    ///    12 raised soil farm plots, stone water well, rotating windmill, red timber barn + Cow Pasture,
    ///    Chicken Coop & Run, Sheep Pen + Anatolian shepherd dog Karabaş, Village Market Stand, Farm Management Board,
    ///    tea pergola, tractor decor, and warm evening farm lanterns).
    /// 3. Builds HOME GARDEN BOSTAN (4 starter plots right beside Deniz's No:48 house!).
    /// 4. Builds WEST EXPANSION: Sultanbeyli Göleti & Aydos Çam Korusu (shimmering turquoise lake, lily pads & lotuses,
    ///    3 animated gliding ducks, wooden viewing pier with benches & lanterns, pine/blossom grove & picnic gazebos).
    /// 5. Beautifies existing Hamidiye plazas & avenues with spring cherry-blossom trees, flowerbeds, cypresses & signposts.
    /// </summary>
    public sealed class WorldExpansionAndFarmBuilder : MonoBehaviour
    {
        public static WorldExpansionAndFarmBuilder Instance { get; private set; }

        private Material _meadowMat;
        private Material _hillNearMat;
        private Material _hillFarMat;
        private Material _roadCountryMat;
        private Material _stonePathMat;
        private Material _woodTimberMat;
        private Material _woodLightMat;
        private Material _barnRedMat;
        private Material _roofTileMat;
        private Material _whiteTrimMat;
        private Material _drySoilMat;
        private Material _wetSoilMat;
        private Material _hayGoldMat;
        private Material _pineDarkMat;
        private Material _leafBrightMat;
        private Material _blossomPinkMat;
        private Material _flowerRedMat;
        private Material _flowerYellowMat;
        private Material _flowerPurpleMat;
        private Material _lakeWaterMat;
        private Material _sandShoreMat;
        private Material _tractorRedMat;
        private Material _darkMetalMat;

        private Transform _windmillBlades;
        private readonly List<(Transform duck, SkeletalClipPlayer skel, Vector3 center, float radius, float speed, float phase)> _ducks = new List<(Transform, SkeletalClipPlayer, Vector3, float, float, float)>();
        private readonly List<float> _duckAngles = new List<float>(4);
        private readonly List<float> _duckSpeedScales = new List<float>(4);
        private readonly List<bool> _duckInitialized = new List<bool>(4);
        private readonly List<Transform> _sprinklerHeads = new List<Transform>();
        private static readonly float[] DogTrotPhase = { 0f, 0.5f, 0.5f, 0f };
        private static readonly RaycastHit[] DogHits = new RaycastHit[4];
        private Transform _shepherdDog;
        private SkeletalClipPlayer _shepherdSkel;
        private Transform _shepherdHead;
        private Transform _shepherdTail;
        private readonly List<Transform> _shepherdLegs = new List<Transform>(4);
        private Vector3 _dogHome;
        private float _dogPhase;
        private float _dogWalkPhase;
        private float _dogCurrentSpeed;
        private float _dogWalkBlend;
        private bool _dogMoving;
        private bool _dogGalloping;
        private float _dogAngryTimer;
        private float _dogBiteCooldown;
        private float _dogHitCooldown;
        private float _duckHitCooldown;

        public static void CalmShepherdDog()
        {
            if (Instance != null)
            {
                Instance._dogAngryTimer = 0f;
                Instance._dogBiteCooldown = 0f;
            }
        }

        public void ProvokeShepherdDog(Vector3 attackerPos, bool defendingFarm = false)
        {
            if (_shepherdDog == null) return;
            _dogAngryTimer = 15.0f;
            _dogBiteCooldown = Mathf.Min(_dogBiteCooldown, 0.45f);
            NeighborhoodConsequenceSystem.EnsureInstance().PlayDogBark(0.80f);
            bool en = LocalizationService.IsEnglish;
            string line = defendingFarm
                ? (en ? "WOOF! GRRR!! (Defending the farm!)" : "HAV! HAV!! (Çiftliği koruyor!)")
                : (en ? "GRRR!! WOOF!! 🐾" : "HAV! HIRRR!! 🐾");
            NpcSpeechBubbleManager.Say(_shepherdDog, "Karabaş", line, 3.0f, NpcBubbleMood.Alert, 1.35f);
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            bool en = LocalizationService.IsEnglish;

            // 1. Check Anatolian Shepherd Dog Karabaş!
            if (_shepherdDog != null && _dogHitCooldown <= 0f)
            {
                Vector3 d = (_shepherdDog.position + Vector3.up * 0.65f) - strikeCenter;
                if (Mathf.Abs(d.y) < 1.6f)
                {
                    d.y = 0f;
                    float maxR = radius + 0.68f;
                    if (d.sqrMagnitude <= maxR * maxR)
                    {
                        _dogHitCooldown = 0.40f;
                        ProvokeShepherdDog(attackerPos, defendingFarm: false);
                        PlayerModeController.Instance?.RaiseStatusMessage(en
                            ? "🐕 Karabaş is furious and charging at you! (-14 Reputation)"
                            : "🐕 Çoban köpeği Karabaş öfkeyle üzerine saldırıyor! (-14 Saygınlık)");
                        NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                            NeighborhoodOffenseKind.HarmAnimal, _shepherdDog.position, "Karabaş", repPenalty: 14, immediateFineTl: 0, heatDelta: 1.3f);
                        return true;
                    }
                }
            }

            // 2. Check Sultanbeyli Lake Pond Ducks!
            if (_duckHitCooldown <= 0f)
            {
                float duckR = radius + 0.65f;
                for (int i = 0; i < _ducks.Count; i++)
                {
                    Transform duck = _ducks[i].duck;
                    if (duck == null) continue;
                    Vector3 d = (duck.position + Vector3.up * 0.25f) - strikeCenter;
                    if (Mathf.Abs(d.y) > 1.5f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude <= duckR * duckR)
                    {
                        _duckHitCooldown = 0.55f;
                        _duckAngles[i] += 0.95f;
                        VisualEffectsManager.SpawnWaterSplash(duck.position, bigDive: false);
                        NeighborhoodConsequenceSystem.EnsureInstance().PlayFarmAlarm(0.55f);
                        NpcSpeechBubbleManager.Say(duck, en ? "Pond Duck" : "Gölet Ördeği", en ? "QUACK!! 🦆" : "VAK VAK!! 🦆", 2.4f, NpcBubbleMood.Alert, 0.85f);
                        PlayerModeController.Instance?.RaiseStatusMessage(en
                            ? "⚠️ You startled the pond duck! (-5 Reputation)"
                            : "⚠️ Gölet ördeğini ürküttün! (-5 Saygınlık)");
                        NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                            NeighborhoodOffenseKind.HarmAnimal, duck.position, en ? "Pond Duck" : "Gölet Ördeği", repPenalty: 5, immediateFineTl: 0, heatDelta: 0.6f);
                        return true;
                    }
                }
            }

            return false;
        }

        private Transform _farmRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_ExpandedValleyAndFarm");
            go.AddComponent<WorldExpansionAndFarmBuilder>();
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
            ClearLegacyTightPerimeterWalls();
            BuildMaterials();
            BuildValleyGroundAndAydosHills();
            BuildHomeGardenBostan();
            BuildEastAydosFarmValley();
            BuildWestSultanbeyliLakeAndGrove();
            BeautifyHamidiyePlazasAndAvenues();
            RedistributeClusteredSelmanCars();

            FarmEconomyManager.OnAutoSprinklerUnlocked += HandleSprinklerUnlocked;

            // Refresh PlayerModeController interactable cache so every new plot, animal & stand is immediately interactive!
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
        }

        private readonly System.Collections.Generic.List<Material> _runtimeMats =
            new System.Collections.Generic.List<Material>(32);
        private readonly System.Collections.Generic.List<Mesh> _runtimeMeshes =
            new System.Collections.Generic.List<Mesh>(8);
        private readonly System.Collections.Generic.List<Texture2D> _runtimeTextures =
            new System.Collections.Generic.List<Texture2D>(8);


        private void OnDestroy()
        {
            FarmEconomyManager.OnAutoSprinklerUnlocked -= HandleSprinklerUnlocked;
            for (int i = 0; i < _runtimeMats.Count; i++)
            {
                if (_runtimeMats[i] != null) Destroy(_runtimeMats[i]);
            }
            for (int i = 0; i < _runtimeMeshes.Count; i++)
            {
                if (_runtimeMeshes[i] != null) Destroy(_runtimeMeshes[i]);
            }
            for (int i = 0; i < _runtimeTextures.Count; i++)
            {
                if (_runtimeTextures[i] != null) Destroy(_runtimeTextures[i]);
            }
            _runtimeMats.Clear();
            _runtimeMeshes.Clear();
            _runtimeTextures.Clear();
            if (Instance == this) Instance = null;
        }

        private float _zoneCullTimer;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;
            bool isAnd = Application.platform == RuntimePlatform.Android;

            // Distance-cull East Farm Valley across all platforms when player is > 210m away
            if (_farmRoot != null)
            {
                _zoneCullTimer -= dt;
                if (_zoneCullTimer <= 0f)
                {
                    _zoneCullTimer = 0.75f;
                    float dxF = playerPos.x - 182f;
                    float dzF = playerPos.z - (-4f);
                    bool showFarm = SoftCull.Show(_farmRoot.gameObject, new Vector3(182f, 0f, -4f), dxF * dxF + dzF * dzF, 210f);
                    if (_farmRoot.gameObject.activeSelf != showFarm)
                    {
                        _farmRoot.gameObject.SetActive(showFarm);
                    }
                }
            }

            float lakeDx = playerPos.x - (-192f);
            float lakeDz = playerPos.z;
            bool nearLake = (lakeDx * lakeDx + lakeDz * lakeDz) <= (isAnd ? 90f * 90f : 115f * 115f);

            float farmDx = playerPos.x - 182f;
            float farmDz = playerPos.z - (-6f);
            bool nearFarm = (farmDx * farmDx + farmDz * farmDz) <= (isAnd ? 105f * 105f : 135f * 135f);

            if (nearFarm && _windmillBlades != null)
            {
                _windmillBlades.Rotate(0f, 0f, -26f * dt, Space.Self);
            }

            // Gliding & dabbling pond ducks (only animate when near Sultanbeyli Lake!)
            if (nearLake)
            {
            while (_duckAngles.Count < _ducks.Count)
            {
                int idx = _duckAngles.Count;
                _duckAngles.Add(_ducks[idx].phase);
                _duckSpeedScales.Add(1f);
                _duckInitialized.Add(false);
            }
            for (int i = 0; i < _ducks.Count; i++)
            {
                var d = _ducks[i];
                if (d.duck == null) continue;
                float dabbleCycle = Mathf.Repeat(Time.time * 0.22f + d.phase, 1f);
                bool dabbling = dabbleCycle < 0.24f;
                float speedScale = Mathf.Lerp(_duckSpeedScales[i], dabbling ? 0.24f : 1.0f, 1f - Mathf.Exp(-4.5f * dt));
                _duckSpeedScales[i] = speedScale;
                float a = _duckAngles[i] + dt * d.speed * speedScale;
                _duckAngles[i] = a;

                float bob = Mathf.Sin(a * 3f) * 0.022f;
                Vector3 pos = d.center + new Vector3(Mathf.Cos(a) * d.radius, 0.09f + bob, Mathf.Sin(a) * d.radius * 0.72f);

                pos = LakeScenery.ClearPier(pos);

                if (!_duckInitialized[i])
                {
                    _duckInitialized[i] = true;
                    d.duck.position = pos;
                    Vector3 initDir = new Vector3(-Mathf.Sin(a) * d.radius, 0f, Mathf.Cos(a) * d.radius * 0.72f);
                    if (initDir.sqrMagnitude > 0.0001f)
                    {
                        d.duck.rotation = Quaternion.LookRotation(initDir.normalized, Vector3.up);
                    }
                    continue;
                }

                Vector3 prevPos = d.duck.position;
                d.duck.position = pos;
                Vector3 vel = pos - prevPos;
                vel.y = 0f;
                float waterSpd = vel.magnitude / dt;
                if (waterSpd > 0.02f)
                {
                    Quaternion yawRot = Quaternion.LookRotation(vel.normalized, Vector3.up);
                    if (d.skel != null && d.skel.HasClips)
                    {
                        float swimClipSpd = Mathf.Clamp(waterSpd / 2.2f, 0.7f, 1.35f);
                        d.skel.PlayClip(dabbling ? "Dabble" : "Swim", 0.30f, dabbling ? 1.0f : swimClipSpd);
                        float gentlePitch = Mathf.Sin(a * 2.4f) * 2.4f;
                        float gentleRoll = Mathf.Cos(a * 2.1f) * 3.2f;
                        d.duck.rotation = Quaternion.Slerp(d.duck.rotation, yawRot * Quaternion.Euler(gentlePitch, 0f, gentleRoll), 1f - Mathf.Exp(-6f * dt));
                    }
                    else
                    {
                        float dipPitch = dabbling ? Mathf.Sin((dabbleCycle / 0.24f) * Mathf.PI) * 26f : Mathf.Sin(a * 2.4f) * 3.5f;
                        float roll = Mathf.Cos(a * 2.1f) * 5.5f;
                        d.duck.rotation = Quaternion.Slerp(d.duck.rotation, yawRot * Quaternion.Euler(dipPitch, 0f, roll), 1f - Mathf.Exp(-7.5f * dt));
                    }
                }
            }
            } // end if (nearLake)

            if (!nearFarm && _dogAngryTimer <= 0f)
            {
                return;
            }

            // Anatolian shepherd dog Karabaş: defends the farm furiously when provoked, otherwise greets Deniz!
            if (_dogHitCooldown > 0f) _dogHitCooldown -= dt;
            if (_duckHitCooldown > 0f) _duckHitCooldown -= dt;
            if (_dogBiteCooldown > 0f) _dogBiteCooldown -= dt;

            if (_shepherdDog != null)
            {
                bool dogChasing = false;
                if (_dogAngryTimer > 0f)
                {
                    _dogAngryTimer -= dt;
                    PlayerModeController pm = PlayerModeController.Instance;
                    bool stopChase = pm == null || pm.IsModalLocked || pm.CurrentMode != ControlMode.OnFoot ||
                                     (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut);
                    if (stopChase)
                    {
                        _dogAngryTimer = 0f;
                    }
                    else
                    {
                        Vector3 pPos = pm.ActiveWorldPosition;
                        Vector3 toP = pPos - _shepherdDog.position;
                        toP.y = 0f;
                        float pDist = toP.magnitude;
                        if (pDist > 26f)
                        {
                            _dogAngryTimer = 0f;
                        }
                        else
                        {
                            dogChasing = true;
                            if (pDist > 0.05f)
                            {
                                Vector3 dir = toP / pDist;
                                _shepherdDog.rotation = Quaternion.Slerp(_shepherdDog.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                                if (pDist > 1.25f)
                                {
                                    Vector3 next = _shepherdDog.position + dir * (4.85f * dt);
                                    next.y = _dogHome.y;
                                    _shepherdDog.position = next;
                                    if (_shepherdSkel != null && _shepherdSkel.HasClips)
                                    {
                                        _shepherdSkel.PlayClip("Gallop", 0.14f, 1.45f);
                                    }
                                    else
                                    {
                                        _dogWalkPhase += dt * 16f;
                                        for (int i = 0; i < _shepherdLegs.Count; i++)
                                        {
                                            if (_shepherdLegs[i] == null) continue;
                                            float ang = Mathf.Sin(_dogWalkPhase + DogTrotPhase[i] * Mathf.PI * 2f) * 38f;
                                            _shepherdLegs[i].localRotation = Quaternion.Euler(ang, 0f, 0f);
                                        }
                                    }
                                }
                                else if (_dogBiteCooldown <= 0f)
                                {
                                    _dogBiteCooldown = 1.45f;
                                    NeighborhoodConsequenceSystem.EnsureInstance().PlayDogBark(0.82f);
                                    bool enB = LocalizationService.IsEnglish;
                                    NpcSpeechBubbleManager.Say(_shepherdDog, "Karabaş", enB ? "CHOMP!! GRRR!!" : "HAV!! ISIRDI!!", 2.0f, NpcBubbleMood.Alert, 1.35f);
                                    PlayerNeedsController.Instance?.TakeDamage(18f, _shepherdDog.position, enB ? "Karabaş (Guard Dog)" : "Çoban Köpeği Karabaş", heavyHit: true);
                                }
                            }
                        }
                    }
                }

                if (!dogChasing)
                {
                _dogPhase += dt * 0.52f;
                // Keep patrol safely between chicken coop fence (x=170) and sheep pen fence (x=180)
                Vector3 target = _dogHome + new Vector3(Mathf.Sin(_dogPhase) * 2.0f - 1.2f, 0f, Mathf.Cos(_dogPhase * 0.7f) * 3.4f);
                bool greetingPlayer = false;
                if (PlayerModeController.Instance != null)
                {
                    Vector3 pPos = PlayerModeController.Instance.ActiveWorldPosition;
                    Vector3 fromHome = pPos - _dogHome;
                    fromHome.y = 0f;
                    if (fromHome.sqrMagnitude < 14f * 14f)
                    {
                        greetingPlayer = true;
                        Vector3 greetSpot = _dogHome + Vector3.ClampMagnitude(fromHome, 6.5f);
                        Vector3 toP = pPos - greetSpot;
                        toP.y = 0f;
                        float toPMag = toP.magnitude;
                        if (toPMag < 1.8f && toPMag > 0.001f) greetSpot = pPos - (toP / toPMag) * 1.8f;
                        // Keep clear of chicken fence (x=170) and solid sheep fence (x=180, open gate at z=-19.6..-16.4)
                        bool inSheepGate = greetSpot.z >= -19.6f && greetSpot.z <= -16.4f;
                        greetSpot.x = Mathf.Clamp(greetSpot.x, 171.2f, inSheepGate ? 184f : 179.0f);
                        target = new Vector3(greetSpot.x, _dogHome.y, greetSpot.z);
                    }
                }

                Vector3 delta = target - _shepherdDog.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (!_dogMoving && dist > 0.36f) _dogMoving = true;
                else if (_dogMoving && dist < 0.16f) _dogMoving = false;

                if (!_dogGalloping && greetingPlayer && dist > 2.6f) _dogGalloping = true;
                else if (_dogGalloping && (!greetingPlayer || dist < 1.7f)) _dogGalloping = false;

                float desiredDogSpd = 0f;
                if (_dogMoving && dist > 0.02f)
                {
                    Vector3 dir = delta / dist;
                    float turnRate = greetingPlayer ? 7.5f : 5.8f;
                    _shepherdDog.rotation = Quaternion.Slerp(_shepherdDog.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-turnRate * dt));

                    float alignDot = Vector3.Dot(_shepherdDog.forward, dir);
                    float alignGate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.90f, alignDot));
                    float arriveGate = Mathf.Clamp01((dist - 0.10f) / 0.85f);
                    float maxDogSpd = _dogGalloping ? 2.65f : (greetingPlayer ? 1.85f : 1.45f);
                    desiredDogSpd = maxDogSpd * alignGate * arriveGate;
                }
                else if (greetingPlayer && PlayerModeController.Instance != null)
                {
                    Vector3 lookP = PlayerModeController.Instance.ActiveWorldPosition - _shepherdDog.position;
                    lookP.y = 0f;
                    if (lookP.sqrMagnitude > 0.02f)
                    {
                        _shepherdDog.rotation = Quaternion.Slerp(_shepherdDog.rotation, Quaternion.LookRotation(lookP.normalized, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                    }
                }

                _dogCurrentSpeed = Mathf.Lerp(_dogCurrentSpeed, desiredDogSpd, 1f - Mathf.Exp(-7f * dt));
                bool dogBlocked = false;
                if (_dogCurrentSpeed > 0.1f && (Time.frameCount & 1) == 0)
                {
                    int hits = Physics.SphereCastNonAlloc(_shepherdDog.position + Vector3.up * 0.62f, 0.28f,
                        _shepherdDog.forward, DogHits, 0.65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits; h++)
                    {
                        if (DogHits[h].collider == null || DogHits[h].collider.transform.IsChildOf(_shepherdDog)) continue;
                        if (DogHits[h].normal.y > 0.65f) continue;
                        if (DogHits[h].collider.GetComponentInParent<PlayerFootController>() != null) continue;
                        dogBlocked = true;
                        break;
                    }
                }
                if (dogBlocked)
                {
                    _dogCurrentSpeed = 0f;
                }
                else if (_dogCurrentSpeed > 0.01f)
                {
                    Vector3 nextDog = _shepherdDog.position + _shepherdDog.forward * (_dogCurrentSpeed * dt);
                    nextDog.y = _dogHome.y;
                    _shepherdDog.position = nextDog;
                }

                bool actuallyMoving = _dogCurrentSpeed > 0.12f;
                if (_shepherdSkel != null && _shepherdSkel.HasClips)
                {
                    if (actuallyMoving)
                    {
                        bool useGallop = _dogGalloping && _dogCurrentSpeed > 1.75f;
                        float clipSpd = Mathf.Clamp(_dogCurrentSpeed / (useGallop ? 2.4f : 1.4f), 0.6f, 1.6f);
                        _shepherdSkel.PlayClip(useGallop ? "Gallop" : "Walk", 0.24f, clipSpd);
                    }
                    else
                    {
                        _shepherdSkel.PlayClip(greetingPlayer ? "Happy" : "Idle", 0.28f, 1.0f);
                    }
                }
                else
                {
                    _dogWalkBlend = Mathf.Lerp(_dogWalkBlend, actuallyMoving ? Mathf.Clamp01(_dogCurrentSpeed / 1.45f) : 0f, 1f - Mathf.Exp(-9f * dt));
                    if (actuallyMoving || _dogWalkBlend > 0.02f)
                    {
                        if (actuallyMoving)
                        {
                            _dogWalkPhase += dt * (_dogCurrentSpeed * 5.8f);
                        }
                        float amp = (_dogGalloping ? 32f : 24f) * _dogWalkBlend;
                        float legRate = 1f - Mathf.Exp(-14f * dt);
                        for (int i = 0; i < _shepherdLegs.Count; i++)
                        {
                            if (_shepherdLegs[i] == null) continue;
                            float ang = Mathf.Sin(_dogWalkPhase + DogTrotPhase[i] * Mathf.PI * 2f) * amp;
                            _shepherdLegs[i].localRotation = Quaternion.Slerp(_shepherdLegs[i].localRotation, Quaternion.Euler(ang, 0f, 0f), legRate);
                        }
                    }
                    else
                    {
                        for (int i = 0; i < _shepherdLegs.Count; i++)
                        {
                            if (_shepherdLegs[i] != null)
                                _shepherdLegs[i].localRotation = Quaternion.Slerp(_shepherdLegs[i].localRotation, Quaternion.identity, 1f - Mathf.Exp(-8f * dt));
                        }
                    }
                    if (_shepherdHead != null)
                    {
                        float headPitch = greetingPlayer ? -12f : Mathf.Sin(_dogWalkPhase * 0.5f) * 5f * _dogWalkBlend;
                        float headYaw = greetingPlayer ? Mathf.Sin(Time.time * 2.5f) * 8f : Mathf.Sin(Time.time * 1.4f) * 16f;
                        _shepherdHead.localRotation = Quaternion.Slerp(_shepherdHead.localRotation, Quaternion.Euler(headPitch, headYaw, greetingPlayer ? 8f : 0f), 1f - Mathf.Exp(-8f * dt));
                    }
                    if (_shepherdTail != null)
                    {
                        float wagFreq = greetingPlayer ? 16f : 8.5f;
                        float wagAmp = greetingPlayer ? 38f : 22f;
                        Quaternion targetTail = Quaternion.Euler(greetingPlayer ? 22f : 12f, Mathf.Sin(Time.time * wagFreq) * wagAmp, 0f);
                        _shepherdTail.localRotation = Quaternion.Slerp(_shepherdTail.localRotation, targetTail, 1f - Mathf.Exp(-12f * dt));
                    }
                }
                }
            }

            // Spin auto-sprinklers if unlocked
            bool hasSprinkler = FarmEconomyManager.Data != null && FarmEconomyManager.Data.hasAutoSprinkler;
            if (hasSprinkler)
            {
                for (int i = 0; i < _sprinklerHeads.Count; i++)
                {
                    if (_sprinklerHeads[i] != null)
                    {
                        _sprinklerHeads[i].Rotate(0f, 180f * dt, 0f, Space.Self);
                    }
                }
            }
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _meadowMat = MakeMat(lit, "MAT_Exp_Meadow", new Color(0.24f, 0.45f, 0.19f), 0.10f);
            _hillNearMat = MakeMat(lit, "MAT_Exp_HillNear", Color.white, 0.02f);
            _hillFarMat = MakeMat(lit, "MAT_Exp_HillFar", new Color(0.84f, 0.90f, 0.95f), 0.02f);
            Texture2D hillNearTex = BuildAydosHillTexture(256, isFarRange: false);
            Texture2D hillFarTex = BuildAydosHillTexture(256, isFarRange: true);
            AssignAlbedoTexture(_hillNearMat, hillNearTex, new Vector2(2f, 1f));
            AssignAlbedoTexture(_hillFarMat, hillFarTex, new Vector2(2f, 1f));
            DisableDistantSpecular(_hillNearMat);
            DisableDistantSpecular(_hillFarMat);
            _roadCountryMat = MakeMat(lit, "MAT_Exp_CountryRoad", new Color(0.76f, 0.75f, 0.73f), 0.18f);
            BindThemePbr(_roadCountryMat, "hamidiye_asphalt_albedo", "hamidiye_asphalt_normal", new Vector2(14f, 2f), 0.65f);
            _stonePathMat = MakeMat(lit, "MAT_Exp_StonePath", new Color(0.86f, 0.83f, 0.78f), 0.22f);
            BindThemePbr(_stonePathMat, "ph_cobblestone_albedo", "ph_cobblestone_normal", new Vector2(4f, 14f), 0.75f);
            _woodTimberMat = MakeMat(lit, "MAT_Exp_WoodDark", new Color(0.58f, 0.44f, 0.30f), 0.20f);
            BindThemePbr(_woodTimberMat, "wood_oak_albedo", "wood_oak_normal", new Vector2(2f, 2f), 0.70f);
            _woodLightMat = MakeMat(lit, "MAT_Exp_WoodLight", new Color(0.84f, 0.70f, 0.54f), 0.24f);
            BindThemePbr(_woodLightMat, "ph_woodplanks_albedo", "ph_woodplanks_normal", new Vector2(4f, 2f), 0.75f);
            _barnRedMat = MakeMat(lit, "MAT_Exp_BarnRed", new Color(0.72f, 0.22f, 0.18f), 0.20f);
            BindThemePbr(_barnRedMat, "facade_plaster_weathered_albedo", "ph_plaster_normal", new Vector2(2f, 2f), 0.55f);
            _roofTileMat = MakeMat(lit, "MAT_Exp_RoofTile", new Color(0.86f, 0.76f, 0.70f), 0.24f);
            BindThemePbr(_roofTileMat, "ph_rooftiles_albedo", "ph_rooftiles_normal", new Vector2(4f, 3f), 0.80f);
            _whiteTrimMat = MakeMat(lit, "MAT_Exp_WhiteTrim", new Color(0.92f, 0.90f, 0.86f), 0.24f);
            BindThemePbr(_whiteTrimMat, "facade_plaster_weathered_albedo", "ph_plaster_normal", new Vector2(2f, 2f), 0.45f);
            _drySoilMat = MakeMat(lit, "MAT_Exp_DrySoil", new Color(0.56f, 0.42f, 0.28f), 0.08f);
            BindThemePbr(_drySoilMat, "ph_sand_albedo", "ph_sand_normal", new Vector2(6f, 6f), 0.85f);
            _wetSoilMat = MakeMat(lit, "MAT_Exp_WetSoil", new Color(0.30f, 0.20f, 0.12f), 0.38f);
            BindThemePbr(_wetSoilMat, "ph_sand_albedo", "ph_sand_normal", new Vector2(6f, 6f), 0.80f);
            _hayGoldMat = MakeMat(lit, "MAT_Exp_HayGold", new Color(0.86f, 0.72f, 0.30f), 0.10f);
            _pineDarkMat = MakeMat(lit, "MAT_Exp_PineDark", new Color(0.14f, 0.32f, 0.17f), 0.12f);
            _leafBrightMat = MakeMat(lit, "MAT_Exp_LeafBright", new Color(0.24f, 0.48f, 0.21f), 0.16f);
            _blossomPinkMat = MakeMat(lit, "MAT_Exp_BlossomPink", new Color(0.90f, 0.62f, 0.72f), 0.22f);
            _flowerRedMat = MakeMat(lit, "MAT_Exp_FlowerRed", new Color(0.88f, 0.22f, 0.22f), 0.26f);
            _flowerYellowMat = MakeMat(lit, "MAT_Exp_FlowerYellow", new Color(0.94f, 0.78f, 0.20f), 0.26f);
            _flowerPurpleMat = MakeMat(lit, "MAT_Exp_FlowerPurple", new Color(0.62f, 0.36f, 0.84f), 0.26f);

            // Realistic URP Lake Water: deep natural Istanbul pond teal-blue, crisp sky specular, dual-scroll ripple normal map!
            _lakeWaterMat = MakeMat(lit, "MAT_Exp_LakeWater", new Color(0.09f, 0.32f, 0.42f, 0.82f), 0.95f);
            if (_lakeWaterMat != null)
            {
                if (_lakeWaterMat.HasProperty("_Metallic")) _lakeWaterMat.SetFloat("_Metallic", 0.18f);
                if (_lakeWaterMat.HasProperty("_Surface")) _lakeWaterMat.SetFloat("_Surface", 1f);
                if (_lakeWaterMat.HasProperty("_SrcBlend")) _lakeWaterMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (_lakeWaterMat.HasProperty("_DstBlend")) _lakeWaterMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (_lakeWaterMat.HasProperty("_ZWrite")) _lakeWaterMat.SetInt("_ZWrite", 0);
                _lakeWaterMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _lakeWaterMat.renderQueue = (int)RenderQueue.Transparent;
                Texture2D lakeNormal = BuildLakeRippleNormalMap(128);
                if (_lakeWaterMat.HasProperty("_BumpMap"))
                {
                    _lakeWaterMat.SetTexture("_BumpMap", lakeNormal);
                    _lakeWaterMat.SetTextureScale("_BumpMap", new Vector2(16f, 12f));
                    if (_lakeWaterMat.HasProperty("_BumpScale")) _lakeWaterMat.SetFloat("_BumpScale", 0.65f);
                    _lakeWaterMat.EnableKeyword("_NORMALMAP");
                }
            }
            Texture2D lakeTex = BuildLakeRippleTexture(128);
            AssignAlbedoTexture(_lakeWaterMat, lakeTex, new Vector2(12f, 10f));
            _sandShoreMat = MakeMat(lit, "MAT_Exp_SandShore", new Color(0.86f, 0.82f, 0.72f), 0.16f);
            BindThemePbr(_sandShoreMat, "ph_sand_albedo", "ph_sand_normal", new Vector2(8f, 8f), 0.65f);
            _tractorRedMat = MakeMat(lit, "MAT_Exp_TractorRed", new Color(0.84f, 0.18f, 0.14f), 0.65f);
            _darkMetalMat = MakeMat(lit, "MAT_Exp_DarkMetal", new Color(0.18f, 0.19f, 0.21f), 0.45f);
            BindThemePbr(_meadowMat, "ph_grass_albedo", "ph_grass_normal", new Vector2(22f, 22f), 0.50f);
        }

        private static void BindThemePbr(Material m, string albedoName, string normalName, Vector2 tiling, float bumpScale = 0.7f)
        {
            if (m == null) return;
            if (!string.IsNullOrEmpty(albedoName))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoName);
                if (alb != null) AssignAlbedoTexture(m, alb, tiling);
            }
            if (!string.IsNullOrEmpty(normalName) && m.HasProperty("_BumpMap"))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalName);
                if (nrm != null)
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            WorldSurface.Adapt(m);
        }

        private Texture2D BuildLakeRippleNormalMap(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[size * size];
            float inv = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float v = y * inv * Mathf.PI * 2f;
                for (int x = 0; x < size; x++)
                {
                    float u = x * inv * Mathf.PI * 2f;
                    // Seamless multi-wave normal derivative for natural wind ripples on lake water
                    float dx = Mathf.Cos(u * 2f + v) * 0.28f + Mathf.Cos(u * 5f - v * 3f) * 0.18f + Mathf.Cos(u * 9f + v * 6f) * 0.08f;
                    float dy = Mathf.Sin(v * 3f - u * 2f) * 0.28f + Mathf.Sin(v * 6f + u * 4f) * 0.16f + Mathf.Sin(v * 10f - u * 5f) * 0.08f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    cols[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true, true);
            return tex;
        }

        private static void DisableDistantSpecular(Material m)
        {
            if (m == null) return;
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        private static void AssignAlbedoTexture(Material m, Texture2D tex, Vector2 tiling)
        {
            if (m == null || tex == null) return;
            if (m.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling);
            }
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_MainTex", tiling);
            }
        }

        /// <summary>
        /// Generates a natural rolling Anatolian mountain-ridge mesh (unit radius, unit height,
        /// UV.y = elevation 0..1) so horizon hills read as sculpted forested ridges instead of smooth spheres.
        /// </summary>
        private Mesh BuildOrganicMountainMesh(int seed)
        {
            const int segs = 22;
            const int rings = 9;
            float p1 = seed * 0.73f;
            float p2 = seed * 1.41f;
            float p3 = seed * 2.17f;

            var verts = new System.Collections.Generic.List<Vector3>((segs + 1) * (rings + 1));
            var uvs = new System.Collections.Generic.List<Vector2>((segs + 1) * (rings + 1));
            var tris = new System.Collections.Generic.List<int>(segs * rings * 6);

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings; // 0 = base skirt, 1 = summit
                float baseRadius = 1f - v;
                // Natural bell-ridge profile with broad sweeping foothills and distinct crest
                float elevProfile = Mathf.Pow(Mathf.Sin(v * Mathf.PI * 0.5f), 1.25f);

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;

                    float ridge1 = Mathf.Sin(theta * 2f + p1) * 0.16f;
                    float ridge2 = Mathf.Cos(theta * 3f - p2) * 0.11f;
                    float ridge3 = Mathf.Sin(theta * 5f + p3 + v * 2.4f) * 0.055f;

                    // Shoulder asymmetry tapers smoothly to 0 at summit & base skirt
                    float midMask = Mathf.Sin(v * Mathf.PI);
                    float rad = baseRadius * (1f + (ridge1 + ridge2 * 0.8f) * (0.4f + 0.6f * midMask));
                    float y = elevProfile * (1f + (ridge1 * 0.45f + ridge2 * 0.35f + ridge3) * (0.25f + 0.75f * midMask));
                    // Secondary shoulder peak offset
                    float shoulder = Mathf.Exp(-Mathf.Pow(v - 0.55f, 2f) * 16f) * Mathf.Max(0f, Mathf.Cos(theta - p1)) * 0.22f;
                    y = Mathf.Max(0f, y + shoulder);

                    verts.Add(new Vector3(Mathf.Cos(theta) * rad, y, Mathf.Sin(theta) * rad));
                    uvs.Add(new Vector2(u, Mathf.Clamp01(y)));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = (r + 1) * stride + s;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            Mesh mesh = new Mesh { name = $"AydosRidgeMesh_{seed}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        /// <summary>
        /// Pure-albedo procedural pine-forest + olive scrub + sunlit limestone ridge texture
        /// (zero normal map = zero distance shimmer on mobile/desktop!).
        /// </summary>
        private Texture2D BuildAydosHillTexture(int size, bool isFarRange)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            _runtimeTextures.Add(tex);

            Color forestLow = isFarRange ? new Color(0.16f, 0.28f, 0.24f) : new Color(0.14f, 0.31f, 0.14f);
            Color pineMid   = isFarRange ? new Color(0.22f, 0.34f, 0.27f) : new Color(0.22f, 0.42f, 0.17f);
            Color oliveHi   = isFarRange ? new Color(0.32f, 0.40f, 0.33f) : new Color(0.36f, 0.46f, 0.23f);
            Color rockRidge = isFarRange ? new Color(0.46f, 0.50f, 0.48f) : new Color(0.56f, 0.52f, 0.40f);

            Color[] pix = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0 = foothill forest, 1 = sunlit ridge crest
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    // Seamless periodic tree-canopy dapple using trigonometric harmonics + Perlin
                    float canopy = 0.5f
                        + 0.25f * Mathf.Sin(u * Mathf.PI * 12f + Mathf.Sin(v * 14f) * 1.4f)
                        + 0.15f * Mathf.Cos(u * Mathf.PI * 24f - v * 28f)
                        + 0.10f * Mathf.PerlinNoise(u * 10f + 3.1f, v * 10f + 7.4f);

                    float elev = Mathf.Clamp01(v + (canopy - 0.5f) * 0.22f);
                    Color c;
                    if (elev < 0.42f)
                    {
                        c = Color.Lerp(forestLow, pineMid, elev / 0.42f);
                    }
                    else if (elev < 0.76f)
                    {
                        c = Color.Lerp(pineMid, oliveHi, (elev - 0.42f) / 0.34f);
                    }
                    else
                    {
                        c = Color.Lerp(oliveHi, rockRidge, (elev - 0.76f) / 0.24f);
                    }

                    // Subtle dappled pine shadows so slopes feel richly vegetated from any distance
                    float dapple = Mathf.Lerp(0.84f, 1.12f, Mathf.Clamp01(canopy));
                    pix[y * size + x] = c * dapple;
                }
            }
            tex.SetPixels(pix);
            tex.Apply(true, false);
            return tex;
        }

        private Texture2D BuildLakeRippleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            _runtimeTextures.Add(tex);

            Color deepAqua = new Color(0.32f, 0.72f, 0.84f);
            Color crestGlint = new Color(0.88f, 0.98f, 1.00f);

            Color[] pix = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float w1 = Mathf.Sin((u * 4f + v * 2f) * Mathf.PI * 2f);
                    float w2 = Mathf.Cos((u * 3f - v * 5f) * Mathf.PI * 2f);
                    float w3 = Mathf.Sin((u * 7f + v * 6f) * Mathf.PI * 2f);
                    float caustic = Mathf.Pow(Mathf.Clamp01((w1 + w2 + w3 * 0.6f) * 0.25f + 0.5f), 2.8f);
                    pix[y * size + x] = Color.Lerp(deepAqua, crestGlint, caustic * 0.55f);
                }
            }
            tex.SetPixels(pix);
            tex.Apply(true, false);
            return tex;
        }

        private static void ClearLegacyTightPerimeterWalls()
        {
            string[] legacyObstacles =
            {
                "Hamidiye_DistrictPerimeter",
                "World_CountryFencePerimeter",
                // Legacy West-side street kiosks that overlapped the expanded Sultanbeyli Lake promenade & south gazebo
                "Eyyubi_WestBufe_3",
                "Eyyubi_WestBufe_4",
                "Eyyubi_WestBufe_5"
            };
            for (int i = 0; i < legacyObstacles.Length; i++)
            {
                GameObject old = GameObject.Find(legacyObstacles[i]);
                if (old != null)
                {
                    old.SetActive(false);
                }
            }

            // Offset Havadis_Mailbox cleanly away from Hamidiye_AveLamp_01 (-56.0, 180.5) so the streetlamp pole doesn't impale it!
            GameObject mailbox = GameObject.Find("Havadis_Mailbox");
            if (mailbox != null)
            {
                Vector3 mp = mailbox.transform.position;
                if (Mathf.Abs(mp.x + 56.0f) < 0.8f && Mathf.Abs(mp.z - 180.6f) < 0.8f)
                {
                    mailbox.transform.position = new Vector3(-53.6f, mp.y, mp.z);
                }
            }
        }

        // =====================================================================
        // 1. EXPANDED 980x980 VALLEY FLOOR + 360-DEGREE ROLLING AYDOS HILLS
        // =====================================================================
        private void BuildValleyGroundAndAydosHills()
        {
            Transform envRoot = new GameObject("ValleyGroundAndAydosHills").transform;
            envRoot.SetParent(transform, false);

            // Walkable island core ground strictly inside the rounded island oval (zero rectangular corner poke-outs;
            // IslandDesertedOceanBuilder's curved grass+beach mesh seamlessly fills the outer rounded coastline!),
            // split cleanly around Zümrüt Lake (X:-222..-174, Z:-18..+18),
            // Kuzey Plaza B1 Garage (X:-135..-90, Z:-52..-12), Mercan Cove (X:-430..-358, Z:-416..-372),
            // AND Göksu Strait (X:-745..-575) which opens straight into the surrounding ocean!
            (string name, Vector3 pos, Vector3 size)[] valleySlabs =
            {
                ("ExpandedValleyFloor_EastFar",        new Vector3(  165.0f, -0.545f,    0f), new Vector3(510f, 1.0f, 750f)),
                ("ExpandedValleyFloor_MallWest",       new Vector3( -154.5f, -0.545f,    0f), new Vector3( 39f, 1.0f, 840f)),
                ("ExpandedValleyFloor_MallNorth",      new Vector3( -112.5f, -0.545f,  204f), new Vector3( 45f, 1.0f, 432f)),
                ("ExpandedValleyFloor_MallSouth",      new Vector3( -112.5f, -0.545f, -236f), new Vector3( 45f, 1.0f, 368f)),
                ("ExpandedValleyFloor_North",          new Vector3( -198.0f, -0.545f,  219f), new Vector3( 48f, 1.0f, 402f)),
                ("ExpandedValleyFloor_South",          new Vector3( -198.0f, -0.545f, -219f), new Vector3( 48f, 1.0f, 402f)),
                // West of Zümrüt Lake, cleanly split around Mercan Cove & Göksu Strait:
                ("ExpandedValleyFloor_WestOfLake",     new Vector3( -290.0f, -0.545f,    0f), new Vector3(136f, 1.0f, 840f)),
                ("ExpandedValleyFloor_PasakoyNorth",   new Vector3( -394.0f, -0.545f,   24f), new Vector3( 72f, 1.0f, 792f)),
                ("ExpandedValleyFloor_PasakoySouth",   new Vector3( -394.0f, -0.545f, -420f), new Vector3( 72f, 1.0f,   8f)),
                ("ExpandedValleyFloor_AsiaShore",      new Vector3( -502.5f, -0.545f,    0f), new Vector3(145f, 1.0f, 840f)),
                ("ExpandedValleyFloor_EuropeWest",     new Vector3( -870.0f, -0.545f,    0f), new Vector3(250f, 1.0f, 700f))
            };
            for (int s = 0; s < valleySlabs.Length; s++)
            {
                GameObject slab = CreateBox(valleySlabs[s].name, envRoot, valleySlabs[s].pos, valleySlabs[s].size, _meadowMat, collider: true);
                slab.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            // Sunlit sandy lakebed floor at Y = -1.70m so underwater pearls & M23 sunken watch are reachable and visible!
            GameObject lakeBed = CreateBox("SultanbeyliLakeBed", envRoot, new Vector3(-198f, -1.95f, 0f),
                new Vector3(54f, 0.50f, 42f), _sandShoreMat, collider: true);
            lakeBed.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Safety abyss floor beneath the sculpted BosphorusBathymetry seabed (-1.85..-14.2m) & Paşaköy Marina Cove (top Y = -1.90m)
            GameObject bosphorusBed = CreateBox("BosphorusSeabedFloor", envRoot, new Vector3(-660f, -16.5f, 0f),
                new Vector3(176f, 0.50f, 886f), _sandShoreMat, collider: true);
            bosphorusBed.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject pasakoyBed = CreateBox("PasakoyCoveBedFloor", envRoot, new Vector3(-394f, -2.15f, -394f),
                new Vector3(76f, 0.50f, 48f), _sandShoreMat, collider: true);
            pasakoyBed.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Island mode: distant horizon mountain rings are intentionally omitted so the 360-degree horizon
            // around the island (X:-1005..+455, Z:-440..+440) is open, deserted ocean (built by IslandDesertedOceanBuilder).

            // Ensure main camera far clip plane comfortably shows the wide deserted ocean horizon
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.farClipPlane < 1850f)
            {
                mainCam.farClipPlane = 1850f;
            }
        }

        // =====================================================================
        // 2. HOME GARDEN BOSTAN (4 Starter Raised Plots beside Deniz's No:48 House!)
        // =====================================================================
        private void BuildHomeGardenBostan()
        {
            Transform homeRoot = new GameObject("HomeGardenBostan_No48").transform;
            homeRoot.SetParent(transform, false);

            // Cozy sunlit lawn & stepping stones at x=[-58.4..-52.0], z=[6.4..13.6] right beside No:48 driveway!
            CreateBox("HomeBostan_Path", homeRoot, new Vector3(-55.2f, 0.015f, 10.0f), new Vector3(6.4f, 0.03f, 7.2f), _stonePathMat, collider: false);

            // Low rustic whitewashed wooden garden fence (open south entry facing Selman St.!)
            WorldKit.Solid("FenceW", homeRoot, new Vector3(-58.4f, 0.42f, 10.0f), new Vector3(0.14f, 0.84f, 7.2f));
            WorldKit.Solid("FenceE", homeRoot, new Vector3(-52.0f, 0.42f, 10.0f), new Vector3(0.14f, 0.84f, 7.2f));
            WorldKit.Solid("FenceN", homeRoot, new Vector3(-55.2f, 0.42f, 13.6f), new Vector3(6.5f, 0.84f, 0.14f));

            for (int i = 0; i < 6; i++)
            {
                WorldKit.Place("Park_Picket", homeRoot, new Vector3(-58.4f, 0f, 7.0f + i * 1.2f), 180f);
                WorldKit.Place("Park_Picket", homeRoot, new Vector3(-52.0f, 0f, 7.0f + i * 1.2f));
                if (i < 5) WorldKit.Place("Park_Picket", homeRoot, new Vector3(-57.8f + i * 1.3f, 0f, 13.6f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 1f, 1.08f));
            }

            // Entrance sign
            CreateWorldSign(homeRoot, "EVİMİN BOSTANI", new Vector3(-57.6f, 0f, 6.5f), 0f, _woodTimberMat, new Color(0.24f, 0.64f, 0.34f));

            // 4 Starter Raised Soil Plots (pre-seed first plot with ripe Tomatoes on brand new saves!)
            Vector3[] homePlotCoords =
            {
                new Vector3(-56.6f, 0.02f,  8.4f),
                new Vector3(-53.8f, 0.02f,  8.4f),
                new Vector3(-56.6f, 0.02f, 11.4f),
                new Vector3(-53.8f, 0.02f, 11.4f)
            };

            for (int i = 0; i < homePlotCoords.Length; i++)
            {
                string pid = $"home_plot_{i + 1:00}";
                if (i == 0) EnsureStarterCropIfFresh(pid, FarmCropType.Tomato, 1.0f);
                SpawnFarmPlot(homeRoot, pid, homePlotCoords[i]);
            }

            BuildFarmManagementBoard(homeRoot, new Vector3(-53.6f, 0f, 6.5f));
            BuildSprinklerPole(homeRoot, new Vector3(-55.2f, 0f, 9.9f));
            HandleSprinklerUnlocked();

            // Cute cherry-blossom tree + cozy warm garden lantern framing Deniz's home garden
            SpawnBlossomTree(homeRoot, new Vector3(-59.2f, 0f, 13.8f), 0.92f);
            SpawnFarmLantern(homeRoot, new Vector3(-52.4f, 0f, 12.8f));
        }

        // =====================================================================
        // 3. EAST EXPANSION: AYDOS YEŞİL VADİ · ÇİFTLİK & BOSTAN
        // =====================================================================
        private void BuildEastAydosFarmValley()
        {
            _farmRoot = new GameObject("AydosFarmValley_East").transform;
            _farmRoot.SetParent(transform, false);

            // Scenic country road continuing straight East from Selman Sokağı (x = 108..148, z = 0)
            CreateBox("FarmCountryRoad", _farmRoot, new Vector3(128f, 0.02f, 0f), new Vector3(44f, 0.04f, 8.6f), _roadCountryMat, collider: false);

            // Cypress & Blossom tree boulevard lining Aydos Çiftlik Yolu (the car wash to the south and the auto service to the north stay open)
            for (int i = 0; i < 4; i++)
            {
                float rx = 113f + i * 7.8f;
                if (rx < 114f || rx > 134f) SpawnBlossomTree(_farmRoot, new Vector3(rx, 0f, 6.8f), 0.95f);
                if (rx + 2f < 116f || rx + 2f > 132f)
                {
                    SpawnPineTree(_farmRoot, new Vector3(rx + 2f, 0f, -6.8f), 1.05f);
                }
                if (i % 2 == 0)
                {
                    SpawnFarmLantern(_farmRoot, new Vector3(i == 0 ? 115.4f : 135.4f, 0f, 5.2f));
                }
            }

            // Grand Wooden Entrance Archway at (138, 0, 0)
            BuildFarmArchway(_farmRoot, new Vector3(138f, 0f, 0f));

            // The working farm itself (yard, fields, animals, machines) is Agro/AgroYard; here only what stands around it.
            BuildRotatingWindmill(_farmRoot, new Vector3(228f, 0f, -40f));
            BuildGazebo(_farmRoot, new Vector3(205f, 0f, -40f));
            BuildShepherdDog(_farmRoot, new Vector3(180f, 0f, -22.5f));
            SpawnFarmLantern(_farmRoot, new Vector3(144f, 0f, 4.2f));
            SpawnFarmLantern(_farmRoot, new Vector3(204f, 0f, 3.8f));
            SpawnFarmLantern(_farmRoot, new Vector3(201.5f, 0f, -36.5f));

            Vector3[] borderTrees =
            {
                new Vector3(145f, 0f, 39.5f), new Vector3(214f, 0f, -42f), new Vector3(196f, 0f, -42f),
                new Vector3(140f, 0f, -26f), new Vector3(154.6f, 0f, -34f), new Vector3(111.5f, 0f, 25f)
            };
            for (int i = 0; i < borderTrees.Length; i++)
            {
                if (i % 3 == 0) SpawnBlossomTree(_farmRoot, borderTrees[i], 1.05f);
                else SpawnPineTree(_farmRoot, borderTrees[i], 1.15f + (i % 3) * 0.15f);
            }
        }

        private void BuildFarmArchway(Transform parent, Vector3 pos)
        {
            Transform arch = new GameObject("AydosFarmArchway").transform;
            arch.SetParent(parent, false);
            arch.position = pos;

            WorldKit.Place("Farm_Arch", arch, Vector3.zero);
            WorldKit.Solid("PillarN", arch, new Vector3(0f, 2.4f,  4.8f), new Vector3(0.45f, 4.8f, 0.45f));
            WorldKit.Solid("PillarS", arch, new Vector3(0f, 2.4f, -4.8f), new Vector3(0.45f, 4.8f, 0.45f));

            GameObject txtObj = new GameObject("ArchText");
            txtObj.transform.SetParent(arch, false);
            txtObj.transform.localPosition = new Vector3(-0.39f, 4.72f, 0f);
            txtObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            TextMesh tm = txtObj.AddComponent<TextMesh>();
            tm.text = "AYDOS ÇİFTLİĞİ · BOSTAN & MANDIRA";
            tm.characterSize = 0.08f;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1f, 0.94f, 0.78f);

            SpawnHangingLantern(arch, new Vector3(0f, 4.15f,  3.6f));
            SpawnHangingLantern(arch, new Vector3(0f, 4.15f, -3.6f));
        }

        private void BuildFarmManagementBoard(Transform parent, Vector3 pos)
        {
            GameObject board = new GameObject("HomeGardenBoard");
            board.transform.SetParent(parent, false);
            board.transform.position = pos;

            WorldKit.Place("Park_Board", board.transform, Vector3.zero);
            WorldKit.Solid("PostL", board.transform, new Vector3(-1.1f, 1.15f, 0f), new Vector3(0.16f, 2.3f, 0.16f));
            WorldKit.Solid("PostR", board.transform, new Vector3( 1.1f, 1.15f, 0f), new Vector3(0.16f, 2.3f, 0.16f));

            GameObject txtObj = new GameObject("BoardText");
            txtObj.transform.SetParent(board.transform, false);
            txtObj.transform.localPosition = new Vector3(0f, 1.60f, -0.09f);
            TextMesh tm = txtObj.AddComponent<TextMesh>();
            tm.text = "TOHUM &\nBOSTAN";
            tm.characterSize = 0.055f;
            tm.fontSize = 40;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.12f, 0.24f, 0.14f);

            InteractableTrigger trig = board.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.FarmBoard, "home_garden_board", "ui.btn.talk", 3.4f);
            trig.SetCustomPrompt("Ev Bostanı · Tohum ve Satış", "Home Garden · Seeds & Sales");
        }

        private void SpawnFarmPlot(Transform parent, string plotId, Vector3 worldPos)
        {
            GameObject go = new GameObject($"FarmPlot_{plotId}");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            // Raised timber frame + rich soil top
            WorldKit.Place("Park_PlotFrame", go.transform, Vector3.zero);

            GameObject soil = CreateBox("SoilBed", go.transform, new Vector3(0f, 0.12f, 0f), new Vector3(2.22f, 0.22f, 1.80f), _drySoilMat, collider: false);
            MeshRenderer soilMr = soil.GetComponent<MeshRenderer>();

            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.FarmPlot, plotId, "ui.btn.talk", 2.8f);

            FarmPlotInteractable plot = go.AddComponent<FarmPlotInteractable>();
            plot.Initialize(plotId, trig, soilMr, _drySoilMat, _wetSoilMat);
        }

        private static void EnsureStarterCropIfFresh(string plotId, FarmCropType crop, float progress)
        {
            SaveData d = FarmEconomyManager.Data;
            if (d == null) return;
            if (d.farmPlots == null) d.farmPlots = new List<FarmPlotSaveEntry>();
            for (int i = 0; i < d.farmPlots.Count; i++)
            {
                if (d.farmPlots[i] != null && d.farmPlots[i].plotId == plotId) return; // Already persisted
            }
            d.farmPlots.Add(new FarmPlotSaveEntry
            {
                plotId = plotId,
                cropType = (int)crop,
                growthProgress = progress,
                isWatered = true
            });
        }

        private void BuildRotatingWindmill(Transform parent, Vector3 pos)
        {
            Transform wm = new GameObject("AydosWindmill").transform;
            wm.SetParent(parent, false);
            wm.SetPositionAndRotation(pos, Quaternion.Euler(0f, -90f, 0f));

            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_Windmill", wm, Vector3.zero, Quaternion.identity);
            if (fbx != null)
            {
                CapsuleCollider col = wm.gameObject.AddComponent<CapsuleCollider>(); // the tower is round
                col.center = new Vector3(0f, 3.6f, 0f);
                col.radius = 2.5f;
                col.height = 13f;
                _windmillBlades = OurWorldModelLibrary.FindPart(fbx.transform, "BladesPivot")
                               ?? OurWorldModelLibrary.FindPart(fbx.transform, "WindmillBlades");
                // Decorative golden wheat & corn bundles framing the stone windmill base!
                OurWorldModelLibrary.InstantiateModel("OW_Crop_Wheat", wm, new Vector3(3.1f, 0f, 2.2f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.35f);
                OurWorldModelLibrary.InstantiateModel("OW_Crop_Wheat", wm, new Vector3(-3.0f, 0f, 2.4f), Quaternion.Euler(0f, -35f, 0f), Vector3.one * 1.25f);
                OurWorldModelLibrary.InstantiateModel("OW_Crop_Corn", wm, new Vector3(3.3f, 0f, -2.0f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.15f);
                OurWorldModelLibrary.InstantiateModel("OW_Crop_Corn", wm, new Vector3(-3.2f, 0f, -1.9f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 1.10f);
                return;
            }

            // Fallback procedural windmill
            wm.rotation = Quaternion.identity;
            CreateCylinder("TowerBase", wm, new Vector3(0f, 3.2f, 0f), new Vector3(4.6f, 3.2f, 4.6f), _whiteTrimMat, collider: true);
            CreateCylinder("TowerTop", wm, new Vector3(0f, 7.6f, 0f), new Vector3(3.6f, 2.2f, 3.6f), _whiteTrimMat, collider: false);
            CreateSphere("RoofDome", wm, new Vector3(0f, 10.2f, 0f), new Vector3(4.2f, 2.8f, 4.2f), _roofTileMat);
            CreateBox("Door", wm, new Vector3(-2.25f, 1.2f, 0f), new Vector3(0.18f, 2.4f, 1.25f), _woodTimberMat, collider: false);

            GameObject hub = new GameObject("WindmillBladeHub");
            hub.transform.SetParent(wm, false);
            hub.transform.localPosition = new Vector3(-2.1f, 8.6f, 0f);
            hub.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _windmillBlades = hub.transform;

            CreateCylinder("HubCore", _windmillBlades, Vector3.zero, new Vector3(0.6f, 0.35f, 0.6f), _woodTimberMat, collider: false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                Transform arm = new GameObject($"Blade_{i}").transform;
                arm.SetParent(_windmillBlades, false);
                arm.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
                CreateBox("Spar", arm, new Vector3(0f, 2.8f, 0f), new Vector3(0.22f, 5.6f, 0.14f), _woodTimberMat, collider: false);
                CreateBox("Sail", arm, new Vector3(0.48f, 3.3f, 0.04f), new Vector3(0.95f, 4.0f, 0.05f), _whiteTrimMat, collider: false);
            }
        }

        private void BuildSprinklerPole(Transform parent, Vector3 pos)
        {
            Transform sp = new GameObject("AutoSprinkler").transform;
            sp.SetParent(parent, false);
            sp.position = pos;
            CreateCylinder("Pipe", sp, new Vector3(0f, 0.45f, 0f), new Vector3(0.12f, 0.45f, 0.12f), _darkMetalMat, collider: false);
            GameObject head = new GameObject("Head");
            head.transform.SetParent(sp, false);
            head.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            CreateBox("Bar", head.transform, Vector3.zero, new Vector3(0.65f, 0.08f, 0.08f), _flowerYellowMat, collider: false);
            _sprinklerHeads.Add(head.transform);
            sp.gameObject.SetActive(false);
        }

        private void HandleSprinklerUnlocked()
        {
            bool active = FarmEconomyManager.Data != null && FarmEconomyManager.Data.hasAutoSprinkler;
            for (int i = 0; i < _sprinklerHeads.Count; i++)
            {
                if (_sprinklerHeads[i] != null && _sprinklerHeads[i].parent != null)
                {
                    _sprinklerHeads[i].parent.gameObject.SetActive(active);
                }
            }
        }

        private void BuildShepherdDog(Transform parent, Vector3 pos)
        {
            GameObject dog = new GameObject("ShepherdDog_Karabas");
            dog.transform.SetParent(parent, false);
            dog.transform.position = pos;
            WorldPhysicsSolidifier.EnsureKinematicActorPhysics(dog, radius: 0.30f, height: 0.78f, centerY: 0.39f);
            _shepherdDog = dog.transform;
            _dogHome = pos;
            _shepherdLegs.Clear();

            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_ShepherdDog", _shepherdDog, Vector3.zero, Quaternion.identity);
            if (fbx != null)
            {
                _shepherdSkel = fbx.AddComponent<SkeletalClipPlayer>();
                if (!_shepherdSkel.Initialize("OW_ShepherdDog", "Idle", 0.5f))
                {
                    _shepherdSkel = null;
                    _shepherdHead = OurWorldModelLibrary.FindPart(fbx.transform, "HeadPivot");
                    _shepherdTail = OurWorldModelLibrary.FindPart(fbx.transform, "TailPivot");
                    string[] legNames = { "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR" };
                    for (int i = 0; i < legNames.Length; i++)
                    {
                        Transform leg = OurWorldModelLibrary.FindPart(fbx.transform, legNames[i]);
                        if (leg != null) _shepherdLegs.Add(leg);
                    }
                }
                return;
            }

            Material tanMat = MakeMat(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"), "MAT_DogTan", new Color(0.84f, 0.74f, 0.56f), 0.18f);
            CreateBox("Body", _shepherdDog, new Vector3(0f, 0.52f, 0f), new Vector3(0.38f, 0.34f, 0.86f), tanMat, collider: false);
            CreateBox("Head", _shepherdDog, new Vector3(0f, 0.72f, 0.46f), new Vector3(0.28f, 0.26f, 0.32f), tanMat, collider: false);
            CreateBox("Snout", _shepherdDog, new Vector3(0f, 0.66f, 0.66f), new Vector3(0.16f, 0.14f, 0.16f), _darkMetalMat, collider: false);
            CreateBox("EarL", _shepherdDog, new Vector3(-0.14f, 0.82f, 0.42f), new Vector3(0.08f, 0.14f, 0.08f), _darkMetalMat, collider: false);
            CreateBox("EarR", _shepherdDog, new Vector3( 0.14f, 0.82f, 0.42f), new Vector3(0.08f, 0.14f, 0.08f), _darkMetalMat, collider: false);
            CreateBox("LegFL", _shepherdDog, new Vector3(-0.12f, 0.22f,  0.28f), new Vector3(0.09f, 0.44f, 0.09f), tanMat, collider: false);
            CreateBox("LegFR", _shepherdDog, new Vector3( 0.12f, 0.22f,  0.28f), new Vector3(0.09f, 0.44f, 0.09f), tanMat, collider: false);
            CreateBox("LegBL", _shepherdDog, new Vector3(-0.12f, 0.22f, -0.28f), new Vector3(0.09f, 0.44f, 0.09f), tanMat, collider: false);
            CreateBox("LegBR", _shepherdDog, new Vector3( 0.12f, 0.22f, -0.28f), new Vector3(0.09f, 0.44f, 0.09f), tanMat, collider: false);

            GameObject tailPiv = new GameObject("Tail");
            tailPiv.transform.SetParent(_shepherdDog, false);
            tailPiv.transform.localPosition = new Vector3(0f, 0.62f, -0.42f);
            _shepherdTail = tailPiv.transform;
            CreateBox("TailMesh", _shepherdTail, new Vector3(0f, 0.14f, -0.06f), new Vector3(0.07f, 0.30f, 0.07f), tanMat, collider: false);
        }

        // =====================================================================
        // 4. WEST EXPANSION: SULTANBEYLİ GÖLETİ & AYDOS ÇAM KORUSU
        // =====================================================================
        private void BuildWestSultanbeyliLakeAndGrove()
        {
            Transform lakeRoot = new GameObject("SultanbeyliLakeAndPineGrove_West").transform;
            lakeRoot.SetParent(transform, false);

            // Scenic boulevard connecting West end of Selman Sokağı (x = -112..-168, z = 0)
            CreateBox("LakeBoulevard", lakeRoot, new Vector3(-138f, 0.02f, 0f), new Vector3(56f, 0.04f, 8.6f), _roadCountryMat, collider: false);
            CreateBox("LakePromenade", lakeRoot, new Vector3(-168f, 0.025f, 0f), new Vector3(8.5f, 0.05f, 38f), _stonePathMat, collider: false);

            // Gentle sandy underwater shore slopes around all 4 edges leading down to the deep -3.50m lakebed!
            CreateBox("LakeBankRamp_East",  lakeRoot, new Vector3(-177.8f, -1.72f,   0f), new Vector3(10.2f, 0.24f, 38f), _sandShoreMat, collider: true).transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            CreateBox("LakeBankRamp_West",  lakeRoot, new Vector3(-218.2f, -1.72f,   0f), new Vector3(10.2f, 0.24f, 38f), _sandShoreMat, collider: true).transform.localRotation = Quaternion.Euler(0f, 0f, -20f);
            CreateBox("LakeBankRamp_North", lakeRoot, new Vector3(-198.0f, -1.72f,  14.2f), new Vector3(50f, 0.24f, 10.2f), _sandShoreMat, collider: true).transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            CreateBox("LakeBankRamp_South", lakeRoot, new Vector3(-198.0f, -1.72f, -14.2f), new Vector3(50f, 0.24f, 10.2f), _sandShoreMat, collider: true).transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            // Deep sandy lakebed floor at y = -3.50m so players can dive underwater & swim among the fish schools!
            CreateBox("LakeDeepBedFloor",   lakeRoot, new Vector3(-198.0f, -3.62f,   0f), new Vector3(54f, 0.24f, 42f), _sandShoreMat, collider: true);
            lakeRoot.gameObject.AddComponent<LakeScenery>().Build();
            lakeRoot.gameObject.AddComponent<LakeFishSchool>();
            FishmongerShopSystem.EnsureInstance();
            IslandTaxiSystem.EnsureInstance();
            MultiStoryHouseInteriorSystem.EnsureInstance();
            // Register real deep swimmable WaterZone matching the -3.50m lakebed & LakeWater surface (y=+0.08m)
            WaterZone lakeWaterZone = lakeRoot.gameObject.AddComponent<WaterZone>();
            lakeWaterZone.Configure(
                center: new Vector3(-198f, -1.65f, 0f),
                size: new Vector3(52f, 4.4f, 40f),
                surfaceY: 0.08f,
                floorY: -3.50f);
            SpawnPineTree(lakeRoot, new Vector3(-215.4f,.48f,9.4f), 1.24f);
            SpawnPineTree(lakeRoot, new Vector3(-214.1f,.48f,10.3f), .74f);

            // Walkable envelopes stay independent of the plank gaps.
            var deck = new GameObject("PierDeck");
            deck.transform.SetParent(lakeRoot, false);
            deck.transform.localPosition = new Vector3(-175.5f,.36f,0);
            deck.AddComponent<BoxCollider>().size = new Vector3(15f,.16f,4.2f);
            var ramp = new GameObject("PierRamp");
            ramp.transform.SetParent(lakeRoot, false);
            ramp.transform.localPosition = new Vector3(-166.91f,.177f,0);
            ramp.transform.localRotation = Quaternion.Euler(0,0,-10);
            ramp.AddComponent<BoxCollider>().size = new Vector3(2.24f,.14f,4.2f);
            SpawnFarmLantern(lakeRoot, new Vector3(-182.2f, 0.44f,  1.8f));
            SpawnFarmLantern(lakeRoot, new Vector3(-182.2f, 0.44f, -1.8f));
            CreateWorldSign(lakeRoot, "KUZEYYAKA GÖLETİ", new Vector3(-166f, 0f, 4.8f), -90f, _woodTimberMat, new Color(0.14f, 0.56f, 0.68f));

            // 3 Rigged & Skeletal-Animated Swimming Pond Ducks (Blender MCP OW_PondDuck FBX!)
            for (int d = 0; d < 3; d++)
            {
                Transform duck = new GameObject($"PondDuck_{d}").transform;
                duck.SetParent(lakeRoot, false);
                SkeletalClipPlayer duckSkel = null;
                GameObject duckFbx = OurWorldModelLibrary.InstantiateModel("OW_PondDuck", duck, Vector3.zero, Quaternion.identity);
                if (duckFbx != null)
                {
                    if (d > 0)
                    {
                        OurWorldModelLibrary.TintMaterialByKeyword(duckFbx, "DuckEmerald", new Color(0.96f, 0.95f, 0.92f));
                    }
                    duckSkel = duckFbx.AddComponent<SkeletalClipPlayer>();
                    if (!duckSkel.Initialize("OW_PondDuck", "Swim", d * 1.4f))
                    {
                        duckSkel = null;
                    }
                }
                else
                {
                    CreateSphere("DuckBody", duck, new Vector3(0f, 0.12f, 0f), new Vector3(0.36f, 0.24f, 0.52f), _whiteTrimMat);
                    CreateSphere("DuckHead", duck, new Vector3(0f, 0.28f, 0.22f), new Vector3(0.20f, 0.20f, 0.22f), d == 0 ? _leafBrightMat : _whiteTrimMat);
                    CreateBox("DuckBeak", duck, new Vector3(0f, 0.26f, 0.36f), new Vector3(0.09f, 0.06f, 0.14f), _flowerYellowMat, collider: false);
                }
                _ducks.Add((duck, duckSkel, new Vector3(-198f + (d - 1) * 7f, 0f, (d - 1) * 5f), 5.5f + d * 2.2f, 0.36f + d * 0.08f, d * 2.1f));
            }

            // Lakeside Gazebos + Warm Promenade Lanterns + Lush Aydos Pine & Cherry-Blossom Grove!
            BuildGazebo(lakeRoot, new Vector3(-168f, 0f,  15f));
            BuildGazebo(lakeRoot, new Vector3(-168f, 0f, -25.5f));
            SpawnFarmLantern(lakeRoot, new Vector3(-164.5f, 0f,   9.3f));
            SpawnFarmLantern(lakeRoot, new Vector3(-163.5f, 0f, -9.8f));
            SpawnFarmLantern(lakeRoot, new Vector3(-164.5f, 0f,   3.4f));
            SpawnFlowerBed(lakeRoot, new Vector3(-166f, 0.03f,  8.5f), 90f);
            SpawnFlowerBed(lakeRoot, new Vector3(-166f, 0.03f, -8.5f), 90f);

            for (int i = 0; i < 24; i++)
            {
                float a = (i / 24f) * Mathf.PI * 2f;
                // Keep East pier approach clear
                if (Mathf.Cos(a) > 0.72f && Mathf.Abs(Mathf.Sin(a)) < 0.38f) continue;
                float rx = -198f + Mathf.Cos(a) * (35f + (i % 3) * 5f);
                float rz = Mathf.Sin(a) * (27f + (i % 2) * 6f);
                if (i % 4 == 0) SpawnBlossomTree(lakeRoot, new Vector3(rx, 0f, rz), 1.05f);
                else SpawnPineTree(lakeRoot, new Vector3(rx, 0f, rz), 1.15f + (i % 3) * 0.2f);
            }

            // Boulevard blossom trees & warm lanterns (keep x=[-156..-136] north side clear for Aydos Car Wash!)
            for (int i = 0; i < 5; i++)
            {
                float bx = -120f - i * 9.5f;
                if (bx > -136f || bx < -156f)
                {
                    SpawnBlossomTree(lakeRoot, new Vector3(bx, 0f, 6.8f), 0.95f);
                }
                SpawnPineTree(lakeRoot, new Vector3(bx, 0f, -6.8f), 1.05f);
                if (i % 2 == 0) SpawnFarmLantern(lakeRoot, new Vector3(bx + 4f, 0f, -5.2f));
            }
        }

        // =====================================================================
        // 5. HAMİDİYE NEIGHBORHOOD SCENIC BEAUTIFICATION
        // =====================================================================
        private void BeautifyHamidiyePlazasAndAvenues()
        {
            Transform beautyRoot = new GameObject("HamidiyeScenicBeautification").transform;
            beautyRoot.SetParent(transform, false);

            // Vibrant flowerbeds & cherry-blossom accents framing Fatih Bulvarı Clock Tower Plaza!
            // on the pavements: the plaza itself is the boulevard, and Fatih Kafe's stall and the corner block take the rest
            SpawnFlowerBed(beautyRoot, new Vector3(-9f, 0.02f, 130.5f), 0f);
            SpawnFlowerBed(beautyRoot, new Vector3( 9f, 0.02f, 130.5f), 0f);
            SpawnFlowerBed(beautyRoot, new Vector3(-9f, 0.02f, 153.4f), 0f);
            SpawnFlowerBed(beautyRoot, new Vector3( 1.5f, 0.02f, 153.4f), 0f);
            SpawnBlossomTree(beautyRoot, new Vector3(-17.5f, 0f, 145.5f), 1.05f);
            SpawnBlossomTree(beautyRoot, new Vector3( 17.5f, 0f, 145.5f), 1.05f);
            SpawnPineTree(beautyRoot, new Vector3(-26f, 0f, 148f), 1.2f);
            SpawnPineTree(beautyRoot, new Vector3( 26f, 0f, 148f), 1.2f);

            // Scenic directional guideposts on Selman Sokağı pointing East to Aydos Farm & West to Lake!
            CreateWorldSign(beautyRoot, "AYDOS ÇİFTLİĞİ →", new Vector3(107.6f, 0f, 5.8f), 0f, _woodTimberMat, new Color(0.20f, 0.62f, 0.34f));
            CreateWorldSign(beautyRoot, "← KUZEYYAKA GÖLETİ", new Vector3(-106f, 0f, 5.8f), 0f, _woodTimberMat, new Color(0.14f, 0.56f, 0.68f));

            // Colorful flowerbeds & spring blossom trees near Sports Courts & Mosque approach
            SpawnFlowerBed(beautyRoot, new Vector3(  2f, 0.02f, -26.5f), 0f);
            SpawnFlowerBed(beautyRoot, new Vector3( 30f, 0.02f, -26.5f), 0f);
            SpawnBlossomTree(beautyRoot, new Vector3( 70f, 0f, -21.5f), 0.96f);
            SpawnBlossomTree(beautyRoot, new Vector3( 94f, 0f, -21.5f), 0.96f);
            SpawnBlossomTree(beautyRoot, new Vector3( 29f, 0f, -26.5f), 0.92f);
        }

        // =====================================================================
        // SHARED MODULAR PROP HELPERS
        // =====================================================================
        private void BuildPaddockFence(Transform parent, float minX, float maxX, float minZ, float maxZ, int gateSide, float gatePos, float gateHalfW)
        {
            // gateSide: 0=North(maxZ), 1=South(minZ), 2=West(minX), 3=East(maxX)
            BuildFenceLine(parent, new Vector3(minX, 0f, maxZ), new Vector3(maxX, 0f, maxZ), gateSide == 0, gatePos, gateHalfW, alongX: true);
            BuildFenceLine(parent, new Vector3(minX, 0f, minZ), new Vector3(maxX, 0f, minZ), gateSide == 1, gatePos, gateHalfW, alongX: true);
            BuildFenceLine(parent, new Vector3(minX, 0f, minZ), new Vector3(minX, 0f, maxZ), gateSide == 2, gatePos, gateHalfW, alongX: false);
            BuildFenceLine(parent, new Vector3(maxX, 0f, minZ), new Vector3(maxX, 0f, maxZ), gateSide == 3, gatePos, gateHalfW, alongX: false);
        }

        private void BuildFenceLine(Transform parent, Vector3 a, Vector3 b, bool hasGate, float gateCoord, float gateHalfW, bool alongX)
        {
            float start = alongX ? a.x : a.z;
            float end = alongX ? b.x : b.z;
            float fixedCoord = alongX ? a.z : a.x;

            if (!hasGate)
            {
                BuildFenceSpan(parent, start, end, fixedCoord, alongX);
            }
            else
            {
                float g0 = Mathf.Max(start, gateCoord - gateHalfW);
                float g1 = Mathf.Min(end, gateCoord + gateHalfW);
                if (g0 - start > 1f) BuildFenceSpan(parent, start, g0, fixedCoord, alongX);
                if (end - g1 > 1f) BuildFenceSpan(parent, g1, end, fixedCoord, alongX);
            }
        }

        private void BuildFenceSpan(Transform parent, float s0, float s1, float fixedCoord, bool alongX)
        {
            float len = s1 - s0;
            float mid = (s0 + s1) * 0.5f;
            Vector3 railPos1 = alongX ? new Vector3(mid, 0.88f, fixedCoord) : new Vector3(fixedCoord, 0.88f, mid);
            Vector3 railPos2 = alongX ? new Vector3(mid, 0.44f, fixedCoord) : new Vector3(fixedCoord, 0.44f, mid);
            Vector3 railScale = alongX ? new Vector3(len, 0.12f, 0.08f) : new Vector3(0.08f, 0.12f, len);
            CreateBox("FenceRailTop", parent, railPos1, railScale, _woodLightMat, collider: true);
            CreateBox("FenceRailMid", parent, railPos2, railScale, _woodLightMat, collider: false);

            int posts = Mathf.Max(2, Mathf.CeilToInt(len / 3.4f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float c = Mathf.Lerp(s0, s1, i / (float)(posts - 1));
                Vector3 p = alongX ? new Vector3(c, 0.58f, fixedCoord) : new Vector3(fixedCoord, 0.58f, c);
                CreateBox("FencePost", parent, p, new Vector3(0.16f, 1.16f, 0.16f), _woodTimberMat, collider: false);
            }
        }

        private void SpawnHayBale(Transform parent, Vector3 pos)
        {
            WorldKit.Place("Farm_Bale", parent, pos - Vector3.up * 0.5f, 25f);
            WorldKit.Solid("HayBale", parent, pos, new Vector3(1.2f, 1f, 1.1f));
        }

        private void BuildGazebo(Transform parent, Vector3 pos)
        {
            Transform g = new GameObject("ScenicGazebo").transform;
            g.SetParent(parent, false);
            g.position = pos;
            WorldKit.Place("Park_Gazebo", g, Vector3.zero);
            WorldKit.Solid("Deck", g, new Vector3(0f, 0.10f, 0f), new Vector3(4.8f, 0.20f, 4.8f));
            Vector3[] posts = { new Vector3(-2.1f, 1.55f, -2.1f), new Vector3(2.1f, 1.55f, -2.1f), new Vector3(-2.1f, 1.55f, 2.1f), new Vector3(2.1f, 1.55f, 2.1f) };
            for (int i = 0; i < posts.Length; i++) CreateBox("Post", g, posts[i], new Vector3(0.18f, 2.9f, 0.18f), _woodTimberMat, collider: true);
            WorldKit.Solid("Table", g, new Vector3(0f, 0.72f, 0f), new Vector3(1.5f, 0.12f, 1.0f));
            WorldKit.Solid("BenchN", g, new Vector3(0f, 0.45f,  1.2f), new Vector3(1.8f, 0.12f, 0.45f));
            WorldKit.Solid("BenchS", g, new Vector3(0f, 0.45f, -1.2f), new Vector3(1.8f, 0.12f, 0.45f));
        }

        private void SpawnPineTree(Transform parent, Vector3 pos, float scale)
        {
            float yaw = Mathf.Abs(pos.x * 37f + pos.z * 19f) % 360f;
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_AydosPineTree", parent, pos, Quaternion.Euler(0f, yaw, 0f));
            if (fbx != null)
            {
                fbx.name = "ÇamtepePine";
                fbx.transform.localScale = Vector3.one * (scale * 0.95f);
                return;
            }
            Transform t = new GameObject("AydosPine").transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.localScale = Vector3.one * scale;
            CreateCylinder("Trunk", t, new Vector3(0f, 1.3f, 0f), new Vector3(0.45f, 1.3f, 0.45f), _woodTimberMat, collider: true);
            CreateSphere("Tier1", t, new Vector3(0f, 2.7f, 0f), new Vector3(2.9f, 2.0f, 2.9f), _pineDarkMat);
            CreateSphere("Tier2", t, new Vector3(0f, 4.1f, 0f), new Vector3(2.2f, 1.8f, 2.2f), _leafBrightMat);
            CreateSphere("Tier3", t, new Vector3(0f, 5.2f, 0f), new Vector3(1.3f, 1.4f, 1.3f), _pineDarkMat);
        }

        private void SpawnBlossomTree(Transform parent, Vector3 pos, float scale)
        {
            float yaw = Mathf.Abs(pos.x * 53f + pos.z * 29f) % 360f;
            string model = ((int)Mathf.Abs(pos.x + pos.z) % 3 == 0) ? "OW_CypressTree" : "OW_PlaneTree";
            GameObject fbx = OurWorldModelLibrary.InstantiateModel(model, parent, pos, Quaternion.Euler(0f, yaw, 0f));
            if (fbx != null)
            {
                fbx.name = model == "OW_CypressTree" ? "Kuzeyyaka IslandCypress" : "Kuzeyyaka IslandPlaneTree";
                fbx.transform.localScale = Vector3.one * (scale * 0.92f);
                return;
            }
            Transform t = new GameObject("SpringBlossomTree").transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.localScale = Vector3.one * scale;
            CreateCylinder("Trunk", t, new Vector3(0f, 1.4f, 0f), new Vector3(0.42f, 1.4f, 0.42f), _woodTimberMat, collider: true);
            CreateSphere("CrownA", t, new Vector3(0f, 3.2f, 0f), new Vector3(3.1f, 2.2f, 3.1f), _blossomPinkMat);
            CreateSphere("CrownB", t, new Vector3(0.8f, 3.7f, 0.5f), new Vector3(2.0f, 1.7f, 2.0f), _blossomPinkMat);
            CreateSphere("CrownC", t, new Vector3(-0.7f, 3.5f, -0.5f), new Vector3(1.9f, 1.6f, 1.9f), _blossomPinkMat);
        }

        private void SpawnFlowerBed(Transform parent, Vector3 pos, float yaw)
        {
            Transform fb = new GameObject("ScenicFlowerBed").transform;
            fb.SetParent(parent, false);
            fb.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            WorldKit.Place("Park_FlowerBed", fb, Vector3.zero);
            WorldKit.Solid("PlanterBorder", fb, new Vector3(0f, 0.16f, 0f), new Vector3(3.6f, 0.32f, 1.2f));
        }

        private void SpawnFarmLantern(Transform parent, Vector3 pos)
        {
            Transform l = new GameObject("FarmLanternPost").transform;
            l.SetParent(parent, false);
            l.position = pos;
            WorldKit.Place("Park_LanternPost", l, Vector3.zero);
            WorldKit.Solid("Post", l, new Vector3(0f, 2.2f, 0f), new Vector3(0.16f, 4.4f, 0.16f));
            SpawnHangingLantern(l, new Vector3(0f, 4.0f, 0.65f));
        }

        private void SpawnHangingLantern(Transform parent, Vector3 localPos)
        {
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bulb.name = "WarmFarmLantern";
            bulb.transform.SetParent(parent, false);
            bulb.transform.localPosition = localPos;
            bulb.transform.localScale = Vector3.one * 0.22f;
            Destroy(bulb.GetComponent<Collider>());
            MeshRenderer mr = bulb.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _whiteTrimMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            Light pl = bulb.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(1.0f, 0.82f, 0.48f);
            pl.range = 36f;
            pl.intensity = 44f;
            pl.shadows = LightShadows.None;
            pl.enabled = false;

            NightLight nl = bulb.AddComponent<NightLight>();
            nl.Configure(pl, new[] { mr }, new Color(1.0f, 0.84f, 0.50f) * 4.2f);
            if (NeighborhoodNightLighting.Instance != null)
            {
                NeighborhoodNightLighting.Instance.RegisterDynamicOutdoorLight(nl);
            }
        }

        private const int AccentWater = 5, AccentFarm = 2; // kAccent of the kit shader

        private void CreateWorldSign(Transform parent, string text, Vector3 pos, float yaw, Material postMat, Color boardCol)
        {
            Transform s = new GameObject($"Sign_{text}").transform;
            s.SetParent(parent, false);
            s.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            WorldKit.Place("Park_Sign", s, Vector3.zero, 0f, WorldKit.Accent(boardCol.b > 0.5f ? AccentWater : AccentFarm));
            WorldKit.Solid("Post", s, new Vector3(0f, 1.05f, 0f), new Vector3(2.4f, 2.1f, 0.14f));
            GameObject to = new GameObject("Label");
            to.transform.SetParent(s, false);
            to.transform.localPosition = new Vector3(0f, 2.0f, -0.07f);
            TextMesh tm = to.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 0.048f;
            tm.fontSize = 40;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collider) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (Application.platform == RuntimePlatform.Android) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collider) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (Application.platform == RuntimePlatform.Android) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (Application.platform == RuntimePlatform.Android) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private void RedistributeClusteredSelmanCars()
        {
            // 1. Move Selman_FuelPump off the middle of Seyyid Kutup Ave (was at x=-84.5, z=12.0 right in the lane!)
            //    onto the east sidewalk fuel bay (x=-79.4, z=13.0) so traffic & buses pass freely!
            GameObject selmanPump = GameObject.Find("Selman_FuelPump");
            if (selmanPump != null)
            {
                Vector3 p = selmanPump.transform.position;
                if (p.x < -81.0f && p.x > -88.5f)
                {
                    selmanPump.transform.SetPositionAndRotation(new Vector3(-79.4f, 0.04f, 13.0f), Quaternion.Euler(0f, -90f, 0f));
                }
            }

            // 1b. Open up No:48 Hero House driveway & front doorway (x: -64.0..-59.5, z: 4.5..7.4)
            //     so parked cars drive cleanly out onto Selman Sokağı with zero fences/planters/signs blocking!
            ClearNo48DrivewayAndDoorway();

            // 2. Relocate all static parked cars cleanly onto sidewalk/curbside parking bays (never blocking road lanes or stands!)
            (string carName, Vector3 targetPos, float yaw)[] relocations =
            {
                ("Car_No50_RedVanHatch",      new Vector3(-156.5f, 0.14f,    7.8f), 180f), // Sultanbeyli Göleti İskelesi kenarı
                ("Car_No52_WhiteDeliveryVan", new Vector3( 143.2f, 0.14f,   -7.6f),  90f), // Aydos yolu güney cebi, çiftlik kapısından önce
                ("Car_No58_MPV",              new Vector3( -32.0f, 0.14f,   38.6f),  90f), // Hamidiye Parkı · Mürşit Cd. sağ cep
                ("Car_No48_DrivewayPickup",   new Vector3( -22.0f, 0.14f, -115.2f),  90f), // Aziziye Cd. · İlkokul Önü kenar cebi
                ("Car_No66S_HafsaHatchback",  new Vector3(  41.0f, 0.14f,   -4.5f), 270f), // Selman Sk. güney kaldırım cebi
                ("Car_No81S_DarkBlueSedan",   new Vector3(  71.5f, 0.14f,   -4.5f), 270f)  // Selman Sk. doğu kaldırım cebi
            };

            for (int i = 0; i < relocations.Length; i++)
            {
                var rel = relocations[i];
                GameObject car = GameObject.Find(rel.carName);
                if (car == null) continue;

                Quaternion rot = Quaternion.Euler(0f, rel.yaw, 0f);
                OurWorld.Vehicle.SedanVehicleController vehCtrl = car.GetComponent<OurWorld.Vehicle.SedanVehicleController>();
                Vector3 safePos = OurWorld.Vehicle.SedanVehicleController.FindClearSpot(vehCtrl, rel.targetPos, rot);
                safePos.y = rel.targetPos.y;
                Rigidbody rb = car.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.position = safePos;
                    rb.rotation = rot;
                }
                car.transform.SetPositionAndRotation(safePos, rot);
            }
        }

        private static void ClearNo48DrivewayAndDoorway()
        {
            // Clear any front-fence / gate / planter obstacles sitting across No:48's car driveway exit (x: -64.0..-59.5, z: 4.6..7.2)
            GameObject house48 = GameObject.Find("Selman_No48_HeroHouse");
            if (house48 != null)
            {
                Transform[] children = house48.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    Transform t = children[i];
                    if (t == null || t == house48.transform) continue;
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("fence") || n.Contains("gate") || n.Contains("rail") || n.Contains("bar") || n.Contains("iron"))
                    {
                        Vector3 wp = t.position;
                        if (wp.x >= -64.5f && wp.x <= -58.8f && wp.z >= 4.4f && wp.z <= 7.6f)
                        {
                            t.gameObject.SetActive(false);
                        }
                    }
                }
            }

            // Also move any stray ScenicFlowerBed or collider blocking the No:48 driveway mouth out of the way
            Collider[] blockingCols = Physics.OverlapBox(new Vector3(-61.4f, 1.0f, 5.9f), new Vector3(2.2f, 1.2f, 1.3f));
            for (int i = 0; i < blockingCols.Length; i++)
            {
                Collider c = blockingCols[i];
                if (c == null || c.isTrigger) continue;
                string n = c.name.ToLowerInvariant();
                if (n.Contains("fence") || n.Contains("gate") || n.Contains("planter") || n.Contains("flower"))
                {
                    c.gameObject.SetActive(false);
                }
            }
        }

        private Material MakeMat(Shader sh, string name, Color col, float smoothness)
        {
            Material m = new Material(sh) { name = name, enableInstancing = true };
            _runtimeMats.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
