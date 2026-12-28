using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Data;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>Everything the table may know about each player. Compact enough for six.</summary>
    internal sealed class ScoreBoard
    {
        private sealed class Row
        {
            public VisualElement Root;
            public Label Name, Points, Resources, Cards, Road, Watch, Presence;
            public VisualElement Track;
        }

        private const long NewsMilliseconds = 350;
        private static readonly Color CrestShade = new Color(0.078f, 0.122f, 0.157f), StepAhead = new Color(0.96f, 0.925f, 0.85f, 0.13f);

        private readonly VisualElement _root;
        private readonly MatchTheme _theme;
        private readonly List<Row> _rows = new List<Row>();

        public ScoreBoard(VisualElement root, MatchTheme theme)
        {
            _root = root;
            _theme = theme;
        }

        public void Build(MatchState s)
        {
            _root.Clear();
            _rows.Clear();
            foreach (PlayerState p in s.Players)
            {
                var row = new Row { Root = Ui.Box("score"), Name = Ui.Text(p.Name, "score-name"), Points = Ui.Text("", "score-points") };
                row.Root.name = "score-" + p.Index;
                MatchTheme.TeamColor team = _theme.Teams[p.Index];
                VisualElement crest = Ui.Picture(team.Picture, "score-crest");
                crest.style.backgroundColor = Color.Lerp(team.Color, CrestShade, 0.62f); // the roof has the pure colour, so it stands out
                crest.style.borderLeftColor = team.Color;
                row.Root.Add(crest);
                VisualElement main = Ui.Box("score-main"), held = Ui.Box("score-held"), titles = Ui.Box("score-titles");
                main.Add(row.Name);
                held.Add(CardFace.Back(_theme, false, "score-card"));
                held.Add(row.Resources = Ui.Text("", "score-count"));
                held.Add(CardFace.Back(_theme, true, "score-card"));
                held.Add(row.Cards = Ui.Text("", "score-count"));
                main.Add(held);
                titles.Add(row.Road = Ui.Text("", "score-title"));
                titles.Add(row.Watch = Ui.Text("", "score-title"));
                main.Add(titles);
                main.Add(row.Presence = Ui.Text("", "score-presence"));
                row.Presence.name = "presence-" + p.Index;
                row.Presence.style.display = DisplayStyle.None;
                row.Root.Add(main);
                row.Root.Add(row.Points);
                // One step for every point of the way to victory
                row.Track = Ui.Box("score-track");
                for (int i = 0; i < s.Rules.VictoryTarget; i++) row.Track.Add(Ui.Box("score-step"));
                row.Root.Add(row.Track);
                _root.Add(row.Root);
                _rows.Add(row);
            }
            Refresh(s, SeatGuard.Nobody);
        }

        /// <param name="everyAwaited">Mark everyone the match waits for. On a shared screen only one of them can act at a time.</param>
        public void Refresh(MatchState s, int viewer, bool everyAwaited = false)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                PlayerState p = s.Players[i];
                Row row = _rows[i];
                // A player sees the secret points in their own total. At the end everyone does.
                bool full = i == viewer || s.Phase == MatchPhase.Finished;
                int points = full ? s.TotalPoints(i) : s.PublicPoints(i);
                row.Points.text = points.ToString();
                for (int step = 0; step < row.Track.childCount; step++)
                    row.Track[step].style.backgroundColor = step < points ? _theme.Teams[i].Color : StepAhead;
                row.Resources.text = p.Hand.Total.ToString();
                row.Resources.EnableInClassList("score-count--risk", p.Hand.Total > s.Rules.HandLimit); // a 7 would take half
                row.Cards.text = p.Cards.Count.ToString();
                ShowTitle(row.Road, s.LongestRoadHolder == i, MatchTitle.LongestRoad, p.LongestRoad);
                ShowTitle(row.Watch, s.WatchHolder == i, MatchTitle.Watch, p.PatrolsPlayed);
                row.Root.EnableInClassList("score--active", s.Phase != MatchPhase.Finished && (everyAwaited ? s.WaitsFor(i) : i == s.SeatToAct));
            }
        }

        /// <summary>Lights up the rows of players something just happened to.</summary>
        public void Announce(params int[] players)
        {
            foreach (int player in players)
            {
                VisualElement row = _rows[player].Root;
                row.AddToClassList("score--news");
                row.schedule.Execute(() => row.RemoveFromClassList("score--news")).StartingIn(NewsMilliseconds);
            }
        }

        /// <summary>A note about the connection or the clock of a player. Empty hides it.</summary>
        public void ShowPresence(int player, string text, bool clock)
        {
            Label label = _rows[player].Presence;
            label.text = text;
            label.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            label.EnableInClassList("score-presence--clock", clock);
        }

        private static void ShowTitle(Label label, bool holds, MatchTitle title, int size)
        {
            label.text = holds ? $"{MatchText.Title(title)} {size}" : "";
            label.style.display = holds ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
