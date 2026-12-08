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
    /// Outdoor Park Table Tennis (Ping-Pong) Mini-Game at Hamidiye Çay Bahçesi &amp; Parkı — community request:
    /// - Regulation-proportioned 3D competition-blue outdoor ping-pong table (2.74m x 1.525m x 0.76m) with steel net.
    /// - Procedural hollow "tik-tak" paddle &amp; table bounce audio, glowing orange ping-pong ball with comet trail,
    ///   3D red/blue paddles, and an animated rival opponent.
    /// - Fast, tactile 1v1 matches (first to 7 points): A/D or Joystick to position + Space/Button for angled Topspin &amp; Golden SMASH!
    /// - Awards +95 ₺ (+10 ₺ per Smash winner) &amp; +20 Reputation on victory.
    /// </summary>
    public sealed class TableTennisMiniGame : MonoBehaviour
    {
        public static TableTennisMiniGame Instance { get; private set; }

        public static readonly Vector3 TableCenter = new Vector3(-20.0f, 0.05f, 70.0f);

        private const float TableLength = 2.74f;
        private const float TableWidth = 1.525f;
        private const float TableHeight = 0.76f;
        private const float HalfLen = TableLength * 0.5f;   // 1.37m
        private const float HalfWid = TableWidth * 0.5f;    // 0.7625m
        private const float BallRadius = 0.028f;
        private const int PointsToWin = 7;

        private enum Phase { Idle, PlayerServe, ToOpponent, ToPlayer, PointPause, MatchOver }

        public bool IsPlaying => _isPlaying;
        public int PlayerScore => _playerScore;
        public int RivalScore => _rivalScore;

        private bool _isPlaying;
        private Phase _phase = Phase.Idle;
        private int _playerScore;
        private int _rivalScore;
        private int _rallyCount;
        private int _smashWinners;
        private float _phaseTimer;

        private float _playerX;
        private float _rivalX;
        private float _rivalTargetX;
        private float _playerSwingTimer;
        private float _rivalSwingTimer;
        private float _smashInputBuffer;

        // Ball parabolic flight between bounces
        private Vector3 _flightStart;
        private Vector3 _flightBounce;
        private Vector3 _flightEnd;
        private float _flightDuration;
        private float _flightElapsed;
        private bool _bouncedThisLeg;
        private bool _shotIsSmash;

        // Scene transforms
        private Transform _tableRoot;
        private Transform _ball;
        private Transform _ballShadow;
        private Transform _playerPaddle;
        private Transform _rivalPaddle;
        private ProceduralHumanoid _rivalHumanoid;
        private AudioSource _audio;
        private AudioClip _paddleClip;
        private AudioClip _bounceClip;

        // Camera backup
        private Camera _cam;
        private MonoBehaviour _camRigBehaviour;
        private bool _camRigWasEnabled;

        // HUD
        private Canvas _canvas;
        private GameObject _hudRoot;
        private Text _scoreText;
        private Text _statusText;
        private Text _smashBtnLabel;

        private bool _subscribed;
        private readonly List<Material> _mats = new List<Material>(12);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_TableTennisMiniGame");
            go.AddComponent<TableTennisMiniGame>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildAudioClips();
            BuildParkTableAndRival();
            BuildHud();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_isPlaying) ExitMatch(restorePlayer: false);
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            for (int i = 0; i < _mats.Count; i++) if (_mats[i] != null) Destroy(_mats[i]);
            if (Instance == this) Instance = null;
        }

        private Material MakeMat(Color col, float smooth = 0.4f, float metal = 0.05f, Color? emit = null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emit.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit.Value);
            }
            _mats.Add(m);
            return m;
        }

        private static GameObject AddPart(
            Transform parent, string name, PrimitiveType type,
            Vector3 localPos, Vector3 localScale, Material mat, bool removeCol = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            if (removeCol)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            return go;
        }

        private void BuildAudioClips()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0.35f;
            _audio.volume = 0.72f;

            // Synthesize crispy hollow ping-pong "tok" (paddle) and sharper "tik" (table bounce)
            _paddleClip = CreatePingPongClip("PingPong_Paddle", freqHz: 680f, decay: 28f, lenSec: 0.09f);
            _bounceClip = CreatePingPongClip("PingPong_Bounce", freqHz: 1180f, decay: 42f, lenSec: 0.065f);
        }

        private static AudioClip CreatePingPongClip(string clipName, float freqHz, float decay, float lenSec)
        {
            const int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sr * lenSec));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-decay * t);
                float tone = Mathf.Sin(2f * Mathf.PI * freqHz * t) * 0.65f +
                             Mathf.Sin(2f * Mathf.PI * freqHz * 1.92f * t) * 0.35f;
                data[i] = tone * env * 0.85f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void BuildParkTableAndRival()
        {
            GameObject root = new GameObject("Hamidiye_PingPong_Arena");
            root.transform.SetParent(transform, false);
            root.transform.position = TableCenter;
            _tableRoot = root.transform;

            Material concretePad = MakeMat(new Color(0.58f, 0.60f, 0.62f), 0.18f, 0f);
            Material tableBlue   = MakeMat(new Color(0.08f, 0.34f, 0.68f), 0.52f, 0.04f);
            Material whiteLine   = MakeMat(new Color(0.96f, 0.97f, 0.99f), 0.3f, 0f);
            Material darkSteel   = MakeMat(new Color(0.15f, 0.18f, 0.22f), 0.55f, 0.55f);
            Material netWhite    = MakeMat(new Color(0.88f, 0.91f, 0.95f), 0.25f, 0.1f);
            Material ballOrange  = MakeMat(new Color(1.0f, 0.62f, 0.12f), 0.7f, 0f, new Color(1.0f, 0.56f, 0.08f) * 1.15f);
            Material redRubber   = MakeMat(new Color(0.86f, 0.14f, 0.16f), 0.45f, 0.05f);
            Material blueRubber  = MakeMat(new Color(0.12f, 0.48f, 0.86f), 0.45f, 0.05f);
            Material woodHandle  = MakeMat(new Color(0.66f, 0.46f, 0.26f), 0.3f, 0f);
            Material shadowMat   = MakeMat(new Color(0.04f, 0.06f, 0.09f), 0.1f, 0f);

            // Concrete park slab under the ping-pong table
            AddPart(_tableRoot, "ConcretePad", PrimitiveType.Cube, new Vector3(0f, 0.02f, 0f), new Vector3(4.6f, 0.04f, 6.2f), concretePad, removeCol: false);

            // Table top + perimeter & center lines
            AddPart(_tableRoot, "TableTop", PrimitiveType.Cube, new Vector3(0f, TableHeight - 0.025f, 0f), new Vector3(TableWidth, 0.05f, TableLength), tableBlue, removeCol: false);
            AddPart(_tableRoot, "LineL", PrimitiveType.Cube, new Vector3(-HalfWid + 0.015f, TableHeight + 0.002f, 0f), new Vector3(0.025f, 0.004f, TableLength), whiteLine);
            AddPart(_tableRoot, "LineR", PrimitiveType.Cube, new Vector3( HalfWid - 0.015f, TableHeight + 0.002f, 0f), new Vector3(0.025f, 0.004f, TableLength), whiteLine);
            AddPart(_tableRoot, "LineNear", PrimitiveType.Cube, new Vector3(0f, TableHeight + 0.002f, -HalfLen + 0.015f), new Vector3(TableWidth, 0.004f, 0.025f), whiteLine);
            AddPart(_tableRoot, "LineFar", PrimitiveType.Cube, new Vector3(0f, TableHeight + 0.002f,  HalfLen - 0.015f), new Vector3(TableWidth, 0.004f, 0.025f), whiteLine);
            AddPart(_tableRoot, "LineCenter", PrimitiveType.Cube, new Vector3(0f, TableHeight + 0.002f, 0f), new Vector3(0.015f, 0.004f, TableLength), whiteLine);

            // Steel Frame Legs + Crossbar
            float lx = HalfWid - 0.18f;
            float lz = HalfLen - 0.42f;
            AddPart(_tableRoot, "LegFL", PrimitiveType.Cube, new Vector3(-lx, 0.36f, -lz), new Vector3(0.07f, 0.72f, 0.07f), darkSteel);
            AddPart(_tableRoot, "LegFR", PrimitiveType.Cube, new Vector3( lx, 0.36f, -lz), new Vector3(0.07f, 0.72f, 0.07f), darkSteel);
            AddPart(_tableRoot, "LegBL", PrimitiveType.Cube, new Vector3(-lx, 0.36f,  lz), new Vector3(0.07f, 0.72f, 0.07f), darkSteel);
            AddPart(_tableRoot, "LegBR", PrimitiveType.Cube, new Vector3( lx, 0.36f,  lz), new Vector3(0.07f, 0.72f, 0.07f), darkSteel);
            AddPart(_tableRoot, "Crossbar", PrimitiveType.Cube, new Vector3(0f, 0.24f, 0f), new Vector3(0.08f, 0.08f, TableLength * 0.72f), darkSteel);

            // Net & Posts
            AddPart(_tableRoot, "NetPostL", PrimitiveType.Cylinder, new Vector3(-HalfWid - 0.05f, TableHeight + 0.08f, 0f), new Vector3(0.03f, 0.085f, 0.03f), darkSteel);
            AddPart(_tableRoot, "NetPostR", PrimitiveType.Cylinder, new Vector3( HalfWid + 0.05f, TableHeight + 0.08f, 0f), new Vector3(0.03f, 0.085f, 0.03f), darkSteel);
            AddPart(_tableRoot, "NetMesh", PrimitiveType.Cube, new Vector3(0f, TableHeight + 0.075f, 0f), new Vector3(TableWidth + 0.12f, 0.14f, 0.012f), darkSteel);
            AddPart(_tableRoot, "NetTapeTop", PrimitiveType.Cube, new Vector3(0f, TableHeight + 0.15f, 0f), new Vector3(TableWidth + 0.12f, 0.022f, 0.018f), netWhite);

            // Ball + Shadow + Comet Trail
            GameObject ballGo = AddPart(_tableRoot, "PingPongBall", PrimitiveType.Sphere,
                new Vector3(0f, TableHeight + 0.16f, -HalfLen + 0.2f), Vector3.one * (BallRadius * 2f), ballOrange);
            _ball = ballGo.transform;
            TrailRenderer tr = ballGo.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = 0.042f;
            tr.endWidth = 0.004f;
            tr.material = ballOrange;
            tr.shadowCastingMode = ShadowCastingMode.Off;

            _ballShadow = AddPart(_tableRoot, "BallShadow", PrimitiveType.Cylinder,
                new Vector3(0f, TableHeight + 0.004f, -HalfLen + 0.2f), new Vector3(0.06f, 0.002f, 0.06f), shadowMat).transform;

            // Player Red Paddle & Rival Blue Paddle
            _playerPaddle = BuildPaddle(_tableRoot, "PlayerPaddle", redRubber, woodHandle, new Vector3(0f, TableHeight + 0.16f, -HalfLen - 0.18f));
            _rivalPaddle  = BuildPaddle(_tableRoot, "RivalPaddle", blueRubber, woodHandle, new Vector3(0f, TableHeight + 0.16f,  HalfLen + 0.18f));

            // Friendly Park Rival NPC standing at far side of table
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template != null)
            {
                _rivalHumanoid = RealisticCharacterFactory.BuildCharacter(
                    _tableRoot, CharacterArchetype.CasualMale, template,
                    new Color(0.14f, 0.42f, 0.68f), new Color(0.16f, 0.18f, 0.22f),
                    new Color(0.14f, 0.10f, 0.08f), RealisticCharacterFactory.DiverseSkinPalette[0],
                    height: 1.76f);
                if (_rivalHumanoid != null)
                {
                    _rivalHumanoid.name = "PingPong_Rival_Can";
                    _rivalHumanoid.transform.localPosition = new Vector3(0f, 0.04f, HalfLen + 0.65f);
                    _rivalHumanoid.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }

            // Interactable trigger
            SphereCollider trigCol = root.AddComponent<SphereCollider>();
            trigCol.isTrigger = true;
            trigCol.radius = 2.9f;
            InteractableTrigger trig = root.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "park_table_tennis", "Hamidiye Masa Tenisi", 3.2f);
            trig.SetCustomPrompt(
                "🏓 Masa Tenisi Maçı Başlat (7 Sayı · +95 ₺)",
                "🏓 Play Table Tennis Match (First to 7 · +95 ₺)");
        }

        private static Transform BuildPaddle(Transform parent, string name, Material rubberMat, Material woodMat, Vector3 localPos)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = localPos;

            GameObject blade = AddPart(pivot.transform, "Blade", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.20f, 0.014f, 0.20f), rubberMat);
            blade.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            AddPart(pivot.transform, "Handle", PrimitiveType.Cube, new Vector3(0f, -0.14f, 0f), new Vector3(0.038f, 0.12f, 0.022f), woodMat);
            return pivot.transform;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null || trig.InteractableId != "park_table_tennis") return;
            if (_isPlaying) return;
            StartMatch();
        }

        public void StartMatch()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null || pm.IsDriving)
            {
                pm?.RaiseStatusMessage(LocalizationService.IsEnglish ? "Step out on foot to play Table Tennis!" : "Masa tenisi oynamak için araçtan in!");
                return;
            }

            _isPlaying = true;
            _playerScore = 0;
            _rivalScore = 0;
            _rallyCount = 0;
            _smashWinners = 0;
            _playerX = 0f;
            _rivalX = 0f;
            _rivalTargetX = 0f;
            _smashInputBuffer = 0f;

            pm.FootController.SetMovementEnabled(false);
            pm.FootController.TeleportTo(TableCenter + new Vector3(0f, 0.04f, -HalfLen - 0.72f), Quaternion.identity);

            // Dedicated behind-the-table broadcast camera
            _cam = Camera.main;
            if (_cam != null)
            {
                _camRigBehaviour = _cam.GetComponentInParent<OurWorld.CameraSystem.ThirdPersonCameraRig>();
                if (_camRigBehaviour != null)
                {
                    _camRigWasEnabled = _camRigBehaviour.enabled;
                    _camRigBehaviour.enabled = false;
                }
            }

            if (_hudRoot != null) _hudRoot.SetActive(true);
            SetServePhase();
            GameFeelAudio.PlayMilestoneFanfare();
        }

        public void ExitMatch(bool restorePlayer = true)
        {
            if (!_isPlaying) return;
            _isPlaying = false;
            _phase = Phase.Idle;

            if (_hudRoot != null) _hudRoot.SetActive(false);

            if (_camRigBehaviour != null)
            {
                _camRigBehaviour.enabled = _camRigWasEnabled;
                _camRigBehaviour = null;
            }

            if (restorePlayer && PlayerModeController.Instance != null && PlayerModeController.Instance.FootController != null)
            {
                PlayerModeController.Instance.FootController.TeleportTo(TableCenter + new Vector3(-2.1f, 0.08f, -0.5f), Quaternion.Euler(0f, 90f, 0f));
                PlayerModeController.Instance.FootController.SetMovementEnabled(true);
            }
        }

        private void SetServePhase()
        {
            _phase = Phase.PlayerServe;
            _rallyCount = 0;
            _phaseTimer = 0f;
            RefreshHud(LocalizationService.IsEnglish
                ? "Move A/D · Tap SMASH / Space to Serve!"
                : "A/D ile konumlan · Servis için VUR / Space!");
        }

        public void TriggerStrikeOrServe()
        {
            if (!_isPlaying) return;
            if (_phase == Phase.PlayerServe)
            {
                LaunchPlayerShot(isServe: true, isSmash: false, steerX: _playerX * 0.4f);
            }
            else if (_phase == Phase.ToPlayer)
            {
                _smashInputBuffer = 0.28f;
            }
            else if (_phase == Phase.MatchOver)
            {
                StartMatch();
            }
        }

        private void LaunchPlayerShot(bool isServe, bool isSmash, float steerX)
        {
            _phase = Phase.ToOpponent;
            _bouncedThisLeg = false;
            _flightElapsed = 0f;
            _shotIsSmash = isSmash;
            _playerSwingTimer = 0.22f;
            _rallyCount++;

            float targetX = Mathf.Clamp(_playerX * 0.45f + steerX * 0.58f + Random.Range(-0.12f, 0.12f), -HalfWid + 0.10f, HalfWid - 0.10f);
            float bounceZ = isSmash ? Random.Range(0.75f, 1.18f) : Random.Range(0.45f, 1.05f);

            _flightStart  = new Vector3(_playerX, TableHeight + 0.18f, -HalfLen - 0.08f);
            _flightBounce = new Vector3(targetX * 0.92f, TableHeight + BallRadius, bounceZ);
            _flightEnd    = new Vector3(targetX, TableHeight + 0.20f, HalfLen + 0.16f);
            _flightDuration = isServe ? 0.68f : (isSmash ? 0.44f : Mathf.Max(0.48f, 0.66f - _rallyCount * 0.015f));

            _rivalTargetX = targetX;
            PlaySound(_paddleClip, isSmash ? 1.22f : 1.0f);

            if (isSmash)
            {
                GameFeelAudio.SpawnBurst(_tableRoot.TransformPoint(_flightStart), new Color(1f, 0.78f, 0.18f), 10, 0.35f);
                RefreshHud(LocalizationService.IsEnglish ? "🔥 GOLDEN SMASH!" : "🔥 ALTIN SMASH!");
            }
            else
            {
                RefreshHud(LocalizationService.IsEnglish ? $"Rally: {_rallyCount}" : $"Ralli: {_rallyCount}");
            }
        }

        private void LaunchRivalShot()
        {
            // Rival can miss fast angled smashes!
            float reachErr = Mathf.Abs(_rivalX - _flightEnd.x);
            float missThreshold = _shotIsSmash ? 0.24f : 0.40f;
            if (reachErr > missThreshold)
            {
                if (_shotIsSmash) _smashWinners++;
                AwardPoint(playerWonPoint: true, reasonTr: _shotIsSmash ? "🔥 SMASH SAYISI!" : "Güzel vuruş!", reasonEn: _shotIsSmash ? "🔥 SMASH WINNER!" : "Clean winner!");
                return;
            }

            _phase = Phase.ToPlayer;
            _bouncedThisLeg = false;
            _flightElapsed = 0f;
            _shotIsSmash = false;
            _rivalSwingTimer = 0.22f;
            _rallyCount++;

            float targetX = Random.Range(-HalfWid + 0.12f, HalfWid - 0.12f);
            float bounceZ = Random.Range(-1.05f, -0.45f);

            _flightStart  = new Vector3(_rivalX, TableHeight + 0.18f, HalfLen + 0.10f);
            _flightBounce = new Vector3(targetX * 0.92f, TableHeight + BallRadius, bounceZ);
            _flightEnd    = new Vector3(targetX, TableHeight + 0.18f, -HalfLen - 0.12f);
            _flightDuration = Mathf.Max(0.50f, 0.72f - _rallyCount * 0.014f);

            PlaySound(_paddleClip, 0.92f);
        }

        private void AwardPoint(bool playerWonPoint, string reasonTr, string reasonEn)
        {
            if (playerWonPoint) _playerScore++;
            else _rivalScore++;

            if (playerWonPoint) GameFeelAudio.PlayCoinChime();
            else GameFeelAudio.PlayUiClick();

            bool en = LocalizationService.IsEnglish;
            bool matchEnded = (_playerScore >= PointsToWin || _rivalScore >= PointsToWin) &&
                              Mathf.Abs(_playerScore - _rivalScore) >= 2;

            if (matchEnded)
            {
                _phase = Phase.MatchOver;
                _phaseTimer = 0f;
                bool playerWon = _playerScore > _rivalScore;
                int reward = playerWon ? (95 + _smashWinners * 10) : 25;

                SaveManager sm = SaveManager.Instance;
                if (sm != null)
                {
                    sm.AddMoney(reward);
                    sm.Save();
                }
                if (playerWon)
                {
                    NeighborhoodReputation.AddReputation(20);
                    GameFeelAudio.PlayMilestoneFanfare();
                }
                AnalyticsService.LogEvent("table_tennis_finish", ("won", playerWon), ("player_score", _playerScore), ("rival_score", _rivalScore), ("reward", reward));

                string msg = playerWon
                    ? (en ? $"🏆 YOU WON {_playerScore}-{_rivalScore}! +{reward} ₺ & +20 Rep!" : $"🏆 MAÇI KAZANDIN {_playerScore}-{_rivalScore}! +{reward} ₺ & +20 Saygınlık!")
                    : (en ? $"Match Over {_playerScore}-{_rivalScore} (+{reward} ₺). Tap Play Again!" : $"Maç Bitti {_playerScore}-{_rivalScore} (+{reward} ₺). Tekrar oyna!");
                RefreshHud(msg);
                PlayerModeController.Instance?.RaiseStatusMessage(msg);
            }
            else
            {
                _phase = Phase.PointPause;
                _phaseTimer = 1.1f;
                RefreshHud(en ? reasonEn : reasonTr);
            }
        }

        private void PlaySound(AudioClip clip, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip);
        }

        private void Update()
        {
            if (!_isPlaying || _tableRoot == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Smooth behind-the-table ping-pong camera
            if (_cam != null)
            {
                Vector3 camGoal = TableCenter + new Vector3(_playerX * 0.35f, 2.05f, -HalfLen - 1.95f);
                Vector3 lookAt  = TableCenter + new Vector3(0f, TableHeight + 0.12f, 0.25f);
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, camGoal, 1f - Mathf.Exp(-8f * dt));
                _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, Quaternion.LookRotation(lookAt - _cam.transform.position, Vector3.up), 1f - Mathf.Exp(-10f * dt));
            }

            // Player horizontal input
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x = 1f;
                else if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x = -1f;
                if (Keyboard.current.spaceKey.wasPressedThisFrame) TriggerStrikeOrServe();
                if (Keyboard.current.escapeKey.wasPressedThisFrame) { ExitMatch(); return; }
            }

            _playerX = Mathf.Clamp(_playerX + move.x * 2.55f * dt, -HalfWid - 0.22f, HalfWid + 0.22f);
            if (_smashInputBuffer > 0f) _smashInputBuffer -= dt;
            if (_playerSwingTimer > 0f) _playerSwingTimer -= dt;
            if (_rivalSwingTimer > 0f) _rivalSwingTimer -= dt;

            // Move player & rival smoothly behind their respective table edges
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.FootController != null)
            {
                PlayerModeController.Instance.FootController.TeleportTo(
                    TableCenter + new Vector3(_playerX, 0.04f, -HalfLen - 0.72f), Quaternion.identity);
            }

            float rivalSpeed = _shotIsSmash ? 1.55f : 2.15f;
            _rivalX = Mathf.MoveTowards(_rivalX, _rivalTargetX, rivalSpeed * dt);
            if (_rivalHumanoid != null)
            {
                _rivalHumanoid.transform.localPosition = new Vector3(_rivalX, 0.04f, HalfLen + 0.65f);
            }

            // Update 3D paddles
            if (_playerPaddle != null)
            {
                float sw = _playerSwingTimer > 0f ? Mathf.Sin((_playerSwingTimer / 0.22f) * Mathf.PI) : 0f;
                _playerPaddle.localPosition = new Vector3(_playerX, TableHeight + 0.16f + sw * 0.08f, -HalfLen - 0.16f + sw * 0.22f);
                _playerPaddle.localEulerAngles = new Vector3(-sw * 34f, 0f, -_playerX * 18f);
            }
            if (_rivalPaddle != null)
            {
                float sw = _rivalSwingTimer > 0f ? Mathf.Sin((_rivalSwingTimer / 0.22f) * Mathf.PI) : 0f;
                _rivalPaddle.localPosition = new Vector3(_rivalX, TableHeight + 0.16f + sw * 0.08f, HalfLen + 0.16f - sw * 0.22f);
                _rivalPaddle.localEulerAngles = new Vector3(sw * 34f, 0f, _rivalX * 18f);
            }

            // Ball state machine
            if (_phase == Phase.PlayerServe)
            {
                Vector3 servePos = new Vector3(_playerX, TableHeight + 0.18f + Mathf.Sin(Time.time * 5f) * 0.03f, -HalfLen + 0.08f);
                PlaceBall(servePos);
            }
            else if (_phase == Phase.PointPause)
            {
                _phaseTimer -= dt;
                if (_phaseTimer <= 0f) SetServePhase();
            }
            else if (_phase == Phase.ToOpponent || _phase == Phase.ToPlayer)
            {
                _flightElapsed += dt;
                float u = Mathf.Clamp01(_flightElapsed / Mathf.Max(0.1f, _flightDuration));
                Vector3 ballLocal = EvaluateBallParabola(u);
                PlaceBall(ballLocal);

                if (!_bouncedThisLeg && u >= 0.62f)
                {
                    _bouncedThisLeg = true;
                    PlaySound(_bounceClip, 1.0f + Random.Range(-0.06f, 0.06f));
                }

                if (u >= 1f)
                {
                    if (_phase == Phase.ToOpponent)
                    {
                        LaunchRivalShot();
                    }
                    else
                    {
                        float distErr = Mathf.Abs(_playerX - _flightEnd.x);
                        if (distErr <= 0.44f)
                        {
                            bool isSmash = _smashInputBuffer > 0f && distErr <= 0.34f;
                            _smashInputBuffer = 0f;
                            LaunchPlayerShot(isServe: false, isSmash: isSmash, steerX: move.x);
                        }
                        else
                        {
                            AwardPoint(playerWonPoint: false, reasonTr: "Top kaçtı!", reasonEn: "Missed the ball!");
                        }
                    }
                }
            }
        }

        private Vector3 EvaluateBallParabola(float u)
        {
            const float bounceT = 0.62f;
            if (u <= bounceT)
            {
                float t = u / bounceT;
                Vector3 p = Vector3.Lerp(_flightStart, _flightBounce, t);
                float arc = _shotIsSmash ? 0.16f : 0.28f;
                p.y += 4f * arc * t * (1f - t);
                return p;
            }
            else
            {
                float t = (u - bounceT) / (1f - bounceT);
                Vector3 p = Vector3.Lerp(_flightBounce, _flightEnd, t);
                p.y += 4f * 0.12f * t * (1f - t);
                return p;
            }
        }

        private void PlaceBall(Vector3 localPos)
        {
            if (_ball != null) _ball.localPosition = localPos;
            if (_ballShadow != null) _ballShadow.localPosition = new Vector3(localPos.x, TableHeight + 0.004f, localPos.z);
        }

        private void BuildHud()
        {
            OurWorldUiKit.EnsureInitialized();
            GameObject cGo = new GameObject("OurWorld_TableTennisCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 169;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _hudRoot = new GameObject("PingPongHudRoot", typeof(RectTransform));
            _hudRoot.transform.SetParent(cGo.transform, false);
            RectTransform rootRt = (RectTransform)_hudRoot.transform;
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

            // Top Scoreboard Card
            GameObject topBar = new GameObject("ScoreCard", typeof(RectTransform), typeof(Image));
            topBar.transform.SetParent(_hudRoot.transform, false);
            RectTransform trt = (RectTransform)topBar.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -18f);
            trt.sizeDelta = new Vector2(620f, 84f);
            OurWorldUiKit.ApplyRounded(topBar.GetComponent<Image>(), OurWorldUiKit.CardSprite, new Color(0.06f, 0.09f, 0.14f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(topBar.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentTeal);

            _scoreText = OurWorldUiKit.CreateText("Score", topBar.transform, "🏓 MASA TENİSİ · SEN 0 — 0 RAKİP", 24, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            _scoreText.rectTransform.anchorMin = new Vector2(0f, 0.46f);
            _scoreText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _scoreText.rectTransform.offsetMin = _scoreText.rectTransform.offsetMax = Vector2.zero;

            _statusText = OurWorldUiKit.CreateText("Status", topBar.transform, "", 16, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);
            _statusText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _statusText.rectTransform.anchorMax = new Vector2(1f, 0.48f);
            _statusText.rectTransform.offsetMin = _statusText.rectTransform.offsetMax = Vector2.zero;

            // Bottom-Right Smash / Serve Button (mobile friendly!)
            Button smashBtn = OurWorldUiKit.CreatePillButton("Btn_PingPongSmash", _hudRoot.transform, "🏓 VUR / SMASH", 22,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _smashBtnLabel, TriggerStrikeOrServe);
            RectTransform srt = (RectTransform)smashBtn.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-42f, 44f);
            srt.sizeDelta = new Vector2(248f, 72f);

            // Top-Right Exit Match Button
            Button exitBtn = OurWorldUiKit.CreatePillButton("Btn_PingPongExit", _hudRoot.transform, "Masadan Ayrıl", 18,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
                {
                    GameFeelAudio.PlayUiClick();
                    ExitMatch();
                });
            RectTransform ert = (RectTransform)exitBtn.transform;
            ert.anchorMin = ert.anchorMax = new Vector2(1f, 1f);
            ert.pivot = new Vector2(1f, 1f);
            ert.anchoredPosition = new Vector2(-28f, -22f);
            ert.sizeDelta = new Vector2(180f, 50f);

            _hudRoot.SetActive(false);
        }

        private void RefreshHud(string status)
        {
            bool en = LocalizationService.IsEnglish;
            if (_scoreText != null)
            {
                _scoreText.text = en
                    ? $"🏓 TABLE TENNIS · YOU {_playerScore} — {_rivalScore} RIVAL"
                    : $"🏓 MASA TENİSİ · SEN {_playerScore} — {_rivalScore} RAKİP";
            }
            if (_statusText != null) _statusText.text = status;
            if (_smashBtnLabel != null)
            {
                _smashBtnLabel.text = _phase == Phase.MatchOver
                    ? (en ? "🏓 PLAY AGAIN" : "🏓 TEKRAR OYNA")
                    : (_phase == Phase.PlayerServe ? (en ? "🏓 SERVE" : "🏓 SERVİS AT") : (en ? "🔥 SMASH" : "🔥 VUR / SMASH"));
            }
        }
    }
}
