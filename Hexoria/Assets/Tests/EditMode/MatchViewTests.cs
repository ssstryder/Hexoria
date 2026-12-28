using System;
using System.IO;
using System.Linq;
using Hexoria.Core.Generation;
using Hexoria.Core.Match;
using Hexoria.DevTools;
using NUnit.Framework;

namespace Hexoria.Tests
{
    /// <summary>What leaves the host must not contain anything the receiving player should not know.</summary>
    public class MatchViewTests
    {
        private static MatchEngine NewMatch(ulong seed = 9) => new MatchEngine(MapGenerator.Generate(TestMaps.Settings(), 5).Board,
            TestMatch.Rules(), new[] { "Ana", "Bo", "Cy" }, new SeededRandomSource(seed));

        [Test]
        public void ThroughWholeMatches_EveryViewHidesSecrets_AndKeepsWhatIsPublic()
        {
            for (ulong seed = 1; seed <= 4; seed++)
            {
                MatchEngine engine = NewMatch(seed);
                var script = new ScriptedPlayer(seed);
                MatchState s = engine.State;
                while (s.Phase != MatchPhase.Finished)
                {
                    engine.Execute(script.Next(s));
                    for (int seat = 0; seat < 3; seat++) CheckView(s, seat);
                }
            }
        }

        /// <summary>
        /// Careful players answer offers before anything else. These do not: they offer, play cards and withdraw in any order, and
        /// every state that comes of it must still be one that every player can read.
        /// </summary>
        [Test]
        public void HoweverPlayersMixTheirActions_EveryViewStaysReadable()
        {
            int patrolsOverOffers = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine engine = NewMatch(seed);
                var script = new ScriptedPlayer(seed);
                var random = new Random((int)seed);
                MatchState s = engine.State;
                for (int i = 0; i < 6000 && s.Phase != MatchPhase.Finished; i++)
                {
                    int me = s.CurrentPlayer, offers = s.Offers.Count;
                    if (s.Phase == MatchPhase.Main && (offers > 0 || random.Next(3) == 0) && random.Next(4) > 0)
                    {
                        int give = random.Next(5), want = random.Next(5);
                        var offer = new OfferTrade(me, Bundle.Of(give, 1), Bundle.Of(want, 1), new[] { (me + 1) % 3, (me + 2) % 3 });
                        var cards = s.Players[me].Cards;
                        int card = cards.Count == 0 ? -1 : cards[random.Next(cards.Count)];
                        bool takes = card >= 0 && s.Rules.Cards[card].Effect == CardEffect.TakeFromBank;
                        engine.Execute(card < 0 || offers == 0 ? (MatchCommand)offer
                            : new PlayCard(me, card, takes ? Bundle.Of(give, 1) + Bundle.Of(want, 1) : Bundle.Empty, want));
                        if (offers > 0 && s.Phase == MatchPhase.MoveRaider) patrolsOverOffers++;
                    }
                    else
                    {
                        MatchCommand next = script.Next(s);
                        // The script plays its cards before the roll. Here they are kept for the trading phase.
                        engine.Execute(next is PlayCard && s.Phase == MatchPhase.Roll ? new RollDice(me) : next);
                    }
                    CheckView(s, i % 3);
                    MatchSnapshot.Read(MatchSnapshot.Write(s), s.Board, s.Rules);
                }
            }
            Assert.That(patrolsOverOffers, Is.GreaterThan(0), "the interesting case has to occur");
        }

        private static void CheckView(MatchState s, int seat)
        {
            byte[] sent = MatchSnapshot.Write(MatchView.For(s, seat));
            MatchState view = MatchSnapshot.ReadView(sent, s.Board, s.Rules, seat);
            Assert.That(view.DeckCount, Is.EqualTo(s.DeckCount));
            Assert.That(view.Deck.All(c => c == MatchView.UnknownCard), "the deck order is a secret, even at the end");
            foreach (PlayerState real in s.Players)
            {
                PlayerState seen = view.Players[real.Index];
                Assert.That(seen.Hand.Total, Is.EqualTo(real.Hand.Total));
                Assert.That(seen.Cards.Count, Is.EqualTo(real.Cards.Count));
                Assert.That(seen.BoughtThisTurn.Count, Is.EqualTo(real.BoughtThisTurn.Count));
                Assert.That(view.PublicPoints(real.Index), Is.EqualTo(s.PublicPoints(real.Index)));
                bool open = real.Index == seat || s.Phase == MatchPhase.Finished;
                if (open)
                {
                    Assert.That(seen.Hand, Is.EqualTo(real.Hand));
                    Assert.That(seen.Cards, Is.EqualTo(real.Cards));
                    Assert.That(view.TotalPoints(real.Index), Is.EqualTo(s.TotalPoints(real.Index)));
                    continue;
                }
                for (int r = 0; r < s.Rules.Resources.Count; r++) Assert.That(seen.Hand[r], Is.Zero);
                Assert.That(seen.Cards.Concat(seen.BoughtThisTurn).All(c => c == MatchView.UnknownCard));
                Assert.That(view.TotalPoints(real.Index), Is.EqualTo(s.PublicPoints(real.Index)));
            }
            Assert.That(view.SeatToAct, Is.EqualTo(s.SeatToAct));
        }

        /// <summary>Two matches that differ only in secrets must look byte for byte the same to someone who may not know them.</summary>
        [Test]
        public void SwappingSecrets_ChangesNothingAnOutsiderReceives()
        {
            MatchEngine engine = NewMatch();
            var script = new ScriptedPlayer(3);
            MatchState s = engine.State;
            while (s.Phase != MatchPhase.Main || s.Players[0].Hand.Total == 0 || s.Players[1].Hand.Total == 0 || s.Players[0].Cards.Count == 0)
                engine.Execute(script.Next(s));
            byte[] before = MatchSnapshot.Write(MatchView.For(s, 2));

            PlayerState a = s.PlayerArray[0], b = s.PlayerArray[1];
            int x = Enumerable.Range(0, 5).First(r => a.Hand[r] > 0), y = Enumerable.Range(0, 5).First(r => b.Hand[r] > 0 && r != x);
            a.Hand = a.Hand - Bundle.Of(x, 1) + Bundle.Of(y, 1);
            b.Hand = b.Hand - Bundle.Of(y, 1) + Bundle.Of(x, 1);
            int deep = s.Deck.FindIndex(c => c != a.CardList[0]);
            (a.CardList[0], s.Deck[deep]) = (s.Deck[deep], a.CardList[0]);
            s.Deck.Reverse();
            Assert.That(MatchSnapshot.Write(MatchView.For(s, 2)), Is.EqualTo(before));
            Assert.That(MatchSnapshot.Write(MatchView.For(s, 0)), Is.Not.EqualTo(before));
        }

        [Test]
        public void SecretEvents_AreOpenOnlyToThoseInvolved()
        {
            var events = new MatchEvent[] { new CardBought { Player = 0, Card = 3 }, new ResourceStolen { Thief = 0, Victim = 1, Resource = 4 } };
            int[] Seen(int seat)
            {
                var filtered = MatchView.Filter(events, seat);
                return new[] { ((CardBought)filtered[0]).Card, ((ResourceStolen)filtered[1]).Resource };
            }
            Assert.That(Seen(0), Is.EqualTo(new[] { 3, 4 }));
            Assert.That(Seen(1), Is.EqualTo(new[] { MatchView.UnknownCard, 4 }));
            Assert.That(Seen(2), Is.EqualTo(new[] { MatchView.UnknownCard, MatchView.UnknownResource }));
        }

        [Test]
        public void AView_CannotBecomeAnAuthority()
        {
            MatchState s = NewMatch().State;
            MatchState view = MatchView.For(s, 1);
            Assert.Throws<ArgumentException>(() => new MatchEngine(view, new SeededRandomSource(1)));
            Assert.Throws<InvalidDataException>(() => MatchSnapshot.Read(MatchSnapshot.Write(view), s.Board, s.Rules));
            Assert.Throws<InvalidDataException>(() => MatchSnapshot.ReadView(MatchSnapshot.Write(view), s.Board, s.Rules, 0));
            Assert.Throws<InvalidDataException>(() => MatchSnapshot.ReadView(MatchSnapshot.Write(s), s.Board, s.Rules, 1));
        }

        [Test]
        public void ChangedBytesInAView_NeverCauseAnotherError()
        {
            MatchEngine engine = NewMatch();
            var script = new ScriptedPlayer(3);
            while (engine.State.Turn < 20 || engine.State.Offers.Count == 0) engine.Execute(script.Next(engine.State));
            MatchState s = engine.State;
            byte[] data = MatchSnapshot.Write(MatchView.For(s, 1));
            for (int i = 0; i < data.Length; i++)
                foreach (byte flip in new byte[] { 1, 128, 255 })
                {
                    var changed = (byte[])data.Clone();
                    changed[i] ^= flip;
                    try { MatchSnapshot.ReadView(changed, s.Board, s.Rules, 1); }
                    catch (InvalidDataException) { } // anything else fails the test
                }
        }
    }
}
