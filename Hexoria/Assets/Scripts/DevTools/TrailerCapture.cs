#if DEVELOPMENT_BUILD || UNITY_EDITOR || HEXORIA_CAPTURE
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hexoria.Core.Hex;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.CameraControl;
using Hexoria.Presentation.Input;
using Hexoria.Presentation.Match;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Hexoria.DevTools
{
    /// <summary>
    /// Run with "-hexoriaTrailer folder": plays a scripted match and writes every frame of a gameplay video as a JPEG.
    /// Add "-part 1" or "-part 2" to write only one half; two copies then share the work, because every run is the same.
    /// Game time advances exactly one video frame per picture, so the result is smooth however long a picture takes.
    /// </summary>
    public sealed class TrailerCapture : MonoBehaviour
    {
        private const string Argument = "-hexoriaTrailer";
        private const int FrameRate = 60;

        private struct Shot
        {
            public Vector3? Point; // none: the whole board
            public float Zoom, Yaw;
        }

        private string _folder;
        private int _frame, _scene, _part;
        private bool _filming, _cinematic;
        private Shot _from, _to, _now;
        private float _shotStart, _shotLength = 1f;
        private Rect _hudArea;

        private BoardSession _board;
        private BoardView _view;
        private BoardCamera _rig;
        private MatchSession _match;
        private MatchPresenter _presenter;
        private VisualElement _root, _hud, _black;
        private Label _title;
        private ScriptedPlayer _script;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Argument);
            if (at < 0 || at + 1 >= args.Length) return;
            new GameObject(nameof(TrailerCapture)).AddComponent<TrailerCapture>().Configure(args[at + 1], Array.IndexOf(args, "-part") is int p && p >= 0 ? int.Parse(args[p + 1]) : 0);
        }

        private void Configure(string folder, int part)
        {
            _folder = folder;
            _part = part;
        }

        private bool InMyPart => _part == 0 || (_scene < 3) == (_part == 1);

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            _board = FindAnyObjectByType<BoardSession>();
            _view = FindAnyObjectByType<BoardView>();
            _rig = FindAnyObjectByType<BoardCamera>();
            _match = FindAnyObjectByType<MatchSession>();
            _presenter = FindAnyObjectByType<MatchPresenter>();
            _root = FindAnyObjectByType<UIDocument>().rootVisualElement;
            _hud = _root.Q("hud");
            FindAnyObjectByType<BoardInput>().enabled = false; // the pointer of whoever sits at the computer
            while (!SplashScreen.isFinished) yield return null;
            yield return new WaitForSecondsRealtime(2f);
            CaptureScene.Prepare();
            MakeTitle();
            Time.captureFramerate = FrameRate;
            StartCoroutine(Film());

            foreach (IEnumerator scene in new[] { Opening(), FirstTurns(), Life(), MiddleOfTheMatch(), RaceToTheEnd(), Ending() })
            {
                yield return scene;
                _scene++;
                _frame = 0;
            }
            _filming = false;
            Debug.Log("[Hexoria] TRAILER done");
            yield return new WaitForSecondsRealtime(1f);
            Application.Quit();
        }

        private IEnumerator Opening()
        {
            Cinematic(true);
            _black.style.opacity = 1f;
            _title.style.opacity = 1f;
            Cut(new Shot { Yaw = -28f }, new Shot { Yaw = 0f }, 8.5f);
            yield return null;
            _filming = true;
            yield return new WaitForSeconds(1.3f);
            _board.Load(_board.FindPreset(4), 2026);
            yield return Fade(1f, 0f, 0.7f);
            yield return new WaitForSeconds(6.3f);
        }

        private IEnumerator FirstTurns()
        {
            _filming = false;
            Cinematic(false);
            Begin("Ana", "Bruno", "Clara", "Duarte");
            Cut(new Shot(), new Shot { Zoom = 0.4f, Yaw = -8f }, 13f);
            yield return new WaitForSeconds(0.5f);
            _filming = true;
            yield return new WaitForSeconds(0.6f);
            while (_match.State.Phase != MatchPhase.Roll) yield return Step(0.36f);
            for (int turns = _match.State.Turn + 3; _match.State.Turn < turns;) yield return Step(0.55f);
        }

        private IEnumerator Life()
        {
            Cinematic(true);
            yield return CloseUp("PASTURE", -20f, 14f, 3.2f);
            yield return CloseUp("FARMLAND", 30f, 5f, 3.2f);
            yield return CloseUp("MOUNTAIN", -40f, -12f, 3.2f);
            Vector3 coast = _view.LandBounds.center + new Vector3(-_view.LandBounds.extents.x, 0f, 0f);
            Cut(new Shot { Point = coast, Zoom = 0.85f, Yaw = 40f }, new Shot { Point = coast, Zoom = 0.7f, Yaw = 62f }, 3.4f);
            yield return new WaitForSeconds(3.4f);
        }

        private IEnumerator MiddleOfTheMatch()
        {
            _filming = false;
            Cinematic(false);
            _presenter.Instant = true;
            yield return Skip(s => s.Phase == MatchPhase.Main && s.Offers.Count == 0 && s.SeatToAct == s.CurrentPlayer && s.Turn > 24
                                   && s.Players[s.CurrentPlayer].Hand.Total > 4 && s.Players[s.CurrentPlayer].Cards.Count > 1);
            _presenter.Instant = false;
            Cut(new Shot { Yaw = 0f }, new Shot { Zoom = 0.38f, Yaw = 14f }, 11f);
            yield return new WaitForSeconds(0.3f);
            _filming = true;
            yield return new WaitForSeconds(0.9f);
            Press("open-trade");
            yield return new WaitForSeconds(0.9f);
            Press("give-0-more");
            yield return new WaitForSeconds(1.2f);
            Press("close-dialog");
            yield return new WaitForSeconds(0.3f);
            for (int turns = _match.State.Turn + 2; _match.State.Turn < turns && _match.State.Phase != MatchPhase.Finished;)
                yield return Step(0.75f);
        }

        private IEnumerator RaceToTheEnd()
        {
            _presenter.Instant = true;
            VisualElement dialogs = _root.Q("dialog-layer"), bottom = _root.Q("match-bottom");
            dialogs.style.opacity = bottom.style.opacity = 0f; // at this speed they would only flicker
            Cut(_now, new Shot { Yaw = 0f }, 4f);
            while (_match.State.Phase != MatchPhase.Finished)
            {
                _match.Submit(_script.Next(_match.State));
                yield return null;
            }
            dialogs.style.opacity = bottom.style.opacity = 1f;
            yield return new WaitForSeconds(3.2f);
        }

        private IEnumerator Ending()
        {
            _filming = false;
            Press("leave-finished");
            yield return null;
            Cinematic(true);
            _board.Load(_board.FindPreset(6), 2026);
            Cut(new Shot { Yaw = 34f, Zoom = 0.1f }, new Shot { Yaw = -6f }, 9f);
            yield return new WaitForSeconds(0.35f); // the sand is up
            _filming = true;
            yield return new WaitForSeconds(7.6f);
            _title.style.opacity = 1f;
            yield return Fade(0f, 1f, 0.8f);
            yield return new WaitForSeconds(1.4f);
        }

        private IEnumerator CloseUp(string resource, float yawFrom, float yawTo, float seconds)
        {
            // The tile of this kind nearest to the viewer has nothing standing in front of it.
            HexCoord hex = _board.Board.Tiles.Where(t => t.Terrain.ToString().ToUpperInvariant().Contains(resource))
                .Select(t => t.Coord).OrderBy(h => _view.WorldCenter(h, 0f).z).First();
            Vector3 point = _view.WorldCenter(hex, 0f);
            Cut(new Shot { Point = point, Zoom = 0.8f, Yaw = yawFrom }, new Shot { Point = point, Zoom = 1f, Yaw = yawTo }, seconds);
            yield return new WaitForSeconds(seconds);
        }

        private void Begin(params string[] names)
        {
            _root.Q<Toggle>("hide-hands").value = false;
            _match.Begin(names, new SeededRandomSource(4));
            FindAnyObjectByType<UI.Match.MatchHud>().Seats.HidesHands = false;
            _script = new ScriptedPlayer(4);
        }

        private IEnumerator Step(float pause)
        {
            _match.Submit(_script.Next(_match.State));
            yield return null;
            while (_presenter.Busy) yield return null;
            yield return new WaitForSeconds(pause);
        }

        private IEnumerator Skip(Func<MatchState, bool> reached)
        {
            while (_match.State.Phase != MatchPhase.Finished && !reached(_match.State)) _match.Submit(_script.Next(_match.State));
            yield return null;
        }

        private void Press(string buttonName)
        {
            var button = _root.Q<Button>(buttonName);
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

        /// <summary>Hides the interface and frames the board in the whole picture instead of beside the panels.</summary>
        private void Cinematic(bool on)
        {
            if (on && !_cinematic) _hudArea = _rig.OpenArea;
            if (!on && _cinematic) _rig.OpenArea = _hudArea;
            _cinematic = on;
            _hud.style.opacity = on ? 0f : 1f;
        }

        private void Cut(Shot from, Shot to, float seconds)
        {
            _from = from;
            _to = to;
            _shotStart = Time.time;
            _shotLength = seconds;
            Aim();
        }

        private void Update()
        {
            if (Time.captureFramerate > 0) Aim();
        }

        private void Aim()
        {
            if (_cinematic) _rig.OpenArea = new Rect(0f, 0f, 1f, 1f);
            float t = Mathf.SmoothStep(0f, 1f, (Time.time - _shotStart) / _shotLength);
            float yaw = Mathf.Lerp(_from.Yaw, _to.Yaw, t);
            _rig.Recenter();
            _rig.SetYaw(yaw);
            _rig.Snap();
            Vector3 whole = _rig.Pivot;
            _now = new Shot { Point = Vector3.Lerp(_from.Point ?? whole, _to.Point ?? whole, t), Zoom = Mathf.Lerp(_from.Zoom, _to.Zoom, t), Yaw = yaw };
            _rig.Focus(_now.Point.Value, _now.Zoom);
            _rig.Snap();
        }

        private void MakeTitle()
        {
            _black = new VisualElement { pickingMode = PickingMode.Ignore };
            _black.style.position = Position.Absolute;
            _black.style.left = _black.style.right = _black.style.top = _black.style.bottom = 0f;
            _black.style.backgroundColor = new Color(0.055f, 0.09f, 0.12f);
            _black.style.alignItems = Align.Center;
            _black.style.justifyContent = Justify.Center;
            _title = new Label("Hexoria");
            Label small = _root.Query<Label>().Where(l => l.text == "Hexoria").First();
            if (small != null) _title.style.unityFontDefinition = small.resolvedStyle.unityFontDefinition;
            _title.style.fontSize = 120f;
            _title.style.color = new Color(0.96f, 0.91f, 0.8f);
            _black.Add(_title);
            _root.Add(_black);
        }

        private IEnumerator Fade(float from, float to, float seconds)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                _black.style.opacity = Mathf.Lerp(from, to, t);
                yield return null;
            }
            _black.style.opacity = to;
        }

        private IEnumerator Film()
        {
            var endOfFrame = new WaitForEndOfFrame();
            Task writing = Task.CompletedTask;
            while (true)
            {
                yield return endOfFrame;
                if (!_filming || !InMyPart) continue;
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] jpeg = picture.EncodeToJPG(95);
                Destroy(picture);
                string path = Path.Combine(_folder, $"s{_scene}_{_frame++:00000}.jpg");
                writing.Wait();
                writing = Task.Run(() => File.WriteAllBytes(path, jpeg));
            }
        }
    }
}
#endif
