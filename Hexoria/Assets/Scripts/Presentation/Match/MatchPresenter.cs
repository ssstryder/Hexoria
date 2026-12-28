using System;
using System.Collections;
using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Presentation.Board;
using UnityEngine;

namespace Hexoria.Presentation.Match
{
    /// <summary>
    /// Shows results in order and at a readable pace: dice land before anything reacts to the roll. Views listen to this class
    /// rather than to the session.
    /// </summary>
    public sealed class MatchPresenter : MonoBehaviour
    {
        [SerializeField] private MatchSession session;
        [SerializeField] private DiceView dice;
        [SerializeField] private BoardAssembly assembly;

        private readonly Queue<IReadOnlyList<MatchEvent>> _waiting = new Queue<IReadOnlyList<MatchEvent>>();
        private Coroutine _running;

        /// <summary>A match began, ended or was replaced. Everything on show is out of date.</summary>
        public event Action Restarted;
        public event Action<IReadOnlyList<MatchEvent>> Presented;
        public event Action BusyChanged;

        /// <summary>True while dice are rolling. Players should not act on a result they have not seen.</summary>
        public bool Rolling { get; private set; }

        /// <summary>True while the players should wait and watch: the dice roll or the board is being built.</summary>
        public bool Busy => Rolling || assembly.Playing;

        /// <summary>Skips waiting. For tests and tools.</summary>
        public bool Instant { get; set; }

        private void OnEnable()
        {
            session.Started += Restart;
            session.Left += Restart;
            session.Applied += OnApplied;
            assembly.Finished += OnBoardStands;
        }

        private void OnDisable()
        {
            session.Started -= Restart;
            session.Left -= Restart;
            session.Applied -= OnApplied;
            assembly.Finished -= OnBoardStands;
            Stop();
        }

        private void OnBoardStands() => BusyChanged?.Invoke();

        private void Stop()
        {
            if (_running != null) StopCoroutine(_running);
            _running = null;
            _waiting.Clear();
            Rolling = false;
            session.Held = false;
        }

        private void Restart()
        {
            Stop();
            dice.Hide();
            Restarted?.Invoke();
            // A match that is already under way has pieces on the board, which cannot stand on falling tiles. This comes last:
            // the end of the show refreshes views, and they must know the new match by then.
            if (session.IsRunning && session.State.Buildings.Count > 0) assembly.Finish();
        }

        private void OnApplied(IReadOnlyList<MatchEvent> events)
        {
            assembly.Finish(); // somebody was faster than the show
            _waiting.Enqueue(events);
            if (_running != null) return;
            Coroutine started = StartCoroutine(Run());
            // Without dice the routine finishes inside StartCoroutine.
            _running = Rolling ? started : null;
        }

        private IEnumerator Run()
        {
            while (_waiting.Count > 0)
            {
                IReadOnlyList<MatchEvent> batch = _waiting.Dequeue();
                foreach (MatchEvent e in batch)
                {
                    if (!(e is DiceRolled roll)) continue;
                    if (Instant)
                    {
                        dice.Show(roll.DieA, roll.DieB);
                        continue;
                    }
                    Rolling = session.Held = true;
                    BusyChanged?.Invoke();
                    yield return dice.Throw(roll.DieA, roll.DieB);
                    Rolling = false;
                    BusyChanged?.Invoke();
                }
                Presented?.Invoke(batch);
            }
            _running = null;
            session.Held = false; // may start the next throw
        }
    }
}
