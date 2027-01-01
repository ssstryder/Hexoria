using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>One card. The painted development cards have English titles and Portuguese rules.
    /// The HUD language selects which part to cover, including on cards already in the hand.</summary>
    internal sealed class CardFace : VisualElement
    {
        public const string Small = "cardface--small", Large = "cardface--large", Tiny = "cardface--tiny";

        private CardFace(Texture2D art, string size)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("cardface");
            if (size != null) AddToClassList(size);
            Add(Ui.Picture(art, "cardface-art"));
        }

        public static CardFace Of(ResourceDefinition resource, string size = null)
        {
            return new CardFace(resource.CardArt, size);
        }

        public static CardFace Of(CardDefinition card, string size = null)
        {
            var face = new CardFace(card.Art, size);
            face.AddToClassList("cardface--development");
            string rule = card.Effect switch
            {
                CardEffect.MoveRaider => "Move the raider.\nSteal 1 resource from\na player on that tile.",
                CardEffect.FreeRoads => "Build two roads\nfor free.",
                CardEffect.TakeFromBank => "Take any two\nresources from\nthe bank.",
                CardEffect.LevyResource => "Choose a resource.\nEach rival gives you\nup to two of it.",
                CardEffect.VictoryPoints => "Worth 1\nvictory point.",
                _ => card.Description
            };
            face.AddText(rule, "cardface-rule");
            face.AddText(Lang.PortugueseName(card.DisplayName).ToUpperInvariant(), "cardface-title");
            face.EnableInClassList("cardface--point", card.Effect == CardEffect.VictoryPoints);
            return face;
        }

        public static CardFace Back(MatchTheme theme, bool development, string size = null)
        {
            var face = new CardFace(development ? theme.DevelopmentBack : theme.ResourceBack, size);
            face.AddToClassList("cardface--back");
            return face;
        }

        /// <summary>A number on the corner of the card.</summary>
        public Label AddBadge(string text = "") => AddText(text, "cardface-badge");

        private Label AddText(string text, string style)
        {
            Label label = Ui.Text(text, style);
            label.pickingMode = PickingMode.Ignore;
            Add(label);
            return label;
        }
    }
}
