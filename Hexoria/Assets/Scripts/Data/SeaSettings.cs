using System;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>Colours of the shared palette texture that code may ask for. Values are its columns; see Blender/scripts/palette.py.</summary>
    public enum PaletteColor
    {
        Sand = 1,
        Foam = 37
    }

    /// <summary>Shape of the sea and the beach, which are built in code to fit each map. The colours of the water are on its material.</summary>
    [Serializable]
    public sealed class SeaSettings
    {
        private const int PaletteColumns = 64;

        public Material Water;
        public Material Beach;
        [Tooltip("Size of the facets of the water near the island.")]
        [Range(0.08f, 0.5f)] public float WaterDetail = 0.19f;
        [Tooltip("How far from land the facets keep that size.")]
        [Min(0f)] public float FineWater = 5f;
        [Tooltip("How much larger each ring of facets is beyond that.")]
        [Range(1.02f, 1.5f)] public float WaterGrowth = 1.05f;
        [Tooltip("The sea is built this far. It must lie beyond anything the camera can show.")]
        [Min(50f)] public float Extent = 400f;
        [Range(0.05f, 0.4f)] public float BeachWidth = 0.24f;
        [Tooltip("Must stay below the bevel of the tiles.")]
        public float BeachTop = 0.115f;

        public PaletteColor SandColor = PaletteColor.Sand;
        public PaletteColor FoamColor = PaletteColor.Foam;

        /// <summary>Texture position of a colour, from its shaded tone (0) to its lit tone (1).</summary>
        public Vector2 Uv(PaletteColor color, float light) => new Vector2(((int)color + 0.5f) / PaletteColumns, 0.06f + 0.88f * Mathf.Clamp01(light));
    }
}
