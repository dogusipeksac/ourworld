using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.World
{
    /// <summary>
    /// Makes the neighbourhood's houses private: every enterable house built with an open doorway gets a real,
    /// locked front door at runtime. Knocking during the day may get the resident to let the player in as a guest;
    /// otherwise the door can be kicked in (some doors are steel and won't give). Broken-into houses hold a few
    /// stashes that can be searched for cash and small items, refilling only after a real-time cooldown.
    /// The player's own home, the mosque, shops and garages are left open.
    /// </summary>
    public sealed class HouseLockSystem : MonoBehaviour
    {
        private static readonly string[] ExcludedNameParts =
        {
            "HeroHouse", "Camii", "Sanctuary", "Mosque", "Cay", "Çay", "Garage", "Shop", "Tesisat", "EnterableHome",
            "Market", "Bakkal", "Firin", "Fırın", "Cafe", "Kahve", "Berber", "Eczane", "Store", "Office"
        };

        private static Material _doorMat;
        private static Material _steelMat;
        private static Material _handleMat;
        private static Material _stashMat;

        public static readonly List<LockedHouseDoor> Doors = new List<LockedHouseDoor>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Doors.Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<HouseLockSystem>() != null) return;
            GameObject go = new GameObject("OurWorld_HouseLockSystem");
            DontDestroyOnLoad(go);
            go.AddComponent<HouseLockSystem>();
        }

        private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void Start() => StartCoroutine(InstallNextFrame());

        private void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            Doors.RemoveAll(d => d == null);
            StartCoroutine(InstallNextFrame());
        }

        private IEnumerator InstallNextFrame()
        {
            // Wait for runtime world builders (WorldExpansion etc.) to finish their own Start work.
            yield return null;
            yield return null;
            if (FindAnyObjectByType<PlayerModeController>() == null) yield break;
            InstallAll();
        }

        private static void InstallAll()
        {
            int count = 0;
            InteriorZone[] zones = FindObjectsByType<InteriorZone>(FindObjectsInactive.Exclude);
            foreach (InteriorZone zone in zones)
            {
                if (zone == null) continue;
                Transform host = zone.transform.parent;
                if (host == null || IsExcluded(host.name)) continue;
                if (host.GetComponentInChildren<DoorInteractable>(true) != null) continue;
                if (host.GetComponentInChildren<LockedHouseDoor>(true) != null) continue;
                if (TryInstall(host, zone)) count++;
            }
            if (count > 0) Debug.Log($"[HouseLockSystem] Locked {count} house doors.");
        }

        private static bool IsExcluded(string hostName)
        {
            foreach (string part in ExcludedNameParts)
            {
                if (hostName.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        /// <summary>Reconstructs the doorway gap from the host's hollow-room colliders and plugs it with a locked door.</summary>
        private static bool TryInstall(Transform host, InteriorZone zone)
        {
            BoxCollider zoneBox = zone.GetComponent<BoxCollider>();
            if (zoneBox == null) return false;
            if (zone.transform.localPosition.sqrMagnitude > 0.0001f || Quaternion.Angle(zone.transform.localRotation, Quaternion.identity) > 0.5f) return false;
            Vector3 zc = zoneBox.center;

            BoxCollider[] cols = host.GetComponents<BoxCollider>();
            BoxCollider ceiling = null;
            foreach (BoxCollider c in cols)
            {
                if (c.isTrigger) continue;
                if (Mathf.Abs(c.size.y - 0.24f) < 0.02f && Mathf.Abs(c.center.x - zc.x) < 0.06f && Mathf.Abs(c.center.z - zc.z) < 0.06f)
                {
                    ceiling = c;
                    break;
                }
            }
            if (ceiling == null) return false;

            float xMin = ceiling.center.x - ceiling.size.x * 0.5f;
            float xMax = ceiling.center.x + ceiling.size.x * 0.5f;
            float zFront = ceiling.center.z + ceiling.size.z * 0.5f;
            float height = ceiling.center.y + 0.08f;

            // Front wall segments: thin in Z, full height, flush with the front face.
            float wallT = 0.2f;
            var segs = new List<Vector2>();
            foreach (BoxCollider c in cols)
            {
                if (c.isTrigger || c == ceiling) continue;
                if (c.size.z > 0.45f || c.size.z < 0.04f) continue;
                if (Mathf.Abs(c.size.y - height) > 0.1f) continue;
                if (Mathf.Abs(c.center.z + c.size.z * 0.5f - zFront) > 0.05f) continue;
                segs.Add(new Vector2(c.center.x - c.size.x * 0.5f, c.center.x + c.size.x * 0.5f));
                wallT = c.size.z;
            }
            if (segs.Count == 0) return false;
            segs.Sort((a, b) => a.x.CompareTo(b.x));

            // Largest uncovered interval across the front.
            float gapLo = 0f, gapHi = 0f, cursor = xMin;
            foreach (Vector2 s in segs)
            {
                if (s.x - cursor > gapHi - gapLo) { gapLo = cursor; gapHi = s.x; }
                cursor = Mathf.Max(cursor, s.y);
            }
            if (xMax - cursor > gapHi - gapLo) { gapLo = cursor; gapHi = xMax; }
            float gapW = gapHi - gapLo;
            if (gapW < 0.6f || gapW > 3.2f) return false;

            float fz = zFront - wallT * 0.5f;
            float doorH = Mathf.Clamp(height - 0.35f, 1.9f, 2.25f);
            BuildDoor(host, zone, zoneBox, gapLo, gapW, fz, doorH);
            return true;
        }

        private static Material Mat(ref Material cache, string name, Color c, float smooth)
        {
            if (cache != null) return cache;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            cache = new Material(lit) { name = name, color = c };
            if (cache.HasProperty("_BaseColor")) cache.SetColor("_BaseColor", c);
            if (cache.HasProperty("_Smoothness")) cache.SetFloat("_Smoothness", smooth);
            return cache;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!collider) Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void BuildDoor(Transform host, InteriorZone zone, BoxCollider zoneBox, float gapLo, float gapW, float fz, float doorH)
        {
            string houseId = host.name;
            int hash = StableHash(houseId);
            bool steel = hash % 5 == 0;

            GameObject root = new GameObject("LockedHouseDoor");
            root.transform.SetParent(host, false);
            root.transform.localPosition = new Vector3(gapLo, 0f, fz);

            GameObject pivot = new GameObject("DoorPivot");
            pivot.transform.SetParent(root.transform, false);

            Material panelMat = steel ? Mat(ref _steelMat, "MAT_LockedDoor_Steel", new Color(0.30f, 0.32f, 0.35f), 0.45f)
                                      : Mat(ref _doorMat, "MAT_LockedDoor_Wood", new Color(0.38f, 0.22f, 0.12f), 0.25f);
            Material handleMat = Mat(ref _handleMat, "MAT_LockedDoor_Handle", new Color(0.78f, 0.66f, 0.36f), 0.8f);

            float w = gapW - 0.02f;
            GameObject panel = Box("DoorPanel", pivot.transform, new Vector3(gapW * 0.5f, doorH * 0.5f, 0f), new Vector3(w, doorH, 0.07f), panelMat, collider: true);
            Box("HandleOuter", panel.transform, new Vector3(0.38f, 0f, 0.9f), new Vector3(0.12f / w, 0.03f / doorH, 0.9f), handleMat, collider: false);
            Box("HandleInner", panel.transform, new Vector3(0.38f, 0f, -0.9f), new Vector3(0.12f / w, 0.03f / doorH, 0.9f), handleMat, collider: false);
            if (!steel)
            {
                Box("PanelInsetTop", panel.transform, new Vector3(0f, 0.22f, 0.56f), new Vector3(0.72f, 0.32f, 0.3f), Mat(ref _stashMat, "MAT_LockedDoor_Inset", new Color(0.30f, 0.17f, 0.09f), 0.2f), collider: false);
            }

            DoorInteractable door = root.AddComponent<DoorInteractable>();
            door.Configure(pivot.transform, panel.transform, 100f, 0.35f);
            door.IsLocked = true;

            GameObject trigGo = new GameObject("DoorTrigger");
            trigGo.transform.SetParent(root.transform, false);
            trigGo.transform.localPosition = new Vector3(gapW * 0.5f, 1.0f, 0f);
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Door, "house_door_" + houseId, "ui.btn.door", 2.0f);

            LockedHouseDoor locked = root.AddComponent<LockedHouseDoor>();
            locked.Initialize(houseId, PrettyHouseName(houseId), door, trig, panel.transform, steel, hash);
            Doors.Add(locked);

            if (!steel) SpawnStashes(locked, host, zoneBox, hash);
        }

        private static void SpawnStashes(LockedHouseDoor house, Transform host, BoxCollider zoneBox, int hash)
        {
            Vector3 c = zoneBox.center;
            Vector3 s = zoneBox.size;
            float hx = s.x * 0.5f - 0.55f;
            float hxCorner = Mathf.Max(0.4f, s.x * 0.5f - 0.85f);
            float hz = s.z * 0.5f - 0.55f;
            if (hx < 0.4f || hz < 0.4f) return;

            // Candidate wall-side spots with inward facing direction so stashes never wedge the player between a bed and a wall.
            (Vector3 pos, Vector3 inward)[] candidates =
            {
                (new Vector3(c.x - hxCorner, 0f, c.z - hz), Vector3.forward),
                (new Vector3(c.x + hxCorner, 0f, c.z - hz), Vector3.forward),
                (new Vector3(c.x - hx, 0f, c.z),            Vector3.right),
                (new Vector3(c.x + hx, 0f, c.z),            Vector3.left),
                (new Vector3(c.x,      0f, c.z - hz),       Vector3.forward),
                (new Vector3(c.x - hx * 0.5f, 0f, c.z - hz), Vector3.forward),
                (new Vector3(c.x + hx * 0.5f, 0f, c.z - hz), Vector3.forward),
                (new Vector3(c.x - hx, 0f, c.z + hz * 0.45f), Vector3.right),
                (new Vector3(c.x + hx, 0f, c.z + hz * 0.45f), Vector3.left),
            };
            bool[] usedCandidate = new bool[candidates.Length];
            int targetCount = s.x * s.z > 30f ? 3 : 2;
            int placed = 0;

            for (int i = 0; i < targetCount; i++)
            {
                HouseLootStash.Kind kind = (HouseLootStash.Kind)((hash / 7 + i) % 3);
                Vector3 bodySize = kind == HouseLootStash.Kind.Wardrobe
                    ? new Vector3(0.75f, 1.7f, 0.45f)
                    : kind == HouseLootStash.Kind.Drawer
                        ? new Vector3(0.55f, 0.76f, 0.42f)
                        : new Vector3(0.5f, 0.34f, 0.36f);

                int chosen = -1;
                Vector3 chosenWorldPos = Vector3.zero;
                Quaternion chosenWorldRot = Quaternion.identity;

                for (int ci = 0; ci < candidates.Length; ci++)
                {
                    if (usedCandidate[ci]) continue;
                    Vector3 worldPos = host.TransformPoint(candidates[ci].pos);
                    if (Physics.Raycast(worldPos + Vector3.up * 1.2f, Vector3.down, out RaycastHit floorHit, 1.35f, ~0, QueryTriggerInteraction.Ignore)
                        && floorHit.point.y - worldPos.y < 0.45f && floorHit.point.y > worldPos.y - 0.2f)
                    {
                        worldPos = floorHit.point;
                    }

                    Vector3 worldInward = host.TransformDirection(candidates[ci].inward);
                    worldInward.y = 0f;
                    if (worldInward.sqrMagnitude < 0.001f) worldInward = Vector3.forward;
                    worldInward.Normalize();
                    Quaternion worldRot = Quaternion.LookRotation(worldInward, Vector3.up);

                    // 1. Stash footprint must not intersect existing beds, wardrobes, desks or partition walls.
                    Vector3 bodyHalf = new Vector3(bodySize.x * 0.5f + 0.14f, 0.70f, bodySize.z * 0.5f + 0.10f);
                    if (Physics.CheckBox(worldPos + Vector3.up * 0.90f, bodyHalf, worldRot, ~0, QueryTriggerInteraction.Ignore))
                        continue;

                    // 2. Front access pocket must give the player >= 1.0 m clear walking/exit space so they can never get wedged.
                    Vector3 frontCenter = worldPos + worldInward * (bodySize.z * 0.5f + 0.62f) + Vector3.up * 0.90f;
                    Vector3 frontHalf = new Vector3(0.50f, 0.70f, 0.52f);
                    if (Physics.CheckBox(frontCenter, frontHalf, worldRot, ~0, QueryTriggerInteraction.Ignore))
                        continue;

                    chosen = ci;
                    chosenWorldPos = worldPos;
                    chosenWorldRot = worldRot;
                    break;
                }

                if (chosen < 0) continue;
                usedCandidate[chosen] = true;

                GameObject root = new GameObject("HouseStash_" + placed);
                root.transform.SetParent(host, false);
                root.transform.SetPositionAndRotation(chosenWorldPos, chosenWorldRot);
                switch (kind)
                {
                    case HouseLootStash.Kind.Drawer:
                        WorldKit.Solid("Body", root.transform, new Vector3(0f, 0.38f, 0f), bodySize);
                        WorldKit.Place("Home_Drawer", root.transform, Vector3.zero);
                        break;
                    case HouseLootStash.Kind.Wardrobe:
                        WorldKit.Solid("Body", root.transform, new Vector3(0f, 0.85f, 0f), bodySize);
                        WorldKit.Place("Home_Wardrobe", root.transform, Vector3.zero);
                        break;
                    default:
                        WorldKit.Solid("Body", root.transform, new Vector3(0f, 0.17f, 0f), bodySize);
                        WorldKit.Place("Home_Chest", root.transform, Vector3.zero);
                        break;
                }
                Physics.SyncTransforms();
                InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.HouseLoot, house.HouseId + "_stash" + placed, "ui.btn.talk", 1.6f);
                HouseLootStash stash = root.AddComponent<HouseLootStash>();
                stash.Initialize(house, house.HouseId + "_stash" + placed, kind, trig);
                placed++;
            }
        }

        internal static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char ch in s) h = h * 31 + ch;
                return h & 0x7fffffff;
            }
        }

        private static string PrettyHouseName(string hostName)
        {
            // "Havadis_No18" -> "No18", "Selman_No81S_PowderBlueApt" -> "No81S"
            foreach (string part in hostName.Split('_'))
            {
                if (part.StartsWith("No", StringComparison.Ordinal) && part.Length > 2 && char.IsDigit(part[2])) return "No:" + part.Substring(2);
            }
            return hostName.Replace('_', ' ');
        }
    }

    /// <summary>State machine for one locked front door: knock, guest visit, kick-in, broken.</summary>
    public sealed class LockedHouseDoor : MonoBehaviour
    {
        private enum State { Locked, Guest, Broken }

        private const int KicksToBreak = 3;
        private const float GuestLeaveDistance = 11f;

        private DoorInteractable _door;
        private InteractableTrigger _trigger;
        private Transform _panel;
        private State _state = State.Locked;
        private bool _steel;
        private int _hash;
        private int _kicks;
        private bool _knockedNoAnswer;
        private float _actionCooldown;
        private float _promptTimer;

        public string HouseId { get; private set; }
        public string DisplayName { get; private set; }
        public bool IsBrokenInto => _state == State.Broken;
        public bool IsGuestVisit => _state == State.Guest;

        public void Initialize(string houseId, string displayName, DoorInteractable door, InteractableTrigger trigger, Transform panel, bool steel, int hash)
        {
            HouseId = houseId;
            DisplayName = displayName;
            _door = door;
            _trigger = trigger;
            _panel = panel;
            _steel = steel;
            _hash = hash;
            RefreshPrompt();
        }

        private static float Hour => DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;

        /// <summary>Is somebody home and awake to answer the door right now?</summary>
        private bool ResidentAnswers()
        {
            float h = Hour;
            if (h < 8f || h >= 22f) return false;                 // asleep
            bool workHours = h >= 9f && h < 17f;
            int chance = workHours ? 30 : 65;                     // most adults are at work during the day
            int slot = Mathf.FloorToInt(h);                       // changes hour by hour, stable within the hour
            return (_hash / 3 + slot * 17) % 100 < chance;
        }

        private bool ResidentsAsleepInside() => (Hour < 7f || Hour >= 23f) && _hash % 3 != 0;

        private void Update()
        {
            if (_actionCooldown > 0f) _actionCooldown -= Time.deltaTime;

            if (_state == State.Guest)
            {
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode != null && (mode.ActiveWorldPosition - transform.position).sqrMagnitude > GuestLeaveDistance * GuestLeaveDistance)
                {
                    _state = State.Locked;
                    _door.ForceClose();
                    _door.IsLocked = true;
                    RefreshPrompt();
                }
            }

            _promptTimer -= Time.deltaTime;
            if (_promptTimer <= 0f)
            {
                _promptTimer = 1f;
                RefreshPrompt();
            }
        }

        private int _kickPromptFor = -1;
        private string _kickPromptTr, _kickPromptEn, _knockPromptTr, _knockPromptEn;

        private void RefreshPrompt()
        {
            if (_trigger == null) return;
            switch (_state)
            {
                case State.Broken:
                case State.Guest:
                    _trigger.SetCustomPrompt(_door != null && _door.IsOpen ? "Kapıyı Kapat" : "Kapıyı Aç", _door != null && _door.IsOpen ? "Close Door" : "Open Door");
                    break;
                default:
                    // Prompts refresh every second on every door: build the dynamic strings only when they change.
                    if (_kicks > 0)
                    {
                        if (_kickPromptFor != _kicks)
                        {
                            _kickPromptFor = _kicks;
                            _kickPromptTr = $"Kapıyı Tekmele ({_kicks}/{KicksToBreak})";
                            _kickPromptEn = $"Kick the Door ({_kicks}/{KicksToBreak})";
                        }
                        _trigger.SetCustomPrompt(_kickPromptTr, _kickPromptEn);
                    }
                    else if (_knockedNoAnswer && !_steel)
                        _trigger.SetCustomPrompt("Zorla Gir (kapıyı kır)", "Break In (kick the door)");
                    else
                    {
                        if (_knockPromptTr == null)
                        {
                            _knockPromptTr = $"Kapıyı Çal · {DisplayName}";
                            _knockPromptEn = $"Knock · {DisplayName}";
                        }
                        _trigger.SetCustomPrompt(_knockPromptTr, _knockPromptEn);
                    }
                    break;
            }
        }

        /// <summary>Handles the door interaction. Returns false to let the normal door toggle run (unlocked states).</summary>
        public bool HandleInteract(PlayerModeController mode)
        {
            if (_state != State.Locked)
            {
                _door.IsLocked = false;
                return false;
            }
            if (_actionCooldown > 0f) return true;
            bool en = LocalizationService.IsEnglish;

            if (_kicks == 0 && !_knockedNoAnswer)
            {
                Knock(mode, en);
                return true;
            }

            if (_steel)
            {
                NeighborhoodConsequenceSystem.EnsureInstance().PlayMetalClang(0.5f);
                mode.RaiseStatusMessage(en ? "Steel security door — it won't budge. Try another house." : "Çelik kapı — kırılmaz. Başka bir ev dene.");
                _knockedNoAnswer = false;
                _actionCooldown = 1.2f;
                RefreshPrompt();
                return true;
            }

            Kick(mode, en);
            return true;
        }

        private void Knock(PlayerModeController mode, bool en)
        {
            _actionCooldown = 1.1f;
            NeighborhoodConsequenceSystem.EnsureInstance().PlayWoodThud(0.42f);
            if (ResidentAnswers())
            {
                _state = State.Guest;
                _door.IsLocked = false;
                _door.ForceOpen(mode.ActiveWorldPosition);
                string[] tr = { "Buyur komşu, gel içeri!", "Hoş geldin, çay koyayım mı?", "Aa sen misin, gel gel!" };
                string[] enL = { "Come in, neighbour!", "Welcome, fancy some tea?", "Oh it's you, come on in!" };
                int i = UnityEngine.Random.Range(0, tr.Length);
                NpcSpeechBubbleManager.Say(transform, DisplayName, en ? enL[i] : tr[i], 3.2f);
                mode.RaiseStatusMessage(en ? $"{DisplayName}: the resident let you in as a guest." : $"{DisplayName}: ev sahibi seni misafir olarak içeri aldı.");
                NeighborhoodReputation.AddReputation(2);
            }
            else
            {
                _knockedNoAnswer = true;
                string why = Hour < 8f || Hour >= 22f
                    ? (en ? "Lights are off, nobody answers." : "Işıklar kapalı, kimse açmıyor.")
                    : (en ? "Nobody's home." : "Evde kimse yok.");
                mode.RaiseStatusMessage(_steel
                    ? why + (en ? " (Steel door)" : " (Çelik kapı)")
                    : why + (en ? " Press again to break in." : " Tekrar bas: zorla gir."));
            }
            RefreshPrompt();
        }

        private void Kick(PlayerModeController mode, bool en)
        {
            _actionCooldown = 0.75f;
            _kicks++;
            ProceduralHumanoid hum = mode.FootController != null ? mode.FootController.Humanoid : null;
            if (hum != null)
            {
                Vector3 to = transform.TransformPoint(new Vector3(0.5f, 0f, 0f)) - hum.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) hum.transform.rotation = Quaternion.LookRotation(to.normalized, Vector3.up);
                hum.PlaySportAnim(SportAnimKind.SoccerKick, 0.55f);
            }
            NeighborhoodConsequenceSystem.EnsureInstance().PlayWoodThud(0.75f);
            StartCoroutine(Shake());

            if (_kicks < KicksToBreak)
            {
                mode.RaiseStatusMessage(en ? $"Kicking the door… ({_kicks}/{KicksToBreak})" : $"Kapıyı tekmeliyorsun… ({_kicks}/{KicksToBreak})");
                RefreshPrompt();
                return;
            }

            // Door gives in.
            _state = State.Broken;
            _door.IsLocked = false;
            _door.ForceOpen(mode.ActiveWorldPosition);
            if (_panel != null) _panel.localRotation = Quaternion.Euler(0f, 0f, 4f);
            NeighborhoodConsequenceSystem.EnsureInstance().PlayGlassClink(0.5f);
            GameFeelAudio.SpawnBurst(transform.TransformPoint(new Vector3(0.5f, 1.1f, 0f)), new Color(0.55f, 0.38f, 0.22f), count: 16, spread: 0.7f);
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null) SaveManager.Instance.Data.totalBreakIns++;

            TownPedestrian witness = FindWitness(14f);
            int penalty = 6;
            string msg = en ? $"You broke into {DisplayName}. Search it quickly!" : $"{DisplayName} kapısını kırdın. Çabuk ara!";
            if (witness != null)
            {
                penalty += 18;
                NpcSpeechBubbleManager.Say(witness.transform, witness.CitizenName, en ? "Thief! Someone's breaking in!" : "Hırsız var! Kapıyı kırıyor!", 3.5f, NpcBubbleMood.Alert);
                msg += en ? " A neighbour saw you!" : " Bir komşu gördü!";
            }
            if (ResidentsAsleepInside())
            {
                penalty += 8;
                NeighborhoodConsequenceSystem.EnsureInstance().PlayDogBark(0.8f);
                NpcSpeechBubbleManager.Say(transform, DisplayName, en ? "Who's there?! Get out!" : "Kim var orada?! Defol!", 3.5f, NpcBubbleMood.Alert);
                msg += en ? " The residents woke up!" : " Ev halkı uyandı!";
            }
            NeighborhoodReputation.DeductReputation(penalty);
            PoliceWantedSystem.EnsureInstance()?.AddCrimeHeat(witness != null ? 2.0f : 1.35f, transform.position, DisplayName);
            mode.RaiseStatusMessage(msg);
            RefreshPrompt();
        }

        private TownPedestrian FindWitness(float radius)
        {
            float r2 = radius * radius;
            foreach (TownPedestrian p in TownPedestrian.ActiveCitizens)
            {
                if (p == null || !p.isActiveAndEnabled) continue;
                if ((p.transform.position - transform.position).sqrMagnitude < r2) return p;
            }
            return null;
        }

        private IEnumerator Shake()
        {
            if (_panel == null) yield break;
            Vector3 basePos = _panel.localPosition;
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                if (_panel == null) yield break;
                _panel.localPosition = basePos + new Vector3(0f, 0f, Mathf.Sin(t * 90f) * 0.025f * (1f - t / 0.25f));
                yield return null;
            }
            if (_panel != null) _panel.localPosition = basePos;
        }
    }

    /// <summary>A searchable drawer / wardrobe / box inside a lockable house.</summary>
    public sealed class HouseLootStash : MonoBehaviour
    {
        public enum Kind { Drawer = 0, Wardrobe = 1, Box = 2 }

        private const double CooldownHours = 3.0;

        private LockedHouseDoor _house;
        private string _id;
        private Kind _kind;
        private InteractableTrigger _trigger;
        private float _promptTimer;
        private bool _busy;

        public void Initialize(LockedHouseDoor house, string id, Kind kind, InteractableTrigger trigger)
        {
            _house = house;
            _id = id;
            _kind = kind;
            _trigger = trigger;
            RefreshPrompt();
        }

        private string KindName(bool en) => _kind switch
        {
            Kind.Drawer => en ? "Drawer" : "Çekmece",
            Kind.Wardrobe => en ? "Wardrobe" : "Dolap",
            _ => en ? "Lockbox" : "Kasa Kutusu"
        };

        private HouseLootSaveEntry Entry(bool create)
        {
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null) return null;
            if (data.houseLoot == null) data.houseLoot = new List<HouseLootSaveEntry>();
            foreach (HouseLootSaveEntry e in data.houseLoot) if (e != null && e.stashId == _id) return e;
            if (!create) return null;
            var n = new HouseLootSaveEntry { stashId = _id };
            data.houseLoot.Add(n);
            return n;
        }

        private double HoursUntilRefill()
        {
            HouseLootSaveEntry e = Entry(false);
            if (e == null || e.lastLootUtc <= 0) return 0;
            double since = (DateTime.UtcNow - new DateTime(e.lastLootUtc, DateTimeKind.Utc)).TotalHours;
            return Math.Max(0, CooldownHours - since);
        }

        private void Update()
        {
            _promptTimer -= Time.deltaTime;
            if (_promptTimer > 0f) return;
            _promptTimer = 1f;
            RefreshPrompt();
        }

        private string _searchPromptTr, _searchPromptEn;

        private void RefreshPrompt()
        {
            if (_trigger == null) return;
            if (_searchPromptTr == null)
            {
                _searchPromptTr = $"Ara: {KindName(false)}";
                _searchPromptEn = $"Search: {KindName(true)}";
            }
            _trigger.SetCustomPrompt(_searchPromptTr, _searchPromptEn);
        }

        public void Interact(PlayerModeController mode)
        {
            if (_busy || mode == null) return;
            bool en = LocalizationService.IsEnglish;
            if (_house != null && _house.IsGuestVisit)
            {
                mode.RaiseStatusMessage(en ? "The owner is watching you — hands off!" : "Ev sahibi seni izliyor — dokunma!");
                return;
            }
            if (_house != null && !_house.IsBrokenInto)
            {
                mode.RaiseStatusMessage(en ? "This isn't your house." : "Burası senin evin değil.");
                return;
            }
            double wait = HoursUntilRefill();
            if (wait > 0)
            {
                int mins = Mathf.CeilToInt((float)(wait * 60.0));
                mode.RaiseStatusMessage(en ? $"Already emptied. ({FarmEconomyManager.FormatDuration(mins * 60, true)} left)" : $"Burayı zaten boşalttın. ({FarmEconomyManager.FormatDuration(mins * 60, false)} sonra)");
                return;
            }

            _busy = true;
            PlayerActionAnimator.Play(mode, transform, PlayerActionKind.InspectReach,
                onClimax: () => GiveLoot(mode, en),
                onFinished: () => _busy = false,
                startStatus: en ? $"Searching the {KindName(true).ToLowerInvariant()}…" : $"{KindName(false)} aranıyor…");
        }

        private void GiveLoot(PlayerModeController mode, bool en)
        {
            HouseLootSaveEntry e = Entry(true);
            if (e == null) return;
            e.lastLootUtc = DateTime.UtcNow.Ticks;

            float roll = UnityEngine.Random.value;
            int money = 0;
            string itemLine = null;
            if (roll < 0.18f)
            {
                mode.RaiseStatusMessage(en ? $"The {KindName(true).ToLowerInvariant()} is empty. Just old papers." : $"{KindName(false)} boş. Sadece eski kağıtlar.");
                SaveManager.Instance.Save();
                return;
            }

            int baseMin = _kind == Kind.Box ? 120 : 40;
            int baseMax = _kind == Kind.Box ? 420 : 220;
            money = UnityEngine.Random.Range(baseMin, baseMax + 1) / 5 * 5;

            if (UnityEngine.Random.value < 0.35f)
            {
                var inv = PlayerBackpackInventory.EnsureInstance();
                switch (UnityEngine.Random.Range(0, 4))
                {
                    case 0:
                        inv.AddItem("loot_wristwatch", "Kol Saati", "Wristwatch", 1, 0f, 0f, 0f, ConsumeAnimKind.None, ShopPropVisual.Wristwatch);
                        itemLine = en ? "a wristwatch" : "bir kol saati";
                        break;
                    case 1:
                        inv.AddItem("loot_sunglasses", "Güneş Gözlüğü", "Sunglasses", 1, 0f, 0f, 0f, ConsumeAnimKind.None, ShopPropVisual.Sunglasses);
                        itemLine = en ? "sunglasses" : "bir güneş gözlüğü";
                        break;
                    case 2:
                        inv.AddItem("loot_cheese_olives", "Peynir & Zeytin", "Cheese & Olives", 1, 18f, 4f, 0f, ConsumeAnimKind.EatFood, ShopPropVisual.CheeseOlives);
                        itemLine = en ? "cheese & olives" : "peynir & zeytin";
                        break;
                    default:
                        inv.AddItem("loot_bread", "Ekmek", "Bread", 1, 14f, 3f, 0f, ConsumeAnimKind.EatFood, ShopPropVisual.BreadLoaf);
                        itemLine = en ? "a loaf of bread" : "bir ekmek";
                        break;
                }
            }

            SaveManager.Instance.AddMoney(money);
            if (SaveManager.Instance.Data != null) SaveManager.Instance.Data.totalLootMoney += money;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
            GameFeelAudio.SpawnBurst(transform.position + Vector3.up * 0.9f, new Color(0.98f, 0.84f, 0.32f), count: 12, spread: 0.45f);

            string found = en ? $"Found {money} ₺" : $"{money} ₺ buldun";
            if (itemLine != null) found += en ? $" and {itemLine}" : $" ve {itemLine}";
            mode.RaiseStatusMessage(found + (en ? " in the " + KindName(true).ToLowerInvariant() + "." : $" ({KindName(false)})."));
        }
    }
}
