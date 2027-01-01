using System;
using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Board;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>What both sides build for themselves instead of sending it. Equal content gives equal boards and rules.</summary>
    public interface IRoomContent
    {
        BoardState Board(int players, uint seed);
        MatchRules Rules(int players);

        /// <summary>Differs when two copies of the game would not play the same match.</summary>
        ulong Fingerprint { get; }
    }

    /// <summary>The host's way to reach its connections. Implemented by the network layer, or by memory in tests.</summary>
    public interface IRoomLink
    {
        void Send(ulong connection, byte[] message);
        void Close(ulong connection);
    }

    public enum RejectReason : byte
    {
        OtherVersion,
        RoomFull,
        MatchRunning,
        SeatGone,
        Removed,
        SeatTakenOver,
        RoomClosed,
        InvalidInvite,
        Saved
    }

    public sealed class RoomMember
    {
        public const int LongestName = RoomWire.LongestName;
        public int Id;
        public string Name;
        public bool Ready;
    }

    /// <summary>The room as every member sees it.</summary>
    public sealed class RoomInfo
    {
        public readonly List<RoomMember> Members = new List<RoomMember>();
        public int Owner;
        public uint Seed;

        /// <summary>Seconds per turn, or 0 for no limit.</summary>
        public int TurnSeconds;
        public bool InMatch;

        /// <summary>The smallest match has two players, so the board shown while waiting is never smaller.</summary>
        public int BoardPlayers => Math.Max(MatchEngine.MinPlayers, Members.Count);
        public RoomMember Find(int id) => Members.Find(m => m.Id == id);

        public bool CanStart
        {
            get
            {
                if (Members.Count < MatchEngine.MinPlayers) return false;
                foreach (RoomMember m in Members) if (!m.Ready && m.Id != Owner) return false;
                return true;
            }
        }
    }

    /// <summary>Who is connected and how long the match still waits for each seat.</summary>
    public sealed class Presence
    {
        public const float NoLimit = -1f;
        public bool[] Connected = Array.Empty<bool>();

        /// <summary>Seconds, or <see cref="NoLimit"/>.</summary>
        public float[] Remaining = Array.Empty<float>();
    }

    internal enum ClientMessage : byte
    {
        Hello = 1,
        Ready,
        Settings,
        Remove,
        Start,
        Command,
        BackToRoom,
        Goodbye
    }

    internal enum ServerMessage : byte
    {
        Welcome = 1,
        Rejected,
        Room,
        MatchStarted,
        Update,
        Refused,
        Presence
    }

    internal static class RoomWire
    {
        public const int Protocol = 2;
        public const int LongestName = 14;

        public static byte[] Pack(ClientMessage kind, Action<BinaryWriter> body = null) => Pack((byte)kind, body);
        public static byte[] Pack(ServerMessage kind, Action<BinaryWriter> body = null) => Pack((byte)kind, body);

        private static byte[] Pack(byte kind, Action<BinaryWriter> body)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(kind);
                body?.Invoke(w);
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Reads one message completely. Everything wrong with it ends as <see cref="InvalidDataException"/>.</summary>
        public static void Unpack(byte[] message, Action<byte, BinaryReader> read)
        {
            try
            {
                using (var stream = new MemoryStream(message, false))
                using (var r = new BinaryReader(stream))
                {
                    read(r.ReadByte(), r);
                    if (stream.Position != stream.Length) throw new InvalidDataException("There is extra data after the message.");
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is FormatException || e is IOException || e is ArgumentException)
            {
                throw new InvalidDataException("This message is damaged.", e);
            }
        }

        public static void Write(BinaryWriter w, RoomInfo room)
        {
            w.Write(room.Owner);
            w.Write(room.Seed);
            w.Write(room.TurnSeconds);
            w.Write(room.InMatch);
            w.Write((byte)room.Members.Count);
            foreach (RoomMember m in room.Members)
            {
                w.Write(m.Id);
                w.Write(m.Name);
                w.Write(m.Ready);
            }
        }

        public static RoomInfo ReadRoom(BinaryReader r)
        {
            var room = new RoomInfo { Owner = r.ReadInt32(), Seed = r.ReadUInt32(), TurnSeconds = r.ReadInt32(), InMatch = r.ReadBoolean() };
            int count = r.ReadByte();
            if (count > MatchEngine.MaxPlayers) throw new InvalidDataException("Too many members.");
            for (int i = 0; i < count; i++) room.Members.Add(new RoomMember { Id = r.ReadInt32(), Name = CleanName(r.ReadText(BinaryMatch.LongestText)), Ready = r.ReadBoolean() });
            return room;
        }

        public static void Write(BinaryWriter w, Presence presence)
        {
            w.Write((byte)presence.Connected.Length);
            for (int i = 0; i < presence.Connected.Length; i++)
            {
                w.Write(presence.Connected[i]);
                w.Write(presence.Remaining[i]);
            }
        }

        public static Presence ReadPresence(BinaryReader r)
        {
            int count = r.ReadByte();
            if (count > MatchEngine.MaxPlayers) throw new InvalidDataException("Too many seats.");
            var presence = new Presence { Connected = new bool[count], Remaining = new float[count] };
            for (int i = 0; i < count; i++)
            {
                presence.Connected[i] = r.ReadBoolean();
                presence.Remaining[i] = r.ReadSingle();
                if (float.IsNaN(presence.Remaining[i]) || float.IsInfinity(presence.Remaining[i])) throw new InvalidDataException("Bad time.");
            }
            return presence;
        }

        public static void WriteBlock(BinaryWriter w, byte[] block)
        {
            w.Write(block.Length);
            w.Write(block);
        }

        public static byte[] ReadBlock(BinaryReader r)
        {
            int length = r.ReadInt32();
            if (length < 0 || length > 1 << 20) throw new InvalidDataException("Bad block length.");
            byte[] block = r.ReadBytes(length);
            if (block.Length != length) throw new InvalidDataException("A block was cut.");
            return block;
        }

        /// <summary>Names are typed by strangers: no control characters, no line breaks, no more than fits a score row.</summary>
        public static string CleanName(string name)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char c in name ?? "")
                if (clean.Length < LongestName && !char.IsControl(c) && !char.IsSurrogate(c)
                    && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format
                    && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.LineSeparator
                    && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.ParagraphSeparator) clean.Append(c);
            return clean.ToString().Trim();
        }
    }
}
