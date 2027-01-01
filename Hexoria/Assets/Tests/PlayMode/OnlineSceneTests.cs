using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Core.Online;
using Hexoria.Data;
using Hexoria.DevTools;
using Hexoria.Online;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>
    /// The real scene and interface against other players over real sockets on this computer. Separate copies of the built game
    /// are covered by the development tool described in the technical documentation.
    /// </summary>
    public class OnlineSceneTests
    {
        /// <summary>Another player: a network link and a room client without a screen.</summary>
        private sealed class Guest
        {
            public readonly NetcodeLink Link;
            public readonly RoomClient Client;
            public MatchState State;
            public RejectReason? Rejected;
            public bool Dropped;
            private readonly ScriptedPlayer _script = new ScriptedPlayer(3);
            private int _asked = -1;
            private float _next;

            public Guest(CatalogRoomContent content, string address, string name, string token)
            {
                Assert.That(OnlineSession.TryParseAddress(address, out _, out ushort port));
                Link = new GameObject("Guest " + name).AddComponent<NetcodeLink>();
                Client = new RoomClient(content, Link.SendToHost);
                Client.MatchStarted += s => State = s;
                Client.Updated += u => State = u.State;
                Client.Rejected += r => Rejected = r;
                Link.Lost += () => Dropped = true;
                Link.Connected += () => Client.Introduce(name, token);
                Link.Received += (_, message) => Client.Receive(message);
                Assert.That(Link.StartClient("127.0.0.1", port));
            }

            /// <summary>Plays this seat by its own filtered copy, one request per state.</summary>
            public void Play()
            {
                if (Time.realtimeSinceStartup < _next) return; // the host closes connections that ask more than 15 times a second
                if (State == null || State.Version == _asked || State.SeatToAct != Client.Seat || State.Phase == MatchPhase.Finished) return;
                _asked = State.Version;
                _next = Time.realtimeSinceStartup + 0.07f;
                Client.Submit(_script.Next(State));
            }
        }

        private readonly List<Guest> _guests = new List<Guest>();
        private ScriptedPlayer _ownScript;
        private string _folder;
        private int _vSync;
        private BoardSession _board;
        private MatchSession _match;
        private OnlineSession _online;
        private VisualElement _hud;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            _folder = Path.Combine(Application.temporaryCachePath, "OnlineTests");
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            _ownScript = new ScriptedPlayer(3);
            _vSync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0; // every command takes a few frames, so the frame rate decides how long a match takes
            Find();
        }

        private void Find()
        {
            TestScene.PastTheMenu();
            _board = Object.FindAnyObjectByType<BoardSession>();
            _match = Object.FindAnyObjectByType<MatchSession>();
            _online = Object.FindAnyObjectByType<OnlineSession>();
            _online.Store = new OnlineStore(_folder);
            _online.ListenAddress = "127.0.0.1";
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Object.FindAnyObjectByType<MatchPresenter>().Instant = true;
            Object.FindAnyObjectByType<BoardAssembly>().Instant = true;
        }

        [UnityTearDown]
        public IEnumerator CloseConnections()
        {
            QualitySettings.vSyncCount = _vSync;
            _online.Leave();
            foreach (Guest g in _guests) if (g.Link) Object.Destroy(g.Link.gameObject);
            _guests.Clear();
            yield return new WaitForSecondsRealtime(0.7f); // links close after their last message
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        // --- helpers -------------------------------------------------------------------------------------------------

        private void Press(string name)
        {
            var button = _hud.Q<Button>(name);
            Assert.That(button, Is.Not.Null, $"no button '{name}'");
            Assert.That(button.enabledInHierarchy, $"'{name}' is disabled");
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private bool Has(string name) => _hud.Q<Button>(name) != null;

        private static IEnumerator Until(System.Func<bool> reached, string what, float seconds = 15f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!reached())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "waited too long for: " + what);
                yield return null;
            }
        }

        private Guest Join(string name, string token = "", string address = null)
        {
            var guest = new Guest(new CatalogRoomContent(_board.Catalog), address ?? _online.Invitation, name, token);
            _guests.Add(guest);
            return guest;
        }

        private IEnumerator OpenRoom(params string[] guests)
        {
            Press("tab-online");
            _hud.Q<TextField>("online-name").value = "Ana";
            Press("choose-lan");
            Press("open-room");
            yield return Until(() => _online.Status == OnlineStatus.InRoom, "the own room");
            foreach (string name in guests)
            {
                Guest g = Join(name);
                yield return Until(() => g.Client.Room != null, name + " to join");
            }
            yield return Until(() => _online.Room.Members.Count == guests.Length + 1, "all members");
        }

        private IEnumerator StartMatch(params string[] guests)
        {
            yield return OpenRoom(guests);
            Press("ready");
            foreach (Guest g in _guests) g.Client.SetReady(true);
            yield return Until(() => _hud.Q<Button>("start-online").enabledSelf, "everyone ready");
            Press("start-online");
            yield return Until(() => _match.IsRunning && _guests.All(g => g.State != null), "the match");
        }

        private IEnumerator PlayUntil(System.Func<MatchState, bool> reached, float seconds = 90f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!reached(_match.State))
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end),
                    $"waited too long: turn {_match.State.Turn}, version {_match.State.Version}, {_match.State.Phase}, frame {Time.frameCount}");
                Assert.That(_match.State.Phase, Is.Not.EqualTo(MatchPhase.Finished), "ended before the wanted moment");
                if (_match.State.SeatToAct == _match.LocalSeat && !_match.AwaitsAnswer) _match.Submit(_ownScript.Next(_match.State));
                foreach (Guest g in _guests) g.Play();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DamagedOnlineSaveRecoversOnlyTheSameTurn()
        {
            yield return StartMatch("Bruno", "Clara");
            byte[] original = _online.Host.MigrationSave();
            string path = Path.Combine(_folder, "paused.bin");
            File.WriteAllBytes(path, original);
            Assert.That(_online.Store.ReadPaused(out bool recovered), Is.EqualTo(original), "legacy save");
            Assert.That(recovered, Is.False);
            Assert.That(_online.Store.SavePaused(original));
            var bytes = File.ReadAllBytes(path);
            bytes[10] ^= 1;
            File.WriteAllBytes(path, bytes);
            Assert.That(_online.Store.ReadPaused(out recovered), Is.EqualTo(original));
            Assert.That(recovered);
            bytes[bytes.Length / 2 + 11] ^= 1;
            File.WriteAllBytes(path, bytes);
            Assert.That(_online.Store.ReadPaused(out _), Is.Null);
            Assert.That(_online.Store.SavePaused(original));
            using (var stream = File.OpenWrite(path)) stream.SetLength(stream.Length / 2);
            Assert.That(_online.Store.ReadPaused(out recovered), Is.EqualTo(original));
            Assert.That(recovered);
        }

        [Test]
        public void ASeatOverTheInternet_StandsBesideOneOnTheLocalNetwork()
        {
            OnlineStore store = _online.Store;
            store.WriteSeat(new OnlineStore.Seat { Address = "192.168.1.20", Token = "near" });
            var far = new OnlineStore.Seat { Address = "ABC123", Token = "far", Session = "s", Password = "p", Since = System.DateTime.UtcNow, Left = true };
            store.WriteSeat(far);
            OnlineStore.Seat read = store.ReadSeat(internet: true);
            Assert.That((read.Address, read.Token, read.Session, read.Password, read.Since, read.Left),
                Is.EqualTo((far.Address, far.Token, far.Session, far.Password, far.Since, far.Left)));
            store.ForgetSeat("far");
            Assert.That(store.ReadSeat(internet: true), Is.Null);
            Assert.That(store.ReadSeat(internet: false).Token, Is.EqualTo("near"));
            store.ForgetSeat("near");
            Assert.That(store.ReadSeat(internet: false), Is.Null);
        }

        [UnityTest]
        public IEnumerator SaveFailureLeavesRoomAndPreviousSaveIntact()
        {
            yield return StartMatch("Bruno", "Clara");
            byte[] previous = _online.Host.MigrationSave();
            Assert.That(_online.Store.SavePaused(previous));
            Directory.CreateDirectory(Path.Combine(_folder, "paused.bin.new"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Online data could not be stored"));
            _online.SaveAndClose();
            Assert.That(_online.Saving, Is.False);
            Assert.That(_online.Status, Is.EqualTo(OnlineStatus.InMatch));
            Assert.That(_online.Store.ReadPaused(out _), Is.EqualTo(previous));
            int version = _match.State.Version;
            yield return PlayUntil(s => s.Version > version, 10f);
        }

        // --- tests ---------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TheWaitingRoom_ShowsMembers_AndOnlyStartsWhenAllAreReady()
        {
            yield return OpenRoom("Bruno", "Clara");
            Assert.That(_hud.Q("member-2").Q<Label>(className: "member-name").text, Is.EqualTo("Clara"));
            Assert.That(_board.Preset.PlayerCount, Is.EqualTo(3), "the board on show is the one that will be played");
            Assert.That(_hud.Q<Button>("start-online").enabledSelf, Is.False);
            Assert.That(_hud.Q<Button>("tab-phones").enabledSelf, Is.False);

            uint seed = _online.Room.Seed;
            Press("room-new-map");
            yield return Until(() => _online.Room.Seed != seed, "a new map");
            Assert.That(_board.Board.Seed, Is.EqualTo(_online.Room.Seed));
            Press("more-time");
            yield return Until(() => _guests[0].Client.Room.TurnSeconds == RoomHost.TurnLimits[1], "the time limit");

            Press("remove-2");
            yield return Until(() => _guests[1].Rejected == RejectReason.Removed, "Clara to be removed");
            yield return Until(() => _online.Room.Members.Count == 2, "a free place");
            Press("leave-room");
            Assert.That(_online.Status, Is.EqualTo(OnlineStatus.Offline));
            yield return Until(() => _guests[0].Rejected == RejectReason.RoomClosed, "Bruno to hear about it");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AWholeMatch_IsPlayedOverTheNetwork_AndTheRoomPlaysAgain()
        {
            yield return StartMatch("Bruno", "Clara");
            Assert.That(_match.LocalSeat, Is.EqualTo(0));
            Assert.That(_match.State.Viewer, Is.EqualTo(0), "even the host's own screen gets a filtered copy");
            yield return PlayUntil(s => s.Phase == MatchPhase.Finished, 150f);
            yield return Until(() => _guests.All(g => g.State.Phase == MatchPhase.Finished), "the end for everyone");
            Assert.That(_guests.All(g => !g.Dropped), "nobody was dropped on the way");
            MatchState real = _online.Host.State;
            for (int i = 0; i < 3; i++) Assert.That(_match.State.TotalPoints(i), Is.EqualTo(real.TotalPoints(i)));
            Assert.That(_online.CanResume, Is.False);
            Press("return-to-room");
            yield return Until(() => !_match.IsRunning && _guests.All(g => !g.Client.InMatch), "the waiting room");
            Assert.That(_online.Status, Is.EqualTo(OnlineStatus.InRoom));
        }

        [UnityTest]
        public IEnumerator OnAnotherPlayersTurn_NothingCanBeDone_AndTheHandStaysOnShow()
        {
            yield return StartMatch("Bruno");
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll && s.CurrentPlayer == 1 && s.Players[0].Hand.Total > 0);
            yield return null;
            Assert.That(_hud.Q<Button>("roll-dice").enabledSelf, Is.False);
            Assert.That(Has("show-hand"), Is.False, "nobody has to hide a screen of their own");
            Assert.That(_hud.Q<Label>("prompt").text, Is.EqualTo("Waiting for Bruno"));
            int shown = _board.Catalog.Resources.Sum(r => int.Parse(_hud.Q<Label>("hand-" + r.Id.Value).text));
            Assert.That(shown, Is.EqualTo(_match.State.Players[0].Hand.Total));

            yield return Until(() => !_match.AwaitsAnswer, "earlier answers");
            _guests.Clear(); // Bruno thinks
            int version = _match.State.Version;
            _match.Submit(new RollDice(1)); // a changed client asking in Bruno's name
            yield return Until(() => !_match.AwaitsAnswer, "the refusal");
            Assert.That(_match.State.Phase == MatchPhase.Roll ? version : -1, Is.EqualTo(_match.State.Version));
        }

        [UnityTest]
        public IEnumerator OffersReachThePlayersAsked_AndCanBeWithdrawn()
        {
            yield return StartMatch("Bruno", "Clara");
            yield return PlayUntil(s => s.Phase == MatchPhase.Main && s.CurrentPlayer == 0 && s.Offers.Count == 0
                                        && s.Players[0].Hand.Total > 0 && !_match.AwaitsAnswer);
            int give = Enumerable.Range(0, 5).First(r => _match.State.Players[0].Hand[r] > 0);
            _match.Submit(new OfferTrade(0, Bundle.Of(give, 1), Bundle.Of((give + 1) % 5, 1), new[] { 1, 2 }));
            yield return Until(() => Has("withdraw-offer"), "the own offer");
            yield return Until(() => _guests.All(g => g.State.OfferFor(g.Client.Seat) != null), "both to be asked at once");
            Press("withdraw-offer");
            yield return Until(() => _guests.All(g => g.State.Offers.Count == 0), "the withdrawal");
            yield return Until(() => !Has("withdraw-offer"), "the dialog to close");

            yield return PlayUntil(s => s.Phase == MatchPhase.Main && s.CurrentPlayer == 1 && s.Offers.Count == 0 && s.Players[1].Hand.Total > 0);
            Guest bruno = _guests[0];
            yield return Until(() => bruno.State.Version == _match.State.Version, "the same moment");
            give = Enumerable.Range(0, 5).First(r => bruno.State.Players[1].Hand[r] > 0);
            bruno.Client.Submit(new OfferTrade(1, Bundle.Of(give, 1), Bundle.Of((give + 1) % 5, 1), new[] { 0 }));
            yield return Until(() => Has("decline-offer"), "Bruno's offer");
            Press("decline-offer");
            yield return Until(() => bruno.State.Offers.Count == 0, "the answer");
        }

        [UnityTest]
        public IEnumerator ALostGuest_IsShown_AndReturnsToTheSeat()
        {
            yield return StartMatch("Bruno");
            yield return PlayUntil(s => s.Turn > 3);
            Guest bruno = _guests[0];
            string token = bruno.Client.Token, address = _online.Invitation;
            bruno.Link.Stop();
            yield return Until(() => !_online.Presence.Connected[1], "the loss to be noticed");
            yield return null;
            Assert.That(_hud.Q<Label>("presence-1").text, Does.StartWith("Disconnected"));
            _guests.Clear();
            Guest back = Join("Bruno", token, address);
            yield return Until(() => back.State != null, "the return");
            Assert.That(back.Client.Seat, Is.EqualTo(1));
            yield return Until(() => _online.Presence.Connected[1], "the seat to be taken");
            yield return PlayUntil(s => s.Turn > 6);
        }

        [UnityTest]
        public IEnumerator AfterTheHostRestarts_TheMatchContinues([Values(false, true)] bool showsTheBoardBeingBuilt)
        {
            yield return StartMatch("Bruno");
            yield return PlayUntil(s => s.Turn > 5 && s.Phase == MatchPhase.Roll && !_match.AwaitsAnswer);
            string token = _guests[0].Client.Token;
            Object.Destroy(_guests[0].Link.gameObject);
            _guests.Clear();
            byte[] before = MatchSnapshot.Write(_online.Host.State);

            yield return SceneManager.LoadSceneAsync("Board"); // everything in memory is gone, as after a crash
            yield return null;
            Find();
            Object.FindAnyObjectByType<BoardAssembly>().Instant = !showsTheBoardBeingBuilt;
            yield return new WaitForSecondsRealtime(0.7f);
            Press("tab-online");
            Press("resume-hosting");
            yield return Until(() => _match.IsRunning, "the saved match");
            Assert.That(MatchSnapshot.Write(_online.Host.State), Is.EqualTo(before));
            Assert.That(Object.FindAnyObjectByType<BoardAssembly>().Playing, Is.False, "pieces cannot stand on falling tiles");
            Assert.That(_online.Status, Is.EqualTo(OnlineStatus.InMatch));
            Assert.That(Object.FindAnyObjectByType<PieceView>().BuildingCount, Is.EqualTo(_match.State.Buildings.Count));
            Guest back = Join("Bruno", token);
            yield return Until(() => back.State != null, "Bruno's return");
            yield return PlayUntil(s => s.Turn > 8);
        }

        [UnityTest]
        public IEnumerator Joining_ExplainsWhatWentWrong()
        {
            Press("tab-online");
            Press("choose-lan");
            _hud.Q<TextField>("room-address").value = "somewhere";
            Press("join-room");
            Assert.That(_hud.Q<Label>("online-message").text, Does.Contain("192.168"));
            _hud.Q<TextField>("room-address").value = "127.0.0.1:7999";
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Failed to connect to server")); // from the transport
            Press("join-room");
            Assert.That(_online.Status, Is.EqualTo(OnlineStatus.Connecting));
            yield return Until(() => _online.Status == OnlineStatus.Offline, "the attempt to end");
            Assert.That(_hud.Q<Label>("online-message").text, Does.Contain("no answer"));
            Assert.That(Has("join-room"), "a failed connection stays on the LAN page");
        }
    }
}
