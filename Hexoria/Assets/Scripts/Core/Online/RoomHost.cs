using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>
    /// The authority of an online room: members, their seats, the match and its clock. It knows connections only as numbers and
    /// needs no local player, so the same class can run inside a player's game or on a dedicated server.
    /// Not thread-safe: feed it from one thread.
    /// </summary>
    public sealed class RoomHost
    {
        /// <summary>After this long without a connection, a seat no longer holds up the match.</summary>
        public const double AbsentSeconds = 30;

        /// <summary>Everybody has to come back after the host restarts, so the first wait is longer.</summary>
        public const double RestoredSeconds = 120;

        /// <summary>Between two steps taken for someone, so the others can follow what happens.</summary>
        public const double StandInPause = 1.5;

        public const double HelloSeconds = 5;
        public const int LongestMessage = 2048;
        public static readonly int[] TurnLimits = { 0, 60, 90, 120, 180, 300 };

        private const int SaveFormat = 1;
        private const int MigrationFormat = 2;
        private const int MostStrangers = 16;
        private const double MessagesPerSecond = 15, MessageBurst = 40;

        private sealed class Member
        {
            public int Id;
            public string Name, Token;
            public bool Ready, HasLeft;
            public ulong? Connection;
            public double AbsentFor, Patience = AbsentSeconds;
            public bool IsAway => !Connection.HasValue && (HasLeft || AbsentFor >= Patience);
        }

        private sealed class Guest
        {
            public Member Member;
            public double Waited, Allowance = MessageBurst;
        }

        private readonly IRoomContent _content;
        private readonly IRoomLink _link;
        private readonly Func<IRandomSource> _randomSource;
        private readonly Dictionary<ulong, Guest> _guests = new Dictionary<ulong, Guest>();
        private readonly List<Member> _members = new List<Member>();
        private IRandomSource _random;
        private MatchEngine _engine;
        private TurnClock _clock;
        private double _standInWait;
        private int _nextId = 1, _owner;
        private uint _seed;
        private int _turnSeconds;

        /// <param name="randomSource">Creates the source for one match. It must be unpredictable: it rolls the dice.</param>
        private readonly string _invite;
        private bool _restoring;

        public RoomHost(IRoomContent content, IRoomLink link, uint seed, Func<IRandomSource> randomSource, string invite = "")
        {
            _content = content;
            _link = link;
            _seed = seed;
            _randomSource = randomSource;
            _invite = invite;
        }

        /// <summary>A saved room, so a match can go on after the host's computer stopped. Null when there is nothing to save.</summary>
        public event Action<byte[]> SaveChanged;

        public bool InMatch => _engine != null;
        public int MatchVersion => _engine?.State.Version ?? -1;
        public IEnumerable<ulong> ConnectedMembers => _members.Where(m => m.Connection.HasValue).Select(m => m.Connection.Value);
        public static bool CarriesState(byte[] packet) => packet.Length > 0 &&
            (packet[0] == (byte)ServerMessage.MatchStarted || packet[0] == (byte)ServerMessage.Update);
        public int MemberCount => _members.Count;

        /// <summary>For tests and tools. It holds every secret of the match.</summary>
        internal MatchState State => _engine?.State;

        // --- connections ---------------------------------------------------------------------------------------------

        public void Connected(ulong connection)
        {
            // Strangers make room for each other, so they cannot keep out a player who comes back.
            List<KeyValuePair<ulong, Guest>> strangers = _guests.Where(g => g.Value.Member == null).ToList();
            if (strangers.Count >= MostStrangers) Drop(strangers.OrderByDescending(g => g.Value.Waited).First().Key);
            _guests[connection] = new Guest();
        }

        public void Disconnected(ulong connection)
        {
            if (!_guests.TryGetValue(connection, out Guest guest)) return;
            _guests.Remove(connection);
            if (guest.Member != null && guest.Member.Connection == connection) Detach(guest.Member, false);
        }

        public void Receive(ulong connection, byte[] message)
        {
            if (!_guests.TryGetValue(connection, out Guest guest)) return;
            if (message.Length > LongestMessage || --guest.Allowance < 0)
            {
                Drop(connection);
                return;
            }
            try
            {
                RoomWire.Unpack(message, (kind, r) => Read(connection, guest, (ClientMessage)kind, r));
            }
            catch (InvalidDataException)
            {
                Drop(connection); // an honest client never sends this
            }
        }

        private void Drop(ulong connection)
        {
            _link.Close(connection);
            Disconnected(connection);
        }

        private void Reject(ulong connection, RejectReason reason)
        {
            _link.Send(connection, RoomWire.Pack(ServerMessage.Rejected, w => w.Write((byte)reason)));
            Drop(connection);
        }

        private void Detach(Member member, bool left)
        {
            member.Connection = null;
            member.AbsentFor = 0;
            member.HasLeft = left;
            if (_restoring)
            {
                member.Token = NewToken();
                SendRoom();
                return;
            }
            if (InMatch)
            {
                SendPresence();
                return;
            }
            _members.Remove(member);
            if (_members.Count > 0 && member.Id == _owner) _owner = _members[0].Id;
            SendRoom();
        }

        /// <summary>Tells every guest that the room is gone. A running match stays in the last save.</summary>
        public void Close(RejectReason reason = RejectReason.RoomClosed)
        {
            foreach (ulong connection in _guests.Keys)
            {
                _link.Send(connection, RoomWire.Pack(ServerMessage.Rejected, w => w.Write((byte)reason)));
                _link.Close(connection);
            }
            _guests.Clear();
        }

        // --- messages ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Each message is read to its end before anything happens, so one that turns out to be damaged changes nothing.
        /// </summary>
        private void Read(ulong connection, Guest guest, ClientMessage kind, BinaryReader r)
        {
            Member member = guest.Member;
            if (kind == ClientMessage.Hello)
            {
                int protocol = r.ReadInt32();
                ulong fingerprint = r.ReadUInt64();
                string name = r.ReadText(BinaryMatch.LongestText), token = r.ReadText(BinaryMatch.LongestText);
                RequireEnd(r);
                if (member != null) throw new InvalidDataException("Already introduced.");
                if (protocol != RoomWire.Protocol || fingerprint != _content.Fingerprint) Reject(connection, RejectReason.OtherVersion);
                else if (SameToken(token, _invite)) Join(connection, guest, name);
                else if (token.Length == 0 || token.StartsWith("HX-", StringComparison.Ordinal))
                    Reject(connection, RejectReason.InvalidInvite);
                else Return(connection, guest, token);
                return;
            }
            if (member == null) throw new InvalidDataException("Not introduced yet.");

            bool owner = member.Id == _owner;
            switch (kind)
            {
                case ClientMessage.Ready:
                    bool ready = r.ReadBoolean();
                    RequireEnd(r);
                    if (InMatch) return;
                    member.Ready = ready;
                    SendRoom();
                    break;
                case ClientMessage.Settings:
                    uint seed = r.ReadUInt32();
                    int turnSeconds = r.ReadInt32();
                    RequireEnd(r);
                    if (!owner || InMatch || Array.IndexOf(TurnLimits, turnSeconds) < 0) return;
                    if (seed == _seed && turnSeconds == _turnSeconds) return;
                    _seed = seed;
                    _turnSeconds = turnSeconds;
                    // Being ready meant being ready for the earlier settings.
                    foreach (Member m in _members) m.Ready = false;
                    SendRoom();
                    break;
                case ClientMessage.Remove:
                    int id = r.ReadInt32();
                    RequireEnd(r);
                    Member removed = _members.Find(m => m.Id == id);
                    if (owner && !InMatch && removed != null && removed != member && removed.Connection.HasValue)
                        Reject(removed.Connection.Value, RejectReason.Removed);
                    break;
                case ClientMessage.Start:
                    RequireEnd(r);
                    if (owner && _restoring && _members.All(m => m.Connection.HasValue))
                    {
                        _restoring = false;
                        foreach (var m in _members) SendMatch(m);
                    }
                    else if (owner && !InMatch && Info().CanStart) StartMatch();
                    break;
                case ClientMessage.Command:
                    MatchCommand command = MatchWire.ReadCommand(r, _members.IndexOf(member));
                    RequireEnd(r);
                    if (InMatch && !_restoring) Execute(command, member);
                    break;
                case ClientMessage.BackToRoom:
                    RequireEnd(r);
                    if (owner && InMatch && _engine.State.Phase == MatchPhase.Finished) EndMatch();
                    break;
                case ClientMessage.Goodbye:
                    RequireEnd(r);
                    _link.Close(connection);
                    _guests.Remove(connection);
                    Detach(member, true);
                    break;
                default: throw new InvalidDataException("Unknown message.");
            }
        }

        private static void RequireEnd(BinaryReader r)
        {
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("There is extra data after the message.");
        }

        private void Join(ulong connection, Guest guest, string name)
        {
            if (InMatch) Reject(connection, RejectReason.MatchRunning);
            else if (_members.Count >= MatchEngine.MaxPlayers) Reject(connection, RejectReason.RoomFull);
            else
            {
                var member = new Member { Id = _nextId++, Name = UniqueName(name), Token = NewToken() };
                if (_members.Count == 0) _owner = member.Id;
                _members.Add(member);
                Attach(connection, guest, member);
                SendRoom();
            }
        }

        private void Return(ulong connection, Guest guest, string token)
        {
            Member member = _members.Find(m => SameToken(m.Token, token));
            if (member == null)
            {
                Reject(connection, RejectReason.SeatGone);
                return;
            }
            if (member.Connection.HasValue)
            {
                // The old connection is dead but not noticed yet, or the player moved to another copy of the game.
                ulong old = member.Connection.Value;
                member.Connection = null;
                Reject(old, RejectReason.SeatTakenOver);
            }
            if (_restoring) member.Token = NewToken(); // consume the invitation before welcoming the guest
            Attach(connection, guest, member);
            if (InMatch && !_restoring)
            {
                _link.Send(connection, RoomWire.Pack(ServerMessage.Room, w => RoomWire.Write(w, Info())));
                SendMatch(member);
                SendPresence();
            }
            else SendRoom();
        }

        private void Attach(ulong connection, Guest guest, Member member)
        {
            guest.Member = member;
            member.Connection = connection;
            member.AbsentFor = 0;
            member.HasLeft = false;
            member.Patience = AbsentSeconds;
            _link.Send(connection, RoomWire.Pack(ServerMessage.Welcome, w =>
            {
                w.Write(member.Id);
                w.Write(member.Token);
            }));
        }

        private string UniqueName(string name)
        {
            string clean = RoomWire.CleanName(name);
            if (clean.Length == 0) clean = "Player";
            string unique = clean;
            for (int n = 2; _members.Exists(m => m.Name == unique); n++)
            {
                string suffix = " " + n;
                unique = clean.Substring(0, Math.Min(clean.Length, RoomWire.LongestName - suffix.Length)).TrimEnd() + suffix;
            }
            return unique;
        }

        /// <summary>128 unpredictable bits: whoever knows it can sit down on this seat.</summary>
        private static string NewToken()
        {
            var bytes = new byte[16];
            using (var source = System.Security.Cryptography.RandomNumberGenerator.Create()) source.GetBytes(bytes);
            return BitConverter.ToString(bytes).Replace("-", "");
        }

        /// <summary>Takes the same time wherever the first difference is.</summary>
        private static bool SameToken(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }

        // --- match ---------------------------------------------------------------------------------------------------

        private void StartMatch()
        {
            int players = _members.Count;
            _random = _randomSource();
            _engine = new MatchEngine(_content.Board(players, _seed), _content.Rules(players), _members.Select(m => m.Name).ToArray(), _random);
            _clock = new TurnClock(players, _turnSeconds);
            _standInWait = 0;
            foreach (Member m in _members)
            {
                m.Ready = false;
                SendMatch(m);
            }
            Save();
        }

        private void Execute(MatchCommand command, Member author)
        {
            CommandResult result = _engine.Execute(command);
            if (!result.Accepted)
            {
                if (author?.Connection != null)
                    _link.Send(author.Connection.Value, RoomWire.Pack(ServerMessage.Refused, w => w.Write((byte)result.Refusal)));
                return;
            }
            _clock.Advance(_engine.State, 0);
            for (int seat = 0; seat < _members.Count; seat++)
            {
                if (!_members[seat].Connection.HasValue) continue;
                int viewer = seat;
                _link.Send(_members[seat].Connection.Value, RoomWire.Pack(ServerMessage.Update, w =>
                {
                    w.Write(_members[viewer] == author);
                    MatchWire.Write(w, MatchView.Filter(result.Events, viewer));
                    RoomWire.WriteBlock(w, MatchSnapshot.Write(MatchView.For(_engine.State, viewer)));
                    RoomWire.Write(w, Presence());
                }));
            }
            Save();
        }

        private void EndMatch()
        {
            _engine = null;
            _clock = null;
            _members.RemoveAll(m => !m.Connection.HasValue);
            SendRoom();
            SaveChanged?.Invoke(null);
        }

        private void SendMatch(Member member)
        {
            if (!member.Connection.HasValue) return;
            int seat = _members.IndexOf(member);
            _link.Send(member.Connection.Value, RoomWire.Pack(ServerMessage.MatchStarted, w =>
            {
                w.Write((byte)seat);
                w.Write((byte)_members.Count);
                w.Write(_seed);
                RoomWire.WriteBlock(w, MatchSnapshot.Write(MatchView.For(_engine.State, seat)));
                RoomWire.Write(w, Presence());
            }));
        }

        private RoomInfo Info()
        {
            var info = new RoomInfo { Owner = _owner, Seed = _seed, TurnSeconds = _turnSeconds, InMatch = InMatch && !_restoring };
            foreach (Member m in _members) info.Members.Add(new RoomMember { Id = m.Id, Name = m.Name, Ready = _restoring ? m.Connection.HasValue : m.Ready });
            return info;
        }

        private Presence Presence()
        {
            int seats = _members.Count;
            var presence = new Presence { Connected = new bool[seats], Remaining = new float[seats] };
            for (int seat = 0; seat < seats; seat++)
            {
                Member m = _members[seat];
                presence.Connected[seat] = m.Connection.HasValue;
                double remaining = _clock.Remaining(_engine.State, seat);
                if (!m.Connection.HasValue && _engine.State.WaitsFor(seat))
                    remaining = Math.Min(remaining, m.HasLeft ? 0 : Math.Max(0, m.Patience - m.AbsentFor));
                presence.Remaining[seat] = double.IsInfinity(remaining) ? Online.Presence.NoLimit : (float)remaining;
            }
            return presence;
        }

        private void SendRoom() => SendAll(RoomWire.Pack(ServerMessage.Room, w => RoomWire.Write(w, Info())));
        private void SendPresence() => SendAll(RoomWire.Pack(ServerMessage.Presence, w => RoomWire.Write(w, Presence())));

        private void SendAll(byte[] message)
        {
            foreach (Member m in _members) if (m.Connection.HasValue) _link.Send(m.Connection.Value, message);
        }

        // --- time ----------------------------------------------------------------------------------------------------

        /// <summary>Call regularly. Drops silent connections and acts for seats that hold up the match.</summary>
        public void Tick(double seconds)
        {
            foreach (KeyValuePair<ulong, Guest> g in _guests.ToArray())
            {
                g.Value.Allowance = Math.Min(MessageBurst, g.Value.Allowance + seconds * MessagesPerSecond);
                if (g.Value.Member == null && (g.Value.Waited += seconds) > HelloSeconds) Drop(g.Key);
            }
            if (_restoring) return;
            foreach (Member m in _members) if (!m.Connection.HasValue) m.AbsentFor += seconds;
            // With nobody watching, the match waits for the first player to return.
            if (!InMatch || !_members.Exists(m => m.Connection.HasValue)) return;

            _clock.Advance(_engine.State, seconds);
            _standInWait -= seconds;
            if (_standInWait > 0) return;
            // The player on turn goes first: ending their turn also settles whatever the others were asked.
            for (int i = 0; i < _members.Count; i++)
            {
                int seat = (_engine.State.CurrentPlayer + i) % _members.Count;
                if (!_engine.State.WaitsFor(seat)) continue;
                if (!_members[seat].IsAway && _clock.Remaining(_engine.State, seat) > 0) continue;
                _standInWait = StandInPause;
                Execute(StandIn.Next(_engine.State, seat, _random), null);
                return;
            }
        }

        // --- saving --------------------------------------------------------------------------------------------------

        private void Save() => SaveChanged?.Invoke(_engine.State.Phase == MatchPhase.Finished ? null : Pack());

        /// <summary>Only the elected Relay host receives the full save. It keeps its original seat.</summary>
        /// <param name="hostAbsent">Seconds since the host before was last heard of, or null when that player chose to leave. A
        /// lost host has as long to come back as anyone else.</param>
        public static RoomHost Migrate(byte[] save, IRoomContent content, IRoomLink link,
            Func<IRandomSource> randomSource, string token, float? hostAbsent = null)
        {
            RoomHost host = Restore(save, content, link, randomSource, out _, true);
            Member next = host._members.Find(m => SameToken(m.Token, token));
            if (next == null || next.Id == host._owner)
                throw new InvalidDataException("The selected host does not have a guest seat in this match.");
            foreach (Member member in host._members)
            {
                member.Patience = AbsentSeconds;
                if (member.Id != host._owner) continue;
                member.HasLeft |= !hostAbsent.HasValue;
                member.AbsentFor = hostAbsent ?? 0;
            }
            host._owner = next.Id;
            return host;
        }

        public byte[] MigrationSave() => InMatch && _engine.State.Phase != MatchPhase.Finished ? Pack(true) : null;

        public static RoomHost Reopen(byte[] save, IRoomContent content, IRoomLink link,
            Func<IRandomSource> randomSource, out string token)
        {
            var host = Restore(save, content, link, randomSource, out _, true);
            host._restoring = true;
            foreach (var member in host._members) member.Token = NewToken();
            token = host._members.Find(m => m.Id == host._owner).Token;
            return host;
        }

        public string SeatInvitation(int id) => _restoring
            ? _members.Find(m => m.Id == id && m.Id != _owner && !m.Connection.HasValue)?.Token : null;

        private byte[] Pack(bool migrating = false)
        {
            using (var stream = new MemoryStream())
            using (var w = new BinaryWriter(stream))
            {
                w.Write(migrating ? MigrationFormat : SaveFormat);
                w.Write(_content.Fingerprint);
                w.Write(_seed);
                w.Write(_turnSeconds);
                w.Write(_owner);
                w.Write(_members.Count);
                foreach (Member m in _members)
                {
                    w.Write(m.Id);
                    w.Write(m.Name);
                    w.Write(m.Token);
                }
                RoomWire.WriteBlock(w, MatchSnapshot.Write(_engine.State));
                if (migrating)
                    for (int i = 0; i < _members.Count; i++)
                    {
                        w.Write(_members[i].HasLeft);
                        w.Write(_clock.Elapsed(i));
                    }
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>
        /// Opens a saved room with every seat empty; players return with their tokens. The owner's token lets the host's own
        /// player do the same. Throws <see cref="InvalidDataException"/> for a file that is damaged or from another version.
        /// </summary>
        public static RoomHost Restore(byte[] save, IRoomContent content, IRoomLink link, Func<IRandomSource> randomSource, out string ownerToken)
            => Restore(save, content, link, randomSource, out ownerToken, false);

        private static RoomHost Restore(byte[] save, IRoomContent content, IRoomLink link, Func<IRandomSource> randomSource, out string ownerToken, bool migrating)
        {
            try
            {
                using (var stream = new MemoryStream(save, false))
                using (var r = new BinaryReader(stream))
                {
                    if (r.ReadInt32() != (migrating ? MigrationFormat : SaveFormat) || r.ReadUInt64() != content.Fingerprint)
                        throw new InvalidDataException("This match was saved by another version.");
                    var host = new RoomHost(content, link, r.ReadUInt32(), randomSource) { _turnSeconds = r.ReadInt32(), _owner = r.ReadInt32() };
                    int members = r.ReadInt32();
                    if (members < MatchEngine.MinPlayers || members > MatchEngine.MaxPlayers) throw new InvalidDataException("Bad number of members.");
                    for (int i = 0; i < members; i++)
                        host._members.Add(new Member { Id = r.ReadInt32(), Name = r.ReadText(BinaryMatch.LongestText), Token = r.ReadText(BinaryMatch.LongestText), Patience = RestoredSeconds });
                    host._nextId = host._members.Max(m => m.Id) + 1;
                    MatchState state = MatchSnapshot.Read(RoomWire.ReadBlock(r), content.Board(members, host._seed), content.Rules(members));
                    if (state.Players.Count != members || Array.IndexOf(TurnLimits, host._turnSeconds) < 0) throw new InvalidDataException("Bad room.");
                    Member owner = host._members.Find(m => m.Id == host._owner);
                    if (owner == null || host._members.Exists(m => m.Token.Length == 0)) throw new InvalidDataException("Bad member.");
                    host._random = randomSource();
                    host._engine = new MatchEngine(state, host._random);
                    host._clock = new TurnClock(members, host._turnSeconds);
                    if (migrating)
                        for (int i = 0; i < members; i++)
                        {
                            host._members[i].HasLeft = r.ReadBoolean();
                            host._clock.RestoreElapsed(state, i, r.ReadDouble());
                        }
                    ownerToken = owner.Token;
                    return host;
                }
            }
            catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException)
            {
                throw new InvalidDataException("This saved match is damaged.", e);
            }
        }
    }
}
