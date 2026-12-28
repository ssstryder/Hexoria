using System;
using System.IO;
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
        private void Write(string file, byte[] data)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                string fresh = file + ".new";
                File.WriteAllBytes(fresh, data);
                if (File.Exists(file)) File.Replace(fresh, file, null);
                else File.Move(fresh, file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Report<string>(e); }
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
            Debug.LogWarning("[Hexoria] Online data could not be stored: " + e.Message);
            return null;
        }
    }
}
