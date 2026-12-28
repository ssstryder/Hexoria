using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>How a part of the board arrives.</summary>
    public enum PartKind
    {
        Beach,
        Reef,
        Tile,
        Number,
        Harbor,
        Sign
    }

    /// <summary>
    /// Shows the board being put together: the beach rises from the sea, tiles land from the middle outwards, then numbers
    /// and harbours follow. Only looks change. The map exists from the start, and the show can end at any moment.
    /// </summary>
    public sealed class BoardAssembly : MonoBehaviour
    {
        [Header("Start of each act, in seconds")]
        [SerializeField, Min(0f)] private float beachStart = 0.05f;
        [SerializeField, Min(0f)] private float tilesStart = 0.4f;
        [SerializeField, Min(0f)] private float harborsStart = 1.6f;

        [Header("Time from the first to the last of a kind")]
        [SerializeField, Min(0f)] private float tilesSpread = 1.15f;
        [SerializeField, Min(0f)] private float harborsSpread = 0.5f;

        [Header("Time each takes")]
        [SerializeField, Min(0.01f)] private float beachTime = 0.7f;
        [SerializeField, Min(0.01f)] private float tileTime = 0.55f;
        [SerializeField, Min(0.01f)] private float popTime = 0.35f;

        [SerializeField, Min(0f)] private float dropHeight = 2.6f;
        [SerializeField, Range(0f, 180f)] private float tilt = 55f;

        // A long frame, such as the one that built the map, must not swallow the beginning.
        private const float LongestStep = 0.05f;

        private const float Landing = 0.72f; // share of its time after which a falling tile touches the ground

        private struct Part
        {
            public Transform Transform;
            public PartKind Kind;
            public Vector3 Position;
            public Quaternion Rotation;
            public Vector3 TiltAxis;
            public float Start, Duration;
            public bool Landed, Done;
        }

        private readonly List<Part> _parts = new List<Part>();
        private float _time;
        private bool _instant;
        private int _skippedAt = -1;

        public bool Playing { get; private set; }

        /// <summary>A click has just ended the show. It must not do anything else, whoever hears of it first.</summary>
        public bool SkippedThisFrame => _skippedAt == Time.frameCount;

        /// <summary>The board stands: raised at the end of the show, also when it was cut short.</summary>
        public event Action Finished;

        /// <summary>A part touches the board, or a small one appears. Not raised for parts the end of the show puts in place.</summary>
        public event Action<PartKind, Vector3> Landed;

        /// <summary>For players who prefer less motion: boards appear at once.</summary>
        public bool Calm { get; set; }

        /// <summary>Boards appear at once. For tests and tools.</summary>
        public bool Instant
        {
            get => _instant;
            set
            {
                _instant = value;
                if (value) Finish();
            }
        }

        /// <summary>Forgets the previous board and puts its parts back, so they can be reused.</summary>
        public void Clear()
        {
            PutInPlace();
            _parts.Clear();
        }

        /// <param name="order">When it arrives among its kind, from 0 (first) to 1 (last).</param>
        public void Add(Transform part, PartKind kind, float order)
        {
            float start = 0f, duration = popTime;
            switch (kind)
            {
                case PartKind.Beach: start = beachStart; duration = beachTime; break;
                case PartKind.Reef: start = beachStart; break;
                case PartKind.Tile: start = tilesStart + order * tilesSpread; duration = tileTime; break;
                case PartKind.Number: start = tilesStart + order * tilesSpread + tileTime; break;
                case PartKind.Harbor: start = harborsStart + order * harborsSpread; break;
                case PartKind.Sign: start = harborsStart + order * harborsSpread + 0.15f; break;
            }
            Vector3 at = part.localPosition;
            _parts.Add(new Part
            {
                Transform = part, Kind = kind, Position = at, Rotation = part.localRotation, Start = start, Duration = duration,
                TiltAxis = Quaternion.Euler(0f, at.x * 97f + at.z * 61f, 0f) * Vector3.right
            });
        }

        public void Play()
        {
            _time = 0f;
            Playing = true;
            if (_instant || Calm || !isActiveAndEnabled) Finish();
            else Pose();
        }

        /// <summary>The player does not want to wait.</summary>
        public void Skip()
        {
            _skippedAt = Time.frameCount;
            Finish();
        }

        /// <summary>Everything jumps to its place.</summary>
        public void Finish()
        {
            if (!Playing) return;
            PutInPlace();
            Finished?.Invoke();
        }

        private void PutInPlace()
        {
            if (!Playing) return;
            Playing = false;
            for (int i = 0; i < _parts.Count; i++) Rest(i);
        }

        private void OnDisable() => Finish();

        private void Update()
        {
            if (!Playing) return;
            _time += Mathf.Min(Time.deltaTime, LongestStep);
            if (!Pose()) Finish();
        }

        /// <summary>False when nothing moves any more.</summary>
        private bool Pose()
        {
            bool moving = false;
            for (int i = 0; i < _parts.Count; i++)
            {
                Part part = _parts[i];
                if (part.Done) continue;
                float t = (_time - part.Start) / part.Duration;
                if (!part.Landed && t >= (part.Kind == PartKind.Tile ? Landing : 0f))
                {
                    part.Landed = true;
                    _parts[i] = part;
                    Landed?.Invoke(part.Kind, part.Transform.parent.TransformPoint(part.Position));
                }
                if (t >= 1f)
                {
                    Rest(i);
                    continue;
                }
                moving = true;
                GameObject go = part.Transform.gameObject;
                if (go.activeSelf != t > 0f) go.SetActive(t > 0f);
                if (t > 0f) Move(part, t);
            }
            return moving;
        }

        private void Rest(int index)
        {
            Part part = _parts[index];
            if (part.Done) return;
            part.Done = true;
            _parts[index] = part;
            if (!part.Transform) return; // the scene is closing
            part.Transform.localPosition = part.Position;
            part.Transform.localScale = Vector3.one;
            if (part.Kind == PartKind.Tile) part.Transform.localRotation = part.Rotation;
            part.Transform.gameObject.SetActive(true);
        }

        private void Move(in Part part, float t)
        {
            switch (part.Kind)
            {
                case PartKind.Beach:
                    part.Transform.localPosition = part.Position + Vector3.down * (0.13f * (1f - Mathf.SmoothStep(0f, 1f, t)));
                    break;
                case PartKind.Tile:
                {
                    // Falls with gravity and turns flat on the way, then one small bounce.
                    float fall = Mathf.Clamp01(t / Landing);
                    float height = t < Landing ? 1f - fall * fall : 0.035f * Mathf.Sin((t - Landing) / (1f - Landing) * Mathf.PI);
                    part.Transform.localPosition = part.Position + Vector3.up * (height * dropHeight);
                    part.Transform.localRotation = Quaternion.AngleAxis(tilt * (1f - Mathf.SmoothStep(0f, 1f, fall)), part.TiltAxis) * part.Rotation;
                    part.Transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(t / 0.4f));
                    break;
                }
                default: // pops up slightly too large and settles. Rotation is left alone: labels turn with the camera
                {
                    float back = t - 1f;
                    part.Transform.localScale = Vector3.one * Mathf.Max(0.01f, 1f + back * back * (2.7f * back + 1.7f));
                    break;
                }
            }
        }
    }
}
