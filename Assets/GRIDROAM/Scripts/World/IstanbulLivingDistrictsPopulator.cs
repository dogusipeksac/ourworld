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
    public sealed class IstanbulLivingDistrictsPopulator : MonoBehaviour
    {
        public static IstanbulLivingDistrictsPopulator Instance { get; private set; }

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

        private readonly Dictionary<InteractableTrigger, ShopSpec> _shopCounters = new(12);
        private readonly List<StrollingNpc> _npcs = new(16);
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
            go.AddComponent<IstanbulLivingDistrictsPopulator>();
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
            SpawnLivingIstanbulCitizens();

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

            for (int i = 0; i < _npcs.Count; i++)
            {
                StrollingNpc n = _npcs[i];
                if (n.Root == null) continue;
                float distSq = (playerPos - n.Center).sqrMagnitude;
                bool active = distSq <= 145f * 145f;
                if (doCull && n.Root.gameObject.activeSelf != active)
                {
                    n.Root.gameObject.SetActive(active);
                }
                if (!active) continue;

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
            var m = new Material(_litShader) { name = name };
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
                ("atm_istanbul_kadikoy",     "Kadıköy Boğa ATM",    new(-520f, 0f,  198f), -90f),
                ("atm_istanbul_uskudar",     "Üsküdar Sahil ATM",   new(-522f, 0f, -162f), -90f),
                ("atm_istanbul_besiktas",    "Beşiktaş Çarşı ATM",  new(-794f, 0f,   94f),  90f),
                ("atm_istanbul_galata",      "Galata Beyoğlu ATM",  new(-824f, 0f,  186f), 180f),
                ("atm_istanbul_sultanahmet", "Sultanahmet ATM",     new(-824f, 0f, -186f),   0f)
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
                ("Defne (Kadıköy)",    new(-522f, 0.08f,  206f), Vector3.forward, 10f, "Kadıköy Boğa'da arkadaşlarla buluşuyoruz!", "Meeting friends at Kadıköy Bull Square!", new(0.76f, 0.28f, 0.34f)),
                ("Kaan (Kadıköy)",     new(-515f, 0.08f,  212f), Vector3.right,    8f, "Süpermarketten taze kahvaltılık aldım.", "Grabbed fresh groceries from the market.", new(0.18f, 0.34f, 0.56f)),
                ("Selin (Moda)",       new(-548f, 0.08f,  276f), Vector3.forward, 12f, "Moda İskelesi'nde gün batımı bambaşka!", "Sunset at Moda Pier is unbeatable!", new(0.22f, 0.56f, 0.48f)),
                ("Mert (Moda)",        new(-542f, 0.08f,  284f), Vector3.forward,  9f, "Moda Fırın'dan sıcak simit kokusu geliyor.", "Fresh simit smell from Moda Bakery!", new(0.42f, 0.34f, 0.26f)),
                ("Hüseyin (Üsküdar)",  new(-552f, 0.08f, -168f), Vector3.forward, 14f, "Kız Kulesi'ne karşı çay gibisi yok.", "Nothing beats tea facing Maiden's Tower.", new(0.26f, 0.30f, 0.38f)),
                ("Ayşe (Üsküdar)",     new(-544f, 0.08f, -174f), Vector3.forward, 11f, "Vapur birazdan iskeleye yanaşacak!", "The Bosphorus ferry is arriving soon!", new(0.66f, 0.44f, 0.24f)),
                ("Emre (Beşiktaş)",    new(-800f, 0.08f,  102f), Vector3.forward, 12f, "Beşiktaş Çarşı'da kahvaltı zamanı!", "Breakfast time in Beşiktaş Bazaar!", new(0.14f, 0.16f, 0.18f)),
                ("Zeynep (Beşiktaş)",  new(-812f, 0.08f,   96f), Vector3.forward, 10f, "Dolmabahçe Saat Kulesi harika görünüyor.", "Dolmabahçe Clock Tower looks amazing.", new(0.82f, 0.78f, 0.72f)),
                ("Can (Galata)",       new(-848f, 0.08f,  196f), Vector3.forward, 14f, "İstiklal Tramvayı geliyor, kenara!", "Here comes the Istiklal Tram!", new(0.48f, 0.20f, 0.24f)),
                ("Elif (Beyoğlu)",     new(-862f, 0.08f,  190f), Vector3.forward, 12f, "Galata Kulesi'nden tüm İstanbul görünüyor!", "You can see all of Istanbul from Galata!", new(0.24f, 0.42f, 0.58f)),
                ("Mustafa (Sultanahmet)", new(-842f, 0.08f,-192f), Vector3.forward, 14f, "Tarihi Yarımada'ya hoş geldiniz!", "Welcome to the Historic Peninsula!", new(0.32f, 0.36f, 0.28f)),
                ("Elena (Turist)",     new(-852f, 0.08f, -182f), Vector3.right,   10f, "Sultanahmet Camii'nin 6 minaresi muhteşem!", "The 6 minarets of Blue Mosque are stunning!", new(0.74f, 0.52f, 0.26f)),
                ("Kemal Usta (Çarşı)", new(-932f, 0.08f, -195f), Vector3.right,   10f, "Buyurun Kapalıçarşı'ya, taze lokum ve halı var!", "Welcome to Grand Bazaar, fresh delight & carpets!", new(0.58f, 0.24f, 0.18f)),
                ("Derya (Çarşı)",      new(-942f, 0.08f, -192f), Vector3.right,    8f, "Mozaik lambalar akşam çok güzel parlıyor.", "The mosaic lanterns glow beautifully!", new(0.28f, 0.50f, 0.56f))
            };

            Transform root = new GameObject("Istanbul_LivingCitizens").transform;
            root.SetParent(transform, false);

            for (int i = 0; i < citizens.Length; i++)
            {
                var c = citizens[i];
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, root);
                hum.gameObject.SetActive(true);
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
