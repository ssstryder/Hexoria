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
            head.Add(Ui.Text((Lang.Pt ? $"{s.Players[seat].Name}, agora jogas tu" : $"{s.Players[seat].Name}, you are next"), "title"));
            panel.Add(head);
            string reason = s.Phase == MatchPhase.Discard ? Lang.T("The raiders want part of your hand.", "O ladrão exige parte das tuas cartas.")
                : s.Offers.Count > 0 ? (Lang.Pt ? $"{s.Players[s.Offers[0].From].Name} tem uma proposta para ti." : $"{s.Players[s.Offers[0].From].Name} has an offer for you.")
                : s.Phase == MatchPhase.Roll ? Lang.T("It is your turn.", "É a tua vez.") : Lang.T("Your turn continues.", "Continua o teu turno.");
            panel.Add(Ui.Text(reason + Lang.T(" Take the seat before you show your hand.", " Senta-te antes de mostrares a tua mão."), "body"));
            panel.Add(Ui.Row(Ui.Button("show-hand", Lang.T("Show my hand", "Mostrar a minha mão"), confirm, true)));
        }

        public void Discard(VisualElement panel, MatchState s, int seat)
        {
            int needed = s.Players[seat].MustDiscard;
            panel.Add(Ui.Text((Lang.Pt ? $"Descarta {needed} recursos" : $"Give up {needed} resources"), "title"));
            panel.Add(Ui.Text(Lang.Pt
                ? $"Tinhas mais de {s.Rules.HandLimit} recursos quando o ladrão chegou."
                : $"You held more than {s.Rules.HandLimit} when the raiders came.", "body"));
            Picker(panel, "discard", needed, r => s.Players[seat].Hand[r], picked => new DiscardResources(seat, picked), Lang.T("Give up", "Descartar"), null, true);
        }

        public void Offer(VisualElement panel, MatchState s, int seat, TradeOffer offer, Action counter)
        {
            panel.Add(Ui.Text((Lang.Pt ? $"{s.Players[offer.From].Name} propõe uma troca" : $"{s.Players[offer.From].Name} offers a trade"), "title"));
            panel.Add(Deal(Lang.T("You get", "Recebes"), offer.Give, Lang.T("You give", "Dás"), offer.Want));
            bool canPay = s.Players[seat].Hand.Covers(offer.Want);
            if (!canPay) panel.Add(Ui.Text(Lang.T("You do not have what they ask for.", "Não tens os recursos pedidos."), "note", "note--warning"));
            Button accept = Ui.Button("accept-offer", Lang.T("Accept", "Aceitar"), () => _submit(new AnswerTrade(seat, offer.Id, true)), true);
            accept.SetEnabled(canPay);
            Button change = Ui.Button("counter-offer", Lang.T("Counteroffer", "Contraproposta"), counter);
            change.SetEnabled(s.Players[seat].Hand.Total > 0);
            panel.Add(Ui.Row(Ui.Button("decline-offer", Lang.T("Decline", "Recusar"), () => _submit(new AnswerTrade(seat, offer.Id, false))), change, accept));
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
            panel.Add(Ui.Text(Lang.Name(definition.Description), "body"));
            string obstacle = Obstacle(s, seat, card, spec);
            if (obstacle != null)
            {
                panel.Add(Ui.Text(Lang.T("Keep it for now", "Guarda a carta por agora"), "title"));
                panel.Add(Ui.Text(obstacle, "note", "note--warning"));
                panel.Add(Ui.Row(Ui.Button("close-dialog", Lang.T("Close", "Fechar"), _close)));
                return;
            }

            panel.Add(Ui.Text(spec.Effect == CardEffect.TakeFromBank ? Lang.T("What do you take?", "O que queres receber?")
                : spec.Effect == CardEffect.LevyResource ? Lang.T("Which resource do you name?", "Que recurso escolhes?")
                : Lang.T("Play this card?", "Queres jogar esta carta?"), "title"));
            switch (spec.Effect)
            {
                case CardEffect.TakeFromBank:
                    Picker(panel, "take", Math.Min(spec.Amount, s.Bank.Total), r => s.Bank[r], take => new PlayCard(seat, card, take), Lang.T("Play", "Jogar"), _close, false);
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
                    panel.Add(Ui.Row(Ui.Button("close-dialog", Lang.T("Keep the card", "Guardar a carta"), _close)));
                    break;
                default:
                    panel.Add(Ui.Row(Ui.Button("close-dialog", Lang.T("Keep the card", "Guardar a carta"), _close),
                        Ui.Button("play-card", Lang.T("Play", "Jogar"), () => _submit(new PlayCard(seat, card)), true)));
                    break;
            }
        }

        private static string Obstacle(MatchState s, int seat, int card, CardSpec spec)
        {
            if (s.CardPlayedThisTurn) return MatchText.Refused(Refusal.CardAlreadyPlayed);
            if (s.Players[seat].CountPlayable(card) == 0) return MatchText.Refused(Refusal.CardBoughtThisTurn);
            if (s.Phase == MatchPhase.Roll && !spec.PlayableBeforeRoll)
                return Lang.T("Roll the dice before you play this card.", "Lança os dados antes de jogares esta carta.");
            if (spec.Effect == CardEffect.TakeFromBank && s.Bank.IsEmpty) return MatchText.Refused(Refusal.BankCannotPay);
            if (spec.Effect == CardEffect.FreeRoads && (s.Players[seat].RoadsLeft == 0 || Placement.LegalRoads(s, seat).Count == 0))
                return Lang.T("You have nowhere to build a road.", "Não tens onde construir uma estrada.");
            return null;
        }

        public void Victim(VisualElement panel, MatchState s, IReadOnlyList<int> victims, Action<int> choose)
        {
            panel.Add(Ui.Text(Lang.T("Who do the raiders rob?", "Quem vai o ladrão roubar?"), "title"));
            VisualElement choices = Ui.Box("choices");
            foreach (int victim in victims)
                choices.Add(Ui.Button("rob-" + victim,
                    $"{s.Players[victim].Name}, {s.Players[victim].Hand.Total}" + Lang.T(" in hand", " na mão"), () => choose(victim)));
            panel.Add(choices);
            panel.Add(Ui.Row(Ui.Button("close-dialog", Lang.T("Choose another region", "Escolher outra região"), _close)));
        }

        /// <summary>Shown to the player whose offer the others are thinking about.</summary>
        public void Waiting(VisualElement panel, MatchState s, int seat, TradeOffer offer)
        {
            panel.Add(Ui.Text(Lang.T("Your offer is on the table", "A tua proposta está em aberto"), "title"));
            panel.Add(Deal(Lang.T("You give", "Dás"), offer.Give, Lang.T("You get", "Recebes"), offer.Want));
            panel.Add(Fact(Lang.T("Still thinking", "Ainda a decidir"), string.Join(", ", offer.Waiting.Select(p => s.Players[p].Name))));
            panel.Add(Ui.Row(Ui.Button("withdraw-offer", Lang.T("Withdraw", "Retirar proposta"), () => _submit(new CancelTrade(seat, offer.Id)))));
        }

        public void Reconnecting(VisualElement panel, Hexoria.Online.OnlineSession online)
        {
            panel.Add(Ui.Text(Lang.T("The connection was lost", "Perdeste a ligação"), "title"));
            panel.Add(Ui.Text(online.KeepsSeats
                ? Lang.T("Trying to recover your seat. The match may continue while you are away.",
                    "Estamos a recuperar o teu lugar. A partida pode continuar sem ti.")
                : Lang.T("Reconnecting to the room. If the host left, another player will take over.",
                    "A restabelecer a ligação à sala. Se o anfitrião saiu, outro jogador assumirá essa função."), "body"));
            panel.Add(Ui.ReconnectCountdown(online));
            panel.Add(Ui.Row(Ui.Button("stop-reconnecting", Lang.T("Stop trying", "Desistir"), online.Leave)));
        }

        public void Leave(VisualElement panel, string consequence, Action leave)
        {
            panel.Add(Ui.Text(Lang.T("Leave this match?", "Queres sair da partida?"), "title"));
            panel.Add(Ui.Text(consequence, "body"));
            panel.Add(Ui.Row(Ui.Button("close-dialog", Lang.T("Keep playing", "Continuar a jogar"), _close),
                Ui.Button("confirm-leave", Lang.T("Leave match", "Sair da partida"), leave, true)));
        }

        public void Victory(VisualElement panel, MatchState s, string note, params Button[] next)
        {
            panel.Add(Ui.Text((Lang.Pt ? $"{s.Players[s.Winner].Name} venceu" : $"{s.Players[s.Winner].Name} wins"), "title", "title--large"));
            panel.Add(Ui.Text((Lang.Pt ? $"Após {s.Round} rondas." : $"After {s.Round} rounds."), "body"));
            VisualElement table = Ui.Box("facts");
            foreach (PlayerState p in s.Players.OrderByDescending(p => s.TotalPoints(p.Index)).ThenBy(p => p.Index))
            {
                int hidden = s.TotalPoints(p.Index) - s.PublicPoints(p.Index);
                VisualElement row = Fact(p.Name, s.TotalPoints(p.Index) + Lang.T(" points", " pontos")
                    + (hidden > 0 ? $", {hidden}" + Lang.T(" from cards", " em cartas") : ""));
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
                confirm.text = $"{verb} ({Total()}{Lang.T(" of ", " de ")}{needed})";
                if (fromHand) _hand.Raise(Picked());
            }

            VisualElement row = Ui.Box("card-row");
            for (int r = 0; r < kinds; r++)
            {
                int resource = r;
                row.Add(picks[r] = new CardPick($"{id}-{r}", _catalog.Resources[r],
                    () => Total() >= needed ? picks[resource]?.Value ?? 0 : limit(resource), Refresh,
                    limit(r) + (fromHand ? Lang.T(" in hand", " na mão") : Lang.T(" in bank", " no banco"))));
            }
            panel.Add(row);
            confirm = Ui.Button("confirm-" + id, "", () => _submit(command(Picked())), true);
            VisualElement buttons = Ui.Row();
            if (cancel != null) buttons.Add(Ui.Button("close-dialog", Lang.T("Keep the card", "Guardar a carta"), cancel));
            buttons.Add(confirm);
            panel.Add(buttons);
            if (fromHand) _hand.Connect(r => picks[r].Take());
            Refresh();
        }
    }
}
