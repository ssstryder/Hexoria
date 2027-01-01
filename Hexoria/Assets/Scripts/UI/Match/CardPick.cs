using System;
using Hexoria.Data;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>A resource card that is picked by pressing it, as many times as wanted. The button below puts one back.</summary>
    internal sealed class CardPick : VisualElement
    {
        private readonly Button _more, _less;
        private readonly Label _badge;
        private readonly Func<int> _max;
        private readonly Action _changed;

        public CardPick(string id, ResourceDefinition resource, Func<int> max, Action changed, params string[] captions)
        {
            name = id;
            _max = max;
            _changed = changed;
            AddToClassList("pick");
            Add(_more = new Button(Take) { name = id + "-more", tooltip = Lang.Name(resource.DisplayName) });
            _more.AddToClassList("pick-card");
            CardFace face = CardFace.Of(resource, CardFace.Small);
            _badge = face.AddBadge();
            _more.Add(face);
            foreach (string caption in captions) Add(Ui.Text(caption, "pick-caption"));
            Add(_less = new Button(() => Set(Value - 1)) { name = id + "-less", text = "−" });
            _less.AddToClassList("pick-less");
            Refresh();
        }

        public int Value { get; private set; }

        /// <summary>Picks one more, when that is possible.</summary>
        public void Take()
        {
            if (Value < _max()) Set(Value + 1);
        }

        public void Set(int value)
        {
            Value = Math.Max(0, value);
            _changed();
        }

        public void Refresh()
        {
            bool canTake = Value < _max();
            _badge.text = Value.ToString();
            _badge.style.display = Value > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _less.style.visibility = Value > 0 ? Visibility.Visible : Visibility.Hidden; // keeps its place
            _more.SetEnabled(canTake);
            EnableInClassList("pick--chosen", Value > 0);
            EnableInClassList("pick--off", Value == 0 && !canTake);
        }
    }
}
