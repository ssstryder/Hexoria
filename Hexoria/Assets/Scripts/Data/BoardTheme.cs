using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>Board pieces and measurements that are not tied to one terrain. Swap this asset to re-skin the board.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Board Theme", fileName = "THEME_New")]
    public sealed class BoardTheme : ScriptableObject
    {
        [Header("Measurements (must match the Blender models)")]
        [SerializeField, Min(0.01f)] private float hexOuterRadius = 1f;
        [SerializeField] private float tileTop = 0.2f;
        [SerializeField] private float seaTop = 0.09f;

        [Header("Sea and surroundings")]
        [SerializeField] private SeaSettings sea = new SeaSettings();
        [Tooltip("Rocks in open water beside the coast. Never placed at a harbour.")]
        [SerializeField] private GameObject[] reefs = Array.Empty<GameObject>();
        [SerializeField, Range(0, 100)] private int reefPercent = 20;

        [Header("Pieces")]
        [SerializeField] private GameObject numberToken;
        [SerializeField] private GameObject harbor;
        [SerializeField] private GameObject harborPlaque;
        [SerializeField] private GameObject hexFrame;

        public float HexOuterRadius => hexOuterRadius;
        public float TileTop => tileTop;
        public float SeaTop => seaTop;
        public SeaSettings Sea => sea;
        public IReadOnlyList<GameObject> Reefs => reefs;
        public int ReefPercent => reefPercent;
        public GameObject NumberToken => numberToken;
        public GameObject Harbor => harbor;
        public GameObject HarborPlaque => harborPlaque;
        public GameObject HexFrame => hexFrame;
    }
}
