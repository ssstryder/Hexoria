using System;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Hexoria.Online
{
    /// <summary>
    /// Finds rooms over the internet with Unity Multiplayer Services: a session gives the room a code and a relay carries the
    /// traffic, so nobody opens a port. The room itself runs exactly as on a local network. Needs a linked Unity Cloud project;
    /// without one, <see cref="IsAvailable"/> is false and the interface offers no internet rooms.
    /// </summary>
    internal sealed class InternetRooms : INetworkHandler
    {
        private const int MaxPlayers = Core.Match.MatchEngine.MaxPlayers;
        private static readonly TimeSpan QuickSearch = TimeSpan.FromSeconds(8);

        private readonly Func<bool, RelayServerData, bool> _start;
        private readonly Action _stop;
        // The service refuses a second session of the same type, even when leaving the first one failed.
        private readonly string _type = "hexoria-" + Guid.NewGuid().ToString("N");
        private ISession _session;
        private bool _left;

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
            MultiplayerService.Instance.JoinSessionByCodeAsync(code, new JoinSessionOptions { Type = _type }.WithNetworkHandler(this)));

        /// <summary>Joins any open room, or opens one when there is none.</summary>
        public Task QuickMatchAsync() => EnterAsync(() => MultiplayerService.Instance.MatchmakeSessionAsync(
            new QuickJoinOptions { CreateSession = true, Timeout = QuickSearch }, Options(false)));

        public Task ReconnectAsync()
        {
            string id = _session?.Id ?? throw new InvalidOperationException("There is no session to return to.");
            return EnterAsync(() => MultiplayerService.Instance.ReconnectToSessionAsync(id,
                new ReconnectSessionOptions { Type = _type }.WithNetworkHandler(this)));
        }

        /// <summary>A player who cancels while the service is still searching must not stay in what it finds.</summary>
        private async Task EnterAsync(Func<Task<ISession>> enter)
        {
            await SignInAsync();
            if (_left) return;
            ISession session = await enter();
            if (_left) await session.LeaveAsync();
            else _session = session;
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
            ISession session = _session;
            _session = null;
            if (session != null) await session.LeaveAsync();
        }

        private static async Task SignInAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        private SessionOptions Options(bool isPrivate) =>
            new SessionOptions { Type = _type, MaxPlayers = MaxPlayers, IsPrivate = isPrivate }.WithRelayNetwork().WithNetworkHandler(this);

        Task INetworkHandler.StartAsync(NetworkConfiguration configuration)
        {
            bool host = configuration.Role != NetworkRole.Client;
            if (!_start(host, configuration.RelayServerData)) throw new InvalidOperationException("The connection could not be opened.");
            return Task.CompletedTask;
        }

        Task INetworkHandler.StopAsync()
        {
            _stop();
            return Task.CompletedTask;
        }
    }
}
