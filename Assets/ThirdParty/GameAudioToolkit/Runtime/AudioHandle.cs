using UnityEngine;

namespace GameAudioToolkit
{
    /// <summary>
    /// Lightweight reference to a playing sound. Safe to keep after the sound ends (IsValid becomes false,
    /// calls become no-ops). default(AudioHandle) is an invalid handle.
    /// </summary>
    public readonly struct AudioHandle
    {
        readonly AudioManager _manager;
        readonly int _voiceId;

        internal AudioHandle(AudioManager manager, int voiceId) { _manager = manager; _voiceId = voiceId; }

        public static readonly AudioHandle Invalid = default;

        internal int VoiceId => _voiceId;

        /// <summary>True while the sound is still playing (or fading out).</summary>
        public bool IsValid => _manager != null && _manager.IsVoiceActive(_voiceId);

        /// <summary>The pooled AudioSource (null when invalid). Advanced use only; don't keep it, it is reused.</summary>
        public AudioSource Source => _manager != null ? _manager.GetVoiceSource(_voiceId) : null;

        /// <summary>Stop now (0) or fade out over fadeSeconds.</summary>
        public void Stop(float fadeSeconds = 0f) { if (_manager != null) _manager.StopVoice(_voiceId, fadeSeconds); }

        /// <summary>Volume multiplier on top of the event's randomized volume (1 = as authored).</summary>
        public void SetVolume(float multiplier) { if (_manager != null) _manager.SetVoiceVolume(_voiceId, multiplier); }

        /// <summary>Pitch multiplier (ratio, 1 = as authored, 2 = one octave up).</summary>
        public void SetPitch(float multiplier) { if (_manager != null) _manager.SetVoicePitch(_voiceId, multiplier); }
    }
}
