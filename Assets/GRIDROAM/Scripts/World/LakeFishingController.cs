using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Phase 3A: Sultanbeyli Lake Animated 3D Fishing Mini-Game at the wooden viewing pier (-182, 0.44, 0):
    /// - Equips custom Blender OW_FishingRod with spinning ReelHandle & dynamic rod flex
    /// - Casts a floating bobber into the turquoise lake with water splash bursts
    /// - Bite alert + mobile-ergonomic one-tap/hold reel bar ("OLTAYI ÇEK!")
    /// - Leaps a real Blender OW_LakeFish with rapid TailFinPivot wiggle out of the water and adds it to SaveData!
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed class LakeFishingController : MonoBehaviour
    {
        public static LakeFishingController Instance { get; private set; }
        public static readonly Vector3 PierTipWorldPos = new Vector3(-182.0f, 0.44f, 0.0f);

        private enum FishingPhase { Idle, Casting, WaitingBite, BiteReeling, CatchShowcase }

        private struct FishSpecies
        {
            public string NameTr;
            public string NameEn;
            public int PriceTl;
            public Color ScaleCol;
            public Color FinCol;
            public float SizeScale;
        }

        private static readonly FishSpecies[] Species =
        {
            new FishSpecies { NameTr = "Gümüş Sazan",        NameEn = "Silver Carp",         PriceTl =  45, ScaleCol = new Color(0.68f, 0.78f, 0.84f), FinCol = new Color(0.86f, 0.54f, 0.24f), SizeScale = 1.00f },
            new FishSpecies { NameTr = "Çamtepe Alabalığı",    NameEn = "Çamtepe Brook Trout",   PriceTl =  75, ScaleCol = new Color(0.36f, 0.68f, 0.56f), FinCol = new Color(0.94f, 0.42f, 0.36f), SizeScale = 1.12f },
            new FishSpecies { NameTr = "Gölet Levreği",      NameEn = "Kuzeyyaka Bass",    PriceTl = 110, ScaleCol = new Color(0.28f, 0.56f, 0.78f), FinCol = new Color(0.92f, 0.72f, 0.22f), SizeScale = 1.24f },
            new FishSpecies { NameTr = "Dev Yayın Balığı",   NameEn = "Giant Catfish",       PriceTl = 165, ScaleCol = new Color(0.32f, 0.36f, 0.34f), FinCol = new Color(0.70f, 0.62f, 0.44f), SizeScale = 1.48f },
            new FishSpecies { NameTr = "Efsanevi Altın Sazan", NameEn = "Legendary Golden Koi", PriceTl = 320, ScaleCol = new Color(0.99f, 0.78f, 0.16f), FinCol = new Color(0.96f, 0.28f, 0.14f), SizeScale = 1.42f }
        };

        private FishingPhase _phase = FishingPhase.Idle;
        private float _phaseTimer;
        private float _biteWaitDuration;
        private float _reelProgress;
        private float _lineTension;
        private bool _fishThrashing;
        private float _thrashTimer;
        private bool _reelButtonHeld;
        private float _drag = .55f;
        private float _slack;
        private float _nextHud;
        private Text _keepLabel;
        private bool _boatFishing;
        private Vector3 _castOrigin;
        public bool HasBite => _phase == FishingPhase.BiteReeling;
        public bool FishRunning => _fishThrashing;
        public float LineTension => _lineTension;
        public void SetReeling(bool held) => _reelButtonHeld = held && HasBite;
        public void SetDrag(float drag) => _drag = Mathf.Clamp(drag, .05f, 1f);

        private PlayerModeController _activePlayer;

        // 3D Props & Animation Pivots
        private GameObject _activeRodRoot;
        private Transform _rodTipAnchor;
        private Transform _reelHandle;
        private GameObject _bobberObj;
        private Transform _rippleRing;
        private LineRenderer _fishingLine;
        private Material _fishingLineMat;
        private Material _bobberWhiteMat;
        private Material _rippleMat;
        private GameObject _struggleFishObj;
        private float _struggleLateralPhase;
        private bool _nibbleSplashed;
        private bool _hookSetBonusClaimed;
        private Slider _dragSlider;
        private Text _coolerHudLabel;
        private Vector3 _bobberAnchor;
        private GameObject _leapingFishObj;
        private SkeletalClipPlayer _leapingFishSkel;
        private Transform _leapingFishTail;
        private FishSpecies _hookedFish;
        private FishSpeciesSpec _hookedSimSpec;
        private float _hookedWeightKg;
        private Vector3 _fishLeapStart;
        private Vector3 _fishLeapEnd;
        private float _fishArcHeight = 2.15f;
        private bool _fishExitSplashed;
        private bool _fishEntrySplashed;
        private bool _fishApexSparkled;

        // Low-pass IK smoothing & organic fishing motion state
        private Vector3 _smR;
        private Vector3 _smL;
        private float _smSpine;
        private float _smHead;
        private float _smDrop;
        private bool _smInit;
        private float _waitTwitchCountdown = 5f;
        private float _waitTwitchTimer = -1f;
        private float _fishPullCountdown = 0.5f;
        private float _fishPullStrength;

        // Sleek Mobile Fishing Overlay HUD
        private GameObject _uiCanvas;
        private GameObject _hudCard;
        private Text _hudTitle;
        private Text _hudStatus;
        private Image _reelBarFill;
        private Image _tensionBarFill;
        private Text _tensionLabel;
        private Button _reelBtn;
        private Text _reelBtnLabel;

        public bool IsFishing => _phase != FishingPhase.Idle;

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_LakeFishingController");
            go.AddComponent<LakeFishingController>();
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
            BuildPierFishingStand();
            BuildFishingHud();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
        }

        private Material _bobberMat;

        private void OnDisable()
        {
            _reelButtonHeld = false;
        }

        private void OnDestroy()
        {
            if (IsFishing) StopFishing();
            if (_bobberMat != null) Destroy(_bobberMat);
            if (_bobberWhiteMat != null) Destroy(_bobberWhiteMat);
            if (_rippleMat != null) Destroy(_rippleMat);
            if (_fishingLineMat != null) Destroy(_fishingLineMat);
            if (Instance == this) Instance = null;
        }

        public void BeginFishing(PlayerModeController player)
        {
            if (player == null || IsFishing) return;
            _boatFishing = LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating;
            _castOrigin = _boatFishing ? player.ActiveWorldPosition : PierTipWorldPos;
            CarryableProp.DropHeldPropIfAny();
            StreetCatController.CancelActivePet();
            _activePlayer = player;
            player.SetModalLock(this, true);

            // Position Deniz cleanly facing West across the turquoise lake!
            if (!_boatFishing && player.FootController != null)
            {
                player.FootController.TeleportTo(PierTipWorldPos + new Vector3(0.4f, 0.08f, 0f), Quaternion.Euler(0f, -90f, 0f));
            }

            // Equip Blender OW_FishingRod in Deniz's hand!
            if (_activeRodRoot == null)
            {
                _activeRodRoot = new GameObject("ActiveFishingRodPivot");
                _activeRodRoot.transform.SetParent(transform, false);
                GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_FishingRod", _activeRodRoot.transform, Vector3.zero, Quaternion.identity);
                if (fbx != null)
                {
                    _reelHandle = OurWorldModelLibrary.FindPart(fbx.transform, "ReelHandle");
                    _rodTipAnchor = OurWorldModelLibrary.FindPart(fbx.transform, "RodTip");
                }
                if (_rodTipAnchor == null)
                {
                    GameObject tipGo = new GameObject("ComputedRodTip");
                    tipGo.transform.SetParent(_activeRodRoot.transform, false);
                    Vector3 localTip = new Vector3(0f, 1.72f, 0.12f);
                    if (fbx != null)
                    {
                        Renderer[] rs = fbx.GetComponentsInChildren<Renderer>(true);
                        Bounds b = new Bounds(_activeRodRoot.transform.position, Vector3.zero);
                        for (int i = 0; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                        Vector3 localMax = _activeRodRoot.transform.InverseTransformPoint(b.max);
                        Vector3 localMin = _activeRodRoot.transform.InverseTransformPoint(b.min);
                        if (Mathf.Abs(localMax.z) > Mathf.Abs(localMax.y) && Mathf.Abs(localMax.z) > 0.6f)
                            localTip = new Vector3(0f, localMax.y * 0.4f, localMax.z);
                        else if (Mathf.Abs(localMin.z) > 0.6f)
                            localTip = new Vector3(0f, localMax.y * 0.4f, localMin.z);
                        else if (localMax.y > 0.8f)
                            localTip = new Vector3(0f, localMax.y, 0.05f);
                    }
                    tipGo.transform.localPosition = localTip;
                    _rodTipAnchor = tipGo.transform;
                }
            }
            EnsureFishingLine();
            _activeRodRoot.SetActive(true);
            _activeRodRoot.transform.SetPositionAndRotation(
                _castOrigin + new Vector3(0.05f, 1.12f, 0.24f),
                Quaternion.Euler(14f, 90f, 0f));

            if (_bobberObj != null) _bobberObj.SetActive(false);
            if (_rippleRing != null) _rippleRing.gameObject.SetActive(false);
            if (_struggleFishObj != null) _struggleFishObj.SetActive(false);
            if (_leapingFishObj != null) _leapingFishObj.SetActive(false);

            _phase = FishingPhase.Casting;
            _phaseTimer = 0f;
            _reelProgress = 0.25f;
            _reelButtonHeld = false;
            _smInit = false;
            _nibbleSplashed = false;
            _hookSetBonusClaimed = false;
            _waitTwitchCountdown = UnityEngine.Random.Range(4f, 7f);
            _waitTwitchTimer = -1f;
            _fishPullCountdown = UnityEngine.Random.Range(0.35f, 0.90f);
            _fishPullStrength = 0f;
            _biteWaitDuration = FishingSimulationEconomy.BiteDelay();
            _bobberAnchor = _castOrigin + new Vector3(-9.5f, -_castOrigin.y + .08f, UnityEngine.Random.Range(-2.6f, 2.6f));

            if (_hudCard != null) _hudCard.SetActive(true);
            GameFeelAudio.PlayUiClick();
            UpdateFishingUi();
        }

        public void StopFishing()
        {
            _phase = FishingPhase.Idle;
            _reelButtonHeld = false;
            _smInit = false;
            _waitTwitchTimer = -1f;
            _fishPullStrength = 0f;
            if (_activeRodRoot != null) _activeRodRoot.SetActive(false);
            if (_fishingLine != null) _fishingLine.enabled = false;
            if (_bobberObj != null) _bobberObj.SetActive(false);
            if (_rippleRing != null) _rippleRing.gameObject.SetActive(false);
            if (_struggleFishObj != null) _struggleFishObj.SetActive(false);
            if (_leapingFishObj != null) _leapingFishObj.SetActive(false);
            if (_hudCard != null) _hudCard.SetActive(false);
            if (_activePlayer != null)
            {
                if (_activePlayer.FootController != null && _activePlayer.FootController.Humanoid != null)
                {
                    _activePlayer.FootController.Humanoid.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                }
                _activePlayer.SetModalLock(this, false);
                _activePlayer = null;
            }
        }

        /// <summary>
        /// Instant deterministic catch helper for automated Play Mode verification.
        /// </summary>
        public void TriggerInstantCatchForTest()
        {
            if (!IsFishing && PlayerModeController.Instance != null)
            {
                BeginFishing(PlayerModeController.Instance);
            }
            PickHookedFish();
            CompleteFishCatch();
        }

        private void Update()
        {
            if (_phase == FishingPhase.Idle) return;

            float dt = Time.deltaTime;
            _phaseTimer += dt;

            bool spaceOrE = Keyboard.current != null && (Keyboard.current.spaceKey.isPressed || Keyboard.current.eKey.isPressed);
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (esc)
            {
                StopFishing();
                return;
            }

            switch (_phase)
            {
                case FishingPhase.Casting:
                {
                    float t = Mathf.Clamp01(_phaseTimer / 0.65f);
                    if (_activeRodRoot != null)
                    {
                        float castAngle;
                        if (t < 0.38f)
                        {
                            castAngle = Mathf.Lerp(10f, 52f, Mathf.SmoothStep(0f, 1f, t / 0.38f));
                        }
                        else if (t < 0.56f)
                        {
                            float lin = (t - 0.38f) / 0.18f;
                            float easeOut = 1f - (1f - lin) * (1f - lin);
                            castAngle = Mathf.Lerp(52f, -22f, easeOut);
                        }
                        else
                        {
                            castAngle = Mathf.Lerp(-22f, -12f, Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.44f));
                        }
                        _activeRodRoot.transform.rotation = Quaternion.Euler(castAngle, 90f, 0f);
                    }
                    if (_bobberObj != null && t >= 0.40f)
                    {
                        if (!_bobberObj.activeSelf) _bobberObj.SetActive(true);
                        if (_rippleRing != null && _rippleRing.gameObject.activeSelf) _rippleRing.gameObject.SetActive(false);
                        float flightU = Mathf.Clamp01((t - 0.40f) / 0.60f);
                        Vector3 tipOrigin = GetRodTipWorldPos();
                        Vector3 airPos = Vector3.Lerp(tipOrigin, _bobberAnchor, flightU);
                        airPos.y += Mathf.Sin(flightU * Mathf.PI) * 2.35f;
                        _bobberObj.transform.position = airPos;
                    }
                    if (t >= 1f)
                    {
                        _phase = FishingPhase.WaitingBite;
                        _phaseTimer = 0f;
                        _nibbleSplashed = false;
                        _hookSetBonusClaimed = false;
                        _waitTwitchCountdown = UnityEngine.Random.Range(4f, 7f);
                        _waitTwitchTimer = -1f;
                        if (_bobberObj != null)
                        {
                            _bobberObj.SetActive(true);
                            _bobberObj.transform.position = _bobberAnchor;
                        }
                        if (_rippleRing != null)
                        {
                            _rippleRing.gameObject.SetActive(true);
                            _rippleRing.position = new Vector3(_bobberAnchor.x, _bobberAnchor.y - 0.04f, _bobberAnchor.z);
                        }
                        GameFeelAudio.PlayWaterSplash();
                        GameFeelAudio.SpawnBurst(_bobberAnchor + Vector3.up * 0.1f, new Color(0.75f, 0.94f, 1f), count: 12, spread: 0.50f);
                        UpdateFishingUi();
                    }
                    break;
                }

                case FishingPhase.WaitingBite:
                {
                    float rem = _biteWaitDuration - _phaseTimer;
                    bool nibbling = rem <= 1.55f && rem > 0f;
                    if (nibbling && !_nibbleSplashed)
                    {
                        _nibbleSplashed = true;
                        _waitTwitchTimer = 0f;
                        GameFeelAudio.SpawnBurst(_bobberAnchor + Vector3.up * 0.08f, new Color(0.78f, 0.95f, 1f), count: 7, spread: 0.35f);
                    }
                    if (_bobberObj != null)
                    {
                        float dip = nibbling
                            ? -Mathf.Abs(Mathf.Sin(_phaseTimer * 14f)) * 0.11f
                            : Mathf.Sin(Time.time * 3.2f) * 0.042f;
                        Vector3 bp = _bobberAnchor + new Vector3(0f, dip, 0f);
                        _bobberObj.transform.position = bp;
                        if (_rippleRing != null)
                        {
                            if (!_rippleRing.gameObject.activeSelf) _rippleRing.gameObject.SetActive(true);
                            float pulse = nibbling ? (0.45f + Mathf.Repeat(Time.time * 1.9f, 0.75f)) : (0.42f + Mathf.Sin(Time.time * 2.4f) * 0.08f);
                            _rippleRing.position = new Vector3(bp.x, _bobberAnchor.y - 0.04f, bp.z);
                            _rippleRing.localScale = new Vector3(pulse, 0.008f, pulse);
                        }
                    }
                    if (_activeRodRoot != null)
                    {
                        float twitchAngle = _waitTwitchTimer >= 0f
                            ? Mathf.Sin(Mathf.Clamp01(_waitTwitchTimer / 0.25f) * Mathf.PI) * 7f
                            : (nibbling ? Mathf.Sin(_phaseTimer * 16f) * 3.5f : 0f);
                        _activeRodRoot.transform.rotation = Quaternion.Euler(-12f + Mathf.Sin(Time.time * 1.4f) * 2.5f + twitchAngle, 90f, 0f);
                    }
                    if (_phaseTimer >= _biteWaitDuration)
                    {
                        PickHookedFish();
                        EnsureStruggleFishVisual();
                        _phase = FishingPhase.BiteReeling;
                        _phaseTimer = 0f;
                        _reelProgress = 0.25f;
                        _lineTension = 0.18f;
                        _slack = 0;
                        _fishThrashing = false;
                        _thrashTimer = UnityEngine.Random.Range(1.1f, 1.8f);
                        _fishPullCountdown = UnityEngine.Random.Range(0.35f, 0.90f);
                        _fishPullStrength = 0.08f;
                        GameFeelAudio.PlayWaterSplash();
                        GameFeelAudio.SpawnBurst(_bobberAnchor + Vector3.up * 0.2f, new Color(0.86f, 0.98f, 1f), count: 16, spread: 0.65f);
                        UpdateFishingUi();
                    }
                    break;
                }

                case FishingPhase.BiteReeling:
                {
                    bool reeling = _reelButtonHeld || spaceOrE;
                    float strength = FishingSimulationEconomy.FightStrength(_hookedSimSpec.Index, _hookedWeightKg);
                    float line = FishingSimulationEconomy.LineStrength;
                    // Fish alternates between Thrashing (high tension!) and Tired (safe to reel fast!)
                    _thrashTimer -= dt;
                    if (_thrashTimer <= 0f)
                    {
                        _fishThrashing = !_fishThrashing;
                        _thrashTimer = _fishThrashing
                            ? UnityEngine.Random.Range(0.85f, 1.55f)
                            : UnityEngine.Random.Range(1.25f, 2.20f);
                        if (_fishThrashing && _bobberObj != null)
                        {
                            GameFeelAudio.PlayWaterSplash();
                            GameFeelAudio.SpawnBurst(_bobberObj.transform.position + Vector3.up * 0.1f, new Color(0.90f, 0.98f, 1f), count: 12, spread: 0.55f);
                        }
                    }

                    float run = _fishThrashing ? 1f : .18f;
                    float raw = (strength * run + (reeling ? (_fishThrashing ? 2.0f : 1.1f) : 0f)) / line;
                    float dragLimit = _drag * 1.22f;
                    float target = Mathf.Min(raw, dragLimit) + (reeling && _fishThrashing ? .25f * _drag : 0f);
                    _lineTension = Mathf.MoveTowards(_lineTension, target, dt * 1.8f);
                    if (reeling)
                    {
                        if (!_hookSetBonusClaimed && _phaseTimer <= 0.65f && _reelButtonHeld)
                        {
                            _hookSetBonusClaimed = true;
                            _reelProgress = Mathf.Min(0.88f, _reelProgress + 0.12f);
                            if (_bobberObj != null)
                                GameFeelAudio.SpawnBurst(_bobberObj.transform.position + Vector3.up * 0.15f, new Color(0.98f, 0.86f, 0.30f), count: 12, spread: 0.50f);
                        }
                        _reelProgress += dt * (_fishThrashing ? .025f : .18f) * FishingSimulationEconomy.ReelSpeed / (1 + strength * .38f);
                        if (_reelHandle != null) _reelHandle.Rotate(540f * dt, 0f, 0f, Space.Self);
                    }
                    if (raw > dragLimit && _fishThrashing) _reelProgress = Mathf.Max(0, _reelProgress - dt * .035f);
                    _slack = _lineTension < .09f ? _slack + dt : Mathf.Max(0, _slack - dt * 2);
                    if (_lineTension > 1f || _slack > 2.2f)
                    {
                        bool snapped = _lineTension > 1f;
                        if (snapped && FishingSimulationEconomy.Data != null)
                        {
                            FishingSimulationEconomy.Data.fishingSnapped++;
                            SaveManager.Instance.Save();
                        }
                        if (_struggleFishObj != null) _struggleFishObj.SetActive(false);
                        GameFeelAudio.PlayUiClick();
                        PlayerModeController.Instance?.RaiseStatusMessage(snapped ? (IsEn ? "Line snapped! Reduce drag." : "Misina koptu! Kalamayı gevşet.") : (IsEn ? "Hook slipped: line too slack." : "Misina gevşek: iğne çıktı."));
                        _phase = FishingPhase.Casting;
                        _phaseTimer = 0f;
                        _lineTension = 0f;
                        _fishThrashing = false;
                        _biteWaitDuration = FishingSimulationEconomy.BiteDelay();
                        _bobberAnchor = _castOrigin + new Vector3(-9.5f, -_castOrigin.y + .08f, UnityEngine.Random.Range(-2.6f, 2.6f));
                        UpdateFishingUi();
                        break;
                    }

                    // Dynamic rod flex responding to fish-pull impulses & bobber thrashing!
                    if (_activeRodRoot != null)
                    {
                        float baseFlex = reeling ? -22f : -15f;
                        float flex = baseFlex - _fishPullStrength * 110f + Mathf.Sin(Time.time * 9f) * 2.2f;
                        _activeRodRoot.transform.rotation = Quaternion.Euler(flex, 90f, 0f);
                    }
                    if (_bobberObj != null)
                    {
                        _struggleLateralPhase += dt * (_fishThrashing ? 6.8f : 2.4f);
                        float sideDart = Mathf.Sin(_struggleLateralPhase) * (_fishThrashing ? 0.85f : 0.28f) * (1f - _reelProgress * 0.5f);
                        Vector3 pullPos = Vector3.Lerp(_bobberAnchor, _castOrigin + new Vector3(-2.5f, 0.08f, 0f), _reelProgress);
                        pullPos.z += sideDart;
                        pullPos.y = (_bobberAnchor.y - 0.04f) + Mathf.Sin(Time.time * 22f) * (_fishThrashing ? 0.14f : 0.06f);
                        _bobberObj.transform.position = pullPos;

                        if (_rippleRing != null)
                        {
                            _rippleRing.position = new Vector3(pullPos.x, _bobberAnchor.y - 0.04f, pullPos.z);
                            float rp = _fishThrashing ? (0.55f + Mathf.PingPong(Time.time * 2.5f, 0.45f)) : 0.48f;
                            _rippleRing.localScale = new Vector3(rp, 0.008f, rp);
                        }
                        if (_struggleFishObj != null && _struggleFishObj.activeSelf)
                        {
                            Vector3 fPos = new Vector3(pullPos.x, _bobberAnchor.y - 0.22f, pullPos.z);
                            _struggleFishObj.transform.position = fPos;
                            float yaw = 90f + Mathf.Cos(_struggleLateralPhase) * (_fishThrashing ? 52f : 24f);
                            _struggleFishObj.transform.rotation = Quaternion.Euler(0f, yaw, Mathf.Sin(Time.time * 24f) * 12f);
                        }
                    }

                    UpdateFishingUi();

                    if (_reelProgress >= 1.0f)
                    {
                        CompleteFishCatch();
                    }
                    break;
                }

                case FishingPhase.CatchShowcase:
                {
                    // Parabolic ballistic fish leap from open water -> showcase arc -> clean plunge back into lake!
                    const float leapDuration = 1.92f;
                    float u = Mathf.Clamp01(_phaseTimer / leapDuration);
                    if (_leapingFishObj != null)
                    {
                        if (u < 1f)
                        {
                            Vector3 p = Vector3.Lerp(_fishLeapStart, _fishLeapEnd, u);
                            p.y += 4f * _fishArcHeight * u * (1f - u);
                            _leapingFishObj.transform.position = p;

                            // Analytic trajectory velocity tangent -> body pitch follows ascent, apex & dive!
                            Vector3 vel = (_fishLeapEnd - _fishLeapStart) / leapDuration;
                            vel.y += (4f * _fishArcHeight * (1f - 2f * u)) / leapDuration;
                            float airEnv = Mathf.Sin(u * Mathf.PI);
                            if (vel.sqrMagnitude > 0.001f)
                            {
                                Quaternion trajRot = Quaternion.LookRotation(vel.normalized, Vector3.up);
                                float wiggleYaw = Mathf.Sin(_phaseTimer * 22f) * 10f * airEnv;
                                float wiggleRoll = Mathf.Sin(_phaseTimer * 17f) * 14f * airEnv;
                                _leapingFishObj.transform.rotation = trajRot * Quaternion.Euler(0f, wiggleYaw, wiggleRoll);
                            }

                            // Water exit splash synced to exact surface breach (going UP)
                            if (!_fishExitSplashed && u < 0.5f && p.y >= 0.04f)
                            {
                                _fishExitSplashed = true;
                                GameFeelAudio.PlayWaterSplash();
                                GameFeelAudio.SpawnBurst(new Vector3(p.x, 0.08f, p.z), new Color(0.84f, 0.97f, 1f), count: 16, spread: 0.65f);
                            }

                            // Celebration scale-colored sparkle burst right at apex showcase!
                            if (!_fishApexSparkled && u >= 0.48f)
                            {
                                _fishApexSparkled = true;
                                GameFeelAudio.SpawnBurst(p, _hookedFish.ScaleCol, count: 18, spread: 0.78f);
                            }

                            // Water entry splash synced to exact plunge re-entry (going DOWN)
                            if (!_fishEntrySplashed && u > 0.5f && p.y <= 0.06f)
                            {
                                _fishEntrySplashed = true;
                                GameFeelAudio.PlayWaterSplash();
                                GameFeelAudio.SpawnBurst(new Vector3(p.x, 0.08f, p.z), new Color(0.82f, 0.96f, 1f), count: 18, spread: 0.72f);
                            }

                            if (_leapingFishSkel != null && _leapingFishSkel.HasClips)
                            {
                                _leapingFishSkel.SetActiveSpeed(Mathf.Lerp(1.25f, 2.15f, airEnv));
                            }
                            if (_leapingFishTail != null)
                            {
                                _leapingFishTail.localRotation = Quaternion.Euler(0f, Mathf.Sin(_phaseTimer * 36f) * (22f + 16f * airEnv), 0f);
                            }
                        }
                        else if (_leapingFishObj.activeSelf)
                        {
                            if (!_fishEntrySplashed)
                            {
                                _fishEntrySplashed = true;
                                GameFeelAudio.PlayWaterSplash();
                                GameFeelAudio.SpawnBurst(new Vector3(_fishLeapEnd.x, 0.08f, _fishLeapEnd.z), new Color(0.82f, 0.96f, 1f), count: 18, spread: 0.72f);
                            }
                            // Cleanly hide beneath water surface after entry splash
                            _leapingFishObj.SetActive(false);
                        }
                    }
                    if (_phaseTimer >= 2.2f)
                    {
                        // Ready for next cast immediately!
                        if (_leapingFishObj != null) _leapingFishObj.SetActive(false);
                        _phase = FishingPhase.Casting;
                        _phaseTimer = 0f;
                        _biteWaitDuration = FishingSimulationEconomy.BiteDelay();
                        _bobberAnchor = _castOrigin + new Vector3(-9.5f, -_castOrigin.y + .08f, UnityEngine.Random.Range(-2.6f, 2.6f));
                        UpdateFishingUi();
                    }
                    break;
                }
            }

            UpdateFishingUi();
            UpdatePlayerFishingIk(spaceOrE, dt);
        }

        private Vector3 _lastRightHandTarget;

        private void LateUpdate()
        {
            if (_phase == FishingPhase.Idle || _activeRodRoot == null || !_activeRodRoot.activeSelf) return;
            if (_activePlayer == null || _activePlayer.FootController == null || _activePlayer.FootController.Humanoid == null) return;

            ProceduralHumanoid hum = _activePlayer.FootController.Humanoid;
            // Runs AFTER ProceduralHumanoid.LateUpdate() 2-bone IK so the rod cork grip locks 100% inside Deniz's actual animated Right Palm!
            Vector3 palm = hum.RightForearm != null
                ? hum.RightForearm.TransformPoint(new Vector3(0f, -0.28f, 0f))
                : _lastRightHandTarget;
            _activeRodRoot.transform.position = palm;
            UpdateFishingLineVisual();
        }

        private Vector3 GetRodTipWorldPos()
        {
            if (_rodTipAnchor != null) return _rodTipAnchor.position;
            if (_activeRodRoot != null) return _activeRodRoot.transform.TransformPoint(new Vector3(0f, 1.65f, 0.10f));
            return _castOrigin + Vector3.up * 2.1f;
        }

        private void EnsureFishingLine()
        {
            if (_fishingLine != null) return;
            GameObject lineGo = new GameObject("Live3DFishingLine");
            lineGo.transform.SetParent(transform, false);
            _fishingLine = lineGo.AddComponent<LineRenderer>();
            _fishingLine.positionCount = 14;
            _fishingLine.startWidth = 0.014f;
            _fishingLine.endWidth = 0.010f;
            _fishingLine.numCapVertices = 2;
            _fishingLine.shadowCastingMode = ShadowCastingMode.Off;
            _fishingLine.receiveShadows = false;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _fishingLineMat = new Material(sh) { color = new Color(0.90f, 0.96f, 1f, 0.92f) };
            if (_fishingLineMat.HasProperty("_BaseColor")) _fishingLineMat.SetColor("_BaseColor", new Color(0.90f, 0.96f, 1f, 0.92f));
            _fishingLine.sharedMaterial = _fishingLineMat;
            _fishingLine.enabled = false;
        }

        private void EnsureStruggleFishVisual()
        {
            if (_struggleFishObj == null)
            {
                _struggleFishObj = OurWorldModelLibrary.InstantiateModel("OW_LakeFish", transform, _bobberAnchor, Quaternion.identity);
                if (_struggleFishObj == null)
                {
                    _struggleFishObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    _struggleFishObj.transform.SetParent(transform, false);
                    Destroy(_struggleFishObj.GetComponent<Collider>());
                }
            }
            _struggleFishObj.transform.localScale = Vector3.one * (0.88f * _hookedFish.SizeScale);
            OurWorldModelLibrary.TintMaterialByKeyword(_struggleFishObj, "FishScale", _hookedFish.ScaleCol);
            OurWorldModelLibrary.TintMaterialByKeyword(_struggleFishObj, "FishBody", _hookedFish.ScaleCol);
            OurWorldModelLibrary.TintMaterialByKeyword(_struggleFishObj, "FishFin", _hookedFish.FinCol);
            _struggleFishObj.transform.position = _bobberAnchor - Vector3.up * 0.22f;
            _struggleFishObj.SetActive(true);
        }

        private void UpdateFishingLineVisual()
        {
            if (_fishingLine == null) return;

            Vector3 endPos;
            bool visible = false;
            float sag = 0.24f;
            float vibrate = 0f;
            Color lineCol = new Color(0.88f, 0.95f, 1f, 0.92f);

            if (_phase == FishingPhase.Casting && _bobberObj != null && _bobberObj.activeSelf)
            {
                endPos = _bobberObj.transform.position;
                sag = 0.14f;
                visible = true;
            }
            else if (_phase == FishingPhase.WaitingBite && _bobberObj != null && _bobberObj.activeSelf)
            {
                endPos = _bobberObj.transform.position + Vector3.up * 0.08f;
                sag = 0.32f;
                visible = true;
            }
            else if (_phase == FishingPhase.BiteReeling && _bobberObj != null && _bobberObj.activeSelf)
            {
                endPos = _bobberObj.transform.position;
                sag = Mathf.Lerp(0.26f, 0.005f, Mathf.Clamp01(_lineTension * 1.35f));
                vibrate = _lineTension > 0.55f ? (_lineTension - 0.55f) * 0.045f : 0f;
                lineCol = _lineTension > 0.74f
                    ? new Color(1.0f, 0.34f, 0.28f, 0.98f)
                    : (_lineTension > 0.45f ? new Color(1.0f, 0.84f, 0.34f, 0.95f) : lineCol);
                visible = true;
            }
            else if (_phase == FishingPhase.CatchShowcase && _leapingFishObj != null && _leapingFishObj.activeSelf)
            {
                endPos = _leapingFishObj.transform.position;
                sag = 0.05f;
                visible = true;
            }
            else
            {
                endPos = Vector3.zero;
            }

            if (!visible)
            {
                if (_fishingLine.enabled) _fishingLine.enabled = false;
                return;
            }
            if (!_fishingLine.enabled) _fishingLine.enabled = true;

            if (_fishingLineMat != null)
            {
                _fishingLineMat.color = lineCol;
                if (_fishingLineMat.HasProperty("_BaseColor")) _fishingLineMat.SetColor("_BaseColor", lineCol);
            }

            Vector3 startPos = GetRodTipWorldPos();
            int count = _fishingLine.positionCount;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                Vector3 p = Vector3.Lerp(startPos, endPos, u);
                float parabola = 4f * u * (1f - u);
                p.y -= sag * parabola;
                if (vibrate > 0.0001f)
                {
                    p.x += Mathf.Sin(Time.time * 58f + i * 1.7f) * vibrate * parabola;
                    p.z += Mathf.Cos(Time.time * 64f + i * 1.3f) * vibrate * parabola;
                }
                _fishingLine.SetPosition(i, p);
            }
        }

        private void UpdatePlayerFishingIk(bool spaceOrE, float dt)
        {
            if (_activePlayer == null || _activePlayer.FootController == null || _activePlayer.FootController.Humanoid == null)
            {
                return;
            }

            Transform pTr = _activePlayer.FootController.transform;
            ProceduralHumanoid hum = _activePlayer.FootController.Humanoid;
            Vector3 fwd = pTr.forward;
            Vector3 right = pTr.right;
            Vector3 basePos = pTr.position;

            Vector3 rHand;
            Vector3 lHand;
            float spineLean;
            float headPitch;
            float hipsDrop;
            bool isForwardFlick = false;

            if (_phase == FishingPhase.Casting)
            {
                // 3-phase cast (0.65 s total): 0–0.38 backswing, 0.38–0.56 forward whip, 0.56–1.0 settle with dip overshoot
                float t = Mathf.Clamp01(_phaseTimer / 0.65f);
                Vector3 rChest = basePos + Vector3.up * 1.12f + right * 0.16f + fwd * 0.30f;
                Vector3 lChest = basePos + Vector3.up * 1.06f - right * 0.06f + fwd * 0.34f;
                Vector3 rBack = basePos + Vector3.up * 1.68f + right * 0.24f - fwd * 0.16f;
                Vector3 lBack = basePos + Vector3.up * 1.54f - right * 0.10f - fwd * 0.10f;
                Vector3 rRelease = basePos + Vector3.up * 1.04f + right * 0.16f + fwd * 0.46f;
                Vector3 lRelease = basePos + Vector3.up * 0.98f - right * 0.06f + fwd * 0.50f;
                Vector3 rHold = basePos + Vector3.up * 1.06f + right * 0.16f + fwd * 0.36f;
                Vector3 lHold = basePos + Vector3.up * 1.02f - right * 0.06f + fwd * 0.44f;

                if (t < 0.38f)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / 0.38f);
                    rHand = Vector3.Lerp(rChest, rBack, u);
                    lHand = Vector3.Lerp(lChest, lBack, u);
                    spineLean = Mathf.Lerp(2f, -12f, u);
                    headPitch = Mathf.Lerp(4f, -8f, u);
                    hipsDrop = Mathf.Lerp(0.02f, 0.05f, u);
                }
                else if (t < 0.56f)
                {
                    isForwardFlick = true;
                    float lin = (t - 0.38f) / 0.18f;
                    float u = 1f - (1f - lin) * (1f - lin);
                    rHand = Vector3.Lerp(rBack, rRelease, u);
                    lHand = Vector3.Lerp(lBack, lRelease, u);
                    spineLean = Mathf.Lerp(-12f, 18f, u);
                    headPitch = Mathf.Lerp(-8f, 12f, u);
                    hipsDrop = Mathf.Lerp(0.05f, 0.08f, u);
                }
                else
                {
                    float u = Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.44f);
                    float dip = Mathf.Sin(u * Mathf.PI) * 0.04f;
                    rHand = Vector3.Lerp(rRelease, rHold, u) - Vector3.up * dip;
                    lHand = Vector3.Lerp(lRelease, lHold, u) - Vector3.up * (dip * 0.85f);
                    spineLean = Mathf.Lerp(18f, 6f, u);
                    headPitch = Mathf.Lerp(12f, 10f, u);
                    hipsDrop = Mathf.Lerp(0.08f, 0.03f, u);
                }
            }
            else if (_phase == FishingPhase.WaitingBite)
            {
                float breath = Mathf.Sin(Time.time * 1.8f) * 0.025f;
                float twitchLift = 0f;
                if (_waitTwitchTimer >= 0f)
                {
                    _waitTwitchTimer += dt;
                    float tw = _waitTwitchTimer / 0.25f;
                    if (tw >= 1f)
                    {
                        _waitTwitchTimer = -1f;
                        _waitTwitchCountdown = UnityEngine.Random.Range(4f, 7f);
                    }
                    else
                    {
                        twitchLift = Mathf.Sin(tw * Mathf.PI) * 0.05f;
                    }
                }
                else
                {
                    _waitTwitchCountdown -= dt;
                    if (_waitTwitchCountdown <= 0f)
                    {
                        _waitTwitchTimer = 0f;
                    }
                }

                rHand = basePos + Vector3.up * (1.06f + breath + twitchLift) + right * 0.16f + fwd * 0.36f;
                lHand = basePos + Vector3.up * (1.02f + breath + twitchLift * 0.5f) - right * 0.06f + fwd * 0.44f;
                spineLean = 6f + Mathf.Sin(Time.time * 1.8f) * 0.8f;
                headPitch = Mathf.Lerp(6f, 12f, Mathf.PerlinNoise(Time.time * 0.28f, 1.7f));
                hipsDrop = 0.03f;
            }
            else if (_phase == FishingPhase.BiteReeling)
            {
                // Fish-pull impulse model: random 0.06–0.11 m forward/down jerks every 0.35–0.90 s decaying ~6/s
                _fishPullCountdown -= dt;
                if (_fishPullCountdown <= 0f)
                {
                    _fishPullStrength = Mathf.Max(_fishPullStrength, UnityEngine.Random.Range(0.06f, 0.11f));
                    _fishPullCountdown = UnityEngine.Random.Range(0.35f, 0.90f);
                }
                _fishPullStrength *= Mathf.Exp(-6f * dt);

                bool reeling = _reelButtonHeld || spaceOrE;
                float crank = Time.time * (reeling ? 13f : 4f);
                float pullRatio = Mathf.Clamp01(_fishPullStrength / 0.11f);

                // Athletic lean-back pulling rod while left hand physically orbits the spinning reel handle!
                rHand = basePos
                    + Vector3.up * (1.16f - _fishPullStrength * 0.69f)
                    + right * 0.16f
                    + fwd * (0.32f + _fishPullStrength * 0.72f);
                lHand = rHand - right * 0.12f
                    + fwd * (0.20f + Mathf.Cos(crank) * 0.07f)
                    + Vector3.up * (Mathf.Sin(crank) * 0.07f - 0.04f);
                spineLean = (reeling ? -16f : -9f) - pullRatio * 2.5f;
                headPitch = 4f + pullRatio * 5f;
                hipsDrop = 0.10f + 0.03f * pullRatio;
            }
            else // CatchShowcase — proud 0.4 s lift, 2 happy bounce bells, then hold!
            {
                float liftLin = Mathf.Clamp01(_phaseTimer / 0.40f);
                float lift = 1f - (1f - liftLin) * (1f - liftLin);
                float holdBreath = Mathf.Sin(_phaseTimer * 2.6f) * 0.018f * lift;
                Vector3 rFrom = basePos + Vector3.up * 1.16f + right * 0.16f + fwd * 0.32f;
                Vector3 lFrom = basePos + Vector3.up * 1.10f - right * 0.04f + fwd * 0.40f;
                Vector3 rProud = basePos + Vector3.up * (1.48f + holdBreath) + right * 0.22f + fwd * 0.32f;
                Vector3 lProud = basePos + Vector3.up * (1.40f + holdBreath) - right * 0.16f + fwd * 0.36f;
                rHand = Vector3.Lerp(rFrom, rProud, lift);
                lHand = Vector3.Lerp(lFrom, lProud, lift);
                spineLean = Mathf.Lerp(-4f, -8f, lift);
                headPitch = Mathf.Lerp(2f, -6f, lift);

                float bounce = 0f;
                if (_phaseTimer >= 0.35f && _phaseTimer < 1.05f)
                {
                    float bNorm = (_phaseTimer - 0.35f) / 0.70f;
                    bounce = Mathf.Abs(Mathf.Sin(bNorm * Mathf.PI * 2f)) * 0.04f;
                }
                hipsDrop = bounce;
            }

            if (!_smInit)
            {
                _smR = rHand;
                _smL = lHand;
                _smSpine = spineLean;
                _smHead = headPitch;
                _smDrop = hipsDrop;
                _smInit = true;
            }
            else
            {
                float smoothRate = isForwardFlick ? 30f : 14f;
                float k = 1f - Mathf.Exp(-smoothRate * dt);
                _smR = Vector3.Lerp(_smR, rHand, k);
                _smL = Vector3.Lerp(_smL, lHand, k);
                _smSpine = Mathf.Lerp(_smSpine, spineLean, k);
                _smHead = Mathf.Lerp(_smHead, headPitch, k);
                _smDrop = Mathf.Lerp(_smDrop, hipsDrop, k);
            }

            _lastRightHandTarget = _smR;
            hum.SetDualHandAction(true, _smL, _smR, 0.95f, 1.0f, _smSpine, _smHead, _smDrop);
            hum.SetLocomotion(0f, true, 0f, fwd);
        }

        private void PickHookedFish()
        {
            int baitTier = FishingSimulationEconomy.ConsumeActiveBaitTier();
            _hookedSimSpec = FishingSimulationEconomy.RollHabitatCatch(FishHabitat.Lake, FishingSimulationEconomy.RodLevel, baitTier, _boatFishing, false, out _hookedWeightKg);
            _hookedFish = new FishSpecies
            {
                NameTr = $"{_hookedSimSpec.NameTr} ({_hookedWeightKg:0.0} kg)",
                NameEn = $"{_hookedSimSpec.NameEn} ({_hookedWeightKg:0.0} kg)",
                PriceTl = Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(_hookedWeightKg, FishingSimulationEconomy.GetLiveUnitPrice(_hookedSimSpec.Index))),
                ScaleCol = _hookedSimSpec.ScaleCol,
                FinCol = _hookedSimSpec.FinCol,
                SizeScale = _hookedSimSpec.SizeScale
            };
        }

        private void CompleteFishCatch()
        {
            _phase = FishingPhase.CatchShowcase;
            _phaseTimer = 0f;
            _reelButtonHeld = false;

            string fName = IsEn ? _hookedFish.NameEn : _hookedFish.NameTr;
            int recordedVal = FishingSimulationEconomy.RecordCatch(_hookedSimSpec, _hookedWeightKg, viaHarpoon: false, out bool isNewRec);
            _hookedFish.PriceTl = recordedVal;
            if (isNewRec)
            {
                _hookedFish.NameTr += " ★REKOR";
                _hookedFish.NameEn += " ★RECORD";
            }

            GameFeelAudio.PlayCoinChime();

            // Compute open-water breach & re-entry spots cleanly west of the wooden pier deck (west edge x = -183.0)
            float startX = (_bobberObj != null && _bobberObj.activeSelf)
                ? Mathf.Clamp(_bobberObj.transform.position.x - 1.1f, -188.5f, -185.2f)
                : -186.4f;
            float startZ = (_bobberObj != null && _bobberObj.activeSelf)
                ? Mathf.Clamp(_bobberObj.transform.position.z, -2.0f, 2.0f)
                : Mathf.Clamp(_bobberAnchor.z * 0.55f, -2.0f, 2.0f);
            if (Mathf.Abs(startZ) < 0.45f) startZ = startZ >= 0f ? 0.85f : -0.85f;
            _fishLeapStart = new Vector3(startX, -0.22f, startZ);
            _fishLeapEnd = new Vector3(-183.9f, -0.30f, Mathf.Clamp(-startZ * 0.75f, -2.0f, 2.0f));
            if (_boatFishing)
            {
                _fishLeapStart = _castOrigin + new Vector3(-4, -_castOrigin.y - .22f, 0);
                _fishLeapEnd = _castOrigin + new Vector3(-2, -_castOrigin.y - .3f, 0);
            }
            _fishArcHeight = 2.05f + (_hookedFish.SizeScale - 1f) * 0.45f;
            _fishExitSplashed = false;
            _fishEntrySplashed = false;
            _fishApexSparkled = false;

            // Spawn & tint our real rigged Blender/CC0 OW_LakeFish with skeletal Swim clip!
            if (_leapingFishObj == null)
            {
                _leapingFishObj = OurWorldModelLibrary.InstantiateModel("OW_LakeFish", transform, _fishLeapStart, Quaternion.identity);
                if (_leapingFishObj != null)
                {
                    SkeletalClipPlayer fishSkel = _leapingFishObj.AddComponent<SkeletalClipPlayer>();
                    if (!fishSkel.Initialize("OW_LakeFish", "Swim", 0f))
                    {
                        _leapingFishSkel = null;
                        _leapingFishTail = OurWorldModelLibrary.FindPart(_leapingFishObj.transform, "TailFinPivot");
                    }
                    else
                    {
                        _leapingFishSkel = fishSkel;
                        fishSkel.PlayClip("Swim", 0.05f, 1.8f);
                    }
                }
            }
            if (_leapingFishObj != null)
            {
                Vector3 initVel = (_fishLeapEnd - _fishLeapStart) / 1.92f;
                initVel.y += (4f * _fishArcHeight) / 1.92f;
                _leapingFishObj.transform.position = _fishLeapStart;
                if (initVel.sqrMagnitude > 0.001f)
                {
                    _leapingFishObj.transform.rotation = Quaternion.LookRotation(initVel.normalized, Vector3.up);
                }
                _leapingFishObj.SetActive(true);
                _leapingFishObj.transform.localScale = Vector3.one * _hookedFish.SizeScale;
                OurWorldModelLibrary.TintMaterialByKeyword(_leapingFishObj, "FishScale", _hookedFish.ScaleCol);
                OurWorldModelLibrary.TintMaterialByKeyword(_leapingFishObj, "FishFin", _hookedFish.FinCol);
            }
            if (_bobberObj != null) _bobberObj.SetActive(false);
            if (_rippleRing != null) _rippleRing.gameObject.SetActive(false);
            if (_struggleFishObj != null) _struggleFishObj.SetActive(false);

            string toast = recordedVal == 0 ? (IsEn ? "Fish released: minimum size, daily limit or cooler capacity." : "Balık bırakıldı: boy, günlük kota veya kasa sınırı.") : IsEn
                ? $"Caught {fName}! (Value: {_hookedFish.PriceTl} ₺ — sell at market or grill on Mangal!)"
                : $"{fName} tuttun! (Değeri: {_hookedFish.PriceTl} ₺ — pazarda sat ya da No:48 mangalda pişir!)";
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(toast);
            }
            UpdateFishingUi();
        }

        private void UpdateFishingUi()
        {
            if (_hudCard == null || Time.unscaledTime < _nextHud) return;
            _nextHud = Time.unscaledTime + .25f;
            bool en = IsEn;
            if (_keepLabel != null)
                _keepLabel.text = FishingSimulationEconomy.Data != null && FishingSimulationEconomy.Data.fishingKeepUndersized
                    ? (en ? "Keep small (fine risk)" : "Küçük balığı tut (ceza)")
                    : (en ? "Release small fish" : "Küçük balığı sal");
            int rodLv = FishingSimulationEconomy.RodLevel;
            int baitTier = FishingSimulationEconomy.SelectedBait;
            string baitNm = en ? FishingSimulationEconomy.BaitNamesEn[baitTier] : FishingSimulationEconomy.BaitNamesTr[baitTier];
            int coolerNow = FishingSimulationEconomy.GetCoolerFishCount();
            int coolerMax = FishingSimulationEconomy.CoolerCapacity;
            _hudTitle.text = en
                ? $"🎣 KUZEYYAKA FISHING · Rod Lv.{rodLv} · Bait: {baitNm}"
                : $"🎣 KUZEYYAKA BALIKÇILIK · Olta Sv.{rodLv} · Yem: {baitNm}";
            if (_coolerHudLabel != null)
            {
                _coolerHudLabel.text = en ? $"🧊 Cooler: {coolerNow}/{coolerMax}" : $"🧊 Kasa: {coolerNow}/{coolerMax}";
            }

            if (_phase == FishingPhase.Casting || _phase == FishingPhase.WaitingBite)
            {
                bool nibbling = _phase == FishingPhase.WaitingBite && (_biteWaitDuration - _phaseTimer) <= 1.55f;
                _hudStatus.text = nibbling
                    ? (en ? "🐟 Bobber nibbling... Get ready to strike!" : "🐟 Şamandıra kıpırdıyor... Tasmaya hazır ol!")
                    : (en ? "Bobber floating... watch the water ripples!" : "Şamandıra suda... Halka hareketini izle!");
                _hudStatus.color = nibbling ? new Color(0.98f, 0.84f, 0.30f, 1f) : Color.white;
                _reelBtnLabel.text = nibbling ? (en ? "GET READY!" : "HAZIR OL!") : (en ? "WAITING..." : "BEKLE...");
                _reelBtn.interactable = false;
                _reelBarFill.rectTransform.anchorMax = new Vector2(0.08f, 1f);
                if (_tensionBarFill != null) _tensionBarFill.rectTransform.anchorMax = new Vector2(0.02f, 1f);
                if (_tensionLabel != null) _tensionLabel.text = en ? $"Line Tension: 0% · Drag {_drag:P0}" : $"Misina Gerilimi: %0 · Kalama {_drag:P0}";
            }
            else if (_phase == FishingPhase.BiteReeling)
            {
                if (_fishThrashing)
                {
                    _hudStatus.text = en ? "⚠ FISH THRASHING! EASE OFF OR LINE SNAPS!" : "⚠ BALIK DİRENİYOR! MİSİNANIN KOPMAMASI İÇİN BIRAK!";
                    _hudStatus.color = new Color(1f, 0.46f, 0.36f, 1f);
                }
                else
                {
                    _hudStatus.text = en ? "⚡ FISH TIRED! HOLD / TAP TO REEL IN!" : "⚡ BALIK YORULDU! ŞİMDİ HIZLICA ÇEK!";
                    _hudStatus.color = new Color(0.32f, 0.96f, 0.68f, 1f);
                }
                _reelBtnLabel.text = _fishThrashing
                    ? (en ? "CAREFUL! (HIGH TENSION)" : "DİKKATLİ ÇEK! (GERİLİM)")
                    : (en ? "REEL IN! (HOLD / TAP)" : "OLTAYI ÇEK! (BASILI TUT)");
                _reelBtn.interactable = true;
                _reelBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_reelProgress), 1f);

                if (_tensionBarFill != null)
                {
                    _tensionBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_lineTension), 1f);
                    _tensionBarFill.color = _lineTension > 0.72f
                        ? new Color(0.95f, 0.26f, 0.24f, 1f)
                        : (_lineTension > 0.45f ? new Color(0.98f, 0.72f, 0.22f, 1f) : new Color(0.22f, 0.80f, 0.96f, 1f));
                }
                if (_tensionLabel != null)
                {
                    int pct = Mathf.RoundToInt(_lineTension * 100f);
                    _tensionLabel.text = en ? $"Tension {pct}% · Drag {_drag:P0}" : $"Gerilim %{pct} · Kalama {_drag:P0}";
                }
            }
            else if (_phase == FishingPhase.CatchShowcase)
            {
                string nm = en ? _hookedFish.NameEn : _hookedFish.NameTr;
                _hudStatus.text = _hookedFish.PriceTl == 0 ? (en ? $"RELEASED: {nm}" : $"SALINDI: {nm}") : en ? $"CAUGHT: {nm} (+{_hookedFish.PriceTl} ₺ value!)" : $"YAKALANDI: {nm} ({_hookedFish.PriceTl} ₺ değerinde!)";
                _hudStatus.color = new Color(0.98f, 0.84f, 0.30f, 1f);
                _reelBtnLabel.text = en ? "NICE CATCH!" : "HARİKA AV!";
                _reelBtn.interactable = false;
                _reelBarFill.rectTransform.anchorMax = Vector2.one;
                if (_tensionBarFill != null) _tensionBarFill.rectTransform.anchorMax = new Vector2(0.02f, 1f);
            }
        }

        private void BuildPierFishingStand()
        {
            GameObject stand = new GameObject("Sultanbeyli_FishingPierSpot");
            stand.transform.SetParent(transform, false);
            stand.transform.position = PierTipWorldPos;

            // Display our Blender OW_FishingRod resting upright beside a tackle bucket on the pier!
            OurWorldModelLibrary.InstantiateModel("OW_FishingRod", stand.transform,
                new Vector3(0.4f, 0.12f, 1.35f), Quaternion.Euler(-76f, -35f, 0f));

            // Classic two-tone red & white fishing float with top antenna + water surface ripple ring!
            _bobberObj = new GameObject("FishingBobber");
            _bobberObj.transform.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Sprites/Default");
            _bobberMat = new Material(lit);
            if (_bobberMat.HasProperty("_BaseColor")) _bobberMat.SetColor("_BaseColor", new Color(0.96f, 0.18f, 0.14f));
            if (_bobberMat.HasProperty("_Smoothness")) _bobberMat.SetFloat("_Smoothness", 0.78f);

            _bobberWhiteMat = new Material(lit);
            if (_bobberWhiteMat.HasProperty("_BaseColor")) _bobberWhiteMat.SetColor("_BaseColor", new Color(0.96f, 0.97f, 0.99f));
            if (_bobberWhiteMat.HasProperty("_Smoothness")) _bobberWhiteMat.SetFloat("_Smoothness", 0.78f);

            GameObject topHalf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            topHalf.transform.SetParent(_bobberObj.transform, false);
            topHalf.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            topHalf.transform.localScale = new Vector3(0.20f, 0.18f, 0.20f);
            Destroy(topHalf.GetComponent<Collider>());
            topHalf.GetComponent<MeshRenderer>().sharedMaterial = _bobberMat;
            topHalf.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject botHalf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            botHalf.transform.SetParent(_bobberObj.transform, false);
            botHalf.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            botHalf.transform.localScale = new Vector3(0.20f, 0.18f, 0.20f);
            Destroy(botHalf.GetComponent<Collider>());
            botHalf.GetComponent<MeshRenderer>().sharedMaterial = _bobberWhiteMat;
            botHalf.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.transform.SetParent(_bobberObj.transform, false);
            stem.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            stem.transform.localScale = new Vector3(0.025f, 0.08f, 0.025f);
            Destroy(stem.GetComponent<Collider>());
            stem.GetComponent<MeshRenderer>().sharedMaterial = _bobberMat;
            stem.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            _bobberObj.SetActive(false);

            GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "BobberWaterRipple";
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localScale = new Vector3(0.45f, 0.008f, 0.45f);
            Destroy(ringGo.GetComponent<Collider>());
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;
            _rippleMat = new Material(unlit) { color = new Color(0.78f, 0.96f, 1.0f, 0.55f) };
            if (_rippleMat.HasProperty("_BaseColor")) _rippleMat.SetColor("_BaseColor", new Color(0.78f, 0.96f, 1.0f, 0.55f));
            ringGo.GetComponent<MeshRenderer>().sharedMaterial = _rippleMat;
            ringGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            ringGo.SetActive(false);
            _rippleRing = ringGo.transform;

            InteractableTrigger trig = stand.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.FishingPier, "sultanbeyli_lake_fishing_pier", "ui.btn.talk", 3.8f);
            trig.SetCustomPrompt(IsEn ? "Go Fishing · Lake Pier" : "Balık Tut · Gölet İskelesi");
            WorldPlacementValidator.AuditBuilt("FishingPier", stand.transform);
        }

        private void BuildFishingHud()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Font.CreateDynamicFontFromOSFont("Arial", 22);

            _uiCanvas = new GameObject("Canvas_OurWorld_FishingHud");
            _uiCanvas.layer = LayerMask.NameToLayer("UI");
            _uiCanvas.transform.SetParent(transform, false);
            Canvas c = _uiCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 188;

            CanvasScaler cs = _uiCanvas.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _uiCanvas.AddComponent<GraphicRaycaster>();

            OurWorldUiKit.EnsureInitialized();
            _hudCard = new GameObject("FishingHudCard", typeof(RectTransform), typeof(Image));
            _hudCard.transform.SetParent(_uiCanvas.transform, false);
            RectTransform rt = (RectTransform)_hudCard.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 28f);
            rt.sizeDelta = new Vector2(920f, 336f);
            Image cardImg = _hudCard.GetComponent<Image>();
            cardImg.sprite = OurWorldUiKit.CardSprite;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = new Color(0.048f, 0.085f, 0.138f, 0.94f);
            OurWorldUiKit.AddCardDropShadow(_hudCard.transform, spread: 22f, offsetY: -8f, alpha: 0.55f);
            OurWorldUiKit.AddHairlineBorder(_hudCard.transform, OurWorldUiKit.CardOutlineSprite, new Color(0.20f, 0.82f, 0.86f, 0.55f));

            _hudTitle = MakeText(_hudCard.transform, font, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -14f), new Vector2(-240f, 30f), 19, new Color(0.24f, 0.88f, 0.86f), TextAnchor.MiddleLeft);
            _hudTitle.rectTransform.anchoredPosition = new Vector2(-84f, -14f);
            _coolerHudLabel = MakeText(_hudCard.transform, font, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-115f, -14f), new Vector2(180f, 30f), 18, new Color(0.98f, 0.82f, 0.30f), TextAnchor.MiddleRight);
            _hudStatus = MakeText(_hudCard.transform, font, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -46f), new Vector2(-56f, 34f), 22, Color.white, TextAnchor.MiddleLeft);

            // Reel Progress bar
            GameObject bg = new GameObject("ReelBarBg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_hudCard.transform, false);
            RectTransform bgrt = (RectTransform)bg.transform;
            bgrt.anchorMin = new Vector2(0f, 1f);
            bgrt.anchorMax = new Vector2(1f, 1f);
            bgrt.pivot = new Vector2(0.5f, 1f);
            bgrt.anchoredPosition = new Vector2(0f, -92f);
            bgrt.sizeDelta = new Vector2(-48f, 24f);
            bg.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 1f);

            GameObject fill = new GameObject("ReelBarFill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(bg.transform, false);
            RectTransform frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0.2f, 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _reelBarFill = fill.GetComponent<Image>();
            _reelBarFill.color = new Color(0.16f, 0.82f, 0.64f, 1f);

            // Line Tension bar (red danger when fish thrashes!)
            _tensionLabel = MakeText(_hudCard.transform, font, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -122f), new Vector2(-48f, 22f), 16, new Color(0.84f, 0.90f, 0.96f), TextAnchor.MiddleLeft);
            GameObject tBg = new GameObject("TensionBarBg", typeof(RectTransform), typeof(Image));
            tBg.transform.SetParent(_hudCard.transform, false);
            RectTransform tbgrt = (RectTransform)tBg.transform;
            tbgrt.anchorMin = new Vector2(0f, 1f);
            tbgrt.anchorMax = new Vector2(1f, 1f);
            tbgrt.pivot = new Vector2(0.5f, 1f);
            tbgrt.anchoredPosition = new Vector2(0f, -146f);
            tbgrt.sizeDelta = new Vector2(-48f, 18f);
            tBg.GetComponent<Image>().color = new Color(0.10f, 0.12f, 0.18f, 1f);

            GameObject tFill = new GameObject("TensionBarFill", typeof(RectTransform), typeof(Image));
            tFill.transform.SetParent(tBg.transform, false);
            RectTransform tfrt = (RectTransform)tFill.transform;
            tfrt.anchorMin = Vector2.zero;
            tfrt.anchorMax = new Vector2(0.05f, 1f);
            tfrt.offsetMin = Vector2.zero;
            tfrt.offsetMax = Vector2.zero;
            _tensionBarFill = tFill.GetComponent<Image>();
            _tensionBarFill.color = new Color(0.22f, 0.80f, 0.96f, 1f);

            // Big mobile REEL IN button (supports both tap & hold via EventTrigger!)
            GameObject rGo = new GameObject("BtnReelIn", typeof(RectTransform), typeof(Image), typeof(Button));
            rGo.transform.SetParent(_hudCard.transform, false);
            RectTransform rrt = (RectTransform)rGo.transform;
            rrt.anchorMin = new Vector2(0f, 0f);
            rrt.anchorMax = new Vector2(0f, 0f);
            rrt.pivot = new Vector2(0f, 0f);
            rrt.anchoredPosition = new Vector2(24f, 18f);
            rrt.sizeDelta = new Vector2(468f, 78f);
            Image rImg = rGo.GetComponent<Image>();
            rImg.sprite = OurWorldUiKit.PillSprite;
            rImg.type = Image.Type.Sliced;
            rImg.color = new Color(0.12f, 0.68f, 0.64f, 1f);
            _reelBtn = rGo.GetComponent<Button>();
            _reelBtn.onClick.AddListener(GameFeelAudio.PlayUiClick);

            // Drag slider + quick - / + thumb buttons
            GameObject dragGo = new GameObject("DragSlider", typeof(RectTransform), typeof(Slider), typeof(Image));
            dragGo.transform.SetParent(_hudCard.transform, false);
            RectTransform dragRt = (RectTransform)dragGo.transform;
            dragRt.anchorMin = dragRt.anchorMax = new Vector2(.5f, 0);
            dragRt.anchoredPosition = new Vector2(0, 122f);
            dragRt.sizeDelta = new Vector2(640, 24);
            Image dImg = dragGo.GetComponent<Image>();
            dImg.sprite = OurWorldUiKit.PillSprite;
            dImg.type = Image.Type.Sliced;
            dImg.color = new Color(.12f, .24f, .34f, 1f);
            GameObject handle = new GameObject("DragHandle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(dragGo.transform, false);
            RectTransform handleRt = (RectTransform)handle.transform;
            handleRt.sizeDelta = new Vector2(36, 34);
            Image hImg = handle.GetComponent<Image>();
            hImg.sprite = OurWorldUiKit.PillSprite;
            hImg.type = Image.Type.Sliced;
            hImg.color = new Color(0.98f, 0.80f, 0.28f, 1f);
            _dragSlider = dragGo.GetComponent<Slider>();
            _dragSlider.handleRect = handleRt;
            _dragSlider.targetGraphic = hImg;
            _dragSlider.minValue = .05f;
            _dragSlider.maxValue = 1f;
            _dragSlider.value = _drag;
            _dragSlider.onValueChanged.AddListener(SetDrag);

            CreateDragStepButton(_hudCard.transform, font, new Vector2(-366f, 122f), "−", -0.12f);
            CreateDragStepButton(_hudCard.transform, font, new Vector2( 366f, 122f), "+",  0.12f);

            EventTrigger reelTrig = rGo.AddComponent<EventTrigger>();
            EventTrigger.Entry downEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            downEntry.callback.AddListener(_ => { if (_phase == FishingPhase.BiteReeling) _reelButtonHeld = true; });
            reelTrig.triggers.Add(downEntry);
            EventTrigger.Entry upEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            upEntry.callback.AddListener(_ => _reelButtonHeld = false);
            reelTrig.triggers.Add(upEntry);
            EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => _reelButtonHeld = false);
            reelTrig.triggers.Add(exitEntry);
            _reelBtnLabel = MakeText(rGo.transform, font, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 25, Color.white, TextAnchor.MiddleCenter);

            GameObject keepGo = new GameObject("KeepSmall", typeof(RectTransform), typeof(Image), typeof(Button));
            keepGo.transform.SetParent(_hudCard.transform, false);
            RectTransform keepRt = (RectTransform)keepGo.transform;
            keepRt.anchorMin = keepRt.anchorMax = new Vector2(.5f, 0);
            keepRt.anchoredPosition = new Vector2(0, 156f);
            keepRt.sizeDelta = new Vector2(360, 28);
            Image kpImg = keepGo.GetComponent<Image>();
            kpImg.sprite = OurWorldUiKit.PillSprite;
            kpImg.type = Image.Type.Sliced;
            kpImg.color = new Color(.13f, .24f, .34f, 1f);
            _keepLabel = MakeText(keepGo.transform, font, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 16, Color.white, TextAnchor.MiddleCenter);
            keepGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                var data = FishingSimulationEconomy.Data;
                if (data == null) return;
                data.fishingKeepUndersized = !data.fishingKeepUndersized;
                SaveManager.Instance.Save();
            });

            bool fishEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            GameObject mGo = new GameObject("BtnFishMarket", typeof(RectTransform), typeof(Image), typeof(Button));
            mGo.transform.SetParent(_hudCard.transform, false);
            RectTransform mrt = (RectTransform)mGo.transform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(1f, 0f);
            mrt.anchoredPosition = new Vector2(-198f, 18f);
            mrt.sizeDelta = new Vector2(194f, 78f);
            Image mImg = mGo.GetComponent<Image>();
            mImg.sprite = OurWorldUiKit.PillSprite;
            mImg.type = Image.Type.Sliced;
            mImg.color = new Color(0.18f, 0.34f, 0.54f, 0.96f);
            mGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                StopFishing();
                FishMarketPanelController.EnsureInstance().Open(0);
            });
            MakeText(mGo.transform, font, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 19, new Color(0.98f, 0.84f, 0.32f), TextAnchor.MiddleCenter).text =
                fishEn ? "🐟 MARKET & BAIT" : "🐟 PAZAR & YEM";

            // Exit Fishing button
            GameObject eGo = new GameObject("BtnExitFish", typeof(RectTransform), typeof(Image), typeof(Button));
            eGo.transform.SetParent(_hudCard.transform, false);
            RectTransform ert = (RectTransform)eGo.transform;
            ert.anchorMin = new Vector2(1f, 0f);
            ert.anchorMax = new Vector2(1f, 0f);
            ert.pivot = new Vector2(1f, 0f);
            ert.anchoredPosition = new Vector2(-24f, 18f);
            ert.sizeDelta = new Vector2(162f, 78f);
            Image eImg = eGo.GetComponent<Image>();
            eImg.sprite = OurWorldUiKit.PillSprite;
            eImg.type = Image.Type.Sliced;
            eImg.color = new Color(0.68f, 0.22f, 0.24f, 0.95f);
            eGo.GetComponent<Button>().onClick.AddListener(StopFishing);
            MakeText(eGo.transform, font, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 22, Color.white, TextAnchor.MiddleCenter).text = fishEn ? "EXIT" : "ÇIKIŞ";

            _hudCard.SetActive(false);
        }

        private void CreateDragStepButton(Transform parent, Font font, Vector2 anchoredPos, string symbol, float delta)
        {
            GameObject go = new GameObject("BtnDrag_" + symbol, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(64f, 34f);
            Image img = go.GetComponent<Image>();
            img.sprite = OurWorldUiKit.PillSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.14f, 0.26f, 0.38f, 0.96f);
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                SetDrag(_drag + delta);
                if (_dragSlider != null) _dragSlider.SetValueWithoutNotify(_drag);
                GameFeelAudio.PlayUiClick();
                _nextHud = 0f;
                UpdateFishingUi();
            });
            MakeText(go.transform, font, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 22, new Color(0.98f, 0.84f, 0.32f), TextAnchor.MiddleCenter).text = symbol;
        }

        private static Text MakeText(Transform parent, Font font, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor align)
        {
            GameObject go = new GameObject("Txt", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = new Vector2(0.5f, aMax.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fs;
            t.fontStyle = FontStyle.Bold;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
