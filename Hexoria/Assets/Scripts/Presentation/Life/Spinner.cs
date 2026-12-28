using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>Turns about its forward axis, faster and slower with the wind: the sails of a windmill.</summary>
    public sealed class Spinner : LifePart
    {
        [SerializeField] private float degreesPerSecond = 48f;
        [Tooltip("How uneven the wind is.")]
        [SerializeField, Range(0f, 0.9f)] private float gusts = 0.45f;

        public override void Pose(float time)
        {
            const float pace = 0.5f; // the angle is the sum of the varying speed, so it never jumps or turns back
            float t = time + Offset * 40f;
            float angle = degreesPerSecond * (t - gusts / pace * Mathf.Cos(t * pace));
            transform.localRotation = HomeTurn * Quaternion.Euler(0f, 0f, angle % 360f);
        }
    }
}
