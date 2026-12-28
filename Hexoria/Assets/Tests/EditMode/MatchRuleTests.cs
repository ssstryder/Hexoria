using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using NUnit.Framework;
using static Hexoria.Tests.TestMatch;

namespace Hexoria.Tests
{
    public class MatchRuleTests
    {
        private static readonly HexCoord Center = HexCoord.Zero;
        private static VertexCoord Corner(int i) => Center.Corner(i);

        // --- setup ---------------------------------------------------------------------------------------------------

        [Test]
        public void Setup_GoesOutAndBack_AndPaysTheSecondSettlement()
        {
            var m = new TestMatch(3);
            var order = new List<int>();
            for (int step = 0; step < 6; step++)
            {
                int player = m.State.CurrentPlayer;
                order.Add(player);
                VertexCoord site = Placement.LegalSettlements(m.State, player)[0];
                m.Refuse(Refusal.WrongPhase, new BuildRoad(player, site.TouchingEdges()[0]));
                m.Do(new BuildSettlement(player, site));
                int expected = step < 3 ? 0 : site.TouchingHexes().Count(h => m.State.Board.TryGetTile(h, out BoardTile t) && t.IsProducing);
                Assert.That(m.State.Players[player].Hand.Total, Is.EqualTo(expected));
                m.Do(new BuildRoad(player, Placement.LegalRoads(m.State, player)[0]));
            }
            Assert.That(order, Is.EqualTo(new[] { 0, 1, 2, 2, 1, 0 }));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Roll));
            Assert.That(m.State.CurrentPlayer, Is.EqualTo(0));
            Assert.That(m.State.Turn, Is.EqualTo(1));
            TestMatch.CheckConservation(m.State);
        }

        [Test]
        public void SetupRoad_MustTouchTheNewSettlement()
        {
            var m = new TestMatch(2);
            m.Do(new BuildSettlement(0, Corner(0)));
            m.Refuse(Refusal.MustTouchNewSettlement, new BuildRoad(0, Center.Edge(3)));
            Assert.That(Placement.LegalRoads(m.State, 0), Is.EquivalentTo(Corner(0).TouchingEdges()));
        }

        [Test]
        public void Settlements_KeepTheirDistance()
        {
            var m = new TestMatch(2);
            m.Do(new BuildSettlement(0, Corner(0)));
            m.Do(new BuildRoad(0, Center.Edge(0)));
            m.Refuse(Refusal.Occupied, new BuildSettlement(1, Corner(0)));
            foreach (VertexCoord v in Corner(0).AdjacentVertices()) m.Refuse(Refusal.TooCloseToBuilding, new BuildSettlement(1, v));
            m.Refuse(Refusal.NotOnBoard, new BuildSettlement(1, new HexCoord(9, 9).Corner(0)));
        }

        // --- turn order and dice -------------------------------------------------------------------------------------

        [Test]
        public void OnlyTheCurrentPlayer_InTheRightPhase_MayAct()
        {
            TestMatch m = new TestMatch().BeforeRoll();
            m.Refuse(Refusal.NotYourTurn, new RollDice(1));
            m.Refuse(Refusal.WrongPhase, new EndTurn(0));
            m.Refuse(Refusal.WrongPhase, new BuyCard(0));
            m.Refuse(Refusal.UnknownPlayer, new RollDice(3));
            m.Refuse(Refusal.UnknownPlayer, new RollDice(-1));
            m.NextRoll(1, 1);
            m.Do(new RollDice(0));
            m.Refuse(Refusal.WrongPhase, new RollDice(0));
            m.Do(new EndTurn(0));
            Assert.That(m.State.CurrentPlayer, Is.EqualTo(1));
        }

        [Test]
        public void Production_PaysSettlementsOnce_AndCitiesTwice_ButNotUnderTheRaider()
        {
            TestMatch m = new TestMatch().BeforeRoll();
            HexCoord hex = HexCoord.Direction(3); // number 6, wool
            m.Settle(0, hex.Corner(0));
            m.Settle(1, hex.Corner(2), BuildingKind.City);
            m.NextRoll(2, 4);
            var events = m.Do(new RollDice(0));
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(Bundle.Of(Wool, 1)));
            Assert.That(m.State.Players[1].Hand, Is.EqualTo(Bundle.Of(Wool, 2)));
            Assert.That(events.OfType<ResourcesProduced>().Count(), Is.EqualTo(2));

            m.State.Phase = MatchPhase.Roll;
            m.State.Raider = hex;
            m.NextRoll(3, 3);
            m.Do(new RollDice(0));
            Assert.That(m.State.Players[1].Hand.Total, Is.EqualTo(2));
        }

        [Test]
        public void ShortBank_PaysASingleClaimant_ButNotSeveral()
        {
            HexCoord hex = HexCoord.Direction(3);
            foreach (bool several in new[] { false, true })
            {
                TestMatch m = new TestMatch().BeforeRoll();
                m.Settle(1, hex.Corner(2), BuildingKind.City);
                if (several) m.Settle(0, hex.Corner(0));
                m.Hand(2, 0, 0, 0, 18);
                m.NextRoll(2, 4);
                var events = m.Do(new RollDice(0));
                Assert.That(m.State.Players[1].Hand.Total, Is.EqualTo(several ? 0 : 1));
                Assert.That(m.State.Players[0].Hand.Total, Is.Zero);
                Assert.That(events.OfType<BankRanShort>().Count(), Is.EqualTo(1));
            }
        }

        [Test]
        public void Seven_MakesBigHandsDiscardHalf_ThenMovesTheRaider()
        {
            TestMatch m = new TestMatch().BeforeRoll();
            m.Hand(0, 7);
            m.Hand(1, 4, 5);
            m.Hand(2, 0, 0, 8);
            m.NextRoll(3, 4);
            m.Do(new RollDice(0));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Discard));
            Assert.That(m.State.Players.Select(p => p.MustDiscard), Is.EqualTo(new[] { 0, 4, 4 }));
            Assert.That(m.State.SeatToAct, Is.EqualTo(1));

            m.Refuse(Refusal.NotYourTurn, new DiscardResources(0, Bundle.Of(Timber, 3)));
            m.Refuse(Refusal.InvalidAmount, new DiscardResources(1, Bundle.Of(Timber, 3)));
            m.Refuse(Refusal.InvalidAmount, new DiscardResources(1, new Bundle(-1, 5)));
            m.Refuse(Refusal.NotEnoughResources, new DiscardResources(1, Bundle.Of(Ore, 4)));
            m.Do(new DiscardResources(2, Bundle.Of(Grain, 4))); // any order
            m.Refuse(Refusal.WrongPhase, new MoveRaider(0, Center.Neighbor(0)));
            m.Do(new DiscardResources(1, new Bundle(2, 2)));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.MoveRaider));
            Assert.That(m.State.Players[1].Hand, Is.EqualTo(new Bundle(2, 3)));
            TestBank(m);
        }

        private static void TestBank(TestMatch m)
        {
            Bundle total = m.State.Players.Aggregate(m.State.Bank, (sum, p) => sum + p.Hand);
            Assert.That(total, Is.EqualTo(Bundle.Uniform(5, 19)));
        }

        [Test]
        public void Raider_MustMove_AndStealsFromAChosenNeighbour()
        {
            TestMatch m = new TestMatch().InMain();
            m.State.Phase = m.State.PhaseAfterRaider = MatchPhase.MoveRaider;
            m.State.PhaseAfterRaider = MatchPhase.Main;
            HexCoord hex = HexCoord.Direction(0);
            m.Settle(1, hex.Corner(0));
            m.Settle(2, hex.Corner(2));
            m.Hand(1, 1, 2);
            m.Refuse(Refusal.SameTile, new MoveRaider(0, m.State.Raider));
            m.Refuse(Refusal.NotOnBoard, new MoveRaider(0, new HexCoord(5, 5)));
            m.Refuse(Refusal.InvalidVictim, new MoveRaider(0, hex));      // must choose
            m.Refuse(Refusal.InvalidVictim, new MoveRaider(0, hex, 2));   // empty hand
            m.Refuse(Refusal.InvalidVictim, new MoveRaider(0, hex, 0));   // yourself
            m.Refuse(Refusal.InvalidVictim, new MoveRaider(0, HexCoord.Direction(3), 1)); // not there
            m.Random.Add(1); // the second of three cards: clay
            var events = m.Do(new MoveRaider(0, hex, 1));
            Assert.That(events.OfType<ResourceStolen>().Single().Resource, Is.EqualTo(Clay));
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(Bundle.Of(Clay, 1)));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Main));
        }

        // --- building ------------------------------------------------------------------------------------------------

        [Test]
        public void Road_NeedsResources_Connection_AndPieces()
        {
            TestMatch m = new TestMatch().InMain();
            m.Settle(0, Corner(0));
            m.Refuse(Refusal.NotConnected, new BuildRoad(0, Center.Edge(3)));
            m.Refuse(Refusal.NotEnoughResources, new BuildRoad(0, Center.Edge(0)));
            m.Hand(0, 3, 3);
            m.Do(new BuildRoad(0, Center.Edge(0)));
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(new Bundle(2, 2)));
            m.Refuse(Refusal.Occupied, new BuildRoad(0, Center.Edge(0)));
            m.State.PlayerArray[0].RoadsLeft = 0;
            m.Refuse(Refusal.NoPiecesLeft, new BuildRoad(0, Center.Edge(1)));
        }

        [Test]
        public void Road_CannotPassAnOpponentsBuilding()
        {
            TestMatch m = new TestMatch().InMain();
            m.Road(0, Center.Edge(1)); // corners 0 and 1
            m.Settle(1, Corner(1));
            m.Hand(0, 3, 3);
            m.Refuse(Refusal.NotConnected, new BuildRoad(0, Center.Edge(2)));
            m.Do(new BuildRoad(0, Center.Edge(0)));
        }

        [Test]
        public void Settlement_NeedsARoad_AndACityNeedsAnOwnSettlement()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 2, 2, 4, 2, 3);
            m.Refuse(Refusal.NotConnected, new BuildSettlement(0, Corner(1)));
            m.Road(0, Center.Edge(1));
            m.Refuse(Refusal.NotYourSettlement, new BuildCity(0, Corner(1)));
            m.Do(new BuildSettlement(0, Corner(1)));
            m.Settle(1, Corner(4));
            m.Refuse(Refusal.NotYourSettlement, new BuildCity(0, Corner(4)));
            int settlementsLeft = m.State.Players[0].SettlementsLeft;
            m.Do(new BuildCity(0, Corner(1)));
            Assert.That(m.State.Players[0].SettlementsLeft, Is.EqualTo(settlementsLeft + 1), "the settlement piece returns");
            Assert.That(m.State.PublicPoints(0), Is.EqualTo(2));
            m.Refuse(Refusal.NotYourSettlement, new BuildCity(0, Corner(1)));
        }

        // --- longest road --------------------------------------------------------------------------------------------

        [Test]
        public void LongestRoad_CountsLoopsAndTails_ButNotBranches()
        {
            TestMatch m = new TestMatch().InMain();
            for (int i = 0; i < 6; i++) m.Road(0, Center.Edge(i));
            Assert.That(Placement.LongestRoad(m.State, 0), Is.EqualTo(6));
            EdgeCoord spokeA = Corner(0).TouchingEdges().Single(e => !e.Touches(Corner(1)) && !e.Touches(Corner(5)));
            EdgeCoord spokeB = Corner(1).TouchingEdges().Single(e => !e.Touches(Corner(0)) && !e.Touches(Corner(2)));
            m.Road(0, spokeA);
            Assert.That(Placement.LongestRoad(m.State, 0), Is.EqualTo(7));
            m.Road(0, spokeB); // tail, five sides the long way round, tail
            Assert.That(Placement.LongestRoad(m.State, 0), Is.EqualTo(7));
            m.Settle(1, Corner(3)); // cuts the loop, both halves remain joined through edge 1
            Assert.That(Placement.LongestRoad(m.State, 0), Is.EqualTo(6));
        }

        [Test]
        public void LongestRoadTitle_IsWonAtFive_KeptOnATie_AndLostWhenCut()
        {
            TestMatch m = new TestMatch().InMain();
            for (int i = 0; i < 4; i++) m.Road(0, Center.Edge(i));
            m.Hand(0, 5, 5);
            var events = m.Do(new BuildRoad(0, Center.Edge(4)));
            Assert.That(events.OfType<TitleChanged>().Single().Player, Is.Zero);
            Assert.That(m.State.PublicPoints(0), Is.EqualTo(2));

            // Player 1 reaches the same length somewhere else.
            HexCoord far = new HexCoord(2, 0);
            for (int i = 0; i < 4; i++) m.Road(1, far.Edge(i + 4));
            m.State.CurrentPlayer = 1;
            m.Hand(1, 5, 5);
            m.Do(new BuildRoad(1, far.Edge(2)));
            Assert.That(m.State.Players[1].LongestRoad, Is.EqualTo(5));
            Assert.That(m.State.LongestRoadHolder, Is.Zero, "a tie keeps the holder");
            m.Do(new BuildRoad(1, far.Corner(2).TouchingEdges().Single(e => !e.Touches(far.Corner(1)) && !e.Touches(far.Corner(3)))));
            Assert.That(m.State.LongestRoadHolder, Is.EqualTo(1));

            // Player 2 settles on it, leaving pieces of four and two; player 0 has the longest again.
            VertexCoord cut = far.Corner(1);
            m.Road(2, cut.TouchingEdges().Single(e => !m.State.Roads.ContainsKey(e)));
            m.State.CurrentPlayer = 2;
            m.Hand(2, 1, 1, 1, 1);
            m.Do(new BuildSettlement(2, cut));
            Assert.That(m.State.LongestRoadHolder, Is.Zero);
        }

        // --- cards ---------------------------------------------------------------------------------------------------

        [Test]
        public void Cards_CannotBePlayedOnTheTurnTheyAreBought_NorTwoInATurn()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 0, 0, 1, 1, 1);
            m.State.Deck.Clear();
            m.State.Deck.Add(Levy);
            m.Refuse(Refusal.CardNotHeld, new PlayCard(0, Levy, resource: Ore));
            m.Do(new BuyCard(0));
            m.Refuse(Refusal.CardBoughtThisTurn, new PlayCard(0, Levy, resource: Ore));
            m.Hand(0, 0, 0, 1, 1, 1);
            m.Refuse(Refusal.DeckEmpty, new BuyCard(0));

            m.State.PlayerArray[0].FreshCards.Clear();
            m.State.PlayerArray[0].CardList.Add(Levy);
            m.Hand(1, 0, 0, 0, 0, 5);
            m.Hand(2, 0, 0, 0, 0, 1);
            m.Do(new PlayCard(0, Levy, resource: Ore));
            Assert.That(m.State.Players.Select(p => p.Hand[Ore]), Is.EqualTo(new[] { 4, 3, 0 }), "two each at most");
            m.Refuse(Refusal.CardAlreadyPlayed, new PlayCard(0, Levy, resource: Ore));
        }

        [Test]
        public void Windfall_TakesExactlyTwo_IfTheBankHasThem()
        {
            TestMatch m = new TestMatch().InMain();
            m.State.PlayerArray[0].CardList.Add(Windfall);
            m.Hand(1, 0, 0, 0, 0, 19);
            m.Refuse(Refusal.InvalidAmount, new PlayCard(0, Windfall, Bundle.Of(Timber, 3)));
            m.Refuse(Refusal.InvalidAmount, new PlayCard(0, Windfall, new Bundle(3, -1)));
            m.Refuse(Refusal.BankCannotPay, new PlayCard(0, Windfall, new Bundle(1, 0, 0, 0, 1)));
            m.Do(new PlayCard(0, Windfall, new Bundle(1, 0, 1)));
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(new Bundle(1, 0, 1)));
        }

        [Test]
        public void RoadCard_GivesTwoFreeRoads_ThenRoadsCostAgain()
        {
            TestMatch m = new TestMatch().InMain();
            m.State.PlayerArray[0].CardList.Add(Roads);
            m.Refuse(Refusal.CardNotPlayable, new PlayCard(0, Roads)); // nowhere to build
            m.Settle(0, Corner(0));
            m.Do(new PlayCard(0, Roads));
            m.Do(new BuildRoad(0, Center.Edge(0)));
            m.Do(new BuildRoad(0, Center.Edge(1)));
            m.Refuse(Refusal.NotEnoughResources, new BuildRoad(0, Center.Edge(2)));
        }

        [Test]
        public void WindfallAndLevy_CanBePlayedBeforeRolling()
        {
            foreach (int card in new[] { Windfall, Levy })
            {
                TestMatch m = new TestMatch().BeforeRoll();
                m.State.PlayerArray[0].CardList.AddRange(new[] { card, Windfall });
                m.Hand(1, 0, 0, 0, 0, 3);
                m.Do(card == Levy ? new PlayCard(0, card, resource: Ore) : new PlayCard(0, card, Bundle.Of(Ore, 2)));
                Assert.That(m.State.Players[0].Hand, Is.EqualTo(Bundle.Of(Ore, 2)));
                Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Roll), "the roll still has to happen");
                m.Refuse(Refusal.CardAlreadyPlayed, new PlayCard(0, Windfall, Bundle.Of(Ore, 2)));
                m.Do(new RollDice(0));
            }
        }

        [Test]
        public void FreeRoads_CanBePlacedBeforeRolling_ButNothingElseCanBeBuilt()
        {
            TestMatch m = new TestMatch().BeforeRoll();
            m.State.PlayerArray[0].CardList.Add(Roads);
            m.Settle(0, Corner(0));
            m.Hand(0, 5, 5, 5, 5, 5);
            m.Refuse(Refusal.WrongPhase, new BuildRoad(0, Center.Edge(0)));
            m.Do(new PlayCard(0, Roads));
            m.Refuse(Refusal.WrongPhase, new BuildCity(0, Corner(0)));
            m.Refuse(Refusal.WrongPhase, new BuyCard(0));
            m.Do(new BuildRoad(0, Center.Edge(0)));
            m.Do(new BuildRoad(0, Center.Edge(1)));
            Assert.That(m.State.Players[0].Hand.Total, Is.EqualTo(25), "both were free");
            m.Refuse(Refusal.WrongPhase, new BuildRoad(0, Center.Edge(2)));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Roll));
        }

        [Test]
        public void FreeRoads_LeftOverAtTheRoll_CanStillBePlaced()
        {
            TestMatch m = new TestMatch(change: r => r.DieWeights = new[] { 0, 0, 1, 0, 0, 0 }).BeforeRoll(); // always 3 and 3
            m.State.PlayerArray[0].CardList.Add(Roads);
            m.Settle(0, Corner(0));
            m.Do(new PlayCard(0, Roads));
            m.Do(new RollDice(0));
            m.Hand(0);
            Assert.That(m.State.FreeRoads, Is.EqualTo(2));
            m.Do(new BuildRoad(0, Center.Edge(0)));
        }

        [Test]
        public void Patrol_CanBePlayedBeforeRolling_AndTheThirdTakesTheWatch()
        {
            TestMatch m = new TestMatch().BeforeRoll();
            m.State.PlayerArray[0].CardList.AddRange(new[] { Patrol, Windfall });
            m.State.PlayerArray[0].PatrolsPlayed = 2;
            var events = m.Do(new PlayCard(0, Patrol));
            Assert.That(events.OfType<TitleChanged>().Single().Title, Is.EqualTo(MatchTitle.Watch));
            m.Do(new MoveRaider(0, HexCoord.Direction(1)));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Roll), "the roll still has to happen");

            m.State.PlayerArray[1].PatrolsPlayed = 2;
            m.State.PlayerArray[1].CardList.AddRange(new[] { Patrol, Patrol });
            m.State.CurrentPlayer = 1;
            m.State.CardPlayedThisTurn = false;
            m.Do(new PlayCard(1, Patrol));
            Assert.That(m.State.WatchHolder, Is.Zero, "a tie keeps the holder");
            m.Do(new MoveRaider(1, HexCoord.Direction(2)));
            m.State.CardPlayedThisTurn = false;
            m.Do(new PlayCard(1, Patrol));
            Assert.That(m.State.WatchHolder, Is.EqualTo(1));
        }

        // --- trading -------------------------------------------------------------------------------------------------

        [Test]
        public void BankTrade_UsesTheBestHarbour()
        {
            EdgeCoord coast = Board().Topology.Edges.First(e => Board().Topology.IsCoastal(e));
            var harbors = new[] { new Harbor(coast, new ResourceId("ore"), 2) };
            TestMatch m = new TestMatch(harbors: harbors).InMain();
            m.Hand(0, 4, 0, 0, 0, 2);
            m.Refuse(Refusal.InvalidRatio, new TradeWithBank(0, Bundle.Of(Ore, 2), Bundle.Of(Grain, 1)));
            m.Refuse(Refusal.InvalidRatio, new TradeWithBank(0, Bundle.Of(Timber, 4), Bundle.Of(Grain, 2)));
            m.Refuse(Refusal.InvalidAmount, new TradeWithBank(0, Bundle.Of(Timber, 4), Bundle.Of(Timber, 1)));
            m.Refuse(Refusal.InvalidAmount, new TradeWithBank(0, new Bundle(4, -4), Bundle.Of(Grain, 1)));
            m.Settle(0, coast.Start);
            Assert.That(m.State.BankRatioFor(0, Ore), Is.EqualTo(2));
            Assert.That(m.State.BankRatioFor(0, Timber), Is.EqualTo(4));
            m.Do(new TradeWithBank(0, new Bundle(4, 0, 0, 0, 2), new Bundle(0, 0, 2))); // two deals at once
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(Bundle.Of(Grain, 2)));
            TestBank(m);
        }

        [Test]
        public void PlayerTrade_IsAllOrNothing_AndOnlyInvitedPlayersMayAnswer()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 2);
            m.Hand(1, 0, 1);
            m.Hand(2, 0, 1);
            m.Refuse(Refusal.NotEnoughResources, new OfferTrade(0, Bundle.Of(Ore, 1), Bundle.Of(Clay, 1), new[] { 1 }));
            m.Refuse(Refusal.InvalidAmount, new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Empty, new[] { 1 }));
            m.Refuse(Refusal.InvalidPartner, new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 0 }));
            m.Refuse(Refusal.InvalidPartner, new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new int[0]));
            m.Refuse(Refusal.InvalidPartner, new OfferTrade(1, Bundle.Of(Clay, 1), Bundle.Of(Timber, 1), new[] { 2 }));

            m.Do(new OfferTrade(0, Bundle.Of(Timber, 2), Bundle.Of(Clay, 1), new[] { 1 }));
            int id = m.State.Offers[0].Id;
            m.Refuse(Refusal.OfferNotFound, new AnswerTrade(2, id, true));
            m.Refuse(Refusal.OfferNotFound, new AnswerTrade(0, id, true));
            m.Refuse(Refusal.OfferNotFound, new CancelTrade(1, id));
            m.Do(new AnswerTrade(1, id, true));
            Assert.That(m.State.Players[0].Hand, Is.EqualTo(Bundle.Of(Clay, 1)));
            Assert.That(m.State.Players[1].Hand, Is.EqualTo(Bundle.Of(Timber, 2)));
            m.Refuse(Refusal.OfferNotFound, new AnswerTrade(1, id, true));
            TestBank(m);
        }

        [Test]
        public void Offers_CloseWhenDeclined_Unpayable_OrAtTheEndOfTheTurn()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 1, 1);
            m.Hand(1, 0, 0, 1);
            m.Settle(0, Corner(0));
            var both = new[] { 1, 2 };
            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Grain, 1), both));
            m.Do(new AnswerTrade(1, 1, false));
            Assert.That(m.State.SeatToAct, Is.EqualTo(2));
            m.Refuse(Refusal.NotEnoughResources, new AnswerTrade(2, 1, true));
            var events = m.Do(new AnswerTrade(2, 1, false));
            Assert.That(events.OfType<TradeClosed>().Count(), Is.EqualTo(1));
            Assert.That(m.State.Offers, Is.Empty);

            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Grain, 1), both));
            m.Do(new BuildRoad(0, Center.Edge(0))); // spends the timber
            Assert.That(m.State.Offers, Is.Empty);

            m.Hand(0, 1);
            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Grain, 1), both));
            m.Do(new EndTurn(0));
            Assert.That(m.State.Offers, Is.Empty);
        }

        [Test]
        public void Counteroffer_ReplacesTheAnswer_AndGoesToTheProposer()
        {
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 3);
            m.Hand(1, 0, 1);
            m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1, 2 }));
            m.Refuse(Refusal.OfferNotFound, new OfferTrade(1, Bundle.Of(Clay, 1), Bundle.Of(Timber, 3), new[] { 0 }, 99));
            m.Do(new OfferTrade(1, Bundle.Of(Clay, 1), Bundle.Of(Timber, 3), new[] { 0 }, 1));
            Assert.That(m.State.SeatToAct, Is.Zero, "the proposer answers the counteroffer first");
            Assert.That(m.State.Offers[1].Waiting, Is.EqualTo(new[] { 2 }));
            m.Do(new AnswerTrade(0, 2, true));
            Assert.That(m.State.Players[1].Hand, Is.EqualTo(Bundle.Of(Timber, 3)));
            Assert.That(m.State.Offers, Is.Empty, "the first offer can no longer be paid");
        }

        [Test]
        public void Trading_CanBeTurnedOff_AndOffersAreLimited()
        {
            TestMatch off = new TestMatch(change: r => r.PlayerTrading = false).InMain();
            off.Hand(0, 1);
            off.Refuse(Refusal.TradingDisabled, new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1 }));
            TestMatch m = new TestMatch().InMain();
            m.Hand(0, 1);
            for (int i = 0; i < 3; i++) m.Do(new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1 }));
            m.Refuse(Refusal.TooManyOffers, new OfferTrade(0, Bundle.Of(Timber, 1), Bundle.Of(Clay, 1), new[] { 1 }));
        }

        // --- victory -------------------------------------------------------------------------------------------------

        [Test]
        public void SecretPointsWin_ButOnlyOnYourOwnTurn()
        {
            TestMatch m = new TestMatch(change: r => r.VictoryTarget = 2).InMain();
            m.Settle(1, Corner(0));
            m.State.PlayerArray[1].CardList.Add(Landmark);
            Assert.That(m.State.PublicPoints(1), Is.EqualTo(1));
            Assert.That(m.State.TotalPoints(1), Is.EqualTo(2));
            var events = m.Do(new EndTurn(0));
            Assert.That(events.OfType<MatchWon>().Single().Player, Is.EqualTo(1));
            Assert.That(m.State.Phase, Is.EqualTo(MatchPhase.Finished));
            m.Refuse(Refusal.MatchOver, new RollDice(1));
            m.Refuse(Refusal.MatchOver, new BuyCard(0));
        }

        [Test]
        public void ReachingTheTargetOnSomeoneElsesTurn_Waits()
        {
            TestMatch m = new TestMatch(change: r => r.VictoryTarget = 2).InMain();
            m.Settle(1, Corner(0), BuildingKind.City);
            m.Hand(0, 4);
            m.Do(new TradeWithBank(0, Bundle.Of(Timber, 4), Bundle.Of(Ore, 1)));
            Assert.That(m.State.Winner, Is.EqualTo(-1));
        }

        // --- rules, dice and snapshots -------------------------------------------------------------------------------

        [Test]
        public void ImpossibleRules_AreRejected()
        {
            Assert.That(TestMatch.Rules().Validate(), Is.Null);
            Assert.Throws<ArgumentException>(() => new TestMatch(change: r => r.RoadCost = Bundle.Empty));
            Assert.Throws<ArgumentException>(() => new TestMatch(change: r => r.DieWeights = new[] { 0, 0, 0, 0, 0, 0 }));
            Assert.Throws<ArgumentException>(() => new TestMatch(change: r => r.VictoryTarget = 0));
            Assert.Throws<ArgumentException>(() => new TestMatch(1));
            Assert.Throws<ArgumentException>(() => new TestMatch(7));
        }

        [Test]
        public void SecureDice_FollowTheExpectedDistribution()
        {
            var engine = new MatchEngine(Board(), TestMatch.Rules(), new[] { "A", "B" }, new SecureRandomSource());
            var counts = new int[13];
            const int rolls = 36000;
            for (int i = 0; i < rolls; i++)
            {
                engine.State.Phase = MatchPhase.Roll;
                engine.State.Turn = 1;
                Assert.That(engine.Execute(new RollDice(engine.State.CurrentPlayer)).Accepted);
                counts[engine.State.DieA + engine.State.DieB]++;
            }
            // Six standard deviations: a correct source fails about once in a hundred million runs.
            for (int sum = 2; sum <= 12; sum++)
            {
                double p = sum == 7 ? 6 / 36.0 : DiceOdds.Pips(sum) / 36.0;
                Assert.That(counts[sum], Is.EqualTo(rolls * p).Within(6 * Math.Sqrt(rolls * p * (1 - p))), $"sum {sum}");
            }
        }

        [Test]
        public void DieWeights_CanRemoveAFace()
        {
            TestMatch m = new TestMatch(change: r => r.DieWeights = new[] { 0, 0, 1, 0, 0, 0 }).BeforeRoll();
            m.Do(new RollDice(0));
            Assert.That((m.State.DieA, m.State.DieB), Is.EqualTo((3, 3)));
        }

        [Test]
        public void Snapshot_RefusesAnotherBoardOrGarbage()
        {
            TestMatch m = new TestMatch().InMain();
            byte[] data = MatchSnapshot.Write(m.State);
            var other = new BoardState(8, Board().Tiles, null);
            Assert.Throws<System.IO.InvalidDataException>(() => MatchSnapshot.Read(data, other, m.State.Rules));
            data[0] = 99;
            Assert.Throws<System.IO.InvalidDataException>(() => MatchSnapshot.Read(data, m.State.Board, m.State.Rules));
        }
    }
}
