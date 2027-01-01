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

        private readonly List<MatchEvent> _log = new List<MatchEvent>();
        private VisualElement _hud, _mapPanel, _matchSide, _promptRow, _menuColumn, _tableJoin;
        private Label _prompt, _dice, _logText;
        private Button _start, _leave, _actFor;
        private SetupPanel _setup;
        private OnlineHud _modes;
        private VisualElement _menuLayer;
        private float _thinking;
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
            _modes = GetComponent<OnlineHud>();
            _menuLayer = root.Q("menu-layer");
            _setup = new SetupPanel(root, pieces.Theme, count =>
            {
                if (board.Preset.PlayerCount != count) board.Load(board.FindPreset(count), (uint)board.Board.Seed);
            });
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
            Lang.Changed += Translate;
            board.BoardChanged += OnBoardChanged;
            session.Refused += OnRefused;
            phones.Changed += RefreshClaims;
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
            Lang.Changed -= Translate;
            board.BoardChanged -= OnBoardChanged;
            session.Refused -= OnRefused;
            phones.Changed -= RefreshClaims;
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
            if (_modes.Solo) session.BeginSolo(_setup.Names(true), _setup.Difficulty);
            else session.Begin(_setup.Names());
        }

        private void Update()
        {
            if (!session.IsSolo || session.State.Phase == MatchPhase.Finished || presenter.Busy ||
                session.Held || _menuLayer.style.display.value != DisplayStyle.None || _dialog.Key == LeaveKey ||
                session.State.SeatToAct == session.LocalSeat || session.State.OfferFor(session.LocalSeat) != null)
            {
                _thinking = 0;
                return;
            }
            _thinking += Time.unscaledDeltaTime;
            bool reply = session.State.Phase == MatchPhase.Discard || session.State.Offers.Count > 0;
            if (!presenter.Instant && _thinking < (reply ? 0.18f : 0.55f)) return;
            _thinking = 0;
            session.StepComputer();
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
            ShowTableCode();
            rig.Recenter();
            if (session.IsRunning)
            {
                _scores.Build(session.State);
                _bar.ShowCosts(session.State.Rules);
            }
            Refresh();
        }

        private void RefreshClaims()
        {
            if (phones.IsPlaying && _tableJoin != null) ShowTableCode();
        }

        private void ShowTableCode()
        {
            _tableJoin.Clear();
            if (phones.IsPlaying)
            {
                int seat = phones.PendingSeat;
                if (seat >= 0)
                {
                    string code = phones.Comparison(seat);
                    var name = Ui.Text(phones.NameOf(seat) + " · " + code, "table-hint");
                    name.enableRichText = false;
                    _tableJoin.Add(name);
                    _tableJoin.Add(Ui.Text(Lang.T("Check the code on their phone.", "Confirma o código no telemóvel."), "table-hint"));
                    _tableJoin.Add(Ui.Button("approve-phone", Lang.T("Allow access", "Dar acesso"), () => phones.Decide(seat, code, true), true));
                    _tableJoin.Add(Ui.Button("deny-phone", Lang.T("Decline", "Recusar"), () => phones.Decide(seat, code, false)));
                }
                else
                {
                    _tableJoin.Add(PhonePanel.Code(phones.Address, "table-code"));
                    _tableJoin.Add(Ui.Text(phones.Resumed ? Lang.T("Scan and use your previous name.", "Lê o código e usa o mesmo nome.") :
                        phones.IsTest ? Lang.T("Test table", "Mesa de teste") : Lang.T("Lost your seat? Scan this.", "Para voltar, lê este código."), "table-hint"));
                }
                if (phones.Recovered) _tableJoin.Add(Ui.Text(Lang.T("Restored from backup.", "Cópia de segurança reposta."), "table-hint"));
                Label warning = Ui.Text(Lang.T("Autosave failed", "Falha ao guardar a partida"), "table-hint", "note--warning");
                warning.name = "save-warning";
                _tableJoin.Add(warning);
                warning.style.display = phones.SaveFailed ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void Translate()
        {
            _setup.Translate();
            _bar.Translate();
            _bar.Hand.Translate();
            if (!session.IsRunning) return;
            _stage.Hide();
            ShowTableCode();
            ShowLog();
            _showsMessage = false;
            _dialog.Close();
            Refresh(); // required dialogs reopen in the chosen language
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
                if (!(e is ResourcesProduced) && _text.Line(e, session.State, session.LocalSeat) != null) _log.Add(e);
            }
            _log.AddRange(MatchText.Gains(events));
            if (_log.Count > LogLines) _log.RemoveRange(0, _log.Count - LogLines);
            ShowLog();

            _showsMessage = false;
            // What the player was composing may no longer be possible. Leaving always is.
            if (!_dialog.Forced && _dialog.Key != LeaveKey) _dialog.Close();
            Refresh();
        }

        // Keep only events from the current session, so switching language also updates the history.
        private void ShowLog() => _logText.text = string.Join("\n", _log.Select(e => _text.Line(e, session.State, session.LocalSeat)));

        /// <summary>A played card is shown to the whole table, a bought one only to its owner.</summary>
        private void ShowCard(MatchEvent e)
        {
            if (e is CardPlayed played)
                _stage.Show(board.Catalog.MatchRules.Cards[played.Card], session.State.Players[played.Player].Name + Lang.T(" plays", " joga"), SeatGuard.Nobody);
            else if (e is CardBought bought && bought.Card != MatchView.UnknownCard && bought.Player == Seats.Viewer)
                _stage.Show(board.Catalog.MatchRules.Cards[bought.Card], Lang.T("You bought", "Compraste"), bought.Player);
        }

        private void Refresh()
        {
            BrowserBridge.Playing(session.IsRunning && session.State.Phase != MatchPhase.Finished);
            if (!session.IsRunning) return;
            MatchState s = session.State;
            if (!presenter.Busy)
            {
                Seats.Update(s);
                if (_stage.SecretOf != SeatGuard.Nobody && _stage.SecretOf != Seats.Viewer) _stage.Hide();
                ShowForcedDialog(s);
            }
            if (!_showsMessage) ShowPrompt(presenter.Rolling ? s.Players[s.CurrentPlayer].Name + Lang.T(" rolls the dice", " lança os dados")
                : presenter.Busy ? Lang.T("The island takes shape", "A ilha ganha forma")
                : !session.IsForEveryone ? _text.PromptFor(s, session.LocalSeat) : phones.IsPlaying ? _text.PromptForTable(s) : _text.Prompt(s), false);
            // The rules already know the result while the dice are in the air, so nothing that would give it away may update.
            if (!presenter.Busy) _scores.Refresh(s, Seats.Viewer, !session.IsForEveryone || phones.IsPlaying);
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
                string text = connected[i] ? time : time.Length > 0 ? Lang.T("Disconnected  ·  ", "Sem ligação  ·  ") + time : Lang.T("Disconnected", "Sem ligação");
                _scores.ShowPresence(i, text, connected[i]);
                if (i == session.LocalSeat) HearTheClock(left);
            }
        }

        /// <summary>Whose phone is away, and a way to go on without it.</summary>
        private void ShowPhones()
        {
            int missing = phones.Missing();
            _actFor.style.display = missing >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (missing >= 0) _actFor.text = (Lang.Pt ? $"Continuar sem {session.State.Players[missing].Name}" : $"Go on without {session.State.Players[missing].Name}");
            if (!phones.IsPlaying) return;
            _tableJoin.Q<Label>("save-warning").style.display = phones.SaveFailed ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < session.State.Players.Count; i++) _scores.ShowPresence(i, phones.IsAway(i) ? Lang.T("Phone away", "Sem ligação") : "", false);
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
            if (session.IsOnline && online.Transferring)
            {
                _dialog.Open("transfer", true, true, p => p.Add(Ui.Text(
                    online.Saving ? Lang.T("Closing the saved match…", "A fechar a partida guardada…") :
                    Lang.T("Saving the match for the next host…", "A guardar a partida para o novo anfitrião…"), "title")));
                return;
            }
            if (_dialog.Key == "transfer" && online.Message.Length > 0)
            {
                _dialog.Open(LeaveKey, false, true, p => _dialogs.Leave(p, Lang.T(
                    "Could not save the match for the next host. Leave again to retry.",
                    "Não foi possível guardar a partida para o novo anfitrião. Escolhe sair para tentar novamente."), online.Leave));
                return;
            }
            if (_dialog.Key == LeaveKey) return; // closing it comes back here
            if (session.IsOnline && online.Status == OnlineStatus.Reconnecting)
            {
                _dialog.Open(ReconnectKey, true, true, p => _dialogs.Reconnecting(p, online));
                return;
            }
            if (s.Phase == MatchPhase.Finished) OpenVictory(s);
            else if (phones.IsPlaying)
            {
                if (_dialog.Forced) _dialog.Close(); // the questions are on the phones
            }
            else if (!session.IsForEveryone) ShowOwnDialog(s, session.LocalSeat);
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
                _dialog.Open("victory", true, true, p => _dialogs.Victory(p, s, "",
                    Ui.Button("leave-finished", Lang.T("Back to the map", "Voltar ao mapa"), session.Leave, true)));
                return;
            }
            bool owner = online.IsOwner;
            _dialog.Open("victory", true, true, p =>
            {
                Button leave = Ui.Button("leave-finished", Lang.T("Leave the room", "Sair da sala"), online.Leave);
                if (owner) _dialogs.Victory(p, s, "", leave, Ui.Button("return-to-room", Lang.T("Back to the room", "Voltar à sala"), online.ReturnToRoom, true));
                else _dialogs.Victory(p, s, Lang.T("Stay here to play again when the host returns to the room.",
                    "Fica aqui para voltares a jogar quando o anfitrião regressar à sala."), leave);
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
            if (session.State.Phase == MatchPhase.Finished)
                _dialogs.Leave(p, Lang.T("The match is over.", "A partida terminou."), session.IsOnline ? online.Leave : session.Leave);
            else if (phones.IsPlaying) _dialogs.Leave(p, phones.SaveFailed
                ? Lang.T("Autosave failed. Recent progress may be lost.", "Não foi possível guardar a partida. Podes perder as jogadas mais recentes.")
                : Lang.T("Everyone will leave. Resume later from Local, with phones.",
                    "Todos vão sair. Podes retomar a partida mais tarde em «Local, com telemóveis»."), session.Leave);
            else if (!session.IsOnline)
                _dialogs.Leave(p, Lang.T("It ends for everyone and cannot be continued.", "A partida termina para todos e não pode ser retomada."), session.Leave);
            else if (online.CanTransfer) _dialogs.Leave(p, Lang.T(
                "Another player will host the match. The game will take your required actions. You cannot rejoin.",
                "Outro jogador passará a anfitrião. O jogo fará as tuas jogadas obrigatórias. Não poderás regressar."), online.Leave);
            else if (online.IsHost) _dialogs.Leave(p, online.KeepsSeats
                ? Lang.T("The room closes for everyone. You can resume this match later from the Online panel.",
                    "A sala fecha para todos. Podes retomar a partida mais tarde no painel online.")
                : Lang.T("The room closes and the match ends for everyone.", "A sala fecha e a partida termina para todos."), online.Leave);
            else
            {
                string message = Lang.T("The others play on and your seat only does what it must.",
                    "Os outros continuam a jogar. O jogo só fará as jogadas obrigatórias por ti.");
                string returnHint = online.MayComeBack
                    ? Lang.T(" You can return while the match lasts.", " Podes voltar enquanto a partida durar.")
                    : Lang.T(" You cannot come back.", " Não poderás regressar.");
                _dialogs.Leave(p, message + returnHint, online.Leave);
            }
            if (session.IsOnline && online.IsHost && session.State.Phase != MatchPhase.Finished)
            {
                var note = Ui.Text(online.CanResumeSaved
                    ? Lang.T("Saving replaces the previous online save on this PC and closes the room for everyone.",
                        "Guardar substitui a gravação online anterior neste PC e fecha a sala para todos.")
                    : Lang.T("Save on this PC and close the room for everyone. Resume later from Multiplayer.",
                        "Guarda neste PC e fecha a sala para todos. Retoma mais tarde em Multijogador."), "body");
                p.Add(note);
                p.Add(Ui.Row(Ui.Button("save-online", Lang.T("Save and close for everyone", "Guardar e fechar para todos"), () =>
                {
                    online.SaveAndClose();
                    if (!online.Saving) note.text = Lang.T("Could not save. The match is still running.",
                        "Não foi possível guardar. A partida continua em curso.");
                })));
            }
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
