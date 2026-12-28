#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Hexoria.Core.Board;
using Hexoria.Data;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using UnityEngine;

namespace Hexoria.DevTools
{
    /// <summary>
    /// Visual and performance check for development builds. Run the player with "-hexoriaCapture folder": it photographs
    /// every board size, logs frame times and quits. Not compiled into release builds.
    /// </summary>
    public sealed class BoardCapture : MonoBehaviour
    {
        private const string Argument = "-hexoriaCapture";
        private string _folder;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0 || at + 1 >= args.Length) return;
            var capture = new GameObject(nameof(BoardCapture)).AddComponent<BoardCapture>();
            capture._folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var session = FindAnyObjectByType<BoardSession>();
            var selector = FindAnyObjectByType<TileSelector>();
            var view = FindAnyObjectByType<BoardView>();
            var rig = FindAnyObjectByType<BoardCamera>();
            yield return new WaitForSecondsRealtime(1.5f);

            CaptureScene.Prepare();
            session.Load(session.FindPreset(4), 2026);
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSecondsRealtime(i == 0 ? 0.25f : 0.1f);
                yield return Shoot($"build_{i}");
            }
            view.Assembly.Instant = true;

            foreach (BoardPreset preset in session.Catalog.BoardPresets)
            {
                session.Load(preset, 2026);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Measure($"{preset.PlayerCount} players");
                yield return Shoot($"board_{preset.PlayerCount}p");
            }

            // As far out over the sea as the camera goes, near and far.
            Bounds land = view.LandBounds;
            for (int i = 0; i < 3; i++)
            {
                rig.SetYaw(i * 50f);
                rig.Focus(i == 1 ? land.min : land.max, i * 0.4f);
                rig.Snap();
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Shoot($"edge_{i}");
            }

            session.Load(session.FindPreset(4), 2026);
            foreach (string terrain in new[] { "forest", "mountain", "quarry", "farmland", "pasture", "desert" })
            {
                BoardTile tile = default;
                foreach (BoardTile t in session.Board.Tiles) if (t.Terrain == new TerrainId(terrain)) tile = t;
                selector.Select(tile.Coord);
                rig.Focus(view.WorldCenter(tile.Coord, 0f), 0.75f);
                rig.SetYaw(terrain == "forest" ? 0f : 40f);
                rig.Snap();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shoot($"close_{terrain}");
                if (terrain != "farmland") continue; // a second look, to see what moved
                yield return new WaitForSecondsRealtime(1f);
                yield return Shoot($"close_{terrain}_later");
            }
            Application.Quit();
        }

        private static IEnumerator Measure(string label)
        {
            const int frames = 240;
            float total = 0f, worst = 0f;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                total += Time.unscaledDeltaTime;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            Debug.Log($"[Hexoria] PERF {label}: mean {total / frames * 1000f:0.00} ms, worst {worst * 1000f:0.00} ms at {Screen.width}x{Screen.height}");
        }

        private IEnumerator Shoot(string shot)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_folder, shot + ".png"));
            yield return new WaitForSecondsRealtime(0.3f);
        }
    }
}
#endif
