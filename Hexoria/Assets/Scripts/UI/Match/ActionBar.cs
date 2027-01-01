using System;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.Presentation.Match;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>What the player can do, as loose cards and buttons beside the hand.</summary>
    internal sealed class ActionBar
    {
        private readonly ContentCatalog _catalog;
        private readonly PlacementController _placement;
        private readonly Button _roll, _road, _settlement, _city, _buyCard, _trade, _end;

        public ActionBar(VisualElement root, ContentCatalog catalog, MatchTheme theme, PlacementController placement, Action<int> startTrade,
            Action roll, Action buyCard, Action trade, Action end, Action<int> openCard)
        {
            _catalog = catalog;
            _placement = placement;
            Hand = new HandFan(root.Q("hand"), root.Q("hud"), catalog, theme, startTrade, openCard);

            VisualElement actions = root.Q("actions");
            actions.Clear();
            actions.Add(_road = Build("build-road", Ui.Picture(theme.RoadIcon, "build-icon"), () => placement.Choose(BuildTool.Road)));
            actions.Add(_settlement = Build("build-settlement", Ui.Picture(theme.SettlementIcon, "build-icon"), () => placement.Choose(BuildTool.Settlement)));
            actions.Add(_city = Build("build-city", Ui.Picture(theme.CityIcon, "build-icon"), () => placement.Choose(BuildTool.City)));
            actions.Add(_buyCard = Build("buy-card", CardFace.Back(theme, true, CardFace.Tiny), buyCard));
            VisualElement turn = Ui.Box("turn-buttons");
            turn.Add(_trade = Ui.Button("open-trade", "", trade));
            turn.Add(_roll = Ui.Button("roll-dice", "", roll, true));
            turn.Add(_end = Ui.Button("end-turn", "", end, true));
            actions.Add(turn);
            Translate();
        }

        public HandFan Hand { get; }

        public void Translate()
        {
            _road.Q<Label>(className: "build-name").text = Lang.Name("Road");
            _settlement.Q<Label>(className: "build-name").text = Lang.Name("Settlement");
            _city.Q<Label>(className: "build-name").text = Lang.Name("City");
            _buyCard.Q<Label>(className: "build-name").text = Lang.T("Card", "Carta");
            _trade.text = Lang.T("Trade", "Trocar");
            _roll.text = Lang.T("Roll dice", "Lançar");
            _end.text = Lang.T("End turn", "Fim do turno");
        }

        private static Button Build(string name, VisualElement picture, Action action)
        {
            Button button = Ui.Button(name, "", action);
            button.RemoveFromClassList("secondary");
            button.AddToClassList("build");
            button.Add(Ui.Text("", "build-name"));
            button.Add(picture);
            return button;
        }

        /// <summary>Costs come from the rules of this match.</summary>
        public void ShowCosts(MatchRules rules)
        {
            foreach ((Button button, Bundle cost) in new[]
                     {
                         (_road, rules.RoadCost), (_settlement, rules.SettlementCost), (_city, rules.CityCost), (_buyCard, rules.CardCost)
                     })
            {
                button.Q(className: "cost")?.RemoveFromHierarchy();
                button.Add(Ui.Cost(cost, _catalog));
            }
        }

        /// <summary>Stops every action and leaves the numbers as they are, for the time the dice are in the air.</summary>
        public void Lock()
        {
            foreach (Button b in new[] { _road, _settlement, _city, _buyCard, _trade, _roll, _end }) b.SetEnabled(false);
            Hand.Lock();
        }

        /// <param name="covered">Player whose hand lies face down while nobody may see it.</param>
        public void Refresh(MatchState s, int viewer, int covered, bool blocked)
        {
            bool canAct = !blocked && viewer != SeatGuard.Nobody && viewer == s.CurrentPlayer && s.SeatToAct == viewer;
            bool main = canAct && s.Phase == MatchPhase.Main;
            _roll.style.display = s.Phase == MatchPhase.Main || s.Phase == MatchPhase.MoveRaider || s.IsSetup ? DisplayStyle.None : DisplayStyle.Flex;
            _end.style.display = _roll.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
            _roll.SetEnabled(canAct && s.Phase == MatchPhase.Roll);
            _end.SetEnabled(main);
            _trade.SetEnabled(main && s.Players[viewer].Hand.Total > 0);
            _buyCard.SetEnabled(main && s.DeckCount > 0 && s.Players[viewer].Hand.Covers(s.Rules.CardCost));
            foreach ((Button button, BuildTool tool) in new[]
                     { (_road, BuildTool.Road), (_settlement, BuildTool.Settlement), (_city, BuildTool.City) })
            {
                button.SetEnabled(main && _placement.CanChoose(tool));
                button.EnableInClassList("build--active", _placement.Tool == tool);
            }
            Hand.Refresh(s, viewer, covered, main, canAct && (s.Phase == MatchPhase.Main || s.Phase == MatchPhase.Roll));
        }
    }
}
