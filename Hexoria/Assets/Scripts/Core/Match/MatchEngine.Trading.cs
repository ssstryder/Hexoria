using System.Collections.Generic;

namespace Hexoria.Core.Match
{
    /// <summary>Bank, harbour and player trades. Every deal involves the current player.</summary>
    public sealed partial class MatchEngine
    {
        private Refusal Handle(TradeWithBank c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            refusal = TradeRules.CheckBank(State, c.Player, c.Give, c.Take);
            if (refusal != Refusal.None) return refusal;

            PlayerState player = State.PlayerArray[c.Player];
            PayBank(player, c.Give);
            TakeFromBank(player, c.Take);
            Emit(new BankTraded { Player = c.Player, Gave = c.Give, Took = c.Take });
            return Refusal.None;
        }

        private Refusal Handle(OfferTrade c)
        {
            if (!Rules.PlayerTrading) return Refusal.TradingDisabled;
            if (State.Phase != MatchPhase.Main) return Refusal.WrongPhase;
            Refusal refusal = TradeRules.CheckSides(Rules, c.Give, c.Want);
            if (refusal != Refusal.None) return refusal;

            var to = new SortedSet<int>(c.To);
            if (to.Count == 0 || to.Contains(c.Player) || to.Min < 0 || to.Max >= State.Players.Count) return Refusal.InvalidPartner;
            // Players who are not on turn may only deal with the one who is.
            if (c.Player != State.CurrentPlayer && (to.Count != 1 || to.Min != State.CurrentPlayer)) return Refusal.InvalidPartner;

            TradeOffer answered = null;
            if (c.CounterTo != 0)
            {
                answered = FindOffer(c.CounterTo);
                if (answered == null || !answered.WaitingList.Contains(c.Player)) return Refusal.OfferNotFound;
                if (to.Count != 1 || to.Min != answered.From) return Refusal.InvalidPartner;
            }

            int open = 0;
            foreach (TradeOffer o in State.OfferList) if (o.From == c.Player) open++;
            if (open >= Rules.MaxOpenOffersPerPlayer) return Refusal.TooManyOffers;
            if (!State.PlayerArray[c.Player].Hand.Covers(c.Give)) return Refusal.NotEnoughResources;

            var offer = new TradeOffer(State.NextOfferId++, c.Player, c.Give, c.Want, to);
            if (answered == null) State.OfferList.Add(offer);
            else
            {
                // A counteroffer goes first in line, so the talk continues with the same two players.
                State.OfferList.Insert(0, offer);
                Decline(answered, c.Player);
            }
            Emit(new TradeOffered { Offer = offer.Id, From = c.Player, Give = c.Give, Want = c.Want, To = new List<int>(to) });
            return Refusal.None;
        }

        private Refusal Handle(AnswerTrade c)
        {
            if (State.Phase != MatchPhase.Main) return Refusal.WrongPhase;
            TradeOffer offer = FindOffer(c.Offer);
            if (offer == null || !offer.WaitingList.Contains(c.Player)) return Refusal.OfferNotFound;
            if (!c.Accept)
            {
                Decline(offer, c.Player);
                return Refusal.None;
            }

            PlayerState from = State.PlayerArray[offer.From], with = State.PlayerArray[c.Player];
            if (!with.Hand.Covers(offer.Want) || !from.Hand.Covers(offer.Give)) return Refusal.NotEnoughResources;
            from.Hand = from.Hand - offer.Give + offer.Want;
            with.Hand = with.Hand - offer.Want + offer.Give;
            State.OfferList.Remove(offer);
            Emit(new TradeCompleted { Offer = offer.Id, From = offer.From, With = c.Player, Gave = offer.Give, Took = offer.Want });
            return Refusal.None;
        }

        private Refusal Handle(CancelTrade c)
        {
            TradeOffer offer = FindOffer(c.Offer);
            if (offer == null || offer.From != c.Player) return Refusal.OfferNotFound;
            State.OfferList.Remove(offer);
            Emit(new TradeClosed { Offer = offer.Id, From = offer.From });
            return Refusal.None;
        }

        private TradeOffer FindOffer(int id) => State.OfferList.Find(o => o.Id == id);

        private void Decline(TradeOffer offer, int player)
        {
            offer.WaitingList.Remove(player);
            Emit(new TradeDeclined { Offer = offer.Id, Player = player });
            if (offer.WaitingList.Count > 0) return;
            State.OfferList.Remove(offer);
            Emit(new TradeClosed { Offer = offer.Id, From = offer.From });
        }

        /// <summary>Resources promised in an offer are not reserved, so offers end as soon as the proposer cannot pay.</summary>
        private void CloseAllOffers()
        {
            foreach (TradeOffer offer in State.OfferList) Emit(new TradeClosed { Offer = offer.Id, From = offer.From });
            State.OfferList.Clear();
        }

        private void CloseUnpayableOffers()
        {
            for (int i = State.OfferList.Count - 1; i >= 0; i--)
            {
                TradeOffer offer = State.OfferList[i];
                if (State.PlayerArray[offer.From].Hand.Covers(offer.Give)) continue;
                State.OfferList.RemoveAt(i);
                Emit(new TradeClosed { Offer = offer.Id, From = offer.From });
            }
        }
    }
}
