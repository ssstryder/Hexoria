using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;

namespace Hexoria.Online.Phones
{
    /// <summary>Private events for one seat. The phone renders them in its own language.</summary>
    [Serializable]
    internal sealed class PhoneNews
    {
        public string action, card;
        public int seat;
        public int[] amounts;

        private PhoneNews(string action, int seat = -1, int[] amounts = null, string card = null)
        {
            this.action = action;
            this.seat = seat;
            this.amounts = amounts;
            this.card = card;
        }

        public static List<PhoneNews> For(int seat, IReadOnlyList<MatchEvent> events, MatchState s, ContentCatalog catalog)
        {
            var lines = new List<PhoneNews>();
            int[] Amounts(Bundle b) => Enumerable.Range(0, catalog.Resources.Count).Select(r => b[r]).ToArray();
            string CardName(int index) => catalog.MatchRules.Cards[index].DisplayName;

            Bundle gained = events.OfType<ResourcesProduced>().Where(e => e.Player == seat).Aggregate(Bundle.Empty, (sum, e) => sum + e.Gained);
            if (!gained.IsEmpty) lines.Add(new PhoneNews("received", amounts: Amounts(gained)));
            foreach (MatchEvent e in events)
                switch (e)
                {
                    case ResourceStolen x when x.Thief == seat: lines.Add(new PhoneNews("stole", x.Victim, Amounts(Bundle.Of(x.Resource, 1)))); break;
                    case ResourceStolen x when x.Victim == seat: lines.Add(new PhoneNews("robbed", x.Thief, Amounts(Bundle.Of(x.Resource, 1)))); break;
                    case CardBought x when x.Player == seat: lines.Add(new PhoneNews("bought", card: CardName(x.Card))); break;
                    case CardPlayed x when x.Player == seat && !x.Gained.IsEmpty: lines.Add(new PhoneNews("took", amounts: Amounts(x.Gained))); break;
                    case CardPlayed x when x.Player != seat: lines.Add(new PhoneNews("played", x.Player, card: CardName(x.Card))); break;
                    case BankTraded x when x.Player == seat: lines.Add(new PhoneNews("bank", amounts: Amounts(x.Took))); break;
                    case TradeCompleted x when x.From == seat: lines.Add(new PhoneNews("trade", x.With, Amounts(x.Took))); break;
                    case TradeCompleted x when x.With == seat: lines.Add(new PhoneNews("trade", x.From, Amounts(x.Gave))); break;
                    case TradeDeclined x when s.Players.Count > x.Player && x.Player != seat && s.CurrentPlayer == seat: lines.Add(new PhoneNews("declined", x.Player)); break;
                    case TitleChanged x when x.Player == seat:
                        lines.Add(new PhoneNews(x.Title == MatchTitle.LongestRoad ? "road" : "watch"));
                        break;
                }
            return lines;
        }
    }
}
