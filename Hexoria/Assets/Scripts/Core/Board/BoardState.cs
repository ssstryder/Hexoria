using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Board
{
    /// <summary>One land hex. Number is 0 when the terrain produces nothing.</summary>
    public readonly struct BoardTile
    {
        public readonly HexCoord Coord;
        public readonly TerrainId Terrain;
        public readonly ResourceId Resource;
        public readonly int Number;

        public BoardTile(HexCoord coord, TerrainId terrain, ResourceId resource, int number)
        {
            Coord = coord;
            Terrain = terrain;
            Resource = resource;
            Number = number;
        }

        public bool IsProducing => !Resource.IsNone && Number != 0;
        public int Pips => DiceOdds.Pips(Number);
    }

    /// <summary>A harbour on a coastal edge. With no resource it trades anything at its ratio.</summary>
    public readonly struct Harbor
    {
        public readonly EdgeCoord Edge;
        public readonly ResourceId Resource;
        public readonly int Ratio;

        public Harbor(EdgeCoord edge, ResourceId resource, int ratio)
        {
            Edge = edge;
            Resource = resource;
            Ratio = ratio;
        }

        public bool IsGeneric => Resource.IsNone;
    }

    /// <summary>The generated board. Immutable: placed pieces belong to the match state, not to the map.</summary>
    public sealed class BoardState
    {
        private static readonly Harbor[] NoHarbors = Array.Empty<Harbor>();
        private readonly Dictionary<HexCoord, BoardTile> _tiles = new Dictionary<HexCoord, BoardTile>();
        private readonly Dictionary<VertexCoord, Harbor> _harborByVertex = new Dictionary<VertexCoord, Harbor>();

        public BoardState(ulong seed, IReadOnlyList<BoardTile> tiles, IReadOnlyList<Harbor> harbors)
        {
            if (tiles == null || tiles.Count == 0) throw new ArgumentException("A board needs tiles.", nameof(tiles));
            Seed = seed;
            Harbors = harbors ?? NoHarbors;

            var coords = new List<HexCoord>(tiles.Count);
            foreach (BoardTile tile in tiles)
            {
                if (_tiles.ContainsKey(tile.Coord)) throw new ArgumentException($"Duplicate tile at {tile.Coord}.");
                _tiles.Add(tile.Coord, tile);
                coords.Add(tile.Coord);
            }
            Topology = new BoardTopology(coords);

            var ordered = new List<BoardTile>(tiles.Count);
            foreach (HexCoord c in Topology.Hexes) ordered.Add(_tiles[c]);
            Tiles = ordered;

            foreach (Harbor harbor in Harbors)
            {
                if (!Topology.IsCoastal(harbor.Edge))
                    throw new ArgumentException($"Harbour at {harbor.Edge} is not on the coast.");
                // Add throws if two harbours share a corner, which the rules do not allow.
                _harborByVertex.Add(harbor.Edge.Start, harbor);
                _harborByVertex.Add(harbor.Edge.End, harbor);
            }
        }

        public ulong Seed { get; }
        public BoardTopology Topology { get; }
        public IReadOnlyList<BoardTile> Tiles { get; }
        public IReadOnlyList<Harbor> Harbors { get; }

        public bool TryGetTile(HexCoord coord, out BoardTile tile) => _tiles.TryGetValue(coord, out tile);
        public bool TryGetHarbor(VertexCoord vertex, out Harbor harbor) => _harborByVertex.TryGetValue(vertex, out harbor);

        /// <summary>Expected production of a building site, as ways out of 36.</summary>
        public int PipsAt(VertexCoord vertex)
        {
            int sum = 0;
            foreach (HexCoord hex in vertex.TouchingHexes())
                if (_tiles.TryGetValue(hex, out BoardTile tile) && tile.IsProducing) sum += tile.Pips;
            return sum;
        }
    }
}
