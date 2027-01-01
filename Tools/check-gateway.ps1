# No real network traffic. Run in PowerShell 7.
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath "$PSScriptRoot/../Hexoria/Assets/Scripts/Online/DirectGateway.cs"
Add-Type -TypeDefinition ($source + @'

namespace Hexoria.Online
{
    public sealed class GatewayTest : HttpMessageHandler
    {
        private int adds, deletes;
        private string entry;
        private readonly string mode;
        private GatewayTest(string scenario) { mode = scenario; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken stop)
        {
            if (req.RequestUri.Host != "192.168.1.1") throw new Exception("Off-router request");
            string body;
            var status = HttpStatusCode.OK;
            if (req.Method == HttpMethod.Get)
            {
                string path = mode == "redirect" ? "http://192.168.1.2/other" : "/control";
                body = $"<root><service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>{path}</controlURL></service></root>";
            }
            else
            {
                var action = XDocument.Parse(await req.Content.ReadAsStringAsync()).Descendants().First(x => x.Name.LocalName == "Body").Elements().Single();
                var name = action.Name.LocalName;
                string data = "";
                if (name == "GetExternalIPAddress")
                    data = "<NewExternalIPAddress>" + (mode == "cgnat" ? "100.72.1.3" : "8.8.8.8") + "</NewExternalIPAddress>";
                else if (name == "GetSpecificPortMappingEntry")
                {
                    if (mode == "busy") data = "<NewInternalClient>192.168.1.6</NewInternalClient>";
                    else if (entry == null) { status = HttpStatusCode.InternalServerError; data = "<errorCode>714</errorCode>"; }
                    else data = entry;
                }
                else if (name == "AddPortMapping")
                {
                    if (action.Element("NewProtocol").Value != "UDP" || action.Element("NewExternalPort").Value != "7777"
                        || action.Element("NewLeaseDuration").Value != "300") throw new Exception("Incorrect mapping");
                    adds++;
                    entry = string.Concat(action.Elements().Select(e => e.ToString())).Replace(">300<", mode == "permanent" ? ">0<" : ">10<");
                }
                else if (name == "DeletePortMapping") deletes++;
                else throw new Exception(name);
                body = $"<root><{name}Response>{data}</{name}Response></root>";
            }
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }

        public static async Task Run()
        {
            foreach (string mode in new[] { "renew", "replaced", "busy", "cgnat", "redirect", "permanent" })
            {
                var mock = new GatewayTest(mode);
                using var http = new HttpClient(mock);
                using var stop = new CancellationTokenSource(10000);
                var ready = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                var lease = new DirectGateway(http, IPAddress.Parse("192.168.1.1"), IPAddress.Parse("192.168.1.5"), 7777);
                var task = lease.Maintain(new Uri("http://192.168.1.1/device"), ready, stop.Token);
                bool success = mode == "renew" || mode == "replaced";
                if (success)
                {
                    if (await Task.WhenAny(ready.Task, task) != ready.Task || ready.Task.Result != "8.8.8.8") throw new Exception(mode);
                    if (mode == "renew") await Task.Delay(5500);
                    else mock.entry = "<NewInternalClient>192.168.1.9</NewInternalClient>";
                    stop.Cancel();
                }
                try { await task; throw new Exception("Expected stop"); }
                catch (OperationCanceledException) when (success) { }
                catch (IOException) when (!success) { }
                catch (InvalidDataException) when (!success) { }
                if (ready.Task.IsCompleted != success || mock.adds != (mode == "renew" ? 2 : mode == "permanent" || success ? 1 : 0)
                    || mock.deletes != (mode == "renew" || mode == "permanent" ? 1 : 0)) throw new Exception(mode);
                Console.WriteLine("Passed " + mode);
            }
        }
    }
}
'@)
[Hexoria.Online.GatewayTest]::Run().GetAwaiter().GetResult()
