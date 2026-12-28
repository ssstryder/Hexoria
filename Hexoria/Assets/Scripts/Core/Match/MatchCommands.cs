using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>Something a player asks to do. The engine decides whether it happens. Online, the server sets Player itself.</summary>
    public abstract class MatchCommand
    {
        protected MatchCommand(int player) => Player = player;
        public int Player { get; }
    }

    public sealed class RollDice : MatchCommand
    {
        public RollDice(int player) : base(player) { }
    }

    public sealed class EndTurn : MatchCommand
    {
        public EndTurn(int player) : base(player) { }
    }

    /// <summary>Also places the free road during setup.</summary>
    public sealed class BuildRoad : MatchCommand
    {
        public BuildRoad(int player, EdgeCoord edge) : base(player) => Edge = edge;
        public EdgeCoord Edge { get; }
    }

    /// <summary>Also places the free settlement during setup.</summary>
    public sealed class BuildSettlement : MatchCommand
    {
        public BuildSettlement(int player, VertexCoord vertex) : base(player) => Vertex = vertex;
        public VertexCoord Vertex { get; }
    }

    public sealed class BuildCity : MatchCommand
    {
        public BuildCity(int player, VertexCoord vertex) : base(player) => Vertex = vertex;
        public VertexCoord Vertex { get; }
    }

    public sealed class BuyCard : MatchCommand
    {
        public BuyCard(int player) : base(player) { }
    }

    public sealed class PlayCard : MatchCommand
    {
        public PlayCard(int player, int card, Bundle take = default, int resource = -1) : base(player)
        {
            Card = card;
            Take = take;
            Resource = resource;
        }

        /// <summary>Position in <see cref="MatchRules.Cards"/>.</summary>
        public int Card { get; }

        /// <summary>Resources chosen, for cards that take from the bank.</summary>
        public Bundle Take { get; }

        /// <summary>Resource named, for cards that levy opponents.</summary>
        public int Resource { get; }
    }

    public sealed class DiscardResources : MatchCommand
    {
        public DiscardResources(int player, Bundle resources) : base(player) => Resources = resources;
        public Bundle Resources { get; }
    }

    public sealed class MoveRaider : MatchCommand
    {
        public const int NoVictim = -1;

        public MoveRaider(int player, HexCoord hex, int victim = NoVictim) : base(player)
        {
            Hex = hex;
            Victim = victim;
        }

        public HexCoord Hex { get; }
        public int Victim { get; }
    }

    public sealed class TradeWithBank : MatchCommand
    {
        public TradeWithBank(int player, Bundle give, Bundle take) : base(player)
        {
            Give = give;
            Take = take;
        }

        public Bundle Give { get; }
        public Bundle Take { get; }
    }

    public sealed class OfferTrade : MatchCommand
    {
        /// <param name="counterTo">Id of an offer this one answers, or 0. That offer is declined at the same time.</param>
        public OfferTrade(int player, Bundle give, Bundle want, IReadOnlyList<int> to, int counterTo = 0) : base(player)
        {
            Give = give;
            Want = want;
            To = to ?? Array.Empty<int>();
            CounterTo = counterTo;
        }

        public Bundle Give { get; }
        public Bundle Want { get; }
        public IReadOnlyList<int> To { get; }
        public int CounterTo { get; }
    }

    public sealed class AnswerTrade : MatchCommand
    {
        public AnswerTrade(int player, int offer, bool accept) : base(player)
        {
            Offer = offer;
            Accept = accept;
        }

        public int Offer { get; }
        public bool Accept { get; }
    }

    public sealed class CancelTrade : MatchCommand
    {
        public CancelTrade(int player, int offer) : base(player) => Offer = offer;
        public int Offer { get; }
    }
}
