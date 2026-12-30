using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Keeps every uGUI label on the bundled type family (Hanken Grotesk / Sora) — including
    /// scene-baked HUD text, runtime-built panels and late-spawned overlays that still ask for
    /// the built-in Arial/LegacyRuntime font. Runs a cheap periodic sweep (reference compare
    /// per label) instead of touching every panel's builder.
    /// </summary>
    public sealed class OurWorldFontUpgrader : MonoBehaviour
    {
        private const float SweepInterval = 1.0f;
        private static OurWorldFontUpgrader _instance;
        private static readonly List<GameObject> RootBuf = new List<GameObject>(128);
        private static readonly List<Canvas> CanvasBuf = new List<Canvas>(16);
        private static readonly List<Text> TextBuf = new List<Text>(256);
        private static readonly Dictionary<int, int> NonCanvasRootChildCount = new Dictionary<int, int>(128);
        private static readonly HashSet<int> CanvasRootIds = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            _instance = null;
            RootBuf.Clear();
            CanvasBuf.Clear();
            TextBuf.Clear();
            NonCanvasRootChildCount.Clear();
            CanvasRootIds.Clear();
        }

        private static void HandleSceneUnloaded(Scene _)
        {
            NonCanvasRootChildCount.Clear();
            CanvasRootIds.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("OurWorld_FontUpgrader");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<OurWorldFontUpgrader>();
        }

        /// <summary>Immediately upgrades all labels below a root (call right after building a panel).</summary>
        public static void UpgradeHierarchy(Transform root)
        {
            if (root == null) return;
            TextBuf.Clear();
            root.GetComponentsInChildren(true, TextBuf);
            for (int i = 0; i < TextBuf.Count; i++) OurWorldUiKit.UpgradeFont(TextBuf[i]);
            TextBuf.Clear();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private IEnumerator Start()
        {
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(SweepInterval);
            WaitForSecondsRealtime slowWait = new WaitForSecondsRealtime(SweepInterval * 4f);
            // First sweep right after scene start so the HUD never shows Arial for long
            yield return null;
            int sweeps = 0;
            while (true)
            {
                SweepScene(SceneManager.GetActiveScene());
                if (gameObject.scene != SceneManager.GetActiveScene())
                    SweepScene(gameObject.scene);
                yield return ++sweeps < 5 ? wait : slowWait;
            }
        }

        private static void SweepScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            RootBuf.Clear();
            scene.GetRootGameObjects(RootBuf);
            for (int r = 0; r < RootBuf.Count; r++)
            {
                GameObject root = RootBuf[r];
                if (root == null) continue;
                int id = root.GetInstanceID();
                bool isCanvasRoot = CanvasRootIds.Contains(id);
                if (!isCanvasRoot)
                {
                    int children = root.transform.childCount;
                    if (NonCanvasRootChildCount.TryGetValue(id, out int prev) && prev == children) continue;
                    CanvasBuf.Clear();
                    root.GetComponentsInChildren(true, CanvasBuf);
                    if (CanvasBuf.Count > 0)
                    {
                        isCanvasRoot = true;
                        CanvasRootIds.Add(id);
                        NonCanvasRootChildCount.Remove(id);
                    }
                    else
                    {
                        NonCanvasRootChildCount[id] = children;
                    }
                    CanvasBuf.Clear();
                }
                if (!isCanvasRoot) continue;
                TextBuf.Clear();
                root.GetComponentsInChildren(true, TextBuf);
                for (int i = 0; i < TextBuf.Count; i++) OurWorldUiKit.UpgradeFont(TextBuf[i]);
                TextBuf.Clear();
            }
            RootBuf.Clear();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
