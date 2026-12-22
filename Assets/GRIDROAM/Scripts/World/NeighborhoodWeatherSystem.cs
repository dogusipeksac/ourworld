using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public enum NeighborhoodWeatherState
    {
        Clear = 0,
        BreezyOvercast = 1,
        SummerShower = 2
    }

    /// <summary>
    /// Mobile-friendly dynamic Istanbul weather cycle:
    /// - Mostly bright sunny sky (75%), occasional breezy overcast (15%), brief refreshing
    ///   Istanbul summer rain shower (10%) with a lightweight 140-particle camera-orbiting rain emitter.
    /// - Soft rain audio ONLY plays while a summer shower is actually active (completely silent otherwise!).
    /// </summary>
    public sealed class NeighborhoodWeatherSystem : MonoBehaviour
    {
        public static NeighborhoodWeatherSystem Instance { get; private set; }

        public NeighborhoodWeatherState CurrentWeather { get; private set; } = NeighborhoodWeatherState.Clear;
        public float Wetness01 { get; private set; }
        public float LightningFlash01 { get; private set; }

        private ParticleSystem _rainPs;
        private ParticleSystem.EmissionModule _rainEmission;
        private Material _rainMat;
        private AudioSource _rainAudioSource;
        private AudioClip _rainClip;
        private Camera _cachedMainCam;
        private float _stateTimer = 210f; // Start with 3.5 minutes of calm, quiet sunny weather
        private float _lightningCooldown = 14f;
        private float _secondFlashTimer;
        private bool _secondFlashPending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<NeighborhoodWeatherSystem>() != null) return;
            GameObject go = new GameObject("Hamidiye_WeatherAndAmbience");
            go.AddComponent<NeighborhoodWeatherSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            BuildRainEmitter();
            BuildRainAudio();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_rainMat != null) Destroy(_rainMat);
            if (_rainClip != null) Destroy(_rainClip);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool raining = CurrentWeather == NeighborhoodWeatherState.SummerShower;
            bool sheltered = IsPlayerIndoors();

            // Smooth physical road/surface wetness buildup & sunlight evaporation
            bool isNight = DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight;
            if (raining)
            {
                Wetness01 = Mathf.Min(1f, Wetness01 + dt * 0.058f);
            }
            else
            {
                float dryRate = CurrentWeather == NeighborhoodWeatherState.BreezyOvercast
                    ? 0.014f
                    : (isNight ? 0.012f : 0.028f);
                Wetness01 = Mathf.Max(0f, Wetness01 - dt * dryRate);
            }

            // Atmospheric summer sheet lightning + realistic speed-of-sound thunder delay
            if (LightningFlash01 > 0f)
            {
                LightningFlash01 = Mathf.MoveTowards(LightningFlash01, 0f, dt * 6.8f);
            }
            if (_secondFlashPending)
            {
                _secondFlashTimer -= dt;
                if (_secondFlashTimer <= 0f)
                {
                    _secondFlashPending = false;
                    LightningFlash01 = Mathf.Max(LightningFlash01, 0.72f);
                }
            }
            if (raining)
            {
                _lightningCooldown -= dt;
                if (_lightningCooldown <= 0f)
                {
                    _lightningCooldown = Random.Range(16f, 29f);
                    LightningFlash01 = Random.Range(0.75f, 1.0f);
                    _secondFlashPending = true;
                    _secondFlashTimer = Random.Range(0.11f, 0.19f);
                    float distDelay = Random.Range(1.15f, 2.75f);
                    IslandLivingSoundscape.PlayThunderAfterDelay(distDelay, Mathf.InverseLerp(3.0f, 0.9f, distDelay));
                }
            }
            else
            {
                _lightningCooldown = Mathf.Min(_lightningCooldown, 9f);
                _secondFlashPending = false;
            }

            if (_cachedMainCam == null) _cachedMainCam = Camera.main;
            Camera cam = _cachedMainCam;
            if (cam != null && _rainPs != null)
            {
                Vector3 target = cam.transform.position + cam.transform.forward * 7f + Vector3.up * 11f;
                _rainPs.transform.position = target;

                // Slant rain streaks slightly along live Istanbul wind gusts
                Vector3 wDir = IslandLivingSoundscape.WindDirection;
                float slant = 8f + IslandLivingSoundscape.WindStrength01 * 11f;
                _rainPs.transform.rotation = Quaternion.Euler(90f + wDir.z * slant, 0f, -wDir.x * slant);

                // Stop rain particles whenever player is inside a house or enclosed floors 0..3 of Atlas AVM!
                float desiredRate = (raining && !sheltered) ? 95f : 0f;
                if (!Mathf.Approximately(_rainEmission.rateOverTime.constant, desiredRate))
                {
                    _rainEmission.rateOverTime = desiredRate;
                    if (desiredRate > 0f && !_rainPs.isPlaying) _rainPs.Play();
                    else if (desiredRate <= 0f && sheltered && _rainPs.particleCount > 0) _rainPs.Clear();
                }
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                AdvanceWeatherState();
            }

            if (_rainAudioSource != null)
            {
                // Muffle rain gently when indoors so roof ambience feels cozy instead of loud outdoor downpour
                float targetRainVol = raining ? (sheltered ? 0.032f : 0.11f) : 0f;
                _rainAudioSource.volume = Mathf.MoveTowards(_rainAudioSource.volume, targetRainVol, dt * 0.08f);
                if (raining && !_rainAudioSource.isPlaying)
                {
                    _rainAudioSource.Play();
                }
                else if (!raining && _rainAudioSource.isPlaying && _rainAudioSource.volume <= 0.001f)
                {
                    _rainAudioSource.Stop();
                }
            }
        }

        private static readonly RaycastHit[] OverheadRoofHits = new RaycastHit[8];

        public static bool IsPositionSheltered(Vector3 p)
        {
            if (InteriorZone.IsPlayerInsideAny) return true;
            // Hamidiye Atlas AVM enclosed levels 0..3 (Y < 17.8m; open-air 4th floor Rooftop Terrace stays outdoors!)
            if (p.x >= -133.6f && p.x <= -98.4f && p.z >= -50.6f && p.z <= -17.4f && p.y < 17.8f) return true;
            // Hamidiye Oto Galeri covered showroom canopy (center -115, 71, local Z: -5.6..+8.6)
            if (p.x >= -127.8f && p.x <= -102.2f && p.z >= 65.4f && p.z <= 79.6f && p.y < 5.0f) return true;
            // Kuzeyyaka Auto Service & Car Wash covered bays (X: 109..135, Z: 25.5..40.5)
            if (p.x >= 109.0f && p.x <= 135.2f && p.z >= 25.4f && p.z <= 40.5f && p.y < 5.8f) return true;
            // Inside the IETT bus cabin
            if (IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus) return true;

            // Universal overhead solid roof check (Prison cell block, pit garages, bus shelters, grandstands, houses & shops!)
            int hits = Physics.RaycastNonAlloc(
                p + Vector3.up * 1.45f,
                Vector3.up,
                OverheadRoofHits,
                16.0f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider c = OverheadRoofHits[i].collider;
                if (c == null) continue;
                if (c.GetComponentInParent<PlayerFootController>() != null) continue;
                if (c.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                return true;
            }
            return false;
        }

        private static bool IsPlayerIndoors()
        {
            if (InteriorZone.IsPlayerInsideAny) return true;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return false;
            return IsPositionSheltered(mode.ActiveWorldPosition);
        }

        private void AdvanceWeatherState()
        {
            float roll = Random.value;
            NeighborhoodWeatherState next;
            if (CurrentWeather == NeighborhoodWeatherState.SummerShower)
            {
                next = NeighborhoodWeatherState.Clear;
                _stateTimer = Random.Range(200f, 300f);
            }
            else if (roll < 0.74f)
            {
                next = NeighborhoodWeatherState.Clear;
                _stateTimer = Random.Range(180f, 260f);
            }
            else if (roll < 0.90f)
            {
                next = NeighborhoodWeatherState.BreezyOvercast;
                _stateTimer = Random.Range(70f, 110f);
            }
            else
            {
                next = NeighborhoodWeatherState.SummerShower;
                _stateTimer = Random.Range(45f, 70f);
            }

            SetWeather(next);
        }

        public void SetWeather(NeighborhoodWeatherState state)
        {
            CurrentWeather = state;
            bool raining = state == NeighborhoodWeatherState.SummerShower;

            if (_rainPs != null)
            {
                bool sheltered = IsPlayerIndoors();
                _rainEmission.rateOverTime = (raining && !sheltered) ? 95f : 0f;
                if (raining && !sheltered && !_rainPs.isPlaying) _rainPs.Play();
                else if (sheltered && _rainPs.particleCount > 0) _rainPs.Clear();
            }

            if (raining && PlayerModeController.Instance != null)
            {
                bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
                PlayerModeController.Instance.RaiseStatusMessage(
                    isEn ? "A refreshing Kuzeyyaka Island summer shower begins..." : "Çınarlı'ye serin bir Kuzeyyaka Adası yaz yağmuru başladı...");
            }
        }

        private void BuildRainEmitter()
        {
            GameObject rainObj = new GameObject("RainEmitter");
            rainObj.transform.SetParent(transform, false);
            _rainPs = rainObj.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = _rainPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 140;
            main.startLifetime = 0.85f;
            main.startSpeed = 14.5f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.76f, 0.86f, 0.96f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            _rainEmission = _rainPs.emission;
            _rainEmission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = _rainPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 0.5f, 18f);
            rainObj.transform.rotation = Quaternion.Euler(96f, 0f, 0f);

            ParticleSystemRenderer pr = _rainPs.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 6.5f;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                _rainMat = new Material(sh);
                if (_rainMat.HasProperty("_BaseColor")) _rainMat.SetColor("_BaseColor", new Color(0.78f, 0.88f, 0.98f, 0.48f));
                pr.sharedMaterial = _rainMat;
            }
        }

        private void BuildRainAudio()
        {
            _rainClip = SynthesizeRainClip(22050, 2.5f);
            _rainAudioSource = gameObject.AddComponent<AudioSource>();
            _rainAudioSource.loop = true;
            _rainAudioSource.spatialBlend = 0f;
            _rainAudioSource.playOnAwake = false;
            _rainAudioSource.clip = _rainClip;
            _rainAudioSource.volume = 0f;
        }

        private static AudioClip SynthesizeRainClip(int sr, float sec)
        {
            int n = Mathf.RoundToInt(sr * sec);
            float[] data = new float[n];
            System.Random rng = new System.Random(5521);
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += 0.14f * (white - lp1);
                lp2 += 0.08f * (lp1 - lp2);
                data[i] = Mathf.Clamp(lp2 * 0.42f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("Hamidiye_SummerRain", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
