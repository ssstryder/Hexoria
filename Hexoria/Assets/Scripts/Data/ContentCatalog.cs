using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>
    /// The content available to a match, looked up by id. Expansions will contribute further catalogues in Phase 5, so
    /// nothing else should hold direct lists of terrain or resources.
    /// </summary>
    [CreateAssetMenu(menuName = "Hexoria/Content Catalog", fileName = "CAT_New")]
    public sealed class ContentCatalog : ScriptableObject
    {
        [SerializeField] private ResourceDefinition[] resources = Array.Empty<ResourceDefinition>();
        [SerializeField] private TerrainDefinition[] terrains = Array.Empty<TerrainDefinition>();
        [SerializeField] private BoardPreset[] boardPresets = Array.Empty<BoardPreset>();
        [SerializeField] private MapRules mapRules;
        [SerializeField] private MatchRulesDefinition matchRules;

        public IReadOnlyList<ResourceDefinition> Resources => resources;
        public IReadOnlyList<TerrainDefinition> Terrains => terrains;
        public IReadOnlyList<BoardPreset> BoardPresets => boardPresets;
        public MapRules MapRules => mapRules;
        public MatchRulesDefinition MatchRules => matchRules;

        public BoardPreset FindPreset(int players)
        {
            foreach (BoardPreset preset in boardPresets)
                if (preset.PlayerCount == players) return preset;
            throw new ArgumentException($"No board preset for {players} players.", nameof(players));
        }

        /// <summary>The only way the game makes a map, so the same preset and seed are the same map everywhere.</summary>
        public MapGenerationResult GenerateBoard(BoardPreset preset, uint seed) => MapGenerator.Generate(mapRules.BuildSettings(preset), seed);

        public TerrainDefinition GetTerrain(TerrainId id)
        {
            foreach (TerrainDefinition t in terrains) if (t && t.Id == id) return t;
            throw new KeyNotFoundException($"Terrain '{id}' is not in catalogue '{name}'.");
        }

        public ResourceDefinition GetResource(ResourceId id)
        {
            foreach (ResourceDefinition r in resources) if (r && r.Id == id) return r;
            throw new KeyNotFoundException($"Resource '{id}' is not in catalogue '{name}'.");
        }
    }
}
