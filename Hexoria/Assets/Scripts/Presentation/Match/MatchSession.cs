using System;
using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Presentation.Board;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>
    /// The only door between the interface and the rules. Callers submit commands and listen for the outcome. The authority is
    /// either an engine in this process, for a match on one computer, or a room host that answers over the network. In the second
    /// case <see cref="State"/> is only the copy filtered for <see cref="LocalSeat"/>.
    /// </summary>
    public sealed class MatchSession : MonoBehaviour
    {
        /// <summary>All hands on this screen, as tests and recordings play.</summary>
        public const int SharedScreen = -1;

        /// <summary>This screen only shows the board. Everyone plays from their own phone.</summary>
        public const int Table = -2;

        [SerializeField] private BoardSession board;
        private readonly Queue<MatchUpdate> _updates = new Queue<MatchUpdate>();
        private MatchEngine _engine;
        private Action<MatchCommand> _ask;
        private bool _held;
        private ComputerPlayer[] _bots;
        public bool IsSolo => _bots != null;

        public event Action Started;
        public event Action Left;
        public event Action<IReadOnlyList<MatchEvent>> Applied;
        public event Action<Refusal> Refused;

        public bool IsRunning => State != null;
        public bool IsOnline => _ask != null;
        public MatchState State { get; private set; }

        /// <summary>The seat played here, <see cref="SharedScreen"/> or <see cref="Table"/>.</summary>
        public int LocalSeat { get; private set; } = SharedScreen;

        /// <summary>The whole table looks at this screen.</summary>
        public bool IsForEveryone => LocalSeat < 0;

        /// <summary>A command is on its way. Another one now would only repeat an impatient click.</summary>
        public bool AwaitsAnswer { get; private set; }

        /// <summary>
        /// While true, later results wait, so the state never runs ahead of what is on screen. The presenter holds the session
        /// while dice are in the air.
        /// </summary>
        public bool Held
        {
            get => _held;
            set
            {
                if (_held == value) return;
                _held = value;
                ApplyWaiting();
            }
        }

        private void OnEnable() => board.BoardChanged += Leave;
        private void OnDisable() => board.BoardChanged -= Leave;

        /// <summary>Starts on the current board. Pass a random source only for tests and tools.</summary>
        public void Begin(IReadOnlyList<string> names, IRandomSource random = null) => Begin(names, random, SharedScreen);

        /// <summary>The same match, but the commands come from the phones.</summary>
        public void BeginOnTable(IReadOnlyList<string> names, IRandomSource random = null) => Begin(names, random, Table);

        public void ResumeOnTable(MatchState state)
        {
            var engine = new MatchEngine(state, new SecureRandomSource());
            Clear();
            LocalSeat = Table;
            _engine = engine;
            State = state;
            Started?.Invoke();
        }

        public void BeginSolo(IReadOnlyList<string> names, BotDifficulty difficulty, IRandomSource random = null)
            => Begin(names, random, 0, difficulty);

        private void Begin(IReadOnlyList<string> names, IRandomSource random, int seat, BotDifficulty? difficulty = null)
        {
            Clear();
            LocalSeat = seat;
            MatchRules rules = board.Catalog.MatchRules.Build(board.Catalog, names.Count);
            _engine = new MatchEngine(board.Board, rules, names, random ?? new SecureRandomSource());
            if (difficulty.HasValue)
            {
                _bots = new ComputerPlayer[names.Count];
                for (int i = 1; i < names.Count; i++)
                    _bots[i] = new ComputerPlayer(board.Board.Seed + (ulong)i, difficulty.Value);
            }
            State = IsSolo ? MatchView.For(_engine.State, LocalSeat) : _engine.State;
            Started?.Invoke();
        }

        /// <summary>Shows a match that a host decides, from its current position. Load its board first.</summary>
        public void Follow(MatchState state, int seat, Action<MatchCommand> ask)
        {
            Clear();
            _ask = ask;
            LocalSeat = seat;
            State = state;
            Started?.Invoke();
        }

        /// <summary>A result from the host.</summary>
        public void Receive(MatchUpdate update)
        {
            if (!IsOnline) return;
            if (update.IsAnswer) AwaitsAnswer = false;
            _updates.Enqueue(update);
            ApplyWaiting();
        }

        /// <summary>The host said no.</summary>
        public void Receive(Refusal refusal)
        {
            if (!IsOnline) return;
            AwaitsAnswer = false;
            Refused?.Invoke(refusal);
        }

        public void Submit(MatchCommand command)
        {
            if (!IsRunning) throw new InvalidOperationException("No match is running.");
            if (IsOnline)
            {
                if (AwaitsAnswer) return;
                AwaitsAnswer = true;
                _ask(command);
                return;
            }
            if (IsSolo && command.Player != LocalSeat) return;
            Execute(command);
        }

        public void StepComputer()
        {
            if (!IsSolo || Held || State.Phase == MatchPhase.Finished) return;
            int actor = _engine.State.SeatToAct;
            if (actor == LocalSeat) return;
            MatchCommand move = _bots[actor].Next(MatchView.For(_engine.State, actor));
            if (move == null || move.Player != actor) throw new InvalidOperationException("Invalid computer turn.");
            Execute(move);
        }

        private void Execute(MatchCommand command)
        {
            CommandResult result = _engine.Execute(command);
            if (IsSolo && result.Accepted)
            {
                State = MatchView.For(_engine.State, LocalSeat);
                Applied?.Invoke(MatchView.Filter(result.Events, LocalSeat));
                return;
            }
            if (result.Accepted) Applied?.Invoke(result.Events);
            else Refused?.Invoke(result.Refusal);
        }

        /// <summary>Takes the match off the table. The board stays. An online match goes on for the others.</summary>
        public void Leave()
        {
            if (!IsRunning) return;
            Clear();
            Left?.Invoke();
        }

        private void ApplyWaiting()
        {
            while (!_held && _updates.Count > 0)
            {
                MatchUpdate update = _updates.Dequeue();
                State = update.State;
                Applied?.Invoke(update.Events);
            }
        }

        private void Clear()
        {
            _engine = null;
            _bots = null;
            _ask = null;
            _updates.Clear();
            State = null;
            LocalSeat = SharedScreen;
            AwaitsAnswer = false;
        }
    }
}
