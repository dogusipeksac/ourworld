using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public enum TacticalTeam
    {
        Blue = 0, // Player + 3 Ally Bots
        Red = 1   // 4 Enemy Bots
    }

    public enum TacticalLaneRole
    {
        ALane = 0,
        Mid = 1,
        BLane = 2,
        Flank = 3
    }

    /// <summary>
    /// 4v4 CS-style tactical bot supporting Blue (ally) & Red (enemy) squads:
    /// climbs Site A ramps, uses all 6 CS weapons, respects Smoke Cloud LOS blocking,
    /// reacts to Flashbang blinding & HE splash damage, plants/defuses C4, and sends ally radio callouts.
    /// </summary>
    public sealed class TacticalBot : MonoBehaviour
    {
        private enum AiState { Advance, Engage, Search, DefuseBomb, PlantBomb, Dead }

        private TacticalArenaMatch _match;
        private ProceduralHumanoid _hum;
        private CapsuleCollider _col;
        private GameObject _gun;
        private Transform _muzzle;
        private GameObject _muzzleFlash;
        private float _flashTimer;
        private Transform _allyBadge;
        private TextMesh _allyLabel;

        private TacticalTeam _team;
        private TacticalLaneRole _role;
        private TacticalWeaponId _weapon;
        private AiState _state = AiState.Advance;

        private float _health = 125f;
        private bool _hasArmor;
        private bool _hasHelmet;
        private List<int> _path = new List<int>();
        private int _pathIdx;
        private float _repathTimer;

        private float _reaction;
        private int _burstLeft;
        private float _shotTimer;
        private float _burstPause;
        private float _searchTimer;
        private Vector3 _lastSeenWorld;
        private float _strafeDir = 1f;
        private float _strafeTimer;
        private float _sightTimer;
        private float _moveSpeed;
        private float _spottedTimer;
        private float _fireRevealTimer;
        private float _blindTimer;
        private float _runBlend;
        private float _radioCooldown;
        private bool _hasRetargeter;
        private bool _engageCrouch;
        private float _botRecoil;
        private float _flinchTimer;
        private int _magLeft;
        private float _reloadTimer;
        private float _reloadDuration;
        private int _actionKind;
        private float _actionTimer;
        private float _actionDuration;
        private float _evadeCoverTimer;
        private float _peekTimer;
        private bool _peekJiggleBack;
        private bool _hasTacticalUtility;
        private TacticalGrenadeType _utilityType;
        private float _utilityCooldown;
        private float _botStepAccum;
        private float _preAimTimer;
        private int _burstFiredInSeq;

        private bool _targetIsPlayer;
        private TacticalBot _targetBot;
        private bool _hasSight;
        private int _visibleHostileCount;

        private float _objectiveTimer;
        private string _objectiveSite;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        public TacticalTeam Team => _team;
        public TacticalLaneRole Role => _role;
        public TacticalWeaponId Weapon => _weapon;
        public bool IsBombCarrier { get; set; }
        public bool Alive => _state != AiState.Dead;
        public bool IsBlinded => _blindTimer > 0f && Alive;
        public bool IsCrouching { get; private set; }
        public float Health => _health;
        public string DisplayName { get; private set; }
        public int RosterIndex { get; private set; }
        public bool IsDefusing => _state == AiState.DefuseBomb && Alive;
        public bool IsPlanting => _state == AiState.PlantBomb && Alive;
        public float ObjectiveProgress01 => _state == AiState.DefuseBomb
            ? Mathf.Clamp01(_objectiveTimer / TacticalArenaMatch.DefuseDuration)
            : (_state == AiState.PlantBomb ? Mathf.Clamp01(_objectiveTimer / TacticalArenaMatch.PlantDuration) : 0f);
        public bool IsRadarVisible => _team == TacticalTeam.Blue || _spottedTimer > 0f || _fireRevealTimer > 0f;
        public Vector3 ChestWorld => transform.position + Vector3.up * (IsCrouching ? 0.96f : 1.28f);
        public Vector3 EyeWorld => transform.position + Vector3.up * (IsCrouching ? 1.18f : 1.54f);

        public static TacticalBot Spawn(
            TacticalArenaMatch match,
            int rosterIndex,
            string displayName,
            TacticalTeam team,
            TacticalLaneRole role,
            Vector3 worldPos,
            Quaternion worldRot,
            TacticalWeaponId weapon,
            bool armor,
            bool helmet)
        {
            GameObject root = new GameObject($"TacticalBot_{team}_{displayName}");
            root.transform.SetParent(match.transform, true);
            root.transform.position = worldPos + Vector3.up * 0.02f;
            root.transform.rotation = worldRot;

            bool isBlue = team == TacticalTeam.Blue;
            Color shirt = isBlue
                ? new Color(0.11f, 0.34f + 0.04f * (rosterIndex % 3), 0.74f)
                : new Color(0.70f + 0.04f * (rosterIndex % 3), 0.14f, 0.12f);
            Color pants = isBlue
                ? new Color(0.13f, 0.17f, 0.24f)
                : new Color(0.20f, 0.16f, 0.16f);
            Color skin = (rosterIndex % 2 == 0)
                ? new Color(0.84f, 0.67f, 0.54f)
                : new Color(0.76f, 0.58f, 0.45f);

            ProceduralHumanoid hum = ProceduralHumanoid.Build(
                root.transform,
                TacticalArenaMap.Mat(skin),
                TacticalArenaMap.Mat(shirt),
                TacticalArenaMap.Mat(pants),
                TacticalArenaMap.Mat(new Color(0.10f, 0.10f, 0.11f)),
                TacticalArenaMap.Mat(new Color(0.12f, 0.09f, 0.07f)));
            hum.transform.localPosition = Vector3.zero;
            hum.transform.localRotation = Quaternion.identity;
            foreach (Collider c in hum.GetComponentsInChildren<Collider>(true)) Destroy(c);
            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, shirt, leatherCoat: false);

            TacticalBot bot = root.AddComponent<TacticalBot>();
            bot._match = match;
            bot._hum = hum;
            bot._team = team;
            bot._role = role;
            bot._weapon = weapon;
            bot._hasArmor = armor;
            bot._hasHelmet = helmet;
            bot.DisplayName = displayName;
            bot.RosterIndex = rosterIndex;

            bot._col = root.AddComponent<CapsuleCollider>();
            bot._col.radius = 0.36f;
            bot._col.height = 1.82f;
            bot._col.center = new Vector3(0f, 0.91f, 0f);

            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)weapon];
            bot._gun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(weapon, root.transform, def.Scale);
            bot._muzzle = bot._gun != null ? OurWorldModelLibrary.FindPart(bot._gun.transform, "Part_Muzzle") : null;
            bot._hasRetargeter = hum.GetComponentInChildren<MixamoPoseRetargeter>(true) != null;
            if (bot._gun != null)
            {
                foreach (Renderer r in bot._gun.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null)
                    {
                        r.enabled = true;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                WeaponSpec baseSpec = LiveShootingRange.Weapons[(int)def.VisualBase];
                hum.ActiveWeaponTransform = bot._gun.transform;
                hum.ActiveWeaponGripOffset = baseSpec.GripLocalOffset;
                hum.ActiveWeaponGripEuler = baseSpec.GripLocalEuler;
                hum.WeaponForegripForward = def.ForegripFwd;
            }

            bot._muzzleFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bot._muzzleFlash.GetComponent<Collider>());
            bot._muzzleFlash.name = "BotMuzzleFlash";
            bot._muzzleFlash.transform.SetParent(root.transform, false);
            bot._muzzleFlash.transform.localScale = Vector3.one * 0.10f;
            MeshRenderer fmr = bot._muzzleFlash.GetComponent<MeshRenderer>();
            if (fmr != null && match.TracerMaterial != null) fmr.sharedMaterial = match.TracerMaterial;
            bot._muzzleFlash.SetActive(false);

            if (isBlue)
            {
                bot.BuildAllyOverheadBadge(displayName);
            }
            bot.AttachTacticalOperatorGear(isBlue, armor, helmet);

            bot._moveSpeed = weapon == TacticalWeaponId.SniperAwp
                ? Random.Range(3.25f, 3.65f)
                : Random.Range(3.75f, 4.45f) * def.MoveSpeedMult;
            bot._magLeft = def.MagSize;
            bot._sightTimer = Random.Range(0.02f, 0.09f);
            bot._hasTacticalUtility = (rosterIndex != 3);
            bot._utilityType = (team == TacticalTeam.Red && rosterIndex == 4)
                ? TacticalGrenadeType.Smoke
                : ((rosterIndex % 3 == 0) ? TacticalGrenadeType.He
                    : ((rosterIndex % 3 == 1) ? TacticalGrenadeType.Flash : TacticalGrenadeType.Smoke));
            bot._utilityCooldown = Random.Range(3.0f, 5.8f);
            bot.PickInitialRolePath();
            return bot;
        }

        private void BuildAllyOverheadBadge(string displayName)
        {
            GameObject badge = new GameObject("AllyBadge");
            badge.transform.SetParent(transform, false);
            badge.transform.localPosition = new Vector3(0f, 2.08f, 0f);
            _allyBadge = badge.transform;

            _allyLabel = badge.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                _allyLabel.font = f;
                MeshRenderer mr = badge.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = f.material;
            }
            _allyLabel.text = "▼ " + displayName;
            _allyLabel.fontSize = 44;
            _allyLabel.characterSize = 0.048f;
            _allyLabel.anchor = TextAnchor.MiddleCenter;
            _allyLabel.alignment = TextAlignment.Center;
            _allyLabel.color = new Color(0.32f, 0.85f, 1.0f);
        }

        private void AttachTacticalOperatorGear(bool isBlue, bool hasArmor, bool hasHelmet)
        {
            if (_hum == null) return;
            // Sculpted Blender 5.3 CS2 Operator Ballistic Plate Carrier & FAST Helmet (exact 1:1 Mixamo fit, zero blocky cubes!)
            Color vestCol = isBlue ? new Color(0.09f, 0.22f, 0.38f) : new Color(0.24f, 0.13f, 0.11f);
            Color stripeCol = isBlue ? new Color(0.20f, 0.74f, 0.98f) : new Color(0.92f, 0.24f, 0.18f);

            Animator anim = _hum.GetComponentInChildren<Animator>(true);
            Transform mixChest = (anim != null && anim.isHuman)
                ? (anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest))
                : null;
            Transform chestParent = mixChest ?? _hum.SpinePivot ?? transform;
            float chestInv = 1f / Mathf.Max(0.005f, chestParent.lossyScale.y);
            Vector3 chestLocal = (mixChest != null ? new Vector3(0f, 0.02f, 0.010f) : new Vector3(0f, 0.16f, 0f)) * chestInv;

            GameObject vestFbx = OurWorldModelLibrary.InstantiateModel("OW_TacticalVest", chestParent, chestLocal, Quaternion.identity, Vector3.one * (0.95f * chestInv), removeColliders: true);
            if (vestFbx != null)
            {
                vestFbx.name = "CS2Gear_TacticalVest";
                OurWorldModelLibrary.TintMaterialByKeyword(vestFbx, "GearFabric", vestCol);
                OurWorldModelLibrary.TintMaterialByKeyword(vestFbx, "GearAccent", stripeCol);
            }

            Transform mixHead = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform headParent = mixHead ?? _hum.HeadPivot;
            if (hasHelmet && headParent != null)
            {
                float headInv = 1f / Mathf.Max(0.005f, headParent.lossyScale.y);
                Vector3 headLocal = (mixHead != null ? new Vector3(0f, 0.105f, -0.004f) : new Vector3(0f, 0.048f, -0.004f)) * headInv;
                GameObject helmFbx = OurWorldModelLibrary.InstantiateModel("OW_TacticalHelmet", headParent, headLocal, Quaternion.identity, Vector3.one * (0.93f * headInv), removeColliders: true);
                if (helmFbx != null)
                {
                    helmFbx.name = "CS2Gear_TacticalHelmet";
                    OurWorldModelLibrary.TintMaterialByKeyword(helmFbx, "GearFabric", vestCol);
                    OurWorldModelLibrary.TintMaterialByKeyword(helmFbx, "GearAccent", stripeCol);
                }
            }
        }

        private Vector3 LocalPos => _match.transform.InverseTransformPoint(transform.position);

        private void PickInitialRolePath()
        {
            float ms = TacticalArenaMap.MapScale;
            bool isAttacker = _match != null ? _match.IsTeamAttacking(_team) : (_team == TacticalTeam.Blue);
            // Attackers push from South (-Z) into Sites A/B (+Z); Defenders hold North/Mid (+Z..-Z)!
            float targetZ = (isAttacker ? 10f : 4f) * ms;
            float laneX = _role switch
            {
                TacticalLaneRole.ALane => -20f * ms,
                TacticalLaneRole.Mid => 0f,
                TacticalLaneRole.BLane => 20f * ms,
                _ => (Random.value < 0.5f ? -20f : 20f) * ms
            };
            if (_weapon == TacticalWeaponId.SniperAwp)
            {
                laneX = 0f;
                targetZ = (isAttacker ? -6f : 6f) * ms;
            }
            GoToLocal(new Vector3(laneX, 0f, targetZ));
        }

        private void PickPatrolTarget()
        {
            float ms = TacticalArenaMap.MapScale;
            float maxX = TacticalArenaMap.HalfWidth - 2.5f;
            float maxZ = TacticalArenaMap.HalfDepth - 2.5f;
            bool isAttacker = _match.IsTeamAttacking(_team);

            if (_match.BombPlanted)
            {
                Vector3 bombLocal = _match.BombLocalPos;
                if (!isAttacker)
                {
                    // Smart Retake & Defuse Cover: if a teammate (or Player!) is already defusing, hold protective perimeter!
                    if (_match.IsAnyTeamDefusing(_team, except: this))
                    {
                        float guardAngle = (RosterIndex * 105f + 35f) * Mathf.Deg2Rad;
                        float guardR = 4.2f;
                        Vector3 guardLocal = new Vector3(
                            Mathf.Clamp(bombLocal.x + Mathf.Cos(guardAngle) * guardR, -maxX, maxX),
                            0f,
                            Mathf.Clamp(bombLocal.z + Mathf.Sin(guardAngle) * guardR - 1.5f, -maxZ, maxZ));
                        GoToLocal(guardLocal);
                    }
                    else
                    {
                        GoToLocal(bombLocal);
                    }
                }
                else
                {
                    // Post-plant crossfire: spread around the site at distinct angles & clear blast radius in final 5.5s!
                    float crossAngle = (RosterIndex * 118f + 25f) * Mathf.Deg2Rad;
                    float holdR = _match.BombTimer < 5.8f ? 15.5f : 6.4f;
                    Vector3 holdLocal = new Vector3(
                        Mathf.Clamp(bombLocal.x + Mathf.Cos(crossAngle) * holdR, -maxX, maxX),
                        0f,
                        Mathf.Clamp(bombLocal.z + Mathf.Sin(crossAngle) * holdR, -maxZ, maxZ));
                    GoToLocal(holdLocal);
                }
                return;
            }

            // Defense rotate: if a defender teammate reported active contact recently, rotate toward that lane!
            if (!isAttacker && _match.TryGetRecentTeamContactLocal(_team, out Vector3 contactLocal))
            {
                Vector2 flankJitter = Random.insideUnitCircle * 3.5f;
                GoToLocal(new Vector3(
                    Mathf.Clamp(contactLocal.x + flankJitter.x, -maxX, maxX),
                    0f,
                    Mathf.Clamp(contactLocal.z + flankJitter.y, -maxZ, maxZ)));
                return;
            }

            if (isAttacker)
            {
                if (IsBombCarrier)
                {
                    // Dedicated C4 carrier pushes directly to Site A or Site B!
                    Vector3 siteGoal = (_role == TacticalLaneRole.BLane)
                        ? TacticalArenaMap.SiteBCenterLocal
                        : TacticalArenaMap.SiteACenterLocal;
                    GoToLocal(siteGoal);
                    return;
                }
                float x = _role == TacticalLaneRole.ALane ? -20f * ms : (_role == TacticalLaneRole.BLane ? 20f * ms : 0f);
                float z = (_role == TacticalLaneRole.Mid ? Random.Range(-2f, 9f) : (Random.value < 0.70f ? 10f : Random.Range(0f, 16f))) * ms;
                GoToLocal(new Vector3(x, 0f, z));
            }
            else
            {
                // Defender bots hold Site A, Mid Doors, and Site B angles, with occasional proactive flank peek!
                if (_team == TacticalTeam.Red && _match.PlayerAlive && _match.PlayerTransform != null && Random.value < 0.42f)
                {
                    Vector3 pLoc = _match.transform.InverseTransformPoint(_match.PlayerTransform.position);
                    Vector2 offset = Random.insideUnitCircle * 5.0f;
                    GoToLocal(new Vector3(Mathf.Clamp(pLoc.x + offset.x, -maxX, maxX), 0f, Mathf.Clamp(pLoc.z + offset.y, -maxZ, maxZ)));
                    return;
                }
                float[] xs = { -20f * ms, 0f, 20f * ms };
                float x = Random.value < 0.65f ? (_role == TacticalLaneRole.ALane ? -20f * ms : (_role == TacticalLaneRole.BLane ? 20f * ms : 0f)) : xs[Random.Range(0, xs.Length)];
                float z = Random.Range(-4f * ms, 12f * ms);
                GoToLocal(new Vector3(x, 0f, z));
            }
        }

        private void GoToLocal(Vector3 localGoal)
        {
            int a = TacticalArenaMap.NearestNode(LocalPos);
            int b = TacticalArenaMap.NearestNode(localGoal);
            _path = TacticalArenaMap.Path(a, b);
            _path.Insert(0, a);
            _pathIdx = 0;
        }

        public void MarkSpotted(float duration = 1.8f)
        {
            if (duration > _spottedTimer) _spottedTimer = duration;
        }

        public void ApplyFlashBlind(float duration)
        {
            if (!Alive) return;
            _blindTimer = Mathf.Max(_blindTimer, duration);
            _hasSight = false;
            _objectiveTimer = 0f;
            if (_state == AiState.Engage) _state = AiState.Search;
            _hum?.PlayHitReact();
        }

        public bool TakeDamage(float dmg, bool headshot, Vector3 fromWorld, TacticalBot attackerBot, bool fromPlayer, bool isExplosive = false)
        {
            if (!Alive) return false;

            if (headshot)
            {
                dmg *= _hasHelmet ? 2.1f : 4.0f;
            }
            else if (_hasArmor && !isExplosive)
            {
                dmg *= 0.62f;
            }

            _health -= dmg;
            _match.SyncBotHealth(this);

            if (_health <= 0f)
            {
                _health = 0f;
                Die(headshot, attackerBot, fromPlayer, isExplosive);
                return true;
            }

            if (_state == AiState.DefuseBomb || _state == AiState.PlantBomb)
            {
                _objectiveTimer = 0f;
            }
            _flinchTimer = headshot ? 0.24f : 0.14f;
            // Reposition behind cover when taking fire or dropping low on HP!
            if (_health < 62f || dmg >= 28f)
            {
                _evadeCoverTimer = Random.Range(0.70f, 1.25f);
                _engageCrouch = false;
                _strafeDir = ChooseCoverStrafeDir();
                if (_team == TacticalTeam.Blue && _radioCooldown <= 0f && _health < 45f)
                {
                    _radioCooldown = 11f;
                    _match.AddRadioCallout(DisplayName,
                        "Ateş altındayım, sipere çekiliyorum!",
                        "Taking heavy fire, pulling behind cover!");
                }
            }

            _lastSeenWorld = fromWorld;
            if (!_match.IsTeamAttacking(_team))
            {
                _match.ReportTeamContact(_team, fromWorld);
            }
            if (_state != AiState.Engage && _blindTimer <= 0f)
            {
                _state = AiState.Engage;
                _reaction = Random.Range(0.10f, 0.22f);
                _preAimTimer = 3.5f;
                if (fromPlayer && _team == TacticalTeam.Red)
                {
                    _targetIsPlayer = true;
                    _targetBot = null;
                }
                else if (attackerBot != null && attackerBot.Team != _team && attackerBot.Alive)
                {
                    _targetIsPlayer = false;
                    _targetBot = attackerBot;
                }
            }
            return false;
        }

        /// <summary>CS2 Trade-Frag awareness: when a nearby teammate is eliminated, immediately swing/pre-aim the killer!</summary>
        public void OnTeammateKilledNearby(Vector3 killerWorldPos)
        {
            if (!Alive || _blindTimer > 0f || _match == null) return;
            if (_state == AiState.PlantBomb || _state == AiState.DefuseBomb) return;
            float dist = Vector3.Distance(transform.position, killerWorldPos);
            if (dist > 28f) return;

            _lastSeenWorld = killerWorldPos;
            _preAimTimer = 4.2f;
            _sightTimer = 0f; // Re-scan LOS on the very next frame!
            if (_state == AiState.Advance)
            {
                _state = AiState.Search;
                _searchTimer = 4.0f;
                GoToLocal(_match.transform.InverseTransformPoint(killerWorldPos));
            }
        }

        private void Die(bool headshot, TacticalBot attackerBot, bool fromPlayer, bool isExplosive)
        {
            _state = AiState.Dead;
            _objectiveTimer = 0f;
            _engageCrouch = false;
            if (_col != null) _col.enabled = false;
            if (_allyBadge != null) _allyBadge.gameObject.SetActive(false);
            if (_muzzleFlash != null) _muzzleFlash.SetActive(false);
            if (_hum != null)
            {
                _hum.ActiveWeaponTransform = null;
                _hum.WeaponRunBlend = 0f;
                _hum.SetCrouch(false);
                _hum.SetWeaponAimPose(false, false, 0f, 0f, 0f);
                _hum.PlayKnockdown(99f);
            }
            if (_gun != null)
            {
                _match.RegisterDroppedWeapon(_gun, transform.position, transform.rotation, _weapon);
                _gun = null;
            }
            _match.OnBotKilled(this, headshot, attackerBot, fromPlayer, isExplosive);
            Destroy(gameObject, 5f);
        }

        private void Update()
        {
            if (_state == AiState.Dead || _match == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && _muzzleFlash != null) _muzzleFlash.SetActive(false);
            }
            if (_spottedTimer > 0f) _spottedTimer -= dt;
            if (_fireRevealTimer > 0f) _fireRevealTimer -= dt;
            if (_blindTimer > 0f) _blindTimer -= dt;
            if (_radioCooldown > 0f) _radioCooldown -= dt;
            if (_utilityCooldown > 0f) _utilityCooldown -= dt;
            if (_evadeCoverTimer > 0f) _evadeCoverTimer = Mathf.Max(0f, _evadeCoverTimer - dt);
            if (_flinchTimer > 0f) _flinchTimer = Mathf.Max(0f, _flinchTimer - dt);
            if (_preAimTimer > 0f) _preAimTimer = Mathf.Max(0f, _preAimTimer - dt);
            _botRecoil = Mathf.MoveTowards(_botRecoil, 0f, dt * 6.5f);
            if (_actionTimer > 0f)
            {
                _actionTimer = Mathf.Max(0f, _actionTimer - dt);
                if (_actionTimer <= 0f) _actionKind = 0;
            }
            if (_reloadTimer > 0f)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    _magLeft = TacticalWeaponCatalog.All[(int)_weapon].MagSize;
                    _engageCrouch = false; // Cleanly stand back up after reload completes!
                }
            }

            if (_allyBadge != null && Camera.main != null)
            {
                _allyBadge.rotation = Quaternion.LookRotation(_allyBadge.position - Camera.main.transform.position, Vector3.up);
                if (_allyLabel != null)
                {
                    _allyLabel.text = _blindTimer > 0f
                        ? $"▼ {DisplayName} [FLAŞ]"
                        : (_state == AiState.PlantBomb ? $"▼ {DisplayName} [C4]" : $"▼ {DisplayName}");
                }
            }

            if (_match.CurrentPhase != TacticalArenaMatch.Phase.Live)
            {
                Pose(0f, Vector3.zero, false, Vector3.zero);
                return;
            }

            // Blinded by Flashbang: stagger in place instead of moonwalking.
            if (_blindTimer > 0f)
            {
                Pose(0f, Vector3.zero, false, Vector3.zero);
                return;
            }

            _sightTimer -= dt;
            if (_sightTimer <= 0f)
            {
                _sightTimer = 0.09f;
                bool hadSightBefore = _hasSight;
                AcquireBestVisibleHostile();
                if (!hadSightBefore && _hasSight && _targetBot != null)
                {
                    if (!_match.IsTeamAttacking(_team))
                    {
                        _match.ReportTeamContact(_team, GetTargetWorldPos());
                    }
                    if (_team == TacticalTeam.Blue && _radioCooldown <= 0f)
                    {
                        _radioCooldown = 10.5f;
                        string zone = TacticalArenaMap.GetZoneCallout(_match.transform.InverseTransformPoint(_targetBot.transform.position), LocalizationService.IsEnglish);
                        if (_visibleHostileCount >= 2)
                        {
                            _match.AddRadioCallout(DisplayName,
                                $"{zone} tarafında {_visibleHostileCount} kişi!",
                                $"{_visibleHostileCount} enemies at {zone}!");
                        }
                        else
                        {
                            _match.AddRadioCallout(DisplayName,
                                $"{zone} bölgesinde temas!",
                                $"Contact at {zone}!");
                        }
                    }
                }
                else if (!hadSightBefore && _hasSight && _targetIsPlayer && !_match.IsTeamAttacking(_team))
                {
                    _match.ReportTeamContact(_team, GetTargetWorldPos());
                }
            }

            if (_state == AiState.Advance)
            {
                _repathTimer -= dt;
                if (_repathTimer <= 0f)
                {
                    _repathTimer = _match.BombPlanted ? 1.5f : 3.2f;
                    PickPatrolTarget();
                }
            }

            TryUseTacticalUtility();

            if (_hasSight)
            {
                _objectiveTimer = 0f;
                Vector3 tgtWorld = GetTargetWorldPos();
                _lastSeenWorld = tgtWorld;
                if (_state != AiState.Engage)
                {
                    _state = AiState.Engage;
                    bool preAimed = _preAimTimer > 0f;
                    _reaction = _targetIsPlayer
                        ? (preAimed ? Random.Range(0.12f, 0.22f) : Random.Range(0.18f, 0.34f))
                        : (preAimed ? Random.Range(0.09f, 0.16f) : Random.Range(0.14f, 0.26f));
                    _burstLeft = 0;
                    _burstFiredInSeq = 0;
                    _peekTimer = Random.Range(0.55f, 0.95f);
                    _peekJiggleBack = false;
                }
            }
            else
            {
                if (_state == AiState.Engage)
                {
                    _engageCrouch = false;
                    _state = AiState.Search;
                    _searchTimer = 4.5f;
                    GoToLocal(_match.transform.InverseTransformPoint(_lastSeenWorld));
                }

                bool isAttacker = _match.IsTeamAttacking(_team);
                if (!isAttacker && _match.BombPlanted && _state != AiState.DefuseBomb)
                {
                    float distToBomb = Vector3.Distance(transform.position, _match.BombWorldPos);
                    if (distToBomb < 2.3f && !_match.IsAnyTeamDefusing(_team, except: this))
                    {
                        _engageCrouch = false;
                        _state = AiState.DefuseBomb;
                        _objectiveTimer = 0f;
                        if (_team == TacticalTeam.Red)
                        {
                            _match.NotifyEnemyStartedDefusing(this);
                        }
                        else
                        {
                            _match.AddRadioCallout(DisplayName,
                                "C4 çözüyorum, beni koruyun!",
                                "Defusing C4, cover me!");
                        }
                    }
                }
                else if (isAttacker && !_match.BombPlanted && !_match.IsAnyTeamPlanting(_team, except: this) && _state != AiState.PlantBomb)
                {
                    string site = TacticalArenaMap.GetBombsiteAtLocal(LocalPos);
                    bool canPlantNow = !string.IsNullOrEmpty(site) && (IsBombCarrier ? _match.RoundElapsedLive > 7.5f : _match.RoundElapsedLive > 14f);
                    if (canPlantNow)
                    {
                        _engageCrouch = false;
                        _state = AiState.PlantBomb;
                        _objectiveSite = site;
                        _objectiveTimer = 0f;
                        if (_team == TacticalTeam.Blue)
                        {
                            _match.AddRadioCallout(DisplayName,
                                $"{site} bölgesine C4 kuruyorum, çapraz tutun!",
                                $"Planting C4 at Site {site}, hold crossfire!");
                        }
                    }
                }
            }

            switch (_state)
            {
                case AiState.Advance:
                    if (!FollowPath(dt))
                    {
                        if (!_match.IsTeamAttacking(_team) && _match.BombPlanted && !_match.IsAnyTeamDefusing(_team, except: this))
                        {
                            Vector3 toBomb = _match.BombWorldPos - transform.position;
                            toBomb.y = 0f;
                            if (toBomb.magnitude > 1.3f)
                            {
                                MoveTowardPoint(_match.BombWorldPos, dt);
                                break;
                            }
                        }
                        PickPatrolTarget();
                    }
                    break;

                case AiState.Search:
                    _searchTimer -= dt;
                    if (!FollowPath(dt) || _searchTimer <= 0f)
                    {
                        _engageCrouch = false;
                        _state = AiState.Advance;
                        PickPatrolTarget();
                    }
                    break;

                case AiState.Engage:
                    if (!IsCurrentTargetAlive())
                    {
                        _hasSight = false;
                        _engageCrouch = false;
                        _state = AiState.Advance;
                        PickPatrolTarget();
                        break;
                    }
                    Engage(dt);
                    break;

                case AiState.DefuseBomb:
                    if (!_match.BombPlanted)
                    {
                        _state = AiState.Advance;
                        PickPatrolTarget();
                        break;
                    }
                    FacePoint(_match.BombWorldPos, dt);
                    Pose(0f, Vector3.zero, false, _match.BombWorldPos, forceCrouch: true);
                    _objectiveTimer += dt;
                    if (_objectiveTimer >= TacticalArenaMatch.DefuseDuration)
                    {
                        _match.CompleteBotDefuse(this);
                        _state = AiState.Advance;
                    }
                    break;

                case AiState.PlantBomb:
                    if (_match.BombPlanted)
                    {
                        _state = AiState.Advance;
                        PickPatrolTarget();
                        break;
                    }
                    Pose(0f, Vector3.zero, false, transform.position + transform.forward, forceCrouch: true);
                    _objectiveTimer += dt;
                    if (_objectiveTimer >= TacticalArenaMatch.PlantDuration)
                    {
                        _match.CompletePlant(_objectiveSite, transform.position, DisplayName, byPlayer: false);
                        _state = AiState.Advance;
                        PickPatrolTarget();
                    }
                    break;
            }
        }

        private bool IsCurrentTargetAlive()
        {
            if (_targetIsPlayer) return _match.PlayerAlive;
            return _targetBot != null && _targetBot.Alive;
        }

        private Vector3 GetTargetWorldPos()
        {
            if (_targetIsPlayer) return _match.PlayerTransform != null ? _match.PlayerTransform.position : transform.position;
            return _targetBot != null ? _targetBot.transform.position : transform.position;
        }

        private Vector3 GetTargetChestWorld()
        {
            if (_targetIsPlayer) return _match.PlayerChest;
            return _targetBot != null ? _targetBot.ChestWorld : transform.position + Vector3.up * 1.3f;
        }

        private void AcquireBestVisibleHostile()
        {
            _hasSight = false;
            _targetIsPlayer = false;
            _targetBot = null;
            _visibleHostileCount = 0;

            float bestScore = float.MaxValue;

            if (_team == TacticalTeam.Red && _match.PlayerAlive)
            {
                if (HasLineOfSight(_match.PlayerChest, null, out float d))
                {
                    _visibleHostileCount++;
                    float score = d - (_match.Health < 45f ? 5f : 0f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        _hasSight = true;
                        _targetIsPlayer = true;
                    }
                }
            }

            IReadOnlyList<TacticalBot> allBots = _match.AllBots;
            for (int i = 0; i < allBots.Count; i++)
            {
                TacticalBot other = allBots[i];
                if (other == null || !other.Alive || other._team == _team) continue;
                if (HasLineOfSight(other.ChestWorld, other, out float d))
                {
                    _visibleHostileCount++;
                    float score = d
                        - (other.IsPlanting || other.IsDefusing ? 10f : 0f)
                        - (other.Health < 45f ? 4.5f : 0f);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        _hasSight = true;
                        _targetIsPlayer = false;
                        _targetBot = other;
                    }
                }
            }

            if (_team == TacticalTeam.Blue && _hasSight && _targetBot != null)
            {
                _targetBot.MarkSpotted(2.2f);
            }
        }

        private void TryUseTacticalUtility()
        {
            if (!_hasTacticalUtility || _utilityCooldown > 0f || _blindTimer > 0f || _reloadTimer > 0f) return;
            if (_state == AiState.PlantBomb || _state == AiState.DefuseBomb) return;

            // Defender retake Smoke cover on planted C4 or Blue/Red entry Flashbang during engagement!
            if (!_match.IsTeamAttacking(_team) && _match.BombPlanted && _utilityType == TacticalGrenadeType.Smoke)
            {
                float dBomb = Vector3.Distance(transform.position, _match.BombWorldPos);
                if (dBomb >= 5.5f && dBomb <= 17f)
                {
                    _hasTacticalUtility = false;
                    Vector3 aimDir = (_match.BombWorldPos - transform.position).normalized;
                    Vector3 origin = EyeWorld + aimDir * 0.55f;
                    Vector3 vel = aimDir * Mathf.Clamp(dBomb * 0.95f, 8f, 15.5f) + Vector3.up * 3.8f;
                    TacticalGrenadeProjectile.Throw(_match, TacticalGrenadeType.Smoke, origin, vel, transform);
                    _hum?.PlayGrenadeLob();
                    return;
                }
            }

            // Throw HE grenade at last-seen cover when target ducks behind a wall during Search!
            if (_utilityType == TacticalGrenadeType.He && _state == AiState.Search && _searchTimer > 1.8f && _lastSeenWorld.sqrMagnitude > 0.5f)
            {
                float dLast = Vector3.Distance(transform.position, _lastSeenWorld);
                if (dLast >= 7.5f && dLast <= 21f)
                {
                    _hasTacticalUtility = false;
                    Vector3 aimDir = (_lastSeenWorld + Vector3.up * 0.8f - EyeWorld).normalized;
                    Vector3 origin = EyeWorld + aimDir * 0.55f;
                    Vector3 vel = aimDir * Mathf.Clamp(dLast * 0.94f, 9.5f, 16.5f) + Vector3.up * 3.8f;
                    TacticalGrenadeProjectile.Throw(_match, TacticalGrenadeType.He, origin, vel, transform);
                    _hum?.PlayGrenadeLob();
                    if (_team == TacticalTeam.Blue)
                        _match.AddRadioCallout(DisplayName, "Siper arkasına HE atıyorum!", "Fragging behind cover!");
                    return;
                }
            }

            if (_hasSight && _state == AiState.Engage)
            {
                Vector3 tgt = GetTargetChestWorld();
                float d = Vector3.Distance(transform.position, tgt);
                if (d >= 8.5f && d <= 23f && Random.value < 0.48f)
                {
                    _hasTacticalUtility = false;
                    Vector3 aimDir = (tgt - EyeWorld).normalized;
                    Vector3 origin = EyeWorld + aimDir * 0.55f;
                    Vector3 vel = aimDir * Mathf.Clamp(d * 0.92f, 10f, 16.5f) + Vector3.up * 3.4f;
                    TacticalGrenadeProjectile.Throw(_match, _utilityType, origin, vel, transform);
                    _hum?.PlayGrenadeLob();
                    if (_team == TacticalTeam.Blue)
                    {
                        if (_utilityType == TacticalGrenadeType.Flash)
                            _match.AddRadioCallout(DisplayName, "Flash atıyorum!", "Throwing flashbang!");
                        else if (_utilityType == TacticalGrenadeType.He)
                            _match.AddRadioCallout(DisplayName, "El bombası gidiyor!", "Fire in the hole!");
                        else
                            _match.AddRadioCallout(DisplayName, "Sis atıyorum, ilerleyin!", "Smoking angle, push up!");
                    }
                }
                else
                {
                    _utilityCooldown = 2.0f;
                }
            }
        }

        private bool HitsSolidWorldObstacle(Vector3 origin, Vector3 dir, float dist)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i].collider;
                if (c == null) continue;
                if (c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<TacticalBot>() != null) continue;
                if (_match.PlayerTransform != null && c.transform.IsChildOf(_match.PlayerTransform)) continue;
                return true;
            }
            return false;
        }

        private Vector3 ComputeBotSeparation()
        {
            Vector3 push = Vector3.zero;
            IReadOnlyList<TacticalBot> all = _match.AllBots;
            Vector3 myPos = transform.position;
            for (int i = 0; i < all.Count; i++)
            {
                TacticalBot other = all[i];
                if (other == null || other == this || !other.Alive) continue;
                Vector3 diff = myPos - other.transform.position;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq > 0.0001f && dSq < 1.56f) // < 1.25m separation bubble for clean doorway/ramp passage!
                {
                    float d = Mathf.Sqrt(dSq);
                    push += (diff / d) * ((1.25f - d) / 1.25f);
                }
            }
            if (_match.PlayerAlive && _match.PlayerTransform != null)
            {
                Vector3 pDiff = myPos - _match.PlayerTransform.position;
                pDiff.y = 0f;
                float pSq = pDiff.sqrMagnitude;
                if (pSq > 0.0001f && pSq < 1.21f)
                {
                    float d = Mathf.Sqrt(pSq);
                    push += (pDiff / d) * ((1.10f - d) / 1.10f);
                }
            }
            return push;
        }

        private float ChooseCoverStrafeDir()
        {
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            bool rightCoverNear = HitsSolidWorldObstacle(origin, transform.right, 3.2f) && !HitsSolidWorldObstacle(origin, transform.right, 0.85f);
            bool leftCoverNear = HitsSolidWorldObstacle(origin, -transform.right, 3.2f) && !HitsSolidWorldObstacle(origin, -transform.right, 0.85f);
            if (rightCoverNear && !leftCoverNear) return 1f;
            if (leftCoverNear && !rightCoverNear) return -1f;
            return Random.value < 0.5f ? -1f : 1f;
        }

        private bool HasLineOfSight(Vector3 targetChest, TacticalBot targetBot, out float dist)
        {
            Vector3 eye = EyeWorld;
            Vector3 d = targetChest - eye;
            dist = d.magnitude;
            if (dist < 0.2f || dist > 72f) return false;

            // Active Smoke Clouds block bot vision like real CS:GO!
            if (TacticalSmokeCloud.BlocksLineOfSight(eye, targetChest)) return false;

            int n = Physics.RaycastNonAlloc(eye, d / dist, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i].collider;
                if (c == null) continue;
                if (c.transform.IsChildOf(transform)) continue;
                if (targetBot != null && c.transform.IsChildOf(targetBot.transform)) continue;
                if (targetBot == null && _match.PlayerTransform != null && c.transform.IsChildOf(_match.PlayerTransform)) continue;
                if (c.GetComponentInParent<TacticalBot>() != null) continue;
                return false;
            }
            return true;
        }

        private bool FollowPath(float dt)
        {
            if (_path == null || _pathIdx >= _path.Count)
            {
                Pose(0f, Vector3.zero, false, Vector3.zero);
                return false;
            }
            Vector3 target = _match.transform.TransformPoint(TacticalArenaMap.Nodes[_path[_pathIdx]]);
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.6f)
            {
                _pathIdx++;
                return _pathIdx < _path.Count;
            }
            MoveTowardPoint(target, dt);
            return true;
        }

        private void MoveTowardPoint(Vector3 worldPoint, float dt)
        {
            Vector3 to = worldPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            Vector3 dir = to.normalized;
            // Blend gentle lateral separation so bots never jam together in Mid Doors or ramps!
            Vector3 sep = ComputeBotSeparation();
            if (sep.sqrMagnitude > 0.001f)
            {
                dir = (dir + sep * 0.72f).normalized;
            }
            Vector3 rayOrigin = transform.position + Vector3.up * 0.9f;
            // Slide gently around world cover (ignoring other bot capsules!)
            if (HitsSolidWorldObstacle(rayOrigin, dir, 0.95f))
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                if (!HitsSolidWorldObstacle(rayOrigin, (dir + side).normalized, 1.05f))
                    dir = (dir + side).normalized;
                else if (!HitsSolidWorldObstacle(rayOrigin, (dir - side).normalized, 1.05f))
                    dir = (dir - side).normalized;
            }
            Vector3 next = transform.position + dir * _moveSpeed * dt;
            Vector3 loc = _match.transform.InverseTransformPoint(next);
            float maxX = TacticalArenaMap.HalfWidth - 1.2f;
            float maxZ = TacticalArenaMap.HalfDepth - 1.2f;
            loc.x = Mathf.Clamp(loc.x, -maxX, maxX);
            loc.z = Mathf.Clamp(loc.z, -maxZ, maxZ);
            loc.y = TacticalArenaMap.SampleFloorLocalY(loc) + 0.02f;
            transform.position = _match.transform.TransformPoint(loc);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-9f * dt));

            // CS2 Spatial Audio Cue: nearby sprinting enemies emit subtle boot footsteps (< 16m, silent when crouching!)
            if (_team == TacticalTeam.Red && !IsCrouching && _moveSpeed > 2.2f && Camera.main != null)
            {
                _botStepAccum += _moveSpeed * dt;
                if (_botStepAccum >= 2.55f)
                {
                    _botStepAccum = 0f;
                    float camDist = Vector3.Distance(transform.position, Camera.main.transform.position);
                    if (camDist < 16.5f)
                    {
                        GameFeelAudio.PlayBulletImpactPaper(false);
                    }
                }
            }

            // Pre-aim toward recent contact while advancing/searching instead of running with gun lowered!
            bool preAiming = _preAimTimer > 0f && _lastSeenWorld.sqrMagnitude > 0.5f;
            if (preAiming)
            {
                Vector3 toThreat = _lastSeenWorld - transform.position;
                toThreat.y = 0f;
                if (toThreat.sqrMagnitude > 0.5f && toThreat.sqrMagnitude < 625f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toThreat.normalized), 1f - Mathf.Exp(-10f * dt));
                }
            }
            Pose(_moveSpeed, dir, preAiming, preAiming ? _lastSeenWorld + Vector3.up * 1.25f : Vector3.zero);
        }

        private void FacePoint(Vector3 worldPoint, float dt)
        {
            Vector3 to = worldPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-10f * dt));
            }
        }

        private void Engage(float dt)
        {
            Vector3 targetChest = GetTargetChestWorld();
            FacePoint(targetChest, dt);

            // CS:GO Peek & Counter-Strafe rhythm: peek out to burst, jiggle back / reposition when taking fire!
            _peekTimer -= dt;
            if (_peekTimer <= 0f)
            {
                _peekJiggleBack = !_peekJiggleBack;
                _peekTimer = _peekJiggleBack ? Random.Range(0.28f, 0.52f) : Random.Range(0.68f, 1.18f);
                _strafeDir = -_strafeDir;
                if (Mathf.Abs(_strafeDir) < 0.1f) _strafeDir = ChooseCoverStrafeDir();
            }

            _strafeTimer -= dt;
            if (_strafeTimer <= 0f && _reloadTimer <= 0f && _evadeCoverTimer <= 0f)
            {
                _strafeTimer = Random.Range(0.45f, 0.90f);
                // Short tactical crouch-peek only during active burst, never while evading
                _engageCrouch = !_peekJiggleBack && Random.value < 0.14f;
                if (_engageCrouch) _strafeDir = 0f;
                else if (Mathf.Abs(_strafeDir) < 0.1f) _strafeDir = ChooseCoverStrafeDir();
            }

            Vector3 prevPos = transform.position;
            bool evading = _evadeCoverTimer > 0f || _reloadTimer > 0f;
            // CS2 Counter-Strafe Discipline: plant feet cleanly during active burst for crisp shots, jiggle-strafe between bursts!
            bool counterStrafeStop = !evading && !_peekJiggleBack && _reaction <= 0f && _burstPause <= 0f && _burstLeft > 0
                && _weapon != TacticalWeaponId.SmgMp7 && _weapon != TacticalWeaponId.Shotgun12G;
            float strafeSpeedMax = ((_engageCrouch || counterStrafeStop) && !evading)
                ? 0f
                : (evading ? 4.05f : (_peekJiggleBack ? 3.65f : 2.75f));
            Vector3 toEnemy = targetChest - transform.position;
            toEnemy.y = 0f;
            float enemyDist = toEnemy.magnitude;

            Vector3 sep = ComputeBotSeparation();
            Vector3 moveDir = transform.right * (Mathf.Abs(_strafeDir) < 0.1f ? 1f : _strafeDir) + sep * 0.65f;
            if (evading)
            {
                // Fall back diagonally behind nearby cover while injured or reloading!
                moveDir = (moveDir - transform.forward * 0.45f).normalized;
            }
            else if (!_engageCrouch && !_peekJiggleBack && enemyDist > 16f && _weapon == TacticalWeaponId.Shotgun12G)
            {
                // Only close-quarters shotgun pushes diagonally; rifles/SMGs hold cover angles & peek-strafe!
                moveDir = (moveDir + transform.forward * 0.48f).normalized;
            }
            else if (!_engageCrouch && enemyDist < 7.5f && _weapon == TacticalWeaponId.SniperAwp)
            {
                moveDir = (moveDir - transform.forward * 0.55f).normalized;
            }
            else if (moveDir.sqrMagnitude > 0.001f)
            {
                moveDir.Normalize();
            }

            if (strafeSpeedMax > 0f && moveDir.sqrMagnitude > 0.01f)
            {
                Vector3 rayOrigin = transform.position + Vector3.up * 0.9f;
                if (HitsSolidWorldObstacle(rayOrigin, moveDir, 0.88f))
                {
                    // Rebound strafe direction off world cover (ignoring teammates!)
                    _strafeDir = _strafeDir <= 0f ? 1f : -1f;
                }
                else
                {
                    Vector3 np = transform.position + moveDir * (strafeSpeedMax * dt);
                    Vector3 l = _match.transform.InverseTransformPoint(np);
                    float maxX = TacticalArenaMap.HalfWidth - 1.3f;
                    float maxZ = TacticalArenaMap.HalfDepth - 1.3f;
                    if (Mathf.Abs(l.x) < maxX && Mathf.Abs(l.z) < maxZ)
                    {
                        l.y = TacticalArenaMap.SampleFloorLocalY(l) + 0.02f;
                        transform.position = _match.transform.TransformPoint(l);
                    }
                }
            }
            Vector3 moved = transform.position - prevPos;
            moved.y = 0f;
            float strafeSpeed = dt > 0.0001f ? moved.magnitude / dt : 0f;
            Pose(strafeSpeed, strafeSpeed > 0.05f ? moved.normalized : transform.forward, true, targetChest);

            if (_reloadTimer > 0f || _actionTimer > 0f) return;
            if (_reaction > 0f) { _reaction -= dt; return; }
            if (_burstPause > 0f) { _burstPause -= dt; return; }

            if (_magLeft <= 0)
            {
                TacticalWeaponDef rDef = TacticalWeaponCatalog.All[(int)_weapon];
                _reloadDuration = rDef.ReloadTime;
                _reloadTimer = rDef.ReloadTime;
                _engageCrouch = HitsSolidWorldObstacle(transform.position + Vector3.up * 0.6f, transform.forward, 2.2f);
                _evadeCoverTimer = Mathf.Max(_evadeCoverTimer, 0.85f);
                if (_team == TacticalTeam.Blue && _radioCooldown <= 0f)
                {
                    _radioCooldown = 12f;
                    _match.AddRadioCallout(DisplayName, "Şarjör değiştiriyorum, koruyun!", "Reloading, cover me!");
                }
                return;
            }

            if (_burstLeft <= 0)
            {
                _burstFiredInSeq = 0;
                _burstLeft = _weapon switch
                {
                    TacticalWeaponId.SniperAwp => 1,
                    TacticalWeaponId.Shotgun12G => 1,
                    TacticalWeaponId.Pistol9mm => 3,
                    TacticalWeaponId.SmgMp7 => 5,
                    _ => 4
                };
            }

            _shotTimer -= dt;
            if (_shotTimer > 0f) return;

            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)_weapon];
            _shotTimer = Mathf.Max(0.085f, def.FireInterval * 1.12f);
            _magLeft--;
            _botRecoil = 1f;
            _burstLeft--;
            _burstFiredInSeq++;
            if (_burstLeft <= 0)
            {
                _burstPause = _weapon == TacticalWeaponId.SniperAwp
                    ? Random.Range(0.95f, 1.25f)
                    : Random.Range(0.24f, 0.44f);
            }

            FireAtCurrentTarget(targetChest, def);
        }

        private void FireAtCurrentTarget(Vector3 targetChest, TacticalWeaponDef def)
        {
            // Strict anti-wallbang check for bots too: never fire through solid arena walls
            if (!HasLineOfSight(targetChest, _targetBot, out _)) return;

            _fireRevealTimer = 2.2f;

            float listenerDist = Camera.main != null ? Vector3.Distance(transform.position, Camera.main.transform.position) : 15f;
            float vol = Mathf.Clamp01(1f - listenerDist / 58f) * 0.65f;
            switch (_weapon)
            {
                case TacticalWeaponId.Pistol9mm: GameFeelAudio.PlayGunshotPistolScaled(vol); break;
                case TacticalWeaponId.Shotgun12G:
                    GameFeelAudio.PlayGunshotShotgunScaled(vol);
                    _actionKind = 1;
                    _actionDuration = 0.42f;
                    _actionTimer = 0.42f;
                    break;
                case TacticalWeaponId.SniperAwp:
                    GameFeelAudio.PlayGunshotSniperScaled(vol);
                    _actionKind = 2;
                    _actionDuration = 0.68f;
                    _actionTimer = 0.68f;
                    break;
                case TacticalWeaponId.CarbineM4S: GameFeelAudio.PlayGunshotPistolScaled(vol, suppressed: true); break;
                case TacticalWeaponId.RifleAk: GameFeelAudio.PlayGunshotCarbineScaled(vol, muzzleBrake: true); break;
                default: GameFeelAudio.PlayGunshotCarbineScaled(vol); break;
            }

            Vector3 muzzle = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 1.4f + transform.forward * 0.55f;
            if (_muzzleFlash != null)
            {
                _muzzleFlash.transform.position = muzzle;
                _muzzleFlash.SetActive(true);
                _flashTimer = 0.045f;
            }

            float dist = Vector3.Distance(muzzle, targetChest);
            float baseAcc = _weapon switch
            {
                TacticalWeaponId.SniperAwp => 0.74f - dist * 0.004f,
                TacticalWeaponId.Shotgun12G => 0.76f - dist * 0.020f,
                TacticalWeaponId.SmgMp7 => 0.58f - dist * 0.010f,
                TacticalWeaponId.CarbineM4S => 0.64f - dist * 0.006f,
                TacticalWeaponId.RifleAk => 0.61f - dist * 0.007f,
                _ => 0.58f - dist * 0.008f
            };
            // First-shot accuracy bonus when counter-strafed; mild recoil spread on later shots in burst
            if (_burstFiredInSeq <= 1) baseAcc += 0.06f;
            else baseAcc -= (_burstFiredInSeq - 1) * 0.035f;
            if (_targetIsPlayer && _match.PlayerMoving) baseAcc *= 0.84f;
            if (_targetIsPlayer) baseAcc *= 0.90f;
            float hitChance = Mathf.Clamp(baseAcc, 0.14f, 0.72f);
            bool hit = Random.value < hitChance;

            Vector3 end = hit
                ? targetChest
                : targetChest + Random.insideUnitSphere * 0.95f + (targetChest - muzzle).normalized * 4f;
            _match.SpawnTracerLine(muzzle, end, _team == TacticalTeam.Blue);

            if (!hit) return;

            float dmg = _weapon switch
            {
                TacticalWeaponId.SniperAwp => _targetIsPlayer ? 58f : 82f,
                TacticalWeaponId.Shotgun12G => Mathf.Lerp(38f, 12f, Mathf.Clamp01(dist / 22f)),
                TacticalWeaponId.SmgMp7 => _targetIsPlayer ? 14f : 19f,
                TacticalWeaponId.RifleAk => _targetIsPlayer ? 20f : 27f,
                TacticalWeaponId.CarbineM4S => _targetIsPlayer ? 17f : 23f,
                _ => _targetIsPlayer ? 15f : 21f
            };
            bool head = Random.value < (_targetIsPlayer ? 0.14f : 0.22f);

            if (_targetIsPlayer)
            {
                _match.DamagePlayer(dmg, head, this);
            }
            else if (_targetBot != null && _targetBot.Alive)
            {
                _targetBot.TakeDamage(dmg, head, transform.position, this, fromPlayer: false);
                GameFeelAudio.SpawnBurst(targetChest, new Color(0.85f, 0.16f, 0.14f), 4, 0.22f);
            }
        }

        private void Pose(float speed, Vector3 dir, bool aiming, Vector3 aimWorldTarget, bool forceCrouch = false)
        {
            if (_hum == null) return;
            bool crouchNow = forceCrouch || (_engageCrouch && aiming && speed < 0.25f);
            IsCrouching = crouchNow;
            if (_col != null)
            {
                float h = crouchNow ? 1.24f : 1.82f;
                if (Mathf.Abs(_col.height - h) > 0.01f)
                {
                    _col.height = h;
                    _col.center = new Vector3(0f, h * 0.5f, 0f);
                }
            }
            _hum.SetCrouch(crouchNow);
            _hum.SetLocomotion(speed, true, 0f, dir);
            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)_weapon];
            float pitch = 0f;
            if (aiming && aimWorldTarget.sqrMagnitude > 0.01f)
            {
                Vector3 d = aimWorldTarget - (transform.position + Vector3.up * (crouchNow ? 1.15f : 1.5f));
                pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            }
            if (_flinchTimer > 0f) pitch -= Mathf.Sin((_flinchTimer / 0.20f) * Mathf.PI) * 14f;
            float reload01 = _reloadTimer > 0f && _reloadDuration > 0.01f ? Mathf.Clamp01(1f - _reloadTimer / _reloadDuration) : 0f;
            float action01 = _actionTimer > 0f && _actionDuration > 0.01f ? Mathf.Clamp01(1f - _actionTimer / _actionDuration) : 0f;
            int reloadStyle = TacticalWeaponCatalog.GetReloadStyle(_weapon);
            _hum.SetWeaponAimPose(true, def.IsLongGun, pitch, _botRecoil, reload01, _actionTimer > 0f ? _actionKind : 0, action01, reloadStyle);
            float targetRun = (!aiming && speed > 2.2f && _reloadTimer <= 0f) ? 0.65f : 0f;
            _runBlend = Mathf.MoveTowards(_runBlend, targetRun, Time.deltaTime * (targetRun < _runBlend ? 14f : 6f));
            _hum.WeaponRunBlend = _runBlend;

            if (_gun != null && !_hasRetargeter)
            {
                WeaponSpec baseSpec = LiveShootingRange.Weapons[(int)def.VisualBase];
                Vector3 gp = _hum.WeaponGripWorldPos;
                Quaternion gr = _hum.WeaponGripWorldRot;
                if (gp.sqrMagnitude < 0.01f)
                {
                    gp = transform.position + Vector3.up * 1.38f + transform.forward * 0.35f;
                    gr = transform.rotation;
                }
                _gun.transform.position = gp + gr * baseSpec.GripLocalOffset;
                _gun.transform.rotation = gr * Quaternion.Euler(baseSpec.GripLocalEuler);
            }
        }
    }
}
