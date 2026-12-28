using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;

namespace Hexoria.Core.Online
{
    /// <summary>
    /// Acts for a player who is away or out of time, only as far as the others need to go on: it rolls, gives up what the raiders
    /// demand, declines offers and ends the turn. It never spends, builds or trades, and robs nobody when it can avoid that.
    /// </summary>
    public static class StandIn
    {
        /// <summary>The next step for a seat the match waits for.</summary>
        public static MatchCommand Next(MatchState s, int seat, IRandomSource random)
        {
            switch (s.Phase)
            {
                case MatchPhase.SetupSettlement: return new BuildSettlement(seat, BestSite(s, seat));
                case MatchPhase.SetupRoad: return new BuildRoad(seat, Pick(Placement.LegalRoads(s, seat), random));
                case MatchPhase.Roll: return new RollDice(seat);
                case MatchPhase.Discard: return new DiscardResources(seat, FromLargestPiles(s, seat));
                case MatchPhase.MoveRaider: return Raider(s, seat, random);
                default:
                    // Ending the turn closes every offer. Declining them one by one would let someone hold up the match with new ones.
                    return seat == s.CurrentPlayer ? (MatchCommand)new EndTurn(seat) : new AnswerTrade(seat, s.OfferFor(seat).Id, false);
            }
        }

        /// <summary>Setup cannot be skipped, and a bad start would spoil the match for a player who returns.</summary>
        private static VertexCoord BestSite(MatchState s, int seat)
        {
            List<VertexCoord> sites = Placement.LegalSettlements(s, seat);
            return sites.OrderByDescending(v => s.Board.PipsAt(v)).First();
        }

        private static Bundle FromLargestPiles(MatchState s, int seat)
        {
            PlayerState p = s.Players[seat];
            Bundle rest = p.Hand, given = Bundle.Empty;
            for (int i = 0; i < p.MustDiscard; i++)
            {
                int largest = 0;
                for (int r = 1; r < s.Rules.Resources.Count; r++) if (rest[r] > rest[largest]) largest = r;
                Bundle one = Bundle.Of(largest, 1);
                rest -= one;
                given += one;
            }
            return given;
        }

        private static MatchCommand Raider(MatchState s, int seat, IRandomSource random)
        {
            List<HexCoord> targets = s.Board.Topology.Hexes.Where(h => h != s.Raider).ToList();
            List<HexCoord> empty = targets.Where(h => !Enumerable.Range(0, 6).Any(i => s.Buildings.ContainsKey(h.Corner(i)))).ToList();
            HexCoord hex = Pick(empty.Count > 0 ? empty : targets, random);
            List<int> victims = Placement.Victims(s, seat, hex);
            return new MoveRaider(seat, hex, victims.Count == 0 ? MoveRaider.NoVictim : Pick(victims, random));
        }

        private static T Pick<T>(IReadOnlyList<T> options, IRandomSource random) => options[random.Next(options.Count)];
    }
}
