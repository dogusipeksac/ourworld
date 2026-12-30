using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>
    /// Spatial index partitioning <see cref="InteractableTrigger"/> instances into a 2D static grid
    /// and a dynamic list. Audits a bounded slice of static entries each frame without allocations so
    /// any trigger that unexpectedly moves (&gt; 0.5 m) or grows its interaction radius stays discoverable.
    /// </summary>
    public sealed class InteractableSpatialIndex
    {
        public const float CellSize = 16f;
        public const float DynamicNearRadius = 36f;
        public const float DynamicScanInterval = 0.08f;
        public const float StaticDriftThreshold = 0.5f;
        public const float StaticDriftThresholdSq = StaticDriftThreshold * StaticDriftThreshold;
        public const int DefaultAuditSliceSize = 48;

        private struct StaticEntry
        {
            public InteractableTrigger Trigger;
            public Vector3 IndexedPosition;
            public long CellKey;
        }

        private readonly Dictionary<long, List<InteractableTrigger>> _staticGrid = new Dictionary<long, List<InteractableTrigger>>(256);
        private readonly Stack<List<InteractableTrigger>> _bucketPool = new Stack<List<InteractableTrigger>>(128);
        private readonly List<StaticEntry> _staticEntries = new List<StaticEntry>(512);
        private readonly List<InteractableTrigger> _dynamic = new List<InteractableTrigger>(128);
        private readonly List<InteractableTrigger> _nearDynamic = new List<InteractableTrigger>(32);
        private readonly List<InteractableTrigger> _driving = new List<InteractableTrigger>(48);
        private readonly HashSet<InteractableTrigger> _indexed = new HashSet<InteractableTrigger>();

        private float _maxStaticRadius = 4f;
        private float _maxDynamicRadius = 4f;
        private float _nextDynScanTime = -1f;
        private Vector3 _lastDynScanPos;
        private bool _dynamicScanDirty = true;
        private int _auditCursor;

        public int StaticCount => _staticEntries.Count;
        public int DynamicCount => _dynamic.Count;
        public float MaxStaticRadius => _maxStaticRadius;
        public List<InteractableTrigger> DrivingInteractables => _driving;

        public static long StaticGridKey(int cx, int cz) => ((long)cx << 32) | (uint)cz;

        public static bool IsDrivingInteractableKind(InteractableKind kind) =>
            kind == InteractableKind.FuelPump ||
            kind == InteractableKind.JobBoard ||
            kind == InteractableKind.CarWashStation ||
            kind == InteractableKind.AtmTerminal;

        public static bool IsDynamicInteractable(InteractableTrigger trig)
        {
            if (trig == null) return false;
            if (trig.MovesAtRuntime) return true;
            switch (trig.Kind)
            {
                case InteractableKind.Npc:
                case InteractableKind.PlayerVehicle:
                case InteractableKind.TownVehicle:
                case InteractableKind.PickupPackage:
                case InteractableKind.TownCitizen:
                case InteractableKind.StreetCat:
                case InteractableKind.Football:
                case InteractableKind.CarryableProp:
                case InteractableKind.Bicycle:
                case InteractableKind.Motorcycle:
                case InteractableKind.FarmAnimal:
                case InteractableKind.FarmMachine:
                case InteractableKind.ServicePoint:
                    return true;
                default:
                    return trig.GetComponentInParent<Rigidbody>() != null;
            }
        }

        public void Rebuild(InteractableTrigger[] all)
        {
            foreach (KeyValuePair<long, List<InteractableTrigger>> kv in _staticGrid)
            {
                kv.Value.Clear();
                _bucketPool.Push(kv.Value);
            }
            _staticGrid.Clear();
            _staticEntries.Clear();
            _dynamic.Clear();
            _nearDynamic.Clear();
            _driving.Clear();
            _indexed.Clear();

            _maxStaticRadius = 4f;
            _maxDynamicRadius = 4f;
            _nextDynScanTime = -1f;
            _dynamicScanDirty = true;
            _auditCursor = 0;

            if (all == null) return;
            for (int i = 0; i < all.Length; i++)
            {
                InteractableTrigger trig = all[i];
                if (trig == null) continue;
                if (_indexed.Add(trig))
                {
                    AddInternal(trig);
                }
            }
        }

        /// <summary>
        /// Registers a trigger created or enabled after the last full rebuild.
        /// If an already-indexed dynamic trigger re-enables (e.g. a reused door/marker),
        /// marks the near-dynamic scan dirty so it is found on the same frame.
        /// </summary>
        public bool RegisterIfMissing(InteractableTrigger trig)
        {
            if (trig == null) return false;
            if (!_indexed.Add(trig))
            {
                if (IsDynamicInteractable(trig))
                {
                    _dynamicScanDirty = true;
                }
                return false;
            }

            AddInternal(trig);
            return true;
        }

        /// <summary>
        /// Updates cached radius bounds, driving-list membership, and dynamic promotion
        /// when a trigger is reconfigured or marked <see cref="InteractableTrigger.MovesAtRuntime"/>.
        /// </summary>
        public void NotifyConfigured(InteractableTrigger trig)
        {
            if (trig == null) return;
            if (!_indexed.Contains(trig))
            {
                if (trig.isActiveAndEnabled && _indexed.Add(trig))
                {
                    AddInternal(trig);
                }
                return;
            }

            if (IsDrivingInteractableKind(trig.Kind) && !ContainsRef(_driving, trig))
            {
                _driving.Add(trig);
            }

            float radius = trig.InteractionRadius;
            if (radius > _maxStaticRadius) _maxStaticRadius = radius;
            if (radius > _maxDynamicRadius) _maxDynamicRadius = radius;

            if (IsDynamicInteractable(trig))
            {
                PromoteStaticEntryIfPresent(trig);
                _dynamicScanDirty = true;
            }
        }

        /// <summary>
        /// Audits up to <paramref name="maxCount"/> static entries sequentially without allocations.
        /// Any trigger that moved &gt; 0.5 m from its indexed position (or gained MovesAtRuntime)
        /// is removed from its static bucket and promoted to the dynamic list.
        /// </summary>
        public int AuditStaticSlice(int maxCount = DefaultAuditSliceSize)
        {
            int count = _staticEntries.Count;
            if (count == 0 || maxCount <= 0) return 0;

            int checks = maxCount < count ? maxCount : count;
            int promoted = 0;

            for (int n = 0; n < checks && _staticEntries.Count > 0; n++)
            {
                if (_auditCursor >= _staticEntries.Count) _auditCursor = 0;

                StaticEntry entry = _staticEntries[_auditCursor];
                InteractableTrigger trig = entry.Trigger;

                if (trig == null)
                {
                    RemoveFromStaticBucket(entry.CellKey, trig);
                    SwapRemoveStaticEntryAt(_auditCursor);
                    _indexed.Remove(trig);
                    PruneNullDrivingEntries();
                    continue;
                }

                Vector3 delta = trig.transform.position - entry.IndexedPosition;
                if (trig.MovesAtRuntime || delta.sqrMagnitude > StaticDriftThresholdSq)
                {
                    RemoveFromStaticBucket(entry.CellKey, trig);
                    SwapRemoveStaticEntryAt(_auditCursor);
                    AddToDynamicIfMissing(trig);
                    promoted++;
                    continue;
                }

                float radius = trig.InteractionRadius;
                if (radius > _maxStaticRadius)
                {
                    _maxStaticRadius = radius;
                }

                _auditCursor++;
                if (_auditCursor >= _staticEntries.Count) _auditCursor = 0;
            }

            return promoted;
        }

        /// <summary>
        /// Populates <paramref name="results"/> with all candidate triggers around <paramref name="center"/>
        /// without allocating.
        /// </summary>
        public void CollectCandidates(Vector3 center, float now, List<InteractableTrigger> results)
        {
            results.Clear();

            int pcx = Mathf.FloorToInt(center.x / CellSize);
            int pcz = Mathf.FloorToInt(center.z / CellSize);
            int cellSpan = Mathf.Max(1, Mathf.CeilToInt(_maxStaticRadius / CellSize));
            for (int dz = -cellSpan; dz <= cellSpan; dz++)
            {
                for (int dx = -cellSpan; dx <= cellSpan; dx++)
                {
                    if (!_staticGrid.TryGetValue(StaticGridKey(pcx + dx, pcz + dz), out List<InteractableTrigger> bucket)) continue;
                    for (int i = 0; i < bucket.Count; i++)
                    {
                        results.Add(bucket[i]);
                    }
                }
            }

            if (_dynamicScanDirty || now >= _nextDynScanTime || (center - _lastDynScanPos).sqrMagnitude > 16f)
            {
                _dynamicScanDirty = false;
                _nextDynScanTime = now + DynamicScanInterval;
                _lastDynScanPos = center;
                _nearDynamic.Clear();

                float nearRadius = Mathf.Max(DynamicNearRadius, _maxDynamicRadius + 4f);
                float nearRadiusSq = nearRadius * nearRadius;

                for (int i = _dynamic.Count - 1; i >= 0; i--)
                {
                    InteractableTrigger trig = _dynamic[i];
                    if (trig == null)
                    {
                        int last = _dynamic.Count - 1;
                        _dynamic[i] = _dynamic[last];
                        _dynamic.RemoveAt(last);
                        _indexed.Remove(trig);
                        PruneNullDrivingEntries();
                        continue;
                    }

                    float trigRadius = trig.InteractionRadius;
                    if (trigRadius > _maxDynamicRadius)
                    {
                        _maxDynamicRadius = trigRadius;
                        nearRadius = Mathf.Max(DynamicNearRadius, _maxDynamicRadius + 4f);
                        nearRadiusSq = nearRadius * nearRadius;
                    }

                    Vector3 tp = trig.transform.position;
                    float dx = tp.x - center.x;
                    float dz = tp.z - center.z;
                    if (dx * dx + dz * dz <= nearRadiusSq)
                    {
                        _nearDynamic.Add(trig);
                    }
                }
            }

            for (int i = 0; i < _nearDynamic.Count; i++)
            {
                results.Add(_nearDynamic[i]);
            }
        }

        private void AddInternal(InteractableTrigger trig)
        {
            if (IsDrivingInteractableKind(trig.Kind))
            {
                _driving.Add(trig);
            }

            if (IsDynamicInteractable(trig))
            {
                AddToDynamicIfMissing(trig);
                return;
            }

            Vector3 p = trig.transform.position;
            int cx = Mathf.FloorToInt(p.x / CellSize);
            int cz = Mathf.FloorToInt(p.z / CellSize);
            long key = StaticGridKey(cx, cz);
            if (!_staticGrid.TryGetValue(key, out List<InteractableTrigger> bucket))
            {
                bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<InteractableTrigger>(8);
                _staticGrid[key] = bucket;
            }
            bucket.Add(trig);
            _staticEntries.Add(new StaticEntry
            {
                Trigger = trig,
                IndexedPosition = p,
                CellKey = key
            });

            if (trig.InteractionRadius > _maxStaticRadius)
            {
                _maxStaticRadius = trig.InteractionRadius;
            }
        }

        private void AddToDynamicIfMissing(InteractableTrigger trig)
        {
            if (!ContainsRef(_dynamic, trig))
            {
                _dynamic.Add(trig);
            }
            if (trig.InteractionRadius > _maxDynamicRadius)
            {
                _maxDynamicRadius = trig.InteractionRadius;
            }
            _dynamicScanDirty = true;
        }

        private void PromoteStaticEntryIfPresent(InteractableTrigger trig)
        {
            for (int i = _staticEntries.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_staticEntries[i].Trigger, trig))
                {
                    RemoveFromStaticBucket(_staticEntries[i].CellKey, trig);
                    SwapRemoveStaticEntryAt(i);
                    AddToDynamicIfMissing(trig);
                    return;
                }
            }
        }

        private void SwapRemoveStaticEntryAt(int index)
        {
            int last = _staticEntries.Count - 1;
            _staticEntries[index] = _staticEntries[last];
            _staticEntries.RemoveAt(last);
        }

        private void PruneNullDrivingEntries()
        {
            for (int i = _driving.Count - 1; i >= 0; i--)
            {
                if (_driving[i] == null)
                {
                    int last = _driving.Count - 1;
                    _driving[i] = _driving[last];
                    _driving.RemoveAt(last);
                }
            }
        }

        private void RemoveFromStaticBucket(long cellKey, InteractableTrigger trig)
        {
            if (!_staticGrid.TryGetValue(cellKey, out List<InteractableTrigger> bucket)) return;
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(bucket[i], trig))
                {
                    int last = bucket.Count - 1;
                    bucket[i] = bucket[last];
                    bucket.RemoveAt(last);
                    break;
                }
            }
            if (bucket.Count == 0)
            {
                _staticGrid.Remove(cellKey);
                _bucketPool.Push(bucket);
            }
        }

        private static bool ContainsRef(List<InteractableTrigger> list, InteractableTrigger trig)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], trig)) return true;
            }
            return false;
        }
    }
}
