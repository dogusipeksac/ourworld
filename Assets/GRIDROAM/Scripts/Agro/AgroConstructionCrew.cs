using System;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>
    /// Populates every farm building currently under construction (<see cref="AgroBuilding.ready"/> &gt; now)
    /// with realistic Mixamo construction worker NPCs wearing Blender hard hats, high-vis safety vests,
    /// and actively hammering at scaffolds, inspecting/bolting foundations, and hauling strapped timber planks.
    /// Workers cleanly despawn the instant their building finishes construction (naturally or via 2h Rewarded Ad speedup).
    /// </summary>
    [DefaultExecutionOrder(260)]
    public sealed class AgroConstructionCrew : MonoBehaviour
    {
        public const int MaxWorkersHigh = 24;
        public const int MaxWorkersMedium = 16;
        public const int MaxWorkersLow = 10;

        private enum WorkerRole { Hammer, Carry, Inspect }

        private struct Station
        {
            public Vector3 Pos;
            public Vector3 Face;
        }

        private sealed class SiteInfo
        {
            public FarmBuildingDef Def;
            public Vector3 Center;
            public float Width;
            public float Length;
            public float Height;
            public List<Station> Stations;
            public Vector3 BrickSpot;
            public readonly List<WorkerAgent> Workers = new List<WorkerAgent>();
        }

        private sealed class WorkerAgent
        {
            public string SiteId;
            public SiteInfo Site;
            public WorkerRole Role;
            public GameObject Root;
            public ProceduralHumanoid Hum;
            public MixamoPoseRetargeter Retargeter;
            public Transform LeftHandBone;
            public Transform RightHandBone;
            public Transform Prop;
            public ParticleSystem Dust;
            public int StationIdx;
            public int TargetStationIdx;
            public bool Walking;
            public bool CarryingLoaded;
            public bool NearPlayer;
            public float StateTimer;
            public float SwingPhase;
            public float LastStrikeFrac;
            public float WalkSpeed;
            public float Yaw;
        }

        private static readonly string[] BuilderNames =
        {
            "Usta Murat", "Usta Serkan", "Usta Metin", "Usta Hakan",
            "Usta Okan", "Usta Tolga", "Usta Volkan", "Usta Cengiz",
            "Usta Erkan", "Usta Sinan", "Usta Zafer", "Usta Levent"
        };

        private static readonly Color[] ShirtPalette =
        {
            new Color(0.20f, 0.30f, 0.44f), // Work denim blue
            new Color(0.26f, 0.28f, 0.31f), // Charcoal utility
            new Color(0.32f, 0.26f, 0.20f), // Khaki work shirt
            new Color(0.18f, 0.25f, 0.32f)  // Navy workshop
        };

        private static readonly Color SafetyYellow = new Color(0.96f, 0.74f, 0.05f);
        private static readonly Color ForemanWhite = new Color(0.93f, 0.94f, 0.96f);
        private static readonly Color VestOrange = new Color(0.98f, 0.40f, 0.04f);
        private static readonly Color VestLime = new Color(0.68f, 0.88f, 0.10f);
        private static readonly Color ReflectiveSilver = new Color(0.88f, 0.92f, 0.95f);

        private readonly Dictionary<string, SiteInfo> _sites = new Dictionary<string, SiteInfo>();
        private readonly List<WorkerAgent> _allWorkers = new List<WorkerAgent>();
        private readonly List<SiteInfo> _orderedSitesScratch = new List<SiteInfo>(16);
        private readonly List<float> _orderedDistSqScratch = new List<float>(16);
        private readonly List<int> _desiredCountsScratch = new List<int>(16);
        private AudioSource _audio;
        private AudioClip _hammerClip;
        private Camera _cachedMainCam;
        private Transform _crewRoot;
        private float _rebalanceTimer;
        private float _nextAudioTime;
        private int _serial;

        public int ActiveSiteCount => _sites.Count;
        public int ActiveWorkerCount => _allWorkers.Count;

        private void Awake()
        {
            _crewRoot = SimKit.Group("ConstructionCrew", transform);
            Transform sfxHost = SimKit.Group("HammerAudio", _crewRoot);
            _audio = SimAudio.Source(sfxHost.gameObject, false, 0.32f);
        }

        private void OnDestroy()
        {
            ClearAll();
        }

        public void ClearAll()
        {
            for (int i = 0; i < _allWorkers.Count; i++)
            {
                if (_allWorkers[i].Root != null) Destroy(_allWorkers[i].Root);
            }
            _allWorkers.Clear();
            _sites.Clear();
        }

        /// <summary>Updates whether <paramref name="def"/> is currently an active construction site.</summary>
        public void SetSiteActive(FarmBuildingDef def, bool active, bool emitCompletionBurst = false)
        {
            if (def == null || string.IsNullOrEmpty(def.id)) return;

            if (!active)
            {
                if (_sites.TryGetValue(def.id, out SiteInfo old))
                {
                    if (emitCompletionBurst && old.Workers.Count > 0)
                    {
                        GameFeelAudio.SpawnBurst(old.Center + Vector3.up * 1.4f, new Color(0.95f, 0.82f, 0.42f), count: 14, spread: 1.8f);
                    }
                    DespawnSiteWorkers(old);
                    _sites.Remove(def.id);
                    RebalanceBudget();
                }
                return;
            }

            if (_sites.ContainsKey(def.id)) return;

            float w = Mathf.Max(4f, def.w);
            float l = Mathf.Max(4f, def.l);
            float h = Mathf.Max(2.2f, def.h);
            var info = new SiteInfo
            {
                Def = def,
                Center = new Vector3(def.x, 0f, def.z),
                Width = w,
                Length = l,
                Height = h,
                Stations = BuildPerimeterStations(def, w, l, out Vector3 brickSpot),
                BrickSpot = brickSpot
            };
            _sites[def.id] = info;
            RebalanceBudget();
        }

        private static List<Station> BuildPerimeterStations(FarmBuildingDef def, float w, float l, out Vector3 brickSpot)
        {
            Quaternion rot = Quaternion.Euler(0f, def.yaw, 0f);
            Vector3 center = new Vector3(def.x, 0f, def.z);
            Vector3 ToWorld(float lx, float lz) => center + rot * new Vector3(lx, 0f, lz);

            float halfW = w * 0.5f;
            float halfL = l * 0.5f;
            // Outer scaffold sits at ±(halfW + 0.75) with ~0.35m half-depth; stand cleanly outside at +1.55m
            float sideX = halfW + 1.55f;
            float frontZ = halfL + 1.65f;
            float backZ = -(halfL + 1.65f);

            // Brick stack sits at local (0, 0, halfL + 1.2) — pickup spot stands just outside it
            brickSpot = ToWorld(0f, halfL + 2.05f);
            if (Mathf.Abs(brickSpot.z) < 2.5f) brickSpot = ToWorld(0f, -(halfL + 1.95f));

            var raw = new List<Station>(6)
            {
                new Station { Pos = ToWorld(-w * 0.28f, frontZ), Face = ToWorld(-w * 0.28f, halfL) },
                new Station { Pos = ToWorld(w * 0.28f, frontZ), Face = ToWorld(w * 0.28f, halfL) },
                new Station { Pos = ToWorld(sideX, -l * 0.22f), Face = ToWorld(halfW + 0.7f, -l * 0.22f) },
                new Station { Pos = ToWorld(sideX, l * 0.22f), Face = ToWorld(halfW + 0.7f, l * 0.22f) },
                new Station { Pos = ToWorld(-sideX, -l * 0.22f), Face = ToWorld(-(halfW + 0.7f), -l * 0.22f) },
                new Station { Pos = ToWorld(-sideX, l * 0.22f), Face = ToWorld(-(halfW + 0.7f), l * 0.22f) },
                new Station { Pos = ToWorld(-w * 0.25f, backZ), Face = ToWorld(-w * 0.25f, -halfL) },
                new Station { Pos = ToWorld(w * 0.25f, backZ), Face = ToWorld(w * 0.25f, -halfL) }
            };

            // Filter out any station that encroaches on the central farmyard road (|z| < 2.4m)
            var safe = new List<Station>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                if (Mathf.Abs(raw[i].Pos.z) >= 2.45f) safe.Add(raw[i]);
            }
            if (safe.Count < 2)
            {
                int fallbackCount = Mathf.Min(4, raw.Count);
                for (int i = 0; i < fallbackCount; i++) safe.Add(raw[i]);
            }
            return safe;
        }

        private int WorkerBudget()
        {
            GraphicsTier tier = GraphicsProfileManager.Instance != null
                ? GraphicsProfileManager.Instance.CurrentTier
                : GraphicsTier.High;
            return tier == GraphicsTier.Low ? MaxWorkersLow : tier == GraphicsTier.Medium ? MaxWorkersMedium : MaxWorkersHigh;
        }

        private void RebalanceBudget()
        {
            if (_sites.Count == 0) return;

            Vector3 refPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : AgroYard.Office;
            int budget = WorkerBudget();

            // Prioritize sites closest to the player so nearby sites get 2 workers (Hammer + Carry/Inspect)
            // while remaining sites still get at least 1 active builder within the mobile budget.
            _orderedSitesScratch.Clear();
            _orderedDistSqScratch.Clear();
            _desiredCountsScratch.Clear();
            foreach (SiteInfo s in _sites.Values)
            {
                float dSq = (s.Center - refPos).sqrMagnitude;
                int insertAt = _orderedSitesScratch.Count;
                while (insertAt > 0 && _orderedDistSqScratch[insertAt - 1] > dSq) insertAt--;
                _orderedSitesScratch.Insert(insertAt, s);
                _orderedDistSqScratch.Insert(insertAt, dSq);
                _desiredCountsScratch.Add(0);
            }

            int assigned = 0;

            // Pass 1: give every site at least 1 builder up to budget
            for (int i = 0; i < _orderedSitesScratch.Count; i++)
            {
                int count = assigned < budget ? 1 : 0;
                _desiredCountsScratch[i] = count;
                assigned += count;
            }

            // Pass 2: upgrade nearest sites to 2 builders (and largest nearby buildings up to 3 if budget allows)
            for (int i = 0; i < _orderedSitesScratch.Count && assigned < budget; i++)
            {
                _desiredCountsScratch[i]++;
                assigned++;
            }

            for (int i = 0; i < _orderedSitesScratch.Count; i++)
            {
                SiteInfo site = _orderedSitesScratch[i];
                int want = _desiredCountsScratch[i];
                while (site.Workers.Count > want)
                {
                    int last = site.Workers.Count - 1;
                    WorkerAgent w = site.Workers[last];
                    site.Workers.RemoveAt(last);
                    _allWorkers.Remove(w);
                    if (w.Root != null) Destroy(w.Root);
                }

                while (site.Workers.Count < want)
                {
                    WorkerRole role = PickRole(site.Workers.Count, site.Def.id);
                    WorkerAgent spawned = SpawnWorker(site, role, site.Workers.Count);
                    if (spawned == null) break;
                    spawned.Site = site;
                    site.Workers.Add(spawned);
                    _allWorkers.Add(spawned);
                }
            }
        }

        private static WorkerRole PickRole(int slotIndex, string siteId)
        {
            int hash = Math.Abs(siteId.GetHashCode());
            if (slotIndex == 0) return WorkerRole.Hammer;
            if (slotIndex == 1) return (hash & 1) == 0 ? WorkerRole.Carry : WorkerRole.Inspect;
            return WorkerRole.Inspect;
        }

        private void DespawnSiteWorkers(SiteInfo site)
        {
            for (int i = 0; i < site.Workers.Count; i++)
            {
                WorkerAgent w = site.Workers[i];
                _allWorkers.Remove(w);
                if (w.Root != null) Destroy(w.Root);
            }
            site.Workers.Clear();
        }

        private WorkerAgent SpawnWorker(SiteInfo site, WorkerRole role, int slot)
        {
            if (_crewRoot == null) _crewRoot = SimKit.Group("ConstructionCrew", transform);

            int idx = _serial++;
            string name = BuilderNames[idx % BuilderNames.Length];
            int stIdx = (slot * 2 + (Math.Abs(site.Def.id.GetHashCode()) % site.Stations.Count)) % site.Stations.Count;
            Station st = site.Stations[stIdx];

            GameObject holder = new GameObject($"ConstructionWorker_{site.Def.id}_{slot}_{name}");
            holder.transform.SetParent(_crewRoot, false);
            holder.transform.position = new Vector3(st.Pos.x, 0f, st.Pos.z);

            Vector3 lookDir = st.Face - st.Pos;
            lookDir.y = 0f;
            float yaw = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir.normalized).eulerAngles.y : 0f;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Color shirt = ShirtPalette[idx % ShirtPalette.Length];
            Color pants = new Color(0.14f, 0.17f, 0.22f);
            Color skin = RealisticCharacterFactory.DiverseSkinPalette[idx % RealisticCharacterFactory.DiverseSkinPalette.Length];
            Color hair = RealisticCharacterFactory.DiverseHairPalette[idx % RealisticCharacterFactory.DiverseHairPalette.Length];
            float height = 1.74f + (idx % 5) * 0.02f;

            ProceduralHumanoid fallback = PlayerModeController.Instance?.FootController?.Humanoid;
            ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                holder.transform,
                CharacterArchetype.Worker,
                fallback,
                shirt,
                pants,
                hair,
                skin,
                height: height,
                displayNameHint: name);

            if (hum == null)
            {
                Destroy(holder);
                return null;
            }

            hum.transform.localPosition = Vector3.zero;
            hum.transform.localRotation = Quaternion.identity;

            // Locate Mixamo bones for 1:1 hard hat, safety vest & world-aligned hand tool mounting
            Animator mixAnim = hum.GetComponentInChildren<Animator>(true);
            MixamoPoseRetargeter retargeter = hum.GetComponentInChildren<MixamoPoseRetargeter>(true);
            Transform headBone = (mixAnim != null && mixAnim.isHuman) ? mixAnim.GetBoneTransform(HumanBodyBones.Head) : hum.HeadPivot;
            Transform chestBone = (mixAnim != null && mixAnim.isHuman)
                ? (mixAnim.GetBoneTransform(HumanBodyBones.UpperChest) ?? mixAnim.GetBoneTransform(HumanBodyBones.Chest))
                : hum.SpinePivot;
            Transform leftHandBone = (mixAnim != null && mixAnim.isHuman) ? mixAnim.GetBoneTransform(HumanBodyBones.LeftHand) : hum.LeftElbowPivot;
            Transform rightHandBone = (mixAnim != null && mixAnim.isHuman) ? mixAnim.GetBoneTransform(HumanBodyBones.RightHand) : hum.RightElbowPivot;

            // Attach sculpted Blender Hard Hat (white for Foreman/Inspector, bright yellow for builders)
            if (headBone != null)
            {
                float inv = BoneMeterScale(headBone);
                GameObject hatRoot = new GameObject("WorkGear_HardHat");
                hatRoot.transform.SetParent(headBone, false);
                hatRoot.transform.localPosition = new Vector3(0f, 0.108f * inv, 0.005f * inv);
                hatRoot.transform.localScale = Vector3.one * (0.90f * inv);
                GameObject hatFbx = OurWorldModelLibrary.InstantiateModel("OW_HardHat", hatRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
                if (hatFbx != null)
                {
                    hatFbx.name = "WorkGear_HardHatMesh";
                    OurWorldModelLibrary.TintMaterialByKeyword(hatFbx, "GearFabric", role == WorkerRole.Inspect ? ForemanWhite : SafetyYellow);
                    OurWorldModelLibrary.TintMaterialByKeyword(hatFbx, "GearAccent", new Color(0.16f, 0.17f, 0.19f));
                }
            }

            // Attach sculpted Blender High-Vis Safety Vest with twin silver reflective stripes
            if (chestBone != null)
            {
                float inv = BoneMeterScale(chestBone);
                GameObject vestRoot = new GameObject("WorkGear_SafetyVest");
                vestRoot.transform.SetParent(chestBone, false);
                vestRoot.transform.localPosition = new Vector3(0f, 0.015f * inv, 0.006f * inv);
                vestRoot.transform.localScale = Vector3.one * (0.98f * inv);
                GameObject vestFbx = OurWorldModelLibrary.InstantiateModel("OW_SafetyVest", vestRoot.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
                if (vestFbx != null)
                {
                    vestFbx.name = "WorkGear_SafetyVestMesh";
                    Color vestCol = role == WorkerRole.Inspect ? VestLime : VestOrange;
                    OurWorldModelLibrary.TintMaterialByKeyword(vestFbx, "GearFabric", vestCol);
                    OurWorldModelLibrary.TintMaterialByKeyword(vestFbx, "GearAccent", ReflectiveSilver);
                }
            }

            // Create role-appropriate tool/material prop (positioned every LateUpdate directly onto live Mixamo palms!)
            Transform prop = CreateRoleProp(holder.transform, role);
            ParticleSystem dust = role == WorkerRole.Hammer
                ? SimSpray.Create("HammerDust", holder.transform, new Color(0.84f, 0.78f, 0.66f, 0.65f), 0.9f, 0.045f, 38f, 0.45f, 0.4f)
                : null;

            return new WorkerAgent
            {
                SiteId = site.Def.id,
                Role = role,
                Root = holder,
                Hum = hum,
                Retargeter = retargeter,
                LeftHandBone = leftHandBone,
                RightHandBone = rightHandBone,
                Prop = prop,
                Dust = dust,
                StationIdx = stIdx,
                TargetStationIdx = (stIdx + 1) % site.Stations.Count,
                Walking = role == WorkerRole.Carry,
                CarryingLoaded = role == WorkerRole.Carry,
                StateTimer = 3.5f + (idx % 4) * 1.4f,
                SwingPhase = (idx * 0.37f) % 1f,
                LastStrikeFrac = 0f,
                WalkSpeed = 1.25f + (idx % 3) * 0.14f,
                Yaw = yaw
            };
        }

        private static Transform CreateRoleProp(Transform parent, WorkerRole role)
        {
            if (role == WorkerRole.Hammer)
            {
                GameObject h = OurWorldModelLibrary.InstantiateModel("OW_BuilderHammer", parent, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
                if (h != null) { h.name = "WorkGear_Hammer"; return h.transform; }
            }
            else if (role == WorkerRole.Carry)
            {
                GameObject p = OurWorldModelLibrary.InstantiateModel("OW_TimberPlank", parent, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
                if (p != null) { p.name = "WorkGear_TimberPlank"; return p.transform; }
            }
            else
            {
                GameObject w = WorldKit.Place("Tool_RatchetWrench", parent, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, shadows: true, name: "WorkGear_Wrench");
                if (w != null) return w.transform;
                GameObject h = OurWorldModelLibrary.InstantiateModel("OW_BuilderHammer", parent, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
                if (h != null) { h.name = "WorkGear_Hammer"; return h.transform; }
            }
            return null;
        }

        private static float BoneMeterScale(Transform bone)
        {
            if (bone == null) return 1f;
            float s = Mathf.Abs(bone.lossyScale.y);
            return s > 0.0005f ? (1f / s) : 1f;
        }

        private void Update()
        {
            if (_sites.Count == 0) return;

            float dt = Time.deltaTime;
            if (dt <= 0f || dt > 0.25f) dt = 0.016f;

            _rebalanceTimer -= dt;
            if (_rebalanceTimer <= 0f)
            {
                _rebalanceTimer = 3.5f;
                if (_sites.Count > 8) RebalanceBudget();
            }

            Vector3 playerPos;
            if (PlayerModeController.Instance != null)
            {
                playerPos = PlayerModeController.Instance.ActiveWorldPosition;
            }
            else
            {
                if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
                playerPos = _cachedMainCam != null ? _cachedMainCam.transform.position : AgroYard.Office;
            }

            for (int i = 0; i < _allWorkers.Count; i++)
            {
                WorkerAgent w = _allWorkers[i];
                if (w.Root == null || w.Hum == null) { w.NearPlayer = false; continue; }
                SiteInfo site = w.Site;
                if (site == null && !_sites.TryGetValue(w.SiteId, out site)) { w.NearPlayer = false; continue; }

                // Keep far workers lightweight (Animator is already paused by MixamoNpcSkin > 44m)
                float distSq = (w.Root.transform.position - playerPos).sqrMagnitude;
                w.NearPlayer = distSq <= 58f * 58f;
                if (!w.NearPlayer) continue;

                TickWorker(w, site, dt, distSq);
            }
        }

        private void TickWorker(WorkerAgent w, SiteInfo site, float dt, float playerDistSq)
        {
            Transform tf = w.Root.transform;

            if (w.Role == WorkerRole.Carry)
            {
                TickCarrier(w, site, tf, dt);
                return;
            }

            if (w.Walking)
            {
                Station dst = site.Stations[w.TargetStationIdx];
                Vector3 to = dst.Pos - tf.position;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.28f)
                {
                    w.StationIdx = w.TargetStationIdx;
                    w.Walking = false;
                    w.StateTimer = w.Role == WorkerRole.Hammer ? 6.5f : 5.5f;
                    w.Hum.SetLocomotion(0f, true, 0f);
                }
                else
                {
                    Vector3 dir = to / dist;
                    float step = Mathf.Min(dist, w.WalkSpeed * dt);
                    Vector3 next = tf.position + dir * step;
                    next.y = 0f;
                    tf.position = next;
                    RotateToward(w, tf, dir, 240f, dt);
                    w.Hum.SetKneel(0f);
                    w.Hum.SetDualHandAction(false, default, default, 0f, 0f);
                    w.Hum.SetLocomotion(w.WalkSpeed, true, 0f, dir);
                }
                return;
            }

            // Working at current station
            Station cur = site.Stations[w.StationIdx];
            Vector3 faceDir = cur.Face - tf.position;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f) RotateToward(w, tf, faceDir.normalized, 260f, dt);
            w.Hum.SetLocomotion(0f, true, 0f);

            w.StateTimer -= dt;
            if (w.StateTimer <= 0f)
            {
                w.TargetStationIdx = (w.StationIdx + 1) % site.Stations.Count;
                w.Walking = true;
                w.Hum.SetKneel(0f);
                w.Hum.SetDualHandAction(false, default, default, 0f, 0f);
                w.Hum.SetTalking(false);
                return;
            }

            Vector3 f = tf.forward;
            Vector3 r = tf.right;
            Vector3 o = tf.position;

            if (w.Role == WorkerRole.Hammer)
            {
                // Rhythmic carpenter hammering toward the scaffold/wall
                float prev = w.SwingPhase;
                w.SwingPhase = (w.SwingPhase + dt * 1.45f) % 1f;
                // Sharp strike down around phase 0.25, raised backswing around phase 0.72
                float arc = Mathf.Sin(w.SwingPhase * Mathf.PI * 2f);
                float raise = Mathf.Clamp01(-arc);   // 0..1 backswing
                float strike = Mathf.Clamp01(arc);   // 0..1 forward impact

                Vector3 leftHand = o + f * 0.36f - r * 0.16f + Vector3.up * 1.18f;
                Vector3 rightHand = o
                    + f * (0.30f + strike * 0.24f - raise * 0.08f)
                    + r * (0.20f - strike * 0.04f)
                    + Vector3.up * (1.20f + raise * 0.34f - strike * 0.14f);

                w.Hum.SetKneel(0f);
                w.Hum.SetDualHandAction(true, leftHand, rightHand, 0.85f, 1f, 10f + strike * 7f, 6f, 0.01f);
                w.Hum.SetLookAtPoint(true, cur.Face + Vector3.up * 1.25f);

                // Emit subtle dust burst & wooden tap sound right at hammer strike apex
                if (prev < 0.25f && w.SwingPhase >= 0.25f)
                {
                    if (w.Dust != null)
                    {
                        w.Dust.transform.position = o + f * 0.62f + Vector3.up * 1.14f;
                        w.Dust.transform.rotation = Quaternion.LookRotation(-f + Vector3.up * 0.4f);
                        w.Dust.Emit(4);
                    }
                    if (_audio != null && playerDistSq < 18f * 18f && Time.time >= _nextAudioTime)
                    {
                        _nextAudioTime = Time.time + 0.42f;
                        float vol = Mathf.Clamp01(1f - Mathf.Sqrt(playerDistSq) / 18f) * 0.11f;
                        _audio.transform.position = o + Vector3.up * 1.2f;
                        if (_hammerClip == null) _hammerClip = SimAudio.Noise("agro_hammer", 0.72f);
                        _audio.PlayOneShot(_hammerClip, vol);
                    }
                }
            }
            else
            {
                // Foreman / Inspector: alternates between crouching to tighten foundation bolts & standing to inspect
                bool crouchPhase = w.StateTimer > 2.4f;
                if (crouchPhase)
                {
                    w.SwingPhase = (w.SwingPhase + dt * 1.8f) % 1f;
                    float turn = Mathf.Sin(w.SwingPhase * Mathf.PI * 2f);
                    Vector3 leftHand = o + f * 0.42f - r * 0.14f + Vector3.up * 0.44f;
                    Vector3 rightHand = o + f * (0.48f + turn * 0.05f) + r * (0.14f + turn * 0.08f) + Vector3.up * (0.40f + turn * 0.06f);
                    w.Hum.SetKneel(0.88f);
                    w.Hum.SetDualHandAction(true, leftHand, rightHand, 0.85f, 1f, 28f, 16f, 0.07f);
                    w.Hum.SetTalking(false);
                }
                else
                {
                    w.Hum.SetKneel(0f);
                    w.Hum.SetDualHandAction(false, default, default, 0f, 0f);
                    w.Hum.SetLookAtPoint(true, cur.Face + Vector3.up * 2.4f);
                    w.Hum.SetTalking(true, 1.5f);
                }
            }
        }

        private void TickCarrier(WorkerAgent w, SiteInfo site, Transform tf, float dt)
        {
            Vector3 targetPos = w.CarryingLoaded ? site.Stations[w.TargetStationIdx].Pos : site.BrickSpot;
            Vector3 to = targetPos - tf.position;
            to.y = 0f;
            float dist = to.magnitude;

            if (w.Walking)
            {
                if (dist < 0.32f)
                {
                    w.Walking = false;
                    w.StateTimer = 2.0f;
                    w.Hum.SetLocomotion(0f, true, 0f);
                }
                else
                {
                    Vector3 dir = to / dist;
                    float step = Mathf.Min(dist, w.WalkSpeed * dt);
                    Vector3 next = tf.position + dir * step;
                    next.y = 0f;
                    tf.position = next;
                    RotateToward(w, tf, dir, 220f, dt);
                    w.Hum.SetLocomotion(w.WalkSpeed, true, 0f, dir);
                }
            }
            else
            {
                w.Hum.SetLocomotion(0f, true, 0f);
                Vector3 face = (w.CarryingLoaded ? site.Stations[w.TargetStationIdx].Face : site.Center) - tf.position;
                face.y = 0f;
                if (face.sqrMagnitude > 0.001f) RotateToward(w, tf, face.normalized, 240f, dt);

                w.StateTimer -= dt;
                if (w.StateTimer <= 0f)
                {
                    w.CarryingLoaded = !w.CarryingLoaded;
                    if (w.CarryingLoaded)
                    {
                        w.TargetStationIdx = (w.TargetStationIdx + 1) % site.Stations.Count;
                    }
                    w.Walking = true;
                }
            }

            // Hold strapped timber planks across both hands (hipsDrop = 0 keeps Mixamo walking legs smooth!)
            if (w.Prop != null) w.Prop.gameObject.SetActive(w.CarryingLoaded);
            if (w.CarryingLoaded)
            {
                Vector3 f = tf.forward;
                Vector3 r = tf.right;
                Vector3 o = tf.position;
                float bob = w.Walking ? Mathf.Sin(Time.time * 7.5f) * 0.025f : 0f;
                Vector3 leftHand = o + f * 0.32f - r * 0.24f + Vector3.up * (1.00f + bob);
                Vector3 rightHand = o + f * 0.32f + r * 0.24f + Vector3.up * (1.00f - bob);
                w.Hum.SetKneel(0f);
                w.Hum.SetDualHandAction(true, leftHand, rightHand, 1f, 1f, 6f, 4f, 0f);
            }
            else
            {
                w.Hum.SetKneel(0f);
                w.Hum.SetDualHandAction(false, default, default, 0f, 0f);
            }
        }

        private static void RotateToward(WorkerAgent w, Transform tf, Vector3 dir, float degPerSec, float dt)
        {
            float targetYaw = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;
            w.Yaw = Mathf.MoveTowardsAngle(w.Yaw, targetYaw, degPerSec * dt);
            tf.rotation = Quaternion.Euler(0f, w.Yaw, 0f);
        }

        private void LateUpdate()
        {
            // Runs at [DefaultExecutionOrder(260)] right after MixamoPoseRetargeter (220),
            // anchoring every worker's hammer, wrench, and timber plank cleanly onto live Mixamo palms.
            for (int i = 0; i < _allWorkers.Count; i++)
            {
                WorkerAgent w = _allWorkers[i];
                if (!w.NearPlayer || w.Root == null || w.Prop == null || !w.Prop.gameObject.activeSelf) continue;

                Transform tf = w.Root.transform;
                Vector3 rPalm = GetPalmPos(w, left: false);
                Vector3 lPalm = GetPalmPos(w, left: true);

                if (w.Role == WorkerRole.Carry)
                {
                    Vector3 mid = (lPalm + rPalm) * 0.5f + tf.forward * 0.04f;
                    Vector3 span = rPalm - lPalm;
                    span.y = 0f;
                    if (span.sqrMagnitude < 0.0004f) span = tf.right;
                    Vector3 fwd = Vector3.Cross(span.normalized, Vector3.up).normalized;
                    if (Vector3.Dot(fwd, tf.forward) < 0f) fwd = -fwd;
                    w.Prop.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, Vector3.up));
                }
                else if (w.Role == WorkerRole.Hammer)
                {
                    float swingPitch = !w.Walking
                        ? Mathf.Lerp(55f, -35f, Mathf.Clamp01(Mathf.Sin(w.SwingPhase * Mathf.PI * 2f) * 0.5f + 0.5f))
                        : 125f;
                    Quaternion q = Quaternion.LookRotation(tf.forward, Vector3.up) * Quaternion.Euler(swingPitch, 0f, 0f);
                    w.Prop.SetPositionAndRotation(rPalm, q);
                }
                else
                {
                    float twist = !w.Walking ? Mathf.Sin(w.SwingPhase * Mathf.PI * 2f) * 32f : 0f;
                    Quaternion q = Quaternion.LookRotation(tf.forward, Vector3.up) * Quaternion.Euler(w.Walking ? 115f : 72f, 0f, twist);
                    w.Prop.SetPositionAndRotation(rPalm, q);
                }
            }
        }

        private static Vector3 GetPalmPos(WorkerAgent w, bool left)
        {
            if (w.Retargeter != null)
            {
                if (left && w.Retargeter.MixamoLeftHand != null) return w.Retargeter.PalmPosition(true);
                if (!left && w.Retargeter.MixamoRightHand != null) return w.Retargeter.PalmPosition(false);
            }
            Transform bone = left ? w.LeftHandBone : w.RightHandBone;
            if (bone != null) return bone.position;
            Transform tf = w.Root.transform;
            return tf.position + tf.forward * 0.3f + tf.right * (left ? -0.22f : 0.22f) + Vector3.up * 1.0f;
        }
    }
}
