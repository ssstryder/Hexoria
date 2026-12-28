using System;
using System.Collections.Generic;
using System.Text;

namespace Hexoria.Core.Util
{
    /// <summary>
    /// Makes a QR code from a short text: byte mode, error correction level M, versions 1 to 6. That is up to 106 bytes, more
    /// than any address of a room needs.
    /// </summary>
    public static class QrCode
    {
        public const int LongestText = 106;

        // For versions 1 to 6 at level M: data bytes per block, blocks, correction bytes per block. All blocks are equally long.
        private static readonly int[] DataPerBlock = { 16, 28, 44, 32, 43, 27 };
        private static readonly int[] Blocks = { 1, 1, 1, 2, 2, 4 };
        private static readonly int[] CorrectionPerBlock = { 10, 16, 26, 18, 24, 16 };

        /// <summary>The dark modules, as [row, column], without the quiet border of four modules that a reader needs.</summary>
        public static bool[,] Encode(string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            int v = 0;
            while (v < Blocks.Length && bytes.Length + 2 > DataPerBlock[v] * Blocks[v]) v++;
            if (v == Blocks.Length) throw new ArgumentException($"A QR code here holds {LongestText} bytes at most.", nameof(text));

            byte[] codewords = Interleave(Pack(bytes, DataPerBlock[v] * Blocks[v]), v);
            int size = 21 + 4 * v;
            var dark = new bool[size, size];
            var taken = new bool[size, size]; // finder patterns and the like, which hold no data
            DrawPatterns(dark, taken, v);
            DrawData(dark, taken, codewords);

            bool[,] best = null;
            int lowest = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                var candidate = (bool[,])dark.Clone();
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                        if (!taken[r, c] && Flips(mask, r, c)) candidate[r, c] = !candidate[r, c];
                DrawFormat(candidate, mask);
                int penalty = Penalty(candidate);
                if (penalty >= lowest) continue;
                lowest = penalty;
                best = candidate;
            }
            return best;
        }

        // --- bytes ---------------------------------------------------------------------------------------------------

        /// <summary>Mode, length, text, end mark and filling.</summary>
        private static byte[] Pack(byte[] text, int capacity)
        {
            var bits = new List<bool>(capacity * 8);
            void Add(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0);
            }
            Add(4, 4);
            Add(text.Length, 8);
            foreach (byte b in text) Add(b, 8);
            Add(0, Math.Min(4, capacity * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            for (int filler = 0xEC; bits.Count < capacity * 8; filler ^= 0xEC ^ 0x11) Add(filler, 8);

            var result = new byte[capacity];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) result[i / 8] |= (byte)(0x80 >> i % 8);
            return result;
        }

        private static byte[] Interleave(byte[] data, int v)
        {
            int blocks = Blocks[v], perBlock = DataPerBlock[v], correction = CorrectionPerBlock[v];
            var result = new byte[blocks * (perBlock + correction)];
            byte[] divisor = Divisor(correction);
            for (int b = 0; b < blocks; b++)
            {
                var block = new byte[perBlock];
                Array.Copy(data, b * perBlock, block, 0, perBlock);
                for (int i = 0; i < perBlock; i++) result[i * blocks + b] = block[i];
                byte[] rest = Remainder(block, divisor);
                for (int i = 0; i < correction; i++) result[(perBlock + i) * blocks + b] = rest[i];
            }
            return result;
        }

        /// <summary>Product in the field of 256 elements that Reed-Solomon correction uses.</summary>
        private static byte Multiply(int a, int b)
        {
            int product = 0;
            for (int i = 7; i >= 0; i--)
            {
                product = product << 1 ^ (product >> 7) * 0x11D;
                product ^= (b >> i & 1) * a;
            }
            return (byte)product;
        }

        private static byte[] Divisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 2);
            }
            return result;
        }

        private static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                byte factor = (byte)(b ^ result[0]);
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }

        // --- modules -------------------------------------------------------------------------------------------------

        private static void DrawPatterns(bool[,] dark, bool[,] taken, int v)
        {
            int size = dark.GetLength(0);
            void Set(int r, int c, bool on)
            {
                if (r < 0 || c < 0 || r >= size || c >= size) return;
                dark[r, c] = on;
                taken[r, c] = true;
            }
            for (int i = 0; i < size; i++)
            {
                Set(6, i, i % 2 == 0);
                Set(i, 6, i % 2 == 0);
            }
            foreach ((int row, int column) in new[] { (3, 3), (3, size - 4), (size - 4, 3) })
                for (int r = -4; r <= 4; r++)
                    for (int c = -4; c <= 4; c++)
                    {
                        int ring = Math.Max(Math.Abs(r), Math.Abs(c));
                        Set(row + r, column + c, ring != 2 && ring != 4);
                    }
            if (v > 0)
                for (int r = -2; r <= 2; r++)
                    for (int c = -2; c <= 2; c++) Set(size - 7 + r, size - 7 + c, Math.Max(Math.Abs(r), Math.Abs(c)) != 1);
            // Room for the format, which is drawn once the mask is known.
            for (int i = 0; i < 9; i++)
            {
                taken[8, i] = taken[i, 8] = true;
                if (i < 8) taken[8, size - 1 - i] = taken[size - 1 - i, 8] = true;
            }
        }

        /// <summary>Fills the free modules in pairs of columns, from the right, up and down in turn.</summary>
        private static void DrawData(bool[,] dark, bool[,] taken, byte[] codewords)
        {
            int size = dark.GetLength(0), bit = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5; // the column of the timing pattern
                bool up = (right + 1 & 2) == 0;
                for (int step = 0; step < size; step++)
                    for (int side = 0; side < 2; side++)
                    {
                        int r = up ? size - 1 - step : step, c = right - side;
                        if (taken[r, c] || bit >= codewords.Length * 8) continue;
                        dark[r, c] = (codewords[bit / 8] >> 7 - bit % 8 & 1) != 0;
                        bit++;
                    }
            }
        }

        private static bool Flips(int mask, int r, int c)
        {
            switch (mask)
            {
                case 0: return (r + c) % 2 == 0;
                case 1: return r % 2 == 0;
                case 2: return c % 3 == 0;
                case 3: return (r + c) % 3 == 0;
                case 4: return (r / 2 + c / 3) % 2 == 0;
                case 5: return r * c % 2 + r * c % 3 == 0;
                case 6: return (r * c % 2 + r * c % 3) % 2 == 0;
                default: return ((r + c) % 2 + r * c % 3) % 2 == 0;
            }
        }

        private static void DrawFormat(bool[,] dark, int mask)
        {
            int size = dark.GetLength(0), rest = mask; // level M is written as 00
            for (int i = 0; i < 10; i++) rest = rest << 1 ^ (rest >> 9) * 0x537;
            int bits = (mask << 10 | rest) ^ 0x5412;
            bool Bit(int i) => (bits >> i & 1) != 0;

            for (int i = 0; i <= 5; i++) dark[i, 8] = Bit(i);
            dark[7, 8] = Bit(6);
            dark[8, 8] = Bit(7);
            dark[8, 7] = Bit(8);
            for (int i = 9; i < 15; i++) dark[8, 14 - i] = Bit(i);
            for (int i = 0; i < 8; i++) dark[8, size - 1 - i] = Bit(i);
            for (int i = 8; i < 15; i++) dark[size - 15 + i, 8] = Bit(i);
            dark[size - 8, 8] = true;
        }

        /// <summary>How hard a code is to read: long runs, blocks, patterns like a finder, and too much of one shade.</summary>
        private static int Penalty(bool[,] dark)
        {
            int size = dark.GetLength(0), penalty = 0, count = 0;
            for (int line = 0; line < size; line++)
                foreach (bool across in new[] { true, false })
                {
                    bool At(int i) => across ? dark[line, i] : dark[i, line];
                    int run = 1, history = 0;
                    for (int i = 0; i < size; i++)
                    {
                        if (i > 0) run = At(i) == At(i - 1) ? run + 1 : 1;
                        if (run == 5) penalty += 3;
                        else if (run > 5) penalty++;
                        history = (history << 1 | (At(i) ? 1 : 0)) & 0x7FF;
                        if (i >= 10 && (history == 0x5D0 || history == 0x05D)) penalty += 40;
                    }
                }
            for (int r = 0; r < size; r++)
                for (int c = 0; c < size; c++)
                {
                    if (dark[r, c]) count++;
                    if (r > 0 && c > 0 && dark[r, c] == dark[r - 1, c] && dark[r, c] == dark[r, c - 1] && dark[r, c] == dark[r - 1, c - 1]) penalty += 3;
                }
            return penalty + Math.Abs(count * 20 - size * size * 10) / (size * size) * 10;
        }
    }
}
