using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Match;
using UnityEngine;

namespace Hexoria.Data
{
    [Serializable]
    public struct ResourceAmount
    {
        public ResourceDefinition Resource;
        [Min(0)] public int Count;
    }

    /// <summary>All match numbers in one asset. A game mode is another copy of it.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Match Rules", fileName = "MATCH_New")]
    public sealed class MatchRulesDefinition : ScriptableObject
    {
        [Header("Costs")]
        [SerializeField] private ResourceAmount[] road = Array.Empty<ResourceAmount>();
        [SerializeField] private ResourceAmount[] settlement = Array.Empty<ResourceAmount>();
        [SerializeField] private ResourceAmount[] city = Array.Empty<ResourceAmount>();
        [SerializeField] private ResourceAmount[] card = Array.Empty<ResourceAmount>();

        [Header("Supply")]
        [SerializeField, Min(2)] private int roadsPerPlayer = 15;
        [SerializeField, Min(2)] private int settlementsPerPlayer = 5;
        [SerializeField, Min(0)] private int citiesPerPlayer = 4;
        [SerializeField, Min(1)] private int bankPerResource = 19;
        [Tooltip("From this number of players on, the larger bank and deck are used.")]
        [SerializeField, Range(2, 7)] private int largeTableFrom = 5;
        [SerializeField, Min(1)] private int bankPerResourceLargeTable = 24;

        [Header("Victory")]
        [SerializeField, Min(1)] private int victoryTarget = 10;
        [SerializeField, Min(0)] private int settlementPoints = 1;
        [SerializeField, Min(0)] private int cityPoints = 2;
        [SerializeField, Min(1)] private int longestRoadMinimum = 5;
        [SerializeField, Min(0)] private int longestRoadPoints = 2;
        [SerializeField, Min(1)] private int watchMinimum = 3;
        [SerializeField, Min(0)] private int watchPoints = 2;

        [Header("Production, raiders and trade")]
        [SerializeField, Min(0)] private int settlementYield = 1;
        [SerializeField, Min(0)] private int cityYield = 2;
        [SerializeField, Min(1)] private int handLimit = 7;
        [SerializeField] private bool raiderSteals = true;
        [SerializeField, Min(1)] private int bankRatio = 4;
        [SerializeField] private bool playerTrading = true;
        [SerializeField, Min(1)] private int maxOpenOffersPerPlayer = 3;
        [Tooltip("Relative chance of each die face from 1 to 6. Equal weights are fair dice.")]
        [SerializeField] private int[] dieWeights = { 1, 1, 1, 1, 1, 1 };

        [Header("Deck")]
        [SerializeField] private CardDefinition[] cards = Array.Empty<CardDefinition>();

        /// <summary>Same order as <see cref="MatchRules.Cards"/>, so a card position works in both.</summary>
        public IReadOnlyList<CardDefinition> Cards => cards;

        public MatchRules Build(ContentCatalog catalog, int players)
        {
            bool large = players >= largeTableFrom;
            var ids = new ResourceId[catalog.Resources.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = catalog.Resources[i].Id;
            var specs = new CardSpec[cards.Length];
            for (int i = 0; i < specs.Length; i++) specs[i] = cards[i].Build(large);

            var rules = new MatchRules
            {
                Resources = ids,
                Cards = specs,
                RoadsPerPlayer = roadsPerPlayer,
                SettlementsPerPlayer = settlementsPerPlayer,
                CitiesPerPlayer = citiesPerPlayer,
                BankPerResource = large ? bankPerResourceLargeTable : bankPerResource,
                VictoryTarget = victoryTarget,
                SettlementPoints = settlementPoints,
                CityPoints = cityPoints,
                SettlementYield = settlementYield,
                CityYield = cityYield,
                LongestRoadMinimum = longestRoadMinimum,
                LongestRoadPoints = longestRoadPoints,
                WatchMinimum = watchMinimum,
                WatchPoints = watchPoints,
                HandLimit = handLimit,
                RaiderSteals = raiderSteals,
                BankRatio = bankRatio,
                PlayerTrading = playerTrading,
                MaxOpenOffersPerPlayer = maxOpenOffersPerPlayer,
                DieWeights = (int[])dieWeights.Clone()
            };
            rules.RoadCost = Cost(road, rules);
            rules.SettlementCost = Cost(settlement, rules);
            rules.CityCost = Cost(city, rules);
            rules.CardCost = Cost(card, rules);
            return rules;
        }

        private Bundle Cost(ResourceAmount[] amounts, MatchRules rules)
        {
            Bundle cost = Bundle.Empty;
            foreach (ResourceAmount a in amounts)
            {
                if (!a.Resource) throw new InvalidOperationException($"{name} has a cost without a resource.");
                cost += Bundle.Of(rules.IndexOf(a.Resource.Id), a.Count);
            }
            return cost;
        }
    }
}
