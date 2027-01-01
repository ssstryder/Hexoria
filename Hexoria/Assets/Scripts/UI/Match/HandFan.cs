using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>
    /// The viewer's hand as a fan of cards: one card for every resource and every development card. While a dialog asks for
    /// resources, pressing a card in the hand answers it. A hand nobody may see is a fan of card backs.
    /// </summary>
    internal sealed class HandFan
    {
        // Proportions of the fan, relative to the size of one card.
        private const float Overlap = 0.52f, GroupGap = 0.14f, Spread = 0.86f;
        private const float DegreesPerCard = 1.7f, MaxDegrees = 11f, Drop = 0.09f;
        private const float LeanShare = 0.6f; // the part of a leaning card that stands beside the actions, which are lower than the cards
        private const long DealMilliseconds = 20;

        private enum Kind { Resource, Development, ResourceBack, DevelopmentBack }

        private sealed class Slot
        {
            public Kind Kind;
            public int Index, Copy;
            public VisualElement Root;
            public bool SameAs(Slot o) => o.Kind == Kind && o.Index == Index && o.Copy == Copy;
            public bool SameGroup(Slot o) => o.Kind == Kind && o.Index == Index;
        }

        private readonly VisualElement _root, _screen;
        private readonly ContentCatalog _catalog;
        private readonly MatchTheme _theme;
        private readonly Action<int> _startTrade, _openCard;
        private readonly Label[] _counts;
        private readonly Label _empty;
        private readonly List<Slot> _slots = new List<Slot>();
        private Action<int> _picked;
        private Slot _hovered;
        private bool _canTrade;
        private Bundle _raised;

        public HandFan(VisualElement root, VisualElement screen, ContentCatalog catalog, MatchTheme theme, Action<int> startTrade, Action<int> openCard)
        {
            _root = root;
            _screen = screen;
            _catalog = catalog;
            _theme = theme;
            _startTrade = startTrade;
            _openCard = openCard;
            _root.Clear();
            _counts = new Label[catalog.Resources.Count];
            for (int r = 0; r < _counts.Length; r++)
            {
                _counts[r] = Ui.Text("0", "hand-count");
                _counts[r].name = "hand-" + catalog.Resources[r].Id.Value;
                _counts[r].pickingMode = PickingMode.Ignore;
                _root.Add(_counts[r]);
            }
            _root.Add(_empty = Ui.Text(EmptyMessage, "hand-empty"));
            _empty.pickingMode = PickingMode.Ignore;
            _root.RegisterCallback<GeometryChangedEvent>(_ => Arrange());
        }

        private static string EmptyMessage => Lang.T("No cards in hand", "Sem cartas na mão");

        public void Translate()
        {
            _empty.text = EmptyMessage;
            foreach (Slot slot in _slots)
            {
                if (slot.Kind == Kind.Resource)
                {
                    slot.Root.Clear();
                    slot.Root.Add(CardFace.Of(_catalog.Resources[slot.Index]));
                }
                else if (slot.Kind == Kind.Development)
                {
                    slot.Root.Clear();
                    slot.Root.Add(CardFace.Of(_catalog.MatchRules.Cards[slot.Index]));
                }
            }
        }

        /// <summary>Cards pressed in the hand go to this receiver until <see cref="Release"/>.</summary>
        public void Connect(Action<int> picked) => _picked = picked;

        public void Release()
        {
            _picked = null;
            Raise(default);
        }

        /// <summary>Lifts the cards that are part of what the player is composing.</summary>
        public void Raise(Bundle bundle)
        {
            _raised = bundle;
            foreach (Slot slot in _slots)
                slot.Root.EnableInClassList("hand-slot--raised", slot.Kind == Kind.Resource && slot.Copy < RaisedCount(slot.Index));
        }

        private int RaisedCount(int resource) => _raised[resource];

        /// <param name="covered">Player whose hidden hand lies on the table when there is no viewer.</param>
        public void Refresh(MatchState s, int viewer, int covered, bool canTrade, bool canPlay)
        {
            bool known = viewer != SeatGuard.Nobody;
            _canTrade = canTrade;
            var wanted = new List<Slot>();
            for (int r = 0; r < _counts.Length; r++)
            {
                int count = known ? s.Players[viewer].Hand[r] : 0;
                _counts[r].text = known ? count.ToString() : "–";
                _counts[r].style.display = count > 1 ? DisplayStyle.Flex : DisplayStyle.None;
                for (int i = 0; i < count; i++) wanted.Add(new Slot { Kind = Kind.Resource, Index = r, Copy = i });
            }
            if (known)
                foreach (IGrouping<int, int> cards in s.Players[viewer].Cards.GroupBy(c => c).OrderBy(g => g.Key))
                    for (int i = 0; i < cards.Count(); i++) wanted.Add(new Slot { Kind = Kind.Development, Index = cards.Key, Copy = i });
            else if (covered != SeatGuard.Nobody)
            {
                // How many there are of each sort is public, as the score board shows. What they are is not.
                for (int i = 0; i < s.Players[covered].Hand.Total; i++) wanted.Add(new Slot { Kind = Kind.ResourceBack, Copy = i });
                for (int i = 0; i < s.Players[covered].Cards.Count; i++) wanted.Add(new Slot { Kind = Kind.DevelopmentBack, Copy = i });
            }

            foreach (Slot old in _slots.Where(o => !wanted.Any(o.SameAs)).ToList())
            {
                if (_hovered == old) _hovered = null;
                old.Root.RemoveFromHierarchy();
                _slots.Remove(old);
            }
            for (int i = 0; i < wanted.Count; i++)
            {
                if (i < _slots.Count && _slots[i].SameAs(wanted[i])) continue;
                wanted[i].Root = Build(wanted[i]);
                _slots.Insert(i, wanted[i]);
                _root.Insert(i, wanted[i].Root);
            }
            foreach (Slot slot in _slots)
            {
                if (slot.Kind == Kind.Resource) slot.Root.EnableInClassList("hand-slot--live", canTrade || _picked != null);
                if (slot.Kind != Kind.Development || !(slot.Root is Button button)) continue;
                button.SetEnabled(canPlay);
            }
            _empty.style.display = _slots.Count == 0 && (known || covered != SeatGuard.Nobody) ? DisplayStyle.Flex : DisplayStyle.None;
            Raise(_raised);
            Arrange();
        }

        /// <summary>Nothing in the hand can be used, for example while the dice are in the air.</summary>
        public void Lock()
        {
            _canTrade = false;
            foreach (Slot slot in _slots)
            {
                slot.Root.RemoveFromClassList("hand-slot--live");
                if (slot.Root is Button button) button.SetEnabled(false);
            }
        }

        private VisualElement Build(Slot slot)
        {
            VisualElement root;
            switch (slot.Kind)
            {
                case Kind.Resource:
                    root = new VisualElement { name = $"hand-card-{slot.Index}-{slot.Copy}" };
                    root.Add(CardFace.Of(_catalog.Resources[slot.Index]));
                    root.RegisterCallback<ClickEvent>(_ => OnResource(slot.Index));
                    break;
                case Kind.Development:
                    CardDefinition card = _catalog.MatchRules.Cards[slot.Index];
                    bool plays = card.Effect != CardEffect.VictoryPoints; // points count by themselves, so there is nothing to press
                    root = plays ? new Button(() => _openCard(slot.Index)) { name = "card-" + slot.Index } : new VisualElement { name = "point-card-" + slot.Copy };
                    root.Add(CardFace.Of(card));
                    break;
                default:
                    root = new VisualElement { name = "hand-back" };
                    root.Add(CardFace.Back(_theme, slot.Kind == Kind.DevelopmentBack));
                    break;
            }
            root.AddToClassList("hand-slot");
            if (slot.Kind == Kind.Development) root.AddToClassList("hand-slot--development");
            if (slot.Kind == Kind.ResourceBack || slot.Kind == Kind.DevelopmentBack) root.AddToClassList("hand-slot--back");
            root.AddToClassList("hand-slot--dealt"); // starts below the edge and rises into the hand
            root.usageHints = UsageHints.DynamicTransform;
            root.schedule.Execute(() => root.RemoveFromClassList("hand-slot--dealt")).StartingIn(DealMilliseconds);
            root.RegisterCallback<PointerEnterEvent>(_ => Hover(slot));
            root.RegisterCallback<PointerLeaveEvent>(_ => { if (_hovered == slot) Hover(null); });
            return root;
        }

        private void OnResource(int resource)
        {
            if (_picked != null) _picked(resource);
            else if (_canTrade) _startTrade(resource);
        }

        private void Hover(Slot slot)
        {
            _hovered = slot;
            Arrange();
        }

        private void Arrange()
        {
            float area = _root.layout.width;
            if (_slots.Count == 0 || !(area > 1f)) return;
            foreach (Slot slot in _slots)
            {
                if (slot.Root.resolvedStyle.width > 1f) continue;
                slot.Root.RegisterCallbackOnce<GeometryChangedEvent>(_ => Arrange()); // not laid out yet
                return;
            }

            // The two sorts of card are equally tall but not equally wide.
            int n = _slots.Count, groups = 1;
            float Width(int i) => _slots[i].Root.resolvedStyle.width;
            float height = _slots[0].Root.resolvedStyle.height, width = Width(0), steps = 0f;
            for (int i = 1; i < n; i++)
            {
                if (!_slots[i].SameGroup(_slots[i - 1])) groups++;
                steps += Width(i - 1) * Overlap;
            }
            float gap = groups > 1 ? Mathf.Min(width * GroupGap, area * 0.15f / (groups - 1)) : 0f;
            float turn = Mathf.Min(MaxDegrees, n * DegreesPerCard);
            float lean = height * LeanShare * Mathf.Sin(turn * Mathf.Deg2Rad);
            float room = area - 2f * lean - Width(n - 1) - gap * (groups - 1);
            float squeeze = steps > 0f ? Mathf.Clamp01(room / steps) : 1f;
            float span = steps * squeeze + gap * (groups - 1) + Width(n - 1);

            // In the middle of the screen, unless the actions beside it need the room.
            float middle = Mathf.Clamp(_screen.worldBound.center.x - _root.worldBound.xMin, lean + span / 2f, Mathf.Max(lean + span / 2f, area - lean - span / 2f));
            float reach = Mathf.Max(span / 2f, width * 2f);
            float x = middle - span / 2f;
            int hovered = _hovered == null ? -1 : _slots.IndexOf(_hovered);
            float open = hovered < 0 ? 0f : Width(hovered) * Mathf.Max(0f, Spread - Overlap * squeeze);
            float groupStart = x;
            for (int i = 0; i < n; i++)
            {
                if (i > 0)
                {
                    bool newGroup = !_slots[i].SameGroup(_slots[i - 1]);
                    x += Width(i - 1) * Overlap * squeeze + (newGroup ? gap : 0f);
                    if (newGroup) groupStart = x;
                }
                // Cards after the one under the pointer make room, so it can be seen whole.
                float shown = x + (hovered >= 0 && i > hovered ? open : 0f);
                float t = Mathf.Clamp((x + Width(i) / 2f - middle) / reach, -1f, 1f);
                VisualElement root = _slots[i].Root;
                root.style.translate = new Translate(shown, t * t * height * Drop);
                root.style.rotate = new Rotate(t * turn);
                if (_slots[i].Kind == Kind.Resource)
                {
                    float center = (groupStart + x + Width(i)) / 2f;
                    float bend = Mathf.Clamp((center - middle) / reach, -1f, 1f);
                    Label count = _counts[_slots[i].Index];
                    count.style.translate = new Translate(center + bend * turn * height * Mathf.Deg2Rad, bend * bend * height * Drop);
                }
            }
        }
    }
}
