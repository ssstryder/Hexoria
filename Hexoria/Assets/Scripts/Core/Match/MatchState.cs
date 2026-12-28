using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    public enum MatchPhase : byte
    {
        SetupSettlement,
        SetupRoad,
        Roll,
        Discard,
        MoveRaider,
        Main,
        Finished
    }

    public enum BuildingKind : byte
    {
        Settlement,
        City
    }

    public readonly struct Building
    {
        public readonly int Player;
        public readonly BuildingKind Kind;

        public Building(int player, BuildingKind kind)
        {
            Player = player;
            Kind = kind;
        }
    }

    /// <summary>One seat. Setters are internal, so only the engine can change a match.</summary>
    public sealed class PlayerState
    {
        internal readonly List<int> CardList = new List<int>();
        internal readonly List<int> FreshCards = new List<int>();

        internal PlayerState(int index, string name)
        {
            Index = index;
            Name = name;
        }

        public int Index { get; }
        public string Name { get; }

        /// <summary>
        /// In a filtered copy, another player's resources are all stored one position after the last real resource. The total
        /// stays right and every single resource reads as zero.
        /// </summary>
        public Bundle Hand { get; internal set; }

        /// <summary>
        /// Cards held, as positions in <see cref="MatchRules.Cards"/>. Secret: a filtered copy holds
        /// <see cref="MatchView.UnknownCard"/> in place of another player's cards.
        /// </summary>
        public IReadOnlyList<int> Cards => CardList;

        /// <summary>Cards bought this turn. They are also in <see cref="Cards"/>, but cannot be played yet.</summary>
        public IReadOnlyList<int> BoughtThisTurn => FreshCards;

        public int RoadsLeft { get; internal set; }
        public int SettlementsLeft { get; internal set; }
        public int CitiesLeft { get; internal set; }
        public int LongestRoad { get; internal set; }
        public int PatrolsPlayed { get; internal set; }
        public int MustDiscard { get; internal set; }

        public int CountCard(int card) => CardList.FindAll(c => c == card).Count;

        /// <summary>Copies of a card that were not bought this turn.</summary>
        public int CountPlayable(int card) => CountCard(card) - FreshCards.FindAll(c => c == card).Count;
    }

    /// <summary>A proposal. "Give" leaves the proposer, "Want" leaves whoever accepts.</summary>
    public sealed class TradeOffer
    {
        internal readonly List<int> WaitingList;

        internal TradeOffer(int id, int from, Bundle give, Bundle want, IEnumerable<int> waiting)
        {
            Id = id;
            From = from;
            Give = give;
            Want = want;
            WaitingList = new List<int>(waiting);
        }

        public int Id { get; }
        public int From { get; }
        public Bundle Give { get; }
        public Bundle Want { get; }

        /// <summary>Players who have not answered yet.</summary>
        public IReadOnlyList<int> Waiting => WaitingList;
    }

    /// <summary>
    /// The whole match. Plain data: <see cref="MatchEngine"/> is the only thing that changes it. Contains secrets (hands, cards,
    /// deck order), so a networked client must receive a filtered copy.
    /// </summary>
    public sealed class MatchState
    {
        internal readonly Dictionary<VertexCoord, Building> BuildingMap = new Dictionary<VertexCoord, Building>();
        internal readonly Dictionary<EdgeCoord, int> RoadMap = new Dictionary<EdgeCoord, int>();
        internal readonly List<int> Deck = new List<int>();
        internal readonly List<TradeOffer> OfferList = new List<TradeOffer>();
        internal readonly PlayerState[] PlayerArray;

        internal MatchState(BoardState board, MatchRules rules, IReadOnlyList<string> names)
        {
            Board = board;
            Rules = rules;
            PlayerArray = new PlayerState[names.Count];
            for (int i = 0; i < names.Count; i++)
                PlayerArray[i] = new PlayerState(i, names[i])
                {
                    RoadsLeft = rules.RoadsPerPlayer,
                    SettlementsLeft = rules.SettlementsPerPlayer,
                    CitiesLeft = rules.CitiesPerPlayer
                };
            Bank = Bundle.Uniform(rules.Resources.Count, rules.BankPerResource);
        }

        public BoardState Board { get; }
        public MatchRules Rules { get; }

        /// <summary>The seat this copy was filtered for, or -1 for the complete match that only the authority may hold.</summary>
        public int Viewer { get; internal set; } = -1;
        public IReadOnlyList<PlayerState> Players => PlayerArray;
        public IReadOnlyDictionary<VertexCoord, Building> Buildings => BuildingMap;
        public IReadOnlyDictionary<EdgeCoord, int> Roads => RoadMap;
        public IReadOnlyList<TradeOffer> Offers => OfferList;
        public Bundle Bank { get; internal set; }
        public int DeckCount => Deck.Count;

        /// <summary>Rises by one with every accepted command. Lets a reconnecting client tell whether it is up to date.</summary>
        public int Version { get; internal set; }

        public MatchPhase Phase { get; internal set; }
        public int FirstPlayer { get; internal set; }
        public int CurrentPlayer { get; internal set; }
        public int SetupStep { get; internal set; }

        /// <summary>0 during setup, then counts single turns.</summary>
        public int Turn { get; internal set; }
        public int Round => Turn == 0 ? 0 : (Turn - 1) / PlayerArray.Length + 1;

        public int DieA { get; internal set; }
        public int DieB { get; internal set; }
        public HexCoord Raider { get; internal set; }
        public VertexCoord LastSetupSettlement { get; internal set; }

        /// <summary>Where play continues once the raider has moved: Roll if a card was played first, otherwise Main.</summary>
        internal MatchPhase PhaseAfterRaider { get; set; }

        public bool CardPlayedThisTurn { get; internal set; }
        public int FreeRoads { get; internal set; }
        public int NextOfferId { get; internal set; } = 1;

        /// <summary>Title holders, or -1.</summary>
        public int LongestRoadHolder { get; internal set; } = -1;
        public int WatchHolder { get; internal set; } = -1;
        public int Winner { get; internal set; } = -1;

        public bool IsSetup => Phase == MatchPhase.SetupSettlement || Phase == MatchPhase.SetupRoad;

        /// <summary>
        /// The player everyone is waiting for: someone who must discard, then someone with an unanswered offer, otherwise the
        /// current player. Local play uses it to decide who should be holding the screen.
        /// </summary>
        public int SeatToAct
        {
            get
            {
                if (Phase == MatchPhase.Discard)
                    foreach (PlayerState p in PlayerArray) if (p.MustDiscard > 0) return p.Index;
                if (Phase == MatchPhase.Main && OfferList.Count > 0) return OfferList[0].WaitingList[0];
                return CurrentPlayer;
            }
        }

        /// <summary>
        /// True when the match needs something from this player. Several can be asked at once: everyone who must discard, or
        /// everyone with an unanswered offer. The current player stays free to withdraw an offer meanwhile.
        /// </summary>
        public bool WaitsFor(int player)
        {
            if (Phase == MatchPhase.Finished) return false;
            if (Phase == MatchPhase.Discard) return PlayerArray[player].MustDiscard > 0;
            return player == CurrentPlayer || OfferFor(player) != null;
        }

        /// <summary>The first offer this player has not answered, or null.</summary>
        public TradeOffer OfferFor(int player) => OfferList.Find(o => o.WaitingList.Contains(player));

        /// <summary>Points everyone can see.</summary>
        public int PublicPoints(int player)
        {
            int points = 0;
            foreach (Building b in BuildingMap.Values)
                if (b.Player == player) points += b.Kind == BuildingKind.City ? Rules.CityPoints : Rules.SettlementPoints;
            if (LongestRoadHolder == player) points += Rules.LongestRoadPoints;
            if (WatchHolder == player) points += Rules.WatchPoints;
            return points;
        }

        /// <summary>Points including secret victory cards.</summary>
        public int TotalPoints(int player)
        {
            int points = PublicPoints(player);
            foreach (int card in PlayerArray[player].CardList)
                if (card != MatchView.UnknownCard && Rules.Cards[card].Effect == CardEffect.VictoryPoints) points += Rules.Cards[card].Amount;
            return points;
        }

        /// <summary>The bank's price for one resource, after harbours.</summary>
        public int BankRatioFor(int player, int resource)
        {
            int ratio = Rules.BankRatio;
            foreach (KeyValuePair<VertexCoord, Building> b in BuildingMap)
            {
                if (b.Value.Player != player || !Board.TryGetHarbor(b.Key, out Harbor harbor)) continue;
                if (harbor.IsGeneric || harbor.Resource == Rules.Resources[resource]) ratio = Math.Min(ratio, harbor.Ratio);
            }
            return ratio;
        }
    }
}
