using OurWorld.Core;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Lightweight, non-blocking full-time match statistics card shown at the end of a football match.
    /// Does not modal-lock so the player can tap Rematch or Exit immediately.
    /// </summary>
    public sealed class FootballMatchSummaryOverlay
    {
        private GameObject _canvasObj;
        private GameObject _cardObj;
        private Text _headerTxt;
        private Text _scoreTxt;
        private Text _statsLeftTxt;
        private Text _statsRightTxt;
        private Text _ratingTxt;
        private Text _rewardTxt;

        public bool IsVisible => _cardObj != null && _cardObj.activeSelf;

        public void Show(in FootballMatchStats stats, FootballDifficultyProfile diff, bool isEn)
        {
            EnsureBuilt();
            if (_cardObj == null) return;

            string resultWord = stats.Outcome switch
            {
                FootballMatchOutcome.Win => isEn ? "VICTORY" : "GALİBİYET",
                FootballMatchOutcome.Draw => isEn ? "DRAW" : "BERABERLİK",
                _ => isEn ? "DEFEAT" : "MAĞLUBİYET"
            };
            Color resultColor = stats.Outcome switch
            {
                FootballMatchOutcome.Win => new Color(0.24f, 0.94f, 0.56f),
                FootballMatchOutcome.Draw => new Color(0.98f, 0.84f, 0.30f),
                _ => new Color(0.96f, 0.40f, 0.36f)
            };

            string tierName = isEn ? diff.TierLabelEn : diff.TierLabelTr;
            string clubName = isEn ? diff.ClubNameEn : diff.ClubNameTr;

            _headerTxt.text = $"{resultWord}  ·  {tierName} (vs {clubName})";
            _headerTxt.color = resultColor;

            string youLbl = isEn ? "YOU (RED)" : "SEN (KIRMIZI)";
            string oppLbl = isEn ? "RIVAL (BLUE)" : "RAKİP (MAVİ)";
            _scoreTxt.text = $"{youLbl}   {stats.RedScore}  -  {stats.BlueScore}   {oppLbl}";

            if (isEn)
            {
                _statsLeftTxt.text =
                    $"Possession:  {stats.RedPossessionPct}%  -  {stats.BluePossessionPct}%\n" +
                    $"Shots (On Target):  {stats.RedShots} ({stats.RedShotsOnTarget})  -  {stats.BlueShots} ({stats.BlueShotsOnTarget})\n" +
                    $"Pass Accuracy:  {stats.RedPassAccuracyPct}% ({stats.RedPassesCompleted}/{stats.RedPassesAttempted})  -  {stats.BluePassAccuracyPct}%";
                _statsRightTxt.text =
                    $"Your Goals / Assists:  {stats.PlayerGoals} / {stats.PlayerAssists}\n" +
                    $"Tackles Won:  {stats.PlayerTacklesWon}   ·   Peak Shot/Speed: {Mathf.RoundToInt(stats.PeakShotKmh)} / {Mathf.RoundToInt(stats.PeakSpeedKmh)} km/h\n" +
                    $"Your Shots On Target:  {stats.PlayerShotsOnTarget}   ·   Cage Pitch · Non-Stop Flow";
                _ratingTxt.text = $"PLAYER RATING:  {stats.PlayerRating:0.0} / 10";
                _rewardTxt.text = $"Career Payout: +{stats.CareerPayoutTl} ₺   ·   +{stats.CareerXpEarned} XP   |   Tap Primary to Rematch";
            }
            else
            {
                _statsLeftTxt.text =
                    $"Topa Sahip Olma:  %{stats.RedPossessionPct}  -  %{stats.BluePossessionPct}\n" +
                    $"Şut (İsabetli):  {stats.RedShots} ({stats.RedShotsOnTarget})  -  {stats.BlueShots} ({stats.BlueShotsOnTarget})\n" +
                    $"Pas İsabeti:  %{stats.RedPassAccuracyPct} ({stats.RedPassesCompleted}/{stats.RedPassesAttempted})  -  %{stats.BluePassAccuracyPct}";
                _statsRightTxt.text =
                    $"Gol / Asist:  {stats.PlayerGoals} / {stats.PlayerAssists}\n" +
                    $"Top Kapma:  {stats.PlayerTacklesWon}   ·   En Sert Şut/Hız: {Mathf.RoundToInt(stats.PeakShotKmh)} / {Mathf.RoundToInt(stats.PeakSpeedKmh)} km/s\n" +
                    $"İsabetli Şutun:  {stats.PlayerShotsOnTarget}   ·   Halı Saha · Kesintisiz Akış";
                _ratingTxt.text = $"MAÇ PUANIN:  {stats.PlayerRating:0.0} / 10";
                _rewardTxt.text = $"Kariyer Primi: +{stats.CareerPayoutTl} ₺   ·   +{stats.CareerXpEarned} XP   |   Tekrar için Vur";
            }

            _ratingTxt.color = stats.PlayerRating >= 8.0f
                ? new Color(1.0f, 0.84f, 0.24f)
                : (stats.PlayerRating >= 6.5f ? new Color(0.32f, 0.94f, 0.72f) : new Color(0.95f, 0.62f, 0.32f));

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

            _canvasObj = new GameObject("Football_MatchSummaryCanvas");
            Canvas c = _canvasObj.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 140;
            CanvasScaler cs = _canvasObj.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _cardObj = new GameObject("SummaryCard", typeof(RectTransform), typeof(Image));
            _cardObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = (RectTransform)_cardObj.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -20f);
            rt.sizeDelta = new Vector2(960f, 360f);

            Image bg = _cardObj.GetComponent<Image>();
            bg.color = new Color(0.055f, 0.095f, 0.145f, 0.92f);
            bg.raycastTarget = false;

            _headerTxt = MakeText("Header", _cardObj.transform, font, new Vector2(0f, 134f), new Vector2(900f, 40f), 26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _scoreTxt = MakeText("Score", _cardObj.transform, font, new Vector2(0f, 84f), new Vector2(900f, 48f), 34, FontStyle.Bold, new Color(0.98f, 0.96f, 0.88f), TextAnchor.MiddleCenter);
            _statsLeftTxt = MakeText("StatsLeft", _cardObj.transform, font, new Vector2(-225f, -6f), new Vector2(430f, 118f), 19, FontStyle.Normal, new Color(0.88f, 0.94f, 0.98f), TextAnchor.MiddleLeft);
            _statsRightTxt = MakeText("StatsRight", _cardObj.transform, font, new Vector2(225f, -6f), new Vector2(430f, 118f), 19, FontStyle.Normal, new Color(0.88f, 0.94f, 0.98f), TextAnchor.MiddleLeft);
            _ratingTxt = MakeText("Rating", _cardObj.transform, font, new Vector2(0f, -94f), new Vector2(900f, 38f), 26, FontStyle.Bold, new Color(1.0f, 0.84f, 0.24f), TextAnchor.MiddleCenter);
            _rewardTxt = MakeText("Reward", _cardObj.transform, font, new Vector2(0f, -138f), new Vector2(900f, 34f), 20, FontStyle.Bold, new Color(0.32f, 0.92f, 0.72f), TextAnchor.MiddleCenter);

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
