using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    public enum MotorsportDiscipline
    {
        CarGtCircuit = 0,
        MotoGpCircuit = 1
    }

    /// <summary>
    /// Closed Catmull-Rom racing circuit spline with pre-sampled arc-length lookup, tangent, curvature,
    /// track bounds check, and 4 staggered F1/MotoGP starting grid slots.
    /// </summary>
    public sealed class MotorsportTrackSpline
    {
        public readonly MotorsportDiscipline Discipline;
        public readonly Vector3 Center;
        public readonly float TrackWidth;
        public readonly float HalfWidth;
        public readonly Vector3[] Samples;
        public readonly Vector3[] Tangents;
        public readonly Vector3[] Rights;
        public readonly float[] CumulativeDist;
        public readonly float[] Curvature;
        public readonly float TotalLength;

        public MotorsportTrackSpline(MotorsportDiscipline discipline, Vector3 center, Vector3[] controlPoints, int subdivisionsPerSeg, float trackWidth)
        {
            Discipline = discipline;
            Center = center;
            TrackWidth = trackWidth;
            HalfWidth = trackWidth * 0.5f;

            int n = controlPoints.Length;
            int totalSamples = n * subdivisionsPerSeg;
            Samples = new Vector3[totalSamples];
            Tangents = new Vector3[totalSamples];
            Rights = new Vector3[totalSamples];
            CumulativeDist = new float[totalSamples + 1];
            Curvature = new float[totalSamples];

            for (int seg = 0; seg < n; seg++)
            {
                Vector3 p0 = controlPoints[(seg - 1 + n) % n];
                Vector3 p1 = controlPoints[seg];
                Vector3 p2 = controlPoints[(seg + 1) % n];
                Vector3 p3 = controlPoints[(seg + 2) % n];

                for (int s = 0; s < subdivisionsPerSeg; s++)
                {
                    float t = s / (float)subdivisionsPerSeg;
                    Samples[seg * subdivisionsPerSeg + s] = EvalCatmullRom(p0, p1, p2, p3, t);
                }
            }

            float acc = 0f;
            CumulativeDist[0] = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                Vector3 prev = Samples[(i - 1 + totalSamples) % totalSamples];
                Vector3 curr = Samples[i];
                Vector3 next = Samples[(i + 1) % totalSamples];

                Vector3 dir = next - prev;
                dir.y = 0f;
                Tangents[i] = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
                Rights[i] = Vector3.Cross(Vector3.up, Tangents[i]).normalized;

                acc += Vector3.Distance(curr, next);
                CumulativeDist[i + 1] = acc;
            }
            TotalLength = Mathf.Max(1f, acc);

            for (int i = 0; i < totalSamples; i++)
            {
                Vector3 tPrev = Tangents[(i - 3 + totalSamples) % totalSamples];
                Vector3 tNext = Tangents[(i + 3) % totalSamples];
                float angleRad = Mathf.Acos(Mathf.Clamp(Vector3.Dot(tPrev, tNext), -1f, 1f));
                float span = TotalLength * (6f / totalSamples);
                Curvature[i] = angleRad / Mathf.Max(0.5f, span);
            }
        }

        private static Vector3 EvalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        public void EvaluateAtDistance(float distanceAlongLap, out Vector3 pos, out Vector3 forward, out Vector3 right, out float curvature)
        {
            float d = Mathf.Repeat(distanceAlongLap, TotalLength);
            int n = Samples.Length;

            int lo = 0;
            int hi = n;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) >> 1;
                if (CumulativeDist[mid] <= d) lo = mid;
                else hi = mid;
            }

            int next = (lo + 1) % n;
            float segLen = Mathf.Max(0.001f, CumulativeDist[lo + 1] - CumulativeDist[lo]);
            float frac = Mathf.Clamp01((d - CumulativeDist[lo]) / segLen);

            pos = Vector3.Lerp(Samples[lo], Samples[next], frac);
            forward = Vector3.Slerp(Tangents[lo], Tangents[next], frac).normalized;
            right = Vector3.Cross(Vector3.up, forward).normalized;
            curvature = Mathf.Lerp(Curvature[lo], Curvature[next], frac);
        }

        public float ProjectClosestDistance(Vector3 worldPos, out float lateralOffset, out Vector3 trackForward)
        {
            int n = Samples.Length;
            int bestIdx = 0;
            float bestSq = float.MaxValue;

            for (int i = 0; i < n; i++)
            {
                float dx = worldPos.x - Samples[i].x;
                float dz = worldPos.z - Samples[i].z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }

            int next = (bestIdx + 1) % n;
            Vector3 a = Samples[bestIdx];
            Vector3 b = Samples[next];
            Vector3 ab = b - a;
            ab.y = 0f;
            float abSq = ab.sqrMagnitude;
            float t = abSq > 0.0001f
                ? Mathf.Clamp01(((worldPos.x - a.x) * ab.x + (worldPos.z - a.z) * ab.z) / abSq)
                : 0f;

            Vector3 proj = Vector3.Lerp(a, b, t);
            trackForward = Vector3.Slerp(Tangents[bestIdx], Tangents[next], t).normalized;
            Vector3 trackRight = Vector3.Cross(Vector3.up, trackForward).normalized;
            Vector3 delta = worldPos - proj;
            delta.y = 0f;
            lateralOffset = Vector3.Dot(delta, trackRight);

            float segLen = CumulativeDist[bestIdx + 1] - CumulativeDist[bestIdx];
            return Mathf.Repeat(CumulativeDist[bestIdx] + t * segLen, TotalLength);
        }

        /// <summary>
        /// Staggered 2x2 starting grid behind the Start/Finish line (slotIndex 0..2 = AI Bots P1-P3, 3 = Player P4).
        /// </summary>
        public void GetStartingGridSlot(int slotIndex, out Vector3 worldPos, out Quaternion worldRot)
        {
            float backMeters = 6.2f + slotIndex * 4.8f;
            float sideSign = (slotIndex % 2 == 0) ? -1f : 1f;
            float lateral = sideSign * (HalfWidth * 0.36f);

            EvaluateAtDistance(TotalLength - backMeters, out Vector3 p, out Vector3 fwd, out Vector3 right, out _);
            worldPos = p + right * lateral + Vector3.up * 0.14f;
            worldRot = Quaternion.LookRotation(fwd, Vector3.up);
        }
    }

    /// <summary>
    /// Builds TWO dedicated, zero-package-bloat PBR Motorsport Venues on the collision-free Northern Coastal Plateau
    /// (north of Kuzey Çevre Yolu Z=+340, 100% clear of city buildings, streets, and water):
    ///   1. KUZEYYAKA GT ARABA YARIŞ PİSTİ  (Center -210, 0, 418) — 13.6m wide FIA GT closed circuit
    ///   2. KUZEYYAKA MOTOGP MOTOR PİSTİ    (Center  -10, 0, 418) — 10.8m wide technical MotoGP / Supermoto circuit
    /// Uses real PBR albedo + normal textures from Resources/OurWorldTheme/Textures/, raised 3D rumble kerbs,
    /// continuous safety barrier colliders, masonry pit garages with pitched roofs, grandstands with cheering
    /// spectators, 5-light F1/MotoGP starting gantries, and a dedicated drivable MotoGP Race Superbike.
    /// </summary>
    public sealed class KuzeyyakaMotorsportCircuitsBuilder : MonoBehaviour
    {
        public static KuzeyyakaMotorsportCircuitsBuilder Instance { get; private set; }

        public static readonly Vector3 CarCircuitCenter = new Vector3(-210f, 0f, 418f);
        public static readonly Vector3 MotoCircuitCenter = new Vector3(-10f, 0f, 418f);

        public static readonly Vector3 CarPaddockSpawn = new Vector3(-210f, 0.22f, 369.5f);
        public static readonly Vector3 MotoPaddockSpawn = new Vector3(-10f, 0.22f, 369.5f);
        public static readonly Vector3 MotoPaddockBikePark = new Vector3(-15.5f, 0.08f, 365.2f);

        public MotorsportTrackSpline CarSpline { get; private set; }
        public MotorsportTrackSpline MotoSpline { get; private set; }
        public BicycleController TrackRaceMotorcycle { get; private set; }

        private readonly Renderer[] _carStartLightRends = new Renderer[5];
        private readonly Renderer[] _motoStartLightRends = new Renderer[5];
        private readonly List<ProceduralHumanoid> _spectators = new List<ProceduralHumanoid>(24);
        private readonly List<Object> _owned = new List<Object>(96);

        private Shader _litShader;
        private Material _asphaltMat;
        /// <summary>Gets dark and shiny in the rain like the streets.</summary>
        public Material AsphaltMaterial => _asphaltMat;
        /// <summary>World height of the asphalt of both circuits.</summary>
        public const float AsphaltTop = 0.115f;
        private Material _turfMat;
        private Material _sandRunoffMat;
        private Material _plasterMat;
        private Material _stonePlinthMat;
        private Material _roofTileMat;
        private Material _concreteMat;
        private Material _woodDeckMat;
        private Material _fabricAwningMat;
        private Material _kerbRedMat;
        private Material _kerbWhiteMat;
        private Material _kerbTealMat;
        private Material _steelMat;
        private Material _darkIronMat;
        private Material _lampGlowMat;
        private Material _lightOffMat;
        private Material _lightRedOnMat;
        private Material _lightGreenOnMat;

        private InteractableTrigger _carPaddockTrigger;
        private InteractableTrigger _motoPaddockTrigger;
        private SimulationHostNpc _carMarshalNpc;
        private SimulationHostNpc _motoMarshalNpc;
        private bool _subscribed;
        private float _spectatorWaveClock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_KuzeyyakaMotorsportCircuits");
            go.AddComponent<KuzeyyakaMotorsportCircuitsBuilder>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildSplines();
        }

        private void Start()
        {
            InitPbrMaterials();
            BuildCarGtAutodrome();
            BuildMotoGpCircuit();
            MotorsportCircuitRaceManager.EnsureInstance();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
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
            if (_spectators.Count == 0) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null) return;
            Vector3 p = pm.ActiveWorldPosition;
            if (p.z < 310f) return; // Distance-cull spectator updates when player is far south in town

            bool raceLive = MotorsportCircuitRaceManager.Instance != null && MotorsportCircuitRaceManager.Instance.IsRaceActive;
            _spectatorWaveClock += Time.deltaTime;
            if (_spectatorWaveClock < 0.25f) return;
            _spectatorWaveClock = 0f;

            Vector3 lookTarget = p + Vector3.up * 1.1f;
            for (int i = 0; i < _spectators.Count; i++)
            {
                ProceduralHumanoid sp = _spectators[i];
                if (sp == null || !sp.gameObject.activeInHierarchy) continue;
                if ((sp.transform.position - p).sqrMagnitude > 65f * 65f) continue;

                // Keep spectators naturally seated watching the track/player (NO standing/hopping like mannequins!)
                sp.SetLookAtPoint(true, lookTarget);
                if (raceLive && ((Time.frameCount + i * 37) % 180 == 0))
                {
                    sp.PlayWave();
                }
            }
        }

        /// <summary>
        /// Drives the 5 overhead 3D starting lights on the active gantry (litRedCount: 0..5, allGreen: true on GO!).
        /// </summary>
        public void SetStartingGantryLights(MotorsportDiscipline discipline, int litRedCount, bool allGreen)
        {
            Renderer[] arr = discipline == MotorsportDiscipline.CarGtCircuit ? _carStartLightRends : _motoStartLightRends;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] == null) continue;
                if (allGreen)
                {
                    arr[i].sharedMaterial = _lightGreenOnMat;
                }
                else if (i < litRedCount)
                {
                    arr[i].sharedMaterial = _lightRedOnMat;
                }
                else
                {
                    arr[i].sharedMaterial = _lightOffMat;
                }
            }
        }

        private void HandleInteracted(InteractableTrigger trigger)
        {
            if (trigger == null) return;
            if (trigger == _carPaddockTrigger || trigger.InteractableId == "motorsport_gt_car_track")
            {
                OpenRaceMarshalConversation(MotorsportDiscipline.CarGtCircuit, _carMarshalNpc, trigger.transform);
            }
            else if (trigger == _motoPaddockTrigger || trigger.InteractableId == "motorsport_motogp_bike_track")
            {
                OpenRaceMarshalConversation(MotorsportDiscipline.MotoGpCircuit, _motoMarshalNpc, trigger.transform);
            }
        }

        private static void OpenRaceMarshalConversation(MotorsportDiscipline discipline, SimulationHostNpc host, Transform fallbackSpeaker)
        {
            MotorsportCircuitRaceManager mgr = MotorsportCircuitRaceManager.EnsureInstance();
            if (mgr.IsRaceActive) return;

            bool isCar = discipline == MotorsportDiscipline.CarGtCircuit;
            SimulationHostDialoguePanel.OpenConversation(new SimulationHostConversationSpec
            {
                HostNpc = host,
                FallbackSpeaker = fallbackSpeaker,
                NpcName = isCar ? "Kaan Komiser" : "Mert Komiser",
                RoleTr = isCar ? "GT Yarış Direktörü  ·  Kuzeyyaka Otodromu" : "MotoGP Pist Sorumlusu  ·  Kuzeyyaka Motor Pisti",
                RoleEn = isCar ? "GT Race Director  ·  Kuzeyyaka Autodrome" : "MotoGP Marshal  ·  Kuzeyyaka Moto Circuit",
                BadgeTr = isCar ? "3 Klasman · 3 Bot Rakip" : "1000cc · 37° Yatış",
                BadgeEn = isCar ? "3 Leagues · 3 AI Rivals" : "1000cc · 37° Lean",
                AccentColor = isCar ? new Color(0.96f, 0.34f, 0.26f, 1f) : new Color(0.16f, 0.82f, 0.78f, 1f),
                IsCurrentlyActive = false,

                GreetingTr = isCar
                    ? "Padoka hoş geldin Deniz! Pistte 3 GT pilotu start çizgisinde rakip bekliyor. Direksiyonuna güveniyorsan yarış kaydını açayım mı?"
                    : "Padoka hoş geldin Deniz! 1000cc yarış motorları ısındı, 3 rakip sürücü pistte hazır. Tulumu giyip piste çıkmak ister misin?",
                GreetingEn = isCar
                    ? "Welcome to the paddock, Deniz! Three GT drivers are waiting on the grid for a challenger. Ready to register for a race?"
                    : "Welcome to the MotoGP paddock, Deniz! The 1000cc superbikes are warmed up and 3 rivals are ready. Want to hit the circuit?",
                WantStartChoiceTr = isCar
                    ? "1. Komiserim, araba yarışına katılmak istiyorum"
                    : "1. Komiserim, motor yarışına katılmak istiyorum",
                WantStartChoiceEn = isCar
                    ? "1. Marshal, I'd like to enter a GT car race"
                    : "1. Marshal, I'd like to enter a superbike race",
                PlayerWantStartLineTr = isCar
                    ? "Merhaba Kaan Komiser, piste çıkıp yarışa katılmak istiyorum. Kurallar nasıl?"
                    : "Merhaba Mert Komiser, motor yarışına girmek istiyorum. Nelere dikkat edeyim?",
                PlayerWantStartLineEn = isCar
                    ? "Hi Marshal Kaan, I want to race on the circuit. What's the race briefing?"
                    : "Hi Marshal Mert, I want to enter the bike race. Give me the quick briefing!",
                BriefingTr = isCar
                    ? "Amatör, Pro veya Şampiyonluk klasmanını seçtiğinde aracınla P4 start cebine yerleşirsin. Baş üstündeki 5 kırmızı ışık sönüp yeşile döndüğü an gaza bas! 3 tur boyunca viraj öncesi fren yap, öndeki aracın rüzgâr tünelinden (slipstream) yararlan ve düzlükte Nitro kullan!"
                    : "Klasmanını seçtiğinde 1000cc pist motoruyla start çizgisine geçersin. 5 kırmızı ışık yeşile döndüğü an kalkışını yap! Keskin virajlara yatmadan önce hızını ayarla, çakıl havuzuna taşmamaya dikkat et ve düzlüklerde Aero-Tuck / Nitro ile rakiplerini geç!",
                BriefingEn = isCar
                    ? "Pick Amateur, Pro or Championship league to line up on Grid Slot P4. Launch the instant the 5 red gantry lights turn green! Brake before hairpins, draft in rivals' slipstream, stay out of gravel traps, and burn Nitro on the straights!"
                    : "Choose your league tier to mount the 1000cc track superbike on P4. Launch on the green lights, set your entry speed before leaning 37° into apexes, avoid the gravel runoff, and hit Nitro down the main straight!",
                ConfirmStartChoiceTr = "1. Hazırım komiserim, klasman seçimini aç! ▶",
                ConfirmStartChoiceEn = "1. I'm ready Marshal, open league selection! ▶",
                StartSendOffTr = isCar ? "5 kırmızı ışığa dikkat Deniz, erken gaza basma! Başarılar!" : "Viraj apekslerini temiz al Deniz, iyi yarışlar!",
                StartSendOffEn = "Watch the 5 red lights for a clean launch, Deniz — good luck!",
                TipReplyTr = "Kırmızı ışıklar sönmeden tam gaza basarsan hatalı çıkış (patinaj) cezası yersin; tam yeşilde basarsan kusursuz kalkış ivmesi kazanırsın!",
                TipReplyEn = "Holding throttle before green triggers a false-start bog — hit gas right on green for a Perfect Launch boost!",
                OnStartConfirmed = () => mgr.OpenTrackMenu(discipline)
            });
        }

        // =====================================================================
        // SPLINE DEFINITIONS (100% inside dry Northern Motorsport Plateau!)
        // =====================================================================
        private void BuildSplines()
        {
            // 1. GT Car Circuit around (-210, 0, 418): X in [-284, -136], Z in [376, 464]
            Vector3[] carPts =
            {
                new Vector3(-218f, 0.05f, 378f), // Start/Finish Straight (Eastbound ->)
                new Vector3(-174f, 0.05f, 378f),
                new Vector3(-142f, 0.05f, 386f), // Turn 1 Fast Sweeper
                new Vector3(-136f, 0.05f, 414f),
                new Vector3(-146f, 0.05f, 448f), // Turn 2 North-East Hairpin Entry
                new Vector3(-174f, 0.05f, 462f),
                new Vector3(-202f, 0.05f, 444f), // Technical S-Chicane Infield Dip
                new Vector3(-228f, 0.05f, 462f), // North-West Coastal Carousel
                new Vector3(-264f, 0.05f, 458f),
                new Vector3(-282f, 0.05f, 434f), // West Heavy-Braking Hairpin
                new Vector3(-278f, 0.05f, 396f),
                new Vector3(-254f, 0.05f, 379f)  // Final Corner onto Main Straight
            };
            CarSpline = new MotorsportTrackSpline(MotorsportDiscipline.CarGtCircuit, CarCircuitCenter, carPts, 14, trackWidth: 13.6f);

            // 2. MotoGP Technical Apex Circuit around (-10, 0, 418): X in [-78, +58], Z in [377, 463]
            Vector3[] motoPts =
            {
                new Vector3(-18f, 0.05f, 378f),  // MotoGP Launch Straight (Eastbound ->)
                new Vector3( 22f, 0.05f, 378f),
                new Vector3( 52f, 0.05f, 388f),  // Turn 1 Knee-Down Right Apex
                new Vector3( 58f, 0.05f, 418f),
                new Vector3( 46f, 0.05f, 452f),  // Turn 2 Coastal Sweeper
                new Vector3( 18f, 0.05f, 461f),
                new Vector3( -4f, 0.05f, 438f),  // Corkscrew Left-Right MotoGP Esses!
                new Vector3(-26f, 0.05f, 460f),
                new Vector3(-58f, 0.05f, 456f),  // Supermoto West Hairpin
                new Vector3(-76f, 0.05f, 428f),
                new Vector3(-70f, 0.05f, 394f),
                new Vector3(-46f, 0.05f, 379f)   // Final Apex onto Finish Straight
            };
            MotoSpline = new MotorsportTrackSpline(MotorsportDiscipline.MotoGpCircuit, MotoCircuitCenter, motoPts, 14, trackWidth: 10.8f);
        }

        // =====================================================================
        // PBR MATERIALS (0 extra bytes — reuses Resources/OurWorldTheme/Textures/)
        // =====================================================================
        private void InitPbrMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _asphaltMat = MakePbrMat("MAT_TrackAsphalt", new Color(0.21f, 0.22f, 0.25f), 0.24f,
                "hamidiye_asphalt_albedo", Vector2.one, "hamidiye_asphalt_normal", 0.65f);
            _turfMat = MakePbrMat("MAT_TrackTurf", new Color(0.32f, 0.56f, 0.30f), 0.12f,
                "ph_grass_albedo", new Vector2(28f, 20f), "ph_grass_normal", 0.45f);
            _sandRunoffMat = MakePbrMat("MAT_TrackGravelTrap", new Color(0.84f, 0.78f, 0.64f), 0.10f,
                "ph_sand_albedo", new Vector2(34f, 24f), "ph_sand_normal", 0.50f);
            _plasterMat = MakePbrMat("MAT_PitFacadePlaster", new Color(0.90f, 0.88f, 0.83f), 0.18f,
                "facade_plaster_weathered_albedo", new Vector2(4f, 2f), "ph_plaster_normal", 0.50f);
            _stonePlinthMat = MakePbrMat("MAT_PitStonePlinth", new Color(0.62f, 0.60f, 0.57f), 0.22f,
                "gr_ashlar_albedo", new Vector2(6f, 2f), "gr_ashlar_normal", 0.60f);
            _roofTileMat = MakePbrMat("MAT_PitPitchedRoof", new Color(0.76f, 0.34f, 0.24f), 0.24f,
                "ph_rooftiles_albedo", new Vector2(6f, 3f), "ph_rooftiles_normal", 0.60f);
            _concreteMat = MakePbrMat("MAT_TrackConcrete", new Color(0.74f, 0.75f, 0.77f), 0.22f,
                "hamidiye_concrete_slab_albedo", new Vector2(5f, 3f), "ph_plaster_normal", 0.42f);
            _woodDeckMat = MakePbrMat("MAT_GrandstandTimber", new Color(0.68f, 0.49f, 0.32f), 0.26f,
                "ph_woodplanks_albedo", new Vector2(6f, 3f), "ph_woodplanks_normal", 0.55f);
            _fabricAwningMat = MakePbrMat("MAT_PaddockAwning", new Color(0.14f, 0.58f, 0.62f), 0.16f,
                "fabric_linen_albedo", new Vector2(4f, 2f), null, 0f);

            _kerbRedMat = MakePbrMat("MAT_FiaKerbRed", new Color(0.86f, 0.14f, 0.16f), 0.32f,
                "hamidiye_concrete_slab_albedo", Vector2.one, "ph_plaster_normal", 0.35f);
            _kerbWhiteMat = MakePbrMat("MAT_FiaKerbWhite", new Color(0.95f, 0.95f, 0.94f), 0.32f,
                "hamidiye_concrete_slab_albedo", Vector2.one, "ph_plaster_normal", 0.35f);
            _kerbTealMat = MakePbrMat("MAT_MotoKerbTeal", new Color(0.12f, 0.76f, 0.74f), 0.34f,
                "hamidiye_concrete_slab_albedo", Vector2.one, "ph_plaster_normal", 0.35f);

            _steelMat = MakeSolidAccentMat("MAT_ArmcoSteel", new Color(0.50f, 0.53f, 0.57f), 0.30f, metallic: 0.36f);
            _darkIronMat = MakeSolidAccentMat("MAT_GantryIron", new Color(0.13f, 0.15f, 0.19f), 0.48f, metallic: 0.55f);
            _lampGlowMat = MakeSolidAccentMat("MAT_TrackFloodLamp", new Color(1.0f, 0.96f, 0.86f), 0.9f, 0f, new Color(1.5f, 1.42f, 1.2f));
            _lightOffMat = MakeSolidAccentMat("MAT_StartLightOff", new Color(0.14f, 0.08f, 0.08f), 0.4f);
            _lightRedOnMat = MakeSolidAccentMat("MAT_StartLightRed", new Color(1.0f, 0.12f, 0.12f), 0.9f, 0f, new Color(2.4f, 0.16f, 0.14f));
            _lightGreenOnMat = MakeSolidAccentMat("MAT_StartLightGreen", new Color(0.14f, 0.98f, 0.34f), 0.9f, 0f, new Color(0.20f, 2.3f, 0.52f));
        }

        private Material MakePbrMat(string name, Color tint, float smoothness, string albedoRes, Vector2 scale, string normalRes, float bumpScale)
        {
            Material m = new Material(_litShader) { name = name, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            m.color = tint;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(albedoRes))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoRes);
                if (alb != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", scale); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", scale); }
                }
            }

            if (!string.IsNullOrEmpty(normalRes))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalRes);
                if (nrm != null && m.HasProperty("_BumpMap"))
                {
                    m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_BumpMap", nrm);
                    m.SetTextureScale("_BumpMap", scale);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                }
            }

            _owned.Add(m);
            return WorldSurface.Adapt(m);
        }

        private Material MakeSolidAccentMat(string name, Color col, float smoothness, float metallic = 0f, Color? emission = null)
        {
            Material m = new Material(_litShader) { name = name, enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            _owned.Add(m);
            return m;
        }

        // =====================================================================
        // 1. KUZEYYAKA GT ARABA YARIŞ PİSTİ (-210, 0, 418)
        // =====================================================================
        private void BuildCarGtAutodrome()
        {
            GameObject root = new GameObject("Venue_KuzeyyakaGtCarAutodrome");
            root.transform.SetParent(transform, false);

            // Landscaped gravel runoff & infield turf foundation + access boulevard (clean Z-buffer spacing -> zero shimmer!)
            BuildTexturedGroundPad(root.transform, "GT_GravelApron", new Vector3(-210f, 0.045f, 419f), new Vector2(174f, 108f), _sandRunoffMat, withCollider: true);
            BuildTexturedGroundPad(root.transform, "GT_InfieldTurf", new Vector3(-210f, 0.080f, 419f), new Vector2(118f, 54f), _turfMat, withCollider: false);
            BuildAccessBoulevard(root.transform, "GT_AccessBoulevard", -210f, 340f, 372f, 14f);

            // Continuous closed PBR Asphalt Ribbon + zero-overlap FIA Rumble Kerbs + continuous Armco Safety Barriers
            BuildClosedRibbonMesh(root.transform, "GT_TrackAsphalt", CarSpline, -CarSpline.HalfWidth, CarSpline.HalfWidth, AsphaltTop, _asphaltMat, uvWorldScale: 0.14f, addMeshCollider: true);
            BuildRumbleKerbsAndGuardrails(root.transform, CarSpline, useMotoTeal: false, paddockGapMinX: -224f, paddockGapMaxX: -196f, paddockSideZ: 378f);

            // Start/Finish Gantry + 5 Live 3D Red/Green F1 Lights
            BuildStartFinishGantry(root.transform, CarSpline, _carStartLightRends, isMoto: false);

            // Realistic Masonry Pit Garages (Stone plinth, stringcourse, pitched tile roof, 3 open bays + parked GT cars)
            Vector3 pitOrigin = new Vector3(-206f, 0f, 358.5f);
            BuildPbrPitGarageBuilding(root.transform, "GT_PitGarageComplex", pitOrigin, bays: 3, facingNorth: true);
            Color[] displayPaints =
            {
                new Color(0.88f, 0.14f, 0.18f),
                new Color(0.12f, 0.56f, 0.92f),
                new Color(0.96f, 0.72f, 0.12f)
            };
            for (int b = 0; b < 3; b++)
            {
                SpawnDisplayGtRaceCar(root.transform, $"GT_PitShowCar_{b}", pitOrigin + new Vector3(-11f + b * 11f, 0.08f, 4.2f), Quaternion.Euler(0f, 15f - b * 15f, 0f), displayPaints[b]);
            }

            // Covered Timber & Concrete Grandstand along South Main Straight + Animated Spectators
            BuildCoveredGrandstand(root.transform, "GT_MainGrandstand", new Vector3(-164f, 0f, 360.5f), Quaternion.identity, seatsPerRow: 5);

            // 4 Tall Stadium Floodlight Towers
            BuildFloodlightTower(root.transform, new Vector3(-286f, 0f, 372f), 45f);
            BuildFloodlightTower(root.transform, new Vector3(-132f, 0f, 372f), -45f);
            BuildFloodlightTower(root.transform, new Vector3(-286f, 0f, 468f), 135f);
            BuildFloodlightTower(root.transform, new Vector3(-132f, 0f, 468f), -135f);

            // Interactive Race Marshal Kiosk Trigger at Paddock Entrance
            _carPaddockTrigger = BuildPaddockKiosk(
                root.transform,
                "GT_RaceRegistrationKiosk",
                new Vector3(-210f, 0f, 366.5f),
                "motorsport_gt_car_track",
                "💬 Kaan Komiser ile konuş · Araba Yarış Pisti",
                "💬 Talk to Marshal Kaan · Car Racing Circuit",
                isMoto: false,
                out _carMarshalNpc);
        }

        // =====================================================================
        // 2. KUZEYYAKA MOTOGP MOTOR YARIŞ PİSTİ (-10, 0, 418)
        // =====================================================================
        private void BuildMotoGpCircuit()
        {
            GameObject root = new GameObject("Venue_KuzeyyakaMotoGpCircuit");
            root.transform.SetParent(transform, false);

            BuildTexturedGroundPad(root.transform, "Moto_GravelApron", new Vector3(-10f, 0.045f, 419f), new Vector2(156f, 104f), _sandRunoffMat, withCollider: true);
            BuildTexturedGroundPad(root.transform, "Moto_InfieldTurf", new Vector3(-10f, 0.080f, 419f), new Vector2(102f, 48f), _turfMat, withCollider: false);
            BuildAccessBoulevard(root.transform, "Moto_AccessBoulevard", -10f, 340f, 372f, 14f);

            BuildClosedRibbonMesh(root.transform, "Moto_TrackAsphalt", MotoSpline, -MotoSpline.HalfWidth, MotoSpline.HalfWidth, AsphaltTop, _asphaltMat, uvWorldScale: 0.16f, addMeshCollider: true);
            BuildRumbleKerbsAndGuardrails(root.transform, MotoSpline, useMotoTeal: true, paddockGapMinX: -22f, paddockGapMaxX: 2f, paddockSideZ: 378f);

            BuildStartFinishGantry(root.transform, MotoSpline, _motoStartLightRends, isMoto: true);

            // PBR MotoGP Team Paddock Building + Linen Canopy Awnings
            Vector3 pitOrigin = new Vector3(-10f, 0f, 358.5f);
            BuildPbrPitGarageBuilding(root.transform, "Moto_PaddockComplex", pitOrigin, bays: 3, facingNorth: true);

            // Dedicated Drivable Track Superbike + 2 Display MotoGP Bikes on Paddock Stands!
            TrackRaceMotorcycle = BuildDrivableRaceSuperbike(
                root.transform,
                "Kuzeyyaka_MotoGP_PlayerSuperbike",
                "motogp_track_superbike",
                new Vector3(-15.5f, 0.08f, 365.2f),
                18f,
                new Color(0.92f, 0.14f, 0.20f));

            SpawnDisplayMotoGpBike(root.transform, "Moto_Display_1", pitOrigin + new Vector3(0f, 0.08f, 4.4f), Quaternion.Euler(0f, -12f, 0f), new Color(0.12f, 0.80f, 0.76f));
            SpawnDisplayMotoGpBike(root.transform, "Moto_Display_2", pitOrigin + new Vector3(10.5f, 0.08f, 4.4f), Quaternion.Euler(0f, -24f, 0f), new Color(0.96f, 0.68f, 0.12f));

            BuildCoveredGrandstand(root.transform, "Moto_MainGrandstand", new Vector3(28f, 0f, 360.5f), Quaternion.identity, seatsPerRow: 5);

            BuildFloodlightTower(root.transform, new Vector3(-80f, 0f, 372f), 45f);
            BuildFloodlightTower(root.transform, new Vector3( 62f, 0f, 372f), -45f);
            BuildFloodlightTower(root.transform, new Vector3(-80f, 0f, 466f), 135f);
            BuildFloodlightTower(root.transform, new Vector3( 62f, 0f, 466f), -135f);

            _motoPaddockTrigger = BuildPaddockKiosk(
                root.transform,
                "Moto_RaceRegistrationKiosk",
                new Vector3(-10f, 0f, 366.5f),
                "motorsport_motogp_bike_track",
                "💬 Mert Komiser ile konuş · Motor Yarış Pisti",
                "💬 Talk to Marshal Mert · Motorcycle Circuit",
                isMoto: true,
                out _motoMarshalNpc);
        }

        // =====================================================================
        // PROCEDURAL PBR TRACK RIBBONS, KERBS, BARRIERS & REALISTIC BUILDINGS
        // =====================================================================
        private void BuildTexturedGroundPad(Transform parent, string name, Vector3 center, Vector2 sizeXZ, Material mat, bool withCollider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;

            float hx = sizeXZ.x * 0.5f;
            float hz = sizeXZ.y * 0.5f;
            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _owned.Add(mesh);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            if (withCollider)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, -0.20f, 0f);
                bc.size = new Vector3(sizeXZ.x, 0.40f, sizeXZ.y);
            }
        }

        private void BuildAccessBoulevard(Transform parent, string name, float xCenter, float zStart, float zEnd, float width)
        {
            float len = Mathf.Abs(zEnd - zStart);
            Vector3 mid = new Vector3(xCenter, 0.092f, (zStart + zEnd) * 0.5f);
            BuildTexturedGroundPad(parent, name, mid, new Vector2(width, len), _asphaltMat, withCollider: true);
            // Stone sidewalks flanking the motorsport entrance boulevard
            BuildBoxPart(parent, name + "_CurbL", mid + new Vector3(-(width * 0.5f + 1.1f), 0.06f, 0f), new Vector3(2.2f, 0.14f, len), _stonePlinthMat, withCollider: true);
            BuildBoxPart(parent, name + "_CurbR", mid + new Vector3( (width * 0.5f + 1.1f), 0.06f, 0f), new Vector3(2.2f, 0.14f, len), _stonePlinthMat, withCollider: true);
        }

        private void BuildClosedRibbonMesh(
            Transform parent,
            string name,
            MotorsportTrackSpline spline,
            float offsetInner,
            float offsetOuter,
            float yHeight,
            Material mat,
            float uvWorldScale,
            bool addMeshCollider)
        {
            int n = spline.Samples.Length;
            Vector3[] verts = new Vector3[(n + 1) * 2];
            Vector2[] uvs = new Vector2[(n + 1) * 2];
            int[] tris = new int[n * 6];
            float width = Mathf.Abs(offsetOuter - offsetInner);

            for (int i = 0; i <= n; i++)
            {
                int sIdx = i % n;
                Vector3 c = spline.Samples[sIdx];
                Vector3 r = spline.Rights[sIdx];
                float dist = (i == n) ? spline.TotalLength : spline.CumulativeDist[sIdx];

                verts[i * 2] = new Vector3(c.x, yHeight, c.z) + r * offsetInner;
                verts[i * 2 + 1] = new Vector3(c.x, yHeight, c.z) + r * offsetOuter;

                uvs[i * 2] = new Vector2(0f, dist * uvWorldScale);
                uvs[i * 2 + 1] = new Vector2(width * uvWorldScale, dist * uvWorldScale);

                if (i < n)
                {
                    int v0 = i * 2;
                    int v1 = v0 + 1;
                    int v2 = v0 + 2;
                    int v3 = v0 + 3;
                    int t = i * 6;
                    tris[t] = v0;
                    tris[t + 1] = v2;
                    tris[t + 2] = v1;
                    tris[t + 3] = v1;
                    tris[t + 4] = v2;
                    tris[t + 5] = v3;
                }
            }

            Mesh mesh = new Mesh { name = name + "_Ribbon" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _owned.Add(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            if (addMeshCollider)
            {
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
        }

        private sealed class RibbonMeshBuilder
        {
            public readonly List<Vector3> Verts = new List<Vector3>(512);
            public readonly List<Vector3> Norms = new List<Vector3>(512);
            public readonly List<Vector2> Uvs = new List<Vector2>(512);
            public readonly List<int> Tris = new List<int>(768);

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, float u0, float u1, float v0, float v1)
            {
                int idx = Verts.Count;
                Verts.Add(a); Verts.Add(b); Verts.Add(c); Verts.Add(d);
                Norms.Add(n); Norms.Add(n); Norms.Add(n); Norms.Add(n);
                Uvs.Add(new Vector2(u0, v0));
                Uvs.Add(new Vector2(u1, v0));
                Uvs.Add(new Vector2(u1, v1));
                Uvs.Add(new Vector2(u0, v1));
                Tris.Add(idx + 0); Tris.Add(idx + 2); Tris.Add(idx + 1);
                Tris.Add(idx + 0); Tris.Add(idx + 3); Tris.Add(idx + 2);
            }
        }

        private void EmitRibbonMesh(Transform parent, string name, RibbonMeshBuilder rb, Material mat)
        {
            if (rb.Verts.Count == 0) return;
            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(rb.Verts);
            mesh.SetNormals(rb.Norms);
            mesh.SetUVs(0, rb.Uvs);
            mesh.SetTriangles(rb.Tris, 0);
            mesh.RecalculateBounds();
            _owned.Add(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void AddSlopedKerbQuad(
            RibbonMeshBuilder rb,
            Vector3 pA, Vector3 rA,
            Vector3 pB, Vector3 rB,
            float innerOff, float outerOff,
            float innerY, float outerY, float skirtY,
            float v0, float v1)
        {
            Vector3 aIn  = new Vector3(pA.x + rA.x * innerOff, innerY, pA.z + rA.z * innerOff);
            Vector3 aOut = new Vector3(pA.x + rA.x * outerOff, outerY, pA.z + rA.z * outerOff);
            Vector3 bOut = new Vector3(pB.x + rB.x * outerOff, outerY, pB.z + rB.z * outerOff);
            Vector3 bIn  = new Vector3(pB.x + rB.x * innerOff, innerY, pB.z + rB.z * innerOff);

            // Ensure upward-facing winding regardless of inner vs outer side sign
            Vector3 cross = Vector3.Cross(bIn - aIn, aOut - aIn);
            if (cross.y >= 0f)
                rb.AddQuad(aIn, aOut, bOut, bIn, Vector3.up, 0f, 1f, v0, v1);
            else
                rb.AddQuad(aOut, aIn, bIn, bOut, Vector3.up, 0f, 1f, v0, v1);

            // Outer vertical lip down to gravel so kerbs look 3D with zero gap and zero overlapping faces
            Vector3 aBot = new Vector3(aOut.x, skirtY, aOut.z);
            Vector3 bBot = new Vector3(bOut.x, skirtY, bOut.z);
            Vector3 outN = ((rA + rB) * 0.5f * Mathf.Sign(outerOff - innerOff)).normalized;
            if (outerOff > innerOff)
                rb.AddQuad(aOut, aBot, bBot, bOut, outN, 0f, 0.25f, v0, v1);
            else
                rb.AddQuad(bOut, bBot, aBot, aOut, outN, 0f, 0.25f, v0, v1);
        }

        private static void AddContinuousBarrierSegment(
            RibbonMeshBuilder rb,
            Vector3 pA, Vector3 rA,
            Vector3 pB, Vector3 rB,
            float centerOff, float halfThick,
            float yBot, float yTop,
            float v0, float v1)
        {
            float inOff = centerOff - halfThick;
            float outOff = centerOff + halfThick;

            Vector3 aInB  = new Vector3(pA.x + rA.x * inOff,  yBot, pA.z + rA.z * inOff);
            Vector3 aInT  = new Vector3(pA.x + rA.x * inOff,  yTop, pA.z + rA.z * inOff);
            Vector3 aOutB = new Vector3(pA.x + rA.x * outOff, yBot, pA.z + rA.z * outOff);
            Vector3 aOutT = new Vector3(pA.x + rA.x * outOff, yTop, pA.z + rA.z * outOff);

            Vector3 bInB  = new Vector3(pB.x + rB.x * inOff,  yBot, pB.z + rB.z * inOff);
            Vector3 bInT  = new Vector3(pB.x + rB.x * inOff,  yTop, pB.z + rB.z * inOff);
            Vector3 bOutB = new Vector3(pB.x + rB.x * outOff, yBot, pB.z + rB.z * outOff);
            Vector3 bOutT = new Vector3(pB.x + rB.x * outOff, yTop, pB.z + rB.z * outOff);

            Vector3 nRight = ((rA + rB) * 0.5f).normalized;
            // Top cap (single exact quad per segment — ZERO overlapping coplanar triangles -> ZERO z-fighting!)
            rb.AddQuad(aInT, aOutT, bOutT, bInT, Vector3.up, 0f, 0.3f, v0, v1);
            // Outer (+right) face
            rb.AddQuad(aOutT, aOutB, bOutB, bOutT, nRight, 0f, 0.8f, v0, v1);
            // Inner (-right) face
            rb.AddQuad(bInT, bInB, aInB, aInT, -nRight, 0f, 0.8f, v0, v1);
        }

        /// <summary>
        /// In a bend tighter than the offset, the line beside the track folds back over itself, and kerbs and rails
        /// stood on the asphalt. A piece belongs there only if no other part of the track is nearer to it.
        /// </summary>
        private static bool EdgeIsClear(MotorsportTrackSpline spline, int i, int next, float offset)
        {
            Vector3 p = (spline.Samples[i] + spline.Rights[i] * offset + spline.Samples[next] + spline.Rights[next] * offset) * 0.5f;
            float least = Mathf.Abs(offset) - 0.3f;
            foreach (Vector3 s in spline.Samples)
            {
                float dx = s.x - p.x, dz = s.z - p.z;
                if (dx * dx + dz * dz < least * least) return false;
            }
            return true;
        }

        private void BuildRumbleKerbsAndGuardrails(
            Transform parent,
            MotorsportTrackSpline spline,
            bool useMotoTeal,
            float paddockGapMinX,
            float paddockGapMaxX,
            float paddockSideZ)
        {
            GameObject kerbsRoot = new GameObject("FIA_RumbleKerbs_And_Barriers");
            kerbsRoot.transform.SetParent(parent, false);

            var redMesh = new RibbonMeshBuilder();
            var whiteMesh = new RibbonMeshBuilder();
            var tealMesh = new RibbonMeshBuilder();
            var railMesh = new RibbonMeshBuilder();

            int n = spline.Samples.Length;
            float kerbW = 0.88f;
            float railOffset = spline.HalfWidth + 2.55f;
            float innerRailOffset = -(spline.HalfWidth + 2.20f);

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Vector3 a = spline.Samples[i];
                Vector3 b = spline.Samples[next];
                Vector3 rA = spline.Rights[i];
                Vector3 rB = spline.Rights[next];
                float v0 = spline.CumulativeDist[i] * 0.35f;
                float v1 = spline.CumulativeDist[i + 1] * 0.35f;

                // Exact vertex-matched alternating FIA rumble kerbs (0% overlap = 0% z-fighting on curves!)
                int stripe = i % (useMotoTeal ? 3 : 2);
                RibbonMeshBuilder targetKerb = stripe == 0 ? redMesh : (stripe == 1 ? whiteMesh : tealMesh);
                if (EdgeIsClear(spline, i, next, -(spline.HalfWidth + kerbW)))
                    AddSlopedKerbQuad(targetKerb, a, rA, b, rB, -spline.HalfWidth, -(spline.HalfWidth + kerbW), 0.122f, 0.155f, 0.045f, v0, v1);
                if (EdgeIsClear(spline, i, next, spline.HalfWidth + kerbW))
                    AddSlopedKerbQuad(targetKerb, a, rA, b, rB,  spline.HalfWidth,  (spline.HalfWidth + kerbW), 0.122f, 0.155f, 0.045f, v0, v1);

                // Continuous extruded Armco Guardrail visual (exact vertex match = zero shimmering!)
                Vector3 mid = (a + b) * 0.5f;
                Vector3 midRight = ((rA + rB) * 0.5f).normalized;
                Vector3 outerCheck = mid + midRight * railOffset;
                bool inPaddockEntry = Mathf.Abs(outerCheck.z - paddockSideZ) < 12f &&
                                      outerCheck.x >= paddockGapMinX && outerCheck.x <= paddockGapMaxX;
                if (!inPaddockEntry && EdgeIsClear(spline, i, next, railOffset))
                {
                    AddContinuousBarrierSegment(railMesh, a, rA, b, rB, railOffset, 0.12f, 0.12f, 0.84f, v0, v1);
                }
                if (EdgeIsClear(spline, i, next, innerRailOffset))
                    AddContinuousBarrierSegment(railMesh, a, rA, b, rB, innerRailOffset, 0.12f, 0.12f, 0.78f, v0, v1);

                // Smooth box colliders every 2 samples along outer & inner rails
                if (i % 2 == 0)
                {
                    Vector3 b2 = spline.Samples[(i + 2) % n];
                    Vector3 r2 = spline.Rights[(i + 2) % n];
                    // From end to end of the drawn rail (inside a bend it is much shorter than the track beside it).
                    void Rail(string name, float offset, float y, float height, bool gap)
                    {
                        Vector3 from = a + rA * offset, to = b2 + r2 * offset, along = to - from, at = (from + to) * 0.5f;
                        along.y = 0f; at.y = y;
                        float length = along.magnitude;
                        if (length < 0.1f || Vector3.Dot(along, b2 - a) <= 0f) return;
                        // Neither half may lie in the open paddock entry, where no rail is drawn.
                        bool Open(Vector3 p) => Mathf.Abs(p.z - paddockSideZ) < 12f && p.x >= paddockGapMinX && p.x <= paddockGapMaxX;
                        if (gap && (Open((a + b) * 0.5f + (rA + rB) * 0.5f * offset) || Open((b + b2) * 0.5f + (rB + r2) * 0.5f * offset))) return;
                        if (!EdgeIsClear(spline, i, next, offset) || !EdgeIsClear(spline, next, (i + 2) % n, offset)) return;
                        AddBarrierCollider(kerbsRoot.transform, name + i, at, Quaternion.LookRotation(along / length, Vector3.up), new Vector3(0.38f, height, length));
                    }
                    Rail("OuterRail_", railOffset, 0.48f, 1.35f, true);
                    Rail("InnerRail_", innerRailOffset, 0.44f, 1.30f, false);
                }
            }

            EmitRibbonMesh(kerbsRoot.transform, "Kerbs_Red", redMesh, _kerbRedMat);
            EmitRibbonMesh(kerbsRoot.transform, "Kerbs_White", whiteMesh, _kerbWhiteMat);
            if (tealMesh.Verts.Count > 0) EmitRibbonMesh(kerbsRoot.transform, "Kerbs_Teal", tealMesh, _kerbTealMat);
            EmitRibbonMesh(kerbsRoot.transform, "Armco_Guardrails", railMesh, _steelMat);
        }

        private void BuildStartFinishGantry(Transform parent, MotorsportTrackSpline spline, Renderer[] lightRendsOut, bool isMoto)
        {
            spline.EvaluateAtDistance(0f, out Vector3 linePos, out Vector3 fwd, out Vector3 right, out _);
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

            GameObject gantry = new GameObject(isMoto ? "MotoGP_StartGantry" : "GT_StartGantry");
            gantry.transform.SetParent(parent, false);
            gantry.transform.SetPositionAndRotation(new Vector3(linePos.x, 0.120f, linePos.z), rot);

            // Gantry Truss Pillars + Overhead Bridge
            float spanHalf = spline.HalfWidth + 1.85f;
            WorldKit.Place("Race_Gantry", gantry.transform, Vector3.zero, Quaternion.identity, new Vector3(spanHalf / 7.85f, 1f, 1f), WorldKit.Accent(isMoto ? 5 : 0));
            WorldKit.Solid("PillarL", gantry.transform, new Vector3(-spanHalf, 3.1f, 0f), new Vector3(0.55f, 6.2f, 0.55f));
            WorldKit.Solid("PillarR", gantry.transform, new Vector3( spanHalf, 3.1f, 0f), new Vector3(0.55f, 6.2f, 0.55f));

            // 5 Live 3D F1/MotoGP Starting Light Pods facing the starting grid (-Z in gantry local space!)
            for (int i = 0; i < 5; i++)
            {
                float lx = (-2.8f + i * 1.4f) * spanHalf / 7.85f;
                GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lens.name = $"StartLightLens_{i}";
                lens.transform.SetParent(gantry.transform, false);
                lens.transform.localPosition = new Vector3(lx, 5.05f, -0.50f);
                lens.transform.localScale = new Vector3(0.50f, 0.50f, 0.22f);
                Collider col = lens.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = lens.GetComponent<Renderer>();
                r.sharedMaterial = _lightOffMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                lightRendsOut[i] = r;
            }
        }

        private void BuildPbrPitGarageBuilding(Transform parent, string name, Vector3 origin, int bays, bool facingNorth)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = origin;
            if (!facingNorth) b.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            float totalW = bays * 11.2f;
            float depth = 9.6f;
            float wallH = 4.8f;

            // Concrete pit apron + cut-stone perimeter plinth
            WorldKit.Place("Race_Pit", b.transform, Vector3.zero, Quaternion.identity, new Vector3(totalW / 33.6f, 1f, 1f), WorldKit.Accent(name.StartsWith("Moto") ? 5 : 0));
            WorldKit.Solid("PitConcreteApron", b.transform, new Vector3(0f, 0.035f, 2.2f), new Vector3(totalW + 6f, 0.07f, depth + 9f));

            // Rear weathered plaster masonry wall + side gable walls + horizontal stringcourse (kat silmesi)
            WorldKit.Solid("RearWall", b.transform, new Vector3(0f, wallH * 0.5f, -depth * 0.5f), new Vector3(totalW, wallH, 0.48f));
            WorldKit.Solid("SideWallL", b.transform, new Vector3(-totalW * 0.5f, wallH * 0.5f, 0f), new Vector3(0.48f, wallH, depth));
            WorldKit.Solid("SideWallR", b.transform, new Vector3( totalW * 0.5f, wallH * 0.5f, 0f), new Vector3(0.48f, wallH, depth));

            // Bay divider piers + stone plinths + front fascia lintel + fabric pit awnings
            for (int p = 0; p <= bays; p++)
            {
                float px = -totalW * 0.5f + p * 11.2f;
                WorldKit.Solid($"Pier_{p}", b.transform, new Vector3(px, 2.2f, depth * 0.5f - 0.3f), new Vector3(0.75f, 4.4f, 0.75f));
            }

            // Pitched Terracotta Tile Roof (dual sloped planes + ridge cap + overhanging eaves)

            // Extending linen pit canopy awning over the paddock bays
        }

        private void BuildCoveredGrandstand(Transform parent, string name, Vector3 pos, Quaternion rot, int seatsPerRow)
        {
            GameObject gs = new GameObject(name);
            gs.transform.SetParent(parent, false);
            gs.transform.SetPositionAndRotation(pos, rot);

            float width = 22f;
            WorldKit.Place("Race_Stand", gs.transform, Vector3.zero, 0f, WorldKit.Accent(name.StartsWith("Moto") ? 5 : 0));
            WorldKit.Solid("StoneBase", gs.transform, new Vector3(0f, 0.18f, 0.2f), new Vector3(width, 0.36f, 6.8f));

            // 3 properly stepped timber spectator tiers with natural 0.46m seat-to-footrest drop
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            float baseFloorWorldY = gs.transform.TransformPoint(new Vector3(0f, 0.36f, 0f)).y;
            for (int tier = 0; tier < 3; tier++)
            {
                float seatTopY = 0.82f + tier * 0.62f;
                float footFloorLocalY = tier == 0 ? 0.36f : (seatTopY - 0.46f);
                float z = 1.65f - tier * 1.45f;

                // Footrest concrete step + timber seat plank + wooden backrest rail
                if (tier > 0)
                {
                    WorldKit.Solid($"StepDeck_{tier}", gs.transform, new Vector3(0f, footFloorLocalY - 0.08f, z + 0.42f), new Vector3(width - 1.2f, 0.16f, 0.85f));
                }
                WorldKit.Solid($"TimberBench_{tier}", gs.transform, new Vector3(0f, seatTopY - 0.06f, z), new Vector3(width - 1.2f, 0.12f, 0.56f));

                if (template != null && tier < 2)
                {
                    for (int s = 0; s < seatsPerRow; s++)
                    {
                        // Natural varied seating along the row (not evenly spaced bowling pins!)
                        float jitterX = ((s * 37 + tier * 19) % 7 - 3) * 0.18f;
                        float sx = Mathf.Lerp(-7.8f, 7.8f, seatsPerRow > 1 ? s / (float)(seatsPerRow - 1) : 0.5f) + jitterX;
                        float yawJitter = ((s * 23 + tier * 11) % 9 - 4) * 3.2f;

                        GameObject fanHost = new GameObject($"SeatedFan_{tier}_{s}");
                        fanHost.transform.SetParent(gs.transform, false);
                        fanHost.transform.localPosition = new Vector3(sx, seatTopY, z + 0.04f);
                        fanHost.transform.localRotation = Quaternion.Euler(0f, yawJitter, 0f);

                        CharacterArchetype arch = ((s + tier) % 2 == 0) ? CharacterArchetype.SportyYouth : CharacterArchetype.CasualFemale;
                        Color shirt = ((s + tier) % 3 == 0) ? new Color(0.84f, 0.22f, 0.24f)
                            : (((s + tier) % 3 == 1) ? new Color(0.16f, 0.68f, 0.68f) : new Color(0.90f, 0.68f, 0.18f));
                        ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                            fanHost.transform, arch, template, shirt, new Color(0.16f, 0.20f, 0.28f),
                            RealisticCharacterFactory.DiverseHairPalette[(s * 3 + tier) % RealisticCharacterFactory.DiverseHairPalette.Length],
                            RealisticCharacterFactory.DiverseSkinPalette[(s + tier) % RealisticCharacterFactory.DiverseSkinPalette.Length],
                            height: 1.74f);
                        if (hum != null)
                        {
                            hum.transform.localPosition = Vector3.zero;
                            hum.transform.localRotation = Quaternion.identity;
                            Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
                            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);

                            // Properly seat the Mixamo spectator onto the bench plank with feet resting on the step below!
                            float footWorldY = baseFloorWorldY + (footFloorLocalY - 0.36f);
                            hum.SetAutoRandomWave(false);
                            hum.SetSitting(true, driving: false);
                            hum.SetSeatContact(footWorldY, 1f);
                            _spectators.Add(hum);
                        }
                    }
                }
            }

            // Steel columns + cantilevered grandstand canopy roof
            WorldKit.Solid("ColL", gs.transform, new Vector3(-width * 0.46f, 2.6f, -2.2f), new Vector3(0.32f, 4.5f, 0.32f));
            WorldKit.Solid("ColR", gs.transform, new Vector3( width * 0.46f, 2.6f, -2.2f), new Vector3(0.32f, 4.5f, 0.32f));
        }

        private void BuildFloodlightTower(Transform parent, Vector3 pos, float yawToTrack)
        {
            GameObject t = new GameObject("TrackFloodlightTower");
            t.transform.SetParent(parent, false);
            t.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawToTrack, 0f));

            WorldKit.Place("Race_Flood", t.transform, Vector3.zero);
            WorldKit.Solid("BasePlinth", t.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.9f, 1.5f));
            WorldKit.Solid("Mast", t.transform, new Vector3(0f, 7.2f, 0f), new Vector3(0.46f, 13.5f, 0.46f));
        }

        private InteractableTrigger BuildPaddockKiosk(
            Transform parent,
            string name,
            Vector3 pos,
            string triggerId,
            string promptTr,
            string promptEn,
            bool isMoto,
            out SimulationHostNpc marshalNpc)
        {
            GameObject k = new GameObject(name);
            k.transform.SetParent(parent, false);
            k.transform.position = pos;

            WorldKit.Place("Race_Kiosk", k.transform, Vector3.zero, 0f, WorldKit.Accent(isMoto ? 5 : 0));
            WorldKit.Solid("Plinth", k.transform, new Vector3(0f, 0.14f, 0f), new Vector3(2.4f, 0.28f, 1.6f));
            WorldKit.Solid("Desk", k.transform, new Vector3(0f, 0.68f, 0f), new Vector3(1.8f, 0.84f, 0.95f));

            marshalNpc = SimulationHostNpc.Spawn(
                k.transform,
                isMoto ? "MotoRaceMarshal_Mert" : "CarRaceMarshal_Kaan",
                new Vector3(1.45f, 0f, -0.15f),
                isMoto ? 215f : 205f,
                isMoto ? "Mert Komiser" : "Kaan Komiser",
                CharacterArchetype.SportyYouth,
                isMoto ? new Color(0.12f, 0.62f, 0.64f) : new Color(0.82f, 0.14f, 0.18f),
                new Color(0.11f, 0.13f, 0.17f),
                paletteSeed: isMoto ? 12 : 11,
                ambientGreetingTr: isMoto
                    ? "Selam Deniz! 1000cc pist yarışına kayıt olmak için yanıma gel!"
                    : "Selam Deniz! GT araba yarışına girmek istersen kayıt masasındayım!",
                ambientGreetingEn: isMoto
                    ? "Hey Deniz! Come over to register for a 1000cc superbike race!"
                    : "Hey Deniz! Step up to register for a GT circuit race!");

            SphereCollider sc = k.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 4.5f;
            InteractableTrigger trig = k.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownCitizen, triggerId, promptTr, 4.5f);
            trig.SetCustomPrompt(promptTr, promptEn);
            return trig;
        }

        private void SpawnDisplayGtRaceCar(Transform parent, string name, Vector3 pos, Quaternion rot, Color paint)
        {
            GameObject c = new GameObject(name);
            c.transform.SetParent(parent, false);
            c.transform.SetPositionAndRotation(pos, rot);

            WorldPhysicsSolidifier.EnsureBoxCollider(c, new Vector3(0f, 0.72f, 0f), new Vector3(1.92f, 1.32f, 4.35f));
            Material bodyMat = MakeSolidAccentMat(name + "_Paint", paint, 0.88f, metallic: 0.45f);
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_CustomerCar", c.transform, Vector3.zero, Quaternion.identity, new Vector3(1.04f, 0.94f, 1.04f), removeColliders: true);
            if (fbx != null)
            {
                TintCarBodyRenderers(fbx, bodyMat);
            }
            // Rear GT Carbon Wing Spoiler
            BuildBoxPart(c.transform, "GtWingL", new Vector3(-0.56f, 1.02f, -1.92f), new Vector3(0.06f, 0.28f, 0.18f), _darkIronMat, false);
            BuildBoxPart(c.transform, "GtWingR", new Vector3( 0.56f, 1.02f, -1.92f), new Vector3(0.06f, 0.28f, 0.18f), _darkIronMat, false);
            BuildBoxPart(c.transform, "GtWingBlade", new Vector3(0f, 1.16f, -1.94f), new Vector3(1.56f, 0.06f, 0.30f), _darkIronMat, false);
        }

        private void SpawnDisplayMotoGpBike(Transform parent, string name, Vector3 pos, Quaternion rot, Color paint)
        {
            GameObject m = new GameObject(name);
            m.transform.SetParent(parent, false);
            m.transform.SetPositionAndRotation(pos, rot);
            WorldPhysicsSolidifier.EnsureBoxCollider(m, new Vector3(0f, 0.55f, 0f), new Vector3(0.5f, 1.1f, 2.0f));

            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_Motorcycle", m.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbx != null)
            {
                OurWorldModelLibrary.TintMaterialByKeyword(fbx, "BikePaint", paint);
            }
        }

        private BicycleController BuildDrivableRaceSuperbike(Transform parent, string name, string triggerId, Vector3 worldPos, float yaw, Color paint)
        {
            GameObject motor = new GameObject(name);
            motor.transform.SetParent(parent, false);
            motor.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

            GameObject visual = new GameObject("Leaning frame");
            visual.transform.SetParent(motor.transform, false);

            Transform fork = null;
            Transform frontW = null;
            Transform rearW = null;

            GameObject motoFbx = OurWorldModelLibrary.InstantiateModel("OW_Motorcycle", visual.transform, Vector3.zero, Quaternion.identity);
            if (motoFbx != null)
            {
                OurWorldModelLibrary.TintMaterialByKeyword(motoFbx, "BikePaint", paint);
                fork = OurWorldModelLibrary.FindPart(motoFbx.transform, "Fork");
                frontW = OurWorldModelLibrary.FindPart(motoFbx.transform, "Wheel_Front");
                rearW = OurWorldModelLibrary.FindPart(motoFbx.transform, "Wheel_Rear");
                if (fork != null && frontW != null) frontW.SetParent(fork, true);
            }

            if (fork == null)
            {
                GameObject fk = new GameObject("FallbackFork");
                fk.transform.SetParent(visual.transform, false);
                fk.transform.localPosition = new Vector3(0f, 0.36f, 0.72f);
                fork = fk.transform;
            }
            if (frontW == null)
            {
                GameObject fw = new GameObject("FallbackFrontW");
                fw.transform.SetParent(fork, false);
                frontW = fw.transform;
            }
            if (rearW == null)
            {
                GameObject rw = new GameObject("FallbackRearW");
                rw.transform.SetParent(visual.transform, false);
                rw.transform.localPosition = new Vector3(0f, 0.36f, -0.72f);
                rearW = rw.transform;
            }

            AudioSource engine = motor.AddComponent<AudioSource>();
            engine.clip = CreateSuperbikeEngineClip();
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 0.78f;
            engine.minDistance = 1.8f;
            engine.maxDistance = 30f;
            engine.volume = 0.22f;

            BicycleController ctrl = motor.AddComponent<BicycleController>();
            ctrl.ConfigureMotorcycle(visual.transform, fork, frontW, rearW, engine);

            InteractableTrigger trig = motor.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Motorcycle, triggerId, "ui.btn.ride_motorcycle", 2.9f);
            trig.SetCustomPrompt("🏍️ Yarış Motoruna Bin (1000cc)", "🏍️ Mount Superbike (1000cc)");
            return ctrl;
        }

        public AudioClip CreateSuperbikeEngineClip()
        {
            const int sr = 22050;
            float[] samples = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (i / (float)sr) * Mathf.PI * 2f;
                float scream = 0.34f * Mathf.Sin(74f * t) + 0.22f * Mathf.Sin(148f * t + 0.6f) + 0.12f * Mathf.Sin(222f * t);
                float pulse = 0.62f + 0.38f * Mathf.Sin(37f * t);
                samples[i] = Mathf.Clamp(scream * pulse, -0.85f, 0.85f);
            }
            AudioClip clip = AudioClip.Create("Kuzeyyaka_MotoGP_Inline4", sr, 1, sr, false);
            clip.SetData(samples, 0);
            _owned.Add(clip);
            return clip;
        }

        public static void TintCarBodyRenderers(GameObject fbxCar, Material bodyMat)
        {
            if (fbxCar == null || bodyMat == null) return;
            Renderer[] rends = fbxCar.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                Material[] ms = rends[r].sharedMaterials;
                bool changed = false;
                for (int m = 0; m < ms.Length; m++)
                {
                    if (ms[m] == null) continue;
                    string mn = ms[m].name;
                    if (mn.IndexOf("Body", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Paint", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Car", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (mn.IndexOf("Glass", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                            mn.IndexOf("Wheel", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                            mn.IndexOf("Tire", System.StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            ms[m] = bodyMat;
                            changed = true;
                        }
                    }
                }
                if (changed) rends[r].sharedMaterials = ms;
            }
        }

        private Mesh _cachedUnitCube;
        private Mesh GetUnitCubeMesh()
        {
            if (_cachedUnitCube != null) return _cachedUnitCube;
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cachedUnitCube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return _cachedUnitCube;
        }

        private GameObject BuildBoxPart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool withCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!withCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        private static void AddBarrierCollider(Transform parent, string name, Vector3 worldPos, Quaternion worldRot, Vector3 size)
        {
            GameObject colGo = new GameObject(name);
            colGo.transform.SetParent(parent, false);
            colGo.transform.SetPositionAndRotation(worldPos, worldRot);
            BoxCollider bc = colGo.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private void BakeCombinedMesh(Transform parent, string name, List<CombineInstance> list, Material mat)
        {
            if (list == null || list.Count == 0) return;
            Mesh mesh = new Mesh { name = name + "_Combined" };
            if (list.Count * 24 > 60000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(list.ToArray(), mergeSubMeshes: true, useMatrices: true);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _owned.Add(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
