using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.DevTools;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>The online room without a network: joining, starting, playing, leaving, returning and misbehaving.</summary>
    public class RoomTests
    {
        // --- waiting room --------------------------------------------------------------------------------------------

        [Test]
        public void Members_SeeEachOther_WithCleanAndUniqueNames()
        {
            var room = new TestRoom();
            var a = room.Join("Ana");
            room.Join("Ana");
            room.Join("  \n\u202EBo\t ");
            room.Join("");
            room.Join("A very long name indeed");
            var last = room.Join("A very long name indeed");
            string[] names = a.Client.Room.Members.Select(m => m.Name).ToArray();
            Assert.That(names, Is.EqualTo(new[] { "Ana", "Ana 2", "Bo", "Player", "A very long na", "A very long 2" }));
            Assert.That(last.Client.Room.Members.Select(m => m.Name), Is.EqualTo(names));
            Assert.That(a.Client.IsOwner);
            Assert.That(last.Client.IsOwner, Is.False);
        }

        [Test]
        public void AFullRoom_AnotherVersion_AndARunningMatch_AreRefusedWithAReason()
        {
            var full = new TestRoom();
            for (int i = 0; i < 6; i++) full.Join("P");
            Assert.That(full.Join("late").Rejected, Is.EqualTo(RejectReason.RoomFull));

            var other = new TestRoom();
            var stranger = other.Connect();
            var newer = new TestRoom { Version = 2 };
            byte[] hello = null;
            new RoomClient(newer, m => hello = m).Introduce("x", "");
            other.Host.Receive(stranger.Connection, hello);
            other.Deliver();
            Assert.That(stranger.Rejected, Is.EqualTo(RejectReason.OtherVersion));
            Assert.That(stranger.Open, Is.False);

            var running = new TestRoom();
            running.Start(2);
            Assert.That(running.Join("late").Rejected, Is.EqualTo(RejectReason.MatchRunning));
            Assert.That(running.Join("thief", new string('A', 32)).Rejected, Is.EqualTo(RejectReason.SeatGone));
        }

        [Test]
        public void OnlyTheOwner_ChangesSettings_RemovesMembers_AndStarts()
        {
            var room = new TestRoom();
            var a = room.Join("A");
            var b = room.Join("B");
            var c = room.Join("C");
            b.Client.ChangeSettings(99, 60);
            b.Client.Remove(a.Client.Id);
            b.Client.SetReady(true);
            c.Client.SetReady(true);
            b.Client.StartMatch();
            room.Deliver();
            Assert.That(room.Host.InMatch, Is.False);
            Assert.That(a.Client.Room.Seed, Is.EqualTo(5));
            Assert.That(a.Client.Room.Members.Count, Is.EqualTo(3));

            a.Client.ChangeSettings(99, 17); // not one of the limits
            room.Deliver();
            Assert.That(c.Client.Room.Seed, Is.EqualTo(5));
            a.Client.ChangeSettings(99, 60);
            room.Deliver();
            Assert.That((c.Client.Room.Seed, c.Client.Room.TurnSeconds), Is.EqualTo((99u, 60)));
            Assert.That(c.Client.Room.Members.Any(m => m.Ready), Is.False, "new settings need a new yes");
            a.Client.Remove(c.Client.Id);
            room.Deliver();
            Assert.That(c.Rejected, Is.EqualTo(RejectReason.Removed));
            Assert.That(b.Client.Room.Members.Count, Is.EqualTo(2));
            a.Client.StartMatch();
            room.Deliver();
            Assert.That(room.Host.InMatch, Is.False, "B is not ready");
            b.Client.SetReady(true);
            a.Client.StartMatch();
            room.Deliver();
            Assert.That(room.Host.InMatch);
        }

        [Test]
        public void LeavingTheWaitingRoom_FreesThePlace_AndPassesTheRoomOn()
        {
            var room = new TestRoom();
            var a = room.Join("A");
            var b = room.Join("B");
            a.Client.SayGoodbye();
            room.Deliver();
            Assert.That(b.Client.Room.Members.Single().Name, Is.EqualTo("B"));
            Assert.That(b.Client.IsOwner);
            room.Drop(b);
            Assert.That(room.Host.MemberCount, Is.Zero);
            Assert.That(room.Join("C").Client.IsOwner);
        }

        // --- playing -------------------------------------------------------------------------------------------------

        [Test]
        public void WholeMatches_AreDecidedFromFilteredCopies([Values(2, 4, 6)] int players)
        {
            var room = new TestRoom { Seed = (ulong)players };
            TestRoom.Copy[] all = room.Start(players);
            var script = new ScriptedPlayer(3);
            for (int i = 0; room.Host.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(20000));
                room.Step(all, script);
                for (int seat = 0; seat < players; seat++)
                    Assert.That(MatchSnapshot.Write(all[seat].State), Is.EqualTo(MatchSnapshot.Write(MatchView.For(room.Host.State, seat))));
            }
            Assert.That(all.All(c => c.Refusals.Count == 0), "a filtered copy is enough to play by the rules");
            Assert.That(all.Sum(c => c.Answers), Is.EqualTo(room.Host.State.Version));
            Assert.That(all.All(c => c.Events.OfType<MatchWon>().Count() == 1));
            Assert.That(room.Save, Is.Null, "a finished match is not offered for resuming");

            all[1].Client.ReturnToRoom();
            room.Deliver();
            Assert.That(room.Host.InMatch, "only the owner ends it");
            all[0].Client.ReturnToRoom();
            room.Deliver();
            Assert.That(all.All(c => !c.Client.InMatch));
            foreach (var c in all) c.Client.SetReady(true);
            all[0].Client.StartMatch();
            room.Deliver();
            Assert.That(all.All(c => c.Starts == 2), "the same people can play again");
        }

        [Test]
        public void NobodyActsForSomeoneElse()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            int turn = room.Host.State.CurrentPlayer, other = (turn + 1) % 3;
            byte[] before = MatchSnapshot.Write(room.Host.State);
            VertexCoord site = Placement.LegalSettlements(room.Host.State, turn)[0];
            // The command names the player on turn, but the seat follows from the connection.
            all[other].Client.Submit(new BuildSettlement(turn, site));
            room.Deliver();
            Assert.That(all[other].Refusals, Is.EqualTo(new[] { Refusal.NotYourTurn }));
            Assert.That(MatchSnapshot.Write(room.Host.State), Is.EqualTo(before));
            Assert.That(all[turn].Refusals, Is.Empty, "a refusal is nobody else's business");
        }

        [Test]
        public void EveryCommand_AndEveryEvent_SurvivesTheTrip()
        {
            var commands = new MatchCommand[]
            {
                new RollDice(1), new EndTurn(1), new BuildRoad(1, new HexCoord(2, -1).Edge(4)), new BuildSettlement(1, HexCoord.Zero.Corner(3)),
                new BuildCity(1, HexCoord.Zero.Corner(1)), new BuyCard(1), new PlayCard(1, 3, new Bundle(1, 0, 1), 4), new DiscardResources(1, new Bundle(0, 2)),
                new MoveRaider(1, new HexCoord(-1, 2), 2), new TradeWithBank(1, Bundle.Of(0, 4), Bundle.Of(4, 1)),
                new OfferTrade(1, Bundle.Of(1, 1), Bundle.Of(2, 3), new[] { 0, 2 }, 7), new AnswerTrade(1, 5, true), new CancelTrade(1, 6)
            };
            var events = new MatchEvent[]
            {
                new TurnStarted { Player = 1, Turn = 2 }, new DiceRolled { Player = 1, DieA = 2, DieB = 6 },
                new ResourcesProduced { Player = 1, Hex = new HexCoord(1, 2), Gained = Bundle.Of(3, 2) }, new BankRanShort { Resource = 4 },
                new RoadBuilt { Player = 1, Edge = HexCoord.Zero.Edge(5) }, new SettlementBuilt { Player = 2, Vertex = HexCoord.Zero.Corner(4) },
                new CityBuilt { Player = 2, Vertex = HexCoord.Zero.Corner(2) }, new CardBought { Player = 3, Card = 4 },
                new CardPlayed { Player = 1, Card = 2, Gained = Bundle.Of(1, 5) }, new ResourcesDiscarded { Player = 2, Lost = new Bundle(1, 2, 3) },
                new RaiderMoved { Player = 1, From = HexCoord.Zero, To = new HexCoord(1, 1) }, new ResourceStolen { Thief = 1, Victim = 2, Resource = 3 },
                new BankTraded { Player = 1, Gave = Bundle.Of(0, 3), Took = Bundle.Of(1, 1) },
                new TradeOffered { Offer = 9, From = 1, Give = Bundle.Of(0, 1), Want = Bundle.Of(1, 2), To = new[] { 2, 3 } },
                new TradeDeclined { Offer = 9, Player = 2 }, new TradeClosed { Offer = 9, From = 1 },
                new TradeCompleted { Offer = 9, From = 1, With = 3, Gave = Bundle.Of(0, 1), Took = Bundle.Of(1, 2) },
                new TitleChanged { Title = MatchTitle.Watch, Player = -1 }, new MatchWon { Player = 1, Points = 10 }
            };
            Assert.That(commands.Select(c => c.GetType()), Is.EquivalentTo(Kinds(typeof(MatchCommand))), "a command has no test");
            Assert.That(events.Select(e => e.GetType()), Is.EquivalentTo(Kinds(typeof(MatchEvent))), "an event has no test");
            foreach (MatchCommand c in commands) Assert.That(Describe(Trip(w => MatchWire.Write(w, c), r => MatchWire.ReadCommand(r, 1))), Is.EqualTo(Describe(c)));
            List<MatchEvent> read = Trip(w => MatchWire.Write(w, events), MatchWire.ReadEvents);
            Assert.That(read.Select(Describe), Is.EqualTo(events.Select(Describe)));
        }

        private static IEnumerable<Type> Kinds(Type parent) => parent.Assembly.GetTypes().Where(t => t.IsSubclassOf(parent));

        private static T Trip<T>(Action<BinaryWriter> write, Func<BinaryReader, T> read)
        {
            var stream = new MemoryStream();
            write(new BinaryWriter(stream));
            stream.Position = 0;
            T result = read(new BinaryReader(stream));
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
            return result;
        }

        /// <summary>Every public field and property with its value, so a member added later is compared too.</summary>
        private static string Describe(object o)
        {
            string Value(object v) => v is IEnumerable<int> list ? string.Join(",", list)
                : v is Bundle b ? string.Join(",", Enumerable.Range(0, 8).Select(i => b[i])) : v?.ToString();
            return o.GetType().Name + " " + string.Join(" ", o.GetType().GetFields().Select(f => f.Name + "=" + Value(f.GetValue(o)))
                .Concat(o.GetType().GetProperties().Select(p => p.Name + "=" + Value(p.GetValue(o)))));
        }

        // --- dropping out and coming back ----------------------------------------------------------------------------

        [Test]
        public void ALostPlayer_ReturnsToTheSameSeat_WithTheSameHand()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Turn > 6 && s.Players[1].Hand.Total > 0);
            string token = all[1].Client.Token;
            room.Drop(all[1]);
            Assert.That(all[0].Client.Presence.Connected, Is.EqualTo(new[] { true, false, true }));

            var back = room.Join("another name", token);
            Assert.That(back.Client.Seat, Is.EqualTo(1));
            Assert.That(back.State.Players[1].Hand, Is.EqualTo(room.Host.State.Players[1].Hand));
            Assert.That(back.State.Players[1].Name, Is.EqualTo("P1"));
            Assert.That(all[0].Client.Presence.Connected, Is.All.True);
            all[1] = back;
            room.PlayUntil(all, script, s => s.Turn > 12);
        }

        [Test]
        public void ReturningBeforeTheOldConnectionTimesOut_ReplacesIt()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(2);
            var back = room.Join("", all[1].Client.Token);
            Assert.That(all[1].Rejected, Is.EqualTo(RejectReason.SeatTakenOver));
            Assert.That(all[1].Open, Is.False);
            room.Host.Disconnected(all[1].Connection); // the late notice of the old connection must not free the seat
            room.Deliver();
            Assert.That(back.Open);
            Assert.That(all[0].Client.Presence.Connected, Is.All.True);
        }

        [Test]
        public void ReturningInTheWaitingRoom_KeepsThePlace()
        {
            var room = new TestRoom();
            var a = room.Join("A");
            var b = room.Join("B");
            var back = room.Join("", a.Client.Token);
            Assert.That(a.Open, Is.False);
            Assert.That(b.Client.Room.Members.Select(m => m.Name), Is.EqualTo(new[] { "A", "B" }));
            Assert.That(back.Client.IsOwner);
        }

        [Test]
        public void AnAbsentPlayer_HoldsUpTheMatchForAWhile_AndIsThenPassedOver()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Phase == MatchPhase.Roll && s.CurrentPlayer == 1);
            int version = room.Host.State.Version, turn = room.Host.State.Turn;
            Bundle hand = room.Host.State.Players[1].Hand;
            room.Drop(all[1]);
            room.Wait(RoomHost.AbsentSeconds - 1);
            Assert.That(room.Host.State.Version, Is.EqualTo(version), "the others wait first");
            Assert.That(all[0].Client.Presence.Remaining[1], Is.GreaterThan(0));
            for (int i = 0; room.Host.State.Turn == turn; i++)
            {
                Assert.That(i, Is.LessThan(100));
                room.Wait(2);
                if (room.Host.State.SeatToAct != 1) room.Step(all, script); // others may have to discard
            }
            Assert.That(room.Host.State.CurrentPlayer, Is.EqualTo(2));
            Assert.That(room.Host.State.Roads.Count, Is.EqualTo(all[0].State.Roads.Count));

            // From now on the absent seat answers without another long wait, until its player is back.
            room.PlayUntilPresent(all, script, 1);
            var back = room.Join("", all[1].Client.Token);
            version = room.Host.State.Version;
            room.Wait(RoomHost.AbsentSeconds * 3);
            Assert.That(room.Host.State.Version, Is.EqualTo(version), "nobody acts for a player who is present when there is no limit");
            Assert.That(back.State.CurrentPlayer, Is.EqualTo(1));
        }

        [Test]
        public void LeavingAMatch_LetsTheOthersGoOnAtOnce_AndCanBeUndone()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(2);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Phase == MatchPhase.Roll && s.CurrentPlayer == 1);
            int version = room.Host.State.Version;
            all[1].Client.SayGoodbye();
            room.Deliver();
            room.Wait(2);
            Assert.That(room.Host.State.Version, Is.GreaterThan(version));
            Assert.That(room.Join("", all[1].Client.Token).Client.Seat, Is.EqualTo(1));
        }

        [Test]
        public void WithNobodyConnected_TheMatchWaits()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(2);
            foreach (var c in all) room.Drop(c);
            int version = room.Host.State.Version;
            room.Wait(500, 5);
            Assert.That(room.Host.State.Version, Is.EqualTo(version));
        }

        /// <summary>The stand-in alone must get any position to the next turn, whatever phase the player left in.</summary>
        [Test]
        public void TheStandIn_NeverGetsStuck([Values(1, 2, 3)] int seed)
        {
            var room = new TestRoom { Seed = (ulong)seed };
            TestRoom.Copy[] all = room.Start(4);
            for (int i = 1; i < 4; i++) all[i].Client.SayGoodbye();
            room.Deliver();
            var script = new ScriptedPlayer((ulong)seed);
            for (int i = 0; room.Host.State.Turn < 120 && room.Host.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(5000), $"stuck in {room.Host.State.Phase}");
                if (room.Host.State.WaitsFor(0) && room.Host.State.SeatToAct == 0) room.Step(all, script);
                else room.Wait(1.5, 1.5);
                TestMatch.CheckConservation(room.Host.State, all[0].Events.OfType<CardPlayed>().Count());
            }
        }

        // --- time ----------------------------------------------------------------------------------------------------

        [Test]
        public void ATurnThatTakesTooLong_IsEnded_AndOffersDoNotBuyTime()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3, 60);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Phase == MatchPhase.Main && s.Offers.Count == 0 && s.Players[s.CurrentPlayer].Hand.Total > 0
                                             && s.SeatToAct == s.CurrentPlayer);
            MatchState s = room.Host.State;
            int me = s.CurrentPlayer, turn = s.Turn, other = (me + 1) % 3;
            int give = Enumerable.Range(0, 5).First(r => s.Players[me].Hand[r] > 0), want = (give + 1) % 5;
            double waited = 0;
            while (s.Turn == turn)
            {
                Assert.That(waited, Is.LessThan(70), "offers must not extend the turn");
                if (s.Offers.Count == 0) all[me].Client.Submit(new OfferTrade(me, Bundle.Of(give, 1), Bundle.Of(want, 1), new[] { other }));
                else all[me].Client.Submit(new CancelTrade(me, s.Offers[0].Id));
                room.Wait(1);
                waited++;
            }
            Assert.That(waited, Is.GreaterThan(30));
            Assert.That(s.Offers, Is.Empty);
        }

        [Test]
        public void AnUnansweredOffer_IsDeclinedForThePlayer()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3, 300);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Offers.Count > 0);
            MatchState s = room.Host.State;
            int asked = s.Offers[0].WaitingList[0], turn = s.Turn;
            Assert.That(all[asked].Client.Presence.Remaining[asked], Is.InRange(20f, 30f));
            room.Wait(40);
            Assert.That(s.Offers, Is.Empty);
            Assert.That(s.Turn, Is.EqualTo(turn), "the player on turn has more time than those who answer");
        }

        [Test]
        public void ABusyTrader_CannotHoldUpAnAbsentPlayersTurn()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Phase == MatchPhase.Main && s.CurrentPlayer == 1 && s.Offers.Count == 0 && s.Players[1].Hand.Total > 0
                                             && s.Players[2].Hand.Total > 0);
            MatchState state = room.Host.State;
            int turn = state.Turn, give = Enumerable.Range(0, 5).First(r => state.Players[1].Hand[r] > 0);
            int counter = Enumerable.Range(0, 5).First(r => state.Players[2].Hand[r] > 0), want = (counter + 1) % 5;
            all[1].Client.Submit(new OfferTrade(1, Bundle.Of(give, 1), Bundle.Of((give + 1) % 5, 1), new[] { 0, 2 }));
            all[1].Client.Submit(new OfferTrade(1, Bundle.Of(give, 1), Bundle.Of((give + 2) % 5, 1), new[] { 0, 2 }));
            all[1].Client.Submit(new OfferTrade(1, Bundle.Of(give, 1), Bundle.Of((give + 3) % 5, 1), new[] { 0, 2 }));
            room.Deliver();
            void Pester()
            {
                TradeOffer open = state.Offers.FirstOrDefault(o => o.From == 1 && o.Waiting.Contains(2));
                if (open != null) all[2].Client.Submit(new OfferTrade(2, Bundle.Of(counter, 1), Bundle.Of(want, 1), new[] { 1 }, open.Id));
            }
            Pester();
            all[1].Client.SayGoodbye();
            room.Deliver();
            Assert.That(state.OfferFor(1), Is.Not.Null, "a counteroffer waits for the absent player");
            for (int i = 0; i < 6 && state.Turn == turn; i++)
            {
                room.Wait(0.5);
                if (state.OfferFor(1) == null) Pester();
            }
            Assert.That(state.Turn, Is.EqualTo(turn + 1));
        }

        [Test]
        public void AnAbsentPartner_CannotBeUsedToStretchATurn()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3, 60);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Phase == MatchPhase.Main && s.CurrentPlayer == 1 && s.Offers.Count == 0 && s.Players[1].Hand.Total > 0);
            MatchState state = room.Host.State;
            int turn = state.Turn, give = Enumerable.Range(0, 5).First(r => state.Players[1].Hand[r] > 0);
            all[0].Client.SayGoodbye();
            for (int second = 0; state.Turn == turn; second++)
            {
                Assert.That(second, Is.LessThan(65));
                if (state.Offers.Count < 3) all[1].Client.Submit(new OfferTrade(1, Bundle.Of(give, 1), Bundle.Of((give + 1) % 5, 1), new[] { 0 }));
                room.Wait(1, 0.25);
            }
        }

        // --- the host's computer stops -------------------------------------------------------------------------------

        [Test]
        public void ASavedMatch_ContinuesOnANewHost()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3, 90);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Turn > 10 && s.Phase == MatchPhase.Main && s.SeatToAct == 1);
            byte[] before = MatchSnapshot.Write(room.Host.State);

            room.Use(RoomHost.Restore(room.Save, room, room, room.Dice, out string ownerToken));
            Assert.That(ownerToken, Is.EqualTo(all[0].Client.Token));
            Assert.That(MatchSnapshot.Write(room.Host.State), Is.EqualTo(before));
            TestRoom.Copy[] back = { room.Join("", ownerToken), null, null };
            Assert.That(back[0].Client.IsOwner);
            room.Wait(RoomHost.AbsentSeconds + 5);
            Assert.That(MatchSnapshot.Write(room.Host.State), Is.EqualTo(before), "after a restart everyone gets more time to return");
            for (int i = 1; i < 3; i++) back[i] = room.Join("", all[i].Client.Token);
            Assert.That(back.Select(c => c.Client.Seat), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(back.All(c => c.Client.Room.TurnSeconds == 90));
            room.PlayUntil(back, script, s => s.Turn > 14);
        }

        [Test]
        public void AGuestTakesOver_AndALostHostHasAsLongToComeBackAsAnyoneElse([Values] bool choseToLeave)
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(all, script, s => s.Turn > 3 && s.Phase == MatchPhase.Roll && s.CurrentPlayer == 0);
            int version = room.Host.State.Version;
            const float Gone = 10; // seconds the election took
            room.Use(RoomHost.Migrate(room.Host.MigrationSave(), room, room, room.Dice, all[1].Client.Token, choseToLeave ? null : Gone));
            TestRoom.Copy[] back = { null, room.Join("", all[1].Client.Token), room.Join("", all[2].Client.Token) };
            Assert.That(back[1].Client.IsOwner);
            room.Wait(5);
            if (choseToLeave)
            {
                Assert.That(room.Host.State.Version, Is.GreaterThan(version), "nobody waits for who said goodbye");
                return;
            }
            room.Wait(RoomHost.AbsentSeconds - Gone - 6);
            Assert.That(room.Host.State.Version, Is.EqualTo(version), "the others wait first");
            back[0] = room.Join("", all[0].Client.Token);
            Assert.That(back[0].Client.Seat, Is.EqualTo(0));
            Assert.That(back[0].Client.IsOwner, Is.False);
            room.PlayUntil(back, script, s => s.Turn > 8);
        }

        [Test]
        public void PausingDuringATradeKeepsEveryHandAndClockAndRotatesInvites()
        {
            var room = new TestRoom();
            var players = room.Start(3, 300);
            var script = new ScriptedPlayer(5);
            room.PlayUntil(players, script, s => s.Offers.Count > 0);
            room.Wait(5);
            var original = MatchSnapshot.Write(room.Host.State);
            var views = players.Select(p => MatchSnapshot.Write(p.State)).ToArray();
            int asked = room.Host.State.Offers[0].WaitingList[0];
            // Step advances 0.2 s after sending the offer. Wait advances a further 5 s.
            float remaining = players[asked].Client.Presence.Remaining[asked] - 5.2f;

            room.Use(RoomHost.Reopen(room.Host.MigrationSave(), room, room, room.Dice, out string owner));
            var back = new TestRoom.Copy[3];
            back[0] = room.Join("", owner);
            for (int i = 2; i > 0; i--)
            {
                Assert.That(room.Join("", players[i].Client.Token).Rejected, Is.EqualTo(RejectReason.SeatGone));
                string invite = room.Host.SeatInvitation(players[i].Client.Id);
                Assert.That(invite, Is.Not.Null.And.Not.Empty);
                back[i] = room.Join("", invite);
                Assert.That(room.Join("", invite).Rejected, Is.EqualTo(RejectReason.SeatGone));
            }
            room.Wait(40);
            back[0].Client.StartMatch();
            room.Deliver();
            Assert.That(MatchSnapshot.Write(room.Host.State), Is.EqualTo(original));
            for (int i = 0; i < back.Length; i++)
            {
                Assert.That(back[i].Client.Seat, Is.EqualTo(i));
                Assert.That(MatchSnapshot.Write(back[i].State), Is.EqualTo(views[i]));
            }
            Assert.That(back[asked].Client.Presence.Remaining[asked], Is.EqualTo(remaining).Within(.01f));
            room.Wait(31);
            Assert.That(room.Host.State.Offers, Is.Empty);
        }

        [Test]
        public void ADamagedSave_IsRefused()
        {
            var room = new TestRoom();
            room.Start(2);
            byte[] save = room.Save;
            for (int length = 0; length < save.Length; length += 3)
                Assert.Throws<InvalidDataException>(() => RoomHost.Restore(save.Take(length).ToArray(), room, room, room.Dice, out _), $"cut to {length}");
            for (int i = 0; i < save.Length; i++)
            {
                var changed = (byte[])save.Clone();
                changed[i] ^= 128;
                for (int k = i; k < i + 4 && k < save.Length && i % 2 == 0; k++) changed[k] = 255;
                try { RoomHost.Restore(changed, room, room, room.Dice, out _); }
                catch (InvalidDataException) { } // anything else fails the test
            }
            room.Version = 2;
            Assert.Throws<InvalidDataException>(() => RoomHost.Restore(save, room, room, room.Dice, out _));
        }

        // --- hostile clients -----------------------------------------------------------------------------------------

        [Test]
        public void Nonsense_ClosesTheConnection_AndHarmsNobody()
        {
            var room = new TestRoom();
            TestRoom.Copy[] all = room.Start(3);
            var random = new Random(4);
            byte[] before = MatchSnapshot.Write(room.Host.State);
            for (int i = 0; i < 3000; i++)
            {
                var junk = new byte[random.Next(0, 60)];
                random.NextBytes(junk);
                if (junk.Length > 0 && random.Next(2) == 0) junk[0] = (byte)random.Next(0, 10);
                var stranger = room.Connect();
                Assert.DoesNotThrow(() => room.Host.Receive(stranger.Connection, junk));
                room.Drop(stranger);
            }
            Assert.That(MatchSnapshot.Write(room.Host.State), Is.EqualTo(before));
            Assert.That(all.All(c => c.Open));

            room.Host.Receive(all[1].Connection, new byte[] { 6, 200 });
            room.Deliver();
            Assert.That(all[1].Open, Is.False);
            Assert.That(room.Host.InMatch);
        }

        [Test]
        public void AMessageWithATail_ChangesNothing()
        {
            var room = new TestRoom();
            var a = room.Join("A");
            byte[] sent = null;
            new RoomClient(room, m => sent = m).ChangeSettings(77, 60);
            room.Host.Receive(a.Connection, sent.Append((byte)0).ToArray());
            room.Deliver();
            Assert.That(a.Open, Is.False);
            Assert.That(room.Join("B").Client.Room.Seed, Is.EqualTo(5));
        }

        [Test]
        public void FloodsHugeMessagesAndSilence_AreCutOff()
        {
            var room = new TestRoom();
            var flood = room.Join("flood");
            for (int i = 0; i < 100; i++) flood.Client.SetReady(i % 2 == 0);
            room.Deliver();
            Assert.That(flood.Open, Is.False);

            var huge = room.Join("huge");
            room.Host.Receive(huge.Connection, new byte[RoomHost.LongestMessage + 1]);
            room.Deliver();
            Assert.That(huge.Open, Is.False);

            var silent = room.Connect();
            room.Wait(RoomHost.HelloSeconds + 1);
            Assert.That(silent.Open, Is.False);
            TestRoom.Copy[] strangers = Enumerable.Range(0, 200).Select(_ => room.Connect()).ToArray();
            room.Deliver();
            Assert.That(strangers.Count(c => c.Open), Is.LessThan(20), "strangers are limited");
            Assert.That(room.Join("late").Open, "and do not keep out a player");
        }

        [Test]
        public void ATextThatClaimsToBeHuge_CostsNothing()
        {
            var room = new TestRoom();
            foreach (byte[] length in new[] { new byte[] { 255, 255, 255, 255, 7 }, new byte[] { 255, 255, 255, 255, 15 }, new byte[] { 128, 128, 128, 128, 128, 1 } })
            {
                var stranger = room.Connect();
                byte[] hello = null;
                new RoomClient(room, m => hello = m).Introduce("", "");
                byte[] message = hello.Take(hello.Length - 2).Concat(length).Concat(new byte[200]).ToArray();
                long before = GC.GetTotalMemory(false);
                room.Host.Receive(stranger.Connection, message);
                Assert.That(GC.GetTotalMemory(false) - before, Is.LessThan(10_000_000));
                room.Deliver();
                Assert.That(stranger.Open, Is.False);
            }
        }
    }
}
