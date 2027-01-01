using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using UnityEngine;

namespace Hexoria.Online.Phones
{
    /// <summary>
    /// A match on this screen that everyone plays from their own phone. This computer is the table and the only authority: the
    /// phones load a page from it, see their own hand and send what they want to do. It works inside one network, without an
    /// account or an app.
    /// </summary>
    public sealed class PhoneTable : MonoBehaviour
    {
        public const int LongestName = 14;
        private const int FirstPort = 8080, PortsToTry = 8;
        private const string Folder = "Phone";

        [SerializeField] private BoardSession board;
        [SerializeField] private MatchSession match;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField] private MatchTheme theme;
        [Tooltip("Seconds without a sign of life after which a phone counts as away.")]
        [SerializeField, Min(5f)] internal float awaySeconds = 12f;
        [Tooltip("Seconds after which somebody else may take the seat of a phone that is away, or a waiting player is dropped.")]
        [SerializeField, Min(10f)] internal float releaseSeconds = 30f;

        private sealed class Phone
        {
            public string Name, Token;
            public string Claim;
            public float Deadline;
            public bool Approved;
            public void CancelClaim()
            {
                Claim = null;
                Approved = false;
            }
            public PhoneStream Stream;
            public float Seen;
            public PhoneNews[] News = Array.Empty<PhoneNews>();
            public int NewsId;
            public PhoneView Shown;
        }

        private readonly List<Phone> _phones = new List<Phone>();
        private readonly IRandomSource _random = new SecureRandomSource();
        private PhoneServer _server;
        private string _key;
        private bool _dirty;
        private string _presence = "";
        private LocalMatchStore _store;
        private bool _newMatch;
        private LocalMatchStore Store => _store ??= new LocalMatchStore(Application.persistentDataPath, new CatalogRoomContent(board.Catalog).Fingerprint);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        public void UseTestFolder(string folder) => _store = new LocalMatchStore(folder, new CatalogRoomContent(board.Catalog).Fingerprint);
#endif
        public bool CanResume => IsOpen && !match.IsRunning && Store.Exists;
        public bool SaveFailed { get; private set; }
        public bool Recovered { get; private set; }
        public bool Resumed { get; private set; }

        /// <summary>Somebody came or went, or the table opened or closed.</summary>
        public event Action Changed;

        public bool IsOpen => _server != null;

        /// <summary>This match is played from the phones.</summary>
        public bool IsPlaying => match.IsRunning && match.LocalSeat == MatchSession.Table;

        /// <summary>What the QR code says, or empty.</summary>
        public string Address { get; private set; } = "";

        /// <summary>Why there is no table, or empty.</summary>
        public string Problem { get; private set; } = "";

        /// <summary>Only programs on this computer can join, so the code is of no use to a phone.</summary>
        public bool IsTest => ListenAddress == IPAddress.Loopback.ToString();

        public int Count => _phones.Count;
        public bool CanStart => IsOpen && !match.IsRunning && _phones.Count >= MatchEngine.MinPlayers && !_phones.Any(IsAway);
        public string NameOf(int seat) => _phones[seat].Name;
        public bool IsAway(int seat) => seat < _phones.Count && IsAway(_phones[seat]);
        private bool IsAway(Phone phone) => phone.Stream == null || Time.realtimeSinceStartup - phone.Seen > awaySeconds;

        private int MostPlayers => Mathf.Min(MatchEngine.MaxPlayers, board.Catalog.BoardPresets.Max(p => p.PlayerCount));

        private void OnEnable()
        {
            match.Applied += OnApplied;
            match.Left += MarkLobby;
            presenter.Restarted += MarkDirty;
            presenter.Presented += OnPresented;
            presenter.BusyChanged += MarkDirty;
        }

        private void OnDisable()
        {
            match.Applied -= OnApplied;
            match.Left -= MarkLobby;
            presenter.Restarted -= MarkDirty;
            presenter.Presented -= OnPresented;
            presenter.BusyChanged -= MarkDirty;
            Close();
        }

        private void MarkDirty() => _dirty = true;

        private void MarkLobby()
        {
            foreach (Phone phone in _phones) phone.CancelClaim();
            if (IsOpen) Announce();
        }

        private void OnApplied(IReadOnlyList<MatchEvent> events)
        {
            if (IsPlaying) SaveMove();
        }

        private void SaveMove()
        {
            SaveFailed = !Store.Save(match.State, _newMatch);
            if (!SaveFailed) _newMatch = false;
        }

        // --- opening and closing -------------------------------------------------------------------------------------

        /// <summary>Where to listen. Tests and tools stay inside this computer.</summary>
        public string ListenAddress { get; set; } = IPAddress.Any.ToString();

        public void Open()
        {
            if (IsOpen || !OnlineSession.NativeNetworkingAvailable) return;
            Problem = "";
            IPAddress listenOn = IPAddress.Parse(ListenAddress);
            bool everywhere = listenOn.Equals(IPAddress.Any);
            string address = everywhere ? OnlineSession.LocalAddress() : ListenAddress;
            if (everywhere && address == IPAddress.Loopback.ToString())
                Problem = "This computer is not on a network. Connect it to the same Wi-Fi as the phones.";
            else
            {
                Dictionary<string, PhoneFile> files = Files();
                for (int port = FirstPort; _server == null && port < FirstPort + PortsToTry; port++)
                    try { _server = new PhoneServer(files, listenOn, port); }
                    catch (SocketException) { } // in use: try the next one
                if (_server == null) Problem = "This computer does not allow the game to invite phones.";
            }
            if (_server != null)
            {
                Invite(address);
            }
            Changed?.Invoke();
        }

        private void Invite(string address)
        {
            _key = Secret(5);
            Address = $"http://{address}:{_server.Port}/?k={_key}";
        }

        /// <summary>Sends every phone away. A match played from them ends.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            foreach (Phone phone in _phones) phone.Stream?.Close();
            _phones.Clear();
            _server.Dispose();
            _server = null;
            Address = "";
            if (IsPlaying) match.Leave();
            Changed?.Invoke();
        }

        /// <summary>The page and the card pictures, read once. The names are the only addresses the server knows.</summary>
        private static Dictionary<string, PhoneFile> Files()
        {
            var types = new Dictionary<string, string>
            {
                [".html"] = "text/html; charset=utf-8", [".js"] = "text/javascript; charset=utf-8", [".css"] = "text/css; charset=utf-8",
                [".webp"] = "image/webp", [".ttf"] = "font/ttf"
            };
            var files = new Dictionary<string, PhoneFile>();
            foreach (string path in Directory.GetFiles(Path.Combine(Application.streamingAssetsPath, Folder)))
                if (types.TryGetValue(Path.GetExtension(path), out string type))
                    files["/" + Path.GetFileName(path)] = new PhoneFile(type, File.ReadAllBytes(path));
            files["/"] = files["/index.html"];
            return files;
        }

        private static string Secret(int bytes)
        {
            var random = new byte[bytes];
            using (RandomNumberGenerator source = RandomNumberGenerator.Create()) source.GetBytes(random);
            return BitConverter.ToString(random).Replace("-", "").ToLowerInvariant();
        }

        // --- what the computer can do --------------------------------------------------------------------------------

        /// <summary>Starts with everyone who has joined, on a board of the right size.</summary>
        public void StartMatch()
        {
            if (!CanStart) return;
            if (board.Preset.PlayerCount != _phones.Count) board.Load(board.FindPreset(_phones.Count), (uint)board.Board.Seed);
            foreach (Phone phone in _phones)
            {
                phone.News = Array.Empty<PhoneNews>();
                phone.Shown = null;
            }
            Problem = "";
            Recovered = Resumed = false;
            _newMatch = true;
            match.BeginOnTable(_phones.Select(p => p.Name).ToList());
            SaveMove();
            Announce();
        }

        public void ResumeMatch()
        {
            if (!CanResume) return;
            var content = new CatalogRoomContent(board.Catalog);
            MatchState state = Store.Load(content.Board, content.Rules, out bool recovered);
            if (state == null)
            {
                Problem = "The saved match is unreadable or belongs to a different version.";
                Changed?.Invoke();
                return;
            }

            board.Load(board.FindPreset(state.Players.Count), (uint)state.Board.Seed);
            // A lobby name alone must never silently grant access to a saved hand.
            foreach (Phone phone in _phones) phone.Stream?.Close();
            _phones.Clear();
            Invite(new Uri(Address).Host);
            foreach (PlayerState player in state.Players)
                _phones.Add(new Phone { Name = player.Name, Seen = float.NegativeInfinity });
            Problem = "";
            _newMatch = SaveFailed = false;
            Resumed = true;
            Recovered = recovered;
            match.ResumeOnTable(state);
            Announce();
        }

        public void Remove(int seat)
        {
            if (match.IsRunning) return; // the seat belongs to the match
            _phones[seat].Stream?.Close();
            _phones.RemoveAt(seat);
            Announce();
        }

        /// <summary>The player the match waits for whose phone is away, or -1.</summary>
        public int Missing()
        {
            if (!IsPlaying || presenter.Busy) return -1;
            for (int i = 0; i < _phones.Count; i++) if (match.State.WaitsFor(i) && IsAway(i)) return i;
            return -1;
        }

        /// <summary>Takes one careful step for a player who is away, so the others can go on.</summary>
        public void ActForMissing()
        {
            int seat = Missing();
            if (seat >= 0) match.Submit(StandIn.Next(match.State, seat, _random));
        }

        // --- messages ------------------------------------------------------------------------------------------------

        private void Update()
        {
            if (!IsOpen) return;
            foreach (Phone phone in _phones)
                if (phone.Claim != null && Time.realtimeSinceStartup >= phone.Deadline)
                {
                    phone.CancelClaim();
                    Changed?.Invoke();
                }
            while (_server.TryTake(out PhoneRequest request)) Handle(request);
            if (!match.IsRunning && _phones.RemoveAll(p => Time.realtimeSinceStartup - p.Seen > releaseSeconds) > 0) Announce();
            string presence = string.Concat(Enumerable.Range(0, _phones.Count).Select(i => IsAway(i) ? "-" : "+"));
            if (presence != _presence)
            {
                _presence = presence;
                Announce();
            }
            if (_dirty) Publish();
        }

        private void Announce()
        {
            MarkDirty();
            Changed?.Invoke();
        }

        private void Handle(PhoneRequest request)
        {
            if (request.Path == "/join" || request.Path == "/claim")
            {
                Join(request);
                return;
            }
            Phone phone = request.Token.Length == 0 ? null : _phones.Find(p => p.Token == request.Token);
            if (phone == null)
            {
                request.Answer(403);
                return;
            }
            if (phone.Claim != null)
            {
                phone.CancelClaim(); // The original device is still connected.
                Changed?.Invoke();
            }
            phone.Seen = Time.realtimeSinceStartup;
            switch (request.Path)
            {
                case "/events":
                    phone.Stream?.Close(); // a second page with the same seat replaces the first
                    phone.Stream = new PhoneStream();
                    request.Answer(phone.Stream);
                    MarkDirty();
                    break;
                case "/here":
                    request.Answer(200);
                    break;
                case "/leave":
                    request.Answer(200);
                    if (!match.IsRunning) Remove(_phones.IndexOf(phone));
                    break;
                case "/do":
                    Act(request, _phones.IndexOf(phone));
                    break;
                default:
                    request.Answer(404);
                    break;
            }
        }

        // A public comparison code identifies a request, never a credential.
        public int PendingSeat => IsPlaying ? _phones.FindIndex(p => p.Claim != null && !p.Approved) : -1;
        public string Comparison(int seat) => _phones[seat].Claim?.Substring(0, 6).ToUpperInvariant();

        public void Decide(int seat, string comparison, bool allow)
        {
            if (seat < 0 || seat != PendingSeat || Comparison(seat) != comparison) return;
            Phone phone = _phones[seat];
            if (allow && Time.realtimeSinceStartup < phone.Deadline) phone.Approved = true;
            else phone.CancelClaim();
            Changed?.Invoke();
        }

        private void Join(PhoneRequest request)
        {
            if (request.Key != _key)
            {
                request.Answer(403, "Scan the code on the big screen again.");
                return;
            }
            Phone phone;
            if (request.Path == "/claim")
            {
                phone = _phones.Find(p => p.Claim != null && p.Claim == request.Token);
                if (!IsPlaying || phone == null || Time.realtimeSinceStartup >= phone.Deadline ||
                    Time.realtimeSinceStartup - phone.Seen <= releaseSeconds)
                {
                    request.Answer(409, "Request declined or expired. Try again.");
                    return;
                }
                if (!phone.Approved)
                {
                    request.Answer(202);
                    return;
                }
                phone.CancelClaim();
                phone.Stream?.Close();
                phone.Stream = null;
            }
            else if (match.IsRunning)
            {
                phone = _phones.Find(p => p.Name == request.Body.Trim());
                if (!IsPlaying || phone == null || phone.Claim != null ||
                    Time.realtimeSinceStartup - phone.Seen <= releaseSeconds)
                {
                    request.Answer(409, "Seat unavailable. Check your name or wait 30 seconds and try again.");
                    return;
                }
                phone.Claim = Secret(20);
                phone.Deadline = Time.realtimeSinceStartup + 60f;
                request.Answer(202, phone.Claim);
                Changed?.Invoke();
                return;
            }
            else
            {
                if (_phones.Count >= MostPlayers)
                {
                    request.Answer(409, "The table is full.");
                    return;
                }
                _phones.Add(phone = new Phone { Name = FreeName(request.Body) });
            }
            phone.Token = Secret(16);
            phone.Seen = Time.realtimeSinceStartup;
            request.Answer(200, phone.Token);
            Announce();
        }

        private string FreeName(string wanted)
        {
            string name = new string(wanted.Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (name.Length > LongestName) name = Shorten(name, LongestName);
            if (name.Length == 0) name = $"Player {_phones.Count + 1}";
            string unique = name;
            for (int n = 2; _phones.Any(p => p.Name == unique); n++)
            {
                string suffix = " " + n;
                unique = Shorten(name, LongestName - suffix.Length) + suffix;
            }
            return unique;
        }

        private static string Shorten(string name, int limit)
        {
            int length = Math.Min(name.Length, limit);
            if (length > 0 && char.IsHighSurrogate(name[length - 1])) length--;
            return name.Substring(0, length).TrimEnd();
        }

        private void Act(PhoneRequest request, int seat)
        {
            if (!IsPlaying)
            {
                request.Answer(409, "There is no match right now.");
                return;
            }
            if (presenter.Busy)
            {
                request.Answer(409, "Watch the big screen first.");
                return;
            }
            MatchCommand command = PhoneCommands.Read(request.Body, seat, match.State.Rules.Resources.Count);
            if (command == null)
            {
                request.Answer(400);
                return;
            }
            Refusal refusal = Refusal.None;
            void OnRefused(Refusal r) => refusal = r;
            match.Refused += OnRefused;
            try { match.Submit(command); }
            finally { match.Refused -= OnRefused; }
            if (refusal == Refusal.None) request.Answer(200);
            else request.Answer(409, refusal.ToString());
        }

        // --- what the phones see -------------------------------------------------------------------------------------

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            MarkDirty();
            if (!IsPlaying) return;
            for (int i = 0; i < _phones.Count; i++)
            {
                List<PhoneNews> lines = PhoneNews.For(i, events, match.State, board.Catalog);
                if (lines.Count == 0) continue;
                _phones[i].News = lines.ToArray();
                _phones[i].NewsId++;
            }
        }

        /// <summary>
        /// While the dice are in the air the rules already know the result. The phones then keep what they show and only learn
        /// that they have to wait, so no phone can tell the roll before the table sees it.
        /// </summary>
        private void Publish()
        {
            _dirty = false;
            PhoneView.Seat[] seats = _phones.Select((p, i) => new PhoneView.Seat { name = p.Name, color = PhoneView.Color(theme.Teams[i].Color), away = IsAway(p) }).ToArray();
            for (int i = 0; i < _phones.Count; i++)
            {
                Phone phone = _phones[i];
                bool wait = IsPlaying && presenter.Busy;
                if (!wait || phone.Shown == null)
                {
                    phone.Shown = new PhoneView();
                    if (IsPlaying && !presenter.Rolling) phone.Shown.Show(match.State, i, board.Catalog);
                }
                phone.Shown.me = i;
                phone.Shown.seats = seats;
                phone.Shown.news = phone.News;
                phone.Shown.newsId = phone.NewsId;
                phone.Shown.busy = wait;
                phone.Shown.rolling = presenter.Rolling;
                phone.Stream?.Send(phone.Shown.ToJson());
            }
        }
    }
}
