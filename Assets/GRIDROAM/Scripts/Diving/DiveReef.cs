using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace OurWorld.Diving
{
    /// <summary>
    /// The deep dive site off the east pier: a coral shelf, a drop-off and a sand plain with a wooden wreck.
    /// The ocean builder leaves a hole in its flat sea bed for it and asks <see cref="FloorAt"/> for the depth.
    /// </summary>
    public sealed class DiveReef : MonoBehaviour
    {
        public static DiveReef Instance { get; private set; }
        public const float X0 = 606f, X1 = 872f, Z0 = -85f, Z1 = 85f;
        private const float Skirt = 26f, Cell = 2f, EdgeY = IslandDesertedOceanBuilder.OceanFloorY, SurfaceY = IslandDesertedOceanBuilder.OceanSurfaceY;
        public static readonly Vector3 WreckAt = new Vector3(742f, 0f, 22f);
        /// <summary>xyz base centre, w radius of sea stacks; the ocean builder fills it in.</summary>
        public static readonly List<Vector4> SeaStacks = new List<Vector4>();

        /// <summary>End of the east pier, the easiest way into the water.</summary>
        public static Vector3 PierEntry
        {
            get { Vector2 c = IslandDesertedOceanBuilder.CoastPointAtAngle(0f, 10f); return new Vector3(c.x + 5f, .6f, c.y); }
        }

        public enum ItemKind { Pearl, Amphora, Chest, Relic }
        public sealed class Item { public string Key; public int Id; public ItemKind Kind; public Transform Tr; public bool Taken; public Transform Lid; }
        public readonly List<Item> Items = new List<Item>();

        private readonly List<(Renderer r, Vector3 c)> _chunks = new List<(Renderer, Vector3)>();
        private readonly List<Object> _owned = new List<Object>();
        private Material _mat, _creature;
        private float _cull;
        private int _day = -2;
        private InteractableTrigger _diveMasterTrigger;
        private SimulationHostNpc _diveMasterNpc;
        private bool _subscribed;

        private static bool InReef(float x, float z) => x > X0 && x < X1 && z > Z0 && z < Z1;
        /// <summary>Any site with a deep floor: the reef, the Bosphorus Strait or one of the wreck yards.</summary>
        public static bool Contains(float x, float z) => InReef(x, z) || BosphorusBathymetry.InStrait(x, z) || SeaWrecks.At(x, z) != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; SeaStacks.Clear(); }

        /// <summary>World height of the sea bed at a point of the site (the flat bed outside it).</summary>
        public static float FloorAt(float x, float z)
        {
            if (BosphorusBathymetry.InStrait(x, z)) return BosphorusBathymetry.FloorAt(x, z);
            if (!InReef(x, z)) return SeaWrecks.At(x, z)?.FloorAt(x, z) ?? EdgeY;
            float u = x - X0;
            // The drop-off line wanders so the wall has bays and noses.
            float wall = 47f + Mathf.Sin(z * .055f) * 9f + Mathf.Sin(z * .13f + 1.3f) * 4f;
            float shelf = Mathf.Lerp(-5.8f, -11.4f, Mathf.SmoothStep(0f, 1f, u / wall));
            float plain = Mathf.Lerp(-22.5f, -35.8f, Mathf.SmoothStep(0f, 1f, (u - wall) / 120f));
            float y = Mathf.Lerp(shelf, plain, Mathf.SmoothStep(0f, 1f, (u - wall) / 13f));
            float rough = Mathf.Lerp(1f, .35f, Mathf.InverseLerp(wall + 8f, wall + 30f, u));
            y += (Mathf.PerlinNoise(x * .06f + 11f, z * .06f + 4f) - .5f) * 4.6f * rough + (Mathf.PerlinNoise(x * .19f, z * .19f + 9f) - .5f) * 1.9f * rough;
            // Sea mounts out on the plain.
            y += 9f * Mathf.Exp(-((x - 792f) * (x - 792f) + (z + 38f) * (z + 38f)) / 190f) + 6f * Mathf.Exp(-((x - 700f) * (x - 700f) + (z + 52f) * (z + 52f)) / 90f);
            float edge = Mathf.Min(Mathf.Min(u / 10f, (X1 - x) / 24f), Mathf.Min((z - Z0) / 24f, (Z1 - z) / 24f));
            return Mathf.Lerp(EdgeY, Mathf.Min(y, EdgeY - .3f), Mathf.SmoothStep(0f, 1f, edge));
        }

        private static Vector3 Normal(float x, float z)
        {
            const float e = .7f;
            return new Vector3(FloorAt(x - e, z) - FloorAt(x + e, z), 2f * e, FloorAt(x, z - e) - FloorAt(x, z + e)).normalized;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<OurWorld.Player.PlayerModeController>() == null) return;
            new GameObject("OurWorld_DiveReef").AddComponent<DiveReef>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            _mat = new Material(Resources.Load<Shader>("Diving/DiveScenery")) { name = "DiveScenery" };
            _creature = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "DiveItems" };
            _owned.Add(_mat); _owned.Add(_creature);
            Shader.SetGlobalFloat("_DiveSurfaceY", SurfaceY);
            BuildFloor();
            BuildLife(new Random(1907));
            BuildStrait(new Random(1973));
            BuildWreck();
            BuildItems(new Random(77));
            foreach (SeaWrecks.Yard y in SeaWrecks.Yards) BuildYard(y, new Random(y.Id.Length * 31 + 5));
            BuildRelics();
            foreach (Vector4 s in SeaStacks)
            {
                if (!Contains(s.x, s.z)) continue;
                var go = new GameObject("SeaStackCollider");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(s.x, -18f, s.z);
                var cap = go.AddComponent<CapsuleCollider>();
                cap.radius = s.w * .82f; cap.height = 80f;
            }
            BuildPierDiveMaster();
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleDiveMasterInteracted;
            }
            foreach (Object o in _owned) if (o != null) Destroy(o);
            if (Instance == this) Instance = null;
        }

        private void BuildPierDiveMaster()
        {
            Vector3 pierSpot = PierEntry + new Vector3(1.6f, 0f, -1.25f);
            GameObject hostRoot = new GameObject("EastPier_DiveMasterStation");
            hostRoot.transform.SetParent(transform, false);
            hostRoot.transform.position = pierSpot;

            _diveMasterNpc = SimulationHostNpc.Spawn(
                hostRoot.transform,
                "DiveMasterNpc_Derya",
                Vector3.zero,
                315f,
                "Kaptan Derya",
                CharacterArchetype.CasualMale,
                new Color(0.10f, 0.48f, 0.62f),
                new Color(0.10f, 0.14f, 0.20f),
                paletteSeed: 14,
                ambientGreetingTr: "Selam Deniz! Resif ve batık dalışı yapacaksan önce yanıma uğra!",
                ambientGreetingEn: "Ahoy Deniz! Come talk to me before diving the coral reef and wreck!",
                snapToGround: true);

            _diveMasterTrigger = hostRoot.AddComponent<InteractableTrigger>();
            _diveMasterTrigger.Configure(InteractableKind.TownCitizen, "dive_pier_master", "ui.btn.talk", 3.2f);
            _diveMasterTrigger.SetCustomPrompt("💬 Kaptan Derya ile konuş · Dalış Rehberi", "💬 Talk to Capt. Derya · Dive Briefing");

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                mode.OnInteracted += HandleDiveMasterInteracted;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void HandleDiveMasterInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig != _diveMasterTrigger) return;
            bool en = LocalizationService.IsEnglish;
            float maxAir = FishingSimulationEconomy.MaxOxygenSeconds;

            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = _diveMasterNpc,
                FallbackSpeaker = _diveMasterTrigger.transform,
                NpcName = "Kaptan Derya",
                RoleTr = "Baş Dalış Eğitmeni  ·  Doğu Mercan İskelesi",
                RoleEn = "Master Dive Instructor  ·  East Coral Pier",
                BadgeTr = $"Hava: {Mathf.RoundToInt(maxAir)} sn · Batık -28m",
                BadgeEn = $"Air: {Mathf.RoundToInt(maxAir)}s · Wreck -28m",
                AccentColor = new Color(0.20f, 0.80f, 0.90f, 1f),
                IsCurrentlyActive = false,

                GreetingTr = "İskeleye hoş geldin Deniz! Bugün su altı görüşü cam gibi; mercan duvarı ve doğudaki ahşap batık hazinelerle dolu. Dalışa mı hazırlanıyorsun?",
                GreetingEn = "Welcome to the pier, Deniz! Visibility underwater is crystal clear today — the coral drop-off and wooden wreck out east are waiting. Ready to dive?",
                WantStartChoiceTr = "1. Kaptan, dalışa başlamak istiyorum",
                WantStartChoiceEn = "1. Captain, I want to start diving",
                PlayerWantStartLineTr = "Merhaba Kaptan Derya, dalış yapmak istiyorum. Aşağıda ne yapmam gerekiyor?",
                PlayerWantStartLineEn = "Hi Captain Derya, I'd like to go diving. What do I need to know down there?",
                BriefingTr = "İskelenin ucundan suya atla; derin suda yüzeydeyken Alçal (C / ▼) veya Boşluk tuşuyla dalışa geçersin. Baktığın yöne yüzersin, fenerini L ile açabilir, zıpkınla balık avlayabilir, deniz tabanındaki inci istiridyelerini, amforaları ve -28 metredeki batık sandıklarını toplayabilirsin!",
                BriefingEn = "Step off the end of the pier into deep water and press Dive/Down (C / ▼ or Space) at the surface. Swim where you look, toggle your torch with L, hunt with the speargun, and gather pearl clams, amphorae and treasure chests around the -28 m wreck!",
                ConfirmStartChoiceTr = "1. Anlaşıldı kaptan, suya iniyorum! ▶",
                ConfirmStartChoiceEn = "1. Understood Captain, heading into the water! ▶",
                StartSendOffTr = "Nefesine ve çıkış hızına dikkat et Deniz, bol şans!",
                StartSendOffEn = "Watch your air gauge and ascent speed, Deniz — happy diving!",
                TipReplyTr = "Derinden yüzeye çıkarken çok hızlı yükselme (vurgun uyarısına dikkat et) ve hava göstergen %25'e inmeden yüzeye dön. Tüp ve zıpkın seviyeni balıkçı pazarından yükseltebilirsin!",
                TipReplyEn = "Don't ascend too fast from deep water, and head up before your air drops below 25%. You can upgrade your scuba tank and harpoon at the fish market!",
                OnStartConfirmed = () =>
                {
                    PhonePanelController.Instance?.SetCustomWaypoint(
                        WreckAt,
                        en ? "Sunken Reef Wreck (-28m)" : "Mercan Resifi Batığı (-28m)");
                    PlayerModeController.Instance?.RaiseStatusMessage(en
                        ? "🤿 Walk off the end of the pier into the sea and press Dive (Space / ▼)! Wreck pinned on compass."
                        : "🤿 İskelenin ucundan suya girip Dalış (Boşluk / ▼) tuşuna bas! Batık pusulana işaretlendi.");
                }
            });
        }

        private MeshRenderer Commit(string name, DiveMesh mesh, bool solid)
        {
            if (mesh.Count == 0) return null;
            Mesh m = mesh.Build(name);
            _owned.Add(m);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (solid) go.AddComponent<MeshCollider>().sharedMesh = m;
            _chunks.Add((r, m.bounds.center));
            r.enabled = false;
            return r;
        }

        private void BuildFloor()
        {
            BuildFloor(X0, X1, Z0, Z1, true);
        }

        private void BuildFloor(float X0, float X1, float Z0, float Z1, bool shelf)
        {
            Color sand = new Color(.60f, .54f, .43f), deepSand = new Color(.60f, .57f, .49f), rock = new Color(.42f, .40f, .36f), algae = new Color(.36f, .42f, .22f), pink = new Color(.62f, .38f, .40f);
            const float chunk = 50f;
            for (float cx = X0 - Skirt; cx < X1 + Skirt - .1f; cx += chunk)
                for (float cz = Z0 - Skirt; cz < Z1 + Skirt - .1f; cz += chunk)
                {
                    int nx = Mathf.RoundToInt((Mathf.Min(cx + chunk, X1 + Skirt) - cx) / Cell), nz = Mathf.RoundToInt((Mathf.Min(cz + chunk, Z1 + Skirt) - cz) / Cell);
                    var m = new DiveMesh();
                    for (int i = 0; i <= nx; i++)
                        for (int j = 0; j <= nz; j++)
                        {
                            float x = cx + i * Cell, z = cz + j * Cell, y = FloorAt(x, z);
                            float steep = 1f - Normal(x, z).y;
                            float patch = Mathf.PerlinNoise(x * .11f + 5f, z * .11f);
                            Color c = Color.Lerp(sand, deepSand, Mathf.InverseLerp(-6f, -34f, y));
                            float stone = Mathf.Clamp01(steep * 5f - .25f) + (shelf && x - X0 < 62f || !shelf && patch > .6f ? Mathf.Clamp01((patch - .52f) * 5f) : 0f);
                            c = Color.Lerp(c, Color.Lerp(Color.Lerp(rock, algae, Mathf.PerlinNoise(x * .3f, z * .3f)), pink, Mathf.Clamp01((patch - .62f) * 4f)), Mathf.Clamp01(stone));
                            // The skirt lies just above the ocean builder's flat bed.
                            m.V(new Vector3(x, Contains(x, z) ? y : EdgeY + .05f, z), c);
                        }
                    for (int i = 0; i < nx; i++)
                        for (int j = 0; j < nz; j++) { int a = i * (nz + 1) + j; m.Q(a, a + 1, a + nz + 2, a + nz + 1); }
                    Commit("ReefFloor", m, true);
                }
        }

        /// <summary>
        /// The Bosphorus Strait seabed: real sculpted bathymetry (coastal shallows, basalt drop-off,
        /// deep central shipping channel &amp; discovery pockets) with solid MeshColliders and 3-LOD
        /// Blender underwater kit props (Sunken Taka, amphorae, basalt reefs, Posidonia kelp &amp; starfish).
        /// </summary>
        private void BuildStrait(Random r)
        {
            const float x0 = BosphorusBathymetry.XMin, x1 = BosphorusBathymetry.XMax, z0 = BosphorusBathymetry.ZMin;
            const float w = (x1 - x0) / 4f, l = 44f;
            Color shallowSand = new Color(.64f, .57f, .44f);
            Color slopeRock = new Color(.35f, .37f, .33f);
            Color deepSilt = new Color(.25f, .31f, .30f);
            Color weed = new Color(.27f, .38f, .19f);

            for (int cx = 0; cx < 4; cx++)
                for (int cz = 0; cz < 20; cz++)
                {
                    var ground = new DiveMesh();
                    var stones = new DiveMesh();
                    float ox = x0 + cx * w, oz = z0 + cz * l;
                    const int n = 20;
                    for (int i = 0; i <= n; i++)
                        for (int j = 0; j <= n; j++)
                        {
                            float x = ox + w * i / n, z = oz + l * j / n;
                            float y = BosphorusBathymetry.FloorAt(x, z);
                            float steep = 1f - BosphorusBathymetry.NormalAt(x, z).y;
                            float patch = Mathf.PerlinNoise(x * .055f + 9f, z * .055f + 3f);
                            Color c = Color.Lerp(shallowSand, deepSilt, Mathf.InverseLerp(-2.5f, -21.5f, y));
                            float rockMask = Mathf.Clamp01(steep * 4.2f - 0.12f) + Mathf.Clamp01((patch - 0.62f) * 2.2f) * 0.45f;
                            c = Color.Lerp(c, slopeRock, Mathf.Clamp01(rockMask));
                            if (y > -6.5f)
                            {
                                float weedMask = Mathf.Clamp01((Mathf.PerlinNoise(x * .12f + 70f, z * .12f) - .56f) * 4.5f);
                                c = Color.Lerp(c, weed, weedMask * 0.72f);
                            }
                            c *= (.90f + .18f * Mathf.PerlinNoise(x * .6f, z * .6f));
                            ground.V(new Vector3(x, y, z), c);
                        }
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < n; j++) { int a = i * (n + 1) + j; ground.Q(a, a + 1, a + n + 2, a + n + 1); }

                    // Quay masonry courses extending down into the coastal shelf
                    if (cx == 0 || cx == 3)
                    {
                        float qx = cx == 0 ? x0 + .42f : x1 - .42f;
                        for (int k = 0; k < 11; k++)
                        {
                            float qz = oz + (k + .5f) * 4f;
                            float bedY = BosphorusBathymetry.FloorAt(qx, qz);
                            for (int c = 0; c < 6; c++)
                            {
                                float cy = bedY + 0.15f + c * .54f;
                                if (cy > -0.08f) break;
                                ground.Box(
                                    new Vector3(qx, cy, oz + (k + .5f + (c & 1) * .5f) * 4f),
                                    new Vector3(.24f, .52f, 3.95f),
                                    Color.Lerp(new Color(.26f, .34f, .22f), new Color(.56f, .52f, .44f), c / 5f) * R(r, .84f, 1.06f));
                            }
                        }
                    }

                    // Natural scattered seabed stones (keeping discovery pocket centers clear)
                    for (int k = 0; k < 7; k++)
                    {
                        float x = R(r, ox + 1.8f, ox + w - 1.8f), z = R(r, oz + 1.8f, oz + l - 1.8f);
                        if (Vector2.Distance(new Vector2(x, z), BosphorusBathymetry.TakaPocketCenter) < 9.5f) continue;
                        if (Mathf.PerlinNoise(x * .055f + 9f, z * .055f + 3f) < .46f) continue;
                        float s = R(r, .28f, .78f);
                        stones.At = Matrix4x4.TRS(new Vector3(x, BosphorusBathymetry.FloorAt(x, z) - .10f, z), Quaternion.Euler(0f, R(r, 0f, 360f), 0f), Vector3.one);
                        stones.Blob(new Vector3(0f, s * .22f, 0f), new Vector3(s * R(r, .9f, 1.5f), s * R(r, .5f, .85f), s), new Color(.46f, .44f, .37f), new Color(.24f, .26f, .23f), .3f, k + cz * 7);
                    }

                    // Shallow & mid Posidonia ribbon grass swaying in the current
                    for (int k = 0; k < 56; k++)
                    {
                        float x = R(r, ox, ox + w), z = R(r, oz, oz + l);
                        float y = BosphorusBathymetry.FloorAt(x, z);
                        if (y < -12.5f) continue;
                        if (Mathf.PerlinNoise(x * .12f + 70f, z * .12f) < .56f) continue;
                        ground.At = Matrix4x4.TRS(new Vector3(x, y - .03f, z), Quaternion.Euler(0f, R(r, 0f, 360f), 0f), Vector3.one * R(r, .75f, 1.25f));
                        ground.Phase = x * .4f + z * .3f;
                        for (int b = 0; b < 5; b++)
                        {
                            float a = b * 1.257f, h = R(r, .32f, .68f);
                            Vector3 at = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .09f;
                            Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * .024f;
                            Vector3 tip = at * 2.1f + Vector3.up * h;
                            Color g = new Color(.40f, .55f, .23f);
                            ground.Q(ground.V(at - side, weed * .7f), ground.V(at + side, weed * .7f), ground.V(tip + side * .3f, g, .08f), ground.V(tip - side * .3f, g, .08f));
                        }
                    }

                    Commit("StraitBed", ground, true);
                    Commit("StraitStones", stones, true);
                }

            BuildBosphorusKitPropsAndItems(r);
        }

        private GameObject PlaceBosphorusKitAsset(string modelName, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool solidLod0)
        {
            GameObject prefab = Resources.Load<GameObject>("Diving/BosphorusKit/" + modelName);
            if (prefab == null) return null;
            GameObject go = Instantiate(prefab, parent, false);
            go.name = "Bosph_" + modelName;
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            MeshFilter lod0Filter = null;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = _mat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.enabled = false;
                    _chunks.Add((mr, pos));
                }
                if (lod0Filter == null || mf.name.Contains("LOD0")) lod0Filter = mf;
            }
            if (solidLod0 && lod0Filter != null && lod0Filter.sharedMesh != null)
            {
                var mc = lod0Filter.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = lod0Filter.sharedMesh;
            }
            return go;
        }

        private void BuildBosphorusKitPropsAndItems(Random r)
        {
            Transform kitRoot = new GameObject("Bosphorus_UnderwaterKit").transform;
            kitRoot.SetParent(transform, false);

            // 1. Primary Discovery Landmark: Kiz Kulesi Sunken Wooden Taka at (-604, -8.2m, -148)
            Vector2 taka = BosphorusBathymetry.TakaPocketCenter;
            float takaY = BosphorusBathymetry.FloorAt(taka.x, taka.y);
            PlaceBosphorusKitAsset(
                "Sea_SunkenBoat_Taka",
                kitRoot,
                new Vector3(taka.x, takaY - 0.08f, taka.y),
                Quaternion.Euler(4f, 32f, 11f),
                Vector3.one,
                solidLod0: true);

            // 2. Ancient Amphora Clusters scattered beside the sunken Taka
            Vector2[] amphoraSpots =
            {
                taka + new Vector2(3.1f, -1.9f),
                taka + new Vector2(-3.4f, 1.8f),
                taka + new Vector2(1.4f, 3.6f),
                BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(-2.6f, 1.8f)
            };
            for (int i = 0; i < amphoraSpots.Length; i++)
            {
                Vector2 p = amphoraSpots[i];
                float y = BosphorusBathymetry.FloorAt(p.x, p.y);
                PlaceBosphorusKitAsset(
                    "Sea_AmphoraCluster",
                    kitRoot,
                    new Vector3(p.x, y - 0.04f, p.y),
                    Quaternion.Euler(0f, i * 87f + 22f, 0f),
                    Vector3.one * (0.95f + (i % 2) * 0.18f),
                    solidLod0: false);
            }

            // 3. Sculpted 3-LOD Basalt Reef Rocks along coastal drop-offs, Taka rim, Kiz Kulesi shoal & deep pocket
            var rockSpots = new List<(Vector2 pos, float scale)>();
            for (int i = 0; i < 12; i++)
            {
                float a = i * (Mathf.PI * 2f / 12f) + 0.18f;
                float dist = 12.5f + (i % 3) * 2.4f;
                rockSpots.Add((taka + new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist), 1.05f + (i % 3) * 0.35f));
            }
            for (int i = 0; i < 10; i++)
            {
                float rx = -583.5f - (i % 3) * 4.8f;
                float rz = -172f + i * 6.8f;
                rockSpots.Add((new Vector2(rx, rz), 0.85f + (i % 4) * 0.25f));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 2f / 8f);
                rockSpots.Add((BosphorusBathymetry.KizKulesiCenter + new Vector2(Mathf.Cos(a) * 16.5f, Mathf.Sin(a) * 16.5f), 1.35f + (i % 2) * 0.4f));
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 2f / 8f) + 0.4f;
                float dist = 10.5f + (i % 2) * 5.2f;
                rockSpots.Add((BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist), 1.25f + (i % 3) * 0.35f));
            }
            rockSpots.Add((BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(-4.4f, -3.4f), 1.35f));
            rockSpots.Add((BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(0.8f, -5.2f), 1.15f));
            for (int i = 0; i < rockSpots.Count; i++)
            {
                Vector2 p = rockSpots[i].pos;
                float y = BosphorusBathymetry.FloorAt(p.x, p.y);
                Quaternion slopeRot = Quaternion.FromToRotation(Vector3.up, BosphorusBathymetry.NormalAt(p.x, p.y));
                PlaceBosphorusKitAsset(
                    "Sea_ReefRock_Basalt",
                    kitRoot,
                    new Vector3(p.x, y - 0.14f, p.y),
                    slopeRot * Quaternion.Euler(0f, R(r, 0f, 360f), 0f),
                    Vector3.one * rockSpots[i].scale,
                    solidLod0: true);
            }

            // 4. Swaying 3-LOD Posidonia Kelp clusters in shallow shelf, drop-off & Taka rim
            for (int i = 0; i < 42; i++)
            {
                Vector2 p;
                if (i < 16)
                    p = new Vector2(R(r, -595f, -578f), R(r, -172f, -124f));
                else if (i < 30)
                {
                    float a = R(r, 0f, 6.283f), d = R(r, 7.5f, 16.5f);
                    p = taka + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                }
                else
                {
                    float a = R(r, 0f, 6.283f), d = R(r, 5.5f, 14f);
                    p = BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
                }
                float y = BosphorusBathymetry.FloorAt(p.x, p.y);
                PlaceBosphorusKitAsset(
                    "Sea_Kelp_Posidonia",
                    kitRoot,
                    new Vector3(p.x, y - 0.04f, p.y),
                    Quaternion.Euler(0f, R(r, 0f, 360f), 0f),
                    Vector3.one * R(r, 0.85f, 1.45f),
                    solidLod0: false);
            }

            // 5. Mediterranean Red Starfish resting on shallow rocks & near the Taka
            for (int i = 0; i < 14; i++)
            {
                Vector2 p = i < 7
                    ? new Vector2(R(r, -594f, -579f), R(r, -162f, -134f))
                    : taka + new Vector2(R(r, -8f, 8f), R(r, -8f, 8f));
                float y = BosphorusBathymetry.FloorAt(p.x, p.y);
                Quaternion slopeRot = Quaternion.FromToRotation(Vector3.up, BosphorusBathymetry.NormalAt(p.x, p.y));
                PlaceBosphorusKitAsset(
                    "Sea_Starfish_Red",
                    kitRoot,
                    new Vector3(p.x, y + 0.02f, p.y),
                    slopeRot * Quaternion.Euler(0f, R(r, 0f, 360f), 0f),
                    Vector3.one * R(r, 0.9f, 1.35f),
                    solidLod0: false);
            }

            // 6. Bosphorus Discovery Collectibles (integrated into DiveReef.Items!)
            Vector2 chestAt = taka + new Vector2(2.4f, 0.9f);
            CreateItem(ItemKind.Chest, 60, new Vector3(chestAt.x, BosphorusBathymetry.FloorAt(chestAt.x, chestAt.y) - 0.02f, chestAt.y), 118f).Key = "bosphorus_taka";
            Vector2 ampAt = taka + new Vector2(-2.2f, -1.6f);
            CreateItem(ItemKind.Amphora, 61, new Vector3(ampAt.x, BosphorusBathymetry.FloorAt(ampAt.x, ampAt.y), ampAt.y), 42f);
            CreateItem(ItemKind.Pearl, 62, new Vector3(-586.5f, BosphorusBathymetry.FloorAt(-586.5f, -145f), -145f), 25f);
            Vector2 deepChest = BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(-1.4f, -1.1f);
            CreateItem(ItemKind.Chest, 63, new Vector3(deepChest.x, BosphorusBathymetry.FloorAt(deepChest.x, deepChest.y) - 0.02f, deepChest.y), 75f).Key = "bosphorus_bridge_deep";
            Vector2 deepAmp = BosphorusBathymetry.BridgeDeepPocketCenter + new Vector2(2.4f, 1.5f);
            CreateItem(ItemKind.Amphora, 64, new Vector3(deepAmp.x, BosphorusBathymetry.FloorAt(deepAmp.x, deepAmp.y), deepAmp.y), 155f);
        }

        // --- Coral, sponge, rock and seagrass ---------------------------------------

        private static float R(Random r, float a, float b) => a + (b - a) * (float)r.NextDouble();

        private void BuildLife(Random r)
        {
            const float chunk = 45f;
            var soft = new Dictionary<Vector2Int, DiveMesh>();
            var hard = new Dictionary<Vector2Int, DiveMesh>();
            DiveMesh For(Dictionary<Vector2Int, DiveMesh> set, float x, float z)
            {
                var k = new Vector2Int(Mathf.FloorToInt((x - X0) / chunk), Mathf.FloorToInt((z - Z0) / chunk));
                if (!set.TryGetValue(k, out DiveMesh m)) set[k] = m = new DiveMesh();
                return m;
            }
            Matrix4x4 Place(float x, float z, float scale, float lean, float sink = .05f)
            {
                Quaternion up = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, Normal(x, z)), lean);
                return Matrix4x4.TRS(new Vector3(x, FloorAt(x, z) - sink, z), up * Quaternion.Euler(0f, R(r, 0f, 360f), 0f), Vector3.one * scale);
            }
            for (int i = 0; i < 190; i++)
            {
                float x = R(r, X0 + 4f, X1 - 6f), z = R(r, Z0 + 5f, Z1 - 5f);
                bool shelf = x < X0 + 66f;
                if (!shelf && r.NextDouble() < .6) continue;
                if ((new Vector2(x, z) - new Vector2(WreckAt.x, WreckAt.z)).sqrMagnitude < 180f) continue;
                DiveMesh m = For(hard, x, z);
                m.At = Place(x, z, 1f, .4f, .3f);
                float s = Mathf.Pow((float)r.NextDouble(), 2f) * 2.1f + .5f;
                Color low = new Color(.30f, .29f, .27f), top = Color.Lerp(new Color(.50f, .47f, .40f), new Color(.66f, .42f, .42f), (float)r.NextDouble());
                m.Blob(new Vector3(0f, s * .3f, 0f), new Vector3(s * R(r, .9f, 1.5f), s * R(r, .6f, 1.05f), s * R(r, .8f, 1.3f)), top, low, .34f, i + 3);
            }
            Color[] corals = { new Color(.80f, .40f, .30f), new Color(.72f, .52f, .26f), new Color(.68f, .34f, .44f), new Color(.46f, .36f, .54f), new Color(.74f, .68f, .46f), new Color(.40f, .52f, .40f) }; // reef tones: ochre, rust, wine
            for (int i = 0; i < 980; i++)
            {
                float x = R(r, X0 + 6f, X0 + 84f), z = R(r, Z0 + 8f, Z1 - 8f);
                if (i % 9 == 0) { x = 792f + R(r, -15f, 15f); z = -38f + R(r, -15f, 15f); }
                float garden = Mathf.PerlinNoise(x * .09f + 31f, z * .09f + 7f);
                if (garden < .37f) continue;
                DiveMesh m = For(soft, x, z);
                Color c = corals[r.Next(corals.Length)] * R(r, .8f, 1.05f), tip = Color.Lerp(c, Color.white, .45f);
                m.Phase = R(r, 0f, 6f);
                m.At = Place(x, z, R(r, .8f, 2.2f), .75f);
                switch (r.Next(5))
                {
                    case 0: Staghorn(m, r, c, tip); break;
                    case 1: m.Blob(new Vector3(0f, .16f, 0f), new Vector3(.42f, .32f, .4f), tip * .92f, c * .7f, .11f, i, 9, 16); break;
                    case 2: Fan(m, r, c, tip); break;
                    case 3: for (int k = 0; k < 4; k++)                  // tube sponges
                        {
                            Vector3 b = new Vector3(R(r, -.16f, .16f), 0f, R(r, -.16f, .16f)); float h = R(r, .35f, .85f), w = R(r, .06f, .1f);
                            Matrix4x4 keep = m.At; m.At *= Matrix4x4.Translate(b);
                            m.Lathe(new[] { new Vector2(w * .7f, 0f), new Vector2(w, h * .5f), new Vector2(w * 1.15f, h), new Vector2(w * .7f, h), new Vector2(w * .55f, h * .4f) }, c, 8, tip); m.At = keep;
                        }
                        break;
                    default: for (int k = 0; k < 11; k++)                // anemone
                        {
                            float a = k * .571f * Mathf.PI, q = .05f + .012f * k; Vector3 b = new Vector3(Mathf.Cos(a) * q, 0f, Mathf.Sin(a) * q);
                            m.Branch(new[] { b, b * 1.7f + Vector3.up * .14f, b * 2.6f + Vector3.up * .27f }, .02f, .014f, c * .8f, tip, 4, .06f);
                        }
                        break;
                }
            }
            // Posidonia meadows on the shelf and in patches of the shallow slope.
            for (int i = 0; i < 4400; i++)
            {
                float x = R(r, X0 - 8f, X0 + 60f), z = R(r, Z0 - 10f, Z1 + 10f);
                if (i % 7 == 0) x = R(r, X0 + 60f, X1 - 10f);
                if (Mathf.PerlinNoise(x * .075f + 71f, z * .075f + 23f) < .52f) continue;
                DiveMesh m = For(soft, x, z);
                m.Phase = x * .4f + z * .3f;
                m.At = Place(x, z, R(r, .75f, 1.6f), .2f);
                for (int k = 0; k < 6; k++)
                {
                    float a = R(r, 0f, 6.28f), h = R(r, .45f, .95f), w = .024f; Vector3 b = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(r, .02f, .2f), lean = new Vector3(Mathf.Sin(a) * .16f, 0f, Mathf.Cos(a) * .16f), side = new Vector3(Mathf.Cos(a * 2f), 0f, Mathf.Sin(a * 2f)) * w;
                    Color g0 = new Color(.20f, .32f, .13f), g1 = Color.Lerp(new Color(.42f, .62f, .24f), new Color(.64f, .66f, .30f), (float)r.NextDouble());
                    int p0 = m.V(b - side, g0), p1 = m.V(b + side, g0), p2 = m.V(b + lean * .5f + Vector3.up * h * .55f + side, g1, .07f), p3 = m.V(b + lean * .5f + Vector3.up * h * .55f - side, g1, .07f), p4 = m.V(b + lean + Vector3.up * h, g1, .2f);
                    m.Q(p0, p1, p2, p3); m.T(p3, p2, p4);
                }
            }
            foreach (DiveMesh m in hard.Values) Commit("ReefRocks", m, true);
            foreach (DiveMesh m in soft.Values) Commit("ReefGarden", m, false);
        }

        private static void Staghorn(DiveMesh m, Random r, Color c, Color tip)
        {
            for (int k = 0; k < 6; k++)
            {
                float a = k * 1.05f + R(r, -.3f, .3f); Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p1 = d * .13f + Vector3.up * R(r, .16f, .26f), p2 = d * R(r, .24f, .36f) + Vector3.up * R(r, .42f, .62f);
                m.Branch(new[] { Vector3.zero, p1, p2 }, .045f, .016f, c * .75f, tip, 5);
                Vector3 e = Quaternion.Euler(0f, R(r, 35f, 75f), 0f) * d;
                m.Branch(new[] { p1, p1 + e * .1f + Vector3.up * .09f, p1 + e * .16f + Vector3.up * .22f }, .028f, .013f, c, tip, 4);
            }
        }

        private static void Fan(DiveMesh m, Random r, Color c, Color tip)
        {
            // Gorgonian: flat, repeatedly forked, across the current.
            void Fork(Vector3 at, float angle, float len, float w, int left)
            {
                Vector3 end = at + new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), R(r, -.05f, .05f)) * len;
                m.Branch(new[] { at, (at + end) * .5f + new Vector3(0f, 0f, .012f), end }, w, w * .7f, Color.Lerp(tip, c, left / 4f), Color.Lerp(tip, c, (left - 1) / 4f), 4, left <= 2 ? .05f : .015f);
                if (left <= 1) return;
                Fork(end, angle - R(r, .24f, .5f), len * .78f, w * .66f, left - 1);
                Fork(end, angle + R(r, .24f, .5f), len * .78f, w * .66f, left - 1);
            }
            Fork(Vector3.zero, 0f, .24f, .026f, 5);
        }

        // --- Wreck ---------------------------------------------------------------

        private static Vector3 HullPoint(float s, float girth)
        {
            // s: -1 stern .. 1 bow, girth: 0 keel .. 1 gunwale (positive x side)
            float beam = 2.9f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(s + .08f), 2.6f)), .62f);
            float sheer = 2.5f + 1.1f * s * s;
            float a = girth * Mathf.PI * .5f;
            return new Vector3(Mathf.Pow(Mathf.Sin(a), .72f) * beam, (1f - Mathf.Cos(a)) * sheer + .35f * s * s * s * s, s * 10f);
        }

        private void BuildWreck()
        {
            var m = new DiveMesh();
            float y = FloorAt(WreckAt.x, WreckAt.z);
            m.At = Matrix4x4.TRS(new Vector3(WreckAt.x, y - .75f, WreckAt.z), Quaternion.Euler(4f, 34f, 19f), Vector3.one);
            Color wood = new Color(.58f, .43f, .28f), old = new Color(.44f, .46f, .30f), rib = new Color(.42f, .32f, .22f);
            var r = new Random(5);
            const int stations = 22, strakes = 9;
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < stations; i++)
                    for (int j = 0; j < strakes; j++)
                    {
                        // The starboard side amidships is stove in; loose planks are missing elsewhere.
                        if (side > 0f && i > 7 && i < 13 && j > 2 + Mathf.Abs(i - 10)) continue;
                        if (j > 4 && r.NextDouble() < .13) continue;
                        float s0 = Mathf.Lerp(-1f, 1f, i / (float)stations), s1 = Mathf.Lerp(-1f, 1f, (i + 1) / (float)stations), g0 = j / (float)strakes + .006f, g1 = (j + 1) / (float)strakes - .012f;
                        Vector3 F(float s, float g, float inset) { Vector3 p = HullPoint(s, g); p.x = Mathf.Max(0f, p.x - inset); p.x *= side; p.y += inset * .4f; return p; }
                        Color c = Color.Lerp(wood, old, Mathf.PerlinNoise(i * .4f, j * .5f + side)) * R(r, .8f, 1.12f);
                        int a = m.V(F(s0, g0, 0), c), b = m.V(F(s1, g0, 0), c), d = m.V(F(s1, g1, 0), c), e = m.V(F(s0, g1, 0), c);
                        m.Q(a, b, d, e);
                        int a2 = m.V(F(s0, g0, .09f), c * .7f), b2 = m.V(F(s1, g0, .09f), c * .7f), d2 = m.V(F(s1, g1, .09f), c * .7f), e2 = m.V(F(s0, g1, .09f), c * .7f);
                        m.Q(a2, e2, d2, b2); m.Q(e, d, d2, e2);
                    }
            for (int i = 1; i < 13; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    var path = new Vector3[6];
                    for (int k = 0; k < 6; k++) { path[k] = HullPoint(Mathf.Lerp(-.88f, .86f, i / 13f), k / 5f * (side > 0f && i > 4 && i < 8 ? .7f : 1.04f)); path[k].x = Mathf.Max(0f, path[k].x - .14f) * side; path[k].y += .05f; }
                    m.Branch(path, .11f, .07f, rib, old, 5);
                }
            m.Branch(new[] { new Vector3(0, .1f, -9.6f), new Vector3(0, .02f, 0f), new Vector3(0, .1f, 8.6f), new Vector3(0, 1.6f, 10.6f), new Vector3(0, 4.4f, 11.4f) }, .2f, .16f, rib, wood, 6);
            for (int i = 0; i < 9; i++) if (i != 4 && i != 5) m.Box(new Vector3(R(r, -.2f, .2f), 2.05f, -8.2f + i * .62f), new Vector3(3.9f - Mathf.Abs(i - 5) * .12f, .07f, .5f), Color.Lerp(wood, old, (float)r.NextDouble()));
            m.Branch(new[] { new Vector3(.3f, .4f, 1f), new Vector3(3.4f, 3.1f, 2.2f), new Vector3(8.6f, 2.4f, 3.8f) }, .19f, .09f, wood, old, 7);   // fallen mast
            m.Branch(new[] { new Vector3(4.1f, 2.4f, .2f), new Vector3(5.2f, 2.95f, 3f), new Vector3(6.1f, 2.6f, 5.4f) }, .08f, .05f, wood, old, 5);
            Commit("Wreck", m, true);

            var cargo = new DiveMesh();
            for (int i = 0; i < 34; i++)
            {
                float a = R(r, 0f, 6.28f), d = Mathf.Sqrt((float)r.NextDouble()) * 6.5f; float x = WreckAt.x + 4.5f + Mathf.Cos(a) * d, z = WreckAt.z - 3f + Mathf.Sin(a) * d;
                cargo.At = Matrix4x4.TRS(new Vector3(x, FloorAt(x, z) + .1f, z), Quaternion.Euler(R(r, 62f, 100f), R(r, 0f, 360f), 0f), Vector3.one * R(r, .8f, 1.1f));
                Amphora(cargo, Color.Lerp(new Color(.62f, .38f, .24f), new Color(.45f, .46f, .33f), (float)r.NextDouble()));
            }
            Commit("WreckCargo", cargo, false);
        }

        private static void Amphora(DiveMesh m, Color c)
        {
            m.Lathe(new[] { new Vector2(.02f, -.45f), new Vector2(.07f, -.36f), new Vector2(.17f, -.1f), new Vector2(.19f, .1f), new Vector2(.13f, .27f), new Vector2(.055f, .34f), new Vector2(.05f, .47f), new Vector2(.075f, .5f), new Vector2(.03f, .48f) }, c * .85f, 10, c);
            foreach (float s in new[] { -1f, 1f }) m.Branch(new[] { new Vector3(s * .05f, .45f, 0f), new Vector3(s * .16f, .42f, 0f), new Vector3(s * .15f, .24f, 0f) }, .017f, .017f, c, c, 5);
        }

        // --- Things to find --------------------------------------------------------

        private Transform ItemPart(string name, Transform parent, DiveMesh mesh)
        {
            Mesh m = mesh.Build(name); _owned.Add(m);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = _creature; r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        public Item CreateItem(ItemKind kind, int id, Vector3 pos, float yaw)
        {
            var root = new GameObject("DiveItem_" + kind + id).transform;
            root.SetParent(transform, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var item = new Item { Id = id, Kind = kind, Tr = root };
            var m = new DiveMesh();
            switch (kind)
            {
                case ItemKind.Pearl:
                    Color shell = new Color(.55f, .47f, .42f), inside = new Color(.96f, .90f, .88f);
                    foreach (float s in new[] { 0f, 1f })
                    {
                        m.At = Matrix4x4.TRS(new Vector3(0f, .06f, s > 0f ? -.12f : 0f), Quaternion.Euler(s > 0f ? -68f : 0f, 0f, 0f), new Vector3(1f, s > 0f ? -1f : 1f, 1f));
                        m.Lathe(new[] { new Vector2(.01f, -.07f), new Vector2(.17f, -.05f), new Vector2(.25f, .02f), new Vector2(.22f, .02f), new Vector2(.12f, -.01f), new Vector2(.01f, -.03f) }, shell, 14, inside);
                    }
                    m.At = Matrix4x4.identity;
                    m.Blob(new Vector3(0f, .1f, .02f), Vector3.one * .055f, Color.white * 1.6f, new Color(1f, .93f, .9f) * 1.3f, 0f, 1, 8, 10);
                    ItemPart("Oyster", root, m);
                    break;
                case ItemKind.Amphora:
                    m.At = Matrix4x4.TRS(new Vector3(0f, .28f, 0f), Quaternion.Euler(28f, 0f, 14f), Vector3.one * .9f);
                    Amphora(m, new Color(.86f, .50f, .30f));
                    ItemPart("Jar", root, m);
                    break;
                default:
                    Color plank = new Color(.42f, .27f, .15f), iron = new Color(.22f, .21f, .2f), gold = new Color(1f, .78f, .25f);
                    m.Box(new Vector3(0f, .24f, 0f), new Vector3(.95f, .46f, .55f), plank);
                    foreach (float x in new[] { -.36f, .36f }) m.Box(new Vector3(x, .24f, 0f), new Vector3(.07f, .49f, .58f), iron);
                    var rr = new Random(3);
                    for (int i = 0; i < 26; i++) m.Box(new Vector3(R(rr, -.38f, .38f), R(rr, .46f, .52f), R(rr, -.2f, .2f)), new Vector3(.07f, .015f, .07f), gold * R(rr, .8f, 1.3f));
                    ItemPart("Chest", root, m);
                    var lid = new DiveMesh();
                    lid.Box(new Vector3(0f, .07f, .275f), new Vector3(.97f, .14f, .57f), plank * .9f);
                    foreach (float x in new[] { -.36f, .36f }) lid.Box(new Vector3(x, .075f, .275f), new Vector3(.07f, .17f, .6f), iron);
                    item.Lid = ItemPart("Lid", root, lid);
                    item.Lid.localPosition = new Vector3(0f, .47f, -.275f);
                    break;
            }
            Items.Add(item);
            return item;
        }

        private void BuildItems(Random r)
        {
            for (int i = 0; i < 9; i++)
            {
                float x = R(r, X0 + 14f, X0 + 78f), z = R(r, Z0 + 14f, Z1 - 14f);
                if (i >= 6) { x = R(r, 760f, 840f); z = R(r, -55f, 55f); }
                CreateItem(ItemKind.Pearl, i, new Vector3(x, Top(x, z), z), R(r, 0f, 360f));
            }
            for (int i = 0; i < 4; i++)
            {
                float x = WreckAt.x + R(r, 6f, 15f) * (i % 2 == 0 ? 1f : -1f), z = WreckAt.z + R(r, -13f, 13f);
                CreateItem(ItemKind.Amphora, 20 + i, new Vector3(x, Top(x, z), z), R(r, 0f, 360f));
            }
            float cx = WreckAt.x + 5.6f, cz = WreckAt.z - 1.2f;
            CreateItem(ItemKind.Chest, 40, new Vector3(cx, Top(cx, cz) - .04f, cz), 115f);
        }

        // --- Wreck yards and one-time finds (SeaWrecks) ---------------------------------

        private bool _under;

        private GameObject Sunken(string model, Transform parent, Vector3 at, Quaternion turn, bool solid)
        {
            GameObject prefab = Resources.Load<GameObject>("Diving/Wrecks/" + model);
            if (prefab == null) { Debug.LogError("Missing sunken model " + model); return null; }
            GameObject go = Instantiate(prefab, parent, false);
            go.name = model;
            go.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 180f, 0f) * prefab.transform.localRotation);
            foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = f.GetComponent<MeshRenderer>();
                r.sharedMaterial = _mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
                _chunks.Add((r, r.bounds.center));
                if (solid) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
            return go;
        }

        private void BuildYard(SeaWrecks.Yard y, Random r)
        {
            BuildFloor(y.Area.xMin, y.Area.xMax, y.Area.yMin, y.Area.yMax, false);
            Sunken(y.Model, transform, new Vector3(y.At.x, FloorAt(y.At.x, y.At.y) - .25f, y.At.y), Quaternion.Euler(0f, y.Yaw, 0f), true);
            DiveMesh rocks = new DiveMesh(), garden = new DiveMesh();
            Color[] tones = { new Color(.80f, .40f, .30f), new Color(.72f, .52f, .26f), new Color(.68f, .34f, .44f), new Color(.46f, .36f, .54f), new Color(.40f, .52f, .40f) };
            for (int i = 0; i < 260; i++)
            {
                float a = R(r, 0f, 6.283f), d = R(r, 9f, SeaWrecks.Half - 3f), x = y.At.x + Mathf.Cos(a) * d, z = y.At.y + Mathf.Sin(a) * d;
                bool rock = i < 46;
                if (rock && d < 24f || SeaWrecks.NearFind(x, z, rock ? 4.5f : 2.6f)) continue;   // room to swim round the wreck and to see the finds
                DiveMesh m = rock ? rocks : garden;
                m.Phase = R(r, 0f, 6f);
                m.At = Matrix4x4.TRS(new Vector3(x, FloorAt(x, z) - (rock ? .3f : .05f), z), Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, Normal(x, z)), .5f) * Quaternion.Euler(0f, R(r, 0f, 360f), 0f), Vector3.one * (rock ? 1f : R(r, .8f, 2f)));
                Color c = tones[r.Next(tones.Length)] * R(r, .75f, 1f), tip = Color.Lerp(c, Color.white, .4f);
                if (rock) { float s = R(r, .5f, 2.2f); m.Blob(new Vector3(0f, s * .3f, 0f), new Vector3(s * R(r, .9f, 1.5f), s * R(r, .6f, 1f), s), new Color(.50f, .47f, .40f), new Color(.30f, .29f, .27f), .34f, i + 3); }
                else if (i % 3 == 0) Staghorn(m, r, c, tip);
                else if (i % 3 == 1) Fan(m, r, c, tip);
                else m.Blob(new Vector3(0f, .16f, 0f), new Vector3(.42f, .32f, .4f), tip * .92f, c * .7f, .11f, i, 9, 16);
            }
            Commit("YardRocks", rocks, true);
            Commit("YardGarden", garden, false);
            Vector2 chest = y.Local(y.Chest);
            CreateItem(ItemKind.Chest, 41, new Vector3(chest.x, Top(chest.x, chest.y) - .04f, chest.y), y.Yaw + 70f).Key = y.Id;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + y.Yaw, x = y.At.x + Mathf.Cos(a) * 21f, z = y.At.y + Mathf.Sin(a) * 21f;
                CreateItem(i == 0 ? ItemKind.Amphora : ItemKind.Pearl, 50 + System.Array.IndexOf(SeaWrecks.Yards, y) * 5 + i, new Vector3(x, Top(x, z), z), a * 60f);
            }
        }

        private void BuildRelics()
        {
            for (int i = 0; i < SeaWrecks.Relics.Length; i++)
            {
                SeaWrecks.Relic f = SeaWrecks.Relics[i];
                if (f.Ashore) continue;
                Vector2 p = f.Place;
                float y = Contains(p.x, p.y) ? Top(p.x, p.y) : EdgeY;
                var root = new GameObject("DiveItem_Relic_" + f.Id).transform;
                root.SetParent(transform, false);
                root.position = new Vector3(p.x, y - .03f, p.y);
                GameObject body = Sunken("Relic_" + f.Id, root, root.position, Quaternion.Euler(0f, i * 73f, 0f), false);
                if (body != null) body.transform.localScale *= f.Size;
                Items.Add(new Item { Id = 100 + i, Key = f.Id, Kind = ItemKind.Relic, Tr = root });
            }
        }

        /// <summary>Highest solid thing under a point, so nothing is buried in a boulder.</summary>
        private static float Top(float x, float z)
        {
            Physics.SyncTransforms();
            return Physics.Raycast(new Vector3(x, FloorAt(x, z) + 3.2f, z), Vector3.down, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.point.y : FloorAt(x, z);
        }

        public void Refresh()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.gameDayCount == _day && d.diving.itemsDay == _day) return;
            _day = d.gameDayCount;
            if (d.diving.itemsDay != _day) { d.diving.itemsDay = _day; d.diving.takenToday.Clear(); }
            foreach (Item it in Items)
            {
                it.Taken = it.Kind == ItemKind.Relic ? d.diving.relics.Contains(it.Key) : it.Kind != ItemKind.Chest ? d.diving.takenToday.Contains(it.Id)
                    : it.Key == null ? d.diving.chestOpened : d.diving.chests.Contains(it.Key);
                if (it.Kind == ItemKind.Chest) it.Lid.localRotation = Quaternion.Euler(it.Taken ? -105f : 0f, 0f, 0f); else it.Tr.gameObject.SetActive(!it.Taken);
            }
        }

        private bool _lastWet;
        private Camera _cachedMainCam;

        private Camera GetMainCamera()
        {
            if (_cachedMainCam == null || !_cachedMainCam.isActiveAndEnabled) _cachedMainCam = Camera.main;
            return _cachedMainCam;
        }

        private void Update()
        {
            Camera cam = GetMainCamera();
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            bool wet = p.y < SurfaceY + .35f && (WestShoreIslandExpansion.InStrait(p.x, p.z) || IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) > -8f);
            bool under = DiveSystem.Active;
            if (under != _under) { _under = under; IslandDesertedOceanBuilder.Instance?.ShowBed(under ? _mat : null); }
            _cull -= Time.deltaTime;
            if (_cull > 0f && wet == _lastWet) return;
            _lastWet = wet;
            _cull = .25f;
            for (int i = 0; i < _chunks.Count; i++)
            {
                (Renderer r, Vector3 c) = _chunks[i];
                bool on = wet && (c - p).sqrMagnitude < 80f * 80f;
                if (r.enabled != on) r.enabled = on;
            }
            if (wet) Refresh();
        }
    }
}
