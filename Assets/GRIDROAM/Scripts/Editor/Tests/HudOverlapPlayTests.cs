using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using OurWorld.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Mobile UI layering guard: while the main menu is up, nothing from gameplay HUD canvases may be visible
    /// above/through it (e.g. a goal card injected into the HUD after boot).
    /// </summary>
    public sealed class HudOverlapPlayTests
    {
        [UnityTest, Timeout(420000)]
        public IEnumerator MainMenuOpen_NoGameplayHudGraphicIsVisible()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            float until = Time.realtimeSinceStartup + 7f;
            while (Time.realtimeSinceStartup < until) yield return null;

            Assert.IsTrue(MainMenuController.IsMenuActive, "Boot should land on the main menu");
            GameHUDController hud = Object.FindFirstObjectByType<GameHUDController>();
            Assert.IsNotNull(hud);
            Canvas root = hud.GetComponentInParent<Canvas>().rootCanvas;
            List<string> problems = new List<string>();
            CollectVisible(root, "boot menu", problems);

            // Enter the world, let the HUD (and late HUD widgets such as the goal card) settle.
            MainMenuController.Instance.ResumeOrEnterWorld();
            until = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(MainMenuController.IsMenuActive, "World should be entered");
            CollectSelectableOverlaps(root, problems);
            Transform goalCard = root.transform.Find("SafeAreaRoot/NextGoalCard");
            TestContext.WriteLine($"Screen {Screen.width}x{Screen.height}; NextGoalCard active={(goalCard != null && goalCard.gameObject.activeInHierarchy)} " +
                                  (goalCard != null ? $"pos={((RectTransform)goalCard).anchoredPosition}" : string.Empty));

            // Open the pause menu: gameplay HUD must be hidden right away (next frame), not after a refresh tick.
            MainMenuController.Instance.OpenMenu(asPauseMenu: true, instant: true);
            yield return null;
            yield return null;
            CollectVisible(root, "pause menu", problems);

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < problems.Count && i < 30; i++) sb.AppendLine(problems[i]);
            Assert.AreEqual(0, problems.Count, $"HUD layering problems ({problems.Count}):\n{sb}");

            yield return new ExitPlayMode();
        }

        private static bool IsVisible(Graphic g)
        {
            if (g == null || !g.enabled || !g.gameObject.activeInHierarchy || g.canvasRenderer.cull) return false;
            if (g.color.a <= 0.01f) return false;
            return EffectiveAlpha(g.transform) > 0.01f;
        }

        private static void CollectVisible(Canvas root, string phase, List<string> problems)
        {
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(false))
            {
                if (!IsVisible(g)) continue;
                if (g.GetComponentInParent<MainMenuController>() != null) continue;
                if (g.name.StartsWith("HudScrim")) continue; // soft edge gradients, drawn under the menu canvas
                problems.Add($"[{phase}] visible: {Path(g.transform)}");
            }
        }

        /// <summary>Visible buttons whose screen rects overlap: a tap target hidden under another widget on mobile.</summary>
        private static void CollectSelectableOverlaps(Canvas root, List<string> problems)
        {
            List<(Selectable s, Rect r)> items = new List<(Selectable, Rect)>();
            foreach (Selectable s in root.GetComponentsInChildren<Selectable>(false))
            {
                Graphic g = s.targetGraphic != null ? s.targetGraphic : s.GetComponent<Graphic>();
                if (!s.IsInteractable() || !IsVisible(g)) continue;
                items.Add((s, ScreenRect((RectTransform)s.transform)));
            }
            for (int i = 0; i < items.Count; i++)
            for (int j = i + 1; j < items.Count; j++)
            {
                if (items[i].s.transform.IsChildOf(items[j].s.transform) || items[j].s.transform.IsChildOf(items[i].s.transform)) continue;
                Rect a = items[i].r, b = items[j].r;
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (ox <= 2f || oy <= 2f) continue;
                float frac = ox * oy / Mathf.Max(1f, Mathf.Min(a.width * a.height, b.width * b.height));
                if (frac < 0.2f) continue;
                problems.Add($"[in game] overlap {frac:P0}: {Path(items[i].s.transform)} <-> {Path(items[j].s.transform)}");
            }
        }

        private static Rect ScreenRect(RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        private static float EffectiveAlpha(Transform t)
        {
            float a = 1f;
            for (Transform p = t; p != null; p = p.parent)
            {
                CanvasGroup cg = p.GetComponent<CanvasGroup>();
                if (cg == null) continue;
                a *= cg.alpha;
                if (cg.ignoreParentGroups) break;
            }
            return a;
        }

        private static string Path(Transform t)
        {
            string s = t.name;
            for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
