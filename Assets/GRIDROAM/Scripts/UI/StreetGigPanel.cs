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
    ///  - Simit Stand: morning/evening demand, weather & zone foot traffic, fresh vs stale inventory, wholesale
    ///    restock costs, price tier choice (too high drives buyers away), and Zabıta permit risk in prime plazas.
    ///  - Busking: instrument & song selection, structured rhythm patterns, skill/time/weather/location crowd growth,
    ///    realistic discrete coin/bill tips (5–50 ₺), and repeated song fatigue.
    /// Payout (with hustle streak, rating, daily streak and 80–450 ₺ cap) is reported through the callback on shift end.
    /// </summary>
    public sealed class StreetGigPanel : MonoBehaviour
    {
        public static StreetGigPanel Instance { get; private set; }
        public bool IsOpen { get; private set; }
        public StreetGigKind CurrentKind => _kind;

        // Public telemetry for HUD & automated playtest verification
        public int SimitServedCount => _served;
        public int SimitWalkawaysCount => _simitWalkaways;
        public int SimitStaleServedCount => _simitStaleServed;
        public bool SimitZabitaFinedThisShift => _zabitaFinedThisShift;
        public SimitMarketSnapshot CurrentSimitMarket => _simitMarket;
        public SimitZoneKind CurrentSimitZone => _simitZone;

        public float BuskingCrowd01 => _crowd;
        public int BuskingTipsCount => _buskTipsCount;
        public int BuskingLastTipTl => _buskLastTipTl;
        public float BuskingAppliedFatigueMult => _buskFatigueMult;
        public bool BuskingIsPerforming => _kind == StreetGigKind.Busking && IsOpen && !_ended && _buskPerforming;
        public int BuskingSelectedSongIndex => _buskSongIdx;
        public BuskingInstrument BuskingSelectedInstrument => _buskInstrument;

        private static readonly Color CardCol = new Color(0.067f, 0.183f, 0.282f, 0.97f);
        private static readonly Color AreaCol = new Color(0.094f, 0.243f, 0.364f, 1f);
        private static readonly Color Amber = new Color(0.96f, 0.68f, 0.18f, 1f);
        private static readonly Color Good = new Color(0.20f, 0.78f, 0.45f, 1f);
        private static readonly Color Bad = new Color(0.90f, 0.26f, 0.22f, 1f);
        private static readonly Color Ink = new Color(0.96f, 0.98f, 1f, 1f);
        private static readonly Color Dim = new Color(0.62f, 0.68f, 0.78f, 1f);

        private static readonly string[] ItemTr = { "Simit", "Çay", "Poğaça", "Ayran" };
        private static readonly string[] ItemEn = { "Simit", "Tea", "Pastry", "Ayran" };
        private static readonly int[] BaseItemPrice = { 16, 10, 18, 12 };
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
        private float _nextHudRefreshAt;
        private string _lastHudText = string.Empty;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        // ---- simit state
        private const float SimitShift = 48f;
        private readonly int[] _order = new int[4];
        private readonly int[] _tray = new int[4];
        private string _customer;
        private float _patience;
        private float _patienceMax;
        private int _served;
        private int _mistakes;
        private int _combo;
        private int _simitWalkaways;
        private int _simitStaleServed;
        private int _simitRestockSpent;
        private bool _zabitaFinedThisShift;
        private bool _zabitaCheckedThisShift;
        private float _zabitaTimer;
        private SimitZoneKind _simitZone = SimitZoneKind.PermittedSidewalk;
        private SimitMarketSnapshot _simitMarket;
        private Text _orderText;
        private Text _trayText;
        private Text _customerText;
        private Text _simitPriceBtnText;
        private Text _simitZoneBtnText;
        private Text _simitStockBtnText;
        private Text _simitPermitBtnText;
        private Text _simitItem0BtnText;
        private RectTransform _patienceFill;
        private Image _patienceImg;

        // ---- busking state
        private const float SongLength = 34f;
        private const float ZoneX = -360f;
        private const float SpawnX = 470f;
        private sealed class Note { public RectTransform Rt; public int Lane; public float X; public bool Judged; }
        private readonly List<Note> _notes = new List<Note>();
        private BuskingInstrument _buskInstrument = BuskingInstrument.Baglama;
        private int _buskSongIdx;
        private bool _buskPerforming;
        private float _buskFatigueMult = 1f;
        private float _buskEnvMult = 1f;
        private int _buskPatternStep;
        private int _buskCleanHitsSinceTip;
        private int _buskCleanStreak;
        private int _buskTipsCount;
        private int _buskLastTipTl;
        private float _songT;
        private float _nextNoteAt;
        private float _noteSpeed;
        private int _perfect, _goodHits, _miss, _totalNotes;
        private float _crowd;
        private RectTransform _track;
        private RectTransform _crowdFill;
        private Image[] _laneBtnImgs;
        private Text[] _instBtnTexts;
        private Text[] _songBtnTexts;
        private Button _startBuskBtn;
        private AudioSource _audio;
        private AudioClip[] _tones;
        private BuskingInstrument _builtToneInstrument = (BuskingInstrument)(-1);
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
            BuildTonesForInstrument(BuskingInstrument.Baglama);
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
            _nextHudRefreshAt = 0f;
            _lastHudText = string.Empty;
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
                // Transparent live-3D mode! Keep upper screen open so player sees Deniz behind the cart.
                scrim.color = new Color(0f, 0f, 0f, 0f);
                scrim.raycastTarget = false;
                cardImg.color = new Color(0.058f, 0.163f, 0.254f, 0.90f);
                _card.anchoredPosition = new Vector2(0f, -320f);
                _card.sizeDelta = new Vector2(1420f, 385f);
                _accent.anchoredPosition = new Vector2(0f, 189f);
                _accent.sizeDelta = new Vector2(1420f, 6f);
                _title.gameObject.SetActive(false);
                _instr.gameObject.SetActive(false);
                _hud.rectTransform.anchoredPosition = new Vector2(-110f, 162f);
                _hud.rectTransform.sizeDelta = new Vector2(1100f, 34f);
                _area.anchoredPosition = new Vector2(0f, -14f);
                _area.sizeDelta = new Vector2(1380f, 295f);
                _area.GetComponent<Image>().color = new Color(0.079f, 0.211f, 0.320f, 0.62f);
                _status.rectTransform.anchoredPosition = new Vector2(0f, 224f);
                _status.rectTransform.sizeDelta = new Vector2(920f, 44f);
                ((RectTransform)_quitBtn.transform).anchoredPosition = new Vector2(585f, 162f);
                ((RectTransform)_quitBtn.transform).sizeDelta = new Vector2(170f, 40f);
            }
            else
            {
                scrim.color = new Color(0f, 0f, 0f, 0.58f);
                scrim.raycastTarget = true;
                cardImg.color = CardCol;
                _card.anchoredPosition = Vector2.zero;
                _card.sizeDelta = new Vector2(1180f, 860f);
                _accent.anchoredPosition = new Vector2(0f, 426f);
                _accent.sizeDelta = new Vector2(1180f, 8f);
                _title.gameObject.SetActive(true);
                _instr.gameObject.SetActive(true);
                _hud.rectTransform.anchoredPosition = new Vector2(0f, 248f);
                _hud.rectTransform.sizeDelta = new Vector2(1100f, 36f);
                _area.anchoredPosition = new Vector2(0f, -40f);
                _area.sizeDelta = new Vector2(1080f, 520f);
                _area.GetComponent<Image>().color = AreaCol;
                _status.rectTransform.anchoredPosition = new Vector2(-120f, -364f);
                _status.rectTransform.sizeDelta = new Vector2(820f, 48f);
                ((RectTransform)_quitBtn.transform).anchoredPosition = new Vector2(450f, -368f);
                ((RectTransform)_quitBtn.transform).sizeDelta = new Vector2(200f, 60f);
            }
        }

        private void EndShift(string headline)
        {
            if (_ended) return;
            _ended = true;
            float quality;
            if (_kind == StreetGigKind.SimitStand)
            {
                int total = _served + _mistakes + _simitWalkaways;
                float baseQ = total > 0 ? _served / (float)total : 0f;
                if (_simitStaleServed > 0) baseQ -= _simitStaleServed * 0.08f;
                if (_zabitaFinedThisShift) baseQ -= 0.15f;
                quality = Mathf.Clamp01(baseQ);
            }
            else
            {
                quality = _totalNotes > 0 ? Mathf.Clamp01((_perfect + 0.65f * _goodHits) / _totalNotes) : 0f;
            }

            int earned = Mathf.Max(0, Mathf.RoundToInt(_rawEarned * _streak));
            _instr.text = headline;
            string streakTxt = _streak > 1.01f ? $"  (hustle x{_streak:0.00})" : string.Empty;
            _status.text = (IsEn ? $"Gross: {earned} ₺" : $"Brüt: {earned} ₺") + streakTxt;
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
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }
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
            if (_station != null)
            {
                OurWorld.Player.PlayerModeController mode = OurWorld.Player.PlayerModeController.Instance;
                if (mode != null && (mode.ActiveWorldPosition - _station.position).sqrMagnitude > 36f)
                {
                    EndShift(IsEn ? "You walked away from the stand." : "Tezgahtan uzaklaştın.");
                    return;
                }
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) dt = Time.unscaledDeltaTime;
            if (_kind == StreetGigKind.SimitStand) TickSimit(dt);
            else TickBusking(dt);
        }

        // ================================================================= SIMIT RUSH (REALISTIC MARKET + LIVE 3D)

        private static float CurrentHour => DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 9f;
        private static int CurrentDay => SaveManager.Instance != null ? SaveManager.Instance.Data.gameDayCount : 0;
        private static NeighborhoodWeatherState CurrentWeather =>
            NeighborhoodWeatherSystem.Instance != null ? NeighborhoodWeatherSystem.Instance.CurrentWeather : NeighborhoodWeatherState.Clear;

        private void RefreshSimitMarket()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            GigsSimitModel.SyncStockFreshness(d, CurrentHour, CurrentDay);
            int tier = d != null ? Mathf.Clamp(d.simitPriceTier, 0, 2) : 1;
            bool permit = d != null && d.hasSimitPermit;
            _simitMarket = GigsSimitModel.EvaluateMarket(CurrentHour, CurrentWeather, _simitZone, tier, permit);
            RefreshSimitControlButtons();
        }

        private void BeginSimit()
        {
            _status.text = string.Empty;
            _timeLeft = SimitShift;
            _served = _mistakes = _combo = _simitWalkaways = _simitStaleServed = _simitRestockSpent = 0;
            _zabitaFinedThisShift = false;
            _zabitaCheckedThisShift = false;
            _zabitaTimer = 16f;
            _simitZone = _stationComp != null ? _stationComp.ZoneKind : SimitZoneKind.PermittedSidewalk;

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            GigsSimitModel.SyncStockFreshness(d, CurrentHour, CurrentDay);
            if (d != null && d.simitStockFresh == 0 && d.simitStockStale == 0 && d.money < GigsSimitModel.SmallBatchCostTl)
            {
                GigsSimitModel.TryRestockFresh(d, 4, 0, CurrentHour, CurrentDay, out _);
            }

            _stationComp?.BeginSimitShift(OurWorld.Player.PlayerModeController.Instance);

            // Top management strip: Price Tier | Pitch Zone | Bakery Restock | Municipal Permit
            Button priceBtn = MakeButton("SimitPriceBtn", _area, new Vector2(-505f, 118f), new Vector2(290f, 44f),
                new Color(0.22f, 0.30f, 0.44f), "", 18, out _simitPriceBtnText);
            priceBtn.onClick.AddListener(CycleSimitPriceTier);
            Button zoneBtn = MakeButton("SimitZoneBtn", _area, new Vector2(-175f, 118f), new Vector2(340f, 44f),
                new Color(0.26f, 0.24f, 0.38f), "", 18, out _simitZoneBtnText);
            zoneBtn.onClick.AddListener(ToggleSimitZone);
            Button restockBtn = MakeButton("SimitRestockBtn", _area, new Vector2(180f, 118f), new Vector2(340f, 44f),
                new Color(0.62f, 0.38f, 0.14f), "", 18, out _simitStockBtnText);
            restockBtn.onClick.AddListener(() => TryRestockSimit(true, out _));
            Button permitBtn = MakeButton("SimitPermitBtn", _area, new Vector2(515f, 118f), new Vector2(300f, 44f),
                new Color(0.18f, 0.48f, 0.36f), "", 18, out _simitPermitBtnText);
            permitBtn.onClick.AddListener(() => TryBuySimitPermit(out _));
            _spawned.Add(priceBtn.gameObject); _spawned.Add(zoneBtn.gameObject);
            _spawned.Add(restockBtn.gameObject); _spawned.Add(permitBtn.gameObject);

            // Customer order + patience on left, Tray on right
            _customerText = MakeText("Customer", _area, new Vector2(-340f, 68f), new Vector2(620f, 30f), 20, Amber, TextAnchor.MiddleLeft);
            _customerText.fontStyle = FontStyle.Bold;
            _orderText = MakeText("Order", _area, new Vector2(-340f, 36f), new Vector2(620f, 34f), 23, Ink, TextAnchor.MiddleLeft);
            RectTransform bg = MakeRect("PatienceBg", _area, new Vector2(-340f, 6f), new Vector2(580f, 14f), new Color(0f, 0f, 0f, 0.45f));
            _patienceFill = MakeRect("PatienceFill", bg, Vector2.zero, new Vector2(580f, 14f), Good);
            _patienceFill.pivot = new Vector2(0f, 0.5f);
            _patienceFill.anchorMin = _patienceFill.anchorMax = new Vector2(0f, 0.5f);
            _patienceFill.anchoredPosition = Vector2.zero;
            _patienceImg = _patienceFill.GetComponent<Image>();
            _spawned.Add(_customerText.gameObject); _spawned.Add(_orderText.gameObject); _spawned.Add(bg.gameObject);

            Text trayLbl = MakeText("TrayLbl", _area, new Vector2(340f, 68f), new Vector2(620f, 30f), 19, Dim, TextAnchor.MiddleLeft);
            trayLbl.text = IsEn ? "On your cart tray:" : "Tezgahtaki tepsin:";
            _trayText = MakeText("Tray", _area, new Vector2(340f, 34f), new Vector2(620f, 38f), 23, Ink, TextAnchor.MiddleLeft);
            _spawned.Add(trayLbl.gameObject); _spawned.Add(_trayText.gameObject);

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int unitPrice = i == 0 ? _simitMarket.SimitUnitPriceTl : BaseItemPrice[i];
                string label = (IsEn ? ItemEn[i] : ItemTr[i]) + $"\n<size=17>{unitPrice} ₺</size>";
                Button b = MakeButton("Item" + i, _area, new Vector2(-540f + i * 214f, -72f), new Vector2(200f, 92f), ItemCol[i], label, 23, out Text t);
                if (i == 0) _simitItem0BtnText = t;
                if (i == 3) t.color = new Color(0.065f, 0.179f, 0.276f);
                b.onClick.AddListener(() => AddToTray(idx));
                _spawned.Add(b.gameObject);
            }
            Button clear = MakeButton("Clear", _area, new Vector2(315f, -72f), new Vector2(150f, 92f), new Color(0.30f, 0.34f, 0.42f), IsEn ? "Clear" : "Temizle", 21, out Text _);
            clear.onClick.AddListener(ClearTray);
            Button serve = MakeButton("Serve", _area, new Vector2(530f, -72f), new Vector2(250f, 92f), Good, IsEn ? "HAND OVER" : "MÜŞTERİYE VER", 24, out Text _);
            serve.onClick.AddListener(Serve);
            _spawned.Add(clear.gameObject); _spawned.Add(serve.gameObject);

            RefreshSimitMarket();
            NextCustomer();
            if (d != null && d.simitStockFresh == 0 && d.simitStockStale == 0)
            {
                Flash(IsEn
                    ? "Cart is empty! Click Restock (+12 fresh simits) before serving."
                    : "Vitrin boş! Servis öncesi Fırından +12 taze simit al.", Amber);
            }
            ForceRefreshSimitHud();
        }

        private void RefreshSimitControlButtons()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int tier = d != null ? Mathf.Clamp(d.simitPriceTier, 0, 2) : 1;
            int fresh = d != null ? d.simitStockFresh : 0;
            int stale = d != null ? d.simitStockStale : 0;
            bool permit = d != null && d.hasSimitPermit;

            if (_simitPriceBtnText != null)
                _simitPriceBtnText.text = (IsEn ? "Price: " : "Fiyat: ") + GigsSimitModel.PriceTierName(tier);
            if (_simitItem0BtnText != null)
                _simitItem0BtnText.text = (IsEn ? ItemEn[0] : ItemTr[0]) + $"\n<size=17>{_simitMarket.SimitUnitPriceTl} ₺</size>";
            if (_simitZoneBtnText != null)
                _simitZoneBtnText.text = _simitZone == SimitZoneKind.ForbiddenPrimePlaza
                    ? (IsEn ? "Zone: Prime Plaza (+35%)" : "Yer: İşlek Meydan (+%35)")
                    : (IsEn ? "Zone: Sidewalk (Safe)" : "Yer: İzinli Kaldırım");
            if (_simitStockBtnText != null)
                _simitStockBtnText.text = IsEn
                    ? $"Fresh {fresh} · Stale {stale} · +12 ({GigsSimitModel.RestockBatchCostTl}₺)"
                    : $"Taze {fresh} · Bayat {stale} · +12 ({GigsSimitModel.RestockBatchCostTl}₺)";
            if (_simitPermitBtnText != null)
                _simitPermitBtnText.text = permit
                    ? (IsEn ? "Permit ✓ (No Zabıta)" : "Ruhsat ✓ (Zabıta Güvenli)")
                    : (IsEn ? $"Buy Permit ({GigsProgression.SimitPermitCostTl}₺)" : $"Ruhsat Al ({GigsProgression.SimitPermitCostTl}₺)");
        }

        public void SetSimitPriceTier(int tier)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null) d.simitPriceTier = Mathf.Clamp(tier, 0, 2);
            RefreshSimitMarket();
            Flash(IsEn
                ? $"Simit price set to {GigsSimitModel.PriceTierName(tier)}."
                : $"Simit fiyatı {GigsSimitModel.PriceTierName(tier)} yapıldı.", Amber);
            ForceRefreshSimitHud();
        }

        private void CycleSimitPriceTier()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int next = ((d != null ? d.simitPriceTier : 1) + 1) % 3;
            SetSimitPriceTier(next);
        }

        public void SetSimitZone(SimitZoneKind zone)
        {
            _simitZone = zone;
            RefreshSimitMarket();
            if (_simitMarket.ZabitaRiskActive)
                Flash(IsEn ? "Prime Plaza: +35% demand, Zabıta fine risk without permit!" : "İşlek Meydan: +%35 talep, ruhsatsız zabıta riski var!", Amber);
            else
                Flash(IsEn ? "Zone updated." : "Tezgah konumu güncellendi.", Good);
            ForceRefreshSimitHud();
        }

        private void ToggleSimitZone()
        {
            SetSimitZone(_simitZone == SimitZoneKind.PermittedSidewalk
                ? SimitZoneKind.ForbiddenPrimePlaza
                : SimitZoneKind.PermittedSidewalk);
        }

        public bool TryRestockSimit(bool largeBatch, out string feedback)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int count = largeBatch ? GigsSimitModel.RestockBatchCount : GigsSimitModel.SmallBatchCount;
            int cost = largeBatch ? GigsSimitModel.RestockBatchCostTl : GigsSimitModel.SmallBatchCostTl;
            bool ok = GigsSimitModel.TryRestockFresh(d, count, cost, CurrentHour, CurrentDay, out feedback);
            if (ok)
            {
                _simitRestockSpent += cost;
                GameFeelAudio.PlayUiClick();
            }
            RefreshSimitMarket();
            Flash(feedback, ok ? Good : Bad);
            ForceRefreshSimitHud();
            return ok;
        }

        public bool TryBuySimitPermit(out string feedback)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool ok = GigsSimitModel.TryBuyPermit(d, out feedback);
            if (ok) GameFeelAudio.PlayCoinChime();
            RefreshSimitMarket();
            Flash(feedback, ok ? Good : Bad);
            ForceRefreshSimitHud();
            return ok;
        }

        public void GetCurrentSimitOrderCopy(int[] dest)
        {
            if (dest == null || dest.Length < 4) return;
            for (int i = 0; i < 4; i++) dest[i] = _order[i];
        }

        public void AddSimitTrayItem(int itemIdx) => AddToTray(itemIdx);
        public void ServeSimitOrder() => Serve();

        public bool TriggerZabitaCheckNow()
        {
            if (_ended || _kind != StreetGigKind.SimitStand) return false;
            return RunZabitaInspection();
        }

        private bool RunZabitaInspection()
        {
            _zabitaCheckedThisShift = true;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            bool hasPermit = d != null && d.hasSimitPermit;
            if (_simitZone != SimitZoneKind.ForbiddenPrimePlaza) return false;

            if (hasPermit)
            {
                Flash(IsEn ? "Zabıta checked your permit — all clear!" : "Zabıta ruhsatını kontrol etti — sorun yok!", Good);
                return false;
            }

            _zabitaFinedThisShift = true;
            if (d != null)
            {
                d.simitZabitaFinesCount++;
                int conf = 2;
                int takeStale = Mathf.Min(d.simitStockStale, conf);
                d.simitStockStale -= takeStale;
                int rem = conf - takeStale;
                if (rem > 0) d.simitStockFresh = Mathf.Max(0, d.simitStockFresh - rem);
            }
            if (SaveManager.Instance != null && !SaveManager.Instance.TrySpend(GigsSimitModel.ZabitaFineTl))
            {
                _rawEarned = Mathf.Max(0f, _rawEarned - GigsSimitModel.ZabitaFineTl);
            }
            RefreshSimitMarket();
            Flash(IsEn
                ? $"Zabıta raid! Unpermitted prime zone: -{GigsSimitModel.ZabitaFineTl} ₺ fine & 2 simits confiscated!"
                : $"Zabıta baskını! Ruhsatsız satış: -{GigsSimitModel.ZabitaFineTl} ₺ ceza ve 2 simit müsadere!", Bad);
            return true;
        }

        private void NextCustomer()
        {
            Array.Clear(_order, 0, 4);
            Array.Clear(_tray, 0, 4);
            RefreshSimitMarket();

            _customer = Customers[UnityEngine.Random.Range(0, Customers.Length)];

            // High price can make a browsing customer balk and leave immediately (fewer buyers)
            if (UnityEngine.Random.value > _simitMarket.PriceConversion)
            {
                _simitWalkaways++;
                _patienceMax = 1.4f;
                _patience = 1.4f;
                string balkTr = "24 ₺ simit mi olur, kalsın!";
                string balkEn = "24 ₺ for a simit? Too pricey, no thanks!";
                _customerText.text = _customer + (IsEn ? " saw the price and walked away!" : " fiyatı görünce vazgeçti!");
                _orderText.text = IsEn ? "(Lower price to attract more buyers)" : "(Daha fazla müşteri için fiyatı düşür)";
                _stationComp?.SummonSimitCustomer(_customer, IsEn ? balkEn : balkTr);
                Flash(IsEn ? $"{_customer} walked away — price too high!" : $"{_customer} pahalı bulup gitti!", Bad);
                RefreshTrayText();
                return;
            }

            int kinds = _served < 2 ? 1 : (_served < 5 ? UnityEngine.Random.Range(1, 3) : UnityEngine.Random.Range(2, 4));
            // Always include at least 1 simit on morning rush or 70% of orders
            bool forceSimit = (_simitMarket.TimeDemandMult >= 1.2f) || UnityEngine.Random.value < 0.72f;
            if (forceSimit) _order[0] = UnityEngine.Random.value < 0.4f ? 2 : 1;
            for (int k = forceSimit ? 1 : 0; k < kinds; k++)
            {
                int item = UnityEngine.Random.Range(0, 4);
                // Cool weather increases tea orders
                if (CurrentWeather == NeighborhoodWeatherState.BreezyOvercast && UnityEngine.Random.value < 0.4f) item = 1;
                _order[item] += UnityEngine.Random.value < 0.35f ? 2 : 1;
            }
            if (_order[0] + _order[1] + _order[2] + _order[3] == 0) _order[0] = 1;

            float demandPace = Mathf.Clamp(_simitMarket.CombinedDemand, 0.6f, 1.8f);
            _patienceMax = Mathf.Max(5.5f, (9.8f - _served * 0.16f) / Mathf.Sqrt(demandPace)) + kinds * 1.1f;
            _patience = _patienceMax;
            string orderDesc = Describe(_order);
            _customerText.text = _customer + (IsEn ? " walked up & ordered:" : " tezgaha geldi:");
            _orderText.text = orderDesc;
            string spoken = IsEn
                ? $"Hi! Can I get {orderDesc} please?"
                : $"Kolay gelsin usta! {orderDesc} alabilir miyim?";
            _stationComp?.SummonSimitCustomer(_customer, spoken);
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTrayText();
        }

        private static string Describe(int[] counts)
        {
            List<string> parts = new List<string>(4);
            for (int i = 0; i < 4; i++) if (counts[i] > 0) parts.Add($"{counts[i]}× {(IsEn ? ItemEn[i] : ItemTr[i])}");
            return parts.Count == 0 ? "—" : string.Join(", ", parts);
        }

        private void AddToTray(int idx)
        {
            if (_ended || _kind != StreetGigKind.SimitStand || idx < 0 || idx >= 4) return;
            GameFeelAudio.PlayUiClick();
            if (_tray[idx] < 5) _tray[idx]++;
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTrayText();
        }

        private void ClearTray()
        {
            if (_ended) return;
            Array.Clear(_tray, 0, 4);
            _stationComp?.UpdateSimitTray3D(_tray);
            RefreshTrayText();
        }

        private void RefreshTrayText()
        {
            if (_trayText != null) _trayText.text = Describe(_tray);
        }

        private void ForceRefreshSimitHud()
        {
            _nextHudRefreshAt = 0f;
            UpdateSimitHudIfDue();
        }

        private void UpdateSimitHudIfDue()
        {
            if (Time.unscaledTime < _nextHudRefreshAt) return;
            _nextHudRefreshAt = Time.unscaledTime + 0.25f;

            string period = IsEn ? _simitMarket.PeriodLabelEn : _simitMarket.PeriodLabelTr;
            string weather = IsEn ? _simitMarket.WeatherLabelEn : _simitMarket.WeatherLabelTr;
            string text = IsEn
                ? $"{Mathf.CeilToInt(_timeLeft)}s · {period} · {weather} (x{_simitMarket.CombinedDemand:0.00}) · Served {_served} · {Mathf.RoundToInt(_rawEarned)} ₺"
                : $"{Mathf.CeilToInt(_timeLeft)} sn · {period} · {weather} (x{_simitMarket.CombinedDemand:0.00}) · Servis {_served} · {Mathf.RoundToInt(_rawEarned)} ₺";
            if (text != _lastHudText)
            {
                _lastHudText = text;
                _hud.text = text;
            }
        }

        private void Serve()
        {
            if (_ended || _kind != StreetGigKind.SimitStand) return;
            int orderTotalItems = _order[0] + _order[1] + _order[2] + _order[3];
            if (orderTotalItems == 0)
            {
                NextCustomer();
                return;
            }

            bool ok = true;
            for (int i = 0; i < 4; i++) if (_tray[i] != _order[i]) { ok = false; break; }
            if (!ok)
            {
                _combo = 0;
                _mistakes++;
                string react = IsEn ? "Wait, that's not what I ordered!" : "Usta bu benim istediğim değil ya!";
                _stationComp?.CompleteSimitHandover(false, 0, _customer, react);
                Flash(IsEn ? $"Wrong order! {_customer} left grumbling." : $"Yanlış sipariş! {_customer} söylenerek gitti.", Bad);
                NextCustomer();
                return;
            }

            // Check & consume simit inventory
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            int simitsNeeded = _order[0];
            int freshUsed = simitsNeeded, staleUsed = 0;
            if (simitsNeeded > 0 && d != null)
            {
                if (!GigsSimitModel.ConsumeSimits(d, simitsNeeded, out freshUsed, out staleUsed))
                {
                    Flash(IsEn ? "Out of simits! Click Restock to buy fresh simits." : "Tezgahta simit bitti! Fırından taze simit al.", Bad);
                    return;
                }
            }

            int basePrice = _order[0] * _simitMarket.SimitUnitPriceTl
                          + _order[1] * BaseItemPrice[1]
                          + _order[2] * BaseItemPrice[2]
                          + _order[3] * BaseItemPrice[3];

            bool servedStale = staleUsed > 0;
            if (servedStale)
            {
                _simitStaleServed += staleUsed;
                _combo = 0;
                int reducedPay = Mathf.Max(4, Mathf.RoundToInt(basePrice * 0.50f));
                _rawEarned += reducedPay * _payScale;
                _served++;
                string reactStale = IsEn ? "Hmm, this simit tastes stale… half price." : "Usta bu simit bayatlamış… yarım öderim.";
                _stationComp?.CompleteSimitHandover(false, reducedPay, _customer, reactStale);
                Flash(IsEn ? $"+{reducedPay} ₺ (stale simit penalty!)" : $"+{reducedPay} ₺ (bayat simit kesintisi!)", Amber);
            }
            else
            {
                _combo++;
                float mult = 1f + Mathf.Min(_combo, 8) * 0.06f;
                float demandBoost = Mathf.Clamp(_simitMarket.CombinedDemand, 0.75f, 1.45f);
                float speed = _patience / Mathf.Max(0.1f, _patienceMax);
                int tip = speed > 0.55f ? Mathf.RoundToInt(basePrice * 0.25f) : (speed > 0.30f ? Mathf.RoundToInt(basePrice * 0.10f) : 0);
                float pay = basePrice * mult * Mathf.Lerp(1f, demandBoost, 0.35f) + tip;
                int paidInt = Mathf.RoundToInt(pay);
                _rawEarned += pay * _payScale;
                _served++;
                GameFeelAudio.PlayCoinChime();
                string react = tip > 0
                    ? (IsEn ? "Hot, crispy & super fast! Keep the tip!" : "Sıcacık çıtır simit! Bahşiş helal olsun!")
                    : (IsEn ? "Fresh & delicious, thanks!" : "Taptaze, eline sağlık usta!");
                _stationComp?.CompleteSimitHandover(true, paidInt, _customer, react);
                Flash(tip > 0
                    ? (IsEn ? $"+{paidInt} ₺  (tip {tip} ₺!)" : $"+{paidInt} ₺  ({tip} ₺ bahşiş!)")
                    : $"+{paidInt} ₺", Good);
            }

            RefreshSimitControlButtons();
            NextCustomer();
            ForceRefreshSimitHud();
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

            // Zabıta inspection risk when operating in forbidden prime plaza
            if (_simitZone == SimitZoneKind.ForbiddenPrimePlaza && !_zabitaCheckedThisShift)
            {
                _zabitaTimer -= dt;
                if (_zabitaTimer <= 0f) RunZabitaInspection();
            }

            float f = Mathf.Clamp01(_patience / Mathf.Max(0.1f, _patienceMax));
            _patienceFill.sizeDelta = new Vector2(580f * f, 14f);
            _patienceImg.color = Color.Lerp(Bad, Good, f);
            if (_patience <= 0f)
            {
                bool wasWalkaway = (_order[0] + _order[1] + _order[2] + _order[3]) == 0;
                if (!wasWalkaway)
                {
                    _combo = 0;
                    _mistakes++;
                    _stationComp?.CompleteSimitHandover(false, 0, _customer, IsEn ? "Too slow, gotta run!" : "Çok bekledim usta, geç kaldım!");
                    Flash(IsEn ? $"{_customer} got tired of waiting." : $"{_customer} beklemekten sıkıldı.", Bad);
                }
                NextCustomer();
            }
            if (Time.unscaledTime > _feedbackUntil) _status.text = string.Empty;
            UpdateSimitHudIfDue();
            if (_timeLeft <= 0f)
            {
                EndShift(IsEn
                    ? $"Shift over! Served {_served} · Walkaways {_simitWalkaways} · Stale {_simitStaleServed}."
                    : $"Vardiya bitti! Servis {_served} · Giden {_simitWalkaways} · Bayat {_simitStaleServed}.");
            }
        }

        // ================================================================= BUSKING (INSTRUMENTS, SONGS, CROWD, COIN TIPS, FATIGUE)

        private void BeginBusking()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _buskInstrument = d != null
                ? (BuskingInstrument)Mathf.Clamp(d.buskingSelectedInstrument, 0, GigsBuskingModel.Instruments.Length - 1)
                : BuskingInstrument.Baglama;
            if (!GigsBuskingModel.IsInstrumentUnlocked(d, _buskInstrument)) _buskInstrument = BuskingInstrument.Baglama;
            _buskSongIdx = d != null && d.buskingLastSongIndex >= 0
                ? (d.buskingLastSongIndex + 1) % GigsBuskingModel.Songs.Length
                : 0;
            _buskPerforming = false;
            _buskFatigueMult = GigsBuskingModel.PreviewSongFatigueMultiplier(d, _buskSongIdx);
            _buskEnvMult = GigsBuskingModel.EvaluateCrowdEnvironmentMultiplier(CurrentHour, CurrentWeather, _stationComp != null && _stationComp.IsPrimeBuskSpot);
            _buskPatternStep = 0;
            _buskCleanHitsSinceTip = 0;
            _buskCleanStreak = 0;
            _buskTipsCount = 0;
            _buskLastTipTl = 0;

            BuildTonesForInstrument(_buskInstrument);

            _title.text = IsEn ? "STREET MUSICIAN — LIVE SET" : "SOKAK MÜZİSYENİ — CANLI PERFORMANS";
            _instr.text = IsEn
                ? "Pick instrument & song, then press Start (or keys 1-4). Variety avoids fatigue; clean notes earn 5–50 ₺ coin tips."
                : "Enstrüman ve şarkı seç, Başla'ya bas (veya 1-4). Farklı şarkı seç, yorgunluk olmasın; temiz notalar 5–50 ₺ bahşiş getirir.";
            _status.text = string.Empty;
            _songT = 0f;
            _nextNoteAt = 0.8f;
            _perfect = _goodHits = _miss = _totalNotes = 0;
            _crowd = Mathf.Clamp01(0.14f * _buskEnvMult);
            _timeLeft = SongLength;

            // Row 1: Instrument selection buttons
            _instBtnTexts = new Text[GigsBuskingModel.Instruments.Length];
            for (int i = 0; i < GigsBuskingModel.Instruments.Length; i++)
            {
                int idx = i;
                Button b = MakeButton("Inst" + i, _area, new Vector2(-390f + i * 260f, 224f), new Vector2(246f, 44f),
                    new Color(0.122f, 0.306f, 0.451f), "", 17, out _instBtnTexts[i]);
                b.onClick.AddListener(() => SelectBuskingInstrument((BuskingInstrument)idx, out _));
                _spawned.Add(b.gameObject);
            }

            // Row 2: Song selection buttons + Start button
            _songBtnTexts = new Text[GigsBuskingModel.Songs.Length];
            for (int i = 0; i < GigsBuskingModel.Songs.Length; i++)
            {
                int idx = i;
                Button b = MakeButton("Song" + i, _area, new Vector2(-390f + i * 260f, 172f), new Vector2(246f, 44f),
                    new Color(0.24f, 0.20f, 0.34f), "", 16, out _songBtnTexts[i]);
                b.onClick.AddListener(() => SelectBuskingSong(idx));
                _spawned.Add(b.gameObject);
            }

            _track = MakeRect("Track", _area, new Vector2(0f, 42f), new Vector2(960f, 180f), new Color(0.06f, 0.08f, 0.12f, 1f));
            _spawned.Add(_track.gameObject);
            for (int l = 0; l < 4; l++)
            {
                RectTransform line = MakeRect("String" + l, _track, new Vector2(0f, 60f - l * 40f), new Vector2(960f, 3f), LaneCol[l] * 0.6f);
                line.GetComponent<Image>().raycastTarget = false;
            }
            RectTransform zone = MakeRect("Zone", _track, new Vector2(ZoneX, 0f), new Vector2(10f, 180f), Amber);
            zone.GetComponent<Image>().raycastTarget = false;

            _startBuskBtn = MakeButton("StartBusk", _track, Vector2.zero, new Vector2(360f, 70f), Good,
                IsEn ? "▶ START PLAYING" : "▶ ÇALMAYA BAŞLA", 26, out Text _);
            _startBuskBtn.onClick.AddListener(StartBuskingPerformance);

            RectTransform crowdBg = MakeRect("CrowdBg", _area, new Vector2(40f, -72f), new Vector2(620f, 22f), new Color(0f, 0f, 0f, 0.4f));
            _crowdFill = MakeRect("CrowdFill", crowdBg, Vector2.zero, new Vector2(620f, 22f), Amber);
            _crowdFill.pivot = new Vector2(0f, 0.5f);
            _crowdFill.anchorMin = _crowdFill.anchorMax = new Vector2(0f, 0.5f);
            _crowdFill.anchoredPosition = Vector2.zero;
            Text crowdLbl = MakeText("CrowdLbl", _area, new Vector2(-380f, -72f), new Vector2(180f, 30f), 21, Dim, TextAnchor.MiddleRight);
            crowdLbl.text = IsEn ? "Crowd" : "Kalabalık";
            _spawned.Add(crowdBg.gameObject); _spawned.Add(crowdLbl.gameObject);

            _laneBtnImgs = new Image[4];
            for (int l = 0; l < 4; l++)
            {
                int lane = l;
                RectTransform b = MakeRect("Lane" + l, _area, new Vector2(-345f + l * 230f, -182f), new Vector2(210f, 112f), LaneCol[l]);
                GigPressPad pad = b.gameObject.AddComponent<GigPressPad>();
                pad.OnPress = () => PressLane(lane);
                Text t = MakeText("Label", b, Vector2.zero, new Vector2(200f, 102f), 34, new Color(0.058f, 0.163f, 0.254f), TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                t.text = (l + 1).ToString();
                _laneBtnImgs[l] = b.GetComponent<Image>();
                _spawned.Add(b.gameObject);
            }

            RefreshBuskSelectionLabels();
            ForceRefreshBuskHud();
        }

        public bool SelectBuskingInstrument(BuskingInstrument inst, out string feedback)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (!GigsBuskingModel.IsInstrumentUnlocked(d, inst))
            {
                if (!GigsBuskingModel.TryUnlockInstrument(d, inst, out feedback))
                {
                    Flash(feedback, Bad);
                    return false;
                }
                GameFeelAudio.PlayCoinChime();
            }
            else
            {
                BuskingInstrumentDef def = GigsBuskingModel.Instruments[(int)inst];
                feedback = IsEn ? $"Selected {def.NameEn}." : $"{def.NameTr} seçildi.";
            }
            _buskInstrument = inst;
            if (d != null) d.buskingSelectedInstrument = (int)inst;
            BuildTonesForInstrument(inst);
            RefreshBuskSelectionLabels();
            Flash(feedback, Good);
            ForceRefreshBuskHud();
            return true;
        }

        public void SelectBuskingSong(int songIndex)
        {
            if (_buskPerforming) return;
            _buskSongIdx = Mathf.Clamp(songIndex, 0, GigsBuskingModel.Songs.Length - 1);
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _buskFatigueMult = GigsBuskingModel.PreviewSongFatigueMultiplier(d, _buskSongIdx);
            RefreshBuskSelectionLabels();
            if (_buskFatigueMult < 0.99f)
                Flash(IsEn ? $"Repeated song fatigue: x{_buskFatigueMult:0.00} tips!" : $"Aynı şarkı yorgunluğu: bahşiş x{_buskFatigueMult:0.00}!", Amber);
            else
                Flash(IsEn ? "Fresh song — full crowd interest!" : "Taze şarkı — tam kalabalık ilgisi!", Good);
            ForceRefreshBuskHud();
        }

        public void StartBuskingPerformance()
        {
            if (_ended || _kind != StreetGigKind.Busking || _buskPerforming) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _buskFatigueMult = GigsBuskingModel.CommitSongPlayed(d, _buskSongIdx);
            BuskingSongDef song = GigsBuskingModel.Songs[_buskSongIdx];
            _noteSpeed = song.NoteSpeed;
            _buskPerforming = true;
            _songT = 0f;
            _nextNoteAt = 0.6f;
            _buskPatternStep = 0;
            if (_startBuskBtn != null) _startBuskBtn.gameObject.SetActive(false);
            RefreshBuskSelectionLabels();
            ForceRefreshBuskHud();
        }

        public void PressBuskingLane(int lane) => PressLane(lane);

        /// <summary>Returns the lane index of a note currently inside the hit zone (or -1 if none).</summary>
        public int GetNextHittableBuskingLane()
        {
            for (int i = 0; i < _notes.Count; i++)
            {
                Note n = _notes[i];
                if (!n.Judged && Mathf.Abs(n.X - ZoneX) <= 36f) return n.Lane;
            }
            return -1;
        }

        private void RefreshBuskSelectionLabels()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (_instBtnTexts != null)
            {
                for (int i = 0; i < _instBtnTexts.Length; i++)
                {
                    if (_instBtnTexts[i] == null) continue;
                    BuskingInstrumentDef def = GigsBuskingModel.Instruments[i];
                    bool unlocked = GigsBuskingModel.IsInstrumentUnlocked(d, def.Kind);
                    bool selected = _buskInstrument == def.Kind;
                    string nm = IsEn ? def.NameEn : def.NameTr;
                    _instBtnTexts[i].text = selected ? $"★ {nm}" : (unlocked ? nm : $"{nm} ({def.UnlockCostTl}₺)");
                    _instBtnTexts[i].color = selected ? Amber : (unlocked ? Ink : Dim);
                }
            }
            if (_songBtnTexts != null)
            {
                for (int i = 0; i < _songBtnTexts.Length; i++)
                {
                    if (_songBtnTexts[i] == null) continue;
                    BuskingSongDef s = GigsBuskingModel.Songs[i];
                    float fat = GigsBuskingModel.PreviewSongFatigueMultiplier(d, i);
                    bool selected = _buskSongIdx == i;
                    string nm = IsEn ? s.NameEn : s.NameTr;
                    string fatTag = fat < 0.99f ? $" (x{fat:0.00})" : string.Empty;
                    _songBtnTexts[i].text = (selected ? "♪ " : "") + nm + fatTag;
                    _songBtnTexts[i].color = selected ? Amber : (fat < 0.99f ? new Color(1f, 0.65f, 0.45f) : Ink);
                }
            }
        }

        private void SpawnNote(int lane)
        {
            RectTransform rt = MakeRect("Note", _track, new Vector2(SpawnX, 60f - lane * 40f), new Vector2(54f, 32f), LaneCol[lane]);
            rt.GetComponent<Image>().raycastTarget = false;
            _notes.Add(new Note { Rt = rt, Lane = lane, X = SpawnX });
            _spawned.Add(rt.gameObject);
            _totalNotes++;
        }

        private void PressLane(int lane)
        {
            if (_ended || _kind != StreetGigKind.Busking || lane < 0 || lane >= 4) return;
            if (!_buskPerforming) StartBuskingPerformance();
            if (_laneBtnImgs != null) _laneBtnImgs[lane].color = Color.white;
            Note best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < _notes.Count; i++)
            {
                Note n = _notes[i];
                if (n.Judged || n.Lane != lane) continue;
                float d = Mathf.Abs(n.X - ZoneX);
                if (d < bestD) { bestD = d; best = n; }
            }

            BuskingInstrumentDef instDef = GigsBuskingModel.Instruments[(int)_buskInstrument];
            BuskingSongDef songDef = GigsBuskingModel.Songs[_buskSongIdx];
            bool isNight = CurrentHour >= 18.5f || CurrentHour < 6.5f;
            float skillLevelBonus = 1f + (CareerSystem.Level(CareerSystem.Busking) - 1) * 0.04f;
            float nightMult = isNight ? (instDef.NightBonusMult * (songDef.NightSpecialty ? 1.22f : 1f)) : 1f;
            float crowdStepScale = instDef.CrowdGainMult * _buskEnvMult * skillLevelBonus * _buskFatigueMult;

            if (best != null && bestD <= 42f)
            {
                best.Judged = true;
                _perfect++;
                _buskCleanStreak++;
                _buskCleanHitsSinceTip++;
                _crowd = Mathf.Clamp01(_crowd + 0.055f * crowdStepScale);
                PlayTone(lane, 1f);
                Destroy(best.Rt.gameObject);
                TryDropCoinTip(songDef.TipMultiplier * nightMult, instDef.TipMult, isPerfect: true);
            }
            else if (best != null && bestD <= 90f)
            {
                best.Judged = true;
                _goodHits++;
                _buskCleanStreak++;
                _buskCleanHitsSinceTip++;
                _crowd = Mathf.Clamp01(_crowd + 0.028f * crowdStepScale);
                PlayTone(lane, 0.72f);
                Destroy(best.Rt.gameObject);
                TryDropCoinTip(songDef.TipMultiplier * nightMult, instDef.TipMult, isPerfect: false);
            }
            else
            {
                _buskCleanStreak = 0;
                _crowd = Mathf.Clamp01(_crowd - 0.045f);
                PlayTone(lane, 0.25f);
            }
            ForceRefreshBuskHud();
        }

        private void TryDropCoinTip(float songTipMult, float instTipMult, bool isPerfect)
        {
            if (_buskCleanHitsSinceTip >= 3)
            {
                _buskCleanHitsSinceTip = 0;
                int tip = GigsBuskingModel.RollCoinTipTl(_crowd, _buskCleanStreak, songTipMult, instTipMult, _buskFatigueMult);
                _rawEarned += tip * _payScale;
                _buskTipsCount++;
                _buskLastTipTl = tip;
                GameFeelAudio.PlayCoinChime();
                Flash(IsEn ? $"🪙 +{tip} ₺ coin tip! (streak {_buskCleanStreak})" : $"🪙 +{tip} ₺ bahşiş! (seri {_buskCleanStreak})", Good);
            }
            else
            {
                Flash(isPerfect ? (IsEn ? "PERFECT!" : "MÜKEMMEL!") : (IsEn ? "Good" : "İyi"), isPerfect ? Good : Amber);
            }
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

            if (!_buskPerforming)
            {
                if (Time.unscaledTime > _feedbackUntil) _status.text = string.Empty;
                UpdateBuskHudIfDue();
                return;
            }

            BuskingSongDef song = GigsBuskingModel.Songs[_buskSongIdx];
            _songT += dt;
            _timeLeft = SongLength - _songT;
            _noteSpeed = Mathf.Lerp(song.NoteSpeed, song.NoteSpeed * 1.24f, Mathf.Clamp01(_songT / SongLength));

            if (_songT < SongLength - 2.0f && _songT >= _nextNoteAt)
            {
                int lane = song.Pattern[_buskPatternStep % song.Pattern.Length];
                _buskPatternStep++;
                SpawnNote(lane);
                float beatSec = 60f / Mathf.Max(70f, song.Bpm);
                _nextNoteAt = _songT + beatSec * Mathf.Lerp(1.05f, 0.82f, Mathf.Clamp01(_songT / SongLength));
            }

            for (int i = _notes.Count - 1; i >= 0; i--)
            {
                Note n = _notes[i];
                if (n.Judged) { _notes.RemoveAt(i); continue; }
                n.X -= _noteSpeed * dt;
                n.Rt.anchoredPosition = new Vector2(n.X, n.Rt.anchoredPosition.y);
                if (n.X < ZoneX - 92f)
                {
                    n.Judged = true;
                    _miss++;
                    _buskCleanStreak = 0;
                    _crowd = Mathf.Clamp01(_crowd - 0.075f);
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
            UpdateBuskHudIfDue();

            if (_songT >= SongLength && _notes.Count == 0)
            {
                string grade = _totalNotes > 0 && _perfect >= _totalNotes * 0.65f
                    ? (IsEn ? "Standing ovation!" : "Ayakta alkış!")
                    : (IsEn ? "Song finished." : "Şarkı bitti.");
                EndShift(grade + (IsEn
                    ? $"  Perfect {_perfect} · Good {_goodHits} · Miss {_miss} · Tips {_buskTipsCount}"
                    : $"  Mükemmel {_perfect} · İyi {_goodHits} · Kaçan {_miss} · Bahşiş {_buskTipsCount}"));
            }
        }

        private void ForceRefreshBuskHud()
        {
            _nextHudRefreshAt = 0f;
            UpdateBuskHudIfDue();
        }

        private void UpdateBuskHudIfDue()
        {
            if (Time.unscaledTime < _nextHudRefreshAt) return;
            _nextHudRefreshAt = Time.unscaledTime + 0.25f;

            if (_crowdFill != null) _crowdFill.sizeDelta = new Vector2(620f * _crowd, 22f);
            int listeners = Mathf.RoundToInt(2 + _crowd * 32f);
            string fat = _buskFatigueMult < 0.99f
                ? (IsEn ? $" · Fatigue x{_buskFatigueMult:0.00}" : $" · Yorgunluk x{_buskFatigueMult:0.00}")
                : string.Empty;
            string text = IsEn
                ? $"Time {Mathf.Max(0, Mathf.CeilToInt(_timeLeft))}s · Crowd {listeners} (env x{_buskEnvMult:0.00}) · Hat {Mathf.RoundToInt(_rawEarned)} ₺{fat}"
                : $"Süre {Mathf.Max(0, Mathf.CeilToInt(_timeLeft))} sn · Dinleyen {listeners} (ortam x{_buskEnvMult:0.00}) · Şapka {Mathf.RoundToInt(_rawEarned)} ₺{fat}";
            if (text != _lastHudText)
            {
                _lastHudText = text;
                _hud.text = text;
            }
        }

        // Procedural instrument tones (zero asset bloat): Bağlama, Guitar, Kemençe, Ney
        private void BuildTonesForInstrument(BuskingInstrument inst)
        {
            if (_builtToneInstrument == inst && _tones != null) return;
            _builtToneInstrument = inst;
            BuskingInstrumentDef def = GigsBuskingModel.Instruments[(int)inst];
            float[] freqs = def.BaseFreqs;
            _tones = new AudioClip[4];
            const int rate = 22050;
            int len = Mathf.RoundToInt(rate * 0.55f);
            float decay = inst == BuskingInstrument.Ney ? 2.6f : (inst == BuskingInstrument.Kemence ? 4.2f : 6.2f);
            for (int t = 0; t < 4; t++)
            {
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float x = i / (float)rate;
                    float attack = inst == BuskingInstrument.Ney ? Mathf.Clamp01(x * 28f) : Mathf.Clamp01(x * 350f);
                    float env = Mathf.Exp(-x * decay) * attack;
                    float w = 2f * Mathf.PI * freqs[t] * x;
                    float sample;
                    if (inst == BuskingInstrument.Ney)
                        sample = 0.78f * Mathf.Sin(w) + 0.16f * Mathf.Sin(2f * w) + 0.06f * Mathf.Sin(3f * w);
                    else if (inst == BuskingInstrument.Kemence)
                        sample = 0.50f * Mathf.Sin(w) + 0.30f * Mathf.Sin(2f * w) + 0.20f * Mathf.Sin(3f * w);
                    else if (inst == BuskingInstrument.Guitar)
                        sample = 0.68f * Mathf.Sin(w) + 0.22f * Mathf.Sin(2f * w) + 0.10f * Mathf.Sin(4f * w);
                    else
                        sample = 0.62f * Mathf.Sin(w) + 0.25f * Mathf.Sin(2f * w) + 0.13f * Mathf.Sin(3f * w + 0.4f);
                    data[i] = env * sample * 0.52f;
                }
                _tones[t] = AudioClip.Create($"Gig_{inst}_{t}", len, 1, rate, false);
                _tones[t].SetData(data, 0);
            }
        }

        private void PlayTone(int lane, float vol)
        {
            if (_audio == null || _tones == null || lane < 0 || lane >= _tones.Length) return;
            _audio.pitch = 1f;
            _audio.PlayOneShot(_tones[lane], vol);
        }

        // ================================================================= shared UI

        private void Flash(string msg, Color col)
        {
            _status.text = msg;
            _status.color = col;
            _feedbackUntil = Time.unscaledTime + 1.2f;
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

            _card = MakeRect("Card", _root.transform, Vector2.zero, new Vector2(1180f, 860f), CardCol);
            _accent = MakeRect("Accent", _card, new Vector2(0f, 426f), new Vector2(1180f, 8f), Amber);
            _accent.GetComponent<Image>().raycastTarget = false;

            _title = MakeText("Title", _card, new Vector2(0f, 375f), new Vector2(1080f, 52f), 30, Amber, TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            _instr = MakeText("Instr", _card, new Vector2(0f, 308f), new Vector2(1080f, 76f), 21, Ink, TextAnchor.MiddleCenter);
            _hud = MakeText("Hud", _card, new Vector2(0f, 248f), new Vector2(1100f, 36f), 22, Amber, TextAnchor.MiddleCenter);
            _area = MakeRect("Area", _card, new Vector2(0f, -40f), new Vector2(1080f, 520f), AreaCol);
            _status = MakeText("Status", _card, new Vector2(-120f, -364f), new Vector2(820f, 48f), 26, Ink, TextAnchor.MiddleCenter);
            _status.fontStyle = FontStyle.Bold;

            _quitBtn = MakeButton("Quit", _card, new Vector2(450f, -368f), new Vector2(200f, 60f), new Color(0.122f, 0.306f, 0.451f), IsEn ? "Close up" : "Kapat", 22, out Text _);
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
            text = MakeText("Label", rt, Vector2.zero, size - new Vector2(14f, 6f), fs, Ink, TextAnchor.MiddleCenter);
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
