using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>A model with one material slot in its owner's colour.</summary>
    public sealed class TeamPiece : MonoBehaviour
    {
        [SerializeField] private MeshRenderer body;
        [SerializeField, Min(0)] private int teamSlot = 1;

        public Material TeamMaterial => body.sharedMaterials[teamSlot];

        public void SetTeam(Material material)
        {
            Material[] materials = body.sharedMaterials;
            materials[teamSlot] = material;
            body.sharedMaterials = materials;
        }
    }
}
