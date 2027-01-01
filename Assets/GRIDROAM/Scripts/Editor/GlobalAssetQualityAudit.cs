#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Tools > GRIDROAM > Art Direction > Global Asset Quality Audit.
    /// Measures what a script can measure: broken links, budgets, texel density, leftovers made of primitives. It never scores beauty:
    /// whatever needs an eye (few triangles, odd density, a visible primitive) goes to a separate "look at it" list.
    /// The scene part reads the open scene; run it in play mode to include everything the builders create at run time.
    /// Batch: -executeMethod OurWorld.EditorTools.GlobalAssetQualityAudit.RunBatch (assets only). Report: Logs/ArtDirection/.
    /// </summary>
    public sealed class GlobalAssetQualityAudit : EditorWindow
    {
        public enum Level { Error, MobileRisk, Warning, LookAtIt }

        public struct Finding
        {
            public Level Level; public string Check, Name, Path, Detail; public UnityEngine.Object Target;
        }

        private const string Root = "Assets/GRIDROAM";
        private const string OutDir = "Logs/ArtDirection";
        private const int TrisNeedLod = 2500, TrisTooMany = 20000, MaxMobileTexture = 1024, MaxSlots = 4;
        private const float DensityLow = 48f, DensityHigh = 2400f; // texture pixels per metre

        private static readonly string[] HelperWords = { "collider", "trigger", "helper", "debug", "marker", "beacon", "halo", "pool", "glow", "vfx", "particle", "decal", "shadow", "water", "ray", "cone" };
        private static readonly string[] PlaceholderWords = { "placeholder", "fallback", "temp_", "todo", "dummy", "greybox", "graybox" };

        private List<Finding> _found = new List<Finding>();
        private Vector2 _scroll;
        private int _filter = -1;

        [MenuItem("Tools/GRIDROAM/Art Direction/Global Asset Quality Audit")]
        private static void Open()
        {
            var w = GetWindow<GlobalAssetQualityAudit>("Art Quality Audit");
            w.minSize = new Vector2(720f, 420f);
            w.Show();
        }

        public static void RunBatch()
        {
            List<Finding> f = AuditAssets();
            f.AddRange(AuditScene());
            Debug.Log("[ArtQualityAudit] " + Write(f));
            EditorApplication.Exit(0);
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Counts broken links, budgets and leftovers. It does not judge beauty: the last group needs your eye.\n" +
                                    "Scene check: enter play mode first, most of the city is built at run time.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Check assets", GUILayout.Height(26f))) Show(AuditAssets());
                if (GUILayout.Button(Application.isPlaying ? "Check running scene" : "Check open scene", GUILayout.Height(26f))) Show(AuditScene());
                if (GUILayout.Button("Both", GUILayout.Height(26f))) { List<Finding> f = AuditAssets(); f.AddRange(AuditScene()); Show(f); }
            }
            string[] tabs = new[] { $"All ({_found.Count})" }.Concat(Enum.GetNames(typeof(Level)).Select((n, i) => $"{n} ({_found.Count(x => (int)x.Level == i)})")).ToArray();
            _filter = GUILayout.Toolbar(_filter + 1, tabs) - 1;
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            int shown = 0;
            foreach (Finding x in _found)
            {
                if (_filter >= 0 && (int)x.Level != _filter) continue;
                if (++shown > 400) { EditorGUILayout.LabelField("… the rest is in the report file"); break; }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Show", GUILayout.Width(48f)) && x.Target != null) { EditorGUIUtility.PingObject(x.Target); Selection.activeObject = x.Target; }
                    EditorGUILayout.LabelField(x.Check, GUILayout.Width(170f));
                    EditorGUILayout.LabelField(new GUIContent(x.Name, x.Path), GUILayout.Width(210f));
                    EditorGUILayout.LabelField(x.Detail);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void Show(List<Finding> f)
        {
            _found = f;
            ShowNotification(new GUIContent(Write(f)));
        }

        // ------------------------------------------------------------------ assets
        public static List<Finding> AuditAssets()
        {
            var f = new List<Finding>();
            try
            {
                string[] models = AssetDatabase.FindAssets("t:Model", new[] { Root });
                for (int i = 0; i < models.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(models[i]);
                    if (i % 20 == 0 && !Application.isBatchMode) EditorUtility.DisplayProgressBar("Art audit", path, .5f * i / models.Length);
                    GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (go != null) Model(f, go, path);
                }
                Materials(f);
                Textures(f);
            }
            finally { EditorUtility.ClearProgressBar(); }
            return f;
        }

        private static void Model(List<Finding> f, GameObject go, string path)
        {
            LODGroup lod = go.GetComponentInChildren<LODGroup>(true);
            var nearest = new HashSet<Renderer>(lod != null ? lod.GetLODs().Take(1).SelectMany(l => l.renderers) : go.GetComponentsInChildren<Renderer>(true));
            long tris = 0; int slots = 0; Bounds b = default; bool any = false;
            foreach (Renderer r in nearest)
            {
                Mesh m = MeshOf(r);
                if (m == null) continue;
                tris += Tris(m); slots += m.subMeshCount;
                Bounds q = r.bounds; if (any) b.Encapsulate(q); else { b = q; any = true; }
                Normals(f, m, path, go);
                foreach (Material mat in r.sharedMaterials) if (mat == null) { Add(f, Level.Warning, "Missing material", go.name, path, $"empty slot on {r.name}", go); break; }
            }
            if (!any) return;
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            bool skinned = go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            if (tris > TrisTooMany) Add(f, Level.MobileRisk, "Too many triangles", go.name, path, $"{tris} triangles at the nearest level", go);
            if (lod == null && tris > TrisNeedLod && !skinned) Add(f, Level.MobileRisk, "Missing LOD", go.name, path, $"{tris} triangles without an LOD group", go);
            if (slots > MaxSlots) Add(f, Level.MobileRisk, "Too many material slots", go.name, path, $"{slots} slots", go);
            if (size > 3f && tris < 60) Add(f, Level.LookAtIt, "Large model, little geometry", go.name, path, $"{size:0.0} m, {tris} triangles", go);
            if (size > 600f || size < .004f) Add(f, Level.Warning, "Abnormal size", go.name, path, $"{size:0.####} m", go);
        }

        private static void Normals(List<Finding> f, Mesh m, string path, UnityEngine.Object target)
        {
            if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal)) { Add(f, Level.Error, "Bad normals", m.name, path, "no normals", target); return; }
            using Mesh.MeshDataArray arr = MeshUtility.AcquireReadOnlyMeshData(m);
            using var n = new NativeArray<Vector3>(m.vertexCount, Allocator.Temp);
            arr[0].GetNormals(n);
            int bad = 0;
            for (int i = 0; i < n.Length; i++) { float q = n[i].sqrMagnitude; if (!(q > .5f && q < 1.5f)) bad++; }
            if (bad > 0) Add(f, Level.Error, "Bad normals", m.name, path, $"{bad} of {n.Length} are not unit length", target);
        }

        private static void Materials(List<Finding> f)
        {
            var same = new Dictionary<string, List<string>>();
            foreach (string id in AssetDatabase.FindAssets("t:Material", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                if (BadShader(m)) { Add(f, Level.Error, "Bad shader", m.name, path, m.shader == null ? "none" : m.shader.name, m); continue; }
                SerializedProperty tex = new SerializedObject(m).FindProperty("m_SavedProperties.m_TexEnvs");
                var key = new StringBuilder(m.shader.name).Append(m.renderQueue).Append(string.Join(";", m.shaderKeywords.OrderBy(k => k)));
                for (int i = 0; tex != null && i < tex.arraySize; i++)
                {
                    SerializedProperty e = tex.GetArrayElementAtIndex(i), t = e.FindPropertyRelative("second.m_Texture");
                    string prop = e.FindPropertyRelative("first").stringValue;
                    if (t.objectReferenceValue == null && t.objectReferenceInstanceIDValue != 0 && m.HasProperty(prop)) Add(f, Level.Error, "Missing texture", m.name, path, prop, m);
                    if (m.HasProperty(prop)) key.Append(prop).Append(AssetDatabase.GetAssetPath(t.objectReferenceValue)).Append(m.GetTextureScale(prop));
                }
                for (int i = 0; i < m.shader.GetPropertyCount(); i++)
                {
                    string p = m.shader.GetPropertyName(i);
                    switch (m.shader.GetPropertyType(i))
                    {
                        case UnityEngine.Rendering.ShaderPropertyType.Color: key.Append((Color32)m.GetColor(p)); break;
                        case UnityEngine.Rendering.ShaderPropertyType.Float:
                        case UnityEngine.Rendering.ShaderPropertyType.Range: key.Append(m.GetFloat(p).ToString("F3", CultureInfo.InvariantCulture)); break;
                    }
                }
                string k2 = key.ToString();
                if (!same.TryGetValue(k2, out List<string> l)) same[k2] = l = new List<string>();
                l.Add(path);
            }
            foreach (List<string> l in same.Values.Where(v => v.Count > 1))
                Add(f, Level.Warning, "Duplicate material", Path.GetFileNameWithoutExtension(l[0]), l[0], $"{l.Count} equal: " + string.Join(", ", l.Skip(1).Take(4).Select(Path.GetFileNameWithoutExtension)), AssetDatabase.LoadMainAssetAtPath(l[0]));
        }

        private static void Textures(List<Finding> f)
        {
            foreach (string id in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                if (path.IndexOf("/Editor/", StringComparison.Ordinal) >= 0) continue;
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                TextureImporterPlatformSettings a = imp.GetPlatformTextureSettings("Android");
                int cap = a.overridden ? a.maxTextureSize : imp.maxTextureSize, real = Mathf.Min(cap, Mathf.Max(w, h));
                TextureImporterCompression c = a.overridden ? a.textureCompression : imp.textureCompression;
                var t = AssetDatabase.LoadMainAssetAtPath(path);
                bool ui = imp.textureType == TextureImporterType.Sprite || imp.textureType == TextureImporterType.GUI;
                if (real > MaxMobileTexture && !ui) Add(f, Level.MobileRisk, "Oversized texture", Path.GetFileName(path), path, $"{real} px on Android", t);
                if (c == TextureImporterCompression.Uncompressed && !(a.overridden && a.format.ToString().Contains("ASTC")) && real > 128) Add(f, Level.MobileRisk, "Uncompressed texture", Path.GetFileName(path), path, $"{real} px", t);
                if (!ui && !imp.mipmapEnabled && real > 256) Add(f, Level.LookAtIt, "No mipmaps", Path.GetFileName(path), path, "shimmers in the distance unless it is a lookup or UI image", t);
            }
        }

        // ------------------------------------------------------------------ scene
        public static List<Finding> AuditScene()
        {
            var f = new List<Finding>();
            var mats = new Dictionary<string, HashSet<Material>>(); var prims = new Dictionary<string, (int n, Renderer r)>();
            var density = new Dictionary<Mesh, float>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Mesh mesh = MeshOf(r);
                if (mesh == null || !r.enabled) continue;
                string path = PathOf(r.transform);
                bool helper = HelperWords.Any(w => r.name.ToLowerInvariant().Contains(w));
                bool clear = r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 2450;
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    Material m = r.sharedMaterials[i];
                    if (m == null) { Add(f, Level.Error, "Missing material", r.name, path, $"slot {i}", r.gameObject); continue; }
                    if (BadShader(m)) Add(f, Level.Error, "Bad shader", r.name, path, m.name, r.gameObject);
                    string fam = m.name.Replace(" (Instance)", "");
                    if (!mats.TryGetValue(fam, out HashSet<Material> set)) mats[fam] = set = new HashSet<Material>();
                    set.Add(m);
                }
                if (PlaceholderWords.Any((r.name + mesh.name).ToLowerInvariant().Contains)) Add(f, Level.LookAtIt, "Suspicious placeholder", r.name, path, mesh.name, r.gameObject);
                float size = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z);
                if (!helper && !clear && size > .25f && AssetDatabase.GetAssetPath(mesh).StartsWith("Library/unity default", StringComparison.Ordinal))
                {
                    string key = r.transform.parent != null ? PathOf(r.transform.parent) : path; // one line per object that is made of them
                    prims[key] = prims.TryGetValue(key, out var was) ? (was.n + 1, was.r) : (1, r);
                }
                Vector3 s = r.transform.lossyScale;
                if (s.x * s.y * s.z < 0f) Add(f, Level.Warning, "Abnormal scale", r.name, path, $"mirrored {s}", r.gameObject);
                else if (Mathf.Min(s.x, s.y, s.z) < 1e-4f) Add(f, Level.Warning, "Abnormal scale", r.name, path, $"flat {s}", r.gameObject);
                long tris = Tris(mesh);
                if (tris > TrisNeedLod && !(r is SkinnedMeshRenderer) && r.GetComponentInParent<LODGroup>(true) == null && r.gameObject.activeInHierarchy)
                    Add(f, Level.MobileRisk, "Missing LOD", r.name, path, $"{tris} triangles", r.gameObject);
                Density(f, r, mesh, path, density);
            }
            foreach (var p in prims.OrderByDescending(x => x.Value.n)) Add(f, Level.LookAtIt, "Visual primitive", p.Value.r.name, p.Key, $"{p.Value.n} Unity primitives", p.Value.r.gameObject);
            foreach (var m in mats.Where(x => x.Value.Count > 6).OrderByDescending(x => x.Value.Count)) Add(f, Level.MobileRisk, "Needless material copies", m.Key, "", $"{m.Value.Count} copies", m.Value.First());
            return f;
        }

        private static void Density(List<Finding> f, Renderer r, Mesh mesh, string path, Dictionary<Mesh, float> cache)
        {
            Material m = r.sharedMaterial;
            if (m == null || !m.HasProperty("_BaseMap") || !(m.GetTexture("_BaseMap") is Texture t) || t.width < 128 || r is SkinnedMeshRenderer || r.name.Contains("Billboard")) return;
            if (m.shader.name == "GRIDROAM/Ground" || m.shader.name == "GRIDROAM/WorldKit") return; // measured in world metres
            if (!cache.TryGetValue(mesh, out float ratio)) cache[mesh] = ratio = UvPerMetre(mesh);
            if (ratio <= 0f) return;
            Vector3 s = r.transform.lossyScale; float scale = Mathf.Pow(Mathf.Abs(s.x * s.y * s.z), 1f / 3f); Vector2 tile = m.GetTextureScale("_BaseMap");
            float d = ratio * Mathf.Sqrt(Mathf.Abs(tile.x * tile.y) * t.width * t.height) / Mathf.Max(1e-5f, scale);
            if ((d < DensityLow || d > DensityHigh) && r.bounds.size.magnitude > .6f) Add(f, Level.LookAtIt, "Texel density", r.name, path, $"{d:0} px per metre ({t.name})", r.gameObject);
        }

        /// <summary>Square root of UV area over surface area: how many texture repeats lie along one metre.</summary>
        private static float UvPerMetre(Mesh m)
        {
            if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) return 0f;
            using Mesh.MeshDataArray arr = MeshUtility.AcquireReadOnlyMeshData(m);
            Mesh.MeshData d = arr[0];
            using var p = new NativeArray<Vector3>(m.vertexCount, Allocator.Temp); using var uv = new NativeArray<Vector2>(m.vertexCount, Allocator.Temp);
            d.GetVertices(p); d.GetUVs(0, uv);
            double area = 0, tex = 0;
            for (int sub = 0; sub < d.subMeshCount; sub++)
            {
                if (d.GetSubMesh(sub).topology != MeshTopology.Triangles) continue;
                using var ix = new NativeArray<int>(d.GetSubMesh(sub).indexCount, Allocator.Temp);
                d.GetIndices(ix, sub);
                for (int i = 0; i + 2 < ix.Length; i += 3)
                {
                    area += Vector3.Cross(p[ix[i + 1]] - p[ix[i]], p[ix[i + 2]] - p[ix[i]]).magnitude;
                    Vector2 a = uv[ix[i + 1]] - uv[ix[i]], b = uv[ix[i + 2]] - uv[ix[i]];
                    tex += Mathf.Abs(a.x * b.y - a.y * b.x);
                }
            }
            return area > 1e-8 ? (float)Math.Sqrt(tex / area) : 0f;
        }

        // ------------------------------------------------------------------ shared
        private static bool BadShader(Material m) => m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(m.shader) || m.shader.name == "Standard" || m.shader.name.StartsWith("Legacy Shaders/", StringComparison.Ordinal);

        private static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r is MeshRenderer && r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null;

        private static long Tris(Mesh m)
        {
            long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) if (m.GetTopology(i) == MeshTopology.Triangles) n += m.GetIndexCount(i) / 3;
            return n;
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            for (t = t.parent; t != null; t = t.parent) s = t.name + "/" + s;
            return s;
        }

        private static void Add(List<Finding> f, Level level, string check, string name, string path, string detail, UnityEngine.Object target)
            => f.Add(new Finding { Level = level, Check = check, Name = name, Path = path, Detail = detail, Target = target });

        /// <summary>Writes the CSV and a short summary; returns one line for the console.</summary>
        public static string Write(List<Finding> f)
        {
            Directory.CreateDirectory(OutDir);
            string Q(string s) => "\"" + (s ?? "").Replace("\"", "'").Replace("\n", " ") + "\"";
            var csv = new StringBuilder("level,check,name,path,detail\n");
            foreach (Finding x in f.OrderBy(x => x.Level).ThenBy(x => x.Check)) csv.AppendLine(string.Join(",", x.Level, Q(x.Check), Q(x.Name), Q(x.Path), Q(x.Detail)));
            File.WriteAllText(Path.Combine(OutDir, "asset_quality_audit.csv"), csv.ToString());
            var md = new StringBuilder($"# Global Asset Quality Audit\n\n{DateTime.Now:yyyy-MM-dd HH:mm}, {(Application.isPlaying ? "running scene" : "open scene / assets")}. LookAtIt rows are questions for a person, not faults.\n\n| Level | Check | Count |\n|---|---|---|\n");
            foreach (var g in f.GroupBy(x => (x.Level, x.Check)).OrderBy(g => g.Key.Level).ThenByDescending(g => g.Count())) md.AppendLine($"| {g.Key.Level} | {g.Key.Check} | {g.Count()} |");
            File.WriteAllText(Path.Combine(OutDir, "asset_quality_audit.md"), md.ToString());
            return string.Join(", ", Enum.GetValues(typeof(Level)).Cast<Level>().Select(l => $"{l} {f.Count(x => x.Level == l)}")) + $" → {OutDir}/asset_quality_audit.csv";
        }
    }
}
#endif
