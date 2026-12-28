using System;
using System.Collections.Generic;
using Hexoria.Data;
using Hexoria.Presentation.Settings;
using UnityEngine;

namespace Hexoria.Presentation.Audio
{
    /// <summary>Plays short sounds from the bank on a fixed set of voices. Sounds on the board come slightly from their side.</summary>
    public sealed class SoundPlayer : MonoBehaviour
    {
        [SerializeField] private SoundBank bank;
        [SerializeField] private SettingsKeeper settings;
        [SerializeField] private Camera worldCamera;
        [SerializeField, Range(1, 32)] private int voices = 16;
        [Tooltip("How far a sound at the edge of the screen moves to that side.")]
        [SerializeField, Range(0f, 1f)] private float width = 0.45f;

        private sealed class Entry
        {
            public SoundBank.Sound Sound;
            public float LastTime = float.NegativeInfinity;
            public int LastClip = -1;
        }

        private readonly Dictionary<SoundId, Entry> _entries = new Dictionary<SoundId, Entry>();
        private AudioSource[] _voices;
        private int _next;

        public SoundBank Bank => bank;

        /// <summary>A sound was started. Tests listen to it, because a computer without speakers plays nothing.</summary>
        public event Action<SoundId> Played;

        private void Awake()
        {
            foreach (SoundBank.Sound sound in bank.Sounds) _entries[sound.Id] = new Entry { Sound = sound };
            _voices = new AudioSource[voices];
            for (int i = 0; i < voices; i++) _voices[i] = NewSource(gameObject);
        }

        internal static AudioSource NewSource(GameObject on)
        {
            var source = on.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        /// <param name="strength">Loudness from 0 to 1, for example of a small bounce.</param>
        /// <param name="at">Where on the board it happens.</param>
        public void Play(SoundId id, float strength = 1f, Vector3? at = null)
        {
            if (!_entries.TryGetValue(id, out Entry entry) || entry.Sound.Clips.Length == 0) return;
            float now = Time.unscaledTime;
            if (now - entry.LastTime < entry.Sound.MinGap) return;
            entry.LastTime = now;
            Played?.Invoke(id);
            float volume = settings.Values.Master * settings.Values.Effects * entry.Sound.Volume * strength;
            if (volume <= 0f) return;

            int count = entry.Sound.Clips.Length, clip = UnityEngine.Random.Range(0, count); // cosmetic, so ordinary randomness is fine
            if (clip == entry.LastClip) clip = (clip + 1) % count;
            entry.LastClip = clip;

            AudioSource voice = FreeVoice();
            voice.clip = entry.Sound.Clips[clip];
            voice.volume = volume;
            voice.pitch = 1f + UnityEngine.Random.Range(-entry.Sound.PitchSpread, entry.Sound.PitchSpread);
            voice.panStereo = at.HasValue ? Mathf.Clamp((worldCamera.WorldToViewportPoint(at.Value).x - 0.5f) * 2f, -1f, 1f) * width : 0f;
            voice.Play();
        }

        /// <summary>A silent voice, or else the one that has been in use the longest.</summary>
        private AudioSource FreeVoice()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                AudioSource voice = _voices[(_next + i) % _voices.Length];
                if (voice.isPlaying) continue;
                _next = (_next + i + 1) % _voices.Length;
                return voice;
            }
            AudioSource oldest = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            return oldest;
        }
    }
}
