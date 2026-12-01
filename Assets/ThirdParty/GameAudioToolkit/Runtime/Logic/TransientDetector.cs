using System;
using System.Collections.Generic;

namespace GameAudioToolkit
{
    /// <summary>
    /// Finds transients (note/hit onsets) in raw samples and cuts clean one-shot slices and seamless loops.
    /// Pure C#: no Unity objects, so it is unit-tested directly.
    /// </summary>
    public static class TransientDetector
    {
        /// <summary>Average interleaved channels into one mono buffer.</summary>
        public static float[] ToMono(float[] interleaved, int channels)
        {
            if (channels <= 1) return (float[])interleaved.Clone();
            int frames = interleaved.Length / channels;
            var mono = new float[frames];
            for (int f = 0; f < frames; f++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += interleaved[f * channels + c];
                mono[f] = sum / channels;
            }
            return mono;
        }

        public static float Peak(float[] mono)
        {
            float p = 0f;
            for (int i = 0; i < mono.Length; i++) { float a = Math.Abs(mono[i]); if (a > p) p = a; }
            return p;
        }

        /// <summary>
        /// Onset times in seconds. An onset is where the short-time RMS envelope rises above
        /// <paramref name="onRatio"/> of its maximum; the detector re-arms when the envelope falls below
        /// <paramref name="offRatio"/>. Each onset is refined to the first sample above 10% of the peak.
        /// </summary>
        public static List<double> FindOnsets(float[] mono, int sampleRate,
            float hopSeconds = 0.005f, float onRatio = 0.25f, float offRatio = 0.08f)
        {
            var onsets = new List<double>();
            if (mono == null || mono.Length == 0 || sampleRate <= 0) return onsets;
            int hop = Math.Max(1, (int)(sampleRate * hopSeconds));
            int frames = mono.Length / hop;
            if (frames == 0) return onsets;
            var env = new float[frames];
            float envMax = 0f;
            for (int k = 0; k < frames; k++)
            {
                double sum = 0;
                for (int i = k * hop, end = i + hop; i < end; i++) sum += mono[i] * mono[i];
                env[k] = (float)Math.Sqrt(sum / hop);
                if (env[k] > envMax) envMax = env[k];
            }
            if (envMax <= 1e-6f) return onsets;
            float peak = Peak(mono), sampleThreshold = 0.1f * peak;

            bool armed = true;
            for (int k = 0; k < frames; k++)
            {
                if (armed && env[k] > onRatio * envMax)
                {
                    int j = k;
                    while (j > 0 && env[j - 1] > 0.05f * envMax && env[j - 1] < env[j]) j--;
                    int s = Math.Max(0, (j - 2) * hop);
                    int limit = Math.Min(mono.Length, (k + 2) * hop);
                    while (s < limit && Math.Abs(mono[s]) < sampleThreshold) s++;
                    onsets.Add((double)s / sampleRate);
                    armed = false;
                }
                else if (!armed && env[k] < offRatio * envMax) armed = true;
            }
            return onsets;
        }

        /// <summary>
        /// Length of one repeating cycle starting at the first onset: the distance to the first later onset
        /// that is at least <paramref name="minCycleSeconds"/> away. A heartbeat "lub-dub" has two onsets
        /// ~0.24 s apart, so with 0.4 s the cycle is lub→next lub. Returns 0 when there is no later onset.
        /// </summary>
        public static double CycleLength(IReadOnlyList<double> onsets, double minCycleSeconds = 0.4)
        {
            if (onsets == null || onsets.Count < 2) return 0;
            for (int i = 1; i < onsets.Count; i++)
                if (onsets[i] - onsets[0] >= minCycleSeconds) return onsets[i] - onsets[0];
            return 0;
        }

        /// <summary>Last time (s) in [from, to) where |x| exceeds ratio * peak; returns from if none.</summary>
        public static double SoundEnd(float[] mono, int sampleRate, double from, double to, float ratio = 0.01f)
        {
            float thr = ratio * Peak(mono);
            int a = Math.Max(0, (int)(from * sampleRate));
            int b = Math.Min(mono.Length, (int)(to * sampleRate));
            for (int i = b - 1; i >= a; i--) if (Math.Abs(mono[i]) > thr) return (double)i / sampleRate;
            return from;
        }

        /// <summary>A cut-out piece of a sound plus how far its transient sits from the slice start.</summary>
        public struct Slice
        {
            public int startSample;
            public int lengthSamples;
            /// <summary>Seconds from slice start to the transient: schedule the slice this much early.</summary>
            public double preRollSeconds;
            /// <summary>All onsets found in the source, in seconds (for logging / debugging).</summary>
            public List<double> onsets;
            /// <summary>Cycle length found in the source (0 = single hit).</summary>
            public double cycleSeconds;
            public bool IsValid => lengthSamples > 0;
        }

        /// <summary>
        /// Finds the first hit (e.g. one "lub-dub" or one monitor beep) in a sound that may contain several,
        /// and returns a slice that starts <paramref name="preRollSeconds"/> before its transient and ends
        /// where that hit has decayed (never later than the next cycle).
        /// </summary>
        public static Slice FirstHit(float[] mono, int sampleRate, double preRollSeconds = 0.01, double minCycleSeconds = 0.4)
        {
            var onsets = FindOnsets(mono, sampleRate);
            var slice = new Slice { onsets = onsets };
            if (onsets.Count == 0) return slice;
            double clipLen = (double)mono.Length / sampleRate;
            double cycle = CycleLength(onsets, minCycleSeconds);
            double start = Math.Max(0, onsets[0] - preRollSeconds);
            double cycleEnd = cycle > 0 ? onsets[0] + cycle - preRollSeconds : clipLen;
            double end = Math.Min(cycleEnd, SoundEnd(mono, sampleRate, onsets[0], cycleEnd) + 0.02);
            slice.startSample = (int)(start * sampleRate);
            slice.lengthSamples = Math.Max(1, (int)((end - start) * sampleRate));
            slice.preRollSeconds = onsets[0] - start;
            slice.cycleSeconds = cycle;
            return slice;
        }

        /// <summary>Copies a region of interleaved samples and applies short fades so it never clicks.</summary>
        public static float[] Cut(float[] interleaved, int channels, int startFrame, int frameCount,
            int sampleRate, float fadeInSeconds = 0.002f, float fadeOutSeconds = 0.01f)
        {
            int totalFrames = interleaved.Length / channels;
            startFrame = Math.Max(0, Math.Min(startFrame, totalFrames));
            frameCount = Math.Max(0, Math.Min(frameCount, totalFrames - startFrame));
            var outBuf = new float[frameCount * channels];
            Array.Copy(interleaved, startFrame * channels, outBuf, 0, outBuf.Length);
            ApplyFades(outBuf, channels, sampleRate, fadeInSeconds, fadeOutSeconds);
            return outBuf;
        }

        public static void ApplyFades(float[] buf, int channels, int sampleRate, float fadeInSeconds, float fadeOutSeconds)
        {
            int frames = buf.Length / channels;
            int fi = Math.Min(frames, (int)(fadeInSeconds * sampleRate));
            int fo = Math.Min(frames, (int)(fadeOutSeconds * sampleRate));
            for (int f = 0; f < fi; f++) { float g = (float)f / fi; for (int c = 0; c < channels; c++) buf[f * channels + c] *= g; }
            for (int f = 0; f < fo; f++)
            {
                float g = (float)f / fo;
                int idx = frames - 1 - f;
                for (int c = 0; c < channels; c++) buf[idx * channels + c] *= g;
            }
        }

        /// <summary>
        /// Builds a seamless loop: the last <paramref name="crossfadeSeconds"/> are crossfaded (equal power)
        /// into the beginning, so a sound whose end doesn't match its start (a click when looped) loops smoothly.
        /// Result is shorter than the input by the crossfade length.
        /// </summary>
        public static float[] MakeSeamlessLoop(float[] interleaved, int channels, int sampleRate, float crossfadeSeconds)
        {
            int frames = interleaved.Length / channels;
            int x = Math.Min((int)(crossfadeSeconds * sampleRate), frames / 2);
            if (x <= 0) return (float[])interleaved.Clone();
            int outFrames = frames - x;
            var outBuf = new float[outFrames * channels];
            Array.Copy(interleaved, 0, outBuf, 0, outBuf.Length);
            for (int f = 0; f < x; f++)
            {
                double t = (double)f / x;
                float gIn = (float)Math.Sin(t * Math.PI / 2), gOut = (float)Math.Cos(t * Math.PI / 2);
                for (int c = 0; c < channels; c++)
                    outBuf[f * channels + c] = interleaved[f * channels + c] * gIn + interleaved[(outFrames + f) * channels + c] * gOut;
            }
            return outBuf;
        }
    }
}
