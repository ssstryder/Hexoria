using System;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Data;
using Hexoria.Online;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Hexoria.UI.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.UI.Online
{
    /// <summary>Where a match is played.</summary>
    public enum PlayPlace
    {
        /// <summary>All hands on this one screen. No button leads here: only tests and recordings play this way.</summary>
        Practice,

        /// <summary>Local: this screen is the table and everyone plays from their phone.</summary>
        Phones,

        /// <summary>Multiplayer: everyone at their own computer.</summary>
        Online,
        Solo
    }

    /// <summary>
    /// The sides of the map panel: phones around this screen, finding a room online, and the waiting rooms. It shows what the session knows and passes
    /// on what the player asks for.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class OnlineHud : MonoBehaviour
    {
        private const string TabOn = "tab--on";

        [SerializeField] private BoardSession board;
        [SerializeField] private OnlineSession online;
        [SerializeField] private PhoneTable phones;
        [SerializeField] private PieceView pieces;

        private VisualElement _practice, _root;
        private Button _phoneTab, _onlineTab;
        private string _name, _address = "", _code = "";
        private string _publicAddress = "";
        private enum Page { Home, Create, Join, Direct, Lan, Resume }
        private Page _page;
        private bool _invited; // the code came with the link that opened the page
        private PlayPlace _place;
        internal bool Solo => _place == PlayPlace.Solo;

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            _practice = root.Q("practice-setup");
            _root = root.Q("online-setup");
            _phoneTab = root.Q<Button>("tab-phones");
            _onlineTab = root.Q<Button>("tab-online");
            _phoneTab.clicked += OpenPhones;
            _onlineTab.clicked += OpenOnline;
            online.Changed += Refresh;
            phones.Changed += Refresh;
            Lang.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            _phoneTab.clicked -= OpenPhones;
            _onlineTab.clicked -= OpenOnline;
            online.Changed -= Refresh;
            phones.Changed -= Refresh;
            Lang.Changed -= Refresh;
        }

        private void OpenPhones() => Show(PlayPlace.Phones);
        private void OpenOnline() => Show(PlayPlace.Online);

        /// <summary>Opens one side of the panel. Phones can only join while theirs is open.</summary>
        internal void Show(PlayPlace place)
        {
            _place = place;
            _page = Page.Home;
            _invited = false;
            if (place == PlayPlace.Phones) phones.Open();
            else phones.Close();
            Refresh();
            if (place == PlayPlace.Online) _root.Q<Button>("choose-create")?.Focus();
            if (place == PlayPlace.Solo && !FieldsOpenKeyboard) _practice.Q("player-name-0")?.Focus();
        }

        private void Refresh()
        {
            bool busy = online.Status != OnlineStatus.Offline;
            if (busy) _place = PlayPlace.Online;
            _phoneTab.SetEnabled(!busy); // the map belongs to the room while the player is in one
            _phoneTab.EnableInClassList(TabOn, _place == PlayPlace.Phones);
            _onlineTab.EnableInClassList(TabOn, _place == PlayPlace.Online);
            _phoneTab.parent.style.display = Solo || !OnlineSession.NativeNetworkingAvailable ? DisplayStyle.None : DisplayStyle.Flex;
            _practice.EnableInClassList("solo", Solo);
            _practice.style.display = Solo || _place == PlayPlace.Practice ? DisplayStyle.Flex : DisplayStyle.None;
            _root.style.display = Solo || _place == PlayPlace.Practice ? DisplayStyle.None : DisplayStyle.Flex;

            string focused = (_root.panel?.focusController?.focusedElement as VisualElement)?.name;
            _root.Clear();
            if (_place == PlayPlace.Phones) PhonePanel.Build(_root, phones, board, pieces.Theme);
            else if (_place == PlayPlace.Online)
            {
                if (online.Status == OnlineStatus.Offline) BuildEntrance();
                else if (online.Status == OnlineStatus.InRoom) BuildRoom(online.Room);
                else BuildWaiting();
            }
            if (!string.IsNullOrEmpty(focused)) _root.Q(focused)?.Focus(); // rebuilding must not interrupt keyboard players
        }

        // --- finding a room ------------------------------------------------------------------------------------------

        internal void OpenInvite(string code)
        {
            _code = code;
            _invited = true;
            Navigate(Page.Join, "online-name");
        }

        /// <summary>A player who types no name still gets one in their own language.</summary>
        private string PlayerName => string.IsNullOrWhiteSpace(_name) ? Lang.T("Player", "Jogador") : _name;

        /// <summary>On phones and tablets a field covers half of the screen with its keyboard, so only the player opens it.</summary>
        private static bool FieldsOpenKeyboard => Application.isMobilePlatform;

        private void Navigate(Page page, string focus)
        {
            _page = page;
            Refresh();
            VisualElement target = _root.Q(focus);
            if (target is TextField && FieldsOpenKeyboard) target = null;
            (target ?? _root.Q<Button>())?.Focus();
        }

        internal bool Back()
        {
            if (_place != PlayPlace.Online || online.Status != OnlineStatus.Offline || _page == Page.Home) return false;
            if (_page == Page.Direct) Navigate(Page.Create, "direct-host");
            else Navigate(Page.Home, _page == Page.Join ? "choose-join" : _page == Page.Lan ? "choose-lan" :
                _page == Page.Resume ? "resume-saved" : "choose-create");
            return true;
        }

        private void BuildEntrance()
        {
            _name ??= online.Store.PlayerName;
            if (online.Message.Length > 0)
            {
                Label message = Ui.Text(Message(online.Message), "note", "note--warning");
                message.name = "online-message";
                _root.Add(message);
            }
            if (_page == Page.Resume && online.CanResumeSaved)
            {
                Add(Ui.Text(Lang.T("Resume saved match", "Retomar partida guardada"), "online-label"));
                Add(Ui.Text(Lang.T("Choose a connection, then send each player their own invitation.",
                    "Escolhe a ligação e envia a cada jogador o seu convite individual."), "note"));
                if (OnlineSession.InternetAvailable)
                    Add(Action("resume-relay", Lang.T("Private Relay room", "Sala privada via Relay"), () => online.ResumeSaved(true), true));
                if (OnlineSession.NativeNetworkingAvailable)
                {
                    Add(Action("resume-auto", Lang.T("Direct · automatic", "Direta · automática"), () => online.ResumeSaved(false)));
                    Add(Ui.Text(Lang.T("Automatic requests a temporary UDP port via UPnP. Direct invites include your IP.",
                        "A opção automática pede uma porta UDP temporária por UPnP. O convite direto inclui o teu IP."), "note"));
                    Add(Field("resume-ip", Lang.T("Public IPv4 or blank for LAN", "IPv4 público ou vazio para LAN"), _publicAddress, 21, v => _publicAddress = v));
                    Add(Action("resume-manual", Lang.T("Direct · manual or LAN", "Direta · manual ou LAN"), () => online.ResumeSaved(false, _publicAddress)));
                }
                Add(Action("resume-back", Lang.T("Back", "Voltar"), () => Back()));
                return;
            }
            if (!OnlineSession.NativeNetworkingAvailable && !OnlineSession.InternetAvailable)
            {
                Add(Ui.Text(Lang.T("Online rooms unavailable in this build.", "Salas online indisponíveis nesta versão."), "note"));
                return;
            }
            if (_page == Page.Home)
            {
                Add(Ui.Text(Lang.T("Play with friends", "Jogar com amigos"), "setup-heading"));
                Add(Field("online-name", Lang.T("Your name", "O teu nome"), _name, RoomMember.LongestName, v => _name = v));
                Add(Action("choose-create", Lang.T("Create a room", "Criar sala"), () =>
                {
                    if (OnlineSession.NativeNetworkingAvailable) Navigate(Page.Create, "open-internet-room");
                    else online.OpenInternetRoom(PlayerName); // a browser has only this kind of room
                }, true));
                if (!OnlineSession.NativeNetworkingAvailable)
                    Add(Ui.Text(Lang.T("You get a link to send to your friends. Your browser runs the game. If you leave, another player takes over.",
                        "Recebes um link para enviares aos teus amigos. O teu navegador gere a partida. Se saíres, outro jogador continua."), "note"));
                Add(Action("choose-join", Lang.T("Join with code", "Entrar com código"), () => Navigate(Page.Join, "room-code")));
                if (OnlineSession.NativeNetworkingAvailable) Add(Action("choose-lan", Lang.T("Local network (LAN)", "Rede local (LAN)"), () => Navigate(Page.Lan, "open-room")));
                if (OnlineSession.InternetAvailable)
                    Add(Action("quick-match", Lang.T("Public quick match", "Partida rápida pública"), () => online.QuickMatch(PlayerName)));
                if (online.CanResumeSaved || online.CanReturn || online.CanResume) Section();
                if (online.CanResumeSaved) Add(Action("resume-saved", Lang.T("Resume saved match", "Retomar partida guardada"), () => Navigate(Page.Resume, "resume-relay")));
                if (online.CanReturn) Add(Action("return-to-seat", Lang.T("Return to my match", "Voltar à minha partida"), online.Return));
                if (online.CanResume) Add(Action("resume-hosting", Lang.T("Resume as host", "Retomar como anfitrião"), online.ResumeMatch));
                return;
            }

            Button back = Action("setup-back", Lang.T("Back", "Voltar"), () => Back());
            if (_page == Page.Create)
            {
                Add(Ui.Text(Lang.T("Create a room", "Criar sala"), "setup-heading"));
                if (OnlineSession.InternetAvailable)
                {
                    Add(Ui.Text(Lang.T("Create a private room and send the code to your friends. No router setup needed.",
                        "Cria uma sala privada e envia o código aos teus amigos. Não precisas de configurar o router."), "note"));
                    Add(Action("open-internet-room", Lang.T("Create private room", "Criar sala privada"), () => online.OpenInternetRoom(PlayerName), true));
                    Add(Ui.Text(Lang.T("Uses Unity Relay. Your computer runs the game.", "Usa o Unity Relay. O teu computador gere a partida."), "note"));
                    Section();
                }
                Add(Ui.Text(Lang.T("Host directly on your PC. The code includes your IP address.",
                    "Aloja a sala diretamente no teu PC. O código inclui o teu endereço IP."), "note"));
                Add(Action("direct-host", Lang.T("Direct connection", "Ligação direta"), () => Navigate(Page.Direct, "auto-direct"), !OnlineSession.InternetAvailable));
                Add(back);
                return;
            }
            if (_page == Page.Direct)
            {
                Add(Ui.Text(Lang.T("Direct connection", "Ligação direta"), "setup-heading"));
                Add(Action("auto-direct", Lang.T("Create automatically", "Criar automaticamente"), () => online.OpenAutomaticRoom(PlayerName), true));
                Add(Ui.Text(Lang.T("Requests a temporary UDP port via UPnP. Share the code privately. It includes your IP.",
                    "Pede ao router uma porta UDP temporária por UPnP. Partilha o código em privado. Inclui o teu IP."), "note"));
                if (OnlineSession.InternetAvailable && online.Message.Length > 0)
                    Add(Action("fallback-relay", Lang.T("Create via Relay", "Criar através do Relay"), () => online.OpenInternetRoom(PlayerName)));
                Section();
                Add(Field("direct-ip", Lang.T("Public IPv4 (optional)", "IPv4 público (opcional)"),
                    _publicAddress, 21, v => _publicAddress = v, CreateDirect));
                Add(Ui.Text(Lang.T("Leave blank for LAN. For internet play, enter your public IPv4 and forward UDP 7777 to this PC. The code includes your IP.",
                    "Deixa em branco para a rede local. Pela Internet, indica o IPv4 público e encaminha a porta UDP 7777 para este PC. O código inclui o teu IP."), "note"));
                Add(Action("create-direct", Lang.T("Create manually or on LAN", "Criar manualmente ou em LAN"), CreateDirect));
                Add(Action("back-direct", Lang.T("Back", "Voltar"), () => Back()));
                return;
            }
            void CreateDirect() => online.OpenDirectRoom(PlayerName, _publicAddress);

            if (_page == Page.Lan)
            {
                Add(Ui.Text(Lang.T("Local network", "Rede local"), "setup-heading"));
                Add(Ui.Text(Lang.T("Connect all computers to the same network.", "Liga todos os computadores à mesma rede."), "note"));
                Add(Action("open-room", Lang.T("Create LAN room", "Criar sala local"), () => online.OpenRoom(PlayerName), true));
                Section();
                Add(Field("room-address", Lang.T("Host address", "Endereço do anfitrião"), _address, 21, v => _address = v,
                    () => online.Join(_address, PlayerName)));
                Add(Action("join-room", Lang.T("Join LAN room", "Entrar na sala local"), () => online.Join(_address, PlayerName)));
                Add(back);
                return;
            }

            if (_invited)
            {
                Add(Ui.Text(Lang.T("You are invited", "Tens um convite"), "setup-heading"));
                Add(Ui.Text(Lang.T("Room", "Sala"), "online-label"));
                Add(Ui.Text(_code, "invitation"));
                Add(Field("online-name", Lang.T("Your name", "O teu nome"), _name, RoomMember.LongestName, v => _name = v, JoinByCode));
                Add(Action("join-code", Lang.T("Join room", "Entrar na sala"), JoinByCode, true));
                Add(Ui.Text(Lang.T("The host's computer holds all hands. Only join someone you trust.",
                    "O computador do anfitrião guarda todas as mãos. Entra apenas se confiares em quem te convidou."), "note"));
                Add(Action("other-code", Lang.T("Use another code", "Usar outro código"), () =>
                {
                    _invited = false;
                    _code = "";
                    Navigate(Page.Join, "room-code");
                }));
                return;
            }
            Add(Ui.Text(Lang.T("Join a room", "Entrar numa sala"), "setup-heading"));
            Add(Field("online-name", Lang.T("Your name", "O teu nome"), _name, RoomMember.LongestName, v => _name = v));
            Add(Ui.Text(Lang.T("Paste the code from your host. Only join someone you trust. Their PC holds all hands.",
                "Cola o código que recebeste. Entra apenas se confiares no anfitrião. O PC dele guarda todas as mãos."), "note"));
            Button joinCode = Action("join-code", Lang.T("Join room", "Entrar na sala"), JoinByCode, true);
            joinCode.SetEnabled(!string.IsNullOrWhiteSpace(_code));
            Add(Field("room-code", Lang.T("Room code", "Código da sala"), _code, 64, value =>
            {
                _code = value;
                joinCode.SetEnabled(!string.IsNullOrWhiteSpace(value));
            }, JoinByCode));
            Add(Action("paste-code", Lang.T("Paste code", "Colar código"), () =>
            {
                var field = _root.Q<TextField>("room-code");
                string input = (BrowserBridge.Paste() ?? "").Trim();
                string code = WebInvite.Read(input);
                if (input.Length > 0) field.value = code.Length > 0 ? code : input;
                if (!FieldsOpenKeyboard) field.Focus();
            }));
            Add(joinCode);
            Add(back);

            void JoinByCode()
            {
                if (online.Status == OnlineStatus.Offline && !string.IsNullOrWhiteSpace(_code))
                    online.JoinByCode(_code, PlayerName);
            }
        }

        // Keep the session's message intact so switching languages also updates an error already on screen.
        private static string Message(string text) => !Lang.Pt ? text : text switch
        {
            "The saved match cannot be continued." => "Não foi possível retomar a partida guardada.",
            "Invalid seat invitation. Ask the host for a new one." => "Convite inválido. Pede outro ao anfitrião.",
            "Match saved. Resume it from Multiplayer." => "Partida guardada. Retoma em Multijogador.",
            "The host saved the match. Wait for a new seat invitation." => "O anfitrião guardou a partida. Aguarda um novo convite para o teu lugar.",
            "Automatic hosting unavailable. Use Relay or set up the address manually." => "Não foi possível criar a sala automaticamente. Usa o Relay ou configura o endereço manualmente.",
            "Port forwarding expired. New players may not be able to join." => "O encaminhamento da porta expirou. Novos jogadores podem ter dificuldades em entrar.",
            "Enter an IPv4 address or leave it blank for LAN." => "Indica um endereço IPv4 ou deixa em branco para a rede local.",
            "Invalid direct code. Copy the full code again." => "Código direto inválido. Volta a copiar o código completo.",
            "This room requires its current direct code." => "Precisas do código atual desta sala direta.",
            "Type an address like 192.168.1.20." => "Introduz um endereço como 192.168.1.20.",
            "Enter the room code using only letters and numbers." => "Usa apenas letras e números no código da sala.",
            "Too many attempts. Wait a moment and try again." => "Demasiadas tentativas. Espera um pouco e tenta de novo.",
            "Online sign-in failed. Try again." => "Falha ao iniciar sessão online. Tenta novamente.",
            "The online room has closed." => "A sala online foi fechada.",
            "Host transfer failed. The match could not be recovered." => "A mudança de anfitrião falhou. Não foi possível recuperar a partida.",
            "Room not found. Ask the host for the current code." => "Sala não encontrada. Pede o código atual ao anfitrião.",
            "Could not connect to the online room. Check your connection and try again." => "Não foi possível ligar à sala online. Verifica a ligação e tenta novamente.",
            "Could not join. Check the code and ask if the room is still open." => "Não foi possível entrar. Confirma o código e se a sala continua aberta.",
            "Online play is unavailable. Check your connection and try again." => "O jogo online está indisponível. Verifica a ligação e tenta novamente.",
            "Connection timed out. Check your connection and try again." => "O tempo de espera terminou. Verifica a ligação e tenta novamente.",
            "This computer does not allow the game to open a room." => "Este computador não permite que o jogo crie uma sala.",
            "The network connection of this room failed." => "A ligação à sala falhou.",
            "The network connection of this room failed. You can resume the match." => "A ligação à sala falhou. Podes retomar a partida.",
            "There is no answer. Check the address and that the room is open." => "A sala não responde. Confirma o endereço e se a sala está aberta.",
            "The host closed the room." => "O anfitrião fechou a sala.",
            "The host has another version of the game." => "O anfitrião tem uma versão diferente do jogo.",
            "This room is full." => "A sala está cheia.",
            "This match has already started." => "A partida já começou.",
            "That match is over." => "Essa partida já terminou.",
            "The host removed you from the room." => "O anfitrião removeu-te da sala.",
            "The host closed the room. A running match can go on when the host resumes it." => "O anfitrião fechou a sala. Se a partida já começou, o anfitrião pode retomá-la.",
            "Your seat is now in use on another screen." => "O teu lugar está a ser usado noutro ecrã.",
            "The host did not let you in." => "O anfitrião recusou a tua entrada.",
            "The host sent something this game does not understand." => "O jogo não reconhece os dados enviados pelo anfitrião.",
            "The host cannot be reached." => "Não foi possível contactar o anfitrião.",
            _ => text
        };

        private void BuildWaiting()
        {
            string status = online.PreparingDirect ? Lang.T("Checking the router and requesting a temporary port…", "A verificar o router e a pedir uma porta temporária…")
                : online.Status == OnlineStatus.Reconnecting
                ? Lang.T("The connection was lost. Trying again.", "A ligação caiu. A tentar de novo.")
                : online.IsQuickMatch ? Lang.T("Looking for a public room. If none is available, a new one will open.",
                    "A procurar uma sala pública. Se não houver nenhuma disponível, será criada uma nova.")
                : Lang.T("Connecting to the room.", "A ligar à sala.");
            _root.Add(Ui.Text(status, "note"));
            if (online.Status == OnlineStatus.Reconnecting) _root.Add(Ui.ReconnectCountdown(online));
            Add(Action("leave-room", Lang.T("Cancel", "Cancelar"), online.Leave));
        }

        // --- the waiting room ----------------------------------------------------------------------------------------

        private void BuildRoom(RoomInfo room)
        {
            bool owner = online.IsOwner;
            _page = Page.Home;
            if (online.RestoringSeats)
            {
                Add(Ui.Text(Lang.T("Saved match", "Partida guardada"), "online-label"));
                if (online.RecoveredSave)
                    Add(Ui.Text(Lang.T("Save damaged. Recovered the same turn from the intact copy.",
                        "Gravação danificada. O mesmo turno foi recuperado da cópia intacta."), "note", "note--warning"));
                Add(Ui.Text(owner ? Lang.T("Send each invitation privately. Each code opens one player's hand.",
                    "Envia os convites em privado. Cada código dá acesso à mão de um jogador.")
                    : Lang.T("Waiting for the other players. The turn clock is paused.", "A aguardar os outros jogadores. O tempo de turno está em pausa."), "note"));
                foreach (var member in room.Members)
                {
                    var row = Ui.Box("member");
                    row.Add(Ui.Text(member.Name, "member-name"));
                    if (owner && !member.Ready)
                    {
                        int id = member.Id;
                        Button copy = null;
                        copy = Ui.Button("copy-seat-" + id, Lang.T("Copy invite", "Copiar convite"), () =>
                        {
                            BrowserBridge.Copy(online.SeatCode(id));
                            copy.text = Lang.T("Copied", "Copiado");
                        });
                        copy.SetEnabled(online.SeatCode(id).Length > 0);
                        copy.AddToClassList("member-remove");
                        row.Add(copy);
                    }
                    else row.Add(Ui.Text(member.Ready ? Lang.T("Connected", "Ligado") : Lang.T("Waiting", "A aguardar"), "member-state"));
                    Add(row);
                }
                if (owner)
                {
                    var resume = Action("continue-saved", Lang.T("Continue match", "Continuar partida"), online.StartMatch, true);
                    resume.SetEnabled(room.CanStart);
                    Add(resume);
                }
                Add(Action("leave-room", Lang.T("Leave room", "Sair da sala"), online.Leave));
                return;
            }
            if (online.IsQuickMatch) Add(Ui.Text(Lang.T("Public room · Quick match", "Sala pública · Partida rápida"), "online-label"));
            if (online.Message.Length > 0) Add(Ui.Text(Message(online.Message), "note", "note--warning"));
            if (online.Invitation.Length > 0)
            {
                bool direct = online.Invitation.StartsWith("HX-", StringComparison.Ordinal);
                bool byCode = direct || !online.KeepsSeats;
                _root.Add(Ui.Text(byCode ? Lang.T("Room code", "Código da sala") :
                    online.IsHost ? Lang.T("Others join with", "Para entrar na sala") : Lang.T("Room", "Sala"), "online-label"));
                Label invitation = Ui.Text(online.Invitation, "invitation");
                invitation.name = "invitation";
                if (direct) invitation.AddToClassList("direct-invitation");
                _root.Add(invitation);
                string url = WebInvite.Create(BrowserBridge.Url, online.Invitation);
                if (byCode && !direct && !online.IsQuickMatch && url.Length > 0)
                {
                    Button share = null;
                    share = Action("copy-room-link", Lang.T("Copy invite link", "Copiar link de convite"), () =>
                    {
                        BrowserBridge.Copy(url);
                        share.text = Lang.T("Link copied", "Link copiado");
                    }, true);
                    Add(share);
                }
                if (byCode)
                {
                    Button copy = null;
                    copy = Action("copy-room-code", Lang.T("Copy code", "Copiar código"), () =>
                    {
                        BrowserBridge.Copy(invitation.text);
                        copy.text = Lang.T("Code copied", "Código copiado");
                    });
                    Add(copy);
                }
            }

            VisualElement members = Ui.Box("members");
            RoomMember me = null;
            for (int i = 0; i < room.Members.Count; i++)
            {
                RoomMember member = room.Members[i];
                if (member.Id == online.MemberId) me = member;
                VisualElement row = Ui.Box("member");
                row.name = "member-" + i;
                row.Add(Ui.Swatch(pieces.Theme.Teams[i].Color));
                row.Add(Ui.Text(member.Name, "member-name"));
                Label state = Ui.Text(member.Ready ? Lang.T("Ready", "Pronto") : Lang.T("Not ready", "A preparar"), "member-state");
                state.EnableInClassList("member-state--ready", member.Ready);
                row.Add(state);
                if (owner && member != me)
                {
                    int id = member.Id;
                    Button remove = Ui.Button("remove-" + i, Lang.T("Remove", "Remover"), () => online.Remove(id));
                    remove.AddToClassList("member-remove");
                    row.Add(remove);
                }
                members.Add(row);
            }
            _root.Add(members);

            VisualElement settings = Section();
            VisualElement map = Ui.Box("row");
            map.Add(Ui.Text(Lang.T("Map ", "Mapa ") + room.Seed, "key"));
            if (owner)
            {
                Button fresh = Ui.Button("room-new-map", Lang.T("New map", "Novo mapa"), () => online.ChangeSettings(BoardSession.RandomSeed(), room.TurnSeconds));
                fresh.AddToClassList("room-map");
                map.Add(fresh);
            }
            settings.Add(map);
            settings.Add(TurnTime(room, owner));

            bool ready = me != null && me.Ready;
            Add(Action("ready", ready ? Lang.T("Not ready yet", "Ainda não estou pronto") : Lang.T("I am ready", "Estou pronto"), () => online.SetReady(!ready), !ready));
            if (owner)
            {
                Button start = Action("start-online", Lang.T("Start match", "Iniciar partida"), online.StartMatch, ready);
                start.SetEnabled(room.CanStart);
                Add(start);
            }
            string note = room.Members.Count < MatchEngine.MinPlayers ? Lang.T("Waiting for another player.", "À espera de mais um jogador.")
                : !room.CanStart ? Lang.T("The match can start when everyone is ready.", "A partida pode começar quando todos estiverem prontos.")
                : owner ? "" : Lang.T("Waiting for the host to start.", "À espera que o anfitrião inicie a partida.");
            if (note.Length > 0) _root.Add(Ui.Text(note, "note"));
            Add(Action("leave-room", online.IsHost ? Lang.T("Close the room", "Fechar sala") : Lang.T("Leave the room", "Sair da sala"), online.Leave));
        }

        private VisualElement TurnTime(RoomInfo room, bool owner)
        {
            int[] limits = RoomHost.TurnLimits;
            int at = Array.IndexOf(limits, room.TurnSeconds);
            VisualElement row = Ui.Box("row");
            row.Add(Ui.Text(Lang.T("Time per turn", "Por turno"), "key"));
            VisualElement stepper = Ui.Box("stepper");
            string seconds = room.TurnSeconds == 0 ? Lang.T("No limit", "Livre") : room.TurnSeconds + " s";
            Label value = Ui.Text(seconds, owner ? new[] { "count", "turn-time" } : new[] { "value" });
            value.name = "turn-time";
            if (owner) stepper.Add(Step("less-time", "−", at - 1));
            stepper.Add(value);
            if (owner) stepper.Add(Step("more-time", "+", at + 1));
            row.Add(stepper);
            return row;

            Button Step(string name, string text, int to)
            {
                var button = new Button(() => online.ChangeSettings(room.Seed, limits[to])) { name = name, text = text };
                button.AddToClassList("step");
                button.SetEnabled(to >= 0 && to < limits.Length);
                return button;
            }
        }

        // --- small parts ---------------------------------------------------------------------------------------------

        private void Add(VisualElement element) => _root.Add(element);

        private VisualElement Section()
        {
            VisualElement section = Ui.Box("online-section");
            _root.Add(section);
            return section;
        }

        private static Button Action(string name, string text, Action action, bool primary = false)
        {
            Button button = Ui.Button(name, text, action, primary);
            button.AddToClassList("online-setup__button");
            return button;
        }

        private static VisualElement Field(string name, string label, string value, int longest, Action<string> changed, Action submit = null)
        {
            VisualElement box = Ui.Box();
            box.Add(Ui.Text(label, "online-label"));
            var field = new TextField { name = name, value = value, maxLength = longest };
            field.AddToClassList("name-field");
            field.AddToClassList("online-field");
            field.RegisterValueChangedCallback(change => changed(change.newValue));
            if (submit != null)
                field.RegisterCallback<KeyDownEvent>(key =>
                {
                    if (key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter) field.schedule.Execute(submit);
                }, TrickleDown.TrickleDown);
            box.Add(field);
            return box;
        }
    }
}
