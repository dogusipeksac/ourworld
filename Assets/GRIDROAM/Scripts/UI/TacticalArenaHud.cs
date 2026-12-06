using System.Collections.Generic;
using System.Text;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Flagship CS:GO-style 4v4 Tactical Arena HUD:
    /// - Top 4v4 scorebar + live team pips + pulsing C4 countdown
    /// - Live corner Tactical Radar + Zone Callout + Ally Radio Feed
    /// - Dynamic crosshair + Sniper 8x Scope + Hitmarker + Directional Damage Arc + Kill Streak Banner
    /// - Utility Belt (HE / Smoke / Flash + FPS/TPS + Crouch + Jump)
    /// - 11-item CS Buy Menu (6 Weapons + Armor + 3 Grenades + Auto-Buy + Ready)
    /// - Teammate Spectator bar, TAB 8-player scoreboard & Match Over board.
    /// </summary>
    public sealed class TacticalArenaHud : MonoBehaviour
    {
        public static TacticalArenaHud Instance { get; private set; }

        private TacticalArenaMatch _match;
        private Font _font;
        private GameObject _root;

        // Top 4v4 scorebar
        private Text _blueScoreTxt;
        private Text _redScoreTxt;
        private Text _timerTxt;
        private Text _roundSubTxt;
        private Image _timerBg;
        private readonly Text[] _bluePips = new Text[4];
        private readonly Text[] _redPips = new Text[4];
        private Text _banner;
        private Text _streakTxt;
        private Text _radioTxt;
        private Text _zoneTxt;

        // Crosshair, Sniper Scope, Hitmarker, Damage Flash & Directional Arc
        private GameObject _crosshairRoot;
        private RectTransform _chTop, _chBottom, _chLeft, _chRight;
        private readonly Image[] _chImgs = new Image[5];
        private float _smoothedChGap = 10f;
        private GameObject _reloadBarRoot;
        private Image _reloadBarFill;
        private GameObject _scopeRoot;
        private Text _hitmarker;
        private float _hitMaxDur = 0.16f;
        private Image _damageFlash;
        private RectTransform _damageArcPivot;
        private Image _damageArcImg;

        // Vitals, Ammo, Feed
        private Text _vitals;
        private Text _ammo;
        private Image _activeWeaponIcon;
        private Image _btnWeaponIcon;
        private Text _feed;

        // Tactical Radar (62x52m -> 208x174px)
        private const float RadarW = 208f;
        private const float RadarH = 174f;
        private RectTransform _radarPlayerDot;
        private RectTransform _radarBombDot;
        private readonly List<Image> _radarBotDots = new List<Image>(8);

        // Objective Progress Bar (Plant / Defuse)
        private GameObject _objBarRoot;
        private Image _objBarFill;
        private Text _objBarLabel;

        // Spectator Bar
        private GameObject _specRoot;
        private Text _specLabel;
        private Text _specSpeedBtnLabel;

        // Right-Side & Utility Action Buttons
        private Button _buyToggleBtn;
        private Button _readyBtn;
        private Button _plantBtn;
        private Text _plantBtnLabel;
        private Text _camToggleLabel;
        private Text _crouchBtnLabel;
        private Image _crouchBtnBg;
        private readonly Text[] _nadeBtnLabels = new Text[3];
        private readonly Image[] _nadeBtnBgs = new Image[3];

        // Buy Menu (6 weapons + 2 armor + 3 grenades = 11 cards)
        private GameObject _buyPanel;
        private Text _buyMoney;
        private readonly Text[] _buyWeaponLabels = new Text[6];
        private readonly Text[] _buyGearLabels = new Text[5];
        private Text _buySkinBtnLabel;

        // Scoreboard & End Panel
        private GameObject _scoreboardPanel;
        private Text _scoreboardText;
        private bool _scoreboardHeld;
        private bool _scoreboardToggled;
        private GameObject _endPanel;
        private Text _endHeader;
        private Text _endBody;

        private float _hitTimer;
        private float _damageTimer;
        private float _damageArcTimer;
        private int _lastRev = -1;
        private readonly StringBuilder _sb = new StringBuilder(512);

        public bool BuyMenuOpen => _buyPanel != null && _buyPanel.activeSelf;
        private static string L(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void Attach(TacticalArenaMatch match)
        {
            _match = match;
            if (_root == null) Build();
        }

        public void SetVisible(bool v)
        {
            if (_root != null) _root.SetActive(v);
            if (!v)
            {
                SetBuyMenu(false);
                _scoreboardHeld = false;
                _scoreboardToggled = false;
                if (_scoreboardPanel != null) _scoreboardPanel.SetActive(false);
            }
        }

        public void SetBuyMenu(bool open) { if (_buyPanel != null) _buyPanel.SetActive(open); }
        public void SetScoreboardHeld(bool held) => _scoreboardHeld = held;

        public void ShowHitmarker(bool head)
        {
            _hitMaxDur = head ? 0.28f : 0.18f;
            _hitTimer = _hitMaxDur;
            if (_hitmarker != null)
            {
                _hitmarker.color = head ? new Color(1f, 0.24f, 0.18f) : Color.white;
                _hitmarker.fontSize = head ? 62 : 48;
                _hitmarker.rectTransform.localScale = Vector3.one * (head ? 1.38f : 1.18f);
            }
        }

        public void FlashDamage(float relAngleDeg = 0f)
        {
            _damageTimer = 0.35f;
            _damageArcTimer = 0.85f;
            if (_damageArcPivot != null)
            {
                _damageArcPivot.localRotation = Quaternion.Euler(0f, 0f, -relAngleDeg);
            }
        }

        private void Update()
        {
            if (_match == null || _root == null || !_root.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            if (_hitTimer > 0f) _hitTimer -= dt;
            if (_damageTimer > 0f) _damageTimer -= dt;
            if (_damageArcTimer > 0f) _damageArcTimer -= dt;

            _hitmarker.enabled = _hitTimer > 0f;
            if (_hitTimer > 0f && _hitmarker != null)
            {
                float u = Mathf.Clamp01(_hitTimer / Mathf.Max(0.01f, _hitMaxDur));
                float sc = Mathf.Lerp(0.88f, 1.30f, u);
                _hitmarker.rectTransform.localScale = Vector3.one * sc;
                Color hc = _hitmarker.color;
                hc.a = Mathf.Clamp01(u * 2.2f);
                _hitmarker.color = hc;
            }
            _damageFlash.color = new Color(0.85f, 0.04f, 0.04f, Mathf.Clamp01(_damageTimer / 0.35f) * 0.38f);
            if (_damageArcImg != null)
            {
                _damageArcImg.color = new Color(1f, 0.16f, 0.14f, Mathf.Clamp01(_damageArcTimer / 0.85f) * 0.90f);
            }

            if (_streakTxt != null)
            {
                bool showStreak = _match.StreakBannerTimer > 0f && !string.IsNullOrEmpty(_match.StreakBanner);
                _streakTxt.enabled = showStreak;
                if (showStreak) _streakTxt.text = _match.StreakBanner;
            }

            if (_radioTxt != null)
            {
                bool showRadio = _match.RadioBannerTimer > 0f && !string.IsNullOrEmpty(_match.RadioBanner);
                _radioTxt.enabled = showRadio;
                if (showRadio) _radioTxt.text = _match.RadioBanner;
            }

            UpdateCrosshairAndScope();
            UpdateRadar();

            bool showBoard = (_scoreboardHeld || _scoreboardToggled) && _match.CurrentPhase != TacticalArenaMatch.Phase.MatchOver;
            if (_scoreboardPanel.activeSelf != showBoard)
            {
                _scoreboardPanel.SetActive(showBoard);
                if (showBoard) RefreshScoreboardText(_scoreboardText, includeReward: false);
            }

            if (_lastRev == _match.HudRevision) return;
            _lastRev = _match.HudRevision;
            Refresh();
        }

        private void UpdateCrosshairAndScope()
        {
            bool liveAlive = _match.CurrentPhase == TacticalArenaMatch.Phase.Live && _match.PlayerAlive;
            bool scoped = _match.IsSniperScoped;

            if (_scopeRoot != null && _scopeRoot.activeSelf != scoped) _scopeRoot.SetActive(scoped);
            bool showCross = liveAlive && !scoped;
            if (_crosshairRoot != null && _crosshairRoot.activeSelf != showCross) _crosshairRoot.SetActive(showCross);

            if (showCross)
            {
                float targetGap = Mathf.Lerp(7f, 29f, _match.CrosshairSpread01);
                _smoothedChGap = Mathf.Lerp(_smoothedChGap, targetGap, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
                _chTop.anchoredPosition = new Vector2(0f, _smoothedChGap);
                _chBottom.anchoredPosition = new Vector2(0f, -_smoothedChGap);
                _chLeft.anchoredPosition = new Vector2(-_smoothedChGap, 0f);
                _chRight.anchoredPosition = new Vector2(_smoothedChGap, 0f);

                Color chCol = _match.CrosshairOnEnemy
                    ? new Color(1.00f, 0.24f, 0.22f, 0.98f)
                    : new Color(0.28f, 1.00f, 0.44f, 0.95f);
                for (int i = 0; i < _chImgs.Length; i++)
                {
                    if (_chImgs[i] != null) _chImgs[i].color = chCol;
                }
            }

            if (_reloadBarRoot != null)
            {
                bool showRel = liveAlive && _match.IsReloading;
                if (_reloadBarRoot.activeSelf != showRel) _reloadBarRoot.SetActive(showRel);
                if (showRel && _reloadBarFill != null) _reloadBarFill.fillAmount = _match.ReloadProgress01;
            }
        }

        private void UpdateRadar()
        {
            if (_radarPlayerDot == null) return;

            Vector2 ToRadar(Vector3 localPos)
            {
                float nx = Mathf.Clamp(localPos.x / TacticalArenaMap.HalfWidth, -0.96f, 0.96f);
                float nz = Mathf.Clamp(localPos.z / TacticalArenaMap.HalfDepth, -0.96f, 0.96f);
                return new Vector2(nx * (RadarW * 0.46f), nz * (RadarH * 0.46f));
            }

            _radarPlayerDot.gameObject.SetActive(_match.PlayerAlive);
            if (_match.PlayerAlive)
            {
                _radarPlayerDot.anchoredPosition = ToRadar(_match.PlayerLocalPos);
                _radarPlayerDot.localRotation = Quaternion.Euler(0f, 0f, -_match.PlayerYawDeg);
            }

            bool bomb = _match.BombPlanted;
            _radarBombDot.gameObject.SetActive(bomb);
            if (bomb)
            {
                _radarBombDot.anchoredPosition = ToRadar(_match.BombLocalPos);
                float pulse = 0.85f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7f));
                _radarBombDot.localScale = Vector3.one * pulse;
            }

            IReadOnlyList<TacticalBot> bots = _match.AllBots;
            for (int i = 0; i < _radarBotDots.Count; i++)
            {
                Image dot = _radarBotDots[i];
                if (i >= bots.Count || bots[i] == null || !bots[i].Alive || !bots[i].IsRadarVisible)
                {
                    if (dot.gameObject.activeSelf) dot.gameObject.SetActive(false);
                    continue;
                }
                TacticalBot b = bots[i];
                if (!dot.gameObject.activeSelf) dot.gameObject.SetActive(true);
                Vector3 loc = _match.transform.InverseTransformPoint(b.transform.position);
                dot.rectTransform.anchoredPosition = ToRadar(loc);
                dot.color = b.Team == TacticalTeam.Blue
                    ? new Color(0.28f, 0.78f, 1.0f, 1f)
                    : new Color(1.0f, 0.28f, 0.26f, 1f);
            }
        }

        private void Refresh()
        {
            TacticalArenaMatch m = _match;
            _blueScoreTxt.text = $"{m.BlueRounds}";
            _redScoreTxt.text = $"{m.RedRounds}";
            if (_zoneTxt != null) _zoneTxt.text = m.PlayerZoneCallout ?? L("TAKTİK ARENA 4v4", "TACTICAL ARENA 4v4");

            IReadOnlyList<TacticalCombatantStats> roster = m.Roster;
            for (int i = 0; i < 4; i++)
            {
                bool bAlive = i < roster.Count && roster[i].Alive;
                _bluePips[i].text = bAlive ? "●" : "✕";
                _bluePips[i].color = bAlive
                    ? (i == 0 ? new Color(1f, 0.90f, 0.35f) : new Color(0.30f, 0.80f, 1.0f))
                    : new Color(0.35f, 0.42f, 0.50f, 0.65f);

                int rIdx = 4 + i;
                bool rAlive = rIdx < roster.Count && roster[rIdx].Alive;
                _redPips[i].text = rAlive ? "●" : "✕";
                _redPips[i].color = rAlive ? new Color(1.0f, 0.34f, 0.32f) : new Color(0.42f, 0.34f, 0.34f, 0.65f);
            }

            if (m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver)
            {
                _timerTxt.text = L("MAÇ BİTTİ", "MATCH OVER");
                _timerBg.color = new Color(0.10f, 0.14f, 0.22f, 0.92f);
                _roundSubTxt.text = $"{L("Tur", "Round")} {m.RoundNumber}/{TacticalArenaMatch.MaxRounds}";
            }
            else if (m.BombPlanted)
            {
                int bt = Mathf.CeilToInt(Mathf.Max(0f, m.BombTimer));
                _timerTxt.text = $"C4 · {m.BombSiteLabel} · 0:{bt:00}";
                bool blink = (Mathf.FloorToInt(Time.unscaledTime * 4f) % 2) == 0;
                _timerBg.color = blink ? new Color(0.75f, 0.12f, 0.10f, 0.95f) : new Color(0.42f, 0.08f, 0.08f, 0.92f);
                _roundSubTxt.text = m.AnyEnemyDefusing ? L("DÜŞMAN ÇÖZÜYOR!", "ENEMY DEFUSING!") : L("C4 KORU!", "DEFEND C4!");
            }
            else
            {
                int t = Mathf.CeilToInt(Mathf.Max(0f, m.PhaseTimer));
                _timerTxt.text = $"{t / 60}:{t % 60:00}";
                _timerBg.color = m.CurrentPhase == TacticalArenaMatch.Phase.Buy
                    ? new Color(0.12f, 0.34f, 0.22f, 0.92f)
                    : new Color(0.07f, 0.10f, 0.16f, 0.92f);
                string phaseLbl = m.CurrentPhase switch
                {
                    TacticalArenaMatch.Phase.Buy => L("SATIN ALMA", "BUY PHASE"),
                    TacticalArenaMatch.Phase.Live => $"4v4 · {m.BlueAliveCount} vs {m.RedAliveCount}",
                    TacticalArenaMatch.Phase.RoundEnd => L("TUR SONU", "ROUND OVER"),
                    _ => string.Empty
                };
                _roundSubTxt.text = $"{L("Tur", "Rnd")} {m.RoundNumber}/{TacticalArenaMatch.MaxRounds} · {phaseLbl}";
            }

            _banner.text = m.Banner ?? string.Empty;

            string armorStr = m.HasArmor
                ? (m.HasHelmet ? L("  🛡 ZIRH+KASK", "  🛡 ARMOR+HELM") : L("  🛡 ZIRH", "  🛡 ARMOR"))
                : string.Empty;
            _vitals.text = $"♥ {Mathf.CeilToInt(m.Health)}{armorStr}\n<color=#FFD85A>₺ {m.Money}</color>";

            TacticalWeaponDef wDef = TacticalWeaponCatalog.All[(int)m.Weapon];
            Sprite wSprite = OurWorldItemIcons.GetForTacticalWeapon(m.Weapon);
            if (_activeWeaponIcon != null) _activeWeaponIcon.sprite = wSprite;
            if (_btnWeaponIcon != null) _btnWeaponIcon.sprite = wSprite;
            _ammo.text = (LocalizationService.IsEnglish ? wDef.NameEn : wDef.NameTr) + "\n" +
                         (m.IsReloading ? L("DOLDURULUYOR…", "RELOADING…") : $"{m.Ammo} / {m.MaxAmmo}");
            _feed.text = string.Join("\n", m.KillFeed);

            // Utility & Stance Belt
            if (_camToggleLabel != null) _camToggleLabel.text = m.IsFirstPerson ? "FPS (V)" : "TPS (V)";
            if (_crouchBtnLabel != null) _crouchBtnLabel.text = m.IsCrouching ? L("EĞİK (C)", "CROUCHED") : L("EĞİL (C)", "CROUCH");
            if (_crouchBtnBg != null) _crouchBtnBg.color = m.IsCrouching ? new Color(0.76f, 0.44f, 0.12f, 0.95f) : new Color(0.14f, 0.20f, 0.30f, 0.90f);

            string[] nNames = { L("HE (G)", "HE (G)"), L("SİS (H)", "SMK (H)"), L("FLAŞ (T)", "FLS (T)") };
            for (int i = 0; i < 3; i++)
            {
                int cnt = m.GetGrenadeCount((TacticalGrenadeType)i);
                if (_nadeBtnLabels[i] != null) _nadeBtnLabels[i].text = $"{nNames[i]}\n×{cnt}";
                if (_nadeBtnBgs[i] != null)
                {
                    _nadeBtnBgs[i].color = cnt > 0
                        ? new Color(0.18f, 0.34f, 0.48f, 0.94f)
                        : new Color(0.10f, 0.12f, 0.16f, 0.65f);
                }
            }

            // Plant / Defuse Bar
            bool showObj = m.PlayerPlanting || m.AnyEnemyDefusing;
            _objBarRoot.SetActive(showObj);
            if (showObj)
            {
                float prog = m.PlayerPlanting ? m.PlayerPlantProgress01 : m.EnemyDefuseProgress01;
                _objBarFill.fillAmount = prog;
                _objBarFill.color = m.PlayerPlanting ? new Color(1f, 0.72f, 0.16f) : new Color(1f, 0.26f, 0.24f);
                _objBarLabel.text = m.PlayerPlanting
                    ? L($"C4 KURULUYOR ({m.PlayerCurrentSite} BÖLGESİ)…", $"PLANTING C4 (SITE {m.PlayerCurrentSite})…")
                    : L("DÜŞMAN BOMBAYI ÇÖZÜYOR!", "ENEMY IS DEFUSING C4!");
            }

            // Spectator Overlay
            bool specActive = m.IsSpectating;
            _specRoot.SetActive(specActive);
            if (specActive && m.SpectatingBot != null)
            {
                _specLabel.text = L(
                    $"İZLENİYOR: {m.SpectatingBot.DisplayName}  (HP {Mathf.CeilToInt(m.SpectatingBot.Health)})",
                    $"SPECTATING: {m.SpectatingBot.DisplayName}  (HP {Mathf.CeilToInt(m.SpectatingBot.Health)})");
                _specSpeedBtnLabel.text = m.FastForwardSpectate ? L("1x NORMAL", "1x NORMAL") : L("2x HIZLANDIR", "2x SPEED");
            }

            bool canBuy = m.CanBuy;
            _buyToggleBtn.gameObject.SetActive(canBuy);
            _readyBtn.gameObject.SetActive(canBuy);
            if (!canBuy && BuyMenuOpen) SetBuyMenu(false);

            bool canPlant = m.CurrentPhase == TacticalArenaMatch.Phase.Live && m.PlayerAlive && !m.BombPlanted && !string.IsNullOrEmpty(m.PlayerCurrentSite);
            _plantBtn.gameObject.SetActive(canPlant);
            if (canPlant)
            {
                _plantBtnLabel.text = m.PlayerPlanting ? L("İPTAL", "CANCEL") : L($"C4 KUR ({m.PlayerCurrentSite})", $"PLANT ({m.PlayerCurrentSite})");
            }

            // Buy Menu Refresh (6 weapons + 5 armor/grenade cards)
            if (BuyMenuOpen)
            {
                _buyMoney.text = L($"Bakiye: ₺ {m.Money}   (1-6: Silah · Space: Başlat)", $"Cash: ₺ {m.Money}   (1-6: Weapon · Space: Start)");
                for (int i = 0; i < 6; i++)
                {
                    TacticalWeaponDef d = TacticalWeaponCatalog.All[i];
                    string nm = LocalizationService.IsEnglish ? d.NameEn : d.NameTr;
                    string tg = LocalizationService.IsEnglish ? d.TagEn : d.TagTr;
                    bool owned = m.OwnsWeapon(i);
                    string priceStr = owned ? L("SENDE", "OWNED") : (d.Price == 0 ? L("BEDAVA", "FREE") : $"₺ {d.Price}");
                    _buyWeaponLabels[i].text = $"{i + 1}. {nm}\n<size=14>{tg}</size>\n{priceStr}";
                    _buyWeaponLabels[i].color = owned ? new Color(0.45f, 0.98f, 0.62f) : (d.Price > m.Money ? new Color(1f, 0.48f, 0.44f) : Color.white);
                }

                UpdateGearLabel(0, L("Çelik Yelek", "Kevlar Vest"), TacticalArenaMatch.ArmorPrice, m.HasArmor, m.Money);
                UpdateGearLabel(1, L("Yelek + Kask", "Vest + Helmet"), m.HasArmor ? (TacticalArenaMatch.HelmetPrice - TacticalArenaMatch.ArmorPrice) : TacticalArenaMatch.HelmetPrice, m.HasHelmet, m.Money);
                UpdateGrenadeBuyLabel(2, L("HE El Bombası", "HE Frag"), TacticalGrenadeType.He, m);
                UpdateGrenadeBuyLabel(3, L("Sis Bombası", "Smoke"), TacticalGrenadeType.Smoke, m);
                UpdateGrenadeBuyLabel(4, L("Flaş Bombası", "Flashbang"), TacticalGrenadeType.Flash, m);

                if (_buySkinBtnLabel != null)
                {
                    SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                    if (sd != null && sd.ownsIapTacticalWeaponSkins)
                    {
                        int sk = Mathf.Clamp(sd.equippedTacticalWeaponSkin, 0, TacticalWeaponCatalog.SkinNamesTr.Length - 1);
                        string skName = LocalizationService.IsEnglish ? TacticalWeaponCatalog.SkinNamesEn[sk] : TacticalWeaponCatalog.SkinNamesTr[sk];
                        _buySkinBtnLabel.text = L($"★ SKİN: {skName}", $"★ SKIN: {skName}");
                    }
                    else
                    {
                        _buySkinBtnLabel.text = L("★ VIP SİLAH SKİNLERİ", "★ VIP WEAPON SKINS");
                    }
                }
            }

            if (_scoreboardPanel.activeSelf) RefreshScoreboardText(_scoreboardText, includeReward: false);

            bool over = m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver;
            _endPanel.SetActive(over);
            if (over)
            {
                _endHeader.text = (m.PlayerWonMatch ? L("4v4 MAÇI KAZANDIN!", "4v4 MATCH VICTORY!") : L("4v4 MAÇI KAYBETTİN", "4v4 MATCH DEFEAT"))
                    + $"   ·   {L("MAVİ", "BLUE")} {m.BlueRounds} – {m.RedRounds} {L("KIRMIZI", "RED")}";
                _endHeader.color = m.PlayerWonMatch ? new Color(0.42f, 0.96f, 0.68f) : new Color(1.0f, 0.44f, 0.40f);
                RefreshScoreboardText(_endBody, includeReward: true);
            }
        }

        private void UpdateGearLabel(int idx, string name, int price, bool owned, int money)
        {
            _buyGearLabels[idx].text = $"{name}\n" + (owned ? L("SENDE", "OWNED") : $"₺ {price}");
            _buyGearLabels[idx].color = owned ? new Color(0.45f, 0.98f, 0.62f) : (price > money ? new Color(1f, 0.48f, 0.44f) : Color.white);
        }

        private void UpdateGrenadeBuyLabel(int idx, string name, TacticalGrenadeType type, TacticalArenaMatch m)
        {
            int cnt = m.GetGrenadeCount(type);
            int price = TacticalWeaponCatalog.GrenadePrice[(int)type];
            _buyGearLabels[idx].text = $"{name} (×{cnt}/2)\n" + (cnt >= 2 ? L("DOLU", "MAX") : $"₺ {price}");
            _buyGearLabels[idx].color = cnt >= 2 ? new Color(0.45f, 0.98f, 0.62f) : (price > m.Money ? new Color(1f, 0.48f, 0.44f) : Color.white);
        }

        private void RefreshScoreboardText(Text target, bool includeReward)
        {
            if (target == null || _match == null) return;
            _sb.Clear();
            IReadOnlyList<TacticalCombatantStats> r = _match.Roster;

            _sb.AppendLine($"<color=#5CC8FF><b>{L("MAVİ TİM (4)", "BLUE TEAM (4)")} — {_match.BlueRounds}</b></color>     {L("Öldürme / Ölüm / Kafa", "Kills / Deaths / HS")}");
            for (int i = 0; i < r.Count; i++)
            {
                if (r[i].Team != TacticalTeam.Blue) continue;
                string tag = r[i].IsPlayer ? "★ " : "   ";
                string alive = r[i].Alive ? "" : L(" [ELENDİ]", " [DEAD]");
                _sb.AppendLine($"{tag}{r[i].Name,-12}   {r[i].Kills,2}  /  {r[i].Deaths,2}  /  {r[i].Headshots,2}{alive}");
            }

            _sb.AppendLine();
            _sb.AppendLine($"<color=#FF6868><b>{L("KIRMIZI TİM (4)", "RED TEAM (4)")} — {_match.RedRounds}</b></color>");
            for (int i = 0; i < r.Count; i++)
            {
                if (r[i].Team != TacticalTeam.Red) continue;
                string alive = r[i].Alive ? "" : L(" [ELENDİ]", " [DEAD]");
                _sb.AppendLine($"   {r[i].Name,-12}   {r[i].Kills,2}  /  {r[i].Deaths,2}  /  {r[i].Headshots,2}{alive}");
            }

            if (includeReward)
            {
                _sb.AppendLine();
                _sb.Append($"<color=#FFD85A><b>{L("MAÇ ÖDÜLÜ", "MATCH REWARD")}: +{_match.LastReward} ₺</b></color>");
            }

            target.text = _sb.ToString();
        }

        // ================================================================ UI Builder

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _root = new GameObject("Canvas_TacticalArenaHud");
            _root.transform.SetParent(transform, false);
            _root.layer = LayerMask.NameToLayer("UI");
            Canvas c = _root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 180;
            CanvasScaler cs = _root.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();

            _damageFlash = Rect("DamageFlash", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f), new Color(0, 0, 0, 0));
            _damageFlash.raycastTarget = false;

            BuildSniperScopeOverlay();
            BuildDynamicCrosshair();
            BuildDirectionalDamageArc();
            BuildTopScorebar();
            BuildTacticalRadar();

            _banner = Txt("Banner", _root.transform, new Vector2(0f, 240f), new Vector2(1280f, 54f), 30, Color.white, TextAnchor.MiddleCenter);
            _banner.fontStyle = FontStyle.Bold;

            _streakTxt = Txt("StreakBanner", _root.transform, new Vector2(0f, 165f), new Vector2(900f, 64f), 42, new Color(1f, 0.84f, 0.22f), TextAnchor.MiddleCenter);
            _streakTxt.fontStyle = FontStyle.Bold;
            _streakTxt.enabled = false;

            _radioTxt = Txt("RadioBanner", _root.transform, new Vector2(24f, -242f), new Vector2(520f, 44f), 21, new Color(0.58f, 0.92f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f));
            _radioTxt.supportRichText = true;
            _radioTxt.enabled = false;

            _hitmarker = Txt("Hit", _root.transform, Vector2.zero, new Vector2(90f, 90f), 48, Color.white, TextAnchor.MiddleCenter);
            _hitmarker.text = "✕";
            _hitmarker.enabled = false;

            // Vitals (Bottom-Left above joystick) & Ammo (Bottom-Right above Fire/ADS)
            Image vitBg = Rect("VitalsBg", _root.transform, new Vector2(0f, 0f), new Vector2(190f, 300f), new Vector2(340f, 92f), new Color(0.05f, 0.08f, 0.14f, 0.80f));
            vitBg.raycastTarget = false;
            _vitals = Txt("Vitals", vitBg.transform, Vector2.zero, new Vector2(316f, 82f), 27, Color.white, TextAnchor.MiddleLeft);
            _vitals.supportRichText = true;

            Image ammoBg = Rect("AmmoBg", _root.transform, new Vector2(1f, 0f), new Vector2(-255f, 325f), new Vector2(430f, 98f), new Color(0.05f, 0.08f, 0.14f, 0.84f));
            ammoBg.raycastTarget = false;
            Image wHolder = Rect("WeaponPreviewBox", ammoBg.transform, new Vector2(0f, 0.5f), new Vector2(92f, 0f), new Vector2(160f, 78f), new Color(0.09f, 0.13f, 0.22f, 0.90f));
            wHolder.raycastTarget = false;
            _activeWeaponIcon = CreateIconImage("WeaponPreviewIcon", wHolder.transform, OurWorldItemIcons.Get(OurWorldIconId.WeaponPistol), Vector2.zero, new Vector2(148f, 68f));
            _ammo = Txt("Ammo", ammoBg.transform, new Vector2(-16f, 0f), new Vector2(236f, 84f), 24, Color.white, TextAnchor.MiddleRight, new Vector2(1f, 0.5f));

            // Kill Feed (Top-Right)
            _feed = Txt("Feed", _root.transform, new Vector2(-26f, -24f), new Vector2(540f, 210f), 22, Color.white, TextAnchor.UpperRight, new Vector2(1f, 1f));
            _feed.supportRichText = true;

            // Utility & Stance Belt (Bottom-Center: HE, Smoke, Flash, FPS/TPS, Crouch, Jump) — with illustrated icons!
            for (int i = 0; i < 3; i++)
            {
                TacticalGrenadeType gt = (TacticalGrenadeType)i;
                Button nb = Btn("BtnNade" + i, _root.transform, new Vector2(0.5f, 0f), new Vector2(-250f + i * 116f, 60f), new Vector2(106f, 86f), string.Empty, () => _match?.ThrowGrenade(gt));
                OurWorldItemIcons.AttachTopIcon(nb.transform, OurWorldItemIcons.GetForGrenade(gt), new Vector2(36f, 36f), 5f);
                _nadeBtnLabels[i] = nb.GetComponentInChildren<Text>();
                _nadeBtnLabels[i].fontSize = 14;
                _nadeBtnLabels[i].rectTransform.anchoredPosition = new Vector2(0f, -21f);
                _nadeBtnLabels[i].rectTransform.sizeDelta = new Vector2(98f, 38f);
                _nadeBtnBgs[i] = nb.GetComponent<Image>();
            }
            Button camBtn = Btn("BtnCamMode", _root.transform, new Vector2(0.5f, 0f), new Vector2(104f, 60f), new Vector2(118f, 86f), "FPS (V)", () => _match?.ToggleCameraPerspective(), new Color(0.16f, 0.36f, 0.56f, 0.94f));
            OurWorldItemIcons.AttachTopIcon(camBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.CamFps), new Vector2(38f, 38f), 5f);
            _camToggleLabel = camBtn.GetComponentInChildren<Text>();
            _camToggleLabel.fontSize = 16;
            _camToggleLabel.rectTransform.anchoredPosition = new Vector2(0f, -23f);
            _camToggleLabel.rectTransform.sizeDelta = new Vector2(108f, 34f);

            Button crBtn = Btn("BtnCrouch", _root.transform, new Vector2(0.5f, 0f), new Vector2(230f, 60f), new Vector2(118f, 86f), L("EĞİL (C)", "CROUCH"), () => _match?.ToggleCrouch());
            OurWorldItemIcons.AttachTopIcon(crBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.StanceCrouch), new Vector2(38f, 38f), 5f);
            _crouchBtnLabel = crBtn.GetComponentInChildren<Text>();
            _crouchBtnLabel.fontSize = 15;
            _crouchBtnLabel.rectTransform.anchoredPosition = new Vector2(0f, -23f);
            _crouchBtnLabel.rectTransform.sizeDelta = new Vector2(108f, 34f);
            _crouchBtnBg = crBtn.GetComponent<Image>();

            Button jmpBtn = Btn("BtnJump", _root.transform, new Vector2(0.5f, 0f), new Vector2(354f, 60f), new Vector2(112f, 86f), L("ZIPLA", "JUMP"), () => _match?.TriggerJump());
            OurWorldItemIcons.AttachTopIcon(jmpBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.ActionJump), new Vector2(38f, 38f), 5f);
            Text jmpTxt = jmpBtn.GetComponentInChildren<Text>();
            jmpTxt.fontSize = 16;
            jmpTxt.rectTransform.anchoredPosition = new Vector2(0f, -23f);
            jmpTxt.rectTransform.sizeDelta = new Vector2(104f, 34f);

            // Objective Progress Bar (Plant / Defuse)
            Image objBg = Rect("ObjectiveBarBg", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -155f), new Vector2(460f, 44f), new Color(0.06f, 0.08f, 0.13f, 0.90f));
            objBg.raycastTarget = false;
            _objBarRoot = objBg.gameObject;
            _objBarFill = Rect("Fill", objBg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(448f, 32f), new Color(1f, 0.72f, 0.16f));
            _objBarFill.type = Image.Type.Filled;
            _objBarFill.fillMethod = Image.FillMethod.Horizontal;
            _objBarFill.raycastTarget = false;
            _objBarLabel = Txt("ObjLbl", objBg.transform, Vector2.zero, new Vector2(440f, 34f), 22, Color.white, TextAnchor.MiddleCenter);
            _objBarLabel.fontStyle = FontStyle.Bold;
            _objBarRoot.SetActive(false);

            // Spectator Overlay Bar
            Image specBg = Rect("SpectatorBar", _root.transform, new Vector2(0.5f, 0f), new Vector2(0f, 132f), new Vector2(760f, 74f), new Color(0.05f, 0.09f, 0.16f, 0.92f));
            _specRoot = specBg.gameObject;
            _specLabel = Txt("SpecLbl", specBg.transform, new Vector2(-145f, 0f), new Vector2(420f, 52f), 24, new Color(0.45f, 0.88f, 1f), TextAnchor.MiddleLeft);
            Btn("BtnSpecNext", specBg.transform, new Vector2(0.5f, 0.5f), new Vector2(145f, 0f), new Vector2(150f, 50f), L("DEĞİŞTİR", "NEXT"), () => _match?.CycleSpectateTarget(), new Color(0.16f, 0.32f, 0.52f, 0.95f));
            Button spBtn = Btn("BtnSpecFast", specBg.transform, new Vector2(0.5f, 0.5f), new Vector2(305f, 0f), new Vector2(150f, 50f), L("2x HIZLANDIR", "2x SPEED"), () => _match?.ToggleFastForwardSpectate(), new Color(0.58f, 0.34f, 0.12f, 0.95f));
            _specSpeedBtnLabel = spBtn.GetComponentInChildren<Text>();
            _specRoot.SetActive(false);

            // Right-Side Action Strip (with crisp tactical icons)
            _readyBtn = Btn("BtnReady", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 290f), new Vector2(190f, 66f), L("HAZIR!", "READY!"), () => _match?.SkipBuyPhase(), new Color(0.14f, 0.56f, 0.30f, 0.95f));
            _buyToggleBtn = Btn("BtnBuy", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 214f), new Vector2(190f, 66f), L("SATIN AL", "BUY"), () => SetBuyMenu(!BuyMenuOpen), new Color(0.68f, 0.44f, 0.12f, 0.95f));
            AttachCompactSideIcon(_buyToggleBtn, OurWorldItemIcons.Get(OurWorldIconId.WeaponAk), new Vector2(48f, 28f));

            _plantBtn = Btn("BtnPlant", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 214f), new Vector2(190f, 70f), L("C4 KUR", "PLANT C4"), () => _match?.TogglePlayerPlant(), new Color(0.84f, 0.38f, 0.10f, 0.96f));
            AttachCompactSideIcon(_plantBtn, OurWorldItemIcons.Get(OurWorldIconId.BombC4), new Vector2(38f, 38f));
            _plantBtnLabel = _plantBtn.GetComponentInChildren<Text>();
            _plantBtn.gameObject.SetActive(false);

            Button wpnBtn = Btn("BtnWeapon", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 132f), new Vector2(190f, 66f), L("SİLAH (Q)", "WEAPON"), () => _match?.CycleWeapon());
            _btnWeaponIcon = AttachCompactSideIcon(wpnBtn, OurWorldItemIcons.Get(OurWorldIconId.WeaponPistol), new Vector2(50f, 28f));

            Button relBtn = Btn("BtnReload", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, 56f), new Vector2(190f, 66f), L("DOLDUR (R)", "RELOAD"), () => _match?.StartReload());
            AttachCompactSideIcon(relBtn, OurWorldItemIcons.Get(OurWorldIconId.ActionReload), new Vector2(36f, 36f));

            Btn("BtnScore", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, -18f), new Vector2(190f, 58f), L("SKOR (4v4)", "SCORE"), () => { _scoreboardToggled = !_scoreboardToggled; });
            Btn("BtnInspect", _root.transform, new Vector2(1f, 0.5f), new Vector2(-110f, -84f), new Vector2(190f, 54f), L("İNCELE (F)", "INSPECT (F)"), () => _match?.TriggerWeaponInspect(), new Color(0.20f, 0.26f, 0.36f, 0.88f));

            BuildBuyPanel();
            BuildScoreboardPanel();
            BuildEndPanel();
        }

        private void BuildDirectionalDamageArc()
        {
            GameObject piv = new GameObject("DamageArcPivot", typeof(RectTransform));
            piv.transform.SetParent(_root.transform, false);
            _damageArcPivot = (RectTransform)piv.transform;
            _damageArcPivot.anchorMin = _damageArcPivot.anchorMax = new Vector2(0.5f, 0.5f);
            _damageArcPivot.anchoredPosition = Vector2.zero;

            _damageArcImg = Rect("ArcBar", _damageArcPivot, new Vector2(0.5f, 0.5f), new Vector2(0f, 128f), new Vector2(96f, 16f), new Color(1f, 0.15f, 0.12f, 0f));
            _damageArcImg.raycastTarget = false;
        }

        private void BuildTopScorebar()
        {
            Image bar = Rect("TopBar4v4", _root.transform, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(840f, 88f), new Color(0.05f, 0.08f, 0.14f, 0.88f));
            bar.raycastTarget = false;

            Rect("BlueAccent", bar.transform, new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(8f, 88f), new Color(0.20f, 0.66f, 1.0f)).raycastTarget = false;
            Text bTag = Txt("BlueTag", bar.transform, new Vector2(-280f, 22f), new Vector2(210f, 28f), 20, new Color(0.45f, 0.85f, 1.0f), TextAnchor.MiddleCenter);
            bTag.text = L("MAVİ TİM (4)", "BLUE TEAM (4)");
            for (int i = 0; i < 4; i++)
                _bluePips[i] = Txt("BPip" + i, bar.transform, new Vector2(-340f + i * 40f, -14f), new Vector2(36f, 36f), 28, new Color(0.30f, 0.80f, 1f), TextAnchor.MiddleCenter);
            _blueScoreTxt = Txt("BlueScore", bar.transform, new Vector2(-145f, 0f), new Vector2(72f, 66f), 46, new Color(0.38f, 0.84f, 1.0f), TextAnchor.MiddleCenter);
            _blueScoreTxt.fontStyle = FontStyle.Bold;

            _timerBg = Rect("TimerBox", bar.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(210f, 76f), new Color(0.08f, 0.12f, 0.20f, 0.95f));
            _timerBg.raycastTarget = false;
            _timerTxt = Txt("Timer", _timerBg.transform, new Vector2(0f, 12f), new Vector2(204f, 40f), 30, Color.white, TextAnchor.MiddleCenter);
            _timerTxt.fontStyle = FontStyle.Bold;
            _roundSubTxt = Txt("RoundSub", _timerBg.transform, new Vector2(0f, -22f), new Vector2(204f, 26f), 17, new Color(0.86f, 0.90f, 0.96f), TextAnchor.MiddleCenter);

            Rect("RedAccent", bar.transform, new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(8f, 88f), new Color(0.95f, 0.26f, 0.24f)).raycastTarget = false;
            _redScoreTxt = Txt("RedScore", bar.transform, new Vector2(145f, 0f), new Vector2(72f, 66f), 46, new Color(1.0f, 0.38f, 0.36f), TextAnchor.MiddleCenter);
            _redScoreTxt.fontStyle = FontStyle.Bold;
            Text rTag = Txt("RedTag", bar.transform, new Vector2(280f, 22f), new Vector2(210f, 28f), 20, new Color(1.0f, 0.48f, 0.45f), TextAnchor.MiddleCenter);
            rTag.text = L("KIRMIZI TİM (4)", "RED TEAM (4)");
            for (int i = 0; i < 4; i++)
                _redPips[i] = Txt("RPip" + i, bar.transform, new Vector2(220f + i * 40f, -14f), new Vector2(36f, 36f), 28, new Color(1.0f, 0.34f, 0.32f), TextAnchor.MiddleCenter);
        }

        private void BuildTacticalRadar()
        {
            Image bg = Rect("TacticalRadar", _root.transform, new Vector2(0f, 1f), new Vector2(130f, -112f), new Vector2(RadarW, RadarH), new Color(0.05f, 0.08f, 0.13f, 0.85f));
            bg.raycastTarget = false;

            Color wallCol = new Color(0.42f, 0.48f, 0.56f, 0.72f);
            float sx = RadarW / (TacticalArenaMap.HalfWidth * 2f);
            float sz = RadarH / (TacticalArenaMap.HalfDepth * 2f);
            Rect("RWallL1", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(-10.5f * sx, -7.8f * sz), new Vector2(4f, 8.4f * sz), wallCol).raycastTarget = false;
            Rect("RWallL2", bg.transform, new Vector2(0.5f, 0.5f), new Vector2(-10.5f * sx,  7.8f * sz), new Vector2(4f, 8.4f * sz), wallCol).raycastTarget = false;
            Rect("RWallR1", bg.transform, new Vector2(0.5f, 0.5f), new Vector2( 10.5f * sx, -7.8f * sz), new Vector2(4f, 8.4f * sz), wallCol).raycastTarget = false;
            Rect("RWallR2", bg.transform, new Vector2(0.5f, 0.5f), new Vector2( 10.5f * sx,  7.8f * sz), new Vector2(4f, 8.4f * sz), wallCol).raycastTarget = false;
            Rect("RMidDoor", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 3f), new Color(0.65f, 0.55f, 0.40f, 0.7f)).raycastTarget = false;

            Text siteA = Txt("SiteA", bg.transform, new Vector2(-20f * sx, 9f * sz), new Vector2(26f, 26f), 19, new Color(1f, 0.82f, 0.22f), TextAnchor.MiddleCenter);
            siteA.text = "A"; siteA.fontStyle = FontStyle.Bold;
            Text siteB = Txt("SiteB", bg.transform, new Vector2(20f * sx, 9f * sz), new Vector2(26f, 26f), 19, new Color(1f, 0.82f, 0.22f), TextAnchor.MiddleCenter);
            siteB.text = "B"; siteB.fontStyle = FontStyle.Bold;

            _radarBotDots.Clear();
            for (int i = 0; i < 8; i++)
            {
                Image dot = Rect("BotDot" + i, bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f), Color.white);
                dot.raycastTarget = false;
                dot.gameObject.SetActive(false);
                _radarBotDots.Add(dot);
            }

            Image bDot = Rect("BombDot", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f), new Color(1f, 0.58f, 0.12f));
            bDot.raycastTarget = false;
            bDot.gameObject.SetActive(false);
            _radarBombDot = bDot.rectTransform;

            Image pDot = Rect("PlayerDot", bg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f), new Color(1f, 0.94f, 0.35f));
            pDot.raycastTarget = false;
            _radarPlayerDot = pDot.rectTransform;

            // Zone Callout Pill directly below the radar!
            Image zBg = Rect("ZoneCalloutBg", _root.transform, new Vector2(0f, 1f), new Vector2(130f, -214f), new Vector2(RadarW, 30f), new Color(0.05f, 0.08f, 0.14f, 0.88f));
            zBg.raycastTarget = false;
            _zoneTxt = Txt("ZoneTxt", zBg.transform, Vector2.zero, new Vector2(RadarW - 8f, 26f), 16, new Color(1f, 0.86f, 0.38f), TextAnchor.MiddleCenter);
            _zoneTxt.fontStyle = FontStyle.Bold;
        }

        private void BuildDynamicCrosshair()
        {
            _crosshairRoot = new GameObject("CrosshairRoot", typeof(RectTransform));
            _crosshairRoot.transform.SetParent(_root.transform, false);
            RectTransform rt = (RectTransform)_crosshairRoot.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            Color chCol = new Color(0.28f, 1.00f, 0.44f, 0.95f);
            Image iT = Rect("ChT", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(3f, 12f), chCol);
            Image iB = Rect("ChB", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(3f, 12f), chCol);
            Image iL = Rect("ChL", rt, new Vector2(0.5f, 0.5f), new Vector2(-12f, 0f), new Vector2(12f, 3f), chCol);
            Image iR = Rect("ChR", rt, new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), new Vector2(12f, 3f), chCol);
            Image iD = Rect("ChDot", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 3f), chCol);
            _chTop = iT.rectTransform;
            _chBottom = iB.rectTransform;
            _chLeft = iL.rectTransform;
            _chRight = iR.rectTransform;
            _chImgs[0] = iT; _chImgs[1] = iB; _chImgs[2] = iL; _chImgs[3] = iR; _chImgs[4] = iD;
            for (int i = 0; i < _chImgs.Length; i++)
            {
                _chImgs[i].raycastTarget = false;
                Outline o = _chImgs[i].gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.85f);
                o.effectDistance = new Vector2(1f, -1f);
            }

            // Sleek CS:GO under-crosshair reload progress bar
            Image relBg = Rect("CrosshairReloadBg", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -52f), new Vector2(116f, 8f), new Color(0.05f, 0.07f, 0.11f, 0.86f));
            relBg.raycastTarget = false;
            _reloadBarRoot = relBg.gameObject;
            _reloadBarFill = Rect("Fill", relBg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 4f), new Color(1.0f, 0.82f, 0.22f, 0.96f));
            _reloadBarFill.type = Image.Type.Filled;
            _reloadBarFill.fillMethod = Image.FillMethod.Horizontal;
            _reloadBarFill.raycastTarget = false;
            _reloadBarRoot.SetActive(false);
        }

        private void BuildSniperScopeOverlay()
        {
            _scopeRoot = new GameObject("SniperScopeOverlay", typeof(RectTransform));
            _scopeRoot.transform.SetParent(_root.transform, false);
            RectTransform rt = (RectTransform)_scopeRoot.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Color mask = new Color(0.01f, 0.02f, 0.03f, 0.92f);
            Rect("MaskL", rt, new Vector2(0f, 0.5f), new Vector2(260f, 0f), new Vector2(520f, 1200f), mask).raycastTarget = false;
            Rect("MaskR", rt, new Vector2(1f, 0.5f), new Vector2(-260f, 0f), new Vector2(520f, 1200f), mask).raycastTarget = false;
            Rect("MaskT", rt, new Vector2(0.5f, 1f), new Vector2(0f, -65f), new Vector2(1200f, 130f), mask).raycastTarget = false;
            Rect("MaskB", rt, new Vector2(0.5f, 0f), new Vector2(0f, 65f), new Vector2(1200f, 130f), mask).raycastTarget = false;

            Color lineCol = new Color(0.05f, 0.06f, 0.08f, 0.95f);
            Rect("ScopeH", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 2f), lineCol).raycastTarget = false;
            Rect("ScopeV", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 900f), lineCol).raycastTarget = false;
            Rect("ScopeRedDot", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 0.16f, 0.14f, 0.95f)).raycastTarget = false;
            _scopeRoot.SetActive(false);
        }

        private void BuildBuyPanel()
        {
            Image buy = Rect("BuyPanel", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(1080f, 736f), new Color(0.05f, 0.08f, 0.14f, 0.96f));
            _buyPanel = buy.gameObject;
            _buyMoney = Txt("Money", buy.transform, new Vector2(0f, 330f), new Vector2(1020f, 46f), 27, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter);

            // 6 Weapons (2 rows × 3 columns) — each with a crisp wide illustrated weapon silhouette!
            for (int i = 0; i < 6; i++)
            {
                int wIdx = i;
                Vector2 pos = new Vector2(-340f + (i % 3) * 340f, 204f - (i / 3) * 176f);
                Button b = Btn("BuyW" + i, buy.transform, new Vector2(0.5f, 0.5f), pos, new Vector2(318f, 160f), string.Empty, () => _match?.BuyWeapon(wIdx));
                OurWorldItemIcons.AttachTopIcon(b.transform, OurWorldItemIcons.GetForTacticalWeapon((TacticalWeaponId)i), new Vector2(184f, 76f), 7f);
                _buyWeaponLabels[i] = b.GetComponentInChildren<Text>();
                _buyWeaponLabels[i].fontSize = 19;
                _buyWeaponLabels[i].supportRichText = true;
                _buyWeaponLabels[i].rectTransform.anchoredPosition = new Vector2(0f, -38f);
                _buyWeaponLabels[i].rectTransform.sizeDelta = new Vector2(302f, 74f);
            }

            // 5 Gear & Utility Cards (1 row × 5 columns: Vest, Helmet, HE, Smoke, Flash) — each with an illustrated icon!
            OurWorldIconId[] gearIcons =
            {
                OurWorldIconId.ArmorVest,
                OurWorldIconId.ArmorHelmet,
                OurWorldIconId.GrenadeHe,
                OurWorldIconId.GrenadeSmoke,
                OurWorldIconId.GrenadeFlash
            };
            for (int i = 0; i < 5; i++)
            {
                int gIdx = i;
                Vector2 pos = new Vector2(-416f + i * 208f, -142f);
                Button b = Btn("BuyG" + i, buy.transform, new Vector2(0.5f, 0.5f), pos, new Vector2(194f, 134f), string.Empty, () =>
                {
                    if (gIdx == 0) _match?.BuyArmor(false);
                    else if (gIdx == 1) _match?.BuyArmor(true);
                    else _match?.BuyGrenade((TacticalGrenadeType)(gIdx - 2));
                }, new Color(0.14f, 0.24f, 0.36f, 0.94f));
                OurWorldItemIcons.AttachTopIcon(b.transform, OurWorldItemIcons.Get(gearIcons[i]), new Vector2(56f, 56f), 8f);
                _buyGearLabels[i] = b.GetComponentInChildren<Text>();
                _buyGearLabels[i].fontSize = 16;
                _buyGearLabels[i].rectTransform.anchoredPosition = new Vector2(0f, -34f);
                _buyGearLabels[i].rectTransform.sizeDelta = new Vector2(182f, 56f);
            }

            // Bottom Auto-Buy + VIP Weapon Skin + Ready Buttons
            Btn("BtnAutoBuy", buy.transform, new Vector2(0.5f, 0.5f), new Vector2(-335f, -290f), new Vector2(290f, 68f),
                L("⚡ OTOMATİK AL", "⚡ AUTO FULL-BUY"),
                () => _match?.AutoBuyBestLoadout(), new Color(0.68f, 0.42f, 0.12f, 0.96f));
            Button skinBtn = Btn("BtnWeaponSkin", buy.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -290f), new Vector2(330f, 68f),
                L("★ VIP SİLAH SKİNLERİ", "★ VIP WEAPON SKINS"),
                () =>
                {
                    SaveData sd = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                    if (sd != null && sd.ownsIapTacticalWeaponSkins)
                    {
                        _match?.CycleEquippedWeaponSkin();
                        _lastRev = -1;
                        Refresh();
                    }
                    else
                    {
                        PremiumStorePanel.OpenStore();
                    }
                }, new Color(0.52f, 0.34f, 0.08f, 0.96f));
            _buySkinBtnLabel = skinBtn.GetComponentInChildren<Text>();
            if (_buySkinBtnLabel != null) _buySkinBtnLabel.fontSize = 18;
            Btn("BtnBuyReady", buy.transform, new Vector2(0.5f, 0.5f), new Vector2(335f, -290f), new Vector2(300f, 68f),
                L("▶ MAÇI BAŞLAT", "▶ START ROUND"),
                () => _match?.SkipBuyPhase(), new Color(0.14f, 0.58f, 0.30f, 0.96f));

            _buyPanel.SetActive(false);
        }

        private void BuildScoreboardPanel()
        {
            Image sb = Rect("ScoreboardPanel", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 540f), new Color(0.04f, 0.07f, 0.12f, 0.94f));
            _scoreboardPanel = sb.gameObject;
            _scoreboardText = Txt("SbText", sb.transform, Vector2.zero, new Vector2(760f, 480f), 25, Color.white, TextAnchor.UpperLeft);
            _scoreboardText.supportRichText = true;
            _scoreboardPanel.SetActive(false);
        }

        private void BuildEndPanel()
        {
            Image end = Rect("EndPanel", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, 640f), new Color(0.04f, 0.06f, 0.11f, 0.96f));
            _endPanel = end.gameObject;
            _endHeader = Txt("EndHeader", end.transform, new Vector2(0f, 266f), new Vector2(860f, 56f), 34, Color.white, TextAnchor.MiddleCenter);
            _endHeader.fontStyle = FontStyle.Bold;
            _endBody = Txt("EndBody", end.transform, new Vector2(0f, 18f), new Vector2(840f, 420f), 25, Color.white, TextAnchor.UpperLeft);
            _endBody.supportRichText = true;
            Btn("BtnRematch", end.transform, new Vector2(0.5f, 0.5f), new Vector2(-180f, -250f), new Vector2(310f, 76f), L("TEKRAR OYNA", "PLAY AGAIN"), () => _match?.StartMatch(), new Color(0.14f, 0.56f, 0.32f, 0.96f));
            Btn("BtnExitArena", end.transform, new Vector2(0.5f, 0.5f), new Vector2(180f, -250f), new Vector2(310f, 76f), L("ARENADAN ÇIK", "EXIT ARENA"), () => _match?.RequestExitArena(), new Color(0.56f, 0.18f, 0.18f, 0.96f));
            _endPanel.SetActive(false);
        }

        private Image Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = col;
            return img;
        }

        private Text Txt(string name, Transform parent, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor align, Vector2? anchor = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = a;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fs;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.72f);
            return t;
        }

        private Button Btn(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, UnityEngine.Events.UnityAction onClick, Color? bgCol = null)
        {
            Image img = Rect(name, parent, anchor, pos, size, bgCol ?? new Color(0.15f, 0.22f, 0.34f, 0.92f));
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            b.onClick.AddListener(GameFeelAudio.PlayUiClick);
            Text t = Txt("Label", img.transform, Vector2.zero, size - new Vector2(12f, 8f), 22, Color.white, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            t.text = label;
            return b;
        }

        private Image CreateIconImage(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private Image AttachCompactSideIcon(Button btn, Sprite sprite, Vector2 iconSize)
        {
            RectTransform brt = (RectTransform)btn.transform;
            float halfW = brt.sizeDelta.x * 0.5f;
            Image ic = CreateIconImage("SideIcon", btn.transform, sprite, new Vector2(-halfW + 10f + iconSize.x * 0.5f, 0f), iconSize);
            Text lbl = btn.GetComponentInChildren<Text>();
            if (lbl != null)
            {
                float shift = (iconSize.x + 14f) * 0.5f;
                lbl.fontSize = 18;
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.rectTransform.anchoredPosition = new Vector2(shift + 4f, 0f);
                lbl.rectTransform.sizeDelta = new Vector2(brt.sizeDelta.x - iconSize.x - 24f, brt.sizeDelta.y - 8f);
            }
            return ic;
        }
    }
}
