using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    /// <summary>Dice, production, the raider and turn order.</summary>
    public sealed partial class MatchEngine
    {
        private Refusal Handle(RollDice c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.Roll);
            if (refusal != Refusal.None) return refusal;

            State.DieA = RollDie();
            State.DieB = RollDie();
            int sum = State.DieA + State.DieB;
            Emit(new DiceRolled { Player = c.Player, DieA = State.DieA, DieB = State.DieB });

            if (sum != DiceOdds.BlockerRoll)
            {
                Produce(sum);
                State.Phase = MatchPhase.Main;
                return Refusal.None;
            }

            State.PhaseAfterRaider = MatchPhase.Main;
            State.Phase = MatchPhase.MoveRaider;
            foreach (PlayerState p in State.PlayerArray)
            {
                if (p.Hand.Total <= Rules.HandLimit) continue;
                p.MustDiscard = p.Hand.Total / 2;
                State.Phase = MatchPhase.Discard;
            }
            return Refusal.None;
        }

        private int RollDie()
        {
            int total = 0;
            foreach (int w in Rules.DieWeights) total += w;
            int pick = _random.Next(total);
            for (int face = 0; ; face++)
            {
                pick -= Rules.DieWeights[face];
                if (pick < 0) return face + 1;
            }
        }

        private void Produce(int number)
        {
            int kinds = Rules.Resources.Count, players = State.Players.Count;
            var owed = new int[kinds, players];
            foreach (BoardTile tile in State.Board.Tiles)
                if (Yields(tile, number))
                    for (int i = 0; i < HexCoord.DirectionCount; i++)
                        if (State.BuildingMap.TryGetValue(tile.Coord.Corner(i), out Building b))
                            owed[Rules.IndexOf(tile.Resource), b.Player] += YieldOf(b);

            // If the bank cannot pay everybody, a single claimant gets what is left and several claimants get nothing.
            var allowance = new int[kinds];
            for (int r = 0; r < kinds; r++)
            {
                int total = 0, claimants = 0;
                for (int p = 0; p < players; p++)
                {
                    total += owed[r, p];
                    if (owed[r, p] > 0) claimants++;
                }
                bool enough = total <= State.Bank[r];
                allowance[r] = enough ? total : claimants == 1 ? State.Bank[r] : 0;
                if (!enough) Emit(new BankRanShort { Resource = r });
            }

            foreach (BoardTile tile in State.Board.Tiles)
            {
                if (!Yields(tile, number)) continue;
                int resource = Rules.IndexOf(tile.Resource);
                var gains = new int[players];
                for (int i = 0; i < HexCoord.DirectionCount; i++)
                {
                    if (!State.BuildingMap.TryGetValue(tile.Coord.Corner(i), out Building b)) continue;
                    int gain = System.Math.Min(YieldOf(b), allowance[resource]);
                    allowance[resource] -= gain;
                    gains[b.Player] += gain;
                }
                for (int p = 0; p < players; p++)
                {
                    if (gains[p] == 0) continue;
                    Bundle gained = Bundle.Of(resource, gains[p]);
                    TakeFromBank(State.PlayerArray[p], gained);
                    Emit(new ResourcesProduced { Player = p, Hex = tile.Coord, Gained = gained });
                }
            }
        }

        private bool Yields(BoardTile tile, int number) => tile.IsProducing && tile.Number == number && tile.Coord != State.Raider;
        private int YieldOf(Building b) => b.Kind == BuildingKind.City ? Rules.CityYield : Rules.SettlementYield;

        private Refusal Handle(DiscardResources c)
        {
            if (State.Phase != MatchPhase.Discard) return Refusal.WrongPhase;
            PlayerState player = State.PlayerArray[c.Player];
            if (player.MustDiscard == 0) return Refusal.NotYourTurn;
            if (!c.Resources.IsValid(Rules.Resources.Count) || c.Resources.Total != player.MustDiscard) return Refusal.InvalidAmount;
            if (!player.Hand.Covers(c.Resources)) return Refusal.NotEnoughResources;

            PayBank(player, c.Resources);
            player.MustDiscard = 0;
            Emit(new ResourcesDiscarded { Player = c.Player, Lost = c.Resources });
            foreach (PlayerState p in State.PlayerArray) if (p.MustDiscard > 0) return Refusal.None;
            State.Phase = MatchPhase.MoveRaider;
            return Refusal.None;
        }

        private Refusal Handle(MoveRaider c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.MoveRaider);
            if (refusal != Refusal.None) return refusal;
            if (!State.Board.Topology.Contains(c.Hex)) return Refusal.NotOnBoard;
            if (c.Hex == State.Raider) return Refusal.SameTile;
            var victims = Placement.Victims(State, c.Player, c.Hex);
            bool validVictim = victims.Count == 0 ? c.Victim == MoveRaider.NoVictim : victims.Contains(c.Victim);
            if (!validVictim) return Refusal.InvalidVictim;

            Emit(new RaiderMoved { Player = c.Player, From = State.Raider, To = c.Hex });
            State.Raider = c.Hex;
            State.Phase = State.PhaseAfterRaider;
            if (c.Victim != MoveRaider.NoVictim) Steal(State.PlayerArray[c.Player], State.PlayerArray[c.Victim]);
            return Refusal.None;
        }

        private void Steal(PlayerState thief, PlayerState victim)
        {
            // Every single resource card is equally likely.
            int pick = _random.Next(victim.Hand.Total);
            int resource = 0;
            while (pick >= victim.Hand[resource]) pick -= victim.Hand[resource++];
            Bundle stolen = Bundle.Of(resource, 1);
            victim.Hand -= stolen;
            thief.Hand += stolen;
            Emit(new ResourceStolen { Thief = thief.Index, Victim = victim.Index, Resource = resource });
        }

        private Refusal Handle(EndTurn c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            CloseAllOffers();
            State.PlayerArray[c.Player].FreshCards.Clear();
            BeginTurn((c.Player + 1) % State.Players.Count);
            return Refusal.None;
        }

        private void BeginTurn(int player)
        {
            State.CurrentPlayer = player;
            State.Turn++;
            State.Phase = MatchPhase.Roll;
            State.CardPlayedThisTurn = false;
            State.FreeRoads = 0;
            Emit(new TurnStarted { Player = player, Turn = State.Turn });
        }

        /// <summary>Setup runs in player order and then back, so the last player places twice in a row.</summary>
        private void AdvanceSetup()
        {
            int n = State.Players.Count;
            State.SetupStep++;
            if (State.SetupStep == 2 * n)
            {
                BeginTurn(State.FirstPlayer);
                return;
            }
            int offset = State.SetupStep < n ? State.SetupStep : 2 * n - 1 - State.SetupStep;
            State.CurrentPlayer = (State.FirstPlayer + offset) % n;
            State.Phase = MatchPhase.SetupSettlement;
        }
    }
}
