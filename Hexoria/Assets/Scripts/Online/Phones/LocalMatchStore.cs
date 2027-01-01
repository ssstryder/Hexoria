using System;
using System.IO;
using Hexoria.Core.Board;
using Hexoria.Core.Match;

namespace Hexoria.Online.Phones
{
    /// <summary>One private save per table. Never put this in the phone server's public files.</summary>
    internal sealed class LocalMatchStore
    {
        private const int Format = 1;
        private readonly string _file;
        private readonly ulong _fingerprint;
        private string Backup => _file + ".bak";
        private bool _usingBackup;

        public LocalMatchStore(string folder, ulong fingerprint)
        {
            _file = Path.Combine(folder, "local.bin");
            _fingerprint = fingerprint;
        }

        public bool Exists => File.Exists(_file) || File.Exists(Backup);

        public bool Save(MatchState state, bool newMatch = false)
        {
            try
            {
                if (state.Phase == MatchPhase.Finished)
                {
                    if (File.Exists(Backup)) File.Delete(Backup);
                    if (File.Exists(_file)) File.Delete(_file);
                    return true;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_file));
                string temp = _file + ".new";
                using (var writer = new BinaryWriter(File.Create(temp)))
                {
                    writer.Write(Format);
                    writer.Write(_fingerprint);
                    writer.Write(state.Players.Count);
                    writer.Write(checked((uint)state.Board.Seed));
                    writer.Write(MatchSnapshot.Write(state));
                }

                // Never rotate a damaged file over a good backup, or restore a different match.
                if (newMatch && File.Exists(Backup)) File.Delete(Backup);
                if (File.Exists(_file)) File.Replace(temp, _file, newMatch || _usingBackup ? null : Backup);
                else File.Move(temp, _file);
                _usingBackup = false;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        public MatchState Load(Func<int, uint, BoardState> board, Func<int, MatchRules> rules, out bool recovered)
        {
            MatchState state = Read(_file);
            bool fromBackup = state == null;
            if (fromBackup) state = Read(Backup);
            recovered = _usingBackup = state != null && fromBackup;
            return state;

            MatchState Read(string path)
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    using var reader = new BinaryReader(File.OpenRead(path));
                    if (reader.BaseStream.Length > 1024 * 1024 || reader.ReadInt32() != Format || reader.ReadUInt64() != _fingerprint) return null;
                    int count = reader.ReadInt32();
                    if (count < MatchEngine.MinPlayers || count > MatchEngine.MaxPlayers) return null;
                    uint seed = reader.ReadUInt32();
                    byte[] data = reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position));
                    MatchState loaded = MatchSnapshot.Read(data, board(count, seed), rules(count));
                    return loaded.Players.Count == count && loaded.Phase != MatchPhase.Finished ? loaded : null;
                }
                catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                {
                    return null;
                }
            }
        }
    }
}
