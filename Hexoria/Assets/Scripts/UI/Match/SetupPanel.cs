using System.Collections.Generic;
using Hexoria.Data;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Player names and options before a match.</summary>
    internal sealed class SetupPanel
    {
        private readonly VisualElement _names;
        private readonly Toggle _hideHands;
        private readonly List<TextField> _fields = new List<TextField>();
        private int _players;

        public SetupPanel(VisualElement root, MatchTheme theme)
        {
            _names = root.Q("player-names");
            _hideHands = root.Q<Toggle>("hide-hands");
            _names.Clear();
            for (int i = 0; i < theme.Teams.Count; i++)
            {
                VisualElement row = Ui.Box("name-row");
                var field = new TextField { name = "player-name-" + i, value = DefaultName(i), maxLength = 14 };
                field.AddToClassList("name-field");
                row.Add(Ui.Swatch(theme.Teams[i].Color));
                row.Add(field);
                _names.Add(row);
                _fields.Add(field);
            }
        }

        public bool HideHands => _hideHands.value;

        public void SetPlayers(int players)
        {
            _players = players;
            for (int i = 0; i < _fields.Count; i++) _fields[i].parent.style.display = i < players ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Empty names get their default and repeated names a number, so the log is never ambiguous.</summary>
        public string[] Names()
        {
            var names = new string[_players];
            var used = new HashSet<string>();
            for (int i = 0; i < _players; i++)
            {
                string name = _fields[i].value.Trim();
                if (name.Length == 0) name = DefaultName(i);
                string unique = name;
                for (int n = 2; !used.Add(unique); n++) unique = $"{name} {n}";
                names[i] = unique;
            }
            return names;
        }

        private static string DefaultName(int i) => $"Player {i + 1}";
    }
}
