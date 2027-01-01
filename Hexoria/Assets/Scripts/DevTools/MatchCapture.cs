#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.DevTools
{
    /// <summary>
    /// Run a development build with "-hexoriaMatch folder": scripted players play real matches through the session while the
    /// tool photographs each kind of moment and measures a full six-player board.
    /// </summary>
    public sealed class MatchCapture : MonoBehaviour
    {
        private const string Argument = "-hexoriaMatch";
        private string _folder;
        private BoardSession _board;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private VisualElement _hud;
        private ScriptedPlayer _script;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0 || at + 1 >= args.Length) return;
            new GameObject(nameof(MatchCapture)).AddComponent<MatchCapture>()._folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            _board = FindAnyObjectByType<BoardSession>();
            _match = FindAnyObjectByType<MatchSession>();
            _presenter = FindAnyObjectByType<MatchPresenter>();
            _hud = FindAnyObjectByType<UIDocument>().rootVisualElement;
            yield return new WaitForSecondsRealtime(1.5f);
            CaptureScene.Prepare();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shoot("00_setup");

            FindAnyObjectByType<BoardAssembly>().Instant = true;
            _board.Load(_board.FindPreset(4), 2026);
            _hud.Q<Toggle>("hide-hands").value = false;
            Begin(4, new[] { "Ana", "Bruno", "Clara", "Duarte" });
            yield return Shoot("01_first_settlement");
            Step();
            yield return Shoot("02_setup_road");
            yield return PlayUntil(s => s.Phase == MatchPhase.Roll);
            yield return Shoot("03_ready_to_roll");
            _presenter.Instant = false;
            Step();
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Shoot("04_dice_in_the_air");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shoot("05_production");
            _presenter.Instant = true;

            yield return PlayUntil(s => s.Phase == MatchPhase.Main && s.Offers.Count == 0 && s.SeatToAct == s.CurrentPlayer && s.Turn > 24
                                        && s.Players[s.CurrentPlayer].Hand.Total > 4 && s.Players[s.CurrentPlayer].Cards.Count > 1);
            yield return Shoot("06_main_phase");
            Press("open-trade");
            yield return null;
            foreach (int r in Enumerable.Range(0, 5).Where(r => _match.State.Players[_match.State.CurrentPlayer].Hand[r] > 1).Take(1))
            {
                Press($"give-{r}-more");
                Press($"give-{r}-more");
                Press($"get-{(r + 2) % 5}-more");
            }
            yield return Shoot("07_trade");
            Press("close-dialog");
            for (int card = 0; card < _match.State.Rules.Cards.Count; card++)
            {
                PlayerState owner = _match.State.Players[_match.State.CurrentPlayer];
                if (_match.State.Rules.Cards[card].Effect == CardEffect.VictoryPoints || owner.CountCard(card) == 0) continue;
                Press("card-" + card);
                yield return Shoot("07_card_" + card);
                Press("close-dialog");
            }
            yield return PlayUntil(s => s.Phase == MatchPhase.Main && s.Offers.Count > 0);
            yield return Shoot("08_offer");
            Press("counter-offer");
            yield return Shoot("09_counteroffer");
            yield return PlayUntil(s => s.Phase == MatchPhase.Discard);
            yield return Shoot("10_discard");
            yield return PlayUntil(s => s.Phase == MatchPhase.MoveRaider);
            yield return Shoot("11_move_raider");
            yield return PlayUntil(s => s.Phase == MatchPhase.Finished);
            yield return Shoot("12_victory");
            Press("leave-finished");

            _board.Load(_board.FindPreset(6), 2026);
            _hud.Q<Toggle>("hide-hands").value = true;
            Begin(6, new[] { "Ana", "Bruno", "Clara", "Duarte", "Eva", "Filipe" });
            yield return PlayUntil(s => s.Turn > 30 && s.Phase == MatchPhase.Roll);
            yield return Shoot("13_hand_over_6p");
            Press("show-hand");
            yield return Shoot("14_board_6p");
            yield return Measure("6 players, late match");
            yield return ShootPlayableCards();
            Application.Quit();
        }

        /// <summary>Every kind of card that can be played, once. One match may not offer them all, so it goes through several.</summary>
        private IEnumerator ShootPlayableCards()
        {
            var missing = Enumerable.Range(0, _match.State.Rules.Cards.Count)
                .Where(c => _match.State.Rules.Cards[c].Effect != CardEffect.VictoryPoints).ToList();
            int Playable(MatchState s) => s.Phase == MatchPhase.Main && s.Offers.Count == 0 && !s.CardPlayedThisTurn
                ? missing.FindIndex(c => s.Players[s.CurrentPlayer].CountPlayable(c) > 0) : -1;
            for (ulong seed = 10; seed < 30 && missing.Count > 0; seed++)
            {
                _match.Leave();
                _hud.Q<Toggle>("hide-hands").value = false;
                Begin(4, new[] { "Ana", "Bruno", "Clara", "Duarte" }, seed);
                while (missing.Count > 0)
                {
                    for (int i = 0; Playable(_match.State) < 0 && _match.State.Phase != MatchPhase.Finished; i++)
                    {
                        Step();
                        if (i % 40 == 0) yield return null;
                    }
                    int found = Playable(_match.State);
                    if (found < 0) break;
                    yield return null;
                    Press("card-" + missing[found]);
                    yield return Shoot("15_play_" + _match.State.Rules.Cards[missing[found]].Effect);
                    Press("close-dialog");
                    missing.RemoveAt(found);
                }
            }
            if (missing.Count > 0) Debug.LogWarning("[Hexoria] Some cards were never playable, so they have no picture.");
        }

        private void Begin(int players, string[] names, ulong seed = 4)
        {
            for (int i = 0; i < players; i++) _hud.Q<TextField>("player-name-" + i).value = names[i];
            _presenter.Instant = true;
            _match.Begin(names, new SeededRandomSource(seed));
            FindAnyObjectByType<UI.Match.MatchHud>().Seats.HidesHands = _hud.Q<Toggle>("hide-hands").value;
            _script = new ScriptedPlayer(seed);
        }

        private void Step() => _match.Submit(_script.Next(_match.State));

        private IEnumerator PlayUntil(Func<MatchState, bool> reached)
        {
            for (int i = 0; !reached(_match.State); i++)
            {
                if (_match.State.Phase == MatchPhase.Finished)
                {
                    Debug.LogWarning("[Hexoria] The match ended before the wanted moment.");
                    yield break;
                }
                Step();
                if (i % 40 == 0) yield return null;
            }
            yield return null;
        }

        private void Press(string buttonName)
        {
            var button = _hud.Q<Button>(buttonName);
            if (button == null)
            {
                Debug.LogWarning($"[Hexoria] No button '{buttonName}'.");
                return;
            }
            using (NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private static IEnumerator Measure(string label)
        {
            const int frames = 240;
            var times = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                times[i] = Time.unscaledDeltaTime * 1000f;
            }
            Debug.Log($"[Hexoria] PERF {label}: mean {times.Average():0.00} ms, worst {times.Max():0.00} ms at {Screen.width}x{Screen.height}");
        }

        private IEnumerator Shoot(string shot)
        {
            yield return new WaitForSecondsRealtime(shot.Contains("dice") ? 0f : 0.9f); // camera easing
            // Hidden Windows players can have no readable back buffer. For model checks,
            // render the board camera directly without the menu or player hands.
            if (Environment.GetCommandLineArgs().Contains("-hexoriaBoardOnly"))
            {
                if (shot == "03_ready_to_roll" || shot == "12_victory" || shot == "14_board_6p")
                    CaptureBoard(Path.Combine(_folder, shot + ".png"));
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, shot + ".png"));
            yield return new WaitForSecondsRealtime(0.25f);
        }

        private static void CaptureBoard(string path)
        {
            Camera camera = Camera.main;
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
            }
        }
    }
}
#endif
