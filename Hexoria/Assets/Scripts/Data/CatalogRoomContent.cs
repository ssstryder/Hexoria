using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hexoria.Core.Board;
using Hexoria.Core.Match;
using Hexoria.Core.Online;

namespace Hexoria.Data
{
    /// <summary>Boards and rules for online rooms, taken from the same assets as a match on one computer.</summary>
    public sealed class CatalogRoomContent : IRoomContent
    {
        private const uint ProbeSeed = 1;
        private readonly ContentCatalog _catalog;
        private ulong _fingerprint;

        public CatalogRoomContent(ContentCatalog catalog) => _catalog = catalog;

        public BoardState Board(int players, uint seed) => _catalog.GenerateBoard(_catalog.FindPreset(players), seed).Board;
        public MatchRules Rules(int players) => _catalog.MatchRules.Build(_catalog, players);

        /// <summary>Covers the rules and one generated board per table size, so a change to assets or to the generator shows.</summary>
        public ulong Fingerprint
        {
            get
            {
                if (_fingerprint != 0) return _fingerprint;
                var text = new StringBuilder();
                foreach (int players in _catalog.BoardPresets.Select(p => p.PlayerCount).OrderBy(p => p))
                {
                    Describe(text.Append("players ").Append(players), Rules(players));
                    BoardState board = Board(players, ProbeSeed);
                    foreach (BoardTile t in board.Tiles) text.Append(t.Coord.Q).Append(',').Append(t.Coord.R).Append(t.Terrain).Append(t.Resource).Append(t.Number).Append(';');
                    foreach (Harbor h in board.Harbors)
                        text.Append(h.Edge.Hex.Q).Append(',').Append(h.Edge.Hex.R).Append(',').Append(h.Edge.Direction).Append(h.Resource).Append(h.Ratio).Append(';');
                }
                ulong hash = 14695981039346656037UL; // FNV-1a
                foreach (char c in text.ToString()) hash = unchecked((hash ^ c) * 1099511628211UL);
                return _fingerprint = hash == 0 ? 1 : hash;
            }
        }

        private static void Describe(StringBuilder text, MatchRules r)
        {
            void Numbers(params int[] values) => text.Append(string.Join(",", values)).Append(';');
            foreach (ResourceId resource in r.Resources) text.Append(resource).Append(';');
            foreach (CardSpec c in r.Cards) text.Append(c.Id).Append(c.Effect).Append(c.PlayableBeforeRoll).Append(c.Count).Append(',').Append(c.Amount).Append(';');
            foreach (Bundle cost in new[] { r.RoadCost, r.SettlementCost, r.CityCost, r.CardCost })
                Numbers(Enumerable.Range(0, r.Resources.Count).Select(i => cost[i]).ToArray());
            Numbers(r.RoadsPerPlayer, r.SettlementsPerPlayer, r.CitiesPerPlayer, r.BankPerResource, r.VictoryTarget, r.SettlementPoints, r.CityPoints,
                r.SettlementYield, r.CityYield, r.LongestRoadMinimum, r.LongestRoadPoints, r.WatchMinimum, r.WatchPoints, r.HandLimit, r.RaiderSteals ? 1 : 0,
                r.BankRatio, r.PlayerTrading ? 1 : 0, r.MaxOpenOffersPerPlayer);
            Numbers(((IEnumerable<int>)r.DieWeights).ToArray());
        }
    }
}
