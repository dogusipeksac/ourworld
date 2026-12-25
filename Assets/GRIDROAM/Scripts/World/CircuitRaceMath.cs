using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// How far a racer is along a closed circuit, counted in signed metres from the start line: the grid is below zero,
    /// a lap is complete each time another whole length has been driven. Driving back over the line gives nothing, and
    /// a jump across the infield does not count until the racer is back near the place where they left the track.
    /// </summary>
    public struct CircuitProgress
    {
        public const float MaxJump = 30f;

        public float Length;
        public float Total;
        public float Best;
        /// <summary>The racer left the course for a later part of it.</summary>
        public bool Cut;

        private float _lastDistance;

        public CircuitProgress(float length, float metresBehindLine)
        {
            Length = Mathf.Max(1f, length);
            Total = Best = -metresBehindLine;
            Cut = false;
            _lastDistance = Mathf.Repeat(-metresBehindLine, Length);
        }

        public int Laps => Best < 0f ? 0 : Mathf.FloorToInt(Best / Length);

        /// <summary>Where a racer who is put back on the track continues.</summary>
        public float LastValidDistance => _lastDistance;

        public void Update(float distanceInLap, bool onCourse)
        {
            float step = Mathf.Repeat(distanceInLap - _lastDistance + Length * .5f, Length) - Length * .5f;
            Cut = Mathf.Abs(step) > MaxJump;
            if (Cut || !onCourse) return;
            Total += step;
            _lastDistance = distanceInLap;
            if (Total > Best) Best = Total;
        }
    }

    /// <summary>Speeds, lines and times of the circuit races; no scene objects, so that it can be tested by itself.</summary>
    public static class CircuitRaceMath
    {
        /// <summary>
        /// The fastest speed at every sample: what the bend allows, and early enough on the brakes for the bend after it.
        /// </summary>
        public static float[] SpeedProfile(float[] curvature, float length, float topSpeed, float cornerGrip, float braking)
        {
            int n = curvature.Length;
            float step = length / n;
            var v = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = 0f;
                for (int j = -2; j <= 2; j++) k = Mathf.Max(k, curvature[(i + j + n) % n]);
                v[i] = Mathf.Min(topSpeed, Mathf.Sqrt(cornerGrip / Mathf.Max(k, 1e-4f)));
            }
            for (int i = 2 * n - 1; i >= 0; i--) // twice round: the braking zone may lie before the start line
            {
                float next = v[(i + 1) % n];
                v[i % n] = Mathf.Min(v[i % n], Mathf.Sqrt(next * next + 2f * braking * step));
            }
            return v;
        }

        /// <summary>Metres right of the middle at every sample: towards the inside of a bend, in the middle of a straight.</summary>
        public static float[] RacingLine(Vector3[] tangents, float length, float reach)
        {
            int n = tangents.Length;
            float step = length / n;
            var bend = new float[n];
            for (int i = 0; i < n; i++)
                bend[i] = Vector3.SignedAngle(tangents[(i - 2 + n) % n], tangents[(i + 2) % n], Vector3.up) * Mathf.Deg2Rad / (4f * step);
            int w = Mathf.Clamp(Mathf.RoundToInt(9f / step), 1, n / 4);
            var line = new float[n];
            for (int i = 0; i < n; i++)
            {
                float sum = 0f;
                for (int j = -w; j <= w; j++) sum += bend[(i + j + n) % n];
                line[i] = Mathf.Clamp(sum / (2 * w + 1) / .03f, -1f, 1f) * reach;
            }
            return line;
        }

        public static float Sample(float[] values, float length, float distance)
        {
            float f = Mathf.Repeat(distance, length) / length * values.Length;
            int i = Mathf.FloorToInt(f) % values.Length;
            return Mathf.Lerp(values[i], values[(i + 1) % values.Length], f - Mathf.Floor(f));
        }

        /// <summary>Speed that keeps a gap to the racer in front instead of driving through them.</summary>
        public static float FollowSpeed(float ownTarget, float gap, float aheadSpeed, float minGap) =>
            Mathf.Min(ownTarget, Mathf.Max(0f, aheadSpeed + (gap - minGap) * 1.6f));

        /// <summary>Finish time of someone who is still on the track when the player is done.</summary>
        public static float EstimateFinish(float elapsed, float progress, float raceLength)
        {
            float pace = Mathf.Max(6f, progress / Mathf.Max(1f, elapsed));
            return elapsed + Mathf.Max(0f, raceLength - progress) / pace;
        }

        /// <summary>Start: 2 = perfect, 1 = good, 0 = late, -1 = on the throttle before the lights went out.</summary>
        public static int LaunchGrade(bool heldBefore, float reaction) =>
            heldBefore ? -1 : reaction <= .38f ? 2 : reaction <= .8f ? 1 : 0;

        public static string Clock(float seconds)
        {
            int m = Mathf.FloorToInt(seconds / 60f);
            string s = (seconds - m * 60f).ToString("00.00", System.Globalization.CultureInfo.InvariantCulture);
            return m + ":" + s;
        }
    }
}
