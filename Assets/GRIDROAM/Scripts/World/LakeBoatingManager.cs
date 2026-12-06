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
            new Vector3(-214f, 0.14f,  14f),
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
            if (_subscribed && PlayerModeController.Instance != null)
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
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

        private void BuildDockAndHiddenIsland()
        {
            Material wood = MakeMat(new Color(0.56f, 0.36f, 0.20f));
            Material whiteHull = MakeMat(new Color(0.96f, 0.97f, 0.99f));
            Material tealStripe = MakeMat(new Color(0.12f, 0.72f, 0.78f));
            Material sand = MakeMat(new Color(0.86f, 0.78f, 0.56f));
            Material grass = MakeMat(new Color(0.24f, 0.54f, 0.26f));
            Material pine = MakeMat(new Color(0.14f, 0.38f, 0.18f));
            Material gold = MakeMat(new Color(0.98f, 0.78f, 0.20f), new Color(0.95f, 0.72f, 0.16f) * 0.9f);

            // 1. South Boat Rental Finger Dock next to Sultanbeyli Pier
            GameObject dock = new GameObject("LakeBoatRentalDock");
            dock.transform.SetParent(transform, false);
            dock.transform.position = BoatDockPos;

            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.transform.SetParent(dock.transform, false);
            deck.transform.localScale = new Vector3(4.6f, 0.16f, 2.4f);
            deck.GetComponent<Renderer>().sharedMaterial = wood;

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

            GameObject baseSand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseSand.transform.SetParent(island.transform, false);
            baseSand.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            baseSand.transform.localScale = new Vector3(9.2f, 0.26f, 8.4f);
            baseSand.GetComponent<Renderer>().sharedMaterial = sand;

            GameObject topGrass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            topGrass.transform.SetParent(island.transform, false);
            topGrass.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            topGrass.transform.localScale = new Vector3(6.8f, 0.16f, 6.2f);
            topGrass.GetComponent<Renderer>().sharedMaterial = grass;

            // Scenic Pine Tree + Warm Lantern on the Hidden Island
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.transform.SetParent(island.transform, false);
            trunk.transform.localPosition = new Vector3(-1.4f, 1.3f, 0.9f);
            trunk.transform.localScale = new Vector3(0.36f, 1.3f, 0.36f);
            trunk.GetComponent<Renderer>().sharedMaterial = wood;
            for (int c = 0; c < 3; c++)
            {
                GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                foliage.transform.SetParent(island.transform, false);
                foliage.transform.localPosition = new Vector3(-1.4f, 2.2f + c * 0.85f, 0.9f);
                float r = 2.1f - c * 0.45f;
                foliage.transform.localScale = new Vector3(r, 1.15f, r);
                Destroy(foliage.GetComponent<Collider>());
                foliage.GetComponent<Renderer>().sharedMaterial = pine;
            }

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

        private void RebuildDockBoatVisual()
        {
            bool wasHidden = _dockVisualBoat != null && !_dockVisualBoat.gameObject.activeSelf;
            if (_dockVisualBoat != null) Destroy(_dockVisualBoat.gameObject);
            bool vip = HasVipYacht;
            Material hull = MakeMat(vip ? new Color(0.99f, 0.98f, 0.95f) : new Color(0.96f, 0.97f, 0.99f));
            Material stripe = vip
                ? MakeMat(new Color(0.96f, 0.78f, 0.22f), new Color(0.35f, 0.24f, 0.04f))
                : MakeMat(new Color(0.12f, 0.72f, 0.78f));
            Material deckWood = MakeMat(vip ? new Color(0.46f, 0.22f, 0.10f) : new Color(0.56f, 0.36f, 0.20f));
            _dockVisualBoat = BuildBoatMesh(transform, vip ? "Moored_VipGoldenYacht" : "Moored_LakeSpeedboat",
                new Vector3(-184.5f, 0.10f, -5.2f), hull, stripe, deckWood, vipTrim: vip);
            if (wasHidden && _dockVisualBoat != null) _dockVisualBoat.gameObject.SetActive(false);
        }

        private Transform BuildBoatMesh(Transform parent, string name, Vector3 pos, Material hull, Material stripe, Material wood, bool vipTrim = false)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.position = pos;

            GameObject mainHull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mainHull.transform.SetParent(b.transform, false);
            mainHull.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            mainHull.transform.localScale = new Vector3(vipTrim ? 1.92f : 1.75f, 0.46f, vipTrim ? 4.45f : 4.1f);
            Destroy(mainHull.GetComponent<Collider>());
            mainHull.GetComponent<Renderer>().sharedMaterial = hull;

            GameObject bow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bow.transform.SetParent(b.transform, false);
            bow.transform.localPosition = new Vector3(0f, 0.28f, vipTrim ? 2.32f : 2.15f);
            bow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            bow.transform.localScale = new Vector3(vipTrim ? 1.34f : 1.22f, 0.42f, vipTrim ? 1.34f : 1.22f);
            Destroy(bow.GetComponent<Collider>());
            bow.GetComponent<Renderer>().sharedMaterial = hull;

            GameObject trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trim.transform.SetParent(b.transform, false);
            trim.transform.localPosition = new Vector3(0f, 0.46f, 0.1f);
            trim.transform.localScale = new Vector3(vipTrim ? 1.98f : 1.82f, 0.12f, vipTrim ? 4.20f : 3.85f);
            Destroy(trim.GetComponent<Collider>());
            trim.GetComponent<Renderer>().sharedMaterial = stripe;

            GameObject seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seat.transform.SetParent(b.transform, false);
            seat.transform.localPosition = new Vector3(0f, 0.42f, -0.35f);
            seat.transform.localScale = new Vector3(1.42f, 0.18f, 0.52f);
            Destroy(seat.GetComponent<Collider>());
            seat.GetComponent<Renderer>().sharedMaterial = wood;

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

        public void BoardBoat(bool speedboat)
        {
            if (_isBoating) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null) return;

            bool en = LocalizationService.IsEnglish;
            bool vipYacht = HasVipYacht;
            bool freeWithCabin = vipYacht || (SaveManager.Instance != null && SaveManager.Instance.Data != null &&
                                 SaveManager.Instance.Data.ownedPropertyIds != null &&
                                 SaveManager.Instance.Data.ownedPropertyIds.Contains("prop_lake_cabin"));
            const int rentFee = 30;
            if (!freeWithCabin && SaveManager.Instance != null && !SaveManager.Instance.TrySpend(rentFee))
            {
                pm.RaiseStatusMessage(en ? $"Boat rental costs {rentFee} ₺!" : $"Tekne kiralama {rentFee} ₺!");
                return;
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
                MakeMat(vipYacht ? new Color(0.99f, 0.98f, 0.94f) : new Color(0.97f, 0.98f, 1f)),
                vipYacht
                    ? MakeMat(new Color(0.96f, 0.78f, 0.22f), new Color(0.35f, 0.24f, 0.04f))
                    : MakeMat(speedboat ? new Color(0.96f, 0.34f, 0.18f) : new Color(0.14f, 0.74f, 0.78f)),
                MakeMat(vipYacht ? new Color(0.46f, 0.22f, 0.10f) : new Color(0.56f, 0.36f, 0.20f)),
                vipTrim: vipYacht);
            _boatRoot.rotation = Quaternion.Euler(0f, _boatYaw, 0f);

            pm.FootController.SetSeatedState(true);
            pm.FootController.TeleportTo(_boatRoot.position + Vector3.up * 0.45f, _boatRoot.rotation);

            _boatHud.SetActive(true);
            RefreshBoatHud();
            GameFeelAudio.PlayCoinChime();
            pm.RaiseStatusMessage(en
                ? "🚤 Boating on Sultanbeyli Lake! Explore the NW Hidden Island or tap Buoy Race!"
                : "🚤 Sultanbeyli Göleti'ne açıldın! Kuzeybatıdaki Gizli Ada'yı keşfet veya Su Parkuru'na başla!");
        }

        public void ExitBoatToPier()
        {
            if (!_isBoating) return;
            _isBoating = false;
            _slalomActive = false;
            if (_activeBuoyGo != null) Destroy(_activeBuoyGo);
            if (_boatRoot != null) Destroy(_boatRoot.gameObject);
            if (_dockVisualBoat != null) _dockVisualBoat.gameObject.SetActive(true);
            if (_boatHud != null) _boatHud.SetActive(false);

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null && pm.FootController != null)
            {
                pm.FootController.SetSeatedState(false);
                pm.FootController.TeleportTo(new Vector3(-175.5f, 0.56f, 0f), Quaternion.Euler(0f, 90f, 0f));
            }
            GameFeelAudio.PlayUiClick();
        }

        public void StartBuoySlalomRace()
        {
            if (!_isBoating) BoardBoat(speedboat: true);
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
            Material mat = MakeMat(new Color(1.0f, 0.52f, 0.12f), new Color(1.0f, 0.48f, 0.10f) * 1.9f);
            _activeBuoyGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _activeBuoyGo.name = "ActiveLakeBuoy";
            _activeBuoyGo.transform.SetParent(transform, false);
            _activeBuoyGo.transform.position = pos;
            _activeBuoyGo.transform.localScale = new Vector3(2.4f, 0.9f, 2.4f);
            Destroy(_activeBuoyGo.GetComponent<Collider>());
            _activeBuoyGo.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void Update()
        {
            if (!_isBoating || _boatRoot == null) return;
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null || pm.IsModalLocked) return;

            float dt = Time.deltaTime;
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y = 1f;
                else if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y = -1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x = 1f;
                else if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x = -1f;
                if (Keyboard.current.escapeKey.wasPressedThisFrame) { ExitBoatToPier(); return; }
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
            next.y = 0.10f + Mathf.Sin(Time.time * 3.1f) * 0.045f;
            _boatRoot.position = next;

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

        private void RefreshBoatHud()
        {
            if (_boatHudText == null) return;
            bool en = LocalizationService.IsEnglish;
            float knots = Mathf.Abs(_boatSpeed) * 2.2f;
            if (_slalomActive)
            {
                _boatHudText.text = en
                    ? $"<b>BOAT SLALOM RACE</b> · Buoy {_buoyIdx}/{SlalomBuoys.Length} · {_slalomTimer:0.0}s · {knots:0} kt"
                    : $"<b>TEKNE ŞAMANDIRA PARKURU</b> · {_buoyIdx}/{SlalomBuoys.Length} · {_slalomTimer:0.0}sn · {knots:0} knot";
            }
            else
            {
                _boatHudText.text = en
                    ? $"<b>SULTANBEYLİ LAKE BOAT</b> · {knots:0} kt\nExplore NW Hidden Island or tap Buoy Race!"
                    : $"<b>SULTANBEYLİ GÖLETİ TEKNESİ</b> · {knots:0} knot\nKB'deki Gizli Ada'yı bul veya Parkur Yarışı'na bas!";
            }
            if (_slalomBtn != null) _slalomBtn.gameObject.SetActive(!_slalomActive);
        }

        private void BuildBoatHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("Canvas_LakeBoating", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 167;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _boatHud = new GameObject("BoatHudBar", typeof(RectTransform), typeof(Image));
            _boatHud.transform.SetParent(cGo.transform, false);
            RectTransform rt = (RectTransform)_boatHud.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -96f); rt.sizeDelta = new Vector2(820f, 82f);
            OurWorldUiKit.ApplyRounded(_boatHud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.11f, 0.18f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(_boatHud.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.AccentTeal);
            OurWorldItemIcons.AttachLeftIconBadge(_boatHud.transform, OurWorldItemIcons.Get(OurWorldIconId.Speedboat), 56f, 12f, OurWorldUiKit.AccentTeal);

            _boatHudText = OurWorldUiKit.CreateStretchText("BoatTxt", _boatHud.transform, "", 18, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft, 80f, 6f);
            _boatHudText.supportRichText = true;
            _boatHudText.rectTransform.offsetMax = new Vector2(-285f, -6f);

            bool en = LocalizationService.IsEnglish;
            _slalomBtn = OurWorldUiKit.CreatePillButton("BtnSlalom", _boatHud.transform, en ? "Buoy Race" : "Su Parkuru", 16,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _slalomBtnLabel, StartBuoySlalomRace);
            RectTransform slrt = (RectTransform)_slalomBtn.transform;
            slrt.anchorMin = slrt.anchorMax = slrt.pivot = new Vector2(1f, 0.5f);
            slrt.anchoredPosition = new Vector2(-132f, 0f); slrt.sizeDelta = new Vector2(138f, 46f);

            Button exitBtn = OurWorldUiKit.CreatePillButton("BtnDock", _boatHud.transform, en ? "Dock" : "İskeleye İn", 16,
                new Color(0.56f, 0.18f, 0.18f), Color.white, Color.clear, out _, ExitBoatToPier);
            RectTransform exrt = (RectTransform)exitBtn.transform;
            exrt.anchorMin = exrt.anchorMax = exrt.pivot = new Vector2(1f, 0.5f);
            exrt.anchoredPosition = new Vector2(-12f, 0f); exrt.sizeDelta = new Vector2(112f, 46f);
            _boatHud.SetActive(false);
        }
    }
}
