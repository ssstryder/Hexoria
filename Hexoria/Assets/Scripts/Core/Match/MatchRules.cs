using System;
using System.Collections.Generic;
using Hexoria.Core.Board;

namespace Hexoria.Core.Match
{
    public enum CardEffect
    {
        VictoryPoints,
        MoveRaider,
        FreeRoads,
        TakeFromBank,
        LevyResource
    }

    public sealed class CardSpec
    {
        public CardSpec(string id, CardEffect effect, int count, int amount, bool beforeRoll = false)
        {
            Id = id;
            Effect = effect;
            Count = count;
            Amount = amount;
            PlayableBeforeRoll = beforeRoll;
        }

        public string Id { get; }
        public CardEffect Effect { get; }
        public int Count { get; }

        /// <summary>Points, roads, or resources, depending on the effect.</summary>
        public int Amount { get; }
        public bool PlayableBeforeRoll { get; }
    }

    /// <summary>Every number that shapes a match. Built from a ScriptableObject by the data layer.</summary>
    public sealed class MatchRules
    {
        /// <summary>Order defines the positions used by <see cref="Bundle"/>.</summary>
        public IReadOnlyList<ResourceId> Resources = Array.Empty<ResourceId>();
        public IReadOnlyList<CardSpec> Cards = Array.Empty<CardSpec>();

        public Bundle RoadCost, SettlementCost, CityCost, CardCost;
        public int RoadsPerPlayer = 15;
        public int SettlementsPerPlayer = 5;
        public int CitiesPerPlayer = 4;
        public int BankPerResource = 19;

        public int VictoryTarget = 10;
        public int SettlementPoints = 1;
        public int CityPoints = 2;
        public int SettlementYield = 1;
        public int CityYield = 2;

        public int LongestRoadMinimum = 5;
        public int LongestRoadPoints = 2;
        public int WatchMinimum = 3;
        public int WatchPoints = 2;

        /// <summary>A roll of the raider number makes players above this limit discard half their hand.</summary>
        public int HandLimit = 7;
        public bool RaiderSteals = true;

        public int BankRatio = 4;
        public bool PlayerTrading = true;
        public int MaxOpenOffersPerPlayer = 3;

        /// <summary>Relative chance of each face of one die, starting at 1.</summary>
        public IReadOnlyList<int> DieWeights = new[] { 1, 1, 1, 1, 1, 1 };

        public int IndexOf(ResourceId resource)
        {
            for (int i = 0; i < Resources.Count; i++) if (Resources[i] == resource) return i;
            throw new KeyNotFoundException($"Resource '{resource}' is not part of these rules.");
        }

        public bool Contains(ResourceId resource)
        {
            for (int i = 0; i < Resources.Count; i++) if (Resources[i] == resource) return true;
            return false;
        }

        /// <summary>Returns a problem description, or null when a match can be played with these rules.</summary>
        public string Validate()
        {
            if (Resources.Count == 0) return "No resources are configured.";
            foreach (Bundle cost in new[] { RoadCost, SettlementCost, CityCost, CardCost })
            {
                if (!cost.IsValid(Resources.Count)) return "A cost is negative or uses an unknown resource.";
                if (cost.IsEmpty) return "Every building and card needs a cost.";
            }
            if (RoadsPerPlayer < 2 || SettlementsPerPlayer < 2) return "Setup needs two roads and two settlements per player.";
            if (VictoryTarget < 1) return "The victory target must be positive.";
            if (BankRatio < 1 || BankPerResource < 1 || HandLimit < 1) return "Bank ratio, bank supply and hand limit must be positive.";
            if (DieWeights.Count != 6) return "A die needs six weights.";
            int sum = 0;
            foreach (int w in DieWeights)
            {
                if (w < 0) return "Die weights cannot be negative.";
                sum += w;
            }
            if (sum == 0) return "All die weights are zero.";
            foreach (CardSpec card in Cards)
                if (card.Count < 0 || card.Amount < 1) return $"Card '{card.Id}' has an invalid count or amount.";
            return null;
        }
    }
}
