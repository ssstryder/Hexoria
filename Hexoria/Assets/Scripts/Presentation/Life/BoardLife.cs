using System.Collections.Generic;
using Hexoria.Presentation.Board;
using UnityEngine;

namespace Hexoria.Presentation.Life
{
    /// <summary>
    /// Runs everything that moves by itself: the wind, the animals and machines that belong to the tiles, and the boats and
    /// gulls around the island. One clock and one update for all of it. Purely local: other players may see another sheep graze.
    /// </summary>
    public sealed class BoardLife : MonoBehaviour
    {
        [SerializeField] private BoardView view;

        [Header("Wind")]
        [SerializeField, Range(0f, 360f)] private float windDirection = 62f;
        [Tooltip("How far the tallest trees bend, in metres.")]
        [SerializeField, Range(0f, 0.2f)] private float windStrength = 0.075f;
        [SerializeField, Range(0f, 3f)] private float windSpeed = 1f;

        [Header("Sailing boats")]
        [SerializeField] private Floater boat;
        [SerializeField, Range(0, 8)] private int boats = 3;
        [Tooltip("From the coast. Clear of signs, rocks and the dice.")]
        [SerializeField, Min(0f)] private float boatDistance = 1.8f;

        [Header("Gulls")]
        [SerializeField] private Flyer gull;
        [SerializeField, Range(0, 12)] private int gulls = 5;
        [SerializeField] private Vector2 gullHeight = new Vector2(1.0f, 1.3f);
        [SerializeField] private Vector2 gullCircle = new Vector2(0.45f, 0.9f);

        private const int CoursePoints = 120;
        private static readonly int Wind = Shader.PropertyToID("_HexoriaWind");
        private static readonly int SeaTime = Shader.PropertyToID("_HexoriaSeaTime");

        private readonly List<LifePart> _parts = new List<LifePart>();
        private readonly List<Floater> _boats = new List<Floater>();
        private readonly List<Flyer> _gulls = new List<Flyer>();
        private double _time; // a float would grow coarse in a session of many hours

        private bool _calm;

        /// <summary>For players who prefer less motion: everything stands still, also the sea.</summary>
        public bool Calm
        {
            get => _calm;
            set
            {
                if (_calm == value) return;
                _calm = value;
                if (isActiveAndEnabled) Blow();
            }
        }

        public int PartCount => _parts.Count;

        private void OnEnable()
        {
            Blow();
            view.Rebuilt += Gather;
            if (view.Sea != null) Gather();
        }

        private void OnValidate()
        {
            if (Application.isPlaying && isActiveAndEnabled) Blow();
        }

        private void Blow()
        {
            float angle = windDirection * Mathf.Deg2Rad;
            Shader.SetGlobalVector(Wind, new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), _calm ? 0f : windStrength, windSpeed));
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(Wind, Vector4.zero);
            view.Rebuilt -= Gather;
        }

        private void Update()
        {
            if (_calm) return;
            _time += Time.deltaTime;
            Shader.SetGlobalFloat(SeaTime, (float)_time);
            foreach (LifePart part in _parts) part.Pose((float)_time);
        }

        /// <summary>Finds what the new board brought and sends out the boats and gulls.</summary>
        private void Gather()
        {
            _parts.Clear();
            view.GetComponentsInChildren(_parts);
            foreach (LifePart part in _parts)
            {
                Vector3 at = part.transform.position;
                part.Begin(Mathf.Repeat(Mathf.Sin(at.x * 12.99f + at.z * 78.23f) * 43758.547f, 1f));
            }
            SendBoats();
            SendGulls();
            foreach (LifePart part in _parts) part.Pose((float)_time);
        }

        private void SendBoats()
        {
            var course = new Vector3[CoursePoints];
            view.Sea.Around(boatDistance, course);
            for (int i = 0; i < course.Length; i++) course[i].y = view.Theme.SeaTop - 0.012f;
            for (int i = 0; i < boats; i++)
            {
                if (i == _boats.Count) _boats.Add(Instantiate(boat, view.transform.position, Quaternion.identity, transform));
                _boats[i].Sail(course, (i + 0.13f) / boats);
                _boats[i].Begin((i + 0.5f) / boats);
                _parts.Add(_boats[i]);
            }
        }

        private void SendGulls()
        {
            var places = new Vector3[Mathf.Max(1, gulls)];
            view.Sea.Around(0.5f, places);
            for (int i = 0; i < gulls; i++)
            {
                float share = (i + 0.5f) / gulls;
                if (i == _gulls.Count) _gulls.Add(Instantiate(gull, new GameObject("Gull").transform));
                Transform centre = _gulls[i].transform.parent;
                centre.SetParent(transform, false);
                centre.localPosition = places[i] + Vector3.up * Mathf.Lerp(gullHeight.x, gullHeight.y, Mathf.Repeat(share * 3.7f, 1f));
                _gulls[i].Circle(Mathf.Lerp(gullCircle.x, gullCircle.y, Mathf.Repeat(share * 2.3f, 1f)));
                _gulls[i].Begin(Mathf.Repeat(share * 5.3f, 1f));
                _parts.Add(_gulls[i]);
            }
        }
    }
}
