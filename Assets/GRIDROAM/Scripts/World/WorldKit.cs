using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Loader for the shared WorldKit model library (Resources/WorldKit/*.fbx).
    /// Every kit model uses one material, so any number of them stays in a single SRP batch;
    /// wall and joinery colours vary per renderer through the shader user value instead of new materials.
    /// </summary>
    public static class WorldKit
    {
        public const string Root = "WorldKit/";

        private static readonly Dictionary<string, GameObject> Cache = new Dictionary<string, GameObject>(128);
        private static readonly Quaternion Front = Quaternion.Euler(0f, 180f, 0f); // the FBX front is -Z
        private static readonly int NightId = Shader.PropertyToID("_WorldKitNight");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        public static void SetNight(float night) => Shader.SetGlobalFloat(NightId, night);

        public static GameObject Load(string model)
        {
            if (!Cache.TryGetValue(model, out GameObject prefab) || prefab == null)
            {
                prefab = Resources.Load<GameObject>(Root + model);
                Cache[model] = prefab;
                if (prefab == null) Debug.LogWarning("[WorldKit] model not found: " + model);
            }
            return prefab;
        }

        /// <summary>True when the object is, or carries, a WorldKit model.</summary>
        public static bool IsKit(GameObject go)
        {
            MeshRenderer r = go.GetComponentInChildren<MeshRenderer>(true);
            return IsKit(r);
        }

        public static bool IsKit(MeshRenderer r) => r != null && r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("WK_Shared", System.StringComparison.Ordinal);

        public static bool Has(string model) => Load(model) != null;

        /// <summary>Places a kit model in the local space of <paramref name="parent"/>. Its front faces local +Z.</summary>
        public static GameObject Place(string model, Transform parent, Vector3 localPos, Quaternion localRot, Vector3? scale = null, uint tint = 0u, bool shadows = true, string name = null)
        {
            GameObject prefab = Load(model);
            if (prefab == null) return null;
            GameObject go = Object.Instantiate(prefab, parent, false);
            go.name = name ?? model;
            Transform t = go.transform;
            t.localPosition = localPos;
            t.localRotation = localRot * Front * prefab.transform.localRotation; // a one-piece FBX carries its axis turn on the root
            t.localScale = scale ?? Vector3.one;
            if (tint != 0u || !shadows)
            {
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (tint != 0u) r.SetShaderUserValue(tint);
                    if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            return go;
        }

        /// <summary>Packs a wall colour and one of the eight joinery accents (0..7) for the kit shader.</summary>
        public static uint Tint(Color32 wall, int accent = 0)
        {
            return wall.r | ((uint)wall.g << 8) | ((uint)wall.b << 16) | ((uint)(8 + (accent & 7)) << 24);
        }

        public static GameObject Place(string model, Transform parent, Vector3 localPos, float yaw = 0f, uint tint = 0u, Vector3? scale = null, bool shadows = true, string name = null)
            => Place(model, parent, localPos, Quaternion.Euler(0f, yaw, 0f), scale, tint, shadows, name);

        /// <summary>Only a joinery / fabric accent (0..7); the wall keeps the colour of the model.</summary>
        public static uint Accent(int accent) => (uint)(16 + (accent & 7)) << 24;

        /// <summary>Recolours the joinery / fabric slot of kit renderers already in the scene.</summary>
        public static void SetAccent(GameObject go, int accent)
        {
            if (go == null) return;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (IsKit(r)) r.SetShaderUserValue(Accent(accent));
        }

        // Same order as kAccent in WorldKit.shader (linear values there).
        private static readonly Color[] Accents =
        {
            new Color(.81f, .38f, .35f), new Color(.35f, .53f, .68f), new Color(.33f, .58f, .48f), new Color(.87f, .70f, .35f),
            new Color(.58f, .45f, .33f), new Color(.31f, .61f, .63f), new Color(.64f, .33f, .45f), new Color(.38f, .40f, .42f)
        };

        /// <summary>The kit accent whose hue is closest to a colour of the old look.</summary>
        public static uint AccentOf(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < .18f || v < .12f) return Accent(7);
            int best = 0; float min = float.MaxValue;
            for (int i = 0; i < 7; i++)
            {
                if (i == 4) continue;
                Color.RGBToHSV(Accents[i], out float ah, out _, out _);
                float d = Mathf.Abs(Mathf.DeltaAngle(h * 360f, ah * 360f));
                if (d < min) { min = d; best = i; }
            }
            return Accent(best);
        }

        /// <summary>
        /// Gives a primitive with a collider or trigger the look of a kit model: its own renderer goes, collider and scripts stay.
        /// The position is in unscaled units below the pivot of the target.
        /// </summary>
        public static GameObject Dress(GameObject target, string model, float down, uint tint = 0u)
        {
            if (target == null || !Has(model)) return null;
            if (target.TryGetComponent(out MeshRenderer r)) Object.DestroyImmediate(r);
            Vector3 s = target.transform.localScale;
            return Place(model, target.transform, new Vector3(0f, -down / s.y, 0f), Quaternion.identity, new Vector3(1f / s.x, 1f / s.y, 1f / s.z), tint);
        }

        [System.Serializable] private sealed class BoxTable { public BoxRow[] m; }
        [System.Serializable] private sealed class BoxRow { public string n; public float[] b; public int s; }
        private static System.Collections.Generic.Dictionary<string, Bounds[]> _boxes;

        /// <summary>Simple collision boxes of a kit model in the space of its mesh (scripts/blender/worldkit/colliders.py).</summary>
        public static Bounds[] CollisionBoxes(string model)
        {
            if (_boxes == null)
            {
                _boxes = new System.Collections.Generic.Dictionary<string, Bounds[]>();
                TextAsset file = Resources.Load<TextAsset>(Root + "WK_Colliders");
                BoxTable table = file != null ? JsonUtility.FromJson<BoxTable>(file.text) : null;
                if (table != null && table.m != null)
                    foreach (BoxRow row in table.m)
                    {
                        var list = new Bounds[row.b.Length / 6];
                        // Blender x, y, z -> mesh x, z, y (checked against the mesh bounds of lopsided models: Dist_Goal, Interior_TvUnitVitrin).
                        for (int i = 0; i < list.Length; i++)
                            list[i] = new Bounds(new Vector3(row.b[i * 6], row.b[i * 6 + 2], row.b[i * 6 + 1]), new Vector3(row.b[i * 6 + 3], row.b[i * 6 + 5], row.b[i * 6 + 4]));
                        _boxes[row.n] = list; Treads[list] = row.s;
                    }
            }
            return _boxes.TryGetValue(model, out Bounds[] found) ? found : System.Array.Empty<Bounds>();
        }

        /// <summary>Boxes of the other imported models (scripts/blender/worldkit/mesh_boxes.py), already in mesh space. Null when unknown.</summary>
        public static Bounds[] MeshBoxes(Mesh mesh)
        {
            if (_meshBoxes == null)
            {
                _meshBoxes = new System.Collections.Generic.Dictionary<string, Bounds[]>();
                TextAsset file = Resources.Load<TextAsset>(Root + "Mesh_Colliders");
                BoxTable table = file != null ? JsonUtility.FromJson<BoxTable>(file.text) : null;
                if (table != null && table.m != null)
                    foreach (BoxRow row in table.m)
                    {
                        var list = new Bounds[row.b.Length / 6];
                        for (int i = 0; i < list.Length; i++)
                            list[i] = new Bounds(new Vector3(row.b[i * 6], row.b[i * 6 + 1], row.b[i * 6 + 2]), new Vector3(row.b[i * 6 + 3], row.b[i * 6 + 4], row.b[i * 6 + 5]));
                        _meshBoxes[row.n] = list; Treads[list] = row.s;
                    }
            }
            return _meshBoxes.TryGetValue(MeshKey(mesh), out Bounds[] found) ? found : null;
        }
        private static System.Collections.Generic.Dictionary<string, Bounds[]> _meshBoxes;
        private static readonly System.Collections.Generic.Dictionary<Bounds[], int> Treads = new System.Collections.Generic.Dictionary<Bounds[], int>();
        /// <summary>From this index on the boxes are stairs and platforms people walk on.</summary>
        public static int FirstTread(Bounds[] boxes) => boxes.Length - (Treads.TryGetValue(boxes, out int n) ? n : 0);
        public static string MeshKey(Mesh mesh) => mesh.name + "#" + mesh.vertexCount;

        /// <summary>Gives a placed kit model the boxes made from its real shape, so people can walk between its parts. False when it has none.</summary>
        public static bool AddShapeColliders(GameObject go, string model)
        {
            Bounds[] boxes = go != null ? CollisionBoxes(model) : System.Array.Empty<Bounds>();
            if (boxes.Length == 0) return false;
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || f.sharedMesh.name != model + "_LOD0") continue;
                if (f.gameObject.GetComponent<BoxCollider>() != null) return true;
                foreach (Bounds b in boxes)
                {
                    BoxCollider c = f.gameObject.AddComponent<BoxCollider>();
                    c.center = b.center; c.size = b.size;
                }
                return true;
            }
            return false;
        }

        /// <summary>Invisible collision box.</summary>
        public static BoxCollider Solid(string name, Transform parent, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.size = size;
            return c;
        }
    }
}
