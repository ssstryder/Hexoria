using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hexoria.Core.Board;
using Hexoria.Core.Hex;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Input;
using Hexoria.Presentation.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>Runs the real scene and drives it with simulated devices, the way a player would.</summary>
    public class BoardSceneTests
    {
        // Held rather than inherited: NUnit runs an inherited SetUp after UnitySetUp, too late for the scene to use it.
        private readonly InputTestFixture _input = new InputTestFixture();
        private BoardSession _session;
        private BoardView _view;
        private TileSelector _selector;
        private BoardCamera _rig;
        private Camera _camera;
        private VisualElement _hud;
        private Mouse _mouse;
        private Keyboard _keyboard;

        [UnitySetUp]
        public IEnumerator LoadBoard()
        {
            _input.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            _session = Object.FindAnyObjectByType<BoardSession>();
            _view = Object.FindAnyObjectByType<BoardView>();
            _view.Assembly.Instant = true;
            TestScene.PastTheMenu();
            _selector = Object.FindAnyObjectByType<TileSelector>();
            _rig = Object.FindAnyObjectByType<BoardCamera>();
            _camera = Camera.main;
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            yield return null; // the panels take their places
            yield return null;
            _rig.Recenter();
            _rig.Snap();
            yield return null;
        }

        [TearDown]
        public void RestoreInput() => _input.TearDown();

        private Vector2 ScreenOf(HexCoord hex) => _camera.WorldToScreenPoint(_view.WorldCenter(hex, _view.Theme.TileTop));

        /// <summary>Ends with a free frame: simulated keys changed within one frame would inherit each other's old state.</summary>
        private IEnumerator Hold(UnityEngine.InputSystem.Controls.KeyControl key, float seconds)
        {
            _input.Press(key);
            yield return null;
            if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
            _input.Release(key);
            yield return null;
        }

        private IEnumerator Click(Vector2 at)
        {
            _input.Set(_mouse.position, at);
            yield return null;
            _input.Press(_mouse.leftButton);
            yield return null;
            _input.Release(_mouse.leftButton);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryPreset_ShowsExactlyItsPieces()
        {
            foreach (BoardPreset preset in _session.Catalog.BoardPresets)
            {
                _session.Load(preset, 11);
                yield return null;
                BoardState board = _session.Board;
                int numbered = board.Tiles.Count(t => t.IsProducing);
                int reefs = board.Topology.SurroundingSea(1).Count - board.Harbors.Count - _view.OpenWater.Count;
                Assert.That(_view.PieceCount, Is.EqualTo(board.Tiles.Count + numbered + reefs + 2 * board.Harbors.Count));
                Assert.That(_view.OpenWater, Is.Not.Empty, "the dice need somewhere to float");

                int[] shown = Object.FindObjectsByType<NumberTokenView>().Select(t => int.Parse(t.Text)).OrderBy(n => n).ToArray();
                Assert.That(shown, Is.EqualTo(board.Tiles.Where(t => t.IsProducing).Select(t => t.Number).OrderBy(n => n)));
            }
        }

        [UnityTest]
        public IEnumerator Rebuilding_ReusesObjectsInsteadOfLeakingThem()
        {
            // Variant choice differs per seed, so pools grow at first. Repeating the same maps must add nothing.
            for (uint seed = 0; seed < 5; seed++) _session.Load(_session.Preset, seed);
            yield return null;
            int before = _view.transform.childCount;
            for (int round = 0; round < 3; round++)
                for (uint seed = 0; seed < 5; seed++) _session.Load(_session.Preset, seed);
            yield return null;
            Assert.That(_view.transform.childCount, Is.EqualTo(before));
            foreach (HarborPlaqueView sign in Object.FindObjectsByType<HarborPlaqueView>())
                Assert.That(sign.transform.Find("Symbol").childCount, Is.LessThanOrEqualTo(1));
        }

        [UnityTest]
        public IEnumerator TheSea_FillsTheView_WhereverTheCameraGoes([Values(2, 4, 6)] int players, [Values(0.5f, 1.78f, 3.5f)] float aspect)
        {
            _camera.aspect = aspect; // from a tall window to a very wide one
            _session.Load(_session.FindPreset(players), 5);
            yield return null;
            var water = new Plane(Vector3.up, Vector3.up * _view.Theme.SeaTop);
            float reach = 0.86f * _view.Theme.Sea.Extent; // the sides of the sea are nearer than its corners
            Bounds land = _view.LandBounds;
            Vector3[] pivots = { land.center, land.min, land.max, new Vector3(land.min.x, 0f, land.max.z), new Vector3(land.max.x, 0f, land.min.z) };
            foreach (float zoom in new[] { 0f, 0.5f, 1f })
                foreach (float yaw in new[] { 0f, 50f, 135f, 260f })
                    foreach (Vector3 pivot in pivots)
                    {
                        _rig.SetYaw(yaw);
                        _rig.Focus(pivot, zoom);
                        _rig.Snap();
                        yield return null;
                        for (int corner = 0; corner < 4; corner++)
                        {
                            Ray ray = _camera.ViewportPointToRay(new Vector3(corner & 1, corner >> 1));
                            Assert.That(water.Raycast(ray, out float distance), $"no horizon: zoom {zoom}, turned {yaw}");
                            Assert.That(distance, Is.LessThan(_camera.farClipPlane));
                            Vector3 hit = ray.GetPoint(distance);
                            Assert.That(Vector2.Distance(new Vector2(hit.x, hit.z), _view.Sea.Center), Is.LessThan(reach));
                        }
                    }
        }

        [UnityTest]
        public IEnumerator TheSea_HasNoGaps_AndEverythingFacesUp([Values(2, 3, 4, 5, 6)] int players)
        {
            _session.Load(_session.FindPreset(players), 5);
            yield return null;
            foreach (string part in new[] { "Water", "Beach" })
            {
                Mesh mesh = _view.transform.Find(part).GetComponent<MeshFilter>().sharedMesh;
                Vector3[] at = mesh.vertices;
                int[] t = mesh.triangles;
                Assert.That(t.Length / 3, Is.InRange(500, 130000), part);
                for (int i = 0; i < t.Length; i += 3)
                    Assert.That(Vector3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]).y, Is.GreaterThan(-1e-5f), part + " faces up");
                if (part == "Beach") continue;

                // Every side of a facet has a neighbour, except along the far end of the sea.
                var sides = new Dictionary<(int, int), int>();
                for (int i = 0; i < t.Length; i++)
                {
                    int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1];
                    (int, int) side = a < b ? (a, b) : (b, a);
                    sides.TryGetValue(side, out int seen);
                    sides[side] = seen + 1;
                }
                foreach (KeyValuePair<(int a, int b), int> side in sides)
                {
                    if (side.Value == 2) continue;
                    Assert.That(side.Value, Is.EqualTo(1));
                    Assert.That(Vector3.Distance(at[side.Key.a], _view.LandBounds.center), Is.GreaterThan(0.8f * _view.Theme.Sea.Extent), "a gap in the sea");
                }
            }
        }

        [UnityTest]
        public IEnumerator Animals_StayOnTheirTiles_WithTheirFeetOnTheGround()
        {
            int walked = 0;
            for (uint seed = 1; seed <= 3; seed++)
            {
                _session.Load(_session.FindPreset(6), seed);
                yield return null;
                Physics.SyncTransforms();
                foreach (Wanderer animal in _view.GetComponentsInChildren<Wanderer>())
                {
                    Transform tile = animal.transform.parent.parent;
                    Assert.That(animal.Stops, Is.GreaterThanOrEqualTo(2), animal.name + " has somewhere to go");
                    float highest = float.MinValue, lowest = float.MaxValue;
                    for (float time = 0f; time < 90f; time += 0.31f)
                    {
                        animal.Pose(time);
                        Vector3 at = animal.transform.position, inTile = tile.InverseTransformPoint(at);
                        float middle = new Vector2(inTile.x, inTile.z).magnitude;
                        Assert.That(middle, Is.InRange(0.36f, 0.88f), animal.name + " keeps off the number and the rim");
                        Assert.That(tile.GetComponentInChildren<MeshCollider>().Raycast(new Ray(at + Vector3.up, Vector3.down), out RaycastHit ground, 2f));
                        highest = Mathf.Max(highest, at.y - ground.point.y);
                        lowest = Mathf.Min(lowest, at.y - ground.point.y);
                    }
                    Assert.That(lowest, Is.GreaterThan(-0.025f), animal.name + " walks through something");
                    Assert.That(highest, Is.LessThan(0.09f), animal.name + " floats");
                    walked++;
                }
            }
            Assert.That(walked, Is.GreaterThan(20));
        }

        [UnityTest]
        public IEnumerator Sheep_NeverWalkThroughEachOther([Values(1u, 2u, 3u)] uint seed)
        {
            _session.Load(_session.FindPreset(6), seed);
            yield return null;
            int pairs = 0;
            foreach (IGrouping<Transform, Wanderer> flock in _view.GetComponentsInChildren<Wanderer>()
                .Where(w => w.name.StartsWith("LIFE_Sheep")).GroupBy(w => w.transform.parent))
            {
                Wanderer[] sheep = flock.ToArray();
                for (float time = 0f; time < 400f; time += 0.4f)
                {
                    foreach (Wanderer s in sheep) s.Pose(time);
                    for (int a = 0; a < sheep.Length; a++)
                        for (int b = 0; b < a; b++, pairs++)
                            // Nose, middle and rump of one against those of the other. A sheep is 0.12 wide.
                            foreach (float i in new[] { 0.06f, 0f, -0.02f })
                                foreach (float j in new[] { 0.06f, 0f, -0.02f })
                                    Assert.That(Vector3.Distance(sheep[a].transform.TransformPoint(0f, 0f, i), sheep[b].transform.TransformPoint(0f, 0f, j)),
                                        Is.GreaterThan(0.10f), $"{sheep[a].transform.parent.parent.name} at {time} s");
                }
            }
            Assert.That(pairs, Is.GreaterThan(1000));
        }

        [UnityTest]
        public IEnumerator Life_Moves_AndNeverGetsInTheWay()
        {
            var life = Object.FindAnyObjectByType<BoardLife>();
            LifePart[] parts = Object.FindObjectsByType<LifePart>();
            Assert.That(parts.Length, Is.EqualTo(life.PartCount), "all of it runs on one clock");
            Assert.That(parts.SelectMany(p => p.GetComponentsInChildren<Collider>()), Is.Empty, "nothing of it can be clicked");
            foreach (System.Type kind in new[] { typeof(Wanderer), typeof(Flyer), typeof(Spinner), typeof(Drifter), typeof(Floater) })
                Assert.That(parts.Any(p => p.GetType() == kind), kind.Name);

            Matrix4x4[] before = parts.Select(p => p.transform.localToWorldMatrix).ToArray();
            yield return new WaitForSeconds(1f);
            int moved = parts.Where((p, i) => p.transform.localToWorldMatrix != before[i]).Count();
            Assert.That(moved, Is.GreaterThan(parts.Length / 3));

            // Boats keep clear of harbour signs, rocks and the dice.
            Floater[] sailing = parts.OfType<Floater>().Where(b => b.name.StartsWith("LIFE_SailingBoat")).ToArray();
            Assert.That(sailing, Is.Not.Empty);
            foreach (Floater boat in sailing)
                for (float time = 0f; time < 600f; time += 5f)
                {
                    boat.Pose(time);
                    Vector3 at = boat.transform.position;
                    Assert.That(_view.Sea.DistanceToCoast(new Vector2(at.x, at.z)), Is.GreaterThan(1.6f));
                }
        }

        [UnityTest]
        public IEnumerator ANewMap_BuildsItself_AndAClickSkipsTheShow()
        {
            BoardAssembly show = _view.Assembly;
            show.Instant = false;
            _session.Load(_session.Preset, 5);
            Assert.That(show.Playing);
            Vector2 tile = ScreenOf(_session.Board.Tiles[0].Coord);
            Assert.That(_selector.TryPick(tile, out _), Is.False, "nothing to pick while tiles fall");
            Assert.That(_view.GetComponentsInChildren<NumberTokenView>().Length, Is.EqualTo(0), "numbers come after their tiles");

            yield return Click(tile);
            Assert.That(show.Playing, Is.False);
            Assert.That(_selector.Selected.HasValue, Is.False, "the click only skipped");
            AssertEverythingStands();

            _session.Load(_session.FindPreset(6), 6);
            yield return null;
            _session.Load(_session.FindPreset(2), 7); // replaced while it was still being built
            float end = Time.realtimeSinceStartup + 20f;
            while (show.Playing)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end));
                yield return null;
            }
            AssertEverythingStands();
            Assert.That(Object.FindAnyObjectByType<BoardLife>().PartCount, Is.EqualTo(Object.FindObjectsByType<LifePart>().Length),
                "life also reaches tiles that were hidden at first");
        }

        private void AssertEverythingStands()
        {
            foreach (BoardTile tile in _session.Board.Tiles)
                Assert.That(_view.GetComponentsInChildren<MeshCollider>().Any(c =>
                    Vector3.Distance(c.transform.position, _view.WorldCenter(tile.Coord, 0f)) < 0.001f && Vector3.Angle(c.transform.up, Vector3.up) < 0.1f));
            Assert.That(_view.GetComponentsInChildren<NumberTokenView>().Length, Is.EqualTo(_session.Board.Tiles.Count(t => t.IsProducing)));
            foreach (Transform part in _view.transform)
                if (part.gameObject.activeSelf) Assert.That(part.localScale, Is.EqualTo(Vector3.one), part.name);
        }

        [UnityTest]
        public IEnumerator Clicking_EveryTile_SelectsThatTile_AndShowsItsDetails()
        {
            foreach (BoardTile tile in _session.Board.Tiles)
            {
                yield return Click(ScreenOf(tile.Coord));
                Assert.That(_selector.Selected, Is.EqualTo((HexCoord?)tile.Coord));
                Assert.That(_hud.Q<Label>("tile-name").text, Is.EqualTo(_session.Catalog.GetTerrain(tile.Terrain).DisplayName));
                if (tile.IsProducing) Assert.That(_hud.Q<Label>("tile-number").text, Is.EqualTo(tile.Number.ToString()));
                Assert.That(_hud.Q("tile-panel").ClassListContains("tile-panel--hidden"), Is.False);
            }
        }

        [UnityTest]
        public IEnumerator ClickingAgain_ClearsTheSelection()
        {
            HexCoord hex = _session.Board.Tiles[0].Coord;
            yield return Click(ScreenOf(hex));
            yield return Click(ScreenOf(hex));
            Assert.That(_selector.Selected.HasValue, Is.False);
        }

        [UnityTest]
        public IEnumerator Hovering_ReportsTheTile_AndTheSeaReportsNothing()
        {
            HexCoord hex = _session.Board.Tiles[3].Coord;
            _input.Set(_mouse.position, ScreenOf(hex));
            yield return null;
            yield return null;
            Assert.That(_selector.Hovered, Is.EqualTo((HexCoord?)hex));
            HexCoord sea = _session.Board.Topology.SurroundingSea(1)[0];
            Assert.That(_selector.TryPick(ScreenOf(sea), out _), Is.False);
        }

        [UnityTest]
        public IEnumerator Dragging_PansTheCamera_WithoutSelecting()
        {
            Vector3 before = _rig.Pivot;
            Vector2 start = ScreenOf(_session.Board.Tiles[9].Coord);
            _input.Set(_mouse.position, start);
            yield return null;
            _input.Press(_mouse.leftButton);
            yield return null;
            for (int i = 1; i <= 5; i++)
            {
                _input.Set(_mouse.position, start + new Vector2(12f * i, 0f));
                yield return null;
            }
            _input.Release(_mouse.leftButton);
            yield return null;
            Assert.That(_rig.Pivot.x, Is.LessThan(before.x - 0.05f), "dragging right moves the view left");
            Assert.That(_selector.Selected.HasValue, Is.False);
        }

        [UnityTest]
        public IEnumerator ChangingTheMap_WithAnEdgeTileSelected_ClearsTheSelection()
        {
            // Regression: listeners used to look up the old tile on the new, smaller board.
            _session.Load(_session.FindPreset(6), 1);
            yield return null;
            _selector.Select(new HexCoord(-3, 0));
            for (int players = 5; players >= 2; players--)
            {
                _session.Load(_session.FindPreset(players), 1);
                yield return null;
                Assert.That(_selector.Selected.HasValue, Is.False);
                Assert.That(_hud.Q("tile-panel").ClassListContains("tile-panel--hidden"), Is.True);
                _selector.Select(_session.Board.Tiles[0].Coord);
            }
        }

        [UnityTest]
        public IEnumerator PointingAtAPeak_PicksTheMountain_NotTheTileBehind()
        {
            BoardTile mountain = _session.Board.Tiles.First(t => t.Terrain == new TerrainId("mountain"));
            Transform model = _view.GetComponentsInChildren<MeshCollider>().Select(c => c.transform)
                .First(t => Vector3.Distance(t.position, _view.WorldCenter(mountain.Coord, 0f)) < 0.01f);
            // Aim just below the highest point, found by casting rays straight down over the tile.
            Vector3 top = Vector3.zero;
            for (float x = -0.8f; x <= 0.8f; x += 0.02f)
                for (float z = -0.8f; z <= 0.8f; z += 0.02f)
                    if (Physics.Raycast(model.position + new Vector3(x, 3f, z), Vector3.down, out RaycastHit hit)
                        && hit.transform == model && hit.point.y > top.y) top = hit.point;
            Assert.That(top.y, Is.GreaterThan(0.6f));
            Assert.That(_selector.TryPick(_camera.WorldToScreenPoint(top + Vector3.down * 0.05f), out HexCoord hex), Is.True);
            Assert.That(hex, Is.EqualTo(mountain.Coord));
            yield return null;
        }

        [UnityTest]
        public IEnumerator HoverPreview_LetsThePointerThrough_ButAPinnedPanelDoesNot()
        {
            BoardTile tile = _session.Board.Tiles[0];
            _input.Set(_mouse.position, ScreenOf(tile.Coord));
            yield return null;
            yield return null;
            VisualElement panel = _hud.Q("tile-panel");
            Assert.That(panel.ClassListContains("tile-panel--hidden"), Is.False);
            yield return null;
            Assert.That(PickedInside(panel), Is.False);
            _selector.Select(tile.Coord);
            yield return null;
            Assert.That(PickedInside(panel), Is.True);
        }

        private static bool PickedInside(VisualElement panel)
        {
            VisualElement hit = panel.panel.Pick(panel.worldBound.center);
            return hit != null && (hit == panel || panel.Contains(hit));
        }

        [UnityTest]
        public IEnumerator EnteringASeed_GivesTheKeyboardBackToTheCamera()
        {
            var field = _hud.Q<TextField>("seed");
            field.Focus();
            yield return null;
            var input = Object.FindAnyObjectByType<BoardInput>();
            Assert.That(input.KeyboardBlocked(), Is.True);
            using (KeyDownEvent enter = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None))
            {
                enter.target = field;
                field.SendEvent(enter);
            }
            yield return null;
            yield return null;
            Assert.That(input.KeyboardBlocked(), Is.False);
        }

        [UnityTest]
        public IEnumerator Keyboard_MovesTurnsFocusesAndResets()
        {
            Vector3 home = _rig.Pivot;
            yield return Hold(_keyboard.dKey, 0.3f);
            Assert.That(_rig.Pivot.x, Is.GreaterThan(home.x + 0.1f));
            Assert.That(Object.FindAnyObjectByType<BoardInput>().Move, Is.EqualTo(Vector2.zero), "releasing the key stops the camera");

            yield return Hold(_keyboard.qKey, 0.3f);
            float turned = _rig.Yaw;
            Assert.That(turned, Is.GreaterThan(3f));
            yield return Hold(_keyboard.eKey, 0.6f);
            Assert.That(_rig.Yaw, Is.LessThan(turned));

            HexCoord hex = _session.Board.Tiles[0].Coord;
            _selector.Select(hex);
            yield return Hold(_keyboard.fKey, 0f);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(Vector3.Distance(_rig.Pivot, _view.WorldCenter(hex, 0f)), Is.LessThan(0.05f));
            Assert.That(_rig.Zoom01, Is.GreaterThan(0.5f));

            yield return Hold(_keyboard.rKey, 0f);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(Vector3.Distance(_rig.Pivot, home), Is.LessThan(0.05f));
            Assert.That(_rig.Zoom01, Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator ScrollAndRightDrag_ZoomAndTurn()
        {
            _input.Set(_mouse.position, ScreenOf(_session.Board.Tiles[9].Coord));
            yield return null;
            _input.Set(_mouse.scroll, new Vector2(0f, 1f));
            yield return null;
            _input.Set(_mouse.scroll, Vector2.zero);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(_rig.Zoom01, Is.GreaterThan(0.03f));

            float yaw = _rig.Yaw;
            _input.Press(_mouse.rightButton);
            yield return null;
            _input.Set(_mouse.position, _mouse.position.ReadValue() + new Vector2(80f, 0f));
            yield return null;
            _input.Release(_mouse.rightButton);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(_rig.Yaw, Is.GreaterThan(yaw + 5f));
        }

        [UnityTest]
        public IEnumerator TwoFingers_ZoomAndTurn_WithoutSelecting()
        {
            InputSystem.AddDevice<Touchscreen>();
            Vector2 middle = ScreenOf(_session.Board.Tiles[9].Coord);
            float yaw = _rig.Yaw;
            _input.BeginTouch(1, middle - new Vector2(40f, 0f));
            yield return null;
            _input.BeginTouch(2, middle + new Vector2(40f, 0f));
            yield return null;
            _input.MoveTouch(1, middle - new Vector2(70f, 30f));
            _input.MoveTouch(2, middle + new Vector2(70f, 30f));
            yield return null;
            _input.EndTouch(2, middle + new Vector2(70f, 30f));
            yield return null;
            _input.EndTouch(1, middle - new Vector2(70f, 30f));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(_rig.Zoom01, Is.GreaterThan(0.2f));
            Assert.That(Mathf.DeltaAngle(yaw, _rig.Yaw), Is.EqualTo(23f).Within(4f));
            Assert.That(_selector.Selected, Is.Null);
        }

        [UnityTest]
        public IEnumerator FocusBeyondTheEdge_StaysOnTheBoard()
        {
            _rig.Focus(new Vector3(1000f, 0f, 1000f), 5f);
            _rig.Snap();
            Assert.That(_rig.Pivot.x, Is.EqualTo(_view.LandBounds.max.x).Within(0.01f));
            Assert.That(_rig.Zoom01, Is.EqualTo(1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator WholeBoard_IsInViewFromEveryAngle([Values(2, 3, 4, 5, 6)] int players)
        {
            _session.Load(_session.FindPreset(players), 3);
            foreach (float yaw in new[] { 0f, 45f, 90f, 200f })
            {
                _rig.SetYaw(yaw);
                _rig.Snap();
                yield return null;
                yield return null;
                // Includes tile corners and harbour signs, not only centres.
                foreach (Vector3 point in _view.FramePoints)
                {
                    Vector3 p = _camera.WorldToViewportPoint(point);
                    Assert.That(p.x, Is.InRange(0f, 1f), $"turned {yaw}");
                    Assert.That(p.y, Is.InRange(0f, 1f), $"turned {yaw}");
                }
            }
        }

        [UnityTest]
        public IEnumerator Harbors_PointFromLandToSea()
        {
            BoardState board = _session.Board;
            foreach (Transform pier in _view.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("BLD_Harbor")))
            {
                Vector3 outside = pier.position + pier.forward * 0.5f, inside = pier.position - pier.forward * 0.5f;
                Assert.That(board.Topology.Contains(_view.Layout.HexAt(outside.x, outside.z)), Is.False);
                Assert.That(board.Topology.Contains(_view.Layout.HexAt(inside.x, inside.z)), Is.True);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator MapControls_ChangePlayersAndSeed_AndRejectBadSeeds()
        {
            uint seed = (uint)_session.Board.Seed;
            Submit(_hud.Q<Button>("more-players"));
            yield return null;
            Assert.That(_session.Preset.PlayerCount, Is.EqualTo(5));
            Assert.That(_session.Board.Seed, Is.EqualTo(seed), "changing size keeps the seed");
            Submit(_hud.Q<Button>("more-players"));
            yield return null;
            Assert.That(_hud.Q<Button>("more-players").enabledSelf, Is.False, "six is the limit");

            var field = _hud.Q<TextField>("seed");
            field.value = "777";
            yield return null;
            Assert.That(_session.Board.Seed, Is.EqualTo(777UL));
            field.value = "abc";
            yield return null;
            Assert.That(_session.Board.Seed, Is.EqualTo(777UL));
            Assert.That(field.value, Is.EqualTo("777"));
            Assert.That(_hud.Q<Label>("map-note").ClassListContains("note--warning"), Is.True);

            Submit(_hud.Q<Button>("new-map"));
            yield return null;
            Assert.That(_session.Board.Seed, Is.Not.EqualTo(777UL));
        }

        [UnityTest]
        public IEnumerator PanelsBlockTheBoard()
        {
            yield return null;
            var input = Object.FindAnyObjectByType<BoardInput>();
            Rect panel = _hud.Q("map-panel").worldBound;
            float scale = Screen.width / _hud.worldBound.width;
            _input.Set(_mouse.position, new Vector2(panel.center.x * scale, Screen.height - panel.center.y * scale));
            yield return null;
            yield return null;
            Assert.That(input.PointerOverBoard, Is.False);
        }

        private static void Submit(Button button)
        {
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }
    }
}
