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

            Section(text, Lang.T("The aim", "Objetivo"), Lang.T(
                $"Be the first to reach {r.VictoryTarget} points on your own turn. A settlement is worth {r.SettlementPoints}, a city {r.CityPoints}.",
                $"Ganha quem chegar primeiro aos {r.VictoryTarget} pontos no seu turno. Cada povoação vale {r.SettlementPoints} e cada cidade vale {r.CityPoints}."));
            Section(text, Lang.T("The start", "Preparação"), Lang.T(
                "Everyone places two settlements, each with a road beside it. Numbers with more dots are rolled more often. The second settlement brings one resource from each region it touches.",
                "Cada jogador coloca duas povoações, cada uma com uma estrada ao lado. Os números com mais pontos saem mais vezes nos dados. Recebes um recurso de cada região junto à tua segunda povoação."));
            Section(text, Lang.T("Your turn", "O teu turno"), Lang.T(
                "Roll the dice. Every region with that number pays the players who live at its corners: " +
                $"{r.SettlementYield} for a settlement, {r.CityYield} for a city. Then trade and build as much as you like, and end your turn.",
                $"Lança os dados. Cada região com esse número dá recursos a quem construiu nos seus vértices. Cada povoação recebe {r.SettlementYield} e cada cidade recebe {r.CityYield}. Depois podes fazer trocas e construir à vontade. Quando acabares, termina o turno."));

            Section(text, Lang.T("Building", "Construção"), Lang.T(
                "Roads continue your own roads and buildings. Settlements stand on corners at your roads, and never next to another building. A city replaces one of your settlements.",
                "Liga as novas estradas às tuas estradas ou construções. Constrói povoações nos vértices das tuas estradas, nunca ao lado de outra construção. Uma cidade substitui uma das tuas povoações."));
            Cost(text, Lang.T("Road", "Estrada"), r.RoadCost, catalog);
            Cost(text, Lang.T("Settlement", "Povoação"), r.SettlementCost, catalog);
            Cost(text, Lang.T("City", "Cidade"), r.CityCost, catalog);
            Cost(text, Lang.T("Card", "Carta"), r.CardCost, catalog);

            Section(text, Lang.T("Trading", "Trocas"), Lang.T(
                $"The bank gives one resource for {r.BankRatio} equal ones. Build at a harbour to pay less there.",
                $"O banco dá-te um recurso em troca de {r.BankRatio} recursos iguais. Constrói junto a um porto para obteres condições melhores.") +
                (r.PlayerTrading ? Lang.T(" On your turn you can also offer anything to the other players, who may accept, decline or make another offer.",
                    " No teu turno também podes propor trocas aos outros jogadores. Podem aceitar, recusar ou fazer uma contraproposta.") : ""));
            Section(text, Lang.T("The raiders", "O ladrão"), Lang.T(
                $"On a 7 nobody receives anything. Whoever holds more than {r.HandLimit} resources gives up half. Then you send the raiders to a region, which pays nothing while they are there",
                $"Se sair um 7, ninguém recebe recursos. Quem tiver mais de {r.HandLimit} recursos devolve metade. Depois moves o ladrão para uma região, que deixa de produzir enquanto ele lá estiver") +
                (r.RaiderSteals ? Lang.T(", and you take one resource from a player who lives beside it.",
                    ". Rouba um recurso a um jogador que tenha construído nessa região.") : "."));

            Section(text, Lang.T("Cards", "Cartas"), Lang.T("You may play one card in a turn, but not in the turn you bought it.",
                "Só podes jogar uma carta por turno. As cartas que comprares neste turno só podem ser jogadas a partir do próximo."));
            foreach (CardDefinition card in definition.Cards)
                Fact(text, Lang.Name(card.DisplayName), Ui.Text(Lang.Name(card.Description), "help-card"));

            string road = MatchText.Title(MatchTitle.LongestRoad), watch = MatchText.Title(MatchTitle.Watch);
            Section(text, Lang.T("Titles", "Títulos"), Lang.T(
                $"{road} goes to the longest road of at least {r.LongestRoadMinimum}, and {watch} to the player " +
                $"with the most patrols, at least {r.WatchMinimum}. They are worth {r.LongestRoadPoints} and {r.WatchPoints} points, and others can take them from you.",
                $"Quem tiver a estrada mais longa, com pelo menos {r.LongestRoadMinimum} troços, ganha o título {road} e recebe {r.LongestRoadPoints} pontos. " +
                $"Quem tiver jogado mais patrulhas, no mínimo {r.WatchMinimum}, ganha o título {watch} e recebe {r.WatchPoints} pontos. Os outros jogadores podem conquistar os teus títulos."));

            page.Add(Ui.Row(Ui.Button("menu-back", Lang.T("Back", "Voltar"), back, true)));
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
