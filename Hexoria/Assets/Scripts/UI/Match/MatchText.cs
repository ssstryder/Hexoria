using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;

namespace Hexoria.UI.Match
{
    /// <summary>Match prompts, public event summaries and refusal messages.</summary>
    internal sealed class MatchText
    {
        private readonly ContentCatalog _catalog;
        public MatchText(ContentCatalog catalog) => _catalog = catalog;

        private string Resource(int r) => Lang.Name(_catalog.Resources[r].DisplayName);
        private string Card(int c) => Lang.Name(_catalog.MatchRules.Cards[c].DisplayName);

        /// <summary>What the player at an online screen is asked to do, or who they are waiting for.</summary>
        public string PromptFor(MatchState s, int viewer)
        {
            if (s.Phase == MatchPhase.Finished || s.WaitsFor(viewer)) return Prompt(s, viewer);
            string[] names = s.Players.Where(p => s.WaitsFor(p.Index)).Select(p => p.Name).ToArray();
            return Lang.T("Waiting for ", "À espera de ") + Names(names);
        }

        /// <summary>For a screen everyone looks at while they play from phones. Several players may be asked at once.</summary>
        public string PromptForTable(MatchState s)
        {
            string[] names = s.Players.Where(p => s.WaitsFor(p.Index) && (s.Phase == MatchPhase.Discard || s.OfferFor(p.Index) != null)).Select(p => p.Name).ToArray();
            if (names.Length < 2) return Prompt(s);
            string all = Names(names);
            return s.Phase == MatchPhase.Discard
                ? (Lang.Pt ? $"{all}, entreguem metade das cartas ao ladrão" : $"{all}, the raiders want half of your hands")
                : (Lang.Pt ? $"{all}, respondam à proposta" : $"{all}, answer the offer");
        }

        private static string Names(string[] names) => names.Length > 1
            ? string.Join(", ", names.Take(names.Length - 1)) + Lang.T(" and ", " e ") + names[names.Length - 1]
            : names[0];

        public string Prompt(MatchState s) => Prompt(s, s.SeatToAct);

        private static string FreeRoads(MatchState s) => s.FreeRoads == 1
            ? Lang.T("place a free road", "constrói uma estrada gratuita")
            : (Lang.Pt ? $"constrói {s.FreeRoads} estradas gratuitas" : $"place {s.FreeRoads} free roads");

        private static string Prompt(MatchState s, int seat)
        {
            string name = s.Players[seat].Name;
            switch (s.Phase)
            {
                case MatchPhase.SetupSettlement: return Lang.Pt ? $"{name}, funda uma povoação" : $"{name}, place a settlement";
                case MatchPhase.SetupRoad: return Lang.Pt ? $"{name}, constrói uma estrada junto à povoação" : $"{name}, place a road next to it";
                case MatchPhase.Roll:
                    if (s.FreeRoads > 0) return $"{name}, {FreeRoads(s)}" + Lang.T(", then roll", " e lança os dados");
                    return Lang.Pt ? $"{name}, lança os dados" : $"{name}, roll the dice";
                case MatchPhase.Discard: return Lang.Pt ? $"{name}, entrega metade das cartas ao ladrão" : $"{name}, the raiders want half of your hand";
                case MatchPhase.MoveRaider: return Lang.Pt ? $"{name}, escolhe para onde mover o ladrão" : $"{name}, choose where the raiders go";
                case MatchPhase.Finished: return Lang.Pt ? $"{s.Players[s.Winner].Name} venceu" : $"{s.Players[s.Winner].Name} wins";
                default:
                    TradeOffer asked = s.OfferFor(seat);
                    if (asked != null)
                        return Lang.Pt ? $"{name}, responde à proposta de {s.Players[asked.From].Name}" : $"{name}, answer the offer from {s.Players[asked.From].Name}";
                    if (s.Offers.Count > 0) return Lang.Pt ? $"{name}, os outros jogadores estão a avaliar a proposta" : $"{name}, the others are thinking about the offer";
                    if (s.FreeRoads > 0) return $"{name}, {FreeRoads(s)}";
                    return Lang.Pt ? $"{name}, constrói, faz trocas ou termina o teu turno" : $"{name}, build, trade or end your turn";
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
                case ResourcesProduced x: return Name(x.Player) + Lang.T(" received ", " recebeu ") + x.Gained.Describe(_catalog);
                case DiceRolled x: return Lang.Pt ? $"{Name(x.Player)} obteve {x.Sum} nos dados" : $"{Name(x.Player)} rolled {x.Sum}";
                case BankRanShort x: return Lang.T("The bank is short of ", "O banco não tem ") + Resource(x.Resource).ToLowerInvariant();
                case CityBuilt x: return Lang.Pt ? $"{Name(x.Player)} ergueu uma cidade" : $"{Name(x.Player)} raised a city";
                case SettlementBuilt x: return Lang.Pt ? $"{Name(x.Player)} fundou uma povoação" : $"{Name(x.Player)} founded a settlement";
                case CardBought x: return Lang.Pt ? $"{Name(x.Player)} comprou uma carta" : $"{Name(x.Player)} bought a card";
                case CardPlayed x:
                    string played = Lang.Pt ? $"{Name(x.Player)} jogou {Card(x.Card)}" : $"{Name(x.Player)} played {Card(x.Card)}";
                    return x.Gained.IsEmpty ? played : played + Lang.T(" and took ", " e recebeu ") + x.Gained.Describe(_catalog);
                case ResourcesDiscarded x:
                    return Lang.Pt
                        ? $"{Name(x.Player)} entregou {x.Lost.Total} recursos ao ladrão"
                        : $"{Name(x.Player)} lost {x.Lost.Total} resources to the raiders";
                case ResourceStolen x:
                    bool open = reader == x.Thief || reader == x.Victim;
                    string taken = open ? "1 " + Resource(x.Resource).ToLowerInvariant() : Lang.T("a resource", "um recurso");
                    return Lang.Pt ? $"{Name(x.Thief)} roubou {taken} a {Name(x.Victim)}" : $"{Name(x.Thief)} stole {taken} from {Name(x.Victim)}";
                case BankTraded x:
                    return Lang.Pt
                        ? $"{Name(x.Player)} trocou {x.Gave.Describe(_catalog)} por {x.Took.Describe(_catalog)} no banco"
                        : $"{Name(x.Player)} gave the bank {x.Gave.Describe(_catalog)} for {x.Took.Describe(_catalog)}";
                case TradeOffered x:
                    return Lang.Pt
                        ? $"{Name(x.From)} oferece {x.Give.Describe(_catalog)} por {x.Want.Describe(_catalog)}"
                        : $"{Name(x.From)} offers {x.Give.Describe(_catalog)} for {x.Want.Describe(_catalog)}";
                case TradeDeclined x: return Lang.Pt ? $"{Name(x.Player)} recusou a proposta" : $"{Name(x.Player)} declined";
                case TradeCompleted x:
                    return Lang.Pt
                        ? $"{Name(x.From)} deu {x.Gave.Describe(_catalog)} a {Name(x.With)} em troca de {x.Took.Describe(_catalog)}"
                        : $"{Name(x.From)} gave {Name(x.With)} {x.Gave.Describe(_catalog)} for {x.Took.Describe(_catalog)}";
                case TitleChanged x:
                    string title = Title(x.Title);
                    return x.Player < 0
                        ? (Lang.Pt ? $"O título «{title}» ficou vago" : $"Nobody holds the {title} now")
                        : (Lang.Pt ? $"{Name(x.Player)} conquistou o título «{title}»" : $"{Name(x.Player)} holds the {title}");
                default: return null;
            }
        }

        /// <summary>What each player received, one line per player. Production is public, so this hides nothing.</summary>
        public static IEnumerable<ResourcesProduced> Gains(IEnumerable<MatchEvent> events)
        {
            foreach (IGrouping<int, ResourcesProduced> group in events.OfType<ResourcesProduced>().GroupBy(p => p.Player).OrderBy(g => g.Key))
            {
                Bundle sum = group.Aggregate(Bundle.Empty, (total, p) => total + p.Gained);
                yield return new ResourcesProduced { Player = group.Key, Gained = sum };
            }
        }

        public static string Title(MatchTitle title) => title == MatchTitle.LongestRoad ? Lang.T("Great Road", "Grande Estrada") : Lang.T("Night Watch", "Guarda Noturna");

        public static string Refused(Refusal refusal)
        {
            switch (refusal)
            {
                case Refusal.MatchOver: return Lang.T("The match is over.", "A partida terminou.");
                case Refusal.NotYourTurn: return Lang.T("It is not your turn.", "Não é a tua vez.");
                case Refusal.WrongPhase: return Lang.T("That is not possible right now.", "Neste momento não podes fazer isso.");
                case Refusal.NotEnoughResources: return Lang.T("There are not enough resources for that.", "Não há recursos suficientes.");
                case Refusal.NoPiecesLeft: return Lang.T("You have no pieces of that kind left.", "Já não tens peças desse tipo.");
                case Refusal.Occupied: return Lang.T("Something is already built there.", "Esse lugar já está ocupado.");
                case Refusal.TooCloseToBuilding: return Lang.T("Settlements need two roads between them.", "Deixa pelo menos duas estradas entre povoações.");
                case Refusal.NotConnected: return Lang.T("It has to connect to your roads.", "Tem de estar ligada à tua rede de estradas.");
                case Refusal.NotYourSettlement: return Lang.T("A city replaces one of your settlements.", "Uma cidade substitui uma das tuas povoações.");
                case Refusal.MustTouchNewSettlement: return Lang.T("This road starts at your new settlement.", "Esta estrada tem de partir da tua nova povoação.");
                case Refusal.DeckEmpty: return Lang.T("There are no cards left.", "Já não há cartas no baralho.");
                case Refusal.CardBoughtThisTurn: return Lang.T("A new card has to wait until your next turn.", "Só podes jogar uma carta nova no teu próximo turno.");
                case Refusal.CardAlreadyPlayed: return Lang.T("You can play one card each turn.", "Só podes jogar uma carta por turno.");
                case Refusal.CardNotPlayable: return Lang.T("This card has no use right now.", "Não podes usar esta carta agora.");
                case Refusal.BankCannotPay: return Lang.T("The bank does not have that.", "O banco não tem esses recursos.");
                case Refusal.SameTile: return Lang.T("The raiders have to move to another region.", "Tens de mover o ladrão para outra região.");
                case Refusal.InvalidVictim: return Lang.T("Choose who the raiders rob.", "Escolhe quem o ladrão vai roubar.");
                case Refusal.TooManyOffers: return Lang.T("You have too many open offers.", "Já tens demasiadas propostas em aberto.");
                case Refusal.OfferNotFound: return Lang.T("That offer is no longer open.", "Essa proposta já não está em aberto.");
                case Refusal.InvalidRatio: return Lang.T("Those amounts do not match the bank's rates.", "Essas quantidades não respeitam as taxas de troca do banco.");
                default: return Lang.T("That is not possible.", "Não podes fazer isso.");
            }
        }
    }
}
