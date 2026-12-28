using System.Collections;
using Hexoria.Online.Phones;
using System.Net;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.DevTools;
using Hexoria.Online;
using Hexoria.Presentation.Audio;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Life;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using Hexoria.UI.Menu;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>The menus, the settings and what each setting does, in the real scene.</summary>
    public class MenuSceneTests
    {
        private readonly InputTestFixture _input = new InputTestFixture();
        private Keyboard _keyboard;
        private Mouse _mouse;
        private MenuHud _menu;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private BoardCamera _rig;
        private SettingsKeeper _settings;
        private VisualElement _hud;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            _input.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            Object.FindAnyObjectByType<BoardAssembly>().Instant = true;
            _menu = Object.FindAnyObjectByType<MenuHud>();
            _match = Object.FindAnyObjectByType<MatchSession>();
            _presenter = Object.FindAnyObjectByType<MatchPresenter>();
            _presenter.Instant = true;
            _rig = Object.FindAnyObjectByType<BoardCamera>();
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _settings = TestScene.UsualSettings();
            yield return null;
        }

        [TearDown]
        public void Restore()
        {
            _input.TearDown();
            File.Delete(TestScene.SettingsFile);
        }

        private void Press(string button) => TestScene.Press(_hud, button);
        private bool Shown(string element) => _hud.Q(element).resolvedStyle.display != DisplayStyle.None && _hud.Q(element).worldBound.width > 1f;

        private IEnumerator Escape()
        {
            _input.Press(_keyboard.escapeKey);
            yield return null;
            _input.Release(_keyboard.escapeKey);
            yield return null;
        }

        private IEnumerator StartMatch()
        {
            _menu.Close();
            yield return null;
            _hud.Q<Toggle>("hide-hands").value = false;
            Press("start-match");
            yield return null;
            Assert.That(_match.IsRunning);
        }

        [UnityTest]
        public IEnumerator TheGameOpensWithTheMainMenu_AndEveryItemLeadsSomewhere()
        {
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Main));
            Assert.That(_rig.Showcase);
            Assert.That(Shown("map-panel"), Is.False, "the setup panel stays away");
            Press("menu-help");
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Help));
            Press("menu-back");
            Press("menu-settings");
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Settings));
            Press("menu-back");
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Main));

            Press("menu-online");
            yield return null;
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.None));
            Assert.That(_rig.Showcase, Is.False);
            Assert.That(Shown("online-setup"));
            Press("open-menu");
            var phones = Object.FindAnyObjectByType<PhoneTable>();
            phones.ListenAddress = IPAddress.Loopback.ToString();
            Press("menu-phones");
            yield return null;
            yield return null;
            Assert.That(phones.IsOpen);
            Assert.That(Shown("phone-code"));
            Assert.That(Shown("practice-setup"), Is.False);
        }

        [UnityTest]
        public IEnumerator ThereAreTwoWaysToPlay_LocalAndMultiplayer()
        {
            string[] Names(string of) => _hud.Q(of).Query<Button>().ToList().Select(b => b.name).ToArray();
            Assert.That(Names("menu-page").Take(3), Is.EqualTo(new[] { "menu-phones", "menu-online", "menu-help" }));
            Press("menu-online");
            yield return null;
            yield return null;
            Assert.That(_hud.Query<Button>(className: "tab").ToList().Select(b => b.text), Is.EqualTo(new[] { "Local", "Multiplayer" }));
            Assert.That(Shown("practice-setup"), Is.False);
        }

        [UnityTest]
        public IEnumerator Escape_OpensAndClosesTheMenuOfAMatch_AndGoesBackOnePage()
        {
            yield return Escape();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Main), "there is nothing behind the main menu");
            yield return StartMatch();
            yield return Escape();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Pause));
            Press("menu-settings");
            yield return Escape();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Pause));
            yield return Escape();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.None));
            Assert.That(_match.IsRunning);

            Press("leave-match");
            yield return null;
            Assert.That(Shown("dialog"));
            yield return Escape();
            Assert.That(Shown("dialog"), Is.False, "Escape first puts away an open dialog");
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.None));

            Press("open-pause");
            Press("menu-leave");
            yield return null;
            Assert.That(Shown("dialog"));
            Assert.That(_match.IsRunning, "leaving still has to be confirmed");
        }

        [UnityTest]
        public IEnumerator TheBoardDoesNotListen_WhileAMenuIsOpen()
        {
            yield return StartMatch();
            yield return new WaitForSecondsRealtime(1f);
            Press("open-pause");
            yield return null;
            Vector3 before = _rig.Pivot;
            _input.Press(_keyboard.wKey);
            _input.Set(_mouse.position, new Vector2(Screen.width * 0.7f, Screen.height * 0.5f));
            yield return null;
            _input.Press(_mouse.leftButton);
            yield return null;
            _input.Release(_mouse.leftButton);
            yield return new WaitForSecondsRealtime(0.3f);
            _input.Release(_keyboard.wKey);
            Assert.That(Vector3.Distance(_rig.Pivot, before), Is.LessThan(0.01f));
            Assert.That(Object.FindAnyObjectByType<TileSelector>().Selected.HasValue, Is.False);
            Assert.That(_match.State.Buildings, Is.Empty);
            Assert.That(_hud.Q<Button>("leave-match").enabledInHierarchy, Is.False, "the keyboard cannot reach buttons behind the menu");
            Press("menu-continue");
            Assert.That(_hud.Q<Button>("leave-match").enabledInHierarchy);
        }

        [UnityTest]
        public IEnumerator FrameLimit_AppliesFromTheStart_AndWhenChanged()
        {
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(1), "the usual setting follows the screen");
            _settings.Change(s => s.FrameLimit = 30);
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(0));
            Assert.That(Application.targetFrameRate, Is.EqualTo(30));
            _settings.Change(s => s.FrameLimit = 0);
            Assert.That(QualitySettings.vSyncCount, Is.EqualTo(1));
            Assert.That(Application.targetFrameRate, Is.EqualTo(-1));
            yield break;
        }

        [UnityTest]
        public IEnumerator CameraSpeed_ChangesHowFarAKeyMoves()
        {
            _menu.Close();
            yield return new WaitForSecondsRealtime(1f);
            var way = new float[2];
            for (int i = 0; i < 2; i++)
            {
                float speed = i == 0 ? GameSettings.SlowestCamera : GameSettings.FastestCamera;
                _settings.Change(s => s.CameraSpeed = speed);
                _rig.Recenter();
                _rig.Snap();
                yield return null;
                float from = _rig.Yaw, held = 0f;
                _input.Press(_keyboard.qKey);
                for (; held < 0.3f; held += Time.unscaledDeltaTime) yield return null;
                _input.Release(_keyboard.qKey);
                yield return new WaitForSecondsRealtime(1f);
                way[i] = Mathf.Abs(Mathf.DeltaAngle(from, _rig.Yaw));
            }
            Assert.That(way[1], Is.GreaterThan(way[0] * 2f));
        }

        [UnityTest]
        public IEnumerator InAWaitingRoom_TheMenuKeepsTheRoom_AndLosingTheRoomClosesIt()
        {
            var online = Object.FindAnyObjectByType<OnlineSession>();
            string folder = Path.Combine(Application.temporaryCachePath, "MenuTests");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            online.Store = new OnlineStore(folder);
            Press("menu-online");
            yield return null;
            Press("open-room");
            for (float t = 0f; online.Status != OnlineStatus.InRoom && t < 10f; t += Time.unscaledDeltaTime) yield return null;
            Assert.That(online.Status, Is.EqualTo(OnlineStatus.InRoom));
            yield return Escape();
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.Pause));
            Assert.That(_hud.Q<Button>("menu-leave"), Is.Null);
            Press("menu-settings");
            Assert.That(online.Status, Is.EqualTo(OnlineStatus.InRoom));
            online.Leave();
            yield return null;
            Assert.That(_menu.Page, Is.EqualTo(MenuPage.None));
        }

        [UnityTest]
        public IEnumerator TheMenuCamera_MovesByItself_UnlessThePlayerPrefersLessMotion()
        {
            float before = _rig.Yaw;
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(_rig.Yaw, before)), Is.GreaterThan(0.2f));
            _settings.Change(s => s.ReduceMotion = true);
            yield return new WaitForSecondsRealtime(1.5f); // what was under way comes to rest
            before = _rig.Yaw;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(_rig.Yaw, before)), Is.LessThan(0.02f));
        }

        [UnityTest]
        public IEnumerator Settings_AreRemembered_AndBrokenFilesDoNoHarm()
        {
            Press("menu-settings");
            yield return null;
            _hud.Q<SliderInt>("volume-music").value = 25;
            _hud.Q<Toggle>("reduce-motion").value = true;
            Press("interface-size-2");
            Press("quality-0");
            yield return null;
            Assert.That(_settings.Values.Interface, Is.EqualTo(InterfaceSize.Large));
            Assert.That(File.Exists(TestScene.SettingsFile), Is.False, "written once it settles, not at every step");
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(File.Exists(TestScene.SettingsFile));

            _settings.UseFile(TestScene.SettingsFile + ".other");
            Assert.That(_settings.Values.Music, Is.EqualTo(new GameSettings().Music));
            _settings.UseFile(TestScene.SettingsFile);
            Assert.That(_settings.Values.Music, Is.EqualTo(0.25f).Within(0.001f));
            Assert.That(_settings.Values.ReduceMotion);
            Assert.That(_settings.Values.Quality, Is.EqualTo(PictureQuality.Low));

            File.WriteAllText(TestScene.SettingsFile, "{\"Master\": 40, \"Quality\": 9, \"CameraSpeed\": -3, \"FrameLimit\": 7}");
            _settings.UseFile(TestScene.SettingsFile);
            Assert.That(_settings.Values.Master, Is.EqualTo(1f));
            Assert.That(_settings.Values.Quality, Is.EqualTo(PictureQuality.High));
            Assert.That(_settings.Values.CameraSpeed, Is.EqualTo(GameSettings.SlowestCamera));
            Assert.That(_settings.Values.FrameLimit, Is.EqualTo(0));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("settings could not be read"));
            File.WriteAllText(TestScene.SettingsFile, "not a settings file");
            _settings.UseFile(TestScene.SettingsFile);
            Assert.That(_settings.Values.Master, Is.EqualTo(new GameSettings().Master));
        }

        [UnityTest]
        public IEnumerator PictureSettings_Apply_AndComeBack()
        {
            var original = UniversalRenderPipeline.asset;
            float scale = original.renderScale;
            Light sun = RenderSettings.sun ? RenderSettings.sun : Object.FindAnyObjectByType<Light>();
            Color day = sun.color;
            _settings.Change(s =>
            {
                s.Quality = PictureQuality.Low;
                s.Light = LightMood.Evening;
            });
            yield return null;
            Assert.That(UniversalRenderPipeline.asset, Is.Not.SameAs(original), "shared assets are never changed");
            Assert.That(UniversalRenderPipeline.asset.renderScale, Is.LessThan(1f));
            Assert.That(original.renderScale, Is.EqualTo(scale));
            Assert.That(sun.color, Is.Not.EqualTo(day));
            Press("menu-settings");
            Press("settings-reset");
            yield return null;
            Assert.That(UniversalRenderPipeline.asset, Is.SameAs(original));
            Assert.That(sun.color, Is.EqualTo(day));
        }

        [UnityTest]
        public IEnumerator LessMotion_StopsTheScenery()
        {
            // Everything that lives: boats and gulls, and the animals of the tiles.
            Transform[] parts = Object.FindObjectsByType<LifePart>().Select(p => p.transform).ToArray();
            Matrix4x4[] before = parts.Select(p => p.localToWorldMatrix).ToArray();
            float sea = Shader.GetGlobalFloat("_HexoriaSeaTime");
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(parts.Where((p, i) => p.localToWorldMatrix != before[i]).Count(), Is.GreaterThan(5));
            Assert.That(Shader.GetGlobalFloat("_HexoriaSeaTime"), Is.GreaterThan(sea));

            _settings.Change(s => s.ReduceMotion = true);
            yield return null;
            before = parts.Select(p => p.localToWorldMatrix).ToArray();
            sea = Shader.GetGlobalFloat("_HexoriaSeaTime");
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; i < parts.Length; i++) Assert.That(parts[i].localToWorldMatrix, Is.EqualTo(before[i]), parts[i].name);
            Assert.That(Shader.GetGlobalFloat("_HexoriaSeaTime"), Is.EqualTo(sea));
            Assert.That(Shader.GetGlobalVector("_HexoriaWind").z, Is.EqualTo(0f));
        }

        [UnityTest]
        public IEnumerator EveryPage_FitsAnInterfaceOfAnySize([Values(InterfaceSize.Small, InterfaceSize.Large)] InterfaceSize size)
        {
            float usual = _hud.panel.visualTree.worldBound.width;
            _settings.Change(s => s.Interface = size);
            yield return null;
            yield return null;
            Assert.That(_hud.panel.visualTree.worldBound.width, size == InterfaceSize.Large ? Is.LessThan(usual) : Is.GreaterThan(usual));
            foreach (string item in new[] { "menu-settings", "menu-help" })
            {
                Press(item);
                yield return null;
                yield return null;
                Rect screen = _hud.Q("hud").worldBound, back = _hud.Q("menu-back").worldBound;
                Assert.That(screen.Contains(back.min) && screen.Contains(back.max), $"the way back from {item} is on the screen");
                Assert.That(_hud.Q<ScrollView>().horizontalScroller.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Press("menu-back");
                yield return null;
            }
        }

        [Test]
        public void TheRulesPage_ShowsTheNumbersOfTheRules()
        {
            Press("menu-help");
            string text = string.Join(" ", _hud.Q("help-text").Query<Label>().ToList().Select(l => l.text));
            ContentCatalog catalog = Object.FindAnyObjectByType<BoardSession>().Catalog;
            MatchRules rules = catalog.MatchRules.Build(catalog, 4);
            Assert.That(text, Does.Contain($"{rules.VictoryTarget} points"));
            Assert.That(text, Does.Contain($"more than {rules.HandLimit} resources"));
            foreach (CardDefinition card in catalog.MatchRules.Cards) Assert.That(text, Does.Contain(card.DisplayName));
        }

        [UnityTest]
        public IEnumerator Music_FollowsTheMatch()
        {
            var music = Object.FindAnyObjectByType<MusicPlayer>();
            Assert.That(music.Mood, Is.EqualTo(MusicMood.Menu));
            Assert.That(music.Playing, Is.Not.Null);
            AudioClip theme = music.Playing;
            yield return StartMatch();
            Assert.That(music.Mood, Is.EqualTo(MusicMood.Match));
            Assert.That(music.Playing, Is.Not.Null.And.Not.SameAs(theme));
            var script = new ScriptedPlayer(1);
            for (int i = 0; _match.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(20000));
                _match.Submit(script.Next(_match.State));
                if (i % 25 == 0) yield return null;
            }
            yield return null;
            Assert.That(music.Mood, Is.EqualTo(MusicMood.Victory), "someone at this screen won");
            _match.Leave();
            yield return null;
            Assert.That(music.Mood, Is.EqualTo(MusicMood.Menu));
        }
    }
}
