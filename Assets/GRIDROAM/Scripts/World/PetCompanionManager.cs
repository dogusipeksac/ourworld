using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Pillar 4B: Adopted Pet Companion (Dog or Cat) powered by our custom Blender FBX rigs:
    /// - Adopt a loyal Street Dog (Pati / Karamel) or Street Cat (Pamuk / Duman).
    /// - Walks & gallops behind Deniz on foot, hops cleanly into the passenger seat when driving a car!
    /// - Interactive "Top At & Getir" (Play Fetch): tosses a glowing bouncing tennis ball 13m out;
    ///   your pet sprints after it, carries it back, and drops it at Deniz's feet (+15 Energy & +12 Affection)!
    /// - Buy a 3D red-roofed Wooden Pet Doghouse & food bowl for No:48's garden (180 ₺)!
    /// </summary>
    public sealed class PetCompanionManager : MonoBehaviour
    {
        public static PetCompanionManager Instance { get; private set; }

        private static readonly Vector3 DoghousePos = new Vector3(-57.5f, 0.12f, 4.5f);

        private Transform _petRoot;
        public Transform PetRoot => _petRoot;
        private SkeletalClipPlayer _skel;
        private GameObject _vipAccessoriesRoot;
        private GameObject _doghouseGo;
        private GameObject _fetchBallGo;
        private Vector3 _ballPos;
        private Vector3 _ballVel;
        private int _fetchStage; // 0 = idle, 1 = ball airborne/chasing, 2 = returning ball to player
        private bool _wasDriving;
        private readonly List<Material> _mats = new List<Material>(6);

        public bool HasPet => SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.hasAdoptedPet;
        public string PetName => SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.petName : string.Empty;
        public string PetKind => SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.petKind : string.Empty;
        public bool HasDoghouse => SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.petHasDoghouse;
        public int Affection => SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.petAffection : 0;
        public static bool HasVipAccessories => SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.ownsIapVipPetAccessories;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_PetCompanion");
            go.AddComponent<PetCompanionManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            if (HasPet) SpawnPetActor();
            if (HasDoghouse) BuildDoghouseVisual();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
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

        public bool AdoptPet(string kind, string petName, out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) { msg = ""; return false; }

            sm.Data.hasAdoptedPet = true;
            sm.Data.petKind = kind == "cat" ? "cat" : "dog";
            sm.Data.petName = string.IsNullOrEmpty(petName) ? (kind == "cat" ? "Pamuk" : "Pati") : petName;
            sm.Data.petAffection = Mathf.Max(sm.Data.petAffection, 25);
            sm.Save();

            SpawnPetActor();
            NeighborhoodReputation.AddReputation(35);
            GameFeelAudio.PlayMilestoneFanfare();
            msg = en
                ? $"🐾 Adopted {sm.Data.petName}! They will follow you on foot, ride in your car, and play fetch!"
                : $"🐾 {sm.Data.petName} artık senin yoldaşın! Arkandan yürür, arabana biner ve top atınca getirir!";
            PlayerModeController.Instance?.RaiseStatusMessage(msg);
            return true;
        }

        public bool TryBuyDoghouse(out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            if (HasDoghouse) { msg = en ? "Doghouse already installed at No:48!" : "Kulübe zaten No:48 bahçesinde kurulu!"; return false; }
            const int cost = 180;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(cost))
            {
                msg = en ? $"Pet house costs {cost} ₺!" : $"Evcil hayvan kulübesi {cost} ₺!";
                return false;
            }
            sm.Data.petHasDoghouse = true;
            sm.Data.petAffection += 30;
            sm.Save();
            BuildDoghouseVisual();
            GameFeelAudio.PlayMilestoneFanfare();
            msg = en
                ? "🏠 Installed a cozy wooden Pet House & bowl in No:48's garden! (+30 Pet Affection)"
                : "🏠 No:48 bahçesine ahşap kulübe & mama kabı kuruldu! (+30 Sevgi)";
            PlayerModeController.Instance?.RaiseStatusMessage(msg);
            return true;
        }

        public bool ThrowFetchBall(out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            if (!HasPet || _petRoot == null)
            {
                msg = en ? "Adopt a Dog or Cat first!" : "Önce bir Köpek veya Kedi sahiplen!";
                return false;
            }
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.IsDriving || pm.FootController == null)
            {
                msg = en ? "Step outside on foot to play Fetch!" : "Top oynamak için araçtan inip dışarıda durmalısın!";
                return false;
            }

            Transform ft = pm.FootController.transform;
            if (_fetchBallGo != null) Destroy(_fetchBallGo);
            _fetchBallGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _fetchBallGo.name = "PetFetchTennisBall";
            _fetchBallGo.transform.localScale = Vector3.one * (HasVipAccessories ? 0.25f : 0.22f);
            Destroy(_fetchBallGo.GetComponent<Collider>());
            _fetchBallGo.GetComponent<Renderer>().sharedMaterial = HasVipAccessories
                ? MakeMat(new Color(1.00f, 0.84f, 0.22f), new Color(1.00f, 0.78f, 0.16f) * 1.45f)
                : MakeMat(new Color(0.78f, 0.98f, 0.18f), new Color(0.68f, 0.90f, 0.12f) * 1.1f);

            _ballPos = ft.position + Vector3.up * 1.35f + ft.forward * 0.8f;
            _ballVel = ft.forward * 11.5f + Vector3.up * 4.8f;
            _fetchBallGo.transform.position = _ballPos;
            _fetchStage = 1;

            GameFeelAudio.PlayUiClick();
            NeighborhoodConsequenceSystem.EnsureInstance()?.PlayDogBark(0.55f);
            NpcSpeechBubbleManager.Say(_petRoot, PetName, PetKind == "cat" ? "Miyav!! 🎾" : "Hav hav!! 🎾", 2.4f, NpcBubbleMood.Friendly, 1.15f);
            msg = en ? $"🎾 Tossed the ball — {PetName} is sprinting after it!" : $"🎾 Topu attın — {PetName} peşinden koşuyor!";
            pm.RaiseStatusMessage(msg);
            return true;
        }

        private void SpawnPetActor()
        {
            if (_petRoot != null) Destroy(_petRoot.gameObject);
            _skel = null;

            GameObject go = new GameObject($"AdoptedPet_{PetName}");
            go.transform.SetParent(transform, false);
            _petRoot = go.transform;

            PlayerModeController pm = PlayerModeController.Instance;
            Vector3 startPos = pm != null ? pm.ActiveWorldPosition + Vector3.right * 1.4f : new Vector3(-56f, 0.15f, 4f);
            _petRoot.position = startPos;

            string modelName = PetKind == "cat" ? "OW_StreetCat" : "OW_StreetDog";
            float petScale = PetKind == "cat" ? 1.05f : 0.88f;
            GameObject fbx = OurWorldModelLibrary.InstantiateModel(modelName, _petRoot, Vector3.zero, Quaternion.identity, Vector3.one * petScale, removeColliders: true);
            if (fbx != null)
            {
                _skel = fbx.GetComponentInChildren<SkeletalClipPlayer>();
            }
            else
            {
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.transform.SetParent(_petRoot, false);
                body.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                body.transform.localScale = new Vector3(0.36f, 0.45f, 0.36f);
                Destroy(body.GetComponent<Collider>());
                body.GetComponent<Renderer>().sharedMaterial = MakeMat(PetKind == "cat" ? new Color(0.95f, 0.62f, 0.22f) : new Color(0.76f, 0.52f, 0.26f));
            }

            // Cute Turquoise Companion Collar Ring!
            GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.transform.SetParent(_petRoot, false);
            collar.transform.localPosition = new Vector3(0f, PetKind == "cat" ? 0.34f : 0.48f, 0.22f);
            collar.transform.localScale = new Vector3(0.24f, 0.04f, 0.24f);
            Destroy(collar.GetComponent<Collider>());
            collar.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(0.18f, 0.88f, 0.82f), new Color(0.14f, 0.80f, 0.74f) * 0.8f);

            RefreshVipAccessories();
        }

        public void RefreshVipAccessories()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool vip = d != null && d.ownsIapVipPetAccessories;

            if (_petRoot != null)
            {
                if (_vipAccessoriesRoot != null) Destroy(_vipAccessoriesRoot);
                if (vip && (d.equipVipPetCrown || d.equipVipPetCollarBowtie))
                {
                    _vipAccessoriesRoot = new GameObject("VipPetAccessoriesRoot");
                    _vipAccessoriesRoot.transform.SetParent(_petRoot, false);

                    Material goldMat = MakeMat(new Color(1.00f, 0.82f, 0.22f), new Color(0.45f, 0.32f, 0.05f));
                    Material rubyMat = MakeMat(new Color(0.92f, 0.16f, 0.28f), new Color(0.48f, 0.06f, 0.12f));
                    bool isCat = PetKind == "cat";

                    if (d.equipVipPetCrown)
                    {
                        float headY = isCat ? 0.58f : 0.78f;
                        float headZ = isCat ? 0.28f : 0.38f;
                        GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        band.name = "VipCrownBand";
                        Destroy(band.GetComponent<Collider>());
                        band.transform.SetParent(_vipAccessoriesRoot.transform, false);
                        band.transform.localPosition = new Vector3(0f, headY, headZ);
                        band.transform.localScale = new Vector3(0.16f, 0.04f, 0.16f);
                        band.GetComponent<Renderer>().sharedMaterial = goldMat;

                        for (int p = -1; p <= 1; p++)
                        {
                            GameObject jewel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            jewel.name = "VipCrownJewel_" + p;
                            Destroy(jewel.GetComponent<Collider>());
                            jewel.transform.SetParent(_vipAccessoriesRoot.transform, false);
                            jewel.transform.localPosition = new Vector3(p * 0.055f, headY + 0.06f, headZ + (p == 0 ? 0.04f : -0.02f));
                            jewel.transform.localScale = Vector3.one * (p == 0 ? 0.055f : 0.042f);
                            jewel.GetComponent<Renderer>().sharedMaterial = p == 0 ? rubyMat : goldMat;
                        }
                    }

                    if (d.equipVipPetCollarBowtie)
                    {
                        float neckY = isCat ? 0.35f : 0.49f;
                        GameObject goldRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        goldRing.name = "VipGoldCollar";
                        Destroy(goldRing.GetComponent<Collider>());
                        goldRing.transform.SetParent(_vipAccessoriesRoot.transform, false);
                        goldRing.transform.localPosition = new Vector3(0f, neckY, 0.23f);
                        goldRing.transform.localScale = new Vector3(0.265f, 0.05f, 0.265f);
                        goldRing.GetComponent<Renderer>().sharedMaterial = goldMat;

                        for (int s = -1; s <= 1; s += 2)
                        {
                            GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            wing.name = s < 0 ? "VipBowtieL" : "VipBowtieR";
                            Destroy(wing.GetComponent<Collider>());
                            wing.transform.SetParent(_vipAccessoriesRoot.transform, false);
                            wing.transform.localPosition = new Vector3(s * 0.055f, neckY - 0.02f, 0.36f);
                            wing.transform.localRotation = Quaternion.Euler(0f, 0f, s * 16f);
                            wing.transform.localScale = new Vector3(0.09f, 0.065f, 0.04f);
                            wing.GetComponent<Renderer>().sharedMaterial = rubyMat;
                        }
                    }
                }
            }

            if (HasDoghouse)
            {
                if (_doghouseGo != null) { Destroy(_doghouseGo); _doghouseGo = null; }
                BuildDoghouseVisual();
            }
        }

        private void BuildDoghouseVisual()
        {
            if (_doghouseGo != null) return;
            _doghouseGo = new GameObject("No48_PetDoghouse");
            _doghouseGo.transform.SetParent(transform, false);
            _doghouseGo.transform.position = DoghousePos;

            bool vip = HasVipAccessories;
            uint houseTint = vip ? WorldKit.Tint(new Color32(242, 235, 220, 255), 3) : 0u;
            GameObject kitHouse = WorldKit.Place("Prop_PetDoghouse", _doghouseGo.transform, Vector3.zero, 0f, houseTint);
            if (kitHouse != null)
            {
                if (!WorldKit.AddShapeColliders(kitHouse, "Prop_PetDoghouse"))
                {
                    WorldKit.Solid("DoghouseSolid", _doghouseGo.transform, new Vector3(0f, 0.48f, 0f), new Vector3(0.95f, 0.96f, 1.15f));
                }
                WorldKit.Place("Prop_PetBowl", _doghouseGo.transform, new Vector3(0.76f, 0f, 0.42f), 0f, houseTint, shadows: false);
                WorldPlacementValidator.AuditBuilt("PetDoghouse", _doghouseGo.transform);
                return;
            }

            Material wood = MakeMat(vip ? new Color(0.95f, 0.92f, 0.86f) : new Color(0.62f, 0.40f, 0.22f));
            Material roofMat = vip
                ? MakeMat(new Color(0.98f, 0.78f, 0.20f), new Color(0.32f, 0.22f, 0.03f))
                : MakeMat(new Color(0.82f, 0.22f, 0.18f));
            Material dark = MakeMat(new Color(0.10f, 0.08f, 0.08f));
            Material bowlMat = vip
                ? MakeMat(new Color(1.00f, 0.84f, 0.24f), new Color(0.35f, 0.24f, 0.04f))
                : MakeMat(new Color(0.20f, 0.78f, 0.86f));

            MakeBox(_doghouseGo.transform, "Cabin", new Vector3(0f, 0.48f, 0f), new Vector3(1.1f, 0.92f, 1.25f), wood, true);
            MakeBox(_doghouseGo.transform, "Doorway", new Vector3(0f, 0.36f, 0.63f), new Vector3(0.48f, 0.62f, 0.06f), dark, false);
            MakeBox(_doghouseGo.transform, "RoofL", new Vector3(-0.34f, 1.06f, 0f), new Vector3(0.84f, 0.10f, 1.45f), roofMat, false).transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
            MakeBox(_doghouseGo.transform, "RoofR", new Vector3( 0.34f, 1.06f, 0f), new Vector3(0.84f, 0.10f, 1.45f), roofMat, false).transform.localRotation = Quaternion.Euler(0f, 0f, -28f);

            GameObject bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bowl.transform.SetParent(_doghouseGo.transform, false);
            bowl.transform.localPosition = new Vector3(0.85f, 0.08f, 0.45f);
            bowl.transform.localScale = new Vector3(0.36f, 0.08f, 0.36f);
            Destroy(bowl.GetComponent<Collider>());
            bowl.GetComponent<Renderer>().sharedMaterial = bowlMat;
            WorldPlacementValidator.AuditBuilt("PetDoghouse", _doghouseGo.transform);
        }

        private static GameObject MakeBox(Transform p, string n, Vector3 pos, Vector3 scl, Material m, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scl;
            if (!col) Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        private void Update()
        {
            if (_petRoot == null) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null) return;

            float dt = Time.deltaTime;

            // Hide during Tactical Arena matches cleanly
            bool inArena = TacticalArenaMatch.Instance != null && TacticalArenaMatch.Instance.CurrentPhase != TacticalArenaMatch.Phase.Idle;
            if (_petRoot.gameObject.activeSelf == inArena) _petRoot.gameObject.SetActive(!inArena);
            if (inArena) return;

            // 1. Riding inside the passenger seat when Deniz drives a car!
            if (pm.IsDriving && pm.CurrentVehicle != null)
            {
                _wasDriving = true;
                Transform carTr = pm.CurrentVehicle.transform;
                _petRoot.position = carTr.TransformPoint(new Vector3(0.46f, 0.62f, 0.18f));
                _petRoot.rotation = carTr.rotation;
                _petRoot.localScale = Vector3.one * 0.72f;
                return;
            }

            if (_wasDriving)
            {
                _wasDriving = false;
                _petRoot.localScale = Vector3.one;
                _petRoot.position = pm.ActiveWorldPosition + Vector3.right * 1.35f;
            }

            // 2. Fetch Ball Physics & Chase Loop!
            if (_fetchStage > 0 && _fetchBallGo != null)
            {
                if (_fetchStage == 1)
                {
                    _ballVel.y -= 15f * dt;
                    _ballPos += _ballVel * dt;
                    if (_ballPos.y < 0.16f)
                    {
                        _ballPos.y = 0.16f;
                        _ballVel.y = Mathf.Abs(_ballVel.y) * 0.45f;
                        _ballVel.x *= 0.80f;
                        _ballVel.z *= 0.80f;
                    }
                    _fetchBallGo.transform.position = _ballPos;

                    MovePetToward(_ballPos, 8.2f, dt);
                    Vector3 db = _petRoot.position - _ballPos;
                    db.y = 0f;
                    if (db.sqrMagnitude <= 1.25f)
                    {
                        _fetchStage = 2;
                        GameFeelAudio.PlayUiClick();
                    }
                    return;
                }
                else if (_fetchStage == 2)
                {
                    // Carry ball in mouth back to Deniz!
                    _fetchBallGo.transform.position = _petRoot.position + _petRoot.forward * 0.48f + Vector3.up * 0.36f;
                    Vector3 pPos = pm.ActiveWorldPosition;
                    MovePetToward(pPos, 7.6f, dt);
                    Vector3 dp = _petRoot.position - pPos;
                    dp.y = 0f;
                    if (dp.sqrMagnitude <= 2.4f)
                    {
                        Destroy(_fetchBallGo);
                        _fetchBallGo = null;
                        _fetchStage = 0;
                        SaveManager sm = SaveManager.Instance;
                        if (sm != null && sm.Data != null)
                        {
                            sm.Data.petAffection += 12;
                            sm.Save();
                        }
                        PlayerNeedsController.Instance?.RestoreEnergy(15f);
                        NeighborhoodReputation.AddReputation(10);
                        GameFeelAudio.PlayCoinChime();
                        GameFeelAudio.SpawnBurst(_petRoot.position + Vector3.up * 0.7f, new Color(0.98f, 0.82f, 0.24f), 12, 0.55f);
                        bool en = LocalizationService.IsEnglish;
                        NpcSpeechBubbleManager.Say(_petRoot, PetName, en ? "Brought it back! 🐾♥" : "Getirdim! 🐾♥", 2.6f, NpcBubbleMood.Friendly, 1.1f);
                        pm.RaiseStatusMessage(en
                            ? $"🎾 {PetName} brought the ball back! +15 Energy · +12 Affection · +10 Rep!"
                            : $"🎾 {PetName} topu getirdi! +15 Enerji · +12 Sevgi · +10 Saygınlık!");
                    }
                    return;
                }
            }

            // 3. Loyal Foot Follow with smooth gallop catch-up
            Vector3 followTarget = pm.ActiveWorldPosition - (pm.FootController != null ? pm.FootController.transform.forward * 1.4f : Vector3.zero)
                                   + (pm.FootController != null ? pm.FootController.transform.right * 1.1f : Vector3.right);
            Vector3 delta = followTarget - _petRoot.position;
            delta.y = 0f;
            float dist = delta.magnitude;

            if (dist > 34f)
            {
                // Snap nearby after Fast Travel / Metro ride
                _petRoot.position = followTarget;
            }
            else if (dist > 1.35f)
            {
                float spd = dist > 5.5f ? 7.4f : 3.8f;
                MovePetToward(followTarget, spd, dt);
            }
        }

        private void MovePetToward(Vector3 target, float speed, float dt)
        {
            Vector3 d = target - _petRoot.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            Vector3 dir = d.normalized;
            _petRoot.rotation = Quaternion.Slerp(_petRoot.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-10f * dt));
            Vector3 next = _petRoot.position + dir * (speed * dt);
            if (Physics.Raycast(next + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.65f)
            {
                next.y = hit.point.y + 0.04f;
            }
            _petRoot.position = next;
        }
    }
}
