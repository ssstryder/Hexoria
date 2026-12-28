using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// Decides whether a restored state could have come from a real match. Snapshots may arrive from another computer, so a value
    /// out of range must be caught here and not in the middle of a later turn.
    /// </summary>
    internal static class MatchStateCheck
    {
        /// <summary>Returns the first problem, or null.</summary>
        public static string FindProblem(MatchState s) =>
            Turn(s) ?? Players(s) ?? Board(s) ?? Cards(s) ?? Titles(s) ?? Offers(s);

        private static bool IsSeat(MatchState s, int player) => player >= 0 && player < s.PlayerArray.Length;
        private static bool IsSeatOrNobody(MatchState s, int player) => player == -1 || IsSeat(s, player);

        private static string Turn(MatchState s)
        {
            if (s.Phase > MatchPhase.Finished) return "unknown phase";
            if (!IsSeat(s, s.FirstPlayer) || !IsSeat(s, s.CurrentPlayer)) return "unknown player on turn";
            if (s.Version < 0 || s.Turn < 0 || s.NextOfferId < 1) return "negative counter";
            if (s.IsSetup ? s.Turn != 0 || s.SetupStep < 0 || s.SetupStep >= 2 * s.PlayerArray.Length : s.Turn == 0) return "wrong setup step";
            if (s.DieA < 0 || s.DieA > 6 || s.DieB < 0 || s.DieB > 6) return "impossible dice";
            bool raiderPending = s.Phase == MatchPhase.Discard || s.Phase == MatchPhase.MoveRaider;
            if (raiderPending && s.PhaseAfterRaider != MatchPhase.Main && s.PhaseAfterRaider != MatchPhase.Roll) return "wrong phase after the raider";
            if (s.Phase == MatchPhase.Finished ? s.Winner != s.CurrentPlayer : s.Winner != -1) return "wrong winner";
            if (s.FreeRoads < 0 || s.FreeRoads > s.PlayerArray[s.CurrentPlayer].RoadsLeft) return "impossible free roads";
            return null;
        }

        private static string Players(MatchState s)
        {
            int kinds = s.Rules.Resources.Count, supply = s.Rules.BankPerResource;
            var hands = new List<Bundle> { s.Bank };
            hands.AddRange(s.PlayerArray.Select(p => p.Hand));
            bool complete = s.Viewer < 0;
            for (int r = 0; r < kinds; r++)
            {
                if (hands.Any(h => h[r] < 0 || h[r] > supply)) return "impossible number of resources";
                int sum = hands.Sum(h => h[r]);
                if (complete ? sum != supply : sum > supply) return "resources were lost or created";
            }
            // Only a filtered copy has resources of an unknown kind, and never the viewer's own.
            if (hands.Any(h => h[kinds] < 0 || h[kinds] > supply * kinds)) return "impossible number of resources";
            if (s.PlayerArray.Any(p => p.Hand[kinds] > 0 && (complete || p.Index == s.Viewer))) return "resources of an unknown kind";
            if (hands.Sum(h => h.Total) != supply * kinds) return "resources were lost or created";

            foreach (PlayerState p in s.PlayerArray)
            {
                int expected = s.Phase == MatchPhase.Discard && p.Hand.Total > s.Rules.HandLimit ? p.Hand.Total / 2 : 0;
                // Someone who has already discarded may still be over the limit.
                if (p.MustDiscard != 0 && p.MustDiscard != expected) return "wrong number to discard";
            }
            if (s.Phase == MatchPhase.Discard && s.PlayerArray.All(p => p.MustDiscard == 0)) return "nobody has to discard";
            return null;
        }

        private static string Board(MatchState s)
        {
            var land = s.Board.Topology;
            if (!land.Contains(s.Raider)) return "the raider is not on the board";
            foreach (KeyValuePair<VertexCoord, Building> b in s.BuildingMap)
            {
                if (!land.Contains(b.Key) || !IsSeat(s, b.Value.Player) || b.Value.Kind > BuildingKind.City) return "impossible building";
                if (b.Key.AdjacentVertices().Any(s.BuildingMap.ContainsKey)) return "buildings too close together";
            }
            if (s.RoadMap.Any(r => !land.Contains(r.Key) || !IsSeat(s, r.Value))) return "impossible road";
            if (s.Phase == MatchPhase.SetupRoad && (!s.BuildingMap.TryGetValue(s.LastSetupSettlement, out Building last)
                                                    || last.Player != s.CurrentPlayer)) return "no settlement for the setup road";
            foreach (PlayerState p in s.PlayerArray)
            {
                int settlements = s.BuildingMap.Values.Count(b => b.Player == p.Index && b.Kind == BuildingKind.Settlement);
                int cities = s.BuildingMap.Values.Count(b => b.Player == p.Index && b.Kind == BuildingKind.City);
                int roads = s.RoadMap.Values.Count(owner => owner == p.Index);
                if (p.SettlementsLeft < 0 || p.CitiesLeft < 0 || p.RoadsLeft < 0
                    || p.SettlementsLeft != s.Rules.SettlementsPerPlayer - settlements
                    || p.CitiesLeft != s.Rules.CitiesPerPlayer - cities
                    || p.RoadsLeft != s.Rules.RoadsPerPlayer - roads) return "wrong number of pieces";
            }
            return null;
        }

        private static string Cards(MatchState s)
        {
            var seen = new int[s.Rules.Cards.Count];
            if (s.Viewer >= 0) return CardsInView(s, seen.Length);
            foreach (List<int> pile in s.PlayerArray.Select(p => p.CardList).Append(s.Deck))
                foreach (int card in pile)
                {
                    if (card < 0 || card >= seen.Length) return "unknown card";
                    seen[card]++;
                }
            int patrolsGone = 0;
            for (int card = 0; card < seen.Length; card++)
            {
                int gone = s.Rules.Cards[card].Count - seen[card];
                if (gone < 0) return "too many copies of a card";
                if (s.Rules.Cards[card].Effect == CardEffect.MoveRaider) patrolsGone += gone;
            }
            foreach (PlayerState p in s.PlayerArray)
            {
                if (p.FreshCards.Any(card => card < 0 || card >= seen.Length || p.CountPlayable(card) < 0)) return "a new card nobody holds";
                if (p.PatrolsPlayed < 0) return "negative patrols";
                patrolsGone -= p.PatrolsPlayed;
            }
            return patrolsGone == 0 ? null : "wrong number of patrols played";
        }

        /// <summary>A filtered copy proves less: unknown cards can only be counted.</summary>
        private static string CardsInView(MatchState s, int kinds)
        {
            bool Known(int card) => card >= 0 && card < kinds;
            if (s.Deck.Any(card => card != MatchView.UnknownCard)) return "a deck that is not hidden";
            if (s.Deck.Count + s.PlayerArray.Sum(p => p.CardList.Count) > s.Rules.Cards.Sum(c => c.Count)) return "too many cards";
            foreach (PlayerState p in s.PlayerArray)
            {
                bool own = p.Index == s.Viewer;
                if (p.CardList.Concat(p.FreshCards).Any(card => !Known(card) && (own || card != MatchView.UnknownCard))) return "unknown card";
                if (p.FreshCards.Any(card => p.CountPlayable(card) < 0)) return "a new card nobody holds";
                if (p.PatrolsPlayed < 0) return "negative patrols";
            }
            return null;
        }

        private static string Titles(MatchState s)
        {
            if (!IsSeatOrNobody(s, s.LongestRoadHolder) || !IsSeatOrNobody(s, s.WatchHolder)) return "unknown title holder";
            if (s.PlayerArray.Any(p => p.LongestRoad != Placement.LongestRoad(s, p.Index))) return "wrong road length";
            if (s.LongestRoadHolder >= 0 && s.PlayerArray[s.LongestRoadHolder].LongestRoad < s.Rules.LongestRoadMinimum) return "road title not earned";
            if (s.WatchHolder >= 0 && s.PlayerArray[s.WatchHolder].PatrolsPlayed < s.Rules.WatchMinimum) return "watch title not earned";
            return null;
        }

        private static string Offers(MatchState s)
        {
            if (s.OfferList.Count > 0 && s.Phase != MatchPhase.Main) return "an offer outside the trading phase";
            var ids = new HashSet<int>();
            foreach (TradeOffer o in s.OfferList)
            {
                if (o.Id < 1 || o.Id >= s.NextOfferId || !ids.Add(o.Id) || !IsSeat(s, o.From)) return "impossible offer";
                if (TradeRules.CheckSides(s.Rules, o.Give, o.Want) != Refusal.None
                    || ((s.Viewer < 0 || s.Viewer == o.From) && !s.PlayerArray[o.From].Hand.Covers(o.Give)))
                    return "an offer that cannot be paid";
                List<int> waiting = o.WaitingList;
                if (waiting.Count == 0 || waiting.Distinct().Count() != waiting.Count || waiting.Any(p => !IsSeat(s, p) || p == o.From))
                    return "an offer nobody can answer";
                if (o.From != s.CurrentPlayer && (waiting.Count != 1 || waiting[0] != s.CurrentPlayer)) return "an offer between other players";
            }
            return null;
        }
    }
}
