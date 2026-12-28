using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Contents of the smaller dialogs. Each method fills an empty panel.</summary>
    internal sealed class MatchDialogs
    {
        private readonly ContentCatalog _catalog;
        private readonly MatchTheme _theme;
        private readonly Action<MatchCommand> _submit;
        private readonly Action _close;
        private readonly HandFan _hand;

        public MatchDialogs(ContentCatalog catalog, MatchTheme theme, HandFan hand, Action<MatchCommand> submit, Action close)
        {
            _catalog = catalog;
            _theme = theme;
            _hand = hand;
            _submit = submit;
            _close = close;
        }

        public void HandOver(VisualElement panel, MatchState s, int seat, Action confirm)
        {
            VisualElement head = Ui.Box("tile-head");
            head.Add(Ui.Swatch(_theme.Teams[seat].Color));
            head.Add(Ui.Text($"{s.Players[seat].Name}, you are next", "title"));
            panel.Add(head);
            string reason = s.Phase == MatchPhase.Discard ? "The raiders want part of your hand."
                : s.Offers.Count > 0 ? $"{s.Players[s.Offers[0].From].Name} has an offer for you."
                : s.Phase == MatchPhase.Roll ? "It is your turn." : "Your turn continues.";
            panel.Add(Ui.Text(reason + " Take the seat before you show your hand.", "body"));
            panel.Add(Ui.Row(Ui.Button("show-hand", "Show my hand", confirm, true)));
        }

        public void Discard(VisualElement panel, MatchState s, int seat)
        {
            int needed = s.Players[seat].MustDiscard;
            panel.Add(Ui.Text($"Give up {needed} resources", "title"));
            panel.Add(Ui.Text($"You held more than {s.Rules.HandLimit} when the raiders came.", "body"));
            Picker(panel, "discard", needed, r => s.Players[seat].Hand[r], picked => new DiscardResources(seat, picked), "Give up", null, true);
        }

        public void Offer(VisualElement panel, MatchState s, int seat, TradeOffer offer, Action counter)
        {
            panel.Add(Ui.Text($"{s.Players[offer.From].Name} offers a trade", "title"));
            panel.Add(Deal("You get", offer.Give, "You give", offer.Want));
            bool canPay = s.Players[seat].Hand.Covers(offer.Want);
            if (!canPay) panel.Add(Ui.Text("You do not have what they ask for.", "note", "note--warning"));
            Button accept = Ui.Button("accept-offer", "Accept", () => _submit(new AnswerTrade(seat, offer.Id, true)), true);
            accept.SetEnabled(canPay);
            Button change = Ui.Button("counter-offer", "Counteroffer", counter);
            change.SetEnabled(s.Players[seat].Hand.Total > 0);
            panel.Add(Ui.Row(Ui.Button("decline-offer", "Decline", () => _submit(new AnswerTrade(seat, offer.Id, false))), change, accept));
        }

        public void Card(VisualElement panel, MatchState s, int seat, int card)
        {
            CardDefinition definition = _catalog.MatchRules.Cards[card];
            CardSpec spec = s.Rules.Cards[card];
            VisualElement spread = Ui.Box("card-spread"), side = Ui.Box("card-side");
            spread.Add(CardFace.Of(definition, CardFace.Large));
            spread.Add(side);
            panel.Add(spread);
            panel = side; // everything the player chooses stands beside the card
            panel.Add(Ui.Text(definition.Description, "body"));
            string obstacle = Obstacle(s, seat, card, spec);
            if (obstacle != null)
            {
                panel.Add(Ui.Text("Keep it for now", "title"));
                panel.Add(Ui.Text(obstacle, "note", "note--warning"));
                panel.Add(Ui.Row(Ui.Button("close-dialog", "Close", _close)));
                return;
            }

            panel.Add(Ui.Text(spec.Effect == CardEffect.TakeFromBank ? "What do you take?"
                : spec.Effect == CardEffect.LevyResource ? "Which resource do you name?" : "Play this card?", "title"));
            switch (spec.Effect)
            {
                case CardEffect.TakeFromBank:
                    Picker(panel, "take", Math.Min(spec.Amount, s.Bank.Total), r => s.Bank[r], take => new PlayCard(seat, card, take), "Play", _close, false);
                    break;
                case CardEffect.LevyResource:
                    VisualElement choices = Ui.Box("card-row");
                    for (int r = 0; r < _catalog.Resources.Count; r++)
                    {
                        int resource = r;
                        var choice = new Button(() => _submit(new PlayCard(seat, card, resource: resource))) { name = "levy-" + r };
                        choice.AddToClassList("pick-card");
                        choice.Add(CardFace.Of(_catalog.Resources[r], CardFace.Small));
                        choices.Add(choice);
                    }
                    panel.Add(choices);
                    panel.Add(Ui.Row(Ui.Button("close-dialog", "Keep the card", _close)));
                    break;
                default:
                    panel.Add(Ui.Row(Ui.Button("close-dialog", "Keep the card", _close),
                        Ui.Button("play-card", "Play", () => _submit(new PlayCard(seat, card)), true)));
                    break;
            }
        }

        private static string Obstacle(MatchState s, int seat, int card, CardSpec spec)
        {
            if (s.CardPlayedThisTurn) return MatchText.Refused(Refusal.CardAlreadyPlayed);
            if (s.Players[seat].CountPlayable(card) == 0) return MatchText.Refused(Refusal.CardBoughtThisTurn);
            if (s.Phase == MatchPhase.Roll && !spec.PlayableBeforeRoll) return "Roll the dice before you play this card.";
            if (spec.Effect == CardEffect.TakeFromBank && s.Bank.IsEmpty) return MatchText.Refused(Refusal.BankCannotPay);
            if (spec.Effect == CardEffect.FreeRoads && (s.Players[seat].RoadsLeft == 0 || Placement.LegalRoads(s, seat).Count == 0))
                return "You have nowhere to build a road.";
            return null;
        }

        public void Victim(VisualElement panel, MatchState s, IReadOnlyList<int> victims, Action<int> choose)
        {
            panel.Add(Ui.Text("Who do the raiders rob?", "title"));
            VisualElement choices = Ui.Box("choices");
            foreach (int victim in victims)
                choices.Add(Ui.Button("rob-" + victim, $"{s.Players[victim].Name}, {s.Players[victim].Hand.Total} in hand", () => choose(victim)));
            panel.Add(choices);
            panel.Add(Ui.Row(Ui.Button("close-dialog", "Choose another region", _close)));
        }

        /// <summary>Shown to the player whose offer the others are thinking about.</summary>
        public void Waiting(VisualElement panel, MatchState s, int seat, TradeOffer offer)
        {
            panel.Add(Ui.Text("Your offer is on the table", "title"));
            panel.Add(Deal("You give", offer.Give, "You get", offer.Want));
            panel.Add(Fact("Still thinking", string.Join(", ", offer.Waiting.Select(p => s.Players[p].Name))));
            panel.Add(Ui.Row(Ui.Button("withdraw-offer", "Withdraw", () => _submit(new CancelTrade(seat, offer.Id)))));
        }

        public void Reconnecting(VisualElement panel, Action leave)
        {
            panel.Add(Ui.Text("The connection was lost", "title"));
            panel.Add(Ui.Text("Trying to get you back to your seat. The match waits a little while for you.", "body"));
            panel.Add(Ui.Row(Ui.Button("stop-reconnecting", "Stop trying", leave)));
        }

        public void Leave(VisualElement panel, string consequence, Action leave)
        {
            panel.Add(Ui.Text("Leave this match?", "title"));
            panel.Add(Ui.Text(consequence, "body"));
            panel.Add(Ui.Row(Ui.Button("close-dialog", "Keep playing", _close), Ui.Button("confirm-leave", "Leave match", leave, true)));
        }

        public void Victory(VisualElement panel, MatchState s, string note, params Button[] next)
        {
            panel.Add(Ui.Text($"{s.Players[s.Winner].Name} wins", "title", "title--large"));
            panel.Add(Ui.Text($"After {s.Round} rounds.", "body"));
            VisualElement table = Ui.Box("facts");
            foreach (PlayerState p in s.Players.OrderByDescending(p => s.TotalPoints(p.Index)).ThenBy(p => p.Index))
            {
                int hidden = s.TotalPoints(p.Index) - s.PublicPoints(p.Index);
                VisualElement row = Fact(p.Name, s.TotalPoints(p.Index) + " points" + (hidden > 0 ? $", {hidden} from cards" : ""));
                row.Insert(0, Ui.Swatch(_theme.Teams[p.Index].Color));
                row.AddToClassList("standing");
                table.Add(row);
            }
            panel.Add(table);
            if (note.Length > 0) panel.Add(Ui.Text(note, "note"));
            panel.Add(Ui.Row(next));
        }

        private VisualElement Deal(string firstTitle, Bundle first, string secondTitle, Bundle second)
        {
            VisualElement deal = Ui.Box("trade-table");
            foreach ((string title, Bundle cards) in new[] { (firstTitle, first), (secondTitle, second) })
            {
                VisualElement side = Ui.Box("trade-side", "trade-side--plain");
                side.Add(Ui.Text(title, "trade-title"));
                side.Add(Ui.Cards(cards, _catalog));
                deal.Add(side);
            }
            return deal;
        }

        private static VisualElement Fact(string key, string value)
        {
            VisualElement row = Ui.Box("fact");
            row.Add(Ui.Text(key, "key"));
            row.Add(Ui.Text(value, "value"));
            return row;
        }

        /// <summary>Lets the player pick an exact number of cards, either from their own hand or from the bank.</summary>
        private void Picker(VisualElement panel, string id, int needed, Func<int, int> limit, Func<Bundle, MatchCommand> command, string verb,
            Action cancel, bool fromHand)
        {
            int kinds = _catalog.Resources.Count;
            var picks = new CardPick[kinds];
            Button confirm = null;
            int Total() => picks.Sum(x => x?.Value ?? 0);
            Bundle Picked() => new Bundle(picks.Select(x => x.Value).ToArray());
            void Refresh()
            {
                if (confirm == null) return;
                foreach (CardPick pick in picks) pick.Refresh();
                confirm.SetEnabled(Total() == needed);
                confirm.text = $"{verb} ({Total()} of {needed})";
                if (fromHand) _hand.Raise(Picked());
            }

            VisualElement row = Ui.Box("card-row");
            for (int r = 0; r < kinds; r++)
            {
                int resource = r;
                row.Add(picks[r] = new CardPick($"{id}-{r}", _catalog.Resources[r],
                    () => Total() >= needed ? picks[resource]?.Value ?? 0 : limit(resource), Refresh, $"{limit(r)} in {(fromHand ? "hand" : "bank")}"));
            }
            panel.Add(row);
            confirm = Ui.Button("confirm-" + id, "", () => _submit(command(Picked())), true);
            VisualElement buttons = Ui.Row();
            if (cancel != null) buttons.Add(Ui.Button("close-dialog", "Keep the card", cancel));
            buttons.Add(confirm);
            panel.Add(buttons);
            if (fromHand) _hand.Connect(r => picks[r].Take());
            Refresh();
        }
    }
}
