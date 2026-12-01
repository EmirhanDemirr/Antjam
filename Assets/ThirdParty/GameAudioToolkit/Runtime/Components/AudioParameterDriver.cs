using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// Plays a loop and maps one 0..1 parameter (speed, RPM, servo effort...) to its volume and pitch via curves.
    /// From code: GetComponent&lt;AudioParameterDriver&gt;().SetParameter(speed / maxSpeed);
    /// </summary>
    [AddComponentMenu("Game Audio/Audio Parameter Driver")]
    public class AudioParameterDriver : MonoBehaviour
    {
        public AudioEvent loopEvent;
        public string eventId;
        [Range(0f, 1f)] public float parameter = 0f;
        [Tooltip("X = parameter 0..1, Y = volume multiplier.")]
        public AnimationCurve volumeCurve = AnimationCurve.Linear(0f, 0.3f, 1f, 1f);
        [Tooltip("X = parameter 0..1, Y = pitch multiplier (1 = original, 2 = octave up).")]
        public AnimationCurve pitchCurve = AnimationCurve.Linear(0f, 0.8f, 1f, 1.6f);
        [Tooltip("Seconds to glide toward a new value (0 = instant). Avoids zipper noise.")]
        [Min(0f)] public float smoothTime = 0.08f;
        public bool playOnEnable = true;
        public bool followThisObject = true;
        [Min(0f)] public float fadeOutSeconds = 0.2f;

        AudioHandle _handle;
        float _smoothed;
        float _velocity;

        public AudioHandle Handle => _handle;
        public bool IsPlaying => _handle.IsValid;
        /// <summary>The smoothed parameter actually applied.</summary>
        public float CurrentValue => _smoothed;

        /// <summary>Set the 0..1 parameter (clamped).</summary>
        public void SetParameter(float value01) { parameter = Mathf.Clamp01(value01); }

        public float EvaluateVolume(float p) { return Mathf.Max(0f, volumeCurve.Evaluate(Mathf.Clamp01(p))); }
        public float EvaluatePitch(float p) { return Mathf.Max(0.01f, pitchCurve.Evaluate(Mathf.Clamp01(p))); }

        public void StartLoop()
        {
            if (_handle.IsValid) return;
            var e = loopEvent != null ? loopEvent : (string.IsNullOrEmpty(eventId) ? null : GameAudio.Find(eventId));
            if (e == null) return;
            _smoothed = parameter;
            _handle = followThisObject ? GameAudio.PlayLoop(e, transform) : GameAudio.PlayLoop(e, transform.position);
            Apply();
        }

        public void StopLoop() { _handle.Stop(fadeOutSeconds); _handle = default; }

        void OnEnable() { if (playOnEnable) StartLoop(); }
        void OnDisable() { StopLoop(); }

        void Update()
        {
            if (!_handle.IsValid) return;
            _smoothed = smoothTime > 0f
                ? Mathf.SmoothDamp(_smoothed, parameter, ref _velocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime)
                : parameter;
            Apply();
        }

        void Apply()
        {
            _handle.SetVolume(EvaluateVolume(_smoothed));
            _handle.SetPitch(EvaluatePitch(_smoothed));
        }
    }
}
