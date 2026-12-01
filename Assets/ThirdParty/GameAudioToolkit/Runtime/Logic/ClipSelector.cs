using System.Collections.Generic;

namespace GameAudioToolkit
{
    /// <summary>
    /// Picks a random index in [0, count) while avoiding the last N picks ("avoid repeat").
    /// Pure C#: no Unity objects, so it is unit-testable.
    /// </summary>
    public sealed class ClipSelector
    {
        readonly IRandomSource _random;
        readonly List<int> _history = new List<int>();   // most recent pick is last
        readonly List<int> _candidates = new List<int>();

        public ClipSelector(IRandomSource random) { _random = random ?? new SystemRandomSource(); }

        /// <summary>Indices picked recently (oldest first). Read-only view for debugging/tests.</summary>
        public IReadOnlyList<int> History => _history;

        /// <summary>
        /// Returns a random index in [0, count), never one of the last <paramref name="avoidRepeat"/> picks.
        /// avoidRepeat is clamped to count-1 so there is always at least one candidate. Returns -1 if count is 0.
        /// </summary>
        public int Next(int count, int avoidRepeat)
        {
            if (count <= 0) return -1;

            // Forget indices that no longer exist (clip list shrank).
            _history.RemoveAll(i => i >= count);

            int avoid = avoidRepeat < 0 ? 0 : avoidRepeat;
            if (avoid > count - 1) avoid = count - 1;
            while (_history.Count > avoid) _history.RemoveAt(0);

            _candidates.Clear();
            for (int i = 0; i < count; i++)
                if (!_history.Contains(i)) _candidates.Add(i);

            int pick = _candidates[_random.Range(0, _candidates.Count)];

            if (avoid > 0)
            {
                _history.Add(pick);
                while (_history.Count > avoid) _history.RemoveAt(0);
            }
            return pick;
        }

        public void Reset() { _history.Clear(); }
    }
}
