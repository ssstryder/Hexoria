using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;

namespace Hexoria.Online.Phones
{
    /// <summary>What changed for one player, in a few words. The computer shows the public story; this is the private part.</summary>
    internal static class PhoneNews
    {
        /// <param name="events">The complete events. Only those that concern this seat are told.</param>
        public static List<string> For(int seat, IReadOnlyList<MatchEvent> events, MatchState s, ContentCatalog catalog)
        {
            var lines = new List<string>();
            string Name(int player) => s.Players[player].Name;
            string Text(Bundle b) => string.Join(", ", Enumerable.Range(0, catalog.Resources.Count).Where(r => b[r] > 0)
                .Select(r => $"{b[r]} {catalog.Resources[r].DisplayName.ToLowerInvariant()}"));

            Bundle gained = events.OfType<ResourcesProduced>().Where(e => e.Player == seat).Aggregate(Bundle.Empty, (sum, e) => sum + e.Gained);
            if (!gained.IsEmpty) lines.Add("You received " + Text(gained));
            foreach (MatchEvent e in events)
                switch (e)
                {
                    case ResourceStolen x when x.Thief == seat: lines.Add($"You stole {Text(Bundle.Of(x.Resource, 1))} from {Name(x.Victim)}"); break;
                    case ResourceStolen x when x.Victim == seat: lines.Add($"{Name(x.Thief)} stole {Text(Bundle.Of(x.Resource, 1))} from you"); break;
                    case CardBought x when x.Player == seat: lines.Add("You bought " + catalog.MatchRules.Cards[x.Card].DisplayName); break;
                    case CardPlayed x when x.Player == seat && !x.Gained.IsEmpty: lines.Add("You took " + Text(x.Gained)); break;
                    case CardPlayed x when x.Player != seat: lines.Add($"{Name(x.Player)} played {catalog.MatchRules.Cards[x.Card].DisplayName}"); break;
                    case BankTraded x when x.Player == seat: lines.Add($"The bank gave you {Text(x.Took)}"); break;
                    case TradeCompleted x when x.From == seat: lines.Add($"{Name(x.With)} gave you {Text(x.Took)}"); break;
                    case TradeCompleted x when x.With == seat: lines.Add($"{Name(x.From)} gave you {Text(x.Gave)}"); break;
                    case TradeDeclined x when s.Players.Count > x.Player && x.Player != seat && s.CurrentPlayer == seat: lines.Add($"{Name(x.Player)} declined"); break;
                    case TitleChanged x when x.Player == seat:
                        lines.Add(x.Title == MatchTitle.LongestRoad ? "You hold the Great Road" : "You hold the Night Watch");
                        break;
                }
            return lines;
        }
    }
}
