using System;
using System.Collections.Generic;

namespace Hexoria.Core.Match
{
    /// <summary>Why the engine refused a command.</summary>
    public enum Refusal : byte
    {
        None,
        MatchOver,
        UnknownPlayer,
        NotYourTurn,
        WrongPhase,
        NotEnoughResources,
        NoPiecesLeft,
        NotOnBoard,
        Occupied,
        TooCloseToBuilding,
        NotConnected,
        NotYourSettlement,
        MustTouchNewSettlement,
        DeckEmpty,
        CardNotHeld,
        CardBoughtThisTurn,
        CardAlreadyPlayed,
        CardNotPlayable,
        InvalidAmount,
        BankCannotPay,
        SameTile,
        InvalidVictim,
        TradingDisabled,
        InvalidPartner,
        TooManyOffers,
        OfferNotFound,
        InvalidRatio
    }

    public readonly struct CommandResult
    {
        private CommandResult(Refusal refusal, IReadOnlyList<MatchEvent> events)
        {
            Refusal = refusal;
            Events = events;
        }

        public Refusal Refusal { get; }
        public IReadOnlyList<MatchEvent> Events { get; }
        public bool Accepted => Refusal == Refusal.None;

        internal static CommandResult Refused(Refusal refusal) => new CommandResult(refusal, Array.Empty<MatchEvent>());
        internal static CommandResult Done(IReadOnlyList<MatchEvent> events) => new CommandResult(Refusal.None, events);
    }
}
