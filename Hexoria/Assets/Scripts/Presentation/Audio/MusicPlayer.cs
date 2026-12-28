using System.Collections.Generic;
using Hexoria.Core.Match;
using Hexoria.Presentation.Match;
using Hexoria.Presentation.Settings;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Presentation.Audio
{
    public enum MusicMood
    {
        Menu,
        Match,
        Victory,
        Defeat
    }

    /// <summary>
    /// The theme before a match, quiet pieces with pauses between them during one, and an ending. A change of mood fades.
    /// </summary>
    public sealed class MusicPlayer : MonoBehaviour
    {
        [SerializeField] private SoundBank bank;
        [SerializeField] private SettingsKeeper settings;
        [SerializeField] private MatchSession session;
        [SerializeField] private MatchPresenter presenter;
        [SerializeField, Min(0.05f)] private float fadeTime = 2f;
        [Tooltip("An ending should not wait for the old music.")]
        [SerializeField, Min(0.05f)] private float fadeTimeEnding = 0.35f;
        [Tooltip("Only the sea is heard for this long between two pieces of a match, in seconds.")]
        [SerializeField, Min(0f)] private float pause = 18f;
        [Tooltip("How often a piece of a match repeats before the pause.")]
        [SerializeField, Min(1)] private int repeats = 2;

        private AudioSource _current, _previous;
        private float _fade = 1f, _fadeTime = 1f, _level, _previousLevel, _left;
        private int _piece;

        public MusicMood Mood { get; private set; }
        public AudioClip Playing => _current.clip;

        private void Awake()
        {
            _current = SoundPlayer.NewSource(gameObject);
            _previous = SoundPlayer.NewSource(gameObject);
            _current.priority = _previous.priority = 0;
        }

        private void OnEnable()
        {
            presenter.Restarted += OnRestarted;
            presenter.Presented += OnPresented;
            Begin(MusicMood.Menu, bank.Menu, true, fadeTime);
        }

        private void OnDisable()
        {
            presenter.Restarted -= OnRestarted;
            presenter.Presented -= OnPresented;
        }

        private void OnRestarted()
        {
            if (!session.IsRunning) Enter(MusicMood.Menu);
            else if (session.State.Phase == MatchPhase.Finished) EnterEnding(session.State.Winner); // came back after the end
            else Enter(MusicMood.Match);
        }

        private void OnPresented(IReadOnlyList<MatchEvent> events)
        {
            foreach (MatchEvent e in events)
                if (e is MatchWon won) EnterEnding(won.Player);
        }

        private void EnterEnding(int winner) =>
            Enter(session.IsForEveryone || session.LocalSeat == winner ? MusicMood.Victory : MusicMood.Defeat);

        private void Enter(MusicMood mood)
        {
            if (mood == Mood) return;
            switch (mood)
            {
                case MusicMood.Menu: Begin(mood, bank.Menu, true, fadeTime); break;
                case MusicMood.Match: Begin(mood, NextPiece(), true, fadeTime); break;
                case MusicMood.Victory: Begin(mood, bank.Victory, false, fadeTimeEnding); break;
                case MusicMood.Defeat: Begin(mood, bank.Defeat, false, fadeTimeEnding); break;
            }
        }

        private AudioClip NextPiece() => bank.Match.Count == 0 ? null : bank.Match[_piece++ % bank.Match.Count];

        private void Begin(MusicMood mood, AudioClip clip, bool loop, float fade)
        {
            Mood = mood;
            (_current, _previous) = (_previous, _current);
            _previousLevel = _level; // it may still have been coming in, or already be silent
            _fade = 0f;
            _fadeTime = fade;
            _left = clip ? clip.length * repeats : 0f;
            _current.Stop();
            _current.clip = clip;
            _current.loop = loop;
            SetVolumes();
            if (clip) _current.Play();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.Min(1f, _fade + dt / _fadeTime);
            if (_fade >= 1f && _previous.isPlaying) _previous.Stop();
            if (Mood == MusicMood.Match)
            {
                _left -= dt;
                if (_left < -pause) Begin(Mood, NextPiece(), true, fadeTime);
            }
            SetVolumes();
        }

        private void SetVolumes()
        {
            float volume = settings.Values.Master * settings.Values.Music;
            // An ending starts at full strength. Its first notes must not fade in.
            _level = _current.loop ? _fade : 1f;
            if (Mood == MusicMood.Match) _level *= Mathf.Clamp01(_left / fadeTime);
            _current.volume = volume * _level;
            _previous.volume = volume * _previousLevel * (1f - _fade);
        }
    }
}
