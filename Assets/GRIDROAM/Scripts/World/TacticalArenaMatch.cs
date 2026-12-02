using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace OurWorld.World
{
    /// <summary>
    /// Builds the "Poligon Taktik" arena beside the Aydos shooting range: a walled 60×40 m yard with containers,
    /// crates and barriers, a waypoint graph for bots and the entry sign at the range.
    /// </summary>
    public sealed class TacticalArenaInstaller : MonoBehaviour
    {
        public static readonly Vector3 ArenaCenterXZ = new Vector3(150f, 0f, -228f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<TacticalArenaInstaller>() != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_TacticalArena").AddComponent<TacticalArenaInstaller>();
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return null;
            float y = SampleMaxGround(ArenaCenterXZ, 31f, 21f) + 0.05f;
            transform.position = new Vector3(ArenaCenterXZ.x, y, ArenaCenterXZ.z);

            TacticalArenaMatch match = gameObject.AddComponent<TacticalArenaMatch>();
            TacticalArenaMap.Build(transform);
            BuildEntrySign(match);
            PlayerModeController.Instance?.RefreshInteractablesCache();
        }

        private static float SampleMaxGround(Vector3 c, float hx, float hz)
        {
            float best = float.NegativeInfinity;
            for (int ix = -1; ix <= 1; ix++)
            for (int iz = -1; iz <= 1; iz++)
            {
                Vector3 p = new Vector3(c.x + ix * hx, 200f, c.z + iz * hz);
                if (Physics.Raycast(p, Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                    best = Mathf.Max(best, hit.point.y);
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        private void BuildEntrySign(TacticalArenaMatch match)
        {
            Vector3 basePos = ShootingRangeInstaller.RangeCenter + new Vector3(14f, 0f, 4f);
            if (Physics.Raycast(basePos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
                basePos.y = hit.point.y;

            GameObject sign = new GameObject("TacticalArena_EntrySign");
            sign.transform.SetParent(match.transform, true);
            sign.transform.position = basePos;
            sign.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            Material post = TacticalArenaMap.Mat(new Color(0.18f, 0.20f, 0.24f));
            Material board = TacticalArenaMap.Mat(new Color(0.85f, 0.42f, 0.10f));
            TacticalArenaMap.Box("Post", sign.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f), post);
            TacticalArenaMap.Box("Board", sign.transform, new Vector3(0f, 2.2f, 0f), new Vector3(2.4f, 1.0f, 0.1f), board);
            TacticalArenaMap.Label(sign.transform, new Vector3(0f, 2.32f, -0.07f), "POLİGON TAKTİK", 0.11f, Color.white);
            TacticalArenaMap.Label(sign.transform, new Vector3(0f, 2.0f, -0.07f), "Botlara karşı tur maçı", 0.065f, new Color(1f, 0.93f, 0.8f));

            GameObject trigGo = new GameObject("TacticalArena_Trigger");
            trigGo.transform.SetParent(sign.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, 0.2f, -0.8f);
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.SportsArena, "sport_tactical_arena", "ui.btn.interact", 3.5f);
            trig.SetCustomPrompt("Poligon Taktik'e Gir (Botlara Karşı Tur Maçı)", "Enter Tactical Range (Round Match vs Bots)");

            match.SetReturnPoint(sign.transform.position + sign.transform.forward * -1.6f + Vector3.up * 0.1f, Quaternion.Euler(0f, 0f, 0f));
        }
    }

    /// <summary>Map geometry and the bot waypoint graph (all in arena-local coordinates).</summary>
    public static class TacticalArenaMap
    {
        public static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -17f);
        public static readonly Vector3[] BotSpawns =
        {
            new Vector3(-15f, 0f, 17f), new Vector3(0f, 0f, 17f), new Vector3(15f, 0f, 17f), new Vector3(-8f, 0f, 17f), new Vector3(8f, 0f, 17f)
        };

        private static readonly float[] LaneX = { -15f, 0f, 15f };
        private static readonly float[] LaneZ = { -17f, -12f, -6f, 0f, 6f, 12f, 17f };

        public static Vector3[] Nodes { get; private set; }
        public static List<int>[] Links { get; private set; }

        private static Shader _lit;

        public static Material Mat(Color c)
        {
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(_lit) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
            return m;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localCenter, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static TextMesh Label(Transform parent, Vector3 localPos, string text, float size, Color col)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                tm.font = f;
                go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            }
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            return tm;
        }

        public static void Build(Transform root)
        {
            Transform map = new GameObject("TacticalArena_Map").transform;
            map.SetParent(root, false);

            Material floor = Mat(new Color(0.55f, 0.55f, 0.53f));
            Material wall = Mat(new Color(0.72f, 0.70f, 0.64f));
            Material inner = Mat(new Color(0.62f, 0.58f, 0.50f));
            Material red = Mat(new Color(0.62f, 0.16f, 0.12f));
            Material blue = Mat(new Color(0.14f, 0.30f, 0.55f));
            Material green = Mat(new Color(0.20f, 0.42f, 0.24f));
            Material crate = Mat(new Color(0.55f, 0.38f, 0.20f));
            Material barrier = Mat(new Color(0.80f, 0.80f, 0.78f));
            Material stripe = Mat(new Color(0.95f, 0.75f, 0.12f));

            Box("Floor", map, new Vector3(0f, -0.15f, 0f), new Vector3(61f, 0.3f, 41f), floor);
            // Perimeter (extends below the slab to hide uneven terrain)
            Box("WallN", map, new Vector3(0f, 0.5f, 20.3f), new Vector3(61.2f, 7f, 0.6f), wall);
            Box("WallS", map, new Vector3(0f, 0.5f, -20.3f), new Vector3(61.2f, 7f, 0.6f), wall);
            Box("WallE", map, new Vector3(30.3f, 0.5f, 0f), new Vector3(0.6f, 7f, 41.2f), wall);
            Box("WallW", map, new Vector3(-30.3f, 0.5f, 0f), new Vector3(0.6f, 7f, 41.2f), wall);

            // Lane dividers with a doorway at z = 0
            foreach (float x in new[] { -10f, 10f })
            {
                Box("Divider", map, new Vector3(x, 1.5f, -4.75f), new Vector3(0.6f, 3f, 6.5f), inner);
                Box("Divider", map, new Vector3(x, 1.5f, 4.75f), new Vector3(0.6f, 3f, 6.5f), inner);
            }

            // Containers
            Box("Container", map, new Vector3(-24f, 1.3f, 0f), new Vector3(6f, 2.6f, 2.4f), red);
            Box("Container", map, new Vector3(24f, 1.3f, 0f), new Vector3(6f, 2.6f, 2.4f), blue);
            Box("Container", map, new Vector3(-25f, 1.3f, -12f), new Vector3(4f, 2.6f, 2.4f), green);
            Box("Container", map, new Vector3(25f, 1.3f, 12f), new Vector3(4f, 2.6f, 2.4f), green);
            Box("Container", map, new Vector3(-25f, 1.3f, 12f), new Vector3(4f, 2.6f, 2.4f), blue);
            Box("Container", map, new Vector3(25f, 1.3f, -12f), new Vector3(4f, 2.6f, 2.4f), red);

            // Crates
            Vector2[] crates =
            {
                new Vector2(-12.5f, -5f), new Vector2(-17.5f, 5f), new Vector2(12.5f, 5f), new Vector2(17.5f, -5f),
                new Vector2(3f, -4f), new Vector2(-3f, 4f), new Vector2(3f, 10f), new Vector2(-3f, -10f),
                new Vector2(-12.5f, 13f), new Vector2(12.5f, -13f)
            };
            foreach (Vector2 c in crates) Box("Crate", map, new Vector3(c.x, 0.6f, c.y), new Vector3(1.2f, 1.2f, 1.2f), crate);

            // Low barriers
            Box("Barrier", map, new Vector3(0f, 0.5f, -13f), new Vector3(2f, 1f, 0.5f), barrier);
            Box("Barrier", map, new Vector3(0f, 0.5f, 13f), new Vector3(2f, 1f, 0.5f), barrier);
            Box("Barrier", map, new Vector3(-15f, 0.5f, -9f), new Vector3(2f, 1f, 0.5f), barrier);
            Box("Barrier", map, new Vector3(15f, 0.5f, 9f), new Vector3(2f, 1f, 0.5f), barrier);

            // Spawn floor stripes (no colliders)
            Box("SpawnStripeS", map, new Vector3(0f, 0.01f, -15.5f), new Vector3(40f, 0.02f, 0.25f), stripe, collider: false);
            Box("SpawnStripeN", map, new Vector3(0f, 0.01f, 15.5f), new Vector3(40f, 0.02f, 0.25f), stripe, collider: false);

            BuildGraph();
        }

        private static void BuildGraph()
        {
            int lanes = LaneX.Length, rows = LaneZ.Length;
            Nodes = new Vector3[lanes * rows];
            Links = new List<int>[Nodes.Length];
            for (int l = 0; l < lanes; l++)
            for (int r = 0; r < rows; r++)
            {
                int i = l * rows + r;
                Nodes[i] = new Vector3(LaneX[l], 0f, LaneZ[r]);
                Links[i] = new List<int>();
            }
            void Link(int a, int b) { Links[a].Add(b); Links[b].Add(a); }
            for (int l = 0; l < lanes; l++)
                for (int r = 0; r + 1 < rows; r++) Link(l * rows + r, l * rows + r + 1);
            int[] crossRows = { 0, 1, 3, 5, 6 }; // z = -17, -12, 0 (doorways), 12, 17
            foreach (int r in crossRows)
                for (int l = 0; l + 1 < lanes; l++) Link(l * rows + r, (l + 1) * rows + r);
        }

        public static int NearestNode(Vector3 local)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < Nodes.Length; i++)
            {
                float d = (Nodes[i] - local).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>BFS path of node indices from a to b (excluding a).</summary>
        public static List<int> Path(int a, int b)
        {
            var prev = new int[Nodes.Length];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var q = new Queue<int>();
            q.Enqueue(a);
            prev[a] = -1;
            while (q.Count > 0)
            {
                int n = q.Dequeue();
                if (n == b) break;
                foreach (int m in Links[n])
                {
                    if (prev[m] != -2) continue;
                    prev[m] = n;
                    q.Enqueue(m);
                }
            }
            var path = new List<int>();
            if (prev[b] == -2) return path;
            for (int n = b; n != a && n >= 0; n = prev[n]) path.Add(n);
            path.Reverse();
            return path;
        }
    }

    /// <summary>
    /// "Poligon Taktik": round-based tactical shootout against bots with a buy phase and in-match economy.
    /// The player walks, aims and fires freely; 9 rounds, first to 5 wins; rewards real money at the end.
    /// </summary>
    public sealed class TacticalArenaMatch : MonoBehaviour, IPlayableSportArena
    {
        public enum Phase { Idle, Buy, Live, RoundEnd, MatchOver }

        public const int RoundsToWin = 5;
        public const int MaxRounds = 9;
        private const float BuyTime = 15f;
        private const float LiveTime = 105f;
        private const float RoundEndTime = 4f;

        public static readonly int[] WeaponPrice = { 0, 1200, 2700, 4750 };
        public const int ArmorPrice = 650;
        public const int HelmetPrice = 1000;
        private static readonly float[] WeaponDamage = { 28f, 16f, 33f, 120f };

        // ---- state readable by the HUD
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public float PhaseTimer { get; private set; }
        public int RoundNumber { get; private set; }
        public int PlayerRounds { get; private set; }
        public int BotRounds { get; private set; }
        public int Money { get; private set; }
        public float Health { get; private set; }
        public bool HasArmor { get; private set; }
        public bool HasHelmet { get; private set; }
        public ShootingWeaponId Weapon { get; private set; }
        public int Ammo => _mag[(int)Weapon];
        public int MaxAmmo => LiveShootingRange.Weapons[(int)Weapon].BaseMag;
        public bool IsReloading => _reloadTimer > 0f;
        public bool IsAds => _ads;
        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Headshots { get; private set; }
        public int LastReward { get; private set; }
        public bool PlayerWonMatch { get; private set; }
        public string Banner { get; private set; }
        public int BotsAlive { get { int n = 0; foreach (var b in _bots) if (b != null && b.Alive) n++; return n; } }
        public bool OwnsWeapon(int i) => _owned[i];
        public readonly List<string> KillFeed = new List<string>();

        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public bool AcceptsPrimaryAction => _player != null;
        public bool HasSecondaryAction => _player != null;
        public Vector3 ReturnPosition => _returnPos;
        public Quaternion ReturnRotation => _returnRot;

        private PlayerFootController _player;
        private ThirdPersonCameraRig _cam;
        private TacticalArenaHud _hud;
        private readonly List<TacticalBot> _bots = new List<TacticalBot>();
        private readonly bool[] _owned = new bool[4];
        private readonly int[] _mag = new int[4];
        private Vector3 _returnPos;
        private Quaternion _returnRot = Quaternion.identity;
        private int _lossStreak;
        private bool _rewardPaid;

        private GameObject _gun;
        private Transform _muzzle;
        private GameObject _flash;
        private float _flashTimer;
        private float _fireCooldown;
        private float _reloadTimer;
        private float _reloadDuration;
        private float _recoil01;
        private float _bloom;
        private bool _ads;
        private bool _dead;
        private float _moveSpeedNow;
        private Material _tracerMat;
        private readonly List<(LineRenderer lr, float t)> _tracers = new List<(LineRenderer, float)>();

        public void SetReturnPoint(Vector3 pos, Quaternion rot)
        {
            _returnPos = pos;
            _returnRot = rot;
        }

        private static string L(string tr, string en) => LocalizationService.IsEnglish ? en : tr;
        private Vector3 W(Vector3 local) => transform.TransformPoint(local);

        // ================================================================ IPlayableSportArena

        public void BeginPlayerMatch(PlayerFootController player)
        {
            _player = player;
            _player.SetSeatedState(true);
            _cam = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_hud == null) _hud = new GameObject("OurWorld_TacticalArenaHud").AddComponent<TacticalArenaHud>();
            _hud.Attach(this);
            _hud.SetVisible(true);
            if (_tracerMat == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                _tracerMat = new Material(s) { color = new Color(1f, 0.9f, 0.55f) };
                if (_tracerMat.HasProperty("_BaseColor")) _tracerMat.SetColor("_BaseColor", new Color(1f, 0.9f, 0.55f));
            }
            StartMatch();
        }

        public void EndPlayerMatch()
        {
            ClearBots();
            DestroyGun();
            foreach (var t in _tracers) if (t.lr != null) Destroy(t.lr.gameObject);
            _tracers.Clear();
            if (_cam != null)
            {
                _cam.SetAimCameraOverride(false, Vector3.zero, 4.6f, 58f);
                _cam.SnapBehindTargetImmediate();
            }
            if (_player != null)
            {
                _player.Humanoid?.SetWeaponAimPose(false, false, 0f, 0f, 0f);
                _player.SetSeatedState(false);
            }
            _hud?.SetVisible(false);
            CurrentPhase = Phase.Idle;
            _player = null;
            HudRevision++;
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;
            if (CurrentPhase == Phase.MatchOver) { StartMatch(); return; }
            if (CurrentPhase == Phase.Live) TryFire();
        }

        public void TriggerSecondaryAction()
        {
            if (_player == null || CurrentPhase != Phase.Live || _dead) return;
            _ads = !_ads;
            ApplyCamera();
            GameFeelAudio.PlayUiClick();
        }

        public void TriggerPrimaryRelease(float holdSeconds) { }
        public void TriggerSecondaryRelease(float holdSeconds) { }
        public string PrimaryButtonLabel() => CurrentPhase == Phase.MatchOver ? L("TEKRAR", "REMATCH") : L("ATEŞ", "FIRE");
        public string SecondaryButtonLabel() => L("NİŞAN", "AIM");
        public string ControlsHintKey() => "sports.shooting.controls";
        public SportHudMeterState GetHudMeterState() => default;

        public string HudText()
        {
            return L($"Tur {RoundNumber} · SEN {PlayerRounds} – {BotRounds} BOT", $"Round {RoundNumber} · YOU {PlayerRounds} – {BotRounds} BOTS");
        }

        // ================================================================ match flow

        private void StartMatch()
        {
            RoundNumber = 0;
            PlayerRounds = 0;
            BotRounds = 0;
            Money = 800;
            Kills = Deaths = Headshots = 0;
            _lossStreak = 0;
            _rewardPaid = false;
            LastReward = 0;
            HasArmor = HasHelmet = false;
            for (int i = 0; i < 4; i++) _owned[i] = i == 0;
            KillFeed.Clear();
            StartRound();
        }

        private void StartRound()
        {
            RoundNumber++;
            ClearBots();
            _dead = false;
            Health = 100f;
            _ads = false;
            _reloadTimer = 0f;
            if (!_owned[(int)Weapon]) Weapon = BestOwned();
            for (int i = 0; i < 4; i++) _mag[i] = LiveShootingRange.Weapons[i].BaseMag;
            EquipGun(Weapon);

            _player.TeleportTo(W(TacticalArenaMap.PlayerSpawn) + Vector3.up * 0.02f, transform.rotation);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            _cam?.SetAimAngles(transform.eulerAngles.y, 2f);
            ApplyCamera();

            int n = Mathf.Min(2 + (RoundNumber - 1), 5);
            for (int i = 0; i < n; i++)
            {
                TacticalBot bot = TacticalBot.Spawn(this, i, W(TacticalArenaMap.BotSpawns[i]), RoundNumber >= 3 ? ShootingWeaponId.TacticalCarbine : ShootingWeaponId.Pistol9mm);
                _bots.Add(bot);
            }

            SetPhase(Phase.Buy, BuyTime);
            Banner = L($"TUR {RoundNumber} · Satın alma süresi (B)", $"ROUND {RoundNumber} · Buy time (B)");
            _hud?.SetBuyMenu(true);
            GameFeelAudio.PlayRangeBuzzer();
        }

        private void SetPhase(Phase p, float time)
        {
            CurrentPhase = p;
            PhaseTimer = time;
            HudRevision++;
        }

        private void EndRound(bool playerWon, string reasonTr, string reasonEn)
        {
            if (CurrentPhase != Phase.Live) return;
            if (playerWon)
            {
                PlayerRounds++;
                Money += 3250;
                _lossStreak = 0;
            }
            else
            {
                BotRounds++;
                Money += Mathf.Min(1400 + 500 * _lossStreak, 3400);
                _lossStreak++;
            }
            Money = Mathf.Min(Money, 16000);
            Banner = (playerWon ? L("TURU KAZANDIN", "ROUND WON") : L("TURU KAYBETTİN", "ROUND LOST")) + " · " + L(reasonTr, reasonEn);
            _ads = false;
            ApplyCamera();
            SetPhase(Phase.RoundEnd, RoundEndTime);
            GameFeelAudio.PlayRangeBuzzer();
        }

        private void FinishMatch()
        {
            PlayerWonMatch = PlayerRounds > BotRounds;
            Banner = PlayerWonMatch ? L("MAÇI KAZANDIN!", "MATCH WON!") : L("MAÇI KAYBETTİN", "MATCH LOST");
            if (!_rewardPaid)
            {
                _rewardPaid = true;
                LastReward = PlayerWonMatch ? 600 + 40 * Kills : 150 + 25 * Kills;
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.AddMoney(LastReward);
                    SaveManager.Instance.Save();
                }
                GameFeelAudio.PlayCoinChime();
            }
            _ads = false;
            ApplyCamera();
            ClearBots();
            SetPhase(Phase.MatchOver, 0f);
        }

        private void ClearBots()
        {
            foreach (TacticalBot b in _bots) if (b != null) Destroy(b.gameObject);
            _bots.Clear();
        }

        private ShootingWeaponId BestOwned()
        {
            for (int i = 3; i >= 0; i--) if (_owned[i]) return (ShootingWeaponId)i;
            return ShootingWeaponId.Pistol9mm;
        }

        // ================================================================ buying

        public bool CanBuy => CurrentPhase == Phase.Buy;

        /// <summary>0..3 = weapons, 4 = armor, 5 = armor + helmet.</summary>
        public void Buy(int item)
        {
            if (!CanBuy) return;
            int price = item < 4 ? WeaponPrice[item] : (item == 4 ? ArmorPrice : HelmetPrice);
            bool already = item < 4 ? _owned[item] : (item == 4 ? HasArmor : HasHelmet);
            if (already)
            {
                if (item < 4) SelectWeapon((ShootingWeaponId)item);
                return;
            }
            if (Money < price)
            {
                Banner = L("Yetersiz para!", "Not enough money!");
                GameFeelAudio.PlayEmptyClick();
                HudRevision++;
                return;
            }
            Money -= price;
            if (item < 4)
            {
                _owned[item] = true;
                SelectWeapon((ShootingWeaponId)item);
            }
            else
            {
                HasArmor = true;
                if (item == 5) HasHelmet = true;
            }
            GameFeelAudio.PlayCoinChime();
            HudRevision++;
        }

        public void SelectWeapon(ShootingWeaponId id)
        {
            if (!_owned[(int)id] || _dead) return;
            if (Weapon == id && _gun != null) return;
            Weapon = id;
            _reloadTimer = 0f;
            _ads = false;
            EquipGun(id);
            ApplyCamera();
            GameFeelAudio.PlayReloadClick(complete: true);
            HudRevision++;
        }

        public void CycleWeapon()
        {
            for (int k = 1; k <= 4; k++)
            {
                int i = ((int)Weapon + k) % 4;
                if (_owned[i]) { SelectWeapon((ShootingWeaponId)i); return; }
            }
        }

        // ================================================================ update

        private void Update()
        {
            if (_player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            HandleKeys();
            UpdateTracers(dt);
            if (_flashTimer > 0f) { _flashTimer -= dt; if (_flashTimer <= 0f && _flash != null) _flash.SetActive(false); }
            if (_fireCooldown > 0f) _fireCooldown -= dt;
            _recoil01 = Mathf.MoveTowards(_recoil01, 0f, dt * 6f);
            _bloom = Mathf.MoveTowards(_bloom, 0f, dt * 4f);
            if (_reloadTimer > 0f)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    _mag[(int)Weapon] = MaxAmmo;
                    GameFeelAudio.PlayReloadClick(complete: true);
                }
            }

            switch (CurrentPhase)
            {
                case Phase.Buy:
                    PhaseTimer -= dt;
                    UpdatePose(0f, Vector3.zero, dt);
                    if (PhaseTimer <= 0f)
                    {
                        _hud?.SetBuyMenu(false);
                        Banner = L("BAŞLA!", "GO!");
                        SetPhase(Phase.Live, LiveTime);
                        GameFeelAudio.PlayRangeBuzzer();
                    }
                    break;
                case Phase.Live:
                    PhaseTimer -= dt;
                    if (!_dead)
                    {
                        UpdateMovement(dt);
                        InputHub input = InputHub.Instance;
                        if (input != null && input.AttackHeld && LiveShootingRange.Weapons[(int)Weapon].IsFullAuto) TryFire();
                    }
                    if (BotsAlive == 0) EndRound(true, "Tüm botlar etkisiz", "All bots eliminated");
                    else if (PhaseTimer <= 0f) EndRound(false, "Süre doldu", "Time ran out");
                    break;
                case Phase.RoundEnd:
                    PhaseTimer -= dt;
                    UpdatePose(0f, Vector3.zero, dt);
                    if (PhaseTimer <= 0f)
                    {
                        if (PlayerRounds >= RoundsToWin || BotRounds >= RoundsToWin || RoundNumber >= MaxRounds) FinishMatch();
                        else StartRound();
                    }
                    break;
                case Phase.MatchOver:
                    UpdatePose(0f, Vector3.zero, dt);
                    break;
            }
            HudRevision++;
        }

        private void HandleKeys()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.bKey.wasPressedThisFrame && CanBuy) _hud?.SetBuyMenu(!_hud.BuyMenuOpen);
                if (kb.rKey.wasPressedThisFrame) StartReload();
                if (kb.qKey.wasPressedThisFrame) CycleWeapon();
                Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
                for (int i = 0; i < digits.Length; i++)
                {
                    if (!kb[digits[i]].wasPressedThisFrame) continue;
                    if (CanBuy && _hud != null && _hud.BuyMenuOpen) Buy(i);
                    else if (i < 4) SelectWeapon((ShootingWeaponId)i);
                }
            }
            if (mouse != null && mouse.rightButton.wasPressedThisFrame) TriggerSecondaryAction();
        }

        private void UpdateMovement(float dt)
        {
            InputHub input = InputHub.Instance;
            Vector2 mv = input != null ? input.MoveInput : Vector2.zero;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            float speed = _ads ? 2.4f : (input != null && input.SprintHeld ? 5.6f : 4.2f);
            Vector3 fwd = _cam != null ? _cam.FlatForward : _player.transform.forward;
            Vector3 right = _cam != null ? _cam.FlatRight : _player.transform.right;
            Vector3 dir = fwd * mv.y + right * mv.x;
            Vector3 delta = dir * speed * dt;
            Vector3 pos = _player.transform.position;
            if (delta.sqrMagnitude > 1e-6f) pos = MoveWithCollision(pos, delta);

            // Keep inside the arena floor
            Vector3 local = transform.InverseTransformPoint(pos);
            local.x = Mathf.Clamp(local.x, -29.5f, 29.5f);
            local.z = Mathf.Clamp(local.z, -19.5f, 19.5f);
            local.y = 0.02f;
            pos = W(local);

            _moveSpeedNow = dir.magnitude * speed;
            _player.transform.position = pos;
            UpdatePose(_moveSpeedNow, dir, dt);
        }

        private static Vector3 MoveWithCollision(Vector3 pos, Vector3 delta)
        {
            const float r = 0.3f;
            for (int iter = 0; iter < 2 && delta.sqrMagnitude > 1e-6f; iter++)
            {
                Vector3 p0 = pos + Vector3.up * (r + 0.05f);
                Vector3 p1 = pos + Vector3.up * 1.6f;
                float dist = delta.magnitude;
                Vector3 dir = delta / dist;
                if (Physics.CapsuleCast(p0, p1, r, dir, out RaycastHit hit, dist + 0.04f, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<TacticalBot>() == null)
                {
                    float allowed = Mathf.Max(0f, hit.distance - 0.04f);
                    pos += dir * allowed;
                    Vector3 rest = delta - dir * allowed;
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude < 1e-4f) break;
                    n.Normalize();
                    delta = rest - Vector3.Dot(rest, n) * n;
                }
                else
                {
                    pos += delta;
                    break;
                }
            }
            return pos;
        }

        private void UpdatePose(float speed, Vector3 travelDir, float dt)
        {
            if (_player == null) return;
            ProceduralHumanoid hum = _player.Humanoid;
            if (_cam != null && !_dead)
            {
                Quaternion bodyRot = Quaternion.Euler(0f, _cam.Yaw, 0f);
                _player.transform.rotation = Quaternion.Slerp(_player.transform.rotation, bodyRot, 1f - Mathf.Exp(-16f * dt));
            }
            if (hum == null) return;
            if (_dead) return;
            WeaponSpec spec = LiveShootingRange.Weapons[(int)Weapon];
            float reload = _reloadTimer > 0f && _reloadDuration > 0.01f ? 1f - _reloadTimer / _reloadDuration : 0f;
            hum.SetLocomotion(speed, true, 0f, travelDir);
            hum.SetWeaponAimPose(CurrentPhase != Phase.MatchOver, spec.IsLongGun, _cam != null ? _cam.Pitch : 0f, _recoil01, reload);
            if (_gun != null)
            {
                Vector3 gp = hum.WeaponGripWorldPos;
                Quaternion gr = hum.WeaponGripWorldRot;
                if (gp.sqrMagnitude < 0.01f)
                {
                    gp = _player.transform.position + Vector3.up * 1.38f + _player.transform.forward * 0.35f;
                    gr = _player.transform.rotation;
                }
                _gun.transform.position = gp + gr * spec.GripLocalOffset;
                _gun.transform.rotation = gr * Quaternion.Euler(spec.GripLocalEuler);
            }
        }

        private void ApplyCamera()
        {
            if (_cam == null) return;
            WeaponSpec spec = LiveShootingRange.Weapons[(int)Weapon];
            bool ads = _ads && CurrentPhase == Phase.Live && !_dead;
            float fov = ads ? (Weapon == ShootingWeaponId.Sniper100m ? 20f : spec.AdsFov + 8f) : 60f;
            float sens = ads ? Mathf.Max(0.3f, spec.AdsSensScale + 0.1f) : 0.85f;
            _cam.SetAimCameraOverride(true, new Vector3(ads ? 0.42f : 0.55f, 1.56f, 0f), ads ? 1.1f : 2.3f, fov, sens,
                minPitch: -40f, maxPitch: 40f, yawCenterDeg: 0f, yawMaxHalfArcDeg: 180f);
        }

        // ================================================================ weapon

        private void EquipGun(ShootingWeaponId id)
        {
            DestroyGun();
            WeaponSpec spec = LiveShootingRange.Weapons[(int)id];
            _gun = OurWorldModelLibrary.InstantiateModel(spec.ModelName, transform, Vector3.zero, Quaternion.identity, spec.Scale, removeColliders: true);
            _muzzle = _gun != null ? OurWorldModelLibrary.FindPart(_gun.transform, "Part_Muzzle") : null;
            _flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(_flash.GetComponent<Collider>());
            _flash.name = "MuzzleFlash";
            _flash.transform.SetParent(transform, false);
            _flash.transform.localScale = Vector3.one * 0.12f;
            _flash.GetComponent<MeshRenderer>().sharedMaterial = _tracerMat;
            _flash.SetActive(false);
        }

        private void DestroyGun()
        {
            if (_gun != null) Destroy(_gun);
            if (_flash != null) Destroy(_flash);
            _gun = null;
            _flash = null;
            _muzzle = null;
        }

        public void StartReload()
        {
            if (_dead || _reloadTimer > 0f || CurrentPhase == Phase.MatchOver) return;
            if (_mag[(int)Weapon] >= MaxAmmo) return;
            WeaponSpec spec = LiveShootingRange.Weapons[(int)Weapon];
            _reloadDuration = spec.ReloadTime;
            _reloadTimer = spec.ReloadTime;
            _ads = false;
            ApplyCamera();
            GameFeelAudio.PlayReloadClick(complete: false);
        }

        private void TryFire()
        {
            if (_dead || _fireCooldown > 0f || _reloadTimer > 0f || _cam == null) return;
            int wi = (int)Weapon;
            if (_mag[wi] <= 0)
            {
                GameFeelAudio.PlayEmptyClick();
                StartReload();
                return;
            }
            WeaponSpec spec = LiveShootingRange.Weapons[wi];
            _mag[wi]--;
            _fireCooldown = spec.FireInterval;
            _recoil01 = 1f;
            switch (Weapon)
            {
                case ShootingWeaponId.Pistol9mm: GameFeelAudio.PlayGunshotPistol(false); break;
                case ShootingWeaponId.TrapShotgun: GameFeelAudio.PlayGunshotShotgun(); break;
                case ShootingWeaponId.TacticalCarbine: GameFeelAudio.PlayGunshotCarbine(false); break;
                default: GameFeelAudio.PlayGunshotSniper(); break;
            }

            Vector3 muzzle = _muzzle != null ? _muzzle.position : _player.transform.position + Vector3.up * 1.45f + _player.transform.forward * 0.6f;
            if (_flash != null)
            {
                _flash.transform.position = muzzle;
                _flash.SetActive(true);
                _flashTimer = 0.05f;
            }

            float spread = (_ads ? spec.AdsSpreadDeg : spec.HipSpreadDeg) + _bloom * 0.3f;
            if (_moveSpeedNow > 0.5f) spread *= 2.2f;
            if (Weapon == ShootingWeaponId.Sniper100m && !_ads) spread = Mathf.Max(spread, 4f);

            Ray aim = _cam.GetAimRay();
            int pellets = Mathf.Max(1, spec.Pellets);
            bool anyHit = false, anyHead = false;
            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = aim.direction;
                if (spread > 0.01f)
                {
                    dir = Quaternion.AngleAxis(Random.Range(-spread, spread), _cam.transform.right) *
                          Quaternion.AngleAxis(Random.Range(-spread, spread), Vector3.up) * dir;
                }
                // Start the ray at the player's depth so walls between camera and player are ignored
                float skip = Vector3.Dot(_player.transform.position + Vector3.up * 1.4f - aim.origin, dir);
                Vector3 origin = aim.origin + dir * Mathf.Max(0f, skip);
                if (Physics.Raycast(origin, dir, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                {
                    SpawnTracer(muzzle, hit.point);
                    TacticalBot bot = hit.collider.GetComponentInParent<TacticalBot>();
                    if (bot != null && bot.Alive)
                    {
                        bool head = hit.point.y - bot.transform.position.y > 1.45f;
                        float dmg = WeaponDamage[wi];
                        float d = hit.distance;
                        if (d > 25f && Weapon != ShootingWeaponId.Sniper100m) dmg *= Mathf.Max(0.5f, 1f - (d - 25f) * 0.006f);
                        if (head) dmg *= 4f;
                        anyHit = true;
                        anyHead |= head;
                        if (bot.TakeDamage(dmg, _player.transform.position))
                        {
                            Kills++;
                            Money += 300 + (head ? 100 : 0);
                            if (head) Headshots++;
                            AddFeed(L($"SEN ➜ {bot.DisplayName}", $"YOU ➜ {bot.DisplayName}") + (head ? L(" (KAFA)", " (HEAD)") : string.Empty));
                        }
                        GameFeelAudio.SpawnBurst(hit.point, new Color(0.75f, 0.1f, 0.1f), 6, 0.25f);
                    }
                    else
                    {
                        GameFeelAudio.SpawnBurst(hit.point, new Color(0.8f, 0.76f, 0.66f), 4, 0.25f);
                    }
                }
                else SpawnTracer(muzzle, origin + dir * 100f);
            }
            if (anyHit) _hud?.ShowHitmarker(anyHead);

            float kick = spec.RecoilPitch * (_ads ? 0.75f : 1f);
            _cam.ApplyAimKick(kick, Random.Range(-spec.RecoilYaw, spec.RecoilYaw));
            _cam.AddShake(0.02f * spec.RecoilPitch, 0.08f);
            _bloom = Mathf.Min(6f, _bloom + spec.RecoilPitch * 0.5f);
            if (_mag[wi] == 0) StartReload();
        }

        private void SpawnTracer(Vector3 a, Vector3 b)
        {
            GameObject go = new GameObject("Tracer");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = 0.02f;
            lr.endWidth = 0.008f;
            lr.sharedMaterial = _tracerMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _tracers.Add((lr, 0.07f));
        }

        private void UpdateTracers(float dt)
        {
            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                var t = _tracers[i];
                t.t -= dt;
                if (t.t <= 0f || t.lr == null)
                {
                    if (t.lr != null) Destroy(t.lr.gameObject);
                    _tracers.RemoveAt(i);
                }
                else _tracers[i] = t;
            }
        }

        /// <summary>Spawns a short-lived tracer for bot gunfire.</summary>
        public void BotTracer(Vector3 a, Vector3 b) => SpawnTracer(a, b);

        public void AddFeed(string line)
        {
            KillFeed.Add(line);
            while (KillFeed.Count > 4) KillFeed.RemoveAt(0);
            HudRevision++;
        }

        // ================================================================ player damage (called by bots)

        public Vector3 PlayerChest => _player != null ? _player.transform.position + Vector3.up * 1.3f : Vector3.zero;
        public bool PlayerAlive => _player != null && !_dead && CurrentPhase == Phase.Live;
        public bool PlayerMoving => _moveSpeedNow > 0.5f;
        public Transform PlayerTransform => _player != null ? _player.transform : null;

        public void DamagePlayer(float amount, TacticalBot from)
        {
            if (!PlayerAlive) return;
            if (HasArmor) amount *= 0.6f;
            Health -= amount;
            _hud?.FlashDamage();
            _cam?.AddShake(0.12f, 0.15f);
            if (Health > 0f) return;

            Health = 0f;
            _dead = true;
            Deaths++;
            HasArmor = HasHelmet = false;
            for (int i = 1; i < 4; i++) _owned[i] = false;
            Weapon = ShootingWeaponId.Pistol9mm;
            _player.Humanoid?.SetWeaponAimPose(false, false, 0f, 0f, 0f);
            _player.Humanoid?.PlayKnockdown(3f);
            if (from != null) AddFeed(L($"{from.DisplayName} ➜ SEN", $"{from.DisplayName} ➜ YOU"));
            EndRound(false, "Etkisiz hale getirildin", "You were eliminated");
        }

        public void OnBotKilled(TacticalBot bot) => HudRevision++;
    }

    /// <summary>A simple tactical bot: advances along the waypoint graph, engages on sight with burst fire, searches when it loses contact.</summary>
    public sealed class TacticalBot : MonoBehaviour
    {
        private enum State { Advance, Engage, Search, Dead }

        private TacticalArenaMatch _match;
        private ProceduralHumanoid _hum;
        private CapsuleCollider _col;
        private GameObject _gun;
        private Transform _muzzle;
        private ShootingWeaponId _weapon;
        private State _state = State.Advance;
        private float _health = 100f;
        private List<int> _path = new List<int>();
        private int _pathIdx;
        private float _reaction;
        private int _burstLeft;
        private float _shotTimer;
        private float _burstPause;
        private float _searchTimer;
        private Vector3 _lastSeen;
        private float _strafeDir = 1f;
        private float _strafeTimer;
        private float _sightTimer;
        private bool _hasSight;
        private float _moveSpeed;
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        public bool Alive => _state != State.Dead;
        public string DisplayName { get; private set; }

        public static TacticalBot Spawn(TacticalArenaMatch match, int index, Vector3 worldPos, ShootingWeaponId weapon)
        {
            GameObject root = new GameObject("TacticalBot_" + index);
            root.transform.SetParent(match.transform, true);
            root.transform.position = worldPos + Vector3.up * 0.02f;
            root.transform.rotation = match.transform.rotation * Quaternion.Euler(0f, 180f, 0f);

            Color shirt = new Color(0.55f + 0.05f * index, 0.12f, 0.10f);
            ProceduralHumanoid hum = ProceduralHumanoid.Build(root.transform,
                TacticalArenaMap.Mat(new Color(0.80f, 0.62f, 0.50f)), TacticalArenaMap.Mat(shirt),
                TacticalArenaMap.Mat(new Color(0.18f, 0.18f, 0.20f)), TacticalArenaMap.Mat(new Color(0.10f, 0.10f, 0.10f)),
                TacticalArenaMap.Mat(new Color(0.12f, 0.09f, 0.07f)));
            hum.transform.localPosition = Vector3.zero;
            hum.transform.localRotation = Quaternion.identity;
            foreach (Collider c in hum.GetComponentsInChildren<Collider>(true)) Destroy(c);
            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, shirt, leatherCoat: false);

            TacticalBot bot = root.AddComponent<TacticalBot>();
            bot._match = match;
            bot._hum = hum;
            bot._weapon = weapon;
            bot.DisplayName = "Bot " + (index + 1);
            bot._col = root.AddComponent<CapsuleCollider>();
            bot._col.radius = 0.35f;
            bot._col.height = 1.8f;
            bot._col.center = new Vector3(0f, 0.9f, 0f);
            WeaponSpec spec = LiveShootingRange.Weapons[(int)weapon];
            bot._gun = OurWorldModelLibrary.InstantiateModel(spec.ModelName, root.transform, Vector3.zero, Quaternion.identity, spec.Scale, removeColliders: true);
            bot._muzzle = bot._gun != null ? OurWorldModelLibrary.FindPart(bot._gun.transform, "Part_Muzzle") : null;
            bot._moveSpeed = Random.Range(3.0f, 3.6f);
            bot.PickAdvanceTarget();
            return bot;
        }

        private Vector3 Local => _match.transform.InverseTransformPoint(transform.position);

        private void PickAdvanceTarget()
        {
            // Head toward the player's half of the map, or straight at the player's last position late in the round.
            Vector3 goal = _match.PlayerTransform != null && Random.value < 0.5f
                ? _match.transform.InverseTransformPoint(_match.PlayerTransform.position)
                : new Vector3(new[] { -15f, 0f, 15f }[Random.Range(0, 3)], 0f, Random.Range(-17f, -6f));
            GoTo(goal);
        }

        private void GoTo(Vector3 localGoal)
        {
            int a = TacticalArenaMap.NearestNode(Local);
            int b = TacticalArenaMap.NearestNode(localGoal);
            _path = TacticalArenaMap.Path(a, b);
            _path.Insert(0, a);
            _pathIdx = 0;
        }

        public bool TakeDamage(float dmg, Vector3 fromWorld)
        {
            if (!Alive) return false;
            _health -= dmg;
            if (_health <= 0f)
            {
                Die();
                return true;
            }
            _lastSeen = fromWorld;
            if (_state != State.Engage)
            {
                _state = State.Engage;
                _reaction = Random.Range(0.2f, 0.45f);
            }
            return false;
        }

        private void Die()
        {
            _state = State.Dead;
            if (_col != null) _col.enabled = false;
            _hum?.SetWeaponAimPose(false, false, 0f, 0f, 0f);
            _hum?.PlayKnockdown(99f);
            if (_gun != null) Destroy(_gun);
            _match.OnBotKilled(this);
            Destroy(gameObject, 4f);
        }

        private bool CanSeePlayer(out float dist)
        {
            dist = 0f;
            if (!_match.PlayerAlive) return false;
            Vector3 eye = transform.position + Vector3.up * 1.55f;
            Vector3 target = _match.PlayerChest;
            Vector3 d = target - eye;
            dist = d.magnitude;
            if (dist > 40f) return false;
            int n = Physics.RaycastNonAlloc(eye, d / dist, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i].collider;
                if (c == null || c.GetComponentInParent<TacticalBot>() != null) continue;
                if (_match.PlayerTransform != null && c.transform.IsChildOf(_match.PlayerTransform)) continue;
                return false; // wall / cover in the way
            }
            return true;
        }

        private void Update()
        {
            if (_state == State.Dead || _match == null) return;
            float dt = Time.deltaTime;
            if (_match.CurrentPhase != TacticalArenaMatch.Phase.Live)
            {
                Pose(0f, Vector3.zero, false);
                return;
            }

            _sightTimer -= dt;
            if (_sightTimer <= 0f)
            {
                _sightTimer = 0.15f;
                _hasSight = CanSeePlayer(out _);
            }

            if (_hasSight)
            {
                _lastSeen = _match.PlayerTransform.position;
                if (_state != State.Engage)
                {
                    _state = State.Engage;
                    _reaction = Random.Range(0.45f, 0.8f);
                    _burstLeft = 0;
                }
            }
            else if (_state == State.Engage)
            {
                _state = State.Search;
                _searchTimer = 6f;
                GoTo(_match.transform.InverseTransformPoint(_lastSeen));
            }

            switch (_state)
            {
                case State.Advance:
                    if (!FollowPath(dt)) PickAdvanceTarget();
                    break;
                case State.Search:
                    _searchTimer -= dt;
                    if (!FollowPath(dt) || _searchTimer <= 0f)
                    {
                        _state = State.Advance;
                        PickAdvanceTarget();
                    }
                    break;
                case State.Engage:
                    Engage(dt);
                    break;
            }
        }

        private bool FollowPath(float dt)
        {
            if (_path == null || _pathIdx >= _path.Count) { Pose(0f, Vector3.zero, false); return false; }
            Vector3 target = _match.transform.TransformPoint(TacticalArenaMap.Nodes[_path[_pathIdx]]);
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.magnitude < 0.4f)
            {
                _pathIdx++;
                return _pathIdx < _path.Count;
            }
            Vector3 dir = to.normalized;
            transform.position += dir * _moveSpeed * dt;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-8f * dt));
            Pose(_moveSpeed, dir, false);
            return true;
        }

        private void Engage(float dt)
        {
            Vector3 to = _match.PlayerTransform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-10f * dt));

            // Light strafing while shooting
            _strafeTimer -= dt;
            if (_strafeTimer <= 0f)
            {
                _strafeTimer = Random.Range(0.6f, 1.4f);
                _strafeDir = Random.value < 0.4f ? 0f : (Random.value < 0.5f ? -1f : 1f);
            }
            Vector3 strafe = transform.right * _strafeDir * 1.6f * dt;
            if (strafe.sqrMagnitude > 0f && !Physics.Raycast(transform.position + Vector3.up * 0.9f, transform.right * _strafeDir, 0.7f, ~0, QueryTriggerInteraction.Ignore))
            {
                Vector3 np = transform.position + strafe;
                Vector3 l = _match.transform.InverseTransformPoint(np);
                if (Mathf.Abs(l.x) < 29f && Mathf.Abs(l.z) < 19f) transform.position = np;
            }
            Pose(_strafeDir != 0f ? 1.6f : 0f, transform.right * _strafeDir, true);

            if (_reaction > 0f) { _reaction -= dt; return; }
            if (_burstPause > 0f) { _burstPause -= dt; return; }
            if (_burstLeft <= 0) _burstLeft = _weapon == ShootingWeaponId.Pistol9mm ? 2 : 3;
            _shotTimer -= dt;
            if (_shotTimer > 0f) return;
            WeaponSpec spec = LiveShootingRange.Weapons[(int)_weapon];
            _shotTimer = Mathf.Max(0.12f, spec.FireInterval * 1.3f);
            _burstLeft--;
            if (_burstLeft <= 0) _burstPause = Random.Range(0.5f, 0.9f);
            Shoot();
        }

        private void Shoot()
        {
            if (_weapon == ShootingWeaponId.Pistol9mm) GameFeelAudio.PlayGunshotPistol(false);
            else GameFeelAudio.PlayGunshotCarbine(false);
            Vector3 muzzle = _muzzle != null ? _muzzle.position : transform.position + Vector3.up * 1.4f + transform.forward * 0.6f;
            Vector3 target = _match.PlayerChest;
            float dist = Vector3.Distance(muzzle, target);
            float hitChance = 0.55f - dist * 0.008f;
            if (_match.PlayerMoving) hitChance *= 0.7f;
            hitChance = Mathf.Clamp(hitChance, 0.08f, 0.6f);
            bool hit = Random.value < hitChance;
            Vector3 end = hit ? target : target + Random.insideUnitSphere * 1.2f + (target - muzzle).normalized * 6f;
            _match.BotTracer(muzzle, end);
            if (hit) _match.DamagePlayer(14f, this);
        }

        private void Pose(float speed, Vector3 dir, bool aiming)
        {
            if (_hum == null) return;
            _hum.SetLocomotion(speed, true, 0f, dir);
            WeaponSpec spec = LiveShootingRange.Weapons[(int)_weapon];
            float pitch = 0f;
            if (aiming && _match.PlayerTransform != null)
            {
                Vector3 d = _match.PlayerChest - (transform.position + Vector3.up * 1.5f);
                pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            }
            _hum.SetWeaponAimPose(true, spec.IsLongGun, pitch, 0f, 0f);
            if (_gun != null)
            {
                Vector3 gp = _hum.WeaponGripWorldPos;
                Quaternion gr = _hum.WeaponGripWorldRot;
                if (gp.sqrMagnitude < 0.01f)
                {
                    gp = transform.position + Vector3.up * 1.38f + transform.forward * 0.35f;
                    gr = transform.rotation;
                }
                _gun.transform.position = gp + gr * spec.GripLocalOffset;
                _gun.transform.rotation = gr * Quaternion.Euler(spec.GripLocalEuler);
            }
        }
    }
}
