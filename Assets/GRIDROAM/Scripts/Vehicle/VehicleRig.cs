using System;
using System.Collections.Generic;
using UnityEngine;
using OurWorld.Core;
using F = OurWorld.Vehicle.CoachMesh.Finish;

namespace OurWorld.Vehicle
{
    // Shared geometry, independent pivots. Only paint, glass and running lights need separate draw calls.
    public sealed partial class VehicleRig : MonoBehaviour
    {
        static readonly Dictionary<string, List<(F, Mesh)>> Cache = new();
        static readonly Dictionary<(F, bool), Material> Materials = new();
        static readonly Color32[] TrafficPaints =
        {
            new Color32(230, 233, 236, 255), // Pearl White
            new Color32( 50,  56,  64, 255), // Anthracite Grey
            new Color32(174, 181, 188, 255), // Metallic Silver
            new Color32( 34,  62, 108, 255), // Deep Navy
            new Color32(146,  38,  42, 255), // Burgundy Red
            new Color32( 40,  86,  62, 255), // Forest Green
            new Color32(158, 130,  96, 255), // Warm Bronze
            new Color32( 48, 102, 132, 255), // Slate Blue
            new Color32( 30,  33,  38, 255), // Graphite Black
            new Color32(162,  70,  40, 255)  // Deep Terracotta
        };
        static int _lastTrafficPaintIdx = -1;
        static int _lastTrafficStyleIdx = -1;

        public static int TrafficPaintCount => TrafficPaints.Length;
        public static Color32 GetTrafficPaint(int index) => TrafficPaints[((index % TrafficPaints.Length) + TrafficPaints.Length) % TrafficPaints.Length];
        public Color? PaintOverride { get; private set; }
        public int PaintIndex { get; private set; } = -1;

        readonly List<Renderer>[] levels = { new(), new(), new() };
        readonly Dictionary<(Transform, int, F), MeshFilter> slots = new();
        // Town cars can be cloned after Awake. Unity remaps serialized pivots to the
        // new hierarchy, while the lookup dictionaries need to be rebuilt on demand.
        [SerializeField] Transform[] wheels = new Transform[4];
        [SerializeField] Transform[] brakes = new Transform[4];
        [field: SerializeField] public CoachStyle Style { get; private set; }
        [field: SerializeField] public float Radius { get; private set; }
        public Transform Shell => shell;
        [SerializeField] Transform shell;
        [SerializeField] LODGroup group;
        [SerializeField] bool cycle;
        (int bumper, int lamp) panel = (-1, -1);

        public Vector3 Exhaust
        {
            get
            {
                var c = Chassis.Of(Style);
                return shell.TransformPoint(new Vector3(Style == CoachStyle.GT ? -.24f : -.658f,
                    c.height > 1.6f ? .316f : c.height < 1.4f ? .201f : .251f, -c.length / 2 - .066f));
            }
        }
        (CoachStyle, int, int, int, int, int, int, int)? previous;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            Cache.Clear();
            Materials.Clear();
            FleetLibrary.Clear();
            _lastTrafficPaintIdx = -1;
            _lastTrafficStyleIdx = -1;
        }

        /// <summary>Packs an sRGB paint color into Coachwork.shader's per-renderer user value (0 material clones, SRP Batcher safe).</summary>
        public void SetTrafficPaint(Color32 color, int index = -1)
        {
            PaintIndex = index;
            PaintOverride = (Color)color;
            uint packed = color.r | ((uint)color.g << 8) | ((uint)color.b << 16) | 0x01000000u;
            RestoreSlots();
            for (int l = 0; l < levels.Length; l++)
            {
                List<Renderer> list = levels[l];
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is MeshRenderer mr && mr.name == "Body")
                        mr.SetShaderUserValue(packed);
                }
            }
        }

        /// <summary>Picks a traffic paint index that never repeats the immediately previous car or excluded nearby colors.</summary>
        public static int PickTrafficPaintIndex(int seed, int avoidA = -1, int avoidB = -1)
        {
            int n = TrafficPaints.Length;
            int idx = ((seed * 3) % n + n) % n;
            for (int step = 0; step < n; step++)
            {
                int cand = (idx + step) % n;
                if (cand != _lastTrafficPaintIdx && cand != avoidA && cand != avoidB)
                {
                    _lastTrafficPaintIdx = cand;
                    return cand;
                }
            }
            _lastTrafficPaintIdx = idx;
            return idx;
        }

        static Material MaterialFor(F f, bool cycle)
        {
            if (Materials.TryGetValue((f, cycle), out var m) && m) return m;
            m = new Material(Resources.Load<Shader>("Automotive/Coachwork"));
            m.name = f switch
            {
                F.Paint => cycle ? "BikePaint" : "BodyPaint",
                F.Head => "Headlight",
                F.Tail => "Taillight",
                F.Trim => "Rubber_Trim",
                _ => f.ToString()
            };
            Color c = f switch
            {
                F.Paint => new(.12f, .45f, .59f),
                F.Glass => new(.147f, .216f, .278f, .61f),
                F.Rim => new(.81f, .84f, .89f),
                F.Red or F.Tail => new(.95f, .035f, .028f),
                F.Blue => new(.05f, .23f, 1),
                F.Head => new(.83f, .94f, 1),
                _ => Color.white
            };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", f switch { F.Trim => 1, F.Rim => .85f, F.Paint => .52f, F.Glass => .24f, _ => .13f });
            m.SetFloat("_Smoothness", f == F.Trim ? 1 : f == F.Rim ? .72f : f == F.Glass ? .975f : .863f);
            if (f == F.Head || f == F.Tail) m.SetColor("_EmissionColor", c * (f == F.Head ? 1.65f : .83f));
            if (f == F.Glass)
            {
                m.SetFloat("_Cull", 0); m.SetFloat("_Surface", 1); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10);
                m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            }
            return Materials[(f, cycle)] = m;
        }

        static Transform Node(Transform parent, string name, Vector3 p = default)
        {
            var t = new GameObject(name) { layer = parent ? parent.gameObject.layer : 0 }.transform;
            t.SetParent(parent, false); t.localPosition = p; return t;
        }
        static bool ValidParts(List<(F, Mesh)> parts)
        {
            if (parts == null || parts.Count == 0) return false;
            for (int k = 0; k < parts.Count; k++)
                if (!parts[k].Item2) return false;
            return true;
        }

        internal void FleetPart(Transform parent, string key, Func<int, List<(F, Mesh)>> loader)
        {
            for (int i = 0; i < 3; i++)
            {
                string id = key + " L" + i;
                if (!Cache.TryGetValue(id, out var parts) || !ValidParts(parts))
                    Cache[id] = parts = loader(i);
                foreach (var (f, mesh) in parts)
                {
                    if (i > 0 && (f == F.Red || f == F.Blue)) continue;
                    if (!slots.TryGetValue((parent, i, f), out var filter))
                    {
                        string label = f switch
                        {
                            F.Paint => "Body",
                            F.Tail => "Car_Taillights",
                            F.Head => "Car_Headlights",
                            F.Reverse => "Car_ReverseLights",
                            F.Blue => "StrobeBlue",
                            F.Red => "StrobeRed",
                            _ => f.ToString()
                        };
                        Transform t = Node(parent, label);
                        filter = t.gameObject.AddComponent<MeshFilter>();
                        slots[(parent, i, f)] = filter;
                        var r = t.gameObject.AddComponent<MeshRenderer>();
                        r.sharedMaterial = MaterialFor(f, cycle);
                        if (i == 2 || f == F.Glass) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        levels[i].Add(r);
                        if (f == F.Red || f == F.Blue) { levels[1].Add(r); levels[2].Add(r); }
                    }
                    filter.sharedMesh = mesh;
                    var skin = filter.transform.Find("DirtSkin");
                    if (skin) skin.GetComponent<MeshFilter>().sharedMesh = mesh;
                }
            }
        }
        void Part(Transform parent, string key, Action<CoachMesh> draw, Vector3 origin = default)
        {
            for (int i = 0; i < 3; i++)
            {
                string id = key + " L" + i;
                if (!Cache.TryGetValue(id, out var parts) || !ValidParts(parts))
                {
                    var b = new CoachMesh(i, origin); draw(b);
                    Cache[id] = parts = new(b.Bake(id));
                }
                foreach (var (f, mesh) in parts)
                {
                    if (i > 0 && (f == F.Red || f == F.Blue)) continue;
                    if (!slots.TryGetValue((parent, i, f), out var filter))
                    {
                        string label = f switch
                        {
                            F.Paint => "Body",
                            F.Tail => "Car_Taillights",
                            F.Head => "Car_Headlights",
                            F.Reverse => "Car_ReverseLights",
                            F.Blue => "StrobeBlue",
                            F.Red => "StrobeRed",
                            _ => f.ToString()
                        };
                        Transform t = Node(parent, label);
                        filter = t.gameObject.AddComponent<MeshFilter>();
                        slots[(parent, i, f)] = filter;
                        var r = t.gameObject.AddComponent<MeshRenderer>();
                        r.sharedMaterial = MaterialFor(f, cycle);
                        if (i == 2 || f == F.Glass) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        levels[i].Add(r);
                        if (f == F.Red || f == F.Blue) { levels[1].Add(r); levels[2].Add(r); }
                    }
                    filter.sharedMesh = mesh;
                    var skin = filter.transform.Find("DirtSkin");
                    if (skin) skin.GetComponent<MeshFilter>().sharedMesh = mesh;
                }
            }
        }
        void Finish(float l0 = .31f, float l1 = .093f, float l2 = .009f)
        {
            if (!group) group = gameObject.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(l0, levels[0].ToArray()), new LOD(l1, levels[1].ToArray()), new LOD(l2, levels[2].ToArray()) });
            group.RecalculateBounds();
        }

        public static CoachStyle Model(string id)
        {
            string s = (id ?? "").ToLowerInvariant();
            if (s.Contains("pickup")) return CoachStyle.Pickup;
            if (s.Contains("suv")) return CoachStyle.Utility;
            if (s.Contains("van")) return CoachStyle.Van;
            if (s.Contains("coupe")) return CoachStyle.Coupe;
            if (s.Contains("_gt")) return CoachStyle.GT;
            if (s.Contains("hatch")) return CoachStyle.Compact;
            if (s.Contains("townsedan") || s.Contains("executive")) return CoachStyle.Executive;
            return CoachStyle.Classic;
        }
        public static GameObject Display(Transform parent, CoachStyle style, Vector3 position, Quaternion rotation)
        {
            var t = Node(parent, style.ToString(), position); t.localRotation = rotation;
            var rig = t.gameObject.AddComponent<VehicleRig>();
            rig.shell = Node(t, "Shell");
            rig.Fit(style);
            return t.gameObject;
        }

        public static VehicleRig Traffic(GameObject go, int seed, bool withOccupants = false)
        {
            if (go.TryGetComponent(out VehicleRig existing))
            {
                if (withOccupants) VehicleOccupants.AttachToRig(existing, seed);
                return existing;
            }
            var body = go.transform.Find("VisualRoot");
            if (!body) return null;
            var parts = new Transform[4];
            int i = 0;
            foreach (string suffix in new[] { "FL", "FR", "RL", "RR" })
                parts[i++] = World.OurWorldModelLibrary.FindPart(go.transform, "TrafficWheel_" + suffix);
            int styleIdx = Mathf.Abs(seed) % 8;
            if (styleIdx == _lastTrafficStyleIdx) styleIdx = (styleIdx + 1) % 8;
            _lastTrafficStyleIdx = styleIdx;
            int paintIdx = PickTrafficPaintIndex(seed);
            var rig = Install(go.transform, body, parts, (CoachStyle)styleIdx, perRendererPaint: TrafficPaints[paintIdx], paintIndex: paintIdx);
            if (withOccupants && rig != null) VehicleOccupants.AttachToRig(rig, seed);
            return rig;
        }

        /// <summary>
        /// Registers lightweight cabin interior renderers (such as seated traffic drivers/passengers)
        /// into LOD0 and LOD1 of this vehicle's <see cref="LODGroup"/> so distant LOD2 drops them automatically.
        /// </summary>
        public void RegisterCabinRenderers(IList<Renderer> cabinRenderers)
        {
            if (cabinRenderers == null || cabinRenderers.Count == 0) return;
            RestoreSlots();
            for (int i = 0; i < cabinRenderers.Count; i++)
            {
                Renderer r = cabinRenderers[i];
                if (r == null) continue;
                if (!levels[0].Contains(r)) levels[0].Add(r);
                if (!levels[1].Contains(r)) levels[1].Add(r);
            }
            Finish();
        }

        public void EngineMotion(float rpm)
        {
            if (!shell) return;
            shell.localPosition = rpm <= 0 ? Vector3.zero :
                Vector3.up * (.00085f * Mathf.Sin(Time.time * 89f + rpm * .002f));
        }

        public void Roll(float distance)
        {
            if (Radius <= 0) return;
            foreach (var t in wheels)
                if (t) t.Rotate(distance / Radius * Mathf.Rad2Deg, 0, 0, Space.Self);
        }

        public static void IndustrialWheel(Transform hub, float radius, float width, bool offroad)
        {
            var rig = hub.gameObject.AddComponent<VehicleRig>();
            float side = hub.localPosition.x >= 0f ? 1f : -1f;
            string wheelPre = offroad ? "WheelOffroad" : "WheelHeavy";
            Vector3 sc = new(-side * (width / FleetLibrary.CarWheelRefWidth), radius / FleetLibrary.CarWheelRefRadius, radius / FleetLibrary.CarWheelRefRadius);
            rig.FleetPart(hub, $"Heavy {wheelPre} {radius:F3} {width:F3} {side}",
                lod => FleetLibrary.BuildTransformed("Wheels_Fleet", wheelPre, lod, $"Wheels_Fleet {wheelPre}", sc, Vector3.zero));
            rig.Finish();
        }

        public static VehicleRig Install(Transform root, Transform body, IEnumerable<Transform> rolling, CoachStyle style, Color32? perRendererPaint = null, int paintIndex = -1)
        {
            if (root.TryGetComponent(out VehicleRig existing))
            {
                if (!existing.shell) existing.shell = body.Find("Shell");
                return existing;
            }
            var rig = root.gameObject.AddComponent<VehicleRig>();
            Color paint = new(.12f, .45f, .59f);
            foreach (Transform child in body)
            {
                if (!child.name.StartsWith("Blender") && !child.name.StartsWith("Car_") && !child.name.StartsWith("Placeholder_")) continue;
                foreach (var r in child.GetComponentsInChildren<MeshRenderer>(true))
                {
                    foreach (var m in r.sharedMaterials)
                        if (m && Automotive.VehicleLookApplier.IsPaint(r, m) && m.HasProperty("_BaseColor")) paint = m.GetColor("_BaseColor");
                    r.GetComponent<MeshFilter>().sharedMesh = null;
                    r.sharedMaterials = Array.Empty<Material>(); r.enabled = false;
                }
                child.gameObject.SetActive(false);
            }
            int i = 0;
            foreach (var wheel in rolling)
            {
                if (!wheel || i >= 4) break;
                foreach (Transform child in wheel) child.gameObject.SetActive(false);
                rig.wheels[i++] = wheel;
            }
            rig.shell = Node(body, "Shell");
            rig.Fit(style);
            if (perRendererPaint.HasValue)
                rig.SetTrafficPaint(perRendererPaint.Value, paintIndex);
            else
                World.OurWorldModelLibrary.TintMaterialByKeyword(rig.shell.gameObject, "BodyPaint", paint);
            return rig;
        }
        void RestoreSlots()
        {
            if (!group || slots.Count != 0) return;
            var lods = group.GetLODs();
            for (int i = 0; i < Mathf.Min(lods.Length, levels.Length); i++)
            foreach (var r in lods[i].renderers)
            {
                if (!r || !r.TryGetComponent(out MeshFilter filter)) continue;
                F f = r.name switch
                {
                    "Body" => F.Paint, "Car_Taillights" => F.Tail, "Car_Headlights" => F.Head,
                    "Car_ReverseLights" => F.Reverse, "StrobeBlue" => F.Blue, "StrobeRed" => F.Red,
                    "Rim" => F.Rim, "Glass" => F.Glass, _ => F.Trim
                };
                levels[i].Add(r);
                slots[(r.transform.parent, i, f)] = filter;
            }
        }

        public void Fit(CoachStyle style, VehicleLook look = null)
        {
            RestoreSlots();
            int design = look?.rimDesign ?? 0, size = look?.rimSize ?? 0, width = look?.tyreWidth ?? 0,
                tread = look?.tread ?? 0, bumper = look?.bumper ?? 0, lamp = look?.headlight ?? 0, rimWidth = look?.rimWidth ?? 0;
            var next = (style, design, size, width, tread, bumper, lamp, rimWidth);
            if (previous == next) return;
            bool resized = Style != style || previous == null;
            previous = next;
            Style = style;
            var c = Chassis.Of(style);
            Radius = c.radius;
            if (resized || panel != (bumper, lamp))
            {
                panel = (bumper, lamp);
                string carAsset = "Coach_" + style;
                string aero = style != CoachStyle.Patrol && bumper == 1 ? "Aero1" : (style != CoachStyle.Patrol && bumper >= 2 ? "Aero2" : null);
                // Drivable cars mount the live rotating 37cm OW_SteeringWheel on SteeringWheel; static traffic/display cars merge the matching Steer submesh with 0 extra draw calls!
                bool hasRotatingWheel = TryGetComponent<SedanVehicleController>(out _);
                string wheelTag = hasRotatingWheel ? "" : "+Steer";
                FleetPart(shell, $"FleetPanel {style} {bumper}{wheelTag}",
                    lod =>
                    {
                        if (hasRotatingWheel)
                        {
                            return aero == null
                                ? FleetLibrary.BuildComposite(carAsset, lod, carAsset + " Body", "Body")
                                : FleetLibrary.BuildComposite(carAsset, lod, $"{carAsset} Body+{aero}", "Body", aero);
                        }
                        return aero == null
                            ? FleetLibrary.BuildComposite(carAsset, lod, carAsset + " Body+Steer", "Body", "Steer")
                            : FleetLibrary.BuildComposite(carAsset, lod, $"{carAsset} Body+Steer+{aero}", "Body", "Steer", aero);
                    });
            }
            bool sport = style == CoachStyle.GT || style == CoachStyle.Coupe;
            bool trail = tread == 2 || tread == 0 && (style == CoachStyle.Utility || style == CoachStyle.Pickup);
            string wheelDesign = trail ? "WheelOffroad" : design switch
            {
                1 => "WheelSport5",
                2 => "WheelMulti12",
                3 => "WheelAero3",
                _ => sport ? "WheelSport5" : style == CoachStyle.Executive ? "WheelMulti12" : style == CoachStyle.Van ? "WheelHeavy" : "WheelStock8"
            };
            float tyre = c.tyre * (1f + .09f * width + .025f * rimWidth);
            float rScale = c.radius / FleetLibrary.CarWheelRefRadius;
            for (int i = 0; i < 4; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                var p = new Vector3(side * c.track, c.radius, i < 2 ? c.axle : c.backAxle);
                if (!wheels[i]) wheels[i] = Node(transform, new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" }[i]);
                if (resized) wheels[i].localPosition = p;
                Vector3 wScale = new(-side * (tyre / FleetLibrary.CarWheelRefWidth), rScale, rScale);
                FleetPart(wheels[i], $"FleetWheel {wheelDesign} {c.radius:F3} {tyre:F3} {side}",
                    lod => FleetLibrary.BuildTransformed("Wheels_Fleet", wheelDesign, lod, $"Wheels_Fleet {wheelDesign}", wScale, Vector3.zero));
                if (!brakes[i]) brakes[i] = Node(transform, "Carrier");
                if (resized) brakes[i].localPosition = p;
                Vector3 cScale = new(-side * rScale, rScale, rScale);
                Vector3 cOffset = new(side * tyre * .17f, 0f, 0f);
                FleetPart(brakes[i], $"FleetBrake {side} {c.radius:F3} {tyre:F3}",
                    lod => FleetLibrary.BuildTransformed("Wheels_Fleet", "CaliperCar", lod, "Wheels_Fleet CaliperCar", cScale, cOffset));
            }
            Finish();
        }
        public void SyncBrake(int i, WheelCollider wheel, Transform visual)
        {
            if (i >= 4 || !brakes[i] || !wheel || !visual) return;
            brakes[i].SetPositionAndRotation(visual.position, wheel.transform.rotation * Quaternion.Euler(0, wheel.steerAngle, 0));
        }
    }
}
