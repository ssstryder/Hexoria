using System.Collections.Generic;
using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>A boat. It rocks on the waves, moored where it is or sailing round a course.</summary>
    public sealed class Floater : LifePart
    {
        [SerializeField, Min(0f)] private float heave = 0.008f;
        [SerializeField, Range(0f, 20f)] private float roll = 5f;
        [SerializeField, Range(0f, 20f)] private float pitch = 3f;
        [SerializeField, Min(0f)] private float speed;

        private IReadOnlyList<Vector3> _course; // in the space of the parent; about evenly spaced, so the speed varies a little
        private float _length, _start;

        /// <param name="start">Where on the round it sets off, from 0 to 1.</param>
        public void Sail(IReadOnlyList<Vector3> course, float start)
        {
            _course = course;
            _start = start;
            _length = 0f;
            for (int i = 0; i < course.Count; i++) _length += Vector3.Distance(course[i], course[(i + 1) % course.Count]);
        }

        public override void Pose(float time)
        {
            float t = time + Offset * 30f;
            Vector3 at = Home;
            Quaternion turn = HomeTurn;
            if (_course != null)
            {
                float place = Mathf.Repeat(_start + time * speed / _length, 1f) * _course.Count;
                at = Along(place);
                turn = Quaternion.LookRotation(Along(place + 1.5f) - Along(place - 0.5f), Vector3.up);
            }
            at.y += heave * Mathf.Sin(t * 1.15f);
            turn *= Quaternion.Euler(pitch * Mathf.Sin(t * 0.93f + 1f), 0f, roll * Mathf.Sin(t * 0.71f));
            transform.SetLocalPositionAndRotation(at, turn);
        }

        private Vector3 Along(float place)
        {
            int count = _course.Count, i = Mathf.FloorToInt(place);
            return Vector3.Lerp(_course[(i % count + count) % count], _course[((i + 1) % count + count) % count], place - i);
        }
    }
}
