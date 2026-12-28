using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>
    /// Where pieces may stand. The engine validates with these methods and the interface previews with the same ones, so a
    /// preview can never disagree with the rules. They check position only, not cost, stock or turn.
    /// </summary>
    public static class Placement
    {
        public static Refusal CheckRoad(MatchState state, int player, EdgeCoord edge)
        {
            if (!state.Board.Topology.Contains(edge)) return Refusal.NotOnBoard;
            if (state.Roads.ContainsKey(edge)) return Refusal.Occupied;
            if (state.Phase == MatchPhase.SetupRoad)
                return edge.Touches(state.LastSetupSettlement) ? Refusal.None : Refusal.MustTouchNewSettlement;
            return Connects(state, player, edge.Start) || Connects(state, player, edge.End) ? Refusal.None : Refusal.NotConnected;
        }

        /// <summary>A road may continue through a corner with the player's own building, or an own road and no foreign building.</summary>
        private static bool Connects(MatchState state, int player, VertexCoord vertex)
        {
            if (state.Buildings.TryGetValue(vertex, out Building building)) return building.Player == player;
            return TouchesOwnRoad(state, player, vertex);
        }

        private static bool TouchesOwnRoad(MatchState state, int player, VertexCoord vertex)
        {
            foreach (EdgeCoord e in vertex.TouchingEdges())
                if (state.Roads.TryGetValue(e, out int owner) && owner == player) return true;
            return false;
        }

        public static Refusal CheckSettlement(MatchState state, int player, VertexCoord vertex)
        {
            if (!state.Board.Topology.Contains(vertex)) return Refusal.NotOnBoard;
            if (state.Buildings.ContainsKey(vertex)) return Refusal.Occupied;
            foreach (VertexCoord n in vertex.AdjacentVertices())
                if (state.Buildings.ContainsKey(n)) return Refusal.TooCloseToBuilding;
            if (state.Phase == MatchPhase.SetupSettlement) return Refusal.None;
            return TouchesOwnRoad(state, player, vertex) ? Refusal.None : Refusal.NotConnected;
        }

        public static Refusal CheckCity(MatchState state, int player, VertexCoord vertex)
        {
            if (!state.Board.Topology.Contains(vertex)) return Refusal.NotOnBoard;
            return state.Buildings.TryGetValue(vertex, out Building b) && b.Player == player && b.Kind == BuildingKind.Settlement
                ? Refusal.None
                : Refusal.NotYourSettlement;
        }

        public static List<EdgeCoord> LegalRoads(MatchState state, int player)
        {
            var result = new List<EdgeCoord>();
            foreach (EdgeCoord e in state.Board.Topology.Edges)
                if (CheckRoad(state, player, e) == Refusal.None) result.Add(e);
            return result;
        }

        public static List<VertexCoord> LegalSettlements(MatchState state, int player)
        {
            var result = new List<VertexCoord>();
            foreach (VertexCoord v in state.Board.Topology.Vertices)
                if (CheckSettlement(state, player, v) == Refusal.None) result.Add(v);
            return result;
        }

        public static List<VertexCoord> LegalCities(MatchState state, int player)
        {
            var result = new List<VertexCoord>();
            foreach (VertexCoord v in state.Board.Topology.Vertices)
                if (CheckCity(state, player, v) == Refusal.None) result.Add(v);
            return result;
        }

        /// <summary>Opponents the raider could rob on a hex: a building there and at least one resource in hand.</summary>
        public static List<int> Victims(MatchState state, int player, HexCoord hex)
        {
            var result = new List<int>();
            if (!state.Rules.RaiderSteals) return result;
            for (int i = 0; i < HexCoord.DirectionCount; i++)
                if (state.Buildings.TryGetValue(hex.Corner(i), out Building b) && b.Player != player
                    && !result.Contains(b.Player) && state.Players[b.Player].Hand.Total > 0) result.Add(b.Player);
            result.Sort();
            return result;
        }

        /// <summary>
        /// Length of a player's longest unbroken road: each piece counts once, and an opponent's building breaks the road.
        /// </summary>
        public static int LongestRoad(MatchState state, int player)
        {
            var used = new HashSet<EdgeCoord>();
            var starts = new HashSet<VertexCoord>();
            foreach (KeyValuePair<EdgeCoord, int> road in state.Roads)
            {
                if (road.Value != player) continue;
                starts.Add(road.Key.Start);
                starts.Add(road.Key.End);
            }

            int longest = 0;
            foreach (VertexCoord start in starts) longest = System.Math.Max(longest, Walk(state, player, start, used, true));
            return longest;
        }

        private static int Walk(MatchState state, int player, VertexCoord at, HashSet<EdgeCoord> used, bool isStart)
        {
            // A road may end at a foreign building, but not pass it.
            if (!isStart && state.Buildings.TryGetValue(at, out Building b) && b.Player != player) return 0;
            int best = 0;
            foreach (EdgeCoord e in at.TouchingEdges())
            {
                if (!state.Roads.TryGetValue(e, out int owner) || owner != player || !used.Add(e)) continue;
                best = System.Math.Max(best, 1 + Walk(state, player, e.OtherEnd(at), used, false));
                used.Remove(e);
            }
            return best;
        }
    }
}
