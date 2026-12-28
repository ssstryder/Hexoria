using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>Moves slowly around its place and swells a little: a cloud caught on a peak.</summary>
    public sealed class Drifter : LifePart
    {
        [SerializeField, Min(0.001f)] private float radius = 0.1f;
        [SerializeField, Min(0f)] private float speed = 0.03f;
        [SerializeField, Range(0f, 0.3f)] private float swell = 0.07f;

        private Vector3 _size;

        protected override void Prepare() => _size = transform.localScale;

        public override void Pose(float time)
        {
            float t = time * speed / radius + Offset * 20f;
            transform.localPosition = Home + new Vector3(radius * Mathf.Cos(t), 0.12f * radius * Mathf.Sin(t * 1.7f), 0.6f * radius * Mathf.Sin(t));
            transform.localScale = _size * (1f + swell * Mathf.Sin(t * 1.3f));
        }
    }
}
