using System.Collections.Generic;
using Hexoria.Data;
using Hexoria.Core.Match;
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
        private readonly VisualElement _difficulty, _counts;
        private readonly Label _title, _level, _name;
        private readonly Label _info;
        public BotDifficulty Difficulty { get; private set; } = BotDifficulty.Normal;

        public SetupPanel(VisualElement root, MatchTheme theme, System.Action<int> selectCount)
        {
            _names = root.Q("player-names");
            _hideHands = root.Q<Toggle>("hide-hands");
            _names.Clear();
            _info = root.Q<Label>("solo-info");
            _title = root.Q<Label>("solo-title");
            _level = root.Q<Label>("solo-level");
            _name = root.Q<Label>("solo-name");
            _difficulty = root.Q("difficulty");
            _counts = root.Q("solo-count");
            _counts.Clear();
            _difficulty.Clear();
            for (int i = 1; i < theme.Teams.Count; i++)
            {
                int count = i;
                var button = new Button(() => selectCount(count + 1)) { name = "opponents-" + count, text = count.ToString() };
                button.AddToClassList("step");
                _counts.Add(button);
            }
            foreach (BotDifficulty level in System.Enum.GetValues(typeof(BotDifficulty)))
            {
                var button = new Button(() => { Difficulty = level; ShowDifficulty(); }) { name = "difficulty-" + level };
                button.AddToClassList("step");
                _difficulty.Add(button);
            }
            ShowDifficulty();
            for (int i = 0; i < theme.Teams.Count; i++)
            {
                VisualElement row = Ui.Box("name-row");
                var field = new TextField { name = "player-name-" + i, value = DefaultName(i), maxLength = 14 };
                field.AddToClassList("name-field");
                if (i > 0) row.AddToClassList("computer-name");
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
            ShowDifficulty();
            for (int i = 0; i < _fields.Count; i++) _fields[i].parent.style.display = i < players ? StyleKeyword.Null : new StyleEnum<DisplayStyle>(DisplayStyle.None);
        }

        /// <summary>Empty names get their default and repeated names a number, so the log is never ambiguous.</summary>
        public string[] Names(bool solo = false)
        {
            var names = new string[_players];
            var used = new HashSet<string>();
            for (int i = 0; i < _players; i++)
            {
                string name = solo && i > 0 ? $"CPU {i}" : _fields[i].value.Trim();
                if (name.Length == 0) name = DefaultName(i);
                string unique = name;
                for (int n = 2; !used.Add(unique); n++) unique = $"{name} {n}";
                names[i] = unique;
            }
            return names;
        }

        private void ShowDifficulty()
        {
            _title.text = Lang.T("Single player", "Jogar a solo");
            _name.text = Lang.T("Your name", "O teu nome");
            _info.text = Lang.T("Computer opponents", "Adversários virtuais");
            _level.text = Lang.T("Difficulty", "Dificuldade");
            ((Button)_difficulty[0]).text = Lang.T("Easy", "Fácil");
            ((Button)_difficulty[1]).text = "Normal";
            ((Button)_difficulty[2]).text = Lang.T("Hard", "Difícil");
            for (int i = 0; i < _difficulty.childCount; i++) _difficulty[i].EnableInClassList("chosen", i == (int)Difficulty);
            for (int i = 0; i < _counts.childCount; i++) _counts[i].EnableInClassList("chosen", i + 2 == _players);
        }

        public void Translate()
        {
            ShowDifficulty();
            for (int i = 0; i < _fields.Count; i++)
            {
                string previous = Lang.Pt ? $"Player {i + 1}" : $"Jogador {i + 1}";
                if (_fields[i].value == previous) _fields[i].value = DefaultName(i);
            }
        }

        private static string DefaultName(int i) => Lang.Pt ? $"Jogador {i + 1}" : $"Player {i + 1}";
    }
}
