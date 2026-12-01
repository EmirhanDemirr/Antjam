using UnityEngine;

namespace Antjam.Audio
{
    /// <summary>
    /// A rock with a hole that the wind plays like a bottle: a tonal whistle at a place in the world, louder and a
    /// touch sharper the harder the wind blows over it. Several rocks tuned to the same scale make the pit sing.
    /// Put it on a rock prefab; no audio files needed. The wind comes from FlightAudio.WindAt (the game's wind field)
    /// or, without one, from the wind last reported at the player.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class WindWhistleRock : MonoBehaviour
    {
        [Tooltip("Note of the hole: a degree of the scale in FlightAudioSettings (0 = root, 5 = root an octave up).")]
        public int degree;
        [Tooltip("Set above 0 to give the frequency directly instead of a degree.")]
        public float overrideHz;
        [Range(0f, 1f)] public float gain = 0.5f;
        [Tooltip("Wind speed (m/s) where the hole starts to sound, and where it is at full voice.")]
        public float windFrom = 4f, windFull = 22f;
        [Tooltip("Higher = purer, more flute; lower = more breath.")]
        public float purity = 45f;
        public float minDistance = 4f, maxDistance = 70f;
        [Tooltip("Used when there is no wind field and nobody reports: a fixed wind (m/s) for this rock.")]
        public float fallbackWind;

        /// <summary>0..1 how strongly the rock is sounding (for a particle effect on the hole, tests).</summary>
        public float Level => _level;
        public float MeterRms { get; private set; }

        AudioSource _source;
        float _rate, _hz, _level, _target;
        volatile bool _ready;
        uint _seed = 2463534242u;
        WindSynthCore.Svf _tone, _octave, _breath;
        WindSynthCore.Wander _tremolo;

        static AudioClip s_one;
        static int s_count;

        void Awake()
        {
            _rate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            _seed ^= (uint)(++s_count) * 2654435761u; if (_seed == 0) _seed = 1;
            _tremolo = new WindSynthCore.Wander(_seed);
            // a clip of ones: what reaches the filter is then the 3D gain of each speaker, which the whistle is
            // multiplied by (a filter's own output is not placed in space by Unity)
            if (s_one == null)
            {
                s_one = AudioClip.Create("one", 2048, 1, (int)_rate, false);
                var ones = new float[2048];
                for (int i = 0; i < ones.Length; i++) ones[i] = 1f;
                s_one.SetData(ones, 0);
            }
            _source = GetComponent<AudioSource>();
            _source.clip = s_one; _source.loop = true; _source.playOnAwake = false;
            _source.spatialBlend = 1f; _source.dopplerLevel = 0f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = minDistance; _source.maxDistance = maxDistance;
            _source.priority = 160;
            _hz = Hz();
            _ready = true;
        }

        void OnEnable() { if (_source != null) _source.Play(); }

        float Hz() { return overrideHz > 0f ? overrideHz : FlightAudioSettings.Get().RockHz(degree); }

        void Update()
        {
            _hz = Hz();
            float wind;
            if (FlightAudio.WindAt != null) wind = FlightAudio.WindAt(transform.position).magnitude;
            else if (FlightAudio.HasReport && Time.unscaledTime - FlightAudio.ReportTime < 0.5f) wind = FlightAudio.State.wind.magnitude;
            else wind = fallbackWind;
            _target = Mathf.InverseLerp(windFrom, Mathf.Max(windFrom + 0.1f, windFull), wind) * FlightAudio.WindVolume;
            _source.minDistance = minDistance; _source.maxDistance = maxDistance;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!_ready) { System.Array.Clear(data, 0, data.Length); return; }
            int frames = data.Length / channels;
            float dt = frames / _rate;
            _level += (_target - _level) * (1f - Mathf.Exp(-dt / 0.35f));
            float level = _level;
            if (level < 0.0005f && !_tone.Ringing)
            {
                System.Array.Clear(data, 0, data.Length);
                MeterRms = 0f;
                return;
            }
            float tremolo = _tremolo.Tick(1.3f, dt);
            float hz = _hz * (1f + 0.02f * level + 0.004f * tremolo);
            _tone.Set(hz, purity, _rate);
            _octave.Set(hz * 2.003f, purity * 0.8f, _rate);
            _breath.Set(hz * 1.2f, 1.2f, _rate);
            float amp = level * level * gain * (0.75f + 0.25f * tremolo);
            double sum = 0.0;
            for (int f = 0; f < frames; f++)
            {
                _seed ^= _seed << 13; _seed ^= _seed >> 17; _seed ^= _seed << 5;
                float n = _seed * 4.6566129e-10f - 1f;
                float y = (_tone.Band(n) * 9f + _octave.Band(n) * 2.2f * level + _breath.Band(n) * 0.35f) * amp;
                int at = f * channels;
                for (int c = 0; c < channels; c++) data[at + c] *= y;
                sum += y * y;
            }
            MeterRms = Mathf.Sqrt((float)(sum / Mathf.Max(1, frames)));
        }
    }
}
