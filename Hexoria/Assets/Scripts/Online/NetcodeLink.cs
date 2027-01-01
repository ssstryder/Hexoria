using System;
using System.Collections;
using Hexoria.Core.Online;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using UnityEngine;

namespace Hexoria.Online
{
    /// <summary>
    /// Carries room messages over Netcode for GameObjects. It knows bytes and connections, nothing about rooms or matches.
    /// Matches use targeted messages instead of replicated objects because every player must receive a different, filtered copy.
    /// A new NetworkManager is made for each connection, so nothing is left over from the previous one.
    /// </summary>
    public sealed class NetcodeLink : MonoBehaviour
    {
        private const string Channel = "hexoria.room";
        private const int ConnectAttempts = 8, AttemptMilliseconds = 500, SilenceMilliseconds = 10000;

        /// <summary>Time for the last message, usually the reason, to arrive before a connection is cut.</summary>
        private const float ClosingSeconds = 0.5f;

        private NetworkManager _network;
        private UnityTransport _transport;

        public event Action<ulong> GuestConnected;
        public event Action<ulong> GuestLost;

        /// <summary>This client reached the host.</summary>
        public event Action Connected;

        /// <summary>This client never reached the host or lost it, or the network of this host failed. Not raised after <see cref="Stop"/>.</summary>
        public event Action Lost;

        /// <summary>From a guest, or from the host with number 0.</summary>
        public event Action<ulong, byte[]> Received;

        public bool IsActive => _network;

        public bool StartServer(string listenAddress, ushort port)
        {
            if (!OnlineSession.NativeNetworkingAvailable) return false;
            Create();
            _transport.SetConnectionData(true, listenAddress, port, listenAddress);
            return StartServer();
        }

        public bool StartServer(RelayServerData relay)
        {
            CreateRelay(relay);
            return StartServer();
        }

        public bool StartClient(string address, ushort port)
        {
            if (!OnlineSession.NativeNetworkingAvailable) return false;
            Create();
            _transport.SetConnectionData(true, address, port);
            return StartClient();
        }

        public bool StartClient(RelayServerData relay)
        {
            CreateRelay(relay);
            return StartClient();
        }

        private void CreateRelay(RelayServerData relay)
        {
            // Both the Relay allocation and the driver must select WebSockets in the browser.
            if (!OnlineSession.NativeNetworkingAvailable && (relay.IsWebSocket == 0 || relay.IsSecure == 0))
                throw new InvalidOperationException("Web players require a secure WebSocket Relay connection.");
            Create();
            _transport.UseWebSockets = relay.IsWebSocket != 0;
            _transport.SetRelayServerData(relay);
        }

        private void Create()
        {
            Stop();
            var go = new GameObject("Network");
            go.SetActive(false); // configure before the components wake up
            // The manager comes first so that it is also destroyed first: it still needs the transport to say goodbye.
            _network = go.AddComponent<NetworkManager>();
            _transport = go.AddComponent<UnityTransport>();
            _transport.ConnectTimeoutMS = AttemptMilliseconds;
            _transport.MaxConnectAttempts = ConnectAttempts;
            _transport.DisconnectTimeoutMS = SilenceMilliseconds;
            _network.LogLevel = LogLevel.Error;
            _network.NetworkConfig = new NetworkConfig { NetworkTransport = _transport, EnableSceneManagement = false, ConnectionApproval = false };
            go.SetActive(true);
        }

        private bool StartServer()
        {
            NetworkManager network = _network;
            network.OnClientConnectedCallback += id => { if (network == _network) GuestConnected?.Invoke(id); };
            network.OnClientDisconnectCallback += id => { if (network == _network) GuestLost?.Invoke(id); };
            network.OnServerStopped += _ => Fail(network);
            if (network.StartServer())
            {
                Listen(network);
                return true;
            }
            Stop();
            return false;
        }

        private bool StartClient()
        {
            NetworkManager network = _network;
            network.OnClientConnectedCallback += id => { if (network == _network && id == network.LocalClientId) Connected?.Invoke(); };
            network.OnClientStopped += _ => Fail(network);
            if (network.StartClient())
            {
                Listen(network);
                return true;
            }
            Stop();
            return false;
        }

        private void Fail(NetworkManager network)
        {
            if (network != _network) return;
            Stop();
            Lost?.Invoke();
        }

        private void Listen(NetworkManager network) => network.CustomMessagingManager.RegisterNamedMessageHandler(Channel, (sender, reader) =>
        {
            if (network != _network) return;
            // The room refuses anything longer, so there is no reason to copy more of it.
            int size = reader.Length - reader.Position;
            if (network.IsServer) size = Math.Min(size, RoomHost.LongestMessage + 1);
            var message = new byte[size];
            reader.ReadBytesSafe(ref message, size);
            Received?.Invoke(sender, message);
        });

        public void SendToHost(byte[] message) => Send(NetworkManager.ServerClientId, message);

        public void Send(ulong to, byte[] message)
        {
            if (!_network || !_network.IsListening || _network.CustomMessagingManager == null) return;
            if (_network.IsServer ? !_network.ConnectedClients.ContainsKey(to) : !_network.IsConnectedClient) return;
            using (var writer = new FastBufferWriter(message.Length, Allocator.Temp))
            {
                writer.WriteBytesSafe(message);
                _network.CustomMessagingManager.SendNamedMessage(Channel, to, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        public void Close(ulong guest)
        {
            if (_network) StartCoroutine(CloseSoon(_network, guest));
        }

        private IEnumerator CloseSoon(NetworkManager network, ulong guest)
        {
            yield return new WaitForSecondsRealtime(ClosingSeconds);
            if (network && network == _network && network.ConnectedClients.ContainsKey(guest)) network.DisconnectClient(guest);
        }

        /// <summary>Ends the connection after what was already sent. Raises nothing.</summary>
        public void Stop()
        {
            if (!_network) return;
            NetworkManager network = _network;
            _network = null;
            _transport = null;
            if (network.IsListening) network.Shutdown();
            Destroy(network.gameObject, ClosingSeconds);
        }

        private void OnDestroy()
        {
            if (_network) Destroy(_network.gameObject);
        }
    }
}
