using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Pillar 2B: Sultanbeyli Lake Rowboat & Speedboat Boating, Hidden Pine Island & Buoy Slalom Race:
    /// - Builds a south boat rental dock beside Sultanbeyli Lake pier (-179, 0.42, -3.5) with moored Rowboat & Speedboat.
    /// - Builds a scenic Hidden Pine Island at (-214, 0.22, 8.5) with a glowing Treasure Chest (+350 TL discovery).
    /// - Smooth buoyant boat controls (WASD / Mobile Joystick + Turbo Boost + Exit to Pier) & 8-Buoy Speedboat Slalom (+250 TL)!
    /// </summary>
    public sealed class LakeBoatingManager : MonoBehaviour
    {
        public static LakeBoatingManager Instance { get; private set; }

        public static readonly Vector3 LakeCenter = new Vector3(-198f, 0.08f, 0f);
        public static readonly Vector3 BoatDockPos = new Vector3(-179f, 0.42f, -3.4f);
        public static readonly Vector3 HiddenIslandPos = new Vector3(-214f, 0.22f, 8.5f);

        private static readonly Vector3[] SlalomBuoys =
        {
            new Vector3(-190f, 0.14f, -10f),
            new Vector3(-206f, 0.14f, -12f),
            new Vector3(-218f, 0.14f,  -4f),
            new Vector3(-205f, 0.14f,   4f),
            new Vector3(-214f, 0.14f,  16.2f),
            new Vector3(-198f, 0.14f,  15f),
            new Vector3(-186f, 0.14f,   9f),
            new Vector3(-184f, 0.14f,  -5f)
        };

        public bool IsBoating => _isBoating;

        public static bool HasVipYacht =>
            SaveManager.Instance != null && SaveManager.Instance.Data != null &&
            SaveManager.Instance.Data.ownsIapLuxuryGarageBoat && SaveManager.Instance.Data.equipVipYachtTrim;

        private bool _isBoating;
        private bool _isSpeedboat;
        private float _boatSpeed;
        private float _boatYaw;
        private Transform _boatRoot;
        private Transform _dockVisualBoat;
        private float _wakeTimer;

        // Hidden Island Chest & Slalom Race
        private GameObject _islandChestGo;
        private bool _slalomActive;
        private int _buoyIdx;
        private float _slalomTimer;
        private GameObject _activeBuoyGo;

        // Boating HUD
        private Canvas _canvas;
        private GameObject _boatHud;
        private Text _boatHudText;
        private Button _slalomBtn;
        private Text _slalomBtnLabel;

        private bool _subscribed;
        private Material _buoyMat;
        private readonly List<Material> _mats = new List<Material>(10);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_LakeBoating");
            go.AddComponent<LakeBoatingManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildDockAndHiddenIsland();
            BuildBoatHud();
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_isBoating) ExitBoatToPier();
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            _mats.Clear();
            _buoyMat = null;
            if (Instance == this)
            {
                Shader.SetGlobalVector(BoatPose, Vector4.zero);
                Shader.SetGlobalFloat(BoatWake, 0f);
                Instance = null;
            }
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

        private void BuildDockAndHiddenIsland()
        {
            Material gold = MakeMat(new Color(0.98f, 0.78f, 0.20f), new Color(0.95f, 0.72f, 0.16f) * 0.9f);

            // 1. South Boat Rental Finger Dock next to Sultanbeyli Pier
            GameObject dock = new GameObject("LakeBoatRentalDock");
            dock.transform.SetParent(transform, false);
            dock.transform.position = BoatDockPos;

            var deck = new GameObject("RentalDeck");
            deck.transform.SetParent(dock.transform, false);
            deck.transform.localPosition = Vector3.forward * .05f;
            deck.AddComponent<BoxCollider>().size = new Vector3(4.6f, .16f, 2.5f);

            // Moored Speedboat Visual (upgrades to VIP Golden Yacht when Luxury Garage & Yacht Pack is owned)
            RebuildDockBoatVisual();

            SphereCollider trigCol = dock.AddComponent<SphereCollider>();
            trigCol.isTrigger = true;
            trigCol.radius = 3.2f;
            InteractableTrigger trig = dock.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "lake_boat_rental", "Gölet Tekne İskelesi", 3.4f);
            trig.SetCustomPrompt("Sürat Teknesi / Sandal Kirala (30 ₺ · Gizli Ada & Parkur)", "Rent Speedboat / Rowboat (30 ₺ · Hidden Island & Race)");

            // 2. Hidden Pine Island in NW Sultanbeyli Lake (-214, 0.22, 8.5)
            GameObject island = new GameObject("Sultanbeyli_HiddenLakeIsland");
            island.transform.SetParent(transform, false);
            island.transform.position = HiddenIslandPos;

            // LakeScenery builds the island collider from its visible slopes.
            // Hidden Island Golden Treasure Chest (if not yet discovered)
            bool alreadyFound = SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.discoveredLakeIsland;
            if (!alreadyFound)
            {
                _islandChestGo = new GameObject("HiddenIsland_TreasureChest");
                _islandChestGo.transform.SetParent(island.transform, false);
                _islandChestGo.transform.localPosition = new Vector3(1.2f, 0.46f, -0.4f);
                GameObject chest = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chest.transform.SetParent(_islandChestGo.transform, false);
                chest.transform.localScale = new Vector3(0.95f, 0.62f, 0.62f);
                Destroy(chest.GetComponent<Collider>());
                chest.GetComponent<Renderer>().sharedMaterial = gold;
            }
            WorldPlacementValidator.AuditBuilt("LakeBoatDock", dock.transform); WorldPlacementValidator.AuditBuilt("LakeHiddenIsland", island.transform);
        }

        public void RefreshVipYachtVisuals()
        {
            RebuildDockBoatVisual();
        }

        static readonly int BoatPose = Shader.PropertyToID("_GridroamLakeBoat");

        static readonly int BoatWake = Shader.PropertyToID("_GridroamLakeWake");

        static void UpdateBoatShadow(Transform boat, float speed = 0f)
        {
            var f = boat.forward;
            var p = boat.position;
            Shader.SetGlobalFloat(BoatWake, Mathf.Clamp(speed / 5f, -1f, 1f));
            Shader.SetGlobalVector(BoatPose, new Vector4(p.x, p.z, f.x, f.z));
        }

        private void RebuildDockBoatVisual()
        {
            bool wasHidden = _dockVisualBoat != null && !_dockVisualBoat.gameObject.activeSelf;
            if (_dockVisualBoat != null) Destroy(_dockVisualBoat.gameObject);
            bool vip = HasVipYacht;
            _dockVisualBoat = BuildBoatMesh(transform, vip ? "Moored_VipGoldenYacht" : "Moored_LakeSpeedboat",
                new Vector3(-184.5f, 0.10f, -5.2f), new Color(.08f,.48f,.53f), vipTrim: vip);
            if (wasHidden) _dockVisualBoat.gameObject.SetActive(false);
            else UpdateBoatShadow(_dockVisualBoat);
        }

        private Transform BuildBoatMesh(Transform parent, string name, Vector3 pos, Color stripe, bool vipTrim = false)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = pos;

            b.AddComponent<LakeScenery>().BuildBoat(vipTrim, vipTrim ? new Color(.96f,.78f,.22f) : stripe);

            if (vipTrim)
            {
                // VIP Yacht Windshield Arch + Glowing Cyan Stern Beacon
                Material glass = MakeMat(new Color(0.14f, 0.72f, 0.92f), new Color(0.06f, 0.34f, 0.48f));
                GameObject shield = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shield.name = "VipYachtWindshield";
                shield.transform.SetParent(b.transform, false);
                shield.transform.localPosition = new Vector3(0f, 0.72f, 0.85f);
                shield.transform.localRotation = Quaternion.Euler(-26f, 0f, 0f);
                shield.transform.localScale = new Vector3(1.54f, 0.36f, 0.08f);
                Destroy(shield.GetComponent<Collider>());
                shield.GetComponent<Renderer>().sharedMaterial = glass;

                GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                beacon.name = "VipYachtBeacon";
                beacon.transform.SetParent(b.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 0.92f, -1.95f);
                beacon.transform.localScale = Vector3.one * 0.22f;
                Destroy(beacon.GetComponent<Collider>());
                beacon.GetComponent<Renderer>().sharedMaterial = MakeMat(new Color(1f, 0.86f, 0.28f), new Color(1f, 0.82f, 0.20f) * 1.6f);
            }

            return b.transform;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig != null && trig.InteractableId == "lake_boat_rental")
            {
                BoardBoat(speedboat: true);
            }
        }

        public bool BoardBoat(bool speedboat)
        {
            if (_isBoating) return true;
            if (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing) return false;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null) return false;

            bool en = LocalizationService.IsEnglish;
            bool vipYacht = HasVipYacht;
            bool freeWithCabin = vipYacht || (SaveManager.Instance != null && SaveManager.Instance.Data != null &&
                                 SaveManager.Instance.Data.ownedPropertyIds != null &&
                                 SaveManager.Instance.Data.ownedPropertyIds.Contains("prop_lake_cabin"));
            const int rentFee = 30;
            if (!freeWithCabin && SaveManager.Instance != null && !SaveManager.Instance.TrySpend(rentFee))
            {
                pm.RaiseStatusMessage(en ? $"Boat rental costs {rentFee} ₺!" : $"Tekne kiralama {rentFee} ₺!");
                return false;
            }

            if (pm.IsDriving) pm.TryExitVehicle();
            _isBoating = true;
            _isSpeedboat = speedboat || vipYacht;
            _boatSpeed = 0f;
            _boatYaw = -90f;
            _slalomActive = false;

            if (_dockVisualBoat != null) _dockVisualBoat.gameObject.SetActive(false);
            _boatRoot = BuildBoatMesh(transform, vipYacht ? "ActiveVipGoldenYacht" : "ActivePlayerBoat",
                new Vector3(-185f, 0.10f, -5.0f),
                speedboat ? new Color(.96f,.34f,.18f) : new Color(.08f,.48f,.53f),
                vipTrim: vipYacht);
            _boatRoot.rotation = Quaternion.Euler(0f, _boatYaw, 0f);

            pm.FootController.SetSeatedState(true);
            pm.FootController.Humanoid?.SetSitting(true, driving: false);
            pm.FootController.TeleportTo(_boatRoot.position + Vector3.up * 0.45f, _boatRoot.rotation);

            if (_hudEnglish != LocalizationService.IsEnglish) { Destroy(_canvas.gameObject); BuildBoatHud(); }
            _boatHud.SetActive(true);
            RefreshBoatHud();
            GameFeelAudio.PlayCoinChime();
            pm.RaiseStatusMessage(en
                ? "🚤 Boating on Emerald Lake! Explore the NW Hidden Island or tap Buoy Race!"
                : "🚤 Zümrüt Göleti'ne açıldın! Kuzeybatıdaki Gizli Ada'yı keşfet veya Su Parkuru'na başla!");
            return true;
        }

        public void ExitBoatToPier() => EndBoating(toPier: true);

        private void EndBoating(bool toPier)
        {
            if (!_isBoating) return;
            _isBoating = false;
            _slalomActive = false;
            if (_activeBuoyGo != null) Destroy(_activeBuoyGo);
            if (_boatRoot != null) Destroy(_boatRoot.gameObject);
            if (_dockVisualBoat != null)
            {
                _dockVisualBoat.gameObject.SetActive(true);
                UpdateBoatShadow(_dockVisualBoat);
            }
            if (_boatHud != null) _boatHud.SetActive(false);

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null && pm.FootController != null)
            {
                pm.FootController.Humanoid?.SetSitting(false);
                pm.FootController.SetSeatedState(false);
                if (toPier) pm.FootController.TeleportTo(new Vector3(-175.5f, 0.56f, 0f), Quaternion.Euler(0f, 90f, 0f));
            }
            if (toPier) GameFeelAudio.PlayUiClick();
        }

        public void StartBuoySlalomRace()
        {
            if (!_isBoating && !BoardBoat(speedboat: true)) return;
            _slalomActive = true;
            _buoyIdx = 0;
            _slalomTimer = 0f;
            SpawnActiveBuoy(SlalomBuoys[0]);
            GameFeelAudio.PlayMilestoneFanfare();
            RefreshBoatHud();
        }

        private void SpawnActiveBuoy(Vector3 pos)
        {
            if (_activeBuoyGo != null) Destroy(_activeBuoyGo);
            if (_buoyMat == null)
            {
                _buoyMat = MakeMat(new Color(1.0f, 0.52f, 0.12f), new Color(1.0f, 0.48f, 0.10f) * 1.9f);
            }
            _activeBuoyGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _activeBuoyGo.name = "ActiveLakeBuoy";
            _activeBuoyGo.transform.SetParent(transform, false);
            _activeBuoyGo.transform.position = pos;
            _activeBuoyGo.transform.localScale = new Vector3(2.4f, 0.9f, 2.4f);
            Destroy(_activeBuoyGo.GetComponent<Collider>());
            _activeBuoyGo.GetComponent<Renderer>().sharedMaterial = _buoyMat;
        }

        private void Update()
        {
            if (!_isBoating || _boatRoot == null) return;
            bool rodOut = OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing;
            if (_boatHud != null && _boatHud.activeSelf == rodOut) _boatHud.SetActive(!rodOut);
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null) return;
            // Something else moved the player away (fast travel, menu teleport, mission): the trip is over.
            if (pm.CurrentMode != ControlMode.OnFoot || (pm.FootController.transform.position - _boatRoot.position).sqrMagnitude > 12f * 12f)
            {
                EndBoating(toPier: false);
                return;
            }
            if (pm.IsModalLocked) return;

            float dt = Time.deltaTime;
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y = 1f;
                else if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y = -1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x = 1f;
                else if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x = -1f;
            }

            float maxSpd = _isSpeedboat ? (HasVipYacht ? 16.7f : 14.5f) : 7.5f;
            float targetSpd = move.y * maxSpd;
            _boatSpeed = Mathf.Lerp(_boatSpeed, targetSpd, 1f - Mathf.Exp(-3.2f * dt));
            float turnRate = _isSpeedboat ? 96f : 72f;
            _boatYaw += move.x * turnRate * dt * (0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(_boatSpeed) / 5f));

            Quaternion rot = Quaternion.Euler(Mathf.Sin(Time.time * 2.8f) * 2.2f - _boatSpeed * 0.25f, _boatYaw, -move.x * 5.5f);
            _boatRoot.rotation = rot;

            Vector3 fwd = Quaternion.Euler(0f, _boatYaw, 0f) * Vector3.forward;
            Vector3 next = _boatRoot.position + fwd * (_boatSpeed * dt);

            // Clamp smoothly inside the elliptical Sultanbeyli Lake water bounds!
            float nx = (next.x - LakeCenter.x) / 25.0f;
            float nz = (next.z - LakeCenter.z) / 18.2f;
            float r2 = nx * nx + nz * nz;
            if (r2 > 1f)
            {
                float inv = 1f / Mathf.Sqrt(r2);
                next.x = LakeCenter.x + nx * inv * 25.0f;
                next.z = LakeCenter.z + nz * inv * 18.2f;
                _boatSpeed *= 0.65f;
            }
            // Push boat smoothly outside the Hidden Pine Island shoreline ellipse so it never drives through land
            float ix = (next.x - HiddenIslandPos.x) / 6.2f;
            float iz = (next.z - HiddenIslandPos.z) / 5.7f;
            float ir2 = ix * ix + iz * iz;
            if (ir2 < 1f)
            {
                if (ir2 < 0.0001f) { ix = 1f; iz = 0f; ir2 = 1f; }
                float invI = 1f / Mathf.Sqrt(ir2);
                next.x = HiddenIslandPos.x + ix * invI * 6.2f;
                next.z = HiddenIslandPos.z + iz * invI * 5.7f;
                _boatSpeed *= 0.55f;
            }
            next.y = 0.10f + Mathf.Sin(Time.time * 3.1f) * 0.045f;
            _boatRoot.position = next;
            UpdateBoatShadow(_boatRoot, _boatSpeed);

            // Ride player cleanly inside the boat
            pm.FootController.TeleportTo(next + Vector3.up * 0.48f, Quaternion.Euler(0f, _boatYaw, 0f));

            // Wake splash particles while moving
            _wakeTimer -= dt;
            if (_wakeTimer <= 0f && Mathf.Abs(_boatSpeed) > 3.5f)
            {
                _wakeTimer = 0.22f;
                VisualEffectsManager.SpawnWaterSplash(next - fwd * 2.1f, bigDive: false);
            }

            // Check Hidden Lake Island Discovery!
            if (_islandChestGo != null)
            {
                Vector3 dIsl = next - HiddenIslandPos;
                dIsl.y = 0f;
                if (dIsl.sqrMagnitude <= 46f)
                {
                    Destroy(_islandChestGo);
                    _islandChestGo = null;
                    SaveManager sm = SaveManager.Instance;
                    if (sm != null && sm.Data != null)
                    {
                        sm.Data.discoveredLakeIsland = true;
                        sm.AddMoney(350);
                        sm.Save();
                    }
                    NeighborhoodReputation.AddReputation(50);
                    GameFeelAudio.PlayMilestoneFanfare();
                    GameFeelAudio.SpawnBurst(HiddenIslandPos + Vector3.up * 1.0f, new Color(1f, 0.82f, 0.20f), 18, 0.85f);
                    bool en = LocalizationService.IsEnglish;
                    pm.RaiseStatusMessage(en
                        ? "🏝️ DISCOVERED HIDDEN LAKE ISLAND! Opened the pine chest (+350 ₺ & +50 Rep)!"
                        : "🏝️ GİZLİ GÖLET ADASI KEŞFEDİLDİ! Çam sandığından +350 ₺ & +50 Saygınlık kazandın!");
                }
            }

            // Check Buoy Slalom Race
            if (_slalomActive)
            {
                _slalomTimer += dt;
                if (_activeBuoyGo != null)
                {
                    Vector3 db = next - SlalomBuoys[_buoyIdx];
                    db.y = 0f;
                    if (db.sqrMagnitude <= 20f)
                    {
                        GameFeelAudio.PlayCoinChime();
                        _buoyIdx++;
                        if (_buoyIdx >= SlalomBuoys.Length)
                        {
                            _slalomActive = false;
                            Destroy(_activeBuoyGo);
                            SaveManager sm = SaveManager.Instance;
                            if (sm != null && sm.Data != null)
                            {
                                sm.Data.boatRacesWon++;
                                sm.AddMoney(250);
                                sm.Save();
                            }
                            NeighborhoodReputation.AddReputation(40);
                            GameFeelAudio.PlayMilestoneFanfare();
                            bool en = LocalizationService.IsEnglish;
                            pm.RaiseStatusMessage(en
                                ? $"🏆 LAKE BOAT SLALOM COMPLETE ({_slalomTimer:0.0}s)! Earned +250 ₺ & +40 Rep!"
                                : $"🏆 SU ÜSTÜ TEKNE PARKURU TAMAMLANDI ({_slalomTimer:0.0}sn)! +250 ₺ & +40 Saygınlık!");
                        }
                        else
                        {
                            SpawnActiveBuoy(SlalomBuoys[_buoyIdx]);
                        }
                    }
                }
            }

            RefreshBoatHud();
        }

        private float _nextBoatHud;
        private void RefreshBoatHud()
        {
            if (_boatHudText == null || Time.unscaledTime < _nextBoatHud) return;
            _nextBoatHud = Time.unscaledTime + .25f;
            bool en = LocalizationService.IsEnglish;
            float knots = Mathf.Abs(_boatSpeed) * 2.2f;
            if (_slalomActive)
            {
                int shownBuoy = Mathf.Min(SlalomBuoys.Length, _buoyIdx + 1);
                _boatHudText.text = en
                    ? $"<b>BOAT SLALOM RACE</b> · Buoy {shownBuoy}/{SlalomBuoys.Length} · {_slalomTimer:0.0}s · {knots:0} kt"
                    : $"<b>TEKNE ŞAMANDIRA PARKURU</b> · {shownBuoy}/{SlalomBuoys.Length} · {_slalomTimer:0.0}sn · {knots:0} knot";
            }
            else
            {
                _boatHudText.text = en
                    ? $"<b>LAKE BOAT</b> · {knots:0} kt\nLook for Hidden Island, north-west"
                    : $"<b>GÖLET TEKNESİ</b> · {knots:0} knot\nGizli Ada'yı ara: kuzeybatıda";
            }
            if (_slalomBtn != null) _slalomBtn.gameObject.SetActive(!_slalomActive);
        }

        private bool _hudEnglish;

        private void BuildBoatHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_LakeBoating", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 167;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform boatSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            _boatHud = new GameObject("BoatHudBar", typeof(RectTransform), typeof(Image));
            _boatHud.transform.SetParent(boatSafe, false);
            RectTransform rt = (RectTransform)_boatHud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -78f); rt.sizeDelta = new Vector2(740f, 78f);
            OurWorldUiKit.ApplyRounded(_boatHud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.11f, 0.18f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_boatHud.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentTeal);
            OurWorldItemIcons.AttachLeftIconBadge(_boatHud.transform, OurWorldItemIcons.Get(OurWorldIconId.Speedboat), 54f, 10f, OurWorldUiKit.AccentTeal);

            _boatHudText = OurWorldUiKit.CreateStretchText("BoatTxt", _boatHud.transform, "", 18, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft, 76f, 6f);
            _boatHudText.supportRichText = true;
            _boatHudText.rectTransform.offsetMax = new Vector2(-296f, -6f);

            bool en = _hudEnglish = LocalizationService.IsEnglish;
            _slalomBtn = OurWorldUiKit.CreatePillButton("BtnSlalom", _boatHud.transform, en ? "Buoy Race" : "Su Parkuru", 17,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _slalomBtnLabel, StartBuoySlalomRace);
            RectTransform slrt = (RectTransform)_slalomBtn.transform;
            slrt.anchorMin = slrt.anchorMax = slrt.pivot = new Vector2(1f, 0.5f);
            slrt.anchoredPosition = new Vector2(-142f, 0f); slrt.sizeDelta = new Vector2(146f, 52f);

            Button exitBtn = OurWorldUiKit.CreatePillButton("BtnDock", _boatHud.transform, en ? "Dock" : "İskeleye İn", 17,
                new Color(0.56f, 0.18f, 0.18f), Color.white, Color.clear, out _, ExitBoatToPier);
            RectTransform exrt = (RectTransform)exitBtn.transform;
            exrt.anchorMin = exrt.anchorMax = exrt.pivot = new Vector2(1f, 0.5f);
            exrt.anchoredPosition = new Vector2(-12f, 0f); exrt.sizeDelta = new Vector2(122f, 52f);
            Button fishBtn = OurWorldUiKit.CreatePillButton("BtnBoatFish", _boatHud.transform, en ? "Fish" : "Balık Tut", 17,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () =>
                {
                    if (_slalomActive || Mathf.Abs(_boatSpeed) > .5f) return;
                    OurWorld.Fishing.FishingSession.Instance?.BeginFishing(PlayerModeController.Instance);
                });
            RectTransform fishRt = fishBtn.GetComponent<RectTransform>();
            fishRt.anchorMin = fishRt.anchorMax = fishRt.pivot = new Vector2(1f, 0f);
            fishRt.anchoredPosition = new Vector2(-12f, -54f);
            fishRt.sizeDelta = new Vector2(145f, 48f);
            _boatHud.SetActive(false);
        }
    }
}
