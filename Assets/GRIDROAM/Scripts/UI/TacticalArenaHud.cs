using System.Collections.Generic;
using System.Text;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Pro Mobile FPS Touch Fire Button:
    /// - Press &amp; hold fires continuously (full-auto AND semi-auto weapons on mobile).
    /// - Dragging your thumb WHILE holding Fire smoothly rotates the aim camera (COD Mobile / PUBG style!)
    ///   so tracking moving enemies while shooting feels effortless.
    /// </summary>
    internal sealed class TacticalFireDragHandler : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float ReferenceDpi = 326f;
        private TacticalArenaMatch _match;
        private Image _bg;
        private Color _baseColor;
        private Color _pressedColor;
        private int _pointerId = int.MinValue;

        public void Configure(TacticalArenaMatch match, Image bg, Color baseColor, Color pressedColor)
        {
            _match = match;
            _bg = bg;
            _baseColor = baseColor;
            _pressedColor = pressedColor;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_pointerId != int.MinValue) return;
            _pointerId = eventData.pointerId;
            if (_bg != null) _bg.color = _pressedColor;
            transform.localScale = Vector3.one * 0.94f;
            _match?.SetTouchFireHeld(true);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            if (InputHub.Instance != null)
            {
                float dpi = Screen.dpi > 10f ? Screen.dpi : ReferenceDpi;
                float dpiScale = Mathf.Clamp(ReferenceDpi / dpi, 0.55f, 1.45f);
                InputHub.Instance.AddTouchLookDelta(eventData.delta * dpiScale);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != _pointerId) return;
            Release();
        }

        private void OnDisable() => Release();
        private void OnApplicationFocus(bool hasFocus) { if (!hasFocus) Release(); }
        private void OnApplicationPause(bool pauseStatus) { if (pauseStatus) Release(); }

        private void Release()
        {
            if (_pointerId == int.MinValue) return;
            _pointerId = int.MinValue;
            if (_bg != null) _bg.color = _baseColor;
            transform.localScale = Vector3.one;
            _match?.SetTouchFireHeld(false);
        }
    }

    /// <summary>
    /// Flagship Mobile-First 4v4 Tactical Arena HUD (OurWorldUiKit glassmorphism + COD Mobile thumb ergonomics):
    /// - Dedicated clean HUD (all Open-World HUD clutter is isolated &amp; hidden while inside the arena).
    /// - Top-Left: Sleek rounded Tactical Radar + Zone Callout + Ally Radio pill.
    /// - Top-Center: Glass 4v4 Scorebar with Sora display scores, team pips &amp; pulsing C4 timer.
    /// - Top-Right: Compact 1-row utility bar (Auto-Fire toggle, FPS/TPS, Scoreboard, Exit) + 3-line Kill Feed.
    /// - Bottom-Center: Unified Vitals + Tappable Weapon/Ammo Switcher + 3 Grenade mini-pills (clear of Joystick &amp; Fire arc).
    /// - Bottom-Right: Pro mobile FPS thumb arc (Drag-to-Aim FIRE, ADS/Scope, Reload, Jump, Crouch) leaving 60%+ screen wide open for aiming.
    /// - Full-scrim Buy Menu, Scoreboard &amp; Match Over modals auto-fitted to Safe Area.
    /// </summary>
    public sealed class TacticalArenaHud : MonoBehaviour
    {
        public static TacticalArenaHud Instance { get; private set; }

        private TacticalArenaMatch _match;
        private GameObject _root;
        private RectTransform _safeRoot;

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
        private GameObject _radioRoot;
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
        private Image _flashbangOverlay;
        private RectTransform _damageArcPivot;
        private Image _damageArcImg;

        // Bottom Unified Dock (Vitals, Tappable Weapon/Ammo, Grenades)
        private GameObject _liveControlsGroup;
        private Text _vitals;
        private Text _ammo;
        private Image _activeWeaponIcon;
        private Text _feed;

        // Tactical Radar (62x52m -> 168x136px)
        private const float RadarW = 168f;
        private const float RadarH = 136f;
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

        // Action & Utility Buttons
        private GameObject _buyQuickBar;
        private Button _plantBtn;
        private Text _plantBtnLabel;
        private Text _camToggleLabel;
        private Text _autoFireLabel;
        private Image _autoFireBg;
        private Text _adsBtnLabel;
        private Image _adsBtnBg;
        private Text _crouchBtnLabel;
        private Image _crouchBtnBg;
        private Text _fireBtnLabel;
        private readonly Text[] _nadeBtnLabels = new Text[3];
        private readonly Image[] _nadeBtnBgs = new Image[3];

        // Buy Menu, Scoreboard & End Modals (each with dark backdrop scrim)
        private GameObject _buyModalRoot;
        private RectTransform _buyCardRect;
        private Text _buyMoney;
        private readonly Text[] _buyWeaponLabels = new Text[6];
        private readonly Text[] _buyGearLabels = new Text[5];
        private Text _buySkinBtnLabel;

        private GameObject _scoreboardModalRoot;
        private RectTransform _scoreboardCardRect;
        private Text _scoreboardText;
        private bool _scoreboardHeld;
        private bool _scoreboardToggled;

        private GameObject _endModalRoot;
        private RectTransform _endCardRect;
        private Text _endHeader;
        private Text _endBody;

        private float _hitTimer;
        private float _damageTimer;
        private float _damageArcTimer;
        private int _lastRev = -1;
        private readonly StringBuilder _sb = new StringBuilder(512);

        public bool BuyMenuOpen => _buyModalRoot != null && _buyModalRoot.activeSelf;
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
                if (_scoreboardModalRoot != null) _scoreboardModalRoot.SetActive(false);
            }
            else if (_root != null)
            {
                CanvasScaler cs = _root.GetComponent<CanvasScaler>();
                if (cs != null) OurWorldUiKit.ApplyResponsiveScaler(cs);
                FitModals();
            }
        }

        public void SetBuyMenu(bool open)
        {
            if (_buyModalRoot != null)
            {
                _buyModalRoot.SetActive(open);
                if (open) FitModals();
            }
            _lastRev = -1;
        }

        public void SetScoreboardHeld(bool held) => _scoreboardHeld = held;

        private void FitModals()
        {
            if (_buyCardRect != null) ResponsiveTabletLayout.FitModalToSafeArea(_buyCardRect);
            if (_scoreboardCardRect != null) ResponsiveTabletLayout.FitModalToSafeArea(_scoreboardCardRect);
            if (_endCardRect != null) ResponsiveTabletLayout.FitModalToSafeArea(_endCardRect);
        }

        public void ShowHitmarker(bool head)
        {
            _hitMaxDur = head ? 0.28f : 0.18f;
            _hitTimer = _hitMaxDur;
            if (_hitmarker != null)
            {
                _hitmarker.color = head ? new Color(1f, 0.26f, 0.20f) : Color.white;
                _hitmarker.fontSize = head ? 60 : 46;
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
                float sc = Mathf.Lerp(0.88f, 1.28f, u);
                _hitmarker.rectTransform.localScale = Vector3.one * sc;
                Color hc = _hitmarker.color;
                hc.a = Mathf.Clamp01(u * 2.2f);
                _hitmarker.color = hc;
            }
            _damageFlash.color = new Color(0.85f, 0.04f, 0.04f, Mathf.Clamp01(_damageTimer / 0.35f) * 0.34f);
            if (_flashbangOverlay != null)
            {
                float fa = Mathf.Clamp01(_match.PlayerFlashAlpha);
                _flashbangOverlay.color = new Color(1f, 0.99f, 0.95f, fa * 0.96f);
            }
            if (_damageArcImg != null)
            {
                _damageArcImg.color = new Color(1f, 0.18f, 0.15f, Mathf.Clamp01(_damageArcTimer / 0.85f) * 0.90f);
            }

            if (_streakTxt != null)
            {
                bool showStreak = _match.StreakBannerTimer > 0f && !string.IsNullOrEmpty(_match.StreakBanner);
                _streakTxt.enabled = showStreak;
                if (showStreak) _streakTxt.text = _match.StreakBanner;
            }

            if (_radioRoot != null && _radioTxt != null)
            {
                bool showRadio = _match.RadioBannerTimer > 0f && !string.IsNullOrEmpty(_match.RadioBanner) && !BuyMenuOpen;
                if (_radioRoot.activeSelf != showRadio) _radioRoot.SetActive(showRadio);
                if (showRadio) _radioTxt.text = _match.RadioBanner;
            }

            UpdateCrosshairAndScope();
            UpdateRadar();

            bool showBoard = (_scoreboardHeld || _scoreboardToggled) && _match.CurrentPhase != TacticalArenaMatch.Phase.MatchOver;
            if (_scoreboardModalRoot.activeSelf != showBoard)
            {
                _scoreboardModalRoot.SetActive(showBoard);
                if (showBoard)
                {
                    FitModals();
                    RefreshScoreboardText(_scoreboardText, includeReward: false);
                }
            }

            if (_lastRev == _match.HudRevision) return;
            _lastRev = _match.HudRevision;
            Refresh();
        }

        private void UpdateCrosshairAndScope()
        {
            bool liveAlive = _match.CurrentPhase == TacticalArenaMatch.Phase.Live && _match.PlayerAlive && !BuyMenuOpen;
            bool scoped = _match.IsSniperScoped && !BuyMenuOpen;

            if (_scopeRoot != null && _scopeRoot.activeSelf != scoped) _scopeRoot.SetActive(scoped);
            bool showCross = liveAlive && !scoped;
            if (_crosshairRoot != null && _crosshairRoot.activeSelf != showCross) _crosshairRoot.SetActive(showCross);

            if (showCross)
            {
                float targetGap = Mathf.Lerp(7f, 26f, _match.CrosshairSpread01);
                _smoothedChGap = Mathf.Lerp(_smoothedChGap, targetGap, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
                _chTop.anchoredPosition = new Vector2(0f, _smoothedChGap);
                _chBottom.anchoredPosition = new Vector2(0f, -_smoothedChGap);
                _chLeft.anchoredPosition = new Vector2(-_smoothedChGap, 0f);
                _chRight.anchoredPosition = new Vector2(_smoothedChGap, 0f);

                Color chCol = _match.CrosshairOnEnemy
                    ? new Color(1.00f, 0.24f, 0.22f, 0.98f)
                    : new Color(0.28f, 1.00f, 0.56f, 0.95f);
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
                float nx = Mathf.Clamp(localPos.x / TacticalArenaMap.HalfWidth, -0.94f, 0.94f);
                float nz = Mathf.Clamp(localPos.z / TacticalArenaMap.HalfDepth, -0.94f, 0.94f);
                return new Vector2(nx * (RadarW * 0.45f), nz * (RadarH * 0.45f));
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
                    ? new Color(0.28f, 0.80f, 1.0f, 1f)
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
                    ? (i == 0 ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentSky)
                    : new Color(0.45f, 0.52f, 0.62f, 0.45f);

                int rIdx = 4 + i;
                bool rAlive = rIdx < roster.Count && roster[rIdx].Alive;
                _redPips[i].text = rAlive ? "●" : "✕";
                _redPips[i].color = rAlive ? OurWorldUiKit.AccentCoral : new Color(0.55f, 0.40f, 0.40f, 0.45f);
            }

            if (m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver)
            {
                _timerTxt.text = L("MAÇ BİTTİ", "OVER");
                _timerBg.color = new Color(0.10f, 0.14f, 0.22f, 0.96f);
                _roundSubTxt.text = $"{L("Tur", "Rnd")} {m.RoundNumber}/{TacticalArenaMatch.MaxRounds}";
            }
            else if (m.BombPlanted)
            {
                int bt = Mathf.CeilToInt(Mathf.Max(0f, m.BombTimer));
                _timerTxt.text = $"C4 · 0:{bt:00}";
                bool blink = (Mathf.FloorToInt(Time.unscaledTime * 4f) % 2) == 0;
                _timerBg.color = blink ? new Color(0.76f, 0.14f, 0.12f, 0.96f) : new Color(0.42f, 0.08f, 0.10f, 0.96f);
                _roundSubTxt.text = m.AnyEnemyDefusing ? L("ÇÖZÜLÜYOR!", "DEFUSING!") : $"{m.BombSiteLabel} · {L("C4 KORU", "DEFEND")}";
            }
            else
            {
                int t = Mathf.CeilToInt(Mathf.Max(0f, m.PhaseTimer));
                _timerTxt.text = $"{t / 60}:{t % 60:00}";
                _timerBg.color = m.CurrentPhase == TacticalArenaMatch.Phase.Buy
                    ? new Color(0.10f, 0.34f, 0.28f, 0.96f)
                    : new Color(0.08f, 0.12f, 0.20f, 0.96f);
                string phaseLbl = m.CurrentPhase switch
                {
                    TacticalArenaMatch.Phase.Buy => L("HAZIRLIK", "BUY"),
                    TacticalArenaMatch.Phase.Live => $"{m.BlueAliveCount}v{m.RedAliveCount}",
                    TacticalArenaMatch.Phase.RoundEnd => L("TUR SONU", "END"),
                    _ => string.Empty
                };
                _roundSubTxt.text = $"{L("Tur", "R")}{m.RoundNumber}/{TacticalArenaMatch.MaxRounds} · {phaseLbl}";
            }

            if (_banner != null)
            {
                _banner.text = BuyMenuOpen ? string.Empty : (m.Banner ?? string.Empty);
            }

            // Vitals
            int hp = Mathf.CeilToInt(m.Health);
            string hpCol = hp <= 30 ? "#FF5A52" : (hp <= 60 ? "#FFD24A" : "#3AE8B8");
            string armorStr = m.HasArmor ? (m.HasHelmet ? " 🛡+" : " 🛡") : string.Empty;
            _vitals.text = $"<color={hpCol}>♥ {hp}</color>{armorStr}   <color=#F8C13C>₺{m.Money}</color>";

            // Weapon & Ammo Card
            TacticalWeaponDef wDef = TacticalWeaponCatalog.All[(int)m.Weapon];
            Sprite wSprite = OurWorldItemIcons.GetForTacticalWeapon(m.Weapon);
            if (_activeWeaponIcon != null) _activeWeaponIcon.sprite = wSprite;
            string ammoCol = m.Ammo <= Mathf.Max(2, m.MaxAmmo / 4) ? "#FF6860" : "#FFFFFF";
            _ammo.text = $"<size=13><color=#A9BDD0>{(LocalizationService.IsEnglish ? wDef.NameEn : wDef.NameTr)}</color></size>\n" +
                         (m.IsReloading
                             ? $"<color=#FFD24A>{L("DOLDUR…", "RELOAD…")}</color>"
                             : $"<color={ammoCol}>{m.Ammo}</color><size=14><color=#8BA2B8>/{m.MaxAmmo}</color></size>");

            // Compact 3-line Kill Feed
            if (_feed != null)
            {
                int start = Mathf.Max(0, m.KillFeed.Count - 3);
                _sb.Clear();
                for (int i = start; i < m.KillFeed.Count; i++)
                {
                    if (i > start) _sb.Append('\n');
                    _sb.Append(m.KillFeed[i]);
                }
                _feed.text = _sb.ToString();
            }

            // Top-Right Utility Badges
            if (_camToggleLabel != null) _camToggleLabel.text = m.IsFirstPerson ? "FPS" : "TPS";
            if (_autoFireLabel != null)
            {
                _autoFireLabel.text = m.AutoFireEnabled ? L("Oto: Açık", "Auto: On") : L("Oto: Kapalı", "Auto: Off");
                _autoFireLabel.color = m.AutoFireEnabled ? OurWorldUiKit.InkDark : OurWorldUiKit.TextSecondary;
            }
            if (_autoFireBg != null)
            {
                _autoFireBg.color = m.AutoFireEnabled ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg;
            }

            // Right-Thumb Combat Controls (only during active live/buy gameplay when not dead)
            bool showCombat = m.CurrentPhase == TacticalArenaMatch.Phase.Live && m.PlayerAlive;
            if (_liveControlsGroup != null && _liveControlsGroup.activeSelf != showCombat)
            {
                _liveControlsGroup.SetActive(showCombat);
            }
            if (showCombat)
            {
                if (_adsBtnLabel != null) _adsBtnLabel.text = wDef.UsesScope ? L("DÜRBÜN", "SCOPE") : L("NİŞAN", "AIM");
                if (_adsBtnBg != null) _adsBtnBg.color = m.IsAds ? OurWorldUiKit.AccentTeal : OurWorldUiKit.SurfaceBg;
                if (_adsBtnLabel != null) _adsBtnLabel.color = m.IsAds ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;

                if (_crouchBtnLabel != null) _crouchBtnLabel.text = m.IsCrouching ? L("EĞİK", "LOW") : L("EĞİL", "CROUCH");
                if (_crouchBtnBg != null) _crouchBtnBg.color = m.IsCrouching ? OurWorldUiKit.AccentGold : OurWorldUiKit.SurfaceBg;
                if (_crouchBtnLabel != null) _crouchBtnLabel.color = m.IsCrouching ? OurWorldUiKit.InkDark : OurWorldUiKit.TextPrimary;

                if (_fireBtnLabel != null) _fireBtnLabel.text = L("ATEŞ", "FIRE");
            }

            string[] nShort = { "HE", L("SİS", "SMK"), L("FLŞ", "FLS") };
            for (int i = 0; i < 3; i++)
            {
                int cnt = m.GetGrenadeCount((TacticalGrenadeType)i);
                if (_nadeBtnLabels[i] != null) _nadeBtnLabels[i].text = $"{nShort[i]} ×{cnt}";
                if (_nadeBtnBgs[i] != null)
                {
                    _nadeBtnBgs[i].color = cnt > 0
                        ? new Color(0.11f, 0.21f, 0.30f, 0.94f)
                        : new Color(0.07f, 0.09f, 0.13f, 0.55f);
                }
            }

            // Plant / Defuse Bar
            bool showObj = m.PlayerPlanting || m.AnyEnemyDefusing;
            _objBarRoot.SetActive(showObj);
            if (showObj)
            {
                float prog = m.PlayerPlanting ? m.PlayerPlantProgress01 : m.EnemyDefuseProgress01;
                _objBarFill.fillAmount = prog;
                _objBarFill.color = m.PlayerPlanting ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentCoral;
                _objBarLabel.text = m.PlayerPlanting
                    ? L($"C4 KURULUYOR ({m.PlayerCurrentSite})…", $"PLANTING C4 ({m.PlayerCurrentSite})…")
                    : L("DÜŞMAN BOMBAYI ÇÖZÜYOR!", "ENEMY DEFUSING C4!");
            }

            // Spectator Overlay
            bool specActive = m.IsSpectating;
            _specRoot.SetActive(specActive);
            if (specActive && m.SpectatingBot != null)
            {
                _specLabel.text = L(
                    $"İZLENİYOR: {m.SpectatingBot.DisplayName} (♥ {Mathf.CeilToInt(m.SpectatingBot.Health)})",
                    $"SPECTATING: {m.SpectatingBot.DisplayName} (♥ {Mathf.CeilToInt(m.SpectatingBot.Health)})");
                _specSpeedBtnLabel.text = m.FastForwardSpectate ? "1x" : "2x";
            }

            bool canBuy = m.CanBuy;
            if (_buyQuickBar != null) _buyQuickBar.SetActive(canBuy && !BuyMenuOpen);
            if (!canBuy && BuyMenuOpen) SetBuyMenu(false);

            bool canPlant = showCombat && !m.BombPlanted && !string.IsNullOrEmpty(m.PlayerCurrentSite);
            _plantBtn.gameObject.SetActive(canPlant);
            if (canPlant)
            {
                _plantBtnLabel.text = m.PlayerPlanting ? L("✕ İPTAL", "✕ CANCEL") : L($"💣 C4 KUR ({m.PlayerCurrentSite})", $"💣 PLANT ({m.PlayerCurrentSite})");
            }

            // Buy Menu Refresh
            if (BuyMenuOpen)
            {
                _buyMoney.text = L(
                    $"Bakiye: ₺{m.Money}   <size=15><color=#33D1BF>Kazanma +₺{m.NextWinBonus}</color> · <color=#FAC247>Teselli +₺{m.NextLossBonus}</color></size>",
                    $"Cash: ₺{m.Money}   <size=15><color=#33D1BF>Win +₺{m.NextWinBonus}</color> · <color=#FAC247>Loss +₺{m.NextLossBonus}</color></size>");
                for (int i = 0; i < 6; i++)
                {
                    TacticalWeaponDef d = TacticalWeaponCatalog.All[i];
                    string nm = LocalizationService.IsEnglish ? d.NameEn : d.NameTr;
                    string tg = LocalizationService.IsEnglish ? d.TagEn : d.TagTr;
                    bool owned = m.OwnsWeapon(i);
                    string priceStr = owned ? L("SENDE ✓", "OWNED ✓") : (d.Price == 0 ? L("BEDAVA", "FREE") : $"₺ {d.Price}");
                    _buyWeaponLabels[i].text = $"<b>{nm}</b>\n<size=14><color=#B6C7D8>{tg}</color></size>\n{priceStr}";
                    _buyWeaponLabels[i].color = owned ? OurWorldUiKit.AccentTeal : (d.Price > m.Money ? OurWorldUiKit.AccentCoral : OurWorldUiKit.TextPrimary);
                }

                UpdateGearLabel(0, L("Çelik Yelek", "Kevlar Vest"), TacticalArenaMatch.ArmorPrice, m.HasArmor, m.Money);
                UpdateGearLabel(1, L("Yelek + Kask", "Vest + Helm"), m.HasArmor ? (TacticalArenaMatch.HelmetPrice - TacticalArenaMatch.ArmorPrice) : TacticalArenaMatch.HelmetPrice, m.HasHelmet, m.Money);
                UpdateGrenadeBuyLabel(2, L("HE Bomba", "HE Frag"), TacticalGrenadeType.He, m);
                UpdateGrenadeBuyLabel(3, L("Sis", "Smoke"), TacticalGrenadeType.Smoke, m);
                UpdateGrenadeBuyLabel(4, L("Flaş", "Flash"), TacticalGrenadeType.Flash, m);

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

            if (_scoreboardModalRoot.activeSelf) RefreshScoreboardText(_scoreboardText, includeReward: false);

            bool over = m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver;
            if (_endModalRoot.activeSelf != over)
            {
                _endModalRoot.SetActive(over);
                if (over) FitModals();
            }
            if (over)
            {
                _endHeader.text = (m.PlayerWonMatch ? L("4v4 MAÇI KAZANDIN!", "4v4 VICTORY!") : L("4v4 MAÇI KAYBETTİN", "4v4 DEFEAT"))
                    + $"  ·  {m.BlueRounds} – {m.RedRounds}";
                _endHeader.color = m.PlayerWonMatch ? OurWorldUiKit.AccentTeal : OurWorldUiKit.AccentCoral;
                RefreshScoreboardText(_endBody, includeReward: true);
            }
        }

        private void UpdateGearLabel(int idx, string name, int price, bool owned, int money)
        {
            _buyGearLabels[idx].text = $"<b>{name}</b>\n" + (owned ? L("SENDE ✓", "OWNED ✓") : $"₺ {price}");
            _buyGearLabels[idx].color = owned ? OurWorldUiKit.AccentTeal : (price > money ? OurWorldUiKit.AccentCoral : OurWorldUiKit.TextPrimary);
        }

        private void UpdateGrenadeBuyLabel(int idx, string name, TacticalGrenadeType type, TacticalArenaMatch m)
        {
            int cnt = m.GetGrenadeCount(type);
            int price = TacticalWeaponCatalog.GrenadePrice[(int)type];
            _buyGearLabels[idx].text = $"<b>{name} (×{cnt}/2)</b>\n" + (cnt >= 2 ? L("DOLU ✓", "MAX ✓") : $"₺ {price}");
            _buyGearLabels[idx].color = cnt >= 2 ? OurWorldUiKit.AccentTeal : (price > m.Money ? OurWorldUiKit.AccentCoral : OurWorldUiKit.TextPrimary);
        }

        private void RefreshScoreboardText(Text target, bool includeReward)
        {
            if (target == null || _match == null) return;
            _sb.Clear();
            IReadOnlyList<TacticalCombatantStats> r = _match.Roster;

            // Find match / team MVP performer
            int mvpIdx = -1;
            int bestScore = int.MinValue;
            for (int i = 0; i < r.Count; i++)
            {
                int sc = r[i].Kills * 100 + r[i].Headshots * 25 - r[i].Deaths * 15 + (r[i].IsPlayer ? 1 : 0);
                if (sc > bestScore && (r[i].Kills > 0 || includeReward))
                {
                    bestScore = sc;
                    mvpIdx = i;
                }
            }

            _sb.AppendLine($"<color=#3DB4FA><b>{L("MAVİ TİM (4)", "BLUE TEAM (4)")} — {_match.BlueRounds}</b></color>     <size=17><color=#9AB0C6>{L("K / D / HS%", "K / D / HS%")}</color></size>");
            for (int i = 0; i < r.Count; i++)
            {
                if (r[i].Team != TacticalTeam.Blue) continue;
                int hsPct = r[i].Kills > 0 ? Mathf.RoundToInt((r[i].Headshots * 100f) / r[i].Kills) : 0;
                string tag = r[i].IsPlayer ? "▶ " : "   ";
                string mvpBadge = (i == mvpIdx) ? " <color=#FAC247>★ MVP</color>" : string.Empty;
                string alive = (!includeReward && !r[i].Alive) ? L(" <color=#8092A6>[ELENDİ]</color>", " <color=#8092A6>[DEAD]</color>") : string.Empty;
                _sb.AppendLine($"{tag}{r[i].Name,-11}   {r[i].Kills,2} / {r[i].Deaths,2} / %{hsPct,3}{mvpBadge}{alive}");
            }

            _sb.AppendLine();
            _sb.AppendLine($"<color=#F57056><b>{L("KIRMIZI TİM (4)", "RED TEAM (4)")} — {_match.RedRounds}</b></color>     <size=17><color=#9AB0C6>{L("K / D / HS%", "K / D / HS%")}</color></size>");
            for (int i = 0; i < r.Count; i++)
            {
                if (r[i].Team != TacticalTeam.Red) continue;
                int hsPct = r[i].Kills > 0 ? Mathf.RoundToInt((r[i].Headshots * 100f) / r[i].Kills) : 0;
                string mvpBadge = (i == mvpIdx) ? " <color=#FAC247>★ MVP</color>" : string.Empty;
                string alive = (!includeReward && !r[i].Alive) ? L(" <color=#8092A6>[ELENDİ]</color>", " <color=#8092A6>[DEAD]</color>") : string.Empty;
                _sb.AppendLine($"   {r[i].Name,-11}   {r[i].Kills,2} / {r[i].Deaths,2} / %{hsPct,3}{mvpBadge}{alive}");
            }

            if (includeReward)
            {
                _sb.AppendLine();
                _sb.Append($"<color=#FAC247><b>{L("MAÇ ÖDÜLÜ", "MATCH REWARD")}: +{_match.LastReward} ₺</b></color>   ·   <color=#33D1BF><b>+{_match.LastEarnedCareerXp} {L("Kariyer XP", "Career XP")}</b></color>");
            }

            target.text = _sb.ToString();
        }

        // ================================================================ Flagship Mobile UI Builder

        private void Build()
        {
            OurWorldUiKit.EnsureInitialized();

            _root = new GameObject("Canvas_TacticalArenaHud");
            _root.transform.SetParent(transform, false);
            _root.layer = LayerMask.NameToLayer("UI");
            Canvas c = _root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 180;
            CanvasScaler cs = _root.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            _root.AddComponent<GraphicRaycaster>();

            _damageFlash = CreateRawBox("DamageFlash", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f), Color.clear);
            _damageFlash.raycastTarget = false;
            _flashbangOverlay = CreateRawBox("FlashbangWhiteout", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f), Color.clear);
            _flashbangOverlay.raycastTarget = false;

            BuildSniperScopeOverlay();
            BuildDynamicCrosshair();
            BuildDirectionalDamageArc();

            _safeRoot = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            BuildTopScorebar(_safeRoot);
            BuildTacticalRadar(_safeRoot);
            BuildTopRightUtilityBar(_safeRoot);
            BuildBottomUnifiedDock(_safeRoot);
            BuildRightThumbCombatArc(_safeRoot);
            BuildContextualBars(_safeRoot);

            BuildBuyModal(_root.transform);
            BuildScoreboardModal(_root.transform);
            BuildEndModal(_root.transform);
            FitModals();
        }

        private void BuildTopScorebar(Transform parent)
        {
            GameObject bar = new GameObject("TopBar4v4", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)bar.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -12f);
            rt.sizeDelta = new Vector2(540f, 68f);
            Image bg = OurWorldUiKit.ApplyRounded(bar.GetComponent<Image>(), OurWorldUiKit.CardSprite, new Color(0.055f, 0.082f, 0.135f, 0.88f));
            bg.raycastTarget = false;
            OurWorldUiKit.AddCardDropShadow(bar.transform, 16f, -6f, 0.48f);
            OurWorldUiKit.AddHairlineBorder(bar.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            // Blue side
            Image bAcc = CreateRawBox("BlueAccent", bar.transform, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(5f, 44f), OurWorldUiKit.AccentSky);
            bAcc.raycastTarget = false;
            _blueScoreTxt = CreateHudText("BlueScore", bar.transform, new Vector2(-118f, 0f), new Vector2(58f, 52f), 36, OurWorldUiKit.AccentSky, TextAnchor.MiddleCenter, displayFont: true);
            for (int i = 0; i < 4; i++)
            {
                _bluePips[i] = CreateHudText("BPip" + i, bar.transform, new Vector2(-240f + i * 24f, 0f), new Vector2(24f, 28f), 18, OurWorldUiKit.AccentSky, TextAnchor.MiddleCenter);
            }

            // Center Timer Pill
            GameObject tBox = new GameObject("TimerBox", typeof(RectTransform), typeof(Image));
            tBox.transform.SetParent(bar.transform, false);
            RectTransform trt = (RectTransform)tBox.transform;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(166f, 56f);
            _timerBg = OurWorldUiKit.ApplyRounded(tBox.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.08f, 0.12f, 0.20f, 0.96f));
            _timerBg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(tBox.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);

            _timerTxt = CreateHudText("Timer", tBox.transform, new Vector2(0f, 10f), new Vector2(158f, 30f), 24, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, displayFont: true);
            _roundSubTxt = CreateHudText("RoundSub", tBox.transform, new Vector2(0f, -15f), new Vector2(158f, 20f), 13, OurWorldUiKit.TextSecondary, TextAnchor.MiddleCenter);

            // Red side
            Image rAcc = CreateRawBox("RedAccent", bar.transform, new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(5f, 44f), OurWorldUiKit.AccentCoral);
            rAcc.raycastTarget = false;
            _redScoreTxt = CreateHudText("RedScore", bar.transform, new Vector2(118f, 0f), new Vector2(58f, 52f), 36, OurWorldUiKit.AccentCoral, TextAnchor.MiddleCenter, displayFont: true);
            for (int i = 0; i < 4; i++)
            {
                _redPips[i] = CreateHudText("RPip" + i, bar.transform, new Vector2(168f + i * 24f, 0f), new Vector2(24f, 28f), 18, OurWorldUiKit.AccentCoral, TextAnchor.MiddleCenter);
            }

            // Banners cleanly below scorebar (non-blocking)
            _banner = CreateHudText("Banner", parent, new Vector2(0f, -100f), new Vector2(760f, 36f), 20, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, anchor: new Vector2(0.5f, 1f));
            _streakTxt = CreateHudText("StreakBanner", parent, new Vector2(0f, -142f), new Vector2(680f, 44f), 32, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, anchor: new Vector2(0.5f, 1f), displayFont: true);
            _streakTxt.enabled = false;
        }

        private void BuildTacticalRadar(Transform parent)
        {
            GameObject bgGo = new GameObject("TacticalRadar", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)bgGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(100f, -80f);
            rt.sizeDelta = new Vector2(RadarW, RadarH);
            Image bg = OurWorldUiKit.ApplyRounded(bgGo.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.05f, 0.08f, 0.13f, 0.86f));
            bg.raycastTarget = false;
            OurWorldUiKit.AddCardDropShadow(bgGo.transform, 14f, -6f, 0.44f);
            OurWorldUiKit.AddHairlineBorder(bgGo.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.35f));

            Color wallCol = new Color(0.48f, 0.58f, 0.70f, 0.72f);
            float ms = TacticalArenaMap.MapScale;
            float sx = (RadarW * 0.90f) / (TacticalArenaMap.HalfWidth * 2f);
            float sz = (RadarH * 0.90f) / (TacticalArenaMap.HalfDepth * 2f);
            CreateRawBox("RWallL1", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2(-10.5f * ms * sx, -7.8f * ms * sz), new Vector2(3.5f, 8.4f * ms * sz), wallCol).raycastTarget = false;
            CreateRawBox("RWallL2", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2(-10.5f * ms * sx,  7.8f * ms * sz), new Vector2(3.5f, 8.4f * ms * sz), wallCol).raycastTarget = false;
            CreateRawBox("RWallR1", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2( 10.5f * ms * sx, -7.8f * ms * sz), new Vector2(3.5f, 8.4f * ms * sz), wallCol).raycastTarget = false;
            CreateRawBox("RWallR2", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2( 10.5f * ms * sx,  7.8f * ms * sz), new Vector2(3.5f, 8.4f * ms * sz), wallCol).raycastTarget = false;
            CreateRawBox("RMidDoor", bgGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 3f), new Color(0.75f, 0.62f, 0.42f, 0.75f)).raycastTarget = false;

            Color siteZoneCol = new Color(0.98f, 0.76f, 0.24f, 0.22f);
            CreateRawBox("SiteAZone", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2(-20f * ms * sx, 9f * ms * sz), new Vector2(24f, 20f), siteZoneCol).raycastTarget = false;
            CreateRawBox("SiteBZone", bgGo.transform, new Vector2(0.5f, 0.5f), new Vector2( 20f * ms * sx, 9f * ms * sz), new Vector2(24f, 20f), siteZoneCol).raycastTarget = false;
            Text siteA = CreateHudText("SiteA", bgGo.transform, new Vector2(-20f * ms * sx, 9f * ms * sz), new Vector2(22f, 22f), 15, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, displayFont: true);
            siteA.text = "A";
            Text siteB = CreateHudText("SiteB", bgGo.transform, new Vector2( 20f * ms * sx, 9f * ms * sz), new Vector2(22f, 22f), 15, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, displayFont: true);
            siteB.text = "B";

            _radarBotDots.Clear();
            for (int i = 0; i < 8; i++)
            {
                Image dot = CreateRawBox("BotDot" + i, bgGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(9f, 9f), Color.white);
                dot.sprite = OurWorldUiKit.CircleSprite;
                dot.raycastTarget = false;
                dot.gameObject.SetActive(false);
                _radarBotDots.Add(dot);
            }

            Image bDot = CreateRawBox("BombDot", bgGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f), OurWorldUiKit.AccentGold);
            bDot.sprite = OurWorldUiKit.CircleSprite;
            bDot.raycastTarget = false;
            bDot.gameObject.SetActive(false);
            _radarBombDot = bDot.rectTransform;

            Image pDot = CreateRawBox("PlayerDot", bgGo.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f), OurWorldUiKit.AccentTeal);
            pDot.sprite = OurWorldUiKit.CircleSprite;
            pDot.raycastTarget = false;
            _radarPlayerDot = pDot.rectTransform;

            // Zone Callout Pill neatly below radar
            GameObject zGo = new GameObject("ZoneCalloutBg", typeof(RectTransform), typeof(Image));
            zGo.transform.SetParent(parent, false);
            RectTransform zrt = (RectTransform)zGo.transform;
            zrt.anchorMin = zrt.anchorMax = new Vector2(0f, 1f);
            zrt.pivot = new Vector2(0.5f, 0.5f);
            zrt.anchoredPosition = new Vector2(100f, -166f);
            zrt.sizeDelta = new Vector2(RadarW, 28f);
            Image zImg = OurWorldUiKit.ApplyRounded(zGo.GetComponent<Image>(), OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.14f, 0.88f));
            zImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(zGo.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.BorderSubtle);
            _zoneTxt = OurWorldUiKit.CreateStretchText("ZoneTxt", zGo.transform, "", 13, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, 8f, 2f);

            // Ally Radio Callout pill cleanly underneath
            _radioRoot = new GameObject("RadioBanner", typeof(RectTransform), typeof(Image));
            _radioRoot.transform.SetParent(parent, false);
            RectTransform rrt = (RectTransform)_radioRoot.transform;
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0f, 1f);
            rrt.anchoredPosition = new Vector2(16f, -188f);
            rrt.sizeDelta = new Vector2(360f, 34f);
            Image rImg = OurWorldUiKit.ApplyRounded(_radioRoot.GetComponent<Image>(), OurWorldUiKit.PillSprite, new Color(0.05f, 0.09f, 0.15f, 0.84f));
            rImg.raycastTarget = false;
            _radioTxt = OurWorldUiKit.CreateStretchText("RadioText", _radioRoot.transform, "", 14, FontStyle.Normal, OurWorldUiKit.AccentSky, TextAnchor.MiddleLeft, 14f, 2f);
            _radioTxt.supportRichText = true;
            _radioRoot.SetActive(false);
        }

        private void BuildTopRightUtilityBar(Transform parent)
        {
            // Single sleek, non-overlapping top-right utility pill row (Auto-Fire, FPS/TPS, Score, Exit)
            GameObject bar = new GameObject("TopRightUtilityRow", typeof(RectTransform));
            bar.transform.SetParent(parent, false);
            RectTransform brt = (RectTransform)bar.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-16f, -12f);
            brt.sizeDelta = new Vector2(404f, 50f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button autoBtn = OurWorldUiKit.CreatePillButton("BtnAutoFire", bar.transform, L("Oto: Açık", "Auto: On"), 15,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, OurWorldUiKit.BorderSubtle, out _autoFireLabel, () => _match?.ToggleAutoFire());
            _autoFireBg = autoBtn.GetComponent<Image>();

            OurWorldUiKit.CreatePillButton("BtnCamMode", bar.transform, "FPS", 16,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _camToggleLabel, () => _match?.ToggleCameraPerspective());

            OurWorldUiKit.CreatePillButton("BtnScore", bar.transform, L("Skor", "Score"), 16,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _, () => { _scoreboardToggled = !_scoreboardToggled; });

            OurWorldUiKit.CreatePillButton("BtnExitArenaTop", bar.transform, L("✕ Çık", "✕ Exit"), 16,
                new Color(0.46f, 0.14f, 0.16f, 0.94f), OurWorldUiKit.TextPrimary, new Color(OurWorldUiKit.AccentCoral.r, OurWorldUiKit.AccentCoral.g, OurWorldUiKit.AccentCoral.b, 0.45f),
                out _, () => _match?.RequestExitArena());

            // Compact non-blocking 3-line Kill Feed below top-right utility row
            _feed = CreateHudText("Feed", parent, new Vector2(-18f, -72f), new Vector2(360f, 96f), 17, OurWorldUiKit.TextPrimary, TextAnchor.UpperRight, anchor: new Vector2(1f, 1f));
            _feed.supportRichText = true;
            _feed.lineSpacing = 1.15f;
        }

        private void BuildBottomUnifiedDock(Transform parent)
        {
            // Sleek centered bottom tactical bar: [Vitals ♥/🛡/₺] + [Tappable Weapon/Ammo] + [HE / Sis / Flaş]
            // 100% clear of Left Virtual Joystick and Right Fire/ADS Thumb Arc!
            GameObject dock = new GameObject("BottomTacticalDock", typeof(RectTransform));
            dock.transform.SetParent(parent, false);
            RectTransform drt = (RectTransform)dock.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0.5f, 0f);
            drt.pivot = new Vector2(0.5f, 0f);
            drt.anchoredPosition = new Vector2(0f, 14f);
            drt.sizeDelta = new Vector2(686f, 64f);

            HorizontalLayoutGroup hlg = dock.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            hlg.childAlignment = TextAnchor.MiddleCenter;

            // 1. Vitals Card (HP + Armor + Cash)
            GameObject vit = new GameObject("VitalsBg", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            vit.transform.SetParent(dock.transform, false);
            vit.GetComponent<LayoutElement>().preferredWidth = 206f;
            ((RectTransform)vit.transform).sizeDelta = new Vector2(206f, 64f);
            Image vitImg = OurWorldUiKit.ApplyRounded(vit.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.055f, 0.082f, 0.135f, 0.88f));
            vitImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(vit.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            _vitals = OurWorldUiKit.CreateStretchText("Vitals", vit.transform, "♥ 100 · ₺1200", 20, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter, 10f, 4f);
            _vitals.supportRichText = true;
            _vitals.resizeTextForBestFit = true;
            _vitals.resizeTextMinSize = 15;
            _vitals.resizeTextMaxSize = 20;

            // 2. Tappable Weapon & Ammo Card (Tap to cycle weapon!)
            GameObject ammo = new GameObject("AmmoBg", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            ammo.transform.SetParent(dock.transform, false);
            ammo.GetComponent<LayoutElement>().preferredWidth = 248f;
            ((RectTransform)ammo.transform).sizeDelta = new Vector2(248f, 64f);
            Image ammoImg = OurWorldUiKit.ApplyRounded(ammo.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.075f, 0.112f, 0.180f, 0.92f));
            OurWorldUiKit.AddHairlineBorder(ammo.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.36f));
            Button wpnCycleBtn = ammo.GetComponent<Button>();
            wpnCycleBtn.targetGraphic = ammoImg;
            wpnCycleBtn.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); _match?.CycleWeapon(); });
            ammo.AddComponent<UiButtonFeedback>().Configure(wpnCycleBtn, ammoImg);

            _activeWeaponIcon = CreateIconImage("WeaponPreviewIcon", ammo.transform, OurWorldItemIcons.Get(OurWorldIconId.WeaponPistol), new Vector2(-60f, 0f), new Vector2(104f, 46f));
            _ammo = OurWorldUiKit.CreateStretchText("Ammo", ammo.transform, "24/24", 21, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleRight, 12f, 4f);
            _ammo.rectTransform.offsetMin = new Vector2(114f, 4f);
            _ammo.supportRichText = true;

            // 3. Compact 3 Grenade Pills (HE / Smoke / Flash)
            for (int i = 0; i < 3; i++)
            {
                TacticalGrenadeType gt = (TacticalGrenadeType)i;
                Button nb = OurWorldUiKit.CreatePillButton("BtnNade" + i, dock.transform, "HE ×1", 13,
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _nadeBtnLabels[i], () =>
                    {
                        GameFeelAudio.PlayUiClick();
                        _match?.ThrowGrenade(gt);
                    });
                nb.gameObject.AddComponent<LayoutElement>().preferredWidth = 66f;
                ((RectTransform)nb.transform).sizeDelta = new Vector2(66f, 64f);
                OurWorldItemIcons.AttachTopIcon(nb.transform, OurWorldItemIcons.GetForGrenade(gt), new Vector2(28f, 28f), 5f);
                _nadeBtnLabels[i].rectTransform.offsetMin = new Vector2(4f, 4f);
                _nadeBtnLabels[i].rectTransform.offsetMax = new Vector2(-4f, -34f);
                _nadeBtnBgs[i] = nb.GetComponent<Image>();
            }
        }

        private void BuildRightThumbCombatArc(Transform parent)
        {
            _liveControlsGroup = new GameObject("CombatThumbArc", typeof(RectTransform));
            _liveControlsGroup.transform.SetParent(parent, false);
            RectTransform groupRt = (RectTransform)_liveControlsGroup.transform;
            groupRt.anchorMin = Vector2.zero;
            groupRt.anchorMax = Vector2.one;
            groupRt.offsetMin = groupRt.offsetMax = Vector2.zero;

            // 1. Primary HUGE Drag-to-Aim FIRE Circle Button (168x168 bottom-right!)
            GameObject fireGo = new GameObject("BtnFire", typeof(RectTransform), typeof(Image));
            fireGo.transform.SetParent(_liveControlsGroup.transform, false);
            RectTransform frt = (RectTransform)fireGo.transform;
            frt.anchorMin = frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(1f, 0f);
            frt.anchoredPosition = new Vector2(-28f, 34f);
            frt.sizeDelta = new Vector2(168f, 168f);
            Color fireBase = new Color(0.86f, 0.24f, 0.20f, 0.90f);
            Color firePressed = new Color(1.00f, 0.36f, 0.26f, 0.98f);
            Image fireBg = OurWorldUiKit.ApplyRounded(fireGo.GetComponent<Image>(), OurWorldUiKit.CircleSprite, fireBase);
            OurWorldUiKit.AddCardDropShadow(fireGo.transform, 18f, -6f, 0.50f);
            OurWorldUiKit.AddHairlineBorder(fireGo.transform, OurWorldUiKit.CircleOutlineSprite, new Color(1f, 0.84f, 0.72f, 0.65f));
            _fireBtnLabel = OurWorldUiKit.CreateStretchText("Label", fireGo.transform, L("ATEŞ", "FIRE"), 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, 10f, 10f);
            OurWorldUiKit.UseDisplayFont(_fireBtnLabel);
            fireGo.AddComponent<TacticalFireDragHandler>().Configure(_match, fireBg, fireBase, firePressed);

            // 2. ADS / Sniper Scope Button (112x112 left of Fire)
            Button adsBtn = CreateCircleCombatBtn("BtnAds", _liveControlsGroup.transform, new Vector2(-214f, 44f), 112f, L("NİŞAN", "AIM"), 18,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.45f),
                out _adsBtnLabel, out _adsBtnBg, () => _match?.TriggerSecondaryAction());

            // 3. Reload Button (88x88 above ADS)
            Button relBtn = CreateCircleCombatBtn("BtnReload", _liveControlsGroup.transform, new Vector2(-226f, 174f), 88f, L("DOLDUR", "RELOAD"), 13,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle,
                out Text relLbl, out _, () => _match?.StartReload());
            OurWorldItemIcons.AttachTopIcon(relBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.ActionReload), new Vector2(30f, 30f), 10f);
            relLbl.rectTransform.offsetMax = new Vector2(-6f, -38f);

            // 4. Jump Button (92x92 above Fire)
            Button jmpBtn = CreateCircleCombatBtn("BtnJump", _liveControlsGroup.transform, new Vector2(-34f, 224f), 92f, L("ZIPLA", "JUMP"), 14,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle,
                out Text jmpLbl, out _, () => _match?.TriggerJump());
            OurWorldItemIcons.AttachTopIcon(jmpBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.ActionJump), new Vector2(30f, 30f), 10f);
            jmpLbl.rectTransform.offsetMax = new Vector2(-6f, -40f);

            // 5. Crouch Button (88x88 between Jump & Reload)
            Button crBtn = CreateCircleCombatBtn("BtnCrouch", _liveControlsGroup.transform, new Vector2(-138f, 238f), 88f, L("EĞİL", "CROUCH"), 13,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle,
                out _crouchBtnLabel, out _crouchBtnBg, () => _match?.ToggleCrouch());
            OurWorldItemIcons.AttachTopIcon(crBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.StanceCrouch), new Vector2(28f, 28f), 10f);
            _crouchBtnLabel.rectTransform.offsetMax = new Vector2(-6f, -38f);
        }

        private void BuildContextualBars(Transform parent)
        {
            // Buy-phase Quick Action Row (Buy Menu + Ready!) — ONLY shown during Buy phase when Buy Menu is closed
            _buyQuickBar = new GameObject("BuyQuickBar", typeof(RectTransform));
            _buyQuickBar.transform.SetParent(parent, false);
            RectTransform bqrt = (RectTransform)_buyQuickBar.transform;
            bqrt.anchorMin = bqrt.anchorMax = new Vector2(0.5f, 1f);
            bqrt.pivot = new Vector2(0.5f, 1f);
            bqrt.anchoredPosition = new Vector2(0f, -92f);
            bqrt.sizeDelta = new Vector2(360f, 56f);
            HorizontalLayoutGroup bqh = _buyQuickBar.AddComponent<HorizontalLayoutGroup>();
            bqh.spacing = 12f;
            bqh.childControlWidth = bqh.childControlHeight = true;
            bqh.childForceExpandWidth = bqh.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("BtnBuy", _buyQuickBar.transform, L("🛒 SATIN AL", "🛒 BUY"), 18,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () => SetBuyMenu(true));
            OurWorldUiKit.CreatePillButton("BtnReady", _buyQuickBar.transform, L("▶ HAZIR!", "▶ READY!"), 18,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () => _match?.SkipBuyPhase());

            // C4 Plant Contextual Button (above bottom dock, ONLY visible while on bombsite)
            _plantBtn = OurWorldUiKit.CreatePillButton("BtnPlant", parent, L("💣 C4 KUR", "💣 PLANT C4"), 20,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _plantBtnLabel, () => _match?.TogglePlayerPlant());
            RectTransform prt = (RectTransform)_plantBtn.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.anchoredPosition = new Vector2(0f, 92f);
            prt.sizeDelta = new Vector2(226f, 58f);
            _plantBtn.gameObject.SetActive(false);

            // Objective Progress Bar (Plant / Defuse)
            GameObject objBg = new GameObject("ObjectiveBarBg", typeof(RectTransform), typeof(Image));
            objBg.transform.SetParent(parent, false);
            RectTransform ort = (RectTransform)objBg.transform;
            ort.anchorMin = ort.anchorMax = ort.pivot = new Vector2(0.5f, 0.5f);
            ort.anchoredPosition = new Vector2(0f, -135f);
            ort.sizeDelta = new Vector2(420f, 42f);
            Image obImg = OurWorldUiKit.ApplyRounded(objBg.GetComponent<Image>(), OurWorldUiKit.PillSprite, new Color(0.05f, 0.08f, 0.13f, 0.92f));
            obImg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(objBg.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.AccentGold);
            _objBarRoot = objBg;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(objBg.transform, false);
            RectTransform frt = (RectTransform)fillGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(5f, 5f); frt.offsetMax = new Vector2(-5f, -5f);
            _objBarFill = OurWorldUiKit.ApplyRounded(fillGo.GetComponent<Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.AccentGold);
            _objBarFill.type = Image.Type.Filled;
            _objBarFill.fillMethod = Image.FillMethod.Horizontal;
            _objBarFill.raycastTarget = false;
            _objBarLabel = OurWorldUiKit.CreateStretchText("ObjLbl", objBg.transform, "", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _objBarRoot.SetActive(false);

            // Spectator Overlay Bar
            GameObject specBg = new GameObject("SpectatorBar", typeof(RectTransform), typeof(Image));
            specBg.transform.SetParent(parent, false);
            RectTransform srt = (RectTransform)specBg.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0f, 92f);
            srt.sizeDelta = new Vector2(660f, 66f);
            OurWorldUiKit.ApplyRounded(specBg.GetComponent<Image>(), OurWorldUiKit.CardSprite, new Color(0.055f, 0.085f, 0.145f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(specBg.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.AccentSky);
            _specRoot = specBg;

            _specLabel = OurWorldUiKit.CreateStretchText("SpecLbl", specBg.transform, "", 19, FontStyle.Bold, OurWorldUiKit.AccentSky, TextAnchor.MiddleLeft, 22f, 4f);
            _specLabel.rectTransform.offsetMax = new Vector2(-264f, -4f);

            Button nextBtn = OurWorldUiKit.CreatePillButton("BtnSpecNext", specBg.transform, L("DEĞİŞTİR", "NEXT"), 16,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal, out _, () => _match?.CycleSpectateTarget());
            RectTransform nrt = (RectTransform)nextBtn.transform;
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(1f, 0.5f);
            nrt.anchoredPosition = new Vector2(-128f, 0f);
            nrt.sizeDelta = new Vector2(130f, 48f);

            Button spBtn = OurWorldUiKit.CreatePillButton("BtnSpecFast", specBg.transform, "2x", 16,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _specSpeedBtnLabel, () => _match?.ToggleFastForwardSpectate());
            RectTransform sprt = (RectTransform)spBtn.transform;
            sprt.anchorMin = sprt.anchorMax = sprt.pivot = new Vector2(1f, 0.5f);
            sprt.anchoredPosition = new Vector2(-14f, 0f);
            sprt.sizeDelta = new Vector2(104f, 48f);
            _specRoot.SetActive(false);
        }

        private void BuildDirectionalDamageArc()
        {
            GameObject piv = new GameObject("DamageArcPivot", typeof(RectTransform));
            piv.transform.SetParent(_root.transform, false);
            _damageArcPivot = (RectTransform)piv.transform;
            _damageArcPivot.anchorMin = _damageArcPivot.anchorMax = new Vector2(0.5f, 0.5f);
            _damageArcPivot.anchoredPosition = Vector2.zero;

            _damageArcImg = CreateRawBox("ArcBar", _damageArcPivot, new Vector2(0.5f, 0.5f), new Vector2(0f, 118f), new Vector2(92f, 12f), new Color(1f, 0.16f, 0.14f, 0f));
            _damageArcImg.sprite = OurWorldUiKit.PillSprite;
            _damageArcImg.raycastTarget = false;
        }

        private void BuildDynamicCrosshair()
        {
            _crosshairRoot = new GameObject("CrosshairRoot", typeof(RectTransform));
            _crosshairRoot.transform.SetParent(_root.transform, false);
            RectTransform rt = (RectTransform)_crosshairRoot.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            Color chCol = new Color(0.28f, 1.00f, 0.56f, 0.95f);
            Image iT = CreateRawBox("ChT", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(3f, 11f), chCol);
            Image iB = CreateRawBox("ChB", rt, new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(3f, 11f), chCol);
            Image iL = CreateRawBox("ChL", rt, new Vector2(0.5f, 0.5f), new Vector2(-12f, 0f), new Vector2(11f, 3f), chCol);
            Image iR = CreateRawBox("ChR", rt, new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), new Vector2(11f, 3f), chCol);
            Image iD = CreateRawBox("ChDot", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3.5f, 3.5f), chCol);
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

            _hitmarker = CreateHudText("Hit", _root.transform, Vector2.zero, new Vector2(84f, 84f), 46, Color.white, TextAnchor.MiddleCenter);
            _hitmarker.text = "✕";
            _hitmarker.enabled = false;

            Image relBg = CreateRawBox("CrosshairReloadBg", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -48f), new Vector2(114f, 8f), new Color(0.05f, 0.07f, 0.11f, 0.86f));
            relBg.sprite = OurWorldUiKit.PillSprite;
            relBg.raycastTarget = false;
            _reloadBarRoot = relBg.gameObject;
            _reloadBarFill = CreateRawBox("Fill", relBg.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 4f), OurWorldUiKit.AccentGold);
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
            CreateRawBox("MaskL", rt, new Vector2(0f, 0.5f), new Vector2(260f, 0f), new Vector2(520f, 1200f), mask).raycastTarget = false;
            CreateRawBox("MaskR", rt, new Vector2(1f, 0.5f), new Vector2(-260f, 0f), new Vector2(520f, 1200f), mask).raycastTarget = false;
            CreateRawBox("MaskT", rt, new Vector2(0.5f, 1f), new Vector2(0f, -65f), new Vector2(1200f, 130f), mask).raycastTarget = false;
            CreateRawBox("MaskB", rt, new Vector2(0.5f, 0f), new Vector2(0f, 65f), new Vector2(1200f, 130f), mask).raycastTarget = false;

            Color lineCol = new Color(0.05f, 0.06f, 0.08f, 0.95f);
            CreateRawBox("ScopeH", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 2f), lineCol).raycastTarget = false;
            CreateRawBox("ScopeV", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 900f), lineCol).raycastTarget = false;
            CreateRawBox("ScopeRedDot", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 0.16f, 0.14f, 0.95f)).raycastTarget = false;
            _scopeRoot.SetActive(false);
        }

        private void BuildBuyModal(Transform canvasRoot)
        {
            _buyModalRoot = CreateModalScrim("BuyModalScrim", canvasRoot);
            RectTransform modalSafe = OurWorldUiKit.EnsureSafeAreaContainer(_buyModalRoot.transform);

            GameObject card = CreateGlassModalCard("BuyPanel", modalSafe, new Vector2(1060f, 710f), OurWorldUiKit.AccentGold);
            _buyCardRect = (RectTransform)card.transform;

            Text hdr = OurWorldUiKit.CreateText("BuyTitle", card.transform, L("4v4 CEPHANELİK & SATIN ALMA", "4v4 LOADOUT & BUY MENU"), 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(hdr);
            RectTransform hrt = hdr.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(30f, -18f); hrt.sizeDelta = new Vector2(-360f, 44f);

            _buyMoney = OurWorldUiKit.CreateText("Money", card.transform, "₺ 1200", 21, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight);
            _buyMoney.supportRichText = true;
            OurWorldUiKit.UseDisplayFont(_buyMoney);
            RectTransform mrt = _buyMoney.rectTransform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(1f, 1f);
            mrt.anchoredPosition = new Vector2(-88f, -18f); mrt.sizeDelta = new Vector2(530f, 44f);

            Button closeBtn = OurWorldUiKit.CreateCircularIconButton("BtnCloseBuy", card.transform, OurWorldUiKit.IconClose, 52f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, () => SetBuyMenu(false));
            RectTransform crt = (RectTransform)closeBtn.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
            crt.anchoredPosition = new Vector2(-22f, -16f);

            // 6 Weapons (2 rows x 3 columns)
            for (int i = 0; i < 6; i++)
            {
                int wIdx = i;
                Vector2 pos = new Vector2(-334f + (i % 3) * 334f, 174f - (i / 3) * 164f);
                Button b = CreateSubCardButton("BuyW" + i, card.transform, pos, new Vector2(314f, 150f), OurWorldUiKit.SurfaceBg, () => _match?.BuyWeapon(wIdx));
                OurWorldItemIcons.AttachTopIcon(b.transform, OurWorldItemIcons.GetForTacticalWeapon((TacticalWeaponId)i), new Vector2(174f, 68f), 8f);
                _buyWeaponLabels[i] = OurWorldUiKit.CreateStretchText("Label", b.transform, "", 18, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.LowerCenter, 10f, 8f);
                _buyWeaponLabels[i].supportRichText = true;
            }

            // 5 Gear & Utility Cards (1 row x 5 columns)
            OurWorldIconId[] gearIcons = { OurWorldIconId.ArmorVest, OurWorldIconId.ArmorHelmet, OurWorldIconId.GrenadeHe, OurWorldIconId.GrenadeSmoke, OurWorldIconId.GrenadeFlash };
            for (int i = 0; i < 5; i++)
            {
                int gIdx = i;
                Vector2 pos = new Vector2(-404f + i * 202f, -152f);
                Button b = CreateSubCardButton("BuyG" + i, card.transform, pos, new Vector2(190f, 122f), new Color(0.09f, 0.15f, 0.23f, 0.96f), () =>
                {
                    if (gIdx == 0) _match?.BuyArmor(false);
                    else if (gIdx == 1) _match?.BuyArmor(true);
                    else _match?.BuyGrenade((TacticalGrenadeType)(gIdx - 2));
                });
                OurWorldItemIcons.AttachTopIcon(b.transform, OurWorldItemIcons.Get(gearIcons[i]), new Vector2(48f, 48f), 8f);
                _buyGearLabels[i] = OurWorldUiKit.CreateStretchText("Label", b.transform, "", 15, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.LowerCenter, 8f, 8f);
                _buyGearLabels[i].supportRichText = true;
            }

            // Bottom Action Row (Auto Full-Buy, VIP Skins, Start Round!)
            GameObject footRow = new GameObject("BuyFooterRow", typeof(RectTransform));
            footRow.transform.SetParent(card.transform, false);
            RectTransform frt = (RectTransform)footRow.transform;
            frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(1f, 0f); frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 22f); frt.sizeDelta = new Vector2(-60f, 64f);
            HorizontalLayoutGroup fh = footRow.AddComponent<HorizontalLayoutGroup>();
            fh.spacing = 16f; fh.childControlWidth = fh.childControlHeight = true;
            fh.childForceExpandWidth = fh.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("BtnAutoBuy", footRow.transform, L("⚡ OTOMATİK AL", "⚡ AUTO FULL-BUY"), 19,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () => _match?.AutoBuyBestLoadout());

            OurWorldUiKit.CreatePillButton("BtnWeaponSkin", footRow.transform, L("★ VIP SİLAH SKİNLERİ", "★ VIP WEAPON SKINS"), 18,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGold, out _buySkinBtnLabel, () =>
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
                });

            OurWorldUiKit.CreatePillButton("BtnBuyReady", footRow.transform, L("▶ MAÇI BAŞLAT", "▶ START ROUND"), 20,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () => _match?.SkipBuyPhase());

            _buyModalRoot.SetActive(false);
        }

        private void BuildScoreboardModal(Transform canvasRoot)
        {
            _scoreboardModalRoot = CreateModalScrim("ScoreboardScrim", canvasRoot);
            RectTransform modalSafe = OurWorldUiKit.EnsureSafeAreaContainer(_scoreboardModalRoot.transform);
            GameObject card = CreateGlassModalCard("ScoreboardPanel", modalSafe, new Vector2(820f, 540f), OurWorldUiKit.AccentSky);
            _scoreboardCardRect = (RectTransform)card.transform;

            Button cl = OurWorldUiKit.CreateCircularIconButton("BtnCloseScore", card.transform, OurWorldUiKit.IconClose, 52f, 20f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, () => { _scoreboardToggled = false; _scoreboardHeld = false; });
            RectTransform clrt = (RectTransform)cl.transform;
            clrt.anchorMin = clrt.anchorMax = clrt.pivot = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-20f, -18f);

            _scoreboardText = OurWorldUiKit.CreateStretchText("SbText", card.transform, "", 23, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft, 34f, 28f);
            _scoreboardText.supportRichText = true;
            _scoreboardText.lineSpacing = 1.24f;
            _scoreboardModalRoot.SetActive(false);
        }

        private void BuildEndModal(Transform canvasRoot)
        {
            _endModalRoot = CreateModalScrim("EndScrim", canvasRoot);
            RectTransform modalSafe = OurWorldUiKit.EnsureSafeAreaContainer(_endModalRoot.transform);
            GameObject card = CreateGlassModalCard("EndPanel", modalSafe, new Vector2(880f, 620f), OurWorldUiKit.AccentGold);
            _endCardRect = (RectTransform)card.transform;

            _endHeader = OurWorldUiKit.CreateText("EndHeader", card.transform, "", 32, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            OurWorldUiKit.UseDisplayFont(_endHeader);
            RectTransform hrt = _endHeader.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f); hrt.anchorMax = new Vector2(1f, 1f); hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = new Vector2(0f, -24f); hrt.sizeDelta = new Vector2(-60f, 52f);

            _endBody = OurWorldUiKit.CreateStretchText("EndBody", card.transform, "", 22, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft, 38f, 108f);
            _endBody.rectTransform.offsetMax = new Vector2(-38f, -92f);
            _endBody.supportRichText = true;
            _endBody.lineSpacing = 1.22f;

            GameObject footRow = new GameObject("EndFooter", typeof(RectTransform));
            footRow.transform.SetParent(card.transform, false);
            RectTransform frt = (RectTransform)footRow.transform;
            frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(1f, 0f); frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 24f); frt.sizeDelta = new Vector2(-80f, 66f);
            HorizontalLayoutGroup hlg = footRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f; hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("BtnRematch", footRow.transform, L("▶ TEKRAR OYNA", "▶ PLAY AGAIN"), 22,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () => _match?.StartMatch());
            OurWorldUiKit.CreatePillButton("BtnExitArena", footRow.transform, L("ARENADAN ÇIK", "EXIT ARENA"), 22,
                OurWorldUiKit.AccentRed, OurWorldUiKit.TextPrimary, Color.clear, out _, () => _match?.RequestExitArena());

            _endModalRoot.SetActive(false);
        }

        // ================================================================ Flagship Helpers

        private static GameObject CreateModalScrim(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = OurWorldUiKit.Scrim;
            return go;
        }

        private static GameObject CreateGlassModalCard(string name, Transform parent, Vector2 size, Color glowAccent)
        {
            GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)card.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.62f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, glowAccent, 140f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, new Color(glowAccent.r, glowAccent.g, glowAccent.b, 0.42f));
            return card;
        }

        private static Button CreateSubCardButton(string name, Transform parent, Vector2 pos, Vector2 size, Color bgCol, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image bg = OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, bgCol);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); onClick?.Invoke(); });
            go.AddComponent<UiButtonFeedback>().Configure(btn, bg);
            return btn;
        }

        private static Button CreateCircleCombatBtn(string name, Transform parent, Vector2 bottomRightPos, float diameter,
            string label, int fontSize, Color bgCol, Color textCol, Color borderCol,
            out Text outLabel, out Image outBg, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = bottomRightPos;
            rt.sizeDelta = new Vector2(diameter, diameter);
            outBg = OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), OurWorldUiKit.CircleSprite, bgCol);
            OurWorldUiKit.AddCardDropShadow(go.transform, 14f, -5f, 0.42f);
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.CircleOutlineSprite, borderCol);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = outBg;
            btn.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); onClick?.Invoke(); });
            go.AddComponent<UiButtonFeedback>().Configure(btn, outBg);

            outLabel = OurWorldUiKit.CreateStretchText("Label", go.transform, label, fontSize, FontStyle.Bold, textCol, TextAnchor.MiddleCenter, 6f, 6f);
            outLabel.resizeTextForBestFit = true;
            outLabel.resizeTextMinSize = 11;
            outLabel.resizeTextMaxSize = fontSize;
            return btn;
        }

        private static Image CreateRawBox(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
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

        private static Text CreateHudText(string name, Transform parent, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor align, Vector2? anchor = null, bool displayFont = false)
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
            t.font = displayFont ? OurWorldUiKit.DisplayFont : OurWorldUiKit.BodyBoldFont;
            t.fontSize = fs;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(0f, -1.5f);
            return t;
        }

        private static Image CreateIconImage(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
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
    }
}
