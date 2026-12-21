#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Pause menu "Bölgeye Işınlan" while a live sport is running (halı saha football) must leave the player
    /// free on foot at the district spawn. Bot mode: fasttravel.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_fasttravel()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            OurWorld.Missions.MissionManager.Instance?.CancelActiveMission(notifyToast: false);
            if (Mode == null || Mode.FootController == null) { Note("INCONCLUSIVE: player unavailable"); yield break; }

            _context = "free roam → district (control)";
            yield return FastTravelCase(null, 1);
            yield return FastTravelCase(null, 0);

            var street = StreetSportsManager.Instance;
            if (street != null)
            {
                _context = "mahalle halı saha pickup → district";
                NeighborhoodWeatherSystem.Instance?.SetWeather(NeighborhoodWeatherState.Clear);
                DayNightCycle.Instance?.SetTimeOfDay(18.5f);
                Time.timeScale = 2.5f;
                street.ForceEvaluateGatheringNow();
                for (int i = 0; i < 30 && street.GatheredCount < StreetSportsCatalog.MinNeighborsToStart; i++) yield return .35f;
                Time.timeScale = 1f;
                if (street.TryStartPickupGame(StreetMatchRuleSet.ThreeCornersPenalty, out string fb))
                {
                    yield return 3f;
                    Note($"pickup state={street.State} mode={Mode.CurrentMode} modal={Mode.IsModalLocked} pos={Mode.FootController.transform.position:F1}");
                    yield return FastTravelCase(null, 1);
                    Note($"pickup state after travel={street.State}");
                    if (street.State == StreetMatchState.Playing || street.State == StreetMatchState.PenaltyKick)
                        Bug("street pickup match still running after fast travel");
                    yield return 4f;
                    Vector3 pAfter = Mode.FootController.transform.position;
                    Note($"4 s later pos={pAfter:F1} state={street.State}");
                }
                else Note("INCONCLUSIVE: pickup refused: " + fb);
            }

            var pitch = Object.FindAnyObjectByType<LiveFootballMatch>();
            if (pitch == null) { Note("INCONCLUSIVE: no LiveFootballMatch in scene"); yield break; }
            _context = "halı saha → district";
            yield return FastTravelCase(pitch, 1);
            _context = "halı saha → district (second time)";
            yield return FastTravelCase(pitch, 0);
        }

        private static IEnumerator FastTravelCase(LiveFootballMatch pitch, int districtIndex)
        {
            var menu = MainMenuController.Instance;
            if (pitch != null)
            {
                Mode.StartArenaSport(pitch);
                yield return 3f;
                Note($"match active={pitch.IsPlayerActive} mode={Mode.CurrentMode}");
            }

            menu.OpenMenu(asPauseMenu: true);
            yield return 1.5f;
            MethodInfo select = typeof(MainMenuController).GetMethod("SelectDistrictCard", BindingFlags.Instance | BindingFlags.NonPublic);
            select?.Invoke(menu, new object[] { districtIndex });
            yield return 1.5f;
            menu.EnterWorldAtDistrict(districtIndex);

            float t = 0f;
            while (MainMenuController.IsMenuActive && t < 15f) { t += 0.5f; yield return 0.5f; }
            yield return 1f;

            FieldInfo dField = typeof(MainMenuController).GetField("Districts", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            object opt = (dField?.GetValue(null) as System.Array)?.GetValue(districtIndex);
            Vector3 spawn = opt != null ? (Vector3)opt.GetType().GetField("SpawnPos").GetValue(opt) : Vector3.zero;
            Vector3 p0 = Mode.FootController.transform.position;
            Note($"after travel: menuActive={MainMenuController.IsMenuActive} transitioning={menu.IsTransitioning} mode={Mode.CurrentMode} " +
                 $"arena={(Mode.CurrentArenaSport != null)} modal={Mode.IsModalLocked} pitchActive={(pitch != null && pitch.IsPlayerActive)} " +
                 $"pos={p0:F1} spawn={spawn:F1} dist={Vector3.Distance(Flat(p0), Flat(spawn)):F1}m");
            if (MainMenuController.IsMenuActive) Bug("menu still active/transitioning after fast travel");
            if (Mode.CurrentMode != ControlMode.OnFoot) Bug($"not on foot after fast travel (mode={Mode.CurrentMode})");
            if (pitch != null && pitch.IsPlayerActive) Bug("football match still owns the player after fast travel");
            if (Vector3.Distance(Flat(p0), Flat(spawn)) > 6f) Bug($"player not at district spawn ({Vector3.Distance(Flat(p0), Flat(spawn)):F1} m away)");

            var fc = Mode.FootController;
            bool movementEnabled = (bool)typeof(PlayerFootController).GetField("_movementEnabled", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fc);
            var cc = fc.GetComponent<CharacterController>();
            Note($"foot state: movementEnabled={movementEnabled} ccEnabled={(cc != null && cc.enabled)} active={fc.gameObject.activeInHierarchy} " +
                 $"sportLoco={(fc.Humanoid != null && fc.Humanoid.SportLocomotion)} timeScale={Time.timeScale:F2} parent={(fc.transform.parent != null ? fc.transform.parent.name : "-")}");
            if (!movementEnabled) Bug("foot movement disabled after fast travel");
            Vector3 goal = p0 + Mode.FootController.transform.forward * 6f;
            float walkStart = Time.realtimeSinceStartup;
            IEnumerator walk = WalkInto(goal);
            while (walk.MoveNext() && Time.realtimeSinceStartup - walkStart < 8f) yield return walk.Current;
            float moved = Vector3.Distance(Flat(Mode.FootController.transform.position), Flat(p0));
            Note($"walk test: moved {moved:F1} m");
            if (moved < 1.5f) Bug($"player stuck after fast travel (moved {moved:F1} m)");
        }
    }
}
#endif
