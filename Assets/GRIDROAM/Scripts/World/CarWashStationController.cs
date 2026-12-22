using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Phase 3B: Aydos High-Pressure Car Wash Station on the Lake Boulevard approach (-124, 0, 11.8):
    /// - Features our custom Blender OW_CarWashGantry with 3 animated spinning foam brush rollers!
    /// - Interactive both IN-CAR (drive under the arch and tap Wash) and ON-FOOT!
    /// - Runs a joyful 4.2s 3-stage animated Foam -> Spinning Brushes & Water Jets -> Wax Polish sequence,
    ///   restoring vehicle gloss, chassis health, and awarding neighborhood style reputation.
    /// </summary>
    public sealed class CarWashStationController : MonoBehaviour
    {
        public static CarWashStationController Instance { get; private set; }
        public static readonly Vector3 StationWorldPos = new Vector3(124.0f, 0.0f, -14.5f);
        public const int WashCostTl = 40;

        private Transform _brushL;
        private Transform _brushR;
        private Transform _brushTop;
        private Vector3 _brushLBasePos;
        private Vector3 _brushRBasePos;
        private Vector3 _brushTopBasePos;
        private float _currentSpinSpeed = 32f;
        private float _brushEngageBlend;

        private bool _isWashing;
        private float _washTimer;
        private float _fxTimer;
        private SedanVehicleController _targetCar;

        public bool IsWashing => _isWashing;

        private static bool IsEn =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_CarWashStation");
            go.AddComponent<CarWashStationController>();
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
            BuildCarWashStation();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
        }

        private readonly System.Collections.Generic.List<Material> _runtimeMats =
            new System.Collections.Generic.List<Material>(16);

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeMats.Count; i++)
            {
                if (_runtimeMats[i] != null) Destroy(_runtimeMats[i]);
            }
            _runtimeMats.Clear();
            if (Instance == this) Instance = null;
        }

        public void StartWash(PlayerModeController player)
        {
            if (_isWashing || player == null) return;

            SedanVehicleController candidate = player.IsDriving && player.CurrentVehicle != null
                ? player.CurrentVehicle
                : player.PlayerSedan;
            if (candidate == null)
            {
                player.RaiseStatusMessage(IsEn
                    ? "Bring your car into the wash bay first!"
                    : "Önce aracını yıkama peronuna getir!");
                return;
            }

            Vector3 carDelta = candidate.transform.position - StationWorldPos;
            carDelta.y = 0f;
            if (carDelta.sqrMagnitude > 11.5f * 11.5f)
            {
                player.RaiseStatusMessage(IsEn
                    ? "Drive your car into the wash bay first (too far away)!"
                    : "Aracını önce yıkama peronuna getir (araç çok uzakta)!");
                return;
            }

            if (SaveManager.Instance != null && !SaveManager.Instance.TrySpend(WashCostTl))
            {
                player.RaiseStatusMessage(IsEn
                    ? $"Need {WashCostTl} ₺ for Foam & Wax Car Wash."
                    : $"Köpüklü Oto Yıkama için {WashCostTl} ₺ gerekiyor.");
                return;
            }

            _targetCar = candidate;

            _isWashing = true;
            HoldCar();
            _washTimer = 0f;
            _fxTimer = 0f;

            GameFeelAudio.PlayUiClick();
            player.RaiseStatusMessage(IsEn
                ? "Çamtepe Car Wash started! Active Foam & High-Pressure Brushes..."
                : "Çamtepe Oto Yıkama başladı! Köpük, Dönen Fırçalar & Tazyikli Su...");
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Smooth motor inertia spin-up/spin-down & gentle brush hug/roof-descent articulation
            float targetSpin = _isWashing ? 420f : 32f;
            _currentSpinSpeed = Mathf.Lerp(_currentSpinSpeed, targetSpin, 1f - Mathf.Exp(-3.2f * dt));
            float targetEngage = (_isWashing && _washTimer >= 1.4f && _washTimer <= WashSeconds - 1.5f) ? 1f : 0f;
            _brushEngageBlend = Mathf.Lerp(_brushEngageBlend, targetEngage, 1f - Mathf.Exp(-3.8f * dt));

            float sweep = Mathf.Sin(Time.time * 4.5f) * 0.015f * _brushEngageBlend;
            if (_brushL != null)
            {
                _brushL.Rotate(0f, _currentSpinSpeed * dt, 0f, Space.Self);
                _brushL.localPosition = _brushLBasePos + new Vector3(0.06f * _brushEngageBlend + sweep, 0f, 0f);
            }
            if (_brushR != null)
            {
                _brushR.Rotate(0f, -_currentSpinSpeed * dt, 0f, Space.Self);
                _brushR.localPosition = _brushRBasePos + new Vector3(-0.06f * _brushEngageBlend - sweep, 0f, 0f);
            }
            if (_brushTop != null)
            {
                _brushTop.Rotate(_currentSpinSpeed * 0.85f * dt, 0f, 0f, Space.Self);
                _brushTop.localPosition = _brushTopBasePos + new Vector3(0f, -0.52f * _brushEngageBlend + sweep * 0.6f, 0f);
            }

            if (!_isWashing) return;

            _washTimer += dt;
            _fxTimer -= dt;

            if (_fxTimer <= 0f)
            {
                _fxTimer = 0.22f;
                Vector3 center = StationWorldPos + new Vector3(0f, 1.5f, 0f);
                Color fxCol = _washTimer < 5f
                    ? new Color(0.95f, 0.98f, 1.0f) // Thick white foam clouds
                    : (_washTimer < 11f ? new Color(0.28f, 0.86f, 0.98f) // High-pressure water jets
                                         : new Color(0.98f, 0.86f, 0.36f)); // Golden wax shine
                GameFeelAudio.SpawnBurst(center + new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(-0.2f, 0.5f), Random.Range(-0.8f, 0.8f)),
                    fxCol, count: 10, spread: 0.95f);
            }

            if (!Convey(dt))
            {
                _isWashing = false; ReleaseCar();
                PlayerModeController.Instance?.RaiseStatusMessage(IsEn ? "The wash stopped: the car left the conveyor." : "Yıkama durdu: araç banttan ayrıldı.");
                _targetCar = null;
                return;
            }

            if (_washTimer >= WashSeconds)
            {
                _isWashing = false;
                ReleaseCar();
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.Data.totalCarWashes++;
                    SaveManager.Instance.Save();
                }
                NeighborhoodReputation.AddReputation(8, IsEn ? "Sparkling Car Wash" : "Oto Yıkama Bakımı");
                GameFeelAudio.PlayCoinChime();
                GameFeelAudio.SpawnBurst(StationWorldPos + Vector3.up * 1.8f, new Color(0.32f, 0.95f, 0.88f), count: 24, spread: 1.2f);

                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(IsEn
                        ? "Car wash complete: rinsed and dried."
                        : "Oto yıkama tamam: araç durulandı ve kurutuldu.");
                }
            }
        }

        private const float WashSeconds = 14f;
        /// <summary>Position of the car along the tunnel, -1 = entering, 1 = out.</summary>
        public float Progress => Mathf.Clamp01(_washTimer / WashSeconds) * 2f - 1f;
        private Rigidbody _held; private Vector3 _from; private Quaternion _fromRot; private bool _wasKinematic;
        private ParticleSystem _foamJet, _waterJet, _airJet;
        private AudioSource _hum;

        private void HoldCar()
        {
            _held = _targetCar.GetComponent<Rigidbody>();
            _from = _targetCar.transform.position; _fromRot = _targetCar.transform.rotation;
            if (_held == null) return;
            _held.linearVelocity = _held.angularVelocity = Vector3.zero; _wasKinematic = _held.isKinematic; _held.isKinematic = true; _held.interpolation = RigidbodyInterpolation.None; // otherwise physics writes the old pose back while the belt moves the car
        }

        private void ReleaseCar()
        {
            if (_held != null) { _held.isKinematic = _wasKinematic; _held.interpolation = RigidbodyInterpolation.Interpolate; _held = null; }
            foreach (ParticleSystem p in new[] { _foamJet, _waterJet, _airJet }) SimSpray.Rate(p, 0f);
            if (_hum != null) _hum.Stop();
        }

        /// <summary>The belt pulls the car through the gantry: pre-wash and foam at the front, brushes under the beam, rinse, then air.
        /// Each strip of the body is cleaned only while it is under that station.</summary>
        private bool Convey(float dt)
        {
            if (_targetCar == null) return false;
            Transform car = _targetCar.transform;
            float yaw = Vector3.Dot(_fromRot * Vector3.forward, Vector3.forward) >= 0f ? 0f : 180f, sign = yaw == 0f ? 1f : -1f;
            float along = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_washTimer - 1.4f) / (WashSeconds - 2.4f)));
            Vector3 lane = new Vector3(StationWorldPos.x, _from.y, StationWorldPos.z + sign * Mathf.Lerp(-3.6f, 3.6f, along));
            float settle = Mathf.SmoothStep(0f, 1f, _washTimer / 1.4f);
            car.SetPositionAndRotation(Vector3.Lerp(_from, lane, settle), Quaternion.Slerp(_fromRot, Quaternion.Euler(0f, yaw, 0f), settle));
            if (_foamJet == null)
            {
                _foamJet = SimSpray.Create("TunnelFoam", transform, new Color(1f, 1f, 1f, .85f), 4f, .12f, 40f, .8f, .6f); _waterJet = SimSpray.Create("TunnelWater", transform, new Color(.85f, .94f, 1f, .5f), 8f, .05f, 30f, .5f, .5f); _airJet = SimSpray.Create("TunnelAir", transform, new Color(.95f, .98f, 1f, .2f), 10f, .05f, 24f, .35f, .1f);
                _hum = SimAudio.Source(SimKit.Group("TunnelHum", transform).gameObject, true, .9f); _hum.clip = SimAudio.Noise("TunnelHum", .5f, 74f); _hum.volume = .4f; _hum.transform.position = StationWorldPos;
            }
            if (!_hum.isPlaying) _hum.Play();
            Vector3 gate = StationWorldPos + Vector3.up * 2.7f;
            void Jet(ParticleSystem p, float z, float rate) { p.transform.SetPositionAndRotation(gate + new Vector3(Mathf.Sin(Time.time * 9f) * 1.1f, 0f, sign * z), Quaternion.Euler(90f, 0f, 0f)); SimSpray.Rate(p, settle >= 1f ? rate : 0f); }
            Jet(_foamJet, -1f, 160f); Jet(_waterJet, .8f, 260f); Jet(_airJet, 1.6f, 90f);
            if (settle < 1f) return true;
            OurWorld.Automotive.VehicleSurface surface = OurWorld.Automotive.VehicleSurface.For(_targetCar);
            if (surface == null) return true;
            OurWorld.Automotive.DirtMask m = surface.Mask;
            for (int i = 0; i < OurWorld.Automotive.DirtMask.Cells; i++)
            {
                float z = sign * (car.TransformPoint(m.CellPosition(i)).z - StationWorldPos.z);
                if (z > -1.3f && z < -.6f) m.AddFoam(i, dt * 3.5f);
                else if (z >= -.6f && z < .5f) m.Scrub(i, dt * 1.9f);
                else if (z >= .5f && z < 1.25f) m.Rinse(i, dt * 2.6f);
                else if (z >= 1.25f && z < 2.1f) { m.Foam[i] = 0f; m.Dry(i, dt * 2.4f); }
            }
            for (int w = 0; w < 4; w++) { float z = sign * (car.TransformPoint(new Vector3(0f, .3f, w < 2 ? 1.38f : -1.32f)).z - StationWorldPos.z); if (Mathf.Abs(z) < 1f) m.Wheels[w] = Mathf.Max(0f, m.Wheels[w] - dt * .8f); }
            m.Dirty = true;
            _targetCar.SetDirtiness(m.Dirtiness);
            return true;
        }

        private void BuildCarWashStation()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material padMat = MakeMat(lit, "MAT_WashPad", new Color(0.38f, 0.42f, 0.46f), 0.38f);
            Material grateMat = MakeMat(lit, "MAT_WashGrate", new Color(0.16f, 0.22f, 0.26f), 0.45f);
            Material tealMat = MakeMat(lit, "MAT_WashTeal", new Color(0.10f, 0.66f, 0.64f), 0.30f);

            Transform root = new GameObject("Aydos_CarWashStation").transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(StationWorldPos, Quaternion.Euler(0f, 180f, 0f));

            // Concrete driveway apron connecting smoothly to Lake Boulevard (z = 0)!
            CreateBox("WashApron", root, new Vector3(0f, 0.025f, -2.6f), new Vector3(7.6f, 0.05f, 12.6f), padMat, collider: false);
            CreateBox("DrainGrate", root, new Vector3(0f, 0.055f, 0f), new Vector3(3.4f, 0.01f, 5.2f), grateMat, collider: false);

            // Real Blender OW_CarWashGantry with 3 animated spinning brush rollers!
            GameObject gantry = OurWorldModelLibrary.InstantiateModel("OW_CarWashGantry", root, Vector3.zero, Quaternion.identity);
            if (gantry != null)
            {
                // Solid twin gantry side pillars + overhead beam (leaves center drive-through tunnel clear for vehicles!)
                WorldPhysicsSolidifier.EnsureBoxCollider(gantry, new Vector3(-2.18f, 1.65f, 0f), new Vector3(0.46f, 3.30f, 1.55f));
                WorldPhysicsSolidifier.EnsureBoxCollider(gantry, new Vector3( 2.18f, 1.65f, 0f), new Vector3(0.46f, 3.30f, 1.55f));
                WorldPhysicsSolidifier.EnsureBoxCollider(gantry, new Vector3( 0.00f, 3.30f, 0f), new Vector3(4.80f, 0.52f, 1.55f));
                _brushL = OurWorldModelLibrary.FindPart(gantry.transform, "BrushRollerL");
                _brushR = OurWorldModelLibrary.FindPart(gantry.transform, "BrushRollerR");
                _brushTop = OurWorldModelLibrary.FindPart(gantry.transform, "TopBrushRoller");
                if (_brushL != null) _brushLBasePos = _brushL.localPosition;
                if (_brushR != null) _brushRBasePos = _brushR.localPosition;
                if (_brushTop != null) _brushTopBasePos = _brushTop.localPosition;
            }

            // Overhead readable sign facing South toward Selman/Lake Boulevard!
            GameObject signObj = new GameObject("CarWashSignText");
            signObj.transform.SetParent(root, false);
            signObj.transform.localPosition = new Vector3(0f, 3.68f, -0.86f);
            TextMesh tm = signObj.AddComponent<TextMesh>();
            tm.text = "AYDOS OTO YIKAMA · 40 ₺";
            tm.characterSize = 0.068f;
            tm.fontSize = 44;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.05f, 0.14f, 0.20f);

            // Side pay kiosk & interactable trigger (works BOTH driving inside bay & walking up!)
            CreateBox("PayKiosk", root, new Vector3(-3.3f, 0.72f, -3.2f), new Vector3(0.55f, 1.44f, 0.55f), tealMat, collider: true);

            InteractableTrigger trig = root.gameObject.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.CarWashStation, "aydos_car_wash_station", "ui.btn.talk", 5.6f);
            trig.SetCustomPrompt(IsEn ? $"High-Pressure Car Wash ({WashCostTl} ₺)" : $"Tazyikli Oto Yıkama ({WashCostTl} ₺)");

            // Bright crisp night bay light
            GameObject lampObj = new GameObject("CarWashNightLamp");
            lampObj.transform.SetParent(root, false);
            lampObj.transform.localPosition = new Vector3(0f, 3.25f, -0.4f);
            Light pl = lampObj.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(0.76f, 0.96f, 1.0f);
            pl.range = 28f;
            pl.intensity = 30f;
            pl.shadows = LightShadows.None;
            pl.enabled = false;
            NightLight nl = lampObj.AddComponent<NightLight>();
            nl.Configure(pl, null, Color.black);
            if (NeighborhoodNightLighting.Instance != null)
            {
                NeighborhoodNightLighting.Instance.RegisterDynamicOutdoorLight(nl);
            }
            WorldPlacementValidator.AuditBuilt("CarWashStation", root);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collider) Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private Material MakeMat(Shader sh, string name, Color c, float smooth)
        {
            Material m = new Material(sh) { name = name };
            _runtimeMats.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
