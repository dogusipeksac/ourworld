using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Non-blocking end-of-game Basketball Box Score card (PTS, FG%, 3P%, FT%, REB, AST, STL, PF, EFF, Payout/XP).
    /// Matches FootballMatchSummaryOverlay style so the player can immediately tap Primary for Rematch or Exit.
    /// </summary>
    public sealed class BasketballBoxScoreOverlay
    {
        private GameObject _canvasObj;
        private GameObject _cardObj;
        private Text _headerTxt;
        private Text _scoreTxt;
        private Text _playerLineTxt;
        private Text _teamBoxTxt;
        private Text _effTxt;
        private Text _rewardTxt;

        public bool IsVisible => _cardObj != null && _cardObj.activeSelf;

        public void Show(in BasketballBoxScore box, BasketballDifficultyProfile diff, bool isEn)
        {
            EnsureBuilt();
            if (_cardObj == null) return;

            string resultWord = box.PlayerWon
                ? (isEn ? "VICTORY" : "GALİBİYET")
                : (isEn ? "DEFEAT" : "MAĞLUBİYET");
            Color resultColor = box.PlayerWon
                ? new Color(0.24f, 0.94f, 0.56f)
                : new Color(0.96f, 0.42f, 0.34f);

            string tierName = isEn ? diff.TierLabelEn : diff.TierLabelTr;
            string clubName = isEn ? diff.ClubNameEn : diff.ClubNameTr;
            string otSuffix = box.QuartersPlayed > 4 ? (isEn ? " (OT)" : " (UZT)") : string.Empty;

            _headerTxt.text = $"🏀 {resultWord}{otSuffix}  ·  {tierName} (vs {clubName})";
            _headerTxt.color = resultColor;

            string youLbl = isEn ? "GOLD (YOU)" : "SARI (SEN)";
            string oppLbl = isEn ? "NAVY (RIVAL)" : "LACİVERT (RAKİP)";
            _scoreTxt.text = $"{youLbl}   {box.GoldScore}  -  {box.NavyScore}   {oppLbl}";

            BasketballPlayerLine p = box.PlayerLine;
            BasketballPlayerLine m = box.GoldMateLine;
            if (isEn)
            {
                _playerLineTxt.text =
                    $"YOUR BOX SCORE:  {p.Points} PTS  ·  FG {p.Fgm}/{p.Fga} ({p.FgPct}%)  ·  3P {p.ThreePm}/{p.ThreePa} ({p.ThreePct}%)  ·  FT {p.Ftm}/{p.Fta}\n" +
                    $"REB: {p.Rebounds} (O:{p.OffRebounds}/D:{p.DefRebounds})  ·  AST: {p.Assists}  ·  STL: {p.Steals}  ·  PF: {p.Fouls}  ·  TO: {p.Turnovers}\n" +
                    $"TEAMMATE:  {m.Points} PTS  ·  FG {m.Fgm}/{m.Fga}  ·  REB {m.Rebounds}  ·  AST {m.Assists}  ·  STL {m.Steals}";

                _teamBoxTxt.text =
                    $"TEAM FG%:  Gold {box.GoldFgPct}% ({box.GoldFgm}/{box.GoldFga})  -  Navy {box.NavyFgPct}% ({box.NavyFgm}/{box.NavyFga})\n" +
                    $"TEAM 3P%:  Gold {box.Gold3pPct}% ({box.Gold3pm}/{box.Gold3pa})  -  Navy {box.Navy3pPct}% ({box.Navy3pm}/{box.Navy3pa})\n" +
                    $"TEAM REB / AST / STL:  {box.GoldRebounds}/{box.GoldAssists}/{box.GoldSteals}  -  {box.NavyRebounds}/{box.NavyAssists}/{box.NavySteals}   ·   24s Viol: {box.GoldShotClockViolations}-{box.NavyShotClockViolations}";

                _effTxt.text = $"EFFICIENCY (EFF):  {box.PlayerEfficiency:0.0}   ·   MATCH RATING:  {box.PlayerRating:0.0} / 10";
                _rewardTxt.text = $"Career Payout: +{box.CareerPayoutTl} ₺   ·   +{box.CareerXpEarned} XP   |   Tap Primary to Rematch";
            }
            else
            {
                _playerLineTxt.text =
                    $"SENİN İSTATİSTİKLERİN:  {p.Points} SAYI  ·  ŞUT {p.Fgm}/{p.Fga} (%{p.FgPct})  ·  3'LÜK {p.ThreePm}/{p.ThreePa} (%{p.ThreePct})  ·  SA {p.Ftm}/{p.Fta}\n" +
                    $"RİB: {p.Rebounds} (H:{p.OffRebounds}/S:{p.DefRebounds})  ·  ASİST: {p.Assists}  ·  T.ÇALMA: {p.Steals}  ·  FAUL: {p.Fouls}  ·  TK: {p.Turnovers}\n" +
                    $"TAKIM ARKADAŞIN:  {m.Points} SAYI  ·  ŞUT {m.Fgm}/{m.Fga}  ·  RİB {m.Rebounds}  ·  ASİST {m.Assists}  ·  T.ÇALMA {m.Steals}";

                _teamBoxTxt.text =
                    $"TAKIM ŞUT %:  Sarı %{box.GoldFgPct} ({box.GoldFgm}/{box.GoldFga})  -  Lacivert %{box.NavyFgPct} ({box.NavyFgm}/{box.NavyFga})\n" +
                    $"TAKIM 3'LÜK %:  Sarı %{box.Gold3pPct} ({box.Gold3pm}/{box.Gold3pa})  -  Lacivert %{box.Navy3pPct} ({box.Navy3pm}/{box.Navy3pa})\n" +
                    $"RİB / ASİST / T.ÇALMA:  {box.GoldRebounds}/{box.GoldAssists}/{box.GoldSteals}  -  {box.NavyRebounds}/{box.NavyAssists}/{box.NavySteals}   ·   24sn İhlal: {box.GoldShotClockViolations}-{box.NavyShotClockViolations}";

                _effTxt.text = $"VERİMLİLİK (EFF):  {box.PlayerEfficiency:0.0}   ·   MAÇ PUANI:  {box.PlayerRating:0.0} / 10";
                _rewardTxt.text = $"Kariyer Primi: +{box.CareerPayoutTl} ₺   ·   +{box.CareerXpEarned} XP   |   Tekrar için Şut Tuşu";
            }

            _effTxt.color = box.PlayerRating >= 8.0f
                ? new Color(1.0f, 0.84f, 0.24f)
                : (box.PlayerRating >= 6.5f ? new Color(0.32f, 0.94f, 0.72f) : new Color(0.95f, 0.62f, 0.32f));

            _cardObj.SetActive(true);
            if (_canvasObj != null) _canvasObj.SetActive(true);
        }

        public void Hide()
        {
            if (_cardObj != null) _cardObj.SetActive(false);
            if (_canvasObj != null) _canvasObj.SetActive(false);
        }

        public void Destroy()
        {
            if (_canvasObj != null)
            {
                Object.Destroy(_canvasObj);
                _canvasObj = null;
                _cardObj = null;
            }
        }

        private void EnsureBuilt()
        {
            if (_canvasObj != null) return;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 20);

            _canvasObj = new GameObject("Basketball_BoxScoreCanvas");
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 140;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _cardObj = new GameObject("BoxScoreCard", typeof(RectTransform), typeof(Image));
            _cardObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = (RectTransform)_cardObj.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(1040f, 430f);

            Image bg = _cardObj.GetComponent<Image>();
            bg.color = new Color(0.065f, 0.088f, 0.145f, 0.94f);
            bg.raycastTarget = false;

            _headerTxt = MakeText("Header", _cardObj.transform, font, new Vector2(0f, 174f), new Vector2(980f, 38f), 25, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _scoreTxt = MakeText("Score", _cardObj.transform, font, new Vector2(0f, 126f), new Vector2(980f, 46f), 34, FontStyle.Bold, new Color(1.0f, 0.92f, 0.68f), TextAnchor.MiddleCenter);
            _playerLineTxt = MakeText("PlayerBox", _cardObj.transform, font, new Vector2(0f, 42f), new Vector2(980f, 96f), 18, FontStyle.Bold, new Color(0.95f, 0.98f, 1.0f), TextAnchor.MiddleLeft);
            _teamBoxTxt = MakeText("TeamBox", _cardObj.transform, font, new Vector2(0f, -54f), new Vector2(980f, 88f), 17, FontStyle.Normal, new Color(0.84f, 0.91f, 0.98f), TextAnchor.MiddleLeft);
            _effTxt = MakeText("Efficiency", _cardObj.transform, font, new Vector2(0f, -124f), new Vector2(980f, 36f), 24, FontStyle.Bold, new Color(1.0f, 0.84f, 0.24f), TextAnchor.MiddleCenter);
            _rewardTxt = MakeText("Reward", _cardObj.transform, font, new Vector2(0f, -168f), new Vector2(980f, 34f), 20, FontStyle.Bold, new Color(0.32f, 0.92f, 0.72f), TextAnchor.MiddleCenter);

            _cardObj.SetActive(false);
            _canvasObj.SetActive(false);
        }

        private static Text MakeText(string name, Transform parent, Font font, Vector2 pos, Vector2 size, int fontSize, FontStyle style, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
    }
}
