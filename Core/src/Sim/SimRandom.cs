using System;

namespace Pit.Core.Sim
{
    /// <summary>Deterministic xorshift64* generator. The only source of randomness in the simulation.</summary>
    public sealed class SimRandom
    {
        private const ulong ZeroSeedReplacement = 0x9E3779B97F4A7C15UL;
        private const ulong Multiplier = 0x2545F4914F6CDD1DUL;

        private ulong _state;

        public SimRandom(ulong seed)
        {
            _state = seed == 0 ? ZeroSeedReplacement : seed;
        }

        public ulong State => _state;

        public static SimRandom FromState(ulong state) => new SimRandom(state);

        private ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * Multiplier;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
            ulong range = (ulong)((long)maxExclusive - minInclusive);
            return (int)(minInclusive + (long)(NextULong() % range));
        }

        public bool RollPermille(int chancePermille) => NextInt(0, 1000) < chancePermille;
    }
}
