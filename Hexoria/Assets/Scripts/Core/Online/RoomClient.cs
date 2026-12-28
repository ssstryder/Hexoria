using System;
using System.Collections.Generic;
using System.IO;
using Hexoria.Core.Board;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>One accepted command as this player may see it.</summary>
    public sealed class MatchUpdate
    {
        public MatchState State;
        public IReadOnlyList<MatchEvent> Events;

        /// <summary>This is the result of the player's own command.</summary>
        public bool IsAnswer;
    }

    /// <summary>
    /// A member's side of the room. It asks the host and remembers the latest answer; it decides nothing. What it knows of a
    /// match is only the copy that was filtered for its seat.
    /// </summary>
    public sealed class RoomClient
    {
        private readonly IRoomContent _content;
        private readonly Action<byte[]> _send;
        private BoardState _board;
        private MatchRules _rules;

        public RoomClient(IRoomContent content, Action<byte[]> send)
        {
            _content = content;
            _send = send;
        }

        public int Id { get; private set; }

        /// <summary>Proof of this seat, for coming back after losing the connection. Keep it private.</summary>
        public string Token { get; private set; } = "";
        public RoomInfo Room { get; private set; }
        public Presence Presence { get; private set; } = new Presence();
        public bool InMatch { get; private set; }
        public int Seat { get; private set; } = -1;
        public bool IsOwner => Room != null && Room.Owner == Id;

        public event Action Welcomed;
        public event Action<RejectReason> Rejected;

        /// <summary>The waiting room changed. After a match this is also how the return to the room is announced.</summary>
        public event Action RoomChanged;

        /// <summary>A match began, or this player came back to one. Carries everything needed to show it from nothing.</summary>
        public event Action<MatchState> MatchStarted;
        public event Action<MatchUpdate> Updated;
        public event Action<Refusal> Refused;
        public event Action PresenceChanged;

        /// <summary>First message on a new connection. A token asks for the seat it belongs to.</summary>
        public void Introduce(string name, string token) => Send(ClientMessage.Hello, w =>
        {
            w.Write(RoomWire.Protocol);
            w.Write(_content.Fingerprint);
            w.Write(RoomWire.CleanName(name));
            w.Write(token ?? "");
        });

        public void SetReady(bool ready) => Send(ClientMessage.Ready, w => w.Write(ready));
        public void ChangeSettings(uint seed, int turnSeconds) => Send(ClientMessage.Settings, w =>
        {
            w.Write(seed);
            w.Write(turnSeconds);
        });

        public void Remove(int member) => Send(ClientMessage.Remove, w => w.Write(member));
        public void StartMatch() => Send(ClientMessage.Start);
        public void Submit(MatchCommand command) => Send(ClientMessage.Command, w => MatchWire.Write(w, command));
        public void ReturnToRoom() => Send(ClientMessage.BackToRoom);
        public void SayGoodbye() => Send(ClientMessage.Goodbye);

        private void Send(ClientMessage kind, Action<BinaryWriter> body = null) => _send(RoomWire.Pack(kind, body));

        /// <summary>Throws <see cref="InvalidDataException"/> when the host sends something impossible; the connection is then useless.</summary>
        public void Receive(byte[] message)
        {
            Action announce = null;
            RoomWire.Unpack(message, (kind, r) => announce = Read((ServerMessage)kind, r));
            announce?.Invoke(); // outside the reader, so an error in a listener is not mistaken for damaged data
        }

        private Action Read(ServerMessage kind, BinaryReader r)
        {
            switch (kind)
            {
                case ServerMessage.Welcome:
                    Id = r.ReadInt32();
                    Token = r.ReadText(BinaryMatch.LongestText);
                    return () => Welcomed?.Invoke();
                case ServerMessage.Rejected:
                    var reason = (RejectReason)r.ReadByte();
                    return () => Rejected?.Invoke(reason);
                case ServerMessage.Room:
                    Room = RoomWire.ReadRoom(r);
                    if (Room.InMatch) return null; // the match itself follows
                    InMatch = false;
                    return () => RoomChanged?.Invoke();
                case ServerMessage.MatchStarted:
                    int seat = r.ReadByte(), players = r.ReadByte();
                    uint seed = r.ReadUInt32();
                    if (players < MatchEngine.MinPlayers || players > MatchEngine.MaxPlayers || seat >= players)
                        throw new InvalidDataException("Bad seat.");
                    _board = _content.Board(players, seed);
                    _rules = _content.Rules(players);
                    Seat = seat;
                    MatchState start = ReadState(r);
                    Presence = RoomWire.ReadPresence(r);
                    InMatch = true;
                    return () => MatchStarted?.Invoke(start);
                case ServerMessage.Update:
                    if (!InMatch) throw new InvalidDataException("No match is running.");
                    var update = new MatchUpdate { IsAnswer = r.ReadBoolean(), Events = MatchWire.ReadEvents(r), State = ReadState(r) };
                    Presence = RoomWire.ReadPresence(r);
                    return () =>
                    {
                        Updated?.Invoke(update);
                        PresenceChanged?.Invoke();
                    };
                case ServerMessage.Refused:
                    var refusal = (Refusal)r.ReadByte();
                    return () => Refused?.Invoke(refusal);
                case ServerMessage.Presence:
                    Presence = RoomWire.ReadPresence(r);
                    return () => PresenceChanged?.Invoke();
                default: throw new InvalidDataException("Unknown message.");
            }
        }

        private MatchState ReadState(BinaryReader r) => MatchSnapshot.ReadView(RoomWire.ReadBlock(r), _board, _rules, Seat);
    }
}
