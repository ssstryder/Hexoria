using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Online;
using Hexoria.Online.Phones;
using Hexoria.Data;
using Hexoria.Presentation.Audio;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Match;
using Hexoria.UI.Menu;
using Hexoria.UI.Online;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Match
{
    /// <summary>
    /// Connects the match interface to the session. It decides which part is on show and who may see it; the parts build
    /// themselves. It never changes the match except by submitting commands.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MatchHud : MonoBehaviour
    {
        private const string InMatchClass = "hud--match";
        private const string NarrowClass = "hud--narrow", TableClass = "hud--table";
        private const float NarrowWidth = 1780f; // in interface units, below which a trade with full-size cards has no room
        private const string LeaveKey = "leave", ReconnectKey = "reconnect";
        private const long ClockMilliseconds = 200;
        private const int ClockWarning = 10; // seconds

        private int _lastSecond = int.MaxValue - 1;

        private const int LogLines = 6;

        [SerializeField] private BoardSession board;
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private PlacementController placement;
        [SerializeField] private PieceView pieces;
        [SerializeField] private BoardCamera rig;
        [SerializeField] private OnlineSession online;
        [SerializeField] private PhoneTable phones;
        [SerializeField] private SoundPlayer sounds;
        [SerializeField, Min(0.5f)] private float messageSeconds = 3.5f;

        private readonly List<string> _log = new List<string>();
        private VisualElement _hud, _mapPanel, _matchSide, _promptRow, _menuColumn, _tableJoin;
        private Label _prompt, _dice, _logText;
        private Button _start, _leave, _actFor;
        private SetupPanel _setup;
        private ScoreBoard _scores;
        private ActionBar _bar;
        private DialogHost _dialog;
        private CardStage _stage;
        private MatchDialogs _dialogs;
        private MatchText _text;
        private IVisualElementScheduledItem _messageEnd, _clock;
        private bool _showsMessage;
        private int _shownOffer = -1;

        public SeatGuard Seats { get; } = new SeatGuard();

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _hud = root.Q("hud");
            _mapPanel = root.Q("map-panel");
            _matchSide = root.Q("match-side");
            _promptRow = root.Q("prompt-row");
            _menuColumn = root.Q("menu-column");
            _prompt = root.Q<Label>("prompt");
            _dice = root.Q<Label>("dice-result");
            _logText = root.Q<Label>("match-log");
            _prompt.enableRichText = _logText.enableRichText = false; // both show names that players typed
            _tableJoin = root.Q("table-join");
            _actFor = root.Q<Button>("act-for-missing");
            _actFor.enableRichText = false;
            _start = root.Q<Button>("start-match");
            _leave = root.Q<Button>("leave-match");
            _text = new MatchText(board.Catalog);
            _setup = new SetupPanel(root, pieces.Theme);
            _scores = new ScoreBoard(root.Q("scores"), pieces.Theme);
            _bar = new ActionBar(root, board.Catalog, pieces.Theme, placement, OpenTrade, () => Submit(new RollDice(session.State.CurrentPlayer)),
                () => Submit(new BuyCard(session.State.CurrentPlayer)), () => OpenTrade(), () => Submit(new EndTurn(session.State.CurrentPlayer)), OpenCard);
            _stage = new CardStage(root.Q("card-stage"));
            _dialog = new DialogHost(root.Q("dialog-layer"));
            _dialog.Clearing += _bar.Hand.Release;
            _dialogs = new MatchDialogs(board.Catalog, pieces.Theme, _bar.Hand, Submit, CloseDialog);

            foreach (VisualElement part in new[] { _hud, _mapPanel, _matchSide, _promptRow, _menuColumn })
                part.RegisterCallback<GeometryChangedEvent>(OnLayoutChanged);
            _start.clicked += StartMatch;
            _actFor.clicked += phones.ActForMissing;
            _leave.clicked += OpenLeave;
            _dialog.Changed += OnDialogChanged;
            board.BoardChanged += OnBoardChanged;
            session.Refused += OnRefused;
            online.Changed += Refresh;
            online.PresenceChanged += ShowPresence;
            _clock = _hud.schedule.Execute(ShowPresence).Every(ClockMilliseconds);
            presenter.Restarted += OnRestarted;
            presenter.Presented += OnPresented;
            presenter.BusyChanged += Refresh;
            placement.ToolChanged += RefreshBar;
            placement.VictimNeeded += OpenVictim;
            if (board.Board != null) OnBoardChanged();
            OnRestarted();
        }

        private void OnDisable()
        {
            foreach (VisualElement part in new[] { _hud, _mapPanel, _matchSide, _promptRow, _menuColumn })
                part.UnregisterCallback<GeometryChangedEvent>(OnLayoutChanged);
            _start.clicked -= StartMatch;
            _actFor.clicked -= phones.ActForMissing;
            _leave.clicked -= OpenLeave;
            _dialog.Changed -= OnDialogChanged;
            board.BoardChanged -= OnBoardChanged;
            session.Refused -= OnRefused;
            online.Changed -= Refresh;
            online.PresenceChanged -= ShowPresence;
            _clock.Pause();
            presenter.Restarted -= OnRestarted;
            presenter.Presented -= OnPresented;
            presenter.BusyChanged -= Refresh;
            placement.ToolChanged -= RefreshBar;
            placement.VictimNeeded -= OpenVictim;
            placement.Locked = false; // the dialog goes away with the interface
        }

        /// <summary>Tells the camera which part of the screen the panels leave free, at any window shape.</summary>
        private void OnLayoutChanged(GeometryChangedEvent _)
        {
            Rect screen = _hud.worldBound;
            if (!(screen.width > 1f) || !(screen.height > 1f)) return; // not laid out yet
            _hud.EnableInClassList(NarrowClass, screen.width < NarrowWidth);
            if (_hud.ClassListContains(MenuHud.MainClass))
            {
                float left = _menuColumn.worldBound.width > 1f ? _menuColumn.worldBound.xMax : screen.xMin;
                rig.OpenArea = Rect.MinMaxRect((left - screen.xMin) / screen.width, 0f, 1f, 1f);
                return;
            }
            VisualElement side = session.IsRunning ? _matchSide : _mapPanel;
            float right = side.worldBound.width > 1f ? side.worldBound.xMin : screen.xMax;
            float bottom = session.IsRunning && _promptRow.worldBound.height > 1f ? _promptRow.worldBound.yMin : screen.yMax;
            rig.OpenArea = Rect.MinMaxRect(0f, 1f - (bottom - screen.yMin) / screen.height, (right - screen.xMin) / screen.width, 1f);
        }

        private void ShowRoll(string sum)
        {
            _dice.text = sum;
            _dice.style.display = sum.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void OnBoardChanged() => _setup.SetPlayers(board.Preset.PlayerCount);
        private void Submit(MatchCommand command) => session.Submit(command);

        private void StartMatch()
        {
            Seats.HidesHands = _setup.HideHands;
            session.Begin(_setup.Names());
        }

        private void OnRestarted()
        {
            _log.Clear();
            _logText.text = "";
            ShowRoll("");
            _stage.Hide();
            _dialog.Close();
            _showsMessage = false;
            Seats.LocalSeat = session.LocalSeat;
            Seats.Update(null);
            _hud.EnableInClassList(InMatchClass, session.IsRunning);
            _hud.EnableInClassList(TableClass, phones.IsPlaying);
            _tableJoin.Clear();
            if (phones.IsPlaying)
            {
                _tableJoin.Add(PhonePanel.Code(phones.Address, "table-code"));
                _tableJoin.Add(Ui.Text(phones.IsTest ? "Test table" : "Lost your seat? Scan this.", "table-hint"));
            }
            rig.Recenter();
            if (session.IsRunning)
            {
                _scores.Build(session.State);
                _bar.ShowCosts(session.State.Rules);
            }
            Refresh();
        }

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            if (!session.IsRunning) return;
            foreach (MatchEvent e in events)
            {
                if (e is DiceRolled roll) ShowRoll(roll.Sum.ToString());
                if (e is TurnStarted) ShowRoll("");
                if (e is TradeCompleted deal) _scores.Announce(deal.From, deal.With);
                if (e is TitleChanged title && title.Player >= 0) _scores.Announce(title.Player);
                ShowCard(e);
                string line = _text.Line(e, session.State, session.LocalSeat);
                if (line != null) _log.Add(line);
            }
            _log.AddRange(_text.Gains(events, session.State));
            if (_log.Count > LogLines) _log.RemoveRange(0, _log.Count - LogLines);
            _logText.text = string.Join("\n", _log);

            _showsMessage = false;
            // What the player was composing may no longer be possible. Leaving always is.
            if (!_dialog.Forced && _dialog.Key != LeaveKey) _dialog.Close();
            Refresh();
        }

        /// <summary>A played card is shown to the whole table, a bought one only to its owner.</summary>
        private void ShowCard(MatchEvent e)
        {
            if (e is CardPlayed played)
                _stage.Show(board.Catalog.MatchRules.Cards[played.Card], $"{session.State.Players[played.Player].Name} plays", SeatGuard.Nobody);
            else if (e is CardBought bought && bought.Card != MatchView.UnknownCard && bought.Player == Seats.Viewer)
                _stage.Show(board.Catalog.MatchRules.Cards[bought.Card], "You bought", bought.Player);
        }

        private void Refresh()
        {
            if (!session.IsRunning) return;
            MatchState s = session.State;
            if (!presenter.Busy)
            {
                Seats.Update(s);
                if (_stage.SecretOf != SeatGuard.Nobody && _stage.SecretOf != Seats.Viewer) _stage.Hide();
                ShowForcedDialog(s);
            }
            if (!_showsMessage) ShowPrompt(presenter.Rolling ? $"{s.Players[s.CurrentPlayer].Name} rolls the dice"
                : presenter.Busy ? "The island takes shape"
                : session.IsOnline ? _text.PromptFor(s, session.LocalSeat) : phones.IsPlaying ? _text.PromptForTable(s) : _text.Prompt(s), false);
            // The rules already know the result while the dice are in the air, so nothing that would give it away may update.
            if (!presenter.Busy) _scores.Refresh(s, Seats.Viewer, session.IsOnline || phones.IsPlaying);
            ShowPresence();
            RefreshBar();
        }

        /// <summary>Who is missing, and how long the match still waits for each player.</summary>
        private void ShowPresence()
        {
            ShowPhones();
            if (!session.IsRunning || !session.IsOnline || presenter.Busy) return;
            bool[] connected = online.Presence.Connected;
            bool over = session.State.Phase == MatchPhase.Finished;
            for (int i = 0; i < session.State.Players.Count && i < connected.Length; i++)
            {
                float? left = over ? null : online.Remaining(i);
                string time = left.HasValue ? $"{Mathf.CeilToInt(left.Value)} s" : "";
                string text = connected[i] ? time : time.Length > 0 ? "Disconnected  ·  " + time : "Disconnected";
                _scores.ShowPresence(i, text, connected[i]);
                if (i == session.LocalSeat) HearTheClock(left);
            }
        }

        /// <summary>Whose phone is away, and a way to go on without it.</summary>
        private void ShowPhones()
        {
            int missing = phones.Missing();
            _actFor.style.display = missing >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (missing >= 0) _actFor.text = $"Go on without {session.State.Players[missing].Name}";
            if (!phones.IsPlaying) return;
            for (int i = 0; i < session.State.Players.Count; i++) _scores.ShowPresence(i, phones.IsAway(i) ? "Phone away" : "", false);
        }

        /// <summary>The last seconds of this player's own time tick, once each.</summary>
        private void HearTheClock(float? left)
        {
            int second = left.HasValue ? Mathf.CeilToInt(left.Value) : int.MaxValue;
            // An update from the host may put the clock back by a moment. That second was heard already.
            if (second == _lastSecond || second == _lastSecond + 1) return;
            _lastSecond = second;
            if (second > 0 && second <= ClockWarning) sounds.Play(SoundId.Clock);
        }

        private void RefreshBar()
        {
            if (!session.IsRunning) return;
            if (presenter.Busy) _bar.Lock();
            else _bar.Refresh(session.State, Seats.Viewer, Seats.WaitingFor, _dialog.IsOpen);
        }

        /// <summary>Opens the dialog the match is waiting for, if any, and closes one that is no longer needed.</summary>
        private void ShowForcedDialog(MatchState s)
        {
            if (_dialog.Key == LeaveKey) return; // closing it comes back here
            if (session.IsOnline && online.Status == OnlineStatus.Reconnecting)
            {
                _dialog.Open(ReconnectKey, true, true, p => _dialogs.Reconnecting(p, online.Leave));
                return;
            }
            if (s.Phase == MatchPhase.Finished) OpenVictory(s);
            else if (phones.IsPlaying)
            {
                if (_dialog.Forced) _dialog.Close(); // the questions are on the phones
            }
            else if (session.IsOnline) ShowOwnDialog(s, session.LocalSeat);
            else ShowSharedDialog(s, s.SeatToAct);
        }

        /// <summary>Online, several players may have something to answer at once and each sees only their own question.</summary>
        private void ShowOwnDialog(MatchState s, int seat)
        {
            TradeOffer asked = s.Phase == MatchPhase.Main ? s.OfferFor(seat) : null;
            // A later offer must not take the place of the one the player is reading or answering.
            foreach (TradeOffer offer in s.Offers)
                if (asked != null && offer.Id == _shownOffer && offer.Waiting.Contains(seat)) asked = offer;
            TradeOffer own = null;
            foreach (TradeOffer offer in s.Offers) if (offer.From == seat) own = offer;
            if (s.Phase == MatchPhase.Discard && s.WaitsFor(seat))
                _dialog.Open("discard:" + seat, true, false, p => _dialogs.Discard(p, s, seat));
            else if (asked != null)
            {
                if (_dialog.Key != CounterKey(s, asked, seat)) OpenOffer(s, seat, asked);
            }
            else if (own != null)
                _dialog.Open($"waiting:{own.Id}:{s.Version}", true, false, p => _dialogs.Waiting(p, s, seat, own));
            else if (_dialog.Forced) _dialog.Close();
        }

        private void ShowSharedDialog(MatchState s, int seat)
        {
            if (Seats.WaitingFor != SeatGuard.Nobody)
                _dialog.Open($"hand-over:{Seats.WaitingFor}:{s.Version}", true, true, p => _dialogs.HandOver(p, s, Seats.WaitingFor, ConfirmSeat));
            else if (s.Phase == MatchPhase.Discard)
                _dialog.Open("discard:" + seat, true, false, p => _dialogs.Discard(p, s, seat));
            else if (s.Phase == MatchPhase.Main && s.Offers.Count > 0)
            {
                if (_dialog.Key != CounterKey(s, s.Offers[0], seat)) OpenOffer(s, seat, s.Offers[0]);
            }
            else if (_dialog.Forced) _dialog.Close();
        }

        private void OpenVictory(MatchState s)
        {
            if (!session.IsOnline)
            {
                _dialog.Open("victory", true, true, p => _dialogs.Victory(p, s, "", Ui.Button("leave-finished", "Back to the map", session.Leave, true)));
                return;
            }
            bool owner = online.IsOwner;
            _dialog.Open("victory", true, true, p =>
            {
                Button leave = Ui.Button("leave-finished", "Leave the room", online.Leave);
                if (owner) _dialogs.Victory(p, s, "", leave, Ui.Button("return-to-room", "Back to the room", online.ReturnToRoom, true));
                else _dialogs.Victory(p, s, "Stay here to play again when the host returns to the room.", leave);
            });
        }

        private void ConfirmSeat()
        {
            Seats.Confirm();
            Refresh();
        }

        /// <summary>The hand is part of the key: when it changes, what the dialog allows may change too.</summary>
        private static string OfferKey(MatchState s, TradeOffer offer, int seat) =>
            $"offer:{offer.Id}:{seat}:" + string.Join(",", Enumerable.Range(0, s.Rules.Resources.Count).Select(r => s.Players[seat].Hand[r]));

        private static string CounterKey(MatchState s, TradeOffer offer, int seat) => "counter-" + OfferKey(s, offer, seat);

        private void OpenOffer(MatchState s, int seat, TradeOffer offer)
        {
            _shownOffer = offer.Id;
            _dialog.Open(OfferKey(s, offer, seat), true, false, p => _dialogs.Offer(p, s, seat, offer, () =>
                _dialog.Open(CounterKey(s, offer, seat), true, false, q =>
                    new TradeDialog(q, s, board.Catalog, pieces.Theme, _bar.Hand, seat, offer, Submit, () => OpenOffer(s, seat, offer)))));
        }

        /// <param name="startWith">Resource of the card that was pressed in the hand, if any.</param>
        private void OpenTrade(int startWith = -1)
        {
            MatchState s = session.State;
            _dialog.Open("trade", false, false, p => new TradeDialog(p, s, board.Catalog, pieces.Theme, _bar.Hand, s.CurrentPlayer, null,
                Submit, CloseDialog, startWith));
        }

        private void OpenCard(int card) =>
            _dialog.Open("card:" + card, false, false, p => _dialogs.Card(p, session.State, session.State.CurrentPlayer, card));

        private void OpenVictim(HexCoord hex, IReadOnlyList<int> victims)
        {
            MatchState s = session.State;
            _dialog.Open($"victim:{hex}", false, false, p =>
                _dialogs.Victim(p, s, victims, victim => Submit(new MoveRaider(s.CurrentPlayer, hex, victim))));
        }

        /// <summary>Always possible, even over a dialog the match is waiting for. Closing this one brings the other back.</summary>
        internal void OpenLeave() => _dialog.Open(LeaveKey, false, true, p =>
        {
            if (session.State.Phase == MatchPhase.Finished) _dialogs.Leave(p, "The match is over.", session.IsOnline ? online.Leave : session.Leave);
            else if (!session.IsOnline) _dialogs.Leave(p, "It ends for everyone and cannot be continued.", session.Leave);
            else if (online.IsHost) _dialogs.Leave(p, online.KeepsSeats
                ? "The room closes for everyone. You can resume this match later from the Online panel."
                : "The room closes and the match ends for everyone.", online.Leave);
            else _dialogs.Leave(p, "The others play on and your seat only does what it must." + (online.KeepsSeats ? " You can return while the match lasts." : " You cannot come back."), online.Leave);
        });

        /// <summary>Puts away a dialog that the player opened. False when there is none.</summary>
        internal bool CloseOwnDialog()
        {
            if (!_dialog.IsOpen || _dialog.Forced) return false;
            CloseDialog();
            return true;
        }

        private void CloseDialog()
        {
            _dialog.Close();
            Refresh();
        }

        private void OnDialogChanged()
        {
            placement.Locked = _dialog.IsOpen;
            RefreshBar();
        }

        private void OnRefused(Refusal refusal)
        {
            if (phones.IsPlaying) return; // the phone that asked shows the answer
            _showsMessage = true;
            ShowPrompt(MatchText.Refused(refusal), true);
            _messageEnd?.Pause();
            _messageEnd = _prompt.schedule.Execute(() =>
            {
                _showsMessage = false;
                Refresh();
            }).StartingIn((long)(messageSeconds * 1000f));
        }

        private void ShowPrompt(string text, bool warning)
        {
            _prompt.text = text;
            _prompt.EnableInClassList("prompt--warning", warning);
        }
    }
}
