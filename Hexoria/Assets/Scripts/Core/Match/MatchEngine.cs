using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// The authority of a match. Commands go in; a refusal or a list of events comes out. Each handler finishes every check
    /// before its first change, so a refused command leaves the match untouched and trades are all-or-nothing.
    /// Not thread-safe: the owner feeds it one command at a time.
    /// </summary>
    public sealed partial class MatchEngine
    {
        public const int MinPlayers = 2;
        public const int MaxPlayers = 6;

        private readonly IRandomSource _random;
        private List<MatchEvent> _events = new List<MatchEvent>();

        public MatchEngine(BoardState board, MatchRules rules, IReadOnlyList<string> playerNames, IRandomSource random)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            string problem = rules.Validate();
            if (problem != null) throw new ArgumentException(problem, nameof(rules));
            foreach (BoardTile tile in board.Tiles)
                if (tile.IsProducing && !rules.Contains(tile.Resource))
                    throw new ArgumentException($"The board produces '{tile.Resource}', which these rules do not know.", nameof(board));
            if (playerNames.Count < MinPlayers || playerNames.Count > MaxPlayers)
                throw new ArgumentException($"A match needs {MinPlayers} to {MaxPlayers} players.", nameof(playerNames));
            _random = random ?? throw new ArgumentNullException(nameof(random));

            State = new MatchState(board, rules, playerNames);
            for (int card = 0; card < rules.Cards.Count; card++)
                for (int i = 0; i < rules.Cards[card].Count; i++) State.Deck.Add(card);
            for (int i = State.Deck.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (State.Deck[i], State.Deck[j]) = (State.Deck[j], State.Deck[i]);
            }

            State.Raider = RaiderStart(board);
            State.FirstPlayer = State.CurrentPlayer = _random.Next(playerNames.Count);
            State.Phase = MatchPhase.SetupSettlement;
        }

        /// <summary>Continues a match from a snapshot.</summary>
        public MatchEngine(MatchState state, IRandomSource random)
        {
            State = state ?? throw new ArgumentNullException(nameof(state));
            if (state.Viewer >= 0) throw new ArgumentException("A filtered copy cannot run a match.", nameof(state));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public MatchState State { get; }
        private MatchRules Rules => State.Rules;

        public CommandResult Execute(MatchCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (State.Phase == MatchPhase.Finished) return CommandResult.Refused(Refusal.MatchOver);
            if (command.Player < 0 || command.Player >= State.Players.Count) return CommandResult.Refused(Refusal.UnknownPlayer);

            _events = new List<MatchEvent>();
            Refusal refusal = Dispatch(command);
            if (refusal != Refusal.None) return CommandResult.Refused(refusal);

            CloseUnpayableOffers();
            CheckVictory();
            State.Version++;
            return CommandResult.Done(_events);
        }

        private Refusal Dispatch(MatchCommand command)
        {
            switch (command)
            {
                case RollDice c: return Handle(c);
                case EndTurn c: return Handle(c);
                case BuildRoad c: return Handle(c);
                case BuildSettlement c: return Handle(c);
                case BuildCity c: return Handle(c);
                case BuyCard c: return Handle(c);
                case PlayCard c: return Handle(c);
                case DiscardResources c: return Handle(c);
                case MoveRaider c: return Handle(c);
                case TradeWithBank c: return Handle(c);
                case OfferTrade c: return Handle(c);
                case AnswerTrade c: return Handle(c);
                case CancelTrade c: return Handle(c);
                default: throw new ArgumentException($"Unknown command {command.GetType().Name}.", nameof(command));
            }
        }

        private void Emit(MatchEvent e) => _events.Add(e);

        private Refusal CheckTurn(MatchCommand command, MatchPhase phase)
        {
            if (command.Player != State.CurrentPlayer) return Refusal.NotYourTurn;
            return State.Phase == phase ? Refusal.None : Refusal.WrongPhase;
        }

        private void PayBank(PlayerState player, Bundle amount)
        {
            player.Hand -= amount;
            State.Bank += amount;
        }

        private void TakeFromBank(PlayerState player, Bundle amount)
        {
            State.Bank -= amount;
            player.Hand += amount;
        }

        private static HexCoord RaiderStart(BoardState board)
        {
            foreach (BoardTile tile in board.Tiles) if (!tile.IsProducing) return tile.Coord;
            return board.Tiles[0].Coord;
        }

        /// <summary>Only the current player can win, so reaching the target on someone else's turn waits for your own.</summary>
        private void CheckVictory()
        {
            if (State.IsSetup) return;
            int points = State.TotalPoints(State.CurrentPlayer);
            if (points < Rules.VictoryTarget) return;
            State.Winner = State.CurrentPlayer;
            State.Phase = MatchPhase.Finished;
            State.OfferList.Clear();
            Emit(new MatchWon { Player = State.Winner, Points = points });
        }
    }
}
