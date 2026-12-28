using System;
using System.Collections.Generic;
using Hexoria.Core.Generation;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>The shape of a board for a number of players. Each size has its own layout, never a stretched one.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Board Preset", fileName = "MAP_New")]
    public sealed class BoardPreset : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, Range(2, 6)] private int playerCount = 4;
        [SerializeField] private HexRow[] rows = Array.Empty<HexRow>();
        [SerializeField, Min(0)] private int barrenCount = 1;
        [SerializeField, Min(0)] private int harborCount = 9;

        public string DisplayName => displayName;
        public int PlayerCount => playerCount;
        public IReadOnlyList<HexRow> Rows => rows;
        public int BarrenCount => barrenCount;
        public int HarborCount => harborCount;
    }
}
