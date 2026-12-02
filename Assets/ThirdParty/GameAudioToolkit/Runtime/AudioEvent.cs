using UnityEngine;
using UnityEngine.Audio;

namespace GameAudioToolkit
{
    /// <summary>
    /// A designer-authored sound: a set of clip variations plus randomization and playback rules.
    /// Create via Assets > Create > Game Audio > Audio Event.
    /// </summary>
    [CreateAssetMenu(menuName = "Game Audio/Audio Event", fileName = "NewAudioEvent", order = 0)]
    public class AudioEvent : ScriptableObject
    {
        [Tooltip("Variations. One is picked at random each time the event plays.")]
        public AudioClip[] clips = new AudioClip[0];

        [Header("Volume (linear 0..1)")]
        [Range(0f, 1f)] public float volumeMin = 1f;
        [Range(0f, 1f)] public float volumeMax = 1f;

        [Header("Pitch (semitones, 0 = original, +12 = one octave up)")]
        [Range(-24f, 24f)] public float pitchMinSemitones = 0f;
        [Range(-24f, 24f)] public float pitchMaxSemitones = 0f;

        [Header("Space")]
        [Tooltip("0 = 2D (no panning/attenuation), 1 = fully 3D. Ignored by GameAudio.Play(event) without a position, which is always 2D.")]
        [Range(0f, 1f)] public float spatialBlend = 1f;
        [Min(0f)] public float minDistance = 1f;
        [Min(0f)] public float maxDistance = 30f;
        public AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;

        [Header("Playback")]
        public bool loop = false;
        [Tooltip("Optional. Route through an Audio Mixer group (e.g. SFX, Music, UI).")]
        public AudioMixerGroup mixerGroup;
        [Tooltip("Seconds during which new Play requests for this event are ignored. 0 = off.")]
        [Min(0f)] public float cooldown = 0f;
        [Tooltip("Max simultaneous voices of this event. 0 = unlimited.")]
        [Min(0)] public int maxVoices = 0;
        public VoiceStealMode voiceStealMode = VoiceStealMode.StealOldest;
        [Tooltip("Don't pick any of the last N clips again (clamped to clip count - 1).")]
        [Range(0, 10)] public int avoidRepeat = 1;
        [Tooltip("Unity AudioSource priority: 0 = most important, 256 = least. Default 128.")]
        [Range(0, 256)] public int priority = 128;

        [Header("Music timing (optional, for beat-synced effects)")]
        [Tooltip("Tempo of the music clip(s). 0 = unknown. Used by LowHealthAudio to lock the heartbeat to the music.")]
        [Min(0f)] public float bpm = 0f;
        [Tooltip("Seconds from the start of the clip to the first beat (downbeat).")]
        [Min(0f)] public float firstBeatSeconds = 0f;

        /// <summary>Number of non-null clips.</summary>
        public int ValidClipCount
        {
            get
            {
                int n = 0;
                if (clips != null) foreach (var c in clips) if (c != null) n++;
                return n;
            }
        }

        /// <summary>Create an event from code (tests, prototypes).</summary>
        public static AudioEvent Create(params AudioClip[] clips)
        {
            var e = CreateInstance<AudioEvent>();
            e.clips = clips ?? new AudioClip[0];
            return e;
        }

        void OnValidate()
        {
            if (volumeMax < volumeMin) volumeMax = volumeMin;
            if (pitchMaxSemitones < pitchMinSemitones) pitchMaxSemitones = pitchMinSemitones;
            if (maxDistance < minDistance) maxDistance = minDistance;
        }
    }
}
