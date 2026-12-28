using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace Hexoria.Online
{
    public enum OnlineStatus
    {
        Offline,
        Connecting,
        InRoom,
        InMatch,

        /// <summary>The connection was lost and the game is trying to get it back.</summary>
        Reconnecting
    }

    /// <summary>
    /// This player's place in an online room, whether the room is hosted here or elsewhere. The host's own player goes through
    /// the same messages and the same filtered copies as everyone else; only the network is left out.
    /// </summary>
    [DefaultExecutionOrder(-50)] // the interface asks it for saved matches as soon as it opens
    public sealed class OnlineSession : MonoBehaviour, IRoomLink
    {
        public const ushort DefaultPort = 7777;
        private const int PortsToTry = 8;
        private const ulong OwnConnection = ulong.MaxValue;

        [SerializeField] private BoardSession board;
        [SerializeField] private MatchSession match;
        [SerializeField] private NetcodeLink link;
        [Tooltip("Seconds between two attempts to return.")]
        [SerializeField, Min(0.5f)] private float retrySeconds = 2f;
        [Tooltip("After this time the game stops trying. The seat stays saved.")]
        [SerializeField, Min(5f)] private float giveUpSeconds = 180f;

        private readonly Queue<byte[]> _ownMail = new Queue<byte[]>();
        private CatalogRoomContent _content;
        private RoomHost _host;
        private RoomClient _client;
        private InternetRooms _internet;
        private Action _dial;
        private string _name = "", _token = "";
        private float _retryAt, _giveUpAt, _presenceAt;
        private ushort _port;
        private bool _dialing, _wasInMatch;
        private int _attempt; // answers of internet services that belong to an earlier attempt are ignored

        public event Action Changed;
        public event Action PresenceChanged;

        public OnlineStatus Status { get; private set; }

        /// <summary>Why the player is not in a room any more, or could not enter one. Empty when there is nothing to say.</summary>
        public string Message { get; private set; } = "";
        public bool IsHost => _host != null;
        public bool IsOwner => _client != null && _client.IsOwner;
        public RoomInfo Room => _client?.Room;
        public int MemberId => _client?.Id ?? 0;
        public Presence Presence => _client?.Presence ?? new Presence();

        /// <summary>What others need to enter: an address on the local network, or a code. Only the host knows it.</summary>
        public string Invitation { get; private set; } = "";
        /// <summary>Whether a match that is left can be entered or hosted again later. Internet rooms only survive a lost connection.</summary>
        public bool KeepsSeats => _internet == null;
        public static bool InternetAvailable => InternetRooms.IsAvailable;

        /// <summary>Replaceable for tests and tools.</summary>
        public OnlineStore Store { get; set; }
        public string ListenAddress { get; set; } = "0.0.0.0";
        internal RoomHost Host => _host;

        public bool CanReturn => Store.ReadSeat() != null;
        public bool CanResume => Store.HasMatch;

        private void Awake() => Store = OnlineStore.Default();

        private void OnEnable()
        {
            link.GuestConnected += OnGuestConnected;
            link.GuestLost += OnGuestLost;
            link.Connected += OnConnected;
            link.Lost += OnLost;
            link.Received += OnReceived;
        }

        private void OnDisable()
        {
            link.GuestConnected -= OnGuestConnected;
            link.GuestLost -= OnGuestLost;
            link.Connected -= OnConnected;
            link.Lost -= OnLost;
            link.Received -= OnReceived;
        }

        // --- entering ------------------------------------------------------------------------------------------------

        /// <summary>Opens a room on this computer for players on the same network.</summary>
        public void OpenRoom(string playerName)
        {
            Begin(playerName);
            if (!Listen(DefaultPort)) return;
            Occupy(new RoomHost(Content(), this, board.Board != null ? (uint)board.Board.Seed : BoardSession.RandomSeed(), () => new SecureRandomSource()), "");
        }

        /// <summary>Goes on with the match this computer was hosting. The others return with their own seats.</summary>
        public void ResumeMatch()
        {
            Begin(Store.PlayerName);
            byte[] save = Store.ReadMatch(out ushort port);
            RoomHost host;
            string token;
            try
            {
                if (save == null) throw new InvalidDataException("There is no saved match.");
                host = RoomHost.Restore(save, Content(), this, () => new SecureRandomSource(), out token);
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning("[Hexoria] " + e.Message);
                Store.WriteMatch(null, 0);
                GoOffline("The saved match cannot be continued.");
                return;
            }
            if (Listen(port == 0 ? DefaultPort : port)) Occupy(host, token);
        }

        /// <summary>Enters a room at an address such as 192.168.1.20 or 192.168.1.20:7778.</summary>
        public void Join(string address, string playerName) => Join(address, playerName, "");

        /// <summary>Goes back to the seat of a match that was left or lost.</summary>
        public void Return()
        {
            OnlineStore.Seat seat = Store.ReadSeat();
            if (seat != null) Join(seat.Address, Store.PlayerName, seat.Token);
        }

        private void Join(string address, string playerName, string token)
        {
            Begin(playerName);
            _token = token;
            if (!TryParseAddress(address, out string ip, out ushort port))
            {
                GoOffline("Type an address like 192.168.1.20.");
                return;
            }
            string full = Format(ip, port);
            Invitation = full;
            _dial = () => { if (!link.StartClient(ip, port)) OnLost(); };
            Dial();
        }

        public void OpenInternetRoom(string playerName) => UseInternet(playerName, "", rooms => rooms.CreateAsync());
        public void JoinInternetRoom(string code, string playerName) => UseInternet(playerName, "", rooms => rooms.JoinAsync(code.Trim().ToUpperInvariant()));
        public void QuickMatch(string playerName) => UseInternet(playerName, "", rooms => rooms.QuickMatchAsync());

        private void UseInternet(string playerName, string token, Func<InternetRooms, Task> enter)
        {
            if (!InternetAvailable) throw new InvalidOperationException("Internet rooms need a linked Unity Cloud project.");
            Begin(playerName);
            _token = token;
            InternetRooms rooms = null;
            // The service may still call back for a room the player has already left.
            rooms = new InternetRooms((asHost, relay) => _internet == rooms && StartOverRelay(asHost, relay), () =>
            {
                if (_internet != rooms || !link.IsActive) return;
                link.Stop();
                OnLost(); // the service took this player out of the room; stopping the link says nothing by itself
            });
            _internet = rooms;
            _dial = () => Await(rooms.ReconnectAsync(), () => { if (!link.IsActive) OnLost(); });
            Await(enter(rooms), () =>
            {
                Invitation = rooms.Code;
                Changed?.Invoke();
            });
        }

        private bool StartOverRelay(bool asHost, RelayServerData relay)
        {
            if (!asHost) return link.StartClient(relay);
            if (!link.StartServer(relay)) return false;
            Occupy(new RoomHost(Content(), this, BoardSession.RandomSeed(), () => new SecureRandomSource()), "");
            return true;
        }

        /// <summary>Continues on the main thread. Service errors end as a message instead of an unobserved exception.</summary>
        private async void Await(Task task, Action done)
        {
            int attempt = _attempt;
            try
            {
                await task;
                if (attempt == _attempt) done();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Hexoria] Internet service: " + e.Message);
                if (attempt != _attempt) return;
                if (Status == OnlineStatus.Reconnecting) OnLost();
                else GoOffline("The internet service did not let you in. Check the code and your connection.");
            }
        }

        /// <summary>For requests whose failure changes nothing for the players.</summary>
        private static async void Forget(Task task)
        {
            try { await task; }
            catch (Exception e) { Debug.LogWarning("[Hexoria] Internet service: " + e.Message); }
        }

        private void Begin(string playerName)
        {
            if (Status != OnlineStatus.Offline) Leave();
            _attempt++;
            _name = playerName;
            Store.PlayerName = playerName;
            _token = "";
            Message = "";
            Status = OnlineStatus.Connecting;
            Changed?.Invoke();
        }

        private bool Listen(ushort first)
        {
            for (int i = 0; i < PortsToTry; i++)
            {
                _port = (ushort)(first + i);
                if (IsFree(_port) && link.StartServer(ListenAddress, _port))
                {
                    Invitation = Format(LocalAddress(), _port);
                    return true;
                }
            }
            GoOffline("This computer does not allow the game to open a room.");
            return false;
        }

        /// <summary>Asked first because the transport reports a port in use as an error.</summary>
        private bool IsFree(ushort port)
        {
            try
            {
                using (var probe = new UdpClient(new IPEndPoint(IPAddress.Parse(ListenAddress), port))) return true;
            }
            catch (SocketException) { return false; }
        }

        private void Occupy(RoomHost host, string token)
        {
            _host = host;
            _token = token;
            if (_internet == null) _host.SaveChanged += save => Store.WriteMatch(save, _port); // a relay address cannot be opened again
            CreateClient(message => _host?.Receive(OwnConnection, message));
            _host.Connected(OwnConnection);
            _client.Introduce(_name, token);
        }

        private CatalogRoomContent Content() => _content ??= new CatalogRoomContent(board.Catalog);

        // --- the room ------------------------------------------------------------------------------------------------

        public void SetReady(bool ready) => _client?.SetReady(ready);
        public void ChangeSettings(uint seed, int turnSeconds) => _client?.ChangeSettings(seed, turnSeconds);
        public void Remove(int member) => _client?.Remove(member);
        public void StartMatch() => _client?.StartMatch();
        public void ReturnToRoom() => _client?.ReturnToRoom();

        /// <summary>
        /// Leaves the room. A guest can return to a running match. When the host leaves, the room closes and the match stays
        /// saved on this computer.
        /// </summary>
        public void Leave()
        {
            if (Status == OnlineStatus.Offline) return;
            if (IsHost) _host.Close();
            else _client?.SayGoodbye();
            GoOffline("");
        }

        /// <summary>Seconds the match still waits for a seat, or null without a limit.</summary>
        public float? Remaining(int seat)
        {
            Presence p = Presence;
            if (seat >= p.Remaining.Length || p.Remaining[seat] < 0f) return null;
            return Mathf.Max(0f, p.Remaining[seat] - (Time.realtimeSinceStartup - _presenceAt));
        }

        private void CreateClient(Action<byte[]> send)
        {
            var client = new RoomClient(Content(), send);
            _client = client;
            client.Welcomed += () => _token = client.Token;
            client.Rejected += OnRejected;
            client.RoomChanged += OnRoomChanged;
            client.MatchStarted += OnMatchStarted;
            client.Updated += OnUpdated;
            client.Refused += match.Receive;
            client.PresenceChanged += OnPresence;
        }

        private void OnRoomChanged()
        {
            _wasInMatch = false;
            if (Store.ReadSeat()?.Token == _token) Store.WriteSeat(null); // that match is over; a seat elsewhere is not
            match.Leave();
            ShowBoard(Room.BoardPlayers, Room.Seed);
            Status = OnlineStatus.InRoom;
            SetInternetOpen(true);
            Changed?.Invoke();
        }

        private void OnMatchStarted(MatchState state)
        {
            _wasInMatch = true;
            if (!IsHost && _internet == null) Store.WriteSeat(new OnlineStore.Seat { Address = Invitation, Token = _token });
            ShowBoard(state.Players.Count, (uint)state.Board.Seed);
            Status = OnlineStatus.InMatch;
            _presenceAt = Time.realtimeSinceStartup;
            match.Follow(state, _client.Seat, _client.Submit);
            SetInternetOpen(false);
            Changed?.Invoke();
        }

        private void OnUpdated(MatchUpdate update)
        {
            _presenceAt = Time.realtimeSinceStartup;
            if (update.State.Phase == MatchPhase.Finished && !IsHost) Store.WriteSeat(null);
            match.Receive(update);
        }

        private void OnPresence()
        {
            _presenceAt = Time.realtimeSinceStartup;
            PresenceChanged?.Invoke();
        }

        private void ShowBoard(int players, uint seed)
        {
            if (board.Board == null || board.Preset.PlayerCount != players || board.Board.Seed != seed) board.Load(board.FindPreset(players), seed);
        }

        private void SetInternetOpen(bool open)
        {
            if (_internet != null && IsHost) Forget(_internet.SetOpenAsync(open));
        }

        // --- connection ----------------------------------------------------------------------------------------------

        private void Dial()
        {
            _dialing = true;
            _dial();
        }

        private void OnConnected()
        {
            _dialing = false;
            CreateClient(link.SendToHost);
            _client.Introduce(_name, _token);
        }

        private void OnLost()
        {
            _dialing = false;
            if (IsHost)
            {
                GoOffline("The network connection of this room failed." + (CanResume ? " You can resume the match." : ""));
                return;
            }
            switch (Status)
            {
                case OnlineStatus.Connecting:
                    GoOffline("There is no answer. Check the address and that the room is open.");
                    break;
                case OnlineStatus.InRoom:
                case OnlineStatus.InMatch:
                    if (match.IsRunning && match.State.Phase == MatchPhase.Finished)
                    {
                        GoOffline("The host closed the room.");
                        break;
                    }
                    // A place in the waiting room is not kept, so there is nothing to claim.
                    if (!_wasInMatch) _token = "";
                    Status = OnlineStatus.Reconnecting;
                    _giveUpAt = Time.realtimeSinceStartup + giveUpSeconds;
                    _retryAt = Time.realtimeSinceStartup + 0.5f;
                    Changed?.Invoke();
                    break;
                case OnlineStatus.Reconnecting:
                    _retryAt = Time.realtimeSinceStartup + retrySeconds;
                    break;
            }
        }

        private void OnRejected(RejectReason reason)
        {
            if (reason == RejectReason.SeatGone && Store.ReadSeat()?.Token == _token) Store.WriteSeat(null);
            GoOffline(Describe(reason));
        }

        private static string Describe(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.OtherVersion: return "The host has another version of the game.";
                case RejectReason.RoomFull: return "This room is full.";
                case RejectReason.MatchRunning: return "This match has already started.";
                case RejectReason.SeatGone: return "That match is over.";
                case RejectReason.Removed: return "The host removed you from the room.";
                case RejectReason.RoomClosed: return "The host closed the room. A running match can go on when the host resumes it.";
                case RejectReason.SeatTakenOver: return "Your seat is now in use on another screen.";
                default: return "The host did not let you in.";
            }
        }

        private void GoOffline(string message)
        {
            _attempt++;
            Status = OnlineStatus.Offline;
            Message = message;
            _host = null;
            _client = null;
            _dial = null;
            _dialing = false;
            _wasInMatch = false;
            _ownMail.Clear();
            Invitation = "";
            link.Stop();
            InternetRooms rooms = _internet;
            _internet = null;
            if (rooms != null) Forget(rooms.LeaveAsync());
            if (match.IsOnline) match.Leave();
            Changed?.Invoke();
        }

        private void OnGuestConnected(ulong guest) => _host?.Connected(guest);
        private void OnGuestLost(ulong guest) => _host?.Disconnected(guest);

        private void OnReceived(ulong sender, byte[] message)
        {
            if (IsHost) _host.Receive(sender, message);
            else Read(message);
        }

        private void Read(byte[] message)
        {
            try
            {
                _client?.Receive(message);
            }
            catch (InvalidDataException e)
            {
                Debug.LogWarning("[Hexoria] The host sent something impossible: " + e.Message + " " + e.InnerException?.Message);
                GoOffline("The host sent something this game does not understand.");
            }
        }

        void IRoomLink.Send(ulong connection, byte[] message)
        {
            if (connection == OwnConnection) _ownMail.Enqueue(message);
            else link.Send(connection, message);
        }

        void IRoomLink.Close(ulong connection)
        {
            if (connection != OwnConnection) link.Close(connection);
        }

        private void Update()
        {
            _host?.Tick(Mathf.Min(Time.unscaledDeltaTime, 1f));
            while (_ownMail.Count > 0) Read(_ownMail.Dequeue());
            if (Status != OnlineStatus.Reconnecting) return;
            if (Time.realtimeSinceStartup > _giveUpAt) GoOffline("The host cannot be reached.");
            else if (!_dialing && _dial != null && !link.IsActive && Time.realtimeSinceStartup >= _retryAt) Dial();
        }

        // --- addresses -----------------------------------------------------------------------------------------------

        public static bool TryParseAddress(string text, out string ip, out ushort port)
        {
            string[] parts = (text ?? "").Trim().Split(':');
            ip = parts[0].Trim();
            port = DefaultPort;
            if (ip.ToLowerInvariant() == "localhost") ip = "127.0.0.1";
            // IPAddress also accepts short forms such as "7", which nobody means.
            if (parts.Length > 2 || ip.Split('.').Length != 4 || !IPAddress.TryParse(ip, out IPAddress parsed)) return false;
            ip = parsed.ToString();
            return parts.Length == 1 || (ushort.TryParse(parts[1], out port) && port != 0);
        }

        private static string Format(string ip, ushort port) => port == DefaultPort ? ip : $"{ip}:{port}";

        /// <summary>The address of this computer on its network: the first adapter that leads somewhere.</summary>
        internal static string LocalAddress()
        {
            try
            {
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties properties = adapter.GetIPProperties();
                    if (properties.GatewayAddresses.Count == 0) continue;
                    foreach (UnicastIPAddressInformation address in properties.UnicastAddresses)
                        if (address.Address.AddressFamily == AddressFamily.InterNetwork) return address.Address.ToString();
                }
            }
            catch (NetworkInformationException) { }
            return "127.0.0.1";
        }
    }
}
