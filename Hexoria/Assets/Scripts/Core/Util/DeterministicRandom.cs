using System;
using System.Collections.Generic;

namespace Hexoria.Core.Util
{
    /// <summary>
    /// SplitMix64 generator. Used instead of System.Random or UnityEngine.Random because its sequence is defined by this
    /// code, so a map seed gives the same board on every platform and runtime version.
    /// NOT suitable for secrets: the dice server needs a non-predictable source (see ADR-005).
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(ulong seed) => _state = seed;

        public ulong NextULong()
        {
            unchecked
            {
                ulong z = _state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Uniform integer in [0, exclusiveMax), without modulo bias.</summary>
        public int NextInt(int exclusiveMax)
        {
            if (exclusiveMax <= 0) throw new ArgumentOutOfRangeException(nameof(exclusiveMax));
            ulong range = (ulong)exclusiveMax;
            ulong limit = ulong.MaxValue - ulong.MaxValue % range;
            ulong value;
            do value = NextULong(); while (value >= limit);
            return (int)(value % range);
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
