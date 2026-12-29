using System;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.Parking
{
    /// <summary>Compact strip shown while driving in a car park: gear, target, distances, camera picture; and the result card.</summary>
    public sealed class ParkingHud : MonoBehaviour
    {
        public static ParkingHud Instance { get; private set; }
        public bool ResultOpen => _result != null && _result.gameObject.activeSelf;
        public bool Visible => _strip != null && _strip.gameObject.activeSelf;
        public bool RearShown => _rear.gameObject.activeSelf;
        private RectTransform _strip, _result, _rearBox, _topBox; private Text _line, _sub, _score, _grade, _notes, _news; private RawImage _rear, _top; private readonly Image[] _bars = new Image[8]; private Text _front, _back; private Text _assist, _finish; private CanvasGroup _rearFade, _topFade;
        private GameObject _canvas; private Button _retry, _replay; private ParkingChallengeDef _again; private string _lastText = "";
        private static bool En => LocalizationService.IsEnglish;
        private static string T(string tr, string en) => En ? en : tr;

        private void Awake() { Instance = this; Build(); }
        private void OnDestroy() { if (Instance == this) Instance = null; PlayerModeController.Instance?.SetModalLock(this, false); }

        private RectTransform Panel(string name, Transform p, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax, Color c)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Image)); var t = (RectTransform)g.transform; t.SetParent(p, false); t.anchorMin = min; t.anchorMax = max; t.offsetMin = omin; t.offsetMax = omax;
            OurWorldUiKit.ApplyRounded(g.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, c); return t;
        }

        private Text Label(Transform p, int size, Color c, TextAnchor a, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax)
        {
            Text t = OurWorldUiKit.CreateText("Text", p, "", size, FontStyle.Bold, c, a); RectTransform r = t.rectTransform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = omin; r.offsetMax = omax; t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = size; t.raycastTarget = false; return t;
        }

        private Button Pill(string name, Transform p, string text, Vector2 min, Vector2 max, Vector2 omin, Vector2 omax, Color bg, out Text l, Action go)
        {
            Button b = OurWorldUiKit.CreatePillButton(name, p, text, 15, bg, bg == OurWorldUiKit.AccentTeal || bg == OurWorldUiKit.AccentGold ? OurWorldUiKit.InkDark : Color.white, Color.clear, out l, () => go()); l.resizeTextForBestFit = true; l.resizeTextMinSize = 10; l.resizeTextMaxSize = 16;
            var r = (RectTransform)b.transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = omin; r.offsetMax = omax; return b;
        }

        private void Build()
        {
            OurWorldUiKit.EnsureInitialized();
            _canvas = new GameObject("Canvas_Parking", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); _canvas.transform.SetParent(transform, false);
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; _canvas.GetComponent<Canvas>().sortingOrder = 120; OurWorldUiKit.ApplyResponsiveScaler(_canvas.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(_canvas.transform);
            _strip = Panel("ParkingStrip", safe, new Vector2(.31f, 1), new Vector2(.69f, 1), new Vector2(0, -148), new Vector2(0, -72), OurWorldUiKit.CardBg);
            _line = Label(_strip, 17, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 36), new Vector2(-126, -4));
            _sub = Label(_strip, 14, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 6), new Vector2(-126, -40));
            // Little car seen from above with four zones at each end.
            RectTransform map = Panel("SensorMap", _strip, new Vector2(1, 0), Vector2.one, new Vector2(-118, 5), new Vector2(-8, -5), OurWorldUiKit.SurfaceBg);
            Panel("CarIcon", map, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-13, -15), new Vector2(13, 15), new Color(.7f, .76f, .84f));
            for (int i = 0; i < 8; i++) { float x = -27f + i % 4 * 14f; _bars[i] = Panel("Zone" + i, map, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(x, i < 4 ? 18 : -25), new Vector2(x + 12, i < 4 ? 25 : -18), Color.gray).GetComponent<Image>(); }
            _front = Label(map, 12, Color.white, TextAnchor.MiddleRight, new Vector2(.5f, .5f), Vector2.one, new Vector2(16, -2), new Vector2(-3, -8)); _back = Label(map, 12, Color.white, TextAnchor.MiddleRight, new Vector2(.5f, 0), new Vector2(1, .5f), new Vector2(16, 8), new Vector2(-3, 2));
            RectTransform buttons = Panel("ParkingButtons", _strip, Vector2.zero, new Vector2(1, 0), new Vector2(0, -44), new Vector2(0, -4), Color.clear);
            Pill("ParkAssistBtn", buttons, "", new Vector2(0, 0), new Vector2(.27f, 1), new Vector2(0, 0), new Vector2(-4, 0), OurWorldUiKit.SurfaceBg, out _assist, () => { if (!ParkingManager.Instance.StartAssist(out string why)) ParkingManager.Say(why); });
            Pill("ParkTopBtn", buttons, T("Kuş bakışı", "Top view"), new Vector2(.27f, 0), new Vector2(.5f, 1), Vector2.zero, new Vector2(-4, 0), OurWorldUiKit.SurfaceBg, out _, () => { ParkingManager.Save.topCamera = !ParkingManager.Save.topCamera; GameFeelAudio.PlayUiClick(); });
            Pill("ParkMenuBtn", buttons, T("Park menüsü", "Parking menu"), new Vector2(.5f, 0), new Vector2(.75f, 1), Vector2.zero, new Vector2(-4, 0), OurWorldUiKit.SurfaceBg, out _, () => ParkingPanel.Open(ParkingManager.Instance.Lot?.id));
            Pill("ParkFinishBtn", buttons, "", new Vector2(.75f, 0), Vector2.one, Vector2.zero, Vector2.zero, OurWorldUiKit.AccentTeal, out _finish, () => { if (ParkingManager.Instance.Finish()) return; });
            _rearBox = Panel("RearFrame", _strip, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(-150, -222), new Vector2(150, -50), new Color(.02f, .03f, .05f, .95f)); _rear = Picture(_rearBox); _rearFade = _rearBox.gameObject.AddComponent<CanvasGroup>();
            _topBox = Panel("TopFrame", _strip, new Vector2(1, 0), new Vector2(1, 0), new Vector2(8, -148), new Vector2(158, 58), new Color(.02f, .03f, .05f, .95f)); _top = Picture(_topBox); _topFade = _topBox.gameObject.AddComponent<CanvasGroup>();
            foreach (CanvasGroup g in new[] { _rearFade, _topFade }) { g.alpha = 0f; g.blocksRaycasts = false; }
            _strip.gameObject.SetActive(false);

            _result = Panel("ParkingResult", safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-270, -225), new Vector2(270, 225), OurWorldUiKit.CardBg);
            _score = Label(_result, 58, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -100), new Vector2(170, -18));
            _grade = Label(_result, 24, OurWorldUiKit.AccentTeal, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(180, -58), new Vector2(-24, -18));
            _news = Label(_result, 16, OurWorldUiKit.AccentGold, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.one, new Vector2(180, -104), new Vector2(-24, -60));
            _notes = Label(_result, 17, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(24, 84), new Vector2(-24, -116)); _notes.fontStyle = FontStyle.Normal; _notes.lineSpacing = 1.15f;
            _replay = Pill("ParkReplayBtn", _result, T("Tekrar izle", "Replay"), new Vector2(0, 0), new Vector2(.33f, 0), new Vector2(20, 18), new Vector2(-4, 68), OurWorldUiKit.SurfaceBg, out _, () => { HideResult(); ParkingManager.Instance.Replay(); });
            _retry = Pill("ParkRetryBtn", _result, T("Yeniden dene", "Try again"), new Vector2(.33f, 0), new Vector2(.67f, 0), new Vector2(4, 18), new Vector2(-4, 68), OurWorldUiKit.SurfaceBg, out _, Retry);
            Pill("ParkOkBtn", _result, T("Tamam", "OK"), new Vector2(.67f, 0), new Vector2(1, 0), new Vector2(4, 18), new Vector2(-20, 68), OurWorldUiKit.AccentTeal, out _, HideResult);
            _result.gameObject.SetActive(false);
        }

        private static RawImage Picture(RectTransform box)
        {
            var g = new GameObject("Picture", typeof(RectTransform), typeof(RawImage)); var r = (RectTransform)g.transform; r.SetParent(box, false); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(4, 4); r.offsetMax = new Vector2(-4, -4); return g.GetComponent<RawImage>();
        }

        private void Retry() { ParkingChallengeDef c = _again; HideResult(); if (c != null && !ParkingManager.Instance.StartChallenge(c, out string why)) ParkingManager.Say(why); }
        public void HideResult() { if (!ResultOpen) return; _result.gameObject.SetActive(false); PlayerModeController.Instance?.SetModalLock(this, false); }

        public void ShowResult(ParkingResult r, ParkingBay b, ParkingChallengeDef c, string news, bool assisted)
        {
            _again = c; _score.text = r.Score.ToString(); _grade.text = r.Grade; _news.text = news; Color col = r.Score >= 85 ? OurWorldUiKit.AccentTeal : r.Score >= 70 ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentCoral; _score.color = _grade.color = col;
            string s = T($"{b.Lot.Name} · {b.Label}\nHizalama %{r.Alignment * 100:0} ({r.AngleError:0.0}°)   ·   ortadan {r.SideError * 100:0} cm   ·   {(r.Inside ? "çizgilerin içinde" : "çizgi dışına taşıyor")}\nTemas {r.Collisions}   ·   yön değişimi {r.Corrections}   ·   süre {r.Seconds:0} sn\n",
                $"{b.Lot.Name} · {b.Label}\nAlignment {r.Alignment * 100:0}% ({r.AngleError:0.0}°)   ·   {r.SideError * 100:0} cm off centre   ·   {(r.Inside ? "inside the lines" : "over the lines")}\nContacts {r.Collisions}   ·   direction changes {r.Corrections}   ·   time {r.Seconds:0} s\n");
            foreach ((string tr, string en, float points) in r.Notes.OrderByDescending(n => n.points).Take(5)) s += $"\n−{points:0}  {(En ? en : tr)}";
            _notes.text = s; _retry.gameObject.SetActive(c != null); _replay.interactable = ParkingManager.Instance.CanReplay;
            _result.gameObject.SetActive(true); PlayerModeController.Instance?.SetModalLock(this, true);
            if (r.Score >= 95) GameFeelAudio.PlayMilestoneFanfare(); else GameFeelAudio.PlayUiClick();
        }

        private void Update()
        {
            ParkingManager m = ParkingManager.Instance;
            if (m == null) return;
            if (ResultOpen && Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)) HideResult();
            bool show = m.Car != null && m.Lot != null && m.Sensors != null && !ResultOpen && !m.Replaying && !SimPanel.AnyOpen && !ActivityHud.ShiftStrip && !MainMenuController.IsMenuActive && m.Car.SpeedKmh < 30f;
            if (_strip.gameObject.activeSelf != show) _strip.gameObject.SetActive(show);
            if (!show) return;
            ParkingSensors s = m.Sensors; ParkingSave d = ParkingManager.Save; bool back = s.Reversing, assist = m.Assist.Active;
            string gear = back ? "R" : m.Car.SpeedKmh < .5f ? "P" : "D"; ParkingBay b = m.Target;
            string text = $"<color=#{(back ? "FF7058" : "33D6BE")}>{gear}</color>   " + (b == null ? T("Boş yer ara", "Look for a free space") : (ParkingManager.Forbidden(b) && m.Challenge == null ? T("Bu yer sana kapalı ", "Not for you ") : T("Yer ", "Space ")) + b.Label + $"   {b.Width:0.0}×{b.Length:0.0} m") + (m.Challenge != null ? $"   ·   {m.Seconds:0}/{m.Challenge.seconds:0} {T("sn", "s")}" : "");
            if (text != _lastText) { _lastText = text; _line.text = text; }
            _sub.text = assist ? T(m.Assist.State == ParkingAssist.Phase.Planning ? "Asistan yolu hesaplıyor" : m.Assist.State == ParkingAssist.Phase.Waiting ? "Asistan bekliyor: yol dolu" : "Asistan sürüyor", m.Assist.State == ParkingAssist.Phase.Planning ? "Assistant is planning" : m.Assist.State == ParkingAssist.Phase.Waiting ? "Assistant waits: blocked" : "Assistant is driving") : m.Challenge != null ? m.Challenge.Name + T("  ·  el freniyle bitir", "  ·  finish with the handbrake") : m.Lot.Name + T("  ·  el freni parkı bitirir", "  ·  handbrake finishes");
            _assist.text = assist ? T("Asistanı durdur", "Stop assistant") : T("Park asistanı", "Park assist"); _finish.text = T("Parkı bitir", "Finish");
            for (int i = 0; i < 8; i++) { bool on = i < 4 ? d.frontSensors : d.rearSensors; float v = s.Metres[i]; _bars[i].color = !on ? new Color(0.122f, 0.306f, 0.451f, .4f) : v < .35f ? OurWorldUiKit.AccentRed : v < .8f ? OurWorldUiKit.AccentGold : v < ParkingSensors.Range - .05f ? OurWorldUiKit.AccentTeal : new Color(.35f, .4f, .48f, .7f); }
            _front.text = d.frontSensors && s.Front < ParkingSensors.Range - .05f ? $"{s.Front * 100:0}" : ""; _back.text = d.rearSensors && s.Rear < ParkingSensors.Range - .05f ? $"{s.Rear * 100:0}" : "";
            _rear.texture = s.RearView; _top.texture = s.TopView; float k = Time.unscaledDeltaTime * 5f;
            _rearFade.alpha = Mathf.MoveTowards(_rearFade.alpha, back && d.rearCamera ? 1f : 0f, k); _topFade.alpha = Mathf.MoveTowards(_topFade.alpha, d.topCamera ? 1f : 0f, k);
        }
    }

    /// <summary>Challenges, car parks, assistance settings, record and tickets.</summary>
    public sealed class ParkingPanel : SimPanel
    {
        protected override Color Awning => OurWorldUiKit.AccentSky;
        private static ParkingPanel _instance; public static ParkingPanel Instance => _instance;
        private string _lot;
        public static void Open(string lot = null, int tab = 0) { Ensure(ref _instance)._lot = lot; _instance.Show(lot != null && tab == 0 ? 1 : tab); }
        private static ParkingSave S => ParkingManager.Save;
        protected override string Title => T("Park", "Parking");
        protected override OurWorldIconId PanelIcon => OurWorldIconId.UiParking;
        protected override OurWorldIconId[] TabIcons => Icons;
        private static readonly OurWorldIconId[] Icons = { OurWorldIconId.UiTarget, OurWorldIconId.UiParking, OurWorldIconId.UiGps, OurWorldIconId.UiStats, OurWorldIconId.PoliceBadge };
        protected override string[] TabNames => En ? new[] { "Tests", "Car parks", "Assistance", "Record", "Tickets" } : new[] { "Sınavlar", "Otoparklar", "Yardımcılar", "Karne", "Cezalar" };
        protected override string Info { get { int l = ParkingCatalog.Level(S.xp), n = ParkingCatalog.NextXp(S.xp); return $"{Money:N0} ₺  ·  {T("park seviyesi", "parking level")} {l}  ·  {S.xp}{(n > 0 ? "/" + n : "")} XP  ·  {T("temassız seri", "clean streak")} {S.cleanStreak}"; } }

        protected override void Fill(int tab) { switch (tab) { case 0: Tests(); break; case 1: Lots(); break; case 2: Help(); break; case 3: Record(); break; default: Tickets(); break; } }

        private void Test(ParkingChallengeDef c)
        {
            int level = ParkingCatalog.Level(S.xp); ParkingBest b = S.best.Find(x => x.id == c.id); bool daily = c.id == "daily", today = !daily || S.dailyDay == ParkingManager.Day; int score = b != null && today ? b.score : 0; bool open = level >= c.Level;
            string how = c.Mode == ParkMode.Reverse ? T("geri geri", "reverse in") : c.Mode == ParkMode.Parallel ? T("paralel", "parallel") : c.Mode == ParkMode.Angle ? T("çapraz", "angled") : T("önden", "nose in");
            Row("Test_" + c.id, c.Name + (score > 0 ? $"  ·  {score}" : ""), $"{ParkingCatalog.Lot(c.lot).Name} · {how} · {c.seconds:0} {T("sn", "s")} · {(c.noCollision ? T("temassız · ", "no contact · ") : "")}{(c.car != "" ? T("eğitim aracı · ", "loan car · ") : "")}+{c.xp} XP, {c.reward} ₺" + (open ? "" : T($" · seviye {c.Level} gerekir", $" · needs level {c.Level}")), score >= 70, score >= 85 ? Teal : score >= 70 ? Gold : (Color?)null,
                new Act("TestGo_" + c.id, open ? T("Başla", "Start") : T("Kilitli", "Locked"), Gold, () => { if (ParkingManager.Instance.StartChallenge(c, out string why)) Close(); else Say(why, false); }, open));
        }

        private void Tests()
        {
            SimSpecialRow(OurWorldIapCatalog.SimParkingPilotId);
            if (ParkingManager.Instance.Challenge != null) Row("Running", T("Sınav sürüyor: ", "Test running: ") + ParkingManager.Instance.Challenge.Name, "", true, Gold, new Act("TestCancel", T("Bırak", "Give up"), Red, () => { ParkingManager.Instance.CancelChallenge(); MarkDirty(); }));
            Test(ParkingCatalog.Daily(ParkingManager.Day, ParkingCatalog.Level(S.xp)));
            foreach ((string tier, string tr, string en) in new[] { ("beginner", "Başlangıç", "Beginner"), ("intermediate", "Orta", "Intermediate"), ("advanced", "İleri", "Advanced"), ("expert", "Usta", "Expert") })
            { Header(T(tr, en)); foreach (ParkingChallengeDef c in ParkingCatalog.Config.challenges.Where(x => x.tier == tier)) Test(c); }
        }

        private void Lots()
        {
            ParkingManager m = ParkingManager.Instance;
            Row("Valet", T("Vale: aracını park ettir", "Attendant: have your car parked"), T("Aracın otopark girişindeyken görevli onu en yakın boş yere sürer.", "With your car at the entrance, the attendant drives it to the nearest free space."), false, Gold, new Act("ValetGo", ParkingCatalog.Config.valetFee + " ₺", Gold, () => { if (m.Valet(out string why)) Close(); else Say(why, false); }));
            Row("ValetJob", T("Vale olarak çalış", "Work as a valet"), T("Kuzey Plaza AVM girişindeki vale mesaisi", "The valet shift at the Kuzey Plaza Mall entrance"), false, null, new Act("ValetJobGo", T("Haritada göster", "Show on map"), Blue, () => { PhonePanelController.Instance?.SetCustomWaypoint(OurWorld.World.ValetParkingJob.StandPosition, T("Vale", "Valet")); Close(); }));
            foreach (ParkingLotDef def in ParkingCatalog.Config.lots.OrderBy(l => l.id == _lot ? 0 : 1))
            {
                ParkingLotDef l = def; int free = m.World.Bays.Count(b => b.Lot == l && !b.Occupied && !ParkingManager.Forbidden(b)); ParkingPass pass = S.passes.Find(p => p.lot == l.id && p.untilHour > ParkingManager.Now);
                string price = l.feePerHour > 0f ? $"{l.feePerHour:0} ₺/{T("saat", "h")}" : T("ücretsiz", "free");
                var acts = new System.Collections.Generic.List<Act> { new Act("LotMap_" + l.id, T("Yol tarifi", "Directions"), Blue, () => { PhonePanelController.Instance?.SetCustomWaypoint(l.World(l.promptX, l.promptZ), l.Name); Close(); }) };
                if (l.passPerDay > 0f) acts.Add(new Act("LotPass_" + l.id, T("Günlük abone ", "Day pass ") + $"{l.passPerDay:0} ₺", Gold, () => { bool ok = m.BuyPass(l, false); Say(ok ? T("Abonelik 24 saat uzadı", "Pass extended by 24 hours") : T("Paran yetmiyor", "Not enough money"), ok); }));
                if (l.rentPerDay > 0f) acts.Add(new Act("LotRent_" + l.id, T("A1 kirala ", "Rent A1 ") + $"{l.rentPerDay:0} ₺", Gold, () => { bool ok = m.BuyPass(l, true); Say(ok ? T("A1 bir gün senin", "A1 is yours for a day") : T("Paran yetmiyor", "Not enough money"), ok); }));
                Row("Lot_" + l.id, l.Name, $"{price}{(m.World.Live == l ? T($" · {free} boş yer", $" · {free} free") : "")}{(pass != null ? T($" · abonelik {pass.untilHour - ParkingManager.Now:0} saat", $" · pass {pass.untilHour - ParkingManager.Now:0} h") : "")} · {l.Note}", l.id == _lot, pass != null ? Teal : (Color?)null, acts.ToArray());
            }
        }

        private void Toggle(string id, string tr, string en, string dTr, string dEn, bool on, Action flip) => Row(id, T(tr, en), T(dTr, dEn), on, on ? Teal : (Color?)null, new Act(id + "Btn", on ? T("Açık", "On") : T("Kapalı", "Off"), on ? Teal : Blue, () => { flip(); SaveManager.Instance.Save(); MarkDirty(); }));

        private void Help()
        {
            SimSpecialRow(OurWorldIapCatalog.SimParkingPilotId);
            Toggle("FrontSensors", "Ön park sensörü", "Front sensors", "Dört ön sensör, 1,8 metreye kadar", "Four sensors in front, up to 1.8 m", S.frontSensors, () => S.frontSensors = !S.frontSensors);
            Toggle("RearSensors", "Arka park sensörü", "Rear sensors", "Dört arka sensör, 1,8 metreye kadar", "Four sensors at the back, up to 1.8 m", S.rearSensors, () => S.rearSensors = !S.rearSensors);
            Toggle("Beeps", "Uyarı sesi", "Warning tone", "Yaklaştıkça sıklaşır ve incelir", "Faster and higher as you get closer", S.beeps, () => S.beeps = !S.beeps);
            Toggle("RearCamera", "Geri görüş kamerası", "Rear camera", "Geri viteste kendiliğinden açılır", "Opens by itself in reverse", S.rearCamera, () => S.rearCamera = !S.rearCamera);
            Toggle("TopCamera", "Kuş bakışı kamera", "Top-down camera", "Aracı ve çevresini yukarıdan gösterir", "Shows the car and its surroundings from above", S.topCamera, () => S.topCamera = !S.topCamera);
            Toggle("Guides", "Yol çizgileri", "Path lines", "Direksiyona göre lastik izi ve mesafe çizgileri", "Wheel path for the present steering, with distance bars", S.guides, () => S.guides = !S.guides);
            Paragraph(T("Park asistanı otoparkta sürerken üstteki düğmeyle açılır. Direksiyonu, gazı ve freni kendisi kullanır; asistanla yapılan park XP kazandırmaz.", "Start the park assistant with the button on top while driving in a car park. It steers, accelerates and brakes by itself; parking with it earns no XP."), 60);
        }

        private void Record()
        {
            foreach (ParkingAchievementDef a in ParkingCatalog.Config.achievements) { int v = ParkingProgress.Stat(S, a.stat); bool done = S.achievements.Contains(a.id); Bar("Ach_" + a.id, a.Name, Mathf.Clamp01(v / (float)a.need), done ? T("tamam", "done") : $"{Mathf.Min(v, a.need)}/{a.need}", done ? Teal : Gold); }
            Header(T("Son parklar", "Recent parks"));
            if (S.history.Count == 0) Paragraph(T("Henüz park yok.", "Nothing yet."), 40);
            foreach (ParkingRecord r in S.history) Row("Hist", $"{r.score}  ·  {r.place}", T($"{r.day}. gün · {r.seconds:0} sn · {r.collisions} temas · {r.corrections} yön değişimi{(r.assisted ? " · asistan" : "")}", $"Day {r.day} · {r.seconds:0} s · {r.collisions} contacts · {r.corrections} direction changes{(r.assisted ? " · assistant" : "")}"), false, r.score >= 85 ? Teal : r.score >= 70 ? Gold : OurWorldUiKit.AccentCoral);
        }

        private void Tickets()
        {
            if (S.tickets.Count == 0) Paragraph(T("Ödenmemiş cezan yok.", "No unpaid tickets."), 44);
            foreach (ParkingTicket t in S.tickets.ToArray())
            {
                ParkingTicket x = t; int due = ParkingManager.TicketNow(x, ParkingManager.Day);
                Row("Ticket", En ? x.reasonEn : x.reasonTr, T($"{x.day}. gün · iki günden sonra her gün %25 artar, en çok iki katı", $"Day {x.day} · grows 25% a day after two days, at most double"), false, OurWorldUiKit.AccentCoral, new Act("TicketPay", $"{T("Öde", "Pay")} {due} ₺", Gold, () => { bool ok = SaveManager.Instance.TrySpend(due); if (ok) { S.tickets.Remove(x); SaveManager.Instance.Save(); } Say(ok ? T("Ceza ödendi", "Ticket paid") : T("Paran yetmiyor", "Not enough money"), ok); MarkDirty(); }));
            }
            if (S.stayFrom >= 0f && !string.IsNullOrEmpty(S.stayLot)) { ParkingLotDef l = ParkingCatalog.Lot(S.stayLot); Row("StayNow", T("Aracın park halinde: ", "Your car is parked: ") + l.Name, T($"{ParkingManager.Now - S.stayFrom:0.0} saat · şu an {ParkingManager.Due(l, ParkingManager.Now - S.stayFrom, ParkingManager.HasPass(l.id))} ₺", $"{ParkingManager.Now - S.stayFrom:0.0} h · {ParkingManager.Due(l, ParkingManager.Now - S.stayFrom, ParkingManager.HasPass(l.id))} ₺ so far"), true, Teal); }
        }
    }
}
