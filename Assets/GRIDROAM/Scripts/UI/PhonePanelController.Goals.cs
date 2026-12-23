using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// "Büyük Hedefler" phone sheet: net worth header, the goals ladder with progress bars / rewards, and the
    /// "Mahalle Yatırımları" shop (big permanent upgrades). Opened from the map bar or the HUD next-goal card.
    /// </summary>
    public partial class PhonePanelController
    {
        private GameObject _goalsSheet;
        private Text _goalsTitle;
        private Text _goalsNetWorth;
        private RectTransform _goalsContent;
        private ScrollRect _goalsScroll;
        private Text _goalsBtnLabel;

        /// <summary>Called from BuildActivityLayer: adds the "★ Hedefler" pill to the map bar and builds the sheet.</summary>
        private void BuildGoalsUi(Transform mapBar)
        {
            if (mapBar != null)
            {
                OurWorldUiKit.CreatePillButton("Btn_Goals", mapBar, "Hedefler", 20,
                    OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _goalsBtnLabel, () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        OpenGoalsSheet();
                    });
            }

            _goalsSheet = new GameObject("GoalsSheet", typeof(RectTransform), typeof(Image));
            _goalsSheet.transform.SetParent(panelRoot.transform, false);
            Place((RectTransform)_goalsSheet.transform, Vector2.zero, Vector2.one, new Vector2(24f, 24f), new Vector2(-24f, -24f));
            Image bg = _goalsSheet.GetComponent<Image>();
            bg.sprite = OurWorldUiKit.CardSprite;
            bg.type = Image.Type.Sliced;
            Color solid = OurWorldUiKit.CardBg; solid.a = 1f; bg.color = solid;

            _goalsTitle = OurWorldUiKit.CreateText("Title", _goalsSheet.transform, "", 30, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft);
            Place(_goalsTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -64f), new Vector2(-180f, -12f));
            _goalsNetWorth = OurWorldUiKit.CreateText("NetWorth", _goalsSheet.transform, "", 17, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            Place(_goalsNetWorth.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -100f), new Vector2(-24f, -66f));

            Button close = OurWorldUiKit.CreatePillButton("Close", _goalsSheet.transform, "✕", 24, OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () =>
            {
                GameFeelAudio.PlayUiClick();
                _goalsSheet.SetActive(false);
            });
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-78f, -68f), new Vector2(-18f, -12f));

            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_goalsSheet.transform, false);
            Place((RectTransform)scrollGo.transform, Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -108f));
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.18f);
            _goalsScroll = scrollGo.GetComponent<ScrollRect>();
            _goalsScroll.horizontal = false;
            _goalsScroll.scrollSensitivity = 30f;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollGo.transform, false);
            _goalsContent = (RectTransform)content.transform;
            _goalsContent.anchorMin = new Vector2(0f, 1f);
            _goalsContent.anchorMax = new Vector2(1f, 1f);
            _goalsContent.pivot = new Vector2(0.5f, 1f);
            _goalsContent.offsetMin = _goalsContent.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlWidth = vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _goalsScroll.content = _goalsContent;
            _goalsScroll.viewport = (RectTransform)scrollGo.transform;

            _goalsSheet.SetActive(false);
        }

        /// <summary>Opens the phone (if needed) directly on the goals sheet.</summary>
        public void OpenGoalsSheet()
        {
            if (_goalsSheet == null) return;
            if (!IsOpen) Open();
            if (_activitySheet != null) _activitySheet.SetActive(false);
            _goalsSheet.SetActive(true);
            _goalsSheet.transform.SetAsLastSibling();
            RebuildGoalsList();
            if (_goalsScroll != null) _goalsScroll.verticalNormalizedPosition = 1f;
            AnalyticsService.LogEvent("goals_sheet_open", ("goals_done", ProgressionGoals.ClaimedCount()), ("net_worth", ProgressionGoals.NetWorth()));
        }

        private void RefreshGoalsTexts()
        {
            bool en = LocalizationService.IsEnglish;
            if (_goalsBtnLabel != null) _goalsBtnLabel.text = en ? "Goals" : "Hedefler";
            if (_goalsTitle != null) _goalsTitle.text = en ? "Big Goals" : "Büyük Hedefler";
            if (_goalsSheet != null && _goalsSheet.activeSelf) RebuildGoalsList();
        }

        private void RebuildGoalsList()
        {
            if (_goalsContent == null) return;
            for (int i = _goalsContent.childCount - 1; i >= 0; i--) Destroy(_goalsContent.GetChild(i).gameObject);
            bool en = LocalizationService.IsEnglish;

            int nw = ProgressionGoals.NetWorth();
            int hourly = PlayerBusinessEmpireManager.GetTotalHourlyPassiveIncome();
            if (_goalsNetWorth != null)
                _goalsNetWorth.text = en
                    ? $"Net worth: {nw:N0} ₺   ·   Goals {ProgressionGoals.ClaimedCount()}/{ProgressionGoals.Goals.Count}   ·   Business income {hourly} ₺/h"
                    : $"Toplam servet: {nw:N0} ₺   ·   Hedef {ProgressionGoals.ClaimedCount()}/{ProgressionGoals.Goals.Count}   ·   İşletme geliri {hourly} ₺/saat";

            SectionHeader(en ? "GOALS" : "HEDEFLER");
            ProgressionGoals.GoalDef next = ProgressionGoals.NextGoal();
            foreach (ProgressionGoals.GoalDef g in ProgressionGoals.Goals)
            {
                bool done = ProgressionGoals.IsClaimed(g);
                bool isNext = g == next;
                float p = done ? 1f : ProgressionGoals.Progress01(g);
                GameObject row = Row("Goal_" + g.Id, 88f, isNext ? new Color(0.20f, 0.17f, 0.08f, 1f) : OurWorldUiKit.SurfaceBg);

                RowIcon(row.transform, done ? OurWorldIconId.UiCheck : GoalIcon(g.Name), done ? OurWorldUiKit.AccentGreen : isNext ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentSky, 72f);
                Text name = OurWorldUiKit.CreateText("Name", row.transform, UiArt.Clean(g.Name), 21, FontStyle.Bold,
                    done ? OurWorldUiKit.AccentTeal : (isNext ? OurWorldUiKit.AccentGold : OurWorldUiKit.TextPrimary), TextAnchor.MiddleLeft);
                Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(96f, 0f), new Vector2(-170f, -8f));

                int cur = Mathf.Min(g.Current(), g.Target);
                string val = done ? (en ? "Completed" : "Tamamlandı") : $"{ProgressionGoals.FormatValue(g, cur)} / {ProgressionGoals.FormatValue(g, g.Target)}";
                Text info = OurWorldUiKit.CreateText("Info", row.transform, val, 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleRight);
                Place(info.rectTransform, new Vector2(0.55f, 0f), new Vector2(1f, 0.5f), new Vector2(0f, 4f), new Vector2(-170f, 0f));

                Bar(row.transform, p, done ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentGold, new Vector2(0f, 0f), new Vector2(0.55f, 0.5f), new Vector2(96f, 18f), new Vector2(-8f, -12f));

                string rw = g.Reward > 0 ? $"+{g.Reward:N0} ₺" : (en ? "Trophy" : "Kupa");
                Text reward = OurWorldUiKit.CreateText("Reward", row.transform, rw, 22, FontStyle.Bold, done ? OurWorldUiKit.TextSecondary : OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
                Place(reward.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-160f, 0f), new Vector2(-12f, 0f));
            }

            SectionHeader(en ? "INVESTMENTS" : "YATIRIMLAR");
            int money = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0;
            foreach (ProgressionGoals.InvestmentDef inv in ProgressionGoals.Investments)
            {
                ProgressionGoals.InvestmentDef def = inv;
                bool owned = ProgressionGoals.OwnsInvestment(def.Id);
                GameObject row = Row("Inv_" + def.Id, 96f, OurWorldUiKit.SurfaceBg);
                RowIcon(row.transform, GoalIcon(def.NameTr), owned ? OurWorldUiKit.AccentGreen : OurWorldUiKit.AccentGold, 80f);
                Text name = OurWorldUiKit.CreateText("Name", row.transform, UiArt.Clean(en ? def.NameEn : def.NameTr), 22, FontStyle.Bold,
                    owned ? OurWorldUiKit.AccentTeal : OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(104f, 0f), new Vector2(-190f, -10f));
                Text desc = OurWorldUiKit.CreateText("Desc", row.transform, en ? def.DescEn : def.DescTr, 17, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
                Place(desc.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(104f, 10f), new Vector2(-190f, 0f));

                if (owned)
                {
                    Text o = OurWorldUiKit.CreateText("Owned", row.transform, en ? "Owned" : "Sahipsin", 17, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleCenter);
                    Place(o.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-180f, 0f), new Vector2(-14f, 0f));
                }
                else
                {
                    bool afford = money >= def.Cost;
                    Button buy = OurWorldUiKit.CreatePillButton("Buy", row.transform, $"{def.Cost:N0} ₺", 17,
                        afford ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceSoft, afford ? OurWorldUiKit.InkDark : OurWorldUiKit.TextSecondary,
                        afford ? Color.clear : OurWorldUiKit.BorderSubtle, out _, () =>
                        {
                            GameFeelAudio.PlayUiClick();
                            ProgressionGoals.TryBuyInvestment(def, out string msg);
                            PlayerModeController.Instance?.RaiseStatusMessage(msg);
                            RebuildGoalsList();
                        });
                    Place((RectTransform)buy.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-176f, -30f), new Vector2(-14f, 30f));
                }
            }
        }

        private static OurWorldIconId GoalIcon(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("servet") || n.Contains("wealth") || n.Contains("₺")) return OurWorldIconId.UiCoins;
            if (n.Contains("araba") || n.Contains("car") || n.Contains("galeri")) return OurWorldIconId.CarSedan;
            if (n.Contains("mülk") || n.Contains("propert") || n.Contains("ev")) return OurWorldIconId.RealEstateVilla;
            if (n.Contains("işletme") || n.Contains("business")) return OurWorldIconId.BusinessShop;
            OurWorldIconId r = OurWorldItemIcons.ResolveIconIdForText(name);
            return r != OurWorldIconId.GenericBag ? r : OurWorldIconId.TrophyStar;
        }

        private void SectionHeader(string label)
        {
            GameObject h = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement));
            h.transform.SetParent(_goalsContent, false);
            h.GetComponent<LayoutElement>().preferredHeight = 34f;
            Text t = OurWorldUiKit.CreateText("Label", h.transform, label, 16, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.LowerLeft);
            Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(0f, 0f));
        }

        private GameObject Row(string name, float height, Color color)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(_goalsContent, false);
            Image rbg = row.GetComponent<Image>();
            rbg.sprite = OurWorldUiKit.SubCardSprite;
            rbg.type = Image.Type.Sliced;
            rbg.color = color;
            row.GetComponent<LayoutElement>().preferredHeight = height;
            return row;
        }

        private static void Bar(Transform parent, float p, Color col, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(parent, false);
            Image ti = track.GetComponent<Image>();
            ti.sprite = OurWorldUiKit.PillSprite;
            ti.type = Image.Type.Sliced;
            ti.color = new Color(1f, 1f, 1f, 0.10f);
            Place((RectTransform)track.transform, aMin, aMax, offMin, offMax);
            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            Image fi = fill.GetComponent<Image>();
            fi.sprite = OurWorldUiKit.PillSprite;
            fi.type = Image.Type.Sliced;
            fi.color = col;
            Place((RectTransform)fill.transform, Vector2.zero, new Vector2(Mathf.Clamp(p, 0.03f, 1f), 1f), Vector2.zero, Vector2.zero);
        }
    }
}
