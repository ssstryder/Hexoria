using System;
using System.IO;
using System.Security.Cryptography;
using UnityEngine;

namespace Hexoria.Online
{
    /// <summary>
    /// Remembers on this computer the seat to return to and, for a host, the running match. The match file holds every secret,
    /// which is no more than the host's game already has in memory.
    /// </summary>
    public sealed class OnlineStore
    {
        public sealed class Seat
        {
            public string Address = "", Token = "";
        }

        private readonly string _folder;

        public OnlineStore(string folder) => _folder = folder;

        /// <summary>
        /// Development builds accept "-hexoriaProfile name", so several copies on one computer do not share a seat.
        /// </summary>
        public static OnlineStore Default()
        {
            string profile = "player";
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hexoriaProfile");
            if (at >= 0 && at + 1 < args.Length) profile = Path.GetFileName(args[at + 1]);
#endif
            return new OnlineStore(Path.Combine(Application.persistentDataPath, "Online", profile));
        }

        private string SeatFile => Path.Combine(_folder, "seat.txt");
        private string MatchFile => Path.Combine(_folder, "match.bin");
        private string PausedFile => Path.Combine(_folder, "paused.bin");
        public bool HasPaused => File.Exists(PausedFile);
        // A single atomic replacement commits both copies of the SAME turn. Never roll
        // back to a different match or expose a previous room's seats after a failed write.
        private const int PausedMagic = 0x31505848; // HXP1
        private const int MaxSnapshot = 2 * 1024 * 1024; // RoomWire block plus room metadata
        private const int HeaderSize = 8, DigestSize = 32;

        public bool SavePaused(byte[] data)
        {
            if (data == null || data.Length == 0 || data.Length > MaxSnapshot) return false;
            using var hash = SHA256.Create();
            byte[] digest = hash.ComputeHash(data);
            int size = HeaderSize + data.Length + DigestSize;
            var bytes = new byte[size * 2];
            BitConverter.GetBytes(PausedMagic).CopyTo(bytes, 0);
            BitConverter.GetBytes(data.Length).CopyTo(bytes, 4);
            data.CopyTo(bytes, HeaderSize);
            digest.CopyTo(bytes, HeaderSize + data.Length);
            Buffer.BlockCopy(bytes, 0, bytes, size, size);
            return Write(PausedFile, bytes);
        }

        public byte[] ReadPaused(out bool recovered)
        {
            recovered = false;
            byte[] bytes = Read(PausedFile, path =>
            {
                using var input = File.OpenRead(path);
                if (input.Length < 4 || input.Length > 2 * (MaxSnapshot + HeaderSize + DigestSize)) return null;
                using var reader = new BinaryReader(input);
                return reader.ReadBytes((int)input.Length);
            });
            if (bytes == null || bytes.Length < 4) return null;
            byte[] primary = ReadCopy(bytes, 0);
            if (primary != null)
            {
                recovered = bytes.Length != 2 * (HeaderSize + primary.Length + DigestSize);
                return primary;
            }
            byte[] second = ReadCopy(bytes, bytes.Length / 2);
            if (second != null)
            {
                recovered = true;
                return second;
            }
            // Before 0.4.10 paused.bin contained the raw version-2 migration snapshot.
            return BitConverter.ToInt32(bytes, 0) == 2 ? bytes : null;
        }

        private static byte[] ReadCopy(byte[] bytes, int start)
        {
            if (bytes.Length - start < HeaderSize + DigestSize || BitConverter.ToInt32(bytes, start) != PausedMagic)
                return null;
            int length = BitConverter.ToInt32(bytes, start + 4);
            int offset = start + HeaderSize;
            if (length <= 0 || length > MaxSnapshot || length > bytes.Length - offset - DigestSize) return null;
            using var hash = SHA256.Create();
            byte[] digest = hash.ComputeHash(bytes, offset, length);
            for (int i = 0; i < digest.Length; i++)
                if (digest[i] != bytes[offset + length + i]) return null;
            var data = new byte[length];
            Buffer.BlockCopy(bytes, offset, data, 0, length);
            return data;
        }

        public void ClearPaused() => Delete(PausedFile);
        private string NameFile => Path.Combine(_folder, "name.txt");

        public string PlayerName
        {
            get => Read(NameFile, File.ReadAllText) ?? "";
            set => Write(NameFile, System.Text.Encoding.UTF8.GetBytes(value));
        }

        /// <summary>Null when there is none.</summary>
        public Seat ReadSeat()
        {
            string[] lines = Read(SeatFile, File.ReadAllLines);
            return lines != null && lines.Length == 2 && lines[1].Length > 0 ? new Seat { Address = lines[0], Token = lines[1] } : null;
        }

        public void WriteSeat(Seat seat)
        {
            if (seat == null) Delete(SeatFile);
            else Write(SeatFile, System.Text.Encoding.UTF8.GetBytes(seat.Address + "\n" + seat.Token));
        }

        public bool HasMatch => File.Exists(MatchFile);

        /// <summary>The saved room and the port it was open on, or null.</summary>
        public byte[] ReadMatch(out ushort port)
        {
            port = 0;
            byte[] file = Read(MatchFile, File.ReadAllBytes);
            if (file == null || file.Length < 3) return null;
            port = BitConverter.ToUInt16(file, 0);
            var save = new byte[file.Length - 2];
            Buffer.BlockCopy(file, 2, save, 0, save.Length);
            return save;
        }

        public void WriteMatch(byte[] save, ushort port)
        {
            if (save == null)
            {
                Delete(MatchFile);
                return;
            }
            var file = new byte[save.Length + 2];
            BitConverter.GetBytes(port).CopyTo(file, 0);
            save.CopyTo(file, 2);
            Write(MatchFile, file);
        }

        private static T Read<T>(string file, Func<string, T> read) where T : class
        {
            try { return File.Exists(file) ? read(file) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return Report<T>(e); }
        }

        /// <summary>Writes beside the old file and then swaps, so a crash never leaves half a match.</summary>
        private bool Write(string file, byte[] data)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                string fresh = file + ".new";
                File.WriteAllBytes(fresh, data);
                if (File.Exists(file)) File.Replace(fresh, file, null);
                else File.Move(fresh, file);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Report<string>(e);
                return false;
            }
        }

        private static void Delete(string file)
        {
            try { File.Delete(file); }
            catch (DirectoryNotFoundException) { }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Report<string>(e); }
        }

        /// <summary>Playing goes on without saving; only returning after a crash is lost.</summary>
        private static T Report<T>(Exception e) where T : class
        {
            Debug.LogWarning("[Hexoria] Online data could not be stored: " + e.GetType().Name);
            return null;
        }
    }
}
