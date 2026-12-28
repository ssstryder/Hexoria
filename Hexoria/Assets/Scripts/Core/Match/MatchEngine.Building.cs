using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>Roads, settlements, cities and the longest road title.</summary>
    public sealed partial class MatchEngine
    {
        private Refusal Handle(BuildRoad c)
        {
            bool setup = State.Phase == MatchPhase.SetupRoad;
            // Roads from a card may be placed before the roll. The rest of building waits for the dice.
            bool early = State.Phase == MatchPhase.Roll && State.FreeRoads > 0;
            Refusal refusal = CheckTurn(c, setup ? MatchPhase.SetupRoad : early ? MatchPhase.Roll : MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            PlayerState player = State.PlayerArray[c.Player];
            bool free = setup || State.FreeRoads > 0;
            if (player.RoadsLeft == 0) return Refusal.NoPiecesLeft;
            refusal = Placement.CheckRoad(State, c.Player, c.Edge);
            if (refusal != Refusal.None) return refusal;
            if (!free && !player.Hand.Covers(Rules.RoadCost)) return Refusal.NotEnoughResources;

            if (!free) PayBank(player, Rules.RoadCost);
            State.RoadMap.Add(c.Edge, c.Player);
            player.RoadsLeft--;
            Emit(new RoadBuilt { Player = c.Player, Edge = c.Edge });
            UpdateLongestRoad();

            if (setup) AdvanceSetup();
            else if (State.FreeRoads > 0)
            {
                State.FreeRoads--;
                if (!CanPlaceRoad(player)) State.FreeRoads = 0;
            }
            return Refusal.None;
        }

        private bool CanPlaceRoad(PlayerState player) => player.RoadsLeft > 0 && Placement.LegalRoads(State, player.Index).Count > 0;

        private Refusal Handle(BuildSettlement c)
        {
            bool setup = State.Phase == MatchPhase.SetupSettlement;
            Refusal refusal = CheckTurn(c, setup ? MatchPhase.SetupSettlement : MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            PlayerState player = State.PlayerArray[c.Player];
            if (player.SettlementsLeft == 0) return Refusal.NoPiecesLeft;
            refusal = Placement.CheckSettlement(State, c.Player, c.Vertex);
            if (refusal != Refusal.None) return refusal;
            if (!setup && !player.Hand.Covers(Rules.SettlementCost)) return Refusal.NotEnoughResources;

            if (!setup) PayBank(player, Rules.SettlementCost);
            State.BuildingMap.Add(c.Vertex, new Building(c.Player, BuildingKind.Settlement));
            player.SettlementsLeft--;
            Emit(new SettlementBuilt { Player = c.Player, Vertex = c.Vertex });

            if (setup)
            {
                State.LastSetupSettlement = c.Vertex;
                State.Phase = MatchPhase.SetupRoad;
                if (State.SetupStep >= State.Players.Count) GiveStartingResources(player, c.Vertex);
            }
            else UpdateLongestRoad(); // a new building can cut an opponent's road
            return Refusal.None;
        }

        private void GiveStartingResources(PlayerState player, VertexCoord vertex)
        {
            foreach (HexCoord hex in vertex.TouchingHexes())
            {
                if (!State.Board.TryGetTile(hex, out BoardTile tile) || !tile.IsProducing) continue;
                Bundle gained = Bundle.Of(Rules.IndexOf(tile.Resource), 1);
                if (!State.Bank.Covers(gained)) continue;
                TakeFromBank(player, gained);
                Emit(new ResourcesProduced { Player = player.Index, Hex = hex, Gained = gained });
            }
        }

        private Refusal Handle(BuildCity c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            PlayerState player = State.PlayerArray[c.Player];
            if (player.CitiesLeft == 0) return Refusal.NoPiecesLeft;
            refusal = Placement.CheckCity(State, c.Player, c.Vertex);
            if (refusal != Refusal.None) return refusal;
            if (!player.Hand.Covers(Rules.CityCost)) return Refusal.NotEnoughResources;

            PayBank(player, Rules.CityCost);
            State.BuildingMap[c.Vertex] = new Building(c.Player, BuildingKind.City);
            player.CitiesLeft--;
            player.SettlementsLeft++; // the settlement piece goes back to the player's stock
            Emit(new CityBuilt { Player = c.Player, Vertex = c.Vertex });
            return Refusal.None;
        }

        private void UpdateLongestRoad()
        {
            int best = 0;
            foreach (PlayerState p in State.PlayerArray)
            {
                p.LongestRoad = Placement.LongestRoad(State, p.Index);
                best = System.Math.Max(best, p.LongestRoad);
            }

            int holder = State.LongestRoadHolder;
            int next = -1;
            if (best >= Rules.LongestRoadMinimum)
            {
                // The holder keeps the title on a tie. If the holder drops out and others tie, nobody has it.
                if (holder >= 0 && State.PlayerArray[holder].LongestRoad == best) next = holder;
                else
                {
                    int leaders = 0;
                    foreach (PlayerState p in State.PlayerArray)
                    {
                        if (p.LongestRoad != best) continue;
                        leaders++;
                        next = p.Index;
                    }
                    if (leaders > 1) next = -1;
                }
            }
            if (next == holder) return;
            State.LongestRoadHolder = next;
            Emit(new TitleChanged { Title = MatchTitle.LongestRoad, Player = next });
        }
    }
}
