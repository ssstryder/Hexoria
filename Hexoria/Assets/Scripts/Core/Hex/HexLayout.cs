using System;

namespace Hexoria.Core.Hex
{
    /// <summary>A point on the board plane. Engine-free; the presentation layer maps it to world space.</summary>
    public readonly struct PlanePoint
    {
        public readonly float X;
        public readonly float Y;

        public PlanePoint(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    /// <summary>Converts between hex coordinates and plane positions. +Y is north (increasing R).</summary>
    public sealed class HexLayout
    {
        private static readonly float Sqrt3 = (float)Math.Sqrt(3.0);

        public HexLayout(float outerRadius)
        {
            if (!(outerRadius > 0f)) throw new ArgumentOutOfRangeException(nameof(outerRadius));
            OuterRadius = outerRadius;
        }

        /// <summary>Centre-to-corner distance, also the length of one side.</summary>
        public float OuterRadius { get; }

        public PlanePoint Center(HexCoord hex) =>
            new PlanePoint(OuterRadius * Sqrt3 * (hex.Q + hex.R * 0.5f), OuterRadius * 1.5f * hex.R);

        public PlanePoint Position(VertexCoord vertex)
        {
            PlanePoint c = Center(vertex.Hex);
            return new PlanePoint(c.X, c.Y + (vertex.Side == VertexSide.North ? OuterRadius : -OuterRadius));
        }

        public PlanePoint Midpoint(EdgeCoord edge)
        {
            PlanePoint a = Center(edge.Hex);
            PlanePoint b = Center(edge.OppositeHex);
            return new PlanePoint((a.X + b.X) * 0.5f, (a.Y + b.Y) * 0.5f);
        }

        /// <summary>The hex that contains a plane position (cube rounding).</summary>
        public HexCoord HexAt(float x, float y)
        {
            float r = y / (1.5f * OuterRadius);
            float q = x / (Sqrt3 * OuterRadius) - r * 0.5f;
            float s = -q - r;

            int rq = (int)Math.Round(q);
            int rr = (int)Math.Round(r);
            int rs = (int)Math.Round(s);
            float dq = Math.Abs(rq - q);
            float dr = Math.Abs(rr - r);
            float ds = Math.Abs(rs - s);

            if (dq > dr && dq > ds) rq = -rr - rs;
            else if (dr > ds) rr = -rq - rs;
            return new HexCoord(rq, rr);
        }
    }
}
