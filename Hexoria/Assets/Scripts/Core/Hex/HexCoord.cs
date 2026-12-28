using System;
using System.Collections.Generic;

namespace Hexoria.Core.Hex
{
    /// <summary>
    /// Axial coordinate of a pointy-top hexagon. The implied cube coordinate is (Q, R, S) with Q + R + S = 0.
    /// Directions run counter-clockwise from east: 0=E, 1=NE, 2=NW, 3=W, 4=SW, 5=SE.
    /// </summary>
    public readonly struct HexCoord : IEquatable<HexCoord>, IComparable<HexCoord>
    {
        public const int DirectionCount = 6;

        private static readonly HexCoord[] Directions =
        {
            new HexCoord(1, 0), new HexCoord(0, 1), new HexCoord(-1, 1),
            new HexCoord(-1, 0), new HexCoord(0, -1), new HexCoord(1, -1)
        };

        public readonly int Q;
        public readonly int R;

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public static HexCoord Zero => default;
        public int S => -Q - R;

        /// <summary>Offset for a direction; any integer is accepted and wrapped to 0..5.</summary>
        public static HexCoord Direction(int direction) => Directions[WrapDirection(direction)];

        public static int WrapDirection(int direction) => ((direction % 6) + 6) % 6;

        public HexCoord Neighbor(int direction) => this + Direction(direction);

        public IEnumerable<HexCoord> Neighbors()
        {
            for (int i = 0; i < DirectionCount; i++) yield return Neighbor(i);
        }

        /// <summary>Number of steps between two hexes.</summary>
        public int DistanceTo(HexCoord other)
        {
            HexCoord d = this - other;
            return (Math.Abs(d.Q) + Math.Abs(d.R) + Math.Abs(d.S)) / 2;
        }

        /// <summary>One of the six corners. Corner i sits between directions i and i+1.</summary>
        public VertexCoord Corner(int corner)
        {
            switch (WrapDirection(corner))
            {
                case 0: return new VertexCoord(Neighbor(1), VertexSide.South);
                case 1: return new VertexCoord(this, VertexSide.North);
                case 2: return new VertexCoord(Neighbor(2), VertexSide.South);
                case 3: return new VertexCoord(Neighbor(4), VertexSide.North);
                case 4: return new VertexCoord(this, VertexSide.South);
                default: return new VertexCoord(Neighbor(5), VertexSide.North);
            }
        }

        /// <summary>The edge shared with the neighbour in the given direction.</summary>
        public EdgeCoord Edge(int direction) => EdgeCoord.Between(this, direction);

        public static HexCoord operator +(HexCoord a, HexCoord b) => new HexCoord(a.Q + b.Q, a.R + b.R);
        public static HexCoord operator -(HexCoord a, HexCoord b) => new HexCoord(a.Q - b.Q, a.R - b.R);
        public static bool operator ==(HexCoord a, HexCoord b) => a.Equals(b);
        public static bool operator !=(HexCoord a, HexCoord b) => !a.Equals(b);

        public bool Equals(HexCoord other) => Q == other.Q && R == other.R;
        public override bool Equals(object obj) => obj is HexCoord other && Equals(other);
        public override int GetHashCode() => unchecked((Q * 73856093) ^ (R * 19349663));

        /// <summary>Stable ordering (row, then column). Generation relies on it for reproducible seeds.</summary>
        public int CompareTo(HexCoord other) => R != other.R ? R.CompareTo(other.R) : Q.CompareTo(other.Q);

        public override string ToString() => $"({Q}, {R})";
    }
}
