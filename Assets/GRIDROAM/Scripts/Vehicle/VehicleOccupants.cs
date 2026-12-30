using System;
using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Vehicle
{
    /// <summary>
    /// Places real GRIDROAM Mixamo characters (Baris, Emre, Kaan, Selim, Elif, Defne, Ayla)
    /// dressed via <see cref="CharacterLook"/> inside moving vehicles (ambient traffic, Istanbul/district
    /// traffic, live AI yellow taxi, and autonomous K10 city bus) so cabin occupants share the EXACT same
    /// realistic character language, shaders, faces, hair, and outfits as the player and sidewalk NPCs.
    ///
    /// Steering-wheel hand-lock &amp; mobile GPU efficiency:
    /// - Uses exact per-chassis steering wheel coordinates matching <c>scripts/blender/fleetkit/cars.py</c>
    ///   and <c>IslandBusSystem</c>, then solves analytical 2-bone arm IK (<see cref="MixamoPoseRetargeter.SolveMixamoTwoBoneIk"/>)
    ///   directly on the Mixamo skeleton before baking static meshes via <see cref="SkinnedMeshRenderer.BakeMesh"/>.
    /// - Both palms are mathematically locked to the 9:30 &amp; 2:30 positions of each vehicle's steering wheel rim
    ///   with curled fingers, zero Animator CPU overhead, zero colliders, and LOD0/LOD1 registration.
    /// </summary>
    public static class VehicleOccupants
    {
        private static readonly string[] AdultCharacterKeys =
        {
            "Baris", "Emre", "Kaan", "Selim", "Elif", "Defne", "Ayla"
        };

        /// <summary>
        /// Snapshot of the exact Mixamo character(s) seated inside an occupied vehicle,
        /// used when the player carjacks the vehicle GTA-style so the exact same person is yanked onto the street!
        /// </summary>
        public struct OccupantSnapshot
        {
            public bool HasDriver;
            public string DriverKey;
            public int DriverLookSeed;
            public bool DriverIsElder;
            public bool DriverHasUniform;
            public Color DriverUniformColor;

            public bool HasPassenger;
            public string PassengerKey;
            public int PassengerLookSeed;
            public bool PassengerIsElder;
        }

        /// <summary>
        /// Zero-Update metadata component mounted on any moving vehicle that currently has a seated AI driver.
        /// Parked empty cars never carry an active profile so entering them stays calm &amp; empty.
        /// </summary>
        public sealed class OccupantProfile : MonoBehaviour
        {
            public OccupantSnapshot Data;
        }

        private sealed class PartBlueprint
        {
            public string Name;
            public Mesh Mesh;
            public Material[] Materials;
        }

        private sealed class BakedPose
        {
            public string Key;
            public bool IsElder;
            public float SeatedHeadTop;
            public Vector3 SolvedLeftPalmInSeat;
            public Vector3 SolvedRightPalmInSeat;
            public List<PartBlueprint> Parts;
        }

        private static readonly Dictionary<string, BakedPose> PoseCache = new Dictionary<string, BakedPose>(48);
        private static string _lastDriverKey;
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>(12);
        private static int _lastBakeFrame = -1;
        private static int _bakesThisFrame;

        private struct PendingBakeJob
        {
            public Transform Parent;
            public VehicleRig Rig;
            public string Name;
            public string CharacterKey;
            public string PoseBucketTag;
            public Vector3 LocalPos;
            public Quaternion LocalRot;
            public float AvailableHeadroom;
            public float? ExplicitScale;
            public bool IsDriver;
            public Vector3 WheelCenterInVehicle;
            public float WheelRadius;
            public float WheelTiltDeg;
            public int LookSeed;
            public Color? UniformColor;
        }

        private static readonly Queue<PendingBakeJob> DeferredBakeQueue = new Queue<PendingBakeJob>(24);
        private static DeferredBakeRunner _bakeRunner;

        private sealed class DeferredBakeRunner : MonoBehaviour
        {
            private void Update()
            {
                if (DeferredBakeQueue.Count == 0) return;

                // At most 1 uncached Mixamo BakeMesh per frame so traffic bursts NEVER hitch mobile devices!
                int budget = 1;
                while (DeferredBakeQueue.Count > 0 && budget > 0)
                {
                    PendingBakeJob job = DeferredBakeQueue.Dequeue();
                    if (job.Parent == null) continue;

                    string ck = job.IsDriver ? $"{job.CharacterKey}|Drv|{job.PoseBucketTag}" : $"{job.CharacterKey}|Pax";
                    bool wasCached = PoseCache.TryGetValue(ck, out BakedPose cp) && cp != null && cp.Parts != null && cp.Parts.Count > 0 && cp.Parts[0].Mesh != null;

                    var added = job.Rig != null ? new List<Renderer>(6) : null;
                    SpawnBakedMixamoPersonImmediate(
                        job.Parent, job.Name, job.CharacterKey, job.PoseBucketTag,
                        job.LocalPos, job.LocalRot, job.AvailableHeadroom, job.ExplicitScale,
                        job.IsDriver, job.WheelCenterInVehicle, job.WheelRadius, job.WheelTiltDeg,
                        job.LookSeed, job.UniformColor, added);

                    if (job.Rig != null && added != null && added.Count > 0)
                    {
                        job.Rig.RegisterCabinRenderers(added);
                    }

                    if (!wasCached) budget--;
                }
            }

            private void OnDestroy()
            {
                if (_bakeRunner == this) _bakeRunner = null;
            }
        }

        private static void EnsureBakeRunner()
        {
            if (_bakeRunner != null || !Application.isPlaying) return;
            GameObject go = new GameObject("OurWorld_VehicleOccupantsBakeRunner");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _bakeRunner = go.AddComponent<DeferredBakeRunner>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            foreach (BakedPose pose in PoseCache.Values)
            {
                if (pose?.Parts == null) continue;
                for (int i = 0; i < pose.Parts.Count; i++)
                {
                    Mesh m = pose.Parts[i].Mesh;
                    if (m != null)
                    {
                        if (Application.isPlaying) UnityEngine.Object.Destroy(m);
                        else UnityEngine.Object.DestroyImmediate(m);
                    }
                }
            }
            PoseCache.Clear();
            _lastDriverKey = null;
            PrefabCache.Clear();
            DeferredBakeQueue.Clear();
            _bakeRunner = null;
            _lastBakeFrame = -1;
            _bakesThisFrame = 0;
        }

        private static string PickDriverKey(string[] pool, int seed)
        {
            int idx = Mathf.Abs(seed) % pool.Length;
            string key = pool[idx];
            if (pool.Length > 1 && key == _lastDriverKey)
                key = pool[(idx + 1) % pool.Length];
            _lastDriverKey = key;
            return key;
        }

        /// <summary>
        /// Exact steering wheel rim geometry in local <see cref="VehicleRig.Shell"/> space,
        /// matching <c>scripts/blender/fleetkit/interior.py</c> verbatim (37cm standard / 36cm GT diameter).
        /// </summary>
        public static void GetSteeringWheelSpec(CoachStyle style, out Vector3 center, out float radius, out float tiltDeg)
        {
            Chassis c = Chassis.Of(style);
            float dashZ = c.front - 0.28f;
            float dashY = c.belt - 0.08f;
            center = new Vector3(-0.38f, dashY + 0.07f, dashZ - 0.30f);
            radius = style == CoachStyle.GT ? 0.180f : 0.185f;
            tiltDeg = 24f;
        }

        /// <summary>
        /// Exact 9:30 and 2:30 grip targets on the tilted steering wheel rim in vehicle-local space.
        /// </summary>
        public static void GetSteeringWheelGripTargets(
            Vector3 wheelCenter,
            float wheelRadius,
            float wheelTiltDeg,
            out Vector3 leftGrip,
            out Vector3 rightGrip)
        {
            float tilt = wheelTiltDeg * Mathf.Deg2Rad;
            // 9:30 & 2:30 positions sit slightly above center (+20 deg) so forearms clear the thighs cleanly
            float dx = wheelRadius * 0.94f;
            float dy = wheelRadius * 0.32f;
            float yOff = dy * Mathf.Cos(tilt);
            float zOff = dy * Mathf.Sin(tilt);
            leftGrip = wheelCenter + new Vector3(-dx, yOff, zOff);
            rightGrip = wheelCenter + new Vector3(+dx, yOff, zOff);
        }

        /// <summary>
        /// Computes exact seat-cushion origin in local vehicle coordinates matching <see cref="Chassis.Of(CoachStyle)"/>
        /// at ergonomic driving distance behind the steering wheel (~0.47m) so real human arms bend naturally
        /// and grip the wheel rim with zero gap while the head clears every roof (including GT/Coupe).
        /// </summary>
        public static Vector3 GetSeatLocalPosition(CoachStyle style, bool isPassenger, out float availableHeadroom)
        {
            Chassis c = Chassis.Of(style);
            bool van = style == CoachStyle.Van;
            bool truck = style == CoachStyle.Pickup;
            bool gt = style == CoachStyle.GT;

            // Matches cars.py seat layout: cushion sits at seat_y + 0.04 (thickness 0.13 -> top at seat_y + 0.105)
            bool lowSport = style == CoachStyle.GT || style == CoachStyle.Coupe;
            float seatY = lowSport
                ? Mathf.Clamp(c.height - 1.01f, 0.22f, 0.68f)
                : Mathf.Clamp(c.height - 0.98f, 0.26f, 0.68f);
            float baseSeatZ = van ? 0.84f : truck ? 0.14f : gt ? -0.06f : -0.22f;

            // Place seated pelvis at realistic ergonomic reach behind the steering wheel (~0.50m behind wheel center)
            // so the back stays close to the seat bolster while arms bend naturally (~135 deg) onto the wheel rim.
            GetSteeringWheelSpec(style, out Vector3 swCenter, out _, out _);
            float ergonomicZ = isPassenger
                ? baseSeatZ + 0.02f
                : Mathf.Clamp(swCenter.z - 0.50f, baseSeatZ - 0.04f, swCenter.z - 0.42f);

            // Headroom from cushion top to interior roof headliner (extra margin on low-slung GT/Coupe rooflines)
            float roofMargin = lowSport ? 0.135f : 0.095f;
            availableHeadroom = Mathf.Max(0.64f, (c.height - roofMargin) - seatY);

            float seatX = isPassenger ? 0.38f : -0.38f;
            return new Vector3(seatX, seatY + 0.07f, ergonomicZ);
        }

        public static bool TryCaptureOccupants(GameObject vehicleObj, out OccupantSnapshot snapshot)
        {
            snapshot = default;
            if (vehicleObj == null) return false;
            OccupantProfile profile = vehicleObj.GetComponentInParent<OccupantProfile>()
                                      ?? vehicleObj.GetComponentInChildren<OccupantProfile>(true);
            if (profile == null || (!profile.Data.HasDriver && !profile.Data.HasPassenger)) return false;
            snapshot = profile.Data;
            return true;
        }

        /// <summary>
        /// Diagnostic/test helper: returns the exact solved left &amp; right palm positions in vehicle-local space
        /// for any <see cref="CoachStyle"/> driver so automated tests can assert millimeter wheel-rim contact.
        /// </summary>
        public static bool TryMeasureDriverPalmsInVehicle(
            CoachStyle style,
            int seed,
            out Vector3 leftPalmInCar,
            out Vector3 rightPalmInCar)
        {
            leftPalmInCar = Vector3.zero;
            rightPalmInCar = Vector3.zero;
            int s = Mathf.Abs(seed);
            string key = AdultCharacterKeys[s % AdultCharacterKeys.Length];
            Vector3 seatPos = GetSeatLocalPosition(style, isPassenger: false, out float headroom);
            GetSteeringWheelSpec(style, out Vector3 swCenter, out float swRadius, out float swTilt);
            float personScale = ComputePersonScale(headroom, explicitScale: null);
            BakedPose pose = GetOrBakePose(key, isDriver: true, $"Car_{style}", seatPos, swCenter, swRadius, swTilt, personScale);
            if (pose == null) return false;
            leftPalmInCar = seatPos + pose.SolvedLeftPalmInSeat * personScale;
            rightPalmInCar = seatPos + pose.SolvedRightPalmInSeat * personScale;
            return true;
        }

        /// <summary>
        /// Attaches a real baked Mixamo seated driver (with IK-locked hands on the steering wheel rim!)
        /// and ~38% front passenger inside a moving <see cref="VehicleRig"/>, registering renderers into LOD0 &amp; LOD1.
        /// </summary>
        public static GameObject AttachToRig(VehicleRig rig, int seed, bool allowFrontPassenger = true)
        {
            if (rig == null || rig.Shell == null) return null;
            Transform existing = rig.Shell.Find("TrafficOccupants");
            if (existing != null) return existing.gameObject;

            int s = Mathf.Abs(seed);
            GameObject root = new GameObject("TrafficOccupants") { layer = rig.Shell.gameObject.layer };
            root.transform.SetParent(rig.Shell, false);

            var addedRenderers = new List<Renderer>(16);

            // 1. Seated Mixamo Driver with analytical 2-bone IK locking both palms onto this CoachStyle's exact wheel rim
            Vector3 driverPos = GetSeatLocalPosition(rig.Style, isPassenger: false, out float driverHeadroom);
            GetSteeringWheelSpec(rig.Style, out Vector3 swCenter, out float swRadius, out float swTilt);
            string driverKey = PickDriverKey(AdultCharacterKeys, s);
            int driverLookSeed = s * 7919 + 137;
            Color? driverUniform = rig.Style == CoachStyle.Patrol ? new Color(0.14f, 0.22f, 0.38f) : (Color?)null;

            SpawnBakedMixamoPerson(
                root.transform,
                "Driver",
                driverKey,
                $"Car_{rig.Style}",
                driverPos,
                Quaternion.identity,
                driverHeadroom,
                explicitScale: null,
                isDriver: true,
                wheelCenterInVehicle: swCenter,
                wheelRadius: swRadius,
                wheelTiltDeg: swTilt,
                lookSeed: driverLookSeed,
                uniformColor: driverUniform,
                addedRenderers);

            var snap = new OccupantSnapshot
            {
                HasDriver = true,
                DriverKey = driverKey,
                DriverLookSeed = driverLookSeed,
                DriverIsElder = driverKey == "Selim" || driverKey == "Ayla",
                DriverHasUniform = driverUniform.HasValue,
                DriverUniformColor = driverUniform ?? Color.white
            };

            // 2. Optional Front-Seat Mixamo Passenger (50% of traffic cars, never inside single-driver Patrol cabs)
            if (allowFrontPassenger && rig.Style != CoachStyle.Patrol && ((s & 1) == 1))
            {
                Vector3 paxPos = GetSeatLocalPosition(rig.Style, isPassenger: true, out float paxHeadroom);
                string paxKey = AdultCharacterKeys[(s + 3) % AdultCharacterKeys.Length];
                if (paxKey == driverKey) paxKey = AdultCharacterKeys[(s + 4) % AdultCharacterKeys.Length];
                int paxLookSeed = s * 6151 + 521;
                SpawnBakedMixamoPerson(
                    root.transform,
                    "FrontPassenger",
                    paxKey,
                    "Pax",
                    paxPos,
                    Quaternion.Euler(0f, -6f, 0f),
                    paxHeadroom * 0.97f,
                    explicitScale: null,
                    isDriver: false,
                    wheelCenterInVehicle: Vector3.zero,
                    wheelRadius: 0f,
                    wheelTiltDeg: 0f,
                    lookSeed: paxLookSeed,
                    uniformColor: null,
                    addedRenderers);

                snap.HasPassenger = true;
                snap.PassengerKey = paxKey;
                snap.PassengerLookSeed = paxLookSeed;
                snap.PassengerIsElder = paxKey == "Selim" || paxKey == "Ayla";
            }

            OccupantProfile profile = rig.gameObject.GetComponent<OccupantProfile>();
            if (profile == null) profile = rig.gameObject.AddComponent<OccupantProfile>();
            profile.Data = snap;

            if (addedRenderers.Count > 0)
            {
                rig.RegisterCabinRenderers(addedRenderers);
            }
            return root;
        }

        /// <summary>
        /// Builds a standalone real Mixamo seated driver (e.g., for the live AI Yellow Taxi or autonomous K10 City Bus)
        /// with palms locked onto the vehicle's actual steering wheel rim, cleanly toggleable via SetActive(false).
        /// </summary>
        public static GameObject CreateStandaloneDriver(
            Transform parent,
            string name,
            Vector3 localSeatPos,
            float scale = 0.94f,
            int seed = 3,
            bool useUniform = false,
            bool useTaxiShirt = false,
            Vector3? wheelCenterInParent = null,
            float wheelRadius = 0.175f,
            float wheelTiltDeg = 24f,
            string poseBucketTag = "Standalone")
        {
            if (parent == null) return null;

            int s = Mathf.Abs(seed);
            GameObject holder = new GameObject(name) { layer = parent.gameObject.layer };
            holder.transform.SetParent(parent, false);

            string[] driverKeys = { "Baris", "Emre", "Selim", "Kaan" };
            string key = PickDriverKey(driverKeys, s);
            int lookSeed = s * 4999 + 73;

            Color? uniform = useUniform
                ? new Color(0.14f, 0.28f, 0.48f)
                : useTaxiShirt
                    ? new Color(0.24f, 0.30f, 0.38f)
                    : (Color?)null;

            Vector3 swCenter = wheelCenterInParent ?? (localSeatPos + new Vector3(0f, 0.35f, 0.45f));

            SpawnBakedMixamoPerson(
                holder.transform,
                "SeatedDriverBody",
                key,
                poseBucketTag,
                localSeatPos,
                Quaternion.identity,
                availableHeadroom: 0.92f,
                explicitScale: scale,
                isDriver: true,
                wheelCenterInVehicle: swCenter,
                wheelRadius: wheelRadius,
                wheelTiltDeg: wheelTiltDeg,
                lookSeed: lookSeed,
                uniformColor: uniform,
                outRenderers: null);

            OccupantProfile profile = holder.AddComponent<OccupantProfile>();
            profile.Data = new OccupantSnapshot
            {
                HasDriver = true,
                DriverKey = key,
                DriverLookSeed = lookSeed,
                DriverIsElder = key == "Selim" || key == "Ayla",
                DriverHasUniform = uniform.HasValue,
                DriverUniformColor = uniform ?? Color.white
            };

            return holder;
        }

        /// <summary>
        /// Populates seated real Mixamo commuters inside the hollow K10 City Bus cabin so passengers are
        /// clearly recognizable through the panoramic windows in the same character art style as outside NPCs.
        /// </summary>
        public static GameObject CreateBusPassengers(Transform busRoot)
        {
            if (busRoot == null) return null;
            Transform existing = busRoot.Find("BusSeatedPassengers");
            if (existing != null) return existing.gameObject;

            GameObject group = new GameObject("BusSeatedPassengers") { layer = busRoot.gameObject.layer };
            group.transform.SetParent(busRoot, false);

            (Vector3 pos, float yaw, float scale, string key)[] seats =
            {
                (new Vector3(-0.84f, 1.18f,  1.65f),   4f, 0.95f, "Elif"),
                (new Vector3( 0.84f, 1.18f,  1.50f),  -6f, 0.94f, "Emre"),
                (new Vector3(-0.84f, 1.18f, -0.15f),   8f, 0.93f, "Defne"),
                (new Vector3(-0.84f, 1.18f, -1.75f),  -4f, 0.96f, "Selim"),
                (new Vector3( 0.84f, 1.18f, -1.95f),   6f, 0.92f, "Ayla"),
                (new Vector3( 0.84f, 1.18f, -3.35f),  -5f, 0.95f, "Kaan")
            };

            for (int i = 0; i < seats.Length; i++)
            {
                var st = seats[i];
                SpawnBakedMixamoPerson(
                    group.transform,
                    $"BusPassenger_{i:00}_{st.key}",
                    st.key,
                    "Pax",
                    st.pos,
                    Quaternion.Euler(0f, st.yaw, 0f),
                    availableHeadroom: 1.05f,
                    explicitScale: st.scale,
                    isDriver: false,
                    wheelCenterInVehicle: Vector3.zero,
                    wheelRadius: 0f,
                    wheelTiltDeg: 0f,
                    lookSeed: (i + 1) * 8191 + 41,
                    uniformColor: null,
                    outRenderers: null);
            }

            return group;
        }

        private static float ComputePersonScale(float availableHeadroom, float? explicitScale)
        {
            if (explicitScale.HasValue) return explicitScale.Value;
            // Average seated adult cushion-to-head-top is ~0.87m
            return Mathf.Clamp(availableHeadroom / 0.87f, 0.82f, 0.97f);
        }

        private static void SpawnBakedMixamoPerson(
            Transform parent,
            string name,
            string characterKey,
            string poseBucketTag,
            Vector3 localPos,
            Quaternion localRot,
            float availableHeadroom,
            float? explicitScale,
            bool isDriver,
            Vector3 wheelCenterInVehicle,
            float wheelRadius,
            float wheelTiltDeg,
            int lookSeed,
            Color? uniformColor,
            List<Renderer> outRenderers)
        {
            // During PlayMode traffic bursts, cap synchronous uncached BakeMesh calls to 1/frame
            // and stagger remaining uncached occupants smoothly across subsequent frames (0 stutter!).
            if (Application.isPlaying && outRenderers != null)
            {
                string ck = isDriver ? $"{characterKey}|Drv|{poseBucketTag}" : $"{characterKey}|Pax";
                bool alreadyCached = PoseCache.TryGetValue(ck, out BakedPose cp) && cp != null && cp.Parts != null && cp.Parts.Count > 0 && cp.Parts[0].Mesh != null;
                if (!alreadyCached)
                {
                    int f = Time.frameCount;
                    if (f != _lastBakeFrame)
                    {
                        _lastBakeFrame = f;
                        _bakesThisFrame = 0;
                    }
                    if (_bakesThisFrame >= 1)
                    {
                        VehicleRig rig = parent != null ? parent.GetComponentInParent<VehicleRig>() : null;
                        DeferredBakeQueue.Enqueue(new PendingBakeJob
                        {
                            Parent = parent,
                            Rig = rig,
                            Name = name,
                            CharacterKey = characterKey,
                            PoseBucketTag = poseBucketTag,
                            LocalPos = localPos,
                            LocalRot = localRot,
                            AvailableHeadroom = availableHeadroom,
                            ExplicitScale = explicitScale,
                            IsDriver = isDriver,
                            WheelCenterInVehicle = wheelCenterInVehicle,
                            WheelRadius = wheelRadius,
                            WheelTiltDeg = wheelTiltDeg,
                            LookSeed = lookSeed,
                            UniformColor = uniformColor
                        });
                        EnsureBakeRunner();
                        return;
                    }
                    _bakesThisFrame++;
                }
            }

            SpawnBakedMixamoPersonImmediate(
                parent, name, characterKey, poseBucketTag, localPos, localRot,
                availableHeadroom, explicitScale, isDriver, wheelCenterInVehicle,
                wheelRadius, wheelTiltDeg, lookSeed, uniformColor, outRenderers);
        }

        private static void SpawnBakedMixamoPersonImmediate(
            Transform parent,
            string name,
            string characterKey,
            string poseBucketTag,
            Vector3 localPos,
            Quaternion localRot,
            float availableHeadroom,
            float? explicitScale,
            bool isDriver,
            Vector3 wheelCenterInVehicle,
            float wheelRadius,
            float wheelTiltDeg,
            int lookSeed,
            Color? uniformColor,
            List<Renderer> outRenderers)
        {
            if (parent == null) return;
            float scale = ComputePersonScale(availableHeadroom, explicitScale);
            BakedPose pose = GetOrBakePose(
                characterKey,
                isDriver,
                poseBucketTag,
                localPos,
                wheelCenterInVehicle,
                wheelRadius,
                wheelTiltDeg,
                scale);
            if (pose == null || pose.Parts == null || pose.Parts.Count == 0) return;

            GameObject person = new GameObject(name) { layer = parent.gameObject.layer };
            person.transform.SetParent(parent, false);
            person.transform.localPosition = localPos;
            person.transform.localRotation = localRot;
            person.transform.localScale = Vector3.one * scale;

            var personRenderers = new Renderer[pose.Parts.Count];
            for (int i = 0; i < pose.Parts.Count; i++)
            {
                PartBlueprint bp = pose.Parts[i];
                GameObject partGo = new GameObject(bp.Name) { layer = person.layer };
                partGo.transform.SetParent(person.transform, false);
                partGo.AddComponent<MeshFilter>().sharedMesh = bp.Mesh;
                MeshRenderer mr = partGo.AddComponent<MeshRenderer>();
                mr.sharedMaterials = bp.Materials;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false; // Interior cabin occupants skip shadow-receive overhead on mobile
                personRenderers[i] = mr;
                if (outRenderers != null) outRenderers.Add(mr);
            }

            // Apply the EXACT same CharacterLook shader palette (skin, hair, jackets, tops, denim) as walking NPCs!
            CharacterLook.Dress(
                personRenderers,
                lookSeed,
                elder: pose.IsElder,
                uniform: uniformColor,
                darkCoat: false,
                isChild: false,
                deterministic: true);
        }

        // ==================== ONE-TIME MIXAMO HUMANOID IK POSE BAKER ====================

        private static BakedPose GetOrBakePose(
            string key,
            bool isDriver,
            string poseBucketTag,
            Vector3 seatPosInVehicle,
            Vector3 wheelCenterInVehicle,
            float wheelRadius,
            float wheelTiltDeg,
            float personScale)
        {
            string cacheKey = isDriver ? $"{key}|Drv|{poseBucketTag}" : $"{key}|Pax";
            if (PoseCache.TryGetValue(cacheKey, out BakedPose cached) &&
                cached != null && cached.Parts != null && cached.Parts.Count > 0 && cached.Parts[0].Mesh != null)
            {
                return cached;
            }

            if (!PrefabCache.TryGetValue(key, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>(MixamoNpcSkin.ResourceFolder + "NPC_" + key);
                if (prefab == null)
                {
                    if (!PrefabCache.TryGetValue("Baris", out prefab))
                    {
                        prefab = Resources.Load<GameObject>(MixamoNpcSkin.ResourceFolder + "NPC_Baris");
                        PrefabCache["Baris"] = prefab;
                    }
                }
                PrefabCache[key] = prefab;
            }
            if (prefab == null) return null;

            GameObject temp = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            temp.name = $"__BakeTemp_{key}";
            temp.SetActive(true);

            try
            {
                Animator anim = temp.GetComponentInChildren<Animator>(true);
                if (anim == null || !anim.isHuman) return null;
                anim.enabled = false;

                Transform root = anim.transform;
                Quaternion rootInv = Quaternion.Inverse(root.rotation);

                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                Transform neck = anim.GetBoneTransform(HumanBodyBones.Neck);
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);

                Transform lUArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform lLArm = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);

                Transform rUArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform rLArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);

                Transform lULeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                Transform lLLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);

                Transform rULeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Transform rLLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);

                if (hips == null || spine == null || head == null) return null;

                // 1. Calibrate Mixamo rest/T-pose bind rotations identically to MixamoPoseRetargeter
                Quaternion qHipsBind = BindInRoot(rootInv, hips);
                Quaternion qSpineBind = BindInRoot(rootInv, spine);
                Quaternion qChestBind = BindInRoot(rootInv, chest);
                Quaternion qUpperChestBind = BindInRoot(rootInv, upperChest);
                Quaternion qNeckBind = BindInRoot(rootInv, neck);
                Quaternion qHeadBind = BindInRoot(rootInv, head);

                Quaternion qLUArmBind = DownAlignedBind(rootInv, lUArm, lLArm);
                Quaternion qLLArmBind = DownAlignedBind(rootInv, lLArm, lHand);
                Quaternion qLHandBind = lHand != null && lLArm != null
                    ? AlignDirToDown(rootInv, lLArm.position, lHand.position, lHand.rotation)
                    : Quaternion.identity;

                Quaternion qRUArmBind = DownAlignedBind(rootInv, rUArm, rLArm);
                Quaternion qRLArmBind = DownAlignedBind(rootInv, rLArm, rHand);
                Quaternion qRHandBind = rHand != null && rLArm != null
                    ? AlignDirToDown(rootInv, rLArm.position, rHand.position, rHand.rotation)
                    : Quaternion.identity;

                Quaternion qLULegBind = DownAlignedBind(rootInv, lULeg, lLLeg);
                Quaternion qLLLegBind = DownAlignedBind(rootInv, lLLeg, lFoot);
                Quaternion qLFootBind = BindInRoot(rootInv, lFoot);

                Quaternion qRULegBind = DownAlignedBind(rootInv, rULeg, rLLeg);
                Quaternion qRLLegBind = DownAlignedBind(rootInv, rLLeg, rFoot);
                Quaternion qRFootBind = BindInRoot(rootInv, rFoot);

                Vector3 lPalmOffset = MeasurePalmOffset(anim, lLArm, lHand, HumanBodyBones.LeftMiddleProximal);
                Vector3 rPalmOffset = MeasurePalmOffset(anim, rLArm, rHand, HumanBodyBones.RightMiddleProximal);

                // Capture anatomical Mixamo hand frame (finger dir, thumb-side dir, palm normal, finger curl axes & thumb wrap)
                // in bind pose — identical math to HandGripLayer so baked fingers wrap naturally around the leather rim!
                HandRigData lRig = CaptureHandRig(anim, left: true, lUArm, lLArm, lHand, HumanBodyBones.LeftThumbProximal);
                HandRigData rRig = CaptureHandRig(anim, left: false, rUArm, rLArm, rHand, HumanBodyBones.RightThumbProximal);
                if (lRig.Valid) lPalmOffset = lRig.PalmLocal;
                if (rRig.Valid) rPalmOffset = rRig.PalmLocal;

                // 2. Apply clean base seated posture (legs bent 90 deg into footwell, upright spine)
                Quaternion mixRot = root.rotation;
                ApplyBone(hips, mixRot, Quaternion.identity, qHipsBind);
                ApplyTorsoPitch(mixRot, spine, chest, upperChest, neck, head,
                    qSpineBind, qChestBind, qUpperChestBind, qNeckBind, qHeadBind,
                    spinePitchDeg: isDriver ? -4f : -6f, headYawDeg: isDriver ? 0f : -9f);

                ApplyBone(lULeg, mixRot, Quaternion.Euler(-86f, 4f, -4f), qLULegBind);
                ApplyBone(lLLeg, mixRot, Quaternion.Euler(-4f, 4f, -2f), qLLLegBind);
                ApplyBone(lFoot, mixRot, Quaternion.Euler(6f, 0f, 0f), qLFootBind);

                ApplyBone(rULeg, mixRot, Quaternion.Euler(-86f, -4f, 4f), qRULegBind);
                ApplyBone(rLLeg, mixRot, Quaternion.Euler(-4f, -4f, 2f), qRLLegBind);
                ApplyBone(rFoot, mixRot, Quaternion.Euler(6f, 0f, 0f), qRFootBind);

                // Seat cushion anchor = bottom of seated pelvis
                Vector3 anchorPos = new Vector3(hips.position.x, hips.position.y - 0.13f, hips.position.z);
                Vector3 solvedLeftPalm = Vector3.zero;
                Vector3 solvedRightPalm = Vector3.zero;

                // 3. Arms & Hands
                if (isDriver && lUArm != null && lLArm != null && lHand != null && rUArm != null && rLArm != null && rHand != null)
                {
                    // Pre-pose arms forward so IK bends naturally outward-downward
                    ApplyBone(lUArm, mixRot, Quaternion.Euler(-52f, 8f, -8f), qLUArmBind);
                    ApplyBone(lLArm, mixRot, Quaternion.Euler(-88f, 14f, 0f), qLLArmBind);
                    ApplyBone(lHand, mixRot, Quaternion.Euler(-88f, 14f, -18f), qLHandBind);

                    ApplyBone(rUArm, mixRot, Quaternion.Euler(-52f, -8f, 8f), qRUArmBind);
                    ApplyBone(rLArm, mixRot, Quaternion.Euler(-88f, -14f, 0f), qRLArmBind);
                    ApplyBone(rHand, mixRot, Quaternion.Euler(-88f, -14f, 18f), qRHandBind);

                    // Compute exact steering wheel 9:30 & 2:30 rim targets in unscaled bake space!
                    float invScale = 1f / Mathf.Max(0.5f, personScale);
                    GetSteeringWheelGripTargets(wheelCenterInVehicle, wheelRadius, wheelTiltDeg, out Vector3 leftCar, out Vector3 rightCar);
                    Vector3 leftTarget = anchorPos + (leftCar - seatPosInVehicle) * invScale;
                    Vector3 rightTarget = anchorPos + (rightCar - seatPosInVehicle) * invScale;

                    float lL1 = Vector3.Distance(lUArm.position, lLArm.position);
                    float lL2 = Vector3.Distance(lLArm.position, lHand.TransformPoint(lPalmOffset));
                    float rL1 = Vector3.Distance(rUArm.position, rLArm.position);
                    float rL2 = Vector3.Distance(rLArm.position, rHand.TransformPoint(rPalmOffset));

                    // If shorter arms or stretched sport cockpit need extra reach, lean torso naturally forward first!
                    float lShort = Vector3.Distance(lUArm.position, leftTarget) - (lL1 + lL2) * 0.94f;
                    float rShort = Vector3.Distance(rUArm.position, rightTarget) - (rL1 + rL2) * 0.94f;
                    float maxShort = Mathf.Max(lShort, rShort);
                    if (maxShort > 0f)
                    {
                        float leanForwardDeg = Mathf.Clamp(maxShort * 165f, 3f, 22f);
                        ApplyTorsoPitch(mixRot, spine, chest, upperChest, neck, head,
                            qSpineBind, qChestBind, qUpperChestBind, qNeckBind, qHeadBind,
                            spinePitchDeg: -4f + leanForwardDeg, headYawDeg: 0f);
                    }

                    // If still slightly short on extreme cabins (e.g., GT), adjust seat rail anchor forward smoothly
                    lShort = Vector3.Distance(lUArm.position, leftTarget) - (lL1 + lL2) * 0.96f;
                    rShort = Vector3.Distance(rUArm.position, rightTarget) - (rL1 + rL2) * 0.96f;
                    float remainShort = Mathf.Max(lShort, rShort);
                    if (remainShort > 0.005f)
                    {
                        float railShift = Mathf.Min(remainShort + 0.02f, 0.16f);
                        anchorPos.z -= railShift;
                        leftTarget = anchorPos + (leftCar - seatPosInVehicle) * invScale;
                        rightTarget = anchorPos + (rightCar - seatPosInVehicle) * invScale;
                    }

                    // 3a. Initial 2-bone arm IK onto the 9:30 & 2:30 wheel rim centers
                    Vector3 lPole = new Vector3(-0.55f, -0.84f, -0.05f);
                    Vector3 rPole = new Vector3(0.55f, -0.84f, -0.05f);
                    MixamoPoseRetargeter.SolveMixamoTwoBoneIk(
                        lUArm, lLArm, lHand, lL1, lL2, leftTarget, poleDir: lPole, weight: 1f, endOffset: lPalmOffset);
                    MixamoPoseRetargeter.SolveMixamoTwoBoneIk(
                        rUArm, rLArm, rHand, rL1, rL2, rightTarget, poleDir: rPole, weight: 1f, endOffset: rPalmOffset);

                    // 3b. Fit wrist orientation, forearm roll & 15-bone finger/thumb wrap directly around the 1.7 cm leather rim!
                    const float rimTubeRadius = 0.017f;
                    float tiltRad = wheelTiltDeg * Mathf.Deg2Rad;
                    // Wheel plane basis (in Mixamo root space: +X right, +Y up, +Z forward)
                    Vector3 wheelUp = new Vector3(0f, Mathf.Cos(tiltRad), Mathf.Sin(tiltRad)).normalized;
                    Vector3 wheelNormal = new Vector3(0f, -Mathf.Sin(tiltRad), Mathf.Cos(tiltRad)).normalized;
                    Vector3 wheelRight = Vector3.right;
                    // At 9:30 (+161 deg) and 2:30 (+19 deg), rim tangent points upward-inward so thumbs point up the rim!
                    float rightAngle = 19f * Mathf.Deg2Rad;
                    float leftAngle = 161f * Mathf.Deg2Rad;
                    Vector3 leftRimAxis = (wheelRight * Mathf.Sin(leftAngle) - wheelUp * Mathf.Cos(leftAngle)).normalized;
                    Vector3 rightRimAxis = (wheelUp * Mathf.Cos(rightAngle) - wheelRight * Mathf.Sin(rightAngle)).normalized;

                    FitWristAndCurlRim(lRig, leftTarget, leftRimAxis, wheelNormal, rimTubeRadius * invScale, lPole);
                    FitWristAndCurlRim(rRig, rightTarget, rightRimAxis, wheelNormal, rimTubeRadius * invScale, rPole);

                    solvedLeftPalm = lHand.TransformPoint(lPalmOffset) - anchorPos;
                    solvedRightPalm = rHand.TransformPoint(rPalmOffset) - anchorPos;
                }
                else
                {
                    // Relaxed seated passenger arms resting naturally on lap
                    ApplyBone(lUArm, mixRot, Quaternion.Euler(-14f, 0f, -8f), qLUArmBind);
                    Quaternion qLL = Quaternion.Euler(-66f, 16f, 0f);
                    ApplyBone(lLArm, mixRot, qLL, qLLArmBind);
                    ApplyBone(lHand, mixRot, qLL, qLHandBind);

                    ApplyBone(rUArm, mixRot, Quaternion.Euler(-14f, 0f, 8f), qRUArmBind);
                    Quaternion qRL = Quaternion.Euler(-66f, -16f, 0f);
                    ApplyBone(rLArm, mixRot, qRL, qRLArmBind);
                    ApplyBone(rHand, mixRot, qRL, qRHandBind);
                }

                // 4. Measure exact head top above seat anchor after any ergonomic torso lean
                float seatedHeadTop = Mathf.Clamp((head.position.y + 0.15f) - anchorPos.y, 0.72f, 0.98f);

                // 5. Bake every SkinnedMeshRenderer into static GPU-ready meshes in seat-anchor local space
                SkinnedMeshRenderer[] smrs = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var parts = new List<PartBlueprint>(smrs.Length);
                for (int i = 0; i < smrs.Length; i++)
                {
                    SkinnedMeshRenderer smr = smrs[i];
                    if (smr == null || smr.sharedMesh == null || !smr.enabled) continue;

                    if (smr.name.IndexOf("Shoe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("Heel", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }

                    Mesh baked = new Mesh { name = $"VehOcc_{cacheKey}_{smr.name}" };
                    smr.BakeMesh(baked, useScale: false);

                    Matrix4x4 toSeatAnchor = Matrix4x4.Translate(-anchorPos) *
                                             Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    TransformMeshInPlace(baked, toSeatAnchor);
                    baked.UploadMeshData(markNoLongerReadable: true);

                    parts.Add(new PartBlueprint
                    {
                        Name = smr.name,
                        Mesh = baked,
                        Materials = smr.sharedMaterials
                    });
                }

                if (parts.Count == 0) return null;

                var pose = new BakedPose
                {
                    Key = key,
                    IsElder = key == "Selim" || key == "Ayla",
                    SeatedHeadTop = seatedHeadTop,
                    SolvedLeftPalmInSeat = solvedLeftPalm,
                    SolvedRightPalmInSeat = solvedRightPalm,
                    Parts = parts
                };
                PoseCache[cacheKey] = pose;
                return pose;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static void ApplyTorsoPitch(
            Quaternion mixRot,
            Transform spine, Transform chest, Transform upperChest, Transform neck, Transform head,
            Quaternion qSpineBind, Quaternion qChestBind, Quaternion qUpperChestBind, Quaternion qNeckBind, Quaternion qHeadBind,
            float spinePitchDeg, float headYawDeg)
        {
            Quaternion qSpineFull = Quaternion.Euler(spinePitchDeg, 0f, 0f);
            if (chest != null)
            {
                ApplyBone(spine, mixRot, Quaternion.Slerp(Quaternion.identity, qSpineFull, 0.45f), qSpineBind);
                if (upperChest != null)
                {
                    ApplyBone(chest, mixRot, Quaternion.Slerp(Quaternion.identity, qSpineFull, 0.78f), qChestBind);
                    ApplyBone(upperChest, mixRot, qSpineFull, qUpperChestBind);
                }
                else
                {
                    ApplyBone(chest, mixRot, qSpineFull, qChestBind);
                }
            }
            else
            {
                ApplyBone(spine, mixRot, qSpineFull, qSpineBind);
            }

            // Counter-pitch neck & head so eyes always stay horizontal looking straight through the windshield!
            ApplyBone(neck, mixRot, Quaternion.Euler(spinePitchDeg * 0.35f, headYawDeg * 0.45f, 0f), qNeckBind);
            ApplyBone(head, mixRot, Quaternion.Euler(1.5f, headYawDeg, 0f), qHeadBind);
        }

        private static Vector3 MeasurePalmOffset(Animator anim, Transform elbow, Transform hand, HumanBodyBones middleKnuckle)
        {
            if (hand == null || elbow == null) return Vector3.zero;
            Transform knuckle = anim.GetBoneTransform(middleKnuckle);
            Vector3 worldOff = knuckle != null
                ? (knuckle.position - hand.position) * 0.72f
                : (hand.position - elbow.position) * 0.18f;
            return hand.InverseTransformVector(worldOff);
        }

        private static void TransformMeshInPlace(Mesh mesh, Matrix4x4 mat)
        {
            Vector3[] verts = mesh.vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                verts[i] = mat.MultiplyPoint3x4(verts[i]);
            }
            mesh.vertices = verts;

            Matrix4x4 normalMat = mat.inverse.transpose;
            Vector3[] norms = mesh.normals;
            if (norms != null && norms.Length == verts.Length)
            {
                for (int i = 0; i < norms.Length; i++)
                {
                    norms[i] = normalMat.MultiplyVector(norms[i]).normalized;
                }
                mesh.normals = norms;
            }

            Vector4[] tans = mesh.tangents;
            if (tans != null && tans.Length == verts.Length)
            {
                for (int i = 0; i < tans.Length; i++)
                {
                    Vector3 t3 = mat.MultiplyVector(new Vector3(tans[i].x, tans[i].y, tans[i].z)).normalized;
                    tans[i] = new Vector4(t3.x, t3.y, t3.z, tans[i].w);
                }
                mesh.tangents = tans;
            }

            mesh.RecalculateBounds();
        }

        private static Quaternion BindInRoot(Quaternion rootInv, Transform bone)
        {
            return bone != null ? rootInv * bone.rotation : Quaternion.identity;
        }

        private static Quaternion DownAlignedBind(Quaternion rootInv, Transform parentBone, Transform childBone)
        {
            if (parentBone == null) return Quaternion.identity;
            if (childBone == null) return rootInv * parentBone.rotation;
            return AlignDirToDown(rootInv, parentBone.position, childBone.position, parentBone.rotation);
        }

        private static Quaternion AlignDirToDown(Quaternion rootInv, Vector3 fromWorld, Vector3 toWorld, Quaternion boneWorldRot)
        {
            Vector3 dirWorld = toWorld - fromWorld;
            if (dirWorld.sqrMagnitude < 1e-6f) return rootInv * boneWorldRot;
            Vector3 dirInRoot = (rootInv * dirWorld).normalized;
            Quaternion toDown = Quaternion.FromToRotation(dirInRoot, Vector3.down);
            return toDown * (rootInv * boneWorldRot);
        }

        private static void ApplyBone(Transform bone, Quaternion mixRot, Quaternion procInRoot, Quaternion bindInRoot)
        {
            if (bone == null) return;
            bone.rotation = mixRot * procInRoot * bindInRoot;
        }

        private sealed class HandRigData
        {
            public bool Valid;
            public bool Left;
            public Transform Upper, Lower, Wrist;
            public readonly Transform[] Bones = new Transform[15];
            public readonly Quaternion[] Open = new Quaternion[15];
            public readonly Quaternion[] Shut = new Quaternion[3];
            public readonly Vector3[] Axis = new Vector3[15];
            public readonly float[] Length = new float[15];
            public Vector3 F, K, N;
            public Vector3 PalmLocal;
        }

        private static HandRigData CaptureHandRig(
            Animator anim, bool left, Transform upper, Transform lower, Transform wrist, HumanBodyBones firstFinger)
        {
            var h = new HandRigData { Left = left, Upper = upper, Lower = lower, Wrist = wrist };
            if (upper == null || lower == null || wrist == null) return h;
            for (int i = 0; i < 15; i++)
            {
                h.Bones[i] = anim.GetBoneTransform((HumanBodyBones)((int)firstFinger + i));
                if (h.Bones[i] == null) return h;
            }
            Vector3 origin = wrist.position;
            Vector3 middle = h.Bones[6].position;
            Vector3 f = (middle - origin).normalized;
            Vector3 k = Vector3.ProjectOnPlane(h.Bones[3].position - h.Bones[12].position, f).normalized;
            Vector3 n = Vector3.Cross(f, k) * (left ? -1f : 1f);
            float palmLength = Vector3.Distance(origin, middle);
            for (int i = 0; i < 15; i++)
            {
                Transform b = h.Bones[i];
                Vector3 tip = i % 3 < 2
                    ? h.Bones[i + 1].position
                    : b.childCount > 0 ? b.GetChild(0).position : b.position * 2f - h.Bones[i - 1].position;
                h.Length[i] = Mathf.Max(0.004f, Vector3.Distance(b.position, tip));
                h.Open[i] = b.localRotation;
                Vector3 dir = (tip - b.position).normalized;
                h.Axis[i] = Quaternion.Inverse(b.rotation) * Vector3.Cross(dir, n).normalized;
            }
            Vector3[] wrap =
            {
                (f * 0.62f + k * 0.42f + n * 0.66f).normalized,
                (f * 0.66f - k * 0.12f + n * 0.74f).normalized,
                (f * 0.52f - k * 0.62f + n * 0.58f).normalized
            };
            Quaternion parent = wrist.rotation;
            for (int i = 0; i < 3; i++)
            {
                Transform b = h.Bones[i];
                Quaternion bind = parent * h.Open[i];
                Vector3 childLocal = i < 2
                    ? h.Bones[i + 1].localPosition
                    : b.childCount > 0 ? b.GetChild(0).localPosition : h.Bones[2].localPosition;
                Quaternion world = Quaternion.FromToRotation(bind * childLocal, wrap[i]) * bind;
                h.Shut[i] = Quaternion.Inverse(parent) * world;
                parent = world;
            }
            Quaternion inv = Quaternion.Inverse(wrist.rotation);
            h.F = inv * f;
            h.K = inv * k;
            h.N = inv * n;
            h.PalmLocal = wrist.InverseTransformPoint(origin + f * (palmLength * 0.84f) + n * (palmLength * 0.17f));
            h.Valid = true;
            return h;
        }

        private static void FitWristAndCurlRim(
            HandRigData h, Vector3 rimPoint, Vector3 rimAxis, Vector3 wheelNormal, float tubeRadius, Vector3 poleDir)
        {
            if (h == null || !h.Valid) return;

            Vector3 forearm = (h.Wrist.position - h.Lower.position).normalized;
            Quaternion rest = h.Wrist.rotation;
            Quaternion frame = Quaternion.LookRotation(h.N, h.K);

            // Always wrap fingers forward across the wheel face (wheelNormal) — singularity-free for both steep car wheels (24°) and flat bus wheels (52°)!
            Vector3 fingers = Vector3.ProjectOnPlane(wheelNormal, rimAxis);
            if (fingers.sqrMagnitude < 0.05f) fingers = Vector3.ProjectOnPlane(forearm, rimAxis);
            if (fingers.sqrMagnitude < 0.05f) fingers = Vector3.ProjectOnPlane(rest * h.F, rimAxis);
            fingers.Normalize();

            Vector3 thumbDir = rimAxis;
            Vector3 palmDir = Vector3.Cross(fingers, thumbDir) * (h.Left ? -1f : 1f);
            Quaternion want = Quaternion.LookRotation(palmDir, thumbDir) * Quaternion.Inverse(frame);

            // Split forearm roll & clamp anatomical wrist swing (identical to HandGripLayer.FitArm)
            Quaternion delta = want * Quaternion.Inverse(rest);
            if (delta.w < 0f) delta = new Quaternion(-delta.x, -delta.y, -delta.z, -delta.w);
            float d = delta.x * forearm.x + delta.y * forearm.y + delta.z * forearm.z;
            float roll = 2f * Mathf.Atan2(d, delta.w) * Mathf.Rad2Deg;
            if (roll > 180f) roll -= 360f;
            Quaternion swing = delta * Quaternion.Inverse(Quaternion.AngleAxis(roll, forearm));
            roll = Mathf.Clamp(roll, -95f, 95f);
            swing.ToAngleAxis(out float bend, out Vector3 bendAxis);
            if (bend > 180f) bend -= 360f;
            if (Mathf.Abs(bend) > 0.01f) swing = Quaternion.AngleAxis(Mathf.Clamp(bend, -52f, 52f), bendAxis);

            Quaternion targetRot = swing * Quaternion.AngleAxis(roll, forearm) * rest;
            h.Lower.rotation = Quaternion.AngleAxis(roll * 0.5f, forearm) * h.Lower.rotation;

            Vector3 palmOffsetWorld = targetRot * Vector3.Scale(h.PalmLocal, h.Wrist.lossyScale)
                                      + (targetRot * h.N) * tubeRadius;
            float aLen = Vector3.Distance(h.Upper.position, h.Lower.position);
            float bLen = Vector3.Distance(h.Lower.position, h.Wrist.position);
            MixamoPoseRetargeter.SolveMixamoTwoBoneIk(
                h.Upper, h.Lower, h.Wrist, aLen, bLen, rimPoint - palmOffsetWorld, poleDir, weight: 1f);
            h.Wrist.rotation = targetRot;

            // Curl all 4 fingers + wrap thumb tightly around the tubular leather steering wheel rim!
            for (int finger = 1; finger < 5; finger++)
            {
                for (int j = 0; j < 3; j++)
                {
                    int idx = finger * 3 + j;
                    float bendDeg = 2f * Mathf.Atan(h.Length[idx] / (2f * (tubeRadius + 0.008f))) * Mathf.Rad2Deg;
                    bendDeg = j == 0 ? Mathf.Min(72f, bendDeg * 0.88f)
                            : j == 1 ? Mathf.Min(104f, bendDeg * 1.15f)
                                     : Mathf.Min(68f, bendDeg * 0.95f);
                    h.Bones[idx].localRotation = h.Open[idx] * Quaternion.AngleAxis(bendDeg, h.Axis[idx]);
                }
            }
            for (int i = 0; i < 3; i++)
            {
                h.Bones[i].localRotation = Quaternion.Slerp(h.Open[i], h.Shut[i], 0.92f);
            }
        }
    }
}
