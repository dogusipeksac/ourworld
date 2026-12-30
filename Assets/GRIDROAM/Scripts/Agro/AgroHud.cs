using System;
using System.Collections.Generic;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.Agro
{
    /// <summary>Strip shown while driving a farm machine, holding a hand tool or doing a chore.</summary>
    public sealed class AgroHud : MonoBehaviour
    {
        public static AgroHud Instance { get; private set; } public bool Visible => _strip != null && _strip.gameObject.activeSelf; public string Line => _line.text;
        private RectTransform _strip, _bar; private Image _fill; private Text _line, _sub; private readonly Button[] _buttons = new Button[4]; private readonly Text[] _labels = new Text[4]; private readonly Action[] _go = new Action[4]; private GameObject _canvas; private HoldButton _work;
        private static bool En => LocalizationService.IsEnglish; private static string T(string tr, string en) => En ? en : tr;
        private sealed class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler { public bool Down; public void OnPointerDown(PointerEventData e) => Down = true; public void OnPointerUp(PointerEventData e) => Down = false; private void OnDisable() => Down = false; }

        // Pre-bound zero-allocation button actions & state snapshot cache
        private Action _actToggleLower, _actToggleHitch, _actUnload, _actCycleSeed, _actCycleFert, _actOpenFarm, _actRefill, _actOpenField, _actPutAway;
        private AgroFleet _curFleet;
        private AgroHands _curHands;
        private AgroFieldView _curField;
        private readonly StringBuilder _sb = new StringBuilder(128);
        private readonly StringBuilder _sbSub = new StringBuilder(160);

        private int _lastMode = -1; // 0=hidden, 1=busy, 2=vehicle, 3=hand
        private bool _lastEn;
        private AgroMachineView _lastVehicle, _lastVTool, _lastVCarrier, _lastVNear;
        private AgroFieldView _lastField;
        private FieldWork _lastNextWork;
        private BuyerDef _lastBuyer;
        private int _lastFuelPct = -1, _lastWearPct = -1, _lastLoadAmt = -1, _lastHopper = -1, _lastWaterTenths = -1;
        private bool _lastLowered;
        private string _lastLoadId, _lastCropId, _lastFertId, _lastHarvest;
        private HandTool _lastHandTool;

        private void Awake()
        {
            Instance = this; OurWorldUiKit.EnsureInitialized(); _canvas = new GameObject("Canvas_Agro", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); _canvas.transform.SetParent(transform, false); Canvas c = _canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 119; OurWorldUiKit.ApplyResponsiveScaler(_canvas.GetComponent<CanvasScaler>()); RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_canvas.transform);
            _strip = Box("AgroStrip", safe, new Vector2(.37f, 1f), new Vector2(.755f, 1f), new Vector2(0f, -140f), new Vector2(0f, -72f), OurWorldUiKit.CardBg); _line = Label(17, Color.white, new Vector2(16, 32), new Vector2(-16, -5)); _sub = Label(14, OurWorldUiKit.TextSecondary, new Vector2(16, 8), new Vector2(-16, -36)); _bar = Box("Progress", _strip, Vector2.zero, new Vector2(1f, 0f), new Vector2(12, 3), new Vector2(-12, 8), OurWorldUiKit.SurfaceBg); _fill = Box("Fill", _bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OurWorldUiKit.AccentTeal).GetComponent<Image>();
            for (int i = 0; i < 4; i++) { int k = i; Button b = OurWorldUiKit.CreatePillButton("AgroBtn" + i, _strip, "", 15, i == 0 ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg, i == 0 ? OurWorldUiKit.InkDark : Color.white, Color.clear, out _labels[i], () => _go[k]?.Invoke()); _labels[i].resizeTextForBestFit = true; _labels[i].resizeTextMinSize = 10; _labels[i].resizeTextMaxSize = 15; var r = (RectTransform)b.transform; r.anchorMin = new Vector2(i * .25f, 0f); r.anchorMax = new Vector2((i + 1) * .25f, 0f); r.offsetMin = new Vector2(i == 0 ? 0 : 3, -46); r.offsetMax = new Vector2(i == 3 ? 0 : -3, -5); _buttons[i] = b; } _work = _buttons[0].gameObject.AddComponent<HoldButton>(); _strip.gameObject.SetActive(false);

            _actToggleLower = HandleToggleLower;
            _actToggleHitch = HandleToggleHitch;
            _actUnload = HandleUnload;
            _actCycleSeed = HandleCycleSeed;
            _actCycleFert = HandleCycleFertilizer;
            _actOpenFarm = HandleOpenFarm;
            _actRefill = HandleRefill;
            _actOpenField = HandleOpenField;
            _actPutAway = HandlePutAway;
        }

        private void HandleToggleLower() { if (_curFleet == null) return; bool ok = _curFleet.ToggleLower(out string why); Do(ok, why); }
        private void HandleToggleHitch() { if (_curFleet == null) return; bool ok = _curFleet.ToggleHitch(out string why); Do(ok, why); }
        private void HandleUnload() { if (_curFleet == null) return; bool ok = _curFleet.Unload(out string why); Do(ok, why); }
        private void HandleCycleSeed() { if (_curFleet == null) return; _curFleet.CycleSeed(_curField != null ? _curField.Data : null); }
        private void HandleCycleFertilizer() { _curFleet?.CycleFertilizer(); }
        private static void HandleOpenFarm() { AgroPanel.Open(4); }
        private void HandleRefill() { if (_curHands != null && !_curHands.Refill()) AgroManager.Say(T("Su deposu, gölet ya da sulama hattının yanında doldur", "Fill it at the tank, the pond or a watering line")); }
        private void HandleOpenField() { if (_curField != null) AgroPanel.OpenField(_curField.Def.id); }
        private void HandlePutAway() { _curHands?.Equip(HandTool.None); }

        private static RectTransform Box(string name, Transform p, Vector2 min, Vector2 max, Vector2 a, Vector2 b, Color c) { var g = new GameObject(name, typeof(RectTransform), typeof(Image)); var t = (RectTransform)g.transform; t.SetParent(p, false); t.anchorMin = min; t.anchorMax = max; t.offsetMin = a; t.offsetMax = b; OurWorldUiKit.ApplyRounded(g.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, c).raycastTarget = false; return t; }
        private Text Label(int size, Color c, Vector2 a, Vector2 b) { Text t = OurWorldUiKit.CreateText("Text", _strip, "", size, FontStyle.Bold, c, TextAnchor.MiddleLeft); RectTransform r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = a; r.offsetMax = b; t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = size; t.raycastTarget = false; return t; }
        private void Set(int i, string text, Action go, bool on = true) { bool show = text != null; if (_buttons[i].gameObject.activeSelf != show) _buttons[i].gameObject.SetActive(show); if (!show) return; if (!string.Equals(_labels[i].text, text, StringComparison.Ordinal)) _labels[i].text = text; _go[i] = go; if (_buttons[i].interactable != on) _buttons[i].interactable = on; }
        private void Text(string a, string b, float bar) { if (!string.Equals(_line.text, a, StringComparison.Ordinal)) _line.text = a; if (!string.Equals(_sub.text, b, StringComparison.Ordinal)) _sub.text = b; bool on = bar >= 0f; if (_bar.gameObject.activeSelf != on) _bar.gameObject.SetActive(on); if (on) _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(bar), 1f); }
        private static void Do(bool ok, string why) { if (why != "") AgroManager.Say(why); }

        private static AgroMachineView FindDrivenMachineNoAlloc(AgroFleet fleet, PlayerModeController m)
        {
            if (fleet == null || m == null || !m.IsDriving) return null;
            SedanVehicleController car = m.CurrentVehicle;
            if (car == null) return null;
            List<AgroMachineView> views = fleet.Views;
            for (int i = 0; i < views.Count; i++)
            {
                AgroMachineView v = views[i];
                if (v != null && v.Car == car) return v;
            }
            return null;
        }

        private static void AppendInt(StringBuilder sb, int value)
        {
            if (value == 0) { sb.Append('0'); return; }
            if (value < 0) { sb.Append('-'); value = -value; }
            int start = sb.Length;
            while (value > 0) { sb.Append((char)('0' + (value % 10))); value /= 10; }
            int end = sb.Length - 1;
            while (start < end) { char t = sb[start]; sb[start] = sb[end]; sb[end] = t; start++; end--; }
        }

        private float _tick;
        private void Update()
        {
            AgroManager a = AgroManager.Instance;
            if (a == null) return;
            AgroHands h = a.Hands;
            if (h == null) return;
            h.Held = _work.Down && Visible && h.Tool != HandTool.None;
            if ((_tick -= Time.unscaledDeltaTime) > 0f && !h.Busy) return;
            _tick = .12f;

            AgroSave s = AgroManager.S;
            PlayerModeController m = PlayerModeController.Instance;
            if (s == null || m == null) return;

            AgroFleet f = a.Fleet;
            AgroMachineView v = FindDrivenMachineNoAlloc(f, m);
            bool foot = m.CurrentMode == ControlMode.OnFoot;
            bool show = s.started && (h.Busy || (!m.IsModalLocked && (v != null || (foot && h.Tool != HandTool.None))));
            if (_strip.gameObject.activeSelf != show) _strip.gameObject.SetActive(show);
            if (!show) { _lastMode = 0; return; }

            _curFleet = f;
            _curHands = h;

            if (h.Busy)
            {
                Text(h.Job, "", h.Progress);
                if (_lastMode != 1)
                {
                    _lastMode = 1;
                    for (int i = 0; i < 4; i++) Set(i, null, null);
                }
                return;
            }

            bool en = En;
            if (v != null)
            {
                AgroMachineView tool = AgroFleet.Worker(v);
                AgroMachineView c = AgroFleet.Carrier(v);
                AgroMachineView near = v.Tool == null ? f.InReach(v) : null;
                AgroFieldView on = a.FieldAt(v.transform.position, 4f);
                _curField = on;
                AgroMachine load = c != null ? c.Data : null;
                FieldWork next = on != null ? AgroSim.Next(on.Data, AgroManager.Now) : FieldWork.None;
                BuyerDef buyer = on == null && near == null ? AgroFleet.BuyerAt(v.transform.position) : null;
                bool hasBuyerForUnload = c != null && c.Def.work != "water" && (buyer != null || AgroFleet.BuyerAt(v.transform.position) != null);

                int fuelPct = Mathf.RoundToInt(v.Data.fuel * 100f);
                int wearPct = v.Data.wear > .5f ? Mathf.RoundToInt(v.Data.wear * 100f) : -1;
                int loadAmt = load != null ? Mathf.RoundToInt(load.amount) : -1;
                int hopper = c != null ? Mathf.RoundToInt(c.Def.hopper) : -1;
                string loadId = (load != null && load.amount > .05f) ? load.load : null;
                string cropId = on != null ? (on.Data.crop != "" ? on.Data.crop : on.Data.plan) : null;
                string fertId = f.Fertilizer;

                bool dirty = _lastMode != 2 || _lastEn != en || _lastVehicle != v || _lastVTool != v.Tool ||
                             _lastVCarrier != c || _lastVNear != near || _lastField != on || _lastNextWork != next ||
                             _lastBuyer != buyer || _lastFuelPct != fuelPct || _lastWearPct != wearPct ||
                             _lastLoadAmt != loadAmt || _lastHopper != hopper || _lastLowered != v.Lowered ||
                             !string.Equals(_lastLoadId, loadId, StringComparison.Ordinal) ||
                             !string.Equals(_lastCropId, cropId, StringComparison.Ordinal) ||
                             !string.Equals(_lastFertId, fertId, StringComparison.Ordinal);

                if (dirty)
                {
                    _lastMode = 2; _lastEn = en; _lastVehicle = v; _lastVTool = v.Tool; _lastVCarrier = c; _lastVNear = near;
                    _lastField = on; _lastNextWork = next; _lastBuyer = buyer; _lastFuelPct = fuelPct; _lastWearPct = wearPct;
                    _lastLoadAmt = loadAmt; _lastHopper = hopper; _lastLowered = v.Lowered; _lastLoadId = loadId; _lastCropId = cropId; _lastFertId = fertId;

                    _sb.Length = 0;
                    _sb.Append(v.Def.Name);
                    if (v.Tool != null) { _sb.Append(" + "); _sb.Append(v.Tool.Def.Name); }
                    if (en) { _sb.Append("  ·  fuel "); AppendInt(_sb, fuelPct); _sb.Append('%'); }
                    else { _sb.Append("  ·  yakıt %"); AppendInt(_sb, fuelPct); }
                    if (wearPct >= 0)
                    {
                        if (en) { _sb.Append("  ·  wear "); AppendInt(_sb, wearPct); _sb.Append('%'); }
                        else { _sb.Append("  ·  yıpranma %"); AppendInt(_sb, wearPct); }
                    }

                    _sbSub.Length = 0;
                    if (c != null)
                    {
                        string what = loadId != null
                            ? (loadId == "water" ? (en ? "water" : "su") : AgroCatalog.Item(loadId)?.Name)
                            : (en ? "empty" : "boş");
                        _sbSub.Append(en ? "Load: " : "Yük: ");
                        if (what != null) _sbSub.Append(what);
                        _sbSub.Append(' ');
                        AppendInt(_sbSub, loadAmt);
                        _sbSub.Append('/');
                        AppendInt(_sbSub, hopper);
                        _sbSub.Append("  ·  ");
                    }
                    if (on != null)
                    {
                        _sbSub.Append(on.Def.Name);
                        _sbSub.Append(": ");
                        _sbSub.Append(AgroSim.WorkLabel(next));
                        if (tool != null && tool.Def.work == "seed")
                        {
                            _sbSub.Append(" · ");
                            _sbSub.Append(AgroCatalog.Crop(cropId)?.Name ?? (en ? "choose seed" : "tohum seç"));
                        }
                    }
                    else if (near != null)
                    {
                        _sbSub.Append(en ? "Behind you: " : "Arkanda: ");
                        _sbSub.Append(near.Def.Name);
                    }
                    else if (buyer != null)
                    {
                        _sbSub.Append(buyer.Name);
                    }
                    else
                    {
                        _sbSub.Append(en ? "Drive to a field and lower the implement" : "Tarlaya sür, ekipmanı indir");
                    }

                    Text(_sb.ToString(), _sbSub.ToString(), c != null ? c.Load : -1f);
                }
                else if (c != null)
                {
                    _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(c.Load), 1f);
                }

                bool tractor = v.Def.kind == "tractor";
                Set(0, tool != null && tool.Def.work != "haul" ? (v.Lowered ? T("Kaldır (K)", "Raise (K)") : (v.Def.kind == "combine" || !tractor ? T("Çalıştır (K)", "Start (K)") : T("İndir (K)", "Lower (K)"))) : null, _actToggleLower);
                Set(1, tractor ? (v.Tool != null ? T("Ayır (P)", "Unhook (P)") : T("Bağla (P)", "Hook on (P)")) : null, _actToggleHitch, v.Tool != null || near != null);
                Set(2, c != null ? (c.Def.work == "water" ? T("Su doldur (U)", "Fill water (U)") : (hasBuyerForUnload ? T("Sat (U)", "Sell (U)") : T("Boşalt (U)", "Unload (U)"))) : null, _actUnload);
                if (tool != null && tool.Def.work == "seed") Set(3, T("Tohum değiştir", "Change seed"), _actCycleSeed, on != null);
                else if (tool != null && tool.Def.work == "fertilize") Set(3, AgroCatalog.Item(fertId)?.Name ?? (en ? "Fertilizer" : "Gübre"), _actCycleFert);
                else Set(3, T("Çiftlik", "Farm"), _actOpenFarm);
                return;
            }

            AgroFieldView g = a.FieldAt(m.ActiveWorldPosition, 1.5f);
            _curField = g;
            FieldWork gNext = g != null ? AgroSim.Next(g.Data, AgroManager.Now) : FieldWork.None;
            int waterTenths = h.Tool == HandTool.Can ? Mathf.RoundToInt(h.CanWater * 10f) : -1;
            string gCropId = (h.Tool == HandTool.Seed && g != null) ? (g.Data.crop != "" ? g.Data.crop : g.Data.plan) : null;
            string gFertId = h.Tool == HandTool.Fertilizer ? f.Fertilizer : null;
            string lastHarvest = h.LastHarvest;

            bool handDirty = _lastMode != 3 || _lastEn != en || _lastHandTool != h.Tool || _lastField != g ||
                             _lastNextWork != gNext || _lastWaterTenths != waterTenths ||
                             !string.Equals(_lastCropId, gCropId, StringComparison.Ordinal) ||
                             !string.Equals(_lastFertId, gFertId, StringComparison.Ordinal) ||
                             !string.Equals(_lastHarvest, lastHarvest, StringComparison.Ordinal);

            if (handDirty)
            {
                _lastMode = 3; _lastEn = en; _lastHandTool = h.Tool; _lastField = g;
                _lastNextWork = gNext; _lastWaterTenths = waterTenths; _lastCropId = gCropId; _lastFertId = gFertId; _lastHarvest = lastHarvest;

                _sb.Length = 0;
                _sb.Append(AgroHands.Name(h.Tool));
                if (h.Tool == HandTool.Can)
                {
                    _sb.Append(en ? "  ·  water " : "  ·  su ");
                    AppendInt(_sb, waterTenths / 10);
                    _sb.Append('.');
                    AppendInt(_sb, waterTenths % 10);
                    _sb.Append("/10");
                }
                else if (h.Tool == HandTool.Seed && g != null)
                {
                    _sb.Append("  ·  ");
                    _sb.Append(AgroCatalog.Crop(gCropId)?.Name ?? (en ? "no seed chosen" : "tohum seçilmedi"));
                }
                else if (h.Tool == HandTool.Fertilizer)
                {
                    _sb.Append("  ·  ");
                    _sb.Append(AgroCatalog.Item(gFertId)?.Name ?? (en ? "Fertilizer" : "Gübre"));
                }
                else if (!string.IsNullOrEmpty(lastHarvest))
                {
                    _sb.Append("  ·  ");
                    _sb.Append(lastHarvest);
                }

                _sbSub.Length = 0;
                if (g != null)
                {
                    _sbSub.Append(g.Def.Name);
                    _sbSub.Append(": ");
                    _sbSub.Append(AgroSim.WorkLabel(gNext));
                    _sbSub.Append(en ? "  ·  hold X" : "  ·  X'e basılı tut");
                }
                else
                {
                    _sbSub.Append(en ? "Walk onto your field" : "Kendi tarlana gir");
                }

                Text(_sb.ToString(), _sbSub.ToString(), h.Tool == HandTool.Can ? h.CanWater / 10f : -1f);
            }
            else if (h.Tool == HandTool.Can)
            {
                _fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(h.CanWater / 10f), 1f);
            }

            Set(0, T("Çalış (X)", "Work (X)"), null, g != null);
            Set(1, h.Tool == HandTool.Can ? T("Doldur", "Fill") : null, _actRefill);
            Set(2, g != null ? T("Tarla", "Field") : null, _actOpenField);
            Set(3, T("Bırak (Z)", "Put away (Z)"), _actPutAway);
        }
    }
}
