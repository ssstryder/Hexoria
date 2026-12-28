using System.Collections.Generic;
using System.Linq;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// What one player may know. The authority sends every player their own copy, so a modified client has nothing to reveal:
    /// secrets it should not show never reach it.
    /// </summary>
    public static class MatchView
    {
        public const int UnknownCard = -1;
        public const int UnknownResource = -1;

        /// <summary>
        /// A copy without other players' resources and cards and without the deck order. Counts stay public. When the match is
        /// over, hands and cards are open, as they would be at a table.
        /// </summary>
        public static MatchState For(MatchState s, int seat)
        {
            // Copying through the snapshot means a field added there later cannot be forgotten here.
            MatchState view = MatchSnapshot.Parse(MatchSnapshot.Write(s), s.Board, s.Rules);
            view.Viewer = seat;
            Hide(view.Deck);
            if (s.Phase == MatchPhase.Finished) return view;
            foreach (PlayerState p in view.PlayerArray)
            {
                if (p.Index == seat) continue;
                p.Hand = p.Hand.IsEmpty ? Bundle.Empty : Bundle.Of(s.Rules.Resources.Count, p.Hand.Total);
                Hide(p.CardList);
                Hide(p.FreshCards);
            }
            return view;
        }

        public static IReadOnlyList<MatchEvent> Filter(IReadOnlyList<MatchEvent> events, int seat) => events.Select(e => Filter(e, seat)).ToList();

        private static MatchEvent Filter(MatchEvent e, int seat)
        {
            switch (e)
            {
                case CardBought x when x.Player != seat: return new CardBought { Player = x.Player, Card = UnknownCard };
                case ResourceStolen x when x.Thief != seat && x.Victim != seat:
                    return new ResourceStolen { Thief = x.Thief, Victim = x.Victim, Resource = UnknownResource };
                default: return e; // everything else happens in the open
            }
        }

        private static void Hide(List<int> cards)
        {
            for (int i = 0; i < cards.Count; i++) cards[i] = UnknownCard;
        }
    }
}
