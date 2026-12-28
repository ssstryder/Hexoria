using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;

namespace Hexoria.Tests
{
    /// <summary>Settings independent of project assets, so core tests cannot break through a data edit.</summary>
    internal static class TestMaps
    {
        public static readonly HexRow[] Classic19 =
        {
            new HexRow(-2, 0, 3), new HexRow(-1, -1, 4), new HexRow(0, -2, 5), new HexRow(1, -2, 4), new HexRow(2, -2, 3)
        };

        public static MapGenerationSettings Settings(IReadOnlyList<HexRow> rows = null, int barren = 1, int harbors = 9)
        {
            return new MapGenerationSettings
            {
                Rows = rows ?? Classic19,
                Terrains = new[]
                {
                    Share("forest", "timber", 4), Share("farmland", "grain", 4), Share("pasture", "wool", 4),
                    Share("mountain", "ore", 3), Share("quarry", "clay", 3)
                },
                BarrenTerrain = new TerrainId("desert"),
                BarrenCount = barren,
                HarborCount = harbors
            };
        }

        private static TerrainShare Share(string terrain, string resource, int weight) =>
            new TerrainShare(new TerrainId(terrain), new ResourceId(resource), weight);
    }
}
