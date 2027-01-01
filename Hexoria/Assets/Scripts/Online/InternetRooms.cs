using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Hexoria.Online
{
    /// <summary>
    /// Finds rooms over the internet with Unity Multiplayer Services: a session gives the room a code and a relay carries the
    /// traffic, so nobody opens a port. The room itself runs exactly as on a local network. Needs a linked Unity Cloud project;
    /// without one, <see cref="IsAvailable"/> is false and the interface offers no internet rooms.
    /// </summary>
    internal sealed class InternetRooms : INetworkHandler, IMigrationDataHandler
    {
        private const int MaxPlayers = Core.Match.MatchEngine.MaxPlayers;
        private static readonly TimeSpan QuickSearch = TimeSpan.FromSeconds(8);

        private readonly Func<bool, RelayServerData, bool> _start;
        private readonly Action _stop;
        // The service refuses a second session of the same type, even when leaving the first one failed.
        private readonly string _type = "hexoria-" + Guid.NewGuid().ToString("N");
        private ISession _session;
        private bool _left;
        private const string KeyName = "hexoriaRecovery";
        private readonly byte[] _creationKey = NewKey();
        private byte[] _sealed;
        private static readonly TimeSpan NetworkOnly = TimeSpan.FromDays(1);
        private static readonly TimeSpan TransferTimeout = TimeSpan.FromSeconds(2);
        public event Action MigrationFailed;
        public bool Migrating { get; private set; }
        public bool HasPeers => _session != null && _session.PlayerCount > 1;

        /// <param name="start">Opens the connection. True means as the host.</param>
        public InternetRooms(Func<bool, RelayServerData, bool> start, Action stop)
        {
            _start = start;
            _stop = stop;
        }

        public static bool IsAvailable => !string.IsNullOrEmpty(Application.cloudProjectId);
        public string Code => _session?.Code ?? "";

        public Task CreateAsync() => EnterAsync(async () => await MultiplayerService.Instance.CreateSessionAsync(Options(true)));

        public Task JoinAsync(string code) => EnterAsync(() =>
            MultiplayerService.Instance.JoinSessionByCodeAsync(code, new JoinSessionOptions { Type = _type }
                // Select the local protocol even when the host uses a different transport.
                .WithNetworkOptions(new NetworkOptions { RelayProtocol = RelayProtocol.Default })
                .WithNetworkHandler(this).WithHostMigration(this, NetworkOnly, TransferTimeout)));

        public bool Quick { get; private set; }

        public Task QuickMatchAsync(ulong fingerprint)
        {
            Quick = true;
            string pool = $"hexoria-{Application.version}-{fingerprint:x16}";
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hexoriaQuickPool");
            if (at >= 0 && at + 1 < args.Length) pool += "-test-" + args[at + 1];
#endif
            var options = Options(false);
            options.SessionProperties["hexoriaPool"] = new SessionProperty(pool, VisibilityPropertyOptions.Public, PropertyIndex.String1);
            var search = new QuickJoinOptions
            {
                CreateSession = true, Timeout = QuickSearch,
                Filters =
                {
                    new FilterOption(FilterField.StringIndex1, pool, FilterOperation.Equal),
                    new FilterOption(FilterField.AvailableSlots, "1", FilterOperation.GreaterOrEqual),
                    new FilterOption(FilterField.IsLocked, "false", FilterOperation.Equal)
                }
            };
            return EnterAsync(() => MultiplayerService.Instance.MatchmakeSessionAsync(search, options));
        }

        // MPS 2.5.1 publishes these fields in its member-only network property.
        // Read it after refreshing so a retry never dials a departed host.
        [Serializable]
        private sealed class RelayRoute
        {
            public string HostId = "";
            public string RelayJoinCode = "";
        }

        private string _expiredCode;
        private int _networkGeneration;

        public async Task ReconnectAsync()
        {
            ISession session = _session ?? throw new InvalidOperationException("There is no session to return to.");
            int generation = _networkGeneration;
            bool Superseded() => _left || Migrating || session.IsHost || generation != _networkGeneration;
            await session.ReconnectAsync();
            if (Superseded()) return;
            await session.RefreshAsync();
            if (Superseded() || !session.Properties.TryGetValue("_session_network", out var property)) return;
            var route = JsonUtility.FromJson<RelayRoute>(property.Value);
            if (route == null || route.HostId != session.Host || string.IsNullOrEmpty(route.RelayJoinCode)
                || route.RelayJoinCode == _expiredCode) return;

            // The lobby subscription and migration handler are still active. Replacing
            // the entire session would register a duplicate subscription on every retry.
            JoinAllocation allocation;
            try { allocation = await RelayService.Instance.JoinAllocationAsync(route.RelayJoinCode); }
            catch (RelayServiceException e) when (e.Reason == RelayExceptionReason.JoinCodeNotFound ||
                e.Reason == RelayExceptionReason.AllocationNotFound || e.Reason == RelayExceptionReason.EntityNotFound)
            {
                if (!Superseded()) _expiredCode = route.RelayJoinCode;
                return;
            }
            if (Superseded() || route.HostId != session.Host) return;
            session.CurrentPlayer.SetAllocationId(allocation.AllocationId.ToString());
            await session.SaveCurrentPlayerDataAsync();
            if (!Superseded() && route.HostId == session.Host)
                _start(false, allocation.ToRelayServerData(RelayProtocol.Default));
        }

        /// <summary>A player who cancels while the service is still searching must not stay in what it finds.</summary>
        private async Task EnterAsync(Func<Task<ISession>> enter)
        {
            await SignInAsync();
            if (_left) return;
            ISession session = await enter();
            if (_left) await session.LeaveAsync();
            else
            {
                Unsubscribe();
                _session = session;
                session.Network.MigrationFailed += OnMigrationFailed;
                session.Network.StateChanged += OnNetworkState;
            }
        }

        private void Unsubscribe()
        {
            if (_session == null) return;
            _session.Network.MigrationFailed -= OnMigrationFailed;
            _session.Network.StateChanged -= OnNetworkState;
        }

        private void OnNetworkState(NetworkState state)
        {
            if (state == NetworkState.Migrating) Migrating = true;
            if (state == NetworkState.Started) Migrating = false;
        }

        private void OnMigrationFailed(SessionError error)
        {
            if (!_left) MigrationFailed?.Invoke();
        }

        // Unity elects the host and replaces the Relay allocation. Its separate blob store
        // isn't authoritative: an older upload must never replace a move already displayed.
        byte[] IMigrationDataHandler.Generate() => new byte[] { 0 };
        void IMigrationDataHandler.Apply(byte[] data) { }

        private static byte[] NewKey()
        {
            var bytes = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            return bytes;
        }

        private byte[] HostKey()
        {
            if (_session == null || !_session.IsHost ||
                !_session.Properties.TryGetValue(KeyName, out var property) ||
                property.Visibility != VisibilityPropertyOptions.Private)
                throw new InvalidOperationException("Missing private host key.");
            var key = Convert.FromBase64String(property.Value);
            if (key.Length != 64) throw new InvalidDataException();
            return key;
        }

        // The encrypted save travels in the same reliable packet as the filtered view.
        // Only the elected host can retrieve the two independent keys from the lobby.
        public byte[] Protect(byte[] view, byte[] save)
        {
            if (save == null) return view;
            var keys = HostKey();
            using var aes = Aes.Create();
            aes.Key = keys[..32];
            using var encrypt = aes.CreateEncryptor();
            var cipher = encrypt.TransformFinalBlock(save, 0, save.Length);
            using var mac = new HMACSHA256(keys[32..]);
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write((byte)255);
            writer.Write(16 + cipher.Length + 32);
            writer.Write(aes.IV);
            writer.Write(cipher);
            writer.Write(mac.ComputeHash(stream.GetBuffer(), 5, 16 + cipher.Length));
            writer.Write(view);
            return stream.ToArray();
        }

        public byte[] Unwrap(byte[] packet)
        {
            if (packet.Length == 0 || packet[0] != 255) return packet;
            if (packet.Length < 5) throw new InvalidDataException();
            int size = BitConverter.ToInt32(packet, 1);
            if (size < 64 || size % 16 != 0 || size >= packet.Length - 5) throw new InvalidDataException();
            _sealed = packet[5..(5 + size)];
            return packet[(5 + size)..];
        }

        public byte[] TakeMigration()
        {
            if (_sealed == null) return null;
            var keys = HostKey();
            using var mac = new HMACSHA256(keys[32..]);
            var expected = mac.ComputeHash(_sealed, 0, _sealed.Length - 32);
            if (!CryptographicOperations.FixedTimeEquals(expected, _sealed[^32..])) throw new InvalidDataException();
            using var aes = Aes.Create();
            aes.Key = keys[..32];
            aes.IV = _sealed[..16];
            using var decrypt = aes.CreateDecryptor();
            return decrypt.TransformFinalBlock(_sealed, 16, _sealed.Length - 48);
        }

        /// <summary>A running match takes no strangers, so it should not be found.</summary>
        public async Task SetOpenAsync(bool open)
        {
            if (_session == null || !_session.IsHost) return;
            IHostSession host = _session.AsHost();
            if (host.IsLocked == !open) return;
            host.IsLocked = !open;
            await host.SavePropertiesAsync();
        }

        public async Task LeaveAsync()
        {
            _left = true;
            _sealed = null;
            ISession session = _session;
            Unsubscribe();
            _session = null;
            if (session != null) await session.LeaveAsync();
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                string[] args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-hexoriaProfile");
                if (at >= 0 && at + 1 < args.Length) options.SetProfile(args[at + 1]);
#endif
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private SessionOptions Options(bool isPrivate) =>
            new SessionOptions { Type = _type, MaxPlayers = MaxPlayers, IsPrivate = isPrivate,
                SessionProperties = { [KeyName] = new SessionProperty(Convert.ToBase64String(_creationKey), VisibilityPropertyOptions.Private) } }
                .WithRelayNetwork().WithNetworkHandler(this).WithHostMigration(this, NetworkOnly, TransferTimeout);

        async Task INetworkHandler.StartAsync(NetworkConfiguration configuration)
        {
            _networkGeneration++;
            _expiredCode = null;
            bool host = configuration.Role != NetworkRole.Client;
            if (host && _session != null && _sealed != null)
            {
                for (int i = 0; i < 3 && !_session.Properties.ContainsKey(KeyName); i++)
                {
                    if (i > 0) await Awaitable.WaitForSecondsAsync(1f);
                    await _session.RefreshAsync();
                }
            }
            if (!_start(host, configuration.RelayServerData)) throw new InvalidOperationException("The connection could not be opened.");
        }

        Task INetworkHandler.StopAsync()
        {
            _stop();
            return Task.CompletedTask;
        }
    }
}
