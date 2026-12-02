using System;

namespace GameAudioToolkit
{
    /// <summary>Heart-rate and beat-grid math for the low-health effect (pure, unit-tested).</summary>
    public static class HeartRate
    {
        /// <summary>0 at the threshold, 1 at zero health. Above the threshold: 0.</summary>
        public static float Severity(float health01, float threshold01)
        {
            if (threshold01 <= 0f) return 0f;
            float s = 1f - health01 / threshold01;
            return s < 0f ? 0f : (s > 1f ? 1f : s);
        }

        /// <summary>Linear heart rate between bpmAtThreshold (health = threshold) and bpmAtZero (health = 0).</summary>
        public static float FromHealth(float health01, float threshold01, float bpmAtThreshold, float bpmAtZero)
        {
            float s = Severity(health01, threshold01);
            return bpmAtThreshold + (bpmAtZero - bpmAtThreshold) * s;
        }

        /// <summary>
        /// Doubles or halves a tempo until it lies in [min, max], so a 70 BPM ballad gives a 140 BPM heart
        /// and a 200 BPM track gives 100. If the range is narrower than an octave the result may sit
        /// just below min.
        /// </summary>
        public static float FoldIntoRange(float bpm, float min, float max)
        {
            if (bpm <= 0f) return 0f;
            if (max < min) { var t = min; min = max; max = t; }
            float b = bpm;
            for (int i = 0; i < 16 && b < min; i++) b *= 2f;
            for (int i = 0; i < 16 && b > max; i++) b *= 0.5f;
            return b;
        }

        /// <summary>Ratio heartBpm / musicBpm that results from folding (e.g. 2, 1, 0.5).</summary>
        public static float FoldRatio(float musicBpm, float min, float max)
        {
            return musicBpm > 0f ? FoldIntoRange(musicBpm, min, max) / musicBpm : 1f;
        }

        /// <summary>First grid time ≥ t on the grid origin + n·period (n integer, can be negative).</summary>
        public static double NextOnGrid(double t, double origin, double period)
        {
            if (period <= 0) return t;
            double n = Math.Ceiling((t - origin) / period - 1e-9);
            return origin + n * period;
        }

        /// <summary>
        /// Next beat of a (possibly looping) music clip, in seconds of clip time, at or after clip time
        /// <paramref name="clipTime"/>. Beats sit at firstBeat + n·beatPeriod and restart each loop.
        /// Returns -1 if the clip doesn't loop and no beat is left.
        /// </summary>
        public static double NextBeatInClip(double clipTime, double clipLength, double firstBeat, double beatPeriod, bool loop)
        {
            if (beatPeriod <= 0 || clipLength <= 0) return -1;
            double t = NextOnGrid(clipTime, firstBeat, beatPeriod);
            if (t < firstBeat) t = firstBeat;
            if (t < clipLength - 1e-9) return t;
            return loop ? clipLength + firstBeat : -1;
        }
    }
}
