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

        private static Material _red, _cream, _wood, _metal, _glass, _rug, _brown, _dark;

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
            if (FindSite(origin, used, out Vector3 simitPos)) { used.Add(simitPos); BuildSimitStand(simitPos, origin); }
            if (FindSite(origin, used, out Vector3 buskPos)) { used.Add(buskPos); BuildBuskingSpot(buskPos, origin); }
            Debug.Log($"[StreetHustle] Installed {Stations.Count} street gig stations near spawn.");
        }

        /// <summary>Flat, free ground 7..24 m from the spawn (rings of candidates), not closer than 7 m to an already used site.</summary>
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
            _red = M(new Color(0.78f, 0.12f, 0.10f), 0.55f);
            _cream = M(new Color(0.97f, 0.93f, 0.82f));
            _wood = M(new Color(0.52f, 0.34f, 0.18f));
            _metal = M(new Color(0.72f, 0.74f, 0.78f), 0.75f);
            _glass = M(new Color(0.82f, 0.92f, 0.96f), 0.95f);
            _rug = M(new Color(0.62f, 0.10f, 0.16f));
            _brown = M(new Color(0.70f, 0.44f, 0.18f), 0.2f);
            _dark = M(new Color(0.12f, 0.12f, 0.14f));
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

        private static void Sign(Transform parent, Vector3 localPos, string text, Color color, float size)
        {
            GameObject g = new GameObject("Sign");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            TextMesh tm = g.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                tm.font = f;
                g.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            }
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.color = color;
            g.AddComponent<StreetGigBillboard>();
        }

        private static void AddTrigger(GameObject root, StreetGigKind kind, string tr, string en)
        {
            BoxCollider solid = root.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 0.6f, 0f);
            solid.size = new Vector3(1.6f, 1.2f, 0.9f);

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
            // Classic red Istanbul simit cart: red body, glass display case with simits, two wheels, push handle.
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(1.5f, 0.55f, 0.8f), _red);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.92f, 0f), new Vector3(1.56f, 0.05f, 0.86f), _cream);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 1.17f, 0f), new Vector3(1.36f, 0.46f, 0.66f), _glass);
            Part(t, PrimitiveType.Cube, new Vector3(0f, 1.42f, 0f), new Vector3(1.46f, 0.05f, 0.74f), _red);
            for (int i = 0; i < 6; i++)
            {
                float x = -0.48f + (i % 3) * 0.48f;
                float z = i < 3 ? -0.12f : 0.14f;
                Part(t, PrimitiveType.Cylinder, new Vector3(x, 1.0f + (i < 3 ? 0f : 0.05f), z), new Vector3(0.26f, 0.025f, 0.26f), _brown);
            }
            Part(t, PrimitiveType.Cylinder, new Vector3(-0.55f, 0.24f, 0.42f), new Vector3(0.44f, 0.04f, 0.44f), _dark, new Vector3(90f, 0f, 0f));
            Part(t, PrimitiveType.Cylinder, new Vector3(0.55f, 0.24f, 0.42f), new Vector3(0.44f, 0.04f, 0.44f), _dark, new Vector3(90f, 0f, 0f));
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.85f, -0.62f), new Vector3(0.04f, 0.75f, 0.04f), _metal, new Vector3(0f, 0f, 90f));
            // Çay tray & stool
            Part(t, PrimitiveType.Cylinder, new Vector3(0.95f, 0.45f, 0.1f), new Vector3(0.36f, 0.45f, 0.36f), _wood);
            Part(t, PrimitiveType.Cylinder, new Vector3(0.95f, 0.93f, 0.1f), new Vector3(0.09f, 0.06f, 0.09f), _glass);
            Sign(t, new Vector3(0f, 2.05f, 0f), "SİMİT • ÇAY\n<size=40>Tezgaha geç, para kazan!</size>", new Color(1f, 0.86f, 0.3f), 0.05f);
            AddTrigger(root, StreetGigKind.SimitStand, "Simit tezgahında çalış (₺)", "Work the simit stand (₺)");
        }

        private static void BuildBuskingSpot(Vector3 pos, Vector3 face)
        {
            GameObject root = Root("StreetGig_Busking", pos, face);
            Transform t = root.transform;
            Part(t, PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.3f), new Vector3(1.8f, 0.02f, 1.2f), _rug);
            Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.25f, 0f), new Vector3(0.42f, 0.25f, 0.42f), _wood);           // stool
            Part(t, PrimitiveType.Cylinder, new Vector3(0.55f, 0.07f, 0.75f), new Vector3(0.36f, 0.07f, 0.36f), _dark);     // hat for tips
            Part(t, PrimitiveType.Cylinder, new Vector3(0.55f, 0.12f, 0.75f), new Vector3(0.22f, 0.05f, 0.22f), _dark);
            // Bağlama leaning on the stool: pear body + long neck
            Part(t, PrimitiveType.Sphere, new Vector3(-0.42f, 0.35f, 0.05f), new Vector3(0.28f, 0.36f, 0.16f), _wood, new Vector3(0f, 0f, -18f));
            Part(t, PrimitiveType.Cube, new Vector3(-0.30f, 0.82f, 0.05f), new Vector3(0.04f, 0.72f, 0.03f), _brown, new Vector3(0f, 0f, -18f));
            Part(t, PrimitiveType.Cube, new Vector3(0.8f, 0.55f, -0.2f), new Vector3(0.05f, 1.1f, 0.05f), _wood);
            Sign(t, new Vector3(0f, 1.9f, 0f), "SOKAK MÜZİSYENİ\n<size=40>Bağlama çal, şapka dolsun!</size>", new Color(0.55f, 0.95f, 1f), 0.05f);
            AddTrigger(root, StreetGigKind.Busking, "Bağlama çal (bahşiş topla)", "Busk with the bağlama (tips)");
        }
    }

    /// <summary>World station for a street gig: cooldown between shifts, opens the gig panel and pays out.</summary>
    public sealed class StreetGigStation : MonoBehaviour
    {
        public const float RestockSeconds = 90f;

        public StreetGigKind Kind { get; private set; }
        private float _readyAt;
        private PlayerModeController _player;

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

        private void OnShiftFinished(int earned, float quality)
        {
            _readyAt = Time.time + RestockSeconds;
            bool en = LocalizationService.IsEnglish;
            bool good = earned > 0 && quality >= 0.5f;
            StreetHustleSystem.RegisterGigFinished(Kind, good);
            AnalyticsService.LogEvent("street_gig_finished",
                ("gig", Kind == StreetGigKind.SimitStand ? "simit_stand" : "busking"),
                ("earned", earned), ("quality", Mathf.Round(quality * 100f) / 100f),
                ("hustle_mult", StreetHustleSystem.StreakMultiplier));
            if (earned <= 0)
            {
                _player?.RaiseStatusMessage(en ? "No earnings this time." : "Bu sefer kazanç yok.");
                return;
            }
            SaveManager sm = SaveManager.Instance;
            if (sm != null)
            {
                sm.AddMoney(earned);
                sm.Save();
            }
            GameFeelAudio.PlayCoinChime();
            VisualEffectsManager.SpawnFloatingText(transform.position + Vector3.up * 2.4f, $"+{earned} ₺", new Color(1f, 0.86f, 0.26f), scale: 1.3f, duration: 1.4f);
            float next = StreetHustleSystem.StreakMultiplier;
            string streak = next > 1.01f
                ? (en ? $" Hustle streak x{next:0.00} — switch gigs to grow it!" : $" Hustle serisi x{next:0.00} — farklı işe geç, büyüsün!")
                : (en ? " Tip: alternate gigs to build a hustle streak." : " İpucu: işleri değiştirerek hustle serisi kur.");
            _player?.RaiseStatusMessage((en ? $"Shift done: +{earned} ₺." : $"Vardiya bitti: +{earned} ₺.") + streak);
        }
    }

    /// <summary>Keeps world-space gig signs facing the active camera.</summary>
    public sealed class StreetGigBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 d = transform.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }
}
