using UnityEngine;

namespace GameAudioToolkit
{
    public static class AudioMath
    {
        /// <summary>+12 semitones = pitch 2.0 (one octave up), -12 = 0.5.</summary>
        public static float SemitonesToPitch(float semitones) { return Mathf.Pow(2f, semitones / 12f); }

        public static float PitchToSemitones(float pitch) { return 12f * Mathf.Log(Mathf.Max(pitch, 0.0001f), 2f); }

        /// <summary>Random value between a and b (order does not matter).</summary>
        public static float RandomBetween(IRandomSource random, float a, float b)
        {
            return a <= b ? random.Range(a, b) : random.Range(b, a);
        }

        public static float DecibelsToLinear(float db) { return Mathf.Pow(10f, db / 20f); }
        public static float LinearToDecibels(float linear) { return 20f * Mathf.Log10(Mathf.Max(linear, 0.0001f)); }
    }
}
