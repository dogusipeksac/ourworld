using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.World
{
    /// <summary>
    /// Distance culling without popping. Scenery that used to be switched on in one frame dissolves in within
    /// a moment when it comes into range: every part gets a cross-fading LODGroup, and the root is only switched while all parts are faded out.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoftCull : MonoBehaviour
    {
        private const float CellSize = 30f;
        private const float SwitchMargin = 25f;    // the owners check every 0.25-0.75 s and the player may be driving
        private const float ViewSlope = 1.1547f;   // 2 * tan(60 deg / 2)

        private struct Part { public LODGroup Group; public LOD[] Levels; public float Extent; public bool Own; }

        private static readonly HashSet<Renderer> Claimed = new HashSet<Renderer>();
        private static readonly HashSet<LODGroup> ClaimedGroups = new HashSet<LODGroup>();
        private static readonly List<LODGroup> ScratchGroups = new List<LODGroup>(128);
        private static readonly List<Renderer> ScratchRenderers = new List<Renderer>(256);
        private static readonly Dictionary<Vector2Int, List<Renderer>> ScratchCells = new Dictionary<Vector2Int, List<Renderer>>(64);
        private static readonly Stack<List<Renderer>> ListPool = new Stack<List<Renderer>>(64);
        private readonly List<Part> _parts = new List<Part>();
        private float _distance = -1f, _bias = -1f, _reach;
        private bool _wasShown;
        private float _nextCollect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            ClearStaticCaches();
            LODGroup.crossFadeAnimationDuration = .7f;
        }

        private static void HandleSceneUnloaded(Scene _)
        {
            ClearStaticCaches();
        }

        private static void ClearStaticCaches()
        {
            Claimed.Clear();
            ClaimedGroups.Clear();
            ScratchGroups.Clear();
            ScratchRenderers.Clear();
            ScratchCells.Clear();
            ListPool.Clear();
        }

        /// <summary>True while the root has to be active for a viewer at this squared distance from its centre.</summary>
        public static bool Show(GameObject root, Vector3 center, float distanceSq, float viewDistance)
        {
            if (!root.TryGetComponent(out SoftCull soft)) soft = root.AddComponent<SoftCull>();
            return soft.Evaluate(center, distanceSq, viewDistance);
        }

        /// <summary>Cross-fades the level changes of an existing group and dissolves its last level.</summary>
        public static void Soften(LODGroup group)
        {
            if (group == null) return;
            LOD[] levels = group.GetLODs();
            if (levels.Length == 0) return;
            SetFade(levels);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            float size = group.size; Vector3 at = group.localReferencePoint;
            group.SetLODs(levels);
            group.size = size; group.localReferencePoint = at;
        }

        /// <summary>Fade widths for a level list; two neighbouring levels that share a renderer must not fade into each other.</summary>
        public static void SetFade(LOD[] levels)
        {
            for (int i = 0; i < levels.Length; i++)
            {
                float top = i == 0 ? 1f : levels[i - 1].screenRelativeTransitionHeight, end = levels[i].screenRelativeTransitionHeight;
                bool last = i == levels.Length - 1;
                bool shared = !last && levels[i].renderers.Length > 0 && levels[i + 1].renderers.Length > 0 && levels[i].renderers[0] == levels[i + 1].renderers[0];
                levels[i].fadeTransitionWidth = shared ? 0f : Mathf.Clamp01(end * 0.15f / Mathf.Max(0.0001f, top - end));
            }
        }

        public string Describe() => $"view {_distance:0} reach {_reach:0} parts {_parts.Count}";

        private bool Evaluate(Vector3 center, float distanceSq, float viewDistance)
        {
            // Generators keep adding parts during the first seconds of a session.
            bool late = _distance >= 0f && _nextCollect < 60f && Time.timeSinceLevelLoad > _nextCollect;
            bool stale = Mathf.Abs(_distance - viewDistance) > 0.5f || !Mathf.Approximately(_bias, QualitySettings.lodBias);
            if (_distance < 0f || late) { stale |= Collect(center); _nextCollect = Mathf.Max(6f, Time.timeSinceLevelLoad * 2f); }
            if (stale) { _distance = viewDistance; _bias = QualitySettings.lodBias; Fit(); }
            float r = viewDistance + _reach + SwitchMargin;
            bool show = distanceSq <= r * r;
            if (show && !_wasShown && Collect(center)) Fit(); // parts that were added while it was off
            _wasShown = show;
            return show;
        }

        private bool Collect(Vector3 center)
        {
            int before = _parts.Count;
            ScratchGroups.Clear();
            GetComponentsInChildren(true, ScratchGroups);
            for (int i = 0; i < ScratchGroups.Count; i++)
            {
                LODGroup g = ScratchGroups[i];
                if (!ClaimedGroups.Add(g)) continue;
                LOD[] levels = g.GetLODs();
                if (levels.Length == 0) continue;
                for (int li = 0; li < levels.Length; li++)
                {
                    Renderer[] rs = levels[li].renderers;
                    for (int ri = 0; ri < rs.Length; ri++) if (rs[ri] != null) Claimed.Add(rs[ri]);
                }
                _parts.Add(new Part { Group = g, Levels = levels });
                Reach(center, g.transform.TransformPoint(g.localReferencePoint), 0f);
            }
            ScratchGroups.Clear();

            ScratchCells.Clear();
            ScratchRenderers.Clear();
            GetComponentsInChildren(true, ScratchRenderers);
            int single = 0;
            for (int i = 0; i < ScratchRenderers.Count; i++)
            {
                Renderer r = ScratchRenderers[i];
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer) || !Claimed.Add(r)) continue;
                Bounds b = r.bounds;
                Vector2Int key = Mathf.Max(b.extents.x, b.extents.z) > CellSize * .5f
                    ? new Vector2Int(int.MaxValue, single++) // large pieces fade on their own
                    : new Vector2Int(Mathf.FloorToInt(b.center.x / CellSize), Mathf.FloorToInt(b.center.z / CellSize));
                if (!ScratchCells.TryGetValue(key, out List<Renderer> list))
                {
                    list = ListPool.Count > 0 ? ListPool.Pop() : new List<Renderer>(16);
                    list.Clear();
                    ScratchCells[key] = list;
                }
                list.Add(r);
            }
            ScratchRenderers.Clear();

            if (ScratchCells.Count > 0)
            {
                foreach (List<Renderer> list in ScratchCells.Values)
                {
                    Bounds b = list[0].bounds;
                    for (int i = 0; i < list.Count; i++) b.Encapsulate(list[i].bounds);
                    float extent = new Vector2(b.extents.x, b.extents.z).magnitude;
                    var holder = new GameObject("SoftCull");
                    holder.transform.SetParent(transform, false);
                    holder.transform.position = b.center;
                    LODGroup g = holder.AddComponent<LODGroup>();
                    ClaimedGroups.Add(g);
                    Renderer[] all = list.ToArray();
                    // Twice the same level: the Low tier skips the first one.
                    _parts.Add(new Part { Group = g, Extent = extent, Own = true, Levels = new[] { new LOD(.985f, all), new LOD(.2f, all) } });
                    Reach(center, b.center, extent);
                    list.Clear();
                    ListPool.Push(list);
                }
                ScratchCells.Clear();
            }
            return _parts.Count > before;
        }

        private void Reach(Vector3 center, Vector3 at, float extent)
        {
            at.y = center.y;
            _reach = Mathf.Max(_reach, Vector3.Distance(center, at) + extent);
        }

        private void Fit()
        {
            foreach (Part p in _parts)
            {
                if (p.Group == null) continue;
                Vector3 s = p.Group.transform.lossyScale;
                float scale = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))), d = _distance + p.Extent;
                float size = p.Own ? d * .02f / scale : p.Group.size; // small, so the doubled first level only starts a step away from the centre
                float height = size * scale * _bias / (ViewSlope * d);
                LOD[] levels = (LOD[])p.Levels.Clone();
                int last = levels.Length - 1;
                levels[last].screenRelativeTransitionHeight = p.Own ? height : Mathf.Clamp(height, levels[last].screenRelativeTransitionHeight, .9f);
                for (int i = last - 1; i >= 0; i--)
                    levels[i].screenRelativeTransitionHeight = Mathf.Max(levels[i].screenRelativeTransitionHeight, levels[i + 1].screenRelativeTransitionHeight * 1.01f);
                SetFade(levels);
                p.Group.fadeMode = LODFadeMode.CrossFade;
                p.Group.animateCrossFading = true;
                Vector3 at = p.Group.localReferencePoint;
                p.Group.SetLODs(levels); // measures the renderers again, so the size goes in afterwards
                p.Group.localReferencePoint = p.Own ? Vector3.zero : at;
                p.Group.size = size;
            }
        }

        private void OnDestroy()
        {
            foreach (Part p in _parts)
            {
                ClaimedGroups.Remove(p.Group);
                foreach (LOD l in p.Levels) foreach (Renderer r in l.renderers) Claimed.Remove(r);
            }
        }
    }
}
