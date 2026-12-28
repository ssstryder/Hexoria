using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Generation
{
    /// <summary>Measured balance of a finished map. Calculated from the board itself, not from generator bookkeeping.</summary>
    public sealed class FairnessReport
    {
        public int AdjacentHotPairs { get; private set; }
        public int AdjacentEqualNumbers { get; private set; }
        public int HighestSitePips { get; private set; }
        public int LargestTerrainCluster { get; private set; }
        public int WorstResourceDeviationPercent { get; private set; }
        public bool IsFair { get; private set; }

        public static FairnessReport Evaluate(BoardState board, FairnessLimits limits)
        {
            var report = new FairnessReport();
            foreach (EdgeCoord edge in board.Topology.Edges)
            {
                if (!board.TryGetTile(edge.Hex, out BoardTile a) || !board.TryGetTile(edge.OppositeHex, out BoardTile b)) continue;
                if (!a.IsProducing || !b.IsProducing) continue;
                if (DiceOdds.IsHot(a.Number) && DiceOdds.IsHot(b.Number)) report.AdjacentHotPairs++;
                if (a.Number == b.Number) report.AdjacentEqualNumbers++;
            }

            foreach (VertexCoord vertex in board.Topology.Vertices)
                report.HighestSitePips = Math.Max(report.HighestSitePips, board.PipsAt(vertex));

            report.LargestTerrainCluster = MeasureLargestCluster(board);
            report.WorstResourceDeviationPercent = MeasureDeviation(board);
            report.IsFair = report.AdjacentHotPairs == 0
                            && report.AdjacentEqualNumbers == 0
                            && report.HighestSitePips <= limits.MaxSitePips
                            && report.LargestTerrainCluster <= limits.MaxTerrainCluster
                            && report.WorstResourceDeviationPercent <= limits.MaxResourceDeviationPercent;
            return report;
        }

        private static int MeasureLargestCluster(BoardState board)
        {
            int largest = 0;
            var seen = new HashSet<HexCoord>();
            var stack = new Stack<HexCoord>();
            foreach (BoardTile start in board.Tiles)
            {
                if (!seen.Add(start.Coord)) continue;
                int size = 0;
                stack.Push(start.Coord);
                while (stack.Count > 0)
                {
                    HexCoord hex = stack.Pop();
                    size++;
                    foreach (HexCoord n in board.Topology.LandNeighbors(hex))
                        if (board.TryGetTile(n, out BoardTile t) && t.Terrain == start.Terrain && seen.Add(n)) stack.Push(n);
                }
                largest = Math.Max(largest, size);
            }
            return largest;
        }

        private static int MeasureDeviation(BoardState board)
        {
            var pips = new Dictionary<ResourceId, int>();
            var count = new Dictionary<ResourceId, int>();
            int totalPips = 0, totalCount = 0;
            foreach (BoardTile tile in board.Tiles)
            {
                if (!tile.IsProducing) continue;
                pips.TryGetValue(tile.Resource, out int p);
                count.TryGetValue(tile.Resource, out int c);
                pips[tile.Resource] = p + tile.Pips;
                count[tile.Resource] = c + 1;
                totalPips += tile.Pips;
                totalCount++;
            }

            int worst = 0;
            foreach (KeyValuePair<ResourceId, int> entry in pips)
                worst = Math.Max(worst, DeviationPercent(entry.Value, count[entry.Key], totalPips, totalCount));
            return worst;
        }

        /// <summary>|average(resource) / average(board) - 1| in percent, rounded up, with integer maths.</summary>
        internal static int DeviationPercent(int pips, int count, int totalPips, int totalCount)
        {
            long actual = (long)pips * totalCount;
            long expected = (long)totalPips * count;
            if (expected == 0) return 0;
            return (int)((Math.Abs(actual - expected) * 100 + expected - 1) / expected);
        }
    }
}
