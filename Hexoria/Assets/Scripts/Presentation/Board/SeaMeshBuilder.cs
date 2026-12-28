using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hexoria.Presentation.Board
{
    /// <summary>
    /// Builds the sea and the beach for one map. They depend on the outline of the land, so they cannot be ready-made models.
    /// The beach is flat-shaded and coloured from the shared palette texture, like everything made in Blender.
    /// </summary>
    public sealed class SeaMeshBuilder
    {
        private const int StepsPerSide = 9;
        private const float NarrowestBeach = 0.6f, MeanWidth = (1f + NarrowestBeach) / 2f;

        private readonly BoardTheme _theme;
        private readonly SeaSettings _sea;
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public SeaMeshBuilder(BoardTheme theme)
        {
            _theme = theme;
            _sea = theme.Sea;
        }

        /// <summary>
        /// Water in every direction, much farther than the camera can see. Rings of triangles around the island: equal facets
        /// near the coast, then larger and larger ones. Neighbouring rings share their points, so waves can never open a gap.
        /// The shader moves the points; it needs the distance to the water line and the size of the facets, both in the UVs.
        /// </summary>
        public void BuildWater(Mesh mesh, SeaShape shape)
        {
            float detail = _sea.WaterDetail;
            // A ring is a hexagon; its sides are nearer to the middle than its corners.
            int fine = Mathf.CeilToInt((shape.Radius + _sea.FineWater) / (detail * 0.866f));
            Water(shape, shape.Center, 1f);
            int inside = 0, count = 1;
            float radius = 0f, step = detail;
            for (int ring = 1; radius < _sea.Extent; ring++)
            {
                int sides = Mathf.Min(ring, fine), first = _vertices.Count;
                if (ring > fine) step *= _sea.WaterGrowth;
                radius += step;
                for (int side = 0; side < 6; side++)
                {
                    Vector2 from = shape.Center + Direction(side) * radius, to = shape.Center + Direction(side + 1) * radius;
                    for (int k = 0; k < sides; k++) Water(shape, Vector2.Lerp(from, to, (float)k / sides), Mathf.Max(1f, step / detail));
                }
                Join(inside, count, first, 6 * sides, sides);
                inside = first;
                count = 6 * sides;
            }
            mesh.Clear();
            mesh.indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            Forget();
        }

        private static Vector2 Direction(int corner) => new Vector2(Mathf.Cos(corner * Mathf.PI / 3f), Mathf.Sin(corner * Mathf.PI / 3f));

        private void Water(SeaShape shape, Vector2 p, float size)
        {
            _vertices.Add(At(p, _theme.SeaTop));
            // Far out only "far" matters, and measuring against every piece of coast is slow.
            float middle = Vector2.Distance(p, shape.Center);
            float coast = middle > shape.Radius + 2f ? middle - shape.Radius : shape.DistanceToCoast(p);
            _uvs.Add(new Vector2(coast - _sea.BeachWidth * MeanWidth, size));
        }

        /// <summary>Fills the gap between two rings. The outer one has one more point per side, or as many when facets grow.</summary>
        private void Join(int inner, int innerCount, int outer, int outerCount, int sides)
        {
            bool same = innerCount == outerCount;
            for (int side = 0; side < 6; side++)
                for (int k = 0; k < sides; k++)
                {
                    int insideSides = same ? sides : sides - 1;
                    int a = outer + side * sides + k, b = outer + (side * sides + k + 1) % outerCount;
                    int c = inner + (side * insideSides + k) % innerCount, d = inner + (side * insideSides + k + 1) % innerCount;
                    // Clockwise from above, as Unity wants it.
                    Face(a, c, b);
                    if (same || k < sides - 1) Face(b, c, d);
                }
        }

        private void Face(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>The bed of sand the tiles stand on, sloping into the sea all around with a line of foam.</summary>
        public void BuildBeach(Mesh mesh, BoardTopology topology, HexLayout layout)
        {
            float top = _sea.BeachTop, water = _theme.SeaTop;
            foreach (HexCoord hex in topology.Hexes) // hidden under the tiles, except while the board is being built
            {
                Vector2 middle = SeaShape.ToVector(layout.Center(hex));
                for (int i = 0; i < 6; i++)
                {
                    Vector2 a = middle + Spoke(i) * layout.OuterRadius, b = middle + Spoke(i + 1) * layout.OuterRadius;
                    Triangle(At(middle, top), At(a, top), At(b, top), _sea.SandColor, 0.95f, 0.8f, 0.8f);
                }
            }
            foreach (IReadOnlyList<EdgeCoord> loop in topology.Coastlines())
                foreach (EdgeCoord edge in loop)
                {
                    Vector2 a = SeaShape.ToVector(layout.Position(edge.Start)), b = SeaShape.ToVector(layout.Position(edge.End));
                    Vector2 outA = Corner(topology, layout, edge, edge.Start), outB = Corner(topology, layout, edge, edge.End);
                    Vector2 out0 = Outward(topology, layout, edge), along = b - a;
                    bool turned = along.x * out0.y - along.y * out0.x < 0f; // keeps every face pointing up
                    for (int i = 0; i < StepsPerSide; i++)
                    {
                        float t0 = (float)i / StepsPerSide, t1 = (i + 1f) / StepsPerSide;
                        Strip(Vector2.Lerp(a, b, t0), Direction(outA, out0, outB, t0), Vector2.Lerp(a, b, t1), Direction(outA, out0, outB, t1),
                            top, water, turned);
                    }
                }
            Finish(mesh);
        }

        private void Strip(Vector2 p0, Vector2 out0, Vector2 p1, Vector2 out1, float top, float water, bool turned)
        {
            float w0 = Width(p0), w1 = Width(p1), foam0 = Foam(p0), foam1 = Foam(p1);
            void Band(float from0, float from1, float to0, float to1, float fromHeight, float toHeight, PaletteColor color, float light0, float light1)
            {
                Vector3 a = At(p0 + out0 * from0, fromHeight), b = At(p1 + out1 * from1, fromHeight);
                Vector3 c = At(p1 + out1 * to1, toHeight), d = At(p0 + out0 * to0, toHeight);
                if (turned) Quad(b, a, d, c, color, light0, light1);
                else Quad(a, b, c, d, color, light0, light1);
            }
            Band(0f, 0f, w0 * 0.55f, w1 * 0.55f, top, top, _sea.SandColor, 0.95f, 0.85f);
            Band(w0 * 0.55f, w1 * 0.55f, w0, w1, top, water - 0.004f, _sea.SandColor, 0.85f, 0.45f);
            Band(w0 * 0.9f, w1 * 0.9f, w0 + foam0, w1 + foam1, water + 0.008f, water + 0.004f, _sea.FoamColor, 0.9f, 0.35f);
        }

        private static Vector2 Spoke(int i) => new Vector2(Mathf.Cos((30f + 60f * i) * Mathf.Deg2Rad), Mathf.Sin((30f + 60f * i) * Mathf.Deg2Rad));

        private float Width(Vector2 p) => _sea.BeachWidth * Mathf.Lerp(NarrowestBeach, 1f, Mathf.PerlinNoise(p.x * 3.3f + 20f, p.y * 3.3f + 20f));
        private static float Foam(Vector2 p) => Mathf.Lerp(0.015f, 0.07f, Mathf.PerlinNoise(p.x * 6f + 60f, p.y * 6f + 60f));

        private static Vector2 Direction(Vector2 start, Vector2 middle, Vector2 end, float t) =>
            t < 0.5f ? Vector2.Lerp(start, middle, t * 2f) : Vector2.Lerp(middle, end, t * 2f - 1f);

        private static Vector2 Outward(BoardTopology topology, HexLayout layout, EdgeCoord edge)
        {
            Vector2 a = SeaShape.ToVector(layout.Center(edge.Hex)), b = SeaShape.ToVector(layout.Center(edge.OppositeHex));
            return (topology.Contains(edge.Hex) ? b - a : a - b).normalized;
        }

        /// <summary>Where the two coastal sides at a corner meet when both move outward by one unit.</summary>
        private static Vector2 Corner(BoardTopology topology, HexLayout layout, EdgeCoord edge, VertexCoord at)
        {
            Vector2 mine = Outward(topology, layout, edge);
            foreach (EdgeCoord other in at.TouchingEdges())
            {
                if (other == edge || !topology.IsCoastal(other)) continue;
                Vector2 next = Outward(topology, layout, other);
                return (mine + next) / (1f + Vector2.Dot(mine, next));
            }
            return mine;
        }

        // --- mesh ----------------------------------------------------------------------------------------------------

        private static Vector3 At(Vector2 p, float height) => new Vector3(p.x, height, p.y);

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, PaletteColor color, float near, float far)
        {
            Triangle(a, b, c, color, near, near, far);
            Triangle(a, c, d, color, near, far, far);
        }

        /// <summary>Corners counter-clockwise as seen from outside, as in Blender. Unity wants them the other way round.</summary>
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, PaletteColor color, float lightA, float lightB, float lightC)
        {
            int first = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(c);
            _vertices.Add(b);
            _uvs.Add(_sea.Uv(color, lightA));
            _uvs.Add(_sea.Uv(color, lightC));
            _uvs.Add(_sea.Uv(color, lightB));
            for (int i = 0; i < 3; i++) _triangles.Add(first + i);
        }

        private void Finish(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateNormals(); // no vertex is shared, so faces stay flat
            mesh.RecalculateBounds();
            Forget();
        }

        private void Forget()
        {
            _vertices.Clear();
            _uvs.Clear();
            _triangles.Clear();
        }
    }
}
