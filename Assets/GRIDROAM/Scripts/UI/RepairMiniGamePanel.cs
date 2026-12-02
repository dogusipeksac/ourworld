using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Hands-on repair mode for the No:73 garage. Before the first step the player diagnoses the customer's
    /// complaint; every repair step is then a small skill game instead of a single button press:
    /// timing bar (align / torque / oil level), star-order bolts and spark-plug firing order, dent hammering and
    /// drag-to-cover sanding/painting. Each game reports a 0..1 quality that the garage turns into a tip or a
    /// complaint when the job is finished.
    /// </summary>
    public sealed class RepairMiniGamePanel : MonoBehaviour
    {
        private enum Game { None, Diagnosis, Timing, Sequence, Dent, Coverage }

        public static RepairMiniGamePanel Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private static readonly List<float> OrderQualities = new List<float>();
        private static string _diagnosedKey;

        private static readonly Color CardCol = new Color(0.075f, 0.105f, 0.165f, 0.98f);
        private static readonly Color AreaCol = new Color(0.12f, 0.16f, 0.24f, 1f);
        private static readonly Color Amber = new Color(0.96f, 0.68f, 0.18f, 1f);
        private static readonly Color Good = new Color(0.20f, 0.78f, 0.45f, 1f);
        private static readonly Color Bad = new Color(0.90f, 0.26f, 0.22f, 1f);
        private static readonly Color Ink = new Color(0.96f, 0.98f, 1f, 1f);
        private static readonly Color Steel = new Color(0.62f, 0.66f, 0.72f, 1f);

        private Font _font;
        private GameObject _root;
        private Text _title;
        private Text _instr;
        private Text _status;
        private RectTransform _area;

        private Game _game;
        private Action<float> _onSuccess;
        private CustomerRepairOrder _order;
        private int _step;
        private int _mistakes;
        private float _finishAt = -1f;
        private float _finishQuality;
        private bool _finishIsDiagnosis;

        // Timing
        private RectTransform _needle;
        private RectTransform _zone;
        private float _needlePos;
        private float _needleDir = 1f;
        private float _needleSpeed;
        private float _zoneCenter;
        private float _zoneWidth;
        private int _hitsNeeded;
        private int _hits;
        private float _accuracySum;
        private Text _hitCounter;

        // Sequence
        private int[] _seqOrder;
        private int _seqIndex;
        private Image[] _seqImgs;

        // Dent
        private int[] _dents;
        private Image[] _dentImgs;
        private Color _panelColor;

        // Coverage
        private float[] _cover;
        private bool[] _dripped;
        private float[] _lastPaint;
        private Image[] _coverImgs;
        private Color _coverFrom;
        private Color _coverTo;
        private float _hissCooldown;
        private Text _coverPct;

        private static bool IsEn => LocalizationService.IsEnglish;

        public static RepairMiniGamePanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_RepairMiniGamePanel");
            return go.AddComponent<RepairMiniGamePanel>();
        }

        /// <summary>Average quality of the steps done on the current order (1 if none), and resets it.</summary>
        public static float ConsumeAverageQuality()
        {
            float avg = 1f;
            if (OrderQualities.Count > 0)
            {
                float sum = 0f;
                foreach (float q in OrderQualities) sum += q;
                avg = sum / OrderQualities.Count;
            }
            OrderQualities.Clear();
            _diagnosedKey = null;
            return avg;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- entry

        public void Begin(CustomerRepairOrder order, int stepIndex, Action<float> onSuccess)
        {
            _order = order;
            _step = stepIndex;
            _onSuccess = onSuccess;
            IsOpen = true;
            _root.SetActive(true);
            string key = order.CustomerName + "|" + order.RepairType + "|" + order.RewardTl;
            if (stepIndex == 0 && _diagnosedKey != key)
            {
                OrderQualities.Clear();
                StartDiagnosis(key);
            }
            else
            {
                StartStepGame();
            }
            GameFeelAudio.PlayUiClick();
        }

        public void Cancel()
        {
            if (!IsOpen) return;
            Hide();
            GameFeelAudio.PlayUiClick();
        }

        private void Hide()
        {
            IsOpen = false;
            _game = Game.None;
            _finishAt = -1f;
            RepairPaintCell.ResetPointer();
            if (_root != null) _root.SetActive(false);
        }

        private void ClearArea()
        {
            for (int i = _area.childCount - 1; i >= 0; i--) Destroy(_area.GetChild(i).gameObject);
            _mistakes = 0;
            _status.text = string.Empty;
            _status.color = Ink;
        }

        private string StepLabel => _step < _order.StepLabelsTr.Length ? (IsEn ? _order.StepLabelsEn[_step] : _order.StepLabelsTr[_step]) : string.Empty;

        // ---------------------------------------------------------------- diagnosis

        private void StartDiagnosis(string key)
        {
            ClearArea();
            _game = Game.Diagnosis;
            bool en = IsEn;
            _title.text = en ? $"DIAGNOSIS · {_order.CustomerName}'s {_order.CarNameEn}" : $"ARIZA TESPİTİ · {_order.CustomerName} · {_order.CarNameTr}";
            _instr.text = (en ? "Customer: " : "Müşteri: ") + "\"" + (en ? _order.ComplaintEn : _order.ComplaintTr) + "\"\n" +
                          (en ? "Inspect the car and pick the real fault." : "Aracı incele ve asıl arızayı seç.");

            string correct, wrongA, wrongB;
            switch (_order.RepairType)
            {
                case GarageRepairType.TireChange:
                    correct = en ? "Front tyre punctured — swap the wheel" : "Ön lastik patlak — jant/lastik değişimi";
                    wrongA = en ? "Brake pads worn out" : "Fren balataları bitmiş";
                    wrongB = en ? "Wheel alignment off" : "Rot-balans ayarı bozuk";
                    break;
                case GarageRepairType.EngineOilService:
                    correct = en ? "Old, low oil & worn spark plugs" : "Yağ eksik/eskimiş, bujiler yıpranmış";
                    wrongA = en ? "Dead battery" : "Akü bitmiş";
                    wrongB = en ? "Leaking radiator hose" : "Radyatör hortumu sızdırıyor";
                    break;
                default:
                    correct = en ? "Dented fender & scratched paint" : "Çamurlukta ezik ve boya çiziği";
                    wrongA = en ? "Bent chassis" : "Şasi eğilmiş";
                    wrongB = en ? "Broken headlight glass" : "Far camı kırık";
                    break;
            }

            var opts = new List<(string text, bool ok)> { (correct, true), (wrongA, false), (wrongB, false) };
            for (int i = opts.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (opts[i], opts[j]) = (opts[j], opts[i]);
            }

            for (int i = 0; i < opts.Count; i++)
            {
                var o = opts[i];
                Button b = MakeButton("Diag" + i, _area, new Vector2(0f, 110f - i * 120f), new Vector2(780f, 96f), Steel * 0.55f, o.text, 26, out Text _);
                b.onClick.AddListener(() =>
                {
                    if (_game != Game.Diagnosis || _finishAt > 0f) return;
                    if (o.ok)
                    {
                        b.GetComponent<Image>().color = Good;
                        _diagnosedKey = key;
                        _status.color = Good;
                        _status.text = IsEn ? "Correct diagnosis! Let's get to work." : "Doğru teşhis! Hadi işe koyulalım.";
                        OrderQualities.Add(Mathf.Clamp01(1f - 0.35f * _mistakes));
                        GameFeelAudio.PlayUiClick();
                        ScheduleFinish(1f, diagnosis: true);
                    }
                    else
                    {
                        _mistakes++;
                        b.interactable = false;
                        b.GetComponent<Image>().color = Bad;
                        _status.color = Bad;
                        _status.text = IsEn ? "Wrong call — the customer frowns." : "Yanlış teşhis — müşteri kaşlarını çattı.";
                        NeighborhoodReputation.DeductReputation(1);
                    }
                });
            }
        }

        // ---------------------------------------------------------------- step games

        private void StartStepGame()
        {
            ClearArea();
            bool en = IsEn;
            _title.text = StepLabel;
            switch (_order.RepairType)
            {
                case GarageRepairType.TireChange:
                    if (_step == 1) StartTiming(en ? "Line the wheel holes up with the hub studs: tap when the needle is in the green zone." : "Jant deliklerini bijon saplamalarıyla hizala: ibre yeşil alandayken BAS.", 3, 0.75f, 0.16f);
                    else StartSequence(5, new[] { 0, 2, 4, 1, 3 },
                        _step == 0
                            ? (en ? "Loosen the lug nuts in a star pattern (skip one each time)." : "Bijonları yıldız sırasıyla sök (her seferinde birini atla).")
                            : (en ? "Torque the nuts in a star pattern: 1 → 3 → 5 → 2 → 4." : "Bijonları yıldız sırasıyla sık: 1 → 3 → 5 → 2 → 4."),
                        _step == 0);
                    break;
                case GarageRepairType.EngineOilService:
                    if (_step == 0) StartTiming(en ? "Open the drain plug and close it the moment the old oil stops: tap in the green." : "Tahliye tapasını aç, eski yağ bitince tam zamanında kapat: yeşilde BAS.", 2, 0.65f, 0.18f);
                    else if (_step == 1) StartSequence(4, new[] { 0, 2, 3, 1 }, en ? "Fit the spark plugs in firing order 1-3-4-2." : "Bujileri ateşleme sırasıyla tak: 1-3-4-2.", false);
                    else StartTiming(en ? "Pour the new oil: stop when the dipstick reads between MIN and MAX." : "Yeni yağı doldur: yağ çubuğu MIN-MAX arasındayken durdur.", 2, 0.55f, 0.15f);
                    break;
                default:
                    if (_step == 0) StartDent();
                    else if (_step == 1) StartCoverage(en ? "Sand the panel smooth: drag across the whole surface." : "Paneli zımparala: tüm yüzeyi parmağınla tara.",
                        new Color(0.52f, 0.36f, 0.26f), new Color(0.78f, 0.80f, 0.82f));
                    else StartCoverage(en ? "Spray the paint evenly. Don't linger on one spot or it'll drip!" : "Boyayı eşit sık. Tek noktada durursan akıntı yapar!",
                        new Color(0.72f, 0.74f, 0.76f), _order.CarColor);
                    break;
            }
        }

        // ---- timing bar

        private void StartTiming(string instr, int hits, float speed, float zoneWidth)
        {
            _game = Game.Timing;
            _instr.text = instr;
            _hitsNeeded = hits;
            _hits = 0;
            _accuracySum = 0f;
            _needleSpeed = speed;
            _zoneWidth = zoneWidth;
            _needlePos = 0f;
            _needleDir = 1f;

            RectTransform bar = MakeRect("Bar", _area, new Vector2(0f, 70f), new Vector2(820f, 56f), new Color(0.22f, 0.26f, 0.34f));
            _zone = MakeRect("Zone", bar, Vector2.zero, new Vector2(820f * zoneWidth, 56f), Good);
            _needle = MakeRect("Needle", bar, Vector2.zero, new Vector2(10f, 84f), Amber);
            PlaceZone();
            _hitCounter = MakeText("Hits", _area, new Vector2(0f, 150f), new Vector2(820f, 40f), 24, Ink, TextAnchor.MiddleCenter);
            UpdateHitCounter();

            Button press = MakeButton("Press", _area, new Vector2(0f, -110f), new Vector2(320f, 110f), Amber, IsEn ? "TAP!" : "BAS!", 40, out Text lbl);
            lbl.color = new Color(0.08f, 0.08f, 0.1f);
            press.onClick.AddListener(OnTimingPress);
        }

        private void PlaceZone()
        {
            float half = _zoneWidth * 0.5f;
            _zoneCenter = UnityEngine.Random.Range(0.12f + half, 0.88f - half);
            _zone.anchoredPosition = new Vector2((_zoneCenter - 0.5f) * 820f, 0f);
        }

        private void UpdateHitCounter()
        {
            if (_hitCounter != null) _hitCounter.text = (IsEn ? "Hits: " : "İsabet: ") + _hits + " / " + _hitsNeeded;
        }

        private void OnTimingPress()
        {
            if (_game != Game.Timing || _finishAt > 0f) return;
            float d = Mathf.Abs(_needlePos - _zoneCenter);
            float half = _zoneWidth * 0.5f;
            if (d <= half)
            {
                _hits++;
                float acc = 1f - d / half;
                _accuracySum += acc;
                GameFeelAudio.PlayImpactWrenchBurst();
                _status.color = Good;
                _status.text = acc > 0.7f ? (IsEn ? "Perfect!" : "Mükemmel!") : (IsEn ? "Good." : "İyi.");
                UpdateHitCounter();
                if (_hits >= _hitsNeeded)
                {
                    float q = 0.5f + 0.5f * (_accuracySum / _hits) - 0.12f * _mistakes;
                    ScheduleFinish(Mathf.Clamp01(q));
                    return;
                }
                _zoneWidth = Mathf.Max(0.08f, _zoneWidth * 0.85f);
                _zone.sizeDelta = new Vector2(820f * _zoneWidth, 56f);
                _needleSpeed *= 1.12f;
                PlaceZone();
            }
            else
            {
                _mistakes++;
                _status.color = Bad;
                _status.text = IsEn ? "Missed! Try again." : "Kaçırdın! Tekrar dene.";
                GameFeelAudio.PlayUiClick();
            }
        }

        // ---- star order / firing order

        private void StartSequence(int count, int[] order, string instr, bool showOrderNumbers)
        {
            _game = Game.Sequence;
            _instr.text = instr;
            _seqOrder = order;
            _seqIndex = 0;
            _seqImgs = new Image[count];

            if (count == 5) MakeRect("Hub", _area, new Vector2(0f, -10f), new Vector2(150f, 150f), new Color(0.30f, 0.33f, 0.38f));
            for (int i = 0; i < count; i++)
            {
                Vector2 pos;
                if (count == 5)
                {
                    float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f / 5f;
                    pos = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 160f + new Vector2(0f, -10f);
                }
                else
                {
                    pos = new Vector2((i - (count - 1) * 0.5f) * 190f, -10f);
                }
                int idx = i;
                string label = (i + 1).ToString();
                if (showOrderNumbers) label += "\n<size=16>" + (Array.IndexOf(order, i) + 1) + ". sıra</size>";
                if (IsEn && showOrderNumbers) label = (i + 1) + "\n<size=16>#" + (Array.IndexOf(order, i) + 1) + "</size>";
                Button b = MakeButton("Bolt" + i, _area, pos, count == 5 ? new Vector2(110f, 110f) : new Vector2(150f, 170f), Steel, label, 30, out Text t);
                t.supportRichText = true;
                t.color = new Color(0.1f, 0.1f, 0.12f);
                _seqImgs[i] = b.GetComponent<Image>();
                b.onClick.AddListener(() => OnSequenceTap(idx));
            }
        }

        private void OnSequenceTap(int idx)
        {
            if (_game != Game.Sequence || _finishAt > 0f) return;
            if (_seqImgs[idx].color == Good) return;
            if (_seqOrder[_seqIndex] == idx)
            {
                _seqImgs[idx].color = Good;
                _seqIndex++;
                GameFeelAudio.PlayImpactWrenchBurst();
                _status.color = Good;
                _status.text = (IsEn ? "Done " : "Tamam ") + _seqIndex + "/" + _seqOrder.Length;
                for (int i = 0; i < _seqImgs.Length; i++) if (_seqImgs[i].color == Bad) _seqImgs[i].color = Steel;
                if (_seqIndex >= _seqOrder.Length) ScheduleFinish(Mathf.Clamp01(1f - 0.18f * _mistakes));
            }
            else
            {
                _mistakes++;
                _seqImgs[idx].color = Bad;
                _status.color = Bad;
                _status.text = IsEn ? "Wrong order — that warps the part!" : "Yanlış sıra — parça eğilir!";
            }
        }

        // ---- dent hammering

        private void StartDent()
        {
            _game = Game.Dent;
            _instr.text = IsEn ? "Tap the dented spots with the hammer until the panel is flat. Don't hit flat metal!" : "Ezik noktalara çekiçle vur, panel dümdüz olsun. Düz yere vurma!";
            _panelColor = _order.CarColor;
            const int cols = 5, rows = 3;
            _dents = new int[cols * rows];
            _dentImgs = new Image[cols * rows];
            int nonZero = 0;
            for (int i = 0; i < _dents.Length; i++)
            {
                _dents[i] = UnityEngine.Random.value < 0.55f ? UnityEngine.Random.Range(1, 4) : 0;
                if (_dents[i] > 0) nonZero++;
            }
            for (int i = 0; nonZero < 5 && i < _dents.Length; i++) if (_dents[i] == 0) { _dents[i] = 2; nonZero++; }

            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                Vector2 pos = new Vector2((c - 2) * 150f, 110f - r * 130f);
                Button b = MakeButton("Dent" + idx, _area, pos, new Vector2(138f, 118f), _panelColor, string.Empty, 22, out Text _);
                _dentImgs[idx] = b.GetComponent<Image>();
                b.onClick.AddListener(() => OnDentTap(idx));
                PaintDent(idx);
            }
        }

        private void PaintDent(int idx)
        {
            float k = _dents[idx] / 3f;
            _dentImgs[idx].color = Color.Lerp(_panelColor, _panelColor * 0.35f, k);
            Text t = _dentImgs[idx].GetComponentInChildren<Text>();
            if (t != null) t.text = _dents[idx] > 0 ? _dents[idx].ToString() : string.Empty;
        }

        private void OnDentTap(int idx)
        {
            if (_game != Game.Dent || _finishAt > 0f) return;
            if (_dents[idx] > 0)
            {
                _dents[idx]--;
                PaintDent(idx);
                GameFeelAudio.PlayImpactWrenchBurst();
                int left = 0;
                foreach (int d in _dents) left += d;
                _status.color = Good;
                _status.text = (IsEn ? "Dent left: " : "Kalan ezik: ") + left;
                if (left == 0) ScheduleFinish(Mathf.Clamp01(1f - 0.10f * _mistakes));
            }
            else
            {
                _mistakes++;
                _status.color = Bad;
                _status.text = IsEn ? "That spot was flat — now there's a mark!" : "Orası düzdü — iz bıraktın!";
            }
        }

        // ---- sanding / painting coverage

        private void StartCoverage(string instr, Color from, Color to)
        {
            _game = Game.Coverage;
            _instr.text = instr;
            _coverFrom = from;
            _coverTo = to;
            const int cols = 9, rows = 5;
            _cover = new float[cols * rows];
            _dripped = new bool[cols * rows];
            _lastPaint = new float[cols * rows];
            _coverImgs = new Image[cols * rows];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                RectTransform cell = MakeRect("Cell" + idx, _area, new Vector2((c - 4) * 88f, 140f - r * 74f), new Vector2(86f, 72f), from);
                Image img = cell.GetComponent<Image>();
                img.raycastTarget = true;
                _coverImgs[idx] = img;
                RepairPaintCell pc = cell.gameObject.AddComponent<RepairPaintCell>();
                pc.OnPaint = () => OnCoverPaint(idx);
            }
            _coverPct = MakeText("Pct", _area, new Vector2(0f, -250f), new Vector2(820f, 40f), 24, Ink, TextAnchor.MiddleCenter);
            UpdateCoverPct();
        }

        private void OnCoverPaint(int idx)
        {
            if (_game != Game.Coverage || _finishAt > 0f) return;
            if (Time.unscaledTime - _lastPaint[idx] < 0.14f) return;
            _lastPaint[idx] = Time.unscaledTime;
            _cover[idx] += 0.5f;
            if (_cover[idx] > 2.5f && !_dripped[idx])
            {
                _dripped[idx] = true;
                _mistakes++;
                _status.color = Bad;
                _status.text = IsEn ? "Too much in one spot — it ran!" : "Tek yere fazla sıktın — akıntı yaptı!";
            }
            Color c = Color.Lerp(_coverFrom, _coverTo, Mathf.Clamp01(_cover[idx]));
            if (_dripped[idx]) c *= 0.82f;
            c.a = 1f;
            _coverImgs[idx].color = c;
            if (_hissCooldown <= 0f)
            {
                _hissCooldown = 0.45f;
                GameFeelAudio.PlaySprayPaintHiss();
            }
            if (UpdateCoverPct() >= 0.92f) ScheduleFinish(Mathf.Clamp01(1f - 0.07f * _mistakes));
        }

        private float UpdateCoverPct()
        {
            int done = 0;
            foreach (float v in _cover) if (v >= 1f) done++;
            float pct = done / (float)_cover.Length;
            if (_coverPct != null) _coverPct.text = (IsEn ? "Coverage: " : "Kaplama: ") + Mathf.RoundToInt(pct * 100f) + "%  (hedef %92)";
            if (_coverPct != null && IsEn) _coverPct.text = "Coverage: " + Mathf.RoundToInt(pct * 100f) + "%  (target 92%)";
            return pct;
        }

        // ---------------------------------------------------------------- finish / update

        private void ScheduleFinish(float quality, bool diagnosis = false)
        {
            _finishQuality = quality;
            _finishIsDiagnosis = diagnosis;
            _finishAt = Time.unscaledTime + (diagnosis ? 0.9f : 0.55f);
            if (!diagnosis)
            {
                _status.color = Good;
                _status.text = quality >= 0.85f ? (IsEn ? "Master work!" : "Usta işi!") : quality >= 0.55f ? (IsEn ? "Job done." : "İş tamam.") : (IsEn ? "Done… but sloppy." : "Bitti… ama özensiz.");
            }
        }

        private void Update()
        {
            if (!IsOpen) return;
            float dt = Time.unscaledDeltaTime;
            if (_hissCooldown > 0f) _hissCooldown -= dt;

            if (_finishAt > 0f && Time.unscaledTime >= _finishAt)
            {
                _finishAt = -1f;
                if (_finishIsDiagnosis)
                {
                    StartStepGame();
                    return;
                }
                OrderQualities.Add(_finishQuality);
                Action<float> cb = _onSuccess;
                float q = _finishQuality;
                Hide();
                cb?.Invoke(q);
                return;
            }

            if (_game == Game.Timing && _needle != null && _finishAt < 0f)
            {
                _needlePos += _needleDir * _needleSpeed * dt;
                if (_needlePos > 1f) { _needlePos = 1f; _needleDir = -1f; }
                else if (_needlePos < 0f) { _needlePos = 0f; _needleDir = 1f; }
                _needle.anchoredPosition = new Vector2((_needlePos - 0.5f) * 820f, 0f);
            }
        }

        // ---------------------------------------------------------------- UI building

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 22);

            GameObject canvasGo = new GameObject("Canvas_OurWorld_RepairMiniGame");
            canvasGo.layer = LayerMask.NameToLayer("UI");
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 205;
            CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = new GameObject("RepairGameRoot", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(canvasGo.transform, false);
            RectTransform rt = (RectTransform)_root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.62f);

            RectTransform card = MakeRect("Card", _root.transform, Vector2.zero, new Vector2(1120f, 800f), CardCol);
            RectTransform accent = MakeRect("Accent", card, new Vector2(0f, 396f), new Vector2(1120f, 8f), Amber);
            accent.GetComponent<Image>().raycastTarget = false;

            _title = MakeText("Title", card, new Vector2(0f, 345f), new Vector2(1040f, 56f), 32, Amber, TextAnchor.MiddleCenter);
            _title.fontStyle = FontStyle.Bold;
            _instr = MakeText("Instr", card, new Vector2(0f, 268f), new Vector2(1040f, 96f), 24, Ink, TextAnchor.MiddleCenter);
            _area = MakeRect("Area", card, new Vector2(0f, -30f), new Vector2(1000f, 500f), AreaCol);
            _status = MakeText("Status", card, new Vector2(0f, -320f), new Vector2(760f, 44f), 26, Ink, TextAnchor.MiddleCenter);
            _status.fontStyle = FontStyle.Bold;

            Button cancel = MakeButton("Cancel", card, new Vector2(430f, -345f), new Vector2(200f, 64f), new Color(0.24f, 0.28f, 0.36f), IsEn ? "Cancel" : "Vazgeç", 22, out Text _);
            cancel.onClick.AddListener(Cancel);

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
            Image img = go.GetComponent<Image>();
            img.color = col;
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
            cb.disabledColor = new Color(1f, 1f, 1f, 0.6f);
            b.colors = cb;
            text = MakeText("Label", rt, Vector2.zero, size - new Vector2(16f, 8f), fs, Ink, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            text.text = label;
            return b;
        }
    }

    /// <summary>Drag-to-paint cell: paints on press and while the pressed pointer moves across it.</summary>
    public sealed class RepairPaintCell : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IDragHandler, IBeginDragHandler
    {
        private static bool _down;
        public Action OnPaint;

        public static void ResetPointer() => _down = false;

        public void OnPointerDown(PointerEventData e)
        {
            _down = true;
            OnPaint?.Invoke();
        }

        public void OnPointerUp(PointerEventData e) => _down = false;

        public void OnPointerEnter(PointerEventData e)
        {
            if (_down || e.dragging) OnPaint?.Invoke();
        }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            // Touch input may not send enter events while dragging: paint whatever cell is under the finger.
            GameObject over = e.pointerCurrentRaycast.gameObject;
            if (over != null && over != gameObject)
            {
                RepairPaintCell other = over.GetComponent<RepairPaintCell>();
                if (other != null) other.OnPaint?.Invoke();
            }
        }
    }
}
