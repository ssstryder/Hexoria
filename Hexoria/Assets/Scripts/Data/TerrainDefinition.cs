using System;
using System.Collections.Generic;
using Hexoria.Core.Board;
using UnityEngine;

namespace Hexoria.Data
{
    [CreateAssetMenu(menuName = "Hexoria/Terrain", fileName = "TER_New")]
    public sealed class TerrainDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in saves and network messages. Never change it after release.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;

        [Tooltip("Leave empty for terrain that produces nothing.")]
        [SerializeField] private ResourceDefinition resource;

        [Tooltip("Interchangeable tile models. One is picked per hex from the map seed.")]
        [SerializeField] private GameObject[] tilePrefabs = Array.Empty<GameObject>();

        public TerrainId Id => new TerrainId(id);
        public string DisplayName => displayName;
        public string Description => description;
        public ResourceDefinition Resource => resource;
        public ResourceId ResourceId => resource ? resource.Id : ResourceId.None;
        public IReadOnlyList<GameObject> TilePrefabs => tilePrefabs;
    }
}
