using Antjam.Flight;
using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// Parametrik rüzgâr sesi, ses dosyası gerektirmez. AudioListener ile aynı objeye konur.
    /// Katmanlar: Body (girdabın derin uğultusu), Airflow (bağıl hıza göre filtre açılan hava sesi),
    /// Whistle (hız ve türbülansla tonal ıslık). Ses tasarımcısı gerçek kayıtlarla değiştirebilir.
    /// </summary>
    public class WindAudio : MonoBehaviour
    {
        public KiwiController kiwi;
        public float pitHeight = 220f;
        [Range(0, 1)] public float masterVolume = 0.6f;
        /// <summary>Ayarlar ekranındaki rüzgâr sesi seviyesi (Emir).</summary>
        [System.NonSerialized] public float volumeScale = 1f;

        volatile float bodyGain, airGain, airCutoff, whistleGain, whistleFreq;
        int sampleRate;
        uint rng = 2463534242u;
        float brown, bodyLp, airLp, airLp2, phase, lfo;

        void Awake() { sampleRate = AudioSettings.outputSampleRate; }

        void Update()
        {
            if (kiwi == null) return;
            bool air = kiwi.CurrentMode == KiwiController.Mode.Air;
            float speed = air ? kiwi.Airspeed : kiwi.Wind.magnitude * 0.4f;
            float alt01 = Mathf.Clamp01(kiwi.transform.position.y / pitHeight);
            float turb = kiwi.Turbulence;

            bodyGain = (0.25f + alt01 * 0.45f + turb * 0.2f) * masterVolume * volumeScale;
            airGain = Mathf.Clamp01((speed - 1.5f) / 28f) * 0.55f * masterVolume * volumeScale;
            airCutoff = Mathf.Lerp(0.015f, 0.3f, Mathf.Clamp01(speed / 40f));
            whistleGain = Mathf.Clamp01((speed - 16f) / 20f + turb * 0.3f) * 0.035f * masterVolume * volumeScale;
            whistleFreq = 500f + speed * 22f;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float bg = bodyGain, ag = airGain, ac = airCutoff, wg = whistleGain, wf = whistleFreq;
            float sr = sampleRate > 0 ? sampleRate : 48000f;
            for (int i = 0; i < data.Length; i += channels)
            {
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float white = (rng / (float)uint.MaxValue) * 2f - 1f;

                brown = (brown + 0.02f * white) / 1.02f;
                bodyLp += 0.004f * (brown * 3.5f - bodyLp);
                airLp += ac * (white - airLp);
                airLp2 += ac * (airLp - airLp2);

                lfo += 0.6f / sr;
                phase += wf / sr;
                if (phase > 1f) phase -= 1f;
                float whistle = Mathf.Sin(phase * 6.2831853f) * (0.6f + 0.4f * Mathf.Sin(lfo * 6.2831853f));

                float s = bodyLp * bg * 2.2f + airLp2 * ag * 1.6f + whistle * wg;
                for (int c = 0; c < channels; c++) data[i + c] += s;
            }
        }
    }
}
