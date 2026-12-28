using System;
using Hexoria.Core.Board;
using Hexoria.Core.Generation;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Presentation.Board
{
    /// <summary>
    /// Owns the current map and announces changes. Views only listen to it. Online, the host chooses the
    /// number of players and the seed, and every copy of the game rebuilds the same board through <see cref="Load"/>.
    /// </summary>
    public sealed class BoardSession : MonoBehaviour
    {
        [SerializeField] private ContentCatalog catalog;
        [SerializeField, Range(2, 6)] private int startingPlayers = 4;

        [Tooltip("Seed of the first map. 0 picks a random one.")]
        [SerializeField, Min(0)] private int startingSeed = 2026;

        public event Action BoardChanged;

        public ContentCatalog Catalog => catalog;
        public BoardPreset Preset { get; private set; }
        public BoardState Board { get; private set; }
        public FairnessReport Fairness { get; private set; }

        private void Start()
        {
            if (Board == null) Load(FindPreset(startingPlayers), startingSeed == 0 ? RandomSeed() : (uint)startingSeed);
        }

        public void Load(BoardPreset preset, uint seed)
        {
            MapGenerationResult result = catalog.GenerateBoard(preset, seed);
            Preset = preset;
            Board = result.Board;
            Fairness = result.Fairness;
            if (!Fairness.IsFair) Debug.LogWarning($"[Hexoria] Seed {seed} did not reach the fairness limits for '{preset.name}'.");
            BoardChanged?.Invoke();
        }

        public void NewMap() => Load(Preset, RandomSeed());

        public BoardPreset FindPreset(int players) => catalog.FindPreset(players);

        /// <summary>32-bit, so players can read a seed out and type it in.</summary>
        public static uint RandomSeed() => unchecked((uint)Guid.NewGuid().GetHashCode());
    }
}
