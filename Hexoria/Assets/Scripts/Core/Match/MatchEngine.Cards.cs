using System;

namespace Hexoria.Core.Match
{
    /// <summary>Buying and playing development cards, and the watch title.</summary>
    public sealed partial class MatchEngine
    {
        private Refusal Handle(BuyCard c)
        {
            Refusal refusal = CheckTurn(c, MatchPhase.Main);
            if (refusal != Refusal.None) return refusal;
            PlayerState player = State.PlayerArray[c.Player];
            if (State.Deck.Count == 0) return Refusal.DeckEmpty;
            if (!player.Hand.Covers(Rules.CardCost)) return Refusal.NotEnoughResources;

            PayBank(player, Rules.CardCost);
            int card = State.Deck[State.Deck.Count - 1];
            State.Deck.RemoveAt(State.Deck.Count - 1);
            player.CardList.Add(card);
            player.FreshCards.Add(card);
            Emit(new CardBought { Player = c.Player, Card = card });
            return Refusal.None;
        }

        private Refusal Handle(PlayCard c)
        {
            if (c.Player != State.CurrentPlayer) return Refusal.NotYourTurn;
            if (State.Phase != MatchPhase.Main && State.Phase != MatchPhase.Roll) return Refusal.WrongPhase;
            if (c.Card < 0 || c.Card >= Rules.Cards.Count) return Refusal.CardNotHeld;
            PlayerState player = State.PlayerArray[c.Player];
            CardSpec card = Rules.Cards[c.Card];
            if (player.CountCard(c.Card) == 0) return Refusal.CardNotHeld;
            if (card.Effect == CardEffect.VictoryPoints) return Refusal.CardNotPlayable; // counted automatically
            if (player.CountPlayable(c.Card) == 0) return Refusal.CardBoughtThisTurn;
            if (State.CardPlayedThisTurn) return Refusal.CardAlreadyPlayed;
            if (State.Phase == MatchPhase.Roll && !card.PlayableBeforeRoll) return Refusal.WrongPhase;

            var played = new CardPlayed { Player = c.Player, Card = c.Card };
            switch (card.Effect)
            {
                case CardEffect.TakeFromBank:
                    if (!c.Take.IsValid(Rules.Resources.Count) || c.Take.Total != Math.Min(card.Amount, State.Bank.Total)
                                                               || c.Take.IsEmpty) return Refusal.InvalidAmount;
                    if (!State.Bank.Covers(c.Take)) return Refusal.BankCannotPay;
                    TakeFromBank(player, c.Take);
                    played.Gained = c.Take;
                    break;

                case CardEffect.LevyResource:
                    if (c.Resource < 0 || c.Resource >= Rules.Resources.Count) return Refusal.InvalidAmount;
                    int total = 0;
                    foreach (PlayerState p in State.PlayerArray)
                    {
                        if (p == player) continue;
                        int taken = Math.Min(card.Amount, p.Hand[c.Resource]);
                        p.Hand -= Bundle.Of(c.Resource, taken);
                        total += taken;
                    }
                    played.Gained = Bundle.Of(c.Resource, total);
                    player.Hand += played.Gained;
                    break;

                case CardEffect.FreeRoads:
                    if (!CanPlaceRoad(player)) return player.RoadsLeft == 0 ? Refusal.NoPiecesLeft : Refusal.CardNotPlayable;
                    State.FreeRoads = Math.Min(card.Amount, player.RoadsLeft);
                    break;

                case CardEffect.MoveRaider:
                    State.PhaseAfterRaider = State.Phase;
                    State.Phase = MatchPhase.MoveRaider;
                    player.PatrolsPlayed++;
                    break;

                default: throw new InvalidOperationException($"Card effect {card.Effect} has no rule.");
            }

            player.CardList.Remove(c.Card);
            State.CardPlayedThisTurn = true;
            Emit(played);
            if (card.Effect == CardEffect.MoveRaider)
            {
                // Trading stops while the raiders ride. An offer that vanished after a theft would also tell what was stolen.
                CloseAllOffers();
                UpdateWatch(player);
            }
            return Refusal.None;
        }

        private void UpdateWatch(PlayerState player)
        {
            if (player.PatrolsPlayed < Rules.WatchMinimum || State.WatchHolder == player.Index) return;
            if (State.WatchHolder >= 0 && State.PlayerArray[State.WatchHolder].PatrolsPlayed >= player.PatrolsPlayed) return;
            State.WatchHolder = player.Index;
            Emit(new TitleChanged { Title = MatchTitle.Watch, Player = player.Index });
        }
    }
}
