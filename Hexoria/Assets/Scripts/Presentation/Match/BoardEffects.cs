using System;
using System.Collections;
using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>
    /// Dust, sparks, smoke and fireworks. One particle system per kind lives in the scene and is told where to emit, so
    /// nothing is created during a match. All of it is local decoration.
    /// </summary>
    public sealed class BoardEffects : MonoBehaviour
    {
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private PieceView pieces;
        [SerializeField] private BoardView board;
        [SerializeField] private BoardAssembly assembly;
        [SerializeField] private BoardCamera rig;

        [Header("Particle systems of the scene")]
        [SerializeField] private ParticleSystem dust;
        [SerializeField] private ParticleSystem darkDust;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField] private ParticleSystem firework;
        [SerializeField] private ParticleSystem confetti;

        [Header("Chimneys")]
        [Tooltip("Top of the chimney, measured from the foot of the building.")]
        [SerializeField] private Vector3 settlementChimney = new Vector3(-0.06f, 0.245f, 0.068f);
        [Tooltip("Seconds between two puffs of the same house.")]
        [SerializeField, Min(0.2f)] private float puffEvery = 1.6f;

        [Header("Victory")]
        [SerializeField, Min(0)] private int fireworks = 12;
        [SerializeField, Min(0.05f)] private float fireworkEvery = 0.45f;
        [SerializeField] private Vector2 fireworkHeight = new Vector2(1.6f, 2.6f);

        private readonly List<(BuildingKind kind, Transform place)> _houses = new List<(BuildingKind, Transform)>();
        private float _puffTime;
        private int _puffed;
        private Coroutine _celebration;
        private bool _calm;

        /// <summary>For players who prefer less motion: no smoke, sparks or fireworks.</summary>
        public bool Calm
        {
            get => _calm;
            set
            {
                _calm = value;
                if (value) Clear();
            }
        }

        public bool Celebrating => _celebration != null;
        public event Action<Vector3> FireworkBurst;

        private void OnEnable()
        {
            assembly.Landed += OnPartLanded;
            pieces.Landed += OnPieceLanded;
            presenter.Restarted += OnRestarted;
            presenter.Presented += OnPresented;
        }

        private void OnDisable()
        {
            assembly.Landed -= OnPartLanded;
            pieces.Landed -= OnPieceLanded;
            presenter.Restarted -= OnRestarted;
            presenter.Presented -= OnPresented;
            _celebration = null;
        }

        private void Clear()
        {
            if (_celebration != null) StopCoroutine(_celebration);
            _celebration = null;
            foreach (ParticleSystem system in new[] { dust, darkDust, sparks, smoke, firework, confetti }) system.Clear();
        }

        private void OnRestarted()
        {
            Clear();
            CountHouses();
        }

        private void OnPartLanded(PartKind kind, Vector3 at)
        {
            if (kind == PartKind.Tile) Emit(dust, at + Vector3.up * 0.05f, 7, 0.85f);
        }

        private void OnPieceLanded(BuildTool piece, Vector3 at)
        {
            switch (piece)
            {
                case BuildTool.Road: Emit(dust, at, 5, 0.18f); break;
                case BuildTool.Settlement: Emit(dust, at, 9, 0.14f); break;
                case BuildTool.City:
                    Emit(dust, at, 14, 0.2f);
                    Emit(sparks, at + Vector3.up * 0.1f, 22, 0.16f);
                    break;
                case BuildTool.Raider: Emit(darkDust, at, 14, 0.12f); break;
            }
        }

        private void Emit(ParticleSystem system, Vector3 at, int count, float radius)
        {
            if (_calm) return;
            system.transform.position = at;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.radius = radius;
            system.Emit(count);
        }

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            CountHouses();
            foreach (MatchEvent e in events)
                if (e is MatchWon won && !_calm && !presenter.Instant && _celebration == null)
                    _celebration = StartCoroutine(Celebrate(won.Player));
        }

        /// <summary>Confetti in the winner's colour over their buildings, and fireworks around the island.</summary>
        private IEnumerator Celebrate(int winner)
        {
            rig.Recenter(); // the fireworks are all around the island
            Color color = pieces.Theme.Teams[winner].Color;
            ParticleSystem.MainModule main = confetti.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(0.96f, 0.92f, 0.82f));
            foreach (KeyValuePair<Core.Hex.VertexCoord, Building> building in session.State.Buildings)
                if (building.Value.Player == winner)
                    Emit(confetti, board.WorldPoint(building.Key, board.Theme.TileTop + 0.3f), 26, 0.12f);

            var places = new Vector3[Mathf.Max(1, fireworks)];
            board.Sea.Around(0.4f, places);
            for (int i = 0; i < fireworks; i++)
            {
                yield return new WaitForSeconds(fireworkEvery);
                // Steps of four around the coast, so two in a row are never side by side.
                Vector3 at = board.transform.TransformPoint(places[i * 4 % places.Length]);
                at.y = Mathf.Lerp(fireworkHeight.x, fireworkHeight.y, Mathf.Repeat(i * 0.618f, 1f));
                main = firework.main;
                main.startColor = i % 2 == 0 ? color : new Color(1f, 0.80f, 0.42f);
                Emit(firework, at, 95, 0.03f);
                FireworkBurst?.Invoke(at);
            }
            _celebration = null;
        }

        private void CountHouses()
        {
            _houses.Clear();
            foreach ((BuildingKind kind, Transform place) house in pieces.Buildings())
                if (house.kind == BuildingKind.Settlement) _houses.Add(house);
        }

        /// <summary>The houses take turns, so the smoke of a full board costs no more than a few puffs a second.</summary>
        private void Update()
        {
            if (_calm || _houses.Count == 0) return;
            _puffTime += Time.deltaTime * _houses.Count;
            if (_puffTime < puffEvery) return;
            _puffTime = 0f;
            Transform house = _houses[_puffed++ % _houses.Count].place;
            if (house) Emit(smoke, house.TransformPoint(settlementChimney), 1, 0.004f);
        }
    }
}
