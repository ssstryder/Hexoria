using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;

namespace Hexoria.UI.Match
{
    /// <summary>All sentences about a match in one place, ready to be moved to localisation tables.</summary>
    internal sealed class MatchText
    {
        private readonly ContentCatalog _catalog;
        public MatchText(ContentCatalog catalog) => _catalog = catalog;

        private string Resource(int r) => _catalog.Resources[r].DisplayName.ToLowerInvariant();
        private string Card(int c) => _catalog.MatchRules.Cards[c].DisplayName;

        /// <summary>What the player at an online screen is asked to do, or who they are waiting for.</summary>
        public string PromptFor(MatchState s, int viewer)
        {
            if (s.Phase == MatchPhase.Finished || s.WaitsFor(viewer)) return Prompt(s, viewer);
            string[] names = s.Players.Where(p => s.WaitsFor(p.Index)).Select(p => p.Name).ToArray();
            return "Waiting for " + (names.Length > 1 ? string.Join(", ", names.Take(names.Length - 1)) + " and " + names[names.Length - 1] : names[0]);
        }

        /// <summary>For a screen everyone looks at while they play from phones. Several players may be asked at once.</summary>
        public string PromptForTable(MatchState s)
        {
            string[] names = s.Players.Where(p => s.WaitsFor(p.Index) && (s.Phase == MatchPhase.Discard || s.OfferFor(p.Index) != null)).Select(p => p.Name).ToArray();
            if (names.Length < 2) return Prompt(s);
            string all = string.Join(", ", names.Take(names.Length - 1)) + " and " + names[names.Length - 1];
            return s.Phase == MatchPhase.Discard ? $"{all}, the raiders want half of your hands" : $"{all}, answer the offer";
        }

        public string Prompt(MatchState s) => Prompt(s, s.SeatToAct);

        private static string FreeRoads(MatchState s) => s.FreeRoads == 1 ? "place a free road" : $"place {s.FreeRoads} free roads";

        private static string Prompt(MatchState s, int seat)
        {
            string name = s.Players[seat].Name;
            switch (s.Phase)
            {
                case MatchPhase.SetupSettlement: return $"{name}, place a settlement";
                case MatchPhase.SetupRoad: return $"{name}, place a road next to it";
                case MatchPhase.Roll: return s.FreeRoads > 0 ? $"{name}, {FreeRoads(s)}, then roll" : $"{name}, roll the dice";
                case MatchPhase.Discard: return $"{name}, the raiders want half of your hand";
                case MatchPhase.MoveRaider: return $"{name}, choose where the raiders go";
                case MatchPhase.Finished: return $"{s.Players[s.Winner].Name} wins";
                default:
                    TradeOffer asked = s.OfferFor(seat);
                    if (asked != null) return $"{name}, answer the offer from {s.Players[asked.From].Name}";
                    if (s.Offers.Count > 0) return $"{name}, the others are thinking about the offer";
                    if (s.FreeRoads > 0) return $"{name}, {FreeRoads(s)}";
                    return $"{name}, build, trade or end your turn";
            }
        }

        /// <summary>
        /// One line for the log, or null when the event needs none. Secrets are never written: everyone at the table can read it.
        /// </summary>
        /// <param name="reader">The only player who reads this log, or <see cref="SeatGuard.Nobody"/> on a shared screen.</param>
        public string Line(MatchEvent e, MatchState s, int reader)
        {
            string Name(int player) => s.Players[player].Name;
            switch (e)
            {
                case DiceRolled x: return $"{Name(x.Player)} rolled {x.Sum}";
                case BankRanShort x: return $"The bank is short of {Resource(x.Resource)}";
                case CityBuilt x: return $"{Name(x.Player)} raised a city";
                case SettlementBuilt x: return $"{Name(x.Player)} founded a settlement";
                case CardBought x: return $"{Name(x.Player)} bought a card";
                case CardPlayed x:
                    return $"{Name(x.Player)} played {Card(x.Card)}" + (x.Gained.IsEmpty ? "" : $" and took {x.Gained.Describe(_catalog)}");
                case ResourcesDiscarded x: return $"{Name(x.Player)} lost {x.Lost.Total} resources to the raiders";
                case ResourceStolen x:
                    bool open = reader == x.Thief || reader == x.Victim;
                    return $"{Name(x.Thief)} stole {(open ? "1 " + Resource(x.Resource) : "a resource")} from {Name(x.Victim)}";
                case BankTraded x: return $"{Name(x.Player)} gave the bank {x.Gave.Describe(_catalog)} for {x.Took.Describe(_catalog)}";
                case TradeOffered x: return $"{Name(x.From)} offers {x.Give.Describe(_catalog)} for {x.Want.Describe(_catalog)}";
                case TradeDeclined x: return $"{Name(x.Player)} declined";
                case TradeCompleted x:
                    return $"{Name(x.From)} gave {Name(x.With)} {x.Gave.Describe(_catalog)} for {x.Took.Describe(_catalog)}";
                case TitleChanged x:
                    string title = Title(x.Title);
                    return x.Player < 0 ? $"Nobody holds the {title} now" : $"{Name(x.Player)} holds the {title}";
                default: return null;
            }
        }

        /// <summary>What each player received, one line per player. Production is public, so this hides nothing.</summary>
        public IEnumerable<string> Gains(IEnumerable<MatchEvent> events, MatchState s)
        {
            foreach (IGrouping<int, ResourcesProduced> group in events.OfType<ResourcesProduced>().GroupBy(p => p.Player).OrderBy(g => g.Key))
            {
                Bundle sum = group.Aggregate(Bundle.Empty, (total, p) => total + p.Gained);
                yield return $"{s.Players[group.Key].Name} received {sum.Describe(_catalog)}";
            }
        }

        public static string Title(MatchTitle title) => title == MatchTitle.LongestRoad ? "Great Road" : "Night Watch";

        public static string Refused(Refusal refusal)
        {
            switch (refusal)
            {
                case Refusal.MatchOver: return "The match is over.";
                case Refusal.NotYourTurn: return "It is not your turn.";
                case Refusal.WrongPhase: return "That is not possible right now.";
                case Refusal.NotEnoughResources: return "There are not enough resources for that.";
                case Refusal.NoPiecesLeft: return "You have no pieces of that kind left.";
                case Refusal.Occupied: return "Something is already built there.";
                case Refusal.TooCloseToBuilding: return "Settlements need two roads between them.";
                case Refusal.NotConnected: return "It has to connect to your roads.";
                case Refusal.NotYourSettlement: return "A city replaces one of your settlements.";
                case Refusal.MustTouchNewSettlement: return "This road starts at your new settlement.";
                case Refusal.DeckEmpty: return "There are no cards left.";
                case Refusal.CardBoughtThisTurn: return "A new card has to wait until your next turn.";
                case Refusal.CardAlreadyPlayed: return "You can play one card each turn.";
                case Refusal.CardNotPlayable: return "This card has no use right now.";
                case Refusal.BankCannotPay: return "The bank does not have that.";
                case Refusal.SameTile: return "The raiders have to move to another region.";
                case Refusal.InvalidVictim: return "Choose who the raiders rob.";
                case Refusal.TooManyOffers: return "You have too many open offers.";
                case Refusal.OfferNotFound: return "That offer is no longer open.";
                case Refusal.InvalidRatio: return "Those amounts do not match the bank's rates.";
                default: return "That is not possible.";
            }
        }
    }
}
