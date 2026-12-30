using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.Parking
{
    /// <summary>Eight ultrasonic sensors, a reversing camera, a top-down camera and the predicted wheel path of one car.</summary>
    public sealed class ParkingSensors : MonoBehaviour
    {
        public const int GuideLayer = 29;
        public const float Range = 1.8f;
        public SedanVehicleController Car { get; private set; }
        /// <summary>Metres to the nearest thing: front left to right, then rear left to right. Range means nothing there.</summary>
        public readonly float[] Metres = { Range, Range, Range, Range, Range, Range, Range, Range };
        public float Front => Mathf.Min(Mathf.Min(Metres[0], Metres[1]), Mathf.Min(Metres[2], Metres[3]));
        public float Rear => Mathf.Min(Mathf.Min(Metres[4], Metres[5]), Mathf.Min(Metres[6], Metres[7]));
        public Vector3 Half { get; private set; } = new Vector3(.88f, .7f, 2.1f);
        public float CentreZ { get; private set; }
        public float RearAxleZ { get; private set; } = -1.35f;
        public RenderTexture RearView { get; private set; }
        public RenderTexture TopView { get; private set; }
        public int Beeps { get; private set; }

        private static readonly float[] ScanLateralOffsets = { -0.78f, -0.28f, 0.28f, 0.78f };
        private static readonly float[] ScanYawAngles = { -24f, -5f, 5f, 24f };
        private static readonly float[] GuideMarks = { .5f, 1.2f, 2.4f };
        private static Material _sharedGuideMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticMats()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            _sharedGuideMat = null;
        }

        private static void HandleSceneUnloaded(Scene _)
        {
            if (_sharedGuideMat != null)
            {
                if (Application.isPlaying) Destroy(_sharedGuideMat);
                else DestroyImmediate(_sharedGuideMat);
                _sharedGuideMat = null;
            }
        }

        private Camera _rear, _top; private AudioSource _beep; private float _nextBeep, _nextScan, _nextFrame;
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private readonly LineRenderer[] _lines = new LineRenderer[5]; private LineRenderer _box; private Transform _guides;
        private static ParkingSave Save => SaveManager.Instance.Data.parking;

        public static ParkingSensors On(SedanVehicleController car)
        {
            ParkingSensors s = car.GetComponent<ParkingSensors>();
            if (s == null) { s = car.gameObject.AddComponent<ParkingSensors>(); s.Car = car; s.Setup(); }
            s.Measure(); s.enabled = true;
            return s;
        }

        /// <summary>Body size from the collision box and the stance of this model.</summary>
        private void Measure()
        {
            BoxCollider b = GetComponent<BoxCollider>();
            if (b != null)
            {
                Vector3 stance = Car.BodyVisualRoot != null ? Car.BodyVisualRoot.localScale : Vector3.one;
                Half = new Vector3(b.size.x * .5f * Mathf.Clamp(stance.x, .9f, 1.2f), b.size.y * .5f, b.size.z * .5f * Mathf.Clamp(stance.z, .9f, 1.2f)); CentreZ = b.center.z;
            }
            float z = 0f; int n = 0; foreach (AxleInfo a in Car.AxleInfos) if (!a.steering && a.leftWheel != null) { z += transform.InverseTransformPoint(a.leftWheel.transform.position).z; n++; }
            if (n > 0) RearAxleZ = z / n;
        }

        private void Setup()
        {
            RearView = new RenderTexture(512, 288, 16) { name = "RearView" }; TopView = new RenderTexture(288, 384, 16) { name = "TopView" };
            _rear = Cam("RearCamera", RearView); _rear.fieldOfView = 78f;
            _top = Cam("TopCamera", TopView); _top.orthographic = true; _top.orthographicSize = 4.3f;
            var a = new GameObject("ParkingBeep"); a.transform.SetParent(transform, false); _beep = SimAudio.Source(a, false, 0f); _beep.volume = .3f;
            _guides = new GameObject("ParkingGuides").transform;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Color[] c = { new Color(1f, .82f, .2f), new Color(1f, .82f, .2f), new Color(1f, .2f, .15f), new Color(1f, .75f, .15f), new Color(.2f, .9f, .4f) };
            for (int i = 0; i < 5; i++) _lines[i] = Line("Guide" + i, sh, c[i], i < 2 ? .07f : .09f);
            _box = Line("BayOutline", sh, Color.cyan, .09f); _box.gameObject.layer = 0; _box.loop = true;
        }

        private LineRenderer Line(string name, Shader sh, Color c, float w)
        {
            var go = new GameObject(name) { layer = GuideLayer }; go.transform.SetParent(_guides, false); go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer l = go.AddComponent<LineRenderer>(); l.useWorldSpace = true; l.alignment = LineAlignment.TransformZ; l.widthMultiplier = w; l.numCapVertices = 0; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.positionCount = 0;
            if (_sharedGuideMat == null && sh != null)
            {
                _sharedGuideMat = new Material(sh) { name = "MAT_ParkingGuideShared", enableInstancing = true };
                if (_sharedGuideMat.HasProperty("_BaseColor")) _sharedGuideMat.SetColor("_BaseColor", Color.white);
                _sharedGuideMat.color = Color.white;
            }
            l.sharedMaterial = _sharedGuideMat;
            l.startColor = c;
            l.endColor = c;
            return l;
        }

        private Camera Cam(string name, RenderTexture rt)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            Camera c = go.AddComponent<Camera>(); c.targetTexture = rt; c.enabled = false; c.nearClipPlane = .08f; c.farClipPlane = 40f; c.clearFlags = CameraClearFlags.Skybox;
            c.cullingMask = ~(1 << 5); c.allowHDR = false; c.allowMSAA = false;
            var extra = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); extra.renderShadows = false; extra.renderPostProcessing = false;
            return c;
        }

        private void OnDisable() { if (_guides != null) _guides.gameObject.SetActive(false); }
        private void OnEnable() { if (_guides != null) _guides.gameObject.SetActive(true); }
        private void OnDestroy() { if (RearView != null) RearView.Release(); if (TopView != null) TopView.Release(); if (_guides != null) Destroy(_guides.gameObject); }

        public bool Reversing => Car.ForwardSpeedMs < -.05f || Car.CurrentGear < 0 || Car.IsReversing;

        private void LateUpdate()
        {
            if (Car == null) return;
            if (Time.time >= _nextScan) { _nextScan = Time.time + .08f; Scan(); }
            Beep(); Guides();
            if (Time.unscaledTime < _nextFrame) return;
            _nextFrame = Time.unscaledTime + 1f / 15f;
            if (Save.rearCamera && Reversing) { _rear.transform.localPosition = new Vector3(0f, .98f, CentreZ - Half.z - .02f); _rear.transform.localRotation = Quaternion.Euler(32f, 180f, 0f); _rear.Render(); }
            if (Save.topCamera) { _top.transform.position = transform.position + Vector3.up * 3.55f; _top.transform.rotation = Quaternion.Euler(90f, transform.eulerAngles.y, 0f); _top.Render(); }
        }

        private void Scan()
        {
            for (int i = 0; i < 8; i++)
            {
                bool rear = i > 3; float x = ScanLateralOffsets[i & 3] * Half.x;
                Vector3 dir = Quaternion.Euler(0f, ScanYawAngles[i & 3] * (rear ? -1f : 1f), 0f) * (rear ? Vector3.back : Vector3.forward);
                Vector3 from = transform.TransformPoint(new Vector3(x, .5f, CentreZ + (rear ? -Half.z : Half.z) + (rear ? .25f : -.25f)));
                int n = Physics.SphereCastNonAlloc(from, .16f, transform.TransformDirection(dir), _hits, Range + .25f, ~0, QueryTriggerInteraction.Ignore);
                float best = Range;
                for (int k = 0; k < n; k++) if (!_hits[k].collider.transform.IsChildOf(transform) && !(_hits[k].normal.y > .8f)) best = Mathf.Min(best, Mathf.Max(0f, _hits[k].distance - .09f));
                Metres[i] = best;
            }
        }

        private void Beep()
        {
            if (!Save.beeps || Car.SpeedKmh > 13f || !(Car.IsPlayerDriving || Car.ExternallyDriven)) return;
            bool back = Reversing, moving = Car.SpeedKmh > .4f || back;
            float d = back ? Save.rearSensors ? Rear : Range : Save.frontSensors ? Front : Range;
            if (!moving || d >= Range - .05f || Time.time < _nextBeep) return;
            float hz = (d < .35f ? 1500f : d < .8f ? 1150f : 900f) - (back ? 180f : 0f), len = d < .3f ? .16f : .07f;
            _beep.clip = SimAudio.Beep(hz, len); _beep.Play(); Beeps++;
            _nextBeep = Time.time + (d < .3f ? .17f : Mathf.Lerp(.14f, .75f, Mathf.InverseLerp(.3f, Range, d)));
        }

        private Vector3 Ground(float x, float z) { Vector3 p = transform.TransformPoint(new Vector3(x, 0f, z)); p.y = transform.position.y + .06f; return p; }

        /// <summary>Where the wheels will roll with the present steering, and bars at 0.5, 1.2 and 2.4 m.</summary>
        private void Guides()
        {
            bool on = Save.guides && Car.SpeedKmh < 16f; foreach (LineRenderer l in _lines) if (l.enabled != on) l.enabled = on;
            if (!on) return;
            bool back = Reversing; float dir = back ? -1f : 1f, k = Mathf.Tan(Car.SteerAngle * Mathf.Deg2Rad) / Mathf.Max(1f, Car.Wheelbase);
            float bumper = back ? CentreZ - Half.z - RearAxleZ : CentreZ + Half.z - RearAxleZ;
            const int n = 14; const float reach = 3.2f;
            for (int s = 0; s < 2; s++) _lines[s].positionCount = n;
            for (int i = 0; i < n; i++)
            {
                (float x, float z, float h) p = Arc(dir * reach * i / (n - 1f), k);
                for (int s = 0; s < 2; s++) _lines[s].SetPosition(i, At(p, s == 0 ? -Half.x : Half.x, bumper));
            }
            for (int m = 0; m < 3; m++) { (float x, float z, float h) p = Arc(dir * GuideMarks[m], k); _lines[2 + m].positionCount = 2; _lines[2 + m].SetPosition(0, At(p, -Half.x, bumper)); _lines[2 + m].SetPosition(1, At(p, Half.x, bumper)); }
        }

        private static (float, float, float) Arc(float s, float k) { float h = s * k; return Mathf.Abs(k) < .001f ? (0f, s, 0f) : ((1f - Mathf.Cos(h)) / k, Mathf.Sin(h) / k, h); }
        private Vector3 At((float x, float z, float h) p, float side, float along) => Ground(p.x + side * Mathf.Cos(p.h) + along * Mathf.Sin(p.h), RearAxleZ + p.z - side * Mathf.Sin(p.h) + along * Mathf.Cos(p.h));

        public void Outline(ParkingBay b, Color c)
        {
            _box.enabled = b != null; if (b == null) return;
            _box.positionCount = 4;
            if (_sharedGuideMat != null)
            {
                _box.sharedMaterial = RuntimeMaterialCache.GetTintedVariant(_sharedGuideMat, c);
            }
            _box.startColor = c;
            _box.endColor = c;
            for (int i = 0; i < 4; i++) _box.SetPosition(i, b.Centre + Vector3.up * .05f + b.Rotation * new Vector3((i == 0 || i == 3 ? -.5f : .5f) * b.Width, 0f, (i < 2 ? -.5f : .5f) * b.Length));
        }
    }

    /// <summary>Counts what the car touches while it is being parked, by kind.</summary>
    public sealed class ParkingHitSensor : MonoBehaviour
    {
        public readonly int[] Hits = new int[5]; public int Hard;
        /// <summary>What was touched and where on the car (right, front in metres).</summary>
        public readonly System.Collections.Generic.List<string> Log = new System.Collections.Generic.List<string>();
        public event System.Action<BumpKind, bool> OnBump;
        private readonly System.Collections.Generic.Dictionary<Collider, float> _last = new System.Collections.Generic.Dictionary<Collider, float>();
        private readonly System.Collections.Generic.Dictionary<int, bool> _kerbCache = new System.Collections.Generic.Dictionary<int, bool>(32);
        private SedanVehicleController _car; private float _kerb;

        private void Awake() => _car = GetComponent<SedanVehicleController>();
        public void Clear() { System.Array.Clear(Hits, 0, 5); Hard = 0; _last.Clear(); _kerbCache.Clear(); Log.Clear(); }

        public static BumpKind Kind(Collider c)
        {
            if (c.GetComponentInParent<ParkingWalker>() != null ||
                c.GetComponentInParent<TownPedestrian>() != null ||
                (c.GetComponentInParent<OurWorld.Player.ProceduralHumanoid>() != null && c.GetComponentInParent<SedanVehicleController>() == null))
                return BumpKind.Pedestrian;
            string n = c.name;
            if (n.StartsWith("Kerb") || n.Contains("Curb") || n.Contains("Stop")) return BumpKind.Curb;
            if (n.StartsWith("ParkedCar") || c.GetComponentInParent<SedanVehicleController>() != null || n.Contains("Car_") || n.Contains("Vehicle")) return BumpKind.Vehicle;
            return n.Contains("Col") || n.Contains("Wall") || n.Contains("Pillar") || n.Contains("Post") ? BumpKind.Pillar : BumpKind.Object;
        }

        private void OnCollisionEnter(Collision c)
        {
            if (!enabled || c.contactCount == 0 || c.GetContact(0).normal.y > .7f) return;
            int before = Hits[(int)Kind(c.collider)]; Add(c.collider, Kind(c.collider), c.relativeVelocity.magnitude); if (Hits[(int)Kind(c.collider)] > before && Log.Count < 12) { Vector3 at = transform.InverseTransformPoint(c.GetContact(0).point); Log.Add($"{c.collider.name} by {c.GetContact(0).thisCollider.name} at {at.x:0.00} {at.y:0.00} {at.z:0.00} v {_car.ForwardSpeedMs:0.0} t {Time.time:0.0} car {transform.position:0.0}"); }
        }

        private void Add(Collider c, BumpKind kind, float speed)
        {
            if (_last.TryGetValue(c, out float t) && Time.time - t < 1.2f) { _last[c] = Time.time; return; }
            _last[c] = Time.time; Hits[(int)kind]++; bool hard = speed > 3.2f && kind != BumpKind.Curb; if (hard) Hard++;
            OnBump?.Invoke(kind, hard);
        }

        private bool IsKerbCollider(Collider c)
        {
            int id = c.GetInstanceID();
            if (_kerbCache.TryGetValue(id, out bool isKerb)) return isKerb;
            if (_kerbCache.Count > 256) _kerbCache.Clear();
            isKerb = c.name.StartsWith("Kerb", System.StringComparison.Ordinal);
            _kerbCache[id] = isKerb;
            return isKerb;
        }

        private bool CheckKerbWheel(WheelCollider w)
        {
            if (w == null || !w.GetGroundHit(out WheelHit h) || h.collider == null) return false;
            if (!IsKerbCollider(h.collider)) return false;
            _kerb = Time.time + .4f;
            Add(h.collider, BumpKind.Curb, 0f);
            return true;
        }

        private void FixedUpdate()
        {
            if (Time.time < _kerb || _car == null) return;
            var axles = _car.AxleInfos;
            if (axles == null) return;
            for (int i = 0; i < axles.Count; i++)
            {
                AxleInfo a = axles[i];
                if (CheckKerbWheel(a.leftWheel) || CheckKerbWheel(a.rightWheel)) return;
            }
        }
    }
}
