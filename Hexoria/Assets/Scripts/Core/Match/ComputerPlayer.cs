using System;
using System.Collections.Generic;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Match
{
    public enum BotDifficulty { Easy, Normal, Hard }

    /// <summary>One instance per seat. Decisions use the seat's filtered view and an independent random stream.</summary>
    public sealed class ComputerPlayer
    {
        private readonly SeededRandomSource _random;
        private readonly BotDifficulty _difficulty;
        private int _nextOfferTurn;
        private int _counteredTurn = -1;

        public ComputerPlayer(ulong seed, BotDifficulty difficulty)
        {
            _random = new SeededRandomSource(seed);
            _difficulty = difficulty;
        }

        public MatchCommand Next(MatchState view)
        {
            int seat = view.SeatToAct;
            if (view.Viewer != seat) throw new ArgumentException("Expected a filtered view for the acting seat.", nameof(view));
            PlayerState me = view.Players[seat];
            switch (view.Phase)
            {
                case MatchPhase.SetupSettlement:
                    return new BuildSettlement(seat, Site(view, Placement.LegalSettlements(view, seat)));
                case MatchPhase.SetupRoad:
                    return Road(view, Placement.LegalRoads(view, seat));
                case MatchPhase.MoveRaider:
                    return Raid(view);
                case MatchPhase.Roll:
                    if (view.FreeRoads > 0) return Road(view, Placement.LegalRoads(view, seat));
                    return Play(view, me, Bundle.Empty) ?? new RollDice(seat);
                case MatchPhase.Discard:
                case MatchPhase.Main:
                    return Plan(view, me);
                default:
                    throw new InvalidOperationException("The match is over.");
            }
        }

        private MatchCommand Plan(MatchState s, PlayerState me)
        {
            int seat = me.Index;
            MatchRules rules = s.Rules;
            var cities = Placement.LegalCities(s, seat);
            var sites = Placement.LegalSettlements(s, seat);
            var roads = Placement.LegalRoads(s, seat);
            bool city = cities.Count > 0 && me.CitiesLeft > 0;
            bool settle = sites.Count > 0 && me.SettlementsLeft > 0;
            bool road = roads.Count > 0 && me.RoadsLeft > 0;
            bool card = s.DeckCount > 0;

            // Prefer points to expansion, but work towards a cheaper purchase if it is much closer.
            Bundle goal = Bundle.Empty;
            int best = int.MinValue;
            void Consider(bool available, Bundle cost, int priority)
            {
                int score = priority - 3 * Missing(me.Hand, cost);
                if (!available || score <= best) return;
                best = score;
                goal = cost;
            }
            Consider(city, rules.CityCost, 8);
            Consider(settle, rules.SettlementCost, 8);
            Consider(road && !settle, rules.RoadCost, 4);
            Consider(card, rules.CardCost, 3);

            if (s.Phase == MatchPhase.Discard)
                return new DiscardResources(seat, Select(me.Hand, me.MustDiscard, goal, false));
            // A counteroffer can put the current player back at the front of the queue.
            TradeOffer pending = s.OfferFor(seat);
            if (pending != null) return Answer(s, me, pending, goal);
            if (s.FreeRoads > 0) return Road(s, roads);
            if (city && me.Hand.Covers(rules.CityCost)) return new BuildCity(seat, Site(s, cities));
            if (settle && me.Hand.Covers(rules.SettlementCost)) return new BuildSettlement(seat, Site(s, sites));
            MatchCommand play = Play(s, me, goal);
            if (play != null) return play;
            if (_difficulty == BotDifficulty.Hard && !goal.IsEmpty)
            {
                MatchCommand trade = Trade(s, me, goal);
                if (trade != null) return trade;
            }
            if (road && !settle && me.Hand.Covers(rules.RoadCost)) return Road(s, roads);
            if (card && me.Hand.Covers(rules.CardCost)) return new BuyCard(seat);
            return Trade(s, me, goal) ?? new EndTurn(seat);
        }

        private static int Missing(Bundle hand, Bundle cost)
        {
            int missing = 0;
            for (int i = 0; i < cost.Length; i++) missing += Math.Max(0, cost[i] - hand[i]);
            return missing;
        }

        private MatchCommand Trade(MatchState s, PlayerState me, Bundle goal)
        {
            int spare = -1;
            for (int i = 0; i < s.Rules.Resources.Count; i++)
                if (me.Hand[i] > goal[i] && (spare < 0 || me.Hand[i] - goal[i] > me.Hand[spare] - goal[spare]))
                    spare = i;
            if (spare < 0) return null;
            for (int want = 0; want < goal.Length; want++)
            {
                if (goal[want] <= me.Hand[want]) continue;
                Bundle take = Bundle.Of(want, 1);
                if (s.Bank[want] > 0)
                {
                    for (int give = 0; give < s.Rules.Resources.Count; give++)
                    {
                        int ratio = s.BankRatioFor(me.Index, give);
                        if (me.Hand[give] - goal[give] >= ratio)
                            return new TradeWithBank(me.Index, Bundle.Of(give, ratio), take);
                    }
                }
                if (!s.Rules.PlayerTrading || s.Rules.MaxOpenOffersPerPlayer < 1 || s.Turn < _nextOfferTurn) continue;
                var partners = new List<int>();
                foreach (PlayerState p in s.Players)
                    if (p.Index != me.Index && p.Hand.Total > 0) partners.Add(p.Index);
                if (partners.Count == 0) return null;
                // Give the table at least one full round without another request from this seat.
                _nextOfferTurn = s.Turn + 2 * s.Players.Count;
                return new OfferTrade(me.Index, Bundle.Of(spare, 1), take, new[] { partners[_random.Next(partners.Count)] });
            }
            return null;
        }

        private MatchCommand Answer(MatchState s, PlayerState me, TradeOffer offer, Bundle goal)
        {
            if (me.Hand.Covers(offer.Want))
            {
                Bundle after = me.Hand - offer.Want + offer.Give;
                int progress = Missing(me.Hand, goal) - Missing(after, goal);
                bool accept = after.Total >= me.Hand.Total && (progress > 0 ||
                    (progress == 0 && (after.Total > me.Hand.Total || _difficulty == BotDifficulty.Easy)));
                if (accept) return new AnswerTrade(me.Index, offer.Id, true);
            }
            // Only the off-turn player renegotiates, once. This bounds exchanges even between bots.
            if (me.Index != s.CurrentPlayer && _difficulty != BotDifficulty.Easy && _counteredTurn != s.Turn)
            {
                int open = 0;
                foreach (TradeOffer o in s.Offers) if (o.From == me.Index) open++;
                if (open < s.Rules.MaxOpenOffersPerPlayer)
                    for (int get = 0; get < goal.Length; get++)
                    {
                        if (goal[get] <= me.Hand[get]) continue;
                        for (int give = 0; give < s.Rules.Resources.Count; give++)
                        {
                            if (me.Hand[give] <= goal[give] || (offer.Want[give] == 0 && offer.Give[get] == 0)) continue;
                            _counteredTurn = s.Turn;
                            return new OfferTrade(me.Index, Bundle.Of(give, 1), Bundle.Of(get, 1), new[] { offer.From }, offer.Id);
                        }
                    }
            }
            return new AnswerTrade(me.Index, offer.Id, false);
        }

        private MatchCommand Play(MatchState s, PlayerState me, Bundle goal)
        {
            if (s.CardPlayedThisTurn) return null;
            for (int i = 0; i < s.Rules.Cards.Count; i++)
            {
                CardSpec card = s.Rules.Cards[i];
                if (me.CountPlayable(i) == 0 || (s.Phase == MatchPhase.Roll && !card.PlayableBeforeRoll)) continue;
                switch (card.Effect)
                {
                    case CardEffect.MoveRaider: return new PlayCard(me.Index, i);
                    case CardEffect.FreeRoads when me.RoadsLeft > 0 && Placement.LegalRoads(s, me.Index).Count > 0:
                        return new PlayCard(me.Index, i);
                    case CardEffect.TakeFromBank when s.Bank.Total > 0:
                        return new PlayCard(me.Index, i, Select(s.Bank, Math.Min(card.Amount, s.Bank.Total), goal - me.Hand, true));
                    case CardEffect.LevyResource:
                        int resource = Best(s.Rules.Resources.Count, r =>
                            s.Rules.BankPerResource - s.Bank[r] - me.Hand[r] + (goal[r] > me.Hand[r] ? 2 : 0));
                        return new PlayCard(me.Index, i, resource: resource);
                }
            }
            return null;
        }

        private Bundle Select(Bundle stock, int count, Bundle target, bool taking)
        {
            Bundle selected = Bundle.Empty;
            while (selected.Total < count)
            {
                int pick = Best(stock.Length, i =>
                {
                    if (stock[i] <= selected[i]) return int.MinValue;
                    if (taking) return Math.Max(0, target[i] - selected[i]);
                    return stock[i] - selected[i] - target[i];
                }, false);
                selected += Bundle.Of(pick, 1);
            }
            return selected;
        }

        private VertexCoord Site(MatchState s, List<VertexCoord> sites)
        {
            return sites[Best(sites.Count, i =>
            {
                VertexCoord v = sites[i];
                int score = s.Board.PipsAt(v);
                if (_difficulty == BotDifficulty.Hard && !s.Buildings.ContainsKey(v))
                {
                    if (s.Board.TryGetHarbor(v, out var port)) score += port.IsGeneric ? 3 : 2;
                    var covered = new HashSet<int>();
                    void Add(VertexCoord site)
                    {
                        foreach (HexCoord h in site.TouchingHexes())
                            if (s.Board.TryGetTile(h, out var t) && t.IsProducing) covered.Add(s.Rules.IndexOf(t.Resource));
                    }
                    foreach (var b in s.Buildings) if (b.Value.Player == s.SeatToAct) Add(b.Key);
                    int before = covered.Count;
                    Add(v);
                    score += 2 * (covered.Count - before);
                }
                return score;
            })];
        }

        private MatchCommand Road(MatchState s, List<EdgeCoord> roads)
        {
            int Value(VertexCoord v)
            {
                if (s.Buildings.ContainsKey(v)) return 0;
                if (Placement.CheckSettlement(s, s.SeatToAct, v) == Refusal.NotConnected)
                    return 20 + s.Board.PipsAt(v);
                if (_difficulty != BotDifficulty.Hard) return 0;
                int future = 0;
                foreach (EdgeCoord e in v.TouchingEdges())
                {
                    if (!s.Board.Topology.Contains(e) || s.Roads.ContainsKey(e)) continue;
                    VertexCoord next = e.OtherEnd(v);
                    if (Placement.CheckSettlement(s, s.SeatToAct, next) == Refusal.NotConnected)
                        future = Math.Max(future, s.Board.PipsAt(next));
                }
                return future;
            }
            int pick = Best(roads.Count, i => Math.Max(Value(roads[i].Start), Value(roads[i].End)));
            return new BuildRoad(s.SeatToAct, roads[pick]);
        }

        private MatchCommand Raid(MatchState s)
        {
            int seat = s.SeatToAct;
            int index = Best(s.Board.Tiles.Count, i =>
            {
                var tile = s.Board.Tiles[i];
                if (tile.Coord == s.Raider) return int.MinValue;
                int score = 0;
                for (int c = 0; c < HexCoord.DirectionCount; c++)
                {
                    if (!s.Buildings.TryGetValue(tile.Coord.Corner(c), out Building b)) continue;
                    int output = tile.Pips * (b.Kind == BuildingKind.City ? 2 : 1);
                    score += b.Player == seat ? -3 * output : output;
                    if (_difficulty == BotDifficulty.Hard && b.Player != seat) score += s.PublicPoints(b.Player);
                }
                if (Placement.Victims(s, seat, tile.Coord).Count > 0) score += 8;
                return score;
            }, false);
            HexCoord hex = s.Board.Tiles[index].Coord;
            var victims = Placement.Victims(s, seat, hex);
            int victim = victims.Count == 0 ? MoveRaider.NoVictim : victims[Best(victims.Count, i => s.PublicPoints(victims[i]))];
            return new MoveRaider(seat, hex, victim);
        }

        private int Best(int count, Func<int, int> score, bool allowRandom = true)
        {
            if (allowRandom && _difficulty == BotDifficulty.Easy && _random.Next(3) == 0) return _random.Next(count);
            int best = int.MinValue, chosen = -1, ties = 0;
            for (int i = 0; i < count; i++)
            {
                int value = score(i);
                if (value == int.MinValue) continue;
                if (!allowRandom && _difficulty == BotDifficulty.Easy) value = 0;
                if (value > best) { best = value; chosen = i; ties = 1; }
                else if (value == best && _random.Next(++ties) == 0) chosen = i;
            }
            if (chosen < 0) throw new InvalidOperationException("No legal option.");
            return chosen;
        }
    }
}
