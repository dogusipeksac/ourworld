using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>
    /// Keeps the planted foot still on the ground. The walk and run clips have one natural ground speed each; between idle
    /// and walk a blend only shortens the stride (feet skate), so slow walking plays the full walk clip slower instead.
    /// Never changes how fast anyone moves, only which pose is shown and its playback rate.
    /// </summary>
    public static class GaitMatch
    {
        // Ground speed of the clips on a body with Animator.humanScale 1, measured with the animloco bot.
        public const float WalkNative = 1.64f, RunNative = 4.12f, CrouchNative = 1.31f;
        // Walk clip cycle is ~1.8x longer than Run; Simple1D BlendTree normalizes cycle time by weight,
        // so blended ground speed follows the cycle-duration-weighted average rather than linear Lerp.
        private const float WalkToRunCycleRatio = 1.80f;

        /// <param name="speed">Real speed divided by the body's scale, m/s.</param>
        /// <param name="walkParam">Blend tree threshold of the walk clip.</param>
        /// <param name="runParam">Blend tree threshold of the run clip.</param>
        /// <param name="jogExtra">Measured share by which one avatar's blend outruns the formula.</param>
        public static void Solve(float speed, float walkNative, float runNative, float walkParam, float runParam, out float param, out float rate, float jogExtra = 0f)
        {
            if (speed <= walkNative)
            {
                float start = Mathf.SmoothStep(0f, 1f, speed / (0.36f * walkNative));
                param = walkParam * start;
                rate = Mathf.Lerp(1f, Mathf.Max(0.42f, speed / walkNative), start);
                return;
            }
            // Between the clips a little extra cadence looks better than a half-run at walking pace.
            float mix = Mathf.Pow(Mathf.Clamp01((speed - walkNative) / Mathf.Max(0.01f, runNative - walkNative)), 1.25f);
            param = Mathf.Lerp(walkParam, runParam, mix);
            float walkWeight = (1f - mix) * WalkToRunCycleRatio;
            float blendNative = (walkWeight * walkNative + mix * runNative) / (walkWeight + mix);
            blendNative *= 1f + jogExtra * 6.75f * mix * (1f - mix) * (1f - mix);          // peaks at a third of the way to the run
            rate = Mathf.Clamp(speed / blendNative, 0.42f, 1.6f);
        }

        public static float Crouch(float speed, float native) =>
            speed < 0.15f ? 1f : Mathf.Clamp(speed / native, 0.5f, 1.80f);
    }
}
