using Hexoria.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>One playing card, face up or face down. The picture is the whole card: nothing is drawn over it but a chosen amount. The size comes from a style class, so every place shows the same card.</summary>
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
