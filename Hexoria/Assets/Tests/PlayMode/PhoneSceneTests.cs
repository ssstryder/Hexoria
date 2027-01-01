using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hexoria.Core.Match;
using Hexoria.DevTools;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>The real scene with phones that speak HTTP to it over this computer's own network address.</summary>
    public class PhoneSceneTests
    {
        private sealed class Phone
        {
            public string Token;
            public volatile string Latest;
            public volatile bool Ended;
            public PhoneView View => Latest == null ? null : JsonUtility.FromJson<PhoneView>(Latest);
        }

        private readonly List<Phone> _guests = new List<Phone>();
        private HttpClient _http;
        private CancellationTokenSource _stop;
        private PhoneTable _phones;
        private string _saveFolder;
        private MatchSession _match;
        private VisualElement _hud;
        private int _vSync, _status;
        private string _text;

        [UnitySetUp]
        public IEnumerator OpenTable()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            _vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            TestScene.PastTheMenu();
            _phones = UnityEngine.Object.FindAnyObjectByType<PhoneTable>();
            _saveFolder = Path.Combine(Application.temporaryCachePath, "phone-test-" + Guid.NewGuid().ToString("N"));
            _phones.UseTestFolder(_saveFolder);
            _match = UnityEngine.Object.FindAnyObjectByType<MatchSession>();
            _hud = UnityEngine.Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            UnityEngine.Object.FindAnyObjectByType<MatchPresenter>().Instant = true;
            UnityEngine.Object.FindAnyObjectByType<BoardAssembly>().Instant = true;
            _phones.ListenAddress = "127.0.0.1";
            // Each simulated phone keeps an event stream open alongside short commands.
            _http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };
            _stop = new CancellationTokenSource();
            Press("tab-phones");
            Assert.That(_phones.IsOpen, _phones.Problem);
        }

        [UnityTearDown]
        public IEnumerator CloseTable()
        {
            QualitySettings.vSyncCount = _vSync;
            _stop.Cancel();
            _phones.Close();
            if (Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            _http.Dispose();
            _guests.Clear();
            yield return null;
        }

        // --- helpers -------------------------------------------------------------------------------------------------

        private void Press(string name)
        {
            var button = _hud.Q<Button>(name);
            Assert.That(button, Is.Not.Null, $"no button '{name}'");
            Assert.That(button.enabledInHierarchy, $"'{name}' is disabled");
            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static IEnumerator Until(Func<bool> reached, string what, float seconds = 10f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!reached())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "waited too long for: " + what);
                yield return null;
            }
        }

        private string Root => _phones.Address.Substring(0, _phones.Address.IndexOf("/?", StringComparison.Ordinal));
        private string Key => _phones.Address.Substring(_phones.Address.IndexOf("k=", StringComparison.Ordinal) + 2);

        /// <summary>Leaves the answer in _status and _text.</summary>
        private IEnumerator Post(string path, string body, string token = "")
        {
            System.Net.ServicePointManager.FindServicePoint(new Uri(Root)).ConnectionLimit = 24;
            var message = new HttpRequestMessage(HttpMethod.Post, Root + path) { Content = new StringContent(body) };
            if (token.Length > 0) message.Headers.Add("X-Token", token);
            Task<(int, string)> task = Task.Run(async () =>
            {
                HttpResponseMessage answer = await _http.SendAsync(message);
                return ((int)answer.StatusCode, await answer.Content.ReadAsStringAsync());
            });
            yield return Until(() => task.IsCompleted, path.Split('?')[0]);
            (_status, _text) = task.Result;
        }

        private IEnumerator Join(string name)
        {
            yield return Post("/join?k=" + Key, name);
            Assert.That(_status, Is.EqualTo(200), _text);
            var phone = new Phone { Token = _text };
            _guests.Add(phone);
            Listen(phone);
            yield return Until(() => phone.Latest != null, "the first message for " + name);
        }

        private void Listen(Phone phone)
        {
            string url = $"{Root}/events?t={phone.Token}";
            CancellationToken stop = _stop.Token;
            Task.Run(async () =>
            {
                try
                {
                    HttpResponseMessage answer = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stop);
                    using var reader = new StreamReader(await answer.Content.ReadAsStreamAsync());
                    while (await reader.ReadLineAsync() is { } line && !stop.IsCancellationRequested)
                        if (line.StartsWith("data: ")) phone.Latest = line.Substring(6);
                }
                catch (Exception e) when (e is IOException || e is HttpRequestException || e is OperationCanceledException || e is ObjectDisposedException) { }
                phone.Ended = true;
            });
        }

        private IEnumerator StartWith(params string[] names)
        {
            foreach (string name in names) yield return Join(name);
            yield return Until(() => _phones.CanStart, "everyone to be there");
            Press("start-phones");
            yield return Until(() => _guests.All(g => g.View.stage == "match"), "the match on every phone");
        }

        private static string Line(MatchCommand command)
        {
            string Amounts(Bundle b) => string.Join(",", Enumerable.Range(0, 5).Select(r => b[r]));
            return command switch
            {
                RollDice _ => "roll",
                EndTurn _ => "end",
                BuyCard _ => "buy",
                BuildRoad c => "road " + PhoneCommands.Name(c.Edge),
                BuildSettlement c => "settlement " + PhoneCommands.Name(c.Vertex),
                BuildCity c => "city " + PhoneCommands.Name(c.Vertex),
                MoveRaider c => $"raider {PhoneCommands.Name(c.Hex)} {c.Victim}",
                DiscardResources c => "discard " + Amounts(c.Resources),
                TradeWithBank c => $"bank {Amounts(c.Give)} {Amounts(c.Take)}",
                OfferTrade c => $"offer {Amounts(c.Give)} {Amounts(c.Want)} {string.Join(",", c.To)} {c.CounterTo}",
                AnswerTrade c => $"answer {c.Offer} {(c.Accept ? 1 : 0)}",
                CancelTrade c => "cancel " + c.Offer,
                PlayCard c => $"card {c.Card} {Amounts(c.Take)} {c.Resource}",
                _ => throw new ArgumentException(command.GetType().Name)
            };
        }

        // --- tests ---------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator PhonesJoinWithTheKeyFromTheCode()
        {
            Assert.That(_hud.Q("phone-code"), Is.Not.Null);
            Assert.That(_hud.Q<Label>("phone-address").text, Is.EqualTo(_phones.Address));
            Assert.That(_hud.Q<Button>("start-phones").enabledSelf, Is.False);

            yield return Post("/join?k=wrong", "Eva");
            Assert.That(_status, Is.EqualTo(403));
            Assert.That(_phones.Count, Is.Zero);

            yield return Join("  Rita\n");
            yield return Join("Rita");
            yield return Join("A name that is far too long");
            Assert.That(Enumerable.Range(0, 3).Select(_phones.NameOf), Is.EqualTo(new[] { "Rita", "Rita 2", "A name that is" }));
            yield return Until(() => _guests[0].View.seats.Length == 3, "the others on the first phone");
            Assert.That(_guests[1].View.me, Is.EqualTo(1));
            Assert.That(_hud.Q<Button>("start-phones").text, Does.Contain("3"));

            Press("remove-phone-1");
            yield return Until(() => _guests[1].Ended && _guests[2].View.seats.Length == 2, "the removed phone to go");
            Assert.That(_guests[2].View.me, Is.EqualTo(1));
            yield return Post("/here", "", _guests[1].Token);
            Assert.That(_status, Is.EqualTo(403));

            for (int i = 0; i < 4; i++) yield return Join("Guest");
            yield return Post("/join?k=" + Key, "Late");
            Assert.That(_status, Is.EqualTo(409), "only six fit");

            string root = Root;
            Press("tab-online");
            Assert.That(_phones.IsOpen, Is.False);
            yield return Until(() => _guests.All(g => g.Ended), "every phone to be sent away");
            Assert.That(Task.Run(() => _http.GetAsync(root + "/")).ContinueWith(t => t.IsFaulted).Result, "nobody answers any more");
        }

        [UnityTest]
        public IEnumerator TheServerGivesAwayOnlyItsPage()
        {
            string Raw(string request)
            {
                using var client = new TcpClient("127.0.0.1", new Uri(Root).Port) { ReceiveTimeout = 8000 };
                NetworkStream stream = client.GetStream();
                byte[] bytes = Encoding.ASCII.GetBytes(request);
                try
                {
                    stream.Write(bytes, 0, bytes.Length);
                    using var reader = new StreamReader(stream);
                    return reader.ReadToEnd();
                }
                catch (IOException) { return ""; } // closed on us, which is an answer too
            }
            string Get(string path) => Raw($"GET {path} HTTP/1.1\r\nHost: x\r\n\r\n");

            Assert.That(Get("/"), Does.StartWith("HTTP/1.1 200").And.Contain("app.js"));
            foreach (string file in new[] { "/app.js", "/style.css", "/CARD_Timber.webp", "/CARD_Levy.webp", "/ICO_Ore.webp", "/YoungSerif-Regular.ttf" })
                Assert.That(Get(file), Does.StartWith("HTTP/1.1 200"), file);
            foreach (string path in new[] { "/../boot.config", "/..%2f..%2fboot.config", "//etc/passwd", "/app.js/..", "/APP.JS", "/join" })
                Assert.That(Get(path), Does.StartWith("HTTP/1.1 404"), path);
            Assert.That(Raw("nonsense\r\n\r\n"), Does.StartWith("HTTP/1.1 400"));
            Assert.That(Raw("POST /do HTTP/1.1\r\nContent-Length: 99999\r\n\r\n"), Does.StartWith("HTTP/1.1 400"));
            Assert.That(Raw("POST /do HTTP/1.1\r\nContent-Length: -1\r\n\r\n"), Does.StartWith("HTTP/1.1 400"));
            Assert.That(Raw("GET / HTTP/1.1\r\nX: " + new string('a', 20000)), Does.Not.Contain("200 OK"));

            yield return Post("/do", "roll");
            Assert.That(_status, Is.EqualTo(403), "without a seat");
            yield return Join("Rita");
            yield return Post("/nothing", "", _guests[0].Token);
            Assert.That(_status, Is.EqualTo(404));
            yield return Post("/do", "roll", _guests[0].Token);
            Assert.That(_status, Is.EqualTo(409), "without a match");
        }

        [Test]
        public void UnreadableCommandsAreNothing()
        {
            foreach (string line in new[]
                     {
                         "", " ", "roll 1", "road", "road 1 2", "road 1 2 3", "road 1 2 -1", "road a b c", "road 1 2 0 0", "settlement 0 0 2", "city 0 0 -1",
                         "road 99999999999 0 0", "road 5000 0 0", "raider 0 0", "discard 1,2", "discard 1,1,1,1,-1", "discard 1,1,1,1,1,1", "bank 1,0,0,0,0",
                         "offer 1,0,0,0,0 0,1,0,0,0 1", "offer 1,0,0,0,0 0,1,0,0,0 1,2,3,4,5,6,7 0", "offer 1,0,0,0,0 0,1,0,0,0  0", "card 1 0,0,0,0,0", "Roll", "win"
                     })
                Assert.That(PhoneCommands.Read(line, 0, 5), Is.Null, $"'{line}'");
            Assert.That(PhoneCommands.Read("roll", 3, 5).Player, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ResumeRebuildsTheTableAndRequiresFreshInvitations()
        {
            yield return StartWith("Rita", "Bruno", "Clara");
            string oldKey = Key, oldToken = _guests[0].Token;
            _match.Submit(new ScriptedPlayer(5).Next(_match.State));
            Assert.That(_match.State.Version, Is.GreaterThan(0));
            byte[] expected = MatchSnapshot.Write(_match.State);
            _phones.Close();
            _phones.UseTestFolder(_saveFolder);
            UnityEngine.Object.FindAnyObjectByType<BoardSession>().NewMap();
            Press("tab-phones");
            Press("resume-phones");
            Assert.That(MatchSnapshot.Write(_match.State), Is.EqualTo(expected));
            Assert.That(_phones.Recovered, Is.False);
            yield return Post("/here", "", oldToken);
            Assert.That(_status, Is.EqualTo(403));
            yield return Post("/join?k=" + oldKey, "Clara");
            Assert.That(_status, Is.EqualTo(403));
            yield return Post("/join?k=" + Key, "Clara");
            Assert.That(_status, Is.EqualTo(202));
            string claim = _text;
            Assert.That(_phones.PendingSeat, Is.EqualTo(2));
            yield return Post("/here", "", claim);
            Assert.That(_status, Is.EqualTo(403));
            yield return Post("/claim?k=" + Key, "", claim);
            Assert.That(_status, Is.EqualTo(202));
            Press("deny-phone");
            yield return Post("/claim?k=" + Key, "", claim);
            Assert.That(_status, Is.EqualTo(409));
            yield return Post("/join?k=" + Key, "Clara");
            Assert.That(_status, Is.EqualTo(202));
            string fresh = _text;
            Assert.That(fresh, Is.Not.EqualTo(claim));
            string comparison = _phones.Comparison(2);
            Assert.That(comparison, Is.EqualTo(fresh.Substring(0, 6).ToUpperInvariant()));
            Press("approve-phone");
            yield return Post("/claim?k=" + Key, "", comparison);
            Assert.That(_status, Is.EqualTo(409));
            yield return Post("/claim?k=" + Key, "", fresh);
            Assert.That(_status, Is.EqualTo(200));
            var returned = new Phone { Token = _text };
            _guests.Add(returned);
            Listen(returned);
            yield return Until(() => returned.Latest != null, "approved seat");
            yield return Post("/claim?k=" + Key, "", fresh);
            Assert.That(_status, Is.EqualTo(409));
            Assert.That(_guests.Last().View.me, Is.EqualTo(2));
            yield return Post("/join?k=" + Key, "Clara");
            Assert.That(_status, Is.EqualTo(409));
        }

        [UnityTest]
        public IEnumerator DamagedSaveFallsBackAndReplacementNeedsConfirmation()
        {
            yield return StartWith("Rita", "Bruno");
            byte[] initial = MatchSnapshot.Write(_match.State);
            _match.Submit(new ScriptedPlayer(5).Next(_match.State));
            _match.Leave();
            Press("start-phones");
            Press("cancel-replace");
            Assert.That(_match.IsRunning, Is.False);
            File.WriteAllBytes(Path.Combine(_saveFolder, "local.bin"), new byte[] { 1 });
            Press("resume-phones");
            Assert.That(_phones.Recovered);
            Assert.That(MatchSnapshot.Write(_match.State), Is.EqualTo(initial));
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator AMatchIsPlayedToTheEndFromPhones()
        {
            yield return StartWith("Rita", "Bruno", "Clara");
            Assert.That(_match.LocalSeat, Is.EqualTo(MatchSession.Table));
            Assert.That(_match.State.Players.Select(p => p.Name), Is.EqualTo(new[] { "Rita", "Bruno", "Clara" }));
            Assert.That(_hud.Q("hud").ClassListContains("hud--table"));
            Assert.That(_hud.Q("table-code"), Is.Not.Null);
            yield return null;
            Assert.That(_hud.Q("hand").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "no hand on the big screen");

            var script = new ScriptedPlayer(5);
            bool secretPoints = false;
            for (int step = 0; _match.State.Phase != MatchPhase.Finished; step++)
            {
                Assert.That(step, Is.LessThan(6000));
                MatchState s = _match.State;
                int seat = s.SeatToAct, version = s.Version;
                if (step % 10 == 0 && Enumerable.Range(0, 3).Any(i => !s.WaitsFor(i)))
                {
                    // Nobody else can move for the player whose turn it is.
                    int other = Enumerable.Range(0, 3).First(i => !s.WaitsFor(i));
                    yield return Post("/do", "end", _guests[other].Token);
                    Assert.That(_status, Is.EqualTo(409));
                    Assert.That(_match.State.Version, Is.EqualTo(version));
                }
                string line = Line(script.Next(s));
                yield return Post("/do", line, _guests[seat].Token);
                Assert.That(_status, Is.EqualTo(200), $"{line}: {_text}");
                Assert.That(_match.State.Version, Is.EqualTo(version + 1));
                if (step % 10 != 0) continue;

                MatchState now = _match.State;
                yield return Until(() => _guests.All(g => g.View.version == now.Version), "every phone to catch up");
                for (int i = 0; i < 3; i++)
                {
                    PhoneView view = _guests[i].View;
                    Assert.That(view.hand, Is.EqualTo(Enumerable.Range(0, 5).Select(r => now.Players[i].Hand[r])));
                    Assert.That(view.cards.Sum(c => c.count), Is.EqualTo(now.Players[i].Cards.Count));
                    if (now.Phase == MatchPhase.Finished) continue;
                    for (int o = 0; o < 3; o++)
                    {
                        Assert.That(view.players[o].points, Is.EqualTo(o == i ? now.TotalPoints(o) : now.PublicPoints(o)));
                        secretPoints |= o != i && now.TotalPoints(o) != now.PublicPoints(o);
                    }
                }
            }
            Assert.That(secretPoints, "the match should have had secret points to keep");
            yield return Until(() => _guests.All(g => g.View.winner == _match.State.Winner), "the result on every phone");
            Assert.That(_hud.Q<Label>(className: "title--large").text, Does.Contain("wins"));

            _match.Leave();
            Assert.That(_phones.CanResume, Is.False, "a completed match must not be resumable");
            yield return Until(() => _guests.All(g => g.View.stage == "lobby"), "everyone back at the table");
            Assert.That(_phones.Count, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ALostPhoneDoesNotStopTheMatch()
        {
            yield return StartWith("Rita", "Bruno");
            _phones.awaySeconds = 0.5f;
            _phones.releaseSeconds = 1f;
            int seat = _match.State.SeatToAct;
            string name = _phones.NameOf(seat), old = _guests[seat].Token;
            yield return Until(() => _phones.Missing() == seat, "the phone to count as away");
            yield return Until(() => _hud.Q<Button>("act-for-missing").text.Contains(name), "the way to go on without it");
            int version = _match.State.Version;
            Press("act-for-missing");
            Assert.That(_match.State.Version, Is.EqualTo(version + 1));

            yield return new WaitForSecondsRealtime(1f);
            yield return Post("/join?k=" + Key, "Stranger");
            Assert.That(_status, Is.EqualTo(409));
            Assert.That(_text, Does.Not.Contain(name), "no list of seats is disclosed");
            _phones.awaySeconds = 12f;
            yield return Post("/join?k=" + Key, name);
            Assert.That(_status, Is.EqualTo(202));
            string pending = _text;
            yield return Post("/here", "", old);
            Assert.That(_status, Is.EqualTo(200));
            yield return Post("/claim?k=" + Key, "", pending);
            Assert.That(_status, Is.EqualTo(409), "an active phone cancels a pending takeover");
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Post("/join?k=" + Key, name);
            Assert.That(_status, Is.EqualTo(202));
            string fresh = _text;
            Press("approve-phone");
            yield return Post("/claim?k=" + Key, "", fresh);
            Assert.That(_status, Is.EqualTo(200), _text);
            string token = _text;
            yield return Post("/here", "", old);
            Assert.That(_status, Is.EqualTo(403), "the lost phone has no seat any more");
            var phone = new Phone { Token = token };
            Listen(phone);
            yield return Until(() => phone.Latest != null, "the match on the new phone");
            Assert.That(phone.View.stage, Is.EqualTo("match"));
            Assert.That(phone.View.me, Is.EqualTo(seat));

            _phones.releaseSeconds = 30f;
            yield return Post("/join?k=" + Key, name);
            Assert.That(_status, Is.EqualTo(409), "nobody can take a seat that is in use");
        }

        [UnityTest]
        public IEnumerator AFreeRoadCanBePlacedFromThePhoneBeforeTheRoll()
        {
            yield return StartWith("Rita", "Bruno");
            var script = new ScriptedPlayer(3);
            while (_match.State.Phase != MatchPhase.Main) { _match.Submit(script.Next(_match.State)); yield return null; }
            MatchState state = _match.State;
            int seat = 1 - state.CurrentPlayer;
            int card = Enumerable.Range(0, state.Rules.Cards.Count).First(c => state.Rules.Cards[c].Effect == CardEffect.FreeRoads);
            state.PlayerArray[seat].CardList.Clear();
            state.PlayerArray[seat].CardList.Add(card);
            _match.Submit(new EndTurn(state.CurrentPlayer));
            yield return Until(() => _guests[seat].View.canRoll, "the turn on the phone");
            Assert.That(_guests[seat].View.cards.Single().obstacle, Is.Empty);
            Assert.That(_guests[seat].View.roadSites, Is.Empty);
            int roads = state.Roads.Count;
            yield return Post("/do", $"card {card} 0,0,0,0,0 -1", _guests[seat].Token);
            Assert.That(_status, Is.EqualTo(200), _text);
            yield return Until(() => _guests[seat].View.roadSites.Length > 0, "places for the free road");
            Assert.That(_guests[seat].View.canRoll, "rolling stays possible");
            Assert.That(_guests[1 - seat].View.roadSites, Is.Empty);
            yield return Post("/do", "road " + _guests[seat].View.roadSites[0].id, _guests[seat].Token);
            Assert.That(_status, Is.EqualTo(200), _text);
            Assert.That(state.Roads.Count, Is.EqualTo(roads + 1));
            Assert.That(state.Phase, Is.EqualTo(MatchPhase.Roll));
        }

        [UnityTest]
        public IEnumerator PhonesDoNotTellTheRollBeforeTheDiceLand()
        {
            yield return StartWith("Rita", "Bruno");
            var script = new ScriptedPlayer(3);
            var presenter = UnityEngine.Object.FindAnyObjectByType<MatchPresenter>();
            while (_match.State.Phase != MatchPhase.Roll) { _match.Submit(script.Next(_match.State)); yield return null; }
            int seat = _match.State.SeatToAct;
            yield return Until(() => _guests[seat].View.canRoll, "the turn on the phone");
            presenter.Instant = false;
            yield return Post("/do", "roll", _guests[seat].Token);
            Assert.That(_status, Is.EqualTo(200), _text);
            yield return Until(() => _guests.All(g => g.View.busy), "the phones to wait");
            int waited = 0;
            while (presenter.Rolling)
            {
                foreach (Phone g in _guests)
                {
                    PhoneView v = g.View;
                    if (!v.busy) continue; // the dice may have landed between the two looks
                    Assert.That(v.dieA + v.dieB, Is.Zero);
                    waited++;
                }
                yield return null;
            }
            Assert.That(waited, Is.GreaterThan(5));
            yield return Until(() => _guests.All(g => g.View.dieA > 0 && !g.View.busy), "the result afterwards", 20f);
            Assert.That(_guests[0].View.dieA, Is.EqualTo(_match.State.DieA));
        }
    }
}
