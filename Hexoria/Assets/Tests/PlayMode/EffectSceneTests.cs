using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Data;
using Hexoria.DevTools;
using Hexoria.Presentation.Audio;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Hexoria.Tests
{
    /// <summary>Sounds and particles belong to what the player sees, and stay away when nothing is shown.</summary>
    public class EffectSceneTests
    {
        // Every fixture with a scene uses it: input of a real device system does not survive the switch to a simulated one.
        private readonly InputTestFixture _input = new InputTestFixture();
        private readonly List<SoundId> _played = new List<SoundId>();
        private BoardSession _board;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private BoardAssembly _assembly;
        private BoardEffects _effects;
        private SoundPlayer _sounds;
        private SettingsKeeper _settings;
        private VisualElement _hud;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            _input.Setup();
            _played.Clear();
            yield return SceneManager.LoadSceneAsync("Board");
            yield return null;
            _board = Object.FindAnyObjectByType<BoardSession>();
            _match = Object.FindAnyObjectByType<MatchSession>();
            _presenter = Object.FindAnyObjectByType<MatchPresenter>();
            _assembly = Object.FindAnyObjectByType<BoardAssembly>();
            _assembly.Instant = true;
            _effects = Object.FindAnyObjectByType<BoardEffects>();
            _sounds = Object.FindAnyObjectByType<SoundPlayer>();
            _hud = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            TestScene.PastTheMenu();
            _settings = Object.FindAnyObjectByType<SettingsKeeper>();
            yield return null;
            _sounds.Played += _played.Add;
        }

        [TearDown]
        public void Restore()
        {
            _input.TearDown();
            Time.timeScale = 1f;
            File.Delete(TestScene.SettingsFile);
        }

        private int Particles() => _effects.GetComponentsInChildren<ParticleSystem>().Sum(s => s.particleCount);
        private int Particles(string system) => _effects.GetComponentsInChildren<ParticleSystem>().Where(s => s.name.StartsWith(system)).Sum(s => s.particleCount);

        private void StartMatch()
        {
            _hud.Q<Toggle>("hide-hands").value = false;
            TestScene.Press(_hud, "start-match");
        }

        private IEnumerator Settle()
        {
            for (float t = 0f; _presenter.Busy && t < 20f; t += Time.unscaledDeltaTime) yield return null;
            Assert.That(_presenter.Busy, Is.False);
        }

        [Test]
        public void TheBank_HasEverySound_AndEveryPieceOfMusic()
        {
            SoundBank bank = _sounds.Bank;
            foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
            {
                SoundBank.Sound sound = bank.Sounds.SingleOrDefault(s => s.Id == id);
                Assert.That(sound, Is.Not.Null, id.ToString());
                Assert.That(sound.Clips, Is.Not.Empty.And.All.Not.Null, id.ToString());
                Assert.That(sound.Volume, Is.GreaterThan(0f), id.ToString());
            }
            Assert.That(new[] { bank.Menu, bank.Victory, bank.Defeat, bank.Sea, bank.Land }, Has.All.Not.Null);
            Assert.That(bank.Match, Is.Not.Empty.And.All.Not.Null);
        }

        [UnityTest]
        public IEnumerator ABuiltBoard_IsHeardAndRaisesDust_AndASkippedOneIsSilent()
        {
            _assembly.Instant = false;
            _board.Load(_board.FindPreset(4), 5);
            int dust = 0;
            for (float t = 0f; _assembly.Playing && t < 20f; t += Time.unscaledDeltaTime)
            {
                dust = Mathf.Max(dust, Particles("FX_Dust"));
                yield return null;
            }
            Assert.That(_played, Is.SupersetOf(new[] { SoundId.TileLand, SoundId.Harbor, SoundId.Beach }));
            Assert.That(dust, Is.GreaterThan(0));

            _played.Clear();
            _board.Load(_board.FindPreset(4), 6);
            _assembly.Skip();
            yield return new WaitForSeconds(1f);
            Assert.That(_played, Has.None.EqualTo(SoundId.TileLand).And.None.EqualTo(SoundId.Harbor));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AShownMatch_IsHeard()
        {
            Time.timeScale = 6f;
            StartMatch();
            yield return null;
            var script = new ScriptedPlayer(1);
            for (int i = 0; _match.State.Turn < 6; i++)
            {
                Assert.That(i, Is.LessThan(2000));
                yield return Settle();
                _match.Submit(script.Next(_match.State));
                yield return null;
            }
            yield return Settle();
            yield return new WaitForSeconds(1f);
            Assert.That(_played, Is.SupersetOf(new[] { SoundId.Turn, SoundId.DiceThrow, SoundId.DiceHit, SoundId.Settlement, SoundId.Road }));
            Assert.That(_played.Any(s => s >= SoundId.Timber && s <= SoundId.Ore), "collected resources are heard");
            Assert.That(Particles("FX_Smoke"), Is.GreaterThan(0), "someone lives in the houses");
        }

        [UnityTest]
        public IEnumerator AnInstantMatch_IsSilent_AndLeavesNoParticles()
        {
            _presenter.Instant = true;
            StartMatch();
            yield return null;
            _played.Clear();
            var script = new ScriptedPlayer(1);
            for (int i = 0; _match.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(20000));
                _match.Submit(script.Next(_match.State));
                if (i % 25 == 0) yield return null;
            }
            yield return null;
            Assert.That(_played, Is.Empty);
            Assert.That(Particles() - Particles("FX_Smoke"), Is.EqualTo(0));
            Assert.That(_effects.Celebrating, Is.False);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AVictory_IsCelebrated_AndEndsWithTheMatch()
        {
            _presenter.Instant = true;
            StartMatch();
            yield return null;
            var script = new ScriptedPlayer(1);
            int most = 0;
            for (int i = 0; _match.State.Phase != MatchPhase.Finished; i++)
            {
                Assert.That(i, Is.LessThan(20000));
                // Only the end is shown. A seat close to the target may win with its next command.
                most = Enumerable.Range(0, _match.State.Players.Count).Max(_match.State.TotalPoints);
                if (most >= _match.State.Rules.VictoryTarget - 2)
                {
                    _presenter.Instant = false;
                    Time.timeScale = 8f;
                    yield return Settle();
                }
                _match.Submit(script.Next(_match.State));
                if (i % 25 == 0) yield return null;
            }
            yield return Settle();
            yield return null;
            Assert.That(_effects.Celebrating);
            yield return new WaitForSeconds(1.2f);
            Assert.That(_played, Has.Member(SoundId.Firework));
            Assert.That(Particles("FX_Firework") + Particles("FX_Confetti"), Is.GreaterThan(0));
            _match.Leave();
            yield return null;
            Assert.That(_effects.Celebrating, Is.False);
            Assert.That(Particles("FX_Firework") + Particles("FX_Confetti"), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Buttons_Click_AndMutedSoundsAreNotPlayed()
        {
            TestScene.Press(_hud, "tab-online");
            yield return null;
            Assert.That(_played, Has.Member(SoundId.Click));
            Assert.That(_sounds.GetComponents<AudioSource>().Any(v => v.clip), "a voice was given the sound");
            foreach (AudioSource voice in _sounds.GetComponents<AudioSource>()) voice.clip = null;
            _settings.Change(s => s.Effects = 0f);
            yield return new WaitForSecondsRealtime(1f);
            TestScene.Press(_hud, "tab-online");
            yield return null;
            Assert.That(_sounds.GetComponents<AudioSource>().Any(v => v.clip), Is.False);
        }
    }
}
