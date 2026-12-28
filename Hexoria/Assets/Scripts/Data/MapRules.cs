using System;
using System.Collections.Generic;
using Hexoria.Core.Generation;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>Generation rules shared by every board size: terrain mix, harbour ratios and fairness limits.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Map Rules", fileName = "RULES_New")]
    public sealed class MapRules : ScriptableObject
    {
        [Serializable]
        public struct TerrainWeight
        {
            public TerrainDefinition Terrain;
            [Min(0)] public int Weight;
        }

        [SerializeField] private TerrainWeight[] producingTerrain = Array.Empty<TerrainWeight>();
        [SerializeField] private TerrainDefinition barrenTerrain;
        [SerializeField] private NumberShare[] numbers = NumberShare.Standard;
        [SerializeField, Min(0)] private int minGenericHarbors = 2;
        [SerializeField, Min(1)] private int genericHarborRatio = 3;
        [SerializeField, Min(1)] private int resourceHarborRatio = 2;
        [SerializeField] private FairnessLimits fairness = FairnessLimits.Default;
        [SerializeField, Min(1)] private int maxAttempts = 40;
        [SerializeField, Min(0)] private int swapsPerAttempt = 1500;

        public MapGenerationSettings BuildSettings(BoardPreset preset)
        {
            if (!preset) throw new ArgumentNullException(nameof(preset));
            var shares = new List<TerrainShare>(producingTerrain.Length);
            foreach (TerrainWeight entry in producingTerrain)
            {
                if (!entry.Terrain) throw new InvalidOperationException($"{name} has an empty terrain slot.");
                shares.Add(new TerrainShare(entry.Terrain.Id, entry.Terrain.ResourceId, entry.Weight));
            }

            return new MapGenerationSettings
            {
                Rows = preset.Rows,
                Terrains = shares,
                BarrenTerrain = barrenTerrain ? barrenTerrain.Id : default,
                BarrenCount = preset.BarrenCount,
                Numbers = numbers,
                MinGenericHarbors = minGenericHarbors,
                HarborCount = preset.HarborCount,
                GenericHarborRatio = genericHarborRatio,
                ResourceHarborRatio = resourceHarborRatio,
                Fairness = fairness,
                MaxAttempts = maxAttempts,
                SwapsPerAttempt = swapsPerAttempt
            };
        }
    }
}
