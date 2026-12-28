using System;

namespace Hexoria.Core.Hex
{
    /// <summary>
    /// Canonical identity of a hex side, where roads and harbours sit. Each side is shared by two hexes; the owner is the
    /// one that sees it in direction 0 (E), 1 (NE) or 2 (NW).
    /// </summary>
    public readonly struct EdgeCoord : IEquatable<EdgeCoord>, IComparable<EdgeCoord>
    {
        public readonly HexCoord Hex;
        public readonly int Direction;

        private EdgeCoord(HexCoord hex, int direction)
        {
            Hex = hex;
            Direction = direction;
        }

        public static EdgeCoord Between(HexCoord hex, int direction)
        {
            int d = HexCoord.WrapDirection(direction);
            return d < 3 ? new EdgeCoord(hex, d) : new EdgeCoord(hex.Neighbor(d), d - 3);
        }

        /// <summary>The hex on the far side from the owner.</summary>
        public HexCoord OppositeHex => Hex.Neighbor(Direction);

        public VertexCoord Start => Hex.Corner(Direction - 1);
        public VertexCoord End => Hex.Corner(Direction);

        public bool Touches(VertexCoord vertex) => Start == vertex || End == vertex;

        public VertexCoord OtherEnd(VertexCoord vertex)
        {
            if (vertex == Start) return End;
            if (vertex == End) return Start;
            throw new ArgumentException($"{vertex} is not an end of edge {this}.", nameof(vertex));
        }

        /// <summary>The four edges that share a corner with this one.</summary>
        public EdgeCoord[] AdjacentEdges()
        {
            var result = new EdgeCoord[4];
            int n = 0;
            foreach (EdgeCoord e in Start.TouchingEdges()) if (e != this) result[n++] = e;
            foreach (EdgeCoord e in End.TouchingEdges()) if (e != this) result[n++] = e;
            return result;
        }

        public bool Equals(EdgeCoord other) => Hex == other.Hex && Direction == other.Direction;
        public override bool Equals(object obj) => obj is EdgeCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Hex.GetHashCode() * 397) ^ Direction);

        public int CompareTo(EdgeCoord other)
        {
            int byHex = Hex.CompareTo(other.Hex);
            return byHex != 0 ? byHex : Direction.CompareTo(other.Direction);
        }

        public static bool operator ==(EdgeCoord a, EdgeCoord b) => a.Equals(b);
        public static bool operator !=(EdgeCoord a, EdgeCoord b) => !a.Equals(b);
        public override string ToString() => $"{Hex}/{Direction}";
    }
}
