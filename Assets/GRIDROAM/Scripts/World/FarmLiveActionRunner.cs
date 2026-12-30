using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    public enum FarmToolKind
    {
        Trowel = 0,
        WateringCan = 1,
        SeedSack = 2,
        HarvestBasket = 3
    }

    /// <summary>
    /// Live 3D Farm Simulation Choreographer:
    /// Closes the 2D Farm modal when a plot action is chosen near the farm, physically walks Deniz
    /// to the raised soil bed, equips a PBR-textured 3D tool (oak-handled steel trowel, galvanized
    /// watering can with pouring water stream, burlap fertilizer sack, or woven harvest basket),
    /// frames an angled showcase camera with a dark-glass progress pill, and triggers the 3D plant
    /// stage / wet soil / harvest change right in front of the player!
    /// </summary>
    [DefaultExecutionOrder(905)]
    public sealed class FarmLiveActionRunner : MonoBehaviour
    {
        public static FarmLiveActionRunner Instance { get; private set; }
        public bool IsRunning => _activeRoutine != null;

        private Coroutine _activeRoutine;
        private GameObject _hudCanvas;
        private GameObject _hudPill;
        private Text _hudLabel;
        private Image _hudFill;

        private readonly Dictionary<FarmToolKind, Transform> _tools = new Dictionary<FarmToolKind, Transform>(4);
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>(24);

        private Material _woodMat;
        private Material _steelMat;
        private Material _linenMat;
        private Material _dropMat;
        private Mesh _dropMesh;
        private ParticleSystem _pourParticles;

        private Transform _activeTool;
        private Transform _spoutTip;
        private Transform _palm;
        private ProceduralHumanoid _actor;
        private Camera _camera;
        private Vector3 _rigPos, _viewPos, _focusPos, _handPos;
        private Quaternion _rigRot, _toolRot;
        private float _camBlend, _rigFov, _nextDropTime;
        private bool _camOverridden;
        private FarmToolKind _currentKind;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static FarmLiveActionRunner EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_FarmLiveActionRunner");
            return go.AddComponent<FarmLiveActionRunner>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            InitMaterials();
            BuildProgressHud();
        }

        private void OnDisable()
        {
            if (_activeRoutine != null) StopCoroutine(_activeRoutine);
            ReleaseWork();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        public static bool CanRunLiveAt(Transform targetPlot)
        {
            if (targetPlot == null) return false;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.FootController == null) return false;
            Vector3 d = mode.ActiveWorldPosition - targetPlot.position;
            d.y = 0f;
            return d.sqrMagnitude <= 72f * 72f;
        }

        public void RunPlotAction(
            FarmPlotInteractable plot,
            FarmToolKind toolKind,
            string labelText,
            Color barColor,
            float duration,
            bool reopenPanelAfter,
            Action onClimax)
        {
            if (IsRunning || plot == null || !isActiveAndEnabled) return;
            _currentKind = toolKind;
            _activeRoutine = StartCoroutine(ActionRoutine(
                plot.transform,
                labelText,
                barColor,
                Mathf.Clamp(duration, 1.15f, 2.45f),
                reopenPanelAfter,
                onClimax));
        }

        private IEnumerator ActionRoutine(
            Transform plotTf,
            string labelText,
            Color fxColor,
            float workDuration,
            bool reopenPanelAfter,
            Action onClimax)
        {
            yield return null;
            try
            {
                PlayerModeController mode = PlayerModeController.Instance;
                PlayerFootController foot = mode != null ? mode.FootController : null;
                ProceduralHumanoid hum = foot != null ? foot.Humanoid : null;

                if (FarmPanelController.Instance != null && FarmPanelController.Instance.IsOpen)
                {
                    FarmPanelController.Instance.Close();
                }

                if (mode != null)
                {
                    if (mode.CurrentMode != ControlMode.OnFoot) mode.TryExitVehicle();
                    mode.SetModalLock(this, true);
                }

                if (mode == null || foot == null || !foot.isActiveAndEnabled ||
                    !foot.TryGetComponent<CharacterController>(out CharacterController cc) || !cc.enabled)
                {
                    onClimax?.Invoke();
                    yield break;
                }

                _actor = hum;
                if (_hudCanvas != null) _hudCanvas.SetActive(true);
                if (_hudPill != null) _hudPill.SetActive(true);
                if (_hudLabel != null) _hudLabel.text = labelText;
                if (_hudFill != null)
                {
                    _hudFill.rectTransform.anchorMax = new Vector2(0.03f, 1f);
                    _hudFill.color = fxColor;
                }

                // Compute clean stand position right beside the raised plot bed
                Vector3 plotPos = plotTf.position;
                Vector3 fromPlot = foot.transform.position - plotPos;
                fromPlot.y = 0f;
                if (fromPlot.sqrMagnitude < 0.04f) fromPlot = -plotTf.forward;
                Vector3 approachDir = fromPlot.normalized;
                Vector3 standPos = plotPos + approachDir * 0.96f;
                standPos.y = foot.transform.position.y;

                // Walk Deniz smoothly to the plot (cap walk phase to 2.2s so distant farm plots stay snappy)
                float walkTimeout = 2.25f;
                float stalled = 0f;
                while (walkTimeout > 0f && stalled < 0.55f && cc != null && cc.enabled)
                {
                    Vector3 cur = foot.transform.position;
                    Vector3 delta = standPos - cur;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist <= 0.16f) break;

                    float dt = Time.deltaTime;
                    walkTimeout -= dt;
                    Vector3 dir = delta / dist;
                    float spd = dist > 6.5f ? 5.4f : 3.9f;
                    cc.Move((dir * Mathf.Min(dist, spd * dt)) + Vector3.down * (4.5f * dt));

                    Vector3 moved = foot.transform.position - cur;
                    moved.y = 0f;
                    stalled = Vector3.Dot(moved, dir) < 0.10f * dt ? stalled + dt : 0f;

                    Quaternion wantRot = Quaternion.LookRotation(dir, Vector3.up);
                    foot.transform.rotation = Quaternion.Slerp(foot.transform.rotation, wantRot, 1f - Mathf.Exp(-12f * dt));
                    if (hum != null) hum.SetLocomotion(spd, true, 0f, dir);
                    yield return null;
                }

                // If plot boxes blocked direct line, step gently to plot edge
                Vector3 finalGap = plotPos - foot.transform.position;
                finalGap.y = 0f;
                if (finalGap.magnitude > 2.15f)
                {
                    Vector3 snapSpot = plotPos + approachDir * 1.02f;
                    snapSpot.y = plotPos.y;
                    foot.TeleportTo(snapSpot, Quaternion.LookRotation(-approachDir, Vector3.up));
                }

                Vector3 facePlot = plotPos - foot.transform.position;
                facePlot.y = 0f;
                if (facePlot.sqrMagnitude > 0.001f)
                {
                    foot.transform.rotation = Quaternion.LookRotation(facePlot.normalized, Vector3.up);
                }
                if (hum != null) hum.SetLocomotion(0f, true, 0f);

                // Frame camera from a clear 3/4 side-elevated gardening angle
                _camera = Camera.main;
                _palm = hum != null ? hum.RightForearm : null;
                _activeTool = GetOrBuildTool(_currentKind);
                _spoutTip = _activeTool != null ? _activeTool.Find("SpoutTip") : null;
                if (_activeTool != null) _activeTool.gameObject.SetActive(true);

                Vector3 origin = foot.transform.position;
                Vector3 fwd = facePlot.sqrMagnitude > 0.001f ? facePlot.normalized : foot.transform.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                bool kneelWork = _currentKind == FarmToolKind.Trowel || _currentKind == FarmToolKind.HarvestBasket;

                _focusPos = Vector3.Lerp(origin + Vector3.up * (kneelWork ? 0.62f : 0.85f), plotPos + Vector3.up * 0.34f, 0.65f);
                _viewPos = origin - fwd * 1.15f + right * 1.75f + Vector3.up * (kneelWork ? 1.55f : 1.95f);

                if (_currentKind == FarmToolKind.WateringCan || _currentKind == FarmToolKind.SeedSack)
                {
                    PrepareParticles(_currentKind == FarmToolKind.WateringCan
                        ? new Color(0.46f, 0.84f, 1.0f, 1f)
                        : new Color(0.96f, 0.80f, 0.28f, 1f));
                }

                bool climaxFired = false;
                float elapsed = 0f;
                int lastPct = -1;
                int lastBurstTick = -1;
                Color soilCol = new Color(0.44f, 0.29f, 0.16f);

                while (elapsed < workDuration)
                {
                    float dt = Time.deltaTime;
                    elapsed += dt;
                    float p = Mathf.Clamp01(elapsed / workDuration);
                    _camBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.34f));

                    if (_hudFill != null) _hudFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, p), 1f);
                    int pct = Mathf.RoundToInt(p * 20f) * 5;
                    if (pct != lastPct && _hudLabel != null)
                    {
                        lastPct = pct;
                        _hudLabel.text = $"{labelText}  %{pct}";
                    }

                    // Work the near side of the bed: its centre is further away than an arm.
                    Vector3 flatBed = plotPos - origin; flatBed.y = 0f;
                    Vector3 bedTarget = origin + fwd * Mathf.Min(flatBed.magnitude, 0.60f);
                    bedTarget.y = plotPos.y + 0.28f;
                    float sweep = Mathf.Sin(p * Mathf.PI * 4f);
                    float dip = Mathf.Abs(Mathf.Sin(p * Mathf.PI * 3f));

                    if (_currentKind == FarmToolKind.WateringCan)
                    {
                        if (hum != null) hum.SetKneel(0f, true);
                        _handPos = origin + fwd * 0.42f + right * (0.10f + sweep * 0.15f) + Vector3.up * (0.94f + Mathf.Sin(p * 6.28f) * 0.03f);
                        _toolRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(34f, sweep * 14f, 0f);
                        Vector3 lSupport = _handPos + _toolRot * (CanSide - CanHandle);
                        if (hum != null) hum.SetDualHandAction(true, lSupport, _handPos, 1f, 1f, 18f, 16f, 0.05f);
                    }
                    else if (_currentKind == FarmToolKind.SeedSack)
                    {
                        if (hum != null) hum.SetKneel(0f, true);
                        Vector3 sackHold = origin + fwd * 0.28f - right * 0.18f + Vector3.up * 0.96f;
                        _handPos = origin + fwd * (0.46f + dip * 0.14f) + right * (0.16f + sweep * 0.22f) + Vector3.up * (0.88f - dip * 0.10f);
                        _toolRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(8f, sweep * 5f, 0f);
                        _leftPos = sackHold;
                        if (hum != null) hum.SetDualHandAction(true, sackHold, _handPos, 1f, 1f, 16f, 18f, 0.04f);
                    }
                    else if (_currentKind == FarmToolKind.HarvestBasket)
                    {
                        float kn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.20f));
                        if (hum != null) hum.SetKneel(kn, true);
                        Vector3 basketHold = origin + fwd * 0.34f - right * 0.20f + Vector3.up * 0.52f;
                        _handPos = Vector3.Lerp(bedTarget + right * (sweep * 0.16f) + Vector3.up * 0.08f, basketHold + Vector3.up * 0.12f, dip);
                        _toolRot = Quaternion.LookRotation(fwd, Vector3.up);
                        _leftPos = basketHold;
                        if (hum != null) hum.SetDualHandAction(true, basketHold, _handPos, 1f, 1f, 26f, 26f, 0.08f);
                    }
                    else // Trowel (Planting & Weeding)
                    {
                        float kn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.20f));
                        if (hum != null) hum.SetKneel(kn, true);
                        Vector3 kneeBrace = origin + fwd * 0.30f - right * 0.16f + Vector3.up * 0.50f;
                        _handPos = bedTarget + right * (0.08f + sweep * 0.10f) + Vector3.up * (0.14f - dip * 0.12f);
                        _toolRot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(42f + dip * 24f, 0f, 0f);
                        if (hum != null) hum.SetDualHandAction(true, kneeBrace, _handPos, 1f, 1f, 28f, 28f, 0.08f);

                        int burstIdx = Mathf.FloorToInt(p * 3f);
                        if (burstIdx > lastBurstTick)
                        {
                            lastBurstTick = burstIdx;
                            GameFeelAudio.SpawnBurst(bedTarget, soilCol, count: 6, spread: 0.28f);
                        }
                    }

                    if (!climaxFired && p >= 0.68f)
                    {
                        climaxFired = true;
                        onClimax?.Invoke();
                        GameFeelAudio.SpawnBurst(bedTarget + Vector3.up * 0.12f, fxColor, count: 12, spread: 0.45f);
                    }

                    yield return null;
                }

                if (!climaxFired)
                {
                    onClimax?.Invoke();
                }

                if (_activeTool != null) _activeTool.gameObject.SetActive(false);
                if (_pourParticles != null) _pourParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (hum != null)
                {
                    hum.SetKneel(0f, true);
                    hum.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                }

                // Brief 0.42s admire pause while blending camera cleanly back to player rig
                for (float t = 0f; t < 0.42f; t += Time.deltaTime)
                {
                    _camBlend = 1f - Mathf.SmoothStep(0f, 1f, t / 0.42f);
                    yield return null;
                }

                ReleaseWork();
                if (reopenPanelAfter && FarmPanelController.Instance != null)
                {
                    FarmPanelController.Instance.Open();
                }
            }
            finally
            {
                if (_activeRoutine != null) ReleaseWork();
            }
        }

        private void Update()
        {
            RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (_camOverridden && _camera != null)
            {
                _camera.transform.SetPositionAndRotation(_rigPos, _rigRot);
                _camera.fieldOfView = _rigFov;
            }
            _camOverridden = false;
        }

        private static readonly Vector3 CanHandle = new Vector3(0f, 0.135f, 0.02f), CanSide = new Vector3(-0.11f, 0.0f, -0.03f);
        private Vector3 _leftPos;

        private void LateUpdate()
        {
            if (_activeTool != null && _activeTool.gameObject.activeSelf)
            {
                // The tool hangs from its own handle at the hand target; the hand layer closes the fingers there and
                // takes the tool along on bodies whose arm is shorter.
                bool inLeft = _currentKind == FarmToolKind.HarvestBasket || _currentKind == FarmToolKind.SeedSack;
                HandHold hold = _currentKind == FarmToolKind.WateringCan ? HandHold.Rod(_activeTool, CanHandle, Vector3.forward, 0.013f, 0.05f, 1)
                    : _currentKind == FarmToolKind.HarvestBasket ? HandHold.Rod(_activeTool, new Vector3(0f, 0.13f, 0.04f), Vector3.forward, 0.014f, 0.05f, 1)
                    : _currentKind == FarmToolKind.SeedSack ? HandHold.Rod(_activeTool, new Vector3(0f, 0.085f, 0.04f), Vector3.up, 0.033f, 0f, 1)
                    : HandHold.Rod(_activeTool, new Vector3(0f, 0f, -0.07f), Vector3.forward, 0.018f, 0.03f, 1);
                _activeTool.SetPositionAndRotation((inLeft ? _leftPos : _handPos) - _toolRot * hold.point, _toolRot);
                HandGripLayer grip = _actor != null ? _actor.Grip : null;
                if (grip != null)
                {
                    grip.Hold(inLeft, hold.Carried());
                    if (_currentKind == FarmToolKind.WateringCan) grip.Hold(true, HandHold.Face(_activeTool, CanSide, Vector3.left));
                    else if (inLeft) grip.Hold(false, HandHold.Fingers(_currentKind == FarmToolKind.SeedSack ? 0.026f : 0.035f));
                }

                if (_spoutTip != null && _pourParticles != null && Time.time >= _nextDropTime)
                {
                    _nextDropTime = Time.time + 0.03f;
                    EmitStream(_currentKind == FarmToolKind.SeedSack ? _handPos : _spoutTip.position, _focusPos);
                }
            }

            if (_camera == null || _camBlend <= 0.001f) return;

            _rigPos = _camera.transform.position;
            _rigRot = _camera.transform.rotation;
            _rigFov = _camera.fieldOfView;
            _camOverridden = true;

            Vector3 eye = _viewPos;
            Vector3 seg = eye - _focusPos;
            if (seg.sqrMagnitude > 0.01f &&
                Physics.SphereCast(_focusPos, 0.16f, seg.normalized, out RaycastHit hit, seg.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                eye = _focusPos + seg.normalized * Mathf.Max(0.45f, hit.distance - 0.12f);
            }

            Vector3 camPos = Vector3.Lerp(_rigPos, eye, _camBlend);
            Quaternion lookRot = (eye - _focusPos).sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(_focusPos - eye, Vector3.up)
                : _rigRot;
            _camera.transform.SetPositionAndRotation(camPos, Quaternion.Slerp(_rigRot, lookRot, _camBlend));
            _camera.fieldOfView = Mathf.Lerp(_rigFov, 52f, _camBlend);
        }

        private void ReleaseWork()
        {
            _camBlend = 0f;
            RestoreCamera();
            if (_actor != null)
            {
                _actor.SetKneel(0f, true);
                _actor.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
                _actor.SetLocomotion(0f, true, 0f);
                _actor = null;
            }
            if (_activeTool != null) _activeTool.gameObject.SetActive(false);
            if (_pourParticles != null) _pourParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_hudPill != null) _hudPill.SetActive(false);
            if (_hudCanvas != null) _hudCanvas.SetActive(false);
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.SetModalLock(this, false);
            _activeRoutine = null;
        }

        private void InitMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _woodMat = MakePbr(lit, "MAT_FarmToolWood", new Color(0.66f, 0.46f, 0.26f), 0.28f, "wood_oak_albedo", "wood_oak_normal");
            _steelMat = MakePbr(lit, "MAT_FarmToolSteel", new Color(0.72f, 0.76f, 0.80f), 0.74f, "hamidiye_concrete_slab_albedo", "metal_brushed_normal", metallic: 0.78f);
            _linenMat = MakePbr(lit, "MAT_FarmToolLinen", new Color(0.78f, 0.66f, 0.46f), 0.16f, "fabric_linen_albedo", "fabric_linen_normal");
            _dropMat = new Material(lit) { name = "MAT_FarmPourDrop" };
            if (_dropMat.HasProperty("_Smoothness")) _dropMat.SetFloat("_Smoothness", 0.92f);
            _owned.Add(_dropMat);
        }

        private Material MakePbr(Shader sh, string name, Color col, float smooth, string albedoName, string normalName, float metallic = 0f)
        {
            Material m = new Material(sh) { name = name, color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoName);
            if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalName);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.EnableKeyword("_NORMALMAP");
            }
            _owned.Add(m);
            return m;
        }

        private Transform GetOrBuildTool(FarmToolKind kind)
        {
            if (_tools.TryGetValue(kind, out Transform existing) && existing != null) return existing;

            GameObject root = new GameObject($"FarmTool_{kind}");
            root.transform.SetParent(transform, false);

            switch (kind)
            {
                case FarmToolKind.Trowel:
                {
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.06f), new Vector3(0.036f, 0.085f, 0.036f), Quaternion.Euler(90f, 0f, 0f), _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.01f, 0.05f), new Vector3(0.016f, 0.045f, 0.016f), Quaternion.Euler(78f, 0f, 0f), _steelMat);
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.025f, 0.16f), new Vector3(0.085f, 0.014f, 0.16f), Quaternion.Euler(10f, 0f, 0f), _steelMat);
                    break;
                }
                case FarmToolKind.WateringCan:
                {
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.08f, 0.04f), new Vector3(0.22f, 0.14f, 0.22f), Quaternion.identity, _steelMat);
                    // A bow handle with room for the fingers above the lid.
                    AddPrim(root.transform, PrimitiveType.Cylinder, CanHandle, new Vector3(0.026f, 0.085f, 0.026f), Quaternion.Euler(90f, 0f, 0f), _steelMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, CanHandle + new Vector3(0f, -0.04f, -0.08f), new Vector3(0.022f, 0.045f, 0.022f), Quaternion.identity, _steelMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, CanHandle + new Vector3(0f, -0.04f, 0.08f), new Vector3(0.022f, 0.045f, 0.022f), Quaternion.identity, _steelMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, -0.02f, 0.22f), new Vector3(0.034f, 0.14f, 0.034f), Quaternion.Euler(54f, 0f, 0f), _steelMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0.33f), new Vector3(0.085f, 0.018f, 0.085f), Quaternion.Euler(54f, 0f, 0f), _woodMat);
                    GameObject tip = new GameObject("SpoutTip");
                    tip.transform.SetParent(root.transform, false);
                    tip.transform.localPosition = new Vector3(0f, 0.06f, 0.35f);
                    break;
                }
                case FarmToolKind.SeedSack:
                {
                    AddPrim(root.transform, PrimitiveType.Sphere, new Vector3(0f, -0.04f, 0.04f), new Vector3(0.18f, 0.22f, 0.16f), Quaternion.identity, _linenMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.095f, 0.04f), new Vector3(0.062f, 0.05f, 0.062f), Quaternion.identity, _linenMat);
                    GameObject tip = new GameObject("SpoutTip");
                    tip.transform.SetParent(root.transform, false);
                    tip.transform.localPosition = new Vector3(0f, -0.02f, 0.12f);
                    break;
                }
                case FarmToolKind.HarvestBasket:
                {
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.08f, 0.04f), new Vector3(0.34f, 0.03f, 0.26f), Quaternion.identity, _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.01f, 0.16f), new Vector3(0.34f, 0.14f, 0.025f), Quaternion.identity, _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.01f, -0.08f), new Vector3(0.34f, 0.14f, 0.025f), Quaternion.identity, _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(-0.16f, -0.01f, 0.04f), new Vector3(0.025f, 0.14f, 0.26f), Quaternion.identity, _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cube, new Vector3(0.16f, -0.01f, 0.04f), new Vector3(0.025f, 0.14f, 0.26f), Quaternion.identity, _woodMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.13f, 0.04f), new Vector3(0.028f, 0.125f, 0.028f), Quaternion.Euler(90f, 0f, 0f), _linenMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0.16f), new Vector3(0.022f, 0.045f, 0.022f), Quaternion.identity, _linenMat);
                    AddPrim(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, -0.08f), new Vector3(0.022f, 0.045f, 0.022f), Quaternion.identity, _linenMat);
                    break;
                }
            }

            root.SetActive(false);
            _tools[kind] = root.transform;
            return root.transform;
        }

        private static void AddPrim(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void PrepareParticles(Color col)
        {
            if (_pourParticles == null)
            {
                GameObject go = new GameObject("FarmPourStream");
                go.transform.SetParent(transform, false);
                _pourParticles = go.AddComponent<ParticleSystem>();
                _pourParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _pourParticles.main;
                main.maxParticles = 96;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0.72f;
                main.playOnAwake = false;
                var em = _pourParticles.emission;
                em.enabled = false;
                var sh = _pourParticles.shape;
                sh.enabled = false;

                _dropMesh = new Mesh { name = "FarmDroplet" };
                _dropMesh.vertices = new[]
                {
                    Vector3.up * 0.5f, Vector3.down * 0.5f, Vector3.left * 0.5f,
                    Vector3.forward * 0.5f, Vector3.right * 0.5f, Vector3.back * 0.5f
                };
                _dropMesh.triangles = new[] { 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 2, 1, 3, 2, 1, 4, 3, 1, 5, 4, 1, 2, 5 };
                _dropMesh.RecalculateNormals();
                _owned.Add(_dropMesh);

                var psr = go.GetComponent<ParticleSystemRenderer>();
                psr.renderMode = ParticleSystemRenderMode.Mesh;
                psr.mesh = _dropMesh;
                psr.sharedMaterial = _dropMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
            _dropMat.color = col;
            if (_dropMat.HasProperty("_BaseColor")) _dropMat.SetColor("_BaseColor", col);
            _pourParticles.Play();
        }

        private void EmitStream(Vector3 from, Vector3 target)
        {
            Vector3 delta = target - from;
            if (delta.sqrMagnitude < 0.01f) return;
            for (int i = 0; i < 6; i++)
            {
                Vector3 jitter = UnityEngine.Random.insideUnitSphere * 0.09f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = from + jitter * 0.3f,
                    velocity = delta * 2.1f + jitter * 1.4f,
                    startSize = _currentKind == FarmToolKind.WateringCan ? 0.032f : 0.026f,
                    startLifetime = 0.42f
                };
                _pourParticles.Emit(ep, 1);
            }
        }

        private void BuildProgressHud()
        {
            OurWorldUiKit.EnsureInitialized();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Font.CreateDynamicFontFromOSFont("Arial", 20);

            _hudCanvas = new GameObject("Canvas_FarmLiveAction");
            _hudCanvas.layer = LayerMask.NameToLayer("UI");
            _hudCanvas.transform.SetParent(transform, false);
            Canvas c = _hudCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 186;
            CanvasScaler cs = _hudCanvas.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _hudPill = new GameObject("FarmLivePill", typeof(RectTransform), typeof(Image));
            _hudPill.transform.SetParent(_hudCanvas.transform, false);
            RectTransform rt = (RectTransform)_hudPill.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 128f);
            rt.sizeDelta = new Vector2(540f, 68f);
            Image bg = _hudPill.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.PillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.09f, 0.14f, 0.92f);
            OurWorldUiKit.AddHairlineBorder(_hudPill.transform, OurWorldUiKit.PillOutlineSprite, new Color(0.22f, 0.84f, 0.54f, 0.65f));

            GameObject lblGo = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(_hudPill.transform, false);
            RectTransform lrt = (RectTransform)lblGo.transform;
            lrt.anchorMin = new Vector2(0f, 0.42f);
            lrt.anchorMax = new Vector2(1f, 0.95f);
            lrt.offsetMin = new Vector2(18f, 0f);
            lrt.offsetMax = new Vector2(-18f, 0f);
            _hudLabel = lblGo.GetComponent<Text>();
            _hudLabel.font = font;
            _hudLabel.fontSize = 22;
            _hudLabel.resizeTextForBestFit = true;
            _hudLabel.resizeTextMinSize = 15;
            _hudLabel.resizeTextMaxSize = 22;
            _hudLabel.fontStyle = FontStyle.Bold;
            _hudLabel.color = new Color(0.96f, 0.98f, 1f);
            _hudLabel.alignment = TextAnchor.MiddleCenter;

            GameObject trk = new GameObject("Track", typeof(RectTransform), typeof(Image));
            trk.transform.SetParent(_hudPill.transform, false);
            RectTransform trt = (RectTransform)trk.transform;
            trt.anchorMin = new Vector2(0.06f, 0.14f);
            trt.anchorMax = new Vector2(0.94f, 0.34f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            trk.GetComponent<Image>().color = new Color(0.10f, 0.16f, 0.24f, 0.96f);

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(trk.transform, false);
            RectTransform frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(0.05f, 1f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _hudFill = fill.GetComponent<Image>();
            _hudFill.color = new Color(0.22f, 0.80f, 0.46f, 1f);

            _hudPill.SetActive(false);
            _hudCanvas.SetActive(false);
        }
    }
}
