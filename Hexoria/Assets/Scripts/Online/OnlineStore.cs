using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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
            /// <summary>Where the room is: an address on the network, or the code of an internet room.</summary>
            public string Address = "";
            public string Token = "";

            /// <summary>Only for internet rooms: the session, its password while the match runs, and when the seat was taken.</summary>
            public string Session = "", Password = "";
            public DateTime Since;

            /// <summary>The player chose to leave. They may come back, but not without asking.</summary>
            public bool Left;
            public bool IsInternet => Session.Length > 0;
        }

        private readonly string _folder;

        public OnlineStore(string folder) => _folder = folder;

        /// <summary>
        /// Development builds accept "-hexoriaProfile name", so several copies on one computer do not share a seat.
        /// </summary>
        public static OnlineStore Default()
        {
            string profile = PageLink.Profile.Length > 0 ? PageLink.Profile : "player";
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hexoriaProfile");
            if (at >= 0 && at + 1 < args.Length) profile = Path.GetFileName(args[at + 1]);
#endif
            return new OnlineStore(Path.Combine(Application.persistentDataPath, "Online", profile));
        }

        // A match over the internet must not take the place of one on the local network, which its host may still resume.
        private string SeatFile(bool internet) => Path.Combine(_folder, internet ? "room-seat.txt" : "seat.txt");
        private string MatchFile => Path.Combine(_folder, "match.bin");
        private string PausedFile => Path.Combine(_folder, "paused.bin");
        public bool HasPaused => Exists(PausedFile);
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
            byte[] bytes = Read(PausedFile, 2 * (MaxSnapshot + HeaderSize + DigestSize));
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
            get => ReadText(NameFile) ?? "";
            set => Write(NameFile, Encoding.UTF8.GetBytes(value));
        }

        /// <summary>The seat in a match over the internet, or on the local network. Null when there is none.</summary>
        public Seat ReadSeat(bool internet)
        {
            string[] lines = ReadText(SeatFile(internet))?.Replace("\r", "").Split('\n');
            if (lines == null || lines.Length != 2 && lines.Length != 6 || lines[1].Length == 0) return null;
            var seat = new Seat { Address = lines[0], Token = lines[1] };
            if (internet != (lines.Length == 6)) return null;
            if (!internet) return seat;
            if (!long.TryParse(lines[4], out long ticks) || ticks < 0 || ticks > DateTime.MaxValue.Ticks) return null;
            (seat.Session, seat.Password, seat.Since, seat.Left) = (lines[2], lines[3], new DateTime(ticks, DateTimeKind.Utc), lines[5] == "left");
            return seat;
        }

        public void WriteSeat(Seat seat)
        {
            Write(SeatFile(seat.IsInternet), Encoding.UTF8.GetBytes(seat.Address + "\n" + seat.Token + (seat.IsInternet
                ? $"\n{seat.Session}\n{seat.Password}\n{seat.Since.Ticks}\n{(seat.Left ? "left" : "playing")}" : "")));
        }

        public void ForgetSeat(string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            foreach (bool internet in new[] { true, false })
                if (ReadSeat(internet)?.Token == token) Delete(SeatFile(internet));
        }

        public bool HasMatch => Exists(MatchFile);

        /// <summary>The saved room and the port it was open on, or null.</summary>
        public byte[] ReadMatch(out ushort port)
        {
            port = 0;
            byte[] file = Read(MatchFile);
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

        /// <summary>The same names in the browser's storage, which knows no folders.</summary>
        private static string Key(string file) => "hexoria.online." + Path.GetFileName(Path.GetDirectoryName(file)) + "." + Path.GetFileName(file);

        private static bool Exists(string file) => PageLink.InBrowser ? PageLink.Load(Key(file)).Length > 0 : File.Exists(file);

        /// <summary>Null when there is none, when it cannot be read, or when it is longer than it can rightly be.</summary>
        private static byte[] Read(string file, int longest = int.MaxValue)
        {
            try
            {
                if (!Exists(file)) return null;
                if (!PageLink.InBrowser) return new FileInfo(file).Length > longest ? null : File.ReadAllBytes(file);
                byte[] data = Convert.FromBase64String(PageLink.Load(Key(file)));
                return data.Length > longest ? null : data;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                Report(e.GetType().Name);
                return null;
            }
        }

        private static string ReadText(string file)
        {
            byte[] data = Read(file);
            return data == null ? null : Encoding.UTF8.GetString(data);
        }

        /// <summary>Writes beside the old file and then swaps, so a crash never leaves half a match.</summary>
        private bool Write(string file, byte[] data)
        {
            if (PageLink.InBrowser)
            {
                bool kept = PageLink.Keep(Key(file), Convert.ToBase64String(data));
                if (!kept) Report("the browser keeps nothing");
                return kept;
            }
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
                Report(e.GetType().Name);
                return false;
            }
        }

        private static void Delete(string file)
        {
            if (PageLink.InBrowser)
            {
                PageLink.Keep(Key(file), "");
                return;
            }
            try { File.Delete(file); }
            catch (DirectoryNotFoundException) { }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Report(e.GetType().Name); }
        }

        /// <summary>Playing goes on without saving; only returning after a crash is lost.</summary>
        private static void Report(string why) => Debug.LogWarning("[Hexoria] Online data could not be stored: " + why);
    }
}
