using Hexoria.Core.Board;
using UnityEngine;

namespace Hexoria.Data
{
    [CreateAssetMenu(menuName = "Hexoria/Resource", fileName = "RES_New")]
    public sealed class ResourceDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in saves and network messages. Never change it after release.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Color color = Color.white;

        [Tooltip("Small 3D symbol, used on harbour signs and later for resource effects.")]
        [SerializeField] private GameObject symbolPrefab;

        [Header("Interface")]
        [SerializeField] private Texture2D cardArt;
        [SerializeField] private Texture2D icon;

        public ResourceId Id => new ResourceId(id);
        public string DisplayName => displayName;
        public Color Color => color;
        public GameObject SymbolPrefab => symbolPrefab;

        /// <summary>Picture that fills the resource card.</summary>
        public Texture2D CardArt => cardArt;

        /// <summary>Small symbol without a background, for costs.</summary>
        public Texture2D Icon => icon;
    }
}
