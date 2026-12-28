using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>Something that happened. Views animate and log these; they never carry instructions.</summary>
    public abstract class MatchEvent { }

    public sealed class TurnStarted : MatchEvent
    {
        public int Player, Turn;
    }

    public sealed class DiceRolled : MatchEvent
    {
        public int Player, DieA, DieB;
        public int Sum => DieA + DieB;
    }

    /// <summary>One player's gain from one tile, or starting resources.</summary>
    public sealed class ResourcesProduced : MatchEvent
    {
        public int Player;
        public HexCoord Hex;
        public Bundle Gained;
    }

    /// <summary>The bank could not pay everyone, so this resource was not handed out in full.</summary>
    public sealed class BankRanShort : MatchEvent
    {
        public int Resource;
    }

    public sealed class RoadBuilt : MatchEvent
    {
        public int Player;
        public EdgeCoord Edge;
    }

    public sealed class SettlementBuilt : MatchEvent
    {
        public int Player;
        public VertexCoord Vertex;
    }

    public sealed class CityBuilt : MatchEvent
    {
        public int Player;
        public VertexCoord Vertex;
    }

    /// <summary>Card is secret: only the buyer may see it.</summary>
    public sealed class CardBought : MatchEvent
    {
        public int Player, Card;
    }

    public sealed class CardPlayed : MatchEvent
    {
        public int Player, Card;
        public Bundle Gained;
    }

    public sealed class ResourcesDiscarded : MatchEvent
    {
        public int Player;
        public Bundle Lost;
    }

    public sealed class RaiderMoved : MatchEvent
    {
        public int Player;
        public HexCoord From, To;
    }

    /// <summary>Resource is secret: only the thief and the victim may see it.</summary>
    public sealed class ResourceStolen : MatchEvent
    {
        public int Thief, Victim, Resource;
    }

    public sealed class BankTraded : MatchEvent
    {
        public int Player;
        public Bundle Gave, Took;
    }

    public sealed class TradeOffered : MatchEvent
    {
        public int Offer, From;
        public Bundle Give, Want;
        public IReadOnlyList<int> To;
    }

    public sealed class TradeDeclined : MatchEvent
    {
        public int Offer, Player;
    }

    /// <summary>An offer ended without a deal: everyone declined, it was cancelled, or it can no longer be paid.</summary>
    public sealed class TradeClosed : MatchEvent
    {
        public int Offer, From;
    }

    public sealed class TradeCompleted : MatchEvent
    {
        public int Offer, From, With;
        public Bundle Gave, Took;
    }

    public enum MatchTitle : byte
    {
        LongestRoad,
        Watch
    }

    /// <summary>A title changed hands. Player is -1 when nobody holds it any more.</summary>
    public sealed class TitleChanged : MatchEvent
    {
        public MatchTitle Title;
        public int Player;
    }

    public sealed class MatchWon : MatchEvent
    {
        public int Player, Points;
    }
}
