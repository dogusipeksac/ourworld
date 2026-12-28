using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using F = OurWorld.Vehicle.CoachMesh.Finish;

namespace OurWorld.Vehicle
{
    /// <summary>
    /// Loads and caches Blender 5.3 authored Fleet FBX sub-meshes from Resources/Fleet/,
    /// supporting zero-allocation direct LOD lookup, bolt-on aero/luggage mesh merging,
    /// and exact wheel radius/width scaling + left/right concavity mirroring.
    /// </summary>
    internal static class FleetLibrary
    {
        public const float CarWheelRefRadius = 0.34f;
        public const float CarWheelRefWidth = 0.22f;
        public const float MotoWheelRefRadius = 0.324f;
        public const float MotoWheelRefWidth = 0.147f;
        public const float BikeWheelRefRadius = 0.344f;
        public const float BikeWheelRefWidth = 0.044f;

        static readonly Dictionary<string, Dictionary<(string prefix, int lod), List<(F finish, Mesh mesh)>>> Assets = new();

        public static void Clear() => Assets.Clear();

        static bool TryParseFinish(string token, out F finish)
        {
            switch (token)
            {
                case "Paint": finish = F.Paint; return true;
                case "Glass": finish = F.Glass; return true;
                case "Head": finish = F.Head; return true;
                case "Tail": finish = F.Tail; return true;
                case "Reverse": finish = F.Reverse; return true;
                case "Rim": finish = F.Rim; return true;
                case "Trim": finish = F.Trim; return true;
                case "Red": finish = F.Red; return true;
                case "Blue": finish = F.Blue; return true;
                default: finish = F.Trim; return false;
            }
        }

        static Dictionary<(string prefix, int lod), List<(F finish, Mesh mesh)>> GetAssetMap(string assetName)
        {
            if (Assets.TryGetValue(assetName, out var map) && map != null) return map;
            map = new Dictionary<(string prefix, int lod), List<(F finish, Mesh mesh)>>();
            GameObject prefab = Resources.Load<GameObject>("Fleet/" + assetName);
#if UNITY_EDITOR
            if (prefab)
            {
                var checkMf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (checkMf && checkMf.sharedMesh && (!checkMf.sharedMesh.isReadable || !checkMf.sharedMesh.name.Contains(" L")))
                {
                    UnityEditor.AssetDatabase.ImportAsset($"Assets/GRIDROAM/Resources/Fleet/{assetName}.fbx", UnityEditor.ImportAssetOptions.ForceUpdate);
                    prefab = Resources.Load<GameObject>("Fleet/" + assetName);
                }
            }
#endif
            if (!prefab)
            {
                Debug.LogError($"[FleetLibrary] Missing Resources/Fleet/{assetName}.fbx");
                return Assets[assetName] = map;
            }

            foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf || !mf.sharedMesh) continue;
                // Expected child name: <Prefix>_L<lod>_<Finish>
                string[] parts = mf.gameObject.name.Split('_');
                if (parts.Length < 3) continue;
                string prefix = parts[0];
                string lodStr = parts[1];
                string finStr = parts[2];
                if (lodStr.Length < 2 || lodStr[0] != 'L' || !int.TryParse(lodStr.Substring(1), out int lod)) continue;
                if (!TryParseFinish(finStr, out F finish)) continue;

                var key = (prefix, lod);
                if (!map.TryGetValue(key, out var list))
                    map[key] = list = new List<(F finish, Mesh mesh)>();
                list.Add((finish, mf.sharedMesh));
            }
            return Assets[assetName] = map;
        }

        public static List<(F finish, Mesh mesh)> BuildComposite(string assetName, int lod, string keyTag, params string[] prefixes)
        {
            var map = GetAssetMap(assetName);
            if (prefixes.Length == 1)
            {
                return map.TryGetValue((prefixes[0], lod), out var single)
                    ? new List<(F finish, Mesh mesh)>(single)
                    : new List<(F finish, Mesh mesh)>();
            }

            var grouped = new Dictionary<F, List<Mesh>>();
            foreach (string p in prefixes)
            {
                if (string.IsNullOrEmpty(p) || !map.TryGetValue((p, lod), out var entries)) continue;
                foreach (var (fin, m) in entries)
                {
                    if (!grouped.TryGetValue(fin, out var list))
                        grouped[fin] = list = new List<Mesh>();
                    list.Add(m);
                }
            }

            var result = new List<(F finish, Mesh mesh)>(grouped.Count);
            foreach (var kv in grouped)
            {
                if (kv.Value.Count == 1)
                    result.Add((kv.Key, kv.Value[0]));
                else
                    result.Add((kv.Key, MergeMeshes(kv.Value, $"{keyTag} L{lod} {kv.Key}")));
            }
            return result;
        }

        public static List<(F finish, Mesh mesh)> BuildTransformed(
            string assetName, string prefix, int lod, string keyTag, Vector3 scale, Vector3 offset)
        {
            var map = GetAssetMap(assetName);
            var result = new List<(F finish, Mesh mesh)>();
            if (!map.TryGetValue((prefix, lod), out var entries)) return result;

            bool isIdentity = (scale - Vector3.one).sqrMagnitude < 1e-7f && offset.sqrMagnitude < 1e-7f;
            if (isIdentity)
            {
                result.AddRange(entries);
                return result;
            }

            foreach (var (fin, src) in entries)
                result.Add((fin, TransformMesh(src, scale, offset, $"{keyTag} L{lod} {fin}")));
            return result;
        }

        static Mesh TransformMesh(Mesh src, Vector3 scale, Vector3 offset, string name)
        {
            Vector3[] sv = src.vertices;
            Vector3[] sn = src.normals;
            Color[] sc = src.colors;
            var suv = new List<Vector4>(sv.Length);
            src.GetUVs(0, suv);
            int[] st = src.triangles;

            int n = sv.Length;
            var dv = new Vector3[n];
            var dn = new Vector3[n];
            float invX = Mathf.Abs(scale.x) > 1e-5f ? 1f / scale.x : 1f;
            float invY = Mathf.Abs(scale.y) > 1e-5f ? 1f / scale.y : 1f;
            float invZ = Mathf.Abs(scale.z) > 1e-5f ? 1f / scale.z : 1f;

            for (int i = 0; i < n; i++)
            {
                dv[i] = Vector3.Scale(sv[i], scale) + offset;
                Vector3 nm = i < sn.Length ? new Vector3(sn[i].x * invX, sn[i].y * invY, sn[i].z * invZ) : Vector3.up;
                dn[i] = nm.sqrMagnitude > 1e-8f ? nm.normalized : Vector3.up;
            }

            bool flip = (scale.x * scale.y * scale.z) < 0f;
            var dt = new int[st.Length];
            Array.Copy(st, dt, st.Length);
            if (flip)
            {
                for (int i = 0; i + 2 < dt.Length; i += 3)
                    (dt[i + 1], dt[i + 2]) = (dt[i + 2], dt[i + 1]);
            }

            var dst = new Mesh { name = name };
            if (n > 65534) dst.indexFormat = IndexFormat.UInt32;
            dst.vertices = dv;
            dst.normals = dn;
            if (sc != null && sc.Length == n) dst.colors = sc;
            if (suv.Count == n) dst.SetUVs(0, suv);
            dst.triangles = dt;
            dst.RecalculateBounds();
            return dst;
        }

        static Mesh MergeMeshes(List<Mesh> list, string name)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var cols = new List<Color>();
            var uvs = new List<Vector4>();
            var tris = new List<int>();
            var tmpUv = new List<Vector4>();

            foreach (Mesh m in list)
            {
                if (!m) continue;
                int baseIdx = verts.Count;
                Vector3[] mv = m.vertices;
                Vector3[] mn = m.normals;
                Color[] mc = m.colors;
                tmpUv.Clear();
                m.GetUVs(0, tmpUv);
                int[] mt = m.triangles;

                verts.AddRange(mv);
                for (int i = 0; i < mv.Length; i++)
                {
                    Vector3 nrm = (mn != null && i < mn.Length && mn[i].sqrMagnitude > 1e-8f) ? mn[i].normalized : Vector3.up;
                    norms.Add(nrm);
                    cols.Add(mc != null && i < mc.Length ? mc[i] : Color.white);
                    uvs.Add(i < tmpUv.Count ? tmpUv[i] : new Vector4(1f, 1f, 0f, 0f));
                }
                for (int i = 0; i < mt.Length; i++)
                    tris.Add(baseIdx + mt[i]);
            }

            var dst = new Mesh { name = name };
            if (verts.Count > 65534) dst.indexFormat = IndexFormat.UInt32;
            dst.SetVertices(verts);
            dst.SetNormals(norms);
            dst.SetColors(cols);
            dst.SetUVs(0, uvs);
            dst.SetTriangles(tris, 0);
            dst.RecalculateBounds();
            return dst;
        }
    }
}
