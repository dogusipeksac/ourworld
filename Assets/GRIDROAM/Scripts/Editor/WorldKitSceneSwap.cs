using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.Editor
{
    /// <summary>
    /// Replaces world models with their WorldKit version when a scene enters play mode or is built.
    /// A kit model named like an existing FBX (Resources/WorldKit/X.fbx for X.fbx) takes its exact place;
    /// object names, colliders, scripts and the scene file itself stay untouched, so removing the kit file restores the original.
    /// </summary>
    public sealed class WorldKitSceneSwap : IProcessSceneWithReport
    {
        public int callbackOrder => 40;

        private sealed class Source
        {
            public GameObject Kit;
            public float Scale = 1f;
            public readonly Dictionary<Mesh, Matrix4x4> Parts = new Dictionary<Mesh, Matrix4x4>();
        }

        /// <summary>
        /// Legacy FBXs whose superior WorldKit replacement lives under a different canonical name.
        /// Scales preserve the legacy collider footprint and height when swapped into existing scenes.
        /// (Sultanbeyli_StreetLamp and Sultanbeyli_HighVoltagePylon are intentionally handled at runtime
        /// by LegacyModelSwap to preserve NightLight hooks and power-line relocation.)
        /// </summary>
        private static readonly Dictionary<string, (string KitName, float Scale)> LegacyAliases =
            new Dictionary<string, (string, float)>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "Istanbul_GalataTower",          ("Land_GalataTower",    0.74f) },
                { "Istanbul_KizKulesi",            ("Land_KizKulesi",      0.68f) },
                { "Istanbul_Mosque",               ("Land_BlueMosque",     0.62f) },
                { "Istanbul_BosphorusBridgeTower", ("Land_BosphorusPylon", 0.80f) },
                { "Street_ManholeCover",           ("Road_ManholeCover",   1.00f) },
                { "Street_StormDrain",             ("Road_StormDrain",     1.00f) },
                // PolyHaven photoreal prop scans superseded by native WorldKit street furniture (Sheet 19).
                { "flood_lights_1k",               ("Work_FloodLight",     1.00f) },
                { "metal_trash_can_1k",            ("Street_TrashCan",     1.00f) },
                { "painted_wooden_bench_1k",       ("Prop_Bench",          0.85f) },
                { "street_lamp_01_1k",             ("Street_Lamp",         0.75f) },
            };

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!scene.path.Contains("GRIDROAM")) return;
            Swap(scene, out int models, out int parts);
            SwapBakedStands(scene, ref models, ref parts);
            StripLegacyHiddenTreeAndCharacterMeshes(scene, out int strippedTrees, out int strippedChars);
            Debug.Log($"[WorldKit] {scene.name}: {models} model instances replaced ({parts} old renderers removed; {strippedTrees} legacy trees & {strippedChars} legacy character meshes stripped).");
        }

        /// <summary>
        /// Strips hidden legacy Blender Tree_PlaneTree and Character_* meshes from the processed scene so they
        /// never ship in mobile builds or consume memory in Play Mode.
        /// - Tree_PlaneTree: keeps the empty BlenderPlaneTreeMesh transform so RealisticTreeUpgrader spawns TR_Cinar.
        /// - Character_*: strips all 14 MeshFilters while preserving Part_Chest's disabled MeshRenderer as a
        ///   zero-triangle shirt-color carrier for MixamoNpcSkin.ExtractExistingShirtColor.
        /// </summary>
        private static void StripLegacyHiddenTreeAndCharacterMeshes(Scene scene, out int strippedTrees, out int strippedChars)
        {
            strippedTrees = strippedChars = 0;
            var filters = new List<MeshFilter>();
            foreach (GameObject root in scene.GetRootGameObjects())
                filters.AddRange(root.GetComponentsInChildren<MeshFilter>(true));

            foreach (MeshFilter f in filters)
            {
                if (f == null || f.sharedMesh == null) continue;
                string path = AssetDatabase.GetAssetPath(f.sharedMesh);
                if (string.IsNullOrEmpty(path)) continue;

                if (path.EndsWith("/Tree_PlaneTree.fbx", System.StringComparison.OrdinalIgnoreCase))
                {
                    MeshRenderer mr = f.GetComponent<MeshRenderer>();
                    if (mr != null) Object.DestroyImmediate(mr);
                    Object.DestroyImmediate(f);
                    strippedTrees++;
                }
                else if (path.EndsWith("/Character_CasualMale.fbx", System.StringComparison.OrdinalIgnoreCase) ||
                         path.EndsWith("/Character_CasualFemale.fbx", System.StringComparison.OrdinalIgnoreCase) ||
                         path.EndsWith("/Character_Worker.fbx", System.StringComparison.OrdinalIgnoreCase))
                {
                    MeshRenderer mr = f.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        if (string.Equals(f.gameObject.name, "Part_Chest", System.StringComparison.Ordinal))
                            mr.enabled = false;
                        else
                            Object.DestroyImmediate(mr);
                    }
                    Object.DestroyImmediate(f);
                    strippedChars++;
                }
            }
        }

        private static Source Resolve(string path, Dictionary<string, Source> cache)
        {
            if (cache.TryGetValue(path, out Source s)) return s;
            if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && !path.StartsWith(WorldKitPostprocessor.Folder))
            {
                string baseName = Path.GetFileNameWithoutExtension(path);
                string kitName = baseName;
                float scale = 1f;
                GameObject kit = AssetDatabase.LoadAssetAtPath<GameObject>(WorldKitPostprocessor.Folder + kitName + ".fbx");
                if (kit == null && LegacyAliases.TryGetValue(baseName, out var alias))
                {
                    kitName = alias.KitName;
                    scale = alias.Scale;
                    kit = AssetDatabase.LoadAssetAtPath<GameObject>(WorldKitPostprocessor.Folder + kitName + ".fbx");
                }
                GameObject old = kit != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
                if (old != null)
                {
                    s = new Source { Kit = kit, Scale = scale };
                    // A single-object FBX keeps its axis conversion on the root itself, so measure from the asset origin.
                    foreach (MeshFilter f in old.GetComponentsInChildren<MeshFilter>(true))
                        if (f.sharedMesh != null) s.Parts[f.sharedMesh] = f.transform.localToWorldMatrix;
                }
            }
            cache[path] = s;
            return s;
        }

        private sealed class Group
        {
            public Source Src; public Transform Host; public Matrix4x4 World; public int Votes, Layer; public bool Hidden;
        }

        public static void Swap(Scene scene, out int models, out int parts)
        {
            models = parts = 0;
            var cache = new Dictionary<string, Source>();
            var groups = new Dictionary<string, List<Group>>();
            var olds = new List<MeshFilter>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh mesh = f.sharedMesh;
                    string path = mesh != null ? AssetDatabase.GetAssetPath(mesh) : null;
                    if (string.IsNullOrEmpty(path)) continue;
                    Source s = Resolve(path, cache);
                    if (s == null || !s.Parts.TryGetValue(mesh, out Matrix4x4 part)) continue;
                    olds.Add(f);
                    MeshRenderer mr = f.GetComponent<MeshRenderer>();
                    Transform host = s.Parts.Count == 1 ? f.transform : f.transform.parent;
                    Matrix4x4 world = f.transform.localToWorldMatrix * part.inverse;
                    string key = path + "|" + host.GetInstanceID();
                    if (!groups.TryGetValue(key, out List<Group> list)) groups[key] = list = new List<Group>();
                    Group g = list.Find(o => Near(o.World, world));
                    if (g == null) list.Add(g = new Group { Src = s, Host = host, World = world, Layer = f.gameObject.layer, Hidden = true });
                    g.Votes++;
                    if (mr == null || mr.enabled) g.Hidden = false;
                }
            }
            var balconies = new List<GameObject>();
            foreach (List<Group> list in groups.Values)
            {
                // Some unpacked models carry parts that were nudged by hand: the model stands where its host stands.
                Group atHost = list.Find(o => Near(o.World, o.Host.localToWorldMatrix));
                int need = 0; foreach (Group g in list) need = Mathf.Max(need, g.Votes);
                foreach (Group g in list)
                {
                    if (atHost != null ? g != atHost : g.Votes * 2 < need) continue;
                    if (g.Src.Parts.Count > 1 && g.Host != null && g.Host.TryGetComponent(out LODGroup staleLod))
                        Object.DestroyImmediate(staleLod);
                    GameObject go = Object.Instantiate(g.Src.Kit, g.Host, false);
                    go.name = "WK_" + g.Src.Kit.name;
                    Matrix4x4 local = g.Host.worldToLocalMatrix * g.World;
                    go.transform.localPosition = local.GetColumn(3);
                    go.transform.localRotation = local.rotation;
                    go.transform.localScale = local.lossyScale * g.Src.Scale;
                    foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = g.Layer;
                    if (g.Hidden) foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
                    models++;
                    DropOldBox(g.Host, go);
                    if (g.Src.Kit.name.Contains("_Balcony_")) balconies.Add(go);
                    HideWindowGrids(g.Host);
                    if (g.Src.Parts.Count == 1 && g.Host.parent != null) HideWindowGrids(g.Host.parent);
                }
            }
            foreach (GameObject b in balconies) MountOnWall(b);
            foreach (MeshFilter f in olds)
            {
                parts++;
                GameObject g = f.gameObject;
                MeshRenderer mr = f.GetComponent<MeshRenderer>();
                if (mr != null) Object.DestroyImmediate(mr);
                Object.DestroyImmediate(f);
                if (g.transform.childCount == 0 && g.GetComponents<Component>().Length == 1) Object.DestroyImmediate(g);
            }
        }

        /// <summary>
        /// Buildings stood in one box measured on the model they had first. Where that box does not fit the model of today
        /// (turned by 90 degrees, wider than the walls) it was an invisible wall beside the house: it goes, and the boxes
        /// measured from the new shape take its place.
        /// </summary>
        private static void DropOldBox(Transform host, GameObject kit)
        {
            string model = kit.name.Substring(3);
            if (OurWorld.World.WorldKit.CollisionBoxes(model).Length == 0) return;
            Bounds seen = default; bool any = false;
            foreach (MeshRenderer r in kit.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.EndsWith("_LOD0")) { if (any) seen.Encapsulate(r.bounds); else seen = r.bounds; any = true; }
            if (!any || Mathf.Min(seen.size.x, seen.size.z) < 4f || seen.size.y < 3f) return;
            Transform t = host;
            for (int up = 0; up < 3 && t != null; up++, t = t.parent)
            {
                BoxCollider only = null; int solid = 0;
                foreach (Collider c in t.GetComponents<Collider>()) if (!c.isTrigger && c.enabled) { solid++; only = c as BoxCollider; }
                if (solid == 0) continue;
                if (solid > 1 || only == null) return; // walk-in houses have a wall each
                Vector3 e = Vector3.Scale(only.size, only.transform.lossyScale) * .5f, x = only.transform.right * e.x, y = only.transform.up * e.y, z = only.transform.forward * e.z;
                Vector3 half = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
                Bounds box = new Bounds(only.transform.TransformPoint(only.center), half * 2f); // Collider.bounds is empty while a scene is processed
                Vector3 lo = Vector3.Max(box.min, seen.min), hi = Vector3.Min(box.max, seen.max);
                float share = Mathf.Max(0f, hi.x - lo.x) * Mathf.Max(0f, hi.z - lo.z) / (seen.size.x * seen.size.z);
                float beyond = Mathf.Max(Mathf.Max(seen.min.x - box.min.x, box.max.x - seen.max.x), Mathf.Max(seen.min.z - box.min.z, box.max.z - seen.max.z));
                if (beyond < .3f && (share > .8f || share < .5f)) return; // fits, or only a core well inside
                Debug.Log($"[WorldKit] old box of {t.name} dropped for {model}: {beyond:0.0} m beyond the walls, {share:P0} of the footprint");
                // At once, not in the first seconds of the game: things that look for a free place then would take the house for one.
                if (OurWorld.World.WorldKit.AddShapeColliders(kit, model)) Object.DestroyImmediate(only);
                return;
            }
        }

        /// <summary>Small stands the scene generator assembled from boxes: object-name prefix, kit model, yaw, size.</summary>
        private static readonly (string Prefix, string Model, float Yaw, Vector3 Size)[] BakedStands =
        {
            ("Vendor_", "Prop_VendorStall", 0f, Vector3.one),
            ("StreetSign_", "Prop_StreetSign", 0f, Vector3.one),
            ("NoticeBoardStand", "Prop_NoticeBoard", 0f, Vector3.one),
            ("Pool_SunLounger_", "Prop_Lounger", 0f, Vector3.one),
            ("Pool_Umbrella_", "Prop_Umbrella", 0f, new Vector3(1.08f, 1.08f, 1.08f)),
            ("Pool_LifeguardTower", "Prop_Lifeguard", 0f, Vector3.one),
            ("Atelier_Easel_Main", "Interior_ArtEasel", 0f, Vector3.one),
            ("Atelier_Easel_Small", "Interior_ArtEasel", 0f, new Vector3(0.88f, 0.88f, 0.88f)),
            ("AcousticPiano", "Interior_AcousticPiano", 0f, Vector3.one),
            ("Atelier_Rug", "Interior_TurkishRugKilim", 0f, new Vector3(1.12f, 1f, 1.15f)),
            ("Atelier_Workbench", "Interior_StudyDesk", 0f, Vector3.one)
        };

        private static void SwapBakedStands(Scene scene, ref int models, ref int parts)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform host in root.GetComponentsInChildren<Transform>(true))
                    if (host != null && host.name == "ExteriorRoofAndDetails") DressHome(host, ref models, ref parts);
                    else if (host != null && host.name == "Pool_ArchBeam") DressPoolGate(host, ref models, ref parts);
                    else if (host != null && host.name == "HzOsmanCamii_Sanctuary") DropOldPulpits(host);
                    else foreach (var stand in BakedStands)
                    {
                        if (host == null || !host.name.StartsWith(stand.Prefix)) continue;
                        GameObject kit = AssetDatabase.LoadAssetAtPath<GameObject>(WorldKitPostprocessor.Folder + stand.Model + ".fbx");
                        if (kit == null) continue;
                        uint accent = 0u; int removed = 0;
                        for (int i = host.childCount - 1; i >= 0; i--)
                        {
                            Transform c = host.GetChild(i);
                            if (host.name == "AcousticPiano" && c.name == "PianoBench")
                            {
                                for (int j = c.childCount - 1; j >= 0; j--)
                                {
                                    Transform sub = c.GetChild(j);
                                    if (sub.TryGetComponent(out MeshRenderer sr)) { Object.DestroyImmediate(sr); removed++; }
                                    if (sub.TryGetComponent(out MeshFilter sf)) Object.DestroyImmediate(sf);
                                }
                            }
                            if (!c.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || !c.TryGetComponent(out MeshRenderer r) || c.GetComponent<TextMesh>() != null) continue;
                            if (f.sharedMesh.name != "Cube" && f.sharedMesh.name != "Cylinder" && f.sharedMesh.name != "Sphere") continue;
                            if (c.name == "CanopyAwning" || c.name == "Canopy" || c.name == "Cushion") accent = AccentOf(r.sharedMaterial);
                            Object.DestroyImmediate(r); Object.DestroyImmediate(f); removed++;
                            if (c.childCount == 0 && c.GetComponents<Component>().Length == 1) Object.DestroyImmediate(c.gameObject);
                        }
                        if (removed == 0) continue;
                        GameObject go = Object.Instantiate(kit, host, false);
                        go.name = "WK_" + stand.Model;
                        go.transform.localRotation = Quaternion.Euler(0f, stand.Yaw + 180f, 0f) * kit.transform.localRotation;
                        go.transform.localPosition = Vector3.zero;
                        go.transform.localScale = stand.Size;
                        if (accent != 0u) go.AddComponent<OurWorld.World.WorldKitTint>().value = accent;
                        models++; parts += removed;
                    }
        }

        /// <summary>The minber and the preacher's seat stand elsewhere in the new mosque and bring their own boxes.</summary>
        private static void DropOldPulpits(Transform mosque)
        {
            foreach (BoxCollider b in mosque.GetComponents<BoxCollider>())
                if (!b.isTrigger && Mathf.Abs(b.center.z + 4.8f) < .05f && b.size.x < 1.2f) Object.DestroyImmediate(b);
        }

        private static GameObject PlaceKit(string model, Transform host, Vector3 at, float yaw, Vector3 size)
        {
            GameObject kit = AssetDatabase.LoadAssetAtPath<GameObject>(WorldKitPostprocessor.Folder + model + ".fbx");
            if (kit == null) return null;
            GameObject go = Object.Instantiate(kit, host, false);
            go.name = "WK_" + model;
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f) * kit.transform.localRotation;
            go.transform.localScale = size;
            return go;
        }

        /// <summary>Walk-in houses: walls stay (the player paints them), roof, bay and windows come from the kit.</summary>
        private static void DressHome(Transform details, ref int models, ref int parts)
        {
            Transform walls = details.parent != null ? details.parent.Find("ExteriorWalls") : null;
            Transform back = walls != null ? walls.Find("ExtWall_Back") : null, south = walls != null ? walls.Find("ExtWall_South") : null;
            if (back == null || south == null || !back.TryGetComponent(out MeshFilter bf) || !south.TryGetComponent(out MeshFilter sf)) return;
            Vector3 bs = Vector3.Scale(bf.sharedMesh.bounds.size, back.localScale), ss = Vector3.Scale(sf.sharedMesh.bounds.size, south.localScale);
            if (PlaceKit("Home_Dress", details, Vector3.zero, 90f, new Vector3(bs.z / 11f, bs.y / 6.1f, (ss.x + 0.36f) / 10f)) == null) return;
            models++;
            foreach (Transform c in details)
            {
                string n = c.name;
                if (!n.StartsWith("Roof_") && !n.StartsWith("Istanbul_Cumba") && !n.StartsWith("Win_") && !n.StartsWith("WinSill_") && n != "Chimney") continue;
                foreach (MeshRenderer r in c.GetComponentsInChildren<MeshRenderer>(true)) { r.enabled = false; parts++; }
            }
        }

        private static void DressPoolGate(Transform beam, ref int models, ref int parts)
        {
            Transform pool = beam.parent, l = pool != null ? pool.Find("Pool_ArchPostL") : null, r = pool != null ? pool.Find("Pool_ArchPostR") : null;
            if (l == null || r == null) return;
            Vector3 at = pool.InverseTransformPoint((l.position + r.position) * 0.5f);
            if (PlaceKit("Pool_Gate", pool, at - Vector3.up * 1.45f, 0f, Vector3.one) == null) return;
            models++;
            foreach (Transform t in new[] { beam, l, r }) if (t.TryGetComponent(out MeshRenderer m)) { m.enabled = false; parts++; }
            if (PlaceKit("Pool_Deck", pool, Vector3.zero, 0f, Vector3.one) == null) return;
            models++;
            string[] old = { "Pool_Deck", "Pool_Coping", "Pool_ExtStep_", "Pool_ExtRailPost", "Pool_DiveBase_", "Pool_DiveTop_", "Pool_Ladder_" };
            foreach (Transform t in pool)
                foreach (string n in old)
                    if (t.name.StartsWith(n)) foreach (MeshRenderer m in t.GetComponentsInChildren<MeshRenderer>(true)) { m.enabled = false; parts++; }
        }

        private static uint AccentOf(Material m)
        {
            if (m == null) return 0u;
            string n = m.name;
            int named = n.Contains("Terracotta") || n.Contains("Red") || n.Contains("Crimson") ? 0 : n.Contains("Navy") || n.Contains("Blue") ? 1 : n.Contains("Green") ? 2
                : n.Contains("Teal") ? 5 : n.Contains("Cream") || n.Contains("Yellow") || n.Contains("Orange") ? 3 : -1;
            return named >= 0 ? OurWorld.World.WorldKit.Accent(named) : OurWorld.World.WorldKit.AccentOf(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color);
        }

        /// <summary>
        /// Balconies were mounted by hand on the old side walls. The kit walls can stand a little further out,
        /// so the balcony is moved straight out (or in) until its back touches the wall of its own building.
        /// </summary>
        private static void MountOnWall(GameObject balcony)
        {
            Transform t = balcony.transform, building = t.parent;
            MeshFilter wall = null;
            for (int up = 0; up < 5 && building != null && wall == null; up++, building = building.parent)
                foreach (MeshFilter f in building.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!f.name.EndsWith("_LOD0") || f.name.Contains("_Balcony_") || !(f.name.StartsWith("Hamidiye_") || f.name.StartsWith("Sultanbeyli_")) || f.sharedMesh.bounds.size.magnitude < 5f) continue;
                    wall = f; break;
                }
            if (wall == null) return;
            Bounds b = default; bool first = true;
            foreach (MeshRenderer r in balcony.GetComponentsInChildren<MeshRenderer>(true)) { if (first) b = r.bounds; else b.Encapsulate(r.bounds); first = false; }
            Vector3 outward = b.center - t.position; outward.y = 0f;
            outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z) ? new Vector3(Mathf.Sign(outward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(outward.z));
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            MeshCollider probe = wall.gameObject.AddComponent<MeshCollider>();
            probe.sharedMesh = wall.sharedMesh;
            Physics.SyncTransforms();
            float best = float.MaxValue;
            for (int i = -2; i <= 2; i++)
                for (int h = 0; h < 3; h++)
                {
                    Vector3 from = t.position + along * (i * 0.55f) + Vector3.up * (0.15f + h * 0.8f) + outward * 3f;
                    if (probe.Raycast(new Ray(from, -outward), out RaycastHit hit, 5f)) best = Mathf.Min(best, hit.distance);
                }
            Object.DestroyImmediate(probe);
            if (best < 5f) t.position += outward * (3f - best);
        }

        private static bool Near(Matrix4x4 a, Matrix4x4 b)
        {
            for (int c = 0; c < 4; c++) if (((Vector3)(a.GetColumn(c) - b.GetColumn(c))).sqrMagnitude > (c == 3 ? .01f : .0025f)) return false;
            return true;
        }

        /// <summary>The old blank side walls were patched with overlay window grids; kit buildings have real side windows.</summary>
        private static void HideWindowGrids(Transform building)
        {
            foreach (Transform t in building)
                if (t.name.Contains("_WinE") || t.name.Contains("_WinW") || t.name.Contains("_VitrinFront"))
                    foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
        }

        /// <summary>Batch check: every kit model that replaces an FBX must keep its bounds (placement, colliders, doors).</summary>
        [MenuItem("OurWorld/Art/Verify WorldKit Bounds")]
        public static void VerifyBounds()
        {
            WorldKitPostprocessor.EnsureMaterial();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { WorldKitPostprocessor.Folder.TrimEnd('/') }))
            {
                string kitPath = AssetDatabase.GUIDToAssetPath(guid), name = Path.GetFileNameWithoutExtension(kitPath);
                GameObject kit = AssetDatabase.LoadAssetAtPath<GameObject>(kitPath);
                Bounds a = Measure(kit); int t0 = Tris(kit, true), all = Tris(kit, false);
                Bounds mb = kit.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds; mb.Expand(.12f); bool fits = true;
                foreach (Bounds box in OurWorld.World.WorldKit.CollisionBoxes(name)) fits &= mb.Contains(new Vector3(box.min.x, mb.center.y, box.min.z)) && mb.Contains(new Vector3(box.max.x, mb.center.y, box.max.z));
                if (!fits) Debug.Log($"[WKB] COLLIDER {name} boxes leave the mesh");
                string old = null;
                foreach (string g in AssetDatabase.FindAssets(name + " t:Model"))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (p != kitPath && Path.GetFileNameWithoutExtension(p) == name) old = p;
                }
                if (old == null) { Debug.Log($"[WKB] {name} new tris={t0} all={all} min={a.min:F2} max={a.max:F2}"); continue; }
                GameObject og = AssetDatabase.LoadAssetAtPath<GameObject>(old);
                Bounds b = Measure(og);
                float d = Mathf.Max((a.min - b.min).magnitude, (a.max - b.max).magnitude);
                Debug.Log($"[WKB] {(d > 1.2f ? "DIFF" : "ok")} {name} tris {Tris(og, false)}->{t0} old={b.min:F2}/{b.max:F2} new={a.min:F2}/{a.max:F2}");
            }
        }

        private static int Tris(GameObject g, bool firstLod)
        {
            int n = 0;
            foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true)) if (!firstLod || f.name.EndsWith("_LOD0") || !f.name.Contains("_LOD")) n += (int)(f.sharedMesh.GetIndexCount(0) / 3 + (f.sharedMesh.subMeshCount > 1 ? Rest(f.sharedMesh) : 0));
            return n;
        }

        private static long Rest(Mesh m) { long n = 0; for (int i = 1; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }

        private static Bounds Measure(GameObject g)
        {
            Bounds b = default; bool first = true;
            foreach (MeshFilter f in g.GetComponentsInChildren<MeshFilter>(true))
            {
                Bounds m = f.sharedMesh.bounds; Matrix4x4 l = f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = l.MultiplyPoint3x4(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                    if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }
    }
}
