using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Builds the complete 1-to-1 Google Maps street network of Sultanbeyli · Hamidiye Mahallesi
    /// (~139 official streets & avenues, 715 road segments, 820 collision-free stylized-realistic
    /// Istanbul apartment/commercial buildings, 127 red Istanbul street signs, 5 real Google Maps
    /// neighborhood landmarks & 63 wide-area sidewalk citizen patrol routes) from
    /// Resources/Maps/HamidiyeGoogleMapsLayout.json.
    ///
    /// Uses 260m x 260m spatial chunk mesh merging (Asphalt, Sidewalks, Curbs, Lane Lines,
    /// 6 Turkish Plaster Palettes, Reflective Windows, Pitched Roofs & Shop Awnings) with
    /// GPU Instancing and dynamic distance culling so mobile 60 FPS is preserved across the
    /// entire 1.5 km x 1.4 km open world with zero Static Batching build bloat.
    /// </summary>
    public sealed class KuzeyyakaStreetNetworkBuilder : MonoBehaviour
    {
        public static KuzeyyakaStreetNetworkBuilder Instance { get; private set; }

        [Serializable]
        public sealed class RoadSegmentDto
        {
            public string name;
            public float x0, z0, x1, z1;
            public float width;
            public bool isMajor;
            /// <summary>
            /// Photo-matched Sultanbeyli Hamidiye Google Street View road typology:
            /// 0 = Divided Commercial Boulevard (Petrol Yolu Cd., Fatih Blv., Orhan Gazi Cd., Antalya Cd.)
            /// 1 = TEM O-4 Side Road (Atatürk Cd.)
            /// 2 = Collector Avenue (Hasan El Benna, Eyyubi, Seyyid Kutup, Abdülkadir Udeh, Mürşit, etc.)
            /// 3 = Residential Side Street (Vişne Sk., Sudan Sk., Hasan Sezai Sk., Leylak Sk., etc.)
            /// </summary>
            public int roadType;
        }

        [Serializable]
        public sealed class BuildingDto
        {
            public float x, z, yaw, w, d, h;
            public int floors;
            public int palette;
            public bool hasShop;
            public bool pitchedRoof;
        }

        [Serializable]
        public sealed class LandmarkDto
        {
            public string id;
            public string nameTr;
            public string nameEn;
            public string kind;
            public float x, z;
        }

        [Serializable]
        public sealed class StreetSignDto
        {
            public string name;
            public float x, z, yaw;
        }

        [Serializable]
        public sealed class CitizenRouteDto
        {
            public string street;
            public float ax, az, bx, bz;
        }

#pragma warning disable 0649
        [Serializable]
        private sealed class LayoutRootDto
        {
            public int uniqueStreetCount;
            public RoadSegmentDto[] segments;
            public BuildingDto[] buildings;
            public LandmarkDto[] landmarks;
            public StreetSignDto[] streetSigns;
            public CitizenRouteDto[] citizenRoutes;
        }
#pragma warning restore 0649

        private sealed class MeshAcc
        {
            public readonly List<Vector3> Verts = new List<Vector3>(2048);
            public readonly List<Vector3> Normals = new List<Vector3>(2048);
            public readonly List<Vector2> Uvs = new List<Vector2>(2048);
            public readonly List<int> Tris = new List<int>(3072);

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
            {
                int i0 = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c); Verts.Add(d);
                Normals.Add(n); Normals.Add(n); Normals.Add(n); Normals.Add(n);
                Uvs.Add(uvA); Uvs.Add(uvB); Uvs.Add(uvC); Uvs.Add(uvD);
                Tris.Add(i0); Tris.Add(i0 + 1); Tris.Add(i0 + 2);
                Tris.Add(i0); Tris.Add(i0 + 2); Tris.Add(i0 + 3);
            }

            /// <summary>Open tapered tube between two points.</summary>
            public void AddTube(Vector3 from, Vector3 to, float r0, float r1, int sides = 8)
            {
                Quaternion q = Quaternion.FromToRotation(Vector3.up, to - from); float v = (to - from).magnitude * .5f;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides, c = (a + b) * .5f;
                    Vector3 da = q * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), db = q * new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)), n = q * new Vector3(Mathf.Cos(c), 0f, Mathf.Sin(c));
                    int first = Verts.Count;
                    AddQuad(from + db * r0, from + da * r0, to + da * r1, to + db * r1, n, new Vector2((i + 1f) / sides, 0f), new Vector2((float)i / sides, 0f), new Vector2((float)i / sides, v), new Vector2((i + 1f) / sides, v));
                    Normals[first] = Normals[first + 3] = db; Normals[first + 1] = Normals[first + 2] = da; // round, not faceted
                }
            }

            // Rolled steel guardrail section: height (-1..1) and depth of the two ribs and the valley between them.
            private static readonly Vector2[] WBeam = { new Vector2(-1f, 0f), new Vector2(-.78f, .075f), new Vector2(-.42f, .075f), new Vector2(-.13f, 0f), new Vector2(.13f, 0f), new Vector2(.42f, .075f), new Vector2(.78f, .075f), new Vector2(1f, 0f) };

            /// <summary>W-beam guardrail along local z; its ribs face <paramref name="side"/> (+1 = local +x).</summary>
            public void AddWBeam(Vector3 center, float height, float length, Quaternion rot, float side)
            {
                Vector3 x = rot * Vector3.right * side, y = rot * Vector3.up, z = rot * Vector3.forward * (length * .5f);
                for (int i = 0; i < WBeam.Length - 1; i++)
                {
                    Vector3 a = center + x * (WBeam[i].y - .03f) + y * (WBeam[i].x * height * .5f), b = center + x * (WBeam[i + 1].y - .03f) + y * (WBeam[i + 1].x * height * .5f);
                    Vector3 n = Vector3.Cross(z, b - a).normalized; if (Vector3.Dot(n, x) < 0f) n = -n;
                    float v0 = WBeam[i].x * height * .2f, v1 = WBeam[i + 1].x * height * .2f, u = length * .4f;
                    bool flip = Vector3.Dot(Vector3.Cross(b - a, z), n) < 0f;
                    for (int face = 0; face < 2; face++)
                    {
                        bool f = flip ^ (face == 1); Vector3 N = face == 0 ? n : -n;
                        if (!f) AddQuad(a - z, b - z, b + z, a + z, N, new Vector2(0f, v0), new Vector2(0f, v1), new Vector2(u, v1), new Vector2(u, v0));
                        else AddQuad(a + z, b + z, b - z, a - z, N, new Vector2(u, v0), new Vector2(u, v1), new Vector2(0f, v1), new Vector2(0f, v0));
                    }
                }
            }

            public void AddBox(Vector3 center, Vector3 size, Quaternion rot, float uvScale = 0.28f, bool skipBottom = true)
            {
                AddBoxUV(center, size, rot, uvScale, uvScale, uvScale, skipBottom);
            }

            public void AddBoxUV(Vector3 center, Vector3 size, Quaternion rot, float uvScaleX, float uvScaleY, float uvScaleZ, bool skipBottom = true)
            {
                Vector3 h = size * 0.5f;
                Vector3 r = rot * Vector3.right;
                Vector3 u = rot * Vector3.up;
                Vector3 f = rot * Vector3.forward;

                // 8 corners
                Vector3 p000 = center - r * h.x - u * h.y - f * h.z;
                Vector3 p100 = center + r * h.x - u * h.y - f * h.z;
                Vector3 p110 = center + r * h.x + u * h.y - f * h.z;
                Vector3 p010 = center - r * h.x + u * h.y - f * h.z;
                Vector3 p001 = center - r * h.x - u * h.y + f * h.z;
                Vector3 p101 = center + r * h.x - u * h.y + f * h.z;
                Vector3 p111 = center + r * h.x + u * h.y + f * h.z;
                Vector3 p011 = center - r * h.x + u * h.y + f * h.z;

                float ux = size.x * uvScaleX;
                float uy = size.y * uvScaleY;
                float uz = size.z * uvScaleZ;

                // Top (+Y): U spans across width (+X), V spans along road length (+Z)
                AddQuad(p010, p011, p111, p110, u, Vector2.zero, new Vector2(0, uz), new Vector2(ux, uz), new Vector2(ux, 0));
                if (!skipBottom)
                {
                    AddQuad(p000, p100, p101, p001, -u, Vector2.zero, new Vector2(ux, 0), new Vector2(ux, uz), new Vector2(0, uz));
                }
                // Front (+Z)
                AddQuad(p101, p111, p011, p001, f, Vector2.zero, new Vector2(0, uy), new Vector2(ux, uy), new Vector2(ux, 0));
                // Back (-Z)
                AddQuad(p000, p010, p110, p100, -f, Vector2.zero, new Vector2(0, uy), new Vector2(ux, uy), new Vector2(ux, 0));
                // Right (+X)
                AddQuad(p100, p110, p111, p101, r, Vector2.zero, new Vector2(0, uy), new Vector2(uz, uy), new Vector2(uz, 0));
                // Left (-X)
                AddQuad(p001, p011, p010, p000, -r, Vector2.zero, new Vector2(0, uy), new Vector2(uz, uy), new Vector2(uz, 0));
            }

            /// <summary>
            /// Adds a 2-segment sagging overhead utility cable between two pole tops (zero extra GameObjects).
            /// </summary>
            public void AddWireSpan(Vector3 a, Vector3 b, float thickness = 0.036f, float sag = 0.24f)
            {
                Vector3 mid = (a + b) * 0.5f - new Vector3(0f, sag, 0f);
                AddWireSubSeg(a, mid, thickness);
                AddWireSubSeg(mid, b, thickness);
            }

            private void AddWireSubSeg(Vector3 a, Vector3 b, float thickness)
            {
                Vector3 d = b - a;
                float l = d.magnitude;
                if (l < 0.1f) return;
                Quaternion q = Quaternion.LookRotation(d / l, Vector3.up);
                AddBox((a + b) * 0.5f, new Vector3(thickness, thickness, l + 0.02f), q, uvScale: 1f, skipBottom: false);
            }

            public void AddHipRoof(Vector3 baseCenter, float w, float d, float ridgeH, Quaternion rot, float uvScale = 0.28f)
            {
                float hx = w * 0.5f;
                float hz = d * 0.5f;
                float rx = Mathf.Max(0.4f, hx - ridgeH * 1.15f);
                float rz = Mathf.Max(0.4f, hz - ridgeH * 1.15f);

                Vector3 r = rot * Vector3.right;
                Vector3 u = rot * Vector3.up;
                Vector3 f = rot * Vector3.forward;

                Vector3 e0 = baseCenter - r * hx - f * hz;
                Vector3 e1 = baseCenter + r * hx - f * hz;
                Vector3 e2 = baseCenter + r * hx + f * hz;
                Vector3 e3 = baseCenter - r * hx + f * hz;

                Vector3 t0 = baseCenter - r * rx - f * rz + u * ridgeH;
                Vector3 t1 = baseCenter + r * rx - f * rz + u * ridgeH;
                Vector3 t2 = baseCenter + r * rx + f * rz + u * ridgeH;
                Vector3 t3 = baseCenter - r * rx + f * rz + u * ridgeH;

                float ux = w * uvScale;
                float uz = d * uvScale;
                float sl = Mathf.Sqrt(ridgeH * ridgeH + (hx - rx) * (hx - rx)) * uvScale;

                AddQuad(e0, t0, t1, e1, Vector3.Cross(t0 - e0, e1 - e0).normalized, Vector2.zero, new Vector2(0, sl), new Vector2(ux, sl), new Vector2(ux, 0));
                AddQuad(e1, t1, t2, e2, Vector3.Cross(t1 - e1, e2 - e1).normalized, Vector2.zero, new Vector2(0, sl), new Vector2(uz, sl), new Vector2(uz, 0));
                AddQuad(e2, t2, t3, e3, Vector3.Cross(t2 - e2, e3 - e2).normalized, Vector2.zero, new Vector2(0, sl), new Vector2(ux, sl), new Vector2(ux, 0));
                AddQuad(e3, t3, t0, e0, Vector3.Cross(t3 - e3, e0 - e3).normalized, Vector2.zero, new Vector2(0, sl), new Vector2(uz, sl), new Vector2(uz, 0));
                AddQuad(t0, t3, t2, t1, u, Vector2.zero, new Vector2(0, rz * 2f * uvScale), new Vector2(rx * 2f * uvScale, rz * 2f * uvScale), new Vector2(rx * 2f * uvScale, 0));
            }

            public Mesh Build(string meshName)
            {
                if (Verts.Count == 0) return null;
                Mesh m = new Mesh { name = meshName };
                if (Verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(Verts);
                m.SetNormals(Normals);
                m.SetUVs(0, Uvs);
                m.SetTriangles(Tris, 0);
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        private sealed class ChunkEntry
        {
            public GameObject Root;
            public Vector3 Center;
            public bool Active;
        }

        private const float ChunkSize = 260f;
        private const float LookupCellSize = 40f;
        // Sultanbeyli Hamidiye Google Maps data stops east of -465m so no Sultanbeyli streets/houses
        // ever spawn inside the Bosphorus Strait (X: -575..-745) or Istanbul districts (Kadıköy/Üsküdar/Beşiktaş/Galata/Sultanahmet).
        private const float IstanbulWestCutoffX = -465f;
        private const string ThemeTexRoot = "OurWorldTheme/Textures/";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        private LayoutRootDto _layout;
        private readonly Dictionary<long, List<int>> _roadLookupGrid = new Dictionary<long, List<int>>(512);
        private readonly List<ChunkEntry> _chunks = new List<ChunkEntry>(36);
        private readonly List<Material> _ownedMats = new List<Material>(32);
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(128);

        private Material _asphaltMat;
        private Material _sidewalkConcreteMat;
        private Material _sidewalkKilitRedMat;
        private Material _curbMat;
        private Material _curbYellowMat;
        private Material _laneWhiteMat;
        private Material _guardrailGalvMat;
        private Material _rawBrickMat;
        private Material _manholeIronMat;
        private Material _iettBlueMat;
        private Material _lampWarmMat;
        private Material _wireDarkMat;
        private Material _mosqueGreenMat;
        private Material _glassMat;
        private Material _roofTileMat;
        private Material _roofDarkMat;
        private Material _trimDarkMat;
        private Material _whiteTrimMat;
        private Material _signRedMat;
        private Material _signTextMat;
        private Shader _signTextShader;
        private Material _awningTerracottaMat;
        private Material _awningNavyMat;
        private Material _domeSilverMat;
        private Material _goldMat;
        private Material[] _plasterMats;

        private float _cullTimer;
        private bool _isReady;

        public bool IsReady => _isReady;
        public Material RoadAsphaltMaterial => _asphaltMat;
        public Material RoadSidewalkConcreteMaterial => _sidewalkConcreteMat;
        public Material RoadSidewalkKilitMaterial => _sidewalkKilitRedMat;
        public int UniqueStreetCount => _layout != null ? _layout.uniqueStreetCount : 0;
        public IReadOnlyList<RoadSegmentDto> RoadSegments => _layout != null && _layout.segments != null ? (IReadOnlyList<RoadSegmentDto>)_layout.segments : Array.Empty<RoadSegmentDto>();
        public IReadOnlyList<CitizenRouteDto> CitizenRoutes => _layout != null && _layout.citizenRoutes != null ? (IReadOnlyList<CitizenRouteDto>)_layout.citizenRoutes : Array.Empty<CitizenRouteDto>();
        public IReadOnlyList<LandmarkDto> Landmarks => _layout != null && _layout.landmarks != null ? (IReadOnlyList<LandmarkDto>)_layout.landmarks : Array.Empty<LandmarkDto>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_HamidiyeFullStreetNetwork");
            go.AddComponent<KuzeyyakaStreetNetworkBuilder>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadLayoutAndIndex();
        }

        private void Start()
        {
            if (_layout == null || _layout.segments == null || _layout.segments.Length == 0)
            {
                return;
            }

            BuildSharedPbrMaterials();
            BuildChunkedStreetsAndBuildings();
            BuildGoogleMapsLandmarks();
            StartCoroutine(ApplyCullBackToAllWorldSignsRoutine());
            _isReady = true;

            Debug.Log($"[ÇınarlıFullStreetNetworkBuilder] Built 1:1 Google Maps Çınarlı Mahallesi: " +
                      $"{_layout.uniqueStreetCount} outer streets (+10 core), {_layout.segments.Length} segments, " +
                      $"{_layout.buildings.Length} collision-free buildings, {_layout.streetSigns.Length} signs, " +
                      $"{_layout.landmarks.Length} landmarks, {_layout.citizenRoutes.Length} wide citizen sectors across {_chunks.Count} culled chunks.");
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                if (_ownedMeshes[i] != null) Destroy(_ownedMeshes[i]);
            }
            _ownedMats.Clear();
            _ownedMeshes.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_chunks.Count == 0) return;
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.45f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            bool lowTier = GraphicsProfileManager.Instance != null &&
                           GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            float maxDist = isAndroid ? (lowTier ? 225f : 275f) : (lowTier ? 280f : 520f);

            for (int i = 0; i < _chunks.Count; i++)
            {
                ChunkEntry c = _chunks[i];
                if (c.Root == null) continue;
                bool show = SoftCull.Show(c.Root, c.Center, mode.ViewDistanceSq(c.Center), maxDist);
                if (show != c.Active)
                {
                    c.Active = show;
                    c.Root.SetActive(show);
                }
            }
        }

        private static long CellKey(int gx, int gz) => ((long)gx << 32) ^ (uint)gz;

        private void LoadLayoutAndIndex()
        {
            TextAsset asset = Resources.Load<TextAsset>("Maps/KuzeyyakaStreetLayout");
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning("[KuzeyyakaStreetNetworkBuilder] Missing Resources/Maps/KuzeyyakaStreetLayout.json");
                return;
            }

            _layout = JsonUtility.FromJson<LayoutRootDto>(asset.text);
            if (_layout == null || _layout.segments == null) return;
            // Houses for the outer districts: plots beside the streets on which nothing stood (found by the bot -botMode fill)
            TextAsset more = Resources.Load<TextAsset>("Maps/MoreHouses");
            if (more != null)
            {
                BuildingDto[] added = JsonUtility.FromJson<LayoutRootDto>(more.text)?.buildings;
                if (added != null) _layout.buildings = _layout.buildings == null ? added : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(_layout.buildings, added));
            }

            // Clip all JSON streets, buildings, signs, landmarks & routes strictly INSIDE the rounded Kuzeyyaka Island
            // coastline and east of Göksu Strait so ZERO roads or buildings ever spill out into the surrounding ocean!
            var keptSegments = new List<RoadSegmentDto>(_layout.segments.Length);
            var dryParts = new List<Vector4>(2);
            for (int i = 0; i < _layout.segments.Length; i++)
            {
                RoadSegmentDto s = _layout.segments[i];
                if (Mathf.Min(s.x0, s.x1) < IstanbulWestCutoffX) continue;
                if (!IslandDesertedOceanBuilder.IsInsideBuildArea(s.x0, s.z0) ||
                    !IslandDesertedOceanBuilder.IsInsideBuildArea(s.x1, s.z1)) continue;
                if (!MarinaCoveGround.ClipStreet(s.x0, s.z0, s.x1, s.z1, s.width * 0.5f + 3.5f, dryParts))
                {
                    keptSegments.Add(s);
                    continue;
                }
                foreach (Vector4 p in dryParts)
                    keptSegments.Add(new RoadSegmentDto { name = s.name, x0 = p.x, z0 = p.y, x1 = p.z, z1 = p.w, width = s.width, isMajor = s.isMajor, roadType = s.roadType });
            }
            _layout.segments = keptSegments.ToArray();

            if (_layout.buildings != null)
            {
                var keptBuildings = new List<BuildingDto>(_layout.buildings.Length);
                for (int i = 0; i < _layout.buildings.Length; i++)
                {
                    BuildingDto b = _layout.buildings[i];
                    if (b.x - Mathf.Max(b.w, b.d) * 0.5f < IstanbulWestCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(b.x, b.z)) continue;
                    if (!MarinaCoveGround.TryKeepHouse(ref b.x, ref b.z, b.yaw, b.w, b.d)) continue;
                    if (Mathf.Abs(b.x - 9.6f) < 1f && Mathf.Abs(b.z + 208f) < 1f) b.z -= 2.2f; // its back stood in the bedroom of Kadife Sokağı No. 24
                    keptBuildings.Add(b);
                }
                KeepRingRoadFree(keptBuildings);
                _layout.buildings = keptBuildings.ToArray();
            }

            if (_layout.streetSigns != null)
            {
                var keptSigns = new List<StreetSignDto>(_layout.streetSigns.Length);
                for (int i = 0; i < _layout.streetSigns.Length; i++)
                {
                    StreetSignDto sg = _layout.streetSigns[i];
                    if (sg.x < IstanbulWestCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(sg.x, sg.z)) continue;
                    if (MarinaCoveGround.Distance(sg.x, sg.z) < 6f) continue;
                    keptSigns.Add(sg);
                }
                _layout.streetSigns = keptSigns.ToArray();
            }

            if (_layout.landmarks != null)
            {
                var keptLandmarks = new List<LandmarkDto>(_layout.landmarks.Length);
                for (int i = 0; i < _layout.landmarks.Length; i++)
                {
                    LandmarkDto lm = _layout.landmarks[i];
                    if (lm.x < IstanbulWestCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(lm.x, lm.z)) continue;
                    keptLandmarks.Add(lm);
                }
                _layout.landmarks = keptLandmarks.ToArray();
            }

            if (_layout.citizenRoutes != null)
            {
                var keptRoutes = new List<CitizenRouteDto>(_layout.citizenRoutes.Length);
                for (int i = 0; i < _layout.citizenRoutes.Length; i++)
                {
                    CitizenRouteDto r = _layout.citizenRoutes[i];
                    if (Mathf.Min(r.ax, r.bx) < IstanbulWestCutoffX) continue;
                    if (!IslandDesertedOceanBuilder.IsInsideBuildArea(r.ax, r.az) ||
                        !IslandDesertedOceanBuilder.IsInsideBuildArea(r.bx, r.bz)) continue;
                    if (MarinaCoveGround.ClipStreet(r.ax, r.az, r.bx, r.bz, 3f, dryParts))
                    {
                        if (dryParts.Count == 0) continue;
                        Vector4 p = dryParts[dryParts.Count - 1];
                        r.ax = p.x; r.az = p.y; r.bx = p.z; r.bz = p.w;
                    }
                    keptRoutes.Add(r);
                }
                _layout.citizenRoutes = keptRoutes.ToArray();
            }

            // Populate FULL-DENSITY Sultanbeyli-grade Istanbul City Districts (Kadıköy, Moda, Üsküdar,
            // Beşiktaş, Galata/Beyoğlu, Sultanahmet & Kapalıçarşı) using the exact same realistic PBR
            // street, sidewalk, lamp, İETT bus stop, sign, and multi-story apartment/shop pipeline!
            AppendIstanbulCityDistricts(keptSegments, _layout.buildings, out List<BuildingDto> istBuildings, out List<StreetSignDto> istSigns);
            _layout.segments = keptSegments.ToArray();
            if (istBuildings.Count > 0)
            {
                var mergedB = new List<BuildingDto>((_layout.buildings?.Length ?? 0) + istBuildings.Count);
                if (_layout.buildings != null) mergedB.AddRange(_layout.buildings);
                mergedB.AddRange(istBuildings);
                _layout.buildings = mergedB.ToArray();
            }
            if (istSigns.Count > 0)
            {
                var mergedS = new List<StreetSignDto>((_layout.streetSigns?.Length ?? 0) + istSigns.Count);
                if (_layout.streetSigns != null) mergedS.AddRange(_layout.streetSigns);
                mergedS.AddRange(istSigns);
                _layout.streetSigns = mergedS.ToArray();
            }

            _roadLookupGrid.Clear();
            for (int i = 0; i < _layout.segments.Length; i++)
            {
                RoadSegmentDto s = _layout.segments[i];
                float pad = s.width + 18f;
                int x0 = Mathf.FloorToInt((Mathf.Min(s.x0, s.x1) - pad) / LookupCellSize);
                int x1 = Mathf.FloorToInt((Mathf.Max(s.x0, s.x1) + pad) / LookupCellSize);
                int z0 = Mathf.FloorToInt((Mathf.Min(s.z0, s.z1) - pad) / LookupCellSize);
                int z1 = Mathf.FloorToInt((Mathf.Max(s.z0, s.z1) + pad) / LookupCellSize);
                for (int gx = x0; gx <= x1; gx++)
                {
                    for (int gz = z0; gz <= z1; gz++)
                    {
                        long k = CellKey(gx, gz);
                        if (!_roadLookupGrid.TryGetValue(k, out List<int> bucket))
                        {
                            bucket = new List<int>(8);
                            _roadLookupGrid[k] = bucket;
                        }
                        bucket.Add(i);
                    }
                }
            }
        }

        /// <summary>
        /// Generates a dense, Sultanbeyli-grade Istanbul urban street &amp; apartment network across
        /// Kadıköy, Moda, Üsküdar (Asian Side) and Beşiktaş, Galata/Beyoğlu, Sultanahmet &amp; Kapalıçarşı (European Side),
        /// reusing the exact same chunked PBR asphalt, sidewalks, streetlamps, İETT stops, signs &amp; 6-palette Turkish buildings.
        /// </summary>
        private static void AppendIstanbulCityDistricts(
            List<RoadSegmentDto> segments,
            BuildingDto[] standing,
            out List<BuildingDto> buildings,
            out List<StreetSignDto> signs)
        {
            var bList = new List<BuildingDto>(240);
            var sList = new List<StreetSignDto>(32);

            var istSegs = new List<RoadSegmentDto>(48);
            void AddRoad(string name, float x0, float z0, float x1, float z1, float width, int roadType)
            {
                istSegs.Add(new RoadSegmentDto
                {
                    name = name, x0 = x0, z0 = z0, x1 = x1, z1 = z1,
                    width = width, isMajor = roadType <= 2, roadType = roadType
                });
                // Beside the kerb, away from the crossings
                Vector2 dir = new Vector2(x1 - x0, z1 - z0).normalized, post = default;
                foreach (float t in new[] { .5f, .42f, .58f, .34f, .66f, .26f, .74f })
                {
                    post = new Vector2(Mathf.Lerp(x0, x1, t), Mathf.Lerp(z0, z1, t)) + new Vector2(-dir.y, dir.x) * (width * .5f + 1.2f);
                    bool free = post.x > -890f || Mathf.Abs(post.y + 195f) > 12f;      // not in the gate of the bazaar
                    foreach (IslandRoads.Road[] list in new[] { IslandRoads.West, IslandRoads.WestStreets })
                        foreach (IslandRoads.Road r in list)
                            free &= post.x < Mathf.Min(r.Ax, r.Bx) - r.Width || post.x > Mathf.Max(r.Ax, r.Bx) + r.Width || post.y < Mathf.Min(r.Az, r.Bz) - r.Width || post.y > Mathf.Max(r.Az, r.Bz) + r.Width
                                || (Mathf.Abs(r.Ax - r.Bx) < .1f ? Mathf.Abs(post.x - r.Ax) : Mathf.Abs(post.y - r.Az)) > r.Width * .5f + .6f;
                    if (free) break;
                }
                sList.Add(new StreetSignDto
                {
                    name = name,
                    x = post.x,
                    z = post.y,
                    yaw = Mathf.Atan2(x1 - x0, z1 - z0) * Mathf.Rad2Deg
                });
            }

            // Both shores: the list every other user of these roads reads as well
            foreach (IslandRoads.Road r in IslandRoads.WestStreets) AddRoad(r.Name, r.Ax, r.Az, r.Bx, r.Bz, r.Width, r.Type);

            segments.AddRange(istSegs);

            // Kept free of houses: squares, sights, the walk-in shops, and everything that stands or happens beside a street
            (float x, float z, float rx, float rz)[] keepClear =
            {
                (-548f, -170f, 28f, 64f), // Üsküdar waterfront promenade
                (-530f,  210f, 32f, 38f), // Kadıköy Boğa Square + facades
                (-552f,  280f, 30f, 40f), // Moda shore & park
                (-805f,  100f, 30f, 34f), // Beşiktaş Square and its two shops
                (-855f,  195f, 44f, 50f), // Galata Plaza, İstiklal & Beyoğlu facades
                (-855f, -195f, 43f, 43f), // Sultanahmet Square & Mosque
                (-938f, -195f, 29f, 24f), // Kapalıçarşı Grand Bazaar
                (-543.5f, 266f, 8f, 8f), (-543.5f, -154f, 8f, 8f), // shops of the east shore
                // Tree planters outside the squares
                (-494f, 162f, 2.5f, 2.5f), (-516f, 256f, 2.5f, 2.5f), (-500f, -168f, 2.5f, 2.5f), (-520f, -220f, 2.5f, 2.5f),
                (-848f, 86f, 2.5f, 2.5f), (-902f, 172f, 2.5f, 2.5f), (-884f, -162f, 2.5f, 2.5f)
            };

            // Every street runs along an axis, so a house is a plain rectangle: hx, hz are its half sizes on the ground.
            // It used to be measured as a circle round its longest side, wider than its distance to its own street, and nearly no house was left.
            bool IsSpotClear(float bx, float bz, float hx, float hz)
            {
                if (bx + hx > -464f || bx - hx < -1002f) return false;
                if (bx + hx > -785f && bx - hx < -560f) return false;                    // the strait, and an open view of it from the coast road
                if (Mathf.Abs(bz) < 16f + hz) return false;
                if (Mathf.Abs(bx + 530f) < 9.5f + hx) return false;                      // Anadolu Sahil Yolu

                foreach (var kc in keepClear)
                    if (Mathf.Abs(bx - kc.x) < kc.rx + hx && Mathf.Abs(bz - kc.z) < kc.rz + hz) return false;

                foreach (RoadSegmentDto s in istSegs)
                {
                    float half = s.width * .5f + 3.2f;                                   // with its pavement
                    if (bx + hx > Mathf.Min(s.x0, s.x1) - half && bx - hx < Mathf.Max(s.x0, s.x1) + half
                        && bz + hz > Mathf.Min(s.z0, s.z1) - half && bz - hz < Mathf.Max(s.z0, s.z1) + half) return false;
                }

                if (standing != null && bx + hx > -500f)
                    foreach (BuildingDto o in standing)                                  // the first houses of the island
                    {
                        float r = Mathf.Max(o.w, o.d) * .5f + 1.4f;
                        if (Mathf.Abs(bx - o.x) < hx + r && Mathf.Abs(bz - o.z) < hz + r) return false;
                    }

                foreach (BuildingDto o in bList)
                {
                    bool turned = Mathf.Abs(Mathf.Sin(o.yaw * Mathf.Deg2Rad)) > .7f;
                    float ox = (turned ? o.d : o.w) * .5f, oz = (turned ? o.w : o.d) * .5f;
                    if (Mathf.Abs(bx - o.x) < hx + ox + 1.4f && Mathf.Abs(bz - o.z) < hz + oz + 1.4f) return false;
                }
                return true;
            }

            // Deterministically populate realistic Turkish multi-story apartments & shops along BOTH sides of every Istanbul street!
            var rng = new System.Random(1453);
            for (int si = 0; si < istSegs.Count; si++)
            {
                RoadSegmentDto s = istSegs[si];
                float dx = s.x1 - s.x0, dz = s.z1 - s.z0;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                if (len < 22f) continue;
                float ux = dx / len, uz = dz / len;
                float rx = -uz, rz = ux; // street right normal
                float streetYaw = Mathf.Atan2(ux, uz) * Mathf.Rad2Deg;

                for (float dist = 16f; dist <= len - 14f; dist += 16.5f)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float bw = 11.2f + (float)rng.NextDouble() * 3.8f;
                        float bd =  8.6f + (float)rng.NextDouble() * 2.6f;
                        float offset = s.width * 0.5f + 3.6f + bd * 0.5f;
                        float bx = s.x0 + ux * dist + rx * (side * offset);
                        float bz = s.z0 + uz * dist + rz * (side * offset);
                        bool streetAlongZ = Mathf.Abs(uz) > .5f;
                        if (!IsSpotClear(bx, bz, (streetAlongZ ? bd : bw) * .5f, (streetAlongZ ? bw : bd) * .5f)) continue;

                        int floors = (s.roadType == 0) ? rng.Next(4, 6) : rng.Next(3, 5);
                        float bh = floors * 3.05f + 0.55f;
                        // Door and shop windows toward the road (they looked into the back yards)
                        float faceYaw = streetYaw + (side > 0 ? 90f : -90f);
                        bList.Add(new BuildingDto
                        {
                            x = bx,
                            z = bz,
                            yaw = faceYaw,
                            w = bw,
                            d = bd,
                            h = bh,
                            floors = floors,
                            palette = rng.Next(0, 6),
                            hasShop = (s.roadType <= 2) || (rng.NextDouble() < 0.45),
                            pitchedRoof = rng.NextDouble() < 0.82
                        });
                    }
                }
            }

            buildings = bList;
            signs = sList;
        }

        /// <summary>
        /// Fast O(1) spatial-grid lookup returning the exact real Google Maps street name
        /// within 18m of any of Hamidiye Mahallesi's 715 road segments (used by StreetNameTracker).
        /// </summary>
        public bool TryResolveStreetName(Vector3 worldPos, out string streetName)
        {
            streetName = null;
            if (_layout == null || _layout.segments == null) return false;

            int gx = Mathf.FloorToInt(worldPos.x / LookupCellSize);
            int gz = Mathf.FloorToInt(worldPos.z / LookupCellSize);
            if (!_roadLookupGrid.TryGetValue(CellKey(gx, gz), out List<int> bucket))
            {
                return false;
            }

            float bestDist = 19f;
            string bestName = null;
            for (int i = 0; i < bucket.Count; i++)
            {
                RoadSegmentDto s = _layout.segments[bucket[i]];
                float d = DistPointToSegmentXZ(worldPos.x, worldPos.z, s.x0, s.z0, s.x1, s.z1);
                float effective = d - (s.isMajor ? 2.5f : 0f);
                if (d <= s.width * 0.5f + 13.5f && effective < bestDist)
                {
                    bestDist = effective;
                    bestName = s.name;
                }
            }

            if (string.IsNullOrEmpty(bestName)) return false;
            streetName = bestName;
            return true;
        }

        private const float RingKerb = 1.5f;

        /// <summary>
        /// The ring road came later than the street map, so houses stood on its asphalt: each one steps
        /// to the nearer free side, and one that finds no room there is left out.
        /// </summary>
        private void KeepRingRoadFree(List<BuildingDto> houses)
        {
            int moved = 0, dropped = 0;
            for (int i = houses.Count - 1; i >= 0; i--)
            {
                BuildingDto b = houses[i];
                Vector2 half = HalfExtents(b);
                int road = RingRoadUnder(b.x, b.z, half);
                if (road < 0) continue;

                Vector4 r = OuterIslandExpansion.RingRoads[road];
                bool alongX = r.z > r.w;
                float centre = alongX ? r.y : r.x;
                float reach = (alongX ? r.w * 0.5f + half.y : r.z * 0.5f + half.x) + RingKerb + 0.1f;
                float near = (alongX ? b.z : b.x) >= centre ? 1f : -1f;
                bool placed = false;
                for (int side = 0; side < 2 && !placed; side++)
                {
                    float to = centre + (side == 0 ? near : -near) * reach;
                    float x = alongX ? b.x : to, z = alongX ? to : b.z;
                    if (!IsFreeForHouse(houses, i, x, z, half)) continue;
                    b.x = x;
                    b.z = z;
                    placed = true;
                }
                if (placed) moved++;
                else { houses.RemoveAt(i); dropped++; }
            }
            Debug.Log($"[OurWorld] Ring road cleared: {moved} houses moved beside it, {dropped} left out.");
        }

        private static Vector2 HalfExtents(BuildingDto b)
        {
            float c = Mathf.Abs(Mathf.Cos(b.yaw * Mathf.Deg2Rad)), s = Mathf.Abs(Mathf.Sin(b.yaw * Mathf.Deg2Rad));
            return new Vector2((b.w * c + b.d * s) * 0.5f, (b.w * s + b.d * c) * 0.5f);
        }

        private static int RingRoadUnder(float x, float z, Vector2 half)
        {
            for (int i = 0; i < OuterIslandExpansion.RingRoads.Length; i++)
            {
                Vector4 r = OuterIslandExpansion.RingRoads[i];
                if (Mathf.Abs(x - r.x) < r.z * 0.5f + half.x + RingKerb &&
                    Mathf.Abs(z - r.y) < r.w * 0.5f + half.y + RingKerb) return i;
            }
            return -1;
        }

        private bool IsFreeForHouse(List<BuildingDto> houses, int self, float x, float z, Vector2 half)
        {
            if (!IslandDesertedOceanBuilder.IsInsideBuildArea(x, z) || RingRoadUnder(x, z, half) >= 0) return false;
            for (int i = 0; i < houses.Count; i++)
            {
                if (i == self) continue;
                Vector2 o = HalfExtents(houses[i]);
                if (Mathf.Abs(x - houses[i].x) < half.x + o.x + 1.5f && Mathf.Abs(z - houses[i].z) < half.y + o.y + 1.5f) return false;
            }
            float radius = Mathf.Max(half.x, half.y);
            foreach (RoadSegmentDto s in _layout.segments)
                if (DistPointToSegmentXZ(x, z, s.x0, s.z0, s.x1, s.z1) < s.width * 0.5f + radius + 1.5f) return false;
            return true;
        }

        /// <summary>
        /// Exact O(1) asphalt-footprint test across all 715 Google Maps road segments.
        /// Returns true if (x, z) lies inside any road's drivable asphalt (half-width minus insetMargin),
        /// along with the perpendicular push-out direction and distance to clear the road onto the sidewalk.
        /// </summary>
        public bool IsPointOnRoadAsphalt(float x, float z, float insetMargin, out string roadName, out Vector2 pushOutDir, out float clearDist)
        {
            roadName = null;
            pushOutDir = Vector2.right;
            clearDist = 0f;
            if (_layout == null || _layout.segments == null) return false;

            int gx = Mathf.FloorToInt(x / LookupCellSize);
            int gz = Mathf.FloorToInt(z / LookupCellSize);
            if (!_roadLookupGrid.TryGetValue(CellKey(gx, gz), out List<int> bucket)) return false;

            for (int i = 0; i < bucket.Count; i++)
            {
                RoadSegmentDto s = _layout.segments[bucket[i]];
                float halfW = Mathf.Max(2.0f, s.width * 0.5f) - insetMargin;
                if (halfW <= 0.25f) continue;

                float dx = s.x1 - s.x0;
                float dz = s.z1 - s.z0;
                float l2 = dx * dx + dz * dz;
                if (l2 < 1e-4f) continue;
                float t = Mathf.Clamp01(((x - s.x0) * dx + (z - s.z0) * dz) / l2);
                float cx = s.x0 + t * dx;
                float cz = s.z0 + t * dz;
                float ox = x - cx;
                float oz = z - cz;
                float dist = Mathf.Sqrt(ox * ox + oz * oz);
                if (dist < halfW)
                {
                    roadName = s.name;
                    if (dist > 0.01f)
                    {
                        pushOutDir = new Vector2(ox / dist, oz / dist);
                    }
                    else
                    {
                        float len = Mathf.Sqrt(l2);
                        pushOutDir = new Vector2(-dz / len, dx / len);
                    }
                    clearDist = (s.width * 0.5f + 2.2f) - dist;
                    return true;
                }
            }
            return false;
        }

        private static float DistPointToSegmentXZ(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax;
            float dz = bz - az;
            float l2 = dx * dx + dz * dz;
            if (l2 < 1e-6f) return Mathf.Sqrt((px - ax) * (px - ax) + (pz - az) * (pz - az));
            float t = Mathf.Clamp01(((px - ax) * dx + (pz - az) * dz) / l2);
            float cx = ax + t * dx;
            float cz = az + t * dz;
            return Mathf.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz));
        }

        // =====================================================================
        // SHARED GPU-INSTANCED PBR MATERIALS (ZERO PLASTIC LOOK!)
        // =====================================================================
        private Material CreatePbrMat(string matName, Color col, float smoothness, float metallic = 0f, string albedoTex = null, string normalTex = null, float bumpScale = 0.6f)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh) { name = matName, enableInstancing = true };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);

            if (!string.IsNullOrEmpty(albedoTex))
            {
                Texture2D alb = Resources.Load<Texture2D>(ThemeTexRoot + albedoTex);
                if (alb != null)
                {
                    alb.filterMode = FilterMode.Trilinear;
                    if (alb.anisoLevel < 9) alb.anisoLevel = 9;
                    if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, alb);
                    if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, alb);
                }
            }
            if (!string.IsNullOrEmpty(normalTex) && m.HasProperty(BumpMapId))
            {
                Texture2D nor = Resources.Load<Texture2D>(ThemeTexRoot + normalTex);
                if (nor != null)
                {
                    nor.filterMode = FilterMode.Trilinear;
                    if (nor.anisoLevel < 9) nor.anisoLevel = 9;
                    if (nor.mipMapBias < 0.22f) nor.mipMapBias = 0.25f;
                    m.SetTexture(BumpMapId, nor);
                    if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }

            _ownedMats.Add(m);
            return WorldSurface.Adapt(m);
        }

        private void BuildSharedPbrMaterials()
        {
            // Photo-matched Sultanbeyli · Hamidiye Mahallesi road & sidewalk PBR materials
            // (directly matched to Google Street View: Petrol Yolu Cd., Atatürk Cd., Hasan Sezai Sk., Vişne Sk., Sudan Sk.)
            _asphaltMat = CreatePbrMat("HamFull_Asphalt", new Color(0.92f, 0.91f, 0.89f), 0.14f, 0f, "hamidiye_asphalt_albedo", "hamidiye_asphalt_normal", 0.34f);
            _sidewalkConcreteMat = CreatePbrMat("HamFull_SidewalkConcrete", new Color(0.96f, 0.95f, 0.93f), 0.16f, 0f, "hamidiye_concrete_slab_albedo", "hamidiye_concrete_slab_normal", 0.32f);
            _sidewalkKilitRedMat = CreatePbrMat("HamFull_SidewalkKilitRed", new Color(0.97f, 0.95f, 0.94f), 0.15f, 0f, "hamidiye_kilitparke_red_albedo", "hamidiye_kilitparke_red_normal", 0.38f);
            _curbMat = CreatePbrMat("HamFull_Curb", new Color(0.71f, 0.70f, 0.67f), 0.14f, 0f, null, "ph_plaster_normal", 0.35f);
            _curbYellowMat = CreatePbrMat("HamFull_CurbYellow", new Color(0.92f, 0.73f, 0.13f), 0.22f, 0f, null, "ph_plaster_normal", 0.22f);
            _laneWhiteMat = CreatePbrMat("HamFull_LaneWhite", new Color(0.94f, 0.93f, 0.90f), 0.18f);
            _guardrailGalvMat = CreatePbrMat("HamFull_GuardrailGalv", new Color(0.74f, 0.76f, 0.79f), 0.54f, 0.74f, null, "metal_brushed_normal", 0.28f);
            _rawBrickMat = CreatePbrMat("HamFull_RawBrickWall", new Color(0.80f, 0.60f, 0.47f), 0.08f, 0f, "facade_plaster_weathered_albedo", "ph_plaster_normal", 0.6f);
            _manholeIronMat = CreatePbrMat("HamFull_ManholeIron", new Color(0.18f, 0.19f, 0.21f), 0.36f, 0.56f, null, "metal_brushed_normal", 0.34f);
            _iettBlueMat = CreatePbrMat("HamFull_IettBlue", new Color(0.08f, 0.35f, 0.69f), 0.42f, 0.14f);
            _lampWarmMat = CreatePbrMat("HamFull_LampWarm", new Color(0.99f, 0.90f, 0.64f), 0.72f);
            _wireDarkMat = CreatePbrMat("HamFull_OverheadWire", new Color(0.11f, 0.11f, 0.12f), 0.16f);
            _mosqueGreenMat = CreatePbrMat("HamFull_MosqueGreen", new Color(0.14f, 0.42f, 0.25f), 0.22f, 0f, null, "ph_plaster_normal", 0.28f);

            _glassMat = CreatePbrMat("HamFull_WindowGlass", new Color(0.16f, 0.27f, 0.36f), 0.88f, 0.22f);
            _roofTileMat = CreatePbrMat("HamFull_RoofTile", new Color(0.76f, 0.42f, 0.30f), 0.16f, 0f, "ph_rooftiles_albedo", "ph_rooftiles_normal", 0.55f);
            _roofDarkMat = CreatePbrMat("HamFull_RoofDark", new Color(0.28f, 0.30f, 0.33f), 0.24f, 0.18f, null, "metal_brushed_normal", 0.25f);
            _trimDarkMat = CreatePbrMat("HamFull_TrimDark", new Color(0.15f, 0.16f, 0.18f), 0.44f, 0.52f, null, "metal_brushed_normal", 0.22f);
            _whiteTrimMat = CreatePbrMat("HamFull_WhitePVC", new Color(0.94f, 0.93f, 0.90f), 0.32f);
            _signRedMat = CreatePbrMat("HamFull_SignRed", new Color(0.78f, 0.12f, 0.14f), 0.34f);
            _awningTerracottaMat = CreatePbrMat("HamFull_AwningTerra", new Color(0.82f, 0.32f, 0.18f), 0.14f, 0f, "fabric_linen_albedo", "fabric_linen_normal", 0.55f);
            _awningNavyMat = CreatePbrMat("HamFull_AwningNavy", new Color(0.14f, 0.32f, 0.58f), 0.14f, 0f, "fabric_linen_albedo", "fabric_linen_normal", 0.55f);
            _domeSilverMat = CreatePbrMat("HamFull_MosqueDome", new Color(0.56f, 0.60f, 0.64f), 0.58f, 0.62f, null, "metal_brushed_normal", 0.25f);
            _goldMat = CreatePbrMat("HamFull_GoldBrass", new Color(0.90f, 0.72f, 0.22f), 0.82f, 0.85f);

            // Authentic Sultanbeyli warm residential plaster palette (matte stucco, zero plastic!)
            _plasterMats = new[]
            {
                CreatePbrMat("HamFull_PlasterCream",  new Color(0.91f, 0.87f, 0.80f), 0.14f, 0f, null, "ph_plaster_normal", 0.32f),
                CreatePbrMat("HamFull_PlasterPeach",  new Color(0.86f, 0.68f, 0.54f), 0.14f, 0f, null, "ph_plaster_normal", 0.32f),
                CreatePbrMat("HamFull_PlasterTan",    new Color(0.79f, 0.74f, 0.63f), 0.14f, 0f, null, "ph_plaster_normal", 0.32f),
                CreatePbrMat("HamFull_PlasterBlue",   new Color(0.68f, 0.80f, 0.86f), 0.15f, 0f, null, "ph_plaster_normal", 0.30f),
                CreatePbrMat("HamFull_PlasterTerra",  new Color(0.78f, 0.48f, 0.38f), 0.14f, 0f, null, "ph_plaster_normal", 0.34f),
                CreatePbrMat("HamFull_PlasterSlate",  new Color(0.58f, 0.61f, 0.65f), 0.16f, 0f, null, "ph_plaster_normal", 0.30f)
            };
        }

        // =====================================================================
        // CHUNKED 260m x 260m MERGED-MESH STREET & BUILDING BUILDER
        // =====================================================================
        private sealed class ChunkBuilderData
        {
            public int Cx, Cz;
            public readonly MeshAcc Asphalt = new MeshAcc();
            public readonly MeshAcc SidewalkConcrete = new MeshAcc();
            public readonly MeshAcc SidewalkKilitRed = new MeshAcc();
            public readonly MeshAcc Curb = new MeshAcc();
            public readonly MeshAcc CurbYellow = new MeshAcc();
            public readonly MeshAcc LaneWhite = new MeshAcc();
            public readonly MeshAcc GuardrailGalv = new MeshAcc();
            public readonly MeshAcc RawBrickWall = new MeshAcc();
            public readonly MeshAcc ManholeIron = new MeshAcc();
            public readonly MeshAcc IettBlue = new MeshAcc();
            public readonly MeshAcc LampWarm = new MeshAcc();
            public readonly MeshAcc WireDark = new MeshAcc();
            public readonly MeshAcc Glass = new MeshAcc();
            public readonly MeshAcc RoofTile = new MeshAcc();
            public readonly MeshAcc RoofDark = new MeshAcc();
            public readonly MeshAcc WhiteTrim = new MeshAcc();
            public readonly MeshAcc TrimDark = new MeshAcc();
            public readonly MeshAcc AwningA = new MeshAcc();
            public readonly MeshAcc AwningB = new MeshAcc();
            public readonly MeshAcc[] Plaster = new MeshAcc[6];
            public readonly List<BuildingDto> Buildings = new List<BuildingDto>(32);
            public readonly List<StreetSignDto> Signs = new List<StreetSignDto>(8);
            public readonly List<Vector3> TreeSpots = new List<Vector3>(12);
            public readonly List<Pose> UtilityBoxSpots = new List<Pose>(4);
            public readonly List<KeyValuePair<string, Pose>> ClutterSpots = new List<KeyValuePair<string, Pose>>(16);
            public int IettShelterCount;

            public ChunkBuilderData(int cx, int cz)
            {
                Cx = cx; Cz = cz;
                for (int i = 0; i < 6; i++) Plaster[i] = new MeshAcc();
            }
        }

        private ChunkBuilderData GetOrCreateChunk(Dictionary<long, ChunkBuilderData> map, float x, float z)
        {
            int cx = Mathf.FloorToInt(x / ChunkSize);
            int cz = Mathf.FloorToInt(z / ChunkSize);
            long k = CellKey(cx, cz);
            if (!map.TryGetValue(k, out ChunkBuilderData d))
            {
                d = new ChunkBuilderData(cx, cz);
                map[k] = d;
            }
            return d;
        }

        private void BuildChunkedStreetsAndBuildings()
        {
            Dictionary<long, ChunkBuilderData> chunkMap = new Dictionary<long, ChunkBuilderData>(36);

            // Pavements, kerbs and markings end where another road begins
            var roads = new RoadCrossings();
            foreach (RoadSegmentDto s in _layout.segments) roads.Add(s.x0, s.z0, s.x1, s.z1, s.width, .1f);
            foreach (IslandRoads.Road r in IslandRoads.Fixed) roads.Add(r.Ax, r.Az, r.Bx, r.Bz, r.Width);
            foreach (IslandRoads.Road r in IslandRoads.West) roads.Add(r.Ax, r.Az, r.Bx, r.Bz, r.Width);
            _roads = roads;
            var parts = new List<Vector2>(8);

            // 1. Add ALL 715 photo-matched Google Street View road segments (4 distinct Hamidiye road typologies!)
            for (int i = 0; i < _layout.segments.Length; i++)
            {
                RoadSegmentDto s = _layout.segments[i];
                float dx = s.x1 - s.x0;
                float dz = s.z1 - s.z0;
                float len = Mathf.Sqrt(dx * dx + dz * dz);
                if (len < 3f) continue;

                float mx = (s.x0 + s.x1) * 0.5f;
                float mz = (s.z0 + s.z1) * 0.5f;
                ChunkBuilderData ch = GetOrCreateChunk(chunkMap, mx, mz);

                Vector3 dir = new Vector3(dx / len, 0f, dz / len);
                Vector3 right = new Vector3(-dir.z, 0f, dir.x);
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
                Vector3 segStart = new Vector3(s.x0, 0f, s.z0);
                Vector3 mid = new Vector3(mx, 0.016f, mz);

                int rtype = s.roadType;

                // Deterministic micro-elevation hierarchy (tier + axis + index) so overlapping intersections
                // NEVER share an exact coplanar Y plane and NEVER z-fight or swim as the player walks!
                float tierY = rtype == 0 ? 0.018f : (rtype == 1 ? 0.012f : (rtype == 2 ? 0.006f : 0f));
                float axisY = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? 0.0032f : 0f;
                float segYOff = tierY + axisY + (i % 7) * 0.00045f;
                float roadH = 0.032f + segYOff;
                float roadTopY = roadH;
                float swYOff = (rtype == 0 ? 0.008f : (rtype == 1 ? 0.005f : (rtype == 2 ? 0.002f : 0f)))
                             + (Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? 0.0024f : 0f)
                             + (i % 5) * 0.0005f;
                mid = new Vector3(mx, roadH * 0.5f, mz);

                // Seamless overlapping weathered asphalt with lane-calibrated UVs:
                // 2-way boulevards/collectors get 2 tire-track lane pairs across width; narrow side streets get 1 center pair!
                float bend0 = roads.Bend(i, false), bend1 = roads.Bend(i, true);
                float over0 = .3f + bend0 * s.width * .5f, over1 = .3f + bend1 * s.width * .5f;
                // Where two streets of the west shore end in one corner, both go round it: the outer quarter had neither asphalt nor pavement
                int outer0 = 0, outer1 = 0;
                float turn0 = mx < -450f ? roads.Corner(i, false, out outer0) : 0f, turn1 = mx < -450f ? roads.Corner(i, true, out outer1) : 0f;
                over0 = Mathf.Max(over0, turn0); over1 = Mathf.Max(over1, turn1);
                float roadLen = len + over0 + over1;
                Vector3 roadMid = mid + dir * ((over1 - over0) * .5f);

                // One strip along the street, in as many pieces as the crossing roads leave
                void Strip(MeshAcc acc, float lat, float width, float bottom, float height, float uv, float minLength = .5f, float gap = 0f, bool lanes = false)
                {
                    float reach = Mathf.Abs(lat) + width * .5f;
                    float past0 = turn0 > 0f && lat * outer0 > 0f ? turn0 + reach - s.width * .5f : bend0 * reach;
                    float past1 = turn1 > 0f && lat * outer1 > 0f ? turn1 + reach - s.width * .5f : bend1 * reach;
                    roads.Free(i, -past0, len + past1, lat - width * .5f, lat + width * .5f, gap, parts);
                    foreach (Vector2 p in parts)
                    {
                        if (p.y - p.x < minLength) continue;
                        Vector3 at = segStart + dir * ((p.x + p.y) * .5f) + right * lat + new Vector3(0f, bottom + height * .5f, 0f);
                        if (lanes) acc.AddBoxUV(at, new Vector3(width, height, p.y - p.x), rot, uv, uv, uv);
                        else acc.AddBox(at, new Vector3(width, height, p.y - p.x), rot, uvScale: uv);
                    }
                }
                void Dashes(float length, float pitch)
                {
                    roads.Free(i, 0f, len, -.3f, .3f, 2.4f, parts);
                    foreach (Vector2 p in parts)
                    {
                        int n = Mathf.FloorToInt((p.y - p.x) / pitch);
                        for (int d = 0; d < n; d++)
                            ch.LaneWhite.AddBox(segStart + dir * Mathf.Lerp(p.x, p.y, (d + .5f) / n) + new Vector3(0f, roadTopY + .008f, 0f), new Vector3(.16f, .012f, length), rot, uvScale: .5f);
                    }
                }
                float asphaltUvX = (rtype <= 2 ? 2.0f : 1.0f) / Mathf.Max(3f, s.width);
                ch.Asphalt.AddBoxUV(roadMid, new Vector3(s.width, roadH, roadLen), rot, asphaltUvX, 0.25f, 0.16f);

                // Flush cast-iron manhole covers & curb gutter drain grates cleanly elevated above roadTopY
                if (len >= 18f)
                {
                    int mhCount = Mathf.Clamp(Mathf.FloorToInt(len / 28f), 1, 6);
                    for (int m = 0; m < mhCount; m++)
                    {
                        float t = (m + 0.5f) / mhCount;
                        Vector3 baseP = segStart + dir * (len * t);
                        roads.Free(i, len * t - 1f, len * t + 1f, -s.width * .5f, s.width * .5f, 0f, parts);
                        if (parts.Count != 1 || parts[0].y - parts[0].x < 1.99f) continue;
                        float laneShift = (rtype == 0 ? 2.2f : (rtype == 3 ? 0.85f : 1.5f)) * ((m % 2 == 0) ? 1f : -1f);
                        ch.ManholeIron.AddBox(baseP + right * laneShift + new Vector3(0f, roadTopY + 0.007f, 0f), new Vector3(0.72f, 0.014f, 0.72f), rot, uvScale: 1.0f);

                        // Curb gutter drain grate (mazgal) tucked against the curbstone
                        float drainSide = (m % 2 == 0) ? -1f : 1f;
                        Vector3 drainP = baseP + right * (drainSide * (s.width * 0.5f - 0.26f)) + new Vector3(0f, roadTopY + 0.007f, 0f);
                        ch.ManholeIron.AddBox(drainP, new Vector3(0.36f, 0.014f, 0.52f), rot, uvScale: 1.0f);
                    }
                }

                // =========================================================================
                // ROAD TYPE 0: DIVIDED COMMERCIAL BOULEVARD (Petrol Yolu Cd., Fatih Blv., Orhan Gazi Cd., Antalya Cd.)
                // Matches 365 & 402 Petrol Yolu Cd. Street View: yellow-white raised center median,
                // concrete sidewalk bollards, wide concrete slab sidewalks, zebra crosswalks, İETT stops!
                // =========================================================================
                if (rtype == 0)
                {
                    if (len >= 10f)
                    {
                        float swWidth = 2.40f;
                        float swOff = s.width * 0.5f + swWidth * 0.5f + 0.09f;
                        float curbOff = s.width * 0.5f + 0.09f;
                        float swH = 0.092f + swYOff;
                        float curbH = 0.112f + swYOff;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            Strip(ch.SidewalkConcrete, side * swOff, swWidth, 0f, swH, 0.36f, lanes: true);
                            Strip(ch.Curb, side * curbOff, 0.18f, 0f, curbH, 0.35f);

                            // Chunky square concrete sidewalk bollards (beton duba) every ~6.8m along Petrol Yolu / Fatih Blv.
                            if (len >= 12f)
                            {
                                int bolCount = Mathf.Clamp(Mathf.FloorToInt(len / 6.8f), 1, 20);
                                float bolOff = curbOff + 0.26f;
                                for (int bi = 0; bi < bolCount; bi++)
                                {
                                    float distAlong = (bi + 0.5f) * (len / bolCount);
                                    Vector3 bp = segStart + dir * distAlong + right * (side * bolOff);
                                    if (roads.OnRoad(bp, .22f)) continue;
                                    if (Mathf.Abs(bp.x + 830f) < 5f && bp.z > 78f && bp.z < 122f) continue; // the two Beşiktaş shops stand here
                                    ch.Curb.AddBox(bp + new Vector3(0f, 0.32f, 0f), new Vector3(0.26f, 0.46f, 0.26f), rot, uvScale: 0.8f);
                                    ch.LaneWhite.AddBox(bp + new Vector3(0f, 0.47f, 0f), new Vector3(0.28f, 0.055f, 0.28f), rot, uvScale: 1.0f);
                                }
                            }
                        }
                    }

                    // Alternating YELLOW & WHITE painted raised center median (orta refüj)
                    if (len >= 20f)
                    {
                        roads.Free(i, 0f, len, -.3f, .3f, 0f, parts);
                        foreach (Vector2 p in parts)
                        {
                            // Open at both ends where a road crosses, for turning cars and the crosswalk; unbroken where the boulevard goes on.
                            float a = p.x > .01f || bend0 == 0f ? p.x + 5.4f : p.x, b = p.y < len - .01f || bend1 == 0f ? p.y - 5.4f : p.y;
                            if (b - a > 4f)
                            {
                                int blocks = Mathf.Max(2, Mathf.FloorToInt((b - a) / 1.85f));
                                float blockLen = (b - a) / blocks;
                                for (int k = 0; k < blocks; k++)
                                    (k % 2 == 0 ? ch.CurbYellow : ch.LaneWhite).AddBox(segStart + dir * (a + (k + .5f) * blockLen) + new Vector3(0f, roadTopY + .068f, 0f), new Vector3(.54f, .135f, blockLen - .04f), rot, uvScale: .5f);
                                ch.Curb.AddBox(segStart + dir * ((a + b) * .5f) + new Vector3(0f, roadTopY + .144f, 0f), new Vector3(.36f, .032f, b - a), rot, uvScale: .35f);
                            }
                            if (p.y - p.x < 26f) continue;
                            for (int end = 0; end < 2; end++)
                            {
                                if (end == 0 ? p.x < .01f : p.y > len - .01f) continue;                    // no crossing there
                                Vector3 zebra = segStart + dir * (end == 0 ? p.x + 3f : p.y - 3f) + new Vector3(0f, roadTopY + .008f, 0f);
                                for (int bar = -4; bar <= 4; bar++)
                                    if (Mathf.Abs(bar * 1.15f) <= s.width * .5f - .55f) ch.LaneWhite.AddBox(zebra + right * (bar * 1.15f), new Vector3(.44f, .012f, 2.45f), rot, uvScale: .5f);
                            }
                        }
                    }

                    // Galvanized boulevard cobra-head streetlamps every 28m
                    AddStreetLampRun(ch, segStart, dir, right, rot, len, s.width * 0.5f + 0.45f, side: 1f, spacing: 28f, poleH: 6.6f, withWires: false);

                    // Authentic blue-white İETT bus stop shelter (max 1 per chunk on long boulevard segments)
                    if (len >= 50f && ch.IettShelterCount < 1 && !roads.OnRoad(new Vector3(mx, 0f, mz) + right * (s.width * 0.5f + 1.85f) + dir * 2.5f, 1.6f) && !roads.OnRoad(new Vector3(mx, 0f, mz) + right * (s.width * 0.5f + 1.85f) - dir * 2.5f, 1.6f))
                    {
                        Vector3 busBase = new Vector3(mx, 0.092f + swYOff, mz) + right * (s.width * 0.5f + 1.85f);
                        AddIettBusShelter(ch, busBase, dir, right, rot);
                        ch.IettShelterCount++;
                    }
                }
                // =========================================================================
                // ROAD TYPE 1: TEM O-4 SIDE ROAD (Atatürk Cd.)
                // Matches Mar 2026 Atatürk Cd. Street View: solid white road edge lines,
                // continuous galvanized W-beam TEM guardrail + steel I-posts + highway retaining wall!
                // =========================================================================
                else if (rtype == 1)
                {
                    // Continuous solid white edge lines on both sides
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Strip(ch.LaneWhite, side * (s.width * 0.5f - 0.34f), 0.16f, roadTopY + 0.002f, 0.012f, 0.5f);
                    }

                    // Dashed white centerline
                    Dashes(3.2f, 8.0f);

                    // Northern (+Z) TEM flank gets galvanized W-beam highway guardrail + concrete retaining wall
                    float temSide = (right.z >= 0f) ? 1f : -1f;
                    float guardOff = s.width * 0.5f + 0.52f;
                    roads.Free(i, 0f, len, temSide * guardOff - .2f, temSide * guardOff + .2f, .6f, parts);
                    foreach (Vector2 p in parts)
                        if (p.y - p.x > 2f) ch.GuardrailGalv.AddWBeam(segStart + dir * ((p.x + p.y) * .5f) + right * (temSide * guardOff) + new Vector3(0f, 0.635f, 0f), 0.35f, p.y - p.x, rot, -temSide);
                    int posts = Mathf.Max(2, Mathf.FloorToInt(len / 3.2f));
                    for (int pi = 0; pi <= posts; pi++)
                    {
                        float t = (float)pi / posts;
                        Vector3 pp = segStart + dir * (len * t) + right * (temSide * (guardOff + 0.08f));
                        if (roads.OnRoad(pp, .3f)) continue;
                        ch.GuardrailGalv.AddBox(pp + new Vector3(0f, 0.44f, 0f), new Vector3(0.10f, 0.88f, 0.10f), rot, uvScale: 0.8f);
                    }
                    // Concrete TEM highway retaining barrier wall behind guardrail
                    Strip(ch.Curb, temSide * (s.width * 0.5f + 1.24f), 0.36f, 0f, 1.36f, 0.28f, 2f, 1.2f);

                    // Opposite (neighborhood) flank gets concrete sidewalk + galvanized highway lamps
                    float townSide = -temSide;
                    if (len >= 10f)
                    {
                        float swWidth = 1.85f;
                        float swH = 0.092f + swYOff;
                        float curbH = 0.112f + swYOff;
                        Strip(ch.SidewalkConcrete, townSide * (s.width * 0.5f + swWidth * 0.5f + 0.09f), swWidth, 0f, swH, 0.36f, lanes: true);
                        Strip(ch.Curb, townSide * (s.width * 0.5f + 0.09f), 0.18f, 0f, curbH, 0.35f);
                    }
                    AddStreetLampRun(ch, segStart, dir, right, rot, len, s.width * 0.5f + 0.42f, side: townSide, spacing: 30f, poleH: 7.2f, withWires: false);
                }
                // =========================================================================
                // ROAD TYPE 2: COLLECTOR AVENUE (Hasan El Benna, Eyyubi, Seyyid Kutup, Abdülkadir Udeh, Mürşit, Aziziye, etc.)
                // Dashed centerline + red-grey zigzag Kilit Parke sidewalks + yellow-black speed bumps + overhead utility poles!
                // =========================================================================
                else if (rtype == 2)
                {
                    if (len >= 10f)
                    {
                        float swWidth = 1.85f;
                        float swOff = s.width * 0.5f + swWidth * 0.5f + 0.09f;
                        float curbOff = s.width * 0.5f + 0.09f;
                        float swH = 0.092f + swYOff;
                        float curbH = 0.112f + swYOff;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            Strip(ch.SidewalkKilitRed, side * swOff, swWidth, 0f, swH, 0.42f, lanes: true);
                            TryAddUtilityBox(ch, segStart, dir, right, len, s.width * 0.5f + 0.09f + swWidth - 0.34f, side, i, swH);
                            TryAddStreetClutter(ch, segStart, dir, right, len, s.width * 0.5f + 0.09f, swWidth, side, i, swH, allowTeaSet: true);

                            Strip(ch.Curb, side * curbOff, 0.18f, 0f, curbH, 0.35f);
                        }
                    }

                    // Crisp dashed white centerline
                    Dashes(3.1f, 7.5f);

                    // Alternating yellow & black rubber speed bump (kasis) on select long collector stretches
                    if (len >= 46f && (i % 3 == 0) && BumpFree(roads, i, len, s.width, parts))
                    {
                        int tiles = 8;
                        float usableW = s.width - 0.7f;
                        float tileW = usableW / tiles;
                        for (int k = 0; k < tiles; k++)
                        {
                            float lat = ((k + 0.5f) / tiles - 0.5f) * usableW;
                            MeshAcc bumpAcc = (k % 2 == 0) ? ch.CurbYellow : ch.ManholeIron;
                            bumpAcc.AddBox(new Vector3(mx, roadTopY + 0.036f, mz) + right * lat, new Vector3(tileW - 0.02f, 0.072f, 0.68f), rot, uvScale: 0.8f);
                        }
                    }

                    // Utility/streetlamp poles + subtle overhead cables along one flank
                    AddStreetLampRun(ch, segStart, dir, right, rot, len, s.width * 0.5f + 0.38f, side: 1f, spacing: 26f, poleH: 6.1f, withWires: true);
                }
                // =========================================================================
                // ROAD TYPE 3: RESIDENTIAL SIDE STREET (Vişne Sk., Sudan Sk., Hasan Sezai Sk., Leylak Sk., Emirgan Sk., etc.)
                // Matches 9 Vişne Sk., 10 Sudan Sk., 38 Hasan Sezai Sk.: ZERO centerlines, narrow weathered asphalt,
                // red-grey zigzag Kilit Parke sidewalks, low raw-brick & plaster garden walls, slim utility poles & overhead cables!
                // =========================================================================
                else
                {
                    if (len >= 10f)
                    {
                        float swWidth = 1.38f;
                        float swOff = s.width * 0.5f + swWidth * 0.5f + 0.09f;
                        float curbOff = s.width * 0.5f + 0.09f;
                        float swH = 0.088f + swYOff;
                        float curbH = 0.108f + swYOff;

                        for (int side = -1; side <= 1; side += 2)
                        {
                            Strip(ch.SidewalkKilitRed, side * swOff, swWidth, 0f, swH, 0.44f, lanes: true);
                            TryAddUtilityBox(ch, segStart, dir, right, len, s.width * 0.5f + 0.09f + swWidth - 0.32f, side, i, swH);
                            TryAddStreetClutter(ch, segStart, dir, right, len, s.width * 0.5f + 0.09f, swWidth, side, i, swH, allowTeaSet: false);

                            Strip(ch.Curb, side * curbOff, 0.16f, 0f, curbH, 0.35f);

                            // Low Turkish hollow-brick (tuğla) / plastered concrete garden walls with driveway entry gaps
                            if (len >= 24f && ((i + (side > 0 ? 1 : 0)) % 2 == 0))
                            {
                                float wallOff = s.width * 0.5f + swWidth + 0.22f;
                                int wallSegs = Mathf.Clamp(Mathf.FloorToInt((len - 9f) / 14.5f), 1, 5);
                                float pitch = (len - 9f) / wallSegs;
                                float wLen = Mathf.Min(8.8f, pitch * 0.58f);
                                bool useBrick = ((i + side) & 1) == 0;
                                MeshAcc wallAcc = useBrick ? ch.RawBrickWall : ch.Curb;
                                for (int wi = 0; wi < wallSegs; wi++)
                                {
                                    float along = 4.5f + (wi + 0.5f) * pitch;
                                    Vector3 wp = segStart + dir * along + right * (side * wallOff);
                                    if (roads.OnRoad(wp, 1f) || roads.OnRoad(wp + dir * (wLen * .5f), 1f) || roads.OnRoad(wp - dir * (wLen * .5f), 1f)) continue;
                                    wallAcc.AddBox(wp + new Vector3(0f, 0.54f, 0f), new Vector3(0.24f, 1.08f, wLen), rot, uvScale: 0.55f);
                                    ch.Curb.AddBox(wp + new Vector3(0f, 1.11f, 0f), new Vector3(0.30f, 0.07f, wLen + 0.08f), rot, uvScale: 0.4f);
                                }
                            }
                        }
                    }

                    // Slim neighborhood utility poles + subtle sagging overhead cables every 26m on one flank
                    AddStreetLampRun(ch, segStart, dir, right, rot, len, s.width * 0.5f + 0.32f, side: (i % 2 == 0) ? 1f : -1f, spacing: 26f, poleH: 5.75f, withWires: true);
                }

                // Selective boulevard & collector street trees (kept lean for mobile!)
                if (s.isMajor && rtype != 1 && len >= 34f && ch.TreeSpots.Count < 8 && (i % 3 == 0))
                {
                    Vector3 treePos = new Vector3(mx, 0.04f, mz) + right * (s.width * 0.5f + 2.75f);
                    if (!roads.OnRoad(treePos, 1f)) ch.TreeSpots.Add(treePos);
                }
            }

            // 2. Hand every building to its chunk; the models come from the WorldKit city archetypes below
            for (int i = 0; i < _layout.buildings.Length; i++)
            {
                BuildingDto b = _layout.buildings[i];
                ChunkBuilderData ch = GetOrCreateChunk(chunkMap, b.x, b.z);
                ch.Buildings.Add(b);
            }

            // 3. Assign street signs to chunks
            if (_layout.streetSigns != null)
            {
                for (int i = 0; i < _layout.streetSigns.Length; i++)
                {
                    StreetSignDto sg = _layout.streetSigns[i];
                    ChunkBuilderData ch = GetOrCreateChunk(chunkMap, sg.x, sg.z);
                    ch.Signs.Add(sg);
                }
            }

            // 4. Instantiate merged chunk GameObjects (super low draw calls + solid building BoxColliders!)
            Transform chunksRoot = new GameObject("Hamidiye_1to1_Chunks").transform;
            chunksRoot.SetParent(transform, false);

            Vector3 initPlayerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;
            bool isAndroidBuild = Application.platform == RuntimePlatform.Android;
            bool initLowTier = GraphicsProfileManager.Instance != null &&
                               GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            float initMaxDist = isAndroidBuild ? (initLowTier ? 225f : 275f) : (initLowTier ? 280f : 520f);
            float initMaxDistSq = initMaxDist * initMaxDist;

            foreach (ChunkBuilderData ch in chunkMap.Values)
            {
                Vector3 chunkCenter = new Vector3((ch.Cx + 0.5f) * ChunkSize, 0f, (ch.Cz + 0.5f) * ChunkSize);
                float initDx = chunkCenter.x - initPlayerPos.x;
                float initDz = chunkCenter.z - initPlayerPos.z;
                bool initShow = (initDx * initDx + initDz * initDz) <= initMaxDistSq;

                GameObject cGo = new GameObject($"HamChunk_{ch.Cx}_{ch.Cz}");
                cGo.SetActive(initShow);
                cGo.transform.SetParent(chunksRoot, false);

                AttachChunkMesh(cGo.transform, "Asphalt",          ch.Asphalt,          _asphaltMat,          castShadows: false);
                AttachChunkMesh(cGo.transform, "SidewalkConcrete", ch.SidewalkConcrete, _sidewalkConcreteMat, castShadows: false);
                AttachChunkMesh(cGo.transform, "SidewalkKilitRed", ch.SidewalkKilitRed, _sidewalkKilitRedMat, castShadows: false);
                AttachChunkMesh(cGo.transform, "Curbs",            ch.Curb,             _curbMat,             castShadows: false);
                AttachChunkMesh(cGo.transform, "CurbYellow",       ch.CurbYellow,       _curbYellowMat,       castShadows: false);
                AttachChunkMesh(cGo.transform, "LaneLines",        ch.LaneWhite,        _laneWhiteMat,        castShadows: false);
                AttachChunkMesh(cGo.transform, "GuardrailGalv",    ch.GuardrailGalv,    _guardrailGalvMat,    castShadows: false);
                AttachChunkMesh(cGo.transform, "RawBrickWalls",    ch.RawBrickWall,     _rawBrickMat,         castShadows: true);
                AttachChunkMesh(cGo.transform, "Manholes",         ch.ManholeIron,      _manholeIronMat,      castShadows: false);
                AttachChunkMesh(cGo.transform, "IettBlue",         ch.IettBlue,         _iettBlueMat,         castShadows: false);
                AttachChunkMesh(cGo.transform, "LampWarm",         ch.LampWarm,         _lampWarmMat,         castShadows: false);
                AttachChunkMesh(cGo.transform, "OverheadWires",    ch.WireDark,         _wireDarkMat,         castShadows: false);
                AttachChunkMesh(cGo.transform, "Windows",          ch.Glass,            _glassMat,            castShadows: false);
                AttachChunkMesh(cGo.transform, "RoofTile",         ch.RoofTile,         _roofTileMat,         castShadows: true);
                AttachChunkMesh(cGo.transform, "RoofDark",         ch.RoofDark,         _roofDarkMat,         castShadows: true);
                AttachChunkMesh(cGo.transform, "WhiteTrim",        ch.WhiteTrim,        _whiteTrimMat,        castShadows: false);
                AttachChunkMesh(cGo.transform, "TrimDark",         ch.TrimDark,         _trimDarkMat,         castShadows: false);
                AttachChunkMesh(cGo.transform, "AwningA",          ch.AwningA,          _awningTerracottaMat, castShadows: false);
                AttachChunkMesh(cGo.transform, "AwningB",          ch.AwningB,          _awningNavyMat,       castShadows: false);
                for (int p = 0; p < 6; p++)
                {
                    AttachChunkMesh(cGo.transform, $"Plaster_{p}", ch.Plaster[p], _plasterMats[p], castShadows: true);
                }

                // Solid lightweight BoxColliders for every building in this chunk (zero mesh collider overhead!)
                if (ch.Buildings.Count > 0)
                {
                    Transform colRoot = new GameObject("BuildingColliders").transform;
                    colRoot.SetParent(cGo.transform, false);
                    for (int bi = 0; bi < ch.Buildings.Count; bi++)
                    {
                        BuildingDto b = ch.Buildings[bi];
                        GameObject bcGo = new GameObject($"BCol_{bi}");
                        bcGo.transform.SetParent(colRoot, false);
                        bcGo.transform.SetPositionAndRotation(new Vector3(b.x, b.h * 0.5f, b.z), Quaternion.Euler(0f, b.yaw, 0f));
                        BoxCollider bc = bcGo.AddComponent<BoxCollider>();
                        bc.size = new Vector3(b.w, b.h, b.d);
                        CityBlocks.Place(colRoot, new Vector3(b.x, 0f, b.z), b.yaw, b.w, b.d, b.h, b.floors, b.palette, b.hasShop, b.pitchedRoof);
                    }
                }

                // Authentic Red Istanbul Street Signs for every street in this chunk
                for (int si = 0; si < ch.Signs.Count; si++)
                {
                    BuildRedIstanbulStreetSign(cGo.transform, ch.Signs[si]);
                }

                // Scanned Poly Haven street electrical cabinets (AYEDAŞ-style grey pano, solid BoxCollider!)
                for (int ui = 0; ui < ch.UtilityBoxSpots.Count; ui++)
                {
                    Pose up = ch.UtilityBoxSpots[ui];
                    GameObject uGo = OurWorldModelLibrary.InstantiateModel("OW_StreetUtilityBox", cGo.transform, up.position, up.rotation, Vector3.one, removeColliders: true);
                    if (uGo != null) WorldPhysicsSolidifier.EnsureBoxCollider(uGo, new Vector3(0f, 0.72f, 0f), new Vector3(0.84f, 1.44f, 0.54f));
                }

                // Everyday sidewalk life: çay ocağı monobloc chairs, greengrocer crate stacks, bin bags (solid colliders!)
                for (int ci = 0; ci < ch.ClutterSpots.Count; ci++)
                {
                    if (isAndroidBuild && (ci & 1) == 1) continue;
                    KeyValuePair<string, Pose> cs = ch.ClutterSpots[ci];
                    GameObject clGo = OurWorldModelLibrary.InstantiateModel(cs.Key, cGo.transform, cs.Value.position, cs.Value.rotation, Vector3.one, removeColliders: true);
                    if (clGo != null) WorldPhysicsSolidifier.EnsureSolidBoundsCollider(clGo, minSize: 0.30f, shrinkXZ: 0.88f);
                }

                // Sculpted Botanical Roadside Trees (solid trunk CapsuleCollider so players/cars never pass through trees!)
                for (int ti = 0; ti < ch.TreeSpots.Count; ti++)
                {
                    if (isAndroidBuild && (ti & 1) == 1) continue;
                    string treeModel = (ti % 2 == 0) ? "OW_PlaneTree" : "OW_AydosPineTree";
                    GameObject tGo = OurWorldModelLibrary.InstantiateModel(
                        treeModel, cGo.transform,
                        ch.TreeSpots[ti],
                        Quaternion.Euler(0f, (ti * 67f) % 360f, 0f),
                        Vector3.one * 0.92f,
                        removeColliders: true);
                    if (tGo != null) WorldPhysicsSolidifier.EnsureTrunkCollider(tGo, radius: 0.36f, height: 3.2f);
                }

                _chunks.Add(new ChunkEntry { Root = cGo, Center = chunkCenter, Active = initShow });
            }
        }

        /// <summary>
        /// Queues a realistic street electrical cabinet at the back edge of a sidewalk, door facing the road.
        /// Deterministic per segment/side and capped per chunk to stay cheap on mobile.
        /// </summary>
        private static RoadCrossings _roads;

        private static bool BumpFree(RoadCrossings roads, int road, float len, float width, List<Vector2> parts)
        {
            roads.Free(road, len * .5f - 8f, len * .5f + 8f, -width * .5f, width * .5f, 0f, parts);
            return parts.Count == 1 && parts[0].y - parts[0].x > 15.9f;
        }

        private static void TryAddUtilityBox(ChunkBuilderData ch, Vector3 segStart, Vector3 dir, Vector3 right,
            float len, float latOffset, int side, int segIndex, float sidewalkTop)
        {
            const int MaxPerChunk = 3;
            if (len < 30f || ch.UtilityBoxSpots.Count >= MaxPerChunk) return;
            if ((segIndex * 7 + (side > 0 ? 3 : 0)) % 9 != 0) return;
            float along = len * (side > 0 ? 0.36f : 0.62f);
            Vector3 pos = segStart + dir * along + right * (side * latOffset);
            if (_roads.OnRoad(pos, .6f)) return;
            pos.y = sidewalkTop;
            Vector3 face = -right * side;   // doors toward the road
            face.y = 0f;
            if (face.sqrMagnitude < 1e-4f) return;
            // Poly Haven exports keep the model's front on local -Z
            ch.UtilityBoxSpots.Add(new Pose(pos, Quaternion.LookRotation(-face.normalized, Vector3.up)));
        }

        /// <summary>
        /// Deterministic sidewalk clutter per segment side (max 14 props per chunk):
        /// bin bags beside the electrical pano or at the curb, a tea-house set (two monobloc chairs + crate table)
        /// against the building line on wide collector sidewalks, and small greengrocer crate stacks.
        /// </summary>
        private static void TryAddStreetClutter(ChunkBuilderData ch, Vector3 segStart, Vector3 dir, Vector3 right,
            float len, float curbLat, float swWidth, int side, int segIndex, float sidewalkTop, bool allowTeaSet)
        {
            const int MaxPerChunk = 14;
            if (len < 20f || ch.ClutterSpots.Count >= MaxPerChunk - 3) return;
            int h = segIndex * 13 + (side > 0 ? 5 : 0);
            Vector3 inward = -right * side; inward.y = 0f;
            Vector3 flatDir = dir; flatDir.y = 0f;
            if (inward.sqrMagnitude < 1e-4f || flatDir.sqrMagnitude < 1e-4f) return;
            inward.Normalize(); flatDir.Normalize();
            float buildingLat = curbLat + swWidth - 0.42f;

            void Put(string model, float along, float lat, float yawDeg)
            {
                Vector3 p = segStart + dir * along + right * (side * lat);
                if (_roads.OnRoad(p, .3f)) return;
                p.y = sidewalkTop;
                Quaternion r = Quaternion.AngleAxis(yawDeg, Vector3.up) * Quaternion.LookRotation(-inward, Vector3.up); // front (-Z) toward the road
                ch.ClutterSpots.Add(new KeyValuePair<string, Pose>(model, new Pose(p, r)));
            }

            // Bin bags next to this side's utility box (same rule as TryAddUtilityBox) or occasionally at the curb
            bool hasBox = len >= 30f && (segIndex * 7 + (side > 0 ? 3 : 0)) % 9 == 0;
            if (hasBox)
            {
                float boxAlong = len * (side > 0 ? 0.36f : 0.62f);
                Put("OW_TrashBag", boxAlong + 0.72f, buildingLat + 0.08f, 35f);
                Put("OW_TrashBag", boxAlong + 1.12f, buildingLat - 0.05f, -60f);
            }
            else if (h % 11 == 4)
            {
                float a = len * 0.48f;
                Put("OW_TrashBag", a, curbLat + 0.36f, 20f);
                Put("OW_TrashBag", a + 0.42f, curbLat + 0.40f, 140f);
            }

            // Tea-house set on wide sidewalks: crate as table, chairs either side facing it
            if (allowTeaSet && len >= 24f && h % 13 == 7)
            {
                float a = len * 0.52f;
                float lat = buildingLat - 0.22f;
                Put("OW_PlasticCrate", a, lat, 0f);
                Put("OW_MonoblocChair", a - 0.68f, lat, side > 0 ? 90f : -90f);
                Put("OW_MonoblocChair", a + 0.68f, lat, side > 0 ? -90f : 90f);
            }
            // Greengrocer crate stack against the building line
            else if (h % 10 == 2)
            {
                float a = len * 0.27f;
                Put("OW_PlasticCrate", a, buildingLat + 0.12f, 0f);
                Put("OW_PlasticCrate", a + 0.53f, buildingLat + 0.12f, 0f);
                Vector3 top = segStart + dir * (a + 0.26f) + right * (side * (buildingLat + 0.12f));
                top.y = sidewalkTop + 0.26f;
                if (!_roads.OnRoad(top, .9f)) ch.ClutterSpots.Add(new KeyValuePair<string, Pose>("OW_PlasticCrate",
                    new Pose(top, Quaternion.AngleAxis(8f, Vector3.up) * Quaternion.LookRotation(-inward, Vector3.up))));
            }
        }

        /// <summary>
        /// Appends galvanized Sultanbeyli cobra-head streetlamps / utility poles and optional sagging
        /// overhead power cables directly into the chunk mesh (zero extra GameObjects!).
        /// </summary>
        private static void AddStreetLampRun(
            ChunkBuilderData ch, Vector3 segStart, Vector3 dir, Vector3 right, Quaternion rot,
            float len, float latOffset, float side, float spacing, float poleH, bool withWires)
        {
            if (len < 16f) return;
            float usable = len - 6.0f;
            int count = Mathf.Clamp(Mathf.FloorToInt(usable / spacing) + 1, 1, 12);
            Vector3 inward = -right * side;
            Quaternion armRot = Quaternion.LookRotation(inward, Vector3.up);

            Vector3 prevTopA = Vector3.zero;
            Vector3 prevTopB = Vector3.zero;
            bool hasPrev = false;

            for (int pi = 0; pi < count; pi++)
            {
                float along = (count == 1) ? (len * 0.5f) : (3.0f + usable * pi / (count - 1));
                Vector3 basePos = segStart + dir * along + right * (side * latOffset);

                if (_roads.OnRoad(basePos, .25f)) { hasPrev = false; continue; }

                // Tapered lower concrete collar + slim galvanized pole shaft
                ch.Curb.AddBox(basePos + new Vector3(0f, 0.24f, 0f), new Vector3(0.24f, 0.48f, 0.24f), rot, uvScale: 0.8f);
                ch.GuardrailGalv.AddTube(basePos, basePos + new Vector3(0f, poleH, 0f), 0.085f, 0.048f);

                // Angled cobra-head luminaire arm on every pole for boulevards, or alternating poles for narrow alleys
                bool addLamp = !withWires || (pi % 2 == 0);
                if (addLamp)
                {
                    Vector3 armMid = basePos + new Vector3(0f, poleH - 0.12f, 0f) + inward * 0.68f;
                    Vector3 reach = armRot * Quaternion.Euler(-10f, 0f, 0f) * Vector3.forward * 0.69f;
                    ch.GuardrailGalv.AddTube(armMid - reach, armMid + reach, 0.042f, 0.030f, 6);
                    Vector3 headPos = basePos + new Vector3(0f, poleH - 0.02f, 0f) + inward * 1.32f;
                    ch.GuardrailGalv.AddBox(headPos, new Vector3(0.24f, 0.10f, 0.46f), armRot, uvScale: 1.0f);
                    ch.LampWarm.AddBox(headPos + new Vector3(0f, -0.055f, 0f), new Vector3(0.20f, 0.04f, 0.36f), armRot, uvScale: 1.0f);
                }

                // Dual sagging overhead power cables (authentic Hasan Sezai Sk. / Vişne Sk. / collector look!)
                if (withWires)
                {
                    Vector3 crossArm = basePos + new Vector3(0f, poleH - 0.55f, 0f);
                    ch.GuardrailGalv.AddBox(crossArm, new Vector3(0.72f, 0.06f, 0.06f), rot, uvScale: 1.0f);
                    Vector3 topA = crossArm + right * 0.28f;
                    Vector3 topB = crossArm - right * 0.28f;
                    if (hasPrev)
                    {
                        ch.WireDark.AddWireSpan(prevTopA, topA, thickness: 0.032f, sag: 0.28f);
                        ch.WireDark.AddWireSpan(prevTopB, topB, thickness: 0.032f, sag: 0.32f);
                    }
                    prevTopA = topA;
                    prevTopB = topB;
                    hasPrev = true;
                }
            }
        }

        /// <summary>
        /// Appends a crisp blue-white Istanbul İETT bus stop shelter merged directly into the chunk mesh,
        /// properly aligned to arbitrary street direction vectors (dir, right).
        /// </summary>
        private static void AddIettBusShelter(ChunkBuilderData ch, Vector3 basePos, Vector3 dir, Vector3 right, Quaternion rot)
        {
            Vector3 At(float xRight, float yUp, float zAlong) => basePos + right * xRight + new Vector3(0f, yUp, 0f) + dir * zAlong;

            // Galvanized steel rear frame & side canopy posts
            ch.GuardrailGalv.AddBox(At(0.45f, 1.25f, -1.75f), new Vector3(0.09f, 2.50f, 0.09f), rot);
            ch.GuardrailGalv.AddBox(At(0.45f, 1.25f,  1.75f), new Vector3(0.09f, 2.50f, 0.09f), rot);
            ch.GuardrailGalv.AddBox(At(0.45f, 1.25f,  0.00f), new Vector3(0.09f, 2.50f, 0.09f), rot);

            // Tempered glass rear windbreak panel & advertising side bay
            ch.Glass.AddBox(At(0.46f, 1.22f,  0.00f), new Vector3(0.05f, 2.08f, 3.45f), rot);
            ch.Glass.AddBox(At(-0.08f, 1.22f, -1.76f), new Vector3(1.05f, 2.08f, 0.06f), rot);

            // Cantilevered İETT navy-blue roof fascia + white underside
            ch.IettBlue.AddBox(At(-0.06f, 2.52f, 0.00f), new Vector3(1.48f, 0.18f, 3.85f), rot);
            ch.WhiteTrim.AddBox(At(-0.06f, 2.40f, 0.00f), new Vector3(1.36f, 0.06f, 3.72f), rot);

            // Waiting bench seat inside shelter
            ch.WhiteTrim.AddBox(At(0.16f, 0.48f,  0.25f), new Vector3(0.42f, 0.08f, 2.40f), rot);
            ch.TrimDark.AddBox(At(0.16f, 0.24f, -0.75f), new Vector3(0.32f, 0.48f, 0.08f), rot);
            ch.TrimDark.AddBox(At(0.16f, 0.24f,  1.25f), new Vector3(0.32f, 0.48f, 0.08f), rot);

            // Signature standing İETT "D" bus-stop totem pole just beside the shelter
            ch.GuardrailGalv.AddBox(At(-0.22f, 1.55f, 2.45f), new Vector3(0.08f, 3.10f, 0.08f), rot);
            ch.IettBlue.AddBox(At(-0.22f, 2.75f, 2.45f), new Vector3(0.10f, 0.68f, 0.44f), rot);
            ch.WhiteTrim.AddBox(At(-0.22f, 2.92f, 2.45f), new Vector3(0.12f, 0.18f, 0.36f), rot);
        }

        private void AttachChunkMesh(Transform parent, string partName, MeshAcc acc, Material mat, bool castShadows)
        {
            Mesh mesh = acc.Build($"HamFull_{parent.name}_{partName}");
            if (mesh == null) return;
            _ownedMeshes.Add(mesh);

            GameObject go = new GameObject(partName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            mr.shadowCastingMode = (castShadows && !isAndroid) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = !isAndroid;
        }

        private void BuildRedIstanbulStreetSign(Transform parent, StreetSignDto sg)
        {
            GameObject root = new GameObject($"Sign_{sg.name}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(sg.x, 0f, sg.z), Quaternion.Euler(0f, sg.yaw, 0f));

            string labelText = sg.name.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            int charCount = Mathf.Max(4, labelText.Length);
            float plateW = Mathf.Clamp(charCount * 0.092f + 0.38f, 1.35f, 2.85f);
            float plateH = 0.38f;

            // Slim dark-steel pole (keep solid CapsuleCollider so players/cars never walk or drive through sign posts!)
            GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            pole.transform.localScale = new Vector3(0.08f, 1.50f, 0.08f);
            MeshRenderer pr = pole.GetComponent<MeshRenderer>();
            pr.sharedMaterial = _trimDarkMat;
            pr.shadowCastingMode = ShadowCastingMode.Off;

            // Crisp white İBB border frame behind the red plaque
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "PlaqueFrame";
            frame.transform.SetParent(root.transform, false);
            frame.transform.localPosition = new Vector3(0f, 2.95f, 0f);
            frame.transform.localScale = new Vector3(plateW + 0.07f, plateH + 0.06f, 0.065f);
            Destroy(frame.GetComponent<Collider>());
            MeshRenderer fr = frame.GetComponent<MeshRenderer>();
            fr.sharedMaterial = _whiteTrimMat;
            fr.shadowCastingMode = ShadowCastingMode.Off;

            // Classic opaque red Istanbul street plaque (thick enough to cleanly depth-occlude opposite side text!)
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Plaque";
            board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(0f, 2.95f, 0f);
            board.transform.localScale = new Vector3(plateW, plateH, 0.082f);
            Destroy(board.GetComponent<Collider>());
            MeshRenderer br = board.GetComponent<MeshRenderer>();
            br.sharedMaterial = _signRedMat;
            br.shadowCastingMode = ShadowCastingMode.Off;

            // Double-sided crisp Turkish street name labels (parented to root with uniform scale + Cull Back shader so back text NEVER bleeds through!)
            float maxTextW = plateW - 0.28f;
            float charSize = Mathf.Clamp(maxTextW / (charCount * 2.85f), 0.018f, 0.036f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject txtGo = new GameObject(side > 0 ? "LabelF" : "LabelB");
                txtGo.transform.SetParent(root.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, 2.95f, side * 0.050f);
                txtGo.transform.localRotation = side > 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
                txtGo.transform.localScale = Vector3.one;
                TextMesh tm = txtGo.AddComponent<TextMesh>();
                tm.text = labelText;
                tm.fontSize = 36;
                tm.characterSize = charSize;
                tm.fontStyle = FontStyle.Bold;
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = Color.white;
                ApplySignTextMaterial(tm);
            }
        }

        private void ApplySignTextMaterial(TextMesh tm)
        {
            if (tm == null) return;
            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr == null) return;
            if (_signTextShader == null)
            {
                _signTextShader = Resources.Load<Shader>("StreetSignText");
            }
            if (_signTextShader == null) return;

            Texture fontTex = tm.font != null && tm.font.material != null ? tm.font.material.mainTexture : null;
            if (fontTex == null && mr.sharedMaterial != null) fontTex = mr.sharedMaterial.mainTexture;

            if (_signTextMat == null || (_signTextMat.mainTexture != fontTex && fontTex != null))
            {
                Material mat = new Material(_signTextShader) { name = "MAT_StreetSignText_CullBack" };
                if (fontTex != null) mat.mainTexture = fontTex;
                mat.SetColor("_Color", Color.white);
                _ownedMats.Add(mat);
                if (_signTextMat == null) _signTextMat = mat;
                mr.sharedMaterial = mat;
            }
            else
            {
                mr.sharedMaterial = _signTextMat;
            }
        }

        private System.Collections.IEnumerator ApplyCullBackToAllWorldSignsRoutine()
        {
            yield return new WaitForSeconds(0.9f);
            TextMesh[] allSigns = FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allSigns.Length; i++)
            {
                ApplySignTextMaterial(allSigns[i]);
                // Signs saved in the scene still carry the street's old name; missions and the map call it Ada Bulvarı
                string t = allSigns[i].text;
                if (!string.IsNullOrEmpty(t) && (t.Contains("FATİH BULVARI") || t.Contains("SULTANBEYLİ")))
                    allSigns[i].text = t.Replace("FATİH BULVARI", "ADA BULVARI").Replace("SULTANBEYLİ", "KUZEYYAKA");
            }
            // The other scene signs are small canvases. The one on the clock tower was made for a wide board that is gone: short name only.
            foreach (UnityEngine.UI.Text label in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (label.transform.parent == null || !label.transform.parent.name.StartsWith("SignText_", StringComparison.Ordinal)) continue;
                label.text = label.text.Replace("SULTANBEYLİ · ", "").Replace("SULTANBEYLİ", "KUZEYYAKA").Replace("FATİH BULVARI", "ADA BULVARI");
            }
        }

        // =====================================================================
        // 5 REAL GOOGLE MAPS HAMİDİYE MAHALLESİ LANDMARKS (POIs)
        // =====================================================================
        private void BuildGoogleMapsLandmarks()
        {
            if (_layout == null || _layout.landmarks == null) return;
            Transform lmRoot = new GameObject("Hamidiye_GoogleMaps_Landmarks").transform;
            lmRoot.SetParent(transform, false);

            for (int i = 0; i < _layout.landmarks.Length; i++)
            {
                LandmarkDto lm = _layout.landmarks[i];
                GameObject root = new GameObject($"Landmark_{lm.id}");
                root.transform.SetParent(lmRoot, false);
                root.transform.position = new Vector3(lm.x, 0f, lm.z);

                // Shared courtyard apron (red-grey Kilit Parke for mosque, concrete slab for civic/school/cafe)
                Material yardMat = lm.kind == "mosque" ? _sidewalkKilitRedMat : _sidewalkConcreteMat;
                CreateLmBox(root.transform, "Courtyard", new Vector3(0f, 0.074f, 0f), new Vector3(26f, 0.12f, 22f), yardMat, solid: false);

                if (lm.kind == "mosque")
                {
                    // Photo-matched Hacı Ömer Camii (38 Hasan Sezai Sk. Google Street View!):
                    // Cream stucco hall + signature deep forest-green cornice & corner pilasters +
                    // tiered silver-lead domes + tall slim white minaret with forest-green base collar!
                    CreateLmBox(root.transform, "Hall", new Vector3(0f, 4.1f, 0f), new Vector3(13.2f, 8.2f, 13.2f), _plasterMats[0], solid: true);
                    // Forest-green horizontal cornices & 4 architectural corner pilasters
                    CreateLmBox(root.transform, "GreenCorniceTop", new Vector3(0f, 8.15f, 0f), new Vector3(13.8f, 0.48f, 13.8f), _mosqueGreenMat, solid: false);
                    CreateLmBox(root.transform, "GreenCorniceMid", new Vector3(0f, 4.35f, 0f), new Vector3(13.55f, 0.28f, 13.55f), _mosqueGreenMat, solid: false);
                    CreateLmBox(root.transform, "GreenPlinth", new Vector3(0f, 0.55f, 0f), new Vector3(13.6f, 1.10f, 13.6f), _mosqueGreenMat, solid: false);
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            CreateLmBox(root.transform, $"Pilaster_{sx}_{sz}", new Vector3(sx * 6.55f, 4.1f, sz * 6.55f), new Vector3(0.58f, 8.3f, 0.58f), _mosqueGreenMat, solid: false);
                        }
                    }
                    // Arched glass prayer-hall window bands
                    CreateLmBox(root.transform, "PrayerWinF", new Vector3(0f, 5.9f,  6.66f), new Vector3(8.4f, 1.9f, 0.12f), _glassMat, solid: false);
                    CreateLmBox(root.transform, "PrayerWinB", new Vector3(0f, 5.9f, -6.66f), new Vector3(8.4f, 1.9f, 0.12f), _glassMat, solid: false);
                    CreateLmBox(root.transform, "PrayerWinL", new Vector3(-6.66f, 5.9f, 0f), new Vector3(0.12f, 1.9f, 8.4f), _glassMat, solid: false);
                    CreateLmBox(root.transform, "PrayerWinR", new Vector3( 6.66f, 5.9f, 0f), new Vector3(0.12f, 1.9f, 8.4f), _glassMat, solid: false);

                    // Tiered drum + main lead silver dome + secondary portico silver domes + golden alem!
                    CreateLmCyl(root.transform, "DomeDrum", new Vector3(0f, 9.1f, 0f), new Vector3(9.4f, 0.9f, 9.4f), _whiteTrimMat, solid: false);
                    CreateLmSphere(root.transform, "MainDome", new Vector3(0f, 9.8f, 0f), new Vector3(10.2f, 6.2f, 10.2f), _domeSilverMat);
                    CreateLmSphere(root.transform, "DomeAlem", new Vector3(0f, 13.3f, 0f), new Vector3(0.36f, 0.72f, 0.36f), _goldMat);
                    CreateLmSphere(root.transform, "PorticoDomeL", new Vector3(-3.6f, 8.4f, 6.8f), new Vector3(3.4f, 2.4f, 3.4f), _domeSilverMat);
                    CreateLmSphere(root.transform, "PorticoDomeC", new Vector3( 0.0f, 8.5f, 6.8f), new Vector3(3.8f, 2.7f, 3.8f), _domeSilverMat);
                    CreateLmSphere(root.transform, "PorticoDomeR", new Vector3( 3.6f, 8.4f, 6.8f), new Vector3(3.4f, 2.4f, 3.4f), _domeSilverMat);

                    // Tall slim white minaret with forest-green base collar & şerefe balcony trim!
                    CreateLmBox(root.transform, "MinaretBase", new Vector3(7.6f, 2.1f, 6.3f), new Vector3(2.2f, 4.2f, 2.2f), _mosqueGreenMat, solid: true);
                    CreateLmCyl(root.transform, "Minaret", new Vector3(7.6f, 11.4f, 6.3f), new Vector3(1.12f, 9.6f, 1.12f), _whiteTrimMat, solid: true);
                    CreateLmCyl(root.transform, "MinaretSerefe", new Vector3(7.6f, 16.4f, 6.3f), new Vector3(1.85f, 0.45f, 1.85f), _mosqueGreenMat, solid: false);
                    CreateLmSphere(root.transform, "MinaretCap", new Vector3(7.6f, 21.8f, 6.3f), new Vector3(1.22f, 2.8f, 1.22f), _domeSilverMat);
                    CreateLmSphere(root.transform, "Alem", new Vector3(7.6f, 23.6f, 6.3f), new Vector3(0.30f, 0.60f, 0.30f), _goldMat);
                }
                else if (lm.kind == "school")
                {
                    // Sultanbeyli Mevlana Ortaokulu: 3-story cream-terracotta Turkish public school + flag pole + courtyard!
                    CreateLmBox(root.transform, "SchoolMain", new Vector3(0f, 5.2f, -3.5f), new Vector3(19f, 10.4f, 10f), _plasterMats[0], solid: true);
                    CreateLmBox(root.transform, "SchoolRoof", new Vector3(0f, 10.65f, -3.5f), new Vector3(19.6f, 0.5f, 10.6f), _roofTileMat, solid: false);
                    CreateLmBox(root.transform, "SchoolGlassBand", new Vector3(0f, 5.4f, 1.56f), new Vector3(16.2f, 6.6f, 0.14f), _glassMat, solid: false);
                    CreateLmCyl(root.transform, "FlagPole", new Vector3(-8.5f, 4.5f, 6.5f), new Vector3(0.12f, 4.5f, 0.12f), _whiteTrimMat, solid: false);
                    CreateLmBox(root.transform, "TurkishFlag", new Vector3(-7.4f, 8.2f, 6.5f), new Vector3(2.1f, 1.3f, 0.06f), _signRedMat, solid: false);
                }
                else if (lm.kind == "library" || lm.kind == "civic")
                {
                    // Sultanbeyli Halk Kütüphanesi / Fatih Polis Merkezi Amirliği: Modern travertine & blue-glass civic building
                    Material bodyMat = lm.kind == "library" ? _plasterMats[2] : _plasterMats[3];
                    CreateLmBox(root.transform, "CivicBody", new Vector3(0f, 4.8f, -2.5f), new Vector3(17f, 9.6f, 11f), bodyMat, solid: true);
                    CreateLmBox(root.transform, "GlassAtrium", new Vector3(0f, 4.6f, 3.08f), new Vector3(9.5f, 7.8f, 0.20f), _glassMat, solid: false);
                    CreateLmBox(root.transform, "Canopy", new Vector3(0f, 3.4f, 4.4f), new Vector3(11.0f, 0.24f, 2.8f), _trimDarkMat, solid: false);
                }
                else
                {
                    // Sütçüoğlu Pasta & Cafe: Corner Istanbul patisserie with striped awning & outdoor tea sets!
                    CreateLmBox(root.transform, "CafeBuilding", new Vector3(0f, 4.0f, -2.5f), new Vector3(14f, 8.0f, 9.5f), _plasterMats[1], solid: true);
                    CreateLmBox(root.transform, "CafeGlass", new Vector3(0f, 1.8f, 2.30f), new Vector3(11.2f, 2.9f, 0.12f), _glassMat, solid: false);
                    CreateLmBox(root.transform, "CafeAwning", new Vector3(0f, 3.4f, 3.6f), new Vector3(12.0f, 0.18f, 2.6f), _awningTerracottaMat, solid: false);
                    OurWorldModelLibrary.InstantiateModel("OW_TeaGardenSet", root.transform, new Vector3(-3.6f, 0.12f, 6.2f), Quaternion.identity, Vector3.one, removeColliders: true);
                    OurWorldModelLibrary.InstantiateModel("OW_TeaGardenSet", root.transform, new Vector3( 3.6f, 0.12f, 6.2f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, removeColliders: true);
                }

                // Landmark entrance title banner
                GameObject banner = CreateLmBox(root.transform, "SignBanner", new Vector3(0f, 3.9f, 9.2f), new Vector3(6.2f, 0.85f, 0.18f), _awningNavyMat, solid: false);
                CreateLmCyl(root.transform, "SignPostL", new Vector3(-2.6f, 1.95f, 9.2f), new Vector3(0.14f, 1.95f, 0.14f), _trimDarkMat, solid: true);
                CreateLmCyl(root.transform, "SignPostR", new Vector3( 2.6f, 1.95f, 9.2f), new Vector3(0.14f, 1.95f, 0.14f), _trimDarkMat, solid: true);

                GameObject txtGo = new GameObject("SignText");
                txtGo.transform.SetParent(banner.transform, false);
                txtGo.transform.localPosition = new Vector3(0f, 0f, 0.62f);
                txtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                string title = lm.nameTr.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
                float fit = Mathf.Min(1f, 5.7f / (title.Length * 0.37f)); // a letter is about 0.37 m wide at full size, the board 6.2 m
                txtGo.transform.localScale = new Vector3(0.032f * fit, 0.24f * fit, 1f);
                TextMesh tm = txtGo.AddComponent<TextMesh>();
                tm.text = title;
                tm.fontSize = 32;
                tm.fontStyle = FontStyle.Bold;
                tm.alignment = TextAlignment.Center;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.color = Color.white;

                // Flanking sculpted park benches & botanical shrubs!
                OurWorldModelLibrary.InstantiateModel("OW_ParkBench", root.transform, new Vector3(-7.5f, 0.12f, 7.6f), Quaternion.identity, Vector3.one, removeColliders: true);
                OurWorldModelLibrary.InstantiateModel("OW_FloweringShrub", root.transform, new Vector3(8.5f, 0.12f, 7.6f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.15f, removeColliders: true);
            }
        }

        private static GameObject CreateLmBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!solid) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static void CreateLmCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!solid) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = solid ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static void CreateLmSphere(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }
    }
}
