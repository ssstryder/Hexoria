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

            string relayFile = Argument("-hexoriaRelayFile");
            string directFile = Argument("-hexoriaDirectFile");
            string inviteFile = directFile ?? relayFile;
            string migration = Argument("-hexoriaMigration");
            bool quick = Argument("-hexoriaQuickPool") != null;
            int checkpoint = -1, seat = -1;
            float departAt = 0;
            Bundle hand = default;
            int[] cards = null;
            bool resumed = false;
            bool sawGuestDrop = false;
            string restart = Argument("-hexoriaRestart");
            string folder = restart == null ? null : Path.GetDirectoryName(inviteFile);
            string profile = restart == null ? null : Path.Combine(folder, _name);
            bool captured = false;
            if (restart == "restore")
            {
                if (_role == "host") _online.ResumeSaved(relayFile != null, "127.0.0.1");
                else _online.JoinByCode(File.ReadAllText(profile + ".invite"), _name);
            }
            else if (quick) _online.QuickMatch(_name);
            else if (directFile != null)
            {
                if (_role == "host") _online.OpenDirectRoom(_name, "127.0.0.1");
                else
                {
                    string code = File.ReadAllText(directFile);
                    _online.JoinByCode(code.Substring(0, code.Length - 1), _name);
                    if (_online.Status != OnlineStatus.Offline || !_online.Message.Contains("Invalid direct"))
                        throw new InvalidOperationException("Truncated code accepted");
                    _online.Join("127.0.0.1", _name);
                    while (_online.Status == OnlineStatus.Connecting) yield return null;
                    if (_online.Status != OnlineStatus.Offline || !_online.Message.Contains("current direct code"))
                        throw new InvalidOperationException("Expected rejection of bare address");
                    Debug.Log("ONLINE direct checks passed");
                    _online.JoinByCode(code, _name);
                }
            }
            else if (relayFile != null)
            {
                if (_role == "host") _online.OpenInternetRoom(_name);
                else _online.JoinInternetRoom(File.ReadAllText(relayFile), _name);
            }
            else Enter();
            OnlineStatus shown = OnlineStatus.Offline;
            int reported = -1;
            bool missingShown = false;
            while (true)
            {
                yield return new WaitForSecondsRealtime(Pace);
                if (_online.Status == OnlineStatus.Offline)
                {
                    if (restart == "save" && captured && _online.Message.Contains("saved"))
                    {
                        Debug.Log("ONLINE paused");
                        yield return new WaitForSecondsRealtime(2f);
                        Application.Quit();
                        yield break;
                    }
                    if (inviteFile != null || _role == "resume" || _role == "host") break;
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
                    if (restart == "restore")
                    {
                        if (!_online.IsHost) continue;
                        foreach (var member in _online.Room.Members)
                        {
                            if (member.Ready || !Enumerable.Range(1, 2).Any(i => member.Name == "p" + i + _name.Substring(2))) continue;
                            string path = Path.Combine(folder, member.Name + ".invite");
                            string code = _online.SeatCode(member.Id);
                            if (!string.IsNullOrEmpty(code) && !File.Exists(path)) File.WriteAllText(path, code);
                        }
                        if (_online.Room.CanStart) _online.StartMatch();
                        continue;
                    }
                    if (quick && _online.IsHost != (_role == "host"))
                        throw new InvalidOperationException("Quick match selected an unexpected host.");
                    if (inviteFile != null && _role == "host" && _online.Invitation.Length > 0 && !File.Exists(inviteFile))
                        File.WriteAllText(inviteFile, quick ? "ready" : _online.Invitation);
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
                if (restart == "save" && s.Turn >= 5)
                {
                    if (!captured)
                    {
                        File.WriteAllBytes(profile + ".view", MatchSnapshot.Write(s));
                        File.WriteAllText(profile + ".seat", _match.LocalSeat.ToString());
                        Debug.Log($"ONLINE checkpoint {s.Version} turn {s.Turn} seat {_match.LocalSeat}");
                        captured = true;
                    }
                    if (_online.IsHost && !_online.Saving && Directory.GetFiles(folder, "*.seat").Length == _players)
                        _online.SaveAndClose();
                    continue;
                }
                if (restart == "restore" && !resumed)
                {
                    if (_match.LocalSeat.ToString() != File.ReadAllText(profile + ".seat") ||
                        !MatchSnapshot.Write(s).SequenceEqual(File.ReadAllBytes(profile + ".view")))
                        throw new InvalidOperationException("Restored player state differs from checkpoint.");
                    Debug.Log($"ONLINE verified {s.Version} turn {s.Turn} seat {_match.LocalSeat}");
                    File.WriteAllText(profile + ".verified", "ok");
                    while (Directory.GetFiles(folder, "*.verified").Length < _players) yield return null;
                    resumed = true;
                    continue;
                }
                if (migration != null && !resumed && (checkpoint >= 0 || s.Turn >= 5 && s.CurrentPlayer != 0))
                {
                    if (checkpoint < 0)
                    {
                        checkpoint = s.Version;
                        seat = _match.LocalSeat;
                        hand = s.Players[seat].Hand;
                        cards = s.Players[seat].Cards.ToArray();
                        departAt = Time.realtimeSinceStartup + 2f;
                        Debug.Log($"ONLINE checkpoint {checkpoint} turn {s.Turn} seat {seat}");
                    }
                    if (migration == "guest")
                    {
                        if (seat == 1 && !sawGuestDrop)
                        {
                            if (Time.realtimeSinceStartup < departAt) continue;
                            Debug.Log($"ONLINE guest interrupted at {DateTime.UtcNow:O}");
                            sawGuestDrop = true;
                            _online.InterruptGuestLink();
                            continue;
                        }
                        var present = _online.Presence.Connected;
                        if (present.Length != _players) continue;
                        sawGuestDrop |= !present[1];
                        if (!sawGuestDrop || present.Contains(false)) continue;
                    }
                    else if (_role == "host")
                    {
                        if (Time.realtimeSinceStartup < departAt) continue;
                        Debug.Log($"ONLINE departing {migration} at {DateTime.UtcNow:O}");
                        if (migration == "drop") { while (true) yield return null; }
                        _online.Leave();
                        while (_online.Transferring) yield return null;
                        Debug.Log($"ONLINE departure {_online.Status}");
                        yield return new WaitForSecondsRealtime(4f);
                        Application.Quit();
                        yield break;
                    }
                    var connected = _online.Presence.Connected;
                    if (migration != "guest" && (connected.Length != _players || connected[0] || connected.Count(c => c) != 2)) continue;
                    bool intact = seat == _match.LocalSeat && s.Version == checkpoint &&
                        hand.Equals(s.Players[seat].Hand) && cards.SequenceEqual(s.Players[seat].Cards);
                    Debug.Log($"ONLINE resumed {s.Version} turn {s.Turn} seat {_match.LocalSeat} host {_online.IsHost} intact {intact}");
                    Debug.Log($"ONLINE restored at {DateTime.UtcNow:O}");
                    resumed = true;
                    yield return new WaitForSecondsRealtime(1f);
                    continue;
                }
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
            if (relayFile != null)
            {
                _online.Leave();
                yield return new WaitForSecondsRealtime(1f);
            }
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
