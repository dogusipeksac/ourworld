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
            public ProceduralHumanoid Hum;
            public Vector3 Center;
            public Vector3 Axis;
            public float Span;
            public float Phase;
            public float Speed;
            public string Name;
            public string LineTr;
            public string LineEn;
            public float NextChatAt;
        }

        private sealed class MovingTrafficCar
        {
            public Transform Root;
            public Vector3 Start;
            public Vector3 End;
            public float T;
            public float Speed;
            public float Dir;
            public bool FollowsBridge;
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

        private Material _plasterMat;
        private Material _stonePlinthMat;
        private Material _interiorTileMat;
        private Material _roofTileMat;
        private Material _glassMat;
        private Material _darkFrameMat;
        private Material _litWindowMat;
        private Material _atmBodyMat;
        private Material _atmScreenMat;
        private Material _woodMat;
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
            float npcCullR = isLow ? 48f : 62f;
            float npcCullSq = npcCullR * npcCullR;
            int maxActiveIstNpcs = isLow ? 7 : 11;
            int activeIstNpcs = 0;

            for (int i = 0; i < _npcs.Count; i++)
            {
                StrollingNpc n = _npcs[i];
                if (n.Root == null) continue;
                float distSq = (playerPos - n.Center).sqrMagnitude;
                bool active = distSq <= npcCullSq && (activeIstNpcs < maxActiveIstNpcs || distSq <= 18f * 18f);
                if (doCull && n.Root.gameObject.activeSelf != active)
                {
                    n.Root.gameObject.SetActive(active);
                }
                if (!n.Root.gameObject.activeSelf) continue;
                activeIstNpcs++;

                n.Phase += dt * n.Speed;
                float s = Mathf.Sin(n.Phase);
                float ds = Mathf.Cos(n.Phase);
                Vector3 nextPos = n.Center + n.Axis * (s * n.Span);
                Vector3 dir = n.Axis * (ds >= 0f ? 1f : -1f);
                n.Root.position = nextPos;
                if (dir.sqrMagnitude > 0.001f)
                {
                    n.Root.rotation = Quaternion.Slerp(n.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * dt));
                }
                n.Hum?.SetLocomotion(1.45f, true, 0f, dir);

                if (Time.time >= n.NextChatAt && (playerPos - nextPos).sqrMagnitude <= 11f * 11f)
                {
                    n.NextChatAt = Time.time + 22f;
                    NpcSpeechBubbleManager.Say(n.Root, n.Name, En ? n.LineEn : n.LineTr, 3.6f, NpcBubbleMood.Friendly, 1.95f);
                }
            }

            // Animate moving island traffic cars (skip Transform writes when culled!)
            float carCullR = isLow ? 130f : 165f;
            float carCullSq = carCullR * carCullR;
            for (int i = 0; i < _trafficCars.Count; i++)
            {
                MovingTrafficCar car = _trafficCars[i];
                if (car.Root == null) continue;
                Vector3 estPos = Vector3.Lerp(car.Start, car.End, car.T);
                bool active = (playerPos - estPos).sqrMagnitude <= carCullSq;
                if (doCull && car.Root.gameObject.activeSelf != active)
                {
                    car.Root.gameObject.SetActive(active);
                }
                if (!car.Root.gameObject.activeSelf) continue;

                Vector3 seg = car.End - car.Start;
                float segLen = Mathf.Max(1f, seg.magnitude);
                Vector3 fwd = (seg / segLen) * car.Dir;

                // Full physical obstacle radar: stop cleanly for player car (parked or driven!), buses, bikes, other traffic & pedestrians!
                float moveSpeed = car.Speed;
                bool blockedAhead = HasDistrictCarObstacle(car.Root, fwd, out bool immediateBlock);
                if (immediateBlock || blockedAhead)
                {
                    moveSpeed = 0f;
                }

                car.T += (moveSpeed * car.Dir / segLen) * dt;
                if (car.T >= 1f) { car.T = 1f; car.Dir = -1f; }
                else if (car.T <= 0f) { car.T = 0f; car.Dir = 1f; }

                Vector3 pos = Vector3.Lerp(car.Start, car.End, car.T);
                float pitchDeg = 0f;
                if (car.FollowsBridge)
                {
                    pos.y = SampleBridgeRoadY(pos.x, out float slopeGrad);
                    pitchDeg = -Mathf.Atan(slopeGrad * (car.Dir * Mathf.Sign(car.End.x - car.Start.x))) * Mathf.Rad2Deg;
                }
                car.Root.position = pos;
                if (fwd.sqrMagnitude > 0.001f)
                {
                    Quaternion yawRot = Quaternion.LookRotation(fwd, Vector3.up);
                    car.Root.rotation = pitchDeg != 0f ? yawRot * Quaternion.Euler(pitchDeg, 0f, 0f) : yawRot;
                }
            }

            if (doCull)
            {
                float parkedR = isLow ? 105f : 140f;
                float parkedSq = parkedR * parkedR;
                for (int i = 0; i < _parkedCars.Count; i++)
                {
                    Transform pt = _parkedCars[i];
                    if (pt == null) continue;
                    bool show = (playerPos - pt.position).sqrMagnitude <= parkedSq;
                    if (pt.gameObject.activeSelf != show) pt.gameObject.SetActive(show);
                }

                float shopR = isLow ? 145f : 190f;
                float shopSq = shopR * shopR;
                for (int i = 0; i < _culledPropsAndShops.Count; i++)
                {
                    Transform st = _culledPropsAndShops[i];
                    if (st == null) continue;
                    bool show = (playerPos - st.position).sqrMagnitude <= shopSq;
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
        private static readonly RaycastHit[] DistrictCarCastHits = new RaycastHit[8];

        private static bool HasDistrictCarObstacle(Transform carTr, Vector3 fwd, out bool immediateBlock)
        {
            immediateBlock = false;
            if (carTr == null || fwd.sqrMagnitude < 0.001f) return false;
            Quaternion lookRot = Quaternion.LookRotation(fwd, Vector3.up);

            // 1. Immediate bumper overlap guard: stops dead before touching any car, bus, bike or pedestrian!
            Vector3 bumperCenter = carTr.position + fwd * 2.65f + Vector3.up * 0.85f;
            int nearHits = Physics.OverlapBoxNonAlloc(
                bumperCenter,
                new Vector3(0.95f, 0.58f, 0.65f),
                DistrictCarOverlapHits,
                lookRot,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearHits; i++)
            {
                Collider c = DistrictCarOverlapHits[i];
                if (c == null || c.transform.IsChildOf(carTr)) continue;
                string cn = c.name;
                if (cn.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Asphalt", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Terrain", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    cn.IndexOf("Bridge", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                immediateBlock = true;
                return true;
            }

            // 2. Forward BoxCast look-ahead (8.5m ahead of front bumper)
            int castCount = Physics.BoxCastNonAlloc(
                carTr.position + fwd * 2.35f + Vector3.up * 0.85f,
                new Vector3(0.95f, 0.55f, 0.30f),
                fwd,
                DistrictCarCastHits,
                lookRot,
                8.5f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < castCount; i++)
            {
                RaycastHit h = DistrictCarCastHits[i];
                if (h.collider == null || h.transform.IsChildOf(carTr) || h.normal.y > 0.76f) continue;
                if (h.distance < 1.3f) immediateBlock = true;
                return true;
            }

            return false;
        }

        private static float SampleBridgeRoadY(float x, out float slopeDyDx)
        {
            // Matches WestShoreIslandExpansion Bosphorus Bridge: East ramp -555..-605 (0 -> 8.2), Center -605..-715 (8.2), West ramp -715..-765 (8.2 -> 0)
            const float deckY = 8.42f;
            if (x > -555f || x < -765f) { slopeDyDx = 0f; return 0.10f; }
            if (x >= -605f)
            {
                float t = (-555f - x) / 50f;
                slopeDyDx = -deckY / 50f;
                return Mathf.Lerp(0.10f, deckY, t);
            }
            if (x >= -715f)
            {
                slopeDyDx = 0f;
                return deckY;
            }
            float wt = (x - (-765f)) / 50f;
            slopeDyDx = deckY / 50f;
            return Mathf.Lerp(0.10f, deckY, wt);
        }

        // =====================================================================
        // MATERIALS
        // =====================================================================
        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? _litShader;

            _plasterMat      = MakeMat("MAT_IstShopPlaster", new Color(0.92f, 0.89f, 0.84f), 0.16f, "facade_plaster_weathered_albedo", normalTex: "ph_plaster_normal", bumpScale: 0.48f, tiling: new Vector2(3f, 2.5f));
            _stonePlinthMat  = MakeMat("MAT_IstShopPlinth",  new Color(0.76f, 0.72f, 0.65f), 0.20f, "ph_cobblestone_albedo",           normalTex: "ph_cobblestone_normal", bumpScale: 0.55f, tiling: new Vector2(4f, 1f));
            _interiorTileMat = MakeMat("MAT_IstShopTile",    new Color(0.90f, 0.91f, 0.93f), 0.38f, "hamidiye_concrete_slab_albedo",   normalTex: "ph_plaster_normal", bumpScale: 0.30f, tiling: new Vector2(4f, 4f));
            _roofTileMat     = MakeMat("MAT_IstShopRoof",    new Color(0.72f, 0.35f, 0.23f), 0.24f, "ph_rooftiles_albedo",             normalTex: "ph_rooftiles_normal", bumpScale: 0.60f, tiling: Vector2.one);
            _glassMat        = MakeMat("MAT_IstShopGlass",   new Color(0.18f, 0.34f, 0.44f, 0.72f), 0.90f, null, metallic: 0.15f);
            _darkFrameMat    = MakeMat("MAT_IstShopFrame",   new Color(0.16f, 0.18f, 0.21f), 0.46f, null, metallic: 0.35f);
            _litWindowMat    = MakeMat("MAT_IstLitWin",      new Color(1.00f, 0.90f, 0.66f), 0.20f, null, emit: 0.75f);
            _atmBodyMat      = MakeMat("MAT_IstAtmBody",     new Color(0.10f, 0.28f, 0.52f), 0.52f, "hamidiye_concrete_slab_albedo", metallic: 0.38f);
            _atmScreenMat    = MakeMat("MAT_IstAtmScreen",   new Color(0.22f, 0.92f, 0.78f), 0.20f, null, emit: 1.2f);
            _woodMat         = MakeMat("MAT_IstShopWood",    new Color(0.68f, 0.48f, 0.30f), 0.26f, "ph_woodplanks_albedo",            normalTex: "ph_woodplanks_normal", bumpScale: 0.45f, tiling: new Vector2(2f, 2f));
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
                new ShopSpec { Id = "ist_shop_kadikoy_market",   SignTr = "KADIKÖY SÜPERMARKET",  SignEn = "KADIKÖY SUPERMARKET",  ProductTr = "Taze Sandviç & İçecek",  ProductEn = "Fresh Sandwich & Drink", PriceTl = 25, EnergyGain = 35f, HealthGain = 15f, Pos = new(-504f, 0f, 198f), Yaw = -90f, BrandColor = new(0.14f, 0.66f, 0.34f), FacadeColor = new(0.94f, 0.90f, 0.84f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_kadikoy_eczane",   SignTr = "KADIKÖY ECZANESİ",     SignEn = "KADIKÖY PHARMACY",     ProductTr = "İlk Yardım & Vitamin",   ProductEn = "First-Aid & Vitamins",   PriceTl = 35, EnergyGain = 20f, HealthGain = 55f, Pos = new(-504f, 0f, 222f), Yaw = -90f, BrandColor = new(0.86f, 0.16f, 0.18f), FacadeColor = new(0.92f, 0.94f, 0.96f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_moda_firin",       SignTr = "MODA FIRIN & PASTANE", SignEn = "MODA BAKERY & CAFE",   ProductTr = "Sıcak Simit & Kahve",    ProductEn = "Warm Simit & Coffee",    PriceTl = 20, EnergyGain = 40f, HealthGain = 10f, Pos = new(-526f, 0f, 266f), Yaw = -90f, BrandColor = new(0.88f, 0.54f, 0.16f), FacadeColor = new(0.95f, 0.88f, 0.78f), Floors = 2 },
                // ÜSKÜDAR SAHİLİ
                new ShopSpec { Id = "ist_shop_uskudar_market",   SignTr = "ÜSKÜDAR SAHİL MARKET", SignEn = "ÜSKÜDAR SHORE MARKET", ProductTr = "Sahil Atıştırmalığı",    ProductEn = "Waterfront Snack Pack",  PriceTl = 22, EnergyGain = 35f, HealthGain = 15f, Pos = new(-516f, 0f,-154f), Yaw = -90f, BrandColor = new(0.16f, 0.56f, 0.82f), FacadeColor = new(0.92f, 0.89f, 0.82f), Floors = 3 },
                // BEŞİKTAŞ ÇARŞI
                new ShopSpec { Id = "ist_shop_besiktas_market",  SignTr = "BEŞİKTAŞ ÇARŞI MARKET",SignEn = "BEŞİKTAŞ MARKET",      ProductTr = "Çarşı Kumanyası",        ProductEn = "Bazaar Snack Pack",      PriceTl = 25, EnergyGain = 35f, HealthGain = 15f, Pos = new(-830f, 0f, 114f), Yaw =  90f, BrandColor = new(0.14f, 0.64f, 0.58f), FacadeColor = new(0.90f, 0.90f, 0.92f), Floors = 3 },
                new ShopSpec { Id = "ist_shop_besiktas_borek",   SignTr = "BEŞİKTAŞ BÖREK & KAFE",SignEn = "BEŞİKTAŞ PASTRY CAFE", ProductTr = "Su Böreği & Çay",        ProductEn = "Turkish Pastry & Tea",   PriceTl = 28, EnergyGain = 45f, HealthGain = 15f, Pos = new(-830f, 0f,  86f), Yaw =  90f, BrandColor = new(0.18f, 0.20f, 0.24f), FacadeColor = new(0.94f, 0.91f, 0.86f), Floors = 3 },
                // GALATA & İSTİKLAL
                new ShopSpec { Id = "ist_shop_galata_butik",     SignTr = "GALATA KAFE & KİTABEVİ",SignEn = "GALATA CAFE & BOOKS", ProductTr = "Espresso & Kruvasan",    ProductEn = "Espresso & Croissant",   PriceTl = 30, EnergyGain = 45f, HealthGain = 10f, Pos = new(-826f, 0f, 224f), Yaw = 180f, BrandColor = new(0.76f, 0.20f, 0.24f), FacadeColor = new(0.88f, 0.80f, 0.72f), Floors = 4 },
                // SULTANAHMET & KAPALIÇARŞI
                new ShopSpec { Id = "ist_shop_sultanahmet_lokum",SignTr = "SULTANAHMET MARKET & LOKUM",SignEn = "SULTANAHMET DELIGHTS",ProductTr = "Fıstıklı Lokum & Su",ProductEn = "Pistachio Delight & Water",PriceTl = 30, EnergyGain = 40f, HealthGain = 20f, Pos = new(-826f, 0f,-164f), Yaw =   0f, BrandColor = new(0.84f, 0.60f, 0.16f), FacadeColor = new(0.94f, 0.90f, 0.82f), Floors = 3 }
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

            Material brandMat = MakeMat($"MAT_{s.Id}_Brand", s.BrandColor, 0.26f, "fabric_linen_albedo", tiling: new Vector2(4f, 1f));
            Material facadeMat = MakeMat($"MAT_{s.Id}_Facade", s.FacadeColor, 0.16f, "facade_plaster_weathered_albedo", normalTex: "ph_plaster_normal", bumpScale: 0.48f, tiling: new Vector2(3.5f, 3f));

            const float w = 11.0f, d = 9.0f, groundH = 4.0f;

            // 1. Walkable Interior Tiled Floor (slightly above road)
            Box("Floor", go.transform, new Vector3(0f, 0.08f, 0f), new Vector3(w, 0.16f, d), _interiorTileMat, col: true);

            // 2. Back, Left, Right Solid Walls + Front Storefront with Wide 3.6m Open Walk-In Doorway!
            Box("BackWall",  go.transform, new Vector3(0f, groundH * 0.5f, -d * 0.5f + 0.15f), new Vector3(w, groundH, 0.3f), facadeMat, col: true);
            Box("LeftWall",  go.transform, new Vector3(-w * 0.5f + 0.15f, groundH * 0.5f, 0f), new Vector3(0.3f, groundH, d), facadeMat, col: true);
            Box("RightWall", go.transform, new Vector3( w * 0.5f - 0.15f, groundH * 0.5f, 0f), new Vector3(0.3f, groundH, d), facadeMat, col: true);

            // Front display windows flanking the 3.6m open doorway (local +Z is street front!)
            Box("FrontGlassL", go.transform, new Vector3(-3.65f, 1.85f, d * 0.5f - 0.12f), new Vector3(3.4f, 3.2f, 0.18f), _glassMat, col: true);
            Box("FrontGlassR", go.transform, new Vector3( 3.65f, 1.85f, d * 0.5f - 0.12f), new Vector3(3.4f, 3.2f, 0.18f), _glassMat, col: true);
            Box("FrontHeader", go.transform, new Vector3(0f, 3.65f, d * 0.5f - 0.12f), new Vector3(w, 0.72f, 0.34f), brandMat, col: false);

            // Striped Brand Awning + Crisp 3D Turkish Signboard
            Box("Awning", go.transform, new Vector3(0f, 3.28f, d * 0.5f + 0.85f), new Vector3(w + 0.2f, 0.18f, 1.7f), brandMat, col: false);
            Box("SignBoard", go.transform, new Vector3(0f, 4.10f, d * 0.5f + 0.16f), new Vector3(w - 0.4f, 0.82f, 0.16f), _darkFrameMat, col: false);
            AddShopSign(go.transform, s.SignTr, new Vector3(0f, 4.10f, d * 0.5f + 0.28f));

            // 3. Upper Residential Istanbul Apartment Stories (cut-stone plinth, floor stringcourses, pitched terracotta hipped roof,
            // brick chimney, stone window sills, mullions & wrought-iron balcony balusters — real Istanbul architecture!)
            int upperFloors = Mathf.Max(1, s.Floors - 1);
            float upperH = upperFloors * 3.1f;
            float roofBaseY = groundH + upperH;
            Box("StonePlinthL", go.transform, new Vector3(-w * 0.5f + 0.08f, 0.48f, 0f), new Vector3(0.42f, 0.96f, d + 0.16f), _stonePlinthMat, col: false);
            Box("StonePlinthR", go.transform, new Vector3( w * 0.5f - 0.08f, 0.48f, 0f), new Vector3(0.42f, 0.96f, d + 0.16f), _stonePlinthMat, col: false);
            Box("UpperBlock",   go.transform, new Vector3(0f, groundH + upperH * 0.5f, 0f), new Vector3(w + 0.1f, upperH, d + 0.1f), facadeMat, col: false);
            // Horizontal stone stringcourses (kat silmesi)
            for (int f = 0; f <= upperFloors; f++)
            {
                Box($"Ledge_{f}", go.transform, new Vector3(0f, groundH + f * 3.1f, 0f), new Vector3(w + 0.42f, 0.22f, d + 0.42f), _stonePlinthMat, col: false);
            }
            // Pitched Terracotta Hipped Roof (using SceneryMesh with crisp world-meter UVs!) + Brick Chimney
            var roofSm = new SceneryMesh();
            float rw = (w + 1.0f) * 0.5f, rd = (d + 1.0f) * 0.5f, rh = 2.25f;
            float tw = Mathf.Max(0.4f, rw - rh * 0.72f), td = Mathf.Max(0.4f, rd - rh * 0.72f);
            Vector3 rb0 = new(-rw, roofBaseY, -rd), rb1 = new(rw, roofBaseY, -rd), rb2 = new(rw, roofBaseY, rd), rb3 = new(-rw, roofBaseY, rd);
            Vector3 rt0 = new(-tw, roofBaseY + rh, -td), rt1 = new(tw, roofBaseY + rh, -td), rt2 = new(tw, roofBaseY + rh, td), rt3 = new(-tw, roofBaseY + rh, td);
            roofSm.Face(rb0, rb1, rt1, rt0, Color.white);
            roofSm.Face(rb1, rb2, rt2, rt1, Color.white);
            roofSm.Face(rb2, rb3, rt3, rt2, Color.white);
            roofSm.Face(rb3, rb0, rt0, rt3, Color.white);
            roofSm.Face(rt0, rt1, rt2, rt3, Color.white);
            Mesh roofMesh = roofSm.Finish($"Roof_{s.Id}");
            _owned.Add(roofMesh);
            var roofGo = new GameObject("PitchedTerracottaRoof");
            roofGo.transform.SetParent(go.transform, false);
            roofGo.AddComponent<MeshFilter>().sharedMesh = roofMesh;
            var roofRend = roofGo.AddComponent<MeshRenderer>();
            roofRend.sharedMaterial = _roofTileMat;
            roofRend.shadowCastingMode = ShadowCastingMode.Off;
            Box("Chimney", go.transform, new Vector3(w * 0.24f, roofBaseY + rh * 0.72f, -d * 0.18f), new Vector3(0.85f, rh * 0.95f, 0.85f), _stonePlinthMat, col: false);

            for (int f = 0; f < upperFloors; f++)
            {
                float wy = groundH + 1.55f + f * 3.1f;
                for (int wx = -1; wx <= 1; wx++)
                {
                    float xPos = wx * 3.2f;
                    Box($"WinSill_{f}_{wx}",    go.transform, new Vector3(xPos, wy - 0.88f, d * 0.5f + 0.14f), new Vector3(1.85f, 0.14f, 0.28f), _stonePlinthMat, col: false);
                    Box($"WinFrame_{f}_{wx}",   go.transform, new Vector3(xPos, wy, d * 0.5f + 0.08f), new Vector3(1.65f, 1.65f, 0.12f), _darkFrameMat, col: false);
                    Box($"WinPane_{f}_{wx}",    go.transform, new Vector3(xPos, wy, d * 0.5f + 0.15f), new Vector3(1.38f, 1.38f, 0.06f), _litWindowMat, col: false);
                    Box($"WinMullion_{f}_{wx}", go.transform, new Vector3(xPos, wy, d * 0.5f + 0.19f), new Vector3(0.08f, 1.42f, 0.06f), _darkFrameMat, col: false);
                }
                // Classic Istanbul apartment balcony with wrought-iron vertical balusters
                Box($"Balcony_{f}", go.transform, new Vector3(0f, wy - 0.85f, d * 0.5f + 0.58f), new Vector3(3.3f, 0.18f, 1.08f), _stonePlinthMat, col: false);
                Box($"BalconyTop_{f}", go.transform, new Vector3(0f, wy - 0.02f, d * 0.5f + 1.06f), new Vector3(3.3f, 0.08f, 0.08f), _darkFrameMat, col: false);
                for (int b = -3; b <= 3; b++)
                    Box($"BalconyBar_{f}_{b}", go.transform, new Vector3(b * 0.48f, wy - 0.42f, d * 0.5f + 1.06f), new Vector3(0.06f, 0.78f, 0.06f), _darkFrameMat, col: false);
            }

            // 4. Real Walk-In Interior: Product Display Shelves + Checkout Counter + POS Register + Interactable!
            Box("ShelfL", go.transform, new Vector3(-4.2f, 1.05f, -0.5f), new Vector3(0.75f, 2.1f, 5.2f), _woodMat, col: true);
            Box("ShelfR", go.transform, new Vector3( 4.2f, 1.05f, -0.5f), new Vector3(0.75f, 2.1f, 5.2f), _woodMat, col: true);
            // Colorful stocked goods on interior shelves
            Box("GoodsL", go.transform, new Vector3(-3.82f, 1.35f, -0.5f), new Vector3(0.28f, 0.9f, 4.6f), brandMat, col: false);
            Box("GoodsR", go.transform, new Vector3( 3.82f, 1.35f, -0.5f), new Vector3(0.28f, 0.9f, 4.6f), _litWindowMat, col: false);

            GameObject counter = Box("ShopCounter", go.transform, new Vector3(0f, 0.56f, -2.2f), new Vector3(4.2f, 1.12f, 0.95f), brandMat, col: true);
            Box("CounterTop", counter.transform, new Vector3(0f, 0.58f, 0f), new Vector3(4.4f, 0.08f, 1.10f), _interiorTileMat, col: false);
            Box("PosScreen",  counter.transform, new Vector3(1.1f, 0.82f, 0.1f), new Vector3(0.42f, 0.34f, 0.08f), _atmScreenMat, col: false);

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
            tm.characterSize = 0.068f;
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
                ("atm_istanbul_uskudar",     "Üsküdar Sahil ATM",   new(-522f, 0f, -162f), -90f),
                ("atm_istanbul_besiktas",    "Martı Limanı Çarşı ATM",  new(-794f, 0f,   94f),  90f),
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

                Box("AtmChassis", atmGo.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.95f, 2.1f, 0.75f), _atmBodyMat, col: true);
                Box("AtmScreen",  atmGo.transform, new Vector3(0f, 1.38f, 0.39f), new Vector3(0.62f, 0.44f, 0.04f), _atmScreenMat, col: false);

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
                ("Selin (Moda)",       new(-548f, 0.08f,  276f), Vector3.forward, 12f, "Kumsal İskelesi'nde gün batımı bambaşka!", "Sunset at Kumsal Pier is unbeatable!", new(0.22f, 0.56f, 0.48f)),
                ("Mert (Moda)",        new(-542f, 0.08f,  284f), Vector3.forward,  9f, "Moda Fırın'dan sıcak simit kokusu geliyor.", "Fresh simit smell from Moda Bakery!", new(0.42f, 0.34f, 0.26f)),
                ("Hüseyin (Sazlık İskelesi)",  new(-552f, 0.08f, -168f), Vector3.forward, 14f, "Fener Adacığı'ne karşı çay gibisi yok.", "Nothing beats tea facing Lantern Islet.", new(0.26f, 0.30f, 0.38f)),
                ("Ayşe (Sazlık İskelesi)",     new(-544f, 0.08f, -174f), Vector3.forward, 11f, "Vapur birazdan iskeleye yanaşacak!", "The Göksu Strait ferry is arriving soon!", new(0.66f, 0.44f, 0.24f)),
                ("Emre (Martı Limanı)",    new(-800f, 0.08f,  102f), Vector3.forward, 12f, "Martı Limanı Çarşı'da kahvaltı zamanı!", "Breakfast time in Martı Limanı Bazaar!", new(0.14f, 0.16f, 0.18f)),
                ("Zeynep (Martı Limanı)",  new(-812f, 0.08f,   96f), Vector3.forward, 10f, "Sahil Sarayı Saat Kulesi harika görünüyor.", "Sahil Sarayı Clock Tower looks amazing.", new(0.82f, 0.78f, 0.72f)),
                ("Can (Gözcü)",       new(-848f, 0.08f,  196f), Vector3.forward, 14f, "Tramvay Tramvayı geliyor, kenara!", "Here comes the Istiklal Tram!", new(0.48f, 0.20f, 0.24f)),
                ("Elif (Batı Çarşı)",     new(-862f, 0.08f,  190f), Vector3.forward, 12f, "Gözcü Kulesi'nden tüm Kuzeyyaka Adası görünüyor!", "You can see all of Kuzeyyaka Island from Gözcü!", new(0.24f, 0.42f, 0.58f)),
                ("Mustafa (Eski Meydan)", new(-842f, 0.08f,-192f), Vector3.forward, 14f, "Tarihi Yarımada'ya hoş geldiniz!", "Welcome to the Historic Peninsula!", new(0.32f, 0.36f, 0.28f)),
                ("Elena (Turist)",     new(-852f, 0.08f, -182f), Vector3.right,   10f, "Eski Meydan Camii'nin 6 minaresi muhteşem!", "The 6 minarets of Blue Mosque are stunning!", new(0.74f, 0.52f, 0.26f)),
                ("Kemal Usta (Çarşı)", new(-932f, 0.08f, -195f), Vector3.right,   10f, "Buyurun Kemerli Çarşı'ya, taze lokum ve halı var!", "Welcome to Arched Bazaar, fresh delight & carpets!", new(0.58f, 0.24f, 0.18f)),
                ("Derya (Çarşı)",      new(-942f, 0.08f, -192f), Vector3.right,    8f, "Mozaik lambalar akşam çok güzel parlıyor.", "The mosaic lanterns glow beautifully!", new(0.28f, 0.50f, 0.56f)),
                // Extra 14 neighborhood citizens so every avenue & square feels as bustling as Hamidiye!
                ("Burak (Bahariye)",   new(-502f, 0.08f,  140f), Vector3.forward, 16f, "Bahariye'de akşam yürüyüşü harika.", "Evening walk on Bahariye Avenue is great.", new(0.22f, 0.32f, 0.44f)),
                ("Ceren (Yelkenli)",    new(-492f, 0.08f,  218f), Vector3.forward, 14f, "Söğütlüçeşme'den metrobüse yetişiyorum!", "Catching the Metrobus at Söğütlüçeşme!", new(0.68f, 0.36f, 0.46f)),
                ("Tarık (Moda)",       new(-544f, 0.08f,  256f), Vector3.right,   10f, "Moda sahilinde gitar çalanlar toplanmış.", "Street musicians gathered at Moda shore.", new(0.34f, 0.46f, 0.32f)),
                ("Nazlı (Moda)",       new(-516f, 0.08f,  288f), Vector3.forward, 12f, "Moda kedileri hep bankların üstünde uyuyor.", "Moda cats always nap on the benches.", new(0.78f, 0.58f, 0.28f)),
                ("Osman (Sazlık İskelesi)",    new(-504f, 0.08f, -120f), Vector3.forward, 16f, "Sazlık İskelesi çarşısı bugün çok canlı.", "Sazlık İskelesi bazaar is super lively today.", new(0.28f, 0.34f, 0.42f)),
                ("Fatma (Salacak)",    new(-560f, 0.08f, -145f), Vector3.forward, 14f, "Boğaz rüzgarı bugün mis gibi esiyor.", "The Göksu Strait breeze feels wonderful today.", new(0.56f, 0.32f, 0.38f)),
                ("Kerem (Martı Limanı)",   new(-828f, 0.08f,   64f), Vector3.forward, 16f, "Barbaros Bulvarı'ndan sahile iniyorum.", "Heading down Barbaros Blvd to the shore.", new(0.18f, 0.20f, 0.24f)),
                ("İrem (Martı Limanı)",    new(-796f, 0.08f,  124f), Vector3.forward, 12f, "Martı Limanı iskelesinden Yelkenli vapuru kalkıyor!", "Yelkenli ferry is departing Martı Limanı pier!", new(0.62f, 0.26f, 0.28f)),
                ("Arda (Gözcü)",      new(-844f, 0.08f,  226f), Vector3.right,   12f, "Gözcü sokakları fotoğraf çekmek için harika.", "Gözcü streets are amazing for photography.", new(0.30f, 0.38f, 0.48f)),
                ("Sude (Batı Çarşı)",     new(-882f, 0.08f,  188f), Vector3.forward, 14f, "Tramvay'de sıcak kestane kokusu var!", "Smells like roasted chestnuts on Istiklal!", new(0.72f, 0.28f, 0.24f)),
                ("Yusuf (Eski Meydan)",new(-822f, 0.08f, -152f), Vector3.forward, 14f, "Divanyolu'nda tarih her köşede yaşıyor.", "History lives on every corner of Divanyolu.", new(0.38f, 0.34f, 0.26f)),
                ("Aylin (Eski Meydan)",new(-868f, 0.08f, -238f), Vector3.right,   12f, "Kennedy Sahili'nden Marmara görünüyor.", "You can see the Marmara from Kennedy Shore.", new(0.26f, 0.48f, 0.52f)),
                ("Hakan (Kemerli Çarşı)",new(-924f, 0.08f, -178f), Vector3.right,   10f, "Nuruosmaniye Kapısı'ndan içeri buyurun!", "Step right in through Nuruosmaniye Gate!", new(0.46f, 0.28f, 0.20f)),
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

                bool isFemale = c.name.StartsWith("Defne") || c.name.StartsWith("Selin") || c.name.StartsWith("Ayşe") ||
                                c.name.StartsWith("Zeynep") || c.name.StartsWith("Elif") || c.name.StartsWith("Elena") || c.name.StartsWith("Derya");
                CharacterArchetype arch = isFemale
                    ? CharacterArchetype.CasualFemale
                    : (c.name.Contains("Usta") ? CharacterArchetype.Shopkeeper : CharacterArchetype.CasualMale);
                MixamoNpcSkin.TryAttach(hum, arch, c.coat, leatherCoat: false, tintStrength: 0.85f);

                _npcs.Add(new StrollingNpc
                {
                    Root = hum.transform,
                    Hum = hum,
                    Center = c.center,
                    Axis = c.axis.normalized,
                    Span = c.span,
                    Phase = i * 1.1f,
                    Speed = 0.22f + (i % 3) * 0.05f,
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
                // Anadolu Sahil Yolu (Üsküdar <-> Kadıköy <-> Moda)
                (new(-527f, 0.1f, -210f), new(-527f, 0.1f,  270f), 0.25f, 10.5f,  1f, false),
                (new(-533f, 0.1f,  270f), new(-533f, 0.1f, -210f), 0.45f, 11.0f,  1f, false),
                // Avrupa Sahil Yolu (Sultanahmet <-> Beşiktaş <-> Galata)
                (new(-782f, 0.1f, -220f), new(-782f, 0.1f,  220f), 0.20f, 11.2f,  1f, false),
                (new(-788f, 0.1f,  220f), new(-788f, 0.1f, -220f), 0.65f, 10.4f,  1f, false),
                // Inner Istanbul Boulevards (Söğütlüçeşme, Barbaros, Kennedy Sahil, Tarlabaşı)
                (new(-481f, 0.1f,   36f), new(-481f, 0.1f,  304f), 0.35f,  9.5f,  1f, false),
                (new(-832f, 0.1f,   32f), new(-832f, 0.1f,  144f), 0.50f,  9.2f,  1f, false),
                (new(-968f, 0.1f, -269f), new(-778f, 0.1f, -269f), 0.40f, 10.2f,  1f, false),
                (new(-962f, 0.1f,   38f), new(-962f, 0.1f,  280f), 0.55f,  9.8f,  1f, false)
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
                TintTrafficCarBody(carGo, carPaints[i % carPaints.Length]);
                EnsureDrivableTrigger(carGo, $"ist_traffic_car_{i:00}");

                _trafficCars.Add(new MovingTrafficCar
                {
                    Root = carGo.transform,
                    Start = r.a,
                    End = r.b,
                    T = r.t0,
                    Speed = r.speed,
                    Dir = r.dir,
                    FollowsBridge = r.bridge
                });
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
                (new(-524f, 0.08f, -142f), 180f), (new(-524f, 0.08f, -196f),   0f),
                (new(-489f, 0.08f, -110f),   0f),
                // Beşiktaş
                (new(-792f, 0.08f,   82f),   0f), (new(-792f, 0.08f,  118f), 180f),
                (new(-840f, 0.08f,   76f),   0f),
                // Galata & Beyoğlu
                (new(-818f, 0.08f,  188f),  90f), (new(-838f, 0.08f,  252f), -90f),
                (new(-920f, 0.08f,  210f),   0f),
                // Sultanahmet & Kapalıçarşı
                (new(-818f, 0.08f, -188f), -90f), (new(-892f, 0.08f, -188f),  90f),
                (new(-860f, 0.08f, -266f),  90f)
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

            Material redCartMat = MakeMat("MAT_IstSimitCartRed", new Color(0.84f, 0.14f, 0.14f), 0.38f, "fabric_linen_albedo");
            Material foliageMat = MakeMat("MAT_IstPlaneFoliage", new Color(0.22f, 0.44f, 0.20f), 0.15f, "ph_grass_albedo", normalTex: "ph_grass_normal", bumpScale: 0.4f);

            // A. 14 REAL SITTABLE WOODEN & IRON BENCHES (2 per Istanbul neighborhood!)
            (Vector3 pos, float yaw, string id)[] benches =
            {
                (new(-536f, 0.12f,  204f),  90f, "seat_ist_kadikoy_1"),
                (new(-524f, 0.12f,  218f), 180f, "seat_ist_kadikoy_2"),
                (new(-558f, 0.24f,  272f), -90f, "seat_ist_moda_1"),
                (new(-558f, 0.24f,  288f), -90f, "seat_ist_moda_2"),
                (new(-562f, 0.24f, -162f), -90f, "seat_ist_uskudar_1"),
                (new(-562f, 0.24f, -178f), -90f, "seat_ist_uskudar_2"),
                (new(-798f, 0.16f,   94f),  90f, "seat_ist_besiktas_1"),
                (new(-812f, 0.16f,  106f), -90f, "seat_ist_besiktas_2"),
                (new(-844f, 0.16f,  186f), -90f, "seat_ist_galata_1"),
                (new(-864f, 0.16f,  206f),  90f, "seat_ist_galata_2"),
                (new(-838f, 0.16f, -184f), -90f, "seat_ist_sultanahmet_1"),
                (new(-838f, 0.16f, -206f), -90f, "seat_ist_sultanahmet_2"),
                (new(-926f, 0.16f, -191f), 180f, "seat_ist_kapalicarsi_1"),
                (new(-944f, 0.16f, -199f),   0f, "seat_ist_kapalicarsi_2")
            };

            for (int i = 0; i < benches.Length; i++)
            {
                var b = benches[i];
                var bGo = new GameObject($"IstanbulBench_{i:00}");
                bGo.transform.SetParent(root, false);
                bGo.transform.SetPositionAndRotation(b.pos, Quaternion.Euler(0f, b.yaw, 0f));
                _culledPropsAndShops.Add(bGo.transform);

                Box("SeatSlats", bGo.transform, new Vector3(0f, 0.44f, 0f),     new Vector3(1.85f, 0.08f, 0.56f), _woodMat, col: true);
                Box("BackSlats", bGo.transform, new Vector3(0f, 0.80f, -0.25f), new Vector3(1.85f, 0.42f, 0.07f), _woodMat, col: false);
                Box("LegL",      bGo.transform, new Vector3(-0.78f, 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.52f), _darkFrameMat, col: false);
                Box("LegR",      bGo.transform, new Vector3( 0.78f, 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.52f), _darkFrameMat, col: false);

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
                (new(-520f, 0.12f,  214f), 180f, "ist_cart_kadikoy",     "KADIKÖY SİMİTÇİSİ",     "KADIKÖY SIMIT CART",     "Çıtır Simit & Çay",     "Crispy Simit & Tea"),
                (new(-544f, 0.20f,  282f), -90f, "ist_cart_moda",        "MODA KESTANECİSİ",      "MODA CHESTNUT CART",     "Közde Sıcak Kestane",   "Hot Roasted Chestnuts"),
                (new(-554f, 0.20f, -160f), -90f, "ist_cart_uskudar",     "ÜSKÜDAR SİMİTÇİSİ",     "ÜSKÜDAR SIMIT CART",     "Sıcak Simit & Peynir",  "Warm Simit & Cheese"),
                (new(-798f, 0.14f,  106f),  90f, "ist_cart_besiktas",    "BEŞİKTAŞ SİMİTÇİSİ",    "BEŞİKTAŞ SIMIT CART",    "Taze Susamlı Simit",    "Fresh Sesame Simit"),
                (new(-848f, 0.14f,  204f), -90f, "ist_cart_galata",      "İSTİKLAL KESTANECİSİ",  "ISTIKLAL CHESTNUT CART", "Közde Kestane & Mısır", "Roasted Chestnuts & Corn"),
                (new(-834f, 0.14f, -192f), -90f, "ist_cart_sultanahmet", "SULTANAHMET SİMİTÇİSİ", "SULTANAHMET SIMIT CART", "Tarihi Meydan Simidi",  "Historic Square Simit"),
                (new(-922f, 0.14f, -195f),  90f, "ist_cart_kapalicarsi", "KAPALIÇARŞI ŞERBETÇİ",  "BAZAAR SHERBET CART",    "Osmanlı Şerbeti & Simit","Ottoman Sherbet & Simit")
            };

            for (int i = 0; i < carts.Length; i++)
            {
                var c = carts[i];
                var cGo = new GameObject($"IstanbulCart_{i:00}");
                cGo.transform.SetParent(root, false);
                cGo.transform.SetPositionAndRotation(c.pos, Quaternion.Euler(0f, c.yaw, 0f));
                _culledPropsAndShops.Add(cGo.transform);

                Box("CartBase",   cGo.transform, new Vector3(0f, 0.52f, 0f),  new Vector3(1.55f, 0.72f, 0.92f), redCartMat, col: true);
                Box("GlassCase",  cGo.transform, new Vector3(0f, 1.18f, 0f),  new Vector3(1.42f, 0.62f, 0.80f), _glassMat, col: false);
                Box("SimitGlow",  cGo.transform, new Vector3(0f, 1.05f, 0f),  new Vector3(1.10f, 0.24f, 0.55f), _litWindowMat, col: false);
                Box("CanopyRoof", cGo.transform, new Vector3(0f, 1.98f, 0f),  new Vector3(1.75f, 0.16f, 1.12f), redCartMat, col: false);
                Box("PoleFL",     cGo.transform, new Vector3(-0.72f, 1.45f,  0.40f), new Vector3(0.05f, 1.05f, 0.05f), _darkFrameMat, col: false);
                Box("PoleFR",     cGo.transform, new Vector3( 0.72f, 1.45f,  0.40f), new Vector3(0.05f, 1.05f, 0.05f), _darkFrameMat, col: false);
                Box("PoleBL",     cGo.transform, new Vector3(-0.72f, 1.45f, -0.40f), new Vector3(0.05f, 1.05f, 0.05f), _darkFrameMat, col: false);
                Box("PoleBR",     cGo.transform, new Vector3( 0.72f, 1.45f, -0.40f), new Vector3(0.05f, 1.05f, 0.05f), _darkFrameMat, col: false);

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
                new(-830f, 0f,-168f), new(-830f, 0f,-224f), new(-884f, 0f,-162f), new(-918f, 0f,-218f), new(-954f, 0f,-174f)
            };
            var trunks = new SceneryMesh();
            var leaves = new SceneryMesh();
            var planters = new SceneryMesh();
            for (int i = 0; i < treeSpots.Length; i++)
            {
                Vector3 tp = treeSpots[i];
                planters.Box(tp + new Vector3(0f, 0.24f, 0f), new Vector3(1.9f, 0.48f, 1.9f), Color.white);
                trunks.Tube(tp + Vector3.up * 0.2f, tp + Vector3.up * 4.2f, 0.26f, new Color(0.54f, 0.38f, 0.24f), 7);
                leaves.Box(tp + new Vector3(0f, 5.2f, 0f), new Vector3(3.6f, 2.4f, 3.6f), new Color(0.24f, 0.46f, 0.20f));
                leaves.Box(tp + new Vector3(0.4f, 6.2f, -0.3f), new Vector3(2.6f, 1.8f, 2.6f), new Color(0.30f, 0.54f, 0.24f));
            }
            _treeBatchRootGo = new GameObject("Istanbul_TreeBatches");
            for (int i = 0; i < treeSpots.Length; i++)
            {
                GameObject tCol = new GameObject($"TreePlanterCol_{i:00}");
                tCol.transform.SetParent(_treeBatchRootGo.transform, false);
                tCol.transform.position = treeSpots[i];
                BoxCollider pCol = tCol.AddComponent<BoxCollider>();
                pCol.center = new Vector3(0f, 1.25f, 0f);
                pCol.size = new Vector3(1.86f, 2.50f, 1.86f);
            }
            _treeBatchRootGo.transform.SetParent(root, false);
            AttachBatch(_treeBatchRootGo.transform, "Istanbul_TreePlanters", planters, _stonePlinthMat);
            AttachBatch(_treeBatchRootGo.transform, "Istanbul_TreeTrunks",   trunks,   _woodMat);
            AttachBatch(_treeBatchRootGo.transform, "Istanbul_TreeCanopies", leaves,   foliageMat);
        }

        private void AttachBatch(Transform parent, string name, SceneryMesh sm, Material mat)
        {
            Mesh mesh = sm.Finish(name);
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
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
                ("Tombili (Yelkenli)",    new(-526f, 0.14f,  208f), new(0.84f, 0.56f, 0.28f)),
                ("Mırmır (Yelkenli)",     new(-508f, 0.14f,  198f), new(0.28f, 0.28f, 0.30f)),
                ("Moda Tekiri",          new(-550f, 0.24f,  278f), new(0.68f, 0.58f, 0.46f)),
                ("Pati (Moda)",          new(-532f, 0.14f,  266f), new(0.92f, 0.90f, 0.86f)),
                ("Salacak Sarmanı",      new(-556f, 0.24f, -166f), new(0.90f, 0.58f, 0.22f)),
                ("Kızkulesi (Sazlık İskelesi)",  new(-544f, 0.14f, -176f), new(0.86f, 0.84f, 0.80f)),
                ("Kartal Kedi",          new(-802f, 0.16f,   98f), new(0.18f, 0.18f, 0.20f)),
                ("Çarşı (Martı Limanı)",     new(-824f, 0.14f,  112f), new(0.76f, 0.52f, 0.30f)),
                ("Gözcü Beyazı",        new(-852f, 0.16f,  192f), new(0.95f, 0.94f, 0.92f)),
                ("Tramvay (Batı Çarşı)",   new(-832f, 0.14f,  222f), new(0.62f, 0.44f, 0.30f)),
                ("Gli (Eski Meydan)",    new(-844f, 0.16f, -196f), new(0.58f, 0.52f, 0.46f)),
                ("Ayasofya",             new(-830f, 0.14f, -166f), new(0.88f, 0.62f, 0.28f)),
                ("Lokum (Kemerli Çarşı)",  new(-930f, 0.16f, -194f), new(0.86f, 0.72f, 0.54f)),
                ("Çaycı (Kemerli Çarşı)",  new(-942f, 0.16f, -196f), new(0.32f, 0.26f, 0.22f))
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

        private GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (!col) Destroy(go.GetComponent<Collider>());
            return go;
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
