#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Hexoria.Core.Match;
using Hexoria.Online;
using Hexoria.Presentation.Board;
using Hexoria.Presentation.Match;
using UnityEngine;

namespace Hexoria.DevTools
{
    /// <summary>
    /// One of several copies of a development build that play a match against each other. Tools/online.sh starts them, kills
    /// some on the way and starts them again. Arguments: "-hexoriaOnline host|join|return|resume", "-hexoriaPlayers n",
    /// "-hexoriaProfile name" and optionally "-hexoriaShots folder".
    /// </summary>
    public sealed class OnlineRun : MonoBehaviour
    {
        private const float Pace = 0.04f, WaitForHost = 1.5f;
        private OnlineSession _online;
        private MatchSession _match;
        private ScriptedPlayer _script;
        private string _role, _name, _shots;
        private int _players;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string role = Argument("-hexoriaOnline");
            if (role != null) new GameObject(nameof(OnlineRun)).AddComponent<OnlineRun>()._role = role;
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            _name = Argument("-hexoriaProfile") ?? "player";
            _players = int.Parse(Argument("-hexoriaPlayers") ?? "2");
            _shots = Argument("-hexoriaShots");
            _online = FindAnyObjectByType<OnlineSession>();
            _match = FindAnyObjectByType<MatchSession>();
            FindAnyObjectByType<MatchPresenter>().Instant = true;
            FindAnyObjectByType<BoardAssembly>().Instant = true;
            _online.ListenAddress = "127.0.0.1";
            _script = new ScriptedPlayer((ulong)_name.Sum(c => c));
            _online.Changed += OnChanged;
            yield return new WaitForSecondsRealtime(1f);

            Enter();
            OnlineStatus shown = OnlineStatus.Offline;
            int reported = -1;
            bool missingShown = false;
            while (true)
            {
                yield return new WaitForSecondsRealtime(Pace);
                if (_online.Status == OnlineStatus.Offline)
                {
                    if (_role == "resume" || _role == "host") break; // a host that cannot open has nothing to wait for
                    yield return new WaitForSecondsRealtime(WaitForHost);
                    Enter();
                    continue;
                }
                if (_online.Status != shown)
                {
                    shown = _online.Status;
                    if (shown == OnlineStatus.Reconnecting) yield return Shoot("reconnecting", 0.1f);
                }
                if (_online.Status == OnlineStatus.InRoom)
                {
                    bool complete = _online.Room.Members.Count == _players;
                    bool ready = _online.Room.Members.Any(m => m.Id == _online.MemberId && m.Ready);
                    if (complete && !ready)
                    {
                        yield return Shoot("waiting-room");
                        _online.SetReady(true);
                    }
                    if (complete && _online.IsOwner && _online.Room.CanStart) _online.StartMatch();
                    continue;
                }
                if (_online.Status != OnlineStatus.InMatch || !_match.IsRunning) continue;

                MatchState s = _match.State;
                if (s.Phase == MatchPhase.Finished) break;
                if (s.Turn != reported) Debug.Log($"[Hexoria] ONLINE turn {reported = s.Turn}");
                bool missing = _online.Presence.Connected.Contains(false);
                if (missing && !missingShown) yield return Shoot("player-missing");
                missingShown = missing;
                if (_match.IsRunning && _match.State.SeatToAct == _match.LocalSeat && !_match.AwaitsAnswer) _match.Submit(_script.Next(_match.State));
            }

            if (_match.IsRunning)
            {
                MatchState s = _match.State;
                string points = string.Join(",", s.Players.Select(p => s.TotalPoints(p.Index)));
                Debug.Log($"[Hexoria] ONLINE finished: version {s.Version}, winner {s.Winner}, points {points}, seat {_match.LocalSeat}");
                yield return Shoot("victory");
                yield return new WaitForSecondsRealtime(_online.IsHost ? 6f : 2f); // the last results have to reach everyone
            }
            else Debug.LogWarning("[Hexoria] ONLINE stopped: " + _online.Message);
            Application.Quit();
        }

        private void Enter()
        {
            switch (_role)
            {
                case "host": _online.OpenRoom(_name); break;
                case "resume": _online.ResumeMatch(); break;
                case "return": _online.Return(); break;
                default: _online.Join("127.0.0.1", _name); break;
            }
        }

        private void OnChanged() => Debug.Log($"[Hexoria] ONLINE {_online.Status} {_online.Message}");

        private IEnumerator Shoot(string shot, float after = 1f)
        {
            if (_shots == null) yield break;
            yield return new WaitForSecondsRealtime(after);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_shots, $"online-{_name}-{shot}.png"));
            yield return new WaitForSecondsRealtime(0.2f);
        }
    }
}
#endif
