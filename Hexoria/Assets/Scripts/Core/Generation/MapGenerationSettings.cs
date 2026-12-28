using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;

namespace Hexoria.Core.Generation
{
    /// <summary>A horizontal run of land hexes: Count hexes starting at axial column QStart in row R.</summary>
    [Serializable]
    public struct HexRow
    {
        public int R;
        public int QStart;
        public int Count;

        public HexRow(int r, int qStart, int count)
        {
            R = r;
            QStart = qStart;
            Count = count;
        }
    }

    /// <summary>A terrain the generator can place, and its share of the producing hexes.</summary>
    public readonly struct TerrainShare
    {
        public readonly TerrainId Terrain;
        public readonly ResourceId Resource;
        public readonly int Weight;

        public TerrainShare(TerrainId terrain, ResourceId resource, int weight)
        {
            Terrain = terrain;
            Resource = resource;
            Weight = weight;
        }
    }

    /// <summary>A dice number the generator can place, and its share of the producing hexes.</summary>
    [Serializable]
    public struct NumberShare
    {
        public int Number;
        public int Weight;

        public NumberShare(int number, int weight)
        {
            Number = number;
            Weight = weight;
        }

        /// <summary>Every number twice as often as 2 and 12, which are the rarest rolls.</summary>
        public static NumberShare[] Standard => new[]
        {
            new NumberShare(2, 1), new NumberShare(3, 2), new NumberShare(4, 2), new NumberShare(5, 2), new NumberShare(6, 2),
            new NumberShare(8, 2), new NumberShare(9, 2), new NumberShare(10, 2), new NumberShare(11, 2), new NumberShare(12, 1)
        };
    }

    /// <summary>Limits a map must meet to count as fair.</summary>
    [Serializable]
    public struct FairnessLimits
    {
        /// <summary>Highest allowed production (ways out of 36) of one building site.</summary>
        public int MaxSitePips;

        /// <summary>Largest allowed group of touching hexes with the same terrain.</summary>
        public int MaxTerrainCluster;

        /// <summary>How far a resource's average pips per hex may stray from the board average, in percent.</summary>
        public int MaxResourceDeviationPercent;

        public static FairnessLimits Default => new FairnessLimits
        {
            MaxSitePips = 12,
            MaxTerrainCluster = 2,
            MaxResourceDeviationPercent = 25
        };
    }

    /// <summary>Everything the generator needs. Built from ScriptableObjects by the data layer.</summary>
    public sealed class MapGenerationSettings
    {
        public IReadOnlyList<HexRow> Rows = Array.Empty<HexRow>();
        public IReadOnlyList<TerrainShare> Terrains = Array.Empty<TerrainShare>();

        public IReadOnlyList<NumberShare> Numbers = NumberShare.Standard;

        public TerrainId BarrenTerrain;
        public int BarrenCount = 1;

        public int HarborCount;
        /// <summary>Harbours that must stay general. The rest favour one resource each, while there are resources left.</summary>
        public int MinGenericHarbors = 2;
        public int GenericHarborRatio = 3;
        public int ResourceHarborRatio = 2;

        public FairnessLimits Fairness = FairnessLimits.Default;

        /// <summary>Full restarts allowed before giving up on fairness.</summary>
        public int MaxAttempts = 40;

        /// <summary>Swaps tried per attempt while improving a layout.</summary>
        public int SwapsPerAttempt = 1500;

        public List<HexCoord> LandHexes()
        {
            var set = new HashSet<HexCoord>();
            foreach (HexRow row in Rows)
                for (int i = 0; i < row.Count; i++) set.Add(new HexCoord(row.QStart + i, row.R));
            var list = new List<HexCoord>(set);
            list.Sort();
            return list;
        }

        /// <summary>Returns a problem description, or null when the settings can produce a map.</summary>
        public string Validate()
        {
            int land = LandHexes().Count;
            if (land == 0) return "The layout has no hexes.";
            if (Terrains.Count == 0) return "No producing terrain is configured.";
            if (BarrenCount < 0 || BarrenCount >= land) return "Barren count must leave at least one producing hex.";
            if (BarrenCount > 0 && BarrenTerrain.IsNone) return "Barren hexes are requested but no barren terrain is set.";
            if (HarborCount < 0 || MinGenericHarbors < 0) return "Harbour counts cannot be negative.";
            int numberWeight = 0;
            foreach (NumberShare n in Numbers)
            {
                if (DiceOdds.Pips(n.Number) == 0 || n.Number == DiceOdds.BlockerRoll) return $"{n.Number} cannot be a production number.";
                if (n.Weight < 0) return $"Number {n.Number} has a negative weight.";
                numberWeight += n.Weight;
            }
            if (numberWeight == 0) return "All number weights are zero.";
            if (MaxAttempts < 1) return "At least one attempt is required.";
            int weight = 0;
            foreach (TerrainShare t in Terrains)
            {
                if (t.Terrain.IsNone || t.Resource.IsNone) return "Every producing terrain needs an id and a resource.";
                if (t.Weight < 0) return $"Terrain {t.Terrain} has a negative weight.";
                weight += t.Weight;
            }
            return weight == 0 ? "All terrain weights are zero." : null;
        }
    }
}
