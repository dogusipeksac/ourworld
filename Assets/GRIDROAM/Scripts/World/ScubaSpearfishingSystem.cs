using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace OurWorld.World
{
    /// <summary>
    /// Live 3D Scuba Diving &amp; Harpoon Spearfishing Simulation (works in Zümrüt Lake, Göksu Strait,
    /// Mercan Cove &amp; the entire 360° Kuzeyyaka Open Ocean!):
    /// - Spawns animated 3D habitat-matched fish &amp; deep-sea targets beneath the player when swimming
    /// - Compact water-only HUD with Oxygen Gauge (scales with Scuba Lv.1–4), Dive/Surface toggle,
    ///   smart target-lock indicator &amp; 3D Harpoon Spear shot + tether reel-in!
    /// - Catches roll realistic weight (kg), update the Fish Encyclopedia &amp; fill the Buzlu Kasa for Fish Market trading!
    /// </summary>
    public sealed class ScubaSpearfishingSystem : MonoBehaviour
    {
        public static ScubaSpearfishingSystem Instance { get; private set; }

        private sealed class DiveFishTarget
        {
            public GameObject Root;
            public FishSpeciesSpec Spec;
            public float Weight;
            public float OrbitAngle;
            public float OrbitRadius;
            public float OrbitSpeed;
            public float DepthBelowSurface;
            public Vector3 Anchor;
            public float SwimPhase;
            public float StartleTimer;
        }

        private const int MaxActiveFish = 10;
        private const int MaxActivePearls = 3;

        private readonly List<DiveFishTarget> _fish = new List<DiveFishTarget>(MaxActiveFish);
        private readonly List<GameObject> _pearls = new List<GameObject>(MaxActivePearls);
        private readonly List<DiveFishTarget> _inactiveFish = new List<DiveFishTarget>(MaxActiveFish);
        private readonly Stack<GameObject> _inactivePearls = new Stack<GameObject>(MaxActivePearls);
        private readonly Dictionary<(Color, bool), Material> _colorMaterials = new Dictionary<(Color, bool), Material>();
        private readonly List<Material> _ownedMats = new List<Material>(8);
        private Image _diveTintOverlay;

        private bool _inDeepWater;
        private float _nextHud;
        private Camera _camera;
        private CharacterController _character;
        private bool _isDiving;
        private float _oxygenRemaining;
        private float _harpoonCooldown;
        private float _surfaceY;
        private float _floorY;
        private DiveFishTarget _lockedTarget;

        // Harpoon projectile, handheld 3D speargun & tether line VFX
        private GameObject _spearObj;
        private GameObject _handSpeargun;
        private Transform _speargunMuzzle;
        private GameObject _reeledFishVisual;
        private LineRenderer _tetherLine;
        private float _spearAnimTimer;
        private bool _spearHitActive;
        private Vector3 _spearStart;
        private Vector3 _spearEnd;
        private float _targetDiveDepth = 1.35f;
        private float _bubbleTimer;

        // Compact water-only HUD + dynamic 3D lock-on reticle
        private GameObject _hudCanvas;
        private GameObject _hudRoot;
        private GameObject _topOxygenCard;
        private RectTransform _lockReticleRect;
        private int _breathStreak;
        private Text _lockReticleText;
        private Text _marketBtnLabel;
        private Image _oxyBarFill;
        private Text _oxyLabel;
        private Text _targetLabel;
        private Text _diveBtnLabel;
        private Text _harpoonBtnLabel;
        private Button _harpoonBtn;

        public bool IsDiving => _isDiving;

        private static bool IsEn => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_ScubaSpearfishing");
            go.AddComponent<ScubaSpearfishingSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _oxygenRemaining = FishingSimulationEconomy.MaxOxygenSeconds;
        }

        private void Start()
        {
            BuildHarpoonVfx();
            BuildWaterHud();
        }

        private void OnDestroy()
        {
            ClearFishPool();
            foreach (var fish in _inactiveFish) if (fish.Root != null) Destroy(fish.Root);
            foreach (var pearl in _inactivePearls) if (pearl != null) Destroy(pearl);
            for (int i = 0; i < _ownedMats.Count; i++)
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            _ownedMats.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            UpdateSpearVfx(dt);

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.CurrentMode != ControlMode.OnFoot || mode.FootController == null || mode.IsModalLocked)
            {
                SetInWaterState(false);
                return;
            }

            Vector3 pPos = mode.FootController.transform.position;
            bool inWater = WaterZone.TrySampleWater(pPos, out float surfY, out float flrY) && (surfY - flrY) >= 1.25f;
            if (!inWater)
            {
                SetInWaterState(false);
                return;
            }

            _surfaceY = surfY;
            _floorY = flrY;
            SetInWaterState(true);

            // Keyboard shortcuts for desktop testing: C = Dive/Surface, F = Fire Harpoon
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.cKey.wasPressedThisFrame) ToggleDive();
                if (kb.fKey.wasPressedThisFrame) FireHarpoon();
            }

            // Oxygen drain while submerged + free 3D camera-steered underwater depth control
            float maxOxy = FishingSimulationEconomy.MaxOxygenSeconds;
            if (_isDiving)
            {
                _oxygenRemaining = Mathf.Max(0f, _oxygenRemaining - dt);
                Transform ft = mode.FootController.transform;
                float maxDepth = Mathf.Max(0.75f, (_surfaceY - _floorY) - 0.36f);
                if (_camera != null && mode.FootController.CurrentSpeed > 0.25f)
                {
                    float camPitchY = _camera.transform.forward.y;
                    if (Mathf.Abs(camPitchY) > 0.14f)
                    {
                        _targetDiveDepth = Mathf.Clamp(_targetDiveDepth - camPitchY * dt * 2.4f, 0.58f, maxDepth);
                    }
                }
                _targetDiveDepth = Mathf.Clamp(_targetDiveDepth, 0.58f, maxDepth);

                float desiredY = _surfaceY - _targetDiveDepth;
                Vector3 cur = ft.position;
                if (Mathf.Abs(cur.y - desiredY) > 0.03f && _character != null && _character.enabled)
                {
                    _character.Move(new Vector3(0f, (desiredY - cur.y) * Mathf.Min(1f, dt * 5.2f), 0f));
                }

                // Periodic rising underwater breath bubbles
                _bubbleTimer -= dt;
                if (_bubbleTimer <= 0f)
                {
                    _bubbleTimer = Random.Range(1.1f, 1.9f);
                    GameFeelAudio.SpawnBurst(ft.position + Vector3.up * 1.25f + ft.forward * 0.22f,
                        new Color(0.76f, 0.96f, 1f), count: 4, spread: 0.22f);
                }

                if (_oxygenRemaining <= 0.1f)
                {
                    _isDiving = false;
                    mode.RaiseStatusMessage(IsEn
                        ? "🫧 Low oxygen! Surfacing to catch your breath!"
                        : "🫧 Oksijen bitti! Nefes almak için yüzeye çıkıyorsun!");
                }
            }
            else
            {
                _oxygenRemaining = Mathf.Min(maxOxy, _oxygenRemaining + dt * (maxOxy * 0.35f));
            }

            if (_harpoonCooldown > 0f) _harpoonCooldown = Mathf.Max(0f, _harpoonCooldown - dt);

            MaintainAndAnimateUnderwaterFish(pPos, dt);
            MaintainAndCollectSeafloorPearls(pPos, dt);
            UpdateTargetLock(pPos);
            UpdateLockReticleScreenPosition();
            if (Time.unscaledTime >= _nextHud) { _nextHud = Time.unscaledTime + .25f; RefreshWaterHud(); }
        }

        private void LateUpdate()
        {
            bool showGun = _inDeepWater && _isDiving && PlayerModeController.Instance != null &&
                           PlayerModeController.Instance.FootController != null &&
                           PlayerModeController.Instance.FootController.Humanoid != null;
            if (_handSpeargun != null && _handSpeargun.activeSelf != showGun)
            {
                _handSpeargun.SetActive(showGun);
            }
            if (!showGun || _handSpeargun == null) return;

            var foot = PlayerModeController.Instance.FootController;
            var hum = foot.Humanoid;
            Transform rArm = hum.RightForearm;
            Vector3 palm = rArm != null ? rArm.TransformPoint(Vector3.down * 0.28f) : (foot.transform.position + Vector3.up * 1.0f + foot.transform.right * 0.25f);
            Vector3 aimFwd = (_lockedTarget != null && _lockedTarget.Root != null)
                ? (_lockedTarget.Root.transform.position - palm).normalized
                : (_camera != null ? _camera.transform.forward : foot.transform.forward);
            if (aimFwd.sqrMagnitude < 0.001f) aimFwd = foot.transform.forward;
            _handSpeargun.transform.SetPositionAndRotation(palm, Quaternion.LookRotation(aimFwd, Vector3.up));
        }

        private void SetInWaterState(bool active)
        {
            if (_inDeepWater == active) return;
            _inDeepWater = active;
            if (active) { _camera = Camera.main; _character = PlayerModeController.Instance.FootController.GetComponent<CharacterController>(); }
            if (!active)
            {
                _isDiving = false;
                _breathStreak = 0;
                _lockedTarget = null;
                if (_handSpeargun != null) _handSpeargun.SetActive(false);
                if (_lockReticleRect != null) _lockReticleRect.gameObject.SetActive(false);
                ClearFishPool();
            }
            if (_hudRoot != null) _hudRoot.SetActive(active);
        }

        private void ToggleDive()
        {
            if (!_inDeepWater) return;
            if (!_isDiving && _oxygenRemaining < 3f)
            {
                PlayerModeController.Instance?.RaiseStatusMessage(IsEn
                    ? "Catch your breath at the surface first!"
                    : "Önce yüzeyde biraz nefes topla!");
                return;
            }
            _isDiving = !_isDiving;
            if (!_isDiving) _breathStreak = 0;
            if (_isDiving) _targetDiveDepth = Mathf.Clamp(1.35f, 0.58f, Mathf.Max(0.75f, (_surfaceY - _floorY) - 0.36f));
            GameFeelAudio.PlayUiClick();
            if (_isDiving && PlayerModeController.Instance != null)
            {
                Vector3 pos = PlayerModeController.Instance.ActiveWorldPosition;
                GameFeelAudio.SpawnBurst(pos, new Color(0.70f, 0.94f, 1f), count: 10, spread: 0.6f);
            }
        }

        private void FireHarpoon()
        {
            if (!_inDeepWater || !_isDiving || _harpoonCooldown > 0f) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null) return;

            _harpoonCooldown = 0.85f;
            Vector3 origin = _speargunMuzzle != null && _handSpeargun != null && _handSpeargun.activeSelf
                ? _speargunMuzzle.position
                : (mode.FootController.transform.position + Vector3.up * 0.9f);
            Camera cam = _camera;
            Vector3 aimDir = cam != null ? cam.transform.forward : mode.FootController.transform.forward;
            float range = FishingSimulationEconomy.CurrentHarpoonRange;

            DiveFishTarget hitTarget = _lockedTarget;
            if (hitTarget == null || hitTarget.Root == null || Vector3.Distance(origin, hitTarget.Root.transform.position) > range + 2f)
            {
                Vector3 missEnd = origin + aimDir * Mathf.Min(range, 10f);
                LaunchSpearVfx(origin, missEnd, hitFishSpec: null);
                // Startle nearby fish when a harpoon whizzes past!
                for (int i = 0; i < _fish.Count; i++)
                {
                    if (_fish[i].Root != null && (_fish[i].Root.transform.position - missEnd).sqrMagnitude < 25f)
                        _fish[i].StartleTimer = 1.6f;
                }
                GameFeelAudio.PlayWaterSplash();
                mode.RaiseStatusMessage(IsEn
                    ? "🔱 Harpoon missed! Aim until the target reticle locks onto a fish."
                    : "🔱 Zıpkın ıskaladı! Hedef halkası balığa kilitlenince ateşle.");
                return;
            }

            // HIT! Reel in the speared fish visibly along the tether line!
            Vector3 targetPos = hitTarget.Root.transform.position;
            FishSpeciesSpec spec = hitTarget.Spec;
            LaunchSpearVfx(origin, targetPos, hitFishSpec: spec);
            float weight = hitTarget.Weight;
            if (FishingSimulationEconomy.LengthCm(spec.Index, weight) < FishingSimulationEconomy.MinimumSizes[spec.Index])
            {
                mode.RaiseStatusMessage(IsEn ? "Too small; spare this fish." : "Boyu küçük; bu balığı avlama.");
                return;
            }
            int val = FishingSimulationEconomy.RecordCatch(spec, weight, viaHarpoon: true, out bool isRecord);
            _breathStreak++;
            int streakBonus = 0;
            if (_breathStreak >= 2 && SaveManager.Instance != null)
            {
                float mult = Mathf.Min(0.75f, (_breathStreak - 1) * 0.25f);
                streakBonus = Mathf.Max(15, Mathf.RoundToInt(val * mult));
                SaveManager.Instance.AddMoney(streakBonus);
            }

            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(targetPos, spec.Rarity >= FishRarity.Epic ? new Color(1f, 0.82f, 0.25f) : new Color(0.65f, 0.95f, 1f), count: 16, spread: 0.7f);

            string nm = IsEn ? spec.NameEn : spec.NameTr;
            string rarityTag = FishingSimulationEconomy.RarityLabel(spec.Rarity, IsEn);
            string paidTag = weight > 3f ? (IsEn ? " · paid max 3 kg" : " · ödeme en çok 3 kg") : string.Empty;
            string streakTag = streakBonus > 0
                ? (IsEn ? $" · 🔥x{_breathStreak} Dive Streak +{streakBonus} ₺" : $" · 🔥x{_breathStreak} Tek Nefes Serisi +{streakBonus} ₺")
                : string.Empty;
            string recTag = isRecord ? (IsEn ? " · NEW RECORD!" : " · YENİ REKOR!") : string.Empty;
            mode.RaiseStatusMessage(IsEn
                ? $"🔱 SPEARED [{rarityTag}] {nm} ({weight:0.0} kg · ~{val} ₺){streakTag}{paidTag}{recTag}"
                : $"🔱 ZIPKINLA AVLANDI [{rarityTag}] {nm} ({weight:0.0} kg · ~{val} ₺){streakTag}{paidTag}{recTag}");

            // Respawn this fish slot fresh
            ReturnFish(hitTarget);
            _fish.Remove(hitTarget);
            _lockedTarget = null;
        }

        // =====================================================================
        // LIVE 3D UNDERWATER FISH SCHOOL
        // =====================================================================
        private FishHabitat DetermineHabitat(Vector3 pos)
        {
            if (IslandDesertedOceanBuilder.SignedDistanceToCoast(pos.x, pos.z) > -8f)
                return FishHabitat.DeepOceanAndDive;
            if (pos.x < -550f && pos.x > -760f)
                return FishHabitat.StraitAndCoast;
            return FishHabitat.Lake;
        }

        private void MaintainAndAnimateUnderwaterFish(Vector3 playerPos, float dt)
        {
            FishHabitat habitat = DetermineHabitat(playerPos);

            // Prune fish that drifted too far from the player
            for (int i = _fish.Count - 1; i >= 0; i--)
            {
                if (_fish[i].Root == null || Vector3.Distance(playerPos, _fish[i].Root.transform.position) > 38f)
                {
                    ReturnFish(_fish[i]);
                    _fish.RemoveAt(i);
                }
            }

            // Spawn fresh underwater fish around the player
            while (_fish.Count < MaxActiveFish)
            {
                FishSpeciesSpec spec = FishingSimulationEconomy.RollHabitatCatch(habitat, FishingSimulationEconomy.HarpoonLevel, 2, false, true, out float weight);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(6.5f, 19f);
                Vector3 spawnAnchor = new Vector3(playerPos.x + Mathf.Cos(ang) * dist, _surfaceY, playerPos.z + Mathf.Sin(ang) * dist);
                if (!WaterZone.TrySampleWater(spawnAnchor, out float sY, out float fY) || (sY - fY) < 1.1f)
                    break;

                DiveFishTarget fish = RentFish(spec);
                float depth = Random.Range(0.70f, Mathf.Min(2.35f, (sY - fY) - 0.35f));
                fish.Root.transform.position = new Vector3(spawnAnchor.x, sY - depth, spawnAnchor.z);
                fish.Root.SetActive(true);
                fish.Spec = spec;
                fish.Weight = weight;
                fish.Anchor = spawnAnchor;
                fish.OrbitAngle = Random.Range(0f, Mathf.PI * 2f);
                fish.OrbitRadius = Random.Range(2.4f, 6.2f);
                fish.OrbitSpeed = Random.Range(0.35f, 0.85f) * (Random.value > 0.5f ? 1f : -1f);
                fish.DepthBelowSurface = depth;
                fish.SwimPhase = Random.Range(0f, 6.28f);
                _fish.Add(fish);
            }

            // Animate swimming motion
            float t = Time.time;
            for (int i = 0; i < _fish.Count; i++)
            {
                DiveFishTarget f = _fish[i];
                if (f.Root == null) continue;
                float boost = 1f;
                if (f.StartleTimer > 0f)
                {
                    f.StartleTimer -= dt;
                    boost = 2.35f;
                }
                f.OrbitAngle += f.OrbitSpeed * boost * dt;
                Vector3 prev = f.Root.transform.position;
                float nx = f.Anchor.x + Mathf.Cos(f.OrbitAngle) * f.OrbitRadius;
                float nz = f.Anchor.z + Mathf.Sin(f.OrbitAngle) * f.OrbitRadius;
                float ny = _surfaceY - f.DepthBelowSurface + Mathf.Sin(t * 2.1f + f.SwimPhase) * 0.14f;
                Vector3 next = new Vector3(nx, Mathf.Clamp(ny, _floorY + 0.32f, _surfaceY - 0.45f), nz);
                f.Root.transform.position = next;

                Vector3 vel = next - prev;
                vel.y = 0f;
                if (vel.sqrMagnitude > 0.0001f)
                {
                    float wiggle = Mathf.Sin(t * (8.5f * boost) + f.SwimPhase) * (7f * boost);
                    f.Root.transform.rotation = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, wiggle, 0f);
                }
            }
        }

        private DiveFishTarget RentFish(FishSpeciesSpec spec)
        {
            for (int i = _inactiveFish.Count - 1; i >= 0; i--)
            {
                DiveFishTarget fish = _inactiveFish[i];
                if (fish.Root == null) { _inactiveFish.RemoveAt(i); continue; }
                if (fish.Spec.Index != spec.Index) continue;
                _inactiveFish.RemoveAt(i);
                fish.Root.transform.rotation = Quaternion.identity;
                return fish;
            }
            return new DiveFishTarget { Root = Build3DFishVisual(spec), Spec = spec };
        }

        private void ReturnFish(DiveFishTarget fish)
        {
            if (fish.Root == null) return;
            fish.Root.SetActive(false);
            // Bound retained visuals by the maximum number of each species that can be active.
            _inactiveFish.Add(fish);
        }

        private GameObject Build3DFishVisual(FishSpeciesSpec spec)
        {
            GameObject root = new GameObject($"DiveFish_{spec.NameEn}");
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_LakeFish", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * (0.85f * spec.SizeScale));
            if (fbx != null)
            {
                OurWorldModelLibrary.TintMaterialByKeyword(fbx, "FishBody", spec.ScaleCol);
                OurWorldModelLibrary.TintMaterialByKeyword(fbx, "FishFin", spec.FinCol);
            }
            else
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(root.transform, false);
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.transform.localScale = new Vector3(0.28f, 0.55f, 0.22f) * spec.SizeScale;
                Destroy(body.GetComponent<Collider>());
                var mr = body.GetComponent<MeshRenderer>();
                mr.sharedMaterial = MakeColorMat(spec.ScaleCol);
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return root;
        }

        private Material MakeColorMat(Color col, bool emissive = false)
        {
            if (_colorMaterials.TryGetValue((col, emissive), out Material cached)) return cached;
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            _ownedMats.Add(m);
            _colorMaterials.Add((col, emissive), m);
            return m;
        }

        private void ClearFishPool()
        {
            for (int i = 0; i < _fish.Count; i++)
                ReturnFish(_fish[i]);
            _fish.Clear();
            for (int i = 0; i < _pearls.Count; i++)
                ReturnPearl(_pearls[i]);
            _pearls.Clear();
        }

        private void MaintainAndCollectSeafloorPearls(Vector3 playerPos, float dt)
        {
            for (int i = _pearls.Count - 1; i >= 0; i--)
            {
                GameObject p = _pearls[i];
                if (p == null || Vector3.Distance(playerPos, p.transform.position) > 36f)
                {
                    ReturnPearl(p);
                    _pearls.RemoveAt(i);
                    continue;
                }

                // Gentle glowing shimmer rotation
                p.transform.Rotate(0f, 38f * dt, 0f, Space.Self);

                // Collect if diving close to the pearl oyster!
                if (_isDiving && Vector3.Distance(playerPos, p.transform.position) < 2.85f)
                {
                    int pearlVal = Random.Range(115, 265);
                    SaveManager.Instance?.AddMoney(pearlVal);
                    if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                    {
                        SaveManager.Instance.Data.fishingXp += 24;
                        SaveManager.Instance.Save();
                    }
                    GameFeelAudio.PlayCoinChime();
                    GameFeelAudio.SpawnBurst(p.transform.position + Vector3.up * 0.25f, new Color(1f, 0.94f, 0.72f), count: 16, spread: 0.65f);
                    PlayerModeController.Instance?.RaiseStatusMessage(IsEn
                        ? $"🦪 Found a Glowing Seafloor Pearl! (+{pearlVal} ₺ · +24 XP)"
                        : $"🦪 Deniz Dibinden İnci İstiridyesi Topladın! (+{pearlVal} ₺ · +24 XP)");
                    ReturnPearl(p);
                    _pearls.RemoveAt(i);
                }
            }

            while (_pearls.Count < MaxActivePearls)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(7.5f, 20f);
                Vector3 candidate = new Vector3(playerPos.x + Mathf.Cos(ang) * dist, _surfaceY, playerPos.z + Mathf.Sin(ang) * dist);
                if (!WaterZone.TrySampleWater(candidate, out float sY, out float fY) || (sY - fY) < 1.35f)
                    break;

                GameObject oyster = _inactivePearls.Count > 0 ? _inactivePearls.Pop() : BuildPearl();
                oyster.transform.SetPositionAndRotation(new Vector3(candidate.x, fY + 0.16f, candidate.z), Quaternion.identity);
                oyster.SetActive(true);
                _pearls.Add(oyster);
            }
        }

        private void ReturnPearl(GameObject pearl)
        {
            if (pearl == null) return;
            pearl.SetActive(false);
            _inactivePearls.Push(pearl);
        }

        private GameObject BuildPearl()
        {
            GameObject oyster = new GameObject("SeafloorPearlOyster");

            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.transform.SetParent(oyster.transform, false);
            shell.transform.localScale = new Vector3(0.55f, 0.10f, 0.45f);
            Destroy(shell.GetComponent<Collider>());
            var smr = shell.GetComponent<MeshRenderer>();
            smr.sharedMaterial = MakeColorMat(new Color(0.28f, 0.34f, 0.40f));
            smr.shadowCastingMode = ShadowCastingMode.Off;

            GameObject pearl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pearl.transform.SetParent(oyster.transform, false);
            pearl.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            pearl.transform.localScale = Vector3.one * 0.24f;
            Destroy(pearl.GetComponent<Collider>());
            Material pm = MakeColorMat(new Color(1f, 0.96f, 0.84f), true);
            pm.EnableKeyword("_EMISSION");
            pm.SetColor("_EmissionColor", new Color(0.85f, 0.92f, 1f) * 1.8f);
            var pmr = pearl.GetComponent<MeshRenderer>();
            pmr.sharedMaterial = pm;
            pmr.shadowCastingMode = ShadowCastingMode.Off;
            return oyster;
        }

        private void UpdateTargetLock(Vector3 playerPos)
        {
            Camera cam = _camera;
            Vector3 camPos = cam != null ? cam.transform.position : (playerPos + Vector3.up * 1.4f);
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            float maxRange = FishingSimulationEconomy.CurrentHarpoonRange;

            DiveFishTarget best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _fish.Count; i++)
            {
                DiveFishTarget f = _fish[i];
                if (f.Root == null) continue;
                Vector3 toFish = f.Root.transform.position - playerPos;
                float dist = toFish.magnitude;
                if (dist > maxRange) continue;

                Vector3 fromCam = (f.Root.transform.position - camPos).normalized;
                float dot = Vector3.Dot(camFwd, fromCam);
                if (dot < 0.45f) continue;

                float score = dist * (1.6f - dot);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = f;
                }
            }
            _lockedTarget = best;
        }

        // =====================================================================
        // HARPOON 3D SPEAR & TETHER LINE VFX
        // =====================================================================
        private void BuildHarpoonVfx()
        {
            _spearObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _spearObj.name = "HarpoonSpearVFX";
            _spearObj.transform.SetParent(transform, false);
            _spearObj.transform.localScale = new Vector3(0.035f, 0.72f, 0.035f);
            Destroy(_spearObj.GetComponent<Collider>());
            _spearObj.GetComponent<MeshRenderer>().sharedMaterial = MakeColorMat(new Color(0.86f, 0.90f, 0.94f));
            _spearObj.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            _spearObj.SetActive(false);

            // 3D Handheld Speargun held in Deniz's right hand while diving!
            _handSpeargun = new GameObject("Handheld3DSpeargun");
            _handSpeargun.transform.SetParent(transform, false);
            Material darkGrip = MakeColorMat(new Color(0.12f, 0.15f, 0.19f));
            Material barrelAlloy = MakeColorMat(new Color(0.66f, 0.74f, 0.80f));
            Material hiVisOrange = MakeColorMat(new Color(0.96f, 0.48f, 0.14f));

            AddGunPart(_handSpeargun.transform, PrimitiveType.Cube, new Vector3(0f, -0.06f, -0.02f), new Vector3(0.034f, 0.13f, 0.048f), Quaternion.Euler(18f, 0f, 0f), darkGrip);
            AddGunPart(_handSpeargun.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0.28f), new Vector3(0.036f, 0.34f, 0.036f), Quaternion.Euler(90f, 0f, 0f), barrelAlloy);
            AddGunPart(_handSpeargun.transform, PrimitiveType.Cube, new Vector3(0f, 0.02f, 0.60f), new Vector3(0.052f, 0.045f, 0.08f), Quaternion.identity, hiVisOrange);
            AddGunPart(_handSpeargun.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.035f, 0.72f), new Vector3(0.014f, 0.14f, 0.014f), Quaternion.Euler(90f, 0f, 0f), barrelAlloy);
            GameObject mz = new GameObject("Muzzle");
            mz.transform.SetParent(_handSpeargun.transform, false);
            mz.transform.localPosition = new Vector3(0f, 0.035f, 0.82f);
            _speargunMuzzle = mz.transform;
            _handSpeargun.SetActive(false);

            GameObject lineGo = new GameObject("HarpoonTetherLine");
            lineGo.transform.SetParent(transform, false);
            _tetherLine = lineGo.AddComponent<LineRenderer>();
            _tetherLine.positionCount = 2;
            _tetherLine.startWidth = 0.024f;
            _tetherLine.endWidth = 0.016f;
            _tetherLine.shadowCastingMode = ShadowCastingMode.Off;
            _tetherLine.material = MakeColorMat(new Color(0.95f, 0.90f, 0.72f));
            _tetherLine.enabled = false;
        }

        private static void AddGunPart(Transform parent, PrimitiveType prim, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject g = GameObject.CreatePrimitive(prim);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = rot;
            g.transform.localScale = scale;
            Destroy(g.GetComponent<Collider>());
            MeshRenderer mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void LaunchSpearVfx(Vector3 start, Vector3 end, FishSpeciesSpec? hitFishSpec)
        {
            _spearStart = start;
            _spearEnd = end;
            _spearAnimTimer = 0.46f;
            _spearHitActive = hitFishSpec.HasValue;
            if (_spearObj != null) _spearObj.SetActive(true);
            if (_tetherLine != null) _tetherLine.enabled = true;

            if (_spearHitActive)
            {
                if (_reeledFishVisual == null)
                {
                    _reeledFishVisual = Build3DFishVisual(hitFishSpec.Value);
                    _reeledFishVisual.transform.SetParent(transform, false);
                }
                _reeledFishVisual.transform.position = end;
                _reeledFishVisual.SetActive(true);
            }
            else if (_reeledFishVisual != null)
            {
                _reeledFishVisual.SetActive(false);
            }
        }

        private void UpdateSpearVfx(float dt)
        {
            if (_spearAnimTimer <= 0f) return;
            _spearAnimTimer -= dt;
            if (_spearAnimTimer <= 0f)
            {
                if (_spearObj != null) _spearObj.SetActive(false);
                if (_reeledFishVisual != null) _reeledFishVisual.SetActive(false);
                if (_tetherLine != null) _tetherLine.enabled = false;
                return;
            }
            Vector3 liveOrigin = _speargunMuzzle != null && _handSpeargun != null && _handSpeargun.activeSelf
                ? _speargunMuzzle.position
                : _spearStart;
            float norm = 1f - (_spearAnimTimer / 0.46f);
            // Outbound dart (0..0.38) -> rapid tether reel-back (0.38..1.0)
            Vector3 cur = norm <= 0.38f
                ? Vector3.Lerp(liveOrigin, _spearEnd, norm / 0.38f)
                : Vector3.Lerp(_spearEnd, liveOrigin, (norm - 0.38f) / 0.62f);

            if (_spearObj != null)
            {
                _spearObj.transform.position = cur;
                Vector3 dir = (_spearEnd - liveOrigin).normalized;
                if (dir.sqrMagnitude > 0.001f) _spearObj.transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, 0f, 0f);
            }
            if (_spearHitActive && _reeledFishVisual != null && _reeledFishVisual.activeSelf && norm >= 0.34f)
            {
                _reeledFishVisual.transform.position = cur;
                _reeledFishVisual.transform.Rotate(0f, 420f * dt, 0f, Space.Self);
            }
            if (_tetherLine != null)
            {
                _tetherLine.SetPosition(0, liveOrigin);
                _tetherLine.SetPosition(1, cur);
            }
        }

        // =====================================================================
        // COMPACT WATER-ONLY SCUBA & HARPOON HUD
        // =====================================================================
        private void BuildWaterHud()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 20);
            OurWorldUiKit.EnsureInitialized();

            _hudCanvas = new GameObject("Canvas_ScubaSpearfishingHUD");
            _hudCanvas.layer = LayerMask.NameToLayer("UI");
            _hudCanvas.transform.SetParent(transform, false);
            Canvas c = _hudCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 140;
            CanvasScaler cs = _hudCanvas.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _hudCanvas.AddComponent<GraphicRaycaster>();

            _hudRoot = new GameObject("ScubaHudRoot", typeof(RectTransform));
            _hudRoot.transform.SetParent(_hudCanvas.transform, false);
            RectTransform rt = (RectTransform)_hudRoot.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // Subtle atmospheric underwater cyan tint when submerged (non-blocking)
            GameObject tintGo = new GameObject("UnderwaterDiveTint", typeof(RectTransform), typeof(Image));
            tintGo.transform.SetParent(_hudRoot.transform, false);
            RectTransform trt = (RectTransform)tintGo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            _diveTintOverlay = tintGo.GetComponent<Image>();
            _diveTintOverlay.color = new Color(0.04f, 0.32f, 0.48f, 0f);
            _diveTintOverlay.raycastTarget = false;

            // Sleek compact dark-glass Oxygen + Target pill tucked cleanly below the top compass pill
            GameObject topCard = new GameObject("OxygenAndTargetCard", typeof(RectTransform), typeof(Image));
            _topOxygenCard = topCard;
            topCard.transform.SetParent(_hudRoot.transform, false);
            RectTransform tcRt = (RectTransform)topCard.transform;
            tcRt.anchorMin = new Vector2(0.5f, 1f);
            tcRt.anchorMax = new Vector2(0.5f, 1f);
            tcRt.pivot = new Vector2(0.5f, 1f);
            tcRt.anchoredPosition = new Vector2(0f, -92f);
            tcRt.sizeDelta = new Vector2(360f, 54f);
            Image tcImg = topCard.GetComponent<Image>();
            tcImg.sprite = OurWorldUiKit.PillSprite;
            tcImg.type = Image.Type.Sliced;
            tcImg.color = new Color(0.05f, 0.09f, 0.14f, 0.84f);
            OurWorldUiKit.AddHairlineBorder(topCard.transform, OurWorldUiKit.PillOutlineSprite, new Color(0.22f, 0.84f, 0.96f, 0.48f));

            // Slim oxygen bar track
            GameObject oxyBg = new GameObject("OxyBg", typeof(RectTransform), typeof(Image));
            oxyBg.transform.SetParent(topCard.transform, false);
            RectTransform obRt = (RectTransform)oxyBg.transform;
            obRt.anchorMin = new Vector2(0f, 1f); obRt.anchorMax = new Vector2(1f, 1f);
            obRt.pivot = new Vector2(0.5f, 1f);
            obRt.anchoredPosition = new Vector2(0f, -8f);
            obRt.sizeDelta = new Vector2(-36f, 7f);
            oxyBg.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.22f, 0.95f);

            GameObject oxyFill = new GameObject("OxyFill", typeof(RectTransform), typeof(Image));
            oxyFill.transform.SetParent(oxyBg.transform, false);
            RectTransform ofRt = (RectTransform)oxyFill.transform;
            ofRt.anchorMin = Vector2.zero; ofRt.anchorMax = Vector2.one;
            ofRt.offsetMin = Vector2.zero; ofRt.offsetMax = Vector2.zero;
            _oxyBarFill = oxyFill.GetComponent<Image>();
            _oxyBarFill.type = Image.Type.Filled;
            _oxyBarFill.fillMethod = Image.FillMethod.Horizontal;
            _oxyBarFill.color = new Color(0.22f, 0.86f, 0.98f, 1f);

            _oxyLabel = CreateHudText("OxyText", topCard.transform, font, new Vector2(0f, -18f), new Vector2(340f, 18f), 13, new Color(0.76f, 0.94f, 1f));
            _targetLabel = CreateHudText("TargetText", topCard.transform, font, new Vector2(0f, -34f), new Vector2(340f, 18f), 13, new Color(0.98f, 0.84f, 0.34f));

            // Dynamic screen-space target lock reticle (tracks locked underwater fish in real time!)
            GameObject retGo = new GameObject("FishLockReticle", typeof(RectTransform), typeof(Image));
            retGo.transform.SetParent(_hudRoot.transform, false);
            _lockReticleRect = (RectTransform)retGo.transform;
            _lockReticleRect.sizeDelta = new Vector2(84f, 84f);
            Image retImg = retGo.GetComponent<Image>();
            retImg.sprite = OurWorldUiKit.PillOutlineSprite;
            retImg.type = Image.Type.Sliced;
            retImg.color = new Color(0.24f, 0.96f, 0.88f, 0.92f);
            retImg.raycastTarget = false;
            _lockReticleText = CreateHudText("RetLbl", retGo.transform, font, new Vector2(0f, 22f), new Vector2(220f, 22f), 13, new Color(1f, 0.88f, 0.34f));
            _lockReticleText.raycastTarget = false;
            retGo.SetActive(false);

            // Three sleek dark-glass action pills side-by-side at bottom-center (cleanly above Eğil/Takla/Kam, ZERO overlap with Atla/Vur/Koş!)
            Button diveBtn = CreateBottomGlassButton("DiveBtn", _hudRoot.transform, font, new Vector2(-168f, 134f), new Vector2(154f, 50f),
                new Color(0.06f, 0.11f, 0.17f, 0.88f), new Color(0.24f, 0.82f, 0.96f, 0.65f), out _diveBtnLabel);
            diveBtn.onClick.AddListener(ToggleDive);

            _harpoonBtn = CreateBottomGlassButton("HarpoonBtn", _hudRoot.transform, font, new Vector2(0f, 134f), new Vector2(158f, 50f),
                new Color(0.14f, 0.09f, 0.06f, 0.90f), new Color(0.98f, 0.68f, 0.24f, 0.72f), out _harpoonBtnLabel);
            _harpoonBtn.onClick.AddListener(FireHarpoon);

            Button marketBtn = CreateBottomGlassButton("FishMarketWaterBtn", _hudRoot.transform, font, new Vector2(168f, 134f), new Vector2(154f, 50f),
                new Color(0.06f, 0.14f, 0.15f, 0.88f), new Color(0.30f, 0.92f, 0.68f, 0.65f), out _marketBtnLabel);
            marketBtn.onClick.AddListener(() => FishMarketPanelController.EnsureInstance().Open(0));

            _hudRoot.SetActive(false);
        }

        private void UpdateLockReticleScreenPosition()
        {
            if (_lockReticleRect == null) return;
            if (!_isDiving || _lockedTarget == null || _lockedTarget.Root == null || _camera == null)
            {
                if (_lockReticleRect.gameObject.activeSelf) _lockReticleRect.gameObject.SetActive(false);
                return;
            }
            Vector3 sp = _camera.WorldToScreenPoint(_lockedTarget.Root.transform.position);
            if (sp.z <= 0.2f)
            {
                if (_lockReticleRect.gameObject.activeSelf) _lockReticleRect.gameObject.SetActive(false);
                return;
            }
            if (!_lockReticleRect.gameObject.activeSelf) _lockReticleRect.gameObject.SetActive(true);
            _lockReticleRect.position = new Vector3(sp.x, sp.y, 0f);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 7f) * 0.08f;
            _lockReticleRect.localScale = new Vector3(pulse, pulse, 1f);
            if (_lockReticleText != null)
            {
                string nm = IsEn ? _lockedTarget.Spec.NameEn : _lockedTarget.Spec.NameTr;
                _lockReticleText.text = $"🎯 {nm}";
            }
        }

        private void RefreshWaterHud()
        {
            if (_hudRoot == null || !_hudRoot.activeSelf) return;
            bool en = IsEn;
            float maxOxy = FishingSimulationEconomy.MaxOxygenSeconds;
            bool showOxyCard = _isDiving || _oxygenRemaining < maxOxy - 0.5f;
            if (_topOxygenCard != null && _topOxygenCard.activeSelf != showOxyCard)
            {
                _topOxygenCard.SetActive(showOxyCard);
            }
            float frac = Mathf.Clamp01(_oxygenRemaining / Mathf.Max(1f, maxOxy));
            _oxyBarFill.fillAmount = frac;
            _oxyBarFill.color = frac < 0.25f ? new Color(0.95f, 0.28f, 0.26f) : new Color(0.22f, 0.86f, 0.98f);

            if (_diveTintOverlay != null)
            {
                float targetAlpha = _isDiving ? 0.14f : 0f;
                Color c = _diveTintOverlay.color;
                c.a = Mathf.MoveTowards(c.a, targetAlpha, Time.deltaTime * 0.65f);
                _diveTintOverlay.color = c;
            }

            float curDepth = PlayerModeController.Instance != null
                ? Mathf.Max(0f, _surfaceY - PlayerModeController.Instance.ActiveWorldPosition.y)
                : 0f;
            int oxyPct = Mathf.RoundToInt(frac * 100f);
            _oxyLabel.text = en
                ? $"O₂ {oxyPct}% ({_oxygenRemaining:0}s) · Depth {curDepth:0.0}m · {FishingSimulationEconomy.ScubaNamesEn[FishingSimulationEconomy.ScubaLevel - 1]}"
                : $"O₂ %{oxyPct} ({_oxygenRemaining:0} sn) · Derinlik {curDepth:0.0}m · {FishingSimulationEconomy.ScubaNamesTr[FishingSimulationEconomy.ScubaLevel - 1]}";

            if (_lockedTarget != null && _lockedTarget.Root != null)
            {
                float d = Vector3.Distance(PlayerModeController.Instance.ActiveWorldPosition, _lockedTarget.Root.transform.position);
                string nm = en ? _lockedTarget.Spec.NameEn : _lockedTarget.Spec.NameTr;
                _targetLabel.text = $"🎯 {nm} · {FishingSimulationEconomy.LengthCm(_lockedTarget.Spec.Index, _lockedTarget.Weight):0}cm · {d:0.0}m [{FishingSimulationEconomy.RarityLabel(_lockedTarget.Spec.Rarity, en)}]";
            }
            else
            {
                _targetLabel.text = en ? "Swim near underwater fish & aim to lock!" : "Su altındaki balıklara yaklaşıp nişan al!";
            }

            _diveBtnLabel.text = _isDiving ? (en ? "⬆ Surface (C)" : "⬆ Yüzeye Çık") : (en ? "🤿 Dive (C)" : "🤿 Dalış Yap");
            _harpoonBtnLabel.text = _harpoonCooldown > 0.05f
                ? (en ? "Reloading..." : "Yükleniyor...")
                : (en ? "🔱 Harpoon (F)" : "🔱 Zıpkın At");
            _harpoonBtn.interactable = _harpoonCooldown <= 0.05f && _isDiving;
            if (_marketBtnLabel != null)
            {
                int cnt = FishingSimulationEconomy.GetCoolerFishCount();
                _marketBtnLabel.text = en ? $"🐟 Market ({cnt})" : $"🐟 Pazar ({cnt})";
            }
        }

        private static Text CreateHudText(string name, Transform parent, Font font, Vector2 pos, Vector2 size, int fontSize, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.color = col;
            t.alignment = TextAnchor.MiddleCenter;
            return t;
        }

        private static Button CreateBottomGlassButton(string name, Transform parent, Font font, Vector2 pos, Vector2 size, Color bgCol, Color borderCol, out Text lbl)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = OurWorldUiKit.PillSprite;
            img.type = Image.Type.Sliced;
            img.color = bgCol;
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.PillOutlineSprite, borderCol);

            GameObject tGo = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            tGo.transform.SetParent(go.transform, false);
            RectTransform tRt = (RectTransform)tGo.transform;
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero; tRt.offsetMax = Vector2.zero;
            lbl = tGo.GetComponent<Text>();
            lbl.font = font;
            lbl.fontSize = 16;
            lbl.fontStyle = FontStyle.Bold;
            lbl.color = new Color(0.96f, 0.98f, 1f);
            lbl.alignment = TextAnchor.MiddleCenter;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            return btn;
        }
    }
}
