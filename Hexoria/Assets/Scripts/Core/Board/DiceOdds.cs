using System;

namespace Hexoria.Core.Board
{
    /// <summary>Two-dice odds, expressed as ways out of 36 ("pips").</summary>
    public static class DiceOdds
    {
        public const int Combinations = 36;
        public const int BlockerRoll = 7;

        public static int Pips(int roll) => roll < 2 || roll > 12 ? 0 : 6 - Math.Abs(BlockerRoll - roll);

        /// <summary>6 and 8, the most frequent producing numbers.</summary>
        public static bool IsHot(int roll) => roll == 6 || roll == 8;

        public static float Probability(int roll) => Pips(roll) / (float)Combinations;
    }
}
