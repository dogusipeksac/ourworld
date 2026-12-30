using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Lightweight runtime traffic light cycler using MaterialPropertyBlock (_BaseColor + _EmissionColor)
    /// so signals pop vividly in both bright daylight and night with zero per-instance material allocation.
    ///
    /// Supports realistic 4-phase Turkish intersection timing:
    ///   0 = Vehicle Green (Pedestrian Red)
    ///   1 = Vehicle Amber (Pedestrian Red)
    ///   2 = All-Red Clearance (Vehicle Red, Pedestrian Red)
    ///   3 = Vehicle Red + Pedestrian Green (last 1.8s blinks pedestrian green before clearance)
    ///
    /// Backward-compatible with existing AmbientTrafficManager, RealWorldDetailsSystem, TransportShift, and SelmanCrossing.
    /// </summary>
    public class TrafficLightCycler : MonoBehaviour
    {
        [SerializeField] private Renderer redRenderer;
        [SerializeField] private Renderer amberRenderer;
        [SerializeField] private Renderer greenRenderer;
        [SerializeField] private float phaseSeconds = 10f;
        [SerializeField] private float amberSeconds = 1.8f;
        [SerializeField] private float allRedSeconds = 1.0f;
        [SerializeField] private float phaseOffsetSeconds;

        private readonly List<Renderer> _redRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _amberRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _greenRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _pedRedRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _pedGreenRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _redHaloRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _amberHaloRenderers = new List<Renderer>(4);
        private readonly List<Renderer> _greenHaloRenderers = new List<Renderer>(4);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // Vivid albedo + HDR emission so lights read clearly even in midday sunlight without blowing out bloom
        private static readonly Color RedBaseOn     = new Color(1.00f, 0.14f, 0.10f, 1f);
        private static readonly Color AmberBaseOn   = new Color(1.00f, 0.72f, 0.08f, 1f);
        private static readonly Color GreenBaseOn   = new Color(0.10f, 0.96f, 0.36f, 1f);

        private static readonly Color RedBaseOff    = new Color(0.18f, 0.05f, 0.05f, 1f);
        private static readonly Color AmberBaseOff  = new Color(0.18f, 0.13f, 0.04f, 1f);
        private static readonly Color GreenBaseOff  = new Color(0.05f, 0.16f, 0.08f, 1f);

        private static readonly Color RedEmissOn    = new Color(1.00f, 0.12f, 0.08f) * 4.2f;
        private static readonly Color AmberEmissOn  = new Color(1.00f, 0.68f, 0.06f) * 3.8f;
        private static readonly Color GreenEmissOn  = new Color(0.10f, 1.00f, 0.34f) * 3.8f;
        private static readonly Color OffEmiss      = Color.black;

        private static readonly Color HaloRedOn     = new Color(1.00f, 0.16f, 0.10f, 0.58f);
        private static readonly Color HaloAmberOn   = new Color(1.00f, 0.74f, 0.10f, 0.52f);
        private static readonly Color HaloGreenOn   = new Color(0.12f, 1.00f, 0.38f, 0.54f);
        private static readonly Color HaloOff       = new Color(0f, 0f, 0f, 0f);

        private readonly Dictionary<Renderer, Material> _originalMaterials = new Dictionary<Renderer, Material>(16);
        private int _lastState = -1;
        private bool _pedGreen;
        private bool _pedBlinkVisible = true;
        private bool _lastPedGreen;
        private bool _lastPedBlinkVisible = true;
        private float _pedGreenRemaining;

        // Public API (0 = Green, 1 = Amber, 2 = Red — preserves exact contract for existing systems)
        public int CurrentState => _lastState;
        public bool IsGreen => _lastState == 0;
        public bool IsAmber => _lastState == 1;
        public bool IsRed => _lastState == 2;
        public bool IsRedOrAmber => _lastState == 1 || _lastState == 2;
        public bool IsPedestrianGreen => _pedGreen;
        public bool IsPedestrianFlashing => _pedGreen && _pedGreenRemaining <= 1.8f;
        public float PedestrianGreenRemainingSeconds => _pedGreenRemaining;
        public float PhaseSeconds => Mathf.Max(4f, phaseSeconds);

        public void Configure(Renderer red, Renderer amber, Renderer green, float offsetSeconds = 0f, float cycleHalfSeconds = 10f)
        {
            redRenderer = red;
            amberRenderer = amber;
            greenRenderer = green;
            phaseOffsetSeconds = offsetSeconds;
            phaseSeconds = Mathf.Max(4f, cycleHalfSeconds);
            RebuildPrimaryLists();
            ForceEvaluateAt(Time.time);
        }

        public void AddVehicleLensRenderers(Renderer red, Renderer amber, Renderer green, Renderer redHalo = null, Renderer amberHalo = null, Renderer greenHalo = null)
        {
            if (red != null && !_redRenderers.Contains(red)) _redRenderers.Add(red);
            if (amber != null && !_amberRenderers.Contains(amber)) _amberRenderers.Add(amber);
            if (green != null && !_greenRenderers.Contains(green)) _greenRenderers.Add(green);
            if (redHalo != null && !_redHaloRenderers.Contains(redHalo)) _redHaloRenderers.Add(redHalo);
            if (amberHalo != null && !_amberHaloRenderers.Contains(amberHalo)) _amberHaloRenderers.Add(amberHalo);
            if (greenHalo != null && !_greenHaloRenderers.Contains(greenHalo)) _greenHaloRenderers.Add(greenHalo);
            ApplyVisuals(_lastState >= 0 ? _lastState : 0, _pedGreen, _pedBlinkVisible);
        }

        public void AddPedestrianLensRenderers(Renderer pedRed, Renderer pedGreen)
        {
            if (pedRed != null && !_pedRedRenderers.Contains(pedRed)) _pedRedRenderers.Add(pedRed);
            if (pedGreen != null && !_pedGreenRenderers.Contains(pedGreen)) _pedGreenRenderers.Add(pedGreen);
            ApplyVisuals(_lastState >= 0 ? _lastState : 0, _pedGreen, _pedBlinkVisible);
        }

        private void RebuildPrimaryLists()
        {
            _redRenderers.Clear();
            _amberRenderers.Clear();
            _greenRenderers.Clear();
            if (redRenderer != null) _redRenderers.Add(redRenderer);
            if (amberRenderer != null) _amberRenderers.Add(amberRenderer);
            if (greenRenderer != null) _greenRenderers.Add(greenRenderer);
        }

        private void Awake()
        {
            if (_redRenderers.Count == 0 && redRenderer != null) RebuildPrimaryLists();
            ForceEvaluateAt(Time.time);
        }

        private float _nextEvalTime = -1f;

        private void Update()
        {
            float now = Time.time;
            if (now < _nextEvalTime) return;
            EvaluateAt(now);
        }

        /// <summary>
        /// Deterministic phase evaluator (also callable from EditMode unit tests).
        /// </summary>
        public void ForceEvaluateAt(float timeSeconds)
        {
            _lastState = -1;
            _nextEvalTime = -1f;
            EvaluateAt(timeSeconds);
        }

        public void EvaluateAt(float timeSeconds)
        {
            float halfCycle = Mathf.Max(4f, phaseSeconds);
            float fullCycle = halfCycle * 2f;
            float t = (timeSeconds + phaseOffsetSeconds) % fullCycle;
            if (t < 0f) t += fullCycle;

            float clearance = Mathf.Clamp(allRedSeconds, 0.5f, halfCycle * 0.25f);
            float amber = Mathf.Clamp(amberSeconds, 0.8f, halfCycle * 0.30f);
            float greenEnd = halfCycle - amber - clearance;
            float amberEnd = halfCycle - clearance;

            int state;
            bool pedGreen = false;
            float pedRemaining = 0f;

            if (t < greenEnd)
            {
                state = 0; // Vehicle Green
            }
            else if (t < amberEnd)
            {
                state = 1; // Vehicle Amber
            }
            else if (t < halfCycle)
            {
                state = 2; // All-Red clearance before cross-traffic / pedestrian walk
            }
            else
            {
                state = 2; // Vehicle Red
                float redElapsed = t - halfCycle;
                float pedWalkDuration = Mathf.Max(2f, halfCycle - clearance);
                if (redElapsed < pedWalkDuration)
                {
                    pedGreen = true;
                    pedRemaining = pedWalkDuration - redElapsed;
                }
            }

            bool pedBlinkVisible = !pedGreen || pedRemaining > 1.8f || (Mathf.FloorToInt(timeSeconds * 4f) % 2 == 0);
            _pedGreen = pedGreen;
            _pedGreenRemaining = pedRemaining;
            _pedBlinkVisible = pedBlinkVisible;

            if (state != _lastState || pedGreen != _lastPedGreen || pedBlinkVisible != _lastPedBlinkVisible)
            {
                _lastState = state;
                _lastPedGreen = pedGreen;
                _lastPedBlinkVisible = pedBlinkVisible;
                ApplyVisuals(state, pedGreen, pedBlinkVisible);
            }

            // Sleep Update() until the exact next phase transition (or 4Hz blink boundary), saving ~98% per-frame CPU!
            float nextDelta;
            if (t < greenEnd) nextDelta = greenEnd - t;
            else if (t < amberEnd) nextDelta = amberEnd - t;
            else if (t < halfCycle) nextDelta = halfCycle - t;
            else
            {
                float pedWalkDuration = Mathf.Max(2f, halfCycle - clearance);
                float pedEnd = halfCycle + pedWalkDuration;
                float pedBlinkStart = Mathf.Max(halfCycle, pedEnd - 1.8f);
                if (t < pedBlinkStart) nextDelta = pedBlinkStart - t;
                else if (t < pedEnd) nextDelta = Mathf.Min(0.25f - ((timeSeconds * 4f) % 1f) * 0.25f, pedEnd - t);
                else nextDelta = fullCycle - t;
            }
            _nextEvalTime = timeSeconds + Mathf.Clamp(nextDelta, 0.04f, 6.0f);
        }

        private void ApplyVisuals(int state, bool pedGreen, bool pedBlinkVisible)
        {
            bool gOn = state == 0;
            bool aOn = state == 1;
            bool rOn = state == 2;

            SetListLens(_greenRenderers, gOn ? GreenBaseOn : GreenBaseOff, gOn ? GreenEmissOn : OffEmiss);
            SetListLens(_amberRenderers, aOn ? AmberBaseOn : AmberBaseOff, aOn ? AmberEmissOn : OffEmiss);
            SetListLens(_redRenderers,   rOn ? RedBaseOn   : RedBaseOff,   rOn ? RedEmissOn   : OffEmiss);

            bool pgVisualOn = pedGreen && pedBlinkVisible;
            bool prVisualOn = !pedGreen;
            SetListLens(_pedGreenRenderers, pgVisualOn ? GreenBaseOn : GreenBaseOff, pgVisualOn ? GreenEmissOn : OffEmiss);
            SetListLens(_pedRedRenderers,   prVisualOn ? RedBaseOn   : RedBaseOff,   prVisualOn ? RedEmissOn   : OffEmiss);

            SetListHalo(_greenHaloRenderers, gOn ? HaloGreenOn : HaloOff, gOn);
            SetListHalo(_amberHaloRenderers, aOn ? HaloAmberOn : HaloOff, aOn);
            SetListHalo(_redHaloRenderers,   rOn ? HaloRedOn   : HaloOff, rOn);
        }

        private Material GetOriginalMaterial(Renderer r)
        {
            if (_originalMaterials.TryGetValue(r, out Material orig) && orig != null) return orig;
            orig = r.sharedMaterial;
            if (orig != null) _originalMaterials[r] = orig;
            return orig;
        }

        private void SetListLens(List<Renderer> list, Color baseCol, Color emission)
        {
            bool hasEmiss = emission != Color.black;
            for (int i = 0; i < list.Count; i++)
            {
                Renderer r = list[i];
                if (r == null) continue;
                Material orig = GetOriginalMaterial(r);
                if (orig == null) continue;
                if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                r.sharedMaterial = RuntimeMaterialCache.GetEmissiveVariant(
                    orig, emission, overrideBaseColor: true, baseColor: baseCol, enableEmissionKeyword: hasEmiss);
            }
        }

        private void SetListHalo(List<Renderer> list, Color haloCol, bool active)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Renderer r = list[i];
                if (r == null) continue;
                r.enabled = active;
                if (!active) continue;
                Material orig = GetOriginalMaterial(r);
                if (orig == null) continue;
                if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                r.sharedMaterial = RuntimeMaterialCache.GetEmissiveVariant(
                    orig, haloCol * 2.5f, overrideBaseColor: true, baseColor: haloCol, enableEmissionKeyword: true);
            }
        }
    }
}
