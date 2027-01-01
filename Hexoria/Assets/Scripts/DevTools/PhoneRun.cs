#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Hexoria.Online.Phones;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hexoria.DevTools
{
    /// <summary>
    /// The table for simulated phones (Tools/phones.mjs), inside this computer unless "-hexoriaLan" opens it to the network. Arguments: "-hexoriaPhones folder" for the
    /// address and the pictures, "-hexoriaPlayers n" to start on its own, "-hexoriaFast" to skip the animations.
    /// </summary>
    public sealed class PhoneRun : MonoBehaviour
    {
        private string _folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string folder = Argument("-hexoriaPhones");
            if (folder != null) new GameObject(nameof(PhoneRun)).AddComponent<PhoneRun>()._folder = folder;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            CaptureScene.UsualSettings();
            int players = int.Parse(Argument("-hexoriaPlayers") ?? "3");
            var phones = FindAnyObjectByType<PhoneTable>();
            phones.UseTestFolder(Path.Combine(_folder, Guid.NewGuid().ToString("N")));
            var match = FindAnyObjectByType<MatchSession>();
            VisualElement hud = FindAnyObjectByType<UIDocument>().rootVisualElement;
            FindAnyObjectByType<BoardAssembly>().Instant = true;
            FindAnyObjectByType<MatchPresenter>().Instant = Array.IndexOf(Environment.GetCommandLineArgs(), "-hexoriaFast") >= 0;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-hexoriaLan") < 0) phones.ListenAddress = "127.0.0.1";
            yield return new WaitForSecondsRealtime(1f);
            yield return Shoot("table_0_menu");
            Press(hud, "menu-phones");
            yield return new WaitForSecondsRealtime(1.5f);
            File.WriteAllText(Path.Combine(_folder, "address.txt"), phones.Address);
            yield return Shoot("table_1_code");
            while (phones.Count < players || !phones.CanStart) yield return null;
            yield return Shoot("table_2_joined");
            Press(hud, "start-phones");
            for (int i = 0; match.IsRunning; i++)
            {
                yield return Shoot($"table_3_match_{i % 6}");
                for (float t = 0f; t < 8f && match.State.Winner < 0; t += Time.unscaledDeltaTime) yield return null;
                if (match.State.Winner < 0) continue;
                Debug.Log($"[Hexoria] PHONES finished: version {match.State.Version}, winner {match.State.Winner}");
                yield return new WaitForSecondsRealtime(4f);
                yield return Shoot("table_4_victory");
                Application.Quit();
                yield break;
            }
        }

        private static void Press(VisualElement hud, string button)
        {
            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = hud.Q<Button>(button);
            submit.target.SendEvent(submit);
        }

        private IEnumerator Shoot(string file)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, file + ".png"));
            yield return null;
            yield return null;
        }
    }
}
#endif
