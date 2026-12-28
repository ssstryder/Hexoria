#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.DevTools
{
    /// <summary>Run a development build with "-hexoriaMenus folder" to photograph the menus, both lights and the effects.</summary>
    public sealed class MenuCapture : MonoBehaviour
    {
        private const string Argument = "-hexoriaMenus";
        private string _folder;
        private VisualElement _hud;
        private MatchSession _match;
        private MatchPresenter _presenter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0 || at + 1 >= args.Length) return;
            new GameObject(nameof(MenuCapture)).AddComponent<MenuCapture>()._folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            SettingsKeeper settings = CaptureScene.UsualSettings();
            _hud = FindAnyObjectByType<UIDocument>().rootVisualElement;
            _match = FindAnyObjectByType<MatchSession>();
            _presenter = FindAnyObjectByType<MatchPresenter>();
            var assembly = FindAnyObjectByType<BoardAssembly>();
            var board = FindAnyObjectByType<BoardSession>();
            var rig = FindAnyObjectByType<BoardCamera>();

            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shoot("menu_0_building");
            while (assembly.Playing) yield return null;
            yield return Shoot("menu_1_main");
            Press("menu-settings");
            yield return Shoot("menu_2_settings");
            foreach (InterfaceSize size in new[] { InterfaceSize.Large, InterfaceSize.Small })
            {
                settings.Change(s => s.Interface = size);
                yield return Shoot($"menu_3_settings_{size}");
            }
            settings.Change(s => { s.Interface = InterfaceSize.Normal; s.Light = LightMood.Evening; });
            yield return Shoot("menu_4_evening");
            Press("menu-back");
            Press("menu-help");
            yield return Shoot("menu_5_help");
            var text = _hud.Q<ScrollView>("help-text");
            text.scrollOffset = new Vector2(0f, 100000f);
            yield return Shoot("menu_6_help_end");
            Press("menu-back");
            FindAnyObjectByType<PhoneTable>().ListenAddress = System.Net.IPAddress.Loopback.ToString();
            Press("menu-phones");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shoot("menu_7_local_evening");
            Press("tab-online"); // sends the phones away
            yield return Shoot("menu_7_multiplayer_evening");
            settings.Change(s => s.Light = LightMood.Day);

            // Effects, seen from close by
            assembly.Instant = true;
            board.Load(board.FindPreset(4), 2026);
            _presenter.Instant = true;
            _hud.Q<Toggle>("hide-hands").value = false;
            Press("start-match");
            yield return null;
            Press("open-pause");
            yield return Shoot("menu_8_pause");
            Press("menu-continue");
            var script = new ScriptedPlayer(3);
            var pieces = FindAnyObjectByType<PieceView>();
            Vector3 landing = Vector3.zero;
            BuildTool landed = default;
            pieces.Landed += (piece, at) => { landed = piece; landing = at; };
            bool settlement = false, city = false, raider = false, production = false;
            for (int i = 0; _match.State.Phase != MatchPhase.Finished && i < 20000; i++)
            {
                MatchCommand next = script.Next(_match.State);
                bool interesting = next is BuildCity && !city || next is BuildSettlement && !settlement && _match.State.Turn > 4
                                   || next is MoveRaider && !raider || next is RollDice && !production && _match.State.Turn > 8;
                bool last = Enumerable.Range(0, 4).Max(_match.State.TotalPoints) >= _match.State.Rules.VictoryTarget - 1;
                _presenter.Instant = !interesting && !last;
                if (last) Time.timeScale = 4f;
                landing = Vector3.zero;
                _match.Submit(next);
                if (!interesting)
                {
                    while (last && _presenter.Busy) yield return null;
                    if (i % 20 == 0) yield return null;
                    continue;
                }
                if (next is RollDice)
                {
                    production = true;
                    while (_presenter.Rolling) yield return null;
                    yield return new WaitForSeconds(0.45f);
                    yield return Shoot("effect_production", 0f);
                }
                else
                {
                    for (float t = 0f; landing == Vector3.zero && t < 3f; t += Time.deltaTime) yield return null;
                    rig.Focus(landing, 1f);
                    rig.Snap();
                    yield return new WaitForSeconds(0.12f);
                    yield return Shoot("effect_" + landed, 0f);
                    city |= next is BuildCity;
                    settlement |= next is BuildSettlement;
                    raider |= next is MoveRaider;
                }
                while (_presenter.Busy) yield return null;
                rig.Recenter();
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.5f);
            yield return Shoot("effect_victory_1", 0f);
            yield return new WaitForSeconds(1.2f);
            yield return Shoot("effect_victory_2", 0f);
            yield return new WaitForSeconds(1.5f);
            yield return Shoot("effect_victory_3", 0f);
            Application.Quit();
        }

        private void Press(string button)
        {
            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = _hud.Q<Button>(button);
            submit.target.SendEvent(submit);
        }

        private IEnumerator Shoot(string file, float settle = 0.8f)
        {
            if (settle > 0f) yield return new WaitForSecondsRealtime(settle);
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, file + ".png"));
            yield return null;
            yield return null;
        }
    }
}
#endif
