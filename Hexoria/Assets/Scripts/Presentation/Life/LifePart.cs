using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>
    /// Something that moves on its own to make the island feel inhabited. Decoration only: it never touches the match, is not
    /// sent over the network, and has no collider. The pose depends on nothing but time, so it can be paused or cut at any point.
    /// </summary>
    public abstract class LifePart : MonoBehaviour
    {
        /// <summary>Where it stands on its tile. Set once, before the first pose.</summary>
        protected Vector3 Home { get; private set; }
        protected Quaternion HomeTurn { get; private set; }

        /// <summary>0 to 1, different for each place on the board, so that equal tiles do not move in step.</summary>
        protected float Offset { get; private set; }

        private bool _ready;

        /// <summary>Called whenever its tile takes a new place on the board.</summary>
        public void Begin(float offset)
        {
            if (!_ready)
            {
                Home = transform.localPosition;
                HomeTurn = transform.localRotation;
                _ready = true;
                Prepare();
            }
            Offset = offset;
        }

        protected virtual void Prepare() { }

        /// <param name="time">Seconds since the board appeared.</param>
        public abstract void Pose(float time);

        /// <summary>A fixed value from 0 to 1 for each number.</summary>
        protected static float Chance(float n) => Mathf.Repeat(Mathf.Sin(n * 12.9898f + 4.1f) * 43758.547f, 1f);
    }
}
