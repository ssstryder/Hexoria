using System.Collections;
using System.Linq;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.DevTools;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Match;
using Hexoria.UI.Match;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>Plays matches in the real scene through the real interface.</summary>
    public class MatchSceneTests
    {
        private readonly InputTestFixture _input = new InputTestFixture();
        private BoardSession _board;
        private BoardView _view;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private PlacementController _placement;
        private PieceView _pieces;
        private VisualElement _hud;
        private Mouse _mouse;
        private Camera _camera;

        [UnitySetUp]
        public IEnumerator LoadBoard()
        {
            _input.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            _board = Object.FindAnyObjectByType<BoardSession>();
            _view = Object.FindAnyObjectByType<BoardView>();
            _match = Object.FindAnyObjectByType<MatchSession>();
            _presenter = Object.FindAnyObjectByType<MatchPresenter>();
            _placement = Object.FindAnyObjectByType<PlacementController>();
            _pieces = Object.FindAnyObjectByType<PieceView>();
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _camera = Camera.main;
            _presenter.Instant = true;
            Object.FindAnyObjectByType<BoardAssembly>().Instant = true;
            TestScene.PastTheMenu();
            yield return null; // the panels take their places
            yield return null;
            Object.FindAnyObjectByType<BoardCamera>().Recenter();
            Object.FindAnyObjectByType<BoardCamera>().Snap();
            yield return null;
        }

        [TearDown]
        public void RestoreInput() => _input.TearDown();

        // --- helpers -------------------------------------------------------------------------------------------------

        private void Press(string buttonName)
        {
            var button = _hud.Q<Button>(buttonName);
            Assert.That(button, Is.Not.Null, $"no button '{buttonName}'");
            Assert.That(button.enabledInHierarchy, Is.True, $"'{buttonName}' is disabled");
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private bool Has(string buttonName) => _hud.Q<Button>(buttonName) != null;
        private bool Enabled(string buttonName) => _hud.Q<Button>(buttonName).enabledInHierarchy;
        private string Hand(string resource) => _hud.Q<Label>("hand-" + resource).text;

        private IEnumerator Click(Vector3 world)
        {
            _input.Set(_mouse.position, _camera.WorldToScreenPoint(world));
            yield return null;
            _input.Press(_mouse.leftButton);
            yield return null;
            _input.Release(_mouse.leftButton);
            yield return null;
        }

        private IEnumerator StartMatch(bool hideHands)
        {
            _hud.Q<Toggle>("hide-hands").value = hideHands;
            Press("start-match");
            // The camera eases into the space left by the match interface.
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(_match.IsRunning);
        }

        private IEnumerator PlayUntil(System.Func<MatchState, bool> reached, ulong seed = 1)
        {
            var script = new ScriptedPlayer(seed);
            for (int i = 0; !reached(_match.State); i++)
            {
                Assert.That(i, Is.LessThan(20000));
                Assert.That(_match.State.Phase, Is.Not.EqualTo(MatchPhase.Finished), "ended before the wanted moment");
                _match.Submit(script.Next(_match.State));
                if (i % 25 == 0) yield return null;
            }
            yield return null;
        }

        private void Give(int player, params int[] counts)
        {
            PlayerState p = _match.State.PlayerArray[player];
            _match.State.Bank += p.Hand;
            p.Hand = new Bundle(counts);
            _match.State.Bank -= p.Hand;
        }

        /// <summary>
        /// Puts a player in the main phase with the given hand. An offer that is taken back at once makes the interface read the
        /// edited state through its normal path.
        /// </summary>
        private void MainPhase(int player, params int[] hand)
        {
            MatchState s = _match.State;
            s.CurrentPlayer = player;
            s.Phase = MatchPhase.Main;
            s.CardPlayedThisTurn = false;
            Give(player, 1);
            _match.Submit(new OfferTrade(player, Bundle.Of(0, 1), Bundle.Of(1, 1), new[] { (player + 1) % s.Players.Count }));
            Give(player, hand);
            if (_match.State.Offers.Count > 0) _match.Submit(new CancelTrade(player, s.Offers[0].Id));
            Assert.That(s.Offers, Is.Empty);
        }

        // --- tests ---------------------------------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator StartingWhileTheBoardIsBuilt_WaitsForIt_AndTheSkippingClickPlacesNothing()
        {
            var show = Object.FindAnyObjectByType<BoardAssembly>();
            show.Instant = false;
            _board.Load(_board.FindPreset(4), 9);
            _hud.Q<Toggle>("hide-hands").value = false;
            Press("start-match");
            yield return null;
            Assert.That(show.Playing);
            Assert.That(_placement.SiteCount, Is.EqualTo(0));
            Assert.That(_pieces.GetComponentsInChildren<Transform>().Length, Is.EqualTo(1), "the raiders wait for their tile");

            Vector3 site = _view.WorldPoint(Placement.LegalSettlements(_match.State, 0)[20], _view.Theme.TileTop);
            yield return Click(site);
            Assert.That(show.Playing, Is.False);
            Assert.That(_match.State.Buildings, Is.Empty);
            Assert.That(_placement.SiteCount, Is.GreaterThan(0));
            yield return null; // the raiders are placed after all other updates
            Assert.That(_pieces.GetComponentsInChildren<Transform>().Length, Is.GreaterThan(1));
            yield return new WaitForSecondsRealtime(1f);
            yield return Click(site);
            Assert.That(_match.State.Buildings.Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Setup_CanBePlayedEntirelyWithTheMouse()
        {
            yield return StartMatch(false);
            while (_match.State.IsSetup)
            {
                MatchState s = _match.State;
                int before = _pieces.BuildingCount + _pieces.RoadCount;
                if (s.Phase == MatchPhase.SetupSettlement)
                {
                    Assert.That(_placement.SiteCount, Is.EqualTo(Placement.LegalSettlements(s, s.CurrentPlayer).Count));
                    VertexCoord site = Placement.LegalSettlements(s, s.CurrentPlayer)[0];
                    yield return Click(_view.WorldPoint(site, _view.Theme.TileTop));
                    Assert.That(s.Buildings.ContainsKey(site), "the clicked corner was built");
                }
                else
                {
                    EdgeCoord site = Placement.LegalRoads(s, s.CurrentPlayer)[0];
                    yield return Click(_view.WorldPoint(site, _view.Theme.TileTop));
                    Assert.That(s.Roads.ContainsKey(site), "the clicked edge was built");
                }
                Assert.That(_pieces.BuildingCount + _pieces.RoadCount, Is.EqualTo(before + 1));
            }
            Assert.That(_match.State.Phase, Is.EqualTo(MatchPhase.Roll));
            Assert.That(Enabled("roll-dice"));
            Assert.That(_placement.SiteCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PiecesHaveTheirOwnersColour()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => !s.IsSetup);
            foreach (var building in _match.State.Buildings)
            {
                Assert.That(_pieces.TryGetBuilding(building.Key, out TeamPiece piece));
                Assert.That(piece.TeamMaterial, Is.EqualTo(_pieces.Theme.Teams[building.Value.Player].Material));
                Assert.That(piece.transform.position.y, Is.EqualTo(_view.Theme.TileTop).Within(0.001f));
            }
        }

        [UnityTest]
        public IEnumerator WholeMatches_StayInStepWithTheBoard([Values(2, 6)] int players)
        {
            _board.Load(_board.FindPreset(players), 5);
            yield return StartMatch(true);
            var script = new ScriptedPlayer(8);
            for (int i = 0; _match.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(20000));
                _match.Submit(script.Next(_match.State));
                Assert.That(_pieces.RoadCount, Is.EqualTo(_match.State.Roads.Count));
                Assert.That(_pieces.BuildingCount, Is.EqualTo(_match.State.Buildings.Count));
                Assert.That(_pieces.RaiderHex, Is.EqualTo(_match.State.Raider));
                if (i % 50 == 0) yield return null;
            }
            yield return null;
            Assert.That(Has("leave-finished"), "the victory dialog is open");
            Press("leave-finished");
            yield return null;
            Assert.That(_match.IsRunning, Is.False);
            Assert.That(_pieces.RoadCount + _pieces.BuildingCount, Is.Zero);
            Assert.That(_hud.Q("map-panel").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
        }

        [UnityTest]
        public IEnumerator Dice_ShowTheRolledFaces()
        {
            var dice = Object.FindAnyObjectByType<DiceView>();
            for (int a = 1; a <= 6; a++)
                for (int b = 1; b <= 6; b++)
                {
                    dice.Show(a, b);
                    Assert.That((DiceView.TopFace(dice.Dice.a), DiceView.TopFace(dice.Dice.b)), Is.EqualTo((a, b)));
                }
            yield return dice.Throw(2, 5);
            Assert.That((DiceView.TopFace(dice.Dice.a), DiceView.TopFace(dice.Dice.b)), Is.EqualTo((2, 5)));
        }

        [UnityTest]
        public IEnumerator Rolling_WaitsForTheDice_BeforeAnythingElseReacts()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            // The hand and the score rows already know the result inside the rules, so they are what could give it away.
            // This building gets paid by whatever number is rolled except seven.
            foreach (var tile in _match.State.Board.Tiles)
                for (int i = 0; i < 6; i++) _match.State.BuildingMap[tile.Coord.Corner(i)] = new Building(_match.State.CurrentPlayer, BuildingKind.City);
            string Numbers() => string.Join("|", _hud.Q("hand").Query<Label>().ToList().Concat(_hud.Q("scores").Query<Label>().ToList()).Select(l => l.text));
            string before = Numbers();
            _presenter.Instant = false;
            Press("roll-dice");
            yield return null;
            Assert.That(_presenter.Busy);
            Assert.That(Numbers(), Is.EqualTo(before), "hands and scores wait for the dice");
            Assert.That(Enabled("end-turn") || Enabled("open-trade") || Enabled("roll-dice"), Is.False);
            Assert.That(_hud.Q<Label>("dice-result").text, Is.Empty, "the result is not shown early");
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.That(_presenter.Busy, Is.False);
            if (_match.State.DieA + _match.State.DieB != 7) Assert.That(Numbers(), Is.Not.EqualTo(before));
            Assert.That(_hud.Q<Label>("dice-result").text, Is.EqualTo((_match.State.DieA + _match.State.DieB).ToString()));
        }

        [UnityTest]
        public IEnumerator Hands_StayHiddenUntilTheNextPlayerConfirms()
        {
            yield return StartMatch(true);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            var seats = Object.FindAnyObjectByType<MatchHud>().Seats;
            int first = _match.State.CurrentPlayer, second = (first + 1) % 4;
            Give(first, 1, 2, 3);
            Give(second, 0, 0, 0, 5);
            _match.State.Phase = MatchPhase.Main;
            _match.Submit(new EndTurn(first));
            yield return null;
            Assert.That(seats.Viewer, Is.EqualTo(SeatGuard.Nobody));
            foreach (string r in new[] { "timber", "clay", "grain", "wool", "ore" }) Assert.That(Hand(r), Is.EqualTo("–"));
            Assert.That(Enabled("roll-dice"), Is.False);
            Press("show-hand");
            yield return null;
            Assert.That(seats.Viewer, Is.EqualTo(second));
            Assert.That(Hand("wool"), Is.EqualTo("5"));
            Assert.That(Enabled("roll-dice"));
        }

        [UnityTest]
        public IEnumerator Building_FromTheActionBar_UsesTheMouse_AndPays()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MainPhase(0, 1, 1);
            Assert.That(Enabled("build-road"));
            Assert.That(Enabled("build-city"), Is.False);
            Press("build-road");
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road));
            Press("build-road");
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.None), "pressing again puts it away");
            Press("build-road");
            EdgeCoord edge = Placement.LegalRoads(_match.State, 0)[0];
            yield return Click(_view.WorldPoint(edge, _view.Theme.TileTop));
            Assert.That(_match.State.Roads[edge], Is.Zero);
            Assert.That(_match.State.Players[0].Hand.IsEmpty);
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.None), "no resources left for another");
            Assert.That(Enabled("build-road"), Is.False);
        }

        [UnityTest]
        public IEnumerator BankTrade_ThroughTheDialog()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MainPhase(0, 8);
            int ratio = _match.State.BankRatioFor(0, 0);
            Press("open-trade");
            yield return null;
            Assert.That(Enabled("trade-bank"), Is.False);
            Press("get-4-more");
            for (int i = 0; i < ratio; i++)
            {
                Assert.That(Enabled("trade-bank"), Is.False);
                Press("give-0-more");
            }
            Press("trade-bank");
            yield return null;
            Assert.That(_match.State.Players[0].Hand, Is.EqualTo(new Bundle(8 - ratio, 0, 0, 0, 1)));
            Assert.That(Hand("ore"), Is.EqualTo("1"));
            Assert.That(Has("trade-bank"), Is.False, "the dialog closes");
        }

        [UnityTest]
        public IEnumerator Offer_Counteroffer_AndAcceptance_ThroughTheDialogs()
        {
            yield return StartMatch(true);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            Object.FindAnyObjectByType<MatchHud>().Seats.HidesHands = false;
            MainPhase(0, 3);
            Object.FindAnyObjectByType<MatchHud>().Seats.HidesHands = true;
            Give(1, 0, 2);
            Press("open-trade");
            yield return null;
            foreach (int other in new[] { 2, 3 }) _hud.Q<Toggle>("partner-" + other).value = false;
            Press("give-0-more");
            Press("get-1-more");
            Press("send-offer");
            yield return null;
            Assert.That(_match.State.SeatToAct, Is.EqualTo(1));
            Assert.That(Has("accept-offer"), Is.False, "covered until player 1 sits down");
            Press("show-hand");
            yield return null;
            Press("counter-offer");
            yield return null;
            Press("get-0-more"); // asks for two timber instead of one
            Press("send-offer");
            yield return null;
            Assert.That(_match.State.SeatToAct, Is.Zero);
            Press("show-hand");
            yield return null;
            Press("accept-offer");
            yield return null;
            Assert.That(_match.State.Players[0].Hand, Is.EqualTo(new Bundle(1, 1)));
            Assert.That(_match.State.Players[1].Hand, Is.EqualTo(new Bundle(2, 1)));
        }

        [UnityTest]
        public IEnumerator Discarding_ThenRobbingAChosenPlayer()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MatchState state = _match.State;
            Give(0);
            Give(1, 9);
            Give(2, 1);
            Give(3);
            // As if player 0 had just rolled a seven.
            state.CurrentPlayer = 0;
            state.PlayerArray[1].MustDiscard = 4;
            state.PlayerArray[2].MustDiscard = 0;
            state.PlayerArray[3].MustDiscard = 1;
            Give(3, 1);
            state.PhaseAfterRaider = MatchPhase.Main;
            state.Phase = MatchPhase.Discard;
            _match.Submit(new DiscardResources(3, Bundle.Of(0, 1)));
            yield return null;
            Assert.That(Enabled("confirm-discard"), Is.False);
            for (int i = 0; i < 4; i++) Press("discard-0-more");
            Assert.That(Enabled("discard-0-more"), Is.False, "no more than needed");
            Press("confirm-discard");
            yield return null;
            Assert.That(state.Players[1].Hand, Is.EqualTo(Bundle.Of(0, 5)));
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Raider));

            HexCoord target = state.Board.Topology.Hexes.First(h => h != state.Raider);
            foreach (VertexCoord v in state.Buildings.Keys.ToArray()) state.BuildingMap.Remove(v);
            state.BuildingMap[target.Corner(0)] = new Building(1, BuildingKind.Settlement);
            state.BuildingMap[target.Corner(2)] = new Building(2, BuildingKind.Settlement);
            yield return Click(_view.WorldCenter(target, _view.Theme.TileTop));
            Assert.That(state.Phase, Is.EqualTo(MatchPhase.MoveRaider), "waits for the choice");
            Press("rob-2");
            yield return null;
            Assert.That(state.Raider, Is.EqualTo(target));
            Assert.That(state.Players[2].Hand.IsEmpty);
            Assert.That(state.Players[0].Hand.Total, Is.EqualTo(1));
            Assert.That(state.Phase, Is.EqualTo(MatchPhase.Main));
        }

        [UnityTest]
        public IEnumerator EveryCard_CanBePlayedThroughItsDialog()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MatchRules rules = _match.State.Rules;
            for (int card = 0; card < rules.Cards.Count; card++)
            {
                CardEffect effect = rules.Cards[card].Effect;
                _match.State.PlayerArray[0].CardList.Clear();
                _match.State.PlayerArray[0].CardList.Add(card);
                _match.State.FreeRoads = 0;
                Give(1, 0, 0, 0, 0, 3);
                MainPhase(0);
                yield return null;
                if (effect == CardEffect.VictoryPoints)
                {
                    Assert.That(Has("card-" + card), Is.False, "nothing to press");
                    continue;
                }
                Press("card-" + card);
                yield return null;
                switch (effect)
                {
                    case CardEffect.TakeFromBank:
                        Press("take-0-more");
                        Press("take-4-more");
                        Press("confirm-take");
                        Assert.That(_match.State.Players[0].Hand, Is.EqualTo(new Bundle(1, 0, 0, 0, 1)));
                        break;
                    case CardEffect.LevyResource:
                        Press("levy-4");
                        Assert.That(_match.State.Players[0].Hand[4], Is.GreaterThanOrEqualTo(2));
                        break;
                    case CardEffect.FreeRoads:
                        Press("play-card");
                        Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road));
                        break;
                    case CardEffect.MoveRaider:
                        Press("play-card");
                        Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Raider));
                        break;
                }
                Assert.That(_match.State.Players[0].Cards, Is.Empty);
                yield return null;
            }
        }

        private VisualElement HandCard(int resource, int copy) => _hud.Q($"hand-card-{resource}-{copy}");

        private static void ClickCard(VisualElement card)
        {
            using (ClickEvent click = ClickEvent.GetPooled())
            {
                click.target = card;
                card.SendEvent(click);
            }
        }

        [UnityTest]
        public IEnumerator TheHand_IsOneCardForEveryResource_AndACardStartsATrade()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MainPhase(0, 2, 0, 3, 0, 1);
            yield return null;
            Assert.That(_hud.Q("hand").Query(className: "hand-slot").ToList().Count(c => c.name.StartsWith("hand-card-")), Is.EqualTo(6));
            Assert.That(HandCard(0, 1), Is.Not.Null);
            Assert.That(HandCard(0, 2), Is.Null);
            Assert.That(HandCard(1, 0), Is.Null);

            ClickCard(HandCard(2, 0));
            yield return null;
            Assert.That(Has("trade-bank"), "pressing a card opens the trade");
            Assert.That(HandCard(2, 0).ClassListContains("hand-slot--raised"), "the pressed card is part of the offer");
            Assert.That(HandCard(2, 1).ClassListContains("hand-slot--raised"), Is.False);
            for (int i = 0; i < 5; i++) ClickCard(HandCard(2, 1));
            Assert.That(HandCard(2, 2).ClassListContains("hand-slot--raised"), "every card of this kind is offered");
            Press("give-2-less");
            Assert.That(HandCard(2, 2).ClassListContains("hand-slot--raised"), Is.False);
            Press("get-1-more");
            Press("send-offer");
            yield return null;
            Assert.That(_match.State.Offers.Single().Give, Is.EqualTo(new Bundle(0, 0, 2, 0, 0)));
            Assert.That(_match.State.Offers.Single().Want, Is.EqualTo(new Bundle(0, 1, 0, 0, 0)));
            Assert.That(HandCard(2, 0) == null || !HandCard(2, 0).ClassListContains("hand-slot--raised"), "nothing stays lifted");
        }

        [UnityTest]
        public IEnumerator ACoveredHand_ShowsOnlyBacks()
        {
            yield return StartMatch(true);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll && s.Turn > 6 && s.Players[s.CurrentPlayer].Hand.Total > 0);
            yield return null;
            PlayerState next = _match.State.Players[_match.State.SeatToAct];
            VisualElement hand = _hud.Q("hand");
            Assert.That(Has("show-hand"));
            Assert.That(hand.Query("hand-back").ToList().Count, Is.EqualTo(next.Hand.Total + next.Cards.Count));
            Assert.That(hand.Query(className: "hand-slot").ToList().TrueForAll(c => c.name == "hand-back"), "no card shows what it is");
            Assert.That(hand.Query(className: "hand-slot--back").ToList().Count, Is.EqualTo(next.Hand.Total + next.Cards.Count));
            Press("show-hand");
            yield return null;
            Assert.That(hand.Query("hand-back").ToList(), Is.Empty);
        }

        [UnityTest]
        public IEnumerator Cards_StayInTheirPlace_WithAVeryLargeHand()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MainPhase(0, 6, 6, 6, 6, 6);
            yield return null;
            yield return null;
            Rect actions = _hud.Q("actions").worldBound, log = _hud.Q("match-log").worldBound;
            float width = HandCard(0, 0).layout.width;
            foreach (VisualElement card in _hud.Q("hand").Query(className: "hand-slot").ToList())
            {
                float left = _hud.Q("hand").worldBound.xMin + card.style.translate.value.x.value;
                Assert.That(left, Is.GreaterThanOrEqualTo(log.xMax - 1f), card.name);
                Assert.That(left + width, Is.LessThanOrEqualTo(actions.xMin + 1f), card.name);
            }
        }

        [UnityTest]
        public IEnumerator Leaving_NeedsConfirmation_AndWorksDuringAForcedDialog()
        {
            yield return StartMatch(true);
            yield return PlayUntil(s => s.Turn == 3 && s.Phase == MatchPhase.Roll);
            Assert.That(Has("show-hand"));
            Press("leave-match");
            Press("close-dialog");
            yield return null;
            Assert.That(_match.IsRunning);
            Assert.That(Has("show-hand"), "the hand-over dialog is back");
            Press("leave-match");
            Press("confirm-leave");
            yield return null;
            Assert.That(_match.IsRunning, Is.False);
        }

        [UnityTest]
        public IEnumerator Leaving_StaysOpen_WhenTheDiceLand()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            _presenter.Instant = false;
            Press("roll-dice");
            yield return null;
            Press("leave-match");
            yield return new WaitForSecondsRealtime(1.8f);
            Assert.That(_presenter.Busy, Is.False);
            Assert.That(Has("confirm-leave"));
            Press("confirm-leave");
            yield return null;
            Assert.That(_match.IsRunning, Is.False);
        }

        [UnityTest]
        public IEnumerator FreeRoads_CanBePlacedOnTheBoardBeforeTheRoll()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MatchState state = _match.State;
            int card = Enumerable.Range(0, state.Rules.Cards.Count).First(c => state.Rules.Cards[c].Effect == CardEffect.FreeRoads);
            state.PlayerArray[0].CardList.Clear();
            state.PlayerArray[0].CardList.Add(card);
            MainPhase(state.Players.Count - 1);
            _match.Submit(new EndTurn(state.Players.Count - 1));
            Assert.That(state.Phase, Is.EqualTo(MatchPhase.Roll));
            yield return null;
            int roads = state.Roads.Count;
            Press("card-" + card);
            Press("play-card");
            yield return null;
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road));
            Assert.That(Enabled("roll-dice"), "rolling stays possible");
            for (int i = 0; i < 2; i++)
            {
                EdgeCoord site = Placement.LegalRoads(state, 0)[0];
                yield return Click(_view.WorldPoint(site, _view.Theme.TileTop));
                yield return null;
            }
            Assert.That(state.Roads.Count, Is.EqualTo(roads + 2));
            Assert.That(state.Phase, Is.EqualTo(MatchPhase.Roll));
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.None));
        }

        [UnityTest]
        public IEnumerator FreeRoads_LeaveOtherBuildingPossible()
        {
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            MatchState state = _match.State;
            state.BuildingMap.Clear();
            state.RoadMap.Clear();
            VertexCoord home = HexCoord.Zero.Corner(0);
            state.BuildingMap[home] = new Building(0, BuildingKind.Settlement);
            state.RoadMap[HexCoord.Zero.Edge(1)] = 0; // corners 0 and 1
            state.RoadMap[HexCoord.Zero.Edge(2)] = 0; // corners 1 and 2
            int card = Enumerable.Range(0, state.Rules.Cards.Count).First(c => state.Rules.Cards[c].Effect == CardEffect.FreeRoads);
            state.PlayerArray[0].CardList.Clear();
            state.PlayerArray[0].CardList.Add(card);
            MainPhase(0, 1, 1, 1, 1);
            Press("card-" + card);
            Press("play-card");
            yield return null;
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road));
            Assert.That(Enabled("build-road"), Is.False, "the free road is already in hand, so the button would do nothing");
            Press("build-settlement");
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Settlement));
            Assert.That(Enabled("build-road"));
            Press("build-settlement");
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road), "putting it away returns to the free road");
            Press("build-settlement");
            VertexCoord site = HexCoord.Zero.Corner(2);
            yield return Click(_view.WorldPoint(site, _view.Theme.TileTop));
            Assert.That(state.Buildings.ContainsKey(site));
            Assert.That(_placement.Tool, Is.EqualTo(BuildTool.Road));
            Assert.That(state.FreeRoads, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Names_CannotFormatTheInterface()
        {
            _hud.Q<TextField>("player-name-0").value = "<size=99>A";
            yield return StartMatch(false);
            foreach (TextElement text in _hud.Query<TextElement>().ToList())
                if (text.text.Contains("<size")) Assert.That(text.enableRichText, Is.False, text.name + " " + text.text);
            Assert.That(_hud.Q("scores").Query<Label>().ToList().Any(l => l.text == "<size=99>A"));
        }

        [UnityTest]
        public IEnumerator TurningTheInterfaceOff_ReleasesTheBoard()
        {
            yield return StartMatch(true);
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll && s.Turn > 1);
            Assert.That(_placement.Locked);
            Object.FindAnyObjectByType<MatchHud>().enabled = false;
            Assert.That(_placement.Locked, Is.False);
        }

        [UnityTest]
        public IEnumerator Names_AreCleanedUp()
        {
            _hud.Q<TextField>("player-name-0").value = "Ana";
            _hud.Q<TextField>("player-name-1").value = " Ana ";
            _hud.Q<TextField>("player-name-2").value = "   ";
            yield return StartMatch(false);
            Assert.That(_match.State.Players.Select(p => p.Name), Is.EqualTo(new[] { "Ana", "Ana 2", "Player 3", "Player 4" }));
        }

        [UnityTest]
        public IEnumerator Interface_StaysOnScreen_WithSixPlayers()
        {
            _board.Load(_board.FindPreset(6), 5);
            yield return null;
            yield return null;
            Inside("map-panel");
            yield return StartMatch(false);
            yield return PlayUntil(s => s.Turn > 40 && s.Phase == MatchPhase.Main);
            yield return null;
            foreach (string part in new[] { "scores", "leave-match", "action-bar", "actions", "prompt" }) Inside(part);
        }

        private void Inside(string part)
        {
            Rect screen = _hud.Q("hud").worldBound, bound = _hud.Q(part).worldBound;
            Assert.That(bound.height, Is.GreaterThan(1f), part);
            Assert.That(bound.xMin >= screen.xMin && bound.xMax <= screen.xMax && bound.yMin >= screen.yMin && bound.yMax <= screen.yMax,
                $"{part} {bound} leaves the screen {screen}");
        }
    }
}
