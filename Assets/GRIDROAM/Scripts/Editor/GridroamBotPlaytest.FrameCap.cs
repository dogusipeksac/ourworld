#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>Mode "framecap": the same spot at 60 and 30 FPS. The reported work must not follow the cap.</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_framecap()
        {
            yield return FishBoot();
            yield return 8f;
            QualitySettings.vSyncCount = 0;
            var ft = new FrameTiming[1];
            foreach (int fps in new[] { 60, 30, 20 })
            {
                Application.targetFrameRate = fps;
                yield return 2f;
                double all = 0, main = 0, wait = 0, render = 0, gpu = 0, delta = 0; int n = 0;
                for (int i = 0; i < 120; i++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, ft) > 0)
                    {
                        all += ft[0].cpuFrameTime; main += ft[0].cpuMainThreadFrameTime; wait += ft[0].cpuMainThreadPresentWaitTime;
                        render += ft[0].cpuRenderThreadFrameTime; gpu += ft[0].gpuFrameTime; delta += Time.unscaledDeltaTime * 1000f; n++;
                    }
                    yield return null;
                }
                Note($"cap {fps}: n={n} delta={delta / n:F1} cpuFrame={all / n:F1} main={main / n:F1} presentWait={wait / n:F1} render={render / n:F1} gpu={gpu / n:F1}");
            }
        }
    }
}
#endif
