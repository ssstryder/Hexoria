using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace Hexoria.Online
{
    // One short-lived UDP lease. Never follow URLs from arbitrary devices on the LAN.
    internal sealed class DirectGateway
    {
        private readonly HttpClient _http;
        private readonly IPAddress _gateway, _local;
        private readonly ushort _port;
        private readonly string _tag = "Hexoria-" + Guid.NewGuid().ToString("N").Substring(0, 12);
        private Uri _control;
        private string _service;

        internal DirectGateway(HttpClient http, IPAddress gateway, IPAddress local, ushort port)
        {
            _http = http;
            _gateway = gateway;
            _local = local;
            _port = port;
        }

        public static async Task Run(ushort port, TaskCompletionSource<string> ready, CancellationToken stop)
        {
            try
            {
                // UDP Connect only selects an outbound interface. No datagram is sent.
                using var route = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                route.Connect(IPAddress.Parse("192.0.2.1"), 9);
                IPAddress local = ((IPEndPoint)route.LocalEndPoint).Address;
                if (Public(local)) { ready.TrySetResult(local.ToString()); return; }
                var adapter = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up)
                    .Select(n => n.GetIPProperties()).First(n => n.UnicastAddresses.Any(u => u.Address.Equals(local)));
                var gateway = adapter.GatewayAddresses.Select(g => g.Address)
                    .First(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any) && !IPAddress.IsLoopback(a));
                using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
                    { Timeout = TimeSpan.FromSeconds(3), MaxResponseContentBufferSize = 131072 };
                var lease = new DirectGateway(http, gateway, local, port);
                await lease.Maintain(lease.Discover(stop), ready, stop);
            }
            catch (Exception e)
            {
                ready.TrySetException(e);
                throw;
            }
        }

        internal static bool Public(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            if (b.Length != 4 || b[0] is 0 or 10 or 127 or >= 224) return false;
            return !(b[0] == 100 && b[1] >= 64 && b[1] <= 127 ||
                b[0] == 169 && b[1] == 254 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 ||
                b[0] == 192 && (b[1] == 168 || b[1] == 0 || b[1] == 88 && b[2] == 99) ||
                b[0] == 198 && (b[1] == 18 || b[1] == 19 || b[1] == 51 && b[2] == 100) ||
                b[0] == 203 && b[1] == 0 && b[2] == 113);
        }

        private bool Allowed(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == "http" && uri.UserInfo.Length == 0 &&
            uri.Host == _gateway.ToString() && uri.Port > 0;

        private Uri Discover(CancellationToken stop)
        {
            using var udp = new UdpClient(new IPEndPoint(_local, 0));
            udp.Client.ReceiveTimeout = 350;
            udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
            var destination = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            foreach (string target in new[] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "upnp:rootdevice" })
            {
                var query = Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\n" +
                    "MAN: \"ssdp:discover\"\r\nMX: 1\r\nST: " + target + "\r\n\r\n");
                udp.Send(query, query.Length, destination);
                var timer = System.Diagnostics.Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 1500)
                {
                    stop.ThrowIfCancellationRequested();
                    IPEndPoint sender = null;
                    byte[] data;
                    try { data = udp.Receive(ref sender); }
                    catch (SocketException e) when (e.SocketErrorCode == SocketError.TimedOut || e.SocketErrorCode == SocketError.WouldBlock) { continue; }
                    if (!sender.Address.Equals(_gateway) || data.Length > 8192) continue;
                    foreach (string line in Encoding.ASCII.GetString(data).Split('\n'))
                        if (line.StartsWith("location:", StringComparison.OrdinalIgnoreCase) &&
                            Uri.TryCreate(line.Substring(9).Trim(), UriKind.Absolute, out var uri) && Allowed(uri)) return uri;
                }
            }
            throw new IOException("No UPnP gateway.");
        }

        internal async Task Maintain(Uri location, TaskCompletionSource<string> ready, CancellationToken stop)
        {
            if (!Allowed(location)) throw new InvalidDataException();
            using var request = new HttpRequestMessage(HttpMethod.Get, location);
            var description = await Read(request, stop);
            foreach (var service in description.Descendants().Where(x => x.Name.LocalName == "service"))
            {
                string type = service.Elements().FirstOrDefault(x => x.Name.LocalName == "serviceType")?.Value.Trim();
                if (type != "urn:schemas-upnp-org:service:WANIPConnection:1" &&
                    type != "urn:schemas-upnp-org:service:WANIPConnection:2" &&
                    type != "urn:schemas-upnp-org:service:WANPPPConnection:1") continue;
                string url = service.Elements().FirstOrDefault(x => x.Name.LocalName == "controlURL")?.Value.Trim();
                if (string.IsNullOrEmpty(url) || !Uri.TryCreate(location, url, out var endpoint) || !Allowed(endpoint)) continue;
                _control = endpoint;
                _service = type;
                break;
            }
            if (_control == null) throw new IOException("No WAN service.");
            var external = await Call("GetExternalIPAddress", "", stop);
            if (!IPAddress.TryParse(Value(external, "NewExternalIPAddress"), out var ip) || !Public(ip))
                throw new IOException("No public IPv4.");
            bool added = false;
            try
            {
                if (await Entry(stop) != null) throw new IOException("Port already in use.");
                while (true)
                {
                    stop.ThrowIfCancellationRequested();
                    var fields = Selector + $"<NewInternalPort>{_port}</NewInternalPort><NewInternalClient>{_local}</NewInternalClient>" +
                        $"<NewEnabled>1</NewEnabled><NewPortMappingDescription>{_tag}</NewPortMappingDescription><NewLeaseDuration>300</NewLeaseDuration>";
                    await Call("AddPortMapping", fields, stop);
                    added = true;
                    var check = await Entry(stop);
                    if (!Owns(check) || Value(check, "NewEnabled") is not ("1" or "true") ||
                        !int.TryParse(Value(check, "NewLeaseDuration"), out int seconds) || seconds < 10 || seconds > 300)
                        throw new IOException("Temporary mapping not confirmed.");
                    ready.TrySetResult(ip.ToString());
                    await Task.Delay(TimeSpan.FromSeconds(seconds / 2), stop);
                    if (!Owns(await Entry(stop))) throw new IOException("Lease lost.");
                    if (Value(await Call("GetExternalIPAddress", "", stop), "NewExternalIPAddress") != ip.ToString())
                        throw new IOException("Public address changed.");
                }
            }
            finally
            {
                if (added && Owns(await Entry(CancellationToken.None)))
                    await Call("DeletePortMapping", Selector, CancellationToken.None);
            }
        }

        private string Selector => $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{_port}</NewExternalPort><NewProtocol>UDP</NewProtocol>";
        private Task<XDocument> Entry(CancellationToken stop) => Call("GetSpecificPortMappingEntry", Selector, stop);
        private static string Value(XDocument xml, string name) => xml?.Descendants().FirstOrDefault(x => x.Name.LocalName == name)?.Value.Trim();
        private bool Owns(XDocument xml) => Value(xml, "NewInternalClient") == _local.ToString() &&
            Value(xml, "NewInternalPort") == _port.ToString() && Value(xml, "NewPortMappingDescription") == _tag;

        private async Task<XDocument> Call(string action, string args, CancellationToken stop)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _control);
            request.Headers.Add("SOAPAction", $"\"{_service}#{action}\"");
            request.Content = new StringContent("<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                $"<u:{action} xmlns:u=\"{_service}\">{args}</u:{action}></s:Body></s:Envelope>", Encoding.UTF8, "text/xml");
            var xml = await Read(request, stop);
            if (action == "GetSpecificPortMappingEntry" && Value(xml, "errorCode") == "714") return null;
            if (Value(xml, action + "Response") == null || Value(xml, "Fault") != null) throw new IOException("Router refused UPnP action.");
            return xml;
        }

        private async Task<XDocument> Read(HttpRequestMessage request, CancellationToken stop)
        {
            using var response = await _http.SendAsync(request, stop);
            if (response.StatusCode != HttpStatusCode.InternalServerError) response.EnsureSuccessStatusCode();
            using var stream = await response.Content.ReadAsStreamAsync();
            using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 131072 });
            return XDocument.Load(reader);
        }
    }
}
