using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using NUnit.Framework;

namespace Hexoria.Tests
{
    public class BoardTopologyTests
    {
        private static BoardTopology Classic() => new BoardTopology(TestMaps.Settings().LandHexes());

        [Test]
        public void SingleHex_HasSixCornersAndSixCoastalEdges()
        {
            var t = new BoardTopology(new[] { HexCoord.Zero });
            Assert.That(t.Vertices.Count, Is.EqualTo(6));
            Assert.That(t.Edges.Count, Is.EqualTo(6));
            Assert.That(t.Edges.All(t.IsCoastal), Is.True);
            Assert.That(t.Vertices.All(v => t.NeighborsOf(v).Count() == 2), Is.True);
        }

        [Test]
        public void NineteenHexes_Give54CornersAnd72Edges()
        {
            BoardTopology t = Classic();
            Assert.That(t.Hexes.Count, Is.EqualTo(19));
            Assert.That(t.Vertices.Count, Is.EqualTo(54));
            Assert.That(t.Edges.Count, Is.EqualTo(72));
            Assert.That(t.Vertices.Count - t.Edges.Count + t.Hexes.Count, Is.EqualTo(1), "Euler characteristic");
        }

        [Test]
        public void Coastline_IsOneClosedWalk()
        {
            BoardTopology t = Classic();
            IReadOnlyList<IReadOnlyList<EdgeCoord>> loops = t.Coastlines();
            Assert.That(loops.Count, Is.EqualTo(1));
            Assert.That(loops[0].Count, Is.EqualTo(30));
            for (int i = 0; i < loops[0].Count; i++)
                Assert.That(t.NeighborsOf(loops[0][i]), Does.Contain(loops[0][(i + 1) % loops[0].Count]));
        }

        [Test]
        public void Coastlines_SeparateLakesAndIslands()
        {
            HexCoord[] ringAroundLake = HexCoord.Zero.Neighbors().ToArray();
            var island = new HexCoord(5, 0);
            var t = new BoardTopology(ringAroundLake.Append(island));
            int[] lengths = t.Coastlines().Select(l => l.Count).OrderBy(x => x).ToArray();
            Assert.That(lengths, Is.EqualTo(new[] { 6, 6, 18 }));
        }

        [Test]
        public void SurroundingSea_IsTheRingOutsideTheLand()
        {
            BoardTopology t = Classic();
            Assert.That(t.SurroundingSea(1).Count, Is.EqualTo(18));
            Assert.That(t.SurroundingSea(2).Count, Is.EqualTo(18 + 24));
            Assert.That(t.SurroundingSea(2).Any(t.Contains), Is.False);
        }

        [Test]
        public void VertexNeighbors_AreMutual()
        {
            BoardTopology t = Classic();
            foreach (VertexCoord v in t.Vertices)
                foreach (VertexCoord n in t.NeighborsOf(v))
                    Assert.That(t.NeighborsOf(n), Does.Contain(v));
        }
    }
}
