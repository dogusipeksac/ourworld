using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Open-World Neighborhood Gangs &amp; Turf War System (community request by İG Dunuzixqw):
    /// - 4 rival Sultanbeyli gangs holding distinct district territories (Kuzgunlar, Mimar Sinan Kurtları,
    ///   Aydos Demir Yumruk, Metro Gölge Çetesi) with signature leather jackets, flags, and patrolling lookouts.
    /// - Challenge any territory flag OR punch any patrolling gang member to ignite a 2-wave Turf War
    ///   (Wave 1: Enforcers -> Wave 2: Gang Leader Boss + Lieutenants).
    /// - Capturing a turf flips the territory to friendly OurWorld Emerald, spawns friendly neighborhood guards,
    ///   pays instant capture bounty (+280–400 ₺), and generates passive hourly tribute!
    /// </summary>
    public sealed class NeighborhoodGangTurfManager : MonoBehaviour
    {
        public static NeighborhoodGangTurfManager Instance { get; private set; }

        public struct GangTurfDef
        {
            public string Id;
            public string GangNameTr;
            public string GangNameEn;
            public string DistrictTr;
            public string DistrictEn;
            public string LeaderName;
            public Vector3 Center;
            public Color GangColor;
            public int CaptureRewardTl;
            public int HourlyTributeTl;
        }

        public static readonly GangTurfDef[] Turfs =
        {
            new GangTurfDef
            {
                Id = "turf_battalgazi_kuzgun",
                GangNameTr = "Kuzgunlar Çetesi",
                GangNameEn = "Kuzgun Crew",
                DistrictTr = "Taşköprü Semt Pazarı",
                DistrictEn = "Taşköprü Bazaar",
                LeaderName = "Demir 'Kuzgun'",
                Center = new Vector3(-164f, 0.08f, -162f),
                GangColor = new Color(0.88f, 0.16f, 0.20f),
                CaptureRewardTl = 280,
                HourlyTributeTl = 120
            },
            new GangTurfDef
            {
                Id = "turf_mimarsinan_kurtlar",
                GangNameTr = "Defne Kurtları",
                GangNameEn = "Defne Wolves",
                DistrictTr = "Defne Kültür Parkı",
                DistrictEn = "Defne Culture Park",
                LeaderName = "Barış 'Kurt'",
                Center = new Vector3(-44f, 0.08f, -252f),
                GangColor = new Color(0.66f, 0.24f, 0.92f),
                CaptureRewardTl = 320,
                HourlyTributeTl = 140
            },
            new GangTurfDef
            {
                Id = "turf_hasanpasa_golge",
                GangNameTr = "Metro Gölge Çetesi",
                GangNameEn = "Metro Shadow Gang",
                DistrictTr = "Zeytinlik Millet Parkı",
                DistrictEn = "Zeytinlik Millet Park",
                LeaderName = "Kaan 'Gölge'",
                Center = new Vector3(-166f, 0.08f, 174f),
                GangColor = new Color(0.18f, 0.50f, 0.96f),
                CaptureRewardTl = 350,
                HourlyTributeTl = 150
            },
            new GangTurfDef
            {
                Id = "turf_aydos_demiryumruk",
                GangNameTr = "Çamtepe Demir Yumruk",
                GangNameEn = "Çamtepe Iron Fist",
                DistrictTr = "Fenerburnu · Çamtepe Eteği",
                DistrictEn = "Fenerburnu · Çamtepe Slope",
                LeaderName = "Tufan 'Kaya'",
                Center = new Vector3(212f, 0.08f, -138f),
                GangColor = new Color(0.96f, 0.46f, 0.12f),
                CaptureRewardTl = 400,
                HourlyTributeTl = 170
            }
        };

        private static readonly Color FriendlyCrewColor = new Color(0.16f, 0.80f, 0.68f);

        private sealed class GangMember
        {
            public GameObject Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Humanoid;
            public int TurfIndex;
            public string DisplayName;
            public bool IsBoss;
            public bool IsFriendly;
            public bool IsWarUnit;
            public float Health;
            public float MaxHealth;
            public bool Defeated;
            public float HitCooldown;
            public float PunchCooldown;
            public float PendingPunchTimer;
            public float ChatterTimer;
            public Vector3 StumbleVel;
            public Vector3 PatrolAnchor;
            public float PatrolAngle;
        }

        private sealed class TurfVisual
        {
            public InteractableTrigger Trigger;
        }

        private static readonly Color[] NaturalStreetJackets =
        {
            new Color(0.16f, 0.17f, 0.20f), // Matte charcoal
            new Color(0.14f, 0.19f, 0.26f), // Deep navy
            new Color(0.24f, 0.20f, 0.16f), // Worn brown leather
            new Color(0.18f, 0.23f, 0.17f), // Dark olive
            new Color(0.26f, 0.16f, 0.16f), // Muted burgundy
            new Color(0.22f, 0.22f, 0.24f)  // Slate hoodie
        };

        private static readonly string[][] GangAmbientChatterTr =
        {
            new[]
            {
                "Kuzgunlar'ın mekanı burası, yabancıya yer yok...",
                "Demir abi pazarı bize bıraktı, herkes haddini bilecek.",
                "Hey sen! Fazla yaklaşma, burası Kuzgunlar'ın bölgesi.",
                "Akşam hesaplar kapanacak, gözünüz açık olsun beyler."
            },
            new[]
            {
                "Defne Kurtları bu parkın sahibi, kimse yan bakamaz.",
                "Barış abi birazdan gelir, köşeleri boş bırakmayın.",
                "Kardeşim yoluna devam et, Kurtlar'ın mekanındasın.",
                "Burada sözümüz geçer, yabancı istemiyoruz."
            },
            new[]
            {
                "Metro çıkışı bizden sorulur, Gölge Çetesi uyumaz.",
                "Kaan abi kimseyi yaklaştırmayın dedi, dikkatli olun.",
                "Hayırdır birader, Gölge Çetesi'nin yerine mi girdin?",
                "Bu sokaklarda bizden habersiz kuş uçmaz."
            },
            new[]
            {
                "Çamtepe eteği Demir Yumruk'un elinde, herkes bilsin.",
                "Tufan abi devriyeyi artırdı, kimseye geçit yok.",
                "Geri bas dostum, burası Demir Yumruk bölgesi.",
                "Bizim ekibe bulaşan pişman olur."
            }
        };

        private static readonly string[][] GangAmbientChatterEn =
        {
            new[]
            {
                "This is Kuzgun Crew's corner — no outsiders.",
                "Demir left the bazaar to us, keep watch.",
                "Hey! Back off, you're stepping on Kuzgun turf.",
                "Stay sharp boys, we run this block."
            },
            new[]
            {
                "Defne Wolves own this park — keep walking.",
                "Barış will be here soon, hold the perimeter.",
                "Move along, buddy — this is Wolves territory.",
                "Nobody messes with the Wolves around here."
            },
            new[]
            {
                "Metro Shadow Gang runs the station exit.",
                "Kaan said keep strangers off our corner.",
                "What's your business? You're on Shadow Gang turf.",
                "Nothing moves on this street without us knowing."
            },
            new[]
            {
                "Çamtepe Iron Fist controls this whole hillside.",
                "Tufan wants tight watch tonight, stay alert.",
                "Step back — this is Iron Fist territory.",
                "Anyone who crosses our crew regrets it."
            }
        };

        private static readonly string[] FriendlyChatterTr =
        {
            "Hoş geldin abi, mahalle sende — her şey yolunda!",
            "Bölge temiz, biz nöbetteyiz.",
            "Kuzeyyaka'da söz senin, bir ihtiyacın var mı?"
        };

        private static readonly string[] FriendlyChatterEn =
        {
            "Welcome back boss — the block is quiet!",
            "Turf is secure, we're keeping watch.",
            "You run this neighborhood now — need anything?"
        };

        public bool IsTurfWarActive => _activeWarTurfIdx >= 0;
        public int ActiveWarTurfIndex => _activeWarTurfIdx;
        public int CapturedTurfCount
        {
            get
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                return d != null && d.capturedGangTurfIds != null ? d.capturedGangTurfIds.Count : 0;
            }
        }

        private readonly List<GangMember> _members = new List<GangMember>(24);
        private readonly TurfVisual[] _turfVisuals = new TurfVisual[Turfs.Length];
        private readonly List<Material> _mats = new List<Material>(24);

        private int _activeWarTurfIdx = -1;
        private int _warWave; // 1 = enforcers, 2 = leader + lieutenants
        private float _waveTransitionTimer;
        private float _cleanupDefeatedTimer;
        private bool _subscribed;

        // Top-center Turf War HUD bar
        private Canvas _hudCanvas;
        private GameObject _hudPanel;
        private Image _hudBorder;
        private Image _hudFill;
        private Text _hudTitle;
        private Text _hudSub;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_NeighborhoodGangTurfs");
            go.AddComponent<NeighborhoodGangTurfManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildTurfTotems();
            BuildTurfWarHud();
            SpawnAmbientCrewForAllTurfs();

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
            for (int i = 0; i < _members.Count; i++) if (_members[i]?.Root != null) Destroy(_members[i].Root);
            _members.Clear();
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        public static bool IsTurfCaptured(string turfId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && d.capturedGangTurfIds != null && d.capturedGangTurfIds.Contains(turfId);
        }

        public static Color GetTurfDisplayColor(int turfIndex)
        {
            if (turfIndex < 0 || turfIndex >= Turfs.Length) return FriendlyCrewColor;
            return IsTurfCaptured(Turfs[turfIndex].Id) ? FriendlyCrewColor : Turfs[turfIndex].GangColor;
        }

        private Material MakeMat(Color col, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private void BuildTurfTotems()
        {
            Material barrel = MakeMat(new Color(0.20f, 0.22f, 0.25f));
            Material ember = MakeMat(new Color(1.0f, 0.45f, 0.12f), new Color(1.0f, 0.42f, 0.08f) * 1.4f);

            for (int i = 0; i < Turfs.Length; i++)
            {
                GangTurfDef t = Turfs[i];

                GameObject root = new GameObject($"GangTurf_{t.Id}");
                root.transform.SetParent(transform, false);
                root.transform.position = t.Center;

                // Subtle, realistic street hangout fire-barrel (NO giant glowing neon rings or arcade colored banners!
                // Players discover rival gangs organically by approaching and hearing them talk.)
                GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                drum.name = "HangoutFireBarrel";
                drum.transform.SetParent(root.transform, false);
                drum.transform.localPosition = new Vector3(0f, 0.50f, 0f);
                drum.transform.localScale = new Vector3(0.60f, 0.50f, 0.60f);
                drum.GetComponent<Renderer>().sharedMaterial = barrel;

                GameObject fireTop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fireTop.name = "BarrelEmber";
                fireTop.transform.SetParent(root.transform, false);
                fireTop.transform.localPosition = new Vector3(0f, 0.98f, 0f);
                fireTop.transform.localScale = new Vector3(0.42f, 0.24f, 0.42f);
                Destroy(fireTop.GetComponent<Collider>());
                fireTop.GetComponent<Renderer>().sharedMaterial = ember;

                // Subtle interactable trigger right at the hangout spot
                SphereCollider trigCol = root.AddComponent<SphereCollider>();
                trigCol.isTrigger = true;
                trigCol.radius = 3.2f;
                InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, t.Id, t.GangNameTr, 3.6f);

                _turfVisuals[i] = new TurfVisual { Trigger = trig };
                RefreshTurfPrompt(i);
            }
        }

        private void RefreshTurfPrompt(int idx)
        {
            if (idx < 0 || idx >= Turfs.Length || _turfVisuals[idx] == null) return;
            GangTurfDef t = Turfs[idx];
            bool captured = IsTurfCaptured(t.Id);

            if (_turfVisuals[idx].Trigger != null)
            {
                if (captured)
                {
                    _turfVisuals[idx].Trigger.SetCustomPrompt(
                        $"Senin Bölgen ({t.DistrictTr}) · Haraç Topla (+{t.HourlyTributeTl} ₺/sa)",
                        $"Your Turf ({t.DistrictEn}) · Collect Tribute (+{t.HourlyTributeTl} ₺/h)");
                }
                else
                {
                    _turfVisuals[idx].Trigger.SetCustomPrompt(
                        $"⚔️ Ekibe Meydan Oku ({t.GangNameTr})",
                        $"⚔️ Challenge Crew ({t.GangNameEn})");
                }
            }
        }

        private void SpawnAmbientCrewForAllTurfs()
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            for (int i = 0; i < Turfs.Length; i++)
            {
                RespawnTurfAmbientCrew(i, template);
            }
        }

        private void RespawnTurfAmbientCrew(int turfIdx, ProceduralHumanoid template)
        {
            // Clear existing non-war members for this turf
            for (int i = _members.Count - 1; i >= 0; i--)
            {
                if (_members[i].TurfIndex == turfIdx && !_members[i].IsWarUnit)
                {
                    if (_members[i].Root != null) Destroy(_members[i].Root);
                    _members.RemoveAt(i);
                }
            }

            GangTurfDef t = Turfs[turfIdx];
            bool friendly = IsTurfCaptured(t.Id);

            // 3 locals hanging out naturally around the barrel in muted street clothes — player discovers
            // they are a gang by walking close and hearing them talk!
            for (int k = 0; k < 3; k++)
            {
                float angle = (k / 3f) * Mathf.PI * 2f + 0.5f;
                Vector3 pos = t.Center + new Vector3(Mathf.Cos(angle) * 2.15f, 0f, Mathf.Sin(angle) * 2.15f);
                Color naturalJacket = NaturalStreetJackets[(turfIdx * 2 + k) % NaturalStreetJackets.Length];
                SpawnGangMember(turfIdx, pos, naturalJacket, isBoss: false, isFriendly: friendly, isWarUnit: false,
                    label: friendly ? "Mahalle Ekibi" : t.GangNameTr, template: template);
            }
        }

        private GangMember SpawnGangMember(
            int turfIdx, Vector3 spawnPos, Color jacketCol,
            bool isBoss, bool isFriendly, bool isWarUnit,
            string label, ProceduralHumanoid template)
        {
            CharacterArchetype arch = isBoss ? CharacterArchetype.BossKuzgun : CharacterArchetype.CasualMale;
            Color pantsCol = new Color(0.09f, 0.10f, 0.13f);
            Color hairCol = RealisticCharacterFactory.DiverseHairPalette[(turfIdx + _members.Count) % 3];
            Color skinCol = RealisticCharacterFactory.DiverseSkinPalette[(_members.Count + 1) % RealisticCharacterFactory.DiverseSkinPalette.Length];

            // Realistic muted street jacket (never neon color-coded uniforms!) and natural 1:1 human height
            Color mutedJacket = Color.Lerp(NaturalStreetJackets[(turfIdx + _members.Count) % NaturalStreetJackets.Length], jacketCol, 0.14f);
            ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                transform, arch, template, mutedJacket, pantsCol, hairCol, skinCol,
                height: isBoss ? 1.80f : 1.76f,
                leatherCoat: isBoss,
                goldAccents: false);
            if (hum == null) hum = ProceduralHumanoid.CloneVisible(template, transform);
            hum.name = $"GangMember_{turfIdx}_{(isBoss ? "Boss" : (isFriendly ? "Ally" : "Thug"))}";
            hum.transform.position = spawnPos;
            hum.transform.localScale = Vector3.one * (isBoss ? 1.02f : 1.0f);

            Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);
            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.32f;
            cap.height = 1.78f;
            cap.center = new Vector3(0f, 0.89f, 0f);
            Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

            float maxHp = isBoss ? 165f : (isWarUnit ? 90f : 75f);
            GangMember m = new GangMember
            {
                Root = hum.gameObject,
                Rb = rb,
                Humanoid = hum,
                TurfIndex = turfIdx,
                DisplayName = label,
                IsBoss = isBoss,
                IsFriendly = isFriendly,
                IsWarUnit = isWarUnit,
                Health = maxHp,
                MaxHealth = maxHp,
                PunchCooldown = 0.7f + (_members.Count % 3) * 0.3f,
                ChatterTimer = 1.2f + (_members.Count % 3) * 2.6f,
                PatrolAnchor = spawnPos,
                PatrolAngle = (_members.Count * 1.4f) % (Mathf.PI * 2f)
            };
            _members.Add(m);
            return m;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            for (int i = 0; i < Turfs.Length; i++)
            {
                if (trig.InteractableId == Turfs[i].Id)
                {
                    if (IsTurfWarActive)
                    {
                        bool enBusy = LocalizationService.IsEnglish;
                        PlayerModeController.Instance?.RaiseStatusMessage(enBusy
                            ? "⚔️ Finish the active Turf War first!"
                            : "⚔️ Önce aktif bölge savaşını tamamla!");
                        return;
                    }

                    if (IsTurfCaptured(Turfs[i].Id))
                    {
                        CollectTributeOrDefend(i);
                    }
                    else
                    {
                        StartTurfWar(i);
                    }
                    return;
                }
            }
        }

        private void CollectTributeOrDefend(int turfIdx)
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;

            long nowTicks = DateTime.UtcNow.Ticks;
            double hoursPassed = sm.Data.lastGangTributeUtc > 0
                ? (nowTicks - sm.Data.lastGangTributeUtc) / (double)TimeSpan.TicksPerHour
                : 1.0;

            int totalHourly = 0;
            for (int i = 0; i < Turfs.Length; i++)
            {
                if (IsTurfCaptured(Turfs[i].Id)) totalHourly += Turfs[i].HourlyTributeTl;
            }

            int payout = Mathf.Clamp(Mathf.RoundToInt((float)(hoursPassed * totalHourly)), 0, 1200);
            bool en = LocalizationService.IsEnglish;

            if (payout >= 40)
            {
                sm.Data.lastGangTributeUtc = nowTicks;
                sm.AddMoney(payout);
                sm.Save();
                GameFeelAudio.PlayCoinChime();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"💰 Collected +{payout} ₺ turf protection tribute from {CapturedTurfCount} territories!"
                    : $"💰 {CapturedTurfCount} bölgenden +{payout} ₺ mahalle geliri toplandı!");
            }
            else
            {
                // Offer instant turf defense rematch for action + cash!
                StartTurfWar(turfIdx);
            }
        }

        public void StartTurfWar(int turfIdx)
        {
            if (turfIdx < 0 || turfIdx >= Turfs.Length) return;
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            ClearActiveWarUnits();
            _activeWarTurfIdx = turfIdx;
            _warWave = 1;
            _waveTransitionTimer = 0f;

            // Convert any ambient rival lookouts at this turf into active Wave 1 fighters + spawn reinforcements
            int existingCount = 0;
            for (int i = 0; i < _members.Count; i++)
            {
                GangMember m = _members[i];
                if (m.TurfIndex == turfIdx && !m.IsFriendly && !m.Defeated)
                {
                    m.IsWarUnit = true;
                    existingCount++;
                }
            }

            GangTurfDef t = Turfs[turfIdx];
            int toSpawn = Mathf.Max(1, 3 - existingCount);
            for (int k = 0; k < toSpawn; k++)
            {
                float ang = (k / (float)toSpawn) * Mathf.PI * 2f + 0.4f;
                Vector3 pos = t.Center + new Vector3(Mathf.Cos(ang) * 7.5f, 0f, Mathf.Sin(ang) * 7.5f);
                SpawnGangMember(turfIdx, pos, t.GangColor, isBoss: false, isFriendly: false, isWarUnit: true,
                    label: $"{t.GangNameTr} #{k + 1}", template: template);
            }

            GameFeelAudio.PlayMilestoneFanfare();
            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"⚔️ TURF WAR: {t.GangNameEn} (Wave 1/2)! Knock out the enforcers! (X: Roll)"
                : $"⚔️ BÖLGE SAVAŞI: {t.GangNameTr} (Dalga 1/2)! Çete üyelerini bayılt! (X: Takla)");
        }

        private void SpawnWaveTwoBoss(int turfIdx)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return;

            GangTurfDef t = Turfs[turfIdx];
            _warWave = 2;

            // Spawn Leader Boss + 2 Lieutenants
            Vector3 bossPos = t.Center + new Vector3(0f, 0f, 8.2f);
            SpawnGangMember(turfIdx, bossPos, t.GangColor, isBoss: true, isFriendly: false, isWarUnit: true,
                label: $"BOSS: {t.LeaderName}", template: template);

            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? -4.2f : 4.2f;
                Vector3 pos = t.Center + new Vector3(side, 0f, 7.0f);
                SpawnGangMember(turfIdx, pos, t.GangColor, isBoss: false, isFriendly: false, isWarUnit: true,
                    label: $"{t.GangNameTr} Sağ Kol #{k + 1}", template: template);
            }

            GameFeelAudio.PlayMilestoneFanfare();
            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"👑 WAVE 2/2: {t.LeaderName} arrived with backup! Take down the Boss to claim {t.DistrictEn}!"
                : $"👑 DALGA 2/2: Çete lideri {t.LeaderName} geldi! Lideri bayıltıp {t.DistrictTr} bölgesini ele geçir!");
        }

        private void CompleteTurfWarVictory(int turfIdx)
        {
            GangTurfDef t = Turfs[turfIdx];
            bool firstCapture = !IsTurfCaptured(t.Id);

            SaveManager sm = SaveManager.Instance;
            int reward = firstCapture ? t.CaptureRewardTl : Mathf.RoundToInt(t.CaptureRewardTl * 0.65f);
            if (sm != null && sm.Data != null)
            {
                if (sm.Data.capturedGangTurfIds == null) sm.Data.capturedGangTurfIds = new List<string>();
                if (firstCapture) sm.Data.capturedGangTurfIds.Add(t.Id);
                sm.Data.gangWarsWon++;
                if (sm.Data.lastGangTributeUtc == 0) sm.Data.lastGangTributeUtc = DateTime.UtcNow.Ticks;
                sm.AddMoney(reward);
                sm.Save();
            }

            NeighborhoodReputation.AddReputation(45);
            AnalyticsService.LogEvent("gang_turf_captured", ("turf_id", t.Id), ("reward", reward), ("first_capture", firstCapture));
            GameFeelAudio.PlayMilestoneFanfare();
            GameFeelAudio.SpawnBurst(t.Center + Vector3.up * 2.0f, FriendlyCrewColor, 24, 1.4f);

            _activeWarTurfIdx = -1;
            _warWave = 0;
            _cleanupDefeatedTimer = 3.5f;

            RefreshTurfPrompt(turfIdx);
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template != null) RespawnTurfAmbientCrew(turfIdx, template);

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(firstCapture
                ? (en
                    ? $"🏆 TURF CAPTURED: {t.DistrictEn}! +{reward} ₺ & +{t.HourlyTributeTl} ₺/h tribute ({CapturedTurfCount}/{Turfs.Length})!"
                    : $"🏆 BÖLGE ELE GEÇİRİLDİ: {t.DistrictTr}! +{reward} ₺ & saatte +{t.HourlyTributeTl} ₺ gelir ({CapturedTurfCount}/{Turfs.Length})!")
                : (en
                    ? $"🛡️ TURF DEFENDED: {t.DistrictEn}! Earned +{reward} ₺ & +45 Rep!"
                    : $"🛡️ BÖLGE SAVUNULDU: {t.DistrictTr}! +{reward} ₺ & +45 Saygınlık kazandın!"));
        }

        private void ClearActiveWarUnits()
        {
            for (int i = _members.Count - 1; i >= 0; i--)
            {
                if (_members[i].IsWarUnit)
                {
                    if (_members[i].Root != null) Destroy(_members[i].Root);
                    _members.RemoveAt(i);
                }
            }
            _activeWarTurfIdx = -1;
            _warWave = 0;
            if (_hudPanel != null) _hudPanel.SetActive(false);
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            if (_members.Count == 0) return false;

            GangMember best = null;
            float maxR = radius + 0.65f;
            float bestSq = maxR * maxR;

            for (int i = 0; i < _members.Count; i++)
            {
                GangMember m = _members[i];
                if (m == null || m.Root == null || m.Defeated || m.IsFriendly || m.HitCooldown > 0f) continue;
                Vector3 d = (m.Root.transform.position + Vector3.up * 1.0f) - strikeCenter;
                if (Mathf.Abs(d.y) > 2.0f) continue;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = m;
                }
            }

            if (best == null) return false;

            // Punching an idle rival lookout immediately ignites a Turf War in their district!
            if (!IsTurfWarActive && !best.IsWarUnit)
            {
                NpcSpeechBubbleManager.Say(
                    best.Root.transform,
                    best.DisplayName,
                    LocalizationService.IsEnglish
                        ? "Boys, get over here! Someone's picking a fight on our turf!"
                        : "Beyler toplanın! Bölgemize çökmeye çalışıyorlar!",
                    2.8f, NpcBubbleMood.Alert, 1.9f);
                StartTurfWar(best.TurfIndex);
            }

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f) knockDir = best.Root.transform.position - attackerPos;
            knockDir.y = 0f;
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            best.Health = Mathf.Max(0f, best.Health - dmg);
            bool en = LocalizationService.IsEnglish;

            if (best.Health <= 0f)
            {
                best.Defeated = true;
                best.PendingPunchTimer = 0f;
                best.StumbleVel = knockDir * 7.5f;
                best.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
                best.Humanoid?.PlayKnockdown(22f);

                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.7f,
                    best.IsBoss ? (en ? "👑 LEADER DOWN!" : "👑 LİDER BAYILDI!") : (en ? "💫 KO!" : "💫 BAYILDI!"),
                    new Color(1.0f, 0.86f, 0.22f), scale: best.IsBoss ? 1.3f : 1.1f, duration: 1.3f);
                GameFeelAudio.SpawnBurst(best.Root.transform.position + Vector3.up * 1.25f, new Color(1f, 0.82f, 0.22f), 14, 0.65f);
                GameFeelAudio.TriggerHitstop(0.06f, 0.2f);
                CheckTurfWarWaveProgression();
            }
            else
            {
                best.HitCooldown = 0.22f;
                best.StumbleVel = knockDir * 3.6f;
                best.Humanoid?.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    best.Root.transform.position + Vector3.up * 1.6f,
                    $"-{Mathf.RoundToInt(dmg)}", new Color(1.0f, 0.45f, 0.18f), 0.9f, 0.6f);
            }

            return true;
        }

        private void CheckTurfWarWaveProgression()
        {
            if (!IsTurfWarActive) return;

            int alive = 0;
            for (int i = 0; i < _members.Count; i++)
            {
                if (_members[i].IsWarUnit && !_members[i].Defeated) alive++;
            }
            if (alive > 0) return;

            if (_warWave == 1)
            {
                _waveTransitionTimer = 1.6f;
            }
            else if (_warWave >= 2)
            {
                CompleteTurfWarVictory(_activeWarTurfIdx);
            }
        }

        public void AppendActiveGangRadarBlips(List<Vector3> outNormalPositions, ref Vector3 bossPos, ref bool hasAliveBoss)
        {
            if (!IsTurfWarActive) return;
            for (int i = 0; i < _members.Count; i++)
            {
                GangMember m = _members[i];
                if (m == null || m.Root == null || !m.IsWarUnit || m.Defeated) continue;
                if (m.IsBoss)
                {
                    bossPos = m.Root.transform.position;
                    hasAliveBoss = true;
                }
                else
                {
                    outNormalPositions.Add(m.Root.transform.position);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_cleanupDefeatedTimer > 0f)
            {
                _cleanupDefeatedTimer -= dt;
                if (_cleanupDefeatedTimer <= 0f)
                {
                    for (int i = _members.Count - 1; i >= 0; i--)
                    {
                        if (_members[i].IsWarUnit && _members[i].Defeated)
                        {
                            if (_members[i].Root != null) Destroy(_members[i].Root);
                            _members.RemoveAt(i);
                        }
                    }
                }
            }

            if (_waveTransitionTimer > 0f && IsTurfWarActive)
            {
                _waveTransitionTimer -= dt;
                if (_waveTransitionTimer <= 0f)
                {
                    SpawnWaveTwoBoss(_activeWarTurfIdx);
                }
            }

            PlayerModeController mode = PlayerModeController.Instance;
            UpdateTurfWarHud(mode);

            if (mode == null || mode.IsModalLocked || MainMenuController.IsMenuActive) return;
            Vector3 pPos = mode.ActiveWorldPosition;
            bool inCar = mode.IsDriving && mode.CurrentVehicle != null;
            float carSpeed = inCar ? mode.CurrentVehicle.SpeedKmh : 0f;

            // Cancel turf war gracefully if player flees > 85m away from the district
            if (IsTurfWarActive)
            {
                Vector3 df = pPos - Turfs[_activeWarTurfIdx].Center;
                df.y = 0f;
                if (df.sqrMagnitude > 85f * 85f)
                {
                    int fledIdx = _activeWarTurfIdx;
                    ClearActiveWarUnits();
                    ProceduralHumanoid tmpl = mode.FootController?.Humanoid;
                    if (tmpl != null) RespawnTurfAmbientCrew(fledIdx, tmpl);
                    bool enFlee = LocalizationService.IsEnglish;
                    mode.RaiseStatusMessage(enFlee ? "Left the Turf War zone." : "Bölge savaşı alanından ayrıldın.");
                    return;
                }
            }

            for (int i = 0; i < _members.Count; i++)
            {
                GangMember m = _members[i];
                if (m == null || m.Root == null) continue;
                Transform tr = m.Root.transform;

                if (m.StumbleVel.sqrMagnitude > 0.02f)
                {
                    Vector3 dRef = tr.forward;
                    NpcSmartNavigation.MoveActorSafely(tr, m.Rb, m.StumbleVel * dt, ref dRef, false, 0.30f);
                    m.StumbleVel = Vector3.MoveTowards(m.StumbleVel, Vector3.zero, 11f * dt);
                }

                if (m.Defeated)
                {
                    m.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }

                if (m.HitCooldown > 0f) m.HitCooldown -= dt;
                if (m.PunchCooldown > 0f) m.PunchCooldown -= dt;

                Vector3 toP = pPos - tr.position;
                float vertGap = Mathf.Abs(toP.y);
                toP.y = 0f;
                float dist = toP.magnitude;

                if (!m.IsWarUnit)
                {
                    if (dist > 55f)
                    {
                        if (m.Root.activeSelf) m.Root.SetActive(false);
                        continue;
                    }
                    if (!m.Root.activeSelf) m.Root.SetActive(true);

                    // Stand naturally around their hangout spot chatting; when the player walks within 15m,
                    // they speak up so you organically realize they belong to a local gang!
                    m.Humanoid?.SetLocomotion(0f, true, 0f);
                    Vector3 lookGoal = dist < 9.5f ? pPos : Turfs[m.TurfIndex].Center;
                    Vector3 lookD = lookGoal - tr.position;
                    lookD.y = 0f;
                    if (lookD.sqrMagnitude > 0.04f)
                    {
                        tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(lookD.normalized, Vector3.up), 1f - Mathf.Exp(-5.5f * dt));
                    }

                    if (dist < 15.5f)
                    {
                        m.ChatterTimer -= dt;
                        if (m.ChatterTimer <= 0f)
                        {
                            m.ChatterTimer = UnityEngine.Random.Range(5.8f, 9.5f);
                            bool enTalk = LocalizationService.IsEnglish;
                            string line;
                            NpcBubbleMood mood;
                            if (m.IsFriendly)
                            {
                                string[] pool = enTalk ? FriendlyChatterEn : FriendlyChatterTr;
                                line = pool[UnityEngine.Random.Range(0, pool.Length)];
                                mood = NpcBubbleMood.Friendly;
                            }
                            else
                            {
                                string[][] pools = enTalk ? GangAmbientChatterEn : GangAmbientChatterTr;
                                string[] pool = pools[Mathf.Clamp(m.TurfIndex, 0, pools.Length - 1)];
                                line = pool[UnityEngine.Random.Range(0, pool.Length)];
                                mood = dist < 8.5f ? NpcBubbleMood.Alert : NpcBubbleMood.Friendly;
                            }
                            m.Humanoid?.SetTalking(true, 2.6f);
                            NpcSpeechBubbleManager.Say(tr, m.DisplayName, line, 3.2f, mood, 1.92f);
                        }
                    }
                    continue;
                }

                // Active War Hostile AI (car ram KO + melee chase & punch)
                if (inCar && carSpeed >= 18f && dist < 2.65f && vertGap < 2.0f)
                {
                    m.Health = 0f;
                    m.Defeated = true;
                    m.Humanoid?.PlayKnockdown(22f);
                    GameFeelAudio.SpawnBurst(tr.position + Vector3.up, new Color(1f, 0.8f, 0.2f), 12, 0.6f);
                    CheckTurfWarWaveProgression();
                    continue;
                }

                if (dist > 45f || vertGap > 4.5f)
                {
                    m.Humanoid?.SetLocomotion(0f, true, 0f);
                    continue;
                }

                Vector3 dir = dist > 0.05f ? toP / dist : tr.forward;
                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-11f * dt));

                if (m.PendingPunchTimer > 0f)
                {
                    m.PendingPunchTimer -= dt;
                    m.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (m.PendingPunchTimer <= 0f && dist <= 2.05f && !inCar)
                    {
                        PlayerNeedsController.Instance?.TakeDamage(m.IsBoss ? 15f : 10f, tr.position, m.DisplayName, heavyHit: m.IsBoss);
                    }
                    continue;
                }

                if (dist > 1.55f)
                {
                    float chaseSpd = m.IsBoss ? 4.3f : 3.9f;
                    Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(tr, dir, 1.8f, 0.30f, avoidPlayer: false);
                    Vector3 pRef = steer;
                    NpcSmartNavigation.MoveActorSafely(tr, m.Rb, steer * (chaseSpd * dt), ref pRef, false, 0.30f);
                    m.Humanoid?.SetLocomotion(chaseSpd, true, 0f, steer);
                }
                else
                {
                    m.Humanoid?.SetLocomotion(0f, true, 0f);
                    if (m.PunchCooldown <= 0f && !inCar)
                    {
                        m.PunchCooldown = m.IsBoss ? 1.15f : 1.45f;
                        m.PendingPunchTimer = 0.24f;
                        m.Humanoid?.PlayPunch();
                    }
                }
            }
        }

        private void BuildTurfWarHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("OurWorld_GangTurfHudCanvas", typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            _hudCanvas = cGo.GetComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 147;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform gangSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            _hudPanel = new GameObject("TurfWarBarPanel", typeof(RectTransform), typeof(Image));
            _hudPanel.transform.SetParent(gangSafe, false);
            RectTransform rt = (RectTransform)_hudPanel.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -144f);
            rt.sizeDelta = new Vector2(440f, 68f);
            _hudBorder = _hudPanel.GetComponent<Image>();
            _hudBorder.color = new Color(0.92f, 0.24f, 0.24f, 0.94f);
            _hudBorder.raycastTarget = false;

            GameObject inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(_hudPanel.transform, false);
            RectTransform irt = (RectTransform)inner.transform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(2f, 2f); irt.offsetMax = new Vector2(-2f, -2f);
            Image bg = inner.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
            bg.raycastTarget = false;

            _hudTitle = OurWorldUiKit.CreateText("Title", inner.transform, "", 16, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            _hudTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            _hudTitle.rectTransform.anchorMax = new Vector2(0.65f, 1f);
            _hudTitle.rectTransform.offsetMin = new Vector2(14f, 0f);
            _hudTitle.rectTransform.offsetMax = Vector2.zero;
            _hudTitle.raycastTarget = false;

            _hudSub = OurWorldUiKit.CreateText("Sub", inner.transform, "", 14, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight);
            _hudSub.rectTransform.anchorMin = new Vector2(0.60f, 0.48f);
            _hudSub.rectTransform.anchorMax = new Vector2(1f, 1f);
            _hudSub.rectTransform.offsetMin = Vector2.zero;
            _hudSub.rectTransform.offsetMax = new Vector2(-14f, 0f);
            _hudSub.raycastTarget = false;

            GameObject barBg = new GameObject("BarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(inner.transform, false);
            RectTransform bgrt = (RectTransform)barBg.transform;
            bgrt.anchorMin = new Vector2(0f, 0f); bgrt.anchorMax = new Vector2(1f, 0.42f);
            bgrt.offsetMin = new Vector2(14f, 8f); bgrt.offsetMax = new Vector2(-14f, -4f);
            Image bbImg = barBg.GetComponent<Image>();
            bbImg.color = new Color(0.16f, 0.20f, 0.26f, 1f);
            bbImg.raycastTarget = false;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(barBg.transform, false);
            RectTransform frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            _hudFill = fill.GetComponent<Image>();
            _hudFill.color = new Color(0.95f, 0.24f, 0.24f, 1f);
            _hudFill.raycastTarget = false;

            _hudPanel.SetActive(false);
        }

        private void UpdateTurfWarHud(PlayerModeController mode)
        {
            if (_hudPanel == null) return;
            bool show = IsTurfWarActive && mode != null && !mode.IsModalLocked && !MainMenuController.IsMenuActive;
            if (_hudPanel.activeSelf != show) _hudPanel.SetActive(show);
            if (!show) return;

            GangTurfDef t = Turfs[_activeWarTurfIdx];
            float hp = 0f, maxHp = 0f;
            int alive = 0, total = 0;
            GangMember boss = null;

            for (int i = 0; i < _members.Count; i++)
            {
                GangMember m = _members[i];
                if (!m.IsWarUnit) continue;
                total++;
                maxHp += m.MaxHealth;
                if (!m.Defeated)
                {
                    alive++;
                    hp += m.Health;
                    if (m.IsBoss) boss = m;
                }
            }

            float ratio = maxHp > 0f ? Mathf.Clamp01(hp / maxHp) : 0f;
            _hudBorder.color = t.GangColor;
            _hudFill.color = t.GangColor;
            _hudFill.rectTransform.anchorMax = new Vector2(ratio, 1f);

            bool en = LocalizationService.IsEnglish;
            if (boss != null)
            {
                _hudTitle.text = $"👑 {boss.DisplayName}";
                _hudSub.text = en ? $"Wave 2/2 · {alive} left" : $"Dalga 2/2 · {alive} kaldı";
            }
            else
            {
                _hudTitle.text = en ? $"⚔️ {t.GangNameEn}" : $"⚔️ {t.GangNameTr}";
                _hudSub.text = en ? $"Wave {_warWave}/2 · KO {total - alive}/{total}" : $"Dalga {_warWave}/2 · {total - alive}/{total}";
            }
        }
    }
}
