using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Global, zero-GC, mobile-friendly NPC anti-overlap &amp; personal-space solver.
    /// Runs in LateUpdate (after all NPC populators move) on active NPCs within 48m of the player:
    /// - Resolves the true actor root (e.g. TownPedestrian parent when ProceduralHumanoid is a child).
    /// - Immediately separates any fused NPCs (&lt;0.55m) to a clear 8-direction offset so two characters
    ///   never appear merged in the same spot.
    /// - Continuously keeps walking/idling NPCs at least 0.95m apart with zero-GC NonAlloc obstacle checks.
    /// </summary>
    public sealed class NpcAntiOverlapSolver : MonoBehaviour
    {
        public static NpcAntiOverlapSolver Instance { get; private set; }

        private const float ActiveRadiusSq = 32f * 32f;
        private const float MinNpcSeparation = 0.95f;
        private const float FusedDistSq = 0.55f * 0.55f;
        private const float MinPlayerSeparation = 0.65f;
        private const float SameFloorMaxDy = 1.25f;
        private const float MaxSmoothStep = 0.18f;
        private const float RefreshInterval = 5.5f;

        private struct CachedHumClassification
        {
            public bool Excluded;
            public Entry Entry;
        }

        private readonly Dictionary<int, CachedHumClassification> _humCache = new Dictionary<int, CachedHumClassification>(256);

        private struct Entry
        {
            public Transform Tr;
            public Rigidbody Rb;
            public bool Stationary;
            public bool HasInteraction;
        }

        private readonly List<Entry> _all = new List<Entry>(180);
        private readonly HashSet<int> _seenRoots = new HashSet<int>();
        private readonly List<int> _nearby = new List<int>(64);
        private static readonly Collider[] CapsuleHits = new Collider[12];
        private float _refreshTimer;
        private int _lastHumanoidVersion = -1;
        private ProceduralHumanoid _lastPlayerHum;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_NpcAntiOverlapSolver");
            go.AddComponent<NpcAntiOverlapSolver>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _refreshTimer = 0.9f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _refreshTimer -= dt;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = RefreshInterval;
                RefreshRegistry();
            }

            if ((Time.frameCount & 1) != 0) return;
            SolveNearbyOverlaps();
        }

        private void RefreshRegistry()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            ProceduralHumanoid playerHum = mode != null && mode.FootController != null ? mode.FootController.Humanoid : null;
            int ver = ProceduralHumanoid.ActiveListVersion;
            if (ver == _lastHumanoidVersion && playerHum == _lastPlayerHum && _all.Count > 0) return;
            _lastHumanoidVersion = ver;
            _lastPlayerHum = playerHum;

            _all.Clear();
            _seenRoots.Clear();

            List<ProceduralHumanoid> allHums = ProceduralHumanoid.ActiveInstances;
            for (int i = 0; i < allHums.Count; i++)
            {
                ProceduralHumanoid h = allHums[i];
                if (h == null || h == playerHum) continue;

                int humId = h.GetInstanceID();
                if (!_humCache.TryGetValue(humId, out CachedHumClassification info))
                {
                    if (IsExcluded(h.transform))
                    {
                        info = new CachedHumClassification { Excluded = true };
                    }
                    else
                    {
                        TownPedestrian ped = h.GetComponentInParent<TownPedestrian>();
                        Transform tr = ped != null ? ped.transform : h.transform;
                        info = new CachedHumClassification
                        {
                            Excluded = false,
                            Entry = new Entry
                            {
                                Tr = tr,
                                Rb = tr.GetComponent<Rigidbody>(),
                                Stationary = IsStationaryNpc(tr),
                                HasInteraction = tr.GetComponentInChildren<InteractableTrigger>(true) != null
                            }
                        };
                    }
                    _humCache[humId] = info;
                }

                if (info.Excluded || info.Entry.Tr == null) continue;
                if (!_seenRoots.Add(info.Entry.Tr.GetInstanceID())) continue;
                _all.Add(info.Entry);
            }
        }

        private static bool IsExcluded(Transform tr)
        {
            if (tr.GetComponentInParent<PlayerFootController>() != null) return true;
            if (tr.GetComponent<TacticalBot>() != null || tr.GetComponentInParent<TacticalBot>() != null) return true;
            if (tr.GetComponentInParent<LiveFootballMatch>() != null) return true;
            if (tr.GetComponentInParent<LiveBasketballMatch>() != null) return true;
            if (tr.GetComponentInParent<LiveVolleyballMatch>() != null) return true;
            if (tr.GetComponentInParent<TennisCourt>() != null) return true;
            if (tr.GetComponentInParent<LiveSwimRace>() != null) return true;
            if (tr.GetComponentInParent<PoliceWantedSystem>() != null) return true;

            string n = tr.name;
            if (n.IndexOf("Police", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Fan", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("IETT_SeatPassenger", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (tr.parent != null)
            {
                string pn = tr.parent.name;
                if (pn.IndexOf("Bleacher", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Bench", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Seat", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsStationaryNpc(Transform tr)
        {
            string n = tr.name;
            if (n.IndexOf("Vendor", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Shop", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Cashier", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("GarageRepairCustomer", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.IndexOf("Warden", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private void SolveNearbyOverlaps()
        {
            if (_all.Count == 0) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 playerPos = mode.ActiveWorldPosition;
            bool playerOnFoot = !mode.IsDriving;

            float activeRadSq = ActiveRadiusSq;
            _nearby.Clear();
            for (int i = 0; i < _all.Count; i++)
            {
                Transform tr = _all[i].Tr;
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                if ((tr.position - playerPos).sqrMagnitude <= activeRadSq)
                {
                    _nearby.Add(i);
                }
            }

            int count = _nearby.Count;
            if (count == 0) return;

            float minNpcSq = MinNpcSeparation * MinNpcSeparation;
            float minPlayerSq = MinPlayerSeparation * MinPlayerSeparation;

            for (int a = 0; a < count; a++)
            {
                Entry ea = _all[_nearby[a]];
                if (ea.Tr == null || !ea.Tr.gameObject.activeInHierarchy) continue;
                // a car parked or driven onto this person: they step out of it (a third of the people per pass)
                if (!ea.Stationary && ((Time.frameCount >> 1) + a) % 3 == 0 &&
                    VehicleBodyPush.Find(ea.Tr.position, 0.26f, 1.7f, ea.Tr, out Vector3 outOfCar, out _))
                {
                    ApplyPosition(ea, ea.Tr.position + Vector3.ClampMagnitude(outOfCar, 0.55f));
                }
                Vector3 pa = ea.Tr.position;

                for (int b = a + 1; b < count; b++)
                {
                    Entry eb = _all[_nearby[b]];
                    if (eb.Tr == null || !eb.Tr.gameObject.activeInHierarchy) continue;
                    Vector3 pb = eb.Tr.position;

                    if (Mathf.Abs(pa.y - pb.y) > SameFloorMaxDy) continue;

                    float dx = pa.x - pb.x;
                    float dz = pa.z - pb.z;
                    float sq = dx * dx + dz * dz;
                    if (sq >= minNpcSq) continue;

                    // If two characters are literally fused in the same spot (<0.55m),
                    // immediately place the secondary one on a clean open offset around the first!
                    if (sq < FusedDistSq)
                    {
                        Entry mover = (eb.HasInteraction && !ea.HasInteraction) || (eb.Stationary && !ea.Stationary) ? ea : eb;
                        Vector3 anchor = mover.Tr == ea.Tr ? pb : pa;
                        if (TryPlaceOnClearRing(mover, anchor, 1.18f, a + b))
                        {
                            pa = ea.Tr.position;
                            continue;
                        }
                    }

                    Vector3 dir;
                    float dist;
                    if (sq < 0.0004f)
                    {
                        float ang = ((a * 73 + b * 137) % 360) * Mathf.Deg2Rad;
                        dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        dist = 0.02f;
                    }
                    else
                    {
                        dist = Mathf.Sqrt(sq);
                        dir = new Vector3(dx / dist, 0f, dz / dist);
                    }

                    float overlap = MinNpcSeparation - dist;
                    float push = Mathf.Min(overlap * 0.85f, MaxSmoothStep);

                    if (ea.Stationary && !eb.Stationary)
                    {
                        TryNudge(eb, -dir * push);
                    }
                    else if (!ea.Stationary && eb.Stationary)
                    {
                        TryNudge(ea, dir * push);
                        pa = ea.Tr.position;
                    }
                    else
                    {
                        float half = push * 0.5f;
                        bool movedA = TryNudge(ea, dir * half);
                        bool movedB = TryNudge(eb, -dir * half);
                        if (!movedA && movedB) TryNudge(eb, -dir * half);
                        else if (movedA && !movedB) TryNudge(ea, dir * half);
                        pa = ea.Tr.position;
                    }
                }

                if (playerOnFoot && !ea.Stationary && Mathf.Abs(pa.y - playerPos.y) <= SameFloorMaxDy)
                {
                    float dx = pa.x - playerPos.x;
                    float dz = pa.z - playerPos.z;
                    float sq = dx * dx + dz * dz;
                    if (sq < minPlayerSq && sq > 0.0001f)
                    {
                        float dist = Mathf.Sqrt(sq);
                        Vector3 dir = new Vector3(dx / dist, 0f, dz / dist);
                        float push = Mathf.Min((MinPlayerSeparation - dist) * 0.7f, MaxSmoothStep);
                        TryNudge(ea, dir * push);
                    }
                }
            }
        }

        private static bool TryPlaceOnClearRing(Entry e, Vector3 anchor, float radius, int seed)
        {
            for (int k = 0; k < 8; k++)
            {
                float ang = ((seed * 45 + k * 45) % 360) * Mathf.Deg2Rad;
                Vector3 cand = new Vector3(anchor.x + Mathf.Cos(ang) * radius, e.Tr.position.y, anchor.z + Mathf.Sin(ang) * radius);
                if (IsSpotFree(e.Tr, cand, 0.24f))
                {
                    ApplyPosition(e, cand);
                    return true;
                }
            }
            return false;
        }

        private static bool TryNudge(Entry e, Vector3 delta)
        {
            Vector3 target = e.Tr.position + delta;
            if (!IsSpotFree(e.Tr, target, 0.22f)) return false;
            ApplyPosition(e, target);
            return true;
        }

        private static bool IsSpotFree(Transform self, Vector3 pos, float radius)
        {
            Vector3 p0 = pos + Vector3.up * 0.52f;
            Vector3 p1 = pos + Vector3.up * 1.48f;
            int hitCount = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, CapsuleHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider c = CapsuleHits[i];
                if (c == null || c.transform.IsChildOf(self) || self.IsChildOf(c.transform)) continue;
                if (c.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                if (c.GetComponentInParent<TownPedestrian>() != null) continue;
                return false;
            }
            return true;
        }

        private static void ApplyPosition(Entry e, Vector3 target)
        {
            if (e.Rb != null && e.Rb.isKinematic)
            {
                e.Rb.MovePosition(target);
            }
            else
            {
                e.Tr.position = target;
            }
        }
    }
}
