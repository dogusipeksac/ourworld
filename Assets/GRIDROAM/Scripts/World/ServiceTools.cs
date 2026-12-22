using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public enum ServiceTool { Ratchet, Scanner, Paint, Foam, Water, Pad, Lift, Inspection }

    /// <summary>Shared workshop kit: hand tools, the mechanic level and render-only customer cars for every car site.</summary>
    public sealed class ServiceTools : MonoBehaviour
    {
        private static ServiceTools _instance;
        public static ServiceTools Instance => _instance != null ? _instance : _instance = new GameObject("OurWorld_ServiceTools").AddComponent<ServiceTools>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        // One renderer per finish, baked the first time a tool is used.
        private readonly Dictionary<ServiceTool, Transform> tools = new();
        private readonly List<CombineInstance> pieces = new();
        private readonly List<Object> _owned = new();
        private Mesh cylinder, box;
        private Material alloy, grip, accent, cloth;
        private Shader _litShader;

        private void Awake()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            cylinder = Primitive(PrimitiveType.Cylinder);
            box = Primitive(PrimitiveType.Cube);
            alloy = MakePbrMat("Brushed alloy", new Color(.66f,.71f,.75f),.72f,"",Vector2.one,"metal_brushed_normal");
            alloy.SetFloat("_Metallic", .78f);
            grip = MakePbrMat("Rubber",new Color(.24f,.27f,.3f),.23f,"tractor_tire_albedo",Vector2.one,"tractor_tire_normal");
            accent = MakePbrMat("Enamel",new Color(.98f,.32f,.045f),.56f,"",Vector2.one,"tractor_paint_normal");
            cloth = MakePbrMat("Microfiber",new Color(.22f,.77f,.92f),.22f,"fabric_linen_albedo",Vector2.one,"fabric_linen_normal");
        }

        private void OnDestroy()
        {
            foreach (Object o in _owned) if (o != null) Destroy(o);
            if (_instance == this) _instance = null;
        }

        public static void GetMechanicLevel(out int level, out int curXp, out int nextXp)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int xp = d != null ? Mathf.Max(0, d.mechanicXp) : 0;
            level = 1; nextXp = 120;
            while (level < 10 && xp >= nextXp) { xp -= nextXp; level++; nextXp += 80; }
            curXp = level >= 10 ? nextXp : xp;
        }

        public const float LiftTopY = 1.25f;
        private Transform Group(string label, Transform parent, Vector3 position = default)
        {
            Transform t = new GameObject(label).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private Mesh Primitive(PrimitiveType kind)
        {
            var go = GameObject.CreatePrimitive(kind);
            go.SetActive(false);
            Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return mesh;
        }

        private void Part(Vector3 p, Vector3 size, float tilt = 0f)
        {
            pieces.Add(new CombineInstance { mesh = box, transform = Matrix4x4.TRS(p, Quaternion.Euler(tilt,0,0), size) });
        }

        private void Tube(Vector3 a, Vector3 b, float diameter)
        {
            Vector3 d = b - a;
            pieces.Add(new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS((a+b)*.5f,
                Quaternion.FromToRotation(Vector3.up,d), new Vector3(diameter,d.magnitude*.5f,diameter)) });
        }

        private MeshRenderer Bake(Transform parent, Material finish)
        {
            Mesh mesh = new Mesh { name = parent.name + " finish" };
            mesh.CombineMeshes(pieces.ToArray());
            pieces.Clear();
            _owned.Add(mesh);
            Transform t = Group(finish.name, parent);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = finish;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        internal Transform GetTool(ServiceTool kind)
        {
            if (kind == ServiceTool.Lift) return null;
            if (tools.TryGetValue(kind,out Transform tool)) return tool;
            tool = Group(kind.ToString(),transform);
            tools.Add(kind,tool);
            Vector3 f = Vector3.forward, u = Vector3.up;
            switch (kind)
            {
                case ServiceTool.Water:
                case ServiceTool.Foam:
                case ServiceTool.Paint:
                    float length = kind == ServiceTool.Paint ? .16f : .43f;
                    Tube(-u*.1f-f*.03f,u*.065f,.054f);
                    Tube(-f*.06f,f*.11f,.075f);
                    Bake(tool,grip);
                    Tube(f*.08f,f*length,.023f);
                    Tube(f*.055f,u*.09f+f*.055f,.026f);
                    if (kind != ServiceTool.Water) Tube(f*.055f+u*.08f,f*.055f+u*.21f,.11f);
                    Bake(tool,alloy);
                    Tube(f*(length-.04f),f*length,.047f);
                    Tube(f*.025f,f*.09f,.081f);
                    Bake(tool,accent);
                    Group("Nozzle",tool,f*length);
                    break;
                case ServiceTool.Scanner:
                case ServiceTool.Inspection:
                    Part(Vector3.zero,new Vector3(.18f,.245f,.046f),-28);
                    Tube(u*.1f,u*.18f,.015f);
                    Bake(tool,grip);
                    Part(u*.026f-f*.043f,new Vector3(.148f,.14f,.008f),-28);
                    Bake(tool,cloth);
                    for (int i=-1;i<=1;i++) Part(Vector3.right*i*.041f-u*.084f+f*.014f,new Vector3(.029f,.018f,.013f),-28);
                    Bake(tool,accent);
                    break;
                case ServiceTool.Pad:
                    Tube(-f*.034f,f*.042f,.17f);
                    Bake(tool,cloth);
                    Tube(f*.042f,f*.067f,.15f);
                    Bake(tool,grip);
                    break;
                default:
                    Tube(-f*.11f,f*.08f,.042f);
                    Bake(tool,grip);
                    Tube(f*.07f,f*.31f,.024f);
                    Tube(f*.31f-u*.045f,f*.31f+u*.018f,.064f);
                    Tube(f*.31f-u*.092f,f*.31f-u*.042f,.039f);
                    Bake(tool,alloy);
                    Tube(f*.044f,f*.066f,.046f);
                    Bake(tool,accent);
                    break;
            }
            tool.gameObject.SetActive(false);
            return tool;
        }

        /// <summary>Render-only copy of a town car for other sites.</summary>
        public static GameObject CreateCustomerCar(Transform parent) => InstantiateRealCarVisualClone(parent);

        private static GameObject InstantiateRealCarVisualClone(Transform parent)
        {
            GameObject source = null;
            if (AmbientTrafficManager.Instance != null)
            {
                source = AmbientTrafficManager.Instance.DrivableCarPrefab != null
                    ? AmbientTrafficManager.Instance.DrivableCarPrefab
                    : AmbientTrafficManager.Instance.TrafficVehiclePrefab;
            }
            if (source == null && PlayerModeController.Instance != null && PlayerModeController.Instance.PlayerSedan != null)
            {
                source = PlayerModeController.Instance.PlayerSedan.gameObject;
            }
            if (source == null) return null;

            // Only copy the render hierarchy. No controller Awake, physics or audio side effects.
            GameObject clone = new GameObject("CustomerSedanModel");
            clone.transform.SetParent(parent,false);
            CopyCarVisuals(source.transform,clone.transform);
            return clone;
        }

        private static void CopyCarVisuals(Transform source, Transform target)
        {
            if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer))
            {
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer copy = target.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.enabled = renderer.enabled;
            }
            for (int i=0;i<source.childCount;i++)
            {
                Transform child = source.GetChild(i);
                if (child.name is "PlayerCustomUnderglow" or "WheelColliders" or "DirtSkin") continue;
                var node = new GameObject(child.name).transform;
                node.SetParent(target,false);
                node.SetLocalPositionAndRotation(child.localPosition,child.localRotation);
                node.localScale = child.localScale;
                node.gameObject.SetActive(child.gameObject.activeSelf);
                CopyCarVisuals(child,node);
            }
        }

        private Material MakePbrMat(string name, Color col, float smooth, string tex, Vector2 tile, string norm)
        {
            Material m = MakeColorMat(col, smooth);
            m.name = name;
            Texture2D t = string.IsNullOrEmpty(tex) ? null : Resources.Load<Texture2D>("OurWorldTheme/Textures/" + tex);
            if (t != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tile); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", tile); }
            }
            Texture2D n = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + norm);
            if (n != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", n);
                m.SetTextureScale("_BumpMap", tile);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.55f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        private Material MakeColorMat(Color col, float smooth = 0.25f)
        {
            Material m = new Material(_litShader) { color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            _owned.Add(m);
            return m;
        }
    }
}
