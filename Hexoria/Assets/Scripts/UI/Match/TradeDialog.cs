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

            panel.Add(Ui.Text(counterTo == null ? Lang.T("Trade", "Trocar")
                : Lang.T("Counteroffer to ", "Contraproposta para ") + state.Players[counterTo.From].Name, "title"));
            _catalog = catalog;
            VisualElement giveRow = Ui.Box("card-row"), takeRow = Ui.Box("card-row");
            for (int r = 0; r < kinds; r++)
            {
                int resource = r;
                string held = state.Players[player].Hand[r] + Lang.T(" in hand", " na mão");
                string[] captions = counterTo == null ? new[] { held, Lang.T("Bank ", "Banco ") + $"{state.BankRatioFor(player, r)} : 1" } : new[] { held };
                giveRow.Add(_give[r] = new CardPick("give-" + r, catalog.Resources[r],
                    () => _take[resource]?.Value > 0 ? 0 : state.Players[player].Hand[resource], Refresh, captions));
                takeRow.Add(_take[r] = new CardPick("get-" + r, catalog.Resources[r],
                    () => _give[resource].Value > 0 ? 0 : state.Rules.BankPerResource, Refresh));
            }
            VisualElement table = Ui.Box("trade-table");
            table.Add(Side(Lang.T("You give", "Dás"), giveRow));
            table.Add(Side(Lang.T("You get", "Recebes"), takeRow));
            panel.Add(table);

            bool playersToo = state.Rules.PlayerTrading;
            if (counterTo == null && playersToo)
            {
                VisualElement partners = Ui.Box("partners");
                partners.Add(Ui.Text(Lang.T("Offer to", "Propor a"), "key"));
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

            _offer = Ui.Button("send-offer", counterTo == null ? Lang.T("Offer to players", "Propor aos jogadores") : Lang.T("Send counteroffer", "Enviar contraproposta"),
                () => submit(new OfferTrade(player, Give, Take, Partners(), counterTo?.Id ?? 0)), counterTo != null);
            _bank = Ui.Button("trade-bank", Lang.T("Trade with the bank", "Trocar com o banco"), () => submit(new TradeWithBank(player, Give, Take)), true);
            VisualElement buttons = Ui.Row(Ui.Button("close-dialog", counterTo == null ? Lang.T("Close", "Fechar") : Lang.T("Back", "Voltar"), close));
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
            _hint.text = !sides ? Lang.T("Press cards to choose what you give and what you get. The cards in your hand work too.",
                "Seleciona as cartas que queres dar e receber. Também podes escolher cartas da tua mão.")
                : _counterTo != null ? Lang.T("The proposer can accept or decline this.", "Quem fez a proposta pode aceitar ou recusar.")
                : bank == Refusal.None ? Lang.T("The bank accepts this.", "O banco aceita esta troca.")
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
                if (kind >= 0) return Lang.T("The bank does not take these amounts, but players might.",
                    "O banco não aceita estas quantidades, mas os outros jogadores podem aceitar.");
                kind = r;
            }
            string resource = Lang.Name(_catalog.Resources[kind].DisplayName);
            int ratio = _state.BankRatioFor(_player, kind);
            return Lang.Pt
                ? $"O banco dá 1 carta por {ratio} de {resource}. Os outros jogadores podem aceitar a troca."
                : $"The bank gives 1 card for {ratio} {resource}. Players might agree to this.";
        }
    }
}
