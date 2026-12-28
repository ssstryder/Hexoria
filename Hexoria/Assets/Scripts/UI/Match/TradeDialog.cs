using System;
using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Composes a trade with the bank or an offer to players. With an offer to answer, it composes a counteroffer.</summary>
    internal sealed class TradeDialog
    {
        private readonly MatchState _state;
        private readonly int _player;
        private readonly TradeOffer _counterTo;
        private readonly CardPick[] _give, _take;
        private readonly List<(int player, Toggle toggle)> _partners = new List<(int, Toggle)>();
        private readonly Button _bank, _offer;
        private readonly Label _hint;
        private readonly HandFan _hand;
        private readonly ContentCatalog _catalog;
        private readonly bool _ready;

        public TradeDialog(VisualElement panel, MatchState state, ContentCatalog catalog, MatchTheme theme, HandFan hand, int player,
            TradeOffer counterTo, Action<MatchCommand> submit, Action close, int startWith = -1)
        {
            _state = state;
            _player = player;
            _counterTo = counterTo;
            _hand = hand;
            int kinds = catalog.Resources.Count;
            _give = new CardPick[kinds];
            _take = new CardPick[kinds];

            panel.Add(Ui.Text(counterTo == null ? "Trade" : $"Counteroffer to {state.Players[counterTo.From].Name}", "title"));
            _catalog = catalog;
            VisualElement giveRow = Ui.Box("card-row"), takeRow = Ui.Box("card-row");
            for (int r = 0; r < kinds; r++)
            {
                int resource = r;
                string held = state.Players[player].Hand[r] + " in hand";
                string[] captions = counterTo == null ? new[] { held, $"Bank {state.BankRatioFor(player, r)} : 1" } : new[] { held };
                giveRow.Add(_give[r] = new CardPick("give-" + r, catalog.Resources[r],
                    () => _take[resource]?.Value > 0 ? 0 : state.Players[player].Hand[resource], Refresh, captions));
                takeRow.Add(_take[r] = new CardPick("get-" + r, catalog.Resources[r],
                    () => _give[resource].Value > 0 ? 0 : state.Rules.BankPerResource, Refresh));
            }
            VisualElement table = Ui.Box("trade-table");
            table.Add(Side("You give", giveRow));
            table.Add(Side("You get", takeRow));
            panel.Add(table);

            bool playersToo = state.Rules.PlayerTrading;
            if (counterTo == null && playersToo)
            {
                VisualElement partners = Ui.Box("partners");
                partners.Add(Ui.Text("Offer to", "key"));
                foreach (PlayerState p in state.Players)
                {
                    if (p.Index == player) continue;
                    var toggle = new Toggle(p.Name) { name = "partner-" + p.Index, value = true };
                    toggle.labelElement.enableRichText = false;
                    toggle.AddToClassList("partner");
                    toggle.style.borderLeftColor = theme.Teams[p.Index].Color;
                    toggle.RegisterValueChangedCallback(_ => Refresh());
                    partners.Add(toggle);
                    _partners.Add((p.Index, toggle));
                }
                panel.Add(partners);
            }
            panel.Add(_hint = Ui.Text("", "note"));

            _offer = Ui.Button("send-offer", counterTo == null ? "Offer to players" : "Send counteroffer",
                () => submit(new OfferTrade(player, Give, Take, Partners(), counterTo?.Id ?? 0)), counterTo != null);
            _bank = Ui.Button("trade-bank", "Trade with the bank", () => submit(new TradeWithBank(player, Give, Take)), true);
            VisualElement buttons = Ui.Row(Ui.Button("close-dialog", counterTo == null ? "Close" : "Back", close));
            if (playersToo) buttons.Add(_offer);
            if (counterTo == null) buttons.Add(_bank);
            panel.Add(buttons);

            if (counterTo != null)
                for (int r = 0; r < kinds; r++)
                {
                    // Starts from the offer as this player would accept it, as far as their hand allows.
                    if (counterTo.Want[r] > 0) _give[r].Set(Math.Min(counterTo.Want[r], state.Players[player].Hand[r]));
                    if (counterTo.Give[r] > 0) _take[r].Set(counterTo.Give[r]);
                }
            hand.Connect(r => _give[r].Take());
            _ready = true;
            if (startWith >= 0) _give[startWith].Take();
            Refresh();
        }

        private Bundle Give => Read(_give);
        private Bundle Take => Read(_take);

        private static Bundle Read(CardPick[] picks)
        {
            var counts = new int[picks.Length];
            for (int i = 0; i < counts.Length; i++) counts[i] = picks[i].Value;
            return new Bundle(counts);
        }

        private static VisualElement Side(string title, VisualElement cards)
        {
            VisualElement side = Ui.Box("trade-side");
            side.Add(Ui.Text(title, "trade-title"));
            side.Add(cards);
            return side;
        }

        private List<int> Partners()
        {
            var to = new List<int>();
            if (_counterTo != null) to.Add(_counterTo.From);
            foreach ((int player, Toggle toggle) in _partners) if (toggle.value) to.Add(player);
            return to;
        }

        private void Refresh()
        {
            if (!_ready) return; // still being built
            foreach (CardPick p in _give) p.Refresh();
            foreach (CardPick p in _take) p.Refresh();
            _hand.Raise(Give);
            bool sides = TradeRules.CheckSides(_state.Rules, Give, Take) == Refusal.None;
            bool payable = _state.Players[_player].Hand.Covers(Give);
            Refusal bank = TradeRules.CheckBank(_state, _player, Give, Take);
            _bank.SetEnabled(bank == Refusal.None);
            _offer.SetEnabled(sides && payable && Partners().Count > 0);
            _hint.text = !sides ? "Press cards to choose what you give and what you get. The cards in your hand work too."
                : _counterTo != null ? "The proposer can accept or decline this."
                : bank == Refusal.None ? "The bank accepts this."
                : bank == Refusal.BankCannotPay ? MatchText.Refused(bank)
                : BankWants();
        }

        /// <summary>Says what the bank asks for, when it is a plain swap of one resource.</summary>
        private string BankWants()
        {
            int kind = -1;
            for (int r = 0; r < _give.Length; r++)
            {
                if (_give[r].Value == 0) continue;
                if (kind >= 0) return "The bank does not take these amounts, but players might.";
                kind = r;
            }
            string resource = _catalog.Resources[kind].DisplayName.ToLowerInvariant();
            return $"The bank gives 1 card for {_state.BankRatioFor(_player, kind)} {resource}. Players might agree to this.";
        }
    }
}
