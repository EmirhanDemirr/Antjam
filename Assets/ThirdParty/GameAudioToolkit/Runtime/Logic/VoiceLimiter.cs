using System.Collections.Generic;

namespace GameAudioToolkit
{
    /// <summary>What to do when an event already has maxVoices playing.</summary>
    public enum VoiceStealMode
    {
        /// <summary>Stop the oldest voice and play the new one (good for footsteps/impacts).</summary>
        StealOldest,
        /// <summary>Ignore the new request (good for long one-shots that must not be cut).</summary>
        RejectNew
    }

    /// <summary>Tracks active voice ids for one event and enforces a maximum. Pure C#.</summary>
    public sealed class VoiceLimiter
    {
        readonly List<int> _active = new List<int>(); // oldest first

        public int Count => _active.Count;
        public IReadOnlyList<int> ActiveVoices => _active;

        /// <summary>
        /// Try to register a new voice. maxVoices &lt;= 0 means unlimited.
        /// stolenVoiceId is set (else -1) when the caller must stop an old voice.
        /// </summary>
        public bool TryAcquire(int voiceId, int maxVoices, VoiceStealMode mode, out int stolenVoiceId)
        {
            stolenVoiceId = -1;
            if (maxVoices > 0 && _active.Count >= maxVoices)
            {
                if (mode == VoiceStealMode.RejectNew) return false;
                stolenVoiceId = _active[0];
                _active.RemoveAt(0);
            }
            _active.Add(voiceId);
            return true;
        }

        public bool Release(int voiceId) { return _active.Remove(voiceId); }
        public void Clear() { _active.Clear(); }
    }
}
