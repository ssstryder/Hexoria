#if HEXORIA_PROBE
using System;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Online;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Hexoria.UI.Menu;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UIElements;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Hexoria.DevTools
{
    /// <summary>
    /// Lets a browser test see what is on the canvas: where every button is, what the match state is and where pieces may go.
    /// The test then uses a real mouse and keyboard. Only test builds contain this (HexoriaBuild.WebTest). The page asks with
    /// SendMessage("HexoriaProbe", "Look") and finds the answer in window.hexoriaProbe.
    /// </summary>
    public sealed class WebProbe : MonoBehaviour
    {
        [Serializable]
        private sealed class Control
        {
            public string name, type, text, value;
            public float x, y, w, h; // shares of the canvas, from the top left
            public bool enabled, reachable, focused;
        }

        [Serializable]
        private sealed class Spot
        {
            public string kind;
            public float x, y;
        }

        [Serializable]
        private sealed class Seat
        {
            public string name;
            public int cards, points, roads, settlements, cities, secrets;
            public int[] hand;
            public bool connected;
        }

        [Serializable]
        private sealed class Report
        {
            public int frame, frames;
            public float time, longestFrame;
            public string page, status, message, code, room, phase, tool, language;
            public bool host, owner, running, busy, awaits, auto, transferring, canResumeSaved, restoring;
            public int member, version, turn, seat, seatToAct, current, winner, boardSeed, roads, buildings, bank, deck, refusals;
            public long memory;
            public List<Control> controls = new List<Control>();
            public List<string> labels = new List<string>();
            public List<Spot> spots = new List<Spot>();
            public List<Seat> seats = new List<Seat>();
            public List<string> members = new List<string>();
        }

        private OnlineSession _online;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private PlacementController _placement;
        private BoardView _view;
        private BoardSession _board;
        private MenuHud _menu;
        private UIDocument _document;
        private ComputerPlayer _bot;
        private float _pace = 0.25f, _next, _longest;
        private int _frames, _refusals;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void HexoriaProbeAnswer(string json);
#else
        private static void HexoriaProbeAnswer(string json) => Debug.Log(json);
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create() => new GameObject("HexoriaProbe").AddComponent<WebProbe>();

        private void Start()
        {
            _online = FindAnyObjectByType<OnlineSession>();
            _match = FindAnyObjectByType<MatchSession>();
            _presenter = FindAnyObjectByType<MatchPresenter>();
            _placement = FindAnyObjectByType<PlacementController>();
            _view = FindAnyObjectByType<BoardView>();
            _board = FindAnyObjectByType<BoardSession>();
            _menu = FindAnyObjectByType<MenuHud>();
            _document = _menu.GetComponent<UIDocument>();
            _match.Refused += _ => _refusals++;
        }

        private void Update()
        {
            _frames++;
            _longest = Mathf.Max(_longest, Time.unscaledDeltaTime);
            if (_bot == null || !_match.IsRunning || _match.AwaitsAnswer || _match.Held || _presenter.Busy) return;
            if (Time.realtimeSinceStartup < _next || _match.State.Phase == MatchPhase.Finished) return;
            if (_match.LocalSeat < 0 || _match.State.SeatToAct != _match.LocalSeat) return;
            _next = Time.realtimeSinceStartup + _pace;
            MatchCommand move = _bot.Next(_match.State);
            if (move != null) _match.Submit(move);
        }

        /// <summary>Plays this seat with the game's own computer player. An empty text stops it, a number sets the pause in seconds.</summary>
        [Preserve] public void Auto(string pace)
        {
            _bot = string.IsNullOrEmpty(pace) ? null : new ComputerPlayer((ulong)UnityEngine.Random.Range(1, int.MaxValue), BotDifficulty.Hard);
            if (_bot != null) _pace = float.Parse(pace, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Without waiting for dice and for the board to be built. Anything but "1" brings the shows back.</summary>
        [Preserve] public void Instant(string on)
        {
            _presenter.Instant = on == "1";
            FindAnyObjectByType<BoardAssembly>().Instant = on == "1";
        }

        [Preserve] public void Look()
        {
            if (!_menu) return; // asked before the first frame. The Web does not stop at a missing object, it reads nonsense
            var report = new Report
            {
                frame = Time.frameCount, frames = _frames, time = Time.realtimeSinceStartup, longestFrame = _longest,
                page = _menu.Page.ToString(), status = _online.Status.ToString(), message = _online.Message, code = _online.Invitation,
                host = _online.IsHost, owner = _online.IsOwner, member = _online.MemberId, running = _match.IsRunning,
                busy = _presenter.Busy, awaits = _match.AwaitsAnswer, auto = _bot != null, transferring = _online.Transferring,
                canResumeSaved = _online.CanResumeSaved, restoring = _online.RestoringSeats, refusals = _refusals,
                tool = _placement.Tool.ToString(), language = Data.Lang.Pt ? "pt" : "en",
                boardSeed = _board.Board != null ? (int)_board.Board.Seed : 0, memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()
            };
            _frames = 0;
            _longest = 0f;
            if (_online.Room != null)
                foreach (var m in _online.Room.Members) report.members.Add($"{m.Id}:{m.Name}:{(m.Ready ? "ready" : "")}");
            ReadPanel(report);
            if (_match.IsRunning) ReadMatch(report);
            HexoriaProbeAnswer(JsonUtility.ToJson(report));
        }

        private void ReadPanel(Report report)
        {
            VisualElement root = _document.rootVisualElement.panel.visualTree;
            Rect all = root.worldBound;
            root.Query().ForEach(e =>
            {
                bool control = e is Button || e is TextField || e is Toggle || e is Slider;
                if (!control && !(e is Label)) return;
                if (!Shown(e)) return;
                Rect r = e.worldBound;
                if (r.width < 1f || r.height < 1f || !r.Overlaps(all)) return;
                if (e is Label label)
                {
                    if (!string.IsNullOrEmpty(label.text)) report.labels.Add(label.text);
                    return;
                }
                VisualElement top = root.panel.Pick(r.center);
                report.controls.Add(new Control
                {
                    name = e.name, type = e.GetType().Name, text = e is TextElement t ? t.text : "", value = e is TextField f ? f.value : "",
                    x = r.center.x / all.width, y = r.center.y / all.height, w = r.width / all.width, h = r.height / all.height,
                    enabled = e.enabledInHierarchy, reachable = top != null && (top == e || e.Contains(top)),
                    focused = root.panel.focusController.focusedElement is VisualElement on && (on == e || e.Contains(on))
                });
            });
        }

        private static bool Shown(VisualElement e)
        {
            if (e.resolvedStyle.visibility != Visibility.Visible) return false;
            for (VisualElement p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.opacity <= 0.01f) return false;
            return true;
        }

        private void ReadMatch(Report report)
        {
            MatchState s = _match.State;
            report.version = s.Version;
            report.turn = s.Turn;
            report.phase = s.Phase.ToString();
            report.seat = _match.LocalSeat;
            report.seatToAct = s.SeatToAct;
            report.current = s.CurrentPlayer;
            report.winner = s.Winner;
            report.roads = s.Roads.Count;
            report.buildings = s.Buildings.Count;
            report.bank = s.Bank.Total;
            report.deck = s.DeckCount;
            bool[] connected = _online.Presence.Connected;
            foreach (PlayerState p in s.Players)
                report.seats.Add(new Seat
                {
                    name = p.Name, cards = p.Hand.Total, points = s.TotalPoints(p.Index), roads = p.RoadsLeft, settlements = p.SettlementsLeft,
                    cities = p.CitiesLeft, hand = Enumerable.Range(0, s.Rules.Resources.Count).Select(r => p.Hand[r]).ToArray(),
                    secrets = p.Cards.Count(c => c != MatchView.UnknownCard), connected = p.Index >= connected.Length || connected[p.Index]
                });
            float height = _view.Theme.TileTop;
            int me = s.CurrentPlayer;
            switch (_placement.Tool)
            {
                case BuildTool.Settlement:
                    foreach (VertexCoord v in Placement.LegalSettlements(s, me)) Add(report, "settlement", _view.WorldPoint(v, height));
                    break;
                case BuildTool.City:
                    foreach (VertexCoord v in Placement.LegalCities(s, me)) Add(report, "city", _view.WorldPoint(v, height));
                    break;
                case BuildTool.Road:
                    foreach (EdgeCoord e in Placement.LegalRoads(s, me)) Add(report, "road", _view.WorldPoint(e, height));
                    break;
                case BuildTool.Raider:
                    foreach (HexCoord h in s.Board.Topology.Hexes)
                        if (h != s.Raider) Add(report, "raider", _view.WorldCenter(h, height));
                    break;
            }
        }

        private static void Add(Report report, string kind, Vector3 world)
        {
            Vector3 p = Camera.main.WorldToScreenPoint(world);
            report.spots.Add(new Spot { kind = kind, x = p.x / Screen.width, y = 1f - p.y / Screen.height });
        }
    }
}
#endif
