using System;
using System.Collections.Generic;

namespace Hexoria.Core.Util
{
    /// <summary>Splits a whole number of items by weight, using the largest-remainder method with integer maths.</summary>
    public static class Apportionment
    {
        public static int[] Split(int total, IReadOnlyList<int> weights)
        {
            if (total < 0) throw new ArgumentOutOfRangeException(nameof(total));
            long sum = 0;
            foreach (int w in weights)
            {
                if (w < 0) throw new ArgumentException("Weights cannot be negative.", nameof(weights));
                sum += w;
            }
            if (sum == 0) throw new ArgumentException("At least one weight must be positive.", nameof(weights));

            var counts = new int[weights.Count];
            var remainders = new long[weights.Count];
            int assigned = 0;
            for (int i = 0; i < weights.Count; i++)
            {
                long scaled = (long)total * weights[i];
                counts[i] = (int)(scaled / sum);
                remainders[i] = scaled % sum;
                assigned += counts[i];
            }

            for (; assigned < total; assigned++)
            {
                int best = 0;
                for (int i = 1; i < remainders.Length; i++)
                    if (remainders[i] > remainders[best]) best = i; // ties go to the earlier entry
                counts[best]++;
                remainders[best] = -1;
            }
            return counts;
        }
    }
}
