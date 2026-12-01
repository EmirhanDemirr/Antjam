using System;

namespace GameAudioToolkit
{
    /// <summary>Random glitch timing: fires once every [min, max] seconds (pure, testable).</summary>
    public sealed class GlitchTimer
    {
        readonly IRandomSource _random;
        double _next = -1;

        public GlitchTimer(IRandomSource random) { _random = random ?? new SystemRandomSource(); }

        /// <summary>Time of the next glitch (-1 = none planned).</summary>
        public double Next => _next;

        /// <summary>Returns true when a glitch should start now. max ≤ 0 disables (and clears the plan).</summary>
        public bool Tick(double now, float minSeconds, float maxSeconds)
        {
            if (maxSeconds <= 0f) { _next = -1; return false; }
            if (minSeconds > maxSeconds) minSeconds = maxSeconds;
            if (_next < 0) { _next = now + _random.Range(minSeconds, maxSeconds); return false; }
            if (now < _next) return false;
            _next = now + _random.Range(minSeconds, maxSeconds);
            return true;
        }

        public void Reset() { _next = -1; }
    }

    /// <summary>Curves for the reality-bleed effect (pure, testable).</summary>
    public static class RealityMath
    {
        /// <summary>
        /// Pitch factor during a glitch, t01 = 0..1 through it: drops to <paramref name="dip"/> in the first 25%,
        /// holds, then snaps back in the last 25% (a "dropped tape / buffer underrun" feel).
        /// </summary>
        public static float GlitchPitch(float t01, float dip)
        {
            if (t01 <= 0f || t01 >= 1f) return 1f;
            if (t01 < 0.25f) return 1f + (dip - 1f) * (t01 / 0.25f);
            if (t01 > 0.75f) return dip + (1f - dip) * ((t01 - 0.75f) / 0.25f);
            return dip;
        }

        /// <summary>Tape stop: speed falls from 1 to endPitch, faster towards the end (t01 = 0..1).</summary>
        public static float TapeStop(float t01, float endPitch)
        {
            if (t01 <= 0f) return 1f;
            if (t01 >= 1f) return endPitch;
            return 1f - (1f - endPitch) * (float)Math.Pow(t01, 1.5);
        }

        /// <summary>Clamp a requested level into [0, levelCount-1].</summary>
        public static int ClampLevel(int level, int levelCount)
        {
            if (levelCount <= 0) return 0;
            return level < 0 ? 0 : (level >= levelCount ? levelCount - 1 : level);
        }
    }
}
