using OurWorld.Core;
using OurWorld.Fishing;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.Diving
{
    /// <summary>
    /// Diving in any natural water deeper than <see cref="DiveTuning.minDepthM"/>: free 3D swimming along the view,
    /// one breath or one tank of air, pressure, ascent rate, finds on the sea bed and dive records.
    /// The foot controller hands over movement through <see cref="Drive"/> while the player is in the water.
    /// </summary>
    public sealed class DiveSystem : MonoBehaviour
    {
        public static DiveSystem Instance { get; private set; }
        public static bool Active => Instance != null && Instance.IsDiving;

        /// <summary>Height of the body centre above the player's transform while diving.</summary>
        public const float BodyCentre = .9f;
        private const float TopGap = 1.5f, SlimHeight = .84f;

        public bool IsDiving { get; private set; }
        /// <summary>Swimming at the surface of water that is deep enough to dive.</summary>
        public bool AtSurface { get; private set; }
        public float Depth { get; private set; }
        public float DeepestThisDive { get; private set; }
        public float Seconds { get; private set; }
        public float SurfaceY { get; private set; }
        public float FloorY { get; private set; }
        public float AscentRate { get; private set; }
        public Vector3 Velocity { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool EmergencyAscending { get; private set; }
        public Vector3 Centre => _foot != null ? _foot.transform.position + Vector3.up * BodyCentre : Vector3.zero;
        public PlayerFootController Foot => _foot;
        public bool Salt { get; private set; }
        public bool HasSpecialTank => FishingSimulationEconomy.HasSpecialTank;
        public bool HasTank => HasSpecialTank || FishingSimulationEconomy.ScubaLevel >= T.firstTankLevel;
        public float AirMax => FishingSimulationEconomy.MaxOxygenSeconds;
        public float Air { get; private set; }
        public float Air01 => Mathf.Clamp01(Air / AirMax);

        /// <summary>Immediately tops up underwater oxygen when the Special 1-Hour Scuba Tank is purchased.</summary>
        public void OnSpecialTankPurchased() => Air = AirMax;
        public bool AscendingTooFast { get; private set; }
        public DiveReef.Item NearItem { get; private set; }
        public DiveHarpoon Harpoon { get; private set; }
        public DiveLife Life { get; private set; }
        public DiveView View { get; private set; }
        public DiveHud Hud { get; private set; }
        /// <summary>The camera must stay below this height; glides down through the surface as a dive starts.</summary>
        public float CameraCeiling { get; private set; } = 999f;
        /// <summary>Extra pull on the diver from a fish on the line, m/s².</summary>
        public Vector3 LinePull;

        private static DiveTuning T => DiveTuning.Get;
        private static bool En => LocalizationService.IsEnglish;

        private PlayerFootController _foot;
        private CharacterController _cc;
        private float _ccHeight, _ccCentre, _autoDown, _drown, _ascentTime, _itemClock, _pitch, _tempClock, _temp, _trailClock;
        private int _lastDrive = -10, _catches;
        private bool _request, _upLatch, _lowWarned, _bent, _tipShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_Diving").AddComponent<DiveSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Air = FishingSimulationEconomy.MaxOxygenSeconds;
            DiveAudio.Attach(gameObject);
            Life = gameObject.AddComponent<DiveLife>();
            Harpoon = gameObject.AddComponent<DiveHarpoon>();
            View = gameObject.AddComponent<DiveView>();
            Hud = gameObject.AddComponent<DiveHud>();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public static bool Diveable(float surfaceY, float floorY) => surfaceY < .5f && surfaceY - floorY >= T.minDepthM;

        private static void Say(string tr, string en) => PlayerModeController.Instance?.RaiseStatusMessage(En ? en : tr);

        // --- Start and end -----------------------------------------------------------

        public void RequestDive()
        {
            if (IsDiving || !AtSurface) return;
            if (Air01 < .25f) { Say("Önce yüzeyde nefesini topla.", "Catch your breath at the surface first."); return; }
            _request = true;
        }

        private void Begin(PlayerFootController foot, CharacterController cc)
        {
            IsDiving = true;
            AtSurface = false;
            _foot = foot; _cc = cc;
            _ccHeight = cc.height; _ccCentre = cc.center.y;
            cc.height = SlimHeight;
            Vector3 c = cc.center; c.y = BodyCentre; cc.center = c;
            _autoDown = .9f;
            _upLatch = true; _lowWarned = _bent = AscendingTooFast = EmergencyAscending = false;
            CurrentSpeed = 0f;
            _catches = 0; _ascentTime = 0f;
            Seconds = DeepestThisDive = 0f;
            Velocity = foot.transform.forward * .8f + Vector3.down * 1.6f;
            CameraCeiling = SurfaceY + 2.4f;
            LinePull = Vector3.zero;
            Vector3 p = foot.transform.position;
            Salt = WestShoreIslandExpansion.InStrait(p.x, p.z) || IslandDesertedOceanBuilder.SignedDistanceToCoast(p.x, p.z) > -8f;
            VisualEffectsManager.SpawnWaterSplash(new Vector3(p.x, SurfaceY, p.z), bigDive: true);
            DiveAudio.Plunge();
            View.Bubbles(p + Vector3.up * .8f, 34, .7f);
            DivingSave dSave = SaveManager.Instance.Data.diving;
            dSave.dives++;
            if (BosphorusBathymetry.InStrait(p.x, p.z) && !dSave.bosphorusMissionDone && dSave.bosphorusMissionStep == 0)
            {
                dSave.bosphorusMissionStep = 1;
                Say("İlk Boğaz Keşfi: Kız Kulesi açıklarındaki batık takayı (-11 m) bul!", "First Bosphorus Dive: Find the sunken Taka (-11 m) off Maiden's Tower!");
                return;
            }
            if (_tipShown) return;
            _tipShown = true;
            Say("Baktığın yöne yüzersin · Yüksel: Boşluk / ▲ · Alçal: C / ▼ · Fener: L", "You swim where you look · Up: Space / ▲ · Down: C / ▼ · Torch: L");
        }

        private void End(bool surfaced)
        {
            if (!IsDiving) return;
            IsDiving = false;
            _upLatch = true;      // the held button that brought us up must not start the next dive
            CameraCeiling = 999f;
            AscendingTooFast = false;
            EmergencyAscending = false;
            CurrentSpeed = 0f;
            NearItem = null;
            LinePull = Vector3.zero;
            Harpoon.Cancel();
            if (_cc != null) { _cc.height = _ccHeight; Vector3 c = _cc.center; c.y = _ccCentre; _cc.center = c; }
            if (_foot != null) _foot.Humanoid?.SetDiving(false, 0f, 0f, null);
            DivingSave d = SaveManager.Instance.Data.diving;
            bool record = DeepestThisDive > d.deepestM + .1f && DeepestThisDive > 4f;
            d.deepestM = Mathf.Max(d.deepestM, DeepestThisDive);
            d.longestSeconds = Mathf.Max(d.longestSeconds, Seconds);
            bool completedMission = false;
            if (surfaced && !d.bosphorusMissionDone && d.bosphorusMissionStep >= 3)
            {
                d.bosphorusMissionDone = true;
                d.bosphorusMissionStep = 4;
                completedMission = true;
                Reward(350, 80);
            }
            else
            {
                SaveManager.Instance.Save();
            }
            if (!surfaced) return;
            DiveAudio.Surface();
            VisualEffectsManager.SpawnWaterSplash(new Vector3(_foot.transform.position.x, SurfaceY, _foot.transform.position.z), bigDive: false);
            if (completedMission)
                Say("Boğaz Keşif Görevi tamamlandı! +350 ₺ · +80 XP", "Bosphorus Discovery Mission complete! +350 ₺ · +80 XP");
            else if (Seconds > 5f)
                Say($"Dalış: {DeepestThisDive:0.0} m · {Clock(Seconds)} · {_catches} av{(record ? " · yeni derinlik rekoru" : "")}",
                    $"Dive: {DeepestThisDive:0.0} m · {Clock(Seconds)} · {_catches} caught{(record ? " · new depth record" : "")}");
        }

        public static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        /// <summary>Close enough to the surface to take hold of a quay.</summary>
        public bool AtTop => !IsDiving || _foot != null && _foot.transform.position.y > SurfaceY - TopGap - .35f;

        /// <summary>The swimmer climbs out: the dive ends here.</summary>
        public void LeaveWater() { if (IsDiving) End(true); }

        /// <summary>Silently restores diver state (capsule height, pose, harpoon, camera ceiling) before fast travel.</summary>
        public void AbortForTeleport() { if (IsDiving) End(false); }

        // --- Movement (called by the foot controller every frame it swims) ----------

        public bool Drive(PlayerFootController foot, CharacterController cc, float yaw, float pitch, float surfaceY, float floorY, bool canMove, bool sprint, float dt, out float speed)
        {
            _lastDrive = Time.frameCount;
            _foot = foot; _cc = cc;
            SurfaceY = surfaceY; FloorY = floorY;
            speed = 0f;
            InputHub input = InputHub.Instance;
            Keyboard kb = Keyboard.current;
            bool jump = canMove && input != null && input.JumpHeld;
            if (!IsDiving)
            {
                AtSurface = Diveable(surfaceY, floorY);
                if (!AtSurface) { _request = false; return false; }
                if (canMove && jump && !_upLatch) RequestDive();
                if (canMove && kb != null && kb.cKey.wasPressedThisFrame) RequestDive();
                _upLatch = jump;
                if (!_request) return false;
                _request = false;
                Begin(foot, cc);
            }
            if (!jump) _upLatch = false;
            bool up = canMove && (jump && !_upLatch || Hud.UpHeld), down = canMove && (Hud.DownHeld || kb != null && (kb.cKey.isPressed || kb.leftCtrlKey.isPressed));
            Vector2 move = canMove && input != null ? input.MoveInput : Vector2.zero;
            int level = HasSpecialTank ? Mathf.Max(FishingSimulationEconomy.ScubaLevel, 3) : FishingSimulationEconomy.ScubaLevel;
            Quaternion view = Quaternion.Euler(pitch, yaw, 0f);
            float top = DiveTuning.At(sprint ? T.sprintSpeed : T.swimSpeed, level) * (HasSpecialTank ? 1.25f : 1f);
            Vector3 want = Vector3.ClampMagnitude(view * new Vector3(move.x * .8f, 0f, move.y < 0f ? move.y * .6f : move.y), 1f) * top;
            if (up) want.y += T.verticalSpeed;
            if (down) want.y -= T.verticalSpeed;
            if (_autoDown > 0f) { _autoDown -= dt; want.y = Mathf.Min(want.y, -1.5f); }
            // Graded depth buoyancy: buoyant near the surface, neutral mid-water, slight sink in deep water.
            if (!HasTank)
                want.y += Mathf.Lerp(.32f, -.24f, Mathf.Clamp01(Depth / 24f));
            else
                want.y += Depth < 3f ? Mathf.Lerp(.14f, 0f, Depth / 3f) : Depth > 24f ? Mathf.Lerp(0f, -.12f, Mathf.Clamp01((Depth - 24f) / 12f)) : 0f;

            // Real Bosphorus southward current drift (sheltered inside discovery pockets)
            Vector3 current = BosphorusBathymetry.InStrait(foot.transform.position.x, foot.transform.position.z)
                ? BosphorusBathymetry.CurrentAt(Centre)
                : Vector3.zero;
            CurrentSpeed = current.magnitude;
            want += current * 0.55f;

            // Safe emergency surface return when air drops to critical floor (prevents underwater soft-lock)
            if (EmergencyAscending)
            {
                want.y = Mathf.Max(want.y, 4.4f);
                want.x *= 0.45f;
                want.z *= 0.45f;
                if (Random.value < dt * 8f) View?.Bubbles(Centre + Vector3.up * .3f, 3, .22f);
            }

            Velocity = Vector3.Lerp(Velocity, want, 1f - Mathf.Exp(-T.glide * dt)) + LinePull * dt;

            Transform tr = foot.transform;
            float topY = surfaceY - TopGap;
            if (_autoDown <= 0f && tr.position.y > topY - .05f && Velocity.y > .05f)
            {
                if (up || EmergencyAscending || want.y > .5f) { End(true); return false; }
                Velocity = new Vector3(Velocity.x, 0f, Velocity.z);
            }
            Vector3 before = tr.position;
            cc.minMoveDistance = 0f;      // the first centimetres of a slow rise count too
            CollisionFlags touched = cc.Move(Velocity * dt);
            Vector3 p = tr.position;
            // A swan or a boat drifting into the diver makes the controller jump out of the overlap. Water is soft:
            // let it slide aside at walking pace, and never pop out through the surface.
            Vector3 expected = before + Velocity * dt, shove = p - expected;
            float allowed = (Velocity.magnitude + 1.5f) * dt;
            if (shove.sqrMagnitude > allowed * allowed) { p = expected + shove * (allowed / shove.magnitude); p.y = Mathf.Min(p.y, Mathf.Max(before.y, topY)); cc.enabled = false; tr.position = p; cc.enabled = true; }
            float low = floorY - .42f;
            if (p.y < low || _autoDown <= 0f && p.y > topY) { p.y = Mathf.Clamp(p.y, low, Mathf.Max(low, _autoDown <= 0f ? topY : p.y)); cc.enabled = false; tr.position = p; cc.enabled = true; }
            if (dt > 0f)
            {
                Vector3 real = (p - before) / dt;
                // Scraping along rock takes the speed off.
                if (real.sqrMagnitude < Velocity.sqrMagnitude)
                {
                    float rise = Velocity.y;
                    Velocity = Vector3.Lerp(Velocity, real, .5f);
                    if ((touched & (CollisionFlags.Above | CollisionFlags.Below)) == 0) Velocity = new Vector3(Velocity.x, rise, Velocity.z);   // a wall ahead does not hold anybody down
                }
                AscentRate = Mathf.Lerp(AscentRate, real.y, 1f - Mathf.Exp(-3f * dt));
            }
            Depth = Mathf.Max(0f, surfaceY - (p.y + BodyCentre));
            DeepestThisDive = Mathf.Max(DeepestThisDive, Depth);
            Seconds += dt;
            speed = Velocity.magnitude;
            CameraCeiling = Mathf.MoveTowards(CameraCeiling, surfaceY - .32f, 5.5f * dt);

            // Body faces the view; its tilt follows the way it travels.
            Vector3 flat = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            tr.rotation = Quaternion.Slerp(tr.rotation, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-7f * dt));
            float along = Vector3.Dot(Velocity, flat), wantPitch = speed > .35f ? Mathf.Atan2(-Velocity.y, Mathf.Max(.35f, Mathf.Abs(along))) * Mathf.Rad2Deg * .85f : -24f;
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(wantPitch, -62f, 68f), 1f - Mathf.Exp(-3f * dt));
            foot.Humanoid?.SetSwimming(true, speed, false);
            foot.Humanoid?.SetDiving(true, _pitch, Mathf.Clamp01(speed / 3.2f), Harpoon.AimPoint);
            Breathe(sprint && move.sqrMagnitude > .04f, move.sqrMagnitude > .04f, dt);
            Ascent(dt);
            return IsDiving;
        }

        private void Breathe(bool sprinting, bool swimming, float dt)
        {
            // Special 1-Hour Pro Tank uses closed-circuit pressure regulation: steady 1.0 s/s -> full 60:00 underwater at any depth!
            float use = HasSpecialTank
                ? 1f
                : (sprinting ? T.sprintAir : swimming ? T.swimAir : T.idleAir) * (HasTank ? 1f + Depth * T.airPerDepth : 1f);
            Air = Mathf.Max(0f, Air - use * dt);
            if (Air01 < T.lowAir && !_lowWarned)
            {
                _lowWarned = true;
                Say(HasTank ? "Havan azaldı, çıkışa geç." : "Nefesin azaldı, yukarı dön.", HasTank ? "Air is low, start your ascent." : "Breath is low, turn back up.");
            }
            if (Air01 <= 0.04f && !EmergencyAscending)
            {
                EmergencyAscending = true;
                View?.Bubbles(Centre, 18, .4f);
                Say("Hava kritik! Acil güvenli çıkış devrede.", "Critical air! Emergency safe ascent engaged.");
            }
            if (Air > 0f) { _drown = .25f; return; }
            _drown -= dt;
            if (_drown > 0f) return;
            _drown = T.drownEvery;
            RealWorldDetailsSystem.PlayDrownGasp();
            PlayerNeedsController.Instance?.TakeEnvironmentalDamage(T.drownDamage, _foot.transform.position, "Nefesin tükendi! Yüzeye çık!", "You are out of breath! Surface!");
        }

        private void Ascent(float dt)
        {
            if (HasSpecialTank) { AscendingTooFast = false; _ascentTime = 0f; return; }
            bool fast = HasTank && DeepestThisDive >= T.bendsFromDepth && AscentRate > T.safeAscent && Depth > 2f;
            _ascentTime = fast ? _ascentTime + dt : Mathf.Max(0f, _ascentTime - dt * .5f);
            AscendingTooFast = fast && _ascentTime > .5f;
            if (_bent || _ascentTime < T.ascentGraceSeconds) return;
            _bent = true;
            PlayerNeedsController.Instance?.TakeEnvironmentalDamage(T.bendsDamage, _foot.transform.position, "Çok hızlı yükseldin, vurgun belirtisi! Yavaş çık.", "You came up too fast: decompression pain! Ascend slowly.");
        }

        public float WaterTemp
        {
            get
            {
                if (Time.time < _tempClock) return _temp;
                _tempClock = Time.time + 1f;
                return _temp = FishingEnvironment.Sample(FishingCatalog.Location(Salt ? "ocean_pier_east" : "lake_pier")).TempAt(Depth);
            }
        }

        // --- Finds and frame upkeep --------------------------------------------------

        private void Update()
        {
            if (Time.frameCount - _lastDrive > 2) { AtSurface = false; _request = false; if (IsDiving) End(false); }
            if (!IsDiving) { Air = Mathf.Min(AirMax, Air + AirMax * T.recoverPerSecond * Time.deltaTime); return; }
            _itemClock -= Time.deltaTime;
            if (_itemClock <= 0f)
            {
                _itemClock = .15f;
                NearItem = null;
                float best = 2.3f * 2.3f;
                DiveReef reef = DiveReef.Instance;
                if (reef != null)
                    foreach (DiveReef.Item it in reef.Items)
                    {
                        if (it.Taken) continue;
                        float d = (it.Tr.position - Centre).sqrMagnitude;
                        if (d < best) { best = d; NearItem = it; }
                    }
                DivingSave s = SaveManager.Instance.Data.diving;
                if (!s.wreckFound && (new Vector3(DiveReef.WreckAt.x, DiveReef.FloorAt(DiveReef.WreckAt.x, DiveReef.WreckAt.z) + 2f, DiveReef.WreckAt.z) - Centre).sqrMagnitude < 17f * 17f)
                {
                    s.wreckFound = true;
                    Reward(T.wreckReward, T.discoveryXp);
                    Say($"Batık gemiyi buldun! +{T.wreckReward} ₺", $"You found the shipwreck! +{T.wreckReward} ₺");
                }
                SeaWrecks.Yard yard = SeaWrecks.At(Centre.x, Centre.z);
                if (yard != null && !s.wrecks.Contains(yard.Id) && (new Vector2(Centre.x, Centre.z) - yard.At).magnitude < 24f && Centre.y < DiveReef.FloorAt(yard.At.x, yard.At.y) + 11f)
                {
                    s.wrecks.Add(yard.Id);
                    Reward(T.wreckReward, T.discoveryXp);
                    ActivityDirectory.Invalidate();
                    Say($"{yard.NameTr} bulundu! +{T.wreckReward} ₺ · sandığını ara", $"{yard.NameEn} discovered! +{T.wreckReward} ₺ · look for its chest");
                }
                // First Bosphorus Discovery Mission: Kiz Kulesi Sunken Taka at (-604, -148)
                if (BosphorusBathymetry.InStrait(Centre.x, Centre.z))
                {
                    float distTaka = Vector2.Distance(new Vector2(Centre.x, Centre.z), BosphorusBathymetry.TakaPocketCenter);
                    if (distTaka < 16f && Depth > 3.2f && !s.wrecks.Contains("bosphorus_taka"))
                    {
                        s.wrecks.Add("bosphorus_taka");
                        if (!s.bosphorusMissionDone) s.bosphorusMissionStep = Mathf.Max(s.bosphorusMissionStep, 2);
                        Reward(250, 45);
                        ActivityDirectory.Invalidate();
                        Say("Batık Boğaz Takası bulundu! +250 ₺ · Sandığı veya amforayı topla", "Sunken Bosphorus Taka discovered! +250 ₺ · Collect the chest or amphora");
                    }
                }
            }
            // Subtle bubble trail hints rising from uncollected Bosphorus collectibles
            _trailClock -= Time.deltaTime;
            if (_trailClock <= 0f && DiveReef.Instance != null)
            {
                _trailClock = 1.6f;
                foreach (DiveReef.Item it in DiveReef.Instance.Items)
                {
                    if (it.Taken || it.Tr == null) continue;
                    if ((it.Tr.position - Centre).sqrMagnitude < 26f * 26f)
                        View?.Trail(it.Tr.position + Vector3.up * 0.25f, SurfaceY);
                }
            }
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) Collect();
            if (kb != null && kb.lKey.wasPressedThisFrame) View.ToggleTorch();
        }

        private static void Reward(int money, int xp)
        {
            if (FishingSimulationEconomy.HasSpecialTank)
            {
                money = Mathf.RoundToInt(money * 1.50f);
                xp = Mathf.RoundToInt(xp * 1.50f);
            }
            SaveManager.Instance.AddMoney(money);
            SaveManager.Instance.Data.fishingXp += xp;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();
        }

        public void Collect()
        {
            DiveReef.Item it = NearItem;
            if (!IsDiving || it == null || it.Taken) return;
            NearItem = null;
            it.Taken = true;
            DivingSave s = SaveManager.Instance.Data.diving;
            View.Bubbles(it.Tr.position, 10, .25f);
            View.Silt(it.Tr.position);
            if (it.Kind == DiveReef.ItemKind.Chest)
            {
                if (it.Key == null) s.chestOpened = true; else s.chests.Add(it.Key);
                if ((it.Key == "bosphorus_taka" || it.Id == 60) && !s.bosphorusMissionDone)
                {
                    if (!s.wrecks.Contains("bosphorus_taka")) s.wrecks.Add("bosphorus_taka");
                    s.bosphorusMissionStep = Mathf.Max(s.bosphorusMissionStep, 3);
                }
                it.Lid.localRotation = Quaternion.Euler(-105f, 0f, 0f);
                Reward(T.chestReward, T.discoveryXp);
                Say(it.Key == "bosphorus_taka" ? $"Batık taka sandığını açtın! +{T.chestReward} ₺ · Güvenle yüzeye çık" : $"Batığın sandığını açtın! +{T.chestReward} ₺",
                    it.Key == "bosphorus_taka" ? $"Opened the sunken Taka chest! +{T.chestReward} ₺ · Surface safely" : $"You opened the wreck's chest! +{T.chestReward} ₺");
                return;
            }
            it.Tr.gameObject.SetActive(false);
            if (it.Kind == DiveReef.ItemKind.Relic) { SeaWrecks.Found(it.Key); return; }
            s.takenToday.Add(it.Id);
            if (it.Id == 61 && !s.bosphorusMissionDone)
            {
                if (!s.wrecks.Contains("bosphorus_taka")) s.wrecks.Add("bosphorus_taka");
                s.bosphorusMissionStep = Mathf.Max(s.bosphorusMissionStep, 3);
            }
            int value = Random.Range(T.pearlReward[0], T.pearlReward[1] + 1);
            if (it.Kind == DiveReef.ItemKind.Pearl) s.pearls++;
            Reward(value, T.pearlXp);
            if (it.Kind == DiveReef.ItemKind.Pearl) Say($"İnci buldun · +{value} ₺", $"You found a pearl · +{value} ₺");
            else Say($"Antik amfora · müze ödülü +{value} ₺", $"Ancient amphora · museum reward +{value} ₺");
        }

        public void Caught(DiveFish f)
        {
            int value = FishingSimulationEconomy.RecordCatch(f.Spec, f.Kg, viaHarpoon: true, out bool record);
            string name = En ? f.Spec.NameEn : f.Spec.NameTr;
            if (value <= 0) { Say($"{name} boy, günlük sınır ya da dolu kasa yüzünden bırakıldı.", $"{name} released: size, daily limit or full cooler."); return; }
            _catches++;
            DivingSave s = SaveManager.Instance.Data.diving;
            s.speared++;
            s.biggestKg = Mathf.Max(s.biggestKg, f.Kg);
            int bonus = _catches >= 2 ? Mathf.Max(15, Mathf.RoundToInt(value * Mathf.Min(.75f, (_catches - 1) * .25f))) : 0;
            if (HasSpecialTank) bonus += Mathf.Max(20, Mathf.RoundToInt(value * 0.50f));
            if (bonus > 0) SaveManager.Instance.AddMoney(bonus);
            GameFeelAudio.PlayCoinChime();
            string tail = (bonus > 0 ? En ? $" · dive streak x{_catches} +{bonus} ₺" : $" · dalış serisi x{_catches} +{bonus} ₺" : "") + (record ? En ? " · new record" : " · yeni rekor" : "");
            Say($"{name} · {f.Kg:0.0} kg · kasada ~{value} ₺{tail}", $"{name} · {f.Kg:0.0} kg · in cooler ~{value} ₺{tail}");
        }

        /// <summary>Test hook: fills the air to a share of the maximum.</summary>
        public void SetAir01(float v) => Air = AirMax * Mathf.Clamp01(v);
    }
}
