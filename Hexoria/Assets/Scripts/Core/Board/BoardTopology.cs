using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Board
{
    /// <summary>Which hexes, corners and edges exist on a board, and how they connect. Knows nothing about terrain.</summary>
    public sealed class BoardTopology
    {
        private readonly HashSet<HexCoord> _hexes;
        private readonly HashSet<VertexCoord> _vertices = new HashSet<VertexCoord>();
        private readonly HashSet<EdgeCoord> _edges = new HashSet<EdgeCoord>();

        public BoardTopology(IEnumerable<HexCoord> landHexes)
        {
            _hexes = new HashSet<HexCoord>(landHexes);
            if (_hexes.Count == 0) throw new ArgumentException("A board needs at least one hex.", nameof(landHexes));

            foreach (HexCoord hex in _hexes)
                for (int i = 0; i < HexCoord.DirectionCount; i++)
                {
                    _vertices.Add(hex.Corner(i));
                    _edges.Add(hex.Edge(i));
                }

            Hexes = Sorted(_hexes);
            Vertices = Sorted(_vertices);
            Edges = Sorted(_edges);
        }

        // Sorted, so iteration order never depends on hash-set internals.
        public IReadOnlyList<HexCoord> Hexes { get; }
        public IReadOnlyList<VertexCoord> Vertices { get; }
        public IReadOnlyList<EdgeCoord> Edges { get; }

        public bool Contains(HexCoord hex) => _hexes.Contains(hex);
        public bool Contains(VertexCoord vertex) => _vertices.Contains(vertex);
        public bool Contains(EdgeCoord edge) => _edges.Contains(edge);

        /// <summary>True when exactly one side of the edge is land.</summary>
        public bool IsCoastal(EdgeCoord edge) => _hexes.Contains(edge.Hex) != _hexes.Contains(edge.OppositeHex);

        public IEnumerable<HexCoord> LandNeighbors(HexCoord hex)
        {
            foreach (HexCoord n in hex.Neighbors()) if (_hexes.Contains(n)) yield return n;
        }

        public IEnumerable<VertexCoord> NeighborsOf(VertexCoord vertex)
        {
            foreach (EdgeCoord e in EdgesOf(vertex)) yield return e.OtherEnd(vertex);
        }

        public IEnumerable<EdgeCoord> EdgesOf(VertexCoord vertex)
        {
            foreach (EdgeCoord e in vertex.TouchingEdges()) if (_edges.Contains(e)) yield return e;
        }

        public IEnumerable<EdgeCoord> NeighborsOf(EdgeCoord edge)
        {
            foreach (EdgeCoord e in edge.AdjacentEdges()) if (_edges.Contains(e)) yield return e;
        }

        /// <summary>Sea hexes within the given number of steps from land, sorted.</summary>
        public IReadOnlyList<HexCoord> SurroundingSea(int width)
        {
            var sea = new HashSet<HexCoord>();
            var frontier = new List<HexCoord>(Hexes);
            for (int ring = 0; ring < width; ring++)
            {
                var next = new List<HexCoord>();
                foreach (HexCoord hex in frontier)
                    foreach (HexCoord n in hex.Neighbors())
                        if (!_hexes.Contains(n) && sea.Add(n)) next.Add(n);
                frontier = next;
            }
            return Sorted(sea);
        }

        /// <summary>
        /// Coastal edges as closed loops, each in walking order. One island gives one loop; lakes and extra islands add more.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<EdgeCoord>> Coastlines()
        {
            var remaining = new HashSet<EdgeCoord>();
            foreach (EdgeCoord e in Edges) if (IsCoastal(e)) remaining.Add(e);

            var loops = new List<IReadOnlyList<EdgeCoord>>();
            foreach (EdgeCoord first in Edges)
            {
                if (!remaining.Remove(first)) continue;
                var loop = new List<EdgeCoord> { first };
                VertexCoord at = first.End;
                while (at != first.Start)
                {
                    // A corner touches three hexes, so exactly zero or two of its edges are coastal: the walk never forks.
                    bool advanced = false;
                    foreach (EdgeCoord e in at.TouchingEdges())
                    {
                        if (!remaining.Remove(e)) continue;
                        loop.Add(e);
                        at = e.OtherEnd(at);
                        advanced = true;
                        break;
                    }
                    if (!advanced) throw new InvalidOperationException("Coastline is not closed.");
                }
                loops.Add(loop);
            }
            return loops;
        }

        private static IReadOnlyList<T> Sorted<T>(IEnumerable<T> source) where T : IComparable<T>
        {
            var list = new List<T>(source);
            list.Sort();
            return list;
        }
    }
}
