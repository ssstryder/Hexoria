using System.Collections.Generic;
using System.Globalization;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Data;

namespace Hexoria.UI
{
    /// <summary>The text shown for one tile. Kept apart from the panel so it can be tested without a UI.</summary>
    public readonly struct TileInfo
    {
        public readonly TerrainDefinition Terrain;
        public readonly bool Produces;
        public readonly string Resource;
        public readonly string Number;
        public readonly string Odds;
        public readonly string Harbors;

        private TileInfo(TerrainDefinition terrain, BoardTile tile, string resource, string harbors)
        {
            Terrain = terrain;
            Produces = tile.IsProducing;
            Resource = resource;
            Number = tile.Number.ToString(CultureInfo.InvariantCulture);
            Odds = string.Format(Lang.Pt ? CultureInfo.GetCultureInfo("pt-PT") : CultureInfo.InvariantCulture,
                Lang.T("{0} in {1} ({2:0.#}%)", "{0} em {1} ({2:0.#}%)"), tile.Pips, DiceOdds.Combinations,
                DiceOdds.Probability(tile.Number) * 100f);
            Harbors = harbors;
        }

        public static TileInfo For(BoardState board, HexCoord hex, ContentCatalog catalog)
        {
            if (!board.TryGetTile(hex, out BoardTile tile)) throw new KeyNotFoundException($"No tile at {hex}.");
            string resource = tile.Resource.IsNone ? "" : Lang.Name(catalog.GetResource(tile.Resource).DisplayName);
            return new TileInfo(catalog.GetTerrain(tile.Terrain), tile, resource, DescribeHarbors(board, hex, catalog));
        }

        private static string DescribeHarbors(BoardState board, HexCoord hex, ContentCatalog catalog)
        {
            var seen = new HashSet<EdgeCoord>();
            var names = new List<string>();
            for (int i = 0; i < HexCoord.DirectionCount; i++)
            {
                if (!board.TryGetHarbor(hex.Corner(i), out Harbor harbor) || !seen.Add(harbor.Edge)) continue;
                string goods = harbor.IsGeneric ? Lang.T("Any", "Qualquer") : Lang.Name(catalog.GetResource(harbor.Resource).DisplayName);
                names.Add($"{goods} {harbor.Ratio}:1");
            }
            return string.Join(", ", names);
        }
    }
}
