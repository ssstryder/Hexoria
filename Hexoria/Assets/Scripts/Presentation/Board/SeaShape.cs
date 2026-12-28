using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>
    /// Where land ends and the sea begins, for one map. Pure geometry on the board plane, so it can be tested without a scene.
    /// The sea itself has no edge.
    /// </summary>
    public sealed class SeaShape
    {
        private readonly List<(Vector2 a, Vector2 b)> _coast = new List<(Vector2, Vector2)>();
        private readonly BoardTopology _topology;
        private readonly HexLayout _layout;

        public SeaShape(BoardTopology topology, HexLayout layout)
        {
            _topology = topology;
            _layout = layout;
            foreach (EdgeCoord e in topology.Edges)
                if (topology.IsCoastal(e)) _coast.Add((ToVector(layout.Position(e.Start)), ToVector(layout.Position(e.End))));

            Vector2 min = _coast[0].a, max = min;
            foreach ((Vector2 a, _) in _coast)
            {
                min = Vector2.Min(min, a);
                max = Vector2.Max(max, a);
            }
            Center = (min + max) / 2f;
            foreach ((Vector2 a, _) in _coast) Radius = Mathf.Max(Radius, Vector2.Distance(a, Center));
        }

        public Vector2 Center { get; }

        /// <summary>From the centre to the farthest corner of the land.</summary>
        public float Radius { get; }

        /// <summary>Distance to the nearest coast: positive at sea, negative on land.</summary>
        public float DistanceToCoast(Vector2 p)
        {
            float best = float.MaxValue;
            foreach ((Vector2 a, Vector2 b) in _coast)
            {
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, (a + ab * t - p).sqrMagnitude);
            }
            best = Mathf.Sqrt(best);
            return _topology.Contains(_layout.HexAt(p.x, p.y)) ? -best : best;
        }

        /// <summary>Fills a closed course around the land, never closer to it than the given distance.</summary>
        public void Around(float distance, Vector3[] course)
        {
            for (int i = 0; i < course.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / course.Length;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float near = 0f, far = Radius + distance;
                // Coming in from the open sea, stop at the first place that is too close.
                const int steps = 24;
                for (int s = 1; s <= steps; s++)
                {
                    float r = (Radius + distance) * (1f - (float)s / steps);
                    if (DistanceToCoast(Center + way * r) < distance)
                    {
                        near = r;
                        break;
                    }
                    far = r;
                }
                for (int k = 0; k < 12; k++)
                {
                    float middle = (near + far) / 2f;
                    if (DistanceToCoast(Center + way * middle) < distance) near = middle;
                    else far = middle;
                }
                Vector2 at = Center + way * far;
                course[i] = new Vector3(at.x, 0f, at.y);
            }
        }

        public static Vector2 ToVector(PlanePoint p) => new Vector2(p.X, p.Y);
    }
}
