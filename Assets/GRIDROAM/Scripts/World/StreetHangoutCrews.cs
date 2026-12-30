using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Open-World Street Hangout Crews (living groups of 3-4 locals hanging out across the island).
    /// - Stand in natural circles chatting, nodding, and reacting when the player passes by.
    /// - Provoking (punching or ramming) ANY single member instantly aggroes ALL living members of that crew!
    /// - Coordinated melee brawl AI: up to 2 active attackers close in and swing while extra members circle on flanks
    ///   (no awkward NPC pileup).
    /// - Clears smoothly when defeated (+cash & rep bonus) and respawns later so streets stay alive.
    /// </summary>
    public sealed class StreetHangoutCrews : MonoBehaviour
    {
        public static StreetHangoutCrews Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_StreetHangoutCrews");
            go.AddComponent<StreetHangoutCrews>();
        }

        private struct CrewSpotDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public Vector3 Anchor;
            public int Size;
            public Color JacketColor;
            public int ClearBonusTl;
        }

        private static readonly CrewSpotDef[] Spots =
        {
            new CrewSpotDef
            {
                Id = "crew_square",
                NameTr = "Çınarlı Meydan Ekibi",
                NameEn = "Çınarlı Square Crew",
                Anchor = new Vector3(10.5f, 0f, 64.0f),
                Size = 3,
                JacketColor = new Color(0.68f, 0.22f, 0.22f),
                ClearBonusTl = 85
            },
            new CrewSpotDef
            {
                Id = "crew_sports",
                NameTr = "Halı Saha Tayfası",
                NameEn = "Pitch Side Crew",
                Anchor = new Vector3(-27.0f, 0f, -27.5f),
                Size = 3,
                JacketColor = new Color(0.18f, 0.44f, 0.68f),
                ClearBonusTl = 90
            },
            new CrewSpotDef
            {
                Id = "crew_mall",
                NameTr = "Kuzey Plaza Gençleri",
                NameEn = "North Plaza Crew",
                Anchor = new Vector3(-96f, 0f, -54f),
                Size = 4,
                JacketColor = new Color(0.46f, 0.22f, 0.62f),
                ClearBonusTl = 110
            },
            new CrewSpotDef
            {
                Id = "crew_lake",
                NameTr = "Gölet Kıyı Ekibi",
                NameEn = "Lakeside Crew",
                Anchor = new Vector3(-158f, 0f, 12f),
                Size = 3,
                JacketColor = new Color(0.16f, 0.48f, 0.44f),
                ClearBonusTl = 90
            },
            new CrewSpotDef
            {
                Id = "crew_autoservice",
                NameTr = "Oto Sanayi Tayfası",
                NameEn = "Garage Street Crew",
                Anchor = new Vector3(106f, 0f, 18f),
                Size = 3,
                JacketColor = new Color(0.62f, 0.36f, 0.14f),
                ClearBonusTl = 95
            },
            new CrewSpotDef
            {
                Id = "crew_bazaar",
                NameTr = "Taşköprü Çarşı Ekibi",
                NameEn = "Bazaar Corner Crew",
                Anchor = new Vector3(-148f, 0f, -142f),
                Size = 4,
                JacketColor = new Color(0.56f, 0.20f, 0.34f),
                ClearBonusTl = 115
            },
            new CrewSpotDef
            {
                Id = "crew_northpark",
                NameTr = "Zeytinlik Park Grubu",
                NameEn = "Olive Park Crew",
                Anchor = new Vector3(-142f, 0f, 148f),
                Size = 3,
                JacketColor = new Color(0.24f, 0.42f, 0.24f),
                ClearBonusTl = 95
            },
            new CrewSpotDef
            {
                Id = "crew_eastave",
                NameTr = "Çamtepe Giriş Ekibi",
                NameEn = "East Avenue Crew",
                Anchor = new Vector3(136f, 0f, -18f),
                Size = 3,
                JacketColor = new Color(0.32f, 0.32f, 0.38f),
                ClearBonusTl = 90
            }
        };

        private static readonly string[] MemberNames =
        {
            "Emre", "Berk", "Ozan", "Yusuf", "Tolga", "Mert", "Burak", "Sinan",
            "Arda", "Hakan", "Serkan", "Volkan", "Kerem", "Cem", "Onur", "Eren"
        };

        private static readonly string[] IdleBanterTr =
        {
            "Akşama halı saha var mı beyler?",
            "Çaylar geldi, oturup muhabbet edelim.",
            "Bu köşe bizden sorulur, yabancıya dikkat.",
            "Yeni araba geçmiş buradan, sesi fena!",
            "Hayırdır birader, buralarda yeni misin?",
            "Mahallede işler nasıl gidiyor?"
        };

        private static readonly string[] IdleBanterEn =
        {
            "Anyone down for football tonight?",
            "Grab some tea and chill here.",
            "This corner's ours — watch who walks by.",
            "Did you hear that exhaust pass by?",
            "Hey, you new around this block?",
            "What's the word around the neighborhood?"
        };

        private static readonly string[] AggroLinesTr =
        {
            "Lan sen kime vurdun?!",
            "Arkadaşıma bulaştın, gel buraya!",
            "Toplanın beyler, indirin şunu!",
            "Yanlış ekibe çattın!",
            "Vurun şuna, kaçmasın!"
        };

        private static readonly string[] AggroLinesEn =
        {
            "Hey! Who do you think you're hitting?!",
            "You messed with my buddy — get him!",
            "Everyone on him, right now!",
            "You picked the wrong crew!",
            "Don't let him get away!"
        };

        private sealed class CrewMember
        {
            public GameObject Root;
            public Rigidbody Rb;
            public ProceduralHumanoid Humanoid;
            public string Name;
            public Vector3 HomePos;
            public float Health;
            public bool Defeated;
            public float HitCooldown;
            public float PunchCooldown;
            public float PendingPunchTimer;
            public float TalkCooldown;
            public Vector3 StumbleVel;
            public float FlankAngle;
        }

        private sealed class HangoutCrew
        {
            public int Index;
            public Vector3 Center;
            public bool Spawned;
            public bool Hostile;
            public bool Cleared;
            public float RespawnTimer;
            public float CleanupTimer;
            public float BanterTimer;
            public readonly List<CrewMember> Members = new List<CrewMember>(4);
        }

        private readonly List<HangoutCrew> _crews = new List<HangoutCrew>(Spots.Length);
        private float _spawnCheckTimer;

        private static bool IsEn => LocalizationService.IsEnglish;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            for (int i = 0; i < Spots.Length; i++)
            {
                _crews.Add(new HangoutCrew
                {
                    Index = i,
                    Center = Spots[i].Anchor,
                    BanterTimer = 4f + (i % 4) * 2.5f
                });
            }
            EnsureNearbyCrewsSpawned();
        }

        private void OnDestroy()
        {
            for (int c = 0; c < _crews.Count; c++)
            {
                DestroyCrewMembers(_crews[c]);
            }
            _crews.Clear();
            if (Instance == this) Instance = null;
        }

        private void DestroyCrewMembers(HangoutCrew crew)
        {
            for (int i = 0; i < crew.Members.Count; i++)
            {
                if (crew.Members[i]?.Root != null) Destroy(crew.Members[i].Root);
            }
            crew.Members.Clear();
            crew.Spawned = false;
            crew.Hostile = false;
        }

        private void EnsureNearbyCrewsSpawned()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            ProceduralHumanoid template = mode?.FootController?.Humanoid;
            if (mode == null || template == null) return;
            Vector3 pPos = mode.ActiveWorldPosition;

            for (int i = 0; i < _crews.Count; i++)
            {
                HangoutCrew crew = _crews[i];
                if (crew.Spawned || crew.Cleared) continue;
                Vector3 d = pPos - Spots[i].Anchor;
                d.y = 0f;
                if (d.sqrMagnitude <= 145f * 145f)
                {
                    SpawnCrew(crew, template);
                }
            }
        }

        private void SpawnCrew(HangoutCrew crew, ProceduralHumanoid template)
        {
            CrewSpotDef def = Spots[crew.Index];
            Vector3 center = FindClearHangoutCenter(def.Anchor);
            crew.Center = center;
            crew.Members.Clear();
            crew.Hostile = false;
            crew.Cleared = false;
            crew.CleanupTimer = 0f;

            for (int k = 0; k < def.Size; k++)
            {
                float angle = (k / (float)def.Size) * Mathf.PI * 2f + 0.35f;
                float radius = def.Size >= 4 ? 1.65f : 1.45f;
                Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (NpcSmartNavigation.IsInsideSportsCourt(candidate, 0.65f))
                {
                    candidate = NpcSmartNavigation.PushOutOfSportsCourt(candidate, 0.95f);
                }
                candidate = SnapToWalkableGround(candidate, center.y);

                // Natural everyday varied street clothing (no color-coded arcade uniforms!)
                Color[] naturalPalette =
                {
                    new Color(0.18f, 0.19f, 0.22f),
                    new Color(0.24f, 0.22f, 0.19f),
                    new Color(0.16f, 0.22f, 0.28f),
                    new Color(0.22f, 0.24f, 0.20f)
                };
                Color jacket = Color.Lerp(naturalPalette[(crew.Index + k) % naturalPalette.Length], def.JacketColor, 0.15f);
                Color pants = new Color(0.10f, 0.11f, 0.14f);
                Color hair = RealisticCharacterFactory.DiverseHairPalette[(crew.Index + k) % RealisticCharacterFactory.DiverseHairPalette.Length];
                Color skin = RealisticCharacterFactory.DiverseSkinPalette[(crew.Index * 2 + k) % RealisticCharacterFactory.DiverseSkinPalette.Length];

                ProceduralHumanoid hum = RealisticCharacterFactory.BuildCharacter(
                    transform, CharacterArchetype.CasualMale, template, jacket, pants, hair, skin,
                    height: 1.75f + (k % 3) * 0.02f,
                    leatherCoat: false,
                    goldAccents: false);
                if (hum == null) hum = ProceduralHumanoid.CloneVisible(template, transform);
                string memberName = MemberNames[(crew.Index * 3 + k) % MemberNames.Length];
                hum.name = $"Hangout_{def.Id}_{k}_{memberName}";
                hum.transform.position = candidate;
                Vector3 faceInward = center - candidate;
                faceInward.y = 0f;
                if (faceInward.sqrMagnitude > 0.01f) hum.transform.rotation = Quaternion.LookRotation(faceInward.normalized, Vector3.up);
                hum.SetAutoRandomWave(false);

                Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);
                CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.32f;
                cap.height = 1.78f;
                cap.center = new Vector3(0f, 0.89f, 0f);
                Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

                crew.Members.Add(new CrewMember
                {
                    Root = hum.gameObject,
                    Rb = rb,
                    Humanoid = hum,
                    Name = memberName,
                    HomePos = candidate,
                    Health = k == 0 ? 90f : 75f,
                    PunchCooldown = 0.6f + k * 0.28f,
                    TalkCooldown = 0.8f + k * 1.4f,
                    FlankAngle = angle
                });
            }
            crew.Spawned = true;
        }

        private static Vector3 FindClearHangoutCenter(Vector3 origin)
        {
            if (IsSpotClear(origin, out Vector3 best)) return best;
            for (int ring = 1; ring <= 4; ring++)
            {
                float r = ring * 3.5f;
                for (int s = 0; s < 10; s++)
                {
                    float a = (s / 10f) * Mathf.PI * 2f;
                    Vector3 c = origin + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (IsSpotClear(c, out Vector3 found)) return found;
                }
            }
            return SnapToWalkableGround(origin, 0.08f);
        }

        private static bool IsSpotClear(Vector3 pt, out Vector3 grounded)
        {
            grounded = pt;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(pt.x, 12f, pt.z), Vector3.down, 24f, ~0, QueryTriggerInteraction.Ignore);
            float groundY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null) continue;
                if (hits[i].normal.y < 0.88f) continue;
                float y = hits[i].point.y;
                if (y < -0.15f || y > 1.8f) continue;
                string n = col.gameObject.name;
                if (n.IndexOf("Seabed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Roof", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (y > groundY) groundY = y;
            }
            if (float.IsNegativeInfinity(groundY)) return false;
            Vector3 candidate = new Vector3(pt.x, Mathf.Max(0.05f, groundY), pt.z);
            if (WaterZone.TrySampleWater(candidate + Vector3.up * 0.2f, out _, out _)) return false;
            // Never place 3-4 person hangout circles inside vehicle lanes, road intersections, or any sports pitch/court!
            if (NpcSmartNavigation.IsOnVehicleRoadway(candidate, out _, out _, extraMargin: 2.35f)) return false;
            if (NpcSmartNavigation.IsInsideSportsCourt(candidate, extraMargin: 2.25f)) return false;
            Collider[] overlap = Physics.OverlapBox(candidate + Vector3.up * 1.1f, new Vector3(2.1f, 0.85f, 2.1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlap.Length; i++)
            {
                if (overlap[i] == null || overlap[i].isTrigger) continue;
                if (overlap[i].bounds.max.y > candidate.y + 0.5f && overlap[i].bounds.min.y < candidate.y + 1.9f)
                    return false;
            }
            grounded = candidate;
            return true;
        }

        private static Vector3 SnapToWalkableGround(Vector3 pt, float fallbackY)
        {
            if (Physics.Raycast(new Vector3(pt.x, 8f, pt.z), Vector3.down, out RaycastHit hit, 16f, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.75f && hit.point.y >= -0.1f && hit.point.y <= 2.2f)
            {
                return new Vector3(pt.x, Mathf.Max(0.04f, hit.point.y), pt.z);
            }
            return new Vector3(pt.x, Mathf.Max(0.04f, fallbackY), pt.z);
        }

        public bool TryReceivePlayerPunch(Vector3 strikeCenter, float radius, Vector3 attackerPos, Vector3 punchDir, int comboStep)
        {
            HangoutCrew hitCrew = null;
            CrewMember hitMember = null;
            float maxR = radius + 0.65f;
            float bestSq = maxR * maxR;

            for (int c = 0; c < _crews.Count; c++)
            {
                HangoutCrew crew = _crews[c];
                if (!crew.Spawned || crew.Cleared) continue;
                for (int i = 0; i < crew.Members.Count; i++)
                {
                    CrewMember m = crew.Members[i];
                    if (m == null || m.Root == null || m.Defeated || m.HitCooldown > 0f) continue;
                    Vector3 d = (m.Root.transform.position + Vector3.up * 1.0f) - strikeCenter;
                    if (Mathf.Abs(d.y) > 2.0f) continue;
                    float sq = d.sqrMagnitude;
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        hitCrew = crew;
                        hitMember = m;
                    }
                }
            }

            if (hitMember == null || hitCrew == null) return false;

            if (!hitCrew.Hostile)
            {
                TriggerCrewAggro(hitCrew, hitMember);
            }

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f) knockDir = hitMember.Root.transform.position - attackerPos;
            knockDir.y = 0f;
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            float dmg = comboStep >= 2 ? 48f : (comboStep == 1 ? 35f : 28f);
            hitMember.Health = Mathf.Max(0f, hitMember.Health - dmg);

            if (hitMember.Health <= 0f)
            {
                KnockOutMember(hitCrew, hitMember, knockDir);
            }
            else
            {
                hitMember.HitCooldown = 0.22f;
                hitMember.StumbleVel = knockDir * 3.5f;
                hitMember.Humanoid?.PlayHitReact();
                VisualEffectsManager.SpawnFloatingText(
                    hitMember.Root.transform.position + Vector3.up * 1.6f,
                    $"-{Mathf.RoundToInt(dmg)}", new Color(1.0f, 0.45f, 0.18f), 0.9f, 0.6f);
            }
            return true;
        }

        private void TriggerCrewAggro(HangoutCrew crew, CrewMember provoked)
        {
            crew.Hostile = true;
            bool en = IsEn;
            CrewSpotDef def = Spots[crew.Index];
            int lineIdx = Random.Range(0, AggroLinesTr.Length);
            int shouted = 0;

            for (int i = 0; i < crew.Members.Count; i++)
            {
                CrewMember m = crew.Members[i];
                if (m == null || m.Root == null || m.Defeated) continue;
                m.Humanoid?.SetTalking(false);
                if (shouted < 2 && (m == provoked || shouted == 0))
                {
                    string line = en
                        ? AggroLinesEn[(lineIdx + shouted) % AggroLinesEn.Length]
                        : AggroLinesTr[(lineIdx + shouted) % AggroLinesTr.Length];
                    NpcSpeechBubbleManager.Say(m.Root.transform, m.Name, line, 2.8f, NpcBubbleMood.Alert, 1.9f);
                    shouted++;
                }
            }

            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"👊 {def.NameEn} ({crew.Members.Count} locals) jumped in to fight you! (X: Roll)"
                : $"👊 {def.NameTr} ({crew.Members.Count} kişi) arkadaşı için sana daldı! (X: Takla)");
        }

        private void KnockOutMember(HangoutCrew crew, CrewMember m, Vector3 knockDir)
        {
            m.Defeated = true;
            m.PendingPunchTimer = 0f;
            m.StumbleVel = knockDir * 7.2f;
            m.Root.transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);
            m.Humanoid?.PlayKnockdown(20f);

            SaveManager.Instance?.AddMoney(20);
            bool en = IsEn;
            VisualEffectsManager.SpawnFloatingText(
                m.Root.transform.position + Vector3.up * 1.7f,
                en ? "💫 KO! +20 ₺" : "💫 BAYILDI! +20 ₺",
                new Color(1.0f, 0.86f, 0.22f), 1.1f, 1.2f);
            GameFeelAudio.SpawnBurst(m.Root.transform.position + Vector3.up * 1.25f, new Color(1f, 0.82f, 0.22f), 12, 0.6f);
            GameFeelAudio.TriggerHitstop(0.055f, 0.2f);

            int alive = 0;
            for (int i = 0; i < crew.Members.Count; i++)
            {
                if (crew.Members[i] != null && !crew.Members[i].Defeated) alive++;
            }
            if (alive == 0)
            {
                CrewSpotDef def = Spots[crew.Index];
                crew.Hostile = false;
                crew.Cleared = true;
                crew.CleanupTimer = 4.2f;
                crew.RespawnTimer = 95f;
                SaveManager.Instance?.AddMoney(def.ClearBonusTl);
                NeighborhoodReputation.AddReputation(18);
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"🏆 Defeated the whole {def.NameEn}! Bonus +{def.ClearBonusTl} ₺ & +18 Rep!"
                    : $"🏆 Tüm {def.NameTr} yenildi! Bonus +{def.ClearBonusTl} ₺ & +18 Saygınlık!");
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            _spawnCheckTimer -= dt;
            if (_spawnCheckTimer <= 0f)
            {
                _spawnCheckTimer = 1.5f;
                EnsureNearbyCrewsSpawned();
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked || MainMenuController.IsMenuActive) return;

            Vector3 pPos = mode.ActiveWorldPosition;
            bool inCar = mode.IsDriving && mode.CurrentVehicle != null;
            float carSpeed = inCar ? mode.CurrentVehicle.SpeedKmh : 0f;

            for (int c = 0; c < _crews.Count; c++)
            {
                HangoutCrew crew = _crews[c];
                if (crew.Cleared)
                {
                    if (crew.CleanupTimer > 0f)
                    {
                        crew.CleanupTimer -= dt;
                        if (crew.CleanupTimer <= 0f) DestroyCrewMembers(crew);
                    }
                    else
                    {
                        crew.RespawnTimer -= dt;
                        if (crew.RespawnTimer <= 0f) crew.Cleared = false;
                    }
                    continue;
                }
                if (!crew.Spawned) continue;

                Vector3 crewDelta = pPos - crew.Center;
                crewDelta.y = 0f;
                float crewDistSq = crewDelta.sqrMagnitude;

                if (crew.Hostile && crewDistSq > 65f * 65f)
                {
                    crew.Hostile = false;
                    for (int i = 0; i < crew.Members.Count; i++)
                    {
                        CrewMember m = crew.Members[i];
                        if (m != null && !m.Defeated) m.PendingPunchTimer = 0f;
                    }
                }

                // Deactivate far idle crews for GPU skinning & Animator CPU savings across the island
                if (!crew.Hostile && crewDistSq > 56f * 56f)
                {
                    for (int i = 0; i < crew.Members.Count; i++)
                    {
                        CrewMember m = crew.Members[i];
                        if (m != null && m.Root != null && m.Root.activeSelf) m.Root.SetActive(false);
                    }
                    continue;
                }
                for (int i = 0; i < crew.Members.Count; i++)
                {
                    CrewMember m = crew.Members[i];
                    if (m != null && m.Root != null && !m.Root.activeSelf) m.Root.SetActive(true);
                }

                // Pick up to 2 closest living members as active attackers; extra members circle menacingly on flanks!
                int attackerA = -1, attackerB = -1;
                float distA = float.MaxValue, distB = float.MaxValue;
                if (crew.Hostile)
                {
                    for (int i = 0; i < crew.Members.Count; i++)
                    {
                        CrewMember m = crew.Members[i];
                        if (m == null || m.Root == null || m.Defeated) continue;
                        Vector3 d = pPos - m.Root.transform.position;
                        d.y = 0f;
                        float ds = d.sqrMagnitude;
                        if (ds < distA)
                        {
                            distB = distA; attackerB = attackerA;
                            distA = ds; attackerA = i;
                        }
                        else if (ds < distB)
                        {
                            distB = ds; attackerB = i;
                        }
                    }
                }

                // Organic street crew conversation when player approaches within 16m
                if (!crew.Hostile && crewDistSq < 16f * 16f)
                {
                    crew.BanterTimer -= dt;
                    if (crew.BanterTimer <= 0f)
                    {
                        crew.BanterTimer = Random.Range(4.2f, 7.5f);
                        CrewMember speaker = crew.Members[Random.Range(0, crew.Members.Count)];
                        if (speaker != null && speaker.Root != null && !speaker.Defeated)
                        {
                            string line = IsEn
                                ? IdleBanterEn[Random.Range(0, IdleBanterEn.Length)]
                                : IdleBanterTr[Random.Range(0, IdleBanterTr.Length)];
                            speaker.Humanoid?.SetTalking(true, 2.4f);
                            NpcSpeechBubbleManager.Say(speaker.Root.transform, speaker.Name, line, 3.0f, NpcBubbleMood.Friendly, 1.88f);
                        }
                    }
                }

                for (int i = 0; i < crew.Members.Count; i++)
                {
                    CrewMember m = crew.Members[i];
                    if (m == null || m.Root == null) continue;
                    Transform tr = m.Root.transform;

                    if (m.StumbleVel.sqrMagnitude > 0.02f)
                    {
                        Vector3 dRef = tr.forward;
                        NpcSmartNavigation.MoveActorSafely(tr, m.Rb, m.StumbleVel * dt, ref dRef, false, 0.30f, urgent: true);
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

                    // Car ram provocation knocks member out and instantly aggroes the rest of the crew!
                    if (inCar && carSpeed >= 18f && dist < 2.65f && vertGap < 2.0f)
                    {
                        if (!crew.Hostile) TriggerCrewAggro(crew, m);
                        Vector3 ramDir = dist > 0.05f ? -toP / dist : tr.forward;
                        KnockOutMember(crew, m, ramDir);
                        continue;
                    }

                    if (!crew.Hostile)
                    {
                        // Walk calmly back to hangout circle if drifted
                        Vector3 toHome = m.HomePos - tr.position;
                        toHome.y = 0f;
                        if (toHome.sqrMagnitude > 0.28f)
                        {
                            Vector3 hDir = toHome.normalized;
                            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(hDir, Vector3.up), 1f - Mathf.Exp(-7f * dt));
                            Vector3 pRef = hDir;
                            NpcSmartNavigation.MoveActorSafely(tr, m.Rb, hDir * (1.8f * dt), ref pRef, false, 0.30f);
                            m.Humanoid?.SetLocomotion(1.8f, true, 0f, hDir);
                        }
                        else
                        {
                            m.Humanoid?.SetLocomotion(0f, true, 0f);
                            Vector3 lookTarget = crew.Center - tr.position;
                            lookTarget.y = 0f;
                            if (lookTarget.sqrMagnitude > 0.02f)
                            {
                                tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(lookTarget.normalized, Vector3.up), 1f - Mathf.Exp(-5f * dt));
                            }
                            m.TalkCooldown -= dt;
                            if (m.TalkCooldown <= 0f)
                            {
                                m.TalkCooldown = Random.Range(3.2f, 6.4f);
                                m.Humanoid?.SetTalking(true, Random.Range(1.8f, 3.0f));
                            }
                        }
                        continue;
                    }

                    // Active Group Brawl AI
                    if (vertGap > 4.5f)
                    {
                        m.Humanoid?.SetLocomotion(0f, true, 0f);
                        continue;
                    }

                    Vector3 dirToP = dist > 0.05f ? toP / dist : tr.forward;
                    tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(dirToP, Vector3.up), 1f - Mathf.Exp(-11f * dt));

                    if (m.PendingPunchTimer > 0f)
                    {
                        m.PendingPunchTimer -= dt;
                        m.Humanoid?.SetLocomotion(0f, true, 0f);
                        if (m.PendingPunchTimer <= 0f && dist <= 2.05f && !inCar)
                        {
                            PlayerNeedsController.Instance?.TakeDamage(9f, tr.position, m.Name, heavyHit: false);
                        }
                        continue;
                    }

                    bool isPrimaryAttacker = (i == attackerA || i == attackerB);
                    if (isPrimaryAttacker)
                    {
                        if (dist > 1.50f)
                        {
                            float chaseSpd = 3.85f + (i == attackerA ? 0.2f : 0f);
                            Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(tr, dirToP, 1.8f, 0.30f, avoidPlayer: false);
                            Vector3 pRef = steer;
                            NpcSmartNavigation.MoveActorSafely(tr, m.Rb, steer * (chaseSpd * dt), ref pRef, false, 0.30f, urgent: true);
                            m.Humanoid?.SetLocomotion(chaseSpd, true, 0f, steer);
                        }
                        else
                        {
                            m.Humanoid?.SetLocomotion(0f, true, 0f);
                            if (m.PunchCooldown <= 0f && !inCar)
                            {
                                m.PunchCooldown = Random.Range(1.25f, 1.70f);
                                m.PendingPunchTimer = 0.25f;
                                m.Humanoid?.PlayPunch();
                            }
                        }
                    }
                    else
                    {
                        // Extra crew members circle menacingly on flanks awaiting their turn!
                        m.FlankAngle += dt * 0.85f * (i % 2 == 0 ? 1f : -1f);
                        Vector3 flankGoal = pPos + new Vector3(Mathf.Cos(m.FlankAngle) * 3.1f, 0f, Mathf.Sin(m.FlankAngle) * 3.1f);
                        Vector3 toFlank = flankGoal - tr.position;
                        toFlank.y = 0f;
                        if (toFlank.sqrMagnitude > 0.30f)
                        {
                            Vector3 fDir = toFlank.normalized;
                            float fSpd = 2.65f;
                            Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(tr, fDir, 1.6f, 0.30f, avoidPlayer: true);
                            Vector3 pRef = steer;
                            NpcSmartNavigation.MoveActorSafely(tr, m.Rb, steer * (fSpd * dt), ref pRef, false, 0.30f, urgent: true);
                            m.Humanoid?.SetLocomotion(fSpd, true, 0f, steer);
                        }
                        else
                        {
                            m.Humanoid?.SetLocomotion(0f, true, 0f);
                        }
                    }
                }
            }
        }
    }
}
