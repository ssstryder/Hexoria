using System;

namespace Hexoria.Core.Match
{
    /// <summary>An immutable amount of each resource, by position in <see cref="MatchRules.Resources"/>.</summary>
    public readonly struct Bundle : IEquatable<Bundle>
    {
        private readonly int[] _counts;

        public Bundle(params int[] counts) => _counts = (int[])counts.Clone();

        public static Bundle Empty => default;

        public static Bundle Of(int resource, int count)
        {
            var counts = new int[resource + 1];
            counts[resource] = count;
            return new Bundle(counts);
        }

        public static Bundle Uniform(int kinds, int count)
        {
            var counts = new int[kinds];
            for (int i = 0; i < kinds; i++) counts[i] = count;
            return new Bundle(counts);
        }

        /// <summary>Highest resource position stored, plus one. Positions beyond it count as zero.</summary>
        public int Length => _counts?.Length ?? 0;

        public int this[int resource] => resource >= 0 && resource < Length ? _counts[resource] : 0;

        public int Total
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Length; i++) sum += _counts[i];
                return sum;
            }
        }

        public bool IsEmpty
        {
            get
            {
                for (int i = 0; i < Length; i++) if (_counts[i] != 0) return false;
                return true;
            }
        }

        /// <summary>True when there are no negative counts and no resource outside the rules. Check this on every client value.</summary>
        public bool IsValid(int kinds)
        {
            for (int i = 0; i < Length; i++)
                if (_counts[i] < 0 || _counts[i] > 1000 || (i >= kinds && _counts[i] != 0)) return false;
            return true;
        }

        public bool Covers(Bundle cost)
        {
            for (int i = 0; i < cost.Length; i++) if (this[i] < cost[i]) return false;
            return true;
        }

        public bool Overlaps(Bundle other)
        {
            for (int i = 0; i < Length; i++) if (_counts[i] > 0 && other[i] > 0) return true;
            return false;
        }

        public static Bundle operator +(Bundle a, Bundle b) => Combine(a, b, 1);
        public static Bundle operator -(Bundle a, Bundle b) => Combine(a, b, -1);

        private static Bundle Combine(Bundle a, Bundle b, int sign)
        {
            var counts = new int[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < counts.Length; i++) counts[i] = a[i] + sign * b[i];
            return new Bundle(counts);
        }

        public bool Equals(Bundle other)
        {
            for (int i = 0; i < Math.Max(Length, other.Length); i++) if (this[i] != other[i]) return false;
            return true;
        }

        public override bool Equals(object obj) => obj is Bundle other && Equals(other);

        public override int GetHashCode()
        {
            int hash = 17;
            for (int i = 0; i < Length; i++) if (_counts[i] != 0) hash = unchecked(hash * 31 + _counts[i] * (i + 7));
            return hash;
        }

        public override string ToString() => _counts == null ? "[]" : "[" + string.Join(",", _counts) + "]";
    }
}
