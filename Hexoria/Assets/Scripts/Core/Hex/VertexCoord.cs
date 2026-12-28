using System;

namespace Hexoria.Core.Hex
{
    public enum VertexSide : byte
    {
        North = 0,
        South = 1
    }

    /// <summary>
    /// Canonical identity of a hex corner, where settlements stand. Each corner touches three hexes, but is the north
    /// or south corner of exactly one of them, so (hex, side) names it uniquely with no de-duplication.
    /// </summary>
    public readonly struct VertexCoord : IEquatable<VertexCoord>, IComparable<VertexCoord>
    {
        public readonly HexCoord Hex;
        public readonly VertexSide Side;

        public VertexCoord(HexCoord hex, VertexSide side)
        {
            Hex = hex;
            Side = side;
        }

        private bool IsNorth => Side == VertexSide.North;

        /// <summary>The three hexes that meet here (some may be off the board).</summary>
        public HexCoord[] TouchingHexes() => IsNorth
            ? new[] { Hex, Hex.Neighbor(1), Hex.Neighbor(2) }
            : new[] { Hex, Hex.Neighbor(4), Hex.Neighbor(5) };

        /// <summary>The three corners one edge away.</summary>
        public VertexCoord[] AdjacentVertices() => IsNorth
            ? new[]
            {
                Hex.Corner(0), Hex.Corner(2),
                new VertexCoord(Hex.Neighbor(1).Neighbor(2), VertexSide.South)
            }
            : new[]
            {
                Hex.Corner(3), Hex.Corner(5),
                new VertexCoord(Hex.Neighbor(4).Neighbor(5), VertexSide.North)
            };

        /// <summary>The three edges that meet here.</summary>
        public EdgeCoord[] TouchingEdges() => IsNorth
            ? new[] { Hex.Edge(1), Hex.Edge(2), Hex.Neighbor(2).Edge(0) }
            : new[] { Hex.Edge(4), Hex.Edge(5), Hex.Neighbor(4).Edge(0) };

        public bool Equals(VertexCoord other) => Hex == other.Hex && Side == other.Side;
        public override bool Equals(object obj) => obj is VertexCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Hex.GetHashCode() * 397) ^ (int)Side);

        public int CompareTo(VertexCoord other)
        {
            int byHex = Hex.CompareTo(other.Hex);
            return byHex != 0 ? byHex : Side.CompareTo(other.Side);
        }

        public static bool operator ==(VertexCoord a, VertexCoord b) => a.Equals(b);
        public static bool operator !=(VertexCoord a, VertexCoord b) => !a.Equals(b);
        public override string ToString() => $"{Hex}{(IsNorth ? "N" : "S")}";
    }
}
