using System;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using NUnit.Framework;
using static Hexoria.Tests.TestMatch;

namespace Hexoria.Tests
{
    /// <summary>Limits and corner cases of the rules. Each test fails if its one check is removed from the engine.</summary>
    public class MatchLimitTests
    {
        private static readonly HexCoord Center = HexCoord.Zero;
        private static VertexCoord Corner(int i) => Center.Corner(i);

        [Test]
        public void OneCardPerTurn_NotPerMatch()
        {
            TestMatch m = new TestMatch(2).InMain();
            m.State.PlayerArray[0].CardList.AddRange(new[] { Levy, Levy });
            m.Do(new PlayCard(0, Levy, resource: Ore));
            m.Do(new EndTurn(0));
            foreach (int player in new[] { 1, 0 })
            {
                m.NextRoll(1, 1);
                m.Do(new RollDice(player));
                if (player == 1) m.Do(new EndTurn(1));
            }
            m.Do(new PlayCard(0, Levy, resource: Ore));
        }

        [Test]
        public void Levy_NeedsAKnownResource()
        {
            TestMatch m = new TestMatch().InMain();
            m.State.PlayerArray[0].CardList.Add(Levy);
            m.Refuse(Refusal.InvalidAmount, new PlayCard(0, Levy, resource: -1));
            m.Refuse(Refusal.InvalidAmount, new PlayCard(0, Levy, resource: 5));
        }

        [Test]
        public void RoadCard_GivesNoMoreRoadsThanThePlayerHas()
        {
            TestMatch m = new TestMatch().InMain();
            m.Settle(0, Corner(0));
            m.State.PlayerArray[0].CardList.Add(Roads);
            m.State.PlayerArray[0].RoadsLeft = 1;
            m.Do(new PlayCard(0, Roads));
            Assert.That(m.State.FreeRoads, Is.EqualTo(1));
        }

        [Test]
        public void FreeRoads_EndWhenNoPlaceIsLeft()
        {
            TestMatch m = new TestMatch().InMain();
            m.Settle(0, Corner(0));
            EdgeCoord open = Corner(0).TouchingEdges()[0];
            foreach (EdgeCoord e in Corner(0).TouchingEdges()) if (e != open) m.Road(1, e);
            m.Settle(1, Corner(0).AdjacentVertices().Single(v => open.Touches(v))); // nothing continues past this
            m.State.PlayerArray[0].CardList.Add(Roads);
            m.Do(new PlayCard(0, Roads));
            Assert.That(m.State.FreeRoads, Is.EqualTo(2));
            m.Do(new BuildRoad(0, open));
            Assert.That(m.State.FreeRoads, Is.Zero);
        }

        [Test]
        public void SettlementsAndCities_AreLimitedByThePieces()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 1, 1, 3, 1, 3);
            m.Road(0, Center.Edge(1));
            m.State.PlayerArray[0].SettlementsLeft = 0;
            m.Refuse(Refusal.NoPiecesLeft, new BuildSettlement(0, Corner(1)));
            m.Settle(0, Corner(0));
            m.State.PlayerArray[0].CitiesLeft = 0;
            m.Refuse(Refusal.NoPiecesLeft, new BuildCity(0, Corner(0)));
        }

        [Test]
        public void LongestRoad_BelongsToNobody_WhenTheHolderFallsBehindATie()
        {
            TestMatch m = new TestMatch().InMain();
            HexCoord east = new HexCoord(2, 0), west = new HexCoord(-2, 0);
            for (int i = 0; i < 5; i++)
            {
                m.Road(1, east.Edge(i));
                m.Road(2, west.Edge(i));
            }
            m.Settle(0, Corner(0));
            m.Hand(0, 1, 1);
            m.State.LongestRoadHolder = 0; // as if this player's long road had just been cut
            var events = m.Do(new BuildRoad(0, Center.Edge(0)));
            Assert.That(m.State.Players.Select(p => p.LongestRoad), Is.EqualTo(new[] { 1, 5, 5 }));
            Assert.That(m.State.LongestRoadHolder, Is.EqualTo(-1));
            Assert.That(events.OfType<TitleChanged>().Single().Player, Is.EqualTo(-1));
        }

        [Test]
        public void GenericHarbour_ImprovesEveryRatio()
        {
            EdgeCoord coast = Board().Topology.Edges.First(e => Board().Topology.IsCoastal(e));
            TestMatch m = new TestMatch(harbors: new[] { new Harbor(coast, ResourceId.None, 3) }).InMain();
            m.Settle(0, coast.Start);
            for (int r = 0; r < 5; r++)
            {
                Assert.That(m.State.BankRatioFor(0, r), Is.EqualTo(3));
                Assert.That(m.State.BankRatioFor(1, r), Is.EqualTo(4), "only for whoever lives there");
            }
        }

        [Test]
        public void BankTrade_NeedsTheBankToHaveTheResource()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 4);
            m.Hand(1, 0, 0, 0, 0, 19);
            m.Refuse(Refusal.BankCannotPay, new TradeWithBank(0, Bundle.Of(Timber, 4), Bundle.Of(Ore, 1)));
        }

        [Test]
        public void Trades_AreAnsweredOnlyInTheMainPhase()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 1);
            m.Hand(1, 0, 1);
            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1 }));
            m.State.Phase = MatchPhase.MoveRaider;
            m.Refuse(Refusal.WrongPhase, new AnswerTrade(1, 1, true));
        }

        [Test]
        public void Counteroffer_CannotGoToSomeoneElse()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 3);
            m.Hand(1, 0, 1);
            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1 }));
            m.Do(new OfferTrade(1, Bundle.Of(Clay, 1), Bundle.Of(Timber, 3), new[] { 0 }, 1));
            // Player 0 is on turn and may trade with anybody, but this answers player 1.
            m.Refuse(Refusal.InvalidPartner, new OfferTrade(0, Bundle.Of(Timber, 2), Bundle.Of(Clay, 1), new[] { 2 }, 2));
            m.Refuse(Refusal.InvalidPartner, new OfferTrade(0, Bundle.Of(Timber, 2), Bundle.Of(Clay, 1), new[] { 1, 2 }, 2));
        }

        [Test]
        public void TheDeckIsShuffled_AndComplete()
        {
            var names = new[] { "A", "B" };
            var one = new MatchEngine(Board(), Rules(), names, new SeededRandomSource(1)).State.Deck;
            var two = new MatchEngine(Board(), Rules(), names, new SeededRandomSource(2)).State.Deck;
            Assert.That(one, Is.Not.Ordered);
            Assert.That(one, Is.Not.EqualTo(two));
            Assert.That(one, Is.EquivalentTo(two));
        }

        [Test]
        public void ABoardWithAnUnknownResource_IsRejectedBeforeTheMatchStarts()
        {
            var tiles = Board().Tiles.Append(new BoardTile(new HexCoord(3, 0), new TerrainId("rift"), new ResourceId("ember"), 8)).ToList();
            var board = new BoardState(7, tiles, Array.Empty<Harbor>());
            Assert.Throws<ArgumentException>(() => new MatchEngine(board, Rules(), new[] { "A", "B" }, new ScriptedRandom()));
        }
    }
}
