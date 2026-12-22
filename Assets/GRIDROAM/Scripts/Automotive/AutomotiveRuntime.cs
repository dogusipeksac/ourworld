using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Automotive
{
    /// <summary>Keeps the player's car and its record in step: wear, heat, faults, dirt, parts deliveries and saving.</summary>
    public sealed class AutomotiveRuntime : MonoBehaviour
    {
        public static AutomotiveRuntime Instance { get; private set; }

        /// <summary>Celsius.</summary>
        public float EngineTemp { get; private set; } = 40f;
        public float BrakeTemp { get; private set; } = 30f;
        public bool Overheating => EngineTemp > 112f;
        public VehicleSurface Surface { get; private set; }

        private SedanVehicleController _car;
        private string _maskOf;
        private float _tick, _slow, _surfaceTick, _crank;
        private int _faults, _shifts;
        private bool _heatWarned, _brakeWarned;
        private GameObject _glass;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            var go = new GameObject("OurWorld_AutomotiveRuntime");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AutomotiveRuntime>();
        }

        private void OnEnable()
        {
            if (Instance == null) Instance = this;
            if (SaveManager.Instance != null) { SaveManager.Instance.OnBeforeSave += Store; SaveManager.Instance.OnSaveLoaded += Loaded; }
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnEnteredVehicle += Entered;
        }

        private void OnDisable()
        {
            if (SaveManager.Instance != null) { SaveManager.Instance.OnBeforeSave -= Store; SaveManager.Instance.OnSaveLoaded -= Loaded; }
            if (PlayerModeController.Instance != null) PlayerModeController.Instance.OnEnteredVehicle -= Entered;
            if (_car != null) _car.OnDriveSample -= Drive;
            if (Instance == this) Instance = null;
        }

        private void Store(SaveData d)
        {
            if (Surface == null || _maskOf == null) return;
            VehicleRecord r = VehicleGarage.Find(d, _maskOf);
            if (r != null) r.dirt = Surface.Mask.Encode();
        }

        private void Loaded(SaveData d) { _maskOf = null; if (_car != null) _car.ApplyTuningFromSave(d); }

        private void Bind()
        {
            SedanVehicleController car = VehicleGarage.Car;
            if (car == _car || car == null) return;
            if (_car != null) _car.OnDriveSample -= Drive;
            _car = car; _shifts = car.ShiftCount;
            _car.OnDriveSample += Drive;
            Surface = VehicleSurface.For(_car);
            _maskOf = null;
        }

        private void Update()
        {
            SaveData d = VehicleGarage.Live;
            Bind();
            if (d == null || _car == null) return;
            float dt = Time.deltaTime;
            VehicleRecord r = VehicleGarage.Active;
            if (_maskOf != r.id)
            {
                if (_maskOf != null) { VehicleRecord old = VehicleGarage.Find(d, _maskOf); if (old != null) old.dirt = Surface.Mask.Encode(); }
                _maskOf = r.id;
                Surface.Mask.Decode(r.dirt); Surface.Refresh();
                _faults = r.faults.Count;
                _car.ApplyTuningFromSave(d);
                VehicleLookApplier.Apply(_car, r);
            }
            Heat(dt);
            _tick -= dt;
            if (_tick <= 0f) { _tick = .5f; Condition(d, r); }
            _surfaceTick -= dt;
            if (_surfaceTick <= 0f)
            {
                _surfaceTick = .5f;
                var w = NeighborhoodWeatherSystem.Instance;
                bool rain = w != null && w.CurrentWeather == NeighborhoodWeatherState.SummerShower && !NeighborhoodWeatherSystem.IsPositionSheltered(_car.transform.position);
                if (rain || Surface.Mask.Average(Surface.Mask.Wet) > .002f || Surface.Mask.Average(Surface.Mask.Foam) > .002f) Surface.Mask.Tick(.5f, rain);
                float dirt = Surface.Mask.Dirtiness;
                _car.SetDirtiness(dirt);
                r.condition[(int)VehicleComponent.Exterior] = 1f - dirt;
            }
            _slow -= dt;
            if (_slow <= 0f) { _slow = 2f; if (PartsStore.Deliver(d, PartsStore.Now) > 0) { Say(En ? "Parts delivery arrived." : "Parça siparişin geldi."); VehicleGarage.RaiseChanged(); } }
            Glass(r);
        }

        private void Condition(SaveData d, VehicleRecord r)
        {
            ConditionEffects e = VehicleHealth.Effects(d, r);
            bool springs = Mathf.Abs(e.Damper - _car.Condition.Damper) > .02f;
            _car.Condition = e; _car.LiveLights = e.Lights;
            if (springs) _car.ApplySprings();
            if (r.faults.Count > _faults && r.faults.Count > 0)
            {
                // The driver only notices the symptom; naming the fault takes a scan.
                FaultDef f = AutomotiveCatalog.Get<FaultDef>(r.faults[r.faults.Count - 1].id);
                if (f != null) Say((En ? "⚠ Something is wrong: " : "⚠ Araçta bir sorun var: ") + f.Symptom);
            }
            _faults = r.faults.Count;
        }

        private void Heat(float dt)
        {
            DynamicsProfile p = _car.Dynamics;
            if (p == null || dt <= 0f) return;
            bool on = _car.IsPlayerDriving;
            float load = on ? _car.CurrentThrottle * Mathf.Clamp01(_car.EngineRpm / 6000f) : 0f;
            float airflow = .55f + Mathf.Clamp01(_car.SpeedKmh / 90f) * .75f;
            float target = on ? 86f + 34f * load * p.HeatRate * _car.Condition.Heat / (airflow * p.Cooling) + 10f * (_car.Condition.Heat - 1f) : 26f;
            EngineTemp = Mathf.Lerp(EngineTemp, Mathf.Min(140f, target), 1f - Mathf.Exp(-dt / (on ? 24f : 150f)));
            float braking = on && _car.IsBraking ? _car.SpeedKmh / 100f : 0f;
            BrakeTemp = Mathf.Clamp(BrakeTemp + dt * (braking * braking * 95f * p.Fade - (BrakeTemp - 25f) * (.02f + _car.SpeedKmh * .0006f)), 20f, 750f);
            _crank = Mathf.Max(0f, _crank - dt);
            _car.LiveTorque = _crank > 0f ? 0f : 1f - .55f * Mathf.InverseLerp(112f, 128f, EngineTemp);
            _car.LiveBrake = 1f - .45f * Mathf.InverseLerp(280f, 560f, BrakeTemp);
            if (on && Overheating && !_heatWarned) { _heatWarned = true; Say(En ? "🌡 Engine overheating! Ease off or stop." : "🌡 Motor hararet yaptı! Gazı kes ya da dur."); }
            else if (EngineTemp < 102f) _heatWarned = false;
            if (on && BrakeTemp > 330f && !_brakeWarned) { _brakeWarned = true; Say(En ? "Brakes are hot and fading." : "Frenler ısındı, tutuşu azalıyor."); }
            else if (BrakeTemp < 200f) _brakeWarned = false;
        }

        private void Drive(float metres, float seconds, float throttle, float brake)
        {
            SaveData d = VehicleGarage.Live;
            if (d == null || _car.Dynamics == null) return;
            VehicleRecord r = VehicleGarage.Active;
            VehicleRoadSurface road = _car.CurrentRoadSurface;
            bool rough = road != VehicleRoadSurface.Asphalt;
            int shifts = _car.ShiftCount - _shifts; _shifts = _car.ShiftCount;
            VehicleHealth.Drive(d, r, metres / 1000f, throttle, brake, rough, shifts, Mathf.InverseLerp(112f, 128f, EngineTemp), _car.Dynamics, () => UnityEngine.Random.value);
            var w = NeighborhoodWeatherSystem.Instance;
            bool rain = w != null && w.CurrentWeather == NeighborhoodWeatherState.SummerShower;
            Surface.Mask.Drive(metres, metres / Mathf.Max(.01f, seconds) * 3.6f, road == VehicleRoadSurface.OffroadGrass, road == VehicleRoadSurface.Sand, _car.IsRoadWet, rain);
        }

        private void Entered(SedanVehicleController car)
        {
            if (car != _car || car == null) return;
            float battery = VehicleHealth.Get(VehicleGarage.Live, VehicleGarage.Active, VehicleComponent.Battery);
            if (battery < .25f)
            {
                _crank = Mathf.Lerp(4.5f, 1f, battery / .25f);
                OurWorld.World.RealWorldDetailsSystem.PlayEngineSputter();
                Say(En ? "The battery is weak, the engine cranks slowly." : "Akü zayıf, motor zor çalışıyor.");
            }
        }

        private void Glass(VehicleRecord r)
        {
            bool show = _car.IsPlayerDriving && _car.Condition.CrackedGlass && Camera.main != null && Vector3.Distance(Camera.main.transform.position, _car.transform.position + Vector3.up) < 1.3f;
            if (_glass == null) { if (!show) return; _glass = CrackedGlass(); }
            if (_glass.activeSelf != show) _glass.SetActive(show);
        }

        private GameObject CrackedGlass()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            var rnd = new System.Random(4);
            for (int k = 0; k < 15; k++)
            {
                float a = k / 15f * 6.283f + (float)rnd.NextDouble() * .3f, x = 92f, y = 150f, len = 40f + (float)rnd.NextDouble() * 130f;
                for (float s = 0f; s < len; s += .5f)
                {
                    a += ((float)rnd.NextDouble() - .5f) * .12f; x += Mathf.Cos(a) * .5f; y += Mathf.Sin(a) * .5f;
                    int ix = (int)x, iy = (int)y;
                    if (ix > 0 && iy > 0 && ix < n && iy < n) px[iy * n + ix] = new Color32(235, 245, 255, (byte)(170f * (1f - s / len) + 40f));
                }
            }
            tex.SetPixels32(px); tex.Apply();
            var c = new GameObject("CrackedWindshield", typeof(Canvas));
            c.transform.SetParent(transform, false);
            c.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; c.GetComponent<Canvas>().sortingOrder = -5;
            var img = new GameObject("Cracks", typeof(RectTransform), typeof(RawImage));
            var t = (RectTransform)img.transform; t.SetParent(c.transform, false); t.anchorMin = new Vector2(.05f, .3f); t.anchorMax = new Vector2(.8f, 1f); t.offsetMin = t.offsetMax = Vector2.zero;
            img.GetComponent<RawImage>().texture = tex; img.GetComponent<RawImage>().raycastTarget = false;
            return c;
        }

        private static void Say(string s) => PlayerModeController.Instance?.RaiseStatusMessage(s);
    }
}
