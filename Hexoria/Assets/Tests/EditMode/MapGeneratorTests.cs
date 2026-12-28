using System;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Core.Hex;
using Hexoria.Core.Util;
using NUnit.Framework;

namespace Hexoria.Tests
{
    public class MapGeneratorTests
    {
        private static string Describe(BoardState b) =>
            string.Join(";", b.Tiles.Select(t => $"{t.Coord}{t.Terrain}{t.Number}")) + "|" +
            string.Join(";", b.Harbors.Select(h => $"{h.Edge}{h.Resource}{h.Ratio}"));

        [Test]
        public void SameSeed_GivesTheSameMap()
        {
            string a = Describe(MapGenerator.Generate(TestMaps.Settings(), 1234).Board);
            Assert.That(Describe(MapGenerator.Generate(TestMaps.Settings(), 1234).Board), Is.EqualTo(a));
            Assert.That(Describe(MapGenerator.Generate(TestMaps.Settings(), 1235).Board), Is.Not.EqualTo(a));
        }

        [Test]
        public void KnownSeed_KeepsItsMap()
        {
            // Fails when generation changes. If that is intended, old seeds stop working: update the value and say so.
            ulong hash = 14695981039346656037UL;
            foreach (char c in Describe(MapGenerator.Generate(TestMaps.Settings(), 2026).Board))
                hash = unchecked((hash ^ c) * 1099511628211UL);
            Assert.That(hash, Is.EqualTo(13909024184557055653UL));
        }

        [Test]
        public void Random_MatchesThePublishedSplitMix64Sequence()
        {
            // Reference values for seed 1234567. A change here would break every shared map seed.
            var random = new DeterministicRandom(1234567);
            Assert.That(random.NextULong(), Is.EqualTo(6457827717110365317UL));
            Assert.That(random.NextULong(), Is.EqualTo(3203168211198807973UL));
        }

        [Test]
        public void TerrainCounts_FollowTheWeights()
        {
            BoardState board = MapGenerator.Generate(TestMaps.Settings(), 5).Board;
            int Count(string id) => board.Tiles.Count(t => t.Terrain == new TerrainId(id));
            Assert.That(new[] { "forest", "farmland", "pasture", "mountain", "quarry", "desert" }.Select(Count),
                Is.EqualTo(new[] { 4, 4, 4, 3, 3, 1 }));
        }

        [Test]
        public void Numbers_CoverProducingTilesOnly_AndNeverUseSeven()
        {
            for (ulong seed = 0; seed < 50; seed++)
                foreach (BoardTile tile in MapGenerator.Generate(TestMaps.Settings(), seed).Board.Tiles)
                    if (tile.Resource.IsNone) Assert.That(tile.Number, Is.Zero);
                    else Assert.That(tile.Number, Is.InRange(2, 12).And.Not.EqualTo(7));
        }

        [Test]
        public void Harbors_AreCoastal_ApartAndMixed()
        {
            for (ulong seed = 0; seed < 50; seed++)
            {
                BoardState board = MapGenerator.Generate(TestMaps.Settings(), seed).Board;
                Assert.That(board.Harbors.Count, Is.EqualTo(9));
                Assert.That(board.Harbors.All(h => board.Topology.IsCoastal(h.Edge)), Is.True);
                VertexCoord[] ends = board.Harbors.SelectMany(h => new[] { h.Edge.Start, h.Edge.End }).ToArray();
                Assert.That(ends.Distinct().Count(), Is.EqualTo(18), "harbours must not share corners");
                Assert.That(board.Harbors.Where(h => !h.IsGeneric).Select(h => h.Resource).Distinct().Count(), Is.EqualTo(5));
                Assert.That(board.Harbors.All(h => h.Ratio == (h.IsGeneric ? 3 : 2)), Is.True);
            }
        }

        [Test]
        public void Report_FlagsAnUnfairMap()
        {
            var ore = new ResourceId("ore");
            var rock = new TerrainId("mountain");
            var board = new BoardState(0, new[]
            {
                new BoardTile(new HexCoord(0, 0), rock, ore, 6),
                new BoardTile(new HexCoord(1, 0), rock, ore, 8),
                new BoardTile(new HexCoord(0, 1), rock, ore, 8)
            }, null);
            FairnessReport report = FairnessReport.Evaluate(board, FairnessLimits.Default);
            Assert.That(report.IsFair, Is.False);
            Assert.That(report.AdjacentHotPairs, Is.EqualTo(3));
            Assert.That(report.AdjacentEqualNumbers, Is.EqualTo(1));
            Assert.That(report.HighestSitePips, Is.EqualTo(15));
            Assert.That(report.LargestTerrainCluster, Is.EqualTo(3));
        }

        [Test]
        public void ImpossibleLimits_ReturnTheBestMapMarkedUnfair()
        {
            MapGenerationSettings settings = TestMaps.Settings();
            settings.Fairness = new FairnessLimits { MaxSitePips = 1, MaxTerrainCluster = 1, MaxResourceDeviationPercent = 0 };
            settings.MaxAttempts = 2;
            settings.SwapsPerAttempt = 50;
            MapGenerationResult result = MapGenerator.Generate(settings, 1);
            Assert.That(result.Fairness.IsFair, Is.False);
            Assert.That(result.Attempts, Is.EqualTo(2));
        }

        [Test]
        public void InvalidSettings_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => MapGenerator.Generate(TestMaps.Settings(barren: 19), 1));
            Assert.Throws<ArgumentException>(() => MapGenerator.Generate(TestMaps.Settings(harbors: 16), 1));
            MapGenerationSettings seven = TestMaps.Settings();
            seven.Numbers = new[] { new NumberShare(7, 1) };
            Assert.Throws<ArgumentException>(() => MapGenerator.Generate(seven, 1));
            Assert.Throws<ArgumentException>(() => MapGenerator.Generate(TestMaps.Settings(new HexRow[0]), 1));
        }

        [Test]
        public void Apportionment_AlwaysSumsToTheTotal()
        {
            for (int total = 0; total < 60; total++)
                Assert.That(Apportionment.Split(total, new[] { 4, 4, 4, 3, 3 }).Sum(), Is.EqualTo(total));
        }

        [Test]
        public void DiceOdds_AddUpTo36()
        {
            Assert.That(Enumerable.Range(2, 11).Sum(DiceOdds.Pips), Is.EqualTo(36));
            Assert.That(DiceOdds.Pips(0), Is.Zero);
        }
    }
}
