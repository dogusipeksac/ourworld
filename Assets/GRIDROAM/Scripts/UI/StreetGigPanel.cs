using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Touch + keyboard mini-games for the street gigs:
    ///  - Simit rush: read the customer's order, tap the exact items onto the tray and hand it over before their
    ///    patience runs out. Combo raises the price multiplier, fast service earns tips.
    ///  - Busking: Hicaz bağlama notes slide into the hit zone; tap the matching string (or keys 1-4) on time.
    ///    Clean notes grow the crowd, a bigger crowd tips more per note.
    /// Payout (with the hustle streak multiplier) is reported through the callback when the shift ends.
    /// </summary>
    public sealed class StreetGigPanel : MonoBehaviour
    {
        public static StreetGigPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }
        public StreetGigKind CurrentKind => _kind;

        private static readonly Color CardCol = new Color(0.075f, 0.105f, 0.165f, 0.97f);
        private static readonly Color AreaCol = new Color(0.12f, 0.16f, 0.24f, 1f);
        private static readonly Color Amber = new Color(0.96f, 0.68f, 0.18f, 1f);
        private static readonly Color Good = new Color(0.20f, 0.78f, 0.45f, 1f);
        private static readonly Color Bad = new Color(0.90f, 0.26f, 0.22f, 1f);
        private static readonly Color Ink = new Color(0.96f, 0.98f, 1f, 1f);
        private static readonly Color Dim = new Color(0.62f, 0.68f, 0.78f, 1f);

        private static readonly string[] ItemTr = { "Simit", "Çay", "Poğaça", "Ayran" };
        private static readonly string[] ItemEn = { "Simit", "Tea", "Pastry", "Ayran" };
        private static readonly int[] ItemPrice = { 10, 6, 12, 8 };
        private static readonly Color[] ItemCol =
        {
            new Color(0.78f, 0.52f, 0.22f), new Color(0.72f, 0.18f, 0.14f), new Color(0.90f, 0.78f, 0.45f), new Color(0.85f, 0.90f, 0.95f)
        };
        private static readonly string[] Customers =
        {
            "Ahmet Amca", "Zeynep", "Mehmet Usta", "Ayşe Teyze", "Emre", "Fatma Hanım", "Kerem", "Elif", "Hasan Abi", "Selin",
            "Murat", "Hatice Nine", "Can", "Derya", "Yusuf", "Büşra"
        };
        private static readonly Color[] LaneCol =
        {
            new Color(0.95f, 0.36f, 0.30f), new Color(0.98f, 0.76f, 0.22f), new Color(0.32f, 0.82f, 0.48f), new Color(0.36f, 0.62f, 0.98f)
        };

        private Font _font;
        private GameObject _root;
        private RectTransform _card;
        private RectTransform _accent;
        private Text _title;
        private Text _instr;
        private Text _status;
        private Text _hud;
        private RectTransform _area;
        private Button _quitBtn;

        private StreetGigKind _kind;
        private float _streak;
        private Transform _station;
        private StreetGigStation _stationComp;
        private Action<int, float> _onFinish;
        private float _timeLeft;
        private float _rawEarned;
        private float _payScale = 1f;
        private bool _ended;
        private float _closeAt = -1f;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        // ---- simit
        private const float SimitShift = 45f;
        private readonly int[] _order = new int[4];
        private readonly int[] _tray = new int[4];
        private string _customer;
        private float _patience;
        private float _patienceMax;
        private int _served;
        private int _mistakes;
        private int _combo;
        private Text _orderText;
        private Text _trayText;
        private Text _customerText;
        private RectTransform _patienceFill;
        private Image _patienceImg;

        // ---- busking
        private const float SongLength = 36f;
        private const float ZoneX = -360f;
        private const float SpawnX = 470f;
        private sealed class Note { public RectTransform Rt; public int Lane; public float X; public bool Judged; }
        private readonly List<Note> _notes = new List<Note>();
        private float _songT;
        private float _nextNoteAt;
        private float _noteSpeed;
        private int _perfect, _goodHits, _miss, _totalNotes;
        private float _crowd;
        private RectTransform _track;
        private RectTransform _crowdFill;
        private Image[] _laneBtnImgs;
        private AudioSource _audio;
        private AudioClip[] _tones;
        private float _feedbackUntil;

        private static bool IsEn => LocalizationService.IsEnglish;

        public static StreetGigPanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_StreetGigPanel");
            DontDestroyOnLoad(go);
            return go.AddComponent<StreetGigPanel>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            BuildTones();
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================================================================= entry / exit

        public void Begin(StreetGigKind kind, float streakMult, Transform station, Action<int, float> onFinish, float payScale = 1f)
        {
            ClearSpawned();
            _payScale = Mathf.Max(0.05f, payScale);
            _kind = kind;
            _streak = Mathf.Max(1f, streakMult);
            _station = station;
            _stationComp = station != null ? station.GetComponent<StreetGigStation>() : null;
            _onFinish = onFinish;
            _rawEarned = 0f;
            _ended = false;
            _closeAt = -1f;
            IsOpen = true;
            _root.SetActive(true);
            _quitBtn.gameObject.SetActive(true);
            ApplyLayoutForKind(kind);
            if (EventSystem.current == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                DontDestroyOnLoad(es);
            }
            if (kind == StreetGigKind.SimitStand) BeginSimit();
            else BeginBusking();
        }

        private void ApplyLayoutForKind(StreetGigKind kind)
        {
            Image scrim = _root.GetComponent<Image>();
            Image cardImg = _card.GetComponent<Image>();
            if (kind == StreetGigKind.SimitStand)
            {
                // Transparent live-3D mode! Keep upper 70% of the screen completely open
                // so the player sees Deniz behind the OW_SimitCart & 3D customers walking up!
                scrim.color = new Color(0f, 0f, 0f, 0f);
                scrim.raycastTarget = false;
                cardImg.color = new Color(0.08f, 0.10f, 0.14f, 0.88f);
                _card.anchoredPosition = new Vector2(0f, -345f);
                _card.sizeDelta = new Vector2(1380f, 330f);
                _accent.anchoredPosition = new Vector2(0f, 161f);
                _accent.sizeDelta = new Vector2(1380f, 6f);
                _title.gameObject.SetActive(false);
                _instr.gameObject.SetActive(false);
                _hud.rectTransform.anchoredPosition = new Vector2(-110f, 134f);
                _hud.rectTransform.sizeDelta = new Vector2(1060f, 34f);
                _area.anchoredPosition = new Vector2(0f, -14f);
                _area.sizeDelta = new Vector2(1340f, 240f);
                _area.GetComponent<Image>().color = new Color(0.11f, 0.14f, 0.20f, 0.55f);
                _status.rectTransform.anchoredPosition = new Vector2(0f, 200f);
                _status.rectTransform.sizeDelta = new Vector2(820f, 44f);
                ((RectTransform)_quitBtn.transform).anchoredPosition = new Vector2(560f, 134f);
                ((RectTransform)_quitBtn.transform).sizeDelta = new Vector2(170f, 40f);
            }
            else
            {
                scrim.color = new Color(0f, 0f, 0f, 0.55f);
                scrim.raycastTarget = true;
                cardImg.color = CardCol;
                _card.anchoredPosition = Vector2.zero;
                _card.sizeDelta = new Vector2(1120f, 820f);
                _accent.anchoredPosition = new Vector2(0f, 406f);
                _accent.sizeDelta = new Vector2(1120f, 8f);
                _title.gameObject.SetActive(true);
                _instr.gameObject.SetActive(true);
                _hud.rectTransform.anchoredPosition = new Vector2(0f, 228f);
                _hud.rectTransform.sizeDelta = new Vector2(1040f, 36f);
                _area.anchoredPosition = new Vector2(0f, -40f);
                _area.sizeDelta = new Vector2(1000f, 480f);
                _area.GetComponent<Image>().color = AreaCol;
                _status.rectTransform.anchoredPosition = new Vector2(-120f, -340f);
                _status.rectTransform.sizeDelta = new Vector2(760f, 48f);
                ((RectTransform)_quitBtn.transform).anchoredPosition = new Vector2(430f, -350f);
                ((RectTransform)_quitBtn.transform).sizeDelta = new Vector2(200f, 64f);
            }
        }

        private void EndShift(string headline)
        {
            if (_ended) return;
            _ended = true;
            float quality = _kind == StreetGigKind.SimitStand
                ? (_served + _mistakes > 0 ? _served / (float)(_served + _mistakes) : 0f)
                : (_totalNotes > 0 ? (_perfect + 0.6f * _goodHits) / _totalNotes : 0f);
            int earned = Mathf.RoundToInt(_rawEarned * _streak);
            _instr.text = headline;
            string streakTxt = _streak > 1.01f ? (IsEn ? $"  (hustle x{_streak:0.00})" : $"  (hustle x{_streak:0.00})") : string.Empty;
            _status.text = (IsEn ? $"Earned: {earned} ₺" : $"Kazanç: {earned} ₺") + streakTxt;
            _status.color = earned > 0 ? Good : Dim;
            _quitBtn.gameObject.SetActive(false);
            _closeAt = Time.unscaledTime + 2.2f;
            Action<int, float> cb = _onFinish;
            _onFinish = null;
            cb?.Invoke(earned, quality);
        }

        private void Close()
        {
            if (_kind == StreetGigKind.SimitStand && _stationComp != null)
            {
                _stationComp.EndSimitShift();
            }
            IsOpen = false;
            ClearSpawned();
            _root.SetActive(false);
        }

        /// <summary>Android Back / Esc: end the shift (earnings kept) and close.</summary>
        public void QuitIfOpen()
        {
            if (IsOpen) Quit();
        }

        private void Quit()
        {
            GameFeelAudio.PlayUiClick();
            if (!_ended) EndShift(IsEn ? "You closed up early." : "Erken kapattın.");
            Close();
        }

        private void ClearSpawned()
        {
            foreach (GameObject g in _spawned) if (g != null) Destroy(g);
            _spawned.Clear();
            _notes.Clear();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_closeAt > 0f)
            {
                if (Time.unscaledTime >= _closeAt) Close();
                return;
            }
            // Walking away ends the shift (earnings so far are kept).
            if (_station != null && Camera.main != null)
            {
                OurWorld.Player.PlayerModeController mode = OurWorld.Player.PlayerModeController.Instance;
                if (mode != null && (mode.ActiveWorldPosition - _station.position).sqrMagnitude > 36f)
                {
                    EndShift(IsEn ? "You walked away from the stand." : "Tezgahtan uzaklaştın.");
                    return;
                }
            }
            float dt = Time.unscaledDeltaTime;
            if (_kind == StreetGigKind.SimitStand) TickSimit(dt);
            else TickBusking(dt);
        }

        // ================================================================= SIMIT RUSH (LIVE 3D COUNTER)

        private void BeginSimit()
        {
            _status.text = string.Empty;
            _timeLeft = SimitShift;
            _served = _mistakes = _combo = 0;

            _stationComp?.BeginSimitShift(OurWorld.Player.PlayerModeController.Instance);

            // Compact live counter bar: Customer order + patience on left, Tray on right, 4 item buttons + Serve below
            _customerText = MakeText("Customer", _area, new Vector2(-340f, 92f), new Vector2(600f, 34f), 22, Amber, TextAnchor.MiddleLeft);
            _customerText.fontStyle = FontStyle.Bold;
            _orderText = MakeText("Order", _area, new Vector2(-340f, 58f), new Vector2(600f, 36f), 24, Ink, TextAnchor.MiddleLeft);
            RectTransform bg = MakeRect("PatienceBg", _area, new Vector2(-340f, 26f), new Vector2(580f, 14f), new Color(0f, 0f, 0f, 0.45f));
            _patienceFill = MakeRect("PatienceFill", bg, Vector2.zero, new Vector2(580f, 14f), Good);
            _patienceFill.pivot = new Vector2(0f, 0.5f);
            _patienceFill.anchorMin = _patienceFill.anchorMax = new Vector2(0f, 0.5f);
            _patienceFill.anchoredPosition = Vector2.zero;
            _patienceImg = _patienceFill.GetComponent<Image>();
            _spawned.Add(_customerText.gameObject); _spawned.Add(_orderText.gameObject); _spawned.Add(bg.gameObject);

            Text trayLbl = MakeText("TrayLbl", _area, new Vector2(330f, 92f), new Vector2(600f, 32f), 20, Dim, TextAnchor.MiddleLeft);
            trayLbl.text = IsEn ? "On your cart tray:" : "Tezgahtaki tepsin:";
            _trayText = MakeText("Tray", _area, new Vector2(330f, 56f), new Vector2(600f, 40f), 24, Ink, TextAnchor.MiddleLeft);
            _spawned.Add(trayLbl.gameObject); _spawned.Add(_trayText.gameObject);

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                string label = (IsEn ? ItemEn[i] : ItemTr[i]) + $"\n<size=18>{ItemPrice[i]} ₺</size>";
                Button b = MakeButton("Item" + i, _area, new Vector2(-525f + i * 212f, -56f), new Vector2(198f, 96f), ItemCol[i], label, 24, out Text t);
                if (i == 3) t.color = new Color(0.1f, 0.12f, 0.16f);
                b.onClick.AddListener(() => AddToTray(idx));
                _spawned.Add(b.gameObject);
            }
            Button clear = MakeButton("Clear", _area, new Vector2(305f, -56f), new Vector2(150f, 96f), new Color(0.30f, 0.34f, 0.42f), IsEn ? "Clear" : "Temizle", 22, out Text _);
            clear.onClick.AddListener(ClearTray);
            Button serve = MakeButton("Serve", _area, new Vector2(515f, -56f), new Vector2(246f, 96f), Good, IsEn ? "HAND OVER" : "MÜŞTERİYE VER", 25, out Text _);
            serve.onClick.AddListener(Serve);
            _spawned.Add(clear.gameObject); _spawned.Add(serve.gameObject);
            NextCustomer();
        }

        private void NextCustomer()
        {
            Array.Clear(_order, 0, 4);
            Array.Clear(_tray, 0, 4);
            _customer = Customers[UnityEngine.Random.Range(0, Customers.Length)];
            int kinds = _served < 2 ? 1 : (_served < 6 ? UnityEngine.Random.Range(1, 3) : UnityEngine.Random.Range(2, 4));
            for (int k = 0; k < kinds; k++)
            {
                int item = UnityEngine.Random.Range(0, 4);
                _order[item] += UnityEngine.Random.value < 0.35f ? 2 : 1;
            }
            _patienceMax = Mathf.Max(5.2f, 9.5f - _served * 0.20f) + kinds * 1.1f;
            _patience = _patienceMax;
            string orderDesc = Describe(_order);
            _customerText.text = _customer + (IsEn ? " walked up & ordered:" : " tezgaha geldi:");
            _orderText.text = orderDesc;
            string spoken = IsEn
                ? $"Hi! Can I get {orderDesc} please?"
                : $"Kolay gelsin usta! {orderDesc} alabilir miyim?";
            _stationComp?.SummonSimitCustomer(_customer, spoken);
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTray();
        }

        private static string Describe(int[] counts)
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < 4; i++) if (counts[i] > 0) parts.Add($"{counts[i]}× {(IsEn ? ItemEn[i] : ItemTr[i])}");
            return parts.Count == 0 ? "—" : string.Join(", ", parts);
        }

        private void AddToTray(int idx)
        {
            if (_ended || _kind != StreetGigKind.SimitStand) return;
            GameFeelAudio.PlayUiClick();
            if (_tray[idx] < 5) _tray[idx]++;
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTray();
        }

        private void ClearTray()
        {
            if (_ended) return;
            Array.Clear(_tray, 0, 4);
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTray();
        }

        private void RefreshTray()
        {
            _trayText.text = Describe(_tray);
            _hud.text = IsEn
                ? $"Time {Mathf.CeilToInt(_timeLeft)}s   ·   Served {_served}   ·   Combo x{1f + Mathf.Min(_combo, 10) * 0.08f:0.00}   ·   {Mathf.RoundToInt(_rawEarned)} ₺"
                : $"Süre {Mathf.CeilToInt(_timeLeft)} sn   ·   Servis {_served}   ·   Seri x{1f + Mathf.Min(_combo, 10) * 0.08f:0.00}   ·   {Mathf.RoundToInt(_rawEarned)} ₺";
        }

        private void Serve()
        {
            if (_ended || _kind != StreetGigKind.SimitStand) return;
            bool ok = true;
            for (int i = 0; i < 4; i++) if (_tray[i] != _order[i]) { ok = false; break; }
            if (ok)
            {
                int basePrice = 0;
                for (int i = 0; i < 4; i++) basePrice += _order[i] * ItemPrice[i];
                _combo++;
                float mult = 1f + Mathf.Min(_combo, 10) * 0.08f;
                float speed = _patience / _patienceMax;
                int tip = speed > 0.55f ? Mathf.RoundToInt(basePrice * 0.35f) : (speed > 0.3f ? Mathf.RoundToInt(basePrice * 0.12f) : 0);
                float pay = basePrice * mult + tip;
                int paidInt = Mathf.RoundToInt(pay);
                _rawEarned += pay * _payScale;
                _served++;
                GameFeelAudio.PlayCoinChime();
                string react = tip > 0
                    ? (IsEn ? "Super fast & crispy! Keep the tip!" : "Harika hızlısın usta, bahşiş helal olsun!")
                    : (IsEn ? "Thanks, smells delicious!" : "Eline sağlık usta, bereketli olsun!");
                _stationComp?.CompleteSimitHandover(true, paidInt, _customer, react);
                Flash(tip > 0
                    ? (IsEn ? $"+{paidInt} ₺  (tip {tip} ₺!)" : $"+{paidInt} ₺  ({tip} ₺ bahşiş!)")
                    : $"+{paidInt} ₺", Good);
            }
            else
            {
                _combo = 0;
                _mistakes++;
                string react = IsEn ? "Wait, that's not what I ordered!" : "Usta bu benim istediğim değil ya!";
                _stationComp?.CompleteSimitHandover(false, 0, _customer, react);
                Flash(IsEn ? $"Wrong order! {_customer} left grumbling." : $"Yanlış sipariş! {_customer} söylenerek gitti.", Bad);
            }
            NextCustomer();
        }

        private void TickSimit(float dt)
        {
            if (_ended) return;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) AddToTray(0);
                if (kb.digit2Key.wasPressedThisFrame) AddToTray(1);
                if (kb.digit3Key.wasPressedThisFrame) AddToTray(2);
                if (kb.digit4Key.wasPressedThisFrame) AddToTray(3);
                if (kb.cKey.wasPressedThisFrame) ClearTray();
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Serve();
            }
            _timeLeft -= dt;
            _patience -= dt;
            float f = Mathf.Clamp01(_patience / _patienceMax);
            _patienceFill.sizeDelta = new Vector2(580f * f, 14f);
            _patienceImg.color = Color.Lerp(Bad, Good, f);
            if (_patience <= 0f)
            {
                _combo = 0;
                _mistakes++;
                _stationComp?.CompleteSimitHandover(false, 0, _customer, IsEn ? "Too slow, gotta run!" : "Çok bekledim usta, geç kaldım!");
                Flash(IsEn ? $"{_customer} got tired of waiting." : $"{_customer} beklemekten sıkıldı.", Bad);
                NextCustomer();
            }
            if (Time.unscaledTime > _feedbackUntil) _status.text = string.Empty;
            RefreshTray();
            if (_timeLeft <= 0f)
            {
                EndShift(IsEn ? $"Rush hour over! {_served} customers served." : $"Acele saati bitti! {_served} müşteriye servis.");
            }
        }

        // ================================================================= BUSKING

        private void BeginBusking()
        {
            _title.text = IsEn ? "STREET MUSICIAN — HICAZ BAĞLAMA" : "SOKAK MÜZİSYENİ — HİCAZ BAĞLAMA";
            _instr.text = IsEn
                ? "Tap the matching string (or 1-4) when a note reaches the gold line. Clean playing grows the crowd and the tips."
                : "Nota altın çizgiye gelince aynı renkli teli çal (veya 1-4). Temiz çaldıkça kalabalık ve bahşiş büyür.";
            _status.text = string.Empty;
            _songT = 0f;
            _nextNoteAt = 1.0f;
            _noteSpeed = 430f;
            _perfect = _goodHits = _miss = _totalNotes = 0;
            _crowd = 0.15f;
            _timeLeft = SongLength;

            _track = MakeRect("Track", _area, new Vector2(0f, 90f), new Vector2(940f, 190f), new Color(0.06f, 0.08f, 0.12f, 1f));
            _spawned.Add(_track.gameObject);
            for (int l = 0; l < 4; l++)
            {
                RectTransform line = MakeRect("String" + l, _track, new Vector2(0f, 66f - l * 44f), new Vector2(940f, 3f), LaneCol[l] * 0.6f);
                line.GetComponent<Image>().raycastTarget = false;
            }
            RectTransform zone = MakeRect("Zone", _track, new Vector2(ZoneX, 0f), new Vector2(10f, 190f), Amber);
            zone.GetComponent<Image>().raycastTarget = false;

            RectTransform crowdBg = MakeRect("CrowdBg", _area, new Vector2(0f, -45f), new Vector2(600f, 22f), new Color(0f, 0f, 0f, 0.4f));
            _crowdFill = MakeRect("CrowdFill", crowdBg, Vector2.zero, new Vector2(600f, 22f), Amber);
            _crowdFill.pivot = new Vector2(0f, 0.5f);
            _crowdFill.anchorMin = _crowdFill.anchorMax = new Vector2(0f, 0.5f);
            _crowdFill.anchoredPosition = Vector2.zero;
            Text crowdLbl = MakeText("CrowdLbl", _area, new Vector2(-400f, -45f), new Vector2(180f, 30f), 22, Dim, TextAnchor.MiddleRight);
            crowdLbl.text = IsEn ? "Crowd" : "Kalabalık";
            _spawned.Add(crowdBg.gameObject); _spawned.Add(crowdLbl.gameObject);

            _laneBtnImgs = new Image[4];
            for (int l = 0; l < 4; l++)
            {
                int lane = l;
                RectTransform b = MakeRect("Lane" + l, _area, new Vector2(-345f + l * 230f, -170f), new Vector2(210f, 120f), LaneCol[l]);
                GigPressPad pad = b.gameObject.AddComponent<GigPressPad>();
                pad.OnPress = () => PressLane(lane);
                Text t = MakeText("Label", b, Vector2.zero, new Vector2(200f, 110f), 34, new Color(0.08f, 0.1f, 0.14f), TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                t.text = (l + 1).ToString();
                _laneBtnImgs[l] = b.GetComponent<Image>();
                _spawned.Add(b.gameObject);
            }
            RefreshBuskHud();
        }

        private void SpawnNote(int lane)
        {
            RectTransform rt = MakeRect("Note", _track, new Vector2(SpawnX, 66f - lane * 44f), new Vector2(54f, 34f), LaneCol[lane]);
            rt.GetComponent<Image>().raycastTarget = false;
            _notes.Add(new Note { Rt = rt, Lane = lane, X = SpawnX });
            _spawned.Add(rt.gameObject);
            _totalNotes++;
        }

        private void PressLane(int lane)
        {
            if (_ended || _kind != StreetGigKind.Busking) return;
            if (_laneBtnImgs != null) _laneBtnImgs[lane].color = Color.white;
            Note best = null;
            float bestD = float.MaxValue;
            foreach (Note n in _notes)
            {
                if (n.Judged || n.Lane != lane) continue;
                float d = Mathf.Abs(n.X - ZoneX);
                if (d < bestD) { bestD = d; best = n; }
            }
            float crowdMult = 1f + _crowd * 1.6f;
            if (best != null && bestD <= 38f)
            {
                best.Judged = true;
                _perfect++;
                _crowd = Mathf.Clamp01(_crowd + 0.06f);
                _rawEarned += 5f * crowdMult * _payScale;
                PlayTone(lane, 1f);
                Flash(IsEn ? "PERFECT!" : "MÜKEMMEL!", Good);
                Destroy(best.Rt.gameObject);
            }
            else if (best != null && bestD <= 85f)
            {
                best.Judged = true;
                _goodHits++;
                _crowd = Mathf.Clamp01(_crowd + 0.03f);
                _rawEarned += 2.5f * crowdMult * _payScale;
                PlayTone(lane, 0.7f);
                Flash(IsEn ? "Good" : "İyi", Amber);
                Destroy(best.Rt.gameObject);
            }
            else
            {
                _crowd = Mathf.Clamp01(_crowd - 0.04f);
                PlayTone(lane, 0.25f);
            }
            RefreshBuskHud();
        }

        private void TickBusking(float dt)
        {
            if (_ended) return;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) PressLane(0);
                if (kb.digit2Key.wasPressedThisFrame) PressLane(1);
                if (kb.digit3Key.wasPressedThisFrame) PressLane(2);
                if (kb.digit4Key.wasPressedThisFrame) PressLane(3);
            }
            _songT += dt;
            _timeLeft = SongLength - _songT;
            _noteSpeed = Mathf.Lerp(430f, 600f, Mathf.Clamp01(_songT / SongLength));

            if (_songT < SongLength - 2.2f && _songT >= _nextNoteAt)
            {
                int lane = UnityEngine.Random.Range(0, 4);
                SpawnNote(lane);
                if (_songT > 12f && UnityEngine.Random.value < 0.18f) SpawnNote((lane + 2) % 4);
                float gap = Mathf.Lerp(0.85f, 0.48f, Mathf.Clamp01(_songT / SongLength));
                _nextNoteAt = _songT + gap * UnityEngine.Random.Range(0.8f, 1.25f);
            }

            for (int i = _notes.Count - 1; i >= 0; i--)
            {
                Note n = _notes[i];
                if (n.Judged) { _notes.RemoveAt(i); continue; }
                n.X -= _noteSpeed * dt;
                n.Rt.anchoredPosition = new Vector2(n.X, n.Rt.anchoredPosition.y);
                if (n.X < ZoneX - 90f)
                {
                    n.Judged = true;
                    _miss++;
                    _crowd = Mathf.Clamp01(_crowd - 0.08f);
                    Flash(IsEn ? "Miss" : "Kaçtı", Bad);
                    Destroy(n.Rt.gameObject);
                    _notes.RemoveAt(i);
                }
            }

            if (_laneBtnImgs != null)
            {
                for (int l = 0; l < 4; l++) _laneBtnImgs[l].color = Color.Lerp(_laneBtnImgs[l].color, LaneCol[l], dt * 10f);
            }
            if (Time.unscaledTime > _feedbackUntil) _status.text = string.Empty;
            RefreshBuskHud();

            if (_songT >= SongLength && _notes.Count == 0)
            {
                string grade = _totalNotes > 0 && _perfect >= _totalNotes * 0.7f
                    ? (IsEn ? "Standing ovation!" : "Ayakta alkış!")
                    : (IsEn ? "Song over." : "Şarkı bitti.");
                EndShift(grade + (IsEn ? $"  Perfect {_perfect} · Good {_goodHits} · Miss {_miss}" : $"  Mükemmel {_perfect} · İyi {_goodHits} · Kaçan {_miss}"));
            }
        }

        private void RefreshBuskHud()
        {
            if (_crowdFill != null) _crowdFill.sizeDelta = new Vector2(600f * _crowd, 22f);
            int listeners = Mathf.RoundToInt(2 + _crowd * 28f);
            _hud.text = IsEn
                ? $"Time {Mathf.Max(0, Mathf.CeilToInt(_timeLeft))}s   ·   Listeners {listeners}   ·   Hat {Mathf.RoundToInt(_rawEarned)} ₺"
                : $"Süre {Mathf.Max(0, Mathf.CeilToInt(_timeLeft))} sn   ·   Dinleyen {listeners}   ·   Şapka {Mathf.RoundToInt(_rawEarned)} ₺";
        }

        // Procedural plucked-string tones on Hicaz (D, Eb, F#, G) so the busking gig needs no audio assets.
        private void BuildTones()
        {
            float[] freqs = { 293.66f, 311.13f, 369.99f, 392.00f };
            _tones = new AudioClip[4];
            const int rate = 44100;
            int len = Mathf.RoundToInt(rate * 0.6f);
            for (int t = 0; t < 4; t++)
            {
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float x = i / (float)rate;
                    float env = Mathf.Exp(-x * 6.5f) * Mathf.Clamp01(x * 400f);
                    float w = 2f * Mathf.PI * freqs[t] * x;
                    data[i] = env * (0.62f * Mathf.Sin(w) + 0.25f * Mathf.Sin(2f * w) + 0.13f * Mathf.Sin(3f * w + 0.4f)) * 0.55f;
                }
                _tones[t] = AudioClip.Create("Hicaz_" + t, len, 1, rate, false);
                _tones[t].SetData(data, 0);
            }
        }

        private void PlayTone(int lane, float vol)
        {
            if (_audio == null || _tones == null) return;
            _audio.pitch = 1f;
            _audio.PlayOneShot(_tones[lane], vol);
        }

        // ================================================================= shared UI

        private void Flash(string msg, Color col)
        {
            _status.text = msg;
            _status.color = col;
            _feedbackUntil = Time.unscaledTime + 0.9f;
        }

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            GameObject canvasGo = new GameObject("Canvas_OurWorld_StreetGig");
            canvasGo.layer = LayerMask.NameToLayer("UI");
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 206;
            CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = new GameObject("StreetGigRoot", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(canvasGo.transform, false);
            RectTransform rt = (RectTransform)_root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            _card = MakeRect("Card", _root.transform, Vector2.zero, new Vector2(1120f, 820f), CardCol);
            _accent = MakeRect("Accent", _card, new Vector2(0f, 406f), new Vector2(1120f, 8f), Amber);
            _accent.GetComponent<Image>().raycastTarget = false;

            _title = MakeText("Title", _card, new Vector2(0f, 355f), new Vector2(1040f, 56f), 32, Amber, TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            _instr = MakeText("Instr", _card, new Vector2(0f, 285f), new Vector2(1040f, 84f), 23, Ink, TextAnchor.MiddleCenter);
            _hud = MakeText("Hud", _card, new Vector2(0f, 228f), new Vector2(1040f, 36f), 24, Amber, TextAnchor.MiddleCenter);
            _area = MakeRect("Area", _card, new Vector2(0f, -40f), new Vector2(1000f, 480f), AreaCol);
            _status = MakeText("Status", _card, new Vector2(-120f, -340f), new Vector2(760f, 48f), 28, Ink, TextAnchor.MiddleCenter);
            _status.fontStyle = FontStyle.Bold;

            _quitBtn = MakeButton("Quit", _card, new Vector2(430f, -350f), new Vector2(200f, 64f), new Color(0.24f, 0.28f, 0.36f), IsEn ? "Close up" : "Kapat", 22, out Text _);
            _quitBtn.onClick.AddListener(Quit);

            _root.SetActive(false);
        }

        private RectTransform MakeRect(string name, Transform parent, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = col;
            return rt;
        }

        private Text MakeText(string name, Transform parent, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fs;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Button MakeButton(string name, Transform parent, Vector2 pos, Vector2 size, Color col, string label, int fs, out Text text)
        {
            RectTransform rt = MakeRect(name, parent, pos, size, col);
            Button b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = rt.GetComponent<Image>();
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = cb;
            text = MakeText("Label", rt, Vector2.zero, size - new Vector2(16f, 8f), fs, Ink, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            text.text = label;
            return b;
        }
    }

    /// <summary>Fires on pointer DOWN (not release) so rhythm taps land exactly when the finger touches.</summary>
    public sealed class GigPressPad : MonoBehaviour, IPointerDownHandler
    {
        public Action OnPress;
        public void OnPointerDown(PointerEventData e) => OnPress?.Invoke();
    }
}
