using System;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.UI.Match;
using UnityEngine.UIElements;

namespace Hexoria.UI.Menu
{
    /// <summary>The rules on one page. Costs, limits and cards come from the rules asset, so the text cannot disagree with the game.</summary>
    internal static class HelpPage
    {
        public static void Build(VisualElement page, ContentCatalog catalog, Action back)
        {
            MatchRulesDefinition definition = catalog.MatchRules;
            MatchRules r = definition.Build(catalog, 4);
            var text = new ScrollView { name = "help-text" };
            text.AddToClassList("menu-scroll");
            page.Add(text);

            Section(text, "The aim",
                $"Be the first to reach {r.VictoryTarget} points on your own turn. A settlement is worth {r.SettlementPoints}, a city {r.CityPoints}.");
            Section(text, "The start",
                "Everyone places two settlements, each with a road beside it. Numbers with more dots are rolled more often. The second settlement brings one resource from each region it touches.");
            Section(text, "Your turn",
                "Roll the dice. Every region with that number pays the players who live at its corners: " +
                $"{r.SettlementYield} for a settlement, {r.CityYield} for a city. Then trade and build as much as you like, and end your turn.");

            Section(text, "Building",
                "Roads continue your own roads and buildings. Settlements stand on corners at your roads, and never next to another building. A city replaces one of your settlements.");
            Cost(text, "Road", r.RoadCost, catalog);
            Cost(text, "Settlement", r.SettlementCost, catalog);
            Cost(text, "City", r.CityCost, catalog);
            Cost(text, "Card", r.CardCost, catalog);

            Section(text, "Trading",
                $"The bank gives one resource for {r.BankRatio} equal ones. Build at a harbour to pay less there." +
                (r.PlayerTrading ? " On your turn you can also offer anything to the other players, who may accept, decline or make another offer." : ""));
            Section(text, "The raiders",
                $"On a 7 nobody receives anything. Whoever holds more than {r.HandLimit} resources gives up half. Then you send the raiders to a region, which pays nothing while they are there" +
                (r.RaiderSteals ? ", and you take one resource from a player who lives beside it." : "."));

            Section(text, "Cards", "You may play one card in a turn, but not in the turn you bought it.");
            foreach (CardDefinition card in definition.Cards) Fact(text, card.DisplayName, Ui.Text(card.Description, "help-card"));

            Section(text, "Titles",
                $"{MatchText.Title(MatchTitle.LongestRoad)} goes to the longest road of at least {r.LongestRoadMinimum}, and {MatchText.Title(MatchTitle.Watch)} to the player " +
                $"with the most patrols, at least {r.WatchMinimum}. They are worth {r.LongestRoadPoints} and {r.WatchPoints} points, and others can take them from you.");

            page.Add(Ui.Row(Ui.Button("menu-back", "Back", back, true)));
        }

        private static void Section(VisualElement page, string title, string text)
        {
            page.Add(Ui.Text(title, "menu-section"));
            page.Add(Ui.Text(text, "help-body"));
        }

        private static void Cost(VisualElement page, string what, Bundle cost, ContentCatalog catalog)
        {
            VisualElement value = Ui.Box("help-cost");
            value.Add(Ui.Cost(cost, catalog));
            value.Add(Ui.Text(cost.Describe(catalog), "help-cost-text"));
            Fact(page, what, value);
        }

        private static void Fact(VisualElement page, string key, VisualElement value)
        {
            VisualElement row = Ui.Box("help-fact");
            row.Add(Ui.Text(key, "help-key"));
            row.Add(value);
            page.Add(row);
        }
    }
}
