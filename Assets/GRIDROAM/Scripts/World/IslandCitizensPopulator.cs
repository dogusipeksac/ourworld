using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Populates Istanbul · Sultanbeyli (Hamidiye + all 6 neighboring districts) with realistic,
    /// diverse urban demographics:
    /// - Playful children (scaled 0.66–0.75x with natural child head ratio, 3D school backpacks & baseball caps)
    ///   playing tag, cheering near parks/schools/playgrounds/pitches, and waving at Deniz!
    /// - Parent + Child family pairs (mothers with sculpted 3D headscarves & fathers strolling side-by-side with kids).
    /// - Neighborhood elders (Dede with tweed flat cap & white mustache, Teyze with silver hair & silk headscarf).
    /// - Students & youth with hoodies & backpacks near M5 Metro stations, schools & Atlas AVM.
    /// - Municipal street sweepers (hi-vis reflective vest + 3D broom), delivery couriers (thermal backpack box),
    ///   construction/utility workers (yellow hard hat), and patrolling Zabıta officers (navy peaked cap & badge).
    ///
    /// Full 3D physical collision (CapsuleCollider + kinematic Rigidbody + LivingNpcColliderBridge),
    /// smart obstacle/traffic/rain AI (NpcSmartNavigation), interactive SmartNpcInteractionPanel conversations,
    /// strict child-safety rules, and 3-tier distance LOD for locked 60 FPS mobile performance.
    /// </summary>
    public sealed class IslandCitizensPopulator : MonoBehaviour
    {
        public static IslandCitizensPopulator Instance { get; private set; }

        public enum CitizenArchetype
        {
            ChildPlay = 0,
            ChildWithParent = 1,
            Mother = 2,
            Father = 3,
            ElderMan = 4,
            ElderWoman = 5,
            Student = 6,
            Sweeper = 7,
            Courier = 8,
            Zabita = 9,
            Worker = 10
        }

        private sealed class DiverseCitizen
        {
            public string InteractableId;
            public GameObject Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Humanoid;
            public CitizenArchetype Archetype;
            public string DisplayName;
            public string RoleTr;
            public string RoleEn;
            public bool IsChild;
            public bool IsAuthority;
            public bool IsFighter;
            public float HeightScale;
            public float BubbleHeight;

            public Vector3[] Route;
            public int WaypointIdx;
            public float Speed;
            public float PauseTimer;
            public float PlayActionTimer;
            public float GreetingCooldown;
            public string RememberedDeed;
            public float RememberUntil, AlertUntil, WatchUntil;
            public Vector3 WatchPoint;
            public float NextSightCheck;
            public bool CanSeePlayer;
            public float TalkTimer;
            public float LookRetarget;
            public string[] LinesTr;
            public string[] LinesEn;

            // Family / tag buddy linking
            public DiverseCitizen ParentPartner;
            public DiverseCitizen TagPartner;
            public float PartnerSideSign;

            // Smart dodging, weather, bump & stuck recovery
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
            public NpcDailyMind Mind;
            public bool Sweeping;

            // Combat / flee / health / knockout reaction state (children NEVER get knocked down or hurt!)
            public float Health;
            public float MaxHealth;
            public bool IsKnockedOut;
            public float HitCooldown;
            public float KnockdownTimer;
            public float FleeTimer;
            public float FightTimer;
            public float PunchCooldown;
            public float PendingPunchTimer;
            public int HitCount;
            public Vector3 StumbleVel;
            public Vector3 FleeDir;
            public Vector3 AirVel;
            public bool IsAirborne;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private readonly List<DiverseCitizen> _citizens = new List<DiverseCitizen>(72);
        private readonly List<Material> _ownedMats = new List<Material>(64);

        private Material[] _kidShirtMats;
        private Material[] _adultShirtMats;
        private Material[] _pantsMats;
        private Material[] _skinMats;
        private Material[] _hairMats;
        private Material _silverHairMat;
        private Material[] _scarfMats;
        private Material[] _backpackMats;
        private Material _hiVisYellowMat;
        private Material _hiVisOrangeMat;
        private Material _reflectiveMat;
        private Material _zabitaNavyMat;
        private Material _goldBadgeMat;
        private Material _hardHatYellowMat;
        private Material _tweedCapMat;
        private Material _woodMat;
        private Material _strawMat;
        private Material _darkVisorMat;

        private float _globalBubbleCooldown;
        private bool _subscribed;
        private int _lodFrameBucket;

        public int SpawnedCount => _citizens.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_IstanbulDiverseCitizensPopulator");
            go.AddComponent<IslandCitizensPopulator>();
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
            // Wait 3 frames so KuzeyyakaDistrictsBuilder, WorldExpansionAndFarmBuilder & Player finish initializing
            yield return null;
            yield return null;
            yield return null;

            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) yield break;

            BuildSharedMaterialPalette();
            PopulateAllSultanbeyliDemographics(template);

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleCitizenInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }

            NpcWorldAwareness.OnViolenceOccurred += HandleWorldViolence;
            NpcWorldAwareness.OnHornHeard += HandleWorldHorn;
            NpcWorldAwareness.OnCarAlarmSounded += HandleWorldAlarm;
            NpcWorldAwareness.OnPropImpactOccurred += HandleWorldPropImpact;
            NpcWorldAwareness.OnRecklessDriving += HandleWorldRecklessDriving;
            NpcWorldAwareness.OnGoodDeedWitnessed += RememberHelp;
            NpcWorldAwareness.OnStoreAlarmTriggered += HandleShopAlarm;

            Debug.Log($"[Kuzeyyaka IslandDiverseCitizensPopulator] Populated {_citizens.Count} diverse Kuzeyyaka Island citizens (children, families, elders, students, sweepers, couriers, workers & Zabıta) across Çınarlı + 6 Kuzeyyaka districts.");
        }

        private void OnDestroy()
        {
            NpcWorldAwareness.OnViolenceOccurred -= HandleWorldViolence;
            NpcWorldAwareness.OnHornHeard -= HandleWorldHorn;
            NpcWorldAwareness.OnCarAlarmSounded -= HandleWorldAlarm;
            NpcWorldAwareness.OnPropImpactOccurred -= HandleWorldPropImpact;
            NpcWorldAwareness.OnRecklessDriving -= HandleWorldRecklessDriving;
            NpcWorldAwareness.OnGoodDeedWitnessed -= RememberHelp;
            NpcWorldAwareness.OnStoreAlarmTriggered -= HandleShopAlarm;

            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleCitizenInteracted;
            }
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // SHARED PBR MATERIAL PALETTE (SRP-BATCHER & MOBILE MEMORY SAFE)
        // =====================================================================
        private Material MakeMat(Shader sh, Color col, float smoothness = 0.22f)
        {
            Material m = new Material(sh) { enableInstancing = true };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            _ownedMats.Add(m);
            return m;
        }

        private void BuildSharedMaterialPalette()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;

            _kidShirtMats = new[]
            {
                MakeMat(lit, new Color(0.18f, 0.68f, 0.94f)), // Sky blue tee
                MakeMat(lit, new Color(0.96f, 0.76f, 0.16f)), // Sunshine yellow
                MakeMat(lit, new Color(0.92f, 0.30f, 0.34f)), // Coral red
                MakeMat(lit, new Color(0.24f, 0.76f, 0.48f)), // Mint green
                MakeMat(lit, new Color(0.70f, 0.44f, 0.88f)), // Lilac purple
                MakeMat(lit, new Color(0.96f, 0.50f, 0.18f)), // Tangerine orange
                MakeMat(lit, new Color(0.94f, 0.44f, 0.66f))  // Rose pink
            };

            _adultShirtMats = new[]
            {
                MakeMat(lit, new Color(0.24f, 0.38f, 0.54f)), // Slate blue cardigan
                MakeMat(lit, new Color(0.56f, 0.24f, 0.28f)), // Burgundy coat
                MakeMat(lit, new Color(0.32f, 0.48f, 0.38f)), // Sage olive
                MakeMat(lit, new Color(0.76f, 0.64f, 0.50f)), // Warm camel beige
                MakeMat(lit, new Color(0.26f, 0.28f, 0.36f)), // Charcoal jacket
                MakeMat(lit, new Color(0.68f, 0.42f, 0.26f)), // Cinnamon knit
                MakeMat(lit, new Color(0.18f, 0.52f, 0.56f)), // Bosphorus teal
                MakeMat(lit, new Color(0.84f, 0.80f, 0.72f))  // Cream sweater
            };

            _pantsMats = new[]
            {
                MakeMat(lit, new Color(0.16f, 0.24f, 0.38f), 0.14f), // Classic denim
                MakeMat(lit, new Color(0.14f, 0.15f, 0.18f), 0.16f), // Charcoal
                MakeMat(lit, new Color(0.42f, 0.36f, 0.28f), 0.15f), // Warm khaki
                MakeMat(lit, new Color(0.22f, 0.20f, 0.26f), 0.15f), // Dark navy
                MakeMat(lit, new Color(0.30f, 0.22f, 0.18f), 0.16f)  // Espresso brown
            };

            _skinMats = new[]
            {
                MakeMat(lit, new Color(0.88f, 0.70f, 0.57f), 0.34f),
                MakeMat(lit, new Color(0.80f, 0.60f, 0.46f), 0.34f),
                MakeMat(lit, new Color(0.71f, 0.51f, 0.38f), 0.34f)
            };

            _hairMats = new[]
            {
                MakeMat(lit, new Color(0.11f, 0.08f, 0.06f), 0.28f), // Dark espresso
                MakeMat(lit, new Color(0.26f, 0.16f, 0.09f), 0.28f), // Chestnut brown
                MakeMat(lit, new Color(0.46f, 0.32f, 0.17f), 0.28f), // Honey brown
                MakeMat(lit, new Color(0.66f, 0.52f, 0.30f), 0.28f)  // Warm blonde
            };
            _silverHairMat = MakeMat(lit, new Color(0.82f, 0.83f, 0.86f), 0.26f);

            _scarfMats = new[]
            {
                MakeMat(lit, new Color(0.92f, 0.87f, 0.78f), 0.24f), // Warm silk cream
                MakeMat(lit, new Color(0.62f, 0.20f, 0.28f), 0.26f), // Ottoman burgundy
                MakeMat(lit, new Color(0.18f, 0.44f, 0.48f), 0.26f), // Iznik teal
                MakeMat(lit, new Color(0.76f, 0.54f, 0.58f), 0.24f), // Dusty rose
                MakeMat(lit, new Color(0.18f, 0.24f, 0.42f), 0.26f)  // Midnight navy
            };

            _backpackMats = new[]
            {
                MakeMat(lit, new Color(0.90f, 0.24f, 0.26f), 0.26f), // Red school bag
                MakeMat(lit, new Color(0.16f, 0.50f, 0.88f), 0.26f), // Cobalt school bag
                MakeMat(lit, new Color(0.95f, 0.68f, 0.14f), 0.26f), // Gold backpack
                MakeMat(lit, new Color(0.22f, 0.68f, 0.44f), 0.26f), // Emerald backpack
                MakeMat(lit, new Color(0.58f, 0.32f, 0.78f), 0.26f)  // Violet backpack
            };

            _hiVisYellowMat = MakeMat(lit, new Color(0.86f, 0.96f, 0.14f), 0.28f);
            _hiVisOrangeMat = MakeMat(lit, new Color(0.98f, 0.42f, 0.08f), 0.30f);
            _reflectiveMat = MakeMat(lit, new Color(0.88f, 0.92f, 0.96f), 0.78f);
            _zabitaNavyMat = MakeMat(lit, new Color(0.08f, 0.16f, 0.32f), 0.24f);
            _goldBadgeMat = MakeMat(lit, new Color(0.95f, 0.76f, 0.22f), 0.72f);
            _hardHatYellowMat = MakeMat(lit, new Color(0.98f, 0.80f, 0.08f), 0.68f);
            _tweedCapMat = MakeMat(lit, new Color(0.36f, 0.32f, 0.28f), 0.16f);
            _woodMat = MakeMat(lit, new Color(0.56f, 0.37f, 0.20f), 0.24f);
            _strawMat = MakeMat(lit, new Color(0.82f, 0.68f, 0.34f), 0.14f);
            _darkVisorMat = MakeMat(lit, new Color(0.08f, 0.09f, 0.12f), 0.72f);
        }

        // =====================================================================
        // AUTHENTIC DIALOGUE POOLS (TR + EN)
        // =====================================================================
        private static readonly string[] KidLinesTr =
        {
            "Ebe sensin, yakala bakalım!",
            "Abi araban çok havalıymış!",
            "Anne bana da dondurma alalım mı?",
            "Okuldan yeni çıktık, parka gidiyoruz!",
            "Deniz Abi gel beraber maç yapalım!",
            "Bak kedi şurada uyuyor, çok tatlı!",
            "En hızlı ben koşuyorum, izle!",
            "Büyük Meydan'daki fıskiyeye gidelim!"
        };
        private static readonly string[] KidLinesEn =
        {
            "You're it, try to catch me!",
            "Whoa, your car looks awesome!",
            "Mom, can we get ice cream too?",
            "School just finished, we're heading to the park!",
            "Hey Deniz, come play football with us!",
            "Look at that sleepy street cat, so cute!",
            "Watch me run, I'm the fastest!",
            "Let's go see the square fountain!"
        };

        private static readonly string[] ParentLinesTr =
        {
            "Yavaş koş yavrum, düşeceksin sonra!",
            "Pazardan taze çilek ve kiraz aldık.",
            "Hava çok güzel, çocukla parka çıktık.",
            "Kuzeyyaka'nin yeni parkları çocuklar için harika oldu.",
            "Ödevlerini bitirince akşam dışarıda oynarsın canım."
        };
        private static readonly string[] ParentLinesEn =
        {
            "Slow down sweetheart, don't trip!",
            "We picked up fresh strawberries and cherries at the market.",
            "Such lovely weather for a walk with the kids.",
            "The new Kuzeyyaka parks are wonderful for families.",
            "Finish your homework and you can play outside this evening."
        };

        private static readonly string[] ElderLinesTr =
        {
            "Hayırlı günler evladım, Allah kolaylık versin.",
            "Eskiden Çamtepe etekleri baştan başa kiraz bahçesiydi yavrum.",
            "Çeşmenin suyu buz gibi akıyor maşallah.",
            "Fener Kalesi'ne çıktın mı? Oradan bütün Kuzeyyaka görünür!",
            "Komşuluk hakkı önemlidir evladım, selamı eksik etme.",
            "İkindi vakti cami avlusunda çay sohbeti bir başka güzel."
        };
        private static readonly string[] ElderLinesEn =
        {
            "Good day my child, may your day go smoothly.",
            "Back in the day, Çamtepe hills were all cherry orchards.",
            "The stone fountain water runs ice cold, bless it.",
            "Have you climbed up to Fener Castle? You can see all of Kuzeyyaka!",
            "Good neighbors are a blessing, never forget to greet folks.",
            "Afternoon tea in the mosque courtyard is pure peace."
        };

        private static readonly string[] StudentLinesTr =
        {
            "M5 Kuzeyyaka metrosu açılınca ulaşım süper oldu!",
            "Dersten yeni çıktım, bir sıcak simit gider şimdi.",
            "Akşam Kuzey Plaza AVM'de arkadaşlarla buluşacağız.",
            "Zeytinlik Millet Parkı'nda koşu pisti çok güzel olmuş.",
            "Erdoğan Caddesi'ndeki kırtasiyeden defter aldım."
        };
        private static readonly string[] StudentLinesEn =
        {
            "The Ada Raylı Hattı made getting around so easy!",
            "Just got out of class, craving a warm sesame simit.",
            "Meeting friends at Kuzey Plaza Mall this evening.",
            "The jogging track at Zeytinlik Park is awesome.",
            "Picked up notebooks from Erdoğan Street stationery."
        };

        private static readonly string[] SweeperLinesTr =
        {
            "Kuzeyyaka tertemiz kalsın diye sabahtan beri süpürüyoruz!",
            "Çöpleri kutuya atan komşulara helal olsun.",
            "Kent Meydanı pırıl pırıl oldu maşallah.",
            "Kolay gelsin komşu, sokakları taze temizledik!"
        };
        private static readonly string[] SweeperLinesEn =
        {
            "Sweeping since dawn to keep Kuzeyyaka spotless!",
            "Huge thanks to neighbors who use the trash bins.",
            "Kent Meydanı square is gleaming clean today.",
            "Have a great day neighbor, fresh swept sidewalks!"
        };

        private static readonly string[] CourierLinesTr =
        {
            "Sipariş sıcak sıcak yetişecek abi, müsaade!",
            "Erdoğan Caddesi'nden üç paket üst üste geldi!",
            "Taşköprü'ye pide götürüyorum, hız kesmek yok!",
            "İyi günler, kargonuz yolda!"
        };
        private static readonly string[] CourierLinesEn =
        {
            "Hot delivery coming through, excuse me!",
            "Three orders back-to-back from Erdoğan Street!",
            "Delivering hot pide to Taşköprü, no time to lose!",
            "Good day, express parcel on the way!"
        };

        private static readonly string[] ZabitaLinesTr =
        {
            "Hayırlı günler komşu, mahallede düzen yerinde.",
            "Taşköprü Semt Pazarı'nda etiket denetimi yapıyoruz.",
            "Kuzeyyaka Belediyesi Zabıta ekibi her daim görevde.",
            "Trafik kurallarına ve yaya geçitlerine dikkat edelim lütfen."
        };
        private static readonly string[] ZabitaLinesEn =
        {
            "Good day citizen, everything is orderly in the district.",
            "Inspecting stalls and keeping Taşköprü Market fair.",
            "Kuzeyyaka Municipal Police always on patrol.",
            "Please watch out for pedestrians and traffic rules."
        };

        private static readonly string[] WorkerLinesTr =
        {
            "Zeytinlik'te yeni binaların cephe işleri harika gidiyor!",
            "Baret takmadan sahaya girmeyiz usta, güvenlik önce gelir.",
            "Öğle paydosunda güzel bir çay ve börek iyi gider.",
            "Yeni kaldırım taşları mis gibi oturdu!"
        };
        private static readonly string[] WorkerLinesEn =
        {
            "The urban renewal facades in Zeytinlik are looking sharp!",
            "Safety first—hard hat stays on at all times.",
            "Tea and pastry will hit the spot at lunch break.",
            "New cobblestones laid down clean and level!"
        };

        // =====================================================================
        // POPULATION ACROSS HAMIDIYE + 6 NEW SULTANBEYLI NEIGHBORHOODS
        // =====================================================================
        private void PopulateAllSultanbeyliDemographics(ProceduralHumanoid template)
        {
            Transform root = new GameObject("Diverse_Istanbul_Citizens").transform;
            root.SetParent(transform, false);

            bool lowTier = GraphicsProfileManager.Instance != null &&
                           GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            int idSeq = 0;

            // -----------------------------------------------------------------
            // 1. PLAYFUL CHILDREN (18 kids across schools, parks, playgrounds & plazas — 12 on Low tier)
            // -----------------------------------------------------------------
            (string name, Vector3[] route, bool hasCap)[] kidConfigs =
            {
                // Hamidiye Mahallesi (Schools, Park, Sports & Selman Street)
                ("Efe",   new[] { new Vector3(-22f, 0.06f, -112f), new Vector3(-11f, 0.06f, -112f), new Vector3(-16f, 0.06f, -106f) }, true),
                ("Ada",   new[] { new Vector3(-12f, 0.06f, -109f), new Vector3(-21f, 0.06f, -108f), new Vector3(-16f, 0.06f, -114f) }, false),
                ("Kerem", new[] { new Vector3(-22.4f, 0.06f, 67.2f), new Vector3(-17.0f, 0.06f, 67.2f), new Vector3(-17.0f, 0.06f, 72.8f), new Vector3(-22.4f, 0.06f, 72.8f) }, true),
                ("Defne", new[] { new Vector3(-17.0f, 0.06f, 72.6f), new Vector3(-22.4f, 0.06f, 72.6f), new Vector3(-22.4f, 0.06f, 67.4f), new Vector3(-17.0f, 0.06f, 67.4f) }, false),
                ("Arda",  new[] { new Vector3(-15.5f, 0.06f, -24.0f), new Vector3(-11.0f, 0.06f, -24.0f), new Vector3(-11.0f, 0.06f, -19.2f), new Vector3(-15.5f, 0.06f, -19.2f) }, true),
                // Abdurrahmangazi · Sultanbeyli Kent Meydanı (NE)
                ("Emir",  new[] { new Vector3(172f, 0.08f, 189f),  new Vector3(188f, 0.08f, 189f),  new Vector3(186f, 0.08f, 202f), new Vector3(174f, 0.08f, 202f) }, true),
                ("Ela",   new[] { new Vector3(186f, 0.08f, 201f),  new Vector3(174f, 0.08f, 190f) },                                    false),
                // Mehmet Akif · Ersoy İlkokulu Courtyard (N)
                ("Yigit", new[] { new Vector3(16f, 0.08f, 300f),   new Vector3(32f, 0.08f, 300f),   new Vector3(24f, 0.08f, 312f) },   true),
                ("Lina",  new[] { new Vector3(30f, 0.08f, 310f),   new Vector3(18f, 0.08f, 308f),   new Vector3(22f, 0.08f, 300f) },   false),
                // Hasanpaşa · Millet Parkı Playground & Track (NW)
                ("Mert",  new[] { new Vector3(-196f, 0.08f, 202f), new Vector3(-174f, 0.08f, 202f), new Vector3(-185f, 0.08f, 214f) }, true),
                ("Azra",  new[] { new Vector3(-176f, 0.08f, 210f), new Vector3(-194f, 0.08f, 210f) },                                  false),
                // Battalgazi · Semt Pazarı Plaza north of Street Football Pitch (pitch is Z=-213..-199, keep kids cleanly on plaza!)
                ("Berat", new[] { new Vector3(-174f, 0.08f, -195f),new Vector3(-156f, 0.08f, -195f),new Vector3(-164f, 0.08f, -196.8f) },true),
                ("Mira",  new[] { new Vector3(-158f, 0.08f, -196.5f),new Vector3(-172f, 0.08f, -194.2f) },                                 false),
                // Mimar Sinan · Kültür Parkı Playground (S)
                ("Çınar", new[] { new Vector3(-60f, 0.08f, -278f), new Vector3(-42f, 0.08f, -278f), new Vector3(-50f, 0.08f, -292f) }, true),
                ("Zümra", new[] { new Vector3(-44f, 0.08f, -290f), new Vector3(-58f, 0.08f, -288f) },                                  false),
                ("Poyraz",new[] { new Vector3(-56f, 0.08f, -264f), new Vector3(-36f, 0.08f, -264f) },                                  true),
                // Turgut Reis · Aydos Kale Picnic Grove (SE)
                ("Kaan",  new[] { new Vector3(224f, 0.08f, -124f), new Vector3(244f, 0.08f, -124f), new Vector3(234f, 0.08f, -114f) }, true),
                ("Nehir", new[] { new Vector3(242f, 0.08f, -116f), new Vector3(226f, 0.08f, -118f) },                                  false)
            };

            int maxKids = lowTier ? 12 : kidConfigs.Length;
            DiverseCitizen prevKid = null;
            for (int i = 0; i < maxKids; i++)
            {
                var kc = kidConfigs[i];
                DiverseCitizen kid = SpawnCitizen(
                    root, template, idSeq++,
                    kc.name, "Mahalle Çocuğu", "Neighborhood Kid",
                    CitizenArchetype.ChildPlay,
                    kc.route, UnityEngine.Random.Range(2.35f, 2.95f),
                    KidLinesTr, KidLinesEn,
                    accessoryVariant: kc.hasCap ? 1 : 0);

                // Pair adjacent kids in the same park/school so they play tag together!
                if (prevKid != null && Vector3.Distance(prevKid.Route[0], kid.Route[0]) < 24f)
                {
                    kid.TagPartner = prevKid;
                    prevKid.TagPartner = kid;
                    prevKid = null;
                }
                else
                {
                    prevKid = kid;
                }
            }

            // -----------------------------------------------------------------
            // 2. PARENT + CHILD FAMILY PAIRS (6 heartwarming pairs = 12 actors!)
            // -----------------------------------------------------------------
            (string parentName, bool isMother, string childName, Vector3[] route)[] familyConfigs =
            {
                ("Derya Hanım",  true,  "Mert",   new[] { new Vector3(-46f, 0.06f, -4.9f),   new Vector3(42f, 0.06f, -4.9f) }),     // Selman Sokağı Main Sidewalk!
                ("Zeliha Hanım", true,  "Ali",    new[] { new Vector3(-38f, 0.06f, 132.8f),  new Vector3(36f, 0.06f, 132.8f) }),   // Fatih Saat Kulesi
                ("Murat Bey",    false, "Zeynep", new[] { new Vector3(156f, 0.08f, 180f),    new Vector3(204f, 0.08f, 180f) }),    // Abdurrahmangazi Meydan
                ("Sema Hanım",   true,  "Ömer",   new[] { new Vector3(-42f, 0.08f, 274f),    new Vector3(30f, 0.08f, 274f) }),     // Mehmet Akif Erdoğan Cd.
                ("Serkan Bey",   false, "Ece",    new[] { new Vector3(-212f, 0.08f, 184f),   new Vector3(-156f, 0.08f, 184f) }),   // Hasanpaşa Bulvarı
                ("Gülsüm Hanım", true,  "Yusuf",  new[] { new Vector3(-210f, 0.08f, -172f),  new Vector3(-158f, 0.08f, -172f) }),  // Battalgazi Semt Pazarı
                ("Fatma Hanım",  true,  "Ecrin",  new[] { new Vector3(-84f, 0.08f, -264f),   new Vector3(-16f, 0.08f, -264f) })    // Mimar Sinan Caddesi
            };

            int maxFamilies = lowTier ? 5 : familyConfigs.Length;
            for (int f = 0; f < maxFamilies; f++)
            {
                var fc = familyConfigs[f];
                DiverseCitizen parent = SpawnCitizen(
                    root, template, idSeq++,
                    fc.parentName,
                    fc.isMother ? "Anne" : "Baba",
                    fc.isMother ? "Mother" : "Father",
                    fc.isMother ? CitizenArchetype.Mother : CitizenArchetype.Father,
                    fc.route, 1.48f,
                    ParentLinesTr, ParentLinesEn,
                    accessoryVariant: f);

                Vector3 childStart = parent.Root.transform.position + parent.Root.transform.right * 0.72f;
                DiverseCitizen child = SpawnCitizen(
                    root, template, idSeq++,
                    fc.childName, "Çocuk (Ailesiyle)", "Child (with Parent)",
                    CitizenArchetype.ChildWithParent,
                    new[] { childStart }, 1.55f,
                    KidLinesTr, KidLinesEn,
                    accessoryVariant: f % 2);
                child.ParentPartner = parent;
                child.PartnerSideSign = (f % 2 == 0) ? 1f : -1f;
            }

            // -----------------------------------------------------------------
            // 3. NEIGHBORHOOD ELDERS (10 Dedeler & Teyzeler with flat caps & headscarves)
            // -----------------------------------------------------------------
            (string name, bool isMan, Vector3[] route)[] elderConfigs =
            {
                ("Süleyman Amca",true,  new[] { new Vector3(12f, 0.06f, -4.9f),   new Vector3(72f, 0.06f, -4.9f) }),      // Selman Sokağı East
                ("Ahmet Dede",   true,  new[] { new Vector3(68f, 0.06f, -22f),    new Vector3(92f, 0.06f, -22f) }),      // Hz. Osman Camii
                ("Nermin Teyze", false, new[] { new Vector3(-36f, 0.06f, 51.4f),  new Vector3(14f, 0.06f, 51.4f) }),     // Mürşit Cd. & Park
                ("Hüseyin Dede", true,  new[] { new Vector3(198f, 0.08f, 206f),   new Vector3(216f, 0.08f, 206f) }),     // Abdurrahmangazi Merkez Camii
                ("Hacer Nine",   false, new[] { new Vector3(162f, 0.08f, 208f),   new Vector3(186f, 0.08f, 208f) }),     // Abdurrahmangazi Meydan
                ("Kemal Amca",   true,  new[] { new Vector3(-28f, 0.08f, 294f),   new Vector3(10f, 0.08f, 294f) }),      // Mehmet Akif
                ("Emine Teyze",  false, new[] { new Vector3(-206f, 0.08f, 198f),  new Vector3(-164f, 0.08f, 198f) }),    // Hasanpaşa Millet Parkı
                ("İbrahim Dede", true,  new[] { new Vector3(-204f, 0.08f, -198f), new Vector3(-174f, 0.08f, -198f) }),   // Battalgazi
                ("Şükran Teyze", false, new[] { new Vector3(-76f, 0.08f, -296f),  new Vector3(-30f, 0.08f, -296f) }),    // Mimar Sinan Çeşmesi
                ("Bayram Dede",  true,  new[] { new Vector3(204f, 0.08f, -124f),  new Vector3(236f, 0.08f, -124f) }),    // Turgut Reis Tea Garden
                ("Remziye Hanım",false, new[] { new Vector3(-162f, 0.06f, -14f),  new Vector3(-162f, 0.06f, 14f) })      // Sultanbeyli Göleti
            };

            int maxElders = lowTier ? 7 : elderConfigs.Length;
            for (int e = 0; e < maxElders; e++)
            {
                var ec = elderConfigs[e];
                SpawnCitizen(
                    root, template, idSeq++,
                    ec.name,
                    ec.isMan ? "Mahalle Büyüğü" : "Mahalle Teyzesi",
                    ec.isMan ? "Neighborhood Elder" : "Elder Neighbor",
                    ec.isMan ? CitizenArchetype.ElderMan : CitizenArchetype.ElderWoman,
                    ec.route, UnityEngine.Random.Range(1.10f, 1.28f),
                    ElderLinesTr, ElderLinesEn,
                    accessoryVariant: e);
            }

            // -----------------------------------------------------------------
            // 4. STUDENTS & YOUTH (8 actors near M5 Metro, Atlas AVM & Plazas)
            // -----------------------------------------------------------------
            (string name, Vector3[] route)[] studentConfigs =
            {
                ("Ece",    new[] { new Vector3(-62f, 0.06f, 4.9f),  new Vector3( 22f, 0.06f, 4.9f) }),   // Selman Sokağı North!
                ("Yusuf",  new[] { new Vector3(-90.4f, 0.06f, -48f),new Vector3(-90.4f, 0.06f, 18f) }),  // Seyyid Kutup -> Kuzey Plaza AVM
                ("Berke",  new[] { new Vector3(-18f, 0.08f, 266f),  new Vector3(12f, 0.08f, 266f) }),    // M5 Sultanbeyli Metro
                ("İlayda", new[] { new Vector3(-10f, 0.08f, 282f),  new Vector3(-36f, 0.08f, 282f) }),   // Mehmet Akif Shops
                ("Tuna",   new[] { new Vector3(-156f, 0.08f, 174f), new Vector3(-196f, 0.08f, 174f) }),  // M5 Hasanpaşa Metro
                ("Melis",  new[] { new Vector3(-126f, 0.08f, -54.98f), new Vector3(-106f, 0.08f, -54.98f) }),  // Kuzey Plaza AVM Plaza
                ("Batuhan",new[] { new Vector3(166f, 0.08f, 172f),  new Vector3(196f, 0.08f, 172f) }),   // Abdurrahmangazi
                ("Sıla",   new[] { new Vector3(-68f, 0.08f, -272f), new Vector3(-28f, 0.08f, -272f) }),  // Mimar Sinan
                ("Umut",   new[] { new Vector3(-198f, 0.08f, -166f),new Vector3(-164f, 0.08f, -166f) }), // Battalgazi Bosna Blv.
                ("Beren",  new[] { new Vector3(206f, 0.08f, -152f), new Vector3(244f, 0.08f, -152f) })   // Turgut Reis Demokrasi Cd.
            };

            int maxStudents = lowTier ? 7 : studentConfigs.Length;
            for (int s = 0; s < maxStudents; s++)
            {
                SpawnCitizen(
                    root, template, idSeq++,
                    studentConfigs[s].name, "Öğrenci", "Student",
                    CitizenArchetype.Student,
                    studentConfigs[s].route, UnityEngine.Random.Range(1.82f, 2.12f),
                    StudentLinesTr, StudentLinesEn,
                    accessoryVariant: s);
            }

            // -----------------------------------------------------------------
            // 5. MUNICIPAL STREET SWEEPERS (4 actors with hi-vis vest + 3D broom!)
            // -----------------------------------------------------------------
            (string name, Vector3[] route)[] sweeperConfigs =
            {
                ("Hüseyin Usta",new[] { new Vector3(-52f, 0.06f, 4.85f),   new Vector3(54f, 0.06f, 4.85f) }),    // Selman Sokağı
                ("Salih Usta",  new[] { new Vector3(-34f, 0.06f, 141.5f),  new Vector3(34f, 0.06f, 141.5f) }),   // Fatih Bulvarı
                ("Metin Abi",   new[] { new Vector3(164f, 0.08f, 195f),    new Vector3(196f, 0.08f, 195f) }),    // Abdurrahmangazi Kent Meydanı
                ("İsmail Abi",  new[] { new Vector3(-28f, 0.08f, 272f),    new Vector3(22f, 0.08f, 272f) }),     // Mehmet Akif Erdoğan Cd.
                ("Recep Usta",  new[] { new Vector3(-206f, 0.08f, -184f),  new Vector3(-166f, 0.08f, -184f) })   // Battalgazi Semt Pazarı
            };

            int maxSweepers = lowTier ? 3 : sweeperConfigs.Length;
            for (int w = 0; w < maxSweepers; w++)
            {
                SpawnCitizen(
                    root, template, idSeq++,
                    sweeperConfigs[w].name, "Belediye Temizlik Görevlisi", "Municipal Street Sweeper",
                    CitizenArchetype.Sweeper,
                    sweeperConfigs[w].route, 1.32f,
                    SweeperLinesTr, SweeperLinesEn,
                    accessoryVariant: w);
            }

            // -----------------------------------------------------------------
            // 6. EXPRESS COURIERS (4 actors with thermal delivery backpack!)
            // -----------------------------------------------------------------
            (string name, Vector3[] route)[] courierConfigs =
            {
                ("Kurye Onur",  new[] { new Vector3(-24f, 0.06f, 4.9f),    new Vector3(44f, 0.06f, 4.9f) }),     // Selman Sokağı North
                ("Kurye Mert",  new[] { new Vector3( 56f, 0.06f, -4.9f),   new Vector3(-48f, 0.06f, -4.9f) }),   // Selman Sokağı South
                ("Kurye Furkan",new[] { new Vector3(-44f, 0.08f, 279f),    new Vector3(32f, 0.08f, 279f) }),     // Mehmet Akif
                ("Kurye Enes",  new[] { new Vector3(154f, 0.08f, 174f),    new Vector3(212f, 0.08f, 174f) }),    // Abdurrahmangazi
                ("Kurye Gökhan",new[] { new Vector3(-212f, 0.08f, -170f),  new Vector3(-156f, 0.08f, -170f) })   // Battalgazi
            };

            int maxCouriers = lowTier ? 3 : courierConfigs.Length;
            for (int c = 0; c < maxCouriers; c++)
            {
                SpawnCitizen(
                    root, template, idSeq++,
                    courierConfigs[c].name, "Paket Kuryesi", "Express Courier",
                    CitizenArchetype.Courier,
                    courierConfigs[c].route, 2.42f,
                    CourierLinesTr, CourierLinesEn,
                    accessoryVariant: c);
            }

            // -----------------------------------------------------------------
            // 7. ZABITA PATROL OFFICERS (3 officers with navy uniform + peaked cap + gold badge!)
            // -----------------------------------------------------------------
            (string name, Vector3[] route)[] zabitaConfigs =
            {
                ("Zabıta Hakan",  new[] { new Vector3(-34f, 0.06f, 5.05f), new Vector3(46f, 0.06f, 5.05f) }),    // Selman Sokağı Patrol
                ("Zabıta Erkan",  new[] { new Vector3(168f, 0.08f, 204f),  new Vector3(196f, 0.08f, 204f), new Vector3(196f, 0.08f, 184f), new Vector3(168f, 0.08f, 184f) }), // Belediye Meydanı
                ("Zabıta Volkan", new[] { new Vector3(-206f, 0.08f, -178f),new Vector3(-164f, 0.08f, -178f) }), // Battalgazi Semt Pazarı
                ("Zabıta Cengiz", new[] { new Vector3(-22f, 0.06f, 133f),  new Vector3(26f, 0.06f, 133f) })     // Fatih Saat Kulesi
            };
            for (int z = 0; z < zabitaConfigs.Length; z++)
            {
                SpawnCitizen(
                    root, template, idSeq++,
                    zabitaConfigs[z].name, "Belediye Zabıtası", "Municipal Officer (Zabıta)",
                    CitizenArchetype.Zabita,
                    zabitaConfigs[z].route, 1.62f,
                    ZabitaLinesTr, ZabitaLinesEn,
                    accessoryVariant: z);
            }

            // -----------------------------------------------------------------
            // 8. CONSTRUCTION & UTILITY WORKERS (3 actors with yellow hard hat!)
            // -----------------------------------------------------------------
            (string name, Vector3[] route)[] workerConfigs =
            {
                ("Usta Ramazan", new[] { new Vector3(-214f, 0.08f, 218f), new Vector3(-162f, 0.08f, 218f) }),   // Hasanpaşa Residences
                ("Usta Orhan",   new[] { new Vector3(208f, 0.08f, -158f), new Vector3(252f, 0.08f, -158f) }),   // Turgut Reis
                ("Usta Nihat",   new[] { new Vector3(-86f, 0.08f, -256f), new Vector3(-36f, 0.08f, -256f) })    // Mimar Sinan
            };
            int maxWorkers = lowTier ? 2 : workerConfigs.Length;
            for (int k = 0; k < maxWorkers; k++)
            {
                SpawnCitizen(
                    root, template, idSeq++,
                    workerConfigs[k].name, "Teknik Usta", "Site Technician",
                    CitizenArchetype.Worker,
                    workerConfigs[k].route, 1.50f,
                    WorkerLinesTr, WorkerLinesEn,
                    accessoryVariant: k);
            }

            // -----------------------------------------------------------------
            // 9. WIDE-AREA 1:1 GOOGLE MAPS HAMİDİYE MAHALLESİ CITIZENS (63 sectors!)
            // Distributes diverse residents, elders, students, couriers, sweepers & families
            // smoothly across the entire 1.5 km x 1.4 km real Hamidiye street grid!
            // -----------------------------------------------------------------
            PopulateHamidiyeFullStreetsCitizens(root, template, ref idSeq, lowTier);

            // Append so existing interaction IDs stay stable. Walk back along established pavements.
            string[] classmates = { "Deniz", "İpek", "Ozan", "Duru", "Barış", "Cansu", "Aras", "İdil", "Eren", "Damla" };
            for (int i = 0; i < maxStudents; i += lowTier ? 2 : 1)
            {
                Vector3[] route = studentConfigs[i].route;
                SpawnCitizen(root, template, idSeq++, classmates[i], "Öğrenci", "Student",
                    CitizenArchetype.Student, new[] { route[1], route[0] }, UnityEngine.Random.Range(1.49f, 1.86f),
                    StudentLinesTr, StudentLinesEn, accessoryVariant: i + 10);
            }
        }

        private void PopulateHamidiyeFullStreetsCitizens(Transform root, ProceduralHumanoid template, ref int idSeq, bool lowTier)
        {
            KuzeyyakaStreetNetworkBuilder net = KuzeyyakaStreetNetworkBuilder.Instance;
            if (net == null) return;

            IReadOnlyList<KuzeyyakaStreetNetworkBuilder.CitizenRouteDto> routes = net.CitizenRoutes;
            if (routes == null || routes.Count == 0) return;

            string[] wideMaleNames =
            {
                "Hasan Abi", "Veli Amca", "Osman", "Tuncay", "Cemal", "Fikret", "Kerim", "Suat",
                "Levent", "Kamil", "Adem", "Serdar", "Yalçın", "Bülent", "Ferhat", "Gökhan",
                "İlhan", "Mesut", "Nuri Amca", "Rıza Bey", "Selami", "Tahir", "Uğur", "Zafer"
            };
            string[] wideFemaleNames =
            {
                "Ayten Hanım", "Meral Abla", "Sevgi", "Esra", "Nurten Teyze", "Sibel", "Pınar", "Gülcan",
                "Figen", "Hülya", "Nalan", "Özlem", "Şule", "Tülay", "Ümmühan Teyze", "Yasemin",
                "Aysel Hanım", "Canan", "Dilek", "Ebru", "Gönül", "Hatice Hanım", "Melek", "Reyhan"
            };
            string[] wideKidNames = { "Eymen", "Miray", "Alparslan", "Asel", "Ömer Asaf", "Zümra" };

            int step = lowTier ? 2 : 1;
            int maleIdx = 0;
            int femaleIdx = 0;
            int kidIdx = 0;

            for (int i = 0; i < routes.Count; i += step)
            {
                KuzeyyakaStreetNetworkBuilder.CitizenRouteDto r = routes[i];
                Vector3 a = new Vector3(r.ax, 0.06f, r.az);
                Vector3 b = new Vector3(r.bx, 0.06f, r.bz);
                Vector3[] path = { a, b };
                string st = string.IsNullOrEmpty(r.street) ? "Çınarlı" : r.street;

                // Rotate rich Istanbul neighborhood demographics across every outer sector
                int slot = i % 10;
                CitizenArchetype arch;
                string dispName;
                string roleTr;
                string roleEn;
                float speed;
                string[] linesTr;
                string[] linesEn;

                if (slot == 0 || slot == 5)
                {
                    arch = CitizenArchetype.Mother;
                    dispName = wideFemaleNames[femaleIdx++ % wideFemaleNames.Length];
                    roleTr = "Çınarlı Sakini";
                    roleEn = "Çınarlı Resident";
                    speed = UnityEngine.Random.Range(1.42f, 1.72f);
                    linesTr = new[]
                    {
                        $"{st} tarafı bugün çok sakin ve güzel!",
                        "Mahallemiz büyüdükçe yürüyüş yapacak sokaklarımız da arttı.",
                        "Hayırlı günler komşu, alışverişten dönüyorum."
                    };
                    linesEn = new[]
                    {
                        $"{st} is so peaceful and sunny today!",
                        "So many lovely neighborhood streets to stroll around now.",
                        "Good day neighbor, heading home from shopping."
                    };
                }
                else if (slot == 1 || slot == 6)
                {
                    arch = CitizenArchetype.Father;
                    dispName = wideMaleNames[maleIdx++ % wideMaleNames.Length];
                    roleTr = "Mahalle Komşusu";
                    roleEn = "Local Neighbor";
                    speed = UnityEngine.Random.Range(1.52f, 1.85f);
                    linesTr = new[]
                    {
                        $"Selamlar komşu! {st} civarında hava mis gibi.",
                        "Çınarlı'nın her sokağını ezbere bilirim, aradığın yer varsa sor!",
                        "Akşam üstü Petrol Yolu'ndan yürüyüp çay içeceğiz."
                    };
                    linesEn = new[]
                    {
                        $"Hey neighbor! Great breeze down along {st}.",
                        "I know every street in Çınarlı by heart!",
                        "Taking an evening walk toward Petrol Yolu for tea."
                    };
                }
                else if (slot == 2)
                {
                    arch = CitizenArchetype.ElderMan;
                    dispName = wideMaleNames[maleIdx++ % wideMaleNames.Length];
                    roleTr = "Mahalle Büyüğü";
                    roleEn = "Neighborhood Elder";
                    speed = UnityEngine.Random.Range(1.08f, 1.26f);
                    linesTr = new[]
                    {
                        $"Hoş geldin evladım, {st} bizim eski mahallemizdir.",
                        "Hacı Ömer Camii'nden geliyorum, Allah sağlık sıhhat versin.",
                        "Eskiden buralar hep bahçeydi, şimdi ne güzel sokaklar oldu."
                    };
                    linesEn = ElderLinesEn;
                }
                else if (slot == 3)
                {
                    arch = CitizenArchetype.Student;
                    dispName = (i % 2 == 0) ? wideFemaleNames[femaleIdx++ % wideFemaleNames.Length] : wideMaleNames[maleIdx++ % wideMaleNames.Length];
                    roleTr = "Öğrenci";
                    roleEn = "Student";
                    speed = UnityEngine.Random.Range(1.85f, 2.15f);
                    linesTr = new[]
                    {
                        $"{st} üzerinden kütüphaneye geçiyorum, sınavlar yaklaşıyor!",
                        "Kuzeyyaka Halk Kütüphanesi'nde ders çalışmak çok rahat.",
                        "Mevlana Ortaokulu tarafında arkadaşlar bekliyor!"
                    };
                    linesEn = StudentLinesEn;
                }
                else if (slot == 4)
                {
                    arch = CitizenArchetype.ElderWoman;
                    dispName = wideFemaleNames[femaleIdx++ % wideFemaleNames.Length];
                    roleTr = "Mahalle Teyzesi";
                    roleEn = "Elder Neighbor";
                    speed = UnityEngine.Random.Range(1.06f, 1.24f);
                    linesTr = new[]
                    {
                        $"Kolay gelsin yavrum, {st} çok temiz olmuş maşallah.",
                        "Komşuya uğradım, şimdi eve dönüyorum.",
                        "Akşam serinliğinde sokakta yürümek iyi geliyor."
                    };
                    linesEn = ElderLinesEn;
                }
                else if (slot == 7)
                {
                    arch = CitizenArchetype.Courier;
                    dispName = "Kurye " + wideMaleNames[maleIdx++ % wideMaleNames.Length].Split(' ')[0];
                    roleTr = "Mahalle Kuryesi";
                    roleEn = "Local Courier";
                    speed = 2.38f;
                    linesTr = new[] { $"{st} teslimatına yetişiyorum, kolay gelsin!", "Çınarlı'nın her sokağına sıcak sipariş götürüyoruz!" };
                    linesEn = CourierLinesEn;
                }
                else if (slot == 8)
                {
                    arch = CitizenArchetype.Sweeper;
                    dispName = wideMaleNames[maleIdx++ % wideMaleNames.Length];
                    roleTr = "Temizlik Görevlisi";
                    roleEn = "Street Sweeper";
                    speed = 1.30f;
                    linesTr = new[] { $"{st} kaldırımlarını tertemiz yaptık komşu!", "Çınarlı pırıl pırıl!" };
                    linesEn = SweeperLinesEn;
                }
                else
                {
                    arch = CitizenArchetype.Zabita;
                    dispName = "Zabıta " + wideMaleNames[maleIdx++ % wideMaleNames.Length].Split(' ')[0];
                    roleTr = "Belediye Zabıtası";
                    roleEn = "Municipal Officer";
                    speed = 1.58f;
                    linesTr = new[] { $"{st} bölgesinde devriyedeyiz, her şey yolunda.", "Hayırlı günler komşu!" };
                    linesEn = ZabitaLinesEn;
                }

                SpawnCitizen(root, template, idSeq++, dispName, roleTr, roleEn, arch, path, speed, linesTr, linesEn, accessoryVariant: i);
            }

            // Extra neighborhood life right at the 5 real Google Maps Hamidiye landmarks (Mevlana School, Hacı Ömer Mosque, Library, Cafe!)
            IReadOnlyList<KuzeyyakaStreetNetworkBuilder.LandmarkDto> lms = net.Landmarks;
            if (lms != null)
            {
                for (int i = 0; i < lms.Count; i++)
                {
                    KuzeyyakaStreetNetworkBuilder.LandmarkDto lm = lms[i];
                    Vector3 p0 = new Vector3(lm.x - 9f, 0.08f, lm.z + 10.5f);
                    Vector3 p1 = new Vector3(lm.x + 9f, 0.08f, lm.z + 10.5f);
                    if (lm.kind == "school")
                    {
                        SpawnCitizen(root, template, idSeq++, wideKidNames[kidIdx++ % wideKidNames.Length], "Öğrenci Çocuk", "School Kid",
                            CitizenArchetype.ChildPlay, new[] { p0, p1 }, 2.55f, KidLinesTr, KidLinesEn, accessoryVariant: 1);
                        if (!lowTier)
                        {
                            SpawnCitizen(root, template, idSeq++, wideKidNames[kidIdx++ % wideKidNames.Length], "Öğrenci Çocuk", "School Kid",
                                CitizenArchetype.ChildPlay, new[] { p1, p0 }, 2.45f, KidLinesTr, KidLinesEn, accessoryVariant: 0);
                        }
                    }
                    else if (lm.kind == "mosque")
                    {
                        SpawnCitizen(root, template, idSeq++, "Hacı Mustafa Amca", "Cami Cemaati", "Mosque Elder",
                            CitizenArchetype.ElderMan, new[] { p0, p1 }, 1.15f, ElderLinesTr, ElderLinesEn, accessoryVariant: 2);
                    }
                    else if (lm.kind == "library")
                    {
                        SpawnCitizen(root, template, idSeq++, "Seda", "Kütüphane Okuru", "Library Student",
                            CitizenArchetype.Student, new[] { p0, p1 }, 1.82f, StudentLinesTr, StudentLinesEn, accessoryVariant: 3);
                    }
                    else if (lm.kind == "cafe")
                    {
                        SpawnCitizen(root, template, idSeq++, "Berna", "Mahalle Sakini", "Cafe Visitor",
                            CitizenArchetype.Mother, new[] { p0, p1 }, 1.50f, ParentLinesTr, ParentLinesEn, accessoryVariant: 1);
                    }
                }
            }
        }

        // =====================================================================
        // SPAWN & 3D VISUAL ACCESSORY STYLING PER ARCHETYPE
        // =====================================================================
        private DiverseCitizen SpawnCitizen(
            Transform parent,
            ProceduralHumanoid template,
            int serial,
            string displayName,
            string roleTr,
            string roleEn,
            CitizenArchetype arch,
            Vector3[] route,
            float speed,
            string[] linesTr,
            string[] linesEn,
            int accessoryVariant)
        {
            bool isChild = arch == CitizenArchetype.ChildPlay || arch == CitizenArchetype.ChildWithParent;
            CharacterArchetype meshArch = arch switch
            {
                CitizenArchetype.ChildPlay or CitizenArchetype.ChildWithParent => CharacterArchetype.Child,
                CitizenArchetype.ElderWoman => CharacterArchetype.ElderFemale,
                CitizenArchetype.ElderMan => CharacterArchetype.ElderMale,
                CitizenArchetype.Mother => CharacterArchetype.CasualFemale,
                CitizenArchetype.Student => (serial % 2 == 0) ? CharacterArchetype.CasualFemale : CharacterArchetype.SportyYouth,
                CitizenArchetype.Sweeper or CitizenArchetype.Courier or CitizenArchetype.Zabita or CitizenArchetype.Worker => CharacterArchetype.Worker,
                _ => (serial % 4 == 3) ? CharacterArchetype.Shopkeeper : CharacterArchetype.CasualMale
            };

            Color shirtCol = ExtractMatColor(arch switch
            {
                CitizenArchetype.ChildPlay or CitizenArchetype.ChildWithParent => _kidShirtMats[serial % _kidShirtMats.Length],
                CitizenArchetype.Sweeper => _hiVisYellowMat,
                CitizenArchetype.Courier => (serial % 2 == 0) ? _hiVisOrangeMat : _adultShirtMats[6],
                CitizenArchetype.Zabita => _zabitaNavyMat,
                CitizenArchetype.Worker => _hiVisOrangeMat,
                _ => _adultShirtMats[serial % _adultShirtMats.Length]
            });
            Color pantsCol = ExtractMatColor(arch == CitizenArchetype.Zabita ? _zabitaNavyMat : _pantsMats[(serial * 3 + 1) % _pantsMats.Length]);
            Color hairCol = (arch == CitizenArchetype.ElderMan || arch == CitizenArchetype.ElderWoman)
                ? RealisticCharacterFactory.SilverElderHair
                : RealisticCharacterFactory.DiverseHairPalette[(serial * 5) % RealisticCharacterFactory.DiverseHairPalette.Length];
            Color skinCol = RealisticCharacterFactory.DiverseSkinPalette[serial % RealisticCharacterFactory.DiverseSkinPalette.Length];
            Color? packCol = isChild ? ExtractMatColor(_backpackMats[accessoryVariant % _backpackMats.Length]) : (Color?)null;

            ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                parent, meshArch, template, shirtCol, pantsCol, hairCol, skinCol,
                height: 1.78f,
                goldAccents: arch == CitizenArchetype.Zabita,
                backpackOrBeltColor: packCol,
                displayNameHint: displayName);
            if (hum == null) hum = ProceduralHumanoid.CloneVisible(template, parent);
            hum.name = $"DiverseCitizen_{serial:00}_{arch}_{displayName}";

            NpcSmartNavigation.SanitizePedestrianRouteToSidewalks(route);
            if (arch == CitizenArchetype.ChildPlay)
            {
                SnapPlayRouteToWalkableGround(route);
            }
            Vector3 startPos = route[0];
            if (route.Length > 1)
            {
                float u = (serial * 0.31f) % 1f;
                startPos = Vector3.Lerp(route[0], route[1], u);
            }
            startPos = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(startPos, 1.60f);
            hum.transform.position = startPos;

            float yaw = 0f;
            if (route.Length > 1)
            {
                Vector3 d = route[1] - route[0];
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) yaw = Quaternion.LookRotation(d.normalized, Vector3.up).eulerAngles.y;
            }
            hum.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            float heightScale = arch switch
            {
                CitizenArchetype.ChildPlay => UnityEngine.Random.Range(0.66f, 0.74f),
                CitizenArchetype.ChildWithParent => UnityEngine.Random.Range(0.63f, 0.70f),
                CitizenArchetype.Student => UnityEngine.Random.Range(0.86f, 0.94f),
                CitizenArchetype.ElderWoman => UnityEngine.Random.Range(0.88f, 0.94f),
                CitizenArchetype.ElderMan => UnityEngine.Random.Range(0.92f, 0.98f),
                CitizenArchetype.Mother => UnityEngine.Random.Range(0.91f, 0.97f),
                CitizenArchetype.Zabita => UnityEngine.Random.Range(1.01f, 1.06f),
                _ => UnityEngine.Random.Range(0.96f, 1.05f)
            };
            hum.transform.localScale = Vector3.one * heightScale;

            // Replace any stray colliders with a single accurate CapsuleCollider + kinematic Rigidbody + LivingNpcColliderBridge
            Collider[] oldCols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < oldCols.Length; c++) Destroy(oldCols[c]);

            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = isChild ? 0.28f : 0.30f;
            cap.height = 1.76f; // scaled automatically by root localScale!
            cap.center = new Vector3(0f, 0.88f, 0f);
            Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

            int listIdx = _citizens.Count;
            hum.gameObject.AddComponent<LivingNpcColliderBridge>().ConfigureDiverse(listIdx);

            // Attach distinctive role accessories (scarf, cap, broom, thermal box, hard hat; Child already has sculpted Blender backpack!)
            AttachArchetypeAccessories(hum, arch, accessoryVariant);

            hum.SetLocomotion(0f, true, 0f);

            string trigId = $"diverse_npc_{serial:00}";
            InteractableTrigger trig = hum.gameObject.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownCitizen, trigId, "ui.btn.chat", isChild ? 2.5f : 2.9f);
            trig.SetCustomPrompt($"Konuş: {displayName}", $"Talk: {displayName}");

            var citizen = new DiverseCitizen
            {
                InteractableId = trigId,
                Root = hum.gameObject,
                Rb = rb,
                Humanoid = hum,
                Archetype = arch,
                DisplayName = displayName,
                RoleTr = roleTr,
                RoleEn = roleEn,
                IsChild = isChild,
                IsAuthority = arch == CitizenArchetype.Zabita,
                IsFighter = arch == CitizenArchetype.Zabita || arch == CitizenArchetype.Worker || arch == CitizenArchetype.Father,
                HeightScale = heightScale,
                BubbleHeight = isChild ? 1.52f : 2.08f,
                Route = route,
                WaypointIdx = route.Length > 1 ? 1 : 0,
                Speed = speed,
                PlayActionTimer = UnityEngine.Random.Range(3.5f, 9.0f),
                LookRetarget = UnityEngine.Random.Range(2f, 5f),
                LinesTr = linesTr,
                LinesEn = linesEn,
                LastProgressPos = startPos
            };
            if (!isChild)
                citizen.Mind = new NpcDailyMind(hum.transform, rb, hum, displayName, Mathf.Min(speed, 1.5f), citizen.BubbleHeight,
                    elder: arch == CitizenArchetype.ElderMan || arch == CitizenArchetype.ElderWoman, greetOnly: arch == CitizenArchetype.Courier);

            _citizens.Add(citizen);
            return citizen;
        }

        private void ApplyArchetypeMaterials(ProceduralHumanoid hum, CitizenArchetype arch, int seed)
        {
            Material shirtMat = arch switch
            {
                CitizenArchetype.ChildPlay or CitizenArchetype.ChildWithParent => _kidShirtMats[seed % _kidShirtMats.Length],
                CitizenArchetype.Sweeper => _hiVisYellowMat,
                CitizenArchetype.Courier => (seed % 2 == 0) ? _hiVisOrangeMat : _adultShirtMats[6],
                CitizenArchetype.Zabita => _zabitaNavyMat,
                CitizenArchetype.Worker => _hiVisOrangeMat,
                _ => _adultShirtMats[seed % _adultShirtMats.Length]
            };

            Material pantsMat = arch == CitizenArchetype.Zabita
                ? _zabitaNavyMat
                : _pantsMats[(seed * 3 + 1) % _pantsMats.Length];

            Material hairMat = (arch == CitizenArchetype.ElderMan || arch == CitizenArchetype.ElderWoman)
                ? _silverHairMat
                : _hairMats[(seed * 5) % _hairMats.Length];

            Material skinMat = _skinMats[seed % _skinMats.Length];

            Renderer[] rends = hum.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                string rn = r.name.ToLowerInvariant();
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    string mn = mats[m] != null ? mats[m].name : string.Empty;
                    if (mn.Contains("MAT_Char_Shirt") || rn.Contains("chest") || rn.Contains("torso") || rn.Contains("shirt") || rn.Contains("upperarm"))
                    {
                        mats[m] = shirtMat;
                        changed = true;
                    }
                    else if (mn.Contains("MAT_Char_Pants") || rn.Contains("pelvis") || rn.Contains("thigh") || rn.Contains("shin"))
                    {
                        mats[m] = pantsMat;
                        changed = true;
                    }
                    else if (mn.Contains("MAT_Char_Hair") || rn.Contains("hair"))
                    {
                        mats[m] = hairMat;
                        changed = true;
                    }
                    else if (mn.Contains("MAT_Char_Skin"))
                    {
                        mats[m] = skinMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Color ExtractMatColor(Material m)
        {
            if (m == null) return new Color(0.28f, 0.42f, 0.58f);
            if (m.HasProperty(BaseColorId)) return m.GetColor(BaseColorId);
            if (m.HasProperty(ColorId)) return m.GetColor(ColorId);
            return new Color(0.28f, 0.42f, 0.58f);
        }

        private void AttachArchetypeAccessories(ProceduralHumanoid hum, CitizenArchetype arch, int variant)
        {
            Transform headTf = hum.HeadPivot ?? FindChildRecursive(hum.transform, "Head");
            Transform spineTf = FindChildRecursive(hum.transform, "Spine");
            Transform rElbowTf = FindChildRecursive(hum.transform, "R_Elbow");

            switch (arch)
            {
                case CitizenArchetype.ChildPlay:
                case CitizenArchetype.ChildWithParent:
                    // Sculpted Blender Character_Child already has a 3D hoodie & backpack baked into Part_Chest!
                    if (headTf != null && (variant % 3 == 1))
                    {
                        BuildBaseballCap(headTf, _backpackMats[(variant + 2) % _backpackMats.Length], _goldBadgeMat);
                    }
                    break;

                case CitizenArchetype.Mother:
                case CitizenArchetype.ElderWoman:
                    if (headTf != null)
                    {
                        BuildHeadscarf(headTf, _scarfMats[variant % _scarfMats.Length]);
                    }
                    break;

                case CitizenArchetype.ElderMan:
                    if (headTf != null)
                    {
                        BuildFlatCap(headTf, _tweedCapMat);
                        // Classic distinguished white mustache
                        CreateAccPart("Mustache", PrimitiveType.Cube, headTf,
                            new Vector3(0f, 0.056f, 0.118f), new Vector3(0.088f, 0.022f, 0.024f), _silverHairMat);
                    }
                    break;

                case CitizenArchetype.Student:
                    if (spineTf != null)
                    {
                        BuildSchoolBackpack(spineTf, _backpackMats[(variant + 1) % _backpackMats.Length], _darkVisorMat);
                    }
                    if (headTf != null && variant % 3 == 0)
                    {
                        BuildBaseballCap(headTf, _zabitaNavyMat, _reflectiveMat);
                    }
                    break;

                case CitizenArchetype.Sweeper:
                    if (spineTf != null)
                    {
                        BuildReflectiveVestStripes(spineTf, _reflectiveMat);
                    }
                    if (headTf != null)
                    {
                        BuildBaseballCap(headTf, _zabitaNavyMat, _hiVisYellowMat);
                    }
                    if (rElbowTf != null)
                    {
                        BuildStreetBroom(rElbowTf, _woodMat, _strawMat);
                    }
                    break;

                case CitizenArchetype.Courier:
                    if (spineTf != null)
                    {
                        BuildCourierThermalBox(spineTf, variant % 2 == 0 ? _hiVisOrangeMat : _adultShirtMats[6], _reflectiveMat);
                    }
                    if (headTf != null)
                    {
                        BuildBaseballCap(headTf, _darkVisorMat, _hiVisOrangeMat);
                    }
                    break;

                case CitizenArchetype.Zabita:
                    if (headTf != null)
                    {
                        BuildZabitaPeakedCap(headTf, _zabitaNavyMat, _darkVisorMat, _goldBadgeMat);
                    }
                    if (spineTf != null)
                    {
                        // Gold municipal badge on left chest
                        CreateAccPart("ZabitaBadge", PrimitiveType.Cube, spineTf,
                            new Vector3(-0.085f, 0.32f, 0.125f), new Vector3(0.048f, 0.056f, 0.016f), _goldBadgeMat);
                    }
                    break;

                case CitizenArchetype.Worker:
                    if (headTf != null)
                    {
                        BuildHardHat(headTf, _hardHatYellowMat);
                    }
                    if (spineTf != null)
                    {
                        BuildReflectiveVestStripes(spineTf, _reflectiveMat);
                    }
                    break;
            }
        }

        private static void BuildSchoolBackpack(Transform spineTf, Material bodyMat, Material trimMat)
        {
            GameObject bag = new GameObject("Acc_SchoolBackpack");
            bag.transform.SetParent(spineTf, false);
            bag.transform.localPosition = new Vector3(0f, 0.24f, -0.17f);
            CreateAccPart("Body", PrimitiveType.Cube, bag.transform, Vector3.zero, new Vector3(0.27f, 0.34f, 0.14f), bodyMat);
            CreateAccPart("Pocket", PrimitiveType.Cube, bag.transform, new Vector3(0f, -0.06f, -0.078f), new Vector3(0.21f, 0.15f, 0.04f), trimMat);
            CreateAccPart("TopHandle", PrimitiveType.Cube, bag.transform, new Vector3(0f, 0.185f, 0.01f), new Vector3(0.09f, 0.03f, 0.03f), trimMat);
        }

        private static void BuildCourierThermalBox(Transform spineTf, Material boxMat, Material stripeMat)
        {
            GameObject box = new GameObject("Acc_CourierBox");
            box.transform.SetParent(spineTf, false);
            box.transform.localPosition = new Vector3(0f, 0.28f, -0.27f);
            CreateAccPart("ThermalCube", PrimitiveType.Cube, box.transform, Vector3.zero, new Vector3(0.38f, 0.40f, 0.32f), boxMat);
            CreateAccPart("ReflectStripe", PrimitiveType.Cube, box.transform, new Vector3(0f, 0.08f, -0.164f), new Vector3(0.34f, 0.06f, 0.014f), stripeMat);
            CreateAccPart("TopLid", PrimitiveType.Cube, box.transform, new Vector3(0f, 0.21f, 0f), new Vector3(0.40f, 0.03f, 0.34f), stripeMat);
        }

        private static void BuildReflectiveVestStripes(Transform spineTf, Material reflectiveMat)
        {
            CreateAccPart("HiVisBandFront", PrimitiveType.Cube, spineTf, new Vector3(0f, 0.18f, 0.122f), new Vector3(0.32f, 0.042f, 0.016f), reflectiveMat);
            CreateAccPart("HiVisBandBack", PrimitiveType.Cube, spineTf, new Vector3(0f, 0.18f, -0.122f), new Vector3(0.32f, 0.042f, 0.016f), reflectiveMat);
            CreateAccPart("HiVisBandUpper", PrimitiveType.Cube, spineTf, new Vector3(0f, 0.29f, 0.126f), new Vector3(0.35f, 0.036f, 0.016f), reflectiveMat);
        }

        private static void BuildBaseballCap(Transform headTf, Material capMat, Material accentMat)
        {
            GameObject cap = new GameObject("Acc_BaseballCap");
            cap.transform.SetParent(headTf, false);
            cap.transform.localPosition = new Vector3(0f, 0.175f, 0.008f);
            cap.transform.localRotation = Quaternion.Euler(-5f, 0f, 0f);
            CreateAccPart("Crown", PrimitiveType.Sphere, cap.transform, new Vector3(0f, 0.010f, -0.012f), new Vector3(0.246f, 0.142f, 0.250f), capMat);
            CreateAccPart("Visor", PrimitiveType.Cube, cap.transform, new Vector3(0f, -0.014f, 0.138f), new Vector3(0.188f, 0.014f, 0.112f), capMat, Quaternion.Euler(10f, 0f, 0f));
            CreateAccPart("Button", PrimitiveType.Sphere, cap.transform, new Vector3(0f, 0.080f, -0.012f), new Vector3(0.026f, 0.014f, 0.026f), accentMat);
        }

        private static void BuildHeadscarf(Transform headTf, Material scarfMat)
        {
            GameObject scarf = new GameObject("Acc_Headscarf");
            scarf.transform.SetParent(headTf, false);
            scarf.transform.localPosition = Vector3.zero;
            // Smooth silk dome covering crown & hair neatly while keeping face fully clear
            CreateAccPart("CrownWrap", PrimitiveType.Sphere, scarf.transform, new Vector3(0f, 0.135f, -0.022f), new Vector3(0.262f, 0.228f, 0.266f), scarfMat);
            CreateAccPart("SideL", PrimitiveType.Cube, scarf.transform, new Vector3(-0.116f, 0.052f, -0.018f), new Vector3(0.042f, 0.155f, 0.165f), scarfMat);
            CreateAccPart("SideR", PrimitiveType.Cube, scarf.transform, new Vector3( 0.116f, 0.052f, -0.018f), new Vector3(0.042f, 0.155f, 0.165f), scarfMat);
            CreateAccPart("NeckShawl", PrimitiveType.Cylinder, scarf.transform, new Vector3(0f, -0.032f, -0.016f), new Vector3(0.225f, 0.052f, 0.215f), scarfMat);
        }

        private static void BuildFlatCap(Transform headTf, Material tweedMat)
        {
            GameObject cap = new GameObject("Acc_FlatCap");
            cap.transform.SetParent(headTf, false);
            cap.transform.localPosition = new Vector3(0f, 0.182f, 0.014f);
            CreateAccPart("Top", PrimitiveType.Sphere, cap.transform, new Vector3(0f, 0.004f, -0.005f), new Vector3(0.258f, 0.095f, 0.278f), tweedMat);
            CreateAccPart("Brim", PrimitiveType.Cube, cap.transform, new Vector3(0f, -0.020f, 0.134f), new Vector3(0.185f, 0.016f, 0.088f), tweedMat, Quaternion.Euler(8f, 0f, 0f));
        }

        private static void BuildHardHat(Transform headTf, Material yellowMat)
        {
            GameObject hat = new GameObject("Acc_HardHat");
            hat.transform.SetParent(headTf, false);
            hat.transform.localPosition = new Vector3(0f, 0.185f, 0.004f);
            CreateAccPart("Dome", PrimitiveType.Sphere, hat.transform, new Vector3(0f, 0.016f, -0.006f), new Vector3(0.268f, 0.165f, 0.276f), yellowMat);
            CreateAccPart("Brim", PrimitiveType.Cylinder, hat.transform, new Vector3(0f, -0.022f, 0.012f), new Vector3(0.295f, 0.012f, 0.315f), yellowMat);
            CreateAccPart("Ridge", PrimitiveType.Cube, hat.transform, new Vector3(0f, 0.085f, -0.004f), new Vector3(0.052f, 0.032f, 0.22f), yellowMat);
        }

        private static void BuildZabitaPeakedCap(Transform headTf, Material navyMat, Material visorMat, Material goldMat)
        {
            GameObject cap = new GameObject("Acc_ZabitaCap");
            cap.transform.SetParent(headTf, false);
            cap.transform.localPosition = new Vector3(0f, 0.184f, 0.010f);
            CreateAccPart("Band", PrimitiveType.Cylinder, cap.transform, new Vector3(0f, 0.006f, -0.008f), new Vector3(0.244f, 0.044f, 0.248f), navyMat);
            CreateAccPart("Crown", PrimitiveType.Cylinder, cap.transform, new Vector3(0f, 0.056f, -0.004f), new Vector3(0.272f, 0.032f, 0.276f), navyMat);
            CreateAccPart("Visor", PrimitiveType.Cube, cap.transform, new Vector3(0f, -0.022f, 0.138f), new Vector3(0.195f, 0.014f, 0.105f), visorMat, Quaternion.Euler(12f, 0f, 0f));
            CreateAccPart("GoldEmblem", PrimitiveType.Cube, cap.transform, new Vector3(0f, 0.036f, 0.126f), new Vector3(0.044f, 0.044f, 0.016f), goldMat);
        }

        private static void BuildStreetBroom(Transform rElbowTf, Material woodMat, Material strawMat)
        {
            GameObject broom = new GameObject("Acc_StreetBroom");
            broom.transform.SetParent(rElbowTf, false);
            broom.transform.localPosition = new Vector3(0.035f, -0.25f, 0.055f);
            broom.transform.localRotation = Quaternion.Euler(24f, 0f, -6f);
            CreateAccPart("Handle", PrimitiveType.Cylinder, broom.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.032f, 0.68f, 0.032f), woodMat);
            CreateAccPart("BristleHead", PrimitiveType.Cube, broom.transform, new Vector3(0f, -0.62f, 0f), new Vector3(0.30f, 0.12f, 0.08f), strawMat);
        }

        private static void CreateAccPart(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == targetName) return c;
                Transform found = FindChildRecursive(c, targetName);
                if (found != null) return found;
            }
            return null;
        }

        // =====================================================================
        // UPDATE LOOP — 3-TIER DISTANCE LOD + REALISTIC ARCHETYPE AI
        // =====================================================================
        // Keep the original list stable for interaction IDs, families and staggered updates.
        private readonly List<(int index, float distanceSq, float priority)> _nearby = new(128);
        private static readonly System.Comparison<(int index, float distanceSq, float priority)> ByPriority =
            (a, b) => a.priority != b.priority ? a.priority.CompareTo(b.priority) : a.index.CompareTo(b.index);

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _citizens.Count == 0) return;
            if (_globalBubbleCooldown > 0f) _globalBubbleCooldown -= dt;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 focusPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            Vector3 view = mode != null ? mode.ViewFocus : focusPos;
            bool isRaining = NeighborhoodWeatherSystem.Instance != null &&
                             NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;
            bool en = LocalizationService.IsEnglish;

            _lodFrameBucket = (_lodFrameBucket + 1) & 3;
            bool isLowMob = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            float cullR = isLowMob ? 54f : 76f;
            float nearR = isLowMob ? 24f : 32f;
            float cullDistSq = cullR * cullR;
            float nearDistSq = nearR * nearR;
            int maxActive = isLowMob ? 12 : 26;
            _nearby.Clear();
            int activeCount = 0;
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;

            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null) continue;

                Vector3 pos = c.Root.transform.position;
                float dx = pos.x - view.x;
                float dz = pos.z - view.z;
                float distSq = dx * dx + dz * dz;

                if (distSq > cullDistSq)
                {
                    if (c.Root.activeSelf)
                    {
                        c.Mind?.Cancel();
                        c.Root.SetActive(false);
                    }
                    continue;
                }
                if (!c.Root.activeSelf && AtHome(c, i, hour)) continue;
                // A small preference for visible actors prevents swapping at the budget boundary.
                float priority = distSq <= 18f * 18f ? 0f : distSq * (c.Root.activeSelf ? .85f : 1f);
                _nearby.Add((i, distSq, priority));
            }

            _nearby.Sort(ByPriority);
            foreach (var candidate in _nearby)
            {
                int i = candidate.index;
                float distSq = candidate.distanceSq;
                DiverseCitizen c = _citizens[i];
                if (activeCount >= maxActive && distSq > 18f * 18f)
                {
                    if (c.Root.activeSelf)
                    {
                        c.Mind?.Cancel();
                        c.Root.SetActive(false);
                    }
                    continue;
                }
                if (!c.Root.activeSelf) c.Root.SetActive(true);
                Vector3 pos = c.Root.transform.position;
                activeCount++;

                // Tier 2: Mid-range throttle (44..98m) — update 1/4th per frame with 4x dt
                float stepDt = dt;
                if (distSq > nearDistSq)
                {
                    if ((i & 3) != _lodFrameBucket) continue;
                    stepDt = Mathf.Min(dt * 4f, 0.14f);
                }

                Vector3 toPlayer = pos - focusPos;
                toPlayer.y = 0f;
                UpdateSingleCitizen(c, stepDt, focusPos, toPlayer.sqrMagnitude, isRaining, en);
            }
        }

        private void UpdateSingleCitizen(DiverseCitizen c, float dt, Vector3 focusPos, float distSq, bool isRaining, bool en)
        {
            Transform tr = c.Root.transform;
            if (c.HitCooldown > 0f) c.HitCooldown -= dt;
            if (c.BumpCooldown > 0f) c.BumpCooldown -= dt;
            if (c.VehicleHitCooldown > 0f) c.VehicleHitCooldown -= dt;
            if (c.CarDodgeCooldown > 0f) c.CarDodgeCooldown -= dt;
            if (c.EventReactCooldown > 0f) c.EventReactCooldown -= dt;
            if (c.GreetingCooldown > 0f) c.GreetingCooldown -= dt;
            if (c.TalkTimer > 0f) c.TalkTimer -= dt;
            if (c.PunchCooldown > 0f) c.PunchCooldown -= dt;

            if (c.Mind != null)
            {
                if (c.IsAirborne || c.KnockdownTimer > 0f || c.SidestepTimer > 0f || c.FleeTimer > 0f || c.FightTimer > 0f || c.StumbleVel.sqrMagnitude > 0.04f) c.Mind.Cancel();
                else if (c.Mind.Seated && c.Mind.Tick(dt, focusPos, distSq, isRaining)) return;
            }

            // 1. Airborne / knockdown recovery (adults only — children never get ragdolled!)
            if (c.IsAirborne)
            {
                c.AirVel.y -= 18.5f * dt;
                Vector3 next = tr.position + c.AirVel * dt;
                float groundY = SampleGroundY(next,tr);
                if (next.y <= groundY)
                {
                    next.y = groundY;
                    c.IsAirborne = false;
                    c.AirVel = Vector3.zero;
                }
                tr.position = next;
                c.Humanoid?.SetLocomotion(0f, !c.IsAirborne, c.AirVel.y);
                return;
            }

            if (c.KnockdownTimer > 0f)
            {
                c.KnockdownTimer -= dt;
                if (c.StumbleVel.sqrMagnitude > 0.02f)
                {
                    Vector3 dummy = tr.forward;
                    NpcSmartNavigation.MoveActorSafely(tr, c.Rb, c.StumbleVel * dt, ref dummy, false, 0.28f, urgent: true);
                    c.StumbleVel = Vector3.MoveTowards(c.StumbleVel, Vector3.zero, 12f * dt);
                }
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                if (c.KnockdownTimer <= 0f && c.IsKnockedOut)
                {
                    c.IsKnockedOut = false;
                    c.Health = c.MaxHealth > 0f ? c.MaxHealth : 100f;
                    c.FightTimer = 0f;
                    c.PendingPunchTimer = 0f;
                    NpcSpeechBubbleManager.Say(tr, c.DisplayName,
                        en ? "😵 Ugh... my head is spinning..." : "😵 Ah başım... yeni ayıldım...", 2.8f, NpcBubbleMood.Alert, c.BubbleHeight);
                }
                return;
            }

            if (c.StumbleVel.sqrMagnitude > 0.04f)
            {
                Vector3 dummy = tr.forward;
                NpcSmartNavigation.MoveActorSafely(tr, c.Rb, c.StumbleVel * dt, ref dummy, false, 0.28f, urgent: true);
                c.StumbleVel = Vector3.MoveTowards(c.StumbleVel, Vector3.zero, 11f * dt);
            }

            bool onRoadway = NpcSmartNavigation.IsOnVehicleRoadway(tr.position, out Vector3 roadToCurbDir, out _);
            if (onRoadway && c.PauseTimer > 0f)
            {
                // Never pause/loiter in the middle of an asphalt roadway!
                c.PauseTimer = 0f;
            }

            // 2. Approaching car/bike/traffic proactive sidestep (extra alert for children & families!)
            if (distSq < 46f * 46f && c.CarDodgeCooldown <= 0f && c.SidestepTimer <= 0f)
            {
                ApproachingVehicleInfo threat = NpcSmartNavigation.DetectApproachingVehicle(tr.position, tr.forward);
                if (threat.Detected)
                {
                    float side = threat.LateralOffset >= 0f ? 1f : -1f;
                    c.SidestepDir = onRoadway ? roadToCurbDir : (threat.VehicleRight * side);
                    c.SidestepDuration = (threat.Urgent || onRoadway) ? 1.05f : 0.78f;
                    c.SidestepTimer = c.SidestepDuration;
                    c.SidestepPeakSpeed = (threat.Urgent || onRoadway) ? 3.85f : 2.65f;
                    c.CarDodgeCooldown = onRoadway ? 0.65f : 1.35f;
                    c.Humanoid?.PlayStartled(c.SidestepDuration, threat.VehiclePos);
                    if (_globalBubbleCooldown <= 0f && distSq < 18f * 18f)
                    {
                        _globalBubbleCooldown = 2.8f;
                        string warn = c.IsChild
                            ? (en ? "Whoa! Car coming!" : "Aa! Araba geliyor, kaç!")
                            : (c.Archetype == CitizenArchetype.Mother || c.Archetype == CitizenArchetype.Father
                                ? (en ? "Hold my hand, watch the car!" : "Elimi tut yavrum, araba geçiyor!")
                                : (en ? "Watch out!" : "Dikkat et komşu!"));
                        NpcSpeechBubbleManager.Say(tr, c.DisplayName, warn, 2.2f, NpcBubbleMood.Alert, c.BubbleHeight);
                    }
                }
            }

            if (c.SidestepTimer > 0f)
            {
                c.SidestepTimer -= dt;
                float frac = Mathf.Clamp01(c.SidestepTimer / Mathf.Max(0.1f, c.SidestepDuration));
                float spd = c.SidestepPeakSpeed * Mathf.Sin(frac * Mathf.PI);
                Vector3 stepDir = c.SidestepDir;
                bool moved = NpcSmartNavigation.MoveActorSafely(tr, c.Rb, stepDir * (spd * dt), ref stepDir, false, c.IsChild ? 0.24f : 0.30f, urgent: true);
                if (moved && stepDir.sqrMagnitude > 0.01f)
                {
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(stepDir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                }
                if (!moved) NpcPathPlanner.ResetMotion(tr);
                c.Humanoid?.SetLocomotion(moved ? NpcPathPlanner.ShownSpeed(tr, spd, dt) : 0f, true, 0f, stepDir);
                return;
            }

            // 3. Flee behavior (after disturbance or child safety dash)
            if (c.FleeTimer > 0f)
            {
                c.FleeTimer -= dt;
                float fleeSpeed = c.IsChild ? 3.55f : 3.95f;
                if (c.ParentPartner?.Root != null && c.ParentPartner.Root.activeInHierarchy &&
                    c.ParentPartner.FleeTimer > 0f)
                {
                    // Follow the fleeing adult without cutting back through the source of danger.
                    Vector3 towardParent = c.ParentPartner.Root.transform.position - tr.position;
                    towardParent.y = 0f;
                    if (Vector3.Dot(towardParent, c.FleeDir) >= 0f && towardParent.sqrMagnitude > 2.25f)
                    {
                        c.FleeDir = towardParent.normalized;
                        fleeSpeed = 4.35f;
                    }
                }
                Vector3 dir = NpcSmartNavigation.ComputeSmartSteering(tr, c.FleeDir, 2.0f, c.IsChild ? 0.24f : 0.30f, avoidPlayer: false);
                bool moved = NpcSmartNavigation.MoveActorSafely(tr, c.Rb, dir * (fleeSpeed * dt), ref c.FleeDir, true, c.IsChild ? 0.24f : 0.30f, urgent: true);
                if (moved)
                {
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-11f * dt));
                    c.Humanoid?.SetLocomotion(NpcPathPlanner.ShownSpeed(tr, fleeSpeed, dt), true, 0f, dir);
                }
                else
                {
                    NpcPathPlanner.ResetMotion(tr);
                    c.Humanoid?.SetLocomotion(0f, true, 0f);
                }
                return;
            }

            // 4. Zabıta / Protective Adult Retaliation Combat (never children or elders!)
            if (c.FightTimer > 0f && !c.IsChild && c.Archetype != CitizenArchetype.ElderMan && c.Archetype != CitizenArchetype.ElderWoman)
            {
                UpdateCitizenCombat(c, dt, focusPos, en);
                return;
            }

            bool waiting = DynamicStreetEventManager.Instance != null && DynamicStreetEventManager.Instance.WaitingForBag(tr);
            if (!onRoadway && (waiting || Time.time < c.WatchUntil))
            {
                Vector3 target = waiting ? focusPos : c.WatchPoint;
                Vector3 toward = target - tr.position;
                toward.y = 0f;
                if (toward.sqrMagnitude > .01f)
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(toward), 1f - Mathf.Exp(-5f * dt));
                NpcPathPlanner.ResetMotion(tr);
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                c.Humanoid?.SetLookAtPoint(true, target + Vector3.up * 1.3f);
                return;
            }

            if (c.Mind != null)
            {
                if (onRoadway || c.PauseTimer > 4.8f || Time.time < c.AlertUntil) c.Mind.Cancel();
                else if (c.Mind.Tick(dt, focusPos, distSq, isRaining)) return;
            }

            // 5. Pause / chatting / sweeping / kid cheer moments
            if (c.PauseTimer > 0f)
            {
                c.PauseTimer -= dt;
                NpcPathPlanner.ResetMotion(tr);
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                if (c.Archetype == CitizenArchetype.Sweeper && c.Humanoid != null && distSq < 30f * 30f)
                {
                    // The broom is for sweeping, not for leaning on.
                    c.Sweeping = c.PauseTimer > 0.25f;
                    float swing = Mathf.Sin(Time.time * 3.2f);
                    Vector3 right = tr.position + (tr.forward * 0.40f + tr.right * (0.14f + swing * 0.20f) + Vector3.up * 0.92f) * c.HeightScale;
                    Vector3 left = tr.position + (tr.forward * 0.30f + tr.right * (0.02f + swing * 0.10f) + Vector3.up * 1.14f) * c.HeightScale;
                    if (c.Sweeping) c.Humanoid.SetDualHandAction(true, left, right, 0.9f, 1f, 13f, 14f, 0f);
                    else c.Humanoid.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                    c.Humanoid.SetLookAtPoint(c.Sweeping, tr.position + tr.forward * 1.2f);
                    return;
                }
                if (distSq < 9f * 9f)
                {
                    c.Humanoid?.SetLookAtPoint(true, focusPos + Vector3.up * 1.45f);
                }
                return;
            }

            if (c.Sweeping)
            {
                c.Sweeping = false;
                c.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
            }

            // 6. Determine current movement goal based on Archetype!
            Vector3 goalPos = ResolveArchetypeGoal(c, dt, focusPos, isRaining, en, out float targetSpeed);
            Vector3 toGoal = goalPos - tr.position;
            toGoal.y = 0f;
            float remainDist = toGoal.magnitude;

            float arrivalDist = c.Archetype == CitizenArchetype.ChildWithParent ? 0.55f : 1.05f;
            if (remainDist <= arrivalDist)
            {
                HandleGoalReached(c, dt, focusPos, distSq, isRaining, en);
                return;
            }

            Vector3 desiredDir = toGoal / remainDist;
            NpcWay way = NpcPathPlanner.Steer(tr, goalPos, out Vector3 steerDir);
            if (way != NpcWay.Go)
            {
                NpcPathPlanner.ResetMotion(tr);
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                if (way == NpcWay.Blocked && c.Archetype != CitizenArchetype.ChildWithParent && !c.RainShieldActive && c.Route != null && c.Route.Length > 1)
                {
                    if (c.Archetype == CitizenArchetype.ChildPlay)
                    {
                        int cur = c.WaypointIdx % c.Route.Length;
                        if (NpcPathPlanner.NearestFree(c.Route[cur], 3.6f, out Vector3 clearSpot))
                        {
                            c.Route[cur] = clearSpot;
                        }
                    }
                    c.WaypointIdx = (c.WaypointIdx + 1) % c.Route.Length;
                    c.PauseTimer = 0.6f;
                }
                return;
            }

            // Speed adjustment for rain hurrying, brisk street crossing, or parent catching-up
            if (onRoadway)
            {
                targetSpeed *= 1.38f;
            }
            else if (isRaining && !c.RainShieldActive && !c.IsChild)
            {
                targetSpeed *= 1.24f;
            }

            Vector3 persistent = desiredDir;
            bool advanced = NpcSmartNavigation.MoveActorSafely(
                tr, c.Rb, steerDir * (targetSpeed * dt), ref persistent, false,
                bodyRadius: c.IsChild ? 0.23f : 0.30f,
                lowHeight: c.IsChild ? 0.32f : 0.44f,
                highHeight: c.IsChild ? 0.78f : 1.05f);

            if (!advanced)
            {
                NpcPathPlanner.ResetMotion(tr);
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                return;
            }

            // Ground height alignment (critical for elevated hills like Turgut Reis / Aydos Castle!)
            float gY = SampleGroundY(tr.position,tr);
            Vector3 pNow = tr.position;
            pNow.y = Mathf.Lerp(pNow.y, gY, 1f - Mathf.Exp(-14f * dt));
            tr.position = pNow;

            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(steerDir, Vector3.up), 1f - Mathf.Exp(-8.5f * dt));
            c.Humanoid?.SetLocomotion(NpcPathPlanner.ShownSpeed(tr, targetSpeed, dt), true, 0f, steerDir);

            // Friendly close-range greeting & playful kid antics!
            UpdateProximityRealism(c, dt, focusPos, distSq, en);
        }

        private Vector3 ResolveArchetypeGoal(DiverseCitizen c, float dt, Vector3 focusPos, bool isRaining, bool en, out float targetSpeed)
        {
            targetSpeed = c.Speed;

            // Rain shelter seeking for non-rain-working citizens
            if (isRaining && c.Archetype != CitizenArchetype.Zabita && c.Archetype != CitizenArchetype.Courier &&
                NpcSmartNavigation.TryFindNearestRainShelter(c.Root.transform.position, 28f, out Vector3 shelter))
            {
                c.RainShieldActive = true;
                targetSpeed = c.Speed * 1.25f;
                return shelter;
            }
            c.RainShieldActive = false;

            // Family Child walks right beside their Mother / Father!
            if (c.Archetype == CitizenArchetype.ChildWithParent && c.ParentPartner != null && c.ParentPartner.Root != null)
            {
                Transform pt = c.ParentPartner.Root.transform;
                Vector3 desired = pt.position + pt.right * (0.70f * c.PartnerSideSign) - pt.forward * 0.14f;
                float gap = Vector3.Distance(c.Root.transform.position, desired);
                targetSpeed = gap > 2.2f ? 2.85f : (gap > 1.0f ? 1.85f : 1.48f);
                return desired;
            }

            // Playful kids chase tag buddy occasionally!
            if (c.Archetype == CitizenArchetype.ChildPlay && c.TagPartner != null && c.TagPartner.Root != null)
            {
                c.PlayActionTimer -= dt;
                if (c.PlayActionTimer <= 0f)
                {
                    c.PlayActionTimer = UnityEngine.Random.Range(5.5f, 10.5f);
                    // Brief cheerful hop or wave while playing!
                    c.Humanoid?.PlaySportAnim(SportAnimKind.VictoryJump, 0.68f);
                    c.PauseTimer = 0.72f;
                }
            }

            if (c.Route == null || c.Route.Length == 0) return c.Root.transform.position;
            return c.Route[c.WaypointIdx % c.Route.Length];
        }

        private void HandleGoalReached(DiverseCitizen c, float dt, Vector3 focusPos, float distSq, bool isRaining, bool en)
        {
            if (c.RainShieldActive)
            {
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                return;
            }

            if (c.Archetype == CitizenArchetype.ChildWithParent)
            {
                if (c.ParentPartner != null && c.ParentPartner.Root != null)
                {
                    c.Root.transform.rotation = Quaternion.Slerp(
                        c.Root.transform.rotation, c.ParentPartner.Root.transform.rotation, 1f - Mathf.Exp(-7f * dt));
                }
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                return;
            }

            if (c.Route != null && c.Route.Length > 1)
            {
                c.WaypointIdx = (c.WaypointIdx + 1) % c.Route.Length;
            }

            // Archetype-specific natural micro-pauses (brief so sidewalks stay lively & active)
            c.PauseTimer = c.Archetype switch
            {
                CitizenArchetype.ElderMan or CitizenArchetype.ElderWoman => UnityEngine.Random.Range(1.2f, 2.6f),
                CitizenArchetype.Sweeper => UnityEngine.Random.Range(1.2f, 2.4f),
                CitizenArchetype.ChildPlay => UnityEngine.Random.Range(0.3f, 0.9f),
                CitizenArchetype.Zabita => UnityEngine.Random.Range(1.0f, 2.2f),
                CitizenArchetype.Courier => UnityEngine.Random.Range(0.25f, 0.7f),
                _ => UnityEngine.Random.Range(0.45f, 1.35f)
            };

            if (c.Archetype == CitizenArchetype.ChildPlay && distSq < 25f * 25f)
            {
                c.Humanoid?.PlayWave();
            }
            c.Humanoid?.SetLocomotion(0f, true, 0f);
        }

        private static NpcSpeakerRole DialogueRoleOf(DiverseCitizen c)
        {
            switch (c.Archetype)
            {
                case CitizenArchetype.ChildPlay:
                case CitizenArchetype.ChildWithParent: return NpcSpeakerRole.Child;
                case CitizenArchetype.Mother:
                case CitizenArchetype.Father: return NpcSpeakerRole.Parent;
                case CitizenArchetype.ElderMan:
                case CitizenArchetype.ElderWoman: return NpcSpeakerRole.Elder;
                case CitizenArchetype.Student: return NpcSpeakerRole.Student;
                case CitizenArchetype.Sweeper: return NpcSpeakerRole.Sweeper;
                case CitizenArchetype.Courier: return NpcSpeakerRole.Courier;
                case CitizenArchetype.Zabita: return NpcSpeakerRole.Authority;
                case CitizenArchetype.Worker: return NpcSpeakerRole.Worker;
                default: return NpcSpeakerRole.Generic;
            }
        }

        private void UpdateProximityRealism(DiverseCitizen c, float dt, Vector3 focusPos, float distSq, bool en)
        {
            if (distSq < 9.5f * 9.5f && Time.time >= c.NextSightCheck)
            {
                c.NextSightCheck = Time.time + .25f;
                Transform body = c.Root.transform;
                Vector3 delta = focusPos - body.position;
                c.CanSeePlayer = Mathf.Abs(delta.y) < 2f &&
                    (distSq < 2.25f || Vector3.Dot(body.forward, delta) > 0f) &&
                    NpcPathPlanner.LineFree(body, body.position, focusPos, out _);
            }
            if (distSq < 9.5f * 9.5f && c.CanSeePlayer)
            {
                if (c.Mind == null || !c.Mind.Looking) c.Humanoid?.SetLookAtPoint(true, focusPos + Vector3.up * 1.42f);

                if (distSq < 5.5f * 5.5f && c.GreetingCooldown <= 0f && _globalBubbleCooldown <= 0f)
                {
                    if (Time.time < c.AlertUntil) return;
                    if (Time.time < c.RememberUntil && c.RememberedDeed != null)
                    {
                        string thanks = c.RememberedDeed switch
                        {
                            nameof(StreetEventKind.LostLuggage) => en ? "Good thing you found that suitcase!" : "İyi ki o valizi buldun!",
                            nameof(StreetEventKind.LostCatRescue) => en ? "That cat is finally home!" : "Kedi de sonunda evine kavuştu!",
                            nameof(StreetEventKind.UrgentPharmacy) => en ? "You got the medicine there in time!" : "İlacı tam vaktinde yetiştirdin!",
                            nameof(StreetEventKind.StrandedDriver) => en ? "That driver would still be stuck without you." : "Sen olmasan o araba hâlâ yoldaydı.",
                            _ => en ? "I saw you help our neighbor. Thanks!" : "Komşuya yardım ettiğini gördüm. Sağ ol!"
                        };
                        c.RememberedDeed = null;
                        c.GreetingCooldown = 28f;
                        _globalBubbleCooldown = 4.2f;
                        c.Humanoid?.PlayWave();
                        NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName, thanks, 3f, NpcBubbleMood.Friendly, c.BubbleHeight);
                        return;
                    }
                    // Context + memory aware: time, weather, player state, archetype, place, acquaintance, own lines.
                    if (!NpcDialogueBrain.TryPickGreeting(c.Root.transform, DialogueRoleOf(c), en, c.LinesTr, c.LinesEn, 0,
                            out string line, out NpcBubbleMood mood))
                    {
                        c.GreetingCooldown = UnityEngine.Random.Range(2.5f, 4.5f); // neighbour mid-sentence → retry soon
                        return;
                    }
                    c.GreetingCooldown = UnityEngine.Random.Range(16f, 28f);
                    _globalBubbleCooldown = 4.2f;

                    NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName, line, 3.2f, mood, c.BubbleHeight);
                    c.Humanoid?.SetTalking(true, 2.8f);
                    if (c.IsChild || c.Archetype == CitizenArchetype.ElderMan || c.Archetype == CitizenArchetype.ElderWoman)
                    {
                        c.Humanoid?.PlayWave();
                    }
                }
            }
            else if (c.Mind == null || !c.Mind.Looking)
            {
                c.Humanoid?.SetLookAtPoint(false, Vector3.zero);
            }
        }

        /// <summary>Children, parents and the old are at home at night. Only decided while the body is out of sight.</summary>
        private static bool AtHome(DiverseCitizen c, int index, float hour)
        {
            if (hour > 6.5f && hour < 20.5f) return false;
            bool deepNight = hour > 22.5f || hour < 6f;
            switch (c.Archetype)
            {
                case CitizenArchetype.ChildPlay:
                case CitizenArchetype.ChildWithParent:
                case CitizenArchetype.Mother:
                case CitizenArchetype.Father: return deepNight || hour > 21f;
                case CitizenArchetype.ElderMan:
                case CitizenArchetype.ElderWoman:
                case CitizenArchetype.Courier: return deepNight;
                case CitizenArchetype.Zabita: return false;
                default: return deepNight && index % 3 != 0;
            }
        }

        private void UpdateCitizenCombat(DiverseCitizen c, float dt, Vector3 focusPos, bool en)
        {
            c.FightTimer -= dt;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.CurrentMode != ControlMode.OnFoot ||
                (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut))
            {
                c.FightTimer = 0f;
                return;
            }

            Vector3 toPlayer = focusPos - c.Root.transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (dist > 24f)
            {
                c.FightTimer = 0f;
                return;
            }

            Vector3 dir = dist > 0.05f ? toPlayer / dist : c.Root.transform.forward;
            c.Root.transform.rotation = Quaternion.Slerp(c.Root.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-12f * dt));

            if (c.PendingPunchTimer > 0f)
            {
                c.PendingPunchTimer -= dt;
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                if (c.PendingPunchTimer <= 0f && dist <= 1.85f)
                {
                    PlayerNeedsController.Instance?.TakeDamage(
                        c.IsAuthority ? 14f : 9f,
                        c.Root.transform.position,
                        c.DisplayName,
                        heavyHit: c.IsAuthority);
                }
                return;
            }

            if (dist > 1.42f)
            {
                float chaseSpd = c.IsAuthority ? 4.25f : 3.75f;
                Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(c.Root.transform, dir, 1.8f, 0.30f, avoidPlayer: false);
                Vector3 persistent = steer;
                bool chaseMoved = NpcSmartNavigation.MoveActorSafely(c.Root.transform, c.Rb, steer * (chaseSpd * dt), ref persistent, false, 0.30f, urgent: true);
                if (!chaseMoved) NpcPathPlanner.ResetMotion(c.Root.transform);
                c.Humanoid?.SetLocomotion(chaseMoved ? NpcPathPlanner.ShownSpeed(c.Root.transform, chaseSpd, dt) : 0f, true, 0f, steer);
            }
            else
            {
                c.Humanoid?.SetLocomotion(0f, true, 0f);
                if (c.PunchCooldown <= 0f)
                {
                    c.PunchCooldown = c.IsAuthority ? 1.15f : 1.45f;
                    c.PendingPunchTimer = 0.22f;
                    c.Humanoid?.PlayPunch();
                }
            }
        }

        private static readonly RaycastHit[] GroundHits = new RaycastHit[12];
        private static readonly Collider[] PlayGoalOverlaps = new Collider[12];

        /// <summary>Ensures every playground waypoint stands on clear walkable ground away from benches, fountains, and posts.</summary>
        private static void SnapPlayRouteToWalkableGround(Vector3[] route)
        {
            if (route == null) return;
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 wp = route[i];
                float gy = SampleGroundY(wp, null);
                wp.y = gy;
                int hits = Physics.OverlapSphereNonAlloc(
                    wp + Vector3.up * 0.56f, 0.52f, PlayGoalOverlaps,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int h = 0; h < hits; h++)
                {
                    Collider col = PlayGoalOverlaps[h];
                    if (col == null || NpcSmartNavigation.IsPerson(col)) continue;
                    if (col.bounds.max.y <= wp.y + 0.12f) continue; // walkable ground slab
                    blocked = true;
                    break;
                }
                if (blocked && NpcPathPlanner.NearestFree(wp, 3.6f, out Vector3 clear))
                {
                    wp = clear;
                }
                route[i] = wp;
            }
        }

        private static float SampleGroundY(Vector3 pos, Transform actor)
        {
            // Never climb the pedestrian's own head or another moving actor.
            int count = Physics.RaycastNonAlloc(pos + Vector3.up * 1.8f, Vector3.down,
                GroundHits, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            float floor = .06f;
            for (int i = 0; i < count; i++)
            {
                var hit = GroundHits[i];
                if (hit.distance >= nearest || hit.normal.y <= .65f || (actor != null && hit.transform.IsChildOf(actor))) continue;
                if (hit.rigidbody && hit.rigidbody.TryGetComponent<ProceduralHumanoid>(out _)) continue;
                if (hit.collider is CharacterController) continue;
                nearest = hit.distance;
                floor = hit.point.y + .02f;
            }
            return floor;
        }

        // =====================================================================
        // COLLISION, INTERACTION, COMBAT & STRICT CHILD PROTECTION HOOKS
        // =====================================================================
        private void HandleCitizenInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            if (!trig.InteractableId.StartsWith("diverse_npc_", StringComparison.Ordinal)) return;

            Vector3 playerPos = PlayerModeController.Instance != null ? PlayerModeController.Instance.ActiveWorldPosition : Vector3.zero;
            bool en = LocalizationService.IsEnglish;

            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (!string.Equals(c.InteractableId, trig.InteractableId, StringComparison.Ordinal)) continue;
                if (c.IsKnockedOut && c.KnockdownTimer > 0f)
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? $"😵 {c.DisplayName} is knocked out right now..."
                        : $"😵 {c.DisplayName} şu an baygın yatıyor...");
                    return;
                }

                c.Mind?.Interrupt();
                c.PauseTimer = Mathf.Max(c.PauseTimer, 5.0f);
                SmartNpcInteractionPanel.EnsureInstance().OpenForLivingNpc(
                    c.Root.transform, c.Humanoid, c.DisplayName, c.RoleTr, c.RoleEn,
                    c.LinesTr, playerPos, c.LinesEn, DialogueRoleOf(c));
                return;
            }
        }

        public static void CalmAllHostileCitizens()
        {
            if (Instance == null) return;
            for (int i = 0; i < Instance._citizens.Count; i++)
            {
                DiverseCitizen c = Instance._citizens[i];
                if (c == null) continue;
                c.FightTimer = 0f;
                c.PendingPunchTimer = 0f;
                c.FleeTimer = 0f;
                c.HitCount = 0;
            }
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            DiverseCitizen best = null;
            float maxR = radius + 0.55f;
            float bestSq = maxR * maxR;

            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null || !c.Root.activeInHierarchy || c.HitCooldown > 0f || c.KnockdownTimer > 0f) continue;

                Vector3 nPos = c.Root.transform.position;
                if (Mathf.Abs(nPos.y - attackerPos.y) > 1.85f) continue;
                Vector3 d = (nPos + Vector3.up * (c.IsChild ? 0.65f : 1.0f)) - strikeCenter;
                float dSq = d.sqrMagnitude;
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = c;
                }
            }

            if (best == null) return false;
            bool en = LocalizationService.IsEnglish;

            // STRICT CHILD PROTECTION: Kids NEVER take violence/ragdoll — they bolt to safety & trigger instant Zabıta penalty!
            if (best.IsChild)
            {
                best.HitCooldown = 2.0f;
                Vector3 away = best.Root.transform.position - attackerPos;
                away.y = 0f;
                best.FleeDir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                best.FleeTimer = 7.5f;
                best.Humanoid?.PlayStartled(0.85f, attackerPos);
                NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName,
                    en ? "Mom!! Help! Leave me alone!" : "Anne!! İmdat! Uzak dur benden!", 3.2f, NpcBubbleMood.Alert, best.BubbleHeight);

                NeighborhoodConsequenceSystem conseq = NeighborhoodConsequenceSystem.EnsureInstance();
                conseq.PlayZabitaWhistle(0.80f);
                conseq.ReportOffense(
                    NeighborhoodOffenseKind.AssaultStaffOrAuthority,
                    best.Root.transform.position,
                    en ? "Child Safety Violation" : "Çocuğu Korkutma Cezası",
                    repPenalty: 25,
                    immediateFineTl: 120,
                    heatDelta: 2.8f);

                // Alert nearby parent/Zabıta immediately!
                NpcWorldAwareness.NotifyViolence(best.Root.transform.position, attackerPos, null);
                if (best.ParentPartner != null && best.ParentPartner.Root != null)
                {
                    best.ParentPartner.FightTimer = 10f;
                    NpcSpeechBubbleManager.Say(best.ParentPartner.Root.transform, best.ParentPartner.DisplayName,
                        en ? "Stay away from my child!!" : "Çocuğumdan uzak dur!!", 3.2f, NpcBubbleMood.Alert, 2.08f);
                }
                return true;
            }

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f) knockDir = best.Root.transform.position - attackerPos;
            knockDir.y = 0f;
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            if (best.MaxHealth <= 0f)
            {
                best.MaxHealth = best.IsAuthority ? 130f : (best.IsFighter ? 120f : 100f);
                best.Health = best.MaxHealth;
            }

            best.HitCount++;
            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            best.Health = Mathf.Max(0f, best.Health - dmg);
            bool knockedOut = best.Health <= 0f;
            bool knockdown = knockedOut || comboStep >= 2 || best.HitCount >= 3;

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
                best.StumbleVel = knockDir * 7.4f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid?.PlayKnockdown(koDur);

                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.65f,
                    en ? "💫 KNOCKED OUT!" : "💫 BAYILDI!",
                    new Color(1.0f, 0.86f, 0.22f),
                    scale: 1.18f,
                    duration: 1.45f);
                GameFeelAudio.SpawnBurst(best.Root.transform.position + Vector3.up * 1.25f, new Color(1.0f, 0.88f, 0.26f), count: 14, spread: 0.65f);
                GameFeelAudio.TriggerHitstop(0.068f, slowScale: 0.18f);

                NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName,
                    en ? "😵 Ugh... lights out..." : "😵 Off... gözlerim karardı...", 3.4f, NpcBubbleMood.Alert, best.BubbleHeight);
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"💫 {best.DisplayName} was knocked out!"
                    : $"💫 {best.DisplayName} bayıldı!");
            }
            else if (knockdown)
            {
                best.HitCooldown = 0.85f;
                best.KnockdownTimer = 2.4f;
                best.HitCount = 0;
                best.StumbleVel = knockDir * 6.2f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid?.PlayKnockdown(2.4f);
            }
            else
            {
                best.HitCooldown = 0.25f;
                best.StumbleVel = knockDir * 3.8f;
                best.Humanoid?.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.55f,
                    $"-{Mathf.RoundToInt(dmg)}",
                    new Color(1.0f, 0.68f, 0.28f),
                    scale: 0.88f,
                    duration: 0.65f);
            }

            if (!knockedOut)
            {
                if (best.IsAuthority || best.IsFighter)
                {
                    best.FightTimer = 12f;
                    best.PunchCooldown = 0.55f;
                    if (best.IsAuthority) NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.75f);
                    NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName,
                        best.IsAuthority
                            ? (en ? "Assaulting a Municipal Officer?! Stop right there!" : "Zabıta memuruna saldırı ha?! Dur orada!")
                            : (en ? "Hey!! Who do you think you are?!" : "Hey!! Kime el kaldırıyorsun sen?!"),
                        3.0f, NpcBubbleMood.Alert, best.BubbleHeight);
                }
                else
                {
                    best.FleeTimer = 6.5f;
                    best.FleeDir = knockDir;
                    NpcSpeechBubbleManager.Say(best.Root.transform, best.DisplayName,
                        en ? "Help! Somebody call Zabıta!" : "İmdat! Zabıta çağırın!", 2.8f, NpcBubbleMood.Alert, best.BubbleHeight);
                }
            }

            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                best.IsAuthority ? NeighborhoodOffenseKind.AssaultStaffOrAuthority : NeighborhoodOffenseKind.AssaultCitizen,
                best.Root.transform.position,
                best.DisplayName,
                repPenalty: best.IsAuthority ? 22 : 14,
                immediateFineTl: best.IsAuthority ? 95 : 0,
                heatDelta: best.IsAuthority ? 2.2f : 1.15f);
            NpcWorldAwareness.NotifyViolence(best.Root.transform.position, attackerPos, null);
            return true;
        }

        public void OnDiverseNpcBumpedByPlayer(int idx, Vector3 playerPos, Vector3 playerVel)
        {
            if (idx < 0 || idx >= _citizens.Count) return;
            DiverseCitizen c = _citizens[idx];
            if (c == null || c.Root == null || c.BumpCooldown > 0f || c.KnockdownTimer > 0f || c.IsAirborne) return;
            c.BumpCooldown = 2.4f;

            Vector3 away = c.Root.transform.position - playerPos;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : c.Root.transform.right;
            c.StumbleVel = away * (c.IsChild ? 1.5f : 2.1f);
            c.PauseTimer = Mathf.Max(c.PauseTimer, 1.1f);
            c.Humanoid?.PlayStartled(0.60f, playerPos);

            bool en = LocalizationService.IsEnglish;
            NpcDialogueBrain.NoteHostility(c.Root.transform);
            string line;
            if (c.IsChild)
                line = en ? "Oops! Watch out!" : "Ayy, az kalsın çarpışıyorduk!";
            else if (c.IsAuthority)
                line = en ? "Easy citizen, watch your step." : "Yavaş ol komşu, dikkat et.";
            else if (!NpcDialogueBrain.TryPickAmbient(c.Root.transform, NpcAmbientKind.BumpedByPlayer, en, out line))
                line = en ? "Whoa, careful!" : "Hop, pardon komşu!";
            NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName, line, 2.2f, NpcBubbleMood.Alert, c.BubbleHeight);
        }

        public bool OnDiverseNpcHitByVehicle(int idx, Vector3 carPos, Vector3 carVel, float speedKmh)
        {
            if (idx < 0 || idx >= _citizens.Count) return false;
            DiverseCitizen c = _citizens[idx];
            if (c == null || c.Root == null || c.VehicleHitCooldown > 0f) return false;
            c.VehicleHitCooldown = 0.9f;

            bool en = LocalizationService.IsEnglish;
            Vector3 away = c.Root.transform.position - carPos;
            away.y = 0f;
            Vector3 pushDir = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;

            // Children safely leap aside instead of violent ragdoll + heavy reckless-driving fine!
            if (c.IsChild)
            {
                // Out of the way of the car, not along in front of it
                Vector3 heading = new Vector3(carVel.x, 0f, carVel.z);
                if (heading.sqrMagnitude > 0.04f)
                {
                    Vector3 aside = Vector3.Cross(Vector3.up, heading.normalized);
                    pushDir = (aside * (Vector3.Dot(away, aside) < 0f ? -1f : 1f) + heading.normalized * 0.15f).normalized;
                }
                c.SidestepDir = pushDir;
                c.SidestepDuration = 0.85f;
                c.SidestepTimer = 0.85f;
                c.SidestepPeakSpeed = 4.2f;
                c.FleeDir = pushDir;
                c.FleeTimer = 5.0f;
                c.Humanoid?.PlayStartled(0.90f, carPos);
                NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                    en ? "Whoa!! Watch out for kids!" : "Ayy!! Çocuklara dikkat et!", 3.0f, NpcBubbleMood.Alert, c.BubbleHeight);
                if (speedKmh >= 6f)
                {
                    bool suppressMissionHeat = IsNonPoliceMissionStepActive();
                    NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.80f);
                    NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                        NeighborhoodOffenseKind.HitPedestrianWithCar, c.Root.transform.position,
                        en ? "School Zone Reckless Driving" : "Çocuk Bölgesi Dikkatsiz Sürüş",
                        repPenalty: suppressMissionHeat ? 6 : 25,
                        immediateFineTl: suppressMissionHeat ? 25 : 120,
                        heatDelta: suppressMissionHeat ? 0f : 2.5f);
                }
                return false;
            }

            Vector3 impactDir = carVel;
            impactDir.y = 0f;
            if (impactDir.sqrMagnitude < 0.04f) impactDir = pushDir;
            else impactDir = (impactDir.normalized * 0.72f + pushDir * 0.28f).normalized;

            float downDur = OurWorld.Vehicle.StruckPerson.Throw(c.Root.transform, c.Humanoid, carPos, carVel, speedKmh);
            if (downDur <= 0f) return false;
            c.IsAirborne = false;
            c.StumbleVel = Vector3.zero;
            c.KnockdownTimer = downDur;
            c.FleeTimer = 6.0f;
            c.FleeDir = impactDir;

            NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                en ? "Watch the road!!" : "Önüne baksana!!", 3.0f, NpcBubbleMood.Alert, c.BubbleHeight);

            if (speedKmh >= 8f)
            {
                bool suppressMissionHeat = IsNonPoliceMissionStepActive();
                NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                    NeighborhoodOffenseKind.HitPedestrianWithCar, c.Root.transform.position,
                    c.DisplayName,
                    repPenalty: suppressMissionHeat ? 5 : 18,
                    immediateFineTl: suppressMissionHeat ? 20 : 80,
                    heatDelta: suppressMissionHeat ? 0f : 1.8f);
            }
            return true;
        }

        private static bool IsNonPoliceMissionStepActive()
        {
            OurWorld.Missions.MissionManager mm = OurWorld.Missions.MissionManager.Instance;
            if (mm == null || mm.ActiveMission == null || mm.IsFailed || mm.CurrentStep == null)
                return false;
            return mm.CurrentStep.stepType != OurWorld.Missions.MissionStepType.EvadePolice;
        }

        public void OnDiverseNpcHitByProp(int idx, Vector3 impactPos, Vector3 impactVel, string propLabel)
        {
            if (idx < 0 || idx >= _citizens.Count) return;
            DiverseCitizen c = _citizens[idx];
            if (c == null || c.Root == null || c.HitCooldown > 0f) return;
            c.HitCooldown = 0.65f;
            bool en = LocalizationService.IsEnglish;

            // Kids cheer when a football bounces near them!
            if (c.IsChild && propLabel != null && propLabel.IndexOf("ball", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                c.Humanoid?.PlaySportAnim(SportAnimKind.SoccerKick, 0.48f);
                NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                    en ? "Nice pass!! Pass it here!" : "Güzel pas!! Buraya at!", 2.4f, NpcBubbleMood.Friendly, c.BubbleHeight);
                return;
            }

            c.Humanoid?.PlayStartled(0.75f, impactPos);
            NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                c.IsChild ? (en ? "Hey, careful!" : "Dikkat et!") : (en ? "Hey! Don't throw things!" : "Hey! Eşya fırlatma!"),
                2.5f, NpcBubbleMood.Alert, c.BubbleHeight);
        }

        // =====================================================================
        // WORLD AWARENESS EVENT REACTIONS
        // =====================================================================
        private static bool Available(DiverseCitizen c) =>
            c.Root != null && c.Root.activeInHierarchy && !c.IsAirborne && c.KnockdownTimer <= 0f &&
            c.FightTimer <= 0f && c.FleeTimer <= 0f && c.SidestepTimer <= 0f && c.StumbleVel.sqrMagnitude < .04f;

        internal Transform FindPassenger(Vector3 bag, out string name)
        {
            DiverseCitizen best = null;
            float bestSq = 35f * 35f;
            foreach (var c in _citizens)
            {
                if (!Available(c) || c.IsChild || c.IsAuthority || c.Archetype == CitizenArchetype.Courier ||
                    c.Archetype == CitizenArchetype.Sweeper || c.Archetype == CitizenArchetype.Worker ||
                    c.PauseTimer > 0f || c.AlertUntil > Time.time || c.Mind?.Now != NpcDailyMind.Doing.Nothing) continue;
                Vector3 pos = c.Root.transform.position;
                float sq = (pos - bag).sqrMagnitude;
                if (sq < 9f * 9f || sq >= bestSq || NpcSmartNavigation.IsOnVehicleRoadway(pos, out _, out _) ||
                    NpcPathPlanner.OverWater(pos) || NpcSmartNavigation.IsInsideSportsCourt(pos, .45f)) continue;
                bestSq = sq;
                best = c;
            }
            name = best?.DisplayName;
            if (best == null) return null;
            best.Humanoid?.PlayWave();
            return best.Root.transform;
        }

        private void RememberHelp(Vector3 point, string tag)
        {
            foreach (var c in _citizens)
            {
                if (!Available(c) || c.AlertUntil > Time.time) continue;
                Transform body = c.Root.transform;
                Vector3 delta = point - body.position;
                if (delta.sqrMagnitude > 14f * 14f || Mathf.Abs(delta.y) > 2f ||
                    (delta.sqrMagnitude > 16f && Vector3.Dot(delta, body.forward) < 0f) ||
                    !NpcPathPlanner.LineFree(body, body.position, point, out _)) continue;
                c.RememberedDeed = tag;
                c.RememberUntil = Time.time + 180f;
                c.GreetingCooldown = 9f;
                if (delta.sqrMagnitude < 36f && c.Mind?.Now == NpcDailyMind.Doing.Nothing) c.Humanoid?.PlayWave();
            }
        }

        private void HandleShopAlarm(Vector3 point, string shop) => HandleWorldAlarm(point);

        private void HandleWorldViolence(Vector3 incidentPos, Vector3 attackerPos, TownPedestrian victim)
        {
            bool en = LocalizationService.IsEnglish;
            int reacted = 0;
            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null || !c.Root.activeInHierarchy || c.KnockdownTimer > 0f || c.IsAirborne) continue;
                Vector3 d = c.Root.transform.position - incidentPos;
                d.y = 0f;
                if (d.sqrMagnitude > 18f * 18f) continue;

                Transform witness = c.Root.transform;
                if (!NpcPathPlanner.LineFree(witness, witness.position, incidentPos, out _)) continue;
                c.AlertUntil = Time.time + (c.IsChild ? 32f : 21f);
                c.WatchUntil = 0f;
                c.RememberedDeed = null;
                c.Mind?.Cancel();
                if (c.IsAuthority && c.FightTimer <= 0f)
                {
                    c.FightTimer = 11f;
                    c.PunchCooldown = 0.65f;
                    NeighborhoodConsequenceSystem.EnsureInstance().PlayZabitaWhistle(0.70f);
                    NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                        en ? "Zabıta! Break it up immediately!" : "Zabıta! Hemen dur, olay çıkarma!", 3.0f, NpcBubbleMood.Alert, c.BubbleHeight);
                }
                else if (c.FleeTimer <= 0f && c.FightTimer <= 0f)
                {
                    // Distant adults keep watch from the pavement instead of joining the stampede.
                    if (!c.IsChild && d.sqrMagnitude > 100f && c.Archetype != CitizenArchetype.Mother &&
                        c.Archetype != CitizenArchetype.Father && !NpcSmartNavigation.IsOnVehicleRoadway(witness.position, out _, out _))
                    {
                        c.WatchPoint = incidentPos;
                        c.WatchUntil = Time.time + UnityEngine.Random.Range(2f, 4f);
                        continue;
                    }
                    Vector3 away = c.Root.transform.position - attackerPos;
                    away.y = 0f;
                    c.FleeDir = away.sqrMagnitude > 0.01f ? away.normalized : c.Root.transform.forward;
                    c.FleeTimer = c.ParentPartner != null && c.ParentPartner.FleeTimer > 0f
                        ? c.ParentPartner.FleeTimer : UnityEngine.Random.Range(4.2f, 6.8f);
                    c.Humanoid?.PlayStartled(0.80f, incidentPos);
                    if (reacted < 2)
                    {
                        reacted++;
                        NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName,
                            c.IsChild ? (en ? "Run! There's a fight!" : "Kaçın, kavga var!")
                                      : (en ? "Oh no, get the kids back!" : "Aman Allahım, çocukları çekin!"),
                            2.6f, NpcBubbleMood.Alert, c.BubbleHeight);
                    }
                }
            }
        }

        private void HandleWorldHorn(Vector3 carPos, Vector3 carFwd)
        {
            Vector3 right = Vector3.Cross(Vector3.up, carFwd).normalized;
            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (!Available(c) || c.CarDodgeCooldown > 0f || c.Mind?.Seated == true) continue;
                Vector3 toMe = c.Root.transform.position - carPos;
                toMe.y = 0f;
                if (toMe.sqrMagnitude > 13f * 13f) continue;

                if (!NpcWorldAwareness.InHornPath(toMe, carFwd))
                {
                    if (toMe.sqrMagnitude < 36f && c.EventReactCooldown <= 0f && c.Mind?.Now == NpcDailyMind.Doing.Nothing)
                    {
                        c.EventReactCooldown = 5f;
                        c.WatchPoint = carPos;
                        c.WatchUntil = Time.time + .75f;
                    }
                    continue;
                }
                c.Mind?.Cancel();
                float side = Vector3.Dot(toMe, right) >= 0f ? 1f : -1f;
                c.SidestepDir = NpcSmartNavigation.IsOnVehicleRoadway(c.Root.transform.position, out Vector3 curb, out _) ? curb : right * side;
                c.SidestepDuration = 0.78f;
                c.SidestepTimer = 0.78f;
                c.SidestepPeakSpeed = 2.9f;
                c.CarDodgeCooldown = 1.4f;
                c.Humanoid?.PlayStartled(0.75f, carPos);
            }
        }

        private void HandleWorldAlarm(Vector3 alarmPos)
        {
            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null || !c.Root.activeInHierarchy || c.EventReactCooldown > 0f) continue;
                Vector3 d = alarmPos - c.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 18f * 18f) continue;
                if (!Available(c) || c.Mind?.Seated == true || Time.time < c.AlertUntil) continue;
                c.Mind?.Cancel();
                c.EventReactCooldown = 10f;
                c.WatchPoint = alarmPos;
                c.WatchUntil = Time.time + (c.IsAuthority ? 4f : UnityEngine.Random.Range(.8f, 2.3f));
                c.AlertUntil = Time.time + (c.IsChild ? 15f : 8f);
            }
        }

        private void HandleWorldPropImpact(Vector3 impactPos, Vector3 throwerPos, string propLabel)
        {
            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null || !c.Root.activeInHierarchy || c.EventReactCooldown > 0f) continue;
                Vector3 d = impactPos - c.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 11f * 11f) continue;
                c.EventReactCooldown = 8f;
                c.Humanoid?.PlayStartled(0.70f, impactPos);
            }
        }

        private void HandleWorldRecklessDriving(Vector3 carPos, Vector3 carVel, float speedKmh)
        {
            bool en = LocalizationService.IsEnglish;
            for (int i = 0; i < _citizens.Count; i++)
            {
                DiverseCitizen c = _citizens[i];
                if (c == null || c.Root == null || !c.Root.activeInHierarchy || c.EventReactCooldown > 0f) continue;
                Vector3 d = carPos - c.Root.transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 16f * 16f) continue;
                c.EventReactCooldown = 9f;
                if (_globalBubbleCooldown <= 0f)
                {
                    _globalBubbleCooldown = 3.5f;
                    string line = c.IsAuthority
                        ? (en ? "Slow down! Children play on these streets!" : "Yavaş sür! Bu sokaklarda çocuklar oynuyor!")
                        : (en ? "Whoa, slow down!!" : "Yavaş git biraz, çocuklar var!!");
                    NpcSpeechBubbleManager.Say(c.Root.transform, c.DisplayName, line, 2.6f, NpcBubbleMood.Alert, c.BubbleHeight);
                }
            }
        }
    }
}
