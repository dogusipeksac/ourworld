using OurWorld.IslandRules;
using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Populates Istanbul · Sultanbeyli · Hamidiye Mahallesi with a vibrant, LOD-optimized
    /// living ecosystem of 52+ additional diverse NPCs and 41+ skeletal-animated wildlife actors
    /// powered by our custom Blender 5.3.0 & CC0 FBX rigs:
    /// - Strolling neighbors, joggers, tea garden guests, simit/tea vendors, sports spectators & farm residents
    ///   with context-aware Turkish speech bubbles reacting to time of day & player trophies.
    /// - Interactive flocks of Istanbul Pigeons (OW_Pigeon: Peck, Walk, Fly takeoff arcs when approached!).
    /// - Fluffy rigged Istanbul Street Cats (OW_StreetCat: Idle, Walk, Sit, Happy petting!).
    /// - Friendly Golden Street Dogs (OW_StreetDog: Idle, Walk, Gallop, Happy + 25s companion follow!).
    /// - Graceful Sultanbeyli Lake Swans (OW_LakeSwan: Swim & WingSpread!).
    /// - Horned Anatolian Farm Goats at Aydos Farm (OW_FarmGoat: Idle, Walk, Eating, Happy + fresh milk/cheese!).
    /// </summary>
    public sealed class LivingNeighborhoodPopulator : MonoBehaviour
    {
        public static LivingNeighborhoodPopulator Instance { get; private set; }

        private enum NpcRole { Stroller, Jogger, Spectator, Vendor, SeatedTeaGuest }

        private sealed class LivingNpc
        {
            public string InteractableId;
            public GameObject Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Humanoid;
            public NpcRole Role;
            public CrowdBudget Schedule;
            public float Pace = 1f;
            public bool OffDuty;
            public NpcDailyMind Mind;
            public string DisplayName;
            public Vector3[] Route;
            public int WaypointIdx;
            public float Speed;
            public float PauseTimer;
            public float CheerTimer;
            public float NextGreetingAllowed;
            public string[] Lines;
            public float BaseYaw;
            public float TalkTimer;
            public float LookRetarget;
            public LivingNpc Partner;
            public bool LookingAtPlayer;

            // Smart dodging, weather, bump & stuck recovery state
            public float BumpCooldown;
            public float VehicleHitCooldown;
            public float SidestepTimer;
            public float SidestepDuration;
            public float SidestepPeakSpeed;
            public Vector3 SidestepDir;
            public float CarDodgeCooldown;
            public float EventReactCooldown;
            public bool RainShieldActive;
            public Vector3 LastProgressPos;
            public float StuckTimer;

            // Street-fight, health & unconscious knockout state
            public bool IsFighter;
            public float Health;
            public float MaxHealth;
            public bool IsKnockedOut;
            public float HitCooldown;
            public float KnockdownTimer;
            public float FleeTimer;
            public float FightTimer;
            public float PunchCooldown;
            public float PendingPunchTimer;
            public bool PendingPunchHeavy;
            public int PunchCombo;
            public int HitCount;
            public Vector3 StumbleVel;
            public Vector3 FleeDir;
            public Vector3 AirVel;
            public bool IsAirborne;
        }

        private sealed class FlockPigeon
        {
            public Transform Root;
            public SkeletalClipPlayer Skel;
            public Vector3 HomePos;
            public Vector3 TargetPos;
            public Vector3 TakeoffPos;
            public Vector3 LandingPos;
            public bool Flying;
            public float FlyTimer;
            public float FlyDuration;
            public float OrbitAngle;
            public float OrbitRadius;
            public float OrbitHeight;
            public float StateTimer;
            public float CurrentSpeed;
            public float BankRoll;
            public bool Walking;
        }

        private sealed class LivingAnimal
        {
            public string Id;
            public string Kind; // "cat", "dog", "goat"
            public string DisplayName;
            public Transform Root;
            public Rigidbody Rb;
            public SkeletalClipPlayer Skel;
            public Transform HeadBone;
            public Vector3 HomePos;
            public Vector3 TargetPos;
            public float WanderRadius;
            public float WalkSpeed;
            public float RefWalkSpeed;
            public float CurrentSpeed;
            public float CurHeadYaw;
            public float StateTimer;
            public float HappyTimer;
            public float FollowPlayerTimer;
            public float ReactCooldown;
            public float LastRewardTime;
            public bool Walking;
            public bool Sitting;
            public bool Retreating;
            public bool FollowMoving;
            public bool IsGalloping;
            public float HitCooldown;
            public float AggressiveTimer;
            public float AttackCooldown;
            public float FleeTimer;
            public Vector3 FleeDir;
            public Vector3 StumbleVel;
            public int HitCount;
        }

        private sealed class LakeSwan
        {
            public Transform Root;
            public SkeletalClipPlayer Skel;
            public Vector3 Center;
            public float RadiusX;
            public float RadiusZ;
            public float Speed;
            public float Phase;
            public float Angle;
            public float SpeedScale;
            public bool Initialized;
        }

        private static readonly RaycastHit[] AnimalObstacleHits = new RaycastHit[4];

        private readonly List<LivingNpc> _npcs = new List<LivingNpc>(64);
        private readonly List<FlockPigeon> _pigeons = new List<FlockPigeon>(24);
        private readonly List<LivingAnimal> _animals = new List<LivingAnimal>(24);
        private readonly List<LakeSwan> _swans = new List<LakeSwan>(6);
        private readonly List<Material> _ownedMats = new List<Material>(32);

        private float _globalBubbleCooldown;
        private bool _subscribed;

        public int SpawnedNpcCount => _npcs.Count;
        public int SpawnedAnimalCount => _pigeons.Count + _animals.Count + _swans.Count;

        private static readonly Color[] ShirtPalette =
        {
            new Color(0.14f, 0.56f, 0.62f), // Istanbul Turquoise
            new Color(0.76f, 0.22f, 0.24f), // Crimson
            new Color(0.86f, 0.62f, 0.18f), // Ochre Gold
            new Color(0.24f, 0.46f, 0.28f), // Olive Forest
            new Color(0.22f, 0.34f, 0.64f), // Bosphorus Navy
            new Color(0.66f, 0.34f, 0.52f), // Plum
            new Color(0.84f, 0.44f, 0.24f), // Terracotta
            new Color(0.32f, 0.58f, 0.50f), // Mint Sage
            new Color(0.88f, 0.84f, 0.74f), // Cream Linen
            new Color(0.30f, 0.32f, 0.40f)  // Charcoal Slate
        };

        private static readonly string[] NeighborNames =
        {
            "Ahmet Abi", "Ayşe Teyze", "Mehmet", "Zeynep", "Emre", "Elif", "Mustafa Amca", "Fatma Hanım",
            "Can", "Selin", "Burak", "Merve", "Hakan", "Büşra", "Oğuz", "Derya",
            "Cevdet Amca", "Hatice Teyze", "Yusuf", "İrem", "Kadir", "Sude", "Tarık", "Gizem",
            "Ömer", "Nisa", "Berkay", "Ceren", "Sinan", "Damla"
        };

        private static readonly string[] StreetGreetings =
        {
            "Günaydın komşu, hava bugün harika!",
            "Çay bahçesinde taze dem var, uğra mutlaka!",
            "Mahallemiz her geçen gün daha da güzelleşiyor.",
            "Selman Sokağı'nda simit kokusu harika!",
            "Gölet kenarında yürüyüş yaptın mı bugün?",
            "Çamtepe Çiftliği'nin taze sütü efsane olmuş!",
            "Spor sahaları bugün çok canlı, maç var!",
            "Havadis Sokağı'ndaki taş fırından sıcak börek kokusu geliyor!",
            "Kadife Sokağı'ndaki kıraathanede akşam çayı bir başka güzel!"
        };

        private static readonly string[] SpectatorLines =
        {
            "Haydi göster hünerini, tribün arkanda!",
            "O ne falsolu vuruştu öyle, helal olsun!",
            "Mahalle şampiyonası çok çekişmeli geçiyor!",
            "Harika oynuyorsun, skor tabelasını salladın!",
            "Birazdan 50m yüzme yarışı başlayacak!"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_LivingNeighborhoodPopulator");
            go.AddComponent<LivingNeighborhoodPopulator>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private IEnumerator Start()
        {
            // Wait 2 frames so Player, IslandThemeOverhaul & FarmBuilder finish installing
            yield return null;
            yield return null;

            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template != null)
            {
                SpawnDenseLivingNpcs(template);
            }

            SpawnPigeonFlocks();
            SpawnRiggedStreetCats();
            SpawnRiggedStreetDogs();
            SpawnLakeSwans();
            SpawnAydosFarmGoats();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleLivingAnimalInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }

            NpcWorldAwareness.OnViolenceOccurred += HandleWorldViolenceForLivingNpcs;
            NpcWorldAwareness.OnHornHeard += HandleWorldHornForLivingNpcs;
            NpcWorldAwareness.OnCarAlarmSounded += HandleWorldAlarmForLivingNpcs;
            NpcWorldAwareness.OnPropImpactOccurred += HandleWorldPropImpactForLivingNpcs;
            NpcWorldAwareness.OnRecklessDriving += HandleWorldRecklessDrivingForLivingNpcs;
            NpcWorldAwareness.OnGoodDeedWitnessed += HandleWorldGoodDeedForLivingNpcs;

            Debug.Log($"[LivingNeighborhoodPopulator] Spawned {_npcs.Count} living NPCs and {SpawnedAnimalCount} rigged animals (Pigeons={_pigeons.Count}, Cats/Dogs/Goats={_animals.Count}, Swans={_swans.Count}).");
        }

        private void OnDestroy()
        {
            NpcWorldAwareness.OnViolenceOccurred -= HandleWorldViolenceForLivingNpcs;
            NpcWorldAwareness.OnHornHeard -= HandleWorldHornForLivingNpcs;
            NpcWorldAwareness.OnCarAlarmSounded -= HandleWorldAlarmForLivingNpcs;
            NpcWorldAwareness.OnPropImpactOccurred -= HandleWorldPropImpactForLivingNpcs;
            NpcWorldAwareness.OnRecklessDriving -= HandleWorldRecklessDrivingForLivingNpcs;
            NpcWorldAwareness.OnGoodDeedWitnessed -= HandleWorldGoodDeedForLivingNpcs;

            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleLivingAnimalInteracted;
            }
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // 1. DENSE LIVING NEIGHBORHOOD NPCs (52+ CHARACTERS WITH 3-TIER LOD!)
        // =====================================================================
        private void SpawnDenseLivingNpcs(ProceduralHumanoid template)
        {
            Transform npcRoot = new GameObject("Living_Istanbul_NPCs").transform;
            npcRoot.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;
            Material[] shirtMats = new Material[ShirtPalette.Length];
            for (int i = 0; i < ShirtPalette.Length; i++)
            {
                Material m = new Material(lit) { color = ShirtPalette[i] };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", ShirtPalette[i]);
                shirtMats[i] = m;
                _ownedMats.Add(m);
            }

            int idx = 0;

            // A. 50 Lively Sidewalk, Avenue, Plaza, Sports, Park, Lake, Farm & Outer Hamidiye Strollers & Joggers!
            // Dense staggered sidewalk walkers right along Selman Sokağı, Bakkal, Kuzey Plaza AVM, Mürşit Cd. & Gölet
            // make the player's core neighborhoods immediately feel like a living, breathing Istanbul city!
            Vector3[][] strollRoutes =
            {
                // Selman Sokağı — North Sidewalk (4 staggered commuters/strollers + 1 brisk jogger!)
                new[] { new Vector3(-74f, 0.06f,  4.8f), new Vector3(-16f, 0.06f,  4.8f) },
                new[] { new Vector3(-28f, 0.06f,  4.8f), new Vector3( 28f, 0.06f,  4.8f) },
                new[] { new Vector3( 66f, 0.06f,  4.8f), new Vector3(  6f, 0.06f,  4.8f) },
                new[] { new Vector3(-68f, 0.06f,  5.1f), new Vector3( 76f, 0.06f,  5.1f) }, // Jogger
                // Selman Sokağı — South Sidewalk (4 staggered shoppers/neighbors around Home No:48 & Bakkal!)
                new[] { new Vector3( 74f, 0.06f, -4.8f), new Vector3( 14f, 0.06f, -4.8f) },
                new[] { new Vector3( 30f, 0.06f, -4.8f), new Vector3(-26f, 0.06f, -4.8f) },
                new[] { new Vector3(-12f, 0.06f, -4.8f), new Vector3(-72f, 0.06f, -4.8f) },
                new[] { new Vector3(-36f, 0.06f, -5.0f), new Vector3( 46f, 0.06f, -5.0f) },
                // Kuzey Plaza AVM & Seyyid Kutup Bus Stop Corridor (4 busy mall shoppers & commuters!)
                new[] { new Vector3(-90.4f, 0.06f, -58f), new Vector3(-90.4f, 0.06f,  16f) },
                new[] { new Vector3(-90.4f, 0.06f,  54f), new Vector3(-90.4f, 0.06f, -22f) },
                new[] { new Vector3(-126f,  0.06f, -54.8f), new Vector3(-92f, 0.06f, -54.8f) },
                new[] { new Vector3(-96f,   0.06f,  -4.8f), new Vector3(-138f, 0.06f, -4.8f) },
                // Mürşit Cd., Auto Gallery & Park Entrance (2 extra brisk walkers)
                new[] { new Vector3(-72f, 0.06f, 51.2f), new Vector3( 18f, 0.06f, 51.2f) },
                new[] { new Vector3( 76f, 0.06f, 51.2f), new Vector3(-14f, 0.06f, 51.2f) },
                // Fatih Bulvarı · Saat Kulesi Meydanı (full width -138..+140!)
                new[] { new Vector3(-136f, 0.06f, 132.4f), new Vector3(136f, 0.06f, 132.4f) },
                new[] { new Vector3(124f, 0.06f, 152.0f), new Vector3(-124f, 0.06f, 152.0f) },
                new[] { new Vector3(-34f, 0.06f, 132.4f), new Vector3( 36f, 0.06f, 132.4f) },
                // Atatürk Caddesi (wide TEM pine avenue!)
                new[] { new Vector3(-134f, 0.06f, 90.2f), new Vector3(132f, 0.06f, 90.2f) },
                new[] { new Vector3(118f, 0.06f, 101.6f), new Vector3(-118f, 0.06f, 101.6f) },
                // Mürşit Caddesi & Hamidiye Parkı Tea Garden Loop (wide -132..+132!)
                new[] { new Vector3(-132f, 0.06f, 51.2f), new Vector3(132f, 0.06f, 51.2f) },
                new[] { new Vector3(-33.5f, 0.06f, 61.2f), new Vector3(-7.6f, 0.06f, 61.2f), new Vector3(-4.2f, 0.06f, 64.5f), new Vector3(-4.2f, 0.06f, 88.2f), new Vector3(-33.5f, 0.06f, 88.2f) },
                // Petrol Yolu Caddesi (full wide commercial strip -138..+138!)
                new[] { new Vector3(-138f, 0.06f, -71.8f), new Vector3(138f, 0.06f, -71.8f) },
                new[] { new Vector3(128f, 0.06f, -84.2f), new Vector3(-128f, 0.06f, -84.2f) },
                new[] { new Vector3(-42f, 0.06f, -71.8f), new Vector3( 48f, 0.06f, -71.8f) },
                // Aziziye Caddesi · İTO İlkokulu (-134..+134!)
                new[] { new Vector3(-134f, 0.06f, -119.5f), new Vector3(132f, 0.06f, -119.5f) },
                new[] { new Vector3(118f, 0.06f, -108.5f), new Vector3(-118f, 0.06f, -108.5f) },
                // Zübeyde Hanım Caddesi (wide residential avenue -134..+134!)
                new[] { new Vector3(-134f, 0.06f, -151.2f), new Vector3(134f, 0.06f, -151.2f) },
                new[] { new Vector3(122f, 0.06f, -140.5f), new Vector3(-122f, 0.06f, -140.5f) },
                // 53 Eyyubi, Seyyid Kutup & Abdülkadir Udeh Full North-South Arterials (-175..+175!)
                new[] { new Vector3(-153.2f, 0.06f, -172f), new Vector3(-153.2f, 0.06f, 172f) },
                new[] { new Vector3(-90.2f, 0.06f, -168f), new Vector3(-90.2f, 0.06f, 172f) },
                new[] { new Vector3(93.2f, 0.06f, -172f), new Vector3(93.2f, 0.06f, 172f) },
                // Sports Complex & Mosque Courtyard Walkway
                new[] { new Vector3(-52f, 0.06f, -24.5f), new Vector3(84f, 0.06f, -24.5f) },
                new[] { new Vector3(82f, 0.06f, -22.5f), new Vector3(-48f, 0.06f, -22.5f) },
                new[] { new Vector3(44f, 0.06f, -19.5f), new Vector3(72f, 0.06f, -19.5f), new Vector3(72f, 0.06f, -24.5f), new Vector3(44f, 0.06f, -24.5f) },
                new[] { new Vector3(48.0f, 0.06f, -17.5f), new Vector3(63.5f, 0.06f, -17.5f), new Vector3(63.5f, 0.06f, -20.5f), new Vector3(48.0f, 0.06f, -20.5f) },
                // Lake Boulevard & Sultanbeyli Göleti Promenade (strollers + joggers!)
                new[] { new Vector3(-118f, 0.06f, 5.2f), new Vector3(-164f, 0.06f, 5.2f) },
                new[] { new Vector3(-165f, 0.06f, -28f), new Vector3(-165f, 0.06f, 28f) },
                new[] { new Vector3(-163f, 0.06f, 24f), new Vector3(-163f, 0.06f, -24f) },
                new[] { new Vector3(-168f, 0.06f, -2f), new Vector3(-181f, 0.44f, -0.8f) },
                // Aydos Farm Country Road & Wide Farmyard
                new[] { new Vector3(118f, 0.06f, 4.2f), new Vector3(150f, 0.06f, 4.2f) },
                new[] { new Vector3(160f, 0.06f, 2.7f), new Vector3(206f, 0.06f, 2.7f) },
                new[] { new Vector3(202f, 0.06f, -34f), new Vector3(238f, 0.06f, -34f) },
                // Havadis Sokağı (Z = +186) full-span strollers & joggers (-136..+136!)
                new[] { new Vector3(-136f, 0.06f, 180.5f), new Vector3(-10f, 0.06f, 180.5f) },
                new[] { new Vector3(136f, 0.06f, 191.2f), new Vector3(-12f, 0.06f, 191.2f) },
                new[] { new Vector3(-128f, 0.06f, 191.2f), new Vector3(44f, 0.06f, 191.2f) },
                new[] { new Vector3(-24f, 0.06f, 180.5f), new Vector3(136f, 0.06f, 180.5f) },
                // Kadife Sokağı (Z = -186) full-span strollers & joggers (-136..+136!)
                new[] { new Vector3(-136f, 0.06f, -180.5f), new Vector3(-10f, 0.06f, -180.5f) },
                new[] { new Vector3(136f, 0.06f, -191.2f), new Vector3(-12f, 0.06f, -191.2f) },
                new[] { new Vector3(-128f, 0.06f, -191.2f), new Vector3(44f, 0.06f, -191.2f) },
                new[] { new Vector3(-24f, 0.06f, -180.5f), new Vector3(136f, 0.06f, -180.5f) }
            };

            bool isAndroidSpawn = Application.platform == RuntimePlatform.Android;
            for (int r = 0; r < strollRoutes.Length; r++)
            {
                // Preserve ALL 14 core Selman / AVM / Mürşit walkers even on Android; trim only redundant outer clones
                if (isAndroidSpawn && r >= 16 && (r & 1) == 1) continue;
                bool isJogger = (r == 3 || r == 14 || r == 20 || r == 28 || r == 31 || r == 36 || r == 39 || r == 43 || r == 47);
                SpawnNpcInstance(
                    npcRoot, template, shirtMats[idx % shirtMats.Length],
                    NeighborNames[idx % NeighborNames.Length],
                    isJogger ? NpcRole.Jogger : NpcRole.Stroller,
                    strollRoutes[r],
                    isJogger ? UnityEngine.Random.Range(3.25f, 3.85f) : UnityEngine.Random.Range(1.58f, 2.15f),
                    0f,
                    StreetGreetings,
                    idx++);
            }

            // B. 14 Cheering Sports Spectators around Football, Volleyball, Tennis, Basketball & Pool!
            (Vector3 pos, float yaw, string title)[] spectators =
            {
                // Halı Saha Football sideline fans (west fence X=-23.2, east fence X=-4.8, dugout/bleacher at X=-3.1..-2.9 Z=-49..-36)
                (new Vector3(-24.6f, 0.06f, -35.0f),  90f, "Tribün Taraftarı"),
                (new Vector3(-24.6f, 0.06f, -41.5f),  90f, "Mahalle Gençleri"),
                (new Vector3( -3.4f, 0.06f, -34.0f), -90f, "Halı Saha İzleyicisi"),
                (new Vector3( -3.4f, 0.06f, -51.5f), -90f, "Spor Tutkunu"),
                // Plaj Voleybolu fans (sand curb X=53.6..64.4, west bleacher at X=53.0 Z=-41..-38)
                (new Vector3(51.8f,  0.06f, -36.5f),  90f, "Voleybol Taraftarı"),
                (new Vector3(65.8f,  0.06f, -41.5f), -90f, "Voleybol İzleyicisi"),
                // Tennis Court spectators (cage X=-48.6..-33.4, east bleacher at X=-31.65 Z=-44..-40)
                (new Vector3(-49.8f, 0.06f, -36.0f),  90f, "Tenis İzleyicisi"),
                (new Vector3(-32.0f, 0.06f, -36.0f), -90f, "Kort Hakemi"),
                // Basketball fans (cage X=33.8..48.2, west bleacher at X=32.5 Z=-47..-43)
                (new Vector3(32.3f,  0.06f, -38.5f),  90f, "Basketbol Taraftarı"),
                (new Vector3(49.6f,  0.06f, -41.0f), -90f, "Sokak Basketbolcusu"),
                // Swimming Pool sun-deck fans & lifeguard!
                (new Vector3(16.0f,  1.42f, -33.6f), 180f, "Havuz Hakemi"),
                (new Vector3(11.5f,  1.42f, -33.6f), 170f, "Yüzme İzleyicisi"),
                (new Vector3(20.5f,  1.42f, -33.6f), 190f, "Yüzme İzleyicisi"),
                (new Vector3(24.5f,  1.42f, -40.0f), -90f, "Cankurtaran")
            };
            for (int s = 0; s < spectators.Length; s++)
            {
                var sp = spectators[s];
                SpawnNpcInstance(
                    npcRoot, template, shirtMats[idx % shirtMats.Length],
                    sp.title, NpcRole.Spectator,
                    new[] { sp.pos }, 0f, sp.yaw,
                    SpectatorLines, idx++);
            }

            // C. 6 Iconic Istanbul Street Vendors spread across Saat Kulesi, Sports Complex, Park, Lake, Havadis & Kadife!
            (Vector3 pos, float yaw, string name, string[] lines)[] vendors =
            {
                (new Vector3(-12.8f, 0.16f, 141.2f), 180f, "Saat Kulesi Simitçisi", new[] { "Saat Kulesi meydanında taze çıtır simit var!", "Sabah simidi 10 TL, susamlı çıtır!" }),
                (new Vector3(-23.7f, 0.06f, -21.8f), -60f, "Simitçi Kemal", new[] { "Maç arası sıcak simit al, enerjin dolsun!", "Halı sahada gol atan simidi kapar!" }),
                (new Vector3(-22.4f, 0.06f,  69.2f),  90f, "Park Çaycısı", new[] { "Çınarlı Parkı'nda tavşan kanı çaylar taze!", "Buyur otur komşu, çayın hemen geliyor!" }),
                (new Vector3(-163.3f, 0.06f, -5.2f), -90f, "Gölet Simitçisi", new[] { "Gölet manzarasında sıcak simit gibisi yok!", "Kuğular da simit kokusuna geliyor!" }),
                (new Vector3( 33.2f, 0.06f, -71.8f), 180f, "Petrol Yolu Kestanecisi", new[] { "Közde sıcak kestane, akşam serinliğinde birebir!", "Petrol Yolu'ndan geçerken uğra komşu!" }),
                (new Vector3(-10.0f, 0.06f,-119.5f), 180f, "Okul Önü Simitçisi", new[] { "Teneffüs zili çaldı, taze açma ve simit hazır!", "Aziziye'nin en çıtır simidi burada!" })
            };
            for (int v = 0; v < vendors.Length; v++)
            {
                var vd = vendors[v];
                SpawnNpcInstance(npcRoot, template, shirtMats[idx % shirtMats.Length], vd.name, NpcRole.Vendor, new[] { vd.pos }, 0f, vd.yaw, vd.lines, idx++);
            }

            // D. 12 Seated Tea Garden, Plaza, Lakeside, Farm, Havadis & Kadife Guests — every single guest sits cleanly on a REAL chair!
            // (hasOwnChair = false means they sit on an existing OW_TeaGardenSet bistro chair at exact rotated coordinates;
            //  hasOwnChair = true spawns a sculpted wooden Turkish tea chair directly underneath them so nobody ever floats in mid-air!)
            (Vector3 pos, float yaw, bool spawnChair)[] teaGuests =
            {
                (new Vector3(-18.0f,   0.06f,   67.2f),  -90f, true),  // Hamidiye Parkı
                (new Vector3(-18.0f,   0.06f,   71.4f),  -90f, true),  // Hamidiye Parkı
                (new Vector3( 12.4f,   0.16f,  141.4f),  180f, true),  // Fatih Saat Kulesi, on the island and out of the bus lane
                (new Vector3( 14.1f,   0.16f,  141.6f),  180f, true),  // Fatih Saat Kulesi
                (new Vector3( -1.62f,  0.04f,  -23.50f), -90f, false), // Spor Kompleksi Havuz Önü, on the chair of the tea set
                (new Vector3(  3.04f,  0.04f,  -23.77f), -72f, false), // Spor Kompleksi Havuz Önü, on the chair of the tea set
                (new Vector3(-164.42f, 0.05f,    8.08f),-175f, false), // Sultanbeyli Göleti, on the chair of the tea set
                (new Vector3(-164.58f, 0.05f,   12.28f), 175f, false), // Sultanbeyli Göleti, on the chair of the tea set
                (new Vector3( 49.2f,   0.06f,  -15.0f),  -90f, true),  // Hz. Osman Camii
                (new Vector3( 201.0f,  0.06f,    4.6f),  180f, true),  // Aydos Çiftliği
                (new Vector3(-21.5f,   0.04f, -181.55f),   0f, true),  // Kadife Kıraathanesi Table 1 (faces +Z table at -180.5)
                (new Vector3(-10.5f,   0.04f, -181.55f),   0f, true)   // Kadife Kıraathanesi Table 2 (faces +Z table at -180.5)
            };
            for (int g = 0; g < teaGuests.Length; g++)
            {
                var tg = teaGuests[g];
                if (tg.spawnChair)
                {
                    SpawnTeaGuestWoodenChair(npcRoot, tg.pos, tg.yaw, g);
                }
                SpawnNpcInstance(
                    npcRoot, template, shirtMats[idx % shirtMats.Length],
                    NeighborNames[idx % NeighborNames.Length],
                    NpcRole.SeatedTeaGuest,
                    new[] { tg.pos }, 0f, tg.yaw,
                    StreetGreetings, idx++);
            }

            // Pair each seated tea guest with its nearest seated neighbor within 3.5 m
            const float pairMaxSq = 3.5f * 3.5f;
            for (int a = 0; a < _npcs.Count; a++)
            {
                LivingNpc guestA = _npcs[a];
                if (guestA.Role != NpcRole.SeatedTeaGuest || guestA.Root == null) continue;
                LivingNpc best = null;
                float bestDistSq = pairMaxSq;
                Vector3 posA = guestA.Root.transform.position;
                for (int b = 0; b < _npcs.Count; b++)
                {
                    if (a == b) continue;
                    LivingNpc guestB = _npcs[b];
                    if (guestB.Role != NpcRole.SeatedTeaGuest || guestB.Root == null) continue;
                    float dSq = (guestB.Root.transform.position - posA).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = guestB;
                    }
                }
                guestA.Partner = best;
            }
        }

        private static Vector3 NudgeClearOfSolidProps(Vector3 pos)
        {
            if (NpcSmartNavigation.IsInsideSportsCourt(pos, 0.35f))
            {
                pos = NpcSmartNavigation.PushOutOfSportsCourt(pos, 1.0f);
            }
            if (!Physics.CheckCapsule(pos + Vector3.up * 0.45f, pos + Vector3.up * 1.55f, 0.34f, ~0, QueryTriggerInteraction.Ignore))
                return pos;

            for (float r = 1.25f; r <= 2.4f; r += 0.55f)
            {
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * (Mathf.PI * 0.25f);
                    Vector3 cand = pos + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                    if (NpcSmartNavigation.IsInsideSportsCourt(cand, 0.35f)) continue;
                    if (!Physics.CheckCapsule(cand + Vector3.up * 0.45f, cand + Vector3.up * 1.55f, 0.34f, ~0, QueryTriggerInteraction.Ignore))
                        return cand;
                }
            }
            return pos;
        }

        private Material _teaChairWoodMat;
        private Material _teaChairFrameMat;

        private void SpawnTeaGuestWoodenChair(Transform parent, Vector3 groundPos, float yaw, int serial)
        {
            if (_teaChairWoodMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _teaChairWoodMat = new Material(lit);
                if (_teaChairWoodMat.HasProperty("_BaseColor")) _teaChairWoodMat.SetColor("_BaseColor", new Color(0.52f, 0.34f, 0.19f));
                if (_teaChairWoodMat.HasProperty("_Smoothness")) _teaChairWoodMat.SetFloat("_Smoothness", 0.28f);
                _teaChairFrameMat = new Material(lit);
                if (_teaChairFrameMat.HasProperty("_BaseColor")) _teaChairFrameMat.SetColor("_BaseColor", new Color(0.16f, 0.22f, 0.24f));
                if (_teaChairFrameMat.HasProperty("_Smoothness")) _teaChairFrameMat.SetFloat("_Smoothness", 0.45f);
                _ownedMats.Add(_teaChairWoodMat);
                _ownedMats.Add(_teaChairFrameMat);
            }

            GameObject chair = new GameObject($"TeaGuestChair_{serial:00}");
            chair.transform.SetParent(parent, false);
            chair.transform.position = groundPos;
            chair.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Seat top rests cleanly at Y = +0.47m (matches SeatedTeaGuest root Y = groundY + 0.47f)
            if (WorldKit.Place("Prop_TeaChair", chair.transform, Vector3.zero, 0f) == null)
            {
                CreateChairPart("Seat", chair.transform, new Vector3(0f, 0.445f, 0f), new Vector3(0.48f, 0.05f, 0.46f), _teaChairWoodMat);
                CreateChairPart("BackSlatUpper", chair.transform, new Vector3(0f, 0.80f, -0.21f), new Vector3(0.46f, 0.16f, 0.04f), _teaChairWoodMat);
                CreateChairPart("BackSlatLower", chair.transform, new Vector3(0f, 0.62f, -0.21f), new Vector3(0.44f, 0.09f, 0.035f), _teaChairWoodMat);
                CreateChairPart("BackPostL", chair.transform, new Vector3(-0.20f, 0.67f, -0.21f), new Vector3(0.04f, 0.46f, 0.04f), _teaChairFrameMat);
                CreateChairPart("BackPostR", chair.transform, new Vector3( 0.20f, 0.67f, -0.21f), new Vector3(0.04f, 0.46f, 0.04f), _teaChairFrameMat);

                float[] lx = { -0.19f, 0.19f };
                float[] lz = { -0.18f, 0.18f };
                for (int ix = 0; ix < 2; ix++)
                {
                    for (int iz = 0; iz < 2; iz++)
                    {
                        CreateChairPart($"Leg_{ix}_{iz}", chair.transform, new Vector3(lx[ix], 0.22f, lz[iz]), new Vector3(0.042f, 0.44f, 0.042f), _teaChairFrameMat);
                    }
                }
            }

            // Solid chair collider so players, vehicles & NPCs never clip through tea garden chairs!
            BoxCollider chairCol = chair.AddComponent<BoxCollider>();
            chairCol.center = new Vector3(0f, 0.46f, -0.02f);
            chairCol.size = new Vector3(0.50f, 0.90f, 0.48f);
        }

        private static void CreateChairPart(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localScale = scale;
            Collider c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void SpawnNpcInstance(
            Transform parent,
            ProceduralHumanoid template,
            Material shirtMat,
            string displayName,
            NpcRole role,
            Vector3[] route,
            float speed,
            float baseYaw,
            string[] lines,
            int index)
        {
            // Real diverse stylized-realistic Blender 5.3.0 silhouettes (9 distinct archetypes!) with live PBR materials!
            bool isElderWoman = !string.IsNullOrEmpty(displayName) && displayName.Contains("Teyze");
            bool isElderMan = !string.IsNullOrEmpty(displayName) && displayName.Contains("Amca");
            bool isElder = isElderWoman || isElderMan;
            CharacterArchetype meshArch = isElderWoman ? CharacterArchetype.ElderFemale
                : isElderMan ? CharacterArchetype.ElderMale
                : role == NpcRole.Vendor ? CharacterArchetype.Shopkeeper
                : (index % 5 == 4 ? CharacterArchetype.SportyYouth
                : ((index % 2 == 1) ? CharacterArchetype.CasualFemale : CharacterArchetype.CasualMale));
            Color shirtCol = (shirtMat != null && shirtMat.HasProperty("_BaseColor"))
                ? shirtMat.GetColor("_BaseColor")
                : new Color(0.24f, 0.38f, 0.56f);
            Color[] npcPants =
            {
                new Color(0.16f, 0.24f, 0.38f),
                new Color(0.14f, 0.15f, 0.18f),
                new Color(0.36f, 0.31f, 0.25f),
                new Color(0.20f, 0.22f, 0.28f)
            };
            Color pantsCol = npcPants[index % npcPants.Length];
            Color hairCol = isElder
                ? new Color(0.68f, 0.69f, 0.72f)
                : RealisticCharacterFactory.DiverseHairPalette[(index * 3) % RealisticCharacterFactory.DiverseHairPalette.Length];
            Color skinCol = RealisticCharacterFactory.DiverseSkinPalette[(index * 2) % RealisticCharacterFactory.DiverseSkinPalette.Length];

            ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                parent, meshArch, template, shirtCol, pantsCol, hairCol, skinCol, height: 1.78f);
            if (hum == null) hum = ProceduralHumanoid.CloneVisible(template, parent);
            hum.name = $"LivingNPC_{index:00}_{role}";
            if (role == NpcRole.Stroller || role == NpcRole.Jogger)
            {
                NpcSmartNavigation.SanitizePedestrianRouteToSidewalks(route);
            }
            Vector3 startPos = route[0];
            if (route.Length > 1)
            {
                // Spread NPCs cleanly along their route so they never clump at spawn!
                float u = (index * 0.37f) % 1f;
                startPos = Vector3.Lerp(route[0], route[1], u);
            }
            // Prevent any standing/walking NPC or street vendor from ever spawning INSIDE a simit cart, vending machine, prop, or roadway!
            if (role != NpcRole.SeatedTeaGuest)
            {
                startPos = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(startPos, 1.55f);
                startPos = NudgeClearOfSolidProps(startPos);
            }
            hum.transform.position = startPos;
            hum.transform.rotation = Quaternion.Euler(0f, baseYaw, 0f);
            float heightScale = meshArch == CharacterArchetype.CasualFemale
                ? UnityEngine.Random.Range(0.91f, 0.98f)
                : UnityEngine.Random.Range(0.96f, 1.06f);
            hum.transform.localScale = Vector3.one * heightScale;

            // Replace any stray template colliders with one clean CapsuleCollider + kinematic Rigidbody
            // so players, cars, bikes, footballs & thrown props physically collide with ALL 68 living NPCs!
            Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);

            CapsuleCollider bodyCap = hum.gameObject.AddComponent<CapsuleCollider>();
            if (role == NpcRole.SeatedTeaGuest)
            {
                bodyCap.radius = 0.28f;
                bodyCap.height = 1.24f;
                bodyCap.center = new Vector3(0f, 0.48f, 0f);
            }
            else
            {
                bodyCap.radius = 0.29f;
                bodyCap.height = 1.76f;
                bodyCap.center = new Vector3(0f, 0.88f, 0f);
            }
            Rigidbody npcRb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
            int listIdx = _npcs.Count;
            hum.gameObject.AddComponent<LivingNpcColliderBridge>().Configure(listIdx);

            if (role == NpcRole.SeatedTeaGuest)
            {
                float groundY = hum.transform.position.y;
                // Root rests cleanly ON TOP of the 0.47m bistro/wooden tea chair seat cushion
                hum.transform.position = new Vector3(hum.transform.position.x, groundY + 0.47f, hum.transform.position.z);
                hum.SetSitting(true);
                hum.SetSeatContact(groundY, 1f);
            }
            else
            {
                hum.SetLocomotion(0f, true, 0f);
            }

            string npcTriggerId = $"living_npc_{index:00}";
            InteractableTrigger npcTrig = hum.gameObject.AddComponent<InteractableTrigger>();
            npcTrig.Configure(InteractableKind.TownCitizen, npcTriggerId, "ui.btn.chat", 2.85f);

            _npcs.Add(new LivingNpc
            {
                InteractableId = npcTriggerId,
                Root = hum.gameObject,
                Rb = npcRb,
                Humanoid = hum,
                Role = role,
                DisplayName = displayName,
                Mind = role == NpcRole.Stroller || role == NpcRole.Jogger ? new NpcDailyMind(hum.transform, npcRb, hum, displayName, Mathf.Min(speed, 1.5f), 2.08f, elder: false, greetOnly: role == NpcRole.Jogger) : null,
                Route = route,
                WaypointIdx = route.Length > 1 ? 1 : 0,
                Speed = speed,
                PauseTimer = UnityEngine.Random.Range(0.2f, 2.0f),
                CheerTimer = UnityEngine.Random.Range(2.5f, 7.5f),
                NextGreetingAllowed = Time.time + UnityEngine.Random.Range(3f, 10f),
                Lines = lines,
                BaseYaw = baseYaw,
                TalkTimer = role == NpcRole.SeatedTeaGuest
                    ? UnityEngine.Random.Range(5f, 12f)
                    : (role == NpcRole.Vendor ? UnityEngine.Random.Range(8f, 15f) : 0f),
                LookRetarget = UnityEngine.Random.Range(2f, 5f),
                LastProgressPos = startPos,
                IsFighter = (role == NpcRole.Stroller || role == NpcRole.Jogger || role == NpcRole.Spectator) &&
                            ((index * 37 + 11) % 100) < 46
            });
        }

        public void OnLivingNpcBumpedByPlayer(int idx, Vector3 playerPos, Vector3 playerVelocity)
        {
            if (idx < 0 || idx >= _npcs.Count) return;
            LivingNpc npc = _npcs[idx];
            if (npc == null || npc.Root == null || npc.Humanoid == null) return;
            if (npc.BumpCooldown > 0f || npc.KnockdownTimer > 0f || npc.IsAirborne || npc.Role == NpcRole.SeatedTeaGuest) return;
            npc.BumpCooldown = 2.5f;

            Vector3 away = npc.Root.transform.position - playerPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = playerVelocity;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : npc.Root.transform.right;

            npc.StumbleVel = away * 2.2f;
            npc.PauseTimer = Mathf.Max(npc.PauseTimer, 1.3f);
            npc.Humanoid.PlayStartled(0.65f, playerPos);

            NpcDialogueBrain.NoteHostility(npc.Root.transform);
            if (NpcDialogueBrain.TryPickAmbient(npc.Root.transform, NpcAmbientKind.BumpedByPlayer, LocalizationService.IsEnglish, out string line))
            {
                NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName, line, 2.4f, NpcBubbleMood.Alert, 2.08f);
            }
        }

        public bool OnLivingNpcHitByVehicle(int idx, Vector3 carPos, Vector3 carVelocity, float speedKmh)
        {
            if (idx < 0 || idx >= _npcs.Count) return false;
            LivingNpc npc = _npcs[idx];
            if (npc == null || npc.Root == null || npc.Humanoid == null) return false;
            if (npc.VehicleHitCooldown > 0f) return false;

            npc.VehicleHitCooldown = 0.75f;
            npc.HitCooldown = 1.0f;
            npc.FightTimer = 0f;
            npc.PendingPunchTimer = 0f;

            if (npc.Role == NpcRole.SeatedTeaGuest)
            {
                npc.Role = NpcRole.Stroller;
                npc.Humanoid.SetSitting(false, driving: false);
            }

            Vector3 impactDir = carVelocity;
            impactDir.y = 0f;
            Vector3 away = npc.Root.transform.position - carPos;
            away.y = 0f;
            if (impactDir.sqrMagnitude < 0.04f) impactDir = away;
            else if (away.sqrMagnitude > 0.01f) impactDir = impactDir.normalized * 0.72f + away.normalized * 0.28f;
            impactDir = impactDir.sqrMagnitude > 0.001f ? impactDir.normalized : Vector3.forward;

            float downDur = OurWorld.Vehicle.StruckPerson.Throw(npc.Root.transform, npc.Humanoid, carPos, carVelocity, speedKmh);
            if (downDur <= 0f) return false;
            npc.IsAirborne = false;
            npc.StumbleVel = Vector3.zero;
            npc.KnockdownTimer = downDur;
            npc.FleeTimer = 6.5f;
            npc.FleeDir = impactDir;

            bool en = LocalizationService.IsEnglish;
            NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName, en ? "Watch the road!!" : "Önüne baksana!!", 3.2f, NpcBubbleMood.Alert, 2.08f);
            NpcWorldAwareness.NotifyViolence(npc.Root.transform.position, carPos, null);

            if (speedKmh >= 8f)
            {
                NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                    NeighborhoodOffenseKind.HitPedestrianWithCar,
                    npc.Root.transform.position,
                    npc.DisplayName,
                    repPenalty: 18,
                    immediateFineTl: 75,
                    heatDelta: 1.75f);
            }
            return true;
        }

        public void OnLivingNpcHitByProp(int idx, Vector3 impactPos, Vector3 impactVelocity, string propLabel)
        {
            if (idx < 0 || idx >= _npcs.Count) return;
            LivingNpc npc = _npcs[idx];
            if (npc == null || npc.Root == null || npc.Humanoid == null || npc.HitCooldown > 0f) return;

            npc.HitCooldown = 0.55f;
            Vector3 pushDir = impactVelocity;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.01f) pushDir = npc.Root.transform.position - impactPos;
            pushDir.y = 0f;
            pushDir = pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : Vector3.forward;

            npc.StumbleVel = pushDir * 3.8f;
            npc.Humanoid.PlayHitReact();
            NpcDialogueBrain.NoteHostility(npc.Root.transform);
            if (NpcDialogueBrain.TryPickAmbient(npc.Root.transform, NpcAmbientKind.HitByProp, LocalizationService.IsEnglish, out string line))
            {
                NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName, line, 2.8f, NpcBubbleMood.Alert, 2.08f);
            }
            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                NeighborhoodOffenseKind.AssaultCitizen,
                npc.Root.transform.position,
                npc.DisplayName,
                repPenalty: 10,
                immediateFineTl: 0,
                heatDelta: 0.9f);
        }

        private void HandleWorldViolenceForLivingNpcs(Vector3 incidentPos, Vector3 attackerPos, TownPedestrian victim)
        {
            bool en = LocalizationService.IsEnglish;
            int reacted = 0;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.KnockdownTimer > 0f || n.IsAirborne) continue;
                if (n.FightTimer > 0f || n.FleeTimer > 0f) continue;
                Vector3 d = n.Root.transform.position - incidentPos;
                d.y = 0f;
                if (d.sqrMagnitude > 14.5f * 14.5f) continue;

                if (n.Role == NpcRole.Stroller || n.Role == NpcRole.Jogger)
                {
                    if (n.IsFighter && d.sqrMagnitude <= 10.5f * 10.5f && reacted < 1)
                    {
                        n.FightTimer = 7.5f;
                        n.PunchCooldown = 0.9f;
                        reacted++;
                        NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Hey! Stop fighting on our street!" : "Hey! Mahallede olay çıkarma, dur!", 2.8f, NpcBubbleMood.Alert, 2.08f);
                    }
                    else
                    {
                        Vector3 away = n.Root.transform.position - attackerPos;
                        away.y = 0f;
                        n.FleeDir = away.sqrMagnitude > 0.01f ? away.normalized : n.Root.transform.forward;
                        n.FleeTimer = UnityEngine.Random.Range(4.0f, 6.2f);
                        n.Humanoid?.PlayStartled(0.8f);
                        if (reacted < 2)
                        {
                            reacted++;
                            NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Whoa, a fight! Back up!" : "Ayy kavga var, kaçın!", 2.6f, NpcBubbleMood.Alert, 2.08f);
                        }
                    }
                }
                else
                {
                    n.Humanoid?.PlayStartled(0.7f, incidentPos);
                }
            }
        }

        private void HandleWorldHornForLivingNpcs(Vector3 carPos, Vector3 carFwd)
        {
            Vector3 rightOfCar = Vector3.Cross(Vector3.up, carFwd).normalized;
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.Role == NpcRole.SeatedTeaGuest || n.Role == NpcRole.Vendor) continue;
                if (n.KnockdownTimer > 0f || n.IsAirborne || n.FleeTimer > 0f || n.CarDodgeCooldown > 0f) continue;
                Vector3 toMe = n.Root.transform.position - carPos;
                toMe.y = 0f;
                if (toMe.sqrMagnitude > 13f * 13f) continue;

                float side = Vector3.Dot(toMe, rightOfCar) >= 0f ? 1f : -1f;
                n.SidestepDir = rightOfCar * side;
                n.SidestepPeakSpeed = 3.0f;
                n.SidestepDuration = 0.78f;
                n.SidestepTimer = 0.78f;
                n.CarDodgeCooldown = 1.4f;
                n.Humanoid?.PlayStartled(0.78f, carPos);
                if (toMe.sqrMagnitude < 9f * 9f && _globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 3.0f;
                    NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Alright, moving aside!" : "Tamam tamam, kenara çekiliyorum!", 2.4f, NpcBubbleMood.Alert, 2.08f);
                }
            }
        }

        private void HandleWorldAlarmForLivingNpcs(Vector3 alarmPos)
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.EventReactCooldown > 0f) continue;
                Vector3 d = alarmPos - n.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 20f * 20f) continue;
                n.EventReactCooldown = 10f;
                n.PauseTimer = Mathf.Max(n.PauseTimer, 2.2f);
                n.Humanoid?.SetLookAtPoint(true, alarmPos + Vector3.up * 1.0f);
                if (d.sqrMagnitude < 14f * 14f && _globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 4.0f;
                    NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Hear that car alarm?!" : "Araba alarmı çalıyor, ne oldu acaba?!", 2.8f, NpcBubbleMood.Alert, 2.08f);
                }
            }
        }

        private void HandleWorldPropImpactForLivingNpcs(Vector3 impactPos, Vector3 throwerPos, string propLabel)
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.EventReactCooldown > 0f) continue;
                Vector3 d = impactPos - n.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 11f * 11f) continue;
                n.EventReactCooldown = 8f;
                n.Humanoid?.PlayStartled(0.72f, impactPos);
                if (d.sqrMagnitude < 8.5f * 8.5f && _globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 3.2f;
                    NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Hey, careful! Don't break stuff!" : "Hop! Dikkat etsene, kıracaksın!", 2.6f, NpcBubbleMood.Alert, 2.08f);
                }
            }
        }

        private void HandleWorldRecklessDrivingForLivingNpcs(Vector3 carPos, Vector3 carFwd, float speedKmh)
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.EventReactCooldown > 0f) continue;
                Vector3 d = n.Root.transform.position - carPos;
                d.y = 0f;
                if (d.sqrMagnitude > 13.5f * 13.5f) continue;
                n.EventReactCooldown = 9f;
                n.Humanoid?.PlayStartled(0.70f, carPos);
                if (_globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 3.5f;
                    NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Slow down! Kids play around here!" : "Yavaş sür kardeşim, mahalle burası!", 2.8f, NpcBubbleMood.Alert, 2.08f);
                }
            }
        }

        private void HandleWorldGoodDeedForLivingNpcs(Vector3 deedPos, string deedTag)
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc n = _npcs[i];
                if (n == null || n.Root == null || !n.Root.activeInHierarchy || n.EventReactCooldown > 0f) continue;
                Vector3 d = deedPos - n.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 16f * 16f) continue;
                n.EventReactCooldown = 12f;
                if (n.Role != NpcRole.SeatedTeaGuest) n.Humanoid?.PlayWave();
                if (_globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 4.2f;
                    NpcSpeechBubbleManager.Say(n.Root.transform, n.DisplayName, en ? "Nice job Deniz, proud of you!" : "Bravo Deniz, mahallemizin gururusun!", 3.0f, NpcBubbleMood.Friendly, 2.08f);
                }
            }
        }

        public static void CalmAllAngryNpcs()
        {
            if (Instance == null) return;
            List<LivingNpc> list = Instance._npcs;
            for (int i = 0; i < list.Count; i++)
            {
                LivingNpc n = list[i];
                if (n == null) continue;
                n.FightTimer = 0f;
                n.PendingPunchTimer = 0f;
                n.FleeTimer = 0f;
                n.HitCount = 0;
            }
            List<LivingAnimal> animals = Instance._animals;
            for (int i = 0; i < animals.Count; i++)
            {
                LivingAnimal a = animals[i];
                if (a == null) continue;
                a.AggressiveTimer = 0f;
                a.AttackCooldown = 0f;
                a.FleeTimer = 0f;
                a.StumbleVel = Vector3.zero;
                a.HitCount = 0;
            }
        }

        /// <summary>
        /// Allows the player's melee punch to physically connect with any of the 68 Living NPCs!
        /// Timid neighbors scream & flee; tough/provoked neighbors square up, chase & punch back!
        /// </summary>
        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            LivingNpc best = null;
            float maxRange = radius + 0.55f;
            float maxRangeSq = maxRange * maxRange;
            float bestDistSq = maxRangeSq;

            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc npc = _npcs[i];
                if (npc == null || npc.Root == null || !npc.Root.activeInHierarchy || npc.Humanoid == null) continue;
                if (npc.HitCooldown > 0f || npc.KnockdownTimer > 0f) continue;

                Vector3 nPos = npc.Root.transform.position;
                if (Mathf.Abs(nPos.y - attackerPos.y) > 1.85f) continue;
                Vector3 d = (nPos + Vector3.up * 1.0f) - strikeCenter;
                float dSq = d.sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = npc;
                }
            }

            if (best == null)
            {
                return TryPunchLivingWildlife(strikeCenter, radius, attackerPos, punchDir, comboStep);
            }

            // Stand up cleanly if seated at tea garden
            if (best.Role == NpcRole.SeatedTeaGuest)
            {
                best.Role = NpcRole.Stroller;
                best.Humanoid.SetSitting(false, driving: false);
                Vector3 p = best.Root.transform.position;
                best.Root.transform.position = new Vector3(p.x, attackerPos.y, p.z);
            }

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f)
            {
                knockDir = best.Root.transform.position - attackerPos;
                knockDir.y = 0f;
            }
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            if (best.MaxHealth <= 0f)
            {
                best.MaxHealth = best.IsFighter ? 120f : 100f;
                best.Health = best.MaxHealth;
            }

            best.HitCount++;
            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            best.Health = Mathf.Max(0f, best.Health - dmg);
            bool knockedOut = best.Health <= 0f;
            bool knockdown = knockedOut || comboStep >= 2 || best.HitCount >= 3;
            bool en = LocalizationService.IsEnglish;

            if (knockedOut)
            {
                const float koDur = 20.0f;
                best.IsKnockedOut = true;
                best.HitCooldown = 1.2f;
                best.KnockdownTimer = koDur;
                best.FightTimer = 0f;
                best.PendingPunchTimer = 0f;
                best.FleeTimer = 0f;
                best.HitCount = 0;
                best.StumbleVel = knockDir * 7.6f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid.PlayKnockdown(koDur);

                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.65f,
                    en ? "💫 KNOCKED OUT!" : "💫 BAYILDI!",
                    new Color(1.0f, 0.86f, 0.22f),
                    scale: 1.18f,
                    duration: 1.45f);
                GameFeelAudio.SpawnBurst(best.Root.transform.position + Vector3.up * 1.25f, new Color(1.0f, 0.88f, 0.26f), count: 14, spread: 0.65f);
                GameFeelAudio.TriggerHitstop(0.068f, slowScale: 0.18f);

                NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName,
                    en ? "😵 Ugh... lights out..." : "😵 Off... gözlerim karardı...", 3.4f, NpcBubbleMood.Alert, 2.08f);
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"💫 {best.DisplayName} was knocked out!"
                    : $"💫 {best.DisplayName} bayıldı!");
            }
            else if (knockdown)
            {
                best.HitCooldown = 0.85f;
                best.KnockdownTimer = 2.4f;
                best.HitCount = 0;
                best.StumbleVel = knockDir * 6.5f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid.PlayKnockdown(2.4f);
            }
            else
            {
                best.HitCooldown = 0.24f;
                best.StumbleVel = knockDir * (comboStep == 0 ? 3.5f : 5.2f);
                best.Humanoid.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.55f,
                    $"-{Mathf.RoundToInt(dmg)}",
                    new Color(1.0f, 0.68f, 0.28f),
                    scale: 0.88f,
                    duration: 0.65f);
            }

            if (!knockedOut)
            {
                bool willFight = best.IsFighter || (best.Role != NpcRole.Vendor && best.HitCount >= 2 && UnityEngine.Random.value < 0.65f);
                if (willFight)
                {
                    best.IsFighter = true;
                    best.FightTimer = 11.0f;
                    best.PunchCooldown = knockdown ? 0.45f : 0.55f;
                    best.PendingPunchTimer = 0f;
                    best.FleeTimer = 0f;
                    if (!knockdown)
                    {
                        string[] fightTr = { "Bana mı vurdun?! Al sana!", "Kiminle uğraştığını göreceksin!", "Gel buraya bakalım!" };
                        string[] fightEn = { "You hit me?! Take that!", "You picked the wrong fight!", "Oh, you asked for it!" };
                        string line = en ? fightEn[UnityEngine.Random.Range(0, fightEn.Length)] : fightTr[UnityEngine.Random.Range(0, fightTr.Length)];
                        NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName, line, 3.0f, NpcBubbleMood.Alert, 2.08f);
                        PlayerModeController.Instance?.RaiseStatusMessage($"{best.DisplayName}: {line}");
                    }
                    else
                    {
                        string down = en ? "Ugh! You'll pay for that!" : "Ah! Bunun hesabını soracağım!";
                        NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName, down, 2.8f, NpcBubbleMood.Alert, 2.08f);
                    }
                }
                else
                {
                    best.FleeTimer = 6.5f;
                    best.FleeDir = knockDir;
                    best.FightTimer = 0f;
                    string[] fleeTr = { "İmdat! Yardım edin!", "Delirdin mi, bırak beni!", "Hey! Uzak dur benden!" };
                    string[] fleeEn = { "Help! Somebody stop them!", "Back off! Leave me alone!", "Whoa, stay away!" };
                    string line = en ? fleeEn[UnityEngine.Random.Range(0, fleeEn.Length)] : fleeTr[UnityEngine.Random.Range(0, fleeTr.Length)];
                    NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName, line, 3.0f, NpcBubbleMood.Alert, 2.08f);
                    PlayerModeController.Instance?.RaiseStatusMessage($"{best.DisplayName}: {line}");
                }
            }

            NpcWorldAwareness.NotifyViolence(best.Root.transform.position, attackerPos, null);
            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                NeighborhoodOffenseKind.AssaultCitizen,
                best.Root.transform.position,
                best.DisplayName,
                repPenalty: 10,
                immediateFineTl: 0,
                heatDelta: 1.0f);
            return true;
        }

        private bool TryPunchLivingWildlife(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            bool en = LocalizationService.IsEnglish;
            NeighborhoodConsequenceSystem cons = NeighborhoodConsequenceSystem.EnsureInstance();

            // 1. Rigged Street Dogs, Street Cats & Aydos Farm Goats!
            LivingAnimal bestAnimal = null;
            float maxAnimR = radius + 0.65f;
            float bestAnimDistSq = maxAnimR * maxAnimR;
            for (int i = 0; i < _animals.Count; i++)
            {
                LivingAnimal a = _animals[i];
                if (a == null || a.Root == null || !a.Root.gameObject.activeInHierarchy || a.HitCooldown > 0f) continue;
                Vector3 d = (a.Root.position + Vector3.up * 0.45f) - strikeCenter;
                if (Mathf.Abs(d.y) > 1.65f) continue;
                d.y = 0f;
                float dSq = d.sqrMagnitude;
                if (dSq < bestAnimDistSq)
                {
                    bestAnimDistSq = dSq;
                    bestAnimal = a;
                }
            }

            if (bestAnimal != null)
            {
                Vector3 knock = punchDir;
                knock.y = 0f;
                if (knock.sqrMagnitude < 0.01f) knock = bestAnimal.Root.position - attackerPos;
                knock.y = 0f;
                knock = knock.sqrMagnitude > 0.01f ? knock.normalized : Vector3.forward;

                bestAnimal.HitCooldown = 0.38f;
                bestAnimal.HitCount++;
                bestAnimal.HappyTimer = 0f;
                bestAnimal.FollowPlayerTimer = 0f;
                bestAnimal.Sitting = false;
                bestAnimal.StumbleVel = knock * (comboStep >= 2 ? 4.4f : 2.8f);

                if (bestAnimal.Kind == "dog")
                {
                    bestAnimal.AggressiveTimer = 14.0f;
                    bestAnimal.AttackCooldown = 0.42f;
                    bestAnimal.FleeTimer = 0f;
                    cons.PlayDogBark(0.80f);
                    string bark = en ? "WOOF!! GRRR!! 🐾" : "HAV!! HIRRR!! 🐾";
                    NpcSpeechBubbleManager.Say(bestAnimal.Root, bestAnimal.DisplayName, bark, 3.0f, NpcBubbleMood.Alert, 1.15f);
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? $"🐕 {bestAnimal.DisplayName} snapped and is attacking you! (-12 Reputation)"
                        : $"🐕 {bestAnimal.DisplayName} hırlayarak üzerine saldırıyor! (-12 Saygınlık)");

                    // Nearby street dogs within 12m hear the bark and rush to defend the pack!
                    for (int k = 0; k < _animals.Count; k++)
                    {
                        LivingAnimal buddy = _animals[k];
                        if (buddy == null || buddy == bestAnimal || buddy.Kind != "dog" || buddy.Root == null) continue;
                        if ((buddy.Root.position - bestAnimal.Root.position).sqrMagnitude <= 12f * 12f)
                        {
                            buddy.AggressiveTimer = Mathf.Max(buddy.AggressiveTimer, 11.0f);
                            buddy.FollowPlayerTimer = 0f;
                            buddy.HappyTimer = 0f;
                        }
                    }
                    cons.ReportOffense(NeighborhoodOffenseKind.HarmAnimal, bestAnimal.Root.position, bestAnimal.DisplayName, repPenalty: 12, immediateFineTl: 0, heatDelta: 1.25f);
                }
                else if (bestAnimal.Kind == "goat")
                {
                    bestAnimal.AggressiveTimer = 11.0f;
                    bestAnimal.AttackCooldown = 0.35f;
                    bestAnimal.LastRewardTime = Time.time + 35f; // Angry goat refuses to give cheese!
                    cons.PlayFarmAlarm(0.75f);
                    NpcSpeechBubbleManager.Say(bestAnimal.Root, bestAnimal.DisplayName, en ? "BAAA!! (Charging!) 🐐" : "MEEE!! (Tosluyor!) 🐐", 3.0f, NpcBubbleMood.Alert, 1.25f);
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? $"🐐 {bestAnimal.DisplayName} lowered its horns and charged at you! (-10 Reputation)"
                        : $"🐐 {bestAnimal.DisplayName} boynuzlarını eğip üzerine koşuyor! (-10 Saygınlık)");
                    WorldExpansionAndFarmBuilder.Instance?.ProvokeShepherdDog(attackerPos, defendingFarm: true);
                    cons.ReportOffense(NeighborhoodOffenseKind.HarmAnimal, bestAnimal.Root.position, bestAnimal.DisplayName, repPenalty: 10, immediateFineTl: 0, heatDelta: 1.1f);
                }
                else
                {
                    // Street Cat: hisses loudly, 58% scratches back for 8 HP, then bolts away!
                    cons.PlayCatHiss(0.70f);
                    bool scratch = UnityEngine.Random.value < 0.58f;
                    if (scratch)
                    {
                        bestAnimal.Root.rotation = Quaternion.LookRotation(-knock, Vector3.up);
                        NpcSpeechBubbleManager.Say(bestAnimal.Root, bestAnimal.DisplayName, en ? "HISSS!! 🐾 (Scratched!)" : "TISSS!! 🐾 (Tırmaladı!)", 2.8f, NpcBubbleMood.Alert, 0.95f);
                        PlayerNeedsController.Instance?.TakeDamage(8f, bestAnimal.Root.position, en ? $"{bestAnimal.DisplayName} the Cat" : $"{bestAnimal.DisplayName} Kedisi", heavyHit: false);
                    }
                    else
                    {
                        NpcSpeechBubbleManager.Say(bestAnimal.Root, bestAnimal.DisplayName, en ? "MREOW!! 🐾" : "MİYAAAV!! 🐾", 2.4f, NpcBubbleMood.Alert, 0.95f);
                        PlayerModeController.Instance?.RaiseStatusMessage(en
                            ? $"⚠️ {bestAnimal.DisplayName} hissed and fled in fear! (-10 Reputation)"
                            : $"⚠️ {bestAnimal.DisplayName} tıslayarak korku içinde kaçtı! (-10 Saygınlık)");
                    }
                    bestAnimal.FleeTimer = 5.5f;
                    bestAnimal.FleeDir = knock;
                    bestAnimal.AggressiveTimer = 0f;
                    cons.ReportOffense(NeighborhoodOffenseKind.HarmAnimal, bestAnimal.Root.position, bestAnimal.DisplayName, repPenalty: 10, immediateFineTl: 0, heatDelta: 1.0f);
                }
                return true;
            }

            // 2. Sultanbeyli Lake Swans (territorial wing-slap & hiss!)
            float swanR = radius + 0.85f;
            for (int i = 0; i < _swans.Count; i++)
            {
                LakeSwan s = _swans[i];
                if (s == null || s.Root == null) continue;
                Vector3 d = (s.Root.position + Vector3.up * 0.45f) - strikeCenter;
                if (Mathf.Abs(d.y) > 1.8f) continue;
                d.y = 0f;
                if (d.sqrMagnitude <= swanR * swanR)
                {
                    s.Skel?.PlayClip("WingSpread", 0.12f, 1.35f);
                    VisualEffectsManager.SpawnWaterSplash(s.Root.position, bigDive: true);
                    cons.PlayCatHiss(0.74f);
                    string sName = en ? "Lake Swan" : "Gölet Kuğusu";
                    NpcSpeechBubbleManager.Say(s.Root, sName, en ? "HISSS!! 🦢" : "TISSS!! 🦢", 2.8f, NpcBubbleMood.Alert, 1.15f);
                    PlayerNeedsController.Instance?.TakeDamage(12f, s.Root.position, sName, heavyHit: false);
                    cons.ReportOffense(NeighborhoodOffenseKind.HarmAnimal, s.Root.position, sName, repPenalty: 8, immediateFineTl: 0, heatDelta: 0.9f);
                    return true;
                }
            }

            // 3. Istanbul Pigeon Flocks (startles entire flock skyward with feather burst!)
            float pigR = radius + 0.85f;
            FlockPigeon hitPigeon = null;
            for (int i = 0; i < _pigeons.Count; i++)
            {
                FlockPigeon p = _pigeons[i];
                if (p == null || p.Root == null || p.Flying) continue;
                Vector3 d = (p.Root.position + Vector3.up * 0.25f) - strikeCenter;
                if (Mathf.Abs(d.y) > 1.65f) continue;
                d.y = 0f;
                if (d.sqrMagnitude <= pigR * pigR)
                {
                    hitPigeon = p;
                    break;
                }
            }
            if (hitPigeon != null)
            {
                Vector3 burstPos = hitPigeon.Root.position;
                GameFeelAudio.SpawnBurst(burstPos + Vector3.up * 0.35f, new Color(0.86f, 0.88f, 0.92f), count: 14, spread: 0.75f);
                for (int i = 0; i < _pigeons.Count; i++)
                {
                    FlockPigeon fp = _pigeons[i];
                    if (fp == null || fp.Root == null || fp.Flying) continue;
                    if ((fp.Root.position - burstPos).sqrMagnitude <= 8.5f * 8.5f)
                    {
                        fp.Flying = true;
                        fp.Walking = false;
                        fp.CurrentSpeed = 0f;
                        fp.FlyTimer = 0f;
                        fp.FlyDuration = UnityEngine.Random.Range(5.5f, 8.0f);
                        fp.TakeoffPos = fp.Root.position;
                        fp.OrbitAngle = Mathf.Atan2(fp.TakeoffPos.z - fp.HomePos.z, fp.TakeoffPos.x - fp.HomePos.x);
                        fp.LandingPos = fp.HomePos;
                        fp.Skel?.PlayClip("Fly", 0.10f, 1.75f);
                    }
                }
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? "🕊️ The pigeon flock scattered skyward in panic! (-5 Reputation)"
                    : "🕊️ Güvercin sürüsü panikle havalandı! (-5 Saygınlık)");
                cons.ReportOffense(NeighborhoodOffenseKind.HarmAnimal, burstPos, en ? "Pigeons" : "Güvercinler", repPenalty: 5, immediateFineTl: 0, heatDelta: 0.6f);
                return true;
            }

            return false;
        }

        // =====================================================================
        // 2. RIGGED WILDLIFE ECOSYSTEM (PIGEONS, CATS, DOGS, SWANS, GOATS!)
        // =====================================================================
        private void SpawnPigeonFlocks()
        {
            Transform root = new GameObject("Istanbul_Pigeon_Flocks").transform;
            root.SetParent(transform, false);

            // 5 flocks of 6 pigeons (30 total) spread across Saat Kulesi, Mosque, Park, Havadis & Kadife!
            Vector3[] centers =
            {
                new Vector3(  4.5f, 0.16f,  136.0f), // Fatih Bulvarı Saat Kulesi Meydanı
                new Vector3( 52.0f, 0.04f,  -18.5f), // Hz. Osman Camii Avlusu
                new Vector3(-18.0f, 0.04f,   68.5f), // Hamidiye Parkı & Çay Bahçesi
                new Vector3(-16.0f, 0.04f,  180.8f), // Havadis Sokağı Fırın önü
                new Vector3(-14.0f, 0.04f, -180.8f)  // Kadife Sokağı Kıraathane önü
            };

            for (int f = 0; f < centers.Length; f++)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = (i / 6f) * Mathf.PI * 2f + f;
                    Vector3 pos = centers[f] + new Vector3(Mathf.Cos(a) * UnityEngine.Random.Range(1.0f, 2.8f), 0f, Mathf.Sin(a) * UnityEngine.Random.Range(1.0f, 2.8f));
                    GameObject bird = OurWorldModelLibrary.InstantiateModel("OW_Pigeon", root, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), Vector3.one * UnityEngine.Random.Range(0.95f, 1.15f));
                    if (bird == null) continue;

                    SkeletalClipPlayer skel = bird.AddComponent<SkeletalClipPlayer>();
                    if (!skel.Initialize("OW_Pigeon", "Peck", i * 0.45f)) skel = null;

                    _pigeons.Add(new FlockPigeon
                    {
                        Root = bird.transform,
                        Skel = skel,
                        HomePos = centers[f],
                        TargetPos = pos,
                        OrbitAngle = a,
                        OrbitRadius = UnityEngine.Random.Range(4.0f, 7.5f),
                        OrbitHeight = UnityEngine.Random.Range(4.8f, 7.8f),
                        StateTimer = UnityEngine.Random.Range(1.0f, 3.8f)
                    });
                }
            }
        }

        private void SpawnRiggedStreetCats()
        {
            Transform root = new GameObject("Istanbul_Rigged_StreetCats").transform;
            root.SetParent(transform, false);

            (Vector3 pos, string name, Color coat)[] cats =
            {
                (new Vector3(  14.0f, 0.04f,  132.8f), "Sarman", new Color(0.90f, 0.56f, 0.22f)), // Fatih Bulvarı
                (new Vector3( -11.0f, 0.04f,    8.8f), "Tekir",  new Color(0.58f, 0.54f, 0.48f)), // Selman Sokağı
                (new Vector3(  45.5f, 0.04f,  -14.5f), "Pamuk",  new Color(0.95f, 0.93f, 0.89f)), // Hz. Osman Camii
                (new Vector3( -22.0f, 0.04f,   67.0f), "Kömür",  new Color(0.22f, 0.23f, 0.26f)), // Hamidiye Parkı
                (new Vector3( -18.0f, 0.04f,  -71.8f), "Tarçın", new Color(0.76f, 0.42f, 0.20f)), // Petrol Yolu Cd.
                (new Vector3(  16.0f, 0.04f, -151.2f), "Boncuk", new Color(0.86f, 0.72f, 0.52f)), // Zübeyde Hanım Cd.
                (new Vector3(-164.0f, 0.05f,    5.0f), "Martı",  new Color(0.74f, 0.76f, 0.80f)), // Sultanbeyli Göleti
                (new Vector3( 161.0f, 0.04f,    5.2f), "Fındık", new Color(0.84f, 0.52f, 0.26f)), // Aydos Çiftliği
                (new Vector3(-152.0f, 0.04f,  -19.0f), "Mırnav", new Color(0.66f, 0.62f, 0.58f)), // 53 Eyyubi Büfesi
                (new Vector3(  38.0f, 0.04f,  180.8f), "Lokum",  new Color(0.92f, 0.78f, 0.58f)), // Havadis Sokağı
                (new Vector3( -28.0f, 0.04f, -180.8f), "Zeytin", new Color(0.18f, 0.20f, 0.24f))  // Kadife Sokağı
            };

            for (int i = 0; i < cats.Length; i++)
            {
                var c = cats[i];
                GameObject cat = OurWorldModelLibrary.InstantiateModel("OW_StreetCat", root, c.pos, Quaternion.Euler(0f, i * 55f, 0f), Vector3.one * 1.12f);
                if (cat == null) continue;
                OurWorldModelLibrary.TintMaterialByKeyword(cat, "CatFurPrimary", c.coat);

                SkeletalClipPlayer skel = cat.AddComponent<SkeletalClipPlayer>();
                if (!skel.Initialize("OW_StreetCat", i % 2 == 0 ? "Sit" : "Idle", i * 0.7f)) skel = null;

                string id = $"living_cat_{i}";
                WorldPhysicsSolidifier.EnsureKinematicActorPhysics(cat, radius: 0.16f, height: 0.36f, centerY: 0.18f);
                InteractableTrigger trig = cat.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, id, "ui.btn.interact", 2.4f);
                trig.MovesAtRuntime = true;
                trig.SetCustomPrompt($"{c.name} Kedisini Sev (+12 Enerji)", $"Pet {c.name} the Cat (+12 Energy)");

                _animals.Add(new LivingAnimal
                {
                    Id = id,
                    Kind = "cat",
                    DisplayName = c.name,
                    Root = cat.transform,
                    Rb = cat.GetComponent<Rigidbody>(),
                    Skel = skel,
                    HeadBone = skel != null ? skel.FindBone("Head", "Neck3", "Neck") : null,
                    HomePos = c.pos,
                    TargetPos = c.pos,
                    WanderRadius = 3.5f,
                    WalkSpeed = 1.05f,
                    RefWalkSpeed = 1.00f,
                    StateTimer = UnityEngine.Random.Range(2f, 6f),
                    Sitting = i % 2 == 0,
                    LastRewardTime = -60f
                });
            }
        }

        private void SpawnRiggedStreetDogs()
        {
            Transform root = new GameObject("Istanbul_Rigged_StreetDogs").transform;
            root.SetParent(transform, false);

            (Vector3 pos, string name)[] dogs =
            {
                (new Vector3(  32.0f, 0.04f,   90.2f), "Paşa"),   // Atatürk Caddesi
                (new Vector3( -16.5f, 0.04f,  -22.8f), "Kral"),   // Spor Kompleksi
                (new Vector3( -18.0f, 0.04f, -119.5f), "Poyraz"), // Aziziye Cd. İlkokul
                (new Vector3(-166.0f, 0.05f,   13.0f), "Rüzgar"), // Sultanbeyli Göleti
                (new Vector3(-165.5f, 0.05f,  -12.0f), "Duman"),  // Sultanbeyli Göleti
                (new Vector3( -28.0f, 0.04f,   10.2f), "Çakıl"),  // Selman Sokağı
                (new Vector3( -30.0f, 0.04f,  180.6f), "Badem"),  // Havadis Sokağı
                (new Vector3(  18.0f, 0.04f, -191.4f), "Tarçın")  // Kadife Sokağı
            };

            for (int i = 0; i < dogs.Length; i++)
            {
                var d = dogs[i];
                GameObject dog = OurWorldModelLibrary.InstantiateModel("OW_StreetDog", root, d.pos, Quaternion.Euler(0f, i * 60f, 0f), Vector3.one * 0.28f);
                if (dog == null) continue;

                SkeletalClipPlayer skel = dog.AddComponent<SkeletalClipPlayer>();
                if (!skel.Initialize("OW_StreetDog", "Idle", i * 0.9f)) skel = null;

                string id = $"living_dog_{i}";
                // OW_StreetDog is scaled 0.28x, so divide collider dimensions by 0.28 so world capsule is ~0.26m radius x 0.72m tall
                WorldPhysicsSolidifier.EnsureKinematicActorPhysics(dog, radius: 0.92f, height: 2.55f, centerY: 1.28f);
                InteractableTrigger trig = dog.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, id, "ui.btn.interact", 2.6f);
                trig.MovesAtRuntime = true;
                trig.SetCustomPrompt($"{d.name} Köpeğini Sev (+15 Enerji · Dost Ol)", $"Pet {d.name} the Dog (+15 Energy · Befriend)");

                _animals.Add(new LivingAnimal
                {
                    Id = id,
                    Kind = "dog",
                    DisplayName = d.name,
                    Root = dog.transform,
                    Rb = dog.GetComponent<Rigidbody>(),
                    Skel = skel,
                    HeadBone = skel != null ? skel.FindBone("Head", "Neck3", "Neck") : null,
                    HomePos = d.pos,
                    TargetPos = d.pos,
                    WanderRadius = 5.5f,
                    WalkSpeed = 1.85f,
                    RefWalkSpeed = 1.75f,
                    StateTimer = UnityEngine.Random.Range(1.5f, 4.5f),
                    LastRewardTime = -60f
                });
            }
        }

        private void SpawnLakeSwans()
        {
            Transform root = new GameObject("SultanbeyliLake_Rigged_Swans").transform;
            root.SetParent(transform, false);

            Vector3 lakeCenter = new Vector3(-198.0f, 0.06f, 0.0f);
            for (int i = 0; i < 4; i++)
            {
                GameObject swan = OurWorldModelLibrary.InstantiateModel("OW_LakeSwan", root, lakeCenter, Quaternion.identity, Vector3.one * UnityEngine.Random.Range(1.05f, 1.20f));
                if (swan == null) continue;

                SkeletalClipPlayer skel = swan.AddComponent<SkeletalClipPlayer>();
                if (!skel.Initialize("OW_LakeSwan", "Swim", i * 1.1f)) skel = null;

                _swans.Add(new LakeSwan
                {
                    Root = swan.transform,
                    Skel = skel,
                    Center = lakeCenter + new Vector3((i - 1.5f) * 4.5f, 0f, (i % 2 == 0 ? 4.5f : -4.5f)),
                    RadiusX = 7.5f + i * 1.8f,
                    RadiusZ = 5.5f + i * 1.4f,
                    Speed = 0.24f + i * 0.04f,
                    Phase = i * 1.65f,
                    Angle = i * 1.65f,
                    SpeedScale = 1f
                });
            }
        }

        private void SpawnAydosFarmGoats()
        {
            Transform root = new GameObject("AydosFarm_Rigged_Goats").transform;
            root.SetParent(transform, false);

            Vector3 penCenter = new Vector3(215.5f, 0.04f, -37.5f);
            string[] goatNames = { "Akkız", "Kınalı", "Sakar", "Benekli", "Dağlı" };
            for (int i = 0; i < goatNames.Length; i++)
            {
                float a = (i / (float)goatNames.Length) * Mathf.PI * 2f;
                Vector3 pos = penCenter + new Vector3(Mathf.Cos(a) * 3.6f, 0f, Mathf.Sin(a) * 2.8f);
                GameObject goat = OurWorldModelLibrary.InstantiateModel("OW_FarmGoat", root, pos, Quaternion.Euler(0f, i * 72f, 0f), Vector3.one * 1.05f);
                if (goat == null) continue;

                SkeletalClipPlayer skel = goat.AddComponent<SkeletalClipPlayer>();
                if (!skel.Initialize("OW_FarmGoat", i % 2 == 0 ? "Eating" : "Idle", i * 0.8f)) skel = null;

                string id = $"living_goat_{i}";
                WorldPhysicsSolidifier.EnsureKinematicActorPhysics(goat, radius: 0.34f, height: 0.88f, centerY: 0.44f);
                InteractableTrigger trig = goat.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, id, "ui.btn.interact", 2.8f);
                trig.MovesAtRuntime = true;
                trig.SetCustomPrompt($"{goatNames[i]} Keçisini Sev & Peynir Al (+45 ₺)", $"Pet {goatNames[i]} the Goat & Collect Cheese (+45 ₺)");

                _animals.Add(new LivingAnimal
                {
                    Id = id,
                    Kind = "goat",
                    DisplayName = goatNames[i],
                    Root = goat.transform,
                    Rb = goat.GetComponent<Rigidbody>(),
                    Skel = skel,
                    HeadBone = skel != null ? skel.FindBone("Head", "Neck3", "Neck") : null,
                    HomePos = penCenter,
                    TargetPos = pos,
                    WanderRadius = 4.8f,
                    WalkSpeed = 1.45f,
                    RefWalkSpeed = 1.35f,
                    StateTimer = UnityEngine.Random.Range(2f, 5f),
                    LastRewardTime = -90f
                });
            }
        }

        // =====================================================================
        // 3. DISTANCE-LOD UPDATE LOOP (60 FPS ON iOS!)
        // =====================================================================
        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;
            bool playerMovingFast = PlayerModeController.Instance != null &&
                (PlayerModeController.Instance.CurrentMode == ControlMode.Driving ||
                 (PlayerModeController.Instance.FootController != null && PlayerModeController.Instance.FootController.CurrentSpeed > 3.2f));

            if (_globalBubbleCooldown > 0f) _globalBubbleCooldown -= dt;

            UpdateLivingNpcs(dt, playerPos);
            UpdatePigeonFlocks(dt, playerPos, playerMovingFast);
            UpdateLivingAnimals(dt, playerPos, playerMovingFast);
            UpdateLakeSwans(dt, playerPos);
        }

        private void LateUpdate()
        {
            for (int i = 0; i < _animals.Count; i++)
            {
                LivingAnimal a = _animals[i];
                if (a.HeadBone != null && a.Root != null && a.Root.gameObject.activeSelf && Mathf.Abs(a.CurHeadYaw) > 0.5f)
                {
                    a.HeadBone.Rotate(a.Root.up, a.CurHeadYaw, Space.World);
                }
            }
        }

        private void UpdateLivingNpcs(float dt, Vector3 playerPos)
        {
            int frame = Time.frameCount;
            float hour = DayNightCycle.Instance ? DayNightCycle.Instance.CurrentHour : 12f;
            float wet = NeighborhoodWeatherSystem.Instance ? NeighborhoodWeatherSystem.Instance.Wetness01 : 0f;
            float commute = StreetRules.Demand(Role.Commute, hour, wet);
            float walk = StreetRules.Demand(Role.Stroll, hour, wet);
            float activity = Mathf.Max(Mathf.Max(commute, walk), StreetRules.Demand(Role.Shop, hour, wet) * 0.75f);
            bool isLowMob = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == GraphicsTier.Low;
            float cullDist = isLowMob ? 56f : 78f;
            float cullDistSq = cullDist * cullDist;
            int maxActiveNpcs = isLowMob ? 12 : 24;
            int activeNpcCount = 0;

            for (int i = 0; i < _npcs.Count; i++)
            {
                LivingNpc npc = _npcs[i];
                if (npc.Root == null || npc.Humanoid == null) continue;

                Vector3 pos = npc.Root.transform.position;
                float distSq = (pos - playerPos).sqrMagnitude;

                // Tier 3 LOD + Hard Android Active Skinned Character Cap:
                if (distSq > cullDistSq || (activeNpcCount >= maxActiveNpcs && npc.Role != NpcRole.Vendor && distSq > 18f * 18f))
                {
                    if (npc.Root.activeSelf) npc.Root.SetActive(false);
                    continue;
                }
                // Schedule only background walkers off-screen or while entering the active ring;
                // never keep an inactive walker permanently stuck OffDuty when time advances.
                bool jog = npc.Role == NpcRole.Jogger;
                if (jog || npc.Role == NpcRole.Stroller)
                {
                    bool due = npc.Schedule.Due(i, distSq, Time.time, out _);
                    if (!npc.Root.activeSelf && (distSq > 32f * 32f || due))
                    {
                        float fraction = jog ? 0.35f + activity * 0.65f : 0.65f + activity * 0.35f;
                        npc.OffDuty = ((i * 37 + 13) % 100) >= fraction * 100f;
                    }
                    if (npc.OffDuty && !npc.Root.activeSelf) continue;
                    if (due)
                        npc.Pace = Mathf.Lerp(0.88f, 1.13f, commute);
                }
                if (!npc.Root.activeSelf) npc.Root.SetActive(true);
                activeNpcCount++;

                // Tier 2 LOD (24-58 m): update only 1/3 of frames (unless actively in combat/fleeing/dodging!)
                bool inCombat = npc.IsAirborne || npc.FightTimer > 0f || npc.FleeTimer > 0f || npc.KnockdownTimer > 0f || npc.StumbleVel.sqrMagnitude > 0.01f;
                bool farLod = !inCombat && npc.SidestepTimer <= 0f && distSq > 24f * 24f;
                if (farLod && ((frame + i) % 3 != 0)) continue;
                float stepDt = farLod ? dt * 3f : dt;

                if (npc.HitCooldown > 0f) npc.HitCooldown -= stepDt;
                if (npc.BumpCooldown > 0f) npc.BumpCooldown -= stepDt;
                if (npc.VehicleHitCooldown > 0f) npc.VehicleHitCooldown -= stepDt;
                if (npc.CarDodgeCooldown > 0f) npc.CarDodgeCooldown -= stepDt;
                if (npc.EventReactCooldown > 0f) npc.EventReactCooldown -= stepDt;

                // Ballistic air-launch after vehicle impact
                if (npc.IsAirborne)
                {
                    npc.AirVel.y -= 21f * stepDt;
                    Vector3 nextAir = pos + npc.AirVel * stepDt;
                    nextAir.x = Mathf.Clamp(nextAir.x, -245f, 245f);
                    nextAir.z = Mathf.Clamp(nextAir.z, -245f, 245f);
                    if (nextAir.y <= 0.04f)
                    {
                        nextAir.y = 0.04f;
                        if (npc.AirVel.y < -3.4f)
                        {
                            npc.AirVel.y = -npc.AirVel.y * 0.28f;
                            npc.AirVel.x *= 0.62f;
                            npc.AirVel.z *= 0.62f;
                        }
                        else
                        {
                            npc.IsAirborne = false;
                            npc.StumbleVel = new Vector3(npc.AirVel.x * 0.5f, 0f, npc.AirVel.z * 0.5f);
                            npc.AirVel = Vector3.zero;
                        }
                    }
                    npc.Root.transform.position = nextAir;
                    if (npc.KnockdownTimer > 0f) npc.KnockdownTimer -= stepDt;
                    npc.Humanoid.SetLocomotion(0f, grounded: false, verticalVelocity: npc.AirVel.y);
                    continue;
                }

                // Combat state machine (stumble -> knockdown -> flee / chase & punch back!)
                if (inCombat)
                {
                    if (npc.RainShieldActive)
                    {
                        npc.RainShieldActive = false;
                        npc.Humanoid.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                    }
                    if (npc.StumbleVel.sqrMagnitude > 0.01f)
                    {
                        Vector3 dRef = npc.StumbleVel.normalized;
                        NpcSmartNavigation.MoveActorSafely(npc.Root.transform, npc.Rb, npc.StumbleVel * stepDt, ref dRef, false, bodyRadius: 0.29f, urgent: true);
                        pos = npc.Root.transform.position;
                        npc.StumbleVel = Vector3.MoveTowards(npc.StumbleVel, Vector3.zero, 10.5f * stepDt);
                    }

                    if (npc.KnockdownTimer > 0f)
                    {
                        npc.KnockdownTimer -= stepDt;
                        npc.Humanoid.SetLocomotion(0f, true, 0f);
                        if (npc.KnockdownTimer <= 0f && npc.IsKnockedOut)
                        {
                            npc.IsKnockedOut = false;
                            npc.Health = npc.MaxHealth > 0f ? npc.MaxHealth : 100f;
                            npc.FightTimer = 0f;
                            npc.PendingPunchTimer = 0f;
                            NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName,
                                LocalizationService.IsEnglish ? "😵 Ugh... my head hurts..." : "😵 Ah başım... yeni ayıldım...",
                                2.8f, NpcBubbleMood.Alert, 2.08f);
                        }
                        continue;
                    }

                    if (npc.FleeTimer > 0f)
                    {
                        npc.FleeTimer -= stepDt;
                        Vector3 fDir = npc.FleeDir.sqrMagnitude > 0.01f ? npc.FleeDir : npc.Root.transform.forward;
                        bool moved = NpcSmartNavigation.MoveActorSafely(npc.Root.transform, npc.Rb, fDir * (4.4f * stepDt), ref fDir, true, bodyRadius: 0.29f, urgent: true);
                        npc.FleeDir = fDir;
                        if (moved)
                        {
                            npc.Root.transform.rotation = Quaternion.Slerp(npc.Root.transform.rotation, Quaternion.LookRotation(fDir, Vector3.up), 1f - Mathf.Exp(-10f * stepDt));
                            npc.Humanoid.SetLocomotion(NpcPathPlanner.ShownSpeed(npc.Root.transform, 4.4f, stepDt), true, 0f, fDir, sampleGround: false);
                        }
                        else
                        {
                            NpcPathPlanner.ResetMotion(npc.Root.transform);
                            npc.Humanoid.SetLocomotion(0f, true, 0f);
                        }
                        continue;
                    }

                    if (npc.FightTimer > 0f)
                    {
                        npc.FightTimer -= stepDt;
                        if (npc.PunchCooldown > 0f) npc.PunchCooldown -= stepDt;

                        PlayerModeController mode = PlayerModeController.Instance;
                        bool playerKo = PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut;
                        Vector3 toPlayer = playerPos - pos;
                        toPlayer.y = 0f;
                        float pDist = toPlayer.magnitude;

                        if (mode == null || playerKo || mode.IsDriving || mode.IsModalLocked || pDist > 19f || Mathf.Abs(playerPos.y - pos.y) > 2.4f)
                        {
                            npc.FightTimer = 0f;
                            npc.PendingPunchTimer = 0f;
                        }
                        else
                        {
                            if (toPlayer.sqrMagnitude > 0.01f)
                            {
                                Quaternion faceRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                                npc.Root.transform.rotation = Quaternion.Slerp(npc.Root.transform.rotation, faceRot, 1f - Mathf.Exp(-11f * stepDt));
                            }

                            if (npc.PendingPunchTimer > 0f)
                            {
                                npc.PendingPunchTimer -= stepDt;
                                if (npc.PendingPunchTimer <= 0f && pDist <= 2.30f && mode.CurrentMode == ControlMode.OnFoot)
                                {
                                    float dmg = npc.PendingPunchHeavy ? UnityEngine.Random.Range(18f, 22f) : UnityEngine.Random.Range(12f, 16f);
                                    PlayerNeedsController.Instance?.TakeDamage(dmg, pos, npc.DisplayName, npc.PendingPunchHeavy);
                                }
                            }

                            if (pDist > 1.70f)
                            {
                                Vector3 chaseDir = NpcSmartNavigation.ComputeSmartSteering(npc.Root.transform, toPlayer / pDist, probeDistance: 1.6f, bodyRadius: 0.29f, avoidPlayer: false, avoidNeighbors: false);
                                Vector3 moveRef = chaseDir;
                                bool moved = NpcSmartNavigation.MoveActorSafely(npc.Root.transform, npc.Rb, chaseDir * (3.65f * stepDt), ref moveRef, false, bodyRadius: 0.29f, urgent: true);
                                if (!moved) NpcPathPlanner.ResetMotion(npc.Root.transform);
                                npc.Humanoid.SetLocomotion(moved ? NpcPathPlanner.ShownSpeed(npc.Root.transform, 3.65f, stepDt) : 0f, true, 0f, chaseDir, sampleGround: false);
                            }
                            else
                            {
                                npc.Humanoid.SetLocomotion(0f, true, 0f);
                                if (npc.PunchCooldown <= 0f && npc.PendingPunchTimer <= 0f)
                                {
                                    int combo = npc.PunchCombo % 3;
                                    npc.PunchCombo++;
                                    bool heavy = combo == 2;
                                    npc.PunchCooldown = heavy ? UnityEngine.Random.Range(1.30f, 1.65f) : UnityEngine.Random.Range(0.95f, 1.28f);
                                    npc.PendingPunchTimer = heavy ? 0.19f : 0.15f;
                                    npc.PendingPunchHeavy = heavy;
                                    npc.Humanoid.PlayCombatMove(combo);
                                    if (UnityEngine.Random.value < 0.50f)
                                    {
                                        bool en = LocalizationService.IsEnglish;
                                        string shout = en ? "Take that!" : "Al sana!";
                                        NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName, shout, 2.2f, NpcBubbleMood.Alert, 2.08f);
                                    }
                                }
                            }
                            npc.Humanoid.SetLookAtPoint(true, playerPos + Vector3.up * 1.55f);
                            continue;
                        }
                    }
                }

                if (npc.Mind != null && (inCombat || npc.SidestepTimer > 0f)) npc.Mind.Cancel();

                // Active sidestep dodge away from approaching car/bike/horn
                if (npc.SidestepTimer > 0f)
                {
                    npc.SidestepTimer = Mathf.Max(0f, npc.SidestepTimer - stepDt);
                    float u = 1f - Mathf.Clamp01(npc.SidestepTimer / Mathf.Max(0.1f, npc.SidestepDuration));
                    float stepSpd = npc.SidestepPeakSpeed * Mathf.Sin(u * Mathf.PI);
                    Vector3 sDir = npc.SidestepDir.sqrMagnitude > 0.001f ? npc.SidestepDir : npc.Root.transform.right;
                    bool moved = false;
                    if (stepSpd > 0.02f)
                    {
                        Vector3 dRef = sDir;
                        moved = NpcSmartNavigation.MoveActorSafely(npc.Root.transform, npc.Rb, sDir * (stepSpd * stepDt), ref dRef, false, bodyRadius: 0.29f, urgent: true);
                    }
                    if (!moved) NpcPathPlanner.ResetMotion(npc.Root.transform);
                    npc.Humanoid.SetLocomotion(moved ? NpcPathPlanner.ShownSpeed(npc.Root.transform, stepSpd, stepDt) : 0f, true, 0f, sDir, sampleGround: false);
                    continue;
                }

                bool isRaining = NeighborhoodWeatherSystem.Instance != null &&
                                 NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;

                if (npc.Role == NpcRole.Stroller || npc.Role == NpcRole.Jogger)
                {
                    if (npc.Mind != null && npc.Mind.Seated && npc.Mind.Tick(stepDt, playerPos, distSq, isRaining)) continue;
                    if (npc.Route != null && npc.Route.Length >= 2)
                    {
                        bool onRoadway = NpcSmartNavigation.IsOnVehicleRoadway(pos, out Vector3 roadToCurbDir, out _);
                        if (onRoadway && npc.PauseTimer > 0f) npc.PauseTimer = 0f;

                        // Real-time vehicle/traffic/bicycle threat avoidance (checks player car, bike & AI traffic!)
                        bool yieldingToVeh = false;
                        if (!farLod)
                        {
                            ApproachingVehicleInfo threat = NpcSmartNavigation.DetectApproachingVehicle(pos, npc.Root.transform.forward);
                            if (threat.Detected)
                            {
                                yieldingToVeh = true;
                                Vector3 toVeh = threat.VehiclePos - pos;
                                toVeh.y = 0f;
                                if (toVeh.sqrMagnitude > 0.04f)
                                {
                                    npc.Root.transform.rotation = Quaternion.Slerp(npc.Root.transform.rotation, Quaternion.LookRotation(toVeh.normalized, Vector3.up), 1f - Mathf.Exp(-10f * stepDt));
                                }
                                npc.Humanoid.SetLookAtPoint(true, threat.VehiclePos + Vector3.up * 1.2f);
                                if ((threat.SpeedKmh > 2.2f || onRoadway) && (Mathf.Abs(threat.LateralOffset) < 2.65f || onRoadway) && npc.CarDodgeCooldown <= 0f)
                                {
                                    float side = Mathf.Abs(threat.LateralOffset) > 0.12f ? (threat.LateralOffset >= 0f ? 1f : -1f) : 1f;
                                    npc.SidestepDir = onRoadway ? roadToCurbDir : (threat.VehicleRight * side);
                                    npc.SidestepDuration = (threat.Urgent || onRoadway) ? 0.92f : 0.78f;
                                    npc.SidestepPeakSpeed = (threat.Urgent || onRoadway) ? 3.75f : 2.15f;
                                    npc.SidestepTimer = npc.SidestepDuration;
                                    npc.CarDodgeCooldown = onRoadway ? 0.65f : 1.5f;
                                    if (threat.Urgent) npc.Humanoid.PlayStartled(0.8f, threat.VehiclePos);
                                }
                            }
                        }

                        if (npc.Mind != null)
                        {
                            if (yieldingToVeh || onRoadway || npc.PauseTimer > 3f) npc.Mind.Cancel();
                            else if (npc.Mind.Tick(stepDt, playerPos, distSq, isRaining)) continue;
                        }

                        if (yieldingToVeh && !onRoadway)
                        {
                            npc.Humanoid.SetLocomotion(0f, true, 0f);
                        }
                        else if (npc.PauseTimer > 0f && !isRaining && !onRoadway)
                        {
                            npc.PauseTimer -= stepDt;
                            npc.Humanoid.SetLocomotion(0f, true, 0f);
                            if (npc.Role == NpcRole.Stroller)
                            {
                                UpdateStandingLookAtPlayer(npc, distSq, playerPos);
                            }
                        }
                        else
                        {
                            if (npc.LookingAtPlayer && distSq > 6f * 6f)
                            {
                                npc.Humanoid.SetLookAtPoint(false, Vector3.zero);
                                npc.LookingAtPlayer = false;
                            }
                            Vector3 target = npc.Route[npc.WaypointIdx];
                            Vector3 delta = target - pos;
                            delta.y = 0f;
                            float d = delta.magnitude;
                            float moveSpd = isRaining ? Mathf.Max(npc.Speed * 1.55f, 2.55f) : npc.Speed * npc.Pace;
                            float arriveDist = Mathf.Max(0.55f, moveSpd * stepDt * 1.15f);
                            if (d < arriveDist)
                            {
                                npc.WaypointIdx = (npc.WaypointIdx + 1) % npc.Route.Length;
                                npc.PauseTimer = isRaining ? 0f : (npc.Role == NpcRole.Jogger ? 0.08f : UnityEngine.Random.Range(0.25f, 1.05f));
                            }
                            else
                            {
                                Vector3 baseDir = delta / d;
                                NpcWay way = NpcPathPlanner.Steer(npc.Root.transform, target, out Vector3 dir);
                                if (way != NpcWay.Go)
                                {
                                    if (way == NpcWay.Blocked)
                                    {
                                        npc.WaypointIdx = (npc.WaypointIdx + 1) % npc.Route.Length;
                                        npc.PauseTimer = 0.6f;
                                    }
                                    NpcPathPlanner.ResetMotion(npc.Root.transform);
                                    npc.Humanoid.SetLocomotion(0f, true, 0f);
                                    continue;
                                }

                                // Polite separation from sibling LivingNPCs with right-hand pass bias so strollers pass smoothly
                                if (!farLod)
                                {
                                    Vector3 rightStep = Vector3.Cross(Vector3.up, dir);
                                    Vector3 sibSep = Vector3.zero;
                                    for (int j = 0; j < _npcs.Count; j++)
                                    {
                                        if (j == i) continue;
                                        LivingNpc other = _npcs[j];
                                        if (other == null || other.Root == null || !other.Root.activeInHierarchy) continue;
                                        Vector3 away = pos - other.Root.transform.position;
                                        if (Mathf.Abs(away.y) > 1.8f) continue;
                                        away.y = 0f;
                                        float oSq = away.sqrMagnitude;
                                        if (oSq > 0.001f && oSq < 1.25f * 1.25f)
                                        {
                                            float oDist = Mathf.Sqrt(oSq);
                                            sibSep += ((away / oDist) + rightStep * 0.40f) * (Mathf.InverseLerp(1.25f, 0.48f, oDist) * 0.90f);
                                        }
                                    }
                                    if (sibSep.sqrMagnitude > 0.0001f)
                                    {
                                        float backDot = Vector3.Dot(sibSep, dir);
                                        if (backDot < -0.50f)
                                        {
                                            float excess = -0.50f - backDot;
                                            sibSep += dir * excess;
                                            float sideSign = Vector3.Dot(sibSep, rightStep) >= -0.05f ? 1f : -1f;
                                            sibSep += rightStep * (sideSign * excess * 0.85f);
                                        }
                                        dir += sibSep;
                                    }
                                    dir.y = 0f;
                                    if (dir.sqrMagnitude > 0.001f) dir.Normalize();
                                    else dir = baseDir;
                                }

                                Vector3 moveRef = dir;
                                bool moved = NpcSmartNavigation.MoveActorSafely(npc.Root.transform, npc.Rb, dir * (moveSpd * stepDt), ref moveRef, false, bodyRadius: 0.29f);
                                if (moved)
                                {
                                    Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
                                    npc.Root.transform.rotation = Quaternion.Slerp(npc.Root.transform.rotation, rot, 1f - Mathf.Exp(-7.5f * stepDt));
                                    NpcPathPlanner.SettleOnGround(npc.Root.transform, stepDt);
                                    npc.Humanoid.SetLocomotion(NpcPathPlanner.ShownSpeed(npc.Root.transform, moveSpd, stepDt), true, 0f, dir, sampleGround: false);
                                }
                                else
                                {
                                    NpcPathPlanner.ResetMotion(npc.Root.transform);
                                    npc.Humanoid.SetLocomotion(0f, true, 0f);
                                }

                                // Raise hand to shield head during Istanbul summer rain
                                if (isRaining && !farLod)
                                {
                                    Vector3 headBase = npc.Humanoid.HeadTransform != null
                                        ? npc.Humanoid.HeadTransform.position
                                        : npc.Root.transform.position + Vector3.up * 1.56f;
                                    Vector3 shieldHand = headBase + Vector3.up * 0.20f + npc.Root.transform.forward * 0.14f;
                                    npc.Humanoid.SetDualHandAction(true, Vector3.zero, shieldHand, 0f, 0.80f, 10f, 8f, 0.01f);
                                    npc.RainShieldActive = true;
                                }
                                else if (npc.RainShieldActive)
                                {
                                    npc.RainShieldActive = false;
                                    npc.Humanoid.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                                }
                            }
                        }
                    }
                }
                else if (npc.Role == NpcRole.Spectator || npc.Role == NpcRole.Vendor)
                {
                    npc.Humanoid.SetLocomotion(0f, true, 0f);
                    UpdateStandingLookAtPlayer(npc, distSq, playerPos);
                    npc.CheerTimer -= stepDt;
                    if (npc.CheerTimer <= 0f)
                    {
                        npc.CheerTimer = UnityEngine.Random.Range(4.0f, 9.5f);
                        if (!farLod)
                        {
                            if (npc.Role == NpcRole.Spectator && UnityEngine.Random.value < 0.45f)
                                npc.Humanoid.PlaySportAnim(SportAnimKind.VictoryJump, 0.65f);
                            else
                                npc.Humanoid.PlayWave();
                        }
                    }
                    if (npc.Role == NpcRole.Vendor)
                    {
                        npc.TalkTimer -= stepDt;
                        if (npc.TalkTimer <= 0f)
                        {
                            npc.TalkTimer = UnityEngine.Random.Range(8f, 15f);
                            if (!farLod) npc.Humanoid.SetTalking(true, 2.5f);
                        }
                    }
                }
                else if (npc.Role == NpcRole.SeatedTeaGuest)
                {
                    bool hasPartner = npc.Partner != null && npc.Partner.Root != null &&
                                      npc.Partner.Humanoid != null && npc.Partner.Root.activeInHierarchy;

                    npc.LookRetarget -= stepDt;
                    if (npc.LookRetarget <= 0f)
                    {
                        npc.LookRetarget = UnityEngine.Random.Range(3f, 6f);
                        if (distSq <= 6f * 6f && UnityEngine.Random.value < 0.35f)
                        {
                            npc.LookingAtPlayer = true;
                        }
                        else
                        {
                            npc.LookingAtPlayer = false;
                            if (hasPartner)
                            {
                                Vector3 partnerHead = npc.Partner.Humanoid.HeadTransform != null
                                    ? npc.Partner.Humanoid.HeadTransform.position
                                    : npc.Partner.Root.transform.position + Vector3.up * 1.15f;
                                npc.Humanoid.SetLookAtPoint(true, partnerHead);
                            }
                            else
                            {
                                npc.Humanoid.SetLookAtPoint(false, Vector3.zero);
                            }
                        }
                    }

                    if (npc.LookingAtPlayer)
                    {
                        if (distSq <= 6f * 6f)
                        {
                            npc.Humanoid.SetLookAtPoint(true, playerPos + Vector3.up * 1.55f);
                        }
                        else
                        {
                            npc.LookingAtPlayer = false;
                            npc.Humanoid.SetLookAtPoint(false, Vector3.zero);
                        }
                    }

                    npc.TalkTimer -= stepDt;
                    if (npc.TalkTimer <= 0f)
                    {
                        npc.TalkTimer = UnityEngine.Random.Range(5f, 12f);
                        if (hasPartner && !farLod)
                        {
                            npc.Humanoid.SetTalking(true, UnityEngine.Random.Range(2.2f, 4f));
                            Vector3 speakerHead = npc.Humanoid.HeadTransform != null
                                ? npc.Humanoid.HeadTransform.position
                                : pos + Vector3.up * 1.15f;
                            Vector3 partnerHead = npc.Partner.Humanoid.HeadTransform != null
                                ? npc.Partner.Humanoid.HeadTransform.position
                                : npc.Partner.Root.transform.position + Vector3.up * 1.15f;
                            npc.Partner.Humanoid.SetLookAtPoint(true, speakerHead);
                            npc.Partner.LookingAtPlayer = false;
                            npc.Humanoid.SetLookAtPoint(true, partnerHead);
                            npc.LookingAtPlayer = false;
                        }
                    }
                }

                // Friendly reactive neighborhood greetings when player walks close!
                if (distSq < 9.5f * 9.5f && _globalBubbleCooldown <= 0f && Time.time >= npc.NextGreetingAllowed)
                {
                    if (TryChooseReactiveLine(npc, out string line, out NpcBubbleMood lineMood))
                    {
                        npc.NextGreetingAllowed = Time.time + UnityEngine.Random.Range(18f, 30f);
                        _globalBubbleCooldown = 5.2f;
                        NpcSpeechBubbleManager.Say(npc.Root.transform, npc.DisplayName, line, 3.6f, lineMood, 2.08f);
                        if (npc.Role != NpcRole.SeatedTeaGuest && lineMood != NpcBubbleMood.Alert) npc.Humanoid.PlayWave();
                    }
                    else
                    {
                        // Another NPC right next to this one is mid-sentence — don't talk over them.
                        npc.NextGreetingAllowed = Time.time + UnityEngine.Random.Range(2.5f, 4.5f);
                    }
                }
            }
        }

        private static void UpdateStandingLookAtPlayer(LivingNpc npc, float distSq, Vector3 playerPos)
        {
            if (distSq <= 4f * 4f)
            {
                npc.Humanoid.SetLookAtPoint(true, playerPos + Vector3.up * 1.55f);
                npc.LookingAtPlayer = true;
            }
            else if (npc.LookingAtPlayer && distSq > 6f * 6f)
            {
                npc.Humanoid.SetLookAtPoint(false, Vector3.zero);
                npc.LookingAtPlayer = false;
            }
        }

        private static NpcSpeakerRole DialogueRoleOf(LivingNpc npc)
        {
            switch (npc.Role)
            {
                case NpcRole.Jogger: return NpcSpeakerRole.Jogger;
                case NpcRole.Spectator: return NpcSpeakerRole.Spectator;
                case NpcRole.Vendor: return NpcSpeakerRole.Vendor;
                case NpcRole.SeatedTeaGuest: return NpcSpeakerRole.TeaGuest;
                default: return NpcDialogueBrain.RoleFromLabel(npc.DisplayName);
            }
        }

        private static bool TryChooseReactiveLine(LivingNpc npc, out string line, out NpcBubbleMood mood)
        {
            bool isEn = LocalizationService.IsEnglish;
            Transform tr = npc.Root.transform;

            // Occasional shout-out about Deniz's sports trophies (TR only, never repeated by the same NPC).
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (!isEn && save != null && UnityEngine.Random.value < 0.12f &&
                (npc.Role == NpcRole.Spectator || npc.Role == NpcRole.Jogger || UnityEngine.Random.value < 0.4f))
            {
                string trophy = null;
                if (save.footballWins > 0 && UnityEngine.Random.value < 0.5f)
                    trophy = $"Halı sahada {save.footballWins} galibiyet almışsın, helal olsun!";
                else if (save.swimWins > 0 && UnityEngine.Random.value < 0.5f)
                    trophy = "Havuzda 50 metreyi fırtına gibi yüzmüşsün!";
                else if (save.tennisWins > 0)
                    trophy = $"Tenis kortunda {save.bestTennisServeKmh} km/s servis konuşuluyor!";
                if (trophy != null && !NpcDialogueBrain.WasRecentlySaidBy(tr, trophy))
                {
                    line = trophy;
                    mood = NpcBubbleMood.Friendly;
                    return true;
                }
            }

            // Context-aware, memory-aware pick: time, weather, player state, role, place, acquaintance + personal lines.
            return NpcDialogueBrain.TryPickGreeting(tr, DialogueRoleOf(npc), isEn,
                npc.Lines, null, 0, out line, out mood);
        }

        private void UpdatePigeonFlocks(float dt, Vector3 playerPos, bool playerFast)
        {
            float maxR = Application.platform == RuntimePlatform.Android ? 42f : 55f;
            float maxRSq = maxR * maxR;
            float scareDistSq = playerFast ? (6.8f * 6.8f) : (3.9f * 3.9f);
            for (int i = 0; i < _pigeons.Count; i++)
            {
                FlockPigeon p = _pigeons[i];
                if (p.Root == null) continue;
                Vector3 pos = p.Root.position;
                float distSq = (pos - playerPos).sqrMagnitude;
                if (distSq > maxRSq)
                {
                    if (p.Root.gameObject.activeSelf) p.Root.gameObject.SetActive(false);
                    continue;
                }
                if (!p.Root.gameObject.activeSelf) p.Root.gameObject.SetActive(true);

                if (!p.Flying && distSq < scareDistSq)
                {
                    // Startled flock takeoff into a smooth climb -> circling arc -> flared landing!
                    p.Flying = true;
                    p.Walking = false;
                    p.CurrentSpeed = 0f;
                    p.FlyTimer = 0f;
                    p.FlyDuration = UnityEngine.Random.Range(4.8f, 7.2f);
                    p.TakeoffPos = pos;
                    p.OrbitAngle = Mathf.Atan2(pos.z - p.HomePos.z, pos.x - p.HomePos.x);

                    // Choose a clean landing spot near HomePos (away from player if player is close)
                    Vector2 landRnd = UnityEngine.Random.insideUnitCircle * 2.4f;
                    Vector3 landSpot = p.HomePos + new Vector3(landRnd.x, 0f, landRnd.y);
                    Vector3 awayPlayer = landSpot - playerPos;
                    awayPlayer.y = 0f;
                    if (awayPlayer.sqrMagnitude < 4f && awayPlayer.sqrMagnitude > 0.01f)
                    {
                        landSpot = p.HomePos + awayPlayer.normalized * 2.5f;
                    }
                    landSpot.y = p.HomePos.y;
                    p.LandingPos = landSpot;
                    p.Skel?.PlayClip("Fly", 0.12f, 1.55f);
                }

                if (p.Flying)
                {
                    p.FlyTimer += dt;
                    float u = Mathf.Clamp01(p.FlyTimer / Mathf.Max(0.5f, p.FlyDuration));
                    float takeoffBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f));
                    float landBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.78f) / 0.22f));

                    p.OrbitAngle += dt * Mathf.Lerp(1.55f, 0.85f, landBlend);
                    float heightEnv = Mathf.SmoothStep(0f, 1f, Mathf.Sin(u * Mathf.PI));
                    float r = Mathf.Lerp(2.0f, p.OrbitRadius, takeoffBlend);
                    Vector3 orbitPos = p.HomePos + new Vector3(Mathf.Cos(p.OrbitAngle) * r, 0f, Mathf.Sin(p.OrbitAngle) * r);
                    Vector3 horiz = Vector3.Lerp(Vector3.Lerp(p.TakeoffPos, orbitPos, takeoffBlend), p.LandingPos, landBlend);
                    Vector3 target = new Vector3(horiz.x, p.HomePos.y + heightEnv * p.OrbitHeight, horiz.z);

                    Vector3 nextPos = Vector3.Lerp(pos, target, 1f - Mathf.Exp(-7.5f * dt));
                    Vector3 vel = (nextPos - pos) / dt;
                    p.Root.position = nextPos;

                    Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
                    if (vel.sqrMagnitude > 0.04f && flatVel.sqrMagnitude > 0.01f)
                    {
                        Quaternion flightRot = Quaternion.LookRotation(vel.normalized, Vector3.up);
                        Quaternion flatRot = Quaternion.LookRotation(flatVel.normalized, Vector3.up);
                        // Gentle nose-up braking flare right before touchdown, leveling cleanly to 0°!
                        float flarePitch = -11f * Mathf.Sin(landBlend * Mathf.PI);
                        Quaternion flareRot = flatRot * Quaternion.Euler(flarePitch, 0f, 0f);
                        Quaternion desiredRot = Quaternion.Slerp(flightRot, flareRot, landBlend);

                        float targetBank = 16f * takeoffBlend * (1f - landBlend);
                        p.BankRoll = Mathf.Lerp(p.BankRoll, targetBank, 1f - Mathf.Exp(-6f * dt));
                        desiredRot *= Quaternion.Euler(0f, 0f, p.BankRoll);
                        p.Root.rotation = Quaternion.Slerp(p.Root.rotation, desiredRot, 1f - Mathf.Exp(-8.5f * dt));
                    }

                    float flyClipSpd = u < 0.22f ? 1.55f : (u > 0.78f ? 1.45f : 1.18f);
                    p.Skel?.PlayClip("Fly", 0.14f, flyClipSpd);

                    if (u >= 1f)
                    {
                        p.Flying = false;
                        p.BankRoll = 0f;
                        p.CurrentSpeed = 0f;
                        p.Root.position = new Vector3(nextPos.x, p.HomePos.y, nextPos.z);
                        p.StateTimer = UnityEngine.Random.Range(1.5f, 4.0f);
                        p.Skel?.PlayClip("Peck", 0.24f, 1.0f);
                    }
                    continue;
                }

                // Keep grounded pigeon upright (smoothly clears any residual flight pitch/roll)
                Vector3 levelFwd = p.Root.forward;
                levelFwd.y = 0f;
                if (levelFwd.sqrMagnitude > 0.001f)
                {
                    Quaternion upright = Quaternion.LookRotation(levelFwd.normalized, Vector3.up);
                    p.Root.rotation = Quaternion.Slerp(p.Root.rotation, upright, 1f - Mathf.Exp(-10f * dt));
                }

                p.StateTimer -= dt;
                if (p.Walking)
                {
                    Vector3 delta = p.TargetPos - pos;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist < 0.18f || p.StateTimer <= 0f)
                    {
                        p.Walking = false;
                        p.CurrentSpeed = 0f;
                        p.StateTimer = UnityEngine.Random.Range(1.8f, 4.6f);
                        p.Skel?.PlayClip("Peck", 0.24f, 1.0f);
                    }
                    else
                    {
                        Vector3 dir = delta / dist;
                        Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                        p.Root.rotation = Quaternion.Slerp(p.Root.rotation, targetRot, 1f - Mathf.Exp(-8.5f * dt));

                        float alignDot = Vector3.Dot(p.Root.forward, dir);
                        float alignGate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.92f, alignDot));
                        float arriveGate = Mathf.Clamp01(dist / 0.35f);
                        float targetSpd = 0.65f * alignGate * arriveGate;
                        p.CurrentSpeed = Mathf.Lerp(p.CurrentSpeed, targetSpd, 1f - Mathf.Exp(-10f * dt));

                        if (p.CurrentSpeed > 0.02f)
                        {
                            Vector3 moveFwd = p.Root.forward;
                            moveFwd.y = 0f;
                            if (moveFwd.sqrMagnitude > 0.001f) moveFwd.Normalize();
                            p.Root.position = pos + moveFwd * (p.CurrentSpeed * dt);
                            p.Skel?.PlayClip("Walk", 0.20f, Mathf.Clamp(p.CurrentSpeed / 0.58f, 0.6f, 1.6f));
                        }
                        else
                        {
                            p.Skel?.PlayClip("Peck", 0.22f, 1.0f);
                        }
                    }
                }
                else
                {
                    p.CurrentSpeed = Mathf.Lerp(p.CurrentSpeed, 0f, 1f - Mathf.Exp(-10f * dt));
                    if (p.StateTimer <= 0f)
                    {
                        Vector2 rnd = UnityEngine.Random.insideUnitCircle * 2.8f;
                        Vector3 candidate = p.HomePos + new Vector3(rnd.x, 0f, rnd.y);
                        Vector3 toCand = candidate - pos;
                        toCand.y = 0f;
                        float candDist = toCand.magnitude;
                        // Single one-shot obstacle check on target selection (not per frame!)
                        if (candDist > 0.25f && !IsPathBlockedByObstacle(p.Root, pos, toCand / candDist, Mathf.Min(candDist, 2.5f), 0.14f))
                        {
                            p.TargetPos = candidate;
                            p.Walking = true;
                            p.StateTimer = UnityEngine.Random.Range(1.4f, 3.2f);
                        }
                        else
                        {
                            p.StateTimer = UnityEngine.Random.Range(0.8f, 2.0f);
                        }
                    }
                }
            }
        }

        private void UpdateLivingAnimals(float dt, Vector3 playerPos, bool playerFast)
        {
            float maxR = Application.platform == RuntimePlatform.Android ? 48f : 64f;
            float maxRSq = maxR * maxR;
            for (int i = 0; i < _animals.Count; i++)
            {
                LivingAnimal a = _animals[i];
                if (a.Root == null) continue;
                Vector3 pos = a.Root.position;
                Vector3 toPlayer = playerPos - pos;
                toPlayer.y = 0f;
                float distSq = toPlayer.sqrMagnitude;
                if (distSq > maxRSq && a.FollowPlayerTimer <= 0f)
                {
                    a.CurHeadYaw = 0f;
                    if (a.Root.gameObject.activeSelf) a.Root.gameObject.SetActive(false);
                    continue;
                }
                if (!a.Root.gameObject.activeSelf) a.Root.gameObject.SetActive(true);

                if (a.ReactCooldown > 0f) a.ReactCooldown = Mathf.Max(0f, a.ReactCooldown - dt);
                if (a.HitCooldown > 0f) a.HitCooldown = Mathf.Max(0f, a.HitCooldown - dt);
                if (a.AttackCooldown > 0f) a.AttackCooldown = Mathf.Max(0f, a.AttackCooldown - dt);

                if (a.StumbleVel.sqrMagnitude > 0.01f)
                {
                    Vector3 step = a.StumbleVel * dt;
                    if (!IsPathBlockedByObstacle(a.Root, pos, a.StumbleVel.normalized, step.magnitude + 0.35f, 0.20f))
                    {
                        pos += step;
                        a.Root.position = pos;
                    }
                    a.StumbleVel = Vector3.MoveTowards(a.StumbleVel, Vector3.zero, 11f * dt);
                }

                // Panicked fleeing animal (e.g., hit street cat)
                if (a.FleeTimer > 0f)
                {
                    a.FleeTimer -= dt;
                    Vector3 fDir = a.FleeDir.sqrMagnitude > 0.01f ? a.FleeDir : a.Root.forward;
                    if (IsPathBlockedByObstacle(a.Root, pos, fDir, 0.72f, 0.20f))
                    {
                        fDir = Quaternion.Euler(0f, 80f, 0f) * fDir;
                        a.FleeDir = fDir;
                    }
                    float fleeSpd = a.WalkSpeed * 2.4f;
                    pos += fDir * (fleeSpd * dt);
                    pos.y = a.HomePos.y;
                    a.Root.position = pos;
                    a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(fDir, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                    a.Skel?.PlayClip("Walk", 0.16f, 1.75f);
                    continue;
                }

                // Angry attacking Dog or Headbutting Goat chasing & biting/ramming the player!
                if (a.AggressiveTimer > 0f)
                {
                    a.AggressiveTimer -= dt;
                    PlayerModeController mode = PlayerModeController.Instance;
                    bool playerSafe = mode == null || mode.IsModalLocked || mode.CurrentMode != ControlMode.OnFoot ||
                                      (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut);
                    float d = Mathf.Sqrt(distSq);
                    if (playerSafe || d > 22f)
                    {
                        a.AggressiveTimer = 0f;
                    }
                    else
                    {
                        if (d > 0.05f)
                        {
                            Vector3 dir = toPlayer / d;
                            a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-13f * dt));
                            float attackReach = a.Kind == "goat" ? 1.45f : 1.25f;
                            if (d > attackReach)
                            {
                                float chaseSpd = a.Kind == "dog" ? 4.9f : 3.85f;
                                if (!IsPathBlockedByObstacle(a.Root, pos, dir, 0.65f, 0.22f))
                                {
                                    Vector3 next = pos + dir * (chaseSpd * dt);
                                    next.y = a.HomePos.y;
                                    a.Root.position = next;
                                }
                                a.Skel?.PlayClip(a.Kind == "dog" ? "Gallop" : "Walk", 0.14f, 1.55f);
                            }
                            else if (a.AttackCooldown <= 0f)
                            {
                                bool isGoat = a.Kind == "goat";
                                a.AttackCooldown = isGoat ? 1.65f : 1.30f;
                                bool enAtk = LocalizationService.IsEnglish;
                                if (isGoat)
                                {
                                    NeighborhoodConsequenceSystem.EnsureInstance().PlayFarmAlarm(0.80f);
                                    NpcSpeechBubbleManager.Say(a.Root, a.DisplayName, enAtk ? "HEADBUTT!! 🐐" : "TOSLADI!! 🐐", 2.0f, NpcBubbleMood.Alert, 1.25f);
                                    PlayerNeedsController.Instance?.TakeDamage(16f, a.Root.position, enAtk ? $"{a.DisplayName} the Goat" : $"{a.DisplayName} Keçisi", heavyHit: true);
                                }
                                else
                                {
                                    NeighborhoodConsequenceSystem.EnsureInstance().PlayDogBark(0.82f);
                                    NpcSpeechBubbleManager.Say(a.Root, a.DisplayName, enAtk ? "CHOMP!! WOOF!!" : "HAV!! ISIRDI!!", 2.0f, NpcBubbleMood.Alert, 1.15f);
                                    float biteDmg = a.HitCount >= 2 ? 18f : 15f;
                                    PlayerNeedsController.Instance?.TakeDamage(biteDmg, a.Root.position, enAtk ? $"{a.DisplayName} the Dog" : $"{a.DisplayName} Köpeği", heavyHit: a.HitCount >= 2);
                                }
                            }
                        }
                        continue;
                    }
                }

                // Smooth living head look-at when player is within 6.5 m
                float desiredHeadYaw = 0f;
                if (a.HeadBone != null && !a.Retreating && distSq > 0.16f && distSq < 42.25f)
                {
                    Vector3 localP = a.Root.InverseTransformDirection(toPlayer.normalized);
                    float yaw = Mathf.Atan2(localP.x, localP.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(yaw) < 95f)
                    {
                        desiredHeadYaw = Mathf.Clamp(yaw, -48f, 48f) * 0.6f;
                    }
                }
                a.CurHeadYaw = Mathf.Lerp(a.CurHeadYaw, desiredHeadYaw, 1f - Mathf.Exp(-6f * dt));

                if (a.HappyTimer > 0f)
                {
                    a.HappyTimer -= dt;
                    a.CurrentSpeed = Mathf.Lerp(a.CurrentSpeed, 0f, 1f - Mathf.Exp(-10f * dt));
                    if (distSq > 0.05f)
                    {
                        a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(toPlayer.normalized, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                    }
                    a.Skel?.PlayClip("Happy", 0.20f, 1.15f);
                    continue;
                }

                // Friendly petted Street Dog trots happily alongside Deniz for 25 seconds!
                if (a.FollowPlayerTimer > 0f && a.Kind == "dog")
                {
                    a.FollowPlayerTimer -= dt;
                    float d = Mathf.Sqrt(distSq);
                    if (!a.FollowMoving && d > 2.7f && d < 28f) a.FollowMoving = true;
                    else if (a.FollowMoving && (d < 2.0f || d >= 28f)) a.FollowMoving = false;

                    if (!a.IsGalloping && d > 6.0f) a.IsGalloping = true;
                    else if (a.IsGalloping && d < 4.5f) a.IsGalloping = false;

                    float desiredSpd = 0f;
                    if (a.FollowMoving && d > 0.05f)
                    {
                        Vector3 dir = toPlayer / d;
                        a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * dt));
                        float alignDot = Vector3.Dot(a.Root.forward, dir);
                        float alignGate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.90f, alignDot));
                        float arriveGate = Mathf.Clamp01((d - 1.9f) / 1.1f);
                        float maxFollowSpd = a.IsGalloping ? 4.4f : 2.3f;
                        desiredSpd = maxFollowSpd * alignGate * arriveGate;
                    }
                    else if (d > 0.05f)
                    {
                        a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(toPlayer / d, Vector3.up), 1f - Mathf.Exp(-5.5f * dt));
                    }

                    a.CurrentSpeed = Mathf.Lerp(a.CurrentSpeed, desiredSpd, 1f - Mathf.Exp(-7.5f * dt));
                    if (a.CurrentSpeed > 0.02f)
                    {
                        Vector3 fDir = a.Root.forward;
                        bool moved = NpcSmartNavigation.MoveActorSafely(
                            a.Root,
                            a.Rb,
                            fDir * (a.CurrentSpeed * dt),
                            ref fDir,
                            false,
                            bodyRadius: 0.24f,
                            lowHeight: 0.34f,
                            highHeight: 0.34f);
                        if (!moved) a.CurrentSpeed = 0f;
                    }

                    if (a.CurrentSpeed > 0.14f)
                    {
                        bool useGallop = a.IsGalloping && a.CurrentSpeed > 2.6f;
                        float clipRef = useGallop ? 3.8f : a.RefWalkSpeed;
                        float clipSpd = Mathf.Clamp(a.CurrentSpeed / Mathf.Max(0.5f, clipRef), 0.6f, 1.6f);
                        a.Skel?.PlayClip(useGallop ? "Gallop" : "Walk", 0.24f, clipSpd);
                    }
                    else
                    {
                        a.Skel?.PlayClip("Idle", 0.28f, 1.0f);
                    }
                    continue;
                }

                // Curious food-scent approach: if player carries food in Backpack and walks calmly, street dogs & cats notice!
                bool hasBackpackFood = PlayerBackpackInventory.Instance != null && PlayerBackpackInventory.Instance.TotalItemCount > 0;
                if (!playerFast && !a.Walking && hasBackpackFood && a.ReactCooldown <= 0f &&
                    (a.Kind == "dog" || a.Kind == "cat") && distSq > 2.0f * 2.0f && distSq < 6.0f * 6.0f)
                {
                    float d = Mathf.Sqrt(distSq);
                    Vector3 sniffSpot = playerPos - (toPlayer / d) * 1.45f;
                    Vector3 fromHome = sniffSpot - a.HomePos;
                    fromHome.y = 0f;
                    if (fromHome.sqrMagnitude <= (a.WanderRadius + 3.0f) * (a.WanderRadius + 3.0f))
                    {
                        sniffSpot.y = a.HomePos.y;
                        a.TargetPos = sniffSpot;
                        a.Walking = true;
                        a.Sitting = false;
                        a.Retreating = false;
                        a.StateTimer = 3.2f;
                        a.ReactCooldown = 14f;
                        if (a.Kind == "cat" && UnityEngine.Random.value < 0.45f)
                        {
                            GameFeelAudio.PlayCatMeow();
                        }
                    }
                }

                // Approaching player reactions for rigged cats & goats (cautious retreat from fast player, curious approach for goats)
                if (playerFast && distSq < 4.0f * 4.0f && distSq > 0.04f && a.ReactCooldown <= 0f && (a.Kind == "cat" || a.Kind == "goat"))
                {
                    Vector3 away = -toPlayer / Mathf.Sqrt(distSq);
                    Vector3 retreatTarget = pos + away * 2.5f;
                    Vector3 fromHome = retreatTarget - a.HomePos;
                    fromHome.y = 0f;
                    if (fromHome.sqrMagnitude > a.WanderRadius * a.WanderRadius)
                    {
                        retreatTarget = a.HomePos + fromHome.normalized * a.WanderRadius;
                    }
                    retreatTarget.y = a.HomePos.y;
                    a.TargetPos = retreatTarget;
                    a.Walking = true;
                    a.Sitting = false;
                    a.Retreating = true;
                    a.StateTimer = 1.6f;
                    a.ReactCooldown = 3.5f;
                }
                else if (!playerFast && !a.Walking && a.Kind == "goat" && a.ReactCooldown <= 0f &&
                         distSq > 2.3f * 2.3f && distSq < 5.0f * 5.0f)
                {
                    float d = Mathf.Sqrt(distSq);
                    Vector3 approach = playerPos - (toPlayer / d) * 1.9f;
                    Vector3 fromHome = approach - a.HomePos;
                    fromHome.y = 0f;
                    if (fromHome.sqrMagnitude > a.WanderRadius * a.WanderRadius)
                    {
                        approach = a.HomePos + fromHome.normalized * a.WanderRadius;
                    }
                    approach.y = a.HomePos.y;
                    if ((approach - pos).sqrMagnitude > 0.64f)
                    {
                        a.TargetPos = approach;
                        a.Walking = true;
                        a.Retreating = false;
                        a.StateTimer = 2.8f;
                        a.ReactCooldown = 12f;
                    }
                }

                a.StateTimer -= dt;
                if (a.Walking)
                {
                    Vector3 delta = a.TargetPos - pos;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist < 0.35f || a.StateTimer <= 0f)
                    {
                        a.Walking = false;
                        a.Retreating = false;
                        a.StateTimer = UnityEngine.Random.Range(2.4f, 6.5f);
                        if (a.Kind == "cat" && UnityEngine.Random.value < 0.55f)
                        {
                            a.Sitting = true;
                            a.Skel?.PlayClip("Sit", 0.32f, 1.0f);
                        }
                        else if (a.Kind == "goat" && UnityEngine.Random.value < 0.6f)
                        {
                            a.Skel?.PlayClip("Eating", 0.30f, 1.0f);
                        }
                        else
                        {
                            a.Sitting = false;
                            a.Skel?.PlayClip("Idle", 0.30f, 1.0f);
                        }
                    }
                    else
                    {
                        Vector3 dir = delta / dist;
                        // Animal-to-animal separation so dogs, cats & goats never clip inside each other!
                        Vector3 steerDir = dir;
                        for (int j = 0; j < _animals.Count; j++)
                        {
                            if (j == i) continue;
                            LivingAnimal other = _animals[j];
                            if (other == null || other.Root == null) continue;
                            Vector3 awayA = pos - other.Root.position;
                            awayA.y = 0f;
                            float aSq = awayA.sqrMagnitude;
                            if (aSq > 0.001f && aSq < 0.95f * 0.95f)
                            {
                                float aDist = Mathf.Sqrt(aSq);
                                steerDir += (awayA / aDist) * Mathf.InverseLerp(0.95f, 0.35f, aDist);
                            }
                        }
                        steerDir.y = 0f;
                        if (steerDir.sqrMagnitude > 0.001f) steerDir.Normalize();
                        else steerDir = dir;

                        float turnRate = a.Retreating ? 9.5f : 6.5f;
                        a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(steerDir, Vector3.up), 1f - Mathf.Exp(-turnRate * dt));

                        float alignDot = Vector3.Dot(a.Root.forward, steerDir);
                        float alignGate = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.90f, alignDot));
                        float arriveGate = Mathf.Clamp01((dist - 0.16f) / 0.65f);
                        float maxSpd = a.WalkSpeed * (a.Retreating ? 1.38f : 1f);
                        float desiredSpd = maxSpd * alignGate * arriveGate;
                        a.CurrentSpeed = Mathf.Lerp(a.CurrentSpeed, desiredSpd, 1f - Mathf.Exp(-7.5f * dt));

                        if (a.CurrentSpeed > 0.02f)
                        {
                            Vector3 stepDir = a.Root.forward;
                            float rad = a.Kind == "goat" ? 0.30f : (a.Kind == "dog" ? 0.24f : 0.16f);
                            bool moved = NpcSmartNavigation.MoveActorSafely(
                                a.Root,
                                a.Rb,
                                stepDir * (a.CurrentSpeed * dt),
                                ref stepDir,
                                false,
                                bodyRadius: rad,
                                lowHeight: rad + 0.12f,
                                highHeight: rad + 0.12f);

                            if (!moved)
                            {
                                a.Walking = false;
                                a.Retreating = false;
                                a.CurrentSpeed = 0f;
                                a.StateTimer = UnityEngine.Random.Range(1.2f, 2.4f);
                                a.Skel?.PlayClip("Idle", 0.26f, 1.0f);
                                continue;
                            }

                            if (a.Kind == "goat")
                            {
                                Vector3 nextPos = a.Root.position;
                                Vector3 offsetHome = nextPos - a.HomePos;
                                offsetHome.y = 0f;
                                if (offsetHome.sqrMagnitude > a.WanderRadius * a.WanderRadius)
                                {
                                    nextPos = a.HomePos + offsetHome.normalized * a.WanderRadius;
                                    nextPos.y = a.HomePos.y;
                                    a.Root.position = nextPos;
                                }
                            }
                        }

                        if (a.CurrentSpeed > 0.12f)
                        {
                            float clipSpd = Mathf.Clamp(a.CurrentSpeed / Mathf.Max(0.4f, a.RefWalkSpeed), 0.6f, 1.6f);
                            a.Skel?.PlayClip("Walk", 0.24f, clipSpd);
                        }
                        else if (alignDot < 0.85f)
                        {
                            a.Skel?.PlayClip("Walk", 0.24f, 0.6f);
                        }
                        else
                        {
                            a.Skel?.PlayClip("Idle", 0.26f, 1.0f);
                        }
                    }
                }
                else
                {
                    a.CurrentSpeed = Mathf.Lerp(a.CurrentSpeed, 0f, 1f - Mathf.Exp(-9f * dt));
                    if (!a.Sitting && !playerFast && a.Kind == "cat" && distSq < 12.25f && distSq > 0.09f)
                    {
                        a.Root.rotation = Quaternion.Slerp(a.Root.rotation, Quaternion.LookRotation(toPlayer.normalized, Vector3.up), 1f - Mathf.Exp(-2.2f * dt));
                    }
                    if (a.StateTimer <= 0f)
                    {
                        a.Walking = true;
                        a.Sitting = false;
                        a.Retreating = false;
                        a.StateTimer = UnityEngine.Random.Range(2.2f, 5.0f);
                        Vector2 rnd = UnityEngine.Random.insideUnitCircle * a.WanderRadius;
                        a.TargetPos = a.HomePos + new Vector3(rnd.x, 0f, rnd.y);
                    }
                }
            }
        }

        private void UpdateLakeSwans(float dt, Vector3 playerPos)
        {
            float maxR = Application.platform == RuntimePlatform.Android ? 82f : 135f;
            float dxL = playerPos.x - (-192f);
            float dzL = playerPos.z;
            bool showSwans = (dxL * dxL + dzL * dzL) <= maxR * maxR;
            float t = Time.time;
            for (int i = 0; i < _swans.Count; i++)
            {
                LakeSwan s = _swans[i];
                if (s.Root == null) continue;
                if (s.Root.gameObject.activeSelf != showSwans)
                {
                    s.Root.gameObject.SetActive(showSwans);
                }
                if (!showSwans) continue;

                bool spread = Mathf.Repeat(t * 0.14f + s.Phase, 1f) < 0.18f;
                s.SpeedScale = Mathf.Lerp(s.SpeedScale, spread ? 0.52f : 1.0f, 1f - Mathf.Exp(-3.5f * dt));
                s.Angle += dt * s.Speed * s.SpeedScale;

                float bob = Mathf.Sin(s.Angle * 2.6f) * 0.018f;
                Vector3 pos = s.Center + new Vector3(Mathf.Cos(s.Angle) * s.RadiusX, bob, Mathf.Sin(s.Angle) * s.RadiusZ);

                pos = LakeScenery.ClearPier(pos);

                if (!s.Initialized)
                {
                    s.Initialized = true;
                    s.Root.position = pos;
                    Vector3 initTan = new Vector3(-Mathf.Sin(s.Angle) * s.RadiusX, 0f, Mathf.Cos(s.Angle) * s.RadiusZ);
                    if (initTan.sqrMagnitude > 0.0001f)
                    {
                        s.Root.rotation = Quaternion.LookRotation(initTan.normalized, Vector3.up);
                    }
                }
                else
                {
                    Vector3 prevPos = s.Root.position;
                    s.Root.position = pos;
                    Vector3 vel = pos - prevPos;
                    vel.y = 0f;
                    float spd = vel.magnitude / dt;
                    if (spd > 0.02f)
                    {
                        float buoyPitch = Mathf.Cos(s.Angle * 2.6f) * 2.2f;
                        float buoyRoll = Mathf.Sin(s.Angle * 1.9f) * 2.8f + 2.5f;
                        Quaternion targetRot = Quaternion.LookRotation(vel.normalized, Vector3.up) *
                                               Quaternion.Euler(buoyPitch, 0f, buoyRoll);
                        s.Root.rotation = Quaternion.Slerp(s.Root.rotation, targetRot, 1f - Mathf.Exp(-5.5f * dt));
                    }

                    float swimClipSpd = Mathf.Clamp(spd / 2.2f, 0.7f, 1.35f);
                    s.Skel?.PlayClip(spread ? "WingSpread" : "Swim", 0.35f, spread ? 1.0f : swimClipSpd);
                }
            }
        }

        private static bool IsPathBlockedByObstacle(Transform selfRoot, Vector3 origin, Vector3 dir, float distance, float radius)
        {
            float castY = radius >= 0.20f ? 0.62f : (radius + 0.14f);
            float castRadius = radius >= 0.20f ? 0.28f : radius;
            Vector3 castOrigin = origin + Vector3.up * castY;
            int hits = Physics.SphereCastNonAlloc(castOrigin, castRadius, dir, AnimalObstacleHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit h = AnimalObstacleHits[i];
                if (h.collider == null) continue;
                if (h.collider.transform.IsChildOf(selfRoot)) continue;
                if (h.normal.y > 0.65f) continue; // Ignore ground/ramps
                if (h.collider.GetComponentInParent<PlayerFootController>() != null) continue;
                return true;
            }
            return false;
        }

        private void HandleLivingAnimalInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;

            // Interactive Smart Conversation for ALL runtime LivingNeighborhoodPopulator NPCs!
            if (trig.InteractableId.StartsWith("living_npc_", StringComparison.Ordinal))
            {
                Vector3 playerPos = PlayerModeController.Instance != null
                    ? PlayerModeController.Instance.ActiveWorldPosition
                    : Vector3.zero;
                for (int i = 0; i < _npcs.Count; i++)
                {
                    LivingNpc npc = _npcs[i];
                    if (!string.Equals(npc.InteractableId, trig.InteractableId, StringComparison.Ordinal)) continue;
                    if (npc.IsKnockedOut && npc.KnockdownTimer > 0f)
                    {
                        bool isEnKo = LocalizationService.IsEnglish;
                        PlayerModeController.Instance?.RaiseStatusMessage(isEnKo
                            ? $"😵 {npc.DisplayName} is knocked out right now..."
                            : $"😵 {npc.DisplayName} şu an baygın yatıyor...");
                        return;
                    }
                    npc.Mind?.Interrupt();
                    npc.PauseTimer = Mathf.Max(npc.PauseTimer, 4.5f);
                    string roleTr = npc.Role == NpcRole.Jogger ? "Mahalle Koşucusu"
                        : npc.Role == NpcRole.Spectator ? "Spor İzleyicisi"
                        : npc.Role == NpcRole.Vendor ? "Mahalle Esnafı"
                        : npc.Role == NpcRole.SeatedTeaGuest ? "Çay Bahçesi Misafiri"
                        : "Çınarlı Sakini";
                    string roleEn = npc.Role == NpcRole.Jogger ? "Neighborhood Jogger"
                        : npc.Role == NpcRole.Spectator ? "Sports Fan"
                        : npc.Role == NpcRole.Vendor ? "Street Vendor"
                        : npc.Role == NpcRole.SeatedTeaGuest ? "Tea Garden Guest"
                        : "Çınarlı Neighbor";
                    SmartNpcInteractionPanel.EnsureInstance().OpenForLivingNpc(
                        npc.Root.transform, npc.Humanoid, npc.DisplayName, roleTr, roleEn, npc.Lines, playerPos,
                        null, DialogueRoleOf(npc));
                    return;
                }
            }

            for (int i = 0; i < _animals.Count; i++)
            {
                LivingAnimal a = _animals[i];
                if (!string.Equals(a.Id, trig.InteractableId, StringComparison.Ordinal)) continue;

                a.HappyTimer = 2.6f;
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(a.Root.position + Vector3.up * 0.65f, new Color(1.0f, 0.62f, 0.72f), count: 10, spread: 0.45f);

                bool canReward = Time.time - a.LastRewardTime >= 25f;
                if (canReward) a.LastRewardTime = Time.time;

                bool enPet = LocalizationService.IsEnglish;
                if (a.Kind == "cat")
                {
                    if (canReward) PlayerNeedsController.Instance?.RestoreEnergy(12f);
                    PlayerModeController.Instance?.RaiseStatusMessage(canReward
                        ? (enPet ? $"{a.DisplayName} purred happily against your leg! (+12 Energy)" : $"{a.DisplayName} mırıldanarak bacağına sürtündü! (+12 Enerji)")
                        : (enPet ? $"{a.DisplayName} is purring contentedly!" : $"{a.DisplayName} keyifle mırıldanıyor!"));
                }
                else if (a.Kind == "dog")
                {
                    a.FollowPlayerTimer = 25f;
                    if (canReward) PlayerNeedsController.Instance?.RestoreEnergy(15f);
                    PlayerModeController.Instance?.RaiseStatusMessage(enPet
                        ? $"{a.DisplayName} wagged its tail and started following you! (+15 Energy)"
                        : $"{a.DisplayName} kuyruk sallayarak peşine takıldı! (+15 Enerji)");
                }
                else if (a.Kind == "goat")
                {
                    if (canReward)
                    {
                        SaveManager.Instance?.AddMoney(45);
                        GameFeelAudio.PlayCoinChime();
                        NeighborhoodReputation.AddReputation(10, enPet ? "Çamtepe Goat Cheese (+45 ₺)" : "Çamtepe Keçi Peyniri (+45 ₺)");
                        PlayerModeController.Instance?.RaiseStatusMessage(enPet
                            ? $"{a.DisplayName} gave fresh goat milk & village cheese! (+45 ₺)"
                            : $"{a.DisplayName} taze keçi sütü & köy peyniri verdi! (+45 ₺)");
                    }
                    else
                    {
                        PlayerModeController.Instance?.RaiseStatusMessage(enPet
                            ? $"{a.DisplayName} is hopping joyfully!"
                            : $"{a.DisplayName} neşeyle zıplıyor!");
                    }
                }
                return;
            }
        }
    }
}
