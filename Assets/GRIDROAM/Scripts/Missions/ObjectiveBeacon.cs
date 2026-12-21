using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Missions
{
    /// <summary>
    /// Vivid 3D open-world mission beacon: pulsing ground ring, inner halo, floating spinning diamond,
    /// and a 22m translucent sky pillar that fades smoothly as the player approaches (< 14m -> 4.5m).
    /// Color-coded automatically by MissionStepType with zero colliders and ShadowCastingMode.Off.
    /// </summary>
    public class ObjectiveBeacon : MonoBehaviour
    {
        [SerializeField] private Transform floatingMarker;
        [SerializeField] private Transform groundRing;
        [SerializeField] private bool showWorldBeacon = true;
        [SerializeField] private float bobAmplitude = 0.38f;
        [SerializeField] private float bobSpeed = 2.8f;
        [SerializeField] private float spinSpeed = 82f;

        private Vector3 _baseFloatingLocalPos = new Vector3(0f, 2.35f, 0f);
        private float _targetDiameter = 5.5f;
        private bool _visible;

        private Transform _skyPillar;
        private Transform _innerHalo;
        private Renderer _floatingRenderer;
        private Renderer _ringRenderer;
        private Renderer _pillarRenderer;
        private Renderer _haloRenderer;

        private Material _solidAccentMat;
        private Material _ringMat;
        private Material _pillarMat;
        private Color _themeColor = new Color(0.98f, 0.76f, 0.24f, 1f); // Gold default
        private float _pulseClock;

        public bool IsVisibleInWorld => _visible && gameObject.activeInHierarchy;
        public Color CurrentThemeColor => _themeColor;

        public void ConfigureParts(Transform floating, Transform ring)
        {
            floatingMarker = floating;
            groundRing = ring;
            showWorldBeacon = true;
            if (floatingMarker != null)
            {
                _baseFloatingLocalPos = floatingMarker.localPosition;
                if (_baseFloatingLocalPos.y < 1.2f)
                {
                    _baseFloatingLocalPos = new Vector3(0f, 2.35f, 0f);
                    floatingMarker.localPosition = _baseFloatingLocalPos;
                }
            }
            EnsureEnhancedVisuals();
        }

        private void Awake()
        {
            // Force visible even if an older scene serialized showWorldBeacon = false.
            showWorldBeacon = true;
            if (floatingMarker != null)
            {
                _baseFloatingLocalPos = floatingMarker.localPosition;
                if (_baseFloatingLocalPos.y < 1.2f)
                {
                    _baseFloatingLocalPos = new Vector3(0f, 2.35f, 0f);
                    floatingMarker.localPosition = _baseFloatingLocalPos;
                }
            }
            EnsureEnhancedVisuals();
        }

        private void OnDestroy()
        {
            if (_solidAccentMat != null) Destroy(_solidAccentMat);
            if (_ringMat != null) Destroy(_ringMat);
            if (_pillarMat != null) Destroy(_pillarMat);
        }

        public void SetStepTheme(MissionStepType stepType)
        {
            Color c;
            switch (stepType)
            {
                case MissionStepType.TalkToNpc:
                case MissionStepType.InspectTarget:
                    c = new Color(0.20f, 0.86f, 0.76f, 1f); // Signature Turquoise
                    break;
                case MissionStepType.DefeatHostiles:
                case MissionStepType.EvadePolice:
                    c = new Color(0.96f, 0.27f, 0.32f, 1f); // Action Crimson
                    break;
                case MissionStepType.StealthReach:
                case MissionStepType.SwimAtPool:
                    c = new Color(0.68f, 0.42f, 1.00f, 1f); // Tactical Violet
                    break;
                default:
                    c = new Color(0.98f, 0.76f, 0.24f, 1f); // High-Contrast Gold
                    break;
            }

            _themeColor = c;
            ApplyThemeColors(1f);
        }

        public void SetTarget(Vector3 worldPos, float radius)
        {
            showWorldBeacon = true;
            EnsureEnhancedVisuals();

            transform.position = worldPos;
            _targetDiameter = Mathf.Clamp(radius * 1.65f, 3.2f, 14.0f);
            if (groundRing != null)
            {
                groundRing.localPosition = new Vector3(0f, 0.06f, 0f);
                groundRing.localScale = new Vector3(_targetDiameter, 0.07f, _targetDiameter);
            }
            if (_innerHalo != null)
            {
                float innerD = Mathf.Max(1.8f, _targetDiameter * 0.58f);
                _innerHalo.localPosition = new Vector3(0f, 0.08f, 0f);
                _innerHalo.localScale = new Vector3(innerD, 0.05f, innerD);
            }
            if (_skyPillar != null)
            {
                float pillarWidth = Mathf.Clamp(_targetDiameter * 0.26f, 0.85f, 2.25f);
                _skyPillar.localPosition = new Vector3(0f, 11.0f, 0f);
                _skyPillar.localScale = new Vector3(pillarWidth, 11.0f, pillarWidth);
            }

            SetVisible(true);
        }

        public void SetVisible(bool visible)
        {
            showWorldBeacon = true;
            _visible = visible;
            if (gameObject.activeSelf != _visible)
            {
                gameObject.SetActive(_visible);
            }
        }

        private void EnsureEnhancedVisuals()
        {
            if (_solidAccentMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Unlit");
                if (lit == null) lit = Shader.Find("Unlit/Color");
                if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");

                _solidAccentMat = CreateTranslucentBeaconMaterial(lit, new Color(_themeColor.r, _themeColor.g, _themeColor.b, 0.92f));
                _ringMat = CreateTranslucentBeaconMaterial(lit, new Color(_themeColor.r, _themeColor.g, _themeColor.b, 0.42f));
                _pillarMat = CreateTranslucentBeaconMaterial(lit, new Color(_themeColor.r, _themeColor.g, _themeColor.b, 0.20f));
            }

            if (groundRing == null)
            {
                Transform existingRing = transform.Find("Ring");
                if (existingRing != null) groundRing = existingRing;
            }
            if (floatingMarker == null)
            {
                Transform existingFloating = transform.Find("Diamond");
                if (existingFloating != null) floatingMarker = existingFloating;
            }

            if (groundRing == null)
            {
                GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ringGo.name = "Ring";
                ringGo.transform.SetParent(transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                ringGo.transform.localScale = new Vector3(4.5f, 0.07f, 4.5f);
                Collider col = ringGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                groundRing = ringGo.transform;
            }

            if (floatingMarker == null)
            {
                GameObject diamondGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                diamondGo.name = "Diamond";
                diamondGo.transform.SetParent(transform, false);
                diamondGo.transform.localPosition = _baseFloatingLocalPos;
                diamondGo.transform.localRotation = Quaternion.Euler(45f, 35f, 45f);
                diamondGo.transform.localScale = new Vector3(0.62f, 0.62f, 0.62f);
                Collider col = diamondGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                floatingMarker = diamondGo.transform;
            }

            if (_innerHalo == null)
            {
                Transform existing = transform.Find("InnerHaloRing");
                if (existing != null)
                {
                    _innerHalo = existing;
                }
                else
                {
                    GameObject haloGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    haloGo.name = "InnerHaloRing";
                    haloGo.transform.SetParent(transform, false);
                    haloGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    haloGo.transform.localScale = new Vector3(2.4f, 0.05f, 2.4f);
                    Collider col = haloGo.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    _innerHalo = haloGo.transform;
                }
            }

            if (_skyPillar == null)
            {
                Transform existing = transform.Find("BeaconSkyPillar");
                if (existing != null)
                {
                    _skyPillar = existing;
                }
                else
                {
                    GameObject pillarGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pillarGo.name = "BeaconSkyPillar";
                    pillarGo.transform.SetParent(transform, false);
                    pillarGo.transform.localPosition = new Vector3(0f, 11.0f, 0f);
                    pillarGo.transform.localScale = new Vector3(1.15f, 11.0f, 1.15f);
                    Collider col = pillarGo.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    _skyPillar = pillarGo.transform;
                }
            }

            _ringRenderer = ConfigureBeaconRenderer(groundRing, _ringMat);
            _floatingRenderer = ConfigureBeaconRenderer(floatingMarker, _solidAccentMat);
            _haloRenderer = ConfigureBeaconRenderer(_innerHalo, _solidAccentMat);
            _pillarRenderer = ConfigureBeaconRenderer(_skyPillar, _pillarMat);
            ApplyThemeColors(1f);
        }

        private static Material CreateTranslucentBeaconMaterial(Shader shader, Color color)
        {
            Material mat = new Material(shader);
            mat.hideFlags = HideFlags.DontSave;
            // Configure URP Transparent surface so sky beam & ground rings blend cleanly without harsh opaque blocks.
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            SetMaterialColor(mat, color);
            return mat;
        }

        private static Renderer ConfigureBeaconRenderer(Transform part, Material mat)
        {
            if (part == null) return null;
            Renderer r = part.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return r;
        }

        private static void SetMaterialColor(Material mat, Color c)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(c.r * 1.35f, c.g * 1.35f, c.b * 1.35f, 1f));
            }
        }

        private void ApplyThemeColors(float pillarDistanceFade)
        {
            Color bright = Color.Lerp(_themeColor, Color.white, 0.22f);
            SetMaterialColor(_solidAccentMat, new Color(bright.r, bright.g, bright.b, 0.88f));
            SetMaterialColor(_ringMat, new Color(_themeColor.r, _themeColor.g, _themeColor.b, 0.34f));
            SetMaterialColor(_pillarMat, new Color(_themeColor.r, _themeColor.g, _themeColor.b, 0.19f * pillarDistanceFade));
        }

        private void Update()
        {
            if (!_visible)
            {
                return;
            }

            float dt = Time.deltaTime;
            _pulseClock += dt * bobSpeed;

            if (floatingMarker != null)
            {
                float bob = Mathf.Sin(_pulseClock) * bobAmplitude;
                floatingMarker.localPosition = _baseFloatingLocalPos + Vector3.up * bob;
                floatingMarker.Rotate(Vector3.up, spinSpeed * dt, Space.World);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(_pulseClock * 1.35f);
            if (groundRing != null)
            {
                float ringD = _targetDiameter * Mathf.Lerp(0.95f, 1.07f, pulse);
                groundRing.localScale = new Vector3(ringD, 0.07f, ringD);
            }
            if (_innerHalo != null)
            {
                float innerD = Mathf.Max(1.6f, _targetDiameter * Mathf.Lerp(0.42f, 0.72f, pulse));
                _innerHalo.localScale = new Vector3(innerD, 0.05f, innerD);
            }

            // Smoothly fade the vertical sky pillar when the player arrives close so it never blocks camera framing.
            float pillarFade = 1f;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null)
            {
                Vector3 d = pm.ActiveWorldPosition - transform.position;
                d.y = 0f;
                float horizDist = d.magnitude;
                pillarFade = Mathf.Clamp01((horizDist - 4.5f) / 10.5f);
            }

            if (_pillarRenderer != null)
            {
                bool showPillar = pillarFade > 0.02f;
                if (_pillarRenderer.enabled != showPillar) _pillarRenderer.enabled = showPillar;
            }
            ApplyThemeColors(pillarFade);
        }
    }
}
