using Hexoria.Data;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Holds up a card for a moment: the one just bought, or the one a player puts on the table. It never blocks input.</summary>
    internal sealed class CardStage
    {
        private const long HoldMilliseconds = 2800;
        private readonly VisualElement _root;
        private IVisualElementScheduledItem _end;

        public CardStage(VisualElement root)
        {
            _root = root;
            _root.pickingMode = PickingMode.Ignore;
            Hide();
        }

        /// <summary>The only player who may see this card, or <see cref="SeatGuard.Nobody"/> when it is public.</summary>
        public int SecretOf { get; private set; } = SeatGuard.Nobody;

        public void Show(CardDefinition card, string caption, int secretOf)
        {
            SecretOf = secretOf;
            _root.Clear();
            Label text = Ui.Text(caption, "card-stage-caption");
            text.pickingMode = PickingMode.Ignore;
            _root.Add(text);
            _root.Add(CardFace.Of(card));
            _root.AddToClassList("card-stage--shown");
            _end?.Pause();
            _end = _root.schedule.Execute(Hide).StartingIn(HoldMilliseconds);
        }

        public void Hide()
        {
            _end?.Pause();
            _root.RemoveFromClassList("card-stage--shown");
            // A secret leaves at once. A public card may fade.
            if (SecretOf != SeatGuard.Nobody) _root.Clear();
            SecretOf = SeatGuard.Nobody;
        }
    }
}
