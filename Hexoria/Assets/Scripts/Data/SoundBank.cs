using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hexoria.Data
{
    /// <summary>Every short sound the game can make. Names are saved in the bank, so add new ones at the end.</summary>
    public enum SoundId
    {
        Click, Open, Close, Select, Refused,
        DiceThrow, DiceHit,
        TileLand, Harbor, Beach,
        Road, Settlement, City,
        Timber, Clay, Grain, Wool, Ore,
        CardBuy, CardPlay,
        RaiderMove, Steal, Discard,
        Offer, Trade, Declined,
        Turn, Title, Clock, Firework
    }

    /// <summary>All sound of the game in one asset. Swap it to give the game another voice.</summary>
    [CreateAssetMenu(menuName = "Hexoria/Sound Bank", fileName = "SOUND_New")]
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            public SoundId Id;
            [Tooltip("One is picked at random, never the same twice in a row.")]
            public AudioClip[] Clips = Array.Empty<AudioClip>();
            [Range(0f, 1f)] public float Volume = 1f;
            [Tooltip("Random change of pitch, up and down, so repeats sound natural.")]
            [Range(0f, 0.3f)] public float PitchSpread = 0.04f;
            [Tooltip("The same sound is left out when it comes again sooner than this, in seconds.")]
            [Min(0f)] public float MinGap = 0.03f;
        }

        [SerializeField] private Sound[] sounds = Array.Empty<Sound>();

        [Header("Music")]
        [SerializeField] private AudioClip menu;
        [SerializeField] private AudioClip[] match = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip victory;
        [SerializeField] private AudioClip defeat;

        [Header("Ambience")]
        [SerializeField] private AudioClip sea;
        [SerializeField] private AudioClip land;

        public IReadOnlyList<Sound> Sounds => sounds;
        public AudioClip Menu => menu;
        public IReadOnlyList<AudioClip> Match => match;
        public AudioClip Victory => victory;
        public AudioClip Defeat => defeat;
        public AudioClip Sea => sea;
        public AudioClip Land => land;
    }
}
