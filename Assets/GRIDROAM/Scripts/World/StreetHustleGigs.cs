using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.World
{
    public enum StreetGigKind
    {
        SimitStand = 0,
        Busking = 1
    }

    /// <summary>
    /// "Sokak İşleri": skill-based street gigs placed a short walk from the player's spawn so money-making is
    /// visible from minute one:
    ///  - Simit Tezgahı rush hour: serve customers' exact orders against a patience bar, combo multiplier & tips.
    ///  - Sokak Müzisyeni: Hicaz bağlama rhythm game, the crowd (and the hat) grows with every clean note.
    /// A shared "Hustle Serisi" multiplier rewards switching between different gigs (simit -> busking -> simit ...).
    /// </summary>
    public sealed class StreetHustleSystem : MonoBehaviour
    {
        public static StreetHustleSystem Instance { get; private set; }

        public const float StreakWindowSec = 600f;
        public const float StreakStep = 0.15f;
        public const float StreakMax = 1.6f;

        private static float _streakMult = 1f;
        private static float _lastGigAt = -999f;
        private static int _lastKind = -1;

        public static readonly List<StreetGigStation> Stations = new List<StreetGigStation>();

        private static Material _red, _cream, _metal, _glass, _board;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Stations.Clear();
            _streakMult = 1f;
            _lastGigAt = -999f;
            _lastKind = -1;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<StreetHustleSystem>() != null) return;
            GameObject go = new GameObject("OurWorld_StreetHustleSystem");
            DontDestroyOnLoad(go);
            go.AddComponent<StreetHustleSystem>();
        }

        /// <summary>Current hustle multiplier (decays back to 1 when no gig was finished within the window).</summary>
        public static float StreakMultiplier
        {
            get
            {
                if (Time.time - _lastGigAt > StreakWindowSec) _streakMult = 1f;
                return _streakMult;
            }
        }

        /// <summary>Called when a gig shift ends with a payout. Switching gig type grows the streak; repeating keeps it.</summary>
        public static void RegisterGigFinished(StreetGigKind kind, bool good)
        {
            float cur = StreakMultiplier;
            if (good && _lastKind >= 0 && _lastKind != (int)kind) cur = Mathf.Min(StreakMax, cur + StreakStep);
            if (!good) cur = 1f;
            _streakMult = cur;
            _lastKind = (int)kind;
            _lastGigAt = Time.time;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        private void Start() => StartCoroutine(InstallSoon());

        private void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            Stations.RemoveAll(st => st == null);
            StartCoroutine(InstallSoon());
        }

        private IEnumerator InstallSoon()
        {
            // Let the runtime world builders place streets, buildings & the player first.
            for (int i = 0; i < 4; i++) yield return null;
            PlayerModeController mode = FindAnyObjectByType<PlayerModeController>();
            if (mode == null) yield break;
            Stations.RemoveAll(st => st == null);
            if (Stations.Count > 0) yield break;
            InstallNear(mode.ActiveWorldPosition);
        }

        private static void InstallNear(Vector3 origin)
        {
            EnsureMaterials();
            List<Vector3> used = new List<Vector3>();

            // Prefer curated Selman Sokağı sidewalk spots clearly OFF the asphalt road (|z| >= 5.3m) and far from any lake/water.
            Vector3 preferredSimit = new Vector3(-38.5f, 0.05f, 5.5f); // the gap between No. 52 and 54: room to stand behind the cart
            Vector3 preferredBusk  = new Vector3(-40.5f, 0.05f, -5.8f);

            if (FindRoomySidewalk(preferredSimit, out Vector3 simitPos)
                || TryValidateSidewalkSpot(preferredSimit, out simitPos)
                || FindSite(origin, used, out simitPos))
            {
                used.Add(simitPos);
                Vector3 face = (origin - simitPos).sqrMagnitude < 400f ? origin : simitPos + Vector3.back * 4f;
                BuildSimitStand(simitPos, face);
            }
            if (TryValidateSidewalkSpot(preferredBusk, out Vector3 buskPos) || FindSite(origin, used, out buskPos))
            {
                used.Add(buskPos);
                Vector3 face = (origin - buskPos).sqrMagnitude < 400f ? origin : buskPos + Vector3.forward * 4f;
                BuildBuskingSpot(buskPos, face);
            }
            Debug.Log($"[StreetHustle] Installed {Stations.Count} street gig stations ({string.Join(", ", used)}) on sidewalks (clear of asphalt roads & water).");
        }

        private static bool IsInOrNearWater(Vector3 p, Collider hitCol)
        {
            // Explicit Zümrüt Göleti basin + island + west grass guard (works even before WaterZone initializes)
            if (p.x >= -245f && p.x <= -169f && p.z >= -28f && p.z <= 28f) return true;
            // Çınarlı Open Swimming Pool guard
            if (p.x >= 2f && p.x <= 30f && p.z >= -54f && p.z <= -26f) return true;

            if (hitCol != null)
            {
                string n = hitCol.name.ToLowerInvariant();
                if (n.Contains("water") || n.Contains("lake") || n.Contains("pond") || n.Contains("pool") ||
                    n.Contains("pier") || n.Contains("seabed") || n.Contains("bank") || n.Contains("island") ||
                    n.Contains("fountain") || n.Contains("cove") || n.Contains("strait") || n.Contains("shore"))
                {
                    return true;
                }
            }

            // Sample WaterZone at center + 4m safety ring so neither cart nor crowd NPCs ever touch water
            Vector3 probe = new Vector3(p.x, p.y + 0.25f, p.z);
            if (WaterZone.TrySampleWater(probe, out _, out _)) return true;
            const float pad = 4.0f;
            if (WaterZone.TrySampleWater(probe + new Vector3(pad, 0f, 0f), out _, out _)) return true;
            if (WaterZone.TrySampleWater(probe + new Vector3(-pad, 0f, 0f), out _, out _)) return true;
            if (WaterZone.TrySampleWater(probe + new Vector3(0f, 0f, pad), out _, out _)) return true;
            if (WaterZone.TrySampleWater(probe + new Vector3(0f, 0f, -pad), out _, out _)) return true;
            return false;
        }

        private static bool IsOnAsphaltRoad(Vector3 p, Collider hitCol)
        {
            if (hitCol != null)
            {
                string n = hitCol.name.ToLowerInvariant();
                if (n.Contains("asphalt") || n.Contains("road") || n.Contains("street") ||
                    n.Contains("lane") || n.Contains("driveway") || n.Contains("crossing"))
                {
                    return true;
                }
            }
            // Explicit main road corridors: Selman Sk. (z≈0), Seyyid Kutup Cd. (x≈-85), Mürşit Cd. (z≈44), Petrol Yolu (z≈-64)
            if (Mathf.Abs(p.z) < 4.5f) return true;
            if (Mathf.Abs(p.x + 85f) < 4.8f) return true;
            if (Mathf.Abs(p.z - 44f) < 4.5f) return true;
            if (Mathf.Abs(p.z + 64f) < 4.5f) return true;
            return false;
        }

        private static bool TryValidateSidewalkSpot(Vector3 candidate, out Vector3 site)
        {
            if (Physics.Raycast(candidate + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.94f && Mathf.Abs(hit.point.y - candidate.y) < 0.5f // a roof or awning is no sidewalk
                && !IsOnAsphaltRoad(hit.point, hit.collider)
                && !IsInOrNearWater(hit.point, hit.collider))
            {
                site = hit.point;
                return true;
            }
            site = default;
            return false;
        }

        /// <summary>The seller works behind the cart: slide along the sidewalk until there is room for that, away from walls and lamp posts.</summary>
        private static bool FindRoomySidewalk(Vector3 preferred, out Vector3 site)
        {
            for (int i = 0; i <= 60; i++)
            {
                float dx = (i + 1) / 2 * (i % 2 == 0 ? 1f : -1f);
                Vector3 candidate = preferred + Vector3.right * dx;
                if (!Physics.Raycast(candidate + Vector3.up * 15f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.94f || Mathf.Abs(hit.point.y - candidate.y) >= 0.5f) continue;
                if (IsOnAsphaltRoad(hit.point, hit.collider) || IsInOrNearWater(hit.point, hit.collider)) continue;

                site = hit.point;
                // Keep >= 1.0 m walkable clearance around the entire cart + side table footprint so no narrow trap pocket forms beside poles, bollards, planters or walls.
                Collider[] blockers = Physics.OverlapBox(site + Vector3.up * 0.95f, new Vector3(2.15f, 0.80f, 1.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int b = 0; b < blockers.Length; b++)
                {
                    if (blockers[b] != null && blockers[b] != hit.collider) { blocked = true; break; }
                }
                if (blocked) continue;
                bool nearOther = false;
                foreach (Collider tc in Physics.OverlapSphere(site, 2.4f, ~0, QueryTriggerInteraction.Collide))
                {
                    if (tc.GetComponentInParent<InteractableTrigger>() != null) { nearOther = true; break; }
                }
                if (!nearOther) return true;
            }
            site = default;
            return false;
        }

        /// <summary>Flat, free sidewalk/plaza ground 7..24 m from the spawn (never on asphalt roads or water!).</summary>
        private static bool FindSite(Vector3 origin, List<Vector3> used, out Vector3 site)
        {
            for (float r = 7f; r <= 24f; r += 2.5f)
            {
                int steps = Mathf.Max(10, Mathf.RoundToInt(r * 1.6f));
                for (int i = 0; i < steps; i++)
                {
                    float a = (i / (float)steps) * Mathf.PI * 2f + r * 0.37f;
                    Vector3 c = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (!Physics.Raycast(c + Vector3.up * 25f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < 0.96f || Mathf.Abs(hit.point.y - origin.y) > 0.6f) continue;
                    if (IsOnAsphaltRoad(hit.point, hit.collider) || IsInOrNearWater(hit.point, hit.collider)) continue;
                    // Keep clear of other interaction points (sport arenas, job boards, doors...) so prompts never overlap.
                    bool nearOther = false;
                    foreach (Collider tc in Physics.OverlapSphere(hit.point, 4.5f, ~0, QueryTriggerInteraction.Collide))
                    {
                        if (tc != null && tc.GetComponentInParent<InteractableTrigger>() != null) { nearOther = true; break; }
                    }
                    if (nearOther) continue;
                    bool tooClose = false;
                    foreach (Vector3 u in used) if ((u - hit.point).sqrMagnitude < 49f) { tooClose = true; break; }
                    if (tooClose) continue;
                    Collider[] cols = Physics.OverlapBox(hit.point + Vector3.up * 1.25f, new Vector3(1.6f, 1.1f, 1.6f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    foreach (Collider col in cols) if (col != null && col != hit.collider) { blocked = true; break; }
                    if (blocked) continue;
                    // Reachable on foot: nothing solid between the spawn and the site at chest height.
                    Vector3 from = origin + Vector3.up * 1.2f;
                    Vector3 to = hit.point + Vector3.up * 1.2f;
                    if (Physics.Linecast(from, to, out RaycastHit block, ~0, QueryTriggerInteraction.Ignore) && block.distance < (to - from).magnitude - 1.8f) continue;
                    site = hit.point;
                    return true;
                }
            }
            site = default;
            return false;
        }

        // ------------------------------------------------------------------ builders

        private static void EnsureMaterials()
        {
            if (_red != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material M(Color c, float smooth = 0.3f)
            {
                Material m = new Material(lit);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                return m;
            }
            _board = M(new Color(0.10f, 0.13f, 0.18f), 0.2f);
            _red = M(new Color(0.78f, 0.12f, 0.10f), 0.55f);
            _cream = M(new Color(0.97f, 0.93f, 0.82f));
            _metal = M(new Color(0.72f, 0.74f, 0.78f), 0.75f);
            _glass = M(new Color(0.82f, 0.92f, 0.96f), 0.95f);
        }

        private static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default, bool keepCollider = false)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.Destroy(g.GetComponent<Collider>());
            return g;
        }

        private static GameObject Root(string name, Vector3 pos, Vector3 faceTowards)
        {
            GameObject root = new GameObject(name);
            root.transform.position = pos;
            Vector3 d = faceTowards - pos;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            return root;
        }

        private static void Sign(Transform parent, Vector3 localPos, string textTr, string textEn, Color color, float size)
        {
            GameObject g = new GameObject("Sign");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            TextMesh tm = g.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                tm.font = f;
                // The built-in font material ignores depth, so the letters shone through walls.
                Shader depth = Resources.Load<Shader>("StreetSignText");
                g.GetComponent<MeshRenderer>().sharedMaterial = depth != null ? new Material(depth) { mainTexture = f.material.mainTexture } : f.material;
            }
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.color = color;
            g.AddComponent<StreetGigBillboard>().Configure(tm, textTr, textEn);
            // Bare letters vanished against bright facades: a dark board behind them. The text faces away from +Z.
            Quaternion turned = g.transform.rotation;
            g.transform.rotation = Quaternion.identity;
            Vector3 s = g.GetComponent<MeshRenderer>().bounds.size;
            g.transform.rotation = turned;
            if (s.x > 0.1f) Part(g.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.04f), new Vector3(s.x + 0.3f, s.y + 0.2f, 0.04f), _board).name = "Sign_Billboard_LOD"; // turns to the camera: the collider pass must leave it alone
        }

        private static void AddTrigger(GameObject root, StreetGigKind kind, string tr, string en)
        {
            BoxCollider solid = root.AddComponent<BoxCollider>();
            if (kind == StreetGigKind.SimitStand)
            {
                // Single unified collider across cart + side table so no narrow <0.6 m gap exists between them.
                solid.center = new Vector3(0.22f, 0.6f, 0f);
                solid.size = new Vector3(2.15f, 1.2f, 0.92f);
            }
            else
            {
                solid.center = new Vector3(0f, 0.6f, 0f);
                solid.size = new Vector3(1.6f, 1.2f, 0.9f);
            }

            GameObject trigGo = new GameObject("GigTrigger");
            trigGo.transform.SetParent(root.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, 1f, 0.9f);
            SphereCollider sc = trigGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.4f;
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.StreetGig, "street_gig_" + kind, "ui.btn.talk", 2.6f);
            trig.SetCustomPrompt(tr, en);
            StreetGigStation st = root.AddComponent<StreetGigStation>();
            st.Initialize(kind);
            Stations.Add(st);
        }

        private static void BuildSimitStand(Vector3 pos, Vector3 face)
        {
            GameObject root = Root("StreetGig_SimitStand", pos, face);
            Transform t = root.transform;
            // Prefer real sculpted Blender OW_SimitCart FBX over primitive cubes!
            GameObject fbxCart = OurWorldModelLibrary.InstantiateModel("OW_SimitCart", t, Vector3.zero, Quaternion.identity, Vector3.one * 1.05f, removeColliders: true);
            if (fbxCart == null)
            {
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(1.5f, 0.55f, 0.8f), _red);
                Part(t, PrimitiveType.Cube, new Vector3(0f, 0.92f, 0f), new Vector3(1.56f, 0.05f, 0.86f), _cream);
                Part(t, PrimitiveType.Cube, new Vector3(0f, 1.17f, 0f), new Vector3(1.36f, 0.46f, 0.66f), _glass);
                Part(t, PrimitiveType.Cube, new Vector3(0f, 1.42f, 0f), new Vector3(1.46f, 0.05f, 0.74f), _red);
            }
            // Cool Ayran & Çay side table tucked flush beside the simit cart (no narrow gap between them)
            WorldKit.Place("Street_SimitTable", t, new Vector3(0.95f, 0f, 0f));
            Sign(t, new Vector3(0f, 2.25f, 0f), "SİMİT • AYRAN • ÇAY\n<size=40>Tezgaha geç, müşterilere sat!</size>", "SIMIT • AYRAN • TEA\n<size=40>Run the stand, serve customers!</size>", new Color(1f, 0.86f, 0.3f), 0.05f);
            AddTrigger(root, StreetGigKind.SimitStand, "Simit & Ayran tezgahında çalış (₺)", "Work the Simit & Ayran stand (₺)");

            // Spawn 3 living customer NPCs browsing & queuing at the Simit & Ayran stand!
            SpawnCrowdNpcs(t, isSimit: true);
        }

        private static void SpawnCrowdNpcs(Transform standRoot, bool isSimit)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            bool lowTier = GraphicsProfileManager.Instance != null &&
                           GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            Vector3[] offsets = isSimit
                ? new[] { new Vector3(-1.35f, 0f, 1.45f), new Vector3(0.45f, 0f, 1.85f), new Vector3(1.65f, 0f, 1.20f) }
                : new[] { new Vector3(-1.55f, 0f, 1.75f), new Vector3(1.45f, 0f, 1.65f) };
            int count = lowTier ? Mathf.Min(2, offsets.Length) : offsets.Length;

            Color[] shirts =
            {
                new Color(0.18f, 0.44f, 0.68f),
                new Color(0.74f, 0.24f, 0.26f),
                new Color(0.24f, 0.56f, 0.36f)
            };
            CharacterArchetype[] archs = { CharacterArchetype.CasualMale, CharacterArchetype.CasualFemale, CharacterArchetype.SportyYouth };

            for (int i = 0; i < count; i++)
            {
                ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, standRoot);
                hum.name = isSimit ? $"SimitCustomer_{i + 1}" : $"BuskAudience_{i + 1}";
                hum.transform.localPosition = offsets[i];
                Vector3 toStand = -offsets[i];
                toStand.y = 0f;
                if (toStand.sqrMagnitude > 0.01f) hum.transform.localRotation = Quaternion.LookRotation(toStand.normalized, Vector3.up);
                Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++) Object.Destroy(cols[c]);
                CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.28f;
                cap.height = 1.74f;
                cap.center = new Vector3(0f, 0.87f, 0f);
                WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);
                MixamoNpcSkin.TryAttach(hum, archs[i % archs.Length], shirts[i % shirts.Length], leatherCoat: false, tintStrength: 0.78f);

                var chatter = hum.gameObject.AddComponent<StreetGigCrowdNpc>();
                chatter.Configure(isSimit, i);
            }
        }

        private static void BuildBuskingSpot(Vector3 pos, Vector3 face)
        {
            GameObject root = Root("StreetGig_Busking", pos, face);
            Transform t = root.transform;
            WorldKit.Place("Street_BuskSet", t, new Vector3(0f, 0.13f, 0f));
            Sign(t, new Vector3(0f, 1.9f, 0f), "SOKAK MÜZİSYENİ\n<size=40>Bağlama çal, şapka dolsun!</size>", "STREET MUSICIAN\n<size=40>Play the bağlama, fill the hat!</size>", new Color(0.55f, 0.95f, 1f), 0.05f);
            AddTrigger(root, StreetGigKind.Busking, "Bağlama çal (bahşiş topla)", "Busk with the bağlama (tips)");
            SpawnCrowdNpcs(t, isSimit: false);
        }
    }

    /// <summary>World station for a street gig: cooldown between shifts, opens the gig panel and pays out.</summary>
    public sealed class StreetGigStation : MonoBehaviour
    {
        public const float RestockSeconds = 90f;

        public StreetGigKind Kind { get; private set; }
        public SimitZoneKind ZoneKind { get; private set; } = SimitZoneKind.PermittedSidewalk;
        public bool IsPrimeBuskSpot { get; private set; }
        public int LastPaidTl { get; private set; }
        private float _readyAt;
        private PlayerModeController _player;

        /// <summary>Resets station cooldown (used by automated playtests).</summary>
        public void ResetCooldownForTest() => _readyAt = 0f;

        // Live 3D Simit Stand interactive counter state
        private StreetGigCrowdNpc[] _crowd;
        private int _activeCustomerIdx = -1;
        private Vector3? _cameFrom;
        private Transform _trayRoot;
        private readonly List<GameObject> _trayProps = new List<GameObject>(16);
        private static Material _matSimit;

        public void Initialize(StreetGigKind kind)
        {
            Kind = kind;
            _readyAt = 0f;
        }

        public void Interact(PlayerModeController mode)
        {
            if (mode == null) return;
            bool en = LocalizationService.IsEnglish;
            StreetGigPanel panel = StreetGigPanel.EnsureInstance();
            if (panel.IsOpen)
            {
                mode.RaiseStatusMessage(en ? "Finish (or close) the gig you're on first." : "Önce açık olan işi bitir ya da kapat.");
                return;
            }
            float wait = _readyAt - Time.time;
            if (wait > 0f)
            {
                int s = Mathf.CeilToInt(wait);
                mode.RaiseStatusMessage(Kind == StreetGigKind.SimitStand
                    ? (en ? $"Restocking simits… back in {s}s." : $"Simitler fırından geliyor… {s} sn sonra tekrar.")
                    : (en ? $"Your fingers need a rest… {s}s." : $"Parmakların dinlensin… {s} sn sonra tekrar."));
                return;
            }
            _player = mode;
            mode.FootController?.Humanoid?.PlayWave();
            panel.Begin(Kind, StreetHustleSystem.StreakMultiplier, transform, OnShiftFinished, ProgressionGoals.GigPayScale(Kind));
        }

        public void BeginSimitShift(PlayerModeController mode)
        {
            _player = mode ?? PlayerModeController.Instance;
            _crowd = GetComponentsInChildren<StreetGigCrowdNpc>(true);
            for (int i = 0; i < _crowd.Length; i++)
            {
                if (_crowd[i] != null) _crowd[i].SetShiftMode(true);
            }
            // Place Deniz right behind the simit cart facing the street & approaching customers
            if (_player != null && _player.FootController != null)
            {
                Vector3 behindPos = transform.TransformPoint(new Vector3(0f, 0f, -1.02f));
                behindPos.y = transform.position.y;
                _cameFrom = _player.FootController.transform.position;
                CharacterController cc = _player.FootController.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                _player.FootController.transform.position = behindPos;
                _player.FootController.transform.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
                if (cc != null) cc.enabled = true;
            }
            EnsureTrayRoot();
            ClearTrayProps();
        }

        public void SummonSimitCustomer(string customerName, string orderSpokenLine)
        {
            if (_crowd == null || _crowd.Length == 0) _crowd = GetComponentsInChildren<StreetGigCrowdNpc>(true);
            if (_crowd == null || _crowd.Length == 0) return;

            // Send previous customer walking off down the sidewalk
            if (_activeCustomerIdx >= 0 && _activeCustomerIdx < _crowd.Length && _crowd[_activeCustomerIdx] != null)
            {
                float exitSide = (_activeCustomerIdx % 2 == 0) ? -3.4f : 3.4f;
                _crowd[_activeCustomerIdx].WalkTo(new Vector3(exitSide, 0f, 2.4f), new Vector3(exitSide * 1.4f, 0f, 3.2f));
            }

            _activeCustomerIdx = (_activeCustomerIdx + 1) % _crowd.Length;
            StreetGigCrowdNpc npc = _crowd[_activeCustomerIdx];
            if (npc == null) return;

            // Start from sidewalk approach and walk right up to the front of the cart
            float enterSide = (_activeCustomerIdx % 2 == 0) ? 2.6f : -2.6f;
            npc.TeleportLocal(new Vector3(enterSide, 0f, 3.3f));
            npc.WalkTo(new Vector3(0f, 0f, 1.42f), new Vector3(0f, 0f, -0.4f));

            // 3D speech bubble right over the approaching customer's head!
            NpcSpeechBubbleManager.Say(npc.transform, customerName, orderSpokenLine, 6.5f, NpcBubbleMood.Friendly, 2.08f);
        }

        public void UpdateSimitTray3D(int[] trayCounts)
        {
            if (trayCounts == null) return;
            EnsureTrayRoot();
            ClearTrayProps();
            EnsureTrayMaterials();

            // Deniz reaches to place the item onto the cart counter
            if (_trayRoot != null)
                _player?.FootController?.Humanoid?.PlayDoorReach(_trayRoot, 0.30f);

            int slot = 0;
            for (int kind = 0; kind < 4 && kind < trayCounts.Length; kind++)
            {
                int count = Mathf.Min(trayCounts[kind], 5);
                for (int n = 0; n < count; n++)
                {
                    float x = -0.34f + (slot % 4) * 0.22f;
                    float z = -0.10f + (slot / 4) * 0.18f;
                    string[] food = { "Food_Simit", "Food_Tea", "Food_Ayran", "Food_Cheese" };
                    GameObject prop = WorldKit.Place(food[kind], _trayRoot, new Vector3(x, 0.005f, z));
                    if (prop == null) continue;
                    _trayProps.Add(prop);
                    slot++;
                }
            }
        }

        public void CompleteSimitHandover(bool success, int earnedTl, string customerName, string reactionLine)
        {
            Vector3 handoverWorld = transform.TransformPoint(new Vector3(0f, 1.15f, 0.65f));
            if (_trayRoot != null)
                _player?.FootController?.Humanoid?.PlayDoorReach(_trayRoot, 0.42f);

            if (success)
            {
                GameFeelAudio.SpawnBurst(handoverWorld, new Color(1.0f, 0.86f, 0.26f), count: 14, spread: 0.55f);
                VisualEffectsManager.SpawnFloatingText(handoverWorld + Vector3.up * 0.55f, $"+{earnedTl} ₺", new Color(1.0f, 0.88f, 0.28f), scale: 1.08f, duration: 1.15f);
            }
            else
            {
                GameFeelAudio.SpawnBurst(handoverWorld, new Color(0.92f, 0.30f, 0.26f), count: 8, spread: 0.45f);
            }

            if (_crowd != null && _activeCustomerIdx >= 0 && _activeCustomerIdx < _crowd.Length && _crowd[_activeCustomerIdx] != null)
            {
                StreetGigCrowdNpc npc = _crowd[_activeCustomerIdx];
                NpcSpeechBubbleManager.Say(npc.transform, customerName, reactionLine, 2.6f, success ? NpcBubbleMood.Friendly : NpcBubbleMood.Alert, 2.08f);
                if (success) npc.PlayThankYouWave();
            }
            ClearTrayProps();
        }

        public void EndSimitShift()
        {
            ClearTrayProps();
            if (_crowd != null)
            {
                for (int i = 0; i < _crowd.Length; i++)
                {
                    if (_crowd[i] != null) _crowd[i].SetShiftMode(false);
                }
            }
            _activeCustomerIdx = -1;

            // Step out from behind the cart again, but only if still there (a menu teleport may have ended the shift)
            PlayerFootController foot = _player != null ? _player.FootController : null;
            if (_cameFrom.HasValue && foot != null && (foot.transform.position - transform.position).sqrMagnitude < 9f)
            {
                foot.TeleportTo(_cameFrom.Value, foot.transform.rotation);
            }
            _cameFrom = null;
        }

        private void EnsureTrayRoot()
        {
            if (_trayRoot != null) return;
            GameObject go = new GameObject("SimitServingTray3D");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.04f, 0.24f);
            _trayRoot = go.transform;
        }

        private void ClearTrayProps()
        {
            for (int i = 0; i < _trayProps.Count; i++)
            {
                if (_trayProps[i] != null) Destroy(_trayProps[i]);
            }
            _trayProps.Clear();
        }

        private static void EnsureTrayMaterials()
        {
            if (_matSimit != null) return;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material Make(Color c, float smooth)
            {
                Material m = new Material(sh);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                return m;
            }
            _matSimit = Make(new Color(0.84f, 0.52f, 0.16f), 0.22f);
        }

        private void OnShiftFinished(int earned, float quality)
        {
            if (Kind == StreetGigKind.SimitStand) EndSimitShift();
            _readyAt = Time.time + RestockSeconds;
            bool en = LocalizationService.IsEnglish;
            bool good = earned > 0 && quality >= 0.45f;
            StreetHustleSystem.RegisterGigFinished(Kind, good);

            string careerId = Kind == StreetGigKind.SimitStand ? CareerSystem.Simit : CareerSystem.Busking;
            int streakDays = earned > 0 ? GigsProgression.RegisterDailyActivity() : 0; // opening and closing the stand is not a day's work
            float newRating = GigsProgression.UpdateRating(careerId, quality);

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null && earned > 0)
            {
                if (Kind == StreetGigKind.SimitStand) d.simitShiftsDone++;
                else d.buskingShiftsDone++;
            }

            AnalyticsService.LogEvent("street_gig_finished",
                ("gig", Kind == StreetGigKind.SimitStand ? "simit_stand" : "busking"),
                ("earned", earned), ("quality", Mathf.Round(quality * 100f) / 100f),
                ("hustle_mult", StreetHustleSystem.StreakMultiplier),
                ("rating", newRating));

            if (earned <= 0)
            {
                LastPaidTl = 0;
                _player?.RaiseStatusMessage(en
                    ? $"No earnings this time. Rating ★{newRating:0.0}."
                    : $"Bu sefer kazanç yok. Puan ★{newRating:0.0}.");
                return;
            }

            float ratingMult = GigsProgression.GetRatingPayMultiplier(careerId);
            float dailyMult = GigsProgression.GetDailyStreakMultiplier();
            float contractMult = GigsProgression.GetContractPayMultiplier(GigsProgression.GetUnlockedContractTier(careerId));
            int desiredFinal = Mathf.RoundToInt(earned * ratingMult * dailyMult * contractMult);

            int paid = GigsProgression.PayCappedViaCareer(careerId, desiredFinal, alreadyEarnedThisRun: 0, enforceCompletedFloor: good, countsAsJob: true);
            LastPaidTl = paid;
            GameFeelAudio.PlayCoinChime();
            VisualEffectsManager.SpawnFloatingText(transform.position + Vector3.up * 2.4f, $"+{paid} ₺", new Color(1f, 0.86f, 0.26f), scale: 1.3f, duration: 1.4f);
            float next = StreetHustleSystem.StreakMultiplier;
            string streak = next > 1.01f
                ? (en ? $" Hustle x{next:0.00}" : $" Hustle x{next:0.00}")
                : string.Empty;
            string dayTag = streakDays > 1 ? (en ? $" · {streakDays}d streak" : $" · {streakDays} gün seri") : string.Empty;
            _player?.RaiseStatusMessage(en
                ? $"Shift done: +{paid} ₺ · ★{newRating:0.0}{streak}{dayTag}"
                : $"Vardiya bitti: +{paid} ₺ · ★{newRating:0.0}{streak}{dayTag}");
        }
    }

    /// <summary>Keeps world-space gig signs facing the active camera.</summary>
    public sealed class StreetGigBillboard : MonoBehaviour
    {
        private Camera _cam;
        private float _nextCamLookup;
        private TextMesh _text;
        private string _tr, _en;
        private bool _shownEn;

        public void Configure(TextMesh text, string tr, string en)
        {
            _text = text; _tr = tr; _en = en;
            Show(LocalizationService.IsEnglish);
        }

        private void Show(bool en) { _shownEn = en; _text.text = en ? _en : _tr; }

        private void LateUpdate()
        {
            if (_text != null && _shownEn != LocalizationService.IsEnglish) Show(!_shownEn);
            if (_cam == null && Time.unscaledTime >= _nextCamLookup)
            {
                _cam = Camera.main;
                _nextCamLookup = Time.unscaledTime + 1.0f;
            }
            if (_cam == null) return;
            Vector3 d = transform.position - _cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }

    internal sealed class StreetGigCrowdNpc : MonoBehaviour
    {
        private bool _isSimit;
        private int _index;
        private float _chatTimer;
        private float _cullTimer;
        private Transform _skinChild;
        private ProceduralHumanoid _humanoid;
        private Vector3 _homeLocalPos;
        private Quaternion _homeLocalRot;
        private bool _shiftMode;
        private bool _hasWalkTarget;
        private Vector3 _walkTargetLocal;
        private Vector3 _faceTargetLocal;

        private static readonly string[] SimitLinesTr =
        {
            "Usta bir çıtır simit, bir de soğuk ayran alayım!",
            "Sıcak simit kokusu ta caddeden geliyor!",
            "Ayranlar buz gibi, ellerine sağlık!"
        };
        private static readonly string[] SimitLinesEn =
        {
            "One crispy simit and a cold ayran please!",
            "That fresh sesame simit smells amazing!",
            "Ice cold ayran and warm simit — perfect!"
        };
        private static readonly string[] BuskLinesTr =
        {
            "Harika çalıyorsun, bir türkü daha!",
            "Mahalle şenlendi vallahi, bravo!"
        };
        private static readonly string[] BuskLinesEn =
        {
            "Awesome music, play another tune!",
            "You brought the whole street to life!"
        };

        public void Configure(bool isSimit, int index)
        {
            _isSimit = isSimit;
            _index = index;
            _chatTimer = 6f + index * 5.5f;
            _humanoid = GetComponent<ProceduralHumanoid>();
            // Find the MixamoSkin child (never toggle all Renderer[] which would un-hide the blue procedural body!)
            for (int c = 0; c < transform.childCount; c++)
            {
                Transform ch = transform.GetChild(c);
                if (ch.name.StartsWith("MixamoSkin_", System.StringComparison.Ordinal))
                {
                    _skinChild = ch;
                    break;
                }
            }
            // If spawned over lake water, pull gently onto dry land beside the stand
            if (WaterZone.TrySampleWater(transform.position, out _, out _))
            {
                transform.localPosition = new Vector3(0.4f + index * 0.85f, 0f, -1.25f);
            }
            _homeLocalPos = transform.localPosition;
            _homeLocalRot = transform.localRotation;
        }

        public void SetShiftMode(bool active)
        {
            _shiftMode = active;
            if (!active)
            {
                _hasWalkTarget = true;
                _walkTargetLocal = _homeLocalPos;
                _faceTargetLocal = Vector3.zero;
            }
        }

        public void TeleportLocal(Vector3 localPos)
        {
            transform.localPosition = localPos;
        }

        public void WalkTo(Vector3 targetLocal, Vector3 faceLocal)
        {
            _walkTargetLocal = targetLocal;
            _faceTargetLocal = faceLocal;
            _hasWalkTarget = true;
        }

        public void PlayThankYouWave()
        {
            _humanoid?.PlayWave();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (_hasWalkTarget)
            {
                Vector3 to = _walkTargetLocal - transform.localPosition;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > 0.12f)
                {
                    Vector3 dir = to / dist;
                    float step = Mathf.Min(dist, 2.35f * dt);
                    transform.localPosition += dir * step;
                    Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
                    transform.localRotation = Quaternion.Slerp(transform.localRotation, want, dt * 8f);
                    _humanoid?.SetLocomotion(2.35f, true, 0f);
                    _humanoid?.TickPose(dt);
                }
                else
                {
                    transform.localPosition = _walkTargetLocal;
                    Vector3 face = _faceTargetLocal - transform.localPosition;
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.01f)
                    {
                        transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.LookRotation(face.normalized, Vector3.up), dt * 9f);
                    }
                    _humanoid?.SetLocomotion(0f, true, 0f);
                    _humanoid?.TickPose(dt);
                    if (!_shiftMode && (transform.localPosition - _homeLocalPos).sqrMagnitude < 0.04f)
                    {
                        _hasWalkTarget = false;
                    }
                }
            }

            _cullTimer -= dt;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.7f;
                bool show = _shiftMode || (transform.position - mode.ActiveWorldPosition).sqrMagnitude <= 44f * 44f;
                if (_skinChild != null && _skinChild.gameObject.activeSelf != show)
                {
                    _skinChild.gameObject.SetActive(show);
                }
            }

            if (_shiftMode) return;

            _chatTimer -= dt;
            if (_chatTimer <= 0f)
            {
                _chatTimer = UnityEngine.Random.Range(16f, 25f);
                if ((transform.position - mode.ActiveWorldPosition).sqrMagnitude <= 12f * 12f)
                {
                    bool en = LocalizationService.IsEnglish;
                    string[] pool = _isSimit ? (en ? SimitLinesEn : SimitLinesTr) : (en ? BuskLinesEn : BuskLinesTr);
                    string who = _isSimit ? (en ? "Customer" : "Müşteri") : (en ? "Listener" : "Dinleyici");
                    NpcSpeechBubbleManager.Say(transform, who, pool[(_index + UnityEngine.Random.Range(0, pool.Length)) % pool.Length], 3.2f, NpcBubbleMood.Friendly, 2.05f);
                }
            }
        }
    }
}
