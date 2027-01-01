using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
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
        private const float ConnectTimeout = 45f;
        private const ulong OwnConnection = ulong.MaxValue;

        [SerializeField] private BoardSession board;
        [SerializeField] private MatchSession match;
        [SerializeField] private NetcodeLink link;
        [Tooltip("Seconds between two attempts to return.")]
        [SerializeField, Min(0.5f)] private float retrySeconds = 2f;
        [Tooltip("After this time the game stops trying. The seat stays saved.")]
        [SerializeField, Min(5f)] private float giveUpSeconds = 180f;

        private readonly Queue<byte[]> _ownMail = new Queue<byte[]>();
        private readonly HashSet<ulong> _pendingTransfer = new HashSet<ulong>();
        private byte _transferId;
        private CatalogRoomContent _content;
        private RoomHost _host;
        private RoomClient _client;
        private InternetRooms _internet;
        private Action _dial;
        private string _name = "", _token = "";
        private float _retryAt, _giveUpAt, _presenceAt, _connectDeadline;
        private ushort _port;
        private CancellationTokenSource _mapping;
        public bool PreparingDirect => _mapping != null && Status == OnlineStatus.Connecting;
        private bool _dialing, _wasInMatch, _transferring;
        public bool Transferring => _transferring;
        public bool CanTransfer => IsHost && _internet != null && _internet.HasPeers && _wasInMatch
            && match.IsRunning && match.State.Phase != MatchPhase.Finished;
        private int _attempt; // answers of internet services that belong to an earlier attempt are ignored

        public event Action Changed;
        public event Action PresenceChanged;

        public OnlineStatus Status { get; private set; }
        public int ReconnectSeconds => Status == OnlineStatus.Reconnecting
            ? Mathf.Max(0, Mathf.CeilToInt(_giveUpAt - Time.realtimeSinceStartup)) : 0;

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
        public static bool NativeNetworkingAvailable => Application.platform != RuntimePlatform.WebGLPlayer;

        /// <summary>Replaceable for tests and tools.</summary>
        public OnlineStore Store { get; set; }
        public string ListenAddress { get; set; } = "0.0.0.0";
        internal RoomHost Host => _host;

        public bool CanReturn => NativeNetworkingAvailable && Store.ReadSeat() != null;
        public bool CanResume => NativeNetworkingAvailable && Store.HasMatch;
        public bool CanResumeSaved => Store.HasPaused;
        public bool RestoringSeats { get; private set; }
        public bool RecoveredSave { get; private set; }
        public bool Saving { get; private set; }
        private RoomHost _pendingRoom;
        private string _pendingOwner;
        private bool _fromSave;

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
            StopMapping();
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
            if (!NativeNetworkingAvailable) return;
            Begin(playerName);
            if (!Listen(DefaultPort)) return;
            Occupy(new RoomHost(Content(), this, board.Board != null ? (uint)board.Board.Seed : BoardSession.RandomSeed(), () => new SecureRandomSource()), "");
        }

        private void StopMapping()
        {
            var mapping = _mapping;
            _mapping = null;
            mapping?.Cancel();
        }

        public async void OpenAutomaticRoom(string playerName)
        {
            if (!NativeNetworkingAvailable || Status != OnlineStatus.Offline) return;
            var mapping = new CancellationTokenSource();
            _mapping = mapping;
            Begin(playerName);
            if (!Listen(DefaultPort)) { mapping.Dispose(); return; }
            ushort port = _port;
            var ready = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task worker = Task.Run(() => DirectGateway.Run(port, ready, mapping.Token));
            try
            {
                string address = await ready.Task;
                if (_mapping != mapping) return;
                StartDirect(address);
                await worker;
            }
            catch (Exception e)
            {
                if (_mapping != mapping) return;
                Debug.LogWarning("[Hexoria] Automatic direct connection: " + e.Message);
                if (!IsHost) GoOffline("Automatic hosting unavailable. Use Relay or set up the address manually.");
                else
                {
                    Invitation = "";
                    Message = "Port forwarding expired. New players may not be able to join.";
                    Changed?.Invoke();
                }
            }
            finally
            {
                if (_mapping == mapping) _mapping = null;
                mapping.Cancel();
                try { await worker; }
                catch (Exception) { /* Reported through ready or the active lease above. */ }
                mapping.Dispose();
            }
        }

        public void OpenDirectRoom(string playerName, string advertisedAddress)
        {
            if (!NativeNetworkingAvailable || Status != OnlineStatus.Offline) return;
            Begin(playerName);
            bool local = string.IsNullOrWhiteSpace(advertisedAddress);
            if (!TryParseAddress(local ? LocalAddress() : advertisedAddress, out string ip, out ushort port)
                || IPAddress.Parse(ip).GetAddressBytes()[0] is 0 or >= 224)
            {
                GoOffline("Enter an IPv4 address or leave it blank for LAN.");
                return;
            }
            if (!Listen(port, local ? PortsToTry : 1)) return;
            StartDirect(ip);
        }

        private void StartDirect(string ip)
        {
            Invitation = DirectInvite.Create(ip, _port);
            if (OccupySaved()) return;
            Occupy(new RoomHost(Content(), this, board.Board != null ? (uint)board.Board.Seed : BoardSession.RandomSeed(),
                () => new SecureRandomSource(), Invitation), Invitation);
        }

        public void JoinByCode(string code, string playerName)
        {
            if (Status != OnlineStatus.Offline) return;
            string clean = (code ?? "").Trim();
            if (clean.StartsWith("HR-", StringComparison.Ordinal))
            {
                if (clean.Length > 36 && clean[35] == '.' && Guid.TryParseExact(clean.Substring(3, 32), "N", out _))
                {
                    string endpoint = clean.Substring(36);
                    string token = clean.Substring(3, 32);
                    if (NativeNetworkingAvailable && DirectInvite.TryRead(endpoint, out string target))
                    {
                        RestoringSeats = true;
                        Join(target, playerName, token);
                        return;
                    }
                    if (InternetAvailable && System.Text.RegularExpressions.Regex.IsMatch(endpoint, "^[A-Z0-9]{1,12}$"))
                    {
                        RestoringSeats = true;
                        UseInternet(playerName, rooms => rooms.JoinAsync(endpoint), true, token);
                        return;
                    }
                }
                Message = "Invalid seat invitation. Ask the host for a new one.";
                Changed?.Invoke();
                return;
            }
            if (!clean.StartsWith("HX-", StringComparison.OrdinalIgnoreCase) && InternetAvailable && clean.Length <= 12)
            {
                JoinInternetRoom(clean, playerName);
                return;
            }
            if (!NativeNetworkingAvailable || !DirectInvite.TryRead(clean, out string address))
            {
                Message = "Invalid direct code. Copy the full code again.";
                Changed?.Invoke();
                return;
            }
            Join(address, playerName, clean);
        }

        /// <summary>Goes on with the match this computer was hosting. The others return with their own seats.</summary>
        public void ResumeMatch()
        {
            if (!NativeNetworkingAvailable) return;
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
            if (!NativeNetworkingAvailable) return;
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

        public void OpenInternetRoom(string playerName) => UseInternet(playerName, rooms => rooms.CreateAsync());
        public void JoinInternetRoom(string code, string playerName)
        {
            string clean = (code ?? "").Trim().ToUpperInvariant();
            if (clean.Length == 0 || clean.Length > 12 || !System.Text.RegularExpressions.Regex.IsMatch(clean, "^[A-Z0-9]+$"))
            {
                if (Status != OnlineStatus.Offline) return;
                Message = "Enter the room code using only letters and numbers.";
                Changed?.Invoke();
                return;
            }
            UseInternet(playerName, rooms => rooms.JoinAsync(clean), joiningByCode: true);
        }
        public bool IsQuickMatch => _internet?.Quick == true;
        public void QuickMatch(string playerName)
        {
            UseInternet(playerName, rooms => rooms.QuickMatchAsync(Content().Fingerprint));
            if (IsQuickMatch && Status == OnlineStatus.Connecting) Changed?.Invoke();
        }

        private void UseInternet(string playerName, Func<InternetRooms, Task> enter, bool joiningByCode = false, string token = "")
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
            rooms.MigrationFailed += () =>
            {
                if (_internet == rooms) GoOffline("Host transfer failed. The match could not be recovered.");
            };
            _dial = () => Await(rooms.ReconnectAsync, () => { if (!link.IsActive) OnLost(); });
            Await(() => enter(rooms), () =>
            {
                Invitation = rooms.Code;
                Changed?.Invoke();
            }, joiningByCode);
        }

        private bool StartOverRelay(bool asHost, RelayServerData relay)
        {
            if (_internet.Migrating)
            {
                // Invalidate a pending retry against the old Relay allocation.
                _attempt++;
                _dialing = false;
                link.Stop();
                if (!_wasInMatch) _token = "";
            }
            if (!asHost) return link.StartClient(relay);
            if (_wasInMatch)
            {
                byte[] save = _internet.TakeMigration();
                if (save == null || save.Length < 2) return false;
                RoomHost restored = RoomHost.Migrate(save, Content(), this, () => new SecureRandomSource(), _token);
                if (!match.IsRunning || restored.MatchVersion != match.State.Version) return false;
                if (!link.StartServer(relay)) return false;
                Occupy(restored, _token);
                return true;
            }
            if (!link.StartServer(relay)) return false;
            if (OccupySaved()) return true;
            Occupy(new RoomHost(Content(), this, BoardSession.RandomSeed(), () => new SecureRandomSource()), "");
            return true;
        }

        /// <summary>Continues on the main thread. Service errors end as a message instead of an unobserved exception.</summary>
        private async void Await(Func<Task> start, Action done, bool joiningByCode = false)
        {
            int attempt = _attempt;
            try
            {
                await start();
                if (attempt == _attempt) done();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Hexoria] Internet service: " + e.Message);
                if (attempt != _attempt) return;
                var error = e is SessionException sessionError ? sessionError.Error : SessionError.Unknown;
                if (Status == OnlineStatus.Reconnecting)
                {
                    if (error == SessionError.SessionDeleted || error == SessionError.SessionNotFound)
                        GoOffline("The online room has closed.");
                    else
                    {
                        OnLost();
                        if (error == SessionError.RateLimitExceeded) _retryAt = Time.realtimeSinceStartup + 10f;
                    }
                    return;
                }
                GoOffline(InternetFailure(error, joiningByCode));
            }
        }

        private static string InternetFailure(SessionError error, bool joiningByCode)
        {
            switch (error)
            {
                case SessionError.RateLimitExceeded: return "Too many attempts. Wait a moment and try again.";
                case SessionError.NotAuthorized: return "Online sign-in failed. Try again.";
                case SessionError.SessionDeleted: return "The online room has closed.";
                case SessionError.SessionNotFound when joiningByCode:
                case SessionError.InvalidParameter when joiningByCode:
                case SessionError.InvalidSessionIdentifier when joiningByCode:
                    return "Room not found. Ask the host for the current code.";
                case SessionError.NetworkSetupFailed:
                case SessionError.NetworkManagerStartFailed:
                case SessionError.AllocationNotFound:
                    return "Could not connect to the online room. Check your connection and try again.";
                default: return joiningByCode
                    ? "Could not join. Check the code and ask if the room is still open."
                    : "Online play is unavailable. Check your connection and try again.";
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
            _connectDeadline = Time.realtimeSinceStartup + ConnectTimeout;
            Changed?.Invoke();
        }

        private bool Listen(ushort first, int attempts = PortsToTry)
        {
            for (int i = 0; i < attempts; i++)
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
            if (_internet == null) _host.SaveChanged += save => Store.WriteMatch(save, _port);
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

        public void ResumeSaved(bool relay, string directAddress = null)
        {
            if (Status != OnlineStatus.Offline || (!relay && !NativeNetworkingAvailable)) return;
            try
            {
                var data = Store.ReadPaused(out bool recovered) ?? throw new InvalidDataException();
                _pendingRoom = RoomHost.Reopen(data, Content(), this, () => new SecureRandomSource(), out _pendingOwner);
                RecoveredSave = recovered;
            }
            catch (InvalidDataException)
            {
                Message = "The saved match cannot be continued.";
                Changed?.Invoke();
                return;
            }
            RestoringSeats = true;
            if (relay) OpenInternetRoom(Store.PlayerName);
            else if (directAddress == null) OpenAutomaticRoom(Store.PlayerName);
            else OpenDirectRoom(Store.PlayerName, directAddress);
        }

        private bool OccupySaved()
        {
            if (_pendingRoom == null) return false;
            var restored = _pendingRoom;
            _pendingRoom = null;
            _fromSave = true;
            Occupy(restored, _pendingOwner);
            _pendingOwner = null;
            return true;
        }

        public string SeatCode(int id)
        {
            string key = _host?.SeatInvitation(id);
            return string.IsNullOrEmpty(key) || Invitation.Length == 0 ? "" : $"HR-{key}.{Invitation}";
        }

        public async void SaveAndClose()
        {
            if (!IsHost || Status != OnlineStatus.InMatch || _transferring) return;
            if (!Store.SavePaused(_host.MigrationSave()))
            {
                Message = "Could not save. The match is still running.";
                Changed?.Invoke();
                return;
            }
            var host = _host;
            if (_internet == null) Store.WriteMatch(null, 0);
            Saving = _transferring = true;
            Changed?.Invoke();
            host.Close(RejectReason.Saved);
            // Give the reliable close messages time to reach the guests before leaving Relay.
            await Awaitable.WaitForSecondsAsync(1f);
            if (_host == host) GoOffline("Match saved. Resume it from Multiplayer.");
        }

        /// <summary>
        /// A LAN host saves locally. A Relay host hands the running match to the remaining players.
        /// </summary>
        public void Leave()
        {
            if (Status == OnlineStatus.Offline || _transferring) return;
            if (CanTransfer)
            {
                TransferAndLeave(_internet);
                return;
            }
            if (IsHost) _host.Close();
            else _client?.SayGoodbye();
            GoOffline("");
        }

        private async void TransferAndLeave(InternetRooms rooms)
        {
            _transferring = true;
            Changed?.Invoke();
            try
            {
                _pendingTransfer.Clear();
                foreach (ulong id in _host.ConnectedMembers)
                    if (id != OwnConnection) _pendingTransfer.Add(id);
                var final = rooms.Protect(new byte[] { 254, ++_transferId }, _host.MigrationSave());
                if (_pendingTransfer.Count == 0) throw new IOException("No connected successor.");
                foreach (ulong id in _pendingTransfer) link.Send(id, final);
                float deadline = Time.realtimeSinceStartup + 6f;
                while (_internet == rooms && _pendingTransfer.Count > 0)
                {
                    if (Time.realtimeSinceStartup >= deadline) throw new TimeoutException();
                    await Awaitable.NextFrameAsync();
                }
                if (_internet == rooms) GoOffline(""); // LeaveAsync elects the successor. Do not send RoomClosed.
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Hexoria] Host transfer: " + e.Message);
                if (_internet != rooms) return;
                _transferring = false;
                Message = "Could not save the match for the next host. Try again.";
                Changed?.Invoke();
            }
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
            RestoringSeats = false;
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
            if (update.State.Phase == MatchPhase.Finished)
            {
                if (!IsHost && Store.ReadSeat()?.Token == _token) Store.WriteSeat(null);
                if (IsHost && _fromSave) { Store.ClearPaused(); _fromSave = false; }
            }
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

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public void InterruptGuestLink()
        {
            if (IsHost || _internet == null || Status != OnlineStatus.InMatch) throw new InvalidOperationException();
            link.Stop();
            OnLost();
        }
#endif

        private void OnLost()
        {
            _dialing = false;
            // Both peers can shut down once the final state has arrived. There is nothing to resume.
            if (Status == OnlineStatus.InMatch && match.IsRunning && match.State.Phase == MatchPhase.Finished)
            {
                GoOffline(IsHost ? "" : "The host closed the room.");
                return;
            }
            if (IsHost)
            {
                GoOffline("The network connection of this room failed." + (KeepsSeats && _wasInMatch && CanResume ? " You can resume the match." : ""));
                return;
            }
            switch (Status)
            {
                case OnlineStatus.Connecting:
                    GoOffline(KeepsSeats ? "There is no answer. Check the address and that the room is open."
                        : "Could not connect to the online room. Check your connection and try again.");
                    break;
                case OnlineStatus.InRoom:
                case OnlineStatus.InMatch:
                    // A place in the waiting room is not kept, so there is nothing to claim.
                    if (!_wasInMatch) _token = "";
                    Status = OnlineStatus.Reconnecting;
                    _giveUpAt = Time.realtimeSinceStartup + giveUpSeconds;
                    // Give Lobby time to elect a successor and publish its new Relay endpoint.
                    _retryAt = Time.realtimeSinceStartup + (_internet != null && _wasInMatch ? 2f : 0.5f);
                    Changed?.Invoke();
                    break;
                case OnlineStatus.Reconnecting:
                    _retryAt = Time.realtimeSinceStartup + retrySeconds;
                    break;
            }
        }

        private void OnRejected(RejectReason reason)
        {
            if (reason == RejectReason.Saved)
            {
                if (Store.ReadSeat()?.Token == _token) Store.WriteSeat(null);
                GoOffline("The host saved the match. Wait for a new seat invitation.");
                return;
            }
            if (RestoringSeats && reason == RejectReason.SeatGone)
            {
                GoOffline("Invalid seat invitation. Ask the host for a new one.");
                return;
            }
            if (reason == RejectReason.SeatGone && Store.ReadSeat()?.Token == _token) Store.WriteSeat(null);
            GoOffline(reason == RejectReason.RoomClosed && !KeepsSeats ? "The online room has closed." : Describe(reason));
        }

        private static string Describe(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.OtherVersion: return "The host has another version of the game.";
                case RejectReason.InvalidInvite: return "This room requires its current direct code.";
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
            _pendingRoom = null;
            _pendingOwner = null;
            RecoveredSave = Saving = RestoringSeats = _fromSave = false;
            StopMapping();
            _attempt++;
            Status = OnlineStatus.Offline;
            Message = message;
            _host = null;
            _client = null;
            _dial = null;
            _dialing = false;
            _wasInMatch = false;
            _transferring = false;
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
            if (_transferring)
            {
                if (message.Length == 2 && message[0] == 253 && message[1] == _transferId)
                    _pendingTransfer.Remove(sender);
                return;
            }
            if (IsHost) _host.Receive(sender, message);
            else Read(message);
        }

        private void Read(byte[] message)
        {
            try
            {
                if (!IsHost && _internet != null)
                {
                    message = _internet.Unwrap(message);
                    if (message.Length == 2 && message[0] == 254)
                    {
                        link.SendToHost(new byte[] { 253, message[1] });
                        return;
                    }
                }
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
            else
            {
                if (_internet != null && RoomHost.CarriesState(message))
                    message = _internet.Protect(message, _host.MigrationSave());
                link.Send(connection, message);
            }
        }

        void IRoomLink.Close(ulong connection)
        {
            if (connection != OwnConnection) link.Close(connection);
        }

        private void Update()
        {
            if (_transferring) return;
            _host?.Tick(Mathf.Min(Time.unscaledDeltaTime, 1f));
            while (_ownMail.Count > 0) Read(_ownMail.Dequeue());
            if (Status == OnlineStatus.Connecting && Time.realtimeSinceStartup >= _connectDeadline)
                GoOffline("Connection timed out. Check your connection and try again.");
            if (Status != OnlineStatus.Reconnecting) return;
            if (Time.realtimeSinceStartup > _giveUpAt) GoOffline("The host cannot be reached.");
            else if (!_dialing && _dial != null && !link.IsActive && _internet?.Migrating != true && Time.realtimeSinceStartup >= _retryAt) Dial();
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

    // Self-contained IPv4 endpoint, random room secret and a two-byte typo check.
    // Anyone with the invitation can read the address. It is not an encrypted tunnel.
    internal static class DirectInvite
    {
        public static string Create(string ip, ushort port)
        {
            var data = new byte[18];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(data);
            IPAddress.Parse(ip).GetAddressBytes().CopyTo(data, 0);
            data[4] = (byte)(port >> 8);
            data[5] = (byte)port;
            using var sha = SHA256.Create();
            Array.Copy(sha.ComputeHash(data, 0, 16), 0, data, 16, 2);
            return "HX-" + Convert.ToBase64String(data).Replace('+', '-').Replace('/', '_');
        }

        public static bool TryRead(string code, out string address)
        {
            address = "";
            if (code.Length != 27 || !code.StartsWith("HX-", StringComparison.Ordinal)) return false;
            byte[] data;
            try { data = Convert.FromBase64String(code.Substring(3).Replace('-', '+').Replace('_', '/')); }
            catch (FormatException) { return false; }
            if (data.Length != 18 || data[0] is 0 or >= 224) return false;
            using var sha = SHA256.Create();
            byte[] check = sha.ComputeHash(data, 0, 16);
            int port = data[4] * 256 + data[5];
            if (check[0] != data[16] || check[1] != data[17] || port == 0) return false;
            address = $"{data[0]}.{data[1]}.{data[2]}.{data[3]}:{port}";
            return true;
        }
    }
}
