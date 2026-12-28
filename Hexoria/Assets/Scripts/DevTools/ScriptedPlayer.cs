#if DEVELOPMENT_BUILD || UNITY_EDITOR || HEXORIA_CAPTURE
using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;

namespace Hexoria.DevTools
{
    /// <summary>
    /// Plays legal moves with simple habits, so tests and captures can run whole matches. It is not the game's AI (Phase 5):
    /// it only has to finish matches and visit every rule.
    /// </summary>
    public sealed class ScriptedPlayer
    {
        private readonly SeededRandomSource _random;
        private int _offersThisTurn, _turn = -1;

        public ScriptedPlayer(ulong seed) => _random = new SeededRandomSource(seed);

        public MatchCommand Next(MatchState s)
        {
            int seat = s.SeatToAct;
            PlayerState me = s.Players[seat];
            switch (s.Phase)
            {
                case MatchPhase.SetupSettlement: return new BuildSettlement(seat, BestSite(s, Placement.LegalSettlements(s, seat)));
                case MatchPhase.SetupRoad: return new BuildRoad(seat, Pick(Placement.LegalRoads(s, seat)));
                case MatchPhase.Discard: return new DiscardResources(seat, RandomPart(me.Hand, me.MustDiscard));
                case MatchPhase.MoveRaider: return MoveRaider(s, seat);
                case MatchPhase.Roll:
                    if (s.FreeRoads > 0) return new BuildRoad(seat, Pick(Placement.LegalRoads(s, seat)));
                    return PlayAnyCard(s, me, true) ?? new RollDice(seat);
                case MatchPhase.Main: return seat == s.CurrentPlayer ? Main(s, me) : Answer(s, me);
                default: throw new InvalidOperationException($"Nothing to do in phase {s.Phase}.");
            }
        }

        private MatchCommand Main(MatchState s, PlayerState me)
        {
            if (_turn != s.Turn)
            {
                _turn = s.Turn;
                _offersThisTurn = 0;
            }
            MatchRules rules = s.Rules;
            List<EdgeCoord> roads = Placement.LegalRoads(s, me.Index);
            if (s.FreeRoads > 0 && roads.Count > 0) return new BuildRoad(me.Index, Pick(roads));

            List<VertexCoord> cities = Placement.LegalCities(s, me.Index), sites = Placement.LegalSettlements(s, me.Index);
            bool wantsCity = cities.Count > 0 && me.CitiesLeft > 0, wantsSite = sites.Count > 0 && me.SettlementsLeft > 0;
            bool wantsRoad = roads.Count > 0 && me.RoadsLeft > 0 && !wantsSite;
            if (wantsCity && me.Hand.Covers(rules.CityCost)) return new BuildCity(me.Index, BestSite(s, cities));
            if (wantsSite && me.Hand.Covers(rules.SettlementCost)) return new BuildSettlement(me.Index, BestSite(s, sites));
            MatchCommand card = PlayAnyCard(s, me, false);
            if (card != null) return card;
            if (wantsRoad && me.Hand.Covers(rules.RoadCost) && _random.Next(3) > 0) return new BuildRoad(me.Index, Pick(roads));
            if (s.DeckCount > 0 && me.Hand.Covers(rules.CardCost)) return new BuyCard(me.Index);

            foreach ((bool wanted, Bundle cost) in new[]
                     {
                         (wantsCity, rules.CityCost), (wantsSite, rules.SettlementCost), (s.DeckCount > 0, rules.CardCost), (wantsRoad, rules.RoadCost)
                     })
            {
                MatchCommand trade = wanted ? TradeTowards(s, me, cost) : null;
                if (trade != null) return trade;
            }
            return new EndTurn(me.Index);
        }

        private MatchCommand TradeTowards(MatchState s, PlayerState me, Bundle cost)
        {
            int kinds = s.Rules.Resources.Count;
            for (int want = 0; want < kinds; want++)
            {
                if (me.Hand[want] >= cost[want]) continue;
                for (int give = 0; give < kinds; give++)
                {
                    int spare = me.Hand[give] - cost[give];
                    if (give == want || spare <= 0) continue;
                    int ratio = s.BankRatioFor(me.Index, give);
                    if (spare >= ratio && s.Bank[want] > 0)
                        return new TradeWithBank(me.Index, Bundle.Of(give, ratio), Bundle.Of(want, 1));
                    if (!s.Rules.PlayerTrading || _offersThisTurn >= 1 || s.Offers.Count > 0) continue;
                    _offersThisTurn++;
                    var everyone = new List<int>();
                    foreach (PlayerState p in s.Players) if (p != me) everyone.Add(p.Index);
                    return new OfferTrade(me.Index, Bundle.Of(give, 1), Bundle.Of(want, 1), everyone);
                }
            }
            return null;
        }

        private MatchCommand Answer(MatchState s, PlayerState me)
        {
            TradeOffer offer = s.Offers[0];
            return new AnswerTrade(me.Index, offer.Id, me.Hand.Covers(offer.Want) && _random.Next(2) == 0);
        }

        private MatchCommand PlayAnyCard(MatchState s, PlayerState me, bool beforeRoll)
        {
            if (s.CardPlayedThisTurn) return null;
            for (int c = 0; c < s.Rules.Cards.Count; c++)
            {
                CardSpec card = s.Rules.Cards[c];
                if (me.CountPlayable(c) == 0 || (beforeRoll && !card.PlayableBeforeRoll)) continue;
                switch (card.Effect)
                {
                    case CardEffect.MoveRaider: return new PlayCard(me.Index, c);
                    case CardEffect.LevyResource: return new PlayCard(me.Index, c, resource: _random.Next(s.Rules.Resources.Count));
                    case CardEffect.TakeFromBank when s.Bank.Total > 0:
                        return new PlayCard(me.Index, c, RandomPart(s.Bank, Math.Min(card.Amount, s.Bank.Total)));
                    case CardEffect.FreeRoads when me.RoadsLeft > 0 && Placement.LegalRoads(s, me.Index).Count > 0:
                        return new PlayCard(me.Index, c);
                }
            }
            return null;
        }

        private MatchCommand MoveRaider(MatchState s, int seat)
        {
            HexCoord hex;
            do hex = Pick(s.Board.Topology.Hexes);
            while (hex == s.Raider);
            List<int> victims = Placement.Victims(s, seat, hex);
            return new MoveRaider(seat, hex, victims.Count == 0 ? Core.Match.MoveRaider.NoVictim : Pick(victims));
        }

        private static VertexCoord BestSite(MatchState s, List<VertexCoord> sites)
        {
            VertexCoord best = sites[0];
            foreach (VertexCoord v in sites) if (s.Board.PipsAt(v) > s.Board.PipsAt(best)) best = v;
            return best;
        }

        private Bundle RandomPart(Bundle from, int count)
        {
            Bundle part = Bundle.Empty;
            while (part.Total < count)
            {
                int r = _random.Next(from.Length);
                if (from[r] > part[r]) part += Bundle.Of(r, 1);
            }
            return part;
        }

        private T Pick<T>(IReadOnlyList<T> options) => options[_random.Next(options.Count)];
    }
}
#endif
