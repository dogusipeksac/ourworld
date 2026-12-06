#if UNITY_EDITOR
using System;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Play-mode check of the activity map: loads the main scene, waits for the runtime world builders and logs every
    /// ActivityDirectory entry, street gig placement, phone pin count and the detected analytics screen.
    /// -batchmode -executeMethod OurWorld.EditorTools.ActivityDirectoryPlayTest.RunBatch   (no -quit)
    /// </summary>
    [InitializeOnLoad]
    public static class ActivityDirectoryPlayTest
    {
        private const string FlagKey = "ActivityDirectoryPlayTest.Run";
        private const string ScenePath = "Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity";
        private static double _t0;

        static ActivityDirectoryPlayTest()
        {
            if (SessionState.GetBool(FlagKey, false)) EditorApplication.playModeStateChanged += OnPlay;
        }

        public static void RunBatch()
        {
            SessionState.SetBool(FlagKey, true);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);
            _t0 = EditorApplication.timeSinceStartup;
            EditorApplication.update += Drive;
        }

        private static void Drive()
        {
            if (EditorApplication.timeSinceStartup - _t0 < 14.0) return;
            EditorApplication.update -= Drive;
            int code = 0;
            try
            {
                StringBuilder sb = new StringBuilder("[ActivityTest] RESULT\n");
                PlayerModeController mode = PlayerModeController.Instance;
                Vector3 p = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
                sb.AppendLine($"player={p:F1} screen={(ScreenTimeTracker.Instance != null ? ScreenTimeTracker.Instance.CurrentScreen : "-")}");
                ActivityDirectory.Invalidate();
                var list = ActivityDirectory.SortedByDistance(p);
                sb.AppendLine("activities=" + list.Count);
                foreach (ActivitySpot a in list)
                    sb.AppendLine($"  [{a.Category}] {a.NameTr} @ {a.Position:F0} d={Vector3.Distance(a.Position, p):F0} · {a.PayTr}");
                foreach (StreetGigStation st in StreetHustleSystem.Stations)
                    if (st != null) sb.AppendLine($"gig {st.Kind} @ {st.transform.position:F1} d={Vector3.Distance(st.transform.position, p):F1}");
                PhonePanelController phone = PhonePanelController.Instance;
                if (phone != null)
                {
                    phone.Open();
                    int pins = 0;
                    foreach (Transform t in phone.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("ActivityPin_", StringComparison.Ordinal)) pins++;
                    sb.AppendLine("phone=yes pinsBeforeMapUpdate=" + pins + " sheet=" + (phone.transform.GetComponentsInChildren<Transform>(true).Length));
                }
                else sb.AppendLine("phone=NULL");
                Debug.Log(sb.ToString());
                if (list.Count == 0) code = 2;
            }
            catch (Exception e)
            {
                Debug.LogError("[ActivityTest] " + e);
                code = 1;
            }
            EditorApplication.Exit(code);
        }
    }
}
#endif
