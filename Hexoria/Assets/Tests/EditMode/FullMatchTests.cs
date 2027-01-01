using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;
using Hexoria.DevTools;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>Whole matches played by scripted players, checking after every command that nothing leaks or drifts.</summary>
    public class FullMatchTests
    {
        private const int MatchesPerSize = 12;
        private const int CommandLimit = 20000;

        [Test]
        public void ScriptedMatches_ReachVictory_WithoutBreakingARule([Values(2, 3, 4)] int players)
        {
            var seen = new HashSet<string>();
            for (ulong seed = 0; seed < MatchesPerSize; seed++)
            {
                var board = MapGenerator.Generate(TestMaps.Settings(), seed).Board;
                MatchRules rules = TestMatch.Rules();
                var engine = new MatchEngine(board, rules, Enumerable.Range(0, players).Select(i => "P" + i).ToArray(), new SeededRandomSource(seed));
                var script = new ScriptedPlayer(seed + 100);
                int commands = 0, cardsPlayed = 0;
                while (engine.State.Phase != MatchPhase.Finished)
                {
                    Assert.That(++commands, Is.LessThan(CommandLimit), $"seed {seed} never ends");
                    MatchCommand command = script.Next(engine.State);
                    CommandResult result = engine.Execute(command);
                    Assert.That(result.Refusal, Is.EqualTo(Refusal.None), $"seed {seed}: {command.GetType().Name}");
                    seen.Add(command.GetType().Name);
                    foreach (MatchEvent e in result.Events) seen.Add(e.GetType().Name);
                    cardsPlayed += result.Events.OfType<CardPlayed>().Count();
                    TestMatch.CheckConservation(engine.State, cardsPlayed);
                }
                Assert.That(engine.State.TotalPoints(engine.State.Winner), Is.GreaterThanOrEqualTo(rules.VictoryTarget));
                Assert.That(engine.State.Winner, Is.EqualTo(engine.State.CurrentPlayer));
            }
            foreach (string expected in new[]
                     {
                         nameof(RollDice), nameof(BuildRoad), nameof(BuildSettlement), nameof(BuildCity), nameof(BuyCard), nameof(PlayCard),
                         nameof(MoveRaider), nameof(DiscardResources), nameof(TradeWithBank), nameof(OfferTrade), nameof(AnswerTrade),
                         nameof(TradeCompleted), nameof(TitleChanged), nameof(ResourceStolen), nameof(MatchWon)
                     })
                Assert.That(seen, Does.Contain(expected), "the scripted matches never exercised this");
        }

        [Test]
        public void ComputerPlayersUsePrivateViewsAndCompleteTrades()
        {
            int counters = 0, deals = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var board = MapGenerator.Generate(TestMaps.Settings(), seed).Board;
                var engine = new MatchEngine(board, TestMatch.Rules(), new[] { "A", "B", "C", "D" }, new SeededRandomSource(seed));
                var bots = Enumerable.Range(0, 4).Select(i => new ComputerPlayer(seed + (ulong)i, (BotDifficulty)(i % 3))).ToArray();
                Assert.Throws<System.ArgumentException>(() => bots[engine.State.SeatToAct].Next(engine.State));
                for (int step = 0; engine.State.Phase != MatchPhase.Finished; step++)
                {
                    Assert.That(step, Is.LessThan(3000));
                    int seat = engine.State.SeatToAct;
                    MatchCommand move = bots[seat].Next(MatchView.For(engine.State, seat));
                    Assert.That(move.Player, Is.EqualTo(seat));
                    var result = engine.Execute(move);
                    Assert.That(result.Accepted, Is.True, $"{seed} {step} {move} {result.Refusal}");
                    if (move is OfferTrade offer && offer.CounterTo != 0) counters++;
                    deals += result.Events.OfType<TradeCompleted>().Count();
                }
            }
            Assert.That(counters, Is.Positive);
            Assert.That(deals, Is.Positive);
        }

        [Test]
        public void ASnapshotAtAnyMoment_ContinuesIdentically()
        {
            var board = MapGenerator.Generate(TestMaps.Settings(), 5).Board;
            MatchRules rules = TestMatch.Rules();
            var engine = new MatchEngine(board, rules, new[] { "Ana", "Bé", "Cy" }, new SeededRandomSource(9));
            var script = new ScriptedPlayer(3);
            for (int i = 0; engine.State.Phase != MatchPhase.Finished; i++)
            {
                byte[] saved = MatchSnapshot.Write(engine.State);
                MatchState copy = MatchSnapshot.Read(saved, board, rules);
                Assert.That(MatchSnapshot.Write(copy), Is.EqualTo(saved));

                MatchCommand command = script.Next(engine.State);
                // Same randomness for both, so any difference comes from the snapshot.
                var original = new MatchEngine(engine.State, new SeededRandomSource((ulong)i));
                var restored = new MatchEngine(copy, new SeededRandomSource((ulong)i));
                Assert.That(original.Execute(command).Accepted);
                Assert.That(restored.Execute(command).Accepted);
                Assert.That(MatchSnapshot.Write(restored.State), Is.EqualTo(MatchSnapshot.Write(original.State)), command.GetType().Name);
            }
        }
    }
}
