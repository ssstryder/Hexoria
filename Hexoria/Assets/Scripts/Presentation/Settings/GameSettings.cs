using System;
using Hexoria.Data;
using UnityEngine;

namespace Hexoria.Presentation.Settings
{
    public enum PictureQuality { Low, Medium, High }
    public enum InterfaceSize { Small, Normal, Large }
    public enum LightMood { Day, Evening }

    /// <summary>What one player prefers on this computer. Never part of a match and never sent to anyone.</summary>
    [Serializable]
    public sealed class GameSettings
    {
        public const float SlowestCamera = 0.4f, FastestCamera = 2f;

        public GameLanguage Language = GameLanguage.English;

        [Header("Sound, from 0 to 1")]
        public float Master = 0.8f;
        public float Music = 0.6f;
        public float Effects = 0.8f;
        public float Ambience = 0.6f;
        public bool SilentInBackground = true;

        [Header("Picture")]
        public PictureQuality Quality = PictureQuality.High;
        public LightMood Light = LightMood.Day;
        [Tooltip("Pictures per second. 0 follows the screen.")]
        public int FrameLimit;
        public InterfaceSize Interface = InterfaceSize.Normal;

        [Header("Comfort")]
        public float CameraSpeed = 1f;
        public bool ReduceMotion;

        /// <summary>A file may be old or edited by hand. Every value ends up inside its limits.</summary>
        public void Repair()
        {
            if (!Enum.IsDefined(typeof(GameLanguage), Language)) Language = GameLanguage.English;
            Master = Share(Master, 0.8f);
            Music = Share(Music, 0.6f);
            Effects = Share(Effects, 0.8f);
            Ambience = Share(Ambience, 0.6f);
            CameraSpeed = float.IsNaN(CameraSpeed) ? 1f : Mathf.Clamp(CameraSpeed, SlowestCamera, FastestCamera);
            if (!Enum.IsDefined(typeof(PictureQuality), Quality)) Quality = PictureQuality.High;
            if (!Enum.IsDefined(typeof(LightMood), Light)) Light = LightMood.Day;
            if (!Enum.IsDefined(typeof(InterfaceSize), Interface)) Interface = InterfaceSize.Normal;
            if (FrameLimit != 30 && FrameLimit != 60) FrameLimit = 0;
        }

        private static float Share(float value, float fallback) => float.IsNaN(value) ? fallback : Mathf.Clamp01(value);
    }
}
