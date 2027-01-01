using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Hexoria.Online.Phones
{
    /// <summary>A file the phones may load. There is no path to the disk behind it: what is not listed does not exist.</summary>
    public readonly struct PhoneFile
    {
        public readonly string Type;
        public readonly byte[] Content;

        public PhoneFile(string type, byte[] content)
        {
            Type = type;
            Content = content;
        }
    }

    /// <summary>A message from a phone. The game answers it on its own thread.</summary>
    public sealed class PhoneRequest
    {
        private readonly ManualResetEventSlim _done = new ManualResetEventSlim();

        internal PhoneRequest(string path, string key, string token, string body)
        {
            Path = path;
            Key = key;
            Token = token;
            Body = body;
        }

        public string Path { get; }

        /// <summary>From the QR code: shows that the phone has seen the screen.</summary>
        public string Key { get; }

        /// <summary>Given to a phone when it takes a seat.</summary>
        public string Token { get; }
        public string Body { get; }

        internal int Status { get; private set; } = 503;
        internal string Text { get; private set; } = "";

        /// <summary>Set when the answer is not a text but a stream of messages.</summary>
        internal PhoneStream Stream { get; private set; }

        public void Answer(int status, string text = "")
        {
            Status = status;
            Text = text;
            _done.Set();
        }

        public void Answer(PhoneStream stream)
        {
            Stream = stream;
            Status = 200;
            _done.Set();
        }

        internal bool Wait(int milliseconds) => _done.Wait(milliseconds);
    }

    /// <summary>
    /// The way back to one phone. It only keeps the latest message, because each one describes everything: a slow phone skips
    /// what is out of date and never makes the game wait.
    /// </summary>
    public sealed class PhoneStream
    {
        private readonly object _gate = new object();
        private string _next;
        private bool _closed;

        public void Send(string message)
        {
            lock (_gate)
            {
                _next = message;
                Monitor.PulseAll(_gate);
            }
        }

        public void Close()
        {
            lock (_gate)
            {
                _closed = true;
                Monitor.PulseAll(_gate);
            }
        }

        /// <summary>False when the stream has ended. The message is null when there was nothing to say for a while.</summary>
        internal bool Take(int milliseconds, out string message)
        {
            lock (_gate)
            {
                if (_next == null && !_closed) Monitor.Wait(_gate, milliseconds);
                message = _next;
                _next = null;
                return message != null || !_closed;
            }
        }
    }

    /// <summary>
    /// A small web server for the phones around the table. It speaks just enough HTTP for one page: listed files, short
    /// messages, and a stream of updates (server-sent events) that browsers reopen by themselves. It knows nothing about the
    /// game; requests wait in <see cref="TryTake"/> until the game answers them.
    /// </summary>
    public sealed class PhoneServer : IDisposable
    {
        private const int MostConnections = 80, MostPerPhone = 24;
        private const int LongestHead = 8192, LongestBody = 512;
        private const int PatienceMilliseconds = 5000, HeartbeatMilliseconds = 5000;

        private readonly IReadOnlyDictionary<string, PhoneFile> _files;
        private readonly ConcurrentQueue<PhoneRequest> _requests = new ConcurrentQueue<PhoneRequest>();
        private readonly Dictionary<TcpClient, IPAddress> _open = new Dictionary<TcpClient, IPAddress>();
        private readonly TcpListener _listener;
        private volatile bool _stopped;

        /// <summary>Throws a <see cref="SocketException"/> when the port is not free.</summary>
        public PhoneServer(IReadOnlyDictionary<string, PhoneFile> files, IPAddress address, int port)
        {
            _files = files;
            _listener = new TcpListener(address, port);
            // Windows would let another program share the port. Elsewhere the same setting keeps a port that was just closed
            // busy for a minute, so a host who closes and opens the room a few times would run out of ports.
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) _listener.ExclusiveAddressUse = true;
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            new Thread(Listen) { IsBackground = true, Name = "Phones" }.Start();
        }

        public int Port { get; }

        public bool TryTake(out PhoneRequest request) => _requests.TryDequeue(out request);

        public void Dispose()
        {
            _stopped = true;
            _listener.Stop();
            lock (_open)
                foreach (TcpClient client in _open.Keys) client.Close();
            while (_requests.TryDequeue(out PhoneRequest request)) request.Answer(503);
        }

        private void Listen()
        {
            while (!_stopped)
            {
                TcpClient client;
                try { client = _listener.AcceptTcpClient(); }
                catch (SocketException) { if (_stopped) return; Thread.Sleep(20); continue; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; }
                if (Admit(client)) new Thread(() => Serve(client)) { IsBackground = true, Name = "Phone" }.Start();
                else client.Close();
            }
        }

        private bool Admit(TcpClient client)
        {
            IPAddress from;
            try { from = ((IPEndPoint)client.Client.RemoteEndPoint).Address; }
            catch (Exception e) when (IsLost(e)) { return false; }
            lock (_open)
            {
                int same = 0;
                foreach (IPAddress other in _open.Values) if (other.Equals(from)) same++;
                // Everyone may sit behind one address in a test on this computer.
                if (_stopped || _open.Count >= MostConnections || same >= MostPerPhone && !IPAddress.IsLoopback(from)) return false;
                _open.Add(client, from);
                return true;
            }
        }

        private void Serve(TcpClient client)
        {
            try
            {
                client.NoDelay = true;
                client.SendTimeout = PatienceMilliseconds;
                NetworkStream stream = client.GetStream();
                if (Read(client, stream, out string method, out string target, out Dictionary<string, string> headers, out string body))
                    Respond(stream, method, target, headers, body);
                else Write(stream, 400, "text/plain", Array.Empty<byte>());
            }
            catch (Exception e) when (IsLost(e)) { } // a phone that goes away needs no answer
            finally
            {
                lock (_open) _open.Remove(client);
                client.Close();
            }
        }

        private static bool IsLost(Exception e) =>
            e is IOException || e is SocketException || e is ObjectDisposedException || e is InvalidOperationException || e is NullReferenceException;

        // --- reading -------------------------------------------------------------------------------------------------

        /// <summary>One request with a limit on its size and on the time it may take.</summary>
        private static bool Read(TcpClient client, NetworkStream stream, out string method, out string target, out Dictionary<string, string> headers, out string body)
        {
            method = target = body = "";
            headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var buffer = new byte[LongestHead + LongestBody];
            int length = 0, head = -1;
            DateTime end = DateTime.UtcNow.AddMilliseconds(PatienceMilliseconds);

            bool More()
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0 || length == buffer.Length) return false;
                client.ReceiveTimeout = left;
                int count = stream.Read(buffer, length, buffer.Length - length);
                length += count;
                return count > 0;
            }

            while (head < 0)
            {
                int from = Math.Max(0, length - 3);
                if (!More()) return false;
                for (int i = from; i + 3 < length && head < 0; i++)
                    if (buffer[i] == '\r' && buffer[i + 1] == '\n' && buffer[i + 2] == '\r' && buffer[i + 3] == '\n') head = i + 4;
            }

            string[] lines = Encoding.ASCII.GetString(buffer, 0, head).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            string[] first = lines.Length > 0 ? lines[0].Split(' ') : Array.Empty<string>();
            if (first.Length != 3) return false;
            method = first[0];
            target = first[1];
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0) headers[lines[i].Substring(0, colon)] = lines[i].Substring(colon + 1).Trim();
            }

            int expected = 0;
            if (headers.TryGetValue("Content-Length", out string size) && (!int.TryParse(size, out expected) || expected < 0 || expected > LongestBody)) return false;
            while (length < head + expected) if (!More()) return false;
            body = Encoding.UTF8.GetString(buffer, head, expected);
            return true;
        }

        private static string Query(string target, string name)
        {
            int mark = target.IndexOf('?');
            if (mark < 0) return "";
            foreach (string part in target.Substring(mark + 1).Split('&'))
                if (part.StartsWith(name + "=", StringComparison.Ordinal)) return Uri.UnescapeDataString(part.Substring(name.Length + 1));
            return "";
        }

        // --- answering -----------------------------------------------------------------------------------------------

        private void Respond(NetworkStream stream, string method, string target, Dictionary<string, string> headers, string body)
        {
            int mark = target.IndexOf('?');
            string path = mark < 0 ? target : target.Substring(0, mark);
            if (method == "GET" && _files.TryGetValue(path, out PhoneFile file))
            {
                Write(stream, 200, file.Type, file.Content);
                return;
            }
            bool listens = method == "GET" && path == "/events";
            if (!listens && method != "POST")
            {
                Write(stream, 404, "text/plain", Array.Empty<byte>());
                return;
            }

            headers.TryGetValue("X-Token", out string token);
            var request = new PhoneRequest(path, Query(target, "k"), listens ? Query(target, "t") : token ?? "", body);
            _requests.Enqueue(request);
            if (_stopped || !request.Wait(PatienceMilliseconds)) Write(stream, 503, "text/plain", Array.Empty<byte>());
            else if (request.Stream != null) Follow(stream, request.Stream);
            else Write(stream, request.Status, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes(request.Text));
        }

        private void Follow(NetworkStream stream, PhoneStream messages)
        {
            Send(stream, "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nretry: 1000\n\n");
            while (!_stopped && messages.Take(HeartbeatMilliseconds, out string message))
                Send(stream, message == null ? ":\n\n" : "data: " + message + "\n\n"); // JSON has no line breaks
        }

        private static void Write(NetworkStream stream, int status, string type, byte[] content)
        {
            string reason = status == 200 ? "OK" : status == 202 ? "Accepted" : status == 400 ? "Bad Request" : status == 403 ? "Forbidden" : status == 404 ? "Not Found"
                : status == 409 ? "Conflict" : "Unavailable";
            bool picture = type.StartsWith("image/", StringComparison.Ordinal) || type.StartsWith("font/", StringComparison.Ordinal);
            // The page may only use what comes from this computer.
            Send(stream, $"HTTP/1.1 {status} {reason}\r\nContent-Type: {type}\r\nContent-Length: {content.Length}\r\nConnection: close\r\n"
                         + $"Cache-Control: {(picture ? "max-age=3600" : "no-store")}\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n"
                         + "Content-Security-Policy: default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'\r\n\r\n");
            stream.Write(content, 0, content.Length);
        }

        private static void Send(NetworkStream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }
    }
}
