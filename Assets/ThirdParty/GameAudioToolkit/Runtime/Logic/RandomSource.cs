namespace GameAudioToolkit
{
    /// <summary>Injectable random source so selection logic can be unit-tested deterministically.</summary>
    public interface IRandomSource
    {
        /// <summary>Integer in [minInclusive, maxExclusive).</summary>
        int Range(int minInclusive, int maxExclusive);
        /// <summary>Float in [min, max].</summary>
        float Range(float min, float max);
    }

    /// <summary>Default random source backed by System.Random (seedable).</summary>
    public sealed class SystemRandomSource : IRandomSource
    {
        readonly System.Random _random;
        public SystemRandomSource() { _random = new System.Random(); }
        public SystemRandomSource(int seed) { _random = new System.Random(seed); }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return _random.Next(minInclusive, maxExclusive);
        }

        public float Range(float min, float max)
        {
            if (max <= min) return min;
            return min + (float)_random.NextDouble() * (max - min);
        }
    }
}
