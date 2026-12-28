using System;
using System.IO;
using System.Text;
using Hexoria.Core.Util;
using NUnit.Framework;

namespace Hexoria.Tests
{
    public class QrCodeTests
    {
        /// <summary>
        /// These patterns were read back by macOS's own code reader (Tools/qr/read.swift) before their fingerprints were written
        /// down here. Each text needs another size. HEXORIA_QR names a folder to write the pictures to.
        /// </summary>
        [TestCase("HEXORIA", 21, 3626913909u)]
        [TestCase("http://192.168.1.20:8080/?k=0123456789", 29, 2200201850u)]
        [TestCase("http://192.168.100.200:8087/?k=0123456789&more=abcdefghijklmnopqrstuvwxyz", 37, 778078327u)]
        [TestCase("http://192.168.100.200:8087/?k=0123456789&more=abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ012345", 41, 3551950942u)]
        public void PatternsAreTheOnesAReaderUnderstood(string text, int size, uint fingerprint)
        {
            bool[,] dark = QrCode.Encode(text);
            string folder = Environment.GetEnvironmentVariable("HEXORIA_QR");
            if (!string.IsNullOrEmpty(folder)) Write(Path.Combine(folder, $"{text.Length}.pbm"), dark);
            Assert.That(dark.GetLength(0), Is.EqualTo(size));
            uint hash = 2166136261;
            foreach (bool d in dark) hash = unchecked((hash ^ (d ? 1u : 0u)) * 16777619);
            Assert.That(hash, Is.EqualTo(fingerprint));
        }

        [Test]
        public void TooMuchTextIsRefused()
        {
            Assert.DoesNotThrow(() => QrCode.Encode(new string('x', QrCode.LongestText)));
            Assert.Throws<ArgumentException>(() => QrCode.Encode(new string('x', QrCode.LongestText + 1)));
        }

        private static void Write(string path, bool[,] dark)
        {
            int size = dark.GetLength(0), side = size + 8;
            var text = new StringBuilder($"P1 {side} {side}\n");
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                    text.Append(y >= 4 && x >= 4 && y < size + 4 && x < size + 4 && dark[y - 4, x - 4] ? "1 " : "0 ");
            File.WriteAllText(path, text.ToString());
        }
    }
}
