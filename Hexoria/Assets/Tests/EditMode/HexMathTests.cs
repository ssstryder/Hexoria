using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Hex;
using NUnit.Framework;

namespace Hexoria.Tests
{
    public class HexMathTests
    {
        private const float Tolerance = 1e-4f;
        private static readonly HexLayout Layout = new HexLayout(1f);

        private static IEnumerable<HexCoord> Area(int radius)
        {
            for (int q = -radius; q <= radius; q++)
                for (int r = -radius; r <= radius; r++)
                {
                    var hex = new HexCoord(q, r);
                    if (hex.DistanceTo(HexCoord.Zero) <= radius) yield return hex;
                }
        }

        private static float Distance(PlanePoint a, PlanePoint b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        [Test]
        public void Neighbors_AreSixDistinctHexesOneStepAway()
        {
            var hex = new HexCoord(3, -2);
            HexCoord[] n = hex.Neighbors().ToArray();
            Assert.That(n.Distinct().Count(), Is.EqualTo(6));
            Assert.That(n.All(x => x.DistanceTo(hex) == 1), Is.True);
        }

        [Test]
        public void Directions_RunCounterClockwiseFromEast()
        {
            for (int d = 0; d < 6; d++)
            {
                PlanePoint p = Layout.Center(HexCoord.Direction(d));
                double angle = (Math.Atan2(p.Y, p.X) * 180 / Math.PI + 360) % 360;
                Assert.That(angle, Is.EqualTo(d * 60).Within(0.01));
            }
        }

        [Test]
        public void OppositeDirections_Cancel()
        {
            for (int d = 0; d < 6; d++)
                Assert.That(HexCoord.Direction(d) + HexCoord.Direction(d + 3), Is.EqualTo(HexCoord.Zero));
        }

        [TestCase(0, 0, 3, 0, 3)]
        [TestCase(0, 0, 2, -2, 2)]
        [TestCase(-1, 2, 2, -3, 5)]
        public void Distance_CountsSteps(int q1, int r1, int q2, int r2, int expected) =>
            Assert.That(new HexCoord(q1, r1).DistanceTo(new HexCoord(q2, r2)), Is.EqualTo(expected));

        // The geometry is the oracle: canonical ids must land where the hexagon really has its corners.
        [Test]
        public void Corners_SitAtTheirGeometricPositions()
        {
            foreach (HexCoord hex in Area(2))
                for (int i = 0; i < 6; i++)
                {
                    PlanePoint c = Layout.Center(hex);
                    double a = (30 + 60 * i) * Math.PI / 180;
                    var expected = new PlanePoint(c.X + (float)Math.Cos(a), c.Y + (float)Math.Sin(a));
                    Assert.That(Distance(Layout.Position(hex.Corner(i)), expected), Is.LessThan(Tolerance), $"{hex} corner {i}");
                }
        }

        [Test]
        public void Vertex_NeighborsHexesAndEdges_MatchGeometry()
        {
            foreach (HexCoord hex in Area(2))
                foreach (VertexSide side in new[] { VertexSide.North, VertexSide.South })
                {
                    var v = new VertexCoord(hex, side);
                    PlanePoint p = Layout.Position(v);
                    Assert.That(v.AdjacentVertices().Distinct().Count(), Is.EqualTo(3));
                    foreach (VertexCoord n in v.AdjacentVertices())
                        Assert.That(Distance(p, Layout.Position(n)), Is.EqualTo(1f).Within(Tolerance));
                    Assert.That(v.TouchingHexes().Distinct().Count(), Is.EqualTo(3));
                    foreach (HexCoord h in v.TouchingHexes())
                        Assert.That(Distance(p, Layout.Center(h)), Is.EqualTo(1f).Within(Tolerance));
                    Assert.That(v.TouchingEdges().Distinct().Count(), Is.EqualTo(3));
                    foreach (EdgeCoord e in v.TouchingEdges())
                    {
                        Assert.That(e.Touches(v), Is.True);
                        Assert.That(v.AdjacentVertices(), Does.Contain(e.OtherEnd(v)));
                    }
                }
        }

        [Test]
        public void Edge_IsTheSameSeenFromBothSides()
        {
            foreach (HexCoord hex in Area(2))
                for (int d = 0; d < 6; d++)
                    Assert.That(hex.Edge(d), Is.EqualTo(hex.Neighbor(d).Edge(d + 3)));
        }

        [Test]
        public void Edge_MidpointIsHalfwayBetweenItsEnds()
        {
            foreach (HexCoord hex in Area(1))
                for (int d = 0; d < 6; d++)
                {
                    EdgeCoord e = hex.Edge(d);
                    PlanePoint a = Layout.Position(e.Start), b = Layout.Position(e.End);
                    var mid = new PlanePoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
                    Assert.That(Distance(mid, Layout.Midpoint(e)), Is.LessThan(Tolerance));
                    Assert.That(e.AdjacentEdges().Distinct().Count(), Is.EqualTo(4));
                }
        }

        [Test]
        public void HexAt_RoundTripsCentersAndPicksTheNearestHex()
        {
            HexCoord[] area = Area(4).ToArray();
            foreach (HexCoord hex in area)
            {
                PlanePoint c = Layout.Center(hex);
                Assert.That(Layout.HexAt(c.X, c.Y), Is.EqualTo(hex));
            }

            var random = new Random(7);
            for (int i = 0; i < 5000; i++)
            {
                float x = (float)(random.NextDouble() * 6 - 3), y = (float)(random.NextDouble() * 6 - 3);
                var point = new PlanePoint(x, y);
                float nearest = area.Min(h => Distance(point, Layout.Center(h)));
                Assert.That(Distance(point, Layout.Center(Layout.HexAt(x, y))), Is.EqualTo(nearest).Within(Tolerance));
            }
        }
    }
}
