using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Input;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    public enum BuildTool
    {
        None,
        Road,
        Settlement,
        City,
        Raider
    }

    /// <summary>
    /// Shows where the current player may place a piece, previews it under the pointer and submits the click. Legal places come
    /// from <see cref="Placement"/>, the same code the engine checks with.
    /// </summary>
    public sealed class PlacementController : MonoBehaviour
    {
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private PieceView pieces;
        [SerializeField] private BoardView board;
        [SerializeField] private TileSelector selector;
        [SerializeField] private BoardInput input;
        [SerializeField] private Camera worldCamera;
        [Tooltip("How close the pointer must be to a place, in hex sizes.")]
        [SerializeField, Range(0.05f, 0.5f)] private float reach = 0.3f;
        [SerializeField] private float markerLift = 0.012f;
        [SerializeField] private float ghostLift = 0.1f;

        private struct Site
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public MatchCommand Command;
            public MeshRenderer Marker;
        }

        private readonly List<Site> _sites = new List<Site>();
        private readonly Dictionary<GameObject, List<MeshRenderer>> _markers = new Dictionary<GameObject, List<MeshRenderer>>();
        private readonly Dictionary<GameObject, TeamPiece> _ghosts = new Dictionary<GameObject, TeamPiece>();
        private int _hovered = -1;
        private bool _locked;

        public BuildTool Tool { get; private set; }
        public int SiteCount => _sites.Count;
        public event Action ToolChanged;

        /// <summary>The raider can rob several players on this tile, so the player has to choose.</summary>
        public event Action<HexCoord, IReadOnlyList<int>> VictimNeeded;

        /// <summary>Set by the interface while a dialog or a change of player is in front of the board.</summary>
        public bool Locked
        {
            get => _locked;
            set
            {
                if (_locked == value) return;
                _locked = value;
                if (this && isActiveAndEnabled) Refresh(); // when the scene closes, this may already be gone
            }
        }

        private void OnEnable()
        {
            presenter.Restarted += Refresh;
            presenter.Presented += OnPresented;
            presenter.BusyChanged += Refresh;
            input.Clicked += OnClicked;
        }

        private void OnDisable()
        {
            presenter.Restarted -= Refresh;
            presenter.Presented -= OnPresented;
            presenter.BusyChanged -= Refresh;
            input.Clicked -= OnClicked;
        }

        private void OnPresented(IReadOnlyList<MatchEvent> _) => Refresh();

        /// <summary>Picks a tool, or puts it away when it is already in hand. Forced placements cannot be put away.</summary>
        public void Choose(BuildTool tool) => SetTool(Tool == tool ? BuildTool.None : tool);

        public bool CanUse(BuildTool tool)
        {
            if (!session.IsRunning || presenter.Busy) return false;
            MatchState s = session.State;
            if (session.LocalSeat != MatchSession.SharedScreen && session.LocalSeat != s.CurrentPlayer) return false; // someone else's turn
            PlayerState me = s.Players[s.CurrentPlayer];
            if (s.Phase == MatchPhase.Roll && s.FreeRoads > 0) return tool == BuildTool.Road && Placement.LegalRoads(s, me.Index).Count > 0;
            if (s.Phase != MatchPhase.Main) return tool == Forced();
            switch (tool)
            {
                case BuildTool.Road:
                    return me.RoadsLeft > 0 && (s.FreeRoads > 0 || me.Hand.Covers(s.Rules.RoadCost)) && Placement.LegalRoads(s, me.Index).Count > 0;
                case BuildTool.Settlement:
                    return me.SettlementsLeft > 0 && me.Hand.Covers(s.Rules.SettlementCost) && Placement.LegalSettlements(s, me.Index).Count > 0;
                case BuildTool.City:
                    return me.CitiesLeft > 0 && me.Hand.Covers(s.Rules.CityCost) && Placement.LegalCities(s, me.Index).Count > 0;
                default: return false;
            }
        }

        private BuildTool Forced()
        {
            if (!session.IsRunning) return BuildTool.None;
            switch (session.State.Phase)
            {
                case MatchPhase.SetupSettlement: return BuildTool.Settlement;
                case MatchPhase.SetupRoad: return BuildTool.Road;
                case MatchPhase.MoveRaider: return BuildTool.Raider;
                default: return BuildTool.None;
            }
        }

        /// <summary>The tool to fall back on: free roads come to hand by themselves, but other building stays possible.</summary>
        private BuildTool Default() => session.IsRunning && (session.State.Phase is MatchPhase.Main or MatchPhase.Roll) && session.State.FreeRoads > 0
            ? BuildTool.Road
            : BuildTool.None;

        /// <summary>Whether choosing this tool would change anything. A tool that would come straight back cannot be put away.</summary>
        public bool CanChoose(BuildTool tool) => CanUse(tool) && !(Tool == tool && tool == Default());

        private void Refresh() => SetTool(Tool);

        private void SetTool(BuildTool tool)
        {
            BuildTool forced = Forced();
            BuildTool next = forced != BuildTool.None ? forced : tool;
            if (!CanUse(next)) next = Default();
            if (_locked || presenter.Busy || !CanUse(next)) next = BuildTool.None;
            bool changed = next != Tool;
            Tool = next;
            selector.ClicksSelect = Tool == BuildTool.None;
            if (Tool != BuildTool.None) selector.Select(null);
            ShowSites();
            if (changed) ToolChanged?.Invoke();
        }

        private void ShowSites()
        {
            Hover(-1);
            _sites.Clear();
            foreach (List<MeshRenderer> list in _markers.Values) foreach (MeshRenderer marker in list)
                if (marker) marker.gameObject.SetActive(false); // they may go first when the game quits
            if (!board || Tool == BuildTool.None || Tool == BuildTool.Raider) return;

            MatchState s = session.State;
            int player = s.CurrentPlayer;
            switch (Tool)
            {
                case BuildTool.Road:
                    foreach (EdgeCoord e in Placement.LegalRoads(s, player))
                        AddSite(board.WorldPoint(e, board.Theme.TileTop), PieceView.RoadRotation(board, e), new BuildRoad(player, e), pieces.Theme.RoadMarker);
                    break;
                case BuildTool.Settlement:
                    foreach (VertexCoord v in Placement.LegalSettlements(s, player))
                        AddSite(board.WorldPoint(v, board.Theme.TileTop), Quaternion.identity, new BuildSettlement(player, v), pieces.Theme.SiteMarker);
                    break;
                case BuildTool.City:
                    foreach (VertexCoord v in Placement.LegalCities(s, player))
                        AddSite(board.WorldPoint(v, board.Theme.TileTop), Quaternion.identity, new BuildCity(player, v), pieces.Theme.SiteMarker);
                    break;
            }
        }

        private void AddSite(Vector3 position, Quaternion rotation, MatchCommand command, GameObject prefab)
        {
            if (!_markers.TryGetValue(prefab, out List<MeshRenderer> pool)) _markers.Add(prefab, pool = new List<MeshRenderer>());
            MeshRenderer marker = pool.Find(m => !m.gameObject.activeSelf);
            if (!marker) pool.Add(marker = Instantiate(prefab, transform).GetComponentInChildren<MeshRenderer>());
            marker.gameObject.SetActive(true);
            marker.transform.SetPositionAndRotation(position + Vector3.up * markerLift, rotation);
            // A ring at the foot of an existing settlement would be hidden, so city markers are wider.
            marker.transform.localScale = Vector3.one * (Tool == BuildTool.City ? 1.75f : 1f);
            marker.sharedMaterial = pieces.Theme.MarkerMaterial;
            _sites.Add(new Site { Position = position, Rotation = rotation, Command = command, Marker = marker });
        }

        private void Update() => Hover(input.PointerOverBoard && !input.IsPanning ? SiteAt(input.PointerPosition) : -1);

        /// <summary>Nearest place on the plane of the tile tops, so tall models in between do not matter.</summary>
        private int SiteAt(Vector2 screen)
        {
            if (_sites.Count == 0) return -1;
            Ray ray = worldCamera.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, _sites[0].Position).Raycast(ray, out float distance)) return -1;
            Vector3 point = ray.GetPoint(distance);
            int best = -1;
            float limit = reach * board.Theme.HexOuterRadius;
            for (int i = 0; i < _sites.Count; i++)
            {
                float d = Vector3.Distance(point, _sites[i].Position);
                if (d >= limit) continue;
                limit = d;
                best = i;
            }
            return best;
        }

        private void Hover(int index)
        {
            if (index == _hovered) return;
            if (_hovered >= 0) _sites[_hovered].Marker.sharedMaterial = pieces.Theme.MarkerMaterial;
            foreach (TeamPiece ghost in _ghosts.Values) ghost.gameObject.SetActive(false);
            _hovered = index;
            if (index < 0) return;

            Site site = _sites[index];
            site.Marker.sharedMaterial = pieces.Theme.MarkerHoverMaterial;
            GameObject prefab = Tool == BuildTool.Road ? pieces.Theme.Road : Tool == BuildTool.City ? pieces.Theme.City : pieces.Theme.Settlement;
            if (!_ghosts.TryGetValue(prefab, out TeamPiece preview))
                _ghosts.Add(prefab, preview = Instantiate(prefab, transform).GetComponent<TeamPiece>());
            preview.SetTeam(pieces.Theme.Teams[site.Command.Player].Material);
            // A city preview floats above the settlement it would replace.
            float lift = Tool == BuildTool.City ? 0.34f : ghostLift;
            preview.transform.SetPositionAndRotation(site.Position + Vector3.up * lift, site.Rotation);
            preview.gameObject.SetActive(true);
        }

        private void OnClicked(Vector2 position)
        {
            if (Tool == BuildTool.None || presenter.Busy || board.Assembly.SkippedThisFrame) return;
            if (Tool == BuildTool.Raider)
            {
                if (selector.TryPick(position, out HexCoord hex)) SendRaider(hex);
                return;
            }
            int site = SiteAt(position);
            if (site >= 0) session.Submit(_sites[site].Command);
        }

        private void SendRaider(HexCoord hex)
        {
            MatchState s = session.State;
            List<int> victims = Placement.Victims(s, s.CurrentPlayer, hex);
            if (victims.Count > 1 && hex != s.Raider) VictimNeeded?.Invoke(hex, victims);
            else session.Submit(new MoveRaider(s.CurrentPlayer, hex, victims.Count == 1 ? victims[0] : MoveRaider.NoVictim));
        }
    }
}
