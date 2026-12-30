using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Brings the Istanbul Side (Kadıköy, Moda, Üsküdar, Beşiktaş, Galata, Sultanahmet & Kapalıçarşı) to full life
    /// with ZERO extra package size (procedural SceneryMesh + existing shared PBR textures + Mixamo NPC clones):
    /// - 8 REAL Enterable Walk-In Shops & Markets (Kadıköy Süpermarket, Moda Fırın & Pastane, Kadıköy Eczanesi,
    ///   Üsküdar Sahil Market, Beşiktaş Çarşı Market, Beşiktaş Börekçi & Kafe, Galata Butik & Kitabevi,
    ///   Sultanahmet Market & Lokumcu) with open doorways, tiled interiors, product shelves, glowing 3D Turkish signs,
    ///   upper apartment stories with lit windows & balconies, and working checkout/buy counters!
    /// - 5 REAL Working Bank ATMs (AtmTerminalInteractable) across Kadıköy, Üsküdar, Beşiktaş, Galata & Sultanahmet.
    /// - 14 Living Strolling Istanbul Citizens with local Turkish greetings (distance-culled at 145m for 60 FPS).
    /// </summary>
    public sealed class IslandLivingDistrictsPopulator : MonoBehaviour
    {
        public static IslandLivingDistrictsPopulator Instance { get; private set; }

        private struct ShopSpec
        {
            public string Id;
            public string SignTr;
            public string SignEn;
            public string ProductTr;
            public string ProductEn;
            public int PriceTl;
            public float EnergyGain;
            public float HealthGain;
            public Vector3 Pos;
            public float Yaw;
            public Color BrandColor;
            public Color FacadeColor;
            public int Floors;
        }

        private sealed class StrollingNpc
        {
            public Transform Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Hum;
            public Vector3 Center;
            public Vector3 Axis;
            public float Span;
            public float Speed;
            public float Side;
            public float Wait;
            public float GiveUp;
            public string Name;
            public string LineTr;
            public string LineEn;
            public float NextChatAt;
        }

        private sealed class MovingTrafficCar
        {
            public Vehicle.VehicleRig Rig;
            public Transform Root;
            public Vector3 Start;
            public Vector3 End;
            public float T;
            public float Speed;
            public float Dir;
            public bool FollowsBridge;
            /// <summary>Distance to the lane of the other direction, on the left.</summary>
            public float Gap;
            /// <summary>0 while driving, 0 to 1 through the U-turn at the end of the route.</summary>
            public float Turn;
            public float CurrentSpeed;
            public float JammedSeconds;
            public float CreepSeconds;
            public float HornCooldown;
            public readonly LanePassing Pass = new LanePassing();
        }

        private readonly Dictionary<InteractableTrigger, ShopSpec> _shopCounters = new(24);
        private readonly List<StrollingNpc> _npcs = new(32);
        private readonly List<MovingTrafficCar> _trafficCars = new(16);
        private readonly List<Transform> _parkedCars = new(24);
        private readonly List<Transform> _culledPropsAndShops = new(32);
        private GameObject _treeBatchRootGo;
        private readonly List<Object> _owned = new(64);
        private bool _subscribed;
        private float _cullTimer;

        private Shader _litShader;
        private Shader _detailShader;

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_IstanbulLivingDistricts");
            go.AddComponent<IslandLivingDistrictsPopulator>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            InitMaterials();
            BuildAllWalkInShops();
            BuildIstanbulAtms();
            BuildIstanbulStreetFurnitureAndTrees();
            SpawnLivingIstanbulCitizens();
            SpawnIstanbulStreetCats();
            SpawnIstanbulTrafficAndParkedCars();

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.OnInteracted += HandleInteracted;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            bool doCull = false;
            _cullTimer -= dt;
            if (_cullTimer <= 0f) { _cullTimer = 0.7f; doCull = true; }

            bool isLow = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            float npcCullR = isLow ? 56f : 78f;
            float npcCullSq = npcCullR * npcCullR;
            int maxActiveIstNpcs = isLow ? 9 : 18;
            int activeIstNpcs = 0;

            for (int i = 0; i < _npcs.Count; i++)
            {
                StrollingNpc n = _npcs[i];
                if (n.Root == null) continue;
                float distSq = (playerPos - n.Center).sqrMagnitude;
                bool active = distSq <= npcCullSq && (activeIstNpcs < maxActiveIstNpcs || distSq <= 18f * 18f);
                if (doCull && n.Root.gameObject.activeSelf != active)
                {
                    // The things on the squares stand by now: not inside one of them
                    if (active && Physics.CheckSphere(n.Root.position + Vector3.up * .95f, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && NpcPathPlanner.NearestFree(n.Root.position, 9f, out Vector3 spot)) n.Root.position = spot;
                    n.Root.gameObject.SetActive(active);
                }
                if (!n.Root.gameObject.activeSelf) continue;
                activeIstNpcs++;

                // Up and down their stretch, round whatever stands on it; they used to glide on a line through the mosque and the stalls.
                Vector3 goal = n.Center + n.Axis * (n.Side * n.Span), left = goal - n.Root.position;
                left.y = 0f;
                NpcWay way = NpcWay.Thinking;
                Vector3 dir = n.Root.forward;
                if ((n.Wait -= dt) <= 0f)
                {
                    n.GiveUp -= dt;
                    way = left.sqrMagnitude > 1.4f && n.GiveUp > 0f ? NpcPathPlanner.Steer(n.Root, goal, out dir) : NpcWay.Blocked;
                    if (way == NpcWay.Blocked)
                    {
                        n.Side = -n.Side;
                        n.Wait = Random.Range(0.7f, 2.0f);
                        n.GiveUp = 45f;
                    }
                }
                if (way == NpcWay.Go)
                {
                    n.Root.rotation = Quaternion.Slerp(n.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-6f * dt));
                    Vector3 keep = dir;
                    NpcSmartNavigation.MoveActorSafely(n.Root, n.Rb, dir * (n.Speed * dt), ref keep, false, 0.28f);
                    NpcPathPlanner.SettleOnGround(n.Root, dt);
                    n.Hum?.SetLocomotion(NpcPathPlanner.ShownSpeed(n.Root, n.Speed, dt), true, 0f, dir);
                }
                else n.Hum?.SetLocomotion(0f, true, 0f);

                if (Time.time >= n.NextChatAt && (playerPos - n.Root.position).sqrMagnitude <= 11f * 11f)
                {
                    n.NextChatAt = Time.time + 22f;
                    NpcSpeechBubbleManager.Say(n.Root, n.Name, En ? n.LineEn : n.LineTr, 3.6f, NpcBubbleMood.Friendly, 1.95f);
                }
            }

            // Animate moving island traffic cars (skip Transform writes when culled!)
            float carCullR = isLow ? 130f : 165f;
            for (int i = 0; i < _trafficCars.Count; i++)
            {
                MovingTrafficCar car = _trafficCars[i];
                if (car.Root == null) continue;
                Vector3 estPos = Vector3.Lerp(car.Start, car.End, car.T);
                if (doCull)
                {
                    bool active = SoftCull.Show(car.Root.gameObject, car.Root.position, (playerPos - estPos).sqrMagnitude, carCullR);
                    if (car.Root.gameObject.activeSelf != active) car.Root.gameObject.SetActive(active);
                }
                if (!car.Root.gameObject.activeSelf) continue;

                Vector3 seg = car.End - car.Start;
                float segLen = Mathf.Max(1f, seg.magnitude);
                Vector3 fwd = (seg / segLen) * car.Dir;

                // Full physical obstacle radar: stop cleanly for player car (parked or driven!), buses, bikes, other traffic & pedestrians!
                float targetSpeed = car.Speed;
                Vector3 heading = fwd, left = Vector3.Cross(fwd, Vector3.up);
                if (car.Turn > 0f) heading = fwd * Mathf.Cos(car.Turn * Mathf.PI) + left * Mathf.Sin(car.Turn * Mathf.PI);
                // Looks along the road: level with the sea, the foot of the ramp was an obstacle and the cars stayed there for good.
                Vector3 look = heading;
                if (car.FollowsBridge)
                {
                    SampleBridgeRoadY(car.Root.position.x + heading.x * 2.5f, out float climb);
                    look = (heading + Vector3.up * (climb * heading.x)).normalized;
                }
                bool blockedAhead = HasDistrictCarObstacle(car.Root, look, car.FollowsBridge, car.Turn > 0f ? 0.65f : 7.4f, car.Pass.Around, out bool immediateBlock, out bool blockedByPlayer, out bool blockedByLiving);
                bool signalHold = false;
                if (!blockedAhead && car.Turn <= 0f && !car.FollowsBridge)
                {
                    float sigGap = TrafficSignalNetwork.QueryVehicleStopGap(car.Root.position, heading, out bool sigRed, out bool sigOcc);
                    if (sigGap < 18f)
                    {
                        signalHold = sigRed || sigOcc;
                        targetSpeed = OurWorld.IslandRules.StreetRules.ApproachSpeed(targetSpeed, sigGap, sigRed, sigOcc, false);
                    }
                }

                if (!car.FollowsBridge && car.Turn <= 0f)
                {
                    car.Pass.Step(car.Root, fwd, _districtAhead, blockedAhead, (car.Dir > 0f ? 1f - car.T : car.T) * segLen, car.CurrentSpeed * dt, dt);
                    if (car.Pass.Passing) targetSpeed = Mathf.Min(targetSpeed, 5f);
                }
                if (car.HornCooldown > 0f) car.HornCooldown -= dt;
                if ((immediateBlock || blockedAhead) && !signalHold && !blockedByPlayer)
                {
                    car.JammedSeconds += dt;
                    if (car.JammedSeconds > 2.4f && car.HornCooldown <= 0f)
                    {
                        car.HornCooldown = 5.5f;
                        NpcWorldAwareness.NotifyHorn(car.Root.position, heading);
                    }
                    // Break persistent non-player road deadlocks cleanly (e.g. U-turns or narrow outer side streets)
                    // by rolling past slowly. Never into a person or an animal, and through something it touches only far from the player.
                    if (car.JammedSeconds > 7.5f && !blockedByLiving)
                    {
                        car.CreepSeconds = 1.6f;
                        car.JammedSeconds = 0f;
                    }
                }
                else
                {
                    car.JammedSeconds = 0f;
                }

                if (car.CreepSeconds > 0f)
                {
                    car.CreepSeconds -= dt;
                    bool touching = immediateBlock && (playerPos - car.Root.position).sqrMagnitude < 60f * 60f;
                    if (!signalHold && !blockedByPlayer && !blockedByLiving && !touching)
                    {
                        blockedAhead = immediateBlock = false;
                        targetSpeed = Mathf.Min(targetSpeed, 2.6f);
                    }
                }

                if (immediateBlock || blockedAhead)
                {
                    targetSpeed = 0f;
                }
                float rate = immediateBlock ? 36f : (targetSpeed < car.CurrentSpeed ? 16f : 6.2f);
                car.CurrentSpeed = immediateBlock ? 0f : Mathf.MoveTowards(car.CurrentSpeed, targetSpeed, rate * dt);
                float moveSpeed = car.CurrentSpeed;

                if (car.Turn > 0f)
                {
                    car.Turn += Mathf.Min(moveSpeed, 5f) * dt / (Mathf.PI * car.Gap * .5f);
                    if (car.Turn >= 1f) { car.Turn = 0f; car.Dir = -car.Dir; fwd = -fwd; left = -left; heading = fwd; }
                }
                else
                {
                    car.T = Mathf.Clamp01(car.T + (moveSpeed * car.Dir / segLen) * dt);
                    if (car.Dir > 0f ? car.T >= 1f : car.T <= 0f)
                    {
                        car.Turn = 1e-4f;
                    }
                }

                // Each direction keeps to its own lane; the way back used to run against the traffic.
                Vector3 pos = Vector3.Lerp(car.Start, car.End, car.T) + left * (car.Dir * car.Gap * .5f);      // middle of the road
                pos += fwd * (Mathf.Sin(car.Turn * Mathf.PI) * car.Gap * .5f) - left * (Mathf.Cos(car.Turn * Mathf.PI) * car.Gap * .5f);
                if (car.Pass.Side > .01f && car.Turn <= 0f)
                {
                    pos += left * car.Pass.Side;
                    Vector3 way = pos - car.Root.position; way.y = 0f;
                    if (way.sqrMagnitude > 1e-6f && Vector3.Dot(way, fwd) > 0f) heading = Vector3.Slerp(car.Root.forward, way.normalized, dt * 5f);
                    else heading = car.Root.forward;
                }
                float pitchDeg = 0f;
                if (car.FollowsBridge)
                {
                    pos.y = SampleBridgeRoadY(pos.x, out float slopeGrad);
                    pitchDeg = -Mathf.Atan(slopeGrad * heading.x) * Mathf.Rad2Deg;
                }
                if (car.Rig) car.Rig.Roll(Vector3.Dot(pos - car.Root.position, heading));
                car.Root.position = pos;
                if (heading.sqrMagnitude > 0.001f)
                {
                    Quaternion yawRot = Quaternion.LookRotation(heading, Vector3.up);
                    car.Root.rotation = pitchDeg != 0f ? yawRot * Quaternion.Euler(pitchDeg, 0f, 0f) : yawRot;
                }
            }

            if (doCull)
            {
                float parkedR = isLow ? 105f : 140f;
                for (int i = 0; i < _parkedCars.Count; i++)
                {
                    Transform pt = _parkedCars[i];
                    if (pt == null) continue;
                    bool show = SoftCull.Show(pt.gameObject, pt.position, (playerPos - pt.position).sqrMagnitude, parkedR);
                    if (pt.gameObject.activeSelf != show) pt.gameObject.SetActive(show);
                }

                float shopR = isLow ? 145f : 190f;
                for (int i = 0; i < _culledPropsAndShops.Count; i++)
                {
                    Transform st = _culledPropsAndShops[i];
                    if (st == null) continue;
                    bool show = SoftCull.Show(st.gameObject, st.position, (playerPos - st.position).sqrMagnitude, shopR);
                    if (st.gameObject.activeSelf != show) st.gameObject.SetActive(show);
                }

                if (_treeBatchRootGo != null)
                {
                    bool inIstanbul = playerPos.x < -380f;
                    if (_treeBatchRootGo.activeSelf != inIstanbul) _treeBatchRootGo.SetActive(inIstanbul);
                }
            }
        }

        private static readonly Collider[] DistrictCarOverlapHits = new Collider[8];
        private static Collider _districtAhead;
        private static readonly RaycastHit[] DistrictCarCastHits = new RaycastHit[8];

        private static bool HasDistrictCarObstacle(Transform carTr, Vector3 fwd, bool onBridgeRoad, float ahead, Transform around, out bool immediateBlock, out bool blockedByPlayer, out bool blockedByLiving)
        {
            immediateBlock = false;
            blockedByPlayer = false;
            blockedByLiving = false;
            _districtAhead = null;
            float nearest = float.MaxValue;
            if (carTr == null || fwd.sqrMagnitude < 0.001f) return false;
            Quaternion lookRot = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            // 1. Immediate bumper overlap guard: lane-accurate width (0.74m) avoids sidewalk props & opposing mirrors!
            Vector3 bumperCenter = carTr.position + fwd * 2.60f + Vector3.up * 0.82f;
            int nearHits = Physics.OverlapBoxNonAlloc(
                bumperCenter,
                new Vector3(0.74f, 0.54f, 0.58f),
                DistrictCarOverlapHits,
                lookRot,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearHits; i++)
            {
                Collider c = DistrictCarOverlapHits[i];
                if (around != null && c != null && c.transform.IsChildOf(around)) continue;
                if (ShouldIgnoreDistrictObstacle(carTr, fwd, right, c, c != null ? c.bounds.center : Vector3.zero, isBumper: true, ref blockedByPlayer, ref blockedByLiving))
                {
                    continue;
                }
                immediateBlock = true;
                _districtAhead = c;
            }
            if (immediateBlock) return true;

            // 2. Forward BoxCast look-ahead (7.4m ahead of front bumper; in a U-turn only what is right ahead)
            int castCount = Physics.BoxCastNonAlloc(
                carTr.position + fwd * 2.30f + Vector3.up * 0.82f,
                new Vector3(0.72f, 0.52f, 0.28f),
                fwd,
                DistrictCarCastHits,
                lookRot,
                ahead,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool any = false;
            for (int i = 0; i < castCount; i++)
            {
                RaycastHit h = DistrictCarCastHits[i];
                if (h.collider == null || h.normal.y > 0.76f || (around != null && h.collider.transform.IsChildOf(around))) continue;
                // Going down a ramp the look ends in the road itself; only what stands on the road is in the way.
                if (onBridgeRoad && h.distance > 0f && h.point.y < SampleBridgeRoadY(h.point.x, out _) + 0.25f) continue;
                if (ShouldIgnoreDistrictObstacle(carTr, fwd, right, h.collider, h.point, isBumper: false, ref blockedByPlayer, ref blockedByLiving))
                {
                    continue;
                }
                if (h.distance < 1.25f) immediateBlock = true;
                any = true;
                if (h.distance < nearest) { nearest = h.distance; _districtAhead = h.collider; }
            }

            return any;
        }

        private static bool ShouldIgnoreDistrictObstacle(Transform carTr, Vector3 fwd, Vector3 right, Collider c, Vector3 hitPoint, bool isBumper, ref bool blockedByPlayer, ref bool blockedByLiving)
        {
            if (c == null || c.transform.IsChildOf(carTr)) return true;
            AmbientTrafficManager.ColliderMeta meta = AmbientTrafficManager.GetColliderMeta(c);
            if (meta.IsGroundOrRoadName) return true;
            bool living = meta.IsPedestrian || meta.IsAnimalOrPed;
            if (!living && !meta.IsVehicle && !meta.IsPlayerOrCyclist && c.name.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;

            Vector3 relCenter = c.bounds.center - carTr.position;
            relCenter.y = 0f;
            float lat = Mathf.Abs(Vector3.Dot(relCenter, right));

            // Player on foot, bike, or driving player car always stops traffic safely
            if (meta.IsPlayerOrCyclist)
            {
                blockedByPlayer = true;
                return false;
            }
            if (meta.Sedan != null && meta.Sedan.IsPlayerDriving)
            {
                blockedByPlayer = true;
                return false;
            }

            // Opposing-lane moving traffic passing in the other direction must not deadlock
            if (meta.IsVehicle)
            {
                Transform otherTr = meta.VehicleTransform != null ? meta.VehicleTransform : c.transform.root;
                Vector3 otherFwd = otherTr.forward;
                otherFwd.y = 0f;
                if (otherFwd.sqrMagnitude > 0.01f)
                {
                    otherFwd.Normalize();
                    if (Vector3.Dot(otherFwd, fwd) < -0.45f && lat > 1.50f) return true;
                    if (lat > 1.85f && Mathf.Abs(Vector3.Dot(otherFwd, fwd)) > 0.7f) return true;
                    if (LanePassing.GoesFirst(carTr, fwd, otherTr)) return true;
                }
                return false;
            }

            // Pedestrians walking on the sidewalk (off roadway) do not stop vehicles
            if (living)
            {
                if (!isBumper && lat > 1.25f && !NpcSmartNavigation.IsOnVehicleRoadway(c.bounds.center, out _, out _))
                {
                    return true;
                }
                blockedByLiving = true;
                return false;
            }

            // Static roadside poles, bollards, signs, planters & trees outside lane center
            if (c.attachedRigidbody == null && lat > 1.15f)
            {
                Vector3 relHit = hitPoint - carTr.position;
                relHit.y = 0f;
                if (Mathf.Abs(Vector3.Dot(relHit, right)) > 0.92f) return true;
            }

            return false;
        }

        private static float SampleBridgeRoadY(float x, out float slopeDyDx)
        {
            return Mathf.Max(0.10f, WestShoreIslandExpansion.BridgeRoadY(x, out slopeDyDx));
        }

        // =====================================================================
        // MATERIALS
        // =====================================================================
        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? _litShader;

        }

        private Material MakeMat(string name, Color c, float smooth, string texName, float emit = 0f,
            string normalTex = null, float bumpScale = 0.45f, float metallic = 0f, Vector2? tiling = null)
        {
            var m = new Material(_litShader) { name = name, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            Vector2 uvTile = tiling ?? Vector2.one;
            if (emit > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emit);
            }
            if (!string.IsNullOrEmpty(texName))
            {
                Texture2D t = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + texName);
                if (t != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", uvTile); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", uvTile); }
                }
            }
            if (!string.IsNullOrEmpty(normalTex))
            {
                Texture2D n = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalTex);
                if (n != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetTextureScale("_BumpMap", uvTile);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            _owned.Add(m);
            return m;
        }

        // =====================================================================
        // 1. 8 REAL ENTERABLE WALK-IN ISTANBUL SHOPS, MARKETS, BAKERIES & PHARMACIES
        // =====================================================================
        private void BuildAllWalkInShops()
        {
            ShopSpec[] specs =
            {
                // KADIKÖY & MODA (Anadolu Yakası)
                new ShopSpec { Id = "ist_shop_kadikoy_market",   SignTr = "YELKENLİ SÜPERMARKET",  SignEn = "YELKENLİ SUPERMARKET",  ProductTr = "Taze Sandviç & İçecek",  ProductEn = "Fresh Sandwich & Drink", PriceTl = 25, EnergyGain = 35f, HealthGain = 15f, Pos = new(-504f, 0f, 198f), Yaw = -90f, BrandColor = new(0.14f, 0.66f, 0.34f), FacadeColor = new(0.94f, 0.90f, 0.84f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_kadikoy_eczane",   SignTr = "YELKENLİ ECZANESİ",     SignEn = "YELKENLİ PHARMACY",     ProductTr = "İlk Yardım & Vitamin",   ProductEn = "First-Aid & Vitamins",   PriceTl = 35, EnergyGain = 20f, HealthGain = 55f, Pos = new(-504f, 0f, 222f), Yaw = -90f, BrandColor = new(0.86f, 0.16f, 0.18f), FacadeColor = new(0.92f, 0.94f, 0.96f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_moda_firin",       SignTr = "KUMSAL FIRIN & PASTANE", SignEn = "KUMSAL BAKERY & CAFE",   ProductTr = "Sıcak Simit & Kahve",    ProductEn = "Warm Simit & Coffee",    PriceTl = 20, EnergyGain = 40f, HealthGain = 10f, Pos = new(-543.5f, 0f, 266f), Yaw = -90f, BrandColor = new(0.88f, 0.54f, 0.16f), FacadeColor = new(0.95f, 0.88f, 0.78f), Floors = 2 },
                // ÜSKÜDAR SAHİLİ
                new ShopSpec { Id = "ist_shop_uskudar_market",   SignTr = "SAZLIK SAHİL MARKET", SignEn = "SAZLIK SHORE MARKET", ProductTr = "Sahil Atıştırmalığı",    ProductEn = "Waterfront Snack Pack",  PriceTl = 22, EnergyGain = 35f, HealthGain = 15f, Pos = new(-543.5f, 0f,-154f), Yaw = -90f, BrandColor = new(0.16f, 0.56f, 0.82f), FacadeColor = new(0.92f, 0.89f, 0.82f), Floors = 3 },
                // BEŞİKTAŞ ÇARŞI
                new ShopSpec { Id = "ist_shop_besiktas_market",  SignTr = "MARTI LİMANI MARKET",SignEn = "MARTI HARBOR MARKET",      ProductTr = "Çarşı Kumanyası",        ProductEn = "Bazaar Snack Pack",      PriceTl = 25, EnergyGain = 35f, HealthGain = 15f, Pos = new(-820.8f, 0f, 114f), Yaw =  90f, BrandColor = new(0.14f, 0.64f, 0.58f), FacadeColor = new(0.90f, 0.90f, 0.92f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_besiktas_borek",   SignTr = "MARTI BÖREK & KAFE",SignEn = "MARTI PASTRY CAFE", ProductTr = "Su Böreği & Çay",        ProductEn = "Turkish Pastry & Tea",   PriceTl = 28, EnergyGain = 45f, HealthGain = 15f, Pos = new(-820.8f, 0f,  86f), Yaw =  90f, BrandColor = new(0.18f, 0.20f, 0.24f), FacadeColor = new(0.94f, 0.91f, 0.86f), Floors = 3 },
                // GALATA & İSTİKLAL
                new ShopSpec { Id = "ist_shop_galata_butik",     SignTr = "GÖZCÜ KAFE & KİTABEVİ",SignEn = "GÖZCÜ CAFE & BOOKS", ProductTr = "Espresso & Kruvasan",    ProductEn = "Espresso & Croissant",   PriceTl = 30, EnergyGain = 45f, HealthGain = 10f, Pos = new(-826f, 0f, 224f), Yaw = 180f, BrandColor = new(0.76f, 0.20f, 0.24f), FacadeColor = new(0.88f, 0.80f, 0.72f), Floors = 4 },
                // SULTANAHMET & KAPALIÇARŞI
                new ShopSpec { Id = "ist_shop_sultanahmet_lokum",SignTr = "ESKİ MEYDAN LOKUM",SignEn = "ESKİ MEYDAN DELIGHTS",ProductTr = "Fıstıklı Lokum & Su",ProductEn = "Pistachio Delight & Water",PriceTl = 30, EnergyGain = 40f, HealthGain = 20f, Pos = new(-826f, 0f,-164f), Yaw =   0f, BrandColor = new(0.84f, 0.60f, 0.16f), FacadeColor = new(0.94f, 0.90f, 0.82f), Floors = 3 }
            };

            Transform root = new GameObject("Istanbul_WalkInShops").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < specs.Length; i++)
            {
                BuildSingleWalkInShop(root, specs[i]);
            }
        }

        private void BuildSingleWalkInShop(Transform parent, ShopSpec s)
        {
            GameObject go = new GameObject($"Shop_{s.Id}");
            go.transform.SetParent(parent, false);
            go.transform.position = s.Pos;
            go.transform.rotation = Quaternion.Euler(0f, s.Yaw, 0f);
            _culledPropsAndShops.Add(go.transform);

            const float w = 11.0f, d = 9.0f, groundH = 4.0f;
            Transform t = go.transform;
            int upperFloors = Mathf.Clamp(s.Floors - 1, 1, 3);
            WorldKit.Place($"District_Shop{upperFloors + 1}", t, Vector3.zero, 0f, WorldKit.Tint(s.FacadeColor, s.Id.Length + upperFloors * 3));
            AddShopSign(t, s.SignTr, new Vector3(0f, 3.88f, d * 0.5f + 0.23f)); // under the balcony slab

            // Walkable ground floor: tiled floor, three walls and the display windows left and right of the open doorway
            WorldKit.Solid("Floor", t, new Vector3(0f, 0.08f, 0f), new Vector3(w, 0.16f, d));
            WorldKit.Solid("BackWall", t, new Vector3(0f, groundH * 0.5f, -d * 0.5f + 0.15f), new Vector3(w, groundH, 0.3f));
            WorldKit.Solid("LeftWall", t, new Vector3(-w * 0.5f + 0.15f, groundH * 0.5f, 0f), new Vector3(0.3f, groundH, d));
            WorldKit.Solid("RightWall", t, new Vector3(w * 0.5f - 0.15f, groundH * 0.5f, 0f), new Vector3(0.3f, groundH, d));
            WorldKit.Solid("FrontGlassL", t, new Vector3(-3.65f, 1.85f, d * 0.5f - 0.12f), new Vector3(3.4f, 3.2f, 0.18f));
            WorldKit.Solid("FrontGlassR", t, new Vector3(3.65f, 1.85f, d * 0.5f - 0.12f), new Vector3(3.4f, 3.2f, 0.18f));

            foreach (float side in new[] { -1f, 1f })
            {
                WorldKit.Place("Prop_ShopShelf", t, new Vector3(side * 4.75f, 0.16f, -0.5f), side < 0f ? 0f : 180f);
                WorldKit.Solid(side < 0f ? "ShelfL" : "ShelfR", t, new Vector3(side * 4.6f, 1.05f, -0.5f), new Vector3(0.75f, 2.1f, 5.2f));
            }

            GameObject counter = WorldKit.Solid("ShopCounter", t, new Vector3(0f, 0.56f, -2.2f), new Vector3(4.2f, 1.12f, 0.95f)).gameObject;
            WorldKit.Place("Prop_ShopCounter", t, new Vector3(0f, 0.16f, -2.2f));

            InteractableTrigger trig = counter.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, s.Id, "ui.btn.shop", 3.6f);
            trig.SetCustomPrompt(
                $"🛒 {s.SignTr}: {s.ProductTr} al ({s.PriceTl} ₺)",
                $"🛒 {s.SignEn}: Buy {s.ProductEn} ({s.PriceTl} ₺)");
            _shopCounters[trig] = s;
        }

        private static void AddShopSign(Transform parent, string text, Vector3 localPos)
        {
            var go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // face outward along +Z
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = 0.058f;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.94f, 0.72f);
        }

        // =====================================================================
        // 2. 5 REAL WORKING BANK ATMS ACROSS ISTANBUL SIDE
        // =====================================================================
        private void BuildIstanbulAtms()
        {
            (string id, string bank, Vector3 pos, float yaw)[] atms =
            {
                ("atm_istanbul_kadikoy",     "Yelkenli Boğa ATM",    new(-520f, 0f,  198f), -90f),
                ("atm_istanbul_uskudar",     "Sazlık Sahil ATM",   new(-522f, 0f, -162f), -90f),
                ("atm_istanbul_besiktas",    "Martı Limanı Çarşı ATM",  new(-795.6f, 0f,  91f),  90f),
                ("atm_istanbul_galata",      "Gözcü Batı Çarşı ATM",  new(-824f, 0f,  186f), 180f),
                ("atm_istanbul_sultanahmet", "Eski Meydan ATM",     new(-824f, 0f, -186f),   0f)
            };

            Transform root = new GameObject("Istanbul_BankATMs").transform;
            root.SetParent(transform, false);
            for (int i = 0; i < atms.Length; i++)
            {
                var a = atms[i];
                GameObject atmGo = new GameObject($"Istanbul_ATM_{i}");
                atmGo.transform.SetParent(root, false);
                atmGo.transform.position = a.pos;
                atmGo.transform.rotation = Quaternion.Euler(0f, a.yaw, 0f);

                WorldKit.Solid("AtmChassis", atmGo.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.95f, 2.1f, 0.75f));
                WorldKit.Place("Prop_ATM", atmGo.transform, Vector3.zero);

                AtmTerminalInteractable atmComp = atmGo.AddComponent<AtmTerminalInteractable>();
                atmComp.Configure(a.bank);

                InteractableTrigger trig = atmGo.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.AtmTerminal, a.id, "ui.btn.atm", 3.2f);
                trig.SetCustomPrompt($"🏧 {a.bank} (Harçlık · Banka · Araç Tamir)", $"🏧 {a.bank} (Stipend · Bank · Car Repair)");
            }
        }

        // =====================================================================
        // 3. 14 LIVING STROLLING ISTANBUL CITIZENS (2 PER NEIGHBORHOOD)
        // =====================================================================
        private void SpawnLivingIstanbulCitizens()
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            (string name, Vector3 center, Vector3 axis, float span, string tr, string en, Color coat)[] citizens =
            {
                ("Defne (Yelkenli)",    new(-522f, 0.08f,  206f), Vector3.forward, 10f, "Yelkenli Boğa'da arkadaşlarla buluşuyoruz!", "Meeting friends at Yelkenli Bull Square!", new(0.76f, 0.28f, 0.34f)),
                ("Kaan (Yelkenli)",     new(-515f, 0.08f,  212f), Vector3.right,    8f, "Süpermarketten taze kahvaltılık aldım.", "Grabbed fresh groceries from the market.", new(0.18f, 0.34f, 0.56f)),
                ("Selin (Kumsal)",       new(-548f, 0.08f,  276f), Vector3.forward, 12f, "Kumsal İskelesi'nde gün batımı bambaşka!", "Sunset at Kumsal Pier is unbeatable!", new(0.22f, 0.56f, 0.48f)),
                ("Mert (Kumsal)",        new(-542f, 0.08f,  284f), Vector3.forward,  9f, "Kumsal Fırın'dan sıcak simit kokusu geliyor.", "Fresh simit smell from Kumsal Bakery!", new(0.42f, 0.34f, 0.26f)),
                ("Hüseyin (Sazlık İskelesi)",  new(-552f, 0.08f, -168f), Vector3.forward, 14f, "Fener Adacığı'na karşı çay gibisi yok.", "Nothing beats tea facing Lantern Islet.", new(0.26f, 0.30f, 0.38f)),
                ("Ayşe (Sazlık İskelesi)",     new(-544f, 0.08f, -174f), Vector3.forward, 11f, "Vapur birazdan iskeleye yanaşacak!", "The Göksu Strait ferry is arriving soon!", new(0.66f, 0.44f, 0.24f)),
                ("Emre (Martı Limanı)",    new(-800f, 0.08f,  102f), Vector3.forward, 12f, "Martı Limanı Çarşı'da kahvaltı zamanı!", "Breakfast time in Martı Limanı Bazaar!", new(0.14f, 0.16f, 0.18f)),
                ("Zeynep (Martı Limanı)",  new(-812f, 0.08f,   96f), Vector3.forward, 10f, "Sahil Sarayı Saat Kulesi harika görünüyor.", "Sahil Sarayı Clock Tower looks amazing.", new(0.82f, 0.78f, 0.72f)),
                ("Can (Gözcü)",       new(-859f, 0.08f,  196f), Vector3.forward, 14f, "Tramvay geliyor, kenara!", "Here comes the tram, step aside!", new(0.48f, 0.20f, 0.24f)),
                ("Elif (Batı Çarşı)",     new(-862f, 0.08f,  190f), Vector3.forward, 12f, "Gözcü Kulesi'nden tüm Kuzeyyaka Adası görünüyor!", "You can see all of Kuzeyyaka Island from Gözcü!", new(0.24f, 0.42f, 0.58f)),
                ("Mustafa (Eski Meydan)", new(-842f, 0.08f,-192f), Vector3.forward, 14f, "Tarihi Yarımada'ya hoş geldiniz!", "Welcome to the Historic Peninsula!", new(0.32f, 0.36f, 0.28f)),
                ("Elena (Turist)",     new(-846f, 0.08f, -187f), Vector3.right,    8f, "Eski Meydan Camii'nin 6 minaresi muhteşem!", "The mosque's 6 minarets are stunning!", new(0.74f, 0.52f, 0.26f)),
                ("Kemal Usta (Çarşı)", new(-932f, 0.08f, -195f), Vector3.right,   10f, "Buyurun Kemerli Çarşı'ya, taze lokum ve halı var!", "Welcome to Arched Bazaar, fresh delight & carpets!", new(0.58f, 0.24f, 0.18f)),
                ("Derya (Çarşı)",      new(-942f, 0.08f, -192f), Vector3.right,    8f, "Mozaik lambalar akşam çok güzel parlıyor.", "The mosaic lanterns glow beautifully!", new(0.28f, 0.50f, 0.56f)),
                // Extra 14 neighborhood citizens so every avenue & square feels as bustling as Hamidiye!
                ("Burak (Bahariye)",   new(-502f, 0.08f,  140f), Vector3.forward, 16f, "Bahariye'de akşam yürüyüşü harika.", "Evening walk on Bahariye Avenue is great.", new(0.22f, 0.32f, 0.44f)),
                ("Ceren (Yelkenli)",    new(-492f, 0.08f,  218f), Vector3.forward, 14f, "Söğütlüçeşme'den metrobüse yetişiyorum!", "Catching the Metrobus at Söğütlüçeşme!", new(0.68f, 0.36f, 0.46f)),
                ("Tarık (Kumsal)",       new(-544f, 0.08f,  256f), Vector3.right,   10f, "Kumsal sahilinde gitar çalanlar toplanmış.", "Street musicians gathered at Kumsal shore.", new(0.34f, 0.46f, 0.32f)),
                ("Nazlı (Kumsal)",       new(-516f, 0.08f,  288f), Vector3.forward, 12f, "Kumsal kedileri hep bankların üstünde uyuyor.", "Kumsal cats always nap on the benches.", new(0.78f, 0.58f, 0.28f)),
                ("Osman (Sazlık İskelesi)",    new(-504f, 0.08f, -120f), Vector3.forward, 16f, "Sazlık İskelesi çarşısı bugün çok canlı.", "Sazlık İskelesi bazaar is super lively today.", new(0.28f, 0.34f, 0.42f)),
                ("Fatma (Salacak)",    new(-560f, 0.08f, -145f), Vector3.forward, 14f, "Boğaz rüzgarı bugün mis gibi esiyor.", "The Göksu Strait breeze feels wonderful today.", new(0.56f, 0.32f, 0.38f)),
                ("Kerem (Martı Limanı)",   new(-828f, 0.08f,   64f), Vector3.forward, 16f, "Barbaros Bulvarı'ndan sahile iniyorum.", "Heading down Barbaros Blvd to the shore.", new(0.18f, 0.20f, 0.24f)),
                ("İrem (Martı Limanı)",    new(-796f, 0.08f,  124f), Vector3.forward, 12f, "Martı Limanı iskelesinden Yelkenli vapuru kalkıyor!", "Yelkenli ferry is departing Martı Limanı pier!", new(0.62f, 0.26f, 0.28f)),
                ("Arda (Gözcü)",      new(-844f, 0.08f,  226f), Vector3.right,   12f, "Gözcü sokakları fotoğraf çekmek için harika.", "Gözcü streets are amazing for photography.", new(0.30f, 0.38f, 0.48f)),
                ("Sude (Batı Çarşı)",     new(-882f, 0.08f,  188f), Vector3.forward, 14f, "Batı Çarşı sıcak kestane kokuyor!", "The West Market smells of roasted chestnuts!", new(0.72f, 0.28f, 0.24f)),
                ("Yusuf (Eski Meydan)",new(-846f, 0.08f, -157f), Vector3.right,   10f, "Divanyolu'nda tarih her köşede yaşıyor.", "History lives on every corner of Divanyolu.", new(0.38f, 0.34f, 0.26f)),
                ("Aylin (Eski Meydan)",new(-868f, 0.08f, -230f), Vector3.right,   12f, "Kennedy Sahili'nden Marmara görünüyor.", "You can see the Marmara from Kennedy Shore.", new(0.26f, 0.48f, 0.52f)),
                ("Hakan (Kemerli Çarşı)",new(-936f, 0.08f, -192.5f), Vector3.right, 14f, "Nuruosmaniye Kapısı'ndan içeri buyurun!", "Step right in through Nuruosmaniye Gate!", new(0.46f, 0.28f, 0.20f)),
                ("Merve (Beyazıt)",    new(-912f, 0.08f, -110f), Vector3.forward, 14f, "Sahaflar ve Kemerli Çarşı her gün dopdolu.", "Book bazaar and Arched Bazaar are bustling daily.", new(0.52f, 0.38f, 0.58f))
            };

            Transform root = new GameObject("Istanbul_LivingCitizens").transform;
            root.SetParent(transform, false);

            Vector3 initPlayerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            bool isAndroidSpawn = Application.platform == RuntimePlatform.Android;
            for (int i = 0; i < citizens.Length; i++)
            {
                // Trim 7 redundant secondary clones on Android to save ~25 MB of Mixamo bone hierarchies
                if (isAndroidSpawn && i >= 14 && (i & 1) == 1) continue;
                var c = citizens[i];
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, root);
                bool startNear = (initPlayerPos - c.center).sqrMagnitude <= 85f * 85f;
                hum.gameObject.SetActive(startNear);
                hum.name = $"IstanbulCitizen_{i:00}_{c.name}";
                hum.transform.position = c.center;
                Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
                for (int k = 0; k < cols.Length; k++) Destroy(cols[k]);
                CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();  // they were air to cars and to the player
                cap.radius = 0.28f; cap.height = 1.74f; cap.center = new Vector3(0f, 0.87f, 0f);
                Rigidbody body = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

                bool isFemale = c.name.StartsWith("Defne") || c.name.StartsWith("Selin") || c.name.StartsWith("Ayşe") ||
                                c.name.StartsWith("Zeynep") || c.name.StartsWith("Elif") || c.name.StartsWith("Elena") || c.name.StartsWith("Derya");
                CharacterArchetype arch = isFemale
                    ? CharacterArchetype.CasualFemale
                    : (c.name.Contains("Usta") ? CharacterArchetype.Shopkeeper : CharacterArchetype.CasualMale);
                MixamoNpcSkin.TryAttach(hum, arch, c.coat, leatherCoat: false, tintStrength: 0.85f);

                _npcs.Add(new StrollingNpc
                {
                    Root = hum.transform,
                    Rb = body,
                    Hum = hum,
                    Center = c.center,
                    Axis = c.axis.normalized,
                    Span = c.span,
                    Speed = 1.45f + (i % 4) * 0.14f,
                    Side = (i & 1) == 0 ? 1f : -1f,
                    Name = c.name,
                    LineTr = c.tr,
                    LineEn = c.en,
                    NextChatAt = Time.time + 2f + i * 0.5f
                });
            }
        }

        // =====================================================================
        // 4. REAL ISTANBUL TRAFFIC CARS (DRIVING + PARKED) REUSING SULTANBEYLI CAR PREFAB
        // =====================================================================
        private void SpawnIstanbulTrafficAndParkedCars()
        {
            GameObject prefab = AmbientTrafficManager.Instance != null ? AmbientTrafficManager.Instance.TrafficVehiclePrefab : null;
            if (prefab == null) return;

            Transform trafficRoot = new GameObject("Istanbul_MovingTraffic").transform;
            trafficRoot.SetParent(transform, false);

            // 12 Moving Istanbul Cars across Anadolu Sahil Yolu, Avrupa Sahil Yolu, Bosphorus Bridge, Kadıköy, Beşiktaş & Sultanahmet!
            (Vector3 a, Vector3 b, float t0, float speed, float dir, bool bridge)[] routes =
            {
                // Bosphorus Bridge & TEM Highway (East <-> West crossing!)
                (new(-370f, 0.1f,  3.2f), new(-780f, 0.1f,  3.2f), 0.18f, 13.5f,  1f, true),
                (new(-370f, 0.1f,  3.2f), new(-780f, 0.1f,  3.2f), 0.68f, 12.2f,  1f, true),
                (new(-780f, 0.1f, -3.2f), new(-370f, 0.1f, -3.2f), 0.32f, 14.0f,  1f, true),
                (new(-780f, 0.1f, -3.2f), new(-370f, 0.1f, -3.2f), 0.80f, 11.8f,  1f, true),
                // Anadolu Sahil Yolu (Üsküdar <-> Kadıköy): the road ends at the bull square
                (new(-526f, 0.1f, -210f), new(-526f, 0.1f,  182f), 0.25f, 10.5f,  1f, false),
                (new(-534f, 0.1f,  182f), new(-534f, 0.1f, -210f), 0.45f, 11.0f,  1f, false),
                // Avrupa Sahil Yolu (Sultanahmet <-> Beşiktaş <-> Galata)
                (new(-780.6f, 0.1f, -250f), new(-780.6f, 0.1f, 240f), 0.20f, 11.2f,  1f, false),
                (new(-789.4f, 0.1f,  240f), new(-789.4f, 0.1f, -250f), 0.65f, 10.4f,  1f, false),
                // Inner Istanbul Boulevards (Söğütlüçeşme, Barbaros, Kennedy Sahil, Tarlabaşı)
                (new(-481.6f, 0.1f,  11f), new(-481.6f, 0.1f, 299f), 0.35f,  9.5f,  1f, false),
                (new(-832.6f, 0.1f,  54f), new(-832.6f, 0.1f, 133f), 0.50f,  9.2f,  1f, false),
                (new(-969f, 0.1f, -274.4f), new(-794f, 0.1f, -274.4f), 0.40f, 10.2f,  1f, false),
                (new(-962.6f, 0.1f,  54f), new(-962.6f, 0.1f, 251f), 0.55f,  9.8f,  1f, false)
            };

            Color[] carPaints =
            {
                new(0.95f, 0.76f, 0.10f), // Istanbul Yellow Taxi!
                new(0.88f, 0.90f, 0.92f), // Pearl White
                new(0.18f, 0.22f, 0.28f), // Anthracite Grey
                new(0.12f, 0.26f, 0.46f), // Deep Navy
                new(0.62f, 0.14f, 0.16f), // Burgundy
                new(0.68f, 0.72f, 0.76f)  // Metallic Silver
            };

            for (int i = 0; i < routes.Length; i++)
            {
                var r = routes[i];
                GameObject carGo = Instantiate(prefab, trafficRoot);
                carGo.name = $"IstanbulTrafficCar_{i:00}";
                carGo.SetActive(true);
                WorldPhysicsSolidifier.EnsureKinematicRigidbody(carGo);
                if (carGo.GetComponentInChildren<Collider>(true) == null)
                {
                    WorldPhysicsSolidifier.EnsureBoxCollider(carGo, new Vector3(0f, 0.72f, 0f), new Vector3(1.88f, 1.38f, 4.35f));
                }
                Vector3 p = Vector3.Lerp(r.a, r.b, r.t0);
                if (r.bridge) p.y = SampleBridgeRoadY(p.x, out _);
                carGo.transform.position = p;
                Vehicle.VehicleRig.Traffic(carGo, i, withOccupants: true);
                TintTrafficCarBody(carGo, carPaints[i % carPaints.Length]);
                EnsureDrivableTrigger(carGo, $"ist_traffic_car_{i:00}");

                LanePassing.Register(carGo.transform);
                _trafficCars.Add(new MovingTrafficCar
                {
                    Root = carGo.transform, Rig = carGo.GetComponent<Vehicle.VehicleRig>(),
                    Start = r.a,
                    End = r.b,
                    T = r.t0,
                    Speed = r.speed,
                    CurrentSpeed = r.speed * 0.75f,
                    Dir = r.dir,
                    FollowsBridge = r.bridge,
                    Gap = r.bridge ? 6.4f : i < 6 ? 8f : i < 8 ? 8.8f : 4.8f   // the coast roads leave room for the ramp in their middle
                });
            }

            // Cars for the outer districts of the island and the side streets of the west shore: middle of the road from a to b, distance between the lanes
            (Vector2 a, Vector2 b, float gap, int cars)[] outer =
            {
                (new(-330f, 340f), new(330f, 340f), 8f, 4), (new(-330f, -340f), new(330f, -340f), 8f, 4),
                (new(350f, -322f), new(350f, 322f), 8f, 4), (new(-350f, -322f), new(-350f, 322f), 8f, 4),
                (new(216f, 0f), new(336f, 0f), 5.4f, 1), (new(-336f, 0f), new(-240f, 0f), 5.4f, 1),
                (new(258f, 142f), new(338f, 141.4f), 6f, 1), (new(-250f, -76.2f), new(-168f, -77.8f), 6f, 1),
                (new(-268f, 69.2f), new(-184f, 71.3f), 4.6f, 1), (new(162f, 72f), new(242f, 72f), 4.6f, 1),
                (new(-92f, -262f), new(-12f, -262f), 5.4f, 1), (new(162f, -148f), new(272f, -148f), 5.4f, 1),
                (new(182f, -331f), new(202.6f, -264f), 4.6f, 1), (new(-69f, -330f), new(-69f, -272f), 4.6f, 1),
                (new(-484f, -228f), new(-484f, -10f), 5.6f, 2), (new(-915f, 150f), new(-915f, 250f), 5.4f, 1),
                (new(-978f, -262f), new(-978f, -54f), 5.4f, 1), (new(-815f, -110f), new(-815f, -54f), 5.6f, 1)
            };
            var lanes = new List<(Vector3 a, Vector3 b, float t, float speed, float gap)>();
            foreach (var o in outer)
            {
                Vector3 f = new Vector3(o.b.x - o.a.x, 0f, o.b.y - o.a.y).normalized, right = Vector3.Cross(Vector3.up, f) * (o.gap * .5f);
                for (int k = 0; k < o.cars; k++)
                {
                    Vector3 p0 = new Vector3(o.a.x, .1f, o.a.y), p1 = new Vector3(o.b.x, .1f, o.b.y);
                    if (k % 2 == 0) lanes.Add((p0 + right, p1 + right, (k + .7f) / (o.cars + .4f), 9.2f + lanes.Count % 5 * .7f, o.gap));
                    else lanes.Add((p1 - right, p0 - right, 1f - (k + .7f) / (o.cars + .4f), 9.2f + lanes.Count % 5 * .7f, o.gap));
                }
            }
            for (int i = 0; i < lanes.Count; i++)
            {
                var r = lanes[i];
                GameObject carGo = Instantiate(prefab, trafficRoot);
                carGo.name = $"DistrictTrafficCar_{i:00}";
                carGo.SetActive(true);
                WorldPhysicsSolidifier.EnsureKinematicRigidbody(carGo);
                if (carGo.GetComponentInChildren<Collider>(true) == null)
                    WorldPhysicsSolidifier.EnsureBoxCollider(carGo, new Vector3(0f, 0.72f, 0f), new Vector3(1.88f, 1.38f, 4.35f));
                carGo.transform.position = Vector3.Lerp(r.a, r.b, r.t);
                carGo.transform.rotation = Quaternion.LookRotation(r.b - r.a);
                Vehicle.VehicleRig.Traffic(carGo, i + 17, withOccupants: true);
                TintTrafficCarBody(carGo, carPaints[(i * 5 + 1) % carPaints.Length]);
                EnsureDrivableTrigger(carGo, $"district_traffic_car_{i:00}");
                LanePassing.Register(carGo.transform);
                _trafficCars.Add(new MovingTrafficCar { Root = carGo.transform, Rig = carGo.GetComponent<Vehicle.VehicleRig>(), Start = r.a, End = r.b, T = r.t, Speed = r.speed, CurrentSpeed = r.speed * 0.75f, Dir = 1f, Gap = r.gap });
            }

            // 18 Parked Neighborhood Cars & Istanbul Yellow Taxis along Kadıköy, Moda, Üsküdar, Beşiktaş, Galata & Sultanahmet curbs!
            Transform parkedRoot = new GameObject("Istanbul_ParkedCars").transform;
            parkedRoot.SetParent(transform, false);
            (Vector3 pos, float yaw)[] parkedSpots =
            {
                // Kadıköy & Moda
                (new(-512f, 0.08f,  188f),   0f), (new(-512f, 0.08f,  232f), 180f),
                (new(-489f, 0.08f,  112f),   0f), (new(-489f, 0.08f,  168f),   0f),
                (new(-536f, 0.08f,  260f),   0f), (new(-536f, 0.08f,  290f), 180f),
                // Üsküdar
                (new(-522.7f, 0.08f, -142f), 180f), (new(-522.7f, 0.08f, -196f),   0f),
                (new(-489f, 0.08f, -110f),   0f),
                // Beşiktaş
                (new(-830.2f, 0.08f,   62f),   0f), (new(-830.2f, 0.08f,  128f), 0f),
                (new(-839.9f, 0.08f,  76f), 180f),
                // Galata & Beyoğlu
                (new(-806f, 0.08f,  191.2f),  90f), (new(-838f, 0.08f,  254.6f), 90f),
                (new(-920f, 0.08f,  210f),   0f),
                // Sultanahmet & Kapalıçarşı
                (new(-803f, 0.08f, -198.8f),  90f), (new(-906.6f, 0.08f, -176f), 180f),
                (new(-860f, 0.08f, -267.4f), -90f)
            };

            for (int i = 0; i < parkedSpots.Length; i++)
            {
                var sp = parkedSpots[i];
                GameObject pc = Instantiate(prefab, parkedRoot);
                pc.name = $"IstanbulParkedCar_{i:00}";
                pc.SetActive(true);
                Rigidbody rb = pc.GetComponent<Rigidbody>();
                if (rb != null) Destroy(rb);
                pc.transform.position = sp.pos;
                pc.transform.rotation = Quaternion.Euler(0f, sp.yaw, 0f);
                if (pc.GetComponentInChildren<Collider>(true) == null)
                {
                    WorldPhysicsSolidifier.EnsureBoxCollider(pc, new Vector3(0f, 0.72f, 0f), new Vector3(1.88f, 1.38f, 4.35f));
                }
                Vehicle.VehicleRig.Traffic(pc, i);
                TintTrafficCarBody(pc, carPaints[(i + 2) % carPaints.Length]);
                EnsureDrivableTrigger(pc, $"ist_parked_car_{i:00}");
                _parkedCars.Add(pc.transform);
            }
        }

        private static void EnsureDrivableTrigger(GameObject carGo, string id)
        {
            if (carGo == null) return;
            InteractableTrigger trig = carGo.GetComponent<InteractableTrigger>();
            if (trig == null) trig = carGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownVehicle, id, "ui.btn.drive", 4.2f);
        }

        private readonly Dictionary<(Material, Color32), Material> _carPaintCache = new();

        private void TintTrafficCarBody(GameObject car, Color paint)
        {
            if (car == null) return;
            // Zero material clones: Coachwork.shader reads per-renderer paint via SetShaderUserValue.
            if (car.TryGetComponent(out Vehicle.VehicleRig rig))
            {
                rig.SetTrafficPaint((Color32)paint);
                return;
            }
            Color32 keyCol = paint;
            Renderer[] rends = car.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("body") || n.Contains("chassis") || n.Contains("hood") || n.Contains("roof"))
                {
                    var key = (r.sharedMaterial, keyCol);
                    if (!_carPaintCache.TryGetValue(key, out Material m) || m == null)
                    {
                        m = new Material(r.sharedMaterial) { enableInstancing = true };
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", paint);
                        m.color = paint;
                        _carPaintCache[key] = m;
                        _owned.Add(m);
                    }
                    r.sharedMaterial = m;
                }
            }
        }

        // =====================================================================
        // 5. HAMİDİYE-GRADE STREET LIFE: SITTABLE BENCHES, SİMİT/KESTANE CARTS & PLANE TREES
        // =====================================================================
        private void BuildIstanbulStreetFurnitureAndTrees()
        {
            Transform root = new GameObject("Istanbul_StreetLifeFurniture").transform;
            root.SetParent(transform, false);


            // A. 14 REAL SITTABLE WOODEN & IRON BENCHES (2 per Istanbul neighborhood!)
            (Vector3 pos, float yaw, string id)[] benches =
            {
                (new(-536f, 0.05f,  204f),  90f, "seat_ist_kadikoy_1"),
                (new(-524f, 0.05f,  218f), 180f, "seat_ist_kadikoy_2"),
                (new(-558f, 0.05f,  272f), -90f, "seat_ist_moda_1"),
                (new(-558f, 0.05f,  288f), -90f, "seat_ist_moda_2"),
                (new(-562f, 0.05f, -162f), -90f, "seat_ist_uskudar_1"),
                (new(-562f, 0.05f, -178f), -90f, "seat_ist_uskudar_2"),
                (new(-798f, 0.05f,   94f),  90f, "seat_ist_besiktas_1"),
                (new(-812f, 0.05f,  106f), -90f, "seat_ist_besiktas_2"),
                (new(-844f, 0.05f,  186f), -90f, "seat_ist_galata_1"),
                (new(-864f, 0.05f,  206f),  90f, "seat_ist_galata_2"),
                (new(-838f, 0.05f, -184f), -90f, "seat_ist_sultanahmet_1"),
                (new(-838f, 0.05f, -206f), -90f, "seat_ist_sultanahmet_2"),
                (new(-926f, 0.05f, -191f), 180f, "seat_ist_kapalicarsi_1"),
                (new(-944f, 0.05f, -199f),   0f, "seat_ist_kapalicarsi_2")
            };

            for (int i = 0; i < benches.Length; i++)
            {
                var b = benches[i];
                var bGo = new GameObject($"IstanbulBench_{i:00}");
                bGo.transform.SetParent(root, false);
                bGo.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, b.yaw, 0f));
                _culledPropsAndShops.Add(bGo.transform);

                WorldKit.Place("Prop_Bench", bGo.transform, Vector3.zero);
                WorldKit.Solid("SeatSlats", bGo.transform, new Vector3(0f, 0.44f, 0f), new Vector3(1.85f, 0.08f, 0.56f));

                var sitPt = new GameObject("SitPoint").transform;
                sitPt.SetParent(bGo.transform, false);
                sitPt.localPosition = new Vector3(0f, 0.48f, 0.04f);
                sitPt.localRotation = Quaternion.identity;

                var trig = bGo.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.Seat, b.id, "ui.btn.sit", 2.4f);
                var seat = bGo.AddComponent<SeatInteractable>();
                seat.Configure(sitPt, trig, false);
            }

            // B. 7 ICONIC RED ISTANBUL SİMİTÇİ & KESTANECİ STREET CARTS (1 per neighborhood!)
            (Vector3 pos, float yaw, string id, string signTr, string signEn, string prodTr, string prodEn)[] carts =
            {
                (new(-520f, 0.05f,  214f), 180f, "ist_cart_kadikoy",     "YELKENLİ SİMİTÇİSİ",     "YELKENLİ SIMIT CART",     "Çıtır Simit & Çay",     "Crispy Simit & Tea"),
                (new(-544f, 0.05f,  282f), -90f, "ist_cart_moda",        "KUMSAL KESTANECİSİ",      "KUMSAL CHESTNUT CART",     "Közde Sıcak Kestane",   "Hot Roasted Chestnuts"),
                (new(-554f, 0.05f, -160f), -90f, "ist_cart_uskudar",     "SAZLIK SİMİTÇİSİ",     "SAZLIK SIMIT CART",     "Sıcak Simit & Peynir",  "Warm Simit & Cheese"),
                (new(-798f, 0.05f,  106f),  90f, "ist_cart_besiktas",    "MARTI LİMANI SİMİTÇİSİ",    "MARTI HARBOR SIMIT CART",    "Taze Susamlı Simit",    "Fresh Sesame Simit"),
                (new(-848f, 0.05f,  204f), -90f, "ist_cart_galata",      "BATI ÇARŞI KESTANECİSİ",  "WEST MARKET CHESTNUT CART", "Közde Kestane & Mısır", "Roasted Chestnuts & Corn"),
                (new(-834f, 0.05f, -192f), -90f, "ist_cart_sultanahmet", "ESKİ MEYDAN SİMİTÇİSİ", "ESKİ MEYDAN SIMIT CART", "Tarihi Meydan Simidi",  "Historic Square Simit"),
                (new(-922f, 0.05f, -195f),  90f, "ist_cart_kapalicarsi", "KEMERLİ ÇARŞI ŞERBETÇİSİ",  "BAZAAR SHERBET CART",    "Osmanlı Şerbeti & Simit","Ottoman Sherbet & Simit")
            };

            for (int i = 0; i < carts.Length; i++)
            {
                var c = carts[i];
                var cGo = new GameObject($"IstanbulCart_{i:00}");
                cGo.transform.SetParent(root, false);
                cGo.transform.SetPositionAndRotation(c.pos, Quaternion.Euler(0f, c.yaw, 0f));
                _culledPropsAndShops.Add(cGo.transform);

                WorldKit.Place("Prop_SimitCart", cGo.transform, Vector3.zero);
                WorldKit.Solid("CartBase", cGo.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.55f, 0.72f, 0.92f));

                var trig = cGo.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, c.id, "ui.btn.shop", 3.0f);
                trig.SetCustomPrompt($"🥨 {c.signTr}: {c.prodTr} (15 ₺)", $"🥨 {c.signEn}: {c.prodEn} (15 ₺)");
                _shopCounters[trig] = new ShopSpec
                {
                    Id = c.id, SignTr = c.signTr, SignEn = c.signEn,
                    ProductTr = c.prodTr, ProductEn = c.prodEn,
                    PriceTl = 15, EnergyGain = 35f, HealthGain = 10f
                };
            }

            // C. LUSH ISTANBUL PLANE TREES (Çınar Ağaçları) & STONE PLANTERS BATCHED INTO 3 SINGLE DRAW CALLS!
            Vector3[] treeSpots =
            {
                // Kadıköy & Moda
                new(-518f, 0f, 198f), new(-542f, 0f, 224f), new(-516f, 0f, 256f), new(-540f, 0f, 294f), new(-494f, 0f, 162f),
                // Üsküdar
                new(-540f, 0f,-142f), new(-540f, 0f,-198f), new(-500f, 0f,-168f), new(-520f, 0f,-220f),
                // Beşiktaş
                new(-794f, 0f,  74f), new(-818f, 0f, 122f), new(-848f, 0f,  86f), new(-776f, 0f, 134f),
                // Galata & Beyoğlu
                new(-832f, 0f, 174f), new(-876f, 0f, 228f), new(-842f, 0f, 242f), new(-902f, 0f, 172f),
                // Sultanahmet & Kapalıçarşı
                new(-842f, 0f,-181f), new(-830f, 0f,-224f), new(-884f, 0f,-162f), new(-918f, 0f,-218f), new(-954f, 0f,-174f)
            };
            _treeBatchRootGo = new GameObject("Istanbul_TreeBatches");
            for (int i = 0; i < treeSpots.Length; i++)
            {
                GameObject tCol = new GameObject($"TreePlanterCol_{i:00}");
                tCol.transform.SetParent(_treeBatchRootGo.transform, false);
                tCol.transform.position = treeSpots[i];
                BoxCollider pCol = tCol.AddComponent<BoxCollider>();
                pCol.center = new Vector3(0f, 1.25f, 0f);
                pCol.size = new Vector3(1.86f, 2.50f, 1.86f);
                WorldKit.Place("Prop_Planter", tCol.transform, Vector3.zero);
                RealisticTreeUpgrader.Plant(RealisticTreeUpgrader.Kind.Plane, tCol.transform, treeSpots[i] + Vector3.up * 0.38f, 0.8f + (i % 4) * 0.07f);
            }
            _treeBatchRootGo.transform.SetParent(root, false);
        }

        // =====================================================================
        // 6. 14 PETTABLE ISTANBUL STREET CATS (2 FAMOUS CATS PER NEIGHBORHOOD!)
        // =====================================================================
        private void SpawnIstanbulStreetCats()
        {
            StreetCatController templateCat = FindAnyObjectByType<StreetCatController>();
            if (templateCat == null) return;

            Transform root = new GameObject("Istanbul_StreetCats").transform;
            root.SetParent(transform, false);

            (string name, Vector3 pos, Color fur)[] cats =
            {
                ("Tombili (Yelkenli)",    new(-526f, 0.05f,  208f), new(0.84f, 0.56f, 0.28f)),
                ("Mırmır (Yelkenli)",     new(-508f, 0.05f,  198f), new(0.28f, 0.28f, 0.30f)),
                ("Kumsal Tekiri",          new(-550f, 0.05f,  278f), new(0.68f, 0.58f, 0.46f)),
                ("Pati (Kumsal)",          new(-532f, 0.05f,  266f), new(0.92f, 0.90f, 0.86f)),
                ("Salacak Sarmanı",      new(-556f, 0.05f, -166f), new(0.90f, 0.58f, 0.22f)),
                ("Kızkulesi (Sazlık İskelesi)",  new(-544f, 0.05f, -176f), new(0.86f, 0.84f, 0.80f)),
                ("Kartal Kedi",          new(-802f, 0.05f,   98f), new(0.18f, 0.18f, 0.20f)),
                ("Çarşı (Martı Limanı)",     new(-824f, 0.05f,  112f), new(0.76f, 0.52f, 0.30f)),
                ("Gözcü Beyazı",        new(-852f, 0.05f,  192f), new(0.95f, 0.94f, 0.92f)),
                ("Tramvay (Batı Çarşı)",   new(-832f, 0.05f,  222f), new(0.62f, 0.44f, 0.30f)),
                ("Gli (Eski Meydan)",    new(-844f, 0.05f, -196f), new(0.58f, 0.52f, 0.46f)),
                ("Ayasofya",             new(-830f, 0.05f, -166f), new(0.88f, 0.62f, 0.28f)),
                ("Lokum (Kemerli Çarşı)",  new(-930f, 0.05f, -194f), new(0.86f, 0.72f, 0.54f)),
                ("Çaycı (Kemerli Çarşı)",  new(-942f, 0.05f, -196f), new(0.32f, 0.26f, 0.22f))
            };

            for (int i = 0; i < cats.Length; i++)
            {
                var c = cats[i];
                GameObject catGo = Instantiate(templateCat.gameObject, c.pos, Quaternion.Euler(0f, i * 47f, 0f), root);
                catGo.name = $"IstanbulCat_{i:00}_{c.name}";
                catGo.SetActive(true);
                StreetCatController ctrl = catGo.GetComponent<StreetCatController>();
                if (ctrl != null)
                {
                    ctrl.Configure(c.name, c.fur, 3.8f);
                }
            }
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || !_shopCounters.TryGetValue(trig, out ShopSpec s)) return;
            PlayerModeController mode = PlayerModeController.Instance;
            SaveManager sm = SaveManager.Instance;
            if (mode == null || sm == null) return;

            // If carrying farm produce, allow selling it right at any Istanbul market too!
            if (FarmEconomyManager.GetTotalProduceCount() > 0 && s.Id.Contains("market"))
            {
                FarmEconomyManager.SellAllProduce(trig.transform.position);
                return;
            }

            int finalPrice = Mathf.Max(5, Mathf.RoundToInt(s.PriceTl * DynamicStreetEventManager.GetMarketDiscountMultiplier()));
            if (!sm.TrySpend(finalPrice))
            {
                mode.RaiseStatusMessage(En
                    ? $"💸 Not enough cash for {s.ProductEn} ({finalPrice} ₺)."
                    : $"💸 {s.ProductTr} için yeterli paran yok ({finalPrice} ₺).");
                return;
            }

            if (s.EnergyGain > 0f) PlayerNeedsController.Instance?.RestoreEnergy(s.EnergyGain);
            if (s.HealthGain > 0f) PlayerNeedsController.Instance?.RestoreHealth(s.HealthGain);
            GameFeelAudio.PlayCoinChime();
            mode.RaiseStatusMessage(En
                ? $"🛒 Bought {s.ProductEn} at {s.SignEn} (-{finalPrice} ₺ · +{s.EnergyGain:0} Energy, +{s.HealthGain:0} HP)"
                : $"🛒 {s.SignTr} · {s.ProductTr} aldın (-{finalPrice} ₺ · +{s.EnergyGain:0} Enerji, +{s.HealthGain:0} Can)");
        }
    }
}
