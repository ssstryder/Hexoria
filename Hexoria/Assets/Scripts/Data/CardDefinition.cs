using Hexoria.Core.Match;
using UnityEngine;

namespace Hexoria.Data
{
    [CreateAssetMenu(menuName = "Hexoria/Card", fileName = "CARD_New")]
    public sealed class CardDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in saves and network messages. Never change it after release.")]
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private CardEffect effect;
        [Tooltip("Points, roads or resources, depending on the effect.")]
        [SerializeField, Min(1)] private int amount = 1;
        [SerializeField] private bool playableBeforeRoll;
        [SerializeField, Min(0)] private int copies = 2;
        [Tooltip("Copies in the deck at large tables.")]
        [SerializeField, Min(0)] private int copiesLargeTable = 3;

        [SerializeField] private Texture2D art;

        public Texture2D Art => art;
        public string DisplayName => displayName;
        public string Description => description;
        public CardEffect Effect => effect;
        public int Amount => amount;

        public CardSpec Build(bool largeTable) => new CardSpec(id, effect, largeTable ? copiesLargeTable : copies, amount, playableBeforeRoll);
    }
}
