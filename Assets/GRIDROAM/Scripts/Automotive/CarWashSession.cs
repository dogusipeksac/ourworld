using System;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.Automotive
{
    public enum WashTool { Washer, Foam, Mitt, WheelBrush, Towel, Glass, Wax, Vacuum, Upholstery }

    /// <summary>
    /// Hands-on washing in first person: the pointer aims the tool, only the panel under it changes. Distance, nozzle, pressure
    /// and angle decide how much dirt a jet removes, and how fast it eats the paint when it is held too close.
    /// </summary>
    public sealed class CarWashSession : MonoBehaviour
    {
        public static CarWashSession Instance { get; private set; }
        public static bool Active => Instance != null;

        public WashTool Tool { get; private set; }
        public int Nozzle { get; private set; } = 1;           // 0 = 15°, 1 = 25°, 2 = 40°
        public float Pressure { get; private set; } = 110f;    // bar
        public float WaterLitres { get; private set; }
        public float Yaw = 30f, Height = 1.45f, Distance = 3f;
        public Vector2 Aim = new Vector2(.5f, .5f);
        public bool Pressing;
        /// <summary>Tests aim by code; the mouse is ignored then.</summary>
        public bool ManualAim;
        public VehicleSurface Surface { get; private set; }
        public float LastDistance { get; private set; }
        public float LastPower { get; private set; }

        public static readonly float[] NozzleAngle = { 15f, 25f, 40f };
        private static readonly string[] ToolTr = { "Tazyikli su", "Köpük", "Eldiven", "Jant fırçası", "Havlu", "Cam", "Cila", "Süpürge", "Koltuk ve torpido" };
        private static readonly string[] ToolEn = { "Pressure washer", "Snow foam", "Wash mitt", "Wheel brush", "Towel", "Glass", "Wax", "Vacuum", "Seats and dash" };
        /// <summary>Inside points in car space: carpets for the vacuum, then seats and dashboard.</summary>
        private static readonly Vector3[] Spots = { new Vector3(-.35f, .32f, .45f), new Vector3(.35f, .32f, .45f), new Vector3(0f, .32f, -.75f), new Vector3(-.38f, .62f, -.3f), new Vector3(.38f, .62f, -.3f), new Vector3(0f, .92f, .72f) };
        public readonly float[] Inside = new float[6];

        private SedanVehicleController _car;
        private ThirdPersonCameraRig _rig;
        private Transform _tool, _nozzle;
        private readonly Dictionary<WashTool, Transform> _models = new Dictionary<WashTool, Transform>();
        private ParticleSystem _water, _foam, _mist;
        private AudioSource _hiss, _rub;
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly HashSet<string> _used = new HashSet<string>();
        private Text _info, _hint; private RectTransform _bar;
        private readonly List<Image> _pills = new List<Image>();
        private readonly List<Text> _pillText = new List<Text>();
        private Text _nozzleText, _pressureText;
        private float _exteriorBefore, _interiorBefore, _scratch, _warn, _cost;
        private float _orbit, _lift;
        private bool _closing;

        private static bool En => LocalizationService.IsEnglish;
        public bool InsideCar => Tool == WashTool.Vacuum || Tool == WashTool.Upholstery;

        public static bool Begin(SedanVehicleController car)
        {
            if (Active || car == null) return false;
            PlayerModeController m = PlayerModeController.Instance;
            Vector3 d = car.transform.position - OwnCarBay.Position; d.y = 0f;
            if (d.magnitude > 9f || car.SpeedKmh > 2f) { m?.RaiseStatusMessage(En ? "Park your car in your service bay first." : "Önce aracını servis peronuna park et."); return false; }
            if (OwnCarBay.Instance != null && OwnCarBay.Instance.Op != null) { m?.RaiseStatusMessage(En ? "The car is on the lift." : "Araç liftte, önce işi bitir."); return false; }
            if (m.IsDriving) m.TryExitVehicle();
            Instance = new GameObject("OurWorld_CarWashSession").AddComponent<CarWashSession>();
            Instance.Open(car);
            return true;
        }

        private void Open(SedanVehicleController car)
        {
            _car = car; Surface = VehicleSurface.For(car);
            VehicleRecord r = VehicleGarage.Active;
            _exteriorBefore = 1f - Surface.Mask.Dirtiness; _interiorBefore = r.condition[(int)VehicleComponent.Interior];
            for (int i = 0; i < Inside.Length; i++) Inside[i] = _interiorBefore;
            PlayerModeController m = PlayerModeController.Instance;
            m.SetModalLock(this, true);
            foreach (Renderer x in m.FootController.GetComponentsInChildren<Renderer>()) if (x.enabled) { x.enabled = false; _hidden.Add(x); }
            _rig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_rig != null) _rig.ExternalCameraControl = true;
            BuildTools(); BuildHud();
            Select(WashTool.Washer);
            Vector3 away = m.FootController.transform.position - car.transform.position;
            Yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
        }

        public void Select(WashTool t)
        {
            string need = t == WashTool.Foam ? "foam" : t == WashTool.Mitt ? "shampoo" : t == WashTool.Wax ? "wax" : t == WashTool.Upholstery ? "interior_kit" : null;
            if (need != null && !_used.Contains(need) && !OurWorldIapManager.HasSimWashTurbo)
            {
                if (!PartsStore.TakeUse(VehicleGarage.Live, need)) { Hint((En ? "Out of stock: " : "Elinde yok: ") + AutomotiveCatalog.Get<PartDef>(need).Name + (En ? ". Order it at the parts tab." : ". Parça sekmesinden sipariş et."), false); return; }
                _used.Add(need);
            }
            Tool = t;
            foreach (KeyValuePair<WashTool, Transform> k in _models) if (k.Value != null) k.Value.gameObject.SetActive(false);
            _tool = _models[t]; _tool.gameObject.SetActive(true); _nozzle = _tool.Find("Nozzle");
            for (int i = 0; i < _pills.Count; i++) { bool on = i == (int)t; _pills[i].color = on ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg; _pillText[i].color = on ? OurWorldUiKit.InkDark : Color.white; }
            switch (t)
            {
                case WashTool.Washer: Hint(En ? "Rinse from the top down. Closer is stronger; too close with the narrow nozzle hurts the paint." : "Yukarıdan aşağı durula. Yakın tutmak güçlü yıkar; dar uçla çok yaklaşmak boyayı yer.", true); break;
                case WashTool.Foam: Hint(En ? "Cover the panels with foam: it loosens mud." : "Panelleri köpükle kapla: çamuru yumuşatır.", true); break;
                case WashTool.Mitt: Hint(En ? "Rub foamed or wet panels. On dry mud it scratches the paint." : "Köpüklü ya da ıslak paneli ov. Kuru çamurda boyayı çizer.", true); break;
                case WashTool.WheelBrush: Hint(En ? "Scrub the four wheels and tyres." : "Dört jantı ve lastiği fırçala.", true); break;
                case WashTool.Towel: Hint(En ? "Dry the car before the water leaves spots." : "Su leke bırakmadan kurula.", true); break;
                case WashTool.Glass: Hint(En ? "Wipe the windows clear." : "Camları silerek parlat.", true); break;
                case WashTool.Wax: Hint(En ? "Only on clean, dry paint. Wax keeps dirt off longer." : "Yalnız temiz ve kuru boyaya. Cila kiri geç tutturur.", true); break;
                case WashTool.Vacuum: Hint(En ? "Vacuum the three carpets." : "Üç paspası süpür.", true); break;
                default: Hint(En ? "Clean both seats and the dashboard." : "İki koltuğu ve torpidoyu temizle.", true); break;
            }
            GameFeelAudio.PlayUiClick();
        }

        public void SetNozzle(int n) { Nozzle = Mathf.Clamp(n, 0, 2); Labels(); }
        public void SetPressure(float bar) { Pressure = Mathf.Clamp(bar, 50f, 150f); Labels(); }

        private void Update()
        {
            if (_car == null || _closing) { Finish(); return; }
            float dt = Time.deltaTime;
            Controls(dt);
            Transform cam = Camera.main.transform;
            Place(cam, dt);
            bool on = Pressing;
            Ray ray = Camera.main.ViewportPointToRay(new Vector3(Aim.x, Aim.y));
            bool hit = VehicleRay.Hit(_car.transform, ray.origin, ray.direction, 7f, out Vector3 p, out Vector3 n);
            Pose(cam, hit ? p : ray.GetPoint(3f), on, dt);
            bool jet = Tool == WashTool.Washer || Tool == WashTool.Foam;
            SimSpray.Rate(_water, on && Tool == WashTool.Washer ? 420f : 0f);
            SimSpray.Rate(_foam, on && Tool == WashTool.Foam ? 260f : 0f);
            _hiss.volume = Mathf.MoveTowards(_hiss.volume, on && jet ? .3f + Pressure / 600f : on && Tool == WashTool.Vacuum ? .4f : 0f, dt * 3f);
            _rub.volume = Mathf.MoveTowards(_rub.volume, on && !jet && Tool != WashTool.Vacuum && hit ? .22f : 0f, dt * 3f);
            if (on && Tool == WashTool.Washer) WaterLitres += dt * 8f * Pressure / 110f / 60f * 10f;
            if (InsideCar) { if (on) CleanInside(ray, dt); }
            else if (on && hit) Work(p, n, ray.direction, dt);
            SimSpray.Rate(_mist, on && hit && jet ? 90f : 0f);
            if (hit) _mist.transform.SetPositionAndRotation(p + n * .04f, Quaternion.LookRotation(n));
            _warn -= dt;
            Labels();
        }

        /// <summary>Cleaning power of the jet for a nozzle distance, spread, pressure and strike angle.</summary>
        public static float JetPower(float bar, float distance, float angle, float cosine)
        {
            float area = Mathf.Max(.05f, .06f + 2f * distance * Mathf.Tan(angle * .5f * Mathf.Deg2Rad));
            return bar / 110f * Mathf.Clamp(.42f / area, .05f, 3.2f) * Mathf.Lerp(.25f, 1f, Mathf.Clamp01(cosine)) * Mathf.InverseLerp(3.6f, 1f, distance);
        }

        /// <summary>Paint loss per second: only a narrow, strong, close jet does harm.</summary>
        public static float JetHarm(float bar, float distance, float angle) => Mathf.Clamp01((.45f - distance) / .3f) * Mathf.InverseLerp(85f, 150f, bar) * (angle <= 15f ? 1f : angle <= 25f ? .35f : 0f) * .05f;

        private void Work(Vector3 p, Vector3 n, Vector3 dir, float dt)
        {
            Vector3 local = _car.transform.InverseTransformPoint(p);
            int wheel = Wheel(local);
            float nozzleDistance = Mathf.Max(.12f, Vector3.Distance(p, Camera.main.transform.position) - .55f);
            LastDistance = nozzleDistance;
            DirtMask m = Surface.Mask;
            SaveData d = VehicleGarage.Live; VehicleRecord r = VehicleGarage.Active;
            bool turbo = OurWorldIapManager.HasSimWashTurbo;
            float speedMul = turbo ? 2.0f : 1f;
            switch (Tool)
            {
                case WashTool.Washer:
                {
                    float angle = NozzleAngle[Nozzle], power = LastPower = JetPower(Pressure, nozzleDistance, angle, -Vector3.Dot(n, dir)) * speedMul;
                    float radius = Mathf.Max(.2f, nozzleDistance * Mathf.Tan(angle * .5f * Mathf.Deg2Rad) + .1f) * (turbo ? 1.25f : 1f);
                    Surface.Touch(p, n, radius, (i, w) => m.Rinse(i, power * w * dt * 1.15f));
                    // Water runs down: cells below get wet and a little cleaner.
                    Surface.Touch(p + Vector3.down * .3f, n, radius * .8f, (i, w) => m.Rinse(i, power * w * dt * .12f));
                    if (wheel >= 0) { m.Wheels[wheel] = Mathf.Max(.25f * m.Wheels[wheel], m.Wheels[wheel] - power * dt * .35f); m.Dirty = true; }
                    float harm = turbo ? 0f : JetHarm(Pressure, nozzleDistance, angle);
                    if (harm > 0f)
                    {
                        VehicleHealth.Wear(d, r, VehicleComponent.Paint, harm * dt); _scratch += harm * dt;
                        if (_warn <= 0f && harm > .01f) { _warn = 3f; Hint(En ? "Too close: the jet is lifting the paint." : "Çok yakın: su boyayı kaldırıyor.", false); }
                    }
                    break;
                }
                case WashTool.Foam: Surface.Touch(p, n, .42f * (turbo ? 1.25f : 1f), (i, w) => m.AddFoam(i, w * dt * 1.6f * speedMul)); break;
                case WashTool.Mitt:
                {
                    float scratch = 0f;
                    Surface.Touch(p, n, .3f * (turbo ? 1.25f : 1f), (i, w) => scratch += m.Scrub(i, w * dt * 1.5f * speedMul));
                    if (scratch > 0f && !turbo)
                    {
                        VehicleHealth.Wear(d, r, VehicleComponent.Paint, scratch * .012f); _scratch += scratch * .012f;
                        if (_warn <= 0f && scratch > .002f) { _warn = 3f; Hint(En ? "Dry mud scratches the paint. Foam it first." : "Kuru çamur boyayı çiziyor. Önce köpükle.", false); }
                    }
                    break;
                }
                case WashTool.WheelBrush: if (wheel >= 0) { m.Wheels[wheel] = Mathf.Max(0f, m.Wheels[wheel] - dt * .6f * speedMul); m.Dirty = true; } break;
                case WashTool.Towel: Surface.Touch(p, n, .36f * (turbo ? 1.25f : 1f), (i, w) => m.Dry(i, w * dt * 1.8f * speedMul)); break;
                case WashTool.Glass: Surface.Touch(p, n, .3f * (turbo ? 1.25f : 1f), (i, w) => { if (m.Mud[i] < .25f || turbo) { m.Dust[i] = Mathf.Max(0f, m.Dust[i] - w * dt * speedMul); m.Stain[i] = Mathf.Max(0f, m.Stain[i] - w * dt * 1.4f * speedMul); m.Dry(i, w * dt * speedMul); } }); break;
                case WashTool.Wax:
                {
                    bool refused = false;
                    Surface.Touch(p, n, .32f * (turbo ? 1.25f : 1f), (i, w) => { if (!m.Polish(i, w * dt * .7f * speedMul)) refused = true; });
                    if (!refused) VehicleHealth.Set(d, r, VehicleComponent.Paint, Mathf.Min(1f, r.condition[(int)VehicleComponent.Paint] + dt * .0035f * speedMul));
                    else if (_warn <= 0f) { _warn = 3f; Hint(En ? "Wash and dry this panel before waxing." : "Bu paneli önce yıka ve kurula.", false); }
                    break;
                }
            }
        }

        private int Wheel(Vector3 local)
        {
            if (Mathf.Abs(local.x) < .55f || local.y > .8f) return -1;
            if (Mathf.Abs(local.z - 1.38f) < .42f) return local.x < 0f ? 0 : 1;
            if (Mathf.Abs(local.z + 1.32f) < .42f) return local.x < 0f ? 2 : 3;
            return -1;
        }

        private void CleanInside(Ray ray, float dt)
        {
            int from = Tool == WashTool.Vacuum ? 0 : 3;
            for (int i = from; i < from + 3; i++)
            {
                Vector3 w = _car.transform.TransformPoint(Spots[i]);
                float t = Mathf.Max(0f, Vector3.Dot(w - ray.origin, ray.direction));
                if (Vector3.Distance(ray.GetPoint(t), w) > .34f) continue;
                Inside[i] = Mathf.Min(1f, Inside[i] + dt * (OurWorldIapManager.HasSimWashTurbo ? .6f : .3f));
            }
            float sum = 0f; foreach (float v in Inside) sum += v;
            VehicleHealth.Set(VehicleGarage.Live, VehicleGarage.Active, VehicleComponent.Interior, sum / Inside.Length);
        }

        // --- View --------------------------------------------------------------------------------------------------------

        private void Controls(float dt)
        {
            Keyboard k = Keyboard.current;
            float turn = _orbit, up = _lift;
            if (k != null)
            {
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) turn += 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) turn -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) up += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) up -= 1f;
                if (k.escapeKey.wasPressedThisFrame) { _closing = true; return; }
                for (int i = 0; i < 9; i++) if (k[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) Select((WashTool)i);
            }
            Yaw += turn * 75f * dt; Height = Mathf.Clamp(Height + up * dt, .55f, 2.5f);
            if (ManualAim) return;
            Pointer ptr = Pointer.current;
            if (Mouse.current != null) Distance = Mathf.Clamp(Distance - Mouse.current.scroll.ReadValue().y * .0025f, 1.7f, 4.6f);
            if (ptr == null) { Pressing = false; return; }
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Vector2 s = ptr.position.ReadValue();
            Aim = new Vector2(s.x / Mathf.Max(1, Screen.width), s.y / Mathf.Max(1, Screen.height));
            Pressing = ptr.press.isPressed && !overUi;
        }

        private void Place(Transform cam, float dt)
        {
            Transform c = _car.transform;
            Vector3 eye, look;
            if (InsideCar) { eye = c.TransformPoint(new Vector3(0f, 1.18f, -.55f)); look = c.TransformPoint(new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad) * .5f, .45f, .55f)); if (Tool == WashTool.Vacuum && Height < 1.1f) look = c.TransformPoint(new Vector3(0f, .3f, -.9f)); }
            else
            {
                // The path around the car is a rounded rectangle so the panel stays at arm's length on every side.
                float a = Yaw * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float reach = Mathf.Min(.95f / Mathf.Max(.001f, Mathf.Abs(dir.x)), 2.25f / Mathf.Max(.001f, Mathf.Abs(dir.z)));
                eye = c.position + dir * (reach + Distance - 1.35f) + Vector3.up * Height;
                look = c.position + dir * (reach * .45f) + Vector3.up * .72f;
            }
            Vector3 now = Vector3.Distance(cam.position, eye) > 8f ? eye : Vector3.Lerp(cam.position, eye, 1f - Mathf.Exp(-9f * dt));
            cam.SetPositionAndRotation(now, Quaternion.LookRotation(look - now));
        }

        private void Pose(Transform cam, Vector3 target, bool on, float dt)
        {
            if (_tool == null) return;
            bool jet = Tool == WashTool.Washer || Tool == WashTool.Foam || Tool == WashTool.Vacuum;
            if (jet)
            {
                _tool.position = cam.TransformPoint(new Vector3(.26f, -.24f, .42f));
                _tool.rotation = Quaternion.LookRotation(target - _tool.position);
            }
            else
            {
                Vector3 wobble = on ? cam.right * (Mathf.Sin(Time.time * 11f) * .07f) + cam.up * (Mathf.Cos(Time.time * 11f) * .05f) : Vector3.zero;
                _tool.position = Vector3.Lerp(_tool.position, target + wobble - cam.forward * .03f, 1f - Mathf.Exp(-16f * dt));
                _tool.rotation = Quaternion.LookRotation(cam.forward);
            }
        }

        private void BuildTools()
        {
            Transform root = SimKit.Group("Tools", transform);
            Material dark = SimKit.Mat(new Color(.1f, .11f, .13f), .4f), yellow = SimKit.Mat(new Color(.95f, .74f, .12f), .4f), steel = SimKit.Mat(new Color(.75f, .78f, .82f), .8f, .8f), blue = SimKit.Mat(new Color(.18f, .5f, .85f), .1f), white = SimKit.Mat(new Color(.94f, .95f, .96f), .1f), pink = SimKit.Mat(new Color(.86f, .3f, .42f), .1f), green = SimKit.Mat(new Color(.25f, .68f, .45f), .1f);
            Transform Gun(string name, Material body, bool bottle)
            {
                Transform g = SimKit.Group(name, root);
                SimKit.Box("Grip", g, new Vector3(0f, -.09f, -.05f), new Vector3(.045f, .16f, .05f), dark, false, Quaternion.Euler(-14f, 0f, 0f));
                SimKit.Box("Body", g, Vector3.zero, new Vector3(.055f, .07f, .2f), body);
                SimKit.Cyl("Lance", g, new Vector3(0f, .005f, .28f), .011f, .38f, steel, false, Quaternion.Euler(90f, 0f, 0f));
                SimKit.Cyl("Tip", g, new Vector3(0f, .005f, .48f), .019f, .05f, body, false, Quaternion.Euler(90f, 0f, 0f));
                if (bottle) SimKit.Cyl("Bottle", g, new Vector3(0f, -.13f, .14f), .055f, .19f, white);
                SimKit.Group("Nozzle", g, new Vector3(0f, .005f, .51f));
                return g;
            }
            Transform Pad(string name, Material m, Vector3 size) { Transform g = SimKit.Group(name, root); SimKit.Ball("Pad", g, Vector3.zero, size, m); return g; }
            _models[WashTool.Washer] = Gun("Washer", yellow, false);
            _models[WashTool.Foam] = Gun("Foam", blue, true);
            _models[WashTool.Mitt] = Pad("Mitt", blue, new Vector3(.2f, .24f, .07f));
            Transform brush = SimKit.Group("WheelBrush", root); SimKit.Cyl("Head", brush, Vector3.zero, .05f, .09f, dark, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Cyl("Handle", brush, new Vector3(0f, -.08f, -.1f), .014f, .2f, yellow, false, Quaternion.Euler(50f, 0f, 0f));
            _models[WashTool.WheelBrush] = brush;
            _models[WashTool.Towel] = Pad("Towel", white, new Vector3(.26f, .2f, .035f));
            _models[WashTool.Glass] = Pad("GlassCloth", green, new Vector3(.2f, .16f, .03f));
            _models[WashTool.Wax] = Pad("WaxPad", pink, new Vector3(.15f, .15f, .05f));
            Transform vac = SimKit.Group("Vacuum", root); SimKit.Cyl("Hose", vac, new Vector3(0f, 0f, .1f), .028f, .5f, dark, false, Quaternion.Euler(90f, 0f, 0f)); SimKit.Box("Mouth", vac, new Vector3(0f, 0f, .38f), new Vector3(.16f, .035f, .07f), dark); SimKit.Group("Nozzle", vac, new Vector3(0f, 0f, .4f));
            _models[WashTool.Vacuum] = vac;
            _models[WashTool.Upholstery] = Pad("Cloth", pink, new Vector3(.16f, .13f, .04f));
            _water = SimSpray.Create("Water", _models[WashTool.Washer].Find("Nozzle"), new Color(.86f, .94f, 1f, .55f), 15f, .035f, 6f, .32f, .25f);
            _foam = SimSpray.Create("FoamJet", _models[WashTool.Foam].Find("Nozzle"), new Color(1f, 1f, 1f, .9f), 9f, .07f, 8f, .4f, .5f);
            if (OurWorldIapManager.IsOwned(OurWorldIapCatalog.AutoGoldChromeKitId))
            {
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, .45f, .6f), 0f), new GradientColorKey(new Color(1f, .85f, .35f), .25f), new GradientColorKey(new Color(.4f, .95f, .6f), .5f), new GradientColorKey(new Color(.35f, .8f, 1f), .75f), new GradientColorKey(new Color(.75f, .5f, 1f), 1f) }, new[] { new GradientAlphaKey(.9f, 0f), new GradientAlphaKey(.9f, 1f) });
                ParticleSystem.MainModule main = _foam.main; main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            _mist = SimSpray.Create("Mist", transform, new Color(.9f, .95f, 1f, .35f), 2.4f, .06f, 55f, .38f, .8f);
            _hiss = SimAudio.Source(gameObject, true, 0f); _hiss.clip = SimAudio.Noise("WashHiss", .1f); _hiss.volume = 0f; _hiss.Play();
            _rub = SimAudio.Source(gameObject, true, 0f); _rub.clip = SimAudio.Noise("WashRub", .7f); _rub.volume = 0f; _rub.Play();
        }

        // --- HUD ----------------------------------------------------------------------------------------------------------

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            var canvas = new GameObject("Canvas_CarWash", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; canvas.GetComponent<Canvas>().sortingOrder = 190;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvas.transform);
            RectTransform Panel(string name, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax)
            {
                var g = new GameObject(name, typeof(RectTransform), typeof(Image)); var t = (RectTransform)g.transform; t.SetParent(safe, false);
                t.anchorMin = min; t.anchorMax = max; t.offsetMin = omin; t.offsetMax = omax;
                OurWorldUiKit.ApplyRounded(g.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.CardBg);
                return t;
            }
            Text Line(Transform p, int size, Color c, Vector2 omin, Vector2 omax, TextAnchor a)
            {
                Text t = OurWorldUiKit.CreateText("Text", p, "", size, FontStyle.Bold, c, a); RectTransform r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = omin; r.offsetMax = omax;
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = size; t.raycastTarget = false; return t;
            }
            Button Pill(string name, Transform p, string text, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax, Color bg, out Text l, Action go)
            {
                Button b = OurWorldUiKit.CreatePillButton(name, p, text, 15, bg, bg == OurWorldUiKit.AccentTeal || bg == OurWorldUiKit.AccentGold ? OurWorldUiKit.InkDark : Color.white, Color.clear, out l, () => go());
                l.resizeTextForBestFit = true; l.resizeTextMinSize = 10; l.resizeTextMaxSize = 15;
                var r = (RectTransform)b.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = omin; r.offsetMax = omax; return b;
            }
            RectTransform top = Panel("Top", new Vector2(.27f, 1), new Vector2(.73f, 1), new Vector2(0, -104), new Vector2(0, -14));
            _info = Line(top, 18, Color.white, new Vector2(18, 44), new Vector2(-18, -8), TextAnchor.MiddleCenter);
            _hint = Line(top, 15, OurWorldUiKit.AccentTeal, new Vector2(18, 16), new Vector2(-18, -46), TextAnchor.MiddleCenter);
            var track = new GameObject("Track", typeof(RectTransform), typeof(Image)); var tr = (RectTransform)track.transform; tr.SetParent(top, false); tr.anchorMin = Vector2.zero; tr.anchorMax = new Vector2(1, 0); tr.offsetMin = new Vector2(18, 7); tr.offsetMax = new Vector2(-18, 13); track.GetComponent<Image>().color = OurWorldUiKit.SurfaceSoft;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)); _bar = (RectTransform)fill.transform; _bar.SetParent(tr, false); _bar.anchorMin = Vector2.zero; _bar.anchorMax = Vector2.one; _bar.offsetMin = _bar.offsetMax = Vector2.zero; fill.GetComponent<Image>().color = OurWorldUiKit.AccentTeal;
            RectTransform bottom = Panel("Tools", new Vector2(.08f, 0), new Vector2(.92f, 0), new Vector2(0, 14), new Vector2(0, 80));
            string[] names = En ? ToolEn : ToolTr;
            for (int i = 0; i < names.Length; i++)
            {
                WashTool t = (WashTool)i;
                Button b = Pill("Wash_" + t, bottom, names[i], new Vector2(i / 9f, 0), new Vector2((i + 1) / 9f, 1), new Vector2(5, 8), new Vector2(-5, -8), OurWorldUiKit.SurfaceBg, out Text l, () => Select(t));
                _pills.Add(b.GetComponent<Image>()); _pillText.Add(l);
            }
            RectTransform side = Panel("Nozzle", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-216, -92), new Vector2(-14, 92));
            Pill("NozzleBtn", side, "", new Vector2(0, .5f), Vector2.one, new Vector2(10, 5), new Vector2(-10, -10), OurWorldUiKit.SurfaceBg, out _nozzleText, () => SetNozzle((Nozzle + 1) % 3));
            Pill("PressureBtn", side, "", Vector2.zero, new Vector2(1, .5f), new Vector2(10, 10), new Vector2(-10, -5), OurWorldUiKit.SurfaceBg, out _pressureText, () => SetPressure(Pressure >= 149f ? 50f : Pressure + 20f));
            RectTransform move = Panel("Move", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(14, -92), new Vector2(170, 92));
            Hold(Pill("TurnLeft", move, "◀", new Vector2(0, .33f), new Vector2(.5f, .67f), new Vector2(8, 3), new Vector2(-3, -3), OurWorldUiKit.SurfaceBg, out _, () => { }), v => _orbit = v);
            Hold(Pill("TurnRight", move, "▶", new Vector2(.5f, .33f), new Vector2(1, .67f), new Vector2(3, 3), new Vector2(-8, -3), OurWorldUiKit.SurfaceBg, out _, () => { }), v => _orbit = -v);
            Hold(Pill("Up", move, "▲", new Vector2(.25f, .67f), new Vector2(.75f, 1), new Vector2(0, 3), new Vector2(0, -8), OurWorldUiKit.SurfaceBg, out _, () => { }), v => _lift = v);
            Hold(Pill("Down", move, "▼", new Vector2(.25f, 0), new Vector2(.75f, .33f), new Vector2(0, 8), new Vector2(0, -3), OurWorldUiKit.SurfaceBg, out _, () => { }), v => _lift = -v);
            Pill("WashDone", safe, En ? "Finish" : "Bitir", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-216, 104), new Vector2(-14, 160), OurWorldUiKit.AccentGold, out _, () => _closing = true);
        }

        private static void Hold(Button b, Action<float> set)
        {
            var t = b.gameObject.AddComponent<EventTrigger>();
            void On(EventTriggerType type, float v) { var e = new EventTrigger.Entry { eventID = type }; e.callback.AddListener(_ => set(v)); t.triggers.Add(e); }
            On(EventTriggerType.PointerDown, 1f); On(EventTriggerType.PointerUp, 0f); On(EventTriggerType.PointerExit, 0f);
        }

        private void Hint(string s, bool ok) { if (_hint == null) return; _hint.text = s; _hint.color = ok ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentCoral; }

        private void Labels()
        {
            if (_info == null) return;
            float clean = 1f - Surface.Mask.Dirtiness, inside = VehicleGarage.Active.condition[(int)VehicleComponent.Interior];
            _info.text = En ? $"Outside {clean * 100:0}%  ·  Inside {inside * 100:0}%  ·  wet {Surface.Mask.Average(Surface.Mask.Wet) * 100:0}%  ·  water {WaterLitres:0} L"
                            : $"Dış %{clean * 100:0}  ·  İç %{inside * 100:0}  ·  ıslaklık %{Surface.Mask.Average(Surface.Mask.Wet) * 100:0}  ·  su {WaterLitres:0} L";
            _bar.anchorMax = new Vector2(InsideCar ? inside : clean, 1);
            _nozzleText.text = (En ? "Nozzle " : "Uç ") + NozzleAngle[Nozzle] + "°";
            _pressureText.text = $"{Pressure:0} bar";
        }

        public void Finish()
        {
            if (Instance != this) return;
            Instance = null;
            SaveData d = VehicleGarage.Live; VehicleRecord r = VehicleGarage.Active;
            PlayerModeController m = PlayerModeController.Instance;
            if (_rig != null) _rig.ExternalCameraControl = false;
            foreach (Renderer x in _hidden) if (x != null) x.enabled = true;
            m?.SetModalLock(this, false);
            float after = 1f - Surface.Mask.Dirtiness;
            _cost = WaterLitres * .06f;
            int cost = Mathf.Min(d.money, Mathf.CeilToInt(_cost));
            if (cost > 0) SaveManager.Instance.TrySpend(cost);
            r.condition[(int)VehicleComponent.Exterior] = after;
            float gained = after - _exteriorBefore + r.condition[(int)VehicleComponent.Interior] - _interiorBefore;
            if (gained > .02f)
            {
                d.totalCarWashes++;
                d.mechanicXp += Mathf.RoundToInt(6f + gained * 30f);
                OwnCarBay.Log(r, "wash", "Elle yıkama ve temizlik", "Hand wash and cleaning", new List<string>(_used).ToArray(), cost, _exteriorBefore, after);
            }
            _car.SetDirtiness(Surface.Mask.Dirtiness);
            SaveManager.Instance.Save();
            m?.RaiseStatusMessage(En ? $"Outside {after * 100:0}% clean · {WaterLitres:0} L water, {cost} ₺{(_scratch > .01f ? " · the paint got scratched" : "")}" : $"Dış temizlik %{after * 100:0} · {WaterLitres:0} L su, {cost} ₺{(_scratch > .01f ? " · boya çizildi" : "")}");
            VehicleGarage.RaiseChanged();
            Destroy(gameObject);
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; if (_rig != null) _rig.ExternalCameraControl = false; PlayerModeController.Instance?.SetModalLock(this, false); } }
    }
}
