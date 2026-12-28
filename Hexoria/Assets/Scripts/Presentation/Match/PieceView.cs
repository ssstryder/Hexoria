using System;
using System.Collections;
using System.Collections.Generic;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>
    /// Keeps roads, buildings and the raider on the board equal to the match state. It compares instead of replaying events, so
    /// a match restored from a snapshot appears correctly too.
    /// </summary>
    public sealed class PieceView : MonoBehaviour
    {
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private BoardView board;
        [SerializeField] private MatchTheme theme;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float dropHeight = 0.7f;
        [SerializeField, Min(0.01f)] private float dropTime = 0.38f;
        [SerializeField, Min(0.01f)] private float raiderTime = 0.7f;
        [Tooltip("Where the raider stands, seen by the viewer, so the number stays readable.")]
        [SerializeField] private Vector2 raiderOffset = new Vector2(-0.25f, 0.19f);

        private readonly Dictionary<EdgeCoord, TeamPiece> _roads = new Dictionary<EdgeCoord, TeamPiece>();
        private readonly Dictionary<VertexCoord, (BuildingKind kind, TeamPiece piece)> _buildings =
            new Dictionary<VertexCoord, (BuildingKind, TeamPiece)>();
        private Transform _raider;
        private HexCoord _raiderHex;
        private Vector3 _raiderFrom;
        private float _raiderProgress = 1f;

        /// <summary>A piece touches the board after its fall. Not raised for pieces that appear at once.</summary>
        public event Action<BuildTool, Vector3> Landed;
        public event Action<Vector3> RaiderLeft;

        public MatchTheme Theme => theme;
        public int RoadCount => _roads.Count;
        public int BuildingCount => _buildings.Count;
        public HexCoord RaiderHex => _raiderHex;

        /// <summary>Every building on the board, for effects that belong to buildings.</summary>
        public IEnumerable<(BuildingKind kind, Transform place)> Buildings()
        {
            foreach (var entry in _buildings.Values) yield return (entry.kind, entry.piece.transform);
        }

        public bool TryGetBuilding(VertexCoord vertex, out TeamPiece piece)
        {
            bool found = _buildings.TryGetValue(vertex, out var entry);
            piece = entry.piece;
            return found;
        }

        private void OnEnable()
        {
            presenter.Restarted += Restart;
            presenter.Presented += OnPresented;
        }

        private void OnDisable()
        {
            presenter.Restarted -= Restart;
            presenter.Presented -= OnPresented;
        }

        public static Quaternion RoadRotation(BoardView board, EdgeCoord edge)
        {
            Vector3 along = board.WorldPoint(edge.End, 0f) - board.WorldPoint(edge.Start, 0f);
            return Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up); // the model lies along X
        }

        private void Restart()
        {
            StopAllCoroutines();
            foreach (TeamPiece road in _roads.Values) Destroy(road.gameObject);
            foreach (var building in _buildings.Values) Destroy(building.piece.gameObject);
            _roads.Clear();
            _buildings.Clear();
            if (_raider) Destroy(_raider.gameObject);
            _raider = null;
            if (session.IsRunning) Sync(false);
        }

        private void OnPresented(IReadOnlyList<MatchEvent> _) => Sync(!presenter.Instant);

        private void Sync(bool animate)
        {
            if (!session.IsRunning) return;
            MatchState state = session.State;
            float ground = board.Theme.TileTop;
            foreach (KeyValuePair<EdgeCoord, int> road in state.Roads)
                if (!_roads.ContainsKey(road.Key))
                    _roads.Add(road.Key, Spawn(BuildTool.Road, theme.Road, road.Value, board.WorldPoint(road.Key, ground), RoadRotation(board, road.Key), animate));

            foreach (KeyValuePair<VertexCoord, Building> building in state.Buildings)
            {
                bool exists = _buildings.TryGetValue(building.Key, out var shown);
                if (exists && shown.kind == building.Value.Kind) continue;
                if (exists) Destroy(shown.piece.gameObject);
                GameObject prefab = building.Value.Kind == BuildingKind.City ? theme.City : theme.Settlement;
                TeamPiece piece = Spawn(building.Value.Kind == BuildingKind.City ? BuildTool.City : BuildTool.Settlement, prefab, building.Value.Player, board.WorldPoint(building.Key, ground), Quaternion.identity, animate);
                _buildings[building.Key] = (building.Value.Kind, piece);
            }

            if (!_raider)
            {
                _raider = Instantiate(theme.Raider, transform).transform;
                _raiderHex = state.Raider;
                _raiderProgress = 1f;
            }
            else if (_raiderHex != state.Raider)
            {
                _raiderFrom = _raider.position;
                _raiderHex = state.Raider;
                _raiderProgress = animate ? 0f : 1f;
                if (animate) RaiderLeft?.Invoke(_raiderFrom);
            }
        }

        private TeamPiece Spawn(BuildTool kind, GameObject prefab, int player, Vector3 position, Quaternion rotation, bool animate)
        {
            var piece = Instantiate(prefab, position, rotation, transform).GetComponent<TeamPiece>();
            piece.SetTeam(theme.Teams[player].Material);
            if (animate) StartCoroutine(Drop(kind, piece.transform, position));
            return piece;
        }

        private IEnumerator Drop(BuildTool kind, Transform piece, Vector3 target)
        {
            bool landed = false;
            for (float t = 0f; t < 1f; t += Time.deltaTime / dropTime)
            {
                if (!piece) yield break; // replaced by a city while still falling
                if (!landed && t >= 0.7f)
                {
                    landed = true;
                    Landed?.Invoke(kind, target);
                }
                // Falls with gravity for most of the time, then settles with a small bounce.
                float height = t < 0.7f ? 1f - t * t / 0.49f : 0.09f * Mathf.Sin((t - 0.7f) / 0.3f * Mathf.PI);
                piece.position = target + Vector3.up * (height * dropHeight);
                yield return null;
            }
            if (!piece) yield break;
            piece.position = target;
            if (!landed) Landed?.Invoke(kind, target); // one long frame can hold the whole fall
        }

        private void LateUpdate()
        {
            if (!_raider) return;
            _raider.gameObject.SetActive(!board.Assembly.Playing); // its tile may still be falling
            Quaternion turn = Quaternion.Euler(0f, board.LabelYaw, 0f);
            Vector3 target = board.WorldCenter(_raiderHex, board.Theme.TileTop) + turn * new Vector3(raiderOffset.x, 0f, raiderOffset.y);
            bool moving = _raiderProgress < 1f;
            _raiderProgress = Mathf.Min(1f, _raiderProgress + Time.deltaTime / raiderTime);
            if (moving && _raiderProgress >= 1f) Landed?.Invoke(BuildTool.Raider, target);
            float k = Mathf.SmoothStep(0f, 1f, _raiderProgress);
            Vector3 position = _raiderProgress < 1f ? Vector3.Lerp(_raiderFrom, target, k) + Vector3.up * (0.9f * Mathf.Sin(k * Mathf.PI)) : target;
            _raider.SetPositionAndRotation(position, turn);
        }
    }
}
