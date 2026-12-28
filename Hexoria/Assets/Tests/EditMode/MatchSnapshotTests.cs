using System;
using System.IO;
using System.Linq;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;
using Hexoria.DevTools;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>A snapshot may come from another computer, so damaged or invented ones must be refused as a whole.</summary>
    public class MatchSnapshotTests
    {
        /// <summary>A real match, stopped at the first moment that fits.</summary>
        private static MatchState Play(Func<MatchState, bool> until)
        {
            var board = MapGenerator.Generate(TestMaps.Settings(), 5).Board;
            var engine = new MatchEngine(board, TestMatch.Rules(), new[] { "Ana", "Bo", "Cy" }, new SeededRandomSource(9));
            var script = new ScriptedPlayer(3);
            while (!until(engine.State))
            {
                Assert.That(engine.State.Phase, Is.Not.EqualTo(MatchPhase.Finished), "ended before the wanted moment");
                engine.Execute(script.Next(engine.State));
            }
            return engine.State;
        }

        private static MatchState Middle() => Play(s => s.Turn > 20 && s.Phase == MatchPhase.Main && s.Offers.Count > 0);
        private static MatchState Read(MatchState s, byte[] data) => MatchSnapshot.Read(data, s.Board, s.Rules);

        private static readonly (string name, Action<MatchState> change)[] Lies =
        {
            ("current player", s => s.CurrentPlayer = 99),
            ("first player", s => s.FirstPlayer = -1),
            ("phase", s => s.Phase = (MatchPhase)40),
            ("winner", s => s.Winner = 1),
            ("free roads", s => s.FreeRoads = 50),
            ("offer counter", s => s.NextOfferId = 1),
            ("resources", s => s.PlayerArray[0].Hand += Bundle.Of(0, 1)),
            ("negative hand", s => { s.PlayerArray[0].Hand -= Bundle.Of(0, 30); s.Bank += Bundle.Of(0, 30); }),
            ("discard", s => s.PlayerArray[1].MustDiscard = 2),
            ("unknown card", s => s.PlayerArray[0].CardList.Add(77)),
            ("extra card", s => { for (int i = 0; i < 5; i++) s.Deck.Add(TestMatch.Landmark); }),
            ("fresh card", s => s.PlayerArray[2].FreshCards.AddRange(Enumerable.Repeat(TestMatch.Levy, 9))),
            ("patrols", s => s.PlayerArray[0].PatrolsPlayed++),
            ("road owner", s => s.RoadMap[s.RoadMap.Keys.First()] = 7),
            ("road stock", s => s.PlayerArray[0].RoadsLeft++),
            ("building owner", s => s.BuildingMap[s.BuildingMap.Keys.First()] = new Building(5, BuildingKind.City)),
            ("crowded buildings", s => s.BuildingMap[s.BuildingMap.Keys.First().AdjacentVertices().First()] = new Building(0, BuildingKind.Settlement)),
            ("raider", s => s.Raider = new Core.Hex.HexCoord(50, 0)),
            ("road length", s => s.PlayerArray[0].LongestRoad += 3),
            ("title holder", s => s.LongestRoadHolder = 4),
            ("offer from nobody", s => s.OfferList.Add(new TradeOffer(0, 0, Bundle.Of(0, 1), Bundle.Of(1, 1), new[] { 1 }))),
            ("offer to nobody", s => s.OfferList[0].WaitingList.Clear())
        };

        [Test]
        public void AnImpossibleState_IsRefused()
        {
            foreach ((string name, Action<MatchState> change) in Lies)
            {
                MatchState s = Middle();
                Assert.DoesNotThrow(() => Read(s, MatchSnapshot.Write(s)));
                change(s);
                Assert.Throws<InvalidDataException>(() => Read(s, MatchSnapshot.Write(s)), name);
            }
        }

        [Test]
        public void CutOrExtendedData_IsRefused()
        {
            MatchState s = Middle();
            byte[] data = MatchSnapshot.Write(s);
            for (int length = 0; length < data.Length; length++)
                Assert.Throws<InvalidDataException>(() => Read(s, data.Take(length).ToArray()), $"cut to {length}");
            Assert.Throws<InvalidDataException>(() => Read(s, data.Append((byte)0).ToArray()));
        }

        [Test]
        public void ChangedBytes_NeverCauseAnotherError()
        {
            MatchState s = Middle();
            byte[] data = MatchSnapshot.Write(s);
            int refused = 0;
            for (int i = 0; i < data.Length; i++)
                foreach (byte flip in new byte[] { 1, 128, 255 })
                {
                    var changed = (byte[])data.Clone();
                    changed[i] ^= flip;
                    try { Read(s, changed); }
                    catch (InvalidDataException) { refused++; } // anything else fails the test
                }
            Assert.That(refused, Is.GreaterThan(data.Length * 2));
        }
    }
}
