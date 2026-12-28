using System;
using System.Security.Cryptography;

namespace Hexoria.Core.Match
{
    /// <summary>Randomness that decides a match. Only the authority holds one; players receive results.</summary>
    public interface IRandomSource
    {
        /// <summary>Uniform integer in [0, exclusiveMax).</summary>
        int Next(int exclusiveMax);
    }

    /// <summary>Unpredictable source for real matches (ADR-005).</summary>
    public sealed class SecureRandomSource : IRandomSource
    {
        public int Next(int exclusiveMax) => RandomNumberGenerator.GetInt32(exclusiveMax);
    }

    /// <summary>Repeatable source for tests, tools and practice.</summary>
    public sealed class SeededRandomSource : IRandomSource
    {
        private readonly Util.DeterministicRandom _random;
        public SeededRandomSource(ulong seed) => _random = new Util.DeterministicRandom(seed);
        public int Next(int exclusiveMax) => _random.NextInt(exclusiveMax);
    }
}
