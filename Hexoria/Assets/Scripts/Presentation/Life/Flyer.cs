using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>A bird that circles, leaning into the turn, with bursts of wing beats between glides.</summary>
    public sealed class Flyer : LifePart
    {
        [SerializeField] private Transform leftWing;
        [SerializeField] private Transform rightWing;
        [SerializeField, Min(0.01f)] private float radius = 0.4f;
        [SerializeField, Min(0.01f)] private float speed = 0.3f;
        [Tooltip("How far it rises and sinks.")]
        [SerializeField, Min(0f)] private float climb = 0.05f;
        [SerializeField, Range(0f, 60f)] private float lean = 22f;
        [SerializeField, Min(0f)] private float beatsPerSecond = 3f;
        [SerializeField, Range(0f, 80f)] private float beatAngle = 38f;
        [Tooltip("Share of the time it beats its wings.")]
        [SerializeField, Range(0f, 1f)] private float effort = 0.5f;

        /// <summary>For birds that are not part of a tile.</summary>
        public void Circle(float newRadius) => radius = newRadius;

        public override void Pose(float time)
        {
            float t = time + Offset * 60f;
            float way = Offset > 0.5f ? 1f : -1f, angle = way * t * speed / radius;
            // The circle breathes and drifts, so that it never looks like a wheel.
            float r = radius * (1f + 0.14f * Mathf.Sin(t * 0.37f));
            var at = new Vector3(Mathf.Cos(angle) * r + 0.12f * radius * Mathf.Sin(t * 0.21f), climb * Mathf.Sin(t * 0.6f), Mathf.Sin(angle) * r);
            float heading = -angle * Mathf.Rad2Deg + (way > 0f ? 0f : 180f);
            transform.SetLocalPositionAndRotation(Home + at, Quaternion.Euler(0f, heading, way * lean));

            float beating = Mathf.Clamp01((Mathf.PerlinNoise(t * 0.45f, Offset * 50f) - (1f - effort)) * 5f + 0.5f);
            float wing = beating * beatAngle * Mathf.Sin(t * beatsPerSecond * 2f * Mathf.PI) + 7f;
            leftWing.localRotation = Quaternion.Euler(0f, 0f, -wing);
            rightWing.localRotation = Quaternion.Euler(0f, 0f, wing);
        }
    }
}
