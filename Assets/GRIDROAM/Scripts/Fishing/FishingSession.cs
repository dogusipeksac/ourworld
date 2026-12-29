using System;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    public enum FishingState { Idle, Ready, Charging, Flying, Waiting, Fight, Catch }

    /// <summary>
    /// Runs one rod from cast to catch. The water and the rod keep going whether the angler holds the rod, has set it
    /// on its stand, or has walked away. Knows nothing about the player controller beyond its public API.
    /// </summary>
    [DefaultExecutionOrder(250)]
    public sealed partial class FishingSession : MonoBehaviour
    {
        public static FishingSession Instance { get; private set; }

        public FishingState State { get; private set; }
        public FishingSpot Spot { get; private set; }
        public FishPopulation Water { get; private set; }
        public FishingRig Rig { get; private set; }
        public FightModel Fight { get; private set; }
        public CatchReport Catch { get; private set; }
        public FishAgent CaughtFish { get; private set; }
        /// <summary>True while the angler holds the rod; false when it rests on the stand.</summary>
        public bool InHand { get; private set; }
        public bool RodOut => State != FishingState.Idle;
        /// <summary>The player is tied up with fishing (used by other systems to stay out of the way).</summary>
        public bool IsFishing => RodOut && (InHand || (Spot != null && Spot.Boat));

        public float Charge { get; private set; }
        public float BaitFreshness => Rig == null || Rig.Bait.IsLure ? 1f : Mathf.Clamp01(1f - _baitAge / (Rig.Bait.life * Mathf.Max(.2f, Rig.BaitBox.freshness)));
        public bool BaitOn { get; private set; }
        public bool Bite => State == FishingState.Waiting && Water?.TakenBy != null && Water.TakenBy.State == FishState.Take;
        public float LineOutM => State == FishingState.Fight ? Fight.LineOut : State == FishingState.Waiting ? _bait.z : 0f;
        public FishingConditions Conditions { get; private set; }
        public Vector3 BaitLocal => _bait;
        public string LastNotice { get; private set; } = string.Empty;
        public float LastNoticeTime { get; private set; } = -99f;

        public event Action<FishingState> StateChanged;
        public event Action<FishAgent> BiteStarted, FishHooked;
        public event Action<FishAgent, FightEnd> FishLost;
        public event Action<CatchReport> FishCaught;

        // Player intent, written by the HUD, the keyboard and playtests.
        public bool ReelHeld, ChargeHeld;
        public float SideInput;

        private static bool En => LocalizationService.IsEnglish;
        private static FishingTuning T => FishingCatalog.Tuning;

        private readonly Dictionary<string, FishPopulation> _waters = new Dictionary<string, FishPopulation>();
        private readonly System.Random _rng = new System.Random();
        private PlayerModeController _player;
        private CastProjectile _shot;
        private Vector3 _shotWind, _bait;
        private float _baitAge, _retrieve, _stateTime, _envClock, _whip, _snagClock, _biteAge, _bellClock;
        private bool _launched, _chargeArmed;
        private FishingSpot _ambient;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (InHand) ReleasePlayer();
            DestroyView();
            if (Instance == this) Instance = null;
        }

        // --- Session ------------------------------------------------------------------

        /// <summary>Called when the player interacts with a fishing spot (or presses "Fish" in a boat).</summary>
        public void BeginFishing(PlayerModeController player, FishingSpot spot = null)
        {
            if (player == null || player.FootController == null || IsFishing) return;
            spot ??= ResolveSpot(player);
            if (spot == null) return;
            if (RodOut)
            {
                if (spot == Spot) { TakeInHand(player); return; }
                // One rod: it is fetched from wherever it was left.
                Notice(En ? $"Rod collected from {Spot.Loc.Name}" : $"Oltan {Spot.Loc.Name} noktasından toplandı");
                PackUp();
            }
            if (FishingProgress.Level < spot.Loc.level)
            {
                player.RaiseStatusMessage(En ? $"{spot.Loc.Name} opens at fishing level {spot.Loc.level}" : $"{spot.Loc.Name} balıkçılık seviyesi {spot.Loc.level} ile açılır");
                return;
            }
            CarryableProp.DropHeldPropIfAny();
            StreetCatController.CancelActivePet();
            Spot = spot;
            Water = WaterFor(spot);
            Water.Took += OnTook; Water.Nibbled += OnNibble; Water.Inspected += OnInspect; Water.BaitStolen += OnBaitStolen; Water.Preyed += OnPreyed; Water.Spat += OnSpat;
            RefreshRig();
            BuildView();
            FishingHud.Ensure(this);
            FishingProgress.EnsureChallenges();
            SetState(FishingState.Ready);
            TakeInHand(player);
        }

        private FishingSpot ResolveSpot(PlayerModeController player)
        {
            Vector3 p = player.ActiveWorldPosition;
            if (LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating)
                return new FishingSpot { Loc = FishingCatalog.Location("lake_boat"), Stand = p, Yaw = YawTowardOpenLake(p, player.FootController.transform.eulerAngles.y), SurfaceY = .08f, BedY = -3.5f, EdgeM = 2.9f, Boat = true };
            return FishingSpots.Instance != null ? FishingSpots.Instance.Nearest(p, 9f) : null;
        }

        /// <summary>Keeps a lake-boat cast on water when the bow points at the bank.</summary>
        private static float YawTowardOpenLake(Vector3 p, float yaw)
        {
            for (int i = 0; i < 12; i++)
            {
                float a = yaw + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 30f;
                Vector3 end = p + Quaternion.Euler(0, a, 0) * Vector3.forward * 13f;
                float nx = (end.x + 198f) / 24f, nz = end.z / 17f;
                Vector3 island = end - LakeBoatingManager.HiddenIslandPos;
                if (nx * nx + nz * nz < 1f && island.x * island.x + island.z * island.z > 49f) return a;
            }
            return Mathf.Atan2(-198f - p.x, -p.z) * Mathf.Rad2Deg;
        }

        private FishPopulation WaterFor(FishingSpot spot)
        {
            if (!_waters.TryGetValue(spot.Loc.id, out FishPopulation w))
            {
                w = new FishPopulation(spot.Loc, _rng.Next());
                w.Populate(FishingEnvironment.Sample(spot.Loc));
                _waters[spot.Loc.id] = w;
            }
            return w;
        }

        private void TakeInHand(PlayerModeController player)
        {
            _player = player;
            InHand = true;
            player.SetModalLock(this, true);
            if (!Spot.Boat) player.FootController.TeleportTo(Spot.Stand + Vector3.up * .04f, Quaternion.Euler(0f, Spot.Yaw, 0f));
            ThirdPersonCameraRig cam = Cam;
            if (cam != null) { FrameAngler(cam); cam.SnapBehindTargetImmediate(); cam.SetSportCameraOverride(true, CamDistance, CamPitch, CamFov); }
            FishingSpots.SetPrompt(Spot, false);
            _chargeArmed = false;
            StateChanged?.Invoke(State);
        }

        /// <summary>Sets the rod on its stand. The bait stays in the water and the player is free to go.</summary>
        public bool PutDown()
        {
            if (!InHand || (State != FishingState.Waiting && State != FishingState.Fight)) return false;
            if (Rig.Bait.IsLure && State == FishingState.Waiting) { Notice(En ? "A lure only works while you retrieve it" : "Suni yem yalnız sararken çalışır"); return false; }
            Sit(false);
            ReleasePlayer();
            FishingSpots.SetPrompt(Spot, true);
            Notice(En ? "Rod on the stand. The alarm will ring on a bite" : "Olta standa kondu. Balık vurunca alarm çalar");
            StateChanged?.Invoke(State);
            return true;
        }

        public void PickUp() { if (RodOut && !InHand && PlayerModeController.Instance != null) TakeInHand(PlayerModeController.Instance); }

        /// <summary>Packs everything away. A fish on the line is lost, an undecided catch is let go.</summary>
        public void StopFishing()
        {
            if (!RodOut) return;
            if (State == FishingState.Catch) Decide(CatchDecision.Release);
            PackUp();
        }

        private void PackUp()
        {
            if (Fight != null && Fight.End == FightEnd.None) { Water.ReleaseHooked(Fight.Fish, false); FishingProgress.RecordLoss(false); }
            if (Water != null)
            {
                Water.Took -= OnTook; Water.Nibbled -= OnNibble; Water.Inspected -= OnInspect; Water.BaitStolen -= OnBaitStolen; Water.Preyed -= OnPreyed; Water.Spat -= OnSpat;
                Water.Bait = default;
            }
            Fight = null;
            CaughtFish = null;
            BaitOn = false;
            Sit(false);
            if (InHand) ReleasePlayer();
            if (Spot != null) { FishingSpots.SetPrompt(Spot, false); if (Spot.Boat) _waters.Remove(Spot.Loc.id); }
            HideView();
            SetState(FishingState.Idle);
            Spot = null;
            Water = null;
        }

        private void ReleasePlayer()
        {
            InHand = false;
            ReelHeld = ChargeHeld = false;
            SideInput = 0f;
            if (_player == null) return;
            _player.FootController?.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f);
            _player.SetModalLock(this, false);
            Cam?.SetSportCameraOverride(false);
        }

        // Over the right shoulder, so the float and line are not hidden behind the angler.
        private const float CamDistance = 4.6f, CamPitch = 17f, CamFov = 60f, CamYaw = -15f;
        private void FrameAngler(ThirdPersonCameraRig cam) => cam.SetSportCameraOverride(true, CamDistance, CamPitch, CamFov, Spot.Yaw + CamYaw);
        private ThirdPersonCameraRig _cam;
        private ThirdPersonCameraRig Cam { get { if (_cam == null) _cam = FindAnyObjectByType<ThirdPersonCameraRig>(); return _cam; } }

        public void RefreshRig()
        {
            Rig = FishingProgress.Rig;
            RefreshViewRig();
        }

        /// <summary>Tackle can only be changed while nothing is in the water.</summary>
        public bool CanChangeTackle => State == FishingState.Idle || State == FishingState.Ready;

        private void SetState(FishingState s)
        {
            State = s;
            _stateTime = 0f;
            StateChanged?.Invoke(s);
        }

        /// <summary>Feedback line. Reaches a player who has walked away through the normal status message.</summary>
        private void Notice(string text)
        {
            LastNotice = text;
            LastNoticeTime = Time.unscaledTime;
            if (!InHand) PlayerModeController.Instance?.RaiseStatusMessage(text);
        }

        // --- Player actions --------------------------------------------------------------

        public void BeginCharge()
        {
            if (State != FishingState.Ready || !InHand) return;
            RefreshRig();
            Charge = 0f;
            SetState(FishingState.Charging);
        }

        public void ReleaseCast()
        {
            if (State != FishingState.Charging) return;
            Launch(Charge);
        }

        /// <summary>Casts with a given power (0..1).</summary>
        public void Launch(float power)
        {
            if (State != FishingState.Ready && State != FishingState.Charging) return;
            RefreshRig();
            Charge = Mathf.Clamp01(power);
            _whip = 0f;
            _launched = false;
            BaitOn = true;
            _baitAge = 0f;
            SetState(FishingState.Flying);
            GameFeelAudio.PlaySlideWhoosh();
        }

        public float PredictedCast(float power) => Mathf.Min(Mathf.Lerp(T.castMinM, Rig.MaxCastM(T), power), Spot.Loc.reachM);

        public float AimOffset
        {
            get
            {
                ThirdPersonCameraRig cam = Cam;
                return cam == null || Spot == null ? 0f : Mathf.Clamp(Mathf.DeltaAngle(Spot.Yaw + CamYaw, cam.Yaw), -32f, 32f);
            }
        }

        public void Strike()
        {
            if (State != FishingState.Waiting) return;
            _strikeKick = 1f;
            FishAgent f = Water.TakenBy;
            if (f != null && f.State == FishState.Take)
            {
                // Too soon pulls it from the lips, too late lets the fish spit; the best moment is just after it turns.
                float u = Mathf.Clamp01(f.StateTime / Mathf.Max(.2f, f.StateDuration));
                float timing = u < .18f ? Mathf.Lerp(.45f, .9f, u / .18f) : Mathf.Lerp(1f, .62f, Mathf.InverseLerp(.45f, 1f, u));
                float stretch = 1f - Rig.Line.stretch * Mathf.Clamp01(_bait.z / 60f);
                float q = Rig.HookFit(f.Species) * timing * stretch;
                if (FishingProgress.Save.relaxed) q = Mathf.Max(q, .75f);
                if (OurWorldIapManager.HasSimFishingSonar) q = Mathf.Max(q, .90f);
                if (Rand < Mathf.Clamp01(.3f + q)) { HookFish(f, Mathf.Clamp(q * Mathf.Lerp(.85f, 1.1f, Rand), .15f, 1f)); return; }
                Water.Spit(f);
                Water.Disturb(_bait, .5f);
                LoseBait();
                Notice(Rig.HookFit(f.Species) < .5f ? (En ? "Missed: the hook does not suit this fish" : "Kaçtı: kanca bu balığa uygun değil") : u < .18f ? (En ? "Struck too soon" : "Erken vurdun") : (En ? "Missed it" : "Tutmadı"));
                return;
            }
            FishAgent near = Water.Fish.Find(x => x.State == FishState.Nibble || x.State == FishState.Inspect);
            if (near != null)
            {
                near.Fear = 1f;
                near.Flee(Water);
                near.IgnoreBait(Rig.Bait.id, 90f);
                if (!Rig.Bait.IsLure && Rand < T.earlyStrikePenalty) LoseBait();
                Notice(En ? "Too early: it was only nibbling" : "Erken: daha sadece yokluyordu");
            }
            else _bait.z = Mathf.Max(Spot.EdgeM, _bait.z - .8f);
        }

        public bool TryNet()
        {
            if (State != FishingState.Fight || !InHand || !Fight.InNetRange(T) || _netClock > 0f) return false;
            _netClock = T.netTrySeconds;
            if (Fight.TryNet(T)) return true;
            Splash(Fight.Fish.Pos, true);
            Notice(Fight.Fish.Kg > Rig.Net.ratedKg ? (En ? "Too big for this net" : "Kepçe bu balığa küçük") : (En ? "It surged away from the net" : "Kepçeyi görünce kaçtı"));
            return false;
        }

        public void ChangeDrag(float delta) => FishingProgress.Save.drag = Mathf.Clamp01(FishingProgress.Save.drag + delta);
        public void ChangeDepth(float delta) => FishingProgress.Save.baitDepth = Mathf.Clamp01(FishingProgress.Save.baitDepth + delta);
        public void SetRelaxed(bool on) { FishingProgress.Save.relaxed = on; FishingProgress.Commit(); }

        public enum CatchDecision { Keep, Freeze, Release }

        public bool Decide(CatchDecision d)
        {
            if (State != FishingState.Catch) return false;
            if (d != CatchDecision.Release)
            {
                bool kept = FishingProgress.Keep(Catch.Fish, d == CatchDecision.Freeze, out string why);
                Notice(why);
                if (!kept) return false;
            }
            else
            {
                FishingProgress.Release(Catch.Fish);
                Notice(En ? "Released" : "Suya geri bırakıldı");
            }
            EndShowcase(d == CatchDecision.Release);
            CaughtFish = null;
            Fight = null;
            RefreshRig();
            SetState(FishingState.Ready);
            _chargeArmed = false;
            return true;
        }

        // --- Loop ---------------------------------------------------------------------------

        private float Rand => (float)_rng.NextDouble();

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (dt > .1f) dt = .1f;
            PlayerModeController pm = PlayerModeController.Instance;
            TickAmbient(pm, dt);
            if (!RodOut) return;

            if (InHand)
            {
                bool strayed = _player == null || _player.FootController == null || _player.IsDriving || _player.FootController.IsSwimming
                    || (!Spot.Boat && (_player.ActiveWorldPosition - Spot.Stand).sqrMagnitude > 16f);
                if (strayed) { StopFishing(); return; }
                ReadKeyboard();
            }
            _stateTime += dt;
            _netClock -= dt;
            _envClock -= dt;
            if (_envClock <= 0f) { _envClock = 2f; Conditions = Water.Conditions = FishingEnvironment.Sample(Spot.Loc); }
            Water.AnglerPresence = Presence(pm, Spot);

            switch (State)
            {
                case FishingState.Ready:
                    if (!ChargeHeld) _chargeArmed = true;
                    else if (_chargeArmed) BeginCharge();
                    break;
                case FishingState.Charging:
                    Charge = Mathf.Min(1f, Charge + dt / T.castChargeSeconds);
                    if (!ChargeHeld) ReleaseCast();
                    break;
                case FishingState.Flying: TickFlight(dt); break;
                case FishingState.Waiting: TickWaiting(dt); break;
                case FishingState.Fight: TickFight(dt); break;
            }
            if (!RodOut) return;
            UpdateBaitPerception();
            Water.Tick(dt);
            TickView(dt);
        }

        /// <summary>Fish near an unattended spot still live, so the water is never empty when the player walks up.</summary>
        private void TickAmbient(PlayerModeController pm, float dt)
        {
            FishingSpot near = pm != null && FishingSpots.Instance != null ? FishingSpots.Instance.Nearest(pm.ActiveWorldPosition, 38f) : null;
            if (near == Spot) near = null;
            if (near != _ambient) { _ambient = near; ClearAmbientView(); }
            if (_ambient == null) return;
            FishPopulation w = WaterFor(_ambient);
            w.AnglerPresence = Presence(pm, _ambient);
            w.Tick(dt);
            TickAmbientView(w, _ambient, dt);
        }

        private float Presence(PlayerModeController pm, FishingSpot spot)
        {
            if (pm == null || pm.FootController == null) return 0f;
            float d = Vector3.Distance(pm.ActiveWorldPosition, spot.Stand);
            if (d > 9f) return 0f;
            float still = spot.Boat ? .35f : Seated ? Mathf.Lerp(.35f, .15f, Rig.Chair.comfort) : .5f;
            return (still + Mathf.Clamp01(pm.FootController.CurrentSpeed / 5f) * .8f) * Mathf.Clamp01(1.3f - d / 9f);
        }

        private void TickFlight(float dt)
        {
            _whip += dt;
            if (!_launched)
            {
                if (_whip < .17f) return;
                _launched = true;
                float error = (Rand - .5f) * 2f * T.castErrorDeg * Mathf.Lerp(1.2f, .4f, Mathf.Clamp01(FishingProgress.Level / 10f)) * Mathf.Lerp(.4f, 1f, Charge);
                Vector3 dir = Quaternion.Euler(0f, Spot.Yaw + AimOffset + error, 0f) * Vector3.forward;
                Vector3 tip = RodTip;
                float distance = Mathf.Lerp(T.castMinM + Spot.EdgeM, Rig.MaxCastM(T), Charge);
                _shot = new CastProjectile { Pos = tip, Vel = CastProjectile.Launch(dir, distance, tip.y - Spot.SurfaceY, T.gravity) };
                _shotWind = new Vector3(Conditions.CurrentDir.x, 0f, Conditions.CurrentDir.y) * Conditions.Wind;
            }
            const float step = 1f / 120f;
            for (float t = 0f; t < dt; t += step)
            {
                _shot.Step(step, _shotWind, Rig.CastWeightG, T);
                Vector3 l = Spot.ToLocal(_shot.Pos);
                // The far edge of the fishable water stops the spool.
                if (l.z > Spot.Loc.reachM) { _shot.Vel.x *= .2f; _shot.Vel.z *= .2f; }
                if (_shot.Pos.y > Spot.SurfaceY) continue;
                Land(l);
                return;
            }
        }

        private void Land(Vector3 local)
        {
            _bait = new Vector3(Mathf.Clamp(local.x, -Spot.Loc.halfWidthM, Spot.Loc.halfWidthM), .1f, Mathf.Clamp(local.z, Spot.EdgeM + .4f, Spot.Loc.reachM));
            _retrieve = 0f;
            _baitAge = 0f;
            float splash = Rig.Bait.IsLure ? .35f : Rig.Sinker.splash;
            Water.Disturb(_bait, splash);
            Splash(_bait, Rig.CastWeightG > 60f);
            SetState(FishingState.Waiting);
        }

        private void TickWaiting(float dt)
        {
            LocationDef loc = Spot.Loc;
            float bed = loc.DepthAt(_bait.z);
            bool reeling = InHand && ReelHeld && !Bite;
            float target = reeling ? Rig.Reel.retrieve * (Rig.Bait.IsLure ? Mathf.Lerp(.75f, 1.1f, Rig.Rod.lureControl) : 1f) : 0f;
            _retrieve = Mathf.Lerp(_retrieve, target, 1f - Mathf.Exp(-5f * dt));
            if (_retrieve > .01f) _bait.z -= _retrieve * dt;

            // Where the bait hangs.
            float want = Rig.Bait.IsLure ? (_retrieve > .1f ? Mathf.Max(.05f, bed * Rig.Bait.runDepth) : bed - .1f)
                : Rig.BottomRig ? Mathf.Lerp(bed - .08f, bed * .5f, Mathf.Clamp01(_retrieve)) : Mathf.Lerp(.25f, bed - .1f, FishingProgress.Save.baitDepth);
            float sink = .35f + Rig.CastWeightG * .02f;
            _bait.y = Mathf.MoveTowards(_bait.y, Mathf.Max(.05f, want), sink * dt * (loc.farDepth > 15f ? 4f : 1f));

            // Current and wind carry a float; a light sinker creeps along the bottom.
            float hold = Rig.Bait.IsLure ? 1f : Rig.BottomRig ? Rig.Sinker.stability : 0f;
            float flow = Conditions.Current * (Rig.UsesFloat ? Rig.Float.drift : Mathf.Max(0f, 1f - hold)) * .22f + (Rig.UsesFloat ? Conditions.Wind * Rig.Float.drift * .05f : 0f);
            Vector2 cd = Conditions.CurrentDir;
            Vector3 flowWorld = new Vector3(cd.x, 0f, cd.y);
            float side = Vector3.Dot(flowWorld, Spot.Right);
            if (Mathf.Abs(_bait.x) < loc.halfWidthM) _bait.x += side * flow * dt;

            if (BaitOn && !Rig.Bait.IsLure)
            {
                _baitAge += dt;
                if (BaitFreshness <= 0f) { LoseBait(); Notice(En ? "The bait has washed off" : "Yem dağıldı; oltayı çekip yenile"); }
            }
            // Lures snag when they plough the bottom.
            if (Rig.Bait.IsLure && _retrieve > .05f)
            {
                _snagClock += _retrieve * dt;
                if (_snagClock > 1f)
                {
                    _snagClock = 0f;
                    FishingProgress.Save.lineWear = Mathf.Min(1f, FishingProgress.Save.lineWear + .0008f * Rig.Swivel.twist);
                    if (Rig.Bait.runDepth > .7f && Rand < loc.snag * .012f)
                    {
                        FishingProgress.ConsumeBait();
                        FishingProgress.RecordLoss(true);
                        Notice(En ? "Snagged on the bottom: lure lost" : "Dibe takıldı: suni yem gitti");
                        Retrieved();
                        return;
                    }
                }
            }
            if (_bait.z <= Spot.EdgeM + .5f) { Retrieved(); return; }

            if (!Bite) { _biteAge = 0f; return; }
            _biteAge += dt;
            FishAgent f = Water.TakenBy;
            if (InHand)
            {
                if (FishingProgress.Save.relaxed && _biteAge > .55f) Strike();
            }
            else
            {
                _bellClock -= dt;
                if (_bellClock <= 0f) { _bellClock = .55f; RingBell(); }
                if (FishingProgress.Save.relaxed && _biteAge > 1.2f) { HookFish(f, Mathf.Max(.6f, Rig.HookFit(f.Species))); return; }
                // A heavy sinker can set the hook on its own as the fish bolts.
                if (f.StateTime > f.StateDuration * .85f && !_selfHookTried)
                {
                    _selfHookTried = true;
                    if (Rand < T.standSelfHook * (.4f + (Rig.BottomRig ? Rig.Sinker.stability : .1f)) * Rig.HookFit(f.Species)) HookFish(f, .45f);
                }
            }
        }

        private void Retrieved()
        {
            // A soaked bait is replaced; a fresh one goes out again.
            if (BaitOn && !Rig.Bait.IsLure && BaitFreshness < .3f) LoseBait();
            BaitOn = false;
            Water.Bait = default;
            _chargeArmed = false;
            RefreshRig();
            SetState(FishingState.Ready);
        }

        private void LoseBait()
        {
            if (!BaitOn || Rig.Bait.IsLure) return;
            BaitOn = false;
            FishingProgress.ConsumeBait();
        }

        private void UpdateBaitPerception()
        {
            if (State != FishingState.Waiting || !BaitOn) { if (Water.TakenBy == null || State == FishingState.Fight) Water.Bait.InWater = false; return; }
            Water.Bait = new BaitPresentation
            {
                InWater = _bait.y > .04f, Bait = Rig.Bait, Pos = _bait, Speed = _retrieve, Freshness = BaitFreshness,
                LineVisibility = Rig.LineVisibility, HookSize = Rig.Hook.size, Attract = Rig.BottomRig ? Rig.Sinker.attract * BaitFreshness : 0f
            };
        }

        // --- Fish events ------------------------------------------------------------------------

        private bool _selfHookTried;
        private float _netClock;

        private void OnInspect(FishAgent f) { if (State == FishingState.Waiting) _lineTwitch = Mathf.Max(_lineTwitch, .12f * Rig.BiteSensitivity); }

        private void OnNibble(FishAgent f, float strength)
        {
            if (State != FishingState.Waiting) return;
            float shown = strength * Rig.BiteSensitivity;
            Dip(.35f + shown);
            _lineTwitch = Mathf.Max(_lineTwitch, .3f + shown);
            FishingAudio.Tick(.25f + shown * .4f);
        }

        private void OnTook(FishAgent f)
        {
            if (State != FishingState.Waiting) return;
            _selfHookTried = false;
            _biteAge = 0f;
            _bellClock = 0f;
            float extra = (Rig.BiteSensitivity - .6f) * .6f + (Seated ? Rig.Chair.comfort * .5f : 0f) + (FishingProgress.Save.relaxed ? T.relaxedWindowBonus : 0f);
            Water.ExtendTake(InHand ? Mathf.Max(-.3f, extra) : Mathf.Lerp(T.standTakeSeconds[0], T.standTakeSeconds[1], Rand));
            _lineTwitch = 1f;
            FishingAudio.Tick(1f);
            if (!InHand) Notice(En ? $"Bite! Your rod at {Spot.Loc.Name} is moving" : $"Balık vurdu! {Spot.Loc.Name} noktasındaki oltan oynuyor");
            BiteStarted?.Invoke(f);
        }

        private void OnSpat(FishAgent f)
        {
            if (State != FishingState.Waiting) return;
            if (!Rig.Bait.IsLure && Rand < .6f) LoseBait();
            Notice(BaitOn || Rig.Bait.IsLure ? (En ? "It let go" : "Balık yemi bıraktı") : (En ? "It took the bait and left" : "Balık yemi alıp gitti"));
        }

        private void OnBaitStolen()
        {
            if (State != FishingState.Waiting) return;
            LoseBait();
            Notice(En ? "Something stole the bait" : "Yemi çaldılar; oltayı çekip yenile");
        }

        private void OnPreyed(FishAgent hunter, FishAgent prey) { if (hunter.Pos.y < 2.5f) Splash(prey.Pos, false); }

        private void HookFish(FishAgent f, float quality)
        {
            Water.Hook(f);
            Fight = new FightModel(f, Rig, Spot.Loc, quality, Mathf.Max(1.2f, RodTip.y - Spot.SurfaceY), _rng.Next());
            Fight.Jumped += () => { Splash(f.Pos, true); FishingAudio.Tick(.6f); };
            Fight.BurstStarted += () => { if (f.Pos.y < .8f) Splash(f.Pos, false); };
            if (!Rig.Bait.IsLure) { BaitOn = false; FishingProgress.ConsumeBait(); }
            Water.Bait.InWater = false;
            Water.Disturb(f.Pos, .5f);
            Sit(false);
            SetState(FishingState.Fight);
            FishHooked?.Invoke(f);
            if (!InHand) Notice(En ? "Fish on! Get back to your rod" : "Balık takıldı! Oltanın başına dön");
        }

        private void TickFight(float dt)
        {
            bool relaxed = FishingProgress.Save.relaxed;
            Fight.Relaxed = relaxed;
            Fight.Drag01 = FishingProgress.Save.drag;
            Fight.Side = InHand ? SideInput : 0f;
            // Relaxed: the reel is worked for you whenever the fish is not running.
            Fight.Reel01 = !InHand ? 0f : relaxed ? (ReelHeld ? 1f : Fight.DragSlipping || Fight.Jumping ? 0f : T.relaxedAssist) : ReelHeld ? 1f : 0f;
            Fight.Tick(dt);
            if (relaxed && InHand && Fight.End == FightEnd.None && Fight.Beaten(T)) TryNet();
            if (Fight.End == FightEnd.None) return;

            FishAgent f = Fight.Fish;
            FishingProgress.SetLineWear(Fight.LineWear);
            if (Fight.End == FightEnd.Netted)
            {
                Water.ReleaseHooked(f, true);
                CaughtFish = f;
                Catch = FishingProgress.RegisterCatch(f, Rig, Spot.Loc, Conditions);
                SetState(FishingState.Catch);
                BeginShowcase();
                FishCaught?.Invoke(Catch);
                return;
            }
            FightEnd end = Fight.End;
            bool broke = end == FightEnd.LineBroke || end == FightEnd.RodOverloaded || end == FightEnd.Spooled;
            Water.ReleaseHooked(f, false);
            Water.Disturb(f.Pos, .8f);
            if (broke && Rig.Bait.IsLure) FishingProgress.ConsumeBait();
            FishingProgress.RecordLoss(broke);
            FishingAudio.Snap(broke);
            string name = f.Species.Name;
            Notice(end switch
            {
                FightEnd.LineBroke => En ? $"The line snapped! {name}, about {FishingProgress.WeightText(f.Kg)}" : $"Misina koptu! {name}, yaklaşık {FishingProgress.WeightText(f.Kg)}",
                FightEnd.RodOverloaded => En ? $"Too much for this rod: the line parted. {name}" : $"Kamış dayanmadı, misina ucundan koptu. {name}",
                FightEnd.Spooled => En ? $"It took all your line. {name}" : $"Makaradaki bütün misinayı aldı. {name}",
                _ => En ? $"The hook pulled out. {name}" : $"Kanca kurtuldu. {name}"
            });
            Fight = null;
            FishLost?.Invoke(f, end);
            BaitOn = false;
            _chargeArmed = false;
            RefreshRig();
            if (InHand) SetState(FishingState.Ready);
            else { SetState(FishingState.Waiting); }
        }
    }
}
