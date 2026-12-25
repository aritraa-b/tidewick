namespace Tidewick
{
    /// <summary>
    /// Small random source that gives the same numbers for the same seeds on every platform,
    /// so that reloading a save cannot change what the sea does.
    /// </summary>
    public class SeededRandom
    {
        ulong _state;

        public SeededRandom(params int[] seeds)
        {
            foreach (int seed in seeds)
            {
                _state ^= (uint)seed;
                Next();
            }
        }

        /// <summary>From 0 up to, but not including, 1.</summary>
        public float Value() => (Next() >> 40) / (float)(1 << 24);

        public float Range(float min, float max) => min + (max - min) * Value();

        /// <summary>One of 0, 1, 2 and so on, below a count.</summary>
        public int Below(int count) => (int)((Next() >> 33) % (ulong)count);

        // SplitMix64.
        ulong Next()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
