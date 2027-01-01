using OurWorld.IslandRules;
using System.Collections.Generic;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>
    /// Dresses EVERY non-player ProceduralHumanoid in the game (citizens, static shopkeepers, mechanics,
    /// referees, spectators, athletes, police, guards, range instructors, story bosses & children) in a
    /// skinned Mixamo character so zero legacy procedural/plastic character meshes ever appear on screen.
    ///
    /// Uses distance-based Animator throttling (>72 m pauses Animator evaluation while keeping the mesh visible)
    /// so dressing 200+ characters across the city preserves 60 FPS mobile performance.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class MixamoNpcSkin : MonoBehaviour
    {
        public const string ResourceFolder = "OurWorldCharacters/Mixamo/";
        private const float ActiveAnimDistSq = 72f * 72f;

        /// <summary>Global switch.</summary>
        public static bool Enabled = true;

        private static readonly Dictionary<CharacterArchetype, int> RoundRobin = new Dictionary<CharacterArchetype, int>();
        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();
        private static string _lastAdultKey;
        private static string _prevAdultKey;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int TalkingId = Animator.StringToHash("Talking");
        private static readonly int StartledId = Animator.StringToHash("Startled");
        private static readonly int WaveId = Animator.StringToHash("Wave");
        private static readonly int HitReactId = Animator.StringToHash("HitReact");
        private static readonly int PunchId = Animator.StringToHash("Punch");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private ProceduralHumanoid _hum;
        private GameObject _skin;
        private Animator _anim;
        private MixamoPoseRetargeter _retargeter;
        private Renderer[] _bodyRenderers;      // legacy procedural/Blender body built by factory (always hidden)
        private Renderer[] _skinRenderers;
        private readonly List<Renderer> _hiddenBodyExtras = new List<Renderer>();
        private bool _started;
        public bool IsFemaleModel { get; private set; }
        public bool IsElderModel { get; private set; }
        public bool IsChildModel { get; private set; }

        private bool _showingSkin;
        private bool _secondAdoptDone;
        private float _spawnTime;
        private bool _wasWaving, _wasHit, _wasPunch;
        private float _smoothedSpeed;
        private static readonly int LocomotionState = Animator.StringToHash("Base Layer.Locomotion");
        private StanceFoot _leftStance, _rightStance;
        private int _stanceFrame = -1;

        // Cancel a few centimetres of horizontal drift only while a low toe is loaded.
        // The ankle keeps the clip's rotation, including heel lift during push-off.
        private struct StanceFoot
        {
            private Transform _thigh, _shin, _ankle, _toe;
            private Vector3 _previousToe, _offset;

            internal void Bind(Animator a, bool left)
            {
                _thigh = a.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                _shin = a.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                _ankle = a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                _toe = a.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            }

            internal void Forget() => _offset = Vector3.zero;

            /// <summary>Lets the last correction run out while nothing is locked: a foot must not jump the centimetres back on the last step.</summary>
            internal void Ease(float scale, float dt)
            {
                if (!_toe || !_ankle || !_shin || !_thigh) return;
                _previousToe = _toe.position;
                if (_offset.sqrMagnitude < .000001f) return;
                _offset = Vector3.MoveTowards(_offset, Vector3.zero, .36f * scale * dt);
                Shift(scale);
            }

            internal void Apply(float rootY, float scale, float speed, float dt, bool continuous)
            {
                if (!_toe || !_ankle || !_shin || !_thigh) return;
                Vector3 raw = _toe.position;
                Vector3 drift = raw - _previousToe;
                _previousToe = raw;
                if (!continuous || drift.sqrMagnitude > .09f * scale * scale)
                {
                    _offset = Vector3.zero;
                    return;
                }

                float height = (raw.y - rootY) / scale;
                drift.y = 0f;
                float limit = (.25f + speed * .48f) * scale * dt;
                if (height < .055f && height > -.045f && drift.sqrMagnitude < limit * limit)
                    _offset = Vector3.ClampMagnitude(_offset - drift * .9f, .055f * scale);
                else
                    _offset = Vector3.MoveTowards(_offset, Vector3.zero, .72f * scale * dt);

                if (_offset.sqrMagnitude < .000001f) return;
                Shift(scale);
            }

            private void Shift(float scale)
            {
                Vector3 hip = _thigh.position, knee = _shin.position, ankle = _ankle.position;
                Vector3 pole = Vector3.ProjectOnPlane(knee - hip, ankle - hip);
                float bend = pole.magnitude / scale;
                // Respect the clip near full extension instead of forcing a straight knee to bend.
                float weight = Mathf.SmoothStep(0f, 1f, (bend - .035f) / .045f);
                if (weight < .01f) return;
                Quaternion pitch = _ankle.rotation;
                MixamoPoseRetargeter.SolveMixamoTwoBoneIk(_thigh, _shin, _ankle,
                    Vector3.Distance(hip, knee), Vector3.Distance(knee, ankle), ankle + _offset, pole.normalized, weight);
                _ankle.rotation = pitch;
            }
        }

        private bool SkinVisible()
        {
            if (_anim.cullingMode == AnimatorCullingMode.AlwaysAnimate) return true;
            foreach (Renderer r in _skinRenderers)
                if (r && r.isVisible) return true;
            return false;
        }
        private float _runNativeBase = GaitMatch.RunNative;
        private float _jogNative;           // how much further than the formula this avatar's walk-run blend carries it

        /// <summary>Per-avatar measured run clip ground speed (m/s at leg=1) from animloco calibration.</summary>
        private static float RunNativeFor(string key)
        {
            switch (key)
            {
                case "Emre":  return 4.28f;
                case "Baris": return 4.28f;
                case "Kaan":  return 4.33f;
                case "Selim": return 4.21f;
                case "Elif":  return 4.17f;
                case "Defne": return 3.99f;
                case "Ayla":  return 4.25f;
                default:      return GaitMatch.RunNative;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            RoundRobin.Clear();
            PrefabCache.Clear();
            _lastAdultKey = null;
            _prevAdultKey = null;
        }

        private static string PickDistinctAdultKey(string[] keys, int rr)
        {
            if (keys.Length <= 1) return keys[0];
            int start = rr % keys.Length;
            // First try avoiding both of the last two spawned adult models across all archetypes.
            if (keys.Length >= 3)
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    string cand = keys[(start + i) % keys.Length];
                    if (cand != _lastAdultKey && cand != _prevAdultKey) return cand;
                }
            }
            // Otherwise at least avoid the immediately previous adult model.
            for (int i = 0; i < keys.Length; i++)
            {
                string cand = keys[(start + i) % keys.Length];
                if (cand != _lastAdultKey) return cand;
            }
            return keys[start];
        }

        private static string[] KeysFor(CharacterArchetype a)
        {
            switch (a)
            {
                case CharacterArchetype.CasualMale:   return new[] { "Baris", "Emre", "Kaan" };
                case CharacterArchetype.Worker:       return new[] { "Baris", "Kaan", "Emre" };
                case CharacterArchetype.SportyYouth:  return new[] { "Kaan", "Baris", "Emre", "Elif" };
                case CharacterArchetype.Shopkeeper:   return new[] { "Selim", "Emre", "Baris" };
                case CharacterArchetype.ElderMale:    return new[] { "Selim" };
                case CharacterArchetype.CasualFemale: return new[] { "Elif", "Defne", "Ayla" };
                case CharacterArchetype.ElderFemale:  return new[] { "Ayla", "Defne" };
                case CharacterArchetype.BossKuzgun:   return new[] { "Selim", "Emre" };
                case CharacterArchetype.Child:        return new[] { "Child_Mert", "Child_Ela", "Child_Kerem", "Child_Nil" };
                default:                              return new[] { "Baris", "Emre", "Kaan" };
            }
        }

        /// <summary>
        /// Universal catch-all invoked from ProceduralHumanoid.Start() for any scene-baked or runtime NPC
        /// that wasn't already dressed by RealisticCharacterFactory / sports builders.
        /// </summary>
        public static MixamoNpcSkin AutoAttachFromExistingRig(ProceduralHumanoid hum)
        {
            if (!Enabled || hum == null) return null;
            MixamoNpcSkin existing = hum.GetComponent<MixamoNpcSkin>();
            if (existing != null) return existing;

            // Never attach NPC skin onto the Player's own hidden ProceduralHumanoid rig or seated player car driver!
            if (hum.GetComponentInParent<PlayerFootController>() != null) return null;
            if (hum.GetComponent<SeatedPlayerDriverSkin>() != null) return null;

            TownPedestrian ped = hum.GetComponentInParent<TownPedestrian>();
            string combined = (hum.name + " " +
                               (hum.transform.parent != null ? hum.transform.parent.name : string.Empty) + " " +
                               (ped != null ? ped.CitizenName : string.Empty)).ToLowerInvariant();

            bool isChild = hum.transform.lossyScale.y < 0.85f || combined.Contains("child") || combined.Contains("çocuk") || combined.Contains("ogrenci");
            bool isFemale = combined.Contains("female") || combined.Contains("ayşe") || combined.Contains("ayse") ||
                            combined.Contains("fatma") || combined.Contains("zeynep") || combined.Contains("elif") ||
                            combined.Contains("hatice") || combined.Contains("emine") || combined.Contains("merve") ||
                            combined.Contains("selin") || combined.Contains("teyze") || combined.Contains("abla") ||
                            combined.Contains("hanım") || combined.Contains("hanim") || combined.Contains("nene") ||
                            combined.Contains("defne") || combined.Contains("büşra") || combined.Contains("esra") ||
                            combined.Contains("sevgi") || combined.Contains("kız") || combined.Contains("kadin") || combined.Contains("kadın");
            bool isElder = combined.Contains("amca") || combined.Contains("teyze") || combined.Contains("dede") ||
                           combined.Contains("nene") || combined.Contains("hacı") || combined.Contains("elder") || combined.Contains("muhtar") || combined.Contains("imam");
            bool isBoss = combined.Contains("kuzgun") || combined.Contains("boss");
            bool isSport = combined.Contains("hakem") || combined.Contains("izleyici") || combined.Contains("taraftar") ||
                           combined.Contains("cankurtaran") || combined.Contains("spor") || combined.Contains("koşu");
            bool isShop = combined.Contains("esnaf") || combined.Contains("bakkal") || combined.Contains("market") ||
                          combined.Contains("eczac") || combined.Contains("berber") || combined.Contains("manager") ||
                          combined.Contains("kasiyer") || combined.Contains("simit") || combined.Contains("çay") ||
                          combined.Contains("vendor") || combined.Contains("shop");
            bool isWorker = combined.Contains("usta") || combined.Contains("worker") || combined.Contains("polis") ||
                            combined.Contains("guard") || combined.Contains("güvenlik") || combined.Contains("teknisyen") ||
                            combined.Contains("inşaat") || combined.Contains("instructor") || combined.Contains("çiftçi");

            CharacterArchetype arch;
            if (isChild) arch = CharacterArchetype.Child;
            else if (isBoss) arch = CharacterArchetype.BossKuzgun;
            else if (isFemale) arch = isElder ? CharacterArchetype.ElderFemale : CharacterArchetype.CasualFemale;
            else if (isElder) arch = CharacterArchetype.ElderMale;
            else if (isSport) arch = CharacterArchetype.SportyYouth;
            else if (isShop) arch = CharacterArchetype.Shopkeeper;
            else if (isWorker) arch = CharacterArchetype.Worker;
            else arch = CharacterArchetype.CasualMale;

            Color shirtCol = ExtractExistingShirtColor(hum, out bool hasCustomColor);
            float tint = isBoss ? 0.85f : (hasCustomColor && (isWorker || isSport) ? 0.65f : 0f);
            if (isBoss) shirtCol = new Color(0.12f, 0.13f, 0.16f);

            return TryAttach(hum, arch, shirtCol, leatherCoat: isBoss, tintStrength: tint);
        }

        private static Color ExtractExistingShirtColor(ProceduralHumanoid hum, out bool found)
        {
            found = false;
            Transform spine = hum.SpinePivot;
            if (spine == null) return Color.white;
            Renderer[] rs = spine.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null || rs[i].sharedMaterial == null) continue;
                Material m = rs[i].sharedMaterial;
                if (m.HasProperty(BaseColorId)) { found = true; return m.GetColor(BaseColorId); }
                if (m.HasProperty(ColorId)) { found = true; return m.GetColor(ColorId); }
            }
            return Color.white;
        }

        private static string PickChildKey(string nameHint, int rr)
        {
            string lower = string.IsNullOrEmpty(nameHint) ? string.Empty : nameHint.ToLowerInvariant();
            bool isGirl = lower.Contains("zeynep") || lower.Contains("ece") || lower.Contains("ecrin") ||
                          lower.Contains("elif") || lower.Contains("miray") || lower.Contains("ela") ||
                          lower.Contains("nil") || lower.Contains("defne") || lower.Contains("azra") ||
                          lower.Contains("nehir") || lower.Contains("asya") || lower.Contains("ceren") ||
                          lower.Contains("melis") || lower.Contains("duru") || lower.Contains("ada") ||
                          lower.Contains("selin") || lower.Contains("yağmur") || lower.Contains("yagmur") ||
                          lower.Contains("kız") || lower.Contains("kiz");
            bool isBoy = lower.Contains("mert") || lower.Contains("kerem") || lower.Contains("ali") ||
                         lower.Contains("efe") || lower.Contains("emir") || lower.Contains("yusuf") ||
                         lower.Contains("arda") || lower.Contains("can") || lower.Contains("çınar") ||
                         lower.Contains("cinar") || lower.Contains("ömer") || lower.Contains("omer") ||
                         lower.Contains("kaan") || lower.Contains("ege") || lower.Contains("alp") ||
                         lower.Contains("berat") || lower.Contains("ayaz");
            if (isGirl && !isBoy) return (rr & 1) == 0 ? "Child_Ela" : "Child_Nil";
            if (isBoy && !isGirl) return (rr & 1) == 0 ? "Child_Mert" : "Child_Kerem";
            string[] all = KeysFor(CharacterArchetype.Child);
            return all[rr % all.Length];
        }

        /// <summary>Attaches a Mixamo body + live pose retargeter to any citizen/NPC/athlete.</summary>
        public static MixamoNpcSkin TryAttach(ProceduralHumanoid hum, CharacterArchetype archetype, Color shirtColor, bool leatherCoat, float tintStrength = -1f, string displayNameHint = null)
        {
            if (!Enabled || hum == null) return null;
            if (hum.GetComponentInParent<PlayerFootController>() != null) return null;

            MixamoNpcSkin existing = hum.GetComponent<MixamoNpcSkin>();
            if (existing != null) return existing;

            string[] keys = KeysFor(archetype);
            if (keys == null || keys.Length == 0) return null;

            RoundRobin.TryGetValue(archetype, out int rr);
            RoundRobin[archetype] = rr + 1;
            string whoHint = !string.IsNullOrEmpty(displayNameHint)
                ? displayNameHint
                : (hum.name + " " + (hum.transform.parent != null ? hum.transform.parent.name : string.Empty));
            string key = archetype == CharacterArchetype.Child
                ? PickChildKey(whoHint, rr)
                : PickDistinctAdultKey(keys, rr);
            if (archetype != CharacterArchetype.Child)
            {
                _prevAdultKey = _lastAdultKey;
                _lastAdultKey = key;
            }

            if (!PrefabCache.TryGetValue(key, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>(ResourceFolder + "NPC_" + key);
                PrefabCache[key] = prefab;
            }
            if (prefab == null) return null;

            Renderer[] body = hum.GetComponentsInChildren<Renderer>(true);
            GameObject skin = Instantiate(prefab, hum.transform, false);
            skin.name = "MixamoSkin_" + key;
            skin.transform.localPosition = Vector3.zero;
            skin.transform.localRotation = Quaternion.identity;
            skin.transform.localScale = Vector3.one;

            Animator anim = skin.GetComponentInChildren<Animator>(true);
            MixamoPoseRetargeter retargeter = null;

            // Attach MixamoPoseRetargeter immediately while the newly instantiated Mixamo rig is in pure T-Pose!
            if (anim != null && anim.isHuman)
            {
                retargeter = MixamoPoseRetargeter.Attach(skin, hum, anim, skin.transform, animatorHandlesCrouchAndRoll: false);
            }

            MixamoNpcSkin s = hum.gameObject.AddComponent<MixamoNpcSkin>();
            s._hum = hum;
            s._skin = skin;
            s._anim = anim;
            s._retargeter = retargeter;
            s._bodyRenderers = body;
            s._skinRenderers = skin.GetComponentsInChildren<Renderer>(true);
            s.IsChildModel = archetype == CharacterArchetype.Child || key.StartsWith("Child_", System.StringComparison.Ordinal);
            s.IsFemaleModel = key == "Elif" || key == "Defne" || key == "Ayla" || key == "Child_Ela" || key == "Child_Nil";
            s.IsElderModel = archetype == CharacterArchetype.ElderMale || archetype == CharacterArchetype.ElderFemale || key == "Selim" || key == "Ayla";
            s._runNativeBase = RunNativeFor(key);
            s._jogNative = key == "Baris" ? .08f : 0f;

            Color effectiveTintCol = leatherCoat && tintStrength < 0f ? new Color(0.15f, 0.16f, 0.19f) : shirtColor;
            float autoTint = tintStrength >= 0f
                ? tintStrength
                : (leatherCoat || archetype == CharacterArchetype.BossKuzgun ? 0.85f
                    : (archetype == CharacterArchetype.Worker || archetype == CharacterArchetype.SportyYouth ? 0.78f : 0f));
            // Own complexion, hair and clothes; work clothes and team colours stay what they were given.
            string who = (!string.IsNullOrEmpty(displayNameHint) ? displayNameHint : hum.name) + "/" + (hum.transform.parent != null ? hum.transform.parent.name : string.Empty);
            CharacterLook.Dress(s._skinRenderers, CharacterLook.Seed(who) + rr * 7919, archetype == CharacterArchetype.ElderMale || archetype == CharacterArchetype.ElderFemale,
                autoTint > 0.01f ? effectiveTintCol : (Color?)null, leatherCoat, s.IsChildModel);

            s.ApplyVisibility(false, force: true);
            return s;
        }

        /// <summary>
        /// Attaches an EXACT Mixamo character model key (e.g. "Baris", "Elif") and EXACT
        /// <see cref="CharacterLook"/> seed/uniform so an evicted vehicle driver/passenger matches
        /// the seated occupant inside the car 1:1 with zero visual swap!
        /// </summary>
        public static MixamoNpcSkin TryAttachExact(
            ProceduralHumanoid hum,
            string exactModelKey,
            int exactLookSeed,
            bool isElder,
            Color? uniformColor = null)
        {
            if (!Enabled || hum == null || string.IsNullOrEmpty(exactModelKey)) return null;
            if (hum.GetComponentInParent<PlayerFootController>() != null) return null;

            MixamoNpcSkin existing = hum.GetComponent<MixamoNpcSkin>();
            if (existing != null) return existing;

            if (!PrefabCache.TryGetValue(exactModelKey, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>(ResourceFolder + "NPC_" + exactModelKey);
                PrefabCache[exactModelKey] = prefab;
            }
            if (prefab == null) return null;

            Renderer[] body = hum.GetComponentsInChildren<Renderer>(true);
            GameObject skin = Instantiate(prefab, hum.transform, false);
            skin.name = "MixamoSkin_" + exactModelKey;
            skin.transform.localPosition = Vector3.zero;
            skin.transform.localRotation = Quaternion.identity;
            skin.transform.localScale = Vector3.one;

            Animator anim = skin.GetComponentInChildren<Animator>(true);
            MixamoPoseRetargeter retargeter = null;
            if (anim != null && anim.isHuman)
            {
                retargeter = MixamoPoseRetargeter.Attach(skin, hum, anim, skin.transform, animatorHandlesCrouchAndRoll: false);
            }

            MixamoNpcSkin s = hum.gameObject.AddComponent<MixamoNpcSkin>();
            s._hum = hum;
            s._skin = skin;
            s._anim = anim;
            s._retargeter = retargeter;
            s._bodyRenderers = body;
            s._skinRenderers = skin.GetComponentsInChildren<Renderer>(true);
            s.IsChildModel = exactModelKey.StartsWith("Child_", System.StringComparison.Ordinal);
            s.IsFemaleModel = exactModelKey == "Elif" || exactModelKey == "Defne" || exactModelKey == "Ayla";
            s.IsElderModel = isElder || exactModelKey == "Selim" || exactModelKey == "Ayla";
            s._runNativeBase = RunNativeFor(exactModelKey);
            s._jogNative = exactModelKey == "Baris" ? .08f : 0f;

            CharacterLook.Dress(s._skinRenderers, exactLookSeed, s.IsElderModel, uniformColor, darkCoat: false, isChild: s.IsChildModel, deterministic: true);
            s.ApplyVisibility(false, force: true);
            return s;
        }

        private float _idleTempo = 1f;

        private void Start()
        {
            _spawnTime = Time.time;
            _started = HumanoidContact.PrimeNpc(_anim, Random.value);
            _idleTempo = IsChildModel ? Random.Range(1.04f, 1.20f) : Random.Range(0.86f, 1.12f);
            if (!_started)
            {
                if (_retargeter) _retargeter.enabled = false;
                ApplyVisibility(false, force: true);
                return;
            }
            _anim.keepAnimatorStateOnDisable = true;
            _leftStance.Bind(_anim, true);
            _rightStance.Bind(_anim, false);
            AdoptLateAccessories();
        }

        /// <summary>
        /// Adopts props attached after the build:
        /// - Legacy caps/visors that were part of old worker outfits are hidden unless they are police/hijab accessories.
        /// - Hand-held props (brooms, canes, shopping bags, rackets) move onto Mixamo's Left/RightHand bone and stay visible.
        /// - Body-hugging procedural extras stay hidden on the procedural rig.
        /// </summary>
        private void AdoptLateAccessories()
        {
            if (_hum == null || _bodyRenderers == null || _skinRenderers == null) return;

            HashSet<Renderer> known = new HashSet<Renderer>(_bodyRenderers);
            for (int i = 0; i < _skinRenderers.Length; i++) known.Add(_skinRenderers[i]);
            for (int i = 0; i < _hiddenBodyExtras.Count; i++) if (_hiddenBodyExtras[i] != null) known.Add(_hiddenBodyExtras[i]);

            Transform procHead = _hum.HeadPivot;
            Transform procLArm = _hum.LeftElbowPivot;
            Transform procRArm = _hum.RightElbowPivot;

            Transform mixHead = _anim != null && _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform mixLHand = _anim != null && _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform mixRHand = _anim != null && _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform mixTop = mixHead != null ? FindChild(mixHead, "HeadTop_End") : null;
            float procTop = procHead != null ? HeadTopY(procHead, known) : 0f;

            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            HashSet<Transform> moved = new HashSet<Transform>();
            Transform activeRacket = _hum.ActiveTennisRacket;
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || known.Contains(r)) continue;

                // Tools that are led by the hands show and hide themselves.
                if (r.GetComponentInParent<OurWorld.World.HandTool>(true) != null) { r.enabled = true; continue; }

                // Police uniform gear (peaked cap, reflective POLİS vest, tactical baton) stays 100% visible on Mixamo bones!
                if (IsPoliceGear(r.transform))
                {
                    r.enabled = true;
                    continue;
                }

                // Dynamic tennis rackets are positioned directly into Mixamo's RightHand by MixamoPoseRetargeter — never re-parent or hide!
                if (activeRacket != null && (r.transform == activeRacket || r.transform.IsChildOf(activeRacket)))
                {
                    r.enabled = true;
                    continue;
                }

                // 1. Legacy procedural primitive caps/head-parts built for old capsule heads -> keep hidden so Mixamo's 3D hair stays clean!
                Transform rootUnderHead = procHead != null ? TopChildUnder(r.transform, procHead) : null;
                if (rootUnderHead != null)
                {
                    _hiddenBodyExtras.Add(r);
                    continue;
                }

                // 2. Left-hand props (shopping bags, baskets) -> Mixamo LeftHand bone
                Transform rootUnderLArm = procLArm != null ? TopChildUnder(r.transform, procLArm) : null;
                if (rootUnderLArm != null && mixLHand != null && !ContainsAny(rootUnderLArm, known))
                {
                    if (moved.Add(rootUnderLArm))
                    {
                        Vector3 procPalm = procLArm.TransformPoint(new Vector3(0f, -0.29f, 0f));
                        Vector3 palm = _retargeter != null && _retargeter.MixamoLeftHand != null
                            ? _retargeter.PalmPosition(true) : mixLHand.position;
                        rootUnderLArm.position += palm - procPalm;
                        rootUnderLArm.SetParent(mixLHand, true);
                        _hum.Grip?.HoldSticky(true, HandHold.Fingers(0.018f));
                    }
                    r.enabled = true;
                    continue;
                }

                // 3. Right-hand props (street brooms, walking canes, trays, rackets) -> Mixamo RightHand bone
                Transform rootUnderRArm = procRArm != null ? TopChildUnder(r.transform, procRArm) : null;
                if (rootUnderRArm != null && mixRHand != null && !ContainsAny(rootUnderRArm, known))
                {
                    if (moved.Add(rootUnderRArm))
                    {
                        Vector3 procPalm = procRArm.TransformPoint(new Vector3(0f, -0.29f, 0f));
                        Vector3 palm = _retargeter != null && _retargeter.MixamoRightHand != null
                            ? _retargeter.PalmPosition(false) : mixRHand.position;
                        rootUnderRArm.position += palm - procPalm;
                        rootUnderRArm.SetParent(mixRHand, true);
                        _hum.Grip?.HoldSticky(false, HandHold.Fingers(0.018f));
                    }
                    r.enabled = true;
                    continue;
                }

                _hiddenBodyExtras.Add(r);
            }
            ApplyVisibility(true, force: true);
        }

        private static float HeadTopY(Transform head, HashSet<Renderer> bodyRenderers)
        {
            float top = head.position.y;
            Renderer[] rs = head.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
                if (bodyRenderers.Contains(rs[i])) top = Mathf.Max(top, rs[i].bounds.max.y);
            return top;
        }

        private static bool ContainsAny(Transform t, HashSet<Renderer> set)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) if (set.Contains(rs[i])) return true;
            return false;
        }

        private static bool IsPoliceGear(Transform t)
        {
            for (int depth = 0; depth < 5 && t != null; depth++, t = t.parent)
            {
                if (t.name.StartsWith("PoliceGear_", System.StringComparison.Ordinal)
                    || t.name.StartsWith("CS2Gear_", System.StringComparison.Ordinal)
                    || t.name.StartsWith("WorkGear_", System.StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static Transform TopChildUnder(Transform t, Transform ancestor)
        {
            Transform cur = t;
            while (cur != null && cur.parent != ancestor) cur = cur.parent;
            return cur;
        }

        private static Transform FindChild(Transform t, string suffix)
        {
            if (t.name.EndsWith(suffix)) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform f = FindChild(t.GetChild(i), suffix);
                if (f != null) return f;
            }
            return null;
        }

        public void SetFarDormant(bool dormant)
        {
            if (dormant)
            {
                if (_skinRenderers != null)
                {
                    for (int i = 0; i < _skinRenderers.Length; i++)
                        if (_skinRenderers[i] != null) _skinRenderers[i].enabled = false;
                }
                if (_bodyRenderers != null)
                {
                    for (int i = 0; i < _bodyRenderers.Length; i++)
                        if (_bodyRenderers[i] != null) _bodyRenderers[i].enabled = false;
                }
                if (_anim != null) _anim.enabled = false;
                if (_retargeter != null) _retargeter.enabled = false;
                enabled = false;
            }
            else
            {
                enabled = true;
                ApplyVisibility(true, force: true);
            }
        }

        private void ApplyVisibility(bool showSkin, bool force = false)
        {
            if (!force && showSkin == _showingSkin) return;
            _showingSkin = showSkin;
            if (_bodyRenderers != null)
            {
                for (int i = 0; i < _bodyRenderers.Length; i++)
                    if (_bodyRenderers[i] != null) _bodyRenderers[i].enabled = !showSkin;
            }
            for (int i = 0; i < _hiddenBodyExtras.Count; i++)
            {
                if (_hiddenBodyExtras[i] != null) _hiddenBodyExtras[i].enabled = !showSkin;
            }
            if (_skinRenderers != null)
            {
                for (int i = 0; i < _skinRenderers.Length; i++)
                    if (_skinRenderers[i] != null) _skinRenderers[i].enabled = showSkin;
            }
        }

        private void LateUpdate()
        {
            if (!_started || _hum == null || _anim == null) return;

            if (!_secondAdoptDone && Time.time - _spawnTime > 0.35f)
            {
                _secondAdoptDone = true;
                AdoptLateAccessories();
            }

            if (!_showingSkin) ApplyVisibility(true);
            else if (Time.time - _spawnTime < 2.5f && _bodyRenderers != null && _bodyRenderers.Length > 0 && _bodyRenderers[0] != null && _bodyRenderers[0].enabled)
            {
                // Guard against any external script re-enabling hidden procedural body capsules during spawn setup!
                ApplyVisibility(true, force: true);
            }

            // Distance-throttle Animator evaluation across all platforms while keeping the Mixamo mesh visible!
            PlayerModeController mode = PlayerModeController.Instance;
            bool close = false;
            if (mode != null)
            {
                Vector3 fp = mode.ActiveWorldPosition;
                Vector3 mp = transform.position;
                float dx = mp.x - fp.x;
                float dz = mp.z - fp.z;
                bool isLow = OurWorld.Core.GraphicsProfileManager.Instance != null &&
                             OurWorld.Core.GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
                float animR = isLow ? 34f : 44f;
                float distanceSq = dx * dx + dz * dz;
                bool near = distanceSq <= animR * animR;
                close = distanceSq <= (isLow ? 100f : 324f);
                if (_anim.enabled != near) _anim.enabled = near;
                if (_retargeter != null && _retargeter.enabled != near) _retargeter.enabled = near;
                if (!near) return;
            }

            bool retargetingUpper = _hum.NeedsProceduralRetarget(animatorHandlesCrouchAndRoll: false);
            bool retargetingLegs = retargetingUpper && _hum.NeedsLowerBodyProceduralRetarget(animatorHandlesCrouchAndRoll: false);
            float scale = Mathf.Max(0.25f, transform.lossyScale.y);
            float speed = retargetingLegs ? 0f : (_hum.BridgeSpeed / scale);
            // Brake faster than we accelerate so a stopped actor does not jog in place.
            float change = speed < _smoothedSpeed ? 18f : 12f;
            _smoothedSpeed = Mathf.MoveTowards(_smoothedSpeed, speed, Time.deltaTime * change);
            if (_smoothedSpeed > 0.02f)
            {
                float leg = _anim.humanScale * _anim.transform.lossyScale.y / scale;
                // Children have shorter strides and brisker cadence so feet plant cleanly without sliding.
                float walkNative = GaitMatch.WalkNative * leg * (IsChildModel ? 0.88f : 1f);
                float runNative = _runNativeBase * leg * (IsChildModel ? 0.86f : 1f);
                // All ages share one controller. Shorter legs affect cadence, not its thresholds.
                GaitMatch.Solve(_smoothedSpeed, walkNative, runNative, 1.35f, 3.8f, out float gait, out float rate, _jogNative);
                _anim.SetFloat(SpeedId, gait);
                _anim.speed = rate;
            }
            else
            {
                _anim.SetFloat(SpeedId, 0f);
                _anim.speed = _idleTempo;      // two people standing together never breathe in step
            }

            if (close && !retargetingLegs && _hum.BridgeGrounded && !_hum.MocapActionPlaying &&
                speed > .25f && Time.deltaTime > 0f && Time.deltaTime < .09f && SkinVisible() &&
                !_anim.IsInTransition(0) && _anim.GetCurrentAnimatorStateInfo(0).fullPathHash == LocomotionState)
            {
                bool continuous = _stanceFrame == Time.frameCount - 1;
                _stanceFrame = Time.frameCount;
                float y = transform.position.y;
                _leftStance.Apply(y, scale, speed, Time.deltaTime, continuous);
                _rightStance.Apply(y, scale, speed, Time.deltaTime, continuous);
            }
            else if (close && !retargetingLegs && _stanceFrame == Time.frameCount - 1)
            {
                _stanceFrame = Time.frameCount;
                _leftStance.Ease(scale, Time.deltaTime);
                _rightStance.Ease(scale, Time.deltaTime);
            }
            else if (_stanceFrame != Time.frameCount - 1)
            {
                _leftStance.Forget();
                _rightStance.Forget();
            }

            _anim.SetBool(TalkingId, !retargetingUpper && _hum.BridgeTalking && _smoothedSpeed < 0.35f);
            _anim.SetBool(StartledId, !retargetingUpper && _hum.BridgeStartled && _smoothedSpeed < 0.35f);

            bool waving = !retargetingUpper && _hum.BridgeWaving;
            bool hit = !retargetingUpper && _hum.BridgeHitReact;
            bool punch = !retargetingUpper && _hum.BridgePunch;
            if (waving && !_wasWaving) _anim.SetTrigger(WaveId);
            if (hit && !_wasHit) _anim.SetTrigger(HitReactId);
            if (punch && !_wasPunch) _anim.SetTrigger(PunchId);
            _wasWaving = waving; _wasHit = hit; _wasPunch = punch;
        }
    }
}
