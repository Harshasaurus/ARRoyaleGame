namespace Lanefront.Sim
{
    // ASSUMPTION: Deterministic xorshift32 PRNG is used exclusively for shuffling the initial 8-card decks at match start.
    /// <summary>Lightweight deterministic PRNG used solely for seeded initial deck shuffles.</summary>
    public struct DeterministicRng
    {
        uint _state;

        /// <summary>Initializes the PRNG with a non-zero seed.</summary>
        public DeterministicRng(uint seed)
        {
            _state = seed == 0u ? 0x9E3779B9u : seed;
        }

        /// <summary>Returns the next deterministic pseudo-random unsigned 32-bit integer.</summary>
        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Returns a deterministic integer in [0, maxExclusive).</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 1)
            {
                return 0;
            }

            return (int)(NextUInt() % (uint)maxExclusive);
        }
    }
}
