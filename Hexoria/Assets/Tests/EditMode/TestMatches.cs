using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>Returns queued numbers first, then zero. Lets a test decide a roll or a theft.</summary>
    internal sealed class ScriptedRandom : IRandomSource
    {
        private readonly Queue<int> _values = new Queue<int>();
        public void Add(params int[] values) { foreach (int v in values) _values.Enqueue(v); }
        public int Next(int exclusiveMax) => _values.Count > 0 ? Math.Min(_values.Dequeue(), exclusiveMax - 1) : 0;
    }

    /// <summary>A match on a small hand-written board. Resource positions: 0 timber, 1 clay, 2 grain, 3 wool, 4 ore.</summary>
    internal sealed class TestMatch
    {
        public const int Timber = 0, Clay = 1, Grain = 2, Wool = 3, Ore = 4;
        public const int Landmark = 0, Patrol = 1, Roads = 2, Windfall = 3, Levy = 4;
        private static readonly string[] Ids = { "timber", "clay", "grain", "wool", "ore" };

        public readonly ScriptedRandom Random = new ScriptedRandom();
        public readonly MatchEngine Engine;
        public MatchState State => Engine.State;

        public TestMatch(int players = 3, Action<MatchRules> change = null, IReadOnlyList<Harbor> harbors = null)
        {
            MatchRules rules = Rules();
            change?.Invoke(rules);
            Engine = new MatchEngine(Board(harbors), rules, Enumerable.Range(0, players).Select(i => "P" + i).ToArray(), Random);
            State.FirstPlayer = State.CurrentPlayer = 0;
        }

        public static MatchRules Rules() => new MatchRules
        {
            Resources = Ids.Select(i => new ResourceId(i)).ToArray(),
            Cards = new[]
            {
                new CardSpec("landmark", CardEffect.VictoryPoints, 5, 1), new CardSpec("patrol", CardEffect.MoveRaider, 14, 1, true),
                new CardSpec("roads", CardEffect.FreeRoads, 2, 2, true), new CardSpec("windfall", CardEffect.TakeFromBank, 2, 2, true),
                new CardSpec("levy", CardEffect.LevyResource, 2, 2, true)
            },
            RoadCost = new Bundle(1, 1), SettlementCost = new Bundle(1, 1, 1, 1), CityCost = new Bundle(0, 0, 2, 0, 3),
            CardCost = new Bundle(0, 0, 1, 1, 1)
        };

        /// <summary>
        /// Radius 2, 19 hexes. The centre is desert; rings around it repeat the five resources. The six hexes next to the centre
        /// have the numbers 3, 4, 5, 6, 8, 9 and the outer ring uses 10, 11 and 12.
        /// </summary>
        public static BoardState Board(IReadOnlyList<Harbor> harbors = null)
        {
            var tiles = new List<BoardTile> { new BoardTile(HexCoord.Zero, new TerrainId("desert"), ResourceId.None, 0) };
            int[] inner = { 3, 4, 5, 6, 8, 9 };
            for (int d = 0; d < 6; d++) tiles.Add(Tile(HexCoord.Direction(d), d % 5, inner[d]));
            int n = 0;
            for (int q = -2; q <= 2; q++)
                for (int r = -2; r <= 2; r++)
                {
                    var hex = new HexCoord(q, r);
                    if (hex.DistanceTo(HexCoord.Zero) == 2) tiles.Add(Tile(hex, n % 5, 10 + n++ % 3));
                }
            return new BoardState(7, tiles, harbors ?? Array.Empty<Harbor>());
        }

        private static BoardTile Tile(HexCoord hex, int resource, int number) =>
            new BoardTile(hex, new TerrainId("t" + resource), new ResourceId(Ids[resource]), number);

        /// <summary>Skips setup: turn 1, player 0, dice already rolled.</summary>
        public TestMatch InMain(int turn = 1)
        {
            State.Phase = MatchPhase.Main;
            State.Turn = turn;
            State.CurrentPlayer = 0;
            return this;
        }

        public TestMatch BeforeRoll()
        {
            InMain();
            State.Phase = MatchPhase.Roll;
            return this;
        }

        public void Hand(int player, params int[] counts)
        {
            PlayerState p = State.PlayerArray[player];
            State.Bank += p.Hand;
            p.Hand = new Bundle(counts);
            State.Bank -= p.Hand;
        }

        public void Settle(int player, VertexCoord vertex, BuildingKind kind = BuildingKind.Settlement) =>
            State.BuildingMap[vertex] = new Building(player, kind);

        public void Road(int player, params EdgeCoord[] edges) { foreach (EdgeCoord e in edges) State.RoadMap.Add(e, player); }

        /// <summary>Queues a roll. Dice faces, not indexes.</summary>
        public void NextRoll(int a, int b) => Random.Add(a - 1, b - 1);

        public IReadOnlyList<MatchEvent> Do(MatchCommand command)
        {
            CommandResult result = Engine.Execute(command);
            Assert.That(result.Refusal, Is.EqualTo(Refusal.None), command.GetType().Name);
            return result.Events;
        }

        /// <summary>The command must be refused for this reason and change nothing at all.</summary>
        public void Refuse(Refusal expected, MatchCommand command)
        {
            byte[] before = MatchSnapshot.Write(State);
            CommandResult result = Engine.Execute(command);
            Assert.That(result.Refusal, Is.EqualTo(expected), command.GetType().Name);
            Assert.That(result.Events, Is.Empty);
            Assert.That(MatchSnapshot.Write(State), Is.EqualTo(before), "a refused command changed the match");
        }

        /// <summary>Nothing may create or destroy resources, pieces or cards. Played cards leave the match, so they are counted.</summary>
        public static void CheckConservation(MatchState s, int cardsPlayed = 0)
        {
            MatchRules r = s.Rules;
            Bundle total = s.Bank;
            int cards = s.DeckCount + cardsPlayed;
            foreach (PlayerState p in s.Players)
            {
                total += p.Hand;
                cards += p.Cards.Count;
                Assert.That(p.Hand.IsValid(r.Resources.Count), "negative hand");
                int settlements = s.Buildings.Values.Count(b => b.Player == p.Index && b.Kind == BuildingKind.Settlement);
                int cities = s.Buildings.Values.Count(b => b.Player == p.Index && b.Kind == BuildingKind.City);
                Assert.That(settlements + p.SettlementsLeft, Is.EqualTo(r.SettlementsPerPlayer));
                Assert.That(cities + p.CitiesLeft, Is.EqualTo(r.CitiesPerPlayer));
                Assert.That(s.Roads.Values.Count(o => o == p.Index) + p.RoadsLeft, Is.EqualTo(r.RoadsPerPlayer));
                Assert.That(p.LongestRoad, Is.EqualTo(Placement.LongestRoad(s, p.Index)));
            }
            Assert.That(total, Is.EqualTo(Bundle.Uniform(r.Resources.Count, r.BankPerResource)));
            Assert.That(s.Bank.IsValid(r.Resources.Count), "negative bank");
            Assert.That(cards, Is.EqualTo(r.Cards.Sum(c => c.Count)), "a card was lost or created");
            foreach (VertexCoord v in s.Buildings.Keys)
                foreach (VertexCoord n in v.AdjacentVertices())
                    Assert.That(s.Buildings.ContainsKey(n), Is.False, "distance rule broken");
        }
    }
}
