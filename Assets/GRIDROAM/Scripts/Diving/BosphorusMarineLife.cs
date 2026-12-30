using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    /// <summary>
    /// Depth- and habitat-stratified pooled Bosphorus/Marmara underwater wildlife using our
    /// 3-LOD Blender models (Istavrit, Lufer, Palamut, Kalkan, Marmara Crab).
    /// Supports realistic Bosphorus current drift, schooling cohesion, diver proximity avoidance
    /// (plus benthic silt flush), zero per-frame GC and mobile tier density budgets.
    /// </summary>
    public sealed class BosphorusMarineLife
    {
        private enum SpeciesKind { Istavrit, Lufer, Palamut, Kalkan, Crab, SeaBream, Dentex, GiantGrouper, Amberjack, GiantTuna, Sailfish, EagleRay, Hammerhead }

        private sealed class Agent
        {
            public SpeciesKind Kind;
            public GameObject Go;
            public Transform Tr;
            public MeshRenderer[] Renderers;
            public Vector3 Pos, Vel, Home, Offset;
            public float MinDepth, MaxDepth, BaseSpeed, Phase, OrbitSpeed, OrbitRadius, Fear, Retarget;
            public int Group;
            public bool Benthic;
        }

        private struct PendingSpawn
        {
            public SpeciesKind Kind;
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 Home;
            public Vector3 Offset;
            public float MinDepth, MaxDepth, BaseSpeed, Phase, OrbitSpeed, OrbitRadius, Scale, Yaw;
            public int Group;
            public bool Benthic;
        }

        private readonly Transform _parent;
        private readonly Material _mat;
        private readonly List<Agent> _agents = new List<Agent>(76);
        private readonly List<PendingSpawn> _pendingSpawns = new List<PendingSpawn>(76);
        private readonly Dictionary<SpeciesKind, GameObject> _prefabCache = new Dictionary<SpeciesKind, GameObject>(16);
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private bool _built;
        private bool _active;
        private int _spawnCursor;
        private GraphicsProfileManager _gpm;
        private static readonly int SwimId = Shader.PropertyToID("_Swim");
        private static readonly int VerticalId = Shader.PropertyToID("_Vertical");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private const int MaxSpawnsPerFrame = 8;

        public BosphorusMarineLife(Transform root, Material creatureMat)
        {
            var host = new GameObject("Bosphorus_MarineLife");
            host.transform.SetParent(root, false);
            _parent = host.transform;
            _mat = creatureMat;
        }

        private int ActiveBudget()
        {
            if (_gpm == null) _gpm = Object.FindAnyObjectByType<GraphicsProfileManager>();
            bool isMobile = Application.platform == RuntimePlatform.Android ||
                            Application.platform == RuntimePlatform.IPhonePlayer;
            if (_gpm != null)
            {
                if (_gpm.CurrentTier == OurWorld.Core.GraphicsTier.Low) return isMobile ? 22 : 34;
                if (_gpm.CurrentTier == OurWorld.Core.GraphicsTier.Medium) return isMobile ? 36 : 52;
                if (_gpm.CurrentTier == OurWorld.Core.GraphicsTier.High) return isMobile ? 52 : 74;
            }
            return isMobile ? 64 : 74;
        }

        private static string PrefabPathFor(SpeciesKind kind)
        {
            switch (kind)
            {
                case SpeciesKind.Istavrit: return "Diving/BosphorusKit/Sea_Fish_Istavrit";
                case SpeciesKind.Lufer: return "Diving/BosphorusKit/Sea_Fish_Lufer";
                case SpeciesKind.Palamut: return "Diving/BosphorusKit/Sea_Fish_Palamut";
                case SpeciesKind.Kalkan: return "Diving/BosphorusKit/Sea_Fish_Kalkan";
                case SpeciesKind.Crab: return "Diving/BosphorusKit/Sea_Crab_Marmara";
                case SpeciesKind.SeaBream: return "MarineLife/SeaBream";
                case SpeciesKind.Dentex: return "MarineLife/Dentex";
                case SpeciesKind.GiantGrouper: return "MarineLife/GiantGrouper";
                case SpeciesKind.Amberjack: return "MarineLife/Amberjack";
                case SpeciesKind.GiantTuna: return "MarineLife/GiantTuna";
                case SpeciesKind.Sailfish: return "MarineLife/Sailfish";
                case SpeciesKind.EagleRay: return "MarineLife/EagleRay";
                case SpeciesKind.Hammerhead: return "MarineLife/Hammerhead";
                default: return null;
            }
        }

        private GameObject GetSpeciesPrefab(SpeciesKind kind)
        {
            if (_prefabCache.TryGetValue(kind, out GameObject cached)) return cached;
            string path = PrefabPathFor(kind);
            GameObject loaded = !string.IsNullOrEmpty(path) ? Resources.Load<GameObject>(path) : null;
            _prefabCache[kind] = loaded;
            return loaded;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var rng = new System.Random(2026);
            float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();

            void AddSchool(SpeciesKind kind, Vector2 homeXz, int count, int group, float minD, float maxD, float speed, float scaleMin, float scaleMax, float orbitR, bool benthic)
            {
                for (int i = 0; i < count; i++)
                {
                    float s = R(scaleMin, scaleMax);
                    float ang = R(0f, 6.283f);
                    float dist = R(1.2f, orbitR);
                    float x = Mathf.Clamp(homeXz.x + Mathf.Cos(ang) * dist, BosphorusBathymetry.XMin + 3f, BosphorusBathymetry.XMax - 3f);
                    float z = Mathf.Clamp(homeXz.y + Mathf.Sin(ang) * dist, BosphorusBathymetry.ZMin + 10f, BosphorusBathymetry.ZMax - 10f);
                    float floor = BosphorusBathymetry.FloorAt(x, z);
                    float y = benthic ? floor + (kind == SpeciesKind.Crab ? 0.04f : 0.14f) : Mathf.Clamp(BosphorusBathymetry.SurfaceY - R(minD, maxD), floor + 0.65f, BosphorusBathymetry.SurfaceY - 0.85f);

                    _pendingSpawns.Add(new PendingSpawn
                    {
                        Kind = kind,
                        Pos = new Vector3(x, y, z),
                        Vel = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * speed,
                        Home = new Vector3(homeXz.x, y, homeXz.y),
                        Offset = new Vector3(R(-2.2f, 2.2f), R(-0.6f, 0.6f), R(-2.2f, 2.2f)),
                        MinDepth = minD,
                        MaxDepth = maxD,
                        BaseSpeed = speed * R(0.88f, 1.16f),
                        Phase = R(0f, 6.283f),
                        OrbitSpeed = R(0.24f, 0.45f) * (i % 2 == 0 ? 1f : -1f),
                        OrbitRadius = orbitR,
                        Scale = s,
                        Yaw = R(0f, 360f),
                        Group = group,
                        Benthic = benthic
                    });
                }
            }

            Vector2 taka = BosphorusBathymetry.TakaPocketCenter;
            Vector2 deep = BosphorusBathymetry.BridgeDeepPocketCenter;

            // Core diverse showcase first so even Low graphics tier sees both coastal schools and large deep-sea giants!
            // 1. Shallow coastal Istavrit & golden SeaBream near Uskudar dive entry (-586, -147)
            AddSchool(SpeciesKind.Istavrit, new Vector2(-586f, -147f), 8, 1, 1.2f, 4.2f, 1.35f, 0.90f, 1.25f, 6.5f, false);
            AddSchool(SpeciesKind.SeaBream, new Vector2(-589f, -144f), 4, 9, 1.8f, 5.2f, 1.30f, 0.52f, 0.72f, 6.5f, false);
            // 2. Iconic Bosphorus Lufer pack & Sinarit (Dentex) hunting around the Sunken Taka (-604, -148, -11.2m)
            AddSchool(SpeciesKind.Lufer, taka, 7, 2, 4.5f, 9.8f, 1.75f, 1.00f, 1.35f, 8.0f, false);
            AddSchool(SpeciesKind.Dentex, taka + new Vector2(4f, -3f), 4, 10, 5.5f, 10.4f, 1.55f, 0.88f, 1.22f, 8.5f, false);
            // 3. Large Reef/Wreck Giant Groupers (Dev Kaya Orfozu, 1.5-1.9m) patrolling Taka & deep rocks
            AddSchool(SpeciesKind.GiantGrouper, taka + new Vector2(-3f, 2f), 2, 11, 7.2f, 10.6f, 0.95f, 1.48f, 1.92f, 7.5f, false);
            AddSchool(SpeciesKind.GiantGrouper, deep + new Vector2(6f, -5f), 2, 12, 14.5f, 20.5f, 0.92f, 1.65f, 2.05f, 9.5f, false);
            // 4. BIG Pelagic Deep-Channel Giants in the deepened -15..-22.6m Bosphorus trench!
            AddSchool(SpeciesKind.GiantTuna, deep, 3, 13, 10.5f, 19.5f, 2.55f, 2.05f, 2.75f, 15.0f, false);
            AddSchool(SpeciesKind.Amberjack, new Vector2(-628f, -118f), 3, 14, 8.5f, 16.5f, 2.25f, 1.45f, 1.98f, 12.0f, false);
            AddSchool(SpeciesKind.Sailfish, deep + new Vector2(-8f, 12f), 2, 15, 9.0f, 17.5f, 2.75f, 2.45f, 3.05f, 18.0f, false);
            AddSchool(SpeciesKind.EagleRay, deep + new Vector2(5f, 8f), 2, 16, 12.5f, 20.8f, 1.45f, 2.25f, 2.75f, 16.0f, false);
            AddSchool(SpeciesKind.Hammerhead, deep + new Vector2(-12f, -14f), 1, 17, 13.5f, 20.5f, 1.85f, 3.45f, 3.85f, 22.0f, false);
            // 5. Fast deep-channel Palamut bonito school & mid-slope shoals (Medium/High/Ultra density fill)
            AddSchool(SpeciesKind.Palamut, deep, 10, 4, 7.0f, 18.5f, 2.15f, 1.05f, 1.42f, 11.0f, false);
            AddSchool(SpeciesKind.Istavrit, new Vector2(-596f, -145f), 8, 3, 2.6f, 6.8f, 1.45f, 0.90f, 1.28f, 6.5f, false);
            AddSchool(SpeciesKind.Amberjack, deep + new Vector2(10f, 14f), 3, 18, 10.0f, 18.5f, 2.30f, 1.50f, 2.00f, 13.0f, false);
            AddSchool(SpeciesKind.GiantTuna, new Vector2(-642f, -140f), 2, 19, 11.5f, 19.0f, 2.50f, 2.15f, 2.70f, 15.0f, false);
            AddSchool(SpeciesKind.EagleRay, taka + new Vector2(-14f, 6f), 1, 20, 8.2f, 12.5f, 1.40f, 2.15f, 2.55f, 13.5f, false);
            // 6. Benthic Marmara Crabs & Black Sea Kalkan turbot hugging sand
            AddSchool(SpeciesKind.Crab, new Vector2(-588f, -148f), 4, 5, 2.0f, 5.5f, 0.42f, 1.0f, 1.35f, 5.5f, true);
            AddSchool(SpeciesKind.Crab, taka, 3, 6, 8.0f, 11.5f, 0.40f, 1.0f, 1.35f, 6.5f, true);
            AddSchool(SpeciesKind.Kalkan, taka + new Vector2(-2f, 2f), 2, 7, 8.5f, 11.5f, 0.65f, 1.05f, 1.35f, 6.0f, true);
            AddSchool(SpeciesKind.Kalkan, deep, 3, 8, 16.0f, 22.8f, 0.72f, 1.15f, 1.55f, 9.0f, true);

            // Stagger actual GameObject instantiation across frames inside Tick() so dive entry has ZERO frame hitch!
            SetActive(false);
        }

        private void PumpStaggeredSpawns(int budget)
        {
            int targetCount = Mathf.Min(budget, _pendingSpawns.Count);
            if (_spawnCursor >= targetCount) return;

            int spawned = 0;
            while (_spawnCursor < targetCount && spawned < MaxSpawnsPerFrame)
            {
                PendingSpawn sp = _pendingSpawns[_spawnCursor++];
                GameObject prefab = GetSpeciesPrefab(sp.Kind);
                if (prefab == null) continue;

                GameObject go = Object.Instantiate(prefab, _parent, false);
                go.name = sp.Benthic ? $"BosphBenthic_{sp.Kind}_{_agents.Count}" : $"BosphFish_{sp.Kind}_{_agents.Count}";
                var mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int m = 0; m < mrs.Length; m++)
                {
                    mrs[m].sharedMaterial = _mat;
                    mrs[m].shadowCastingMode = ShadowCastingMode.Off;
                    mrs[m].receiveShadows = false;
                }
                go.transform.localScale = Vector3.one * sp.Scale;
                go.transform.SetPositionAndRotation(sp.Pos, Quaternion.Euler(0f, sp.Yaw, 0f));

                _agents.Add(new Agent
                {
                    Kind = sp.Kind,
                    Go = go,
                    Tr = go.transform,
                    Renderers = mrs,
                    Pos = sp.Pos,
                    Vel = sp.Vel,
                    Home = sp.Home,
                    Offset = sp.Offset,
                    MinDepth = sp.MinDepth,
                    MaxDepth = sp.MaxDepth,
                    BaseSpeed = sp.BaseSpeed,
                    Phase = sp.Phase,
                    OrbitSpeed = sp.OrbitSpeed,
                    OrbitRadius = sp.OrbitRadius,
                    Group = sp.Group,
                    Benthic = sp.Benthic
                });
                spawned++;
            }
        }

        public void SetActive(bool on)
        {
            if (on) EnsureBuilt();
            if (_active == on) return;
            _active = on;
            if (_parent != null) _parent.gameObject.SetActive(on);
        }

        public void Tick(DiveSystem dive, float dt)
        {
            if (!_built || !_active || dive == null || dt <= 0f) return;

            int budget = ActiveBudget();
            PumpStaggeredSpawns(budget);

            bool isMobile = Application.platform == RuntimePlatform.Android ||
                            Application.platform == RuntimePlatform.IPhonePlayer;
            float cullDistSq = isMobile ? 52f * 52f : 62f * 62f;

            Vector3 diver = dive.Centre;
            float scareBase = 3.6f + dive.Velocity.magnitude * 0.65f;
            float t = Time.time;

            for (int i = 0; i < _agents.Count; i++)
            {
                Agent a = _agents[i];
                bool withinBudget = i < budget;
                if (!withinBudget)
                {
                    if (a.Go.activeSelf) a.Go.SetActive(false);
                    continue;
                }

                // Distance cull beyond underwater visibility horizon for mobile frame budget
                Vector3 toAgent = a.Pos - diver;
                float sqrDist = toAgent.sqrMagnitude;
                bool visible = sqrDist < cullDistSq;
                if (a.Go.activeSelf != visible) a.Go.SetActive(visible);
                if (!visible) continue;

                // Player proximity reaction: schools burst away, Kalkan kicks up silt
                float scareDist = a.Benthic ? scareBase * 0.62f : scareBase;
                if (sqrDist < scareDist * scareDist && a.Fear < 0.5f)
                {
                    if (a.Kind == SpeciesKind.Kalkan && a.Fear <= 0f)
                        dive.View?.Silt(a.Pos);
                    a.Fear = a.Benthic ? 1.8f : 2.6f;
                    Vector3 away = sqrDist > 0.01f ? toAgent.normalized : Vector3.forward;
                    away.y = a.Benthic ? 0f : Mathf.Clamp(away.y * 0.45f, -0.35f, 0.35f);
                    a.Vel = away.normalized * (a.BaseSpeed * 2.35f);
                }

                a.Fear = Mathf.Max(0f, a.Fear - dt);
                bool fleeing = a.Fear > 0f;

                Vector3 desiredVel;
                if (fleeing)
                {
                    Vector3 away = sqrDist > 0.01f ? toAgent.normalized : a.Vel.normalized;
                    if (a.Benthic) away.y = 0f;
                    desiredVel = away.normalized * (a.BaseSpeed * (a.Benthic ? 2.1f : 2.45f));
                }
                else
                {
                    float ang = t * a.OrbitSpeed + a.Phase;
                    Vector3 target = new Vector3(
                        a.Home.x + Mathf.Cos(ang) * a.OrbitRadius + a.Offset.x * 0.45f,
                        a.Benthic ? a.Home.y : BosphorusBathymetry.SurfaceY - Mathf.Lerp(a.MinDepth, a.MaxDepth, 0.5f + 0.45f * Mathf.Sin(ang * 0.7f + a.Phase)),
                        a.Home.z + Mathf.Sin(ang * 1.13f) * a.OrbitRadius + a.Offset.z * 0.45f);
                    Vector3 toTarget = target - a.Pos;
                    if (a.Benthic) toTarget.y = 0f;
                    desiredVel = toTarget.sqrMagnitude > 0.04f ? toTarget.normalized * a.BaseSpeed : a.Vel;
                }

                // Add subtle Bosphorus southward current drift (fish gently swim into/with the current)
                Vector3 current = BosphorusBathymetry.CurrentAt(a.Pos) * (a.Benthic ? 0.08f : 0.32f);
                Vector3 prevVel = a.Vel;
                a.Vel = Vector3.Lerp(a.Vel, desiredVel + current, 1f - Mathf.Exp(-(fleeing ? 5.2f : 2.2f) * dt));
                a.Pos += a.Vel * dt;

                // Keep cleanly inside Bosphorus boundaries and above sculpted seabed
                a.Pos.x = Mathf.Clamp(a.Pos.x, BosphorusBathymetry.XMin + 2.5f, BosphorusBathymetry.XMax - 2.5f);
                a.Pos.z = Mathf.Clamp(a.Pos.z, BosphorusBathymetry.ZMin + 8f, BosphorusBathymetry.ZMax - 8f);
                float floorY = BosphorusBathymetry.FloorAt(a.Pos.x, a.Pos.z);
                if (a.Benthic)
                {
                    float hug = a.Kind == SpeciesKind.Crab ? 0.04f : (fleeing ? 0.35f : 0.12f);
                    a.Pos.y = Mathf.Lerp(a.Pos.y, floorY + hug, 1f - Mathf.Exp(-8f * dt));
                }
                else
                {
                    float minY = floorY + 0.65f;
                    float maxY = BosphorusBathymetry.SurfaceY - 0.85f;
                    a.Pos.y = Mathf.Clamp(a.Pos.y, minY, Mathf.Max(minY + 0.2f, maxY));
                }

                a.Tr.position = a.Pos;

                Vector3 face = a.Vel;
                if (a.Benthic) face.y = 0f;
                else face.y *= 0.45f;
                if (face.sqrMagnitude > 0.002f)
                {
                    // Crabs scuttle sideways; fish align nose-forward (+Z)
                    Quaternion targetRot = a.Kind == SpeciesKind.Crab
                        ? Quaternion.FromToRotation(Vector3.up, BosphorusBathymetry.NormalAt(a.Pos.x, a.Pos.z)) * Quaternion.LookRotation(Vector3.Cross(Vector3.up, face.normalized))
                        : Quaternion.LookRotation(face.normalized);
                    a.Tr.rotation = Quaternion.Slerp(a.Tr.rotation, targetRot, 1f - Mathf.Exp(-6.5f * dt));
                }

                // Zero-GC vertex swim shader animation via reused MaterialPropertyBlock
                float spd = a.Vel.magnitude;
                float turn = Mathf.Clamp(Vector3.SignedAngle(prevVel, a.Vel, Vector3.up) / (Mathf.Max(dt, 0.005f) * 200f), -0.45f, 0.45f);
                bool wingFlap = a.Kind == SpeciesKind.EagleRay || a.Kind == SpeciesKind.Kalkan;
                bool bigSlow = a.Kind == SpeciesKind.Hammerhead || a.Kind == SpeciesKind.GiantGrouper || a.Kind == SpeciesKind.EagleRay;
                float swimAmp = a.Kind == SpeciesKind.Crab ? 0.015f
                    : a.Kind == SpeciesKind.EagleRay ? 0.13f
                    : bigSlow ? 0.065f
                    : Mathf.Clamp(0.035f + spd * 0.025f, 0.03f, 0.11f);
                float swimFreq = a.Kind == SpeciesKind.Crab ? 7f
                    : a.Kind == SpeciesKind.EagleRay ? 2.1f
                    : bigSlow ? (2.6f + spd * 1.1f)
                    : (5.5f + spd * 2.8f);
                _mpb.SetVector(SwimId, new Vector4(t * swimFreq + a.Phase, swimAmp, turn, 0f));
                _mpb.SetFloat(VerticalId, wingFlap ? 1f : 0f);
                _mpb.SetColor(TintId, Color.white);
                for (int m = 0; m < a.Renderers.Length; m++)
                    a.Renderers[m].SetPropertyBlock(_mpb);
            }
        }
    }
}
