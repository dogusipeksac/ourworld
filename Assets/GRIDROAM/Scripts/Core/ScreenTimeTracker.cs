using System.Text;
using OurWorld.Jobs;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Core
{
    /// <summary>
    /// Logs how long players stay on every screen / activity to Firebase Analytics without touching each panel:
    /// the current "screen" is inferred twice a second from the game state (main menu, open UI panels, sport arena,
    /// driving, fishing, side job, indoors, on foot...).
    ///  - screen_view {screen_name, screen_class}: on every change (Firebase "Pages and screens" report, avg engagement).
    ///  - screen_time {screen_name, duration_sec, session_screen_index}: when the player leaves a screen
    ///    (or the app is backgrounded / closed) — exact seconds per screen; register duration_sec as a custom metric.
    ///  - session_summary {duration_sec, screens}: when the app goes to background or quits.
    /// Time spent with the app paused/backgrounded is never counted.
    /// </summary>
    public sealed class ScreenTimeTracker : MonoBehaviour
    {
        public static ScreenTimeTracker Instance { get; private set; }

        /// <summary>A new state must hold this long before it counts as a screen change (filters 1-frame flicker).</summary>
        private const float SettleSeconds = 0.75f;
        private const float PollInterval = 0.5f;
        private const float MinLoggedSeconds = 1f;

        public string CurrentScreen => _current;

        private string _current;
        private string _currentClass;
        private float _enteredAt;
        private string _pending;
        private float _pendingSince;
        private float _nextPoll;
        private bool _paused;
        private float _sessionStart;
        private int _screensThisSession;
        private bool _langSet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("OurWorld_ScreenTimeTracker");
            DontDestroyOnLoad(go);
            go.AddComponent<ScreenTimeTracker>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _sessionStart = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (_paused) return;
            float now = Time.realtimeSinceStartup;
            if (now < _nextPoll) return;
            _nextPoll = now + PollInterval;

            if (!_langSet && LocalizationService.Instance != null)
            {
                _langSet = true;
                AnalyticsService.SetUserProperty("lang", LocalizationService.IsEnglish ? "en" : "tr");
            }

            string screen = DetectScreen(out string screenClass);
            if (screen == _current)
            {
                _pending = null;
                return;
            }
            if (_current == null)
            {
                Enter(screen, screenClass, now);
                return;
            }
            if (screen != _pending)
            {
                _pending = screen;
                _pendingSince = now;
                return;
            }
            if (now - _pendingSince >= SettleSeconds)
            {
                // The new screen really started when it was first seen, not when it settled.
                float switchAt = _pendingSince;
                Flush(switchAt);
                Enter(screen, screenClass, switchAt);
                _pending = null;
            }
        }

        private void Enter(string screen, string screenClass, float at)
        {
            _current = screen;
            _currentClass = screenClass;
            _enteredAt = at;
            _screensThisSession++;
            AnalyticsService.LogScreenView(screen, screenClass);
        }

        private void Flush(float at)
        {
            if (_current == null) return;
            float dur = at - _enteredAt;
            if (dur >= MinLoggedSeconds)
            {
                AnalyticsService.LogEvent("screen_time",
                    ("screen_name", _current),
                    ("screen_class", _currentClass),
                    ("duration_sec", Mathf.RoundToInt(dur)),
                    ("session_screen_index", _screensThisSession));
            }
            _enteredAt = at;
        }

        private void FlushSession(float now)
        {
            AnalyticsService.LogEvent("session_summary",
                ("duration_sec", Mathf.RoundToInt(now - _sessionStart)),
                ("screens", _screensThisSession),
                ("last_screen", _current ?? "none"));
        }

        private void OnApplicationPause(bool pause) => SetPaused(pause);

        private void OnApplicationFocus(bool focus)
        {
#if !UNITY_EDITOR
            SetPaused(!focus);
#endif
        }

        private void SetPaused(bool pause)
        {
            float now = Time.realtimeSinceStartup;
            if (pause == _paused) return;
            _paused = pause;
            if (pause)
            {
                Flush(now);
                FlushSession(now);
            }
            else
            {
                // Resume: restart the clock on the same screen and count a fresh view.
                _sessionStart = now;
                _screensThisSession = 0;
                _pending = null;
                if (_current != null) Enter(_current, _currentClass, now);
            }
        }

        private void OnApplicationQuit()
        {
            if (_paused) return;
            float now = Time.realtimeSinceStartup;
            Flush(now);
            FlushSession(now);
        }

        // ------------------------------------------------------------------ screen detection

        private static string DetectScreen(out string screenClass)
        {
            screenClass = "menu";
            if (MainMenuController.Instance != null && MainMenuController.Instance.IsOpen) return "main_menu";

            // Modal UI panels (topmost first)
            screenClass = "panel";
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen)
                return StreetGigPanelGame();
            if (RepairMiniGamePanel.Instance != null && RepairMiniGamePanel.Instance.IsOpen) return "minigame_garage_repair";
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) return "panel_phone";
            if (ShopMenuPanel.Instance != null && ShopMenuPanel.Instance.IsOpen) return "panel_shop";
            if (MallUiPanels.Instance != null && MallUiPanels.Instance.IsOpen) return "panel_mall";
            if (BackpackPanelController.Instance != null && BackpackPanelController.Instance.IsOpen) return "panel_backpack";
            if (BarberAndStylePanel.Instance != null && BarberAndStylePanel.Instance.IsOpen) return "panel_barber_style";
            if (DailyQuestsOverlay.Instance != null && DailyQuestsOverlay.Instance.IsOpen) return "panel_daily_quests";
            if (AutoGaragePanelController.Instance != null && AutoGaragePanelController.Instance.IsOpen) return "panel_auto_garage";
            if (AutoDealershipManager.Instance != null && AutoDealershipManager.Instance.IsOpen) return "panel_car_dealer";
            if (FarmWorkshopPanelController.Instance != null && FarmWorkshopPanelController.Instance.IsOpen) return "panel_farm_workshop";
            if (FarmPanelController.Instance != null && FarmPanelController.Instance.IsOpen) return "panel_farm";
            if (HomeDecorPanelController.Instance != null && HomeDecorPanelController.Instance.IsOpen) return "panel_home_decor";
            if (OpenWorldSandboxHubPanel.Instance != null && OpenWorldSandboxHubPanel.Instance.IsOpen) return "panel_sandbox_hub";
            if (PaintPalettePanel.Instance != null && PaintPalettePanel.Instance.IsOpen) return "panel_paint_palette";
            if (SmartNpcInteractionPanel.Instance != null && SmartNpcInteractionPanel.Instance.IsOpen) return "panel_npc_talk";

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null)
            {
                screenClass = "loading";
                return "loading";
            }

            screenClass = "sport";
            if (mode.CurrentMode == ControlMode.ArenaSport && mode.CurrentArenaSport != null)
                return "sport_" + ArenaName(mode.CurrentArenaSport.GetType().Name);
            if (mode.CurrentMode == ControlMode.Tennis) return "sport_tennis";

            screenClass = "activity";
            if (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing) return "activity_fishing";
            JobManager jobs = JobManager.Instance;
            if (jobs != null && jobs.HasActiveJob) return "job_" + JobName(jobs.ActiveJob);

            screenClass = "world";
            switch (mode.CurrentMode)
            {
                case ControlMode.Driving: return "world_driving";
                case ControlMode.Cycling: return "world_cycling";
                case ControlMode.Seated: return "world_seated";
            }
            return InteriorZone.IsPlayerInsideAny ? "world_indoor" : "world_on_foot";
        }

        private static string StreetGigPanelGame()
        {
            return StreetGigPanel.Instance.CurrentKind == StreetGigKind.SimitStand ? "minigame_simit_stand" : "minigame_busking";
        }

        private static string ArenaName(string typeName)
        {
            switch (typeName)
            {
                case "LiveFootballMatch": return "football";
                case "LiveBasketballMatch": return "basketball";
                case "LiveVolleyballMatch": return "volleyball";
                case "TacticalArenaMatch": return "tactical_arena";
            }
            // Fallback: CamelCase type name -> snake_case
            StringBuilder sb = new StringBuilder();
            foreach (char c in typeName)
            {
                if (char.IsUpper(c) && sb.Length > 0) sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static string JobName(JobType t)
        {
            switch (t)
            {
                case JobType.PizzaDelivery: return "pizza_delivery";
                case JobType.Taxi: return "taxi";
                case JobType.StreetCleanup: return "street_cleanup";
                case JobType.HousePainting: return "house_painting";
                default: return t.ToString().ToLowerInvariant();
            }
        }
    }
}
