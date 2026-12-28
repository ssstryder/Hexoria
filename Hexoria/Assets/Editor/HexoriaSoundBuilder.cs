using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hexoria.Data;
using UnityEditor;
using UnityEngine;

namespace Hexoria.Editor
{
    /// <summary>
    /// Creates the sound bank from the files of Tools/audio. An existing bank keeps its volumes and clips; only sounds it does
    /// not have yet are added.
    /// </summary>
    public static class HexoriaSoundBuilder
    {
        public const string BankPath = HexoriaContentBuilder.DataRoot + "/SOUND_Default.asset";
        private const string Audio = "Assets/Audio";

        /// <summary>Volume, change of pitch and shortest gap, where the usual values do not fit.</summary>
        private static readonly Dictionary<SoundId, (float volume, float pitch, float gap)> Tuning = new Dictionary<SoundId, (float, float, float)>
        {
            [SoundId.Click] = (0.5f, 0.03f, 0.05f), [SoundId.Open] = (0.5f, 0.02f, 0.05f), [SoundId.Close] = (0.5f, 0.02f, 0.05f),
            [SoundId.Select] = (0.5f, 0.05f, 0.05f), [SoundId.DiceHit] = (0.9f, 0.08f, 0.01f), [SoundId.TileLand] = (0.6f, 0.08f, 0.03f),
            [SoundId.Harbor] = (0.5f, 0.10f, 0.05f), [SoundId.Beach] = (0.6f, 0f, 0.5f), [SoundId.Refused] = (0.6f, 0f, 0.15f),
            // Pitched sounds stay in tune with each other.
            [SoundId.Timber] = (0.65f, 0f, 0.08f), [SoundId.Clay] = (0.65f, 0f, 0.08f), [SoundId.Grain] = (0.65f, 0f, 0.08f),
            [SoundId.Wool] = (0.65f, 0f, 0.08f), [SoundId.Ore] = (0.65f, 0f, 0.08f), [SoundId.Offer] = (0.7f, 0f, 0.3f),
            [SoundId.Trade] = (0.75f, 0f, 0.2f), [SoundId.Turn] = (0.6f, 0f, 0.3f), [SoundId.Title] = (0.8f, 0f, 0.5f),
            [SoundId.City] = (0.9f, 0f, 0.05f), [SoundId.Clock] = (0.5f, 0f, 0.5f), [SoundId.Declined] = (0.5f, 0.02f, 0.2f)
        };

        public static void CreateMissing()
        {
            var bank = HexoriaContentBuilder.CreateAsset(BankPath, () => ScriptableObject.CreateInstance<SoundBank>());
            var so = new SerializedObject(bank);
            SerializedProperty list = so.FindProperty("sounds");
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                if (bank.Sounds.Any(s => s.Id == id)) continue;
                AudioClip[] clips = Clips("SFX", "SFX_" + id);
                if (clips.Length == 0) throw new FileNotFoundException($"No sound SFX_{id} in {Audio}/SFX. Run Tools/audio/build_audio.py first.");
                (float volume, float pitch, float gap) = Tuning.TryGetValue(id, out var tuned) ? tuned : (0.8f, 0.04f, 0.05f);
                SerializedProperty entry = list.GetArrayElementAtIndex(list.arraySize++);
                entry.FindPropertyRelative("Id").intValue = (int)id;
                entry.FindPropertyRelative("Volume").floatValue = volume;
                entry.FindPropertyRelative("PitchSpread").floatValue = pitch;
                entry.FindPropertyRelative("MinGap").floatValue = gap;
                Fill(entry.FindPropertyRelative("Clips"), clips);
            }
            One(so, "menu", "Music", "MUS_Menu");
            One(so, "victory", "Music", "MUS_Victory");
            One(so, "defeat", "Music", "MUS_Defeat");
            One(so, "sea", "Ambience", "AMB_Sea");
            One(so, "land", "Ambience", "AMB_Land");
            if (so.FindProperty("match").arraySize == 0) Fill(so.FindProperty("match"), Clips("Music", "MUS_Match"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void One(SerializedObject so, string field, string folder, string file)
        {
            SerializedProperty property = so.FindProperty(field);
            if (!property.objectReferenceValue) property.objectReferenceValue = HexoriaContentBuilder.Load<AudioClip>($"{Audio}/{folder}/{file}.wav");
        }

        private static void Fill(SerializedProperty list, AudioClip[] clips)
        {
            list.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        /// <summary>The file of this name and its numbered variants.</summary>
        private static AudioClip[] Clips(string folder, string name) => Directory.GetFiles($"{Audio}/{folder}", name + "*.wav")
            .Where(f => Path.GetFileNameWithoutExtension(f) is string n && (n == name || (n.StartsWith(name + "_") && int.TryParse(n.Substring(name.Length + 1), out _))))
            .OrderBy(f => f, StringComparer.Ordinal).Select(f => HexoriaContentBuilder.Load<AudioClip>(f.Replace('\\', '/'))).ToArray();
    }
}
